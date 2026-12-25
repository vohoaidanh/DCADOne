// Harness Studio feature S4: lengths with fewer operations. Measured in the mockups: typing lengths was 21 of the 26
// operations for the whole demo machine. (1) The length table: every bundle of the harness in order from its start, numbered
// on the drawing; a column pasted from a spreadsheet or a shop sheet fills it from that row down, one step. (2) A distance
// measured on the machine between two parts ("X10.OUT to S2.X1 is 1 800"): with one unknown bundle on the way, dcad works it
// out; with several, it shares the rest by the drawn lengths and marks them estimated (≈, still to check). (3) The distance
// along the harness between two parts, read off.
'use strict';
ST.lenTable = false;
// the bundles in order: breadth first from the start of the harness (its first part), each named S1, S2, ...
function segOrder(h) {
  // from where the harness starts: the node of its first part (Quick start puts its seed there; by hand, the first part dropped)
  const t = topo(h), num = id => parseInt(id.slice(1)) || 0, withItems = Object.keys(t.nodes).filter(id => itemsAt(h, id).length).sort((a, b) => num(a) - num(b)), from = withItems[0] || trunkStart(h);
  if (!from) return [];
  const seen = new Set([from]), q = [from], out = [], bk = {}; let nb = 0;
  while (q.length) { const u = q.shift(); for (const s of Object.values(t.segs).filter(x => x.a === u || x.b === u).sort((a, b) => a.id.localeCompare(b.id, undefined, { numeric: true }))) {
    const v = s.a === u ? s.b : s.a; if (seen.has(v)) continue; seen.add(v); q.push(v); out.push({ s, from: u, to: v }); } }
  for (const s of Object.values(t.segs)) if (!out.some(o => o.s === s)) out.push({ s, from: s.a, to: s.b }); // pieces not joined
  const name = n => { const it = itemsAt(h, n); if (it.length) return it.map(label).join(' + '); if (!bk[n]) bk[n] = 'B' + (++nb); return bk[n]; };
  const named = out.map(o => ({ s: o.s, from: name(o.from), to: name(o.to) }));
  return named.map((o, i) => Object.assign(o, { no: 'S' + (i + 1) }));
}
function setLengths(h, entries, description) { // entries: [{ sid, len }]
  return cmd(description, () => { const t = topo(h); for (const e of entries) { const s = t.segs[e.sid]; if (s && e.len > 0) { s.len = Math.round(e.len); s.check = false; delete s.est; } } if (measOf(h).length) solveLengths(h); }); // a typed length is known: the measures are solved again
}
// distances measured on the machine between two parts, kept (S.meas[h]) and solved together: the bundles not typed by hand
// are the unknowns; least squares that stays close to the drawn proportions where the measures do not decide ((
// least squares with a small pull towards the drawn proportions); a bundle the measures fix whatever the proportions is solved, the others are estimates (≈)
const measOf = h => ((S.meas || {})[h]) || [];
function solveMatrix(M, v) { const n = v.length, A = M.map((r, i) => r.concat([v[i]])); for (let c = 0; c < n; c++) { let p = c; for (let r = c + 1; r < n; r++) if (Math.abs(A[r][c]) > Math.abs(A[p][c])) p = r; [A[c], A[p]] = [A[p], A[c]]; const d = A[c][c] || 1e-9; for (let r = 0; r < n; r++) if (r !== c) { const f = A[r][c] / d; for (let k = c; k <= n; k++) A[r][k] -= f * A[c][k]; } } return A.map((r, i) => r[n] / (r[i] || 1e-9)); }
function solveLengths(h) {
  const t = topo(h), ms = measOf(h).map(m => ({ m, path: shortest(h, nodeOfItem(h, m.a), nodeOfItem(h, m.b)) })).filter(x => x.path && x.path.length);
  const unknown = Object.values(t.segs).filter(s => s.check && ms.some(x => x.path.includes(s.id))); if (!unknown.length) return { solved: 0, est: 0, worst: 0 };
  const drawn = s => { const p = segPts(t, s); let d = 0; for (let i = 0; i < p.length - 1; i++) d += Math.hypot(p[i + 1].x - p[i].x, p[i + 1].y - p[i].y); return d || 1; };
  const A = ms.map(x => unknown.map(s => x.path.includes(s.id) ? 1 : 0)), b = ms.map(x => x.m.mm - x.path.reduce((n, id) => n + (t.segs[id].check ? 0 : t.segs[id].len), 0));
  const scale = b.reduce((n, v) => n + v, 0) / Math.max(1, ms.reduce((n, x) => n + x.path.filter(id => t.segs[id].check).reduce((m, id) => m + drawn(t.segs[id]), 0), 0));
  // minimise |Ax − b|² + ε|x − prior|²: the measures decide what they can, the drawn proportions the rest
  const eps = 1e-4, n = unknown.length, AtA = unknown.map((_, i) => unknown.map((__, j) => A.reduce((m, r) => m + r[i] * r[j], 0) + (i === j ? eps : 0))), Atb = unknown.map((_, i) => A.reduce((m, r, k) => m + r[i] * b[k], 0));
  const run = prior => solveMatrix(AtA.map(r => r.slice()), Atb.map((v, i) => v + eps * prior[i]));
  const p0 = unknown.map(s => drawn(s) * scale), x0 = run(p0), x1 = run(p0.map((p, j) => p * (1 + 0.37 * ((j * 7919) % 5 - 2)))) ;
  const res = A.map((r, i) => Math.abs(r.reduce((n, a, j) => n + a * x0[j], 0) - b[i]));
  let solved = 0, est = 0;
  unknown.forEach((s, j) => { s.len = Math.max(STEP, Math.round(x0[j] / STEP) * STEP); if (Math.abs(x0[j] - x1[j]) < 1) { s.check = false; delete s.est; solved++; } else { s.est = true; est++; } });
  return { solved, est, worst: Math.max(0, ...res) };
}
function measure(h, k1, k2, total) {
  const path = shortest(h, nodeOfItem(h, k1), nodeOfItem(h, k2)); if (!path || !path.length) return { err: 'They are not joined by bundles' };
  const t = topo(h); if (!path.some(id => t.segs[id].check)) return { err: `Every bundle on the way is typed: the harness says ${path.reduce((n, id) => n + t.segs[id].len, 0)} mm` };
  let r = null;
  cmd(`${label(k1)} to ${label(k2)}: ${total} mm measured`, () => { S.meas = S.meas || {}; S.meas[h] = measOf(h).filter(m => !((m.a === k1 && m.b === k2) || (m.a === k2 && m.b === k1))).concat([{ a: k1, b: k2, mm: total }]); r = solveLengths(h); });
  return r;
}
function forgetMeasure(h, i) { cmd('Forget a measured distance', () => { S.meas[h] = measOf(h).filter((m, j) => j !== i); }); }
// ---- drawing: the bundle numbers while the table is open; ≈ on estimated lengths
EXT.layers.push((h, ctx) => {
  let over = '';
  for (const s of Object.values(ctx.t.segs)) if (s.est) { const p = segPts(ctx.t, s), A = p[0], B = p[1]; over += `<text class="estl" x="${(A.x + B.x) / 2}" y="${(A.y + B.y) / 2 + 28}" text-anchor="middle">≈ estimated</text>`; }
  if (ST.lenTable) for (const o of segOrder(h)) { const p = segPts(ctx.t, o.s); let bi = 0, bl = -1; for (let i = 0; i < p.length - 1; i++) { const d = Math.hypot(p[i + 1].x - p[i].x, p[i + 1].y - p[i].y); if (d > bl) { bl = d; bi = i; } }
    const A = p[bi], B = p[bi + 1], x = A.x + (B.x - A.x) * 0.3, y = A.y + (B.y - A.y) * 0.3; over += `<g class="segno"><circle cx="${x}" cy="${y}" r="11"/><text x="${x}" y="${y + 4}" text-anchor="middle">${o.no.slice(1)}</text></g>`; }
  return { over };
});
EXT.harnessTop.push(h => { const ms = measOf(h); if (!ms.length) return ''; const t = topo(h);
  return `<div class="rsec"><span class="ms">straighten</span>Measured on the machine · ${ms.length}</div><div style="padding:0 8px"><table class="wt"><tbody>${ms.map((m, i) => { const p = shortest(h, nodeOfItem(h, m.a), nodeOfItem(h, m.b)), now = p ? p.reduce((n, id) => n + t.segs[id].len, 0) : null; return `<tr><td class="mono">${esc(label(m.a))} ↔ ${esc(label(m.b))}</td><td class="mono"><b>${m.mm}</b></td><td class="dim">${now !== null && Math.abs(now - m.mm) > STEP ? 'harness ' + now : '✓'}</td><td><button class="link" data-act="forgetMeas" data-i="${i}">forget</button></td></tr>`; }).join('')}</tbody></table></div>`; });
