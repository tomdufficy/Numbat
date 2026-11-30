// nbTextureShuffle on timber siding: horizontal boards on vertical battens in front of a wall, the top rows left
// off so the battens show. Every board has its own box mapping aligned to itself (Align to Object), so every
// board shows the same piece of grain, knots and arches in the same places, which looks wrong. The user selects
// the boards and clicks Shuffle three times: each click moves each board's mapping by a new random amount, and
// the boards look like different pieces of wood. Straighten puts them back, and a click on empty space
// deselects, which is exactly where the loop starts.
import { smooth } from '../stage.js';
import * as kit from '../kit.js';
import { SELECTED, TITLE_BAR } from './_nbAF.js';
import { shuffleWindow, rand, texturedBox, woodTexture, shadows, TITLE, WIN_W } from './_textureShuffle.js';

const SIZE = { width: 1040, height: 720 };
const REPEAT = 2, REACH = 2;                // metres: the window shows 2000 mm
const CAMERA = { target: { x: 3.0, y: 1.45, z: 0 }, azimuth: 32, elevation: 9, distance: 10.8 };

// ---- the wall -----------------------------------------------------------------------------------------

const WIDTH = 6, HEIGHT = 3, BATTEN = 0.045, PITCH = 0.155, BOARD = 0.145, THICK = 0.021, ROWS = 15;
const battens = Array.from({ length: 11 }, (_, i) => {
  const c = Math.min(WIDTH - BATTEN / 2, Math.max(BATTEN / 2, i * 0.6));
  return { x0: c - BATTEN / 2, x1: c + BATTEN / 2, y0: 0, y1: HEIGHT, z0: 0, z1: BATTEN };
});
// Each row is two boards, butt-jointed over a batten; the joint moves from row to row.
const boards = Array.from({ length: ROWS }, (_, r) => {
  const y0 = 0.06 + r * PITCH, joint = [2.4, 3.6, 3.0][r % 3];
  return [[0, joint - 0.002], [joint + 0.002, WIDTH]].map(([x0, x1]) =>
    ({ x0, x1, y0, y1: y0 + BOARD, z0: BATTEN, z1: BATTEN + THICK }));
}).flat();

// ---- the story ----------------------------------------------------------------------------------------

const T = {
  drag: 0.3, dragEnd: 1.0,
  toShuffle: 1.1, atShuffle: 1.6,
  shuffles: [1.7, 2.75, 3.8],
  toStraighten: 5.0, atStraighten: 5.45, straighten: 5.5,
  toEmpty: 6.3, atEmpty: 6.75, empty: 6.8,
  home: 7.0, homeEnd: 7.6, end: 7.8,
};
function shiftAt(t, i) {
  const clicks = T.shuffles.filter(c => t >= c + 0.05).length;
  if (clicks === 0 || t >= T.straighten + 0.05) return [0, 0, 0];
  return [0, 1, 2].map(a => rand(clicks, i, a) * REACH);
}

// ---- the scene ----------------------------------------------------------------------------------------

let win, tex, from, to;
const lerp = (a, b, s) => ({ x: a.x + (b.x - a.x) * s, y: a.y + (b.y - a.y) * s });
const span = (t, a, b) => smooth((t - a) / (b - a));

