using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace IslandPlayer
{
    /// <summary>
    /// Ręcznie narysowane ikony biblioteki w stylu szkła Isabelle: półprzezroczysty kafelek, a na nim symbol w kolorze akcentu –
    /// nuty, serce z iskierką, podium z koroną, nuta z „+”, płyta z zegarem, lista z nutą.
    /// </summary>
    public static class LibIcons
    {
        // warstwy symbolu w siatce 24×24: (ścieżka, krycie bieli – ujemne = przyciemnienie, wycięcia even-odd)
        private static readonly Dictionary<string, (string d, double a, bool eo)[]> Glyphs = new Dictionary<string, (string, double, bool)[]>
        {
            ["all"] = new (string, double, bool)[] { ("M4.14,18.84 A3.3,2.5 -22 1 0 10.26,16.36 A3.3,2.5 -22 1 0 4.14,18.84 Z", 1.0, false), ("M13.54,16.64 A3.3,2.5 -22 1 0 19.66,14.16 A3.3,2.5 -22 1 0 13.54,16.64 Z", 1.0, false), ("M10.1,6.2 H10.100000000000001 A0.95,0.95 0 0 1 11.05,7.15 V16.85 A0.95,0.95 0 0 1 10.100000000000001,17.8 H10.1 A0.95,0.95 0 0 1 9.15,16.85 V7.15 A0.95,0.95 0 0 1 10.1,6.2 Z", 1.0, false), ("M19.5,4.0 H19.5 A0.95,0.95 0 0 1 20.45,4.95 V14.65 A0.95,0.95 0 0 1 19.5,15.6 H19.5 A0.95,0.95 0 0 1 18.55,14.65 V4.95 A0.95,0.95 0 0 1 19.5,4.0 Z", 1.0, false), ("M9.15,6.6 L20.45,4.1 L20.45,7.6 L9.15,10.1 Z", 1.0, false) },
            ["liked"] = new (string, double, bool)[] { ("M12,20.6 C11.7,20.6 11.4,20.5 11.2,20.3 C6.6,16.3 3,13.1 3,9.2 C3,6.3 5.2,4 8,4 C9.6,4 11.1,4.8 12,6.1 C12.9,4.8 14.4,4 16,4 C18.8,4 21,6.3 21,9.2 C21,13.1 17.4,16.3 12.8,20.3 C12.6,20.5 12.3,20.6 12,20.6 Z", 1.0, false), ("M19.6,1.0 Q20.172,3.028 22.200000000000003,3.6 Q20.172,4.172000000000001 19.6,6.2 Q19.028000000000002,4.172000000000001 17.0,3.6 Q19.028000000000002,3.028 19.6,1.0 Z", 0.9, false) },
            ["top"] = new (string, double, bool)[] { ("M4.1,14.2 H6.1 A1.5,1.5 0 0 1 7.6,15.7 V19.9 A1.5,1.5 0 0 1 6.1,21.4 H4.1 A1.5,1.5 0 0 1 2.6,19.9 V15.7 A1.5,1.5 0 0 1 4.1,14.2 Z", 0.55, false), ("M11.0,11.0 H13.0 A1.5,1.5 0 0 1 14.5,12.5 V19.9 A1.5,1.5 0 0 1 13.0,21.4 H11.0 A1.5,1.5 0 0 1 9.5,19.9 V12.5 A1.5,1.5 0 0 1 11.0,11.0 Z", 0.8, false), ("M17.9,8.4 H19.9 A1.5,1.5 0 0 1 21.4,9.9 V19.9 A1.5,1.5 0 0 1 19.9,21.4 H17.9 A1.5,1.5 0 0 1 16.4,19.9 V9.9 A1.5,1.5 0 0 1 17.9,8.4 Z", 1.0, false), ("M15.4,6.9 L15.9,1.9 L17.6,3.8 L18.9,0.9 L20.2,3.8 L21.9,1.9 L22.4,6.9 Z", 1.0, false) },
            ["new"] = new (string, double, bool)[] { ("M4.45,18.47 A3.4,2.6 -22 1 0 10.75,15.93 A3.4,2.6 -22 1 0 4.45,18.47 Z", 1.0, false), ("M10.649999999999999,3.2 H10.65 A0.95,0.95 0 0 1 11.6,4.15 V16.45 A0.95,0.95 0 0 1 10.65,17.4 H10.649999999999999 A0.95,0.95 0 0 1 9.7,16.45 V4.15 A0.95,0.95 0 0 1 10.649999999999999,3.2 Z", 1.0, false), ("M10.6,3.2 C12.2,5.9 15.8,6.4 15.6,9.9 C15.5,11.2 14.8,12.3 14.2,12.9 C14.7,10.4 13.4,8.6 10.6,8.2 Z", 0.85, false), ("M12.30,16.90 A5.3,5.3 0 1 0 22.90,16.90 A5.3,5.3 0 1 0 12.30,16.90 Z M16.700000000000003,13.799999999999999 H18.5 V15.999999999999998 H20.700000000000003 V17.799999999999997 H18.5 V20.0 H16.700000000000003 V17.799999999999997 H14.500000000000002 V15.999999999999998 H16.700000000000003 Z", 1.0, true), ("M4.0,2.8 Q4.484,4.516 6.2,5.0 Q4.484,5.484 4.0,7.2 Q3.516,5.484 1.7999999999999998,5.0 Q3.516,4.516 4.0,2.8 Z", 0.7, false) },
            ["old"] = new (string, double, bool)[] { ("M1.90,13.00 A8.6,8.6 0 1 0 19.10,13.00 A8.6,8.6 0 1 0 1.90,13.00 Z M9.40,13.00 A1.1,1.1 0 1 0 11.60,13.00 A1.1,1.1 0 1 0 9.40,13.00 Z", 1.0, true), ("M7.40,13.00 A3.1,3.1 0 1 0 13.60,13.00 A3.1,3.1 0 1 0 7.40,13.00 Z M9.40,13.00 A1.1,1.1 0 1 0 11.60,13.00 A1.1,1.1 0 1 0 9.40,13.00 Z", -0.18, true), ("M10.5,6.2 A6.8,6.8 0 0 1 17.3,13 L16.3,13 A5.8,5.8 0 0 0 10.5,7.2 Z", -0.22, false), ("M4.7,13 A5.8,5.8 0 0 0 10.5,18.8 L10.5,19.8 A6.8,6.8 0 0 1 3.7,13 Z", -0.22, false), ("M13.40,5.90 A4.9,4.9 0 1 0 23.20,5.90 A4.9,4.9 0 1 0 13.40,5.90 Z M17.55,2.7 H19.05 V5.5 L20.9,6.7 L20.15,7.9 L17.55,6.3 Z", 1.0, true) },
            ["add"] = new (string, double, bool)[] { ("M12.0,4.6 H11.999999999999998 A1.4,1.4 0 0 1 13.399999999999999,6.0 V18.0 A1.4,1.4 0 0 1 11.999999999999998,19.4 H12.0 A1.4,1.4 0 0 1 10.6,18.0 V6.0 A1.4,1.4 0 0 1 12.0,4.6 Z", 1.0, false), ("M6.0,10.6 H18.0 A1.4,1.4 0 0 1 19.4,12.0 V11.999999999999998 A1.4,1.4 0 0 1 18.0,13.399999999999999 H6.0 A1.4,1.4 0 0 1 4.6,11.999999999999998 V12.0 A1.4,1.4 0 0 1 6.0,10.6 Z", 1.0, false) },
            ["import"] = new (string, double, bool)[] { ("M12.0,2.8 H12.000000000000002 A1.2,1.2 0 0 1 13.200000000000001,4.0 V12.0 A1.2,1.2 0 0 1 12.000000000000002,13.2 H12.0 A1.2,1.2 0 0 1 10.8,12.0 V4.0 A1.2,1.2 0 0 1 12.0,2.8 Z", 1.0, false), ("M7.0,10.2 Q6.4,10.9 7.0,11.5 L11.2,15.6 Q12,16.3 12.8,15.6 L17.0,11.5 Q17.6,10.9 17.0,10.2 Q16.4,9.6 15.8,10.2 L12,13.9 L8.2,10.2 Q7.6,9.6 7.0,10.2 Z", 1.0, false), ("M3.6,14.6 H5.8 V18.4 H18.2 V14.6 H20.4 V18.6 A2.2,2.2 0 0 1 18.2,20.8 H5.8 A2.2,2.2 0 0 1 3.6,18.6 Z", 0.75, false) },
            ["playlist"] = new (string, double, bool)[] { ("M4.1,5.2 H13.9 A1.1,1.1 0 0 1 15,6.300000000000001 V6.300000000000001 A1.1,1.1 0 0 1 13.9,7.4 H4.1 A1.1,1.1 0 0 1 3,6.300000000000001 V6.300000000000001 A1.1,1.1 0 0 1 4.1,5.2 Z", 0.7, false), ("M4.1,10.0 H13.9 A1.1,1.1 0 0 1 15,11.1 V11.1 A1.1,1.1 0 0 1 13.9,12.2 H4.1 A1.1,1.1 0 0 1 3,11.1 V11.1 A1.1,1.1 0 0 1 4.1,10.0 Z", 0.7, false), ("M4.1,14.8 H9.4 A1.1,1.1 0 0 1 10.5,15.9 V15.9 A1.1,1.1 0 0 1 9.4,17.0 H4.1 A1.1,1.1 0 0 1 3,15.9 V15.9 A1.1,1.1 0 0 1 4.1,14.8 Z", 0.7, false), ("M13.31,18.69 A2.9,2.3 -22 1 0 18.69,16.51 A2.9,2.3 -22 1 0 13.31,18.69 Z", 1.0, false), ("M18.799999999999997,4.6 H18.8 A0.9,0.9 0 0 1 19.7,5.5 V16.700000000000003 A0.9,0.9 0 0 1 18.8,17.6 H18.799999999999997 A0.9,0.9 0 0 1 17.9,16.700000000000003 V5.5 A0.9,0.9 0 0 1 18.799999999999997,4.6 Z", 1.0, false), ("M18.8,4.6 C20.1,6.5 22.4,6.9 22.2,9.6 C21.6,8.3 20.4,7.8 18.8,8.0 Z", 1.0, false) },
        };


        /// <summary>Sam symbol w podanym kolorze (warstwy z różnym kryciem), skalowany do rozmiaru.</summary>
        public static FrameworkElement Glyph(string kind, double size, Brush color)
        {
            var canvas = new Canvas { Width = 24, Height = 24 };
            if (Glyphs.TryGetValue(kind, out var layers))
                foreach (var (d, a, eo) in layers)
                {
                    if (a <= 0) continue;           // przyciemnienia pasowały tylko do kolorowych kafelków
                    canvas.Children.Add(new Path { Data = Geometry.Parse((eo ? "F0 " : "F1 ") + d), Fill = color, Opacity = a });
                }
            return new Viewbox
            {
                Width = size, Height = size, Child = canvas,
                Effect = new DropShadowEffect { BlurRadius = size * 0.35, ShadowDepth = 0, Opacity = 0.35, Color = color is SolidColorBrush sb ? sb.Color : Colors.White },
            };
        }

        /// <summary>
        /// Kafelek w stylu szkła Isabelle: półprzezroczysta szyba z połyskiem u góry i jasną krawędzią,
        /// symbol w kolorze akcentu z delikatną poświatą.
        /// </summary>
        public static FrameworkElement Tile(string kind, double size, Brush accent)
        {
            double r = size * 0.25;
            var g = new Grid { Width = size, Height = size };
            g.Children.Add(new Border { CornerRadius = new CornerRadius(r), Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)) });
            var sheen = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(41, 255, 255, 255), 0));
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.5));
            g.Children.Add(new Border { CornerRadius = new CornerRadius(r), Background = sheen });
            g.Children.Add(new Border { CornerRadius = new CornerRadius(r), BorderBrush = new SolidColorBrush(Color.FromArgb(56, 255, 255, 255)), BorderThickness = new Thickness(size >= 80 ? 1.5 : 1) });
            var glyph = Glyph(kind, size * 0.5, accent);
            glyph.HorizontalAlignment = HorizontalAlignment.Center;
            glyph.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(glyph);
            return g;
        }
    }
}
