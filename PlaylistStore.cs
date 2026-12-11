using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace IslandPlayer
{
    public sealed class Playlist
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "";
        public List<string> Paths { get; set; } = new List<string>();
        public DateTime Created { get; set; } = DateTime.UtcNow;
        /// <summary>Własna okładka (plik w folderze Isabelle); pusto = kolaż z okładek utworów.</summary>
        public string Cover { get; set; } = "";
    }

    /// <summary>
    /// polubione utwory i playlisty biblioteki (ścieżki plików), zapisane w playlists.json.
    /// </summary>
    public static class PlaylistStore
    {
        private sealed class Data
        {
            public List<string> Liked { get; set; } = new List<string>();
            public List<Playlist> Playlists { get; set; } = new List<Playlist>();
        }

        private static Data _data;
        private static HashSet<string> _liked;
        private static string FilePath => Path.Combine(Settings.Folder, "playlists.json");

        /// <summary>Coś się zmieniło (polubienie, playlisty) - do odświeżenia widoków.</summary>
        public static event Action Changed;

        private static void Ensure()
        {
            if (_data != null) return;
            try
            {
                if (File.Exists(FilePath)) _data = JsonSerializer.Deserialize<Data>(File.ReadAllText(FilePath));
            }
            catch (Exception ex) { Log.Error(ex); }
            _data ??= new Data();
            _data.Liked ??= new List<string>();
            _data.Playlists ??= new List<Playlist>();
            _liked = new HashSet<string>(_data.Liked, StringComparer.OrdinalIgnoreCase);
        }

        private static void Save()
        {
            try
            {
                _data.Liked = _liked.ToList();
                File.WriteAllText(FilePath, JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex) { Log.Error(ex); }
            Changed?.Invoke();
        }

        // ---- polubione ----
        public static bool IsLiked(string path) { Ensure(); return path != null && _liked.Contains(path); }
        public static int LikedCount { get { Ensure(); return _liked.Count; } }

        public static void ToggleLike(string path)
        {
            Ensure();
            if (string.IsNullOrEmpty(path)) return;
            if (!_liked.Remove(path)) _liked.Add(path);
            Save();
        }

        // ---- playlisty ----
        public static IReadOnlyList<Playlist> Playlists { get { Ensure(); return _data.Playlists; } }

        public static bool InAnyPlaylist(string path)
        {
            Ensure();
            return path != null && _data.Playlists.Any(p => p.Paths.Contains(path, StringComparer.OrdinalIgnoreCase));
        }

        public static Playlist Find(string id) { Ensure(); return _data.Playlists.FirstOrDefault(p => p.Id == id); }

        public static Playlist Create(string name, IEnumerable<string> paths = null)
        {
            Ensure();
            var p = new Playlist { Name = string.IsNullOrWhiteSpace(name) ? L.T("Nowa playlista", "New playlist") : name.Trim() };
            if (paths != null) p.Paths.AddRange(paths.Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase));
            _data.Playlists.Add(p);
            Save();
            return p;
        }

        public static void Rename(string id, string name)
        {
            var p = Find(id);
            if (p == null || string.IsNullOrWhiteSpace(name)) return;
            p.Name = name.Trim();
            Save();
        }

        /// <summary>Ustawia własną okładkę: obrazek kopiowany (przycięty do kwadratu 600×600) do folderu Isabelle. null = kolaż.</summary>
        public static void SetCover(string id, string imagePath)
        {
            var p = Find(id);
            if (p == null) return;
            string dir = System.IO.Path.Combine(Settings.Folder, "covers");
            if (!string.IsNullOrEmpty(p.Cover)) { try { System.IO.File.Delete(p.Cover); } catch { } }
            p.Cover = "";
            if (!string.IsNullOrEmpty(imagePath))
            {
                try
                {
                    System.IO.Directory.CreateDirectory(dir);
                    var src = new System.Windows.Media.Imaging.BitmapImage();
                    src.BeginInit();
                    src.UriSource = new Uri(imagePath);
                    src.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    src.EndInit();
                    int side = Math.Min(src.PixelWidth, src.PixelHeight);
                    var crop = new System.Windows.Media.Imaging.CroppedBitmap(src, new System.Windows.Int32Rect((src.PixelWidth - side) / 2, (src.PixelHeight - side) / 2, side, side));
                    double k = Math.Min(1.0, 600.0 / side);
                    var scaled = new System.Windows.Media.Imaging.TransformedBitmap(crop, new System.Windows.Media.ScaleTransform(k, k));
                    var enc = new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = 92 };
                    enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(scaled));
                    // nowa nazwa przy każdej zmianie - stary obrazek nie zostaje w pamięci podręcznej
                    string file = System.IO.Path.Combine(dir, p.Id + "-" + DateTime.UtcNow.Ticks + ".jpg");
                    using (var fs = System.IO.File.Create(file)) enc.Save(fs);
                    p.Cover = file;
                }
                catch (Exception ex) { Log.Error(ex); }
            }
            Save();
        }

        public static void Delete(string id)
        {
            Ensure();
            var gone = Find(id);
            if (gone != null && !string.IsNullOrEmpty(gone.Cover)) { try { System.IO.File.Delete(gone.Cover); } catch { } }
            _data.Playlists.RemoveAll(p => p.Id == id);
            Save();
        }

        /// <summary>Dodaje utwór na koniec playlisty (bez duplikatów). False = już tam był.</summary>
        public static bool Add(string id, string path)
        {
            var p = Find(id);
            if (p == null || string.IsNullOrEmpty(path) || p.Paths.Contains(path, StringComparer.OrdinalIgnoreCase)) return false;
            p.Paths.Add(path);
            Save();
            return true;
        }

        public static void Remove(string id, string path)
        {
            var p = Find(id);
            if (p == null) return;
            p.Paths.RemoveAll(x => string.Equals(x, path, StringComparison.OrdinalIgnoreCase));
            Save();
        }
    }
}
