// dcad harness mockup M3 - the harness drawing (topology) of docs/harness/3-areas/topology.md and routing.md, joined to
// M1: the same model, so placing an unassigned connector on W3's drawing puts it in W3, and inserting X20 in M1 puts its
// halves in the "Not placed" lists. Lengths are typed numbers; node positions are only the drawing (D-H05).
'use strict';
const ALLOWANCE = 50, STEP = 5, DRAFT_LEN = 500, BUNDLE_K = 1.25;
const OD = { 0.35: 1.3, 0.5: 1.6, 0.75: 1.9, 1: 2.1, 1.5: 2.4, 2.5: 3.0, 4: 3.7, 6: 4.3, 10: 5.6, 16: 7.0, 25: 8.6, 35: 9.9, 50: 11.8, 70: 14.0 };
const T = { tool: 'select', from: null, hover: null, hi: null, view: {}, lastLen: 800, drag: null };

function topoOf(h) { if (!S.topo[h]) S.topo[h] = { nodes: {}, segs: {} }; if (!S.other[h]) S.other[h] = {}; return S.topo[h]; }
const itemKey = it => it.key;
// a wall wire enters its cabinet through the gland it passes; one entry node per gland (wires with no gland share one)
const entryKey = (w, wall) => 'cab:' + wall + (w.gland ? '/' + w.gland : '');

function wiresOf(h) { return S.wires.filter(w => wireHarness(w).h === h); }
function nodeOfPin(h, w, pin) {
  const r = wireHarness(w);
  if (r.wall && insideOf(pin) === r.wall) return S.other[h][entryKey(w, r.wall)] || null;
  const key = endOf(pin);
  if (takesHarness(key)) { const e = S.ends[key]; return e && e.node && endHarness(key).h === h && topoOf(h).nodes[e.node] ? e.node : null; }
  return S.other[h][key] || null;
}
function placeables(h) {
  topoOf(h);
  const items = [];
  for (const k of connectorEnds()) {
    const r = endHarness(k);
    if (r.h === h) items.push({ type: 'end', key: k, node: (S.ends[k] || {}).node && topoOf(h).nodes[S.ends[k].node] ? S.ends[k].node : null, label: k, sub: dev(k.split('.')[0]).desc + (r.src === 'wires' ? ' · only from its wires' : weakEnd(k) ? ' · inside ' + cabinetOf(k.split('.')[0]) + ', no wiring yet' : '') });
  }
  const others = {}, cabs = {};
  for (const w of wiresOf(h)) {
    const r = wireHarness(w);
    for (const pin of [w.a, w.b]) {
      if (r.wall && insideOf(pin) === r.wall) { const k = entryKey(w, r.wall); cabs[k] = cabs[k] || { cab: r.wall, gland: w.gland, n: 0 }; cabs[k].n++; continue; }
      const k = endOf(pin); if (takesHarness(k)) continue;
      others[k] = (others[k] || 0) + 1;
    }
  }
  for (const [k, n] of Object.entries(others)) { const [d, p] = k.split('.'); items.push({ type: 'other', key: k, node: S.other[h][k] || null, label: k, sub: KIND_TEXT[dev(d).ports[p]] + ' · ' + n + ' wire' + (n > 1 ? 's' : '') }); }
  for (const [k, c] of Object.entries(cabs)) items.push({ type: 'cab', cab: c.cab, key: k, node: S.other[h][k] || null, label: c.cab + (c.gland ? ' · ' + c.gland : ''), sub: (c.gland ? 'gland' : 'cabinet entry') + ' · ' + c.n + ' wire' + (c.n > 1 ? 's' : '') });
  return items;
}
// an end the draft leaves alone: in h only through its wires, or inside a cabinet that has no wiring harness yet
function weakEnd(k) { const r = endHarness(k), [d, p] = k.split('.'), c = cabinetOf(d); return r.src === 'wires' || (c && !cabinetHarness(c) && (dev(d).side || {})[p] !== 'outside' && r.src !== 'hand'); }
function unassignedConnectors() { return connectorEnds().filter(k => !endHarness(k).h); }

function shortest(h, from, to) {
  const t = topoOf(h); if (!from || !to) return null; if (from === to) return [];
  const dist = { [from]: 0 }, prev = {}, seen = new Set();
  while (true) {
    let u = null; for (const n of Object.keys(dist)) if (!seen.has(n) && (u === null || dist[n] < dist[u])) u = n;
    if (u === null) return null; if (u === to) break; seen.add(u);
    for (const s of Object.values(t.segs).sort((a, b) => a.id.localeCompare(b.id))) {
      const v = s.a === u ? s.b : s.b === u ? s.a : null; if (!v || seen.has(v)) continue;
      const d = dist[u] + s.len; if (dist[v] === undefined || d < dist[v]) { dist[v] = d; prev[v] = s.id; }
    }
  }
  const path = []; let n = to; while (n !== from) { const s = t.segs[prev[n]]; path.unshift(s.id); n = s.a === n ? s.b : s.a; } return path;
}
function routes(h) {
  const t = topoOf(h); const out = [];
  for (const w of wiresOf(h)) {
    const na = nodeOfPin(h, w, w.a), nb = nodeOfPin(h, w, w.b);
    let why = null; const missing = [];
    if (!na) missing.push(nameOfPin(w, w.a)); if (!nb) missing.push(nameOfPin(w, w.b));
    const path = missing.length ? null : shortest(h, na, nb);
    if (missing.length) why = missing.join(', ') + ' not placed'; else if (!path) why = 'the drawing is not connected';
    const len = path ? path.reduce((n, id) => n + t.segs[id].len, 0) : null;
    const check = path ? path.some(id => t.segs[id].check) : false;
    out.push({ w, path, why, len, cut: len === null ? null : Math.ceil((len + 2 * ALLOWANCE) / STEP) * STEP, check });
  }
  return out;
}
function nameOfPin(w, pin) { const r = wireHarness(w); return r.wall && insideOf(pin) === r.wall ? r.wall + (w.gland ? ' ' + w.gland : ' (entry)') : endOf(pin); }
function bundles(h, rs) {
  const b = {}; for (const r of rs) if (r.path) for (const id of r.path) { (b[id] = b[id] || { n: 0, sq: 0, wires: [] }); b[id].n++; b[id].sq += Math.pow(OD[r.w.csa] || 2, 2); b[id].wires.push(r.w); }
  for (const x of Object.values(b)) x.d = Math.round(BUNDLE_K * Math.sqrt(x.sq) * 10) / 10; return b;
}

