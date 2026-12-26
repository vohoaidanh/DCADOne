// Harness Studio feature S20: the tables the shop works with (owner 2026-12-25), all from the data, nothing typed twice:
//   Cut list   - what to cut and crimp, wires alike together so that the reel and the tool are changed once
//   Continuity - from which cavity to which, to tick when the harness is done; ends at inline connectors (D-H41)
//   Markers    - two for each wire, the number alone or with the harness (D-H41); a file for the label printer
// Each is a list of pages of rows on the plot frame of the project (studio-sheet.js), and a CSV file (OU-01: UTF-8, ';', '.').
// One window for all prints of a harness. An add-on adds an entry to PRINTS.
//   { id, title, icon, type, pages(h) -> [svg], csv(h) -> rows, drawing: the size of its sheet is chosen per harness }
'use strict';
// ---- the ends of a wire, as the shop needs them
const stripOf = part => part ? part.strip || (part.stud ? ({ 35: 15, 25: 13 })[part.mm2[1]] || (part.mm2[1] >= 6 ? 9 : 7) : /^ss/.test(part.id) ? 5 : 6.5) : null; // made up for the mockup, as the parts are; from the terminal's data in dcad
function wireEnd(h, w, pin) { // where it goes, what is crimped on it
  const k = placedKey(w, pin), kind = k.startsWith('cab:') ? 'gland' : itemKind(k); let part = null, seal = null, at = k.startsWith('cab:') ? pinAtName(pin) : kind === 'splice' ? pin.dev : label(k), pos = kind === 'connector' || kind === 'gland' ? (kind === 'gland' ? '' : pin.pin) : kind === 'splice' ? '' : pin.pin;
  if (kind === 'connector') { const c = (chartOf(k).cav || {})[pin.pin] || {}; part = c.term && termById(c.term); seal = c.seal && sealById(c.seal); } else if (!k.startsWith('cab:') && isDirect(k)) part = directPart(w, pin);
  return { k, kind, at, pos, part, seal, text: at + (pos ? ':' + pos : ''), need: (kind === 'connector' || DIRECT.includes(kind)) && harness(h).topology, pin };
}
const partText = e => e.part ? partSizes(e.part.name).replace('Ring terminal ', 'Ring ').replace('Push-on socket', 'Push-on').replace('One-way connector, sealed', 'One-way') : e.kind === 'splice' ? 'in the splice' : e.kind === 'gland' ? 'on site' : e.need ? 'to choose' : '';
function shopWires(h) { // every wire of the harness with its cut length; a harness inside a cabinet has none yet
  const top = harness(h).topology; return (top ? routes(h) : wiresOfH(h).map(w => ({ w, cut: null, check: false }))).map(r => ({ ...r, a: wireEnd(h, r.w, r.w.a), b: wireEnd(h, r.w, r.w.b), cable: cableOfWire(r.w) })).sort((x, y) => byNum(x.w.num, y.w.num));
}
const cutText = r => r.cut ? r.cut + (r.inOpen ? ` + ${r.inOpen}` : '') + (r.check || r.inOpen ? ' ?' : '') : harness(wireHarness(r.w).h).topology ? 'no path' : 'on site';

