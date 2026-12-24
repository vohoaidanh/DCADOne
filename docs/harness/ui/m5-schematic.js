// dcad harness mockup - the schematic side (a first look at M5): the pages of the mockup machine (m0-schematic.js), each
// wire coloured by the harness it is in, and for any wire the way it goes through the harnesses (its pieces, the connectors
// between them, the cut lengths). Same model as M1 / M3: assigning a connector here is the same command as in the Assignment table.
'use strict';
const SV = { page: 0, colour: true };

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
  const pg = SCHEMATIC[SV.page];
  $('#dtabs').innerHTML = SCHEMATIC.map((p, i) => `<div class="dtab ${SV.page === i ? 'on' : ''}" data-act="schPage" data-id="${i}"><span class="ms">description</span>${p.n} ${esc(p.title)}</div>`).join('');
  const hiNums = new Set(V.sel.kind === 'wire' ? V.sel.ids.map(id => (S.wires.find(w => w.id === id) || {}).num) : []);
  const selDev = V.sel.kind === 'device' ? V.sel.ids[0] : V.sel.kind === 'end' ? V.sel.ids[0].split('.')[0] : null;
  const svg = schematicSvg(pg, { colour: SV.colour, hiNums, hiDevs: new Set(selDev ? [selDev] : []), pinHarness: k => endHarness(k).h,
    zoneHarnesses: z => { const h = z.cabinet ? cabinetHarness(z.cabinet) : locDefault(z.loc); return h ? [h] : []; } });
  $('#docbody').innerHTML = `<div class="schpage"><svg id="ssvg" viewBox="20 20 400 272">${svg}</svg>
    <div class="schhint"><b>How to read it:</b> each framed area is a place on the machine; the thick box is the main box A30. A wire that leaves the box goes through the wall connector <b>X10</b> (inside half IN, outside half OUT) or through a <b>gland</b>. With <b>Colour by harness</b>, each wire is drawn in the colour of the harness it is in, and each place shows its harness. Hover or click a wire or a device.</div></div>`;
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
