// Harness Studio feature S5: cables. A cable groups wire pieces as its cores (D-H24, D-H32; the shield is core SH, D-H44).
// On the drawing a cable counts once in a bundle, by its outer diameter (Capital, Zuken and EPLAN compute bundles the same
// way); its cores show their cable in the connector tables; the BOM gives the cable's length (its longest core); a cable
// whose cores land in two harnesses is an error with its fix (put them in one). Cables come from the schematic (a cable
// mark across the wires, *Put in cable*); the Studio shows and checks them.
'use strict';
const cableList = () => S.cables || [];
function cableOfWire(w) { for (const c of cableList()) if (c.pieces.some(([num, end]) => w.num === num && (pinText(w.a) === end || pinText(w.b) === end))) return c; return null; }
EXT.cableOf = cableOfWire;
const coresOf = c => S.wires.filter(w => cableOfWire(w) === c);
// ---- the cable on the drawing: its tag along the bundles it runs in
EXT.layers.push((h, ctx) => {
  let over = ''; if (hid(h, 'cable')) return null;
  for (const c of cableList()) {
    const ids = new Set(); for (const r of ctx.rs) if (r.path && cableOfWire(r.w) === c) r.path.forEach(id => ids.add(id));
    for (const id of ids) { const p = segPts(ctx.t, ctx.t.segs[id]), A = p[0], B = p[p.length - 1], x = A.x + (B.x - A.x) * 0.62, y = A.y + (B.y - A.y) * 0.62;
      over += `<g class="cabtag" data-cable="${esc(c.tag)}"><rect x="${x - 17}" y="${y - 8}" width="34" height="16" rx="8"/><text x="${x}" y="${y + 4}" text-anchor="middle">${esc(c.tag)}</text></g>`; }
  }
  return { over };
});
// ---- connector tables: the cable column
TABLE_COLS.splice(3, 0, { id: 'cable', title: 'Cable', w: 40, on: true, get: r => { const c = cableOfWire(r.w); return c ? c.tag : ''; } });
// ---- the part's Properties: the cables at it
EXT.itemSections.push((k, h) => {
  const cs = [...new Set(itemWires(k).map(cableOfWire).filter(Boolean))]; if (!cs.length) return '';
  return cs.map(c => { const cores = coresOf(c), r = h ? routes(h).filter(x => cores.includes(x.w)) : [], len = Math.max(0, ...r.map(x => x.cut || 0));
    return `<div class="rsec"><span class="ms">cable</span>Cable ${esc(c.tag)}</div><div class="field"><label>Cable</label><span>${esc(c.name)}, Ø ${c.od} mm</span></div>
      <div class="field"><label>Cores</label><span class="mono">${cores.map(w => `<span class="swc" style="background:${WIRE_RGB[w.color] || '#ccc'}"></span>${esc(w.color)} ${esc(w.num)}`).join(' · ')}</span></div>
      <div class="field"><label>Length</label><span>${len ? len + ' mm (its longest core)' : '<span class="dim">no path yet</span>'}</span></div>
      <div class="field"><label>Shield</label><span class="dim">core SH, wire ${esc((cores.find(w => w.color === 'SH') || {}).num || '-')}: grounded at the controller end, through the wall connector</span></div>`; }).join('');
});
// ---- checks: one cable, one harness
EXT.checks.push((h, p, ck) => {
  const bad = cableList().filter(c => { const hs = new Set(coresOf(c).map(w => wireHarness(w).h)); return hs.has(h) && hs.size > 1; });
  return bad.map(c => { const hs = [...new Set(coresOf(c).map(w => wireHarness(w).h))]; return ck('err', 'cable', `Cable <b>${esc(c.tag)}</b> has cores in ${hs.map(x => x ? esc(htag(x)) : 'no harness').join(' and ')}`, '<span class="dim">A cable is put in one harness as a whole (D-H32): put the connectors at its ends in the same harness.</span>'); }).join('');
});
// ---- the BOM: cables by length
EXT.harnessSections.push(inTab('bom', h => {
  const rows = cableList().map(c => { const cores = coresOf(c).filter(w => wireHarness(w).h === h); if (!cores.length) return null; const r = routes(h).filter(x => cores.includes(x.w)), len = Math.max(0, ...r.map(x => x.cut || 0)); return { c, len }; }).filter(Boolean);
  if (!rows.length) return '';
  return `<div style="padding:0 8px"><table class="wt bom"><tbody><tr class="g"><td colspan="2">Cables</td></tr>${rows.map(r => `<tr><td>${esc(r.c.tag)} ${esc(r.c.name)}</td><td class="mono">${(r.len / 1000).toFixed(2)} m</td></tr>`).join('')}</tbody></table></div>`;
}));
