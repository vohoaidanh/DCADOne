// dcad harness mockup M1 - screens. Regions are drawn again from the model after every change (as dcad's views follow
// the document); selection and filters are view state.
'use strict';
const $ = s => document.querySelector(s);
const esc = s => String(s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]);
const V = { ws: 'harness', doc: 'start', filter: 'all', search: '', group: false, sel: { kind: null, ids: [] }, anchor: null, showOthers: false };
const KIND_TEXT = { connector: 'Connector', stud: 'Stud', ground: 'Ground point', terminal: 'Terminal', blade: 'Blade', splice: 'Splice' };

function swatch(h) { const x = harness(h); return x ? `<span class="swatch" style="background:${x.color}"></span>` : ''; }
function hchip(h) { return h ? `<span class="htag">${swatch(h)}${esc(htag(h))}</span>` : '<span class="dim">-</span>'; }
function srcPill(r) {
  const t = ` title="${esc(r.why)}"`;
  if (r.src === 'hand') return `<span class="pill hand"${t}>by hand</span>`;
  if (r.src === 'cross') return `<span class="pill cross"${t}>between ${r.cross.map(htag).join('/')}</span>`;
  if (!r.h) return `<span class="pill none"${t}>unassigned</span>`;
  const short = { location: 'location', cabinet: 'cabinet', wires: 'its wires', housing: r.why.replace('from ', '') };
  return `<span class="pill prop"${t}>${esc(short[r.src] || r.why)}</span>`;
}
function toast(text, withUndo) {
  const t = $('#toast'); t.innerHTML = esc(text) + (withUndo ? '<span class="link" data-act="undo">Undo</span>' : ''); t.hidden = false;
  clearTimeout(toast.timer); toast.timer = setTimeout(() => { t.hidden = true; }, 4000);
}
function done(text) { if (text !== false) toast(undoStack[undoStack.length - 1].description, true); render(); }

// ---------------- ribbon
function ribbon() {
  const selEnds = V.sel.kind === 'end' ? V.sel.ids : [];
  const inlineSel = selEnds.map(k => dev(k.split('.')[0])).find(d => d && d.inline);
  $('#ribbon').innerHTML = `
  <div class="rgroup"><div class="items">
    <button class="big" data-act="newHarness"><span class="ms">add_box</span>New harness</button>
    <div class="col">
      <button class="small" data-act="deleteHarness" ${V.sel.kind === 'harness' ? '' : 'disabled'}><span class="ms">delete</span>Delete harness</button>
      <button class="small" data-act="locations"><span class="ms">location_on</span>Default harness of locations…</button>
      <button class="small" data-act="cabinetWiring"><span class="ms">shelves</span>Cabinet wiring…</button>
    </div></div><div class="cap">Harnesses</div></div>
  <div class="rgroup"><div class="items">
    <button class="big" data-act="setMenu" ${selEnds.length || V.sel.kind === 'wire' ? '' : 'disabled'}><span class="ms">move_down</span>Set harness ▾</button>
    <div class="col">
      <button class="small" data-act="useProposal" ${selEnds.length || V.sel.kind === 'wire' ? '' : 'disabled'}><span class="ms">auto_fix</span>Use proposal</button>
      <button class="small" data-act="selectUnassigned"><span class="ms">filter_alt</span>Show unassigned</button>
    </div></div><div class="cap">Assign</div></div>
  <div class="rgroup"><div class="items">
    <button class="big" data-act="insertInline"><span class="ms">settings_input_component</span>Insert inline connector…</button>
    <div class="col">
      <button class="small" data-act="removeInline" ${inlineSel ? '' : 'disabled'}><span class="ms">link_off</span>${inlineSel && !inlineSel.isInline ? 'Take wires out of ' + inlineSel.tag : 'Remove inline connector'}</button>
    </div></div><div class="cap">Inline connectors</div></div>
  <div class="rgroup"><div class="items"><div class="col">
      <button class="small" data-act="notInM1"><span class="ms">call_split</span>Split harness</button>
      <button class="small" data-act="notInM1"><span class="ms">merge</span>Merge harnesses</button>
    </div></div><div class="cap">Structure</div></div>`;
}

// ---------------- navigator
function counts(h) {
  const ends = connectorEnds().filter(k => endHarness(k).h === h).length;
  const wires = S.wires.filter(w => wireHarness(w).h === h).length;
  return { ends, wires };
}
function nav() {
  const is = issues(); const nb = Object.values(is.between).reduce((n, g) => n + g.wires.length, 0);
  let html = `<div class="grp">Harnesses<span class="n">ends · wires</span></div>`;
  if (!S.harnesses.length) html += `<div class="navempty">No harness yet.<br><button class="btn primary" data-act="newHarness"><span class="ms">add_box</span>New harness…</button></div>`;
  for (const h of S.harnesses) {
    const c = counts(h.id); const sel = V.sel.kind === 'harness' && V.sel.ids[0] === h.id;
    html += `<div class="nrow ${sel ? 'sel' : ''}" data-act="pickHarness" data-id="${h.id}">${swatch(h.id)}<span class="tag">${esc(h.tag)}</span><span class="desc">${esc(h.name)}</span><span class="meta" title="ends · wires">${c.ends} · ${c.wires}</span></div>`;
  }
  html += `<div class="nrow ${V.filter === 'unassigned' ? 'sel' : ''}" data-act="selectUnassigned"><span class="ms" style="font-size:15px;color:var(--warn)">help</span><span class="desc">Unassigned</span><span class="meta">${is.ends.length} · ${is.unassigned.length}</span></div>`;
  html += `<div class="nrow" data-act="showIssues"><span class="ms" style="font-size:15px;color:var(--err)">call_split</span><span class="desc">Between harnesses</span><span class="meta">${nb}</span></div>`;
  html += `<div class="grp">Cabinets</div>`;
  for (const c of S.devices.filter(d => d.isCabinet)) {
    const ch = cabinetHarness(c.tag);
    html += `<div class="nrow ${V.sel.kind === 'device' && V.sel.ids[0] === c.tag ? 'sel' : ''}" data-act="pickDevice" data-id="${c.tag}"><span class="tw"><span class="ms">expand_more</span></span><span class="tag">${c.tag}</span><span class="desc">${esc(c.desc)}</span><span class="meta">${ch ? esc(htag(ch)) : 'no wiring harness'}</span></div>`;
    for (const d of S.devices.filter(x => x.cabinet === c.tag)) html += `<div class="nrow sub ${V.sel.kind === 'device' && V.sel.ids[0] === d.tag ? 'sel' : ''}" data-act="pickDevice" data-id="${d.tag}"><span class="tag">${d.tag}</span><span class="desc">${esc(d.desc)}</span></div>`;
  }
  html += `<div class="grp">Locations<span class="n">default harness</span></div>`;
  for (const l of S.locations) html += `<div class="nrow" data-act="locations"><span class="ms" style="font-size:15px;color:var(--ink3)">location_on</span><span class="desc">${esc(l.name)}</span><span class="meta">${l.harness ? esc(htag(l.harness)) : '-'}</span></div>`;
  $('#nav').innerHTML = html;
}

