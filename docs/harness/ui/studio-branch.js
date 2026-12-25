// Harness Studio feature S10: where a shared signal branches (owner 2026-12-25: "thay vì đi từ chân S1.x1 chia ra s2.x1 và
// s3.x1, ta chọn điểm chia tại S2.x1"). A wire joins two pins, so a signal branches at the pin (or splice) where two wires
// meet. *Branch at...* takes one wire's end from there to another point of the same signal, or to a splice before it, in one
// step: what it is electrically stays the same, only the real wires change. The wire goes the way the signal already goes:
// through connectors both wires passed, its pieces before the new point are no longer needed; a connector on the way back
// gets a free cavity. The schematic is drawn after the real wires (one model, no second drawing to keep). Before the
// engineer chooses, each choice says what it does: wire saved, cavities freed, a sealed cavity with two wires, a wire that
// now carries more, a wire between harnesses. EPLAN decides the same at the T-node (target tracing) on the schematic.
'use strict';
const inlinePin = p => { const d = dev(p.dev); return !!(d && d.inline && (p.port === d.inline.M || p.port === d.inline.F)); };
const wireNums = () => [...new Set(S.wires.map(w => w.num))];
// a run from one of its two real ends: the connectors it passes, its pieces in order
function runFrom(num, from) {
  let ch = chainOf(num); if (!ch.length) return null;
  if (from && pinText(ch[0].from) !== from) ch = ch.slice().reverse().map(c => ({ w: c.w, from: c.to, to: c.from }));
  const hops = ch.slice(0, -1).map((c, i) => ({ dev: c.to.dev, enter: c.to.port, exit: ch[i + 1].from.port, cav: c.to.pin }));
  return { num, ch, hops, from: pinText(ch[0].from), to: pinText(ch[ch.length - 1].to) };
}
const runsAt = pin => wireNums().map(n => runFrom(n)).filter(r => r && (r.from === pin || r.to === pin)).map(r => r.num);
// every point of the signal reached from pin without wire `except`: the connectors passed and the wires taken to it
function reachFrom(pin, except) {
  const out = { [pin]: { hops: [], runs: [] } }, q = [pin], all = wireNums().filter(n => n !== except).map(n => runFrom(n)).filter(Boolean);
  while (q.length) { const p = q.shift(); for (const r0 of all) { if (r0.from !== p && r0.to !== p) continue; const r = r0.from === p ? r0 : runFrom(r0.num, p); if (out[r.to]) continue; out[r.to] = { hops: out[p].hops.concat(r.hops), runs: out[p].runs.concat([r.num]) }; q.push(r.to); } }
  return out;
}
// where the signal of a wire branches: pins and splices with two wires or more
function branchPoints(num) { const r = runFrom(num); if (!r) return []; return Object.keys(reachFrom(r.from)).filter(p => runsAt(p).length > 1); }
const kindOfPin = p => { const q = parsePin(p); return portKind(q.dev, q.port); };
const pinName = p => { const q = parsePin(p), k = kindOfPin(p); return k === 'splice' || k === 'stud' || k === 'ground' ? q.dev + (k === 'splice' ? '' : ':' + q.pin) : (Object.keys(dev(q.dev).ports).length > 1 || k === 'connector' ? q.dev + '.' + q.port : q.dev) + ':' + q.pin; };
const sealedPin = p => { const m = kindOfPin(p) === 'connector' && LIB.mating[endOf(parsePin(p))]; return !!(m && m.some(x => LIB.housings[x].seal !== 'none')); };
function freeCavity(tag) { const d = dev(tag); for (let i = 1; i <= d.inline.cavities; i++) if (!S.wires.some(w => [w.a, w.b].some(e => e.dev === tag && e.pin === String(i)))) return String(i); return null; }