// ---- the rows
function cutRows(h) { // [{ head }] and [{ r }]: loose wires by type, size and colour (as in the bill of materials), the longest first; then the cables with their cores
  const all = shopWires(h), out = [];
  for (const g of wireGroups(all)) { const L = g.rs.sort((a, b) => (b.cut || 0) - (a.cut || 0)), mm = g.mm; out.push({ head: reelName(g), more: `${L.length} wire${s1(L.length)}${mm ? ` · ${(mm / 1000).toFixed(2)} m` : ''}`, color: g.color }); L.forEach(r => out.push({ r })); }
  for (const c of [...new Set(all.map(r => r.cable).filter(Boolean))]) { const L = all.filter(r => r.cable === c), mm = Math.max(0, ...L.map(r => r.cut || 0)); out.push({ head: `Cable ${c.tag}`, more: `${c.name} · cut ${mm || '?'}${L.some(r => r.check) ? ' ?' : ''} mm`, cable: c, mm }); L.forEach(r => out.push({ r, core: true })); }
  return out;
}
function testRows(h) { // what is one net inside this harness: the first end against each other end
  const top = {}, find = x => { while (top[x] !== x) x = top[x]; return x; }, ends = {}, id = e => e.kind === 'splice' ? 'sp:' + e.pin.dev : pinText(e.pin), rows = shopWires(h); for (const r of rows) for (const e of [r.a, r.b]) { const q = id(e); if (!top[q]) top[q] = q; ends[q] = e; }
  for (const r of rows) top[find(id(r.a))] = find(id(r.b)); const nets = {}; for (const q of Object.keys(ends)) (nets[find(q)] = nets[find(q)] || []).push(q); const out = [], rank = { connector: 0, gland: 1, stud: 2, ground: 3 }; let n = 0;
  const list = Object.values(nets).map(qs => ({ pts: qs.filter(q => ends[q].kind !== 'splice').sort((a, b) => (rank[ends[a].kind] || 0) - (rank[ends[b].kind] || 0) || a.localeCompare(b, undefined, { numeric: true })), wires: rows.filter(r => qs.includes(id(r.a))) })).filter(x => x.pts.length > 1).sort((x, y) => byNum(x.wires[0].w.num, y.wires[0].w.num));
  for (const x of list) { n++; x.pts.slice(1).forEach((q, i) => out.push({ net: n, first: !i, from: ends[x.pts[0]], to: ends[q], wires: x.wires.map(r => r.w.num), colors: [...new Set(x.wires.map(r => r.w.color))] })); }
  return out;
}
ST.markWith = false; // markers: the number alone, or with the harness (a choice of the project)
const markText = (h, w) => ST.markWith ? htag(h) + '-' + w.num : w.num;
function markerRows(h) { return shopWires(h).filter(r => !r.cable).flatMap(r => [[r.a, r.b], [r.b, r.a]].map(([e, o]) => ({ text: markText(h, r.w), at: e.text, to: o.text, od: OD[r.w.csa] || 2, w: r.w }))); }

