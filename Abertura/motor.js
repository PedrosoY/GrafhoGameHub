// =====================================================
// MOTOR DAS ABERTURAS — logo (espada + escudo separados),
// ferramentas de animação, partículas e sons sintetizados.
// Usado por aberturas.html e editor.html.
// =====================================================
// =====================================================
// LOGO (redesenhada em vetor a partir do PNG)
// =====================================================
const NOS = {
  A: [92, 41, '#1aa9d8', 8],   B: [168, 89, '#1597c6', 8],   C: [203, 172, '#0b5d7d', 8.5],
  D: [32, 205, '#0b5d7d', 8.5], E: [193, 68, '#20bfe9', 7.5], F: [212, 51, '#1290bd', 8.5],
  P: [-4, 238, '#0a5878', 6.5], G: [262, 8, '#22c4ec', 8],   H: [162, 32, '#22c4ec', 8],   I: [224, 103, '#22c4ec', 8]
};
const ESCUDO = [['A', 'D'], ['A', 'B'], ['A', 'C'], ['D', 'C'], ['B', 'C']];
const PUNHO = [['H', 'F'], ['H', 'E'], ['F', 'I'], ['E', 'I']];
const PONTA = [-4, 238];
const EIXO = [0.757, -0.653]; // direção da lâmina (ponta -> cabo)

const svg = document.getElementById('logo');
const $ = s => svg.querySelector(s);
const $$ = s => [...svg.querySelectorAll(s)];

function linha(a, b, cor, cls) {
  const [x1, y1] = NOS[a], [x2, y2] = NOS[b];
  return `<line class="lin ${cls}" id="l${a}${b}" x1="${x1}" y1="${y1}" x2="${x2}" y2="${y2}" pathLength="1" stroke="${cor}" stroke-width="4.5"/>`;
}
function no(n) {
  const [x, y, cor, r] = NOS[n];
  return `<circle class="no" id="n${n}" cx="${x}" cy="${y}" r="${r}" fill="${cor}"/>`;
}

function montar() {
  const raios = Array.from({ length: 14 }, (_, i) => {
    const a = i / 14 * Math.PI * 2;
    return `<line x1="640" y1="125" x2="${640 + Math.cos(a) * 1100}" y2="${125 + Math.sin(a) * 1100}" stroke="url(#gRaio)" stroke-width="${i % 2 ? 6 : 14}"/>`;
  }).join('');
  const [cx0, cy0] = [PONTA[0] - EIXO[0] * 900, PONTA[1] - EIXO[1] * 900];
  const [cx1, cy1] = [PONTA[0] + EIXO[0] * 1200, PONTA[1] + EIXO[1] * 1200];

  svg.innerHTML = `
  <defs>
    <linearGradient id="gEsp" gradientUnits="userSpaceOnUse" x1="${PONTA[0]}" y1="${PONTA[1]}" x2="262" y2="8">
      <stop offset="0" stop-color="#0a5878"/><stop offset=".55" stop-color="#0e6f93"/><stop offset="1" stop-color="#22c4ec"/>
    </linearGradient>
    <radialGradient id="gOrbe"><stop offset="0" stop-color="#ffffff"/><stop offset=".35" stop-color="#9ff0ff"/><stop offset="1" stop-color="#16c6f2" stop-opacity="0"/></radialGradient>
    <linearGradient id="gRaio" gradientUnits="userSpaceOnUse" x1="640" y1="125" x2="1200" y2="125">
      <stop offset="0" stop-color="#bff6ff"/><stop offset="1" stop-color="#16c6f2" stop-opacity="0"/>
    </linearGradient>
    <linearGradient id="gLaser" x1="0" x2="1"><stop offset="0" stop-color="#16c6f2" stop-opacity="0"/><stop offset=".8" stop-color="#bff6ff"/><stop offset="1" stop-color="#fff"/></linearGradient>
    <linearGradient id="gRastro" gradientUnits="userSpaceOnUse" x1="-60" y1="0" x2="320" y2="0">
      <stop offset="0" stop-color="#ffffff"/><stop offset="1" stop-color="#7fe6ff"/>
    </linearGradient>
    <radialGradient id="gEsfera" cx=".38" cy=".32"><stop offset="0" stop-color="#ffffff" stop-opacity=".95"/><stop offset=".55" stop-color="#c9f3ff" stop-opacity=".55"/><stop offset=".9" stop-color="#16c6f2" stop-opacity=".35"/><stop offset="1" stop-color="#16c6f2" stop-opacity=".9"/></radialGradient>
    <filter id="brilho" x="-50%" y="-50%" width="200%" height="200%">
      <feGaussianBlur stdDeviation="5" result="b"/><feMerge><feMergeNode in="b"/><feMergeNode in="b"/><feMergeNode in="SourceGraphic"/></feMerge>
    </filter>
    <filter id="borrao" x="-100%" y="-100%" width="300%" height="300%"><feGaussianBlur stdDeviation="14"/></filter>
    <clipPath id="clipTexto"><rect id="rCorte" x="280" y="-80" width="1060" height="400"/></clipPath>
  </defs>

  <g id="raios" class="giro" opacity="0">${raios}</g>
  <circle id="orbe" cx="640" cy="125" r="60" fill="url(#gOrbe)" filter="url(#borrao)" opacity="0"/>
  <line id="corte" class="lin" x1="${cx0}" y1="${cy0}" x2="${cx1}" y2="${cy1}" pathLength="1" stroke="#eaffff" stroke-width="10" filter="url(#brilho)" opacity="0"/>

  <g id="tudo">
    <g id="icone">
      <g id="escudo">
        <g id="escudoLinhas">${ESCUDO.map(([a, b]) => linha(a, b, '#0d6788', 'esc')).join('')}</g>
        <g id="escudoNos">${['A', 'B', 'C', 'D'].map(no).join('')}</g>
      </g>
      <g id="espada">
        <line class="lin" id="lamina" x1="${PONTA[0]}" y1="${PONTA[1]}" x2="262" y2="8" pathLength="1" stroke="url(#gEsp)" stroke-width="4.5"/>
        <line id="reflexo" x1="${PONTA[0]}" y1="${PONTA[1]}" x2="262" y2="8" pathLength="1" stroke="#ffffff" stroke-width="5" stroke-linecap="round"
              stroke-dasharray="0.07 1.3" stroke-dashoffset="1.2" filter="url(#brilho)" opacity="0"/>
        ${PUNHO.map(([a, b]) => linha(a, b, '#1a9fcd', 'pun')).join('')}
        ${['P', 'E', 'F', 'G', 'H', 'I'].map(no).join('')}
      </g>
    </g>
    <g id="texto" clip-path="url(#clipTexto)">
      <text id="gR" class="txt" x="300" y="185" textLength="965" lengthAdjust="spacingAndGlyphs" font-size="232" style="fill:#ff2f6e;mix-blend-mode:screen" opacity="0">GRAFHO</text>
      <text id="gB" class="txt" x="300" y="185" textLength="965" lengthAdjust="spacingAndGlyphs" font-size="232" style="fill:#2f7dff;mix-blend-mode:screen" opacity="0">GRAFHO</text>
      <text id="tGrafho" class="txt" x="300" y="185" textLength="965" lengthAdjust="spacingAndGlyphs" font-size="232">GRAFHO</text>
      <path id="risco" d="M748,126 C820,98 905,93 1005,86 S1190,82 1290,132" pathLength="1"/>
      <text id="tSub" class="txt" x="302" y="257" textLength="950" lengthAdjust="spacingAndGlyphs" font-size="50">GAME RESEARCH ACADEMY - FHO</text>
    </g>
    <rect id="laser" x="0" y="-70" width="90" height="360" fill="url(#gLaser)" opacity="0"/>
  </g>`;
}