// ---------------- documents
function dtabs() {
  const tab = (id, icon, text) => `<div class="dtab ${V.doc === id ? 'on' : ''}" data-act="doc" data-id="${id}"><span class="ms">${icon}</span>${text}</div>`;
  $('#dtabs').innerHTML = tab('start', 'flag', 'Start') + tab('assign', 'assignment', 'Assignment') + tab('wires', 'timeline', 'Wires')
    + S.harnesses.filter(h => h.topology).map(h => tab('topo:' + h.id, 'conversion_path', `<span class="swatch" style="background:${h.color}"></span>${esc(h.tag)} drawing`)).join('');
}
function endRows() {
  let rows = connectorEnds().map(k => { const [d, p] = k.split('.'); const device = dev(d); return { k, d, p, device, r: endHarness(k), wires: wiresAt(k).length }; });
  const q = V.search.trim().toLowerCase();
  if (q) rows = rows.filter(x => (x.k + ' ' + x.device.desc + ' ' + (portLocation(x.d, x.p) || '')).toLowerCase().includes(q));
  if (V.filter === 'unassigned') rows = rows.filter(x => !x.r.h);
  else if (V.filter === 'hand') rows = rows.filter(x => x.r.src === 'hand');
  else if (V.filter !== 'all') rows = rows.filter(x => x.r.h === V.filter);
  return rows;
}
function chips(all, countOf) {
  const c = (id, text, n) => `<button class="chip ${V.filter === id ? 'on' : ''}" data-act="filter" data-id="${id}">${text} <b>${n}</b></button>`;
  let html = c('all', 'All', all.length) + c('unassigned', 'Unassigned', all.filter(x => !x.r.h).length) + c('hand', 'By hand', all.filter(x => x.r.src === 'hand').length);
  for (const h of S.harnesses) html += c(h.id, swatch(h.id) + esc(h.tag), all.filter(x => x.r.h === h.id).length);
  return html;
}
function harnessSelect(current, attrs) {
  const first = current.src === 'hand' ? 'Use proposal' : current.h ? htag(current.h) + '  · proposed' : '- unassigned';
  return `<span class="hcell">${current.h ? swatch(current.h) : '<span class="swatch none"></span>'}<select ${attrs} class="${current.src === 'hand' ? 'byhand' : current.h ? 'proposed' : 'unassigned'}"><option value="">${first}</option>${S.harnesses.map(h => `<option value="${h.id}" ${current.src === 'hand' && current.h === h.id ? 'selected' : ''}>${esc(h.tag)}  ${esc(h.name)}</option>`).join('')}</select></span>`;
}
function assignDoc() {
  const all = connectorEnds().map(k => ({ k, r: endHarness(k) }));
  const rows = endRows(); const sel = new Set(V.sel.kind === 'end' ? V.sel.ids : []);
  let body = '';
  const line = x => `<tr class="${sel.has(x.k) ? 'sel' : ''}" data-row="${x.k}">
      <td class="mono"><b>${esc(x.k)}</b></td><td>${esc(x.device.desc)}</td>
      <td>${esc(locName(portLocation(x.d, x.p) || '-'))}</td><td class="mono">${esc(cabinetOf(x.d) || '-')}${(x.device.side || {})[x.p] ? ' <span class="dim">(' + x.device.side[x.p] + ')</span>' : ''}</td>
      <td>${harnessSelect(x.r, `data-act="cellHarness" data-id="${x.k}" title="Set the harness by hand"`)}</td>
      <td>${srcPill(x.r)}</td><td class="mono">${x.wires || '<span class="dim">0</span>'}</td></tr>`;
  if (V.group) {
    const groups = [...S.harnesses.map(h => h.id), null];
    for (const g of groups) { const gr = rows.filter(x => x.r.h === g); if (!gr.length) continue; body += `<tr class="grouphead"><td colspan="7">${g ? hchip(g) + ' ' + esc(harness(g).name) : 'Unassigned'} · ${gr.length}</td></tr>` + gr.map(line).join(''); }
  } else body = rows.map(line).join('');
  const others = [];
  for (const d of S.devices) for (const p of Object.keys(d.ports)) if (d.ports[p] !== 'connector') others.push({ k: endKey(d.tag, p), kind: d.ports[p], d });
  const n = sel.size;
  $('#docbody').innerHTML = `
  <div class="tablepane">
    <div class="tableBar">
      <div class="filter"><span class="ms">search</span><input id="search" placeholder="Filter ends, devices, locations" value="${esc(V.search)}"></div>
      ${chips(all)}
      <span class="selinfo">${n ? n + ' selected' : ''}</span>
      <button class="iconbtn ${V.group ? 'on' : ''}" data-act="groupToggle" title="Group by harness"><span class="ms">segment</span></button>
      <button class="btn" data-act="setMenu" ${n ? '' : 'disabled'} title="Select rows (Shift, Ctrl) then set their harness"><span class="ms">move_down</span>Set harness ▾</button>
    </div>
    <div class="scroll"><table class="grid"><thead><tr><th>End</th><th>Description</th><th>Location</th><th>Cabinet</th><th>Harness</th><th>Why</th><th>Wires</th></tr></thead><tbody>${body || '<tr><td colspan="7" class="empty">No end matches the filter.</td></tr>'}</tbody></table></div>
    <div class="section-note"><button class="link" data-act="toggleOthers">${V.showOthers ? '▾' : '▸'} ${others.length} ends belong to no harness</button> (studs, ground points, terminals, blades: their terminals follow the wires, D-H29)
      ${V.showOthers ? '<div style="margin-top:6px;columns:3">' + others.map(o => `<div class="mono">${esc(o.k)} <span class="dim">${KIND_TEXT[o.kind]}</span></div>`).join('') + '</div>' : ''}</div>
  </div>
  ${issuesPane()}`;
}
function issuesPane() {
  const is = issues(); let html = '';
  for (const [k, g] of Object.entries(is.between)) {
    html += `<div class="icard err"><div class="ititle"><span class="ms">call_split</span>Between ${esc(k)} · ${g.wires.length}</div><div class="ibody">
      ${g.wires.map(w => `<div class="irow"><span class="mono link" data-act="pickWire" data-id="${w.id}">${esc(w.num)}</span><span class="mono dim">${esc(pinText(w.a))} → ${esc(pinText(w.b))}</span><span class="sp"></span><button class="iconbtn" data-act="wireMenu" data-id="${w.id}" title="Put in…"><span class="ms">more_horiz</span></button></div>`).join('')}
      <div class="ifix"><button class="btn primary" data-act="insertInline" data-pair="${g.pair.join(',')}"><span class="ms">settings_input_component</span>Insert inline connector…</button></div></div></div>`;
  }
  for (const [key, g] of Object.entries(is.walls)) {
    const canBulk = g.outside && cabinetHarness(g.cabinet);
    html += `<div class="icard warn"><div class="ititle"><span class="ms">door_sliding</span>Through the wall of ${esc(g.cabinet)}${g.outside ? ' to ' + esc(htag(g.outside)) : ''} · ${g.wires.length}</div><div class="ibody">
      <div class="dim" style="font-size:10.5px;margin-bottom:4px">One end inside ${esc(g.cabinet)}, the other outside. Through a bulkhead connector, or kept whole through a gland?</div>
      ${g.wires.map(w => `<div class="irow"><span class="mono link" data-act="pickWire" data-id="${w.id}">${esc(w.num)}</span><span class="mono dim">${esc(pinText(w.a))} → ${esc(pinText(w.b))}</span></div>`).join('')}
      ${g.outside ? `<div class="ifix">${canBulk ? `<button class="btn primary" data-act="throughBulkhead" data-key="${esc(key)}"><span class="ms">settings_input_component</span>Through a bulkhead…</button>` : ''}<button class="btn" data-act="throughGland" data-key="${esc(key)}"><span class="ms">radio_button_checked</span>Through a gland</button></div>` : '<div class="dim" style="font-size:10.5px">Put them in a harness first (Unassigned wires).</div>'}</div></div>`;
  }
  if (is.unassigned.length) html += `<div class="icard warn"><div class="ititle"><span class="ms">help</span>Unassigned wires · ${is.unassigned.length}</div><div class="ibody">
      ${is.unassigned.map(w => `<div class="irow"><span class="mono link" data-act="pickWire" data-id="${w.id}">${esc(w.num)}</span><span class="mono dim">${esc(pinText(w.a))} → ${esc(pinText(w.b))}</span><span class="sp"></span><button class="btn" data-act="wireMenu" data-id="${w.id}">Put in ▾</button></div><div class="dim" style="font-size:10.5px;margin:-3px 0 3px">${esc(wireHarness(w).why)}</div>`).join('')}</div></div>`;
  if (is.ends.length) html += `<div class="icard warn"><div class="ititle"><span class="ms">power</span>Ends with wires, no harness · ${is.ends.length}</div><div class="ibody">
      ${is.ends.map(k => `<div class="irow"><span class="mono link" data-act="pickEnd" data-id="${k}">${esc(k)}</span><span class="sp"></span><button class="btn" data-act="endMenu" data-id="${k}">Set ▾</button></div>`).join('')}</div></div>`;
  return `<div class="issues"><div class="ihead"><span class="ms">report</span>Issues<span class="dim" style="font-weight:400;margin-left:auto">${html ? '' : 'none'}</span></div><div class="scroll">${html || '<div class="empty">Every wire and end is in one harness.</div>'}</div></div>`;
}
function wiresDoc() {
  let ws = S.wires.map(w => ({ w, r: wireHarness(w) }));
  const q = V.search.trim().toLowerCase();
  if (q) ws = ws.filter(x => (x.w.num + ' ' + pinText(x.w.a) + ' ' + pinText(x.w.b) + ' ' + x.w.signal).toLowerCase().includes(q));
  const allRows = S.wires.map(w => ({ r: wireHarness(w) }));
  if (V.filter === 'unassigned') ws = ws.filter(x => !x.r.h); else if (V.filter === 'hand') ws = ws.filter(x => x.r.src === 'hand'); else if (V.filter !== 'all') ws = ws.filter(x => x.r.h === V.filter);
  ws.sort((a, b) => (parseInt(a.w.num) - parseInt(b.w.num)) || pinText(a.w.a).localeCompare(pinText(b.w.a)));
  const sel = new Set(V.sel.kind === 'wire' ? V.sel.ids : []);
  const rows = ws.map(x => { const run = runOf(x.w); return `<tr class="${sel.has(x.w.id) ? 'sel' : ''}" data-wire="${x.w.id}">
    <td class="mono"><b>${esc(x.w.num)}</b></td><td class="mono">${run.length > 1 ? esc(pieceLabel(x.w)) + ' <span class="dim">run of ' + run.length + '</span>' : '<span class="dim">-</span>'}</td>
    <td class="mono">${esc(pinText(x.w.a))}</td><td class="mono">${esc(pinText(x.w.b))}</td><td class="mono">${esc(x.w.color)}</td><td class="mono">${x.w.csa}</td><td class="mono dim">${esc(x.w.signal)}</td>
    <td>${harnessSelect(x.r, `data-act="cellWireHarness" data-id="${x.w.id}"`)}</td><td>${srcPill(x.r)}${x.r.wall ? ' <span class="pill wall" title="One end inside ' + x.r.wall + ', the other outside">wall ' + x.r.wall + '</span>' : ''}</td></tr>`; }).join('');
  $('#docbody').innerHTML = `<div class="tablepane"><div class="tableBar"><div class="filter"><span class="ms">search</span><input id="search" placeholder="Filter wires, pins, signals" value="${esc(V.search)}"></div>${chips(allRows)}<span class="selinfo">${sel.size ? sel.size + ' selected' : ''}</span>
    <button class="btn" data-act="setMenu" ${sel.size ? '' : 'disabled'}>Put in ▾</button></div>
    <div class="scroll"><table class="grid"><thead><tr><th>Number</th><th>Piece</th><th>From</th><th>To</th><th>Colour</th><th>mm²</th><th>Signal</th><th>Harness</th><th>Why</th></tr></thead><tbody>${rows}</tbody></table></div></div>${issuesPane()}`;
}

