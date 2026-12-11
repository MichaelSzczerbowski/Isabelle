using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace IslandPlayer
{
    /// <summary>
    /// Auto-DJ: każdy utwór z Mojej muzyki jest raz analizowany w tle - tempo (BPM), gdzie naprawdę zaczyna się muzyka
    /// (bez ciszy i bardzo cichego wstępu) i gdzie się kończy (bez wyciszenia i ciszy na końcu).
    /// Dzięki temu przejścia trwają 16 uderzeń (fraza muzyczna) i zaczynają się tam, gdzie gra jeszcze muzyka,
    /// następny utwór startuje od pierwszego dźwięku, a losowa kolejka jest układana tak, żeby tempo zmieniało się płynnie.
    /// Wyniki są zapamiętane w dj.json (analiza utworu trwa raz, ~1 s).
    /// </summary>
    public static class AutoDj
    {
        public sealed class Info
        {
            public double Bpm { get; set; }
            public double IntroEnd { get; set; }    // s - od tego miejsca startuje utwór wchodzący
            public double OutroEnd { get; set; }    // s - tu kończy się „głośna” muzyka (dalej wyciszenie / cisza)
            public long Stamp { get; set; }         // rozmiar + data pliku - ponowna analiza po zmianie
        }

        private static readonly string FilePath = Path.Combine(Settings.Folder, "dj.json");
        private static readonly ConcurrentDictionary<string, Info> Cache = new ConcurrentDictionary<string, Info>(StringComparer.OrdinalIgnoreCase);
        private static readonly BlockingCollection<string> Work = new BlockingCollection<string>();
        private static readonly ConcurrentDictionary<string, byte> Queued = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        private static bool _loaded, _started;
        private static int _dirty;

        public static bool Enabled => App.Config.AutoDj;

        /// <summary>Wynik analizy albo null (wtedy zlecamy ją w tle).</summary>
        public static Info Get(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            EnsureStarted();
            if (Cache.TryGetValue(path, out var i) && i.Stamp == Stamp(path)) return i;
            Request(path, true);
            return null;
        }

        public static void Request(string path, bool urgent = false)
        {
            if (string.IsNullOrEmpty(path) || !Queued.TryAdd(path, 0)) return;
            EnsureStarted();
            Work.Add(path);
            if (urgent) Task.Run(() => Analyze(path));   // potrzebny zaraz (następny utwór) - bez czekania w kolejce
        }

        /// <summary>Gdy Auto-DJ jest włączony: po cichu analizuje całą bibliotekę (najpierw to, czego słuchasz).</summary>
        public static void WarmUpLibrary()
        {
            if (!Enabled) return;
            EnsureStarted();
            foreach (var t in LibraryService.Tracks.ToList())
                if (!Cache.ContainsKey(t.Path)) Request(t.Path);
        }

        /// <summary>
        /// Kolejność „jak u DJ-a”: od wybranego utworu zawsze do najbliższego tempem z pozostałych
        /// (z lekką losowością, żeby za każdym razem było trochę inaczej). Utwory bez analizy - losowo pomiędzy.
        /// </summary>
        public static List<LibraryTrack> Order(IReadOnlyList<LibraryTrack> tracks, int start)
        {
            var rnd = new Random();
            var left = tracks.ToList();
            var first = start >= 0 && start < left.Count ? left[start] : left[rnd.Next(left.Count)];
            left.Remove(first);
            var outList = new List<LibraryTrack> { first };
            double bpm = Get(first.Path)?.Bpm ?? 0;
            while (left.Count > 0)
            {
                LibraryTrack best = null;
                double bestScore = double.MaxValue;
                foreach (var t in left)
                {
                    var a = Cache.TryGetValue(t.Path, out var i) ? i : null;
                    double d = a == null || bpm <= 0 ? 40 : TempoDistance(bpm, a.Bpm);
                    double score = d + rnd.NextDouble() * 6;
                    if (score < bestScore) { bestScore = score; best = t; }
                }
                left.Remove(best);
                outList.Add(best);
                var ba = Cache.TryGetValue(best.Path, out var bi) ? bi : null;
                if (ba != null) bpm = ba.Bpm;
            }
            return outList;
        }

        /// <summary>Różnica temp z uwzględnieniem połowy / podwójnego tempa (70 i 140 BPM dobrze się łączą).</summary>
        private static double TempoDistance(double a, double b)
        {
            double d = Math.Abs(a - b);
            d = Math.Min(d, Math.Abs(a - b * 2));
            d = Math.Min(d, Math.Abs(a * 2 - b));
            return d;
        }

        // ================= wnętrze =================
        private static void EnsureStarted()
        {
            if (_started) return;
            lock (Work)
            {
                if (_started) return;
                _started = true;
                Load();
                var th = new Thread(() =>
                {
                    foreach (var p in Work.GetConsumingEnumerable())
                    {
                        try { Analyze(p); } catch (Exception ex) { Log.Info("auto-dj: " + ex.Message); }
                        Thread.Sleep(150);   // w tle, bez obciążania komputera
                    }
                }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Auto-DJ" };
                th.Start();
            }
        }

        private static long Stamp(string path)
        {
            try { var f = new FileInfo(path); return f.Length ^ f.LastWriteTimeUtc.Ticks; } catch { return 0; }
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                var d = JsonSerializer.Deserialize<Dictionary<string, Info>>(File.ReadAllText(FilePath));
                if (d != null) foreach (var kv in d) Cache[kv.Key] = kv.Value;
            }
            catch (Exception ex) { Log.Info("auto-dj: " + ex.Message); }
        }

        private static void Save()
        {
            if (Interlocked.Exchange(ref _dirty, 0) == 0) return;
            try { File.WriteAllText(FilePath, JsonSerializer.Serialize(Cache.ToDictionary(k => k.Key, k => k.Value))); } catch { }
        }

        private static readonly object AnalyzeLock = new object();

        private static void Analyze(string path)
        {
            long stamp = Stamp(path);
            if (Cache.TryGetValue(path, out var have) && have.Stamp == stamp) return;
            Info info;
            lock (AnalyzeLock)
            {
                if (Cache.TryGetValue(path, out have) && have.Stamp == stamp) return;
                info = Measure(path);
            }
            if (info == null) return;
            info.Stamp = stamp;
            Cache[path] = info;
            Interlocked.Exchange(ref _dirty, 1);
            if (Cache.Count % 10 == 0 || Work.Count == 0) Save();
        }

        /// <summary>Obwiednia głośności co 10 ms (mono) → wstęp, koniec i tempo.</summary>
        private static Info Measure(string path)
        {
            const int hopMs = 10;
            var env = new List<float>(40000);
            var low = new List<float>(40000);
            using (var reader = new MediaFoundationReader(path, new MediaFoundationReader.MediaFoundationReaderSettings { RequestFloatOutput = true }))
            {
                var f = reader.WaveFormat;
                if (f.Encoding != WaveFormatEncoding.IeeeFloat || f.BitsPerSample != 32) return null;
                int ch = f.Channels, hop = f.SampleRate * hopMs / 1000;
                var buf = new byte[hop * ch * 4 * 50];
                double acc = 0, lp = 0, accLow = 0;
                int n = 0;
                double a = Math.Exp(-2 * Math.PI * 150.0 / f.SampleRate);   // filtr basu (stopa perkusji) do tempa
                int read;
                while ((read = reader.Read(buf, 0, buf.Length)) > 0)
                {
                    var s = MemoryMarshal.Cast<byte, float>(buf.AsSpan(0, read - read % (ch * 4)));
                    for (int i = 0; i + ch <= s.Length; i += ch)
                    {
                        double m = 0;
                        for (int c = 0; c < ch; c++) m += s[i + c];
                        m /= ch;
                        lp = a * lp + (1 - a) * m;
                        acc += m * m;
                        accLow += lp * lp;
                        if (++n == hop)
                        {
                            env.Add((float)Math.Sqrt(acc / n));
                            low.Add((float)Math.Sqrt(accLow / n));
                            acc = accLow = 0;
                            n = 0;
                        }
                    }
                    if (env.Count > 20 * 60 * 100) break;   // dłużej niż 20 min - to nie piosenka do miksowania
                }
            }
            if (env.Count < 3000) return null;   // < 30 s

            // poziomy w dB względem „typowej głośności” utworu (mediana głośnych fragmentów)
            var sorted = env.Where(v => v > 1e-5).OrderBy(v => v).ToList();
            if (sorted.Count < 100) return null;
            double typical = sorted[(int)(sorted.Count * 0.7)];
            double Db(float v) => 20 * Math.Log10((v + 1e-9) / typical);

            // wstęp: pierwsze miejsce, gdzie przez 0,3 s jest wyraźnie słychać muzykę (max 20 s)
            int intro = 0;
            for (int i = 0; i < Math.Min(env.Count - 30, 2000); i++)
            {
                bool loud = true;
                for (int k = 0; k < 30 && loud; k++) loud = Db(env[i + k]) > -24;
                if (loud) { intro = i; break; }
            }
            // koniec: ostatnie miejsce, gdzie muzyka jest jeszcze w miarę głośna (przed wyciszeniem i ciszą)
            int outro = env.Count - 1;
            for (int i = env.Count - 1; i > env.Count / 2; i--)
            {
                // średnia z 1 s
                double sum = 0;
                int cnt = 0;
                for (int k = Math.Max(0, i - 100); k <= i; k++) { sum += env[k]; cnt++; }
                if (Db((float)(sum / cnt)) > -9) { outro = i; break; }
            }

            return new Info
            {
                Bpm = Tempo(low, hopMs),
                IntroEnd = Math.Max(0, intro * hopMs / 1000.0 - 0.05),
                OutroEnd = Math.Min(env.Count * hopMs / 1000.0, outro * hopMs / 1000.0 + 1.5),
            };
        }

        /// <summary>Tempo z autokorelacji „uderzeń” basu w środkowej części utworu (60–180 BPM, preferowane 85–150).</summary>
        private static double Tempo(List<float> low, int hopMs)
        {
            int start = low.Count / 4, len = Math.Min(low.Count / 2, 60 * 1000 / hopMs);
            if (len < 1000) return 0;
            var onset = new double[len];
            for (int i = 1; i < len; i++)
            {
                double d = Math.Log10(low[start + i] + 1e-6) - Math.Log10(low[start + i - 1] + 1e-6);
                onset[i] = d > 0 ? d : 0;
            }
            double mean = onset.Average();
            for (int i = 0; i < len; i++) onset[i] -= mean;
            double fps = 1000.0 / hopMs, best = 0, bestBpm = 0;
            for (double bpm = 60; bpm <= 180; bpm += 0.5)
            {
                double lagF = fps * 60 / bpm;
                int lag = (int)Math.Round(lagF);
                double sum = 0;
                for (int i = lag; i < len; i++) sum += onset[i] * onset[i - lag];
                // dwukrotność też musi się zgadzać (mniej pomyłek o pół tempa)
                int lag2 = (int)Math.Round(lagF * 2);
                if (lag2 < len) { double s2 = 0; for (int i = lag2; i < len; i++) s2 += onset[i] * onset[i - lag2]; sum += 0.5 * s2; }
                double weight = Math.Exp(-Math.Pow(Math.Log(bpm / 120.0, 2), 2) / 0.5);   // naturalne tempo ~120
                sum *= weight;
                if (sum > best) { best = sum; bestBpm = bpm; }
            }
            return Math.Round(bestBpm, 1);
        }
    }
}
