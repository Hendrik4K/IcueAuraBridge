// The story of the GIF as a function of time: render(t) puts every element where it belongs at t seconds.
// ?lang=de|en picks the recorded setup run and the few texts that change.
(function () {
  const LANG = new URLSearchParams(location.search).get('lang') === 'de' ? 'de' : 'en';
  const TXT = {
    en: { label: 'IcueAuraBridge-Setup', dl: 'Downloads', done: '335 KB • Done', busy: 'KB of 335 KB', size: 335 },
    de: { label: 'IcueAuraBridge-Setup', dl: 'Downloads', done: '335 KB • Fertig', busy: 'KB von 335 KB', size: 335 }
  }[LANG];
  const SCALE = 1;                         // setup window size in the GIF
  const $ = id => document.getElementById(id);
  const screen = $('screen');

  // ---- setup window frames (prep.py): filmed at WIN.fps, all the same size ----
  const WIN = window.WIN[LANG], WW = WIN.w * SCALE, WH = WIN.h * SCALE, STEP = 1 / WIN.fps;
  const imgs = [];
  function addImg(src) {
    const im = new Image(); im.src = src; im.style.width = WW + 'px'; im.style.height = WH + 'px';
    $('setup').appendChild(im); imgs.push(im); return imgs.length - 1;
  }
  // the wizard: welcome, check (rows tick one by one), setup type (quick), install steps, finish page
  const welcomeImg = addImg(WIN.welcome);
  const checkImgs = WIN.check.map(addImg);
  const chooseImg = addImg(WIN.choose);
  const runImgs = WIN.run.map(addImg);
  const doneImg = addImg(WIN.done);
  if (LANG === 'de') $('dlButton').src = '../docs/badges/download-windows-de.svg';
  $('setupLabel').textContent = TXT.label; $('dlTitle').textContent = TXT.dl;

  // ---- timing (seconds) ----
  const T = {
    toGh: [0.5, 1.9], dbl1: 2.0, browser: 2.35,
    toAsset: [3.0, 4.4], click2: 4.5, dl: [4.6, 5.6],
    toClose: [6.0, 6.9], click3: 7.0, closeB: 7.05, iconIn: 7.1,
    shrink: [7.45, 8.25],                  // full-screen desktop shrinks to the left, the PC slides in
    toSetup: [7.35, 8.75], dbl2: 8.85, setupIn: 9.1
  };
  // "Next >" on the welcome page, "Next >" once the check is done, "Install" on the setup type page
  T.toNext = [T.setupIn + 0.35, T.setupIn + 1.45]; T.click1 = T.setupIn + 1.6; T.checkAt = T.click1 + 0.12;
  T.checked = T.checkAt + checkImgs.length * STEP;   // finished check page
  T.click2 = T.checked + 0.55; T.chooseAt = T.click2 + 0.12;
  T.toInstall = [T.chooseAt + 0.5, T.chooseAt + 0.9]; T.click3 = T.chooseAt + 2.3; T.runAt = T.click3 + 0.15;
  const DONE = T.runAt + runImgs.length * STEP;   // "Up and running." appears; everything joins the colour cycle
  Object.assign(T, { toDone: [DONE + 1.8, DONE + 2.5], click5: DONE + 2.8, closeS: DONE + 2.85, grow: [DONE + 3.0, DONE + 3.8], home: [DONE + 3.0, DONE + 4.2] });
  const END = DONE + 4.7;
  window.SETUP_AT = T.runAt; window.OFF_AT = DONE - 0.7; window.SYNC_AT = DONE; window.DURATION = END;

  // ---- helpers ----
  const clamp = (x, a, b) => Math.max(a, Math.min(b, x));
  const ease = u => u < 0.5 ? 4 * u * u * u : 1 - Math.pow(-2 * u + 2, 3) / 2;
  const prog = (t, a, b) => clamp((t - a) / (b - a), 0, 1);
  // k = 0: the desktop fills the GIF; k = 1: desktop on the left, PC on the right
  function layout(k) {
    const st = screen.style;
    st.left = st.top = (16 * k) + 'px'; st.width = (1280 - 528 * k) + 'px'; st.height = (720 - 32 * k) + 'px'; st.borderRadius = (10 * k) + 'px';
    const pc = $('pc'); pc.style.opacity = 1; pc.style.transform = 'translateX(' + ((1 - k) * 512) + 'px)';   // stays right of the screen
    // full screen shows more of the picture: zoom in further so the airship stays out and the person near the middle
    const ws = $('wall').style; ws.backgroundSize = 'auto ' + (160 - 48 * k) + '%'; ws.backgroundPosition = (32 + 13 * k) + '% ' + (53 - 3 * k) + '%';
  }
  function center(el, dx, dy) {
    const r = el.getBoundingClientRect(), s = screen.getBoundingClientRect();
    return [r.left - s.left + (dx === undefined ? r.width / 2 : dx), r.top - s.top + (dy === undefined ? r.height / 2 : dy)];
  }
  // A hand-made path: a curved Bézier with a gentle wobble that fades out near the target.
  function path(a, b, u, bend, seed) {
    const e = ease(u), dx = b[0] - a[0], dy = b[1] - a[1], len = Math.hypot(dx, dy) || 1;
    const nx = -dy / len, ny = dx / len, k = bend * len;
    const c1 = [a[0] + dx * 0.3 + nx * k, a[1] + dy * 0.3 + ny * k], c2 = [a[0] + dx * 0.75 + nx * k * 0.5, a[1] + dy * 0.75 + ny * k * 0.5];
    const m = 1 - e;
    let x = m * m * m * a[0] + 3 * m * m * e * c1[0] + 3 * m * e * e * c2[0] + e * e * e * b[0];
    let y = m * m * m * a[1] + 3 * m * m * e * c1[1] + 3 * m * e * e * c2[1] + e * e * e * b[1];
    const w = Math.sin(e * Math.PI) * 4.5;
    x += nx * w * Math.sin(e * Math.PI * 3 + seed); y += ny * w * Math.sin(e * Math.PI * 3 + seed);
    return [x, y];
  }
  function show(el, o, sc) { el.style.opacity = o; el.style.transform = sc === undefined ? '' : 'scale(' + sc + ')'; }

  // Fixed targets, measured once in the full-screen layout with the browser shown.
  layout(0); $('browser').style.display = 'block'; $('browser').style.transform = '';
  const GH = center($('gh').querySelector('svg')), ASSET = center($('dlButton')), CLOSE = center($('browser').querySelector('.close'));
  const SICON = center($('setupIcon').querySelector('img'));
  const START = [700, 230];

  const arrow = $('cursor').querySelector('path');
  window.render = function (t) {
    const k = t < T.grow[0] ? ease(prog(t, T.shrink[0], T.shrink[1])) : 1 - ease(prog(t, T.grow[0], T.grow[1]));
    layout(k);
    const sw = 1280 - 528 * k, sh = 720 - 32 * k;

    // windows and icons
    const bOpen = prog(t, T.browser, T.browser + 0.3), bClose = prog(t, T.closeB, T.closeB + 0.22);
    const bVis = t < T.browser ? 0 : t < T.closeB ? ease(bOpen) : 1 - ease(bClose);
    show($('browser'), bVis, 0.9 + 0.1 * (t < T.closeB ? ease(bOpen) : 1 - ease(bClose)));
    $('browser').style.display = bVis > 0 ? '' : 'none';
    $('setupIcon').style.opacity = t < T.grow[0] ? ease(prog(t, T.iconIn, T.iconIn + 0.3)) : 1 - ease(prog(t, T.grow[0], T.grow[0] + 0.5));
    $('gh').querySelector('.sel').style.opacity = (t > T.dbl1 - 0.05 && t < T.browser + 0.3) ? 1 : 0;
    $('setupIcon').querySelector('.sel').style.opacity = (t > T.dbl2 - 0.05 && t < T.setupIn + 0.3) ? 1 : 0;

    // download
    const dp = prog(t, T.dl[0], T.dl[1]);
    $('dlpop').style.opacity = t < T.dl[0] ? 0 : t < T.toClose[0] ? ease(prog(t, T.dl[0], T.dl[0] + 0.2)) : 1 - ease(prog(t, T.toClose[0], T.toClose[0] + 0.3));
    $('dlbar').style.width = (dp * 100) + '%';
    $('dlst').textContent = dp < 1 ? Math.round(dp * TXT.size) + ' ' + TXT.busy : TXT.done;
    $('dlButton').classList.toggle('hot', t > T.toAsset[1] - 0.1 && t < T.dl[1]);
    $('browser').querySelector('.close').classList.toggle('hot', t > T.toClose[1] - 0.1 && t < T.closeB);

    // setup window: welcome, check page (ticking), setup type, the run, then "Finish" closes it
    let idx = -1;
    if (t >= T.setupIn) idx = welcomeImg;
    if (t >= T.checkAt) idx = checkImgs[Math.min(checkImgs.length - 1, Math.floor((t - T.checkAt) / STEP))];
    if (t >= T.chooseAt) idx = chooseImg;
    if (t >= T.runAt) idx = runImgs[Math.min(runImgs.length - 1, Math.floor((t - T.runAt) / STEP))];
    if (t >= DONE) idx = doneImg;
    imgs.forEach((im, i) => { im.style.display = i === idx ? 'block' : 'none'; });
    const su = $('setup'), sLeft = Math.round((752 - WW) / 2 + 40), sTop = Math.round((688 - WH) / 2);
    if (idx >= 0 && t < T.closeS + 0.25) {
      su.style.width = WW + 'px'; su.style.height = WH + 'px'; su.style.left = sLeft + 'px'; su.style.top = sTop + 'px';
      const inn = ease(prog(t, T.setupIn, T.setupIn + 0.25)), out = ease(prog(t, T.closeS, T.closeS + 0.2));
      show(su, inn * (1 - out), 0.94 + 0.06 * inn - 0.04 * out);
    } else su.style.opacity = 0;

    // cursor
    const next = [sLeft + WIN.next[0] * SCALE, sTop + WIN.next[1] * SCALE];
    const install = [sLeft + WIN.install[0] * SCALE, sTop + WIN.install[1] * SCALE];
    const fertig = [sLeft + WIN.fertig[0] * SCALE, sTop + WIN.fertig[1] * SCALE];
    const legs = [
      [T.toGh, START, GH, 0.22, 0.4], [T.toAsset, GH, ASSET, -0.16, 1.7], [T.toClose, ASSET, CLOSE, 0.12, 2.6],
      [T.toSetup, CLOSE, SICON, -0.12, 0.9], [T.toNext, SICON, next, 0.18, 2.1], [T.toInstall, next, install, 0.1, 0.5],
      [T.toDone, install, fertig, -0.2, 1.2],
      [T.home, fertig, START, 0.15, 2.8]
    ];
    let pos = START;
    for (const [span, a, b, bend, seed] of legs) {
      if (t >= span[1]) pos = b;
      else if (t >= span[0]) { pos = path(a, b, (t - span[0]) / (span[1] - span[0]), bend, seed); break; }
      else break;
    }
    pos = [Math.min(pos[0], sw - 20), Math.min(pos[1], sh - 28)];
    const c = $('cursor'); c.style.left = (pos[0] - 2) + 'px'; c.style.top = (pos[1] - 2) + 'px';

    // after "Up and running." the arrow glows in the same colour cycle as the lights
    const g = t < DONE ? 0 : Math.min(1, (t - DONE) / 0.4) * (1 - prog(t, END - 0.6, END));
    if (g > 0) {
      const col = window.lightColor(t);
      arrow.setAttribute('stroke', col); arrow.setAttribute('stroke-width', 1.6 + g * 0.6);
      c.style.filter = 'drop-shadow(0 0 ' + (5 * g).toFixed(1) + 'px ' + col + ') drop-shadow(0 0 ' + (2 * g).toFixed(1) + 'px ' + col + ')';
    } else { arrow.setAttribute('stroke', '#000'); arrow.setAttribute('stroke-width', 1.6); c.style.filter = ''; }

    // click ripple
    const clicks = [T.dbl1, T.dbl1 + 0.18, T.click2, T.click3, T.dbl2, T.dbl2 + 0.18, T.click1, T.click2, T.click3, T.click5];
    let r = 0; clicks.forEach(ct => { const u = (t - ct) / 0.35; if (u >= 0 && u < 1) r = Math.max(r, 1 - u); });
    const rp = $('ripple'); rp.style.left = pos[0] + 'px'; rp.style.top = pos[1] + 'px'; rp.style.opacity = r; rp.style.transform = 'scale(' + (1.4 - r * 0.8) + ')';
    c.style.transform = r > 0.75 ? 'scale(0.9)' : '';

    $('fade').style.opacity = 0;
    window.lights(t);
  };
})();
