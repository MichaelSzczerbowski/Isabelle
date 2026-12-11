using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace IslandPlayer
{
    /// <summary>Panel korektora w stylu Isabelle: włącznik, gotowe ustawienia i 10 suwaków.</summary>
    public static class EqualizerPanel
    {
        private const double SliderH = 132, Thumb = 14;

        /// <param name="owner">okno dla okienka z nazwą (panel siedzi w wyskakującym menu)</param>
        /// <param name="reopen">otwiera panel ponownie (menu zamyka się, gdy pokazujemy okienko z nazwą)</param>
        public static FrameworkElement Build(Brush accent, Window owner = null, Action reopen = null)
        {
            var root = new StackPanel { Width = 440, Margin = new Thickness(10, 8, 10, 10) };

            // ---- nagłówek z włącznikiem ----
            var head = new Grid { Margin = new Thickness(2, 0, 0, 2) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var titles = new StackPanel();
            titles.Children.Add(new TextBlock { Text = L.T("Korektor dźwięku", "Equalizer"), FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            titles.Children.Add(new TextBlock { Text = L.T("Działa w Mojej muzyce", "Works in My music"), FontSize = 12, Foreground = Hex("#80FFFFFF"), Margin = new Thickness(0, 2, 0, 0) });
            head.Children.Add(titles);
            var toggle = Toggle(accent, Equalizer.Enabled, on => Equalizer.SetEnabled(on));
            Grid.SetColumn(toggle.Item1, 1);
            head.Children.Add(toggle.Item1);
            root.Children.Add(head);

            // ---- gotowe ustawienia ----
            var chips = new WrapPanel { Margin = new Thickness(0, 12, 0, 6) };
            root.Children.Add(chips);
            // pod gotowcami: „Własne ustawienie · Zapisz jako…” albo przy własnym gotowcu „Zmień nazwę · Usuń”
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 4) };
            root.Children.Add(actions);

            string AskName(string title, string initial, string ok)
            {
                string n = InputDialog.Ask(owner ?? Application.Current?.MainWindow, title, initial, ok);
                reopen?.Invoke();
                return n;
            }

            // ---- suwaki ----
            var bands = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            var sliders = new List<Action>();
            for (int i = 0; i < Equalizer.Bands.Length; i++)
            {
                bands.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var col = Band(i, accent, out var refresh);
                Grid.SetColumn(col, i);
                bands.Children.Add(col);
                sliders.Add(refresh);
            }
            var bandsHost = new Grid();
            // linia zera
            bandsHost.Children.Add(new Border
            {
                Height = 1, Background = Hex("#1FFFFFFF"), VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(6, 6 + 18 + SliderH / 2, 6, 0), IsHitTestVisible = false,
            });
            bandsHost.Children.Add(bands);
            root.Children.Add(bandsHost);

            // ---- efekty: bas, wokal, przestrzeń ----
            var fx = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            fx.Children.Add(new Border { Height = 1, Background = Hex("#1AFFFFFF"), Margin = new Thickness(2, 0, 2, 10) });
            fx.Children.Add(new TextBlock { Text = L.T("Efekty", "Effects"), FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(2, 0, 0, 6) });
            var fxRefresh = new List<Action>
            {
                EffectRow(fx, accent, L.T("Wzmocnienie basu", "Bass boost"), L.T("mocniejszy, głębszy dół", "deeper, punchier low end"),
                    Equalizer.MaxBass, () => Equalizer.Bass, (v, save) => Equalizer.SetEffect("bass", v, save), v => v < 0.05 ? L.T("wył.", "off") : "+" + v.ToString("0.#") + " dB"),
                EffectRow(fx, accent, L.T("Wzmocnienie wokalu", "Vocal boost"), L.T("głos bardziej z przodu, wyraźniejsze słowa", "voice up front, clearer words"),
                    Equalizer.MaxVocal, () => Equalizer.Vocal, (v, save) => Equalizer.SetEffect("vocal", v, save), v => v < 0.05 ? L.T("wył.", "off") : "+" + v.ToString("0.#") + " dB"),
                EffectRow(fx, accent, L.T("Dźwięk przestrzenny", "Spatial sound"), L.T("do słuchawek: szersza scena, muzyka przed Tobą, nie w głowie", "for headphones: wider stage, music in front of you, not inside your head"),
                    1, () => Equalizer.Spatial, (v, save) => Equalizer.SetEffect("spatial", v, save), v => v < 0.01 ? L.T("wył.", "off") : Math.Round(v * 100) + "%"),
            };
            // karaoke: wyciszenie wokalu
            var kRow = new Grid { Margin = new Thickness(2, 4, 2, 4) };
            kRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            kRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var kLabels = new StackPanel();
            kLabels.Children.Add(new TextBlock { Text = L.T("Karaoke – bez wokalu", "Karaoke – no vocals"), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White });
            kLabels.Children.Add(new TextBlock { Text = L.T("wycisza głos, zostaje muzyka – śpiewaj z tekstem", "mutes the voice, keeps the music – sing along with the lyrics"), FontSize = 11, Foreground = Hex("#80FFFFFF") });
            kRow.Children.Add(kLabels);
            var kToggle = Toggle(accent, Equalizer.Karaoke, on => Equalizer.SetKaraoke(on));
            Grid.SetColumn(kToggle.Item1, 1);
            kRow.Children.Add(kToggle.Item1);
            fx.Children.Add(kRow);
            fxRefresh.Add(() => kToggle.Item2(Equalizer.Karaoke));
            root.Children.Add(fx);

            void Refresh()
            {
                chips.Children.Clear();
                string key = Equalizer.PresetKey;
                foreach (var p in Equalizer.Presets)
                {
                    string k = p.key;
                    chips.Children.Add(Chip(L.T(p.pl, p.en), k == key, accent, () => Equalizer.SetPreset(k)));
                }
                // „Własne” - Twoje ustawienie suwaków; ruszenie suwaka zawsze zapisuje się tutaj
                chips.Children.Add(Chip(L.T("Własne", "Custom"), key == "custom", accent, () => Equalizer.SetPreset("custom")));
                // nazwane własne gotowce - z gwiazdką
                foreach (var u in Equalizer.UserPresets)
                {
                    string k = Equalizer.UserPrefix + u.Name;
                    chips.Children.Add(Chip("★ " + u.Name, string.Equals(k, key, StringComparison.CurrentCultureIgnoreCase), accent, () => Equalizer.SetPreset(k)));
                }

                actions.Children.Clear();
                if (key == "custom")
                {
                    actions.Children.Add(ResetButton(() => Equalizer.ResetCustom()));
                    actions.Children.Add(new TextBlock { Text = L.T("Niezapisane znika po wyborze innego", "Unsaved changes vanish when you pick another"), FontSize = 11.5, Foreground = Hex("#80FFFFFF"), VerticalAlignment = VerticalAlignment.Center });
                    actions.Children.Add(Dot());
                    actions.Children.Add(Link(L.T("Zapisz…", "Save…"), accent, () =>
                    {
                        string n = AskName(L.T("Nazwa ustawienia korektora", "Equalizer preset name"), "", L.T("Zapisz", "Save"));
                        if (!string.IsNullOrWhiteSpace(n)) Equalizer.SaveUserPreset(n);
                    }));
                }
                else if (key.StartsWith(Equalizer.UserPrefix))
                {
                    string name = key.Substring(Equalizer.UserPrefix.Length);
                    actions.Children.Add(Link(L.T("Zmień nazwę", "Rename"), Hex("#B3FFFFFF"), () =>
                    {
                        string n = AskName(L.T("Zmień nazwę ustawienia", "Rename preset"), name, L.T("Zapisz", "Save"));
                        if (!string.IsNullOrWhiteSpace(n)) Equalizer.RenameUserPreset(name, n);
                    }));
                    actions.Children.Add(Dot());
                    actions.Children.Add(Link(L.T("Usuń", "Delete"), Hex("#FF6961"), () => Equalizer.DeleteUserPreset(name)));
                }
                actions.Visibility = actions.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                foreach (var r in sliders) r();
                foreach (var r in fxRefresh) r();
                bool on = Equalizer.Enabled;
                bandsHost.Opacity = chips.Opacity = actions.Opacity = on ? 1 : 0.4;
                bandsHost.IsHitTestVisible = chips.IsHitTestVisible = actions.IsHitTestVisible = on;
                toggle.Item2(on);
            }
            Action changed = () => root.Dispatcher.BeginInvoke(new Action(Refresh));
            Equalizer.Changed += changed;
            root.Unloaded += (s, e) => Equalizer.Changed -= changed;
            Refresh();
            return root;
        }

        /// <summary>Jedno pasmo: wartość w dB, pionowy suwak, częstotliwość.</summary>
        private static FrameworkElement Band(int band, Brush accent, out Action refresh)
        {
            var col = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var val = new TextBlock { FontSize = 10.5, Foreground = Hex("#99FFFFFF"), HorizontalAlignment = HorizontalAlignment.Center, Height = 18 };
            col.Children.Add(val);

            var canvas = new Canvas { Width = 30, Height = SliderH, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            var track = new Border { Width = 4, Height = SliderH - Thumb, CornerRadius = new CornerRadius(2), Background = Hex("#26FFFFFF") };
            Canvas.SetLeft(track, 13);
            Canvas.SetTop(track, Thumb / 2);
            var fill = new Border { Width = 4, CornerRadius = new CornerRadius(2), Background = accent };
            Canvas.SetLeft(fill, 13);
            var knob = new Ellipse
            {
                Width = Thumb, Height = Thumb, Fill = Brushes.White,
                Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 1, Opacity = 0.5, Color = Colors.Black },
            };
            Canvas.SetLeft(knob, 8);
            canvas.Children.Add(track);
            canvas.Children.Add(fill);
            canvas.Children.Add(knob);
            col.Children.Add(canvas);
            col.Children.Add(new TextBlock { Text = Equalizer.BandLabels[band], FontSize = 11, Foreground = Hex("#B3FFFFFF"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });

            double Y(double db) => (1 - (db + Equalizer.MaxDb) / (2 * Equalizer.MaxDb)) * (SliderH - Thumb) + Thumb / 2;
            void Paint(double db)
            {
                double y = Y(db), mid = Y(0);
                Canvas.SetTop(knob, y - Thumb / 2);
                Canvas.SetTop(fill, Math.Min(y, mid));
                fill.Height = Math.Abs(y - mid);
                val.Text = (db > 0 ? "+" : "") + db.ToString(Math.Abs(db % 1) > 0.01 ? "0.0" : "0");
            }
            refresh = () => Paint(Equalizer.Gains[band]);

            double FromY(double y) => Math.Clamp((1 - (y - Thumb / 2) / (SliderH - Thumb)) * 2 * Equalizer.MaxDb - Equalizer.MaxDb, -Equalizer.MaxDb, Equalizer.MaxDb);
            canvas.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                if (e.ClickCount == 2) { Equalizer.SetBand(band, 0); Equalizer.SaveCustom(); return; }     // dwuklik = zero
                canvas.CaptureMouse();
                Equalizer.SetBand(band, FromY(e.GetPosition(canvas).Y));
            };
            canvas.MouseMove += (s, e) => { if (canvas.IsMouseCaptured) Equalizer.SetBand(band, FromY(e.GetPosition(canvas).Y)); };
            canvas.MouseLeftButtonUp += (s, e) =>
            {
                if (!canvas.IsMouseCaptured) return;
                canvas.ReleaseMouseCapture();
                Equalizer.SaveCustom();
            };
            canvas.MouseWheel += (s, e) =>
            {
                e.Handled = true;
                Equalizer.SetBand(band, Equalizer.Gains[band] + (e.Delta > 0 ? 0.5 : -0.5));
                Equalizer.SaveCustom();
            };
            return col;
        }

        /// <summary>Efekt: nazwa i opis, wartość po prawej, poziomy suwak (dwuklik = wyłącz, kółko myszy = drobne zmiany).</summary>
        private static Action EffectRow(Panel host, Brush accent, string name, string sub, double max, Func<double> get, Action<double, bool> set, Func<double, string> fmt)
        {
            const double W = 416, H = 22, K = 14;
            var row = new StackPanel { Margin = new Thickness(2, 4, 2, 8) };
            var top = new Grid();
            var labels = new StackPanel();
            labels.Children.Add(new TextBlock { Text = name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White });
            labels.Children.Add(new TextBlock { Text = sub, FontSize = 11, Foreground = Hex("#80FFFFFF"), TextTrimming = TextTrimming.CharacterEllipsis });
            top.Children.Add(labels);
            var val = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Hex("#CCFFFFFF"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
            top.Children.Add(val);
            row.Children.Add(top);

            var canvas = new Canvas { Width = W, Height = H, Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 4, 0, 0) };
            var track = new Border { Width = W - K, Height = 4, CornerRadius = new CornerRadius(2), Background = Hex("#26FFFFFF") };
            Canvas.SetLeft(track, K / 2); Canvas.SetTop(track, H / 2 - 2);
            var fill = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = accent };
            Canvas.SetLeft(fill, K / 2); Canvas.SetTop(fill, H / 2 - 2);
            var knob = new Ellipse { Width = K, Height = K, Fill = Brushes.White, Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 1, Opacity = 0.5, Color = Colors.Black } };
            Canvas.SetTop(knob, H / 2 - K / 2);
            canvas.Children.Add(track); canvas.Children.Add(fill); canvas.Children.Add(knob);
            row.Children.Add(canvas);
            host.Children.Add(row);

            void Paint()
            {
                double v = get(), x = v / max * (W - K);
                Canvas.SetLeft(knob, x);
                fill.Width = Math.Max(0, x);
                val.Text = fmt(v);
            }
            double FromX(double x) => Math.Clamp((x - K / 2) / (W - K), 0, 1) * max;
            canvas.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                if (e.ClickCount == 2) { set(0, true); return; }
                canvas.CaptureMouse();
                set(FromX(e.GetPosition(canvas).X), false);
            };
            canvas.MouseMove += (s, e) => { if (canvas.IsMouseCaptured) set(FromX(e.GetPosition(canvas).X), false); };
            canvas.MouseLeftButtonUp += (s, e) => { if (!canvas.IsMouseCaptured) return; canvas.ReleaseMouseCapture(); set(get(), true); };
            canvas.MouseWheel += (s, e) => { e.Handled = true; set(get() + (e.Delta > 0 ? 1 : -1) * max / 24, true); };
            Paint();
            return Paint;
        }

        /// <summary>Okrągły przycisk ze strzałką w kółku - zeruje suwaki „Własnego”.</summary>
        private static Border ResetButton(Action click)
        {
            var b = new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Hex("#1FFFFFFF"), Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = L.T("Wyzeruj suwaki", "Reset sliders"),
                Child = new Path
                {
                    Data = Geometry.Parse("M4,12 A8,8 0 1 0 6.4,6.3 M6.4,2 V6.3 H10.7"), Stroke = Brushes.White, StrokeThickness = 2,
                    Width = 11, Height = 11, Stretch = Stretch.Uniform, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            };
            b.MouseEnter += (s, e) => b.Background = Hex("#33FFFFFF");
            b.MouseLeave += (s, e) => b.Background = Hex("#1FFFFFFF");
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => click();
            return b;
        }

        private static TextBlock Dot() =>
            new TextBlock { Text = "·", FontSize = 12, Foreground = Hex("#59FFFFFF"), Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };

        /// <summary>Tekstowy przycisk (bez tła), podkreśla się po najechaniu.</summary>
        private static TextBlock Link(string text, Brush fg, Action click)
        {
            var t = new TextBlock { Text = text, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = fg, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            t.MouseEnter += (s, e) => t.TextDecorations = TextDecorations.Underline;
            t.MouseLeave += (s, e) => t.TextDecorations = null;
            t.MouseLeftButtonDown += (s, e) => e.Handled = true;
            t.MouseLeftButtonUp += (s, e) => click();
            return t;
        }

        private static Border Chip(string text, bool selected, Brush accent, Action click)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 5, 12, 6), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand,
                Background = selected ? accent : Hex("#1AFFFFFF"),
                Child = new TextBlock { Text = text, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = selected ? Brushes.Black : Brushes.White },
            };
            b.MouseEnter += (s, e) => b.Opacity = 0.85;
            b.MouseLeave += (s, e) => b.Opacity = 1;
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => click();
            return b;
        }

        /// <summary>Przełącznik jak w iOS; zwraca element i funkcję do odświeżenia stanu.</summary>
        private static (FrameworkElement, Action<bool>) Toggle(Brush accent, bool initial, Action<bool> changed)
        {
            bool state = initial;
            var knob = new Ellipse { Width = 18, Height = 18, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2) };
            var b = new Border { Width = 42, Height = 24, CornerRadius = new CornerRadius(12), Cursor = Cursors.Hand, Child = knob, VerticalAlignment = VerticalAlignment.Center };
            void Paint(bool on)
            {
                state = on;
                b.Background = on ? accent : Hex("#33FFFFFF");
                knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            }
            Paint(initial);
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => { Paint(!state); changed(state); };
            return (b, Paint);
        }

        private static SolidColorBrush Hex(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }
    }
}