// ---- the change itself (bodies of one undo step)
function setEnd(w, pin, to) { if (w.a === pin) w.a = to; else w.b = to; }
function noteChanged(nums) { S.redraw = [...new Set((S.redraw || []).concat(nums))]; S.byHarness = [...new Set((S.byHarness || []).concat(nums))]; }
function moveBranch(num, P, Q) {
  const r = runFrom(num, P), way = reachFrom(P, num)[Q]; if (!r || !way || P === Q) return false;
  noteChanged([num].concat(runsAt(P).filter(n => !drawnAtPin(n, P))));
  let k = 0; while (k < r.hops.length && k < way.hops.length && r.hops[k].dev === way.hops[k].dev && r.hops[k].enter === way.hops[k].enter) k++;
  const gone = r.ch.slice(0, k).map(c => c.w.id), keep = r.ch[k];
  S.wires = S.wires.filter(w => !gone.includes(w.id));
  let back = way.hops.slice(k).reverse().map(x => ({ dev: x.dev, enter: x.exit, exit: x.enter, cav: freeCavity(x.dev) })), cur = parsePin(Q);
  if (back.some(x => !x.cav)) back = []; // no free cavity on the way: one wire, shown as going between harnesses
  for (const x of back) { S.wires.push(Object.assign({}, keep.w, { id: 'w' + S.nextWire++, a: cur, b: { dev: x.dev, port: x.enter, pin: x.cav }, hand: null, gland: null })); cur = { dev: x.dev, port: x.exit, pin: x.cav }; }
  setEnd(keep.w, keep.from, cur); keep.w.hand = null; const wall = wallOf(keep.w); if (!wall) keep.w.gland = null;
  else if (!keep.w.gland) { const by = S.wires.find(w => way.runs.includes(w.num) && w.gland && wallOf(w) === wall); if (by) keep.w.gland = by.gland; } // through the wall where the signal already goes
  if (kindOfPin(P) === 'splice' && wiresAt(endOf(parsePin(P))).length === 2) dropSplice(parsePin(P).dev);
}
// a splice that joins only two wires is not needed: they become one wire, the number of the longer run, the larger size
function dropSplice(tag) {
  const ws = S.wires.filter(w => w.a.dev === tag || w.b.dev === tag); if (ws.length !== 2) return false;
  const size = w => S.wires.filter(x => x.num === w.num).length, [keep, other] = ws.slice().sort((a, b) => size(b) - size(a) || byNum(a.num, b.num)), gone = other.num;
  noteChanged([keep.num, gone]);
  setEnd(keep, keep.a.dev === tag ? keep.a : keep.b, other.a.dev === tag ? other.b : other.a); keep.csa = Math.max(keep.csa, other.csa);
  S.wires = S.wires.filter(w => w !== other); for (const w of S.wires) if (w.num === gone) w.num = keep.num;
  S.devices = S.devices.filter(d => d.tag !== tag);
  for (const h of Object.keys(S.other)) { const n = S.other[h][endKey(tag, 'S')]; if (n) { delete S.other[h][endKey(tag, 'S')]; letGo(h, n); } }
}
// every wire at pin Q goes to a splice just before it, and one wire goes on from the splice to Q
function spliceBefore(Q) {
  const q = parsePin(Q), ends = S.wires.flatMap(w => [w.a, w.b].filter(e => pinText(e) === Q).map(e => ({ w, e }))); if (ends.length < 2) return false;
  const h = endHarness(endOf(q)).h || wireHarness(ends[0].w).h, tag = nextTag('SP'), cab = insideOf(q), first = ends[0].w, num = String(Math.max(...S.wires.map(w => parseInt(w.num) || 0)) + 1);
  noteChanged(ends.map(x => x.w.num).concat([num]));
  const d = { tag, desc: 'Splice, before ' + pinName(Q), ports: { S: 'splice' }, madeInHarness: true }; if (cab) d.cabinet = cab; else d.loc = portLocation(q.dev, q.port); S.devices.push(d);
  S.newSyms = (S.newSyms || []).concat([{ tag, near: Q }]);
  for (const x of ends) setEnd(x.w, x.e, { dev: tag, port: 'S', pin: '1' });
  S.wires.push({ id: 'w' + S.nextWire++, num, a: { dev: tag, port: 'S', pin: '1' }, b: q, color: first.color, csa: Math.max(...ends.map(x => x.w.csa)), signal: first.signal, gland: null, hand: null });
  if (h && harness(h).topology && nodeOfItem(h, endOf(q))) placeBody(h, endKey(tag, 'S'));
}
function branchBody(num, P, Q, splice) { if (P !== Q && moveBranch(num, P, Q) === false) return false; if (splice) return spliceBefore(Q); }

