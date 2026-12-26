// dcad harness mockup M1 - the model and the rules of docs/harness/2-design/derived-data.md §1-§5, and the commands.
// Every command takes one undo step (the whole state is kept, as a document snapshot is in dcad).
'use strict';
let S = null;
const undoStack = [], redoStack = [];

function parsePin(text) {
  const [dev, rest] = text.split(':');
  const i = rest.indexOf('.');
  return { dev, port: rest.slice(0, i), pin: rest.slice(i + 1) };
}
let SCENARIO = 'scratch'; // 'scratch' = the schematic only; 'example' = the harnesses of acceptance.md already made
// the machines the mockup can open: the demo machine (every case on two pages) and a real one of a real size (m2-telehandler.js adds itself)
const MACHINES = { demo: { name: 'demo machine', start: START } };
let MACHINE = 'demo';
function loadStart() {
  const M0 = MACHINES[MACHINE].start, s = JSON.parse(JSON.stringify(M0)); delete s.list;
  if (SCENARIO === 'example' && MACHINE === 'demo') {
    s.harnesses = JSON.parse(JSON.stringify(EXAMPLE.harnesses));
    for (const l of s.locations) l.harness = EXAMPLE.defaults[l.code] || null;
  }
  s.ends = {};
  s.wires = M0.wires.map((w, i) => ({ id: 'w' + (i + 1), num: w[0], ...(w[6] ? { type: w[6] } : {}), a: parsePin(w[1]), b: parsePin(w[2]),
    color: w[3], csa: w[4], signal: w[5], gland: null, hand: null }));
  s.nextWire = s.wires.length + 1;
  s.nextHarness = s.harnesses.length + 1;
  s.topo = {}; s.other = {}; s.nextNode = 1;
  return s;
}
function reset(scenario, machine) { if (machine) MACHINE = machine; if (scenario) SCENARIO = scenario; S = loadStart(); undoStack.length = 0; redoStack.length = 0; }
function run(description, change) {
  const before = JSON.stringify(S);
  const result = change();
  if (result === false) { S = JSON.parse(before); return false; }
  undoStack.push({ description, state: before });
  redoStack.length = 0;
  return true;
}
function undo() { const u = undoStack.pop(); if (!u) return null; redoStack.push({ description: u.description, state: JSON.stringify(S) }); S = JSON.parse(u.state); return u.description; }
function redo() { const r = redoStack.pop(); if (!r) return null; undoStack.push({ description: r.description, state: JSON.stringify(S) }); S = JSON.parse(r.state); return r.description; }

// ---- lookups
const dev = tag => S.devices.find(d => d.tag === tag);
const harness = id => S.harnesses.find(h => h.id === id);
const htag = id => (harness(id) || {}).tag || '?';
const endKey = (d, p) => d + '.' + p;
const endOf = pin => endKey(pin.dev, pin.port);
const portKind = (d, p) => (dev(d).ports || {})[p];
const takesHarness = key => { const [d, p] = key.split('.'); return portKind(d, p) === 'connector'; };
function cabinetOf(tag) { const d = dev(tag); return d && d.cabinet ? d.cabinet : null; }
function locationOf(tag) { const d = dev(tag); if (!d) return null; if (d.loc) return d.loc; return d.cabinet ? locationOf(d.cabinet) : null; }
// where one port lies: an inline connector's halves may sit in two places
function portLocation(tag, port) { const d = dev(tag); return (d && (d.portLoc || {})[port]) || locationOf(tag); }
const locDefault = code => { const l = S.locations.find(x => x.code === code); return l ? l.harness : null; };
const cabinetHarness = cab => { const h = S.harnesses.find(x => x.cabinet === cab); return h ? h.id : null; };
const handOf = key => (S.ends[key] || {}).hand || null;
function connectorEnds() {
  const out = [];
  for (const d of S.devices) for (const p of Object.keys(d.ports)) if (d.ports[p] === 'connector') out.push(endKey(d.tag, p));
  return out;
}
const wiresAt = key => S.wires.filter(w => endOf(w.a) === key || endOf(w.b) === key);

