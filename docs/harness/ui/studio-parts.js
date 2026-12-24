// Harness Studio feature: the parts of a harness (slice 2) - connector charts (housing, terminal and seal per cavity, cavity
// plugs, secondary locks), ring terminals on studs, protections on bundles, clips and grommets, and the bill of materials.
// Learnt from: Capital (a parts selector that picks terminals, seals, plugs and add-ons; bundle diameter, taping quantity,
// harness weight), EPLAN Harness proD (AutoAttach parts; per-cavity terminal / seal / plug needs; clips; bundle protection),
// Zuken E3.formboard (protection and tape added from the segment diameter; configurable tables), SKYCAD (harness BOM).
// dcad's own: a choice that is the same for many cavities is made once ("1.0 mm² DT sockets: this one"), not per cavity.
// The parts below are made up for the mockup, generic names and no maker part numbers: they are not library data.
'use strict';
const LIB = {
  housings: {
    DT2P: { name: 'DT 2-way plug housing', cav: 2, seal: 'mat', term: 'DT16S', plug: 'DT size 16 cavity plug', lock: 'DT 2-way wedge lock' },
    DT4P: { name: 'DT 4-way plug housing', cav: 4, seal: 'mat', term: 'DT16S', plug: 'DT size 16 cavity plug', lock: 'DT 4-way wedge lock' },
    DT4R: { name: 'DT 4-way receptacle housing', cav: 4, seal: 'mat', term: 'DT16P', plug: 'DT size 16 cavity plug', lock: 'DT 4-way wedge lock' },
    DT12P: { name: 'DT 12-way plug housing', cav: 12, seal: 'mat', term: 'DT16S', plug: 'DT size 16 cavity plug', lock: 'DT 12-way wedge lock' },
    SS2: { name: 'Superseal 1.5 2-way plug housing', cav: 2, seal: 'single', term: 'SS15S', sealFam: 'SS', plug: 'Superseal cavity plug', lock: null },
  },
  terminals: {
    DT16S: [{ id: 'dt16s-a', name: 'Size 16 socket, 0.5–1.0 mm²', short: 'S16 .5-1', mm2: [0.5, 1.0] }, { id: 'dt16s-b', name: 'Size 16 socket, 1.0–2.0 mm²', short: 'S16 1-2', mm2: [1.0, 2.0] }],
    DT16P: [{ id: 'dt16p-a', name: 'Size 16 pin, 0.5–1.0 mm²', short: 'P16 .5-1', mm2: [0.5, 1.0] }, { id: 'dt16p-b', name: 'Size 16 pin, 1.0–2.0 mm²', short: 'P16 1-2', mm2: [1.0, 2.0] }],
    SS15S: [{ id: 'ss-a', name: 'Superseal socket, 0.5–1.0 mm²', short: 'SS .5-1', mm2: [0.5, 1.0] }, { id: 'ss-b', name: 'Superseal socket, 1.5–2.5 mm²', short: 'SS 1.5-2.5', mm2: [1.5, 2.5] }],
  },
  seals: { SS: [{ id: 'ssl-y', name: 'Superseal wire seal, 0.5–1.0 mm²', short: 'seal .5-1', mm2: [0.5, 1.0] }, { id: 'ssl-r', name: 'Superseal wire seal, 1.5–2.5 mm²', short: 'seal 1.5-2.5', mm2: [1.5, 2.5] }] },
  rings: [
    { id: 'r10-35', name: 'Ring terminal M10, 25–35 mm²', stud: 'M10', mm2: [25, 35] }, { id: 'r8-35', name: 'Ring terminal M8, 25–35 mm²', stud: 'M8', mm2: [25, 35] },
    { id: 'r8-6', name: 'Ring terminal M8, 4–6 mm²', stud: 'M8', mm2: [4, 6] }, { id: 'r8-2', name: 'Ring terminal M8, 0.5–2.5 mm²', stud: 'M8', mm2: [0.5, 2.5] },
    { id: 'r6-2', name: 'Ring terminal M6, 0.5–2.5 mm²', stud: 'M6', mm2: [0.5, 2.5] }, { id: 'r6-6', name: 'Ring terminal M6, 4–6 mm²', stud: 'M6', mm2: [4, 6] },
  ],
  // the harness-side housing that mates with each device connector (from the device's part, in dcad)
  mating: { 'X10.OUT': ['DT12P'], 'S2.X1': ['DT2P'], 'S3.X1': ['DT2P'], 'X20.M': ['DT4R'], 'X20.F': ['DT4P'], 'E1.X1': ['SS2'], 'E2.X1': ['SS2'], 'B1.X1': ['DT4P'] },
  studs: { 'G1:POS': 'M10', 'G1:NEG': 'M10', 'S1:P': 'M8', 'X1:P': 'M8', 'M1:P.30': 'M10', 'M1:P.31': 'M10', 'M1:P.50': 'M6', 'GP1:P': 'M8' },
  protections: {
    conduit: { name: 'Corrugated conduit', short: 'NW', sizes: [7, 10, 13, 17, 23, 29], margin: 1.15 },
    sleeve: { name: 'Braided sleeve', short: 'BS', sizes: [6, 10, 15, 20, 25], margin: 1.1 },
    shrink: { name: 'Heat-shrink sleeve', short: 'HS', sizes: [6, 9, 12, 19, 25], margin: 1.05 },
    tape: { name: 'PVC tape 19 mm, half overlap', short: 'tape', sizes: null },
  },
  fixings: { clip: { name: 'Bundle clip, edge mount', short: 'clip' }, grommet: { name: 'Rubber grommet, panel pass-through', short: 'grommet' } },
};
const PS = () => { S.chart = S.chart || {}; S.rings = S.rings || {}; S.prot = S.prot || {}; S.fix = S.fix || {}; };
const chartOf = k => (S.chart || {})[k] || {};
const fits = (part, w) => w.csa >= part.mm2[0] && w.csa <= part.mm2[1];
const termById = id => Object.values(LIB.terminals).flat().find(t => t.id === id);
const sealById = id => Object.values(LIB.seals).flat().find(t => t.id === id);
const ringById = id => LIB.rings.find(r => r.id === id);

