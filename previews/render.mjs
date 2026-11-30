// Renders every scene in scenes/ (files starting with _ are shared code, not scenes) (or the ones named on the command line) to assets/demos/<scene>.webp
// for the README and <scene>.gif for Food4Rhino, in a headless browser. Needs Node, Microsoft Edge and ffmpeg.
//
//   npm run render            all scenes
//   npm run render -- nbAF    one scene
//   npm run serve             play the scenes in a browser at the printed address
import { createServer } from 'node:http';
import { readFile, readdir, mkdir, rm, writeFile } from 'node:fs/promises';
import { extname, join, resolve, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { spawnSync } from 'node:child_process';
import { chromium } from 'playwright-core';

const root = dirname(fileURLToPath(import.meta.url));
const out = resolve(root, '..', 'assets', 'demos');
const GIF_FPS = 20;

const types = { '.html': 'text/html', '.js': 'text/javascript', '.mjs': 'text/javascript', '.txt': 'text/plain' };
const server = createServer(async (req, res) => {
  const path = decodeURIComponent(new URL(req.url, 'http://x').pathname);
  // /site/ serves nbAFDemo's site file from the plugin source, so previews use the same geometry as the demos.
  const site = resolve(root, '..', 'src', 'Numbat', 'Numbat', 'Commands', 'Analysis', 'NumbatAf');
  const file = path.startsWith('/site/') ? resolve(site, '.' + path.slice(5))
    : resolve(root, '.' + (path === '/' ? '/index.html' : path));
  if (!file.startsWith(root) && !file.startsWith(site)) { res.writeHead(403).end(); return; }
  try {
    const body = await readFile(file);
    res.writeHead(200, { 'content-type': types[extname(file)] ?? 'application/octet-stream' }).end(body);
  } catch { res.writeHead(404).end(); }
});
await new Promise(r => server.listen(0, '127.0.0.1', r));
const base = `http://127.0.0.1:${server.address().port}`;

const args = process.argv.slice(2);
if (args.includes('--serve')) {
  const all = (await readdir(join(root, 'scenes'))).filter(f => !f.startsWith('_')).map(f => f.replace(/\.js$/, ''));
  console.log(all.map(s => `${base}/?scene=${s}`).join('\n'));
  console.log('Ctrl+C to stop.');
} else {
  const scenes = args.length ? args
    : (await readdir(join(root, 'scenes'))).filter(f => f.endsWith('.js') && !f.startsWith('_')).map(f => f.replace(/\.js$/, ''));
  const browser = await chromium.launch({ channel: 'msedge', args: ['--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  try {
    await mkdir(out, { recursive: true });
    for (const scene of scenes) await renderScene(browser, scene);
  } finally {
    await browser.close();
    server.close();
  }
}

async function renderScene(browser, scene) {
  // Frames are captured at twice the scene's size (CSS px) and scaled back down, for clean edges.
  const page = await browser.newPage({ viewport: { width: 1040, height: 640 }, deviceScaleFactor: 2 });
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  page.on('console', m => m.type() === 'error' && errors.push(m.text()));
  await page.goto(`${base}/?scene=${scene}&capture`);
  await page.waitForFunction(() => window.preview, null, { timeout: 15000 }).catch(() => errors.push('scene did not load'));
  if (errors.length) throw new Error(`${scene}: ${errors.join('; ')}`);

  const { duration, fps, size } = await page.evaluate(() =>
    ({ duration: window.preview.duration, fps: window.preview.fps, size: window.preview.size }));
  await page.setViewportSize(size);
  const frames = Math.round(duration * fps);
  const dir = join(root, '.frames', scene);
  await mkdir(dir, { recursive: true });
  for (const f of await readdir(dir)) await rm(join(dir, f), { force: true });

  const started = Date.now();
  for (let i = 0; i < frames; i++) {
    await page.evaluate(t => window.preview.frame(t), i / fps);
    await page.screenshot({ path: join(dir, `${String(i).padStart(4, '0')}.png`), clip: { x: 0, y: 0, ...size } });
  }
  await page.close();
  console.log(`${scene}: ${frames} frames in ${((Date.now() - started) / 1000).toFixed(1)} s`);

  const input = ['-y', '-hide_banner', '-loglevel', 'error', '-framerate', String(fps), '-i', join(dir, '%04d.png')];
  const scale = `scale=${size.width}:-2:flags=lanczos`;
  ffmpeg([...input, '-vf', scale, '-c:v', 'libwebp_anim', '-quality', '80', '-compression_level', '6',
    '-loop', '0', join(out, `${scene}.webp`)]);
  ffmpeg([...input, '-vf',
    `fps=${GIF_FPS},${scale},split[a][b];[a]palettegen=stats_mode=diff:max_colors=128[p];[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle`,
    '-loop', '0', join(out, `${scene}.gif`)]);
  console.log(`${scene}: wrote assets/demos/${scene}.webp and .gif`);
}

function ffmpeg(args) {
  const r = spawnSync('ffmpeg', args, { stdio: 'inherit' });
  if (r.status !== 0) throw new Error(`ffmpeg failed (${r.status})`);
}
