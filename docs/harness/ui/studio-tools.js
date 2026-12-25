// Harness Studio feature S14: tools in the hand (owner 2026-12-25: "như ta đang làm 1 sợi dây harness thực sự ... chọn icon công
// cụ tương ứng, kéo thả vào vị trí chia cắt"). The tray stands on the drawing. A tool is dragged onto the harness, or picked
// and clicked there; before anything changes the harness shows what will happen where the pointer is: the place in mm from both
// ends, the wires cut, the part that would leave, the size of a conduit. A tool is one entry of TOOLS - an add-on adds its own.
//   { id, fam, name, title, icon, group, key, on: 'seg' | 'spot' | 'part', keep, hint, hit(h, p), more(h) -> html, preview(h, hit) -> svg, use(h, hit, dropped) }
// fam: tools of one kind of work share one button of the tray; its choices stand beside the tray while one of them is in the hand.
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
  const s = scaleOf(h), t = topo(h); if (tool.hit) return tool.hit(h, p);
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
  { id: 'cut', fam: 'cut', name: 'Two harnesses', title: 'Cut the harness in two: an inline connector goes in at the cut', icon: '<span class="ms">content_cut</span>', group: 1, key: 'c', on: 'seg', preview: (h, hit) => cutSvg(h, hit, 'split'), use: (h, hit) => openCard('cut', { sid: hit.seg, mm: hit.mm, mode: 'split' }, 'far') },
  { id: 'inline', fam: 'cut', name: 'Service break', title: 'Inline connector: a service break, still one harness', icon: '<span class="ms">settings_input_component</span>', group: 1, on: 'seg', preview: (h, hit) => cutSvg(h, hit, 'break'), use: (h, hit) => openCard('cut', { sid: hit.seg, mm: hit.mm, mode: 'break' }, 'far') },
  { id: 'bend', name: 'Bend', title: 'Bend: a corner on a bundle, only on the drawing', icon: '<span class="ms">turn_slight_right</span>', group: 1, on: 'seg', preview: (h, hit) => `<rect x="${hit.p.x - 6}" y="${hit.p.y - 6}" width="12" height="12" class="gbend"/>`, use: (h, hit) => { if (addBend(h, hit.seg, hit.p)) toast('Drag the corner; a double click takes it out. The length does not change', true); } },
  { id: 'measure', name: 'Measure', title: 'Measure: type a distance taken on the machine between two parts', icon: '<span class="ms">straighten</span>', group: 1, key: 'm', on: 'part',
    preview: (h, hit) => { const a = ST.meas1 && nodeOfItem(h, ST.meas1) && topo(h).nodes[nodeOfItem(h, ST.meas1)]; if (!a || ST.meas1 === hit.part) return `<circle cx="${hit.p.x}" cy="${hit.p.y}" r="24" class="gring"/>` + chipAt(hit.p, a ? 'now the other part' : 'from ' + label(hit.part), -44); const path = shortest(h, nodeOfItem(h, ST.meas1), nodeOfItem(h, hit.part)) || []; return path.map(id => segLine(h, id, 'gway')).join('') + `<circle cx="${a.x}" cy="${a.y}" r="24" class="gring"/><circle cx="${hit.p.x}" cy="${hit.p.y}" r="24" class="gring"/>` + chipAt(hit.p, `${label(ST.meas1)} to ${label(hit.part)}: ${path.reduce((n, id) => n + topo(h).segs[id].len, 0)} mm`, -44); },
    use: (h, hit) => { if (!ST.meas1 || ST.meas1 === hit.part) { ST.meas1 = hit.part; toast(`From ${label(hit.part)}: now click the other part`); return 'keep'; } const a = ST.meas1; ST.meas1 = null; openCard('measure', { a, b: hit.part }, 'far'); } });
// a protection: click a bundle, or drag over several; where it is already, the same click takes it off
const segsOf = h => Object.keys(topo(h).segs);
for (const [id, p] of Object.entries(LIB.protections)) TOOLS.push({ id, fam: 'cover', name: kindName(id), title: `${p.name}: on a bundle, its size follows the bundle`, icon: TOOL_ICONS[id] || '<span class="ms">texture</span>', group: 2, on: 'seg', keep: true, hint: 'click a bundle, or drag over several · click again takes it off',
  preview: (h, hit) => { const ids = ST.paint ? ST.paint.ids : [hit.seg], off = ST.paint ? ST.paint.off : !ST.carry && (protOf(h, hit.seg) || {}).kind === id, b = bundles(routes(h)), z = p.sizes && ids.length === 1 ? ' ' + protSize(id, (b[ids[0]] || {}).d) + ' mm' : ''; return ids.map(s => segLine(h, s, off ? 'gway goff' : 'gway')).join('') + chipAt(hit.p, off ? `take ${ids.length > 1 ? ids.length + ' off' : 'it off'}` : kindName(id) + z + (ids.length > 1 ? ` on ${ids.length} bundles` : '')); },
  use: (h, hit, dropped) => { setCover(h, [hit.seg], !dropped && (protOf(h, hit.seg) || {}).kind === id ? null : id); } });