// ---------------- start page: the way from the schematic to the harnesses, and what to do next
function projectSteps() {
  const is = issues(), topo = S.harnesses.filter(h => h.topology), P = topo.map(h => progressOf(h.id));
  const cabsMissing = S.devices.filter(d => d.isCabinet && wiresInside(d.tag).length && !cabinetHarness(d.tag));
  const withWires = connectorEnds().filter(k => wiresAt(k).length), assigned = withWires.filter(k => endHarness(k).h).length;
  const sum = f => P.reduce((n, p) => n + (p[f] || 0), 0);
  const nOther = Object.values(is.between).concat(Object.values(is.walls).filter(g => g.outside)).reduce((n, g) => n + g.wires.length, 0);
  const steps = [
    { label: 'Schematic', val: `${S.devices.length} devices · ${S.wires.length} wires`, done: true, tip: 'Devices with their locations, cabinet A30 and the devices in it, the wires' },
    { label: 'Make harnesses', val: S.harnesses.length ? `${S.harnesses.length} made` + (cabsMissing.length ? ` · ${cabsMissing.length} cabinet without wiring` : '') : 'none yet', done: topo.length && !cabsMissing.length },
    { label: 'Connectors in them', val: `${assigned} / ${withWires.length}` + (is.unassigned.length ? ` · ${is.unassigned.length} wires left` : ''), done: !is.ends.length && !is.unassigned.length },
    { label: 'Lay out', val: topo.length ? (sum('notPlaced') ? `${sum('notPlaced')} not placed` : 'all placed') : '-', done: topo.length && !sum('notPlaced') && P.every(p => p.nodes) },
    { label: 'Lengths', val: sum('segs') ? (sum('toType') ? `${sum('toType')} to type` : 'all typed') : '-', done: sum('segs') && !sum('toType') },
    { label: 'Between harnesses', val: S.harnesses.length ? (nOther ? `${nOther} wires to fix` : 'none') : '-', done: S.harnesses.length && !nOther },
    { label: 'Drawings, tables', val: 'M4', done: false, later: true },
  ];
  let current = false;
  for (const x of steps) { x.state = current || x.later ? 'wait' : x.done ? 'done' : (current = true, 'todo'); } // a step shows done only when all before it are
  return steps;
}
function todoItems() {
  const is = issues(), items = [];
  const b = (act, text, cls, data) => `<button class="btn ${cls || ''}" data-act="${act}" ${Object.entries(data || {}).map(([k, v]) => `data-${k}="${esc(v)}"`).join(' ')}>${text}</button>`;
  if (!S.harnesses.length) items.push({ icon: 'add_box', text: '<b>Make the first harness.</b> Say which locations it takes; their connectors and wires come with them.', btns: b('newHarness', '<span class="ms">add_box</span>New harness…', 'primary') });
  // a cabinet first: what lies inside it goes in its wiring, so the harnesses outside do not take it on the way
  for (const c of S.devices.filter(d => d.isCabinet)) { const n = wiresInside(c.tag).length; if (n && !cabinetHarness(c.tag)) items.push({ icon: 'shelves', text: `<b>Cabinet ${c.tag}</b>: ${n} wires and ${(m => m + (m === 1 ? ' connector' : ' connectors'))(connectorEnds().filter(k => groupOf(k) === 'cab:' + c.tag && (dev(k.split('.')[0]).side || {})[k.split('.')[1]] !== 'outside').length)} lie inside it. Make its wiring first, so the harnesses outside do not take them`, btns: b('newCabinetWiring', 'Make cabinet wiring ' + c.tag + '-W…', S.harnesses.length ? '' : 'primary', { cab: c.tag }) }); }
  // per place on the schematic: its connectors and the wires reaching it that are in no harness (a stud's wires count too)
  const groups = {}, gw = {}; const add = (g, f, x) => { const o = (groups[g] = groups[g] || { keys: [], wires: new Set() }); if (f === 'k') o.keys.push(x); else o.wires.add(x); };
  for (const k of connectorEnds().filter(k => !endHarness(k).h && wiresAt(k).length)) add(groupOf(k), 'k', k);
  for (const w of is.unassigned) for (const pin of [w.a, w.b]) { const g = groupOf(endOf(pin)); if (g.startsWith('loc:') && g !== 'loc:-') { add(g, 'w', w.num); gw[w.id] = true; } }
  for (const [g, o] of Object.entries(groups)) {
    if (g.startsWith('cab:') && !cabinetHarness(g.slice(4))) continue; // the cabinet's item says it
    const code = g.slice(4), isLoc = g.startsWith('loc:') && code !== '-', keys = o.keys, nw = o.wires.size;
    const what = [keys.length ? `${keys.length} connector${keys.length > 1 ? 's' : ''}` : '', nw ? `${nw} wire${nw > 1 ? 's' : ''}` : ''].filter(Boolean).join(' and ');
    items.push({ icon: 'location_on', text: `<b>${esc(groupName(g))}</b>: ${what} in no harness <span class="dim mono">${keys.length ? keys.map(esc).join(' ') : 'wires ' + [...o.wires].join(' ')}</span>`,
      btns: (isLoc ? b('newHarnessFor', 'New harness for ' + esc(groupName(g)) + '…', S.harnesses.length ? '' : 'primary', { loc: code }) + (S.harnesses.some(x => x.topology) ? b('giveLocation', 'Give to ▾', '', { loc: code }) : '') : '') + (S.harnesses.length ? b('showUnassigned', 'Assign one by one') : '') });
  }
  const loose = is.unassigned.filter(w => !gw[w.id] && ![w.a, w.b].some(p => { const k = endOf(p); return takesHarness(k) && !endHarness(k).h; }) && !(insideOf(w.a) && insideOf(w.a) === insideOf(w.b) && !cabinetHarness(insideOf(w.a))));
  if (loose.length && S.harnesses.length) items.push({ icon: 'help', text: `<b>${loose.length} wire${loose.length > 1 ? 's' : ''}</b> between studs, ground points or terminals that no location decides <span class="dim mono">${loose.map(w => esc(w.num)).join(' ')}</span>`, btns: b('showUnassignedWires', 'Put them in…') });
  for (const h of S.harnesses.filter(x => x.topology)) { const p = progressOf(h.id);
    if (!p.ends && !p.items) items.push({ icon: 'conversion_path', text: `${hchip(h.id)} has no connector yet`, btns: b('openDrawing', 'Open its drawing', '', { id: h.id }) });
    else if (p.notPlaced) { const np = placeables(h.id).filter(i => !i.node).map(i => i.label); items.push({ icon: 'conversion_path', text: `${hchip(h.id)} ${p.notPlaced} end${p.notPlaced > 1 ? 's' : ''} not on its drawing <span class="dim mono">${np.slice(0, 6).map(esc).join(' ')}${np.length > 6 ? ' …' : ''}</span>`, btns: (p.nodes ? '' : b('draftFor', '<span class="ms">auto_awesome</span>Draft it', 'primary', { id: h.id })) + b('openDrawing', 'Open its drawing', '', { id: h.id }) }); }
    else if (piecesOf(h.id).length > 1 || looseEnds(h.id).length) items.push({ icon: 'link_off', cls: 'warn', text: `${hchip(h.id)} ${piecesOf(h.id).length > 1 ? 'is ' + piecesOf(h.id).length + ' separate pieces; ' : ''}its wires stop at ${looseEnds(h.id).map(l => esc(l.key)).join(', ')}, not in it`, btns: b('openDrawing', 'Open its drawing', '', { id: h.id }) });
    else if (p.toType) items.push({ icon: 'straighten', text: `${hchip(h.id)} ${p.toType} length${p.toType > 1 ? 's' : ''} still from the draft`, btns: b('typeLengthsFor', 'Type the lengths', '', { id: h.id }) }); }
  for (const g of Object.values(is.between)) items.push({ icon: 'call_split', cls: 'err', text: `<b>${g.wires.length}</b> wires between ${hchip(g.pair[0])} and ${hchip(g.pair[1])}`, btns: b('insertInline', '<span class="ms">settings_input_component</span>Insert inline connector…', '', { pair: g.pair.join(',') }) });
  for (const [key, g] of Object.entries(is.walls)) if (g.outside) items.push({ icon: 'door_sliding', cls: 'warn', text: `<b>${g.wires.length}</b> wire${g.wires.length > 1 ? 's' : ''} through the wall of ${esc(g.cabinet)} to ${hchip(g.outside)}`, btns: (cabinetHarness(g.cabinet) ? b('throughBulkhead', 'Through a bulkhead…', '', { key }) : '') + b('throughGland', 'Through a gland', '', { key }) });
  if (!items.length) items.push({ icon: 'task_alt', cls: 'ok', text: '<b>Every wire is in a harness, laid out and measured.</b> Next: the harness drawing on a sheet and the tables (mockup M4).' });
  return items;
}
function startDoc() {
  const steps = projectSteps(), items = todoItems();
  const card = h => { const p = progressOf(h.id);
    const mini = h.topology ? [['Connectors', p.ends, p.ends ? 'done' : 'todo'], ['Placed', p.items ? (p.items - p.notPlaced) + '/' + p.items : '-', p.items && !p.notPlaced ? 'done' : 'todo'], ['Lengths', !p.segs ? '-' : p.toType ? p.toType + ' to type' : 'typed', p.segs && !p.toType ? 'done' : 'todo'], ['Other harnesses', p.nIssues || 'none', p.nIssues ? 'todo' : 'done']]
      : [['Wires inside ' + h.cabinet, p.wires, 'done'], ['Lengths', 'per wire, may stay empty', 'done'], ['Other harnesses', p.nIssues || 'none', p.nIssues ? 'todo' : 'done']];
    return `<div class="hcard"><div class="hbar" style="background:${h.color}"></div><div class="hcbody"><div class="hct"><b class="mono">${esc(h.tag)}</b> ${esc(h.name)}<span class="dim">${h.topology ? 'harness' : 'cabinet wiring'}</span></div>
      <div class="hmini">${mini.map(x => `<span class="m${x[2]}">${x[2] === 'done' ? '<span class="ms">check</span>' : '<span class="ms">radio_button_unchecked</span>'}${x[0]} <b>${esc(String(x[1]))}</b></span>`).join('')}</div>
      <div class="row">${h.topology ? `<button class="btn primary" data-act="openDrawing" data-id="${h.id}"><span class="ms">conversion_path</span>Open drawing</button>` : `<button class="btn" data-act="pickHarness" data-id="${h.id}"><span class="ms">timeline</span>Its wires</button>`}<button class="btn" data-act="pickHarnessProps" data-id="${h.id}">Properties</button></div></div></div>`; };
  const groups = {}; for (const k of connectorEnds()) (groups[groupOf(k)] = groups[groupOf(k)] || []).push(k);
  const srcRows = S.locations.map(l => { const n = (groups['loc:' + l.code] || []).length;
    return `<tr><td><span class="ms" style="font-size:15px;color:var(--ink3)">location_on</span> ${esc(l.name)}</td><td class="mono">${n || '<span class="dim">0</span>'}</td><td><select data-act="srcLoc" data-loc="${l.code}"><option value="">-</option>${S.harnesses.filter(h => h.topology).map(h => `<option value="${h.id}" ${l.harness === h.id ? 'selected' : ''}>${esc(h.tag)} ${esc(h.name)}</option>`).join('')}</select></td></tr>`; }).join('')
    + S.devices.filter(d => d.isCabinet).map(c => `<tr><td><span class="ms" style="font-size:15px;color:var(--ink3)">shelves</span> Cabinet ${c.tag} <span class="dim">${wiresInside(c.tag).length} wires inside</span></td><td class="mono">${(groups['cab:' + c.tag] || []).length}</td><td>${cabinetHarness(c.tag) ? hchip(cabinetHarness(c.tag)) : `<button class="link" data-act="newCabinetWiring" data-cab="${c.tag}">make its wiring…</button>`}</td></tr>`).join('');
  $('#docbody').innerHTML = `<div class="startpage scroll">
    <div class="flow">${steps.map((x, i) => `<div class="fstep ${x.state}" title="${esc(x.tip || '')}"><span class="n">${x.state === 'done' ? '<span class="ms">check</span>' : i + 1}</span><span><span class="l">${x.label}</span><b>${esc(x.val)}</b></span></div>`).join('<span class="ms tarrow">chevron_right</span>')}</div>
    <div class="scols">
      <section><h2>Next</h2>${items.map(x => `<div class="todo ${x.cls || ''}"><span class="ms">${x.icon}</span><div class="tx">${x.text}</div><div class="row">${x.btns || ''}</div></div>`).join('')}</section>
      <section><h2>Harnesses <button class="btn" data-act="newHarness" style="margin-left:auto"><span class="ms">add</span>New harness…</button></h2>${S.harnesses.map(card).join('') || '<div class="empty">None yet. A harness is what the shop makes as one piece: one drawing, one part number.</div>'}
        <h2 style="margin-top:16px">Where the connectors are <span class="dim" style="font-weight:400;font-size:11px;margin-left:6px">from the schematic · the harness each place proposes</span></h2>
        <table class="grid"><thead><tr><th>Place</th><th>Connectors</th><th>Goes to</th></tr></thead><tbody>${srcRows}</tbody></table></section>
    </div></div>`;
}