// ---- connector charts
function pinsOf(h, k) { const [tag, port] = k.split('.'), out = {}; for (const w of itemWires(k).filter(x => wireHarness(x).h === h)) { const here = w.a.dev === tag && w.a.port === port ? w.a : w.b; (out[here.pin] = out[here.pin] || []).push(w); } return out; }
function chartRows(h, k) {
  const c = chartOf(k), H = c.housing && LIB.housings[c.housing], pins = pinsOf(h, k);
  const n = H ? H.cav : Math.max(0, ...Object.keys(pins).map(x => parseInt(x) || 0));
  const rows = [];
  for (let i = 1; i <= n; i++) {
    const p = String(i), ws = pins[p] || [], w = ws[0], cav = (c.cav || {})[p] || {};
    const termOpts = H && w ? LIB.terminals[H.term].filter(t => fits(t, w)) : [], sealOpts = H && w && H.seal === 'single' ? LIB.seals[H.sealFam].filter(t => fits(t, w)) : [];
    rows.push({ pin: p, w, ws, term: cav.term || null, seal: cav.seal || null, termOpts, sealOpts, plug: !!(H && !w && H.seal !== 'none'),
      termBad: !!(cav.term && w && !termOpts.some(t => t.id === cav.term)), sealBad: !!(cav.seal && w && !sealOpts.some(t => t.id === cav.seal)) });
  }
  return rows;
}
function connectorsOf(h) { return placedItems(h).filter(k => itemKind(k) === 'connector'); }
// ---- ring terminals: one per wire end on a stud or a ground point, chosen by the stud size and the wire size
function ringEnds(h) {
  const out = [];
  for (const w of wiresOfH(h)) for (const [side, pin] of [['a', w.a], ['b', w.b]]) {
    const k = placedKey(w, pin); if (k.startsWith('cab:')) continue; const kind = itemKind(k); if (kind !== 'stud' && kind !== 'ground') continue;
    if (!nodeOfItem(h, k)) continue;
    const stud = LIB.studs[`${pin.dev}:${pin.port}.${pin.pin}`] || LIB.studs[`${pin.dev}:${pin.port}`] || 'M8';
    out.push({ key: w.id + ':' + side, w, item: k, stud, opts: LIB.rings.filter(r => r.stud === stud && fits(r, w)) });
  }
  return out;
}
// what is still to choose in a harness, and how much of it dcad can choose by itself (exactly one part fits)
function openChoices(h) {
  const out = { housing: [], term: [], seal: [], ring: [], bad: [], nofit: [], nocav: [], auto: 0 };
  for (const k of connectorsOf(h)) {
    const c = chartOf(k), opts = LIB.mating[k] || [];
    if (!c.housing) { out.housing.push(k); if (opts.length === 1) out.auto++; continue; }
    const H = LIB.housings[c.housing]; for (const [pin, ws] of Object.entries(pinsOf(h, k))) if ((parseInt(pin) || 0) > H.cav) out.nocav.push({ k, pin, w: ws[0], cav: H.cav });
    for (const r of chartRows(h, k)) {
      if (!r.w) continue;
      if (r.termBad || r.sealBad) out.bad.push({ k, r });
      if (!r.term && !r.termOpts.length) out.nofit.push({ k, r, what: 'terminal' });
      else if (!r.term) { out.term.push({ k, r }); if (r.termOpts.length === 1) out.auto++; }
      if (r.sealOpts.length && !r.seal) { out.seal.push({ k, r }); if (r.sealOpts.length === 1) out.auto++; }
    }
  }
  for (const e of ringEnds(h)) if (!S.rings || !S.rings[e.key]) { if (!e.opts.length) out.nofit.push({ e, what: 'ring terminal' }); else { out.ring.push(e); if (e.opts.length === 1) out.auto++; } }
  return out;
}
const openCount = oc => oc.housing.length + oc.term.length + oc.seal.length + oc.ring.length;
function autoFill(h) {
  const before = openChoices(h); if (!before.auto) return null;
  let set = 0;
  cmd(`Auto-fill the parts of ${htag(h)}`, () => {
    PS();
    for (const k of connectorsOf(h)) { const opts = LIB.mating[k] || []; const c = S.chart[k] = S.chart[k] || {}; c.cav = c.cav || {}; if (!c.housing && opts.length === 1) { c.housing = opts[0]; set++; } }
    for (const k of connectorsOf(h)) for (const r of chartRows(h, k)) { if (!r.w) continue; const cv = S.chart[k].cav[r.pin] = S.chart[k].cav[r.pin] || {};
      if (!cv.term && r.termOpts.length === 1) { cv.term = r.termOpts[0].id; set++; } if (r.sealOpts.length === 1 && !cv.seal) { cv.seal = r.sealOpts[0].id; set++; } }
    for (const e of ringEnds(h)) if (!S.rings[e.key] && e.opts.length === 1) { S.rings[e.key] = e.opts[0].id; set++; }
  });
  const after = openChoices(h);
  return { set, left: openCount(after), nofit: after.nofit.length };
}
// the open choices where more than one part fits, grouped by the same choice: one click answers the group
function choiceGroups(h) {
  const g = {}, oc = openChoices(h);
  for (const { k, r } of oc.term) if (r.termOpts.length > 1) { const key = 'term|' + r.termOpts.map(t => t.id).join(',') + '|' + r.w.csa; (g[key] = g[key] || { kind: 'term', opts: r.termOpts, csa: r.w.csa, items: [] }).items.push({ k, pin: r.pin }); }
  for (const { k, r } of oc.seal) if (r.sealOpts.length > 1) { const key = 'seal|' + r.sealOpts.map(t => t.id).join(',') + '|' + r.w.csa; (g[key] = g[key] || { kind: 'seal', opts: r.sealOpts, csa: r.w.csa, items: [] }).items.push({ k, pin: r.pin }); }
  for (const e of oc.ring) if (e.opts.length > 1) { const key = 'ring|' + e.opts.map(t => t.id).join(',') + '|' + e.w.csa; (g[key] = g[key] || { kind: 'ring', opts: e.opts, csa: e.w.csa, items: [] }).items.push({ key: e.key }); }
  return Object.values(g);
}