// =====================================================
// FERRAMENTAS
// =====================================================
const anim = (el, kf, o) => el.animate(kf, Object.assign({ fill: 'both', easing: 'cubic-bezier(.2,.8,.2,1)' }, o));
const camera = document.getElementById('camera');
const flashEl = document.getElementById('flash');
const fundo = document.getElementById('fundo');
let timers = [];
const depois = (ms, f) => timers.push(setTimeout(f, ms));

function desenhar(el, delay, dur, easing = 'ease-in-out') {
  return anim(el, [{ strokeDashoffset: 1 }, { strokeDashoffset: 0 }], { delay, duration: dur, easing });
}
function pop(el, delay, dur = 450) {
  return anim(el, [
    { transform: 'scale(0)', opacity: 0 },
    { transform: 'scale(1.8)', opacity: 1, offset: .55 },
    { transform: 'scale(1)', opacity: 1 }
  ], { delay, duration: dur });
}
function some(el, delay = 0) { return anim(el, [{ opacity: 0 }, { opacity: 0 }], { delay: 0, duration: 1 + delay, fill: 'none' }); }
function flash(delay, forca = .9, dur = 650) {
  anim(flashEl, [{ opacity: 0 }, { opacity: forca, offset: .08 }, { opacity: 0 }], { delay, duration: dur, easing: 'ease-out' });
}
function tremer(delay, forca = 14, dur = 520) {
  const k = [0, -1, .8, -.6, .45, -.3, .15, 0].map((f, i) => ({ transform: `translate(${f * forca * (i % 2 ? 1 : -.6)}px, ${f * forca}px)` }));
  anim(camera, k, { delay, duration: dur, easing: 'linear', fill: 'none' });
}
function onda(x, y, delay, escala = 28, cor = '#9feaff', dur = 900) {
  const c = document.createElementNS('http://www.w3.org/2000/svg', 'circle');
  c.setAttribute('cx', x); c.setAttribute('cy', y); c.setAttribute('r', 10);
  c.setAttribute('fill', 'none'); c.setAttribute('stroke', cor); c.setAttribute('stroke-width', 3);
  c.setAttribute('vector-effect', 'non-scaling-stroke');
  ($('#tudo') || svg).appendChild(c); // dentro da câmera: acompanha o zoom
  anim(c, [{ transform: 'scale(0)', opacity: 0 }, { transform: 'scale(.3)', opacity: 1, offset: .05 }, { transform: `scale(${escala})`, opacity: 0 }], { delay, duration: dur, easing: 'cubic-bezier(.1,.7,.3,1)' });
}
function brilharNo(n, delay) {
  anim($('#n' + n), [{ fill: '#ffffff', transform: 'scale(2.2)' }, { fill: NOS[n][2], transform: 'scale(1)' }], { delay, duration: 700, fill: 'none' });
}
function revelarTexto(delay, dur = 800) {
  anim($('#rCorte'), [{ transform: 'scaleX(0)' }, { transform: 'scaleX(1)' }], { delay, duration: dur, easing: 'cubic-bezier(.6,0,.2,1)' });
  anim($('#laser'), [
    { transform: 'translateX(220px)', opacity: 0 },
    { transform: 'translateX(260px)', opacity: 1, offset: .05 },
    { transform: 'translateX(1290px)', opacity: 1, offset: .92 },
    { transform: 'translateX(1320px)', opacity: 0 }
  ], { delay, duration: dur, easing: 'cubic-bezier(.6,0,.2,1)' });
}

