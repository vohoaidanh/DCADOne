// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// dcad's own command icons (CR-27, D-112): drawn for an electrical CAD app, in colour, on a 24 × 24 grid. Each icon is
// a list of layers; a layer is SVG path data with a fill and / or a stroke ROLE, never a colour - the app's theme gives
// each role its colour (Styles/ShellTheme.axaml: ShIcon<Role>Brush), so the icons follow light / dark and change in
// one place. gen-app-ribbon.mjs turns this file into src/Dcad.App/Controls/IconData.g.cs; `node dcad-icons.mjs` writes a
// preview sheet (docs/ui/assets/dcad-icons.html).
//
// Roles: ink (the text colour), paper (a sheet), white, blue (wires, navigation), green (add, create, connect),
// orange (edit, change), red (delete, error), yellow (highlight, lock, folder), purple (library, parts),
// teal (devices). A layer may set o (opacity) - ink at o 0.14 is the soft fill of a device body - and dash.
//
// The visual language: a device is a soft box with pins; a wire is a blue line between pins; a page is a paper sheet
// with a blue title strip; a badge in the bottom-right corner says what happens (green +, red ×, orange pencil, ...).

import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

// ---- primitives (path data) ----
const n = v => +v.toFixed(2);
export const rect = (x, y, w, h, r = 0) => r
  ? `M${n(x + r)} ${n(y)}H${n(x + w - r)}A${r} ${r} 0 0 1 ${n(x + w)} ${n(y + r)}V${n(y + h - r)}A${r} ${r} 0 0 1 ${n(x + w - r)} ${n(y + h)}H${n(x + r)}A${r} ${r} 0 0 1 ${n(x)} ${n(y + h - r)}V${n(y + r)}A${r} ${r} 0 0 1 ${n(x + r)} ${n(y)}Z`
  : `M${n(x)} ${n(y)}H${n(x + w)}V${n(y + h)}H${n(x)}Z`;
export const circle = (cx, cy, r) => `M${n(cx - r)} ${n(cy)}A${r} ${r} 0 1 0 ${n(cx + r)} ${n(cy)}A${r} ${r} 0 1 0 ${n(cx - r)} ${n(cy)}Z`;
export const ellipse = (cx, cy, rx, ry) => `M${n(cx - rx)} ${n(cy)}A${rx} ${ry} 0 1 0 ${n(cx + rx)} ${n(cy)}A${rx} ${ry} 0 1 0 ${n(cx - rx)} ${n(cy)}Z`;
export const line = (...p) => 'M' + chunk(p).map(([x, y]) => `${n(x)} ${n(y)}`).join('L');
export const poly = (...p) => line(...p) + 'Z';
const chunk = a => a.reduce((r, v, i) => (i % 2 ? r[r.length - 1].push(v) : r.push([v]), r), []);

// ---- layers ----
const F = (d, fill, o) => ({ d, fill, ...(o !== undefined && { o }) });
const S = (d, stroke = 'ink', w = 1.5, extra = {}) => ({ d, stroke, w, ...extra });
const FS = (d, fill, stroke = 'ink', w = 1.5, extra = {}) => ({ d, fill, stroke, w, ...extra });
const soft = d => F(d, 'ink', 0.14);

// ---- shared pieces ----
const page = (x = 4, y = 2, w = 16, h = 20) => [
  FS(`M${x} ${y}H${x + w - 4}L${x + w} ${y + 4}V${y + h}H${x}Z`, 'paper'),
  S(`M${x + w - 4} ${y}V${y + 4}H${x + w}`, 'ink', 1.2),
];
const titleStrip = (x = 4, y = 2, w = 16, h = 20) => [F(rect(x + 0.75, y + h - 4.5, w - 1.5, 3.75), 'blue')];
const device = (x = 6, y = 5, w = 12, h = 14) => [
  FS(rect(x, y, w, h, 1.2), 'paper'), soft(rect(x, y, w, h, 1.2)),
  S(line(x - 3, y + h * 0.32, x, y + h * 0.32)), S(line(x - 3, y + h * 0.68, x, y + h * 0.68)),
  S(line(x + w, y + h * 0.32, x + w + 3, y + h * 0.32)), S(line(x + w, y + h * 0.68, x + w + 3, y + h * 0.68)),
  F(rect(x + 0.75, y + 0.75, w - 1.5, 3), 'teal'),
];
const chip = (x = 6, y = 6, s = 12, fill = 'purple') => [
  ...[0.25, 0.5, 0.75].flatMap(t => [
    S(line(x + s * t, y - 2.5, x + s * t, y)), S(line(x + s * t, y + s, x + s * t, y + s + 2.5)),
    S(line(x - 2.5, y + s * t, x, y + s * t)), S(line(x + s, y + s * t, x + s + 2.5, y + s * t)),
  ]),
  FS(rect(x, y, s, s, 1.5), fill), F(circle(x + 2.6, y + 2.6, 1), 'white'),
];
const contact = (x = 12, c = 'blue') => [ // an IEC normally open contact: the CAD symbol
  S(line(x, 2, x, 8)), S(line(x, 16, x, 22)), S(line(x, 16, x + 3.5, 16), 'ink', 1.5),
  S(line(x, 8, x + 5.5, 15.5), c, 2.2, { cap: 'round' }), F(circle(x, 8, 1.3), 'ink'),
];
const wirePath = (d, w = 2.2) => S(d, 'blue', w, { cap: 'round', join: 'round' });
const pin = (x, y) => FS(circle(x, y, 1.9), 'paper', 'ink', 1.4);
const pinsWire = () => [wirePath(line(5, 6, 12, 6, 12, 18, 19, 18)), pin(5, 6), pin(19, 18)];
const sheetLines = (x, ys, x2) => ys.map(y => S(line(x, y, x2, y), 'ink', 1.2));
const arrowHead = (x, y, dir, c = 'blue', s = 3) => {
  const d = { r: [-1, 0], l: [1, 0], u: [0, 1], d: [0, -1] }[dir];
  const [bx, by] = [x + d[0] * s, y + d[1] * s];
  const [px, py] = [-d[1] * s * 0.8, d[0] * s * 0.8];
  return F(poly(x, y, bx + px, by + py, bx - px, by - py), c);
};
const book = (x, y, w, h, fill) => [FS(rect(x, y, w, h, 0.8), fill), S(line(x + 1.2, y + 2.2, x + w - 1.2, y + 2.2), 'white', 1), S(line(x + 1.2, y + h - 2.2, x + w - 1.2, y + h - 2.2), 'white', 1)];
const folder = (x = 2, y = 5, w = 20, h = 15) => [
  FS(`M${x} ${y + 1}A1 1 0 0 1 ${x + 1} ${y}H${x + 7}L${x + 9} ${y + 2}H${x + w - 1}A1 1 0 0 1 ${x + w} ${y + 3}V${y + h - 1}A1 1 0 0 1 ${x + w - 1} ${y + h}H${x + 1}A1 1 0 0 1 ${x} ${y + h - 1}Z`, 'yellow'),
  S(line(x, y + 5, x + w, y + 5), 'ink', 1.2),
];
const table = (x = 3, y = 4, w = 18, h = 16, head = 'blue') => [
  FS(rect(x, y, w, h, 1.2), 'paper'), F(rect(x + 0.75, y + 0.75, w - 1.5, 3.5), head),
  ...[y + 8, y + 12].map(yy => S(line(x, yy, x + w, yy), 'ink', 1)), S(line(x + w * 0.38, y + 4.25, x + w * 0.38, y + h), 'ink', 1),
];
const magnifier = (cx = 10, cy = 10, r = 5.5) => [
  F(circle(cx, cy, r), 'blue', 0.22), S(circle(cx, cy, r), 'ink', 2), S(line(cx + r * 0.72, cy + r * 0.72, 21, 21), 'ink', 3, { cap: 'round' }),
];
const brackets = (c = 'blue') => [
  S(line(3, 8, 3, 3, 8, 3), c, 2), S(line(16, 3, 21, 3, 21, 8), c, 2), S(line(21, 16, 21, 21, 16, 21), c, 2), S(line(8, 21, 3, 21, 3, 16), c, 2),
];
const gear = (cx, cy, r, fill = 'ink') => { // 8 flat teeth, the way a settings gear is drawn in CAD tools
  const pts = [], deg = Math.PI / 180, ro = r * 1.3;
  for (let k = 0; k < 8; k++) {
    const c = k * 45 * deg;
    for (const [a, rr] of [[-22.5 + 6, r], [-11, ro], [11, ro], [22.5 - 6, r]]) pts.push(cx + Math.cos(c + a * deg) * rr, cy + Math.sin(c + a * deg) * rr);
  }
  return [FS(poly(...pts), fill, 'ink', 1), F(circle(cx, cy, r * 0.42), 'paper')];
};

