// Harness Studio feature S11: the overview (owner 2026-12-25: "tìm nhanh từ tủ ra ngoài có các harness nào, mỗi harness đi
// tới đâu ... dễ hình dung khi lắp đặt và sửa chữa"). A page of its own, first in the list of harnesses on the left: each cabinet on the left,
// what leaves it (wall connectors, glands), the harness behind it, the places it goes to with the parts there, and the next
// harness behind an inline connector. Drawn from the data only, nothing to arrange. Find a part, a connector or a wire: its
// way from the cabinet lights up, and its wires are listed from end to end with the cavity at each connector - where to
// measure. It prints on A3 for the cabinet's door (it takes the place of the round overview of S6).
'use strict';
ST.found = null; ST.ovText = '';
const isEntry = k => { if (k.startsWith('cab:')) return k.slice(4).split('/')[0]; const [d, p] = k.split('.'), dv = dev(d); return dv.cabinet && (dv.side || {})[p] === 'outside' ? dv.cabinet : null; };
function overviewTree() {
  const hs = S.harnesses.filter(x => x.topology), seen = new Set(), nodes = {};
  const mate = k => { const [d, p] = k.split('.'), dv = dev(d); if (!dv || !dv.inline || dv.cabinet) return null; return endHarness(endKey(d, p === dv.inline.M ? dv.inline.F : dv.inline.M)).h; };
  const build = (h, parent, via) => {
    seen.add(h); const n = nodes[h] = { h, parent, via, entries: [], places: {}, kids: [], also: [] }, joins = [];
    for (const k of placedItems(h)) {
      if (isEntry(k)) { n.entries.push({ k, cab: isEntry(k) }); continue; }
      const o = k.startsWith('cab:') ? null : mate(k), tag = k.split('.')[0];
      if (o && o !== h) { if (tag !== via) joins.push({ tag, o }); continue; }
      (n.places[placeName(k)] = n.places[placeName(k)] || []).push(k);
    }
    for (const j of joins) if (!seen.has(j.o)) n.kids.push({ tag: j.tag, node: build(j.o, h, j.tag) }); else n.also.push(j);
    return n;
  };
  const roots = hs.filter(x => placedItems(x.id).some(isEntry)).map(x => seen.has(x.id) ? null : build(x.id, null, null)).filter(Boolean);
  const loose = hs.filter(x => !seen.has(x.id)).map(x => seen.has(x.id) ? null : build(x.id, null, null)).filter(Boolean);
  const cabs = S.devices.filter(d => d.isCabinet).map(d => ({ tag: d.tag, desc: d.desc, inside: S.devices.filter(x => x.cabinet === d.tag && !x.inline).map(x => x.tag), wiring: cabinetHarness(d.tag), roots: roots.filter(n => n.entries[0].cab === d.tag) }));
  return { cabs, loose, nodes, free: allItems().filter(k => !k.startsWith('cab:') && !ownerOf(k) && !placedHarnesses(k).length) };
}
// ---- finding: a part, a connector, a wire (17), a harness, or words of a description
function wayUp(tree, h) { const out = []; let n = tree.nodes[h]; while (n) { out.push('h:' + n.h); if (n.via) out.push('j:' + n.via); else n.entries.forEach(e => out.push('e:' + n.h + ':' + e.k, 'c:' + e.cab)); n = tree.nodes[n.parent]; } return out; }
function runLights(tree, num) { const out = []; for (const c of chainOf(num)) { const r = wireHarness(c.w); if (r.h) out.push('h:' + r.h); for (const p of [c.from, c.to]) { const d = dev(p.dev), k = placedKey(c.w, p); if (d.cabinet) out.push('c:' + d.cabinet); if (d.inline && !d.cabinet) out.push('j:' + d.tag); if (r.h) { out.push('e:' + r.h + ':' + k, 'i:' + r.h + ':' + k); } } } return out; }
function findOnOverview(q) {
  q = q.trim(); if (!q) return null; const low = q.toLowerCase(), tree = overviewTree(), num = low.replace(/^(wire|dây)\s*/, '');
  const exact = dev(q.toUpperCase().split(/[.:]/)[0]), named = !exact && S.harnesses.some(x => x.tag.toLowerCase() === low || x.name.toLowerCase().includes(low));
  const like = exact || named || /^\d/.test(num) || low.length < 2 ? [] : S.devices.filter(x => !x.isCabinet && x.desc.toLowerCase().includes(low));
  if (like.length > 1) return { title: q, many: like, lights: new Set(like.flatMap(x => [...findOnOverview(x.tag).lights])), nums: [], tags: [] };
  const d = exact || like[0];
  if (!d) { const hx = S.harnesses.find(x => x.tag.toLowerCase() === low || x.name.toLowerCase().includes(low)); if (hx && !/^\d/.test(num)) return { title: hx.tag + ' ' + hx.name, h: hx.id, lights: new Set(wayUp(tree, hx.id)), nums: [], tags: [] };
    if (chainOf(num).length) return { title: 'Wire ' + num, wire: num, lights: new Set(runLights(tree, num)), nums: [num], tags: [] }; return { none: true, title: q, lights: new Set(), nums: [], tags: [] }; }
  const keys = allItems().filter(k => !k.startsWith('cab:') && k.split('.')[0] === d.tag), nums = [...new Set(S.wires.filter(w => w.a.dev === d.tag || w.b.dev === d.tag).map(w => w.num))].sort(byNum), lights = new Set();
  if (d.isCabinet) { lights.add('c:' + d.tag); for (const n of Object.values(tree.nodes)) for (const e of n.entries) if (e.cab === d.tag) { lights.add('e:' + n.h + ':' + e.k); lights.add('h:' + n.h); } }
  else if (d.cabinet && !d.inline) nums.forEach(n => runLights(tree, n).forEach(x => lights.add(x)));
  else for (const k of keys) for (const h of ownerOf(k) ? [ownerOf(k)] : placedHarnesses(k)) { wayUp(tree, h).forEach(x => lights.add(x)); lights.add('i:' + h + ':' + k); if (d.inline) lights.add('j:' + d.tag); }
  return { title: d.tag, dev: d, k: keys[0], lights, nums, tags: [d.tag] };
}
// ---- the drawing (mm on A3)
function overviewSvg() {
  const T = overviewTree(), F = ST.found, lit = id => F && F.lights.has(id), cls = id => F && !F.none ? (lit(id) ? 'lit' : 'faint') : '', LH = 6.4, HH = 7, PITCH = 158;
  let g = ''; const line = (x1, y1, x2, y2, id, kind) => { const m = (x1 + x2) / 2; g += `<path d="M${x1},${y1} H${m} V${y2} H${x2}" class="ow ${kind || ''} ${cls(id)}"/>`; };
  let maxX = 0;
  const measure = n => { let own = 0; for (const ks of Object.values(n.places)) own += HH + ks.length * LH + 3; n.joinY = own; own += n.also.length * LH; const kids = n.kids.reduce((s, k) => s + measure(k.node) + 5, 0); n.H = Math.max(26, own, n.kids.length ? n.joinY + kids : 0); return n.H; };
  const block = (n, x, y) => { // the harness box, its places, then the harnesses behind its inline connectors
    const X = harness(n.h), bx = x, lx = x + 72, ws = wiresOfH(n.h), marks = markActive() ? [...new Set(ws.filter(w => ST.marks.has(w.num)).map(w => w.num))].length : 0; n.y = y + 11;
    let yy = y;
    for (const [place, ks] of Object.entries(n.places)) { const id0 = ks.map(k => 'i:' + n.h + ':' + k).find(lit) || 'i:none'; line(bx + 64, n.y, lx, yy + 2.6, id0, '');
      g += `<text x="${lx + 1}" y="${yy + 4.4}" class="op">${esc(place)}</text>`; yy += HH;
      for (const k of ks) { const on = placedHarnesses(k).filter(o => o !== n.h); g += `<g class="oi ${cls('i:' + n.h + ':' + k)}" data-ovfind="${esc(k.split('.')[0])}" data-ovopen="${n.h}" data-ovitem="${esc(k)}"><rect x="${lx}" y="${yy - 0.8}" width="76" height="${LH}" rx=".8" class="oib"/><text x="${lx + 2}" y="${yy + 3.8}" class="ot">${esc(label(k))}</text><text x="${lx + 20}" y="${yy + 3.8}" class="od">${esc(itemDesc(k).split(' · ')[0].slice(0, 30))}${on.length ? ' (also ' + on.map(htag).map(esc).join(', ') + ')' : ''}</text></g>`; yy += LH; }
      yy += 3; }
    for (const a of n.also) { g += `<text x="${lx + 2}" y="${yy + 3.8}" class="od">${esc(a.tag)} to ${esc(htag(a.o))}</text>`; yy += LH; }
    maxX = Math.max(maxX, lx + 78);
    let ky = y + n.joinY; for (const kid of n.kids) { const jy = ky + 11, id = 'j:' + kid.tag; line(bx + 64, n.y, lx, jy, id, 'conn'); g += `<g class="oj ${cls(id)}" data-ovfind="${esc(kid.tag)}"><rect x="${lx}" y="${jy - 5}" width="42" height="10" rx="1"/><text x="${lx + 2}" y="${jy - 0.6}" class="ot">${esc(kid.tag)}</text><text x="${lx + 2}" y="${jy + 3.7}" class="od">inline connector</text></g>`;
      g += `<path d="M${lx + 42},${jy} H${x + PITCH}" class="ow conn ${cls(id)}"/>`; block(kid.node, x + PITCH, ky); ky += kid.node.H + 5; }
    g += `<g class="oh ${cls('h:' + n.h)}" data-ovh="${n.h}"><rect x="${bx}" y="${n.y - 11}" width="64" height="23" rx="1.5" style="stroke:${X.color}"/><rect x="${bx}" y="${n.y - 11}" width="3" height="23" fill="${X.color}"/><text x="${bx + 6}" y="${n.y - 4}" class="oht">${esc(X.tag)}</text><text x="${bx + 6}" y="${n.y + 2}" class="od2">${esc(X.name.slice(0, 34))}</text><text x="${bx + 6}" y="${n.y + 7.8}" class="od">${ws.length} wires${X.pn ? ' · ' + esc(X.pn) : ''}${marks ? ` · ${marks} marked` : ''}</text></g>`;
  };
  let y = 0;
  for (const c of T.cabs) { const y0 = y; let ry = y;
    for (const n of c.roots) { measure(n); const es = n.entries, eh = 12.5; n.H = Math.max(n.H, es.length * eh); n.y = ry + 11;
      es.forEach((e, i) => { const ey = ry + 6 + i * eh, id = 'e:' + n.h + ':' + e.k, gl = e.k.startsWith('cab:'), tag = gl ? (glandName(e.k)) : e.k.split('.')[0]; line(88, ey, 100, n.y, id, gl ? 'gland' : 'conn');
        g += `<g class="oj ${gl ? 'gl' : ''} ${cls(id)}" ${gl ? '' : `data-ovfind="${esc(tag)}"`}><rect x="54" y="${ey - 5}" width="34" height="10" rx="1"/><text x="56" y="${ey - 0.6}" class="ot">${esc(tag)}</text><text x="56" y="${ey + 3.7}" class="od">${gl ? glandOf(e.k) ? 'gland' : 'through the wall' : 'wall connector'}</text></g>`; });
      block(n, 100, ry); ry += n.H + 9; }
    const H = Math.max(52, ry - 9 - y0), rows = []; for (let i = 0; i < c.inside.length; i += 4) rows.push(c.inside.slice(i, i + 4));
    g += `<g class="oc ${cls('c:' + c.tag)}" data-ovfind="${esc(c.tag)}"><rect x="0" y="${y0}" width="54" height="${H}" rx="1.5"/><text x="4" y="${y0 + 8}" class="oct">${esc(c.tag)}</text><text x="4" y="${y0 + 14.5}" class="od2">${esc(c.desc)}</text>${c.wiring ? `<text x="4" y="${y0 + 20.5}" class="od">${esc(htag(c.wiring))} · ${wiresOfH(c.wiring).length} wires inside</text>` : ''}</g>`;
    rows.forEach((r, i) => r.forEach((t, j) => { g += `<g class="oi ${F && F.dev && F.dev.tag === t ? 'lit' : ''}" data-ovfind="${esc(t)}"><rect x="${3 + j * 12}" y="${y0 + 25 + i * 7}" width="11.4" height="6" rx=".8" class="oib chip"/><text x="${8.5 + j * 12}" y="${y0 + 29.4 + i * 7}" class="ot" text-anchor="middle">${esc(t)}</text></g>`; }));
    y = y0 + H + 12; }
  if (T.loose.length) { g += `<text x="100" y="${y + 3}" class="op">Not from a cabinet</text>`; y += 6; for (const n of T.loose) { measure(n); block(n, 100, y); y += n.H + 9; } }
  if (T.free.length) { g += `<text x="0" y="${y + 3}" class="ofree">In no harness yet: ${esc(T.free.map(label).join(', '))}</text>`; y += 8; }
  const W = Math.max(maxX, 250), sc = Math.min(392 / W, 236 / Math.max(y, 1), 1.15), way = F && F.dev ? wayText(F) : '';
  return `<svg class="sheetsvg ovs" viewBox="0 0 420 297" xmlns="http://www.w3.org/2000/svg"><rect width="420" height="297" fill="#fff"/><rect x="5" y="5" width="410" height="287" class="fr"/><rect x="10" y="10" width="400" height="277" class="fr2"/>
    <text x="14" y="21" class="ttag">Harnesses of the machine</text><text x="14" y="27" class="st">from the cabinet outwards${way ? ' · ' + esc(way) : ''}</text><text x="406" y="21" class="st" text-anchor="end">demo machine · 2026-12-25</text>
    <g transform="translate(14,36) scale(${sc})">${g}</g>
    <g transform="translate(14,283)"><path d="M0,0 h10" class="ow conn"/><text x="12" y="1" class="st">through a connector</text><path d="M50,0 h10" class="ow gland"/><text x="62" y="1" class="st">through the wall or a gland</text><path d="M106,0 h10" class="ow"/><text x="118" y="1" class="st">to the parts at a place</text></g></svg>`;
}
// A30 › X10 › W2 › X20 › W3 › E1
function wayText(F) {
  if (!F || !F.dev) return ''; const T = overviewTree(), d = F.dev; if (d.isCabinet) return d.tag; if (d.cabinet) return d.cabinet + ' › ' + d.tag;
  const hs = !F.k ? [] : ownerOf(F.k) ? [ownerOf(F.k)] : placedHarnesses(F.k); return hs.map(h => wayFrom(T, h, d)).join('  +  ') || d.tag; // a ground point shared by harnesses: a way through each
}
function wayFrom(T, h, d) {
  let n = T.nodes[h]; if (!n) return d.tag; const out = d.inline && n.via === d.tag ? [] : [d.tag];
  while (n) { out.unshift(htag(n.h)); if (n.via) out.unshift(n.via); else if (n.entries.length) { out.unshift(n.entries.map(e => e.k.startsWith('cab:') ? glandName(e.k) : e.k.split('.')[0]).join(' / ')); out.unshift(n.entries[0].cab); } n = T.nodes[n.parent]; }
  return out.join(' › ');
}
// ---- the page
const centreBeforeOverview = centre, rightBeforeOverview = right;
centre = function () {
  if (ST.page !== 'overview') return centreBeforeOverview();
  $('#center').innerHTML = `<div class="cbar"><span class="ms" style="color:var(--ink3)">search</span><input id="ovFind" class="marknote" value="${esc(ST.ovText)}" placeholder="Find a part, a connector or a wire: E1, X20, work light, 17"><button class="tb" data-act="ovFindClear" ${ST.found ? '' : 'disabled'}><span class="ms">close</span>Show all</button><span class="tsep"></span><button class="tb" data-act="ovPrint"><span class="ms">print</span>Print</button></div>
    <div class="ovpage" id="ovpage">${S.harnesses.some(x => x.topology) ? overviewSvg() : '<div class="empty">No harness yet: <b>Quick start</b> on the left makes them from the schematic.</div>'}</div>`;
};
right = function () {
  if (ST.page !== 'overview') return rightBeforeOverview();
  const F = ST.found; let html;
  if (!F) html = '<div class="empty">Click a part, a connector or a harness, or type what you look for.<br><br>Double-click a part to open it on its harness drawing.</div>';
  else if (F.many) html = `<div class="rsec"><span class="ms">travel_explore</span>${F.many.length} parts with “${esc(F.title)}”</div>${F.many.map(d => `<button class="part" style="width:calc(100% - 16px);text-align:left" data-act="ovPick" data-id="${esc(d.tag)}"><span class="ms">chevron_right</span><span><span class="k">${esc(d.tag)}</span><br><span class="d">${esc(d.desc)}</span></span></button>`).join('')}`;
  else if (F.none) html = `<div class="empty">Nothing is called <b>${esc(F.title)}</b>.</div>`;
  else {
    const steps = num => { const ch = chainOf(num), out = [pinName(pinText(ch[0].from))]; for (const c of ch.slice(0, -1)) out.push(`${c.to.dev} cav ${c.to.pin}`); out.push(pinName(pinText(ch[ch.length - 1].to))); return out; };
    html = `<div class="rhead"><span class="ms" style="color:var(--accent-ink)">travel_explore</span><h3 class="mono">${esc(F.title)}</h3></div>`
      + (F.dev ? `<div class="field"><label>What</label><span>${esc(F.dev.desc)}</span></div><div class="field"><label>Way</label><span class="mono"><b>${esc(wayText(F))}</b></span></div>` : '')
      + (F.nums.length ? `<div class="rsec"><span class="ms">cable</span>Its wires, end to end</div><div class="ovwires">${F.nums.map(n => { const w = chainOf(n)[0].w; return `<div class="ovw"><div><span class="swc" style="background:${WIRE_RGB[w.color] || '#ccc'}"></span><b class="mono">${esc(n)}</b> ${esc(w.color)} ${sizeLabel(w.csa)}${w.signal ? ' · ' + esc(w.signal) : ''}</div><div class="mono dim">${steps(n).map(esc).join(' › ')}</div></div>`; }).join('')}</div>` : '')
      + `<div class="row" style="padding:8px 10px">${F.k || F.h ? `<button class="btn primary" data-act="ovOpen"><span class="ms">open_in_new</span>Open its harness</button>` : ''}${F.nums.length && F.nums.some(n => S.wires.some(w => w.num === n && wireHarness(w).h && harness(wireHarness(w).h).topology)) ? `<button class="btn" data-act="ovMark"><span class="ms">ink_highlighter</span>Mark its wires</button>` : ''}</div>`
      + (F.nums.length ? peek(F.nums, F.tags, F.title) : '');
  }
  $('#right').innerHTML = html;
};
function showFound(text) { ST.ovText = text; ST.found = findOnOverview(text); }
function openFound(h, k) { setHarness(h); if (k && nodeOfItem(h, k)) ST.sel = { kind: 'item', id: k }; render(); if (curH()) { fit(h); render(); } }
Object.assign(ACT, {
  overview: () => { if (ST.page !== 'overview') M.switches++; ST.page = 'overview'; ST.sel = null; ST.hi = null; render(); },
  ovFindClear: () => { showFound(''); render(); },
  ovPick: el => { showFound(el.dataset.id); render(); },
  ovPrint: () => openSheet('overview'),
  ovOpen: () => { const F = ST.found, h = F.h || ownerOf(F.k) || placedHarnesses(F.k)[0] || (F.dev && F.dev.cabinet && cabinetHarness(F.dev.cabinet)); if (h) openFound(h, F.k); },
  ovMark: () => { const F = ST.found, w = S.wires.find(x => F.nums.includes(x.num) && wireHarness(x).h && harness(wireHarness(x).h).topology), h = (F.k && (ownerOf(F.k) || placedHarnesses(F.k)[0])) || wireHarness(w).h; ST.marks = new Set(F.nums); ST.markOn = true; ST.markNote = 'Wires of ' + F.title; openFound(h, null); },
});
let ovClickAt = 0;
document.addEventListener('click', e => {
  if (ST.page !== 'overview' || !e.target.closest || !e.target.closest('#ovpage')) return;
  const hb = e.target.closest('[data-ovh]'), f = e.target.closest('[data-ovfind]'); if (hb) { openFound(hb.dataset.ovh); return; }
  if (f) { if (ST.ovText === f.dataset.ovfind && Date.now() - ovClickAt < 400 && f.dataset.ovopen) { openFound(f.dataset.ovopen, f.dataset.ovitem); return; } ovClickAt = Date.now(); showFound(f.dataset.ovfind); }
  else showFound(''); render();
});
document.addEventListener('input', e => { if (e.target.id !== 'ovFind') return; showFound(e.target.value); const at = e.target.selectionStart; $('#ovpage').innerHTML = overviewSvg(); right(); document.querySelector('[data-act="ovFindClear"]').disabled = !ST.found; e.target.setSelectionRange(at, at); });
document.addEventListener('keydown', e => { if (e.key.toLowerCase() === 'o' && !e.ctrlKey && !e.metaKey && !(e.target.closest && e.target.closest('input,select,textarea')) && $('#overlay').hidden) ACT.overview(); });