// =====================================================
// PARTÍCULAS (canvas por cima)
// =====================================================
const cv = document.getElementById('cv'), cx = cv.getContext('2d');
const cvTopo = document.getElementById('cvTopo'), cxTopo = cvTopo.getContext('2d');
let pintor = null, pintorTopo = null; // desenhos extras de cada versão (atrás e na frente da logo)
let P = [], estrelas = [], modoEstrelas = false, inicioEstrelas = 0, W = 0, H = 0;
function ajustar() {
  const d = devicePixelRatio || 1; W = innerWidth; H = innerHeight;
  cv.width = W * d; cv.height = H * d; cx.setTransform(d, 0, 0, d, 0, 0);
  cvTopo.width = W * d; cvTopo.height = H * d; cxTopo.setTransform(d, 0, 0, d, 0, 0);
}
addEventListener('resize', ajustar); ajustar();

// ponto da cena (coordenadas da logo) → tela, já com o zoom/giro da câmera (#tudo)
function tela(x, y) {
  const p = svg.createSVGPoint(); p.x = x; p.y = y;
  const r = p.matrixTransform(($('#tudo') || svg).getScreenCTM());
  return [r.x, r.y];
}
function faiscas(x, y, n = 40, vel = 8, cor = '170,240,255') {
  const [sx, sy] = tela(x, y);
  for (let i = 0; i < n; i++) {
    const a = Math.random() * Math.PI * 2, v = vel * (.25 + Math.random());
    P.push({ x: sx, y: sy, vx: Math.cos(a) * v, vy: Math.sin(a) * v, vida: 1, dec: .012 + Math.random() * .022, tam: 1 + Math.random() * 2.4, cor });
  }
}
function iniciarEstrelas() {
  estrelas = Array.from({ length: 420 }, () => ({ x: Math.random() * 2 - 1, y: Math.random() * 2 - 1, z: Math.random() }));
  modoEstrelas = true; inicioEstrelas = performance.now();
}
let ultimo = performance.now();
function quadro(agora) {
  const dt = Math.min(50, agora - ultimo); ultimo = agora;
  cx.clearRect(0, 0, W, H); cxTopo.clearRect(0, 0, W, H);
  if (pintor) { cx.save(); pintor(cx, agora, dt); cx.restore(); }
  if (pintorTopo) { cxTopo.save(); pintorTopo(cxTopo, agora, dt); cxTopo.restore(); }
  cx.globalCompositeOperation = 'lighter';

  if (modoEstrelas) {
    const t = agora - inicioEstrelas;
    const vel = (.02 + 1.4 * Math.exp(-t / 850)) * dt / 1000;
    const f = Math.min(W, H) * .5;
    for (const s of estrelas) {
      const z0 = s.z; s.z -= vel;
      if (s.z < .03) { s.z = 1; s.x = Math.random() * 2 - 1; s.y = Math.random() * 2 - 1; continue; }
      const px = W / 2 + s.x * f / s.z, py = H / 2 + s.y * f / s.z;
      const qx = W / 2 + s.x * f / z0, qy = H / 2 + s.y * f / z0;
      const a = Math.min(1, (1 - s.z) * 1.3);
      cx.strokeStyle = `rgba(120,215,255,${a})`; cx.lineWidth = (1 - s.z) * 2.4 + .3;
      cx.beginPath(); cx.moveTo(qx, qy); cx.lineTo(px + .1, py); cx.stroke();
    }
  }

  for (const p of P) {
    p.x += p.vx; p.y += p.vy; p.vx *= .955; p.vy = p.vy * .955 + .06; p.vida -= p.dec;
    cx.strokeStyle = `rgba(${p.cor},${Math.max(0, p.vida)})`; cx.lineWidth = p.tam;
    cx.beginPath(); cx.moveTo(p.x - p.vx * 2.5, p.y - p.vy * 2.5); cx.lineTo(p.x, p.y); cx.stroke();
  }
  P = P.filter(p => p.vida > 0);
  requestAnimationFrame(quadro);
}
requestAnimationFrame(quadro);