// ---- protections and fixings
const protOf = (h, sid) => ((S.prot || {})[h] || {})[sid] || null;
function protSize(kind, d) { const P = LIB.protections[kind]; if (!P.sizes) return null; return P.sizes.find(x => x >= (d || 3) * P.margin) || P.sizes[P.sizes.length - 1]; }
function protLabel(kind, d) { const P = LIB.protections[kind], sz = protSize(kind, d); return P.short + (sz ? ' ' + sz : ''); }
const fixOf = (h, n) => ((S.fix || {})[h] || {})[n] || null;
EXT.onSplit.push((h, oldSeg, newSeg) => { const p = protOf(h, oldSeg); if (p) S.prot[h][newSeg] = Object.assign({}, p); });

// ---- the drawing: protections under the bundles, fixings on their nodes
EXT.layers.push((h, ctx) => {
  const t = ctx.t, b = ctx.b; let under = '', over = '';
  for (const s of Object.values(t.segs)) {
    const p = protOf(h, s.id); if (!p) continue; const pts = segPts(t, s); if (pts.some(q => !q)) continue;
    const P = pts.map(q => q.x + ',' + q.y).join(' '), w = ctx.widthOf(s.id);
    under += `<polyline points="${P}" class="prot prot-${p.kind}" stroke-width="${w + 11}"/>`;
    const A = pts[0], B = pts[1], x = A.x + (B.x - A.x) * 0.8, y = A.y + (B.y - A.y) * 0.8;
    over += `<text class="protl" x="${x}" y="${y - w / 2 - 9}" text-anchor="middle">${esc(protLabel(p.kind, b[s.id] && b[s.id].d))}</text>`;
  }
  for (const n of Object.values(t.nodes)) {
    const f = fixOf(h, n.id); if (!f) continue;
    over += f === 'clip' ? `<g class="fix"><rect x="${n.x - 4}" y="${n.y - 13}" width="8" height="26" rx="2"/><path d="M${n.x - 4},${n.y + 13} l-6,7 h20 l-6,-7"/></g><text class="protl" x="${n.x + 10}" y="${n.y + 26}">clip</text>`
      : `<g class="fix"><circle cx="${n.x}" cy="${n.y}" r="13" class="grom"/><circle cx="${n.x}" cy="${n.y}" r="6"/></g><text class="protl" x="${n.x + 15}" y="${n.y + 24}">grommet</text>`;
  }
  return { under, over };
});
// ---- accessories on the left, dropped on a bundle (protection) or on a bundle / node (clip, grommet)
EXT.palette.push(() => {
  const o = !!ST.open.acc;
  return `<div class="grp"><button data-act="fold" data-id="acc"><span class="ms">${o ? 'expand_more' : 'chevron_right'}</span>Protections and fixings</button><button class="link" data-act="protectAll" title="Corrugated conduit, sized from each bundle's diameter, on every bundle with no protection">Protect all</button></div>`
    + (o ? `<div class="lnote">Drop a protection on a bundle (its size follows the bundle); a clip or a grommet on a bundle or a node.</div>`
      + Object.entries(LIB.protections).map(([id, p]) => `<div class="part" draggable="true" data-acc="${id}"><span class="ms">texture</span><span><span class="k">${esc(p.name)}</span><br><span class="d">${p.sizes ? 'sizes ' + p.sizes.join(', ') + ' mm, from the bundle' : 'quantity from the bundle'}</span></span></div>`).join('')
      + Object.entries(LIB.fixings).map(([id, p]) => `<div class="part" draggable="true" data-acc="${id}"><span class="ms">${id === 'clip' ? 'push_pin' : 'radio_button_unchecked'}</span><span><span class="k">${esc(p.name)}</span><br><span class="d">on a bundle or a node</span></span></div>`).join('') : '');
});
EXT.drops.push((h, acc, at) => {
  if (LIB.protections[acc]) { if (!at.seg) { toast('Drop a protection on a bundle'); return false; }
    cmd(`${LIB.protections[acc].name} on a bundle of ${htag(h)}`, () => { PS(); S.prot[h] = S.prot[h] || {}; S.prot[h][at.seg] = { kind: acc }; }); ST.sel = { kind: 'seg', id: at.seg }; return true; }
  if (LIB.fixings[acc]) { if (!at.seg && !at.node) { toast('Drop it on a bundle or a node'); return false; }
    cmd(`${LIB.fixings[acc].name} on ${htag(h)}`, () => { PS(); S.fix[h] = S.fix[h] || {}; const n = at.node || splitSeg(h, at.seg, at.p); S.fix[h][n] = acc; }); return true; }
  return false;
});
// ---- tables on the drawing: terminal and seal columns
TABLE_COLS.splice(4, 0,
  { id: 'term', title: 'Terminal', w: 62, on: true, get: r => { const c = chartOf(r.k).cav || {}, t = c[r.pin] && termById(c[r.pin].term); return t ? t.short : chartOf(r.k).housing ? '?' : ''; }, warn: r => { const c = chartOf(r.k).cav || {}; return !!chartOf(r.k).housing && !(c[r.pin] && c[r.pin].term); } },
  { id: 'seal', title: 'Seal', w: 64, on: false, get: r => { const c = chartOf(r.k).cav || {}, t = c[r.pin] && sealById(c[r.pin].seal); return t ? t.short : ''; } });