function newNode(h, p, kind) { const id = 'n' + S.nextNode++; topoOf(h).nodes[id] = { id, x: Math.round(p.x), y: Math.round(p.y), kind: kind || 'branch' }; return id; }
function segLenSplit(s, t) { const a = Math.max(STEP, Math.round(s.len * t / STEP) * STEP); const first = Math.min(a, s.len - STEP); return [first, s.len - first]; }
function splitSeg(h, segId, p) {
  const t = topoOf(h), s = t.segs[segId], A = t.nodes[s.a], B = t.nodes[s.b];
  const dx = B.x - A.x, dy = B.y - A.y, tt = Math.max(0.1, Math.min(0.9, ((p.x - A.x) * dx + (p.y - A.y) * dy) / (dx * dx + dy * dy || 1)));
  const n = newNode(h, { x: A.x + dx * tt, y: A.y + dy * tt });
  const [l1, l2] = segLenSplit(s, tt);
  const s2 = { id: 's' + S.nextNode++, a: n, b: s.b, len: l2, check: s.check };
  s.b = n; s.len = l1; t.segs[s2.id] = s2; return n;
}
function resolvePoint(h, pt) { if (pt.node) return pt.node; if (pt.seg) return splitSeg(h, pt.seg, pt.p); return newNode(h, pt.p); }
function cmdAddSegment(h, from, to, len) {
  let last = null;
  run(`Add segment ${len} mm`, () => { const a = resolvePoint(h, from), b = resolvePoint(h, to); if (a === b) return false; const id = 's' + S.nextNode++; topoOf(h).segs[id] = { id, a, b, len }; last = b; });
  return last;
}
function cmdPlace(h, item, pt) {
  return run(`Place ${item.label} on ${htag(h)}`, () => {
    const n = resolvePoint(h, pt);
    if (item.type === 'end') { S.ends[item.key] = Object.assign({}, S.ends[item.key], { node: n }); if (endHarness13(item.key).h !== h || (S.ends[item.key].hand && S.ends[item.key].hand !== h)) S.ends[item.key].hand = h; }
    else S.other[h][itemKey(item)] = n;
    const node = topoOf(h).nodes[n]; if (node.kind === 'branch') node.kind = item.type === 'cab' ? 'entry' : 'end';
  });
}
function cmdUnplace(h, item) { return run(`Take ${item.label} off the drawing`, () => { if (item.type === 'end') S.ends[item.key].node = null; else delete S.other[h][itemKey(item)]; }); }
function cmdMoveNode(h, id, p) { return run('Move node', () => { const n = topoOf(h).nodes[id]; n.x = Math.round(p.x); n.y = Math.round(p.y); }); }
function cmdLength(h, id, len) { return run(`Length ${len} mm`, () => { const s = topoOf(h).segs[id]; if (!(len > 0)) return false; s.len = len; s.check = false; }); }
function cmdRemove(h, sel) {
  return run('Remove from the drawing', () => {
    const t = topoOf(h);
    for (const id of sel.segs || []) delete t.segs[id];
    for (const id of sel.nodes || []) { delete t.nodes[id]; for (const s of Object.values(t.segs)) if (s.a === id || s.b === id) delete t.segs[s.id];
      for (const k of Object.keys(S.ends)) if (S.ends[k].node === id) S.ends[k].node = null;
      for (const k of Object.keys(S.other[h])) if (S.other[h][k] === id) delete S.other[h][k]; }
  });
}
function cmdDraft(h) { return run(`Draft drawing of ${htag(h)}`, () => draftBody(h)); }
// a trunk that starts at the cabinet wall, if any, and one branch per item not placed, devices in tag order
function draftBody(h) {
  {
    const rank = i => i.type === 'cab' ? 0 : i.type === 'end' ? 1 : 2;
    // an end that is in h only because of its wires (derived-data §2 step 4) is left in Not placed: it moves as soon as its
    // location or cabinet gets a harness, so the draft neither places it nor fixes it by hand
    const items = placeables(h).filter(i => !i.node && !(i.type === 'end' && weakEnd(i.key))).sort((a, b) => rank(a) - rank(b) || a.label.localeCompare(b.label, undefined, { numeric: true })); if (!items.length) return false;
    const t = topoOf(h); const hasAny = Object.keys(t.nodes).length;
    if (hasAny) return draftOnto(h, items);
    const y0 = hasAny ? Math.max(...Object.values(t.nodes).map(n => n.y)) + 260 : 300;
    const per = 2, count = Math.ceil(items.length / per); let prev = null;
    for (let i = 0; i < count; i++) {
      const b = newNode(h, { x: 140 + i * 200, y: y0 });
      if (prev) { const id = 's' + S.nextNode++; t.segs[id] = { id, a: prev, b, len: DRAFT_LEN, check: true }; }
      prev = b;
      items.slice(i * per, i * per + per).forEach((it, j) => {
        const n = newNode(h, { x: 140 + i * 200 + 70, y: y0 + (j ? 120 : -120) }, it.type === 'cab' ? 'entry' : 'end');
        const id = 's' + S.nextNode++; t.segs[id] = { id, a: b, b: n, len: DRAFT_LEN, check: true };
        if (it.type === 'end') S.ends[it.key] = Object.assign({}, S.ends[it.key], { node: n });
        else S.other[h][itemKey(it)] = n;
      });
    }
  }
}

// a drawing that has bundles already: each new end becomes a branch of it, from the node next to the cabinet entry (else the
// node with most bundles), in the direction farthest from the bundles already there; the engineer turns or moves it after
function draftOnto(h, items) {
  const t = topoOf(h), deg = n => Object.values(t.segs).filter(s => s.a === n || s.b === n).length;
  const entry = Object.values(t.nodes).find(n => n.kind === 'entry');
  let anchor = entry ? neighbours(h, entry.id)[0] : null;
  if (!anchor) anchor = Object.values(t.nodes).sort((a, b) => deg(b.id) - deg(a.id))[0].id;
  const A = t.nodes[anchor];
  for (const it of items) {
    const used = neighbours(h, anchor).map(m => Math.atan2(t.nodes[m].y - A.y, t.nodes[m].x - A.x));
    let best = 0, bestGap = -1;
    for (let k = 0; k < 24; k++) { const a = k * Math.PI / 12; const gap = Math.min(...used.map(u => Math.abs(Math.atan2(Math.sin(a - u), Math.cos(a - u)))), 9); if (gap > bestGap) { bestGap = gap; best = a; } }
    const n = newNode(h, { x: A.x + Math.cos(best) * 160, y: A.y + Math.sin(best) * 160 }, it.type === 'cab' ? 'entry' : 'end');
    const id = 's' + S.nextNode++; t.segs[id] = { id, a: anchor, b: n, len: DRAFT_LEN, check: true };
    if (it.type === 'end') S.ends[it.key] = Object.assign({}, S.ends[it.key], { node: n }); else S.other[h][itemKey(it)] = n;
  }
}
// ---- is the harness one piece, and where do its wires stop outside it (owner 2026-12-24: a harness of Engine bay +
// Cabin showed S2, S3 with no wire: their wires stop at X10.OUT, which was in no harness)
function looseEnds(h) {
  const out = {};
  for (const w of wiresOf(h)) for (const pin of [w.a, w.b]) { const k = endOf(pin); if (!takesHarness(k)) continue; const r = endHarness(k); if (r.h === h) continue;
    (out[k] = out[k] || { key: k, h: r.h, wires: [] }).wires.push(w.num); }
  return Object.values(out);
}
function piecesOf(h) {
  const parent = {}, find = x => { if (parent[x] === undefined) parent[x] = x; return parent[x] === x ? x : (parent[x] = find(parent[x])); };
  const keyOf = (w, pin) => { const r = wireHarness(w); return r.wall && insideOf(pin) === r.wall ? entryKey(w, r.wall) : endOf(pin); };
  for (const w of wiresOf(h)) parent[find(keyOf(w, w.a))] = find(keyOf(w, w.b));
  for (const d of S.devices.filter(x => x.inline)) { const m = endKey(d.tag, d.inline.M), f = endKey(d.tag, d.inline.F); if (parent[m] !== undefined && parent[f] !== undefined && endHarness(m).h === h && endHarness(f).h === h) parent[find(m)] = find(f); }
  const groups = {}; for (const k of Object.keys(parent)) (groups[find(k)] = groups[find(k)] || []).push(k);
  return Object.values(groups).map(keys => [...new Set(keys.map(k => k.startsWith('cab:') ? 'main box ' + (k.split('/')[1] || 'entry') : groupName(groupOf(k))))]);
}
function reachHtml(h, loose, pieces, picked) {
  let html = '';
  if (pieces.length > 1) html += `<div class="reach warn"><span class="ms">call_split</span><div><b>${esc(htag(h))} would be ${pieces.length} separate pieces</b> that share no wire: ${pieces.map((p, i) => `<b>${i + 1}</b> ${p.map(esc).join(', ')}`).join(' · ')}. A harness is one piece the shop builds: make one harness per piece, or take in the place that joins them.</div></div>`;
  if (picked && picked.size) html += `<div class="reach ok"><span class="ms">link</span><div><b>Taken in by hand:</b> ${[...picked].map(k => `<label class="radio" style="display:inline-flex;height:auto;margin-right:10px"><input type="checkbox" data-end="${esc(k)}" checked><b class="mono">${esc(k)}</b></label>`).join('')}</div></div>`;
  if (loose.length) html += `<div class="reach"><span class="ms">link_off</span><div><b>Its wires stop at connectors that are not in it</b>, so they cannot be drawn yet:<ul>${loose.map(l => { const d = dev(l.key.split('.')[0]); const [, p] = l.key.split('.');
    return `<li>${picked ? `<label class="radio" style="display:inline-flex;height:auto"><input type="checkbox" data-end="${esc(l.key)}" ${picked.has(l.key) ? 'checked' : ''}>take it in</label> ` : ''}<b class="mono">${esc(l.key)}</b> ${esc(d.desc)}${(d.side || {})[p] ? ' (' + d.side[p] + ' half)' : ''} · ${esc(groupName(groupOf(l.key)))} · ${l.h ? 'in ' + esc(htag(l.h)) : 'in no harness'} · wire${l.wires.length > 1 ? 's' : ''} ${l.wires.map(esc).join(', ')}</li>`; }).join('')}</ul>Take them in (their place, or <i>take it in</i>), or make the harness they belong to: the wires then go with it.</div></div>`;
  return html;
}
// ---- how far a harness is, step by step (the step bar of its drawing and the cards of the Start page)
function progressOf(h) {
  const x = harness(h), is = issues();
  const ends = connectorEnds().filter(k => endHarness(k).h === h), wires = wiresOf(h);
  const between = Object.values(is.between).filter(g => g.pair.includes(h));
  const walls = Object.values(is.walls).filter(g => g.outside && (g.outside === h || cabinetHarness(g.cabinet) === h));
  const p = { ends: ends.length, wires: wires.length, between, walls, nIssues: between.concat(walls).reduce((n, g) => n + g.wires.length, 0) };
  if (!x.topology) return p;
  const t = topoOf(h), items = placeables(h), rs = routes(h);
  return Object.assign(p, { items: items.length, notPlaced: items.filter(i => !i.node).length, nodes: Object.keys(t.nodes).length,
    segs: Object.keys(t.segs).length, toType: Object.values(t.segs).filter(s => s.check).length, noPath: rs.filter(r => !r.path).length, routed: rs.filter(r => r.path).length });
}
function stepBar(h) {
  const p = progressOf(h);
  const st = (ok, n) => ok ? 'done' : n ? 'todo' : 'wait';
  const steps = [
    { act: 'stepEnds', state: p.items ? 'done' : 'todo', n: 1, label: 'Ends', val: p.items ? p.ends + ' connectors · ' + (p.items - p.ends) + ' other' : 'none yet', tip: 'Connectors of this harness: give it locations, or add connectors from the list on the left' },
    { act: 'stepPlace', state: !p.items ? 'wait' : st(!p.notPlaced, p.notPlaced), n: 2, label: 'On the drawing', val: p.items ? (p.items - p.notPlaced) + ' / ' + p.items : '-', tip: p.notPlaced ? 'Draft places the rest; or drag them from Not placed' : 'Every end is on the drawing' },
    { act: 'stepLengths', state: !p.segs ? 'wait' : st(!p.toType, p.toType), n: 3, label: 'Lengths', val: !p.segs ? '-' : p.toType ? p.toType + ' to type' : 'all typed', tip: 'Click to type the lengths still from the draft, one after the other (L)' },
    { act: 'stepRouted', state: !p.wires ? 'wait' : st(!p.noPath, p.noPath), n: 4, label: 'Wires routed', val: p.wires ? p.routed + ' / ' + p.wires : '-', tip: 'A wire is routed when both its ends are on the drawing and joined by bundles' },
    { act: 'stepIssues', state: st(!p.nIssues, p.nIssues), n: 5, label: 'Other harnesses', val: p.nIssues ? p.nIssues + (p.nIssues > 1 ? ' wires' : ' wire') + ' to fix' : 'none', tip: 'Wires between this harness and another, or through a cabinet wall: fix them in the list on the left' },
  ];
  return `<div class="tsteps">${steps.map(x => `<button class="tstep ${x.state}" data-act="${x.act}" title="${esc(x.tip)}"><span class="n">${x.state === 'done' ? '<span class="ms">check</span>' : x.n}</span><span><span class="l">${x.label}</span><b>${esc(x.val)}</b></span></button>`).join('<span class="ms tarrow">chevron_right</span>')}</div>`;
}

