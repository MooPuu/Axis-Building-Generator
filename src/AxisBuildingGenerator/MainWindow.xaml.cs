using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using AxisBuildingGenerator.Core;

namespace AxisBuildingGenerator
{
    public partial class MainWindow : Window
    {
        private BuildingParameters _params = new BuildingParameters();
        private GenerationResult? _currentResult;
        private bool _isInitialized = false;
        private bool _isGenerating = false;
        private bool _viewportReady = false;
        private bool _isFirstLoad = true;
        private bool _isUiHidden = false;
        private GridLength _origLeftWidth = new GridLength(310);
        private GridLength _origRightWidth = new GridLength(320);

        // Undo / Redo History
        private readonly Stack<BuildingParameters> _undoStack = new Stack<BuildingParameters>();
        private readonly Stack<BuildingParameters> _redoStack = new Stack<BuildingParameters>();
        private BuildingParameters? _lastCommittedState;
        private bool _isApplyingHistory = false;

        public MainWindow()
        {
            InitializeComponent();
            Loaded += MainWindow_Loaded;
            KeyDown += MainWindow_KeyDown;
            Closing += (s, e) => TraceLog($"MainWindow Closing event fired! Cancel={e.Cancel}");
            Closed += (s, e) => TraceLog("MainWindow Closed event fired!");
        }