// ---- what a choice does, worked out on the side (the project is not touched)
function wireFacts() {
  let mm = 0, open = 0, draft = false; for (const x of S.harnesses.filter(y => y.topology)) for (const r of routes(x.id)) { if (r.cut) { mm += r.cut; draft = draft || r.check; } else open++; }
  const cav = new Set(); for (const w of S.wires) for (const e of [w.a, w.b]) if (inlinePin(e)) cav.add(e.dev + ' cavity ' + e.pin);
  const walls = S.wires.filter(w => wallOf(w)); // wires through a cabinet wall, and those nobody said how
  return { none: S.wires.filter(w => { const r = wireHarness(w); return !r.h && r.src !== 'cross'; }).length, walls: walls.map(w => w.num + ' through ' + (w.gland || '?')), mm, open, draft, cav, n: S.wires.length, cross: S.wires.filter(w => wireHarness(w).src === 'cross').length, splices: S.devices.filter(d => d.ports.S === 'splice').map(d => d.tag) };
}
// which wires carry the moved wire's current now, and which no longer: the wires between the signal's feed (a fuse or relay
// in the cabinet, a stud, a ground point) and the point it branches from, after and before
function loadChange(num, P, Q) {
  const near = reachFrom(P, num), feed = Object.keys(near).sort((a, b) => near[a].runs.length - near[b].runs.length).find(p => ['stud', 'ground'].includes(kindOfPin(p)) || insideOf(parsePin(p)));
  if (P === Q) return { more: [], less: [] }; if (!feed) return { more: near[Q] ? near[Q].runs : [], less: [] };
  const to = reachFrom(feed, num), q = to[Q] ? to[Q].runs : [], p = to[P] ? to[P].runs : [];
  return { more: q.filter(x => !p.includes(x)), less: p.filter(x => !q.includes(x)) };
}
function effectOf(num, P, Q, splice) {
  const before = JSON.stringify(S), a = wireFacts(), { more, less } = loadChange(num, P, Q); let b = null, two = false;
  try { if (branchBody(num, P, Q, splice) !== false) { b = wireFacts(); two = !splice && sealedPin(Q) && runsAt(Q).length > 1; } } finally { S = JSON.parse(before); }
  if (!b) return null; const good = [], bad = [], d = b.mm - a.mm, freed = [...a.cav].filter(c => !b.cav.has(c)), used = [...b.cav].filter(c => !a.cav.has(c));
  if (d && b.open <= a.open) (d < 0 ? good : bad).push(`${(Math.abs(d) / 1000).toFixed(2)} m of wire ${d < 0 ? 'less' : 'more'}${a.draft ? ' (lengths from the draft)' : ''}`);
  if (freed.length) good.push('frees ' + freed.join(', ')); if (used.length) bad.push('takes ' + used.join(', '));
  const gone = a.splices.filter(t => !b.splices.includes(t)); if (gone.length) good.push(gone.join(', ') + ' is not needed any more');
  if (two) bad.push(`two wires in a sealed cavity of ${label(endOf(parsePin(Q)))}: the seal takes one`);
  if (more.length) bad.push(`wire ${more.join(', ')} now also carries the current of ${num}: check its size`);
  if (less.length) good.push(`wire ${less.join(', ')} no longer carries the current of ${num}`);
  for (const t of b.walls.filter(x => !a.walls.includes(x))) bad.push(t.endsWith('?') ? `wire ${t.split(' ')[0]} passes the cabinet wall: say through which gland` : `wire ${t}`);
  if (b.none > a.none) bad.push(`${b.none - a.none} wire${b.none - a.none > 1 ? 's' : ''} would be in no harness`);
  if (b.cross > a.cross) bad.push('goes between two harnesses: needs an inline connector');
  return { good, bad, stop: two };
}
function branchChoices(num, P) {
  const out = [], pts = Object.keys(reachFrom(P, num)).filter(q => q !== P).sort((a, b) => (kindOfPin(a) === 'splice') - (kindOfPin(b) === 'splice'));
  if (['connector', 'blade', 'terminal'].includes(kindOfPin(P)) && runsAt(P).length > 1) out.push({ Q: P, splice: true });
  for (const Q of pts) { const k = kindOfPin(Q); out.push({ Q, splice: false }); if (['connector', 'blade', 'terminal'].includes(k)) out.push({ Q, splice: true }); }
  return out.map(c => Object.assign(c, { fx: effectOf(num, P, c.Q, c.splice) })).filter(c => c.fx);
}
const choiceName = c => c.splice ? `Splice before ${pinName(c.Q)}` : kindOfPin(c.Q) === 'splice' ? `At splice ${pinName(c.Q)}` : ['stud', 'ground'].includes(kindOfPin(c.Q)) ? `At ${pinName(c.Q)}, a ring of its own` : `At ${pinName(c.Q)}, two wires on the pin`;
function branchMenu(num, P, at) {
  const r = runFrom(num, P), list = branchChoices(num, P), m = $('#menu'), box = at.getBoundingClientRect();
  m.innerHTML = `<div class="mh">Wire ${esc(num)} to ${esc(pinName(r.to))} branches off</div><button class="brnow" disabled><span class="ms">check</span><span><b>At ${esc(pinName(P))}</b><br><span class="dim">as it is now</span></span></button>`
    + list.map((c, i) => `<button data-br="${i}"><span class="ms">${c.splice ? 'fiber_manual_record' : 'call_split'}</span><span><b>${esc(choiceName(c))}</b>${c.fx.good.map(t => `<br><span class="fxg">${esc(t)}</span>`).join('')}${c.fx.bad.map(t => `<br><span class="fxb">${esc(t)}</span>`).join('')}</span></button>`).join('');
  m.hidden = false; m.classList.add('brmenu'); const H = m.offsetHeight, W = m.offsetWidth;
  m.style.left = Math.max(8, Math.min(box.left, innerWidth - W - 8)) + 'px'; m.style.top = Math.max(8, Math.min(box.bottom + 4, innerHeight - H - 8)) + 'px';
  m.querySelectorAll('[data-br]').forEach(b => b.onclick = ev => { ev.stopPropagation(); m.hidden = true; const c = list[+b.dataset.br];
    if (cmd(`Wire ${num} branches ${c.splice ? 'at a splice before' : 'at'} ${pinName(c.Q)}`, () => branchBody(num, P, c.Q, c.splice))) { render(); if (!$('#overlay').hidden && ST.ovDraw) ST.ovDraw(); toast(`Wire ${num}: ${choiceName(c)}. The schematic follows`, true); } });
}
// ---- the page: the branching of a part's signals; the wire clicked on the schematic
function branchRows(nums, limit) {
  const seen = new Set(); let html = '', n = 0;
  for (const num of nums) for (const P of branchPoints(num)) { if (seen.has(P)) continue; seen.add(P); if (++n > limit) continue; const rs = runsAt(P).map(x => runFrom(x, P)), sig = (rs.find(r => r.ch[0].w.signal) || rs[0]).ch[0].w.signal;
    html += `<div class="brp"><div class="brh"><span class="ms">call_split</span><b class="mono">${esc(pinName(P))}</b>${sig ? ` <span class="dim">${esc(sig)}</span>` : ''}</div>${rs.sort((a, b) => byNum(a.num, b.num)).map(r => `<div class="brr"><span class="mono"><b>${esc(r.num)}</b> → ${esc(pinName(r.to))}</span><button class="btn" data-act="branchAt" data-num="${esc(r.num)}" data-pin="${esc(P)}">Branch at… ▾</button></div>`).join('')}</div>`; }
  return html + (n > limit ? `<div class="lnote">${n - limit} more: click a wire above to see only its signal.</div>` : '');
}
EXT.itemSections.unshift(inTab('wires', (k, h) => { const hw = ST.hi && S.wires.find(w => w.id === ST.hi), html = branchRows(hw ? [hw.num] : [...new Set(itemWires(k).map(w => w.num))], 3); return html ? `<div class="rsec"><span class="ms">call_split</span>Where its signals branch</div>${html}` : ''; }));
const schBarBeforeBranch = EXT.schBar;
EXT.schBar = () => { let x = ''; if (ST.ovWire) { const r = runFrom(ST.ovWire); if (r) for (const P of [r.from, r.to]) if (runsAt(P).length > 1) x += `<button class="btn" data-act="branchAt" data-num="${esc(ST.ovWire)}" data-pin="${esc(P)}"><span class="ms">call_split</span>Branches at ${esc(pinName(P))} ▾</button>`; } return schBarBeforeBranch() + x; };
Object.assign(ACT, {
  branchAt: el => branchMenu(el.dataset.num, el.dataset.pin, el),
  spliceHere: el => { const Q = el.dataset.pin; if (cmd('Splice before ' + pinName(Q), () => spliceBefore(Q))) { render(); toast(`A splice before ${pinName(Q)}: one wire goes into the cavity`, true); } },
  dropSplice: el => { const t = el.dataset.tag; if (cmd('Take splice ' + t + ' out', () => dropSplice(t))) { render(); toast(`${t} is out: its two wires are one`, true); } },
});
EXT.checks.push((h, p, ck) => {
  let html = ''; const pins = {}; for (const w of wiresOfH(h)) for (const e of [w.a, w.b]) if (!inlinePin(e)) (pins[pinText(e)] = pins[pinText(e)] || []).push(w);
  for (const [q, ws] of Object.entries(pins)) if (ws.length > 1 && sealedPin(q)) html += ck('err', 'error', `<b>${ws.length}</b> wires in the sealed cavity ${esc(pinName(q))}`, `<span class="dim">Wires ${ws.map(w => esc(w.num)).join(', ')}: the seal takes one wire.</span><button class="btn primary" data-act="spliceHere" data-pin="${esc(q)}">Splice before it</button>`);
  for (const k of placedItems(h).filter(x => itemKind(x) === 'splice' && itemWires(x).length < 3)) html += ck('warn', 'fiber_manual_record', `Splice ${esc(label(k))} joins ${itemWires(k).length} wires only`, itemWires(k).length === 2 ? `<button class="btn" data-act="dropSplice" data-tag="${esc(k.split('.')[0])}">Take it out</button>` : '');
  return html;
});

