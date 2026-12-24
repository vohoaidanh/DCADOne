// dcad Harness Studio - mockup S1 (docs/harness/ui/studio-proposal.md). One page: build a harness while seeing it.
// The model and its rules are m1-model.js (the same as the other mockups); this file is the page: parts, quick start,
// placing, the drawing, the checklist, the schematic preview. Every change is one undo step (run); M counts what the
// engineer did, to compare ways of working (operations, page switches, time).
'use strict';
const $ = s => document.querySelector(s);
const esc = s => String(s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]);
const DRAFT = 500, ALLOW = 50, STEP = 5, KB = 1.25;
const OD = { 0.5: 1.6, 0.75: 1.9, 1: 2.1, 1.5: 2.4, 2.5: 3.0, 4: 3.7, 6: 4.3, 10: 5.6, 16: 7.0, 25: 8.6, 35: 9.9, 50: 11.8, 70: 14.0 };
const WIRE_RGB = { SH: '#9aa5b1', RD: '#d62828', BK: '#1b1b1b', BN: '#7f4f24', WH: '#ffffff', YE: '#f2c94c', GN: '#2b9348', BU: '#1d4ed8', GY: '#8d99ae', OG: '#f77f00', VT: '#7b2cbf', PK: '#f4a6c6' };
const ST = { h: null, sel: null, view: {}, tool: 'select', from: null, open: {}, search: '', hi: null, drag: null, dragItem: null, overlayPage: 0 };
const M = { ops: 0, switches: 0, views: 0, t0: null };
// extension points of the page (studio-proposal §6): a feature adds to these lists from its own file, never edits the page.
// layers(h, ctx) -> { under, over } markup; itemSections(k, h) / segSections(sid, h) / harnessSections(h) -> markup;
// checks(h, p, ck) -> checklist lines; palette(h) -> left-panel markup; steps(h) -> [[state, label, value]];
// toolbar(h) -> buttons; drags(e, h) -> { apply(dx, dy), description } | null; drops(h, payload, at) -> true when taken;
// onSplit(h, oldSeg, newSeg); keys[letter](e)
const EXT = { schClick: null, schBar: null, tabBadges: [], cableOf: null, harnessTop: [], layers: [], itemSections: [], segSections: [], harnessSections: [], checks: [], palette: [], steps: [], toolbar: [], drags: [], drops: [], onSplit: [], keys: {} };

// ================= model helpers (the page's view of m1-model.js)
// two steps the engineer did as one (make a harness by dropping its first part) become one undo step and one operation
function mergeLast(description) { const last = undoStack.pop(), prev = undoStack[undoStack.length - 1]; if (!last || !prev) { if (last) undoStack.push(last); return; } prev.description = description; M.ops--; }
function tick() { M.ops++; if (!M.t0) M.t0 = Date.now(); }
function cmd(description, change) { const ok = run(description, change); if (ok) tick(); return ok; }
const topo = h => { S.topo[h] = S.topo[h] || { nodes: {}, segs: {} }; S.other[h] = S.other[h] || {}; return S.topo[h]; };
function addHarness(f) {
  const id = 'h' + S.nextHarness++, used = new Set(S.harnesses.map(x => x.color));
  const color = HARNESS_COLORS.find(c => !used.has(c)) || '#888';
  S.harnesses.push({ id, tag: f.tag, name: f.name, pn: '', topology: f.topology !== false, cabinet: f.cabinet || null, color });
  return id;
}
// the parts a harness is made of: connectors (and the outside half of a wall connector, each half of an inline connector),
// studs, ground points, splices that have wires, and the glands wires pass into a cabinet. What lies inside a cabinet is
// its own wiring, not a part here.
function allItems() {
  const out = [];
  for (const d of S.devices) for (const p of Object.keys(d.ports)) {
    if (d.cabinet && (d.side || {})[p] !== 'outside') continue;
    const k = endKey(d.tag, p); if (wiresAt(k).length) out.push(k);
  }
  const gl = new Set(); for (const w of S.wires) { const wall = wallOf(w); if (wall) gl.add(entryKey(w, wall)); }
  return out.concat([...gl]);
}
function itemKind(k) { if (k.startsWith('cab:')) return 'gland'; const [d, p] = k.split('.'); return portKind(d, p); }
function label(k) {
  if (k.startsWith('cab:')) { const [c, g] = k.slice(4).split('/'); return c + ' ' + (g || 'entry'); }
  const [d, p] = k.split('.'), dv = dev(d);
  return itemKind(k) === 'connector' || Object.keys(dv.ports).length > 1 ? d + '.' + p : d;
}
function itemDesc(k) {
  if (k.startsWith('cab:')) return 'Gland in the wall of ' + k.slice(4).split('/')[0];
  const [d, p] = k.split('.'), dv = dev(d);
  return dv.desc + ((dv.side || {})[p] ? ' · ' + dv.side[p] + ' half' : dv.inline ? ' · half ' + p : '');
}
function itemPlace(k) { if (k.startsWith('cab:')) return 'wall of ' + k.slice(4).split('/')[0]; const [d, p] = k.split('.'); return portLocation(d, p) || '-'; }
function placeName(k) { return k.startsWith('cab:') ? 'Main box wall' : locName(itemPlace(k)); }
function itemWires(k) {
  if (k.startsWith('cab:')) return S.wires.filter(w => { const wall = wallOf(w); return wall && entryKey(w, wall) === k; });
  return wiresAt(k).filter(w => placedKey(w, endOf(w.a) === k ? w.a : w.b) === k);
}
// the part at the other end of a wire, seen from part k; null when that end lies inside a cabinet (its own wiring)
function otherOf(w, k) {
  const ka = placedKey(w, w.a), kb = placedKey(w, w.b), pin = ka === k ? w.b : w.a, o = ka === k ? kb : ka;
  if (!o.startsWith('cab:') && insideOf(pin)) return null; return o;
}
function nodeOfItem(h, k) {
  const t = topo(h);
  if (itemKind(k) === 'connector') { const e = S.ends[k]; return e && e.node && t.nodes[e.node] ? e.node : null; }
  const n = S.other[h][k]; return n && t.nodes[n] ? n : null;
}
function placedItems(h) { return allItems().filter(k => nodeOfItem(h, k)); }
function itemsAt(h, n) { return allItems().filter(k => nodeOfItem(h, k) === n); }
function placedHarnesses(k) { return S.harnesses.filter(x => x.topology && nodeOfItem(x.id, k)).map(x => x.id); }
function ownerOf(k) { return itemKind(k) === 'connector' ? endHarness(k).h : null; } // connectors belong to one harness
const wiresOfH = h => S.wires.filter(w => wireHarness(w).h === h);
// parts wired to what h holds and not on its drawing yet (connectors of another harness are not offered)
function frontier(h) {
  const placed = new Set(placedItems(h));
  // through a wire that is in no harness yet or in h, and not only through a ground point (shared by harnesses: what else
  // is wired to it usually belongs to another harness - listed apart, see viaGround)
  return allItems().filter(k => !placed.has(k) && !(ownerOf(k) && ownerOf(k) !== h) && itemWires(k).some(w => { const o = otherOf(w, k), wh = wireHarness(w).h; return o && placed.has(o) && itemKind(o) !== 'ground' && (!wh || wh === h); }));
}
function viaGround(h) {
  const placed = new Set(placedItems(h)), fr = new Set(frontier(h));
  return allItems().filter(k => !placed.has(k) && !fr.has(k) && !(ownerOf(k) && ownerOf(k) !== h) && itemWires(k).some(w => { const o = otherOf(w, k), wh = wireHarness(w).h; return o && placed.has(o) && itemKind(o) === 'ground' && (!wh || wh === h); }));
}

// ---- quick start: whole harnesses proposed from the schematic. Grow from where a harness meets something else (a gland in
// a cabinet wall, the outside half of a wall connector, a half of an inline connector) along the wires; connectors,
// studs and splices carry on, ground points (shared by harnesses) and glands end it, a mating half is never crossed.
function grow(seed, blocked) {
  const set = new Set([seed]), order = [seed], q = [seed];
  while (q.length) {
    const k = q.shift(), kind = itemKind(k);
    if (k !== seed && (kind === 'ground' || kind === 'gland')) continue;
    const next = itemWires(k).map(w => otherOf(w, k)).filter(Boolean);
    if (kind === 'stud') { const [d] = k.split('.'); for (const p of Object.keys(dev(d).ports)) { const s2 = endKey(d, p); if (s2 !== k && wiresAt(s2).length && ['stud', 'ground'].includes(dev(d).ports[p])) next.push(s2); } }
    for (const o of next) { if (set.has(o) || blocked(o)) continue; set.add(o); order.push(o); q.push(o); }
  }
  return order;
}
function suggestions() {
  const out = [], items = allItems();
  for (const c of S.devices.filter(d => d.isCabinet)) { const n = wiresInside(c.tag).length; if (n && !cabinetHarness(c.tag)) out.push({ kind: 'cabinet', cab: c.tag, name: 'Main box ' + c.tag + ' wiring', wires: n }); }
  const blocked = k => itemKind(k) === 'connector' && !!ownerOf(k);
  const seeds = items.filter(k => k.startsWith('cab:') && !placedHarnesses(k).length)
    .concat(items.filter(k => { if (k.startsWith('cab:') || blocked(k)) return false; const [d, p] = k.split('.'), dv = dev(d); return (dv.side || {})[p] === 'outside' || (dv.inline && !dv.cabinet); }));
  const covered = new Set();
  for (const s of seeds) {
    if (covered.has(s)) continue;
    const order = grow(s, blocked); if (order.length < 2) continue;
    order.forEach(k => { if (itemKind(k) === 'connector' || k.startsWith('cab:')) covered.add(k); });
    const set = new Set(order);
    const wires = S.wires.filter(w => set.has(placedKey(w, w.a)) && set.has(placedKey(w, w.b)) && !(insideOf(w.a) && insideOf(w.b)));
    const codes = [...new Set(order.filter(k => !k.startsWith('cab:') && itemKind(k) !== 'ground').map(itemPlace).filter(c => c && c !== '-'))];
    const edges = order.filter(k => k.startsWith('cab:') || itemKind(k) === 'ground' || !!dev(k.split('.')[0]).inline);
    out.push({ kind: 'harness', seed: s, items: order, wires: wires.length, name: harnessName(codes) || 'Harness', edges });
  }
  return out;
}

