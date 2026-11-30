// DRAFT, not rendered (files starting with _ are skipped): the cubes version of the nbTextureShuffle preview,
// kept for later. To try it, copy it to scenes/nbTextureShuffle-cubes.js and run: npm run render -- nbTextureShuffle-cubes
//
// nbTextureShuffle on four wooden seat cubes with plain white figures sitting and standing around them. Every
// cube has its own box mapping aligned to itself (Align to Object), so all four show the same face of grain, the
// same knot in the same place. The user Shift-clicks the cubes and clicks Shuffle three times: each cube's grain
// moves to a different part of the wood. Straighten puts them back, and a click on empty space deselects, which
// is exactly where the loop starts. Only the cubes are textured; the figures and the floor stay plain.
import { smooth, clamp01 } from '../stage.js';
import * as kit from '../kit.js';
import { SELECTED, TITLE_BAR } from './_nbAF.js';
import { shuffleWindow, rand, texturedBox, woodTexture, shadows, TITLE, WIN_W } from './_textureShuffle.js';

const SIZE = { width: 1040, height: 720 };
const REPEAT = 1, REACH = 1;                // metres: the window's 1000 mm defaults
const CAMERA = { target: { x: 1.3, y: 0.7, z: -0.25 }, azimuth: 28, elevation: 16, distance: 7.4 };
const S = 0.6;                              // cube size

const cubes = [[0, 0], [0.75, -0.42], [1.7, 0.15], [2.3, -0.7]].map(([x, z]) => ({ x0: x, x1: x + S, y0: 0, y1: S, z0: z, z1: z + S }));

// ---- the story ----------------------------------------------------------------------------------------

const T = {
  picks: [0.3, 0.62, 0.94, 1.26],          // click each cube; Shift adds the second to fourth
  toShuffle: 1.4, atShuffle: 1.9,
  shuffles: [2.0, 3.05, 4.1],
  toStraighten: 5.3, atStraighten: 5.75, straighten: 5.8,
  toEmpty: 6.6, atEmpty: 7.05, empty: 7.1,
  home: 7.3, homeEnd: 7.9, end: 8.1,
};
function shiftAt(t, i) {
  const clicks = T.shuffles.filter(c => t >= c + 0.05).length;
  if (clicks === 0 || t >= T.straighten + 0.05) return [0, 0, 0];
  return [0, 1, 2].map(a => rand(clicks + 7, i, a) * REACH);
}
const selectedCount = t => t >= T.empty + 0.05 ? 0 : T.picks.filter(p => t >= p + 0.05).length;

// ---- white figures --------------------------------------------------------------------------------------

/**
 * A plain white figure from capsules and a sphere. pose: 'stand' or 'sit' (on a seat `h` high); at: {x, z} of
 * the hips in plan; facing: the direction it looks, in degrees from +z towards +x.
 */
function figure(stage, { pose, at, facing, h = S }) {
  const { THREE, scene } = stage;
  const a = THREE.MathUtils.degToRad(facing), fwd = [Math.sin(a), Math.cos(a)], right = [Math.cos(a), -Math.sin(a)];
  const P = ([r, y, f]) => new THREE.Vector3(at.x + right[0] * r + fwd[0] * f, y, at.z + right[1] * r + fwd[1] * f);
  const mat = new THREE.MeshLambertMaterial({ color: 0xf4f2ee });
  const limb = (p, q, radius) => {
    const A = P(p), B = P(q), dir = B.clone().sub(A), len = dir.length();
    const m = new THREE.Mesh(new THREE.CapsuleGeometry(radius, Math.max(0.001, len), 6, 12), mat);
    m.position.copy(A).add(B).multiplyScalar(0.5);
    m.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), dir.normalize());
    m.castShadow = m.receiveShadow = true;
    scene.add(m);
  };
  const ball = (p, radius) => {
    const m = new THREE.Mesh(new THREE.SphereGeometry(radius, 20, 14), mat);
    m.position.copy(P(p));
    m.castShadow = m.receiveShadow = true;
    scene.add(m);
  };
  const J = pose === 'stand'
    ? { hip: 0.94, knee: [0.5, 0.02], foot: [0.06, 0.06], chest: [1.36, 0], sh: [1.43, 0], elbow: [1.16, 0.03], hand: [0.9, 0.07], head: [1.62, 0.01] }
    : { hip: h + 0.09, knee: [h + 0.11, 0.44], foot: [0.06, 0.5], chest: [h + 0.5, -0.05], sh: [h + 0.55, -0.06], elbow: [h + 0.3, 0.04], hand: [h + 0.16, 0.26], head: [h + 0.75, -0.03] };
  for (const side of [-1, 1]) {
    limb([0.1 * side, J.hip, 0], [0.11 * side, J.knee[0], J.knee[1]], 0.068);
    limb([0.11 * side, J.knee[0], J.knee[1]], [0.12 * side, J.foot[0], J.foot[1]], 0.052);
    limb([0.2 * side, J.sh[0], J.sh[1]], [0.25 * side, J.elbow[0], J.elbow[1]], 0.042);
    limb([0.25 * side, J.elbow[0], J.elbow[1]], [0.22 * side, J.hand[0], J.hand[1]], 0.036);
  }
  limb([0, J.hip + 0.06, 0], [0, J.chest[0], J.chest[1]], 0.15);
  limb([0, J.chest[0], J.chest[1]], [0, J.sh[0] + 0.07, J.sh[1]], 0.06);
  ball([0, J.head[0], J.head[1]], 0.105);
}