for (const [id, p] of [...Object.entries(LIB.fixings), ['label', { name: 'Label' }]]) TOOLS.push({ id, fam: 'attach', name: kindName(id), title: id === 'label' ? 'Label: takes the name of the connector it is near, else the harness\'s' : `${p.name}: on a bundle`, icon: TOOL_ICONS[id] || '<span class="ms">sell</span>', group: 2, on: 'seg', keep: true, hint: 'click its place on a bundle',
  preview: (h, hit) => (id === 'label' ? chipAt(hit.p, labelText(h, { seg: hit.seg, mm: hit.mm })) : `<circle cx="${hit.p.x}" cy="${hit.p.y}" r="14" class="gring"/>`) + dimsSvg(h, hit), use: (h, hit) => { putThing(h, id, hit.seg, hit.mm); } });

// ---- the tray, picking and dragging
const armed = () => ST.tool.startsWith('x:') ? TOOLS.find(t => t.id === ST.tool.slice(2)) : null;
const FAMS = { cut: { name: 'Cut', title: 'Cut the harness in two, or put a service break in' }, cover: { name: 'Protect', title: 'Conduit, braid, shrink or tape on the bundles' }, attach: { name: 'Attach', title: 'Clips, grommets and labels on the bundles' } }; // an add-on may add its own
const famTools = f => TOOLS.filter(t => t.fam === f), famNow = {}; // the one of each kind used last
const toolButton = (id, icon, name, title, on, key) => `<button class="tool ${on ? 'on' : ''}" data-tool="${id}" title="${esc(title)}${key ? ' (' + key.toUpperCase() + ')' : ''}">${icon}<span>${esc(name)}</span></button>`;
EXT.overCanvas.push(h => { let last = 0; const now = armed(), seen = new Set(), b = [toolButton('select', '<span class="ms">arrow_selector_tool</span>', 'Select', 'Select, drag, open. Shift + drag takes everything in a window', ST.tool === 'select', 'v'), toolButton('bundle', '<span class="ms">polyline</span>', 'Bundle', 'Draw a bundle: click, click', ST.tool === 'bundle', 'b')];
  for (const t of TOOLS) { if (t.fam && seen.has(t.fam)) continue; seen.add(t.fam); if (t.group !== last) b.push('<i></i>'); last = t.group; const F = FAMS[t.fam], u = F ? TOOLS.find(x => x.id === famNow[t.fam]) || t : t; b.push(toolButton(u.id, u.icon, F ? F.name : u.name || u.title.split(':')[0], (F ? F.title : u.title) + ' - drag it onto the harness, or pick it and click', now && (t.fam ? now.fam === t.fam : now === t), t.key)); }
  return `<div class="tray" id="tray">${b.join('')}</div>` + (now && now.fam ? toolChoices(h, now) : ''); });