// =====================================================
// SOM (sintetizado, sem arquivos)
// =====================================================
let ac = null, mestre = null, somLigado = true, reverb = null;
function prepararSom() {
  if (!ac) {
    ac = new AudioContext();
    reverb = ac.createConvolver();
    const len = ac.sampleRate * 2.6, b = ac.createBuffer(2, len, ac.sampleRate);
    for (let c = 0; c < 2; c++) { const d = b.getChannelData(c); for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / len, 3); }
    reverb.buffer = b;
    const molhado = ac.createGain(); molhado.gain.value = .45;
    reverb.connect(molhado).connect(ac.destination);
  }
  if (mestre) { mestre.gain.setTargetAtTime(0, ac.currentTime, .05); }
  mestre = ac.createGain(); mestre.gain.value = somLigado ? .9 : 0;
  if (!ac.__comp) {
    const comp = ac.createDynamicsCompressor();
    comp.threshold.value = -16; comp.knee.value = 8; comp.ratio.value = 6; comp.attack.value = .003; comp.release.value = .25;
    comp.connect(ac.destination); ac.__comp = comp;
  }
  mestre.connect(ac.__comp); mestre.connect(reverb);
}
const T = t => ac.currentTime + t;
function env(g, t, ataque, vol, dur) {
  g.gain.setValueAtTime(.0001, T(t)); g.gain.exponentialRampToValueAtTime(vol, T(t + ataque)); g.gain.exponentialRampToValueAtTime(.0001, T(t + dur));
}
function boom(t, f = 52, dur = 1.8, vol = .9) {
  taiko(t, vol * .6, f * 1.2);
  const o = ac.createOscillator(), g = ac.createGain();
  o.frequency.setValueAtTime(f * 2.6, T(t)); o.frequency.exponentialRampToValueAtTime(f, T(t + .22));
  env(g, t, .01, vol, dur); o.connect(g).connect(mestre); o.start(T(t)); o.stop(T(t + dur + .1));
}
function ruido(t, dur, f1, f2, vol = .4, q = 1.2) {
  const n = ac.createBufferSource(), b = ac.createBuffer(1, ac.sampleRate * dur, ac.sampleRate), d = b.getChannelData(0);
  for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
  n.buffer = b; const fl = ac.createBiquadFilter(); fl.type = 'bandpass'; fl.Q.value = q;
  fl.frequency.setValueAtTime(f1, T(t)); fl.frequency.exponentialRampToValueAtTime(f2, T(t + dur));
  const g = ac.createGain(); env(g, t, dur * .5, vol, dur);
  n.connect(fl).connect(g).connect(mestre); n.start(T(t));
}
function nota(t, f, dur = 1.5, vol = .15, tipo = 'triangle', ataque = .01) {
  const o = ac.createOscillator(), g = ac.createGain(); o.type = tipo; o.frequency.value = f;
  env(g, t, ataque, vol, dur); o.connect(g).connect(mestre); o.start(T(t)); o.stop(T(t + dur + .1));
}
function acorde(t, fs, dur = 3, vol = .08, tipo = 'sawtooth', ataque = .6) {
  for (const f of fs) {
    const o = ac.createOscillator(), g = ac.createGain(), lp = ac.createBiquadFilter();
    o.type = tipo; o.frequency.value = f; o.detune.value = (Math.random() - .5) * 14;
    lp.type = 'lowpass'; lp.frequency.value = 1400;
    env(g, t, ataque, vol, dur); o.connect(lp).connect(g).connect(mestre); o.start(T(t)); o.stop(T(t + dur + .1));
  }
}
function metal(t, vol = .25) { clang(t, 640, vol * 2.2); }

