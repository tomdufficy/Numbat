// nbHandrail for the README, following the window's steps. The window opens on Path (Style, Options and Details
// closed, Bake disabled); Draw hides it while the user clicks the three corners of an L and presses Enter. Back in
// the window, Style opens with large tiles and the path shows a dotted ghost railing. Clicking Glass slides the
// tiles into a compact strip, opens Options and Details, and the ghost becomes the glass handrail in the live
// preview's colours. Tube is clicked, holding Height's down arrow lowers it from 1100 to 900 mm, and Enter bakes
// it: the window closes and the handrail settles into plain model geometry.
//
// The window copies HandrailWindow.cs and HandrailStylePicker.cs (same texts, order, sizes and the 0.22 s ease-out
// slide between the two tile layouts), with the kit recreated in ../kit.js and the picker's drawings served from
// the plugin source. The handrails and the ghost come from _handrailModels.js, the same models as the drawings.
import * as THREE from 'three';
import { palette, smooth, clamp01 } from '../stage.js';
import * as kit from '../kit.js';
import { buildHandrailPath, buildGhost, contactShadow, handrailLook, inkHandrail, HANDRAIL_STYLES } from './_handrailModels.js';

const { C, F, K } = kit;
const SIZE = { width: 1040, height: 720 };      // as the other previews
const TITLE = 'nbHandrail – Handrail', TITLE_BAR = 31;
const WIN_W = 400;                               // ContentWidth 372 + the content's 12 px padding each side + 4
const NAMES = { bars: 'Bars', glass: 'Glass', tube: 'Tube', cable: 'Cable', panel: 'Panel', zigzag: 'Zig-zag' };
const EMPTY_PATH = 'Select the lines or polylines to follow, or draw the path by clicking its corners.';

// The path, in mm on the floor ([x, z]): 3600 along the back, then 1800 towards the viewer.
const PATH = [[0, 0], [3600, 0], [3600, 1800]];
const CAMERA = { target: { x: 1.75, y: 0.45, z: 0.9 }, azimuth: -38, elevation: 25, distance: 10 };

// HandrailSettings.Defaults per style, as the window's rows show them (OptionRows and DetailRows, only the rows
// that apply to the style). A row is [label, value] for a length in mm, [label, options, selected, width] for a
// segmented choice, or [label, on] for a switch.
const STYLES = {
  bars: {
    spacing: 1200, status: '6 posts · 5 bays · 5400 mm',
    options: [['Post spacing', 1200], ['Bar gap', 100]],
    details: [],
  },
  glass: {
    spacing: 1200, status: '5 panes · 5400 mm',
    options: [['Pane width', 1200], ['Glass', 18]],
    details: [['Top rail', ['None', 'Box', 'Round'], 1, 153], ['Rail width', 30], ['Rail height', 30],
      ['Pane gap', 10], ['Channel width', 60], ['Channel height', 100]],
  },
  tube: {
    spacing: 1500, status: '6 posts · 5 bays · 5400 mm',
    options: [['Post spacing', 1500], ['Mid-rails', ['0', '1', '2', '3', '4'], 2, 146]],
    details: [['Posts', ['Square', 'Round'], 1, 120], ['Post size', 42], ['Top rail', ['None', 'Box', 'Round'], 2, 153],
      ['Rail diameter', 42], ['Floor gap', 100], ['Mid-rail size', 26], ['Wall at ends', false]],
  },
};

// ---- the story ------------------------------------------------------------------------------

const T = {
  fadeIn: 0.3,
  draw: 1.0,                         // Draw: the window hides
  hidden: 1.2,
  clicks: [1.75, 2.55, 3.3],         // the path's corners
  enter: 3.7,                        // finishes the path; the window comes back
  back: 3.8, backIn: 4.0,
  glass: 5.0,                        // first tile click: the tiles slide, Options and Details open
  slide: 0.22,
  tube: 6.2,
  hold: 7.2, release: 8.2,           // Height's down arrow, held: 1100 → 900 in 10 mm steps
  bake: 8.75,                        // Enter
  settled: 9.25,
  fadeOut: 10.6, end: 11.0,
};

