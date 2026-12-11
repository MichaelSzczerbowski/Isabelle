using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace IslandPlayer
{
    /// <summary>
    /// Ustawienia w stylu odtwarzacza: czarne szkło, rozmyta okładka w tle, akcent w kolorze okładki,
    /// boczne menu. Wszystko budowane w kodzie. Przy pierwszym uruchomieniu - ekran powitalny.
    /// </summary>
    public sealed class SettingsWindow : Window
    {
        private static int _lastPage;

        private static readonly Brush TextSub = Hex("#8CFFFFFF");
        private static readonly Brush Glass = Hex("#0DFFFFFF");
        private static readonly Brush GlassHover = Hex("#17FFFFFF");
        private static readonly Brush Hairline = Hex("#12FFFFFF");

        private readonly Color _accent;
        private readonly SolidColorBrush _accentBrush;
        private readonly TextBlock _pageTitle = new TextBlock { FontSize = 26, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
        private readonly ScrollViewer _scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        };
        private readonly List<Border> _navItems = new List<Border>();
        private readonly Grid _clipHost = new Grid();
        private readonly RectangleGeometry _clip = new RectangleGeometry { RadiusX = 24, RadiusY = 24 };

        private (string pl, string en, string icon, Func<StackPanel> build)[] _pages;
        private Action<Key, ModifierKeys> _capture;
        private Action _cancelCapture;

        public SettingsWindow(bool welcome)
        {
            Title = L.T("Isabelle – ustawienia", "Isabelle – settings");
            Width = 780;
            Height = 560;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
            Foreground = Brushes.White;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            // kolor i okładka z wyspy - ustawienia wyglądają jak odtwarzacz
            var isl = App.Island;
            Color acc = isl?.AccentColor ?? Color.FromRgb(30, 215, 96);
            _accent = acc;
            _accentBrush = new SolidColorBrush(acc);
            _accentBrush.Freeze();

            _pages = new (string, string, string, Func<StackPanel>)[]
            {
                ("Odtwarzacz", "Player", IconNote, PagePlayer),
                ("Wygląd", "Appearance", IconSparkle, PageLook),
                ("Personalizacja", "Customize", IconPalette, PageCustomize),
                ("Dźwięk", "Sound", IconSound, PageSound),
                ("Dodatki", "Extras", IconBolt, PageExtras),
                ("System", "System", IconSliders, PageSystem),
                ("Aktualizacje", "Updates", IconUpdate, PageUpdates),
            };

            Content = BuildShell(isl?.CoverImage);
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            // nagrywanie skrótu: następne naciśnięcie klawiszy trafia do wybranego wiersza
            PreviewKeyDown += (s, e) =>
            {
                if (_capture == null) return;
                e.Handled = true;
                Key k = e.Key == Key.System ? e.SystemKey : e.Key;
                _capture(k, Keyboard.Modifiers);
            };
            if (welcome) ShowWelcome();
            else ShowPage(_lastPage);
            A11y.ApplyTextScale(this);
        }

        // ============================ szkielet okna ============================
        private UIElement BuildShell(BitmapSource cover)
        {
            var outer = new Grid { Margin = new Thickness(18) };

            outer.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(24),
                Background = Brushes.Black,
                Opacity = 0.55,
                Margin = new Thickness(6, 12, 6, 0),
                Effect = new BlurEffect { Radius = 22, RenderingBias = RenderingBias.Performance },
                IsHitTestVisible = false,
            });

            var card = new Border
            {
                CornerRadius = new CornerRadius(24),
                Background = Hex("#0B0B0D"),
                BorderBrush = Hex("#1CFFFFFF"),
                BorderThickness = new Thickness(1),
                Child = _clipHost,
            };
            outer.Children.Add(card);
            _clipHost.Clip = _clip;
            _clipHost.SizeChanged += (s, e) => _clip.Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height);

            // rozmyta okładka w tle (jak w odtwarzaczu)
            if (cover != null && App.Config.AlbumBackground)
            {
                _clipHost.Children.Add(new Image
                {
                    Source = cover,
                    Stretch = Stretch.UniformToFill,
                    Opacity = 0.5,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = new ScaleTransform(1.35, 1.35),
                    Effect = new BlurEffect { Radius = 90, RenderingBias = RenderingBias.Performance },
                    IsHitTestVisible = false,
                });
            }
            else
            {
                // bez okładki: delikatna poświata w kolorze akcentu
                var glow = new RadialGradientBrush(Color.FromArgb(70, _accent.R, _accent.G, _accent.B), Colors.Transparent)
                {
                    Center = new Point(0.15, 0.1), GradientOrigin = new Point(0.15, 0.1), RadiusX = 0.8, RadiusY = 0.9,
                };
                _clipHost.Children.Add(new Border { Background = glow, IsHitTestVisible = false });
            }
            _clipHost.Children.Add(new Border
            {
                Background = new LinearGradientBrush(Color.FromArgb(0xB8, 11, 11, 13), Color.FromArgb(0xF0, 11, 11, 13), 0),
                IsHitTestVisible = false,
            });

            var layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _clipHost.Children.Add(layout);

            // ---- lewy pasek ----
            var side = new DockPanel { Margin = new Thickness(18, 20, 10, 18), LastChildFill = false };
            layout.Children.Add(side);
            var sideBg = new Border { Background = Hex("#08FFFFFF"), IsHitTestVisible = false };
            layout.Children.Insert(0, sideBg);
            layout.Children.Add(new Border { Width = 1, Background = Hairline, HorizontalAlignment = HorizontalAlignment.Right, IsHitTestVisible = false });

            var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 18), Background = Brushes.Transparent };
            brand.MouseLeftButtonDown += Drag;
            brand.Children.Add(MiniIsland());
            brand.Children.Add(new TextBlock
            {
                Text = "Isabelle", FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
            DockPanel.SetDock(brand, Dock.Top);
            side.Children.Add(brand);

            var now = NowPlayingCard(cover);
            DockPanel.SetDock(now, Dock.Top);
            side.Children.Add(now);

            for (int i = 0; i < _pages.Length; i++)
            {
                var item = NavItem(i);
                DockPanel.SetDock(item, Dock.Top);
                side.Children.Add(item);
                _navItems.Add(item);
            }

            // bez marginesu (wcześniej ujemny margines przycisku ucinał mu prawy brzeg)
            var footer = new StackPanel();
            // zaproszenie na nasz serwer Discord
            var invite = new Border
            {
                CornerRadius = new CornerRadius(12), Background = Hex("#5865F2"), Padding = new Thickness(12, 9, 12, 10),
                Margin = new Thickness(0, 0, 0, 14), Cursor = Cursors.Hand, ToolTip = "discord.gg/ueUYTw8ry6",
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1),
            };
            var inviteText = new StackPanel();
            inviteText.Children.Add(new TextBlock { Text = L.T("Dołącz do Discorda", "Join our Discord"), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White });
            inviteText.Children.Add(new TextBlock { Text = L.T("pomoc, pomysły i nowości", "help, ideas and news"), FontSize = 11, Foreground = Hex("#D9FFFFFF"), Margin = new Thickness(0, 1, 0, 0) });
            var inviteRow = new StackPanel { Orientation = Orientation.Horizontal };
            inviteRow.Children.Add(new Path
            {
                // logo Discorda
                Data = Geometry.Parse("M107.7,8.07A105.15,105.15,0,0,0,81.47,0a72.06,72.06,0,0,0-3.36,6.83A97.68,97.68,0,0,0,49,6.83,72.37,72.37,0,0,0,45.64,0,105.89,105.89,0,0,0,19.39,8.09C2.79,32.65-1.71,56.6.54,80.21h0A105.73,105.73,0,0,0,32.71,96.36,77.7,77.7,0,0,0,39.6,85.25a68.42,68.42,0,0,1-10.85-5.18c.91-.66,1.8-1.34,2.66-2a75.57,75.57,0,0,0,64.32,0c.87.71,1.76,1.39,2.66,2a68.68,68.68,0,0,1-10.87,5.19,77,77,0,0,0,6.89,11.1A105.25,105.25,0,0,0,126.6,80.22h0C129.24,52.84,122.09,29.11,107.7,8.07ZM42.45,65.69C36.18,65.69,31,60,31,53s5-12.74,11.43-12.74S54,46,53.89,53,48.84,65.69,42.45,65.69Zm42.24,0C78.41,65.69,73.25,60,73.25,53s5-12.74,11.44-12.74S96.23,46,96.12,53,91.08,65.69,84.69,65.69Z"),
                Width = 24, Height = 19, Stretch = Stretch.Uniform, Fill = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 11, 0),
            });
            inviteRow.Children.Add(inviteText);
            invite.Child = inviteRow;
            invite.MouseEnter += (s, e) => invite.Background = Hex("#4752C4");
            invite.MouseLeave += (s, e) => { invite.Background = Hex("#5865F2"); ((ScaleTransform)invite.RenderTransform).ScaleX = ((ScaleTransform)invite.RenderTransform).ScaleY = 1; };
            invite.MouseLeftButtonDown += (s, e) => { ((ScaleTransform)invite.RenderTransform).ScaleX = ((ScaleTransform)invite.RenderTransform).ScaleY = 0.97; e.Handled = true; };
            invite.MouseLeftButtonUp += (s, e) =>
            {
                ((ScaleTransform)invite.RenderTransform).ScaleX = ((ScaleTransform)invite.RenderTransform).ScaleY = 1;
                e.Handled = true;
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://discord.gg/ueUYTw8ry6") { UseShellExecute = true }); }
                catch (Exception ex) { Log.Error(ex); }
            };
            invite.Visibility = App.Config.ShowDiscordInvite ? Visibility.Visible : Visibility.Collapsed;
            _invite = invite;
            footer.Children.Add(invite);
            var quit = new TextBlock
            {
                Text = L.T("Zamknij program", "Quit Isabelle"), FontSize = 12.5, FontWeight = FontWeights.SemiBold,
                Foreground = Hex("#FF6B61"), Cursor = Cursors.Hand,
            };
            quit.Margin = new Thickness(8, 0, 0, 0);
            quit.MouseLeftButtonUp += (s, e) => App.Quit();
            footer.Children.Add(quit);
            footer.Children.Add(new TextBlock
            {
                Text = L.T("Wersja ", "Version ") + UpdateService.Current.ToString(3), FontSize = 11, Foreground = TextSub, Margin = new Thickness(8, 6, 0, 0),
            });
            DockPanel.SetDock(footer, Dock.Bottom);
            side.Children.Add(footer);

            // ---- prawa część ----
            var right = new Grid();
            Grid.SetColumn(right, 1);
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.Children.Add(right);

            var head = new Grid { Margin = new Thickness(30, 22, 18, 10), Background = Brushes.Transparent };
            head.MouseLeftButtonDown += Drag;
            _pageTitle.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(_pageTitle);
            var close = CircleButton(IconClose);
            close.HorizontalAlignment = HorizontalAlignment.Right;
            // bez tego nagłówek łapał kliknięcie do przeciągania okna i przycisk nie dostawał puszczenia myszy
            close.MouseLeftButtonDown += (s, e) => e.Handled = true;
            close.MouseLeftButtonUp += (s, e) => { e.Handled = true; Close(); };
            head.Children.Add(close);
            right.Children.Add(head);

            _scroll.Margin = new Thickness(30, 4, 26, 0);
            Grid.SetRow(_scroll, 1);
            right.Children.Add(_scroll);

            return outer;
        }

        private void Drag(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }

        // ============================ nawigacja ============================
        private void ShowPage(int i)
        {
            if (i < 0 || i >= _pages.Length) i = 0;
            _lastPage = i;
            _pageTitle.Text = L.T(_pages[i].pl, _pages[i].en);
            for (int k = 0; k < _navItems.Count; k++) PaintNav(_navItems[k], k == i);
            SetPage(_pages[i].build());
        }

        /// <summary>Przebudowuje obecną stronę w tym samym miejscu przewinięcia (np. po połączeniu ze Spotify).</summary>
        private void RefreshPage()
        {
            double off = _scroll.VerticalOffset;
            var page = _pages[_lastPage].build();
            page.Margin = new Thickness(0, 0, 0, 24);
            _scroll.Content = page;
            Dispatcher.BeginInvoke(new Action(() => _scroll.ScrollToVerticalOffset(off)), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void SetPage(StackPanel page)
        {
            page.Margin = new Thickness(0, 0, 0, 24);
            var shift = new TranslateTransform(0, 10);
            page.RenderTransform = shift;
            page.Opacity = 0;
            _scroll.Content = page;
            _scroll.ScrollToTop();
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            page.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        }

        private Border NavItem(int i)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = new Path
            {
                Data = Geometry.Parse(_pages[i].icon), Width = 15, Height = 15, Stretch = Stretch.Uniform,
                Fill = Brushes.White, VerticalAlignment = VerticalAlignment.Center,
            };
            row.Children.Add(icon);
            row.Children.Add(new TextBlock
            {
                Text = L.T(_pages[i].pl, _pages[i].en), FontSize = 13.5, FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(12, 0, 0, 1), VerticalAlignment = VerticalAlignment.Center,
            });
            var b = new Border
            {
                CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 3),
                Child = row, Cursor = Cursors.Hand, Background = Brushes.Transparent, Tag = false,
            };
            b.MouseEnter += (s, e) => { if (!(bool)b.Tag) b.Background = Glass; };
            b.MouseLeave += (s, e) => { if (!(bool)b.Tag) b.Background = Brushes.Transparent; };
            b.MouseLeftButtonUp += (s, e) => ShowPage(i);
            return b;
        }

        private void PaintNav(Border b, bool on)
        {
            b.Tag = on;
            b.Background = on ? Hex("#1FFFFFFF") : Brushes.Transparent;
            var row = (StackPanel)b.Child;
            ((Path)row.Children[0]).Fill = on ? _accentBrush : Hex("#A6FFFFFF");
            ((TextBlock)row.Children[1]).Foreground = on ? Brushes.White : Hex("#B3FFFFFF");
        }

        // ============================ strony ============================
        private StackPanel PagePlayer()
        {
            var c = App.Config;
            var p = new StackPanel();
            var g = Group(p, null);
            Toggle(g, L.T("Tekst piosenki", "Lyrics"), L.T("zsynchronizowany z muzyką, z serwisu LRCLIB", "synced with the music, from LRCLIB"),
                c.Lyrics, v => c.Lyrics = v);
            Toggle(g, L.T("Tytuł w małej wyspie", "Title in the small island"),
                L.T("nazwa piosenki na środku, między okładką a słupkami", "song title in the middle, between the cover and the bars"),
                c.CompactTitle, v => c.CompactTitle = v);
            Toggle(g, L.T("Powiadomienie o utworze", "Track notification"), L.T("nowy utwór pokazuje się na kilka sekund", "a new track shows up for a few seconds"),
                c.TrackToast, v => c.TrackToast = v);
            Toggle(g, L.T("Otwieraj tylko kliknięciem", "Open only on click"),
                L.T("najechanie myszką nie rozwija wyspy – trzeba w nią kliknąć", "hovering doesn't expand the island – you have to click it"),
                c.ClickToOpen, v => c.ClickToOpen = v);
            Toggle(g, L.T("Otwieraj kliknięciem na stałe", "Click to keep open"),
                L.T("po kliknięciu odtwarzacz zostaje otwarty, aż klikniesz gdzie indziej", "after a click the player stays open until you click elsewhere"),
                c.ClickToPin, v => c.ClickToPin = v);
            Toggle(g, L.T("Otwarta do kolejnego kliknięcia", "Stay open until clicked again"),
                L.T("kliknięcie otwiera wyspę i zostaje otwarta cały czas – zamyka ją dopiero kolejne kliknięcie w wyspę",
                    "a click opens the island and it stays open all the time – only another click on the island closes it"),
                c.ClickToToggle, v => c.ClickToToggle = v);
            Toggle(g, L.T("Gesty", "Gestures"),
                L.T("szybko przesuń wyspę w lewo lub w prawo (albo dwoma palcami na touchpadzie), żeby zmienić utwór",
                    "flick the island left or right (or swipe with two fingers on a touchpad) to change the track"),
                c.Gestures, v => c.Gestures = v);
            Toggle(g, L.T("Wygaszacz z muzyką", "Music screensaver"),
                L.T("gdy coś gra, a komputer leży bezczynnie, włącza się tryb pełnoekranowy; ruch myszy go zamyka",
                    "while music plays and the PC is idle, the full-screen mode turns on; moving the mouse closes it"),
                c.MusicScreensaver, v => c.MusicScreensaver = v);
            Segment(g, L.T("Wygaszacz po", "Screensaver after"), null,
                new[] { ("1", "1 min"), ("3", "3 min"), ("5", "5 min"), ("10", "10 min") },
                c.ScreensaverMinutes.ToString(), v => c.ScreensaverMinutes = int.Parse(v));
            Toggle(g, L.T("Tryb kropki", "Dot mode"), L.T("zawsze mała kropka – odtwarzacz otwiera się po kliknięciu", "always a tiny dot – the player opens on click"),
                c.DotMode, v => c.DotMode = v);

            var g2 = Group(p, L.T("ANIMACJE", "ANIMATION"));
            Segment(g2, L.T("Okładka", "Cover"), L.T("jak mocno okładka reaguje na muzykę", "how strongly the cover reacts to music"),
                new[] { ("off", L.T("Brak", "Off")), ("breathe", L.T("Oddech", "Breathe")), ("beat", L.T("Rytm", "Beat")), ("strong", L.T("Mocna", "Strong")) },
                c.CoverAnimation, v => c.CoverAnimation = v);
            Segment(g2, L.T("Gdy nic nie gra", "When nothing plays"), null,
                new[] { ("dot", L.T("Kropka", "Dot")), ("clock", L.T("Zegar", "Clock")), ("hide", L.T("Ukryj", "Hide")) },
                c.IdleMode, v => c.IdleMode = v);
            return p;
        }

        private StackPanel PageLook()
        {
            var c = App.Config;
            var p = new StackPanel();
            var g = Group(p, null);
            Segment(g, L.T("Tło wyspy", "Island background"), L.T("za odtwarzaczem w rozwiniętej wyspie", "behind the player in the expanded island"),
                new[] { ("cover", L.T("Okładka", "Cover")), ("liquid", "Liquid glass"), ("none", L.T("Bez tła", "None")) },
                c.IslandBackgroundEffective, v => { c.IslandBackground = v; c.AlbumBackground = v == "cover"; });
            Toggle(g, L.T("Ruchome tło", "Animated background"), L.T("okładka płynie w tle jak w Apple Music", "the cover flows in the background like Apple Music"),
                c.AnimatedBackground, v => c.AnimatedBackground = v);
            Toggle(g, L.T("Poświata", "Glow"), L.T("delikatne światło w kolorze okładki", "soft light in the cover's color"), c.Glow, v => c.Glow = v);

            var g2 = Group(p, L.T("UKŁAD", "LAYOUT"));
            Segment(g2, L.T("Położenie", "Position"), L.T("możesz też po prostu przeciągnąć wyspę myszką", "you can also just drag the island with the mouse"),
                new[] { ("top", L.T("Góra", "Top")), ("bottom", L.T("Dół", "Bottom")), ("left", L.T("Lewo", "Left")), ("right", L.T("Prawo", "Right")) },
                c.Edge, v => { c.Edge = v; c.CustomPosition = false; });
            Segment(g2, L.T("Róg ekranu", "Screen corner"), null,
                new[] { ("topleft", "↖"), ("topright", "↗"), ("bottomleft", "↙"), ("bottomright", "↘") },
                c.Edge, v => { c.Edge = v; c.CustomPosition = false; });
            Segment(g2, L.T("Rozmiar", "Size"), null,
                new[] { ("0.9", "90%"), ("1", "100%"), ("1.15", "115%"), ("1.3", "130%") },
                ScaleKey(c.Scale), v => c.Scale = double.Parse(v, CultureInfo.InvariantCulture));
            return p;
        }

        private StackPanel PageCustomize()
        {
            var c = App.Config;
            var p = new StackPanel();

            var g = Group(p, L.T("KOLORY", "COLORS"));
            ColorRow(g, L.T("Kolor akcentu", "Accent color"), L.T("słupki, poświata i napisy", "bars, glow and labels"), c.Accent, v => c.Accent = v);
            Segment(g, L.T("Kolor słupków", "Bars color"), null,
                new[] { ("accent", L.T("Akcent", "Accent")), ("white", L.T("Biały", "White")) },
                c.BarsColor, v => c.BarsColor = v);
            Toggle(g, L.T("Pasek postępu w kolorze akcentu", "Accent-colored progress bar"), null, c.AccentProgress, v => c.AccentProgress = v);

            var g2 = Group(p, L.T("WYSPA", "ISLAND"));
            Toggle(g2, L.T("Animowana ikonka przy zegarze", "Animated tray icon"), L.T("słupki skaczą w rytm muzyki, gdy coś gra", "the bars bounce to the music while something plays"),
                c.TrayAnimation, v => c.TrayAnimation = v);
            Segment(g2, L.T("Styl wyspy", "Island style"), L.T("szkło lekko prześwituje", "glass is slightly see-through"),
                new[] { ("black", L.T("Czarna", "Black")), ("graphite", L.T("Grafit", "Graphite")), ("glass", L.T("Szkło", "Glass")) },
                c.IslandStyle, v => c.IslandStyle = v);
            Segment(g2, L.T("Zaokrąglenie", "Corners"), null,
                new[] { ("round", L.T("Okrągłe", "Round")), ("soft", L.T("Łagodne", "Soft")), ("square", L.T("Kanciaste", "Square")) },
                c.Corners, v => c.Corners = v);
            Segment(g2, L.T("Animacja muzyki", "Music animation"), null,
                new[] { ("bars", L.T("Słupki", "Bars")), ("dots", L.T("Kropki", "Dots")), ("none", L.T("Brak", "None")) },
                c.BarsStyle, v => c.BarsStyle = v);
            Toggle(g2, L.T("Animacja przy starcie", "Startup animation"), L.T("wyspa wyskakuje z logo po uruchomieniu", "the island pops in with the logo on launch"),
                c.StartupAnimation, v => c.StartupAnimation = v);
            Segment(g2, L.T("Szybkość animacji", "Animation speed"), L.T("jak szybko wyspa się rozwija", "how fast the island expands"),
                new[] { ("calm", L.T("Spokojna", "Calm")), ("normal", L.T("Normalna", "Normal")), ("fast", L.T("Szybka", "Fast")) },
                c.AnimSpeed, v => c.AnimSpeed = v);

            var g3 = Group(p, L.T("TEKST PIOSENKI", "LYRICS"));
            Segment(g3, L.T("Wielkość tekstu", "Text size"), null,
                new[] { ("s", L.T("Mały", "Small")), ("m", L.T("Średni", "Medium")), ("l", L.T("Duży", "Large")) },
                c.LyricsSize, v => c.LyricsSize = v);
            Toggle(g3, L.T("Tryb karaoke", "Karaoke mode"), L.T("w bieżącej linijce świeci słowo, które jest właśnie śpiewane", "the word being sung lights up in the current line"),
                c.KaraokeWords, v => c.KaraokeWords = v);

            var g4 = Group(p, L.T("PEŁNY EKRAN I WYGASZACZ", "FULLSCREEN AND SCREENSAVER"));
            Segment(g4, L.T("Widok", "View"), L.T("okładka albo kręcąca się płyta winylowa z okładką w środku", "the cover or a spinning vinyl record with the cover in the middle"),
                new[] { ("cover", L.T("Okładka", "Cover")), ("vinyl", L.T("Winyl", "Vinyl")) },
                c.FullscreenStyle, v => c.FullscreenStyle = v);
            Segment(g4, L.T("Wizualizacja", "Visualizer"), L.T("rusza się w rytm muzyki, która gra na komputerze", "moves to whatever music plays on your PC"),
                new[] { ("none", L.T("Brak", "None")), ("bars", L.T("Słupki", "Bars")), ("ring", L.T("Pierścień", "Ring")), ("particles", L.T("Cząsteczki", "Particles")) },
                c.Visualizer, v => c.Visualizer = v);

            var g5 = Group(p, L.T("MOTYW SEZONOWY", "SEASONAL THEME"));
            Segment(g5, L.T("Zima i święta", "Winter and holidays"), L.T("padający śnieg w wyspie, Mojej muzyce i na pełnym ekranie; „Auto” = od 1 grudnia do 6 stycznia",
                                                                      "falling snow in the island, My music and fullscreen; “Auto” = December 1 to January 6"),
                new[] { ("auto", "Auto"), ("on", L.T("Włączony", "On")), ("off", L.T("Wyłączony", "Off")) },
                c.SeasonalTheme, v => c.SeasonalTheme = v);
            return p;
        }

        /// <summary>Wybór koloru: kółka z kolorami + "Auto" (kolor z okładki).</summary>
        private void ColorRow(StackPanel rows, string title, string sub, string current, Action<string> set)
        {
            var sp = new StackPanel { Margin = new Thickness(18, 13, 16, 14) };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold });
            if (!string.IsNullOrEmpty(sub))
                sp.Children.Add(new TextBlock { Text = sub, FontSize = 12, Foreground = TextSub, Margin = new Thickness(0, 2, 0, 0) });
            var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            var options = new (string key, Color color)[]
            {
                ("cover", Colors.Transparent),
                ("pink", Color.FromRgb(255, 92, 160)), ("purple", Color.FromRgb(160, 120, 255)), ("blue", Color.FromRgb(64, 156, 255)),
                ("green", Color.FromRgb(30, 215, 96)), ("orange", Color.FromRgb(255, 159, 10)), ("red", Color.FromRgb(255, 69, 58)),
                ("white", Color.FromRgb(235, 235, 240)),
            };
            var rings = new Border[options.Length];
            string selected = current;
            void Paint()
            {
                for (int i = 0; i < options.Length; i++)
                    rings[i].BorderBrush = options[i].key == selected ? Brushes.White : Brushes.Transparent;
            }
            for (int i = 0; i < options.Length; i++)
            {
                string key = options[i].key;
                UIElement inner;
                if (key == "cover")
                {
                    // "Auto": kolor z okładki - pokazujemy okładkę albo tęczę
                    var cover = App.Island?.CoverImage;
                    inner = new Border
                    {
                        Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                        Background = cover != null
                            ? new ImageBrush(cover) { Stretch = Stretch.UniformToFill }
                            : (Brush)new LinearGradientBrush(Color.FromRgb(255, 92, 160), Color.FromRgb(64, 156, 255), 45),
                        Child = new TextBlock { Text = "A", FontSize = 11, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                        ToolTip = L.T("Z okładki", "From cover"),
                    };
                }
                else
                {
                    inner = new Ellipse { Width = 26, Height = 26, Fill = new SolidColorBrush(options[i].color) };
                }
                var ring = new Border
                {
                    Width = 34, Height = 34, CornerRadius = new CornerRadius(17), BorderThickness = new Thickness(2),
                    Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, Child = inner, Background = Brushes.Transparent,
                };
                ring.MouseLeftButtonUp += (s, e) =>
                {
                    selected = key;
                    Paint();
                    set(key);
                    Changed();
                };
                rings[i] = ring;
                row.Children.Add(ring);
            }
            Paint();
            sp.Children.Add(row);
            AddRow(rows, sp);
        }

        private Border _invite;

        private StackPanel PageExtras()
        {
            var c = App.Config;
            var p = new StackPanel();

            // ---- nakładka OBS ----
            var g = Group(p, L.T("STREAM (OBS)", "STREAM (OBS)"));
            Toggle(g, L.T("Nakładka dla streamerów", "Streamer overlay"),
                L.T("wyspa z okładką i tekstem piosenki na Twoim streamie", "the island with cover and lyrics on your stream"),
                c.OverlayEnabled, v => c.OverlayEnabled = v);
            var link = new Grid { Margin = new Thickness(18, 4, 16, 14) };
            var linkText = new StackPanel();
            string status = App.Island?.OverlayStatus;
            linkText.Children.Add(new TextBlock
            {
                Text = c.OverlayEnabled && status != null && status.StartsWith("http") ? status : "http://localhost:" + c.OverlayPort + "/",
                FontSize = 13, FontFamily = new FontFamily("Cascadia Mono, Consolas"), Foreground = _accentBrush,
            });
            linkText.Children.Add(new TextBlock
            {
                Text = L.T("OBS → Źródła → + → Przeglądarka → wklej link, szerokość 640, wysokość 160. Opcje: ?lyrics=0  ?scale=1.5  ?style=glass",
                           "OBS → Sources → + → Browser → paste the link, width 640, height 160. Options: ?lyrics=0  ?scale=1.5  ?style=glass"),
                FontSize = 11.5, Foreground = TextSub, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 110, 0),
            });
            if (c.OverlayEnabled && status != null && !status.StartsWith("http"))
                linkText.Children.Add(new TextBlock { Text = L.T("Nie udało się uruchomić: ", "Couldn't start: ") + status, FontSize = 11.5, Foreground = Hex("#FF6B61"), TextWrapping = TextWrapping.Wrap });
            link.Children.Add(linkText);
            var copy = PillButton(L.T("Kopiuj", "Copy"), true);
            copy.Padding = new Thickness(16, 6, 16, 7);
            copy.HorizontalAlignment = HorizontalAlignment.Right;
            copy.VerticalAlignment = VerticalAlignment.Top;
            copy.MouseLeftButtonUp += (s, e) =>
            {
                try { Clipboard.SetText("http://localhost:" + c.OverlayPort + "/"); ((TextBlock)copy.Child).Text = L.T("Skopiowano ✓", "Copied ✓"); }
                catch { }
            };
            link.Children.Add(copy);
            g.Children.Add(link);

            // ---- telefon ----
            var ph = Group(p, L.T("TELEFON", "PHONE"));
            var phRow = new Grid { Margin = new Thickness(18, 12, 16, 12) };
            var phLabels = Labels(L.T("Isabelle w telefonie", "Isabelle on your phone"),
                L.T("pilot, tekst piosenki, biblioteka w telefonie, Wrapped i impreza – zeskanuj kod QR", "remote, lyrics, your library on the phone, Wrapped and party – scan a QR code"));
            phLabels.Margin = new Thickness(0, 0, 120, 0);
            phRow.Children.Add(phLabels);
            var phBtn = PillButton(L.T("Otwórz", "Open"), true);
            phBtn.HorizontalAlignment = HorizontalAlignment.Right;
            phBtn.VerticalAlignment = VerticalAlignment.Center;
            phBtn.MouseLeftButtonUp += (s, e) => CompanionWindow.ShowWindow();
            phRow.Children.Add(phBtn);
            AddRow(ph, phRow);

            // ---- Wrapped ----
            var wr = Group(p, "ISABELLE WRAPPED");
            var wrLink = new TextBlock { Text = L.T("Otwórz Isabelle Wrapped ↗", "Open Isabelle Wrapped ↗"), FontSize = 13, Foreground = _accentBrush, Cursor = Cursors.Hand, Margin = new Thickness(18, 12, 16, 4) };
            wrLink.MouseLeftButtonUp += (s, e) => WrappedWindow.ShowWindow();
            AddRow(wr, wrLink);
            AddRow(wr, new TextBlock
            {
                Text = L.T("Twoje statystyki słuchania ze wszystkich odtwarzaczy. Co miesiąc filmik Wrapped pokazuje się sam, a w styczniu – za cały rok.",
                           "Your listening stats from every player. Each month the Wrapped video shows up on its own, and in January – for the whole year."),
                FontSize = 12, Foreground = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18, 0, 16, 14),
            });

            // ---- nowości ----
            var nr = Group(p, L.T("NOWOŚCI", "NEW RELEASES"));
            Toggle(nr, L.T("Nowości od Twoich artystów", "New from your artists"),
                L.T("raz na dobę sprawdza, czy najczęściej słuchani wykonawcy coś wydali – dymek przy zegarze i lista w Isabelle Wrapped",
                    "checks once a day whether your most played artists released something – a notification and a list in Isabelle Wrapped"),
                c.NewReleases, v => c.NewReleases = v);

            // ---- koncerty ----
            var cg = Group(p, L.T("KONCERTY", "CONCERTS"));
            Toggle(cg, L.T("Koncerty w okolicy", "Concerts near you"),
                L.T("raz na dobę sprawdza, czy najczęściej słuchani wykonawcy grają w Twoich miastach – dymek przy zegarze i lista w Isabelle Wrapped",
                    "checks once a day whether your most played artists play in your cities – a notification and a list in Isabelle Wrapped"),
                c.Concerts, v => c.Concerts = v);
            TextRow(cg, L.T("Miasta", "Cities"), L.T("oddzielone przecinkami, np. Kraków, Katowice – puste = cały kraj", "comma separated, e.g. London, Manchester – empty = whole country"),
                c.ConcertCities, v => c.ConcertCities = v, false);
            TextRow(cg, L.T("Kraj", "Country"), L.T("kod kraju, np. PL, DE, CZ", "country code, e.g. PL, DE, GB"), c.ConcertCountry, v => c.ConcertCountry = v, false);
            TextRow(cg, L.T("Klucz Ticketmaster", "Ticketmaster key"),
                L.T("darmowy: developer.ticketmaster.com → załóż konto → My Apps → skopiuj „Consumer Key” tutaj", "free: developer.ticketmaster.com → sign up → My Apps → copy the “Consumer Key” here"),
                c.TicketmasterKey, v => c.TicketmasterKey = v, true, "https://developer-acct.ticketmaster.com/user/register");

            // ---- Spotify ----
            SpotifyGroup(p);
            LastFmGroup(p);

            // ---- Discord ----
            var d = Group(p, "DISCORD");
            Toggle(d, L.T("Przycisk „Dołącz do Discorda”", "“Join our Discord” button"),
                L.T("zaproszenie na serwer Isabelle w menu ustawień", "invite to the Isabelle server in the settings menu"),
                c.ShowDiscordInvite, v =>
                {
                    c.ShowDiscordInvite = v;
                    if (_invite != null) _invite.Visibility = v ? Visibility.Visible : Visibility.Collapsed;
                });
            if (DiscordPresence.Configured)
            {
                Toggle(d, L.T("Status na Discordzie", "Discord status"), L.T("„Słucha…” z okładką i czasem utworu", "“Listening to…” with time left"),
                    c.DiscordEnabled, v => c.DiscordEnabled = v);
                Toggle(d, L.T("Tekst piosenki w statusie", "Lyrics in status"), L.T("aktualnie śpiewana linijka, zmienia się na żywo", "the line being sung, updated live"),
                    c.DiscordLyrics, v => c.DiscordLyrics = v);
            }
            else
            {
                var info = new StackPanel { Margin = new Thickness(18, 12, 16, 12) };
                info.Children.Add(new TextBlock { Text = L.T("Status na Discordzie", "Discord status"), FontSize = 14, FontWeight = FontWeights.SemiBold });
                info.Children.Add(new TextBlock { Text = L.T("wkrótce – czeka na konfigurację przez autora", "coming soon – waiting for setup by the author"), FontSize = 12, Foreground = TextSub });
                AddRow(d, info);
            }

            // ---- rozmowy ----
            var m = Group(p, L.T("ROZMOWY", "CALLS"));
            Toggle(m, L.T("Ściszaj muzykę podczas rozmowy", "Lower music during calls"),
                L.T("gdy program używa mikrofonu: Discord, Teams, gra…", "when an app uses the microphone: Discord, Teams, games…"),
                c.MicDuck, v => c.MicDuck = v);
            Segment(m, L.T("Co zrobić z muzyką", "What to do with music"), null,
                new[] { ("duck", L.T("Ściszyć", "Lower")), ("pause", L.T("Zatrzymać", "Pause")) },
                c.MicMode, v => c.MicMode = v);

            // ---- tapeta ----
            var w = Group(p, L.T("PULPIT", "DESKTOP"));
            Toggle(w, L.T("Okładka na ekranie blokady", "Cover on the lock screen"),
                L.T("po zablokowaniu komputera widać okładkę i tytuł obecnej piosenki; po wyłączeniu wraca Twój obraz",
                    "when the PC is locked you see the current cover and title; your image comes back when turned off"),
                c.LockScreenCover, v => c.LockScreenCover = v);
            Toggle(w, L.T("Tapeta z okładki", "Album wallpaper"),
                L.T("podczas słuchania tapeta mieni się kolorami okładki; po minucie ciszy wraca Twoja tapeta", "while listening the wallpaper shows the cover's colors; your wallpaper comes back after a minute of silence"),
                c.AlbumWallpaper, v => c.AlbumWallpaper = v);

            return p;
        }

        private StackPanel PageSound()
        {
            var c = App.Config;
            var p = new StackPanel();
            var g = Group(p, null);
            Toggle(g, L.T("Głośność kółkiem myszy", "Mouse wheel volume"), L.T("przewiń nad wyspą", "scroll over the island"),
                c.WheelVolume, v => c.WheelVolume = v);
            Toggle(g, L.T("Wyrównywanie głośności", "Volume leveling"),
                L.T("ciche i głośne utwory grają podobnie głośno (zmienia tylko głośność odtwarzacza)",
                    "quiet and loud tracks play at a similar volume (changes only the player's volume)"),
                c.NormalizeVolume, v => c.NormalizeVolume = v);
            Toggle(g, L.T("Auto-pauza", "Auto-pause"),
                L.T("gdy zacznie grać coś innego (np. film na YouTube), muzyka się zatrzyma i sama wróci, gdy tamto ucichnie",
                    "when something else starts playing (e.g. a YouTube video), music pauses and resumes once it stops"),
                c.AutoPause, v => c.AutoPause = v);
            Toggle(g, L.T("Pamiętaj głośność odtwarzaczy", "Remember player volume"),
                L.T("Spotify, przeglądarka i inne mają osobno zapamiętaną głośność", "Spotify, the browser and others each keep their own volume"),
                c.RememberAppVolume, v => c.RememberAppVolume = v);
            Toggle(g, L.T("Płynne przejścia", "Smooth transitions"),
                L.T("koniec utworu łagodnie cichnie, a następny płynnie się rozkręca",
                    "the end of a track fades out gently and the next one fades in"),
                c.SmoothTransitions, v => c.SmoothTransitions = v);
            Segment(g, L.T("Przenikanie utworów", "Crossfade"), L.T("w Mojej muzyce koniec piosenki przechodzi płynnie w następną", "in My music the end of a song blends into the next one"),
                new[] { ("0", L.T("Wył.", "Off")), ("3", "3 s"), ("6", "6 s"), ("9", "9 s"), ("12", "12 s") },
                c.Crossfade.ToString(), v => c.Crossfade = int.Parse(v));
            Toggle(g, L.T("Inteligentne losowanie", "Smart shuffle"), L.T("„losowo” nie gra tego samego wykonawcy pod rząd, odkłada świeżo słuchane na koniec i co kilka utworów dorzuca pasującą piosenkę z biblioteki",
                                                                        "shuffle never plays the same artist twice in a row, saves just-played songs for later and adds a fitting song from your library every few tracks"),
                c.SmartShuffle, v => c.SmartShuffle = v);
            Toggle(g, "Auto-DJ", L.T("przejścia przez 16 uderzeń dopasowane do tempa, bez ciszy na początku i końcu, a „losowo” układa utwory tempem jak DJ",
                                     "16-beat transitions matched to the tempo, no silence at the start or end, and shuffle orders songs by tempo like a DJ"),
                c.AutoDj, v => { c.AutoDj = v; if (v) AutoDj.WarmUpLibrary(); });
            Toggle(g, L.T("Autoplay podobnych", "Autoplay similar"), L.T("gdy skończy się playlista w Mojej muzyce, grają dalej podobne piosenki", "when a My music playlist ends, similar songs keep playing"),
                c.Autoplay, v => c.Autoplay = v);
            Toggle(g, L.T("Tylko głośność muzyki", "Music volume only"),
                L.T("kółko zmienia głośność odtwarzacza (np. Spotify), a nie całego komputera", "the wheel changes the player's volume (e.g. Spotify), not the whole PC"),
                c.AppVolume, v => c.AppVolume = v);
            Toggle(g, L.T("Głośność w wyspie", "Volume in the island"), L.T("zamiast systemowego okienka Windows", "instead of the Windows volume popup"),
                c.VolumeOsd, v => c.VolumeOsd = v);
            Toggle(g, L.T("Płynna pauza", "Smooth pause"), L.T("muzyka cichnie, zamiast urywać się", "music fades out instead of stopping abruptly"),
                c.FadeOnPause, v => c.FadeOnPause = v);
            return p;
        }

        private StackPanel PageSystem()
        {
            var c = App.Config;
            var p = new StackPanel();
            var g = Group(p, null);
            Toggle(g, L.T("Uruchamiaj z Windows", "Start with Windows"), L.T("wyspa pojawi się sama po włączeniu komputera", "the island appears when your PC starts"),
                Autostart.IsEnabled, v => Autostart.Set(v));
            Toggle(g, L.T("Chowaj przy pełnym ekranie", "Hide in fullscreen"), L.T("gry i filmy", "games and videos"),
                c.HideInFullscreen, v => c.HideInFullscreen = v);
            Toggle(g, L.T("Skróty klawiszowe", "Keyboard shortcuts"), null, c.Hotkeys, v => c.Hotkeys = v);

            var keys = Group(p, L.T("SKRÓTY – KLIKNIJ, ABY ZMIENIĆ", "SHORTCUTS – CLICK TO CHANGE"));
            foreach (var a in Hotkey.Actions) HotkeyRow(keys, a.key, L.T(a.pl, a.en));
            var reset = new TextBlock
            {
                Text = L.T("Przywróć domyślne skróty", "Restore default shortcuts"), FontSize = 12.5, FontWeight = FontWeights.SemiBold,
                Foreground = _accentBrush, Cursor = Cursors.Hand, Margin = new Thickness(4, 10, 0, 0),
            };
            reset.MouseLeftButtonUp += (s, e) =>
            {
                c.Shortcuts = new System.Collections.Generic.Dictionary<string, string>();
                Changed();
                ShowPage(_lastPage);
            };
            p.Children.Add(reset);

            var g2 = Group(p, L.T("JĘZYK", "LANGUAGE"));
            Segment(g2, L.T("Język aplikacji", "App language"), null,
                new[] { ("auto", "Auto"), ("pl", "Polski"), ("en", "English") },
                c.Language, v => { c.Language = v; App.Config.Save(); App.RefreshLanguage(); }, notify: false);
            return p;
        }

        private StackPanel PageUpdates()
        {
            var c = App.Config;
            var p = new StackPanel();

            // duża karta wersji
            var card = new Border
            {
                CornerRadius = new CornerRadius(18), Padding = new Thickness(20, 18, 18, 18), Margin = new Thickness(0, 0, 0, 14),
                Background = Glass, BorderBrush = Hairline, BorderThickness = new Thickness(1),
            };
            var grid = new Grid();
            card.Child = grid;
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(64, 0, 120, 0) };
            var logo = MiniIsland(1.6);
            logo.HorizontalAlignment = HorizontalAlignment.Left;
            logo.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(logo);
            info.Children.Add(new TextBlock { Text = "Isabelle " + UpdateService.Current.ToString(3), FontSize = 16, FontWeight = FontWeights.Bold });
            var status = new TextBlock { FontSize = 12.5, Foreground = TextSub, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap };
            info.Children.Add(status);
            grid.Children.Add(info);
            var btn = PillButton("", true);
            btn.HorizontalAlignment = HorizontalAlignment.Right;
            btn.VerticalAlignment = VerticalAlignment.Center;
            var btnText = (TextBlock)btn.Child;
            grid.Children.Add(btn);
            p.Children.Add(card);

            // pomoc: zgłoszenie błędu i lista zmian
            var help = Group(p, L.T("POMOC", "HELP"));
            var helpRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 12, 16, 14) };
            var bug = PillButton("🐞  " + L.T("Zgłoś błąd", "Report a bug"), true);
            bug.Padding = new Thickness(16, 6, 16, 7);
            bug.MouseLeftButtonUp += (s, e) => BugReportWindow.ShowWindow();
            helpRow.Children.Add(bug);
            var notes = PillButton(L.T("Co nowego w tej wersji", "What's new in this version"), false);
            notes.Padding = new Thickness(16, 6, 16, 7);
            notes.Margin = new Thickness(8, 0, 0, 0);
            notes.MouseLeftButtonUp += (s, e) =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/MichaelSzczerbowski/Isabelle/releases/tag/v" + UpdateService.Current.ToString(3)) { UseShellExecute = true }); }
                catch { }
            };
            helpRow.Children.Add(notes);
            help.Children.Add(helpRow);
            var helpRow2 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 0, 16, 14) };
            foreach (var (label, act) in new (string, Action)[]
            {
                (L.T("Pomoc i skróty (F1)", "Help and shortcuts (F1)"), HelpWindow.ShowWindow),
                (L.T("Historia wersji", "Version history"), WhatsNewWindow.ShowHistory),
                (L.T("Strona Isabelle", "Isabelle website"), () => HelpWindow.Open(HelpWindow.Website)),
                (L.T("Przewodnik powitalny", "Welcome guide"), OnboardingWindow.ShowWindow),
            })
            {
                var b = PillButton(label, false);
                b.Padding = new Thickness(14, 6, 14, 7);
                b.Margin = new Thickness(helpRow2.Children.Count == 0 ? 0 : 8, 0, 0, 0);
                b.MouseLeftButtonUp += (s, e) => act();
                helpRow2.Children.Add(b);
            }
            help.Children.Add(new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = helpRow2 });
            Toggle(help, L.T("Pytaj o raport po błędzie", "Ask to report errors"), L.T("gdy coś się wysypie, Isabelle zaproponuje wysłanie raportu", "when something breaks, Isabelle offers to send a report"),
                c.CrashPrompt, v => c.CrashPrompt = v);

            // kanał aktualizacji
            var ch = Group(p, L.T("KANAŁ AKTUALIZACJI", "UPDATE CHANNEL"));
            Segment(ch, L.T("Wersje", "Versions"), L.T("beta – nowości wcześniej, ale mogą mieć błędy", "beta – new features earlier, but may have bugs"),
                new[] { ("stable", L.T("Stabilne", "Stable")), ("beta", "Beta") }, c.UpdateChannel, v => { c.UpdateChannel = v; _ = UpdateService.CheckAsync(); });

            // ---- dostępność ----
            var acc = Group(p, L.T("DOSTĘPNOŚĆ", "ACCESSIBILITY"));
            Segment(acc, L.T("Wielkość tekstu w oknach", "Text size in windows"), L.T("Moja muzyka, wykonawcy, pomoc – po ponownym otwarciu okna", "My music, artists, help – after reopening the window"),
                new[] { ("1", "100%"), ("1.15", "115%"), ("1.3", "130%") }, c.TextScale >= 1.29 ? "1.3" : c.TextScale >= 1.14 ? "1.15" : "1",
                v => c.TextScale = double.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
            Toggle(acc, L.T("Wysoki kontrast", "High contrast"), L.T("ciemne, nieruchome tło okien – tekst zawsze czytelny (włącza się też sam z kontrastem Windows)", "dark, still window background – text always readable (also follows Windows contrast)"),
                c.HighContrast, v => c.HighContrast = v);
            acc.Children.Add(new TextBlock
            {
                Text = L.T("Klawiatura: Tab przechodzi między przyciskami i kafelkami, Enter albo spacja je włącza. Narrator i NVDA czytają nazwy przycisków.",
                           "Keyboard: Tab moves between buttons and tiles, Enter or Space activates them. Narrator and NVDA read button names."),
                FontSize = 12, Foreground = TextSub, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18, 4, 16, 14),
            });

            // ---- wydajność ----
            var perf = Group(p, L.T("WYDAJNOŚĆ", "PERFORMANCE"));
            Toggle(perf, L.T("Oszczędzaj baterię", "Save battery"), L.T("bez zasilacza: wolniejsze tło, bez śniegu i animowanej ikonki", "on battery: slower background, no snow or animated tray icon"),
                c.BatterySaver, v => c.BatterySaver = v);
            var diag = new TextBlock { FontSize = 12, Foreground = TextSub, Margin = new Thickness(18, 6, 16, 14) };
            void Diag()
            {
                try
                {
                    var pr = System.Diagnostics.Process.GetCurrentProcess();
                    pr.Refresh();
                    double mb = pr.WorkingSet64 / 1024.0 / 1024.0;
                    diag.Text = L.T("Isabelle używa teraz ", "Isabelle is using ") + mb.ToString("0") + L.T(" MB pamięci", " MB of memory") +
                                (Power.Saving ? L.T(" · tryb oszczędzania baterii", " · battery saver on") : "");
                }
                catch { }
            }
            Diag();
            AddRow(perf, diag);

            // ---- prywatność ----
            var priv = Group(p, L.T("PRYWATNOŚĆ I DANE", "PRIVACY AND DATA"));
            priv.Children.Add(new TextBlock
            {
                Text = L.T("Wszystko zostaje na tym komputerze (%AppData%\\Isabelle). Do internetu idą tylko zapytania o okładki, teksty, wykonawców i nowości (Deezer, Apple, Wikipedia, LRCLIB), stacje i ich logo (radio-browser, strony stacji, ikony Google), podcasty (Apple) oraz – jeśli je połączysz – Spotify, Last.fm i Discord. Isabelle nie zbiera statystyk o Tobie.",
                           "Everything stays on this computer (%AppData%\\Isabelle). Only lookups for covers, lyrics, artists and releases (Deezer, Apple, Wikipedia, LRCLIB), stations and their logos (radio-browser, station sites, Google icons), podcasts (Apple) and – if you connect them – Spotify, Last.fm and Discord go online. Isabelle doesn't collect statistics about you."),
                FontSize = 12, Foreground = TextSub, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18, 12, 16, 10),
            });
            var privRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 0, 16, 14) };
            var export = PillButton(L.T("Eksportuj moje dane", "Export my data"), false);
            export.Padding = new Thickness(14, 6, 14, 7);
            export.MouseLeftButtonUp += (s, e) =>
            {
                try { var zip = PrivacyTools.Export(); PrivacyTools.Reveal(zip); }
                catch (Exception ex) { Log.Error(ex); MessageBox.Show(this, L.T("Nie udało się wyeksportować danych.", "Couldn't export the data."), "Isabelle"); }
            };
            privRow.Children.Add(export);
            var wipe = PillButton(L.T("Usuń wszystkie dane", "Delete all data"), false);
            wipe.Padding = new Thickness(14, 6, 14, 7);
            wipe.Margin = new Thickness(8, 0, 0, 0);
            ((TextBlock)wipe.Child).Foreground = new SolidColorBrush(Color.FromRgb(255, 110, 100));
            wipe.MouseLeftButtonUp += (s, e) =>
            {
                var r = MessageBox.Show(this,
                    L.T("Usunąć historię słuchania, playlisty, polubione, Wrapped, połączenia z kontami i ustawienia?\n\nTwoje pliki z muzyką zostaną nietknięte. Isabelle uruchomi się od nowa jak świeżo zainstalowana. Najpierw możesz zrobić „Eksportuj moje dane”.",
                        "Delete listening history, playlists, likes, Wrapped, account connections and settings?\n\nYour music files stay untouched. Isabelle restarts like a fresh install. You can “Export my data” first."),
                    "Isabelle", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                if (r == MessageBoxResult.Yes) PrivacyTools.DeleteEverythingAndRestart();
            };
            privRow.Children.Add(wipe);
            priv.Children.Add(privRow);

            void UpdateUi()
            {
                var up = UpdateService.Available;
                if (!UpdateService.Configured)
                {
                    status.Text = L.T("Aktualizacje ruszą po wydaniu programu na GitHubie.", "Updates start once the app is released on GitHub.");
                    btn.Visibility = Visibility.Collapsed;
                }
                else if (up != null)
                {
                    status.Text = L.T("Dostępna nowa wersja ", "New version available: ") + up.Version.ToString(3);
                    btnText.Text = L.T("Zainstaluj", "Install");
                }
                else
                {
                    if (string.IsNullOrEmpty(status.Text)) status.Text = L.T("Masz najnowszą wersję.", "You're up to date.");
                    btnText.Text = L.T("Sprawdź", "Check");
                }
            }

            bool busy = false;
            btn.MouseLeftButtonUp += async (s, e) =>
            {
                if (busy) return;
                busy = true;
                try
                {
                    if (UpdateService.Available != null)
                    {
                        btnText.Text = L.T("Pobieranie…", "Downloading…");
                        await UpdateService.InstallAsync(UpdateService.Available,
                            p => Dispatcher.BeginInvoke(new Action(() => btnText.Text = L.T("Pobieranie… ", "Downloading… ") + (int)(p * 100) + "%")));
                    }
                    else
                    {
                        btnText.Text = "…";
                        var found = await UpdateService.CheckAsync();
                        status.Text = found == null ? L.T("Masz najnowszą wersję.", "You're up to date.") : "";
                    }
                }
                finally
                {
                    busy = false;
                    UpdateUi();
                }
            };
            UpdateUi();

            var g = Group(p, null);
            Toggle(g, L.T("Sprawdzaj automatycznie", "Check automatically"), L.T("w tle, co kilka godzin", "in the background, every few hours"),
                c.AutoUpdate, v => c.AutoUpdate = v);
            var wn = new TextBlock { Text = L.T("Co nowego w tej wersji ↗", "What's new in this version ↗"), FontSize = 13, Foreground = _accentBrush, Cursor = Cursors.Hand, Margin = new Thickness(18, 12, 16, 14) };
            wn.MouseLeftButtonUp += (s, e) => WhatsNewWindow.ShowNow();
            AddRow(g, wn);
            return p;
        }

        private void ShowWelcome()
        {
            _pageTitle.Text = "";
            foreach (var n in _navItems) PaintNav(n, false);
            var p = new StackPanel();
            p.Children.Add(new TextBlock
            {
                Text = L.T("Witaj w Isabelle", "Welcome to Isabelle"), FontSize = 30, FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 2, 0, 6),
            });
            p.Children.Add(new TextBlock
            {
                Text = L.T("Twoja muzyka w wyspie na krawędzi ekranu – jak Dynamic Island w iPhonie.",
                           "Your music in an island on the edge of your screen – like Dynamic Island on iPhone."),
                FontSize = 14, Foreground = TextSub, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 20),
            });
            var g = Group(p, null);
            Tip(g, IconNote, L.T("Najedź myszką na wyspę", "Hover over the island"),
                L.T("zobaczysz pełny odtwarzacz z tekstem piosenki", "to see the full player with lyrics"));
            Tip(g, IconSound, L.T("Przewiń kółkiem nad wyspą", "Scroll over the island"), L.T("zmienisz głośność", "to change the volume"));
            Tip(g, IconMove, L.T("Przeciągnij wyspę", "Drag the island"),
                L.T("na dowolną krawędź ekranu – także w pionie", "to any screen edge – vertical works too"));
            Tip(g, IconSliders, L.T("Prawy przycisk na wyspie", "Right-click the island"),
                L.T("otwiera te ustawienia", "to open these settings"));

            var go = PillButton(L.T("Zaczynamy", "Let's go"), false);
            go.HorizontalAlignment = HorizontalAlignment.Left;
            go.Margin = new Thickness(0, 22, 0, 0);
            go.MouseLeftButtonUp += (s, e) => ShowPage(0);
            p.Children.Add(go);
            SetPage(p);
        }

        // ============================ elementy ============================
        private static void Changed()
        {
            App.Config.Save();
            App.Island?.ApplySettings();
        }

        /// <summary>Szklana grupa z opcjonalnym nagłówkiem; zwraca panel na wiersze.</summary>
        /// <summary>
        /// Połączenie ze Spotify: z kontem Premium szybkie wyszukiwanie włącza całe piosenki w tle.
        /// Bez wbudowanego Client ID pokazujemy pole na własny (z developer.spotify.com).
        /// </summary>
        /// <summary>Last.fm: klucz API + sekret (własne, darmowe), potem jednorazowe zatwierdzenie w przeglądarce.</summary>
        private void LastFmGroup(StackPanel page)
        {
            var c = App.Config;
            var g = Group(page, "LAST.FM");
            var row = new Grid { Margin = new Thickness(18, 12, 16, 12) };
            string sub = LastFm.Connected
                ? L.T("Połączono: ", "Connected: ") + c.LastFmUser + L.T(" – wszystko, czego słuchasz, trafia na Twój profil", " – everything you listen to goes to your profile")
                : L.T("Scrobbling: utwory ze Spotify, przeglądarki, Mojej muzyki i radia trafiają na Twój profil Last.fm.",
                      "Scrobbling: songs from Spotify, your browser, My music and radio go to your Last.fm profile.");
            var labels = Labels(L.T("Połącz z Last.fm", "Connect Last.fm"), sub);
            labels.Margin = new Thickness(0, 0, 150, 0);
            row.Children.Add(labels);
            var btn = PillButton(LastFm.Connected ? L.T("Rozłącz", "Disconnect") : L.T("Połącz", "Connect"), !LastFm.Connected);
            btn.HorizontalAlignment = HorizontalAlignment.Right;
            btn.VerticalAlignment = VerticalAlignment.Center;
            btn.MouseLeftButtonUp += async (s, e) =>
            {
                if (LastFm.Connected) { LastFm.Disconnect(); RefreshPage(); return; }
                string err = await LastFm.BeginConnectAsync();
                if (err != null) { MessageBox.Show(this, err, "Last.fm", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
                ((TextBlock)btn.Child).Text = L.T("Czekam na zgodę…", "Waiting for approval…");
                err = await LastFm.FinishConnectAsync();
                if (err != null) MessageBox.Show(this, err, "Last.fm", MessageBoxButton.OK, MessageBoxImage.Warning);
                RefreshPage();
            };
            row.Children.Add(btn);
            AddRow(g, row);
            if (LastFm.Connected)
                Toggle(g, L.T("Scrobbluj", "Scrobble"), L.T("możesz chwilowo wyłączyć, bez rozłączania", "turn off for a while without disconnecting"),
                    c.LastFmEnabled, v => c.LastFmEnabled = v);
            else
            {
                var keys = new StackPanel { Margin = new Thickness(18, 10, 16, 14) };
                keys.Children.Add(new TextBlock
                {
                    Text = L.T("1. last.fm/api/account/create → wpisz dowolną nazwę aplikacji → Submit   2. Skopiuj tutaj API key i Shared secret   3. Kliknij „Połącz”",
                               "1. last.fm/api/account/create → enter any app name → Submit   2. Copy the API key and Shared secret here   3. Click “Connect”"),
                    FontSize = 12, Foreground = TextSub, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
                });
                foreach (var (label, get, set) in new (string, Func<string>, Action<string>)[]
                {
                    ("API key", () => c.LastFmKey, v => c.LastFmKey = v),
                    ("Shared secret", () => c.LastFmSecret, v => c.LastFmSecret = v),
                })
                {
                    keys.Children.Add(new TextBlock { Text = label, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 4) });
                    var box = new TextBox
                    {
                        Text = get() ?? "", FontSize = 13, FontFamily = new FontFamily("Cascadia Mono, Consolas"), Foreground = Brushes.White,
                        Background = Hex("#14FFFFFF"), BorderBrush = Hairline, BorderThickness = new Thickness(1), Padding = new Thickness(10, 6, 10, 6),
                        CaretBrush = Brushes.White,
                    };
                    box.TextChanged += (s, e) => { set(box.Text.Trim()); c.Save(); };
                    keys.Children.Add(box);
                }
                var open = new TextBlock { Text = L.T("Otwórz last.fm/api/account/create ↗", "Open last.fm/api/account/create ↗"), FontSize = 12, Foreground = _accentBrush, Cursor = Cursors.Hand, Margin = new Thickness(0, 8, 0, 0) };
                open.MouseLeftButtonUp += (s, e) =>
                {
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://www.last.fm/api/account/create") { UseShellExecute = true }); } catch { }
                };
                keys.Children.Add(open);
                AddRow(g, keys);
            }
        }

        private void SpotifyGroup(StackPanel page)
        {
            var c = App.Config;
            var g = Group(page, "SPOTIFY");
            var row = new Grid { Margin = new Thickness(18, 12, 16, 12) };
            string sub;
            if (SpotifyService.CanPlay)
                sub = L.T("Połączono", "Connected") + (SpotifyService.UserName.Length > 0 ? ": " + SpotifyService.UserName : "") +
                      L.T(" (Premium) – szybkie wyszukiwanie włącza całe piosenki od razu", " (Premium) – quick search plays full songs instantly");
            else if (SpotifyService.Connected)
                sub = L.T("Połączono, ale konto nie ma Premium – Spotify pozwala sterować odtwarzaniem tylko z Premium, więc grają 30-sekundowe fragmenty",
                          "Connected, but the account isn't Premium – Spotify only allows playback control with Premium, so 30 s previews play");
            else
                sub = L.T("Z kontem Premium piosenki z szybkiego wyszukiwania grają w całości, bez przełączania okna. Bez połączenia – 30-sekundowe fragmenty.",
                          "With Premium, songs from quick search play in full without switching windows. Without it – 30 s previews.");
            var labels = Labels(L.T("Połącz ze Spotify", "Connect Spotify"), sub);
            labels.Margin = new Thickness(0, 0, 150, 0);
            row.Children.Add(labels);
            string idle = SpotifyService.Connected ? L.T("Rozłącz", "Disconnect") : L.T("Połącz", "Connect");
            var btn = PillButton(SpotifyService.Connecting ? L.T("Anuluj", "Cancel") : idle, !SpotifyService.Connected);
            btn.HorizontalAlignment = HorizontalAlignment.Right;
            btn.VerticalAlignment = VerticalAlignment.Center;
            btn.MouseLeftButtonUp += async (s, e) =>
            {
                // drugie kliknięcie w trakcie logowania = anuluj (port od razu wolny)
                if (SpotifyService.Connecting) { SpotifyService.CancelConnect(); ((TextBlock)btn.Child).Text = idle; return; }
                if (SpotifyService.Connected) { SpotifyService.Disconnect(); RefreshPage(); return; }
                if (!SpotifyService.Configured)
                {
                    // bez Client ID - od razu otwieramy stronę, skąd go wziąć
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://developer.spotify.com/dashboard") { UseShellExecute = true }); } catch { }
                    MessageBox.Show(this, L.T("Utwórz aplikację na stronie Spotify, która się otworzyła, i wklej jej Client ID w pole poniżej.",
                                              "Create an app on the Spotify page that just opened and paste its Client ID in the field below."),
                                    "Spotify", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                ((TextBlock)btn.Child).Text = L.T("Anuluj", "Cancel");
                string err = await SpotifyService.ConnectAsync();
                if (!string.IsNullOrEmpty(err)) MessageBox.Show(this, err, "Spotify", MessageBoxButton.OK, MessageBoxImage.Warning);
                RefreshPage();
            };
            row.Children.Add(btn);
            AddRow(g, row);

            if (SpotifyService.DefaultClientId.Length == 0)
            {
                // własny Client ID - dopóki autor nie wbuduje go w aplikację
                var idRow = new StackPanel { Margin = new Thickness(18, 10, 16, 14) };
                idRow.Children.Add(new TextBlock { Text = "Client ID", FontSize = 14, FontWeight = FontWeights.SemiBold });
                idRow.Children.Add(new TextBlock
                {
                    Text = L.T("1. developer.spotify.com → Create app   2. Redirect URI: wklej adres poniżej → Add, zaznacz Web API → Save   3. Skopiuj Client ID tutaj",
                               "1. developer.spotify.com → Create app   2. Redirect URI: paste the address below → Add, tick Web API → Save   3. Copy the Client ID here"),
                    FontSize = 12, Foreground = TextSub, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 8),
                });
                // adres do wklejenia na stronie Spotify - z przyciskiem „Kopiuj”
                var redirect = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                redirect.Children.Add(new TextBlock { Text = SpotifyService.RedirectUri, FontSize = 13, FontFamily = new FontFamily("Cascadia Mono, Consolas"), Foreground = _accentBrush, VerticalAlignment = VerticalAlignment.Center });
                var copyUri = PillButton(L.T("Kopiuj", "Copy"), false);
                copyUri.Padding = new Thickness(14, 4, 14, 5);
                copyUri.HorizontalAlignment = HorizontalAlignment.Right;
                copyUri.MouseLeftButtonUp += (s, e) =>
                {
                    try { Clipboard.SetText(SpotifyService.RedirectUri); ((TextBlock)copyUri.Child).Text = L.T("Skopiowano ✓", "Copied ✓"); } catch { }
                };
                redirect.Children.Add(copyUri);
                idRow.Children.Add(redirect);
                var box = new TextBox
                {
                    Text = c.SpotifyClientId ?? "", FontSize = 13, FontFamily = new FontFamily("Cascadia Mono, Consolas"), Foreground = Brushes.White,
                    Background = Hex("#14FFFFFF"), BorderBrush = Hairline, BorderThickness = new Thickness(1), Padding = new Thickness(10, 6, 10, 6),
                    CaretBrush = Brushes.White,
                };
                var check = new TextBlock { FontSize = 11.5, Margin = new Thickness(0, 5, 0, 0) };
                void Validate()
                {
                    string v = box.Text.Trim();
                    check.Text = v.Length == 0 ? "" : SpotifyService.LooksLikeClientId(v) ? L.T("✓ Wygląda dobrze – kliknij „Połącz”", "✓ Looks good – click “Connect”")
                                                                                     : L.T("Client ID ma 32 znaki (cyfry i litery a–f)", "A Client ID has 32 characters (digits and a–f)");
                    check.Foreground = SpotifyService.LooksLikeClientId(v) ? (Brush)_accentBrush : Hex("#FF6B61");
                }
                // zapis od razu po wklejeniu (bez klikania gdzie indziej)
                box.TextChanged += (s, e) =>
                {
                    Validate();
                    string v = box.Text.Trim();
                    if (v == (c.SpotifyClientId ?? "")) return;
                    c.SpotifyClientId = v;
                    if (SpotifyService.Connected) SpotifyService.Disconnect();     // inny Client ID = trzeba zalogować się od nowa
                    c.Save();
                };
                Validate();
                idRow.Children.Add(box);
                idRow.Children.Add(check);
                var open = new TextBlock { Text = L.T("Otwórz developer.spotify.com ↗", "Open developer.spotify.com ↗"), FontSize = 12, Foreground = _accentBrush, Cursor = Cursors.Hand, Margin = new Thickness(0, 8, 0, 0) };
                open.MouseLeftButtonUp += (s, e) =>
                {
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://developer.spotify.com/dashboard") { UseShellExecute = true }); } catch { }
                };
                idRow.Children.Add(open);
                AddRow(g, idRow);
            }
        }

        /// <summary>Wiersz z polem tekstowym (zapis od razu przy pisaniu) i opcjonalnym linkiem „Otwórz stronę”.</summary>
        private void TextRow(StackPanel group, string title, string hint, string value, Action<string> changed, bool mono, string link = null)
        {
            var c = App.Config;
            var row = new StackPanel { Margin = new Thickness(18, 10, 16, 14) };
            row.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold });
            row.Children.Add(new TextBlock { Text = hint, FontSize = 12, Foreground = TextSub, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 8) });
            var box = new TextBox
            {
                Text = value ?? "", FontSize = 13, Foreground = Brushes.White, Background = Hex("#14FFFFFF"), BorderBrush = Hairline,
                BorderThickness = new Thickness(1), Padding = new Thickness(10, 6, 10, 6), CaretBrush = Brushes.White,
                FontFamily = mono ? new FontFamily("Cascadia Mono, Consolas") : FontFamily,
            };
            box.TextChanged += (s, e) => { changed(box.Text.Trim()); c.Save(); };
            row.Children.Add(box);
            if (link != null)
            {
                var open = new TextBlock { Text = L.T("Otwórz stronę ↗", "Open the page ↗"), FontSize = 12, Foreground = _accentBrush, Cursor = Cursors.Hand, Margin = new Thickness(0, 8, 0, 0) };
                open.MouseLeftButtonUp += (s, e) =>
                {
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(link) { UseShellExecute = true }); } catch { }
                };
                row.Children.Add(open);
            }
            AddRow(group, row);
        }

        private static StackPanel Group(StackPanel page, string header)
        {
            if (header != null)
            {
                page.Children.Add(new TextBlock
                {
                    Text = header, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = TextSub,
                    Margin = new Thickness(4, page.Children.Count == 0 ? 0 : 22, 0, 8),
                });
            }
            var rows = new StackPanel();
            page.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(16), Background = Glass, BorderBrush = Hairline, BorderThickness = new Thickness(1),
                Child = rows, Margin = new Thickness(0, header == null && page.Children.Count > 1 ? 14 : 0, 0, 0),
            });
            return rows;
        }

        private static void AddRow(StackPanel rows, FrameworkElement row)
        {
            if (rows.Children.Count > 0)
                rows.Children.Add(new Border { Height = 1, Background = Hairline, Margin = new Thickness(18, 0, 18, 0) });
            rows.Children.Add(row);
        }

        private static StackPanel Labels(string title, string sub)
        {
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 70, 0) };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold });
            if (!string.IsNullOrEmpty(sub))
                sp.Children.Add(new TextBlock { Text = sub, FontSize = 12, Foreground = TextSub, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
            return sp;
        }

        private void Toggle(StackPanel rows, string title, string sub, bool value, Action<bool> set)
        {
            var g = new Grid { Margin = new Thickness(18, 12, 16, 12), Background = Brushes.Transparent, Cursor = Cursors.Hand };
            g.Children.Add(Labels(title, sub));
            var sw = new Switch(value, _accentBrush) { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(sw);
            g.MouseLeftButtonUp += (s, e) =>
            {
                sw.Toggle();
                set(sw.IsOn);
                Changed();
            };
            AddRow(rows, Hover(g));
        }

        private static Border Hover(FrameworkElement content)
        {
            var b = new Border { Child = content, Background = Brushes.Transparent, CornerRadius = new CornerRadius(14) };
            b.MouseEnter += (s, e) => b.Background = Hex("#08FFFFFF");
            b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
            return b;
        }

        /// <summary>Wybór jednej z kilku opcji - "pigułki" jak w iOS.</summary>
        private static void Segment(StackPanel rows, string title, string sub, (string key, string label)[] options, string current, Action<string> set, bool notify = true)
        {
            var sp = new StackPanel { Margin = new Thickness(18, 13, 16, 14) };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold });
            if (!string.IsNullOrEmpty(sub))
                sp.Children.Add(new TextBlock { Text = sub, FontSize = 12, Foreground = TextSub, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });

            var track = new Border
            {
                CornerRadius = new CornerRadius(12), Background = Hex("#12FFFFFF"), Padding = new Thickness(3),
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0),
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            track.Child = row;
            var items = new Border[options.Length];
            string selected = current;

            void Paint()
            {
                for (int i = 0; i < options.Length; i++)
                {
                    bool on = options[i].key == selected;
                    items[i].Background = on ? Brushes.White : Brushes.Transparent;
                    ((TextBlock)items[i].Child).Foreground = on ? Brushes.Black : Hex("#CCFFFFFF");
                }
            }

            for (int i = 0; i < options.Length; i++)
            {
                string key = options[i].key;
                var item = new Border
                {
                    CornerRadius = new CornerRadius(9), Padding = new Thickness(14, 6, 14, 7), Cursor = Cursors.Hand,
                    Child = new TextBlock { Text = options[i].label, FontSize = 12.5, FontWeight = FontWeights.SemiBold },
                };
                item.MouseEnter += (s, e) => { if (key != selected) item.Background = Hex("#14FFFFFF"); };
                item.MouseLeave += (s, e) => { if (key != selected) item.Background = Brushes.Transparent; };
                item.MouseLeftButtonUp += (s, e) =>
                {
                    selected = key;
                    Paint();
                    set(key);
                    if (notify) Changed();
                };
                items[i] = item;
                row.Children.Add(item);
            }
            Paint();
            sp.Children.Add(track);
            AddRow(rows, sp);
        }

        /// <summary>Wiersz ze skrótem: kliknij i naciśnij nowe klawisze (Esc = anuluj, Backspace = wyłącz).</summary>
        private void HotkeyRow(StackPanel rows, string action, string title)
        {
            var g = new Grid { Margin = new Thickness(18, 10, 16, 10) };
            var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            labels.Children.Add(new TextBlock { Text = title, FontSize = 13.5 });
            var hint = new TextBlock { FontSize = 11.5, Foreground = Hex("#FF6B61"), Visibility = Visibility.Collapsed, Margin = new Thickness(0, 2, 0, 0) };
            labels.Children.Add(hint);
            g.Children.Add(labels);

            var chip = new Border
            {
                CornerRadius = new CornerRadius(10), Padding = new Thickness(6, 4, 6, 4), Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1),
            };
            var keys = new StackPanel { Orientation = Orientation.Horizontal };
            chip.Child = keys;
            g.Children.Add(chip);

            void Render(string text = null)
            {
                keys.Children.Clear();
                if (text != null)
                {
                    keys.Children.Add(new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = _accentBrush, Margin = new Thickness(4, 2, 4, 2) });
                    return;
                }
                var parts = Hotkey.Pretty(App.Config.Shortcut(action));
                if (parts.Count == 0)
                {
                    keys.Children.Add(new TextBlock { Text = L.T("brak", "none"), FontSize = 12, Foreground = TextSub, Margin = new Thickness(4, 2, 4, 2) });
                }
                foreach (var k in parts)
                {
                    keys.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(7), Background = Hex("#1AFFFFFF"), BorderBrush = Hex("#24FFFFFF"),
                        BorderThickness = new Thickness(1, 1, 1, 2), Padding = new Thickness(9, 3, 9, 4), Margin = new Thickness(5, 0, 0, 0), MinWidth = 30,
                        Child = new TextBlock { Text = k, FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
                    });
                }
                bool busy = App.Island != null && App.Island.HotkeyFailures.Contains(action);
                hint.Text = L.T("zajęty przez inny program – wybierz inny", "used by another app – pick another one");
                hint.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            }

            void Stop()
            {
                _capture = null;
                _cancelCapture = null;
                chip.Background = Brushes.Transparent;
                chip.BorderBrush = Brushes.Transparent;
            }

            chip.MouseEnter += (s, e) => { if (_capture == null) chip.Background = Hex("#0FFFFFFF"); };
            chip.MouseLeave += (s, e) => { if (_capture == null) chip.Background = Brushes.Transparent; };
            chip.MouseLeftButtonUp += (s, e) =>
            {
                _cancelCapture?.Invoke();
                Focus();
                Keyboard.Focus(this);
                chip.Background = Hex("#14FFFFFF");
                chip.BorderBrush = _accentBrush;
                Render(L.T("Naciśnij skrót…", "Press keys…"));
                _cancelCapture = () => { Stop(); Render(); };
                _capture = (k, mods) =>
                {
                    if (Hotkey.IsModifier(k)) return;                       // czekamy na właściwy klawisz
                    if (k == Key.Escape) { Stop(); Render(); return; }
                    var c = App.Config;
                    if (c.Shortcuts == null) c.Shortcuts = new System.Collections.Generic.Dictionary<string, string>();
                    if (k == Key.Back || k == Key.Delete)
                    {
                        c.Shortcuts[action] = "";                           // wyłączony
                    }
                    else
                    {
                        if (mods == ModifierKeys.None && !Hotkey.AllowedAlone(k))
                        {
                            Render(L.T("dodaj Ctrl, Alt lub Shift", "add Ctrl, Alt or Shift"));
                            return;
                        }
                        string text = Hotkey.Format(mods, k);
                        // ten sam skrót nie może być przypisany do dwóch akcji
                        foreach (var other in Hotkey.Actions)
                            if (other.key != action && c.Shortcut(other.key) == text) c.Shortcuts[other.key] = "";
                        c.Shortcuts[action] = text;
                    }
                    Stop();
                    Changed();
                    ShowPage(_lastPage);
                };
            };
            Render();
            AddRow(rows, g);
        }

        private static void KeyRow(StackPanel rows, string title, string key)
        {
            var g = new Grid { Margin = new Thickness(18, 11, 16, 11) };
            g.Children.Add(new TextBlock { Text = title, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center });
            var keys = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            foreach (var k in new[] { "Ctrl", "Alt", key })
            {
                keys.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(7), Background = Hex("#1AFFFFFF"), BorderBrush = Hex("#24FFFFFF"),
                    BorderThickness = new Thickness(1, 1, 1, 2), Padding = new Thickness(9, 3, 9, 4), Margin = new Thickness(5, 0, 0, 0),
                    MinWidth = 30,
                    Child = new TextBlock { Text = k, FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
                });
            }
            g.Children.Add(keys);
            AddRow(rows, g);
        }

        private void Tip(StackPanel rows, string icon, string title, string sub)
        {
            var g = new Grid { Margin = new Thickness(16, 12, 16, 12) };
            var circle = new Border
            {
                Width = 34, Height = 34, CornerRadius = new CornerRadius(17), HorizontalAlignment = HorizontalAlignment.Left,
                Background = new SolidColorBrush(Color.FromArgb(46, _accent.R, _accent.G, _accent.B)),
                Child = new Path { Data = Geometry.Parse(icon), Width = 14, Height = 14, Stretch = Stretch.Uniform, Fill = _accentBrush },
            };
            g.Children.Add(circle);
            var labels = Labels(title, sub);
            labels.Margin = new Thickness(48, 0, 0, 0);
            g.Children.Add(labels);
            AddRow(rows, g);
        }

        private Border NowPlayingCard(BitmapSource cover)
        {
            var isl = App.Island;
            string title = isl?.NowTitle;
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var art = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(10), Background = Hex("#2A2A30") };
            if (cover != null) art.Background = new ImageBrush(cover) { Stretch = Stretch.UniformToFill };
            g.Children.Add(art);
            var t = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(t, 1);
            t.Children.Add(new TextBlock
            {
                Text = string.IsNullOrEmpty(title) ? L.T("Nic nie gra", "Nothing playing") : title,
                FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis,
            });
            t.Children.Add(new TextBlock
            {
                Text = string.IsNullOrEmpty(title) ? "Isabelle" : (isl?.NowArtist ?? ""),
                FontSize = 11.5, Foreground = TextSub, TextTrimming = TextTrimming.CharacterEllipsis,
            });
            g.Children.Add(t);
            return new Border
            {
                CornerRadius = new CornerRadius(16), Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 18),
                Background = Glass, BorderBrush = Hairline, BorderThickness = new Thickness(1), Child = g,
            };
        }

        private Border PillButton(string text, bool accent)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(18), Padding = new Thickness(20, 8, 20, 9), Cursor = Cursors.Hand,
                Background = accent ? (Brush)_accentBrush : Brushes.White,
                Child = new TextBlock { Text = text, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black },
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1),
            };
            b.MouseEnter += (s, e) => b.Opacity = 0.9;
            b.MouseLeave += (s, e) => { b.Opacity = 1; ((ScaleTransform)b.RenderTransform).ScaleX = ((ScaleTransform)b.RenderTransform).ScaleY = 1; };
            b.MouseLeftButtonDown += (s, e) => ((ScaleTransform)b.RenderTransform).ScaleX = ((ScaleTransform)b.RenderTransform).ScaleY = 0.96;
            b.MouseLeftButtonUp += (s, e) => ((ScaleTransform)b.RenderTransform).ScaleX = ((ScaleTransform)b.RenderTransform).ScaleY = 1;
            return b;
        }

        private static Border CircleButton(string icon)
        {
            var b = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = Hex("#17FFFFFF"), Cursor = Cursors.Hand,
                Child = new Path
                {
                    Data = Geometry.Parse(icon), Width = 10, Height = 10, Stretch = Stretch.Uniform,
                    Stroke = Brushes.White, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                },
            };
            b.MouseEnter += (s, e) => b.Background = Hex("#2EFFFFFF");
            b.MouseLeave += (s, e) => b.Background = Hex("#17FFFFFF");
            return b;
        }

        /// <summary>Logo Isabelle: ciemny kwadrat z czterema słupkami (drugi różowy).</summary>
        private FrameworkElement MiniIsland(double scale = 1)
        {
            var tile = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(7), Background = Hex("#0E0E10"),
                BorderBrush = Hex("#24FFFFFF"), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center,
                LayoutTransform = new ScaleTransform(scale, scale),
            };
            var bars = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            double[] hs = { 6.5, 13, 10, 4.5 };
            for (int i = 0; i < hs.Length; i++)
            {
                bars.Children.Add(new Border
                {
                    Width = 2.8, Height = hs[i], CornerRadius = new CornerRadius(1.4), Margin = new Thickness(i == 0 ? 0 : 1.3, 0, 0, 0),
                    Background = i == 1 ? Hex("#FF5CA0") : Brushes.White, VerticalAlignment = VerticalAlignment.Center,
                });
            }
            tile.Child = bars;
            return tile;
        }

        private static string ScaleKey(double scale)
        {
            if (Math.Abs(scale - 0.9) < 0.01) return "0.9";
            if (Math.Abs(scale - 1.15) < 0.01) return "1.15";
            if (Math.Abs(scale - 1.3) < 0.01) return "1.3";
            return "1";
        }

        private static SolidColorBrush Hex(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        // ikony (proste kształty, bez plików graficznych)
        private const string IconNote = "M6,0 L16,-2 V11 A3,3 0 1 1 14,8.2 V2 L8,3.2 V13 A3,3 0 1 1 6,10.2 Z";
        private const string IconSparkle = "M8,0 L9.8,6.2 L16,8 L9.8,9.8 L8,16 L6.2,9.8 L0,8 L6.2,6.2 Z";
        private const string IconSound = "M0,5 H4 L9,0 V16 L4,11 H0 Z M11,4.5 H12.8 V11.5 H11 Z M14.4,2 H16.2 V14 H14.4 Z";
        private const string IconSliders = "M0,3 H16 V5 H0 Z M0,11 H16 V13 H0 Z M4,1 A3,3 0 1 1 4,7 A3,3 0 1 1 4,1 Z M12,9 A3,3 0 1 1 12,15 A3,3 0 1 1 12,9 Z";
        private const string IconUpdate = "M7,0 H9 V8 L12,5 L13.4,6.4 L8,11.8 L2.6,6.4 L4,5 L7,8 Z M0,13 H16 V15 H0 Z";
        private const string IconMove = "M8,0 L11,3 H9 V7 H13 V5 L16,8 L13,11 V9 H9 V13 H11 L8,16 L5,13 H7 V9 H3 V11 L0,8 L3,5 V7 H7 V3 H5 Z";
        private const string IconPalette = "M5,0 A5,5 0 1 1 5,10 A5,5 0 1 1 5,0 Z M12,5 A4,4 0 1 1 12,13 A4,4 0 1 1 12,5 Z M4,11 A3.5,3.5 0 1 1 4,18 A3.5,3.5 0 1 1 4,11 Z";
        private const string IconBolt = "M9,0 L2,9 H7 L5,16 L13,6 H8 Z";
        private const string IconClose = "M0,0 L10,10 M10,0 L0,10";

        /// <summary>Przełącznik jak w iOS, w kolorze okładki.</summary>
        private sealed class Switch : Border
        {
            private readonly TranslateTransform _knobShift = new TranslateTransform();
            private readonly Brush _on;
            private static readonly Brush Off = Hex("#2EFFFFFF");
            public bool IsOn { get; private set; }

            public Switch(bool on, Brush onBrush)
            {
                _on = onBrush;
                Width = 44;
                Height = 26;
                CornerRadius = new CornerRadius(13);
                IsHitTestVisible = false;
                Child = new Ellipse
                {
                    Width = 22, Height = 22, Fill = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2, 0, 0, 0),
                    RenderTransform = _knobShift,
                    Effect = new DropShadowEffect { BlurRadius = 5, ShadowDepth = 1, Opacity = 0.35 },
                };
                IsOn = on;
                Background = on ? _on : Off;
                _knobShift.X = on ? 18 : 0;
            }

            public void Toggle()
            {
                IsOn = !IsOn;
                Background = IsOn ? _on : Off;
                _knobShift.BeginAnimation(TranslateTransform.XProperty,
                    new DoubleAnimation(IsOn ? 18 : 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            }
        }
    }
}
