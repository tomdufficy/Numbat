// nbAnon on the same four buildings and camera as the nbAF and nbGFA previews. The model carries the office's
// name: a text dot "ACME HQ" on B1 and the note "ACME Architects, Odense" on the ground. The user types
// "ACME, Odense" and clicks Scan: eight places are found. They untick one that isn't identifying (a standard
// "Odense kerb" layer), click Anonymise and confirm. The model's text changes to the random words and the list
// scans again, showing what is left (the kept layer, and the file path, which is report only).
//
// The window copies AnonWindow.cs (its sections, texts and the grid's columns) with the kit recreated in
// ../kit.js; places are worded as AnonScanner words them, and the words come from AnonWords.
import { palette, smooth, clamp01 } from '../stage.js';
import * as kit from '../kit.js';
import { LAYOUTS, TITLE_BAR } from './_nbAF.js';

const { C, F, K } = kit;
const SIZE = { width: 1040, height: 720 };
const TITLE = 'nbAnon – Anonymise';
const WIN_W = 632;                       // AnonWindow: 600 px content + 32
const NAMES = 'ACME, Odense';
const DISTANCE = 205;                    // further back than the other previews: less room beside this window
const WORDS = { ACME: 'Heron', Odense: 'Linden' };
const swap = s => s.replace(/ACME|Odense/g, m => WORDS[m]);

// The places nbAnon finds, in AnonScanner's order (layers, blocks, objects, text, document, views, files).
const PLACES = [
  { where: 'Layer · ACME · name', now: 'ACME' },
  { where: 'Layer · ACME::Odense kerb · name', now: 'Odense kerb', keep: true },
  { where: 'Block · ACME title block · name', now: 'ACME title block' },
  { where: 'TextDot on ACME::Massing · dot text', now: 'ACME HQ' },
  { where: 'Text on ACME::Annotation · text', now: 'ACME Architects, Odense' },
  { where: 'Document user text · Client', now: 'ACME Holdings' },
  { where: 'Named view · ACME aerial', now: 'ACME aerial' },
  { where: 'This file · path', now: 'C:\\Projects\\ACME\\Odense.3dm', reportOnly: true },
];
// After Anonymise nbAnon scans again: the kept layer (its parent now renamed) and the file path are left.
const LEFT = [
  { where: 'Layer · Heron::Odense kerb · name', now: 'Odense kerb' },
  PLACES[7],
];

// ---- timeline -----------------------------------------------------------------------------------

const T = {
  fadeIn: 0.3,
  toBox: 0.35, atBox: 0.85, box: 0.9,
  type: [1.0, 2.0],
  toScan: 2.15, atScan: 2.6, scan: 2.65, scanned: 2.75,
  // a pause to read what was found
  toTick: 3.9, atTick: 4.4, tick: 4.45,
  toApply: 5.0, atApply: 5.5, apply: 5.55, dialog: 5.65,
  // a pause to read the question
  toOk: 6.45, atOk: 6.9, ok: 6.95, applied: 7.05,
  park: 7.7, parked: 8.2,
  home: 9.7, homeEnd: 10.3,
  fadeOut: 10.3, end: 10.6,
};
const CLICKS = ['box', 'scan', 'tick', 'apply', 'ok'];

// ---- the nbAnon window (AnonWindow) ---------------------------------------------------------------

const AREAS = ['Layers', 'Blocks', 'Objects', 'Text', 'Groups', 'Document', 'Views', 'Styles', 'Materials', 'File paths'];
const GRID_H = 150, HEAD_H = 24, ROW_H = 22;