function stateAt(t) {
  const steps = Math.round(20 * clamp01((t - T.hold - 0.15) / (T.release - T.hold - 0.15)));
  const k = clamp01((t - T.glass) / T.slide);
  return {
    style: t >= T.tube ? 'tube' : t >= T.glass ? 'glass' : 'bars',
    height: 1100 - 10 * steps,
    picked: T.clicks.filter(c => t >= c).length,
    path: t >= T.enter,
    chosen: t >= T.glass,
    pickT: 1 - Math.pow(1 - k, 3),                 // HandrailStylePicker.Step: ease-out cubic
    open: t >= T.glass + T.slide,                  // LayoutChanged opens Options and Details
    baked: t >= T.bake,
  };
}

// ---- the nbHandrail window (HandrailWindow, light theme) -------------------------------------

const PICK_W = 372 - 2 * 4, GAP = 8, PAD = 6, NAME_H = 18, ASPECT = 336 / 204;
const tileW = compact => (PICK_W - GAP * ((compact ? 3 : 2) - 1)) / (compact ? 3 : 2);
const tileH = compact => PAD + (tileW(compact) - 2 * PAD) / ASPECT + 4 + NAME_H + PAD - 4;
function tileRect(i, compact) {
  const cols = compact ? 3 : 2, w = tileW(compact), h = tileH(compact);
  return { x: (i % cols) * (w + GAP), y: Math.floor(i / cols) * (h + GAP), w, h };
}
const pickerH = compact => { const rows = compact ? 2 : 3; return rows * tileH(compact) + (rows - 1) * GAP + 4; };
const mixR = (a, b, k) => ({ x: a.x + (b.x - a.x) * k, y: a.y + (b.y - a.y) * k, w: a.w + (b.w - a.w) * k, h: a.h + (b.h - a.h) * k });

/**
 * Lays out the window's client area for state `s` ({ path, styleOpen, pickT, open, style, hover, height, holding });
 * returns its html, where the controls are, and the height the content needs.
 */