// ---- building the drawing
function newNode(h, p) { const id = 'n' + S.nextNode++; topo(h).nodes[id] = { id, x: Math.round(p.x), y: Math.round(p.y) }; return id; }
function addSeg(h, a, b, len) { const id = 's' + S.nextNode++; topo(h).segs[id] = { id, a, b, len: len || DRAFT, check: !len }; return id; }
const segPts = (t, s) => [t.nodes[s.a], ...(s.bends || []), t.nodes[s.b]];
const neighbours = (h, n) => Object.values(topo(h).segs).filter(s => s.a === n || s.b === n).map(s => s.a === n ? s.b : s.a);
const segBetween = (h, a, b) => Object.values(topo(h).segs).find(s => (s.a === a && s.b === b) || (s.a === b && s.b === a));
function putItem(h, k, n) { if (itemKind(k) === 'connector') S.ends[k] = Object.assign({}, S.ends[k], { node: n, hand: h }); else S.other[h][k] = n; }
// split a bundle at the point nearest p (on a bent bundle, on the nearest piece); the real length is shared by the drawn length
function splitSeg(h, sid, p) {
  const t = topo(h), s = t.segs[sid], pts = segPts(t, s), spans = [];
  let bi = 0, bt = 0.5, bd = Infinity;
  for (let i = 0; i < pts.length - 1; i++) {
    const a = pts[i], b = pts[i + 1], dx = b.x - a.x, dy = b.y - a.y, L = dx * dx + dy * dy || 1; spans.push(Math.sqrt(L));
    const tt = Math.max(0, Math.min(1, ((p.x - a.x) * dx + (p.y - a.y) * dy) / L)), d = Math.hypot(a.x + dx * tt - p.x, a.y + dy * tt - p.y);
    if (d < bd) { bd = d; bi = i; bt = tt; }
  }
  if (pts.length === 2) bt = Math.max(0.15, Math.min(0.85, bt));
  const a = pts[bi], b = pts[bi + 1], total = spans.reduce((x, y) => x + y, 0) || 1;
  const frac = Math.max(0.1, Math.min(0.9, (spans.slice(0, bi).reduce((x, y) => x + y, 0) + spans[bi] * bt) / total));
  const n = newNode(h, { x: a.x + (b.x - a.x) * bt, y: a.y + (b.y - a.y) * bt });
  const l1 = Math.min(Math.max(STEP, Math.round(s.len * frac / STEP) * STEP), s.len - STEP), bends = s.bends || [];
  const s2 = { id: 's' + S.nextNode++, a: n, b: s.b, len: s.len - l1, check: s.check, bends: bends.slice(bi) };
  s.b = n; s.len = l1; s.bends = bends.slice(0, bi); t.segs[s2.id] = s2;
  EXT.onSplit.forEach(f => f(h, sid, s2.id));
  return n;
}
// ---- the shape of the drawing (owner 2026-12-24; Zuken E3.formboard: branch rotation). Positions are only the drawing.
function sideOf(h, n, cut) { const seen = new Set([n]), q = [n]; while (q.length) { const u = q.pop(); for (const m of neighbours(h, u)) { if (u === n && m === cut) continue; if (!seen.has(m)) { seen.add(m); q.push(m); } } } return seen; }
// the branch hanging at node n: n and everything beyond it, seen from the larger rest; pivot = the node it hangs from
function branchAt(h, n) {
  const ns = neighbours(h, n); if (!ns.length) return { nodes: new Set([n]), pivot: null };
  let parent = ns[0], best = -1; for (const m of ns) { const sz = sideOf(h, m, n).size; if (sz > best) { best = sz; parent = m; } }
  return { nodes: sideOf(h, n, parent), pivot: parent };
}
function attachedKeys(h, nodes) { const tb = topo(h).tables || {}; return Object.keys(tb).filter(k => nodes.has(nodeOfItem(h, k))); }
function moveNodes(h, nodes, dx, dy) {
  const t = topo(h);
  for (const id of nodes) { t.nodes[id].x += dx; t.nodes[id].y += dy; }
  for (const s of Object.values(t.segs)) if (nodes.has(s.a) && nodes.has(s.b)) (s.bends || []).forEach(q => { q.x += dx; q.y += dy; });
  for (const k of attachedKeys(h, nodes)) { t.tables[k].x += dx; t.tables[k].y += dy; }
}
function rotateNodes(h, nodes, pivot, deg) {
  const t = topo(h), P = t.nodes[pivot], c = Math.cos(deg * Math.PI / 180), sn = Math.sin(deg * Math.PI / 180);
  const rot = q => { const x = q.x - P.x, y = q.y - P.y; q.x = Math.round(P.x + x * c - y * sn); q.y = Math.round(P.y + x * sn + y * c); };
  for (const id of nodes) rot(t.nodes[id]);
  for (const s of Object.values(t.segs)) if (nodes.has(s.a) || nodes.has(s.b)) (s.bends || []).forEach(rot);
  for (const k of attachedKeys(h, nodes)) rot(t.tables[k]);
}
function turnSelected(deg) {
  const h = curH(), sel = ST.sel; if (!h || !sel) { toast('Select a part, a node or a bundle of the branch to turn'); return; }
  let n = sel.kind === 'node' ? sel.id : sel.kind === 'item' ? nodeOfItem(h, sel.id) : null;
  if (sel.kind === 'seg') { const sg = topo(h).segs[sel.id]; if (!sg) return; n = sideOf(h, sg.b, sg.a).size <= sideOf(h, sg.a, sg.b).size ? sg.b : sg.a; }
  const br = n && branchAt(h, n); if (!br || !br.pivot) { toast('That part hangs on nothing to turn about'); return; }
  cmd(`Turn branch ${deg > 0 ? '+' : ''}${deg}°`, () => rotateNodes(h, br.nodes, br.pivot, deg)); render();
}
// where a new branch hangs: a node with a part on it gets a breakout next to it, so parts stay at branch ends
function attachPoint(h, n, toward) {
  const t = topo(h); if (!itemsAt(h, n).length) return n;
  const nb = neighbours(h, n);
  if (!nb.length) { const N = t.nodes[n]; let dx = toward ? toward.x - N.x : 1, dy = toward ? toward.y - N.y : 0; const l = Math.hypot(dx, dy); if (!toward || l < 5) { dx = 1; dy = 0; } else { dx /= l; dy /= l; } const b = newNode(h, { x: N.x + dx * 90, y: N.y + dy * 90 }); addSeg(h, n, b); return b; }
  if (nb.length === 1) { const m = nb[0]; if (!itemsAt(h, m).length) return m; const s = segBetween(h, n, m), N = t.nodes[n], Mn = t.nodes[m]; return splitSeg(h, s.id, { x: (N.x + Mn.x) / 2, y: (N.y + Mn.y) / 2 }); }
  return n;
}
function freeSpot(h, a, dist) {
  const t = topo(h), A = t.nodes[a], used = neighbours(h, a).map(m => Math.atan2(t.nodes[m].y - A.y, t.nodes[m].x - A.x));
  let best = 0, gap = -1;
  for (let k = 0; k < 24; k++) { const ang = k * Math.PI / 12, g = Math.min(...used.map(u => Math.abs(Math.atan2(Math.sin(ang - u), Math.cos(ang - u)))), 9); if (g > gap + 1e-6) { gap = g; best = ang; } }
  return { x: A.x + Math.cos(best) * (dist || 150), y: A.y + Math.sin(best) * (dist || 150) };
}
function nearestNode(h, p) { let best = null, bd = Infinity; for (const n of Object.values(topo(h).nodes)) { const d = Math.hypot(n.x - p.x, n.y - p.y); if (d < bd) { bd = d; best = n.id; } } return best; }
function trunkStart(h) { const ns = Object.values(topo(h).nodes); return ns.length ? ns.sort((a, b) => neighbours(h, b.id).length - neighbours(h, a.id).length)[0].id : null; }
// a whole harness from a quick start: its first part at the start of a trunk, the others on branches, two per breakout
function layoutTrunk(h, items) {
  const x0 = 120, y0 = 300, n0 = newNode(h, { x: x0, y: y0 }); putItem(h, items[0], n0);
  let prev = n0; const rest = items.slice(1);
  for (let i = 0; i < Math.ceil(rest.length / 2); i++) {
    const bx = x0 + 170 + i * 190, b = newNode(h, { x: bx, y: y0 }); addSeg(h, prev, b); prev = b;
    rest.slice(i * 2, i * 2 + 2).forEach((k, j) => { const n = newNode(h, { x: bx + 70, y: y0 + (j ? 130 : -130) }); addSeg(h, b, n); putItem(h, k, n); });
  }
}
function buildFrom(sg) { const id = addHarness({ tag: nextTag('W'), name: sg.name }); topo(id); layoutTrunk(id, sg.items); return id; }
function generate(sg) {
  let id = null;
  cmd(sg.kind === 'cabinet' ? `Make ${sg.name}` : `Generate ${sg.name}`, () => { id = sg.kind === 'cabinet' ? addHarness({ tag: sg.cab + '-W', name: sg.name, topology: false, cabinet: sg.cab }) : buildFrom(sg); });
  return id;
}
// add one part: on a free open end it was dropped on; on a bundle it was dropped on (a new branch there); near where it was
// dropped (a branch from the nearest node); with + next to a part it is wired to. The first part of a harness stands alone.
function addItem(h, k, at) { return cmd(`Add ${label(k)} to ${htag(h)}`, () => placeBody(h, k, at)); }
// the body of adding a part, for commands that add parts as part of a bigger step (one undo step)
function placeBody(h, k, at) {
  {
    const t = topo(h); if (nodeOfItem(h, k)) return false;
    let n;
    if (at && at.node && !itemsAt(h, at.node).length && neighbours(h, at.node).length <= 1) n = at.node;
    else if (at && at.seg) { const m = splitSeg(h, at.seg, at.p); n = newNode(h, freeSpot(h, m, 130)); addSeg(h, m, n); }
    else if (!Object.keys(t.nodes).length) n = newNode(h, at && at.p ? at.p : { x: 300, y: 300 });
    else {
      let anchor;
      if (at && at.p) anchor = nearestNode(h, at.p);
      else { const wired = itemWires(k).map(w => otherOf(w, k)).filter(o => o && nodeOfItem(h, o)); anchor = wired.length ? nodeOfItem(h, wired[0]) : trunkStart(h); }
      const a = attachPoint(h, anchor, at && at.p), A = topo(h).nodes[a];
      let pos = at && at.p ? at.p : freeSpot(h, a);
      const d = Math.hypot(pos.x - A.x, pos.y - A.y); if (d < 130) pos = d < 1 ? freeSpot(h, a, 140) : { x: A.x + (pos.x - A.x) / d * 140, y: A.y + (pos.y - A.y) / d * 140 };
      n = newNode(h, pos); addSeg(h, a, n);
    }
    putItem(h, k, n); autoName(h);
  }
}
// a harness made empty takes its name from the places of its parts until the engineer names it
function autoName(h) { const x = harness(h); if (!x.autoName && x.name !== 'New harness') return; x.autoName = true; const codes = [...new Set(placedItems(h).filter(k => !k.startsWith('cab:') && itemKind(k) !== 'ground').map(itemPlace).filter(c => c && c !== '-'))]; x.name = harnessName(codes) || 'New harness'; }
function addAllWired(h) {
  const list = frontier(h); if (!list.length) return false;
  return cmd(`Add ${list.length} wired part${list.length > 1 ? 's' : ''} to ${htag(h)}`, () => {
    for (const k of list) {
      const wired = itemWires(k).map(w => otherOf(w, k)).filter(o => o && nodeOfItem(h, o));
      const a = attachPoint(h, wired.length ? nodeOfItem(h, wired[0]) : trunkStart(h));
      const n = newNode(h, freeSpot(h, a)); addSeg(h, a, n); putItem(h, k, n);
    }
    autoName(h);
  });
}
function removeItem(h, k) {
  return cmd(`Take ${label(k)} off ${htag(h)}`, () => {
    const n = nodeOfItem(h, k); if (!n) return false;
    if (itemKind(k) === 'connector') S.ends[k] = Object.assign({}, S.ends[k], { node: null, hand: null }); else delete S.other[h][k];
    pruneFrom(h, n);
  });
}
function pruneFrom(h, n) { // an empty open end left behind goes, and so does the bare stub it hung on
  const t = topo(h);
  while (n && t.nodes[n] && !itemsAt(h, n).length && neighbours(h, n).length <= 1) {
    const nb = neighbours(h, n)[0]; const s = nb && segBetween(h, n, nb); if (s) delete t.segs[s.id]; delete t.nodes[n]; n = nb;
  }
}
function newEmptyHarness() { let id; cmd('New harness', () => { id = addHarness({ tag: nextTag('W'), name: 'New harness' }); topo(id); }); return id; }