// ================= view =================
const ICON = { end: 'power', other: 'radio_button_checked', cab: 'shelves' };
function viewOf(h) { if (!T.view[h]) T.view[h] = { x: 0, y: 60, s: 1 }; return T.view[h]; }
function topoDoc(h) {
  const t = topoOf(h), items = placeables(h), rs = routes(h), b = bundles(h, rs);
  const notPlaced = items.filter(i => !i.node), un = unassignedConnectors();
  const noPath = rs.filter(r => !r.path).length;
  const itemRow = (it, extra) => `<div class="titem" draggable="true" data-item='${esc(JSON.stringify({ type: it.type, key: it.key, cab: it.cab, label: it.label }))}' title="Drag onto the drawing: onto a node, onto a segment (splits it), or onto empty space">
      <span class="ms">${ICON[it.type]}</span><span><b class="mono">${esc(it.label)}</b><br><span class="dim">${esc(it.sub)}</span></span>${extra || ''}<span class="ms grip">drag_indicator</span></div>`;
  const hiW = T.hi;
  const wireRows = rs.sort((a, b2) => (!!a.path - !!b2.path) || parseInt(a.w.num) - parseInt(b2.w.num)).map(r => `<div class="twire ${hiW === r.w.id ? 'on' : ''} ${r.path ? '' : 'bad'}" data-act="hiWire" data-id="${r.w.id}" title="${esc(pinText(r.w.a))} → ${esc(pinText(r.w.b))}">
      <b class="mono">${esc(r.w.num)}</b><span class="mono dim">${esc(nameOfPin(r.w, r.w.a))} → ${esc(nameOfPin(r.w, r.w.b))}</span>
      <span class="tlen ${r.check ? 'check' : ''}">${r.path ? (r.cut + ' mm') : '<span class="ms" style="font-size:14px">error</span>'}</span>
      ${r.path ? '' : `<div class="why">${esc(r.why)}</div>`}</div>`).join('');
  $('#docbody').innerHTML = `<div class="topo">
    <div class="tside">
      <div class="tsh"><span class="ms">input</span>Not placed <b>${notPlaced.length}</b></div>
      ${notPlaced.map(it => itemRow(it)).join('') || `<div class="tempty">Every end of ${esc(htag(h))} is on the drawing.</div>`}
      ${addConnectors(h, un, itemRow)}
      ${harnessIssues(h)}
      <div class="tsh"><span class="ms">timeline</span>Wires <b>${rs.length}</b>${noPath ? `<span class="pill none" style="margin-left:auto">${noPath} without a path</span>` : rs.length ? '<span class="pill ok" style="margin-left:auto">all routed</span>' : ''}</div>
      <div class="twires">${wireRows || '<div class="tempty">No wire is in this harness yet.</div>'}</div>
      <div class="tfoot">Cut length = path + 2 × ${ALLOWANCE} mm, rounded up to ${STEP} mm. <span class="check">Orange</span>: uses a draft length.</div>
    </div>
    <div class="tmain">${stepBar(h)}
    <div class="tcanvas" id="tcanvas">
      <div class="ttools">
        <button class="tbtn ${T.tool === 'select' ? 'on' : ''}" data-act="tool" data-id="select" title="Select and move (V)"><span class="ms">arrow_selector_tool</span></button>
        <button class="tbtn ${T.tool === 'segment' ? 'on' : ''}" data-act="tool" data-id="segment" title="Draw segments (S): click, click, type the length, Enter. Click a segment to branch off it"><span class="ms">polyline</span></button>
        <span class="tsep"></span>
        <button class="tbtn wide" data-act="draft" title="dcad lays a trunk and one branch per end that is not placed"><span class="ms">auto_awesome</span>Draft</button>
        <button class="tbtn" data-act="fit" title="Zoom to fit (F)"><span class="ms">fit_screen</span></button>
        <span class="tsep"></span>
        <button class="tbtn ${T.dims !== false ? 'on2' : ''}" data-act="toggleDims" title="Show lengths as dimensions"><span class="ms">straighten</span></button>
        <button class="tbtn ${T.info !== false ? 'on2' : ''}" data-act="toggleInfo" title="Show bundle diameter and wire count"><span class="ms">donut_large</span></button>
        <button class="tbtn ${T.tables !== false ? 'on2' : ''}" data-act="toggleTables" title="Show the connector tables at the ends (drag a table by its title)"><span class="ms">table_chart</span></button>
        <span class="tsep"></span>
        <button class="tbtn" data-act="turn" data-deg="-15" title="Turn the selected branch 15° to the left (Shift+R)" ${V.sel.kind === 'node' || V.sel.kind === 'seg' ? '' : 'disabled'}><span class="ms">rotate_left</span></button>
        <button class="tbtn" data-act="turn" data-deg="15" title="Turn the selected branch 15° to the right (R)" ${V.sel.kind === 'node' || V.sel.kind === 'seg' ? '' : 'disabled'}><span class="ms">rotate_right</span></button>
        <button class="tbtn" data-act="removeSel" title="Remove the selection (Del)" ${V.sel.kind === 'node' || V.sel.kind === 'seg' ? '' : 'disabled'}><span class="ms">delete</span></button>
      </div>
      <div class="thint">${hintText(h)}</div>
      <svg id="tsvg"></svg>
      ${emptyCard(h, notPlaced.length)}
      <input id="lenInput" class="leninput" hidden>
    </div></div></div>`;
  drawSvg(h, rs, b);
}
// connectors in no harness, grouped as they are found on the schematic; + puts one in this harness (not placed yet),
// "Add all" gives this harness the location (its default harness), drag places one at once
// a connector is wired to h when one of its wires reaches an end of h (a connector, stud or ground point h holds)
function wiredTo(h, k) {
  // what h holds: its connectors, and the studs / ground points / splices its wires end on (a wall wire's inside end is its gland)
  const at = new Set(connectorEnds().filter(x => endHarness(x).h === h)), loose = new Set();
  for (const w of wiresOf(h)) { const r = wireHarness(w); for (const pin of [w.a, w.b]) { if (r.wall && insideOf(pin) === r.wall) continue; const e = endOf(pin); (takesHarness(e) ? loose : at).add(e); } }
  if (loose.has(k)) return true; // h's own wires stop at it
  return wiresAt(k).some(w => { if (wireHarness(w).wall) return false; const o = endOf(w.a) === k ? endOf(w.b) : endOf(w.a); return at.has(o); });
}
// connectors in no harness: first those wired to h (they belong with it), then the others by place, folded - adding one of
// those would make a separate piece of h (owner 2026-12-24: "tại sao E1.X1 cũng add được vào W1")
function addConnectors(h, un, itemRow) {
  if (!un.length) return '';
  const row = (k, far) => itemRow({ type: 'end', key: k, label: k, sub: dev(k.split('.')[0]).desc + (far ? ' · no wire to ' + htag(h) : '') }, `<button class="iconbtn addone" data-act="addEnd" data-id="${esc(k)}" title="Put ${esc(k)} in ${esc(htag(h))}"><span class="ms">add</span></button>`);
  const near = un.filter(k => wiredTo(h, k)), far = un.filter(k => !near.includes(k));
  let html = `<div class="tsh" id="addHead"><span class="ms">add_circle</span>Add connectors <b>${un.length}</b></div>`;
  html += near.length ? `<div class="tempty">Wired to ${esc(htag(h))}, in no harness yet: <b>+</b> puts one in, dragging places it at once.</div>` + near.map(k => row(k, false)).join('')
    : `<div class="tempty">No connector in no harness is wired to ${esc(htag(h))}.</div>`;
  if (!far.length) return html;
  html += `<div class="tgrp"><button class="tgt" data-act="toggleGroup" data-g="far"><span class="ms">${T.openGroups && T.openGroups.far ? 'expand_more' : 'chevron_right'}</span>Not wired to ${esc(htag(h))} · ${far.length}</button></div>`;
  if (!(T.openGroups && T.openGroups.far)) return html;
  html += `<div class="tempty">These share no wire with ${esc(htag(h))}: put in, one would be a separate piece of it. Usually they go in the harness of their own place.</div>`;
  const groups = {}; for (const k of far) (groups[groupOf(k)] = groups[groupOf(k)] || []).push(k);
  for (const [g, keys] of Object.entries(groups)) {
    const isLoc = g.startsWith('loc:') && g !== 'loc:-';
    const btn = isLoc ? `<button class="link" data-act="newHarnessFor" data-loc="${esc(g.slice(4))}">New harness for ${esc(groupName(g))}…</button>`
      : g.startsWith('cab:') ? `<button class="link" data-act="newCabinetWiring" data-cab="${esc(g.slice(4))}">Cabinet wiring…</button>` : '';
    html += `<div class="tgrp"><span>${esc(groupName(g))} · ${keys.length}</span>${btn}</div>` + keys.map(k => row(k, true)).join('');
  }
  return html;
}
function harnessIssues(h) {
  const p = progressOf(h), loose = looseEnds(h);
  let html = loose.length ? `<div class="tsh"><span class="ms" style="color:var(--warn)">link_off</span>Wires stop outside ${esc(htag(h))} <b>${loose.length}</b></div>` + loose.map(l => `<div class="tiss warn"><div><b class="mono">${esc(l.key)}</b> · ${esc(groupName(groupOf(l.key)))} · ${l.h ? 'in ' + esc(htag(l.h)) : 'in no harness'}</div><div class="dim">wires ${l.wires.map(esc).join(', ')}</div>${l.h ? '' : `<button class="btn" data-act="addEnd" data-id="${esc(l.key)}">Put ${esc(l.key)} in ${esc(htag(h))}</button>`}</div>`).join('') : '';
  const pcs = piecesOf(h);
  if (pcs.length > 1) html = `<div class="tsh"><span class="ms" style="color:var(--err)">call_split</span>${esc(htag(h))} is ${pcs.length} pieces</div><div class="tiss err">${pcs.map((x, i) => `<div><b>${i + 1}</b> ${x.map(esc).join(', ')}</div>`).join('')}<div class="dim" style="font-family:var(--font)">They share no wire. A harness is one piece: move the odd connectors to their own harness (Properties or the Assignment table).</div></div>` + html;
  if (!p.nIssues) return html;
  html += `<div class="tsh" id="issueHead"><span class="ms" style="color:var(--err)">call_split</span>Wires to other harnesses <b>${p.nIssues}</b></div>`;
  for (const g of p.between) { const other = g.pair.find(x => x !== h);
    html += `<div class="tiss err"><div><b>${g.wires.length}</b> wire${g.wires.length > 1 ? 's' : ''} between ${hchip(h)} and ${hchip(other)}</div><div class="dim">${g.wires.map(w => esc(w.num)).join(', ')}</div>
      <button class="btn primary" data-act="insertInline" data-pair="${g.pair.join(',')}"><span class="ms">settings_input_component</span>Insert inline connector…</button></div>`; }
  for (const g of p.walls) { const key = g.cabinet + '|' + (g.outside || ''); const canBulk = cabinetHarness(g.cabinet);
    html += `<div class="tiss warn"><div><b>${g.wires.length}</b> wire${g.wires.length > 1 ? 's' : ''} through the wall of ${esc(g.cabinet)}</div><div class="dim">${g.wires.map(w => esc(w.num)).join(', ')}</div>
      <div class="row">${canBulk ? `<button class="btn primary" data-act="throughBulkhead" data-key="${esc(key)}"><span class="ms">settings_input_component</span>Through a bulkhead…</button>` : ''}<button class="btn" data-act="throughGland" data-key="${esc(key)}">Through a gland</button></div></div>`; }
  return html;
}
function emptyCard(h, notPlaced) {
  if (Object.keys(topoOf(h).nodes).length) return '';
  const x = harness(h);
  if (!notPlaced) return `<div class="tcard"><div class="tct">${swatch(h)} ${esc(x.tag)} · ${esc(x.name)}</div><p>No connector is in ${esc(x.tag)} yet.</p>
    <p class="dim">Add connectors from the list on the left (<b>+</b>, or <b>Add all</b> for a location), or drag one onto the drawing.</p></div>`;
  return `<div class="tcard"><div class="tct">${swatch(h)} ${esc(x.tag)} · ${esc(x.name)}</div><p><b>${notPlaced}</b> connectors and ends to lay out.</p>
    <div class="row"><button class="btn primary" data-act="draft"><span class="ms">auto_awesome</span>Draft the drawing</button><button class="btn" data-act="tool" data-id="segment"><span class="ms">polyline</span>Draw bundles myself (S)</button></div>
    <p class="dim">Draft lays a trunk and one branch per end, 500 mm each, in orange until you type the real length.</p></div>`;
}
function hintText(h) {
  const t = topoOf(h);
  if (T.tool === 'segment') return T.from ? 'Click the next point (a node, a segment to branch, or empty space) · Esc to stop' : 'Click where the segment starts: a node, a segment (branches off it), or empty space';
  if (!Object.keys(t.nodes).length) return 'Empty drawing: press <b>Draft</b>, or draw segments with <span class="ms" style="font-size:14px">polyline</span> (S), then drag the ends from <b>Not placed</b>';
  const toCheck = Object.values(t.segs).filter(s => s.check).length;
  if (toCheck) return `<b>${toCheck}</b> length${toCheck > 1 ? 's' : ''} still from the draft: click one, type, Enter goes to the next`;
  return 'Drag a node to turn its branch (15° steps, Alt = free) · Shift+drag moves the whole branch · R turns it · double-click a bundle to bend it · click a length to change it';
}
function drawSvg(h, rs, b) {
  const svg = $('#tsvg'), box = $('#tcanvas'); if (!svg) return;
  const t = topoOf(h), v = viewOf(h), W = box.clientWidth, H = box.clientHeight;
  svg.setAttribute('viewBox', `${v.x} ${v.y} ${W / v.s} ${H / v.s}`);
  const hiSegs = new Set(); const hiWires = T.hi ? [T.hi] : V.sel.kind === 'end' ? V.sel.ids.flatMap(wiresAt).map(w => w.id) : [];
  for (const r of rs) if (hiWires.includes(r.w.id) && r.path) r.path.forEach(id => hiSegs.add(id));
  const selSeg = V.sel.kind === 'seg' ? V.sel.ids : [], selNode = V.sel.kind === 'node' ? V.sel.ids : [];
  const segsAt = id => Object.values(t.segs).filter(s => s.a === id || s.b === id);
  const widthOf = id => { const bd = b[id]; return bd ? Math.max(5, Math.min(14, 3 + bd.d * 0.9)) : 5; };
  let under = '', bundlesG = '', over = '', dims = '', marks = '', tables = ''; const taken = [];
  // bundles
  for (const s of Object.values(t.segs)) {
    const A0 = t.nodes[s.a], B0 = t.nodes[s.b]; if (!A0 || !B0) continue;
    const pts = segPoints(t, s), P = `points="${pts.map(p => p.x + ',' + p.y).join(' ')}"`;
    const w = widthOf(s.id);
    if (selSeg.includes(s.id)) under += `<polyline ${P} class="selglow" stroke-width="${w + 10}"/>`;
    bundlesG += `<polyline ${P} class="bundle" stroke-width="${w}"/><polyline ${P} class="bundle-core" stroke-width="${Math.max(1.5, w * 0.35)}"/>`;
    if (hiSegs.has(s.id)) over += `<polyline ${P} class="hipath"/>`;
    over += `<polyline ${P} class="seghit" data-seg="${s.id}" stroke-width="${w + 14}"/>`;
    if (selSeg.includes(s.id)) (s.bends || []).forEach((q, i) => { over += `<rect class="bendh" data-bend="${s.id}:${i}" x="${q.x - 5}" y="${q.y - 5}" width="10" height="10"/>`; });
    // the dimension goes along the longest straight piece of the bundle
    let best = 0, bl = -1; for (let i = 0; i < pts.length - 1; i++) { const d = Math.hypot(pts[i + 1].x - pts[i].x, pts[i + 1].y - pts[i].y); if (d > bl) { bl = d; best = i; } }
    const A = pts[best], B = pts[best + 1];
    // dimension line, parallel to the bundle, on the upper / left side
    const len = Math.hypot(B.x - A.x, B.y - A.y) || 1, ux = (B.x - A.x) / len, uy = (B.y - A.y) / len;
    let nx = -uy, ny = ux; if (ny > 0 || (Math.abs(ny) < 1e-6 && nx > 0)) { nx = -nx; ny = -ny; }
    const off = w / 2 + 20, inset = Math.min(10, len / 6);
    const a1 = { x: A.x + ux * inset + nx * off, y: A.y + uy * inset + ny * off }, b1 = { x: B.x - ux * inset + nx * off, y: B.y - uy * inset + ny * off };
    let ang = Math.atan2(uy, ux) * 180 / Math.PI; if (ang > 90) ang -= 180; if (ang < -90) ang += 180;
    const mx = (a1.x + b1.x) / 2, my = (a1.y + b1.y) / 2, txt = String(s.len) + (s.check ? ' ?' : '');
    const tw = txt.length * 7.6 + 8;
    if (T.dims !== false) dims += `<g class="dim ${s.check ? 'check' : ''}">
      ${pts.length === 2 ? `<line x1="${A.x + ux * inset + nx * (w / 2 + 4)}" y1="${A.y + uy * inset + ny * (w / 2 + 4)}" x2="${a1.x + nx * 5}" y2="${a1.y + ny * 5}" class="ext"/>
      <line x1="${B.x - ux * inset + nx * (w / 2 + 4)}" y1="${B.y - uy * inset + ny * (w / 2 + 4)}" x2="${b1.x + nx * 5}" y2="${b1.y + ny * 5}" class="ext"/>
      <line x1="${a1.x}" y1="${a1.y}" x2="${b1.x}" y2="${b1.y}" marker-start="url(#arr)" marker-end="url(#arr)"/>` : ''}
      <g data-seglabel="${s.id}" transform="translate(${mx},${my}) rotate(${ang})" class="dimtext"><rect x="${-tw / 2}" y="-8" width="${tw}" height="16" rx="2"/><text y="4">${txt}</text></g></g>`;
    const bd = b[s.id];
    if (bd && T.info !== false) { const ix = (A.x + B.x) / 2 - nx * (w / 2 + 11), iy = (A.y + B.y) / 2 - ny * (w / 2 + 11); dims += `<text class="binfo" transform="translate(${ix},${iy}) rotate(${ang})" y="3">Ø${bd.d} · ${bd.n}</text>`; }
  }
  // nodes and what sits on them
  const placedAt = {};
  for (const it of placeables(h)) if (it.node) (placedAt[it.node] = placedAt[it.node] || []).push(it);
  for (const n of Object.values(t.nodes)) {
    const ss = segsAt(n.id); let dx = 0, dy = 0;
    for (const s of ss) { const o = t.nodes[s.a === n.id ? s.b : s.a]; if (o) { const l = Math.hypot(o.x - n.x, o.y - n.y) || 1; dx += (o.x - n.x) / l; dy += (o.y - n.y) / l; } }
    const l = Math.hypot(dx, dy); let ox = l ? -dx / l : 1, oy = l ? -dy / l : 0;
    const items = placedAt[n.id] || [], sel = selNode.includes(n.id);
    if (ss.length >= 3 && !items.length) marks += `<circle class="breakout" cx="${n.x}" cy="${n.y}" r="${Math.max(4, widthOf(ss[0].id) / 2 + 1.5)}"/>`;
    if (!items.length && ss.length <= 1) marks += `<circle class="openend" cx="${n.x}" cy="${n.y}" r="6"/>`;
    if (sel) marks += `<circle class="nodesel" cx="${n.x}" cy="${n.y}" r="11"/>`;
    items.forEach((it, i) => {
      const isSel = V.sel.kind === 'end' && V.sel.ids.includes(it.key);
      const data = `data-placed='${esc(JSON.stringify({ type: it.type, key: it.key, cab: it.cab, label: it.label }))}'`;
      const inline = it.type === 'end' && ss.length >= 2;
      // stack several items at one end side by side, across the bundle
      const px = -oy, py = ox, k = (i - (items.length - 1) / 2) * 34;
      const cx = n.x + px * k, cy = n.y + py * k;
      const angDeg = Math.atan2(oy, ox) * 180 / Math.PI;
      if (inline) {
        const s0 = ss[0], o = t.nodes[s0.a === n.id ? s0.b : s0.a]; const ba = Math.atan2(o.y - n.y, o.x - n.x) * 180 / Math.PI;
        marks += `<g class="conn inline ${isSel ? 'sel' : ''}" ${data} transform="translate(${n.x},${n.y}) rotate(${ba})">
          <rect x="-13" y="-12" width="12" height="24" rx="2" class="half m"/><rect x="1" y="-12" width="12" height="24" rx="2" class="half f"/></g>
          <text class="ctag" x="${n.x}" y="${n.y + 40}" text-anchor="middle" ${data}>${esc(it.label)}</text>`;
        if (T.tables !== false) tables += tableSvg(h, it, { x: n.x, y: n.y + 40 }, 0, 1, { x: n.x, y: n.y + 44 }, taken);
        return;
      }
      const lx = cx + ox * (it.type === 'end' ? 56 : 30), ly = cy + oy * (it.type === 'end' ? 40 : 26);
      const anchor = ox > 0.35 ? 'start' : ox < -0.35 ? 'end' : 'middle';
      const ty = oy > 0.35 ? ly + 10 : oy < -0.35 ? ly - 14 : ly - 3;
      const sub = it.type === 'end' ? dev(it.key.split('.')[0]).desc : it.sub.split(' · ')[0];
      if (it.type === 'end') {
        marks += `<g class="conn ${isSel ? 'sel' : ''}" ${data} transform="translate(${cx},${cy}) rotate(${angDeg})">
          <line x1="0" y1="0" x2="6" y2="0" class="tail"/><rect x="6" y="-12" width="30" height="24" rx="3" class="body"/>
          <rect x="15" y="-16" width="10" height="4" rx="1" class="latch"/><rect x="36" y="-12" width="4" height="24" class="face"/>
          <line x1="12" y1="-5" x2="30" y2="-5" class="rib"/><line x1="12" y1="0" x2="30" y2="0" class="rib"/><line x1="12" y1="5" x2="30" y2="5" class="rib"/></g>`;
      } else if (it.type === 'cab') {
        marks += `<g class="wall" ${data} transform="translate(${cx},${cy}) rotate(${angDeg})">
          <rect x="-7" y="-9" width="10" height="18" rx="2" class="gland"/><line x1="6" y1="-30" x2="6" y2="30" class="wallline"/>
          ${[-24, -14, -4, 6, 16].map(y => `<line x1="6" y1="${y}" x2="14" y2="${y + 8}" class="hatch"/>`).join('')}</g>`;
      } else {
        marks += `<g class="ring ${isSel ? 'sel' : ''}" ${data} transform="translate(${cx},${cy}) rotate(${angDeg})">
          <line x1="0" y1="0" x2="10" y2="0" class="tail"/><circle cx="19" cy="0" r="9" class="ringo"/><circle cx="19" cy="0" r="3.5" class="ringi"/></g>`;
      }
      marks += `<g class="clabel" ${data}><text class="ctag" x="${lx}" y="${ty}" text-anchor="${anchor}">${esc(it.label)}</text><text class="csub" x="${lx}" y="${ty + 13}" text-anchor="${anchor}">${esc(sub)}</text></g>`;
      if (it.type === 'end' && T.tables !== false) tables += tableSvg(h, it, { x: cx, y: cy }, ox, oy, { x: lx, y: ty + 4 }, taken);
    });
    over += `<circle class="nodehit" data-node="${n.id}" cx="${n.x}" cy="${n.y}" r="9"/>`;
  }
  if (T.tool === 'segment' && T.from && T.mouse) { const p = pointOf(h, T.from); if (p) over += `<line class="preview" x1="${p.x}" y1="${p.y}" x2="${T.mouse.x}" y2="${T.mouse.y}"/>`; }
  svg.innerHTML = `<defs>
    <pattern id="dots" width="20" height="20" patternUnits="userSpaceOnUse"><circle cx="1" cy="1" r="1" fill="#dfe4ea"/></pattern>
    <marker id="arr" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0,1.5 L10,5 L0,8.5 z" fill="#4a5563"/></marker>
    <linearGradient id="cg" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#f4f6f8"/><stop offset="1" stop-color="#cfd5dc"/></linearGradient></defs>
    <rect class="bg" x="${v.x - 5000}" y="${v.y - 5000}" width="20000" height="20000" fill="url(#dots)"/>
    <g id="content">${under}${bundlesG}${dims}${marks}${tables}${over}</g>`;
  svg.classList.toggle('drawing', T.tool === 'segment');
}
function pointOf(h, pt) { const t = topoOf(h); if (pt.node) return t.nodes[pt.node]; return pt.p; }
function svgPoint(e) { const svg = $('#tsvg'); const p = svg.createSVGPoint(); p.x = e.clientX; p.y = e.clientY; return p.matrixTransform(svg.getScreenCTM().inverse()); }
function targetAt(e) {
  const el = document.elementFromPoint(e.clientX, e.clientY);
  const p = svgPoint(e);
  if (el && el.dataset && el.dataset.node) return { node: el.dataset.node, p };
  const pl = el && el.closest && el.closest('[data-placed]'); if (pl) { const h = curH(); const it = JSON.parse(pl.dataset.placed); const n = it.type === 'end' ? S.ends[it.key].node : S.other[h][itemKey(it)]; return { node: n, p }; }
  if (el && el.dataset && el.dataset.seg) return { seg: el.dataset.seg, p };
  return { p };
}
const curH = () => V.ws !== 'schematic' && V.doc.startsWith('topo:') ? V.doc.slice(5) : null;