// ---------------- properties
function field(label, html, hint) { return `<div class="field"><label>${label}</label><div>${html}</div>${hint ? `<div class="hint">${hint}</div>` : ''}</div>`; }
function props() {
  const k = V.sel.kind, ids = V.sel.ids; let html = '';
  const th = V.doc.startsWith('topo:') ? topoProps(V.doc.slice(5)) : null;
  if (th) { $('#props').innerHTML = `<div class="props">${th}</div>`; return; }
  if (!k || !ids.length) html = '<div class="empty">Select a harness, an end or a wire.</div>';
  else if (k === 'harness') {
    const h = harness(ids[0]); const c = counts(h.id);
    html = `<h3>${swatch(h.id)} Harness ${esc(h.tag)}</h3>
      ${field('Tag', `<input data-act="hfield" data-f="tag" value="${esc(h.tag)}">`)}
      ${field('Name', `<input data-act="hfield" data-f="name" value="${esc(h.name)}">`)}
      ${field('Part number', `<input data-act="hfield" data-f="pn" value="${esc(h.pn)}">`)}
      ${field('Topology', `<label><input type="checkbox" data-act="hfield" data-f="topology" ${h.topology ? 'checked' : ''}> has branches and lengths</label>`)}
      ${field('Belongs to', `<select data-act="hfield" data-f="cabinet"><option value="">(no cabinet)</option>${S.devices.filter(d => d.isCabinet).map(d => `<option ${h.cabinet === d.tag ? 'selected' : ''}>${d.tag}</option>`).join('')}</select>`, 'Wires with both ends in that cabinet go to this harness')}
      ${field('Colour', `<input type="color" data-act="hfield" data-f="color" value="${h.color}" style="width:60px;padding:0">`)}
      <div class="psec">Contents</div>${field('Ends', c.ends)}${field('Wires', c.wires)}
      ${field('Default of', S.locations.filter(l => l.harness === h.id).map(l => esc(l.name)).join(', ') || '<span class="dim">no location</span>')}`;
  } else if (k === 'end' && ids.length === 1) {
    const key = ids[0]; const [d, p] = key.split('.'); const device = dev(d); const r = endHarness(key); const r13 = endHarness13(key);
    html = `<h3><span class="ms">power</span>${esc(key)}</h3>
      ${field('Device', `<span class="link" data-act="pickDevice" data-id="${d}">${esc(d)}</span> ${esc(device.desc)}`)}
      ${field('Port kind', KIND_TEXT[device.ports[p]] + ((device.side || {})[p] ? ' · ' + device.side[p] + ' side' : ''))}
      ${field('Location', esc(locName(portLocation(d, p) || '-')))}
      ${field('Cabinet', esc(cabinetOf(d) || '-'))}
      ${field('Harness', harnessSelect(r, `data-act="cellHarness" data-id="${key}"`), r.src === 'hand' ? 'Put by hand. "(use proposal)" gives it back to the rules' + (r13.src !== 'hand' ? '' : '') : 'Now: ' + (r.h ? htag(r.h) + ', ' : '') + r.why)}
      <div class="psec">Wires · ${wiresAt(key).length}</div><ul class="plist">${wiresAt(key).map(w => { const wr = wireHarness(w); return `<li><span class="mono link" data-act="pickWire" data-id="${w.id}">${esc(w.num)}</span><span class="mono dim">${esc(pinText(w.a.dev === d && w.a.port === p ? w.b : w.a))}</span>${hchip(wr.h)}${wr.src === 'cross' ? '<span class="pill cross">between</span>' : ''}</li>`; }).join('')}</ul>`;
  } else if (k === 'end') {
    html = `<h3><span class="ms">power</span>${ids.length} ends</h3>${field('Harness', `<select data-act="multiHarness"><option value="">(varies)</option>${S.harnesses.map(h => `<option value="${h.id}">${esc(h.tag)}</option>`).join('')}</select>`, 'Choosing one sets it by hand on all, one undo step')}`;
  } else if (k === 'wire') {
    const w = S.wires.find(x => x.id === ids[0]); if (!w) { V.sel = { kind: null, ids: [] }; return props(); }
    const r = wireHarness(w); const run = runOf(w);
    html = `<h3><span class="ms">timeline</span>Wire ${esc(w.num)}${ids.length > 1 ? ' (+' + (ids.length - 1) + ')' : ''}</h3>
      ${field('Number', `<input data-act="wfield" data-f="num" value="${esc(w.num)}">`, run.length > 1 ? 'Shared by the ' + run.length + ' pieces of its run' : '')}
      ${field('From', `<span class="mono">${esc(pinText(w.a))}</span>`)}${field('To', `<span class="mono">${esc(pinText(w.b))}</span>`)}
      ${field('Colour', `<input data-act="wfield" data-f="color" value="${esc(w.color)}">`)}
      ${field('Size mm²', `<input data-act="wfield" data-f="csa" value="${w.csa}">`)}
      ${field('Harness', harnessSelect(r, `data-act="cellWireHarness" data-id="${w.id}"`), (r.h ? htag(r.h) + ', ' : '') + r.why)}
      <div class="psec">Its way through the harnesses · ${run.length} piece${run.length > 1 ? 's' : ''}</div>${wireStory(w.num)}
      <button class="btn" data-act="showOnSchematic" data-id="${w.id}" style="margin-top:6px"><span class="ms">schema</span>Show on the schematic</button>`;
  } else if (k === 'device') {
    const d = dev(ids[0]);
    html = `<h3><span class="ms">${d.isCabinet ? 'shelves' : 'memory'}</span>${esc(d.tag)}</h3>${field('Description', esc(d.desc))}${field('Location', esc(locName(locationOf(d.tag) || '-')) + (d.cabinet ? ' <span class="dim">(from ' + d.cabinet + ')</span>' : ''))}
      ${d.isCabinet ? field('Wiring harness', `<select data-act="cabHarness" data-id="${d.tag}"><option value="">(none)</option>${S.harnesses.map(h => `<option value="${h.id}" ${h.cabinet === d.tag ? 'selected' : ''}>${esc(h.tag)}</option>`).join('')}<option value="__new">New…</option></select>`, 'The harness of the wiring inside this cabinet') : field('In cabinet', `<select data-act="devCabinet" data-id="${d.tag}"><option value="">(none)</option>${S.devices.filter(x => x.isCabinet).map(c => `<option ${d.cabinet === c.tag ? 'selected' : ''}>${c.tag}</option>`).join('')}</select>`)}
      <div class="psec">Ports</div><ul class="plist">${Object.keys(d.ports).map(p => `<li><span class="mono ${d.ports[p] === 'connector' ? 'link' : ''}" ${d.ports[p] === 'connector' ? `data-act="pickEnd" data-id="${endKey(d.tag, p)}"` : ''}>${esc(endKey(d.tag, p))}</span><span class="dim">${KIND_TEXT[d.ports[p]]}</span>${d.ports[p] === 'connector' ? hchip(endHarness(endKey(d.tag, p)).h) : ''}</li>`).join('')}</ul>`;
  }
  $('#props').innerHTML = `<div class="props">${html}</div>`;
}
function status() {
  const is = issues(); const nb = Object.values(is.between).reduce((n, g) => n + g.wires.length, 0);
  $('#status').innerHTML = `<span>Harnesses <b>${S.harnesses.length}</b></span><span>Wires <b>${S.wires.length}</b></span>
    <span class="${nb ? 'err' : ''}">Between harnesses <b>${nb}</b></span><span class="${is.unassigned.length ? 'warn' : ''}">Unassigned wires <b>${is.unassigned.length}</b></span>
    <span class="${is.ends.length ? 'warn' : ''}">Unassigned ends <b>${is.ends.length}</b></span><span style="margin-left:auto">Mockup M1 · nothing is saved</span>`;
}
function render() {
  if (V.doc.startsWith('topo:') && !S.harnesses.some(h => 'topo:' + h.id === V.doc && h.topology)) V.doc = 'start';
  if (V.sel.kind === 'harness' && !V.sel.ids.every(harness)) V.sel = { kind: null, ids: [] }; // an undo may take the harness away
  if (V.filter.startsWith('h') && !harness(V.filter)) V.filter = 'all';
  document.querySelectorAll('#wsSwitch button').forEach(b => b.classList.toggle('on', b.dataset.id === V.ws));
  $('#docTitle').innerHTML = '<b>demo machine</b> - ' + (V.ws === 'schematic' ? 'Schematic' : 'Harness');
  $('#qUndo').disabled = !undoStack.length; $('#qRedo').disabled = !redoStack.length;
  $('#rtabs').innerHTML = '<button class="file">File</button>' + (V.ws === 'schematic' ? '<button>Home</button><button>Insert</button><button class="on">Harness</button><button>View</button>' : '<button class="on">Harness</button><button>Topology</button><button>Connectors</button><button>Outputs</button><button>View</button>');
  if (V.ws === 'schematic') { renderSchematic(); return; }
  ribbon(); nav(); dtabs();
  if (V.doc.startsWith('topo:')) topoDoc(V.doc.slice(5)); else ({ start: startDoc, assign: assignDoc, wires: wiresDoc })[V.doc]();
  props(); status();
  $('#qUndo').disabled = !undoStack.length; $('#qRedo').disabled = !redoStack.length;
  $('#qUndo').title = undoStack.length ? 'Undo: ' + undoStack[undoStack.length - 1].description + ' (Ctrl+Z)' : 'Nothing to undo';
}

