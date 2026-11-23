#!/usr/bin/env node
// dcad UI specification — downloads the Material Symbols Outlined icons (weight 300, 20 px optical size, as in
// the HTML mockups) that the spec data and the shell use, into src/Dcad.App/Assets/Icons/<name>.svg.
// Source: github.com/google/material-design-icons, Apache License 2.0 (see Assets/Icons/LICENSE.txt).
//
//   node docs/ui/tools/fetch-icons.mjs     download icons that are not there yet (network), then list missing
//
// Run it after adding an icon name to a *.data.js file or to SHELL_ICONS below, then run gen-app-ribbon.mjs.
// The app never downloads anything (agent-guide rule 17): the SVGs are committed.

import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';
import { fileURLToPath } from 'node:url';
import { ICONS } from './dcad-icons.mjs';

const uiRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const outDir = path.resolve(uiRoot, '..', '..', 'src', 'Dcad.App', 'Assets', 'Icons');

// Icons the shell chrome uses directly (title bar, left column, document tabs, tool strip, Output, toasts).
// CR-27 (D-112): only the chrome keeps Material Symbols (arrows, close, pin, search, status); every command icon is
// dcad's own (dcad-icons.mjs) and is never fetched.
export const SHELL_ICONS = [
  'cable', 'expand_more', 'expand_less', 'search', 'close', 'keep', 'left_panel_close', 'check_circle', 'error',
  'chevron_right', 'unfold_less', 'arrow_back',
];

function load(files) {
  const sandbox = { window: {} };
  vm.createContext(sandbox);
  for (const f of files) vm.runInContext(fs.readFileSync(path.join(uiRoot, f), 'utf8'), sandbox, { filename: f });
  return sandbox.window;
}

export function iconNames() {
  const w = load(['shell/shell.data.js', 'schematic/schematic.data.js']);
  const names = new Set(SHELL_ICONS);
  const walk = v => {
    if (Array.isArray(v)) v.forEach(walk);
    else if (v && typeof v === 'object') for (const [k, x] of Object.entries(v)) k === 'icon' && typeof x === 'string' ? names.add(x) : walk(x);
  };
  walk(w.SHELL); walk(w.SCHEMATIC);
  return [...names].filter(n => !ICONS[n]).sort(); // dcad's own icons are drawn, not fetched (CR-27)
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  fs.mkdirSync(outDir, { recursive: true });
  const missing = [];
  for (const name of iconNames()) {
    const file = path.join(outDir, `${name}.svg`);
    if (fs.existsSync(file)) continue;
    const url = `https://raw.githubusercontent.com/google/material-design-icons/master/symbols/web/${name}/materialsymbolsoutlined/${name}_wght300_20px.svg`;
    const res = await fetch(url);
    if (!res.ok) { missing.push(name); continue; }
    fs.writeFileSync(file, await res.text());
    console.log(`fetched ${name}`);
  }
  if (missing.length) { console.log(`NOT FOUND: ${missing.join(', ')}`); process.exit(1); }
  console.log('all icons present');
}
