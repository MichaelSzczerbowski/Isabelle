using System;
using System.Collections.Generic;
using System.IO;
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

            if (info.Similar.Count > 0)
            {
                content.Children.Add(Section(L.T("Podobni wykonawcy", "Similar artists")));
                var wrap = new WrapPanel();
                foreach (var (name, pic) in info.Similar)
                    wrap.Children.Add(Tile(name, null, string.IsNullOrEmpty(pic) ? null : Bitmap(pic), true, () => Load(name)));
                content.Children.Add(wrap);
            }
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
            g.Children.Add(new TextBlock { Text = n.ToString(), FontSize = 13, Foreground = Hex("#80FFFFFF"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center });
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
