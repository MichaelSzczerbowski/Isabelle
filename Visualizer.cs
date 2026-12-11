using System;
using System.Windows;
using System.Windows.Media;
using NAudio.Wave;

namespace IslandPlayer
{
    /// <summary>
    /// Widmo dźwięku, który gra na komputerze (przechwytywanie „loopback” z głośników) - do wizualizacji.
    /// Działa tylko, gdy wizualizacja jest na ekranie; poza tym nic nie nagrywa i nie zużywa procesora.
    /// </summary>
    public static class Spectrum
    {
        public const int Bands = 64;
        private const int N = 2048;
        private static WasapiLoopbackCapture _cap;
        private static readonly float[] Ring = new float[N];
        private static int _ringPos, _users;
        private static readonly object Lock = new object();
        private static readonly double[] Smooth = new double[Bands];
        private static readonly double[] Re = new double[N], Im = new double[N];
        private static int _rate = 48000;

        public static void Start()
        {
            lock (Lock)
            {
                if (_users++ > 0) return;
                try
                {
                    _cap = new WasapiLoopbackCapture();
                    _rate = _cap.WaveFormat.SampleRate;
                    _cap.DataAvailable += OnData;
                    _cap.StartRecording();
                }
                catch (Exception ex) { Log.Info("wizualizacja: " + ex.Message); _cap = null; }
            }
        }

        public static void Stop()
        {
            lock (Lock)
            {
                if (--_users > 0) return;
                _users = 0;
                try { _cap?.StopRecording(); } catch { }
                try { _cap?.Dispose(); } catch { }
                _cap = null;
                Array.Clear(Smooth, 0, Smooth.Length);
            }
        }

        private static void OnData(object sender, WaveInEventArgs e)
        {
            var cap = _cap;
            if (cap == null) return;
            var fmt = cap.WaveFormat;
            int ch = Math.Max(1, fmt.Channels);
            bool isFloat = fmt.Encoding == WaveFormatEncoding.IeeeFloat || (fmt.Encoding == WaveFormatEncoding.Extensible && fmt.BitsPerSample == 32);
            int bytes = fmt.BitsPerSample / 8;
            int frame = bytes * ch;
            lock (Lock)
            {
                for (int i = 0; i + frame <= e.BytesRecorded; i += frame)
                {
                    float v = 0;
                    for (int c = 0; c < ch; c++)
                    {
                        int o = i + c * bytes;
                        v += isFloat ? BitConverter.ToSingle(e.Buffer, o) : bytes == 2 ? BitConverter.ToInt16(e.Buffer, o) / 32768f : 0;
                    }
                    Ring[_ringPos] = v / ch;
                    _ringPos = (_ringPos + 1) % N;
                }
            }
        }

        /// <summary>Wygładzone pasma 0..1 (od basu do sopranów, skala logarytmiczna).</summary>
        private static readonly object ReadLock = new object();

        public static double[] Read()
        {
            // ikonka przy zegarze czyta w swoim wątku, pełny ekran w wątku okna - obliczenia jedno po drugim
            lock (ReadLock) return ReadCore();
        }

        private static double[] ReadCore()
        {
            lock (Lock)
            {
                for (int i = 0; i < N; i++)
                {
                    double w = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (N - 1));   // okno Hanna
                    Re[i] = Ring[(_ringPos + i) % N] * w;
                    Im[i] = 0;
                }
            }
            Fft(Re, Im);
            double fMin = 40, fMax = Math.Min(16000, _rate / 2.0);
            for (int b = 0; b < Bands; b++)
            {
                double f0 = fMin * Math.Pow(fMax / fMin, (double)b / Bands), f1 = fMin * Math.Pow(fMax / fMin, (double)(b + 1) / Bands);
                int i0 = Math.Max(1, (int)(f0 * N / _rate)), i1 = Math.Max(i0 + 1, (int)(f1 * N / _rate));
                double m = 0;
                for (int i = i0; i < i1 && i < N / 2; i++) m = Math.Max(m, Math.Sqrt(Re[i] * Re[i] + Im[i] * Im[i]));
                double db = 20 * Math.Log10(m + 1e-9);
                double v = Math.Clamp((db + 20) / 55.0, 0, 1);     // -20..+35 dB → 0..1
                Smooth[b] = v > Smooth[b] ? v : Smooth[b] * 0.86 + v * 0.14;   // szybko w górę, powoli w dół
            }
            return Smooth;
        }