/** Lays out the window's client area. Returns its html, the click targets and its height. */
function anonWindow(s) {
  const w = WIN_W, x0 = 16, cw = 600; // section content: 12 px padding plus KitSection's 4 px inset
  let h = kit.header(w, 'nbAnon', ['more', 'help']);
  const at = {};
  let y = K.headerH + 12;
  const sectionHead = (title, count, buttons = []) => {
    h += kit.section(x0, y, title, true, count);
    let bx = x0 + cw;
    for (const [label, ic] of buttons.slice().reverse()) {
      const bw = kit.buttonWidth(label, ic);
      bx -= bw;
      h += kit.button(bx, y, bw, label, 'ghost', ic);
      bx -= K.gap;
    }
    y += K.controlH + 8;
  };
  const switchRow = (x, yy, label, on) => kit.toggle(x, yy + 6, on) + kit.textMiddle(x + 36, yy, K.controlH, label, F.body, C.text);
  const switchW = label => 28 + 8 + kit.measure(F.body, label) + 4;

  // Find
  sectionHead('Find', s.typed.includes(',') ? '2' : null);
  const scanW = kit.buttonWidth('Scan', 'pick'), boxW = cw - K.gap - scanW;
  h += kit.textbox(x0, y, boxW, s.typed, { placeholder: 'Names to find, separated by commas, e.g. ACME, Hamburg', caret: s.focused, focused: s.focused });
  at.box = { x: x0 + 60, y: y + K.controlH / 2 };
  h += kit.button(x0 + boxW + K.gap, y, scanW, 'Scan', 'secondary', 'pick', { hover: s.hover === 'scan', pressed: s.pressed === 'scan' });
  at.scan = { x: x0 + boxW + K.gap + scanW / 2, y: y + K.controlH / 2 };
  y += K.controlH + 8;
  h += switchRow(x0, y, 'Match case', false) + switchRow(x0 + switchW('Match case') + 8, y, 'Whole words only', false);
  y += K.controlH + 12;

  // Look in: ten places, five to a row, all on
  sectionHead('Look in', '10/10');
  const colW = (cw - 4 * 8) / 5;
  AREAS.forEach((a, i) => { h += switchRow(x0 + (i % 5) * (colW + 8), y + Math.floor(i / 5) * (K.controlH + 4), a, true); });
  y += 2 * K.controlH + 4 + 12;

  // Found: the grid, then the status line
  const rows = s.rows;
  sectionHead('Found', rows ? String(rows.length) : null, [['Tick all'], ['Tick none']]);
  h += kit.rect(x0, y, cw, GRID_H, { fill: '#fff', stroke: C.border, r: 2 });
  const cols = [28, 220, 176, 176];
  const colX = cols.reduce((acc, c, i) => [...acc, acc[i] + c], [x0 + 1]);
  h += kit.rect(x0 + 1, y + 1, cw - 2, HEAD_H, { fill: C.surface2 });
  ['', 'Where', 'Now', 'After'].forEach((t, i) => {
    h += kit.textMiddle(colX[i] + 6, y + 1, HEAD_H, t, F.caption, C.text2);
    if (i) h += kit.rect(colX[i], y + 5, 1, HEAD_H - 8, { fill: C.border });
  });
  h += kit.hline(x0 + 1, x0 + cw - 1, y + 1 + HEAD_H, C.border);
  (rows ?? []).forEach((r, i) => {
    const ry = y + 1 + HEAD_H + i * ROW_H;
    if (ry + ROW_H > y + GRID_H) return; // the rest scrolls inside the grid
    const after = r.reportOnly ? 'report only' : r.after;
    h += kit.checkbox(colX[0] + 8, ry + (ROW_H - 13) / 2, r.include, r.reportOnly);
    if (i === 1) at.tick = { x: colX[0] + 14, y: ry + ROW_H / 2 };
    h += kit.textMiddle(colX[1] + 6, ry, ROW_H, r.where, F.body, C.text, { maxW: cols[1] - 12 });
    h += kit.textMiddle(colX[2] + 6, ry, ROW_H, r.now, F.body, C.text, { maxW: cols[2] - 12 });
    h += kit.textMiddle(colX[3] + 6, ry, ROW_H, after, F.body, r.reportOnly ? C.text3 : C.text, { maxW: cols[3] - 12 });
    h += kit.hline(x0 + 1, x0 + cw - 1, ry + ROW_H, C.surface2);
  });
  y += GRID_H + 8;
  const editable = (rows ?? []).filter(r => !r.reportOnly), ticked = editable.filter(r => r.include).length;
  const reportOnly = (rows ?? []).length - editable.length;
  const status = !rows ? 'Type the names to find, choose where to look and click Scan.'
    : `Found in ${rows.length} place(s): ${ticked} of ${editable.length} ticked to change` +
      (reportOnly ? `, ${reportOnly} report only (file paths and snapshots: rename those yourself).` : '.');
  const [statusHtml, statusBottom] = kit.wrapped(x0, y, cw - 40, status, F.body, C.text3);
  h += statusHtml;
  y = Math.max(statusBottom, y + 2 * F.body[2]) + 12;

  // Replace with: Random word (AnonWindow's default)
  sectionHead('Replace with');
  const modes = ['Random code', 'Random word', 'My text', 'Remove'];
  const segW = Math.ceil((Math.max(...modes.map(m => kit.measure(F.label, m))) + 24) * modes.length + 4);
  h += kit.segmented(x0, y, segW, modes, 1);
  h += kit.button(x0 + segW + 8, y, kit.buttonWidth('New', 'reset'), 'New', 'ghost', 'reset');
  y += K.controlH + 8;
  h += switchRow(x0, y, 'A different one in every place', false);
  y += K.controlH + 8;
  if (rows) h += kit.text(x0, y, `"ACME" becomes "${WORDS.ACME}", "Odense" becomes "${WORDS.Odense}" everywhere.`, F.caption, C.text3);
  y += F.caption[2] + 8;

  // Divider, footer (Save report…, Anonymise N) and the copyright
  y += 8;
  h += kit.hline(0, w, y, C.border);
  y += 10;
  const reportW = kit.buttonWidth('Save report…', 'folder');
  const reportBtn = kit.button(16, y, reportW, 'Save report…', 'ghost', 'folder');
  h += rows ? reportBtn : `<div style="opacity:.45">${reportBtn}</div>`;
  const applyText = ticked ? `Anonymise ${ticked}` : 'Anonymise', applyW = kit.buttonWidth(applyText);
  const applyBtn = kit.button(w - 16 - applyW, y, applyW, applyText, 'primary', null);
  h += ticked ? applyBtn : `<div style="opacity:.45">${applyBtn}</div>`;
  at.apply = { x: w - 16 - applyW / 2, y: y + K.controlH / 2 };
  y += K.controlH + 6;
  h += kit.text(16, y, '© 2026 Tom Dufficy', F.caption, C.text3);
  y += F.caption[2] + 10;
  return { html: h, at, height: y };
}

