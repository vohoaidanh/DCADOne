// Harness Studio feature S25: a harness of a real size (2026-12-26; docs/harness/reference-machine.md: 78 parts and 154 wires on one harness). One way of laying out
// for Generate, Add all and Tidy: the trunk straight from where the harness starts, the parts of one place next to each other in the order of the list of
// locations, the ends of one device at one point, nothing on anything else, and the trunk folded into as many rows as let the letters come out largest on the
// paper of the harness. What is worked out many times while the page is drawn is worked out once (withMemo).
'use strict';
let MEMO = null; // only while nothing changes: a drawing, a list of proposals; never inside a command
const memo = (name, key, f) => { if (!MEMO) return f(); const m = MEMO[name] = MEMO[name] || new Map(); if (!m.has(key)) m.set(key, f()); return m.get(key); };
const withMemo = f => { if (MEMO) return f(); MEMO = {}; try { return f(); } finally { MEMO = null; } };
{ const wh = wireHarness, all = allItems, rt = routes, at = itemsAt, sg = suggestions, dr = drawSvg, rd = render, op = openPrints, oc = openChoices;
  wireHarness = w => memo('harness', w, () => wh(w)); allItems = () => memo('items', 0, all); routes = h => memo('routes', h, () => rt(h)); openChoices = h => memo('choices', h, () => oc(h));
  itemsAt = (h, n) => { if (!MEMO) return at(h, n); const m = memo('at', h, () => { const o = {}; for (const k of allItems()) { const x = nodeOfItem(h, k); if (x) (o[x] = o[x] || []).push(k); } return o; }); return m[n] || []; };
  suggestions = () => withMemo(sg); drawSvg = (h, p) => withMemo(() => dr(h, p)); render = () => withMemo(rd); openPrints = () => withMemo(op); }

// ---- the tree of a new harness: which parts stand at one point, and what hangs beside what
function standTogether(items) { // the ends of a device that have no housing stand at one point; a connector stands alone
  const out = [], by = {}; for (const k of items) { if (EXT.place[itemKind(k)]) continue; const t = k.split('.')[0], own = isDirect(k) && itemKind(k) !== 'ground'; if (own && by[t]) { by[t].keys.push(k); continue; } const c = { keys: [k], place: itemPlace(k) }; if (own) by[t] = c; out.push(c); }
  return out;
}
function buildTree(h, items) {
  const C = standTogether(items), first = C.find(c => c.keys.includes(items[0])), order = S.locations.map(l => l.code), rank = p => p === first.place ? -1 : order.includes(p) ? order.indexOf(p) : 99, rest = C.filter(c => c !== first).sort((a, b) => rank(a.place) - rank(b.place));
  const put = (c, n) => c.keys.forEach(k => putItem(h, k, n)); let prev = newNode(h, { x: 0, y: 0 }); put(first, prev);
  for (let i = 0; i < rest.length;) { const two = rest[i + 1] && rest[i + 1].place === rest[i].place && !(rest.length - i === 1) ? 2 : 1, group = rest.slice(i, i + two); i += two;
    if (i >= rest.length && two === 1) { const n = newNode(h, { x: 0, y: 0 }); addSeg(h, prev, n); put(group[0], n); break; } // the last one ends the trunk
    const b = newNode(h, { x: 0, y: 0 }); addSeg(h, prev, b); prev = b; for (const c of group) { const n = newNode(h, { x: 0, y: 0 }); addSeg(h, b, n); put(c, n); } }
  for (const k of items) if (EXT.place[itemKind(k)]) placeBody(h, k);
}
layoutTrunk = function (h, items) { buildTree(h, items); arrange(h); };
// where a splice goes: as before (studio-inplace.js), the ways from its ends worked out once each
spliceSpot = (h, k) => withMemo(() => {
  const t = topo(h), ends = itemWires(k).map(w => otherOf(w, k)).map(o => o && nodeOfItem(h, o)).filter(Boolean), segs = Object.values(t.segs); if (!segs.length || !ends.length) return null;
  const nb = {}; for (const s of segs) { (nb[s.a] = nb[s.a] || []).push([s.b, s]); (nb[s.b] = nb[s.b] || []).push([s.a, s]); }
  const from = e => { const d = { [e]: 0 }, via = {}, done = new Set(); for (;;) { let u = null; for (const n in d) if (!done.has(n) && (u === null || d[n] < d[u])) u = n; if (u === null) return { d, via }; done.add(u); for (const [v, s] of nb[u] || []) if (d[v] === undefined || d[u] + s.len < d[v]) { d[v] = d[u] + s.len; via[v] = s.id; } } };
  const maps = {}; for (const e of new Set(ends)) maps[e] = from(e); let best = null; for (const n in nb) { if (ends.some(e => maps[e].d[n] === undefined)) continue; const c = ends.reduce((x, e) => x + maps[e].d[n], 0) + (itemsAt(h, n).length ? 1 : 0); if (!best || c < best.c) best = { c, n }; }
  if (!best) return null; const far = s => s.a === best.n ? s.b : s.a, score = s => (isSpliceNode(h, far(s)) ? -10 : 0) + ends.filter(e => maps[e].via[best.n] === s.id).length + s.len / 1e6, s = (nb[best.n] || []).map(x => x[1]).sort((a, b) => score(b) - score(a))[0]; if (!s) return null;
  const d = Math.min(100, Math.round(s.len / 20) * 10); return { seg: s.id, mm: s.a === best.n ? d : s.len - d, short: s.a === best.n ? 'a' : 'b' };
});

