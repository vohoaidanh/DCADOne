// Harness Studio feature S16: things sit on the harness where the shop puts them (owner 2026-12-25: "chỉ thêm các phần thực sự
// cần, tránh phát sinh thêm nhiều thao tác và cảnh báo"). Nothing here asks or warns: dcad places it right, a drag moves it.
//   A splice lies in a bundle, off the breakout and off the other splices, where its wires are shortest - not on a branch of
//   its own. A protection stops short of a connector, so that the wires can be opened there. A label takes its words from where
//   it is. Each is slid along the harness by the same drag, which shows the mm from both ends.
'use strict';
// ---- bundles taken apart and joined again; what lies on them goes with them
const labelsOn = sid => (S.labels || []).filter(l => l.seg === sid);
function splitAtMm(h, sid, mm) { const t = topo(h), total = t.segs[sid].len, had = new Set(Object.keys(t.segs)), n = splitSeg(h, sid, placeAt(h, sid, mm).p), other = Object.keys(t.segs).find(x => !had.has(x)); t.segs[sid].len = mm; t.segs[other].len = total - mm; return { n, other }; }
EXT.onSplit.push((h, a, b) => { const L = topo(h).segs[a].len; for (const l of labelsOn(a)) if (l.mm > L) { l.seg = b; l.mm -= L; } });
function flipSeg(h, s) { [s.a, s.b] = [s.b, s.a]; if (s.bends) s.bends.reverse(); const p = protOf(h, s.id); if (p) [p.from, p.to] = [p.to, p.from]; for (const l of labelsOn(s.id)) l.mm = s.len - l.mm; }
function joinThrough(h, n) { // a point nothing is on any more: its two bundles are one again
  const t = topo(h), ss = Object.values(t.segs).filter(s => s.a === n || s.b === n); if (ss.length !== 2 || itemsAt(h, n).length || fixOf(h, n)) return; const [s, q] = ss; if (s.a === n) flipSeg(h, s); if (q.b === n) flipSeg(h, q);
  const p = protOf(h, s.id), r = protOf(h, q.id); if (p || r) { S.prot[h][s.id] = { kind: (p || r).kind, from: p && p.from, to: r && r.to }; delete S.prot[h][q.id]; } for (const l of labelsOn(q.id)) { l.seg = s.id; l.mm += s.len; }
  s.bends = [...(s.bends || []), ...(q.bends || [])]; s.b = q.b; s.len += q.len; s.check = s.check || q.check; delete t.segs[q.id]; delete t.nodes[n];
}
function letGo(h, n) { if (!n || !topo(h).nodes[n] || itemsAt(h, n).length) return; if (neighbours(h, n).length === 2) joinThrough(h, n); else pruneFrom(h, n); }
// ---- a splice
const isSpliceNode = (h, n) => itemsAt(h, n).some(k => itemKind(k) === 'splice');
function spliceSpot(h, k) { // the breakout its wires reach with the least wire, then 100 mm into the bundle most of them take
  const t = topo(h), ends = itemWires(k).map(w => otherOf(w, k)).map(o => o && nodeOfItem(h, o)).filter(Boolean); if (!Object.keys(t.segs).length || !ends.length) return null; let best = null;
  for (const n of Object.keys(t.nodes)) { const ways = ends.map(e => shortest(h, n, e)); if (ways.some(w => !w)) continue; const c = ways.reduce((x, w) => x + w.reduce((y, id) => y + t.segs[id].len, 0), 0) + (itemsAt(h, n).length ? 1 : 0); if (!best || c < best.c) best = { c, n, ways }; }
  if (!best) return null; const near = Object.values(t.segs).filter(s => s.a === best.n || s.b === best.n), far = s => s.a === best.n ? s.b : s.a, score = s => (isSpliceNode(h, far(s)) ? -10 : 0) + best.ways.filter(w => w[0] === s.id).length + s.len / 1e6;
  const s = near.sort((a, b) => score(b) - score(a))[0]; if (!s) return null; const d = Math.min(100, Math.round(s.len / 20) * 10); return { seg: s.id, mm: s.a === best.n ? d : s.len - d, short: s.a === best.n ? 'a' : 'b' };
}
EXT.place.splice = (h, k) => { const at = spliceSpot(h, k); if (!at) return null; const { n, other } = splitAtMm(h, at.seg, at.mm); topo(h).segs[at.short === 'a' ? at.seg : other].check = false;
  // drawn far enough from the breakout for its name to be read; the length says the real place
  const t = topo(h), s = t.segs[at.short === 'a' ? at.seg : other], B = t.nodes[at.short === 'a' ? s.a : s.b], N = t.nodes[n], o = t.nodes[neighbours(h, n).find(m => m !== B.id)], L = Math.hypot(o.x - B.x, o.y - B.y) || 1, d = Math.max(Math.hypot(N.x - B.x, N.y - B.y), Math.min(85, L / 2)); if (!(s.bends || []).length) { N.x = Math.round(B.x + (o.x - B.x) / L * d); N.y = Math.round(B.y + (o.y - B.y) / L * d); }
  return n; };

