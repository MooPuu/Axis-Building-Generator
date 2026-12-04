using System;
using System.Collections.Generic;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AxisBuildingGenerator
{
    public class CustomFootprintWindow : Window
    {
        private readonly Canvas _canvas;
        private readonly TextBlock _statusText;
        private readonly List<Vector2> _points = new List<Vector2>();
        private const float PixelsPerMeter = 10.0f; // 440px canvas = 44m x 44m (-22..+22)
        private const float CanvasCenter = 220.0f;

        public List<Vector2> ResultPolygon { get; private set; } = new List<Vector2>();

        public CustomFootprintWindow(List<Vector2>? existingPoints = null)
        {
            Title = "Custom 2D Footprint Polygon Editor (Click to Place Vertices)";
            Width = 500;
            Height = 580;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            Background = new SolidColorBrush(Color.FromRgb(20, 23, 28));
            Foreground = Brushes.White;

            if (existingPoints != null && existingPoints.Count >= 3)
            {
                _points.AddRange(existingPoints);
            }
            else
            {
                // Default pentagon starter
                _points.Add(new Vector2(-10, -8));
                _points.Add(new Vector2(10, -8));
                _points.Add(new Vector2(12, 4));
                _points.Add(new Vector2(0, 12));
                _points.Add(new Vector2(-12, 4));
            }

            var root = new StackPanel { Margin = new Thickness(14) };

            _statusText = new TextBlock
            {
                Text = "Left-click on grid to add vertex (1m snap). Right-click removes last vertex.",
                Foreground = new SolidColorBrush(Color.FromRgb(160, 175, 195)),
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 8)
            };
            root.Children.Add(_statusText);

            var border = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(0, 152, 255)),
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(Color.FromRgb(14, 16, 20)),
                Width = 440,
                Height = 440
            };

            _canvas = new Canvas { Width = 440, Height = 440, Background = Brushes.Transparent, Cursor = Cursors.Cross };
            _canvas.MouseLeftButtonDown += OnCanvasLeftClick;
            _canvas.MouseRightButtonDown += OnCanvasRightClick;
            border.Child = _canvas;
            root.Children.Add(border);

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            var btnClear = MakeButton("Clear All", () => { _points.Clear(); Redraw(); });
            var btnUndo = MakeButton("Undo Pt", () => { if (_points.Count > 0) { _points.RemoveAt(_points.Count - 1); Redraw(); } });
            var btnCancel = MakeButton("Cancel", () => { DialogResult = false; Close(); });
            var btnApply = MakeButton("Apply Footprint", () =>
            {
                if (_points.Count < 3)
                {
                    MessageBox.Show("Please place at least 3 vertices to form a closed building footprint.", "Custom Footprint", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                ResultPolygon = new List<Vector2>(_points);
                DialogResult = true;
                Close();
            }, isPrimary: true);

            btnRow.Children.Add(btnClear);
            btnRow.Children.Add(btnUndo);
            btnRow.Children.Add(btnCancel);
            btnRow.Children.Add(btnApply);
            root.Children.Add(btnRow);

            Content = root;
            Redraw();
        }

        private Button MakeButton(string text, Action onClick, bool isPrimary = false)
        {
            var b = new Button
            {
                Content = text,
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(6, 0, 0, 0),
                Background = new SolidColorBrush(isPrimary ? Color.FromRgb(0, 122, 204) : Color.FromRgb(34, 39, 48)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(isPrimary ? Color.FromRgb(0, 180, 255) : Color.FromRgb(60, 68, 82)),
                Cursor = Cursors.Hand
            };
            b.Click += (s, e) => onClick();
            return b;
        }

        private void OnCanvasLeftClick(object sender, MouseButtonEventArgs e)
        {
            Point pt = e.GetPosition(_canvas);
            float mx = (float)Math.Round((pt.X - CanvasCenter) / PixelsPerMeter);
            float mz = (float)Math.Round((pt.Y - CanvasCenter) / PixelsPerMeter);
            _points.Add(new Vector2(mx, mz));
            Redraw();
        }

        private void OnCanvasRightClick(object sender, MouseButtonEventArgs e)
        {
            if (_points.Count > 0)
            {
                _points.RemoveAt(_points.Count - 1);
                Redraw();
            }
        }

        private void Redraw()
        {
            _canvas.Children.Clear();

            // Draw 2m Grid Lines
            var gridBrush = new SolidColorBrush(Color.FromRgb(32, 37, 45));
            var axisBrush = new SolidColorBrush(Color.FromRgb(55, 70, 90));
            for (int m = -20; m <= 20; m += 2)
            {
                float px = CanvasCenter + m * PixelsPerMeter;
                _canvas.Children.Add(new Line { X1 = px, Y1 = 0, X2 = px, Y2 = 440, Stroke = m == 0 ? axisBrush : gridBrush, StrokeThickness = m == 0 ? 1.5 : 0.8 });
                _canvas.Children.Add(new Line { X1 = 0, Y1 = px, X2 = 440, Y2 = px, Stroke = m == 0 ? axisBrush : gridBrush, StrokeThickness = m == 0 ? 1.5 : 0.8 });
            }

            if (_points.Count >= 2)
            {
                var poly = new Polygon
                {
                    Stroke = new SolidColorBrush(Color.FromRgb(0, 208, 255)),
                    StrokeThickness = 2.0,
                    Fill = new SolidColorBrush(Color.FromArgb(45, 0, 152, 255))
                };
                foreach (var p in _points)
                {
                    poly.Points.Add(new Point(CanvasCenter + p.X * PixelsPerMeter, CanvasCenter + p.Y * PixelsPerMeter));
                }
                _canvas.Children.Add(poly);
            }

            for (int i = 0; i < _points.Count; i++)
            {
                var p = _points[i];
                double x = CanvasCenter + p.X * PixelsPerMeter;
                double y = CanvasCenter + p.Y * PixelsPerMeter;
                var dot = new Ellipse
                {
                    Width = 9,
                    Height = 9,
                    Fill = i == 0 ? Brushes.Orange : new SolidColorBrush(Color.FromRgb(0, 220, 255))
                };
                Canvas.SetLeft(dot, x - 4.5);
                Canvas.SetTop(dot, y - 4.5);
                _canvas.Children.Add(dot);
            }

            _statusText.Text = $"Vertices: {_points.Count} (min 3). Left-click adds vertex (1m grid snap), right-click removes last.";
        }
    }
}
