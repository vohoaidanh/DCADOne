// Harness Studio feature S14: tools in the hand (owner 2026-12-25: "như ta đang làm 1 sợi dây harness thực sự ... chọn icon công
// cụ tương ứng, kéo thả vào vị trí chia cắt"). The tray stands on the drawing. A tool is dragged onto the harness, or picked
// and clicked there; before anything changes the harness shows what will happen where the pointer is: the place in mm from both
// ends, the wires cut, the part that would leave, the size of a conduit. A tool is one entry of TOOLS - an add-on adds its own.
//   { id, title, icon, group, key, on: 'seg' | 'spot' | 'part', keep, preview(h, hit) -> svg, use(h, hit, at) }
// on: what it takes - a place on a bundle, that or a breakout, a part; keep: it stays in the hand after use.
'use strict';
const TOOLS = [];
const sv = d => `<svg viewBox="0 0 24 24" class="ti">${d}</svg>`;
const TOOL_ICONS = {
  conduit: sv('<path d="M2 9h20v6H2z" class="f"/><path d="M4 7v10M7 7v10M10 7v10M13 7v10M16 7v10M19 7v10"/>'), sleeve: sv('<path d="M2 8h20v8H2z" class="f"/><path d="M2 8l8 8M6 8l8 8M10 8l8 8M14 8l8 8M10 8l-8 8M14 8l-8 8M18 8l-8 8M22 8l-8 8"/>'),
  shrink: sv('<path d="M2 11h4l2-3h8l2 3h4v2h-4l-2 3H8l-2-3H2z" class="f"/>'), tape: sv('<circle cx="10" cy="12" r="8" class="f"/><circle cx="10" cy="12" r="3.5" class="w"/><path d="M10 20h12"/>'),
  clip: sv('<path d="M5 16a7 7 0 0 1 14 0" class="n"/><path d="M12 9V3M8 3h8M3 16h4M17 16h4"/>'), grommet: sv('<circle cx="12" cy="12" r="9" class="f"/><circle cx="12" cy="12" r="4" class="w"/>'),
};
const scaleOf = h => viewOf(h).s;
let GK = 1; // 1 / zoom: the words of a preview keep their size on the screen
// the place on the bundles nearest to p: { seg, p, mm (from the bundle's end a), len, ang }
function spotOn(h, p, near) {
  const t = topo(h); let best = null, bd = near;
  for (const s of Object.values(t.segs)) { const pts = segPts(t, s), L = pts.slice(1).map((q, i) => Math.hypot(q.x - pts[i].x, q.y - pts[i].y)), all = L.reduce((a, b) => a + b, 0) || 1; let run = 0;
    for (let i = 0; i < L.length; i++) { const a = pts[i], b = pts[i + 1], q = L[i] * L[i] || 1, f = Math.max(0, Math.min(1, ((p.x - a.x) * (b.x - a.x) + (p.y - a.y) * (b.y - a.y)) / q)), x = a.x + (b.x - a.x) * f, y = a.y + (b.y - a.y) * f, d = Math.hypot(x - p.x, y - p.y);
      if (d < bd) { bd = d; const fr = Math.max(.1, Math.min(.9, (run + L[i] * f) / all)); best = { seg: s.id, mm: Math.max(10, Math.min(s.len - 10, Math.round(s.len * fr / 10) * 10)) }; } run += L[i]; } }
  return best && Object.assign(best, placeAt(h, best.seg, best.mm));
}
function placeAt(h, sid, mm) { // the point mm along a bundle, and the bundle's direction there
  const t = topo(h), s = t.segs[sid], pts = segPts(t, s), L = pts.slice(1).map((q, i) => Math.hypot(q.x - pts[i].x, q.y - pts[i].y)); let left = L.reduce((a, b) => a + b, 0) * mm / s.len;
  for (let i = 0; i < L.length; i++) { if (left <= L[i] || i === L.length - 1) { const a = pts[i], b = pts[i + 1], f = Math.min(1, left / (L[i] || 1)); return { len: s.len, p: { x: a.x + (b.x - a.x) * f, y: a.y + (b.y - a.y) * f }, ang: Math.atan2(b.y - a.y, b.x - a.x) }; } left -= L[i]; }
}
function hitFor(tool, h, p) {
  const s = scaleOf(h), t = topo(h);
  if (tool.on === 'part') { let best = null, bd = 60 / s; for (const n of Object.values(t.nodes)) { const k = itemsAt(h, n.id)[0], d = Math.hypot(n.x - p.x, n.y - p.y); if (k && d < bd) { bd = d; best = { part: k, p: { x: n.x, y: n.y } }; } } return best; }
  if (tool.on === 'spot') for (const n of Object.values(t.nodes)) if (!itemsAt(h, n.id).length && Math.hypot(n.x - p.x, n.y - p.y) < 14 / s) return { node: n.id, p: { x: n.x, y: n.y } };
  return spotOn(h, p, 34 / s);
}
// ---- what a cut would do: the wires through it, the two sides, which side leaves (leavingSide, or as chosen)
function cutPlan(h, sid, pick) {
  const t = topo(h), s = t.segs[sid], wires = routes(h).filter(r => r.path && r.path.includes(sid)).map(r => r.w), side = [sideOf(h, s.a, s.b), sideOf(h, s.b, s.a)], items = side.map(x => [...x].flatMap(n => itemsAt(h, n)));
  const far = pick !== undefined ? pick : leavingSide(items), size = INLINE_SIZES.find(x => x[0] >= wires.length) || INLINE_SIZES[INLINE_SIZES.length - 1];
  return { wires, far, near: 1 - far, items, nodes: side[far], ways: size[0], loop: side[0].has(s.b), too: wires.length > size[0] };
}
const farColour = () => HARNESS_COLORS.find(c => !S.harnesses.some(x => x.color === c)) || '#c2255c';
function dimsSvg(h, hit) { // how far the place is from both ends of its bundle: a word on each side of it
  const s = topo(h).segs[hit.seg], c = Math.cos(hit.ang), sn = Math.sin(hit.ang), up = c < 0 || (Math.abs(c) < 1e-6 && sn > 0) ? -1 : 1, one = (dir, mm) => { const W = String(mm).length * 7.6 + 34, along = (Math.abs(c) * W + Math.abs(sn) * 20) / 2 + 5, x = hit.p.x + (c * dir * along + sn * up * 30) * GK, y = hit.p.y + (sn * dir * along - c * up * 30) * GK; return `<g transform="translate(${x},${y}) scale(${GK})"><rect x="${-W / 2}" y="-10" width="${W}" height="20" rx="4" class="gd"/><text y="4.5" class="gdt">${mm} mm</text></g>`; };
  return one(-1, hit.mm) + one(1, s.len - hit.mm);
}
function cutSvg(h, hit, mode, pick) {
  const t = topo(h), P = cutPlan(h, hit.seg, pick), c = mode === 'break' ? '#1f6feb' : farColour(), nx = -Math.sin(hit.ang), ny = Math.cos(hit.ang), s = t.segs[hit.seg]; let g = '';
  if (mode !== 'break' && P.wires.length) { // the part that would leave, in the colour of its new harness
    for (const q of Object.values(t.segs)) if (q.id !== s.id && P.nodes.has(q.a) && P.nodes.has(q.b)) g += `<polyline points="${segPts(t, q).map(z => z.x + ',' + z.y).join(' ')}" class="gfar" style="stroke:${c}"/>`;
    const F = t.nodes[P.far ? s.b : s.a]; if (!(s.bends || []).length) g += `<polyline points="${hit.p.x},${hit.p.y} ${F.x},${F.y}" class="gfar" style="stroke:${c}"/>`;
    for (const n of P.nodes) if (itemsAt(h, n).length) g += `<circle cx="${t.nodes[n].x}" cy="${t.nodes[n].y}" r="22" class="gring" style="stroke:${c}"/>`;
  }
  g += `<line x1="${hit.p.x - nx * 26}" y1="${hit.p.y - ny * 26}" x2="${hit.p.x + nx * 26}" y2="${hit.p.y + ny * 26}" class="gcut"/>` + dimsSvg(h, hit);
  const txt = P.wires.length ? `${P.wires.length} wire${P.wires.length > 1 ? 's' : ''} · ${P.ways}-way connector` : 'no wire goes through here', W = txt.length * 6.6 + 18, k = ny < 0 ? -1 : 1;
  return g + `<g transform="translate(${hit.p.x + nx * 48 * GK * k},${hit.p.y + ny * 48 * GK * k}) scale(${GK})"><rect x="${-W / 2}" y="-11" width="${W}" height="22" rx="11" class="gchip"/><text y="4" class="gchipt">${txt}</text></g>`;
}
const segLine = (h, sid, cls, extra) => { const t = topo(h); return `<polyline points="${segPts(t, t.segs[sid]).map(q => q.x + ',' + q.y).join(' ')}" class="${cls}" ${extra || ''}/>`; };
const chipAt = (p, txt, dy) => { const W = txt.length * 6.6 + 18; return `<g class="gblue" transform="translate(${p.x},${p.y + (dy || -34) * GK}) scale(${GK})"><rect x="${-W / 2}" y="-11" width="${W}" height="22" rx="11" class="gchip"/><text y="4" class="gchipt">${esc(txt)}</text></g>`; };

