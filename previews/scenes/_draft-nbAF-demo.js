// DRAFT, not rendered (files starting with _ are skipped): nbAF on nbAFDemo's district, kept for later.
// To try it, copy it to scenes/nbAF-demo.js and run: npm run render -- nbAF-demo
//
// nbAF on nbAFDemo's district: the six southern blocks of the demo site (read from the plugin's Commands/Demo/DemoSite.txt,
// so the preview always shows the demo geometry), with two storeys added on one corner of B3 for a second clash.
// The user selects the blocks and clicks Add: two clashes. For each, they click the clash in the window (nbAF
// zooms to it), select the storeys that cause it and press Delete, until every check passes. Then they zoom
// back out to where the loop starts, and a short dip to the background resets the model.
//
// nbAF's own result for the demo (B1/B10 11.7 m²) is what the preview geometry gives for B1/B4 here: B10 is the
// fourth of these six. The demo's other clash (inside B19's courtyard) isn't shown: the preview only checks
// buildings against each other.
import { palette, smooth, clamp01 } from '../stage.js';
import * as kit from '../kit.js';
import * as geo from './_afGeometry.js';
import { afWindow, nameDot, AREA, CLASH, CLASH_CSS, SELECTED, TITLE, TITLE_BAR, WIN_W, BUILDING_COLOURS } from './_nbAF.js';

const SIZE = { width: 1200, height: 800 };
const OPTS = { callout: true, colourByBuilding: true, depthLabels: false };
const AZIMUTH = 28, ELEVATION = 34;               // as the other nbAF previews
const ZOOM_DISTANCE = 175;

const T = {
  fadeIn: 0.3,
  drag: 0.35, dragEnd: 1.05,
  toAdd: 1.1, atAdd: 1.7, add: 1.77, added: 1.9,
  fixes: [
    { toRow: 2.15, atRow: 2.65, row: 2.72, zoom: [2.8, 3.4], toVol: 3.45, atVol: 3.9, sel: [3.95, 4.3], del: 4.65 },
    { toRow: 4.95, atRow: 5.45, row: 5.52, zoom: [5.6, 6.2], toVol: 6.25, atVol: 6.7, sel: [6.75, 7.1], del: 7.45 },
  ],
  park: 7.7, parked: 8.15,
  zoomOut: [8.0, 8.8],
  home: 9.6, homeEnd: 10.2,
  fadeOut: 10.2, end: 10.5,
};
const GONE = 0.05; // the storeys disappear just after Delete

// ---- the site ---------------------------------------------------------------------------------

/** nbAFDemo's volumes: { id, pts: [[x, z]], y0, y1 }, plan x east and z south (Rhino's y flipped). */
async function loadSite() {
  const text = await (await fetch('/site/DemoSite.txt')).text();
  return text.split('\n').filter(l => l.startsWith('V ')).map((l, id) => {
    const n = l.trim().split(/\s+/).slice(1).map(Number), pts = [];
    for (let i = 2; i < n.length; i += 2) pts.push([n[i], -n[i + 1]]);
    return { id, pts, y0: n[0], y1: n[0] + n[1] };
  });
}

const centroid = pts => [pts.reduce((s, p) => s + p[0], 0) / pts.length, pts.reduce((s, p) => s + p[1], 0) / pts.length];
const bboxOf = pts => [Math.min(...pts.map(p => p[0])), Math.min(...pts.map(p => p[1])), Math.max(...pts.map(p => p[0])), Math.max(...pts.map(p => p[1]))];