// ---- badges (bottom-right) ----
const disc = c => FS(circle(18, 18, 5), c, 'white', 1.2);
const badge = {
  add: () => [disc('green'), S(line(18, 15.2, 18, 20.8), 'white', 1.8), S(line(15.2, 18, 20.8, 18), 'white', 1.8)],
  del: () => [disc('red'), S(line(16, 16, 20, 20), 'white', 1.8), S(line(20, 16, 16, 20), 'white', 1.8)],
  edit: () => [FS('M13.5 22.5L14.3 19.2L20.6 12.9L23.1 15.4L16.8 21.7Z', 'orange', 'ink', 1.1), S(line(19.6, 13.9, 22.1, 16.4), 'ink', 1)],
  sync: () => [disc('blue'), S('M15.6 17.2A2.6 2.6 0 0 1 20 16.1', 'white', 1.4), S('M20.4 18.8A2.6 2.6 0 0 1 16 19.9', 'white', 1.4), F(poly(20.9, 14.9, 21, 17.2, 18.9, 16.6), 'white'), F(poly(15.1, 21.1, 15, 18.8, 17.1, 19.4), 'white')],
  up: (c = 'purple') => [disc(c), S(line(18, 21, 18, 15.6), 'white', 1.8), F(poly(15.5, 17.4, 18, 14.6, 20.5, 17.4), 'white')],
  down: (c = 'blue') => [disc(c), S(line(18, 15, 18, 20.4), 'white', 1.8), F(poly(15.5, 18.6, 18, 21.4, 20.5, 18.6), 'white')],
  right: (c = 'green') => [disc(c), S(line(15, 18, 20.4, 18), 'white', 1.8), F(poly(18.6, 15.5, 21.4, 18, 18.6, 20.5), 'white')],
  info: () => [disc('blue'), F(circle(18, 15.6, 0.95), 'white'), S(line(18, 17.4, 18, 20.8), 'white', 1.8)],
  check: () => [disc('green'), S(line(15.6, 18.2, 17.4, 20, 20.6, 16.4), 'white', 1.6)],
  again: () => [disc('green'), S('M15.4 18A2.6 2.6 0 1 0 16.4 15.9', 'white', 1.5), F(poly(14.6, 14.6, 17.4, 15, 15.9, 17.3), 'white')],
  renumber: () => [disc('orange'), S(line(16.3, 15.6, 17.8, 14.8, 17.8, 21), 'white', 1.5), S(line(19.6, 18, 21, 18), 'white', 1.3)],
  cursor: () => [FS('M14 13L14 22.5L16.4 20.2L18.1 23.4L19.7 22.6L18.1 19.5L21.4 19.4Z', 'blue', 'white', 1)],
  question: () => [disc('orange'), S('M16.3 16.6A1.8 1.8 0 1 1 18.6 18.2Q18 18.6 18 19.3', 'white', 1.4), F(circle(18, 21, 0.8), 'white')],
};
const smallPage = (x, y) => [FS(`M${x} ${y}H${x + 6}L${x + 8} ${y + 2}V${y + 10}H${x}Z`, 'paper', 'ink', 1.2), F(rect(x + 0.6, y + 7.4, 6.8, 2), 'blue')];

