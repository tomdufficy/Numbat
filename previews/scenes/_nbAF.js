// nbAF preview, shared by the nbAF scenes (options pick the layout and story). The user window-selects the
// massing and clicks Add in the nbAF window. With Colour by building on (as here), each building is tinted in its
// own colour with its name on top, and its Abstandsflächen appear in front of its walls. Then:
// - story 'grow': one building gains storeys until its areas clash with its neighbours, then steps back down;
// - story 'fix': the buildings clash as soon as they are added, and the user deletes a set-back storey at a
//   time until every check passes.
// The window's tiles, building rows, clash list and footer follow live.
//
// The areas come from _afGeometry.js (nbAF's rules, simplified). The window copies AfView.cs (same layout
// coordinates and texts) with the kit recreated in ../kit.js. Building colours come from AfColours' palette,
// drawn as AfPreviewConduit does (75 % tint, name dot on top). Clash zones also show faintly through buildings
// standing in front of them, so they can't hide.
import { palette, smooth, clamp01, FRAME } from '../stage.js';
import * as kit from '../kit.js';
import * as geo from './_afGeometry.js';

const { C, F, K } = kit;
export const AREA = 0x6ea0d7, AREA_CSS = '#6EA0D7';     // AfColours: Abstandsflächen (110, 160, 215)
export const CLASH = 0xe12323, CLASH_CSS = '#E12323';   // AfColours: Clashes (225, 35, 35)
// AfColours.BuildingPalette, in order; nbAF gives buildings within 40 m different ones.
export const BUILDING_COLOURS = [[78, 121, 167], [242, 142, 43], [89, 161, 79], [176, 122, 161], [237, 201, 72],
  [118, 183, 178], [156, 117, 95], [255, 157, 167], [186, 176, 172], [107, 110, 207]];
export const SELECTED = 0xd9b600;                       // selection highlight
const STOREY = 3;
export const TITLE = 'nbAF – Abstandsflächen', TITLE_BAR = 31, WIN_W = 330;
const NO_PLOTS = "No plots drawn, so plots aren't checked: only overlapping Abstandsflächen and areas reaching into buildings are flagged.";

// ---- layouts --------------------------------------------------------------------------------
// Each building is a list of volumes (one per storey, as nbAF expects) built from `k`, the changing storey
// count of the building that changes. Plan in metres: x east, z south.

/** `n` storeys on `r` from height `from`; a fractional n adds a part storey on top (for growing). */
function stack(r, from, n) {
  const out = [];
  for (let i = 0; i < Math.ceil(n - 1e-3); i++) out.push({ r, y0: from + i * STOREY, y1: from + Math.min(i + 1, n) * STOREY });
  return out;
}

export const LAYOUTS = {
  // Three in a row; the middle one grows and meets the left neighbour at 7 storeys, the right one at 8.
  line: {
    story: 'grow',
    buildings: [
      { name: 'B1', volumes: () => stack({ x0: -30, x1: -18, z0: -6, z1: 6 }, 0, 4) },
      { name: 'B2', volumes: k => stack({ x0: -6, x1: 8, z0: -5, z1: 5 }, 0, k), changes: true },
      { name: 'B3', volumes: () => stack({ x0: 20, x1: 30, z0: -7, z1: 4 }, 0, 3) },
    ],
    k: { low: 3, high: 8 },
    camera: { target: { x: 0, y: 10, z: 0 }, azimuth: 28, elevation: 34, distance: 150 },
  },
  // A 2 × 2 grid: B1 has four storeys with a set-back top of `k` storeys, B2 a pitched roof, B3 is L-shaped.
  // With all four set-back storeys B1 clashes with B2 (into its gable's area) and B3; deleting one clears B3,
  // a second clears B2.
  grid: {
    story: 'fix',
    buildings: [
      { name: 'B1', changes: true, volumes: k => [
        ...stack({ x0: -24, x1: -10, z0: -22, z1: -10 }, 0, 4),
        ...stack({ x0: -22, x1: -12, z0: -20, z1: -12 }, 12, k)] },
      { name: 'B2', volumes: () => {
        const s = stack({ x0: 0, x1: 12, z0: -22, z1: -12 }, 0, 3);
        s[2] = { ...s[2], roof: { axis: 'x', height: 3 } };
        return s;
      } },
      { name: 'B3', volumes: () => [
        ...stack({ x0: -24, x1: -10, z0: 0, z1: 6 }, 0, 3),
        ...stack({ x0: -24, x1: -17, z0: 6, z1: 12 }, 0, 3)] },
      { name: 'B4', volumes: () => stack({ x0: 0, x1: 10, z0: 0, z1: 10 }, 0, 2) },
    ],
    k: { start: 4, deletes: 2 },
    camera: { target: { x: -7, y: 7, z: -5 }, azimuth: 28, elevation: 34, distance: 150 },
  },
};