function toolChoices(h, now) { // what the tool in the hand can be, and all at once: put on everything, taken off everywhere
  const n = now.fam === 'cover' ? coveredBy(h, now.id).length : now.id === 'gland' ? glandsOn(h).length : now.fam === 'attach' ? thingsOf(h).filter(x => x.kind === now.id).length : 0, bare = now.fam === 'cover' ? segsOf(h).filter(s => !protOf(h, s)).length : 0;
  return `<div class="topts" id="topts">${famTools(now.fam).map(t => `<button class="topt ${t === now ? 'on' : ''}" data-tool="${t.id}" title="${esc(t.title)}">${t.icon}${esc(t.name)}</button>`).join('')}${bare || n ? '<i></i>' : ''}${bare ? `<button class="topt" data-act="coverRest" data-id="${now.id}"><span class="ms">select_all</span>${bare === segsOf(h).length ? 'Whole harness' : `The ${bare} still bare`}</button>` : ''}${n ? `<button class="topt off" data-act="kindOff" data-id="${now.id}"><span class="ms">delete</span>Take off all ${n}</button>` : ''}${now.more ? now.more(h) : ''}</div>`;
}
const toolPrompt = t => { const box = $('#center .prompt'); if (box) box.innerHTML = `<b>${esc(t.title.split(':')[0])}</b> · ${t.hint || `click ${t.on === 'part' ? 'a part' : 'the place on the harness'}`} · Esc puts it back`; };
function pickTool(id) { ST.from = null; ST.ghost = null; ST.meas1 = null; ST.tool = id === 'select' || id === 'bundle' ? id : ST.tool === 'x:' + id ? 'select' : 'x:' + id; if (ST.tool !== 'select') ST.sel = null; const t = armed(); if (t && t.fam) famNow[t.fam] = t.id; render(); if (t) toolPrompt(t); }
function drawGhost(h) {
  const svg = $('#svg'); if (!svg || !h) return; let g = svg.querySelector('#ghost'); if (!g) { g = document.createElementNS('http://www.w3.org/2000/svg', 'g'); g.id = 'ghost'; svg.appendChild(g); }
  GK = 1 / scaleOf(h); const G = ST.ghost, C = ST.card; g.innerHTML = G ? G.tool.preview(h, G.hit) : C && C.kind === 'cut' && topo(h).segs[C.sid] ? cutSvg(h, { seg: C.sid, mm: C.mm, ...placeAt(h, C.sid, C.mm) }, C.mode, C.far) : '';
}
EXT.drawn.push(h => drawGhost(h));
function useTool(t, h, hit, dropped) { ST.ghost = null; const r = t.use(h, hit, dropped); if (!t.keep && r !== 'keep') ST.tool = 'select'; if (t.fam) famNow[t.fam] = t.id; render(); if (r === 'keep' || t.keep) toolPrompt(t); }
const overDrawing = e => { const el = document.elementFromPoint(e.clientX, e.clientY); return !!(el && el.closest('#svg')); };
document.addEventListener('pointerdown', e => { const b = e.target.closest && e.target.closest('[data-tool]'); if (!b || e.button) return; e.preventDefault(); ST.carry = { id: b.dataset.tool, x: e.clientX, y: e.clientY, moved: false }; });
document.addEventListener('pointermove', e => {
  const C = ST.carry, h = curH(); if (!h) return;
  if (C && !C.moved && Math.hypot(e.clientX - C.x, e.clientY - C.y) > 5) { const t = TOOLS.find(x => x.id === C.id); if (t) { C.moved = true; C.tool = t; if (ST.card) { ST.card = null; renderCard(); } let f = $('#carry'); if (!f) { f = document.createElement('div'); f.id = 'carry'; document.body.appendChild(f); } f.innerHTML = t.icon; } }
  const t = C && C.moved ? C.tool : !C && armed(); if (!t) return; if (C) { const f = $('#carry'); f.style.left = e.clientX + 10 + 'px'; f.style.top = e.clientY + 10 + 'px'; }
  const hit = overDrawing(e) ? hitFor(t, h, svgPoint(e)) : null, B = ST.paint; if (B && hit && !B.ids.includes(hit.seg) && ((protOf(h, hit.seg) || {}).kind === t.id) === B.off) B.ids.push(hit.seg); ST.ghost = hit && { tool: t, hit }; drawGhost(h);
});
document.addEventListener('pointerup', e => {
  const C = ST.carry; if (!C) return; ST.carry = null; const f = $('#carry'); if (f) f.remove(); if (!C.moved) { pickTool(C.id); return; }
  const h = curH(), hit = h && overDrawing(e) && hitFor(C.tool, h, svgPoint(e)); ST.ghost = null; if (!hit) { drawGhost(h); toast(C.tool.on === 'part' ? 'Drop it on a part of the harness' : 'Drop it on a bundle of the harness'); return; }
  if (C.tool.on === 'part') ST.tool = 'x:' + C.tool.id; const keep = C.tool.keep; useTool(C.tool, h, hit, true); if (keep) { ST.tool = 'select'; render(); }
});
// a protection drawn over several bundles: one step when the button is let go
document.addEventListener('pointerdown', e => { ST.painted = false; const t = armed(), h = curH(); if (!t || t.fam !== 'cover' || !h || e.button || !overDrawing(e)) return; const hit = hitFor(t, h, svgPoint(e)); if (hit) ST.paint = { ids: [hit.seg], off: (protOf(h, hit.seg) || {}).kind === t.id }; });
document.addEventListener('pointerup', () => { const B = ST.paint, t = armed(), h = curH(); ST.paint = null; if (!B || !t || !h || B.ids.length < 2) return; ST.painted = true; ST.ghost = null; setCover(h, B.ids, B.off ? null : t.id); render(); toolPrompt(t); });
document.addEventListener('click', e => { // the picked tool is used where the drawing is clicked
  const t = armed(), h = curH(); if (!t || !h || !e.target.closest || !e.target.closest('#svg')) return; e.stopImmediatePropagation(); if (ST.painted) { ST.painted = false; return; } // the same click opens nothing
  const hit = hitFor(t, h, svgPoint(e)); if (hit) useTool(t, h, hit); else toast(t.on === 'part' ? 'Click a part of the harness' : 'Click a bundle of the harness');
}, true);
for (const t of TOOLS) if (t.key) EXT.keys[t.key] = () => pickTool(t.id);
