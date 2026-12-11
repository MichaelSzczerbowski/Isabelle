using System;
using System.Windows;
using System.Windows.Media;

namespace IslandPlayer
{
    /// <summary>Motyw sezonowy: zimowy / świąteczny (domyślnie sam włącza się od 1 grudnia do 6 stycznia).</summary>
    public static class Seasonal
    {
        public static bool Winter
        {
            get
            {
                string m = App.Config?.SeasonalTheme ?? "auto";
                if (m == "on") return true;
                if (m == "off") return false;
                var d = DateTime.Now;
                return d.Month == 12 || (d.Month == 1 && d.Day <= 6);
            }
        }
    }

    /// <summary>
    /// Padający śnieg - delikatne płatki o różnej wielkości, kołyszące się na boki.
    /// Rysowany w OnRender; liczy się tylko, gdy jest widoczny (Active), więc nie obciąża komputera w tle.
    /// </summary>
    public sealed class SnowLayer : FrameworkElement
    {
        private readonly Random _rnd = new Random();
        private (double x, double y, double r, double speed, double sway, double phase)[] _f;
        private DateTime _last = DateTime.UtcNow;
        private bool _hooked;
        public int Count = 70;
        public double Strength = 1;          // przezroczystość płatków (0..1)
        public Func<bool> Active = () => true;

        // klatki rysujemy tylko, gdy śnieg naprawdę widać - samo podpięcie pod Rendering kazałoby WPF
        // odświeżać okno 60 razy na sekundę cały czas (wyspa siedzi w tle cały dzień)
        private readonly System.Windows.Threading.DispatcherTimer _check = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };

        public SnowLayer()
        {
            IsHitTestVisible = false;
            _check.Tick += (s, e) => Hook(ShouldRun());
            Loaded += (s, e) => { _check.Start(); Hook(ShouldRun()); };
            Unloaded += (s, e) => { _check.Stop(); Hook(false); };
        }

        private bool ShouldRun() => Seasonal.Winter && !Power.Saving && IsVisible && ActualWidth >= 20 && Active();

        private void Hook(bool on)
        {
            if (on == _hooked) return;
            _hooked = on;
            if (on) { _last = DateTime.UtcNow; CompositionTarget.Rendering += OnFrame; }
            else
            {
                CompositionTarget.Rendering -= OnFrame;
                if (_f != null) { _f = null; InvalidateVisual(); }
            }
        }

        private void Seed()
        {
            double w = Math.Max(1, ActualWidth), h = Math.Max(1, ActualHeight);
            _f = new (double, double, double, double, double, double)[Count];
            for (int i = 0; i < Count; i++) _f[i] = NewFlake(w, h, true);
        }

        private (double, double, double, double, double, double) NewFlake(double w, double h, bool anywhere)
        {
            double r = 0.8 + Math.Pow(_rnd.NextDouble(), 2) * 2.6;      // większość małych, kilka dużych
            return (_rnd.NextDouble() * w, anywhere ? _rnd.NextDouble() * h : -6, r,
                    12 + r * 9 + _rnd.NextDouble() * 10, 6 + _rnd.NextDouble() * 14, _rnd.NextDouble() * 6.28);
        }

        private void OnFrame(object sender, EventArgs e)
        {
            var now = DateTime.UtcNow;
            double dt = Math.Min(0.1, (now - _last).TotalSeconds);
            _last = now;
            if (!ShouldRun()) { Hook(false); return; }
            double w = ActualWidth, h = ActualHeight;
            if (_f == null || _f.Length != Count) Seed();
            for (int i = 0; i < _f.Length; i++)
            {
                var f = _f[i];
                f.y += f.speed * dt * Math.Max(0.4, h / 400);
                f.phase += dt * 0.9;
                if (f.y > h + 6) f = NewFlake(w, h, false);
                _f[i] = f;
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (_f == null) return;
            foreach (var f in _f)
            {
                byte a = (byte)Math.Clamp((90 + f.r * 45) * Strength, 0, 255);
                var b = new SolidColorBrush(Color.FromArgb(a, 255, 255, 255));
                b.Freeze();
                dc.DrawEllipse(b, null, new Point(f.x + Math.Sin(f.phase) * f.sway, f.y), f.r, f.r);
            }
        }
    }
}
