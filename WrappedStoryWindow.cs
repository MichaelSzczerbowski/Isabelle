using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Media.Effects;
using Windows.ApplicationModel.DataTransfer;
using Windows.Media.Core;
using Windows.Storage;

namespace IslandPlayer
{
    /// <summary>
    /// Wrapped jako pionowy filmik w stylu TikToka / relacji: odtwarza się na ekranie z muzyką w tle.
    /// Kliknięcie w prawą połowę = następna plansza, w lewą = poprzednia.
    /// Na końcu: zapis jako MP4 (do wrzucenia na TikToka / Instagram), statystyki albo jeszcze raz.
    /// </summary>
    public sealed class WrappedStoryWindow : Window
    {
        private static WrappedStoryWindow _current;

        /// <summary>Zbiera dane i pokazuje filmik. Nic nie robi, gdy w tym okresie nic nie grało.</summary>
        public static async Task ShowAsync(string period)
        {
            if (_current != null) { _current.Activate(); return; }
            WrappedVideo.Data d;
            try { d = await WrappedVideo.LoadAsync(period); }
            catch (Exception ex) { Log.Error(ex); return; }
            if (d == null) return;
            _current = new WrappedStoryWindow(d, period);
            _current.Closed += (s, e) => _current = null;
            _current.Show();
            _current.Activate();
        }

        private sealed class StoryCanvas : FrameworkElement
        {
            public WrappedVideo.Data Data;
            public double Time;
            protected override void OnRender(DrawingContext dc)
            {
                if (Data == null || ActualWidth <= 0) return;
                double k = ActualWidth / WrappedVideo.W;
                dc.PushTransform(new ScaleTransform(k, k));
                WrappedVideo.Draw(dc, Data, Time);
                dc.Pop();
            }
        }