// ---- a protection: from where to where on its bundle
const protAuto = (h, n) => itemsAt(h, n).some(k => ['connector', 'stud', 'ground'].includes(itemKind(k))) ? 30 : 0;
function protSpan(h, sid) { const s = topo(h).segs[sid], p = protOf(h, sid) || {}; let a = p.from !== undefined ? p.from : protAuto(h, s.a), b = p.to !== undefined ? p.to : protAuto(h, s.b); if (a + b > s.len - 20) a = b = 0; return { a, b, len: s.len - a - b }; }
function spanPts(h, sid, m0, m1) { // the drawn line of a bundle between two places on it
  const t = topo(h), s = t.segs[sid], pts = segPts(t, s), L = pts.slice(1).map((q, i) => Math.hypot(q.x - pts[i].x, q.y - pts[i].y)), all = L.reduce((a, b) => a + b, 0) || 1; let run = 0; const mid = []; for (let i = 1; i < pts.length - 1; i++) { run += L[i - 1]; const mm = run / all * s.len; if (mm > m0 && mm < m1) mid.push(pts[i]); }
  return [placeAt(h, sid, m0).p, ...mid, placeAt(h, sid, m1).p];
}
EXT.layers.push((h, ctx) => { // the two ends of the protection of the selected bundle, to drag
  const q = ST.sel && ST.sel.kind === 'seg' && ctx.t.segs[ST.sel.id] && protOf(h, ST.sel.id) && ST.sel.id; if (!q) return null; const sp = protSpan(h, q), k = 1 / viewOf(h).s;
  return { over: [['a', sp.a], ['b', ctx.t.segs[q].len - sp.b]].map(([e, mm]) => { const c = placeAt(h, q, mm); return `<rect class="scr phandle" data-pend="${q}:${e}" x="${-5 * k}" y="${-13 * k}" width="${10 * k}" height="${26 * k}" rx="${3 * k}" transform="translate(${c.p.x},${c.p.y}) rotate(${c.ang * 180 / Math.PI})"><title>Drag: where the protection ends</title></rect>`; }).join('') };
});

// ---- a label: the connector's name near a connector, else the harness's
function labelText(h, l) { if (l.text) return l.text; const s = topo(h).segs[l.seg], near = [[s.a, l.mm], [s.b, s.len - l.mm]].map(([n, d]) => ({ k: itemsAt(h, n)[0], d })).filter(x => x.k && itemKind(x.k) !== 'splice' && x.d <= 250).sort((a, b) => a.d - b.d)[0]; return near ? label(near.k) : htag(h) + (harness(h).pn ? ' ' + harness(h).pn : ''); }
EXT.layers.push((h, ctx) => ({ over: (S.labels || []).filter(l => ctx.t.segs[l.seg]).map(l => { const c = placeAt(h, l.seg, Math.min(l.mm, ctx.t.segs[l.seg].len - 5)), txt = labelText(h, l), W = txt.length * 6.4 + 12; let a = c.ang * 180 / Math.PI; if (a > 90) a -= 180; if (a < -90) a += 180; return `<g class="lbl" data-label="${l.id}" transform="translate(${c.p.x},${c.p.y}) rotate(${a})"><rect x="${-W / 2}" y="-8" width="${W}" height="16" rx="2"/><text y="3.7">${esc(txt)}</text></g>`; }).join('') }));
TOOLS.push({ id: 'label', title: 'Label: takes the name of the connector it is near, else the harness\'s', icon: '<span class="ms">sell</span>', group: 3, on: 'seg', keep: true,
  preview: (h, hit) => chipAt(hit.p, labelText(h, { seg: hit.seg, mm: hit.mm })) + dimsSvg(h, hit), use: (h, hit) => { cmd('Label on ' + htag(h), () => { S.labels = (S.labels || []).concat([{ id: 'l' + S.nextNode++, seg: hit.seg, mm: hit.mm }]); }); } });
const labelById = id => (S.labels || []).find(l => l.id === id);
CARDS.label = { width: 340, valid: (C, h) => !!labelById(C.id) && !!topo(h).segs[labelById(C.id).seg], title: () => '<span class="ms">sell</span><b>Label</b>',
  html: (C, h) => { const l = labelById(C.id); return `<div class="row"><input class="biglen" style="flex:1" data-cc="label" value="${esc(l.text || '')}" placeholder="${esc(labelText(h, { seg: l.seg, mm: l.mm }))}"><button class="btn" data-act="labelOff" style="color:var(--err)"><span class="ms">delete</span>Take it off</button></div><div class="lnote" style="padding:6px 0 0">Empty: it takes its words from where it is.</div>`; } };
ACT.labelOff = () => { const id = ST.card.id; cmd('Take a label off', () => { S.labels = S.labels.filter(l => l.id !== id); }); render(); };
document.addEventListener('change', e => { if (e.target.dataset && e.target.dataset.cc === 'label' && ST.card) { const id = ST.card.id, v = e.target.value.trim(); cmd('Words of a label', () => { labelById(id).text = v || undefined; }); render(); } });

