// The small static server render.mjs and thumbs.mjs load their pages from: previews/ at /, plus a few folders of the
// plugin source, so previews use the same data as the plugin: the demo site (DemoSite.txt) at /site/ and
// nbHandrail's style thumbnails at /handrail/.
import { createServer } from 'node:http';
import { readFile } from 'node:fs/promises';
import { extname, resolve } from 'node:path';

const types = {
  '.html': 'text/html', '.js': 'text/javascript', '.mjs': 'text/javascript', '.txt': 'text/plain', '.png': 'image/png',
};

/** Serves `root` on a free local port; resolves to { base, close }. */
export async function startServer(root) {
  const commands = resolve(root, '..', 'src', 'Numbat', 'Numbat', 'Commands');
  const mounts = {
    '/site/': resolve(commands, 'Demo'),
    '/handrail/': resolve(commands, 'Modelling', 'NumbatHandrail', 'Thumbnails'),
  };
  const server = createServer(async (req, res) => {
    const path = decodeURIComponent(new URL(req.url, 'http://x').pathname);
    const mount = Object.keys(mounts).find(m => path.startsWith(m));
    const dir = mount ? mounts[mount] : root;
    const file = mount ? resolve(dir, '.' + path.slice(mount.length - 1))
      : resolve(root, '.' + (path === '/' ? '/index.html' : path));
    if (!file.startsWith(dir)) { res.writeHead(403).end(); return; }
    try {
      const body = await readFile(file);
      res.writeHead(200, { 'content-type': types[extname(file)] ?? 'application/octet-stream' }).end(body);
    } catch { res.writeHead(404).end(); }
  });
  await new Promise(r => server.listen(0, '127.0.0.1', r));
  return { base: `http://127.0.0.1:${server.address().port}`, close: () => server.close() };
}
