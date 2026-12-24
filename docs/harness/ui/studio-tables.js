// Harness Studio feature: connector tables on the drawing (owner 2026-12-24: "bảng thông tin của tên dây tại các đầu mút";
// Zuken E3.formboard and Capital place them by themselves, with columns the engineer chooses). One table per connector of
// the harness, beside it with a dashed leader, placed clear of the others; dragged by its title it stays where it is put
// (Topology.Tables). Columns are a list other features add to (TABLE_COLS); the engineer picks them in the tool bar.
'use strict';
const TABLE_COLS = [
  { id: 'cav', title: 'Cav', w: 26, on: true, get: r => r.pin },
  { id: 'wire', title: 'Wire', w: 36, on: true, get: r => r.w.num, bold: true },
  { id: 'colour', title: 'Colour', w: 44, on: true, get: r => r.w.color, swatch: r => WIRE_RGB[r.w.color] || '#ccc' },
  { id: 'mm2', title: 'mm²', w: 30, on: true, get: r => String(r.w.csa) },
  { id: 'signal', title: 'Signal', w: 78, on: false, get: r => r.w.signal || '' },
  { id: 'to', title: 'To', w: 74, on: true, get: r => r.to, dim: true },
];
ST.tables = true;
function tableRows(h, k) {
  const [tag, port] = k.split('.');
  return itemWires(k).filter(w => wireHarness(w).h === h).map(w => { const here = w.a.dev === tag && w.a.port === port ? w.a : w.b, o = otherOf(w, k);
    return { k, w, pin: here.pin, to: o ? label(o) : '-' }; }).sort((a, b) => (parseInt(a.pin) || 0) - (parseInt(b.pin) || 0));
}
function tableSvg(h, k, at, ox, oy, labelAt, taken) {
  const rows = tableRows(h, k); if (!rows.length) return '';
  const cols = TABLE_COLS.filter(c => c.on), W = cols.reduce((n, c) => n + c.w, 0), RH = 14, HH = 18, Hh = HH + 14 + rows.length * RH;
  const t = topo(h); t.tables = t.tables || {};
  let pos = t.tables[k];
  if (!pos) { // not moved by hand: beyond the label, then outward until it overlaps no other table
    pos = { x: Math.round(at.x + ox * 130 - (ox < -0.35 ? W : ox > 0.35 ? 0 : W / 2)), y: Math.round(at.y + oy * 95 - (oy < -0.35 ? Hh : oy > 0.35 ? 0 : Hh / 2)) };
    const sx = Math.abs(oy) >= Math.abs(ox) ? 0 : Math.sign(ox) * 12, sy = Math.abs(oy) >= Math.abs(ox) ? Math.sign(oy || 1) * 12 : 0;
    const hit = () => taken.some(r => pos.x < r.x + r.w + 10 && pos.x + W + 10 > r.x && pos.y < r.y + r.h + 10 && pos.y + Hh + 10 > r.y);
    for (let i = 0; i < 80 && hit(); i++) { pos.x += sx; pos.y += sy; }
  }
  taken.push({ x: pos.x, y: pos.y, w: W, h: Hh });
  const cx = Math.max(pos.x, Math.min(labelAt.x, pos.x + W)), cy = Math.max(pos.y, Math.min(labelAt.y, pos.y + Hh));
  let g = `<line class="tleader" x1="${labelAt.x}" y1="${labelAt.y}" x2="${cx}" y2="${cy}"/><g class="ctable" transform="translate(${pos.x},${pos.y})">
    <rect width="${W}" height="${Hh}" class="tbox"/><rect width="${W}" height="${HH}" class="thead" data-ttable="${esc(k)}"/>
    <text x="6" y="13" class="tht" data-ttable="${esc(k)}">${esc(label(k))}</text><text x="${W - 6}" y="13" class="ths" text-anchor="end" data-ttable="${esc(k)}">${esc(itemDesc(k).split(' · ')[0].slice(0, 26))}</text>`;
  let x = 0; for (const c of cols) { g += `<text x="${x + 4}" y="${HH + 10}" class="tch">${esc(c.title)}</text>`; x += c.w; }
  g += `<line x1="0" y1="${HH + 14}" x2="${W}" y2="${HH + 14}" class="trow"/>`;
  rows.forEach((r, i) => {
    const y = HH + 14 + i * RH + 10.5; let cx2 = 0;
    if (ST.hi === r.w.id) g += `<rect x="0" y="${y - 10.5}" width="${W}" height="${RH}" class="trowhi"/>`;
    for (const c of cols) { const v = c.get(r, h) || ''; if (c.swatch) g += `<rect x="${cx2 + 4}" y="${y - 8}" width="8" height="8" rx="1.5" fill="${c.swatch(r)}" stroke="#8a94a3" stroke-width=".6"/>`;
      g += `<text x="${cx2 + (c.swatch ? 15 : 4)}" y="${y}" class="tc ${c.bold ? 'b' : ''} ${c.dim ? 'd' : ''} ${c.warn && c.warn(r, h) ? 'w' : ''}">${esc(v)}</text>`; cx2 += c.w; }
    if (i) g += `<line x1="0" y1="${HH + 14 + i * RH}" x2="${W}" y2="${HH + 14 + i * RH}" class="trow"/>`;
  });
  return g + '</g>';
}
EXT.layers.push((h, ctx) => {
  if (!ST.tables) return null;
  const t = ctx.t, taken = []; let over = '';
  // the labels of the parts are taken first, so no table covers one (placed as studio.js draws them)
  for (const n of Object.values(t.nodes)) {
    const items = itemsAt(h, n.id); if (!items.length) continue;
    let dx = 0, dy = 0; for (const m of neighbours(h, n.id)) { const o = t.nodes[m]; const l = Math.hypot(o.x - n.x, o.y - n.y) || 1; dx += (o.x - n.x) / l; dy += (o.y - n.y) / l; }
    const l = Math.hypot(dx, dy), ox = l ? -dx / l : 1, oy = l ? -dy / l : 0;
    for (const k of items) { const kind = itemKind(k), dist = kind === 'connector' ? 54 : kind === 'gland' ? 30 : kind === 'splice' ? 14 : 34, lx = n.x + ox * dist, ly = n.y + oy * dist, ty = oy > 0.35 ? ly + 10 : oy < -0.35 ? ly - 14 : ly - 3;
      const w = 150, x0 = ox > 0.35 ? lx : ox < -0.35 ? lx - w : lx - w / 2; taken.push({ x: x0, y: ty - 14, w, h: 32 }); taken.push({ x: n.x - 24, y: n.y - 24, w: 48, h: 48 }); }
  }
  for (const n of Object.values(t.nodes)) {
    const ks = itemsAt(h, n.id).filter(k => itemKind(k) === 'connector'); if (!ks.length) continue;
    let dx = 0, dy = 0; for (const m of neighbours(h, n.id)) { const o = t.nodes[m]; const l = Math.hypot(o.x - n.x, o.y - n.y) || 1; dx += (o.x - n.x) / l; dy += (o.y - n.y) / l; }
    const l = Math.hypot(dx, dy), ox = l ? -dx / l : 1, oy = l ? -dy / l : 0;
    for (const k of ks) over += tableSvg(h, k, n, ox, oy, { x: n.x + ox * 60, y: n.y + oy * 46 }, taken);
  }
  return { over };
});
// drag a table by its title; it then stays there (and turns with its branch)
EXT.drags.push((e, h) => {
  const k = e.target.dataset && e.target.dataset.ttable; if (!k) return null;
  const g = e.target.closest('.ctable'), m = /translate\(([-\d.]+),([-\d.]+)\)/.exec(g.getAttribute('transform')), x0 = +m[1], y0 = +m[2];
  return { description: 'Move table ' + label(k), apply: (dx, dy) => { const t = topo(h); t.tables = t.tables || {}; t.tables[k] = { x: Math.round(x0 + dx), y: Math.round(y0 + dy) }; } };
});
EXT.toolbar.push(() => `<span class="tsep"></span><button class="tb ${ST.tables ? 'on2' : ''}" data-act="toggleTables" title="Connector tables on the drawing (T)"><span class="ms">table_chart</span></button>
  <button class="tb" data-act="tableCols" title="Columns of the connector tables"><span class="ms">view_column</span></button>`);
Object.assign(ACT, {
  toggleTables: () => { ST.tables = !ST.tables; render(); },
  tableCols: el => { const r = el.getBoundingClientRect(), m = $('#menu');
    m.innerHTML = `<div class="mh">Columns of the connector tables</div>` + TABLE_COLS.map((c, i) => `<label class="mcheck"><input type="checkbox" data-col="${i}" ${c.on ? 'checked' : ''}>${esc(c.title)}</label>`).join('');
    m.hidden = false; m.style.left = r.left + 'px'; m.style.top = (r.bottom + 4) + 'px';
    m.querySelectorAll('[data-col]').forEach(cb => cb.onchange = () => { TABLE_COLS[+cb.dataset.col].on = cb.checked; render(); }); },
});
EXT.keys.t = () => ACT.toggleTables();