function askLength(h, at, value, onOk) {
  const inp = $('#lenInput'), box = $('#tcanvas').getBoundingClientRect();
  inp.hidden = false; inp.value = value; inp.style.left = (at.clientX - box.left - 40) + 'px'; inp.style.top = (at.clientY - box.top - 14) + 'px';
  inp.focus(); inp.select();
  inp.onkeydown = e => { if (e.key === 'Enter') { const n = Math.round(+inp.value); if (n > 0) { inp.hidden = true; onOk(n); } } else if (e.key === 'Escape') { inp.hidden = true; e.stopPropagation(); } };
  inp.onblur = () => { inp.hidden = true; };
}
function midClient(h, a, b) {
  const pa = pointOf(h, a), pb = pointOf(h, b), svg = $('#tsvg'); const m = svg.getScreenCTM();
  const x = (pa.x + pb.x) / 2, y = (pa.y + pb.y) / 2; return { clientX: m.a * x + m.e, clientY: m.d * y + m.f };
}
function fit(h) {
  const t = topoOf(h), ns = Object.values(t.nodes), box = $('#tcanvas'); if (!ns.length || !box) return;
  let minx = Math.min(...ns.map(n => n.x)) - 120, maxx = Math.max(...ns.map(n => n.x)) + 120, miny = Math.min(...ns.map(n => n.y)) - 90, maxy = Math.max(...ns.map(n => n.y)) + 90;
  const c = $('#content'); if (c && curH() === h) { const bb = c.getBBox(); if (bb.width) { minx = Math.min(minx, bb.x - 20); maxx = Math.max(maxx, bb.x + bb.width + 20); miny = Math.min(miny, bb.y - 20); maxy = Math.max(maxy, bb.y + bb.height + 20); } }
  const s = Math.min(box.clientWidth / (maxx - minx), box.clientHeight / (maxy - miny), 1.6);
  T.view[h] = { s, x: minx - (box.clientWidth / s - (maxx - minx)) / 2, y: miny - (box.clientHeight / s - (maxy - miny)) / 2 };
}