        private readonly WrappedVideo.Data _data;
        private readonly string _period;
        private readonly StoryCanvas _canvas = new StoryCanvas();
        private readonly Grid _bars = new Grid { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(14, 12, 44, 0), Height = 3 };
        private readonly Border[] _fills = new Border[5];
        private readonly StackPanel _end = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 40), Opacity = 0 };
        private readonly TextBlock _status = new TextBlock { FontSize = 13, Foreground = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0), TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
        private readonly Stopwatch _clock = new Stopwatch();
        private double _offset;                 // przeskoki między planszami
        private Windows.Media.Playback.MediaPlayer _music;
        private bool _exporting, _closed;
        private string _savedPath;              // filmik już zapisany - drugi raz nie renderujemy

        private WrappedStoryWindow(WrappedVideo.Data d, string period)
        {
            _data = d;
            _period = period;
            _canvas.Data = d;
            Title = "Isabelle Wrapped";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = true;
            Topmost = true;
            UseLayoutRounding = true;
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
            Foreground = Brushes.White;
            var wa = SystemParameters.WorkArea;
            Height = Math.Round(wa.Height * 0.88);
            Width = Math.Round(Height * 9 / 16) + 0;
            Left = wa.Left + (wa.Width - Width) / 2;
            Top = wa.Top + (wa.Height - Height) / 2;

            var root = new Grid();
            var card = new Border
            {
                CornerRadius = new CornerRadius(28), ClipToBounds = true, Margin = new Thickness(16),
                Background = new SolidColorBrush(Color.FromRgb(12, 12, 16)),
                Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 6, Opacity = 0.55, Direction = 270, Color = Colors.Black },
            };
            root.Children.Add(card);
            var inner = new Grid();
            card.Child = inner;
            card.Loaded += (s, e) => inner.Clip = new RectangleGeometry(new Rect(0, 0, card.ActualWidth, card.ActualHeight), 28, 28);
            card.SizeChanged += (s, e) => inner.Clip = new RectangleGeometry(new Rect(0, 0, card.ActualWidth, card.ActualHeight), 28, 28);
            inner.Children.Add(_canvas);

            // paski postępu jak w relacjach
            for (int i = 0; i < 5; i++)
            {
                _bars.ColumnDefinitions.Add(new ColumnDefinition());
                var track = new Border { CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), Margin = new Thickness(2, 0, 2, 0) };
                _fills[i] = new Border { CornerRadius = new CornerRadius(1.5), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
                track.Child = _fills[i];
                Grid.SetColumn(track, i);
                _bars.Children.Add(track);
            }
            inner.Children.Add(_bars);

            var close = new TextBlock { Text = "✕", FontSize = 17, Foreground = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 12, 0), Padding = new Thickness(8, 2, 4, 4), Cursor = Cursors.Hand };
            close.MouseLeftButtonDown += (s, e) => { e.Handled = true; Close(); };
            inner.Children.Add(close);

            // na koniec: zapisz / statystyki / jeszcze raz
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            row.Children.Add(Button(L.T("Udostępnij", "Share"), true, Share));
            row.Children.Add(Button(L.T("Zapisz", "Save"), false, Save));
            row.Children.Add(Button(L.T("Jeszcze raz", "Replay"), false, Replay));
            _end.Children.Add(row);
            var stats = new TextBlock { Text = L.T("Zobacz wszystkie statystyki", "See all stats"), FontSize = 13, Foreground = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0), Cursor = Cursors.Hand, TextDecorations = TextDecorations.Underline };
            stats.MouseLeftButtonDown += (s, e) => { e.Handled = true; WrappedWindow.ShowPeriod(_period); Close(); };
            _end.Children.Add(stats);
            _end.Children.Add(_status);
            _end.IsHitTestVisible = false;
            inner.Children.Add(_end);

            Content = root;

            // kliknięcie: prawa połowa = dalej, lewa = wstecz
            _canvas.MouseLeftButtonDown += (s, e) =>
            {
                double t = Now();
                if (t >= WrappedVideo.Duration) return;
                int scene = (int)(t / WrappedVideo.SceneLen);
                bool next = e.GetPosition(_canvas).X > _canvas.ActualWidth * 0.35;
                double target = next ? (scene + 1) * WrappedVideo.SceneLen : Math.Max(0, (t - scene * WrappedVideo.SceneLen < 0.6 ? scene - 1 : scene) * WrappedVideo.SceneLen);
                _offset += Math.Min(WrappedVideo.Duration - 0.05, target) - t;
            };
            MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == root) try { DragMove(); } catch { } };
            KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) Close();
                else if (e.Key == Key.Right || e.Key == Key.Space) _offset += Math.Min(WrappedVideo.Duration - 0.05, ((int)(Now() / WrappedVideo.SceneLen) + 1) * WrappedVideo.SceneLen) - Now();
            };

            Loaded += (s, e) => { StartMusic(); _clock.Start(); CompositionTarget.Rendering += OnFrame; };
            Closed += (s, e) =>
            {
                _closed = true;
                CompositionTarget.Rendering -= OnFrame;
                try { _music?.Pause(); _music?.Dispose(); } catch { }
                if (!_exporting) WrappedVideo.Cleanup(_data);
                App.TrimMemorySoon();
            };
        }

        private Border Button(string text, bool primary, Action click)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(20), Padding = new Thickness(18, 9, 18, 10), Margin = new Thickness(5, 0, 5, 0), Cursor = Cursors.Hand,
                Background = primary ? Brushes.White : new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
                Child = new TextBlock { Text = text, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = primary ? Brushes.Black : Brushes.White },
            };
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; click(); };
            return b;
        }

        private double Now() => _clock.Elapsed.TotalSeconds + _offset;

        private void OnFrame(object sender, EventArgs e)
        {
            double t = Math.Min(Now(), WrappedVideo.Duration);
            _canvas.Time = t;
            _canvas.InvalidateVisual();
            for (int i = 0; i < 5; i++)
            {
                double p = Math.Clamp((t - i * WrappedVideo.SceneLen) / WrappedVideo.SceneLen, 0, 1);
                var track = (FrameworkElement)_fills[i].Parent;
                _fills[i].Width = track.ActualWidth * p;
            }
            // koniec: przyciski się pojawiają, muzyka cichnie
            double endIn = Math.Clamp((Now() - (WrappedVideo.Duration - 1.2)) / 0.6, 0, 1);
            _end.Opacity = endIn;
            _end.IsHitTestVisible = endIn > 0.5;
            if (_music != null)
            {
                double tail = Now() - WrappedVideo.Duration;
                _music.Volume = tail <= 0 ? 0.8 : Math.Max(0, 0.8 - tail / 3 * 0.8);
                if (tail > 3.2) { try { _music.Pause(); } catch { } }
            }
        }

        private void StartMusic(bool restart = false)
        {
            if (_data.Audio == null) return;
            try
            {
                if (_music == null)
                {
                    _music = new Windows.Media.Playback.MediaPlayer { Volume = 0.8 };
                    _music.CommandManager.IsEnabled = false;   // nie zabiera klawiszy multimedialnych
                    _music.Source = MediaSource.CreateFromUri(new Uri(_data.Audio));
                    _music.MediaOpened += (s, e) => Seek();
                }
                else Seek();
                _music.Play();
            }
            catch (Exception ex) { Log.Info("wrapped story: muzyka - " + ex.Message); }
        }

        private void Seek()
        {
            try
            {
                var len = _music.PlaybackSession.NaturalDuration;
                _music.PlaybackSession.Position = len.TotalSeconds > WrappedVideo.Duration + 40 ? TimeSpan.FromSeconds(len.TotalSeconds * 0.3) : TimeSpan.Zero;
            }
            catch { }
        }

        private void Replay()
        {
            if (_exporting) return;
            _offset = 0;
            _clock.Restart();
            _status.Text = "";
            if (_music != null) { _music.Volume = 0.8; StartMusic(); }
        }

        /// <summary>Renderuje MP4 (raz) i zwraca ścieżkę, null przy błędzie.</summary>
        private async Task<string> Export()
        {
            if (_savedPath != null && System.IO.File.Exists(_savedPath)) return _savedPath;
            if (_exporting) return null;
            _exporting = true;
            try
            {
                _savedPath = await WrappedVideo.ExportAsync(_data, (p, msg) => { if (!_closed) _status.Text = msg + "  " + Math.Round(p * 100) + "%"; });
                return _savedPath;
            }
            catch (Exception ex)
            {
                Log.Error(ex);
                if (!_closed) _status.Text = ex is InvalidOperationException ? ex.Message : L.T("Nie udało się zapisać filmiku.", "Couldn't save the video.");
                return null;
            }
            finally
            {
                _exporting = false;
                if (_closed) WrappedVideo.Cleanup(_data);
            }
        }

        private async void Save()
        {
            string path = await Export();
            if (path == null) return;
            if (!_closed) _status.Text = L.T("Zapisano w Wideo → Isabelle Wrapped", "Saved to Videos → Isabelle Wrapped");
            WrappedVideo.Reveal(path);
        }

        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("3A3DCD6C-3EAB-43DC-BCDE-45671CE800C8"),
         System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDataTransferManagerInterop
        {
            IntPtr GetForWindow([System.Runtime.InteropServices.In] IntPtr appWindow, [System.Runtime.InteropServices.In] ref Guid riid);
            void ShowShareUIForWindow(IntPtr appWindow);
        }
        private static Guid DtmIid = new Guid(0xa5caee9b, 0x8708, 0x49d1, 0x8d, 0x36, 0x67, 0xd2, 0x5a, 0x8d, 0xa0, 0x0c);

        /// <summary>
        /// Okno „Udostępnij” z Windowsa: WhatsApp, Messenger, poczta, wysyłanie na telefon (Łącze z telefonem),
        /// udostępnianie w pobliżu - stamtąd filmik ląduje np. na story na Instagramie.
        /// </summary>
        private async void Share()
        {
            string path = await Export();
            if (path == null || _closed) return;
            try
            {
                var file = await StorageFile.GetFileFromPathAsync(path);
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                Topmost = false;                                   // okno udostępniania ma być nad filmikiem
                var interop = DataTransferManager.As<IDataTransferManagerInterop>();
                var dtm = WinRT.MarshalInterface<DataTransferManager>.FromAbi(interop.GetForWindow(hwnd, DtmIid));
                void OnRequested(DataTransferManager sender, DataRequestedEventArgs args)
                {
                    sender.DataRequested -= OnRequested;
                    var data = args.Request.Data;
                    data.Properties.Title = "Isabelle Wrapped";
                    data.Properties.Description = L.T("Mój Wrapped z Isabelle", "My Isabelle Wrapped");
                    data.SetStorageItems(new IStorageItem[] { file });
                }
                dtm.DataRequested += OnRequested;
                interop.ShowShareUIForWindow(hwnd);
                _status.Text = L.T("Na story na Instagramie: wyślij filmik na telefon i wrzuć go z galerii.", "For an Instagram story: send the video to your phone and post it from the gallery.");
            }
            catch (Exception ex)
            {
                Log.Error(ex);
                _status.Text = L.T("Nie udało się otworzyć udostępniania – filmik jest w Wideo → Isabelle Wrapped.", "Couldn't open sharing – the video is in Videos → Isabelle Wrapped.");
                WrappedVideo.Reveal(path);
            }
        }
    }
}
