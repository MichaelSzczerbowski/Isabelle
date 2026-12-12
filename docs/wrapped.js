// Isabelle Wrapped – te same sceny co w aplikacji (WrappedVideo.Draw), przeniesione 1:1 na <canvas>.
window.WrappedMock = function (canvas, opts) {
  opts = opts || {};
  const W = 1080, H = 1920, SCENE = 5, DURATION = SCENE * 5;
  const ctx = canvas.getContext("2d");
  const K = canvas.width / W;
  const FONT = "'Segoe UI Variable Display','Segoe UI',system-ui,-apple-system,sans-serif";
  const PINK = "rgb(255,140,190)";
  const ease = x => 1 - Math.pow(1 - Math.min(1, Math.max(0, x)), 3);
  const COV = [
    ["#ff7a59", "#c2417e", "#3b2a7a", "#ffc7a8"], ["#3a8dde", "#6c4bd8", "#3a2a8a", "#9be7ff"], ["#2a2a35", "#0f0f14", "#202028", "#f5f5f5"],
    ["#c86dd7", "#3023ae", "#4a2a8a", "#ffd6f0"], ["#ffb347", "#e2576b", "#ff4f8b", "#fff1c2"],
  ];
  const L = {
    en: { period: "Your month", listened: "You listened to music for", hours: "hours", artists: " artists", songs: " different songs",
          no1: "Your number one", plays: " plays", top: "Your top songs", yourArtists: "Your artists" },
    pl: { period: "Twój miesiąc", listened: "Słuchałeś muzyki przez", hours: "godzin", artists: " wykonawców", songs: " różnych utworów",
          no1: "Twój numer 1", plays: " odsłuchań", top: "Twoje ulubione utwory", yourArtists: "Twoi wykonawcy" },
  };
  const D = {
    hours: 40, artists: 63, songs: 214,
    topArtists: { en: [["City After Rain", 142], ["Ola & the Trains", 118], ["Northern Static", 97], ["Marta Wave", 76], ["Bielsko Lo-Fi", 54]],
                 pl: [["Miasto po deszczu", 142], ["Ola i Pociągi", 118], ["Northern Static", 97], ["Marta Wave", 76], ["Bielsko Lo-Fi", 54]] },
    topTracks: { en: [["Night Shift", "City After Rain", 48], ["Glass", "Ola & the Trains", 41], ["Static Bloom", "Northern Static", 33], ["Low Tide", "Marta Wave", 29], ["Last Tram", "Bielsko Lo-Fi", 24]],
                 pl: [["Nocna zmiana", "Miasto po deszczu", 48], ["Szkło", "Ola i Pociągi", 41], ["Static Bloom", "Northern Static", 33], ["Low Tide", "Marta Wave", 29], ["Ostatni tramwaj", "Bielsko Lo-Fi", 24]] },
  };
  let lang = opts.lang || "en";
  const acc = opts.accent || [232, 128, 95];

  function blob(c, x, y, r, a) {
    const g = ctx.createRadialGradient(x, y, 0, x, y, r);
    g.addColorStop(0, "rgba(" + c[0] + "," + c[1] + "," + c[2] + "," + a + ")");
    g.addColorStop(1, "rgba(" + c[0] + "," + c[1] + "," + c[2] + ",0)");
    ctx.fillStyle = g; ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2); ctx.fill();
  }
  function background(t) {
    ctx.fillStyle = "rgb(12,12,16)"; ctx.fillRect(0, 0, W, H);
    const a = acc, c2 = [255 - (a[0] >> 1), (a[1] >> 1) + 40, Math.min(255, a[2] + 90)];
    blob(a, 300 + Math.sin(t * .6) * 160, 420 + Math.cos(t * .5) * 140, 900, .75);
    blob(c2, 820 + Math.cos(t * .45) * 180, 1300 + Math.sin(t * .55) * 200, 1000, .6);
    blob([255, 170, 90], 500 + Math.sin(t * .35 + 2) * 220, 1750 + Math.cos(t * .4) * 120, 700, .35);
    const g = ctx.createLinearGradient(0, 0, 0, H);
    g.addColorStop(0, "rgba(0,0,0,.16)"); g.addColorStop(1, "rgba(0,0,0,.59)");
    ctx.fillStyle = g; ctx.fillRect(0, 0, W, H);
  }
  function text(s, size, bold, x, y, op, center = true, maxW = 920, color) {
    if (op <= 0) return;
    ctx.save(); ctx.globalAlpha *= Math.min(1, op);
    ctx.font = (bold ? 700 : 600) + " " + size + "px " + FONT;
    ctx.fillStyle = color || "#fff"; ctx.textBaseline = "top"; ctx.textAlign = center ? "center" : "left";
    let str = String(s);
    while (ctx.measureText(str).width > maxW && str.length > 2) str = str.slice(0, -2) + "…";
    ctx.fillText(str, x, y + size * .08);
    ctx.restore();
  }
  function rr(x, y, w, h, r) { ctx.beginPath(); if (ctx.roundRect) ctx.roundRect(x, y, w, h, r); else ctx.rect(x, y, w, h); }
  function logo(y, op) {
    const h = [46, 70, 56, 36], x = W / 2 - 4 * 18 / 2 - 12;
    ctx.save(); ctx.globalAlpha *= op;
    for (let i = 0; i < 4; i++) { ctx.fillStyle = i === 1 ? "rgb(255,92,160)" : "#fff"; rr(x + i * 26, y + (70 - h[i]) / 2, 16, h[i], 8); ctx.fill(); }
    ctx.restore();
  }
  function art(i, x, y, w, h, r, round) {
    const c = COV[i % COV.length], g = ctx.createLinearGradient(x, y, x + w, y + h);
    g.addColorStop(0, c[0]); g.addColorStop(.6, c[1]); g.addColorStop(1, c[2]);
    ctx.save();
    if (round) { ctx.beginPath(); ctx.arc(x + w / 2, y + h / 2, w / 2, 0, Math.PI * 2); } else rr(x, y, w, h, r);
    ctx.clip(); ctx.fillStyle = g; ctx.fillRect(x, y, w, h);
    const s = ctx.createRadialGradient(x + w * .3, y + h * .3, 0, x + w * .3, y + h * .3, w * .45);
    s.addColorStop(0, c[3]); s.addColorStop(1, "rgba(255,255,255,0)"); ctx.fillStyle = s; ctx.globalAlpha = .8; ctx.fillRect(x, y, w, h);
    ctx.restore();
  }

  const scenes = [
    function intro(t) {
      const a = ease(t / .8), b = ease((t - .2) / .8);
      logo(640 - (1 - a) * 60, a);
      text("Isabelle", 120, 1, W / 2, 760 + (1 - a) * 80, a);
      text("Wrapped", 120, 1, W / 2, 890 + (1 - b) * 80, b, true, 920, PINK);
      text(L[lang].period, 52, 0, W / 2, 1080, ease((t - .7) / .7) * .85);
    },
    function numbers(t) {
      const k = ease(t / 1.6), l = L[lang];
      text(l.listened, 50, 0, W / 2, 560, ease(t / .5) * .85);
      text(Math.round(D.hours * k), 260, 1, W / 2, 640, ease(t / .5));
      text(l.hours, 70, 1, W / 2, 940, ease((t - .2) / .5));
      const b = ease((t - 1.1) / .6), c = ease((t - 1.5) / .6);
      text(Math.round(D.artists * b) + l.artists, 60, 0, W / 2, 1180 + (1 - b) * 50, b);
      text(Math.round(D.songs * c) + l.songs, 60, 0, W / 2, 1280 + (1 - c) * 50, c);
    },
    function topArtist(t) {
      const [artist, count] = D.topArtists[lang][0], l = L[lang];
      text(l.no1, 56, 0, W / 2, 380, ease(t / .5) * .85, true, 920, PINK);
      const s = ease((t - .2) / .9), r = 330 * (.6 + .4 * s);
      ctx.save(); ctx.globalAlpha *= s;
      ctx.fillStyle = "rgba(255,255,255,.235)"; ctx.beginPath(); ctx.arc(W / 2, 880, r + 18, 0, Math.PI * 2); ctx.fill();
      art(0, W / 2 - r, 880 - r, 2 * r, 2 * r, 0, true);
      ctx.restore();
      const n = ease((t - .8) / .6);
      text(artist, 96, 1, W / 2, 1290 + (1 - n) * 60, n);
      text(count + l.plays, 50, 0, W / 2, 1420 + (1 - n) * 60, n * .8);
    },
    function topTracks(t) {
      text(L[lang].top, 66, 1, W / 2, 300, ease(t / .5));
      let y = 520;
      D.topTracks[lang].forEach((tr, i) => {
        const k = ease((t - .3 - i * .28) / .6), x = 90 + (1 - k) * 160;
        ctx.save(); ctx.globalAlpha *= k;
        text(i + 1, 64, 1, x, y + 40, 1, false, 80, i === 0 ? PINK : null);
        ctx.fillStyle = "rgba(255,255,255,.235)"; rr(x + 90, y, 190, 190, 22); ctx.fill();
        art(i, x + 90, y, 190, 190, 22);
        text(tr[0], 52, 1, x + 320, y + 34, 1, false, 600);
        text(tr[1] + "  ·  " + tr[2] + "×", 40, 0, x + 320, y + 104, .7, false, 600);
        ctx.restore();
        y += 250;
      });
    },
    function outro(t) {
      const a = ease(t / .6);
      text(L[lang].yourArtists, 66, 1, W / 2, 420, a);
      let y = 580;
      D.topArtists[lang].forEach((ar, i) => {
        const k = ease((t - .2 - i * .18) / .5);
        text((i + 1) + ".  " + ar[0], i === 0 ? 72 : 58, 1, W / 2, y + (1 - k) * 40, k, true, 920, i === 0 ? PINK : null);
        y += i === 0 ? 130 : 110;
      });
      const e = ease((t - 1.4) / .7);
      logo(1460, e);
      text("Isabelle Wrapped", 54, 1, W / 2, 1560, e);
    },
  ];

  function draw(t) {
    t = Math.max(0, Math.min(DURATION - .001, t));
    ctx.setTransform(K, 0, 0, K, 0, 0);
    background(t);
    const sc = Math.min(4, Math.floor(t / SCENE)), lt = t - sc * SCENE;
    const fade = lt > SCENE - .35 && sc < 4 ? (SCENE - lt) / .35 : 1;
    ctx.save(); ctx.globalAlpha = Math.max(0, Math.min(1, fade));
    scenes[sc](lt);
    ctx.restore();
    return sc;
  }
  return { draw, DURATION, SCENE, setLang(l) { lang = l; } };
};
