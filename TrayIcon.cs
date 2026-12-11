using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using WinForms = System.Windows.Forms;

namespace IslandPlayer
{
    /// <summary>Ikona w zasobniku obok zegara: ustawienia, autostart, zamykanie.</summary>
    public sealed class TrayIcon : IDisposable
    {
        private readonly WinForms.NotifyIcon _icon;
        private readonly Icon _image;

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);

        private Action _balloonClick;       // co robi kliknięcie dymka (aktualizacja / nowość)
        private System.Windows.Window _menuHost;

        // ikonki menu (24×24, linie)
        private const string NoteIcon = "M9,18 V5 L20,3 V16 M9,18 A3,3 0 1 1 3,18 A3,3 0 1 1 9,18 M20,16 A3,3 0 1 1 14,16 A3,3 0 1 1 20,16";
        private const string ChartIcon = "M4,20.5 H20 M7,17 V11 M12,17 V5 M17,17 V13";
        private const string PartyIcon = "M3,21 L8.5,7.5 L16.5,15.5 Z M14,3.5 L14.6,6 M20.5,3.5 L18.2,5.8 M20.5,10 L18,10.6 M15.5,8.5 L20,4";
        private const string PhoneIcon = "M7,2.5 H17 V21.5 H7 Z M10.5,18.5 H13.5";
        private const string GearIcon = "M12,9 A3,3 0 1 0 12,15 A3,3 0 1 0 12,9 Z M12,2 V5 M12,19 V22 M2,12 H5 M19,12 H22 M4.9,4.9 L7,7 M17,17 L19.1,19.1 M4.9,19.1 L7,17 M17,7 L19.1,4.9";
        private const string StartIcon = "M3,5 H21 V19 H3 Z M3,15 H21 M7,17 H7.5";
        private const string BugIcon = "M8,9 H16 V14 A4,4 0 0 1 8,14 Z M9,9 A3,3 0 0 1 15,9 M12,11 V18 M4,11 L8,12 M20,11 L16,12 M4,15.5 H8 M20,15.5 H16 M5,20.5 L8.6,17.5 M19,20.5 L15.4,17.5";
        private const string UpdateIcon = "M12,3 V15 M7,10 L12,15 L17,10 M4,16.5 V20 H20 V16.5";
        private const string PowerIcon = "M12,3 V11 M7.1,6.2 A7.5,7.5 0 1 0 16.9,6.2";

        public TrayIcon()
        {
            _image = MakeIcon();
            _icon = new WinForms.NotifyIcon
            {
                Icon = _image,
                Text = "Isabelle",
                Visible = true,
            };
            _icon.MouseClick += (s, e) =>
            {
                if (e.Button == WinForms.MouseButtons.Left) App.ShowSettings();
            };
            // prawy przycisk: menu w stylu Isabelle (szkło, ikonki), zamiast szarego menu Windows
            _icon.MouseUp += (s, e) =>
            {
                if (e.Button == WinForms.MouseButtons.Right) ShowMenu();
            };
            _icon.BalloonTipClicked += (s, e) => _balloonClick?.Invoke();
            // animowana ikonka: skaczące słupki w rytm muzyki, gdy coś gra.
            // Liczy i podmienia ikonkę osobny wątek - okno Isabelle i wyspa nie czekają na Windows przy każdej klatce.
            _state = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _state.Tick += (s, e) => ReadState();
            _state.Start();
            ReadState();
            _animThread = new System.Threading.Thread(AnimLoop) { IsBackground = true, Name = "tray-anim", Priority = System.Threading.ThreadPriority.BelowNormal };
            _animThread.Start();
            NewReleases.Found += r => App.Current?.Dispatcher.BeginInvoke(new Action(() => ShowRelease(r)));
            ConcertService.Found += c => App.Current?.Dispatcher.BeginInvoke(new Action(() => ShowConcert(c)));
        }