// ---- canvas events
document.addEventListener('pointerdown', e => {
  const h = curH(); if (!h || !e.target.closest('#tsvg') || e.button !== 0) return;
  if (T.tool === 'segment') return;
  const before = JSON.stringify(topoOf(h)), start = svgPoint(e), d = e.target.dataset || {};
  if (d.bend) { const [sid, i] = d.bend.split(':'); T.drag = { kind: 'bend', seg: sid, i: +i, before, start, moved: false }; return; }
  if (d.table) { const t = topoOf(h); t.tables = t.tables || {}; const g = e.target.closest('.ctable'); const m = /translate\(([-\d.]+),([-\d.]+)\)/.exec(g.getAttribute('transform')); T.drag = { kind: 'table', key: d.table, ox: +m[1], oy: +m[2], before, start, moved: false }; return; }
  if (d.node) { const br = branchAt(h, d.node); T.drag = { kind: 'node', id: d.node, shift: e.shiftKey, pivot: br.pivot, nodes: e.shiftKey ? br.nodes : new Set([d.node]), before, start, moved: false }; return; }
  if (e.target.classList.contains('bg')) T.drag = { kind: 'pan', sx: e.clientX, sy: e.clientY, v: Object.assign({}, viewOf(h)), moved: false };
});
document.addEventListener('pointermove', e => {
  const h = curH(); if (!h) return;
  if (T.tool === 'segment' && T.from && e.target.closest && e.target.closest('#tsvg')) { T.mouse = svgPoint(e); const rs = routes(h); drawSvg(h, rs, bundles(h, rs)); return; }
  const D = T.drag; if (!D) return;
  if (D.kind === 'pan') { const v = viewOf(h); v.x = D.v.x - (e.clientX - D.sx) / v.s; v.y = D.v.y - (e.clientY - D.sy) / v.s; D.moved = true; }
  else {
    const p = svgPoint(e); S.topo[h] = JSON.parse(D.before); const t = topoOf(h); D.moved = true;
    let dx = p.x - D.start.x, dy = p.y - D.start.y;
    if (D.kind === 'node') {
      const n = t.nodes[D.id];
      if (D.pivot && !e.altKey) { // the branch turns in steps of 15° around where it hangs, its drawn length kept
        const P = t.nodes[D.pivot], tx = n.x + dx - P.x, ty = n.y + dy - P.y, r = Math.hypot(tx, ty);
        const a = Math.round(Math.atan2(ty, tx) / (Math.PI / 12)) * (Math.PI / 12);
        dx = Math.round(P.x + r * Math.cos(a)) - n.x; dy = Math.round(P.y + r * Math.sin(a)) - n.y;
      }
      moveNodes(h, D.nodes, Math.round(dx), Math.round(dy));
    } else if (D.kind === 'bend') { const q = t.segs[D.seg].bends[D.i]; q.x = Math.round(q.x + dx); q.y = Math.round(q.y + dy); }
    else if (D.kind === 'table') { t.tables[D.key] = { x: Math.round(D.ox + dx), y: Math.round(D.oy + dy) }; }
  }
  const rs = routes(h); drawSvg(h, rs, bundles(h, rs));
});
document.addEventListener('pointerup', e => {
  const h = curH(); const D = T.drag; T.drag = null; if (!h || !D) return;
  if (D.moved) T.justDragged = true;
  if (D.kind === 'pan' || !D.moved) return;
  commitTopo(h, D.before, D.kind === 'node' ? (D.shift ? 'Move branch' : 'Move node') : D.kind === 'bend' ? 'Move bend' : 'Move table');
  render();
});
document.addEventListener('click', e => {
  const h = curH(); if (!h || !e.target.closest('#tsvg')) return;
  if (T.justDragged) { T.justDragged = false; return; }
  e.stopPropagation();
  if (T.tool === 'segment') {
    const pt = targetAt(e);
    if (!T.from) { T.from = pt; T.mouse = pt.p; render(); return; }
    const from = T.from;
    askLength(h, midClient(h, from, pt), T.lastLen, len => { T.lastLen = len; const last = cmdAddSegment(h, from, pt, len); T.from = last ? { node: last } : null; render(); });
    return;
  }
  const pl = e.target.closest('[data-placed]');
  if (pl) { const it = JSON.parse(pl.dataset.placed); T.hi = null; if (it.type === 'end') V.sel = { kind: 'end', ids: [it.key] }; else { const n = S.other[h][itemKey(it)]; V.sel = { kind: 'node', ids: [n], item: it }; } render(); return; }
  if (e.target.dataset.node) { V.sel = { kind: 'node', ids: [e.target.dataset.node] }; T.hi = null; render(); return; }
  const lab = e.target.closest('[data-seglabel]');
  if (lab) { editLength(h, lab.dataset.seglabel); return; }
  const sid = e.target.dataset.seg;
  if (sid) { V.sel = { kind: 'seg', ids: [sid] }; T.hi = null; render(); return; }
  V.sel = { kind: null, ids: [] }; T.hi = null; render();
}, true);
document.addEventListener('dblclick', e => {
  const h = curH(); if (!h || !e.target.closest || !e.target.closest('#tsvg') || T.tool !== 'select') return;
  const d = e.target.dataset || {};
  if (d.bend) { const [sid, i] = d.bend.split(':'); run('Remove bend', () => { topoOf(h).segs[sid].bends.splice(+i, 1); }); render(); return; }
  if (d.seg) { const p = svgPoint(e); run('Add bend', () => { const t = topoOf(h), sg = t.segs[d.seg]; sg.bends = sg.bends || []; const i = nearestSpan(segPoints(t, sg), p); sg.bends.splice(i, 0, { x: Math.round(p.x), y: Math.round(p.y) }); }); V.sel = { kind: 'seg', ids: [d.seg] }; render(); toast('Bend added: drag it; double-click it to remove. The length does not change', true); }
});
// One click on a length types it; Enter goes on to the next length still to check (a draft is filled in from the keyboard).
function editLength(h, id) {
  const lab = document.querySelector(`[data-seglabel="${id}"]`); if (!lab) return;
  V.sel = { kind: 'seg', ids: [id] }; const rect = lab.getBoundingClientRect();
  const s = topoOf(h).segs[id];
  askLength(h, { clientX: rect.left + 30, clientY: rect.top + 8 }, s.len, n => {
    cmdLength(h, id, n); render();
    const next = Object.values(topoOf(h).segs).filter(x => x.check).sort((a, b) => a.id.localeCompare(b.id))[0];
    if (next) editLength(h, next.id); else toast('Every length is typed');
  });
}
document.addEventListener('wheel', e => {
  const h = curH(); if (!h || !e.target.closest('#tsvg')) return; e.preventDefault();
  const v = viewOf(h), p = svgPoint(e), f = e.deltaY < 0 ? 1.15 : 1 / 1.15; const s = Math.max(0.3, Math.min(3, v.s * f));
  v.x = p.x - (p.x - v.x) * v.s / s; v.y = p.y - (p.y - v.y) * v.s / s; v.s = s; const rs = routes(h); drawSvg(h, rs, bundles(h, rs));
}, { passive: false });
document.addEventListener('dragstart', e => { const it = e.target.closest && e.target.closest('[data-item]'); if (!it) return; T.dragItem = JSON.parse(it.dataset.item); e.dataTransfer.setData('text/plain', T.dragItem.label); e.dataTransfer.effectAllowed = 'move'; });
document.addEventListener('dragover', e => { if (T.dragItem && e.target.closest && e.target.closest('#tsvg')) { e.preventDefault(); const el = document.elementFromPoint(e.clientX, e.clientY); document.querySelectorAll('.droptarget').forEach(x => x.classList.remove('droptarget')); if (el && (el.dataset.node || el.dataset.seg)) el.classList.add('droptarget'); } });
document.addEventListener('drop', e => {
  const h = curH(); if (!h || !T.dragItem || !e.target.closest('#tsvg')) return; e.preventDefault();
  const it = T.dragItem; T.dragItem = null; const pt = targetAt(e);
  const wasUnassigned = it.type === 'end' && !endHarness(it.key).h;
  cmdPlace(h, it, pt); if (it.type === 'end') V.sel = { kind: 'end', ids: [it.key] };
  const farDrop = it.type === 'end' && piecesOf(h).length > 1;
  render(); toast(farDrop ? `${it.label} is in ${htag(h)} now, but shares no wire with the rest: a separate piece` : wasUnassigned ? `${it.label} is now in ${htag(h)} (placed on its drawing)` : pt.node || pt.seg ? `${it.label} placed` : `${it.label} placed on a new node: join it with a segment (S)`, true);
});
document.addEventListener('keydown', e => {
  const h = curH(); if (!h || (e.target.closest && e.target.closest('input,select'))) return;
  if (e.key === 's' || e.key === 'S') { T.tool = 'segment'; T.from = null; render(); }
  else if (e.key === 'v' || e.key === 'V') { T.tool = 'select'; T.from = null; render(); }
  else if (e.key === 'f' || e.key === 'F') { fit(h); render(); }
  else if (e.key === 'r' || e.key === 'R') turnSelected(e.shiftKey ? -15 : 15);
  else if (e.key === 'l' || e.key === 'L') ACT.stepLengths();
  else if (e.key === 'Escape') { if (T.from) T.from = null; else T.tool = 'select'; render(); }
  else if (e.key === 'Delete' && (V.sel.kind === 'node' || V.sel.kind === 'seg')) { cmdRemove(h, V.sel.kind === 'node' ? { nodes: V.sel.ids } : { segs: V.sel.ids }); V.sel = { kind: null, ids: [] }; render(); }
});
Object.assign(ACT, {
  tool: el => { T.tool = el.dataset.id; T.from = null; render(); },
  draft: () => { const h = curH(); if (cmdDraft(h)) { render(); fit(h); render(); toast('Draft made: lengths are 500 mm and orange until typed. Press L (or step 3) to type them one after the other', true); } else toast('Every end is already on the drawing'); },
  fit: () => { render(); fit(curH()); render(); },
  toggleDims: () => { T.dims = T.dims === false; render(); },
  toggleInfo: () => { T.info = T.info === false; render(); },
  toggleTables: () => { T.tables = T.tables === false; render(); },
  turn: el => turnSelected(+el.dataset.deg),
  removeSel: () => { const h = curH(); cmdRemove(h, V.sel.kind === 'node' ? { nodes: V.sel.ids } : { segs: V.sel.ids }); V.sel = { kind: null, ids: [] }; render(); },
  hiWire: el => { T.hi = T.hi === el.dataset.id ? null : el.dataset.id; V.sel = T.hi ? { kind: 'wire', ids: [T.hi] } : { kind: null, ids: [] }; render(); },
  openDrawing: el => { V.doc = 'topo:' + el.dataset.id; V.sel = { kind: 'harness', ids: [el.dataset.id] }; render(); setTimeout(() => { fit(el.dataset.id); render(); }); },
  unplace: el => { const h = curH(); const it = JSON.parse(el.dataset.item); cmdUnplace(h, it); render(); },
  toggleGroup: el => { T.openGroups = T.openGroups || {}; T.openGroups[el.dataset.g] = !T.openGroups[el.dataset.g]; render(); },
  addEnd: el => { const h = curH(), k = el.dataset.id, far = !wiredTo(h, k); cmdSetEnds([k], h); done(); if (far) toast(`${k} is in ${htag(h)}, but shares no wire with it: it is a separate piece. Undo if it belongs to another harness`, true); },
  addGroup: el => { const h = curH(), code = el.dataset.g.slice(4); cmdLocationDefault(code, h); render(); toast(`${locName(code)} now goes to ${htag(h)}: its connectors are in Not placed`, true); },
  stepEnds: () => { const a = $('#addHead'); if (a) { a.scrollIntoView({ block: 'start' }); flash(a); } else toast(`${progressOf(curH()).ends} connectors are in ${htag(curH())}; none is left in no harness`); },
  stepPlace: () => { const h = curH(), p = progressOf(h);
    if (!p.notPlaced) { toast('Every end is on the drawing'); return; }
    if (!p.nodes || p.notPlaced > 3) { ACT.draft(); return; }
    const first = document.querySelector('.titem'); if (first) flash(first);
    toast(`Drag ${placeables(h).filter(i => !i.node).map(i => i.label).join(', ')} onto a node or onto a bundle (an inline connector goes into the bundle); or press Draft to hang it on as a branch`); },
  stepLengths: () => { const h = curH(); if (!h) return; const next = Object.values(topoOf(h).segs).filter(x => x.check).sort((a, b) => a.id.localeCompare(b.id))[0]; if (next) editLength(h, next.id); else toast('No draft length is left'); },
  stepRouted: () => { const r = routes(curH()).find(x => !x.path); if (r) { T.hi = null; toast(`Wire ${r.w.num}: ${r.why}`); } else toast('Every wire of this harness has a path'); },
  stepIssues: () => { const a = $('#issueHead'); if (a) { a.scrollIntoView({ block: 'start' }); flash(a); } else toast('No wire goes to another harness'); },
});
function flash(el) { el.classList.add('flash'); setTimeout(() => el.classList.remove('flash'), 900); }
function topoProps(h) {
  const t = topoOf(h), rs = routes(h), b = bundles(h, rs);
  if (V.sel.kind === 'seg') {
    const s = t.segs[V.sel.ids[0]]; if (!s) return '<div class="empty">-</div>'; const bd = b[s.id];
    return `<h3><span class="ms">polyline</span>Segment</h3>
      ${field('Length mm', `<input data-act="segLen" value="${s.len}">`, s.check ? 'Draft length: type the real one' : 'The real length; the drawing is not to scale')}
      ${field('Bundle', bd ? `Ø ${bd.d} mm · ${bd.n} wire(s)` : '<span class="dim">no wire yet</span>')}
      <div class="psec">Wires on it · ${bd ? bd.n : 0}</div><ul class="plist">${(bd ? bd.wires : []).map(w => `<li><span class="mono link" data-act="hiWire" data-id="${w.id}">${esc(w.num)}</span><span class="mono dim">${esc(pinText(w.a))} → ${esc(pinText(w.b))}</span><span class="dim">${w.csa} mm²</span></li>`).join('')}</ul>`;
  }
  if (V.sel.kind === 'node') {
    const n = t.nodes[V.sel.ids[0]]; if (!n) return '<div class="empty">-</div>';
    const on = placeables(h).filter(i => i.node === n.id);
    return `<h3><span class="ms">radio_button_unchecked</span>Node</h3>${field('Kind', on.length ? (on[0].type === 'cab' ? 'Cabinet entry' : 'End') : Object.values(t.segs).filter(s => s.a === n.id || s.b === n.id).length > 2 ? 'Breakout' : 'Branch')}
      ${on.length ? `<div class="psec">On this node</div><ul class="plist">${on.map(i => `<li><b class="mono">${esc(i.label)}</b><span class="dim">${esc(i.sub)}</span><button class="link" data-act="unplace" data-item='${esc(JSON.stringify({ type: i.type, key: i.key, cab: i.cab, label: i.label }))}'>take off</button></li>`).join('')}</ul>` : ''}
      ${on.some(i => i.type === 'cab') ? field('Part', '<select><option>Gland M25 (13-18 mm)</option><option>Gland M32</option><option>Grommet</option></select>', 'Proposed from the bundle (CB-06)') : ''}`;
  }
  return null;
}
document.addEventListener('change', e => {
  const h = curH(); if (!h || e.target.dataset.act !== 'segLen') return;
  cmdLength(h, V.sel.ids[0], Math.round(+e.target.value)); render();
});

