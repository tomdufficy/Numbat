// nbGFA on the same four buildings and camera as the nbAF preview. The window starts with the default uses,
// Office limited to max 40 % and Residential to min 30 %. The user window-selects a building (the Selected tile
// shows its GFA) and clicks a use to assign it: the volumes take the use's colour and the tiles, bars and limits
// follow. B1 as Office breaks Office's limit; moving B1's set-back storeys to Residential brings it back, and the
// footer reads "All limits met".
//
// The window copies GfaView.cs (same layout coordinates and texts) with the kit recreated in ../kit.js; uses and
// colours are UseCategory.Defaults(). GFA is each volume's bottom area, as nbGFA counts it; B2's pitched roof is
// its own volume and counts like an attic storey.
import { palette, smooth, clamp01 } from '../stage.js';
import * as kit from '../kit.js';
import { LAYOUTS, SELECTED, TITLE_BAR, WIN_W } from './_nbAF.js';

const { C, F, K } = kit;
const SIZE = { width: 1040, height: 720 };      // as the nbAF preview
const TITLE = 'nbGFA – Gross Floor Area';

// UseCategory.Defaults(), with the two limits this story uses.
const USES = [
  { name: 'Residential', colour: [226, 145, 178], minShare: 0.3 },
  { name: 'Office', colour: [129, 168, 214], maxShare: 0.4 },
  { name: 'Retail', colour: [232, 168, 112] },
  { name: 'Hotel', colour: [132, 190, 158] },
  { name: 'Amenity', colour: [166, 150, 214] },
  { name: 'Parking', colour: [140, 160, 180] },
  { name: 'Unassigned', colour: [150, 150, 158] },
];

// ---- the volumes: the nbAF grid layout, its roof as a volume of its own ----------------------

const layout = LAYOUTS.grid;
const volumes = layout.buildings.flatMap((b, bi) => b.volumes(layout.k.start).flatMap((v, vi) => {
  const id = `${b.name}.${vi}`;
  const area = (v.r.x1 - v.r.x0) * (v.r.z1 - v.r.z0);
  const out = [{ id, building: bi, r: v.r, y0: v.y0, y1: v.y1, area }];
  if (v.roof) out.push({ id: `${id}.roof`, building: bi, r: v.r, y0: v.y1, y1: v.y1 + v.roof.height, area, roof: v.roof });
  return out;
}));
const B1_SETBACK = volumes.filter(v => v.building === 0 && v.y0 >= 12);

// ---- the story ------------------------------------------------------------------------------

/** Each step: window-select these volumes, then click this use. */
const STEPS = [
  { pick: v => v.building === 0, use: 'Office' },
  { pick: v => v.building === 1 || v.building === 3, use: 'Residential' },
  { pick: v => v.building === 2, use: 'Hotel' },
  { pick: v => B1_SETBACK.includes(v), use: 'Residential' },
];
const MOVE = 0.45, DRAG = 0.6, PAUSE = 0.05, TO_ROW = 0.5, PRESS = 0.1, AFTER = 0.2;
const T = { fadeIn: 0.3, start: 0.35 };
let t0 = T.start;
STEPS.forEach((s, i) => {
  s.move = t0; s.drag = t0 + (i === 0 ? 0 : MOVE); s.dragEnd = s.drag + DRAG;
  s.toRow = s.dragEnd + PAUSE; s.atRow = s.toRow + TO_ROW; s.click = s.atRow + 0.07; s.done = s.click + PRESS;
  t0 = s.done + AFTER;
});
Object.assign(T, { park: t0, parked: t0 + 0.5, home: t0 + 1.6, homeEnd: t0 + 2.2, fadeOut: t0 + 2.2, end: t0 + 2.5 });

/** Each volume's use at time t (by id), and the selection. */
function stateAt(t) {
  const use = new Map();
  let selection = [];
  for (const s of STEPS) {
    if (t >= s.dragEnd) selection = volumes.filter(s.pick);
    if (t >= s.done) for (const v of volumes.filter(s.pick)) use.set(v.id, s.use);
  }
  if (t >= T.park) selection = []; // Esc: nothing selected while the result holds
  return { use, selection };
}

/** The tally nbGFA shows: total, per use (area, share, count) and each use's broken limit. */
function tally(use) {
  const total = volumes.filter(v => use.has(v.id)).reduce((s, v) => s + v.area, 0);
  return {
    total,
    uses: USES.map(u => {
      const vs = volumes.filter(v => use.get(v.id) === u.name);
      const area = vs.reduce((s, v) => s + v.area, 0), share = total > 0 ? area / total : 0;
      let violation = null;
      if (total > 0 && u.maxShare != null && share > u.maxShare + 1e-6) violation = `over max ${pct(u.maxShare)}`;
      else if (total > 0 && u.minShare != null && share < u.minShare - 1e-6) violation = `under min ${pct(u.minShare)}`;
      return { ...u, area, share, count: vs.length, violation };
    }),
  };
}
const pct = f => `${Math.round(f * 1000) / 10}%`;                  // Tally.Pct: "0.#"
const num = a => Math.round(a).toLocaleString('en-GB');            // Tally.Num: "#,0"
const limitText = u => u.minShare != null && u.maxShare != null ? `${pct(u.minShare)}–${pct(u.maxShare)}`
  : u.maxShare != null ? `max ${pct(u.maxShare)}` : u.minShare != null ? `min ${pct(u.minShare)}` : null;

