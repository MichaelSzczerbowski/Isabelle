using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace IslandPlayer
{
    /// <summary>Ustawienia zapisywane w %APPDATA%\Isabelle\settings.json</summary>
    public sealed class Settings
    {
        public bool FirstRun { get; set; } = true;

        // odtwarzacz
        public bool Lyrics { get; set; } = true;
        public bool AlbumBackground { get; set; } = true;
        /// <summary>Tło rozwiniętej wyspy: cover (rozmyta okładka), liquid (liquid glass w kolorach okładki), none. "" = wg AlbumBackground.</summary>
        public string IslandBackground { get; set; } = "";
        [System.Text.Json.Serialization.JsonIgnore]
        public string IslandBackgroundEffective => !string.IsNullOrEmpty(IslandBackground) ? IslandBackground : AlbumBackground ? "cover" : "none";
        /// <summary>Przenikanie utworów w Mojej muzyce (sekundy, 0 = wyłączone).</summary>
        public int Crossfade { get; set; }
        /// <summary>Auto-DJ: przejścia dopasowane do tempa (16 uderzeń), bez ciszy na początku i końcu, losowanie wg tempa.</summary>
        public bool AutoDj { get; set; }
        /// <summary>Raz na dobę sprawdzaj nowe wydania najczęściej słuchanych wykonawców.</summary>
        public bool NewReleases { get; set; } = true;
        /// <summary>Po końcu playlisty w Mojej muzyce graj podobne piosenki.</summary>
        public bool Autoplay { get; set; } = true;
        /// <summary>Isabelle w telefonie (aplikacja webowa w domowym Wi-Fi).</summary>
        public bool CompanionEnabled { get; set; }
        public string CompanionKey { get; set; } = "";
        /// <summary>Powiadomienia o koncertach najczęściej słuchanych wykonawców (Ticketmaster).</summary>
        public bool Concerts { get; set; } = true;
        public string TicketmasterKey { get; set; } = "";
        /// <summary>Miasta oddzielone przecinkami ("" = cały kraj).</summary>
        public string ConcertCities { get; set; } = "";
        public string ConcertCountry { get; set; } = "PL";
        /// <summary>Rozmyta okładka w tle powoli płynie (jak w Apple Music na Macu).</summary>
        public bool AnimatedBackground { get; set; } = true;
        public bool Glow { get; set; } = true;
        public bool TrackToast { get; set; } = true;
        /// <summary>Tytuł piosenki na środku małej wyspy.</summary>
        public bool CompactTitle { get; set; }
        /// <summary>Zawsze mała kropka; pełny odtwarzacz dopiero po kliknięciu.</summary>
        public bool DotMode { get; set; }
        /// <summary>off / breathe / beat / strong</summary>
        public string CoverAnimation { get; set; } = "beat";
        /// <summary>hide / dot / clock</summary>
        public string IdleMode { get; set; } = "dot";

        // dźwięk
        public bool WheelVolume { get; set; } = true;
        /// <summary>Kółko zmienia głośność samego odtwarzacza (np. Spotify), a nie całego komputera.</summary>
        public bool AppVolume { get; set; } = true;
        public bool VolumeOsd { get; set; } = true;
        public bool FadeOnPause { get; set; } = true;

        // system
        public bool HideInFullscreen { get; set; } = true;
        public bool Hotkeys { get; set; } = true;
        public double Scale { get; set; } = 1.0;
        /// <summary>Własne skróty: akcja → np. "Ctrl+Alt+P" (pusty tekst = wyłączony, brak wpisu = domyślny).</summary>
        public Dictionary<string, string> Shortcuts { get; set; } = new Dictionary<string, string>();

        public string Shortcut(string action) =>
            Shortcuts != null && Shortcuts.TryGetValue(action, out var s) ? s : Hotkey.Default(action);
        /// <summary>Krawędź ekranu: top / bottom / left / right</summary>
        public string Edge { get; set; } = "top";
        /// <summary>false = środek krawędzi głównego monitora; true = miejsce, gdzie wyspę przeciągnięto</summary>
        public bool CustomPosition { get; set; }
        public double AnchorX { get; set; }
        public double AnchorY { get; set; }
        /// <summary>Anchor zapisany w pikselach ekranu (nowy format) + nazwa monitora.</summary>
        public bool AnchorPx { get; set; }
        public string MonitorName { get; set; }
        /// <summary>Kliknięcie otwiera odtwarzacz na stałe - zamyka go dopiero kliknięcie gdzie indziej.</summary>
        public bool ClickToPin { get; set; }
        /// <summary>Najechanie myszką nie otwiera odtwarzacza - tylko kliknięcie.</summary>
        public bool ClickToOpen { get; set; }
        /// <summary>Kliknięcie otwiera wyspę na stałe, a kolejne kliknięcie w wyspę ją zamyka.</summary>
        public bool ClickToToggle { get; set; }
        /// <summary>Przycisk „Dołącz do Discorda” w ustawieniach.</summary>
        public bool ShowDiscordInvite { get; set; } = true;
        // ---- własny odtwarzacz (biblioteka i radio) ----
        public string LibraryFolder { get; set; } = "";
        public int LibraryTab { get; set; }
        public List<RadioStation> RadioFavorites { get; set; } = new List<RadioStation>();
        public List<RadioStation> RadioRecent { get; set; } = new List<RadioStation>();
        public string RadioCategory { get; set; } = "pl-top";
        public Dictionary<string, double> RadioGains { get; set; } = new Dictionary<string, double>();
        /// <summary>Wyrównywanie głośności między utworami (tylko głośność odtwarzacza).</summary>
        public bool NormalizeVolume { get; set; }
        /// <summary>Wyciszenie końca utworu i rozjaśnienie początku następnego.</summary>
        public bool SmoothTransitions { get; set; }
        /// <summary>Tryb pełnoekranowy, gdy komputer jest bezczynny, a muzyka gra.</summary>
        public bool MusicScreensaver { get; set; }
        public int ScreensaverMinutes { get; set; } = 3;
        /// <summary>Gdy zacznie grać inna aplikacja (np. film w przeglądarce), muzyka się pauzuje i potem wraca.</summary>
        public bool AutoPause { get; set; }
        /// <summary>Osobna zapamiętana głośność dla każdego odtwarzacza.</summary>
        public bool RememberAppVolume { get; set; }
        public Dictionary<string, float> AppVolumes { get; set; } = new Dictionary<string, float>();
        /// <summary>Okładka obecnej piosenki na ekranie blokady.</summary>
        public bool LockScreenCover { get; set; }
        public bool LockScreenActive { get; set; }
        /// <summary>Szybkie przesunięcie wyspy w bok (myszą albo dwoma palcami na touchpadzie) zmienia utwór.</summary>
        public bool Gestures { get; set; } = true;
        // ---- personalizacja ----
        /// <summary>cover (z okładki) / pink / green / blue / purple / orange / red / white</summary>
        public string Accent { get; set; } = "cover";
        /// <summary>black / glass / graphite</summary>
        public string IslandStyle { get; set; } = "black";
        /// <summary>bars / dots / none</summary>
        public string BarsStyle { get; set; } = "bars";
        /// <summary>accent / white</summary>
        public string BarsColor { get; set; } = "accent";
        /// <summary>round / soft / square</summary>
        public string Corners { get; set; } = "round";
        /// <summary>s / m / l</summary>
        public string LyricsSize { get; set; } = "m";
        /// <summary>calm / normal / fast</summary>
        public string AnimSpeed { get; set; } = "normal";
        /// <summary>Pasek postępu w kolorze akcentu zamiast białego.</summary>
        public bool AccentProgress { get; set; }
        /// <summary>Wyspa "wyskakuje" z logo przy uruchomieniu.</summary>
        public bool StartupAnimation { get; set; } = true;

        // ---- dodatki ----
        public bool OverlayEnabled { get; set; }
        public int OverlayPort { get; set; } = 4510;
        public bool DiscordEnabled { get; set; }
        public bool DiscordLyrics { get; set; } = true;
        public bool MicDuck { get; set; }
        /// <summary>duck (ścisz) / pause</summary>
        public string MicMode { get; set; } = "duck";
        public bool AlbumWallpaper { get; set; }
        public bool WallpaperActive { get; set; }
        public string OriginalWallpaper { get; set; }
        public string OriginalWallpaperStyle { get; set; }
        public string OriginalTileWallpaper { get; set; }

        /// <summary>auto / pl / en</summary>
        public string Language { get; set; } = "auto";
        /// <summary>Wersja, której „Co nowego” użytkownik już widział.</summary>
        public string LastSeenVersion { get; set; } = "";
        /// <summary>Miesiąc (rrrr-MM), za który Wrapped pokazał się już sam po uruchomieniu.</summary>
        public string LastAutoWrapped { get; set; } = "";
        /// <summary>Obserwowani wykonawcy (strona wykonawcy → Obserwuj) - ich nowości trafiają do powiadomień.</summary>
        public List<string> FollowedArtists { get; set; } = new List<string>();
        /// <summary>Ostatnie wyszukiwania (zakładka Szukaj).</summary>
        public List<string> RecentSearches { get; set; } = new List<string>();
        /// <summary>Inteligentne losowanie: bez tego samego wykonawcy pod rząd, świeże utwory najpierw, dopasowane dodatki.</summary>
        public bool SmartShuffle { get; set; } = true;
        /// <summary>Ikonka przy zegarze skacze w rytm muzyki, gdy coś gra.</summary>
        public bool TrayAnimation { get; set; } = true;
        /// <summary>Kanał aktualizacji: "stable" albo "beta" (wcześniejsze wersje testowe).</summary>
        public string UpdateChannel { get; set; } = "stable";
        /// <summary>Po błędzie pytaj, czy wysłać raport.</summary>
        public bool CrashPrompt { get; set; } = true;
        /// <summary>Dostępność: powiększenie tekstu w oknach (1.0 / 1.15 / 1.3).</summary>
        public double TextScale { get; set; } = 1.0;
        /// <summary>Dostępność: wysoki kontrast (ciemniejsze, mniej przezroczyste tło).</summary>
        public bool HighContrast { get; set; }
        /// <summary>Na baterii: wolniejsze animacje tła, bez śniegu i animowanej ikonki.</summary>
        public bool BatterySaver { get; set; } = true;
        // korektor dźwięku (Moja muzyka)
        /// <summary>Głośność własnego odtwarzacza (Moja muzyka i radio), 0-1.</summary>
        public double LocalVolume { get; set; } = 1;
        public bool EqEnabled { get; set; }
        public string EqPreset { get; set; } = "flat";
        public double[] EqCustom { get; set; } = new double[10];
        /// <summary>Efekty dźwięku: wzmocnienie basu (dB), wokalu (dB), dźwięk przestrzenny do słuchawek (0..1).</summary>
        public double EqBass { get; set; }
        public double EqVocal { get; set; }
        public double EqSpatial { get; set; }
        /// <summary>Własne zapisane ustawienia korektora.</summary>
        public List<EqUserPreset> EqUserPresets { get; set; } = new List<EqUserPreset>();
        /// <summary>Folder śledzony w tle (np. Pobrane) - nowa muzyka z niego sama trafia do biblioteki. "" = wyłączone.</summary>
        public string WatchFolder { get; set; } = "";
        // Spotify (pełne piosenki w szybkim wyszukiwaniu - konto Premium)
        public string SpotifyClientId { get; set; } = "";
        public string SpotifyRefreshToken { get; set; } = "";
        public string SpotifyUser { get; set; } = "";
        public bool SpotifyPremium { get; set; }
        /// <summary>Kiedy dostaliśmy obecny klucz odświeżania (ms od 1970) - telefon i komputer biorą nowszy.</summary>
        public long SpotifyTokenStamp { get; set; }
        /// <summary>Kiedy telefon ostatnio dostał kopię klucza (może go sam odświeżać poza domem).</summary>
        public DateTime SpotifySharedAt { get; set; }
        public bool AutoUpdate { get; set; } = true;
        /// <summary>Karaoke: w tekście piosenki świeci słowo, które jest właśnie śpiewane.</summary>
        public bool KaraokeWords { get; set; }
        /// <summary>Pełny ekran: "cover" (okładka) albo "vinyl" (kręcąca się płyta winylowa).</summary>
        public string FullscreenStyle { get; set; } = "cover";
        /// <summary>Wizualizacja na pełnym ekranie: "none", "bars", "ring", "particles".</summary>
        public string Visualizer { get; set; } = "none";
        /// <summary>Motyw zimowy / świąteczny: "auto" (1 grudnia – 6 stycznia), "on", "off".</summary>
        public string SeasonalTheme { get; set; } = "auto";
        public bool LastFmEnabled { get; set; }
        public string LastFmKey { get; set; } = "";
        public string LastFmSecret { get; set; } = "";
        public string LastFmSession { get; set; } = "";
        public string LastFmUser { get; set; } = "";

        public static string Folder
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Isabelle");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static string FilePath => Path.Combine(Folder, "settings.json");

        public static Settings Load()
        {
            try
            {
                // przeniesienie ustawień z czasów, gdy aplikacja nazywała się Island Player
                string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IslandPlayer", "settings.json");
                if (!File.Exists(FilePath) && File.Exists(old)) File.Copy(old, FilePath);

                if (File.Exists(FilePath))
                {
                    var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath));
                    if (s != null)
                    {
                        // ustawienia z wersji sprzed 1.5 (bez tego pola) = aktualizacja, nie świeża instalacja
                        if (string.IsNullOrEmpty(s.LastSeenVersion)) s.LastSeenVersion = "1.4.0";
                        return s;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex);
            }
            return new Settings();
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex)
            {
                Log.Error(ex);
            }
        }
    }

    public sealed class EqUserPreset
    {
        public string Name { get; set; } = "";
        public double[] Gains { get; set; } = new double[10];
    }
}