// ---- timelines (seconds) --------------------------------------------------------------------

const GROW = {
  drag: 0.22, dragEnd: 0.95,         // window selection over the blocks (click at drag)
  toAdd: 1.0, atAdd: 1.6,            // pointer to Add
  add: 1.67, added: 1.8,             // click, then the blocks are tracked
  park: 1.95, parked: 2.5,           // pointer out of the way
  up: 2.6, step: 0.6,                // the building gains a storey every 0.6 s
  down: 7.0, downStep: 0.28,         // and comes back down
  home: 8.7, homeEnd: 9.3,           // pointer back to where the loop starts
  end: 9.6,
};
const FIX = {
  fadeIn: 0.3,
  drag: 0.35, dragEnd: 1.05,
  toAdd: 1.1, atAdd: 1.7,
  add: 1.77, added: 1.9,
  toRoof: 2.1, atRoof: 2.65,         // pointer to the top of the set-back storeys
  deletes: [2.8, 3.55],              // click a storey, it's selected, then deleted 0.15 s later
  park: 3.9, parked: 4.45,
  home: 6.0, homeEnd: 6.6,
  fadeOut: 6.6, end: 6.9,
};

function eased(x, max) {
  const n = Math.min(Math.floor(x), max);
  return n >= max ? max : n + smooth((x - n) / 0.25);
}
function growK(t, { low, high }) {
  const T = GROW, top = T.up + (high - low) * T.step;
  if (t < T.up) return low;
  if (t < top) return low + eased((t - T.up) / T.step, high - low);
  if (t < T.down) return high;
  return Math.max(low, high - eased((t - T.down) / T.downStep, high - low));
}
const fixK = (t, { start }) => start - FIX.deletes.filter(d => t >= d + 0.15).length;

const lerp = (a, b, s) => ({ x: a.x + (b.x - a.x) * s, y: a.y + (b.y - a.y) * s });
const span = (t, a, b) => smooth((t - a) / (b - a));
const rgb = c => `rgb(${c.join(',')})`;
const hex = c => (c[0] << 16) | (c[1] << 8) | c[2];
const mix = (a, b, k) => a.map((v, i) => Math.round(v + (b[i] - v) * k));
const volumeCount = vs => vs.length + vs.filter(v => v.roof).length; // a pitched roof is its own volume in nbAF

/** A Rhino text dot: the name in white on a rounded label in the building's colour, centred on a point. */
export function nameDot(p, name, colour, k) {
  return `<div style="position:absolute;left:${p.x}px;top:${p.y}px;transform:translate(-50%,-50%);opacity:${k};
    padding:1px 6px;border-radius:4px;background:${colour};color:#fff;font:600 11px/15px Arial, sans-serif;
    box-shadow:0 0 0 1px rgba(255,255,255,.7)">${name}</div>`;
}

// ---- the nbAF window (AfView.Body) ----------------------------------------------------------