// ================= shape editing and connector tables (owner 2026-12-24: change the shape, the branch directions, tables at the ends)
const WIRE_RGB = { RD: '#d62828', BN: '#7f4f24', BK: '#1b1b1b', WH: '#ffffff', YE: '#f2c94c', GN: '#2b9348', BU: '#1d4ed8', GY: '#8d99ae', OG: '#f77f00', VT: '#7b2cbf', PK: '#f4a6c6' };
function neighbours(h, n) { const t = topoOf(h); return Object.values(t.segs).filter(s => s.a === n || s.b === n).map(s => s.a === n ? s.b : s.a); }
function sideOf(h, n, cut) { const seen = new Set([n]), q = [n]; while (q.length) { const u = q.pop(); for (const m of neighbours(h, u)) { if (u === n && m === cut) continue; if (!seen.has(m)) { seen.add(m); q.push(m); } } } return seen; }
// the branch hanging at node n: n and everything beyond it, seen from the larger rest of the drawing; pivot = where it hangs
function branchAt(h, n) {
  const ns = neighbours(h, n); if (!ns.length) return { nodes: new Set([n]), pivot: null };
  let parent = ns[0], best = -1; for (const m of ns) { const sz = sideOf(h, m, n).size; if (sz > best) { best = sz; parent = m; } }
  return { nodes: sideOf(h, n, parent), pivot: parent };
}
function moveNodes(h, nodes, dx, dy) {
  const t = topoOf(h);
  for (const id of nodes) { const n = t.nodes[id]; n.x += dx; n.y += dy; }
  for (const s of Object.values(t.segs)) if (nodes.has(s.a) && nodes.has(s.b) && s.bends) s.bends.forEach(p => { p.x += dx; p.y += dy; });
}
function rotateNodes(h, nodes, pivot, deg) {
  const t = topoOf(h), P = t.nodes[pivot], c = Math.cos(deg * Math.PI / 180), s = Math.sin(deg * Math.PI / 180);
  const rot = p => { const x = p.x - P.x, y = p.y - P.y; p.x = Math.round(P.x + x * c - y * s); p.y = Math.round(P.y + x * s + y * c); };
  for (const id of nodes) rot(t.nodes[id]);
  for (const sg of Object.values(t.segs)) if (sg.bends && (nodes.has(sg.a) || nodes.has(sg.b))) sg.bends.forEach(rot);
  const tb = t.tables || {}; for (const k of Object.keys(tb)) { const e = S.ends[k]; if (e && nodes.has(e.node)) rot(tb[k]); }
}
function cmdRotateBranch(h, n, deg) {
  return run(`Turn branch ${deg > 0 ? '+' : ''}${deg}°`, () => { const br = branchAt(h, n); if (!br.pivot) return false; rotateNodes(h, br.nodes, br.pivot, deg); });
}
function commitTopo(h, before, description) { const after = JSON.stringify(S.topo[h]); S.topo[h] = JSON.parse(before); if (after !== before) run(description, () => { S.topo[h] = JSON.parse(after); }); }
function segPoints(t, s) { return [t.nodes[s.a], ...(s.bends || []), t.nodes[s.b]]; }
function nearestSpan(pts, p) { let best = 0, bd = Infinity; for (let i = 0; i < pts.length - 1; i++) { const a = pts[i], b = pts[i + 1], dx = b.x - a.x, dy = b.y - a.y, L = dx * dx + dy * dy || 1; const tt = Math.max(0, Math.min(1, ((p.x - a.x) * dx + (p.y - a.y) * dy) / L)); const d = Math.hypot(a.x + dx * tt - p.x, a.y + dy * tt - p.y); if (d < bd) { bd = d; best = i; } } return best; }