// ---- the room of what stands at a point, its branch coming in from the other side: boxes seen from the point
const WAY = { u: { x: 0, y: -1 }, d: { x: 0, y: 1 }, l: { x: -1, y: 0 }, r: { x: 1, y: 0 } };
function tableSize(h, k) { const rows = tableRows(h, k); if (!rows.length) return null; const cw = colsOf(h, k, rows).reduce((n, c) => n + c.w, 0), g = Math.ceil(rows.length / TABLE_MAX); return { w: cw * g + (g - 1) * 8, h: 32 + Math.ceil(rows.length / g) * 14 }; }
function roomAt(h, n, way) {
  const O = WAY[way], out = [[-12, -12, 24, 24]]; for (const k of itemsAt(h, n)) { const kind = itemKind(k);
    if (isDirect(k)) { if (firstOf(h, n, k)) { const B = tailBox(h, n, k, O); out.push([B.x, B.y, B.w, B.h]); } continue; } if (kind === 'splice') { out.push([-20, -34, 56, 68]); continue; }
    const dist = kind === 'connector' ? 54 : 30, lw = nameW(k), lx = O.x * dist, ly = O.y > .35 ? O.y * dist + 10 : O.y < -.35 ? O.y * dist - 14 : -3; out.push([O.x ? O.x * 20 - 26 : -26, O.y ? O.y * 20 - 26 : -26, 52, 52], [O.x > 0 ? lx : O.x < 0 ? lx - lw : -lw / 2, ly - 14, lw, 32]);
    const T = tableOn(h, k) && tableSize(h, k), out1 = Math.max(130, Math.ceil((dist + lw + 24 - 130) / 14) * 14 + 130); if (T) out.push([O.x > 0 ? out1 : O.x < 0 ? -out1 - T.w : -T.w / 2, O.y > 0 ? 109 : O.y < 0 ? -109 - T.h : -T.h / 2, T.w, T.h]); } // as studio-tables.js puts it: beyond the name
  return out;
}
const boxHits = (a, b, g) => a[0] < b[0] + b[2] + g && b[0] < a[0] + a[2] + g && a[1] < b[1] + b[3] + g && b[1] < a[1] + a[3] + g, clash = (A, B, g) => A.some(a => B.some(b => boxHits(a, b, g))), moved = (B, x, y) => B.map(b => [b[0] + x, b[1] + y, b[2], b[3]]);
const extent = B => ({ x0: Math.min(...B.map(b => b[0])), x1: Math.max(...B.map(b => b[0] + b[2])), y0: Math.min(...B.map(b => b[1])), y1: Math.max(...B.map(b => b[1] + b[3])) });
const lineBox = (x, y, d, len) => d.x ? [Math.min(x, x + d.x * len), y - 6, len, 12] : [x - 6, Math.min(y, y + d.y * len), 12, len];
// a branch, from its first point on: { at: { node: [x, y] }, boxes }; its longest way straight on, the others to the sides
function branchPlan(h, n, way, kids) {
  const ks = kids[n] || [], at = { [n]: [0, 0] }, boxes = ks.length && !itemsAt(h, n).length ? [[-8, -8, 16, 16]] : roomAt(h, n, way), own = boxes.length, turn = WAY[way].x ? ['u', 'd'] : ['r', 'l'];
  const hang = (k, w, from) => { const P = branchPlan(h, k, w, kids), E = WAY[w]; for (let g = from; ; g += 16) { const x = E.x * g, y = E.y * g, B = moved(P.boxes, x, y), L = lineBox(E.x * 14, E.y * 14, E, Math.max(4, g - 28)), others = boxes.slice(own); if (g < 1600 && (clash(B, boxes, 6) || clash([L], others, 0))) continue; boxes.push(...B, L); for (const [id, p] of Object.entries(P.at)) at[id] = [p[0] + x, p[1] + y]; return; } };
  ks.slice(1).forEach((k, i) => hang(k, turn[i % 2], 70 + Math.floor(i / 2) * 60)); if (ks.length) hang(ks[0], way, 70); return { at, boxes, e: extent(boxes) };
}
// one row of the trunk, laid from the right to the left, because what stands at a branch runs to the right of it: each branch goes up or down, whichever needs less room, over
// what stands there already. nodes: from the right; way(n): how the part on the trunk itself stands
function rowPlan(h, nodes, kids, plans, way, inRow) {
  const at = {}, all = [], side = { u: [], d: [] }, near = inRow.size > 14 ? 70 : 124, stub = inRow.size > 14 ? 66 : 104; let x = 0, first = true; // a small harness has room for its lengths to be read
  for (const n of nodes) {
    const own = itemsAt(h, n).length ? roomAt(h, n, way(n)) : [[-9, -9, 18, 18]], hang = (kids[n] || []).filter(k => !inRow.has(k)); let best = null;
    for (let step = first ? 0 : near; step < 2400; step += 14) { if (best && step > best.c) break; const X = x - step, mine = moved(own, X, 0); if (!first && clash(mine, all, 4)) continue; let c = step, out = [], more = { u: [], d: [] };
      for (const k of hang) { let b = null; for (const w of ['u', 'd']) { const P = plans(k, w), e = P.e, L = side[w].concat(more[w]); if (L.some(q => q[0] < X + 9 && q[0] + q[2] > X - 9)) continue; // its line would run through something
            let g = stub; for (const q of L) if (q[0] < X + e.x1 + 8 && q[0] + q[2] > X + e.x0 - 8) g = Math.max(g, w === 'u' ? e.y1 - q[1] + 10 : q[1] + q[3] - e.y0 + 10); const cost = (g - stub) * .5 + (w === 'd' ? 1 : 0); if (g < 900 && (!b || cost < b.cost)) b = { cost, k, w, g, P }; }
        if (!b) { out = null; break; } out.push(b); c += b.cost; more[b.w].push(...moved(b.P.boxes, X, WAY[b.w].y * b.g), lineBox(X, 0, WAY[b.w], b.g)); }
      if (out && (!best || c < best.c)) best = { c, X, out, mine, more }; if (first) break; }
    if (!best) { const X = x - 300; best = { X, mine: moved(own, X, 0), more: { u: [], d: [] }, out: hang.map((k, i) => ({ k, w: i % 2 ? 'd' : 'u', g: 900, P: plans(k, i % 2 ? 'd' : 'u') })) }; }
    if (!first) all.push([best.X, -7, x - best.X, 14]); x = best.X; first = false; at[n] = [x, 0]; all.push(...best.mine, ...best.more.u, ...best.more.d); for (const w of ['u', 'd']) side[w].push(...best.more[w], ...best.mine.filter(b => (w === 'u' ? b[1] : b[1] + b[3]) * WAY[w].y > 20)); for (const b of best.out) for (const [id, p] of Object.entries(b.P.at)) at[id] = [p[0] + x, p[1] + WAY[b.w].y * b.g];
  }
  return { at, e: extent(all) };
}
// the trunk in rows of at most Wr; every second row runs back
function trunkPlan(h, trunk, kids, Wr, plans) {
  const inRow = new Set(trunk), rows = []; for (let i = 0, sign = 1; i < trunk.length; sign = -sign) { const row = m => { const list = trunk.slice(i, m); return rowPlan(h, sign > 0 ? list.slice().reverse() : list, kids, plans, n => n === trunk[0] ? (trunk.length > 1 ? 'l' : 'r') : n === trunk.at(-1) ? (sign > 0 ? 'r' : 'l') : 'u', inRow); };
    let m = Math.min(trunk.length, i + 1), R = row(m); if (Wr === Infinity) { m = trunk.length; R = row(m); } else for (let lo = m, hi = trunk.length; lo < hi;) { const mid = Math.ceil((lo + hi) / 2), Q = row(mid); if (Q.e.x1 - Q.e.x0 <= Wr) { lo = mid; m = mid; R = Q; } else hi = mid - 1; }
    rows.push({ ...R, sign, ids: trunk.slice(i, m) }); i = m; }
  const W = Math.max(...rows.map(r => r.e.x1 - r.e.x0)), at = {}, turns = []; let y = 0;
  rows.forEach((r, i) => { const dx = r.sign > 0 ? -r.e.x0 : W - r.e.x1; if (i) y += rows[i - 1].e.y1 - r.e.y0 + 24; for (const [id, p] of Object.entries(r.at)) at[id] = [p[0] + dx, p[1] + y]; if (i) turns.push({ a: rows[i - 1].ids.at(-1), b: r.ids[0], X: r.sign > 0 ? -26 : W + 26 }); });
  const m = rows.length > 1 ? 34 : 0; return { at, turns, m, W, list: rows, rows: rows.length, box: { x: -m, y: rows[0].e.y0, width: W + 2 * m, height: y + rows.at(-1).e.y1 - rows[0].e.y0 } };
}
// a harness too large for one sheet goes over several of them, cut between two rows of its trunk; each has the frame and the title block, the bundle that goes on says where.
// S.sheets[h] = how many; topo(h).sheet = how the drawing was laid out for them: { n, id: the paper, sc, tx, ty, step: mm from one sheet to the next }
const sheetsOf = h => (S.sheets || {})[h] || 1;
function shareRows(P, n) { // the rows on n sheets, none much fuller than the others: [[row, …], …]
  const H = P.list.map(r => r.e.y1 - r.e.y0 + 24); if (n > H.length) return null; const best = {}, go = (i, k) => { if (!k) return i === H.length ? { max: 0, cut: [] } : null; const key = i + '|' + k; if (best[key] !== undefined) return best[key]; let b = null, sum = 0; for (let j = i; j <= H.length - k; j++) { sum += H[j]; const r = go(j + 1, k - 1); if (r) { const max = Math.max(sum, r.max); if (!b || max < b.max) b = { max, cut: [j + 1, ...r.cut] }; } } return best[key] = b; };
  const r = go(0, n); let i = 0; return r && r.cut.map(j => { const g = P.list.slice(i, j); i = j; return g; });
}
function planMany(h, trunk, kids, plans, wide, n) { // the widths of a row tried, the one with the largest letters
  const F = frameOf(paperOf(h)), A = { x: F.L + 4, y: F.T + 4, w: F.R - F.L - 8, h: F.tbTop - F.T - 8 }; let best = null;
  for (let f = .9; f > .04; f *= .88) { const W = wide * f; if (W < 420) break; const P = trunkPlan(h, trunk, kids, W, plans), G = shareRows(P, n); if (!G) continue; const tall = Math.max(...G.map(g => g.reduce((s, r) => s + r.e.y1 - r.e.y0 + 24, 0))), sc = Math.min(SMAX, A.w / (P.W + 2 * P.m), A.h / tall); if (!best || sc > best.sc * 1.01) best = { P, G, sc, F, A }; }
  if (!best) return null; const { P, G, sc } = best, step = F.h + 14, at = {}, turns = P.turns; G.forEach((g, i) => { const H = g.reduce((s, r) => s + r.e.y1 - r.e.y0 + 24, -24); let y = i * step / sc + (A.h / sc - H) / 2; for (const r of g) { y -= r.e.y0; const dx = r.sign > 0 ? -r.e.x0 : P.W - r.e.x1; for (const [id, p] of Object.entries(r.at)) at[id] = [p[0] + dx, p[1] + y]; y += r.e.y1 + 24; } });
  return { at, turns, box: { x: 0, y: 0 }, sheet: { n, id: paperOf(h), sc, tx: A.x + (A.w - P.W * sc) / 2, ty: A.y, step }, sc };
}
// the drawing of a harness laid out anew: only where things are drawn; what the harness is and its lengths stay as they are
function arrange(h) { withMemo(() => {
  const t = topo(h), num = id => parseInt(id.slice(1)) || 0, parts = Object.keys(t.nodes).filter(id => itemsAt(h, id).length).sort((a, b) => num(a) - num(b)), start = parts.find(n => !isSpliceNode(h, n)) || parts[0] || trunkStart(h); if (!start) return; let shift = 0;
  const seen = new Set(); for (const root of [start, ...Object.keys(t.nodes)]) { if (seen.has(root)) continue; const kids = {}, q = [root]; seen.add(root); // each piece of it by itself, one under the other
    while (q.length) { const u = q.shift(); kids[u] = []; for (const v of neighbours(h, u)) if (!seen.has(v)) { seen.add(v); kids[u].push(v); q.push(v); } }
    const len = {}, depth = n => len[n] || (len[n] = 1 + Math.max(0, ...kids[n].map(depth))); for (const u in kids) kids[u].sort((a, b) => depth(b) - depth(a)); const trunk = [root]; while (kids[trunk.at(-1)].length) trunk.push(kids[trunk.at(-1)][0]);
    const made = {}, plans = (k, w) => made[k + w] || (made[k + w] = branchPlan(h, k, w, kids)), one = trunkPlan(h, trunk, kids, Infinity, plans), widths = one.box.width > 900 ? [.75, .55, .42, .33, .27, .22, .18, .15].map(f => one.box.width * f).filter(w => w > 500) : []; let best = null;
    const many = sheetsOf(h) > 1 && root === start && Object.keys(t.nodes).length === seen.size ? planMany(h, trunk, kids, plans, one.box.width, sheetsOf(h)) : null; delete t.sheet; if (many) { t.sheet = many.sheet; best = { sc: many.sc, P: many }; }
    if (!many) for (const P of [one, ...widths.map(w => trunkPlan(h, trunk, kids, w, plans))]) { const sc = sheetPlans(h, P.box)[0].area.sc; if (!best || sc > best.sc * 1.03) best = { sc, P }; }
    const P = best.P; for (const [id, p] of Object.entries(P.at)) { t.nodes[id].x = Math.round(p[0]); t.nodes[id].y = Math.round(p[1] - P.box.y + shift); } for (const s of Object.values(t.segs)) if (P.at[s.a]) delete s.bends;
    for (const u of P.turns) { const s = segBetween(h, u.a, u.b); if (s) { const p = [{ x: Math.round(u.X), y: t.nodes[u.a].y }, { x: Math.round(u.X), y: t.nodes[u.b].y }]; s.bends = s.a === u.a ? p : p.reverse(); } } shift += P.box.height + 60; }
  t.tables = {}; delete (ST.sheetAt || {})[h]; }); }
tidy = h => Object.keys(topo(h).nodes).length ? cmd(`Tidy the drawing of ${htag(h)}`, () => arrange(h)) : false;
// every part wired to it: a harness that has its first part only is laid out as a whole; to one already drawn a few parts are added where they belong
{ const few = addAllWired; addAllWired = function (h) { const list = withMemo(() => frontier(h)); if (list.length < 5) return few(h); return cmd(`Add ${list.length} wired parts to ${htag(h)}`, () => { let more = list; if (placedItems(h).length > 2) { for (const k of list) placeBody(h, k); arrange(h); } else { const was = placedItems(h); for (const k of was) { if (itemKind(k) === 'connector') S.ends[k] = Object.assign({}, S.ends[k], { node: null }); else delete S.other[h][k]; } S.topo[h] = Object.assign(topo(h), { nodes: {}, segs: {} }); layoutTrunk(h, was.concat(more)); } autoName(h); }); }; }