// ===== SONS ÉPICOS =====
function painel(pan) { const p = ac.createStereoPanner(); p.pan.value = pan; return p; }
function ruidoBuf(dur) {
  const b = ac.createBuffer(1, Math.max(1, ac.sampleRate * dur), ac.sampleRate), d = b.getChannelData(0);
  for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
  const n = ac.createBufferSource(); n.buffer = b; return n;
}
// lâmina cortando o ar: ruído com filtro que varre + leve assobio, atravessa o estéreo
function whoosh(t, dur = .32, forca = .6, de = -.7, para = .7) {
  const n = ruidoBuf(dur), bp = ac.createBiquadFilter(), g = ac.createGain(), pn = ac.createStereoPanner();
  bp.type = 'bandpass'; bp.Q.value = 2.2;
  bp.frequency.setValueAtTime(350, T(t)); bp.frequency.exponentialRampToValueAtTime(3800, T(t + dur * .55)); bp.frequency.exponentialRampToValueAtTime(900, T(t + dur));
  g.gain.setValueAtTime(.0001, T(t)); g.gain.exponentialRampToValueAtTime(forca, T(t + dur * .5)); g.gain.exponentialRampToValueAtTime(.0001, T(t + dur));
  pn.pan.setValueAtTime(de, T(t)); pn.pan.linearRampToValueAtTime(para, T(t + dur));
  n.connect(bp).connect(g).connect(pn).connect(mestre); n.start(T(t));
  const o = ac.createOscillator(), go = ac.createGain(); o.type = 'sine';
  o.frequency.setValueAtTime(700, T(t)); o.frequency.exponentialRampToValueAtTime(2200, T(t + dur * .5)); o.frequency.exponentialRampToValueAtTime(500, T(t + dur));
  go.gain.setValueAtTime(.0001, T(t)); go.gain.exponentialRampToValueAtTime(forca * .08, T(t + dur * .5)); go.gain.exponentialRampToValueAtTime(.0001, T(t + dur));
  o.connect(go).connect(pn); o.start(T(t)); o.stop(T(t + dur + .05));
}
// choque de metal: parciais inarmônicos (sino/lâmina) + estalo inicial
function clang(t, base = 620, vol = .5, pan = 0) {
  const pn = painel(pan); pn.connect(mestre);
  [[1, 1.4], [2.76, 1.1], [5.4, .8], [8.93, .55], [13.3, .35], [1.5, .9], [3.9, .7]].forEach(([r, d], i) => {
    const o = ac.createOscillator(), g = ac.createGain();
    o.type = 'sine'; o.frequency.value = base * r * (1 + (Math.random() - .5) * .006);
    const v = vol / (1 + i * .9);
    g.gain.setValueAtTime(.0001, T(t)); g.gain.exponentialRampToValueAtTime(v, T(t + .002)); g.gain.exponentialRampToValueAtTime(.0001, T(t + d * 1.6));
    o.connect(g).connect(pn); o.start(T(t)); o.stop(T(t + d * 1.6 + .05));
  });
  const n = ruidoBuf(.09), hp = ac.createBiquadFilter(), g = ac.createGain();
  hp.type = 'highpass'; hp.frequency.value = 2500;
  g.gain.setValueAtTime(vol * 1.4, T(t)); g.gain.exponentialRampToValueAtTime(.0001, T(t + .09));
  n.connect(hp).connect(g).connect(pn); n.start(T(t));
}
// tambor grande (taiko)
function taiko(t, vol = 1, f = 62) {
  const o = ac.createOscillator(), g = ac.createGain();
  o.frequency.setValueAtTime(f * 2.4, T(t)); o.frequency.exponentialRampToValueAtTime(f, T(t + .09)); o.frequency.exponentialRampToValueAtTime(f * .7, T(t + .9));
  g.gain.setValueAtTime(.0001, T(t)); g.gain.exponentialRampToValueAtTime(vol, T(t + .004)); g.gain.exponentialRampToValueAtTime(.0001, T(t + 1.1));
  o.connect(g).connect(mestre); o.start(T(t)); o.stop(T(t + 1.2));
  const n = ruidoBuf(.18), lp = ac.createBiquadFilter(), gn = ac.createGain();
  lp.type = 'lowpass'; lp.frequency.value = 900;
  gn.gain.setValueAtTime(vol * .7, T(t)); gn.gain.exponentialRampToValueAtTime(.0001, T(t + .18));
  n.connect(lp).connect(gn).connect(mestre); n.start(T(t));
}
// espada cravando no escudo: pancada grave + corpo de metal grosso + choque
function escudo(t, vol = 1) {
  taiko(t, vol, 48); taiko(t + .012, vol * .6, 95);
  clang(t, 310, vol * .55); clang(t + .004, 905, vol * .3, .25);
  const n = ruidoBuf(.5), lp = ac.createBiquadFilter(), g = ac.createGain();
  lp.type = 'lowpass'; lp.frequency.setValueAtTime(4000, T(t)); lp.frequency.exponentialRampToValueAtTime(200, T(t + .5));
  g.gain.setValueAtTime(vol * .8, T(t)); g.gain.exponentialRampToValueAtTime(.0001, T(t + .5));
  n.connect(lp).connect(g).connect(mestre); n.start(T(t));
}
// "BRAAAM" de trailer: metais graves com filtro abrindo
function braam(t, dur = 3, vol = .22) {
  const lp = ac.createBiquadFilter(), g = ac.createGain(), ws = ac.createWaveShaper();
  const curva = new Float32Array(1024); for (let i = 0; i < 1024; i++) { const x = i / 512 - 1; curva[i] = Math.tanh(x * 2.5); } ws.curve = curva;
  lp.type = 'lowpass'; lp.Q.value = 3;
  lp.frequency.setValueAtTime(180, T(t)); lp.frequency.exponentialRampToValueAtTime(1600, T(t + .35)); lp.frequency.exponentialRampToValueAtTime(400, T(t + dur));
  g.gain.setValueAtTime(.0001, T(t)); g.gain.exponentialRampToValueAtTime(vol, T(t + .06)); g.gain.exponentialRampToValueAtTime(vol * .6, T(t + dur * .6)); g.gain.exponentialRampToValueAtTime(.0001, T(t + dur));
  ws.connect(lp).connect(g).connect(mestre);
  [36.7, 36.9, 55, 73.4, 73.6, 110].forEach(f => {
    const o = ac.createOscillator(); o.type = 'sawtooth'; o.frequency.value = f; o.detune.value = (Math.random() - .5) * 18;
    o.connect(ws); o.start(T(t)); o.stop(T(t + dur + .05));
  });
}
// subida tensa antes do impacto (ruído + tom subindo)
function tensao(t, dur = 1.2, vol = .25) { subida(t, dur); ruido(t, dur, 200, 6000, vol, .7); }
function subida(t, dur) {
  const o = ac.createOscillator(), g = ac.createGain(), lp = ac.createBiquadFilter();
  o.type = 'sawtooth'; o.frequency.setValueAtTime(60, T(t)); o.frequency.exponentialRampToValueAtTime(700, T(t + dur));
  lp.type = 'lowpass'; lp.frequency.setValueAtTime(200, T(t)); lp.frequency.exponentialRampToValueAtTime(5000, T(t + dur));
  g.gain.setValueAtTime(.0001, T(t)); g.gain.exponentialRampToValueAtTime(.18, T(t + dur)); g.gain.exponentialRampToValueAtTime(.0001, T(t + dur + .05));
  o.connect(lp).connect(g).connect(mestre); o.start(T(t)); o.stop(T(t + dur + .1));
}

// =====================================================
// UTILIDADES DAS CENAS
// =====================================================
const NS = 'http://www.w3.org/2000/svg';
function el(tag, attrs = {}, pai = null, antes = null) {
  const e = document.createElementNS(NS, tag);
  for (const k in attrs) e.setAttribute(k, attrs[k]);
  pai = pai || $('#tudo');
  antes ? pai.insertBefore(e, antes) : pai.appendChild(e);
  return e;
}
// câmera: põe o ponto (px,py) no centro da tela com zoom s
const focoEm = (px, py, s) => `translate(${(s * (640 - px)).toFixed(1)}px, ${(-5 - s * (py - 125)).toFixed(1)}px) scale(${s})`;
const IDENT = 'translate(0px, 0px) scale(1)';
const [UX, UY] = EIXO;
const ao = d => [UX * d, UY * d];
const pose = (x, y, r, sx = 1, sy = 1) => `translate(${x.toFixed(1)}px, ${y.toFixed(1)}px) rotate(${r}deg) scale(${sx}, ${sy})`;

