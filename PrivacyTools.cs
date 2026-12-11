using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;

namespace IslandPlayer
{
    /// <summary>
    /// Prywatność: eksport wszystkich danych Isabelle do jednego pliku ZIP (playlisty, polubione, historia,
    /// ustawienia - bez pamięci podręcznej okładek i logo) oraz całkowite usunięcie danych z tego komputera.
    /// Ten sam plik służy jako kopia zapasowa.
    /// </summary>
    public static class PrivacyTools
    {
        // pamięć podręczna - da się odtworzyć, nie ma sensu jej eksportować
        private static readonly string[] SkipFolders = { "logos", "covers-cache", "webview", "podcasts", "video", "cache" };

        /// <summary>Tworzy ZIP na Pulpicie i zwraca jego ścieżkę.</summary>
        public static string Export()
        {
            App.Config.Save();
            ListeningHistory.Save();
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string zip = Path.Combine(desktop, "Isabelle - moje dane " + DateTime.Now.ToString("yyyy-MM-dd HH.mm") + ".zip");
            using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                foreach (var file in Directory.EnumerateFiles(Settings.Folder, "*", SearchOption.AllDirectories))
                {
                    string rel = Path.GetRelativePath(Settings.Folder, file);
                    string top = rel.Split(Path.DirectorySeparatorChar)[0];
                    if (Array.Exists(SkipFolders, f => string.Equals(f, top, StringComparison.OrdinalIgnoreCase))) continue;
                    if (rel.EndsWith(".lock", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        // plik może być akurat otwarty - kopiujemy przez strumień z FileShare.ReadWrite
                        using var src = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        var entry = archive.CreateEntry(rel.Replace('\\', '/'), CompressionLevel.Optimal);
                        using var dst = entry.Open();
                        src.CopyTo(dst);
                    }
                    catch (Exception ex) { Log.Info("eksport " + rel + ": " + ex.Message); }
                }
            }
            return zip;
        }

        public static void Reveal(string path)
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true }); } catch { }
        }

        /// <summary>
        /// Usuwa wszystkie dane Isabelle z tego komputera i uruchamia ją od nowa (jak świeżo zainstalowaną).
        /// Muzyka użytkownika (pliki MP3 itd.) zostaje nietknięta.
        /// </summary>
        public static void DeleteEverythingAndRestart()
        {
            try { Spotify_Forget(); } catch { }
            string folder = Settings.Folder;
            string exe = Environment.ProcessPath;
            // kasujemy z zewnątrz, gdy program już się zamknie (pliki nie są wtedy zajęte), potem start od nowa
            string cmd = "/c timeout /t 2 /nobreak >nul & rmdir /s /q \"" + folder + "\" & start \"\" \"" + exe + "\"";
            try { Process.Start(new ProcessStartInfo("cmd.exe", cmd) { CreateNoWindow = true, UseShellExecute = false }); } catch (Exception ex) { Log.Error(ex); return; }
            App.Quit();
        }

        private static void Spotify_Forget()
        {
            App.Config.SpotifyRefreshToken = "";
            App.Config.Save();
        }
    }
}
