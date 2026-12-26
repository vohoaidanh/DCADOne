// Harness Studio feature S18: glands (owner 2026-12-25, D-H64: "ốc siết cáp chỉ là lỗ và phụ kiện, ta sẽ thêm số lượng tùy ý và
// cho phép dây nào đi qua khi làm harness"). The schematic draws none. A harness that goes into a cabinet meets its wall; the
// Gland tool puts a gland there, or anywhere on the harness for one more way in. A wire goes in by the nearest way until the
// engineer ticks it on another gland. The size follows what goes through, as for a conduit, until one is chosen.
//   S.glands = [{ id, cab, size }], placed as S.other[h]['cab:A30/g1']; the wall itself is 'cab:A30'.
//   a wire: gland (id, null: the wall), glandHand (ticked by hand), inside (mm from the gland to its end in the cabinet)
'use strict';
LIB.glands = { PG7: [3, 6.5], PG9: [4, 8], PG11: [5, 10], 'PG13.5': [6, 12], PG16: [10, 14], PG21: [13, 18], PG29: [18, 25], PG36: [22, 32], PG42: [30, 38] }; // clamping range, mm
const glandKey = g => 'cab:' + g.cab + '/' + g.id, glandOf = k => k.startsWith('cab:') && k.includes('/') ? (S.glands || []).find(g => g.id === k.split('/')[1]) || null : null;
const glandWires = g => S.wires.filter(w => w.gland === g.id && wallOf(w) === g.cab);
function glandD(g) { let sq = 0; const seen = new Set(), ws = glandWires(g); for (const w of ws) { const c = EXT.cableOf(w); if (!c) sq += Math.pow(OD[w.csa] || 2, 2); else if (!seen.has(c.tag)) { seen.add(c.tag); sq += c.od * c.od; } } const one = ws.length === 1 || (seen.size === 1 && ws.every(w => EXT.cableOf(w))); return Math.round((one ? 1 : KB) * Math.sqrt(sq) * 10) / 10; }
const glandFor = d => d ? Object.keys(LIB.glands).find(z => d <= LIB.glands[z][1] && d >= LIB.glands[z][0]) || (d < 3 ? 'PG7' : 'PG42') : null, glandSize = g => g.size || glandFor(glandD(g));
function glandName(k) { const g = glandOf(k); if (!g) return 'wall'; const z = glandSize(g) || 'gland', like = (S.glands || []).filter(x => x.cab === g.cab && (glandSize(x) || 'gland') === z); return z + (like.length > 1 ? ' no. ' + (like.indexOf(g) + 1) : ''); }
const waysIn = (h, cab) => Object.keys(S.other[h] || {}).filter(k => k.split('/')[0] === 'cab:' + cab && topo(h).nodes[S.other[h][k]]);
const glandsOn = h => (S.glands || []).filter(g => nodeOfItem(h, glandKey(g)));
const cabWires = (h, cab) => S.wires.filter(w => wallOf(w) === cab && (wireHarness(w).h === h || (!wireHarness(w).h && !!nodeOfItem(h, outerKey(w))))), outerKey = w => endOf(insideOf(w.a) ? w.b : w.a);
const setIf = (w, f, v) => { if (v === undefined ? f in w : w[f] !== v) { if (v === undefined) delete w[f]; else w[f] = v; } };

// after every change: a gland nothing holds is gone; a wire not ticked by hand goes in by the nearest way of its harness
function settleGlands() {
  if (S.glands) S.glands = S.glands.filter(g => S.harnesses.some(x => x.topology && S.other[x.id] && S.other[x.id][glandKey(g)] && topo(x.id).nodes[S.other[x.id][glandKey(g)]]));
  for (const w of S.wires) {
    const cab = wallOf(w); if (!cab) { setIf(w, 'gland', null); setIf(w, 'glandHand', undefined); setIf(w, 'inside', undefined); continue; }
    const o = outerKey(w), hs = S.harnesses.filter(x => x.topology && S.topo[x.id] && nodeOfItem(x.id, o) && waysIn(x.id, cab).length), h = (hs[0] || {}).id; if (!h) { setIf(w, 'gland', null); setIf(w, 'glandHand', undefined); continue; }
    const ways = waysIn(h, cab), now = 'cab:' + cab + (w.gland ? '/' + w.gland : ''); if (w.glandHand && ways.includes(now)) continue; setIf(w, 'glandHand', undefined);
    const by = ways.map(k => { const p = shortest(h, S.other[h][k], nodeOfItem(h, o)); return { k, d: p ? p.reduce((n, id) => n + topo(h).segs[id].len, 0) : Infinity }; }).sort((a, b) => a.d - b.d)[0]; setIf(w, 'gland', by.k.split('/')[1] || null);
  }
}
EXT.settle.push(settleGlands);

