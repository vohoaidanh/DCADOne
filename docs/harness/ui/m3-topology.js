// dcad harness mockup M3 - the harness drawing (topology) of docs/harness/3-areas/topology.md and routing.md, joined to
// M1: the same model, so placing an unassigned connector on W3's drawing puts it in W3, and inserting X20 in M1 puts its
// halves in the "Not placed" lists. Lengths are typed numbers; node positions are only the drawing (D-H05).
'use strict';
const ALLOWANCE = 50, STEP = 5, DRAFT_LEN = 500, BUNDLE_K = 1.25;
const OD = { 0.35: 1.3, 0.5: 1.6, 0.75: 1.9, 1: 2.1, 1.5: 2.4, 2.5: 3.0, 4: 3.7, 6: 4.3, 10: 5.6, 16: 7.0, 25: 8.6, 35: 9.9, 50: 11.8, 70: 14.0 };
const T = { tool: 'select', from: null, hover: null, hi: null, view: {}, lastLen: 800, drag: null };

function topoOf(h) { if (!S.topo[h]) S.topo[h] = { nodes: {}, segs: {} }; if (!S.other[h]) S.other[h] = {}; return S.topo[h]; }
const itemKey = it => it.type === 'cab' ? 'cab:' + it.cab : it.key;

function wiresOf(h) { return S.wires.filter(w => wireHarness(w).h === h); }
function nodeOfPin(h, w, pin) {
  const r = wireHarness(w);
  if (r.wall && insideOf(pin) === r.wall) return S.other[h]['cab:' + r.wall] || null;
  const key = endOf(pin);
  if (takesHarness(key)) { const e = S.ends[key]; return e && e.node && endHarness(key).h === h && topoOf(h).nodes[e.node] ? e.node : null; }
  return S.other[h][key] || null;
}
function placeables(h) {
  topoOf(h);
  const items = [];
  for (const k of connectorEnds()) {
    const r = endHarness(k);
    if (r.h === h) items.push({ type: 'end', key: k, node: (S.ends[k] || {}).node && topoOf(h).nodes[S.ends[k].node] ? S.ends[k].node : null, label: k, sub: dev(k.split('.')[0]).desc });
  }
  const others = {}, cabs = {};
  for (const w of wiresOf(h)) {
    const r = wireHarness(w);
    for (const pin of [w.a, w.b]) {
      if (r.wall && insideOf(pin) === r.wall) { cabs[r.wall] = (cabs[r.wall] || 0) + 1; continue; }
      const k = endOf(pin); if (takesHarness(k)) continue;
      others[k] = (others[k] || 0) + 1;
    }
  }
  for (const [k, n] of Object.entries(others)) { const [d, p] = k.split('.'); items.push({ type: 'other', key: k, node: S.other[h][k] || null, label: k, sub: KIND_TEXT[dev(d).ports[p]] + ' · ' + n + ' wire' + (n > 1 ? 's' : '') }); }
  for (const [c, n] of Object.entries(cabs)) items.push({ type: 'cab', cab: c, key: 'cab:' + c, node: S.other[h]['cab:' + c] || null, label: c, sub: 'cabinet entry · ' + n + ' wire' + (n > 1 ? 's' : '') });
  return items;
}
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
function nameOfPin(w, pin) { const r = wireHarness(w); return r.wall && insideOf(pin) === r.wall ? r.wall + ' (entry)' : endOf(pin); }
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
function cmdDraft(h) {
  return run(`Draft drawing of ${htag(h)}`, () => {
    const items = placeables(h).filter(i => !i.node); if (!items.length) return false;
    const t = topoOf(h); const hasAny = Object.keys(t.nodes).length;
    const y0 = hasAny ? Math.max(...Object.values(t.nodes).map(n => n.y)) + 260 : 300;
    const per = 2, count = Math.ceil(items.length / per); let prev = null;
    for (let i = 0; i < count; i++) {
      const b = newNode(h, { x: 140 + i * 170, y: y0 });
      if (prev) { const id = 's' + S.nextNode++; t.segs[id] = { id, a: prev, b, len: DRAFT_LEN, check: true }; }
      prev = b;
      items.slice(i * per, i * per + per).forEach((it, j) => {
        const n = newNode(h, { x: 140 + i * 170 + (j ? 40 : -40), y: y0 + (j ? 120 : -120) }, it.type === 'cab' ? 'entry' : 'end');
        const id = 's' + S.nextNode++; t.segs[id] = { id, a: b, b: n, len: DRAFT_LEN, check: true };
        if (it.type === 'end') { S.ends[it.key] = Object.assign({}, S.ends[it.key], { node: n }); if (!S.ends[it.key].hand && endHarness13(it.key).h !== h) S.ends[it.key].hand = h; }
        else S.other[h][itemKey(it)] = n;
      });
    }
  });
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
      ${un.length ? `<div class="tsh"><span class="ms">help</span>Unassigned <b>${un.length}</b></div><div class="tempty">Drag one onto this drawing to put it in ${esc(htag(h))}.</div>${un.map(k => itemRow({ type: 'end', key: k, label: k, sub: dev(k.split('.')[0]).desc })).join('')}` : ''}
      <div class="tsh"><span class="ms">timeline</span>Wires <b>${rs.length}</b>${noPath ? `<span class="pill none" style="margin-left:auto">${noPath} without a path</span>` : rs.length ? '<span class="pill ok" style="margin-left:auto">all routed</span>' : ''}</div>
      <div class="twires">${wireRows || '<div class="tempty">No wire is in this harness yet.</div>'}</div>
      <div class="tfoot">Cut length = path + 2 × ${ALLOWANCE} mm, rounded up to ${STEP} mm. <span class="check">Orange</span>: uses a draft length.</div>
    </div>
    <div class="tcanvas" id="tcanvas">
      <div class="ttools">
        <button class="tbtn ${T.tool === 'select' ? 'on' : ''}" data-act="tool" data-id="select" title="Select and move (V)"><span class="ms">arrow_selector_tool</span></button>
        <button class="tbtn ${T.tool === 'segment' ? 'on' : ''}" data-act="tool" data-id="segment" title="Draw segments (S): click, click, type the length, Enter. Click a segment to branch off it"><span class="ms">polyline</span></button>
        <span class="tsep"></span>
        <button class="tbtn wide" data-act="draft" title="dcad lays a trunk and one branch per end that is not placed"><span class="ms">auto_awesome</span>Draft</button>
        <button class="tbtn" data-act="fit" title="Zoom to fit (F)"><span class="ms">fit_screen</span></button>
        <button class="tbtn" data-act="removeSel" title="Remove the selection (Del)" ${V.sel.kind === 'node' || V.sel.kind === 'seg' ? '' : 'disabled'}><span class="ms">delete</span></button>
      </div>
      <div class="thint">${hintText(h)}</div>
      <svg id="tsvg"></svg>
      <input id="lenInput" class="leninput" hidden>
    </div></div>`;
  drawSvg(h, rs, b);
}
function hintText(h) {
  const t = topoOf(h);
  if (T.tool === 'segment') return T.from ? 'Click the next point (a node, a segment to branch, or empty space) · Esc to stop' : 'Click where the segment starts: a node, a segment (branches off it), or empty space';
  if (!Object.keys(t.nodes).length) return 'Empty drawing: press <b>Draft</b>, or draw segments with <span class="ms" style="font-size:14px">polyline</span> (S), then drag the ends from <b>Not placed</b>';
  const toCheck = Object.values(t.segs).filter(s => s.check).length;
  if (toCheck) return `<b>${toCheck}</b> length${toCheck > 1 ? 's' : ''} still from the draft: click one, type, Enter goes to the next`;
  return 'Drag ends from the left onto nodes · click a length to change it · wheel to zoom, drag the background to pan';
}
function drawSvg(h, rs, b) {
  const svg = $('#tsvg'), box = $('#tcanvas'); if (!svg) return;
  const t = topoOf(h), v = viewOf(h), W = box.clientWidth, H = box.clientHeight;
  svg.setAttribute('viewBox', `${v.x} ${v.y} ${W / v.s} ${H / v.s}`);
  const col = harness(h).color;
  const hiSegs = new Set(); const hiWires = T.hi ? [T.hi] : V.sel.kind === 'end' ? V.sel.ids.flatMap(wiresAt).map(w => w.id) : [];
  for (const r of rs) if (hiWires.includes(r.w.id) && r.path) r.path.forEach(id => hiSegs.add(id));
  const selSeg = V.sel.kind === 'seg' ? V.sel.ids : [], selNode = V.sel.kind === 'node' ? V.sel.ids : [];
  let g = '';
  for (const s of Object.values(t.segs)) {
    const A = t.nodes[s.a], B = t.nodes[s.b]; if (!A || !B) continue;
    const bd = b[s.id]; const w = 3 + (bd ? Math.min(bd.d, 16) * 0.7 : 0);
    g += `<line class="seghit" data-seg="${s.id}" x1="${A.x}" y1="${A.y}" x2="${B.x}" y2="${B.y}" stroke-width="${w + 12}"/>`;
    g += `<line class="seg ${s.check ? 'check' : ''}" x1="${A.x}" y1="${A.y}" x2="${B.x}" y2="${B.y}" stroke="${selSeg.includes(s.id) ? 'var(--accent)' : col}" stroke-width="${w}" pointer-events="none"/>`;
    if (hiSegs.has(s.id)) g += `<line class="hipath" x1="${A.x}" y1="${A.y}" x2="${B.x}" y2="${B.y}" pointer-events="none"/>`;
    const mx = (A.x + B.x) / 2, my = (A.y + B.y) / 2, ang = Math.atan2(B.y - A.y, B.x - A.x), nx = -Math.sin(ang), ny = Math.cos(ang);
    const lx = mx + nx * (w / 2 + 12), ly = my + ny * (w / 2 + 12);
    g += `<g class="seglabel ${s.check ? 'check' : ''}" data-seglabel="${s.id}" transform="translate(${lx},${ly})"><rect x="-4" y="-11" rx="3" width="${String(s.len).length * 7.4 + (bd ? (' Ø' + bd.d + ' · ' + bd.n).length * 6.3 : 0) + 8}" height="16"/><text x="0" y="1"><tspan class="len">${s.len}</tspan>${bd ? `<tspan class="bd" dx="5">Ø${bd.d} · ${bd.n}</tspan>` : ''}</text></g>`;
  }
  const placedAt = {};
  for (const it of placeables(h)) if (it.node) (placedAt[it.node] = placedAt[it.node] || []).push(it);
  for (const n of Object.values(t.nodes)) {
    const segs = Object.values(t.segs).filter(s => s.a === n.id || s.b === n.id);
    let dx = 0, dy = 0; for (const s of segs) { const o = t.nodes[s.a === n.id ? s.b : s.a]; if (o) { const l = Math.hypot(o.x - n.x, o.y - n.y) || 1; dx += (o.x - n.x) / l; dy += (o.y - n.y) / l; } }
    const l = Math.hypot(dx, dy); const ox = l ? -dx / l : 0, oy = l ? -dy / l : -1;
    const sel = selNode.includes(n.id);
    g += `<circle class="node ${sel ? 'sel' : ''} ${(placedAt[n.id] || []).length ? 'has' : ''}" data-node="${n.id}" cx="${n.x}" cy="${n.y}" r="${(placedAt[n.id] || []).length ? 5 : 6}"/>`;
    (placedAt[n.id] || []).forEach((it, i) => {
      const cx = n.x + ox * 46, cy = n.y + oy * 30 + i * 30 * (oy >= 0 ? 1 : -1) * (Math.abs(oy) > 0.5 ? 1 : 0) + (Math.abs(oy) <= 0.5 ? i * 30 : 0);
      const wdt = Math.max(46, it.label.length * 8 + 26);
      const isSel = V.sel.kind === 'end' && V.sel.ids.includes(it.key);
      g += `<line class="lead" x1="${n.x}" y1="${n.y}" x2="${cx}" y2="${cy}"/>`;
      g += `<g class="plc ${it.type} ${isSel ? 'sel' : ''}" data-placed='${esc(JSON.stringify({ type: it.type, key: it.key, cab: it.cab, label: it.label }))}' transform="translate(${cx - wdt / 2},${cy - 11})">
        <rect width="${wdt}" height="22" rx="${it.type === 'end' ? 3 : 11}" style="stroke:${it.type === 'end' ? col : ''}"/><text x="${wdt / 2}" y="15">${esc(it.label)}</text></g>`;
    });
  }
  if (T.tool === 'segment' && T.from && T.mouse) {
    const p = pointOf(h, T.from); if (p) g += `<line class="preview" x1="${p.x}" y1="${p.y}" x2="${T.mouse.x}" y2="${T.mouse.y}"/>`;
  }
  svg.innerHTML = `<defs><pattern id="grid" width="20" height="20" patternUnits="userSpaceOnUse"><path d="M 20 0 L 0 0 0 20" fill="none" stroke="#e8ecf1" stroke-width="1"/></pattern></defs>
    <rect class="bg" x="${v.x - 5000}" y="${v.y - 5000}" width="20000" height="20000" fill="url(#grid)"/>${g}`;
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
const curH = () => V.doc.startsWith('topo:') ? V.doc.slice(5) : null;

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
  const minx = Math.min(...ns.map(n => n.x)) - 120, maxx = Math.max(...ns.map(n => n.x)) + 120, miny = Math.min(...ns.map(n => n.y)) - 90, maxy = Math.max(...ns.map(n => n.y)) + 90;
  const s = Math.min(box.clientWidth / (maxx - minx), box.clientHeight / (maxy - miny), 1.6);
  T.view[h] = { s, x: minx - (box.clientWidth / s - (maxx - minx)) / 2, y: miny - (box.clientHeight / s - (maxy - miny)) / 2 };
}

// ---- canvas events
document.addEventListener('pointerdown', e => {
  const h = curH(); if (!h || !e.target.closest('#tsvg') || e.button !== 0) return;
  if (T.tool === 'segment') return;
  const n = e.target.dataset && e.target.dataset.node;
  if (n) { const node = topoOf(h).nodes[n]; T.drag = { kind: 'node', id: n, ox: node.x, oy: node.y, start: svgPoint(e), moved: false }; return; }
  if (e.target.classList.contains('bg')) T.drag = { kind: 'pan', sx: e.clientX, sy: e.clientY, v: Object.assign({}, viewOf(h)), moved: false };
});
document.addEventListener('pointermove', e => {
  const h = curH(); if (!h) return;
  if (T.tool === 'segment' && T.from && e.target.closest && e.target.closest('#tsvg')) { T.mouse = svgPoint(e); drawSvg(h, routes(h), bundles(h, routes(h))); return; }
  if (!T.drag) return;
  if (T.drag.kind === 'node') { const p = svgPoint(e); const node = topoOf(h).nodes[T.drag.id]; node.x = Math.round(T.drag.ox + p.x - T.drag.start.x); node.y = Math.round(T.drag.oy + p.y - T.drag.start.y); T.drag.moved = true; const rs = routes(h); drawSvg(h, rs, bundles(h, rs)); }
  else if (T.drag.kind === 'pan') { const v = viewOf(h); v.x = T.drag.v.x - (e.clientX - T.drag.sx) / v.s; v.y = T.drag.v.y - (e.clientY - T.drag.sy) / v.s; T.drag.moved = true; const rs = routes(h); drawSvg(h, rs, bundles(h, rs)); }
});
document.addEventListener('pointerup', e => {
  const h = curH(); const d = T.drag; T.drag = null; if (!h || !d) return;
  if (d.kind === 'node' && d.moved) { const node = topoOf(h).nodes[d.id]; const p = { x: node.x, y: node.y }; node.x = d.ox; node.y = d.oy; cmdMoveNode(h, d.id, p); render(); T.justDragged = true; }
  if (d.kind === 'pan' && d.moved) T.justDragged = true;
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
  render(); toast(wasUnassigned ? `${it.label} is now in ${htag(h)} (placed on its drawing)` : pt.node || pt.seg ? `${it.label} placed` : `${it.label} placed on a new node: join it with a segment (S)`, true);
});
document.addEventListener('keydown', e => {
  const h = curH(); if (!h || (e.target.closest && e.target.closest('input,select'))) return;
  if (e.key === 's' || e.key === 'S') { T.tool = 'segment'; T.from = null; render(); }
  else if (e.key === 'v' || e.key === 'V') { T.tool = 'select'; T.from = null; render(); }
  else if (e.key === 'f' || e.key === 'F') { fit(h); render(); }
  else if (e.key === 'Escape') { if (T.from) T.from = null; else T.tool = 'select'; render(); }
  else if (e.key === 'Delete' && (V.sel.kind === 'node' || V.sel.kind === 'seg')) { cmdRemove(h, V.sel.kind === 'node' ? { nodes: V.sel.ids } : { segs: V.sel.ids }); V.sel = { kind: null, ids: [] }; render(); }
});
Object.assign(ACT, {
  tool: el => { T.tool = el.dataset.id; T.from = null; render(); },
  draft: () => { const h = curH(); if (cmdDraft(h)) { fit(h); render(); toast('Draft made: every length is 500 mm and orange until you type it', true); } else toast('Every end is already on the drawing'); },
  fit: () => { fit(curH()); render(); },
  removeSel: () => { const h = curH(); cmdRemove(h, V.sel.kind === 'node' ? { nodes: V.sel.ids } : { segs: V.sel.ids }); V.sel = { kind: null, ids: [] }; render(); },
  hiWire: el => { T.hi = T.hi === el.dataset.id ? null : el.dataset.id; V.sel = T.hi ? { kind: 'wire', ids: [T.hi] } : { kind: null, ids: [] }; render(); },
  openDrawing: el => { V.doc = 'topo:' + el.dataset.id; render(); setTimeout(() => { fit(el.dataset.id); render(); }); },
  unplace: el => { const h = curH(); const it = JSON.parse(el.dataset.item); cmdUnplace(h, it); render(); },
});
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