// monta keyframes a partir de [ms, {props}] (offset calculado)
function linhaDoTempo(lista, total) {
  return lista.map(([ms, k]) => Object.assign({ offset: Math.min(1, Math.max(0, ms / total)) }, k));
}
function mostrarEscudo(delay, dur = 300) {
  ESCUDO.forEach(([a, b], i) => desenhar($('#l' + a + b), delay + i * 40, dur));
  ['A', 'B', 'C', 'D'].forEach((n, i) => pop($('#n' + n), delay + i * 50, 380));
}
function riscoGolpe(t) {
  desenhar($('#risco'), t, 230, 'cubic-bezier(.7,0,.2,1)');
  anim($('#risco'), [{ filter: 'drop-shadow(0 0 14px #bff6ff)' }, { filter: 'drop-shadow(0 0 0 #16c6f2)' }], { delay: t, duration: 900, fill: 'none' });
  if (ac) { whoosh(t / 1000 - .07, .22, .4, -.5, .7); clang(t / 1000, 1100, .18, .5); }
}
function subtitulo(t, dur = 1100) {
  anim($('#tSub'), [{ opacity: 0, letterSpacing: '26px' }, { opacity: 1, letterSpacing: '0px' }], { delay: t, duration: dur });
}
function prepararNome() { const g = $('#tGrafho'); g.style.transformBox = 'fill-box'; g.style.transformOrigin = 'center'; return g; }
// nome cai pesado na tela
function nomeImpacto(t) {
  anim(prepararNome(), [
    { transform: 'scale(2.6)', opacity: 0, filter: 'blur(10px)', easing: 'cubic-bezier(.8,0,1,.5)' },
    { transform: 'scale(.97)', opacity: 1, filter: 'blur(0px)', offset: .55, easing: 'ease-out' },
    { transform: 'scale(1)', opacity: 1, filter: 'blur(0px)' }
  ], { delay: t - 200, duration: 380 });
  flash(t - 20, .35, 350); tremer(t - 20, 20, 520);
  depois(t - 20, () => { for (let x = 320; x <= 1250; x += 62) faiscas(x, 190, 6, 4, '120,190,215'); });
  riscoGolpe(t + 450); subtitulo(t + 800);
  if (ac) { taiko((t - 20) / 1000, 1.1, 40); braam((t - 20) / 1000, 3, .22); clang(t / 1000, 420, .22); }
  return t + 1900;
}
// nome surge devagar, com brilho
function nomeSuave(t) {
  anim(prepararNome(), [
    { opacity: 0, transform: 'scale(1.08)', filter: 'blur(14px)' },
    { opacity: 1, transform: 'scale(1)', filter: 'blur(0px)' }
  ], { delay: t, duration: 1500, easing: 'cubic-bezier(.2,.7,.2,1)' });
  desenhar($('#risco'), t + 900, 800, 'ease-in-out');
  subtitulo(t + 1100, 1400);
  return t + 2600;
}

// ----- sons extras -----
function tiro(t, vol = .3) {
  const o = ac.createOscillator(), g = ac.createGain(), lp = ac.createBiquadFilter();
  o.type = 'square'; o.frequency.setValueAtTime(1500, T(t)); o.frequency.exponentialRampToValueAtTime(140, T(t + .13));
  lp.type = 'lowpass'; lp.frequency.value = 3200;
  g.gain.setValueAtTime(vol, T(t)); g.gain.exponentialRampToValueAtTime(.0001, T(t + .15));
  o.connect(lp).connect(g).connect(mestre); o.start(T(t)); o.stop(T(t + .17));
  const n = ruidoBuf(.07), gn = ac.createGain(); gn.gain.setValueAtTime(vol * .8, T(t)); gn.gain.exponentialRampToValueAtTime(.0001, T(t + .07));
  n.connect(gn).connect(mestre); n.start(T(t));
}
function boing(t, de = 220, para = 880, dur = .22, vol = .18, tipo = 'sine') {
  const o = ac.createOscillator(), g = ac.createGain(); o.type = tipo;
  o.frequency.setValueAtTime(de, T(t)); o.frequency.exponentialRampToValueAtTime(para, T(t + dur * .7));
  env(g, t, .01, vol, dur); o.connect(g).connect(mestre); o.start(T(t)); o.stop(T(t + dur + .05));
}
function batimento(t, vol = .55) { taiko(t, vol, 48); taiko(t + .17, vol * .7, 44); }
function guincho(t, dur = .7, vol = .08) {
  const o = ac.createOscillator(), o2 = ac.createOscillator(), g = ac.createGain(), bp = ac.createBiquadFilter();
  o.type = 'sawtooth'; o2.type = 'sawtooth'; o.frequency.value = 2300; o2.frequency.value = 2390;
  o.frequency.linearRampToValueAtTime(1800, T(t + dur)); o2.frequency.linearRampToValueAtTime(1900, T(t + dur));
  bp.type = 'bandpass'; bp.frequency.value = 2500; bp.Q.value = 4;
  env(g, t, .05, vol, dur); o.connect(bp); o2.connect(bp); bp.connect(g).connect(mestre);
  o.start(T(t)); o2.start(T(t)); o.stop(T(t + dur + .05)); o2.stop(T(t + dur + .05));
}
function grito(t, vol = .35) {
  ruido(t, .9, 3500, 700, vol, 3);
  const o = ac.createOscillator(), g = ac.createGain(), ws = ac.createWaveShaper();
  const k = new Float32Array(512); for (let i = 0; i < 512; i++) { const x = i / 256 - 1; k[i] = Math.tanh(x * 6); } ws.curve = k;
  o.type = 'sawtooth'; o.frequency.setValueAtTime(950, T(t)); o.frequency.exponentialRampToValueAtTime(180, T(t + .8));
  env(g, t, .01, vol * .4, .85); o.connect(ws).connect(g).connect(mestre); o.start(T(t)); o.stop(T(t + .9));
}