/** Groups volumes into buildings as nbAF does: volumes closer than 10 mm (or overlapping in plan) are one. */
function buildingsOf(vols) {
  const gap = 0.01;
  const segDist = (p, a, b) => {
    const dx = b[0] - a[0], dz = b[1] - a[1], L = dx * dx + dz * dz;
    const t = L ? Math.max(0, Math.min(1, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dz) / L)) : 0;
    return Math.hypot(p[0] - a[0] - t * dx, p[1] - a[1] - t * dz);
  };
  const inside = (p, pts) => {
    let c = false;
    for (let i = 0, j = pts.length - 1; i < pts.length; j = i++) {
      const [xi, zi] = pts[i], [xj, zj] = pts[j];
      if ((zi > p[1]) !== (zj > p[1]) && p[0] < (xj - xi) * (p[1] - zi) / (zj - zi) + xi) c = !c;
    }
    return c;
  };
  vols.forEach(v => { v.bb = bboxOf(v.pts); });
  const near = (A, B) => {
    if (A.bb[0] > B.bb[2] + gap || B.bb[0] > A.bb[2] + gap || A.bb[1] > B.bb[3] + gap || B.bb[1] > A.bb[3] + gap) return false;
    for (const [P, Q] of [[A, B], [B, A]]) {
      for (const p of P.pts) {
        if (inside(p, Q.pts)) return true;
        for (let i = 0; i < Q.pts.length; i++) if (segDist(p, Q.pts[i], Q.pts[(i + 1) % Q.pts.length]) < gap) return true;
      }
    }
    return false;
  };
  const parent = vols.map((_, i) => i);
  const find = i => parent[i] === i ? i : (parent[i] = find(parent[i]));
  for (let i = 0; i < vols.length; i++) for (let j = i + 1; j < vols.length; j++) if (near(vols[i], vols[j])) parent[find(i)] = find(j);
  const groups = new Map();
  vols.forEach((v, i) => { const r = find(i); if (!groups.has(r)) groups.set(r, []); groups.get(r).push(v); });
  return [...groups.values()].sort((a, b) => a[0].id - b[0].id);
}

// ---- the scene ----------------------------------------------------------------------------------

let site;        // { buildings: [{ name, colour, volumes }], added, deletes: [[ids], [ids]], overview, model(k) }
let win;

const lerp = (a, b, s) => ({ x: a.x + (b.x - a.x) * s, y: a.y + (b.y - a.y) * s });
const span = (t, a, b) => smooth((t - a) / (b - a));
const rgb = c => `rgb(${c.join(',')})`;
const hex = c => (c[0] << 16) | (c[1] << 8) | c[2];
const mix = (a, b, k) => a.map((v, i) => Math.round(v + (b[i] - v) * k));

/** How many fixes are done at time t. */
const fixesDone = t => T.fixes.filter(f => t >= f.del + GONE).length;

/** The camera at time t: overview, zooming to each clash in turn, then back out. */
function cameraAt(t) {
  const views = [site.overview, ...site.zooms];
  let from = 0, to = 0, s = 0;
  if (t >= T.zoomOut[0]) { from = 2; to = 0; s = span(t, ...T.zoomOut); }
  else if (t >= T.fixes[1].zoom[0]) { from = 1; to = 2; s = span(t, ...T.fixes[1].zoom); }
  else if (t >= T.fixes[0].zoom[0]) { from = 0; to = 1; s = span(t, ...T.fixes[0].zoom); }
  const a = views[from], b = views[to];
  return {
    target: { x: a.target.x + (b.target.x - a.target.x) * s, y: a.target.y + (b.target.y - a.target.y) * s, z: a.target.z + (b.target.z - a.target.z) * s },
    // distance eases in log space, so zooming feels even
    distance: Math.exp(Math.log(a.distance) + (Math.log(b.distance) - Math.log(a.distance)) * s),
  };
}

