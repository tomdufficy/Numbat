// Renders the still thumbnails of nbHandrail's style picker (thumbs.html, models in scenes/_handrailModels.js)
// in a headless Edge, as render.mjs does, to
//   src/Numbat/Numbat/Commands/Modelling/NumbatHandrail/Thumbnails/hr-<style>-<light|dark>.png
// plus a contact sheet of all of them on the picker's tile colours, for checking: previews/.frames/thumbs/sheet.png
//
//   npm run thumbs
import { mkdir, writeFile } from 'node:fs/promises';
import { join, resolve, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright-core';
import { startServer } from './server.mjs';

const root = dirname(fileURLToPath(import.meta.url));
const out = resolve(root, '..', 'src', 'Numbat', 'Numbat', 'Commands', 'Modelling', 'NumbatHandrail', 'Thumbnails');
const sheetDir = join(root, '.frames', 'thumbs');

const server = await startServer(root);
const browser = await chromium.launch({ channel: 'msedge', args: ['--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
try {
  await mkdir(out, { recursive: true });
  await mkdir(sheetDir, { recursive: true });

  // The PNGs: the page renders each one and hands it back as a data URL.
  const page = await open(`${server.base}/thumbs.html?capture`);
  const styles = await page.evaluate(() => window.thumbStyles);
  for (const style of styles) for (const theme of ['light', 'dark']) {
    const url = await page.evaluate(([s, t]) => window.thumb(s, t), [style, theme]);
    const name = `hr-${style}-${theme}.png`;
    await writeFile(join(out, name), Buffer.from(url.split(',')[1], 'base64'));
    console.log(`wrote ${name}`);
  }
  await page.close();

  // The contact sheet.
  const sheet = await open(`${server.base}/thumbs.html`);
  await sheet.screenshot({ path: join(sheetDir, 'sheet.png'), fullPage: true });
  await sheet.close();
  console.log('wrote previews/.frames/thumbs/sheet.png');
} finally {
  await browser.close();
  server.close();
}

async function open(url) {
  const page = await browser.newPage({ viewport: { width: 2200, height: 900 }, deviceScaleFactor: 1 });
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  page.on('console', m => m.type() === 'error' && errors.push(m.text()));
  await page.goto(url);
  await page.waitForFunction(() => window.ready, null, { timeout: 30000 }).catch(() => errors.push('page did not load'));
  if (errors.length) throw new Error(errors.join('; '));
  return page;
}
