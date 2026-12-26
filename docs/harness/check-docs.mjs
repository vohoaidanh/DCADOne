// The harness documents against each other, and against the tests (D-H86).   node docs/harness/check-docs.mjs [--write]
// Every requirement of v1 is finished by one step and shown there; every change to the code, every item of the areas and every function has its
// step; the order of the steps keeps the order of the changes; what a file names exists; a step that is built has a test with the id of each of its
// requirements. --write makes STATUS.md from the step sheets. It runs at the start and the end of every step and before each commit of these files.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const dir = path.dirname(fileURLToPath(import.meta.url)), read = f => fs.readFileSync(path.join(dir, f), 'utf8').replace(/\r\n/g, '\n'), errors = [], bad = t => errors.push(t);
const ls = d => fs.readdirSync(path.join(dir, d)).filter(f => f.endsWith('.md')).sort(), cellsOf = l => l.split(' | ').map(x => x.replace(/^\| ?| ?\|$/g, '').trim());
const ORDER = [...read('plan.md').matchAll(/^\| \*\*\[(\w+)\]\(steps\/\w+\.md\)\*\* \|/gm)].map(m => m[1]);
const STATES = ['Not started', 'Building', 'Built', 'Accepted'], steps = {};
for (const f of ls('steps')) { const s = read('steps/' + f), id = f.slice(0, -3), get = k => (new RegExp('^\\| \\*\\*' + k + '\\*\\* \\| (.*) \\|$', 'm').exec(s) || [, ''])[1].trim();
  steps[id] = { id, title: (/^# \w+ - (.*)$/m.exec(s) || [, ''])[1], see: get('You can then'), status: get('Status'), gate: get('Accepted'), by: get('Accepted by'), noScreen: get('No screen of the Studio'), needs: [...get('Needs').matchAll(/\[(\w+)\]/g)].map(m => m[1]), mc: [...get('Changes').matchAll(/MC-\d+[a-z]?/g)].map(m => m[0]), items: get('Read').split(' ').filter(x => /^[A-Z]{2}-/.test(x)), f: get('Functions').split(' ').filter(x => /^F-/.test(x)), hr: [...s.matchAll(/^\| (HR-\d+) \| (.*) \|$/gm)].map(m => [m[1], m[2]]), boxes: [(s.match(/^- \[x\]/gm) || []).length, (s.match(/^- \[[ x]\]/gm) || []).length], owner: /## The owner tries\n\n1\. /.test(s) };
  const x = steps[id]; if (!STATES.includes(x.status)) bad(`${id}: status "${x.status}" is none of ${STATES.join(', ')}`); if (x.status === 'Accepted' && x.gate === '-') bad(id + ': accepted, but not when and in which words'); if (!x.owner) bad(id + ': nothing for the owner to try'); if (!ORDER.includes(id)) bad(id + ': not in the order of plan.md'); if (id[0] === 'H' && x.hr.length && !x.f.length && !x.by && !x.noScreen) bad(id + ': it finishes requirements and names no function: which screen? (D-H93)'); }
const at = id => ORDER.indexOf(id); for (const id of ORDER) if (!steps[id]) bad(id + ': in plan.md, but it has no sheet');
for (const s of Object.values(steps)) for (const n of s.needs) if (at(n) < 0 || at(n) > at(s.id)) bad(`${s.id} needs ${n}, which comes later`); else if (['Built', 'Accepted'].includes(s.status) && !['Built', 'Accepted'].includes(steps[n].status)) bad(`${s.id} is built before ${n}`);
const inSteps = key => { const m = new Map(); for (const id of ORDER) for (const k of (steps[id] || { [key]: [] })[key]) { const n = Array.isArray(k) ? k[0] : k; if (!m.has(n)) m.set(n, []); if (!m.get(n).includes(id)) m.get(n).push(id); } return m; };

// requirements
const req = read('1-overview/requirements.md'), [now, later] = req.split('## Not in version 1'), v1 = [...now.matchAll(/^\| (HR-\d+) \|.*\| ([TAM, ]+) \| ([^|]*) \| \[(\w+)\]/gm)].map(m => ({ id: m[1], check: m[2], area: m[3], step: m[4] })), out = [...later.matchAll(/^\| (HR-\d+) \|/gm)].map(m => m[1]), hr = inSteps('hr');
for (const x of v1) { const s = hr.get(x.id) || []; if (s.length !== 1) bad(`${x.id}: finished by ${s.length ? s.join(' and ') : 'no step'}`); else if (s[0] !== x.step) bad(`${x.id}: requirements.md says ${x.step}, the sheet is ${s[0]}`); for (const a of x.area.split(',').map(y => y.trim())) if (!['all', 'architecture', '-'].includes(a) && !fs.existsSync(path.join(dir, '3-areas', a + '.md'))) bad(`${x.id}: no area ${a}`); }
const known = new Set([...v1.map(x => x.id), ...out]); if (known.size !== v1.length + out.length) bad('a requirement is there twice'); for (const k of hr.keys()) if (!v1.some(x => x.id === k)) bad(`${k}: on sheet ${hr.get(k)}, not a requirement of v1`);

// changes to the code, and their order
const mcDoc = read('2-design/model-changes.md'), mcRows = [...mcDoc.split('## 2.')[1].split('## 3.')[0].matchAll(/^\| (MC-\d+[a-z]?)( \(after v1[^)]*\))? \|.*$/gm)].map(m => ({ id: m[1], later: !!m[2], steps: [...cellsOf(m[0]).at(-1).matchAll(/\[(\w+)\]/g)].map(x => x[1]), all: /every step \|$/.test(m[0]) })), mc = inSteps('mc');
for (const x of mcRows) { const s = mc.get(x.id) || []; if (x.later || x.all) { if (s.length) bad(`${x.id}: on ${s}, but it is ${x.later ? 'after v1' : 'in every step'}`); continue; } if (!s.length) bad(x.id + ': in no step'); if ([...s].sort().join() !== [...new Set(x.steps)].sort().join()) bad(`${x.id}: model-changes.md says ${x.steps}, the sheets ${s}`); }
for (const k of mc.keys()) if (!mcRows.some(x => x.id === k)) bad(`${k}: on ${mc.get(k)}, not in model-changes.md`);
for (const m of mcDoc.split('## 3.')[1].matchAll(/^\| (MC-[^|]*) \| (MC-[^|]*) \|/gm)) for (const a of m[1].split(', ')) for (const b of m[2].split(', ')) { const first = (x, skip) => Math.min(...(mc.get(x) || []).filter(s => !(skip && s === 'H1b')).map(at)); if (first(a) > first(b, b === 'MC-54')) bad(`${a} must come before ${b}: ${ORDER[first(a)]} is after ${ORDER[first(b)]}`); }

// items of the areas, functions of the register
const LATER = new Set(['AS-03', 'AS-04', 'RT-02', 'CK-01', 'CK-02', 'CK-03', 'DE-01', 'DE-02', 'DE-03', 'DE-04', 'DE-05', 'HD-03', 'OU-03']), items = new Set(ls('3-areas').flatMap(f => [...read('3-areas/' + f).matchAll(/^\*\*([A-Z]{2}-\d+[a-z]?)/gm)].map(m => m[1]))), it = inSteps('items');
for (const k of items) if (!it.has(k) && !LATER.has(k)) bad(`${k}: read by no step`); for (const [k, s] of it) { if (!items.has(k)) bad(`${k}: on ${s}, in no area`); if (s.length > 1) bad(`${k}: on ${s.join(' and ')}`); }
const fs0 = [...read('features.md').matchAll(/^\| (F-\d+) \|/gm)].map(m => m[1]), ff = inSteps('f'); for (const k of fs0) if (!ff.has(k) && !['F-33', 'F-34', 'F-51'].includes(k)) bad(k + ': built by no step'); for (const [k, s] of ff) if (!fs0.includes(k) || s.length > 1) bad(`${k}: on ${s.join(' and ')}`);

// what a file names exists: links, decisions, questions, requirements, changes
const dec = new Set([...read('decisions.md').matchAll(/^\| (D-H\d+) \|/gm)].map(m => m[1])), files = ['README.md', 'plan.md', 'acceptance.md', 'features.md', 'open-questions.md', ...['1-overview', '2-design', '3-areas', 'steps', 'adr'].flatMap(d => ls(d).map(f => d + '/' + f))];
for (const f of files) { const s = read(f); for (const m of s.matchAll(/\]\(([^)#\s]+)(#[^)]*)?\)/g)) if (!/^https?:/.test(m[1]) && !fs.existsSync(path.join(dir, path.dirname(f), m[1]))) bad(`${f}: link to ${m[1]}`);
  for (const m of new Set(s.match(/D-H\d+/g) || [])) if (!dec.has(m)) bad(`${f}: ${m} is no decision`); for (const m of new Set(s.match(/HR-\d+/g) || [])) if (!known.has(m)) bad(`${f}: ${m} is no requirement`); for (const m of new Set(s.match(/MC-\d+[a-z]?/g) || [])) if (!mcRows.some(x => x.id === m)) bad(`${f}: ${m} is no change`); }

// tests: [Trait("Harness", "HR-60")]
const found = new Set(), walk = d => { for (const e of fs.readdirSync(d, { withFileTypes: true })) if (e.isDirectory()) { if (!['bin', 'obj', 'TestResults'].includes(e.name)) walk(path.join(d, e.name)); } else if (e.name.endsWith('.cs')) for (const m of fs.readFileSync(path.join(d, e.name), 'utf8').matchAll(/Trait\("Harness", "([A-Z]+-\d+)"\)/g)) found.add(m[1]); }; walk(path.join(dir, '..', '..', 'tests'));
const tested = s => s.hr.filter(([k]) => found.has(k)).length, need = s => s.hr.filter(([k]) => (v1.find(x => x.id === k) || { check: '' }).check.includes('T')).length;
for (const s of Object.values(steps)) if (['Built', 'Accepted'].includes(s.status)) for (const [k] of s.hr) if ((v1.find(x => x.id === k) || { check: '' }).check.includes('T') && !found.has(k)) bad(`${s.id} is built, but no test carries ${k}`);

const next = ORDER.map(i => steps[i]).filter(Boolean).find(s => ['Not started', 'Building'].includes(s.status)), n = k => ORDER.filter(i => steps[i] && steps[i].status === k).length, MILES = read('plan.md').split(/^## (?=Milestone)/m).slice(1).map(x => [x.split('\n')[0], [...x.matchAll(/^\| \*\*\[(\w+)\]\(steps/gm)].map(m => m[1])]), group = i => (MILES.find(([, l]) => l.includes(i)) || ['Not in a milestone'])[0];
let st = `# Harness - where we are\n\nMade from the step sheets by \`node docs/harness/check-docs.mjs --write\`; change the sheet, not this file.\n\n**${n('Accepted')} accepted, ${n('Built')} built and waiting for the owner, ${n('Building')} being built, ${n('Not started')} to come.** Next: ${next ? `[${next.id}](steps/${next.id}.md) ${next.title}` : 'nothing'}.\n`, last = '';
for (const i of ORDER) { const s = steps[i]; if (!s) continue; if (group(i) !== last) { last = group(i); st += `\n## ${last}\n\n| Step | You can then | Status | Tasks | Requirements tested | Accepted |\n|---|---|---|---|---|---|\n`; } st += `| [${i}](steps/${i}.md) ${s.title} | ${s.see} | ${s.status} | ${s.boxes.join(' / ')} | ${need(s) ? tested(s) + ' / ' + need(s) : '-'} | ${s.gate} |\n`; }
if (process.argv.includes('--write')) fs.writeFileSync(path.join(dir, 'STATUS.md'), st); else if (!fs.existsSync(path.join(dir, 'STATUS.md')) || read('STATUS.md') !== st) bad('STATUS.md is not as the sheets say: run with --write');
console.log(errors.length ? errors.join('\n') : `${ORDER.length} steps; ${v1.length} requirements of v1 and ${mcRows.filter(x => !x.later).length} changes, each with its step; ${it.size} items, ${ff.size} functions; every name exists`);
process.exit(errors.length ? 1 : 0);
