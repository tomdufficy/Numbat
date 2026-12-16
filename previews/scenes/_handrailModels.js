// Handrail models for nbHandrail's previews: a straight run of each style, in mm, built from boxes and cylinders.
// Shared code (not a scene): thumbs.mjs renders the style picker's stills from it, and an animated README scene
// can use the same builders. Illustrations, not output of the C# code, but with the dimensions the tool uses.
//
// Axes as in three.js: x along the run (0 .. length), y up (floor at 0, top of the top rail at 1100),
// z across the run (centred on 0; the front faces +z).
//
//   const look = handrailLook('light');               // materials and line styles
//   const rail = buildHandrail('bars', { look });     // a THREE.Group of meshes
//   inkHandrail(rail, camera, look, { width, height }); // its edge lines, for that camera (again when it moves)
import * as THREE from 'three';
import { LineSegments2 } from 'three/addons/lines/LineSegments2.js';
import { LineSegmentsGeometry } from 'three/addons/lines/LineSegmentsGeometry.js';
import { LineMaterial } from 'three/addons/lines/LineMaterial.js';
import { palette } from '../stage.js';

/** The style picker's order and ids (Thumbnails/hr-<id>-<theme>.png). */
export const HANDRAIL_STYLES = ['bars', 'glass', 'tube', 'cable', 'panel', 'zigzag'];

/** Overall height: top of the top rail above the floor. */
export const HEIGHT = 1100;

// Every dimension of every style, in mm. Sections are width (across the run) × height, or a diameter.
export const SPEC = {
  bars: {
    maxBay: 1200, post: 40,
    top: { w: 50, h: 40 }, bottom: { w: 40, h: 20, above: 100 },
    bar: 12, maxGap: 100,
  },
  glass: {
    channel: { w: 60, h: 100 }, pane: { t: 18, above: 20, maxWidth: 1200, gap: 10 },
    cap: { w: 30, h: 30 },
  },
  tube: {
    maxBay: 1500, post: 42, top: 42, mid: 26, mids: 2, midAbove: 100,
  },
  cable: {
    maxBay: 1200, post: 40, top: { w: 60, h: 30 },
    // Ø4 in reality; drawn as an outlined cylinder, so it reads as a thin line at thumbnail size.
    cable: 4, above: 100, maxGap: 80,
  },
  panel: {
    maxBay: 1200, post: 40, top: { w: 40, h: 40 },
    frame: { w: 30, d: 30 }, sheet: 4, fromPost: 20, belowTop: 50, above: 100,
  },
  zigzag: {
    maxBay: 1200, post: 40, top: { w: 50, h: 30 }, bottom: { w: 40, h: 20, above: 100 },
    rod: 12, pitch: 100,
  },
};

// ---- look ------------------------------------------------------------------------------

/**
 * Materials and line styles for a theme. 'light' matches the README previews (warm white solids, ink edges);
 * 'dark' is the same drawing for a dark background (darker solids, light edges). Glass is a faint tint in both.
 */
export function handrailLook(theme = 'light') {
  if (theme === 'preview') return previewLook();
  const dark = theme === 'dark';
  const solid = (color) => new THREE.MeshLambertMaterial({
    color, polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 });
  const see = (color, opacity) => new THREE.MeshLambertMaterial({
    color, transparent: true, opacity, depthWrite: false, side: THREE.DoubleSide,
    polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 });
  return {
    theme,
    // stage.js's hemisphere + sun, weaker in dark mode so the solids stay dark.
    lights: dark ? { hemi: 0.9, sun: 0.9 } : { hemi: 2.2, sun: 1.6 },
    solid: solid(dark ? 0x4a4743 : palette.massing),
    glass: see(dark ? 0x9fd3dc : 0x7fb4bd, dark ? 0.22 : 0.22),
    sheet: perforated(dark),
    // Edge lines in px of the frame (fat lines, so they keep their weight at any size).
    ink: { color: dark ? 0xededed : palette.ink, width: 1.25, opacity: 1 },
    soft: { color: dark ? 0xb5b5b5 : 0x545454, width: 1, opacity: 0.75 },
    shadow: { color: dark ? 0x000000 : palette.ink, opacity: dark ? 0.35 : 0.12 },
  };
}

