// Harness Studio feature S9: marked wires (owner 2026-12-25: "show 1 số dây tùy chọn lên harness", for the people who rework
// a harness; drawn again the same day to the owner's sketch: a thin line, green unless another colour is chosen, from exactly
// which pin to exactly which pin, ending in the row of the table). The drawing itself stays as it is. Each marked wire is one
// line of right angles from its row at one end to its row at the other, round the tables; a gland, a stud, a ground point or
// a splice shows a small table of its marked wires, so a line always ends in a row. The way along the bundles is another
// question: a click on a wire in the list on the left shows it. A mark is on the wire's number, so it shows on every harness
// the wire runs through. It is the page's state, never stored in the project and no undo step.
'use strict';
const MARK_COLOURS = ['#16a34a', '#1f6feb', '#c026d3', '#ea580c', '#dc2626', '#0891b2', '#111827'];
ST.marks = new Set(); ST.markOn = true; ST.markNote = ''; ST.markColor = MARK_COLOURS[0]; ST.markCols = {};
const isMarked = num => ST.markOn && ST.marks.has(num);
const markActive = () => ST.markOn && ST.marks.size > 0;
const markColour = num => ST.markCols[num] || ST.markColor;
const byNum = (a, b) => (parseInt(a) || 0) - (parseInt(b) || 0) || String(a).localeCompare(b);
function toggleMark(num) { if (ST.marks.has(num)) { ST.marks.delete(num); delete ST.markCols[num]; } else ST.marks.add(num); ST.markOn = true; }
function markedRoutes(h) { return routes(h).filter(r => ST.marks.has(r.w.num)).sort((a, b) => byNum(a.w.num, b.w.num)); }