/** Lays out the window's client area. Returns its html, the Add button's centre and the content's bottom. */
export function afWindow(s, opts, clientH = null) {
  const w = WIN_W;
  let h = kit.header(w, 'nbAF', ['more', 'help', 'eye']);
  let y = K.headerH + K.pad;

  const tilesH = Math.max(kit.tileHeight(true, true), kit.tileHeight(false, true));
  const inner = w - 2 * K.pad - K.gap, w1 = Math.floor(inner * 0.58);
  const n = s.clashes.length, clashRows = [];
  if (!s.tracked) h += kit.tile(K.pad, y, w1, tilesH, 'Clashes', '–', 'No buildings', { big: true });
  else h += kit.tile(K.pad, y, w1, tilesH, 'Clashes', n ? String(n) : 'None', n ? 'Numbered in the model' : 'All checks pass',
    { big: true, subColor: n ? C.err : C.ok });
  if (n) h += kit.icon('warning', K.pad + w1 - 22, y + 8, C.err, 14);
  h += kit.tile(K.pad + w1 + K.gap, y, inner - w1, tilesH, 'Buildings', String(s.tracked ? s.buildings.length : 0), 'General zone');
  y += tilesH + K.pad;

  if (opts.callout && s.tracked) {
    const [html, ch] = kit.callout(K.pad, y, w - 2 * K.pad, 'info', NO_PLOTS);
    h += html;
    y += ch + K.gap + 4;
  }

  h += kit.toggle(K.pad, y + 6, opts.colourByBuilding) + kit.textMiddle(K.pad + 36, y, K.controlH, 'Colour by building', F.body, C.text);
  h += kit.toggle(w / 2 + 4, y + 6, opts.depthLabels) + kit.textMiddle(w / 2 + 40, y, K.controlH, 'Depth labels', F.body, C.text);
  y += K.controlH + K.gap;

  h += kit.section(K.pad, y, 'Buildings', true, s.tracked ? String(s.buildings.length) : null);
  const addW = kit.buttonWidth('Add', 'plus'), removeW = kit.buttonWidth('Remove', 'minus');
  const addX = w - K.pad - addW;
  const addAt = { x: addX + addW / 2, y: y + K.controlH / 2 };
  h += kit.button(addX - K.gap - removeW, y, removeW, 'Remove', 'ghost', 'minus');
  h += kit.button(addX, y, addW, 'Add', 'secondary', 'plus', { hover: s.addHover, pressed: s.addPressed });
  y += K.controlH + K.gap;
  if (!s.tracked) {
    const [html, bottom] = kit.wrapped(K.pad, y, w - 2 * K.pad,
      'No buildings yet. Select storey volumes and click Add. Volumes that touch, or are in one Rhino group, form one building.',
      F.body, C.text3);
    h += html;
    y = bottom + K.gap;
  } else {
    for (const b of s.buildings) {
      const rowH = 58, left = K.pad + 12, right = w - K.pad - 10;
      h += kit.rect(K.pad, y, w - 2 * K.pad, rowH, { fill: C.surface, stroke: b.flags ? C.err : C.border, sw: b.flags ? 1.5 : 1, r: K.radiusCard });
      h += kit.rect(left, y + 14, 10, 10, { fill: opts.colourByBuilding ? b.colour : AREA_CSS, r: 2 });
      const plotW = kit.buttonWidth('Set plot', 'pick');
      h += kit.button(right - plotW, y + (rowH - K.controlH) / 2, plotW, 'Set plot', 'secondary', 'pick');
      h += kit.textMiddle(left + 18, y + 9, 20, b.name, F.label, C.text);
      const detail = `${b.vols} vol.`;
      h += kit.text(left, y + 31, detail, F.caption, C.text3);
      if (b.flags) {
        h += kit.text(left + kit.measure(F.caption, detail), y + 31, ' · ', F.caption, C.text3);
        h += kit.text(left + kit.measure(F.caption, detail + ' · '), y + 31, `${b.flags} clash${b.flags === 1 ? '' : 'es'}`, F.caption, C.err);
      }
      y += rowH + 6;
    }
  }

  y += K.pad;
  h += kit.section(K.pad, y, 'Road centre lines', false);
  h += kit.button(w - K.pad - addW, y, addW, 'Add', 'secondary', 'plus');
  y += K.controlH;
  if (n) {
    y += K.pad;
    h += kit.section(K.pad, y, 'Clashes', true, String(n));
    y += K.controlH;
    for (const c of s.clashes) {
      const ch = 28;
      clashRows.push({ n: c.n, x: K.pad + (w - 2 * K.pad) / 2, y: y + ch / 2 });
      if (s.clashHover === c.n) h += kit.rect(K.pad, y, w - 2 * K.pad, ch, { fill: s.clashPressed ? C.border : C.surface2, r: K.radiusControl });
      h += kit.marker(K.pad + 4, y + (ch - 18) / 2, c.n, CLASH_CSS);
      const area = `${c.area.toFixed(1)} m²`;
      h += kit.textMiddle(w - K.pad - 6 - kit.measure(F.caption, area), y, ch, area, F.caption, C.text3);
      h += kit.textMiddle(K.pad + 4 + 20 + 8, y, ch, c.text, F.body, C.text);
      y += ch;
    }
  }
  for (const title of ['Model', 'Rule values', 'Colours']) {
    y += K.pad;
    h += kit.section(K.pad, y, title, false);
    y += K.controlH;
  }
  y += K.pad + K.gap;
  const bakeW = kit.buttonWidth('Bake', 'layer'), exportW = kit.buttonWidth('Export', 'chevronDown');
  h += kit.button(w - K.pad - bakeW, y, bakeW, 'Bake', 'primary', 'layer');
  h += kit.button(w - K.pad - bakeW - K.gap - exportW, y, exportW, 'Export', 'secondary', 'chevronDown');
  y += K.controlH;

  // Footer (AfView.DrawFooter): at the bottom of the window, or under the content when that is longer.
  const footerH = K.pad + 2 * F.caption[2] + 4 + K.pad;
  const top = Math.max(y + K.pad, (clientH ?? 0) - footerH);
  h += kit.hline(0, w, top, C.border);
  const status = !s.tracked ? [C.outline, 'No buildings tracked'] : n ? [C.err, `${n} clash${n === 1 ? '' : 'es'}`] : [C.ok, 'No clashes'];
  h += kit.statusLine(K.pad, top + K.pad, status[0], status[1]);
  h += kit.text(K.pad, top + K.pad + F.caption[2] + 4, '© 2026 Tom Dufficy', F.caption, C.text3);

  return { html: h, add: addAt, bottom: top + footerH, clashRows };
}

