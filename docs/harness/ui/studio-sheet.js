// Harness Studio features S6 and S19: the sheet (owner 2026-12-25: "được phép chọn khổ giấy vẽ ... phải có khung tên, dùng chung
// khung tên với schematic"). A harness is drawn on a sheet of a chosen size, with the plot frame and the title block of the
// project - the same as on the schematic's pages (title-blocks.js is the library's). The sheet is on the page while the harness is
// built, and that is what prints: the drawing, the bill of materials where there is room, notes, the title block. A sheet with
// lengths not typed, parts not chosen or errors carries NOT FOR PRODUCTION and why. The tables of the shop: studio-shop.js.
'use strict';
function sheetReadiness(h) {
  const p = progress(h), out = [];
  if (p.toType) out.push(`${p.toType} length${p.toType > 1 ? 's' : ''} not typed`);
  if (p.rs.length - p.routed) out.push(`${p.rs.length - p.routed} wire${p.rs.length - p.routed > 1 ? 's' : ''} with no path`);
  if (typeof openChoices === 'function') { const oc = openChoices(h), n = openCount(oc); if (n) out.push(`${n} part${n > 1 ? 's' : ''} to choose`); const e = oc.bad.length + oc.nofit.length + oc.nocav.length; if (e) out.push(`${e} part error${e > 1 ? 's' : ''}`); }
  if (p.cross.length) out.push(`${p.cross.length} wire${p.cross.length > 1 ? 's' : ''} between harnesses`);
  return out;
}
// ---- paper, plot frame, title block
const PAPERS = { A4: { w: 297, h: 210, c: 6, r: 4 }, A3: { w: 420, h: 297, c: 8, r: 6 }, A2: { w: 594, h: 420, c: 12, r: 8 }, A1: { w: 841, h: 594, c: 16, r: 12 }, A0: { w: 1189, h: 841, c: 24, r: 16 } };
const paperOf = h => (S.paper || {})[h] || (S.paper || {}).std || 'A3'; // std: for every harness with none of its own
const PROJECT = { ProjectName: 'Demo machine 24 V', LegalOwner: '', DocumentNumber: '', Customer: '', CreatedBy: '', CreatedDate: '2026-12-25', CheckedBy: '', ApprovedBy: '', DateOfIssue: '' }; // of the project: Project properties in dcad
const projectField = f => ((S.project || {})[f] !== undefined ? S.project[f] : PROJECT[f]) || '';
function frameOf(id) { // the drawing area inside the frame, as PageFormat has it: 20 mm to bind, 5 mm round, a 5 mm strip of zones
  const P = PAPERS[id], L = 25, R = P.w - 10, T = 10, B = P.h - 10, tb = Object.values(TITLE_BLOCKS).find(t => t.w <= R - L + .01); return { ...P, id, L, R, T, B, tb, tbTop: B - tb.h, tbL: R - tb.w };
}
const CAPTIONS = { DrawnBy: 'Drawn by', CheckedBy: 'Checked by', ApprovedBy: 'Approved by', DocumentType: 'Document type', DateOfIssue: 'Date of issue', LegalOwner: 'Company', DocumentNumber: 'Document number' };
function titleBlockSvg(F, v) {
  const txt = t => t.replace(/\{([^}]+)\}/g, (m, k) => k.startsWith('caption.') ? CAPTIONS[k.slice(8)] || k.slice(8) : k.startsWith('Revision[') ? '' : v[k] !== undefined ? v[k] : projectField(k));
  return `<g class="tblock" data-tblock="1" transform="translate(${F.tbL},${F.B})">` + F.tb.e.map(e => { if (e[0] === 'r') return `<rect x="${e[1]}" y="${-e[2] - e[4]}" width="${e[3]}" height="${e[4]}" fill="#fff" stroke="#1d2733" stroke-width="${e[5]}"/>`; if (e[0] === 'l') return `<line x1="${e[1]}" y1="${-e[2]}" x2="${e[3]}" y2="${-e[4]}" stroke="#1d2733" stroke-width="${e[5]}"/>`;
    const s = txt(e[3]); if (!s) return ''; const a = e[4], fs = Math.min(e[5] * 1.25, e[6] ? e[6] / Math.max(1, s.length * .56) : 99), dy = a.startsWith('top') ? fs * .78 : fs * .35; return `<text x="${e[1]}" y="${-e[2] + dy}" text-anchor="${a.endsWith('Right') ? 'end' : 'start'}" style="font-size:${fs.toFixed(2)}px" class="${e[7] === 'caption' ? 'tcap' : 'tval'}">${esc(s)}</text>`; }).join('') + '</g>';
}
function frameSvg(F, v) { // the plot frame with its zones, and the title block
  let g = `<rect width="${F.w}" height="${F.h}" class="pap"/><rect x="20" y="5" width="${F.w - 25}" height="${F.h - 10}" class="fr2"/><rect x="${F.L}" y="${F.T}" width="${F.R - F.L}" height="${F.B - F.T}" class="fr"/>`;
  for (let i = 0; i < F.c; i++) { const w = (F.R - F.L) / F.c, x = F.L + i * w; g += [[7.5 + 1, 5], [F.h - 7.5 + 1, F.h - 10]].map(([y, y0]) => `<text x="${x + w / 2}" y="${y}" class="zn">${i + 1}</text>` + (i ? `<line x1="${x}" y1="${y0}" x2="${x}" y2="${y0 + 5}" class="fr2"/>` : '')).join(''); }
  for (let i = 0; i < F.r; i++) { const w = (F.B - F.T) / F.r, y = F.T + i * w; g += [[22.5, 20], [F.w - 7.5, F.w - 10]].map(([x, x0]) => `<text x="${x}" y="${y + w / 2 + 1}" class="zn">${String.fromCharCode(65 + i)}</text>` + (i ? `<line x1="${x0}" y1="${y}" x2="${x0 + 5}" y2="${y}" class="fr2"/>` : '')).join(''); }
  return g + titleBlockSvg(F, v);
}
const sheetFields = (h, type, page) => ({ 'Sheet.Title': htag(h) + ' ' + harness(h).name, 'Sheet.Type': type, DocumentNumber: harness(h).pn || [projectField('DocumentNumber'), htag(h)].filter(Boolean).join('-'), Revision: typeof relOf === 'function' && relOf(h) ? relOf(h).rev : '-', page: page || '1' });