export default {
  duration: T.end,
  fps: 25,
  size: SIZE,

  async setup(stage) {
    const vols = await loadSite();
    // The six southern blocks: buildings whose middle lies south of y = 225 m in the demo's coordinates.
    const groups = buildingsOf(vols).filter(g => centroid(g.flatMap(v => v.pts))[1] > -225);
    const buildings = groups.map((volumes, i) => ({ name: `B${i + 1}`, colour: BUILDING_COLOURS[i], volumes }));

    // A second clash: two more storeys on B3's top volume nearest (151, 31), its south-east corner.
    const b3 = buildings[2];
    const isTop = v => !b3.volumes.some(u => Math.abs(u.y0 - v.y1) < 0.01 && Math.hypot(...centroid(u.pts).map((c, i) => c - centroid(v.pts)[i])) < 3);
    const corner = b3.volumes.filter(isTop).sort((a, b) =>
      Math.hypot(centroid(a.pts)[0] - 151, centroid(a.pts)[1] + 31) - Math.hypot(centroid(b.pts)[0] - 151, centroid(b.pts)[1] + 31))[0];
    const added = [1, 2].map(i => ({ id: `added${i}`, pts: corner.pts, y0: corner.y1 + 3 * (i - 1), y1: corner.y1 + 3 * i }));
    b3.volumes = [...b3.volumes, ...added];

    // The fixes: B1's two highest storeys (its corner tower, the cause of nbAFDemo's B1/B10 clash), then the two added.
    const tower = buildings[0].volumes.slice().sort((a, b) => b.y1 - a.y1).slice(0, 2);
    const deletes = [tower, added.slice().reverse()]; // top storey first

    const cache = new Map();
    const model = k => {
      if (cache.has(k)) return cache.get(k);
      const gone = new Set(deletes.slice(0, k).flat().map(v => v.id));
      const bs = buildings.map(b => {
        const volumes = b.volumes.filter(v => !gone.has(v.id));
        return { ...b, volumes, ...geo.building(volumes) };
      });
      const m = { buildings: bs, clashes: geo.clashes(bs) };
      cache.set(k, m);
      return m;
    };
    [0, 1, 2].forEach(model);

    // Views: the whole site, and each clash as nbAF's zoom would frame it.
    const all = buildings.flatMap(b => b.volumes.flatMap(v => v.pts));
    const bb = bboxOf(all);
    const overview = { target: { x: (bb[0] + bb[2]) / 2, y: 8, z: (bb[1] + bb[3]) / 2 }, distance: 1.32 * Math.hypot(bb[2] - bb[0], bb[3] - bb[1]) };
    const zooms = [0, 1].map(k => {
      const c = model(k).clashes[0], m = geo.centre(c.region);
      return { target: { x: m.x, y: 6, z: m.z }, distance: ZOOM_DISTANCE };
    });
    site = { buildings, deletes, model, overview, zooms };

    // The window: scaled so all of it fits, at its tallest (both clashes listed).
    const full = afWindow({ tracked: true, buildings: buildings.map(b => ({ name: b.name, vols: 88, flags: 1 })),
      clashes: model(0).clashes }, OPTS);
    const clientH = full.bottom;
    const scale = Math.min(1, (SIZE.height - 40) / (clientH + TITLE_BAR + 2));
    win = { clientH, scale, x: SIZE.width - 20 - (WIN_W + 2) * scale, y: 20 };
    win.at = p => ({ x: win.x + (1 + p.x) * scale, y: win.y + (TITLE_BAR + p.y) * scale });
    stage.shift((SIZE.width - (win.x - 10)) / 2);
  },

  update(stage, t) {
    const cam = cameraAt(t);
    stage.look(cam.target, AZIMUTH, ELEVATION, cam.distance);

    const tracked = t >= T.added;
    const fade = tracked ? clamp01((t - T.added) / 0.3) : 0;
    const k = fixesDone(t);
    const { buildings: bs, clashes } = site.model(k);
    const found = tracked ? clashes : [];

    // Selected: everything while the drag selection is made, then the storeys clicked for each fix.
    const selected = new Set();
    if (t >= T.dragEnd && t < T.added) bs.forEach(b => b.volumes.forEach(v => selected.add(v.id)));
    T.fixes.forEach((f, i) => {
      if (t >= f.sel[0] && t < f.del + GONE) selected.add(site.deletes[i][0].id);
      if (t >= f.sel[1] && t < f.del + GONE) selected.add(site.deletes[i][1].id);
    });

    if (tracked) {
      for (const b of bs) stage.poly(b.areas, { y: 0.02, color: AREA, opacity: 0.4 * fade, lineOpacity: fade });
      for (const c of found) stage.poly(c.region, { y: 0.05, color: CLASH, opacity: 0.8, through: 0.35 });
    }
    const white = [251, 250, 247];
    for (const b of bs) {
      const color = hex(mix(white, b.colour, 0.75 * fade));
      for (const v of b.volumes) {
        stage.prism(v.id, v.pts, v.y0, v.y1, { color: selected.has(v.id) ? hex(mix(white, b.colour, 0.35 * fade)) : color,
          edge: selected.has(v.id) ? SELECTED : palette.edge });
      }
    }

    let ui = '';
    for (const c of found) {
      const m = geo.centre(c.region), p = stage.project(m.x, 0.1, m.z);
      ui += kit.marker(p.x - 10, p.y - 9, c.n, CLASH_CSS);
    }
    if (tracked) {
      for (const b of bs) {
        const top = b.volumes.reduce((a, v) => (v.y1 > a.y1 ? v : a));
        const [x, z] = centroid(top.pts);
        ui += nameDot(stage.project(x, top.y1, z), b.name, rgb(b.colour), fade);
      }
    }

    const pointer = pointerAt(stage, t, k);
    const fixing = T.fixes.findIndex(f => t >= f.atRow - 0.1 && t < f.row + 0.15);
    const state = {
      tracked,
      buildings: bs.map((b, i) => ({ name: b.name, vols: b.volumes.length, colour: rgb(b.colour),
        flags: found.filter(c => c.a === i || c.b === i).length })),
      clashes: found,
      addHover: t >= T.atAdd - 0.1 && t < T.add + 0.2,
      addPressed: t >= T.add && t < T.added,
      clashHover: fixing >= 0 ? 1 : null,
      clashPressed: fixing >= 0 && t >= T.fixes[fixing].row,
    };
    const frame = kit.windowFrame(0, 0, WIN_W, win.clientH, TITLE, afWindow(state, OPTS, win.clientH).html);
    ui += `<div style="position:absolute;left:${win.x}px;top:${win.y}px;transform:scale(${win.scale});transform-origin:0 0">${frame}</div>`;

    if (t >= T.drag && t < T.dragEnd) {
      const a = pointer.dragFrom, b = pointer.pos;
      ui += `<div style="position:absolute;left:${Math.min(a.x, b.x)}px;top:${Math.min(a.y, b.y)}px;
        width:${Math.abs(b.x - a.x)}px;height:${Math.abs(b.y - a.y)}px;border:1px solid #3c3c3c;background:rgba(60,60,60,.06)"></div>`;
    }
    for (const [c, at] of pointer.clicks) ui += kit.ripple(at.x, at.y, t - c);
    // Keys: Shift while adding the second storey to the selection, then Delete.
    for (const f of T.fixes) {
      const shift = clamp01(1 - Math.abs(t - f.sel[1]) / 0.25);
      if (shift > 0) ui += kit.keycap(pointer.pos.x + 18, pointer.pos.y + 20, 'Shift', Math.min(1, shift * 2), Math.abs(t - f.sel[1]) < 0.08);
      const del = clamp01(1 - Math.abs(t - f.del) / 0.3);
      if (del > 0) ui += kit.keycap(pointer.pos.x + 18, pointer.pos.y + 20, 'Delete', Math.min(1, del * 2), Math.abs(t - f.del) < 0.08);
    }
    ui += kit.cursor(pointer.pos.x, pointer.pos.y, pointer.clicks.some(([c]) => t >= c && t < c + 0.1));

    const dim = Math.max(1 - t / T.fadeIn, clamp01((t - T.fadeOut) / (T.end - T.fadeOut)));
    if (dim > 0) ui += `<div style="position:absolute;inset:0;background:#f3f1ec;opacity:${dim}"></div>`;
    stage.ui.innerHTML = ui;
  },
};

