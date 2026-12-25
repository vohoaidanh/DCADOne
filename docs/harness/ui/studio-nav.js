// Harness Studio feature S12: the left panel is the harness manager (owner 2026-12-25: after the harnesses are made there was
// no place to manage each of them, and the tabs above the page crowded it). The tabs are gone; the panel has three lists, as
// the Devices navigator of the schematic has its segments:
//   Harnesses - every harness with what is left to do, opened to its connectors, rings, splices, glands and cables; make,
//               rename, colour, merge, delete; a part dragged onto another harness goes there; what the schematic proposes
//               and what is in no harness yet stand below.
//   Parts     - what can be put on the open harness (the panel as it was).
//   Wires     - every wire of the open harness: its way along the bundles, and the marks (studio-mark.js).
'use strict';
Object.assign(ST, { nav: 'harnesses', hopen: {}, rename: null, hdrag: null });
function showMenu(x, y, html, wire) {
  const m = $('#menu'); m.innerHTML = html; m.classList.remove('brmenu'); m.hidden = false; const b = m.getBoundingClientRect();
  m.style.left = Math.max(8, Math.min(x, innerWidth - b.width - 8)) + 'px'; m.style.top = Math.max(8, Math.min(y, innerHeight - b.height - 8)) + 'px';
  if (wire) wire(m); m.querySelectorAll('[data-m]').forEach(b2 => { b2.onclick = ev => { ev.stopPropagation(); m.hidden = true; const [act, ...a] = JSON.parse(b2.dataset.m); NAV[act](...a); }; });
}
const mi = (icon, text, cmdArgs, cls) => `<button class="${cls || ''}" data-m="${esc(JSON.stringify(cmdArgs))}"><span class="ms">${icon}</span>${text}</button>`;

