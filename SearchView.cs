using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace IslandPlayer
{
    /// <summary>
    /// Wyszukiwarka jak w Spotify: wyniki na żywo podczas pisania - najlepszy wynik, utwory (Twoje i z katalogu),
    /// wykonawcy, albumy, playlisty, stacje radiowe i podcasty. Bez wpisanego tekstu: ostatnie wyszukiwania
    /// i kolorowe kafelki do przeglądania.
    /// </summary>
    public sealed class SearchView : Grid
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        private static readonly Brush Sub = Hex("#8CFFFFFF");
        private const double TileW = 150;

        private readonly SolidColorBrush _accent;
        private readonly Action<string> _openView, _openRadio;
        private readonly Action<PodcastShow> _openPodcast;
        private readonly Action _openPodcasts;
        private readonly TextBox _box = new TextBox();
        private readonly StackPanel _body = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        private readonly ScrollViewer _scroll;
        private readonly System.Windows.Threading.DispatcherTimer _debounce = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(280) };
        private int _id;

        public SearchView(SolidColorBrush accent, Action<string> openView, Action<string> openRadio, Action<PodcastShow> openPodcast, Action openPodcasts)
        {
            _accent = accent;
            _openView = openView;
            _openRadio = openRadio;
            _openPodcast = openPodcast;
            _openPodcasts = openPodcasts;
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // ---- duże pole szukania ----
            var bar = new Grid { Height = 48, Margin = new Thickness(0, 0, 0, 18), MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left, Width = 560 };
            var bg = new Border { CornerRadius = new CornerRadius(24), Background = Hex("#1AFFFFFF"), BorderBrush = Hex("#2EFFFFFF"), BorderThickness = new Thickness(1) };
            bar.Children.Add(bg);
            bar.Children.Add(new Path
            {
                Data = Geometry.Parse("M10,3 A7,7 0 1 1 9.99,3 Z M15.2,15.2 L21,21"), Stroke = Hex("#CCFFFFFF"), StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Width = 18, Height = 18, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(18, 0, 0, 0),
            });
            var hint = new TextBlock { Text = L.T("Czego chcesz posłuchać?", "What do you want to listen to?"), FontSize = 15, Foreground = Hex("#73FFFFFF"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(50, 0, 0, 0), IsHitTestVisible = false };
            bar.Children.Add(hint);
            _box.Background = Brushes.Transparent;
            _box.BorderThickness = new Thickness(0);
            _box.Foreground = Brushes.White;
            _box.CaretBrush = Brushes.White;
            _box.FontSize = 15;
            _box.VerticalContentAlignment = VerticalAlignment.Center;
            _box.Margin = new Thickness(46, 0, 44, 0);
            bar.Children.Add(_box);
            var clear = new TextBlock { Text = "✕", FontSize = 14, Foreground = Hex("#B3FFFFFF"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0), Cursor = Cursors.Hand, Visibility = Visibility.Collapsed };
            clear.MouseLeftButtonDown += (s, e) => { e.Handled = true; _box.Text = ""; _box.Focus(); };
            bar.Children.Add(clear);
            _box.GotFocus += (s, e) => bg.BorderBrush = Hex("#80FFFFFF");
            _box.LostFocus += (s, e) => bg.BorderBrush = Hex("#2EFFFFFF");
            _box.TextChanged += (s, e) =>
            {
                hint.Visibility = _box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                clear.Visibility = _box.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                _debounce.Stop();
                _debounce.Start();
            };
            _box.KeyDown += (s, e) => { if (e.Key == Key.Enter) { Remember(_box.Text); _debounce.Stop(); Run(); } };
            _debounce.Tick += (s, e) => { _debounce.Stop(); Run(); };
            Children.Add(bar);

            _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = _body };
            Grid.SetRow(_scroll, 1);
            Children.Add(_scroll);
            ShowEmpty();
        }

        public void FocusBox()
        {
            Dispatcher.BeginInvoke(new Action(() => { _box.Focus(); _box.SelectAll(); }), System.Windows.Threading.DispatcherPriority.Input);
        }

        private void Run()
        {
            string q = _box.Text.Trim();
            if (q.Length == 0) ShowEmpty();
            else _ = Search(q);
        }

        // ================= bez tekstu =================
        private void ShowEmpty()
        {
            ++_id;
            _body.Children.Clear();
            _scroll.ScrollToTop();
            var recent = App.Config.RecentSearches ?? new List<string>();
            if (recent.Count > 0)
            {
                _body.Children.Add(Section(L.T("Ostatnie wyszukiwania", "Recent searches")));
                var wrap = new WrapPanel();
                foreach (var r in recent)
                {
                    var q = r;
                    var chip = new Border { CornerRadius = new CornerRadius(16), Background = Hex("#1AFFFFFF"), Padding = new Thickness(14, 7, 14, 8), Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand, Child = new TextBlock { Text = q, FontSize = 13, FontWeight = FontWeights.SemiBold } };
                    chip.MouseEnter += (s, e) => chip.Background = Hex("#2EFFFFFF");
                    chip.MouseLeave += (s, e) => chip.Background = Hex("#1AFFFFFF");
                    chip.MouseLeftButtonDown += (s, e) => e.Handled = true;
                    chip.MouseLeftButtonUp += (s, e) => { _box.Text = q; _box.CaretIndex = q.Length; };
                    wrap.Children.Add(chip);
                }
                _body.Children.Add(wrap);
            }

            _body.Children.Add(Section(L.T("Przeglądaj wszystko", "Browse all")));
            var cards = new List<(string title, Color color, Action click)>
            {
                (L.T("Polubione utwory", "Liked songs"), Color.FromRgb(80, 60, 230), () => _openView("liked")),
                (L.T("Najczęściej grane", "Most played"), Color.FromRgb(225, 51, 0), () => _openView("smart:top")),
                (L.T("Ostatnio dodane", "Recently added"), Color.FromRgb(20, 138, 8), () => _openView("smart:new")),
                (L.T("Popularne podcasty", "Popular podcasts"), Color.FromRgb(39, 133, 106), () => _openPodcasts()),
            };
            Color[] colors = { Color.FromRgb(232, 17, 91), Color.FromRgb(141, 103, 171), Color.FromRgb(30, 50, 100), Color.FromRgb(186, 93, 7), Color.FromRgb(80, 155, 245), Color.FromRgb(175, 40, 150), Color.FromRgb(13, 115, 236), Color.FromRgb(119, 119, 119) };
            int ci = 0;
            foreach (var c in RadioService.Categories.Where(c => c.key.StartsWith("tag-") || c.key == "pl-top"))
            {
                var key = c.key;
                cards.Add((L.T("Radio: ", "Radio: ") + L.T(c.pl, c.en), colors[ci++ % colors.Length], () => _openRadio(key)));
            }
            var g = new Grid();
            for (int i = 0; i < 4; i++) g.ColumnDefinitions.Add(new ColumnDefinition());
            for (int r = 0; r < (cards.Count + 3) / 4; r++) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int i = 0; i < cards.Count; i++)
            {
                var card = BrowseCard(cards[i].title, cards[i].color, cards[i].click);
                Grid.SetColumn(card, i % 4);
                Grid.SetRow(card, i / 4);
                g.Children.Add(card);
            }
            _body.Children.Add(g);
        }

        private static void Remember(string q)
        {
            q = (q ?? "").Trim();
            if (q.Length < 2) return;
            var list = App.Config.RecentSearches ??= new List<string>();
            list.RemoveAll(x => string.Equals(x, q, StringComparison.CurrentCultureIgnoreCase));
            list.Insert(0, q);
            if (list.Count > 10) list.RemoveRange(10, list.Count - 10);
            App.Config.Save();
        }

        // ================= wyniki =================
        private sealed class Online
        {
            public List<(string title, string artist, string preview, string cover, int sec)> Tracks = new List<(string, string, string, string, int)>();
            public List<(string name, string pic, int fans)> Artists = new List<(string, string, int)>();
            public List<RadioStation> Stations = new List<RadioStation>();
            public List<PodcastShow> Podcasts = new List<PodcastShow>();
            public bool Done;
        }

        private static string N(string s) => new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        private static bool Has(string text, string q) => (text ?? "").IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;

        private async Task Search(string q)
        {
            int id = ++_id;
            var lib = LibraryService.Tracks.ToList();
            // Twoje utwory: najpierw tytuł zaczynający się od wpisu, potem tytuł, potem wykonawca / album
            var tracks = lib.Where(t => Has(t.Title, q) || Has(t.Artist, q) || Has(t.Album, q))
                            .OrderByDescending(t => (t.Title ?? "").StartsWith(q, StringComparison.CurrentCultureIgnoreCase) ? 3 : Has(t.Title, q) ? 2 : Has(t.Artist, q) ? 1 : 0)
                            .ThenByDescending(t => PlayStats.Plays(t.Path)).Take(40).ToList();
            var artists = lib.Select(t => ListeningHistory.MainArtist(t.Artist)).Where(a => a.Length > 0 && Has(a, q))
                             .GroupBy(a => a, StringComparer.CurrentCultureIgnoreCase).OrderByDescending(g => g.Count()).Select(g => g.Key).Take(10).ToList();
            var albums = lib.Where(t => !string.IsNullOrWhiteSpace(t.Album) && (Has(t.Album, q) || Has(t.Artist, q)))
                            .GroupBy(t => t.Album.Trim() + "|" + N(ListeningHistory.MainArtist(t.Artist)), StringComparer.CurrentCultureIgnoreCase)
                            .Select(g => g.OrderBy(t => t.Path).ToList()).Take(10).ToList();
            var playlists = PlaylistStore.Playlists.Where(p => Has(p.Name, q)).Take(5).ToList();

            var online = new Online();
            Render(q, tracks, artists, albums, playlists, online);

            await Task.Delay(120);
            if (id != _id) return;
            var tasks = new List<Task>
            {
                Task.Run(async () =>
                {
                    using var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/search?limit=12&q=" + Uri.EscapeDataString(q)));
                    foreach (var t in doc.RootElement.GetProperty("data").EnumerateArray())
                        online.Tracks.Add((t.GetProperty("title").GetString(), t.GetProperty("artist").GetProperty("name").GetString(),
                                           t.TryGetProperty("preview", out var p) ? p.GetString() : null,
                                           t.TryGetProperty("album", out var al) && al.TryGetProperty("cover_medium", out var cv) ? cv.GetString() : null,
                                           t.TryGetProperty("duration", out var du) ? du.GetInt32() : 0));
                }),
                Task.Run(async () =>
                {
                    using var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/search/artist?limit=8&q=" + Uri.EscapeDataString(q)));
                    foreach (var a in doc.RootElement.GetProperty("data").EnumerateArray())
                        online.Artists.Add((a.GetProperty("name").GetString(), a.TryGetProperty("picture_medium", out var p) ? p.GetString() : null,
                                            a.TryGetProperty("nb_fan", out var f) ? f.GetInt32() : 0));
                }),
                Task.Run(async () => online.Stations = (await RadioService.Search(q)).Take(5).ToList()),
                Task.Run(async () => online.Podcasts = (await PodcastService.SearchAsync(q)).Take(5).ToList()),
            };
            foreach (var t in tasks) { try { await t; } catch (Exception ex) { Log.Info("szukaj: " + ex.Message); } }
            if (id != _id) return;
            online.Done = true;
            double offset = _scroll.VerticalOffset;
            Render(q, tracks, artists, albums, playlists, online);
            _scroll.ScrollToVerticalOffset(offset);
        }

        private void Render(string q, List<LibraryTrack> tracks, List<string> artists, List<List<LibraryTrack>> albums, List<Playlist> playlists, Online online)
        {
            _body.Children.Clear();

            // wykonawcy: z biblioteki i z katalogu, bez powtórek
            var allArtists = new List<(string name, string pic, string sub)>();
            foreach (var a in artists) allArtists.Add((a, online.Artists.FirstOrDefault(x => N(x.name) == N(a)).pic, L.T("W Twojej bibliotece", "In your library")));
            foreach (var a in online.Artists)
                if (!allArtists.Any(x => N(x.name) == N(a.name)))
                    allArtists.Add((a.name, a.pic, a.fans > 0 ? a.fans.ToString("N0") + L.T(" fanów", " fans") : L.T("Wykonawca", "Artist")));

            // utwory: Twoje najpierw, potem z katalogu (bez tych, które już masz)
            var songs = new List<(string title, string artist, ImageSource img, string time, Action play, bool local)>();
            for (int i = 0; i < tracks.Count && songs.Count < 4; i++)
            {
                var t = tracks[i];
                int idx = i;
                songs.Add((t.Title, t.Artist, Local(t.CoverPath, 80), t.Time, () => { Remember(q); LocalPlayer.PlayTracks(tracks, idx, false); }, true));
            }
            foreach (var t in online.Tracks)
            {
                if (songs.Count >= 4) break;
                if (tracks.Any(x => N(x.Title) == N(t.title) && N(ListeningHistory.MainArtist(x.Artist)) == N(t.artist))) continue;
                var tt = t;
                songs.Add((t.title, t.artist + (SpotifyService.CanPlay ? "" : L.T("  ·  fragment", "  ·  preview")), Remote(t.cover),
                           t.sec > 0 ? (t.sec / 60) + ":" + (t.sec % 60).ToString("00") : "", () => { Remember(q); _ = PlayOutside(tt.title, tt.artist, tt.preview, tt.cover); }, false));
            }

            // ---- najlepszy wynik + utwory ----
            FrameworkElement top = null;
            var exactArtist = allArtists.FirstOrDefault(a => N(a.name) == N(q));
            if (exactArtist.name != null) top = TopCard(exactArtist.name, L.T("Wykonawca", "Artist"), exactArtist.pic, null, true, () => { Remember(q); ArtistWindow.ShowArtist(exactArtist.name); });
            else if (songs.Count > 0) { var s0 = songs[0]; top = TopCard(s0.title, L.T("Utwór · ", "Song · ") + ListeningHistory.MainArtist(s0.artist), null, s0.img, false, s0.play); }
            else if (allArtists.Count > 0) { var a0 = allArtists[0]; top = TopCard(a0.name, L.T("Wykonawca", "Artist"), a0.pic, null, true, () => { Remember(q); ArtistWindow.ShowArtist(a0.name); }); }

            if (top != null || songs.Count > 0)
            {
                var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.42, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.58, GridUnitType.Star) });
                var left = new StackPanel { Margin = new Thickness(0, 0, 20, 0) };
                left.Children.Add(Section(L.T("Najlepszy wynik", "Top result")));
                if (top != null) left.Children.Add(top);
                row.Children.Add(left);
                var right = new StackPanel();
                right.Children.Add(Section(L.T("Utwory", "Songs")));
                foreach (var s in songs) right.Children.Add(SongRow(s.title, s.artist, s.img, s.time, s.play, s.local));
                if (songs.Count == 0) right.Children.Add(new TextBlock { Text = online.Done ? L.T("Brak utworów", "No songs") : L.T("Szukam…", "Searching…"), Foreground = Sub, FontSize = 13 });
                Grid.SetColumn(right, 1);
                row.Children.Add(right);
                _body.Children.Add(row);
            }

            if (allArtists.Count > 0)
            {
                _body.Children.Add(Section(L.T("Wykonawcy", "Artists")));
                _body.Children.Add(Rows(allArtists.Take(5).Select(a => (FrameworkElement)Tile(a.name, a.sub, Remote(a.pic), true, () => { Remember(q); ArtistWindow.ShowArtist(a.name); })).ToList()));
            }
            if (albums.Count > 0)
            {
                _body.Children.Add(Section(L.T("Albumy", "Albums")));
                _body.Children.Add(Rows(albums.Take(5).Select(al => (FrameworkElement)Tile(al[0].Album, ListeningHistory.MainArtist(al[0].Artist),
                    Local(al.Select(t => t.CoverPath).FirstOrDefault(c => !string.IsNullOrEmpty(c) && System.IO.File.Exists(c)), 300), false,
                    () => { Remember(q); LocalPlayer.PlayTracks(al, 0, false); }, play: true)).ToList()));
            }
            if (playlists.Count > 0)
            {
                _body.Children.Add(Section(L.T("Playlisty", "Playlists")));
                _body.Children.Add(Rows(playlists.Select(p => (FrameworkElement)Tile(p.Name, p.Paths.Count + L.T(" utworów", " songs"),
                    !string.IsNullOrEmpty(p.Cover) && System.IO.File.Exists(p.Cover) ? Local(p.Cover, 300) : null, false, () => { Remember(q); _openView("pl:" + p.Id); })).ToList()));
            }
            if (online.Stations.Count > 0)
            {
                _body.Children.Add(Section(L.T("Stacje radiowe", "Radio stations")));
                _body.Children.Add(Rows(online.Stations.Select(st => (FrameworkElement)StationTile(st, q)).ToList()));
            }
            if (online.Podcasts.Count > 0)
            {
                _body.Children.Add(Section(L.T("Podcasty", "Podcasts")));
                _body.Children.Add(Rows(online.Podcasts.Select(p => (FrameworkElement)Tile(p.Title, p.Author, Remote(p.Art), false, () => { Remember(q); _openPodcast(p); })).ToList()));
            }
            if (online.Done && _body.Children.Count == 0)
                _body.Children.Add(new TextBlock
                {
                    Text = L.T("Nic nie znaleziono dla „", "Nothing found for “") + q + L.T("”. Sprawdź pisownię albo spróbuj innych słów.", "”. Check the spelling or try other words."),
                    FontSize = 14, Foreground = Sub, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0),
                });
        }

        /// <summary>Utwór spoza biblioteki: Spotify Premium (cały), inaczej 30 s fragment z Deezera.</summary>
        private static async Task PlayOutside(string title, string artist, string preview, string cover)
        {
            if (SpotifyService.CanPlay)
            {
                var found = await SpotifyService.SearchAsync("track:\"" + title + "\" artist:\"" + artist + "\"", 1);
                if (found != null && found.Count > 0 && await SpotifyService.PlayAsync(found[0].Uri) == null) return;
            }
            if (!string.IsNullOrEmpty(preview)) LocalPlayer.PlayPreview(title, artist, preview, cover);
        }

        // ================= wygląd =================
        private static FrameworkElement Section(string text) =>
            new TextBlock { Text = text, FontSize = 20, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 14, 0, 12) };

        private static FrameworkElement Rows(List<FrameworkElement> items)
        {
            var g = new Grid();
            for (int c = 0; c < 5; c++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(TileW + 16) });
            for (int r = 0; r < (items.Count + 4) / 5; r++) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int i = 0; i < items.Count; i++)
            {
                Grid.SetColumn(items[i], i % 5);
                Grid.SetRow(items[i], i / 5);
                g.Children.Add(items[i]);
            }
            return g;
        }

        private static Border PlayButton(double size) => new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = Brushes.White, Opacity = 0, IsHitTestVisible = false,
            Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 2, Opacity = 0.4, Direction = 270 },
            Child = new Path { Data = Geometry.Parse("M0,0 L9,5.5 L0,11 Z"), Fill = Brushes.Black, Width = size * 0.34, Height = size * 0.38, Stretch = Stretch.Uniform, Margin = new Thickness(size * 0.07, 0, 0, 0) },
        };

        private FrameworkElement TopCard(string title, string kind, string picUrl, ImageSource img, bool round, Action click)
        {
            var sp = new StackPanel { Margin = new Thickness(20) };
            var image = img ?? Remote(picUrl);
            FrameworkElement pic = round
                ? new Ellipse { Width = 92, Height = 92, Fill = image != null ? new ImageBrush(image) { Stretch = Stretch.UniformToFill } : (Brush)Hex("#22FFFFFF"), HorizontalAlignment = HorizontalAlignment.Left, Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.45, Direction = 270 } }
                : new Border { Width = 92, Height = 92, CornerRadius = new CornerRadius(8), Background = image != null ? new ImageBrush(image) { Stretch = Stretch.UniformToFill } : (Brush)Hex("#22FFFFFF"), HorizontalAlignment = HorizontalAlignment.Left, Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.45, Direction = 270 } };
            sp.Children.Add(pic);
            sp.Children.Add(new TextBlock { Text = title, FontSize = 28, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 16, 0, 4) });
            var tag = new Border { CornerRadius = new CornerRadius(12), Background = Hex("#40000000"), Padding = new Thickness(10, 3, 10, 4), HorizontalAlignment = HorizontalAlignment.Left, Child = new TextBlock { Text = kind, FontSize = 12.5, FontWeight = FontWeights.SemiBold } };
            sp.Children.Add(tag);
            var g = new Grid { Height = 232 };
            g.Children.Add(sp);
            var play = PlayButton(48);
            play.HorizontalAlignment = HorizontalAlignment.Right;
            play.VerticalAlignment = VerticalAlignment.Bottom;
            play.Margin = new Thickness(0, 0, 18, 18);
            play.Background = _accent;
            ((Path)play.Child).Fill = Brushes.Black;
            g.Children.Add(play);
            var card = new Border { Child = g, CornerRadius = new CornerRadius(12), Background = Hex("#12FFFFFF"), Cursor = Cursors.Hand };
            card.MouseEnter += (s, e) => { card.Background = Hex("#1FFFFFFF"); play.Opacity = 1; };
            card.MouseLeave += (s, e) => { card.Background = Hex("#12FFFFFF"); play.Opacity = 0; };
            card.MouseLeftButtonDown += (s, e) => e.Handled = true;
            card.MouseLeftButtonUp += (s, e) => click();
            return card;
        }

        private FrameworkElement SongRow(string title, string artist, ImageSource img, string time, Action play, bool local)
        {
            var g = new Grid { Height = 52 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var art = new Grid { Width = 40, Height = 40, Clip = new RectangleGeometry(new Rect(0, 0, 40, 40), 5, 5), HorizontalAlignment = HorizontalAlignment.Left };
            art.Children.Add(new Border { Background = img != null ? new ImageBrush(img) { Stretch = Stretch.UniformToFill } : (Brush)Hex("#22FFFFFF") });
            var dim = new Border { Background = Hex("#80000000"), Opacity = 0, Child = new Path { Data = Geometry.Parse("M0,0 L9,5.5 L0,11 Z"), Fill = Brushes.White, Width = 11, Height = 13, Stretch = Stretch.Uniform } };
            art.Children.Add(dim);
            g.Children.Add(art);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            txt.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            var subRow = new StackPanel { Orientation = Orientation.Horizontal };
            if (local)
                subRow.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = Hex("#33FFFFFF"), Padding = new Thickness(4, 0, 4, 1), Margin = new Thickness(0, 1, 6, 0), VerticalAlignment = VerticalAlignment.Center,
                                                 Child = new TextBlock { Text = L.T("MOJE", "MINE"), FontSize = 9, FontWeight = FontWeights.Bold }, ToolTip = L.T("W Mojej muzyce", "In My music") });
            subRow.Children.Add(new TextBlock { Text = artist, FontSize = 12.5, Foreground = Sub, TextTrimming = TextTrimming.CharacterEllipsis });
            txt.Children.Add(subRow);
            Grid.SetColumn(txt, 1);
            g.Children.Add(txt);
            var t = new TextBlock { Text = time, FontSize = 12.5, Foreground = Sub, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 8, 0) };
            Grid.SetColumn(t, 2);
            g.Children.Add(t);
            var row = new Border { Child = g, CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 0, 6, 0), Background = Brushes.Transparent, Cursor = Cursors.Hand };
            row.MouseEnter += (s, e) => { row.Background = Hex("#14FFFFFF"); dim.Opacity = 1; };
            row.MouseLeave += (s, e) => { row.Background = Brushes.Transparent; dim.Opacity = 0; };
            row.MouseLeftButtonDown += (s, e) => e.Handled = true;
            row.MouseLeftButtonUp += (s, e) => play();
            return row;
        }

        private FrameworkElement Tile(string title, string sub, ImageSource img, bool round, Action click, bool play = false)
        {
            var sp = new StackPanel { Width = TileW, Margin = new Thickness(0, 0, 16, 16), Cursor = Cursors.Hand, Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left };
            var pic = new Grid { Width = TileW, Height = round ? TileW - 10 : TileW };
            if (round) pic.Children.Add(new Ellipse { Width = TileW - 10, Height = TileW - 10, HorizontalAlignment = HorizontalAlignment.Left, Fill = img != null ? new ImageBrush(img) { Stretch = Stretch.UniformToFill } : (Brush)Hex("#22FFFFFF") });
            else if (img != null) pic.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill } });
            else pic.Children.Add(LibIcons.Tile("playlist", TileW, _accent));
            Border btn = null;
            if (play)
            {
                btn = PlayButton(40);
                btn.HorizontalAlignment = HorizontalAlignment.Right;
                btn.VerticalAlignment = VerticalAlignment.Bottom;
                btn.Margin = new Thickness(0, 0, 8, 8);
                pic.Children.Add(btn);
            }
            sp.Children.Add(pic);
            sp.Children.Add(new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 8, 0, 0), MaxWidth = TileW - (round ? 10 : 0), HorizontalAlignment = round ? HorizontalAlignment.Center : HorizontalAlignment.Left });
            if (!string.IsNullOrEmpty(sub))
                sp.Children.Add(new TextBlock { Text = sub, FontSize = 12, Foreground = Sub, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0), MaxWidth = TileW - (round ? 10 : 0), HorizontalAlignment = round ? HorizontalAlignment.Center : HorizontalAlignment.Left });
            sp.MouseEnter += (s, e) => { if (btn != null) btn.Opacity = 1; else sp.Opacity = 0.85; };
            sp.MouseLeave += (s, e) => { if (btn != null) btn.Opacity = 0; else sp.Opacity = 1; };
            sp.MouseLeftButtonDown += (s, e) => e.Handled = true;
            sp.MouseLeftButtonUp += (s, e) => click();
            return sp;
        }

        private FrameworkElement StationTile(RadioStation st, string q)
        {
            var host = new Border { Width = TileW, Height = TileW, CornerRadius = new CornerRadius(10), Background = Hex("#22FFFFFF"),
                                    Child = new TextBlock { Text = st.Name.Length > 0 ? st.Name.Substring(0, 1).ToUpperInvariant() : "?", FontSize = 44, FontWeight = FontWeights.Bold, Foreground = Hex("#80FFFFFF"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var sp = (StackPanel)Tile(st.Name, st.Info, null, false, () => { Remember(q); LocalPlayer.PlayStation(st); }, play: true);
            var pic = (Grid)sp.Children[0];
            pic.Children.RemoveAt(0);
            pic.Children.Insert(0, host);
            _ = LoadLogo(host, st);
            return sp;
        }

        private static async Task LoadLogo(Border host, RadioStation st)
        {
            try
            {
                string path = await RadioArt.LogoFile(st);
                if (path == null) return;
                var img = Local(path, 300);
                if (img != null) { host.Child = null; host.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill }; }
            }
            catch { }
        }

        private static FrameworkElement BrowseCard(string title, Color color, Action click)
        {
            var g = new Grid { Height = 96 };
            g.Children.Add(new Border { Background = new LinearGradientBrush(color, Color.FromRgb((byte)(color.R * 0.6), (byte)(color.G * 0.6), (byte)(color.B * 0.6)), 35) });
            g.Children.Add(new Path
            {
                Data = Geometry.Parse("M12,3 V13.55 C11.41,13.21 10.73,13 10,13 C7.79,13 6,14.79 6,17 C6,19.21 7.79,21 10,21 C12.21,21 14,19.21 14,17 V7 H18 V3 Z"),
                Fill = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), Width = 56, Height = 56, Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -6, -8),
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(22),
            });
            g.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(14, 12, 36, 0), VerticalAlignment = VerticalAlignment.Top });
            var card = new Border { Child = g, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 12, 12), Cursor = Cursors.Hand };
            card.Loaded += (s, e) => g.Clip = new RectangleGeometry(new Rect(0, 0, g.ActualWidth, g.ActualHeight), 10, 10);
            card.MouseEnter += (s, e) => card.Opacity = 0.88;
            card.MouseLeave += (s, e) => card.Opacity = 1;
            card.MouseLeftButtonDown += (s, e) => e.Handled = true;
            card.MouseLeftButtonUp += (s, e) => click();
            return card;
        }

        // ================= obrazki =================
        private static ImageSource Local(string path, int w)
        {
            if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return null;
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

        private static ImageSource Remote(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            try
            {
                var b = new BitmapImage();
                b.BeginInit();
                b.UriSource = new Uri(url);
                b.DecodePixelWidth = 300;
                b.EndInit();
                return b;
            }
            catch { return null; }
        }

        private static SolidColorBrush Hex(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
    }
}