// ---- the nbGFA window (GfaView.Body, bars view) ---------------------------------------------

function gfaWindow(s, clientH = null) {
  const w = WIN_W;
  let h = kit.header(w, 'nbGFA', ['more', 'help', 'eye', 'pie']);
  let y = K.headerH + K.pad;

  const tilesH = Math.max(kit.tileHeight(true, false), kit.tileHeight(false, true));
  const inner = w - 2 * K.pad - K.gap, w1 = Math.floor(inner * 0.58);
  h += kit.tile(K.pad, y, w1, tilesH, 'Total GFA · by object', `${num(s.tally.total)} m²`, null, { big: true });
  const selArea = s.selection.reduce((a, v) => a + v.area, 0);
  h += s.selection.length
    ? kit.tile(K.pad + w1 + K.gap, y, inner - w1, tilesH, 'Selected', `${num(selArea)} m²`, `${s.selection.length} volume(s)`)
    : kit.tile(K.pad + w1 + K.gap, y, inner - w1, tilesH, 'Selected', '–', 'Nothing selected');
  y += tilesH + K.pad;

  h += kit.section(K.pad, y, 'Uses', true, String(USES.length));
  const addW = kit.buttonWidth('Add use', 'plus');
  h += kit.button(w - K.pad - addW, y, addW, 'Add use', 'secondary', 'plus');
  y += K.controlH + K.gap;

  const rows = {};
  for (const u of s.tally.uses) {
    const rowH = 58, left = K.pad + 12, right = w - K.pad - 12, x = K.pad, rw = w - 2 * K.pad;
    rows[u.name] = { x: x + rw * 0.4, y: y + rowH / 2 };
    const hover = s.hover === u.name, pressed = hover && s.pressed;
    h += kit.rect(x, y, rw, rowH, { fill: pressed ? C.border : hover ? C.surface2 : C.surface,
      stroke: u.violation ? C.err : C.border, sw: u.violation ? 1.5 : 1, r: K.radiusCard });
    h += kit.rect(left, y + 11, 10, 10, { fill: `rgb(${u.colour.join(',')})`, r: 2 });
    const area = `${num(u.area)} m²`;
    h += kit.textMiddle(left + 18, y + 6, 20, u.name, F.label, C.text);
    h += kit.textMiddle(right - kit.measure(F.label, area), y + 6, 20, area, F.label, C.text);
    const line2 = y + 27, detail = `${pct(u.share)} · ${u.count} vol.`;
    h += kit.text(left, line2, detail, F.caption, C.text3);
    if (u.violation) {
      const vw = kit.measure(F.caption, u.violation);
      h += kit.text(right - vw, line2, u.violation, F.caption, C.err);
      h += kit.icon('warning', right - vw - 16, line2 + 1, C.err, 13);
    } else if (limitText(u)) {
      h += kit.textRight(right, line2, limitText(u), F.caption, C.text3);
    }
    h += kit.bar(left, y + rowH - 12, right - left, u.share, `rgb(${u.colour.join(',')})`);
    y += rowH + 6;
  }

  // Footer (GfaView.DrawFooter).
  const footerH = K.pad + 2 * F.caption[2] + 4 + K.pad;
  const top = Math.max(y + K.pad, (clientH ?? 0) - footerH);
  h += kit.hline(0, w, top, C.border);
  const broken = s.tally.uses.filter(u => u.violation).length;
  h += broken ? kit.statusLine(K.pad, top + K.pad, C.warn, `${broken} use(s) outside their limits`)
    : kit.statusLine(K.pad, top + K.pad, C.ok, 'All limits met');
  h += kit.text(K.pad, top + K.pad + F.caption[2] + 4, '© 2026 Tom Dufficy', F.caption, C.text3);
  return { html: h, rows, bottom: top + footerH };
}

// ---- the scene ------------------------------------------------------------------------------

let win;
const lerp = (a, b, s) => ({ x: a.x + (b.x - a.x) * s, y: a.y + (b.y - a.y) * s });
const span = (t, a, b) => smooth((t - a) / (b - a));
const hex = c => (c[0] << 16) | (c[1] << 8) | c[2];
const mix = (a, b, k) => a.map((v, i) => Math.round(v + (b[i] - v) * k));

