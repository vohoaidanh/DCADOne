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
function cutAt(h, sid, p, newHarness) {
  const crossing = routes(h).filter(r => r.path && r.path.includes(sid)).map(r => r.w);
  if (!crossing.length) { toast('No wire goes through that bundle'); return null; }
  let made = null;
  cmd(newHarness ? `Split ${htag(h)} with an inline connector` : `Service break in ${htag(h)}`, () => {
    const t = topo(h), n = splitSeg(h, sid, p), nb = neighbours(h, n);
    const sides = nb.map(m => sideOf(h, m, n)), count = set => [...set].reduce((x, id) => x + itemsAt(h, id).length, 0);
    const fi = count(sides[0]) <= count(sides[1]) ? 0 : 1, far = sides[fi], farNb = nb[fi];
    const N = t.nodes[n], F = t.nodes[farNb], l = Math.hypot(F.x - N.x, F.y - N.y) || 1, nF = newNode(h, { x: N.x + (F.x - N.x) / l * 30, y: N.y + (F.y - N.y) / l * 30 });
    const sg = segBetween(h, n, farNb); if (sg.a === n) sg.a = nF; else sg.b = nF;
    far.add(nF);
    const farItems = [...far].flatMap(id => itemsAt(h, id)), nearItems = Object.keys(t.nodes).filter(id => !far.has(id)).flatMap(id => itemsAt(h, id));
    const placeOf = ks => ks.map(itemPlace).find(x => x && x !== '-' && !x.startsWith('wall')) || null;
    const tag = makeInline(crossing, w => far.has(nodeOfItem(h, placedKey(w, w.a))) ? w.b : w.a, { m: placeOf(nearItems), f: placeOf(farItems) });
    S.ends[tag + '.M'] = { hand: h, node: n }; S.ends[tag + '.F'] = { hand: h, node: nF };
    if (newHarness) { // the far side, with its parts and what is drawn on it, moves to a new harness
      const h2 = addHarness({ tag: nextTag('W'), name: 'New harness' }), t2 = topo(h2);
      for (const id of far) { t2.nodes[id] = t.nodes[id]; delete t.nodes[id]; }
      for (const s of Object.values(t.segs)) if (far.has(s.a) && far.has(s.b)) { t2.segs[s.id] = s; delete t.segs[s.id]; }
      for (const [k, nid] of Object.entries(S.other[h])) if (far.has(nid)) { S.other[h2][k] = nid; delete S.other[h][k]; }
      for (const k of Object.keys(S.ends)) if (far.has(S.ends[k].node)) S.ends[k].hand = h2;
      if (t.tables) { t2.tables = {}; for (const k of Object.keys(t.tables)) if (far.has(nodeOfItem(h2, k))) { t2.tables[k] = t.tables[k]; delete t.tables[k]; } }
      for (const bag of ['prot', 'fix']) if (S[bag] && S[bag][h]) { S[bag][h2] = {}; for (const id of Object.keys(S[bag][h])) if (t2.segs[id] || t2.nodes[id]) { S[bag][h2][id] = S[bag][h][id]; delete S[bag][h][id]; } }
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
// ---- page: a part to drop, a menu at the drop, checklist lines
EXT.palette.push(() => `<div class="part" draggable="true" data-acc="inline" title="Drop on a bundle: the wires through it are cut there into two wires with one number"><span class="ms">settings_input_component</span><span><span class="k">Inline connector</span><br><span class="d">drop on a bundle: split the harness there, or a service break</span></span></div>`);
EXT.drops.push((h, acc, at) => {
  if (acc !== 'inline') return false;
  if (!at.seg) { toast('Drop the inline connector on a bundle'); return false; }
  const n = routes(h).filter(r => r.path && r.path.includes(at.seg)).length; if (!n) { toast('No wire goes through that bundle'); return false; }
  const m = $('#menu'), r = $('#svg').getScreenCTM(), x = r.a * at.p.x + r.e, y = r.d * at.p.y + r.f;
  m.innerHTML = `<div class="mh">Inline connector here · ${n} wire${n > 1 ? 's' : ''} cut</div><button data-cut="split"><span class="ms">call_split</span>Split ${esc(htag(h))} here: the part beyond becomes a new harness</button><button data-cut="break"><span class="ms">link</span>Service break: both halves stay in ${esc(htag(h))}</button>`;
  m.hidden = false; m.style.left = Math.min(x, innerWidth - 380) + 'px'; m.style.top = Math.min(y, innerHeight - 120) + 'px';
  m.querySelectorAll('[data-cut]').forEach(b => b.onclick = ev => { ev.stopPropagation(); m.hidden = true; const res = cutAt(h, at.seg, at.p, b.dataset.cut === 'split'); if (!res) return;
    render(); toast(res.h2 ? `${htag(h)} split: ${res.n} wire${res.n > 1 ? 's' : ''} cut into runs, the part beyond is ${htag(res.h2)}` : `Service break in ${htag(h)}: ${res.n} wire${res.n > 1 ? 's' : ''} cut into runs`, true); });
  return false; // nothing changed yet: the menu does it
});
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
