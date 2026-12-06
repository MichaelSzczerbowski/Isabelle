using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace IslandPlayer
{
    /// <summary>
    /// Scrobbling do Last.fm: wszystko, czego słuchasz (Spotify, przeglądarka, Moja muzyka, radio), trafia na Twój profil.
    /// Zasady Last.fm: utwór dłuższy niż 30 s, zaliczony po połowie albo po 4 minutach słuchania.
    /// Klucz API i sekret wpisuje się raz w ustawieniach (darmowe konto API na last.fm/api/account/create).
    /// </summary>
    public static class LastFm
    {
        private const string Api = "https://ws.audioscrobbler.com/2.0/";
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        private static string _pendingToken;

        public static bool Configured => !string.IsNullOrWhiteSpace(App.Config.LastFmKey) && !string.IsNullOrWhiteSpace(App.Config.LastFmSecret);
        public static bool Connected => Configured && !string.IsNullOrEmpty(App.Config.LastFmSession);
        public static bool Active => App.Config.LastFmEnabled && Connected;

        // ================= logowanie (desktop auth) =================
        /// <summary>Krok 1: otwiera stronę Last.fm, na której zatwierdzasz dostęp.</summary>
        public static async Task<string> BeginConnectAsync()
        {
            if (!Configured) return L.T("Najpierw wpisz klucz API i sekret.", "Enter the API key and secret first.");
            var doc = await Call("auth.getToken", new Dictionary<string, string>(), signed: true, post: false);
            if (doc == null || !doc.RootElement.TryGetProperty("token", out var t))
                return L.T("Last.fm nie odpowiada albo klucz jest zły.", "Last.fm isn't responding or the key is wrong.");
            _pendingToken = t.GetString();
            Process.Start(new ProcessStartInfo("https://www.last.fm/api/auth/?api_key=" + App.Config.LastFmKey + "&token=" + _pendingToken) { UseShellExecute = true });
            return null;
        }

        /// <summary>Krok 2 (po zatwierdzeniu w przeglądarce): pobiera klucz sesji. Zwraca błąd albo null.</summary>
        public static async Task<string> FinishConnectAsync()
        {
            if (_pendingToken == null) return L.T("Najpierw kliknij „Połącz”.", "Click “Connect” first.");
            for (int i = 0; i < 40; i++)   // czekamy do ~2 minut, aż zatwierdzisz w przeglądarce
            {
                var doc = await Call("auth.getSession", new Dictionary<string, string> { ["token"] = _pendingToken }, signed: true, post: false);
                if (doc != null && doc.RootElement.TryGetProperty("session", out var s))
                {
                    App.Config.LastFmSession = s.GetProperty("key").GetString();
                    App.Config.LastFmUser = s.GetProperty("name").GetString();
                    App.Config.LastFmEnabled = true;
                    App.Config.Save();
                    _pendingToken = null;
                    return null;
                }
                await Task.Delay(3000);
            }
            return L.T("Nie zatwierdzono dostępu na stronie Last.fm.", "Access wasn't approved on Last.fm.");
        }

        public static void Disconnect()
        {
            App.Config.LastFmSession = "";
            App.Config.LastFmUser = "";
            App.Config.LastFmEnabled = false;
            App.Config.Save();
        }

        // ================= scrobbling =================
        private static string _nowKey, _scrobbledKey;

        /// <summary>Wołane przy każdej zmianie utworu i co chwilę z czasem słuchania (z historii słuchania).</summary>
        public static void Track(string key, string title, string artist, string source, double duration, double listened, DateTime startedUtc)
        {
            if (!Active || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist)) return;
            if (source == "Podcast") return;
            if (key != _nowKey)
            {
                _nowKey = key;
                var p = new Dictionary<string, string> { ["artist"] = artist, ["track"] = title };
                if (duration > 0) p["duration"] = ((int)duration).ToString();
                _ = Call("track.updateNowPlaying", p, signed: true, post: true, session: true);
            }
            if (key == _scrobbledKey) return;
            if (duration > 0 && duration < 30) return;
            double need = duration > 0 ? Math.Min(duration / 2, 240) : 240;
            if (listened < need) return;
            _scrobbledKey = key;
            var q = new Dictionary<string, string>
            {
                ["artist"] = artist, ["track"] = title,
                ["timestamp"] = new DateTimeOffset(startedUtc).ToUnixTimeSeconds().ToString(),
            };
            if (duration > 0) q["duration"] = ((int)duration).ToString();
            _ = Call("track.scrobble", q, signed: true, post: true, session: true);
        }

        // ================= wywołania API =================
        private static async Task<JsonDocument> Call(string method, Dictionary<string, string> p, bool signed, bool post, bool session = false)
        {
            try
            {
                var all = new Dictionary<string, string>(p) { ["method"] = method, ["api_key"] = App.Config.LastFmKey };
                if (session) all["sk"] = App.Config.LastFmSession;
                if (signed)
                {
                    var sb = new StringBuilder();
                    foreach (var kv in all.OrderBy(k => k.Key, StringComparer.Ordinal)) sb.Append(kv.Key).Append(kv.Value);
                    sb.Append(App.Config.LastFmSecret);
                    using var md5 = MD5.Create();
                    all["api_sig"] = string.Concat(md5.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())).Select(b => b.ToString("x2")));
                }
                all["format"] = "json";
                HttpResponseMessage res;
                if (post) res = await Http.PostAsync(Api, new FormUrlEncodedContent(all));
                else res = await Http.GetAsync(Api + "?" + string.Join("&", all.Select(kv => kv.Key + "=" + Uri.EscapeDataString(kv.Value))));
                string body = await res.Content.ReadAsStringAsync();
                var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("error", out var err))
                {
                    int code = err.GetInt32();
                    Log.Info("last.fm " + method + ": " + code + " " + (doc.RootElement.TryGetProperty("message", out var m) ? m.GetString() : ""));
                    if (code == 9) App.Current?.Dispatcher.BeginInvoke(new Action(Disconnect));   // sesja wygasła / odebrano dostęp
                    return null;
                }
                return doc;
            }
            catch (Exception ex)
            {
                Log.Info("last.fm " + method + ": " + ex.Message);
                return null;
            }
        }
    }
}