// ---------------- menus and dialogs
function openMenu(x, y, items) {
  const m = $('#menu');
  m.innerHTML = items.map(i => i === '-' ? '<div class="sep"></div>' : i.head ? `<div class="mh">${esc(i.head)}</div>` : `<button data-mi="${items.indexOf(i)}">${i.icon ? `<span class="ms" style="font-size:16px">${i.icon}</span>` : ''}${i.html || esc(i.text)}</button>`).join('');
  m.hidden = false; m.style.left = Math.min(x, innerWidth - 230) + 'px'; m.style.top = Math.min(y, innerHeight - m.offsetHeight - 10) + 'px';
  m.onclick = e => { const b = e.target.closest('[data-mi]'); if (!b) return; m.hidden = true; items[+b.dataset.mi].run(); };
}
function harnessItems(apply, withNew) {
  const items = S.harnesses.map(h => ({ html: `${swatch(h.id)}<b class="mono">${esc(h.tag)}</b> ${esc(h.name)}`, run: () => apply(h.id) }));
  if (withNew) items.push('-', { icon: 'add', text: 'New harness…', run: () => newHarnessDialog(id => apply(id)) });
  return items;
}
function modal(html) { const m = $('#modal'); m.innerHTML = html; m.hidden = false; const f = m.querySelector('input,select'); if (f) f.focus(); return m; }
function closeModal() { $('#modal').hidden = true; $('#modal').innerHTML = ''; }

// New harness: what it is, which locations it takes (their connectors and wires come with them), and its draft drawing, in
// one step. Connectors elsewhere are added later on its drawing. The engineer decides; dcad only counts (D-H26).
function newHarnessDialog(opts) {
  opts = typeof opts === 'function' ? { after: opts } : (opts || {});
  const cabs = S.devices.filter(d => d.isCabinet);
  const st = { kind: opts.cabinet ? 'cabinet' : 'harness', locs: new Set(opts.locations || []), ends: new Set(), cab: opts.cabinet || (cabs[0] || {}).tag, draft: true, tag: null, name: null, pn: '' };
  const autoTag = () => st.kind === 'cabinet' ? st.cab + '-W' : nextTag('W');
  const autoName = () => st.kind === 'cabinet' ? 'Cabinet ' + st.cab + ' wiring' : harnessName([...st.locs]) || 'New harness';
  const fields = () => ({ tag: (st.tag ?? autoTag()).trim(), name: (st.name ?? autoName()).trim() || autoTag(), pn: st.pn, topology: st.kind === 'harness', cabinet: st.kind === 'cabinet' ? st.cab : null, locations: st.kind === 'harness' ? [...st.locs] : [], ends: st.kind === 'harness' ? [...st.ends] : [], draft: st.kind === 'harness' && st.draft });
  const preview = () => { // what the harness would hold: made on a copy, then thrown away
    const snap = JSON.stringify(S), us = undoStack.length, rs = redoStack.slice(); const f = fields(); f.draft = false; const id = cmdNewHarness(f);
    const r = { ends: connectorEnds().filter(k => endHarness(k).h === id).length, wires: S.wires.filter(w => wireHarness(w).h === id).length, reach: f.topology ? reachHtml(id, looseEnds(id), piecesOf(id), st.ends) : '' };
    S = JSON.parse(snap); undoStack.length = us; redoStack.length = 0; redoStack.push(...rs); return r;
  };
  const m = modal(`<div class="dlg"><div class="dlgHeader"><span class="ms">add_box</span>New harness</div><div class="dlgBody"></div>
    <div class="dlgFooter"><span class="left"></span><button class="btn" data-act="closeModal">Cancel</button><button class="btn primary" id="nhOk">Create</button></div></div>`);
  const draw = () => {
    const f = fields(), pv = preview();
    const conn = code => connectorEnds().filter(k => groupOf(k) === 'loc:' + code);
    const wiresAtLoc = code => S.wires.filter(w => [w.a, w.b].some(p => groupOf(endOf(p)) === 'loc:' + code)).length;
    const locRows = S.locations.map(l => { const n = conn(l.code).length, nw = wiresAtLoc(l.code), other = l.harness;
      return `<tr><td><label class="radio"><input type="checkbox" data-loc="${l.code}" ${st.locs.has(l.code) ? 'checked' : ''}>${esc(l.name)}</label></td><td class="mono">${n || '<span class="dim">0</span>'}</td><td class="mono">${nw || '<span class="dim">0</span>'}</td>
        <td>${other ? (st.locs.has(l.code) ? `<span class="pill none">moves from ${esc(htag(other))}</span>` : hchip(other)) : '<span class="dim">-</span>'}</td></tr>`; }).join('');
    m.querySelector('.dlgBody').innerHTML = `
      <div class="kinds">
        <label class="kind ${st.kind === 'harness' ? 'on' : ''}"><input type="radio" name="kind" value="harness" ${st.kind === 'harness' ? 'checked' : ''}><span class="ms">conversion_path</span><b>Harness</b><span class="dim">Bundles, branches and lengths, drawn on its own page</span></label>
        <label class="kind ${st.kind === 'cabinet' ? 'on' : ''}"><input type="radio" name="kind" value="cabinet" ${st.kind === 'cabinet' ? 'checked' : ''}><span class="ms">shelves</span><b>Cabinet wiring</b><span class="dim">The wires inside a cabinet, a length per wire, no drawing</span></label>
      </div>
      <div class="frow">${field('Tag', `<input id="nhTag" value="${esc(f.tag)}" style="width:80px">`)}${field('Name', `<input id="nhName" value="${esc(st.name ?? autoName())}" style="width:240px">`)}${field('Part number', `<input id="nhPn" value="${esc(st.pn)}" placeholder="optional" style="width:110px">`)}</div>
      ${st.kind === 'harness' ? `<div class="step"><div class="sh"><span class="n">1</span>Which locations does it take?</div>
        <table class="grid"><thead><tr><th>Location</th><th>Connectors</th><th>Wires reaching it</th><th>Now in</th></tr></thead><tbody>${locRows}</tbody></table>
        <div class="dim" style="margin-top:4px">A ticked location's connectors go in this harness, and so do the ones added there later. Connectors anywhere else are added on its drawing.</div>${pv.reach}</div>
        <div class="step"><div class="sh"><span class="n">2</span>Its drawing</div>
        <label class="radio"><input type="checkbox" id="nhDraft" ${st.draft ? 'checked' : ''}>Draft it now: a trunk and one branch per connector, lengths to type afterwards</label></div>`
      : `<div class="step"><div class="sh"><span class="n">1</span>Which cabinet?</div><select id="nhCab">${cabs.map(c => `<option ${st.cab === c.tag ? 'selected' : ''}>${c.tag}</option>`).join('')}</select>
        <span class="dim" style="margin-left:8px">${wiresInside(st.cab).length} wires lie wholly inside ${esc(st.cab)}${cabinetHarness(st.cab) ? '; now in ' + esc(htag(cabinetHarness(st.cab))) : ''}</span></div>`}`;
    const taken = !f.tag || S.harnesses.some(h => h.tag === f.tag) || dev(f.tag);
    m.querySelector('.dlgFooter .left').innerHTML = taken ? `<span class="warnline">${f.tag ? esc(f.tag) + ' is already used' : 'A tag is needed'}</span>` : `${esc(f.tag)} gets <b>${pv.ends}</b> connector${pv.ends === 1 ? '' : 's'} and <b>${pv.wires}</b> wire${pv.wires === 1 ? '' : 's'}`;
    m.querySelector('#nhOk').disabled = !!taken;
    m.querySelectorAll('input[name=kind]').forEach(r => r.onchange = () => { st.kind = r.value; st.tag = null; draw(); });
    m.querySelectorAll('[data-loc]').forEach(c => c.onchange = () => { c.checked ? st.locs.add(c.dataset.loc) : st.locs.delete(c.dataset.loc); draw(); });
    m.querySelectorAll('[data-end]').forEach(c => c.onchange = () => { c.checked ? st.ends.add(c.dataset.end) : st.ends.delete(c.dataset.end); draw(); });
    const tg = m.querySelector('#nhTag'); tg.oninput = () => { st.tag = tg.value; }; tg.onchange = draw;
    const nm = m.querySelector('#nhName'); nm.oninput = () => { st.name = nm.value; };
    const pn = m.querySelector('#nhPn'); pn.oninput = () => { st.pn = pn.value; };
    const dr = m.querySelector('#nhDraft'); if (dr) dr.onchange = () => { st.draft = dr.checked; };
    const cb = m.querySelector('#nhCab'); if (cb) cb.onchange = () => { st.cab = cb.value; st.tag = null; draw(); };
  };
  draw();
  m.querySelector('#nhOk').onclick = () => {
    const f = fields(); if (!f.tag || S.harnesses.some(h => h.tag === f.tag)) return;
    const id = cmdNewHarness(f); closeModal(); V.sel = { kind: 'harness', ids: [id] };
    if (opts.after) { opts.after(id); return; }
    if (f.topology) { V.doc = 'topo:' + id; render(); fit(id); render(); } else { V.doc = 'wires'; V.filter = id; render(); }
    const p = progressOf(id);
    toast(f.topology ? `${f.tag} made: ${p.ends} connector${p.ends === 1 ? '' : 's'}, ${p.wires} wires${f.draft && p.nodes ? '; drawing drafted - press L to type the lengths' : ''}` : `${f.tag} made: ${p.wires} wires inside ${f.cabinet}`, true);
  };
}
function locationsDialog() {
  const m = modal(`<div class="dlg small"><div class="dlgHeader"><span class="ms">location_on</span>Default harness of locations</div><div class="dlgBody">
    <p class="dim" style="margin-top:0">A connector of a device in a location takes this harness unless it is set by hand or its cabinet has a harness. It only proposes.</p>
    <table class="grid"><thead><tr><th>Location</th><th>Default harness</th></tr></thead><tbody>${S.locations.map(l => `<tr><td>${esc(l.name)} <span class="dim mono">${l.code}</span></td>
    <td><select data-loc="${l.code}"><option value="">(none)</option>${S.harnesses.map(h => `<option value="${h.id}" ${l.harness === h.id ? 'selected' : ''}>${esc(h.tag)} ${esc(h.name)}</option>`).join('')}</select></td></tr>`).join('')}</tbody></table></div>
    <div class="dlgFooter"><button class="btn primary" data-act="closeModal">Close</button></div></div>`);
  m.querySelectorAll('[data-loc]').forEach(s => s.onchange = () => { cmdLocationDefault(s.dataset.loc, s.value); done(); });
}
function inlineTag() { let i = 20; while (dev('X' + i)) i++; return 'X' + i; }
const HOUSINGS = [{ n: 'Deutsch DT 4-way (DT04-4P / DT06-4S)', c: 4 }, { n: 'Deutsch DT 6-way (DT04-6P / DT06-6S)', c: 6 }, { n: 'Deutsch DT 8-way (DT04-08PA / DT06-08SA)', c: 8 },
  { n: 'TE Superseal 1.5, 10-way', c: 10 }, { n: 'Deutsch DT 12-way (DT04-12PA / DT06-12SA)', c: 12 }];
