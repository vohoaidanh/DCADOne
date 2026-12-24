// Harness Studio feature S6: the shop's prints (M4). (1) The harness sheet on A3: the drawing as it is on the page (bundles,
// lengths, connector tables, protections), the bill of materials, notes, the revision table and the title block - all from
// the data, nothing typed twice. A sheet with lengths not typed, parts not chosen or errors carries NOT FOR PRODUCTION and
// why. (2) The overview of the machine's harnesses: which harness meets which, through which wall connector, inline
// connector, gland or shared ground point - the first page the engineer and the shop look at (workflow §9).
'use strict';
function sheetReadiness(h) {
  const p = progress(h), out = [];
  if (p.toType) out.push(`${p.toType} length${p.toType > 1 ? 's' : ''} not typed`);
  if (p.rs.length - p.routed) out.push(`${p.rs.length - p.routed} wire${p.rs.length - p.routed > 1 ? 's' : ''} with no path`);
  if (typeof openChoices === 'function') { const oc = openChoices(h), n = openCount(oc); if (n) out.push(`${n} part${n > 1 ? 's' : ''} to choose`); const e = oc.bad.length + oc.nofit.length + oc.nocav.length; if (e) out.push(`${e} part error${e > 1 ? 's' : ''}`); }
  if (p.cross.length) out.push(`${p.cross.length} wire${p.cross.length > 1 ? 's' : ''} between harnesses`);
  return out;
}
function sheetSvg(h) {
  const x = harness(h), c = document.getElementById('content'), bb = c && c.getBBox(), rel = typeof relOf === 'function' ? relOf(h) : null;
  const area = { x: 13, y: 13, w: 268, h: 222 }, sc = bb && bb.width ? Math.min(area.w / bb.width, area.h / bb.height) : 1;
  const tx = bb ? area.x + (area.w - bb.width * sc) / 2 - bb.x * sc : 0, ty = bb ? area.y + (area.h - bb.height * sc) / 2 - bb.y * sc : 0;
  const drawing = c ? `<g class="hdraw" transform="translate(${tx},${ty}) scale(${sc})">${c.innerHTML.replace(/class="(seghit|nodehit|bg|selglow|hipath|nodesel)"/g, 'class="$1" visibility="hidden"')}</g>` : '';
  const bom = typeof harnessBom === 'function' ? harnessBom(h) : { rows: [], wires: { count: 0, cut: 0, cu: 0 } };
  const cab = typeof cableList === 'function' ? cableList().map(cb => { const cores = coresOf(cb).filter(w => wireHarness(w).h === h); if (!cores.length) return null; return { group: 'Cables', name: cb.tag + ' ' + cb.name, n: Math.max(0, ...routes(h).filter(r => cores.includes(r.w)).map(r => r.cut || 0)) / 1000, unit: 'm' }; }).filter(Boolean) : [];
  const rows = bom.rows.concat(cab).concat([{ group: 'Wires', name: `${bom.wires.count} wires, cut length`, n: bom.wires.cut / 1000, unit: 'm' }]);
  let y = 22, bomTxt = `<text x="288" y="18" class="sh2">BILL OF MATERIALS</text>`;
  rows.forEach((r, i) => { if (i === 0 || rows[i - 1].group !== r.group) { y += 4.2; bomTxt += `<text x="288" y="${y}" class="sg">${esc(r.group)}</text>`; } y += 3.6; bomTxt += `<text x="290" y="${y}" class="st">${esc(r.name.slice(0, 44))}</text><text x="406" y="${y}" class="st" text-anchor="end">${r.unit === 'm' ? r.n.toFixed(2) + ' m' : r.n}</text>`; });
  const notes = ['1. Lengths in mm between the centres of breakouts; tolerance ±10 mm up to 1 m, ±1 % above.', '2. Wire ends: strip and crimp to the terminal maker\'s values; cut length includes 2 × 50 mm.', '3. Protections cover their whole bundle unless an offset is shown; tape half overlap.', '4. Connector tables are viewed from the wire side.'];
  const ready = sheetReadiness(h), revs = rel ? [rel] : [];
  return `<svg class="sheetsvg" viewBox="0 0 420 297" xmlns="http://www.w3.org/2000/svg"><rect x="0" y="0" width="420" height="297" fill="#fff"/>
    <rect x="5" y="5" width="410" height="287" class="fr"/><rect x="10" y="10" width="400" height="277" class="fr2"/><line x1="284" y1="10" x2="284" y2="287" class="fr2"/><line x1="10" y1="238" x2="284" y2="238" class="fr2"/>
    ${drawing}${bomTxt}
    <text x="13" y="244" class="sh2">NOTES</text>${notes.map((n, i) => `<text x="13" y="${249 + i * 3.8}" class="st">${esc(n)}</text>`).join('')}
    <text x="160" y="244" class="sh2">REVISIONS</text><text x="160" y="249" class="sg">Rev</text><text x="172" y="249" class="sg">Date</text><text x="196" y="249" class="sg">Description</text>
    ${revs.map((r, i) => `<text x="160" y="${253.5 + i * 3.8}" class="st">${r.rev}</text><text x="172" y="${253.5 + i * 3.8}" class="st">${r.at}</text><text x="196" y="${253.5 + i * 3.8}" class="st">Released</text>`).join('') || '<text x="160" y="253.5" class="st">- not released</text>'}
    <g class="tbk"><rect x="284" y="250" width="126" height="37"/><text x="288" y="259" class="ttag">${esc(x.tag)}</text><text x="288" y="265" class="st b">${esc(x.name)}</text>
      <text x="288" y="270.5" class="st">Part number: ${esc(x.pn || '-')}   Revision: ${rel ? rel.rev : '-'}</text><text x="288" y="275" class="st">demo machine · lengths in mm · not to scale</text>
      <text x="288" y="279.5" class="st">Drawn with dcad · ${rel ? rel.at : 'draft'}</text><text x="406" y="284.5" class="st" text-anchor="end">Sheet 1 / 1 · A3</text></g>
    ${ready.length ? `<g class="nfp"><text x="147" y="125" text-anchor="middle" transform="rotate(-18 147 125)">NOT FOR PRODUCTION</text><text x="147" y="140" text-anchor="middle" class="why" transform="rotate(-18 147 140)">${esc(ready.join(' · '))}</text></g>` : ''}</svg>`;
}
// ---- the overview of harnesses: boxes, and the connectors, glands and shared ground points between them
function overviewEdges() {
  const out = [];
  for (const d of S.devices.filter(x => x.inline)) { const a = endHarness(endKey(d.tag, d.inline.M)).h, b = endHarness(endKey(d.tag, d.inline.F)).h; if (a && b && a !== b) out.push({ a, b, text: d.tag + (d.cabinet ? ' wall connector' : ' inline connector'), kind: 'conn' }); }
  for (const x of S.harnesses.filter(y => y.topology)) for (const k of placedItems(x.id)) {
    if (k.startsWith('cab:')) { const [cb, g] = k.slice(4).split('/'), ch = cabinetHarness(cb); if (ch) out.push({ a: ch, b: x.id, text: (g || 'entry') + ' gland', kind: 'gland' }); }
    else if (['stud', 'ground'].includes(itemKind(k))) { const hs = placedHarnesses(k); if (hs.length > 1 && hs[0] === x.id) for (const o of hs.slice(1)) out.push({ a: x.id, b: o, text: label(k) + ' shared', kind: 'shared' }); }
  }
  const seen = new Set(); return out.filter(e => { const key = [e.a, e.b].sort().join() + e.text; if (seen.has(key)) return false; seen.add(key); return true; });
}
function overviewSvg() {
  const hs = S.harnesses, cx = 210, cy = 140, R = 88, pos = {};
  hs.forEach((x, i) => { const a = Math.PI + i * 2 * Math.PI / hs.length; pos[x.id] = { x: cx + R * 1.6 * Math.cos(a), y: cy + R * Math.sin(a) }; });
  const edges = overviewEdges(), pairCount = {};
  let lines = '', boxes = '';
  edges.forEach(e => { const k = [e.a, e.b].sort().join(), n = pairCount[k] = (pairCount[k] || 0) + 1, A = pos[e.a], B = pos[e.b]; if (!A || !B) return;
    const bend = (n - 1) * 14 - (n > 1 ? 0 : 0), mx = (A.x + B.x) / 2, my = (A.y + B.y) / 2, nx = -(B.y - A.y), ny = B.x - A.x, l = Math.hypot(nx, ny) || 1, qx = mx + nx / l * bend * 2, qy = my + ny / l * bend * 2;
    lines += `<path d="M${A.x},${A.y} Q${qx},${qy} ${B.x},${B.y}" class="ov ${e.kind}"/><text x="${(mx + qx) / 2}" y="${(my + qy) / 2 - 1.5}" class="ovl" text-anchor="middle">${esc(e.text)}</text>`; });
  hs.forEach(x => { const p = pos[x.id], n = x.topology ? placedItems(x.id).length : wiresOfH(x.id).length, rel = typeof relOf === 'function' ? relOf(x.id) : null;
    boxes += `<g class="ovb"><rect x="${p.x - 42}" y="${p.y - 14}" width="84" height="28" rx="3" style="stroke:${x.color}"/><rect x="${p.x - 42}" y="${p.y - 14}" width="4" height="28" fill="${x.color}"/>
      <text x="${p.x - 34}" y="${p.y - 4}" class="ttag2">${esc(x.tag)}${rel ? ' · rev ' + rel.rev : ''}</text><text x="${p.x - 34}" y="${p.y + 2.5}" class="st">${esc(x.name.slice(0, 32))}</text><text x="${p.x - 34}" y="${p.y + 8}" class="st dim">${n} ${x.topology ? 'parts' : 'wires'}${x.cabinet ? ' · inside ' + x.cabinet : ''}</text></g>`; });
  return `<svg class="sheetsvg" viewBox="0 0 420 297" xmlns="http://www.w3.org/2000/svg"><rect x="0" y="0" width="420" height="297" fill="#fff"/><rect x="5" y="5" width="410" height="287" class="fr"/><rect x="10" y="10" width="400" height="277" class="fr2"/>
    <text x="16" y="22" class="ttag">Harnesses of the machine</text><text x="16" y="28" class="st">demo machine · ${hs.length} harnesses · ${edges.length} meeting points · from the data</text>
    ${lines}${boxes}
    <g transform="translate(16,272)"><path d="M0,0 h14" class="ov conn"/><text x="17" y="1" class="st">wall / inline connector</text><path d="M66,0 h14" class="ov gland"/><text x="83" y="1" class="st">gland into a cabinet</text><path d="M128,0 h14" class="ov shared"/><text x="145" y="1" class="st">ground point shared by harnesses</text></g></svg>`;
}
function openSheet(which) {
  M.views++; ST.sheet = which || (curH() ? 'sheet' : 'overview');
  const draw = () => { const isSheet = ST.sheet === 'sheet' && curH();
    $('#overlay').innerHTML = `<div class="ovbox"><div class="ovhead"><span class="ms">print</span><b>Prints</b>${curH() ? `<button class="btn ${isSheet ? 'primary' : ''}" data-sheet="sheet">${esc(htag(curH()))} harness sheet, A3</button>` : ''}<button class="btn ${!isSheet ? 'primary' : ''}" data-sheet="overview">Overview of harnesses</button><span class="sp"></span><button class="btn" data-act="printSheet"><span class="ms">print</span>Print / PDF</button><button class="btn" data-act="closeOverlay"><span class="ms">close</span></button></div>
      <div class="ovbody sheetbody">${isSheet ? sheetSvg(curH()) : overviewSvg()}</div></div>`;
    $('#overlay').querySelectorAll('[data-sheet]').forEach(b => b.onclick = ev => { ev.stopPropagation(); ST.sheet = b.dataset.sheet; draw(); }); };
  draw(); $('#overlay').hidden = false; status();
}
EXT.toolbar.push(() => `<button class="tb" data-act="openSheet" title="The harness sheet on A3 and the overview of harnesses (P)"><span class="ms">print</span>Sheet</button>`);
EXT.keys.p = () => ACT.openSheet();
Object.assign(ACT, { openSheet: () => openSheet(), printSheet: () => window.print() });
