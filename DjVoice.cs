using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.SpeechSynthesis;

namespace IslandPlayer
{
    /// <summary>
    /// DJ z głosem (jak radiowy prezenter): co kilka utworów, na początku piosenki, muzyka lekko cichnie i głos
    /// zapowiada, co gra - z ciekawostką o wykonawcy (Wikipedia), z Twojej historii słuchania albo o tym, co będzie dalej.
    /// Głosy wbudowane w Windows (polski albo angielski - zgodnie z językiem Isabelle). Działa w Mojej muzyce.
    /// </summary>
    public static class DjVoice
    {
        private static readonly Random Rnd = new Random();
        private static readonly Dictionary<string, string> Facts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static MediaPlayer _voice;
        private static int _songsSinceTalk = 99, _token;
        private static string _lastArtist = "";
        private static DateTime _lastTalk = DateTime.MinValue;

        public static bool Enabled => App.Config.DjVoice;

        /// <summary>Wołane, gdy w Mojej muzyce zaczyna się nowy utwór.</summary>
        public static void OnTrackStarted(LibraryTrack t)
        {
            if (!Enabled || t == null) return;
            string artist = ListeningHistory.MainArtist(t.Artist ?? "");
            bool newArtist = !string.Equals(artist, _lastArtist, StringComparison.CurrentCultureIgnoreCase);
            _lastArtist = artist;
            _songsSinceTalk++;
            // nie przy każdym utworze: początek sesji, potem co 3-4 utwory (wcześniej, gdy zmienia się wykonawca)
            bool talk = (DateTime.UtcNow - _lastTalk).TotalMinutes > 25
                        || _songsSinceTalk >= 4
                        || (newArtist && _songsSinceTalk >= 3);
            if (!talk) return;
            _songsSinceTalk = 0;
            int token = ++_token;
            _ = TalkAsync(t, token);
            // ciekawostkę o wykonawcy następnego utworu pobieramy zawczasu
            var next = LocalPlayer.UpcomingTrack();
            if (next != null) _ = FactAsync(ListeningHistory.MainArtist(next.Artist ?? ""));
        }

        /// <summary>Przerwanie (pauza, inny utwór) - głos milknie, muzyka wraca.</summary>
        public static void Stop()
        {
            _token++;
            var v = _voice;
            _voice = null;
            if (v != null) { try { v.Pause(); v.Dispose(); } catch { } LocalPlayer.Duck(1); }
        }

        private static async Task TalkAsync(LibraryTrack t, int token)
        {
            try
            {
                bool first = (DateTime.UtcNow - _lastTalk).TotalMinutes > 25;
                string fact = await FactAsync(ListeningHistory.MainArtist(t.Artist ?? ""));
                await Task.Delay(1400);   // utwór już się rozkręcił (i przenikanie się skończyło)
                if (token != _token || !ReferenceEquals(LocalPlayer.CurrentTrack, t) || !LocalPlayer.IsPlaying) return;
                string text = Compose(t, first, fact);
                if (string.IsNullOrWhiteSpace(text)) return;

                using var synth = new SpeechSynthesizer();
                string lang = L.En ? "en" : "pl";
                var voice = SpeechSynthesizer.AllVoices.FirstOrDefault(v => v.Language.StartsWith(lang, StringComparison.OrdinalIgnoreCase)
                                                                            && v.Gender == VoiceGender.Female)
                            ?? SpeechSynthesizer.AllVoices.FirstOrDefault(v => v.Language.StartsWith(lang, StringComparison.OrdinalIgnoreCase));
                if (voice != null) synth.Voice = voice;
                try { synth.Options.SpeakingRate = 1.05; synth.Options.AudioVolume = 1; } catch { }
                var stream = await synth.SynthesizeTextToStreamAsync(text);
                if (token != _token || !ReferenceEquals(LocalPlayer.CurrentTrack, t)) return;

                await App.Current.Dispatcher.InvokeAsync(() =>
                {
                    Stop();
                    _token = token;
                    var mp = new MediaPlayer { AutoPlay = false, Volume = Math.Min(1, LocalPlayer.UserVolume * 1.15) };
                    mp.CommandManager.IsEnabled = false;   // niewidoczny dla wyspy i klawiszy multimedialnych
                    mp.MediaEnded += (s, e) => App.Current?.Dispatcher.BeginInvoke(new Action(() => { if (ReferenceEquals(_voice, s)) Stop(); }));
                    mp.MediaFailed += (s, e) => App.Current?.Dispatcher.BeginInvoke(new Action(() => { if (ReferenceEquals(_voice, s)) Stop(); }));
                    mp.Source = MediaSource.CreateFromStream(stream, stream.ContentType);
                    _voice = mp;
                    LocalPlayer.Duck(0.3);
                    mp.Play();
                    _lastTalk = DateTime.UtcNow;
                });
            }
            catch (Exception ex) { Log.Info("dj: " + ex.Message); }
        }