// ---- the schematic follows: wires changed here are drawn again from pin to pin on the page that has both pins
function pinAt(pg, pin) { // where a pin is on a page, and the way a wire leaves it
  const q = parsePin(pin);
  for (const s of pg.symbols) { if (s.tag !== q.dev || !dev(s.tag)) continue; const p = symPins(s)[q.port + '.' + q.pin]; if (!p) continue;
    const dx = p[0] - s.x, dy = s.y === undefined ? 0 : p[1] - s.y; if (s.kind === 'splice' || s.kind === 'stud') return { x: p[0], y: p[1], dx: 0, dy: 0 };
    return Math.abs(dx) >= Math.abs(dy) ? { x: p[0], y: p[1], dx: Math.sign(dx), dy: 0 } : { x: p[0], y: p[1], dx: 0, dy: Math.sign(dy) }; }
  return null;
}
function drawnAtPin(num, pin) { for (const pg of SCHEMATIC) for (const [n, a, b, pts] of pg.wires) { if (n !== num) continue; const p = pinAt(pg, pin), e = a === pin ? pts[0] : b === pin ? pts[pts.length - 1] : null; if (e && p) return Math.abs(e[0] - p.x) + Math.abs(e[1] - p.y) < 0.1; } return true; }
function autoLine(pg, A, B) {
  const xs = [A.x + A.dx * 9, B.x + B.dx * 9, (A.x + B.x) / 2], ys = [A.y + A.dy * 9, B.y + B.dy * 9, (A.y + B.y) / 2], c = [];
  if (A.y === B.y || A.x === B.x) c.push([[A.x, A.y], [B.x, B.y]]);
  for (const x of xs) c.push([[A.x, A.y], [x, A.y], [x, B.y], [B.x, B.y]]); for (const y of ys) c.push([[A.x, A.y], [A.x, y], [B.x, y], [B.x, B.y]]);
  c.push([[A.x, A.y], [A.x, B.y], [B.x, B.y]], [[A.x, A.y], [B.x, A.y], [B.x, B.y]]);
  const score = pts => { pts = pts.filter((p, i) => !i || p[0] !== pts[i - 1][0] || p[1] !== pts[i - 1][1]); let s = pts.length * 4; const f = pts[1], l = pts[pts.length - 2]; if (!f) return 1e9;
    if ((A.dx || A.dy) && Math.sign(f[0] - A.x) * A.dx + Math.sign(f[1] - A.y) * A.dy <= 0) s += 500; if ((B.dx || B.dy) && Math.sign(l[0] - B.x) * B.dx + Math.sign(l[1] - B.y) * B.dy <= 0) s += 500;
    for (let i = 1; i < pts.length; i++) { const [p, q] = [pts[i - 1], pts[i]]; s += Math.abs(p[0] - q[0]) + Math.abs(p[1] - q[1]);
      for (const y of pg.symbols) { if (y.y === undefined) continue; const hw = 5, x0 = Math.min(p[0], q[0]), x1 = Math.max(p[0], q[0]), y0 = Math.min(p[1], q[1]), y1 = Math.max(p[1], q[1]); if (x0 < y.x + hw && x1 > y.x - hw && y0 < y.y + hw && y1 > y.y - hw && !['splice', 'stud'].includes(y.kind)) s += 300; } }
    return s; };
  return c.sort((a, b) => score(a) - score(b))[0];
}
pageNow = function (pg) {
  const redraw = new Set(S.redraw || []), gone = pg.symbols.some(s => !dev(s.tag)); if (!redraw.size && !gone) return pg;
  const withSyms = p => { const q = Object.assign({}, p, { symbols: p.symbols.filter(s => dev(s.tag)) });
    for (const n of S.newSyms || []) { if (!dev(n.tag)) continue; const at = pinAt(p, n.near); if (!at || SCHEMATIC.find(z => pinAt(z, n.near)) !== p) continue; const x = at.x + at.dx * 16, y = at.y + at.dy * 16; q.symbols.push({ tag: n.tag, kind: 'splice', x, y, pins: { 'S.1': [x, y] } }); }
    return q; };
  const pages = SCHEMATIC.map(withSyms), me = pages[SCHEMATIC.indexOf(pg)] || withSyms(pg), notes = me.notes.slice(), wires = me.wires.filter(w => !redraw.has(w[0]));
  for (const w of S.wires.filter(x => redraw.has(x.num))) {
    const a = pinText(w.a), b = pinText(w.b), home = pages.find(z => pinAt(z, a) && pinAt(z, b));
    if (home === me) { const pts = autoLine(me, pinAt(me, a), pinAt(me, b)); wires.push([w.num, a, b, pts]); if (w.gland && wallOf(w)) notes.push({ x: pts[1][0] + 2, y: (pts[0][1] + pts[1][1]) / 2 + 6, text: `${w.num} through ${w.gland}` }); }
    else if (!home) for (const [p, o] of [[a, b], [b, a]]) { const at = pinAt(me, p); if (!at || pages.find(z => pinAt(z, p)) !== me) continue; const x = at.x + (at.dx || (at.dy ? 0 : 1)) * 12, y = at.y + at.dy * 12, op = pages.find(z => pinAt(z, o)); wires.push([w.num, p, o, [[at.x, at.y], [x, y]]]); notes.push({ x: x + 1, y: y - 1, text: `${w.num} → ${o}${op ? ', page ' + op.n : ''}` }); }
  }
  const touches = d => wires.filter(w => w[3].some((p, i) => { const q = w[3][i + 1]; if (!q) return p[0] === d[0] && p[1] === d[1]; return d[0] >= Math.min(p[0], q[0]) && d[0] <= Math.max(p[0], q[0]) && d[1] >= Math.min(p[1], q[1]) && d[1] <= Math.max(p[1], q[1]); })).length;
  const dots = me.dots.filter(d => touches(d) > 1), ends = {}; for (const w of wires) for (const p of [w[3][0], w[3][w[3].length - 1]]) ends[p.join()] = (ends[p.join()] || 0) + 1;
  for (const [p, n] of Object.entries(ends)) if (n > 1) dots.push(p.split(',').map(Number));
  return Object.assign(me, { wires, dots, notes });
};
