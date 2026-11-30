// Abstandsflächen for the nbAF previews, from stacked box volumes, following the rules in docs/nbAF.md closely
// enough to look right (not nbAF's solver):
// - each wall gets depth 0.4 H (at least 2.5 m), H from the ground to the top of that wall;
// - a pitched roof (under 70°) adds a third of its height to its eaves walls; a gable wall counts up to the
//   ridge, so its area is deepest in the middle and follows the gable;
// - wall parts touching another volume of the same building (an L's inner joint) are not walls;
// - a building's areas are joined and clipped to outside its own footprint, so a set-back storey's area starts
//   at the outer wall below.
// Plan coordinates are [x, z] in metres (x east, z south). Polygons use polygon-clipping's multipolygon format.
import pc from 'polygon-clipping';

const FACTOR = 0.4, MIN = 2.5, EPS = 1e-6;

/** A volume: { r: { x0, x1, z0, z1 }, y0, y1, roof?: { axis: 'x' | 'z', height } } (ridge runs along axis). */
const SIDES = [
  { key: '+x', n: [1, 0], at: r => r.x1, along: 'z' },
  { key: '-x', n: [-1, 0], at: r => r.x0, along: 'z' },
  { key: '+z', n: [0, 1], at: r => r.z1, along: 'x' },
  { key: '-z', n: [0, -1], at: r => r.z0, along: 'x' },
];
const range = (r, axis) => axis === 'x' ? [r.x0, r.x1] : [r.z0, r.z1];
const depth = h => Math.max(FACTOR * h, MIN);

/** Subtracts the intervals in `cuts` from [a, b]. */
function subtract([a, b], cuts) {
  let parts = [[a, b]];
  for (const [c, d] of cuts) {
    parts = parts.flatMap(([p, q]) => {
      if (d <= p + EPS || c >= q - EPS) return [[p, q]];
      const out = [];
      if (c > p + EPS) out.push([p, c]);
      if (d < q - EPS) out.push([d, q]);
      return out;
    });
  }
  return parts;
}

/** Signed area of a plan ring (open, [[x, z], ...]); its sign gives the winding. */
function signedArea(pts) {
  let s = 0;
  for (let i = 0; i < pts.length; i++) {
    const [x0, z0] = pts[i], [x1, z1] = pts[(i + 1) % pts.length];
    s += x0 * z1 - x1 * z0;
  }
  return s / 2;
}

/**
 * The walls of a building: each part of a side that faces outside, with its height profile. A volume is either
 * a box ({ r, y0, y1, roof? }) or any plan outline ({ pts: [[x, z], ...], y0, y1 }, flat roof). For outlines every
 * edge is a wall: the parts of their areas over the building's own footprint are cut off afterwards anyway.
 */
export function walls(volumes) {
  const out = [];
  for (const v of volumes) {
    if (v.pts) {
      const ccw = signedArea(v.pts) > 0;
      v.pts.forEach((a, i) => {
        const b = v.pts[(i + 1) % v.pts.length], dx = b[0] - a[0], dz = b[1] - a[1], len = Math.hypot(dx, dz);
        if (len < 0.05) return;
        // Outward is to the right of the edge for a positive (x right, z down: clockwise on screen) winding.
        const n = ccw ? [dz / len, -dx / len] : [-dz / len, dx / len];
        out.push({ volume: v, a, b, n, height: () => v.y1, edge: true });
      });
      continue;
    }
    for (const s of SIDES) {
      const pos = s.at(v.r), full = range(v.r, s.along);
      // Parts covered by a touching volume of the same building on the outward side, at the same height.
      const cuts = volumes.filter(u => u !== v && u.y0 < v.y1 - EPS && u.y1 > v.y0 + EPS
        && Math.abs((s.n[0] + s.n[1] > 0 ? (s.along === 'z' ? u.r.x0 : u.r.z0) : (s.along === 'z' ? u.r.x1 : u.r.z1)) - pos) < EPS)
        .map(u => range(u.r, s.along));
      for (const [a, b] of subtract(full, cuts)) {
        // Height along the wall: flat, eaves (+ a third of the roof) or gable (up to the ridge in the middle).
        let height = () => v.y1;
        if (v.roof) {
          const eaves = v.roof.axis === s.along;
          if (eaves) height = () => v.y1 + v.roof.height / 3;
          else {
            const [f0, f1] = full, mid = (f0 + f1) / 2, half = (f1 - f0) / 2;
            height = t => v.y1 + v.roof.height * (1 - Math.abs(t - mid) / half);
          }
        }
        out.push({ volume: v, side: s, pos, a, b, height });
      }
    }
  }
  return out;
}