const freeCavities = d => { const used = new Set(S.wires.flatMap(w => [w.a, w.b]).filter(e => e.dev === d.tag).map(e => e.pin)); const out = []; for (let n = 1; n <= d.inline.cavities; n++) if (!used.has(String(n))) out.push(n); return out; };
function insertInlineDialog(pair, wireSet) {
  const is = issues(); const groups = Object.values(is.between);
  let g = null;
  if (wireSet) g = { pair, wires: wireSet };
  else {
    if (!groups.length) { toast('No wire is between two harnesses.'); return; }
    g = pair ? groups.find(x => x.pair.slice().sort().join() === pair.slice().sort().join()) : null;
    if (!g && V.sel.kind === 'wire') g = groups.find(x => x.wires.some(w => V.sel.ids.includes(w.id)));
    g = g || groups[0];
  }
  const fit = n => (HOUSINGS.find(h => h.c >= n) || HOUSINGS[HOUSINGS.length - 1]);
  const st = { checked: new Set(g.wires.map(w => w.id)), mode: 'new', tag: inlineTag(), housing: fit(g.wires.length), hA: g.pair[0], hB: g.pair[1], existing: null, cav: {} };
  const cab = (harness(g.pair[0]) || {}).cabinet || (harness(g.pair[1]) || {}).cabinet;
  const bulk = cab && S.devices.find(d => d.inline && d.cabinet === cab && freeCavities(d).length >= g.wires.length);
  if (bulk) { st.mode = 'existing'; st.existing = bulk.tag; }
  const existingList = () => S.devices.filter(d => d.inline);
  const draw = () => {
    const wires = g.wires.filter(w => st.checked.has(w.id));
    st.cavities = st.housing.c;
    const target = st.mode === 'new' ? { tag: st.tag, inline: { cavities: st.cavities, M: 'M', F: 'F' } } : st.existing ? dev(st.existing) : null;
    const free = !target ? [] : st.mode === 'new' ? Array.from({ length: st.cavities }, (_, i) => i + 1) : freeCavities(target);
    wires.forEach((w, i) => { if (!st.cav[w.id] || !free.includes(+st.cav[w.id])) st.cav[w.id] = free[i] || ''; });
    const used = wires.map(w => +st.cav[w.id]); const dup = used.filter((c, i) => c && used.indexOf(c) !== i);
    const tagTaken = st.mode === 'new' && (dev(st.tag) || S.harnesses.some(h => h.tag === st.tag));
    const errors = [];
    if (!wires.length) errors.push('Choose at least one wire');
    if (st.mode === 'existing' && !st.existing) errors.push('Choose a connector');
    if (st.mode === 'new' && wires.length > st.cavities) errors.push('The housing has ' + st.cavities + ' cavities for ' + wires.length + ' wires');
    if (dup.length) errors.push('Cavity ' + dup[0] + ' is used twice');
    if (wires.some(w => !st.cav[w.id])) errors.push('Not enough free cavities');
    if (tagTaken) errors.push(st.tag + ' is already a tag');
    const mName = !target ? 'M' : (st.mode === 'new' ? st.tag : st.existing) + '.' + target.inline.M;
    const fName = !target ? 'F' : (st.mode === 'new' ? st.tag : st.existing) + '.' + target.inline.F;
    let existingNote = '';
    if (st.mode === 'existing' && st.existing) {
      const hm = endHarness13(endKey(st.existing, target.inline.M)).h, hf = endHarness13(endKey(st.existing, target.inline.F)).h;
      if (hm === st.hB && hf === st.hA) { const t = st.hA; st.hA = st.hB; st.hB = t; }
      if (hm !== st.hA || hf !== st.hB) existingNote = `<div class="warnline"><span class="ms" style="font-size:15px">info</span>The halves of ${st.existing} are now ${htag(hm)} / ${htag(hf)}; they will be set by hand to ${htag(st.hA)} / ${htag(st.hB)}</div>`;
    }
    const preview = wires.map(w => { const side = sideOfHarness(w, st.hA); const near = side === 'a' ? w.a : w.b, far = side === 'a' ? w.b : w.a; const c = st.cav[w.id];
      return `<tr><td class="mono"><b>${esc(w.num)}</b></td><td class="mono dim">${esc(w.signal || '')}</td><td class="mono">${esc(pinText(near))}</td><td><input type="number" min="1" data-cav="${w.id}" value="${c}" style="width:52px"></td><td class="mono">${hchip(st.hA)}-${esc(w.num)}</td><td class="mono">${hchip(st.hB)}-${esc(w.num)}</td><td class="mono">${esc(pinText(far))}</td></tr>`; }).join('');
    m.querySelector('.dlgBody').innerHTML = `
      <div class="step"><div class="sh"><span class="n">1</span>Wires between ${hchip(g.pair[0])} and ${hchip(g.pair[1])}${bulk && st.mode === 'existing' ? ` <span class="pill prop">${esc(cab)} has bulkhead ${esc(bulk.tag)}: proposed below</span>` : ''}</div>
        <div class="wgrid">${g.wires.map(w => `<label class="radio"><input type="checkbox" data-w="${w.id}" ${st.checked.has(w.id) ? 'checked' : ''}><b class="mono">${esc(w.num)}</b><span class="mono dim">${esc(pinText(w.a))} → ${esc(pinText(w.b))}</span></label>`).join('')}</div>
        ${groups.length > 1 ? `<div class="dim" style="margin-top:4px">Other pairs: ${groups.filter(x => x !== g).map(x => `<span class="link" data-pair="${x.pair.join(',')}">${x.pair.map(htag).join(' ⇄ ')} (${x.wires.length})</span>`).join(' · ')}</div>` : ''}</div>
      <div class="step"><div class="sh"><span class="n">2</span>Connector</div>
        <label class="radio"><input type="radio" name="mode" value="new" ${st.mode === 'new' ? 'checked' : ''}>New inline connector
          <span class="inline-form" style="margin-left:8px"><input id="iTag" value="${esc(st.tag)}" style="width:64px">
          <select id="iHousing">${HOUSINGS.map((h, i) => `<option value="${i}" ${h === st.housing ? 'selected' : ''}>${esc(h.n)}</option>`).join('')}</select>
          <span class="dim">${wires.length} used · ${Math.max(st.cavities - wires.length, 0)} spare</span></span></label>
        <label class="radio"><input type="radio" name="mode" value="existing" ${st.mode === 'existing' ? 'checked' : ''}>Existing
          <select id="iExisting" style="margin-left:8px" ${st.mode === 'existing' ? '' : 'disabled'}><option value="">choose…</option>${existingList().map(d => `<option value="${d.tag}" ${st.existing === d.tag ? 'selected' : ''}>${d.tag} - ${esc(d.desc)} · ${freeCavities(d).length} free</option>`).join('')}</select></label></div>
      <div class="step"><div class="sh"><span class="n">3</span>Halves</div>
        <div class="halves"><div class="half"><b>${esc(mName)}</b> in ${hchip(st.hA)}</div><button class="btn" id="iSwap" title="Swap halves"><span class="ms">swap_horiz</span></button><div class="half"><b>${esc(fName)}</b> in ${hchip(st.hB)}</div></div>${existingNote}</div>
      <div class="step"><div class="sh"><span class="n">4</span>Cavities and the pieces each wire becomes</div>
        <table class="grid"><thead><tr><th>Wire</th><th>Signal</th><th>From</th><th>Cavity</th><th>Piece in ${esc(htag(st.hA))}</th><th>Piece in ${esc(htag(st.hB))}</th><th>To</th></tr></thead><tbody>${preview}</tbody></table>
        <div class="dim" style="margin-top:4px">Each wire becomes two wires with one number (a run). Colour, size and signal are copied; a harness put by hand on the wire is cleared.</div></div>`;
    const ok = m.querySelector('#iOk'); ok.disabled = !!errors.length; m.querySelector('.dlgFooter .left').textContent = errors[0] || `${wires.length} wire(s) → ${wires.length * 2} pieces, one undo step`;
    m.querySelectorAll('[data-w]').forEach(c => c.onchange = () => { c.checked ? st.checked.add(c.dataset.w) : st.checked.delete(c.dataset.w); if (st.housing.c < st.checked.size) st.housing = fit(st.checked.size); draw(); });
    m.querySelectorAll('[data-pair]').forEach(p => p.onclick = () => { closeModal(); insertInlineDialog(p.dataset.pair.split(',')); });
    m.querySelectorAll('input[name=mode]').forEach(r => r.onchange = () => { st.mode = r.value; draw(); });
    const t = m.querySelector('#iTag'); t.onchange = () => { st.tag = t.value.trim(); draw(); };
    const hs = m.querySelector('#iHousing'); hs.onchange = () => { st.housing = HOUSINGS[+hs.value]; draw(); };
    const ex = m.querySelector('#iExisting'); ex.onchange = () => { st.existing = ex.value || null; draw(); };
    m.querySelector('#iSwap').onclick = () => { const x = st.hA; st.hA = st.hB; st.hB = x; draw(); };
    m.querySelectorAll('[data-cav]').forEach(i => i.onchange = () => { st.cav[i.dataset.cav] = i.value; draw(); });
  };
  const m = modal(`<div class="dlg"><div class="dlgHeader"><span class="ms">settings_input_component</span>Insert inline connector</div><div class="dlgBody"></div>
    <div class="dlgFooter"><span class="left"></span><button class="btn" data-act="closeModal">Cancel</button><button class="btn primary" id="iOk">Insert</button></div></div>`);
  draw();
  m.querySelector('#iOk').onclick = () => {
    const wires = g.wires.filter(w => st.checked.has(w.id));
    const ok = cmdInsertInline({ tag: st.mode === 'new' ? st.tag : st.existing, isNew: st.mode === 'new', cavities: st.cavities, housing: st.housing.n, hA: st.hA, hB: st.hB, rows: wires.map(w => ({ wire: w.id, cavity: st.cav[w.id] })) });
    closeModal(); V.sel = { kind: 'end', ids: [(st.mode === 'new' ? st.tag : st.existing) + '.' + (st.mode === 'new' ? 'M' : dev(st.existing).inline.M)] }; done(ok);
  };
}
function removeInlineDialog(tag) {
  const d = dev(tag); const joins = joinsOf(tag);
  const diffs = []; for (const j of joins) if (!j.branch) for (const f of ['color', 'csa']) if (j.m[f] !== j.f[f]) diffs.push({ j, f });
  const branches = joins.filter(j => j.branch);
  const keepF = {};
  const go = () => { const ok = cmdRemoveInline(tag, keepF); closeModal(); V.sel = { kind: null, ids: [] }; if (!ok) toast(`${tag} still has wires (branches): it was not removed`); else done(); };
  if (!diffs.length && !branches.length) { go(); return; }
  const m = modal(`<div class="dlg"><div class="dlgHeader"><span class="ms">link_off</span>${d.isInline ? 'Remove inline connector ' + tag : 'Take wires out of ' + tag}</div><div class="dlgBody">
    ${diffs.length ? `<p style="margin-top:0">The two pieces of these wires differ. Choose what the joined wire keeps:</p>
    <table class="grid"><thead><tr><th>Wire</th><th>Value</th><th>${esc(htag(endHarness(tag + '.' + d.inline.M).h))} side</th><th>${esc(htag(endHarness(tag + '.' + d.inline.F).h))} side</th></tr></thead><tbody>
    ${diffs.map((x, i) => `<tr><td class="mono"><b>${esc(x.j.m.num)}</b></td><td>${x.f === 'csa' ? 'Size mm²' : 'Colour'}</td><td><label><input type="radio" name="d${i}" checked data-k="${x.j.cavity}:${x.f}" value="m"> ${esc(x.j.m[x.f])}</label></td><td><label><input type="radio" name="d${i}" data-k="${x.j.cavity}:${x.f}" value="f"> ${esc(x.j.f[x.f])}</label></td></tr>`).join('')}</tbody></table>` : ''}
    ${branches.length ? `<div class="warnline" style="margin-top:10px"><span class="ms" style="font-size:15px">info</span>Cavit${branches.length > 1 ? 'ies' : 'y'} ${branches.map(b => b.cavity).join(', ')}: wires branch there, they cannot be joined into one wire and stay on ${tag}.</div>` : ''}</div>
    <div class="dlgFooter"><button class="btn" data-act="closeModal">Cancel</button><button class="btn primary" id="rOk">${d.isInline ? 'Remove' : 'Take out'}</button></div></div>`);
  m.querySelectorAll('[data-k]').forEach(r => r.onchange = () => { keepF[r.dataset.k] = r.value === 'f' && r.checked; });
  m.querySelector('#rOk').onclick = go;
}
function cabinetWiringDialog() { V.sel = { kind: 'device', ids: ['A30'] }; render(); toast('Cabinet A30: choose its wiring harness in Properties'); }