// ---- the tools
TOOLS.push(
  { id: 'cut', title: 'Cut the harness in two: an inline connector goes in at the cut', icon: '<span class="ms">content_cut</span>', group: 1, key: 'c', on: 'seg', preview: (h, hit) => cutSvg(h, hit, 'split'), use: (h, hit) => openCard('cut', { sid: hit.seg, mm: hit.mm, mode: 'split' }, 'far') },
  { id: 'inline', title: 'Inline connector: a service break, still one harness', icon: '<span class="ms">settings_input_component</span>', group: 1, on: 'seg', preview: (h, hit) => cutSvg(h, hit, 'break'), use: (h, hit) => openCard('cut', { sid: hit.seg, mm: hit.mm, mode: 'break' }, 'far') },
  { id: 'bend', title: 'Bend: a corner on a bundle, only on the drawing', icon: '<span class="ms">turn_slight_right</span>', group: 1, on: 'seg', preview: (h, hit) => `<rect x="${hit.p.x - 6}" y="${hit.p.y - 6}" width="12" height="12" class="gbend"/>`, use: (h, hit) => { if (addBend(h, hit.seg, hit.p)) toast('Drag the corner; a double click takes it out. The length does not change', true); } },
  { id: 'measure', title: 'Measure: type a distance taken on the machine between two parts', icon: '<span class="ms">straighten</span>', group: 1, key: 'm', on: 'part',
    preview: (h, hit) => { const a = ST.meas1 && nodeOfItem(h, ST.meas1) && topo(h).nodes[nodeOfItem(h, ST.meas1)]; if (!a || ST.meas1 === hit.part) return `<circle cx="${hit.p.x}" cy="${hit.p.y}" r="24" class="gring"/>` + chipAt(hit.p, a ? 'now the other part' : 'from ' + label(hit.part), -44); const path = shortest(h, nodeOfItem(h, ST.meas1), nodeOfItem(h, hit.part)) || []; return path.map(id => segLine(h, id, 'gway')).join('') + `<circle cx="${a.x}" cy="${a.y}" r="24" class="gring"/><circle cx="${hit.p.x}" cy="${hit.p.y}" r="24" class="gring"/>` + chipAt(hit.p, `${label(ST.meas1)} to ${label(hit.part)}: ${path.reduce((n, id) => n + topo(h).segs[id].len, 0)} mm`, -44); },
    use: (h, hit) => { if (!ST.meas1 || ST.meas1 === hit.part) { ST.meas1 = hit.part; toast(`From ${label(hit.part)}: now click the other part`); return 'keep'; } const a = ST.meas1; ST.meas1 = null; openCard('measure', { a, b: hit.part }, 'far'); } });