/** The plan polygon in front of one wall. */
function wallArea(w) {
  if (w.edge) {
    const d = depth(w.height()), [a, b] = [w.a, w.b], n = w.n;
    return [snapRing([a, b, [b[0] + n[0] * d, b[1] + n[1] * d], [a[0] + n[0] * d, a[1] + n[1] * d], a])];
  }
  const n = w.side.n, ts = [w.a];
  if (w.volume.roof && w.volume.roof.axis !== w.side.along) {
    const [f0, f1] = range(w.volume.r, w.side.along), mid = (f0 + f1) / 2;
    if (mid > w.a + EPS && mid < w.b - EPS) ts.push(mid);
  }
  ts.push(w.b);
  const pt = (t, d) => w.side.along === 'z' ? [w.pos + n[0] * d, t] : [t, w.pos + n[1] * d];
  const ring = [...ts.map(t => pt(t, 0)), ...ts.slice().reverse().map(t => pt(t, depth(w.height(t))))];
  ring.push(ring[0]);
  return [ring];
}

const rectPoly = r => [[[r.x0, r.z0], [r.x1, r.z0], [r.x1, r.z1], [r.x0, r.z1], [r.x0, r.z0]]];
// Outlines are rounded to the millimetre: plenty for a preview, and it keeps the polygon booleans robust.
const snap = v => Math.round(v * 1000) / 1000;
function snapRing(ring) { return ring.map(([x, z]) => [snap(x), snap(z)]); }
const outline = v => v.pts ? [snapRing([...v.pts, v.pts[0]])] : rectPoly(v.r);

// polygon-clipping can fail on near-degenerate input (the demo site keeps sub-millimetre slivers on purpose).
// Then fall back to folding the operands in one at a time, skipping any that fails.
function safe(op, ...operands) {
  try { return pc[op](...operands); } catch {
    return operands.slice(1).reduce((acc, x) => { try { return pc[op](acc, x); } catch { return acc; } }, operands[0]);
  }
}

/** A building's footprint and its Abstandsflächen (both multipolygons), and its walls. */
export function building(volumes) {
  const ws = walls(volumes);
  const footprint = safe('union', ...volumes.map(outline));
  const areas = safe('difference', safe('union', ...ws.map(wallArea)), footprint);
  const pts = [...areas, ...footprint].flatMap(poly => poly[0]);
  const bb = [Math.min(...pts.map(p => p[0])), Math.min(...pts.map(p => p[1])), Math.max(...pts.map(p => p[0])), Math.max(...pts.map(p => p[1]))];
  return { walls: ws, footprint, areas, bb };
}

/** Area of a multipolygon (outer rings minus holes). */
export function area(mp) {
  const ring = r => {
    let s = 0;
    for (let i = 0; i < r.length - 1; i++) s += r[i][0] * r[i + 1][1] - r[i + 1][0] * r[i][1];
    return s / 2;
  };
  return mp.reduce((sum, poly) => sum + Math.abs(ring(poly[0])) - poly.slice(1).reduce((h, r) => h + Math.abs(ring(r)), 0), 0);
}

/** Centre of the largest polygon's outer ring (area-weighted), for a marker. */
export function centre(mp) {
  let best = null, bestA = -1;
  for (const poly of mp) { const a = area([poly]); if (a > bestA) { bestA = a; best = poly[0]; } }
  let cx = 0, cz = 0, a2 = 0;
  for (let i = 0; i < best.length - 1; i++) {
    const [x0, z0] = best[i], [x1, z1] = best[i + 1], c = x0 * z1 - x1 * z0;
    a2 += c; cx += (x0 + x1) * c; cz += (z0 + z1) * c;
  }
  return Math.abs(a2) < EPS ? { x: best[0][0], z: best[0][1] } : { x: cx / (3 * a2), z: cz / (3 * a2) };
}

/**
 * Clashes between every pair of buildings: their areas overlapping, or one's area reaching into the other's
 * footprint. Numbered in building order, as nbAF renumbers on every update.
 */
export function clashes(bs, minArea = 0.05) {
  const list = [];
  for (let i = 0; i < bs.length; i++) {
    for (let j = i + 1; j < bs.length; j++) {
      const A = bs[i], B = bs[j];
      if (A.bb && B.bb && (A.bb[0] > B.bb[2] || B.bb[0] > A.bb[2] || A.bb[1] > B.bb[3] || B.bb[1] > A.bb[3])) continue;
      const region = safe('union',
        safe('intersection', A.areas, B.areas), safe('intersection', A.areas, B.footprint), safe('intersection', B.areas, A.footprint));
      const a = area(region);
      if (a > minArea) list.push({ a: i, b: j, region, area: a, text: `Overlap ${A.name}/${B.name}` });
    }
  }
  return list.map((c, k) => ({ ...c, n: k + 1 }));
}
