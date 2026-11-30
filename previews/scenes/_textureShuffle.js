// Shared by the nbTextureShuffle scenes: the window (TextureShuffleWindow.cs), the story's shuffle numbers, and a
// procedural, seamlessly tiling wood texture.
import { boxMap } from '../stage.js';
import * as kit from '../kit.js';

const { C, F, K } = kit;
export const TITLE = 'nbTextureShuffle – Texture Shuffle';
export const WIN_W = 332;                  // 300 px content + 32

// ---- the window (TextureShuffleWindow) ------------------------------------------------------------

function stepper(x, y, value) {
  let h = kit.textbox(x, y, 64, value);
  h += `<svg style="position:absolute;left:${x + 64 - 16}px;top:${y + 6}px" width="10" height="16" viewBox="0 0 10 16">
    <path d="M2 6L5 3L8 6M2 10L5 13L8 10" fill="none" stroke="${C.text2}" stroke-width="1.2"/></svg>`;
  return h;
}

/**
 * The window's client area. s: { count (selected objects), hover: 'shuffle' | 'straighten', repeat (mm text),
 * reach (mm text), object (Align to Object) }. Returns its html, the buttons' centres and its height.
 */
export function shuffleWindow(s) {
  const w = WIN_W, x0 = 16, cw = 300, at = {};
  let h = kit.rect(0, 0, w, 2000, { fill: C.surface });
  let y = 16;
  const status = s.count ? `${s.count} object(s) selected.` : 'Select surfaces, polysurfaces, meshes or SubDs in Rhino, then click Shuffle.';
  const [st, stBottom] = kit.wrapped(x0, y, cw, status, F.body, C.text3);
  h += st;
  y = Math.max(stBottom, y + 2 * F.body[2]) + 12;
  h += kit.button(x0, y, cw, 'Shuffle', 'primary', 'reset', { hover: s.hover === 'shuffle' });
  at.shuffle = { x: x0 + cw / 2, y: y + K.controlH / 2 };
  y += K.controlH + 12;
  h += kit.text(x0, y, 'Each click picks new random values. Ctrl+Z undoes a click.', F.caption, C.text3);
  y += F.caption[2] + 12;
  const divider = () => { h += kit.rect(x0, y, cw, 1, { fill: C.border }); y += 1 + 12; };
  const section = t => { h += kit.text(x0, y, t.toUpperCase(), F.section, C.text2); y += F.section[2] + 12; };
  const row = (label, content) => {
    if (label) h += kit.textMiddle(x0, y, K.controlH, label, F.label, C.text);
    h += content(x0 + K.labelColumn + 8);
    y += K.controlH + 8;
  };
  const unit = (x, v) => stepper(x, y, v) + kit.textMiddle(x + 64 + 6, y, K.controlH, 'mm', F.caption, C.text3);

  divider();
  section('Mapping box');
  row('Repeat X', x => unit(x, s.repeat));
  row('Repeat Y', x => unit(x, s.repeat));
  row('Repeat Z', x => unit(x, s.repeat));
  row('Align to', x => kit.segmented(x, y, 2 * (kit.measure(F.label, 'Object') + 24) + 4, ['World', 'Object'], s.object ? 1 : 0));
  row(null, x => kit.toggle(x, y + 6, false) + kit.textMiddle(x + 36, y, K.controlH, 'Same for all selected', F.body, C.text));
  y += 4;
  divider();
  section('Shift');
  row('Up to', x => unit(x, s.reach));
  row('Along', x => ['X', 'Y', 'Z'].map((a, i) => kit.button(x + i * (kit.buttonWidth(a) + 6), y, kit.buttonWidth(a), a, 'secondary', null, { on: true })).join(''));
  y += 4;
  divider();
  const sw = kit.buttonWidth('Straighten');
  h += kit.button(x0, y, sw, 'Straighten', 'secondary', null, { hover: s.hover === 'straighten' });
  at.straighten = { x: x0 + sw / 2, y: y + K.controlH / 2 };
  h += kit.button(x0 + sw + 8, y, kit.buttonWidth('Remove mapping'), 'Remove mapping', 'ghost');
  y += K.controlH + 24 + 24;
  return { html: h, at, height: y };
}

// ---- the shuffle ------------------------------------------------------------------------------------

/** A repeatable random number in [-1, 1] for (click, object, axis), so every render shows the same shuffles. */
export function rand(click, i, axis) {
  let h = (click + 1) * 374761393 + i * 668265263 + axis * 2246822519;
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  h = Math.imul(h ^ (h >>> 16), 2246822519);
  return ((h ^ (h >>> 13)) >>> 0) / 4294967295 * 2 - 1;
}

/**
 * A box with its own box mapping (Align to Object: the mapping starts at the box's own corner, plus `shift`),
 * casting and receiving shadows. box: { x0, x1, y0, y1, z0, z1 }.
 */