// ---- the scene ------------------------------------------------------------------------------

/**
 * opts.layout: 'line' or 'grid' (LAYOUTS).
 * opts.callout: show the "No plots drawn" note, as nbAF does.
 * opts.fit: scale the window so all of it fits in the frame; otherwise it is full size and runs off the bottom.
 * opts.colourByBuilding, opts.depthLabels: the window's two switches (depth labels are only shown off).
 * opts.size: frame size in CSS px.
 */
export function nbAF(opts = {}) {
  opts = { layout: 'line', colourByBuilding: true, depthLabels: false, ...opts };
  const layout = LAYOUTS[opts.layout];
  const fix = layout.story === 'fix';
  const T = fix ? FIX : GROW;
  const kAt = t => fix ? fixK(t, layout.k) : growK(t, layout.k);
  const size = opts.size ?? FRAME;
  let win; // window placement, worked out in setup

  const model = k => {
    const bs = layout.buildings.map((b, i) => {
      const volumes = b.volumes(k);
      return { name: b.name, volumes, colour: BUILDING_COLOURS[i % BUILDING_COLOURS.length], ...geo.building(volumes) };
    });
    return { buildings: bs, clashes: geo.clashes(bs) };
  };
  // The most clashes there ever are, for the window's height.
  const ks = fix ? [layout.k.start] : Array.from({ length: 21 }, (_, i) => layout.k.low + i * (layout.k.high - layout.k.low) / 20);
  const maxClashes = Math.max(...ks.map(k => model(k).clashes.length));
  const changing = layout.buildings.findIndex(b => b.changes);

  return {
    duration: T.end,
    fps: 25,
    size,

    setup(stage) {
      const fake = { n: 1, area: 0, text: '' };
      const full = afWindow({ tracked: true, buildings: layout.buildings.map(b => ({ name: b.name, vols: 8, flags: 1 })),
        clashes: Array.from({ length: maxClashes }, (_, i) => ({ ...fake, n: i + 1 })) }, opts);
      const clientH = opts.fit ? full.bottom : size.height;
      const scale = opts.fit ? Math.min(1, (size.height - 40) / (clientH + TITLE_BAR + 2)) : 1;
      win = { clientH, scale, x: size.width - 20 - (WIN_W + 2) * scale, y: 20 };
      win.at = p => ({ x: win.x + (1 + p.x) * scale, y: win.y + (TITLE_BAR + p.y) * scale });
      stage.shift((size.width - (win.x - 10)) / 2); // centre the model in the room left of the window
    },

    update(stage, t) {
      const cam = layout.camera;
      stage.look(cam.target, cam.azimuth, cam.elevation, cam.distance);

      const tracked = t >= T.added;
      const fade = tracked ? clamp01((t - T.added) / 0.3) : 0;
      const selectedAll = t >= T.dragEnd && t < T.added;
      const k = kAt(t);
      const { buildings: bs, clashes: found0 } = model(k);
      const found = tracked ? found0 : [];
      // In the fix story, the storey about to be deleted is selected for a moment.
      const deleting = fix ? FIX.deletes.find(d => t >= d && t < d + 0.15) : undefined;

      if (tracked) {
        for (const b of bs) stage.poly(b.areas, { y: 0.02, color: AREA, opacity: 0.4 * fade, lineOpacity: fade });
        for (const c of found) stage.poly(c.region, { y: 0.05, color: CLASH, opacity: 0.75, through: 0.3 });
      }
      const white = [251, 250, 247];
      bs.forEach((b, i) => {
        const tint = opts.colourByBuilding ? 0.75 * fade : 0;
        const color = hex(mix(white, b.colour, tint));
        b.volumes.forEach((v, j) => {
          const isTop = deleting !== undefined && i === changing && j === b.volumes.length - 1;
          const edge = selectedAll || isTop ? SELECTED : palette.edge;
          stage.block(v.r, v.y1 - v.y0, { y0: v.y0, storey: 99, edge, color });
          if (v.roof) stage.roof(v.r, v.y1, v.roof.height, v.roof.axis, { color, edge });
        });
      });

      let ui = '';
      for (const c of found) {
        const m = geo.centre(c.region), p = stage.project(m.x, 0.1, m.z);
        ui += kit.marker(p.x - 10, p.y - 9, c.n, CLASH_CSS);
      }
      if (opts.colourByBuilding && tracked) {
        for (const b of bs) {
          const top = b.volumes.reduce((a, v) => (v.y1 + (v.roof?.height ?? 0) > a.y1 + (a.roof?.height ?? 0) ? v : a));
          const p = stage.project((top.r.x0 + top.r.x1) / 2, top.y1 + (top.roof?.height ?? 0), (top.r.z0 + top.r.z1) / 2);
          ui += nameDot(p, b.name, rgb(b.colour), fade);
        }
      }

      const state = {
        tracked,
        buildings: bs.map((b, i) => ({ name: b.name, vols: volumeCount(b.volumes), colour: rgb(b.colour),
          flags: found.filter(c => c.a === i || c.b === i).length })),
        clashes: found,
        addHover: t >= T.atAdd - 0.1 && t < T.add + 0.2,
        addPressed: t >= T.add && t < T.added,
      };
      const frame = kit.windowFrame(0, 0, WIN_W, win.clientH, TITLE, afWindow(state, opts, win.clientH).html);
      ui += `<div style="position:absolute;left:${win.x}px;top:${win.y}px;transform:scale(${win.scale});transform-origin:0 0">${frame}</div>`;

      const pointer = cursorPath(stage, t, win, layout, T, k);
      if (t >= T.drag && t < T.dragEnd) {
        const a = pointer.dragFrom, b = pointer.pos;
        ui += `<div style="position:absolute;left:${Math.min(a.x, b.x)}px;top:${Math.min(a.y, b.y)}px;
          width:${Math.abs(b.x - a.x)}px;height:${Math.abs(b.y - a.y)}px;border:1px solid #3c3c3c;background:rgba(60,60,60,.06)"></div>`;
      }
      const clicks = [[T.drag, pointer.dragFrom], [T.add, pointer.add], ...(fix ? FIX.deletes.map(d => [d, pointer.roofAt(d)]) : [])];
      for (const [c, at] of clicks) ui += kit.ripple(at.x, at.y, t - c);
      ui += kit.cursor(pointer.pos.x, pointer.pos.y, clicks.some(([c]) => t >= c && t < c + 0.1));

      // The fix story ends somewhere else than it starts: dip to the background and back.
      if (fix) {
        const dim = Math.max(1 - t / FIX.fadeIn, clamp01((t - FIX.fadeOut) / (FIX.end - FIX.fadeOut)));
        if (dim > 0) ui += `<div style="position:absolute;inset:0;background:#f3f1ec;opacity:${dim}"></div>`;
      }
      stage.ui.innerHTML = ui;
    },
  };
}

