// Harness Studio feature S24: terminals without a housing (2026-12-26, found on a real machine, docs/harness/reference-machine.md: two wire ends of three
// have none - rings on studs, push-ons on tabs, forks under screws, one-way connectors). They are one kind of thing, handled alike: each wire of such an end is
// drawn as what it is, a tail with its terminal, and what the shop needs to know of it stands on the tail (at, wire, colour, size, where to), in the columns of
// the tables. So an end like this needs no box of its own beside it; switching its table off leaves the pin and the number. The wires of one device that end in
// such terminals stand together under its name, on whichever of its ports they are.
//   LIB.rings: every terminal without a housing, { id, name, stud: what it lands on, mm2, pic }; what a pin is: LIB.studs, else nobody said, and the page says so
'use strict';
const DIRECT = ['stud', 'ground', 'blade', 'terminal'], isDirect = k => DIRECT.includes(itemKind(k));
LIB.rings.push(...[['3/8 in', '38'], ['1/4 in', '14'], ['No. 10', '10']].flatMap(([s, c]) => [{ id: `r${c}-16`, name: `Ring terminal ${s}, 1.3–2.5 mm²`, stud: s, mm2: [1.3, 2.5] }, { id: `r${c}-10`, name: `Ring terminal ${s}, 4–6 mm²`, stud: s, mm2: [4, 6] }, { id: `r${c}-8`, name: `Ring terminal ${s}, 8–10 mm²`, stud: s, mm2: [8, 10] }]),
  { id: 'p63-16', name: 'Push-on socket 6.3 mm, 1.3–2.5 mm²', stud: 'tab 6.3', mm2: [1.3, 2.5], pic: 'push' }, { id: 'p63-10', name: 'Push-on socket 6.3 mm, 4–6 mm²', stud: 'tab 6.3', mm2: [4, 6], pic: 'push' },
  { id: 'ow-16', name: 'One-way connector, sealed, 1.3–2.5 mm²', stud: 'one-way', mm2: [1.3, 2.5], pic: 'one' }, { id: 'f10-16', name: 'Fork terminal No. 10, 1.3–2.5 mm²', stud: 'screw No. 10', mm2: [1.3, 2.5], pic: 'fork' });
for (const m of Object.values(MACHINES)) for (const f of ['housings', 'terminals', 'mating', 'studs']) Object.assign(LIB[f], m[f]); // what a machine brings with it
const landOf = pin => (S.lands || {})[pin.dev + '.' + pin.port] || LIB.studs[`${pin.dev}:${pin.port}.${pin.pin}`] || LIB.studs[`${pin.dev}:${pin.port}`] || null, FAMILY = { stud: ['ring'], ground: ['ring'], blade: ['push', 'one'], terminal: ['fork'] };
// one entry for each wire end without a housing; where the size of the stud is not known, every size is offered and it has to be chosen
ringEnds = function (h) {
  const out = []; for (const w of wiresOfH(h)) for (const [side, pin] of [['a', w.a], ['b', w.b]]) { const k = placedKey(w, pin); if (k.startsWith('cab:') || !isDirect(k) || !nodeOfItem(h, k)) continue; const stud = landOf(pin);
    out.push({ key: w.id + ':' + side, w, pin, item: k, stud: stud || 'size not known', opts: LIB.rings.filter(r => fits(r, w) && (stud ? r.stud === stud : FAMILY[itemKind(k)].includes(r.pic || 'ring'))) }); }
  return out;
};
const directPart = (w, pin) => ringById((S.rings || {})[w.id + ':' + (pin === w.a ? 'a' : 'b')]);

