#!/usr/bin/env node
// dcad UI specification — regenerates the catalogue tables of the workspace MD files from the same
// *.data.js files that the HTML mockups load, so HTML and MD never drift apart.
//
//   node docs/ui/tools/gen-md.mjs          rewrite the generated blocks
//   node docs/ui/tools/gen-md.mjs --check  exit 1 if a generated block is out of date (for CI / review)
//
// A generated block in an MD file looks like:
//   <!-- BEGIN GENERATED: ribbon -->  …  <!-- END GENERATED: ribbon -->
// Block names: ribbon, ctxtabs, toolstrip, nav, props, tools, ctx, status, docs (any key of the data object).
// Documentation tooling only: not part of the .NET build.

import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const targets = [
  { md: 'schematic/schematic.md', data: ['shell/shell.data.js', 'schematic/schematic.data.js'], key: 'SCHEMATIC' },
  { md: 'harness/harness.md', data: ['shell/shell.data.js', 'harness/harness.data.js'], key: 'HARNESS' },
];
const check = process.argv.includes('--check');

function load(files) {
  const sandbox = { window: {} };
  vm.createContext(sandbox);
  for (const f of files) vm.runInContext(fs.readFileSync(path.join(root, f), 'utf8'), sandbox, { filename: f });
  return sandbox.window;
}
const cell = s => String(s ?? '').replace(/\|/g, '\\|').replace(/\n/g, ' ');
const sizeName = s => ({ L: 'large', S: 'small', C: 'combo', T: 'toggle' }[s] || s || '');
function ribbonTable(tabs) {
  const out = [];
  for (const t of tabs) {
    out.push(`#### ${t.en} · ${t.vi}${t.kinds ? ` — contextual, shown for: ${t.kinds.join(', ')}` : ''}`, '');
    out.push('| ID | Group | Item (en) | vi | Key / alias | Size | Step | Behaviour | Spec |', '|---|---|---|---|---|---|---|---|---|');
    for (const g of t.groups) for (const it of g.items)
      out.push(`| ${it.id} | ${cell(g.en)} | ${cell(it.en)}${it.value ? ` \`${cell(it.value)}\`` : ''} | ${cell(it.vi)} | ${it.key ? '`' + cell(it.key) + '`' : ''} | ${sizeName(it.size)} | ${it.step} | ${cell(it.does)} | ${cell(it.spec)} |`);
    out.push('');
  }
  return out.join('\n');
}
function idIndex(data) {
  const m = new Map();
  for (const t of [...(data.ribbon || []), ...(data.ctxTabs || [])]) for (const g of t.groups) for (const it of g.items) m.set(it.id, it);
  return m;
}
function render(name, data) {
  const idx = idIndex(data);
  const ref = id => idx.has(id) ? `${idx.get(id).en} (${id})` : id;
  switch (name) {
    case 'ribbon': return ribbonTable(data.ribbon);
    case 'ctxtabs': return ribbonTable(data.ctxTabs);
    case 'toolstrip': return Object.entries(Array.isArray(data.toolStrip) ? { default: data.toolStrip } : data.toolStrip)
      .map(([doc, list]) => `- **${doc}**: ` + list.map(id => id === '-' ? '│' : ref(id)).join(' · ')).join('\n');
    case 'nav': case 'docs': case 'status':
      return ['| ID | en | vi | Step | Description |', '|---|---|---|---|---|',
        ...data[name].map(o => `| ${o.id} | ${cell(o.en)} | ${cell(o.vi)} | ${o.step} | ${cell((o.example ? '`' + o.example + '` — ' : '') + (o.does || ''))}${o.spec ? ` [${cell(o.spec)}]` : ''} |`)].join('\n');
    case 'props': case 'tools':
      return data[name].map(p => [`**${p.id} — ${p.en} · ${p.vi}** (step ${p.step}; header \`${p.t}\` / \`${p.s}\`)`, '',
        '| Section | Field | Example value |', '|---|---|---|',
        ...p.secs.flatMap(([sec, rows]) => rows.map(([f, v]) => `| ${cell(sec)} | ${cell(f)} | ${cell(v)} |`)), ''].join('\n')).join('\n');
    case 'ctx':
      return ['| ID | Target (en · vi) | Step | Entries in order |', '|---|---|---|---|',
        ...data.ctx.map(c => `| ${c.id} | ${cell(c.en)} · ${cell(c.vi)} | ${c.step} | ${c.entries.map(e => cell(ref(e))).join(' · ')} |`)].join('\n');
    default:
      if (data[name] === undefined) throw new Error(`unknown block ${name}`);
      return '```json\n' + JSON.stringify(data[name], null, 1) + '\n```';
  }
}
let stale = 0;
for (const t of targets) {
  const mdPath = path.join(root, t.md);
  if (!fs.existsSync(mdPath)) continue;
  const data = load(t.data)[t.key];
  if (!data) { console.error(`${t.md}: window.${t.key} not found`); process.exit(2); }
  const src = fs.readFileSync(mdPath, 'utf8');
  const out = src.replace(/<!-- BEGIN GENERATED: (\w+) -->[\s\S]*?<!-- END GENERATED: \1 -->/g,
    (_, name) => `<!-- BEGIN GENERATED: ${name} -->\n${render(name, data)}\n<!-- END GENERATED: ${name} -->`);
  if (out !== src) {
    if (check) { console.error(`${t.md}: generated tables are out of date (run node docs/ui/tools/gen-md.mjs)`); stale++; }
    else { fs.writeFileSync(mdPath, out); console.log(`updated ${t.md}`); }
  } else console.log(`up to date ${t.md}`);
}
process.exit(stale ? 1 : 0);
