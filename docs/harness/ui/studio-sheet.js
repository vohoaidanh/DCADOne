// Harness Studio feature S6: the shop's prints (M4). (1) The harness sheet on A3: the drawing as it is on the page (bundles,
// lengths, connector tables, protections), the bill of materials, notes, the revision table and the title block - all from
// the data, nothing typed twice. A sheet with lengths not typed, parts not chosen or errors carries NOT FOR PRODUCTION and
// why. (2) The overview of the machine's harnesses, drawn by studio-overview.js - the first page the shop looks at.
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
  const hid = ST.hide, x = harness(h); ST.hide = {}; drawSvg(h, progress(h)); // the shop gets everything, whatever the page hides now
  const c = document.getElementById('content'), bb = c && c.getBBox(), rel = typeof relOf === 'function' ? relOf(h) : null;
  const area = { x: 13, y: 13, w: 268, h: 222 }, sc = bb && bb.width ? Math.min(area.w / bb.width, area.h / bb.height) : 1;
  const tx = bb ? area.x + (area.w - bb.width * sc) / 2 - bb.x * sc : 0, ty = bb ? area.y + (area.h - bb.height * sc) / 2 - bb.y * sc : 0;
  const drawing = c ? `<g class="hdraw" transform="translate(${tx},${ty}) scale(${sc})">${c.innerHTML.replace(/class="(seghit|nodehit|bg|selglow|hipath|nodesel)"/g, 'class="$1" visibility="hidden"')}</g>` : '';
  ST.hide = hid; drawSvg(h, progress(h));
  const bom = typeof harnessBom === 'function' ? harnessBom(h) : { rows: [], wires: { count: 0, cut: 0, cu: 0 } };
  const cab = typeof cableList === 'function' ? cableList().map(cb => { const cores = coresOf(cb).filter(w => wireHarness(w).h === h); if (!cores.length) return null; return { group: 'Cables', name: cb.tag + ' ' + cb.name, n: Math.max(0, ...routes(h).filter(r => cores.includes(r.w)).map(r => r.cut || 0)) / 1000, unit: 'm' }; }).filter(Boolean) : [];
  const rows = bom.rows.concat(cab).concat([{ group: 'Wires', name: `${bom.wires.count} wires, cut length`, n: bom.wires.cut / 1000, unit: 'm' }]);
  let y = 22, bomTxt = `<text x="288" y="18" class="sh2">BILL OF MATERIALS</text>`;
  rows.forEach((r, i) => { if (i === 0 || rows[i - 1].group !== r.group) { y += 4.2; bomTxt += `<text x="288" y="${y}" class="sg">${esc(r.group)}</text>`; } y += 3.6; bomTxt += `<text x="290" y="${y}" class="st">${esc(r.name.slice(0, 44))}</text><text x="406" y="${y}" class="st" text-anchor="end">${r.unit === 'm' ? r.n.toFixed(2) + ' m' : r.n}</text>`; });
  const notes = ['1. Lengths in mm along the bundle: centre of a breakout, back of a housing, centre of a ring or splice; ±10 mm up to 1 m, ±1 % above.', '2. Wire ends: strip and crimp to the terminal maker\'s values; cut length includes 2 × 50 mm.', '3. Protections cover their whole bundle unless an offset is shown; tape half overlap.', '4. Connector tables are viewed from the wire side.'];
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
function openSheet(which) {
  M.views++; ST.sheet = which || (curH() ? 'sheet' : 'overview');
  const draw = () => { const isSheet = ST.sheet === 'sheet' && curH();
    $('#overlay').innerHTML = `<div class="ovbox"><div class="ovhead"><span class="ms">print</span><b>Prints</b>${curH() ? `<button class="btn ${isSheet ? 'primary' : ''}" data-sheet="sheet">${esc(htag(curH()))} harness sheet, A3</button>` : ''}<button class="btn ${!isSheet ? 'primary' : ''}" data-sheet="overview">Overview of harnesses</button><span class="sp"></span><button class="btn" data-act="printSheet"><span class="ms">print</span>Print / PDF</button><button class="btn" data-act="closeOverlay"><span class="ms">close</span></button></div>
      <div class="ovbody sheetbody">${isSheet ? sheetSvg(curH()) : overviewSvg()}</div></div>`;
    $('#overlay').querySelectorAll('[data-sheet]').forEach(b => b.onclick = ev => { ev.stopPropagation(); ST.sheet = b.dataset.sheet; draw(); }); };
  draw(); $('#overlay').hidden = false; status();
}
EXT.toolbar.push(Object.assign(() => `<button class="tb" data-act="openSheet" title="The harness sheet on A3 and the overview of harnesses (P)"><span class="ms">print</span>Print</button>`, { at: 9 }));
EXT.keys.p = () => ACT.openSheet();
Object.assign(ACT, { openSheet: () => openSheet(), printSheet: () => window.print() });
