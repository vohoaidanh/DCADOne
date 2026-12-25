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
const paperOf = h => (S.paper || {})[h] || 'A3';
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
  return bom.rows.concat(cab).concat([{ group: 'Wires', name: `${bom.wires.count} wires, cut length`, n: bom.wires.cut / 1000, unit: 'm' }]);
}
const wrapText = (s, n) => s.split(' ').reduce((L, w) => { if ((L[L.length - 1] + ' ' + w).trim().length > n) L.push(w); else L[L.length - 1] = (L[L.length - 1] + ' ' + w).trim(); return L; }, ['']);
function bomLines(rows) { const out = []; rows.forEach((r, i) => { if (!i || rows[i - 1].group !== r.group) out.push({ head: r.group }); out.push(r); }); return out; }
// ---- the tables on the drawing sheet: put on and taken off as there is room (owner 2026-12-25: "cho phép thêm bớt tuỳ ý các bảng
// bom, list dây ... đôi khi ta thiếu không gian nên cần ẩn đi"). It is part of the drawing: kept with the harness, one undo step. A
// table taken off is not lost, it prints on a page of its own. One entry each; an add-on adds its own.
//   { id, title, on: there from the start, lines(h) -> [{ head } | { cells: [text], b }], cols: [part of the width, 'end'?] }
const SHEET_TABLES = [
  { id: 'bom', title: 'Bill of materials', on: true, cols: [[.86], [.14, 'end']], lines: (h, rows) => bomLines(rows || bomRows(h)).map(l => l.head ? l : { cells: [l.name, l.unit === 'm' ? l.n.toFixed(2) + ' m' : l.n] }) },
  { id: 'wires', title: 'Wire list', on: false, cols: [[.1], [.12], [.1], [.14, 'end'], [.27], [.27]], caps: ['Wire', 'Colour', 'mm²', 'mm', 'From', 'To'], lines: h => shopWires(h).map(r => ({ cells: [r.w.num, r.w.color, r.w.csa, cutText(r), r.a.text, r.b.text], sw: r.w.color })) },
  { id: 'test', title: 'Continuity test', on: false, cols: [[.1], [.32], [.32], [.26]], caps: ['Group', 'From', 'To', 'Wires'], lines: h => testRows(h).map(r => ({ cells: [r.first ? r.net : '', r.from.text, r.to.text, r.wires.join(', ')] })) },
  { id: 'notes', title: 'Notes', on: true, cols: [[1]], lines: () => NOTES.flatMap((t, i) => wrapText(`${i + 1}. ${t}`, 62).map(l => ({ cells: [l] }))) },
];
const onSheet = (h, id) => { const v = ((S.onSheet || {})[h] || {})[id]; return v === undefined ? SHEET_TABLES.find(t => t.id === id).on : v; };
function setOnSheet(h, id, on) { const t = SHEET_TABLES.find(x => x.id === id); return cmd(`${t.title} ${on ? 'on' : 'off'} the sheet of ${htag(h)}`, () => { S.onSheet = Object.assign({}, S.onSheet, { [h]: Object.assign({}, (S.onSheet || {})[h], { [id]: on }) }); }); }
const LH = 4.1, COLW = 92;
function flow(lines, per) { // the lines of the tables in columns of so many lines; a title or a heading never last in one
  const out = [[]]; for (let i = 0; i < lines.length; i++) { const c = out[out.length - 1], l = lines[i]; let keep = 1; if (l.title) keep = 3 + (lines[i + 1] && lines[i + 1].caps ? 1 : 0); else if (l.head || l.caps) keep = 2; if (c.length && c.length + keep > per) out.push([l]); else c.push(l); } return out;
}
// what goes where on the drawing sheet. The tables stand in columns beside the harness, or in a band under it, whichever lets the
// harness be drawn larger; what finds no room is left out here (P.out) and prints on its own page.
function sheetPlan(h, how) {
  const F = frameOf(paperOf(h)), W = F.R - F.L, H = F.tbTop - F.T, corner = F.tbL - F.L >= 60, notes = onSheet(h, 'notes') && corner, want = SHEET_TABLES.filter(t => onSheet(h, t.id) && !(t.id === 'notes' && corner)), rows = bomRows(h), n = Math.floor(W / COLW), modes = {}; let list = want.slice();
  const linesOf = ts => ts.flatMap((t, i) => [...(i ? [{ gap: true }] : []), { title: t.title, t }, ...(t.caps ? [{ caps: t.caps, t }] : []), ...t.lines(h, rows).map(l => ({ ...l, t }))]);
  for (; list.length; list.pop()) { const L = linesOf(list), side = Math.floor((H - 5) / LH); for (let k = 1; k <= 3 && k * (COLW + 2) <= W * .45; k++) { const c = flow(L, side); if (c.length <= k) { modes['side' + c.length] = c; break; } }
    if (n >= 2) for (let per = Math.ceil(L.length / n); per * LH + 5 <= H * .45; per++) { const c = flow(L, per); if (c.length <= n) { modes.band = c; break; } } if (Object.keys(modes).length) break; }
  const out = want.filter(t => !list.includes(t)), can = Object.keys(modes), mode = can.includes(how) ? how : can[0] || 'none', cols = modes[mode] || [], bandH = mode === 'band' ? Math.max(...cols.map(c => c.length)) * LH + 5 : 0, sideW = mode.startsWith('side') ? cols.length * COLW : 0;
  return { F, rows, can, mode, cols, bandH, sideW, notes, out, area: { x: F.L + 4, y: F.T + 4, w: W - 8 - (sideW ? sideW + 2 : 0), h: H - 8 - bandH } };
}
const SMAX = .36; // mm for one unit of the page: a small harness is not blown up
function placeOnSheet(h, bb) { // kept while the harness still fits, so the sheet does not move at every change
  const scale = A => Math.min(A.w / bb.width, A.h / bb.height, SMAX), was = (ST.sheetAt || {})[h], first = sheetPlan(h); let P = first; for (const m of first.can) { const Q = sheetPlan(h, m); if (scale(Q.area) > scale(P.area) * 1.02) P = Q; } const best = scale(P.area);
  if (was && was.id === P.F.id && was.sc <= SMAX && was.sc >= best * .72) { const Q = sheetPlan(h, was.mode), A = Q.area, x = bb.x * was.sc + was.tx, y = bb.y * was.sc + was.ty; if (Q.mode === was.mode && x >= A.x - .5 && y >= A.y - .5 && x + bb.width * was.sc <= A.x + A.w + .5 && y + bb.height * was.sc <= A.y + A.h + .5) return Object.assign(Q, was); }
  const A = P.area, at = { id: P.F.id, mode: P.mode, sc: best, tx: A.x + (A.w - bb.width * best) / 2 - bb.x * best, ty: A.y + (A.h - bb.height * best) / 2 - bb.y * best }; (ST.sheetAt = ST.sheetAt || {})[h] = at; return Object.assign(P, at);
}
function sheetParts(h, P, page) { // all but the harness itself
  const F = P.F; let g = frameSvg(F, sheetFields(h, 'Harness drawing', page));
  if (P.cols.length) { const side = P.sideW, w = side ? COLW : (F.R - F.L) / Math.max(P.cols.length, 1), x0 = side ? F.R - side : F.L, y0 = side ? F.T : F.tbTop - P.bandH;
    g += `<path d="${side ? P.cols.map((c, i) => `M${x0 + i * w},${F.T} V${F.tbTop}`).join(' ') + ` M${x0},${F.tbTop} H${F.R}` : `M${F.L},${y0} H${F.R} M${F.L},${F.tbTop} H${F.R}`}" class="fr2"/>`;
    P.cols.forEach((c, i) => { const x = x0 + i * w + 3, wi = w - 6; let y = y0 + 1.4, last = null; const part = {}; c.forEach(l => { const top = y; y += LH; if (l.gap) return; const id = l.t.id; part[id] = part[id] || { y0: top, g: '' }; part[id].y1 = y; if (l.title) { part[id].g += `<text x="${x}" y="${y}" class="sh2">${esc(l.title.toUpperCase())}</text>`; return; } if (l.head) { part[id].g += `<text x="${x}" y="${y}" class="sg">${esc(l.head)}</text>`; return; }
        let cx = x + (l.caps || l.t.id !== 'bom' ? 0 : 1.5); (l.caps || l.cells).forEach((v, j) => { const [cw, end] = l.t.cols[j], ww = cw * wi, t = String(v), sw = l.sw && j === 1, room = ww - 1 - (sw ? 4 : 0), fs = l.caps ? 2.5 : Math.min(2.6, room / Math.max(1, t.length * .56)); if (sw) part[id].g += `<rect x="${cx}" y="${y - 2.3}" width="3" height="2.4" fill="${WIRE_RGB[l.sw] || '#ccc'}" stroke="#1d2733" stroke-width=".2"/>`; if (t) part[id].g += `<text x="${end ? (l.t.id === 'bom' ? x + wi : cx + ww - 3) : cx + (sw ? 4 : 0)}" y="${y}" ${end ? 'text-anchor="end"' : ''} class="${l.caps ? 'sg' : 'st'}" style="font-size:${fs.toFixed(2)}px">${esc(t)}</text>`; cx += ww; }); });
      for (const [id, p] of Object.entries(part)) g += `<g class="shtab" data-sheettab="${id}"><rect x="${x - 2}" y="${p.y0 + .6}" width="${w - 2}" height="${p.y1 - p.y0 + .6}" class="shhit"/>${p.g}</g>`; }); }
  if (P.notes) { const n = Math.floor((F.tbL - F.L - 7) / 1.32); let y = F.tbTop + 5; g += `<g class="shtab" data-sheettab="notes"><rect x="${F.L}" y="${F.tbTop}" width="${F.tbL - F.L}" height="${F.B - F.tbTop}" class="shhit"/><path d="M${F.L},${F.tbTop} H${F.tbL}" class="fr2"/><text x="${F.L + 3}" y="${y}" class="sh2">NOTES</text>`; NOTES.forEach((t, i) => wrapText(`${i + 1}. ${t}`, n).forEach(l => { y += 3.5; g += `<text x="${F.L + 3}" y="${y}" class="st">${esc(l)}</text>`; })); g += '</g>'; }
  return g;
}
const letterMm = sc => 10 * sc * .72; // the letters of the connector tables, on paper
function sheetSvg(h, page) {
  const hid = ST.hide; ST.hide = {}; drawSvg(h, progress(h)); // the shop gets everything, whatever the page hides now
  const c = document.getElementById('content'), bb = c.getBBox(), P = placeOnSheet(h, bb.width ? bb : { x: 0, y: 0, width: 100, height: 100 }), html = c.innerHTML.replace(/class="(seghit|nodehit|bg|selglow|hipath|nodesel)[^"]*"/g, 'class="$1" visibility="hidden"');
  ST.hide = hid; drawSvg(h, progress(h));
  const ready = sheetReadiness(h), A = P.area, mx = A.x + A.w / 2, my = A.y + A.h / 2;
  return sheetPage(P.F, `${sheetParts(h, P, page)}<g class="hdraw" transform="translate(${P.tx},${P.ty}) scale(${P.sc})">${html}</g>` + (ready.length ? `<g class="nfp"><text x="${mx}" y="${my}" text-anchor="middle" transform="rotate(-18 ${mx} ${my})">NOT FOR PRODUCTION</text><text x="${mx}" y="${my + 13}" text-anchor="middle" class="why" transform="rotate(-18 ${mx} ${my + 13})">${esc(ready.join(' · '))}</text></g>` : ''));
}
const sheetPage = (F, inner, cls) => `<svg class="sheetsvg pg-${F.id} ${cls || ''}" viewBox="0 0 ${F.w} ${F.h}" style="aspect-ratio:${F.w}/${F.h}" xmlns="http://www.w3.org/2000/svg">${inner}</svg>`;
// what another feature draws for itself on 400 × 277 (the overview, the marked wires), put on a sheet with the frame of the project
function framed(svg, v) { const F = frameOf('A3'), k = Math.min((F.R - F.L - 4) / 400, (F.tbTop - F.T - 3) / 277), cls = /class="([^"]*)"/.exec(svg)[1], inner = svg.replace(/^<svg[^>]*>/, '').replace(/<\/svg>\s*$/, '').replace(/<rect[^>]*class="fr2?"[^>]*\/>/g, '').replace(/<rect width="420" height="297" fill="#fff"\/>/, '');
  return sheetPage(F, frameSvg(F, v) + `<g class="${cls}" transform="translate(${F.L + 2 + ((F.R - F.L - 4) - 400 * k) / 2 - 10 * k},${F.T + 1.5 - 10 * k}) scale(${k})">${inner}</g>`, /marksheet/.test(cls) ? 'marksheet' : ''); }