// ---- right panel: the chart of a connector, the ring terminals of a stud, the protection of a bundle
EXT.itemSections.push((k, h) => {
  if (!h || !nodeOfItem(h, k)) return '';
  const kind = itemKind(k);
  if (kind === 'connector') {
    const c = chartOf(k), opts = LIB.mating[k] || [], H = c.housing && LIB.housings[c.housing], rows = chartRows(h, k);
    const sel = (pc, pin, list, cur, bad) => `<select data-pc="${pc}" data-k="${esc(k)}" data-pin="${pin}" class="${bad ? 'bad' : !cur ? 'open' : ''}"><option value="">${list.length > 1 ? list.length + ' fit - choose' : list.length ? '-' : 'none fits'}</option>${list.map(t => `<option value="${t.id}" ${cur === t.id ? 'selected' : ''}>${esc(t.name)}</option>`).join('')}${cur && !list.some(t => t.id === cur) ? `<option value="${cur}" selected>${esc((termById(cur) || sealById(cur) || {}).name || cur)} - does not fit</option>` : ''}</select>`;
    return `<div class="rsec"><span class="ms">grid_view</span>Connector chart</div>
      <div class="field"><label>Housing</label><select data-pc="housing" data-k="${esc(k)}" class="${c.housing ? '' : 'open'}"><option value="">${opts.length === 1 ? 'choose - one housing mates with it' : opts.length ? 'choose - ' + opts.length + ' housings mate with it' : 'no mating part known'}</option>${opts.map(id => `<option value="${id}" ${c.housing === id ? 'selected' : ''}>${esc(LIB.housings[id].name)}</option>`).join('')}</select></div>
      ${H ? `<div class="field"><label>With it</label><span class="dim">${H.lock ? esc(H.lock) + ' · ' : ''}${H.seal === 'mat' ? 'sealed by the housing; empty cavities take a plug' : H.seal === 'single' ? 'a seal on each wire; empty cavities take a plug' : 'unsealed'}</span></div>
      <div style="padding:0 8px"><table class="wt chart"><thead><tr><th>Cav</th><th>Wire</th><th>Terminal</th>${H.seal === 'single' ? '<th>Seal</th>' : ''}</tr></thead><tbody>${rows.map(r => `<tr class="${ST.hi && r.w && ST.hi === r.w.id ? 'hi' : ''}"><td class="mono">${r.pin}</td><td class="mono">${r.w ? '<b>' + esc(r.w.num) + '</b> <span class="dim">' + r.w.csa + '</span>' : '<span class="dim">' + (r.plug ? 'plug' : 'empty') + '</span>'}</td>
        <td>${r.w ? sel('term', r.pin, r.termOpts, r.term, r.termBad) : r.plug ? `<span class="dim">${esc(H.plug)}</span>` : ''}</td>${H.seal === 'single' ? `<td>${r.w ? sel('seal', r.pin, r.sealOpts, r.seal, r.sealBad) : ''}</td>` : ''}</tr>`).join('')}</tbody></table></div>` : ''}
      <div class="row" style="padding:4px 10px"><button class="btn" data-act="autoFill"><span class="ms">auto_fix</span>Auto-fill ${esc(htag(h))}</button></div>`;
  }
  if (kind === 'stud' || kind === 'ground') {
    const ends = ringEnds(h).filter(e => e.item === k);
    return `<div class="rsec"><span class="ms">radio_button_checked</span>Ring terminals on ${esc(label(k))} · ${ends.length}</div><div style="padding:0 8px"><table class="wt"><thead><tr><th>Wire</th><th>Stud</th><th>Ring terminal</th></tr></thead><tbody>${ends.map(e => `<tr><td class="mono"><b>${esc(e.w.num)}</b> <span class="dim">${e.w.csa}</span></td><td class="mono">${e.stud}</td>
      <td><select data-pc="ring" data-key="${e.key}" class="${S.rings && S.rings[e.key] ? '' : 'open'}"><option value="">${e.opts.length > 1 ? e.opts.length + ' fit - choose' : e.opts.length ? '-' : 'none fits'}</option>${e.opts.map(r => `<option value="${r.id}" ${S.rings && S.rings[e.key] === r.id ? 'selected' : ''}>${esc(r.name)}</option>`).join('')}</select></td></tr>`).join('')}</tbody></table></div>`;
  }
  return '';
});
EXT.segSections.push((sid, h) => {
  const p = protOf(h, sid), d = (bundles(routes(h))[sid] || {}).d;
  return `<div class="field"><label>Protection</label><select data-pc="prot" data-sid="${sid}"><option value="">none</option>${Object.entries(LIB.protections).map(([id, x]) => `<option value="${id}" ${p && p.kind === id ? 'selected' : ''}>${esc(x.name)}${x.sizes ? ' ' + protSize(id, d) + ' mm' : ''}</option>`).join('')}</select></div>
    ${p && LIB.protections[p.kind].sizes ? `<div class="field"><label></label><span class="dim">Size from the bundle: Ø ${d || '-'} mm × ${LIB.protections[p.kind].margin} → ${protSize(p.kind, d)} mm</span></div>` : ''}`;
});
// ---- the checklist, the step bar, the tool bar, the bill of materials
EXT.checks.push((h, p, ck) => {
  const oc = openChoices(h), groups = choiceGroups(h), open = openCount(oc);
  if (!connectorsOf(h).length && !ringEnds(h).length) return '';
  const pl = (n, w) => n ? n + ' ' + w + (n > 1 ? 's' : '') : '';
  const what = [pl(oc.housing.length, 'housing'), pl(oc.term.length, 'terminal'), pl(oc.seal.length, 'seal'), pl(oc.ring.length, 'ring terminal')].filter(Boolean).join(', ');
  let x = '';
  if (oc.auto) x += `<button class="btn primary" data-act="autoFill"><span class="ms">auto_fix</span>Auto-fill (${oc.auto} where one part fits)</button>`;
  groups.forEach((g, gi) => { x += `<div class="cgroup"><span class="dim">${g.items.length} × ${g.csa} mm² ${({ term: 'terminal', seal: 'seal', ring: 'ring terminal' })[g.kind]}${g.items.length > 1 ? 's' : ''}, one of:</span> ${g.opts.map(o => `<button class="btn" data-act="pickGroup" data-g="${gi}" data-id="${o.id}">${esc(o.short || o.name.replace('Ring terminal ', ''))}</button>`).join('')}</div>`; });
  const line = open ? ck('todo', 'radio_button_unchecked', `<b>Parts</b>: ${what} to choose`, x) : ck('ok', 'check_circle', 'Housings, terminals, seals, plugs and ring terminals chosen');
  const bad = oc.bad.length ? ck('err', 'error', `<b>${oc.bad.length}</b> chosen part${oc.bad.length > 1 ? 's' : ''} no longer fit${oc.bad.length > 1 ? ' their wires' : 's its wire'}: ${oc.bad.map(b => esc(b.k) + ' cavity ' + b.r.pin + ' (wire ' + esc(b.r.w.num) + ', ' + b.r.w.csa + ' mm²)').join(', ')}`, `<button class="btn primary" data-act="rechoose">Choose them again</button>`) : '';
  const segs = Object.keys(topo(h).segs), prot = segs.filter(s => protOf(h, s)).length;
  const nocav = oc.nocav.map(n => ck('err', 'error', `<b>${esc(n.k)}</b>: wire ${esc(n.w.num)} is on pin ${esc(n.pin)}, the ${esc(LIB.housings[chartOf(n.k).housing].name)} has ${n.cav} cavities`, '<span class="dim">The device\'s connector and its housing do not match: change the part on the schematic, or the housing.</span>')).join('');
  const nofit = oc.nofit.length ? ck('err', 'error', `<b>${oc.nofit.length}</b> wire${oc.nofit.length > 1 ? 's' : ''} no part fits`, oc.nofit.map(n => n.r ? `<span class="dim">${esc(n.k)} cavity ${n.r.pin}: wire ${esc(n.r.w.num)} is ${n.r.w.csa} mm², no ${n.what} of ${esc(LIB.housings[chartOf(n.k).housing].name)} takes it - a larger cavity, or a smaller wire</span> <button class="btn" data-act="openSchematic" data-page="${schPageOf([], [n.r.w.num])}" data-nums="${esc(n.r.w.num)}" data-tags="">Show wire ${esc(n.r.w.num)} on the schematic</button>` : `<span class="dim">wire ${esc(n.e.w.num)} ${n.e.w.csa} mm² on ${esc(label(n.e.item))} (${n.e.stud}): no ring terminal for it</span>`).join('<br>')) : '';
  return line + bad + nocav + nofit + (segs.length ? ck(prot === segs.length ? 'ok' : '', prot === segs.length ? 'check_circle' : 'texture', `<b>${prot}</b> / ${segs.length} bundles protected`, prot < segs.length ? `<button class="btn" data-act="protectAll">Protect the rest: conduit by Ø</button>` : '') : '');
});
EXT.steps.push(h => { if (!connectorsOf(h).length) return []; const oc = openChoices(h), n = openCount(oc); return [[oc.nofit.length ? 'err' : n ? 'todo' : 'done', 'To choose', oc.nofit.length ? n + ' · ' + oc.nofit.length + ' no fit' : n]]; });
EXT.toolbar.push(h => `<button class="tb" data-act="autoFill" title="Choose every part where exactly one fits: housings, terminals, seals, ring terminals; plugs and locks follow (A)" ${openChoices(h).auto ? '' : 'disabled'}><span class="ms">auto_fix</span>Auto-fill</button>`);
EXT.keys.a = () => ACT.autoFill();
// the bill of materials of a harness: { rows: [{ group, name, n, unit }], wires: { count, cut, cu } } - for the page and the sheet
function harnessBom(h) {
  const rows = {}, add = (group, name, n, unit) => { const key = group + '|' + name; rows[key] = rows[key] || { group, name, n: 0, unit: unit || 'pc' }; rows[key].n += n; };
  for (const k of connectorsOf(h)) { const c = chartOf(k), H = c.housing && LIB.housings[c.housing]; if (!H) continue; add('Housings', H.name, 1); if (H.lock) add('Housings', H.lock, 1);
    for (const r of chartRows(h, k)) { if (r.term) add('Terminals', termById(r.term).name, 1); if (r.seal) add('Seals', sealById(r.seal).name, 1); if (r.plug) add('Cavity plugs', H.plug, 1); } }
  for (const e of ringEnds(h)) if (S.rings && S.rings[e.key]) add('Ring terminals', ringById(S.rings[e.key]).name, 1);
  const b = bundles(routes(h));
  for (const [sid, s] of Object.entries(topo(h).segs)) { const p = protOf(h, sid); if (!p) continue; const d = (b[sid] || {}).d || 3;
    if (p.kind === 'tape') add('Protections', LIB.protections.tape.name, Math.PI * d * s.len / (19 * 0.5) / 1000, 'm');
    else add('Protections', LIB.protections[p.kind].name + ' ' + protSize(p.kind, d) + ' mm', s.len / 1000, 'm'); }
  for (const f of Object.values((S.fix || {})[h] || {})) add('Fixings', LIB.fixings[f].name, 1);
  const rs = routes(h).filter(r => r.cut), order = ['Housings', 'Terminals', 'Seals', 'Cavity plugs', 'Ring terminals', 'Protections', 'Fixings'];
  return { rows: Object.values(rows).sort((a, b2) => order.indexOf(a.group) - order.indexOf(b2.group)), wires: { count: rs.length, cut: rs.reduce((n, r) => n + r.cut, 0), cu: rs.reduce((n, r) => n + r.w.csa * r.cut * 0.00896, 0) } };
}
EXT.harnessSections.push(h => {
  const bom = harnessBom(h), list = bom.rows;
  return `<div class="rsec"><span class="ms">inventory_2</span>Bill of materials</div><div style="padding:0 8px"><table class="wt bom"><tbody>
    ${list.length ? list.map((r, i) => `${i === 0 || list[i - 1].group !== r.group ? `<tr class="g"><td colspan="2">${esc(r.group)}</td></tr>` : ''}<tr><td>${esc(r.name)}</td><td class="mono">${r.unit === 'm' ? r.n.toFixed(2) + ' m' : r.n}</td></tr>`).join('') : '<tr><td class="dim" colspan="2">No part chosen yet: Auto-fill (A)</td></tr>'}
    <tr class="g"><td colspan="2">Wires</td></tr><tr><td>${bom.wires.count} wires, cut length</td><td class="mono">${(bom.wires.cut / 1000).toFixed(2)} m</td></tr><tr><td>Copper, about</td><td class="mono">${(bom.wires.cu / 1000).toFixed(2)} kg</td></tr></tbody></table></div>`;
});
// ---- commands
Object.assign(ACT, {
  autoFill: () => { const h = curH(); if (!h) return; const r = autoFill(h); if (!r) { toast('No open choice has exactly one fitting part: choose in the checklist or the chart'); return; } render(); toast(`${r.set} part${r.set === 1 ? '' : 's'} chosen where exactly one fits${r.left ? '; ' + r.left + ' left with a choice (checklist)' : ''}${r.nofit ? '; ' + r.nofit + ' where none fits' : ''}`, true); },
  pickGroup: el => { const h = curH(), g = choiceGroups(h)[+el.dataset.g], id = el.dataset.id; if (!g) return;
    cmd(`${g.items.length} × ${g.csa} mm²: ${(g.opts.find(o => o.id === id) || {}).name}`, () => { PS(); for (const it of g.items) { if (g.kind === 'ring') S.rings[it.key] = id; else { const c = S.chart[it.k] = S.chart[it.k] || {}; c.cav = c.cav || {}; const cv = c.cav[it.pin] = c.cav[it.pin] || {}; cv[g.kind] = id; } } });
    render(); toast(`${g.items.length} chosen in one step`, true); },
  rechoose: () => { const h = curH(), bad = openChoices(h).bad; cmd(`Choose again ${bad.length} part${bad.length > 1 ? 's' : ''} of ${htag(h)}`, () => { for (const { k, r } of bad) { const cv = S.chart[k].cav[r.pin]; if (r.termBad) delete cv.term; if (r.sealBad) delete cv.seal; } }); const res = autoFill(h); render(); toast(`The parts that no longer fit are cleared${res ? '; ' + res.set + ' chosen again where one fits' : ''}`, true); },
  protectAll: () => { const h = curH(); if (!h) return; const segs = Object.keys(topo(h).segs).filter(s => !protOf(h, s)); if (!segs.length) { toast('Every bundle has a protection'); return; }
    cmd(`Conduit on ${segs.length} bundles of ${htag(h)}`, () => { PS(); S.prot[h] = S.prot[h] || {}; for (const s of segs) S.prot[h][s] = { kind: 'conduit' }; }); render(); toast(`Corrugated conduit on ${segs.length} bundles, each sized from its bundle`, true); },
});
document.addEventListener('change', e => {
  const t = e.target, pc = t.dataset && t.dataset.pc, h = curH(); if (!pc || !h) return;
  const v = t.value || null;
  if (pc === 'housing') cmd(`Housing of ${t.dataset.k}`, () => { PS(); const c = S.chart[t.dataset.k] = S.chart[t.dataset.k] || {}; c.cav = c.cav || {}; c.housing = v; });
  else if (pc === 'term' || pc === 'seal') cmd(`${pc === 'term' ? 'Terminal' : 'Seal'} of ${t.dataset.k} cavity ${t.dataset.pin}`, () => { PS(); const c = S.chart[t.dataset.k] = S.chart[t.dataset.k] || {}; c.cav = c.cav || {}; const cv = c.cav[t.dataset.pin] = c.cav[t.dataset.pin] || {}; cv[pc] = v; });
  else if (pc === 'ring') cmd('Ring terminal', () => { PS(); if (v) S.rings[t.dataset.key] = v; else delete S.rings[t.dataset.key]; });
  else if (pc === 'prot') cmd('Protection of a bundle', () => { PS(); S.prot[h] = S.prot[h] || {}; if (v) S.prot[h][t.dataset.sid] = { kind: v }; else delete S.prot[h][t.dataset.sid]; });
  render();
});
