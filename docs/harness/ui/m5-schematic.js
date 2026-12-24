// dcad harness mockup - the schematic side (a first look at M5): the four pages of machine-24v, each wire coloured by the
// harness it is in, and for any wire the way it goes through the harnesses (its pieces, the inline connectors between them,
// the cut lengths). Same model as M1 / M3: assigning a connector here is the same command as in the Assignment table.
'use strict';
const SV = { page: 0, colour: true };
const PIN_STEP = 6, BOX_W = 30;

// a symbol is drawn as a box with the pins wired on this page; a pin sits on the side facing its far end
function pageLayout(pi) {
  const pg = SCHEMATIC[pi];
  const pos = e => e[0] === 'off' ? { x: e[1], y: e[2] } : { x: pg.symbols[e[0]][2], y: pg.symbols[e[0]][3] };
  const pins = pg.symbols.map(() => ({ L: [], R: [] }));
  pg.wires.forEach(w => [[w[1], w[2]], [w[2], w[1]]].forEach(([e, o]) => {
    if (e[0] === 'off') return; const me = pos(e), far = pos(o), side = far.x >= me.x ? 'R' : 'L';
    const key = e[1] + '.' + e[2]; const list = pins[e[0]][side];
    if (!list.some(p => p.key === key)) list.push({ key, oy: far.y });
  }));
  const boxes = pg.symbols.map((s, i) => {
    const n = Math.max(pins[i].L.length, pins[i].R.length, 1), h = Math.max(16, n * PIN_STEP + 6);
    for (const side of ['L', 'R']) pins[i][side].sort((a, b) => a.oy - b.oy);
    const b = { i, tag: s[0], fn: s[1], x: s[2] - BOX_W / 2, y: s[3] - h / 2, w: BOX_W, h, pins: {} };
    for (const side of ['L', 'R']) {
      const list = pins[i][side], top = b.y + (h - (list.length - 1) * PIN_STEP) / 2;
      list.forEach((p, k) => { b.pins[p.key] = { x: side === 'L' ? b.x : b.x + BOX_W, y: top + k * PIN_STEP, side, label: p.key }; });
    }
    return b;
  });
  const endPoint = e => e[0] === 'off' ? { x: e[1], y: e[2], side: e[1] > 210 ? 'L' : 'R', off: true } : boxes[e[0]].pins[e[1] + '.' + e[2]];
  return { pg, boxes, endPoint };
}
// the wire's pieces in order from its first end, through each inline or bulkhead connector (derived-data §5)
function chainOf(num) {
  const ps = S.wires.filter(w => w.num === num); if (!ps.length) return [];
  const inl = p => { const d = dev(p.dev); return !!(d && d.inline && (p.port === d.inline.M || p.port === d.inline.F)); };
  let cur = ps.find(w => !inl(w.a) || !inl(w.b)) || ps[0], from = inl(cur.a) ? cur.b : cur.a;
  const out = [], seen = new Set();
  while (cur && !seen.has(cur.id)) {
    seen.add(cur.id); const to = cur.a === from ? cur.b : cur.a; out.push({ w: cur, from, to });
    if (!inl(to)) break; const d = dev(to.dev), other = to.port === d.inline.M ? d.inline.F : d.inline.M;
    const next = ps.find(x => !seen.has(x.id) && [x.a, x.b].some(e => e.dev === to.dev && e.port === other && e.pin === to.pin));
    if (!next) break; from = next.a.dev === to.dev && next.a.port === other ? next.a : next.b; cur = next;
  }
  return out;
}
function cutOf(w) { const h = wireHarness(w).h; if (!h || !harness(h).topology) return null; const r = routes(h).find(x => x.w.id === w.id); return r && r.path ? r : null; }
function wireStory(num) {
  const ch = chainOf(num); if (!ch.length) return '';
  const end = p => { const d = dev(p.dev); const inl = d.inline && (p.port === d.inline.M || p.port === d.inline.F);
    return `<div class="send ${inl ? 'inl' : ''}"><span class="ms">${inl ? 'settings_input_component' : 'memory'}</span><span><b class="mono">${esc(p.dev)}</b> <span class="mono">${esc(p.port)} · ${inl ? 'cavity ' : 'pin '}${esc(p.pin)}</span><br><span class="dim">${esc(d.desc)}</span></span></div>`; };
  let html = `<div class="story">${end(ch[0].from)}`;
  ch.forEach((c, i) => {
    const r = wireHarness(c.w), cut = cutOf(c.w), topo = r.h && harness(r.h).topology;
    html += `<div class="spiece" style="border-color:${r.h ? harness(r.h).color : r.src === 'cross' ? '#c8372d' : '#9aa5b1'}"><div>${r.h ? hchip(r.h) + ' <b class="mono">' + esc(htag(r.h) + '-' + c.w.num) + '</b>' : r.src === 'cross' ? '<span class="pill cross">between ' + r.cross.map(htag).join(' / ') + '</span>' : '<span class="pill none">in no harness</span>'}</div>
      <div class="dim">${esc(c.w.color)} · ${c.w.csa} mm²${cut ? ' · cut <b>' + cut.cut + ' mm</b>' : topo ? ' · no path on its drawing yet' : ''}</div>
      ${topo ? `<button class="link" data-act="showOnDrawing" data-id="${c.w.id}">show on the ${esc(htag(r.h))} drawing</button>` : ''}</div>`;
    if (i < ch.length - 1) { const d = dev(c.to.dev); html += end(c.to) + `<div class="dim smate">mates with ${esc(c.to.dev)}.${esc(c.to.port === d.inline.M ? d.inline.F : d.inline.M)}</div>` + end(ch[i + 1].from); }
  });
  return html + end(ch[ch.length - 1].to) + '</div>';
}