// ---- the scene ----------------------------------------------------------------------------------------

let win, tex;
const lerp = (a, b, s) => ({ x: a.x + (b.x - a.x) * s, y: a.y + (b.y - a.y) * s });
const span = (t, a, b) => smooth((t - a) / (b - a));

export default {
  duration: T.end,
  fps: 25,
  size: SIZE,

  setup(stage) {
    const { THREE, scene } = stage;
    tex = woodTexture(THREE, { rings: 18, knots: 3, seed: 5 });
    const floor = new THREE.Mesh(new THREE.PlaneGeometry(40, 40).rotateX(-Math.PI / 2), new THREE.MeshLambertMaterial({ color: 0xeae7e0 }));
    floor.receiveShadow = true;
    scene.add(floor);
    shadows(stage, { x: 1.6, y: 0.5, z: 0 }, 4.5, [-0.7, 1, 0.8]);
    const c = i => ({ x: (cubes[i].x0 + cubes[i].x1) / 2, z: (cubes[i].z0 + cubes[i].z1) / 2 });
    figure(stage, { pose: 'sit', at: { x: c(0).x, z: c(0).z + 0.05 }, facing: 20 });
    figure(stage, { pose: 'sit', at: { x: c(2).x + 0.05, z: c(2).z }, facing: -70 });
    figure(stage, { pose: 'stand', at: { x: c(1).x + 0.55, z: c(1).z - 0.75 }, facing: 160 });

    const full = shuffleWindow({ count: 4, repeat: '1000', reach: '1000', object: true });
    win = { clientH: full.height, x: SIZE.width - 24 - (WIN_W + 2), y: 24 };
    win.at = p => ({ x: win.x + 1 + p.x, y: win.y + TITLE_BAR + p.y });
    stage.shift((SIZE.width - (win.x - 10)) / 2);
  },

  update(stage, t) {
    stage.look(CAMERA.target, CAMERA.azimuth, CAMERA.elevation, CAMERA.distance);
    const count = selectedCount(t);
    cubes.forEach((b, i) => texturedBox(stage, b, tex, [REPEAT, REPEAT, REPEAT], shiftAt(t, i), { edge: i < count ? SELECTED : null }));

    const hover = t >= T.atShuffle - 0.1 && t < T.shuffles.at(-1) + 0.2 ? 'shuffle'
      : t >= T.atStraighten - 0.1 && t < T.straighten + 0.2 ? 'straighten' : null;
    const layoutNow = shuffleWindow({ count, hover, repeat: '1000', reach: '1000', object: true });
    let ui = `<div style="position:absolute;left:${win.x}px;top:${win.y}px">${kit.windowFrame(0, 0, WIN_W, win.clientH, TITLE, layoutNow.html)}</div>`;

    const tops = cubes.map(b => stage.project((b.x0 + b.x1) / 2, S, (b.z0 + b.z1) / 2 + 0.12));
    const shuffle = win.at(layoutNow.at.shuffle), straighten = win.at(layoutNow.at.straighten);
    const empty = { x: win.x * 0.5, y: SIZE.height - 50 }, start = { x: tops[0].x - 60, y: tops[0].y + 140 };
    const p = T.picks;
    let pos;
    if (t < p[0] - 0.25) pos = start;
    else if (t < p[0]) pos = lerp(start, tops[0], span(t, p[0] - 0.25, p[0] - 0.03));
    else if (t < p[3] + 0.05) {
      const i = Math.min(3, Math.floor((t - p[0]) / (p[1] - p[0])));
      pos = i >= 3 ? tops[3] : lerp(tops[i], tops[i + 1], span(t, p[i] + 0.05, p[i + 1] - 0.03));
    } else if (t < T.toStraighten) pos = lerp(tops[3], shuffle, span(t, T.toShuffle, T.atShuffle));
    else if (t < T.toEmpty) pos = lerp(shuffle, straighten, span(t, T.toStraighten, T.atStraighten));
    else if (t < T.home) pos = lerp(straighten, empty, span(t, T.toEmpty, T.atEmpty));
    else pos = lerp(empty, start, span(t, T.home, T.homeEnd));

    const clicks = [...p.map((c, i) => [c, tops[i]]), ...T.shuffles.map(c => [c, shuffle]), [T.straighten, straighten], [T.empty, empty]];
    for (const [c, at] of clicks) ui += kit.ripple(at.x, at.y, t - c);
    // Shift is held while adding the second to fourth cube.
    const shiftK = clamp01(Math.min((t - p[1] + 0.15) / 0.1, (p[3] + 0.2 - t) / 0.1));
    if (shiftK > 0) ui += kit.keycap(pos.x + 18, pos.y + 20, 'Shift', shiftK, p.slice(1).some(c => Math.abs(t - c) < 0.08));
    ui += kit.cursor(pos.x, pos.y, clicks.some(([c]) => t >= c && t < c + 0.1));
    stage.ui.innerHTML = ui;
  },
};