// the rows of a connector table: one per wire at this end
function tableRows(it) {
  const [d, p] = it.key.split('.');
  return S.wires.filter(w => [w.a, w.b].some(e => e.dev === d && e.port === p)).map(w => {
    const here = w.a.dev === d && w.a.port === p ? w.a : w.b, far = here === w.a ? w.b : w.a;
    return { cav: here.pin, num: w.num, color: w.color, csa: w.csa, to: pinText(far) };
  }).sort((a, b) => (parseInt(a.cav) || 0) - (parseInt(b.cav) || 0) || String(a.cav).localeCompare(String(b.cav)));
}
function tableSvg(h, it, node, ox, oy, labelAt, taken) {
  const rows = tableRows(it); if (!rows.length) return '';
  const t = topoOf(h); t.tables = t.tables || {};
  const W = 214, RH = 14, Hh = 18 + rows.length * RH;
  let pos = t.tables[it.key];
  if (!pos) { // not moved by hand: put it beyond the label, then step outward until it overlaps no other table
    pos = { x: Math.round(node.x + ox * 120 - (ox < -0.35 ? W : ox > 0.35 ? 0 : W / 2)), y: Math.round(node.y + oy * 90 - (oy < -0.35 ? Hh : oy > 0.35 ? 0 : Hh / 2)) };
    const sx = Math.abs(oy) >= Math.abs(ox) ? 0 : Math.sign(ox) * 12, sy = Math.abs(oy) >= Math.abs(ox) ? Math.sign(oy || 1) * 12 : 0;
    const hit = () => taken.some(r => pos.x < r.x + r.w + 8 && pos.x + W + 8 > r.x && pos.y < r.y + r.h + 8 && pos.y + Hh + 8 > r.y);
    for (let i = 0; i < 60 && hit(); i++) { pos.x += sx; pos.y += sy; }
  }
  taken.push({ x: pos.x, y: pos.y, w: W, h: Hh });
  const cx = Math.max(pos.x, Math.min(labelAt.x, pos.x + W)), cy = Math.max(pos.y, Math.min(labelAt.y, pos.y + Hh));
  const cols = [0, 28, 66, 110, 140];
  let g = `<line class="tleader" x1="${labelAt.x}" y1="${labelAt.y}" x2="${cx}" y2="${cy}"/>
    <g class="ctable" transform="translate(${pos.x},${pos.y})"><rect width="${W}" height="${Hh}" class="tbox"/>
    <rect width="${W}" height="18" class="thead" data-table="${esc(it.key)}"/><text x="6" y="13" class="tht" data-table="${esc(it.key)}">${esc(it.label)}</text>
    <text x="${W - 6}" y="13" class="ths" text-anchor="end" data-table="${esc(it.key)}">${rows.length} wire${rows.length > 1 ? 's' : ''}</text>`;
  rows.forEach((r, i) => {
    const y = 18 + i * RH + 10.5;
    g += `<text x="${cols[0] + 6}" y="${y}" class="tc b">${esc(r.cav)}</text><text x="${cols[1] + 4}" y="${y}" class="tc">${esc(r.num)}</text>
      <rect x="${cols[2] + 4}" y="${y - 8}" width="9" height="9" rx="1.5" fill="${WIRE_RGB[r.color.split('/')[0]] || '#ccc'}" stroke="#8a94a3" stroke-width=".6"/>
      <text x="${cols[2] + 16}" y="${y}" class="tc">${esc(r.color)}</text><text x="${cols[3] + 4}" y="${y}" class="tc">${r.csa}</text><text x="${cols[4] + 4}" y="${y}" class="tc dimtc">${esc(r.to)}</text>`;
    if (i) g += `<line x1="0" y1="${18 + i * RH}" x2="${W}" y2="${18 + i * RH}" class="trow"/>`;
  });
  return g + '</g>';
}

function turnSelected(deg) {
  const h = curH(); if (!h) return; let n = null;
  if (V.sel.kind === 'node') n = V.sel.ids[0];
  else if (V.sel.kind === 'seg') { const sg = topoOf(h).segs[V.sel.ids[0]]; if (!sg) return; n = sideOf(h, sg.b, sg.a).size <= sideOf(h, sg.a, sg.b).size ? sg.b : sg.a; }
  else if (V.sel.kind === 'end') { const e = S.ends[V.sel.ids[0]]; n = e && e.node; }
  if (!n) { toast('Select a node or a segment of the branch to turn'); return; }
  if (cmdRotateBranch(h, n, deg)) render();
}