// ---- routing (routing.md): shortest path by length; cut length = path + 2 x allowance, rounded up
function shortest(h, from, to) {
  const t = topo(h); if (!from || !to) return null; if (from === to) return [];
  const dist = { [from]: 0 }, prev = {}, seen = new Set();
  for (;;) {
    let u = null; for (const n of Object.keys(dist)) if (!seen.has(n) && (u === null || dist[n] < dist[u])) u = n;
    if (u === null) return null; if (u === to) break; seen.add(u);
    for (const s of Object.values(t.segs)) { const v = s.a === u ? s.b : s.b === u ? s.a : null; if (!v || seen.has(v)) continue; const d = dist[u] + s.len; if (dist[v] === undefined || d < dist[v]) { dist[v] = d; prev[v] = s.id; } }
  }
  const path = []; let n = to; while (n !== from) { const s = t.segs[prev[n]]; path.unshift(s.id); n = s.a === n ? s.b : s.a; } return path;
}
function routes(h) {
  const t = topo(h);
  return wiresOfH(h).map(w => {
    const ka = placedKey(w, w.a), kb = placedKey(w, w.b), na = nodeOfItem(h, ka), nb = nodeOfItem(h, kb);
    const path = na && nb ? shortest(h, na, nb) : null;
    const why = !na || !nb ? [!na && label(ka), !nb && label(kb)].filter(Boolean).join(', ') + ' not on the drawing' : !path ? 'the bundles do not join' : null;
    const len = path ? path.reduce((s, id) => s + t.segs[id].len, 0) : null;
    return { w, path, why, cut: len === null ? null : Math.ceil((len + 2 * ALLOW) / STEP) * STEP, check: path ? path.some(id => t.segs[id].check) : false };
  });
}
// bundle diameter (routing.md): KB × √Σd² over what is in the bundle - a loose wire by its outer diameter, a cable once by
// its own (EXT.cableOf, studio-cables.js)
function bundles(rs) {
  const b = {};
  for (const r of rs) if (r.path) { const c = EXT.cableOf ? EXT.cableOf(r.w) : null;
    for (const id of r.path) { const x = b[id] = b[id] || { n: 0, sq: 0, wires: [], cables: new Set() }; x.n++; x.wires.push(r.w);
      if (c) { if (!x.cables.has(c.tag)) { x.cables.add(c.tag); x.sq += c.od * c.od; } } else x.sq += Math.pow(OD[r.w.csa] || 2, 2); } }
  for (const x of Object.values(b)) x.d = Math.round(KB * Math.sqrt(x.sq) * 10) / 10; return b;
}
function mates(h, n) { // the node of the other half of an inline connector whose halves are both on this drawing
  const out = []; for (const k of itemsAt(h, n)) { const [d, p] = k.split('.'), dv = dev(d); if (!dv || !dv.inline || dv.cabinet) continue; const o = endKey(d, p === dv.inline.M ? dv.inline.F : dv.inline.M), m = nodeOfItem(h, o); if (m) out.push(m); } return out;
}
function pieces(h) {
  const t = topo(h), seen = new Set(); let n = 0;
  for (const id of Object.keys(t.nodes)) { if (seen.has(id)) continue; n++; const q = [id]; seen.add(id); while (q.length) { const u = q.pop(); for (const v of neighbours(h, u).concat(mates(h, u))) if (!seen.has(v)) { seen.add(v); q.push(v); } } }
  return n;
}
function progress(h) {
  const t = topo(h), rs = routes(h), placed = placedItems(h), fr = frontier(h);
  const outside = rs.filter(r => !r.path && r.why && r.why.endsWith('not on the drawing'));
  const cross = S.wires.filter(w => { const r = wireHarness(w); return r.src === 'cross' && r.cross.includes(h); });
  return { placed: placed.length, fr, toType: Object.values(t.segs).filter(s => s.check).length, segs: Object.keys(t.segs).length, rs, routed: rs.filter(r => r.path).length, outside, cross, pieces: pieces(h) };
}

// ================= view
const chip = h => h ? `<span class="hchip"><i style="background:${harness(h).color}"></i>${esc(htag(h))}</span>` : '<span class="pill none">none</span>';
const ICON = { connector: 'power', stud: 'radio_button_checked', ground: 'vertical_align_bottom', splice: 'fiber_manual_record', gland: 'shelves', blade: 'power', terminal: 'power' };
function toast(text, undoable) { const t = $('#toast'); t.innerHTML = esc(text) + (undoable ? '<span class="link" data-act="undo">Undo</span>' : ''); t.hidden = false; clearTimeout(toast.t); toast.t = setTimeout(() => { t.hidden = true; }, 4200); }
function setHarness(h) { if (h !== ST.h) { if (ST.h !== null) M.switches++; ST.h = h; ST.sel = null; ST.hi = null; } }