        private static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2 * Math.PI / len, wr = Math.Cos(ang), wi = Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = a + len / 2;
                        double tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - tr; im[b] = im[a] - ti;
                        re[a] += tr; im[a] += ti;
                        double ncr = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr; cr = ncr;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Wizualizacje do pełnego ekranu (i wygaszacza): słupki na dole, pierścień wokół okładki, cząsteczki.
    /// Rysowane w OnRender - jeden element, bez setek obiektów WPF.
    /// </summary>
    public sealed class VisualizerControl : FrameworkElement
    {
        public string Mode = "bars";
        public Color Accent = Colors.White;
        public Func<Point> Center;      // środek okładki (dla pierścienia)
        public double Radius = 200;     // promień okładki
        private double[] _bands = new double[Spectrum.Bands];
        private readonly Random _rnd = new Random();
        private readonly (double x, double y, double vx, double vy, double r, double life)[] _p = new (double, double, double, double, double, double)[140];
        private double _t;

        public VisualizerControl() { IsHitTestVisible = false; }

        public void Tick(double dt, bool playing)
        {
            _t += dt;
            var b = Spectrum.Read();
            if (!playing) for (int i = 0; i < _bands.Length; i++) _bands[i] *= 0.9;
            else Array.Copy(b, _bands, _bands.Length);
            if (Mode == "particles") StepParticles(dt);
            InvalidateVisual();
        }

        private double Bass()
        {
            double s = 0;
            for (int i = 0; i < 8; i++) s += _bands[i];
            return s / 8;
        }

        private void StepParticles(double dt)
        {
            double w = ActualWidth, h = ActualHeight, bass = Bass();
            for (int i = 0; i < _p.Length; i++)
            {
                var p = _p[i];
                if (p.life <= 0 || p.y < -20)
                {
                    p = (_rnd.NextDouble() * w, h + _rnd.NextDouble() * 40, (_rnd.NextDouble() - 0.5) * 20,
                         -(30 + _rnd.NextDouble() * 60), 1.5 + _rnd.NextDouble() * 3.5, 6 + _rnd.NextDouble() * 8);
                }
                double boost = 1 + bass * 5;
                p.x += (p.vx + Math.Sin(_t * 0.8 + i) * 8) * dt;
                p.y += p.vy * boost * dt;
                p.life -= dt;
                _p[i] = p;
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;
            switch (Mode)
            {
                case "bars":
                {
                    int n = _bands.Length;
                    double gap = 6, bw = (w - 160 - gap * (n - 1)) / n, x = 80;
                    var brush = new SolidColorBrush(Color.FromArgb(150, Accent.R, Accent.G, Accent.B));
                    brush.Freeze();
                    for (int i = 0; i < n; i++)
                    {
                        double bh = 6 + _bands[i] * h * 0.32;
                        dc.DrawRoundedRectangle(brush, null, new Rect(x, h - 30 - bh, Math.Max(2, bw), bh), bw / 2, bw / 2);
                        x += bw + gap;
                    }
                    break;
                }
                case "ring":
                {
                    var c = Center?.Invoke() ?? new Point(w / 2, h / 2);
                    int n = _bands.Length;
                    double r0 = Radius + Bass() * 18;
                    var pen = new Pen(new SolidColorBrush(Color.FromArgb(200, Accent.R, Accent.G, Accent.B)), 5)
                    { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                    pen.Freeze();
                    for (int i = 0; i < n * 2; i++)
                    {
                        // symetrycznie: bas na górze i na dole, soprany po bokach
                        double v = _bands[i < n ? i : 2 * n - 1 - i];
                        double a = -Math.PI / 2 + i * Math.PI / n;
                        double len = 8 + v * Radius * 0.5;
                        var dir = new Vector(Math.Cos(a), Math.Sin(a));
                        dc.DrawLine(pen, c + dir * r0, c + dir * (r0 + len));
                    }
                    break;
                }
                case "particles":
                {
                    var bass = Bass();
                    foreach (var p in _p)
                    {
                        if (p.life <= 0) continue;
                        byte a = (byte)Math.Clamp(60 + bass * 160 + Math.Min(1, p.life / 3) * 40, 0, 255);
                        var br = new SolidColorBrush(Color.FromArgb(a, Accent.R, Accent.G, Accent.B));
                        br.Freeze();
                        double r = p.r * (1 + bass * 1.5);
                        dc.DrawEllipse(br, null, new Point(p.x, p.y), r, r);
                    }
                    break;
                }
            }
        }
    }
}