// =====================================================
// ROTEIROS (aberturas feitas no editor.html)
// Um roteiro = quadros-chave por objeto + sons/efeitos no tempo.
// { nome, duracao, fundo, alvos: { espada: [{t,x,y,r,s,o,ease}] ... },
//   eventos: [{ t, tipo, alvo, forca }] }
// =====================================================
const ROTEIRO_ALVOS = {
  camera: { sel: '#tudo', rotulo: 'Câmera (tudo)' },
  espada: { sel: '#espada', rotulo: 'Espada' },
  escudo: { sel: '#escudo', rotulo: 'Escudo' },
  nome: { sel: '#tGrafho', rotulo: 'Nome GRAFHO' },
  sub: { sel: '#tSub', rotulo: 'Subtítulo' },
  risco: { sel: '#risco', rotulo: 'Risco do nome' }
};
const FUNDOS = {
  preto: '#05070a',
  azul: 'radial-gradient(ellipse at 50% 45%, #0b2633 0%, #05070a 60%)',
  nevoa: 'linear-gradient(#01040c, #061640 55%, #0c2c6e)',
  verde: 'radial-gradient(ellipse at 50% 50%, #062a1c 0%, #020a07 65%)',
  roxo: 'radial-gradient(ellipse at 50% 45%, #3a1d78 0%, #160a33 70%)',
  claro: 'radial-gradient(ellipse at 50% 45%, #ffffff 0%, #e2ebf0 50%, #93aab8 100%)',
  sangue: 'radial-gradient(ellipse at 50% 50%, #3a0710 0%, #050102 70%)',
  fogo: 'radial-gradient(ellipse at 50% 80%, #6a2205 0%, #140602 70%)'
};
const EASES = {
  linear: p => p,
  suave: p => p < .5 ? 4 * p * p * p : 1 - Math.pow(-2 * p + 2, 3) / 2,
  freia: p => 1 - Math.pow(1 - p, 3),
  acelera: p => p * p * p,
  mola: p => { const c1 = 1.70158, c3 = c1 + 1; return 1 + c3 * Math.pow(p - 1, 3) + c1 * Math.pow(p - 1, 2); },
  quique: p => { const n = 7.5625, d = 2.75; if (p < 1 / d) return n * p * p; if (p < 2 / d) return n * (p -= 1.5 / d) * p + .75; if (p < 2.5 / d) return n * (p -= 2.25 / d) * p + .9375; return n * (p -= 2.625 / d) * p + .984375; },
  pulo: () => 0
};
const PADRAO_QUADRO = { x: 0, y: 0, r: 0, s: 1, o: 1 };

