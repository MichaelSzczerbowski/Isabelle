using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace IslandPlayer
{
    /// <summary>
    /// Okno „Co nowego” - raz, przy pierwszym uruchomieniu po aktualizacji. Lista zmian pochodzi z opisu
    /// wydania na GitHubie (ten sam tekst, który wpisujesz przy publikacji), a bez internetu - z krótkiej wersji wbudowanej.
    /// </summary>
    public sealed class WhatsNewWindow : Window
    {
        // gdy opisu wydania nie da się pobrać (brak internetu / wydanie jeszcze nieopublikowane)
        private static string Fallback => L.En
            ? "## ✨ What's new\n" +
              "- 📌 **Keep the island open** – one click opens it for good, another click on the island closes it (Settings → Player)\n" +
              "- ✨ **Welcome guide** on first launch, help window (F1) and version history\n" +
              "- 🐞 **Automatic error reports** – one click sends the details\n" +
              "- 🔒 **Privacy** – export or delete all your data; accessibility and battery saver in settings\n" +
              "- 🎚️ **Animated tray icon** – the bars by the clock bounce to the music\n" +
              "- 🔍 **Search** like Spotify – songs, artists, albums, radio and podcasts as you type (Ctrl+F)\n" +
              "- 🔀 **Smart shuffle** – no artist twice in a row, fresh songs first, fitting extras\n" +
              "- 🖼️ **Playlist covers** – a collage of your songs or your own picture\n" +
              "- ✨ **New look** for My music, radio and podcasts – headers, tiles and a Start page everywhere\n" +
              "- 🎶 **Home page** in My music – mixes, songs for right now, forgotten gems, new artists\n" +
              "- 👤 **Artist profile** – follow, discography with albums, your stats, concerts\n" +
              "- 📱 **Wrapped video** plays on its own each month (yearly in January), save or share it\n" +
              "- 🎛️ **Auto-DJ** – tempo-matched transitions, no silence between songs\n" +
              "- 📻 **Song radio** – an endless station of similar music from one song\n" +
              "- 👤 **Artist pages** – photo, bio, popular songs, your albums and similar artists\n" +
              "- 🎚️ **Bass boost, vocal boost and spatial sound** for headphones\n" +
              "- 🎤 **Karaoke mode** – the word being sung lights up in the lyrics\n" +
              "- 📥 Import your **Spotify playlists** and Liked Songs into My music\n" +
              "- 💽 Full-screen **vinyl view** and music **visualizers**\n" +
              "- 🎧 **Last.fm scrobbling** from every player\n" +
              "- ❄️ **Winter theme** with falling snow\n" +
              "- 🔄 In-app updates install reliably"
            : "## ✨ Nowości\n" +
              "- 📌 **Wyspa otwarta na stałe** – jedno kliknięcie ją otwiera, kolejne kliknięcie w wyspę zamyka (Ustawienia → Odtwarzacz)\n" +
              "- ✨ **Przewodnik powitalny** przy pierwszym uruchomieniu, okno pomocy (F1) i historia wersji\n" +
              "- 🐞 **Automatyczne raporty błędów** – jedno kliknięcie wysyła szczegóły\n" +
              "- 🔒 **Prywatność** – eksport i usuwanie danych; dostępność i oszczędzanie baterii w ustawieniach\n" +
              "- 🎚️ **Animowana ikonka** – słupki przy zegarze skaczą w rytm muzyki\n" +
              "- 🔍 **Wyszukiwarka** jak w Spotify – utwory, wykonawcy, albumy, radio i podcasty już podczas pisania (Ctrl+F)\n" +
              "- 🔀 **Inteligentne losowanie** – bez wykonawcy dwa razy pod rząd, świeże utwory najpierw, pasujące dodatki\n" +
              "- 🖼️ **Okładki playlist** – kolaż z utworów albo własny obrazek\n" +
              "- ✨ **Nowy wygląd** Mojej muzyki, radia i podcastów – nagłówki, kafelki i strona Start wszędzie\n" +
              "- 🎶 **Strona główna** w Mojej muzyce – miksy, muzyka na teraz, zapomniane perełki, nowi wykonawcy\n" +
              "- 👤 **Profil wykonawcy** – obserwowanie, dyskografia z albumami, Twoje statystyki, koncerty\n" +
              "- 📱 **Wrapped jako filmik** co miesiąc sam się odtwarza (w styczniu – roczny), z zapisem i udostępnianiem\n" +
              "- 🎛️ **Auto-DJ** – przejścia dopasowane do tempa, bez ciszy między utworami\n" +
              "- 📻 **Radio z utworu** – niekończąca się stacja podobnej muzyki z jednego utworu\n" +
              "- 👤 **Strony wykonawców** – zdjęcie, opis, popularne utwory, Twoje albumy i podobni\n" +
              "- 🎚️ **Wzmocnienie basu i wokalu, dźwięk przestrzenny** do słuchawek\n" +
              "- 🎤 **Tryb karaoke** – w tekście świeci słowo, które jest właśnie śpiewane\n" +
              "- 📥 Import **playlist ze Spotify** i polubionych do Mojej muzyki\n" +
              "- 💽 **Płyta winylowa** i **wizualizacje** na pełnym ekranie\n" +
              "- 🎧 **Scrobbling do Last.fm** ze wszystkich odtwarzaczy\n" +
              "- ❄️ **Motyw zimowy** z padającym śniegiem\n" +
              "- 🔄 Aktualizacje z programu instalują się niezawodnie";

        /// <summary>Wołane po starcie: pokazuje okno, jeśli wersja jest nowsza niż ostatnio widziana.</summary>
        public static bool ShowIfUpdated()
        {
            var c = App.Config;
            string current = UpdateService.Current.ToString(3);
            string seen = c.LastSeenVersion ?? "";
            c.LastSeenVersion = current;
            c.Save();
            // świeża instalacja - nic nie pokazujemy (nie ma „co nowego”, wszystko jest nowe)
            if (seen.Length == 0 || !Version.TryParse(seen, out var old) || old >= UpdateService.Current) return false;
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            t.Tick += (s, e) => { t.Stop(); new WhatsNewWindow().Show(); };
            t.Start();
            return true;
        }

        /// <summary>Z ustawień: „Co nowego w tej wersji”.</summary>
        public static void ShowNow() => new WhatsNewWindow().Show();

        /// <summary>Historia wszystkich wersji (opisy wydań z GitHuba).</summary>
        public static void ShowHistory() => new WhatsNewWindow(history: true).Show();

        private readonly bool _history;

        private readonly StackPanel _content = new StackPanel();

        private WhatsNewWindow(bool history = false)
        {
            _history = history;
            Title = L.T("Isabelle – co nowego", "Isabelle – what's new");
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Height;
            Width = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
            Foreground = Brushes.White;
            ShowActivated = true;
            // ostry tekst: zaokrąglanie do pikseli i tryb „Display”. Cień jest osobną warstwą pod kartą -
            // efekt cienia na samej karcie zamieniał całą zawartość (z tekstem) w rozmytą bitmapę.
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);

            var outer = new Grid();
            outer.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(24), Background = Brushes.Black, Opacity = 0.5, Margin = new Thickness(22, 26, 22, 12),
                Effect = new BlurEffect { Radius = 24 }, IsHitTestVisible = false,
            });
            var card = new Border
            {
                CornerRadius = new CornerRadius(24), BorderBrush = B("#2EFFFFFF"), BorderThickness = new Thickness(1), Margin = new Thickness(18),
            };
            outer.Children.Add(card);
            var inner = new Grid();
            var clip = new RectangleGeometry { RadiusX = 23, RadiusY = 23 };
            inner.Clip = clip;
            inner.SizeChanged += (s, e) => clip.Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height);
            // to samo „płynne szkło” co w Mojej muzyce - w kolorach Isabelle
            var glass = new GlassBackground();
            glass.SetColors(null, Color.FromRgb(255, 92, 160));
            inner.Children.Add(glass);
            card.Child = inner;
            Content = outer;

            var sp = new StackPanel { Margin = new Thickness(28, 24, 28, 22) };
            inner.Children.Add(sp);

            var head = new Grid { Background = Brushes.Transparent };
            head.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            var titles = new StackPanel();
            titles.Children.Add(new TextBlock { Text = history ? "Isabelle" : L.T("Co nowego", "What's new"), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = B("#B3FFFFFF") });
            titles.Children.Add(new TextBlock { Text = history ? L.T("Historia wersji", "Version history") : "Isabelle " + UpdateService.Current.ToString(3), FontSize = 26, FontWeight = FontWeights.Bold });
            head.Children.Add(titles);
            sp.Children.Add(head);

            // bez paska przewijania – przewija się kółkiem myszy, a dół listy delikatnie się rozmywa
            _content.Margin = new Thickness(0, 0, 0, 26);
            var scroll = new ScrollViewer
            {
                MaxHeight = 430, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, PanningMode = PanningMode.VerticalOnly,
                Margin = new Thickness(0, 14, 0, 0), Content = _content
            };
            var fade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0));
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0.9));
            fade.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
            fade.Freeze();
            scroll.OpacityMask = fade;
            sp.Children.Add(scroll);
            _content.Children.Add(new TextBlock { Text = L.T("Wczytuję listę zmian…", "Loading the changelog…"), Foreground = B("#99FFFFFF"), FontSize = 13 });

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            buttons.Children.Add(Button(L.T("Na GitHubie", "On GitHub"), false, () =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/MichaelSzczerbowski/Isabelle/releases/tag/v" + UpdateService.Current.ToString(3)) { UseShellExecute = true }); }
                catch { }
            }));
            buttons.Children.Add(Button(L.T("Super!", "Great!"), true, Close));
            sp.Children.Add(buttons);

            KeyDown += (s, e) => { if (e.Key == Key.Escape || e.Key == Key.Enter) Close(); };
            Loaded += async (s, e) => Render((history ? await LoadHistory() : await LoadNotes()) ?? Fallback);
        }

        /// <summary>Opisy ostatnich wydań jako jeden tekst: „## 1.8.0 · 11 grudnia 2026” + lista zmian.</summary>
        private static async Task<string> LoadHistory()
        {
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("Isabelle/" + UpdateService.Current.ToString(3));
                string json = await http.GetStringAsync("https://api.github.com/repos/MichaelSzczerbowski/Isabelle/releases?per_page=20");
                using var doc = JsonDocument.Parse(json);
                var sb = new System.Text.StringBuilder();
                var culture = L.En ? new System.Globalization.CultureInfo("en-US") : new System.Globalization.CultureInfo("pl-PL");
                foreach (var r in doc.RootElement.EnumerateArray())
                {
                    if (r.TryGetProperty("draft", out var d) && d.GetBoolean()) continue;
                    string tag = (r.GetProperty("tag_name").GetString() ?? "").TrimStart('v', 'V');
                    string date = r.TryGetProperty("published_at", out var pa) && DateTime.TryParse(pa.GetString(), out var dt) ? " · " + dt.ToString("d MMMM yyyy", culture) : "";
                    bool pre = r.TryGetProperty("prerelease", out var p) && p.GetBoolean();
                    sb.Append("## ").Append(tag).Append(pre ? " (beta)" : "").Append(date).Append('\n');
                    string body = r.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
                    // nagłówki z opisu wydania spłaszczamy, żeby wersje były jedynymi nagłówkami
                    foreach (var line in body.Replace("\r", "").Split('\n'))
                        sb.Append(line.TrimStart().StartsWith("#") ? "- **" + line.TrimStart('#', ' ') + "**" : line).Append('\n');
                    sb.Append('\n');
                }
                return sb.Length == 0 ? null : sb.ToString();
            }
            catch { return null; }
        }

        private static async Task<string> LoadNotes()
        {
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("Isabelle/" + UpdateService.Current.ToString(3));
                string json = await http.GetStringAsync("https://api.github.com/repos/MichaelSzczerbowski/Isabelle/releases/tags/v" + UpdateService.Current.ToString(3));
                using var doc = JsonDocument.Parse(json);
                string body = doc.RootElement.TryGetProperty("body", out var b) ? b.GetString() : null;
                return string.IsNullOrWhiteSpace(body) ? null : body;
            }
            catch { return null; }
        }

        /// <summary>Prosty Markdown z opisu wydania: nagłówki „##”, punkty „-”, pogrubienia **…**, wcięte drugie linie.</summary>
        private void Render(string md)
        {
            _content.Children.Clear();
            TextBlock lastBullet = null;
            foreach (var raw in md.Replace("\r", "").Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.Trim().Length == 0) { lastBullet = null; continue; }
                if (line.StartsWith("#"))
                {
                    var (hicon, htext) = TakeIcon(line.TrimStart('#', ' '));
                    var hp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, _content.Children.Count == 0 ? 0 : 16, 0, 8) };
                    if (hicon != null) hp.Children.Add(Icon(hicon, 18, Color.FromRgb(255, 140, 190), new Thickness(0, 0, 8, 0)));
                    hp.Children.Add(new TextBlock { Text = htext, FontSize = 15.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
                    _content.Children.Add(hp);
                    lastBullet = null;
                    continue;
                }
                bool bullet = line.TrimStart().StartsWith("- ") || line.TrimStart().StartsWith("* ");
                bool indented = !bullet && raw.StartsWith("  ") && lastBullet != null;
                if (indented)
                {
                    // druga linia punktu (np. tłumaczenie) - mniejsza i przygaszona
                    lastBullet.Inlines.Add(new LineBreak());
                    var run = new Span { Foreground = B("#99FFFFFF"), FontSize = 12.5 };
                    AddFormatted(run.Inlines, line.Trim());
                    lastBullet.Inlines.Add(run);
                    continue;
                }
                var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                string body = bullet ? line.TrimStart().Substring(2) : line.Trim();
                var (icon, rest) = TakeIcon(body);
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(bullet ? (icon != null ? 30 : 16) : 0) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (bullet && icon != null)
                {
                    // własna ikonka w kółku zamiast emoji (emoji w Windows są płaskie, a niektórych w ogóle brak)
                    var badge = new Border
                    {
                        Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = B("#26FFFFFF"),
                        VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, -1, 0, 0),
                        Child = Icon(icon, 13, Colors.White, new Thickness(0)),
                    };
                    row.Children.Add(badge);
                }
                else if (bullet) row.Children.Add(new TextBlock { Text = "•", FontSize = 14, Foreground = B("#99FFFFFF") });
                var tb = new TextBlock { FontSize = 14, TextWrapping = TextWrapping.Wrap, LineHeight = 20 };
                AddFormatted(tb.Inlines, rest);
                Grid.SetColumn(tb, 1);
                row.Children.Add(tb);
                _content.Children.Add(row);
                lastBullet = bullet ? tb : null;
            }
        }

        // ================= ikonki (narysowane wektorowo, 24×24, linie) =================
        private static readonly Dictionary<string, string> Icons = new Dictionary<string, string>
        {
            ["sparkle"] = "M12,3 L13.9,9.6 L20.5,11.5 L13.9,13.4 L12,20 L10.1,13.4 L3.5,11.5 L10.1,9.6 Z M19,2.5 V6.5 M17,4.5 H21",
            ["note"] = "M9,18 V5 L20,3 V16 M9,18 A3,3 0 1 1 3,18 A3,3 0 1 1 9,18 M20,16 A3,3 0 1 1 14,16 A3,3 0 1 1 20,16",
            ["radio"] = "M3,9 H21 V20 H3 Z M7,3 L17,8.5 M14,14.5 A2,2 0 1 0 18,14.5 A2,2 0 1 0 14,14.5 M6,13 H11 M6,16.5 H11",
            ["heart"] = "M12,20 C12,20 3,14.5 3,8.5 A4.5,4.5 0 0 1 12,6.5 A4.5,4.5 0 0 1 21,8.5 C21,14.5 12,20 12,20 Z",
            ["window"] = "M3,5 H21 V19 H3 Z M3,9 H21 M6,7 H6.5 M9,7 H9.5",
            ["bug"] = "M8,9 H16 V14 A4,4 0 0 1 8,14 Z M9,9 A3,3 0 0 1 15,9 M12,11 V18 M4,11 L8,12 M20,11 L16,12 M4,15.5 H8 M20,15.5 H16 M5,20.5 L8.6,17.5 M19,20.5 L15.4,17.5",
            ["mic"] = "M9,5 A3,3 0 0 1 15,5 V11 A3,3 0 0 1 9,11 Z M5,10.5 A7,7 0 0 0 19,10.5 M12,17.5 V21 M8.5,21 H15.5",
            ["import"] = "M12,3 V15 M7,10 L12,15 L17,10 M4,16.5 V20 H20 V16.5",
            ["vinyl"] = "M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 Z M12,9.5 A2.5,2.5 0 1 0 12,14.5 A2.5,2.5 0 1 0 12,9.5 Z M6.5,9 A6,6 0 0 1 9,6.5",
            ["headphones"] = "M4,16 V12 A8,8 0 0 1 20,12 V16 M4,14 H7.5 V20 H4 Z M16.5,14 H20 V20 H16.5 Z",
            ["snow"] = "M12,2 V22 M3.3,7 L20.7,17 M3.3,17 L20.7,7 M9,3.8 L12,6 L15,3.8 M9,20.2 L12,18 L15,20.2 M3.6,11 L6.8,12 L5.5,15 M20.4,11 L17.2,12 L18.5,15",
            ["refresh"] = "M20,11 A8,8 0 0 0 5.6,6.6 L4,8.2 M4,3.5 V8.2 H8.7 M4,13 A8,8 0 0 0 18.4,17.4 L20,15.8 M20,20.5 V15.8 H15.3",
            ["wrench"] = "M14.7,6.3 A4,4 0 0 0 9.3,11.7 L3.5,17.5 A1.8,1.8 0 0 0 6.5,20.5 L12.3,14.7 A4,4 0 0 0 17.7,9.3 L15,12 L12,9 Z",
            ["phone"] = "M7,2.5 H17 V21.5 H7 Z M10.5,18.5 H13.5",
            ["plane"] = "M10.5,21 L12,15 L4,12.5 V10.5 L12,11 L12,4.5 A1.5,1.5 0 0 1 15,4.5 L15,11 L21,10.5 V12.5 L15,15 L16.5,21 Z",
            ["search"] = "M11,4 A7,7 0 1 0 11,18 A7,7 0 1 0 11,4 Z M16.2,16.2 L21,21",
            ["sliders"] = "M5,21 V14 M5,10 V3 M12,21 V12 M12,8 V3 M19,21 V16 M19,12 V3 M2,14 H8 M9,8 H15 M16,16 H22",
            ["party"] = "M3,21 L8.5,7.5 L16.5,15.5 Z M14,3.5 L14.6,6 M20.5,3.5 L18.2,5.8 M20.5,10 L18,10.6 M15.5,8.5 L20,4",
            ["chart"] = "M4,20.5 H20 M7,17 V11 M12,17 V5 M17,17 V13",
            ["tv"] = "M3,6 H21 V18 H3 Z M8.5,21.5 H15.5",
            ["chat"] = "M4,5 H20 V16 H11 L6,20 V16 H4 Z",
            ["folder"] = "M3,6 H10 L12,8.5 H21 V19 H3 Z",
            ["image"] = "M3,5 H21 V19 H3 Z M3,16 L9,11 L14,15.5 L17,13 L21,16.5 M15.5,8.5 A1.2,1.2 0 1 0 15.5,8.49",
            ["infinity"] = "M12,12 C9,8 4,8 4,12 C4,16 9,16 12,12 C15,8 20,8 20,12 C20,16 15,16 12,12 Z",
            ["shuffle"] = "M3,7 H7 L15,17 H21 M3,17 H7 L9.5,14 M14.5,10 L15,7 H21 M18,4 L21,7 L18,10 M18,14 L21,17 L18,20",
            ["game"] = "M6,8 H18 A4,4 0 0 1 18,16 H6 A4,4 0 0 1 6,8 Z M7,12 H10 M8.5,10.5 V13.5 M15,11.5 H15.5 M17,13 H17.5",
            ["lock"] = "M5,11 H19 V21 H5 Z M8,11 V7.5 A4,4 0 0 1 16,7.5 V11",
            ["artist"] = "M12,3 A4,4 0 1 0 12,11 A4,4 0 1 0 12,3 Z M4,21 C4,16.5 7.6,14 12,14 C16.4,14 20,16.5 20,21",
            ["pin"] = "M9,3 H15 L14,9 L18,13 H6 L10,9 Z M12,13 V21",
            ["globe"] = "M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 Z M3,12 H21 M12,3 C8.5,7 8.5,17 12,21 C15.5,17 15.5,7 12,3",
        };

        private static readonly Dictionary<string, string> EmojiToIcon = new Dictionary<string, string>
        {
            ["✨"] = "sparkle", ["🆕"] = "sparkle", ["🧹"] = "sparkle", ["⭐"] = "sparkle", ["🌟"] = "sparkle",
            ["🎵"] = "note", ["🎶"] = "note", ["📻"] = "radio", ["❤"] = "heart", ["💖"] = "heart", ["♥"] = "heart",
            ["🫧"] = "window", ["🪟"] = "window", ["🐞"] = "bug", ["🐛"] = "bug", ["🎤"] = "mic", ["🎙"] = "mic",
            ["📥"] = "import", ["⬇"] = "import", ["💽"] = "vinyl", ["💿"] = "vinyl", ["📀"] = "vinyl", ["🎧"] = "headphones",
            ["👤"] = "artist", ["🧑"] = "artist", ["❄"] = "snow", ["☃"] = "snow", ["🎄"] = "snow", ["🔄"] = "refresh", ["🔁"] = "refresh", ["🔧"] = "wrench", ["🛠"] = "wrench",
            ["📱"] = "phone", ["✈"] = "plane", ["🔎"] = "search", ["🔍"] = "search", ["🎚"] = "sliders", ["🎛"] = "sliders",
            ["🎉"] = "party", ["🥳"] = "party", ["📊"] = "chart", ["🎬"] = "tv", ["📈"] = "chart", ["📺"] = "tv", ["💬"] = "chat", ["📂"] = "folder", ["📁"] = "folder",
            ["🖼"] = "image", ["🌈"] = "image", ["♾"] = "infinity", ["🔀"] = "shuffle", ["🎮"] = "game", ["🔒"] = "lock", ["🌍"] = "globe", ["📌"] = "pin", ["📍"] = "pin", ["👋"] = "sparkle", ["🧊"] = "snow", ["🌐"] = "globe",
        };

        private static readonly Regex LeadingEmoji = new Regex(@"^((?:[\u2190-\u2BFF\u3030\u303D\u3297\u3299]|[\uD83C-\uDBFF][\uDC00-\uDFFF])[\uFE0F\u200D]*)+\s*", RegexOptions.Compiled);

        /// <summary>Emoji na początku tekstu → nasza ikonka (albo nic, jeśli takiej nie mamy - bez „pustych kwadracików”).</summary>
        private static (string icon, string rest) TakeIcon(string text)
        {
            var m = LeadingEmoji.Match(text ?? "");
            if (!m.Success || m.Length == 0) return (null, text);
            string emoji = m.Value.Trim().Replace("\uFE0F", "").Replace("\u200D", "");
            string icon = null;
            foreach (var kv in EmojiToIcon)
                if (emoji.StartsWith(kv.Key, StringComparison.Ordinal)) { icon = kv.Value; break; }
            return (icon, text.Substring(m.Length));
        }

        private static FrameworkElement Icon(string name, double size, Color color, Thickness margin)
        {
            // rysujemy w polu 24×24 i skalujemy całość - linie zawsze w proporcji, ostre na każdym ekranie
            var path = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(Icons[name]), Stroke = new SolidColorBrush(color), StrokeThickness = 2,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
            };
            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(path);
            return new Viewbox { Width = size, Height = size, Margin = margin, VerticalAlignment = VerticalAlignment.Center, Child = canvas };
        }

        private static void AddFormatted(InlineCollection inlines, string text)
        {
            text = text.Replace("`", "");
            var parts = Regex.Split(text, @"(\*\*[^*]+\*\*)");
            foreach (var p in parts)
            {
                if (p.Length == 0) continue;
                if (p.StartsWith("**") && p.EndsWith("**") && p.Length > 4) inlines.Add(new Run(p.Substring(2, p.Length - 4)) { FontWeight = FontWeights.SemiBold });
                else inlines.Add(new Run(p));
            }
        }

        private static Border Button(string text, bool primary, Action click)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(18), Height = 36, Padding = new Thickness(20, 0, 20, 0), Margin = new Thickness(8, 0, 0, 0), Cursor = Cursors.Hand,
                Background = primary ? Brushes.White : B("#22FFFFFF"),
                Child = new TextBlock
                {
                    Text = text, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = primary ? Brushes.Black : Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, LineHeight = 15, Margin = new Thickness(0, 1, 0, 0),
                },
            };
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => click();
            return b;
        }

        private static SolidColorBrush B(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
    }
}
