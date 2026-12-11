using System;
using System.Collections.Generic;
using System.Linq;

namespace IslandPlayer
{
    /// <summary>
    /// Inteligentne losowanie (jak Smart Shuffle w Spotify):
    /// - ten sam wykonawca nigdy dwa razy pod rząd (o ile się da), wykonawcy rozłożeni po całej kolejce,
    /// - utwory słuchane w ostatnich godzinach lądują na końcu, polubione i dawno niegrane - chętniej na początku,
    /// - w playliście co 4 utwory pojawia się pasujący dodatek z biblioteki (ci sami wykonawcy, nie z tej listy).
    /// </summary>
    public static class SmartShuffle
    {
        private static readonly Random Rng = new Random();

        public static List<LibraryTrack> Order(IReadOnlyList<LibraryTrack> tracks, int start)
        {
            var pool = tracks.GroupBy(t => t.Path, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            if (pool.Count <= 2) return pool;
            LibraryTrack first = start >= 0 && start < tracks.Count ? tracks[start] : null;

            long recent = DateTime.UtcNow.AddHours(-3).Ticks;
            long month = DateTime.UtcNow.AddDays(-30).Ticks;
            double Weight(LibraryTrack t)
            {
                long last = PlayStats.Last(t.Path);
                double w = 1.0;
                if (last > recent) w *= 0.08;                 // dopiero co grane - na koniec
                else if (last == 0 || last < month) w *= 1.6; // dawno albo nigdy - chętniej
                if (t.Liked) w *= 1.3;
                return w * (0.5 + Rng.NextDouble());
            }
            string A(LibraryTrack t) => ListeningHistory.MainArtist(t.Artist).ToLowerInvariant();

            var left = pool.Where(t => first == null || !string.Equals(t.Path, first.Path, StringComparison.OrdinalIgnoreCase))
                           .Select(t => (t, w: Weight(t))).ToList();
            var order = new List<LibraryTrack>();
            if (first != null) order.Add(first);
            // ile razy wykonawca jeszcze zostało - częstsi rozkładani równiej
            var remaining = left.GroupBy(x => A(x.t)).ToDictionary(g => g.Key, g => g.Count());
            while (left.Count > 0)
            {
                string prev = order.Count > 0 ? A(order[^1]) : null;
                string prev2 = order.Count > 1 ? A(order[^2]) : null;
                var candidates = left.Where(x => A(x.t) != prev && A(x.t) != prev2).ToList();
                if (candidates.Count == 0) candidates = left.Where(x => A(x.t) != prev).ToList();
                if (candidates.Count == 0) candidates = left;
                // wykonawcy z dużą liczbą utworów dostają premię, żeby nie zostali stłoczeni na końcu
                var pick = candidates.OrderByDescending(x => x.w * (1 + 0.15 * (remaining.TryGetValue(A(x.t), out var n) ? n : 0))).First();
                order.Add(pick.t);
                left.Remove(pick);
                remaining[A(pick.t)]--;
            }

            // dodatki: tylko gdy to playlista / wycinek biblioteki, a nie cała biblioteka
            var lib = LibraryService.Tracks.ToList();
            if (order.Count >= 5 && order.Count < lib.Count * 0.8)
            {
                var inList = new HashSet<string>(order.Select(t => t.Path), StringComparer.OrdinalIgnoreCase);
                var artists = new HashSet<string>(order.Select(A));
                var extras = lib.Where(t => !inList.Contains(t.Path) && artists.Contains(A(t)))
                                .OrderByDescending(t => (t.Liked ? 2 : 0) + Math.Min(5, PlayStats.Plays(t.Path)) * 0.3 + Rng.NextDouble() * 2)
                                .Take(Math.Max(1, order.Count / 4)).ToList();
                int at = 4;
                foreach (var e in extras)
                {
                    if (at > order.Count) break;
                    // nie obok utworu tego samego wykonawcy
                    int pos = at;
                    while (pos < order.Count && (A(order[pos - 1]) == A(e) || A(order[pos]) == A(e))) pos++;
                    order.Insert(Math.Min(pos, order.Count), e);
                    at = pos + 5;
                }
            }
            return order;
        }
    }
}