// ---- the icons ----
export const ICONS = {
  // clipboard and editing
  'paste': [FS(rect(4, 4, 16, 18, 2), 'orange'), FS(rect(7.5, 8, 9, 11, 0.8), 'paper', 'ink', 1.2), ...sheetLines(9.5, [11.5, 14, 16.5], 14.5), FS(rect(8.5, 2.5, 7, 3.5, 1), 'ink')],
  'cut': [S(line(8.5, 15.2, 16.5, 3), 'ink', 1.8), S(line(15.5, 15.2, 7.5, 3), 'ink', 1.8), FS(circle(7, 18, 3), 'paper', 'red', 2), FS(circle(17, 18, 3), 'paper', 'red', 2)],
  'copy': [FS(rect(3.5, 2.5, 11, 14, 1), 'paper'), soft(rect(3.5, 2.5, 11, 14, 1)), FS(rect(9.5, 7.5, 11, 14, 1), 'paper', 'blue', 1.6), ...sheetLines(12, [11.5, 14.5, 17.5], 18)],
  'duplicate': [FS(rect(4, 3, 10, 10, 1.2), 'paper'), soft(rect(4, 3, 10, 10, 1.2)), FS(rect(9, 8, 10, 10, 1.2), 'paper'), soft(rect(9, 8, 10, 10, 1.2)), F(rect(9.75, 8.75, 8.5, 2.6), 'teal'), ...badge.add()],
  'select': [FS('M6 2.5L6 19.5L10.2 15.6L13.3 21.8L16 20.5L13 14.4L18.8 14.2Z', 'blue', 'ink', 1.3)],
  'select-all': [S(rect(3, 3, 18, 18, 1), 'blue', 1.8, { dash: [2.2, 1.8] }), soft(rect(6.5, 7, 6, 5, 0.8)), S(rect(6.5, 7, 6, 5, 0.8), 'ink', 1.2), soft(circle(15.5, 15.5, 2.6)), S(circle(15.5, 15.5, 2.6), 'ink', 1.2)],
  'select-same': [FS(rect(2.5, 4, 8, 7, 1), 'paper', 'blue', 2), FS(rect(13.5, 4, 8, 7, 1), 'paper', 'blue', 2), FS(rect(8, 14, 8, 7, 1), 'paper', 'ink', 1.3), soft(rect(8, 14, 8, 7, 1))],
  'filter': [FS('M3 4H21L14.2 12.4V18.6L9.8 20.8V12.4Z', 'yellow', 'ink', 1.4)],
  'move': [S(line(12, 3.5, 12, 20.5), 'blue', 2), S(line(3.5, 12, 20.5, 12), 'blue', 2), arrowHead(12, 2, 'u'), arrowHead(12, 22, 'd'), arrowHead(2, 12, 'l'), arrowHead(22, 12, 'r'), FS(rect(9.5, 9.5, 5, 5, 0.8), 'paper', 'ink', 1.2)],
  'rotate': [FS(rect(3.5, 10, 10, 10.5, 1), 'paper'), soft(rect(3.5, 10, 10, 10.5, 1)), S('M8 6.2A9 9 0 0 1 19.3 15', 'blue', 2.2, { cap: 'round' }), arrowHead(19.6, 18.6, 'd', 'blue', 3.2)],
  'mirror': [S(line(12, 2, 12, 22), 'ink', 1.3, { dash: [2, 1.6] }), FS(poly(10, 5, 10, 19, 2.5, 19), 'blue', 'ink', 1.2), S(poly(14, 5, 14, 19, 21.5, 19), 'ink', 1.4)],
  'align': [S(line(4, 2.5, 4, 21.5), 'ink', 2), FS(rect(6.5, 5.5, 13.5, 4.5, 1), 'blue', 'ink', 1.1), FS(rect(6.5, 14, 8.5, 4.5, 1), 'teal', 'ink', 1.1)],
  'delete': [S(line(5, 5, 19, 19), 'red', 3.4, { cap: 'round' }), S(line(19, 5, 5, 19), 'red', 3.4, { cap: 'round' })],
  'properties': [FS(rect(4, 2.5, 16, 19, 1.5), 'paper'), F(rect(4.75, 3.25, 14.5, 3.5), 'blue'), ...[10, 14, 18].flatMap(y => [F(rect(6.5, y - 1, 2, 2, 0.4), 'teal'), S(line(10.5, y, 17.5, y), 'ink', 1.2)])],
  'match-properties': [FS(rect(4, 2.5, 15, 6.5, 1.2), 'yellow'), S(line(19, 5.8, 21, 5.8, 21, 11, 12, 11, 12, 13.5), 'ink', 1.6), FS(rect(10.5, 13.5, 3, 8.5, 1), 'orange', 'ink', 1.2)],
  'find': [...magnifier()],
  'quick-insert': [F(circle(9.5, 9.5, 5.5), 'blue', 0.22), S(circle(9.5, 9.5, 5.5), 'ink', 2), S(line(13.5, 13.5, 15, 15), 'ink', 3, { cap: 'round' }), ...badge.add()],
  'lock': [S('M8 11V7.5A4 4 0 0 1 16 7.5V11', 'ink', 2), FS(rect(5, 10.5, 14, 11, 1.8), 'yellow', 'ink', 1.4), F(circle(12, 15, 1.5), 'ink'), S(line(12, 15.5, 12, 18.2), 'ink', 1.6)],
  'measure': [FS('M2.5 15.5L15.5 2.5L21.5 8.5L8.5 21.5Z', 'yellow', 'ink', 1.3), S(line(6.5, 13.5, 8.3, 15.3), 'ink', 1.2), S(line(9.5, 10.5, 11.3, 12.3), 'ink', 1.2), S(line(12.5, 7.5, 14.3, 9.3), 'ink', 1.2), S(line(8, 12, 9, 13), 'ink', 1), S(line(11, 9, 12, 10), 'ink', 1)],
  'grid-snap': [...[6, 12, 18].flatMap(x => [6, 12, 18].map(y => F(circle(x, y, 1.1), 'ink', 0.55))), S(line(12, 3, 12, 21), 'blue', 1.4), S(line(3, 12, 21, 12), 'blue', 1.4), FS(circle(12, 12, 2.6), 'paper', 'blue', 2)],
  'object-snap': [S(line(2, 12, 7, 12), 'ink', 1.6), S(line(17, 12, 22, 12), 'blue', 2.2, { cap: 'round' }), FS(circle(12, 12, 2.2), 'ink'), S(rect(6.5, 6.5, 11, 11), 'green', 2)],
  'ortho': [wirePath(line(4.5, 4, 4.5, 19.5, 20, 19.5), 2.4), S(rect(4.5, 14, 5.5, 5.5), 'ink', 1.2), pin(4.5, 4), pin(20, 19.5)],
  'grid': [FS(rect(3, 3, 18, 18, 1), 'paper', 'ink', 1.4), ...[7.5, 12, 16.5].flatMap(v => [S(line(v, 3, v, 21), 'blue', 0.9, { o: 0.8 }), S(line(3, v, 21, v), 'blue', 0.9, { o: 0.8 })])],

  // insert
  'place-device': [...device(), ...badge.cursor()],
  'new-device': [...device(4, 3, 12, 13), ...badge.add()],
  'place-again': [...device(4, 3, 12, 13), ...badge.again()],
  'part': [...chip()],
  'symbol': [FS(rect(2.5, 2.5, 19, 19, 2.5), 'paper', 'ink', 1.2), soft(rect(2.5, 2.5, 19, 19, 2.5)), S(line(10, 3.5, 10, 8.5), 'ink', 1.8), S(line(10, 15.5, 10, 20.5), 'ink', 1.8), S(line(10, 15.5, 14, 15.5), 'ink', 1.8), S(line(10, 8.5, 16, 15.5), 'blue', 2.6, { cap: 'round' }), F(circle(10, 8.5, 1.5), 'ink')],
  'library': [...book(3, 6, 4.5, 15, 'purple'), ...book(8, 4, 4.5, 17, 'teal'), FS('M13.8 7.2L17.9 6.1L21.6 19.7L17.5 20.8Z', 'blue'), S(line(2, 21.5, 22, 21.5), 'ink', 1.4)],
  'wire': [...pinsWire()],
  'splice': [wirePath(line(2.5, 6.5, 10, 12)), wirePath(line(2.5, 17.5, 10, 12)), wirePath(line(10, 12, 21.5, 12)), FS(circle(10, 12, 3.2), 'ink', 'white', 1)],
  'ground': [S(line(12, 2.5, 12, 11), 'ink', 1.8), S(line(4.5, 11, 19.5, 11), 'green', 2.6, { cap: 'round' }), S(line(7.5, 15.2, 16.5, 15.2), 'yellow', 2.6, { cap: 'round' }), S(line(10.2, 19.4, 13.8, 19.4), 'green', 2.6, { cap: 'round' })],
  'off-sheet': [wirePath(line(2, 12, 10, 12)), FS('M10 7H17.5L21.5 12L17.5 17H10Z', 'paper', 'blue', 1.8), S(line(12.5, 10.3, 16.5, 10.3), 'ink', 1.1), S(line(12.5, 13.7, 15.5, 13.7), 'ink', 1.1)],
  'signal-label': [wirePath(line(2, 17, 22, 17)), S(line(7, 11, 7, 17), 'ink', 1.2), FS('M5 3.5H15.5L19 7.25L15.5 11H5Z', 'yellow', 'ink', 1.3), S(line(7.5, 7.25, 13.5, 7.25), 'ink', 1.2)],
  'text': [F(rect(4.5, 3, 15, 3.2, 0.6), 'ink'), F(rect(10.4, 3, 3.2, 15, 0.6), 'ink'), S(line(4, 21, 20, 21), 'blue', 2.2, { cap: 'round' })],
  'line': [S(line(4.5, 19.5, 19.5, 4.5), 'ink', 2), FS(rect(2.5, 17.5, 4, 4), 'blue', 'white', 0.8), FS(rect(17.5, 2.5, 4, 4), 'blue', 'white', 0.8)],
  'rectangle': [soft(rect(4, 6, 16, 12)), S(rect(4, 6, 16, 12), 'ink', 1.8), ...[[4, 6], [20, 6], [4, 18], [20, 18]].map(([x, y]) => FS(rect(x - 1.8, y - 1.8, 3.6, 3.6), 'blue', 'white', 0.8))],
  'ellipse': [soft(ellipse(12, 12, 9, 6.5)), S(ellipse(12, 12, 9, 6.5), 'ink', 1.8), ...[[3, 12], [21, 12], [12, 5.5], [12, 18.5]].map(([x, y]) => FS(rect(x - 1.8, y - 1.8, 3.6, 3.6), 'blue', 'white', 0.8))],
  'polyline': [S(line(3.5, 19, 8.5, 7.5, 14.5, 15, 20.5, 4.5), 'ink', 2), ...[[3.5, 19], [8.5, 7.5], [14.5, 15], [20.5, 4.5]].map(([x, y]) => FS(rect(x - 1.8, y - 1.8, 3.6, 3.6), 'blue', 'white', 0.8))],
  'image': [FS(rect(2.5, 4.5, 19, 15, 1.5), 'paper'), FS('M4.5 17.5L9.5 11L13.3 15L15.6 12.8L19.5 17.5Z', 'green', 'ink', 1), F(circle(16.5, 8.6, 1.9), 'yellow')],
  'new-page': [...page(3, 1.5, 15, 19), ...titleStrip(3, 1.5, 15, 19), ...badge.add()],

  // wires
  'continue-off-sheet': [wirePath(line(2, 10, 7, 10)), FS('M7 5.5H13.5L17 10L13.5 14.5H7Z', 'paper', 'blue', 1.6), ...badge.right()],
  'pick-pin': [...[5.5, 11.5, 17.5].flatMap((y, i) => [FS(circle(5, y, 1.8), i === 1 ? 'blue' : 'paper', 'ink', 1.2), S(line(9, y, 20, y), i === 1 ? 'blue' : 'ink', i === 1 ? 2.2 : 1.3)])],
  'csa': [F(circle(12, 12, 9), 'ink', 0.14), S(circle(12, 12, 9), 'ink', 1.5), FS(circle(12, 12, 5.2), 'orange', 'ink', 1.2), S(line(8.4, 12, 15.6, 12), 'white', 1), S(line(12, 8.4, 12, 15.6), 'white', 1)],
  'wire-colour': [S(line(3, 6, 21, 6), 'red', 3, { cap: 'round' }), S(line(3, 12, 21, 12), 'yellow', 3, { cap: 'round' }), S(line(3, 18, 21, 18), 'blue', 3, { cap: 'round' })],
  'wire-data': [wirePath(line(2, 19, 22, 19)), FS(rect(2.5, 4, 19, 10, 1.2), 'paper', 'ink', 1.3), S(line(5.5, 9, 11, 9), 'ink', 1.6), F(rect(13, 6.5, 6, 5, 0.8), 'red')],
  'wire-number': [wirePath(line(2, 17, 22, 17)), FS(rect(6, 4, 12, 8, 1.2), 'paper', 'ink', 1.3), S(line(10, 6.3, 11.3, 5.6, 11.3, 10.2), 'ink', 1.3), S(line(13, 5.6, 15.2, 5.6, 13.6, 10.2), 'ink', 1.3)],
  'reset-routing': [wirePath(line(3, 19, 10, 19, 10, 8, 21, 8)), FS('M17 12.5L18 15L20.5 16L18 17L17 19.5L16 17L13.5 16L16 15Z', 'yellow', 'ink', 0.8)],
  'edit-segment': [wirePath(line(3, 18, 9, 18, 9, 6, 21, 6)), S(line(9, 18, 9, 6), 'orange', 3.6, { cap: 'round' }), arrowHead(3.5, 12, 'l', 'ink', 2.6), arrowHead(14.5, 12, 'r', 'ink', 2.6)],
  'add-bend': [wirePath(line(3, 18, 11, 18, 11, 6, 21, 6)), FS(circle(11, 12, 2.2), 'paper', 'green', 1.6), ...badge.add()],
  'highlight-net': [S(line(3, 8, 13, 8, 13, 17, 21, 17), 'yellow', 6, { cap: 'round', join: 'round', o: 0.75 }), wirePath(line(3, 8, 13, 8, 13, 17, 21, 17)), FS(circle(13, 12.5, 1.6), 'ink'), wirePath(line(13, 12.5, 21, 12.5))],
  'signal-name': [wirePath(line(2, 18, 22, 18)), FS(rect(3.5, 4, 17, 8, 4), 'blue', 'ink', 1), S(line(7, 8, 17, 8), 'white', 1.6)],
  'show-connections': [FS(rect(3.5, 6, 7, 12, 1.2), 'paper'), soft(rect(3.5, 6, 7, 12, 1.2)), F(rect(4.1, 6.6, 5.8, 2.4), 'teal'), wirePath(line(10.5, 9, 15, 9, 15, 4.5, 18, 4.5), 1.8), wirePath(line(10.5, 12, 18, 12), 1.8), wirePath(line(10.5, 15, 15, 15, 15, 19.5, 18, 19.5), 1.8), pin(20, 4.5), pin(20, 12), pin(20, 19.5)],
  'apply-to-net': [S(rect(2.5, 2.5, 19, 19, 1), 'green', 1.6, { dash: [2, 1.6] }), wirePath(line(5, 8, 12, 8, 12, 16, 19, 16), 1.8), wirePath(line(12, 12, 19, 12), 1.8), FS(circle(12, 12, 1.6), 'ink')],
  'twisted-pair': [S('M2 9C6 9 6 15 10 15S14 9 18 9 22 15 22 15', 'blue', 2.2, { cap: 'round' }), S('M2 15C6 15 6 9 10 9S14 15 18 15 22 9 22 9', 'orange', 2.2, { cap: 'round' })],
  'shield': [wirePath(line(2, 10, 22, 10), 2), S(line(2, 14, 22, 14), 'orange', 2, { cap: 'round' }), S(ellipse(12, 12, 6, 6.5), 'ink', 1.4, { dash: [2, 1.5] }), S(line(12, 18.5, 12, 21.5), 'ink', 1.2), S(line(9.5, 21.5, 14.5, 21.5), 'green', 1.8)],
  'cable-marker': [wirePath(line(2, 7, 22, 7), 1.8), wirePath(line(2, 12, 22, 12), 1.8), wirePath(line(2, 17, 22, 17), 1.8), S(ellipse(12, 12, 3.2, 8.5), 'ink', 1.6)],
  'renumber': [...[5, 11, 17].flatMap(y => [FS(rect(2.5, y - 2, 4, 4, 0.6), 'paper', 'ink', 1.1), S(line(9, y, 15, y), 'blue', 2)]), ...badge.renumber()],
  'lock-numbers': [wirePath(line(2, 7, 14, 7), 1.8), FS(rect(3.5, 10, 7, 5, 0.8), 'paper', 'ink', 1.1), S('M15.5 15V13.3A2.5 2.5 0 0 1 20.5 13.3V15', 'ink', 1.6), FS(rect(13.5, 14.5, 9, 7.5, 1.3), 'yellow', 'ink', 1.2)],

  // pages
  'duplicate-page': [...page(3, 1.5, 12, 15), ...page(8, 6.5, 12, 15), ...titleStrip(8, 6.5, 12, 15)],
  'delete-page': [...page(3, 1.5, 15, 19), ...titleStrip(3, 1.5, 15, 19), ...badge.del()],
  'renumber-pages': [...page(3, 2, 11, 14), ...page(6, 6, 11, 14), ...titleStrip(6, 6, 11, 14), ...badge.renumber()],
  'previous': [S(line(19, 12, 6, 12), 'blue', 2.6, { cap: 'round' }), S(line(11, 6.5, 5.5, 12, 11, 17.5), 'blue', 2.6, { cap: 'round', join: 'round' })],
  'next': [S(line(5, 12, 18, 12), 'blue', 2.6, { cap: 'round' }), S(line(13, 6.5, 18.5, 12, 13, 17.5), 'blue', 2.6, { cap: 'round', join: 'round' })],
  'go-to-page': [...page(6, 2, 15, 20), ...titleStrip(6, 2, 15, 20), S(line(2, 11, 12, 11), 'green', 2.4, { cap: 'round' }), arrowHead(15, 11, 'r', 'green', 3.4)],
  'page-properties': [...page(), ...titleStrip(), ...sheetLines(7, [8, 11, 14], 17)],
  'template': [...page(), S(rect(6, 4.5, 12, 15), 'ink', 0.9, { o: 0.6 }), F(rect(11, 15.5, 7, 4), 'blue')],
  'title-block': [FS(rect(2.5, 5, 19, 14, 1), 'paper'), S(line(2.5, 10, 21.5, 10), 'ink', 1), S(line(2.5, 14.5, 21.5, 14.5), 'ink', 1), S(line(10, 5, 10, 19), 'ink', 1), S(line(16, 10, 16, 19), 'ink', 1), F(rect(10.6, 5.6, 10.3, 3.8), 'blue'), F(rect(16.6, 15.1, 4.3, 3.3), 'teal')],
  'cover-page': [...page(), F(rect(6.5, 6, 11, 3.5), 'blue'), FS('M7 17L10 13L12.5 15.5L14 14L17 17Z', 'green', 'ink', 0.8)],
  'contents-page': [...page(), ...[7.5, 11, 14.5, 18].flatMap(y => [S(line(7, y, 12, y), 'ink', 1.2), S(line(13, y, 15.5, y), 'ink', 1, { dash: [0.6, 0.9] }), F(rect(16, y - 0.8, 1.6, 1.6), 'blue')])],
  'device-list-page': [...page(), F(rect(6.5, 6, 3, 3), 'teal'), F(rect(6.5, 11, 3, 3), 'teal'), F(rect(6.5, 16, 3, 3), 'teal'), ...sheetLines(11, [7.5, 12.5, 17.5], 17)],

  // devices and project
  'device-properties': [...device(5, 3, 11, 13), FS(rect(12.5, 12, 9, 10.5, 1), 'paper', 'ink', 1.2), F(rect(13.1, 12.6, 7.8, 2.2), 'blue'), S(line(14.5, 17, 19.5, 17), 'ink', 1), S(line(14.5, 19.8, 19.5, 19.8), 'ink', 1)],
  'rename-tag': [FS('M2.5 6.5H14.5L19 11L14.5 15.5H2.5Z', 'teal', 'ink', 1.3), F(circle(14.2, 11, 1.3), 'white'), S(line(5, 11, 10, 11), 'white', 1.6), ...badge.edit()],
  'change-part': [FS(rect(2.5, 3.5, 8.5, 8.5, 1.5), 'paper', 'ink', 1.3), soft(rect(2.5, 3.5, 8.5, 8.5, 1.5)), FS(rect(13, 12, 8.5, 8.5, 1.5), 'purple', 'ink', 1.3), F(circle(15.2, 14.2, 0.9), 'white'), S('M13 6H19.5V9.5', 'orange', 1.8), arrowHead(19.5, 11.6, 'd', 'orange', 2.6), S('M11 18H4.5V14.5', 'orange', 1.8), arrowHead(4.5, 12.4, 'u', 'orange', 2.6)],
  'duplicate-device': [FS(rect(4, 3, 10, 10, 1.2), 'paper'), soft(rect(4, 3, 10, 10, 1.2)), F(rect(4.75, 3.75, 8.5, 2.6), 'teal'), FS(rect(9, 8, 10, 10, 1.2), 'paper'), soft(rect(9, 8, 10, 10, 1.2)), F(rect(9.75, 8.75, 8.5, 2.6), 'teal'), ...badge.add()],
  'show-all-locations': [...smallPage(2, 2), ...smallPage(14, 12), F(rect(3.5, 4.5, 3, 2.4), 'teal'), F(rect(15.5, 14.5, 3, 2.4), 'teal'), S('M6 7C6 13 15 9 16 14', 'blue', 1.6, { dash: [1.8, 1.4] })],
  'show-in-design': [S(line(5, 6, 5, 18, 10, 18), 'ink', 1.3), S(line(5, 12, 10, 12), 'ink', 1.3), FS(rect(2, 2, 6, 5, 0.8), 'teal', 'ink', 1.1), FS(rect(10, 9.5, 11, 5, 0.8), 'paper', 'blue', 1.8), FS(rect(10, 15.5, 11, 5, 0.8), 'paper', 'ink', 1.1)],
  'go-to-related': [...smallPage(2, 4), ...smallPage(14, 9), S('M10 7.5C14 4.5 17 5 18 8.5', 'blue', 1.8, { cap: 'round' }), arrowHead(18.2, 10, 'd', 'blue', 2.4), F(rect(3.5, 6.5, 3, 2), 'teal'), F(rect(15.5, 11.5, 3, 2), 'teal')],
  'devices-table': [...table(3, 4, 18, 16, 'teal'), F(rect(4.5, 13.2, 3, 2.4), 'teal'), F(rect(4.5, 17.2, 3, 2.4), 'teal')],
  'wires-table': [...table(3, 4, 18, 16, 'blue'), S(line(4.5, 14, 8, 14), 'blue', 1.8), S(line(4.5, 18, 8, 18), 'blue', 1.8)],
  'ecu-pinout': [...chip(5, 5, 14, 'teal'), S(line(19, 12, 21.5, 12), 'orange', 2.4), F(circle(21.6, 12, 1.4), 'orange'), S(line(8, 11, 16, 11), 'white', 1), S(line(8, 14, 13, 14), 'white', 1)],
  'io-list': [FS(rect(3, 3, 18, 18, 1.2), 'paper'), ...[7.5, 12, 16.5].flatMap((y, i) => [S(line(11, y, 18.5, y), 'ink', 1.2), i % 2 === 0
    ? F(poly(5, y - 2, 9, y, 5, y + 2), 'green') : F(poly(9, y - 2, 5, y, 9, y + 2), 'orange')])],
  'networks': [S(line(2, 10.5, 22, 10.5), 'orange', 2, { cap: 'round' }), S(line(2, 13.5, 22, 13.5), 'yellow', 2, { cap: 'round' }), ...[5, 12, 19].flatMap(x => [S(line(x, 10.5, x, 7), 'ink', 1.2), FS(rect(x - 2.5, 2.5, 5, 4.5, 0.8), 'teal', 'ink', 1.1)]), S(line(12, 13.5, 12, 17), 'ink', 1.2), FS(rect(9.5, 17, 5, 4.5, 0.8), 'teal', 'ink', 1.1)],
  // A vehicle seen from above, split into its zones (engine bay, cabin, rear), one picked, with the IEC 81346 location
  // sign "+": not a map pin - a location in dcad is where a device is mounted.
  'locations': [FS(rect(2, 6, 20, 12.5, 3), 'paper', 'ink', 1.5), F(rect(8.5, 6.75, 7, 11, 0.5), 'teal'), S(line(8.5, 6, 8.5, 18.5), 'ink', 1.2), S(line(15.5, 6, 15.5, 18.5), 'ink', 1.2), S(line(12, 9.3, 12, 15.3), 'white', 2.2), S(line(9, 12.3, 15, 12.3), 'white', 2.2), F(circle(6, 19.5, 1.8), 'ink'), F(circle(18, 19.5, 1.8), 'ink')],
  'colour-table': [...[['red', 3, 3], ['yellow', 9.5, 3], ['green', 16, 3], ['blue', 3, 11.5], ['orange', 9.5, 11.5], ['purple', 16, 11.5]].map(([c, x, y]) => FS(rect(x, y, 5, 5, 1), c, 'ink', 1)), S(line(3, 20, 21, 20), 'ink', 1.4, { dash: [2.2, 1.4] })],
  'project-properties': [...folder(2, 4, 18, 14), ...badge.info()],
  'update-from-library': [...book(2.5, 4, 4.5, 15, 'purple'), ...book(7.5, 3, 4.5, 16, 'teal'), ...badge.sync()],
  'promote-to-library': [...device(4, 3, 11, 12), ...badge.up()],

  // checks and reports
  'run-drc': [FS(rect(4, 3, 16, 19, 1.5), 'paper'), FS(rect(8.5, 1.5, 7, 3.5, 1), 'ink'), S(line(6.5, 9, 8, 10.5, 10.5, 7.5), 'green', 1.8), S(line(12, 9, 17.5, 9), 'ink', 1.2), S(line(6.5, 14, 8, 15.5, 10.5, 12.5), 'green', 1.8), S(line(12, 14, 17.5, 14), 'ink', 1.2), S(line(7, 17.5, 10, 20.5), 'red', 1.8), S(line(10, 17.5, 7, 20.5), 'red', 1.8), S(line(12, 19, 17.5, 19), 'ink', 1.2)],
  'rules': [FS(rect(3.5, 2.5, 13, 18, 1.2), 'paper'), ...sheetLines(6, [7, 10.5, 14], 14), ...gear(17.5, 17.5, 4, 'orange')],
  'drc-markers': [wirePath(line(2, 18, 22, 18)), FS('M12 2.5L21 16H3Z', 'yellow', 'ink', 1.3), S(line(12, 7, 12, 11.5), 'ink', 1.8), F(circle(12, 13.8, 1), 'ink')],
  'open-pins': [FS(rect(3, 5, 10, 14, 1.2), 'paper'), soft(rect(3, 5, 10, 14, 1.2)), F(rect(3.75, 5.75, 8.5, 3), 'teal'), S(line(13, 9.5, 17, 9.5), 'ink', 1.5), wirePath(line(17, 9.5, 22, 9.5)), S(line(13, 14.5, 16.6, 14.5), 'ink', 1.5), FS(circle(18.8, 14.5, 2.2), 'paper', 'red', 1.8)],
  'unplaced-devices': [S(rect(3, 3, 13, 13, 1.2), 'ink', 1.4, { dash: [2, 1.6] }), soft(rect(3, 3, 13, 13, 1.2)), ...badge.question()],
  'dangling-off-sheet': [wirePath(line(2, 10, 7, 10)), FS('M7 5.5H13.5L17 10L13.5 14.5H7Z', 'paper', 'blue', 1.6), ...badge.del()],
  'device-list': [...table(3, 3, 17, 17, 'teal')],
  'wire-list': [...table(3, 3, 17, 17, 'blue')],
  'bom': [FS('M3 8L12 3.5L21 8V17L12 21.5L3 17Z', 'orange', 'ink', 1.3), S(line(3, 8, 12, 12.5, 21, 8), 'ink', 1.2), S(line(12, 12.5, 12, 21.5), 'ink', 1.2), S(line(7.5, 5.8, 16.5, 10.3), 'white', 1.3)],
  'export-excel': [FS(rect(2.5, 3, 15, 18, 1.5), 'green', 'ink', 1.2), ...[8, 12.5, 17].map(y => S(line(2.5, y, 17.5, y), 'white', 1)), S(line(8.5, 3, 8.5, 21), 'white', 1), ...badge.right('blue')],
  'generic-parts': [FS('M12 2.5L21.5 12L12 21.5L2.5 12Z', 'paper', 'orange', 2), S('M12 7.5L16.5 12L12 16.5L7.5 12Z', 'orange', 1.2, { dash: [1.4, 1.2] })],

  // library
  'sources': [...folder(), ...book(8, 9, 3, 9, 'purple'), ...book(12, 9, 3, 9, 'teal')],
  'reload': [S('M5 11A7 7 0 0 1 17.6 7', 'blue', 2.2, { cap: 'round' }), arrowHead(19.6, 6.6, 'r', 'blue', 3), S('M19 13A7 7 0 0 1 6.4 17', 'blue', 2.2, { cap: 'round' }), arrowHead(4.4, 17.4, 'l', 'blue', 3)],
  'new-part': [...chip(4, 4, 11), ...badge.add()],
  'new-symbol': [...contact(8, 'blue'), ...badge.add()],
  'connector-wizard': [FS(rect(2.5, 5, 15, 13, 1.5), 'paper'), soft(rect(2.5, 5, 15, 13, 1.5)), ...[6, 10, 14].flatMap(x => [9, 14].map(y => FS(circle(x, y, 1.4), 'paper', 'ink', 1))), F(rect(8, 3.5, 4, 1.8, 0.5), 'ink'), F('M19 1.5L20 4L22.5 5L20 6L19 8.5L18 6L15.5 5L18 4Z', 'yellow')],
  'edit-part': [...chip(4, 4, 11), ...badge.edit()],
  'update-part': [...chip(4, 4, 11), ...badge.sync()],
  'promote-part': [...chip(4, 4, 11, 'teal'), ...badge.up()],
  'purge-unused': [FS('M5.5 7H18.5L17.3 21.5H6.7Z', 'paper', 'red', 1.6), S(line(3.5, 7, 20.5, 7), 'red', 1.8), FS(rect(9, 3.5, 6, 3.5, 0.8), 'paper', 'red', 1.4), S(line(10, 10.5, 10.4, 18.5), 'red', 1.2), S(line(14, 10.5, 13.6, 18.5), 'red', 1.2)],
  'export-package': [FS('M3 9L10 5.5L17 9V17L10 20.5L3 17Z', 'purple', 'ink', 1.2), S(line(3, 9, 10, 12.5, 17, 9), 'white', 1.1), S(line(10, 12.5, 10, 20.5), 'white', 1.1), ...badge.up('green')],
  'import-package': [FS('M3 9L10 5.5L17 9V17L10 20.5L3 17Z', 'purple', 'ink', 1.2), S(line(3, 9, 10, 12.5, 17, 9), 'white', 1.1), S(line(10, 12.5, 10, 20.5), 'white', 1.1), ...badge.down()],

  // outputs
  'export-pdf': [...page(), F(rect(4.75, 13, 14.5, 5.5), 'red'), S(line(7, 15.75, 17, 15.75), 'white', 1.6, { dash: [2.2, 1] })],
  'print': [FS(rect(7, 2.5, 10, 6, 0.6), 'paper', 'ink', 1.2), FS(rect(2.5, 8, 19, 9, 1.8), 'ink', 'ink', 1), F(circle(18, 11, 1), 'green'), FS(rect(6.5, 14, 11, 7.5, 0.6), 'paper', 'ink', 1.2), S(line(8.5, 17, 15.5, 17), 'blue', 1.3), S(line(8.5, 19.3, 13.5, 19.3), 'blue', 1.3)],
  'release-revision': [...page(4, 2.5, 13, 18), ...titleStrip(4, 2.5, 13, 18), S(line(7, 7, 14, 7), 'ink', 1.2), S(line(7, 10, 12, 10), 'ink', 1.2), ...badge.check()],
  'export-tables': [...table(2.5, 3.5, 15, 15, 'blue'), ...badge.right()],
  'renumber-wires': [...[6, 12].flatMap(y => [wirePath(line(2, y, 14, y), 1.8), FS(rect(5, y - 3.8, 5, 3.4, 0.6), 'paper', 'ink', 1)]), ...badge.renumber()],

  // view
  'view-back': [...brackets(), S(line(17, 12, 8.5, 12), 'blue', 2.4, { cap: 'round' }), S(line(11.5, 8, 7.5, 12, 11.5, 16), 'blue', 2.4, { cap: 'round', join: 'round' })],
  'view-forward': [...brackets(), S(line(7, 12, 15.5, 12), 'blue', 2.4, { cap: 'round' }), S(line(12.5, 8, 16.5, 12, 12.5, 16), 'blue', 2.4, { cap: 'round', join: 'round' })],
  'fit-page': [...brackets(), FS(rect(7, 6.5, 10, 11, 0.6), 'paper', 'ink', 1.2), F(rect(11.5, 14.5, 5, 2.5), 'blue')],
  'fit-content': [...brackets(), FS(rect(8, 8, 8, 8, 1), 'paper'), soft(rect(8, 8, 8, 8, 1)), F(rect(8.6, 8.6, 6.8, 2), 'teal')],
  'zoom-selection': [S(rect(2.5, 2.5, 12, 12, 0.6), 'blue', 1.5, { dash: [2, 1.5] }), FS(circle(13.5, 13.5, 4.5), 'paper', 'ink', 1.8), F(circle(13.5, 13.5, 4.5), 'blue', 0.22), S(line(16.8, 16.8, 21, 21), 'ink', 2.8, { cap: 'round' })],
  'zoom-window': [S(line(2.5, 7, 2.5, 2.5, 7, 2.5), 'blue', 1.8), S(line(2.5, 11, 2.5, 13.5, 5, 13.5), 'blue', 1.8), S(line(11, 2.5, 13.5, 2.5, 13.5, 5), 'blue', 1.8), FS(circle(13.5, 13.5, 4.5), 'paper', 'ink', 1.8), F(circle(13.5, 13.5, 4.5), 'blue', 0.22), S(line(16.8, 16.8, 21, 21), 'ink', 2.8, { cap: 'round' })],
  'zoom-100': [FS(circle(10, 10, 7), 'paper', 'ink', 1.8), F(circle(10, 10, 7), 'blue', 0.22), S(line(15, 15, 21, 21), 'ink', 2.8, { cap: 'round' }), S(line(6.2, 8, 7.6, 7, 7.6, 13), 'ink', 1.4), F(circle(10, 8.6, 0.8), 'ink'), F(circle(10, 11.6, 0.8), 'ink'), S(line(11.8, 8, 13.2, 7, 13.2, 13), 'ink', 1.4)],
  'pin-numbers': [FS(rect(3, 6, 9, 12, 1.2), 'paper'), soft(rect(3, 6, 9, 12, 1.2)), S(line(12, 12, 19.6, 12), 'ink', 1.6), FS(rect(14.5, 5, 6.5, 5, 0.8), 'paper', 'blue', 1.4), S(line(16.3, 6.4, 17.6, 5.9, 17.6, 9), 'blue', 1.3), FS(circle(21, 12, 1.4), 'paper', 'ink', 1.2)],
  'cross-references': [...smallPage(2, 6), ...smallPage(14, 6), S(line(10.5, 9, 13, 9), 'blue', 1.6), S(line(11, 13, 13.5, 13), 'blue', 1.6), arrowHead(14.4, 9, 'r', 'blue', 2), arrowHead(9.6, 13, 'l', 'blue', 2)],

  // symbol and text tools
  'variant': [...contact(7, 'blue'), S('M15 6.5H20.5V11', 'orange', 1.8), arrowHead(20.5, 13.2, 'd', 'orange', 2.4), S('M20.5 17.5H15.5', 'orange', 1.8)],
  'pins-shown': [FS(rect(6, 5, 12, 14, 1.2), 'paper'), soft(rect(6, 5, 12, 14, 1.2)), ...[[3, 9.5], [3, 14.5], [21, 9.5], [21, 14.5]].map(([x, y]) => FS(circle(x, y, 1.7), 'blue', 'white', 0.8)), S(line(4.7, 9.5, 6, 9.5), 'ink', 1.2), S(line(4.7, 14.5, 6, 14.5), 'ink', 1.2), S(line(18, 9.5, 19.3, 9.5), 'ink', 1.2), S(line(18, 14.5, 19.3, 14.5), 'ink', 1.2)],
  'reset-texts': [FS(rect(3, 6, 10, 13, 1.2), 'paper'), soft(rect(3, 6, 10, 13, 1.2)), S(line(5, 3.5, 11, 3.5), 'ink', 1.4), S(line(14.5, 9, 18, 9), 'ink', 1.2), S(line(14.5, 12, 17, 12), 'ink', 1.2), ...badge.again()],
  'edit-text': [F(rect(3, 3, 13, 2.8, 0.5), 'ink'), F(rect(8.1, 3, 2.8, 13, 0.5), 'ink'), ...badge.edit()],
  'text-height': [F(rect(2.5, 4, 11, 2.6, 0.5), 'ink'), F(rect(6.7, 4, 2.6, 15, 0.5), 'ink'), F(rect(14, 11, 7, 2, 0.4), 'ink'), F(rect(16.5, 11, 2, 8, 0.4), 'ink'), S(line(21.5, 5, 21.5, 9), 'blue', 1.4), arrowHead(21.5, 3, 'u', 'blue', 1.8)],
  'text-align': [S(line(3, 5, 21, 5), 'ink', 2), S(line(3, 10, 15, 10), 'blue', 2), S(line(3, 15, 21, 15), 'ink', 2), S(line(3, 20, 13, 20), 'blue', 2)],
  'text-frame': [S(rect(2.5, 4, 19, 16, 1), 'blue', 1.8), F(rect(6.5, 7.5, 11, 2.4, 0.5), 'ink'), F(rect(10.8, 7.5, 2.4, 9.5, 0.5), 'ink')],
  'graphic': [soft(rect(3, 9, 11, 11)), S(rect(3, 9, 11, 11), 'ink', 1.5), FS(circle(15.5, 8.5, 5.5), 'blue', 'ink', 1.4)],
  'page': [...page(), ...titleStrip()],
  'several-items': [S(rect(2.5, 2.5, 19, 19, 1), 'blue', 1.6, { dash: [2, 1.6] }), FS(rect(5.5, 6, 6, 5, 0.8), 'teal', 'ink', 1.1), wirePath(line(11.5, 8.5, 18.5, 8.5, 18.5, 17), 1.8), F(rect(5.5, 14.5, 7, 2.2, 0.5), 'ink')],

  // shell (File, View, Help)
  'project-new': [...folder(2, 4, 18, 15), ...badge.add()],
  'open': [...folder()],
  'recent': [FS(circle(12, 12, 9), 'paper', 'ink', 1.5), S(line(12, 6.5, 12, 12, 16, 14), 'blue', 2, { cap: 'round' })],
  'save': [FS('M3 3H17.5L21 6.5V21H3Z', 'blue', 'ink', 1.3), FS(rect(6.5, 3, 9, 6, 0.4), 'paper', 'ink', 1), F(rect(12, 4.3, 2, 3.4), 'ink'), FS(rect(6, 13, 12, 8, 0.4), 'paper', 'ink', 1)],
  'save-as': [FS('M3 3H17.5L21 6.5V21H3Z', 'blue', 'ink', 1.3), FS(rect(6.5, 3, 9, 6, 0.4), 'paper', 'ink', 1), FS(rect(6, 13, 9, 8, 0.4), 'paper', 'ink', 1), ...badge.edit()],
  'close-project': [...folder(2, 4, 18, 14), ...badge.del()],
  'import': [...page(3, 1.5, 15, 19), ...badge.down()],
  'export': [...page(3, 1.5, 15, 19), ...badge.up('green')],
  'settings': [...gear(12, 12, 7.5, 'ink'), F(circle(12, 12, 3.1), 'blue')],
  'exit': [FS(rect(3, 3, 11, 18, 0.8), 'paper'), soft(rect(3, 3, 11, 18, 0.8)), F(circle(11.5, 12, 1), 'ink'), S(line(11, 12, 19, 12), 'red', 2.2, { cap: 'round' }), arrowHead(22, 12, 'r', 'red', 3.2)],
  'info': [FS(circle(12, 12, 9.5), 'blue', 'ink', 1), F(circle(12, 7.2, 1.5), 'white'), S(line(12, 10.5, 12, 17.5), 'white', 2.6, { cap: 'round' })],
  'user-guide': [FS('M3 4.5C6 3 9 3 12 5V20C9 18 6 18 3 19.5Z', 'paper', 'ink', 1.3), FS('M21 4.5C18 3 15 3 12 5V20C15 18 18 18 21 19.5Z', 'blue', 'ink', 1.3)],
  'shortcuts': [FS(rect(2, 6, 20, 12, 1.8), 'paper'), soft(rect(2, 6, 20, 12, 1.8)), ...[5, 9, 13, 17].map(x => F(rect(x - 1, 8.5, 2.6, 2.4, 0.4), 'ink')), F(rect(7, 13.3, 10, 2.4, 0.4), 'blue')],
  'command-reference': [FS(rect(2, 4, 20, 16, 1.8), 'ink', 'ink', 1), S(line(5.5, 8.5, 8.5, 11.5, 5.5, 14.5), 'green', 1.8), S(line(10.5, 15, 16, 15), 'white', 1.6)],
  'welcome': [FS(rect(3, 3, 8, 8, 1.2), 'blue', 'ink', 1), FS(rect(13, 3, 8, 8, 1.2), 'teal', 'ink', 1), FS(rect(3, 13, 8, 8, 1.2), 'orange', 'ink', 1), FS(rect(13, 13, 8, 8, 1.2), 'purple', 'ink', 1)],
  'panel-left': [FS(rect(2.5, 4, 19, 16, 1.5), 'paper'), F(rect(3.25, 4.75, 5.5, 14.5), 'blue', 0.85), S(line(9, 4, 9, 20), 'ink', 1.2)],
  'panel-right': [FS(rect(2.5, 4, 19, 16, 1.5), 'paper'), F(rect(15.25, 4.75, 5.5, 14.5), 'blue', 0.85), S(line(15, 4, 15, 20), 'ink', 1.2)],
  'panel-bottom': [FS(rect(2.5, 4, 19, 16, 1.5), 'paper'), F(rect(3.25, 14.25, 17.5, 5), 'blue', 0.85), S(line(2.5, 14, 21.5, 14), 'ink', 1.2)],
  'focus-mode': [...brackets('blue'), F(circle(12, 12, 3.5), 'blue', 0.85)],
  'full-screen': [S(rect(2.5, 4.5, 19, 15, 1.2), 'ink', 1.4), S(line(5.5, 9.5, 5.5, 7, 8, 7), 'blue', 1.8), S(line(16, 7, 18.5, 7, 18.5, 9.5), 'blue', 1.8), S(line(18.5, 14.5, 18.5, 17, 16, 17), 'blue', 1.8), S(line(8, 17, 5.5, 17, 5.5, 14.5), 'blue', 1.8)],
  'reset-layout': [FS(rect(2.5, 4, 15, 13, 1.2), 'paper'), F(rect(3.2, 4.7, 4, 11.6), 'blue', 0.85), F(rect(7.8, 12.3, 9, 4), 'blue', 0.5), ...badge.again()],
  'new-window': [FS(rect(2.5, 3.5, 15, 13, 1.2), 'paper'), F(rect(3.2, 4.2, 13.6, 2.6), 'blue'), ...badge.add()],
  'theme': [FS(circle(12, 12, 9), 'paper', 'ink', 1.5), F('M12 3A9 9 0 0 1 12 21Z', 'ink'), F(circle(16, 8.5, 1.4), 'yellow')],
  'language': [FS(rect(2, 3, 12, 9, 1.8), 'blue', 'ink', 1), F(poly(5, 12, 5, 15.5, 8.5, 12), 'blue'), FS(rect(10, 10, 12, 9, 1.8), 'teal', 'ink', 1), F(poly(19, 19, 19, 22.5, 15.5, 19), 'teal'), S(line(5, 7.5, 11, 7.5), 'white', 1.4), S(line(13, 14.5, 19, 14.5), 'white', 1.4)],
  'undo': [S('M8 6.5H15A5.5 5.5 0 0 1 15 17.5H8', 'blue', 2.4, { cap: 'round' }), arrowHead(3.5, 6.5, 'l', 'blue', 4.5)],
  'redo': [S('M16 6.5H9A5.5 5.5 0 0 0 9 17.5H16', 'blue', 2.4, { cap: 'round' }), arrowHead(20.5, 6.5, 'r', 'blue', 4.5)],
  // component editor drawing (CE-*)
  'arc': [S('M4 19A15 15 0 0 1 19 4', 'ink', 2, { cap: 'round' }), FS(rect(2.2, 17.2, 3.6, 3.6), 'blue', 'white', 0.8), FS(rect(17.2, 2.2, 3.6, 3.6), 'blue', 'white', 0.8), F(circle(19, 19, 1.2), 'blue')],
  'pin': [FS(rect(2.5, 5, 9, 14, 1.2), 'paper'), soft(rect(2.5, 5, 9, 14, 1.2)), S(line(11.5, 12, 19, 12), 'ink', 2), FS(circle(19.5, 12, 2.4), 'blue', 'ink', 1.2), S(line(14, 8.5, 16.5, 8.5), 'ink', 1.2)],
  'pin-row': [FS(rect(2.5, 3, 8, 18, 1.2), 'paper'), soft(rect(2.5, 3, 8, 18, 1.2)), ...[6.5, 12, 17.5].flatMap(y => [S(line(10.5, y, 17, y), 'ink', 1.6), FS(circle(18.5, y, 2), 'blue', 'ink', 1.1)])],
  'property-text': [S(line(4, 4, 2.5, 4, 2.5, 20, 4, 20), 'teal', 1.8), S(line(20, 4, 21.5, 4, 21.5, 20, 20, 20), 'teal', 1.8), F(rect(6, 6.5, 12, 2.8, 0.5), 'ink'), F(rect(10.6, 6.5, 2.8, 11, 0.5), 'ink')],
  'link': [S(rect(2.5, 8.5, 11, 7, 3.5), 'blue', 2.2), S(rect(10.5, 8.5, 11, 7, 3.5), 'teal', 2.2)],
  'harness': [S('M2 8C8 8 9 12 13 12H22', 'blue', 2, { cap: 'round' }), S('M2 16C8 16 9 12 13 12', 'orange', 2, { cap: 'round' }), S(line(2, 12, 13, 12), 'green', 2, { cap: 'round' }), FS(rect(12, 9.5, 4, 5, 0.8), 'ink')],
};