/**
 * nbHandrail's live preview in the viewports (HandrailPreviewConduit, light theme): solids in Kit.Sequential[1],
 * glass in Kit.Diverging[1] at 65 % transparency, edges in Kit.Sequential[4]. The baked handrail is plain
 * geometry and takes the 'light' look.
 */
function previewLook() {
  const look = handrailLook('light');
  look.theme = 'preview';
  look.solid.color.set(0xe2c8a3);
  look.glass.color.set(0x8ab0a0);
  look.glass.opacity = 0.35;
  look.sheet.color.set(0xc9a983);
  look.ink = { ...look.ink, color: 0x4e3524 };
  look.soft = { ...look.soft, color: 0x4e3524, opacity: 0.6 };
  return look;
}

/** A perforated metal sheet: a light tint with a fine grid of holes, seen through. */
function perforated(dark) {
  const px = 8, c = document.createElement('canvas'), g = c.getContext('2d');
  c.width = c.height = px;
  g.fillStyle = '#fff';
  g.fillRect(0, 0, px, px);
  g.fillStyle = '#000';
  g.beginPath(); g.arc(px / 2, px / 2, px * 0.3, 0, Math.PI * 2); g.fill();
  const holes = new THREE.CanvasTexture(c);
  holes.wrapS = holes.wrapT = THREE.RepeatWrapping;
  holes.userData.mm = 24; // one hole every 24 mm
  return new THREE.MeshLambertMaterial({
    color: dark ? 0x8a8781 : 0xb9b4aa, alphaMap: holes, transparent: true, opacity: dark ? 0.6 : 0.7,
    depthWrite: false, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 });
}

// ---- builders --------------------------------------------------------------------------

/**
 * A straight run of `style`, `length` mm long, as a group of meshes. `bays` forces the number of bays
 * (panes for glass); otherwise the run is split into as few bays as the style's maximum allows.
 */
export function buildHandrail(style, { length = 2400, height = HEIGHT, bays, look = handrailLook() } = {}) {
  const group = new THREE.Group();
  group.name = `handrail-${style}`;
  const make = BUILDERS[style];
  if (!make) throw new Error(`unknown handrail style '${style}'`);
  make({ group, L: length, H: height, bays, look, s: SPEC[style] });
  return group;
}

/**
 * A handrail along a polyline on the floor (`points`: [[x, z], ...] in mm), as one group: a straight run per
 * segment, turned and placed. Posts sit on the points, so a corner shares one post (drawn by both runs, in the
 * same place); bays are counted per segment, as nbHandrail does. Glass has no posts: the first run's channel,
 * panes and cap carry on half a channel past the corner and the next run starts there, so the corner stays closed.
 * `height` as in buildHandrail; `maxBay` overrides the style's largest bay (or pane width).
 */
export function buildHandrailPath(style, points, { height = HEIGHT, look = handrailLook(), maxBay } = {}) {
  const s = SPEC[style], group = new THREE.Group();
  group.name = `handrail-${style}-path`;
  const glass = style === 'glass';
  const post = glass ? 0 : s.post, half = glass ? s.channel.w / 2 : 0;
  const bay = maxBay ?? (glass ? s.pane.maxWidth : s.maxBay);
  let bays = 0;
  for (let i = 0; i + 1 < points.length; i++) {
    const [ax, az] = points[i], [bx, bz] = points[i + 1];
    const len = Math.hypot(bx - ax, bz - az);
    // posts: from half a post before the point to half a post after the next, so the end posts sit on the points
    const start = glass && i > 0 ? half : -post / 2;
    const end = glass && i + 2 < points.length ? len + half : len + post / 2;
    const n = Math.max(1, Math.ceil((glass ? end - start : len) / bay));
    bays += n;
    const run = buildHandrail(style, { length: end - start, height, look, bays: n });
    run.rotation.y = -Math.atan2(bz - az, bx - ax);
    run.position.set(ax, 0, az);
    run.translateX(start);
    group.add(run);
  }
  group.userData.bays = bays;
  group.userData.posts = glass ? 0 : bays + 1;
  return group;
}

