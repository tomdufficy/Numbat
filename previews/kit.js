// Numbat's UI kit (src/Numbat/Numbat/UI) recreated in HTML for the previews: the light palette from Kit.cs,
// the type scale from KitFonts.cs, the parts from KitPaint.cs and the icons from KitIcons.cs. Every function
// takes design px (Kit.Scale 1) and returns an HTML string of absolutely positioned elements, so a window can be
// laid out with the same coordinates as its C# view. Keep it free of tool-specific code, like the real kit.

export const C = {
  bg: '#EBEBEA', surface: '#FAFAFA', surface2: '#F1F1F0', border: '#DADAD8', outline: '#8A8A87',
  text: '#1A1A1A', text2: '#545454', text3: '#6A6A6A',
  accent: '#6C4B33', accentWeak: '#F3EBDF', onAccent: '#FFFFFF',
  ok: '#15803D', warn: '#8A5A06', err: '#C2410C',
};

export const K = { controlH: 28, headerH: 44, pad: 12, gap: 8, radiusControl: 4, radiusCard: 6, iconSize: 16, labelColumn: 96 };

const FAMILY = "Inter, 'Segoe UI', sans-serif"; // single quotes: it goes inside style="…" attributes
// size px, weight, line height (what Eto's MeasureString("Hg") gives for Segoe UI)
export const F = {
  title: [15, 600, 20], section: [11, 600, 15], label: [12, 500, 16],
  body: [12, 400, 16], caption: [11, 400, 15], stat: [22, 600, 29], badge: [11, 600, 15],
};