// ---- the drawing sheet: where the harness lies on it, the bill of materials, the notes
const NOTES = ['Lengths in mm along the bundle: centre of a breakout, back of a housing, centre of a ring or splice; ±10 mm up to 1 m, ±1 % above.', 'Cut lengths include 2 × 50 mm to strip and crimp.', 'Protection covers its whole bundle unless an offset is shown; tape half overlap.', 'Connector tables are viewed from the wire side.'];
function bomRows(h) {
  const bom = harnessBom(h), rs = routes(h), cab = cableList().map(c => { const cores = coresOf(c).filter(w => wireHarness(w).h === h); return cores.length ? { group: 'Cables', name: c.tag + ' ' + c.name, n: Math.max(0, ...rs.filter(r => cores.includes(r.w)).map(r => r.cut || 0)) / 1000, unit: 'm' } : null; }).filter(Boolean);
  return bom.rows.concat(cab).concat(bom.wires);
}
const wrapText = (s, n) => s.split(' ').reduce((L, w) => { if ((L[L.length - 1] + ' ' + w).trim().length > n) L.push(w); else L[L.length - 1] = (L[L.length - 1] + ' ' + w).trim(); return L; }, ['']);
function bomLines(rows) { const out = []; rows.forEach((r, i) => { if (!i || rows[i - 1].group !== r.group) out.push({ head: r.group }); out.push(r); }); return out; }
// ---- the tables on the drawing sheet: put in, moved and taken off like anything else on it (owner 2026-12-25: "tại sao ta không làm theo
// phương án insert? Các bảng đều có thể di chuyển được"). Part of the drawing: kept with the harness, one undo step each. A table that
// was not moved finds its own place; a table off the sheet, or with no room, prints on a page of its own.
//   SHEET_TABLES: { id, title, on: there from the start, cols: [[part of the width, 'end'?]], caps, lines(h, rows) } - an add-on adds its own
//   S.onSheet[h][id]: false, true (its own place), or { x, y (mm from the nearer sides, ax, ay), k: columns }
const SHEET_TABLES = [
  { id: 'bom', title: 'Bill of materials', on: true, cols: [[.86], [.14, 'end']], lines: (h, rows) => bomLines(rows || bomRows(h)).map(l => l.head ? l : { cells: [l.name + (l.more ? ' · ' + l.more : ''), l.unit === 'm' ? l.n.toFixed(2) + ' m' : l.n], in: 1.5, sw: l.sw, swAt: 0 }) },
  { id: 'wires', title: 'Wire list', on: false, cols: [[.1], [.12], [.1], [.14, 'end'], [.27], [.27]], caps: () => ['Wire', 'Colour', sizeUnit(), 'mm', 'From', 'To'], lines: h => shopWires(h).map(r => ({ cells: [r.w.num, r.w.color, sizeNo(r.w.csa), cutText(r), r.a.text, r.b.text], sw: r.w.color })) },
  { id: 'test', title: 'Continuity test', on: false, cols: [[.1], [.32], [.32], [.26]], caps: () => ['Group', 'From', 'To', 'Wires'], lines: h => testRows(h).map(r => ({ cells: [r.first ? r.net : '', r.from.text, r.to.text, r.wires.join(', ')] })) },
  { id: 'notes', title: 'Notes', on: true, cols: [[1]], lines: (h, rows, w) => NOTES.flatMap((t, i) => wrapText(`${i + 1}. ${t}`, Math.floor(((w || COLW) - 6) / 1.32)).map(l => ({ cells: [l] }))) },
];
const LH = 4.1, COLW = 92, tableOf = id => SHEET_TABLES.find(t => t.id === id);
const sheetSet = (h, id) => { const v = ((S.onSheet || {})[h] || {})[id]; const d = ((S.onSheet || {}).std || {})[id]; return v !== undefined ? v : d !== undefined ? d : tableOf(id).on; }, onSheet = (h, id) => !!sheetSet(h, id);
function setOnSheet(h, id, v, what) { return cmd(what || `${tableOf(id).title} ${v ? 'on' : 'off'} the sheet of ${htag(h)}`, () => { S.onSheet = Object.assign({}, S.onSheet, { [h]: Object.assign({}, (S.onSheet || {})[h], { [id]: v }) }); }); }
function tableBlock(h, t, k, rows, w) { // a table in k columns: its size in mm, its lines by column
  const L = t.lines(h, rows, w), cap = t.caps ? 1 : 0; k = Math.max(1, Math.min(k, 4, Math.ceil(L.length / 2) || 1)); let per = Math.ceil(L.length / k), cols;
  for (;; per++) { cols = [[]]; L.forEach((l, i) => { const c = cols[cols.length - 1]; if (c.length && c.length + (l.head ? 2 : 1) > per) cols.push([l]); else c.push(l); }); if (cols.length <= k) break; }
  return { t, k: cols.length, cols, w: w || cols.length * COLW, h: 7.5 + (Math.max(...cols.map(c => c.length)) + cap) * LH };
}
const hits = (a, b, g) => a.x < b.x + b.w + (g || 0) && b.x < a.x + a.w + (g || 0) && a.y < b.y + b.h + (g || 0) && b.y < a.y + a.h + (g || 0);
function bestRect(A, obs, bb) { // the free rectangle of A the harness is drawn largest in
  const xs = [...new Set([A.x, A.x + A.w, ...obs.flatMap(o => [o.x - 3, o.x + o.w + 3])])].filter(v => v >= A.x && v <= A.x + A.w).sort((a, b) => a - b), ys = [...new Set([A.y, A.y + A.h, ...obs.flatMap(o => [o.y - 3, o.y + o.h + 3])])].filter(v => v >= A.y && v <= A.y + A.h).sort((a, b) => a - b); let best = null;
  for (let i = 0; i < xs.length; i++) for (let j = i + 1; j < xs.length; j++) for (let k = 0; k < ys.length; k++) for (let l = k + 1; l < ys.length; l++) { const r = { x: xs[i], y: ys[k], w: xs[j] - xs[i], h: ys[l] - ys[k] }; if (obs.some(o => hits(r, o, 2))) continue; const sc = Math.min(r.w / bb.width, r.h / bb.height, SMAX), size = r.w * r.h; if (!best || sc > best.sc + 1e-6 || (sc > best.sc - 1e-6 && size > best.size)) best = Object.assign(r, { sc, size }); }
  return best || Object.assign({}, A, { sc: .01 });
}
// where everything stands: for each way to place the tables that were not moved (beside the harness, under it) the room left for it
function sheetPlans(h, bb) {
  const F = frameOf(paperOf(h)), A = { x: F.L, y: F.T, w: F.R - F.L, h: F.tbTop - F.T }, rows = bomRows(h), corner = F.tbL - F.L >= 60, want = SHEET_TABLES.filter(t => onSheet(h, t.id)), fixed = [], stand = [];
  let auto = want.filter(t => { const v = sheetSet(h, t.id); if (v.x !== undefined) { const b = tableBlock(h, t, v.k || 1, rows); b.x = Math.max(A.x, Math.min(v.ax === 'r' ? F.R - v.x : F.L + v.x, F.R - b.w)); b.y = Math.max(A.y, Math.min(v.ay === 'b' ? F.tbTop - v.y : F.T + v.y, F.tbTop - b.h)); if (b.w <= A.w + .01 && b.h <= A.h + .01 && !fixed.some(f => hits(b, f, -.05))) { b.moved = true; fixed.push(b); return false; } return true; } // on a smaller paper it may find no room there: then it looks for its own
    if (t.id === 'notes' && corner && !v.k) { const b = tableBlock(h, t, 1, rows, F.tbL - F.L); stand.push(Object.assign(b, { x: F.L, y: F.tbTop, h: F.B - F.tbTop, below: true })); return false; } return true; });
  const kOf = t => sheetSet(h, t.id).k, plans = [];
  for (; !plans.length; auto = auto.slice(0, -1)) {
    const side = [], S1 = auto.map(t => tableBlock(h, t, kOf(t) || 1, rows)); let x = F.R, y = F.T, cw = 0, ok = true; for (const b of S1) { let tries = 0; for (;;) { b.x = x - b.w; b.y = y; const o = fixed.find(f => hits(b, f)); if (b.y + b.h > F.tbTop + .01) { x -= cw || b.w; y = F.T; cw = 0; if (++tries > 4 || x - b.w < F.L + A.w * .4) { ok = false; break; } continue; } if (o) { y = o.y + o.h; continue; } break; } if (!ok) break; y = b.y + b.h; cw = Math.max(cw, b.w); side.push(b); }
    if (ok && auto.length) plans.push({ mode: 'side', blocks: side });
    for (let H = 14; auto.length && H <= A.h * .5; H += LH) { const row = []; let bx = F.L, good = true; for (const t of auto) { let b = null; for (let k = kOf(t) || 1; k <= (kOf(t) || 4); k++) { const c = tableBlock(h, t, k, rows); if (c.h <= H) { b = c; break; } } if (!b) { good = false; break; } for (;;) { b.x = bx; b.y = F.tbTop - b.h; const o = fixed.find(f => hits(b, f)); if (!o) break; bx = o.x + o.w; } if (b.x + b.w > F.R + .01) { good = false; break; } bx = b.x + b.w; row.push(b); } if (good) { plans.push({ mode: 'under', blocks: row }); break; } }
    if (!auto.length) plans.push({ mode: 'none', blocks: [] });
    if (plans.length) { const out = want.filter(t => !auto.includes(t) && !fixed.some(b => b.t === t) && !stand.some(b => b.t === t)); for (const p of plans) { const inner = { x: A.x + 4, y: A.y + 4, w: A.w - 8, h: A.h - 8 }, all = [...p.blocks, ...fixed]; Object.assign(p, { F, rows, out, blocks: [...all, ...stand], obs: all, inner });
        p.area = bestRect(inner, all, bb); if (fixed.length) { const free = bestRect(inner, p.blocks.filter(b => !b.moved && !b.below), bb); if (free.sc > p.area.sc * 1.02 && !contentHits(h, centred(free, bb), fixed, bb)) p.area = free; } } break; }
  }
  return plans.sort((a, b) => b.area.sc - a.area.sc || (a.mode === 'side' ? -1 : 1));
}
const centred = (A, bb) => ({ sc: A.sc, tx: A.x + (A.w - bb.width * A.sc) / 2 - bb.x * A.sc, ty: A.y + (A.h - bb.height * A.sc) / 2 - bb.y * A.sc });
function contentHits(h, at, obs, bb) { // does the harness as it is drawn there touch a table: its bundles, parts, names and connector tables, not the empty corners
  const t = topo(h), back = o => ({ x: (o.x - at.tx) / at.sc, y: (o.y - at.ty) / at.sc, w: o.w / at.sc, h: o.h / at.sc }); return obs.some(o => { const r = back(o), g = 14; if (bb && !hits({ x: bb.x, y: bb.y, w: bb.width, h: bb.height }, r)) return false; return Object.values(TABLE_AT).concat(LABEL_AT).some(b => hits(b, r, 4)) || Object.values(t.segs).some(s => { const p = segPts(t, s); return p.slice(1).some((q, i) => lineInBox(p[i], q, r.x - g, r.y - g, r.x + r.w + g, r.y + r.h + g)); }) || Object.values(t.nodes).some(n => itemsAt(h, n.id).length && hits({ x: n.x - 42, y: n.y - 42, w: 84, h: 84 }, r)); });
}
const SMAX = .36; // mm for one unit of the page: a small harness is not blown up
function placeOnSheet(h, bb) { // kept while the harness still fits, so the sheet does not move at every change
  const Q = topo(h).sheet; if (Q && Q.id === paperOf(h) && Q.n === sheetsOf(h)) { const F = frameOf(Q.id), rows = bomRows(h), inner = { x: F.L + 4, y: F.T + 4, w: F.R - F.L - 8, h: F.tbTop - F.T - 8 }, note = onSheet(h, 'notes') && F.tbL - F.L >= 60 ? [Object.assign(tableBlock(h, tableOf('notes'), 1, rows, F.tbL - F.L), { x: F.L, y: F.tbTop, h: F.B - F.tbTop, below: true })] : []; (ST.sheetAt = ST.sheetAt || {})[h] = { id: Q.id, mode: 'many', sc: Q.sc, tx: Q.tx, ty: Q.ty }; return ST.sheetPlan = { mode: 'many', F, rows, blocks: note, obs: [], out: SHEET_TABLES.filter(t => t.id !== 'notes' && onSheet(h, t.id)), inner, area: { ...inner, sc: Q.sc }, sc: Q.sc, tx: Q.tx, ty: Q.ty, h, n: Q.n, step: Q.step }; } // over several sheets: as it was laid out
  const plans = sheetPlans(h, bb), best = plans[0], was = (ST.sheetAt || {})[h], id = best.F.id;
  if (was && was.id === id && was.sc <= SMAX && was.sc >= best.area.sc * .72) { const P = plans.find(p => p.mode === was.mode), A = P && P.inner, x = bb.x * was.sc + was.tx, y = bb.y * was.sc + was.ty;
    if (P && x >= A.x - .5 && y >= A.y - .5 && x + bb.width * was.sc <= A.x + A.w + .5 && y + bb.height * was.sc <= A.y + A.h + .5 && !contentHits(h, was, P.obs, bb)) return ST.sheetPlan = Object.assign(P, was, { h }); }
  const at = Object.assign({ id, mode: best.mode }, centred(best.area, bb)); (ST.sheetAt = ST.sheetAt || {})[h] = at; return ST.sheetPlan = Object.assign(best, at, { h });
}
function planNow(h) { if (ST.sheetPlan && ST.sheetPlan.h === h) return ST.sheetPlan; const c = document.getElementById('content'), bb = c && c.getBBox(); return placeOnSheet(h, bb && bb.width ? bb : { x: 0, y: 0, width: 100, height: 100 }); }
function blockSvg(b, on) {
  const t = b.t, w = b.w / b.cols.length, wi = w - 6; let g = `<rect x="${b.x}" y="${b.y}" width="${b.w}" height="${b.h}" class="shhit ${on ? 'on' : ''}"/><text x="${b.x + 3}" y="${b.y + 5}" class="sh2">${esc(t.title.toUpperCase())}</text>`;
  b.cols.forEach((c, i) => { const x = b.x + i * w + 3; let y = b.y + 6; const row = (cells, cap, l) => { y += LH; let cx = x; cells.forEach((v, j) => { const [cw, end] = t.cols[j], ww = cw * wi, s1x = String(v), pad = l && l.in && !j ? l.in : 0, sw = l && l.sw && j === (l.swAt === undefined ? 1 : l.swAt), room = ww - 1 - pad - (sw ? 4 : 0), fs = cap ? 2.5 : Math.min(2.6, room / Math.max(1, s1x.length * .56)); if (sw) g += `<rect x="${cx + pad}" y="${y - 2.3}" width="3" height="2.4" fill="${WIRE_RGB[l.sw] || '#ccc'}" stroke="#1d2733" stroke-width=".2"/>`; if (s1x) g += `<text x="${end ? cx + ww - (j === t.cols.length - 1 ? 0 : 3) : cx + (sw ? 4 : 0) + pad}" y="${y}" ${end ? 'text-anchor="end"' : ''} class="${cap ? 'sg' : 'st'}" style="font-size:${fs.toFixed(2)}px">${esc(s1x)}</text>`; cx += ww; }); };
    if (t.caps) row(t.caps(), true); for (const l of c) if (l.head) { y += LH; g += `<text x="${x}" y="${y}" class="sg">${esc(l.head)}</text>`; } else row(l.cells, false, l); });
  return `<g class="shtab" data-sheettab="${t.id}">${g}</g>`;
}
function sheetParts(h, P, page) { const on = page ? [] : selIds('sheet'); return frameSvg(P.F, sheetFields(h, 'Harness drawing', page)) + P.blocks.map(b => blockSvg(b, on.includes(b.t.id))).join(''); } // all but the harness itself
const letterMm = sc => 10 * sc * .72; // the letters of the connector tables, on paper
// the mark where the bundle goes on: in each gap between two sheets, on both sides of it
function goesOn(h, i, P) { if (P.mode !== 'many') return ''; const t = topo(h), F = P.F, mm = q => ({ x: q.x * P.sc + P.tx, y: q.y * P.sc + P.ty - i * P.step }), out = []; for (const s of Object.values(t.segs)) { const p = segPts(t, s).map(mm); p.slice(1).forEach((b, j) => { const a = p[j]; if (Math.abs(a.x - b.x) > .5) return; const lo = Math.min(a.y, b.y), hi = Math.max(a.y, b.y); if (lo < F.tbTop && hi > F.h && lo > 0) out.push([a.x, F.tbTop - 4, i + 2]); if (lo < 0 && hi > F.T && hi < F.h) out.push([a.x, F.T + 5, i]); }); } return out.map(([x, y, n]) => `<g class="goon"><circle cx="${x}" cy="${y}" r="3.4"/><text x="${x}" y="${y + 1.1}" text-anchor="middle">${n}</text><text x="${x + (x > F.w / 2 ? -5 : 5)}" y="${y + 1.1}" text-anchor="${x > F.w / 2 ? 'end' : 'start'}">sheet ${n}</text></g>`).join(''); }
function sheetSvg(h, page, i) {
  i = i || 0;
  drawSvg(h, progress(h)); // what the harness shows is what is printed (D-H82)
  const c = document.getElementById('content'), bb = c.getBBox(), P = placeOnSheet(h, bb.width ? bb : { x: 0, y: 0, width: 100, height: 100 }), html = c.innerHTML.replace(/class="(seghit|nodehit|bg|selglow|hipath|nodesel)[^"]*"/g, 'class="$1" visibility="hidden"');
  const ready = sheetReadiness(h), A = P.area, mx = A.x + A.w / 2, my = A.y + A.h / 2;
  return sheetPage(P.F, `${sheetParts(h, P, page)}<clipPath id="shc${i}"><rect x="${P.F.L}" y="${P.F.T}" width="${P.F.R - P.F.L}" height="${P.F.tbTop - P.F.T}"/></clipPath><g clip-path="url(#shc${i})"><g class="hdraw" transform="translate(${P.tx},${P.ty - i * (P.step || 0)}) scale(${P.sc})">${html}</g></g>${goesOn(h, i, P)}` + (ready.length ? `<g class="nfp"><text x="${mx}" y="${my}" text-anchor="middle" transform="rotate(-18 ${mx} ${my})">NOT FOR PRODUCTION</text><text x="${mx}" y="${my + 13}" text-anchor="middle" class="why" transform="rotate(-18 ${mx} ${my + 13})">${esc(ready.join(' · '))}</text></g>` : ''));
}
const sheetPage = (F, inner, cls) => `<svg class="sheetsvg pg-${F.id} ${cls || ''}" viewBox="0 0 ${F.w} ${F.h}" style="aspect-ratio:${F.w}/${F.h}" xmlns="http://www.w3.org/2000/svg">${inner}</svg>`;
// what another feature draws for itself on 400 × 277 (the overview, the marked wires), put on a sheet with the frame of the project
function framed(svg, v) { const F = frameOf('A3'), k = Math.min((F.R - F.L - 4) / 400, (F.tbTop - F.T - 3) / 277), cls = /class="([^"]*)"/.exec(svg)[1], inner = svg.replace(/^<svg[^>]*>/, '').replace(/<\/svg>\s*$/, '').replace(/<rect[^>]*class="fr2?"[^>]*\/>/g, '').replace(/<rect width="420" height="297" fill="#fff"\/>/, '');
  return sheetPage(F, frameSvg(F, v) + `<g class="${cls}" transform="translate(${F.L + 2 + ((F.R - F.L - 4) - 400 * k) / 2 - 10 * k},${F.T + 1.5 - 10 * k}) scale(${k})">${inner}</g>`, /marksheet/.test(cls) ? 'marksheet' : ''); }