// ---- derived-data §2, steps 1-3 (step 4 below)
function endHarness13(key) {
  const [d, p] = key.split('.');
  const hand = handOf(key);
  if (hand) return { h: hand, src: 'hand', why: 'by hand' };
  const device = dev(d), cab = cabinetOf(d), side = (device.side || {})[p];
  if (cab && cabinetHarness(cab) && side !== 'outside') return { h: cabinetHarness(cab), src: 'cabinet', why: 'from cabinet ' + cab };
  const loc = portLocation(d, p);
  if (loc && locDefault(loc)) return { h: locDefault(loc), src: 'location', why: 'from location ' + locName(loc) };
  return { h: null, src: 'none', why: 'unassigned' };
}
const locName = code => (S.locations.find(l => l.code === code) || { name: code }).name;

// ---- derived-data §3, with the wall rule found in mockup M1: an end inside a cabinet the wire leaves decides nothing
// by proposal (only a harness put by hand on its housing counts); the outside end decides, and the wire is flagged.
function insideOf(pin) { const d = dev(pin.dev); if (!d || (d.side || {})[pin.port] === 'outside') return null; return cabinetOf(pin.dev); }
function wallOf(w) { const ia = insideOf(w.a), ib = insideOf(w.b); return ia !== ib ? (ia || ib) : null; }
function wireHarness(w) {
  const wall = wallOf(w);
  const r = wireHarnessCore(w, wall);
  if (wall) r.wall = wall;
  return r;
}
// a wall wire enters its cabinet through the gland it goes through on the harness (w.gland, studio-glands.js), else through the wall as it is
const entryKey = (w, wall) => 'cab:' + wall + (w.gland ? '/' + w.gland : '');
// what a wire's end is on a harness drawing: the connector / stud / ground point it is on, or the gland it enters by
function placedKey(w, pin) { const wall = wallOf(w); return wall && insideOf(pin) === wall ? entryKey(w, wall) : endOf(pin); }
function isPlaced(h, key) {
  const t = (S.topo || {})[h]; if (!t) return false;
  if (!key.startsWith('cab:') && takesHarness(key)) { const e = S.ends[key]; return !!(e && e.node && t.nodes[e.node]); }
  const n = ((S.other || {})[h] || {})[key]; return !!(n && t.nodes[n]);
}
// a wire with no housing to decide (stud to stud, a gland to a stud) is in the harness whose drawing holds both its ends
// (Harness Studio: placing the parts on the drawing is the assignment)
function placedIn(w) { for (const h of Object.keys(S.topo || {})) if (harness(h) && isPlaced(h, placedKey(w, w.a)) && isPlaced(h, placedKey(w, w.b))) return h; return null; }
function wireHarnessCore(w, wall) {
  if (w.hand) return { h: w.hand, src: 'hand', why: 'by hand' };
  const counts = pin => !wall || insideOf(pin) !== wall;
  const found = [];
  for (const pin of [w.a, w.b]) {
    const e = endOf(pin); if (!takesHarness(e)) continue;
    const r = endHarness13(e); if (!r.h) continue;
    if (!counts(pin) && r.src !== 'hand') continue;
    if (!found.some(f => f.h === r.h)) found.push({ h: r.h, end: e });
  }
  if (found.length === 1) return { h: found[0].h, src: 'housing', why: 'from ' + found[0].end };
  if (found.length === 2) return { h: null, src: 'cross', why: 'between ' + htag(found[0].h) + ' and ' + htag(found[1].h), cross: [found[0].h, found[1].h], crossEnds: [found[0].end, found[1].end] };
  const ph = placedIn(w); if (ph) return { h: ph, src: 'placed', why: 'both ends on its drawing' };
  const ca = cabinetOf(w.a.dev), cb = cabinetOf(w.b.dev);
  if (!wall && ca && ca === cb && cabinetHarness(ca)) return { h: cabinetHarness(ca), src: 'cabinet', why: 'both ends in ' + ca };
  const defs = [...new Set([w.a, w.b].filter(counts).map(p => portLocation(p.dev, p.port)).map(l => l && locDefault(l)).filter(Boolean))];
  if (defs.length === 1) return { h: defs[0], src: 'location', why: wall ? 'location of the end outside ' + wall : 'location default' };
  if (defs.length === 2) return { h: null, src: 'none', why: 'locations disagree (' + defs.map(htag).join(' / ') + ')' };
  return { h: null, src: 'none', why: wall ? 'only its end inside ' + wall + ' says something' : 'nothing decides' };
}
// ---- derived-data §2 step 4
function endHarness(key) {
  const r = endHarness13(key);
  if (r.h) return r;
  const ws = wiresAt(key);
  if (!ws.length) return r;
  const hs = ws.map(w => wireHarness(w).h);
  if (hs.every(Boolean) && new Set(hs).size === 1) return { h: hs[0], src: 'wires', why: 'from its wires' };
  return r;
}

