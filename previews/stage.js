// The shared look of every preview: frame, background, camera, light and drawing helpers.
// Scenes only describe what is on stage; keep styling here so all previews match.
import * as THREE from 'three';

// The default frame in CSS px. render.mjs captures it at twice this size and scales it down, for clean edges.
// A scene can ask for another size with `size: { width, height }`.
export const FRAME = { width: 1040, height: 640 };

// Numbat logo palette (CLAUDE.md) plus neutral greys for the model.
export const palette = {
  ink: 0x2d2b28,
  tan: 0xc79c69,
  cream: 0xfffbea,
  brown: 0x6c4b33,
  rust: 0xa9714b,
  background: 0xf3f1ec,
  massing: 0xfbfaf7,
  edge: 0x46464b,
};

export function createStage(canvas, ui, size = FRAME) {
  const { width: W, height: H } = size;
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, preserveDrawingBuffer: true });
  renderer.setPixelRatio(2);
  renderer.setSize(W, H);

  const scene = new THREE.Scene();
  scene.background = new THREE.Color(palette.background);

  const camera = new THREE.PerspectiveCamera(28, W / H, 1, 5000);

  scene.add(new THREE.HemisphereLight(0xffffff, 0xd8d2c6, 2.2));
  const sun = new THREE.DirectionalLight(0xffffff, 1.6);
  sun.position.set(-60, 120, 80);
  scene.add(sun);

  // Everything a scene draws per frame goes in `dynamic` and is thrown away before the next frame.
  const dynamic = new THREE.Group();
  scene.add(dynamic);
  const textures = new Map(), prisms = new Map(), materials = new Map();

  const stage = {
    THREE, scene, camera, renderer, canvas, dynamic, width: W, height: H,
    /** HTML layer over the 3D view (windows, markers, cursor), in CSS px; scenes set its innerHTML each frame. */
    ui,

    /** Moves the 3D view's centre `dx` px left, e.g. to make room for a tool window on the right. */
    shift(dx) { camera.setViewOffset(W, H, dx, 0, W, H); },

    /** Screen position (CSS px) of a model point. */
    project(x, y, z) {
      camera.updateMatrixWorld();
      const v = new THREE.Vector3(x, y, z).project(camera);
      return { x: (v.x + 1) / 2 * W, y: (1 - v.y) / 2 * H };
    },

    /** True when a model point is hidden behind a solid drawn this frame (a block), seen from the camera. */
    occluded(x, y, z) {
      const p = new THREE.Vector3(x, y, z);
      const dir = p.clone().sub(camera.position);
      const dist = dir.length();
      const ray = new THREE.Raycaster(camera.position, dir.normalize(), 0, dist - 0.05);
      const solids = dynamic.children.filter(o => o.isMesh && o.geometry.type === 'BoxGeometry');
      for (const o of solids) o.updateMatrixWorld();
      return ray.intersectObjects(solids, false).length > 0;
    },

    /** Points the camera at `target` from `azimuth` / `elevation` degrees at `distance`. */
    look(target, azimuth, elevation, distance) {
      const a = THREE.MathUtils.degToRad(azimuth);
      const e = THREE.MathUtils.degToRad(elevation);
      camera.position.set(
        target.x + distance * Math.cos(e) * Math.sin(a),
        target.y + distance * Math.sin(e),
        target.z + distance * Math.cos(e) * Math.cos(a));
      camera.lookAt(target.x, target.y, target.z);
    },

    clear() {
      for (const child of [...dynamic.children]) {
        dynamic.remove(child);
        if (!child.userData.keep) child.traverse(o => { o.geometry?.dispose(); if (!o.material?.map) o.material?.dispose(); });
      }
    },

    render() { renderer.render(scene, camera); },

    /** A flat rectangle on the ground (x/z in metres, y up) with an outline. */
    rect(r, { y = 0.02, color, opacity = 0.45, outline = color, lineOpacity = 1 } = {}) {
      const w = r.x1 - r.x0, d = r.z1 - r.z0;
      if (w <= 1e-6 || d <= 1e-6) return;
      const fill = new THREE.Mesh(
        new THREE.PlaneGeometry(w, d).rotateX(-Math.PI / 2),
        new THREE.MeshBasicMaterial({ color, transparent: true, opacity, depthWrite: false }));
      fill.position.set((r.x0 + r.x1) / 2, y, (r.z0 + r.z1) / 2);
      fill.renderOrder = Math.round(y * 100); // flat layers: the higher one draws on top, wherever the camera is
      dynamic.add(fill);
      stage.outline(r, { y: y + 0.01, color: outline, opacity: lineOpacity });
    },

    /** A closed rectangular outline on the ground. */
    outline(r, { y = 0.03, color = palette.edge, opacity = 1 } = {}) {
      const pts = [[r.x0, r.z0], [r.x1, r.z0], [r.x1, r.z1], [r.x0, r.z1], [r.x0, r.z0]]
        .map(([x, z]) => new THREE.Vector3(x, y, z));
      dynamic.add(new THREE.Line(
        new THREE.BufferGeometry().setFromPoints(pts),
        new THREE.LineBasicMaterial({ color, transparent: opacity < 1, opacity })));
    },

    /**
     * A plan multipolygon ([[[x, z], ...], holes...]) on the ground, with its outline. `through` also draws it
     * faintly over anything in front of it, so it stays visible behind buildings.
     */
    poly(mp, { y = 0.02, color, opacity = 0.45, lineOpacity = 1, through = 0 } = {}) {
      for (const polygon of mp) {
        const shape = new THREE.Shape(polygon[0].map(([x, z]) => new THREE.Vector2(x, -z)));
        for (const hole of polygon.slice(1)) shape.holes.push(new THREE.Path(hole.map(([x, z]) => new THREE.Vector2(x, -z))));
        const geo = new THREE.ShapeGeometry(shape).rotateX(-Math.PI / 2);
        const passes = [[opacity, true, Math.round(y * 100)]];
        if (through > 0) passes.push([through, false, 900]);
        for (const [o, depthTest, order] of passes) {
          const m = new THREE.Mesh(geo.clone(), new THREE.MeshBasicMaterial({ color, transparent: true, opacity: o, depthWrite: false, depthTest }));
          m.position.y = y;
          m.renderOrder = order;
          dynamic.add(m);
        }
        geo.dispose();
        for (const ring of polygon) {
          const pts = ring.map(([x, z]) => new THREE.Vector3(x, y + 0.01, z));
          const line = (o, depthTest, order) => {
            const l = new THREE.Line(new THREE.BufferGeometry().setFromPoints(pts),
              new THREE.LineBasicMaterial({ color, transparent: o < 1, opacity: o, depthTest }));
            l.renderOrder = order;
            dynamic.add(l);
          };
          line(lineOpacity, true, Math.round(y * 100) + 1);
          if (through > 0) line(Math.min(1, through * 2.5), false, 901);
        }
      }
    },

    /** A pitched roof on rectangle `r` from eaves height `y` up `height`, its ridge along `axis` ('x' or 'z'). */
    roof(r, y, height, axis, { color = palette.massing, edge = palette.edge, map = null } = {}) {
      const top = y + height, mx = (r.x0 + r.x1) / 2, mz = (r.z0 + r.z1) / 2;
      const v = axis === 'x'
        ? [[r.x0, y, r.z0], [r.x1, y, r.z0], [r.x1, y, r.z1], [r.x0, y, r.z1], [r.x0, top, mz], [r.x1, top, mz]]
        : [[r.x0, y, r.z0], [r.x0, y, r.z1], [r.x1, y, r.z1], [r.x1, y, r.z0], [mx, top, r.z0], [mx, top, r.z1]];
      // two slopes, two gables, and the underside
      const faces = axis === 'x'
        ? [[0, 4, 5], [0, 5, 1], [3, 2, 5], [3, 5, 4], [0, 3, 4], [1, 5, 2], [0, 1, 2], [0, 2, 3]]
        : [[0, 4, 5], [0, 5, 1], [3, 2, 5], [3, 5, 4], [0, 3, 4], [1, 5, 2], [0, 1, 2], [0, 2, 3]];
      const pos = faces.flatMap(f => f.flatMap(i => v[i]));
      const geo = new THREE.BufferGeometry();
      geo.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
      geo.computeVertexNormals();
      if (map) boxMap(geo, [0, 0, 0], map);
      const mesh = new THREE.Mesh(geo, new THREE.MeshLambertMaterial({ color: map ? 0xffffff : color, map: map?.texture ?? null,
        side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 }));
      dynamic.add(mesh);
      dynamic.add(new THREE.LineSegments(new THREE.EdgesGeometry(geo, 20), new THREE.LineBasicMaterial({ color: edge })));
    },

    /** A flat strip on the ground from a to b ({x, z}), `width` metres wide: a line that keeps its weight. */
    strip(a, b, width, { y = 0.1, color = 0xffffff, opacity = 1 } = {}) {
      const dx = b.x - a.x, dz = b.z - a.z, len = Math.hypot(dx, dz);
      if (len < 1e-6) return;
      const m = new THREE.Mesh(new THREE.PlaneGeometry(len, width).rotateX(-Math.PI / 2),
        new THREE.MeshBasicMaterial({ color, transparent: true, opacity, depthWrite: false }));
      m.position.set((a.x + b.x) / 2, y, (a.z + b.z) / 2);
      m.rotation.y = -Math.atan2(dz, dx);
      m.renderOrder = Math.round(y * 100);
      dynamic.add(m);
    },

    /**
     * Text lying flat on the ground, centred on {x, z}, `height` metres tall, reading along `dir` ({x, z}).
     * White with a thin dark edge, like nbAF's depth labels.
     */
    groundText(s, at, dir, height, { y = 0.12, ink = '#ffffff', edge = '#282828' } = {}) {
      let tex = textures.get(s);
      if (!tex) {
        const px = 96, c = document.createElement('canvas'), g = c.getContext('2d');
        g.font = `${px}px Arial`;
        c.width = Math.ceil(g.measureText(s).width + px * 0.4);
        c.height = Math.ceil(px * 1.3);
        g.font = `${px}px Arial`;
        g.textAlign = 'center'; g.textBaseline = 'middle';
        g.lineWidth = px * 0.14; g.strokeStyle = edge; g.lineJoin = 'round';
        g.strokeText(s, c.width / 2, c.height / 2);
        g.fillStyle = ink; g.fillText(s, c.width / 2, c.height / 2);
        tex = new THREE.CanvasTexture(c);
        tex.anisotropy = 8;
        tex.userData.aspect = c.width / c.height;
        textures.set(s, tex);
      }
      const h = height * 1.3, w = h * tex.userData.aspect;
      const m = new THREE.Mesh(new THREE.PlaneGeometry(w, h),
        new THREE.MeshBasicMaterial({ map: tex, transparent: true, depthWrite: false }));
      // Lay the text in plan: its x along dir, its up to the left of dir (seen from above), facing the sky.
      const xAxis = new THREE.Vector3(dir.x, 0, dir.z).normalize();
      const up = new THREE.Vector3(0, 1, 0);
      const yAxis = new THREE.Vector3().crossVectors(up, xAxis);
      m.quaternion.setFromRotationMatrix(new THREE.Matrix4().makeBasis(xAxis, yAxis, up));
      m.position.set(at.x, y, at.z);
      m.renderOrder = Math.round(y * 100);
      dynamic.add(m);
    },

    /**
     * A volume with any plan outline (`pts`, [[x, z], ...]) from `y0` to `y1`. Geometry and materials are cached
     * by `key` and colour, so hundreds of volumes can be drawn every frame.
     */
    prism(key, pts, y0, y1, { color = palette.massing, edge = palette.edge } = {}) {
      let g = prisms.get(key);
      if (!g) {
        const shape = new THREE.Shape(pts.map(([x, z]) => new THREE.Vector2(x, -z)));
        const body = new THREE.ExtrudeGeometry(shape, { depth: y1 - y0, bevelEnabled: false }).rotateX(-Math.PI / 2);
        g = { body, edges: new THREE.EdgesGeometry(body, 1) };
        prisms.set(key, g);
      }
      const mat = (kind, c) => {
        const k = `${kind}:${c}`;
        if (!materials.has(k)) materials.set(k, kind === 'body'
          ? new THREE.MeshLambertMaterial({ color: c, polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 })
          : new THREE.LineBasicMaterial({ color: c }));
        return materials.get(k);
      };
      const mesh = new THREE.Mesh(g.body, mat('body', color));
      const lines = new THREE.LineSegments(g.edges, mat('edge', edge));
      for (const o of [mesh, lines]) { o.position.y = y0; o.userData.keep = true; dynamic.add(o); }
    },

    /** A massing block on footprint `r` from `y0`, `height` high, with storey lines every `storey`. */
    block(r, height, { y0 = 0, storey = 3, color = palette.massing, edge = palette.edge, map = null } = {}) {
      if (height <= 1e-6) return;
      const w = r.x1 - r.x0, d = r.z1 - r.z0;
      const geo = new THREE.BoxGeometry(w, height, d);
      if (map) boxMap(geo, [(r.x0 + r.x1) / 2, y0 + height / 2, (r.z0 + r.z1) / 2], map);
      const mesh = new THREE.Mesh(geo, new THREE.MeshLambertMaterial({ color: map ? 0xffffff : color, map: map?.texture ?? null,
        polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 }));
      mesh.position.set((r.x0 + r.x1) / 2, y0 + height / 2, (r.z0 + r.z1) / 2);
      dynamic.add(mesh);
      const edges = new THREE.LineSegments(new THREE.EdgesGeometry(geo), new THREE.LineBasicMaterial({ color: edge }));
      edges.position.copy(mesh.position);
      dynamic.add(edges);
      for (let y = storey; y < height - 0.05; y += storey) {
        stage.outline(r, { y: y0 + y, color: edge, opacity: edge === palette.edge ? 0.35 : 0.8 });
      }
    },
  };
  return stage;
}

