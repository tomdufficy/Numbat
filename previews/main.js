// Loads one scene (?scene=nbAF) onto the shared stage. Opened normally it plays in a loop;
// with &capture it waits for render.mjs to step it frame by frame through window.preview and screenshot the frame.
import { createStage, FRAME } from './stage.js';

const params = new URLSearchParams(location.search);
const name = params.get('scene') || 'nbAF';
const scene = (await import(`./scenes/${name}.js`)).default;
const size = scene.size ?? FRAME;

for (const el of [document.getElementById('frame'), document.getElementById('ui')]) {
  el.style.width = `${size.width}px`;
  el.style.height = `${size.height}px`;
}
const stage = createStage(document.getElementById('c'), document.getElementById('ui'), size);
await scene.setup(stage);
await document.fonts.ready;

function draw(t) {
  stage.clear();
  scene.update(stage, t);
  stage.render();
}

window.preview = { duration: scene.duration, fps: scene.fps ?? 25, size, frame: draw };

if (!params.has('capture')) {
  const start = performance.now();
  const tick = () => {
    draw(((performance.now() - start) / 1000) % scene.duration);
    requestAnimationFrame(tick);
  };
  tick();
}