// ---- putting one on, taking it off
const cabsOf = h => { const near = [...new Set([...S.wires.filter(w => wallOf(w) && cabWires(h, wallOf(w)).includes(w)).map(wallOf), ...placedItems(h).map(isEntry).filter(Boolean)])]; return near.length ? near : S.devices.filter(d => d.isCabinet).map(d => d.tag); };
function clearSpot(h, a) { // round breakout a, the place farthest from every bundle and part, so that the wall is drawn over nothing
  const t = topo(h), A = t.nodes[a], pts = Object.values(t.segs).flatMap(s => { const p = segPts(t, s); return p.slice(1).flatMap((q, i) => Array.from({ length: 13 }, (_, j) => ({ x: p[i].x + (q.x - p[i].x) * j / 12, y: p[i].y + (q.y - p[i].y) * j / 12 }))); }).concat(Object.values(t.nodes).flatMap(n => itemsAt(h, n.id).length ? [n, { x: n.x + 60, y: n.y }] : [])); let best = null;
  for (const d of [130, 180, 240]) for (let i = 0; i < 24; i++) { const c = Math.cos(i * Math.PI / 12), s = Math.sin(i * Math.PI / 12), p = { x: A.x + c * d, y: A.y + s * d }, near = q => Math.min(...pts.map(o => Math.hypot(o.x - q.x, o.y - q.y))), v = Math.min(near(p), 1.6 * near({ x: A.x + c * d * .55, y: A.y + s * d * .55 }), 90) - d / 20; if (!best || v > best.v + 1e-6) best = { v, p }; }
  return best.p;
}
function putGland(h, at) { // at the wall: the gland goes in there; else a branch of its own ends at it
  const wall = at.wall, cab = wall ? wall.slice(4) : cabsOf(h)[0]; if (!cab) { toast('This machine has no cabinet'); return null; } let g;
  cmd(`Gland in the wall of ${cab}`, () => { const t = topo(h); g = { id: 'g' + S.nextNode++, cab, size: null }; S.glands = (S.glands || []).concat([g]); let n;
    if (wall) { n = S.other[h][wall]; delete S.other[h][wall]; for (const w of S.wires) if (wallOf(w) === cab && !w.gland && nodeOfItem(h, outerKey(w))) { w.gland = g.id; } }
    else if (at.node && !itemsAt(h, at.node).length && neighbours(h, at.node).length <= 1) n = at.node;
    else { const a = at.node || splitAtMm(h, at.seg, at.mm).n; n = newNode(h, clearSpot(h, a)); addSeg(h, a, n); }
    S.other[h][glandKey(g)] = n; });
  return g;
}
function dropGland(h, k, keep) { // the body of taking one off: the last way in leaves the bare wall, so its wires still go in there
  const g = glandOf(k), n = S.other[h][k], used = glandWires(g).length; delete S.other[h][k]; for (const w of S.wires) if (w.gland === g.id) { w.gland = null; delete w.glandHand; }
  S.glands = S.glands.filter(x => x !== g); if (used && !waysIn(h, g.cab).length) S.other[h]['cab:' + g.cab] = n; else if (keep) leaveEnd(h, n); else letGo(h, n); // keep: its bundle stays (studio-delete.js)
}
function takeGlandsOff(h) { const list = glandsOn(h); if (!list.length) return; cmd(`Take ${list.length} gland${s1(list.length)} off ${htag(h)}`, () => { for (const g of list) dropGland(h, glandKey(S.glands.find(x => x.id === g.id))); }); render(); toast(`Glands taken off: ${list.length}`, true); }
TOOL_ICONS.gland = sv('<path d="M7 6h10l3 6-3 6H7l-3-6z" class="f"/><circle cx="12" cy="12" r="3.6" class="w"/>');
TOOLS.push({ id: 'gland', fam: 'attach', name: 'Gland', title: 'Gland: at the cabinet wall, or anywhere for one more way in', icon: TOOL_ICONS.gland, group: 2, on: 'spot', keep: true, hint: 'click the cabinet wall, or a place on the harness for one more way in',
  hit: (h, p) => { const s = scaleOf(h), t = topo(h), wall = Object.keys(S.other[h] || {}).find(k => k.startsWith('cab:') && !k.includes('/') && t.nodes[S.other[h][k]] && Math.hypot(t.nodes[S.other[h][k]].x - p.x, t.nodes[S.other[h][k]].y - p.y) < 40 / s); if (wall) { const n = t.nodes[S.other[h][wall]]; return { wall, p: { x: n.x, y: n.y } }; }
    for (const n of Object.values(t.nodes)) if (!itemsAt(h, n.id).length && Math.hypot(n.x - p.x, n.y - p.y) < 14 / s) return { node: n.id, p: { x: n.x, y: n.y } }; return spotOn(h, p, 34 / s); },
  preview: (h, hit) => `<circle cx="${hit.p.x}" cy="${hit.p.y}" r="18" class="gring"/>` + (hit.seg ? dimsSvg(h, hit) : '') + chipAt(hit.p, hit.wall ? 'gland in the wall of ' + hit.wall.slice(4) : 'one more way into ' + (cabsOf(h)[0] || '?'), hit.seg ? -58 : -38),
  use: (h, hit) => { const g = putGland(h, hit); if (g) { const n = glandWires(S.glands.find(x => x.id === g.id)).length; toast(n ? `${label(glandKey(g))}: ${n} wire${s1(n)} through it` : `A gland no wire goes through yet: double click it and tick them`, true); } } });