// ---- preview sheet ----
export function svgOf(name, size = 48) {
  const colours = { ink: '#1f2937', paper: '#ffffff', white: '#ffffff', blue: '#2563eb', green: '#16a34a', orange: '#ea7b1c', red: '#dc2626', yellow: '#e9b300', purple: '#7c3aed', teal: '#0d9488' };
  const body = ICONS[name].map(l => `<path d="${l.d}" fill="${l.fill ? colours[l.fill] : 'none'}"${l.stroke ? ` stroke="${colours[l.stroke]}" stroke-width="${l.w}" stroke-linecap="${l.cap ?? 'butt'}" stroke-linejoin="${l.join ?? 'miter'}"` : ''}${l.dash ? ` stroke-dasharray="${l.dash.join(' ')}"` : ''}${l.o !== undefined ? ` opacity="${l.o}"` : ''}/>`).join('');
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" width="${size}" height="${size}">${body}</svg>`;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const out = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', 'assets', 'dcad-icons.html');
  const cells = Object.keys(ICONS).map(k => `<figure>${svgOf(k)}${svgOf(k, 20)}<figcaption>${k}</figcaption></figure>`).join('\n');
  fs.writeFileSync(out, `<!doctype html><meta charset="utf-8"><title>dcad icons</title><style>body{font:12px system-ui;margin:16px;background:#f5f6f8}figure{display:inline-flex;flex-direction:column;align-items:center;gap:4px;width:112px;margin:6px;padding:8px;background:#fff;border:1px solid #e3e6ea;border-radius:6px}figcaption{color:#555}</style>\n<h1>dcad icons (${Object.keys(ICONS).length})</h1>\n${cells}\n`);
  console.log(`wrote ${out}`);
}