// ---- the way of the lines: right angles on lanes beside the tables, never through a table, few bends, no two lines on top
// of each other. links: [{ id, from: table, y1, to: table, y2 }], boxes: tables (never crossed), soft: labels (better not)
function routeLines(links, boxes, soft) {
  const GAP = 9, LANE = 7, lanes = Math.min(6, 2 + Math.ceil(links.length / 2)), xs = [], ys = [], mustX = [], mustY = [];
  for (const l of links) { mustY.push(l.y1, l.y2); for (const b of [l.from, l.to]) mustX.push(b.x - GAP, b.x + b.w + GAP); }
  const axis = (must, more) => { const out = [...new Set(must)]; for (const v of more) if (!out.some(o => Math.abs(o - v) < 5)) out.push(v); return out.sort((a, b) => a - b); };
  for (let i = 0; i < lanes; i++) for (const b of boxes) { xs.push(b.x - GAP - i * LANE, b.x + b.w + GAP + i * LANE); ys.push(b.y - GAP - i * LANE, b.y + b.h + GAP + i * LANE); }
  for (const b of soft) { xs.push(b.x - 6, b.x + b.w + 6, b.x - 13); ys.push(b.y - 6, b.y + b.h + 6); } // beside the names
  const X = axis(mustX, xs), Y = axis(mustY, ys), nx = X.length, ny = Y.length, at = (i, j) => j * nx + i;
  const cross = (r, x1, y1, x2, y2, m) => x1 < r.x + r.w + m && x2 > r.x - m && y1 < r.y + r.h + m && y2 > r.y - m;
  const H = new Float64Array(nx * ny).fill(-1), V = new Float64Array(nx * ny).fill(-1); // cost to the right / down; -1 = closed
  for (let j = 0; j < ny; j++) for (let i = 0; i < nx; i++) {
    if (i < nx - 1 && !boxes.some(b => cross(b, X[i], Y[j], X[i + 1], Y[j], 4))) { const d = X[i + 1] - X[i]; H[at(i, j)] = d * (soft.some(b => cross(b, X[i], Y[j], X[i + 1], Y[j], 0)) ? 5 : 1); }
    if (j < ny - 1 && !boxes.some(b => cross(b, X[i], Y[j], X[i], Y[j + 1], 4))) { const d = Y[j + 1] - Y[j]; V[at(i, j)] = d * (soft.some(b => cross(b, X[i], Y[j], X[i], Y[j + 1], 0)) ? 5 : 1); }
  }
  const usedH = [], usedV = []; // the pieces already drawn: [fixed, from, to]
  const extra = (hor, c, a, b) => { let e = 0; const same = hor ? usedH : usedV, other = hor ? usedV : usedH;
    for (const u of same) if (Math.abs(u[0] - c) < 5 && u[1] < b && u[2] > a) e += 60 + 6 * (Math.min(u[2], b) - Math.max(u[1], a)); // on top of another line
    for (const u of other) if (u[0] > a && u[0] <= b && u[1] <= c && u[2] >= c) e += 14; return e; }; // across one
  const DX = [1, 0, -1, 0], DY = [0, 1, 0, -1], out = {};
  const order = links.slice().sort((a, b) => Math.abs(a.y1 - a.y2) + Math.abs(a.from.x - a.to.x) - Math.abs(b.y1 - b.y2) - Math.abs(b.from.x - b.to.x));
  for (const l of order) {
    const dist = new Float64Array(nx * ny * 4).fill(Infinity), prev = new Int32Array(nx * ny * 4).fill(-1), heap = [];
    const push = (d, s) => { let i = heap.length; const c = s >> 2, x = X[c % nx], y = Y[(c - c % nx) / nx]; heap.push([d + Math.min(Math.abs(x - l.to.x), Math.abs(x - l.to.x - l.to.w)) * .9 + Math.abs(y - l.y2) * .9, s, d]); while (i) { const p = (i - 1) >> 1; if (heap[p][0] <= heap[i][0]) break; [heap[p], heap[i]] = [heap[i], heap[p]]; i = p; } };
    const pop = () => { const top = heap[0], last = heap.pop(); if (heap.length) { heap[0] = last; let i = 0; for (;;) { let c = 2 * i + 1; if (c >= heap.length) break; if (c + 1 < heap.length && heap[c + 1][0] < heap[c][0]) c++; if (heap[i][0] <= heap[c][0]) break; [heap[c], heap[i]] = [heap[i], heap[c]]; i = c; } } return top; };
    const eh = new Float64Array(nx * ny).fill(-1), ev = new Float64Array(nx * ny).fill(-1); // the price of the lines already drawn, once per piece of the grid
    const j1 = Y.indexOf(l.y1), j2 = Y.indexOf(l.y2), sides = b => [[X.indexOf(b.x - GAP), 2], [X.indexOf(b.x + b.w + GAP), 0]], goals = {};
    for (const [i, d] of sides(l.from)) { const s = at(i, j1) * 4 + d; dist[s] = 0; push(0, s); }
    for (const [i, d] of sides(l.to)) goals[at(i, j2)] = d; // it leaves there to the left / right, so it comes in the other way
    let end = -1;
    while (heap.length) {
      const [, s, d] = pop(); if (d > dist[s]) continue; const c = s >> 2, dir = s & 3, i = c % nx, j = (c - i) / nx;
      if (goals[c] !== undefined && dir === (goals[c] + 2) % 4) { end = s; break; }
      for (let nd = 0; nd < 4; nd++) { if (nd === (dir + 2) % 4) continue; const i2 = i + DX[nd], j2n = j + DY[nd]; if (i2 < 0 || j2n < 0 || i2 >= nx || j2n >= ny) continue;
        const hor = nd % 2 === 0, base = hor ? H[at(Math.min(i, i2), j)] : V[at(i, Math.min(j, j2n))]; if (base < 0) continue;
        const p = at(Math.min(i, i2), Math.min(j, j2n)), memo = hor ? eh : ev; if (memo[p] < 0) memo[p] = hor ? extra(true, Y[j], X[Math.min(i, i2)], X[Math.max(i, i2)]) : extra(false, X[i], Y[Math.min(j, j2n)], Y[Math.max(j, j2n)]);
        const e = memo[p];
        const nd2 = d + base + e + (nd === dir ? 0 : 26), s2 = at(i2, j2n) * 4 + nd; if (nd2 < dist[s2]) { dist[s2] = nd2; prev[s2] = s; push(nd2, s2); } }
    }
    let pts = [];
    if (end >= 0) { for (let s = end; s >= 0; s = prev[s]) { const c = s >> 2, i = c % nx; pts.unshift({ x: X[i], y: Y[(c - i) / nx] }); }
      const edge = (b, p) => ({ x: p.x < b.x ? b.x : b.x + b.w, y: p.y }); pts = [edge(l.from, pts[0]), ...pts, edge(l.to, pts[pts.length - 1])]; }
    else { const r = l.from.x < l.to.x, a = { x: r ? l.from.x + l.from.w : l.from.x, y: l.y1 }, b = { x: r ? l.to.x : l.to.x + l.to.w, y: l.y2 }, m = (a.x + b.x) / 2; pts = [a, { x: m, y: a.y }, { x: m, y: b.y }, b]; } // shut in on every side
    pts = pts.filter((p, i) => !i || i === pts.length - 1 || !((pts[i - 1].x === p.x && p.x === pts[i + 1].x) || (pts[i - 1].y === p.y && p.y === pts[i + 1].y)));
    for (let i = 0; i < pts.length - 1; i++) { const a = pts[i], b = pts[i + 1]; if (a.y === b.y) usedH.push([a.y, Math.min(a.x, b.x), Math.max(a.x, b.x)]); else usedV.push([a.x, Math.min(a.y, b.y), Math.max(a.y, b.y)]); }
    out[l.id] = pts;
  }
  return out;
}
let markCache = { key: '', ways: {} };
// the lines of harness h with the tables as they are drawn now: [{ w, from, to, pts }]
function markLines(h) {
  const links = []; for (const w of wiresOfH(h)) { if (!isMarked(w.num)) continue; const ka = placedKey(w, w.a), kb = placedKey(w, w.b), A = TABLE_AT[ka], B = TABLE_AT[kb]; if (A && B && ka !== kb) links.push({ id: w.id, w, from: A, y1: A.rows[w.id], to: B, y2: B.rows[w.id] }); }
  if (!links.length) return [];
  const soft = LABEL_AT, boxes = Object.values(TABLE_AT);
  const key = JSON.stringify([links.map(l => [l.id, l.y1, l.y2, l.from.x, l.to.x]), boxes.map(b => [b.x, b.y, b.w, b.h]), soft]);
  if (markCache.key !== key) markCache = { key, ways: routeLines(links, boxes, soft) };
  return links.map(l => ({ w: l.w, pts: markCache.ways[l.id] }));
}
function roundedPath(pts, r) {
  let d = `M${pts[0].x},${pts[0].y}`;
  for (let i = 1; i < pts.length - 1; i++) { const a = pts[i - 1], p = pts[i], b = pts[i + 1], la = Math.hypot(a.x - p.x, a.y - p.y), lb = Math.hypot(b.x - p.x, b.y - p.y), q = Math.min(r, la / 2, lb / 2);
    d += ` L${p.x + (a.x - p.x) / (la || 1) * q},${p.y + (a.y - p.y) / (la || 1) * q} Q${p.x},${p.y} ${p.x + (b.x - p.x) / (lb || 1) * q},${p.y + (b.y - p.y) / (lb || 1) * q}`; }
  return d + ` L${pts[pts.length - 1].x},${pts[pts.length - 1].y}`;
}
EXT.layers.push(h => {
  if (!markActive()) return null; let g = '', flags = ''; const placed = [];
  for (const { w, pts } of markLines(h)) {
    const c = markColour(w.num), d = roundedPath(pts, 5), e = pts[pts.length - 1];
    g += `<path d="${d}" class="mkc"/><path d="${d}" class="mkl" style="stroke:${c}"/>`;
    flags += `<circle cx="${pts[0].x}" cy="${pts[0].y}" r="3.2" fill="${c}"/><circle cx="${e.x}" cy="${e.y}" r="3.2" fill="${c}"/>`;
    // its number, on its longest piece, clear of the numbers of the other lines
    const W = w.num.length * 6.4 + 9, segs = pts.slice(1).map((p, i) => [pts[i], p]).sort((a, b) => Math.hypot(b[1].x - b[0].x, b[1].y - b[0].y) - Math.hypot(a[1].x - a[0].x, a[1].y - a[0].y)).slice(0, 2);
    let spot = null; for (const [a, b] of segs) for (const f of [.5, .35, .65, .22, .78]) { const q = { x: a.x + (b.x - a.x) * f, y: a.y + (b.y - a.y) * f }; if (!spot && !placed.some(p => Math.abs(p.x - q.x) < (p.w + W) / 2 + 2 && Math.abs(p.y - q.y) < 15)) spot = q; }
    if (!spot) continue; placed.push({ ...spot, w: W }); flags += `<g class="mkf" transform="translate(${spot.x},${spot.y})"><rect x="${-W / 2}" y="-7" width="${W}" height="14" rx="3" style="stroke:${c}"/><text y="3.8">${esc(w.num)}</text></g>`;
  }
  return { over: `<g class="mk">${g}${flags}</g>` };
});

