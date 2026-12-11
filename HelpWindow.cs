using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace IslandPlayer
{
    /// <summary>
    /// Pomoc (F1): wszystkie skróty - globalne, w Mojej muzyce i na wyspie - oraz krótkie „Jak to działa?”.
    /// Skróty globalne pokazują to, co użytkownik ustawił, a nie tylko domyślne.
    /// </summary>
    public sealed class HelpWindow : Window
    {
        public const string Website = "https://michaelszczerbowski.github.io/Isabelle/";
        private static HelpWindow _open;

        public static void ShowWindow()
        {
            if (_open != null) { _open.Activate(); return; }
            _open = new HelpWindow();
            _open.Closed += (s, e) => _open = null;
            _open.Show();
            _open.Activate();
        }

        private HelpWindow()
        {
            Title = L.T("Isabelle – pomoc", "Isabelle – help");
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Width = 620;
            Height = 640;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
            Foreground = Brushes.White;
            UseLayoutRounding = true;

            var card = new Border { CornerRadius = new CornerRadius(26), BorderBrush = Hex("#2EFFFFFF"), BorderThickness = new Thickness(1), Margin = new Thickness(18) };
            var inner = new Grid();
            var clip = new RectangleGeometry { RadiusX = 25, RadiusY = 25 };
            inner.Clip = clip;
            inner.SizeChanged += (s, e) => clip.Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height);
            var glass = new GlassBackground();
            glass.SetColors(App.Island?.CoverImage, App.Island?.AccentColor ?? Color.FromRgb(255, 92, 160));
            inner.Children.Add(glass);
            card.Child = inner;
            Content = card;

            var root = new Grid { Margin = new Thickness(30, 24, 30, 22) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            inner.Children.Add(root);

            var head = new Grid { Background = Brushes.Transparent, Margin = new Thickness(0, 0, 0, 12) };
            head.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { } };
            head.Children.Add(new TextBlock { Text = L.T("Pomoc i skróty", "Help and shortcuts"), FontSize = 26, FontWeight = FontWeights.Bold });
            var close = new TextBlock { Text = "✕", FontSize = 15, Foreground = Hex("#B3FFFFFF"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, Padding = new Thickness(8, 2, 2, 2) };
            close.MouseLeftButtonDown += (s, e) => { e.Handled = true; Close(); };
            head.Children.Add(close);
            root.Children.Add(head);

            var body = new StackPanel();
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = body };
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            // ---- skróty globalne (działają wszędzie) ----
            body.Children.Add(Section(L.T("Skróty w całym Windowsie", "Shortcuts everywhere in Windows")));
            if (!App.Config.Hotkeys) body.Children.Add(Note(L.T("Skróty globalne są wyłączone – włączysz je w Ustawienia → System.", "Global shortcuts are off – turn them on in Settings → System.")));
            foreach (var a in Hotkey.Actions)
            {
                string keys = App.Config.Shortcuts != null && App.Config.Shortcuts.TryGetValue(a.key, out var k) && !string.IsNullOrEmpty(k) ? k : a.def;
                body.Children.Add(Row(L.T(a.pl, a.en), keys));
            }

            body.Children.Add(Section(L.T("W oknie Mojej muzyki", "In the My music window")));
            body.Children.Add(Row(L.T("Szukaj", "Search"), "Ctrl + F"));
            body.Children.Add(Row(L.T("Graj zaznaczony utwór", "Play the selected song"), "Enter"));
            body.Children.Add(Row(L.T("Przechodzenie między przyciskami", "Move between buttons"), "Tab"));
            body.Children.Add(Row(L.T("Włącz przycisk / kafelek", "Activate a button / tile"), L.T("Enter albo spacja", "Enter or Space")));
            body.Children.Add(Row(L.T("Pomoc (to okno)", "Help (this window)"), "F1"));
            body.Children.Add(Row(L.T("Zamknij okno", "Close the window"), "Esc"));

            body.Children.Add(Section(L.T("Na wyspie", "On the island")));
            body.Children.Add(Row(L.T("Pełny odtwarzacz z tekstem", "Full player with lyrics"), L.T("najedź myszką", "hover")));
            body.Children.Add(Row(L.T("Głośność", "Volume"), L.T("kółko myszy", "mouse wheel")));
            body.Children.Add(Row(L.T("Przenieś na inną krawędź", "Move to another edge"), L.T("przeciągnij", "drag")));
            body.Children.Add(Row(L.T("Menu i ustawienia", "Menu and settings"), L.T("prawy przycisk", "right-click")));

            body.Children.Add(Section(L.T("Jak to działa?", "How does it work?")));
            body.Children.Add(Faq(L.T("Skąd Isabelle wie, co gra?", "How does Isabelle know what's playing?"),
                L.T("Z Windowsa – ten sam mechanizm co przyciski multimedialne. Działa ze Spotify, przeglądarką, YouTube Music i większością odtwarzaczy.",
                    "From Windows – the same thing that powers media keys. Works with Spotify, browsers, YouTube Music and most players.")));
            body.Children.Add(Faq(L.T("Dlaczego niektóre utwory grają tylko 30 sekund?", "Why do some songs play only 30 seconds?"),
                L.T("Utwory spoza Twojej biblioteki to fragmenty z katalogu Deezera. Całe zagrasz przez Spotify Premium (połącz w ustawieniach) albo z własnych plików.",
                    "Songs outside your library are Deezer previews. Play them in full with Spotify Premium (connect in settings) or from your own files.")));
            body.Children.Add(Faq(L.T("Gdzie są moje dane?", "Where is my data?"),
                L.T("Tylko na tym komputerze, w folderze %AppData%\\Isabelle. Możesz je wyeksportować albo usunąć w Ustawienia → Prywatność.",
                    "Only on this computer, in %AppData%\\Isabelle. Export or delete it in Settings → Privacy.")));
            body.Children.Add(Faq(L.T("Isabelle się zacina albo nie działa", "Isabelle freezes or doesn't work"),
                L.T("Kliknij „Zgłoś problem” poniżej – dziennik błędów dołączy się sam.", "Click “Report a problem” below – the error log is attached automatically.")));

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            buttons.Children.Add(Pill(L.T("Strona Isabelle", "Isabelle website"), false, () => Open(Website)));
            buttons.Children.Add(Pill(L.T("Historia wersji", "Version history"), false, WhatsNewWindow.ShowHistory));
            buttons.Children.Add(Pill(L.T("Zgłoś problem", "Report a problem"), true, () => BugReportWindow.ShowWindow()));
            Grid.SetRow(buttons, 2);
            root.Children.Add(buttons);

            KeyDown += (s, e) => { if (e.Key == Key.Escape || e.Key == Key.F1) Close(); };
            A11y.ApplyTextScale(this);
        }

        private static FrameworkElement Section(string text) =>
            new TextBlock { Text = text, FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 14, 0, 8) };

        private static FrameworkElement Note(string text) =>
            new TextBlock { Text = text, FontSize = 12.5, Foreground = Hex("#B3FFFFFF"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };

        private static FrameworkElement Row(string what, string keys)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(new TextBlock { Text = what, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
            var keyRow = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var part in keys.Split('+'))
            {
                string p = part.Trim();
                if (p.Length == 0) continue;
                if (keyRow.Children.Count > 0) keyRow.Children.Add(new TextBlock { Text = "+", Foreground = Hex("#80FFFFFF"), Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center });
                keyRow.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(6), Background = Hex("#1FFFFFFF"), BorderBrush = Hex("#33FFFFFF"), BorderThickness = new Thickness(1), Padding = new Thickness(8, 2, 8, 3),
                    Child = new TextBlock { Text = p, FontSize = 12.5, FontWeight = FontWeights.SemiBold },
                });
            }
            Grid.SetColumn(keyRow, 1);
            g.Children.Add(keyRow);
            return g;
        }

        private static FrameworkElement Faq(string q, string a)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            sp.Children.Add(new TextBlock { Text = q, FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = a, FontSize = 12.5, Foreground = Hex("#B3FFFFFF"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
            return sp;
        }

        private static Border Pill(string text, bool primary, Action click)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(17), Height = 34, Padding = new Thickness(16, 0, 16, 0), Margin = new Thickness(8, 0, 0, 0), Cursor = Cursors.Hand,
                Background = primary ? Brushes.White : Hex("#26FFFFFF"),
                Child = new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = primary ? Brushes.Black : Brushes.White, VerticalAlignment = VerticalAlignment.Center },
            };
            b.MouseEnter += (s, e) => b.Opacity = 0.88;
            b.MouseLeave += (s, e) => b.Opacity = 1;
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => click();
            A11y.Make(b, text, click);
            return b;
        }

        public static void Open(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        private static SolidColorBrush Hex(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }
    }
}