// Where the pointer is, and where each click lands. Points on the model are projected with the camera of the
// moment they're needed, so they stay on their storey while the view zooms.
function pointerAt(stage, t, k) {
  const at = (time, fn) => {
    const cam = cameraAt(time), now = cameraAt(t);
    stage.look(cam.target, AZIMUTH, ELEVATION, cam.distance);
    const p = fn();
    stage.look(now.target, AZIMUTH, ELEVATION, now.distance);
    return p;
  };
  // The drag selection, around the whole site in the overview.
  const box = at(0, () => {
    const pts = site.buildings.flatMap(b => b.volumes.flatMap(v => [v.y0, v.y1].flatMap(y => v.pts.map(([x, z]) => stage.project(x, y, z)))));
    return [{ x: Math.min(...pts.map(p => p.x)) - 16, y: Math.min(...pts.map(p => p.y)) - 16 },
      { x: Math.max(...pts.map(p => p.x)) + 16, y: Math.max(...pts.map(p => p.y)) + 16 }];
  });
  const [from, to] = box;
  const add = win.at(afWindow({ tracked: false, buildings: [], clashes: [] }, {}).add);
  const row = i => {
    const m = site.model(i);
    const layout = afWindow({ tracked: true, buildings: m.buildings.map(b => ({ name: b.name, vols: 1, flags: 0 })), clashes: m.clashes }, OPTS, win.clientH);
    return win.at(layout.clashRows[0]);
  };
  // A storey to click: its top face for the highest, else the middle of its face towards the camera.
  const storey = (fix, which) => at(T.fixes[fix].sel[which], () => {
    const v = site.deletes[fix][which];
    if (which === 0) { const [x, z] = centroid(v.pts); return stage.project(x, v.y1, z); }
    const a = (AZIMUTH * Math.PI) / 180, towards = ([x, z]) => x * Math.sin(a) + z * Math.cos(a);
    const edges = v.pts.map((p, i) => [p, v.pts[(i + 1) % v.pts.length]]);
    const [p, q] = edges.sort((e1, e2) => towards(centroid(e2)) - towards(centroid(e1)))[0];
    return stage.project((p[0] + q[0]) / 2, (v.y0 + v.y1) / 2, (p[1] + q[1]) / 2);
  });
  const parked = { x: (win.x - 20) * 0.78, y: stage.height - 70 };

  const f0 = T.fixes[0], f1 = T.fixes[1];
  const s00 = storey(0, 0), s01 = storey(0, 1), s10 = storey(1, 0), s11 = storey(1, 1), r0 = row(0), r1 = row(1);
  let pos;
  if (t < T.drag) pos = from;
  else if (t < T.dragEnd) pos = lerp(from, to, span(t, T.drag, T.dragEnd));
  else if (t < T.toAdd) pos = to;
  else if (t < f0.toRow) pos = lerp(to, add, span(t, T.toAdd, T.atAdd));
  else if (t < f0.toVol) pos = lerp(add, r0, span(t, f0.toRow, f0.atRow));
  else if (t < f0.sel[0] + 0.05) pos = lerp(r0, s00, span(t, f0.toVol, f0.atVol));
  else if (t < f1.toRow) pos = lerp(s00, s01, span(t, f0.sel[0] + 0.05, f0.sel[1] - 0.05));
  else if (t < f1.toVol) pos = lerp(s01, r1, span(t, f1.toRow, f1.atRow));
  else if (t < f1.sel[0] + 0.05) pos = lerp(r1, s10, span(t, f1.toVol, f1.atVol));
  else if (t < T.park) pos = lerp(s10, s11, span(t, f1.sel[0] + 0.05, f1.sel[1] - 0.05));
  else if (t < T.home) pos = lerp(s11, parked, span(t, T.park, T.parked));
  else pos = lerp(parked, from, span(t, T.home, T.homeEnd));

  const clicks = [[T.drag, from], [T.add, add], [f0.row, r0], [f0.sel[0], s00], [f0.sel[1], s01],
    [f1.row, r1], [f1.sel[0], s10], [f1.sel[1], s11]];
  return { pos, dragFrom: from, clicks };
}
