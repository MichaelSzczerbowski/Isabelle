using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace IslandPlayer
{
    /// <summary>
    /// Obrazki (okładki, zdjęcia wykonawców, logo stacji) wczytywane i dekodowane w tle, a nie w wątku okna -
    /// dzięki temu przewijanie i wpisywanie w wyszukiwarce nie przycina. Gotowe obrazki zostają w pamięci podręcznej.
    /// </summary>
    public static class ImageCache
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        private static readonly Dictionary<string, ImageSource> Cache = new Dictionary<string, ImageSource>();
        private static readonly Dictionary<string, Task<ImageSource>> Pending = new Dictionary<string, Task<ImageSource>>();

        /// <summary>Wczytuje obrazek (adres http albo plik) i podaje go do apply w wątku okna. Z pamięci - od razu.</summary>
        public static async void Load(string src, int width, Action<ImageSource> apply)
        {
            if (string.IsNullOrEmpty(src) || apply == null) return;
            string key = src + "|" + width;
            if (Cache.TryGetValue(key, out var hit)) { apply(hit); return; }
            if (!Pending.TryGetValue(key, out var task))
            {
                task = Task.Run(() => Decode(src, width));
                Pending[key] = task;
            }
            ImageSource img = null;
            try { img = await task; } catch { }
            Pending.Remove(key);
            if (img == null) return;
            if (Cache.Count > 400) Cache.Clear();
            Cache[key] = img;
            apply(img);
        }

        private static async Task<ImageSource> Decode(string src, int width)
        {
            byte[] bytes = src.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? await Http.GetByteArrayAsync(src)
                : File.Exists(src) ? await File.ReadAllBytesAsync(src) : null;
            if (bytes == null || bytes.Length == 0) return null;
            var b = new BitmapImage();
            b.BeginInit();
            b.StreamSource = new MemoryStream(bytes);
            if (width > 0) b.DecodePixelWidth = width;
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.EndInit();
            b.Freeze();
            return b;
        }
    }
}