/** The confirmation (a Windows message box): the question, then OK and Cancel. */
function confirmDialog(places) {
  const w = 440;
  const q = `Replace "ACME" with "${WORDS.ACME}", "Odense" with "${WORDS.Odense}" in ${places} place(s)?`;
  const more = 'Undo (Ctrl+Z) reverses it, except for group names, named CPlanes and the document notes: Rhino can\'t undo those. Save the report first if you may need the old names.';
  let h = kit.rect(0, 0, w, 400, { fill: '#fff' });
  h += kit.icon('question', 20, 22, '#1f6fd1', 28);
  const [a, ya] = kit.wrapped(62, 22, w - 82, q, F.body, C.text);
  const [b, yb] = kit.wrapped(62, ya + F.body[2], w - 82, more, F.body, C.text);
  const band = yb + 20;
  h += a + b + kit.rect(0, band, w, 52, { fill: '#F0F0F0' });
  const bw = 84;
  h += kit.button(w - 16 - bw, band + 12, bw, 'Cancel', 'secondary');
  h += kit.button(w - 16 - 2 * bw - 8, band + 12, bw, 'OK', 'secondary', null, { on: true });
  return { html: h, height: band + 52, w, ok: { x: w - 16 - 2 * bw - 8 + bw / 2, y: band + 12 + K.controlH / 2 } };
}