        private void ShowMenu()
        {
            try { _menuHost?.Close(); } catch { }
            // niewidoczne okienko przy kursorze - kotwica menu; aktywne, żeby klik gdziekolwiek indziej zamykał menu
            var pos = WinForms.Cursor.Position;
            var host = new System.Windows.Window
            {
                WindowStyle = System.Windows.WindowStyle.None, AllowsTransparency = true, Background = System.Windows.Media.Brushes.Transparent,
                ShowInTaskbar = false, Topmost = true, Width = 1, Height = 1, ResizeMode = System.Windows.ResizeMode.NoResize,
                WindowStartupLocation = System.Windows.WindowStartupLocation.Manual, Content = new System.Windows.Controls.Border(),
            };
            host.SourceInitialized += (s, e) =>
            {
                // pozycja w pikselach ekranu → jednostki WPF (skalowanie ekranu)
                var src = System.Windows.PresentationSource.FromVisual(host);
                double sx = src?.CompositionTarget?.TransformFromDevice.M11 ?? 1, sy = src?.CompositionTarget?.TransformFromDevice.M22 ?? 1;
                host.Left = pos.X * sx;
                host.Top = pos.Y * sy;
            };
            _menuHost = host;
            host.Show();
            host.Activate();

            var accent = new System.Windows.Media.SolidColorBrush(App.Island?.AccentColor ?? System.Windows.Media.Color.FromRgb(255, 92, 160));
            var m = new GlassMenu(accent);
            m.Header("Isabelle " + UpdateService.Current.ToString(3));
            var up = UpdateService.Available;
            if (up != null)
                m.Item(L.T("Zainstaluj aktualizację ", "Install update ") + up.Version.ToString(3), UpdateIcon, async () => await UpdateService.InstallAsync(UpdateService.Available));
            m.Item(L.T("Moja muzyka i radio", "My music and radio"), NoteIcon, () => LibraryWindow.ShowWindow());
            m.Item(L.T("Pomoc i skróty", "Help and shortcuts"), BugIcon, () => HelpWindow.ShowWindow());
            m.Item("Isabelle Wrapped", ChartIcon, () => WrappedWindow.ShowWindow());
            m.Item(PartyServer.Running ? L.T("Tryb imprezy (włączony)", "Party mode (on)") : L.T("Tryb imprezy", "Party mode"), PartyIcon, () => PartyWindow.ShowWindow());
            m.Item(L.T("Isabelle w telefonie", "Isabelle on your phone"), PhoneIcon, () => CompanionWindow.ShowWindow());
            m.Separator();
            m.Item(L.T("Ustawienia", "Settings"), GearIcon, () => App.ShowSettings());
            m.Check(L.T("Uruchamiaj z Windows", "Start with Windows"), StartIcon, Autostart.IsEnabled, v => Autostart.Set(v));
            m.Item(L.T("Zgłoś błąd…", "Report a bug…"), BugIcon, () => BugReportWindow.ShowWindow());
            m.Separator();
            m.Item(L.T("Zamknij Isabelle", "Quit Isabelle"), PowerIcon, () => App.Quit(), danger: true);
            m.Closed += (s, e) => { try { host.Close(); } catch { } if (_menuHost == host) _menuHost = null; };
            m.Show((System.Windows.UIElement)host.Content, atMouse: true);
        }

        /// <summary>Dymek "dostępna nowa wersja" (kliknięcie = instalacja).</summary>
        public void ShowUpdate(UpdateInfo info)
        {
            if (info == null) return;
            _balloonClick = async () => await UpdateService.InstallAsync(UpdateService.Available);
            _icon.ShowBalloonTip(8000, "Isabelle " + info.Version.ToString(3),
                L.T("Dostępna nowa wersja. Kliknij, aby zaktualizować.", "A new version is available. Click to update."),
                WinForms.ToolTipIcon.Info);
        }

        /// <summary>Dymek „nowość od Twojego artysty” (kliknięcie = otwórz w Spotify).</summary>
        public void ShowRelease(Release r)
        {
            if (r == null) return;
            _balloonClick = () => NewReleases.Open(r);
            _icon.ShowBalloonTip(8000, (r.Single ? L.T("Nowy singiel: ", "New single: ") : L.T("Nowy album: ", "New album: ")) + r.Artist,
                r.Album + L.T(" - kliknij, aby posłuchać", " - click to listen"), WinForms.ToolTipIcon.Info);
        }