// ---- view
function schRibbon() {
  $('#ribbon').innerHTML = `<div class="rgroup"><div class="items"><button class="big ${SV.colour ? 'on' : ''}" data-act="schColour"><span class="ms">palette</span>Colour by harness</button></div><div class="cap">View</div></div>
    <div class="rgroup"><div class="items"><div class="col"><span class="small">Click a <b>device</b>: give its connectors a harness (Properties).</span><span class="small">Click a <b>wire</b>: see the harnesses it goes through.</span></div></div><div class="cap">Harness</div></div>`;
}
function schNav() {
  let html = `<div class="grp">Pages</div>` + SCHEMATIC.map((p, i) => `<div class="nrow ${SV.page === i ? 'sel' : ''}" data-act="schPage" data-id="${i}"><span class="ms" style="font-size:15px;color:var(--ink3)">description</span><span class="tag">${p.n}</span><span class="desc">${esc(p.title)}</span></div>`).join('');
  html += `<div class="grp">Wire colours</div>` + S.harnesses.map(h => `<div class="nrow">${swatch(h.id)}<span class="tag">${esc(h.tag)}</span><span class="desc">${esc(h.name)}</span></div>`).join('')
    + `<div class="nrow"><span class="lg cross"></span><span class="desc">Between two harnesses</span></div><div class="nrow"><span class="lg none"></span><span class="desc">In no harness</span></div>`
    + (S.harnesses.length ? '' : `<div class="navempty">No harness yet: every wire is grey. Make them in the Harness workspace.</div>`);
  $('#nav').innerHTML = html;
}
function schDoc() {
  const lay = pageLayout(SV.page), pg = lay.pg;
  $('#dtabs').innerHTML = SCHEMATIC.map((p, i) => `<div class="dtab ${SV.page === i ? 'on' : ''}" data-act="schPage" data-id="${i}"><span class="ms">description</span>${p.n} ${esc(p.title)}</div>`).join('');
  const selNums = new Set(V.sel.kind === 'wire' ? V.sel.ids.map(id => (S.wires.find(w => w.id === id) || {}).num) : []);
  const selDev = V.sel.kind === 'device' ? V.sel.ids[0] : V.sel.kind === 'end' ? V.sel.ids[0].split('.')[0] : null;
  const col = w => { const r = wireHarness(w); return !SV.colour ? '#3b4654' : r.h ? harness(r.h).color : r.src === 'cross' ? '#c8372d' : '#9aa5b1'; };
  const dash = w => { const r = wireHarness(w); return SV.colour && !r.h ? (r.src === 'cross' ? '2.2 1.2' : '1.2 1.2') : 'none'; };
  const line = (pts, w) => `<polyline points="${pts.map(p => p.x + ',' + p.y).join(' ')}" class="sw" stroke="${col(w)}" stroke-dasharray="${dash(w)}"/>`;
  let wires = '', marks = '', hits = '';
  for (const [num, a, b] of pg.wires) {
    const A = lay.endPoint(a), B = lay.endPoint(b); if (!A || !B) continue;
    const a1 = { x: A.x + (A.side === 'R' ? 4 : -4), y: A.y }, b1 = { x: B.x + (B.side === 'R' ? 4 : -4), y: B.y }, mx = Math.round((a1.x + b1.x) / 2 * 2) / 2;
    const pts = [A, a1, { x: mx, y: a1.y }, { x: mx, y: b1.y }, b1, B];
    const ch = chainOf(num); if (!ch.length) continue;
    const tagOf = e => e[0] === 'off' ? null : pg.symbols[e[0]][0];
    const touches = (c, t) => c.from.dev === t || c.to.dev === t;
    const first = ch.find(c => touches(c, tagOf(a))) || ch[0], last = ch.find(c => touches(c, tagOf(b))) || ch[ch.length - 1];
    if (selNums.has(num)) wires += `<polyline points="${pts.map(p => p.x + ',' + p.y).join(' ')}" class="swsel"/>`;
    if (first !== last) { // pieces in two harnesses: each half in its colour, the inline connector drawn between them
      const half = Math.round((a1.y + b1.y) / 2 * 2) / 2, M = { x: mx, y: half };
      wires += line([A, a1, { x: mx, y: a1.y }, M], first.w) + line([M, { x: mx, y: b1.y }, b1, B], last.w);
      marks += `<g class="inlmark" transform="translate(${mx},${half})"><rect x="-2.2" y="-2" width="4.4" height="4" rx=".6"/><line x1="-2.2" y1="0" x2="2.2" y2="0"/><text x="3" y="1">${esc(first.to.dev)}</text></g>`;
    } else wires += line(pts, first.w);
    marks += `<text class="wnum" x="${(a1.x + mx) / 2}" y="${a1.y - 0.8}" text-anchor="middle">${esc(num)}</text>`;
    hits += `<polyline points="${pts.map(p => p.x + ',' + p.y).join(' ')}" class="swhit" data-num="${esc(num)}"><title>Wire ${esc(num)} · ${ch.map(c => { const r = wireHarness(c.w); return r.h ? htag(r.h) + '-' + c.w.num : r.src === 'cross' ? 'between ' + r.cross.map(htag).join('/') : 'no harness'; }).join(' → ')}</title></polyline>`;
    for (const [e, p] of [[a, A], [b, B]]) if (e[0] === 'off') {
      const other = SCHEMATIC.findIndex((q, qi) => qi !== SV.page && q.wires.some(x => x[0] === num)), s = p.side === 'L' ? 1 : -1;
      marks += `<g class="offp"><path d="M${p.x},${p.y - 1.6} l${3 * s},1.6 l${-3 * s},1.6 z"/>${other >= 0 ? `<text x="${p.x + 4 * s}" y="${p.y + 1}" text-anchor="${s > 0 ? 'start' : 'end'}" data-act="schPage" data-id="${other}">/${SCHEMATIC[other].n}</text>` : ''}</g>`;
    }
  }
  const boxes = lay.boxes.map(b => { const d = dev(b.tag) || { desc: '' }, isSel = selDev === b.tag;
    const pinMarks = Object.values(b.pins).map(p => { const port = p.label.split('.')[0], k = endKey(b.tag, port), conn = takesHarness(k), hh = conn ? endHarness(k).h : null;
      return `<text class="pinl" x="${p.side === 'L' ? p.x + 1.2 : p.x - 1.2}" y="${p.y + 0.8}" text-anchor="${p.side === 'L' ? 'start' : 'end'}">${esc(p.label)}</text>`
        + (conn && SV.colour ? `<rect x="${p.x - 1}" y="${p.y - 1}" width="2" height="2" fill="${hh ? harness(hh).color : '#fff'}" stroke="#5b6573" stroke-width=".25"><title>${esc(k)} · ${hh ? htag(hh) : 'no harness'}</title></rect>` : `<circle cx="${p.x}" cy="${p.y}" r=".6" fill="#3b4654"/>`); }).join('');
    return `<g class="sbox ${isSel ? 'sel' : ''}" data-dev="${esc(b.tag)}"><rect x="${b.x}" y="${b.y}" width="${b.w}" height="${b.h}" rx="1"/>
      <text class="stag" x="${b.x}" y="${b.y - 1.4}">${esc(b.tag)}</text><text class="sfn" x="${b.x + b.w / 2}" y="${b.y + b.h + 3}" text-anchor="middle">${esc(b.fn === 'symbol' ? (d.desc || '').slice(0, 24) : b.fn)}</text>${pinMarks}</g>`; }).join('');
  // the page is shown zoomed to what is drawn on it
  const xs = [], ys = []; lay.boxes.forEach(b => { xs.push(b.x - 8, b.x + b.w + 8); ys.push(b.y - 8, b.y + b.h + 8); });
  pg.wires.forEach(w => [w[1], w[2]].forEach(e => { if (e[0] === 'off') { xs.push(e[1] - 10, e[1] + 10); ys.push(e[2]); } }));
  const vb = [Math.min(...xs) - 6, Math.min(...ys) - 6]; vb.push(Math.max(...xs) - vb[0] + 6, Math.max(...ys) - vb[1] + 6);
  $('#docbody').innerHTML = `<div class="schpage"><svg id="ssvg" viewBox="${vb.join(' ')}"><rect x="0" y="0" width="420" height="297" class="sheet"/><rect x="10" y="10" width="400" height="277" class="frame"/>
    <g class="tb"><rect x="300" y="267" width="110" height="20"/><text x="304" y="275" class="tbt">${esc(pg.title)}</text><text x="304" y="283" class="tbs">machine-24v · page ${pg.n} / ${SCHEMATIC.length}</text></g>
    ${wires}${boxes}${marks}${hits}</svg>
    <div class="schhint">Simplified: each symbol is a box with the pins wired on this page, where the real page has it. A wire's colour is its harness; one drawn in two colours goes through an inline connector (<b>▭</b>). The small square on a pin is the harness of that connector. Hover a wire, click it or a device.</div></div>`;
}
function schProps() {
  let html = '';
  if (V.sel.kind === 'wire') {
    const w = S.wires.find(x => x.id === V.sel.ids[0]);
    if (w) { const ch = chainOf(w.num), r = wireHarness(ch[0].w);
      html = `<h3><span class="ms">timeline</span>Wire ${esc(w.num)}</h3>${field('Signal', `<span class="mono">${esc(w.signal || '-')}</span>`)}${field('From', `<span class="mono">${esc(pinText(ch[0].from))}</span>`)}${field('To', `<span class="mono">${esc(pinText(ch[ch.length - 1].to))}</span>`)}
        <div class="psec">Its way through the harnesses · ${ch.length} piece${ch.length > 1 ? 's' : ''}</div>${wireStory(w.num)}
        ${ch.length === 1 && r.src === 'cross' ? `<div class="warnline">Its two ends are in ${r.cross.map(htag).join(' and ')}: it needs an inline connector between them, or to be put in one of them.</div><button class="btn primary" data-act="insertInline" data-pair="${r.cross.join(',')}" style="margin-top:6px"><span class="ms">settings_input_component</span>Insert inline connector…</button>` : ''}
        ${ch.length === 1 && !r.h && r.src !== 'cross' ? `<div class="warnline">In no harness: ${esc(r.why)}</div>` : ''}`; }
  } else if (V.sel.kind === 'device') {
    const d = dev(V.sel.ids[0]);
    if (d) { const conns = Object.keys(d.ports).filter(p => d.ports[p] === 'connector'), ws = S.wires.filter(w => w.a.dev === d.tag || w.b.dev === d.tag);
      html = `<h3><span class="ms">memory</span>${esc(d.tag)}</h3>${field('Description', esc(d.desc))}${field('Location', esc(locName(locationOf(d.tag) || '-')) + (d.cabinet ? ' <span class="dim">(in ' + d.cabinet + ')</span>' : ''))}
        ${conns.length ? `<div class="psec">Connectors · the harness that plugs onto them</div>${conns.map(p => { const k = endKey(d.tag, p); return field(esc(k), harnessSelect(endHarness(k), `data-act="cellHarness" data-id="${k}"`), esc(endHarness(k).why)); }).join('')}`
          : `<div class="psec">Ports</div><div class="dim">${Object.keys(d.ports).map(p => esc(p) + ' ' + KIND_TEXT[d.ports[p]]).join(', ')}: ring terminals, blades or screw terminals - no housing, so no harness of their own; their wires decide.</div>`}
        <div class="psec">Wires · ${ws.length}</div><ul class="plist">${ws.map(w => { const far = w.a.dev === d.tag ? w.b : w.a, r = wireHarness(w);
          return `<li><span class="mono link" data-act="schWire" data-id="${w.id}">${esc(w.num)}</span><span class="mono dim">→ ${esc(pinText(far))}</span>${r.h ? hchip(r.h) : r.src === 'cross' ? '<span class="pill cross">between</span>' : '<span class="pill none">none</span>'}</li>`; }).join('')}</ul>`; }
  }
  $('#props').innerHTML = `<div class="props">${html || '<div class="empty">Click a wire to see the harnesses it goes through, or a device to give its connectors a harness.</div>'}</div>`;
}
function renderSchematic() { schRibbon(); schNav(); schDoc(); schProps(); status(); }