/** A soft tan glow and a widening ring behind a changed text, `age` seconds after the change. */
function highlight(p, age, life = 0.9) {
  if (age < 0 || age > life) return '';
  const k = age / life, r = 14 + 70 * (1 - (1 - k) ** 3), a = 1 - k;
  return `<div style="position:absolute;left:${p.x - r}px;top:${p.y - r * 0.55}px;width:${2 * r}px;height:${1.1 * r}px;
      border-radius:50%;border:2px solid rgba(108,75,51,${0.8 * a});background:radial-gradient(rgba(199,156,105,${0.45 * a}),transparent 70%)"></div>`;
}

// ---- the scene ----------------------------------------------------------------------------------

const layout = LAYOUTS.grid;
const volumes = layout.buildings.flatMap(b => b.volumes(layout.k.start));
let win, dlg;
const lerp = (a, b, s) => ({ x: a.x + (b.x - a.x) * s, y: a.y + (b.y - a.y) * s });
const span = (t, a, b) => smooth((t - a) / (b - a));

function stateAt(t) {
  const n = Math.round(clamp01((t - T.type[0]) / (T.type[1] - T.type[0])) * NAMES.length);
  let rows = null;
  if (t >= T.scanned) rows = PLACES.map(p => ({ ...p, after: swap(p.now), include: !(p.keep && t >= T.tick) }));
  if (t >= T.applied) rows = LEFT.map(p => ({ ...p, after: swap(p.now), include: true }));
  const hoverOf = name => t >= T['at' + name[0].toUpperCase() + name.slice(1)] - 0.1 && t < T[name] + 0.15;
  return {
    typed: t >= T.box ? NAMES.slice(0, n) : '',
    focused: t >= T.box && t < T.scan,
    rows,
    hover: hoverOf('scan') ? 'scan' : null,
    pressed: t >= T.scan && t < T.scanned ? 'scan' : null,
  };
}

