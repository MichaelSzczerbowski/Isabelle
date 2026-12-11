using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace IslandPlayer
{
    /// <summary>
    /// Strona główna „Mojej muzyki”, jak w Spotify: szybkie kafelki z ostatnio słuchanym, „Stworzone dla Ciebie”
    /// (playlista na tę porę dnia, ulubione z miesiąca, zapomniane perełki, miksy wykonawców), Twoi wykonawcy,
    /// nowości i nowi wykonawcy do odkrycia. Wszystko z Twojej historii słuchania - odświeża się przy każdym otwarciu.
    /// </summary>
    public sealed class HomeView : Grid
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        private static readonly Dictionary<string, string> Photos = new Dictionary<string, string>(StringComparer.CurrentCultureIgnoreCase);
        private static readonly Dictionary<string, (DateTime at, List<string> names)> Discover = new Dictionary<string, (DateTime, List<string>)>();
        private static readonly Brush Sub = Hex("#8CFFFFFF");
        private static readonly Brush Glass = Hex("#0DFFFFFF");
        private static readonly Brush GlassHover = Hex("#1AFFFFFF");
        private const double TileW = 150;

        private readonly StackPanel _body = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        private readonly ScrollViewer _scroll;
        private readonly SolidColorBrush _accent;
        private int _buildId;

        public HomeView(SolidColorBrush accent)
        {
            _accent = accent;
            _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = _body };
            Children.Add(_scroll);
        }

        public void Refresh()
        {
            int id = ++_buildId;
            _body.Children.Clear();
            try { Build(id); }
            catch (Exception ex)
            {
                Log.Error(ex);
                _body.Children.Add(new TextBlock { Text = L.T("Nie udało się wczytać strony głównej.", "Couldn't load the home page."), Foreground = Sub, FontSize = 13 });
            }
        }

        // ================= dane =================
        private static string N(string s) => new string((s ?? "").ToLowerInvariant().Split('(', '[')[0].Where(char.IsLetterOrDigit).ToArray());
        private static string Key(string title, string artist) => N(title) + "|" + N(ListeningHistory.MainArtist(artist));

        private static bool Music(Listen x) => x.S != "Radio" && x.S != "Podcast" && x.T.Length > 0;

        private static List<LibraryTrack> Shuffle(IEnumerable<LibraryTrack> list, int seed)
        {
            var rng = new Random(seed);
            return list.OrderBy(_ => rng.Next()).ToList();
        }

        private sealed class Mix
        {
            public string Title, Subtitle, Badge;
            public List<LibraryTrack> Tracks;
            public Color Tint;
        }

        private void Build(int id)
        {
            var lib = LibraryService.Tracks.ToList();
            var byKey = new Dictionary<string, LibraryTrack>();
            foreach (var t in lib)
            {
                string k = Key(t.Title, t.Artist);
                if (k.Length > 1 && !byKey.ContainsKey(k)) byKey[k] = t;
            }
            var all = ListeningHistory.Since(DateTime.MinValue).Where(Music).OrderBy(x => x.D).ToList();
            LibraryTrack LocalOf(Listen x) => byKey.TryGetValue(Key(x.T, x.A), out var t) ? t : null;
            int day = DateTime.Now.DayOfYear + DateTime.Now.Year * 1000;    // miksy tasują się raz dziennie

            // ---- powitanie ----
            int h = DateTime.Now.Hour;
            string hello = h < 5 ? L.T("Dobrej nocy", "Good night") : h < 12 ? L.T("Dzień dobry", "Good morning") : h < 18 ? L.T("Dzień dobry", "Good afternoon") : L.T("Dobry wieczór", "Good evening");
            _body.Children.Add(new TextBlock { Text = hello, FontSize = 26, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 2, 0, 14) });

            // ---- szybkie kafelki: polubione + ostatnio słuchane albumy / utwory ----
            var quick = new List<(string title, ImageSource img, Brush fill, Action play)>();
            var liked = lib.Where(t => t.Liked).ToList();
            if (liked.Count > 0)
                quick.Add((L.T("Polubione utwory", "Liked songs"), null,
                           new LinearGradientBrush(Color.FromRgb(80, 60, 230), Color.FromRgb(160, 210, 230), 45),
                           () => LocalPlayer.PlayTracks(liked, 0, true)));
            var seenQuick = new HashSet<string>();
            for (int i = all.Count - 1; i >= 0 && quick.Count < 6; i--)
            {
                var t = LocalOf(all[i]);
                if (t == null) continue;
                string album = (t.Album ?? "").Trim();
                string key = album.Length > 0 ? "a|" + album.ToLowerInvariant() + "|" + N(ListeningHistory.MainArtist(t.Artist)) : "t|" + t.Path;
                if (!seenQuick.Add(key)) continue;
                if (album.Length > 0)
                {
                    var tracks = lib.Where(x => string.Equals((x.Album ?? "").Trim(), album, StringComparison.CurrentCultureIgnoreCase)
                                                && N(ListeningHistory.MainArtist(x.Artist)) == N(ListeningHistory.MainArtist(t.Artist)))
                                    .OrderBy(x => x.Path).ToList();
                    int start = Math.Max(0, tracks.IndexOf(t));
                    quick.Add((album, Cover(tracks.Prepend(t)), null, () => LocalPlayer.PlayTracks(tracks, start, false)));
                }
                else
                {
                    var tt = t;
                    quick.Add((t.Title, Cover(new[] { t }), null, () => LocalPlayer.PlayTracks(new List<LibraryTrack> { tt }, 0, false)));
                }
            }
            if (quick.Count > 0)
            {
                var g = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                for (int c = 0; c < 3; c++) g.ColumnDefinitions.Add(new ColumnDefinition());
                for (int r = 0; r < (quick.Count + 2) / 3; r++) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (int i = 0; i < quick.Count; i++)
                {
                    var q = QuickCard(quick[i].title, quick[i].img, quick[i].fill, quick[i].play);
                    Grid.SetColumn(q, i % 3);
                    Grid.SetRow(q, i / 3);
                    g.Children.Add(q);
                }
                _body.Children.Add(g);
            }

            // ---- stworzone dla Ciebie ----
            var mixes = new List<Mix>();
            if (lib.Count > 0)
            {
                // na tę porę dnia: co zwykle grasz o tej godzinie
                int Bucket(int hour) => hour >= 5 && hour < 11 ? 0 : hour >= 11 && hour < 17 ? 1 : hour >= 17 && hour < 22 ? 2 : 3;
                int now = Bucket(h);
                var daylist = all.Where(x => Bucket(new DateTime(x.D, DateTimeKind.Utc).ToLocalTime().Hour) == now)
                                 .Select(LocalOf).Where(t => t != null)
                                 .GroupBy(t => t.Path).OrderByDescending(g => g.Count()).Select(g => g.First()).Take(50).ToList();
                if (daylist.Count >= 8)
                {
                    string[] pl = { "poranek", "popołudnie", "wieczór", "noc" }, en = { "morning", "afternoon", "evening", "night" };
                    string[] moodPl = { "spokojny", "w biegu", "na luzie", "nocne granie" }, moodEn = { "easy", "on the go", "laid-back", "late night" };
                    mixes.Add(new Mix
                    {
                        Title = L.T("Na " + pl[now], "Your " + en[now]),
                        Subtitle = L.T("Co zwykle grasz o tej porze – " + moodPl[now], "What you usually play now – " + moodEn[now]),
                        Badge = L.T("NA TERAZ", "RIGHT NOW"),
                        Tracks = Shuffle(daylist, day + now),
                        Tint = Color.FromRgb(255, 150, 70),
                    });
                }
                // ulubione z ostatnich 30 dni
                long month = DateTime.UtcNow.AddDays(-30).Ticks;
                var monthTop = all.Where(x => x.D >= month).Select(LocalOf).Where(t => t != null)
                                  .GroupBy(t => t.Path).OrderByDescending(g => g.Count()).Select(g => g.First()).Take(40).ToList();
                if (monthTop.Count >= 6)
                    mixes.Add(new Mix
                    {
                        Title = L.T("Ulubione z miesiąca", "Top of the month"),
                        Subtitle = L.T("Tego słuchasz najczęściej", "Your most played lately"),
                        Badge = L.T("TOP", "TOP"),
                        Tracks = monthTop,
                        Tint = _accent.Color,
                    });
                // zapomniane perełki: kiedyś często, od dawna wcale
                long gap = DateTime.UtcNow.AddDays(-45).Ticks;
                var recentPaths = new HashSet<string>(all.Where(x => x.D >= gap).Select(LocalOf).Where(t => t != null).Select(t => t.Path));
                var gems = all.Where(x => x.D < gap).Select(LocalOf).Where(t => t != null && !recentPaths.Contains(t.Path))
                              .GroupBy(t => t.Path).Where(g => g.Count() >= 3).OrderByDescending(g => g.Count()).Select(g => g.First()).Take(40).ToList();
                if (gems.Count >= 5)
                    mixes.Add(new Mix
                    {
                        Title = L.T("Zapomniane perełki", "Forgotten gems"),
                        Subtitle = L.T("Kiedyś na okrągło, ostatnio wcale", "Once on repeat, lately never"),
                        Badge = L.T("WRACAJĄ", "THROWBACK"),
                        Tracks = Shuffle(gems, day),
                        Tint = Color.FromRgb(90, 200, 170),
                    });
                // miksy wykonawców: wykonawca + ci, których słuchasz razem z nim
                var together = new Dictionary<string, Dictionary<string, int>>(StringComparer.CurrentCultureIgnoreCase);
                for (int i = 0; i < all.Count; i++)
                {
                    string a = ListeningHistory.MainArtist(all[i].A);
                    if (a.Length == 0) continue;
                    for (int j = i + 1; j < Math.Min(all.Count, i + 4); j++)
                    {
                        if (all[j].D - all[i].D > TimeSpan.FromMinutes(30).Ticks) break;
                        string b = ListeningHistory.MainArtist(all[j].A);
                        if (b.Length == 0 || string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase)) continue;
                        Add(a, b); Add(b, a);
                    }
                }
                void Add(string a, string b)
                {
                    if (!together.TryGetValue(a, out var d)) together[a] = d = new Dictionary<string, int>(StringComparer.CurrentCultureIgnoreCase);
                    d[b] = d.TryGetValue(b, out var n) ? n + 1 : 1;
                }
                List<LibraryTrack> ByArtist(string a) => lib.Where(t => string.Equals(ListeningHistory.MainArtist(t.Artist), a, StringComparison.CurrentCultureIgnoreCase)).ToList();
                Color[] tints = { Color.FromRgb(255, 92, 160), Color.FromRgb(90, 140, 255), Color.FromRgb(250, 200, 60), Color.FromRgb(160, 100, 255), Color.FromRgb(70, 210, 120), Color.FromRgb(255, 110, 80) };
                int mi = 0;
                foreach (var (artist, _) in ListeningHistory.TopArtists(DateTime.UtcNow.AddDays(-120), 12))
                {
                    if (mixes.Count >= 10) break;
                    var own = ByArtist(artist);
                    if (own.Count < 3) continue;
                    var tracks = Shuffle(own, day).Take(18).ToList();
                    var others = new List<string>();
                    if (together.TryGetValue(artist, out var co))
                        foreach (var b in co.OrderByDescending(x => x.Value).Select(x => x.Key))
                        {
                            var bt = ByArtist(b);
                            if (bt.Count == 0) continue;
                            others.Add(b);
                            tracks.AddRange(Shuffle(bt, day).Take(8));
                            if (others.Count >= 5) break;
                        }
                    mixes.Add(new Mix
                    {
                        Title = L.T("Mix: ", "Mix: ") + artist,
                        Subtitle = others.Count > 0 ? artist + ", " + string.Join(", ", others.Take(2)) + L.T(" i inni", " and more") : L.T("Same jego utwory", "Just their songs"),
                        Badge = "MIX",
                        Tracks = Shuffle(tracks, day + mi),
                        Tint = tints[mi++ % tints.Length],
                    });
                }
            }
            if (mixes.Count > 0)
            {
                _body.Children.Add(Section(L.T("Stworzone dla Ciebie", "Made for you")));
                _body.Children.Add(Rows(mixes.Select(m => (FrameworkElement)MixTile(m)).ToList()));
            }

            // ---- Twoi wykonawcy ----
            var topArtists = ListeningHistory.TopArtists(DateTime.UtcNow.AddDays(-30), 5);
            if (topArtists.Count < 5) topArtists = ListeningHistory.TopArtists(DateTime.UtcNow.AddDays(-365), 5);
            if (topArtists.Count > 0)
            {
                _body.Children.Add(Section(L.T("Twoi wykonawcy", "Your artists")));
                _body.Children.Add(Rows(topArtists.Select(a => (FrameworkElement)ArtistTile(a.artist, a.count + L.T(" odsłuchań", " plays"), id)).ToList()));
            }

            // ---- nowości ----
            var releases = NewReleases.Recent.Take(5).ToList();
            if (releases.Count > 0)
            {
                _body.Children.Add(Section(L.T("Nowości od Twoich wykonawców", "New from your artists")));
                _body.Children.Add(Rows(releases.Select(r => (FrameworkElement)Tile(r.Album,
                    (r.Single ? L.T("Singiel", "Single") : "Album") + " · " + r.Artist, Remote(r.Art), null, false, () => NewReleases.Open(r), null)).ToList()));
            }

            // ---- do odkrycia (w tle, z katalogu muzyki) ----
            if (topArtists.Count > 0)
            {
                var holder = new StackPanel();
                _body.Children.Add(holder);
                var known = new HashSet<string>(all.Select(x => ListeningHistory.MainArtist(x.A)), StringComparer.CurrentCultureIgnoreCase);
                _ = FillDiscover(holder, topArtists.Select(a => a.artist).Take(3).ToList(), known, id);
            }

            if (_body.Children.Count <= 1)
                _body.Children.Add(new TextBlock
                {
                    Text = L.T("Posłuchaj trochę muzyki – strona główna ułoży się z tego, czego słuchasz.",
                               "Listen to some music – the home page builds itself from what you play."),
                    Foreground = Sub, FontSize = 13.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0),
                });
        }

        private async Task FillDiscover(StackPanel holder, List<string> seeds, HashSet<string> known, int id)
        {
            var names = new List<string>();
            foreach (var seed in seeds)
            {
                try
                {
                    if (!Discover.TryGetValue(seed, out var cached) || (DateTime.UtcNow - cached.at).TotalHours > 24)
                    {
                        var list = new List<string>();
                        using (var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/search/artist?limit=1&q=" + Uri.EscapeDataString(seed))))
                        {
                            var data = doc.RootElement.GetProperty("data");
                            if (data.GetArrayLength() > 0)
                            {
                                long aid = data[0].GetProperty("id").GetInt64();
                                using var rel = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/artist/" + aid + "/related?limit=12"));
                                foreach (var a in rel.RootElement.GetProperty("data").EnumerateArray())
                                {
                                    string n = a.GetProperty("name").GetString();
                                    list.Add(n);
                                    if (a.TryGetProperty("picture_medium", out var p)) lock (Photos) Photos[n] = p.GetString();
                                }
                            }
                        }
                        Discover[seed] = cached = (DateTime.UtcNow, list);
                    }
                    foreach (var n in cached.names)
                        if (!known.Contains(n) && !names.Contains(n, StringComparer.CurrentCultureIgnoreCase)) { names.Add(n); break; }
                    foreach (var n in cached.names)
                        if (names.Count < 5 && !known.Contains(n) && !names.Contains(n, StringComparer.CurrentCultureIgnoreCase)) names.Add(n);
                }
                catch (Exception ex) { Log.Info("odkryj: " + ex.Message); }
            }
            if (id != _buildId || names.Count == 0) return;
            holder.Children.Add(Section(L.T("Do odkrycia", "Discover")));
            holder.Children.Add(Rows(names.Take(5).Select(n => (FrameworkElement)ArtistTile(n, L.T("Podobny do Twoich", "Like your artists"), id)).ToList()));
        }

        // ================= wygląd =================
        private static FrameworkElement Section(string text) =>
            new TextBlock { Text = text, FontSize = 20, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 18, 0, 12) };

        /// <summary>Kafelki w rzędach po 5.</summary>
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

        private FrameworkElement QuickCard(string title, ImageSource img, Brush fill, Action play)
        {
            var g = new Grid { Height = 56 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var art = new Border { CornerRadius = new CornerRadius(8, 0, 0, 8), Background = img != null ? new ImageBrush(img) { Stretch = Stretch.UniformToFill } : fill ?? Hex("#22FFFFFF") };
            if (img == null && fill != null)
                art.Child = new System.Windows.Shapes.Path { Data = Geometry.Parse("M12,21.35L10.55,20.03C5.4,15.36 2,12.27 2,8.5C2,5.41 4.42,3 7.5,3C9.24,3 10.91,3.81 12,5.08C13.09,3.81 14.76,3 16.5,3C19.58,3 22,5.41 22,8.5C22,12.27 18.6,15.36 13.45,20.03L12,21.35Z"),
                                       Fill = Brushes.White, Width = 20, Height = 20, Stretch = Stretch.Uniform };
            g.Children.Add(art);
            var txt = new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(12, 0, 44, 0) };
            Grid.SetColumn(txt, 1);
            g.Children.Add(txt);
            var btn = PlayButton(32);
            btn.HorizontalAlignment = HorizontalAlignment.Right;
            btn.Margin = new Thickness(0, 0, 10, 0);
            Grid.SetColumn(btn, 1);
            g.Children.Add(btn);
            var card = new Border { Child = g, CornerRadius = new CornerRadius(8), Background = Glass, Margin = new Thickness(0, 0, 10, 10), Cursor = Cursors.Hand };
            card.MouseEnter += (s, e) => { card.Background = GlassHover; btn.Opacity = 1; };
            card.MouseLeave += (s, e) => { card.Background = Glass; btn.Opacity = 0; };
            card.MouseLeftButtonDown += (s, e) => e.Handled = true;
            card.MouseLeftButtonUp += (s, e) => play();
            A11y.Make(card, title, play);
            return card;
        }

        private static Border PlayButton(double size)
        {
            return new Border
            {
                Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = Brushes.White, Opacity = 0, VerticalAlignment = VerticalAlignment.Center,
                Child = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L9,5.5 L0,11 Z"), Fill = Brushes.Black, Width = size * 0.34, Height = size * 0.38, Stretch = Stretch.Uniform, Margin = new Thickness(size * 0.07, 0, 0, 0) },
            };
        }

        private FrameworkElement MixTile(Mix m)
        {
            // okładka: kolaż 2×2 okładek z miksu pod kolorowym gradientem, z dużym napisem jak „Daily Mix”
            var art = new Grid { Width = TileW, Height = TileW };
            var covers = m.Tracks.Select(t => t.CoverPath).Where(p => !string.IsNullOrEmpty(p) && File.Exists(p)).Distinct().Take(4).ToList();
            if (covers.Count >= 4)
            {
                var col = new UniformGrid { Rows = 2, Columns = 2 };
                foreach (var p in covers) col.Children.Add(new Border { Background = new ImageBrush(Local(p, 120)) { Stretch = Stretch.UniformToFill } });
                art.Children.Add(col);
            }
            else if (covers.Count > 0)
                art.Children.Add(new Border { Background = new ImageBrush(Local(covers[0], 220)) { Stretch = Stretch.UniformToFill } });
            else
                art.Children.Add(new Border { Background = new LinearGradientBrush(m.Tint, Color.FromRgb(30, 30, 40), 45) });
            art.Children.Add(new Border
            {
                Background = new LinearGradientBrush(new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(40, m.Tint.R, m.Tint.G, m.Tint.B), 0),
                    new GradientStop(Color.FromArgb(235, (byte)(m.Tint.R * 0.55), (byte)(m.Tint.G * 0.55), (byte)(m.Tint.B * 0.55)), 1),
                }, 90),
            });
            var label = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(10, 0, 10, 10) };
            label.Children.Add(new TextBlock { Text = m.Badge, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Hex("#D9FFFFFF") });
            label.Children.Add(new TextBlock { Text = m.Title.Replace("Mix: ", ""), FontSize = 17, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, MaxHeight = 46, TextTrimming = TextTrimming.CharacterEllipsis, LineHeight = 20 });
            art.Children.Add(label);
            var tracks = m.Tracks;
            return Tile(m.Title, m.Subtitle, null, art, false, () => LocalPlayer.PlayTracks(tracks, 0, false), m.Tracks.Count + L.T(" utworów", " songs"));
        }

        private FrameworkElement ArtistTile(string artist, string sub, int id)
        {
            var ell = new Ellipse { Width = TileW - 10, Height = TileW - 10, Fill = Hex("#22FFFFFF"), HorizontalAlignment = HorizontalAlignment.Left };
            var tile = Tile(artist, sub, null, ell, true, () => ArtistWindow.ShowArtist(artist), null, play: false);
            _ = LoadPhoto(artist, ell, id);
            return tile;
        }

        private async Task LoadPhoto(string artist, Ellipse ell, int id)
        {
            string url;
            lock (Photos) Photos.TryGetValue(artist, out url);
            if (url == null)
            {
                try
                {
                    using var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/search/artist?limit=1&q=" + Uri.EscapeDataString(artist)));
                    var data = doc.RootElement.GetProperty("data");
                    url = data.GetArrayLength() > 0 && data[0].TryGetProperty("picture_medium", out var p) ? p.GetString() : "";
                }
                catch { url = ""; }
                lock (Photos) Photos[artist] = url;
            }
            if (id != _buildId || string.IsNullOrEmpty(url)) return;
            var img = Remote(url);
            if (img != null) ell.Fill = new ImageBrush(img) { Stretch = Stretch.UniformToFill };
        }

        private FrameworkElement Tile(string title, string sub, ImageSource img, FrameworkElement custom, bool round, Action click, string hover, bool play = true)
        {
            var sp = new StackPanel { Width = TileW, Margin = new Thickness(0, 0, 16, 16), Cursor = Cursors.Hand, Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left };
            var pic = new Grid { Width = TileW, Height = round ? TileW - 10 : TileW, HorizontalAlignment = HorizontalAlignment.Left };
            if (custom != null)
            {
                if (!round)
                {
                    var clip = new Border { Child = custom };
                    custom.Clip = new RectangleGeometry(new Rect(0, 0, TileW, TileW), 10, 10);
                    pic.Children.Add(clip);
                }
                else pic.Children.Add(custom);
            }
            else
                pic.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = img != null ? new ImageBrush(img) { Stretch = Stretch.UniformToFill } : (Brush)Hex("#22FFFFFF") });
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
            sp.Children.Add(new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = round ? HorizontalAlignment.Center : HorizontalAlignment.Left, MaxWidth = TileW - (round ? 10 : 0) });
            if (!string.IsNullOrEmpty(sub))
                sp.Children.Add(new TextBlock { Text = sub, FontSize = 12, Foreground = Sub, TextWrapping = TextWrapping.Wrap, MaxHeight = 32, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0), HorizontalAlignment = round ? HorizontalAlignment.Center : HorizontalAlignment.Left, TextAlignment = round ? TextAlignment.Center : TextAlignment.Left, MaxWidth = TileW - (round ? 10 : 0) });
            if (hover != null) sp.ToolTip = hover;
            sp.MouseEnter += (s, e) => { if (btn != null) btn.Opacity = 1; else sp.Opacity = 0.85; };
            sp.MouseLeave += (s, e) => { if (btn != null) btn.Opacity = 0; else sp.Opacity = 1; };
            sp.MouseLeftButtonDown += (s, e) => e.Handled = true;
            sp.MouseLeftButtonUp += (s, e) => click();
            A11y.Make(sp, title + (string.IsNullOrEmpty(sub) ? "" : ", " + sub), click);
            return sp;
        }

        // ================= obrazki =================
        private static ImageSource Cover(IEnumerable<LibraryTrack> tracks)
        {
            var path = tracks.Select(t => t.CoverPath).FirstOrDefault(p => !string.IsNullOrEmpty(p) && File.Exists(p));
            return path == null ? null : Local(path, 120);
        }

        private static ImageSource Local(string path, int w)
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

        /// <summary>
        /// Zamrożony pędzel - można go używać z każdego wątku. Pola statyczne tej klasy tworzą się przy pierwszym
        /// użyciu, a to bywa wątek w tle (np. zapytanie do internetu) - niezamrożony pędzel z innego wątku
        /// wywalał układ okna przy każdej klatce i Isabelle zamarzała na stałe.
        /// </summary>
        private static SolidColorBrush Hex(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }
    }
}