export function texturedBox(stage, box, texture, size, shift, { edge = null } = {}) {
  const { THREE } = stage;
  const w = box.x1 - box.x0, h = box.y1 - box.y0, d = box.z1 - box.z0;
  const geo = new THREE.BoxGeometry(w, h, d);
  const centre = [(box.x0 + box.x1) / 2, (box.y0 + box.y1) / 2, (box.z0 + box.z1) / 2];
  boxMap(geo, centre, { size, shift: [box.x0 + shift[0], box.y0 + shift[1], box.z0 + shift[2]] });
  const mesh = new THREE.Mesh(geo, new THREE.MeshLambertMaterial({ map: texture,
    polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 }));
  mesh.position.set(...centre);
  mesh.castShadow = mesh.receiveShadow = true;
  stage.dynamic.add(mesh);
  if (edge != null) {
    const lines = new THREE.LineSegments(new THREE.EdgesGeometry(geo), new THREE.LineBasicMaterial({ color: edge }));
    lines.position.copy(mesh.position);
    stage.dynamic.add(lines);
  }
  return mesh;
}

// ---- wood ---------------------------------------------------------------------------------------------

/**
 * A seamless tile of flat-sawn wood, grain along u: growth rings bent into cathedral arches, fine fibres, colour
 * drift and a few knots. Everything is periodic in the tile, so it repeats without seams. Made in code, so there
 * is no image file or licence to track.
 */
export function woodTexture(THREE, { px = 1024, rings = 34, knots = 5, seed = 3, light = [222, 178, 128], dark = [148, 96, 58] } = {}) {
  let s = seed * 9301 + 49297;
  const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647;
  // Periodic value noise: a lattice of pu × pv cells per tile (along × across the grain), smoothly interpolated.
  const noise = (pu, pv = pu) => {
    const L = Array.from({ length: pu * pv }, () => rnd());
    return (u, v) => {
      const x = u * pu, y = v * pv, i = Math.floor(x), j = Math.floor(y), fx = x - i, fy = y - j;
      const at = (a, b) => L[((a % pu) + pu) % pu + (((b % pv) + pv) % pv) * pu];
      const sx = fx * fx * (3 - 2 * fx), sy = fy * fy * (3 - 2 * fy);
      const top = at(i, j) + (at(i + 1, j) - at(i, j)) * sx, bot = at(i, j + 1) + (at(i + 1, j + 1) - at(i, j + 1)) * sx;
      return top + (bot - top) * sy;
    };
  };
  const warpA = noise(3), warpB = noise(14, 7), drift = noise(4), fibreA = noise(16, 64), fibreB = noise(16, 128);
  // Arches: a few centres along the board, each bending the rings into a pointed curve.
  const arches = Array.from({ length: 3 }, () => ({ u: rnd(), w: 0.12 + rnd() * 0.12, a: 1.5 + rnd() * 2.5 }));
  const knotList = Array.from({ length: knots }, () => ({ u: rnd(), v: rnd(), r: 0.012 + rnd() * 0.012 }));
  const pd = (a, b) => { const d = Math.abs(a - b) % 1; return Math.min(d, 1 - d); };

  const c = document.createElement('canvas');
  c.width = c.height = px;
  const g = c.getContext('2d'), img = g.createImageData(px, px), D = img.data;
  for (let y = 0; y < px; y++) {
    const v = y / px;
    for (let x = 0; x < px; x++) {
      const u = x / px;
      let ring = v * rings + 0.7 * warpA(u, v) + 0.25 * warpB(u, v);
      for (const a of arches) { const du = pd(u, a.u) / a.w; ring += a.a * Math.exp(-du * du); }
      let knot = 0;
      for (const k of knotList) {
        const du = pd(u, k.u) / 2.2, dv = pd(v, k.v), d = Math.hypot(du, dv) / k.r;
        ring += 2.5 * Math.exp(-d * d * 0.25);
        if (d < 1) knot = Math.max(knot, 1 - d);
      }
      const f = ring - Math.floor(ring);
      const late = Math.pow(f, 7);                                    // the dark latewood band at each ring's end
      const fibre = 0.6 * fibreA(u, v) + 0.4 * fibreB(u, v);
      const k = Math.min(1, 0.6 * late + 0.3 * fibre * fibre + 0.25 * drift(u, v) + 0.9 * knot * knot);
      const i = 4 * (y * px + x);
      for (let ch = 0; ch < 3; ch++) D[i + ch] = light[ch] + (dark[ch] - light[ch]) * k - (knot > 0.6 ? 40 : 0);
      D[i + 3] = 255;
    }
  }
  g.putImageData(img, 0, 0);
  const tex = new THREE.CanvasTexture(c);
  tex.wrapS = tex.wrapT = THREE.RepeatWrapping;
  tex.colorSpace = THREE.SRGBColorSpace;
  tex.anisotropy = 8;
  return tex;
}

/** Turns on soft shadows from the stage's sun, aimed at `target` and covering `radius` metres. */
export function shadows(stage, target, radius, sunDir = [-0.5, 1, 0.75]) {
  const { THREE, renderer, scene } = stage;
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  const sun = scene.children.find(o => o.isDirectionalLight);
  const len = Math.hypot(...sunDir);
  sun.position.set(target.x + sunDir[0] / len * radius * 3, target.y + sunDir[1] / len * radius * 3, target.z + sunDir[2] / len * radius * 3);
  sun.target.position.set(target.x, target.y, target.z);
  scene.add(sun.target);
  sun.castShadow = true;
  sun.shadow.mapSize.set(2048, 2048);
  Object.assign(sun.shadow.camera, { left: -radius, right: radius, top: radius, bottom: -radius, near: 0.1, far: radius * 8 });
  sun.shadow.bias = -0.0004;
  sun.shadow.normalBias = 0.02;
  sun.shadow.radius = 4;
  sun.shadow.camera.updateProjectionMatrix();
}