// ---- picking: the Wires list on the left (studio-nav.js), the Properties of a part (studio-cards.js), the schematic
const swatches = (act, now) => MARK_COLOURS.map(c => `<button class="msw ${now === c ? 'on' : ''}" data-act="${act}" data-c="${c}" style="background:${c}" title="${c === MARK_COLOURS[0] ? 'Green, the usual colour' : ''}"></button>`).join('');
EXT.itemSections.push(inTab('wires', (k, h) => {
  if (!h) return ''; const nums = [...new Set(itemWires(k).filter(w => wireHarness(w).h === h).map(w => w.num))]; if (!nums.length) return '';
  const all = nums.every(n => isMarked(n));
  return `<div class="row" style="padding:6px 10px 2px"><button class="btn" data-act="markPart" data-nums="${esc(nums.join(','))}" data-on="${all ? '' : '1'}"><span class="ms">ink_highlighter</span>${all ? 'Hide the lines of' : 'Show the lines of'} its ${nums.length} wire${nums.length > 1 ? 's' : ''}</button></div>`;
}));
EXT.toolbar.push(() => `<button class="tb ${markActive() ? 'on2' : ''}" data-act="markMode" title="Lines of the marked wires, from pin to pin: show or hide (H). Mark a wire in the Wires list, or in the Properties of a connector"><span class="ms">ink_highlighter</span>Marked${ST.marks.size ? ` <b>${ST.marks.size}</b>` : ''}</button>`);
EXT.keys.h = () => ACT.markMode();
const redrawMarks = () => { const box = $('#navlist'), y = box ? box.scrollTop : 0; render(); const b2 = $('#navlist'); if (b2) b2.scrollTop = y; if (!$('#overlay').hidden && ST.ovDraw) ST.ovDraw(); };
Object.assign(ACT, {
  markMode: () => { if (!ST.marks.size) { ST.nav = 'wires'; ST.markOn = true; render(); toast('Tick wires in the list on the left, or in the Properties of a connector'); return; } ST.markOn = !ST.markOn; render(); },
  markWire: el => { toggleMark(el.dataset.num); redrawMarks(); },
  markPart: el => { for (const n of el.dataset.nums.split(',')) { if (el.dataset.on) ST.marks.add(n); else ST.marks.delete(n); } ST.markOn = true; redrawMarks(); },
  markClear: () => { ST.marks.clear(); ST.markCols = {}; redrawMarks(); },
  markColour: el => { ST.markColor = el.dataset.c; ST.markCols = {}; redrawMarks(); },
  markEach: () => { const nums = [...ST.marks].sort(byNum); ST.markCols = {}; nums.forEach((n, i) => { ST.markCols[n] = MARK_COLOURS[i % MARK_COLOURS.length]; }); redrawMarks(); },
  markOne: (el, e) => { const num = el.dataset.num, r = el.getBoundingClientRect(); showMenu(r.left, r.bottom + 4, `<div class="mh">Line of wire ${esc(num)}</div><div class="mswrow">${swatches('', markColour(num))}</div>`, m => m.querySelectorAll('.msw').forEach(b => { b.onclick = ev => { ev.stopPropagation(); m.hidden = true; ST.markCols[num] = b.dataset.c; redrawMarks(); }; })); },
  markSheet: () => openMarkSheet(curH()),
});
document.addEventListener('change', e => { if (e.target.id === 'markAny') { ST.markColor = e.target.value; ST.markCols = {}; redrawMarks(); } });