// ---- the sheet on the page while the harness is built
const paperShown = h => !!h && !ST.hide.paper && !!(ST.sheetAt || {})[h];
EXT.drawn.push(h => {
  const c = document.getElementById('content'); if (!c || ST.hide.paper || !Object.keys(topo(h).segs).length) return; if (!(ST.drag && ST.drag.moved && ST.drag.kind !== 'pan')) { const bb = c.getBBox(); if (bb.width) placeOnSheet(h, bb); }
  const at = (ST.sheetAt || {})[h]; if (!at) return; const P = Object.assign(sheetPlan(h, at.mode), at), g = document.createElementNS('http://www.w3.org/2000/svg', 'g'); g.id = 'paper'; g.setAttribute('class', 'sheetsvg live'); g.setAttribute('transform', `scale(${1 / at.sc}) translate(${-at.tx},${-at.ty})`); g.innerHTML = sheetParts(h, P); c.parentNode.insertBefore(g, c);
});
// F: the harness alone, F again: the whole sheet
function fitSheet(h) {
  const at = paperShown(h) && ST.sheetAt[h], box = $('#canvas'); if (!at || !box) { fit(h); return; }
  const F = frameOf(at.id), TRAY = 72, W = F.w / at.sc, H = F.h / at.sc, s = Math.min((box.clientWidth - TRAY - 14) / W, (box.clientHeight - 48) / H, 1.4); ST.view[h] = { s, x: -at.tx / at.sc - ((box.clientWidth - TRAY) / s - W) / 2 - TRAY / s, y: -at.ty / at.sc - ((box.clientHeight - 30) / s - H) / 2 };
}
ACT.fit = () => { const h = curH(); if (!h) return; const was = Object.assign({}, viewOf(h)); fit(h); const v = ST.view[h]; if (Math.abs(was.s - v.s) < 1e-3 && Math.abs(was.x - v.x) < 2 && Math.abs(was.y - v.y) < 2) fitSheet(h); render(); };
EXT.toolbar.push(Object.assign(h => `<button class="tb" data-act="paperMenu" title="The size of the sheet this harness is drawn on"><span class="ms">description</span>${paperOf(h)}<span class="ms sm">expand_more</span></button>`, { at: 5 }));
function letterOn(h, id) { const c = document.getElementById('content'), bb = c && c.getBBox(); if (!bb || !bb.width) return null; const was = S.paper; S.paper = Object.assign({}, was, { [h]: id }); const P = sheetPlan(h), sc = Math.max(...P.can.map(m => sheetPlan(h, m)).concat([P]).map(Q => Math.min(Q.area.w / bb.width, Q.area.h / bb.height, SMAX))); if (was) S.paper = was; else delete S.paper; return letterMm(sc); }
Object.assign(NAV, { paper: id => { const h = curH(); if (paperOf(h) !== id) { cmd(`${htag(h)} on ${id}`, () => { S.paper = Object.assign({}, S.paper, { [h]: id }); }); delete (ST.sheetAt || {})[h]; delete ST.hide.paper; } render(); fitSheet(h); render(); if (!$('#overlay').hidden) openPrints(); }, paperShow: () => { hideKey('paper', !ST.hide.paper); render(); (ST.hide.paper ? fit : fitSheet)(curH()); render(); }, titleBlock: () => ACT.titleBlock() });
Object.assign(ACT, {
  paperMenu: el => { const h = curH(), r = el.getBoundingClientRect(), x = r.left, y = r.bottom + 4, tick = (on, text, data) => `<label class="mcheck"><input type="checkbox" ${data} ${on ? 'checked' : ''}>${text}</label>`;
    const open = () => { const out = sheetPlan(h, ((ST.sheetAt || {})[h] || {}).mode).out; showMenu(x, y, `<div class="mh">Paper of ${esc(htag(h))}</div>` + Object.keys(PAPERS).map(id => { const mm = letterOn(h, id); return mi(id === paperOf(h) ? 'radio_button_checked' : 'radio_button_unchecked', `${id}<span class="mk2">${mm ? `letters ${mm.toFixed(1)} mm${mm < 1.5 ? ', small' : ''}` : ''}</span>`, ['paper', id]); }).join('')
      + '<div class="msep"></div><div class="mh">On the sheet</div>' + SHEET_TABLES.map(t => tick(onSheet(h, t.id), t.title + (out.includes(t) ? '<span class="mk2">no room: own page</span>' : ''), `data-tab="${t.id}"`)).join('') + tick(ST.tables, 'Connector tables', 'data-tab="connectors"') + '<div class="msep"></div>' + mi('visibility', ST.hide.paper ? 'Show the sheet here' : 'Hide the sheet here', ['paperShow']) + mi('edit_note', 'Title block…', ['titleBlock']),
      m => m.querySelectorAll('[data-tab]').forEach(c => { c.onchange = () => { if (c.dataset.tab === 'connectors') ST.tables = c.checked; else setOnSheet(h, c.dataset.tab, c.checked); sheetChanged(h); open(); }; })); }; open(); },
  titleBlock: () => { $('#overlay').hidden = true; ST.sel = null; ST.tabs.harness = 'info'; render(); const e = document.querySelector('#right [data-tb]'); if (e) e.focus(); },
  printSheet: () => window.print(),
});
// after a change of what is on the sheet: laid out anew, the page follows, an open print too
function sheetChanged(h) { delete (ST.sheetAt || {})[h]; delete ST.hide.paper; const whole = !document.getElementById('paper') || document.getElementById('paper').getBoundingClientRect().width < $('#canvas').clientWidth; render(); if (whole) { fitSheet(h); render(); } if (!$('#overlay').hidden) openPrints(); }
NAV.sheetTab = (id, on) => { const h = curH(); setOnSheet(h, id, on); sheetChanged(h); toast(`${SHEET_TABLES.find(t => t.id === id).title} ${on ? 'on the sheet' : 'off the sheet: ' + (id === 'notes' ? 'put it back from the paper button' : 'it prints on its own page')}`, true); };
NAV.sheetTabs = () => ACT.paperMenu(document.querySelector('#center [data-act="paperMenu"]'));
document.addEventListener('contextmenu', e => { const t = e.target.closest && e.target.closest('#svg [data-sheettab]'); if (!t) return; e.preventDefault(); e.stopImmediatePropagation(); const T = SHEET_TABLES.find(x => x.id === t.dataset.sheettab); showMenu(e.clientX, e.clientY, `<div class="mh">${T.title}</div>` + mi('visibility_off', 'Take it off the sheet', ['sheetTab', T.id, false]) + mi('checklist', 'What is on the sheet…', ['sheetTabs'])); }, true);
SHOW.unshift({ id: 'paper', title: 'Sheet and title block' });
EXT.harnessSections.push(inTab('info', () => `<div class="rsec"><span class="ms">edit_note</span>Title block</div><div class="lnote" style="padding:0 12px 4px">Of the project: the same on every page, the schematic's too. The title, number and page come from the harness.</div>` + [['LegalOwner', 'Company'], ['ProjectName', 'Project'], ['DocumentNumber', 'Number'], ['Customer', 'Customer'], ['CreatedBy', 'Drawn by'], ['CheckedBy', 'Checked by'], ['ApprovedBy', 'Approved by'], ['DateOfIssue', 'Issued']].map(([f, t]) => `<div class="field"><label>${t}</label><input data-tb="${f}" value="${esc(projectField(f))}"></div>`).join('')));
document.addEventListener('change', e => { const f = e.target.dataset && e.target.dataset.tb; if (!f) return; const v = e.target.value.trim(); cmd('Title block: ' + f, () => { S.project = Object.assign({}, S.project, { [f]: v }); }); render(); });
document.addEventListener('dblclick', e => { if (e.target.closest && e.target.closest('#svg [data-tblock]')) ACT.titleBlock(); });
