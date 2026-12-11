using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace IslandPlayer
{
    /// <summary>
    /// Teledysk na pełnym ekranie: oficjalny klip z YouTube (bez dźwięku - muzyka gra jak zwykle z Isabelle),
    /// zsynchronizowany z utworem. Odtwarzacz YouTube wbudowany zgodnie z zasadami YouTube (iframe), w WebView2.
    /// </summary>
    public sealed class MusicVideoView : Border
    {
        private static readonly HttpClient Http = CreateHttp();
        private static readonly Dictionary<string, string> Ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly WebView2 _web = new WebView2();
        private bool _ready, _initStarted;
        private string _key, _videoId;
        private DateTime _lastSync = DateTime.MinValue;
        private bool _lastPlaying;

        /// <summary>true = jest teledysk do pokazania (inaczej zostaje okładka).</summary>
        public bool HasVideo { get; private set; }
        public event Action HasVideoChanged;

        public MusicVideoView()
        {
            CornerRadius = new CornerRadius(18);
            Background = new SolidColorBrush(Color.FromRgb(8, 8, 10));
            Visibility = Visibility.Collapsed;
            Child = _web;
            _web.DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, 8, 8, 10);
        }

        private static HttpClient CreateHttp()
        {
            var h = new HttpClient(new HttpClientHandler { UseCookies = false }) { Timeout = TimeSpan.FromSeconds(10) };
            h.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36");
            h.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.8");
            // bez okienka zgody na ciasteczka (w Europie YouTube pokazuje je zamiast wyników)
            h.DefaultRequestHeaders.Add("Cookie", "SOCS=CAI; CONSENT=YES+1");
            return h;
        }

        private async Task EnsureInit()
        {
            if (_ready || _initStarted) return;
            _initStarted = true;
            try
            {
                string dir = Path.Combine(Settings.Folder, "video");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "player.html"), PlayerHtml);
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.Folder, "webview"));
                await _web.EnsureCoreWebView2Async(env);
                var core = _web.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                // strona z własnego adresu https - YouTube wymaga, żeby osadzony film miał „skąd” (Referer)
                core.SetVirtualHostNameToFolderMapping("isabelle.video", dir, CoreWebView2HostResourceAccessKind.Allow);
                var tcs = new TaskCompletionSource<bool>();
                void Done(object s, CoreWebView2NavigationCompletedEventArgs e) { core.NavigationCompleted -= Done; tcs.TrySetResult(e.IsSuccess); }
                core.NavigationCompleted += Done;
                core.Navigate("https://isabelle.video/player.html");
                _ready = await tcs.Task;
            }
            catch (Exception ex)
            {
                Log.Info("teledysk: WebView2 - " + ex.Message);
                _ready = false;
            }
        }

        /// <summary>Nowy utwór: szuka teledysku i go włącza (albo chowa się, gdy go nie ma).</summary>
        public async void Load(string title, string artist, double pos, bool playing)
        {
            string key = (artist + "|" + title).ToLowerInvariant();
            if (key == _key) return;
            _key = key;
            SetHasVideo(false);
            if (string.IsNullOrWhiteSpace(title)) return;
            string id = await FindVideo(title, artist);
            if (key != _key || id == null) return;
            await EnsureInit();
            if (!_ready || key != _key) return;
            _videoId = id;
            try
            {
                await _web.ExecuteScriptAsync($"load('{id}', {pos.ToString("0.0", CultureInfo.InvariantCulture)}, {(playing ? "true" : "false")})");
                SetHasVideo(true);
                _lastSync = DateTime.UtcNow;
                _lastPlaying = playing;
            }
            catch (Exception ex) { Log.Info("teledysk: " + ex.Message); }
        }

        /// <summary>Co klatkę z pełnego ekranu: pauza/granie od razu, pozycja wyrównywana co ~2 s.</summary>
        public async void Sync(double pos, bool playing)
        {
            if (!HasVideo || !_ready) return;
            try
            {
                if (playing != _lastPlaying)
                {
                    _lastPlaying = playing;
                    await _web.ExecuteScriptAsync(playing ? "play()" : "pause()");
                }
                if ((DateTime.UtcNow - _lastSync).TotalSeconds < 2) return;
                _lastSync = DateTime.UtcNow;
                string r = await _web.ExecuteScriptAsync("time()");
                if (double.TryParse(r.Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out var vt) && vt >= 0)
                {
                    // rozjechało się o ponad sekundę (buforowanie, przewinięcie) - wyrównujemy do muzyki
                    if (Math.Abs(vt - pos) > 1.0)
                        await _web.ExecuteScriptAsync("seek(" + pos.ToString("0.0", CultureInfo.InvariantCulture) + ")");
                }
            }
            catch { }
        }

        public void Stop()
        {
            _key = null;
            SetHasVideo(false);
            if (_ready) { try { _ = _web.ExecuteScriptAsync("stop()"); } catch { } }
        }

        public void Shutdown()
        {
            try { _web.Dispose(); } catch { }
        }

        private void SetHasVideo(bool on)
        {
            if (HasVideo == on) return;
            HasVideo = on;
            Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            HasVideoChanged?.Invoke();
        }

        /// <summary>Pierwszy wynik wyszukiwania YouTube dla „wykonawca tytuł official video”.</summary>
        private static async Task<string> FindVideo(string title, string artist)
        {
            string q = (ListeningHistory.MainArtist(artist ?? "") + " " + Regex.Replace(title, @"\s*[\(\[].*?[\)\]]", "") + " official video").Trim();
            lock (Ids) if (Ids.TryGetValue(q, out var c)) return c;
            string id = null;
            try
            {
                string html = await Http.GetStringAsync("https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(q) + "&sp=EgIQAQ%3D%3D");
                var m = Regex.Match(html, "\"videoId\":\"([\\w-]{11})\"");
                if (m.Success) id = m.Groups[1].Value;
            }
            catch (Exception ex) { Log.Info("teledysk: wyszukiwanie - " + ex.Message); return null; }
            lock (Ids) Ids[q] = id;
            return id;
        }

        // strona z odtwarzaczem YouTube (IFrame API): bez dźwięku, bez przycisków, na całą powierzchnię
        private const string PlayerHtml = @"<!DOCTYPE html><html><head><meta charset='utf-8'>
<style>html,body{margin:0;height:100%;background:#08080a;overflow:hidden}#p{position:absolute;inset:0;width:100%;height:100%;border-radius:18px;overflow:hidden}</style>
</head><body><div id='p'></div>
<script>
var player=null, pending=null, ready=false;
var s=document.createElement('script'); s.src='https://www.youtube.com/iframe_api'; document.head.appendChild(s);
function onYouTubeIframeAPIReady(){ ready=true; if(pending){ var a=pending; pending=null; load(a[0],a[1],a[2]); } }
function load(id,start,playing){
  if(!ready){ pending=[id,start,playing]; return; }
  if(player){ player.loadVideoById({videoId:id,startSeconds:start}); if(!playing) setTimeout(function(){player.pauseVideo();},400); return; }
  player=new YT.Player('p',{videoId:id,playerVars:{autoplay:1,mute:1,controls:0,disablekb:1,fs:0,modestbranding:1,rel:0,iv_load_policy:3,playsinline:1,start:Math.floor(start)},
    events:{onReady:function(e){e.target.mute(); e.target.seekTo(start,true); if(playing) e.target.playVideo(); else e.target.pauseVideo();}}});
}
function play(){ if(player&&player.playVideo) player.playVideo(); }
function pause(){ if(player&&player.pauseVideo) player.pauseVideo(); }
function stop(){ if(player&&player.stopVideo) player.stopVideo(); }
function seek(t){ if(player&&player.seekTo) player.seekTo(t,true); }
function time(){ return player&&player.getCurrentTime ? player.getCurrentTime() : -1; }
</script></body></html>";
    }
}