function hbar() {
  const tabs = S.harnesses.map(x => { const n = x.topology ? placedItems(x.id).length : wiresOfH(x.id).length;
    return `<button class="htab ${ST.h === x.id ? 'on' : ''}" data-act="tab" data-id="${x.id}"><span class="sw" style="background:${x.color}"></span>${esc(x.tag)}${EXT.tabBadges.map(f => f(x.id)).join('')} <span class="n">${esc(x.name)} · ${n} ${x.topology ? 'parts' : 'wires'}</span></button>`; }).join('');
  $('#hbar').innerHTML = tabs + `<button class="htab add" data-act="newHarness" title="A new, empty harness: drag its parts onto it"><span class="ms">add</span>New harness</button><span class="sp"></span><span class="hint">Drag parts from the left onto the drawing · Ctrl+Z undoes any step</span>`;
}
function partRow(k, h, opts) {
  const n = itemWires(k).length, o = ownerOf(k), on = placedHarnesses(k);
  const state = opts.far ? ' · no wire to ' + htag(h) : o && o !== h ? ' · in ' + htag(o) : on.length && !on.includes(h) ? ' · also on ' + on.map(htag).join(', ') : '';
  return `<div class="part ${opts.far ? 'far' : ''}" draggable="true" data-item="${esc(k)}" title="Drag onto the drawing, or + to add it next to what it is wired to">
    <span class="ms">${ICON[itemKind(k)] || 'power'}</span><span><span class="k">${esc(label(k))}</span><br><span class="d">${esc(itemDesc(k))} · ${n} wire${n > 1 ? 's' : ''}${esc(state)}</span></span>
    ${h ? `<button class="add" data-act="addOne" data-id="${esc(k)}" title="Add to ${esc(htag(h))}"><span class="ms">add</span></button>` : ''}</div>`;
}
function left() {
  const h = curH(), q = ST.search.trim().toLowerCase();
  const match = k => !q || (label(k) + ' ' + itemDesc(k) + ' ' + placeName(k)).toLowerCase().includes(q);
  let html = `<div class="search"><span class="ms" style="color:var(--ink3)">search</span><input id="search" placeholder="Find a part: X10, lamp, roof…" value="${esc(ST.search)}"></div>`;
  const sg = suggestions();
  if (sg.length && !q) {
    html += `<div class="lsec"><span class="ms">auto_awesome</span>Quick start <b>${sg.length}</b>${sg.length > 1 ? `<span class="r"><button class="btn primary" data-act="genAll" title="Every proposal below, in one step">Generate all</button></span>` : ''}</div>
      <div class="lnote">Harnesses read from the schematic, cut where they meet the main box (wall connector, glands) and at inline connectors.</div>`;
    sg.forEach((s, i) => {
      if (s.kind === 'cabinet') html += `<div class="sugg"><div class="t"><span class="ms">shelves</span>${esc(s.name)}</div><div class="m">${s.wires} wires inside the main box · a wire list, no drawing</div><div class="row"><button class="btn" data-act="gen" data-i="${i}">Make it</button></div></div>`;
      else html += `<div class="sugg"><div class="t"><span class="ms">conversion_path</span>${esc(s.name)}</div>
        <div class="ends">${s.items.map(k => `<span class="chip ${s.edges.includes(k) ? 'b' : ''}" title="${esc(itemDesc(k))}">${esc(label(k))}</span>`).join('')}</div>
        <div class="m">from ${esc(label(s.seed))} · ${s.items.length} parts · ${s.wires} wires · orange: where it meets the box or another harness</div>
        <div class="row"><button class="btn primary" data-act="gen" data-i="${i}"><span class="ms">auto_awesome</span>Generate</button><button class="btn" data-act="genShow" data-i="${i}" title="Show these parts on the schematic">Show</button></div></div>`;
    });
  }
  if (h) {
    const fr = frontier(h).filter(match);
    html += `<div class="lsec"><span class="ms">link</span>Wired to ${esc(htag(h))} <b>${fr.length}</b>${fr.length ? `<span class="r"><button class="btn" data-act="addAllWired">Add all</button></span>` : ''}</div>`;
    html += fr.length ? fr.map(k => partRow(k, h, {})).join('') : `<div class="lnote">${placedItems(h).length ? 'Every part wired to it is on the drawing.' : 'Drag its first part onto the drawing, e.g. <b>X10.OUT</b> where it leaves the main box.'}</div>`;
    const vg = viaGround(h).filter(match);
    if (vg.length) { const o = !!ST.open.ground; html += `<div class="grp"><button data-act="fold" data-id="ground"><span class="ms">${o ? 'expand_more' : 'chevron_right'}</span>Only through a shared ground point · ${vg.length}</button></div>` + (o ? `<div class="lnote">Wired to a ground point ${esc(htag(h))} also lands on: they usually belong to another harness.</div>` + vg.map(k => partRow(k, h, {})).join('') : ''); }
  }
  if (h) html += EXT.palette.map(f => f(h)).join('');
  const fr = h ? frontier(h) : [];
  const vgs = h ? viaGround(h) : [], rest = allItems().filter(match).filter(k => !(h && (nodeOfItem(h, k) || fr.includes(k) || vgs.includes(k))));
  const free = rest.filter(k => !ownerOf(k) && !placedHarnesses(k).length);
  const taken = rest.filter(k => !free.includes(k));
  const openFree = ST.open.free !== undefined ? ST.open.free : !h || !placedItems(h).length || !!q;
  html += `<div class="grp"><button data-act="fold" data-id="free"><span class="ms">${openFree ? 'expand_more' : 'chevron_right'}</span>${h && placedItems(h).length ? 'Other parts in no harness' : 'Parts in no harness'} · ${free.length}</button></div>`;
  if (openFree) {
    const byPlace = {}; for (const k of free) (byPlace[placeName(k)] = byPlace[placeName(k)] || []).push(k);
    for (const [p, ks] of Object.entries(byPlace)) html += `<div class="grp" style="font-weight:500;color:var(--ink3)">${esc(p)}</div>` + ks.map(k => partRow(k, h, { far: !!h && placedItems(h).length > 0 })).join('');
  }
  if (taken.length) {
    const o = !!ST.open.taken;
    html += `<div class="grp"><button data-act="fold" data-id="taken"><span class="ms">${o ? 'expand_more' : 'chevron_right'}</span>On other harnesses · ${taken.length}</button></div>`;
    if (o) html += taken.map(k => partRow(k, h, {})).join('');
  }
  $('#left').innerHTML = html;
}
function centre() {
  const x = ST.h && harness(ST.h);
  if (x && !x.topology) { // a cabinet's wiring: its wire list
    const ws = wiresOfH(x.id);
    $('#center').innerHTML = `<div class="cbar"><b>${esc(x.tag)}</b>&nbsp;${esc(x.name)} · ${ws.length} wires inside ${esc(x.cabinet)} · a length per wire, may stay empty</div>
      <div class="cabtable"><table class="grid"><thead><tr><th>Wire</th><th>From</th><th>To</th><th>Colour</th><th>mm²</th><th>Length mm</th></tr></thead><tbody>
      ${ws.map(w => `<tr><td class="mono"><b>${esc(x.tag)}-${esc(w.num)}</b></td><td class="mono">${esc(pinText(w.a))}</td><td class="mono">${esc(pinText(w.b))}</td><td><span class="swc" style="background:${WIRE_RGB[w.color] || '#ccc'}"></span>${esc(w.color)}</td><td>${w.csa}</td><td><input placeholder="on site"></td></tr>`).join('')}</tbody></table></div>`;
    return;
  }
  const h = x ? x.id : null, p = h ? progress(h) : null;
  const st = (ok, todo) => ok ? 'done' : todo ? 'todo' : '';
  const steps = h ? [[p.placed ? 'done' : 'todo', 'Parts', p.placed], [st(!p.fr.length && p.placed, p.fr.length), 'Not placed', p.fr.length], [st(p.segs && !p.toType, p.toType), 'Lengths', p.toType], [st(p.rs.length && p.routed === p.rs.length, p.rs.length - p.routed), 'Routed', p.routed + '/' + p.rs.length], ...EXT.steps.flatMap(f => f(h) || [])] : [];
  $('#center').innerHTML = `<div class="cbar">
      <button class="tb ${ST.tool === 'select' ? 'on' : ''}" data-act="tool" data-id="select" title="Select, move (V)"><span class="ms">arrow_selector_tool</span></button>
      <button class="tb ${ST.tool === 'bundle' ? 'on' : ''}" data-act="tool" data-id="bundle" title="Draw a bundle by hand (B): click, click"><span class="ms">polyline</span></button>
      <span class="tsep"></span><button class="tb" data-act="fit" title="Fit (F)"><span class="ms">fit_screen</span></button>
      <button class="tb" data-act="lengths" title="Type the draft lengths one after the other (L)" ${h && p.toType ? '' : 'disabled'}><span class="ms">straighten</span>Lengths</button>
      <button class="tb" data-act="turn" data-deg="-15" title="Turn the selected branch 15° left (Shift+R)" ${ST.sel && h ? '' : 'disabled'}><span class="ms">rotate_left</span></button>
      <button class="tb" data-act="turn" data-deg="15" title="Turn the selected branch 15° right (R)" ${ST.sel && h ? '' : 'disabled'}><span class="ms">rotate_right</span></button>
      <button class="tb" data-act="delSel" title="Remove the selection (Del)" ${ST.sel && h ? '' : 'disabled'}><span class="ms">delete</span></button>
      ${h ? EXT.toolbar.map(f => f(h)).join('') : ''}
      </div>
    ${steps.length ? `<div class="stepbar"><span class="dim">To finish ${esc(htag(h))}:</span><div class="steps">${steps.map((s, i) => `<span class="step ${s[0]}"><span class="n">${s[0] === 'done' ? '<span class="ms">check</span>' : i + 1}</span>${s[1]} <b>${s[2]}</b></span>`).join('')}</div></div>` : ''}
    <div class="canvas" id="canvas"><svg id="svg" class="hdraw"></svg>${welcome(h)}<div class="prompt">${promptText(h, p)}</div><input id="lenInput" class="leninput" hidden></div>`;
  if (h) drawSvg(h, p);
}
function welcome(h) {
  if (h && Object.keys(topo(h).nodes).length) return '';
  if (h) return `<div class="welcome"><h2>${esc(htag(h))} is empty</h2><p>Drag its first part here from the left: where the harness starts, e.g. <b>X10.OUT</b> (the outside half of the main box's wall connector). Then the parts wired to it are listed at the top on the left: drag them, or <b>+</b>, or <b>Add all</b>.</p></div>`;
  const n = suggestions().filter(s => s.kind === 'harness').length;
  return `<div class="welcome"><h2>Build the harnesses of this machine</h2>
    <div class="way"><span class="ms">auto_awesome</span><div><b>Quick start</b> (left): ${n} harnesses read from the schematic. <b>Generate</b> one, or <b>Generate all</b>; then type the lengths.</div></div>
    <div class="way"><span class="ms">drag_pan</span><div><b>Or by hand</b>: drag any part onto this page - a harness is made for it - then the parts wired to it, one by one.</div></div>
    <div class="row" style="margin-top:10px">${n ? `<button class="btn primary big" data-act="genAll"><span class="ms">auto_awesome</span>Generate all</button>` : ''}<button class="btn big" data-act="newHarness"><span class="ms">add</span>Empty harness</button></div></div>`;
}
function promptText(h, p) {
  if (!h) return 'Quick start on the left, or drag a part here.';
  if (ST.tool === 'bundle') return ST.from ? 'Click where the bundle goes: a node, a bundle (branches off it) or empty space · Esc to stop' : 'Click where the bundle starts';
  if (!p.placed) return 'Drag the first part of the harness here.';
  if (p.fr.length) return `<b>${p.fr.length}</b> part${p.fr.length > 1 ? 's are' : ' is'} wired to ${esc(htag(h))} and not on it: drag them here (onto a bundle, a node or near one), <b>+</b>, or <b>Add all</b> on the left.`;
  if (p.toType) return `<b>${p.toType}</b> length${p.toType > 1 ? 's' : ''} still from the draft (orange): press <b>L</b> and type them one after the other, Enter to go on.`;
  return 'Drag a node to reshape · click a length to change it · click a part to see its wires and where they go on the schematic.';
}

