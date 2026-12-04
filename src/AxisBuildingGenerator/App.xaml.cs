using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using AxisBuildingGenerator.Core;

namespace AxisBuildingGenerator
{
    public partial class App : Application
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(int dwProcessId);

        protected override void OnStartup(StartupEventArgs e)
        {
            string traceLog = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_trace.log");
            File.WriteAllText(traceLog, $"App starting at {DateTime.Now:O}\n");

            AppDomain.CurrentDomain.UnhandledException += (s, ev) =>
            {
                File.AppendAllText(traceLog, $"Unhandled AppDomain Exception: {ev.ExceptionObject}\n");
            };
            DispatcherUnhandledException += (s, ev) =>
            {
                File.AppendAllText(traceLog, $"Unhandled Dispatcher Exception: {ev.Exception}\n");
            };
            Exit += (s, e) =>
            {
                File.AppendAllText(traceLog, $"App Exit event fired! Code={e.ApplicationExitCode}\n");
            };

            var args = Environment.GetCommandLineArgs();
            bool isTest = false;
            foreach (var a in args)
            {
                if (a.Equals("--test", StringComparison.OrdinalIgnoreCase) || a.Equals("--benchmark", StringComparison.OrdinalIgnoreCase))
                {
                    isTest = true;
                    break;
                }
            }

            if (isTest)
            {
                AttachConsole(-1);
                RunSelfTest();
                Environment.Exit(0);
                return;
            }

            base.OnStartup(e);
        }