export default {
  duration: T.end,
  fps: 25,
  size: SIZE,

  setup(stage) {
    const full = gfaWindow({ tally: tally(new Map()), selection: [] });
    const clientH = full.bottom;
    const scale = Math.min(1, (SIZE.height - 40) / (clientH + TITLE_BAR + 2));
    win = { clientH, scale, x: SIZE.width - 20 - (WIN_W + 2) * scale, y: 20 };
    win.at = p => ({ x: win.x + (1 + p.x) * scale, y: win.y + (TITLE_BAR + p.y) * scale });
    stage.shift((SIZE.width - (win.x - 10)) / 2);
    const cam = layout.camera;
    stage.look(cam.target, cam.azimuth, cam.elevation, cam.distance);
    // Each step's window selection: a box just around the volumes it picks (as projected from this camera).
    for (const s of STEPS) {
      const pts = volumes.filter(s.pick).flatMap(v => corners(v).map(p => stage.project(...p)));
      s.from = { x: Math.min(...pts.map(p => p.x)) - 14, y: Math.min(...pts.map(p => p.y)) - 14 };
      s.to = { x: Math.max(...pts.map(p => p.x)) + 14, y: Math.max(...pts.map(p => p.y)) + 14 };
    }
  },

  update(stage, t) {
    const cam = layout.camera;
    stage.look(cam.target, cam.azimuth, cam.elevation, cam.distance);
    const { use, selection } = stateAt(t);
    const dragging = STEPS.find(s => t >= s.drag && t < s.dragEnd);

    // Volumes: white until they have a use, then tinted 85 % in its colour (GfaPreviewConduit); selected ones
    // show the selection highlight.
    const white = [251, 250, 247];
    const sel = new Set(dragging ? [] : selection.map(v => v.id));
    for (const v of volumes) {
      const u = USES.find(x => x.name === use.get(v.id));
      const color = hex(u ? mix(white, u.colour, 0.85) : white);
      const edge = sel.has(v.id) ? SELECTED : palette.edge;
      if (v.roof) stage.roof(v.r, v.y0, v.roof.height, v.roof.axis, { color, edge });
      else stage.block(v.r, v.y1 - v.y0, { y0: v.y0, storey: 99, color, edge });
    }

    // The window, with the use row under the pointer highlighted while it's clicked.
    const step = STEPS.find(s => t >= s.atRow - 0.1 && t < s.done + 0.1);
    const state = { tally: tally(use), selection: dragging ? [] : selection, hover: step?.use, pressed: step && t >= step.click };
    const layoutNow = gfaWindow(state, win.clientH);
    let ui = `<div style="position:absolute;left:${win.x}px;top:${win.y}px;transform:scale(${win.scale});transform-origin:0 0">
      ${kit.windowFrame(0, 0, WIN_W, win.clientH, TITLE, layoutNow.html)}</div>`;

    const rowAt = name => win.at(layoutNow.rows[name]);
    const pos = pointer(t, rowAt);
    if (dragging) {
      const a = dragging.from, b = pos;
      ui += `<div style="position:absolute;left:${Math.min(a.x, b.x)}px;top:${Math.min(a.y, b.y)}px;
        width:${Math.abs(b.x - a.x)}px;height:${Math.abs(b.y - a.y)}px;border:1px solid #3c3c3c;background:rgba(60,60,60,.06)"></div>`;
    }
    for (const s of STEPS) {
      ui += kit.ripple(s.from.x, s.from.y, t - s.drag);
      ui += kit.ripple(rowAt(s.use).x, rowAt(s.use).y, t - s.click);
    }
    const clicking = STEPS.some(s => (t >= s.drag && t < s.drag + 0.1) || (t >= s.click && t < s.click + 0.1));
    ui += kit.cursor(pos.x, pos.y, clicking);

    const dim = Math.max(1 - t / T.fadeIn, clamp01((t - T.fadeOut) / (T.end - T.fadeOut)));
    if (dim > 0) ui += `<div style="position:absolute;inset:0;background:#f3f1ec;opacity:${dim}"></div>`;
    stage.ui.innerHTML = ui;
  },
};

function corners(v) {
  return [v.y0, v.y1].flatMap(y => [[v.r.x0, y, v.r.z0], [v.r.x1, y, v.r.z0], [v.r.x0, y, v.r.z1], [v.r.x1, y, v.r.z1]]);
}

// The pointer: for each step, to the corner where its selection starts, drag it open, then to the use's row.
function pointer(t, rowAt) {
  const first = STEPS[0], last = STEPS.at(-1);
  const parked = { x: (win.x - 20) * 0.75, y: SIZE.height - 70 };
  if (t < first.drag) return first.from;
  for (let i = 0; i < STEPS.length; i++) {
    const s = STEPS[i], prev = i ? rowAt(STEPS[i - 1].use) : first.from;
    if (t < s.drag) return lerp(prev, s.from, span(t, s.move, s.drag));
    if (t < s.dragEnd) return lerp(s.from, s.to, span(t, s.drag, s.dragEnd));
    if (t < s.done + AFTER || i === STEPS.length - 1 && t < T.park) {
      if (t < s.toRow) return s.to;
      return lerp(s.to, rowAt(s.use), span(t, s.toRow, s.atRow));
    }
  }
  if (t < T.home) return lerp(rowAt(last.use), parked, span(t, T.park, T.parked));
  return lerp(parked, first.from, span(t, T.home, T.homeEnd));
}