        private void MainWindow_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Tab || e.Key == System.Windows.Input.Key.F11)
            {
                e.Handled = true;
                ToggleUI();
            }
            else if (e.Key == System.Windows.Input.Key.Z && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0)
            {
                e.Handled = true;
                Undo();
            }
            else if (e.Key == System.Windows.Input.Key.Y && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0)
            {
                e.Handled = true;
                Redo();
            }
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await InitializeWebViewAsync();
        }

        private static void TraceLog(string msg)
        {
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_trace.log"), $"[{DateTime.Now:HH:mm:ss.fff}] {msg}\n");
            }
            catch { }
        }

        private async Task InitializeWebViewAsync()
        {
            try
            {
                TraceLog("Initializing WebView2...");
                string webDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Viewport", "web");
                string indexPath = Path.Combine(webDir, "index.html");

                if (!File.Exists(indexPath))
                {
                    TraceLog($"Viewport index.html not found at: {indexPath}");
                    MessageBox.Show($"Viewport bundle not found at:\n{indexPath}", "Axis Viewport Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                await webView.EnsureCoreWebView2Async();
                TraceLog("EnsureCoreWebView2Async completed.");
                
                // Set virtual host mapping for secure local asset loading
                webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "axis.local",
                    webDir,
                    Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Allow);

                webView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
                webView.NavigationCompleted += async (s, e) =>
                {
                    TraceLog($"NavigationCompleted (success={e.IsSuccess})");
                    await Task.Delay(250);
                    if (!_viewportReady)
                    {
                        TraceLog("Viewport ready not received yet, invoking fallback trigger...");
                        try
                        {
                            await webView.CoreWebView2.ExecuteScriptAsync("if (typeof initViewport === 'function') { initViewport(); }");
                        }
                        catch { }
                    }
                };
                webView.CoreWebView2.Navigate("https://axis.local/index.html");
                TraceLog("Navigated to https://axis.local/index.html");

                _isInitialized = true;
            }
            catch (Exception ex)
            {
                TraceLog($"WebView2 Init Exception: {ex}");
                MessageBox.Show($"Failed to initialize 3D Viewport engine:\n{ex.Message}", "DirectX / WebGL Initialization", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnWebMessageReceived(object? sender, Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string msgJson = e.WebMessageAsJson;
                TraceLog($"WebMessage received: {msgJson.Substring(0, Math.Min(60, msgJson.Length))}");
                using var doc = JsonDocument.Parse(msgJson);
                if (doc.RootElement.TryGetProperty("type", out var typeProp))
                {
                    string type = typeProp.GetString() ?? "";
                    if (type == "ready")
                    {
                        _viewportReady = true;
                        Dispatcher.Invoke(() =>
                        {
                            try
                            {
                                TraceLog("Dispatcher invoking ReadParametersFromUI...");
                                ReadParametersFromUI();
                                TraceLog("Dispatcher invoking RegenerateBuilding...");
                                RegenerateBuilding();
                                TraceLog("RegenerateBuilding completed.");
                            }
                            catch (Exception ex)
                            {
                                TraceLog($"Dispatcher exception: {ex}");
                            }
                        });
                    }
                    else if (type == "meshLoaded")
                    {
                        Dispatcher.Invoke(() =>
                        {
                            if (_isFirstLoad)
                            {
                                _isFirstLoad = false;
                                webView.CoreWebView2?.PostWebMessageAsJson("{\"type\":\"resetCamera\"}");
                            }
                        });
                    }
                    else if (type == "screenshot" && doc.RootElement.TryGetProperty("dataUrl", out var dataProp))
                    {
                        string dataUrl = dataProp.GetString() ?? "";
                        Dispatcher.Invoke(() => SaveViewportScreenshot(dataUrl));
                    }
                    else if (type == "error")
                    {
                        string errMsg = doc.RootElement.TryGetProperty("message", out var m) ? m.GetString() ?? "" : "";
                        Dispatcher.Invoke(() =>
                        {
                            sbTime.Text = $"Viewport: {errMsg}";
                        });
                    }
                }
            }
            catch { }
        }

        private void ReadParametersFromUI()
        {
            if (!_isInitialized) return;

            // Dimensions
            _params.Width = (float)slWidth.Value;
            _params.Depth = (float)slDepth.Value;
            _params.CutoutWidth = (float)slCutout.Value;
            _params.CutoutDepth = (float)slCutout.Value;

            // Shape
            _params.Shape = cbFootprintShape.SelectedIndex switch
            {
                0 => FootprintShape.Rectangle,
                1 => FootprintShape.LShape,
                2 => FootprintShape.UShape,
                3 => FootprintShape.TShape,
                4 => FootprintShape.Courtyard,
                5 => FootprintShape.CrossShape,
                6 => FootprintShape.HShape,
                7 => FootprintShape.Trapezoid,
                8 => FootprintShape.Hexagon,
                9 => FootprintShape.Octagon,
                10 => FootprintShape.ChamferedCorner,
                11 => FootprintShape.Polygon,
                _ => FootprintShape.Rectangle
            };

            // Floors & Grid
            _params.TotalFloors = (int)slFloors.Value;
            _params.BayWidth = (float)slBayWidth.Value;
            _params.GroundFloorHeight = (float)slGroundH.Value;
            _params.UpperFloorHeight = (float)slUpperH.Value;

            // Setbacks
            _params.EnableSetback = chkEnableSetback.IsChecked == true;
            _params.SetbackStartFloor = (int)slSetbackStart.Value;
            _params.SetbackDepth = (float)slSetbackDepth.Value;
            _params.EnableBalconies = chkBalconies.IsChecked == true;

            // Style & Seed
            _params.Style = cbStyle.SelectedIndex switch
            {
                0 => ArchitecturalStyle.ModernCommercial,
                1 => ArchitecturalStyle.EuropeanHistoric,
                2 => ArchitecturalStyle.KowloonUrban,
                3 => ArchitecturalStyle.IndustrialBrick,
                4 => ArchitecturalStyle.JapaneseMinka,
                5 => ArchitecturalStyle.NordicTimber,
                6 => ArchitecturalStyle.ArtDeco1930s,
                7 => ArchitecturalStyle.CyberpunkNeoTokyo,
                8 => ArchitecturalStyle.ParisianHaussmann,
                9 => ArchitecturalStyle.BrutalistConcrete,
                10 => ArchitecturalStyle.FuturisticDiagrid,
                11 => ArchitecturalStyle.VictorianTownhouse,
                _ => ArchitecturalStyle.ModernCommercial
            };
            _params.RandomSeed = (int)slSeed.Value;

            // Quality & Textures
            if (cbMeshQuality != null)
            {
                _params.PolyLevel = cbMeshQuality.SelectedIndex switch
                {
                    0 => MeshQualityLevel.GameReady,
                    1 => MeshQualityLevel.LowPoly,
                    2 => MeshQualityLevel.MediumPoly,
                    3 => MeshQualityLevel.HighPoly,
                    _ => MeshQualityLevel.MediumPoly
                };
            }

            if (cbTexturePreset != null)
            {
                _params.TexturePreset = cbTexturePreset.SelectedIndex switch
                {
                    0 => PbrTexturePreset.StyleDefault,
                    1 => PbrTexturePreset.RedBrick,
                    2 => PbrTexturePreset.ConcreteTiles,
                    3 => PbrTexturePreset.ArchitecturalPanels,
                    4 => PbrTexturePreset.LimestonePlaster,
                    5 => PbrTexturePreset.WoodPlanks,
                    6 => PbrTexturePreset.CeramicRoof,
                    7 => PbrTexturePreset.CustomUploaded,
                    _ => PbrTexturePreset.StyleDefault
                };
            }

            if (cbTextureQuality != null)
            {
                _params.TextureQuality = cbTextureQuality.SelectedIndex switch
                {
                    0 => TextureQualityLevel.Low_512,
                    1 => TextureQualityLevel.Medium_1K,
                    2 => TextureQualityLevel.High_2K,
                    3 => TextureQualityLevel.Ultra_4K,
                    _ => TextureQualityLevel.Medium_1K
                };
            }

            // Building Condition & Decay
            if (cbCondition != null)
            {
                _params.Condition = cbCondition.SelectedIndex switch
                {
                    0 => BuildingCondition.Normal,
                    1 => BuildingCondition.Abandoned,
                    2 => BuildingCondition.PostApocalyptic,
                    _ => BuildingCondition.Normal
                };
            }
            if (slDecayLevel != null)
            {
                _params.DecayIntensity = (float)slDecayLevel.Value;
                if (lblDecayLevel != null) lblDecayLevel.Text = $"{(int)(_params.DecayIntensity * 100)}%";
            }
            if (chkBoardedWindows != null) _params.EnableBoardedWindows = chkBoardedWindows.IsChecked == true;
            if (chkOvergrownIvy != null) _params.EnableOvergrownIvy = chkOvergrownIvy.IsChecked == true;
            if (chkStructuralDamage != null) _params.EnableStructuralDamage = chkStructuralDamage.IsChecked == true;

            // Roof
            if (cbRoofType != null)
            {
                _params.Roof = cbRoofType.SelectedIndex switch
                {
                    0 => RoofType.FlatParapet,
                    1 => RoofType.PitchedGable,
                    2 => RoofType.PitchedHip,
                    3 => RoofType.MansardZinc,
                    4 => RoofType.ArtDecoSpire,
                    5 => RoofType.RooftopGarden,
                    6 => RoofType.HelipadSkylight,
                    _ => RoofType.FlatParapet
                };
            }
            _params.ParapetHeight = (float)slParapetH.Value;
            if (slRoofOverhang != null) _params.RoofOverhang = (float)slRoofOverhang.Value;
            _params.RooftopDetailDensity = (float)slRooftopDensity.Value;

            if (slTexTiling != null) _params.TextureTilingScale = (float)slTexTiling.Value;
            if (cbWallTint != null)
            {
                _params.WallTintHex = cbWallTint.SelectedIndex switch
                {
                    1 => "#F2E6D0", // Warm Limestone Cream
                    2 => "#D47A5E", // Terracotta Clay
                    3 => "#58616E", // Slate Architectural Charcoal
                    4 => "#7FA07A", // Moss Patina Green
                    5 => "#4B739E", // Cyber Midnight Blue
                    _ => "#FFFFFF"  // Native Texture (No Tint)
                };
            }

            // Window & Balcony Styles
            if (cbWindowStyle != null)
            {
                _params.WindowType = cbWindowStyle.SelectedIndex switch
                {
                    0 => Core.WindowStyle.StyleAuto,
                    1 => Core.WindowStyle.GeorgianSash,
                    2 => Core.WindowStyle.ModernRibbon,
                    3 => Core.WindowStyle.RomanesqueArched,
                    4 => Core.WindowStyle.IndustrialLoft,
                    5 => Core.WindowStyle.FrenchJuliet,
                    6 => Core.WindowStyle.DeepRevealBrutalist,
                    7 => Core.WindowStyle.LouveredShutters,
                    _ => Core.WindowStyle.StyleAuto
                };
            }

            if (cbBalconyStyle != null)
            {
                _params.BalconyType = cbBalconyStyle.SelectedIndex switch
                {
                    0 => BalconyStyle.StyleAuto,
                    1 => BalconyStyle.ModernGlass,
                    2 => BalconyStyle.WroughtIron,
                    3 => BalconyStyle.CarvedStone,
                    4 => BalconyStyle.IndustrialSteel,
                    5 => BalconyStyle.NordicTimber,
                    _ => BalconyStyle.StyleAuto
                };
            }

            if (slBalconyDensity != null)
            {
                _params.BalconyFrequency = (float)slBalconyDensity.Value;
                if (lblBalconyDensity != null) lblBalconyDensity.Text = $"{(int)(_params.BalconyFrequency * 100)}%";
            }

            // Ground Entrance & Safety Escapes
            if (cbEntranceStyle != null)
            {
                _params.EntranceType = cbEntranceStyle.SelectedIndex switch
                {
                    0 => EntranceStyle.StyleAuto,
                    1 => EntranceStyle.ClassicalPortico,
                    2 => EntranceStyle.ModernRevolvingGlass,
                    3 => EntranceStyle.CommercialStorefront,
                    4 => EntranceStyle.IndustrialRollUpDock,
                    5 => EntranceStyle.RecessedPorchSteps,
                    _ => EntranceStyle.StyleAuto
                };
            }

            if (cbSafetyLadder != null)
            {
                _params.SafetyLadder = cbSafetyLadder.SelectedIndex switch
                {
                    0 => SafetyLadderType.None,
                    1 => SafetyLadderType.ClassicFireEscape,
                    2 => SafetyLadderType.VerticalCagedLadder,
                    3 => SafetyLadderType.IndustrialExteriorStairs,
                    _ => SafetyLadderType.ClassicFireEscape
                };
            }

            if (cbLadderPlacement != null)
            {
                _params.SafetyLadderPosition = cbLadderPlacement.SelectedIndex switch
                {
                    0 => LadderPlacement.RearFacade,
                    1 => LadderPlacement.LeftSide,
                    2 => LadderPlacement.RightSide,
                    _ => LadderPlacement.RearFacade
                };
            }

            // Facade Attachments, Entrances & Streetscape
            if (chkWallProps != null) _params.EnableFacadeProps = chkWallProps.IsChecked == true;
            if (slPropsDensity != null) _params.FacadePropsDensity = (float)slPropsDensity.Value;
            if (chkDownspouts != null) _params.EnableDownspouts = chkDownspouts.IsChecked == true;
            if (chkGroundArcade != null) _params.EnableGroundArcade = chkGroundArcade.IsChecked == true;
            if (chkSecondaryEntrances != null) _params.EnableSecondaryEntrances = chkSecondaryEntrances.IsChecked == true;
            if (chkEnableSidewalk != null) _params.EnableSidewalk = chkEnableSidewalk.IsChecked == true;
            if (slSidewalkWidth != null) _params.SidewalkWidth = (float)slSidewalkWidth.Value;

            // Weather & Lighting
            _params.SnowAccumulation = (float)slSnow.Value;
            _params.RainWetness = (float)slRain.Value;
            _params.EdgeWear = (float)slWear.Value;
            _params.NightWindowEmission = (float)slEmission.Value;
            if (chkInteriorParallax != null) _params.InteriorParallaxEnabled = chkInteriorParallax.IsChecked == true;

            // Update UI Labels
            lblWidth.Text = $"{_params.Width:F1}";
            lblDepth.Text = $"{_params.Depth:F1}";
            lblCutout.Text = $"{_params.CutoutWidth:F1}";
            lblFloors.Text = $"{_params.TotalFloors}";
            lblBayWidth.Text = $"{_params.BayWidth:F1}";
            lblGroundH.Text = $"{_params.GroundFloorHeight:F1}";
            lblUpperH.Text = $"{_params.UpperFloorHeight:F1}";
            lblSetbackStart.Text = $"{_params.SetbackStartFloor}";
            lblSetbackDepth.Text = $"{_params.SetbackDepth:F1}";
            lblSeed.Text = $"{_params.RandomSeed}";
            lblParapetH.Text = $"{_params.ParapetHeight:F1}";
            if (lblRoofOverhang != null) lblRoofOverhang.Text = $"{_params.RoofOverhang:F1}";
            if (lblTexTiling != null) lblTexTiling.Text = $"{_params.TextureTilingScale:F2}x";
            if (lblPropsDensity != null) lblPropsDensity.Text = $"{(int)(_params.FacadePropsDensity * 100)}%";
            if (lblSidewalkWidth != null) lblSidewalkWidth.Text = $"{_params.SidewalkWidth:F1}";
            lblRooftopDensity.Text = $"{(int)(_params.RooftopDetailDensity * 100)}%";
            lblSnow.Text = $"{(int)(_params.SnowAccumulation * 100)}%";
            lblRain.Text = $"{(int)(_params.RainWetness * 100)}%";
            lblWear.Text = $"{(int)(_params.EdgeWear * 100)}%";
            lblEmission.Text = $"{(int)(_params.NightWindowEmission * 100)}%";
        }

        private void OnToggleUIClicked(object sender, RoutedEventArgs e)
        {
            ToggleUI();
        }

        private void ToggleUI()
        {
            _isUiHidden = !_isUiHidden;

            if (_isUiHidden)
            {
                // Save current widths
                _origLeftWidth = colLeft.Width;
                _origRightWidth = colRight.Width;

                // Collapse sidebars and status bar for clean full viewport view
                colLeft.MinWidth = 0;
                colLeft.Width = new GridLength(0);
                pnlLeft.Visibility = Visibility.Collapsed;

                colRight.MinWidth = 0;
                colRight.Width = new GridLength(0);
                pnlRight.Visibility = Visibility.Collapsed;

                rowStatus.Height = new GridLength(0);
                pnlStatus.Visibility = Visibility.Collapsed;

                // Update Button labels
                if (txtToggleUI != null) txtToggleUI.Text = "Show UI (Tab)";
                if (txtFloatingLabel != null) txtFloatingLabel.Text = "Show UI (Tab)";
                if (txtFloatingIcon != null) txtFloatingIcon.Text = "👁️ ";
            }
            else
            {
                // Restore sidebars and status bar
                colLeft.MinWidth = 260;
                colLeft.Width = _origLeftWidth.Value > 50 ? _origLeftWidth : new GridLength(310);
                pnlLeft.Visibility = Visibility.Visible;

                colRight.MinWidth = 260;
                colRight.Width = _origRightWidth.Value > 50 ? _origRightWidth : new GridLength(320);
                pnlRight.Visibility = Visibility.Visible;

                rowStatus.Height = new GridLength(30);
                pnlStatus.Visibility = Visibility.Visible;

                // Update Button labels
                if (txtToggleUI != null) txtToggleUI.Text = "Full Viewport (Tab)";
                if (txtFloatingLabel != null) txtFloatingLabel.Text = "Toggle UI (Tab)";
                if (txtFloatingIcon != null) txtFloatingIcon.Text = "⛶ ";
            }

            // Signal Viewport to auto-adjust camera aspect & render buffer
            try
            {
                webView?.CoreWebView2?.ExecuteScriptAsync("if (typeof onWindowResize === 'function') { onWindowResize(); }");
            }
            catch { }
        }

        private void OnParameterChanged(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized) return;
            ReadParametersFromUI();
            RegenerateBuilding();
        }

        private void OnConditionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;

            // Automatically adapt wear & night emission to match the chosen condition
            if (cbCondition != null)
            {
                if (cbCondition.SelectedIndex == 1) // Abandoned
                {
                    slWear.Value = 0.55;
                    slEmission.Value = 0.05;
                }
                else if (cbCondition.SelectedIndex == 2) // Post-Apocalyptic
                {
                    slWear.Value = 0.85;
                    slEmission.Value = 0.0;
                }
                else // Normal
                {
                    slWear.Value = 0.15;
                    slEmission.Value = 0.65;
                }
            }

            ReadParametersFromUI();
            RegenerateBuilding();
        }

        private void OnTexturePresetChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;
            ReadParametersFromUI();
            RegenerateBuilding();
        }

        private void OnTextureQualityChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;
            ReadParametersFromUI();
            RegenerateBuilding();
        }

        private void OnUploadCustomTextureClicked(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Select Custom Base Color / Diffuse PBR Texture",
                Filter = "PBR Textures (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp|All Files (*.*)|*.*"
            };

            if (dlg.ShowDialog() == true)
            {
                try
                {
                    string filePath = dlg.FileName;
                    string dir = Path.GetDirectoryName(filePath) ?? "";
                    string fileName = Path.GetFileName(filePath);
                    string nameNoExt = Path.GetFileNameWithoutExtension(filePath);

                    // 1. Read Diffuse map
                    byte[] diffBytes = File.ReadAllBytes(filePath);
                    string ext = Path.GetExtension(filePath).ToLowerInvariant();
                    string mime = (ext == ".png") ? "image/png" : (ext == ".webp" ? "image/webp" : "image/jpeg");
                    string diffDataUrl = $"data:{mime};base64,{Convert.ToBase64String(diffBytes)}";

                    // 2. Auto-detect sibling Normal Map
                    string? norDataUrl = null;
                    string[] norSuffixes = { "_nor", "_normal", "_norm", "_n", "_Normal", "_Norm" };
                    foreach (var sfx in norSuffixes)
                    {
                        string baseStem = nameNoExt.Replace("_diff", "", StringComparison.OrdinalIgnoreCase)
                                                   .Replace("_col", "", StringComparison.OrdinalIgnoreCase)
                                                   .Replace("_color", "", StringComparison.OrdinalIgnoreCase)
                                                   .Replace("_basecolor", "", StringComparison.OrdinalIgnoreCase);

                        string testNor = Path.Combine(dir, baseStem + sfx + ext);
                        if (File.Exists(testNor))
                        {
                            byte[] norBytes = File.ReadAllBytes(testNor);
                            norDataUrl = $"data:{mime};base64,{Convert.ToBase64String(norBytes)}";
                            break;
                        }
                    }

                    // 3. Auto-detect sibling Roughness Map
                    string? roughDataUrl = null;
                    string[] roughSuffixes = { "_rough", "_roughness", "_r", "_Roughness", "_Rough" };
                    foreach (var sfx in roughSuffixes)
                    {
                        string baseStem = nameNoExt.Replace("_diff", "", StringComparison.OrdinalIgnoreCase)
                                                   .Replace("_col", "", StringComparison.OrdinalIgnoreCase)
                                                   .Replace("_color", "", StringComparison.OrdinalIgnoreCase)
                                                   .Replace("_basecolor", "", StringComparison.OrdinalIgnoreCase);

                        string testRough = Path.Combine(dir, baseStem + sfx + ext);
                        if (File.Exists(testRough))
                        {
                            byte[] roughBytes = File.ReadAllBytes(testRough);
                            roughDataUrl = $"data:{mime};base64,{Convert.ToBase64String(roughBytes)}";
                            break;
                        }
                    }

                    _params.CustomDiffuseBase64 = diffDataUrl;
                    _params.CustomNormalBase64 = norDataUrl;
                    _params.CustomRoughnessBase64 = roughDataUrl;
                    _params.CustomTextureName = fileName;
                    _params.TexturePreset = PbrTexturePreset.CustomUploaded;

                    if (cbTexturePreset != null) cbTexturePreset.SelectedIndex = 7;
                    if (txtCustomTextureInfo != null)
                    {
                        string extras = (norDataUrl != null ? " + Nor" : "") + (roughDataUrl != null ? " + Rough" : "");
                        txtCustomTextureInfo.Text = $"Active: {fileName}{extras}";
                        txtCustomTextureInfo.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 208, 255));
                    }

                    // Send to Viewport immediately
                    if (webView.CoreWebView2 != null)
                    {
                        string customMsg = JsonSerializer.Serialize(new
                        {
                            type = "setCustomTexture",
                            diffuse = diffDataUrl,
                            normal = norDataUrl,
                            roughness = roughDataUrl,
                            name = fileName
                        });
                        webView.CoreWebView2.PostWebMessageAsJson(customMsg);
                    }

                    RegenerateBuilding();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Failed to load custom texture: {ex.Message}", "Texture Upload Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void OnWeatherSliderChanged(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized) return;
            ReadParametersFromUI();

            // Lightweight shader update without rebuilding geometry
            if (_viewportReady && webView.CoreWebView2 != null)
            {
                string weatherJson = JsonSerializer.Serialize(new
                {
                    type = "updateWeather",
                    snow = _params.SnowAccumulation,
                    rain = _params.RainWetness,
                    wear = _params.EdgeWear,
                    emission = _params.NightWindowEmission,
                    parallax = _params.InteriorParallaxEnabled
                });
                webView.CoreWebView2.PostWebMessageAsJson(weatherJson);
            }
        }

        private void OnLightingChanged(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized) return;

            string preset = (cbTimeOfDay?.SelectedIndex) switch
            {
                1 => "golden",
                2 => "overcast",
                3 => "night",
                _ => "daylight"
            };

            if (sender == cbTimeOfDay)
            {
                if (cbTimeOfDay?.SelectedIndex == 1) { slSunAzimuth.Value = 72; slSunElevation.Value = 16; }
                else if (cbTimeOfDay?.SelectedIndex == 3) { slSunAzimuth.Value = 135; slSunElevation.Value = 35; slEmission.Value = 0.95; }
                else if (cbTimeOfDay?.SelectedIndex == 0) { slSunAzimuth.Value = 42; slSunElevation.Value = 52; }
            }

            if (lblSunAzimuth != null) lblSunAzimuth.Text = $"{(int)slSunAzimuth.Value}°";
            if (lblSunElevation != null) lblSunElevation.Text = $"{(int)slSunElevation.Value}°";

            if (_viewportReady && webView.CoreWebView2 != null)
            {
                string lightJson = JsonSerializer.Serialize(new
                {
                    type = "updateLighting",
                    preset = preset,
                    azimuth = slSunAzimuth.Value,
                    elevation = slSunElevation.Value
                });
                webView.CoreWebView2.PostWebMessageAsJson(lightJson);
            }
        }

        private void RegenerateBuilding()
        {
            if (_isGenerating || !_viewportReady) return;
            _isGenerating = true;

            try
            {
                if (!_isApplyingHistory)
                {
                    if (_lastCommittedState != null)
                    {
                        _undoStack.Push(_lastCommittedState);
                        if (_undoStack.Count > 40)
                        {
                            // Keep stack bounded
                            var trimmed = new Stack<BuildingParameters>(_undoStack.ToArray()[..40]);
                            _undoStack.Clear();
                            foreach (var item in trimmed) _undoStack.Push(item);
                        }
                        _redoStack.Clear();
                    }
                    _lastCommittedState = _params.Clone();
                }

                TraceLog("RegenerateBuilding: Generating mesh...");
                var result = ProceduralEngine.Generate(_params);
                _currentResult = result;
                TraceLog($"RegenerateBuilding: Mesh generated ({result.TriangleCount} tris). Exporting JSON...");
                foreach (var kvp in result.Mesh.SubMeshes)
                {
                    TraceLog($"  SubMesh '{kvp.Key}': {kvp.Value.Indices.Count / 3} tris");
                }

                // Update Status Bar
                sbVertices.Text = $"{result.VertexCount:N0}";
                sbTriangles.Text = $"{result.TriangleCount:N0}";
                sbHeight.Text = $"{result.BuildingHeight:F1} m";
                sbArea.Text = $"{result.FootprintArea:F1} m²";
                sbTime.Text = $"Gen Time: {result.ExecutionTimeMs} ms";

                // Send to Viewport
                if (webView.CoreWebView2 != null)
                {
                    string meshJson = Exporters.ExportToJsonForViewport(result.Mesh);
                    TraceLog($"RegenerateBuilding: JSON size {meshJson.Length} bytes. Posting to WebView2...");
                    string texRes = _params.TextureQuality switch
                    {
                        TextureQualityLevel.Low_512 => "512",
                        TextureQualityLevel.Medium_1K => "1k",
                        TextureQualityLevel.High_2K => "2k",
                        TextureQualityLevel.Ultra_4K => "4k",
                        _ => "1k"
                    };
                    string customDiffJson = JsonSerializer.Serialize(_params.CustomDiffuseBase64);
                    string customNorJson = JsonSerializer.Serialize(_params.CustomNormalBase64);
                    string customRoughJson = JsonSerializer.Serialize(_params.CustomRoughnessBase64);
                    string tintJson = JsonSerializer.Serialize(_params.WallTintHex ?? "#FFFFFF");
                    string payload = $"{{\"type\":\"loadMesh\",\"data\":{meshJson},\"textureKey\":\"{result.TextureKey}\",\"textureQuality\":\"{texRes}\",\"wallTint\":{tintJson},\"customDiffuse\":{customDiffJson},\"customNormal\":{customNorJson},\"customRoughness\":{customRoughJson}}}";
                    webView.CoreWebView2.PostWebMessageAsJson(payload);
                    TraceLog("RegenerateBuilding: PostWebMessageAsJson succeeded.");
                }
            }
            catch (Exception ex)
            {
                TraceLog($"RegenerateBuilding Error: {ex}");
                sbTime.Text = $"Error: {ex.Message}";
            }
            finally
            {
                _isGenerating = false;
            }
        }

        private void OnRandomizeClicked(object sender, RoutedEventArgs e)
        {
            var rng = new Random();
            _isInitialized = false;

            // 1. Footprint Shape: Preserved as the foundation.
            // The random seed and all parameter variations are BASED ON the current base shape!
            var shape = (FootprintShape)cbFootprintShape.SelectedIndex;

            switch (shape)
            {
                case FootprintShape.Rectangle:
                    slWidth.Value = Math.Round(rng.NextDouble() * 18.0 + 16.0, 1); // 16 - 34m
                    slDepth.Value = Math.Round(rng.NextDouble() * 14.0 + 12.0, 1); // 12 - 26m
                    slCutout.Value = 0.0;
                    slFloors.Value = rng.Next(5, 18);
                    break;

                case FootprintShape.LShape:
                    slWidth.Value = Math.Round(rng.NextDouble() * 14.0 + 22.0, 1); // 22 - 36m
                    slDepth.Value = Math.Round(rng.NextDouble() * 12.0 + 18.0, 1); // 18 - 30m
                    slCutout.Value = Math.Round(slWidth.Value * (0.42 + rng.NextDouble() * 0.16), 1);
                    slFloors.Value = rng.Next(6, 16);
                    break;

                case FootprintShape.UShape:
                    slWidth.Value = Math.Round(rng.NextDouble() * 14.0 + 26.0, 1); // 26 - 40m
                    slDepth.Value = Math.Round(rng.NextDouble() * 10.0 + 18.0, 1); // 18 - 28m
                    slCutout.Value = Math.Round(slWidth.Value * (0.32 + rng.NextDouble() * 0.14), 1);
                    slFloors.Value = rng.Next(5, 14);
                    break;

                case FootprintShape.TShape:
                    slWidth.Value = Math.Round(rng.NextDouble() * 14.0 + 24.0, 1); // 24 - 38m
                    slDepth.Value = Math.Round(rng.NextDouble() * 10.0 + 18.0, 1); // 18 - 28m
                    slCutout.Value = Math.Round(slWidth.Value * (0.28 + rng.NextDouble() * 0.14), 1);
                    slFloors.Value = rng.Next(6, 16);
                    break;

                case FootprintShape.Courtyard:
                    slWidth.Value = Math.Round(rng.NextDouble() * 14.0 + 26.0, 1); // 26 - 40m
                    slDepth.Value = Math.Round(rng.NextDouble() * 12.0 + 22.0, 1); // 22 - 34m
                    double minRing = 7.0;
                    double maxInner = Math.Min(slWidth.Value, slDepth.Value) - minRing * 2.0;
                    slCutout.Value = Math.Round(Math.Max(8.0, maxInner * (0.75 + rng.NextDouble() * 0.2)), 1);
                    slFloors.Value = rng.Next(5, 10); // Classical urban courtyard density
                    break;

                case FootprintShape.CrossShape:
                    double crossDim = Math.Round(rng.NextDouble() * 12.0 + 24.0, 1); // 24 - 36m
                    slWidth.Value = crossDim;
                    slDepth.Value = crossDim;
                    slCutout.Value = Math.Round(crossDim * (0.28 + rng.NextDouble() * 0.12), 1);
                    slFloors.Value = rng.Next(6, 16);
                    break;

                case FootprintShape.HShape:
                    slWidth.Value = Math.Round(rng.NextDouble() * 14.0 + 28.0, 1); // 28 - 42m
                    slDepth.Value = Math.Round(rng.NextDouble() * 10.0 + 20.0, 1); // 20 - 30m
                    slCutout.Value = Math.Round(slWidth.Value * (0.30 + rng.NextDouble() * 0.14), 1);
                    slFloors.Value = rng.Next(6, 15);
                    break;

                case FootprintShape.Trapezoid:
                    slWidth.Value = Math.Round(rng.NextDouble() * 14.0 + 22.0, 1); // 22 - 36m
                    slDepth.Value = Math.Round(rng.NextDouble() * 12.0 + 16.0, 1); // 16 - 28m
                    slCutout.Value = Math.Round(rng.NextDouble() * 5.0 + 4.0, 1);
                    slFloors.Value = rng.Next(5, 15);
                    break;

                case FootprintShape.Hexagon:
                case FootprintShape.Octagon:
                    double polyDim = Math.Round(rng.NextDouble() * 14.0 + 20.0, 1); // 20 - 34m
                    slWidth.Value = polyDim;
                    slDepth.Value = polyDim;
                    slCutout.Value = 0.0;
                    slFloors.Value = rng.Next(8, 22); // Towers look spectacular as hexagons/octagons
                    break;

                case FootprintShape.ChamferedCorner:
                    slWidth.Value = Math.Round(rng.NextDouble() * 14.0 + 20.0, 1); // 20 - 34m
                    slDepth.Value = Math.Round(rng.NextDouble() * 12.0 + 16.0, 1); // 16 - 28m
                    slCutout.Value = Math.Round(rng.NextDouble() * 3.0 + 3.0, 1); // 3 - 6m corner chamfer
                    slFloors.Value = rng.Next(6, 18);
                    break;

                default:
                    slWidth.Value = Math.Round(rng.NextDouble() * 18.0 + 18.0, 1);
                    slDepth.Value = Math.Round(rng.NextDouble() * 14.0 + 14.0, 1);
                    slCutout.Value = 6.0;
                    slFloors.Value = rng.Next(5, 15);
                    break;
            }

            // 2. Bay Grid & Floor Heights
            slBayWidth.Value = Math.Round(rng.NextDouble() * 0.8 + 2.8, 1); // 2.8m - 3.6m
            slGroundH.Value = Math.Round(rng.NextDouble() * 1.2 + 4.0, 1);  // 4.0m - 5.2m
            slUpperH.Value = Math.Round(rng.NextDouble() * 0.6 + 3.1, 1);   // 3.1m - 3.7m

            // 3. Architectural Style Preset
            cbStyle.SelectedIndex = rng.Next(0, 12);

            // 4. Window & Balcony Styles
            if (cbWindowStyle != null) cbWindowStyle.SelectedIndex = rng.Next(0, 8);
            if (cbBalconyStyle != null) cbBalconyStyle.SelectedIndex = rng.Next(0, 6);
            if (slBalconyDensity != null) slBalconyDensity.Value = Math.Round(rng.NextDouble() * 0.5 + 0.3, 2);
            chkBalconies.IsChecked = rng.NextDouble() > 0.2;

            // 5. Ground Entrance Style
            if (cbEntranceStyle != null)
            {
                if (shape == FootprintShape.Courtyard)
                    cbEntranceStyle.SelectedIndex = rng.NextDouble() > 0.4 ? 1 : 5; // Classical Portico or Recessed Porch
                else
                    cbEntranceStyle.SelectedIndex = rng.Next(0, 6);
            }

            // 6. Rooftop Geometry Type: Harmonized to the Base Shape!
            if (cbRoofType != null)
            {
                if (shape == FootprintShape.Courtyard || shape == FootprintShape.UShape)
                {
                    // Courtyards & U-shapes look best with Flat Parapet, Mansard Zinc, or Rooftop Garden
                    int[] suitableRoofs = { 0, 3, 5 };
                    cbRoofType.SelectedIndex = suitableRoofs[rng.Next(suitableRoofs.Length)];
                }
                else if (shape == FootprintShape.Hexagon || shape == FootprintShape.Octagon)
                {
                    // Towers look best with Art Deco Spire, Helipad Skylight, or Flat Parapet
                    int[] suitableRoofs = { 0, 4, 6 };
                    cbRoofType.SelectedIndex = suitableRoofs[rng.Next(suitableRoofs.Length)];
                }
                else
                {
                    cbRoofType.SelectedIndex = rng.Next(0, 7);
                }
            }
            slParapetH.Value = Math.Round(rng.NextDouble() * 0.8 + 0.9, 1);
            slRooftopDensity.Value = Math.Round(rng.NextDouble() * 0.4 + 0.4, 2);

            // 7. Stepped Setbacks: Harmonized to the Base Shape & Floors
            if (shape == FootprintShape.Courtyard)
            {
                chkEnableSetback.IsChecked = false; // Perimeter courtyard blocks stay cohesive
            }
            else
            {
                chkEnableSetback.IsChecked = slFloors.Value >= 7 && rng.NextDouble() > 0.3;
                if (chkEnableSetback.IsChecked == true)
                {
                    int maxStart = Math.Max(4, (int)slFloors.Value - 2);
                    slSetbackStart.Value = rng.Next(4, maxStart + 1);
                    slSetbackDepth.Value = Math.Round(rng.NextDouble() * 2.5 + 1.8, 1);
                }
            }

            // 8. Safety Escape Ladder
            if (cbSafetyLadder != null) cbSafetyLadder.SelectedIndex = rng.Next(0, 4);
            if (cbLadderPlacement != null) cbLadderPlacement.SelectedIndex = rng.Next(0, 3);

            // 9. Facade Attachments & Props
            if (chkWallProps != null) chkWallProps.IsChecked = rng.NextDouble() > 0.25;
            if (chkDownspouts != null) chkDownspouts.IsChecked = true;

            // 10. Texture Preset
            if (cbTexturePreset != null) cbTexturePreset.SelectedIndex = rng.Next(0, 7);

            // 11. Random Seed
            slSeed.Value = rng.Next(1000, 9999);

            _isInitialized = true;
            ReadParametersFromUI();
            RegenerateBuilding();
        }

        private void OnResetDefaultsClicked(object sender, RoutedEventArgs e)
        {
            _isInitialized = false;
            slWidth.Value = 24.0;
            slDepth.Value = 18.0;
            slCutout.Value = 8.0;
            slFloors.Value = 8;
            slBayWidth.Value = 3.0;
            slGroundH.Value = 4.5;
            slUpperH.Value = 3.5;
            chkEnableSetback.IsChecked = true;
            slSetbackStart.Value = 6;
            slSetbackDepth.Value = 3.0;
            chkBalconies.IsChecked = true;
            cbFootprintShape.SelectedIndex = 0;
            cbStyle.SelectedIndex = 0;
            if (cbWindowStyle != null) cbWindowStyle.SelectedIndex = 0;
            if (cbBalconyStyle != null) cbBalconyStyle.SelectedIndex = 0;
            if (slBalconyDensity != null) slBalconyDensity.Value = 0.4;
            if (cbEntranceStyle != null) cbEntranceStyle.SelectedIndex = 0;
            cbRoofType.SelectedIndex = 0;
            if (cbSafetyLadder != null) cbSafetyLadder.SelectedIndex = 1;
            if (cbLadderPlacement != null) cbLadderPlacement.SelectedIndex = 0;
            if (chkWallProps != null) chkWallProps.IsChecked = true;
            if (slPropsDensity != null) slPropsDensity.Value = 0.5;
            if (chkDownspouts != null) chkDownspouts.IsChecked = true;
            if (chkGroundArcade != null) chkGroundArcade.IsChecked = false;
            if (chkSecondaryEntrances != null) chkSecondaryEntrances.IsChecked = true;
            if (chkEnableSidewalk != null) chkEnableSidewalk.IsChecked = true;
            if (slSidewalkWidth != null) slSidewalkWidth.Value = 3.2;
            if (slTexTiling != null) slTexTiling.Value = 1.0;
            if (cbWallTint != null) cbWallTint.SelectedIndex = 0;
            if (slRoofOverhang != null) slRoofOverhang.Value = 0.4;
            if (chkInteriorParallax != null) chkInteriorParallax.IsChecked = true;
            if (cbTimeOfDay != null) cbTimeOfDay.SelectedIndex = 0;
            if (cbCondition != null) cbCondition.SelectedIndex = 0;
            if (cbTexturePreset != null) cbTexturePreset.SelectedIndex = 0;
            slSnow.Value = 0.0;
            slRain.Value = 0.0;
            slWear.Value = 0.2;
            slEmission.Value = 0.65;
            slSeed.Value = 1337;
            _isInitialized = true;
            ReadParametersFromUI();
            RegenerateBuilding();
        }

        private void OnExportObjClicked(object sender, RoutedEventArgs e)
        {
            if (_currentResult == null) return;

            var dlg = new SaveFileDialog
            {
                Title = "Export Building Mesh (Wavefront OBJ + Textures)",
                Filter = "Wavefront OBJ (*.obj)|*.obj",
                FileName = $"AxisBuilding_{_params.Style}_{_params.TotalFloors}F.obj"
            };

            if (dlg.ShowDialog() == true)
            {
                try
                {
                    Exporters.ExportObj(_currentResult.Mesh, dlg.FileName, _params, _currentResult.TextureKey);
                    MessageBox.Show($"Export successful!\n\nMesh: {dlg.FileName}\nTriangles: {_currentResult.TriangleCount:N0}\nMaterials: {_currentResult.Mesh.Materials.Count}\nPBR Maps linked in .mtl!", 
                                    "Axis Exporter", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Failed to export OBJ:\n{ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void OnExportGlbClicked(object sender, RoutedEventArgs e)
        {
            if (_currentResult == null) return;

            var dlg = new SaveFileDialog
            {
                Title = "Export Building (Binary GLB / glTF 2.0)",
                Filter = "Binary glTF 2.0 (*.glb)|*.glb|Self-Contained glTF 2.0 (*.gltf)|*.gltf|Wavefront OBJ + MTL (*.obj)|*.obj",
                FileName = $"AxisBuilding_{_params.Style}_{_params.TotalFloors}F.glb"
            };

            if (dlg.ShowDialog() == true)
            {
                try
                {
                    if (Path.GetExtension(dlg.FileName).Equals(".obj", StringComparison.OrdinalIgnoreCase))
                        Exporters.ExportObj(_currentResult.Mesh, dlg.FileName, _params, _currentResult.TextureKey);
                    else
                        Exporters.ExportGltfOrGlb(_currentResult.Mesh, dlg.FileName, _params, _currentResult.TextureKey);

                    MessageBox.Show($"Export complete!\n\nAsset saved to:\n{dlg.FileName}\nSize: {new FileInfo(dlg.FileName).Length / 1024:N0} KB",
                                    "Axis glTF 2.0 Exporter", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Export error:\n{ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void OnBatchExportClicked(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog
            {
                Title = "Select Output Folder for 5 Building Variations (.glb + .axis.json)"
            };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    string folder = dlg.FolderName;
                    var rng = new Random(_params.RandomSeed);
                    for (int i = 1; i <= 5; i++)
                    {
                        var copy = _params.Clone();
                        copy.RandomSeed = rng.Next(1000, 9999);
                        copy.TotalFloors = Math.Clamp(_params.TotalFloors + rng.Next(-2, 4), 2, 35);
                        var res = ProceduralEngine.Generate(copy);
                        string stem = $"AxisBuilding_{copy.Shape}_{copy.Style}_Var{i}_Seed{copy.RandomSeed}";
                        Exporters.ExportGltfOrGlb(res.Mesh, Path.Combine(folder, stem + ".glb"), copy, res.TextureKey);
                        File.WriteAllText(Path.Combine(folder, stem + ".axis.json"), copy.ToPresetJson());
                    }
                    MessageBox.Show($"Batch exported 5 procedural GLB buildings + presets to:\n{folder}",
                                    "Axis Batch Exporter", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Batch export failed:\n{ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void OnUndoClicked(object sender, RoutedEventArgs e) => Undo();
        private void OnRedoClicked(object sender, RoutedEventArgs e) => Redo();

        private void Undo()
        {
            if (_undoStack.Count == 0) return;
            _isApplyingHistory = true;
            try
            {
                if (_lastCommittedState != null) _redoStack.Push(_lastCommittedState);
                var prev = _undoStack.Pop();
                _lastCommittedState = prev.Clone();
                ApplyParametersToUI(prev);
                RegenerateBuilding();
            }
            finally { _isApplyingHistory = false; }
        }

        private void Redo()
        {
            if (_redoStack.Count == 0) return;
            _isApplyingHistory = true;
            try
            {
                if (_lastCommittedState != null) _undoStack.Push(_lastCommittedState);
                var next = _redoStack.Pop();
                _lastCommittedState = next.Clone();
                ApplyParametersToUI(next);
                RegenerateBuilding();
            }
            finally { _isApplyingHistory = false; }
        }

        private void OnSavePresetClicked(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Title = "Save Axis Building Preset",
                Filter = "Axis Preset (*.axis.json)|*.axis.json|JSON File (*.json)|*.json",
                FileName = $"Preset_{_params.Style}_{_params.Shape}.axis.json"
            };
            if (dlg.ShowDialog() == true)
            {
                File.WriteAllText(dlg.FileName, _params.ToPresetJson());
                sbTime.Text = $"Preset saved: {Path.GetFileName(dlg.FileName)}";
            }
        }

        private void OnLoadPresetClicked(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Load Axis Building Preset",
                Filter = "Axis Preset (*.axis.json;*.json)|*.axis.json;*.json"
            };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    var loaded = BuildingParameters.FromPresetJson(File.ReadAllText(dlg.FileName));
                    if (loaded != null)
                    {
                        ApplyParametersToUI(loaded);
                        RegenerateBuilding();
                        sbTime.Text = $"Loaded preset: {Path.GetFileName(dlg.FileName)}";
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Failed to load preset:\n{ex.Message}", "Preset Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void OnEditCustomPolygonClicked(object sender, RoutedEventArgs e)
        {
            var editor = new CustomFootprintWindow(_params.CustomFootprint) { Owner = this };
            if (editor.ShowDialog() == true && editor.ResultPolygon.Count >= 3)
            {
                _params.CustomFootprint = editor.ResultPolygon;
                _isInitialized = false;
                cbFootprintShape.SelectedIndex = 11; // Custom Polygon
                _isInitialized = true;
                ReadParametersFromUI();
                RegenerateBuilding();
            }
        }

        private void SaveViewportScreenshot(string dataUrl)
        {
            if (string.IsNullOrWhiteSpace(dataUrl)) return;
            var dlg = new SaveFileDialog
            {
                Title = "Save 3D Viewport Render Snapshot",
                Filter = "PNG Image (*.png)|*.png",
                FileName = $"AxisRender_{_params.Style}_{_params.RandomSeed}.png"
            };
            if (dlg.ShowDialog() == true)
            {
                int idx = dataUrl.IndexOf(',');
                if (idx >= 0)
                {
                    byte[] bytes = Convert.FromBase64String(dataUrl.Substring(idx + 1));
                    File.WriteAllBytes(dlg.FileName, bytes);
                    sbTime.Text = $"Snapshot saved: {Path.GetFileName(dlg.FileName)}";
                }
            }
        }

        private void ApplyParametersToUI(BuildingParameters p)
        {
            _isInitialized = false;
            _params = p.Clone();

            cbFootprintShape.SelectedIndex = Math.Clamp((int)p.Shape, 0, 11);
            slWidth.Value = p.Width;
            slDepth.Value = p.Depth;
            slCutout.Value = p.CutoutWidth;
            slFloors.Value = p.TotalFloors;
            slBayWidth.Value = p.BayWidth;
            slGroundH.Value = p.GroundFloorHeight;
            slUpperH.Value = p.UpperFloorHeight;
            chkEnableSetback.IsChecked = p.EnableSetback;
            slSetbackStart.Value = p.SetbackStartFloor;
            slSetbackDepth.Value = p.SetbackDepth;
            chkBalconies.IsChecked = p.EnableBalconies;
            cbStyle.SelectedIndex = Math.Clamp((int)p.Style, 0, 11);
            slSeed.Value = p.RandomSeed;
            if (cbWindowStyle != null) cbWindowStyle.SelectedIndex = Math.Clamp((int)p.WindowType, 0, 7);
            if (cbBalconyStyle != null) cbBalconyStyle.SelectedIndex = Math.Clamp((int)p.BalconyType, 0, 5);
            if (slBalconyDensity != null) slBalconyDensity.Value = p.BalconyFrequency;
            if (cbEntranceStyle != null) cbEntranceStyle.SelectedIndex = Math.Clamp((int)p.EntranceType, 0, 5);
            if (cbSafetyLadder != null) cbSafetyLadder.SelectedIndex = Math.Clamp((int)p.SafetyLadder, 0, 3);
            if (cbLadderPlacement != null) cbLadderPlacement.SelectedIndex = Math.Clamp((int)p.SafetyLadderPosition, 0, 2);
            if (chkGroundArcade != null) chkGroundArcade.IsChecked = p.EnableGroundArcade;
            if (chkSecondaryEntrances != null) chkSecondaryEntrances.IsChecked = p.EnableSecondaryEntrances;
            if (chkEnableSidewalk != null) chkEnableSidewalk.IsChecked = p.EnableSidewalk;
            if (slSidewalkWidth != null) slSidewalkWidth.Value = p.SidewalkWidth;
            if (cbCondition != null) cbCondition.SelectedIndex = Math.Clamp((int)p.Condition, 0, 2);
            if (slDecayLevel != null) slDecayLevel.Value = p.DecayIntensity;
            if (chkBoardedWindows != null) chkBoardedWindows.IsChecked = p.EnableBoardedWindows;
            if (chkOvergrownIvy != null) chkOvergrownIvy.IsChecked = p.EnableOvergrownIvy;
            if (chkStructuralDamage != null) chkStructuralDamage.IsChecked = p.EnableStructuralDamage;
            if (cbMeshQuality != null) cbMeshQuality.SelectedIndex = Math.Clamp((int)p.PolyLevel, 0, 3);
            if (cbTexturePreset != null) cbTexturePreset.SelectedIndex = Math.Clamp((int)p.TexturePreset, 0, 7);
            if (cbTextureQuality != null) cbTextureQuality.SelectedIndex = Math.Clamp((int)p.TextureQuality, 0, 3);
            if (slTexTiling != null) slTexTiling.Value = p.TextureTilingScale;
            if (cbRoofType != null) cbRoofType.SelectedIndex = Math.Clamp((int)p.Roof, 0, 6);
            slParapetH.Value = p.ParapetHeight;
            if (slRoofOverhang != null) slRoofOverhang.Value = p.RoofOverhang;
            slRooftopDensity.Value = p.RooftopDetailDensity;
            if (chkWallProps != null) chkWallProps.IsChecked = p.EnableFacadeProps;
            if (slPropsDensity != null) slPropsDensity.Value = p.FacadePropsDensity;
            if (chkDownspouts != null) chkDownspouts.IsChecked = p.EnableDownspouts;
            slSnow.Value = p.SnowAccumulation;
            slRain.Value = p.RainWetness;
            slWear.Value = p.EdgeWear;
            slEmission.Value = p.NightWindowEmission;
            if (chkInteriorParallax != null) chkInteriorParallax.IsChecked = p.InteriorParallaxEnabled;

            _isInitialized = true;
            ReadParametersFromUI();
        }
    }
}
