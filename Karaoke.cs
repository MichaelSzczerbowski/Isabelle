using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace IslandPlayer
{
    /// <summary>
    /// Tryb karaoke: w bieżącej linijce tekstu podświetla słowo, które właśnie jest śpiewane.
    /// LRCLIB podaje czas linijek, nie słów - czas słów rozkładamy według ich długości (dłuższe słowo = dłużej śpiewane),
    /// a jeśli tekst ma znaczniki słów (rozszerzony LRC, &lt;mm:ss.xx&gt;), bierzemy je dokładnie.
    /// </summary>
    public sealed class KaraokeLine
    {
        private static readonly Regex WordRx = new Regex(@"\S+\s*", RegexOptions.Compiled);
        private static readonly Regex TagRx = new Regex(@"<(\d+):(\d+(?:\.\d+)?)>", RegexOptions.Compiled);
        private const byte Dim = 92;   // jasność jeszcze nie zaśpiewanych słów (z 255)

        private readonly SolidColorBrush[] _brushes;
        private readonly double[] _start;
        private readonly double _end;
        private bool _reset = true;

        public static bool Enabled => App.Config.KaraokeWords;

        /// <summary>Usuwa znaczniki słów z rozszerzonego LRC (do zwykłego wyświetlania).</summary>
        public static string StripTags(string text) => TagRx.Replace(text ?? "", "");

        public KaraokeLine(TextBlock tb, LyricLine line, double nextTime)
        {
            string raw = line.Text ?? "";
            var tags = new List<(int pos, double t)>();
            string text = TagRx.Replace(raw, m =>
            {
                tags.Add((m.Index, int.Parse(m.Groups[1].Value) * 60 + double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)));
                return "";
            });
            var words = new List<string>();
            foreach (Match m in WordRx.Matches(text)) words.Add(m.Value);
            _brushes = new SolidColorBrush[words.Count];
            _start = new double[words.Count];

            // linijka śpiewana zwykle krócej niż do następnej (przerwa, instrument): ~0,45 s na słowo, max do następnej
            double gap = nextTime > line.Time ? nextTime - line.Time : 4;
            double span = Math.Min(gap * 0.92, Math.Max(1.2, words.Count * 0.45 + 0.6));
            _end = line.Time + span;
            double total = 0;
            foreach (var w in words) total += Weight(w);
            double acc = 0;
            for (int i = 0; i < words.Count; i++)
            {
                _start[i] = line.Time + span * (total > 0 ? acc / total : 0);
                acc += Weight(words[i]);
            }
            // dokładne czasy słów z rozszerzonego LRC (gdy są)
            if (tags.Count >= words.Count && words.Count > 0)
                for (int i = 0; i < words.Count; i++) _start[i] = tags[i].t;

            tb.Inlines.Clear();
            for (int i = 0; i < words.Count; i++)
            {
                _brushes[i] = new SolidColorBrush(Colors.White);
                tb.Inlines.Add(new Run(words[i]) { Foreground = _brushes[i] });
            }
        }

        private static double Weight(string w)
        {
            int letters = 0;
            foreach (char c in w) if (char.IsLetterOrDigit(c)) letters++;
            return 1.2 + letters;   // stała część: nawet krótkie słowo („I”, „a”) trwa chwilę
        }

        /// <summary>current = to jest bieżąca linijka; poza nią wszystkie słowa normalnie białe.</summary>
        public void Update(double pos, bool current)
        {
            if (!current)
            {
                if (_reset) return;
                foreach (var b in _brushes) b.Color = Colors.White;
                _reset = true;
                return;
            }
            _reset = false;
            for (int i = 0; i < _brushes.Length; i++)
            {
                double s = _start[i], e = i + 1 < _start.Length ? _start[i + 1] : _end;
                // słowo rozjaśnia się płynnie w czasie, gdy jest śpiewane
                double k = pos <= s ? 0 : pos >= e ? 1 : (pos - s) / Math.Max(0.05, e - s);
                k = Math.Min(1, k * 1.6);
                byte a = (byte)(Dim + (255 - Dim) * k);
                if (_brushes[i].Color.A != a) _brushes[i].Color = Color.FromArgb(a, 255, 255, 255);
            }
        }
    }
}