const BUILDERS = {
  bars({ group, L, H, bays, look, s }) {
    const xs = posts(L, s.maxBay, s.post, bays);
    const bTop = s.bottom.above + s.bottom.h, tBot = H - s.top.h;
    for (const x of xs) box(group, look.solid, x - s.post / 2, x + s.post / 2, 0, tBot, s.post);
    box(group, look.solid, 0, L, tBot, H, s.top.w);
    eachBay(xs, s.post, (x0, x1) => {
      box(group, look.solid, x0, x1, s.bottom.above, bTop, s.bottom.w);
      // Fewest bars that keep every clear gap (bar to bar and bar to post) at or under the maximum.
      const n = Math.ceil((x1 - x0 - s.maxGap) / (s.bar + s.maxGap));
      const gap = (x1 - x0 - n * s.bar) / (n + 1);
      for (let i = 0; i < n; i++) {
        const b = x0 + gap + i * (s.bar + gap);
        box(group, look.solid, b, b + s.bar, bTop, tBot, s.bar);
      }
    });
  },

  glass({ group, L, H, bays, look, s }) {
    const p = s.pane, capBot = H - s.cap.h;
    box(group, look.solid, 0, L, 0, s.channel.h, s.channel.w);
    const n = bays ?? Math.ceil((L + p.gap) / (p.maxWidth + p.gap));
    const w = (L - (n - 1) * p.gap) / n;
    for (let i = 0; i < n; i++) {
      const x0 = i * (w + p.gap);
      box(group, look.glass, x0, x0 + w, p.above, capBot, p.t, 'soft');
    }
    box(group, look.solid, 0, L, capBot, H, s.cap.w);
  },

  tube({ group, L, H, bays, look, s }) {
    const xs = posts(L, s.maxBay, s.post, bays);
    const yTop = H - s.top / 2;
    for (const x of xs) cyl(group, look.solid, [x, 0, 0], [x, yTop, 0], s.post / 2);
    cyl(group, look.solid, [xs[0], yTop, 0], [xs.at(-1), yTop, 0], s.top / 2);
    // The mid-rails and the top rail evenly spaced, the lowest mid-rail's underside `midAbove` over the floor.
    const y0 = s.midAbove + s.mid / 2, step = (yTop - y0) / s.mids;
    for (let i = 0; i < s.mids; i++) {
      cyl(group, look.solid, [xs[0], y0 + i * step, 0], [xs.at(-1), y0 + i * step, 0], s.mid / 2);
    }
  },

  cable({ group, L, H, bays, look, s }) {
    const xs = posts(L, s.maxBay, s.post, bays);
    const tBot = H - s.top.h;
    for (const x of xs) box(group, look.solid, x - s.post / 2, x + s.post / 2, 0, tBot, s.post);
    box(group, look.solid, 0, L, tBot, H, s.top.w);
    // Cables evenly spaced from `above` up to the rail, with every clear gap at or under the maximum.
    const steps = Math.ceil((tBot - s.above) / (s.maxGap + s.cable));
    const step = (tBot - s.above) / steps;
    for (let i = 0; i < steps; i++) {
      const y = s.above + i * step;
      cyl(group, look.solid, [xs[0], y, 0], [xs.at(-1), y, 0], s.cable / 2);
    }
  },

  panel({ group, L, H, bays, look, s }) {
    const xs = posts(L, s.maxBay, s.post, bays);
    const tBot = H - s.top.h, f = s.frame;
    for (const x of xs) box(group, look.solid, x - s.post / 2, x + s.post / 2, 0, tBot, s.post);
    box(group, look.solid, 0, L, tBot, H, s.top.w);
    eachBay(xs, s.post, (x0, x1) => {
      const a = x0 + s.fromPost, b = x1 - s.fromPost, y0 = s.above, y1 = tBot - s.belowTop;
      // the frame: two stiles and two rails, f.w wide, f.d deep
      box(group, look.solid, a, a + f.w, y0, y1, f.d);
      box(group, look.solid, b - f.w, b, y0, y1, f.d);
      box(group, look.solid, a + f.w, b - f.w, y0, y0 + f.w, f.d);
      box(group, look.solid, a + f.w, b - f.w, y1 - f.w, y1, f.d);
      // the sheet in the middle of the frame, its holes `mm` apart
      const sheet = box(group, look.sheet, a + f.w, b - f.w, y0 + f.w, y1 - f.w, s.sheet, 'soft');
      const mm = look.sheet.alphaMap.userData.mm;
      planarUV(sheet.geometry, mm);
    });
  },

  zigzag({ group, L, H, bays, look, s }) {
    const xs = posts(L, s.maxBay, s.post, bays);
    const bTop = s.bottom.above + s.bottom.h, tBot = H - s.top.h;
    for (const x of xs) box(group, look.solid, x - s.post / 2, x + s.post / 2, 0, tBot, s.post);
    box(group, look.solid, 0, L, tBot, H, s.top.w);
    eachBay(xs, s.post, (x0, x1) => {
      box(group, look.solid, x0, x1, s.bottom.above, bTop, s.bottom.w);
      // One diagonal per `pitch` mm, alternating up and down, the rod's ends against the rails.
      const r = s.rod / 2, n = Math.max(1, Math.round((x1 - x0 - s.rod) / s.pitch));
      const step = (x1 - x0 - s.rod) / n;
      for (let i = 0; i < n; i++) {
        const xa = x0 + r + i * step, xb = xa + step;
        const [ya, yb] = i % 2 ? [tBot, bTop] : [bTop, tBot];
        cyl(group, look.solid, [xa, ya, 0], [xb, yb, 0], r);
      }
    });
  },
};