// Where the pointer is: dragging a window selection over the model, to Add, then (fix) deleting storeys,
// aside, and home.
function cursorPath(stage, t, win, layout, T, k) {
  const start = layout.story === 'fix' ? layout.k.start : layout.k.low;
  const all = layout.buildings.flatMap(b => b.volumes(start));
  const pts = all.flatMap(v => [v.y0, v.y1 + (v.roof?.height ?? 0)].flatMap(y =>
    [[v.r.x0, v.r.z0], [v.r.x1, v.r.z0], [v.r.x0, v.r.z1], [v.r.x1, v.r.z1]].map(([x, z]) => stage.project(x, y, z))));
  const from = { x: Math.min(...pts.map(p => p.x)) - 24, y: Math.min(...pts.map(p => p.y)) - 24 };
  const to = { x: Math.max(...pts.map(p => p.x)) + 24, y: Math.max(...pts.map(p => p.y)) + 24 };
  const add = win.at(afWindow({ tracked: false, buildings: [], clashes: [] }, {}).add);
  const parked = { x: (win.x - 20) * 0.75, y: stage.height - 70 };

  // The middle of the changing building's top storey's roof, at a time (before that time's delete happens).
  const changing = layout.buildings.find(b => b.changes);
  const roofFor = kk => {
    const v = changing.volumes(kk).at(-1);
    return stage.project((v.r.x0 + v.r.x1) / 2, v.y1, (v.r.z0 + v.r.z1) / 2);
  };
  const roofAt = time => roofFor(layout.story === 'fix' ? fixK(time - 0.16, layout.k) : k);

  let pos;
  if (t < T.drag) pos = from;
  else if (t < T.dragEnd) pos = lerp(from, to, span(t, T.drag, T.dragEnd));
  else if (t < T.toAdd) pos = to;
  else if (layout.story === 'grow') {
    if (t < T.park) pos = lerp(to, add, span(t, T.toAdd, T.atAdd));
    else if (t < T.home) pos = lerp(add, parked, span(t, T.park, T.parked));
    else pos = lerp(parked, from, span(t, T.home, T.homeEnd));
  } else {
    const [d1, d2] = FIX.deletes;
    if (t < T.toRoof) pos = lerp(to, add, span(t, T.toAdd, T.atAdd));
    else if (t < d1 + 0.2) pos = lerp(add, roofAt(d1), span(t, T.toRoof, T.atRoof));
    else if (t < T.park) pos = lerp(roofAt(d1), roofAt(d2), span(t, d1 + 0.2, d2 - 0.15));
    else if (t < T.home) pos = lerp(roofAt(d2), parked, span(t, T.park, T.parked));
    else pos = lerp(parked, from, span(t, T.home, T.homeEnd));
  }
  return { pos, dragFrom: from, add, roofAt };
}