// ---- the sheet on the page while the harness is built
const paperShown = h => !!h && !hid(h, 'paper') && !!(ST.sheetAt || {})[h];
EXT.drawn.push(h => {
  const c = document.getElementById('content'); if (!c || hid(h, 'paper') || !Object.keys(topo(h).segs).length) return; if (!(ST.drag && ST.drag.moved && ST.drag.kind !== 'pan')) { const bb = c.getBBox(); if (bb.width) placeOnSheet(h, bb); }
  const at = (ST.sheetAt || {})[h]; if (!at) return; const P = planNow(h), g = document.createElementNS('http://www.w3.org/2000/svg', 'g'); g.id = 'paper'; g.setAttribute('class', 'sheetsvg live'); g.setAttribute('transform', `scale(${1 / at.sc}) translate(${-at.tx},${-at.ty})`); g.innerHTML = Array.from({ length: P.n || 1 }, (_, i) => `<g transform="translate(0,${i * (P.step || 0)})">${sheetParts(h, P, P.n ? `${i + 1} / ${P.n}` : undefined)}${goesOn(h, i, P)}</g>`).join(''); c.parentNode.insertBefore(g, c);
});
// F: the harness alone, F again: the whole sheet
function fitSheet(h) {
  const at = paperShown(h) && ST.sheetAt[h], box = $('#canvas'); if (!at || !box) { fit(h); return; }
  const F = frameOf(at.id), n = (topo(h).sheet || {}).n || 1, TRAY = 72, W = F.w / at.sc, H = (F.h + (n - 1) * ((topo(h).sheet || {}).step || 0)) / at.sc, s = Math.min((box.clientWidth - TRAY - 14) / W, (box.clientHeight - 48) / H, 1.4); ST.view[h] = { s, x: -at.tx / at.sc - ((box.clientWidth - TRAY) / s - W) / 2 - TRAY / s, y: -at.ty / at.sc - ((box.clientHeight - 30) / s - H) / 2 };
}
ACT.fit = () => { const h = curH(); if (!h) return; const was = Object.assign({}, viewOf(h)); fit(h); const v = ST.view[h]; if (Math.abs(was.s - v.s) < 1e-3 && Math.abs(was.x - v.x) < 2 && Math.abs(was.y - v.y) < 2) fitSheet(h); render(); };
function letterOn(h, id) { if (sheetsOf(h) > 1) return id === paperOf(h) && topo(h).sheet ? letterMm(topo(h).sheet.sc) : null; const c = document.getElementById('content'), bb = c && c.getBBox(); if (!bb || !bb.width) return null; const was = S.paper; S.paper = Object.assign({}, was, { [h]: id }); const sc = sheetPlans(h, bb)[0].area.sc; if (was) S.paper = was; else delete S.paper; return letterMm(sc); }
Object.assign(NAV, { paper: id => { const h = curH(); if (paperOf(h) !== id) { cmd(`${htag(h)} on ${id}`, () => { S.paper = Object.assign({}, S.paper, { [h]: id }); unhide(h, 'paper'); }); delete (ST.sheetAt || {})[h]; if (sheetsOf(h) > 1) arrange(h); } render(); fitSheet(h); render(); if (!$('#overlay').hidden) openPrints(); }, paperShow: () => { setShown(curH(), ['paper'], hid(curH(), 'paper'), 'the sheet'); render(); (hid(curH(), 'paper') ? fit : fitSheet)(curH()); render(); }, titleBlock: () => ACT.titleBlock() });
Object.assign(ACT, {
  paperMenu: el => { const h = curH(), r = el.getBoundingClientRect(); showMenu(r.left, r.bottom + 4, `<div class="mh">Paper of ${esc(htag(h))}</div>` + Object.keys(PAPERS).map(id => { const mm = letterOn(h, id); return mi(id === paperOf(h) ? 'radio_button_checked' : 'radio_button_unchecked', `${id}<span class="mk2">${mm ? `letters ${mm.toFixed(1)} mm${mm < 1.5 ? ', small' : ''}` : ''}</span>`, ['paper', id]); }).join('')
      + '<div class="msep"></div>' + mi('visibility', hid(h, 'paper') ? 'Show the sheet here' : 'Hide the sheet here', ['paperShow']) + mi('edit_note', 'Title block…', ['titleBlock'])); },
  titleBlock: () => { $('#overlay').hidden = true; ST.sel = null; ST.tabs.harness = 'info'; render(); const e = document.querySelector('#right [data-tb]'); if (e) e.focus(); },
  printSheet: () => window.print(),
});
// ---- a table is put in with a tool (pick it, its outline follows the pointer, click), dragged where it is wanted, taken off with Del
const toMm = (h, p) => { const a = ST.sheetAt[h]; return { x: p.x * a.sc + a.tx, y: p.y * a.sc + a.ty }; }, blockIn = (h, id) => planNow(h).blocks.find(b => b.t.id === id);
function spotFor(h, b, x, y) { // the place nearest to (x, y) that keeps to the drawing area, off the other tables; its edges click onto theirs
  const P = planNow(h), F = P.F, others = P.blocks.filter(o => o.t !== b.t && !o.below && (o.moved || true)), lim = (v, a, z) => Math.max(a, Math.min(v, Math.max(a, z)));
  const snap = (v, w, edges) => { let best = v, d = 4; for (const e of edges) for (const c of [e, e - w]) if (Math.abs(c - v) < d) { d = Math.abs(c - v); best = c; } return best; };
  x = lim(snap(x, b.w, [F.L, F.R, ...others.flatMap(o => [o.x, o.x + o.w])]), F.L, F.R - b.w); y = lim(snap(y, b.h, [F.T, F.tbTop, ...others.flatMap(o => [o.y, o.y + o.h])]), F.T, F.tbTop - b.h);
  const free = (q, r) => !others.some(o => hits({ x: q, y: r, w: b.w - .02, h: b.h - .02 }, { x: o.x + .01, y: o.y + .01, w: o.w - .02, h: o.h - .02 })); if (free(x, y)) return { x, y }; let best = null;
  const xs = [x, F.L, F.R - b.w, ...others.flatMap(o => [o.x - b.w, o.x + o.w, o.x, o.x + o.w - b.w])].filter(v => v >= F.L - .01 && v <= F.R - b.w + .01), ys = [y, F.T, F.tbTop - b.h, ...others.flatMap(o => [o.y - b.h, o.y + o.h, o.y, o.y + o.h - b.h])].filter(v => v >= F.T - .01 && v <= F.tbTop - b.h + .01);
  for (const q of xs) for (const r of ys) if (free(q, r)) { const d = Math.hypot(q - x, r - y); if (!best || d < best.d) best = { x: q, y: r, d }; } return best || { x, y, none: true };
}
const stored = (F, b, at) => { const r = at.x + b.w / 2 > (F.L + F.R) / 2, d = at.y + b.h / 2 > (F.T + F.tbTop) / 2, n = v => Math.round(v * 10) / 10; return { x: n(r ? F.R - at.x : at.x - F.L), y: n(d ? F.tbTop - at.y : at.y - F.T), ax: r ? 'r' : 'l', ay: d ? 'b' : 't' }; };
function newBlock(h, id) { const v = sheetSet(h, id), now = blockIn(h, id); return tableBlock(h, tableOf(id), (v && v.k) || (now && !now.below ? now.k : 1), bomRows(h)); }
function putTable(h, id, x, y, what) { let b = newBlock(h, id), at = spotFor(h, b, x, y); for (let k = 1; at.none && k <= 4; k++) { b = tableBlock(h, tableOf(id), k, bomRows(h)); at = spotFor(h, b, x, y); } if (at.none) { toast(`No room for it on ${paperOf(h)}: take another table off, or choose a larger paper`); return; } // in other columns it may fit
  setOnSheet(h, id, Object.assign(stored(planNow(h).F, b, at), { k: b.k }), what || `${tableOf(id).title} on the sheet of ${htag(h)}`); ST.sel = { kind: 'group', what: 'sheet', ids: [id] }; }