// ---- a table on the sheets of the project: columns [title, width, right?], rows drawn by cells(row) -> [text] or { head, more }
const TABLE_PAPER = 'A4';
function tablePages(h, type, title, note, cols, rows, cells) {
  const F = frameOf(TABLE_PAPER), W = F.R - F.L - 6, all = cols.reduce((n, c) => n + c[1], 0), k = W / all, x0 = F.L + 3, RH = 5.4, top = F.T + 17, per = Math.floor((F.tbTop - top - 3) / RH), pages = []; let page = [], left = per;
  rows.forEach((r, i) => { const need = r.head && rows[i + 1] ? 2 : 1; if (left < need) { pages.push(page); page = []; left = per; } page.push(r); left--; }); pages.push(page);
  return pages.map(rs => (no, of) => { let y = F.T + 7, g = `<text x="${x0}" y="${y}" class="sh2">${esc(title)}</text><text x="${F.R - 3}" y="${y}" class="st" text-anchor="end">${esc(note)}</text>`; y = top - 2; let x = x0;
    for (const c of cols) { g += `<text x="${c[2] ? x + c[1] * k - 2 : x + 1}" y="${y}" ${c[2] ? 'text-anchor="end"' : ''} class="sg">${esc(c[0])}</text>`; x += c[1] * k; } g += `<line x1="${x0}" y1="${top}" x2="${x0 + W}" y2="${top}" class="fr2"/>`; y = top;
    for (const r of rs) { const ty = y + 3.8; if (r.head) g += `<rect x="${x0}" y="${y + .3}" width="${W}" height="${RH - .6}" fill="#eef1f5"/>${r.color ? `<rect x="${x0 + 1}" y="${y + 1.2}" width="5" height="3" fill="${WIRE_RGB[r.color] || '#ccc'}" stroke="#1d2733" stroke-width=".2"/>` : ''}<text x="${x0 + (r.color ? 7.5 : 1)}" y="${ty}" class="st b">${esc(r.head)}</text><text x="${x0 + W - 2}" y="${ty}" class="st" text-anchor="end">${esc(r.more || '')}</text>`;
      else { x = x0; cells(r).forEach((c, i) => { const w = cols[i][1] * k; if (c === true) g += `<rect x="${x + 1}" y="${y + 1.1}" width="3.2" height="3.2" fill="#fff" stroke="#1d2733" stroke-width=".3"/>`; else if (c) { const o = typeof c === 'object' ? c : { t: c }, s = String(o.t), fit = Math.min(1, (w - (o.sw ? 6 : 2)) / (s.length * (o.b ? 1.95 : 1.55))); if (o.sw) g += `<rect x="${x + 1}" y="${y + 1.4}" width="4" height="2.6" fill="${WIRE_RGB[o.sw] || '#ccc'}" stroke="#1d2733" stroke-width=".2"/>`; g += `<text x="${cols[i][2] ? x + w - 2 : x + (o.sw ? 6.2 : 1)}" y="${ty}" ${cols[i][2] ? 'text-anchor="end"' : ''} class="st ${o.b ? 'b' : ''} ${o.todo ? 'todo' : ''}" ${fit < 1 ? `style="font-size:${(o.b ? 3 : 2.7) * fit}px"` : ''}>${esc(s)}</text>`; } x += w; }); g += `<line x1="${x0}" y1="${y + RH}" x2="${x0 + W}" y2="${y + RH}" class="mkr"/>`; } y += RH; }
    return sheetPage(F, frameSvg(F, sheetFields(h, type, `${no} / ${of}`)) + g); });
}
const draftNote = h => { if (!harness(h).topology) return ''; const L = shopWires(h), cab = (L.find(r => r.inOpen) || {}).inOpen; return [L.some(r => r.check) && '? = a length on the way is not typed yet', cab && `+ ${cab} ? = and what it goes on inside ${cab}, not said yet`].filter(Boolean).join('; '); };
const endCells = e => [{ t: e.text, b: true }, { t: partText(e), todo: e.need && !e.part }, e.part ? stripOf(e.part) + '' : '', e.seal ? e.seal.short : ''];
const placeOf = e => e.k.startsWith('cab:') ? 'inside ' + e.k.slice(4).split('/')[0] : itemDesc(e.k).split(' · ')[0];
const PRINTS = [
  { id: 'drawing', title: 'Drawing', icon: 'draw', type: 'Harness drawing', drawing: true, when: h => harness(h).topology, pages: h => Array.from({ length: topo(h).sheet ? topo(h).sheet.n : 1 }, (_, i) => (no, of) => sheetSvg(h, `${no} / ${of}`, i)).concat(onSheet(h, 'bom') && !noRoom(h, 'bom') ? [] : bomPages(h)), csv: h => [['Group', 'Part', 'Quantity', 'Unit', 'Note']].concat(bomRows(h).map(r => [r.group, r.name, r.unit === 'm' ? r.n.toFixed(2) : r.n, r.unit, r.more || ''])), file: 'bom' },
  { id: 'cut', title: 'Cut list', icon: 'content_cut', type: 'Cut list', file: 'cut-list',
    pages: h => tablePages(h, 'Cut list', 'CUT LIST', draftNote(h), [['', 6], ['Wire', 13], ['mm', 15, 1], ['End A', 28], ['Terminal A', 41], ['Strip', 9, 1], ['Seal', 14], ['End B', 28], ['Terminal B', 41], ['Strip', 9, 1], ['Seal', 14], ['Marker', 14]], cutRows(h), x => [true, { t: x.r.w.num, b: true }, x.core ? '' : { t: cutText(x.r), b: true, todo: !!x.r.check }, ...endCells(x.r.a), ...endCells(x.r.b), x.core ? { t: x.r.w.color, sw: x.r.w.color } : markText(h, x.r.w)]),
    csv: h => [['Harness', 'Wire', 'Cable', 'Colour', 'mm2', ...(awg() ? ['AWG'] : []), 'Type', 'Length mm', 'Draft', 'End A', 'Cavity A', 'Terminal A', 'Strip A', 'Seal A', 'End B', 'Cavity B', 'Terminal B', 'Strip B', 'Seal B', 'Marker']].concat(cutRows(h).filter(x => x.r).map(({ r }) => [htag(h), r.w.num, r.cable ? r.cable.tag : '', r.w.color, r.w.csa, ...(awg() ? [sizeNo(r.w.csa)] : []), r.cable ? '' : wireType(r.w), r.cut || '', r.check ? 'yes' : '', ...[r.a, r.b].flatMap(e => [e.at, e.pos, partText(e), e.part ? stripOf(e.part) : '', e.seal ? e.seal.name : '']), markText(h, r.w)])) },
  { id: 'test', title: 'Continuity', icon: 'electrical_services', type: 'Continuity test', file: 'continuity',
    pages: h => { const rows = testRows(h), n = rows.length ? rows[rows.length - 1].net : 0; return tablePages(h, 'Continuity test', 'CONTINUITY TEST', `Each row connects. Then: no connection between two of the ${n} groups`, [['', 6], ['Group', 12], ['From', 34], ['', 42], ['To', 34], ['', 42], ['Wires', 34], ['Colour', 22]], rows, r => [true, r.first ? { t: r.net, b: true } : '', { t: r.from.text, b: true }, placeOf(r.from), { t: r.to.text, b: true }, placeOf(r.to), r.wires.join(', '), { t: r.colors.join(', '), sw: r.colors[0] }]); },
    csv: h => [['Harness', 'Group', 'From', 'Cavity', 'To', 'Cavity', 'Expected', 'Wires']].concat(testRows(h).map(r => [htag(h), r.net, r.from.at, r.from.pos, r.to.at, r.to.pos, 'continuity', r.wires.join(' ')])) },
  { id: 'markers', title: 'Markers', icon: 'sell', type: 'Wire markers', file: 'markers', pages: h => markerPages(h), csv: h => [['Text', 'Harness', 'Wire', 'At', 'Goes to', 'Outside diameter']].concat(markerRows(h).map(m => [m.text, htag(h), m.w.num, m.at, m.to, m.od])) },
];
const bomPages = h => tablePages(h, 'Bill of materials', 'BILL OF MATERIALS', '', [['', 6], ['Part', 150], ['Quantity', 30, 1]], bomLines(bomRows(h)), r => [true, r.sw ? { t: `${r.name} · ${r.more}`, sw: r.sw } : r.name, r.unit === 'm' ? r.n.toFixed(2) + ' m' : String(r.n)]);
function markerPages(h) { // drawn as they are cut: the text large, where it goes beside it
  const F = frameOf(TABLE_PAPER), M = markerRows(h), cw = 42, ch = 11.5, cols = Math.floor((F.R - F.L - 6) / cw), rows = Math.floor((F.tbTop - F.T - 14) / ch), per = cols * rows, out = []; for (let i = 0; i < Math.max(1, M.length); i += per) { const part = M.slice(i, i + per);
    out.push((no, of) => sheetPage(F, frameSvg(F, sheetFields(h, 'Wire markers', `${no} / ${of}`)) + `<text x="${F.L + 3}" y="${F.T + 7}" class="sh2">WIRE MARKERS</text><text x="${F.R - 3}" y="${F.T + 7}" class="st" text-anchor="end">Two for each wire${cableList().some(c => coresOf(c).some(w => wireHarness(w).h === h)) ? '; the cores of a cable take none' : ''}</text>` + part.map((m, j) => { const x = F.L + 3 + (j % cols) * cw, y = F.T + 11 + Math.floor(j / cols) * ch; return `<g><rect x="${x}" y="${y}" width="${cw - 2}" height="${ch - 2}" rx="1" fill="#fff" stroke="#1d2733" stroke-width=".3"/><text x="${x + 2.5}" y="${y + 6.6}" class="mkx" ${m.text.length > 4 ? 'style="font-size:4.4px"' : ''}>${esc(m.text)}</text><text x="${x + cw - 4}" y="${y + 4}" text-anchor="end" class="st">${esc(m.at)}</text><text x="${x + cw - 4}" y="${y + 7.6}" text-anchor="end" class="st dim">to ${esc(m.to)}</text></g>`; }).join(''))); }
  return out;
}

