// Harness Studio feature: connector tables on the drawing (owner 2026-12-24: "bảng thông tin của tên dây tại các đầu mút";
// Zuken E3.formboard and Capital place them by themselves, with columns the engineer chooses). One table per connector, stud and
// ground point of the harness, beside it with a dashed leader, placed clear of the others; dragged by its title it stays where it is put
// (Topology.Tables). Columns are a list other features add to (TABLE_COLS); the engineer picks them in the tool bar.
'use strict';
// The table is printed, so it holds what the shop needs and nothing to work the page with (owner 2026-12-25): no boxes, no
// buttons, no hints. A double click on it, or Properties, opens the window of its connector, at the row that was clicked.
const TABLE_COLS = [
  { id: 'cav', title: 'Cav', w: 26, on: true, get: r => r.pin },
  { id: 'wire', title: 'Wire', w: 36, on: true, get: r => r.w.num, bold: true },
  { id: 'colour', title: 'Colour', w: 44, on: true, get: r => r.w.color, swatch: r => WIRE_RGB[r.w.color] || '#ccc' },
  { id: 'mm2', get title() { return sizeUnit(); }, w: 30, on: true, get: r => sizeNo(r.w.csa) },
  { id: 'signal', title: 'Signal', w: 78, on: false, get: r => r.w.signal || '' },
  { id: 'to', title: 'To', w: 74, on: true, get: r => r.to, dim: true },
];
// A connector, a stud and a ground point have their table from the start (owner 2026-12-26: "bảng thông tin này không hiển thị tại các đầu
// nối ring, hãy sửa"); a splice and a gland when it is asked for. A table that is off still shows the rows of its marked wires
// (studio-mark.js), so that a line always ends in the row that says what it is.
const TABLE_KINDS = ['connector', 'stud', 'ground', 'blade', 'terminal'], TABLE_MAX = 24;
function colsOf(h, k, rows) { // the columns the engineer chose, less those that say nothing at this kind of end
  const kind = itemKind(k), on = TABLE_COLS.filter(c => colOn(h, c)); if (kind === 'connector') return on.filter(c => !['cable', 'signal'].includes(c.id) || rows.some(r => c.get(r, h))); // no column with nothing in it
  return on.filter(c => c.id !== 'seal' && !(c.id === 'term' && (kind === 'splice' || kind === 'gland')) && !(c.id === 'cav' && kind === 'splice') && !(c.id === 'cable' && !rows.some(r => c.get(r)))).map(c => c.id === 'cav' ? { ...c, title: 'At', w: kind === 'gland' ? 56 : 26 } : c);
}
let LABEL_AT = []; // the names of the parts on the drawing, which the lines keep off
let TABLE_AT = {}; // where the last drawing put each table: part -> { x, y, w, h, rows: { wire id: y of its row } }
// Topology.noTable: only where it differs from the rule above; all of them at once (T): 'tables' of the harness's look (studio-look.js)
const tableSet = (h, k) => { const v = (topo(h).noTable || {})[k]; return v === undefined ? TABLE_KINDS.includes(itemKind(k)) : !v; }, tableOn = (h, k) => !hid(h, 'tables') && tableSet(h, k);
function setTable(h, k, on) { // one table; when all are off, showing one shows that one only
  const alone = on && hid(h, 'tables'), put = (T, x, v) => { if (v === TABLE_KINDS.includes(itemKind(x))) delete T[x]; else T[x] = !v; };
  return cmd(`${on ? 'Show' : 'Hide'} the table of ${label(k)}`, () => { const T = topo(h).noTable = topo(h).noTable || {}; if (alone) for (const x of placedItems(h)) put(T, x, false); put(T, k, on); if (on) unhide(h, 'tables'); });
}
function tableRows(h, k) {
  const [tag, port] = k.split('.'), gland = k.startsWith('cab:');
  return itemWires(k).filter(w => wireHarness(w).h === h).map(w => { const here = gland ? (placedKey(w, w.a) === k ? w.a : w.b) : w.a.dev === tag && w.a.port === port ? w.a : w.b, o = otherOf(w, k); // to: the pin the wire lands on at its other end, behind a gland too (by: that gland)
    return { k, w, pin: gland ? here.dev + ':' + here.pin : here.pin, to: pinAtName(here === w.a ? w.b : w.a), by: o && o.startsWith('cab:') ? label(o) : '' }; }).sort((a, b) => (parseInt(a.pin) || 0) - (parseInt(b.pin) || 0) || String(a.pin).localeCompare(String(b.pin))); // a pin may be a letter
}
const nameW = k => Math.max(label(k).length * 7.6, Math.min(44, itemDesc(k).split(' · ')[0].length) * 5.3) + 8; // of the name of a part and what it is, as drawn
function lineInBox(a, b, x0, y0, x1, y1) { // does the line a-b touch the box
  let t0 = 0, t1 = 1; const dx = b.x - a.x, dy = b.y - a.y;
  for (const [p, q] of [[-dx, a.x - x0], [dx, x1 - a.x], [-dy, a.y - y0], [dy, y1 - a.y]]) { if (!p) { if (q < 0) return false; continue; } const r = q / p; if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; } else { if (r < t0) return false; if (r < t1) t1 = r; } }
  return true;
}
function tableSvg(h, k, at, ox, oy, labelAt, taken, small) {
  const rows = small ? tableRows(h, k).filter(r => isMarked(r.w.num)) : tableRows(h, k); if (!rows.length) return '';
  const cols = colsOf(h, k, rows), CW = cols.reduce((n, c) => n + c.w, 0), G = Math.ceil(rows.length / TABLE_MAX), per = Math.ceil(rows.length / G), W = CW * G + (G - 1) * 8, RH = 14, HH = 18, Hh = HH + 14 + per * RH; // a connector of 60 wires is no strip 90 cm long
  const t = topo(h);
  const foot = p => ({ x: Math.max(p.x, Math.min(labelAt.x, p.x + W)), y: Math.max(p.y, Math.min(labelAt.y, p.y + Hh)) }), leads = taken.leads = taken.leads || []; // where its dashed line ends; the lines of the tables before it
  let pos = (t.tables || {})[k]; // drawing never writes into the project
  if (!pos) { // not moved by hand: beyond the label, then outward until it overlaps no other table
    pos = { x: Math.round(at.x + ox * 130 - (ox < -0.35 ? W : ox > 0.35 ? 0 : W / 2)), y: Math.round(at.y + oy * 95 - (oy < -0.35 ? Hh : oy > 0.35 ? 0 : Hh / 2)) };
    // the nearest free place, outward first, then to the side: clear of tables, labels and bundles, with room for the lines
    const flat = Math.abs(oy) >= Math.abs(ox), out = flat ? { x: 0, y: Math.sign(oy || 1) } : { x: Math.sign(ox), y: 0 }, p0 = pos, bs = Object.values(t.segs).map(s => segPts(t, s)).filter(p => !p.some(q => !q)).flatMap(p => p.slice(1).map((q, i) => [p[i], q]));
    const free = p => !taken.some(r => p.x < r.x + r.w + 24 && p.x + W + 24 > r.x && p.y < r.y + r.h + 18 && p.y + Hh + 18 > r.y) && !bs.some(([a, b]) => lineInBox(a, b, p.x - 12, p.y - 12, p.x + W + 12, p.y + Hh + 12));
    const clear = p => free(p) && !taken.some(r => r.tab && lineInBox(labelAt, foot(p), r.x - 4, r.y - 4, r.x + r.w + 4, r.y + r.h + 4)) && !leads.some(([a, b]) => lineInBox(a, b, p.x - 6, p.y - 6, p.x + W + 6, p.y + Hh + 6)); // no dashed line through a table
    search: for (const ok of [clear, free]) for (let r = 0; r < 70; r++) for (let side = 0; side <= r; side++) for (const sg of side ? [1, -1] : [1]) { const a = (r - side) * 14, b = side * sg * 14, p = { x: p0.x + out.x * a + (flat ? b : 0), y: p0.y + out.y * a + (flat ? 0 : b) }; if (ok(p)) { pos = p; break search; } }
  }
  taken.push({ x: pos.x, y: pos.y, w: W, h: Hh, tab: true });
  TABLE_AT[k] = { x: pos.x, y: pos.y, w: W, h: Hh, rows: Object.fromEntries(rows.map((r, i) => [r.w.id, pos.y + HH + 14 + (i % per) * RH + RH / 2])), ...(G > 1 ? { sides: Object.fromEntries(rows.map((r, i) => [r.w.id, i < per ? 'l' : 'r'])) } : {}) };
  const { x: cx, y: cy } = foot(pos); leads.push([labelAt, { x: cx, y: cy }]);
  let g = `<g class="${small ? 'tsmall' : ''}"><line class="tleader" x1="${labelAt.x}" y1="${labelAt.y}" x2="${cx}" y2="${cy}"/><g class="ctable" transform="translate(${pos.x},${pos.y})">
    <rect width="${W}" height="${Hh}" class="tbox"/><rect width="${W}" height="${HH}" class="thead" data-ttable="${esc(k)}"/>
    <text x="6" y="13" class="tht" data-ttable="${esc(k)}">${esc(label(k))}</text><text x="${W - 6}" y="13" class="ths" text-anchor="end" data-ttable="${esc(k)}">${esc(itemDesc(k).split(' · ')[0].slice(0, 26))}</text>`;
  for (let q = 0; q < G; q++) { let x = q * (CW + 8); for (const c of cols) { g += `<text x="${x + 4}" y="${HH + 10}" class="tch">${esc(c.title)}</text>`; x += c.w; } if (q) g += `<line x1="${q * (CW + 8) - 4}" y1="${HH}" x2="${q * (CW + 8) - 4}" y2="${Hh}" class="trow"/>`; }
  g += `<line x1="0" y1="${HH + 14}" x2="${W}" y2="${HH + 14}" class="trow"/>`;
  rows.forEach((r, i) => {
    const q = Math.floor(i / per), X0 = q * (CW + 8), y = HH + 14 + (i % per) * RH + 10.5; let cx2 = X0;
    g += `<g class="trg" data-tnum="${esc(r.w.num)}" data-k="${esc(k)}" data-pin="${esc(r.pin)}" data-wid="${r.w.id}" ${selIds('wire').includes(r.w.id) ? 'data-sel="1"' : ''}><rect x="${X0}" y="${y - 10.5}" width="${CW}" height="${RH}" class="trbg" ${isMarked(r.w.num) ? `style="fill:${markColour(r.w.num)};fill-opacity:.2"` : ''}/>`;
    if (ST.hi === r.w.id) g += `<rect x="${X0}" y="${y - 10.5}" width="${CW}" height="${RH}" class="trowhi"/>`;
    for (const c of cols) { const v = c.get(r, h) || ''; if (c.swatch) g += `<rect x="${cx2 + 4}" y="${y - 8}" width="8" height="8" rx="1.5" fill="${c.swatch(r)}" stroke="#8a94a3" stroke-width=".6"/>`;
      g += `<text x="${cx2 + (c.swatch ? 15 : 4)}" y="${y}" class="tc ${c.bold ? 'b' : ''} ${c.dim ? 'd' : ''} ${c.warn && c.warn(r, h) ? 'w' : ''}">${esc(v)}</text>`; cx2 += c.w; }
    g += '</g>';
    if (i % per) g += `<line x1="${X0}" y1="${HH + 14 + (i % per) * RH}" x2="${X0 + CW}" y2="${HH + 14 + (i % per) * RH}" class="trow"/>`;
  });
  return g + '</g></g>';
}
EXT.layers.push((h, ctx) => {
  TABLE_AT = {}; if (hid(h, 'tables') && !markActive()) return null;
  const t = ctx.t, taken = []; let over = '';
  // the labels of the parts are taken first, so no table covers one (placed as studio.js draws them)
  for (const n of Object.values(t.nodes)) {
    const items = itemsAt(h, n.id); if (!items.length) continue;
    const O = outDir(h, n.id), ox = O.x, oy = O.y;
    for (const k of items) { if (isDirect(k)) { if (firstOf(h, n.id, k)) { const B = tailBox(h, n.id, k); taken.push({ x: n.x + B.x, y: n.y + B.y, w: B.w, h: B.h }); } continue; } const kind = itemKind(k), dist = kind === 'connector' ? 54 : kind === 'gland' ? 30 : kind === 'splice' ? 14 : 34, lx = n.x + ox * dist, ly = n.y + oy * dist, ty = oy > 0.35 ? ly + 10 : oy < -0.35 ? ly - 14 : ly - 3;
      const w = nameW(k), x0 = ox > 0.35 ? lx : ox < -0.35 ? lx - w : lx - w / 2; taken.push({ x: x0, y: ty - 14, w, h: 32, name: true }); taken.push({ x: n.x - 24, y: n.y - 24, w: 48, h: 48 }); }
  }
  LABEL_AT = taken.slice();
  const has = k => itemWires(k).some(w => isMarked(w.num) && wireHarness(w).h === h);
  for (const small of [false, true]) for (const n of Object.values(t.nodes)) { // small: off, its marked wires only
    const ks = itemsAt(h, n.id).filter(k => !isDirect(k) && (tableOn(h, k) ? !small : small && has(k))); // an end without a housing says it on its tails (studio-direct.js)
     if (!ks.length) continue;
    const O = outDir(h, n.id), ox = O.x, oy = O.y;
    for (const k of ks) over += tableSvg(h, k, n, ox, oy, { x: n.x + ox * 60, y: n.y + oy * 46 }, taken, small);
  }
  return { over };
});
// drag a table; it then stays there (and turns with its branch)
EXT.drags.push((e, h) => {
  const g = e.target.closest('.ctable'); if (!g) return null;
  const k = g.querySelector('[data-ttable]').dataset.ttable, m = /translate\(([-\d.]+),([-\d.]+)\)/.exec(g.getAttribute('transform')), x0 = +m[1], y0 = +m[2];
  return { description: 'Move table ' + label(k), apply: (dx, dy) => { const t = topo(h); t.tables = t.tables || {}; t.tables[k] = { x: Math.round(x0 + dx), y: Math.round(y0 + dy) }; } };
});
Object.assign(ACT, {
  toggleTables: () => { const h = curH(); if (!h) return; setShown(h, ['tables'], hid(h, 'tables'), 'the tables'); render(); },
  tableOf: el => { const h = curH(), k = el.dataset.id, on = !tableOn(h, k); setTable(h, k, on); render(); toast(`The table of ${label(k)} is ${on ? 'shown' : 'hidden'}`, true); },
});
