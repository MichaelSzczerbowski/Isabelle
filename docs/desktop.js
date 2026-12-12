// Makieta pulpitu Windows: tapeta, ikony, okna programów i pasek zadań z zegarem.
// Ikonka Isabelle w zasobniku ma środek w punkcie (1084, 696) – kamera w demo na nią najeżdża.
window.DesktopMock = function (host, opts) {
  opts = opts || {};
  const lang = () => (opts.lang ? opts.lang() : "en");
  const T = {
    en: { bin: "Recycle Bin", music: "Music", photos: "Photos", isa: "Isabelle", search: "Search", notes: "Notes – Weekend plans", np: "Weekend plans",
          n1: "Saturday: cinema at 7 pm, buy popcorn", n2: "Sunday: mountain trip if it's sunny", n3: "Make a playlist for the car", tab: "Isabelle – music player", url: "michaelszczerbowski.github.io/Isabelle" },
    pl: { bin: "Kosz", music: "Muzyka", photos: "Zdjęcia", isa: "Isabelle", search: "Szukaj", notes: "Notatki – Plan na weekend", np: "Plan na weekend",
          n1: "Sobota: kino o 19, kupić popcorn", n2: "Niedziela: góry, jeśli będzie słońce", n3: "Zrobić playlistę do auta", tab: "Isabelle – odtwarzacz muzyki", url: "michaelszczerbowski.github.io/Isabelle" },
  };
  const FOLDER = '<svg viewBox="0 0 48 48"><path d="M4 12a3 3 0 0 1 3-3h11l4 4h19a3 3 0 0 1 3 3v3H4z" fill="#d9a429"/><path d="M4 17h40v20a3 3 0 0 1-3 3H7a3 3 0 0 1-3-3z" fill="#f6c443"/></svg>';
  const FOLDER_M = '<svg viewBox="0 0 48 48"><path d="M4 12a3 3 0 0 1 3-3h11l4 4h19a3 3 0 0 1 3 3v3H4z" fill="#d9a429"/><path d="M4 17h40v20a3 3 0 0 1-3 3H7a3 3 0 0 1-3-3z" fill="#f6c443"/><path d="M21 34V24l8-2v9" stroke="#8a5a00" stroke-width="2" fill="none"/><circle cx="19" cy="34" r="2.4" fill="#8a5a00"/><circle cx="27" cy="31" r="2.4" fill="#8a5a00"/></svg>';
  const FOLDER_P = '<svg viewBox="0 0 48 48"><path d="M4 12a3 3 0 0 1 3-3h11l4 4h19a3 3 0 0 1 3 3v3H4z" fill="#d9a429"/><path d="M4 17h40v20a3 3 0 0 1-3 3H7a3 3 0 0 1-3-3z" fill="#f6c443"/><rect x="16" y="22" width="16" height="12" rx="2" fill="#fff" opacity=".9"/><path d="M17 33l5-5 3 3 3-2 4 4z" fill="#4aa3df"/></svg>';
  const BIN = '<svg viewBox="0 0 48 48"><path d="M12 14h24l-2.4 26a3 3 0 0 1-3 2.6H17.4a3 3 0 0 1-3-2.6z" fill="rgba(200,225,255,.55)" stroke="rgba(255,255,255,.75)" stroke-width="1.4"/><rect x="9" y="10" width="30" height="5" rx="2" fill="rgba(220,235,255,.8)"/><path d="M20 20v16M24 20v16M28 20v16" stroke="rgba(255,255,255,.7)" stroke-width="1.4"/></svg>';
  const START = '<svg viewBox="0 0 24 24"><rect x="2" y="2" width="9.5" height="9.5" rx="1.5" fill="#4cc2ff"/><rect x="12.5" y="2" width="9.5" height="9.5" rx="1.5" fill="#3aa0f0"/><rect x="2" y="12.5" width="9.5" height="9.5" rx="1.5" fill="#3aa0f0"/><rect x="12.5" y="12.5" width="9.5" height="9.5" rx="1.5" fill="#1d7fd6"/></svg>';
  const GLOBE = '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="10" fill="#2a9d8f"/><path d="M2 12h20M12 2c-3.5 3.5-3.5 16.5 0 20M12 2c3.5 3.5 3.5 16.5 0 20" stroke="#fff" stroke-width="1.3" fill="none" opacity=".85"/></svg>';
  const NOTE = '<svg viewBox="0 0 24 24"><rect x="4" y="2" width="16" height="20" rx="2.5" fill="#ffd54a"/><path d="M8 8h8M8 12h8M8 16h5" stroke="#8a6d00" stroke-width="1.6" stroke-linecap="round"/></svg>';
  const BAG = '<svg viewBox="0 0 24 24"><path d="M4 8h16l-1.2 12.5a2 2 0 0 1-2 1.5H7.2a2 2 0 0 1-2-1.5z" fill="#6b7cff"/><path d="M9 8V6a3 3 0 0 1 6 0v2" stroke="#c7cdff" stroke-width="1.6" fill="none"/></svg>';
  const GEAR = '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="8.5" fill="#8a8f98"/><circle cx="12" cy="12" r="3.5" fill="#2b2d31"/></svg>';
  const CTRL = '<span class="ct"><svg viewBox="0 0 10 10"><path d="M0 5h10"/></svg></span><span class="ct"><svg viewBox="0 0 10 10"><rect x=".5" y=".5" width="9" height="9"/></svg></span><span class="ct"><svg viewBox="0 0 10 10"><path d="M0 0l10 10M10 0 0 10"/></svg></span>';

  // tapeta: wieczorne góry nad jeziorem (własny rysunek)
  const WALL = '<svg viewBox="0 0 1280 720" preserveAspectRatio="xMidYMid slice"><defs>' +
    '<linearGradient id="dsk" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#1b1540"/><stop offset=".45" stop-color="#6b3a7a"/><stop offset=".72" stop-color="#e2735f"/><stop offset="1" stop-color="#ffb37a"/></linearGradient>' +
    '<radialGradient id="dsun" cx=".62" cy=".62" r=".22"><stop offset="0" stop-color="#ffe2b0"/><stop offset=".35" stop-color="#ffb37a" stop-opacity=".8"/><stop offset="1" stop-color="#ffb37a" stop-opacity="0"/></radialGradient>' +
    '<linearGradient id="dlake" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#7a3f6a"/><stop offset="1" stop-color="#1a1230"/></linearGradient></defs>' +
    '<rect width="1280" height="720" fill="url(#dsk)"/><rect width="1280" height="720" fill="url(#dsun)"/>' +
    '<circle cx="794" cy="440" r="34" fill="#ffe8c4" opacity=".95"/>' +
    '<path d="M0 420 L120 360 L220 395 L330 300 L430 380 L520 340 L640 410 L760 330 L880 390 L1000 310 L1120 380 L1280 340 V720 H0Z" fill="#7b3f73" opacity=".75"/>' +
    '<path d="M0 470 L90 430 L210 470 L300 410 L420 465 L560 420 L700 475 L820 430 L940 470 L1060 420 L1180 465 L1280 440 V720 H0Z" fill="#4a2552"/>' +
    '<rect y="500" width="1280" height="220" fill="url(#dlake)"/>' +
    '<path d="M760 505h70M740 520h110M770 538h50" stroke="#ffd9a8" stroke-width="3" stroke-linecap="round" opacity=".55"/>' +
    '<path d="M0 560 C200 540 320 600 520 585 S900 610 1280 570 V720 H0Z" fill="#160f26"/></svg>';

  host.classList.add("dt-host");
  const root = document.createElement("div"); root.className = "dt"; host.appendChild(root);
  function render() {
    const t = T[lang()] || T.en;
    root.innerHTML = '<div class="dt-wall">' + WALL + "</div>" +
      '<div class="dt-icons">' +
        '<div class="dt-ic">' + BIN + "<span>" + t.bin + "</span></div>" +
        '<div class="dt-ic">' + FOLDER_M + "<span>" + t.music + "</span></div>" +
        '<div class="dt-ic">' + FOLDER_P + "<span>" + t.photos + "</span></div>" +
        '<div class="dt-ic"><img src="img/logo.png" alt=""><span>' + t.isa + "</span></div>" +
      "</div>" +
      '<div class="dt-win" style="left:150px;top:130px;width:430px;height:300px"><div class="dt-bar">' + NOTE.replace("<svg", '<svg width="14" height="14"') + "<span>" + t.notes + '</span><span class="sp"></span>' + CTRL + "</div>" +
        '<div class="dt-body"><h5>' + t.np + "</h5><p>• " + t.n1 + "</p><p>• " + t.n2 + "</p><p>• " + t.n3 + '</p><div class="dt-line" style="width:70%"></div><div class="dt-line" style="width:45%"></div></div></div>' +
      '<div class="dt-win" style="left:640px;top:170px;width:560px;height:330px;opacity:.96"><div class="dt-tabs"><div class="dt-tab on">' + GLOBE.replace("<svg", '<svg width="13" height="13"') + t.tab + '</div><div class="dt-tab">+</div><span style="flex:1"></span>' + CTRL.replace(/ct"/g, 'ct" style="height:28px"') + "</div>" +
        '<div class="dt-url">' + t.url + '</div><div class="dt-body"><div class="dt-line" style="width:40%;height:14px"></div><div class="dt-line" style="width:85%"></div><div class="dt-line" style="width:75%"></div><div class="dt-line" style="width:60%"></div>' +
        '<div style="display:flex;gap:10px;margin-top:16px"><div style="width:150px;height:90px;border-radius:8px;background:linear-gradient(135deg,#ff7a59,#8b6cff)"></div><div style="width:150px;height:90px;border-radius:8px;background:rgba(255,255,255,.08)"></div><div style="width:150px;height:90px;border-radius:8px;background:rgba(255,255,255,.08)"></div></div></div></div>' +
      '<div class="dt-task">' +
        '<div class="dt-apps"><div class="dt-app">' + START + '</div><div class="dt-search"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="#fff" stroke-width="2.2" stroke-linecap="round"><circle cx="10" cy="10" r="7"/><path d="M15.5 15.5 21 21"/></svg>' + t.search + "</div>" +
          '<div class="dt-app run">' + FOLDER.replace("<svg", '<svg width="24" height="24"') + '</div><div class="dt-app on">' + GLOBE + '</div><div class="dt-app run">' + NOTE + '</div><div class="dt-app run"><img src="img/logo.png" alt=""></div><div class="dt-app">' + BAG + '</div><div class="dt-app">' + GEAR + "</div></div>" +
        '<div class="dt-tray">' +
          '<div class="dt-t"><svg viewBox="0 0 16 16"><path d="M4 10l4-4 4 4"/></svg></div>' +
          '<div class="dt-t dt-isa"><span class="tray"><b></b><b></b><b></b><b></b></span><div class="trayhalo" id="halo"></div></div>' +
          '<div class="dt-t dt-sys"><svg viewBox="0 0 16 16"><path d="M1.5 6a9.5 9.5 0 0 1 13 0M4 8.7a6 6 0 0 1 8 0M6.5 11.3a2.4 2.4 0 0 1 3 0"/><circle cx="8" cy="13.5" r=".6" fill="#fff"/></svg>' +
            '<svg viewBox="0 0 16 16"><path d="M2 6h3l4-3v10l-4-3H2zM11.5 5.5a3.5 3.5 0 0 1 0 5M13.5 3.5a6.5 6.5 0 0 1 0 9"/></svg>' +
            '<svg viewBox="0 0 16 16"><rect x="1" y="4.5" width="12" height="7" rx="1.5"/><path d="M15 7v2"/><rect x="2.5" y="6" width="7" height="4" rx=".6" fill="#fff" stroke="none"/></svg></div>' +
          '<div class="dt-clock" id="clk">21:37<br>12/12/2026</div>' +
        "</div></div>";
  }
  function fit() {
    const w = host.clientWidth, h = host.clientHeight;
    if (!w || !h) return;
    const s = opts.fixed ? 1 : Math.max(w / 1280, h / 720);
    root.style.transform = "translate(-50%,-50%) scale(" + s + ")";
  }
  render(); fit();
  if (window.ResizeObserver) new ResizeObserver(fit).observe(host); else addEventListener("resize", fit);
  return { render, fit, root };
};