Object.assign(ACT, {
  ws: el => { if (el.dataset.id === 'library') { toast('Library is not in this mockup'); return; } V.ws = el.dataset.id;
    if (V.ws === 'schematic' && V.sel.kind === 'wire') { const w = S.wires.find(x => x.id === V.sel.ids[0]); const pi = w ? SCHEMATIC.findIndex(p => p.wires.some(x => x[0] === w.num)) : -1; if (pi >= 0) SV.page = pi; }
    render(); },
  schPage: el => { SV.page = +el.dataset.id; render(); },
  schColour: () => { SV.colour = !SV.colour; render(); },
  schWire: el => { V.sel = { kind: 'wire', ids: [el.dataset.id] }; const w = S.wires.find(x => x.id === el.dataset.id); const pi = SCHEMATIC.findIndex(p => p.wires.some(x => x[0] === w.num)); if (pi >= 0 && !SCHEMATIC[SV.page].wires.some(x => x[0] === w.num)) SV.page = pi; render(); },
  showOnDrawing: el => { const w = S.wires.find(x => x.id === el.dataset.id), h = wireHarness(w).h, first = !T.view[h]; V.ws = 'harness'; V.doc = 'topo:' + h; T.hi = w.id; V.sel = { kind: 'wire', ids: [w.id] }; render(); if (first) { fit(h); render(); } },
  showOnSchematic: el => { const w = S.wires.find(x => x.id === el.dataset.id); const pi = SCHEMATIC.findIndex(p => p.wires.some(x => x[0] === w.num)); V.ws = 'schematic'; if (pi >= 0) SV.page = pi; V.sel = { kind: 'wire', ids: [w.id] }; render(); },
});
document.addEventListener('click', e => {
  if (V.ws !== 'schematic' || !e.target.closest || !e.target.closest('#ssvg') || e.target.closest('[data-act]')) return;
  const hit = e.target.closest('[data-num]'), box = e.target.closest('[data-dev]');
  if (hit) { const ch = chainOf(hit.dataset.num); V.sel = ch.length ? { kind: 'wire', ids: [ch[0].w.id] } : { kind: null, ids: [] }; }
  else if (box) V.sel = { kind: 'device', ids: [box.dataset.dev] };
  else V.sel = { kind: null, ids: [] };
  render();
});