for (const [id, p] of Object.entries(LIB.protections)) TOOLS.push({ id, title: `${p.name}: on a bundle, its size follows the bundle`, icon: TOOL_ICONS[id] || '<span class="ms">texture</span>', group: 2, on: 'seg', keep: true,
  preview: (h, hit) => segLine(h, hit.seg, 'gway') + chipAt(hit.p, `${p.name}${p.sizes ? ' ' + protSize(id, (bundles(routes(h))[hit.seg] || {}).d) + ' mm' : ''} · ${topo(h).segs[hit.seg].len} mm long`), use: (h, hit) => { EXT.drops.some(f => f(h, id, hit)); } });
for (const [id, p] of Object.entries(LIB.fixings)) TOOLS.push({ id, title: `${p.name}: on a bundle or a breakout`, icon: TOOL_ICONS[id] || '<span class="ms">push_pin</span>', group: 3, on: 'spot', keep: true,
  preview: (h, hit) => `<circle cx="${hit.p.x}" cy="${hit.p.y}" r="14" class="gring"/>` + (hit.seg ? dimsSvg(h, hit) : ''), use: (h, hit) => { EXT.drops.some(f => f(h, id, hit)); } });

// ---- the tray, picking and dragging
const armed = () => ST.tool.startsWith('x:') ? TOOLS.find(t => t.id === ST.tool.slice(2)) : null;
EXT.overCanvas.push(h => { let last = 0; const b = (id, icon, title, on, key) => `<button class="tool ${on ? 'on' : ''}" data-tool="${id}" title="${esc(title)}${key ? ' (' + key.toUpperCase() + ')' : ''}">${icon}</button>`;
  return `<div class="tray" id="tray">${b('select', '<span class="ms">arrow_selector_tool</span>', 'Select, drag, open', ST.tool === 'select', 'v')}${b('bundle', '<span class="ms">polyline</span>', 'Draw a bundle: click, click', ST.tool === 'bundle', 'b')}${TOOLS.map(t => { const sep = t.group !== last ? '<i></i>' : ''; last = t.group; return sep + b(t.id, t.icon, t.title + ' - drag it onto the harness, or pick it and click', armed() === t, t.key); }).join('')}</div>`; });