/**
 * Box mapping, as Rhino's: each face takes the texture projected along its main axis, in world units.
 * `map`: { texture, size: [x, y, z] repeat in metres, shift: [x, y, z] in metres }. `origin` places the geometry's
 * local coordinates in the world.
 */
export function boxMap(geo, origin, { size, shift }) {
  const p = geo.attributes.position, n = geo.attributes.normal, uv = new Float32Array(p.count * 2);
  for (let i = 0; i < p.count; i++) {
    const x = (p.getX(i) + origin[0] - shift[0]) / size[0];
    const y = (p.getY(i) + origin[1] - shift[1]) / size[1];
    const z = (p.getZ(i) + origin[2] - shift[2]) / size[2];
    const ax = Math.abs(n.getX(i)), ay = Math.abs(n.getY(i)), az = Math.abs(n.getZ(i));
    const [u, v] = ax >= ay && ax >= az ? [-Math.sign(n.getX(i)) * z, y] : az >= ay ? [Math.sign(n.getZ(i)) * x, y] : [x, z];
    uv[2 * i] = u; uv[2 * i + 1] = v;
  }
  geo.setAttribute('uv', new THREE.BufferAttribute(uv, 2));
}

// ---- small helpers for scenes ----------------------------------------------------------

export const clamp01 = v => Math.min(1, Math.max(0, v));
export const smooth = v => { v = clamp01(v); return v * v * (3 - 2 * v); };

/** Intersection of two axis-aligned rectangles, or null. */
export function intersect(a, b) {
  const r = { x0: Math.max(a.x0, b.x0), x1: Math.min(a.x1, b.x1), z0: Math.max(a.z0, b.z0), z1: Math.min(a.z1, b.z1) };
  return r.x1 - r.x0 > 1e-6 && r.z1 - r.z0 > 1e-6 ? r : null;
}