// ---- the drawing
function viewOf(h) { if (!ST.view[h]) ST.view[h] = { x: 0, y: 60, s: 1 }; return ST.view[h]; }
function drawSvg(h, p) {
  const svg = $('#svg'), box = $('#canvas'); if (!svg) return;
  const t = topo(h), v = viewOf(h), W = box.clientWidth, H = box.clientHeight, rs = p.rs, b = bundles(rs);
  svg.setAttribute('viewBox', `${v.x} ${v.y} ${W / v.s} ${H / v.s}`);
  const hiIds = ST.hi ? [ST.hi] : ST.sel && ST.sel.kind === 'item' ? itemWires(ST.sel.id).map(w => w.id) : [];
  const hiSegs = new Set(); for (const r of rs) if (hiIds.includes(r.w.id) && r.path) r.path.forEach(id => hiSegs.add(id));
  const widthOf = id => b[id] ? Math.max(6, Math.min(16, 3 + b[id].d * 0.9)) : 6;
  let under = '', bund = '', over = '', lens = '', marks = '', hits = '';
  for (const s of Object.values(t.segs)) {
    const pts = segPts(t, s); if (pts.some(q => !q)) continue;
    const w = widthOf(s.id), P = `points="${pts.map(q => q.x + ',' + q.y).join(' ')}"`, isSel = ST.sel && ST.sel.kind === 'seg' && ST.sel.id === s.id;
    if (isSel) under += `<polyline ${P} class="selglow" stroke-width="${w + 12}"/>`;
    bund += `<polyline ${P} class="bundle" stroke-width="${w}"/><polyline ${P} class="bcore" stroke-width="${Math.max(1.5, w * .35)}"/>`;
    if (hiSegs.has(s.id)) over += `<polyline ${P} class="hipath"/>`;
    hits += `<polyline ${P} class="seghit" data-seg="${s.id}" stroke-width="${w + 14}"/>`;
    if (isSel) (s.bends || []).forEach((q, i) => { hits += `<rect class="bendh" data-bend="${s.id}:${i}" x="${q.x - 6}" y="${q.y - 6}" width="12" height="12"/>`; });
    let bi = 0, bl = -1; for (let i = 0; i < pts.length - 1; i++) { const d = Math.hypot(pts[i + 1].x - pts[i].x, pts[i + 1].y - pts[i].y); if (d > bl) { bl = d; bi = i; } }
    const A = pts[bi], B = pts[bi + 1];
    const mx = (A.x + B.x) / 2, my = (A.y + B.y) / 2, len = Math.hypot(B.x - A.x, B.y - A.y) || 1; let nx = -(B.y - A.y) / len, ny = (B.x - A.x) / len; if (ny > 0) { nx = -nx; ny = -ny; }
    let ang = Math.atan2(B.y - A.y, B.x - A.x) * 180 / Math.PI; if (ang > 90) ang -= 180; if (ang < -90) ang += 180;
    const txt = s.len + (s.check ? ' ?' : ''), tw = txt.length * 7.6 + 10;
    lens += `<g class="len ${s.check ? 'check' : ''}" data-len="${s.id}" transform="translate(${mx + nx * (w / 2 + 13)},${my + ny * (w / 2 + 13)}) rotate(${ang})"><rect x="${-tw / 2}" y="-9" width="${tw}" height="18" rx="3"/><text y="4">${txt}</text></g>`;
    if (b[s.id]) lens += `<text class="binfo" transform="translate(${mx - nx * (w / 2 + 11)},${my - ny * (w / 2 + 11)}) rotate(${ang})" y="3">Ø${b[s.id].d} · ${b[s.id].n}</text>`;
  }
  const sel = ST.sel || {};
  for (const n of Object.values(t.nodes)) {
    const nb = neighbours(h, n.id), items = itemsAt(h, n.id);
    let dx = 0, dy = 0; for (const m of nb) { const o = t.nodes[m]; const l = Math.hypot(o.x - n.x, o.y - n.y) || 1; dx += (o.x - n.x) / l; dy += (o.y - n.y) / l; }
    const l = Math.hypot(dx, dy), ox = l ? -dx / l : 1, oy = l ? -dy / l : 0, ang = Math.atan2(oy, ox) * 180 / Math.PI;
    if (!items.length) marks += nb.length >= 3 ? `<circle class="brk" cx="${n.x}" cy="${n.y}" r="5"/>` : nb.length <= 1 ? `<circle class="openend" cx="${n.x}" cy="${n.y}" r="7"/>` : '';
    if (sel.kind === 'node' && sel.id === n.id) marks += `<circle class="nodesel" cx="${n.x}" cy="${n.y}" r="13"/>`;
    items.forEach((k, i) => {
      const kind = itemKind(k), isSel = sel.kind === 'item' && sel.id === k, off = (i - (items.length - 1) / 2) * 36;
      const cx = n.x - oy * off, cy = n.y + ox * off, d = `data-item-on="${esc(k)}"`;
      if (kind === 'connector') { const half = !!dev(k.split('.')[0]).inline;
        marks += `<g class="item conn ${half ? 'half' : ''} ${isSel ? 'sel' : ''}" ${d} transform="translate(${cx},${cy}) rotate(${ang})"><line x1="0" y1="0" x2="6" y2="0" class="tail"/><rect x="6" y="-12" width="30" height="24" rx="3" class="body"/><rect x="15" y="-16" width="10" height="4" rx="1" class="latch"/><rect x="36" y="-12" width="4" height="24" class="face"/><line x1="12" y1="-5" x2="30" y2="-5" class="rib"/><line x1="12" y1="0" x2="30" y2="0" class="rib"/><line x1="12" y1="5" x2="30" y2="5" class="rib"/></g>`; }
      else if (kind === 'gland') marks += `<g class="item" ${d} transform="translate(${cx},${cy}) rotate(${ang})"><rect x="-7" y="-9" width="10" height="18" rx="2" class="gland"/><line x1="6" y1="-30" x2="6" y2="30" class="wallline"/>${[-24, -14, -4, 6, 16].map(y => `<line x1="6" y1="${y}" x2="14" y2="${y + 8}" class="hatch"/>`).join('')}</g>`;
      else if (kind === 'splice') marks += `<circle class="item splice" ${d} cx="${cx}" cy="${cy}" r="7"/>`;
      else marks += `<g class="item ring ${isSel ? 'sel' : ''}" ${d} transform="translate(${cx},${cy}) rotate(${ang})"><line x1="0" y1="0" x2="10" y2="0" class="tail"/><circle cx="19" cy="0" r="9" class="ringo"/><circle cx="19" cy="0" r="3.5" class="ringi"/></g>`;
      const dist = kind === 'connector' ? 54 : kind === 'gland' ? 30 : kind === 'splice' ? 14 : 34;
      const lx = cx + ox * dist, ly = cy + oy * dist, anchor = ox > 0.35 ? 'start' : ox < -0.35 ? 'end' : 'middle', ty = oy > 0.35 ? ly + 10 : oy < -0.35 ? ly - 14 : ly - 3;
      marks += `<g class="item" ${d}><text class="ctag" x="${lx}" y="${ty}" text-anchor="${anchor}">${esc(label(k))}</text><text class="csub" x="${lx}" y="${ty + 13}" text-anchor="${anchor}">${esc(itemDesc(k).split(' · ')[0])}</text></g>`;
    });
    hits += `<circle class="nodehit" data-node="${n.id}" cx="${n.x}" cy="${n.y}" r="10"/>`;
  }
  const ext = EXT.layers.map(f => f(h, { t, p, b, rs, widthOf })).filter(Boolean);
  under = ext.map(x => x.under || '').join('') + under; marks += ext.map(x => x.over || '').join('');
  if (ST.tool === 'bundle' && ST.from && ST.mouse) { const a = ST.from.node ? t.nodes[ST.from.node] : ST.from.p; if (a) over += `<line class="preview" x1="${a.x}" y1="${a.y}" x2="${ST.mouse.x}" y2="${ST.mouse.y}"/>`; }
  svg.innerHTML = `<defs><pattern id="dots" width="20" height="20" patternUnits="userSpaceOnUse"><circle cx="1" cy="1" r="1" fill="#e2e6eb"/></pattern>
    <linearGradient id="cg" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#f4f6f8"/><stop offset="1" stop-color="#cfd5dc"/></linearGradient></defs>
    <rect class="bg" x="${v.x - 5000}" y="${v.y - 5000}" width="20000" height="20000" fill="url(#dots)"/><g id="content">${under}${bund}${over}${hits}${lens}${marks}</g>`;
  svg.classList.toggle('drawing', ST.tool === 'bundle');
}
// bring a node into view without changing the zoom (the drawing does not jump under the engineer's hand)
function showNode(h, n) {
  const N = topo(h).nodes[n], v = viewOf(h), box = $('#canvas'); if (!N || !box) return false;
  const W = box.clientWidth / v.s, H = (box.clientHeight - 30) / v.s, m = 90 / v.s;
  if (N.x > v.x + m && N.x < v.x + W - m && N.y > v.y + m && N.y < v.y + H - m) return false;
  v.x = N.x - W / 2; v.y = N.y - H / 2; return true;
}
function fit(h) {
  const t = topo(h), ns = Object.values(t.nodes), box = $('#canvas'); if (!ns.length || !box) return;
  let x0 = Math.min(...ns.map(n => n.x)) - 230, x1 = Math.max(...ns.map(n => n.x)) + 230, y0 = Math.min(...ns.map(n => n.y)) - 90, y1 = Math.max(...ns.map(n => n.y)) + 90;
  const c = document.getElementById('content'); if (c && curH() === h) { const bb = c.getBBox(); if (bb.width) { x0 = Math.min(x0, bb.x - 20); x1 = Math.max(x1, bb.x + bb.width + 20); y0 = Math.min(y0, bb.y - 20); y1 = Math.max(y1, bb.y + bb.height + 20); } }
  const s = Math.min(box.clientWidth / (x1 - x0), (box.clientHeight - 30) / (y1 - y0), 1.4);
  ST.view[h] = { s, x: x0 - (box.clientWidth / s - (x1 - x0)) / 2, y: y0 - ((box.clientHeight - 30) / s - (y1 - y0)) / 2 };
}

