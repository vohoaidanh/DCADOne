// The register of functions (docs/harness/features.md) against the Harness Studio, both ways (owner 2026-12-26: "mày làm phần này
// thì lại mất phần kia"). A way in that the register names and the page lost is an error; one the page has and the register does not name
// is an error too. Run it before a change of the Studio is shown to the owner or committed:   node docs/harness/ui/check-features.mjs
// --list prints what the page has. What it cannot see is whether a function works: that is what the agent's runs are for.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const dir = path.dirname(fileURLToPath(import.meta.url)), read = f => fs.readFileSync(path.join(dir, f), 'utf8');
const src = Object.fromEntries(fs.readdirSync(dir).filter(f => /^studio.*\.(js|html)$/.test(f)).map(f => [f, read(f)]));
const has = new Map(), add = (k, f) => { if (!has.has(k)) has.set(k, f); };
const each = (re, s, f) => { for (const m of s.matchAll(re)) f(m); };
for (const [f, s] of Object.entries(src)) {
  each(/data-act="(\w+)"/g, s, m => add('act:' + m[1], f));
  each(/^CARDS\.(\w+) =/gm, s, m => add('window:' + m[1], f));
  each(/SHOW\.(?:push|unshift)\(\{ id: '(\w+)'/g, s, m => add('show:' + m[1], f));
}
const block = (f, from, to) => { const s = src[f], i = s.indexOf(from); if (i < 0) throw new Error(f + ': ' + from + ' not found'); return s.slice(i, s.indexOf(to, i)); };
each(/\{ id: '(\w+)', (?:fam|name|title): '/g, src['studio-tools.js'] + src['studio-glands.js'], m => add('tool:' + m[1], 'studio-tools.js')); each(/toolButton\('(\w+)'/g, src['studio-tools.js'], m => add('tool:' + m[1], 'studio-tools.js'));
each(/^    (\w+): \{ name/gm, block('studio-parts.js', '  protections: {', '  fixings:'), m => add('tool:' + m[1], 'studio-parts.js')); each(/(\w+): \{ name/g, block('studio-parts.js', '  fixings: {', '\n'), m => add('tool:' + m[1], 'studio-parts.js'));
each(/\{ id: '(\w+)', title/g, block('studio-sheet.js', 'const SHEET_TABLES', '\n];'), m => add('table:' + m[1], 'studio-sheet.js'));
each(/\{ id: '(\w+)', title/g, block('studio-select.js', 'const SHOW', '\n];'), m => add('show:' + m[1], 'studio-select.js'));
each(/^  \{ id: '(\w+)', title/gm, block('studio-shop.js', 'const PRINTS', '\n];'), m => add('print:' + m[1], 'studio-shop.js'));
each(/^  \{ id: '(\w+)', /gm, block('studio-menu.js', 'const COMMANDS', '\n];'), m => add('cmd:' + m[1], 'studio-menu.js')); // the menus; a tool, a table, a print and a thing to show come into them by themselves
if (src['studio-tools.js'].includes("['label', {")) add('tool:label', 'studio-tools.js');

// the layout: every name in it is a command, every command is in one menu; where a command also stands (bar, tray, small bar, right button, key)
const LAYOUT = new Function(src['studio-layout.js'] + '; return LAYOUT')(), wrong = [], nameOf = i => Array.isArray(i) ? i[0] : i;
const fams = { cover: ['conduit', 'sleeve', 'shrink', 'tape'], attach: ['clip', 'grommet', 'label'], cut: ['cut', 'inline'] }, ids = new Set([...has.keys()].flatMap(k => { const [a, b] = k.split(':'); return a === 'cmd' ? [b] : a === 'table' ? ['tool:tab:' + b] : ['tool', 'show', 'print'].includes(a) && !['select', 'bundle'].includes(b) ? [k] : []; }));
const all = l => l.map(nameOf).filter(n => n !== '-' && n[0] !== '>').flatMap(n => n === '*show' ? [...ids].filter(x => x.startsWith('show:')) : n === '*print' ? [...ids].filter(x => x.startsWith('print:')) : n === '*table' ? [...ids].filter(x => x.startsWith('tool:tab:')) : n[0] === '*' ? (fams[n.slice(1)] || []).map(x => 'tool:' + x) : [n]);
const inMenu = new Map(); for (const m of LAYOUT.menus) for (const [t, l] of m.groups) for (const n of new Set(all(l))) { if (!ids.has(n)) wrong.push(`WRONG NAME ${n} in ${m.title}`); const p = m.title + ' ▸ ' + t; if (inMenu.has(n) && inMenu.get(n) !== p) wrong.push(`TWICE     ${n}: ${inMenu.get(n)} and ${p}`); inMenu.set(n, p); }
for (const n of ids) if (!inMenu.has(n)) wrong.push(`NO MENU   ${n}: write it in one menu of studio-layout.js`);
const place = (where, l) => { for (const n of all(l)) if (ids.has(n)) add(where + ':' + n, 'studio-layout.js'); else wrong.push(`WRONG NAME ${n} in ${where}`); };
place('bar', LAYOUT.bar); place('tray', LAYOUT.tray); for (const l of Object.values(LAYOUT.small)) place('small', l); for (const l of Object.values(LAYOUT.right)) place('right', l); place('key', Object.values(LAYOUT.keys));

if (process.argv.includes('--list')) { const by = {}; for (const k of has.keys()) (by[k.split(':')[0]] ??= []).push(k.split(':').slice(1).join(':')); for (const [k, v] of Object.entries(by)) console.log(k + ': ' + v.sort().join(' ')); process.exit(0); }
// the register: each row names its commands (cmd, tool, table, show, print) and what is only in a window (act, window); where they stand beside
// their menu is written by this script into the last column - with --accept, when the owner has agreed to a move
const file = path.join(dir, '..', 'features.md'), PLACES = ['bar', 'tray', 'small', 'right', 'key'], errors = [...wrong], named = new Map(), seen = new Set(), cmdName = (a, b) => a === 'cmd' ? b : a === 'table' ? 'tool:tab:' + b : a + ':' + b;
const lines = fs.readFileSync(file, 'utf8').split(/\r?\n/).map(line => { const m = /^\| (F-\d+) \|/.exec(line); if (!m) return line; const cells = line.split('|'); if (seen.has(m[1])) errors.push(m[1] + ' is there twice'); seen.add(m[1]);
  const hooks = [...cells[6].matchAll(/`(cmd|tool|act|window|table|show|print):([\w+]+)`/g)].map(h => [h[1], h[2]]), mine = hooks.filter(h => !['act', 'window'].includes(h[0])).map(h => cmdName(...h));
  for (const [a, b] of hooks) { const k = a + ':' + b; if (!has.has(k)) errors.push(`LOST      ${k}, named by ${m[1]}: put it back, or ask the owner and change the register`); named.set(k, m[1]); }
  if (!mine.length && !/^\s*-/.test(cells[3])) errors.push(`NO MENU   ${m[1]}: every function has its place in a menu; one that is only in its window says '- why' there`);
  const now = PLACES.filter(p => mine.some(n => has.has(p + ':' + n))).join(', ') || '-', was = cells[7].trim(); if (was !== now && !process.argv.includes('--accept')) errors.push(`MOVED     ${m[1]}: the register says "${was}", the layout "${now}". Right? ask the owner, then --accept`); cells[7] = ` ${now} `;
  const homes = [...new Set(mine.map(n => inMenu.get(n)).filter(Boolean))].join('; '); if (homes) { if (cells[3].trim() !== homes && !process.argv.includes('--accept')) errors.push(`MOVED     ${m[1]}: menu "${cells[3].trim()}" is "${homes}" in the layout. Ask the owner, then --accept`); cells[3] = ` ${homes} `; }
  return cells.join('|'); });
for (const [k, f] of has) if (['cmd', 'tool', 'act', 'window', 'table', 'show', 'print'].includes(k.split(':')[0]) && !named.has(k)) errors.push(`NOT NAMED ${k} (${f}): add it to a row of docs/harness/features.md`);
if (process.argv.includes('--accept')) fs.writeFileSync(file, lines.join('\n'));
console.log(errors.length ? errors.join('\n') : `${seen.size} functions, ${ids.size} commands, each in one menu: all there`);
process.exit(errors.length ? 1 : 0);
