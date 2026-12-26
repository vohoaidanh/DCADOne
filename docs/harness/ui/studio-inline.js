// Harness Studio feature S3: inline connectors on the drawing. (1) An inline connector dropped on a bundle cuts it there:
// every wire through that point becomes two wires with one number (a run, D-H42, HADR-0001), the M half on this side, the F
// half on the other; the part beyond becomes a new harness, or stays in this one as a service break. (2) A wire between two
// harnesses is fixed from the checklist: put one end in the other harness, or an inline connector between them, one step.
// Capital and EPLAN do the split from a dialog of wires and cavities; here the bundle the engineer points at says which wires.
'use strict';
// mating pairs for new inline connectors (made-up parts of the mockup, as in studio-parts.js)
Object.assign(LIB.housings, {
  DT2R: { name: 'DT 2-way receptacle housing', cav: 2, seal: 'mat', term: 'DT16P', plug: 'DT size 16 cavity plug', lock: 'DT 2-way wedge lock' },
  DT12R: { name: 'DT 12-way receptacle housing', cav: 12, seal: 'mat', term: 'DT16P', plug: 'DT size 16 cavity plug', lock: 'DT 12-way wedge lock' },
});
const INLINE_SIZES = [[2, 'DT2R', 'DT2P'], [4, 'DT4R', 'DT4P'], [12, 'DT12R', 'DT12P']];
function nextInlineTag() { let i = 21; while (dev('X' + i)) i++; return 'X' + i; }
// make an inline connector for wires: each wire is cut; the end nearOf(w) stays on the M half, the other goes to the F half
function makeInline(wires, nearOf, place) {
  const tag = nextInlineTag(), size = INLINE_SIZES.find(x => x[0] >= wires.length) || INLINE_SIZES[INLINE_SIZES.length - 1];
  S.devices.push({ tag, desc: `Inline connector, ${size[0]}-way`, ports: { M: 'connector', F: 'connector' }, inline: { M: 'M', F: 'F', cavities: size[0] }, isInline: true, madeInHarness: true, portLoc: { M: place.m, F: place.f } });
  LIB.mating[tag + '.M'] = [size[1]]; LIB.mating[tag + '.F'] = [size[2]];
  wires.forEach((w, i) => {
    const near = nearOf(w), far = near === w.a ? w.b : w.a, cav = String(i + 1), wall = wallOf(w);
    const piece = Object.assign({}, w, { id: 'w' + S.nextWire++, a: { dev: tag, port: 'F', pin: cav }, b: far, hand: null, gland: wall && insideOf(far) === wall ? w.gland : null });
    Object.assign(w, { a: near, b: { dev: tag, port: 'M', pin: cav }, hand: null, gland: wall && insideOf(near) === wall ? w.gland : null });
    S.wires.push(piece);
  });
  return tag;
}
// cut the harness h on bundle sid at point p; newHarness: the far side becomes a harness of its own
// which side of a cut leaves (0 = the bundle's end a, 1 = b): never the side at the cabinet, else the one with fewer parts
function leavingSide(items) { const e = items.map(ks => ks.some(isEntry)); return e[0] !== e[1] ? (e[0] ? 1 : 0) : items[0].length <= items[1].length ? 0 : 1; }
function cutAt(h, sid, p, newHarness, mm, tagOf, farPick) { // mm: the exact place, from the bundle's end a; tagOf: the new harness's tag
  const crossing = routes(h).filter(r => r.path && r.path.includes(sid)).map(r => r.w);
  if (!crossing.length) { toast('No wire goes through that bundle'); return null; }
  let made = null;
  cmd(newHarness ? `Split ${htag(h)} with an inline connector` : `Service break in ${htag(h)}`, () => {
    const t = topo(h), total = t.segs[sid].len, before = new Set(Object.keys(t.segs)), n = splitSeg(h, sid, p); if (mm) { t.segs[sid].len = mm; t.segs[Object.keys(t.segs).find(x => !before.has(x))].len = total - mm; }
    const nb = neighbours(h, n);
    const sides = nb.map(m => sideOf(h, m, n));
    const fi = farPick !== undefined ? farPick : leavingSide(sides.map(x => [...x].flatMap(id => itemsAt(h, id)))), far = sides[fi], farNb = nb[fi];
    const N = t.nodes[n], F = t.nodes[farNb], l = Math.hypot(F.x - N.x, F.y - N.y) || 1, nF = newNode(h, { x: N.x + (F.x - N.x) / l * 30, y: N.y + (F.y - N.y) / l * 30 });
    const sg = segBetween(h, n, farNb); if (sg.a === n) sg.a = nF; else sg.b = nF;
    far.add(nF);
    const farItems = [...far].flatMap(id => itemsAt(h, id)), nearItems = Object.keys(t.nodes).filter(id => !far.has(id)).flatMap(id => itemsAt(h, id));
    const placeOf = ks => ks.map(itemPlace).find(x => x && x !== '-' && !x.startsWith('wall')) || null;
    const tag = makeInline(crossing, w => far.has(nodeOfItem(h, placedKey(w, w.a))) ? w.b : w.a, { m: placeOf(nearItems), f: placeOf(farItems) });
    S.ends[tag + '.M'] = { hand: h, node: n }; S.ends[tag + '.F'] = { hand: h, node: nF };
    if (newHarness) { // the far side, with its parts and what is drawn on it, moves to a new harness
      const h2 = addHarness({ tag: tagOf || nextTag('W'), name: 'New harness' }), t2 = topo(h2);
      for (const id of far) { t2.nodes[id] = t.nodes[id]; delete t.nodes[id]; }
      for (const s of Object.values(t.segs)) if (far.has(s.a) && far.has(s.b)) { t2.segs[s.id] = s; delete t.segs[s.id]; }
      for (const [k, nid] of Object.entries(S.other[h])) if (far.has(nid)) { S.other[h2][k] = nid; delete S.other[h][k]; }
      for (const k of Object.keys(S.ends)) if (far.has(S.ends[k].node)) S.ends[k].hand = h2;
      if (t.tables) { t2.tables = {}; for (const k of Object.keys(t.tables)) if (far.has(nodeOfItem(h2, k))) { t2.tables[k] = t.tables[k]; delete t.tables[k]; } }
      if (t.noTable) { t2.noTable = {}; for (const k of Object.keys(t.noTable)) if (far.has(nodeOfItem(h2, k))) { t2.noTable[k] = t.noTable[k]; delete t.noTable[k]; } }
      for (const bag of ['look', 'paper', 'onSheet']) if (S[bag] && S[bag][h]) S[bag][h2] = JSON.parse(JSON.stringify(S[bag][h])); // it looks like the harness it was a part of
      for (const bag of ['prot']) if (S[bag] && S[bag][h]) { S[bag][h2] = {}; for (const id of Object.keys(S[bag][h])) if (t2.segs[id] || t2.nodes[id]) { S[bag][h2][id] = S[bag][h][id]; delete S[bag][h][id]; } }
      harness(h2).autoName = true; autoName(h2); if (harness(h).autoName) autoName(h); made = h2;
    }
  });
  return { h2: made, n: crossing.length };
}
// a wire between h and another harness: put one end in the other harness, or an inline connector between them
function crossFixes(h) {
  const out = [];
  for (const w of S.wires) { const r = wireHarness(w); if (r.src !== 'cross' || !r.cross.includes(h)) continue;
    const other = r.cross.find(x => x !== h), ends = r.crossEnds; out.push({ w, other, mine: ends.find(k => endHarness(k).h === h), theirs: ends.find(k => endHarness(k).h === other) }); }
  return out;
}
function moveTo(k, from, to) {
  return cmd(`Put ${label(k)} in ${htag(to)}`, () => {
    const n = nodeOfItem(from, k); if (n) { S.ends[k] = Object.assign({}, S.ends[k], { node: null, hand: null }); pruneFrom(from, n); }
    if (harness(to).topology) placeBody(to, k); else S.ends[k] = Object.assign({}, S.ends[k], { hand: to });
  });
}
function inlineBetween(h, other) {
  const fx = crossFixes(h).filter(f => f.other === other); if (!fx.length) return null;
  let tag = null;
  cmd(`Inline connector between ${htag(h)} and ${htag(other)}`, () => {
    const mineOf = w => { const k = wireHarness(w).crossEnds.find(x => endHarness(x).h === h); return endOf(w.a) === k ? w.a : w.b; };
    tag = makeInline(fx.map(f => f.w), mineOf, { m: itemPlace(fx[0].mine), f: itemPlace(fx[0].theirs) });
    S.ends[tag + '.M'] = { hand: h }; S.ends[tag + '.F'] = { hand: other };
    for (const [hh, half] of [[h, 'M'], [other, 'F']]) if (harness(hh).topology) placeBody(hh, tag + '.' + half);
  });
  return tag;
}
// ---- page: the checklist lines; the cut itself is a tool with its dialog (studio-tools.js)
EXT.checks.push((h, p, ck) => {
  const fx = crossFixes(h); if (!fx.length) return '';
  const byOther = {}; for (const f of fx) (byOther[f.other] = byOther[f.other] || []).push(f);
  return Object.entries(byOther).map(([o, list]) => ck('err', 'call_split', `<b>${list.length}</b> wire${list.length > 1 ? 's' : ''} between ${esc(htag(h))} and ${esc(htag(o))}: ${list.map(f => esc(f.w.num)).join(', ')}`,
    [...new Set(list.map(f => f.mine))].map(k => `<button class="btn" data-act="moveEnd" data-k="${esc(k)}" data-from="${h}" data-to="${o}">Put ${esc(label(k))} in ${esc(htag(o))}</button>`).join('')
    + [...new Set(list.map(f => f.theirs))].map(k => `<button class="btn" data-act="moveEnd" data-k="${esc(k)}" data-from="${o}" data-to="${h}">Put ${esc(label(k))} in ${esc(htag(h))}</button>`).join('')
    + `<button class="btn primary" data-act="inlineBetween" data-o="${o}"><span class="ms">settings_input_component</span>Inline connector between them</button>`)).join('');
});
Object.assign(ACT, {
  moveEnd: el => { moveTo(el.dataset.k, el.dataset.from, el.dataset.to); render(); toast(`${label(el.dataset.k)} is in ${htag(el.dataset.to)} now`, true); },
  inlineBetween: el => { const h = curH(), tag = inlineBetween(h, el.dataset.o); if (tag) { render(); toast(`${tag} between ${htag(h)} and ${htag(el.dataset.o)}: its halves are on both drawings`, true); } },
});
