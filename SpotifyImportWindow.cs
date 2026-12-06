using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace IslandPlayer
{
    /// <summary>
    /// Import playlist ze Spotify do Mojej muzyki: wybierasz playlistę, a Isabelle tworzy lokalną playlistę
    /// z tych utworów, które masz na dysku (dopasowanie po tytule i wykonawcy).
    /// </summary>
    public sealed class SpotifyImportWindow : Window
    {
        private readonly StackPanel _list = new StackPanel();
        private readonly TextBlock _status = new TextBlock();
        private bool _busy;

        public static void Open(Window owner)
        {
            if (!SpotifyService.Connected)
            {
                MessageBox.Show(owner, L.T("Najpierw połącz Spotify w Ustawieniach → Połączenia.", "Connect Spotify first in Settings → Connections."), "Isabelle");
                return;
            }
            new SpotifyImportWindow { Owner = owner }.Show();
        }

        private SpotifyImportWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Width = 460;
            Height = 560;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
            Foreground = Brushes.White;

            var card = new Border
            {
                CornerRadius = new CornerRadius(22), Background = Hex("#F21A1A20"), BorderBrush = Hex("#2EFFFFFF"),
                BorderThickness = new Thickness(1), Padding = new Thickness(22, 18, 22, 18), Margin = new Thickness(18),
                Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 8, Opacity = 0.5, Direction = 270 },
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var head = new Grid();
            var htxt = new StackPanel();
            htxt.Children.Add(new TextBlock { Text = L.T("Import ze Spotify", "Import from Spotify"), FontSize = 18, FontWeight = FontWeights.Bold });
            htxt.Children.Add(new TextBlock
            {
                Text = L.T("Kliknij playlistę – trafią do niej utwory, które masz na dysku.", "Click a playlist – the songs you have on disk go into it."),
                FontSize = 12, Foreground = Hex("#99FFFFFF"), Margin = new Thickness(0, 3, 0, 12), TextWrapping = TextWrapping.Wrap,
            });
            head.Children.Add(htxt);
            var close = new TextBlock { Text = "✕", FontSize = 15, Foreground = Hex("#99FFFFFF"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Cursor = Cursors.Hand, Padding = new Thickness(6, 0, 0, 6) };
            close.MouseLeftButtonDown += (s, e) => { e.Handled = true; Close(); };
            head.Children.Add(close);
            grid.Children.Add(head);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _list };
            Grid.SetRow(scroll, 1);
            grid.Children.Add(scroll);

            _status.FontSize = 12;
            _status.Foreground = Hex("#B3FFFFFF");
            _status.TextWrapping = TextWrapping.Wrap;
            _status.Margin = new Thickness(0, 10, 0, 0);
            Grid.SetRow(_status, 2);
            grid.Children.Add(_status);

            card.Child = grid;
            Content = card;
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { } };
            Deactivated += (s, e) => { if (!_busy && IsLoaded) Close(); };   // klik poza okno zamyka (jak inne okna Isabelle)
            Loaded += async (s, e) => await LoadAsync();
        }

        private async System.Threading.Tasks.Task LoadAsync()
        {
            _status.Text = L.T("Wczytuję Twoje playlisty…", "Loading your playlists…");
            var pls = await SpotifyService.MyPlaylistsAsync();
            _list.Children.Clear();
            if (pls == null)
            {
                if (SpotifyService.NeedsReconnect)
                {
                    _status.Text = L.T("Spotify potrzebuje nowego pozwolenia (dostęp do playlist). Połącz ponownie:", "Spotify needs a new permission (playlist access). Reconnect:");
                    _list.Children.Add(Button(L.T("Połącz Spotify ponownie", "Reconnect Spotify"), async () =>
                    {
                        _busy = true;
                        string err = await SpotifyService.ConnectAsync();
                        _busy = false;
                        Activate();
                        if (err != null) _status.Text = err;
                        else await LoadAsync();
                    }));
                }
                else _status.Text = L.T("Spotify nie odpowiada: ", "Spotify isn't responding: ") + SpotifyService.LastError;
                return;
            }
            _status.Text = L.T($"Twoja biblioteka: {LibraryService.Tracks.Count} utworów.", $"Your library: {LibraryService.Tracks.Count} songs.");
            foreach (var pl in pls) _list.Children.Add(Row(pl));
        }

        private FrameworkElement Row(SpotifyService.SpotifyPlaylist pl)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 6), Background = Hex("#0FFFFFFF"), Cursor = Cursors.Hand };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var border = new Border { CornerRadius = new CornerRadius(12), Child = row, Margin = new Thickness(0, 0, 0, 6), ClipToBounds = true };
            row.Margin = new Thickness(0);
            var art = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(8), Margin = new Thickness(8, 7, 4, 7), Background = Hex(pl.Id == "liked" ? "#5038D0" : "#2A2A30") };
            if (!string.IsNullOrEmpty(pl.Art))
            {
                try { art.Background = new ImageBrush(new BitmapImage(new Uri(pl.Art))) { Stretch = Stretch.UniformToFill }; } catch { }
            }
            else if (pl.Id == "liked") art.Child = new TextBlock { Text = "♥", FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(art);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
            txt.Children.Add(new TextBlock { Text = pl.Name, FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            if (pl.Count > 0) txt.Children.Add(new TextBlock { Text = pl.Count + L.T(" utworów", " songs"), FontSize = 11.5, Foreground = Hex("#80FFFFFF") });
            Grid.SetColumn(txt, 1);
            row.Children.Add(txt);
            var result = new TextBlock { FontSize = 12, Foreground = Hex("#1ED760"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            Grid.SetColumn(result, 2);
            row.Children.Add(result);
            border.MouseEnter += (s, e) => row.Background = Hex("#1FFFFFFF");
            border.MouseLeave += (s, e) => row.Background = Hex("#0FFFFFFF");
            border.MouseLeftButtonDown += (s, e) => e.Handled = true;
            border.MouseLeftButtonUp += async (s, e) =>
            {
                if (_busy) return;
                _busy = true;
                result.Foreground = Hex("#B3FFFFFF");
                result.Text = L.T("importuję…", "importing…");
                try { result.Text = await Import(pl); result.Foreground = Hex("#1ED760"); }
                catch (Exception ex) { Log.Error(ex); result.Text = L.T("błąd", "error"); }
                _busy = false;
            };
            return border;
        }

        private static async System.Threading.Tasks.Task<string> Import(SpotifyService.SpotifyPlaylist pl)
        {
            var tracks = await SpotifyService.PlaylistTracksAsync(pl.Id);
            if (tracks == null) return L.T("nie udało się", "failed");
            // indeks biblioteki: tytuł+wykonawca, a zapasowo sam tytuł
            var byBoth = new Dictionary<string, string>();
            var byTitle = new Dictionary<string, List<LibraryTrack>>();
            foreach (var t in LibraryService.Tracks.ToList())
            {
                string nt = Norm(t.Title), na = Norm(MainArtist(t.Artist));
                if (nt.Length == 0) continue;
                byBoth.TryAdd(nt + "|" + na, t.Path);
                if (!byTitle.TryGetValue(nt, out var l)) byTitle[nt] = l = new List<LibraryTrack>();
                l.Add(t);
            }
            var paths = new List<string>();
            foreach (var (title, artist) in tracks)
            {
                string nt = Norm(title), na = Norm(MainArtist(artist));
                if (byBoth.TryGetValue(nt + "|" + na, out var p)) { paths.Add(p); continue; }
                if (byTitle.TryGetValue(nt, out var cands))
                {
                    // ten sam tytuł - wykonawca pasuje choć częściowo (np. „Artist feat. X”)
                    var m = cands.FirstOrDefault(c => na.Length > 0 && (Norm(c.Artist).Contains(na) || na.Contains(Norm(MainArtist(c.Artist)))));
                    if (m != null) paths.Add(m.Path);
                }
            }
            paths = paths.Distinct().ToList();
            if (paths.Count == 0) return L.T($"0 z {tracks.Count} – nie masz ich na dysku", $"0 of {tracks.Count} – not on your disk");
            if (pl.Id == "liked")
            {
                foreach (var p in paths) if (!PlaylistStore.IsLiked(p)) PlaylistStore.ToggleLike(p);
            }
            else
            {
                string name = pl.Name;
                if (PlaylistStore.Playlists.Any(x => x.Name == name)) name += " (Spotify)";
                PlaylistStore.Create(name, paths);
            }
            return $"✓ {paths.Count} / {tracks.Count}";
        }

        private static string MainArtist(string a) => Regex.Split(a ?? "", @",|&| x |;|\s+(feat\.?|ft\.?|featuring)\s+", RegexOptions.IgnoreCase)[0];

        private static string Norm(string s)
        {
            s = (s ?? "").ToLowerInvariant();
            s = Regex.Replace(s, @"\s*[\(\[].*?[\)\]]", "");                  // (Remastered 2011), [Live]
            s = Regex.Replace(s, @"\s+-\s+.*$", "");                            // - Radio Edit
            s = Regex.Replace(s, @"\s+(feat\.?|ft\.?|featuring)\s+.*$", "");
            s = s.Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder();
            foreach (char c in s)
            {
                var cat = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);
                if (cat == System.Globalization.UnicodeCategory.NonSpacingMark) continue;   // ą → a, é → e
                if (char.IsLetterOrDigit(c)) sb.Append(c == 'ł' ? 'l' : c);
            }
            return sb.ToString();
        }

        private static Border Button(string text, Action click)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(16), Height = 34, Padding = new Thickness(16, 0, 16, 0), Margin = new Thickness(0, 6, 0, 0),
                Background = Brushes.White, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black, VerticalAlignment = VerticalAlignment.Center },
            };
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => click();
            return b;
        }

        private static SolidColorBrush Hex(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
    }
}