// ---- its settings: the size, and which wires go through; the same in the right panel and in its window
const withCable = w => { const c = EXT.cableOf(w); return c ? coresOf(c).filter(x => wallOf(x) === wallOf(w)) : [w]; }; // the cores of a cable go together
function glandSettings(h, k) {
  const g = glandOf(k), cab = k.slice(4).split('/')[0], ws = cabWires(h, cab).sort((a, b) => byNum(a.num, b.num)), ways = waysIn(h, cab), here = w => entryKey(w, cab) === k, d = g ? glandD(g) : 0, auto = glandFor(d);
  return (g ? `<div class="field"><label>Size</label><select data-gl="size" data-k="${esc(k)}"><option value="">${auto ? `From its wires: ${auto}` : 'From its wires'}</option>${Object.entries(LIB.glands).map(([z, r]) => `<option value="${z}" ${g.size === z ? 'selected' : ''} ${d > r[1] || (d && d < r[0]) ? 'disabled' : ''}>${z} · ${r[0]}–${r[1]} mm</option>`).join('')}</select></div>`
    : `<div class="row" style="padding:4px 12px 8px"><button class="btn primary" data-act="glandHere" data-k="${esc(k)}">${TOOL_ICONS.gland}Put a gland in</button></div>`)
    + (ws.length ? `<div class="rsec"><span class="ms">cable</span>Wires into ${esc(cab)}</div><div style="padding:0 8px"><table class="wt glw"><thead><tr><th></th><th>Wire</th><th>To, inside</th><th title="From the wall to the end of the wire; added to its cut length">mm inside</th></tr></thead><tbody>${ws.map(w => { const on = here(w), pin = insideOf(w.a) ? w.a : w.b; return `<tr><td class="tk"><button data-act="glandTick" data-k="${esc(k)}" data-id="${w.id}" ${on && ways.length < 2 ? 'disabled title="The only way in"' : `title="${on ? 'Goes in here; click: by another way' : 'Click: goes in here'}"`}><span class="ms">${on ? 'check_box' : 'check_box_outline_blank'}</span></button></td><td class="mono"><b>${esc(w.num)}</b> <span class="dim">${sizeLabel(w.csa)}</span></td><td class="mono">${esc(pinAtName(pin))}${on ? '' : `<br><span class="dim">by ${esc(glandName(entryKey(w, cab)))}</span>`}</td><td><input class="mmin" data-gl="inside" data-num="${w.id}" value="${w.inside || ''}" placeholder="-"></td></tr>`; }).join('')}</tbody></table></div>` : `<div class="lnote">No wire of ${esc(htag(h))} goes into ${esc(cab)} here.</div>`);
}
EXT.itemSections.push(inTab('parts', (k, h) => h && itemKind(k) === 'gland' && nodeOfItem(h, k) ? glandSettings(h, k) : ''));
CARDS.gland = {
  width: 560, valid: (C, h) => !!nodeOfItem(h, C.k), title: C => `<span class="kic big">${TOOL_ICONS.gland}</span><b class="mono">${esc(label(C.k))}</b><span class="dim">${esc(itemDesc(C.k))}</span>`,
  html: (C, h) => { const g = glandOf(C.k); return `<div class="ccols"><div class="cleft">${glandPic(C.k)}<div class="cap2">${g ? `${esc(glandSize(g) || 'no size yet')}${glandD(g) ? ` · Ø ${glandD(g)} mm through it` : ''}` : 'The wall as it is, no gland'}</div></div><div class="cright glset">${glandSettings(h, C.k)}</div></div>`; },
};
function glandPic(k) { // seen from outside: the nut, the seal, the wires and cables through it
  const g = glandOf(k), ws = g ? glandWires(g) : itemWires(k), cabs = [...new Set(ws.map(EXT.cableOf).filter(Boolean))], P = packWires(ws.filter(w => !EXT.cableOf(w)).map(w => ({ w, od: OD[w.csa] || 2 })).concat(cabs.map(c => ({ c, od: c.od }))).sort((a, b) => b.od - a.od)), R = Math.max(3, ...P.map(p => Math.hypot(p.x, p.y) + p.r)), z = g && LIB.glands[glandSize(g)], I = Math.max(R * 1.08, z ? z[1] / 2 : 0), H = I * 1.65;
  const hex = Array.from({ length: 6 }, (_, i) => `${Math.cos(i * Math.PI / 3) * H},${Math.sin(i * Math.PI / 3) * H}`).join(' ');
  return `<svg viewBox="${-H * 1.2} ${-H * 1.2} ${H * 2.4} ${H * 2.4}" class="face" style="width:170px"><rect x="${-H * 1.2}" y="${-H * 1.2}" width="${H * 2.4}" height="${H * 2.4}" fill="#e9edf2"/>${g ? `<polygon points="${hex}" fill="#d6a93a" stroke="#7a5b12" stroke-width="${H * .02}"/><circle r="${I * 1.22}" fill="#343a40"/>` : ''}<circle r="${I}" fill="#fff" stroke="#4a5563" stroke-width="${H * .02}"/>${P.map(p => `<circle cx="${p.x}" cy="${p.y}" r="${p.r * .96}" fill="${p.w ? WIRE_RGB[p.w.color] || '#ccc' : '#5b6675'}" stroke="#1d2733" stroke-width="${H * .01}"/><text x="${p.x}" y="${p.y + p.r * .32}" text-anchor="middle" style="font:700 ${p.r * .9}px var(--mono);fill:${p.w && !['BK', 'BN', 'BU', 'RD', 'GN', 'VT'].includes(p.w.color) ? '#1d2733' : '#fff'}">${esc(p.w ? p.w.num : p.c.tag)}</text>`).join('')}</svg>`;
}
Object.assign(ACT, {
  glandHere: el => { const h = curH(), was = el.dataset.k, g = putGland(h, { wall: was }); if (!g) return; const k = glandKey(g); ST.sel = { kind: 'item', id: k }; if (ST.card && ST.card.k === was) ST.card.k = k; render(); toast(`${label(k)} is in`, true); },
  glandTick: el => { const h = curH(), k = el.dataset.k, cab = k.slice(4).split('/')[0], w = S.wires.find(x => x.id === el.dataset.id), on = entryKey(w, cab) === k, ways = waysIn(h, cab), o = nodeOfItem(h, outerKey(w)), far = x => { const p = shortest(h, S.other[h][x], o); return p ? p.reduce((n, id) => n + topo(h).segs[id].len, 0) : 1e9; }, to = on ? ways.filter(x => x !== k).sort((a, b) => far(a) - far(b))[0] : k; if (!to) return; const list = withCable(w).map(x => x.id);
    cmd(`Wire ${w.num} through ${label(to)}`, () => { for (const x of S.wires) if (list.includes(x.id)) { x.gland = to.split('/')[1] || null; x.glandHand = true; } }); if (!nodeOfItem(h, k)) ST.sel = null; render(); if (on) toast(`Wire ${w.num} goes in by ${label(to)}`, true); },
});
document.addEventListener('change', e => { const t = e.target, f = t.dataset && t.dataset.gl, h = curH(); if (!f || !h) return; const v = t.value.trim();
  if (f === 'size') cmd('Size of a gland', () => { glandOf(t.dataset.k).size = v || null; });
  else if (v === '' || Math.round(+v) >= 0) { const w0 = S.wires.find(x => x.id === t.dataset.num), ids = withCable(w0).map(x => x.id); cmd(`Wire ${w0.num}: ${v || 'no'} mm inside`, () => { for (const x of S.wires) if (ids.includes(x.id)) { if (+v > 0) x.inside = Math.round(+v); else delete x.inside; } }); }
  render(); });