const outline = (h, b, at) => { const a = ST.sheetAt[h], X = (at.x - a.tx) / a.sc, Y = (at.y - a.ty) / a.sc; return `<rect x="${X}" y="${Y}" width="${b.w / a.sc}" height="${b.h / a.sc}" class="gtab"/>` + chipAt({ x: X + b.w / a.sc / 2, y: Y + b.h / a.sc / 2 }, b.t.title, .01); };
FAMS.table = { name: 'Table', title: 'Put a table on the sheet: bill of materials, wire list, continuity test, notes' };
for (const t of SHEET_TABLES) TOOLS.push({ id: 'tab:' + t.id, fam: 'table', name: t.title, title: `${t.title}: on the sheet`, icon: '<span class="ms">table_view</span>', group: 4, on: 'seg', key: t.id === 'bom' ? 'i' : undefined, hint: 'click where it stands on the sheet, or drag it there',
  hit: (h, p) => ST.sheetAt && ST.sheetAt[h] ? { p, mm: toMm(h, p) } : null, preview: (h, hit) => { const b = newBlock(h, t.id); return outline(h, b, spotFor(h, b, hit.mm.x - b.w / 2, hit.mm.y - 3)); }, use: (h, hit) => { const b = newBlock(h, t.id); putTable(h, t.id, hit.mm.x - b.w / 2, hit.mm.y - 3); sheetChanged(h); },
  more: h => `<i></i><button class="topt" data-act="tabAuto" data-id="${t.id}"><span class="ms">auto_awesome</span>Where there is room</button>` + (onSheet(h, t.id) ? `<button class="topt off" data-act="tabOff" data-id="${t.id}"><span class="ms">delete</span>Take it off</button>` : '') });
