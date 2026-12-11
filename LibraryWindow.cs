using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace IslandPlayer
{
    /// <summary>
    /// okno „Moja muzyka” - pliki z dysku i radio internetowe. Odtwarzanie idzie przez
    /// <see cref="LocalPlayer"/>, a sterowanie (pauza, następny, tekst, okładka) przejmuje wyspa.
    /// </summary>
    public sealed class LibraryWindow : Window
    {
        private static LibraryWindow _current;

        /// <summary>
        /// Otwarcie z wyspy: okno pojawia się tuż pod nią i „wysuwa się” z niej (powiększenie od góry + pojawienie).
        /// </summary>
        public static void OpenFromIsland(Point screenPx)
        {
            // już otwarte - tylko wyciągamy na wierzch (bez ponownej animacji, która dawała mignięcie)
            if (_current != null)
            {
                if (_current.WindowState == WindowState.Minimized) _current.WindowState = WindowState.Normal;
                _current.Activate();
                return;
            }
            var w = new LibraryWindow();
            _current = w;
            w.Closed += (s, e) => _current = null;
            // piksele ekranu → jednostki WPF (skala monitora)
            var src = PresentationSource.FromVisual(App.Island);
            double sx = src?.CompositionTarget?.TransformFromDevice.M11 ?? 1, sy = src?.CompositionTarget?.TransformFromDevice.M22 ?? 1;
            double x = screenPx.X * sx, y = screenPx.Y * sy;
            var area = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)screenPx.X, (int)screenPx.Y)).WorkingArea;
            double areaL = area.Left * sx, areaT = area.Top * sy, areaR = area.Right * sx, areaB = area.Bottom * sy;
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            // okno ma 18 px marginesu na cień - wyrównujemy samą kartę
            w.Left = Math.Clamp(x - w.Width / 2, areaL, Math.Max(areaL, areaR - w.Width));
            w.Top = Math.Clamp(y - 8, areaT, Math.Max(areaT, areaB - w.Height));
            // stan początkowy ustawiamy PRZED pokazaniem - pierwsza klatka jest niewidoczna i już pomniejszona,
            // więc nie ma mignięcia pełnego okna przed startem animacji
            var origin = new Point(x - w.Left, Math.Max(0, y - w.Top));
            w.Opacity = 0;
            w.PrepareIn(origin);
            w.ContentRendered += (s, e) =>
                // start dopiero po pierwszym wyrenderowaniu (budowa list, szkło), żeby animacja nie gubiła klatek
                w.Dispatcher.BeginInvoke(new Action(w.PlayIn), System.Windows.Threading.DispatcherPriority.Background);
            w.Show();
            w.Activate();
        }

        private ScaleTransform _inScale;

        /// <summary>Karta pomniejszona przy punkcie pod wyspą, gotowa do „wysunięcia się”.</summary>
        private void PrepareIn(Point origin)
        {
            if (!(Content is FrameworkElement root)) return;
            root.RenderTransformOrigin = new Point(Math.Clamp(origin.X / Width, 0, 1), Math.Clamp(origin.Y / Height, 0, 1));
            _inScale = new ScaleTransform(0.86, 0.6);
            root.RenderTransform = _inScale;
        }

        /// <summary>Wejście: karta rośnie z punktu pod wyspą i się pojawia.</summary>
        private void PlayIn()
        {
            var d = TimeSpan.FromMilliseconds(340);
            var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
            var back = new System.Windows.Media.Animation.BackEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut, Amplitude = 0.2 };
            if (_inScale != null)
            {
                var ax = new System.Windows.Media.Animation.DoubleAnimation(1, d) { EasingFunction = back };
                ax.Completed += (s, e) => { if (Content is FrameworkElement r) r.RenderTransform = Transform.Identity; };
                _inScale.BeginAnimation(ScaleTransform.ScaleXProperty, ax);
                _inScale.BeginAnimation(ScaleTransform.ScaleYProperty, new System.Windows.Media.Animation.DoubleAnimation(1, d) { EasingFunction = back });
            }
            var fade = new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease };
            fade.Completed += (s, e) => { BeginAnimation(OpacityProperty, null); Opacity = 1; };
            BeginAnimation(OpacityProperty, fade);
        }

        public static void ShowWindow()
        {
            if (_current != null) { _current.Activate(); return; }
            _current = new LibraryWindow();
            _current.Closed += (s, e) => _current = null;
            _current.Show();
            _current.Activate();
        }

        private static readonly Brush TextSub = Hex("#8CFFFFFF");
        private static readonly Brush Glass = Hex("#0DFFFFFF");
        private static readonly Brush GlassHover = Hex("#17FFFFFF");
        private static readonly Brush Hairline = Hex("#12FFFFFF");

        private readonly SolidColorBrush _accent;
        private readonly GlassBackground _glass = new GlassBackground();
        private string _glassPath;
        private BitmapSource _glassLogo;
        private readonly Border _tabHome, _tabSearch, _tabMusic, _tabRadio, _tabPodcasts;
        private HomeView _home;
        private SearchView _searchView;
        private RadioView _radioView;
        private PodcastView _podcastView;
        private readonly Grid _pageHome = new Grid(), _pageSearch = new Grid(), _pageMusic = new Grid(), _pageRadio = new Grid(), _pagePodcasts = new Grid();
        private readonly ListBox _tracksList = MakeList();
        private readonly TextBox _search = MakeBox();
        private readonly TextBlock _folderText = new TextBlock(), _status = new TextBlock();
        private readonly Border _heroArt = new Border();
        private readonly TextBlock _heroKind = new TextBlock(), _heroTitle = new TextBlock(), _heroMeta = new TextBlock();
        private List<LibraryTrack> _shown = new List<LibraryTrack>();

        private LibraryWindow()
        {
            Title = L.T("Isabelle – moja muzyka", "Isabelle – my music");
            Width = 960;
            Height = 690;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
            Foreground = Brushes.White;
            UseLayoutRounding = true;
            _accent = new SolidColorBrush(App.Island?.AccentColor ?? Color.FromRgb(255, 92, 160));

            var outer = new Grid { Margin = new Thickness(18) };
            outer.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(24), Background = Brushes.Black, Opacity = 0.55, Margin = new Thickness(6, 12, 6, 0),
                Effect = new BlurEffect { Radius = 22 }, IsHitTestVisible = false,
            });
            // szkło: płynące kolory okładki / logo pod przyciemnioną szybą, z jasną krawędzią
            var card = new Border
            {
                CornerRadius = new CornerRadius(26), Background = Brushes.Transparent, BorderBrush = Hex("#2EFFFFFF"),
                BorderThickness = new Thickness(1),
            };
            outer.Children.Add(card);
            Content = outer;
            var inner = new Grid();
            var clip = new RectangleGeometry { RadiusX = 25, RadiusY = 25 };
            inner.Clip = clip;
            inner.SizeChanged += (s, e) => clip.Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height);
            inner.Children.Add(_glass);
            inner.Children.Add(new SnowLayer { Count = 60, Strength = 0.55 });   // motyw zimowy (tylko w sezonie / gdy włączony)
            card.Child = inner;

            var root = new Grid { Margin = new Thickness(26, 20, 26, 22) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            inner.Children.Add(root);

            // ---- nagłówek: tytuł, zakładki, zamknij ----
            var head = new Grid { Margin = new Thickness(0, 0, 0, 16), Background = Brushes.Transparent };
            head.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock { Text = L.T("Moja muzyka", "My music"), FontSize = 24, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
            head.Children.Add(titleRow);

            var tabs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 44, 0) };
            _tabHome = Tab(L.T("Główna", "Home"), () => ShowTab(3));
            _tabSearch = Tab(L.T("Szukaj", "Search"), () => ShowTab(4));
            _tabMusic = Tab(L.T("Pliki", "Files"), () => ShowTab(0));
            _tabRadio = Tab(L.T("Radio", "Radio"), () => ShowTab(1));
            _tabPodcasts = Tab(L.T("Podcasty", "Podcasts"), () => ShowTab(2));
            tabs.Children.Add(_tabHome);
            tabs.Children.Add(_tabSearch);
            tabs.Children.Add(_tabMusic);
            tabs.Children.Add(_tabRadio);
            tabs.Children.Add(_tabPodcasts);
            head.Children.Add(tabs);

            var close = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = Hex("#17FFFFFF"), Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                Child = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M0,0 L10,10 M10,0 L0,10"), Stroke = Brushes.White, StrokeThickness = 1.6,
                    Width = 10, Height = 10, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            };
            close.MouseLeftButtonDown += (s, e) => e.Handled = true;
            close.MouseLeftButtonUp += (s, e) => Close();
            head.Children.Add(close);
            root.Children.Add(head);

            var pages = new Grid();
            Grid.SetRow(pages, 1);
            pages.Children.Add(_pageHome);
            pages.Children.Add(_pageSearch);
            pages.Children.Add(_pageMusic);
            pages.Children.Add(_pageRadio);
            pages.Children.Add(_pagePodcasts);
            root.Children.Add(pages);

            BuildMusic();
            BuildRadio();
            ShowTab(3);         // jak w Spotify: zawsze zaczynamy od strony głównej

            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            // F1 = pomoc i skróty
            PreviewKeyDown += (s, e) => { if (e.Key == Key.F1) { e.Handled = true; HelpWindow.ShowWindow(); } };
            A11y.ApplyTextScale(this);
            // Ctrl+F / Ctrl+K = szukaj (jak w Spotify)
            PreviewKeyDown += (s, e) => { if ((e.Key == Key.F || e.Key == Key.K) && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; ShowTab(4); } };

            // kolory tła za tym, co gra: logo stacji albo okładka z wyspy
            var colorTick = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            colorTick.Tick += (s, e) => UpdateGlass();
            colorTick.Start();
            Closed += (s, e) => { colorTick.Stop(); App.TrimMemorySoon(); };
            UpdateGlass();
            LibraryService.Changed += OnLibraryChanged;
            Closed += (s, e) => LibraryService.Changed -= OnLibraryChanged;
        }

        // ================= pliki =================
        private void BuildMusic()
        {
            _pageMusic.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _pageMusic.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _pageMusic.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _pageMusic.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(196) });
            _pageMusic.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // ---- lewy pasek: wszystkie / polubione / playlisty ----
            var sideScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = _side, Margin = new Thickness(0, 0, 16, 0) };
            Grid.SetRowSpan(sideScroll, 3);
            _pageMusic.Children.Add(sideScroll);
            PlaylistStore.Changed += OnPlaylistsChanged;
            Closed += (s, e) => PlaylistStore.Changed -= OnPlaylistsChanged;
            PlayStats.Changed += OnStatsChanged;
            Closed += (s, e) => PlayStats.Changed -= OnStatsChanged;

            // ---- nagłówek widoku jak w Spotify: okładka, rodzaj, nazwa, ile utworów i jak długo ----
            var hero = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _heroArt.Width = _heroArt.Height = 128;
            _heroArt.CornerRadius = new CornerRadius(12);
            _heroArt.Margin = new Thickness(0, 0, 20, 0);
            _heroArt.Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Opacity = 0.5, Direction = 270 };
            _heroArt.MouseLeftButtonUp += (s, e) => { if (_view.StartsWith("pl:")) PickCover(_view.Substring(3)); };
            hero.Children.Add(_heroArt);
            var heroText = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            _heroKind.FontSize = 11.5;
            _heroKind.FontWeight = FontWeights.Bold;
            _heroKind.Foreground = Hex("#B3FFFFFF");
            _heroTitle.FontSize = 36;
            _heroTitle.FontWeight = FontWeights.Bold;
            _heroTitle.TextTrimming = TextTrimming.CharacterEllipsis;
            _heroTitle.Margin = new Thickness(0, 0, 0, 2);
            _heroMeta.FontSize = 12.5;
            _heroMeta.Foreground = TextSub;
            _heroMeta.TextTrimming = TextTrimming.CharacterEllipsis;
            heroText.Children.Add(_heroKind);
            heroText.Children.Add(_heroTitle);
            heroText.Children.Add(_heroMeta);
            Grid.SetColumn(heroText, 1);
            hero.Children.Add(heroText);
            Grid.SetColumn(hero, 1);
            _pageMusic.Children.Add(hero);

            // ---- graj / losowo / więcej, po prawej korektor i szukanie ----
            var actions = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var leftBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var play = PlayButton();
            play.Width = play.Height = 50;
            play.CornerRadius = new CornerRadius(25);
            play.Margin = new Thickness(0);
            leftBtns.Children.Add(play);
            leftBtns.Children.Add(RoundIcon(GlassMenu.ShuffleIcon, L.T("Odtwórz losowo", "Shuffle"), () => Play(0, true), stroke: true));
            Border more = null;
            more = RoundIcon("M5,12 A1.6,1.6 0 1 1 5,12.01 Z M12,12 A1.6,1.6 0 1 1 12,12.01 Z M19,12 A1.6,1.6 0 1 1 19,12.01 Z", L.T("Więcej", "More"), () => MoreMenu(more), stroke: false);
            leftBtns.Children.Add(more);
            actions.Children.Add(leftBtns);
            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Border eqPill = null;
            void OpenEq()
            {
                var menu = new GlassMenu(_accent);
                menu.Custom(EqualizerPanel.Build(_accent, this, () => Dispatcher.BeginInvoke(new Action(OpenEq))));
                menu.Show(eqPill);
            }
            eqPill = Pill(L.T("Korektor", "Equalizer"), false, OpenEq);
            eqPill.Margin = new Thickness(0, 0, 10, 0);
            rightBtns.Children.Add(eqPill);
            var searchRow = SearchRow(_search, L.T("Szukaj w bibliotece…", "Search your library…"));
            searchRow.Width = 250;
            searchRow.Margin = new Thickness(0);
            searchRow.CornerRadius = new CornerRadius(17);
            searchRow.Padding = new Thickness(14, 7, 14, 7);
            rightBtns.Children.Add(searchRow);
            Grid.SetColumn(rightBtns, 1);
            actions.Children.Add(rightBtns);
            Grid.SetRow(actions, 1);
            Grid.SetColumn(actions, 1);
            _search.TextChanged += (s, e) => Filter();
            _pageMusic.Children.Add(actions);

            // lista
            var listHost = ListHost(_tracksList, _status);
            Grid.SetRow(listHost, 2);
            Grid.SetColumn(listHost, 1);
            _pageMusic.Children.Add(listHost);

            // przeciąganie plików: nakładka „upuść tutaj”
            _dropHint.Child = new TextBlock
            {
                Text = L.T("Upuść pliki muzyczne, żeby dodać je do biblioteki", "Drop music files to add them to your library"),
                FontSize = 15, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            _dropHint.Background = Hex("#CC0B0B0D");
            _dropHint.BorderBrush = _accent;
            _dropHint.BorderThickness = new Thickness(2);
            _dropHint.CornerRadius = new CornerRadius(16);
            _dropHint.Visibility = Visibility.Collapsed;
            _dropHint.IsHitTestVisible = false;
            Grid.SetRow(_dropHint, 2);
            Grid.SetColumn(_dropHint, 1);
            _pageMusic.Children.Add(_dropHint);
            AllowDrop = true;
            DragEnter += OnDrag;
            DragOver += OnDrag;
            DragLeave += (s, e) => _dropHint.Visibility = Visibility.Collapsed;
            Drop += OnDrop;
            _tracksList.ItemTemplate = TrackTemplate();
            // jedno kliknięcie w utwór = od razu gra (dalej leci kolejnymi z listy)
            _tracksList.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (IsInsideHeart(e.OriginalSource as DependencyObject)) return;   // serduszko - nie odtwarzamy
                if (ItemsControl.ContainerFromElement(_tracksList, e.OriginalSource as DependencyObject) is ListBoxItem item)
                {
                    int index = _tracksList.ItemContainerGenerator.IndexFromContainer(item);
                    if (index >= 0) Play(index, false);
                }
            };
            _tracksList.KeyDown += (s, e) => { if (e.Key == Key.Enter && _tracksList.SelectedIndex >= 0) Play(_tracksList.SelectedIndex, false); };
            _tracksList.PreviewMouseRightButtonUp += TrackMenu;

            LibraryService.LoadCache();
            UpdateFolder();
            RefreshSidebar();
            Filter();
            if (!string.IsNullOrEmpty(App.Config.LibraryFolder)) _ = LibraryService.ScanAsync(App.Config.LibraryFolder);
        }

        private readonly Border _dropHint = new Border();

        // ================= polubione i playlisty =================
        private readonly StackPanel _side = new StackPanel();
        private string _view = "all";     // all | liked | pl:{id}

        /// <summary>Inteligentne playlisty - układają się same ze statystyk słuchania i dat dodania.</summary>
        private static readonly (string key, string pl, string en, string icon)[] SmartLists =
        {
            ("smart:top", "Najczęściej grane", "Most played", "M16,6 L18.29,8.29 L13.41,13.17 L9.41,9.17 L2,16.59 L3.41,18 L9.41,12 L13.41,16 L19.71,9.71 L22,12 V6 Z"),
            ("smart:new", "Ostatnio dodane", "Recently added", "M19,9 L20.25,6.25 L23,5 L20.25,3.75 L19,1 L17.75,3.75 L15,5 L17.75,6.25 Z M11.5,9.5 L9,4 L6.5,9.5 L1,12 L6.5,14.5 L9,20 L11.5,14.5 L17,12 Z M19,15 L17.75,17.75 L15,19 L17.75,20.25 L19,23 L20.25,20.25 L23,19 L20.25,17.75 Z"),
            ("smart:old", "Dawno niesłuchane", "Not played lately", "M13,3 C8.03,3 4,7.03 4,12 H1 L4.89,15.89 L4.96,16.03 L9,12 H6 C6,8.13 9.13,5 13,5 C16.87,5 20,8.13 20,12 C20,15.87 16.87,19 13,19 C11.07,19 9.32,18.21 8.06,16.94 L6.64,18.36 C8.27,19.99 10.51,21 13,21 C17.97,21 22,16.97 22,12 C22,7.03 17.97,3 13,3 Z M12,8 V13 L16.28,15.54 L17,14.33 L13.5,12.25 V8 Z"),
        };
        private const int SmartLimit = 50;


        private void OnStatsChanged() => Dispatcher.BeginInvoke(new Action(() => { if (_view.StartsWith("smart:")) Filter(); }));

        /// <summary>Menu „Śledź folder”: Pobrane jednym kliknięciem, inny folder albo wyłączenie.</summary>
        private void WatchMenu(FrameworkElement anchor)
        {
            var menu = new GlassMenu(_accent);
            string cur = App.Config.WatchFolder ?? "";
            menu.Header(cur.Length > 0
                ? L.T("Śledzony: ", "Watching: ") + System.IO.Path.GetFileName(cur.TrimEnd('\\'))
                : L.T("Nowa muzyka z folderu sama trafi do biblioteki", "New music from a folder joins your library"));
            string downloads = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (System.IO.Directory.Exists(downloads))
                menu.Check(L.T("Pobrane", "Downloads"), GlassMenu.ListIcon, string.Equals(cur, downloads, StringComparison.OrdinalIgnoreCase), on => SetWatch(on ? downloads : ""));
            menu.Item(L.T("Wybierz inny folder…", "Choose another folder…"), GlassMenu.PlusIcon, () =>
            {
                using var dlg = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = L.T("Folder, z którego nowa muzyka ma trafiać do biblioteki", "Folder whose new music should join your library"),
                    UseDescriptionForTitle = true,
                    SelectedPath = cur.Length > 0 ? cur : downloads,
                };
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) SetWatch(dlg.SelectedPath);
            });
            if (cur.Length > 0)
            {
                menu.Separator();
                menu.Item(L.T("Przestań śledzić", "Stop watching"), GlassMenu.MinusIcon, () => SetWatch(""), danger: true);
            }
            menu.Show(anchor);
        }

        private void SetWatch(string folder)
        {
            App.Config.WatchFolder = folder ?? "";
            App.Config.Save();
            LibraryService.StartWatching();
            _folderText.Text = folder?.Length > 0
                ? L.T("Śledzę: ", "Watching: ") + folder + L.T(" - nowa muzyka sama się doda", " - new music will be added automatically")
                : (App.Config.LibraryFolder ?? "");
        }

        private void OnPlaylistsChanged() => Dispatcher.BeginInvoke(new Action(() =>
        {
            RefreshSidebar();
            if (_view != "all") Filter();
            foreach (var t in _shown) t.NotifyLiked();     // ikonki „+” / ✓ po zmianie playlist
        }));

        private void RefreshSidebar()
        {
            _side.Children.Clear();
            int all = LibraryService.Tracks.Count;
            var tracksNow = LibraryService.Tracks.ToList();
            var byPath = tracksNow.GroupBy(t => t.Path, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            _side.Children.Add(new TextBlock { Text = L.T("Twoja biblioteka", "Your library"), FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(10, 0, 0, 10) });
            _side.Children.Add(SideItem(L.T("Wszystkie utwory", "All songs"), all, "all", null,
                SideArt(null, "all"),
                all + L.T(" utworów", " songs")));
            _side.Children.Add(SideItem(L.T("Polubione utwory", "Liked songs"), PlaylistStore.LikedCount, "liked", null,
                SideArt(null, "liked"),
                L.T("Playlista · ", "Playlist · ") + PlaylistStore.LikedCount + L.T(" utw.", " songs")));
            _side.Children.Add(new TextBlock { Text = L.T("Dla Ciebie", "Made for you"), FontSize = 12, Foreground = TextSub, Margin = new Thickness(12, 16, 0, 4) });
            foreach (var (key, pl, en, icon) in SmartLists)
            {
                var smart = SideItem(L.T(pl, en), -1, key, null,
                    SideArt(null, IconKind(key)), L.T("Układa się sama", "Updates itself"));
                string k = key;
                smart.MouseRightButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    var menu = new GlassMenu(_accent);
                    menu.Item(L.T("Odtwórz", "Play"), GlassMenu.PlayIcon, () => { _view = k; RefreshSidebar(); Filter(); Play(0, false); });
                    menu.Item(L.T("Odtwórz losowo", "Shuffle"), GlassMenu.ShuffleIcon, () => { _view = k; RefreshSidebar(); Filter(); Play(0, true); });
                    menu.Show(smart, atMouse: true);
                };
                _side.Children.Add(smart);
            }
            _side.Children.Add(new TextBlock { Text = L.T("Playlisty", "Playlists"), FontSize = 12, Foreground = TextSub, Margin = new Thickness(12, 16, 0, 4) });
            foreach (var pl in PlaylistStore.Playlists)
            {
                var plTracks = pl.Paths.Where(byPath.ContainsKey).Select(x => byPath[x]).ToList();
                var item = SideItem(pl.Name, pl.Paths.Count, "pl:" + pl.Id, null,
                    PlaylistCover(pl, plTracks, 40), L.T("Playlista · ", "Playlist · ") + pl.Paths.Count + L.T(" utw.", " songs"));
                string id = pl.Id, name = pl.Name;
                item.MouseRightButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    var menu = new GlassMenu(_accent);
                    menu.Item(L.T("Odtwórz", "Play"), GlassMenu.PlayIcon, () => { _view = "pl:" + id; RefreshSidebar(); Filter(); Play(0, false); });
                    menu.Item(L.T("Odtwórz losowo", "Shuffle"), GlassMenu.ShuffleIcon, () => { _view = "pl:" + id; RefreshSidebar(); Filter(); Play(0, true); });
                    menu.Item(L.T("Zmień nazwę…", "Rename…"), GlassMenu.EditIcon, () =>
                    {
                        var n = InputDialog.Ask(this, L.T("Zmień nazwę playlisty", "Rename playlist"), name, L.T("Zapisz", "Save"));
                        if (n != null) PlaylistStore.Rename(id, n);
                    });
                    menu.Item(L.T("Zmień okładkę…", "Change cover…"), CoverIcon, () => PickCover(id));
                    if (!string.IsNullOrEmpty(PlaylistStore.Find(id)?.Cover))
                        menu.Item(L.T("Okładka z utworów", "Cover from songs"), CoverIcon, () => PlaylistStore.SetCover(id, null));
                    menu.Separator();
                    menu.Item(L.T("Usuń playlistę", "Delete playlist"), GlassMenu.TrashIcon, () =>
                    {
                        if (_view == "pl:" + id) _view = "all";
                        PlaylistStore.Delete(id);
                        Filter();
                    }, danger: true);
                    menu.Show(item, atMouse: true);
                };
                _side.Children.Add(item);
            }
            var add = SideItem(L.T("Nowa playlista", "New playlist"), -1, null, null, SideArt(null, "add"), L.T("Utwórz pustą playlistę", "Create an empty playlist"));
            add.MouseLeftButtonUp += (s, e) =>
            {
                var n = InputDialog.Ask(this, L.T("Nowa playlista", "New playlist"), "", L.T("Utwórz", "Create"));
                if (n == null) return;
                var pl = PlaylistStore.Create(n);
                _view = "pl:" + pl.Id;
                RefreshSidebar();
                Filter();
            };
            _side.Children.Add(add);
            var imp = SideItem(L.T("Import ze Spotify", "Import from Spotify"), -1, null, null, SideArt(null, "import"), L.T("Przenieś swoje playlisty", "Bring your playlists over"));
            imp.MouseLeftButtonUp += (s, e) => SpotifyImportWindow.Open(this);
            _side.Children.Add(imp);
        }

        /// <summary>Pozycja paska: nazwa, liczba utworów, opcjonalna ikonka; key = widok do pokazania po kliknięciu.</summary>
        /// <summary>Kwadratowa miniatura w bibliotece po lewej (jak w Spotify): okładka albo kolorowe tło z ikoną.</summary>
        private FrameworkElement SideArt(string cover, string kind)
        {
            if (cover == null) return LibIcons.Tile(kind, 40, _accent);
            var g = new Grid { Width = 40, Height = 40, Clip = new RectangleGeometry(new Rect(0, 0, 40, 40), 6, 6) };
            g.Children.Add(new Border { Background = new ImageBrush(Thumb(cover, 80)) { Stretch = Stretch.UniformToFill } });
            return g;
        }

        private const string CoverIcon = "M4,5 H20 V19 H4 Z M4,15 L9,10 L14,15 L16,13 L20,17 M15.5,8.5 A1.2,1.2 0 1 1 15.49,8.5 Z";

        /// <summary>
        /// Okładka playlisty: własny obrazek, a bez niego kolaż 2×2 z okładek utworów (albo jedna okładka),
        /// a gdy utwory nie mają okładek - szklany kafelek z ikoną playlisty.
        /// </summary>
        private FrameworkElement PlaylistCover(Playlist pl, List<LibraryTrack> tracks, double size)
        {
            double r = size >= 80 ? 12 : 6;
            var g = new Grid { Width = size, Height = size, Clip = new RectangleGeometry(new Rect(0, 0, size, size), r, r) };
            int px = (int)(size * 2);
            if (!string.IsNullOrEmpty(pl.Cover) && System.IO.File.Exists(pl.Cover))
            {
                g.Children.Add(new Border { Background = new ImageBrush(Thumb(pl.Cover, px)) { Stretch = Stretch.UniformToFill } });
                return g;
            }
            var covers = tracks.Select(t => t.CoverPath).Where(c => !string.IsNullOrEmpty(c) && System.IO.File.Exists(c)).Distinct().Take(4).ToList();
            if (covers.Count >= 4)
            {
                var ug = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 2 };
                foreach (var c in covers) ug.Children.Add(new Border { Background = new ImageBrush(Thumb(c, px / 2)) { Stretch = Stretch.UniformToFill } });
                g.Children.Add(ug);
                return g;
            }
            if (covers.Count > 0)
            {
                g.Children.Add(new Border { Background = new ImageBrush(Thumb(covers[0], px)) { Stretch = Stretch.UniformToFill } });
                return g;
            }
            return LibIcons.Tile("playlist", size, _accent);
        }

        /// <summary>Wybór obrazka na okładkę playlisty.</summary>
        private void PickCover(string id)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = L.T("Wybierz okładkę playlisty", "Choose a playlist cover"),
                Filter = L.T("Obrazy", "Images") + "|*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.gif",
            };
            if (dlg.ShowDialog(this) == true) PlaylistStore.SetCover(id, dlg.FileName);
        }

        /// <summary>Który rysunek pasuje do widoku (wszystkie / polubione / listy „dla Ciebie” / playlista).</summary>
        private static string IconKind(string view) => view switch
        {
            "liked" => "liked",
            "smart:top" => "top",
            "smart:new" => "new",
            "smart:old" => "old",
            "all" => "all",
            _ => "playlist",
        };

        private Border SideItem(string text, int count, string key, string icon, FrameworkElement art = null, string sub = null)
        {
            var dock = new DockPanel();
            if (art != null)
            {
                art.Margin = new Thickness(0, 0, 11, 0);
                art.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(art, Dock.Left);
                dock.Children.Add(art);
            }
            else if (icon != null)
            {
                var ic = new System.Windows.Shapes.Path { Data = Geometry.Parse(icon), Fill = _accent, Width = 13, Height = 13, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(ic, Dock.Left);
                dock.Children.Add(ic);
            }
            bool selected = key != null && key == _view;
            var label = new TextBlock
            {
                Text = text, FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = selected ? (art != null ? (Brush)_accent : Brushes.White) : (art != null ? Brushes.White : Hex("#B3FFFFFF")), VerticalAlignment = VerticalAlignment.Center,
            };
            if (art != null && sub != null)
            {
                var two = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                two.Children.Add(label);
                two.Children.Add(new TextBlock { Text = sub, FontSize = 11.5, Foreground = TextSub, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0) });
                dock.Children.Add(two);
            }
            else dock.Children.Add(label);
            var b = new Border
            {
                Child = dock, CornerRadius = new CornerRadius(art != null ? 8 : 12), Padding = art != null ? new Thickness(6) : new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 1),
                Background = selected ? Hex("#1FFFFFFF") : Brushes.Transparent, Cursor = Cursors.Hand,
            };
            b.MouseEnter += (s, e) => { if (!selected) b.Background = Hex("#0DFFFFFF"); };
            b.MouseLeave += (s, e) => { if (!selected) b.Background = Brushes.Transparent; };
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            if (key != null)
            {
                b.MouseLeftButtonUp += (s, e) => { _view = key; RefreshSidebar(); Filter(); };
                A11y.Make(b, text, () => { _view = key; RefreshSidebar(); Filter(); });
            }
            else A11y.Make(b, text, () => b.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent }));
            return b;
        }

        private static bool IsInsideHeart(DependencyObject d)
        {
            while (d != null)
            {
                if (d is FrameworkElement fe && fe.Tag as string == "heart") return true;
                d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return false;
        }

        /// <summary>
        /// Kliknięcie „+”: menu jak w Spotify - zaznaczasz, gdzie ma być utwór (Polubione i dowolne playlisty),
        /// można zaznaczyć kilka naraz, menu zostaje otwarte. Na dole „Nowa playlista”.
        /// </summary>
        private void OnHeart(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (!(sender is FrameworkElement el) || !(el.DataContext is LibraryTrack t)) return;
            var menu = new GlassMenu(_accent);
            menu.Header(L.T("Zapisz w", "Save to"));
            menu.Check(L.T("Polubione", "Liked"), GlassMenu.HeartIcon, t.Liked, on =>
            {
                if (on != t.Liked) PlaylistStore.ToggleLike(t.Path);
                t.NotifyLiked();
                Pop(el, t.Saved);
            });
            if (PlaylistStore.Playlists.Count > 0) menu.Separator();
            foreach (var pl in PlaylistStore.Playlists)
            {
                string id = pl.Id;
                menu.Check(pl.Name, GlassMenu.ListIcon, pl.Paths.Contains(t.Path, StringComparer.OrdinalIgnoreCase), on =>
                {
                    if (on) PlaylistStore.Add(id, t.Path); else PlaylistStore.Remove(id, t.Path);
                    t.NotifyLiked();
                    Pop(el, t.Saved);
                });
            }
            menu.Separator();
            menu.Item(L.T("Nowa playlista…", "New playlist…"), GlassMenu.PlusIcon, () =>
            {
                var n = InputDialog.Ask(this, L.T("Nowa playlista", "New playlist"), "", L.T("Utwórz", "Create"));
                if (n == null) return;
                PlaylistStore.Create(n, new[] { t.Path });
                t.NotifyLiked();
                Pop(el, true);
            });
            menu.Show(el);
        }

        /// <summary>„Pyknięcie” ikonki jak w Spotify: szybkie powiększenie i powrót ze sprężynką.</summary>
        private static void Pop(FrameworkElement el, bool added)
        {
            if (!(el is Border b) || !(b.Child is FrameworkElement icon)) return;
            var sc = new ScaleTransform(1, 1);
            icon.RenderTransform = sc;
            var anim = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(380) };
            anim.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(added ? 1.3 : 0.8, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120)),
                new System.Windows.Media.Animation.QuadraticEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }));
            anim.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(1, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(380)),
                new System.Windows.Media.Animation.BackEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut, Amplitude = 0.5 }));
            sc.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        }

        private const string RadioIcon = "M4.9,19.1 A10,10 0 0 1 4.9,4.9 M19.1,4.9 A10,10 0 0 1 19.1,19.1 M7.8,16.2 A6,6 0 0 1 7.8,7.8 M16.2,7.8 A6,6 0 0 1 16.2,16.2 M12,10.5 A1.5,1.5 0 1 0 12,13.5 A1.5,1.5 0 1 0 12,10.5 Z";
        private const string ArtistIcon = "M12,3 A4,4 0 1 0 12,11 A4,4 0 1 0 12,3 Z M4,21 C4,16.5 7.6,14 12,14 C16.4,14 20,16.5 20,21";

        /// <summary>Menu pod prawym przyciskiem na utworze: polub, dodaj do playlisty, usuń z playlisty.</summary>
        private void TrackMenu(object sender, MouseButtonEventArgs e)
        {
            var item = ItemsControl.ContainerFromElement(_tracksList, e.OriginalSource as DependencyObject) as ListBoxItem;
            if (item?.DataContext is not LibraryTrack t) return;
            e.Handled = true;
            var menu = new GlassMenu(_accent);
            menu.Item(L.T("Odtwórz", "Play"), GlassMenu.PlayIcon, () => Play(_shown.IndexOf(t), false));
            menu.Item(L.T("Radio z tego utworu", "Song radio"), RadioIcon, async () =>
            {
                string r = await AutoplayService.StartRadioAsync(t.Title, t.Artist, t.Path);
                if (r == null) MessageBox.Show(this, L.T("Za mało podobnej muzyki w bibliotece.", "Not enough similar music in your library."), "Isabelle");
            });
            menu.Item(L.T("Przejdź do wykonawcy", "Go to artist"), ArtistIcon, () => ArtistWindow.ShowArtist(t.Artist));
            menu.Check(L.T("Polubione", "Liked"), GlassMenu.HeartIcon, t.Liked, on =>
            {
                if (on != t.Liked) PlaylistStore.ToggleLike(t.Path);
                t.NotifyLiked();
            });
            if (PlaylistStore.Playlists.Count > 0)
            {
                menu.Separator();
                menu.Header(L.T("Dodaj do playlisty", "Add to playlist"));
                foreach (var pl in PlaylistStore.Playlists)
                {
                    string id = pl.Id;
                    menu.Check(pl.Name, GlassMenu.ListIcon, pl.Paths.Contains(t.Path, StringComparer.OrdinalIgnoreCase), on =>
                    {
                        if (on) PlaylistStore.Add(id, t.Path); else PlaylistStore.Remove(id, t.Path);
                        t.NotifyLiked();
                    });
                }
            }
            menu.Separator();
            menu.Item(L.T("Nowa playlista z tym utworem…", "New playlist with this track…"), GlassMenu.PlusIcon, () =>
            {
                var n = InputDialog.Ask(this, L.T("Nowa playlista", "New playlist"), "", L.T("Utwórz", "Create"));
                if (n != null) { PlaylistStore.Create(n, new[] { t.Path }); t.NotifyLiked(); }
            });
            if (_view.StartsWith("pl:"))
            {
                string id = _view.Substring(3);
                menu.Item(L.T("Usuń z tej playlisty", "Remove from this playlist"), GlassMenu.MinusIcon, () => { PlaylistStore.Remove(id, t.Path); t.NotifyLiked(); }, danger: true);
            }
            menu.Show(_tracksList, atMouse: true);
        }

        private void OnDrag(object sender, DragEventArgs e)
        {
            bool files = e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effects = files ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
            if (files && _pageMusic.Visibility != Visibility.Visible) ShowTab(0);
            _dropHint.Visibility = files ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            _dropHint.Visibility = Visibility.Collapsed;
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) Import(paths);
        }

        private void AddFiles()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = L.T("Dodaj muzykę do biblioteki", "Add music to your library"),
                Multiselect = true,
                Filter = L.T("Muzyka", "Music") + "|*.mp3;*.flac;*.m4a;*.aac;*.wav;*.wma|" + L.T("Wszystkie pliki", "All files") + "|*.*",
            };
            if (dlg.ShowDialog(this) == true) Import(dlg.FileNames);
        }

        private async void Import(string[] paths)
        {
            _status.Text = L.T("Dodaję muzykę…", "Adding music…");
            _status.Visibility = Visibility.Visible;
            int n = await LibraryService.ImportAsync(paths);
            UpdateFolder();
            Filter();
            _heroMeta.Text = (n > 0
                ? string.Format(L.T("Dodano {0} utw. · ", "Added {0} tracks · "), n)
                : L.T("Nic nowego do dodania · ", "Nothing new to add · ")) + _heroMeta.Text;
        }

        private void ChooseFolder()
        {
            using var dlg = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = L.T("Wybierz folder z muzyką", "Choose your music folder"),
                UseDescriptionForTitle = true,
                SelectedPath = string.IsNullOrEmpty(App.Config.LibraryFolder)
                    ? Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) : App.Config.LibraryFolder,
            };
            if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
            App.Config.LibraryFolder = dlg.SelectedPath;
            App.Config.Save();
            LibraryService.StartWatching();
            UpdateFolder();
            _ = LibraryService.ScanAsync(dlg.SelectedPath);
        }

        private void UpdateFolder() =>
            _folderText.Text = string.IsNullOrEmpty(App.Config.LibraryFolder)
                ? L.T("Nie wybrano folderu z muzyką", "No music folder chosen")
                : App.Config.LibraryFolder;

        private void OnLibraryChanged() => Dispatcher.BeginInvoke(new Action(() => { Filter(); RefreshSidebar(); }));

        private void Filter()
        {
            string q = (_search.Text ?? "").Trim();
            var all = LibraryService.Tracks.ToList();
            IEnumerable<LibraryTrack> view = all;
            if (_view == "liked") view = all.Where(t => t.Liked);
            else if (_view == "smart:top")
                view = all.Where(t => PlayStats.Plays(t.Path) > 0)
                          .OrderByDescending(t => PlayStats.Plays(t.Path)).ThenByDescending(t => PlayStats.Last(t.Path)).Take(SmartLimit);
            else if (_view == "smart:new") view = all.OrderByDescending(t => t.Added).Take(SmartLimit);
            else if (_view == "smart:old")
            {
                // nie grane od miesiąca albo nigdy - najdawniej słuchane na górze
                long monthAgo = DateTime.UtcNow.AddDays(-30).Ticks;
                view = all.Where(t => PlayStats.Last(t.Path) < monthAgo).OrderBy(t => PlayStats.Last(t.Path)).ThenBy(t => t.Added).Take(SmartLimit);
            }
            else if (_view.StartsWith("pl:"))
            {
                // playlista: w jej kolejności, pomijając pliki, których już nie ma
                var byPath = all.GroupBy(t => t.Path, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
                var pl = PlaylistStore.Find(_view.Substring(3));
                view = pl == null ? Enumerable.Empty<LibraryTrack>() : pl.Paths.Where(byPath.ContainsKey).Select(x => byPath[x]);
            }
            var list = view.ToList();
            _shown = q.Length == 0 ? list
                : list.Where(t => (t.Title + " " + t.Artist + " " + t.Album).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            _tracksList.ItemsSource = _shown;
            _status.Text = all.Count == 0
                ? (string.IsNullOrEmpty(App.Config.LibraryFolder)
                    ? L.T("Przeciągnij tu pliki MP3, kliknij „Dodaj pliki” albo wskaż folder, w którym trzymasz muzykę.", "Drag MP3 files here, click “Add files” or choose the folder where your music is.")
                    : LibraryService.Scanning ? L.T("Szukam muzyki…", "Looking for music…") : L.T("Brak plików muzycznych w tym folderze.", "No music files in this folder."))
                : _shown.Count == 0 && q.Length == 0 && _view == "liked" ? L.T("Kliknij serduszko przy utworze, żeby go polubić.", "Click the heart next to a track to like it.")
                : _shown.Count == 0 && q.Length == 0 && _view == "smart:top" ? L.T("Tu pojawią się utwory, których słuchasz najczęściej. Posłuchaj czegoś z biblioteki!", "Your most played tracks will show up here. Play something from your library!")
                : _shown.Count == 0 && q.Length == 0 && _view == "smart:old" ? L.T("Wszystko słuchane w ostatnim miesiącu 👌", "You've played everything in the last month 👌")
                : _shown.Count == 0 && q.Length == 0 && _view.StartsWith("pl:") ? L.T("Playlista jest pusta. Kliknij prawym przyciskiem utwór i wybierz „Dodaj do playlisty”.", "This playlist is empty. Right-click a track and choose “Add to playlist”.")
                : "";
            _status.Visibility = _status.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateHero(list);
        }

        /// <summary>Nagłówek widoku: kolaż okładek, rodzaj (biblioteka / playlista / dla Ciebie), nazwa, liczba utworów i czas.</summary>
        private void UpdateHero(List<LibraryTrack> list)
        {
            string kind, title;
            if (_view == "liked") { kind = L.T("PLAYLISTA", "PLAYLIST"); title = L.T("Polubione utwory", "Liked songs"); }
            else if (_view.StartsWith("smart:"))
            {
                var sm = SmartLists.FirstOrDefault(x => x.key == _view);
                kind = L.T("STWORZONE DLA CIEBIE", "MADE FOR YOU");
                title = L.T(sm.pl ?? "", sm.en ?? "");
            }
            else if (_view.StartsWith("pl:")) { kind = L.T("PLAYLISTA", "PLAYLIST"); title = PlaylistStore.Find(_view.Substring(3))?.Name ?? ""; }
            else { kind = L.T("BIBLIOTEKA", "LIBRARY"); title = L.T("Wszystkie utwory", "All songs"); }
            _heroKind.Text = kind;
            _heroTitle.Text = title;
            double sec = list.Sum(t => t.Duration);
            string time = sec >= 3600 ? (int)(sec / 3600) + L.T(" godz. ", " h ") + (int)(sec % 3600 / 60) + " min" : (int)(sec / 60) + " min";
            int artists = list.Select(t => ListeningHistory.MainArtist(t.Artist).ToLowerInvariant()).Where(a => a.Length > 0).Distinct().Count();
            string meta = list.Count + L.T(" utworów", " songs") + (sec > 0 ? ", " + time : "") + (artists > 1 ? "  ·  " + artists + L.T(" wykonawców", " artists") : "");
            if (_view == "all" && !string.IsNullOrEmpty(App.Config.LibraryFolder)) meta += "  ·  " + App.Config.LibraryFolder;
            _heroMeta.Text = meta;
            _heroArt.Child = HeroArt(list, _view);
            bool isPl = _view.StartsWith("pl:");
            _heroArt.Cursor = isPl ? Cursors.Hand : null;
            _heroArt.ToolTip = isPl ? L.T("Kliknij, żeby zmienić okładkę", "Click to change the cover") : null;
        }

        private FrameworkElement HeroArt(List<LibraryTrack> list, string view)
        {
            const double size = 128;
            if (view == "liked" || view.StartsWith("smart:")) return LibIcons.Tile(IconKind(view), size, _accent);
            if (view.StartsWith("pl:") && PlaylistStore.Find(view.Substring(3)) is Playlist pl) return PlaylistCover(pl, list, size);
            var covers = list.Select(t => t.CoverPath).Where(p => !string.IsNullOrEmpty(p) && System.IO.File.Exists(p)).Distinct().Take(4).ToList();
            var g = new Grid { Width = size, Height = size, Clip = new RectangleGeometry(new Rect(0, 0, size, size), 12, 12) };
            if (covers.Count >= 4)
            {
                var ug = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 2 };
                foreach (var c in covers) ug.Children.Add(new Border { Background = new ImageBrush(Thumb(c, 140)) { Stretch = Stretch.UniformToFill } });
                g.Children.Add(ug);
            }
            else if (covers.Count > 0) g.Children.Add(new Border { Background = new ImageBrush(Thumb(covers[0], 260)) { Stretch = Stretch.UniformToFill } });
            else return LibIcons.Tile(IconKind(view), size, _accent);
            return g;
        }

        private static ImageSource Thumb(string path, int w)
        {
            try
            {
                var b = new BitmapImage();
                b.BeginInit();
                b.UriSource = new Uri(path);
                b.DecodePixelWidth = w;
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.EndInit();
                b.Freeze();
                return b;
            }
            catch { return null; }
        }

        /// <summary>Okrągły przycisk z ikoną (losowo, więcej) obok dużego „graj”.</summary>
        private Border RoundIcon(string geo, string tip, Action click, bool stroke)
        {
            var path = new System.Windows.Shapes.Path { Data = Geometry.Parse(geo), Width = 20, Height = 20, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (stroke) { path.Stroke = Hex("#D9FFFFFF"); path.StrokeThickness = 1.8; path.StrokeStartLineCap = path.StrokeEndLineCap = PenLineCap.Round; path.StrokeLineJoin = PenLineJoin.Round; }
            else { path.Fill = Hex("#D9FFFFFF"); path.Width = 22; path.Height = 6; }
            var b = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Background = Brushes.Transparent, Margin = new Thickness(12, 0, 0, 0), Cursor = Cursors.Hand, ToolTip = tip, Child = path };
            b.MouseEnter += (s, e) => b.Background = Hex("#17FFFFFF");
            b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => click();
            A11y.Make(b, tip, click);
            return b;
        }

        /// <summary>„⋯”: dodawanie plików, folder z muzyką i śledzenie folderu.</summary>
        private void MoreMenu(FrameworkElement anchor)
        {
            var menu = new GlassMenu(_accent);
            menu.Header(string.IsNullOrEmpty(App.Config.LibraryFolder) ? L.T("Nie wybrano folderu z muzyką", "No music folder chosen") : App.Config.LibraryFolder);
            menu.Item(L.T("Dodaj pliki…", "Add files…"), GlassMenu.PlusIcon, AddFiles);
            menu.Item(L.T("Wybierz folder z muzyką…", "Choose music folder…"), GlassMenu.ListIcon, ChooseFolder);
            menu.Item(string.IsNullOrEmpty(App.Config.WatchFolder) ? L.T("Śledź folder…", "Watch a folder…") : L.T("Śledzony folder…", "Watched folder…"),
                      GlassMenu.EditIcon, () => Dispatcher.BeginInvoke(new Action(() => WatchMenu(anchor))));
            menu.Show(anchor);
        }

        private void Play(int index, bool shuffle)
        {
            if (_shown.Count == 0) return;
            if (shuffle) index = new Random().Next(_shown.Count);
            LocalPlayer.PlayTracks(_shown, Math.Clamp(index, 0, _shown.Count - 1), shuffle);
        }

        private sealed class VisibleConverter : System.Windows.Data.IValueConverter
        {
            private readonly bool _whenTrue;
            public VisibleConverter(bool whenTrue) => _whenTrue = whenTrue;
            public object Convert(object value, Type t, object p, System.Globalization.CultureInfo c) =>
                (value is bool b && b) == _whenTrue ? Visibility.Visible : Visibility.Collapsed;
            public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) => throw new NotSupportedException();
        }

        /// <summary>Kolor serduszka: polubione = pełne w kolorze akcentu, inaczej samo jasne obramowanie.</summary>
        private sealed class HeartConverter : System.Windows.Data.IValueConverter
        {
            private readonly Brush _accent;
            private readonly bool _fill;
            public HeartConverter(Brush accent, bool fill) { _accent = accent; _fill = fill; }
            public object Convert(object value, Type t, object p, System.Globalization.CultureInfo c)
            {
                bool liked = value is bool b && b;
                if (_fill) return liked ? _accent : Brushes.Transparent;
                return liked ? _accent : Hex("#59FFFFFF");
            }
            public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) => throw new NotSupportedException();
        }

        /// <summary>Miniatura okładki z pliku (mała, bez blokowania pliku); pusta ścieżka = brak obrazka.</summary>
        private sealed class CoverConverter : System.Windows.Data.IValueConverter
        {
            public object Convert(object value, Type t, object p, System.Globalization.CultureInfo c)
            {
                if (value is string path && path.Length > 0 && System.IO.File.Exists(path))
                {
                    try
                    {
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.UriSource = new Uri(path);
                        bmp.DecodePixelWidth = 96;
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.EndInit();
                        bmp.Freeze();
                        return bmp;
                    }
                    catch { }
                }
                return null;
            }
            public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) => throw new NotSupportedException();
        }

        private DataTemplate TrackTemplate()
        {
            // kolumny jak w Spotify: # | okładka + tytuł i wykonawca | album | serduszko, tekst, czas
            var grid = new FrameworkElementFactory(typeof(Grid));
            foreach (var w in new[] { new GridLength(IndexW), GridLength.Auto, new GridLength(1, GridUnitType.Star), new GridLength(0.7, GridUnitType.Star), new GridLength(RightW) })
            {
                var cd = new FrameworkElementFactory(typeof(ColumnDefinition));
                cd.SetValue(ColumnDefinition.WidthProperty, w);
                grid.AppendChild(cd);
            }
            var num = new FrameworkElementFactory(typeof(TextBlock));
            num.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("(ItemsControl.AlternationIndex)")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(ListBoxItem), 1),
                Converter = new IndexConverter(),
            });
            num.SetValue(TextBlock.FontSizeProperty, 13.0);
            num.SetValue(TextBlock.ForegroundProperty, TextSub);
            num.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            grid.AppendChild(num);

            // okładka 42 px (zaokrąglona), pod spodem nutka gdy okładki brak
            var art = new FrameworkElementFactory(typeof(Grid));
            art.SetValue(FrameworkElement.WidthProperty, 42.0);
            art.SetValue(FrameworkElement.HeightProperty, 42.0);
            art.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 12, 0));
            art.SetValue(Grid.ColumnProperty, 1);
            art.SetValue(UIElement.ClipProperty, new RectangleGeometry(new Rect(0, 0, 42, 42), 8, 8));
            var artBg = new FrameworkElementFactory(typeof(Border));
            artBg.SetValue(Border.BackgroundProperty, Hex("#1FFFFFFF"));
            art.AppendChild(artBg);
            var note = new FrameworkElementFactory(typeof(TextBlock));
            note.SetValue(TextBlock.TextProperty, "♪");
            note.SetValue(TextBlock.FontSizeProperty, 18.0);
            note.SetValue(TextBlock.ForegroundProperty, Hex("#66FFFFFF"));
            note.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            note.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            art.AppendChild(note);
            var img = new FrameworkElementFactory(typeof(Image));
            img.SetBinding(Image.SourceProperty, new System.Windows.Data.Binding("CoverPath") { Converter = new CoverConverter() });
            img.SetValue(Image.StretchProperty, Stretch.UniformToFill);
            art.AppendChild(img);
            grid.AppendChild(art);

            var texts = new FrameworkElementFactory(typeof(StackPanel));
            texts.SetValue(Grid.ColumnProperty, 2);
            texts.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            var title = new FrameworkElementFactory(typeof(TextBlock));
            title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Title"));
            title.SetValue(TextBlock.FontSizeProperty, 14.0);
            title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            title.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            var sub = new FrameworkElementFactory(typeof(TextBlock));
            sub.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Artist"));
            sub.SetValue(TextBlock.FontSizeProperty, 12.0);
            sub.SetValue(TextBlock.ForegroundProperty, TextSub);
            sub.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            texts.AppendChild(title);
            texts.AppendChild(sub);
            grid.AppendChild(texts);
            var album = new FrameworkElementFactory(typeof(TextBlock));
            album.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Album"));
            album.SetValue(TextBlock.FontSizeProperty, 12.5);
            album.SetValue(TextBlock.ForegroundProperty, TextSub);
            album.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            album.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            album.SetValue(FrameworkElement.MarginProperty, new Thickness(12, 0, 12, 0));
            album.SetValue(Grid.ColumnProperty, 3);
            grid.AppendChild(album);

            // plakietka „LRC” / „tekst”, gdy utwór ma zapisany tekst
            var right = new FrameworkElementFactory(typeof(StackPanel));
            right.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            right.SetValue(Grid.ColumnProperty, 4);
            right.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            right.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            // „+” jak w Spotify: kółko z plusem, a gdy utwór jest polubiony / na playliście - pełne kółko z ptaszkiem
            var heartBtn = new FrameworkElementFactory(typeof(Border));
            heartBtn.SetValue(FrameworkElement.TagProperty, "heart");
            heartBtn.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            heartBtn.SetValue(Border.PaddingProperty, new Thickness(6));
            heartBtn.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
            heartBtn.SetValue(FrameworkElement.CursorProperty, Cursors.Hand);
            heartBtn.SetValue(FrameworkElement.ToolTipProperty, L.T("Polub albo dodaj do playlisty", "Like or add to a playlist"));
            heartBtn.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler(OnHeart));
            var icon = new FrameworkElementFactory(typeof(Grid));
            icon.SetValue(FrameworkElement.WidthProperty, 18.0);
            icon.SetValue(FrameworkElement.HeightProperty, 18.0);
            icon.SetValue(UIElement.RenderTransformOriginProperty, new Point(0.5, 0.5));
            var plus = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            plus.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M1,10 A9,9 0 1 1 19,10 A9,9 0 1 1 1,10 Z M10,6 L10,14 M6,10 L14,10"));
            plus.SetValue(System.Windows.Shapes.Shape.StretchProperty, Stretch.Uniform);
            plus.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty, 1.6);
            plus.SetValue(System.Windows.Shapes.Shape.StrokeStartLineCapProperty, PenLineCap.Round);
            plus.SetValue(System.Windows.Shapes.Shape.StrokeEndLineCapProperty, PenLineCap.Round);
            plus.SetValue(System.Windows.Shapes.Shape.StrokeProperty, Hex("#8CFFFFFF"));
            plus.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("Saved") { Converter = new VisibleConverter(false) });
            icon.AppendChild(plus);
            var done = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            done.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M10,0 A10,10 0 1 1 9.99,0 Z"));
            done.SetValue(System.Windows.Shapes.Shape.StretchProperty, Stretch.Uniform);
            done.SetValue(System.Windows.Shapes.Shape.FillProperty, _accent);
            done.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("Saved") { Converter = new VisibleConverter(true) });
            icon.AppendChild(done);
            var check = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            check.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M5.5,10.2 L8.6,13.2 L14.5,7"));
            check.SetValue(FrameworkElement.WidthProperty, 10.0);
            check.SetValue(FrameworkElement.HeightProperty, 8.0);
            check.SetValue(System.Windows.Shapes.Shape.StretchProperty, Stretch.Uniform);
            check.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty, 2.0);
            check.SetValue(System.Windows.Shapes.Shape.StrokeStartLineCapProperty, PenLineCap.Round);
            check.SetValue(System.Windows.Shapes.Shape.StrokeEndLineCapProperty, PenLineCap.Round);
            check.SetValue(System.Windows.Shapes.Shape.StrokeLineJoinProperty, PenLineJoin.Round);
            check.SetValue(System.Windows.Shapes.Shape.StrokeProperty, Brushes.Black);
            check.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            check.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            check.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("Saved") { Converter = new VisibleConverter(true) });
            icon.AppendChild(check);
            heartBtn.AppendChild(icon);
            right.AppendChild(heartBtn);
            var badge = new FrameworkElementFactory(typeof(TextBlock));
            badge.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("LyricsBadge"));
            badge.SetValue(TextBlock.FontSizeProperty, 10.5);
            badge.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            badge.SetValue(TextBlock.ForegroundProperty, Hex("#8CFFFFFF"));
            badge.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            badge.SetValue(FrameworkElement.ToolTipProperty, L.T("Tekst piosenki zapisany - w wyspie pojawi się od razu", "Lyrics saved - they show up in the island instantly"));
            right.AppendChild(badge);
            var time = new FrameworkElementFactory(typeof(TextBlock));
            time.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Time"));
            time.SetValue(TextBlock.FontSizeProperty, 12.0);
            time.SetValue(TextBlock.ForegroundProperty, TextSub);
            time.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            time.SetValue(TextBlock.MarginProperty, new Thickness(12, 0, 4, 0));
            right.AppendChild(time);
            grid.AppendChild(right);
            return new DataTemplate { VisualTree = grid };
        }

        // ================= radio =================
        private void BuildRadio() => _pageRadio.Children.Add(_radioView = new RadioView(_accent));

        private void UpdateGlass()
        {
            BitmapSource src = null;
            string path = LocalPlayer.LogoPath;
            if (path != null)
            {
                if (path != _glassPath)
                {
                    _glassPath = path;
                    try
                    {
                        var b = new BitmapImage();
                        b.BeginInit();
                        b.UriSource = new Uri(path);
                        b.DecodePixelWidth = 96;
                        b.CacheOption = BitmapCacheOption.OnLoad;
                        b.EndInit();
                        b.Freeze();
                        _glassLogo = b;
                    }
                    catch { _glassLogo = null; }
                }
                src = _glassLogo;
            }
            src ??= App.Island?.CoverImage;
            _glass.SetColors(src, App.Island?.AccentColor ?? Color.FromRgb(255, 92, 160));
        }

        // ================= wspólne =================
        private void ShowTab(int i)
        {
            _pageHome.Visibility = i == 3 ? Visibility.Visible : Visibility.Collapsed;
            if (i == 3)
            {
                if (_home == null) _pageHome.Children.Add(_home = new HomeView(_accent));
                _home.Refresh();
            }
            _pageMusic.Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed;
            _pageRadio.Visibility = i == 1 ? Visibility.Visible : Visibility.Collapsed;
            _pagePodcasts.Visibility = i == 2 ? Visibility.Visible : Visibility.Collapsed;
            // podcasty budujemy dopiero przy pierwszym otwarciu zakładki (wczytują listę z internetu)
            if (i == 2 && _pagePodcasts.Children.Count == 0) _pagePodcasts.Children.Add(_podcastView = new PodcastView(_accent));
            _pageSearch.Visibility = i == 4 ? Visibility.Visible : Visibility.Collapsed;
            if (i == 4)
            {
                if (_searchView == null)
                    _pageSearch.Children.Add(_searchView = new SearchView(_accent,
                        v => { _view = v; _search.Text = ""; RefreshSidebar(); Filter(); ShowTab(0); },
                        key => { ShowTab(1); _radioView?.OpenCategory(key); },
                        show => { ShowTab(2); _podcastView?.OpenShow(show); },
                        () => { ShowTab(2); _podcastView?.OpenHome(); }));
                _searchView.FocusBox();
            }
            PaintTab(_tabHome, i == 3);
            PaintTab(_tabSearch, i == 4);
            PaintTab(_tabMusic, i == 0);
            PaintTab(_tabRadio, i == 1);
            PaintTab(_tabPodcasts, i == 2);
            if (App.Config.LibraryTab != i) { App.Config.LibraryTab = i; App.Config.Save(); }
        }

        private Border Tab(string text, Action click)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(15), Height = 30, Padding = new Thickness(16, 0, 16, 0), Margin = new Thickness(4, 0, 0, 0), Cursor = Cursors.Hand,
                Child = CenteredText(text, 13, Brushes.White),
            };
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => click();
            A11y.Make(b, text, click);
            return b;
        }

        private void PaintTab(Border b, bool on)
        {
            b.Background = on ? Brushes.White : Glass;
            ((TextBlock)b.Child).Foreground = on ? Brushes.Black : Brushes.White;
        }

        private System.Windows.Shapes.Path _playIcon;
        private Border _playBtn;

        private void OnPlayerChangedForButton() => Dispatcher.BeginInvoke(new Action(RefreshPlayIcon));

        /// <summary>▶ gdy nic nie gra (albo pauza), ❚❚ gdy gra muzyka z biblioteki.</summary>
        private void RefreshPlayIcon()
        {
            if (_playIcon == null) return;
            bool playing = LocalPlayer.CurrentTrack != null && LocalPlayer.IsPlaying;
            string geo = playing ? "M0,0 H5 V16 H0 Z M9,0 H14 V16 H9 Z" : "M0,0 L14,8 L0,16 Z";
            if (_playIcon.Tag as string == geo) return;
            _playIcon.Tag = geo;
            _playIcon.Data = Geometry.Parse(geo);
            _playIcon.Margin = new Thickness(playing ? 0 : 3, 0, 0, 0);
            _playBtn.ToolTip = playing ? L.T("Pauza", "Pause")
                             : LocalPlayer.CurrentTrack != null ? L.T("Wznów", "Resume") : L.T("Odtwórz", "Play");
        }

        /// <summary>Okrągły przycisk „graj” w kolorze akcentu (jak w Spotify) - odpala losowy utwór z biblioteki.</summary>
        private Border PlayButton()
        {
            var icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M0,0 L14,8 L0,16 Z"), Fill = Brushes.Black, Width = 14, Height = 16, Stretch = Stretch.Uniform,
                Margin = new Thickness(3, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            var b = new Border
            {
                Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Background = _accent, Child = icon,
                Margin = new Thickness(10, 0, 0, 0), Cursor = Cursors.Hand, ToolTip = L.T("Odtwórz losowo", "Play shuffled"),
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1),
            };
            var sc = (ScaleTransform)b.RenderTransform;
            b.MouseEnter += (s, e) => sc.ScaleX = sc.ScaleY = 1.06;
            b.MouseLeave += (s, e) => sc.ScaleX = sc.ScaleY = 1;
            b.MouseLeftButtonDown += (s, e) => { sc.ScaleX = sc.ScaleY = 0.94; e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) =>
            {
                sc.ScaleX = sc.ScaleY = 1.06;
                e.Handled = true;
                // gra coś z biblioteki → pauza / wznowienie; nic nie gra → losowy utwór
                if (LocalPlayer.CurrentTrack != null && _shown.Any(t => t.Path == LocalPlayer.CurrentTrack.Path)) LocalPlayer.TogglePause();
                else Play(0, false);
                RefreshPlayIcon();
            };
            _playIcon = icon;
            _playBtn = b;
            LocalPlayer.Changed += OnPlayerChangedForButton;
            Closed += (s, e) => LocalPlayer.Changed -= OnPlayerChangedForButton;
            RefreshPlayIcon();
            return b;
        }

        /// <summary>
        /// Napis idealnie na środku przycisku: czcionka Segoe UI Variable ma duży zapas pod literami,
        /// więc ściskamy wysokość linii do rozmiaru liter i centrujemy w pionie.
        /// </summary>
        private static TextBlock CenteredText(string text, double size, Brush fg) => new TextBlock
        {
            Text = text, FontSize = size, FontWeight = FontWeights.SemiBold, Foreground = fg,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight, LineHeight = size + 1,
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 1, 0, 0),
        };

        private Border Pill(string text, bool accent, Action click)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(17), Height = 34, Padding = new Thickness(16, 0, 16, 0), Margin = new Thickness(8, 0, 0, 0), Cursor = Cursors.Hand,
                Background = accent ? (Brush)_accent : Hex("#1FFFFFFF"), VerticalAlignment = VerticalAlignment.Center,
                Child = CenteredText(text, 13, accent ? Brushes.Black : Brushes.White),
            };
            b.MouseEnter += (s, e) => b.Opacity = 0.85;
            b.MouseLeave += (s, e) => b.Opacity = 1;
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => click();
            A11y.Make(b, text, click);
            return b;
        }

        private static Border SearchRow(TextBox box, string placeholder)
        {
            var g = new Grid();
            var hint = new TextBlock { Text = placeholder, Foreground = Hex("#55FFFFFF"), FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            box.TextChanged += (s, e) => hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            g.Children.Add(hint);
            g.Children.Add(box);
            return new Border
            {
                Background = Glass, BorderBrush = Hairline, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 8, 14, 8), Margin = new Thickness(0, 0, 0, 10), Child = g,
            };
        }

        private const double IndexW = 34, RightW = 130;

        private sealed class IndexConverter : System.Windows.Data.IValueConverter
        {
            public object Convert(object value, Type t, object p, System.Globalization.CultureInfo c) => value is int i ? (i + 1).ToString() : "";
            public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) => throw new NotSupportedException();
        }

        /// <summary>Lista utworów bez ramki, z nagłówkiem kolumn (# · Tytuł · Album · czas) jak w Spotify.</summary>
        private static Border ListHost(ListBox list, TextBlock status)
        {
            var outer = new Grid();
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var head = new Grid { Margin = new Thickness(12, 0, 16, 0), Height = 30 };
            foreach (var w in new[] { new GridLength(IndexW), new GridLength(1, GridUnitType.Star), new GridLength(0.7, GridUnitType.Star), new GridLength(RightW) })
                head.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            TextBlock H(string t, int col)
            {
                var tb = new TextBlock { Text = t, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = TextSub, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(tb, col);
                head.Children.Add(tb);
                return tb;
            }
            H("#", 0);
            H(L.T("TYTUŁ", "TITLE"), 1).Margin = new Thickness(54, 0, 0, 0);
            H("ALBUM", 2).Margin = new Thickness(12, 0, 0, 0);
            var clock = new System.Windows.Shapes.Path { Data = Geometry.Parse("M12,2 A10,10 0 1 1 11.99,2 Z M12,6 V12 L16,14"), Stroke = TextSub, StrokeThickness = 1.6, Width = 13, Height = 13, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            Grid.SetColumn(clock, 3);
            head.Children.Add(clock);
            outer.Children.Add(head);
            outer.Children.Add(new Border { Height = 1, Background = Hairline, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 6, 0) });
            var g = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            Grid.SetRow(g, 1);
            outer.Children.Add(g);
            list.AlternationCount = int.MaxValue;
            g.Children.Add(list);
            status.FontSize = 13;
            status.Foreground = TextSub;
            status.TextWrapping = TextWrapping.Wrap;
            status.TextAlignment = TextAlignment.Center;
            status.HorizontalAlignment = HorizontalAlignment.Center;
            status.VerticalAlignment = VerticalAlignment.Center;
            status.Margin = new Thickness(30);
            status.IsHitTestVisible = false;
            g.Children.Add(status);
            return new Border { Background = Brushes.Transparent, Child = outer };
        }

        private static TextBox MakeBox() => new TextBox
        {
            Background = Brushes.Transparent, Foreground = Brushes.White, BorderThickness = new Thickness(0), FontSize = 13.5,
            CaretBrush = Brushes.White, VerticalContentAlignment = VerticalAlignment.Center,
        };

        private static ListBox MakeList()
        {
            var list = new ListBox
            {
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Brushes.White,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
            VirtualizingPanel.SetIsVirtualizing(list, true);
            VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
            // ciemne, zaokrąglone wiersze zamiast systemowego niebieskiego zaznaczenia
            var item = new Style(typeof(ListBoxItem));
            item.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 7, 12, 7)));
            item.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            var tpl = new ControlTemplate(typeof(ListBoxItem));
            var bd = new FrameworkElementFactory(typeof(Border), "Bd");
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.SetValue(Border.PaddingProperty, new System.Windows.TemplateBindingExtension(Control.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, Hex("#12FFFFFF"), "Bd"));
            var sel = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
            sel.Setters.Add(new Setter(Border.BackgroundProperty, Hex("#24FFFFFF"), "Bd"));
            tpl.Triggers.Add(hover);
            tpl.Triggers.Add(sel);
            item.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            list.ItemContainerStyle = item;
            return list;
        }

        private static SolidColorBrush Hex(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }
    }
}