export default {
  duration: T.end,
  fps: 25,
  size: SIZE,

  setup(stage) {
    const { THREE, scene } = stage;
    tex = woodTexture(THREE, { rings: 30, knots: 6, seed: 11 });
    // The fixed parts: ground, the wall behind, and the battens (plain, untreated).
    const add = (geo, color, pos) => {
      const m = new THREE.Mesh(geo, new THREE.MeshLambertMaterial({ color }));
      m.position.set(...pos);
      m.castShadow = m.receiveShadow = true;
      scene.add(m);
    };
    add(new THREE.PlaneGeometry(40, 40).rotateX(-Math.PI / 2), 0xe9e6df, [3, 0, 2]);
    add(new THREE.BoxGeometry(WIDTH + 0.6, HEIGHT + 0.2, 0.2), 0xf4f2ee, [WIDTH / 2, (HEIGHT + 0.2) / 2, -0.1]);
    for (const b of battens) add(new THREE.BoxGeometry(b.x1 - b.x0, b.y1 - b.y0, b.z1 - b.z0), 0xc9ae86, [(b.x0 + b.x1) / 2, (b.y0 + b.y1) / 2, (b.z0 + b.z1) / 2]);
    shadows(stage, { x: WIDTH / 2, y: 1.2, z: 1 }, 9, [-0.6, 0.9, 1]);

    const full = shuffleWindow({ count: boards.length, repeat: '2000', reach: '2000', object: true });
    win = { clientH: full.height, x: SIZE.width - 24 - (WIN_W + 2), y: 24 };
    win.at = p => ({ x: win.x + 1 + p.x, y: win.y + TITLE_BAR + p.y });
    stage.shift((SIZE.width - (win.x - 10)) / 2);
    stage.look(CAMERA.target, CAMERA.azimuth, CAMERA.elevation, CAMERA.distance);
    // The window selection: around the boards only (the battens and wall reach higher, so they stay out).
    const pts = boards.flatMap(b => [[b.x0, b.y0, b.z1], [b.x1, b.y0, b.z1], [b.x0, b.y1, b.z1], [b.x1, b.y1, b.z1], [b.x0, b.y0, b.z0], [b.x1, b.y1, b.z0]]
      .map(p => stage.project(...p)));
    from = { x: Math.min(...pts.map(p => p.x)) - 12, y: Math.min(...pts.map(p => p.y)) - 12 };
    to = { x: Math.max(...pts.map(p => p.x)) + 12, y: Math.max(...pts.map(p => p.y)) + 12 };
  },

  update(stage, t) {
    stage.look(CAMERA.target, CAMERA.azimuth, CAMERA.elevation, CAMERA.distance);
    const selected = t >= T.dragEnd && t < T.empty + 0.05;
    boards.forEach((b, i) => texturedBox(stage, b, tex, [REPEAT, REPEAT, REPEAT], shiftAt(t, i), { edge: selected ? SELECTED : null }));

    const hover = t >= T.atShuffle - 0.1 && t < T.shuffles.at(-1) + 0.2 ? 'shuffle'
      : t >= T.atStraighten - 0.1 && t < T.straighten + 0.2 ? 'straighten' : null;
    const layoutNow = shuffleWindow({ count: selected ? boards.length : 0, hover, repeat: '2000', reach: '2000', object: true });
    let ui = `<div style="position:absolute;left:${win.x}px;top:${win.y}px">${kit.windowFrame(0, 0, WIN_W, win.clientH, TITLE, layoutNow.html)}</div>`;

    const shuffle = win.at(layoutNow.at.shuffle), straighten = win.at(layoutNow.at.straighten);
    const empty = { x: win.x * 0.5, y: SIZE.height - 50 };
    let pos;
    if (t < T.drag) pos = from;
    else if (t < T.dragEnd) pos = lerp(from, to, span(t, T.drag, T.dragEnd));
    else if (t < T.toShuffle) pos = to;
    else if (t < T.toStraighten) pos = lerp(to, shuffle, span(t, T.toShuffle, T.atShuffle));
    else if (t < T.toEmpty) pos = lerp(shuffle, straighten, span(t, T.toStraighten, T.atStraighten));
    else if (t < T.home) pos = lerp(straighten, empty, span(t, T.toEmpty, T.atEmpty));
    else pos = lerp(empty, from, span(t, T.home, T.homeEnd));

    if (t >= T.drag && t < T.dragEnd) {
      ui += `<div style="position:absolute;left:${Math.min(from.x, pos.x)}px;top:${Math.min(from.y, pos.y)}px;
        width:${Math.abs(pos.x - from.x)}px;height:${Math.abs(pos.y - from.y)}px;border:1px solid #3c3c3c;background:rgba(60,60,60,.06)"></div>`;
    }
    const clicks = [[T.drag, from], ...T.shuffles.map(c => [c, shuffle]), [T.straighten, straighten], [T.empty, empty]];
    for (const [c, at] of clicks) ui += kit.ripple(at.x, at.y, t - c);
    ui += kit.cursor(pos.x, pos.y, clicks.some(([c]) => t >= c && t < c + 0.1));
    stage.ui.innerHTML = ui;
  },
};