const pickBeforeTables = pickTool; pickTool = function (id) { if (id.startsWith('tab:') && curH()) { const h = curH(); setShown(h, ['paper'], true, 'the sheet'); drawSvg(h, progress(h)); if (!wholeSheet()) fitSheet(h); } pickBeforeTables(id); };
const wholeSheet = () => { const p = document.querySelector('#paper .pap'), c = $('#canvas'); if (!p || !c) return false; const r = p.getBoundingClientRect(), q = c.getBoundingClientRect(); return r.left >= q.left - 2 && r.right <= q.right + 2 && r.top >= q.top - 2 && r.bottom <= q.bottom + 2; };
function sheetChanged(h) { const whole = wholeSheet(); ST.sheetPlan = null; render(); if (whole && !wholeSheet()) { fitSheet(h); render(); } if (!$('#overlay').hidden) openPrints(); }
const noRoom = (h, id) => planNow(h).out.some(t => t.id === id);
Object.assign(ACT, {
  tabAuto: el => { const h = curH(), id = el.dataset.id; ST.tool = 'select'; setOnSheet(h, id, true); ST.sel = { kind: 'group', what: 'sheet', ids: [id] }; sheetChanged(h); toast(noRoom(h, id) ? `No room for it on ${paperOf(h)}: it prints on its own page` : `${tableOf(id).title} on the sheet`, true); },
  tabOff: el => { const h = curH(), id = el.dataset.id; ST.tool = 'select'; ST.sel = null; setOnSheet(h, id, false); sheetChanged(h); toast(`${tableOf(id).title} is off the sheet${id === 'notes' ? '' : ': it prints on its own page'}`, true); },
  tabCols: el => { const h = curH(), id = el.dataset.id, v = sheetSet(h, id), b = blockIn(h, id), k = Math.max(1, Math.min(4, (b ? b.k : 1) + +el.dataset.d)), set = v === true ? { k } : Object.assign({}, v, { k }); if (v !== true && v.x !== undefined) { const nb = tableBlock(h, tableOf(id), k, bomRows(h)); Object.assign(set, stored(planNow(h).F, nb, spotFor(h, nb, b.x, b.y))); } setOnSheet(h, id, set, `${tableOf(id).title} in ${k} column${s1(k)}`); sheetChanged(h); },
});
NAV.tabDo = (act, id, d) => ACT[act]({ dataset: { id, d } });
// dragging one; a click selects it
document.addEventListener('pointerdown', e => { const g = e.target.closest && e.target.closest('#svg [data-sheettab]'), h = curH(); if (!g || !h || e.button || ST.tool !== 'select') return; e.stopImmediatePropagation(); const p = toMm(h, svgPoint(e)), b = blockIn(h, g.dataset.sheettab); if (b) ST.tabDrag = { h, id: b.t.id, b, dx: p.x - b.x, dy: p.y - b.y, x: e.clientX, y: e.clientY }; }, true);
document.addEventListener('pointermove', e => { const D = ST.tabDrag; if (!D) return; e.stopImmediatePropagation(); if (!D.moved && Math.hypot(e.clientX - D.x, e.clientY - D.y) < 4) return; if (!D.moved) { D.moved = true; D.nb = newBlock(D.h, D.id); if (D.b.below) { D.dx = D.nb.w / 2; D.dy = 3; } } const p = toMm(D.h, svgPoint(e)); D.at = spotFor(D.h, D.nb, p.x - D.dx, p.y - D.dy); ST.ghost = { tool: { preview: () => outline(D.h, D.nb, D.at) }, hit: {} }; drawGhost(D.h); }, true);
document.addEventListener('pointerup', e => { const D = ST.tabDrag; if (!D) return; ST.tabDrag = null; ST.ghost = null; e.stopImmediatePropagation(); ST.tabUp = true; if (D.moved) { putTable(D.h, D.id, D.at.x, D.at.y, 'Move ' + tableOf(D.id).title.toLowerCase()); sheetChanged(D.h); } else { ST.sel = { kind: 'group', what: 'sheet', ids: [D.id] }; ST.hi = null; render(); } }, true);
document.addEventListener('click', e => { if (!ST.tabUp) return; ST.tabUp = false; if (e.target.closest && e.target.closest('#svg')) e.stopImmediatePropagation(); }, true);
// the selection of studio-select.js knows them too
const liveBeforeTables = liveSel, panelBeforeTables = groupPanel, offBeforeTables = ACT.selOff, bareName = id => tableOf(id).title;
liveSel = s => s && s.kind === 'group' && s.what === 'sheet' ? curH() && onSheet(curH(), s.ids[0]) ? s : null : liveBeforeTables(s);
groupPanel = (sel, x) => { if (sel.what !== 'sheet') return panelBeforeTables(sel, x); const id = sel.ids[0], h = x.id, b = blockIn(h, id), v = sheetSet(h, id); return `<div class="rhead"><span class="ms" style="color:var(--accent-ink)">table_view</span><h3>${bareName(id)}</h3></div><div class="rsub">${b ? `on the sheet of ${esc(htag(h))}, ${paperOf(h)}` : `no room on ${paperOf(h)}: it prints on its own page`}</div>${b && !b.below ? `<div class="field"><label>Columns</label><span class="row"><button class="btn" data-act="tabCols" data-id="${id}" data-d="-1" ${b.k < 2 ? 'disabled' : ''}>−</button><b style="padding:0 8px">${b.k}</b><button class="btn" data-act="tabCols" data-id="${id}" data-d="1" ${b.k > 3 ? 'disabled' : ''}>+</button></span></div>` : ''}<div class="field"><label>Place</label><span>${v.x !== undefined ? `by hand <button class="link" data-act="tabAuto" data-id="${id}">where there is room</button>` : 'where there is room; drag it to move it'}</span></div><div class="row" style="padding:12px 12px 0"><button class="btn" data-act="tabOff" data-id="${id}" style="color:var(--err)"><span class="ms">delete</span>Take it off the sheet</button></div>`; };
ACT.selOff = () => { const id = selIds('sheet')[0]; if (id) ACT.tabOff({ dataset: { id } }); else offBeforeTables(); };
SHOW.unshift({ id: 'paper', title: 'Sheet and title block' });
const titleBlockFields = inTab('info', () => `<div class="rsec"><span class="ms">edit_note</span>Title block</div><div class="lnote" style="padding:0 12px 4px">Of the project: the same on every page, the schematic's too. The title, number and page come from the harness.</div>` + [['LegalOwner', 'Company'], ['ProjectName', 'Project'], ['DocumentNumber', 'Number'], ['Customer', 'Customer'], ['CreatedBy', 'Drawn by'], ['CheckedBy', 'Checked by'], ['ApprovedBy', 'Approved by'], ['DateOfIssue', 'Issued']].map(([f, t]) => `<div class="field"><label>${t}</label><input data-tb="${f}" value="${esc(projectField(f))}"></div>`).join('')); titleBlockFields.titleBlock = true; EXT.harnessSections.push(titleBlockFields);
document.addEventListener('change', e => { const f = e.target.dataset && e.target.dataset.tb; if (!f) return; const v = e.target.value.trim(); cmd('Title block: ' + f, () => { S.project = Object.assign({}, S.project, { [f]: v }); }); render(); });
document.addEventListener('dblclick', e => { if (e.target.closest && e.target.closest('#svg [data-tblock]')) ACT.titleBlock(); });
