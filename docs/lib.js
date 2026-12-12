// Wierna makieta okna „Moja muzyka” – strona główna, radio i biblioteka (wymyślone utwory i stacje)
window.LibMock = function (fitBox, opts) {
  opts = opts || {};
  const C = {
    a: "radial-gradient(circle at 28% 30%,#ffc7a8 0,transparent 32%),radial-gradient(circle at 75% 80%,#5b3cc4 0,transparent 55%),linear-gradient(135deg,#ff7a59,#c2417e 60%,#3b2a7a)",
    b: "radial-gradient(circle at 30% 70%,#9be7ff 0,transparent 35%),radial-gradient(circle at 80% 20%,#c9b8ff 0,transparent 40%),linear-gradient(135deg,#3a8dde,#6c4bd8)",
    c: "radial-gradient(circle at 70% 25%,#fff1c2 0,transparent 30%),radial-gradient(circle at 20% 85%,#ff4f8b 0,transparent 55%),linear-gradient(160deg,#ffb347,#e2576b 70%)",
    d: "radial-gradient(circle at 50% 40%,#d7ffe9 0,transparent 25%),linear-gradient(160deg,#2bb38a,#16525a)",
    e: "radial-gradient(circle at 30% 30%,#f5f5f5 0,transparent 20%),linear-gradient(200deg,#2a2a35,#0f0f14)",
    f: "radial-gradient(circle at 65% 35%,#ffd6f0 0,transparent 30%),linear-gradient(160deg,#c86dd7,#3023ae)",
    g: "linear-gradient(180deg,#9fb7d8,#e8eef8 55%,#c9b8a6)",
    h: "radial-gradient(circle at 40% 60%,#ff9e6b 0,transparent 40%),linear-gradient(135deg,#6b2d2d,#d4513a)",
    liked: "linear-gradient(135deg,#4b6cff,#9ad7f5)",
  };
  const T = {
    en: { h1: "My music", tabs: ["Home", "Search", "Files", "Radio", "Podcasts"], greet: "Good evening", liked: "Liked songs", single: "Night Shift – Single",
          artists: "Your artists", plays: "plays", news: "New from your artists",
          radio: "Radio", home: "Home", yours: "Yours", fav: "Favorites", recent: "Recently played", charts: "Charts", pop: "Poland – most popular", top: "Poland – top rated",
          trend: "Poland – trending", world: "World – most popular", genres: "Genres", gpop: "Pop", grock: "Rock", gdance: "Dance / electronic",
          searchSt: "Search stations, e.g. jazz, rock…", late: "Evening radio", popular: "Most popular in Poland", all: "Show all",
          lib: "Your library", allS: "All songs", n: "songs", made: "Made for you", most: "Most played", added: "Recently added", notp: "Not played lately", upd: "Updates itself",
          pls: "Playlists", newpl: "New playlist", newplS: "Create an empty playlist", imp: "Import from Spotify", impS: "Bring your playlists over",
          kind: "LIBRARY", meta: "8 songs, 27 min", eq: "Equalizer", sLib: "Search your library…", cols: ["#", "", "TITLE", "ALBUM", ""], road: "Road trip", plS: "Playlist · 12 songs" },
    pl: { h1: "Moja muzyka", tabs: ["Główna", "Szukaj", "Pliki", "Radio", "Podcasty"], greet: "Dobry wieczór", liked: "Polubione", single: "Nocna zmiana – Singiel",
          artists: "Twoi wykonawcy", plays: "odtworzeń", news: "Nowości od Twoich wykonawców",
          radio: "Radio", home: "Start", yours: "Twoje", fav: "Ulubione", recent: "Ostatnio słuchane", charts: "Rankingi", pop: "Polska – najpopularniejsze", top: "Polska – najlepiej oceniane",
          trend: "Polska – na czasie", world: "Świat – najpopularniejsze", genres: "Gatunki", gpop: "Pop", grock: "Rock", gdance: "Dance / elektronika",
          searchSt: "Szukaj stacji, np. jazz, rock…", late: "Radio na wieczór", popular: "Najpopularniejsze w Polsce", all: "Pokaż wszystkie",
          lib: "Twoja biblioteka", allS: "Wszystkie utwory", n: "utworów", made: "Dla Ciebie", most: "Najczęściej grane", added: "Ostatnio dodane", notp: "Dawno niegrane", upd: "Aktualizuje się sama",
          pls: "Playlisty", newpl: "Nowa playlista", newplS: "Utwórz pustą playlistę", imp: "Import ze Spotify", impS: "Przenieś swoje playlisty",
          kind: "BIBLIOTEKA", meta: "8 utworów, 27 min", eq: "Korektor", sLib: "Szukaj w bibliotece…", cols: ["#", "", "TYTUŁ", "ALBUM", ""], road: "W trasę", plS: "Playlista · 12 utworów" },
  };
  const ICON = {
    all: '<path d="M9 18V5l11-2v13"/><circle cx="6" cy="18" r="3"/><circle cx="17" cy="16" r="3"/>',
    liked: '<path d="M12 20s-8-5-8-11a4.5 4.5 0 0 1 8-2.8A4.5 4.5 0 0 1 20 9c0 6-8 11-8 11z"/>',
    top: '<path d="M5 20v-6M10 20V9M15 20v-9M20 20V4"/>',
    new: '<path d="M9 17V5l9-2v11"/><circle cx="6.5" cy="17" r="2.5"/><path d="M18 17v6M15 20h6"/>',
    old: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
    add: '<path d="M12 5v14M5 12h14"/>',
    imp: '<path d="M12 3v12M7 10l5 5 5-5M4 19h16"/>',
  };
  const ARTISTS = [["City After Rain", 38, C.a], ["Ola & the Trains", 34, C.b], ["Northern Static", 29, C.e], ["Marta Wave", 23, C.f], ["Bielsko Lo-Fi", 21, C.c]];
  const NEWS = [["Glasshouse", "Ola & the Trains", C.g], ["Static Bloom", "Northern Static", C.e], ["Tidal", "Marta Wave", C.d], ["Night Shift", "City After Rain", C.a], ["Warm Rooms", "Bielsko Lo-Fi", C.h]];
  const ST = [["NOVA", "Radio Nova", "pop", "#ffcc00", "#1a1a1a"], ["JZZ", "Jazz Corner", "jazz", "#f2f2f2", "#111"], ["chill", "Chill FM", "chillout", "#2b2bd6", "#fff"],
              ["R24", "Rock 24", "rock", "#d5202a", "#fff"], ["lo·fi", "Lo-Fi Beats", "lo-fi", "#1f1f26", "#ff9b7a"], ["101", "Classic 101", "classical", "#f5efe2", "#7a5a2a"],
              ["DW", "Dance Wave", "dance", "#ff6a00", "#fff"], ["RETRO", "Retro Hits", "80s · 90s", "#2a1f4a", "#ff5ca0"], ["T&N", "Talk & News", "news", "#0f6e5a", "#fff"], ["indie", "Indie Mix", "indie", "#ffe1ea", "#c2185b"]];
  const SONGS = [["Night Shift", "City After Rain", "Night Shift – Single", "3:24", C.a], ["Glass", "Ola & the Trains", "Glasshouse", "3:07", C.b], ["Last Tram", "Bielsko Lo-Fi", "Warm Rooms", "3:52", C.c],
                 ["Static Bloom", "Northern Static", "Static Bloom", "4:11", C.e], ["Low Tide", "Marta Wave", "Tidal", "2:58", C.d]];

  const fit = fitBox;
  fit.classList.add("lm-fit");
  const root = document.createElement("div"); root.className = "lm"; fit.appendChild(root);
  let lang = opts.lang || "en", view = opts.view || 0;
  const acc = opts.accent || "#e8805f";
  root.style.setProperty("--lm-acc", acc);

  function html() {
    const t = T[lang];
    let snow = ""; for (let k = 0; k < 26; k++) snow += '<i style="left:' + ((k * 397) % 1140) + "px;top:" + ((k * 233) % 800) + "px;opacity:" + (.25 + (k % 5) * .12) + ";transform:scale(" + (.6 + (k % 4) * .25) + ')"></i>';
    const head = (on) => '<div class="lm-head"><div class="lm-h1">' + t.h1 + '</div><div class="lm-tabs">' + t.tabs.map((x, k) => '<div class="lm-tab' + (k === on ? " on" : "") + '">' + x + "</div>").join("") +
      '</div><div class="lm-x"><svg width="14" height="14" viewBox="0 0 14 14" stroke="#fff" stroke-width="2" stroke-linecap="round"><path d="M2 2l10 10M12 2 2 12"/></svg></div></div>';
    const svg = (k) => '<svg viewBox="0 0 24 24">' + ICON[k] + "</svg>";
    // strona główna
    let home = head(0) + '<div class="lm-greet">' + t.greet + '</div><div class="lm-quick">' +
      '<div class="lm-qc"><div class="lm-cov" style="--c:' + C.liked + '"><svg width="28" height="28" viewBox="0 0 24 24" fill="#fff"><path d="M12 21s-9-5.5-9-12a5 5 0 0 1 9-3 5 5 0 0 1 9 3c0 6.5-9 12-9 12z"/></svg></div>' + t.liked + "</div>" +
      '<div class="lm-qc"><div class="lm-cov" style="--c:' + C.a + '"></div>' + t.single + "</div></div>" +
      '<div class="lm-sec" style="top:265px">' + t.artists + '</div><div class="lm-artists">' +
      ARTISTS.map(a => '<div class="lm-ar"><div class="lm-cov" style="--c:' + a[2] + '"></div><b>' + a[0] + "</b><span>" + a[1] + " " + t.plays + "</span></div>").join("") + "</div>" +
      '<div class="lm-sec" style="top:538px">' + t.news + '</div><div class="lm-tiles" style="top:582px">' +
      NEWS.map(a => '<div class="lm-tile"><div class="lm-cov" style="--c:' + a[2] + '"></div><b>' + a[0] + "</b><span>" + a[1] + "</span></div>").join("") + "</div>";
    // radio
    const si = (x, on) => '<div class="lm-si' + (on ? " on" : "") + '">' + x + "</div>";
    let radio = head(3) + '<div class="lm-side"><h4>' + t.radio + "</h4>" + si(t.home, 1) + '<div class="lm-lab">' + t.yours + "</div>" + si(t.fav) + si(t.recent) +
      '<div class="lm-lab">' + t.charts + "</div>" + si(t.pop) + si(t.top) + si(t.trend) + si(t.world) + '<div class="lm-lab">' + t.genres + "</div>" + si(t.gpop) + si(t.grock) + si(t.gdance) + "</div>" +
      '<div class="lm-search"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="rgba(255,255,255,.6)" stroke-width="2.2" stroke-linecap="round"><circle cx="10" cy="10" r="7"/><path d="M15.5 15.5 21 21"/></svg>' + t.searchSt + "</div>" +
      '<div class="lm-big">' + t.late + '</div><div class="lm-row2" style="top:268px"><b>' + t.popular + "</b><span>" + t.all + "</span></div>" +
      ST.map((s, k) => '<div class="lm-st" style="left:' + (283 + (k % 5) * 168) + "px;top:" + (323 + Math.floor(k / 5) * 212) + 'px"><div class="lm-logo" style="background:' + s[3] + ";color:" + s[4] + '">' + s[0] + "</div><b>" + s[1] + "</b><span>" + (lang === "pl" ? "Polska" : "Poland") + " · " + s[2] + "</span></div>").join("");
    // biblioteka
    const li = (ic, a, b, on, cov) => '<div class="lm-li' + (on ? " on" : "") + '">' + (cov ? '<div class="lm-ic lm-cov" style="--c:' + cov + '"></div>' : '<div class="lm-ic">' + svg(ic) + "</div>") + "<div><b>" + a + "</b><span>" + b + "</span></div></div>";
    let files = head(2) + '<div class="lm-side lm-lib"><h4>' + t.lib + "</h4>" + li("all", t.allS, "8 " + t.n, 1) + li("liked", t.liked, "Playlist · 5 " + t.n) +
      '<div class="lm-lab">' + t.made + "</div>" + li("top", t.most, t.upd) + li("new", t.added, t.upd) + li("old", t.notp, t.upd) +
      '<div class="lm-lab">' + t.pls + "</div>" + li(null, t.road, t.plS, 0, C.d) + li("add", t.newpl, t.newplS) + li("imp", t.imp, t.impS) + "</div>" +
      '<div class="lm-hero"><div class="lm-cov" style="--c:' + C.a + '"></div><div><small>' + t.kind + "</small><h3>" + t.allS + "</h3><p>" + t.meta + "</p></div></div>" +
      '<div class="lm-acts"><div class="lm-play"><svg width="22" height="24" viewBox="0 0 12 14"><path d="M0 0h4v14H0zM8 0h4v14H8z"/></svg></div>' +
      '<svg width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="#fff" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" style="fill:none"><path d="M3 7h4l8 10h6M3 17h4l2.5-3M14.5 10 15 7h6M18 4l3 3-3 3M18 14l3 3-3 3"/></svg>' +
      '<svg width="26" height="8" viewBox="0 0 26 8"><circle cx="4" cy="4" r="2.6"/><circle cx="13" cy="4" r="2.6"/><circle cx="22" cy="4" r="2.6"/></svg>' +
      '<div class="lm-pill">' + t.eq + '</div><div class="lm-sbox">' + t.sLib + "</div></div>" +
      '<div class="lm-th"><span style="padding-left:18px">#</span><span></span><span>' + t.cols[2] + "</span><span>" + t.cols[3] + '</span><span style="text-align:right;padding-right:26px"><svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="rgba(255,255,255,.6)" stroke-width="2"><circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/></svg></span></div>' +
      SONGS.map((s, k) => '<div class="lm-tr' + (k === 0 ? " on" : "") + '" style="top:' + (386 + k * 72) + 'px"><span class="n">' + (k + 1) + '</span><div class="lm-cov" style="--c:' + s[4] + '"></div><div><b>' + s[0] + "</b><span>" + s[1] + '</span></div><span class="al">' + s[2] + '</span><span class="tm">' +
        (k === 0 ? '<span class="lm-ok"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="#111" stroke-width="3.2" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12l5 5 9-10"/></svg></span>' : "") + s[3] + "</span></div>").join("");
    root.innerHTML = '<div class="lm-bg"></div><div class="lm-ov"></div><div class="lm-sheen"></div><div class="lm-vig"></div><div class="lm-snow">' + snow + "</div>" +
      [home, radio, files].map((v, k) => '<div class="lm-view' + (k === view ? " on" : "") + '">' + v + "</div>").join("");
  }
  function scale() { const w = fit.clientWidth; if (w) root.style.transform = "scale(" + (w / 1156) + ")"; }
  html(); scale();
  if (window.ResizeObserver) new ResizeObserver(scale).observe(fit); else addEventListener("resize", scale);
  return {
    setView(v) { view = v; root.querySelectorAll(".lm-view").forEach((el, k) => el.classList.toggle("on", k === v)); },
    setLang(l) { if (l !== lang) { lang = l; html(); scale(); } },
    root,
  };
};
