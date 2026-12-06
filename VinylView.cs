using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace IslandPlayer
{
    /// <summary>
    /// Płyta winylowa do pełnego ekranu: czarna płyta z rowkami, okładka jako naklejka na środku.
    /// Kręci się, gdy gra muzyka, i płynnie zwalnia przy pauzie. Odblask światła stoi w miejscu (jak na prawdziwej płycie).
    /// </summary>
    public sealed class VinylView : Grid
    {
        private readonly Grid _disc = new Grid();
        private readonly RotateTransform _rot = new RotateTransform();
        private readonly ImageBrush _label = new ImageBrush { Stretch = Stretch.UniformToFill };
        private readonly Ellipse _labelEl = new Ellipse();
        private double _speed;   // stopnie na sekundę

        public VinylView()
        {
            IsHitTestVisible = false;
            _disc.RenderTransformOrigin = new Point(0.5, 0.5);
            _disc.RenderTransform = _rot;

            // płyta: ciemny winyl z delikatnym gradientem
            _disc.Children.Add(new Ellipse
            {
                Fill = new RadialGradientBrush(new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(30, 30, 34), 0.0),
                    new GradientStop(Color.FromRgb(14, 14, 16), 0.55),
                    new GradientStop(Color.FromRgb(22, 22, 26), 0.96),
                    new GradientStop(Color.FromRgb(8, 8, 9), 1.0),
                }),
            });
            // rowki
            for (int i = 0; i < 26; i++)
            {
                double f = 0.40 + i * 0.022;
                _disc.Children.Add(new Ellipse
                {
                    Stroke = new SolidColorBrush(Color.FromArgb((byte)(i % 3 == 0 ? 34 : 18), 255, 255, 255)),
                    StrokeThickness = 0.8,
                    Tag = f,
                });
            }
            // naklejka z okładką + otwór
            _labelEl.Fill = _label;
            _labelEl.Stroke = new SolidColorBrush(Color.FromArgb(60, 0, 0, 0));
            _labelEl.StrokeThickness = 2;
            _disc.Children.Add(_labelEl);
            _disc.Children.Add(new Ellipse { Fill = Brushes.Black, Tag = -1.0 });
            Children.Add(_disc);

            // nieruchomy odblask światła
            Children.Add(new Ellipse
            {
                Fill = new LinearGradientBrush(new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.30),
                    new GradientStop(Color.FromArgb(28, 255, 255, 255), 0.45),
                    new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.55),
                    new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.70),
                    new GradientStop(Color.FromArgb(18, 255, 255, 255), 0.80),
                    new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.90),
                }, new Point(0, 0), new Point(1, 1)),
            });
            // cień pod płytą
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 60, ShadowDepth = 16, Opacity = 0.55, Direction = 270, Color = Colors.Black };
            SizeChanged += (s, e) => LayoutRings();
        }

        public ImageSource Cover
        {
            set
            {
                _label.ImageSource = value;
                _labelEl.Fill = value != null ? _label : (Brush)new SolidColorBrush(Color.FromRgb(200, 40, 60));
            }
        }

        private void LayoutRings()
        {
            double d = Math.Min(ActualWidth, ActualHeight);
            foreach (UIElement c in _disc.Children)
            {
                if (!(c is Ellipse e)) continue;
                if (e == _labelEl) { e.Width = e.Height = d * 0.36; continue; }
                if (e.Tag is double f)
                {
                    if (f < 0) { e.Width = e.Height = d * 0.03; continue; }
                    e.Width = e.Height = d * f;
                    e.HorizontalAlignment = HorizontalAlignment.Center;
                    e.VerticalAlignment = VerticalAlignment.Center;
                }
            }
        }

        /// <summary>Co klatkę: 33⅓ obrotu na minutę, z rozpędzaniem i hamowaniem.</summary>
        public void Tick(double dt, bool playing)
        {
            double target = playing ? 200 : 0;   // 33⅓ obr/min = 200°/s
            _speed += (target - _speed) * Math.Min(1, dt * (playing ? 1.6 : 1.1));
            _rot.Angle = (_rot.Angle + _speed * dt) % 360;
        }
    }
}