// ---- the sheet: the drawing with the lines of the marked wires, and their table; all from the data
function markSheetSvg(h) {
  const x = harness(h), c = document.getElementById('content'), bb = c && c.getBBox(), rs = markedRoutes(h), rowH = 6.4, tableH = 12 + rs.length * rowH;
  const area = { x: 13, y: 24, w: 394, h: Math.max(110, 248 - tableH - 18) }, sc = bb && bb.width ? Math.min(area.w / bb.width, area.h / bb.height) : 1;
  const tx = bb ? area.x + (area.w - bb.width * sc) / 2 - bb.x * sc : 0, ty = bb ? area.y + (area.h - bb.height * sc) / 2 - bb.y * sc : 0;
  const drawing = c ? `<g class="hdraw" transform="translate(${tx},${ty}) scale(${sc})">${c.innerHTML.replace(/class="(seghit|nodehit|selglow|hipath|nodesel)[^"]*"/g, 'class="$1" visibility="hidden"')}</g>` : '';
  const cols = [[13, 'Wire'], [32, 'Colour'], [54, 'mm²'], [70, 'From'], [150, 'To'], [230, 'Cut length'], [262, 'Signal'], [312, 'The same wire goes on in']], y0 = area.y + area.h + 8;
  const ends = (w, p) => { const k = placedKey(w, p); return k.startsWith('cab:') ? `${label(k)} (to ${pinText(p)})` : `${label(k)} · ${p.pin}`; };
  const draft = rs.some(r => r.check);
  const rows = rs.map((r, i) => { const y = y0 + 6 + (i + 1) * rowH, w = r.w, others = chainOf(w.num).filter(q => q.w.id !== w.id).map(q => pieceLabel(q.w)).join(', ');
    return `<line x1="13" y1="${y + 1.4}" x2="407" y2="${y + 1.4}" class="mkr"/><rect x="13" y="${y - 3}" width="1.6" height="4" fill="${markColour(w.num)}"/><text x="16" y="${y}" class="st b">${esc(w.num)}</text><rect x="32" y="${y - 2.4}" width="4" height="2.8" fill="${WIRE_RGB[w.color] || '#ccc'}" stroke="#1d2733" stroke-width=".2"/><text x="38" y="${y}" class="st">${esc(w.color)}</text><text x="54" y="${y}" class="st">${w.csa}</text>
      <text x="70" y="${y}" class="st">${esc(ends(w, w.a))}</text><text x="150" y="${y}" class="st">${esc(ends(w, w.b))}</text><text x="230" y="${y}" class="st">${r.cut ? r.cut + ' mm' + (r.check ? ' ?' : '') : 'no path'}</text><text x="262" y="${y}" class="st">${esc(w.signal || '')}</text><text x="312" y="${y}" class="st">${esc(others || '-')}</text>`; }).join('');
  return `<svg class="sheetsvg marksheet" viewBox="0 0 420 297" xmlns="http://www.w3.org/2000/svg"><rect width="420" height="297" fill="#fff"/><rect x="5" y="5" width="410" height="287" class="fr"/><rect x="10" y="10" width="400" height="277" class="fr2"/>
    <text x="13" y="18" class="ttag">${esc(x.tag)}</text><text x="${15 + x.tag.length * 4}" y="18" class="sh2">${esc(ST.markNote || 'Marked wires')}</text>${drawing}
    <line x1="10" y1="${y0 - 5}" x2="410" y2="${y0 - 5}" class="fr2"/>${cols.map(c2 => `<text x="${c2[0]}" y="${y0 + 3}" class="sg">${c2[1]}</text>`).join('')}<line x1="13" y1="${y0 + 5}" x2="407" y2="${y0 + 5}" class="fr2"/>${rows}
    <text x="13" y="284" class="st">${rs.length} of ${wiresOfH(h).length} wires of ${esc(x.tag)} ${esc(x.name)}, marked by hand · a line joins pins, its length is not the wire's${draft ? ' · ? = a length on the way is still from the draft' : ''}</text><text x="407" y="284" class="st" text-anchor="end">demo machine · 2026-12-25 · A3</text></svg>`;
}
function openMarkSheet(h) {
  if (!h || !markedRoutes(h).length) { toast('Mark a wire of this harness first'); return; }
  if (!ST.markOn) { ST.markOn = true; render(); }
  M.views++; ST.ovDraw = null;
  $('#overlay').innerHTML = `<div class="ovbox"><div class="ovhead"><span class="ms">ink_highlighter</span><b>Marked wires of ${esc(htag(h))}</b><input id="markNote" class="marknote" value="${esc(ST.markNote)}" placeholder="What the sheet is for, e.g. Add the rear work light"><span class="sp"></span><button class="btn" data-act="printSheet"><span class="ms">print</span>Print / PDF</button><button class="btn" data-act="closeOverlay"><span class="ms">close</span></button></div><div class="ovbody sheetbody" id="markBody">${markSheetSvg(h)}</div></div>`;
  $('#markNote').oninput = e => { ST.markNote = e.target.value; $('#markBody').innerHTML = markSheetSvg(h); };
  $('#overlay').hidden = false; status();
}
// on the schematic: a clicked wire can be marked from the bar below it
const schBarBeforeMarks = EXT.schBar;
EXT.schBar = () => ST.ovWire ? schBarBeforeMarks() + `<button class="btn ${isMarked(ST.ovWire) ? '' : 'primary'}" data-act="markWire" data-num="${esc(ST.ovWire)}"><span class="ms">ink_highlighter</span>${isMarked(ST.ovWire) ? 'Unmark' : 'Mark'} wire ${esc(ST.ovWire)}</button>` : schBarBeforeMarks();