function handrailWindow(s, clientH = null) {
  const w = WIN_W, x0 = K.pad + 4; // KitSection insets its content by 4 px
  let h = kit.header(w, 'nbHandrail', ['more', 'help', 'eye']);
  const at = {};
  let y = K.headerH + K.pad;

  // PATH: the first step.
  h += kit.section(K.pad, y, 'Path', true);
  y += K.controlH + 8;
  const [text, bottom] = kit.wrapped(x0, y, 372 - 16, s.path ? '1 run · 5400 mm · 1 corner' : EMPTY_PATH, F.body, C.text2);
  h += text;
  y = bottom + 8;
  const selW = kit.buttonWidth('Select curves', 'pick'), drawW = kit.buttonWidth('Draw');
  h += kit.button(x0, y, selW, 'Select curves', 'secondary', 'pick');
  h += kit.button(x0 + selW + 8, y, drawW, 'Draw', 'secondary', null, { hover: s.hover === 'draw', pressed: s.pressed === 'draw' });
  at.draw = { x: x0 + selW + 8 + drawW / 2, y: y + K.controlH / 2 };
  y += K.controlH + 8 + K.pad;

  // STYLE: large tiles while choosing, sliding into the compact strip on the first click.
  h += kit.section(K.pad, y, 'Style', s.styleOpen);
  y += K.controlH;
  if (s.styleOpen) {
    y += 8;
    HANDRAIL_STYLES.forEach((id, i) => {
      const r0 = mixR(tileRect(i, false), tileRect(i, true), s.pickT);
      const r = { ...r0, x: x0 + r0.x, y: y + r0.y };
      const on = id === s.style, hover = !on && s.hover === id;
      h += kit.rect(r.x, r.y, r.w, r.h, { fill: on ? C.accentWeak : hover ? C.surface : C.surface2,
        stroke: on ? C.accent : hover ? C.outline : C.border, sw: on ? 2 : 1, r: K.radiusCard });
      const imageH = (r.w - 2 * PAD) / ASPECT;
      h += `<img src="/handrail/hr-${id}-light.png" style="position:absolute;left:${r.x + PAD}px;top:${r.y + PAD}px;width:${r.w - 2 * PAD}px;height:${imageH}px">`;
      const font = on ? F.label : F.body, nw = kit.measure(font, NAMES[id]);
      h += kit.textMiddle(r.x + (r.w - nw) / 2, r.y + PAD + imageH + 2, NAME_H, NAMES[id], font, on ? C.accent : C.text);
      at[id] = { x: r.x + r.w / 2, y: r.y + PAD + imageH / 2 };
    });
    y += pickerH(false) + (pickerH(true) - pickerH(false)) * s.pickT;
  }
  y += K.pad;

  // OPTIONS (Reset stays on the heading when closed) and DETAILS: open once a style is chosen.
  const row = (label, value, sel, segW) => {
    const cx = x0 + K.labelColumn + 8;
    if (Array.isArray(value)) {
      h += kit.textMiddle(x0, y, K.controlH, label, F.body, C.text);
      h += kit.segmented(cx, y, segW, value, sel);
      y += K.controlH + 8;
    } else if (typeof value === 'boolean') {
      h += kit.textMiddle(x0, y, 20, label, F.body, C.text);
      h += kit.toggle(cx, y + 2, value);
      y += 20 + 8;
    } else {
      h += kit.textMiddle(x0, y, 19, label, F.body, C.text);
      h += kit.stepper(cx, y, 84, String(value), { h: 19, pressed: label === 'Height' && s.holding ? 'down' : null });
      h += kit.textMiddle(cx + 84 + 8, y, 19, 'mm', F.caption, C.text3);
      if (label === 'Height') at.heightDown = { x: cx + 84 - 8, y: y + 19 * 0.75 };
      y += 19 + 8;
    }
  };
  const st = STYLES[s.style];
  h += kit.section(K.pad, y, 'Options', s.open);
  const resetW = kit.buttonWidth('Reset', 'reset');
  h += kit.button(K.pad + 372 - 4 - resetW, y, resetW, 'Reset', 'ghost', 'reset');
  y += K.controlH;
  if (s.open) {
    y += 8;
    for (const r of [['Height', s.height], ...st.options]) row(...r);
    y -= 8;
  }
  y += K.pad;
  h += kit.section(K.pad, y, 'Details', s.open);
  y += K.controlH;
  if (s.open) {
    y += 8;
    for (const r of st.details) row(...r);
    y -= 8;
  }
  y += 8;

  // Footer: Presets on the left, Cancel and Bake on the right (Bake disabled until there is a path); the status
  // line and the copyright under them.
  const footerH = 1 + 10 + K.controlH + 4 + 2 + F.caption[2] + 2 + F.caption[2] + 10;
  const top = Math.max(y, (clientH ?? 0) - footerH);
  h += kit.hline(0, w, top, C.border);
  const by = top + 1 + 10;
  h += kit.button(16, by, kit.buttonWidth('Presets', 'chevronDown'), 'Presets', 'ghost', 'chevronDown');
  const bakeW = kit.buttonWidth('Bake'), cancelW = kit.buttonWidth('Cancel');
  const bake = kit.button(w - 16 - bakeW, by, bakeW, 'Bake', 'primary');
  h += s.path ? bake : `<div style="position:absolute;inset:0;opacity:0.45">${bake}</div>`; // KitPaint: disabled = 45 %
  h += kit.button(w - 16 - bakeW - 8 - cancelW, by, cancelW, 'Cancel', 'secondary');
  const sy = by + K.controlH + 4 + 2;
  h += kit.text(16, sy, s.path ? st.status : 'No path yet', F.caption, C.text3);
  h += kit.text(16, sy + F.caption[2] + 2, '© 2026 Tom Dufficy', F.caption, C.text3);
  return { html: h, at, bottom: top + footerH };
}

/** The window's state at t (what handrailWindow draws). */
function windowState(t, s) {
  const hover = t >= T.draw - 0.3 && t < T.hidden ? 'draw'
    : t >= T.glass - 0.4 && t < T.glass + 0.4 ? 'glass'
    : t >= T.tube - 0.4 && t < T.tube + 0.3 ? 'tube' : null;
  return { ...s, styleOpen: s.path, hover, pressed: t >= T.draw && t < T.draw + 0.1 ? 'draw' : null,
    holding: t >= T.hold && t < T.release };
}

// ---- the handrail ---------------------------------------------------------------------------

const looks = {};
/** The live preview's look blended into the baked one by k (0 = preview, 1 = baked). */
function lookAt(k) {
  if (k <= 0) return looks.preview;
  if (k >= 1) return looks.baked;
  const a = looks.preview, b = looks.baked, l = handrailLook('light');
  const mix = (x, y) => new THREE.Color(x).lerp(new THREE.Color(y), k).getHex();
  l.solid.color.set(mix(a.solid.color, b.solid.color));
  l.glass.color.set(mix(a.glass.color, b.glass.color));
  l.glass.opacity = a.glass.opacity + (b.glass.opacity - a.glass.opacity) * k;
  l.ink = { ...b.ink, color: mix(a.ink.color, b.ink.color) };
  l.soft = { ...b.soft, color: mix(a.soft.color, b.soft.color) };
  return l;
}