// ---- derived-data §5: runs through inline-type functions, one wire on each side of a cavity
function inlineDevices() { return S.devices.filter(d => d.inline); }
function runOf(w) {
  const seen = new Set([w.id]); const queue = [w];
  while (queue.length) {
    const cur = queue.pop();
    for (const end of [cur.a, cur.b]) {
      const d = dev(end.dev); if (!d.inline) continue;
      const other = end.port === d.inline.M ? d.inline.F : end.port === d.inline.F ? d.inline.M : null; if (!other) continue;
      const here = S.wires.filter(x => [x.a, x.b].some(e => e.dev === end.dev && e.port === end.port && e.pin === end.pin));
      const there = S.wires.filter(x => [x.a, x.b].some(e => e.dev === end.dev && e.port === other && e.pin === end.pin));
      if (here.length !== 1 || there.length !== 1) continue;
      if (!seen.has(there[0].id)) { seen.add(there[0].id); queue.push(there[0]); }
    }
  }
  return S.wires.filter(x => seen.has(x.id));
}
const pieceLabel = w => { const r = wireHarness(w); return (r.h ? htag(r.h) : '?') + '-' + w.num; };
const pinText = p => p.dev + ':' + p.port + '.' + p.pin;

// ---- issues
function issues() {
  const between = {}, unassigned = [], walls = {};
  for (const w of S.wires) {
    const r = wireHarness(w);
    if (r.src === 'cross') { const k = r.cross.map(htag).sort().join(' ⇄ '); (between[k] = between[k] || { pair: r.cross, wires: [] }).wires.push(w); }
    else if (!r.h) unassigned.push(w);
    if (r.wall && r.src !== 'hand' && r.src !== 'cross' && r.src !== 'placed') { // placed = its gland is on the drawing: decided
      const out = r.h || ''; const k = r.wall + '|' + out;
      (walls[k] = walls[k] || { cabinet: r.wall, outside: r.h, wires: [] }).wires.push(w);
    }
  }
  const ends = connectorEnds().filter(k => wiresAt(k).length && !endHarness(k).h);
  return { between, unassigned, ends, walls };
}