// ---- the drawing: a comb of tails. TAIL_AT[k] = where the last drawing put them
const TAIL = { rh: 14, col: { cav: 26, wire: 34, colour: 30, mm2: 26, signal: 84, term: 46, to: 48 } };
const tailCols = h => TABLE_COLS.filter(c => TAIL.col[c.id] && c.id !== 'cav' && colOn(h, c));
function tailRows(h, n, k) { // the rows of a device at this point: all its ends without a housing that lie here
  const tag = k.split('.')[0]; return itemsAt(h, n).filter(x => isDirect(x) && x.split('.')[0] === tag).flatMap(x => tableRows(h, x).map(r => ({ ...r, off: !tableSet(h, x) }))).sort((a, b) => (parseInt(a.pin) || 0) - (parseInt(b.pin) || 0) || String(a.pin).localeCompare(String(b.pin)));
}
const firstOf = (h, n, k) => itemsAt(h, n).filter(isDirect).find(x => x.split('.')[0] === k.split('.')[0]) === k; // drawn once for all its ports
const terminalPic = (pic, x, y, d) => { const f = q => x + d * q; return pic === 'push' ? `<path class="tm" d="M${f(0)},${y - 3.5}H${f(9)}v7H${f(0)}z"/><path class="tmh" d="M${f(4)},${y}H${f(9)}"/>` : pic === 'one' ? `<path class="tm" d="M${f(0)},${y - 3.5}H${f(5)}V${y - 2}H${f(12)}V${y + 2}H${f(5)}V${y + 3.5}H${f(0)}z"/>` : pic === 'fork' ? `<path class="tm" d="M${f(0)},${y - 1.8}H${f(3)}L${f(5)},${y - 4}H${f(12)}v2.4H${f(7)}v3.2H${f(12)}v2.4H${f(5)}L${f(3)},${y + 1.8}H${f(0)}z"/>` : `<circle class="tm" cx="${f(6)}" cy="${y}" r="5"/><circle class="tmh" cx="${f(6)}" cy="${y}" r="1.8"/>`; };
const picOf = (h, r) => { const w = r.w, pin = [w.a, w.b].find(p => endKeyOf0(p) === r.k && p.pin === r.pin) || w.a, p = directPart(w, pin); return p ? p.pic || 'ring' : { stud: 'ring', ground: 'ring', blade: 'push', terminal: 'fork' }[itemKind(r.k)]; }, endKeyOf0 = p => p.dev + '.' + p.port;
function tailBox(h, n, k, way) { // its room, seen from the point: { x, y, w, h } and which way it stands; way: as it will be
  const O = way || outDir(h, n), rows = tailRows(h, n, k), full = rows.some(r => !r.off) && !hid(h, 'tables'), cols = full ? tailCols(h) : [TABLE_COLS.find(c => c.id === 'wire')], d = O.x < -.35 ? -1 : 1, up = Math.abs(O.x) <= .35 ? Math.sign(O.y || 1) : 0, wide = { ...TAIL.col, to: Math.max(TAIL.col.to, ...rows.map(r => r.to.length * 6.8 + 2)) }, tw = Math.max(label(k).split('.')[0].length * 7.6 + Math.min(34, devDesc(k).length) * 5.2 + 8, wide.cav + cols.reduce((s, c) => s + wide[c.id], 0)), W = 30 + tw, H = rows.length * TAIL.rh + 16;
  return { rows, cols, wide, full, d, up, w: W, h: H, x: d < 0 ? -W : 0, y: up < 0 ? -H - 18 : up > 0 ? 18 : -H / 2 };
}
const devDesc = k => (dev(k.split('.')[0]) || { desc: '' }).desc.split(' · ')[0];
let TAIL_AT = {};
function tailsSvg(h, n, k, isSel) {
  const N = topo(h).nodes[n], B = tailBox(h, n, k), x0 = N.x, d = B.d, top = N.y + B.y, tag = k.split('.')[0], y = i => top + 16 + i * TAIL.rh + TAIL.rh / 2, sx = x0 + d * 10, tx = x0 + d * 30, name = `<tspan class="ctag">${esc(tag)}</tspan><tspan class="csub" dx="6">${esc(devDesc(k).slice(0, 34))}</tspan>`;
  let g = `<g class="item tails ${isSel ? 'sel' : ''}" data-item-on="${esc(k)}"><rect class="tbk" x="${N.x + B.x}" y="${top}" width="${B.w}" height="${B.h}" rx="3"/><text x="${tx}" y="${top + 11}" text-anchor="${d < 0 ? 'end' : 'start'}">${name}</text>`;
  if (B.rows.length) { const a = y(0), z = y(B.rows.length - 1); g += `<path class="stem" d="M${N.x},${N.y}L${sx},${B.up ? (B.up < 0 ? z : a) : N.y}M${sx},${Math.min(a, B.up ? a : Math.min(a, N.y))}V${Math.max(z, B.up ? z : Math.max(z, N.y))}"/>`; }
  B.rows.forEach((r, i) => { const Y = y(i), w = r.w, m = isMarked(w.num), sel = selIds('wire').includes(w.id); let cx = tx;
    g += `<g class="trg tailr ${sel ? 'wsel' : ''}" data-tnum="${esc(w.num)}" data-k="${esc(r.k)}" data-pin="${esc(r.pin)}" data-wid="${w.id}"><rect x="${N.x + B.x + (d < 0 ? 0 : 8)}" y="${Y - 7}" width="${B.w - 8}" height="${TAIL.rh}" class="trbg" ${m ? `style="fill:${markColour(w.num)};fill-opacity:.2"` : ''}/><path class="twire" style="stroke:${WIRE_RGB[w.color] === '#ffffff' ? '#9aa5b1' : WIRE_RGB[w.color] || '#3b4654'}" d="M${sx},${Y}H${x0 + d * 16}"/>${terminalPic(picOf(h, r), x0 + d * 16, Y, d)}`;
    const cell = (s, cw, cls, sw) => { g += (sw ? `<rect x="${d < 0 ? cx - 8 : cx}" y="${Y - 4}" width="8" height="8" rx="1.5" fill="${sw}" stroke="#8a94a3" stroke-width=".6"/>` : '') + `<text x="${cx + (sw ? d * 11 : 0)}" y="${Y + 3.5}" class="tc ${cls || ''}" text-anchor="${d < 0 ? 'end' : 'start'}">${esc(s)}</text>`; cx += d * cw; };
    cell(r.pin, B.wide.cav, 'd'); for (const c of B.cols) cell((c.id === 'term' ? (directPart(w, [w.a, w.b].find(p => endKeyOf0(p) === r.k && p.pin === r.pin)) || {}).stud : c.get(r, h)) || '', B.wide[c.id], c.bold ? 'b' : c.dim ? 'd' : '', c.swatch && c.swatch(r)); g += '</g>'; });
  return g + '</g>';
}
EXT.layers.push((h, ctx) => { // where the tails stand, for the lines of marked wires and for the tables, which keep off them (called before those: tailRoom)
  TAIL_AT = {}; for (const n of Object.keys(ctx.t.nodes)) for (const k of itemsAt(h, n)) if (isDirect(k) && firstOf(h, n, k)) { const N = ctx.t.nodes[n], B = tailBox(h, n, k), at = { x: N.x + B.x, y: N.y + B.y, w: B.w, h: B.h }; B.rows.forEach((r, i) => { const T = TAIL_AT[r.k] = TAIL_AT[r.k] || { ...at, rows: {}, side: B.d < 0 ? 'l' : 'r' }; T.rows[r.w.id] = at.y + 16 + i * TAIL.rh + TAIL.rh / 2; }); }
  Object.assign(TABLE_AT, TAIL_AT); return null;
});
