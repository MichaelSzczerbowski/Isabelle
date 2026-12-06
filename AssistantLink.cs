using System;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;

namespace IslandPlayer
{
    /// <summary>
    /// Połączenie z asystentką głosową Isabell (Python). Isabell zapisuje swój stan do pliku
    /// %LOCALAPPDATA%\Isabell\island.json, a wyspa go pokazuje: słucha / myśli / mówi + tekst.
    /// Sprawdzamy tylko datę zmiany pliku, więc gdy Isabell nie działa, to praktycznie nic nie kosztuje.
    /// </summary>
    public sealed class AssistantLink
    {
        public static readonly string StatePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Isabell", "island.json");

        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        private DateTime _lastWrite;
        private DateTime _updated;

        /// <summary>idle / listening / thinking / speaking / alert</summary>
        public string State { get; private set; } = "idle";
        public string Label { get; private set; } = "";
        public string Text { get; private set; } = "";

        public event Action Changed;

        public AssistantLink()
        {
            _timer.Tick += (s, e) => Poll();
            _timer.Start();
        }

        /// <summary>Isabell coś robi (stan odświeżony w ciągu ostatnich 30 s).</summary>
        public bool Active => State != "idle" && (DateTime.UtcNow - _updated).TotalSeconds < 30;

        private void Poll()
        {
            try
            {
                var fi = new FileInfo(StatePath);
                if (!fi.Exists || fi.LastWriteTimeUtc == _lastWrite)
                {
                    if (State != "idle" && !Active) { State = "idle"; Changed?.Invoke(); }
                    return;
                }
                _lastWrite = fi.LastWriteTimeUtc;
                string json;
                using (var fs = new FileStream(StatePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(fs))
                    json = r.ReadToEnd();
                using (var doc = JsonDocument.Parse(json))
                {
                    var root = doc.RootElement;
                    State = Str(root, "state", "idle");
                    Label = Str(root, "label", "");
                    Text = Str(root, "text", "");
                }
                _updated = DateTime.UtcNow;
                Changed?.Invoke();
            }
            catch
            {
                // plik właśnie się zapisuje – spróbujemy za chwilę
                _lastWrite = DateTime.MinValue;
            }
        }

        private static string Str(JsonElement root, string name, string fallback) =>
            root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;
    }
}