// ---- what the lists do
function deleteHarness(h) {
  return cmd('Delete harness ' + htag(h), () => {
    for (const k of Object.keys(S.ends)) if (S.ends[k].hand === h || (S.topo[h] && S.topo[h].nodes[S.ends[k].node])) S.ends[k] = Object.assign({}, S.ends[k], { hand: null, node: null });
    for (const w of S.wires) if (w.hand === h) w.hand = null; for (const l of S.locations) if (l.harness === h) l.harness = null;
    for (const part of ['topo', 'other', 'prot', 'meas']) if (S[part]) delete S[part][h];
    S.harnesses = S.harnesses.filter(x => x.id !== h); sweep();
  });
}
// b goes into a: its drawing beside a's, joined where both have the same stud or ground point; one step (D-H51)
function mergeHarness(b, a) {
  return cmd(`Merge ${htag(b)} into ${htag(a)}`, () => {
    if (!harness(a).topology || !harness(b).topology) return false;
    const ta = topo(a), tb = topo(b), A = Object.values(ta.nodes), B = Object.values(tb.nodes), shared = Object.keys(S.other[b]).filter(k => S.other[a][k]);
    const anchor = shared[0] && [ta.nodes[S.other[a][shared[0]]], tb.nodes[S.other[b][shared[0]]]];
    const dx = anchor ? anchor[0].x - anchor[1].x : A.length && B.length ? Math.max(...A.map(n => n.x)) + 320 - Math.min(...B.map(n => n.x)) : 0, dy = anchor ? anchor[0].y - anchor[1].y : 0;
    moveNodes(b, new Set(Object.keys(tb.nodes)), dx, dy);
    Object.assign(ta.nodes, tb.nodes); Object.assign(ta.segs, tb.segs); ta.tables = Object.assign({}, tb.tables, ta.tables);
    for (const [k, n] of Object.entries(S.other[b])) { const keep = S.other[a][k]; if (!keep) { S.other[a][k] = n; continue; }
      for (const s of Object.values(ta.segs)) { if (s.a === n) s.a = keep; if (s.b === n) s.b = keep; } if (n !== keep) { const at = Object.keys(S.ends).filter(e => S.ends[e].node === n); at.forEach(e => { S.ends[e].node = keep; }); delete ta.nodes[n]; } }
    for (const k of Object.keys(S.ends)) if (S.ends[k].hand === b) S.ends[k] = Object.assign({}, S.ends[k], { hand: a });
    for (const w of S.wires) if (w.hand === b) w.hand = a; for (const l of S.locations) if (l.harness === b) l.harness = a;
    for (const part of ['prot']) if (S[part] && S[part][b]) { S[part][a] = Object.assign({}, S[part][b], S[part][a]); delete S[part][b]; }
    if (S.meas && S.meas[b]) { S.meas[a] = (S.meas[a] || []).concat(S.meas[b]); delete S.meas[b]; }
    delete S.topo[b]; delete S.other[b]; S.harnesses = S.harnesses.filter(x => x.id !== b);
  });
}
function openHarness(h, k) { setHarness(h); if (k) ST.sel = { kind: 'item', id: k }; const first = !ST.view[h]; render(); if (!curH()) return; if (first) { fit(h); render(); } else if (k && nodeOfItem(h, k) && showNode(h, nodeOfItem(h, k))) render(); }
const NAV = {
  open: h => openHarness(h), openPart: (h, k) => openHarness(h, k),
  rename: h => { ST.rename = h; render(); const i = $('#renName'); if (i) { i.focus(); i.select(); } },
  colour: (h, c) => { cmd(`Colour of ${htag(h)}`, () => { harness(h).color = c; }); render(); },
  mark: h => { const nums = wiresOfH(h).map(w => w.num), all = nums.every(isMarked); nums.forEach(n => all ? ST.marks.delete(n) : ST.marks.add(n)); ST.markOn = true; setHarness(h); ST.nav = 'wires'; render(); },
  schematic: h => { const nums = wiresOfH(h).map(w => w.num), tags = harness(h).topology ? placedItems(h).filter(k => !k.startsWith('cab:')).map(k => k.split('.')[0]) : [harness(h).cabinet]; openSchematic(schPageOf(tags, nums), nums, tags); },
  sheet: h => { openHarness(h); openSheet('sheet'); },
  merge: (b, a) => { const tb = htag(b); if (!mergeHarness(b, a)) { toast('Only harnesses with a drawing are merged'); return; } delete ST.view[a]; if (ST.h === b) ST.h = null; openHarness(a); fit(a); render(); const n = pieces(a); toast(`${tb} is now part of ${htag(a)}${n > 1 ? `: ${n} separate pieces on the drawing, join them with a bundle (B)` : ''}`, true); },
  remove: h => { const t = htag(h), n = wiresOfH(h).length; if (!deleteHarness(h)) return; if (ST.h === h) { ST.h = null; ST.sel = null; } render(); toast(`${t} deleted: its parts and ${n} wire${n === 1 ? '' : 's'} are in no harness now`, true); },
  moveTo: (k, from, to) => { if (moveTo(k, from, to)) { ST.hopen[to] = true; render(); toast(`${label(k)} is in ${htag(to)} now`, true); } },
  props: (h, k, at) => { openHarness(h, k); openItem(k, 'far', at || {}); }, segProps: sid => ACT.cardSeg({ dataset: { id: sid } }), segDo: (act, sid) => ACT[act]({ dataset: { id: sid } }),
  table: (k, h) => { const off = tableHidden(h, k); setTable(h, k, off); if (off) ST.tables = true; render(); toast(off ? `The table of ${label(k)} is shown` : `The table of ${label(k)} is hidden: right click the connector to show it again`, true); },
  takeOff: (k, h) => { removeItem(h, k); ST.sel = null; render(); },
  markPart: (k, h) => { itemWires(k).filter(w => wireHarness(w).h === h).forEach(w => ST.marks.add(w.num)); ST.markOn = true; openHarness(h, k); },
  partSchematic: k => { const nums = itemWires(k).map(w => w.num), tags = [k.split('.')[0]]; openSchematic(schPageOf(tags, nums), nums, tags); },
};
function harnessMenu(h, x, y) {
  const X = harness(h), others = S.harnesses.filter(o => o.id !== h && o.topology);
  showMenu(x, y, `<div class="mh">${esc(X.tag)} ${esc(X.name)}</div>` + mi('open_in_new', 'Open', ['open', h]) + mi('edit', 'Rename<span class="mk2">F2</span>', ['rename', h])
    + `<div class="mswrow">${HARNESS_COLORS.map(c => `<button class="msw ${X.color === c ? 'on' : ''}" data-m="${esc(JSON.stringify(['colour', h, c]))}" style="background:${c}"></button>`).join('')}</div>`
    + (X.topology ? mi('ink_highlighter', 'Mark all its wires', ['mark', h]) : '') + mi('schema', 'Show on the schematic', ['schematic', h]) + (X.topology ? mi('print', 'Harness sheet<span class="mk2">P</span>', ['sheet', h]) : '')
    + (X.topology && others.length ? `<div class="mh">Merge into</div>` + others.map(o => mi('merge', `${esc(o.tag)} ${esc(o.name)}`, ['merge', h, o.id])).join('') : '') + `<div class="msep"></div>` + mi('delete', 'Delete', ['remove', h], 'danger'));
}
function partMenu(k, h, x, y, at) { // at: the cavity or the wire that was pointed at
  const others = itemKind(k) === 'connector' ? S.harnesses.filter(o => o.id !== h && o.topology) : [];
  showMenu(x, y, `<div class="mh">${esc(label(k))}</div>` + mi('tune', 'Properties…', ['props', h, k, at || null]) + (itemKind(k) === 'connector' && nodeOfItem(h, k) ? mi('table_chart', tableHidden(h, k) ? 'Show its table' : 'Hide its table', ['table', k, h]) : '') + mi('open_in_new', 'Show on the drawing', ['openPart', h, k]) + mi('ink_highlighter', 'Mark its wires', ['markPart', k, h]) + (k.startsWith('cab:') ? '' : mi('schema', 'Show on the schematic', ['partSchematic', k]))
    + (others.length ? `<div class="mh">Move to</div>` + others.map(o => mi('drive_file_move', `${esc(o.tag)} ${esc(o.name)}`, ['moveTo', k, h, o.id])).join('') : '') + `<div class="msep"></div>` + mi('remove', `Take off ${esc(htag(h))}`, ['takeOff', k, h], 'danger'));
}