// ---- right: the selection, or the harness and its checklist
function schPageOf(tags, nums) { let i = SCHEMATIC.findIndex(p => p.wires.some(w => nums.includes(w[0]))); if (i < 0) i = SCHEMATIC.findIndex(p => p.symbols.some(s => tags.includes(s.tag))); return Math.max(0, i); }
function schOpts(nums, tags) {
  return { colour: true, hiNums: new Set(nums), hiDevs: new Set(tags), pinHarness: k => endHarness(k).h,
    zoneHarnesses: z => z.cabinet ? [cabinetHarness(z.cabinet)].filter(Boolean) : S.harnesses.filter(x => x.topology && placedItems(x.id).some(k => itemPlace(k) === z.loc && itemKind(k) !== 'ground')).map(x => x.id) };
}
function peek(nums, tags, caption) {
  const pi = schPageOf(tags, nums), pg = SCHEMATIC[pi];
  return `<div class="rsec"><span class="ms">schema</span>On the schematic</div><div class="peek" data-act="openSchematic" data-page="${pi}" data-nums="${esc(nums.join(','))}" data-tags="${esc(tags.join(','))}" title="Open the schematic over this page">
    <svg class="sch" viewBox="20 20 400 272">${schematicSvg(pg, schOpts(nums, tags))}</svg><div class="cap"><span>${esc(caption || '')}</span><span>page ${pg.n} · ${esc(pg.title)} ⤢</span></div></div>`;
}
function wireRows(k, h) {
  return itemWires(k).map(w => { const o = otherOf(w, k), r = wireHarness(w), tag = k.split('.')[0], here = w.a.dev === tag ? w.a : w.b;
    const far = o ? label(o) : endOf(here === w.a ? w.b : w.a) + ' (inside)';
    const status = r.src === 'cross' ? '<span class="pill cross">between ' + r.cross.map(htag).join('/') + '</span>' : r.h ? chip(r.h) : '<span class="pill none">none</span>';
    const add = h && o && !nodeOfItem(h, o) && !(ownerOf(o) && ownerOf(o) !== h) ? `<button class="link" data-act="addOne" data-id="${esc(o)}">+ add</button>` : '';
    return `<tr class="${ST.hi === w.id ? 'hi' : ''}" data-act="hiWire" data-id="${w.id}"><td class="mono">${k.startsWith('cab:') ? '' : esc(here.pin)}</td><td class="mono"><b>${esc(w.num)}</b></td><td><span class="swc" style="background:${WIRE_RGB[w.color] || '#ccc'}"></span>${esc(w.color)} ${w.csa}</td><td class="mono">${esc(far)} ${add}</td><td>${status}</td></tr>`; }).join('');
}
function story(num) {
  const ch = chainOf(num); if (!ch.length) return '';
  const end = p => { const d = dev(p.dev), inl = d.inline && (p.port === d.inline.M || p.port === d.inline.F); return `<div class="send ${inl ? 'inl' : ''}"><span class="ms">${inl ? 'settings_input_component' : 'memory'}</span><span><b class="mono">${esc(p.dev)}</b> <span class="mono">${esc(p.port)} · ${esc(p.pin)}</span> <span class="dim">${esc(d.desc.split(',')[0])}</span></span></div>`; };
  let html = `<div class="story">${end(ch[0].from)}`;
  ch.forEach((c, i) => { const r = wireHarness(c.w), cut = r.h && harness(r.h).topology ? (routes(r.h).find(x => x.w.id === c.w.id) || {}).cut : null;
    html += `<div class="spiece" style="border-color:${r.h ? harness(r.h).color : '#c8372d'}"><div>${r.h ? chip(r.h) + ' <b class="mono">' + esc(htag(r.h) + '-' + c.w.num) + '</b>' : '<span class="pill none">no harness</span>'}</div><div class="dim">${esc(c.w.color)} · ${c.w.csa} mm²${cut ? ' · cut <b>' + cut + ' mm</b>' : ''}</div></div>`;
    if (i < ch.length - 1) html += end(c.to) + end(ch[i + 1].from); });
  return html + end(ch[ch.length - 1].to) + '</div>';
}
function right() {
  const x = ST.h && harness(ST.h), sel = ST.sel; let html = '';
  if (sel && sel.kind === 'item') {
    const k = sel.id, h = curH(), tag = k.startsWith('cab:') ? k.slice(4).split('/')[0] : k.split('.')[0], ws = itemWires(k), hw = ST.hi && S.wires.find(w => w.id === ST.hi);
    html = `<div class="rhead"><span class="ms" style="color:var(--accent-ink)">${ICON[itemKind(k)] || 'power'}</span><h3 class="mono">${esc(label(k))}</h3></div>
      <div class="field"><label>What</label><span>${esc(itemDesc(k))}</span></div><div class="field"><label>Where</label><span>${esc(placeName(k))}</span></div>
      <div class="field"><label>Harness</label><span>${ownerOf(k) ? chip(ownerOf(k)) : placedHarnesses(k).length ? placedHarnesses(k).map(chip).join(' ') + ' <span class="dim">(rings of each)</span>' : '<span class="pill none">none</span>'}</span></div>
      <div class="rsec"><span class="ms">timeline</span>Its wires · ${ws.length}</div><div style="padding:0 8px"><table class="wt"><thead><tr><th>${k.startsWith('cab:') ? '' : 'Pin'}</th><th>Wire</th><th>Colour</th><th>Goes to</th><th>Harness</th></tr></thead><tbody>${wireRows(k, h)}</tbody></table></div>
      ${EXT.itemSections.map(f => f(k, h)).join('')}
      ${hw ? `<div class="rsec"><span class="ms">route</span>Wire ${esc(hw.num)} end to end</div>${story(hw.num)}` : ''}
      ${peek(ws.map(w => w.num), [tag], label(k) + ' and its wires')}
      ${h && nodeOfItem(h, k) ? `<div class="row" style="padding:0 10px 12px"><button class="btn" data-act="removeItem" data-id="${esc(k)}"><span class="ms">remove</span>Take off ${esc(htag(h))}</button></div>` : h ? `<div class="row" style="padding:0 10px 12px"><button class="btn primary" data-act="addOne" data-id="${esc(k)}"><span class="ms">add</span>Add to ${esc(htag(h))}</button></div>` : ''}`;
  } else if (sel && sel.kind === 'seg' && curH()) {
    const s = topo(x.id).segs[sel.id], b = bundles(routes(x.id))[sel.id];
    html = s ? `<div class="rhead"><span class="ms">polyline</span><h3>Bundle</h3></div><div class="field"><label>Length mm</label><input data-act="segLen" value="${s.len}"></div>
      <div class="field"><label>Bundle</label><span>${b ? 'Ø ' + b.d + ' mm · ' + b.n + ' wires' : '<span class="dim">no wire yet</span>'}</span></div>
      ${EXT.segSections.map(f => f(sel.id, x.id)).join('')}
      <div class="rsec">Wires in it</div><div style="padding:0 8px"><table class="wt"><tbody>${(b ? b.wires : []).map(w => `<tr data-act="hiWire" data-id="${w.id}"><td class="mono"><b>${esc(w.num)}</b></td><td class="mono">${esc(pinText(w.a))} → ${esc(pinText(w.b))}</td></tr>`).join('')}</tbody></table></div>` : '';
  } else if (x && x.topology) {
    const p = progress(x.id);
    const ck = (cls, icon, text, x2) => `<div class="check ${cls}"><span class="ms">${icon}</span><div>${text}</div>${x2 ? `<div class="x">${x2}</div>` : ''}</div>`;
    html = `<div class="rhead"><span class="sw" style="background:${x.color}"></span><h3>Harness ${esc(x.tag)}</h3></div>
      <div class="field"><label>Tag</label><input data-act="hField" data-f="tag" value="${esc(x.tag)}"></div><div class="field"><label>Name</label><input data-act="hField" data-f="name" value="${esc(x.name)}"></div>
      <div class="field"><label>Part number</label><input data-act="hField" data-f="pn" value="${esc(x.pn || '')}" placeholder="optional"></div>
      ${EXT.harnessTop.map(f => f(x.id)).join('')}
      <div class="rsec"><span class="ms">checklist</span>To finish ${esc(x.tag)}</div>
      ${ck(p.placed ? 'ok' : 'todo', p.placed ? 'check_circle' : 'radio_button_unchecked', `<b>${p.placed}</b> parts on the drawing`)}
      ${ck(p.fr.length ? 'todo' : 'ok', p.fr.length ? 'radio_button_unchecked' : 'check_circle', p.fr.length ? `<b>${p.fr.length}</b> wired parts not on it` : 'Every part wired to it is on it', p.fr.length ? p.fr.map(k => `<span class="chip">${esc(label(k))}</span>`).join('') + `<button class="btn primary" data-act="addAllWired">Add all</button>` : '')}
      ${ck(p.toType ? 'todo' : p.segs ? 'ok' : '', p.toType ? 'radio_button_unchecked' : 'check_circle', p.toType ? `<b>${p.toType}</b> lengths from the draft` : p.segs ? 'Every length typed' : 'No bundle yet', p.toType ? `<button class="btn" data-act="lengths"><span class="ms">straighten</span>Type them (L)</button>` : '')}
      ${ck(p.rs.length && p.routed === p.rs.length ? 'ok' : 'todo', p.rs.length && p.routed === p.rs.length ? 'check_circle' : 'radio_button_unchecked', `<b>${p.routed}</b> / ${p.rs.length} wires routed`, p.outside.length ? p.outside.slice(0, 6).map(r => `<span class="dim">${esc(r.w.num)}: ${esc(r.why)}</span>`).join('<br>') : '')}
      ${p.pieces > 1 ? ck('warn', 'call_split', `<b>${p.pieces}</b> separate pieces on the drawing`, '<span class="dim">Join them with a bundle (B), or take the odd part off: a harness is one piece the shop builds.</span>') : ''}
      ${p.cross.length ? ck('err', 'error', `<b>${p.cross.length}</b> wire${p.cross.length > 1 ? 's' : ''} between ${esc(x.tag)} and another harness`, p.cross.map(w => `<span class="dim">${esc(w.num)}: ${esc(pinText(w.a))} → ${esc(pinText(w.b))}</span>`).join('<br>') + '<span class="dim">Move one end to the other harness, or put an inline connector between them.</span>') : ''}
      ${EXT.checks.map(f => f(x.id, p, ck)).join('')}
      ${EXT.harnessSections.map(f => f(x.id)).join('')}
      ${peek(wiresOfH(x.id).map(w => w.num), placedItems(x.id).filter(k => !k.startsWith('cab:')).map(k => k.split('.')[0]), 'the wires of ' + x.tag)}`;
  } else if (x) html = `<div class="rhead"><span class="sw" style="background:${x.color}"></span><h3>${esc(x.tag)}</h3></div><div class="field"><label>Name</label><span>${esc(x.name)}</span></div>${peek(wiresOfH(x.id).map(w => w.num), [x.cabinet], 'inside ' + x.cabinet)}`;
  else html = `<div class="empty">Select a part or a bundle.<br>Without a harness yet: start on the left.</div>${peek([], [], 'the machine')}`;
  $('#right').innerHTML = html;
}
function status() {
  const inH = S.wires.filter(w => wireHarness(w).h).length, toType = S.harnesses.filter(x => x.topology).reduce((n, x) => n + Object.values(topo(x.id).segs).filter(s => s.check).length, 0);
  const sec = M.t0 ? Math.round((Date.now() - M.t0) / 1000) : 0;
  $('#status').innerHTML = `<span>Harnesses <b>${S.harnesses.length}</b></span><span>Wires in a harness <b>${inH} / ${S.wires.length}</b></span><span>Lengths to type <b>${toType}</b></span>
    <span class="m"><span title="Every change you made (each is one undo step)">Operations <b>${M.ops}</b></span><span title="Changes of harness tab">Tab switches <b>${M.switches}</b></span><span title="Schematic opened over the page">Schematic views <b>${M.views}</b></span><span>Time <b>${Math.floor(sec / 60)}:${String(sec % 60).padStart(2, '0')}</b></span></span>`;
}
function render() {
  if (ST.h && !harness(ST.h)) ST.h = null;
  if (!ST.h && S.harnesses.length) { const f = S.harnesses.find(x => x.topology) || S.harnesses[0]; ST.h = f.id; }
  if (ST.sel && ST.sel.kind === 'seg' && !(curH() && topo(ST.h).segs[ST.sel.id])) ST.sel = null;
  hbar(); left(); centre(); right(); status();
  $('#qUndo').disabled = !undoStack.length; $('#qRedo').disabled = !redoStack.length;
}
function openSchematic(page, nums, tags) {
  M.views++; ST.overlayPage = page;
  const draw = () => { const pg = SCHEMATIC[ST.overlayPage];
    $('#overlay').innerHTML = `<div class="ovbox"><div class="ovhead"><span class="ms">schema</span><b>Schematic</b>${SCHEMATIC.map((p, i) => `<button class="btn ${i === ST.overlayPage ? 'primary' : ''}" data-ovpage="${i}">${p.n} ${esc(p.title)}</button>`).join('')}<span class="sp"></span><span class="dim">Click devices to select them · double-click one to show it on the drawing · Esc closes</span><button class="btn" data-act="closeOverlay"><span class="ms">close</span></button></div>
      <div class="ovbody"><svg class="sch" viewBox="20 20 400 272" id="ovsvg">${schematicSvg(pg, schOpts(ST.ovNums || nums, (ST.ovSel && ST.ovSel.length ? ST.ovSel : tags)))}</svg></div><div class="ovbar" id="ovbar">${EXT.schBar ? EXT.schBar() : ''}</div></div>`;
    $('#overlay').querySelectorAll('[data-ovpage]').forEach(b => b.onclick = ev => { ev.stopPropagation(); ST.overlayPage = +b.dataset.ovpage; draw(); }); };
  ST.ovDraw = draw; ST.ovSel = []; ST.ovNums = null; draw(); $('#overlay').hidden = false; status();
}