/** Post centres: flush with both ends, evenly spaced, no bay wider than `maxBay` (centre to centre). */
function posts(L, maxBay, w, bays) {
  const n = bays ?? Math.max(1, Math.ceil((L - w) / maxBay));
  return Array.from({ length: n + 1 }, (_, i) => w / 2 + i * (L - w) / n);
}

/** Calls `fn(x0, x1)` with the clear span between each pair of neighbouring posts. */
function eachBay(xs, w, fn) {
  for (let i = 0; i + 1 < xs.length; i++) fn(xs[i] + w / 2, xs[i + 1] - w / 2);
}

/** A box from x0..x1, y0..y1, `depth` deep centred on z = 0. `line` picks its edge style ('ink' or 'soft'). */
function box(group, material, x0, x1, y0, y1, depth, line = 'ink') {
  const m = new THREE.Mesh(new THREE.BoxGeometry(x1 - x0, y1 - y0, depth), material);
  m.position.set((x0 + x1) / 2, (y0 + y1) / 2, 0);
  m.userData.line = line;
  group.add(m);
  return m;
}

/** A round bar of radius r from a to b ([x, y, z]); its outline is drawn from userData.cylinder. */
function cyl(group, material, a, b, r) {
  const va = new THREE.Vector3(...a), vb = new THREE.Vector3(...b), axis = vb.clone().sub(va);
  const m = new THREE.Mesh(new THREE.CylinderGeometry(r, r, axis.length(), 24, 1), material);
  m.position.copy(va).add(vb).multiplyScalar(0.5);
  m.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), axis.clone().normalize());
  m.userData.line = 'ink';
  m.userData.cylinder = { a: va, b: vb, r };
  group.add(m);
}

/** UVs from x/y in units of `mm`, for a flat panel facing z. */
function planarUV(geo, mm) {
  const p = geo.attributes.position, uv = geo.attributes.uv;
  for (let i = 0; i < p.count; i++) uv.setXY(i, p.getX(i) / mm, p.getY(i) / mm);
  uv.needsUpdate = true;
}

// ---- lines and shadow ------------------------------------------------------------------

/**
 * Adds the run's edge lines as fat lines (constant px width): the sharp edges of every mesh, plus the
 * silhouette of every cylinder as seen from `camera` (orthographic or perspective). Works on a run or a path
 * (meshes at any depth). `size` is the frame in CSS px. Call it again whenever the camera moves; it replaces
 * the lines it added before.
 */