export default {
  duration: T.end,
  fps: 25,
  size: SIZE,

  setup(stage) {
    const tallest = anonWindow({ typed: NAMES, rows: PLACES.map(p => ({ ...p, include: true })) });
    // nbAnon's window is twice as wide as the others: show it a little smaller, so the model keeps room.
    const scale = Math.min(0.8, (SIZE.height - 40) / (tallest.height + TITLE_BAR + 2));
    win = { scale, clientH: tallest.height, x: SIZE.width - 20 - (WIN_W + 2) * scale, y: 20 };
    win.at = p => ({ x: win.x + (1 + p.x) * scale, y: win.y + (TITLE_BAR + p.y) * scale });
    dlg = confirmDialog(6);
    dlg.x = win.x + ((WIN_W - dlg.w) / 2) * scale;
    dlg.y = win.y + 240 * scale;
    stage.shift((SIZE.width - (win.x - 10)) / 2);
  },

  update(stage, t) {
    const cam = layout.camera;
    stage.look(cam.target, cam.azimuth, cam.elevation, DISTANCE);
    const done = t >= T.applied;

    // The massing, plain, and the two texts in the model that carry the names.
    for (const v of volumes) {
      stage.block(v.r, v.y1 - v.y0, { y0: v.y0, storey: 99 });
      if (v.roof) stage.roof(v.r, v.y1, v.roof.height, v.roof.axis);
    }
    // When the names change, both texts pop: a quick swell, a glow, a ring and the accent colour, so the eye goes to
    // them; then they settle back to how Rhino shows them.
    const k = (t - T.applied) / 0.6, pop = k >= 0 && k <= 1 ? Math.sin(Math.PI * k) : 0;
    const note = done ? swap('ACME Architects, Odense') : 'ACME Architects, Odense';
    const noteAt = { x: -2, z: 22 };
    stage.groundText(note, noteAt, { x: 1, z: 0 }, 2.2 * (1 + 0.18 * pop), { ink: pop > 0 ? '#6C4B33' : '#2b2b2b', edge: '#f3f1ec' });

    const s = stateAt(t);
    const layoutNow = anonWindow(s);
    const top = volumes.filter(v => v.r.x0 === -22).at(-1);
    const dotAt = stage.project((top.r.x0 + top.r.x1) / 2, top.y1, (top.r.z0 + top.r.z1) / 2);
    const notePx = stage.project(noteAt.x, 0.1, noteAt.z);
    let ui = '';
    for (const p of [dotAt, notePx]) ui += highlight(p, t - T.applied);
    ui += `<div style="position:absolute;left:${dotAt.x}px;top:${dotAt.y}px;transform:translate(-50%,-50%) scale(${1 + 0.35 * pop});
      padding:2px 7px;border-radius:3px;background:${pop > 0 ? '#6C4B33' : '#2b2b2b'};color:#fff;font:600 12px/16px Arial, sans-serif;
      box-shadow:0 0 ${18 * pop}px ${6 * pop}px rgba(199,156,105,${0.8 * pop})">${done ? swap('ACME HQ') : 'ACME HQ'}</div>`;
    ui += `<div style="position:absolute;left:${win.x}px;top:${win.y}px;transform:scale(${win.scale});transform-origin:0 0">
      ${kit.windowFrame(0, 0, WIN_W, win.clientH, TITLE, layoutNow.html)}</div>`;
    if (t >= T.dialog && t < T.applied) {
      ui += `<div style="position:absolute;left:${dlg.x}px;top:${dlg.y}px;transform:scale(${win.scale});transform-origin:0 0">
        ${kit.windowFrame(0, 0, dlg.w, dlg.height, TITLE, dlg.html)}</div>`;
    }

    // The pointer and its clicks.
    const at = name => name === 'ok'
      ? { x: dlg.x + (1 + dlg.ok.x) * win.scale, y: dlg.y + (TITLE_BAR + dlg.ok.y) * win.scale }
      : win.at(anonWindow(stateAt(T[name] + 0.01)).at[name]);
    const pts = Object.fromEntries(CLICKS.map(c => [c, at(c)]));
    const start = { x: (win.x - 20) * 0.55, y: SIZE.height - 120 };
    const parked = { x: (win.x - 20) * 0.75, y: SIZE.height - 70 };
    let pos;
    if (t < T.toBox) pos = start;
    else if (t < T.toScan) pos = lerp(start, pts.box, span(t, T.toBox, T.atBox));
    else if (t < T.toTick) pos = lerp(pts.box, pts.scan, span(t, T.toScan, T.atScan));
    else if (t < T.toApply) pos = lerp(pts.scan, pts.tick, span(t, T.toTick, T.atTick));
    else if (t < T.toOk) pos = lerp(pts.tick, pts.apply, span(t, T.toApply, T.atApply));
    else if (t < T.park) pos = lerp(pts.apply, pts.ok, span(t, T.toOk, T.atOk));
    else if (t < T.home) pos = lerp(pts.ok, parked, span(t, T.park, T.parked));
    else pos = lerp(parked, start, span(t, T.home, T.homeEnd));
    for (const c of CLICKS) ui += kit.ripple(pts[c].x, pts[c].y, t - T[c]);
    ui += kit.cursor(pos.x, pos.y, CLICKS.some(c => t >= T[c] && t < T[c] + 0.1));

    const dim = Math.max(1 - t / T.fadeIn, clamp01((t - T.fadeOut) / (T.end - T.fadeOut)));
    if (dim > 0) ui += `<div style="position:absolute;inset:0;background:#f3f1ec;opacity:${dim}"></div>`;
    stage.ui.innerHTML = ui;
  },
};