/** Adds a group drawn in mm to the stage (in metres). */
function addMm(stage, g) {
  g.scale.setScalar(0.001);
  stage.dynamic.add(g);
  return g;
}

/** The handrail along the path, with its edge lines and a faint shadow on the floor under each segment. */
function handrail(stage, style, height, look) {
  for (let i = 0; i + 1 < PATH.length; i++) {
    const [ax, az] = PATH[i], [bx, bz] = PATH[i + 1], len = Math.hypot(bx - ax, bz - az);
    const g = new THREE.Group();
    g.add(contactShadow(len, looks.baked, { depth: 240 }));
    g.rotation.y = -Math.atan2(bz - az, bx - ax);
    g.position.set(ax / 1000, 0, az / 1000);
    addMm(stage, g);
  }
  const g = addMm(stage, buildHandrailPath(style, PATH, { height, look, maxBay: STYLES[style].spacing }));
  inkHandrail(g, stage.camera, look, SIZE);
}

// ---- the scene ------------------------------------------------------------------------------

let win, pts, project, targets;
const lerp = (a, b, s) => ({ x: a.x + (b.x - a.x) * s, y: a.y + (b.y - a.y) * s });
const span = (t, a, b) => smooth((t - a) / (b - a));
const world = ([x, z]) => ({ x: x / 1000, z: z / 1000 });

export default {
  duration: T.end,
  fps: 25,
  size: SIZE,

  async setup(stage) {
    // The drawings, loaded before the first frame.
    await Promise.all(HANDRAIL_STYLES.map(id => { const i = new Image(); i.src = `/handrail/hr-${id}-light.png`; return i.decode(); }));
    looks.preview = handrailLook('preview');
    looks.baked = handrailLook('light');
    for (const l of [looks.preview, looks.baked]) { l.ink.width = 0.8; l.soft.width = 0.7; }

    // One scale for the whole story, so the window fits the frame at its tallest (Tube with Details open).
    const tallest = Math.max(...[0, 3.0, 4.5, 6.5, 7.0].map(t => windowLayout(t).bottom));
    const scale = Math.min(1, (SIZE.height - 40) / (tallest + TITLE_BAR + 2));
    win = { scale, x: SIZE.width - 20 - (WIN_W + 2) * scale, y: 20 };
    win.at = p => ({ x: win.x + (1 + p.x) * scale, y: win.y + (TITLE_BAR + p.y) * scale });
    stage.shift((SIZE.width - (win.x - 10)) / 2);
    stage.look(CAMERA.target, CAMERA.azimuth, CAMERA.elevation, CAMERA.distance);
    project = ([x, z]) => stage.project(x / 1000, 0, z / 1000);
    pts = PATH.map(project);

    // Where the pointer clicks: each control in the layout it has when it is clicked.
    const at = (t, key) => win.at(windowLayout(t).at[key]);
    targets = { draw: at(0, 'draw'), glass: at(T.glass - 0.01, 'glass'), tube: at(T.tube - 0.01, 'tube'),
      heightDown: at(T.hold, 'heightDown') };
  },

  update(stage, t) {
    stage.look(CAMERA.target, CAMERA.azimuth, CAMERA.elevation, CAMERA.distance);
    const s = stateAt(t);
    const pointer = pointerAt(t);

    // Drawing the path: the corners clicked so far, joined, and a line from the last one to the pointer.
    if (!s.path) {
      const P = PATH.map(world);
      for (let i = 0; i + 1 < s.picked; i++) stage.strip(P[i], P[i + 1], 0.025, { y: 0.005, color: palette.ink });
      if (s.picked > 0 && s.picked < PATH.length) {
        const k = span(t, T.clicks[s.picked - 1] + 0.1, T.clicks[s.picked] - 0.05);
        const a = P[s.picked - 1], b = P[s.picked];
        stage.strip(a, { x: a.x + (b.x - a.x) * k, z: a.z + (b.z - a.z) * k }, 0.025, { y: 0.005, color: palette.ink, opacity: 0.55 });
      }
    }
    // With a path: the ghost until a style is clicked, then the handrail (live preview, then baked).
    if (s.path && !s.chosen) addMm(stage, buildGhost(PATH, { height: 1100, maxBay: STYLES.bars.spacing, size: SIZE, width: 1.1 }));
    if (s.chosen) handrail(stage, s.style, s.height, lookAt(s.baked ? span(t, T.bake, T.settled) : 0));

    let ui = '';
    if (!s.path) for (let i = 0; i < s.picked; i++) ui += dot(pts[i]);

    // The window: hidden while drawing, gone after the bake.
    const winK = s.baked ? 1 - span(t, T.bake, T.bake + 0.25)
      : t < T.draw + 0.05 ? 1 : t < T.back ? 1 - span(t, T.draw + 0.05, T.hidden) : span(t, T.back, T.backIn);
    if (winK > 0) {
      const l = windowLayout(t);
      ui += `<div style="position:absolute;left:${win.x}px;top:${win.y}px;transform:scale(${win.scale * (0.98 + 0.02 * winK)});
        transform-origin:100% 0;opacity:${winK}">${kit.windowFrame(0, 0, WIN_W, l.bottom, TITLE, l.html)}</div>`;
    }

    // Cues: a ring at each click, keycaps for Enter, the pointer.
    ui += kit.ripple(targets.draw.x, targets.draw.y, t - T.draw);
    for (const [i, c] of T.clicks.entries()) ui += kit.ripple(pts[i].x, pts[i].y, t - c);
    ui += kit.ripple(targets.glass.x, targets.glass.y, t - T.glass);
    ui += kit.ripple(targets.tube.x, targets.tube.y, t - T.tube);
    if (t >= T.hold && t < T.release) ui += kit.ripple(targets.heightDown.x, targets.heightDown.y, (t - T.hold) % 0.5);
    for (const e of [T.enter, T.bake]) {
      const k = clamp01(1 - Math.abs(t - e) / 0.3);
      if (k > 0) ui += kit.keycap(pointer.x + 18, pointer.y + 20, 'Enter', Math.min(1, k * 2), Math.abs(t - e) < 0.08);
    }
    const clicking = [T.draw, ...T.clicks, T.glass, T.tube].some(c => t >= c && t < c + 0.1) || (t >= T.hold && t < T.release);
    ui += kit.cursor(pointer.x, pointer.y, clicking);

    const dim = Math.max(1 - t / T.fadeIn, clamp01((t - T.fadeOut) / (T.end - T.fadeOut)));
    if (dim > 0) ui += `<div style="position:absolute;inset:0;background:#f3f1ec;opacity:${dim}"></div>`;
    stage.ui.innerHTML = ui;
  },
};

