// Harness Studio feature S23: one thing at a time (owner 2026-12-26: "xoá mọi đối tượng trên harness một cách độc lập ... cần phải giữ lại dây harness
// như cũ"). What is deleted goes, and nothing else: a bundle goes only when the bundle itself is deleted. One table, DELETE, says for every kind
// of thing what goes, in which words, and why not where it cannot; the Del key, the menu, the small bar and the right button all read it.
//   { is() -> it is what is selected, words(h), can(h) -> true or why not, run(h) }  - an add-on puts the rule of its own thing first
'use strict';
// a point between two bundles: they become one, as long as both together, with what lies on them and what covers them where it did
function canJoin(h, n) {
  const ss = Object.values(topo(h).segs).filter(s => s.a === n || s.b === n), far = ss.map(s => s.a === n ? s.b : s.a); if (ss.length !== 2) return false; if (far[0] === far[1] || far.includes(n)) return 'These two bundles make a loop';
  const [p, q] = ss.map(s => protOf(h, s.id)); return p && q && p.kind !== q.kind ? `${kindName(p.kind)} and ${kindName(q.kind).toLowerCase()} meet at this point: give both bundles the same protection first` : true;
}
function joinThrough(h, n) {
  if (itemsAt(h, n).length || canJoin(h, n) !== true) return; const t = topo(h), [s, q] = Object.values(t.segs).filter(x => x.a === n || x.b === n); if (s.a === n) flipSeg(h, s); if (q.b === n) flipSeg(h, q);
  const p = protOf(h, s.id), r = protOf(h, q.id); if (p || r) { const a = protSpan(h, s.id), b = protSpan(h, q.id); S.prot[h][s.id] = { kind: (p || r).kind, size: Math.max((p || r).size || 0, (r || p).size || 0) || undefined, from: p ? p.from : s.len + b.a, to: r ? r.to : q.len + a.b }; delete S.prot[h][q.id]; } // one side covered: that part stays covered, no more
  for (const l of thingsOn(q.id)) { l.seg = s.id; l.mm += s.len; }
  s.bends = [...(s.bends || []), ...(q.bends || [])]; s.b = q.b; s.len += q.len; s.check = s.check || q.check; delete t.segs[q.id]; delete t.nodes[n];
}
// a part is off: its bundle stays with a free end, and the part finds that end again
function leaveEnd(h, n, k) { const t = topo(h); if (!n || !t.nodes[n] || itemsAt(h, n).length) return; const m = neighbours(h, n).length; if (m === 2) joinThrough(h, n); else if (m === 0) delete t.nodes[n]; else if (m === 1) t.nodes[n].was = k; }
function endOfOld(h, k) { const n = Object.values(topo(h).nodes).find(x => x.was === k && !itemsAt(h, x.id).length && neighbours(h, x.id).length === 1); return n ? n.id : null; }
function removeItem(h, k) {
  return cmd(`Take ${label(k)} off ${htag(h)}`, () => { const n = nodeOfItem(h, k); if (!n) return false; if (glandOf(k)) dropGland(h, k, true); else { if (itemKind(k) === 'connector') S.ends[k] = Object.assign({}, S.ends[k], { node: null, hand: null }); else delete S.other[h][k]; leaveEnd(h, n, k); } });
}
function removeBundles(h, ids) { // the parts at their ends stay on the drawing; only a point nothing is left at goes
  return cmd(ids.length > 1 ? `Remove ${ids.length} bundles` : 'Remove bundle', () => { const t = topo(h), ends = ids.flatMap(id => [t.segs[id].a, t.segs[id].b]); for (const id of ids) delete t.segs[id]; for (const n of ends) if (t.nodes[n] && !itemsAt(h, n).length && !neighbours(h, n).length) delete t.nodes[n]; sweep(); });
}
// an inline connector put into this harness: out again, each wire is one wire and the bundle one bundle
const ownInline = (h, k) => { const tag = k.split('.')[0], d = dev(tag); return d && d.isInline && d.madeInHarness && nodeOfItem(h, tag + '.M') && nodeOfItem(h, tag + '.F') ? tag : null; };
function dropInline(h, tag) {
  return cmd(`Take ${tag} out`, () => { const at = (w, port) => [w.a, w.b].find(p => p.dev === tag && p.port === port), ms = S.wires.filter(w => at(w, 'M')), fs = S.wires.filter(w => at(w, 'F')); if (ms.length !== fs.length) return false;
    for (const w of ms) { const c = at(w, 'M'), f = fs.find(x => at(x, 'F').pin === c.pin); if (!f) return false; const rest = f.a.dev === tag && f.a.port === 'F' ? f.b : f.a; if (w.a === c) w.a = rest; else w.b = rest; S.wires = S.wires.filter(x => x !== f); }
    const t = topo(h), n = nodeOfItem(h, tag + '.M'), m = nodeOfItem(h, tag + '.F'); for (const p of ['.M', '.F']) { delete S.ends[tag + p]; if (S.chart) delete S.chart[tag + p]; } S.devices = S.devices.filter(d => d.tag !== tag);
    for (const s of Object.values(t.segs)) { if (s.a === m) s.a = n; if (s.b === m) s.b = n; } if (m !== n) delete t.nodes[m]; leaveEnd(h, n); });
}
// a part of what is selected: a corner of the bundle, the table of the part
ST.part = null; const partOf = kind => ST.part && ST.part.kind === kind && ST.part.of === JSON.stringify(ST.sel) ? ST.part : null, pickPart = (kind, more) => { ST.part = Object.assign({ kind, of: JSON.stringify(ST.sel) }, more); };
const cornerNow = () => { const c = partOf('corner'), s = c && curH() && topo(curH()).segs[ST.sel.id]; return s && (s.bends || [])[c.i] ? c : null; }, tableNow = () => partOf('table') && selPart() && tableOn(curH(), selPart()) ? selPart() : null;
const DELETE = [
  { is: cornerNow, words: () => 'Take the corner out', run: h => { const i = cornerNow().i; cmd('Take a corner out', () => { topo(h).segs[ST.sel.id].bends.splice(i, 1); }); } },
  { is: tableNow, words: () => 'Take its table off the drawing', run: h => setTable(h, tableNow(), false) },
  { is: () => selPart() && ownInline(curH(), selPart()), words: h => `Take ${ownInline(h, selPart())} out: the harness is whole again`, run: h => { if (dropInline(h, ownInline(h, selPart())) === false) toast('Not every wire goes on through it: put its two halves off one by one'); } },
  { is: () => selPart(), words: h => `Take ${label(selPart())} off ${htag(h)}, its bundle stays`, run: h => removeItem(h, selPart()) },
  { is: () => ST.sel.kind === 'node', words: h => neighbours(h, ST.sel.id).length === 1 ? 'Remove the free end with its bundle' : neighbours(h, ST.sel.id).length === 2 ? 'Take the point out: two bundles become one' : 'Take the point out',
    can: h => { const n = neighbours(h, ST.sel.id).length; return n > 2 ? `${n} bundles meet here: this point holds them together. Remove a bundle first` : n === 2 ? canJoin(h, ST.sel.id) : true; },
    run: h => { const id = ST.sel.id, n = neighbours(h, id).length; if (n === 1) { const s = segBetween(h, id, neighbours(h, id)[0]); removeBundles(h, [s.id]); } else cmd('Take a point out', () => { if (n) joinThrough(h, id); else delete topo(h).nodes[id]; }); } },
  { is: () => selIds('seg').length, words: () => selIds('seg').length > 1 ? `Remove ${selIds('seg').length} bundles` : 'Remove the bundle', run: h => removeBundles(h, selIds('seg')) },
  { is: () => selTable(), words: () => 'Take it off the sheet', run: () => ACT.selOff(), keep: true },
  { is: () => ST.sel.kind === 'group', words: () => ST.sel.ids.length > 1 ? `Take ${ST.sel.ids.length} off` : 'Take it off', run: () => ACT.selOff(), keep: true },
];
const deleteRule = () => curH() && ST.sel ? DELETE.find(r => r.is()) : null;
ACT.delSel = () => { const h = curH(), r = deleteRule(), w = r && (r.can ? r.can(h) : true); if (!r) return; if (w !== true) { toast(w); return; } r.run(h); if (!r.keep) { ST.sel = null; ST.part = null; render(); } };
ACT.removeItem = el => { ST.sel = { kind: 'item', id: el.dataset.id }; ST.part = null; ACT.delSel(); };
// a click on a corner, or on the table of a part, says which part of the thing is meant; it comes after the click that selects (studio-cards.js)
document.addEventListener('click', e => { const q = s => e.target.closest && e.target.closest(s), h = curH(); if (!h || !q('#svg') || ST.tool !== 'select') return; ST.part = null; const b = e.target.dataset.bend, tb = q('.ctable');
  if (b) { e.stopImmediatePropagation(); const [id, i] = b.split(':'); ST.sel = { kind: 'seg', id }; pickPart('corner', { i: +i }); render(); } else if (tb) { const k = tb.querySelector('[data-ttable]').dataset.ttable; if (ST.sel && ST.sel.kind === 'item' && ST.sel.id === k && !ST.card) { pickPart('table'); render(); } } }, true);
