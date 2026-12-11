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
    /// Strona wykonawcy: zdjęcie, krótki opis (Wikipedia), najpopularniejsze utwory (Deezer), Twoje utwory i albumy
    /// z Mojej muzyki, podobni wykonawcy (klik = ich strona) i „Radio wykonawcy”.
    /// </summary>
    public sealed class ArtistWindow : Window
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        private static ArtistWindow _open;
        private readonly StackPanel _body = new StackPanel();
        private readonly ScrollViewer _scroll;
        private readonly Brush _accent;
        private string _artist;
        private int _loadId;

        public static void ShowArtist(string artist)
        {
            artist = ListeningHistory.MainArtist(artist ?? "").Trim();
            if (artist.Length == 0) return;
            if (_open != null) { _open.Load(artist); _open.Activate(); return; }
            _open = new ArtistWindow();
            _open.Closed += (s, e) => _open = null;
            _open.Show();
            _open.Load(artist);
        }

        private ArtistWindow()
        {
            Title = "Isabelle";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Width = 720;
            Height = 680;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
            Foreground = Brushes.White;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            _accent = new SolidColorBrush(App.Island?.AccentColor ?? Color.FromRgb(255, 92, 160));

            var outer = new Grid();
            outer.Children.Add(new Border { CornerRadius = new CornerRadius(26), Background = Brushes.Black, Opacity = 0.5, Margin = new Thickness(22, 26, 22, 12), Effect = new BlurEffect { Radius = 24 }, IsHitTestVisible = false });
            var card = new Border { CornerRadius = new CornerRadius(26), Background = Hex("#F2141418"), BorderBrush = Hex("#2EFFFFFF"), BorderThickness = new Thickness(1), Margin = new Thickness(18) };
            outer.Children.Add(card);
            var inner = new Grid();
            var clip = new RectangleGeometry { RadiusX = 25, RadiusY = 25 };
            inner.Clip = clip;
            inner.SizeChanged += (s, e) => clip.Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height);
            card.Child = inner;
            _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = _body };   // bez paska - przewija się kółkiem myszy
            inner.Children.Add(_scroll);
            var close = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = Hex("#59000000"), Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 14, 14, 0),
                Child = new TextBlock { Text = "✕", FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            close.MouseLeftButtonDown += (s, e) => { e.Handled = true; Close(); };
            inner.Children.Add(close);
            Content = outer;

            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            A11y.ApplyTextScale(this);
            MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource == inner) try { DragMove(); } catch { } };
            Deactivated += (s, e) => { if (IsLoaded && !_keepOpen) Close(); };   // klik poza okno zamyka, jak inne okna Isabelle
        }

        private bool _keepOpen;

        // ================= dane =================
        private sealed class Info
        {
            public long Id;
            public string Name, Picture, Bio, BioUrl;
            public int Fans;
            public List<(string title, string preview, string cover)> Top = new List<(string, string, string)>();
            public List<(string name, string pic)> Similar = new List<(string, string)>();
            public List<Album> Albums = new List<Album>();
        }

        private sealed class Album
        {
            public long Id;
            public string Title, Cover, Date, Type;     // Type: album / single / ep / compile
            public string Year => Date != null && Date.Length >= 4 ? Date.Substring(0, 4) : "";
        }

        private async void Load(string artist)
        {
            _artist = artist;
            int id = ++_loadId;
            _body.Children.Clear();
            _scroll.ScrollToTop();
            var mine = MyTracks(artist);
            Render(new Info { Name = artist }, mine, loading: true);
            Info info = null;
            try { info = await Fetch(artist); } catch (Exception ex) { Log.Info("wykonawca: " + ex.Message); }
            if (id != _loadId) return;
            _body.Children.Clear();
            Render(info ?? new Info { Name = artist }, mine, loading: false);
        }

        private static List<LibraryTrack> MyTracks(string artist) =>
            LibraryService.Tracks.ToList()
                .Where(t => string.Equals(ListeningHistory.MainArtist(t.Artist), artist, StringComparison.CurrentCultureIgnoreCase)
                            || (t.Artist ?? "").IndexOf(artist, StringComparison.CurrentCultureIgnoreCase) >= 0)
                .OrderBy(t => t.Album).ThenBy(t => t.Path).ToList();

        private static async Task<Info> Fetch(string artist)
        {
            var info = new Info { Name = artist };
            using (var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/search/artist?limit=1&q=" + Uri.EscapeDataString(artist))))
            {
                if (doc.RootElement.TryGetProperty("data", out var data) && data.GetArrayLength() > 0)
                {
                    var a = data[0];
                    info.Id = a.GetProperty("id").GetInt64();
                    info.Name = a.GetProperty("name").GetString();
                    info.Picture = a.TryGetProperty("picture_xl", out var p) ? p.GetString() : null;
                    info.Fans = a.TryGetProperty("nb_fan", out var f) ? f.GetInt32() : 0;
                }
            }
            var tasks = new List<Task>();
            if (info.Id != 0)
            {
                tasks.Add(Task.Run(async () =>
                {
                    using var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/artist/" + info.Id + "/top?limit=10"));
                    foreach (var t in doc.RootElement.GetProperty("data").EnumerateArray())
                        info.Top.Add((t.GetProperty("title").GetString(), t.TryGetProperty("preview", out var pv) ? pv.GetString() : null,
                                      t.TryGetProperty("album", out var al) && al.TryGetProperty("cover_medium", out var cv) ? cv.GetString() : null));
                }));
                tasks.Add(Task.Run(async () =>
                {
                    using var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/artist/" + info.Id + "/albums?limit=100"));
                    var seen = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
                    foreach (var a in doc.RootElement.GetProperty("data").EnumerateArray())
                    {
                        string title = a.GetProperty("title").GetString();
                        string type = a.TryGetProperty("record_type", out var rt) ? rt.GetString() : "album";
                        if (!seen.Add(type + "|" + title)) continue;            // ta sama płyta w kilku wersjach
                        info.Albums.Add(new Album
                        {
                            Id = a.GetProperty("id").GetInt64(), Title = title, Type = type,
                            Cover = a.TryGetProperty("cover_medium", out var c) ? c.GetString() : null,
                            Date = a.TryGetProperty("release_date", out var d) ? d.GetString() : "",
                        });
                    }
                    info.Albums = info.Albums.OrderByDescending(x => x.Date).ToList();
                }));
                tasks.Add(Task.Run(async () =>
                {
                    using var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/artist/" + info.Id + "/related?limit=10"));
                    foreach (var a in doc.RootElement.GetProperty("data").EnumerateArray())
                        info.Similar.Add((a.GetProperty("name").GetString(), a.TryGetProperty("picture_medium", out var p) ? p.GetString() : null));
                }));
            }
            tasks.Add(Task.Run(async () => { var (bio, url) = await Wiki(info.Name); info.Bio = bio; info.BioUrl = url; }));
            try { await Task.WhenAll(tasks); } catch (Exception ex) { Log.Info("wykonawca: " + ex.Message); }
            return info;
        }

        /// <summary>Krótki opis z Wikipedii (po polsku albo angielsku) - tylko jeśli artykuł jest o muzyku.</summary>
        internal static async Task<(string, string)> Wiki(string name)
        {
            string[] music = { "raper", "piosenkar", "zespół", "muzyk", "wokalist", "dj", "producent", "kompozytor", "grupa muzyczna", "artyst",
                               "singer", "rapper", "band", "musician", "producer", "songwriter", "group", "duo", "composer", "dj" };
            var langs = L.En ? new[] { "en", "pl" } : new[] { "pl", "en" };
            foreach (var lang in langs)
            {
                var titles = lang == "pl"
                    ? new[] { name, name + " (raper)", name + " (zespół muzyczny)", name + " (piosenkarz)", name + " (piosenkarka)" }
                    : new[] { name, name + " (rapper)", name + " (band)", name + " (singer)", name + " (musician)" };
                foreach (var t in titles)
                {
                    try
                    {
                        var res = await Http.GetAsync("https://" + lang + ".wikipedia.org/api/rest_v1/page/summary/" + Uri.EscapeDataString(t.Replace(' ', '_')));
                        if (!res.IsSuccessStatusCode) continue;
                        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
                        var r = doc.RootElement;
                        if (r.TryGetProperty("type", out var ty) && ty.GetString() == "disambiguation") continue;
                        string desc = (r.TryGetProperty("description", out var d) ? d.GetString() : "") ?? "";
                        string extract = (r.TryGetProperty("extract", out var e) ? e.GetString() : "") ?? "";
                        string head = (desc + " " + (extract.Length > 200 ? extract.Substring(0, 200) : extract)).ToLowerInvariant();
                        if (!music.Any(m => head.Contains(m))) continue;
                        string url = r.TryGetProperty("content_urls", out var cu) && cu.TryGetProperty("desktop", out var dk) && dk.TryGetProperty("page", out var pg) ? pg.GetString() : null;
                        return (extract, url);
                    }
                    catch { }
                }
            }
            return (null, null);
        }

        // ================= wygląd =================
        private void Render(Info info, List<LibraryTrack> mine, bool loading)
        {
            // nagłówek: duże zdjęcie z gradientem, nazwa i przyciski
            var hero = new Grid { Height = 280 };
            var photo = new Border { Background = Hex("#22FFFFFF") };
            if (!string.IsNullOrEmpty(info.Picture))
                photo.Background = new ImageBrush(Bitmap(info.Picture)) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top };
            hero.Children.Add(photo);
            hero.Children.Add(new Border
            {
                Background = new LinearGradientBrush(new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(0, 20, 20, 24), 0.2),
                    new GradientStop(Color.FromArgb(235, 20, 20, 24), 1),
                }, 90),
            });
            var htext = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(28, 0, 28, 18) };
            htext.Children.Add(new TextBlock { Text = L.T("WYKONAWCA", "ARTIST"), FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Hex("#B3FFFFFF") });
            htext.Children.Add(new TextBlock { Text = info.Name, FontSize = 40, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 0, 2) });
            string meta = (info.Fans > 0 ? info.Fans.ToString("N0") + L.T(" fanów na Deezerze", " fans on Deezer") : "")
                          + (mine.Count > 0 ? (info.Fans > 0 ? "  ·  " : "") + mine.Count + L.T(" utworów w Mojej muzyce", " songs in My music") : "");
            if (meta.Length > 0) htext.Children.Add(new TextBlock { Text = meta, FontSize = 12.5, Foreground = Hex("#B3FFFFFF") });
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            btns.Children.Add(Pill(L.T("▶  Radio wykonawcy", "▶  Artist radio"), true, async () =>
            {
                var seed = mine.FirstOrDefault();
                string r = await AutoplayService.StartRadioAsync(seed?.Title ?? "", info.Name, seed?.Path);
                Toast(r ?? L.T("Za mało podobnej muzyki", "Not enough similar music"));
            }));
            Border follow = null;
            follow = Pill(Following(info.Name) ? L.T("✓ Obserwujesz", "✓ Following") : L.T("Obserwuj", "Follow"), false, () =>
            {
                bool now = ToggleFollow(info.Name);
                ((TextBlock)follow.Child).Text = now ? L.T("✓ Obserwujesz", "✓ Following") : L.T("Obserwuj", "Follow");
                Toast(now ? L.T("Dostaniesz znać o nowych wydaniach", "You'll hear about new releases") : L.T("Już nie obserwujesz", "Unfollowed"));
            });
            btns.Children.Add(follow);
            if (mine.Count > 0)
            {
                btns.Children.Add(Pill(L.T("Twoje utwory", "Your songs"), false, () => LocalPlayer.PlayTracks(mine, 0, false)));
                btns.Children.Add(Pill(L.T("Losowo", "Shuffle"), false, () => LocalPlayer.PlayTracks(mine, 0, true)));
            }
            htext.Children.Add(btns);
            hero.Children.Add(htext);
            _body.Children.Add(hero);

            var content = new StackPanel { Margin = new Thickness(28, 8, 28, 26) };
            _body.Children.Add(content);
            if (loading)
            {
                content.Children.Add(new TextBlock { Text = L.T("Wczytuję…", "Loading…"), Foreground = Hex("#80FFFFFF"), FontSize = 13, Margin = new Thickness(0, 10, 0, 0) });
                return;
            }

            if (!string.IsNullOrWhiteSpace(info.Bio))
            {
                var bio = new TextBlock { Text = info.Bio, FontSize = 13.5, LineHeight = 20, Foreground = Hex("#D9FFFFFF"), TextWrapping = TextWrapping.Wrap, MaxHeight = 100, TextTrimming = TextTrimming.WordEllipsis, Margin = new Thickness(0, 6, 0, 4) };
                content.Children.Add(bio);
                var more = new TextBlock { Text = L.T("Więcej", "More"), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = _accent, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 0, 6) };
                more.MouseLeftButtonUp += (s, e) =>
                {
                    if (bio.MaxHeight < 1000) { bio.MaxHeight = double.PositiveInfinity; more.Text = "Wikipedia ↗"; }
                    else if (info.BioUrl != null) Open(info.BioUrl);
                };
                content.Children.Add(more);
            }

            // najnowsze wydanie (z ostatniego roku)
            var latest = info.Albums.FirstOrDefault();
            if (latest != null && DateTime.TryParse(latest.Date, out var ld) && ld > DateTime.Now.AddDays(-365))
            {
                content.Children.Add(Section(L.T("Najnowsze wydanie", "Latest release")));
                content.Children.Add(LatestCard(info, latest, mine));
            }

            YouAnd(content, info, mine);

            if (info.Top.Count > 0)
            {
                content.Children.Add(Section(L.T("Najpopularniejsze", "Popular")));
                int n = 1;
                foreach (var t in info.Top)
                {
                    var local = mine.FirstOrDefault(m => Same(m.Title, t.title));
                    content.Children.Add(TrackRow(n++, t.title, local != null ? L.T("w Mojej muzyce", "in My music") : null, t.cover, () =>
                    {
                        if (local != null) { LocalPlayer.PlayTracks(mine, mine.IndexOf(local), false); return; }
                        _ = PlayOutside(info.Name, t.title, t.preview, t.cover);
                    }));
                }
            }

            if (mine.Count > 0)
            {
                var albums = mine.Where(t => !string.IsNullOrWhiteSpace(t.Album)).GroupBy(t => t.Album, StringComparer.CurrentCultureIgnoreCase).ToList();
                if (albums.Count > 0)
                {
                    content.Children.Add(Section(L.T("Albumy w Twojej bibliotece", "Albums in your library")));
                    var wrap = new WrapPanel();
                    foreach (var g in albums)
                    {
                        var tracks = g.ToList();
                        wrap.Children.Add(Tile(g.Key, tracks.Count + L.T(" utw.", " songs"), CoverOf(tracks), false, () => LocalPlayer.PlayTracks(tracks, 0, false)));
                    }
                    content.Children.Add(wrap);
                }
                content.Children.Add(Section(L.T("Twoje utwory", "Your songs")));
                int i = 1;
                foreach (var t in mine.Take(30))
                {
                    var tt = t;
                    content.Children.Add(TrackRow(i++, t.Title, t.Album, null, () => LocalPlayer.PlayTracks(mine, mine.IndexOf(tt), false), CoverOf(new List<LibraryTrack> { t })));
                }
            }

            Discography(content, info, mine, L.T("Albumy", "Albums"), info.Albums.Where(a => a.Type == "album" || a.Type == "compile").ToList());
            Discography(content, info, mine, L.T("Single i EP", "Singles and EPs"), info.Albums.Where(a => a.Type == "single" || a.Type == "ep").ToList());

            var gigs = ConcertService.Upcoming.Where(c => Same(ListeningHistory.MainArtist(c.Artist), info.Name)).Take(6).ToList();
            if (gigs.Count > 0)
            {
                content.Children.Add(Section(L.T("Koncerty", "Concerts")));
                foreach (var c in gigs)
                {
                    var cc = c;
                    string when = DateTime.TryParse(c.Date, out var cd) ? cd.ToString("d MMM yyyy") : c.Date;
                    content.Children.Add(TrackRow(0, c.City + (string.IsNullOrEmpty(c.Venue) ? "" : " · " + c.Venue), when + L.T("  ·  bilety ↗", "  ·  tickets ↗"), null, () => ConcertService.Open(cc)));
                }
            }

            if (info.Similar.Count > 0)
            {
                content.Children.Add(Section(L.T("Podobni wykonawcy", "Similar artists")));
                var wrap = new WrapPanel();
                foreach (var (name, pic) in info.Similar)
                    wrap.Children.Add(Tile(name, null, string.IsNullOrEmpty(pic) ? null : Bitmap(pic), true, () => Load(name)));
                content.Children.Add(wrap);
            }
        }

        // ================= obserwowani =================
        private static bool Following(string artist) =>
            (App.Config.FollowedArtists ?? new List<string>()).Any(a => string.Equals(a, artist, StringComparison.CurrentCultureIgnoreCase));

        private static bool ToggleFollow(string artist)
        {
            var list = App.Config.FollowedArtists ??= new List<string>();
            bool now;
            if (Following(artist)) { list.RemoveAll(a => string.Equals(a, artist, StringComparison.CurrentCultureIgnoreCase)); now = false; }
            else { list.Add(artist); now = true; }
            App.Config.Save();
            return now;
        }

        // ================= Ty i wykonawca =================
        private void YouAnd(StackPanel content, Info info, List<LibraryTrack> mine)
        {
            var plays = ListeningHistory.Since(DateTime.MinValue)
                .Where(x => x.S != "Radio" && x.S != "Podcast" && Same(ListeningHistory.MainArtist(x.A), info.Name)).ToList();
            if (plays.Count < 3) return;
            content.Children.Add(Section(L.T("Ty i ", "You and ") + info.Name));
            var stats = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 6) };
            double hours = plays.Sum(x => x.Sec) / 3600.0;
            var first = new DateTime(plays.Min(x => x.D), DateTimeKind.Utc).ToLocalTime();
            int rank = ListeningHistory.TopArtists(DateTime.UtcNow.AddDays(-365), 100).FindIndex(a => Same(a.artist, info.Name)) + 1;
            stats.Children.Add(Stat(plays.Count.ToString("N0"), L.T("odsłuchań", "plays")));
            stats.Children.Add(Stat(hours >= 10 ? Math.Round(hours).ToString("N0") + " h" : hours.ToString("0.0") + " h", L.T("razem", "in total")));
            stats.Children.Add(rank > 0 ? Stat("#" + rank, L.T("w Twoim roku", "in your year")) : Stat(first.ToString("MMM yyyy"), L.T("pierwszy raz", "first listen")));
            content.Children.Add(stats);
            content.Children.Add(new TextBlock
            {
                Text = L.T("Słuchasz od ", "Listening since ") + first.ToString("d MMMM yyyy"),
                FontSize = 12.5, Foreground = Hex("#80FFFFFF"), Margin = new Thickness(2, 2, 0, 4),
            });
            var yourTop = plays.GroupBy(x => x.T.ToLowerInvariant()).OrderByDescending(g => g.Count()).Take(5).ToList();
            int n = 1;
            foreach (var g in yourTop)
            {
                string title = g.First().T;
                int count = g.Count();
                var local = mine.FirstOrDefault(m => Same(m.Title, title));
                var top = info.Top.FirstOrDefault(t => Same(t.title, title));
                content.Children.Add(TrackRow(n++, title, count + L.T("× przez Ciebie", "× by you"), top.cover, () =>
                {
                    if (local != null) { LocalPlayer.PlayTracks(mine, mine.IndexOf(local), false); return; }
                    _ = PlayOutside(info.Name, title, top.preview, top.cover);
                }, local != null ? CoverOf(new List<LibraryTrack> { local }) : null));
            }
        }

        private static FrameworkElement Stat(string big, string small)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            sp.Children.Add(new TextBlock { Text = big, FontSize = 26, FontWeight = FontWeights.Bold });
            sp.Children.Add(new TextBlock { Text = small, FontSize = 12, Foreground = Hex("#99FFFFFF") });
            return new Border { Child = sp, CornerRadius = new CornerRadius(12), Background = Hex("#0FFFFFFF"), Padding = new Thickness(14, 10, 14, 12), Margin = new Thickness(0, 0, 10, 0) };
        }

        // ================= dyskografia =================
        private FrameworkElement LatestCard(Info info, Album a, List<LibraryTrack> mine)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new Border { Width = 96, Height = 96, CornerRadius = new CornerRadius(10), Background = a.Cover != null ? new ImageBrush(Bitmap(a.Cover)) { Stretch = Stretch.UniformToFill } : (Brush)Hex("#22FFFFFF"), HorizontalAlignment = HorizontalAlignment.Left });
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            string when = DateTime.TryParse(a.Date, out var d) ? d.ToString("d MMMM yyyy") : a.Year;
            txt.Children.Add(new TextBlock { Text = when.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = _accent });
            txt.Children.Add(new TextBlock { Text = a.Title, FontSize = 18, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 2) });
            txt.Children.Add(new TextBlock { Text = TypeName(a.Type), FontSize = 12.5, Foreground = Hex("#99FFFFFF") });
            Grid.SetColumn(txt, 1);
            g.Children.Add(txt);
            var card = new Border { Child = g, CornerRadius = new CornerRadius(14), Background = Hex("#0FFFFFFF"), Padding = new Thickness(10), Cursor = Cursors.Hand };
            card.MouseEnter += (s, e) => card.Background = Hex("#1AFFFFFF");
            card.MouseLeave += (s, e) => card.Background = Hex("#0FFFFFFF");
            card.MouseLeftButtonDown += (s, e) => e.Handled = true;
            card.MouseLeftButtonUp += (s, e) => ShowAlbum(info, a, mine);
            return card;
        }

        private static string TypeName(string type) => type switch
        {
            "single" => L.T("Singiel", "Single"),
            "ep" => "EP",
            "compile" => L.T("Składanka", "Compilation"),
            _ => "Album",
        };

        private void Discography(StackPanel content, Info info, List<LibraryTrack> mine, string title, List<Album> list)
        {
            if (list.Count == 0) return;
            content.Children.Add(Section(title));
            var wrap = new WrapPanel();
            void Fill(int count)
            {
                wrap.Children.Clear();
                foreach (var a in list.Take(count))
                {
                    var aa = a;
                    wrap.Children.Add(Tile(a.Title, a.Year + " · " + TypeName(a.Type), string.IsNullOrEmpty(a.Cover) ? null : Bitmap(a.Cover), false, () => ShowAlbum(info, aa, mine)));
                }
            }
            Fill(8);
            content.Children.Add(wrap);
            if (list.Count > 8)
            {
                var more = new TextBlock { Text = L.T("Pokaż wszystkie (", "Show all (") + list.Count + ")", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = _accent, Cursor = Cursors.Hand, Margin = new Thickness(0, -4, 0, 4) };
                more.MouseLeftButtonUp += (s, e) => { Fill(list.Count); more.Visibility = Visibility.Collapsed; };
                content.Children.Add(more);
            }
        }

        /// <summary>Strona płyty: okładka, rok, lista utworów (Twoje pliki grają całe, reszta - Spotify albo 30 s próbki).</summary>
        private async void ShowAlbum(Info info, Album a, List<LibraryTrack> mine)
        {
            int id = ++_loadId;
            double back = _scroll.VerticalOffset;
            _body.Children.Clear();
            _scroll.ScrollToTop();
            var head = new Grid { Margin = new Thickness(28, 26, 28, 10) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.Children.Add(new Border
            {
                Width = 180, Height = 180, CornerRadius = new CornerRadius(12), HorizontalAlignment = HorizontalAlignment.Left,
                Background = a.Cover != null ? new ImageBrush(Bitmap(a.Cover.Replace("250x250", "500x500"))) { Stretch = Stretch.UniformToFill } : (Brush)Hex("#22FFFFFF"),
                Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Opacity = 0.5, Direction = 270 },
            });
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            var backBtn = new TextBlock { Text = "‹  " + info.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Hex("#B3FFFFFF"), Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 0, 14) };
            backBtn.MouseLeftButtonDown += (s, e) => e.Handled = true;
            backBtn.MouseLeftButtonUp += (s, e) =>
            {
                ++_loadId;
                _body.Children.Clear();
                Render(info, mine, loading: false);
                Dispatcher.BeginInvoke(new Action(() => _scroll.ScrollToVerticalOffset(back)), System.Windows.Threading.DispatcherPriority.Loaded);
            };
            txt.Children.Add(backBtn);
            txt.Children.Add(new TextBlock { Text = TypeName(a.Type).ToUpperInvariant(), FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Hex("#B3FFFFFF") });
            txt.Children.Add(new TextBlock { Text = a.Title, FontSize = 30, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, MaxHeight = 80, TextTrimming = TextTrimming.WordEllipsis });
            var meta = new TextBlock { Text = info.Name + "  ·  " + a.Year, FontSize = 13, Foreground = Hex("#B3FFFFFF"), Margin = new Thickness(0, 4, 0, 0) };
            txt.Children.Add(meta);
            Grid.SetColumn(txt, 1);
            head.Children.Add(txt);
            _body.Children.Add(head);
            var list = new StackPanel { Margin = new Thickness(28, 6, 28, 26) };
            list.Children.Add(new TextBlock { Text = L.T("Wczytuję…", "Loading…"), Foreground = Hex("#80FFFFFF"), FontSize = 13 });
            _body.Children.Add(list);

            var tracks = new List<(string title, string preview, int sec)>();
            string label = null;
            try
            {
                using var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/album/" + a.Id));
                var r = doc.RootElement;
                label = r.TryGetProperty("label", out var lb) ? lb.GetString() : null;
                foreach (var t in r.GetProperty("tracks").GetProperty("data").EnumerateArray())
                    tracks.Add((t.GetProperty("title").GetString(), t.TryGetProperty("preview", out var pv) ? pv.GetString() : null,
                                t.TryGetProperty("duration", out var du) ? du.GetInt32() : 0));
            }
            catch (Exception ex) { Log.Info("płyta: " + ex.Message); }
            if (id != _loadId) return;
            list.Children.Clear();
            if (tracks.Count == 0)
            {
                list.Children.Add(new TextBlock { Text = L.T("Nie udało się wczytać utworów.", "Couldn't load the tracks."), Foreground = Hex("#80FFFFFF"), FontSize = 13 });
                return;
            }
            int total = tracks.Sum(t => t.sec);
            meta.Text = info.Name + "  ·  " + a.Year + "  ·  " + tracks.Count + L.T(" utw.", " songs") + ", " + (total / 60) + " min";
            var localTracks = tracks.Select(t => mine.FirstOrDefault(m => Same(m.Title, t.title))).ToList();
            var playable = localTracks.Where(t => t != null).ToList();
            if (playable.Count > 0)
            {
                var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
                btns.Children.Add(Pill(L.T("▶  Odtwórz", "▶  Play"), true, () => LocalPlayer.PlayTracks(playable, 0, false)));
                btns.Children.Add(Pill(L.T("Losowo", "Shuffle"), false, () => LocalPlayer.PlayTracks(playable, 0, true)));
                list.Children.Add(btns);
            }
            for (int i = 0; i < tracks.Count; i++)
            {
                var t = tracks[i];
                var local = localTracks[i];
                string sub = (local != null ? L.T("w Mojej muzyce  ·  ", "in My music  ·  ") : "") + (t.sec / 60) + ":" + (t.sec % 60).ToString("00");
                list.Children.Add(TrackRow(i + 1, t.title, sub, null, () =>
                {
                    if (local != null) { LocalPlayer.PlayTracks(playable, playable.IndexOf(local), false); return; }
                    _ = PlayOutside(info.Name, t.title, t.preview, a.Cover);
                }));
            }
            if (!string.IsNullOrEmpty(label))
                list.Children.Add(new TextBlock { Text = "℗ " + label, FontSize = 11.5, Foreground = Hex("#66FFFFFF"), Margin = new Thickness(4, 14, 0, 0) });
        }

        /// <summary>Utwór spoza biblioteki: Spotify Premium (cały), inaczej 30 s próbki z Deezera.</summary>
        private async Task PlayOutside(string artist, string title, string preview, string cover)
        {
            if (SpotifyService.CanPlay)
            {
                var found = await SpotifyService.SearchAsync("track:\"" + title + "\" artist:\"" + artist + "\"", 1);
                if (found != null && found.Count > 0 && await SpotifyService.PlayAsync(found[0].Uri) == null) return;
            }
            if (!string.IsNullOrEmpty(preview)) LocalPlayer.PlayPreview(title, artist, preview, cover);
        }

        private static bool Same(string a, string b)
        {
            string N(string s) => new string((s ?? "").ToLowerInvariant().Split('(', '[', '-')[0].Where(char.IsLetterOrDigit).ToArray());
            return N(a).Length > 0 && N(a) == N(b);
        }

        private static ImageSource CoverOf(List<LibraryTrack> tracks)
        {
            var path = tracks.Select(t => t.CoverPath).FirstOrDefault(p => !string.IsNullOrEmpty(p) && File.Exists(p));
            if (path == null) return null;
            try
            {
                var b = new BitmapImage();
                b.BeginInit();
                b.UriSource = new Uri(path);
                b.DecodePixelWidth = 160;
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.EndInit();
                b.Freeze();
                return b;
            }
            catch { return null; }
        }

        private static BitmapImage Bitmap(string url)
        {
            try { return new BitmapImage(new Uri(url)); } catch { return null; }
        }

        private FrameworkElement Section(string text) =>
            new TextBlock { Text = text, FontSize = 18, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 22, 0, 10) };

        private FrameworkElement TrackRow(int n, string title, string sub, string coverUrl, Action click, ImageSource cover = null)
        {
            var g = new Grid { Height = 48 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.Children.Add(new TextBlock { Text = n > 0 ? n.ToString() : "", FontSize = 13, Foreground = Hex("#80FFFFFF"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center });
            var art = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(6), Background = Hex("#22FFFFFF"), VerticalAlignment = VerticalAlignment.Center };
            var img = cover ?? (string.IsNullOrEmpty(coverUrl) ? null : Bitmap(coverUrl));
            if (img != null) art.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill };
            Grid.SetColumn(art, 1);
            g.Children.Add(art);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 8, 0) };
            txt.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            if (!string.IsNullOrEmpty(sub)) txt.Children.Add(new TextBlock { Text = sub, FontSize = 12, Foreground = Hex("#80FFFFFF"), TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(txt, 2);
            g.Children.Add(txt);
            var row = new Border { Child = g, CornerRadius = new CornerRadius(10), Background = Brushes.Transparent, Cursor = Cursors.Hand, Padding = new Thickness(0, 2, 0, 2) };
            row.MouseEnter += (s, e) => row.Background = Hex("#14FFFFFF");
            row.MouseLeave += (s, e) => row.Background = Brushes.Transparent;
            row.MouseLeftButtonDown += (s, e) => e.Handled = true;
            row.MouseLeftButtonUp += (s, e) => click();
            return row;
        }

        private FrameworkElement Tile(string title, string sub, ImageSource img, bool round, Action click)
        {
            var sp = new StackPanel { Width = 124, Margin = new Thickness(0, 0, 14, 14), Cursor = Cursors.Hand };
            FrameworkElement pic;
            if (round)
            {
                var e = new Ellipse { Width = 112, Height = 112, Fill = img != null ? new ImageBrush(img) { Stretch = Stretch.UniformToFill } : (Brush)Hex("#22FFFFFF") };
                pic = e;
            }
            else
                pic = new Border { Width = 124, Height = 124, CornerRadius = new CornerRadius(10), Background = img != null ? new ImageBrush(img) { Stretch = Stretch.UniformToFill } : (Brush)Hex("#22FFFFFF") };
            pic.HorizontalAlignment = HorizontalAlignment.Left;
            sp.Children.Add(pic);
            sp.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = round ? HorizontalAlignment.Center : HorizontalAlignment.Left, MaxWidth = 120 });
            if (sub != null) sp.Children.Add(new TextBlock { Text = sub, FontSize = 11.5, Foreground = Hex("#80FFFFFF") });
            sp.MouseEnter += (s, e) => sp.Opacity = 0.85;
            sp.MouseLeave += (s, e) => sp.Opacity = 1;
            sp.MouseLeftButtonDown += (s, e) => e.Handled = true;
            sp.MouseLeftButtonUp += (s, e) => click();
            return sp;
        }

        private Border Pill(string text, bool primary, Action click)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(18), Height = 36, Padding = new Thickness(18, 0, 18, 0), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand,
                Background = primary ? Brushes.White : Hex("#33FFFFFF"),
                Child = new TextBlock { Text = text, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = primary ? Brushes.Black : Brushes.White, VerticalAlignment = VerticalAlignment.Center },
            };
            b.MouseEnter += (s, e) => b.Opacity = 0.88;
            b.MouseLeave += (s, e) => b.Opacity = 1;
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => click();
            A11y.Make(b, text, click);
            return b;
        }

        private void Toast(string text)
        {
            var t = new Border
            {
                CornerRadius = new CornerRadius(16), Background = Hex("#F2FFFFFF"), Padding = new Thickness(16, 8, 16, 8), Margin = new Thickness(0, 0, 0, 34),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false,
                Child = new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black },
            };
            if (((Grid)Content).Children[1] is Border card && card.Child is Grid g)
            {
                g.Children.Add(t);
                var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
                timer.Tick += (s, e) => { timer.Stop(); g.Children.Remove(t); };
                timer.Start();
            }
        }

        private static void Open(string url)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        private static SolidColorBrush Hex(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
    }
}