/** The window's layout at t; its height is what the content needs (FitHeight), the footer at the bottom. */
function windowLayout(t) {
  return handrailWindow(windowState(t, stateAt(t)));
}

/** A picked point, as Rhino marks it: a small dark square. */
function dot(p) {
  return `<div style="position:absolute;left:${p.x - 3}px;top:${p.y - 3}px;width:6px;height:6px;background:#2d2b28"></div>`;
}

// The pointer: from the 3D view to Draw, then from corner to corner (the line follows it along the floor), back
// to the window for Glass, Tube and Height's down arrow; it rests beside the window while Enter bakes, and leaves.
function pointerAt(t) {
  const tg = targets, c = T.clicks;
  const start = { x: pts[1].x, y: pts[1].y + 60 };
  const rest = { x: win.x - 90, y: tg.heightDown.y + 20 };
  const parked = { x: pts[0].x + 40, y: SIZE.height - 90 };
  const along = (i, k) => project(PATH[i].map((v, j) => v + (PATH[i + 1][j] - v) * k));
  if (t < T.draw) return lerp(start, tg.draw, span(t, 0.3, T.draw - 0.08));
  if (t < c[0]) return lerp(tg.draw, pts[0], span(t, T.draw + 0.2, c[0] - 0.08));
  if (t < c[1]) return along(0, span(t, c[0] + 0.1, c[1] - 0.05));
  if (t < c[2]) return along(1, span(t, c[1] + 0.1, c[2] - 0.05));
  if (t < T.glass) return lerp(pts[2], tg.glass, span(t, T.backIn + 0.2, T.glass - 0.08));
  if (t < T.tube) return lerp(tg.glass, tg.tube, span(t, T.glass + 0.45, T.tube - 0.08));
  if (t < T.hold) return lerp(tg.tube, tg.heightDown, span(t, T.tube + 0.3, T.hold - 0.08));
  if (t < T.release) return tg.heightDown;
  if (t < T.settled) return lerp(tg.heightDown, rest, span(t, T.release + 0.1, T.bake - 0.1));
  return lerp(rest, parked, span(t, T.settled + 0.3, T.fadeOut));
}