function pickTool(id) { ST.from = null; ST.ghost = null; ST.meas1 = null; ST.tool = id === 'select' || id === 'bundle' ? id : ST.tool === 'x:' + id ? 'select' : 'x:' + id; if (ST.tool !== 'select') ST.sel = null; render(); const t = armed(); if (t) $('#center .prompt').innerHTML = `<b>${esc(t.title.split(':')[0])}</b> · click ${t.on === 'part' ? 'a part' : 'the place on the harness'} · Esc puts it back`; }
function drawGhost(h) {
  const svg = $('#svg'); if (!svg || !h) return; let g = svg.querySelector('#ghost'); if (!g) { g = document.createElementNS('http://www.w3.org/2000/svg', 'g'); g.id = 'ghost'; svg.appendChild(g); }
  GK = 1 / scaleOf(h); const G = ST.ghost, C = ST.card; g.innerHTML = G ? G.tool.preview(h, G.hit) : C && C.kind === 'cut' && topo(h).segs[C.sid] ? cutSvg(h, { seg: C.sid, mm: C.mm, ...placeAt(h, C.sid, C.mm) }, C.mode, C.far) : '';
}
EXT.drawn.push(h => drawGhost(h));
function useTool(t, h, hit) { ST.ghost = null; const r = t.use(h, hit); if (!t.keep && r !== 'keep') ST.tool = 'select'; render(); if (r === 'keep' || t.keep) { const box = $('#center .prompt'); if (box) box.innerHTML = `<b>${esc(t.title)}</b> · Esc puts it back`; } }
const overDrawing = e => { const el = document.elementFromPoint(e.clientX, e.clientY); return !!(el && el.closest('#svg')); };
document.addEventListener('pointerdown', e => { const b = e.target.closest && e.target.closest('[data-tool]'); if (!b || e.button) return; e.preventDefault(); ST.carry = { id: b.dataset.tool, x: e.clientX, y: e.clientY, moved: false }; });
document.addEventListener('pointermove', e => {
  const C = ST.carry, h = curH(); if (!h) return;
  if (C && !C.moved && Math.hypot(e.clientX - C.x, e.clientY - C.y) > 5) { const t = TOOLS.find(x => x.id === C.id); if (t) { C.moved = true; C.tool = t; if (ST.card) { ST.card = null; renderCard(); } let f = $('#carry'); if (!f) { f = document.createElement('div'); f.id = 'carry'; document.body.appendChild(f); } f.innerHTML = t.icon; } }
  const t = C && C.moved ? C.tool : !C && armed(); if (!t) return; if (C) { const f = $('#carry'); f.style.left = e.clientX + 10 + 'px'; f.style.top = e.clientY + 10 + 'px'; }
  const hit = overDrawing(e) ? hitFor(t, h, svgPoint(e)) : null; ST.ghost = hit && { tool: t, hit }; drawGhost(h);
});
document.addEventListener('pointerup', e => {
  const C = ST.carry; if (!C) return; ST.carry = null; const f = $('#carry'); if (f) f.remove(); if (!C.moved) { pickTool(C.id); return; }
  const h = curH(), hit = h && overDrawing(e) && hitFor(C.tool, h, svgPoint(e)); ST.ghost = null; if (!hit) { drawGhost(h); toast(C.tool.on === 'part' ? 'Drop it on a part of the harness' : 'Drop it on a bundle of the harness'); return; }
  if (C.tool.on === 'part') ST.tool = 'x:' + C.tool.id; const keep = C.tool.keep; useTool(C.tool, h, hit); if (keep) { ST.tool = 'select'; render(); }
});
document.addEventListener('click', e => { // the picked tool is used where the drawing is clicked
  const t = armed(), h = curH(); if (!t || !h || !e.target.closest || !e.target.closest('#svg')) return; e.stopImmediatePropagation(); // the same click opens nothing
  const hit = hitFor(t, h, svgPoint(e)); if (hit) useTool(t, h, hit); else toast(t.on === 'part' ? 'Click a part of the harness' : 'Click a bundle of the harness');
}, true);
for (const t of TOOLS) if (t.key) EXT.keys[t.key] = () => pickTool(t.id);
