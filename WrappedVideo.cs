using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace IslandPlayer
{
    /// <summary>
    /// Isabelle Wrapped jako pionowy filmik (1080×1920, ~16 s) na TikToka / Instagram:
    /// animowane plansze - liczby, numer 1 wśród wykonawców (ze zdjęciem), ulubione utwory z okładkami -
    /// z fragmentem Twojego ulubionego utworu w tle. Klatki rysuje WPF, film składa wbudowany w Windows edytor wideo.
    /// </summary>
    public static class WrappedVideo
    {
        public const int W = 1080, H = 1920;
        private const int Fps = 20;
        public const double SceneLen = 6.0;
        public const double Duration = SceneLen * 5;
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };

        public sealed class Data
        {
            public string Audio, Tmp;
            public string Period;
            public double Hours;
            public int Artists, Songs;
            public List<(string artist, int count, ImageSource photo)> TopArtists = new List<(string, int, ImageSource)>();
            public List<(string title, string artist, int count, ImageSource cover)> TopTracks = new List<(string, string, int, ImageSource)>();
            public Color Accent;
        }

        /// <summary>Zbiera statystyki, zdjęcia, okładki i muzykę do filmiku. null = brak historii.</summary>
        public static async Task<Data> LoadAsync(string period)
        {
            DateTime since = period switch
            {
                "week" => DateTime.UtcNow.AddDays(-7),
                "month" => DateTime.UtcNow.AddDays(-30),
                "year" => DateTime.UtcNow.AddDays(-365),
                _ => DateTime.MinValue,
            };
            var items = ListeningHistory.Since(since);
            if (items.Count == 0) return null;
            var d = new Data
            {
                Period = period switch
                {
                    "week" => L.T("Twój tydzień", "Your week"),
                    "month" => L.T("Twój miesiąc", "Your month"),
                    "year" => L.T("Twój rok", "Your year"),
                    _ => L.T("Ty i muzyka", "You and music"),
                },
                Hours = items.Sum(x => x.Sec) / 3600.0,
                Accent = App.Island?.AccentColor ?? Color.FromRgb(255, 92, 160),
            };
            var music = items.Where(x => x.S != "Radio" && x.S != "Podcast").ToList();
            d.Artists = music.Where(x => x.A.Length > 0).Select(x => ListeningHistory.MainArtist(x.A).ToLowerInvariant()).Distinct().Count();
            d.Songs = music.Select(x => (x.T.ToLowerInvariant(), ListeningHistory.MainArtist(x.A).ToLowerInvariant())).Distinct().Count();
            var topA = ListeningHistory.TopArtists(since, 5);
            var topT = music.GroupBy(x => (x.T.ToLowerInvariant(), ListeningHistory.MainArtist(x.A).ToLowerInvariant()))
                            .Select(g => (g.First().T, g.First().A, count: g.Count())).OrderByDescending(x => x.count).Take(5).ToList();

            for (int i = 0; i < topA.Count; i++)
                d.TopArtists.Add((topA[i].artist, topA[i].count, i == 0 ? await ArtistPhoto(topA[i].artist) : null));
            foreach (var t in topT)
                d.TopTracks.Add((t.T, t.A, t.count, await Cover(t.T, t.A)));

            d.Tmp = Path.Combine(Path.GetTempPath(), "isabelle-wrapped-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(d.Tmp);
            d.Audio = await Soundtrack(topT, d.Tmp);
            return d;
        }

        public static void Cleanup(Data d)
        {
            try { if (d?.Tmp != null) Directory.Delete(d.Tmp, true); } catch { }
        }

        /// <summary>Zapisuje filmik jako MP4 (1080×1920) i zwraca ścieżkę. progress: 0..1 z opisem.</summary>
        public static async Task<string> ExportAsync(Data d, Action<double, string> progress)
        {
            string tmp = Path.Combine(d.Tmp, "frames");
            Directory.CreateDirectory(tmp);
            int frames = (int)(Duration * Fps);
            var files = new List<string>(frames);
            for (int f = 0; f < frames; f++)
            {
                double t = (double)f / Fps;
                var bmp = Frame(d, t);
                string path = Path.Combine(tmp, f.ToString("D4") + ".jpg");
                var enc = new JpegBitmapEncoder { QualityLevel = 92 };
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using (var fs = File.Create(path)) enc.Save(fs);
                files.Add(path);
                if (f % 10 == 0)
                {
                    progress(0.6 * f / frames, L.T("Rysuję klatki…", "Drawing frames…"));
                    await Task.Yield();   // okno nie zamarza
                }
            }

            progress(0.62, L.T("Składam film…", "Putting the video together…"));
            var comp = new MediaComposition();
            var clipLen = TimeSpan.FromSeconds(1.0 / Fps);
            for (int i = 0; i < files.Count; i++)
            {
                var sf = await StorageFile.GetFileFromPathAsync(files[i]);
                comp.Clips.Add(await MediaClip.CreateFromImageFileAsync(sf, clipLen));
                if (i % 40 == 0) progress(0.62 + 0.18 * i / files.Count, L.T("Składam film…", "Putting the video together…"));
            }
            var total = TimeSpan.FromSeconds(files.Count / (double)Fps);

            // muzyka w tle: Twój ulubiony utwór (z dysku albo 30-sekundowa próbka z Deezera)
            string audio = d.Audio;
            if (audio != null)
            {
                try
                {
                    var af = await StorageFile.GetFileFromPathAsync(audio);
                    var bg = await BackgroundAudioTrack.CreateFromFileAsync(af);
                    var len = bg.OriginalDuration;
                    var start = len > total + TimeSpan.FromSeconds(40) ? TimeSpan.FromSeconds(len.TotalSeconds * 0.3) : TimeSpan.Zero;
                    bg.TrimTimeFromStart = start;
                    var rest = len - start - total;
                    if (rest > TimeSpan.Zero) bg.TrimTimeFromEnd = rest;
                    comp.BackgroundAudioTracks.Add(bg);
                }
                catch (Exception ex) { Log.Info("wrapped wideo: muzyka - " + ex.Message); }
            }

            progress(0.82, L.T("Zapisuję MP4…", "Saving the MP4…"));
            string outDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Isabelle Wrapped");
            Directory.CreateDirectory(outDir);
            var folder = await StorageFolder.GetFolderFromPathAsync(outDir);
            var outFile = await folder.CreateFileAsync("Isabelle Wrapped " + DateTime.Now.ToString("yyyy-MM-dd") + ".mp4", CreationCollisionOption.GenerateUniqueName);
            var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
            profile.Video.Width = W;
            profile.Video.Height = H;
            profile.Video.FrameRate.Numerator = 30;
            profile.Video.FrameRate.Denominator = 1;
            var result = await comp.RenderToFileAsync(outFile, MediaTrimmingPreference.Precise, profile);
            try { Directory.Delete(tmp, true); } catch { }
            if (result != TranscodeFailureReason.None) throw new InvalidOperationException(L.T("Nie udało się zapisać filmu: ", "Couldn't save the video: ") + result);
            progress(1, L.T("Gotowe!", "Done!"));
            return outFile.Path;
        }

        public static void Reveal(string path)
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true }); } catch { }
        }

        // ================= rysowanie klatki =================
        private static readonly Typeface Bold = new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        private static readonly Typeface Semi = new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        private static double Ease(double x) => 1 - Math.Pow(1 - Math.Clamp(x, 0, 1), 3);

        private static RenderTargetBitmap Frame(Data d, double t)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) Draw(dc, d, t);
            var bmp = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(dv);
            bmp.Freeze();
            return bmp;
        }

        /// <summary>Rysuje klatkę filmiku w chwili t (sekundy) na płótnie 1080×1920.</summary>
        public static void Draw(DrawingContext dc, Data d, double t)
        {
            {
                Background(dc, d, t);
                int scene = Math.Min(4, (int)(t / SceneLen));
                double lt = t - scene * SceneLen;                       // czas w scenie
                double fadeOut = lt > SceneLen - 0.35 && scene < 4 ? (SceneLen - lt) / 0.35 : 1;
                dc.PushOpacity(Math.Clamp(fadeOut, 0, 1));
                switch (scene)
                {
                    case 0: Intro(dc, d, lt); break;
                    case 1: Numbers(dc, d, lt); break;
                    case 2: TopArtist(dc, d, lt); break;
                    case 3: TopTracks(dc, d, lt); break;
                    default: Outro(dc, d, lt); break;
                }
                dc.Pop();
            }
        }

        private static void Background(DrawingContext dc, Data d, double t)
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(12, 12, 16)), null, new Rect(0, 0, W, H));
            var a = d.Accent;
            var c2 = Color.FromRgb((byte)(255 - a.R / 2), (byte)(a.G / 2 + 40), (byte)Math.Min(255, a.B + 90));
            // płynące, rozmyte plamy koloru (jak liquid glass w Isabelle)
            Blob(dc, a, 300 + Math.Sin(t * 0.6) * 160, 420 + Math.Cos(t * 0.5) * 140, 900, 0.75);
            Blob(dc, c2, 820 + Math.Cos(t * 0.45) * 180, 1300 + Math.Sin(t * 0.55) * 200, 1000, 0.6);
            Blob(dc, Color.FromRgb(255, 170, 90), 500 + Math.Sin(t * 0.35 + 2) * 220, 1750 + Math.Cos(t * 0.4) * 120, 700, 0.35);
            dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(40, 0, 0, 0), Color.FromArgb(150, 0, 0, 0), 90), null, new Rect(0, 0, W, H));
        }

        private static void Blob(DrawingContext dc, Color c, double x, double y, double r, double alpha)
        {
            var b = new RadialGradientBrush(Color.FromArgb((byte)(255 * alpha), c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B));
            dc.DrawEllipse(b, null, new Point(x, y), r, r);
        }

        private static void Text(DrawingContext dc, string s, double size, Typeface tf, double x, double y, double opacity = 1, bool center = true, double maxW = 920, Color? color = null)
        {
            var c = color ?? Colors.White;
            var ft = new FormattedText(s ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, size,
                                       new SolidColorBrush(Color.FromArgb((byte)(255 * Math.Clamp(opacity, 0, 1)), c.R, c.G, c.B)), 1.0)
            { MaxTextWidth = maxW, Trimming = TextTrimming.CharacterEllipsis, MaxLineCount = 2, TextAlignment = center ? TextAlignment.Center : TextAlignment.Left };
            dc.DrawText(ft, new Point(center ? x - maxW / 2 : x, y));
        }

        private static void Logo(DrawingContext dc, double y, double opacity)
        {
            // cztery zaokrąglone słupki, drugi różowy (logo Isabelle)
            double[] h = { 46, 70, 56, 36 };
            double x = W / 2 - 4 * 18 / 2.0 - 12;
            for (int i = 0; i < 4; i++)
            {
                var col = i == 1 ? Color.FromArgb((byte)(255 * opacity), 255, 92, 160) : Color.FromArgb((byte)(255 * opacity), 255, 255, 255);
                dc.DrawRoundedRectangle(new SolidColorBrush(col), null, new Rect(x + i * 26, y + (70 - h[i]) / 2, 16, h[i]), 8, 8);
            }
        }

        private static void Intro(DrawingContext dc, Data d, double t)
        {
            double a = Ease(t / 0.8);
            Logo(dc, 640 - (1 - a) * 60, a);
            Text(dc, "Isabelle", 120, Bold, W / 2, 760 + (1 - a) * 80, a);
            Text(dc, "Wrapped", 120, Bold, W / 2, 890 + (1 - Ease((t - 0.2) / 0.8)) * 80, Ease((t - 0.2) / 0.8), color: Color.FromRgb(255, 140, 190));
            Text(dc, d.Period, 52, Semi, W / 2, 1080, Ease((t - 0.7) / 0.7) * 0.85);
        }

        private static void Numbers(DrawingContext dc, Data d, double t)
        {
            double k = Ease(t / 1.6);
            string hours = d.Hours >= 10 ? Math.Round(d.Hours * k).ToString("N0") : (d.Hours * k).ToString("0.0");
            Text(dc, L.T("Słuchałeś muzyki przez", "You listened to music for"), 50, Semi, W / 2, 560, Ease(t / 0.5) * 0.85);
            Text(dc, hours, 260, Bold, W / 2, 640, Ease(t / 0.5));
            Text(dc, L.T("godzin", "hours"), 70, Bold, W / 2, 940, Ease((t - 0.2) / 0.5));
            double b = Ease((t - 1.1) / 0.6);
            Text(dc, Math.Round(d.Artists * b) + L.T(" wykonawców", " artists"), 60, Semi, W / 2, 1180 + (1 - b) * 50, b);
            double c = Ease((t - 1.5) / 0.6);
            Text(dc, Math.Round(d.Songs * c) + L.T(" różnych utworów", " different songs"), 60, Semi, W / 2, 1280 + (1 - c) * 50, c);
        }

        private static void TopArtist(DrawingContext dc, Data d, double t)
        {
            if (d.TopArtists.Count == 0) { Numbers(dc, d, t + 3); return; }
            var (artist, count, photo) = d.TopArtists[0];
            Text(dc, L.T("Twój numer 1", "Your number one"), 56, Semi, W / 2, 380, Ease(t / 0.5) * 0.85, color: Color.FromRgb(255, 140, 190));
            double s = Ease((t - 0.2) / 0.9), r = 330 * (0.6 + 0.4 * s);
            var center = new Point(W / 2, 880);
            dc.PushOpacity(s);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), null, center, r + 18, r + 18);
            if (photo != null)
            {
                dc.PushClip(new EllipseGeometry(center, r, r));
                dc.DrawImage(photo, new Rect(center.X - r, center.Y - r, 2 * r, 2 * r));
                dc.Pop();
            }
            else dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), null, center, r, r);
            dc.Pop();
            double n = Ease((t - 0.8) / 0.6);
            Text(dc, artist, 96, Bold, W / 2, 1290 + (1 - n) * 60, n);
            Text(dc, count + L.T(" odsłuchań", " plays"), 50, Semi, W / 2, 1420 + (1 - n) * 60, n * 0.8);
        }

        private static void TopTracks(DrawingContext dc, Data d, double t)
        {
            Text(dc, L.T("Twoje ulubione utwory", "Your top songs"), 66, Bold, W / 2, 300, Ease(t / 0.5));
            double y = 520;
            for (int i = 0; i < d.TopTracks.Count; i++)
            {
                var (title, artist, count, cover) = d.TopTracks[i];
                double k = Ease((t - 0.3 - i * 0.28) / 0.6);
                double x = 90 + (1 - k) * 160;
                dc.PushOpacity(k);
                Text(dc, (i + 1).ToString(), 64, Bold, x, y + 40, 1, center: false, maxW: 80, color: i == 0 ? Color.FromRgb(255, 140, 190) : (Color?)null);
                var rect = new Rect(x + 90, y, 190, 190);
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), null, rect, 22, 22);
                if (cover != null)
                {
                    dc.PushClip(new RectangleGeometry(rect, 22, 22));
                    dc.DrawImage(cover, rect);
                    dc.Pop();
                }
                Text(dc, title, 52, Bold, x + 320, y + 34, 1, center: false, maxW: 600);
                Text(dc, ListeningHistory.MainArtist(artist) + "  ·  " + count + "×", 40, Semi, x + 320, y + 104, 0.7, center: false, maxW: 600);
                dc.Pop();
                y += 250;
            }
        }

        private static void Outro(DrawingContext dc, Data d, double t)
        {
            double a = Ease(t / 0.6);
            Text(dc, L.T("Twoi wykonawcy", "Your artists"), 66, Bold, W / 2, 420, a);
            double y = 580;
            for (int i = 0; i < d.TopArtists.Count; i++)
            {
                double k = Ease((t - 0.2 - i * 0.18) / 0.5);
                Text(dc, (i + 1) + ".  " + d.TopArtists[i].artist, i == 0 ? 72 : 58, Bold, W / 2, y + (1 - k) * 40, k,
                     color: i == 0 ? Color.FromRgb(255, 140, 190) : (Color?)null);
                y += i == 0 ? 130 : 110;
            }
            double e = Ease((t - 1.4) / 0.7);
            Logo(dc, 1460, e);
            Text(dc, "Isabelle Wrapped", 54, Bold, W / 2, 1560, e);
            Text(dc, L.T("Dynamic Island do muzyki na Windows", "Dynamic Island music player for Windows"), 38, Semi, W / 2, 1640, e * 0.7);
        }

        // ================= obrazki i muzyka =================
        private static async Task<ImageSource> Download(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            try
            {
                var bytes = await Http.GetByteArrayAsync(url);
                var b = new BitmapImage();
                b.BeginInit();
                b.StreamSource = new MemoryStream(bytes);
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.EndInit();
                b.Freeze();
                return b;
            }
            catch { return null; }
        }

        private static async Task<ImageSource> ArtistPhoto(string artist)
        {
            try
            {
                using var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/search/artist?limit=1&q=" + Uri.EscapeDataString(artist)));
                var data = doc.RootElement.GetProperty("data");
                if (data.GetArrayLength() > 0) return await Download(data[0].GetProperty("picture_xl").GetString());
            }
            catch { }
            return null;
        }

        private static LibraryTrack Local(string title, string artist) =>
            LibraryService.Tracks.ToList().FirstOrDefault(x => string.Equals(x.Title, title, StringComparison.CurrentCultureIgnoreCase)
                && string.Equals(ListeningHistory.MainArtist(x.Artist), ListeningHistory.MainArtist(artist), StringComparison.CurrentCultureIgnoreCase));

        private static async Task<ImageSource> Cover(string title, string artist)
        {
            var lt = Local(title, artist);
            if (lt != null && !string.IsNullOrEmpty(lt.CoverPath) && File.Exists(lt.CoverPath))
            {
                try
                {
                    var b = new BitmapImage();
                    b.BeginInit();
                    b.UriSource = new Uri(lt.CoverPath);
                    b.DecodePixelWidth = 400;
                    b.CacheOption = BitmapCacheOption.OnLoad;
                    b.EndInit();
                    b.Freeze();
                    return b;
                }
                catch { }
            }
            try
            {
                string q = "artist:\"" + ListeningHistory.MainArtist(artist) + "\" track:\"" + title + "\"";
                using var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/search?limit=1&q=" + Uri.EscapeDataString(q)));
                var data = doc.RootElement.GetProperty("data");
                if (data.GetArrayLength() > 0) return await Download(data[0].GetProperty("album").GetProperty("cover_big").GetString());
            }
            catch { }
            return null;
        }

        private static async Task<string> Soundtrack(List<(string T, string A, int count)> top, string tmp)
        {
            foreach (var t in top.Take(3))
            {
                var lt = Local(t.T, t.A);
                if (lt != null && File.Exists(lt.Path)) return lt.Path;
            }
            foreach (var t in top.Take(3))
            {
                try
                {
                    string q = "artist:\"" + ListeningHistory.MainArtist(t.A) + "\" track:\"" + t.T + "\"";
                    using var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/search?limit=1&q=" + Uri.EscapeDataString(q)));
                    var data = doc.RootElement.GetProperty("data");
                    if (data.GetArrayLength() == 0) continue;
                    string url = data[0].GetProperty("preview").GetString();
                    if (string.IsNullOrEmpty(url)) continue;
                    string path = Path.Combine(tmp, "music.mp3");
                    File.WriteAllBytes(path, await Http.GetByteArrayAsync(url));
                    return path;
                }
                catch { }
            }
            return null;
        }
    }
}