const ctx = document.createElement('canvas').getContext('2d');
export function measure(font, text) {
  ctx.font = `${font[1]} ${font[0]}px ${FAMILY}`;
  return ctx.measureText(text ?? '').width;
}
const esc = s => String(s ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;');
const box = (x, y, w, h) => `left:${x}px;top:${y}px;width:${w}px;height:${h}px;`;
const fontCss = f => `font:${f[1]} ${f[0]}px/${f[2]}px ${FAMILY};`;

export function rect(x, y, w, h, { fill = 'transparent', stroke = null, sw = 1, r = 0 } = {}) {
  const border = stroke ? `box-shadow:inset 0 0 0 ${sw}px ${stroke};` : '';
  return `<div style="position:absolute;${box(x, y, w, h)}background:${fill};border-radius:${r}px;${border}"></div>`;
}
export const hline = (x1, x2, y, color) => rect(x1, y, x2 - x1, 1, { fill: color });

/** Text with its top at y (Eto's DrawText). */
export function text(x, y, s, font, color, { maxW = null } = {}) {
  const clip = maxW ? `width:${maxW}px;overflow:hidden;text-overflow:ellipsis;` : '';
  return `<div style="position:absolute;left:${x}px;top:${y}px;white-space:nowrap;${clip}${fontCss(font)}color:${color}">${esc(s)}</div>`;
}
/** Text centred vertically in a band (KitPaint.TextMiddle). */
export const textMiddle = (x, top, h, s, font, color, opts) => text(x, top + (h - font[2]) / 2, s, font, color, opts);
export const textRight = (right, y, s, font, color) => text(right - measure(font, s), y, s, font, color);

// ---- icons (16 × 16 design px, 1.5 px round strokes) ------------------------------------

const ICONS = {
  pick: '<circle cx="8" cy="8" r="4.5"/><path d="M8 1.5V4.5M8 11.5V14.5M1.5 8H4.5M11.5 8H14.5"/>',
  eye: '<path d="M1.5 8.5Q8 1.5 14.5 8.5M1.5 8.5Q8 15.5 14.5 8.5"/><circle cx="8" cy="8.5" r="2.2"/><path d="M4.75 5.9L3.6 4M8 5V2.8M11.25 5.9L12.4 4"/>',
  help: '<circle cx="8" cy="8" r="6.25"/><path d="M6.1 6.6A1.9 1.9 0 1 1 9.34 7.94L8.3 8.6M8.1 8.8L8 9.5"/><circle cx="8" cy="11.6" r="0.8" class="dot"/>',
  warning: '<path d="M8 2L14.5 13.5H1.5Z M8 6.5V9.5"/><circle cx="8" cy="11.6" r="0.8" class="dot"/>',
  info: '<circle cx="8" cy="8" r="6.25"/><path d="M8 7.5V11"/><circle cx="8" cy="5.1" r="0.8" class="dot"/>',
  more: '<circle cx="3.5" cy="8" r="1.1" class="dot"/><circle cx="8" cy="8" r="1.1" class="dot"/><circle cx="12.5" cy="8" r="1.1" class="dot"/>',
  plus: '<path d="M8 4V12M4 8H12"/>',
  minus: '<path d="M4 8H12"/>',
  chevronDown: '<path d="M4.5 6.5L8 10L11.5 6.5"/>',
  chevronRight: '<path d="M6.5 4.5L10 8L6.5 11.5"/>',
  layer: '<path d="M8 2L1.5 5.5L8 9L14.5 5.5Z M1.5 10.5L8 14L14.5 10.5"/>',
  check: '<path d="M3.5 8.5L6.5 11.5L12.5 4.5"/>',
  pie: '<circle cx="8" cy="8" r="6"/><path d="M8 8V2A6 6 0 0 1 13.64 10.05Z" class="dot"/>',
  bars: '<path d="M2.5 4H13.5M2.5 8H9.5M2.5 12H11.5"/>',
  reset: '<path d="M4.46 4.46A5 5 0 1 1 3 8M3 2.5V5.5H6"/>',
  folder: '<path d="M1.5 4V12.5H14.5V5.5H7.5L6 4Z"/>',
  question: '<circle cx="8" cy="8" r="6.25"/><path d="M6.1 6.6A1.9 1.9 0 1 1 9.34 7.94L8.3 8.6M8.1 8.8L8 9.5"/><circle cx="8" cy="11.6" r="0.8" class="dot"/>',
};
export function icon(name, x, y, color, size = 16) {
  return `<svg style="position:absolute;left:${x}px;top:${y}px" width="${size}" height="${size}" viewBox="0 0 16 16"
    fill="none" stroke="${color}" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">
    <style>.dot{fill:${color};stroke:none}</style>${ICONS[name]}</svg>`;
}

// ---- parts (KitPaint) -----------------------------------------------------------------------

export function buttonWidth(label, ic = null) {
  if (!label) return K.controlH;
  return Math.ceil(24 + measure(F.label, label) + (ic ? K.iconSize + 6 : 0));
}

/** kind: primary | secondary | ghost. state: { hover, pressed, on } */
export function button(x, y, w, label, kind, ic = null, state = {}) {
  let fill, border, ink;
  if (kind === 'primary') { fill = border = C.accent; ink = C.onAccent; }
  else if (kind === 'ghost') {
    fill = state.pressed ? C.border : state.hover ? C.surface2 : 'transparent';
    border = null; ink = state.hover || state.pressed ? C.text : C.text2;
  } else { fill = state.pressed ? C.border : state.hover ? C.surface2 : C.surface; border = C.outline; ink = C.text; }
  if (state.on && kind !== 'primary') { fill = C.accentWeak; border = C.accent; ink = C.accent; }
  let html = rect(x, y, w, K.controlH, { fill, stroke: border, r: K.radiusControl });
  const contentW = label ? buttonWidth(label, ic) - 24 : K.iconSize;
  let cx = x + (w - contentW) / 2;
  if (ic) { html += icon(ic, cx, y + (K.controlH - 16) / 2, ink); cx += K.iconSize + 6; }
  if (label) html += textMiddle(cx, y, K.controlH, label, F.label, ink);
  return html;
}

export function badge(x, midY, s) {
  const w = measure(F.badge, s) + 12;
  return rect(x, midY - 9, w, 18, { fill: C.accentWeak, r: 8 }) + textMiddle(x + 6, midY - 9, 18, s, F.badge, C.accent);
}

/** Window header band (KitPaint.Header) with icon buttons from the right. */
export function header(w, title, icons) {
  let html = rect(0, 0, w, K.headerH, { fill: C.surface }) + hline(0, w, K.headerH - 1, C.border);
  html += textMiddle(K.pad, 0, K.headerH - 1, title, F.title, C.text);
  icons.forEach((ic, i) => {
    const bx = w - 6 - K.controlH - i * (K.controlH + 2);
    html += button(bx, (K.headerH - 1 - K.controlH) / 2, K.controlH, null, 'ghost', ic);
  });
  return html;
}

/** Summary tile (KitPaint.Tile). */
export function tile(x, y, w, h, caption, value, sub = null, { big = false, subColor = C.text3 } = {}) {
  const vf = big ? F.stat : F.title;
  let html = rect(x, y, w, h, { fill: C.surface2, r: K.radiusControl });
  html += text(x + 8, y + 8, caption, F.caption, C.text3);
  const vy = y + 8 + F.caption[2] + 2;
  html += text(x + 8, vy, value, vf, C.text);
  if (sub) html += text(x + 8, vy + vf[2] + 1, sub, F.caption, subColor);
  return html;
}
export const tileHeight = (big, withSub) => 8 + F.caption[2] + 2 + (big ? F.stat : F.title)[2] + (withSub ? F.caption[2] + 1 : 0) + 8;

/** Collapsible section heading (KitPaint.SectionToggle). */
export function section(x, y, title, open, count = null) {
  const t = title.toUpperCase();
  let html = icon(open ? 'chevronDown' : 'chevronRight', x, y + (K.controlH - 16) / 2, C.text2);
  const tx = x + K.iconSize + 4;
  html += textMiddle(tx, y, K.controlH, t, F.section, C.text2).replace('white-space', 'letter-spacing:0.02em;white-space');
  if (count) html += badge(tx + measure(F.section, t) + 6, y + K.controlH / 2, count);
  return html;
}

/** On/off switch, 28 × 16 (KitPaint.Switch). */
export function toggle(x, y, on) {
  return rect(x, y, 28, 16, { fill: on ? C.accent : C.outline, r: 8 })
    + `<div style="position:absolute;left:${on ? x + 14 : x + 2}px;top:${y + 2}px;width:12px;height:12px;border-radius:6px;background:#fff"></div>`;
}

/** Wrapped body text from y; returns [html, bottom]. */
export function wrapped(x, y, w, s, font, color) {
  const words = s.split(' '), lines = [];
  let line = '';
  for (const word of words) {
    const next = line ? `${line} ${word}` : word;
    if (line && measure(font, next) > w) { lines.push(line); line = word; } else line = next;
  }
  lines.push(line);
  return [lines.map((l, i) => text(x, y + i * font[2], l, font, color)).join(''), y + lines.length * font[2]];
}

/** Segmented control (KitPaint.Segmented): equal segments, the selected one raised. */
export function segmented(x, y, w, options, selected) {
  let h = rect(x, y, w, K.controlH, { fill: C.surface2, stroke: C.border, r: 5 });
  const sw = (w - 4 - 2 * (options.length - 1)) / options.length;
  options.forEach((o, i) => {
    const sx = x + 2 + i * (sw + 2);
    if (i === selected) h += rect(sx, y + 2, sw, K.controlH - 4, { fill: C.surface, stroke: C.outline, r: 3 });
    const tw = measure(F.label, o);
    h += textMiddle(sx + (sw - tw) / 2, y + 2, K.controlH - 4, o, F.label, i === selected ? C.text : C.text2);
  });
  return h;
}

/** A native text box: white, outlined, with its text (or a grey placeholder) and an optional caret. */
export function textbox(x, y, w, value, { placeholder = '', caret = false, focused = false } = {}) {
  let h = rect(x, y, w, K.controlH, { fill: '#fff', stroke: focused ? C.accent : C.outline, r: 3 });
  const shown = value || placeholder;
  h += textMiddle(x + 7, y, K.controlH, shown, F.body, value ? C.text : C.text3, { maxW: w - 14 });
  if (caret) h += rect(x + 7 + (value ? measure(F.body, value) : 0) + 1, y + 6, 1, K.controlH - 12, { fill: C.text });
  return h;
}

/**
 * A native number box (Eto NumericStepper on Windows), `h` high: white, outlined, the value on the left and the
 * up/down arrows on the right. `pressed`: 'up' | 'down' shows that arrow held.
 */
export function stepper(x, y, w, value, { h = 20, pressed = null } = {}) {
  const aw = 15, ax = x + w - aw - 1, half = (h - 2) / 2;
  let s = rect(x, y, w, h, { fill: '#fff', stroke: C.outline, r: 2 });
  s += textMiddle(x + 5, y, h, value, F.body, C.text, { maxW: w - aw - 10 });
  s += rect(ax - 1, y + 1, 1, h - 2, { fill: C.border });
  for (const [dir, top] of [['up', y + 1], ['down', y + 1 + half]]) {
    if (pressed === dir) s += rect(ax, top, aw, half, { fill: C.border });
    const mid = top + half / 2, cx = ax + aw / 2;
    const d = dir === 'up' ? `M${cx - 3} ${mid + 1.5}L${cx} ${mid - 1.5}L${cx + 3} ${mid + 1.5}Z` : `M${cx - 3} ${mid - 1.5}L${cx} ${mid + 1.5}L${cx + 3} ${mid - 1.5}Z`;
    s += `<svg style="position:absolute;left:0;top:0;overflow:visible" width="1" height="1"><path d="${d}" fill="${C.text2}"/></svg>`;
  }
  return s;
}

/** A grid tick box, 13 px. */
export function checkbox(x, y, on, disabled = false) {
  if (disabled) return '';
  return rect(x, y, 13, 13, { fill: '#fff', stroke: C.outline, r: 2 }) + (on ? icon('check', x - 1.5, y - 1.5, C.text, 16) : '');
}

/** Thin bar on a track (KitPaint.Bar): 4 px high, rounded, filled to `fraction`. */
export function bar(x, y, w, fraction, fill, h = 4) {
  const f = Math.max(0, Math.min(1, fraction)) * w;
  return rect(x, y, w, h, { fill: C.border, r: h / 2 }) + (f > 0.5 ? rect(x, y, Math.max(f, h), h, { fill, r: h / 2 }) : '');
}

/** Status box (KitPaint.Callout): icon and wrapped text on surface-2. Returns [html, height]. kind: info | warning */
export function callout(x, y, w, kind, s) {
  const tx = x + 10 + 16 + 8;
  const [body, bottom] = wrapped(tx, y + 8, x + w - 10 - tx, s, F.body, C.text);
  const h = 8 + Math.max(16, bottom - (y + 8)) + 8;
  return [rect(x, y, w, h, { fill: C.surface2, stroke: C.border, r: K.radiusControl })
    + icon(kind === 'warning' ? 'warning' : 'info', x + 10, y + 9, kind === 'warning' ? C.warn : C.text3) + body, h];
}
export function calloutHeight(w, s) {
  const words = s.split(' ');
  let lines = 1, line = '';
  for (const word of words) {
    const next = line ? `${line} ${word}` : word;
    if (line && measure(F.body, next) > w - 10 - 16 - 8 - 10) { lines++; line = word; } else line = next;
  }
  return 8 + Math.max(16, lines * F.body[2]) + 8;
}

/** Footer status line (KitPaint.StatusLine): coloured dot plus words. */
export function statusLine(x, y, dot, s) {
  return `<div style="position:absolute;left:${x}px;top:${y + (F.caption[2] - 6) / 2}px;width:6px;height:6px;border-radius:3px;background:${dot}"></div>`
    + text(x + 12, y, s, F.caption, C.text3);
}

/** Numbered marker, as in nbAF's viewport and clash list. */
export function marker(x, y, n, fill) {
  const w = Math.max(20, measure(F.caption, String(n)) + 10);
  return rect(x, y, w, 18, { fill, r: 9 })
    + `<div style="position:absolute;${box(x, y, w, 18)}${fontCss(F.caption)}color:#fff;display:flex;align-items:center;justify-content:center">${n}</div>`;
}

/** Numbat's title-bar mark (KitMark): logo-brown rounded square with a white "nb". */
export function mark(x, y, size = 16) {
  return `<div style="position:absolute;${box(x, y, size, size)}background:${C.accent};border-radius:${size * 0.22}px;
    color:#fff;font:600 ${size * 0.5}px/${size}px ${FAMILY};text-align:center;letter-spacing:-0.02em">nb</div>`;
}

/**
 * A floating Windows 11 window around a kit view: title bar with Numbat's mark and the title, then the client
 * area (`body`, laid out in design px from 0, 0) clipped to its height.
 */
export function windowFrame(x, y, w, h, title, body) {
  const tb = 31;
  const glyph = (cx, d) => `<svg style="position:absolute;left:${cx}px;top:${(tb - 10) / 2}px" width="10" height="10" viewBox="0 0 10 10"
    fill="none" stroke="${C.text}" stroke-width="1">${d}</svg>`;
  return `<div style="position:absolute;${box(x, y, w + 2, h + tb + 2)}border-radius:8px;overflow:hidden;
      background:${C.surface};box-shadow:0 0 0 1px rgba(0,0,0,.18),0 12px 32px rgba(0,0,0,.18),0 2px 6px rgba(0,0,0,.08)">
    <div style="position:absolute;${box(0, 0, w + 2, tb)}background:#F3F3F3">
      ${mark(10, (tb - 16) / 2)}
      ${text(34, (tb - 16) / 2, title, [12, 400, 16], C.text, { maxW: w + 2 - 138 - 34 - 8 })}
      ${glyph(w + 2 - 138 + 18, '<path d="M0 5.5H10"/>')}
      ${glyph(w + 2 - 92 + 18, '<rect x="0.5" y="0.5" width="9" height="9" rx="1"/>')}
      ${glyph(w + 2 - 46 + 18, '<path d="M0.5 0.5L9.5 9.5M9.5 0.5L0.5 9.5"/>')}
    </div>
    <div style="position:absolute;${box(1, tb, w, h)}overflow:hidden">${body}</div>
  </div>`;
}

/** A click: a ring that grows and fades from x, y over `life` seconds; `age` is seconds since the click. */
export function ripple(x, y, age, life = 0.45) {
  if (age < 0 || age > life) return '';
  const k = age / life, r = 5 + 19 * (1 - (1 - k) * (1 - k));
  return `<div style="position:absolute;left:${x - r}px;top:${y - r}px;width:${2 * r}px;height:${2 * r}px;border-radius:50%;
    box-sizing:border-box;border:2px solid rgba(108,75,51,${0.9 * (1 - k)});background:rgba(199,156,105,${0.35 * (1 - k)})"></div>`;
}

/** A key being pressed (e.g. "Delete"), drawn as a keycap at x, y; `k` fades it. */
export function keycap(x, y, label, k = 1, pressed = false) {
  if (k <= 0) return '';
  return `<div style="position:absolute;left:${x}px;top:${y + (pressed ? 1 : 0)}px;opacity:${k};padding:3px 9px;border-radius:5px;
    background:#fff;border:1px solid #b9b9b6;box-shadow:0 ${pressed ? 1 : 2}px 0 #b9b9b6,0 3px 8px rgba(0,0,0,.12);
    font:600 12px/16px 'Segoe UI', sans-serif;color:${C.text}">${label}</div>`;
}

/** The mouse pointer (a plain arrow), tip at x, y. */
export function cursor(x, y, pressed = false) {
  const s = pressed ? 0.92 : 1;
  return `<svg style="position:absolute;left:${x}px;top:${y}px;transform:scale(${s});transform-origin:0 0;
      filter:drop-shadow(0 1px 1.5px rgba(0,0,0,.35))" width="14" height="21" viewBox="0 0 14 21">
    <path d="M1 1V16.5L4.8 12.9L7.4 19.2L10 18.1L7.5 11.9H12.6Z" fill="#fff" stroke="#000" stroke-width="1.1" stroke-linejoin="round"/></svg>`;
}