function segMenu(sid, x, y) { ST.sel = { kind: 'seg', id: sid }; render(); showMenu(x, y, '<div class="mh">Bundle</div>' + mi('tune', 'Properties…', ['segProps', sid]) + mi('straighten', 'Length…', ['segDo', 'segLenAct', sid]) + mi('shield', 'Protection…', ['cover']) + mi('content_cut', 'Cut the harness here…', ['segDo', 'segCut', sid]) + mi('turn_slight_right', 'Bend', ['segDo', 'segBendAct', sid]) + ((topo(curH()).segs[sid].bends || []).length ? mi('horizontal_rule', 'Straighten', ['straight', sid]) : '') + '<div class="msep"></div>' + mi('delete', 'Remove', ['segDo', 'delSel', sid], 'danger')); }
// ---- the lists
const KIND_GROUPS = [['Connectors', k => itemKind(k) === 'connector'], ['Studs and ground points', k => ['stud', 'ground', 'blade', 'terminal'].includes(itemKind(k))], ['Splices', k => itemKind(k) === 'splice'], ['Into a cabinet', k => itemKind(k) === 'gland']];
function harnessRow(x, q, hit) {
  const h = x.id, on = ST.page !== 'overview' && ST.h === h, items = x.topology ? placedItems(h) : [], open = q ? hit.length > 0 : ST.hopen[h] !== undefined ? ST.hopen[h] : on && x.topology, todo = x.topology ? sheetReadiness(h) : [], badge = EXT.tabBadges.map(f => f(h)).join('');
  if (ST.rename === h) return `<div class="hrow on ren"><span class="sw" style="background:${x.color}"></span><input id="renTag" value="${esc(x.tag)}" title="Tag"><input id="renName" value="${esc(x.name)}" title="Name"></div>`;
  let html = `<div class="hrow ${on ? 'on' : ''}" data-act="tab" data-id="${h}" draggable="true" data-hrow="${h}" title="${todo.length ? 'To do: ' + esc(todo.join(', ')) : x.topology ? 'Ready for the shop' : 'Wires inside the cabinet: a wire list, no drawing'}">
    ${x.topology ? `<button class="tw" data-act="navFold" data-id="${h}" data-open="${open ? 1 : ''}"><span class="ms">${open ? 'expand_more' : 'chevron_right'}</span></button>` : '<span class="tw"></span>'}<span class="sw" style="background:${x.color}"></span>
    <span class="ht"><b class="mono">${esc(x.tag)}</b>${badge} <span class="hn">${esc(x.name)}</span><br><span class="hs">${x.topology ? `${items.length} parts · ` : ''}${wiresOfH(h).length} wires${todo.length ? ` · <span class="todo">${esc(todo[0])}${todo.length > 1 ? ` +${todo.length - 1}` : ''}</span>` : x.topology ? ' · <span class="okk">ready</span>' : ' · inside ' + esc(x.cabinet)}</span></span>
    <button class="hm" data-act="navMenu" data-id="${h}" title="Rename, colour, merge, delete…"><span class="ms">more_vert</span></button></div>`;
  if (!open) return html;
  const row = k => { const n = itemWires(k).filter(w => wireHarness(w).h === h).length, sel = on && ST.sel && ST.sel.kind === 'item' && ST.sel.id === k; return `<div class="pitem ${sel ? 'on' : ''}" draggable="true" data-item="${esc(k)}" data-from="${h}" data-act="navItem" data-h="${h}" data-id="${esc(k)}"><span class="ms">${ICON[itemKind(k)] || 'power'}</span><b class="mono">${esc(label(k))}</b><span class="pd">${esc(itemDesc(k).split(' · ')[0])}</span><span class="pn" title="${n} wires">${n}</span></div>`; };
  const list = q ? hit : items;
  for (const [title, is] of KIND_GROUPS) { const ks = list.filter(is); if (ks.length) html += `<div class="pgrp">${title} · ${ks.length}</div>` + ks.map(row).join(''); }
  const cables = q ? [] : cableList().filter(c => coresOf(c).some(w => wireHarness(w).h === h)); if (cables.length) html += `<div class="pgrp">Cables · ${cables.length}</div>` + cables.map(c => `<div class="pitem" data-act="navCable" data-h="${h}" data-id="${esc(c.tag)}"><span class="ms">cable</span><b class="mono">${esc(c.tag)}</b><span class="pd">${esc(c.name)}</span><span class="pn">${coresOf(c).length}</span></div>`).join('');
  if (!q) html += onRows(h);
  return html + (list.length ? '<div class="pend"></div>' : '<div class="lnote" style="padding-left:34px">Empty: add its parts from <b>Parts</b>.</div>');
}
function harnessesList(q) {
  const sg = suggestions(), low = q.toLowerCase(), hitOf = x => x.topology ? placedItems(x.id).filter(k => (label(k) + ' ' + itemDesc(k) + ' ' + placeName(k)).toLowerCase().includes(low)) : [];
  let html = q ? '' : `<div class="hrow top ${ST.page === 'overview' ? 'on' : ''}" data-act="overview" title="From the cabinet outwards (O)"><span class="tw"></span><span class="ms">account_tree</span><span class="ht">Overview of the machine</span></div>`;
  let shown = 0; for (const x of S.harnesses) { const hit = q ? hitOf(x) : []; if (q && !hit.length && !(x.tag + ' ' + x.name).toLowerCase().includes(low)) continue; shown++; html += harnessRow(x, q, hit); }
  if (q) return html + (shown ? '' : `<div class="lnote">Nothing in a harness is called “${esc(q)}”. Look in <button class="link" data-act="navTab" data-id="parts">Parts</button>.</div>`);
  if (!S.harnesses.length && !sg.length) html += '<div class="lnote">No harness yet.</div>';
  if (sg.length) {
    html += `<div class="lsec"><span class="ms">auto_awesome</span>Proposed from the schematic <b>${sg.length}</b>${sg.length > 1 ? `<span class="r"><button class="btn primary" data-act="genAll" title="Every proposal below, in one step">Generate all</button></span>` : ''}</div><div class="lnote">Cut where they meet the main box (wall connector, glands) and at inline connectors.</div>`;
    sg.forEach((s, i) => { html += s.kind === 'cabinet' ? `<div class="sugg"><div class="t"><span class="ms">shelves</span>${esc(s.name)}</div><div class="m">${s.wires} wires inside the main box · a wire list, no drawing</div><div class="row"><button class="btn" data-act="gen" data-i="${i}">Make it</button></div></div>`
      : `<div class="sugg"><div class="t"><span class="ms">conversion_path</span>${esc(s.name)}</div><div class="ends">${s.items.map(k => `<span class="chip ${s.edges.includes(k) ? 'b' : ''}" title="${esc(itemDesc(k))}">${esc(label(k))}</span>`).join('')}</div><div class="m">from ${esc(label(s.seed))} · ${s.items.length} parts · ${s.wires} wires · orange: where it meets the box or another harness</div><div class="row"><button class="btn primary" data-act="gen" data-i="${i}"><span class="ms">auto_awesome</span>Generate</button><button class="btn" data-act="genShow" data-i="${i}" title="Show these parts on the schematic">Show</button></div></div>`; });
  }
  const freeParts = allItems().filter(k => !k.startsWith('cab:') && !ownerOf(k) && !placedHarnesses(k).length), freeWires = S.wires.filter(w => !wireHarness(w).h);
  if (S.harnesses.length) html += freeParts.length || freeWires.length ? `<div class="hrow none" data-act="navFree"><span class="tw"></span><span class="ms">help</span><span class="ht"><b>In no harness</b><br><span class="hs">${freeParts.length} parts · ${freeWires.length} wires</span></span></div>` : `<div class="lnote allin"><span class="ms">check_circle</span>Every part and wire is in a harness.</div>`;
  return html;
}
// what can be put on the open harness
function partsList(q) {
  const h = curH(), low = q.toLowerCase(), match = k => !q || (label(k) + ' ' + itemDesc(k) + ' ' + placeName(k)).toLowerCase().includes(low); let html = '';
  if (h) {
    const fr = frontier(h).filter(match);
    html += `<div class="lsec"><span class="ms">link</span>Wired to ${esc(htag(h))} <b>${fr.length}</b>${fr.length ? `<span class="r"><button class="btn" data-act="addAllWired">Add all</button></span>` : ''}</div>`;
    html += fr.length ? fr.map(k => partRow(k, h, {})).join('') : `<div class="lnote">${placedItems(h).length ? 'Every part wired to it is on the drawing.' : 'Drag its first part onto the drawing, e.g. <b>X10.OUT</b> where it leaves the main box.'}</div>`;
    const vg = viaGround(h).filter(match);
    if (vg.length) { const o = !!ST.open.ground; html += `<div class="grp"><button data-act="fold" data-id="ground"><span class="ms">${o ? 'expand_more' : 'chevron_right'}</span>Only through a shared ground point · ${vg.length}</button></div>` + (o ? `<div class="lnote">Wired to a ground point ${esc(htag(h))} also lands on: they usually belong to another harness.</div>` + vg.map(k => partRow(k, h, {})).join('') : ''); }
  }
  const fr = h ? frontier(h) : [], vgs = h ? viaGround(h) : [], rest = allItems().filter(match).filter(k => !(h && (nodeOfItem(h, k) || fr.includes(k) || vgs.includes(k))));
  const free = rest.filter(k => !ownerOf(k) && !placedHarnesses(k).length), taken = rest.filter(k => !free.includes(k));
  const openFree = ST.open.free !== undefined ? ST.open.free : !h || !placedItems(h).length || !!q;
  html += `<div class="grp"><button data-act="fold" data-id="free"><span class="ms">${openFree ? 'expand_more' : 'chevron_right'}</span>${h && placedItems(h).length ? 'Other parts in no harness' : 'Parts in no harness'} · ${free.length}</button></div>`;
  if (openFree) { const byPlace = {}; for (const k of free) (byPlace[placeName(k)] = byPlace[placeName(k)] || []).push(k);
    for (const [p, ks] of Object.entries(byPlace)) html += `<div class="grp" style="font-weight:500;color:var(--ink3)">${esc(p)}</div>` + ks.map(k => partRow(k, h, { far: !!h && placedItems(h).length > 0 })).join(''); }
  if (taken.length) { const o = !!ST.open.taken || !!q; html += `<div class="grp"><button data-act="fold" data-id="taken"><span class="ms">${o ? 'expand_more' : 'chevron_right'}</span>On other harnesses · ${taken.length}</button></div>` + (o ? taken.map(k => partRow(k, h, {})).join('') : ''); }
  return html;
}
function wiresList(q) {
  const x = ST.page !== 'overview' && ST.h && harness(ST.h); if (!x) return '<div class="lnote" style="padding-top:8px">Open a harness to see its wires.</div>';
  const h = x.id, low = q.toLowerCase(), all = wiresOfH(h).slice().sort((a, b) => byNum(a.num, b.num)), here = all.filter(w => ST.marks.has(w.num)).length, ws = all.filter(w => !q || [w.num, w.color, w.signal, pinText(w.a), pinText(w.b)].join(' ').toLowerCase().includes(low));
  const marks = x.topology ? `<div class="mkbar"><div class="row"><span class="ms">ink_highlighter</span><b>Marked</b> ${here} of ${all.length}<span class="sp"></span><label class="mchk"><input type="checkbox" data-act="none" id="markShow" ${ST.markOn ? 'checked' : ''}>Show lines</label></div>
      <div class="row msws">${swatches('markColour', Object.keys(ST.markCols).length ? '' : ST.markColor)}<input type="color" id="markAny" value="${ST.markColor}" title="Any other colour"><button class="link" data-act="markEach" ${ST.marks.size > 1 ? '' : 'hidden'}>a colour each</button></div>
      <div class="row"><button class="btn" data-act="markAll" data-nums="${esc(ws.map(w => w.num).join(','))}">Mark ${q ? 'these ' + ws.length : 'all'}</button><button class="btn" data-act="markClear" ${ST.marks.size ? '' : 'disabled'}>Clear</button><button class="btn primary" data-act="markSheet" ${here ? '' : 'disabled'}><span class="ms">print</span>Print</button></div></div>` : '';
  return marks + `<table class="wt navw"><tbody>${ws.map(w => { const m = ST.marks.has(w.num); return `<tr class="${ST.hi === w.id ? 'hi' : ''}" data-act="navWire" data-id="${w.id}" title="Click: its way along the bundles">${x.topology ? `<td class="tk" data-act="markWire" data-num="${esc(w.num)}" title="Mark: a line from pin to pin"><span class="ms">${m ? 'check_box' : 'check_box_outline_blank'}</span></td>` : ''}<td class="mono"><b>${esc(w.num)}</b></td><td class="nw"><span class="swc" style="background:${WIRE_RGB[w.color] || '#ccc'}"></span>${esc(w.color)} ${sizeLabel(w.csa)}</td><td class="mono ft">${esc(pinText(w.a))}<br>${esc(pinText(w.b))}</td><td class="tk">${m && x.topology ? `<button class="msw s" data-act="markOne" data-num="${esc(w.num)}" style="background:${markColour(w.num)}" title="Colour of this line"></button>` : ''}</td></tr>`; }).join('')}</tbody></table>`;
}
function left() {
  const box = $('#navlist'), keep = box && box.dataset.nav === ST.nav ? box.scrollTop : 0, h = ST.page !== 'overview' && ST.h && harness(ST.h), q = ST.search.trim();
  const tab = (id, text, n) => `<button class="${ST.nav === id ? 'on' : ''}" data-act="navTab" data-id="${id}">${text}${n === null ? '' : ` <i>${n}</i>`}</button>`;
  $('#left').innerHTML = `<div class="navhead"><div class="segs">${tab('harnesses', 'Harnesses', S.harnesses.length)}${tab('parts', 'Parts', curH() ? frontier(curH()).length || null : null)}${tab('wires', 'Wires', h ? wiresOfH(h.id).length : null)}</div><button class="navadd" data-act="newHarness" title="A new, empty harness: then drag its parts onto it"><span class="ms">add</span></button></div>
    <div class="search"><span class="ms" style="color:var(--ink3)">search</span><input id="search" placeholder="${ST.nav === 'wires' ? 'Find a wire: 17, WH, X20, LAMP…' : 'Find a part: X10, lamp, roof…'}" value="${esc(ST.search)}"></div>
    ${ST.nav !== 'harnesses' && h ? `<div class="navof"><span class="sw" style="background:${h.color}"></span><b class="mono">${esc(h.tag)}</b> ${esc(h.name)}</div>` : ''}<div id="navlist" data-nav="${ST.nav}">${ST.nav === 'parts' ? partsList(q) : ST.nav === 'wires' ? wiresList(q) : harnessesList(q)}</div>`;
  $('#navlist').scrollTop = keep;
}
const newHarnessBefore = ACT.newHarness;
Object.assign(ACT, {
  tab: (el, e) => { const h = el.dataset.id; if (e && e.detail >= 2) { NAV.rename(h); return; } openHarness(h); },
  newHarness: () => { ST.nav = 'parts'; ST.search = ''; newHarnessBefore(); },
  navTab: el => { ST.nav = el.dataset.id; ST.rename = null; render(); },
  navFold: el => { ST.hopen[el.dataset.id] = !el.dataset.open; left(); },
  navMenu: el => { const r = el.getBoundingClientRect(); harnessMenu(el.dataset.id, r.left, r.bottom + 2); },
  navItem: el => openHarness(el.dataset.h, el.dataset.id),
  navCable: el => { const c = cableList().find(x => x.tag === el.dataset.id), h = el.dataset.h, w = coresOf(c).find(x => wireHarness(x).h === h); openHarness(h); ST.hi = w.id; ST.nav = 'wires'; render(); },
  navFree: () => { ST.nav = 'parts'; ST.open.free = true; render(); },
  navWire: el => { ST.sel = null; ST.hi = ST.hi === el.dataset.id ? null : el.dataset.id; render(); },
  markAll: el => { el.dataset.nums.split(',').filter(Boolean).forEach(n => ST.marks.add(n)); ST.markOn = true; redrawMarks(); },
});
// ---- rename in place, the menus, dragging a part or a harness onto a harness, F2
function endRename(save) {
  const h = ST.rename; if (!h) return; ST.rename = null; const tag = $('#renTag').value.trim(), name = $('#renName').value.trim(), x = harness(h);
  if (save && tag && (tag !== x.tag || name !== x.name)) { if (cmdUpdateHarness(h, { tag, name, autoName: false })) tick(); else toast('That tag is already used'); } render();
}
document.addEventListener('keydown', e => {
  if (e.target.id === 'renTag' || e.target.id === 'renName') { if (e.key === 'Enter') endRename(true); else if (e.key === 'Escape') { endRename(false); e.stopPropagation(); } return; }
  if (e.target.closest && e.target.closest('input,select,textarea')) return; if (e.key === 'F2' && ST.h && ST.page !== 'overview') { e.preventDefault(); ST.nav = 'harnesses'; NAV.rename(ST.h); }
  if ((e.key === 'PageDown' || e.key === 'PageUp') && S.harnesses.length && $('#overlay').hidden) { e.preventDefault(); const i = S.harnesses.findIndex(x => x.id === ST.h), n = S.harnesses.length; openHarness(S.harnesses[(i + (e.key === 'PageDown' ? 1 : n - 1) + n) % n].id); }
}, true);
document.addEventListener('focusout', e => { if ((e.target.id === 'renTag' || e.target.id === 'renName') && !(e.relatedTarget && ['renTag', 'renName'].includes(e.relatedTarget.id)) && ST.rename && document.body.contains(e.target)) setTimeout(() => { if (ST.rename && $('#renTag')) endRename(true); }, 0); });
document.addEventListener('contextmenu', e => {
  if (!e.target.closest) return; const p = e.target.closest('.pitem[data-item]'), r = e.target.closest('[data-hrow]');
  if (e.target.closest('#svg') && curH() && ST.tool === 'select' && selectMenu(e)) { e.preventDefault(); return; }
  const on = e.target.closest('#svg [data-item-on]'), tb = e.target.closest('#svg .ctable'), seg = e.target.closest('#svg [data-seg]'); if (!p && !r && !on && !tb && !seg) return; e.preventDefault();
  if (tb) { const g = e.target.closest('.trg'); partMenu(tb.querySelector('[data-ttable]').dataset.ttable, curH(), e.clientX, e.clientY, g && { pin: g.dataset.pin, wid: g.dataset.wid }); return; }
  if (seg && !on) { segMenu(seg.dataset.seg, e.clientX, e.clientY); return; }
  if (p) partMenu(p.dataset.item, p.dataset.from, e.clientX, e.clientY); else if (r) harnessMenu(r.dataset.hrow, e.clientX, e.clientY); else partMenu(on.dataset.itemOn, curH(), e.clientX, e.clientY);
});
document.addEventListener('dragstart', e => { const r = e.target.closest && e.target.closest('[data-hrow]'), it = e.target.closest && e.target.closest('[data-item]'); ST.hdrag = r ? { h: r.dataset.hrow } : it ? { k: it.dataset.item, from: it.dataset.from || null } : null; if (r) e.dataTransfer.setData('text/plain', htag(r.dataset.hrow)); if (r || it) e.dataTransfer.effectAllowed = 'copyMove'; });
const dropRow = e => { const r = ST.hdrag && e.target.closest && e.target.closest('[data-hrow]'); if (!r || !harness(r.dataset.hrow).topology || r.dataset.hrow === ST.hdrag.h || r.dataset.hrow === ST.hdrag.from || (ST.hdrag.h && !harness(ST.hdrag.h).topology)) return null; return r; };
document.addEventListener('dragover', e => { document.querySelectorAll('.hrow.drop').forEach(x => x.classList.remove('drop')); const r = dropRow(e); if (r) { e.preventDefault(); r.classList.add('drop'); } });
document.addEventListener('drop', e => { const r = dropRow(e); if (!r) return; e.preventDefault(); const D = ST.hdrag, to = r.dataset.hrow; ST.hdrag = null; ST.dragItem = null;
  if (D.h) NAV.merge(D.h, to); else if (ownerOf(D.k) && ownerOf(D.k) !== to) NAV.moveTo(D.k, ownerOf(D.k), to); else if (addItem(to, D.k)) { ST.hopen[to] = true; render(); toast(`${label(D.k)} added to ${htag(to)}`, true); } else toast(`${label(D.k)} is on ${htag(to)} already`); });
document.addEventListener('dragend', () => { ST.hdrag = null; document.querySelectorAll('.hrow.drop').forEach(x => x.classList.remove('drop')); });
document.addEventListener('change', e => { if (e.target.id === 'markShow') { ST.markOn = e.target.checked; redrawMarks(); } });