function valorEm(chaves, t) {
  if (!chaves || !chaves.length) return null;
  const k = [...chaves].sort((a, b) => a.t - b.t);
  if (t <= k[0].t) return { ...PADRAO_QUADRO, ...k[0] };
  for (let i = 1; i < k.length; i++) {
    if (t <= k[i].t) {
      const a = k[i - 1], b = k[i], p = (EASES[b.ease] || EASES.suave)((t - a.t) / Math.max(1, b.t - a.t));
      const v = {};
      for (const c of ['x', 'y', 'r', 's', 'o']) v[c] = (a[c] ?? PADRAO_QUADRO[c]) + ((b[c] ?? PADRAO_QUADRO[c]) - (a[c] ?? PADRAO_QUADRO[c])) * p;
      return v;
    }
  }
  return { ...PADRAO_QUADRO, ...k[k.length - 1] };
}
function transformDoAlvo(nome, v) {
  if (nome === 'camera') return `translate(${v.x}px, ${v.y}px) rotate(${v.r}deg) scale(${v.s})`;
  return `translate(${v.x}px, ${v.y}px) rotate(${v.r}deg) scale(${v.s})`;
}
function aplicarRoteiro(R, t) {
  for (const nome in ROTEIRO_ALVOS) {
    const el = $(ROTEIRO_ALVOS[nome].sel); if (!el) continue;
    if (nome !== 'camera') { el.style.transformBox = 'fill-box'; el.style.transformOrigin = 'center'; }
    const v = valorEm(R.alvos[nome], t);
    if (!v) { el.style.transform = ''; el.style.opacity = ''; continue; }
    el.style.transform = transformDoAlvo(nome, v);
    el.style.opacity = Math.max(0, Math.min(1, v.o));
  }
}
// centro de um objeto na tela (para faíscas/ondas no lugar certo)
function centroDoAlvo(nome) {
  const el = $(ROTEIRO_ALVOS[nome || 'camera']?.sel || '#tudo');
  const r = (nome === 'camera' || !el ? $('#icone') : el).getBoundingClientRect(), c = cv.getBoundingClientRect();
  return [r.left + r.width / 2 - c.left, r.top + r.height / 2 - c.top];
}
function faiscasNaTela(sx, sy, n = 40, vel = 8, cor = '170,240,255') {
  for (let i = 0; i < n; i++) {
    const a = Math.random() * Math.PI * 2, v = vel * (.25 + Math.random());
    P.push({ x: sx, y: sy, vx: Math.cos(a) * v, vy: Math.sin(a) * v, vida: 1, dec: .012 + Math.random() * .022, tam: 1 + Math.random() * 2.4, cor });
  }
}
function desenharEspada(delay) {
  desenhar($('#lamina'), delay, 600);
  PUNHO.forEach(([a, b], i) => desenhar($('#l' + a + b), delay + 300 + i * 60, 300));
  ['P', 'E', 'F', 'G', 'H', 'I'].forEach((n, i) => pop($('#n' + n), delay + i * 70, 380));
}
// t em ms; som = segundos a partir de agora
const EFEITOS = {
  // ---- sons
  whoosh: { rotulo: '🌬 Whoosh (lâmina no ar)', som: (s, f) => whoosh(s, .32, .6 * f) },
  clang: { rotulo: '⚔ Clang (metal)', som: (s, f) => clang(s, 640, .4 * f) },
  pancada: { rotulo: '🛡 Espada no escudo', som: (s, f) => escudo(s, f) },
  taiko: { rotulo: '🥁 Tambor', som: (s, f) => taiko(s, f) },
  boom: { rotulo: '💥 Boom grave', som: (s, f) => boom(s, 45, 2.2, .8 * f) },
  braam: { rotulo: '📯 BRAAAM de trailer', som: (s, f) => braam(s, 3, .22 * f) },
  tensao: { rotulo: '📈 Subida tensa (1,2 s)', som: (s, f) => tensao(s, 1.2, .25 * f) },
  tiro: { rotulo: '🔫 Tiro', som: (s, f) => tiro(s, .3 * f) },
  boing: { rotulo: '🦘 Boing', som: (s, f) => boing(s, 220, 880, .25, .18 * f) },
  coracao: { rotulo: '❤ Batida de coração', som: (s, f) => batimento(s, .5 * f) },
  grito: { rotulo: '😱 Grito (susto)', som: (s, f) => grito(s, .3 * f) },
  brilho: { rotulo: '✨ Brilho (sino agudo)', som: (s, f) => { nota(s, 1760, 2.5, .05 * f, 'sine'); nota(s + .12, 2217, 2.5, .04 * f, 'sine'); } },
  acorde: { rotulo: '🎵 Acorde épico', som: (s, f) => acorde(s, [110, 164.8, 220, 277.2], 4, .05 * f, 'sawtooth', .5) },
  // ---- efeitos visuais (aparecem ao tocar)
  flash: { rotulo: '⚡ Clarão', fx: (t, f) => flash(t, .7 * f, 600) },
  tremer: { rotulo: '📳 Tremer a tela', fx: (t, f) => tremer(t, 18 * f, 520) },
  faiscas: { rotulo: '🎆 Faíscas no objeto', fx: (t, f, ev) => depois(t, () => { const [x, y] = centroDoAlvo(ev.alvo); faiscasNaTela(x, y, 50 * f, 10 * f); }) },
  onda: { rotulo: '◎ Onda de choque', fx: (t, f) => onda(640, 125, t, 30 * f) },
  desenharEscudo: { rotulo: '✏ Desenhar o escudo', fx: t => mostrarEscudo(t) },
  desenharEspada: { rotulo: '✏ Desenhar a espada', fx: t => desenharEspada(t) },
  nomeImpacto: { rotulo: '🔠 Nome cai com impacto (+som)', fx: t => nomeImpacto(t) },
  nomeSuave: { rotulo: '🔠 Nome surge suave', fx: t => nomeSuave(t) },
  nomeLaser: { rotulo: '🔠 Nome revelado por laser', fx: t => { revelarTexto(t, 900); subtitulo(t + 600); } },
  estrelas: { rotulo: '🌌 Viagem nas estrelas', fx: t => depois(t, iniciarEstrelas) }
};
// toca um roteiro do começo (ou de "desde" ms). Devolve a duração.
function tocarRoteiro(R, desde = 0) {
  fundo.style.background = FUNDOS[R.fundo] || FUNDOS.preto;
  anim(fundo, [{ opacity: 0 }, { opacity: 1 }], { duration: desde ? 1 : 500 });
  for (const ev of R.eventos || []) {
    const t = ev.t - desde, f = ev.forca ?? 1, e = EFEITOS[ev.tipo];
    if (!e || t < -30) continue;
    if (e.som && ac) e.som(Math.max(0, t) / 1000, f);
    if (e.fx) e.fx(Math.max(0, t), f, ev);
  }
  const inicio = performance.now() - desde;
  const passo = () => {
    const t = performance.now() - inicio;
    aplicarRoteiro(R, Math.min(t, R.duracao));
    if (t < R.duracao + 50 && roteiroAtivo === passo) requestAnimationFrame(passo);
  };
  roteiroAtivo = passo; passo();
  return R.duracao;
}
let roteiroAtivo = null;