// ================= events
function svgPoint(e) { const svg = $('#svg'); const p = svg.createSVGPoint(); p.x = e.clientX; p.y = e.clientY; return p.matrixTransform(svg.getScreenCTM().inverse()); }
function targetAt(e) {
  const el = document.elementFromPoint(e.clientX, e.clientY), p = svgPoint(e);
  if (el && el.dataset && el.dataset.node) return { node: el.dataset.node, p };
  if (el && el.dataset && el.dataset.seg) return { seg: el.dataset.seg, p };
  return { p };
}
function askLength(at, value, onOk) {
  const inp = $('#lenInput'), box = $('#canvas').getBoundingClientRect();
  inp.hidden = false; inp.value = value; inp.style.left = (at.x - box.left - 40) + 'px'; inp.style.top = (at.y - box.top - 13) + 'px'; inp.focus(); inp.select();
  inp.onkeydown = e => { if (e.key === 'Enter') { const n = Math.round(+inp.value); if (n > 0) { inp.onblur = null; inp.hidden = true; onOk(n); } } else if (e.key === 'Escape') { inp.hidden = true; e.stopPropagation(); } };
  inp.onblur = () => { inp.hidden = true; };
}
function editLength(h, sid) {
  const el = document.querySelector(`[data-len="${sid}"]`); if (!el) return; const r = el.getBoundingClientRect(); ST.sel = { kind: 'seg', id: sid };
  askLength({ x: r.left + r.width / 2, y: r.top + r.height / 2 }, topo(h).segs[sid].len, n => {
    cmd(`Length ${n} mm`, () => { const s = topo(h).segs[sid]; s.len = n; s.check = false; }); render();
    const next = Object.values(topo(h).segs).filter(s => s.check)[0]; if (next) editLength(h, next.id); else toast('Every length of ' + htag(h) + ' is typed');
  });
}
function curH() { return ST.h && harness(ST.h) && harness(ST.h).topology ? ST.h : null; }
const ACT = {
  undo: () => { const d = undo(); if (d) { tick(); toast('Undone: ' + d); } render(); },
  redo: () => { const d = redo(); if (d) { tick(); toast('Redone: ' + d); } render(); },
  tab: el => { setHarness(el.dataset.id); render(); if (curH() && !ST.view[ST.h]) { fit(ST.h); render(); } },
  newHarness: () => { const id = newEmptyHarness(); setHarness(id); render(); toast(`${htag(id)} made: drag its first part onto the drawing`, true); },
  gen: el => { const sg = suggestions()[+el.dataset.i]; const id = generate(sg); setHarness(id); render(); if (curH()) { fit(id); render(); } toast(`${htag(id)} ${sg.name}: ${sg.kind === 'cabinet' ? sg.wires + ' wires' : sg.items.length + ' parts placed, ' + sg.wires + ' wires; lengths to type (L)'}`, true); },
  genAll: () => { const list = suggestions(); let first = null; cmd(`Generate ${list.length} harnesses`, () => { for (const sg of list) { const id = sg.kind === 'cabinet' ? addHarness({ tag: sg.cab + '-W', name: sg.name, topology: false, cabinet: sg.cab }) : buildFrom(sg); if (!first && sg.kind === 'harness') first = id; } });
    setHarness(first); render(); fit(first); render(); toast(`${list.length} harnesses made from the schematic: type their lengths (L)`, true); },
  genShow: el => { const sg = suggestions()[+el.dataset.i]; const tags = sg.items.filter(k => !k.startsWith('cab:')).map(k => k.split('.')[0]); const nums = S.wires.filter(w => sg.items.includes(placedKey(w, w.a)) && sg.items.includes(placedKey(w, w.b))).map(w => w.num); openSchematic(schPageOf(tags, nums), nums, tags); },
  addOne: el => { let h = curH(); const k = el.dataset.id, made = !h; if (!h) { h = newEmptyHarness(); setHarness(h); }
    const far = placedItems(h).length && !itemWires(k).some(w => { const o = otherOf(w, k); return o && nodeOfItem(h, o); });
    if (addItem(h, k)) { if (made) mergeLast(`New harness ${htag(h)} with ${label(k)}`); ST.sel = { kind: 'item', id: k }; render(); if (showNode(h, nodeOfItem(h, k))) render(); toast(far ? `${label(k)} is on ${htag(h)} but shares no wire with it: a separate piece` : `${label(k)} added to ${htag(h)}`, true); } },
  addAllWired: () => { const h = curH(), n = frontier(h).length; if (addAllWired(h)) { render(); fit(h); render(); toast(`${n} part${n > 1 ? 's' : ''} added to ${htag(h)}`, true); } },
  removeItem: el => { removeItem(curH(), el.dataset.id); ST.sel = null; render(); },
  hiWire: el => { ST.hi = ST.hi === el.dataset.id ? null : el.dataset.id; render(); },
  tool: el => { ST.tool = el.dataset.id; ST.from = null; render(); },
  fit: () => { const h = curH(); if (h) { fit(h); render(); } },
  turn: el => turnSelected(+el.dataset.deg),
  lengths: () => { const h = curH(); if (!h) return; const s = Object.values(topo(h).segs).filter(x => x.check)[0]; if (s) editLength(h, s.id); },
  delSel: () => { const h = curH(), s = ST.sel; if (!h || !s) return;
    if (s.kind === 'item') removeItem(h, s.id);
    else if (s.kind === 'seg') cmd('Remove bundle', () => { const t = topo(h), sg = t.segs[s.id]; delete t.segs[s.id]; pruneFrom(h, sg.a); pruneFrom(h, sg.b); });
    else if (s.kind === 'node') cmd('Remove node', () => { const t = topo(h); for (const k of itemsAt(h, s.id)) { if (itemKind(k) === 'connector') S.ends[k] = Object.assign({}, S.ends[k], { node: null, hand: null }); else delete S.other[h][k]; } for (const sg of Object.values(t.segs)) if (sg.a === s.id || sg.b === s.id) delete t.segs[sg.id]; delete t.nodes[s.id]; });
    ST.sel = null; render(); },
  fold: el => { const id = el.dataset.id; const cur = id === 'free' ? (ST.open.free !== undefined ? ST.open.free : !curH() || !placedItems(curH()).length) : !!ST.open[id]; ST.open[id] = !cur; render(); },
  openSchematic: el => { const nums = el.dataset.nums ? el.dataset.nums.split(',').filter(Boolean) : [], tags = el.dataset.tags ? el.dataset.tags.split(',').filter(Boolean) : []; openSchematic(el.dataset.page ? +el.dataset.page : 0, nums, tags); },
  closeOverlay: () => { $('#overlay').hidden = true; },
  scenarioMenu: el => { const r = el.getBoundingClientRect(), m = $('#menu'); m.innerHTML = `<div class="mh">Start again</div><button data-sc="scratch"><span class="ms">flag</span>From the schematic (no harness)</button>`; m.hidden = false; m.style.left = (r.right - 260) + 'px'; m.style.top = (r.bottom + 4) + 'px';
    m.querySelectorAll('[data-sc]').forEach(b => b.onclick = () => { m.hidden = true; reset(b.dataset.sc); Object.assign(ST, { h: null, sel: null, view: {}, hi: null, open: {}, search: '', lenTable: false }); Object.assign(M, { ops: 0, switches: 0, views: 0, t0: null }); render(); }); },
};
document.addEventListener('click', e => {
  if (!e.target.closest) return;
  if (!e.target.closest('#menu')) $('#menu').hidden = true;
  if (e.target.id === 'overlay') { $('#overlay').hidden = true; return; }
  const ovw = e.target.closest('#ovsvg [data-num]'), ov = e.target.closest('#ovsvg [data-dev]');
  if ((ov || ovw) && EXT.schClick) { EXT.schClick(ov ? { tag: ov.dataset.dev } : { num: ovw.dataset.num }, e); return; }
  if (ov) { const tag = ov.dataset.dev, k = allItems().find(x => x.split('.')[0] === tag); $('#overlay').hidden = true; if (k) { ST.sel = { kind: 'item', id: k }; render(); } return; }
  const a = e.target.closest('[data-act]'); if (a && a.tagName !== 'INPUT' && ACT[a.dataset.act]) { e.stopPropagation(); ACT[a.dataset.act](a, e); return; }
  const part = e.target.closest('.part'); if (part) { ST.sel = { kind: 'item', id: part.dataset.item }; ST.hi = null; render(); return; }
  const h = curH(); if (!h || !e.target.closest('#svg')) return;
  if (ST.justDragged) { ST.justDragged = false; return; }
  if (ST.tool === 'bundle') {
    const pt = targetAt(e);
    if (!ST.from) { ST.from = pt; ST.mouse = pt.p; render(); return; }
    const from = ST.from; cmd('Draw bundle', () => { const res = q => q.node ? q.node : q.seg ? splitSeg(h, q.seg, q.p) : newNode(h, q.p); const a2 = res(from), b2 = res(pt); if (a2 === b2) return false; addSeg(h, a2, b2); ST.from = { node: b2 }; }); render(); return;
  }
  const lenEl = e.target.closest('[data-len]'); if (lenEl) { editLength(h, lenEl.dataset.len); return; }
  const it = e.target.closest('[data-item-on]'); if (it) { ST.sel = { kind: 'item', id: it.dataset.itemOn }; ST.hi = null; render(); return; }
  if (e.target.dataset.node) { ST.sel = { kind: 'node', id: e.target.dataset.node }; render(); return; }
  if (e.target.dataset.seg) { ST.sel = { kind: 'seg', id: e.target.dataset.seg }; ST.hi = null; render(); return; }
  ST.sel = null; ST.hi = null; render();
});
document.addEventListener('pointerdown', e => {
  const h = curH(); if (!h || !e.target.closest || !e.target.closest('#svg') || e.button !== 0 || ST.tool !== 'select') return;
  const before = JSON.stringify(topo(h)), start = svgPoint(e);
  for (const f of EXT.drags) { const d = f(e, h); if (d) { ST.drag = Object.assign(d, { kind: 'ext', before, start, moved: false }); return; } }
  if (e.target.dataset.bend) { const [sid, i] = e.target.dataset.bend.split(':'); ST.drag = { kind: 'ext', before, start, moved: false, description: 'Move bend', apply: (dx, dy) => { const q = topo(h).segs[sid].bends[+i]; q.x = Math.round(q.x + dx); q.y = Math.round(q.y + dy); } }; return; }
  const itemEl = e.target.closest('[data-item-on]'), n = e.target.dataset.node || (itemEl ? nodeOfItem(h, itemEl.dataset.itemOn) : null);
  if (n) { const br = branchAt(h, n); ST.drag = { kind: 'node', id: n, shift: e.shiftKey, pivot: br.pivot, nodes: br.nodes, before, start, moved: false }; }
  else if (e.target.classList.contains('bg')) ST.drag = { kind: 'pan', sx: e.clientX, sy: e.clientY, v: Object.assign({}, viewOf(h)), moved: false };
});
document.addEventListener('pointermove', e => {
  const h = curH(); if (!h) return;
  if (ST.tool === 'bundle' && ST.from && e.target.closest && e.target.closest('#svg')) { ST.mouse = svgPoint(e); drawSvg(h, progress(h)); return; }
  const D = ST.drag; if (!D) return;
  if (D.kind === 'pan') { const v = viewOf(h); v.x = D.v.x - (e.clientX - D.sx) / v.s; v.y = D.v.y - (e.clientY - D.sy) / v.s; D.moved = true; }
  else {
    const p = svgPoint(e), dx = p.x - D.start.x, dy = p.y - D.start.y; if (!D.moved && Math.hypot(dx, dy) < 3) return;
    S.topo[h] = JSON.parse(D.before); D.moved = true;
    if (D.kind === 'ext') D.apply(dx, dy);
    else if (D.shift) moveNodes(h, D.nodes, Math.round(dx), Math.round(dy));
    else if (D.pivot && !e.altKey) { // the branch turns about where it hangs, in steps of 15°, its drawn length kept
      const t = topo(h), P = t.nodes[D.pivot], N = t.nodes[D.id], a0 = Math.atan2(N.y - P.y, N.x - P.x), a1 = Math.atan2(N.y + dy - P.y, N.x + dx - P.x);
      const snap = Math.round(a1 / (Math.PI / 12)) * (Math.PI / 12); rotateNodes(h, D.nodes, D.pivot, (snap - a0) * 180 / Math.PI);
    } else { const nd = topo(h).nodes[D.id]; nd.x = Math.round(nd.x + dx); nd.y = Math.round(nd.y + dy); }
  }
  drawSvg(h, progress(h));
});
document.addEventListener('pointerup', () => {
  const h = curH(), D = ST.drag; ST.drag = null; if (!h || !D) return; if (D.moved) ST.justDragged = true;
  if (D.kind !== 'pan' && D.moved) { const after = JSON.stringify(S.topo[h]); S.topo[h] = JSON.parse(D.before); cmd(D.kind === 'ext' ? D.description : D.shift ? 'Move branch' : D.pivot ? 'Turn branch' : 'Move node', () => { S.topo[h] = JSON.parse(after); }); render(); }
});
document.addEventListener('dblclick', e => {
  const h = curH(); if (!h || !e.target.closest || !e.target.closest('#svg') || ST.tool !== 'select') return; const d = e.target.dataset || {};
  if (d.bend) { const [sid, i] = d.bend.split(':'); cmd('Remove bend', () => { topo(h).segs[sid].bends.splice(+i, 1); }); render(); return; }
  if (d.seg) { const p = svgPoint(e); cmd('Add bend', () => { const t = topo(h), sg = t.segs[d.seg], pts = segPts(t, sg); let bi = 0, bd = Infinity;
      for (let i = 0; i < pts.length - 1; i++) { const a = pts[i], b = pts[i + 1], dx = b.x - a.x, dy = b.y - a.y, L = dx * dx + dy * dy || 1, tt = Math.max(0, Math.min(1, ((p.x - a.x) * dx + (p.y - a.y) * dy) / L)), dd = Math.hypot(a.x + dx * tt - p.x, a.y + dy * tt - p.y); if (dd < bd) { bd = dd; bi = i; } }
      sg.bends = sg.bends || []; sg.bends.splice(bi, 0, { x: Math.round(p.x), y: Math.round(p.y) }); });
    ST.sel = { kind: 'seg', id: d.seg }; render(); toast('Bend added: drag it; double-click it to remove. The length does not change', true); }
});
document.addEventListener('wheel', e => {
  const h = curH(); if (!h || !e.target.closest || !e.target.closest('#svg')) return; e.preventDefault();
  const v = viewOf(h), p = svgPoint(e), f = e.deltaY < 0 ? 1.15 : 1 / 1.15, s = Math.max(0.3, Math.min(3, v.s * f));
  v.x = p.x - (p.x - v.x) * v.s / s; v.y = p.y - (p.y - v.y) * v.s / s; v.s = s; drawSvg(h, progress(h));
}, { passive: false });
document.addEventListener('dragstart', e => {
  const it = e.target.closest && e.target.closest('[data-item],[data-acc]'); if (!it) return;
  ST.dragItem = it.dataset.item || null; ST.dragAcc = it.dataset.acc || null; e.dataTransfer.setData('text/plain', it.dataset.item || it.dataset.acc); e.dataTransfer.effectAllowed = 'copy';
});
document.addEventListener('dragover', e => { if ((ST.dragItem || ST.dragAcc) && e.target.closest && e.target.closest('#canvas')) { e.preventDefault(); document.querySelectorAll('.droptarget').forEach(x => x.classList.remove('droptarget')); const el = document.elementFromPoint(e.clientX, e.clientY); if (el && el.dataset && (el.dataset.node || el.dataset.seg)) el.classList.add('droptarget'); } });
document.addEventListener('drop', e => {
  if (ST.dragAcc && e.target.closest && e.target.closest('#canvas') && curH()) { e.preventDefault(); const acc = ST.dragAcc; ST.dragAcc = null; const at = targetAt(e); if (EXT.drops.some(f => f(curH(), acc, at))) render(); return; }
  if (!ST.dragItem || !e.target.closest || !e.target.closest('#canvas')) return; e.preventDefault();
  const k = ST.dragItem; ST.dragItem = null;
  let h = curH(); const made = !h; if (!h) { h = newEmptyHarness(); setHarness(h); render(); }
  const at = $('#svg') ? targetAt(e) : null, merge = made, far = placedItems(h).length && !itemWires(k).some(w => { const o = otherOf(w, k); return o && nodeOfItem(h, o); });
  if (addItem(h, k, at)) { if (merge) mergeLast(`New harness ${htag(h)} with ${label(k)}`); ST.sel = { kind: 'item', id: k }; render(); if (showNode(h, nodeOfItem(h, k))) render();
    toast(made ? `${htag(h)} made with ${label(k)}: now the parts wired to it (top left)` : far ? `${label(k)} is on ${htag(h)} but shares no wire with it: a separate piece` : `${label(k)} added to ${htag(h)}`, true); }
});
document.addEventListener('dragend', () => { ST.dragItem = null; ST.dragAcc = null; });
document.addEventListener('input', e => { if (e.target.id === 'search') { ST.search = e.target.value; const pos = e.target.selectionStart; left(); const s = $('#search'); s.focus(); s.setSelectionRange(pos, pos); } });
document.addEventListener('change', e => {
  const t = e.target, h = ST.h;
  if (t.dataset.act === 'hField' && h) { if (t.dataset.f === 'name') harness(h).autoName = false; const ok = cmdUpdateHarness(h, { [t.dataset.f]: t.value.trim() }); if (ok) tick(); else toast('That tag is already used'); render(); }
  else if (t.dataset.act === 'segLen' && curH()) { const n = Math.round(+t.value); if (n > 0) cmd(`Length ${n} mm`, () => { const s = topo(h).segs[ST.sel.id]; s.len = n; s.check = false; }); render(); }
});
document.addEventListener('keydown', e => {
  if (e.target.closest && e.target.closest('input,select')) return;
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z') { e.preventDefault(); ACT.undo(); return; }
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'y') { e.preventDefault(); ACT.redo(); return; }
  if (e.key === 'Escape') { $('#overlay').hidden = true; $('#menu').hidden = true; if (ST.from) ST.from = null; else ST.tool = 'select'; render(); return; }
  if (!curH()) return;
  const k = e.key.toLowerCase();
  if (EXT.keys[k]) { EXT.keys[k](e); return; }
  if (k === 'r') turnSelected(e.shiftKey ? -15 : 15);
  else if (k === 'l') ACT.lengths(); else if (k === 'f') ACT.fit(); else if (k === 'b') { ST.tool = 'bundle'; ST.from = null; render(); } else if (k === 'v') { ST.tool = 'select'; ST.from = null; render(); }
  else if (e.key === 'Delete') ACT.delSel();
});
$('#qUndo').onclick = () => ACT.undo(); $('#qRedo').onclick = () => ACT.redo();
setInterval(() => { if (M.t0) status(); }, 1000);
reset('scratch');
window.addEventListener('load', () => render()); // after the feature files (studio-*.js) have added to EXT