EXT.toolbar.push(Object.assign(() => `<button class="tb ${ST.lenTable ? 'on2' : ''}" data-act="lenTable" title="Every length in one table; paste a column (Shift+L). One after the other on the drawing: L"><span class="ms">straighten</span>Lengths</button>`, { at: 2 }));
EXT.keys.l = e => { if (e.shiftKey) ACT.lenTable(); else ACT.lengths(); };
// ---- right: the table on top of the harness card while it is open; the distance on a part
EXT.harnessTop.push(h => {
  if (!ST.lenTable) return '';
  const rows = segOrder(h);
  return `<div class="rsec"><span class="ms">table_rows</span>Length table · ${rows.length} bundles<span style="margin-left:auto"><button class="link" data-act="lenTable">close</button></span></div>
    <div class="lnote" style="padding:0 12px 4px">Type, or paste a column of numbers (from a spreadsheet or the shop's sheet) into a row: it fills from there down, one step. The numbers are on the drawing.</div>
    <div style="padding:0 8px"><table class="wt lent"><thead><tr><th>No</th><th>From</th><th>To</th><th>mm</th></tr></thead><tbody>${rows.map((r, i) => `<tr><td class="mono"><b>${r.no}</b></td><td class="mono">${esc(r.from)}</td><td class="mono">${esc(r.to)}</td>
      <td><input class="lenin ${r.s.check ? 'check' : ''}" data-lrow="${i}" data-sid="${r.s.id}" value="${r.s.check ? '' : r.s.len}" placeholder="${r.s.est ? '≈' + r.s.len : r.s.len + ' ?'}"></td></tr>`).join('')}</tbody></table></div>`;
});
function distanceText(h, k, o) {
  const p = shortest(h, nodeOfItem(h, k), nodeOfItem(h, o)); if (!p) return 'not joined by bundles';
  const t = topo(h), segs = p.map(id => t.segs[id]), open = segs.filter(s => s.check).length;
  return `now ${segs.reduce((n, s) => n + s.len, 0)} mm along the harness${open ? ', ' + open + ' bundle' + (open > 1 ? 's' : '') + ' on the way not typed' : ''}`;
}
EXT.itemSections.push((k, h) => {
  if (!h || !nodeOfItem(h, k)) return '';
  const others = placedItems(h).filter(x => x !== k); if (!others.length) return '';
  return `<div class="rsec"><span class="ms">straighten</span>Distance along the harness</div>
    <div class="field"><label>To</label><select id="measTo" data-k="${esc(k)}">${others.map(x => `<option value="${esc(x)}">${esc(label(x))}</option>`).join('')}</select></div>
    <div class="field"><label>Measured</label><span class="row"><input id="measMm" placeholder="mm on the machine" style="width:120px"><button class="btn" data-act="measure" data-k="${esc(k)}">Use it</button></span></div>
    <div class="field"><label></label><span class="dim" id="measNow">${esc(distanceText(h, k, others[0]))}</span></div>`;
});
Object.assign(ACT, {
  lenTable: () => { ST.lenTable = !ST.lenTable; if (ST.lenTable) ST.sel = null; render(); if (ST.lenTable) { const f = document.querySelector('.lenin.check') || document.querySelector('.lenin'); if (f) f.focus(); } },
  forgetMeas: el => { forgetMeasure(curH(), +el.dataset.i); render(); },
  measure: el => { const h = curH(), k = el.dataset.k, to = $('#measTo').value, mm = Math.round(+$('#measMm').value); if (!(mm > 0)) { toast('Type the distance measured, in mm'); return; }
    const r = measure(h, k, to, mm); if (r.err) { toast(r.err); return; } render();
    toast((r.solved ? `${r.solved} bundle${r.solved > 1 ? 's' : ''} worked out from the measures` : 'Not enough measures yet to fix a bundle') + (r.est ? `; ${r.est} estimated by the drawing (≈) until another measure or a typed length settles them` : '') + (r.worst > STEP ? `; the measures disagree by ${Math.round(r.worst)} mm` : ''), true); },
});
document.addEventListener('change', e => {
  const t = e.target;
  if (t.id === 'measTo') { $('#measNow').textContent = distanceText(curH(), t.dataset.k, t.value); return; }
  if (!t.classList || !t.classList.contains('lenin')) return; const h = curH(), n = Math.round(+t.value); if (!h || !(n > 0)) return;
  const i = +t.dataset.lrow; setLengths(h, [{ sid: t.dataset.sid, len: n }], `Length ${n} mm`); render(); const nx = document.querySelector(`.lenin[data-lrow="${i + 1}"]`); if (nx) nx.focus();
});
document.addEventListener('paste', e => {
  const t = e.target; if (!t.classList || !t.classList.contains('lenin')) return;
  const nums = (e.clipboardData.getData('text') || '').split(/[\r\n\t;]+/).map(x => x.trim().replace(',', '.')).filter(Boolean).map(Number).filter(n => n > 0);
  if (nums.length < 2) return; e.preventDefault();
  const h = curH(), rows = segOrder(h), i0 = +t.dataset.lrow, entries = nums.slice(0, rows.length - i0).map((n, j) => ({ sid: rows[i0 + j].s.id, len: n }));
  setLengths(h, entries, `${entries.length} lengths pasted`); render(); toast(`${entries.length} lengths pasted from ${rows[i0].no} down, one step`, true);
});