        /// <summary>Dymek „koncert Twojego artysty w okolicy” (kliknięcie = bilety).</summary>
        public void ShowConcert(Concert c)
        {
            if (c == null) return;
            _balloonClick = () => ConcertService.Open(c);
            string when = DateTime.TryParse(c.Date, out var d) ? d.ToString("d MMMM", L.En ? new System.Globalization.CultureInfo("en-US") : new System.Globalization.CultureInfo("pl-PL")) : c.Date;
            _icon.ShowBalloonTip(9000, L.T("Koncert: ", "Concert: ") + c.Artist,
                when + " · " + c.City + (string.IsNullOrEmpty(c.Venue) ? "" : ", " + c.Venue) + L.T(" - kliknij po bilety", " - click for tickets"), WinForms.ToolTipIcon.Info);
        }

        /// <summary>Czarna "wyspa" z zieloną kropką, rysowana w kodzie (bez plików graficznych).</summary>
        /// <summary>Logo Isabelle (słupki, jeden różowy): z pliku .exe, a gdyby się nie dało - rysowane w kodzie.</summary>
        private static Icon MakeIcon()
        {
            try
            {
                var fromExe = Icon.ExtractAssociatedIcon(Environment.ProcessPath);
                if (fromExe != null) return fromExe;
            }
            catch { }

            using (var bmp = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (var bg = new SolidBrush(Color.FromArgb(255, 14, 14, 16)))
                    using (var path = RoundRect(new RectangleF(0, 0, 32, 32), 8))
                        g.FillPath(bg, path);
                    float[] hs = { 8.5f, 16.5f, 12.5f, 6f };
                    for (int i = 0; i < 4; i++)
                    {
                        var c = i == 1 ? Color.FromArgb(255, 255, 92, 160) : Color.White;
                        float x = 6.5f + i * 5.2f, h = hs[i];
                        using (var b = new SolidBrush(c))
                        using (var bar = RoundRect(new RectangleF(x, 16 - h / 2, 3.6f, h), 1.8f))
                            g.FillPath(b, bar);
                    }
                }
                IntPtr h2 = bmp.GetHicon();
                var icon = (Icon)Icon.FromHandle(h2).Clone();
                DestroyIcon(h2);
                return icon;
            }
        }

        private static GraphicsPath RoundRect(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // ================= animowana ikonka =================
        // Stan z wątku okna (co 0,4 s), a animacja w osobnym wątku. Klatki są w pamięci (każdy słupek ma
        // 13 wysokości), więc nie rysujemy ikonki od nowa, a Windows dostaje nową ikonkę tylko, gdy coś się zmieniło.
        private readonly System.Windows.Threading.DispatcherTimer _state;
        private readonly System.Threading.Thread _animThread;
        private volatile bool _wantAnim, _stop;
        private int _accentArgb = unchecked((int)0xFFFF5CA0);
        private readonly double[] _bars = new double[4];
        private double _phase;
        private bool _spectrumOn, _animShown;
        private int _lastKey = -1;
        private const int Levels = 13;
        private readonly System.Collections.Generic.Dictionary<int, Icon> _frames = new System.Collections.Generic.Dictionary<int, Icon>();
        private int _framesAccent;
        private static readonly int[][] BandRanges = { new[] { 1, 6 }, new[] { 7, 18 }, new[] { 19, 34 }, new[] { 35, 54 } };

        private void ReadState()
        {
            _wantAnim = App.Config.TrayAnimation && !Power.Saving && (App.Island?.PlayingNow ?? false);
            var acc = App.Island?.AccentColor ?? System.Windows.Media.Color.FromRgb(255, 92, 160);
            _accentArgb = unchecked((int)(0xFF000000u | ((uint)acc.R << 16) | ((uint)acc.G << 8) | acc.B));
        }

        private void AnimLoop()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (!_stop)
            {
                long start = sw.ElapsedMilliseconds;
                try { AnimStep(); } catch (Exception ex) { Log.Info("ikonka: " + ex.Message); }
                long wait = 33 - (sw.ElapsedMilliseconds - start);       // równe ~30 klatek na sekundę
                System.Threading.Thread.Sleep((int)Math.Max(8, wait));
            }
        }

        private void AnimStep()
        {
            if (!_wantAnim)
            {
                if (_spectrumOn) { Spectrum.Stop(); _spectrumOn = false; }
                if (!_animShown) { System.Threading.Thread.Sleep(200); return; }
                // pauza: słupki opadają i wraca zwykła ikona
                bool any = false;
                for (int i = 0; i < 4; i++) { _bars[i] *= 0.82; any |= _bars[i] > 0.04; }
                if (any) { Show(); return; }
                try { _icon.Icon = _image; } catch { }
                _animShown = false;
                _lastKey = -1;
                return;
            }
            if (!_spectrumOn) { Spectrum.Start(); _spectrumOn = true; }
            _phase += 0.033;
            double[] bands = null;
            try { bands = Spectrum.Read(); } catch { }
            double total = 0;
            var target = new double[4];
            for (int i = 0; i < 4; i++)
            {
                double v = 0;
                if (bands != null)
                {
                    int a = BandRanges[i][0], b = Math.Min(BandRanges[i][1], bands.Length - 1);
                    for (int k = a; k <= b; k++) v = Math.Max(v, bands[k]);
                }
                target[i] = v;
                total += v;
            }
            // brak dźwięku z karty (np. słuchawki Bluetooth bez nasłuchu) - spokojna fala, żeby ikona i tak żyła
            if (total < 0.08)
                for (int i = 0; i < 4; i++) target[i] = 0.35 + 0.3 * Math.Sin(_phase * (2.1 + i * 0.7) + i * 1.3);
            for (int i = 0; i < 4; i++)
                // szybko w górę (od razu na uderzenie), płynnie w dół
                _bars[i] = target[i] > _bars[i] ? _bars[i] + (target[i] - _bars[i]) * 0.85 : _bars[i] + (target[i] - _bars[i]) * 0.35;
            Show();
        }

        /// <summary>Ikonka dla obecnych wysokości słupków - z pamięci, a do Windowsa tylko, gdy się zmieniła.</summary>
        private void Show()
        {
            int accent = _accentArgb;
            if (accent != _framesAccent)
            {
                foreach (var f in _frames.Values) f.Dispose();
                _frames.Clear();
                _framesAccent = accent;
                _lastKey = -1;
            }
            int key = 0;
            for (int i = 0; i < 4; i++) key = key * Levels + (int)Math.Round(Math.Clamp(_bars[i], 0, 1) * (Levels - 1));
            if (key == _lastKey) return;
            if (!_frames.TryGetValue(key, out var icon))
            {
                if (_frames.Count > 900)                         // pamięć klatek nie rośnie bez końca
                {
                    foreach (var f in _frames.Values) if (!ReferenceEquals(f, _icon.Icon)) f.Dispose();
                    _frames.Clear();
                }
                icon = Render(key, Color.FromArgb(accent));
                if (icon == null) return;
                _frames[key] = icon;
            }
            try { _icon.Icon = icon; } catch { }
            _lastKey = key;
            _animShown = true;
        }

        private static Icon Render(int key, Color accent)
        {
            var lv = new int[4];
            for (int i = 3; i >= 0; i--) { lv[i] = key % Levels; key /= Levels; }
            using var bmp = new Bitmap(32, 32);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var bg = new SolidBrush(Color.FromArgb(255, 14, 14, 16)))
                using (var path = RoundRect(new RectangleF(0, 0, 32, 32), 8))
                    g.FillPath(bg, path);
                for (int i = 0; i < 4; i++)
                {
                    float h = 4f + lv[i] * (20f / (Levels - 1));
                    float x = 6.5f + i * 5.2f;
                    using var b = new SolidBrush(i == 1 ? accent : Color.White);
                    using var bar = RoundRect(new RectangleF(x, 16 - h / 2, 3.6f, h), 1.8f);
                    g.FillPath(b, bar);
                }
            }
            IntPtr hIcon = bmp.GetHicon();
            var icon = (Icon)Icon.FromHandle(hIcon).Clone();
            DestroyIcon(hIcon);
            return icon;
        }

        public void Dispose()
        {
            _state.Stop();
            _stop = true;
            try { _animThread.Join(500); } catch { }
            if (_spectrumOn) { Spectrum.Stop(); _spectrumOn = false; }
            foreach (var f in _frames.Values) f.Dispose();
            _frames.Clear();
            _icon.Visible = false;
            _icon.Dispose();
            _image.Dispose();
        }
    }
}
