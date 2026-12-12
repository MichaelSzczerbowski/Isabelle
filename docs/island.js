// Wierna makieta wyspy Isabelle (wymiary z IslandWindow.xaml: 180×32 → 370×188, z tekstem 370×284)
window.IslandMock = function (host) {
  const SVG_SEARCH = '<svg class="isl-search" viewBox="0 0 24 24" fill="none" stroke="#fff" stroke-width="2.6" stroke-linecap="round"><circle cx="10" cy="10" r="7.5"/><path d="M16 16l6 6"/></svg>';
  const SVG_FULL = '<svg viewBox="0 0 12 12" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"><path d="M0 4V0h4M8 0h4v4M12 8v4H8M4 12H0V8"/></svg>';
  const SVG_LYR = '<svg viewBox="0 0 12 10" fill="currentColor"><path d="M0 0h12v2H0zM0 4h12v2H0zM0 8h8v2H0z"/></svg>';
  host.innerHTML =
    '<div class="isl-pill">' +
      '<div class="isl-bg"></div><div class="isl-dim"></div>' +
      '<div class="isl-compact"><div class="isl-cover"></div><canvas class="isl-bars" width="34" height="28"></canvas></div>' +
      '<div class="isl-cv"><div class="isl-cover"></div><canvas class="isl-bars" width="32" height="28"></canvas></div>' +
      '<div class="isl-vol"><svg viewBox="0 0 9 16"><path d="M0 5h4l5-5v16l-5-5H0z"/></svg><div class="tr"><i></i></div><b>50</b></div>' +
      '<div class="isl-exp">' +
        '<div class="isl-head"><div class="isl-cover"></div>' +
          '<div class="isl-info"><div class="isl-title"></div><div class="isl-artist"></div></div>' +
          '<div class="isl-side"><div class="isl-side-top">' + SVG_SEARCH + '<canvas class="isl-bars" width="40" height="32"></canvas></div>' +
            '<div class="isl-chips"><span class="isl-chip">' + SVG_FULL + '</span><span class="isl-chip isl-lyrbtn">' + SVG_LYR + '</span><span class="isl-chip isl-app">Spotify</span></div></div>' +
        '</div>' +
        '<div class="isl-lyrics"><div class="isl-lines"></div></div>' +
        '<div class="isl-seek"><i class="bg"></i><i class="fill"></i></div>' +
        '<div class="isl-times"><span class="isl-pos">0:00</span><span class="isl-dur">0:00</span></div>' +
        '<div class="isl-ctrls"><span></span>' +
          '<span><svg width="15" height="15" viewBox="0 0 14 14"><path d="M0 0h2.4v14H0zM14 0v14L3.4 7z"/></svg></span>' +
          '<span><div class="isl-play"><svg class="isl-pp" width="12" height="14" viewBox="0 0 12 14"><path d="M0 0h4v14H0zM8 0h4v14H8z"/></svg></div></span>' +
          '<span><svg width="15" height="15" viewBox="0 0 14 14"><path d="M0 0l10.6 7L0 14zM11.6 0H14v14h-2.4z"/></svg></span><span></span></div>' +
      '</div>' +
      '<div class="isl-handle"></div>' +
    '</div>';
  const q = s => host.querySelector(s);
  const vol = q(".isl-vol"), volFill = q(".isl-vol .tr i"), volTxt = q(".isl-vol b"), cv = q(".isl-cv");
  const pill = q(".isl-pill"), bg = q(".isl-bg"), dim = q(".isl-dim"), comp = q(".isl-compact"), exp = q(".isl-exp"),
        lyrBox = q(".isl-lyrics"), lines = q(".isl-lines"), fill = q(".isl-seek .fill"), handle = q(".isl-handle"),
        bars = host.querySelectorAll("canvas.isl-bars"), lyrBtn = q(".isl-lyrbtn");
  const amp = [.28, .28, .28, .28];
  let song = null, lineEls = [];
  const fmt = s => Math.floor(s / 60) + ":" + String(Math.floor(s % 60)).padStart(2, "0");

  function drawBars(cv, color) {
    const c = cv.getContext("2d"), w = cv.width, h = cv.height, gap = w * .12, bw = (w - gap * 3) / 4;
    c.clearRect(0, 0, w, h); c.fillStyle = color;
    for (let i = 0; i < 4; i++) {
      const bh = Math.max(bw, amp[i] * h), x = i * (bw + gap), y = (h - bh) / 2, r = bw / 2;
      c.beginPath();
      if (c.roundRect) c.roundRect(x, y, bw, bh, r); else c.rect(x, y, bw, bh);
      c.fill();
    }
  }

  return {
    pill,
    setSong(s) {
      song = s;
      host.style.setProperty("--isl-cover", s.cover);
      host.style.setProperty("--isl-acc-glow", s.accent + "55");
      host.querySelectorAll(".isl-title").forEach(e => e.textContent = s.title);
      host.querySelectorAll(".isl-artist").forEach(e => e.textContent = s.artist);
      q(".isl-dur").textContent = fmt(s.dur);
      q(".isl-app").textContent = s.app || "Spotify";
      lines.innerHTML = s.lyrics.map(l => '<div class="isl-line">' + l.split(" ").map(x => "<w>" + x + "</w>").join(" ") + "</div>").join("");
      lineEls = [...lines.children];
    },
    // st: { open 0..1, lyrics 0..1, pos (s), line (np. 1.4 = linijka 1, 40% zaśpiewane), playing, t, x, scale, opacity }
    render(st) {
      const open = Math.max(0, Math.min(1, st.open || 0)), ly = Math.max(0, Math.min(1, st.lyrics || 0));
      const vb = Math.max(0, Math.min(1, st.vol || 0)), vt = Math.max(0, Math.min(1, st.vert || 0));
      let w = 180 + (370 - 180) * open, h = 32 + ((188 + 96 * ly) - 32) * open;
      w += (240 - w) * vb; h += (36 - h) * vb;
      w += (32 - w) * vt; h += (150 - h) * vt;
      const r = Math.min(Math.min(w, h) / 2, 38);
      pill.style.width = w + "px"; pill.style.height = h + "px"; pill.style.left = (-w / 2 + (st.x || 0)) + "px"; pill.style.borderRadius = r + "px";
      pill.style.transform = "scale(" + (st.press ? 1 - st.press : 1) + ")";
      pill.style.transformOrigin = "50% 0";
      host.style.opacity = st.opacity == null ? 1 : st.opacity;
      comp.style.opacity = Math.max(0, 1 - open * 2.2 - vb * 2.2 - vt * 2.5);
      vol.style.opacity = Math.max(0, vb * 1.6 - .6);
      volFill.style.width = Math.round((st.volume || 0) * 100) + "%"; volTxt.textContent = Math.round((st.volume || 0) * 100);
      cv.style.opacity = Math.max(0, vt * 1.6 - .6);
      exp.style.opacity = Math.max(0, Math.min(1, (open - .35) / .5));
      bg.style.opacity = open * .95; dim.style.opacity = open;
      handle.style.opacity = Math.max(0, (open - .7) / .3);
      lyrBox.style.height = 96 * ly + "px"; lyrBox.style.marginTop = (12 * ly) + "px";
      lyrBtn.classList.toggle("on", ly > .5);
      if (song) {
        const pos = st.pos || 0;
        fill.style.width = "calc(" + Math.min(100, pos / song.dur * 100) + "%)";
        q(".isl-pos").textContent = fmt(pos);
        const li = Math.max(0, st.line || 0), cur = Math.floor(li), part = li - cur;
        lineEls.forEach((el, k) => {
          el.classList.toggle("cur", k === cur);
          const ws = el.querySelectorAll("w");
          ws.forEach((x, j) => x.style.setProperty("--f", k < cur ? "100%" : k > cur ? "0%" : (Math.max(0, Math.min(1, part * ws.length - j)) * 100).toFixed(1) + "%"));
        });
        const target = lineEls[cur] ? lineEls[cur].offsetTop : 0;
        lines.style.transform = "translateY(" + (26 - target) + "px)";
      }
      const t = st.t || 0;
      for (let i = 0; i < 4; i++) {
        const a = st.playing === false ? .28 : Math.min(1, Math.max(.2, .3 + .7 * Math.abs(Math.sin(t * (4.2 + i * 1.3) + i * 1.1)) * (.7 + .3 * Math.sin(t * 2 + i))));
        amp[i] += (a - amp[i]) * .5;
      }
      const col = song ? song.accent : "#fff";
      bars.forEach(cv => drawBars(cv, col));
    },
  };
};