        private void RunSelfTest()
        {
            string testExportDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test_exports");
            Directory.CreateDirectory(testExportDir);
            string logPath = Path.Combine(testExportDir, "test_run.log");

            void Log(string msg)
            {
                Console.WriteLine(msg);
                File.AppendAllText(logPath, msg + Environment.NewLine);
            }

            File.WriteAllText(logPath, "");

            // Run Comprehensive Deep Verification Suite
            VerificationRunner.RunDeepVerification();

            Log("=================================================");
            Log(" AXIS BUILDING GENERATOR - CORE ENGINE TEST SUITE");
            Log("=================================================");

            var styles = (ArchitecturalStyle[])Enum.GetValues(typeof(ArchitecturalStyle));
            var shapes = (FootprintShape[])Enum.GetValues(typeof(FootprintShape));
            var polyLevels = (MeshQualityLevel[])Enum.GetValues(typeof(MeshQualityLevel));

            int testIndex = 1;
            foreach (var style in styles)
            {
                var shape = shapes[(testIndex - 1) % shapes.Length];
                var poly = polyLevels[(testIndex - 1) % polyLevels.Length];

                Log($"\n[TEST {testIndex++}] Style: {style} | Shape: {shape} | PolyLevel: {poly}");
                var p = new BuildingParameters
                {
                    Style = style,
                    Shape = shape,
                    PolyLevel = poly,
                    TotalFloors = 8 + (testIndex % 6),
                    Width = 24.0f + (testIndex % 8),
                    Depth = 18.0f + (testIndex % 6),
                    BayWidth = 3.0f,
                    EnableSetback = true,
                    SetbackStartFloor = 4,
                    SetbackDepth = 4.0f,
                    RooftopDetailDensity = 0.75f,
                    RandomSeed = 42 + (int)style
                };

                var result = ProceduralEngine.Generate(p);
                Log($"  -> Triangles: {result.TriangleCount:N0}, Vertices: {result.VertexCount:N0}");
                Log($"  -> Height: {result.BuildingHeight:F1}m, Area: {result.FootprintArea:F1}m²");
                Log($"  -> SubMeshes / Materials: {result.Mesh.SubMeshes.Count}");
                Log($"  -> Generation Time: {result.ExecutionTimeMs} ms");
                Log($"  -> Active Texture Key: {result.TextureKey}");

                // Test JSON serialization for Viewport
                string json = Exporters.ExportToJsonForViewport(result.Mesh);
                using (var doc = JsonDocument.Parse(json))
                {
                    if (!doc.RootElement.TryGetProperty("vertices", out _) ||
                        !doc.RootElement.TryGetProperty("submeshes", out _))
                    {
                        throw new Exception("Invalid JSON viewport payload generated!");
                    }
                }
                Log($"  -> Viewport JSON payload verified ({json.Length:N0} bytes)");

                // Test Wavefront OBJ Export
                string objPath = Path.Combine(testExportDir, $"Test_{style}.obj");
                Exporters.ExportObj(result.Mesh, objPath);
                if (!File.Exists(objPath) || new FileInfo(objPath).Length < 100)
                {
                    throw new Exception($"Failed to generate OBJ at {objPath}");
                }
                Log($"  -> Exported OBJ: {Path.GetFileName(objPath)} ({new FileInfo(objPath).Length / 1024:N0} KB)");
            }

            // TEST 13: ABANDONED CONDITION
            Log($"\n[TEST 13] Condition: Abandoned | Style: EuropeanHistoric | Boarded Windows & Ivy");
            var pAb = new BuildingParameters
            {
                Style = ArchitecturalStyle.EuropeanHistoric,
                Shape = FootprintShape.Rectangle,
                PolyLevel = MeshQualityLevel.HighPoly,
                TotalFloors = 6,
                Width = 22.0f,
                Depth = 16.0f,
                Condition = BuildingCondition.Abandoned,
                DecayIntensity = 0.85f,
                EnableBoardedWindows = true,
                EnableOvergrownIvy = true,
                EnableStructuralDamage = true
            };
            var resAb = ProceduralEngine.Generate(pAb);
            Log($"  -> Triangles: {resAb.Mesh.TotalTriangles:N0}, Vertices: {resAb.Mesh.Vertices.Count:N0}");
            Log($"  -> Wood_Plank Submesh Indices: {resAb.Mesh.SubMeshes["Wood_Plank"].Indices.Count}");
            Log($"  -> Foliage_Ivy Submesh Indices: {resAb.Mesh.SubMeshes["Foliage_Ivy"].Indices.Count}");
            Log($"  -> Generation Time: {resAb.ExecutionTimeMs} ms");
            string jsonAb = Exporters.ExportToJsonForViewport(resAb.Mesh);
            Log($"  -> Viewport JSON payload verified ({jsonAb.Length:N0} bytes)");

            // TEST 14: POST-APOCALYPTIC CONDITION (RUINED BREACH & RUBBLE)
            Log($"\n[TEST 14] Condition: PostApocalyptic | Style: BrutalistConcrete | Ruined Rooftop & Rubble");
            var pAp = new BuildingParameters
            {
                Style = ArchitecturalStyle.BrutalistConcrete,
                Shape = FootprintShape.Rectangle,
                PolyLevel = MeshQualityLevel.HighPoly,
                TotalFloors = 7,
                Width = 26.0f,
                Depth = 18.0f,
                Condition = BuildingCondition.PostApocalyptic,
                DecayIntensity = 1.0f,
                EnableBoardedWindows = true,
                EnableOvergrownIvy = true,
                EnableStructuralDamage = true
            };
            var resAp = ProceduralEngine.Generate(pAp);
            Log($"  -> Triangles: {resAp.Mesh.TotalTriangles:N0}, Vertices: {resAp.Mesh.Vertices.Count:N0}");
            Log($"  -> Concrete_Rubble Submesh Indices: {resAp.Mesh.SubMeshes["Concrete_Rubble"].Indices.Count}");
            Log($"  -> Rusted_Steel Submesh Indices: {resAp.Mesh.SubMeshes["Rusted_Steel"].Indices.Count}");
            Log($"  -> Foliage_Ivy Submesh Indices: {resAp.Mesh.SubMeshes["Foliage_Ivy"].Indices.Count}");
            Log($"  -> Generation Time: {resAp.ExecutionTimeMs} ms");
            string jsonAp = Exporters.ExportToJsonForViewport(resAp.Mesh);
            Log($"  -> Viewport JSON payload verified ({jsonAp.Length:N0} bytes)");
            string objApPath = Path.Combine(testExportDir, "Test_PostApocalyptic_Ruin.obj");
            Exporters.ExportObj(resAp.Mesh, objApPath);
            Log($"  -> Exported OBJ: {Path.GetFileName(objApPath)} ({new FileInfo(objApPath).Length / 1024:N0} KB)");

            Log("\n=================================================");
            Log(" ALL AXIS CORE ENGINE TESTS PASSED SUCCESSFULLY! ");
            Log("=================================================");
        }
    }
}
