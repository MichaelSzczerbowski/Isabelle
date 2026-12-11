using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace IslandPlayer
{
    /// <summary>
    /// Ekran powitalny przy pierwszym uruchomieniu: kilka szklanych kroków - powitanie, folder z muzyką,
    /// kolor wyspy, gesty i skróty, gotowe. Każdy krok można pominąć.
    /// </summary>
    public sealed class OnboardingWindow : Window
    {
        private readonly Grid _content = new Grid();
        private readonly StackPanel _dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 22) };
        private readonly GlassBackground _glass = new GlassBackground();
        private int _step;
        private const int Steps = 5;

        public static void ShowWindow() => new OnboardingWindow().Show();

        private OnboardingWindow()
        {
            Title = L.T("Witaj w Isabelle", "Welcome to Isabelle");
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Width = 660;
            Height = 540;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
            Foreground = Brushes.White;
            UseLayoutRounding = true;

            var card = new Border { CornerRadius = new CornerRadius(28), BorderBrush = Hex("#2EFFFFFF"), BorderThickness = new Thickness(1), Margin = new Thickness(18) };
            var inner = new Grid();
            var clip = new RectangleGeometry { RadiusX = 27, RadiusY = 27 };
            inner.Clip = clip;
            inner.SizeChanged += (s, e) => clip.Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height);
            inner.Children.Add(_glass);
            card.Child = inner;
            Content = card;
            _glass.SetColors(null, App.Island?.AccentColor ?? Color.FromRgb(255, 92, 160));

            var root = new Grid { Margin = new Thickness(40, 34, 40, 0) };
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.Children.Add(_content);
            Grid.SetRow(_dots, 1);
            root.Children.Add(_dots);
            inner.Children.Add(root);

            MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { } };
            KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) Close();
                else if (e.Key == Key.Right || e.Key == Key.Enter) Go(_step + 1);
                else if (e.Key == Key.Left) Go(_step - 1);
            };
            Go(0);
        }

        private void Go(int step)
        {
            if (step < 0) return;
            if (step >= Steps) { Close(); return; }
            _step = step;
            _content.Children.Clear();
            var page = step switch
            {
                0 => Welcome(),
                1 => Folder(),
                2 => Colors_(),
                3 => Gestures(),
                _ => Done(),
            };
            page.Opacity = 0;
            page.RenderTransform = new TranslateTransform(24, 0);
            _content.Children.Add(page);
            page.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(320)));
            ((TranslateTransform)page.RenderTransform).BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(0, TimeSpan.FromMilliseconds(380)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            _dots.Children.Clear();
            for (int i = 0; i < Steps; i++)
                _dots.Children.Add(new Border { Width = i == step ? 22 : 7, Height = 7, CornerRadius = new CornerRadius(3.5), Margin = new Thickness(3, 0, 3, 0), Background = i == step ? Brushes.White : Hex("#4DFFFFFF") });
        }

        // ================= kroki =================
        private FrameworkElement Welcome()
        {
            var sp = Page();
            sp.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(Logo());
            sp.Children.Add(Title_(L.T("Witaj w Isabelle", "Welcome to Isabelle"), true));
            sp.Children.Add(Sub(L.T("Twoja muzyka w wyspie na krawędzi ekranu – jak Dynamic Island w iPhonie. Spotify, przeglądarka, Twoje pliki, radio i podcasty w jednym miejscu.",
                                    "Your music in an island on the edge of your screen – like Dynamic Island on iPhone. Spotify, your browser, your files, radio and podcasts in one place."), true));
            sp.Children.Add(Buttons(L.T("Zaczynamy", "Let's go"), () => Go(1), null, null, center: true));
            return sp;
        }

        private FrameworkElement Folder()
        {
            var sp = Page();
            sp.Children.Add(Step(1));
            sp.Children.Add(Title_(L.T("Gdzie trzymasz muzykę?", "Where is your music?"), false));
            sp.Children.Add(Sub(L.T("Wskaż folder z plikami MP3 / FLAC – Isabelle zrobi z nich bibliotekę z okładkami, tekstami i miksami. Nie masz plików? Pomiń – Spotify, radio i podcasty działają bez tego.",
                                    "Pick the folder with your MP3 / FLAC files – Isabelle turns them into a library with covers, lyrics and mixes. No files? Skip – Spotify, radio and podcasts work without it."), false));
            var path = new TextBlock { FontSize = 13, Foreground = Hex("#CCFFFFFF"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
            void Show() => path.Text = string.IsNullOrEmpty(App.Config.LibraryFolder) ? "" : "✓  " + App.Config.LibraryFolder;
            Show();
            var choose = Pill(L.T("Wybierz folder…", "Choose folder…"), true, () =>
            {
                using var dlg = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = L.T("Wybierz folder z muzyką", "Choose your music folder"),
                    UseDescriptionForTitle = true,
                    SelectedPath = string.IsNullOrEmpty(App.Config.LibraryFolder) ? Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) : App.Config.LibraryFolder,
                };
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                App.Config.LibraryFolder = dlg.SelectedPath;
                App.Config.Save();
                LibraryService.StartWatching();
                _ = LibraryService.ScanAsync(dlg.SelectedPath);
                Show();
            });
            choose.HorizontalAlignment = HorizontalAlignment.Left;
            choose.Margin = new Thickness(0, 10, 0, 4);
            sp.Children.Add(choose);
            sp.Children.Add(path);
            sp.Children.Add(Buttons(L.T("Dalej", "Next"), () => Go(2), L.T("Pomiń", "Skip"), () => Go(2)));
            return sp;
        }

        private FrameworkElement Colors_()
        {
            var sp = Page();
            sp.Children.Add(Step(2));
            sp.Children.Add(Title_(L.T("Kolor wyspy", "Island color"), false));
            sp.Children.Add(Sub(L.T("Słupki, poświata i napisy. „Z okładki” dobiera kolor do każdej piosenki – możesz to zmienić w każdej chwili w ustawieniach.",
                                    "Bars, glow and labels. “From cover” matches every song – you can change it any time in settings."), false));
            var row = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
            var options = new (string key, string name, Color color)[]
            {
                ("cover", L.T("Z okładki", "From cover"), Colors.Transparent),
                ("pink", "", Color.FromRgb(255, 92, 160)), ("purple", "", Color.FromRgb(160, 120, 255)), ("blue", "", Color.FromRgb(64, 156, 255)),
                ("green", "", Color.FromRgb(30, 215, 96)), ("orange", "", Color.FromRgb(255, 159, 10)), ("red", "", Color.FromRgb(255, 69, 58)),
                ("white", "", Color.FromRgb(235, 235, 240)),
            };
            var rings = new List<(string key, Border ring)>();
            void Paint() { foreach (var (k, r) in rings) r.BorderBrush = k == App.Config.Accent ? Brushes.White : Brushes.Transparent; }
            foreach (var (key, name, color) in options)
            {
                UIElement dot = key == "cover"
                    ? new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Background = new LinearGradientBrush(Color.FromRgb(255, 92, 160), Color.FromRgb(64, 156, 255), 45),
                                   Child = new TextBlock { Text = "A", FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, ToolTip = name }
                    : new Ellipse { Width = 40, Height = 40, Fill = new SolidColorBrush(color) };
                var ring = new Border { Child = dot, BorderThickness = new Thickness(2.5), CornerRadius = new CornerRadius(25), Padding = new Thickness(3), Margin = new Thickness(0, 0, 10, 10), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                string k = key;
                void Pick()
                {
                    App.Config.Accent = k;
                    App.Config.Save();
                    App.Island?.ApplySettings();
                    Paint();
                    _glass.SetColors(null, App.Island?.AccentColor ?? Color.FromRgb(255, 92, 160));
                }
                ring.MouseLeftButtonUp += (s, e) => Pick();
                A11y.Make(ring, key == "cover" ? name : L.T("Kolor ", "Color ") + key, Pick);
                rings.Add((key, ring));
                row.Children.Add(ring);
            }
            Paint();
            sp.Children.Add(row);
            sp.Children.Add(Buttons(L.T("Dalej", "Next"), () => Go(3), L.T("Wstecz", "Back"), () => Go(1)));
            return sp;
        }

        private FrameworkElement Gestures()
        {
            var sp = Page();
            sp.Children.Add(Step(3));
            sp.Children.Add(Title_(L.T("Jak sterować wyspą", "How to use the island"), false));
            var tips = new (string icon, string title, string sub)[]
            {
                ("M4,12 H20 M12,4 V20", L.T("Najedź na wyspę", "Hover the island"), L.T("pełny odtwarzacz z tekstem piosenki", "the full player with lyrics")),
                ("M12,3 V21 M7,8 L12,3 L17,8 M7,16 L12,21 L17,16", L.T("Kółko myszy nad wyspą", "Scroll over the island"), L.T("zmienia głośność", "changes the volume")),
                ("M5,12 H19 M9,8 L5,12 L9,16 M15,8 L19,12 L15,16", L.T("Przeciągnij wyspę", "Drag the island"), L.T("na dowolną krawędź ekranu", "to any edge of the screen")),
                ("M4,5 H20 V19 H4 Z M4,9 H20", L.T("Prawy przycisk", "Right-click"), L.T("menu z Moją muzyką, radiem i ustawieniami", "menu with My music, radio and settings")),
                ("M10,3 A7,7 0 1 1 9.99,3 Z M15.2,15.2 L21,21", "Ctrl + F", L.T("szukanie w Mojej muzyce", "search in My music")),
                ("M12,3 A9,9 0 1 1 11.99,3 Z M9.5,9 A2.6,2.6 0 1 1 13,11.5 C12.2,12 12,12.6 12,13.5 M12,16.5 V17", "F1", L.T("lista wszystkich skrótów i pomoc", "all shortcuts and help")),
            };
            var grid = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (int r = 0; r < 3; r++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int i = 0; i < tips.Length; i++)
            {
                var t = Tip(tips[i].icon, tips[i].title, tips[i].sub);
                Grid.SetColumn(t, i % 2);
                Grid.SetRow(t, i / 2);
                grid.Children.Add(t);
            }
            sp.Children.Add(grid);
            sp.Children.Add(Buttons(L.T("Dalej", "Next"), () => Go(4), L.T("Wstecz", "Back"), () => Go(2)));
            return sp;
        }

        private FrameworkElement Done()
        {
            var sp = Page();
            sp.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(Logo());
            sp.Children.Add(Title_(L.T("Gotowe!", "All set!"), true));
            sp.Children.Add(Sub(L.T("Spotify (całe utwory z Premium), Last.fm, Discord i wygląd wyspy połączysz i ustawisz w Ustawieniach – prawy przycisk na wyspie.",
                                    "Connect Spotify (full songs with Premium), Last.fm, Discord and tune the island in Settings – right-click the island."), true));
            var row = Buttons(L.T("Otwórz Moją muzykę", "Open My music"), () => { Close(); LibraryWindow.ShowWindow(); },
                              L.T("Ustawienia", "Settings"), () => { Close(); App.ShowSettings(); }, center: true);
            sp.Children.Add(row);
            return sp;
        }

        // ================= elementy =================
        private static StackPanel Page() => new StackPanel();

        private static FrameworkElement Step(int n) =>
            new TextBlock { Text = L.T("KROK ", "STEP ") + n + L.T(" Z 3", " OF 3"), FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Hex("#99FFFFFF"), Margin = new Thickness(0, 6, 0, 6) };

        private static FrameworkElement Title_(string text, bool center) =>
            new TextBlock { Text = text, FontSize = 32, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, TextAlignment = center ? TextAlignment.Center : TextAlignment.Left, Margin = new Thickness(0, center ? 18 : 0, 0, 8) };

        private static FrameworkElement Sub(string text, bool center) =>
            new TextBlock { Text = text, FontSize = 14.5, LineHeight = 21, Foreground = Hex("#CCFFFFFF"), TextWrapping = TextWrapping.Wrap, TextAlignment = center ? TextAlignment.Center : TextAlignment.Left, MaxWidth = 520, HorizontalAlignment = center ? HorizontalAlignment.Center : HorizontalAlignment.Left };

        private static FrameworkElement Logo()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Height = 64 };
            double[] hs = { 30, 54, 42, 22 };
            for (int i = 0; i < 4; i++)
            {
                var bar = new Border { Width = 12, Height = hs[i], CornerRadius = new CornerRadius(6), Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center,
                                       Background = i == 1 ? new SolidColorBrush(Color.FromRgb(255, 92, 160)) : Brushes.White };
                var sc = new ScaleTransform(1, 0.4);
                bar.RenderTransformOrigin = new Point(0.5, 0.5);
                bar.RenderTransform = sc;
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(520 + i * 90)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 } });
                sp.Children.Add(bar);
            }
            return sp;
        }

        private static FrameworkElement Tip(string icon, string title, string sub)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 14, 14) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new Border
            {
                Width = 40, Height = 40, CornerRadius = new CornerRadius(10), Background = Hex("#1AFFFFFF"), BorderBrush = Hex("#2EFFFFFF"), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 12, 0),
                Child = new Path { Data = Geometry.Parse(icon), Stroke = Brushes.White, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 18, Height = 18, Stretch = Stretch.Uniform },
            });
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold });
            t.Children.Add(new TextBlock { Text = sub, FontSize = 12.5, Foreground = Hex("#99FFFFFF"), TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            return g;
        }

        private FrameworkElement Buttons(string primary, Action next, string secondary, Action back, bool center = false)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 26, 0, 0), HorizontalAlignment = center ? HorizontalAlignment.Center : HorizontalAlignment.Left };
            var p = Pill(primary, true, next);
            row.Children.Add(p);
            if (secondary != null)
            {
                var s = Pill(secondary, false, back);
                s.Margin = new Thickness(10, 0, 0, 0);
                row.Children.Add(s);
            }
            Dispatcher.BeginInvoke(new Action(() => p.Focus()), System.Windows.Threading.DispatcherPriority.Input);
            return row;
        }

        private static Border Pill(string text, bool primary, Action click)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(20), Height = 40, Padding = new Thickness(22, 0, 22, 0), Cursor = Cursors.Hand,
                Background = primary ? Brushes.White : Hex("#26FFFFFF"),
                Child = new TextBlock { Text = text, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = primary ? Brushes.Black : Brushes.White, VerticalAlignment = VerticalAlignment.Center },
            };
            b.MouseEnter += (s, e) => b.Opacity = 0.88;
            b.MouseLeave += (s, e) => b.Opacity = 1;
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => click();
            A11y.Make(b, text, click);
            return b;
        }

        private static SolidColorBrush Hex(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }
    }
}