export function inkHandrail(group, camera, look, size) {
  for (const old of group.children.filter(o => o.userData.ink)) {
    group.remove(old);
    old.geometry.dispose();
    old.material.dispose();
  }
  group.updateMatrixWorld(true);
  camera.updateMatrixWorld();
  // The camera in the group's coordinates: its view direction (parallel views) and position (perspective).
  const inv = new THREE.Matrix4().copy(group.matrixWorld).invert();
  const view = new THREE.Vector3();
  camera.getWorldDirection(view);
  view.transformDirection(inv);
  const eye = camera.getWorldPosition(new THREE.Vector3()).applyMatrix4(inv);

  const segs = { ink: [], soft: [] };
  const meshes = [];
  group.traverse(o => { if (o.isMesh) meshes.push(o); });
  for (const m of meshes) {
    const out = segs[m.userData.line] ?? segs.ink;
    const toGroup = new THREE.Matrix4().multiplyMatrices(inv, m.matrixWorld);
    const edges = new THREE.EdgesGeometry(m.geometry, 30);
    edges.applyMatrix4(toGroup);
    out.push(...edges.attributes.position.array);
    edges.dispose();
    const c = m.userData.cylinder;
    if (c) {
      // The silhouette of a cylinder is two lines, r either side of its axis, square to the view.
      const toParent = new THREE.Matrix4().multiplyMatrices(inv, m.parent.matrixWorld);
      const a = c.a.clone().applyMatrix4(toParent), b = c.b.clone().applyMatrix4(toParent);
      const sight = camera.isPerspectiveCamera ? a.clone().add(b).multiplyScalar(0.5).sub(eye) : view;
      const side = new THREE.Vector3().crossVectors(b.clone().sub(a), sight).normalize().multiplyScalar(c.r);
      for (const s of [side, side.clone().negate()]) out.push(...a.clone().add(s).toArray(), ...b.clone().add(s).toArray());
    }
  }
  for (const [kind, pos] of Object.entries(segs)) {
    if (!pos.length) continue;
    const style = look[kind];
    const geo = new LineSegmentsGeometry().setPositions(pos);
    const mat = new LineMaterial({ color: style.color, linewidth: style.width, transparent: style.opacity < 1,
      opacity: style.opacity, resolution: new THREE.Vector2(size.width, size.height) });
    const lines = new LineSegments2(geo, mat);
    lines.userData.ink = true;
    group.add(lines);
  }
}

/**
 * The ghost nbHandrail shows along a path before a style is chosen (HandrailPreviewConduit.SetGhost): dotted
 * lines only, along the floor, at half height and at the top, and a vertical at every post station (posts on the
 * points, equal bays no longer than `maxBay` per segment). In mm, as one group; `size` is the frame in CSS px.
 */
export function buildGhost(points, { height = HEIGHT, maxBay = 1200, color = 0x8f6142, width = 1, dash = 22, size }) {
  const pos = [];
  const seg = (a, b) => pos.push(...a, ...b);
  for (let i = 0; i + 1 < points.length; i++) {
    const [ax, az] = points[i], [bx, bz] = points[i + 1];
    const n = Math.max(1, Math.ceil(Math.hypot(bx - ax, bz - az) / maxBay));
    for (let k = 0; k < n; k++) {
      const p = [ax + (bx - ax) * k / n, az + (bz - az) * k / n], q = [ax + (bx - ax) * (k + 1) / n, az + (bz - az) * (k + 1) / n];
      for (const y of [0, height / 2, height]) seg([p[0], y, p[1]], [q[0], y, q[1]]);
      seg([p[0], 0, p[1]], [p[0], height, p[1]]);
      if (i + 2 === points.length && k === n - 1) seg([q[0], 0, q[1]], [q[0], height, q[1]]);
    }
  }
  const geo = new LineSegmentsGeometry().setPositions(pos);
  const lines = new LineSegments2(geo, new LineMaterial({ color, linewidth: width, dashed: true, dashSize: dash, gapSize: dash,
    resolution: new THREE.Vector2(size.width, size.height) }));
  lines.computeLineDistances();
  const group = new THREE.Group();
  group.add(lines);
  return group;
}

/** A soft contact shadow on the floor under a run `length` mm long. */
export function contactShadow(length, look, { depth = 260 } = {}) {
  const c = document.createElement('canvas'), g = c.getContext('2d');
  c.width = 256; c.height = 64;
  // a rounded bar, blurred: dark in the middle, fading out at the ends and to both sides
  g.filter = 'blur(10px)';
  g.fillStyle = '#fff';
  g.fillRect(24, 24, 208, 16);
  const tex = new THREE.CanvasTexture(c);
  const m = new THREE.Mesh(new THREE.PlaneGeometry(length * 1.15, depth).rotateX(-Math.PI / 2),
    new THREE.MeshBasicMaterial({ color: look.shadow.color, alphaMap: tex, transparent: true,
      opacity: look.shadow.opacity, depthWrite: false }));
  m.position.set(length / 2, 0.5, 0);
  m.renderOrder = -1;
  return m;
}