// ---- one drag for all three: along the harness, with the mm from both ends shown, one undo step when let go
function withTopo(h, T, f) { const was = S.topo[h]; S.topo[h] = T; try { return f(); } finally { S.topo[h] = was; } }
document.addEventListener('pointerdown', e => {
  const h = curH(); if (!h || ST.tool !== 'select' || e.button || !e.target.closest || !e.target.closest('#svg')) return; const q = s => e.target.closest(s), end = q('[data-pend]'), lab = q('[data-label]'), it = q('[data-item-on]'), node = e.target.dataset.node, k = it ? it.dataset.itemOn : node && itemsAt(h, node).find(x => itemKind(x) === 'splice');
  let slide = null; if (end) { const [sid, side] = end.dataset.pend.split(':'); slide = { kind: 'end', sid, side }; } else if (lab) slide = { kind: 'label', id: lab.dataset.label }; else if (k && itemKind(k) === 'splice') slide = { kind: 'splice', k }; if (!slide) return;
  e.stopImmediatePropagation(); ST.justDragged = false; ST.slide = Object.assign(slide, { x: e.clientX, y: e.clientY, h });
}, true);
document.addEventListener('pointermove', e => {
  const D = ST.slide; if (!D) return; e.stopImmediatePropagation(); if (!D.moved && Math.hypot(e.clientX - D.x, e.clientY - D.y) < 4) return; const h = D.h, p = svgPoint(e);
  if (!D.moved) { D.moved = true; if (D.kind === 'splice') { const keep = JSON.stringify(S); const n = nodeOfItem(h, D.k); delete S.other[h][D.k]; letGo(h, n); D.T = S.topo[h]; S = JSON.parse(keep); } }
  if (D.kind === 'end') { const s = topo(h).segs[D.sid], spot = placeOn(h, D.sid, p), sp = protSpan(h, D.sid); D.mm = D.side === 'a' ? Math.min(spot, s.len - sp.b - 20) : Math.min(s.len - spot, s.len - sp.a - 20); D.mm = Math.max(0, D.mm < 12 ? 0 : D.mm); const at = D.side === 'a' ? D.mm : s.len - D.mm; ST.ghost = { tool: { preview: () => `<polyline points="${(D.side === 'a' ? spanPts(h, D.sid, at, s.len - sp.b) : spanPts(h, D.sid, sp.a, at)).map(z => z.x + ',' + z.y).join(' ')}" class="gway"/>` + chipAt(placeAt(h, D.sid, at).p, `${D.mm} mm from the end`) }, hit: {} }; }
  else { const f = () => spotOn(h, p, 1e9), hit = D.T ? withTopo(h, D.T, f) : f(); D.at = p; const body = () => `<circle cx="${hit.p.x}" cy="${hit.p.y}" r="9" class="gdot"/>` + dimsSvg(h, hit); ST.ghost = { tool: { preview: () => D.T ? withTopo(h, D.T, body) : body() }, hit }; }
  drawGhost(h);
}, true);
document.addEventListener('pointerup', e => {
  const D = ST.slide; if (!D) return; ST.slide = null; if (!D.moved) return; e.stopImmediatePropagation(); ST.justDragged = true; ST.ghost = null; const h = D.h;
  if (D.kind === 'end') cmd('End of a protection', () => { S.prot[h][D.sid][D.side === 'a' ? 'from' : 'to'] = D.mm; });
  else if (D.kind === 'label') cmd('Slide a label', () => { const at = spotOn(h, D.at, 1e9), l = labelById(D.id); l.seg = at.seg; l.mm = at.mm; });
  else cmd('Slide ' + label(D.k), () => { const n = nodeOfItem(h, D.k); delete S.other[h][D.k]; letGo(h, n); const at = spotOn(h, D.at, 1e9); S.other[h][D.k] = splitAtMm(h, at.seg, at.mm).n; });
  render();
}, true);
function placeOn(h, sid, p) { // the mm on one bundle nearest to p, its very ends included
  const t = topo(h), s = t.segs[sid], pts = segPts(t, s), L = pts.slice(1).map((q, i) => Math.hypot(q.x - pts[i].x, q.y - pts[i].y)), all = L.reduce((a, b) => a + b, 0) || 1; let run = 0, bd = Infinity, mm = 0;
  for (let i = 0; i < L.length; i++) { const a = pts[i], b = pts[i + 1], f = Math.max(0, Math.min(1, ((p.x - a.x) * (b.x - a.x) + (p.y - a.y) * (b.y - a.y)) / (L[i] * L[i] || 1))), d = Math.hypot(a.x + (b.x - a.x) * f - p.x, a.y + (b.y - a.y) * f - p.y); if (d < bd) { bd = d; mm = (run + L[i] * f) / all * s.len; } run += L[i]; } return Math.round(mm / 10) * 10;
}