        // ================= co powiedzieć =================
        private static string Compose(LibraryTrack t, bool first, string fact)
        {
            string artist = ListeningHistory.MainArtist(t.Artist ?? "").Trim(), title = (t.Title ?? "").Trim();
            if (title.Length == 0) return null;
            var parts = new List<string>();
            int hour = DateTime.Now.Hour;
            if (first)
                parts.Add(hour < 11 ? L.T("Dzień dobry, tu Isabelle!", "Good morning, it's Isabelle!")
                        : hour < 18 ? L.T("Hej, tu Isabelle!", "Hey, it's Isabelle!")
                        : L.T("Dobry wieczór, tu Isabelle!", "Good evening, it's Isabelle!"));

            string intro = Pick(
                L.T($"Teraz {artist} i „{title}”.", $"Up now: {artist} with {title}."),
                L.T($"Leci „{title}”, {artist}.", $"This is {title} by {artist}."),
                L.T($"Przed nami {artist}, utwór „{title}”.", $"Here's {artist}, {title}."));
            if (artist.Length == 0) intro = L.T($"Teraz „{title}”.", $"Up now: {title}.");
            parts.Add(intro);

            // jedna ciekawostka - losowo z tych, które pasują
            var extras = new List<string>();
            int plays = PlayStats.Plays(t.Path);
            long last = PlayStats.Last(t.Path);
            if (plays >= 12) extras.Add(L.T($"Słuchasz tego już po raz {plays}. – chyba to lubisz.", $"That's play number {plays} – you must love this one."));
            else if (plays <= 1) extras.Add(L.T("Tego jeszcze u Ciebie nie było.", "First time on your speakers."));
            if (last > 0)
            {
                double days = (DateTime.UtcNow - new DateTime(last, DateTimeKind.Utc)).TotalDays;
                if (days > 45) extras.Add(L.T($"Nie słuchałeś tego od {(int)days} dni.", $"You haven't played this in {(int)days} days."));
            }
            try
            {
                var top = ListeningHistory.TopArtists(DateTime.UtcNow.AddDays(-30), 1);
                if (artist.Length > 0 && top.Count > 0 && string.Equals(top[0].artist, artist, StringComparison.CurrentCultureIgnoreCase))
                    extras.Add(L.T($"{artist} to Twój numer jeden w tym miesiącu.", $"{artist} is your number one this month."));
            }
            catch { }
            if (!string.IsNullOrWhiteSpace(t.Album) && !string.Equals(t.Album, title, StringComparison.CurrentCultureIgnoreCase))
                extras.Add(L.T($"To z albumu „{t.Album}”.", $"It's from the album {t.Album}."));
            if (!string.IsNullOrWhiteSpace(fact)) { extras.Add(fact); extras.Add(fact); }   // ciekawostki z Wikipedii częściej
            if (extras.Count > 0) parts.Add(extras[Rnd.Next(extras.Count)]);

            var next = LocalPlayer.UpcomingTrack();
            if (next != null && Rnd.NextDouble() < 0.35)
            {
                string na = ListeningHistory.MainArtist(next.Artist ?? "");
                if (na.Length > 0 && !string.Equals(na, artist, StringComparison.CurrentCultureIgnoreCase))
                    parts.Add(L.T($"A zaraz potem {na}.", $"And right after, {na}."));
            }
            return string.Join(" ", parts);
        }

        private static string Pick(params string[] s) => s[Rnd.Next(s.Length)];

        /// <summary>Pierwsze zdanie z Wikipedii o wykonawcy (krótko, do powiedzenia na głos).</summary>
        private static async Task<string> FactAsync(string artist)
        {
            if (string.IsNullOrWhiteSpace(artist)) return null;
            lock (Facts) if (Facts.TryGetValue(artist, out var f)) return f;
            string fact = null;
            try
            {
                var (bio, _) = await ArtistWindow.Wiki(artist);
                if (!string.IsNullOrWhiteSpace(bio))
                {
                    // pierwsze zdanie, bez nawiasów (daty urodzenia, wymowa)
                    string s = System.Text.RegularExpressions.Regex.Replace(bio, @"\s*\([^)]*\)", "");
                    int dot = s.IndexOf(". ", StringComparison.Ordinal);
                    s = dot > 20 ? s.Substring(0, dot + 1) : s;
                    if (s.Length <= 220) fact = s;
                }
            }
            catch { }
            lock (Facts) Facts[artist] = fact;
            return fact;
        }
    }
}
