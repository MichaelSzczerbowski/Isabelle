using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace IslandPlayer
{
    /// <summary>
    /// Autoplay podobnych: gdy skończy się playlista w Mojej muzyce, gra dalej podobne piosenki -
    /// z Twojej biblioteki (ci sami i pokrewni wykonawcy), a gdy tam mało - przez Spotify Premium.
    /// Pokrewnych wykonawców podaje darmowy katalog Deezer (bez logowania).
    /// </summary>
    public static class AutoplayService
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        private static readonly Dictionary<string, List<string>> RelatedCache = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private static bool _busy;

        public static async Task OnListEndedAsync(List<LibraryTrack> ended)
        {
            // radio z utworu gra bez końca, nawet gdy autoplay jest wyłączony
            bool radio = _radioPaths.Count > 0 && ended != null && ended.Any(t => _radioPaths.Contains(t.Path));
            if (radio && !_busy && ended.Count > 0)
            {
                await Task.Delay(1500);
                if (LocalPlayer.IsPlaying || LocalPlayer.CurrentStation != null || LocalPlayer.CurrentEpisode != null) return;
                var last = ended[ended.Count - 1];
                await StartRadioAsync(last.Title, last.Artist, last.Path, continuing: true);
                return;
            }
            if (!App.Config.Autoplay || _busy || ended == null || ended.Count == 0) return;
            if (PartyServer.Running && PartyServer.HasResume) return;     // tryb imprezy sam wraca do poprzedniego odtwarzacza
            _busy = true;
            try
            {
                // MediaEnded bywa też przy przejściu między utworami - autoplay tylko, gdy naprawdę cisza
                await Task.Delay(1500);
                if (LocalPlayer.IsPlaying || LocalPlayer.CurrentStation != null || LocalPlayer.CurrentEpisode != null) return;

                var seeds = ended.Skip(Math.Max(0, ended.Count - 8)).Select(t => ListeningHistory.MainArtist(t.Artist)).Where(a => a.Length > 0)
                                 .GroupBy(a => a, StringComparer.CurrentCultureIgnoreCase).OrderByDescending(g => g.Count()).Select(g => g.Key).Take(3).ToList();
                if (seeds.Count == 0) return;

                var related = new List<string>();
                foreach (var a in seeds)
                {
                    try { related.AddRange(await Related(a)); } catch (Exception ex) { Log.Info("autoplay: " + ex.Message); }
                }
                var artists = new HashSet<string>(seeds.Concat(related), StringComparer.CurrentCultureIgnoreCase);

                // 1) z biblioteki: ci sami i pokrewni wykonawcy, bez właśnie granych utworów
                var justPlayed = new HashSet<string>(ended.Select(t => t.Path), StringComparer.OrdinalIgnoreCase);
                var rnd = new Random();
                var lib = LibraryService.Tracks.ToList()
                    .Where(t => !justPlayed.Contains(t.Path) && artists.Contains(ListeningHistory.MainArtist(t.Artist)))
                    .OrderBy(_ => rnd.Next()).Take(40).ToList();
                if (lib.Count >= 5 || !SpotifyService.CanPlay)
                {
                    // za mało podobnych - dokładamy losowe z całej biblioteki, żeby muzyka nie ucichła
                    if (lib.Count < 5)
                        lib.AddRange(LibraryService.Tracks.ToList().Where(t => !justPlayed.Contains(t.Path) && !lib.Contains(t)).OrderBy(_ => rnd.Next()).Take(20 - lib.Count));
                    if (lib.Count > 0) LocalPlayer.PlayTracks(lib, 0, false);
                    return;
                }

                // 2) Spotify Premium: najpopularniejsze utwory pokrewnych wykonawców
                var uris = new List<string>();
                foreach (var a in related.Concat(seeds).Distinct(StringComparer.CurrentCultureIgnoreCase).Take(8))
                {
                    try
                    {
                        var found = await SpotifyService.SearchAsync("artist:\"" + a + "\"", 3);
                        if (found != null) uris.AddRange(found.Select(t => t.Uri).Take(2));
                    }
                    catch { }
                    if (uris.Count >= 14) break;
                }
                if (uris.Count > 0) await SpotifyService.PlayUrisAsync(uris.OrderBy(_ => rnd.Next()).ToList());
                else if (lib.Count > 0) LocalPlayer.PlayTracks(lib, 0, false);
            }
            catch (Exception ex) { Log.Info("autoplay: " + ex.Message); }
            finally { _busy = false; }
        }

        // ================= radio z utworu =================
        private static readonly HashSet<string> _radioPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Queue<string> _radioRecent = new Queue<string>();   // ostatnio zagrane w radiu - bez powtórek

        /// <summary>
        /// „Radio z tego utworu”: niekończąca się stacja podobnej muzyki. Z Twojej biblioteki (ten wykonawca i pokrewni,
        /// przemieszani tak, żeby ten sam wykonawca nie grał dwa razy z rzędu), a przy Spotify Premium - także ze Spotify.
        /// Zwraca opis do pokazania (albo null, gdy się nie udało).
        /// </summary>
        public static async Task<string> StartRadioAsync(string title, string artist, string seedPath = null, bool continuing = false)
        {
            if (_busy) return null;
            _busy = true;
            try
            {
                string main = ListeningHistory.MainArtist(artist ?? "");
                var related = new List<string>();
                if (main.Length > 0)
                {
                    try { related = new List<string>(await Related(main)); } catch (Exception ex) { Log.Info("radio: " + ex.Message); }
                    // dla szerszej stacji: pokrewni pokrewnych (pierwszych trzech)
                    foreach (var r in related.Take(3).ToList())
                    {
                        try { related.AddRange((await Related(r)).Take(4)); } catch { }
                    }
                }
                var weight = new Dictionary<string, double>(StringComparer.CurrentCultureIgnoreCase);
                if (main.Length > 0) weight[main] = 3;
                for (int i = 0; i < related.Count; i++) if (!weight.ContainsKey(related[i])) weight[related[i]] = i < 10 ? 2 : 1;

                var rnd = new Random();
                var recent = new HashSet<string>(_radioRecent, StringComparer.OrdinalIgnoreCase);
                var pool = LibraryService.Tracks.ToList()
                    .Where(t => t.Path != seedPath && !recent.Contains(t.Path) && weight.ContainsKey(ListeningHistory.MainArtist(t.Artist)))
                    .Select(t => (t, score: weight[ListeningHistory.MainArtist(t.Artist)] * (0.6 + rnd.NextDouble()) + (PlaylistStore.IsLiked(t.Path) ? 0.6 : 0)))
                    .OrderByDescending(x => x.score).Select(x => x.t).Take(60).ToList();

                // przeplatanie: ten sam wykonawca nie dwa razy z rzędu
                var list = new List<LibraryTrack>();
                var seed = seedPath != null && !continuing ? LibraryService.Tracks.FirstOrDefault(t => string.Equals(t.Path, seedPath, StringComparison.OrdinalIgnoreCase)) : null;
                if (seed != null) list.Add(seed);
                while (pool.Count > 0 && list.Count < 40)
                {
                    string prev = list.Count > 0 ? ListeningHistory.MainArtist(list[^1].Artist) : "";
                    int idx = pool.FindIndex(t => !string.Equals(ListeningHistory.MainArtist(t.Artist), prev, StringComparison.CurrentCultureIgnoreCase));
                    if (idx < 0) idx = 0;
                    list.Add(pool[idx]);
                    pool.RemoveAt(idx);
                }

                int fromLib = list.Count - (seed != null ? 1 : 0);
                if (fromLib < 6 && SpotifyService.CanPlay)
                {
                    // mało podobnych na dysku - stacja ze Spotify: utwory tego wykonawcy i pokrewnych
                    var uris = new List<string>();
                    if (!continuing && !string.IsNullOrWhiteSpace(title))
                    {
                        var first = await SpotifyService.SearchAsync("track:\"" + title + "\" artist:\"" + main + "\"", 1);
                        if (first != null && first.Count > 0) uris.Add(first[0].Uri);
                    }
                    foreach (var a in new[] { main }.Concat(related).Where(a => a.Length > 0).Distinct(StringComparer.CurrentCultureIgnoreCase).Take(12))
                    {
                        try
                        {
                            var found = await SpotifyService.SearchAsync("artist:\"" + a + "\"", 5);
                            if (found != null) uris.AddRange(found.Select(t => t.Uri).Where(u => !uris.Contains(u)).OrderBy(_ => rnd.Next()).Take(2));
                        }
                        catch { }
                        if (uris.Count >= 25) break;
                    }
                    if (uris.Count > 0)
                    {
                        var first = uris[0];
                        var rest = uris.Skip(1).OrderBy(_ => rnd.Next()).ToList();
                        rest.Insert(0, first);
                        string err = await SpotifyService.PlayUrisAsync(rest);
                        if (err == null) return L.T("Radio: ", "Radio: ") + (string.IsNullOrEmpty(title) ? main : title) + L.T(" (Spotify)", " (Spotify)");
                    }
                }
                if (list.Count == 0) return null;
                _radioPaths.Clear();
                foreach (var t in list) { _radioPaths.Add(t.Path); _radioRecent.Enqueue(t.Path); }
                while (_radioRecent.Count > 150) _radioRecent.Dequeue();
                System.Windows.Application.Current?.Dispatcher.Invoke(() => LocalPlayer.PlayTracks(list, 0, false));
                return L.T("Radio: ", "Radio: ") + (string.IsNullOrEmpty(title) ? main : title);
            }
            catch (Exception ex) { Log.Info("radio: " + ex.Message); return null; }
            finally { _busy = false; }
        }

        /// <summary>Pokrewni wykonawcy z katalogu Deezer.</summary>
        internal static async Task<List<string>> Related(string artist)
        {
            lock (RelatedCache) if (RelatedCache.TryGetValue(artist, out var c)) return c;
            var list = new List<string>();
            long id = 0;
            using (var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/search/artist?limit=1&q=" + Uri.EscapeDataString(artist))))
                if (doc.RootElement.TryGetProperty("data", out var data) && data.GetArrayLength() > 0) id = data[0].GetProperty("id").GetInt64();
            if (id != 0)
            {
                using var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.deezer.com/artist/" + id + "/related?limit=10"));
                if (doc.RootElement.TryGetProperty("data", out var data))
                    foreach (var a in data.EnumerateArray())
                        if (a.TryGetProperty("name", out var n)) list.Add(n.GetString());
            }
            lock (RelatedCache) RelatedCache[artist] = list;
            return list;
        }
    }
}