// ---- commands
function cmdSetEnds(keys, h) {
  return run(h ? `Set harness ${htag(h)} on ${keys.length} end(s)` : `Use proposal on ${keys.length} end(s)`, () => {
    for (const k of keys) { S.ends[k] = Object.assign({}, S.ends[k], { hand: h }); }
  });
}
function cmdSetWires(ids, h) {
  return run(h ? `Put ${ids.length} wire(s) in ${htag(h)}` : `Computed harness on ${ids.length} wire(s)`, () => {
    for (const w of S.wires) if (ids.includes(w.id)) w.hand = h;
  });
}
// One step: the harness, the locations whose connectors it takes (their default harness), and, if asked, its draft drawing.
function cmdNewHarness(f) {
  let id = null;
  run('New harness ' + f.tag, () => {
    id = 'h' + S.nextHarness++;
    const used = new Set(S.harnesses.map(h => h.color));
    const color = HARNESS_COLORS.find(c => !used.has(c)) || HARNESS_COLORS[S.harnesses.length % HARNESS_COLORS.length];
    S.harnesses.push({ id, tag: f.tag, name: f.name, pn: f.pn || '', topology: f.topology, cabinet: f.cabinet || null, color });
    if (f.cabinet) for (const h of S.harnesses) if (h.id !== id && h.cabinet === f.cabinet) h.cabinet = null;
    for (const code of f.locations || []) S.locations.find(l => l.code === code).harness = id;
    for (const k of f.ends || []) S.ends[k] = Object.assign({}, S.ends[k], { hand: id });
    if (f.draft && f.topology && typeof draftBody === 'function') draftBody(id);
  });
  return id;
}
// where a connector is found on the schematic: in a cabinet, else in a location, else nowhere
function groupOf(key) { const [d, p] = key.split('.'); const c = cabinetOf(d); if (c) return 'cab:' + c; return 'loc:' + (portLocation(d, p) || '-'); }
function groupName(g) { if (g.startsWith('cab:')) return 'Cabinet ' + g.slice(4); const c = g.slice(4); return c === '-' ? 'No location' : locName(c); }
function wiresInside(cab) { return S.wires.filter(w => insideOf(w.a) === cab && insideOf(w.b) === cab); }
function harnessName(codes) { const n = codes.map(locName); return (n.length > 1 ? n.slice(0, -1).join(', ') + ' and ' + n[n.length - 1].toLowerCase() : n[0] || '') + (n.length ? ' harness' : ''); }
function cmdUpdateHarness(id, f) {
  return run('Edit harness ' + htag(id), () => {
    if (f.tag !== undefined && S.harnesses.some(h => h.id !== id && h.tag === f.tag)) return false;
    if (f.cabinet) for (const h of S.harnesses) if (h.id !== id && h.cabinet === f.cabinet) h.cabinet = null;
    Object.assign(harness(id), f);
  });
}
function cmdDeleteHarness(id) {
  return run('Delete harness ' + htag(id), () => {
    for (const k of Object.keys(S.ends)) if (S.ends[k].hand === id) S.ends[k].hand = null;
    for (const w of S.wires) if (w.hand === id) w.hand = null;
    for (const l of S.locations) if (l.harness === id) l.harness = null;
    S.harnesses = S.harnesses.filter(h => h.id !== id);
  });
}
function cmdLocationDefault(code, h) {
  return run(`Default harness of ${locName(code)}`, () => { S.locations.find(l => l.code === code).harness = h || null; });
}
function nextTag(prefix) { let i = 1; while (S.devices.some(d => d.tag === prefix + i) || S.harnesses.some(h => h.tag === prefix + i)) i++; return prefix + i; }
// plan: { tag, isNew, cavities, hA, hB, rows: [{ wire, cavity }] } - hA faces half M
function sideOfHarness(w, h) {
  const cab = (harness(h) || {}).cabinet;
  if (cab) { if (insideOf(w.a) === cab) return 'a'; if (insideOf(w.b) === cab) return 'b'; }
  const ea = endOf(w.a), eb = endOf(w.b);
  const ha = takesHarness(ea) ? endHarness13(ea).h : null, hb = takesHarness(eb) ? endHarness13(eb).h : null;
  if (ha === h) return 'a'; if (hb === h) return 'b';
  const la = locDefault(portLocation(w.a.dev, w.a.port)), lb = locDefault(portLocation(w.b.dev, w.b.port));
  if (la === h) return 'a'; if (lb === h) return 'b';
  return 'a';
}
function cmdInsertInline(plan) {
  return run(`Insert inline connector ${plan.tag} (${plan.rows.length} wire(s))`, () => {
    let d = dev(plan.tag);
    if (plan.isNew) {
      d = { tag: plan.tag, desc: 'Inline connector, ' + (plan.housing || plan.cavities + ' cavities'), ports: { M: 'connector', F: 'connector' }, inline: { M: 'M', F: 'F', cavities: plan.cavities }, isInline: true };
      S.devices.push(d);
      S.ends[endKey(plan.tag, 'M')] = { hand: plan.hA };
      S.ends[endKey(plan.tag, 'F')] = { hand: plan.hB };
    } else {
      if (endHarness13(endKey(d.tag, d.inline.M)).h !== plan.hA) S.ends[endKey(d.tag, d.inline.M)] = { hand: plan.hA };
      if (endHarness13(endKey(d.tag, d.inline.F)).h !== plan.hB) S.ends[endKey(d.tag, d.inline.F)] = { hand: plan.hB };
    }
    for (const row of plan.rows) {
      const w = S.wires.find(x => x.id === row.wire);
      const side = sideOfHarness(w, plan.hA);
      const near = side === 'a' ? w.a : w.b, far = side === 'a' ? w.b : w.a;
      const n = String(row.cavity);
      const second = Object.assign({}, w, { id: 'w' + S.nextWire++, a: { dev: d.tag, port: d.inline.F, pin: n }, b: far, hand: null });
      Object.assign(w, { a: near, b: { dev: d.tag, port: d.inline.M, pin: n }, hand: null });
      S.wires.push(second);
    }
  });
}
// the joins a removal makes: per cavity with one wire each side
function joinsOf(tag) {
  const d = dev(tag); const out = [];
  for (let n = 1; n <= d.inline.cavities; n++) {
    const on = port => S.wires.filter(x => [x.a, x.b].some(e => e.dev === tag && e.port === port && e.pin === String(n)));
    const m = on(d.inline.M), f = on(d.inline.F);
    if (m.length === 1 && f.length === 1) out.push({ cavity: n, m: m[0], f: f[0] });
    else if (m.length || f.length) out.push({ cavity: n, branch: true, m, f });
  }
  return out;
}
const farEnd = (w, tag) => w.a.dev === tag ? w.b : w.a;
function cmdRemoveInline(tag, keepF) { // keepF: { 'cavity:field': true } = take the F side's value
  const d = dev(tag);
  return run(d.isInline ? `Remove inline connector ${tag}` : `Take wires out of ${tag}`, () => {
    for (const j of joinsOf(tag)) {
      if (j.branch) continue;
      const pick = f => (keepF[j.cavity + ':' + f] ? j.f : j.m)[f];
      Object.assign(j.m, { a: farEnd(j.m, tag), b: farEnd(j.f, tag), color: pick('color'), csa: pick('csa'), hand: null });
      S.wires = S.wires.filter(x => x.id !== j.f.id);
    }
    if (d.isInline) { if (S.wires.some(x => x.a.dev === tag || x.b.dev === tag)) return false; S.devices = S.devices.filter(x => x.tag !== tag); delete S.ends[tag + '.M']; delete S.ends[tag + '.F']; }
  });
}
function cmdUpdateWire(id, f) {
  const w = S.wires.find(x => x.id === id);
  return run('Edit wire ' + w.num, () => {
    if (f.num !== undefined) { const r = runOf(w); if (S.wires.some(x => x.num === f.num && !r.includes(x))) return false; for (const x of r) x.num = f.num; }
    if (f.color !== undefined) w.color = f.color;
    if (f.csa !== undefined) w.csa = Number(f.csa);
  });
}
function cmdPutInCabinet(tags, cab) {
  return run(cab ? `Put ${tags.length} device(s) in ${cab}` : `Take ${tags.length} device(s) out of the cabinet`, () => {
    for (const t of tags) { const d = dev(t); if (cab) { d.cabinet = cab; } else { d.loc = d.loc || locationOf(t); d.cabinet = null; } }
  });
}
reset();