// ---- one window for the prints
const printsOf = h => PRINTS.filter(p => !p.when || p.when(h));
const drawPages = fs => fs.map((f, i) => f(i + 1, fs.length));
function openPrints() {
  const h = ST.h && harness(ST.h) ? ST.h : null, list = h ? printsOf(h) : [], now = ST.sheet === 'overview' ? null : list.find(p => p.id === ST.sheet) || list[0];
  if (now && ST.page === 'overview') openHarness(h); // its drawing is drawn on its own page
  const pages = now ? drawPages(now.pages(h)) : [framed(overviewSvg(), { 'Sheet.Title': 'Harnesses of the machine', 'Sheet.Type': 'Overview', page: '1 / 1', Revision: '-' })];
  $('#overlay').innerHTML = `<div class="ovbox prints"><div class="ovhead">${h ? `<span class="sw" style="background:${harness(h).color}"></span><b class="mono">${esc(htag(h))}</b><span class="segs ptabs2">${list.map(p => `<button class="${p === now ? 'on' : ''}" data-act="printTab" data-id="${p.id}">${p.title}</button>`).join('')}</span>` : ''}<button class="btn ${now ? '' : 'primary'}" data-act="printTab" data-id="overview">All harnesses</button><span class="sp"></span>
      ${now && now.id === 'markers' ? `<label class="mchk"><input type="checkbox" id="markWith" ${ST.markWith ? 'checked' : ''}>with ${esc(htag(h))}</label>` : ''}${now && now.drawing ? `<button class="btn" data-act="paperMenu"><span class="ms">description</span>${paperOf(h)}<span class="ms">expand_more</span></button>` : ''}
      ${now && now.drawing && hiddenCount() ? `<span class="hidn">${hiddenCount()} hidden on ${esc(htag(h))}</span><button class="link" data-act="lookShow">Show everything</button>` : ''}${now && now.csv ? `<button class="btn" data-act="printCsv" title="${now.drawing ? 'The bill of materials' : 'This table'} for Excel, a cutting machine or a label printer"><span class="ms">download</span>CSV</button>` : ''}<button class="btn" data-act="printSheet" title="Print or save as PDF"><span class="ms">print</span>Print</button>${h ? `<button class="btn primary" data-act="printAll" title="The drawing and every table of ${esc(htag(h))}, one after the other">Print all</button>` : ''}<button class="btn" data-act="closeOverlay" title="Close (Esc)"><span class="ms">close</span></button></div>
    <div class="ovbody sheetbody many" data-n="${pages.length}">${pages.join('')}</div></div>`;
  ST.ovDraw = null; $('#overlay').hidden = false; status();
}
function openSheet(which) { M.views++; ST.sheet = which === 'sheet' ? 'drawing' : which || (ST.page === 'overview' ? 'overview' : 'drawing'); openPrints(); }
const csvText = rows => '\ufeff' + rows.map(r => r.map(c => { const s = c === null || c === undefined ? '' : String(c); return /[;"\n]/.test(s) ? '"' + s.replace(/"/g, '""') + '"' : s; }).join(';')).join('\r\n') + '\r\n';
Object.assign(ACT, {
  openSheet: () => openSheet(), printTab: el => { ST.sheet = el.dataset.id; openPrints(); },
  printCsv: () => { const h = ST.h, p = printsOf(h).find(x => x.id === ST.sheet) || printsOf(h)[0], a = document.createElement('a'); a.href = URL.createObjectURL(new Blob([csvText(p.csv(h))], { type: 'text/csv;charset=utf-8' })); a.download = `${htag(h)}-${p.file}.csv`; a.click(); setTimeout(() => URL.revokeObjectURL(a.href), 1000); toast(`${a.download} saved`); },
  printAll: () => { const h = ST.h; if (ST.page === 'overview') openHarness(h); const fs = printsOf(h).flatMap(p => p.pages(h)), box = $('#overlay .sheetbody'); box.innerHTML = drawPages(fs).join(''); box.dataset.n = fs.length; window.print(); },
});
document.addEventListener('change', e => { if (e.target.id === 'markWith') { ST.markWith = e.target.checked; openPrints(); } });
// the harness inside a cabinet prints its tables too
const centreBeforeShop = centre;
centre = function () { centreBeforeShop(); const x = ST.page !== 'overview' && ST.h && harness(ST.h), bar = $('#center .cbar'); if (x && !x.topology && bar) bar.insertAdjacentHTML('beforeend', '<span class="sp"></span><button class="tb" data-act="openSheet"><span class="ms">print</span>Print</button>'); };