// ---------------- events
function setSelection(kind, id, e, list) {
  if (e && (e.ctrlKey || e.metaKey) && V.sel.kind === kind) { const s = new Set(V.sel.ids); s.has(id) ? s.delete(id) : s.add(id); V.sel = { kind, ids: [...s] }; }
  else if (e && e.shiftKey && V.sel.kind === kind && V.anchor && list) { const a = list.indexOf(V.anchor), b = list.indexOf(id); V.sel = { kind, ids: list.slice(Math.min(a, b), Math.max(a, b) + 1) }; return; }
  else V.sel = { kind, ids: [id] };
  V.anchor = id;
}
function selectedEndsOrWires() { return V.sel.kind === 'end' || V.sel.kind === 'wire' ? V.sel : null; }
function applyHarness(h) {
  const s = selectedEndsOrWires(); if (!s) return;
  if (s.kind === 'end') cmdSetEnds(s.ids, h); else cmdSetWires(s.ids, h);
  done();
}
const ACT = {
  newHarness: () => newHarnessDialog(),
  newHarnessFor: el => newHarnessDialog({ locations: [el.dataset.loc] }),
  newCabinetWiring: el => newHarnessDialog({ cabinet: el.dataset.cab }),
  giveLocation: el => { const code = el.dataset.loc, r = el.getBoundingClientRect(); openMenu(r.left, r.bottom + 2, [{ head: locName(code) + ' goes to' }, ...harnessItems(h => { cmdLocationDefault(code, h); done(); }, false).filter((x, i) => S.harnesses[i].topology)]); },
  showUnassigned: () => { V.doc = 'assign'; V.filter = 'unassigned'; render(); },
  showUnassignedWires: () => { V.doc = 'wires'; V.filter = 'unassigned'; render(); },
  draftFor: el => { const id = el.dataset.id; V.doc = 'topo:' + id; V.sel = { kind: 'harness', ids: [id] }; cmdDraft(id); render(); fit(id); render(); toast('Draft made: press L to type the lengths one after the other', true); },
  typeLengthsFor: el => { const id = el.dataset.id; V.doc = 'topo:' + id; render(); fit(id); render(); ACT.stepLengths(); },
  pickHarnessProps: el => { V.sel = { kind: 'harness', ids: [el.dataset.id] }; render(); },
  scenarioMenu: el => { const r = el.getBoundingClientRect(); openMenu(r.left - 120, r.bottom + 4, [{ head: 'Start the mockup again' },
    { icon: 'flag', text: 'From the schematic (no harness yet)', run: () => startScenario('scratch') }, { icon: 'inventory_2', text: 'Finished example (W1, W2, W3, A30-W made)', run: () => startScenario('example') }]); },
  deleteHarness: () => { const h = V.sel.ids[0]; const c = counts(h); const m = modal(`<div class="dlg small"><div class="dlgHeader"><span class="ms">delete</span>Delete harness ${esc(htag(h))}</div><div class="dlgBody">It holds ${c.ends} end(s) and ${c.wires} wire(s). They become unassigned or take the next proposal; nothing else is deleted.</div><div class="dlgFooter"><button class="btn" data-act="closeModal">Cancel</button><button class="btn primary" id="dOk">Delete</button></div></div>`); m.querySelector('#dOk').onclick = () => { cmdDeleteHarness(h); closeModal(); V.sel = { kind: null, ids: [] }; if (!S.harnesses.some(x => x.id === V.filter)) V.filter = 'all'; done(); }; },
  locations: locationsDialog,
  cabinetWiring: cabinetWiringDialog,
  setMenu: (el, e) => { const r = el.getBoundingClientRect(); openMenu(r.left, r.bottom + 2, [{ icon: 'auto_fix', text: 'Use proposal', run: () => applyHarness(null) }, '-', ...harnessItems(applyHarness, true)]); },
  groupToggle: () => { V.group = !V.group; render(); },
  throughGland: el => { const g = issues().walls[el.dataset.key]; cmdSetWires(g.wires.map(w => w.id), g.outside); done(); toast(`${g.wires.length} wire(s) kept whole in ${htag(g.outside)}: they enter ${g.cabinet} through a gland (an entry node on its topology)`, true); },
  throughBulkhead: el => { const g = issues().walls[el.dataset.key]; insertInlineDialog([cabinetHarness(g.cabinet), g.outside], g.wires); },
  useProposal: () => applyHarness(null),
  selectUnassigned: () => { V.filter = 'unassigned'; render(); },
  showIssues: () => { V.doc = 'wires'; V.filter = 'all'; render(); },
  insertInline: el => insertInlineDialog(el.dataset.pair ? el.dataset.pair.split(',') : null),
  removeInline: () => { const d = dev(V.sel.ids[0].split('.')[0]); removeInlineDialog(d.tag); },
  notInM1: () => toast('Split and merge are not in mockup M1'),
  undo: () => { const d = undo(); if (d) toast('Undone: ' + d); render(); },
  pickHarness: el => { const h = harness(el.dataset.id); V.sel = { kind: 'harness', ids: [h.id] }; V.filter = h.id; if (h.topology) { const first = !T.view[h.id]; V.doc = 'topo:' + h.id; render(); if (first) { fit(h.id); render(); } } else { V.doc = 'wires'; render(); } },
  pickDevice: el => { V.sel = { kind: 'device', ids: [el.dataset.id] }; render(); },
  pickWire: el => { V.sel = { kind: 'wire', ids: [el.dataset.id] }; render(); },
  pickEnd: el => { V.sel = { kind: 'end', ids: [el.dataset.id] }; V.doc = 'assign'; render(); },
  doc: el => { const id = el.dataset.id, isTopo = id.startsWith('topo:'), first = isTopo && !T.view[id.slice(5)]; V.doc = id; V.search = ''; if (isTopo) V.sel = { kind: 'harness', ids: [id.slice(5)] }; render(); if (first) { fit(id.slice(5)); render(); } },
  filter: el => { V.filter = el.dataset.id; render(); },
  toggleOthers: () => { V.showOthers = !V.showOthers; render(); },
  closeModal: closeModal,
  wireMenu: (el) => { const w = el.dataset.id; const r = el.getBoundingClientRect(); const wh = wireHarness(S.wires.find(x => x.id === w));
    const items = [{ head: 'Put wire in' }, ...harnessItems(h => { cmdSetWires([w], h); done(); }, true)];
    if (wh.src === 'cross') items.unshift({ icon: 'settings_input_component', text: 'Insert inline connector…', run: () => insertInlineDialog(wh.cross) }, '-');
    openMenu(r.left - 150, r.bottom + 2, items); },
  endMenu: (el) => { const k = el.dataset.id; const r = el.getBoundingClientRect(); openMenu(r.left - 150, r.bottom + 2, harnessItems(h => { cmdSetEnds([k], h); done(); }, true)); },
};
document.addEventListener('click', e => {
  if (!e.target.closest('#menu')) $('#menu').hidden = true;
  const a = e.target.closest('[data-act]');
  if (a && a.tagName !== 'SELECT' && a.tagName !== 'INPUT' && ACT[a.dataset.act]) { ACT[a.dataset.act](a, e); return; }
  const row = e.target.closest('tr[data-row]');
  if (row && !e.target.closest('select')) { setSelection('end', row.dataset.row, e, endRows().map(x => x.k)); render(); return; }
  const wr = e.target.closest('tr[data-wire]');
  if (wr && !e.target.closest('select')) { setSelection('wire', wr.dataset.wire, e, [...document.querySelectorAll('tr[data-wire]')].map(t => t.dataset.wire)); render(); }
});
document.addEventListener('contextmenu', e => {
  const row = e.target.closest('tr[data-row]'); if (!row) return; e.preventDefault();
  if (!(V.sel.kind === 'end' && V.sel.ids.includes(row.dataset.row))) { V.sel = { kind: 'end', ids: [row.dataset.row] }; render(); }
  const n = V.sel.ids.length; const crossAt = V.sel.ids.flatMap(wiresAt).map(wireHarness).find(r => r.src === 'cross');
  const items = [{ head: n + ' end(s) · set harness' }, ...harnessItems(applyHarness, true), '-', { icon: 'auto_fix', text: 'Use proposal', run: () => applyHarness(null) }];
  if (crossAt) items.push({ icon: 'settings_input_component', text: 'Insert inline connector…', run: () => insertInlineDialog(crossAt.cross) });
  const d = dev(V.sel.ids[0].split('.')[0]); if (d.inline) items.push({ icon: 'link_off', text: d.isInline ? 'Remove inline connector ' + d.tag : 'Take wires out of ' + d.tag, run: () => removeInlineDialog(d.tag) });
  openMenu(e.clientX, e.clientY, items);
});
document.addEventListener('change', e => {
  const t = e.target; const act = t.dataset.act;
  if (act === 'cellHarness') { cmdSetEnds([t.dataset.id], t.value || null); done(); }
  else if (act === 'cellWireHarness') { cmdSetWires([t.dataset.id], t.value || null); done(); }
  else if (act === 'multiHarness' && t.value) { cmdSetEnds(V.sel.ids, t.value); done(); }
  else if (act === 'group') { V.group = t.checked; render(); }
  else if (act === 'hfield') { const v = t.type === 'checkbox' ? t.checked : t.value; const ok = cmdUpdateHarness(V.sel.ids[0], { [t.dataset.f]: t.dataset.f === 'cabinet' ? (v || null) : v }); if (!ok) toast('That tag is already used'); done(ok); }
  else if (act === 'wfield') { const ok = cmdUpdateWire(V.sel.ids[0], { [t.dataset.f]: t.value }); if (!ok) toast('Number ' + t.value + ' is already used by another run'); done(ok); }
  else if (act === 'srcLoc') { cmdLocationDefault(t.dataset.loc, t.value || null); done(); }
  else if (act === 'cabHarness') { if (t.value === '__new') { newHarnessDialog({ cabinet: t.dataset.id }); } else { const cur = cabinetHarness(t.dataset.id); if (t.value) cmdUpdateHarness(t.value, { cabinet: t.dataset.id }); else if (cur) cmdUpdateHarness(cur, { cabinet: null }); done(); } }
  else if (act === 'devCabinet') { cmdPutInCabinet([t.dataset.id], t.value || null); done(); }
});
document.addEventListener('input', e => { if (e.target.id === 'search') { V.search = e.target.value; const pos = e.target.selectionStart; render(); const s = $('#search'); s.focus(); s.setSelectionRange(pos, pos); } });
document.addEventListener('keydown', e => {
  if (e.target.closest && e.target.closest('input,select')) return;
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z') { e.preventDefault(); ACT.undo(); }
  else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'y') { e.preventDefault(); const d = redo(); if (d) toast('Redone: ' + d); render(); }
  else if (e.key === 'Escape') { closeModal(); $('#menu').hidden = true; }
});
$('#qUndo').onclick = () => ACT.undo();
$('#qRedo').onclick = () => { const d = redo(); if (d) toast('Redone: ' + d); render(); };
function startScenario(sc) { reset(sc); V.sel = { kind: null, ids: [] }; V.filter = 'all'; V.doc = 'start'; T.view = {}; render(); toast(sc === 'scratch' ? 'The schematic only: no harness is made yet' : 'The harnesses of the example are made; their drawings are empty'); }
$('#reset').onclick = e => ACT.scenarioMenu(e.currentTarget);
render();
