using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace IslandPlayer
{
    /// <summary>
    /// Automatyczne zgłaszanie błędów: gdy coś się wysypie, Isabelle pyta „Wysłać raport?” i jednym kliknięciem
    /// otwiera gotowe zgłoszenie (opis błędu + dziennik). Ten sam błąd - najwyżej raz na uruchomienie,
    /// a wszystkie pytania - najwyżej raz na 10 minut. Gdy program padł całkiem, pyta przy następnym starcie.
    /// </summary>
    public static class CrashReporter
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();
        private static DateTime _lastPrompt = DateTime.MinValue;
        private static bool _open;
        private static string FlagPath => Path.Combine(Settings.Folder, "crash.txt");

        /// <summary>Błąd, po którym program działa dalej.</summary>
        public static void OnError(Exception ex)
        {
            if (ex == null || App.Config == null || !App.Config.CrashPrompt) return;
            // błędy sieci i „brak internetu” to nie usterki Isabelle
            if (ex is System.Net.Http.HttpRequestException || ex is TaskCanceledException || ex is OperationCanceledException) return;
            string key = ErrorKey(ex);
            if (!Seen.Add(key) || _open || (DateTime.UtcNow - _lastPrompt).TotalMinutes < 10) return;
            _lastPrompt = DateTime.UtcNow;
            // pytamy chwilę później i poza obsługą błędu (np. gdy błąd przyszedł w trakcie rysowania okna)
            Application.Current?.Dispatcher.BeginInvoke(new Action(() => Ask(Summary(ex), false)), System.Windows.Threading.DispatcherPriority.Background);
        }

        /// <summary>Błąd, przez który program się zamyka - zapisujemy go i pytamy przy następnym uruchomieniu.</summary>
        public static void OnFatal(Exception ex)
        {
            try { File.WriteAllText(FlagPath, Summary(ex)); } catch { }
        }

        /// <summary>Przy starcie: jeśli poprzednio program padł, pytamy o raport.</summary>
        public static void AskAfterCrash()
        {
            try
            {
                if (!File.Exists(FlagPath)) return;
                string text = File.ReadAllText(FlagPath);
                File.Delete(FlagPath);
                if (!App.Config.CrashPrompt) return;
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
                t.Tick += (s, e) => { t.Stop(); Ask(text, true); };
                t.Start();
            }
            catch { }
        }

        private static string ErrorKey(Exception ex)
        {
            string frame = (ex.StackTrace ?? "").Split('\n')[0].Trim();
            return ex.GetType().FullName + "|" + frame;
        }

        private static string Summary(Exception ex)
        {
            if (ex == null) return "?";
            string trace = ex.StackTrace ?? "";
            if (trace.Length > 1500) trace = trace.Substring(0, 1500) + "…";
            return ex.GetType().Name + ": " + ex.Message + "\n" + trace;
        }

        private static void Ask(string summary, bool afterCrash)
        {
            if (_open) return;
            _open = true;
            try
            {
                var w = new Window
                {
                    Title = "Isabelle", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                    ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.Height, Width = 440, Topmost = true,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen, ShowInTaskbar = false,
                    FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"), Foreground = Brushes.White,
                };
                var sp = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
                sp.Children.Add(new TextBlock
                {
                    Text = afterCrash ? L.T("Isabelle ostatnio zamknęła się przez błąd", "Isabelle closed because of an error last time")
                                      : L.T("Coś poszło nie tak", "Something went wrong"),
                    FontSize = 19, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap,
                });
                sp.Children.Add(new TextBlock
                {
                    Text = L.T("Wyślesz raport? Pomoże to szybko naprawić problem. Dołączymy opis błędu i dziennik – bez Twoich plików i haseł.",
                               "Send a report? It helps fix the problem quickly. We'll attach the error and the log – none of your files or passwords."),
                    FontSize = 13, Foreground = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 16),
                });
                var never = new CheckBox { Content = L.T("Nie pytaj więcej", "Don't ask again"), Foreground = new SolidColorBrush(Color.FromArgb(170, 255, 255, 255)), FontSize = 12.5, Margin = new Thickness(0, 0, 0, 16) };
                sp.Children.Add(never);
                var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                Border Btn(string text, bool primary, Action click)
                {
                    var b = new Border
                    {
                        CornerRadius = new CornerRadius(17), Height = 34, Padding = new Thickness(18, 0, 18, 0), Margin = new Thickness(8, 0, 0, 0), Cursor = Cursors.Hand,
                        Background = primary ? Brushes.White : new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)),
                        Child = new TextBlock { Text = text, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = primary ? Brushes.Black : Brushes.White, VerticalAlignment = VerticalAlignment.Center },
                    };
                    b.MouseLeftButtonUp += (s, e) => click();
                    A11y.Make(b, text, click);
                    return b;
                }
                void Finish()
                {
                    if (never.IsChecked == true) { App.Config.CrashPrompt = false; App.Config.Save(); }
                    w.Close();
                }
                row.Children.Add(Btn(L.T("Nie teraz", "Not now"), false, Finish));
                row.Children.Add(Btn(L.T("Wyślij raport", "Send report"), true, () =>
                {
                    Finish();
                    BugReportWindow.ShowWindow(L.T("Isabelle sama wykryła błąd:\n", "Isabelle detected an error:\n") + summary +
                                               L.T("\n\nCo robiłeś, gdy to się stało? ", "\n\nWhat were you doing when it happened? "));
                }));
                sp.Children.Add(row);
                w.Content = new Border
                {
                    CornerRadius = new CornerRadius(22), Background = new SolidColorBrush(Color.FromArgb(242, 20, 20, 24)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)), BorderThickness = new Thickness(1), Margin = new Thickness(12), Child = sp,
                };
                w.KeyDown += (s, e) => { if (e.Key == Key.Escape) Finish(); };
                w.Closed += (s, e) => _open = false;
                w.Show();
            }
            catch (Exception ex) { _open = false; Log.Info("raport: " + ex.Message); }
        }
    }
}
