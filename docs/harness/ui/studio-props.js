// Harness Studio feature S13: the right panel in tabs (owner 2026-12-25: hard to tell what is to fill in from what is only
// shown). One kind of work at a time, what is missing always on top. A part: Parts (housing, terminals, seals), Wires (its
// wires, where its signals branch), More (distances, cable, schematic). A bundle: one page. Nothing chosen: the harness - To do,
// Info, Materials. Sections come from the lists of the page (EXT) and say their tab with inTab; an add-on does the same.
'use strict';
function tabbed(kind, tabs) { // tabs: [{ id, title, n, html }]; an empty one is not shown
  const list = tabs.filter(t => t.html), now = list.find(t => t.id === ST.tabs[kind]) || list[0]; if (!now) return '';
  return `<div class="ptabs">${list.map(t => `<button class="${t === now ? 'on' : ''}" data-act="ptab" data-kind="${kind}" data-id="${t.id}">${t.title}${t.n ? ` <i class="${t.cls || ''}">${t.n}</i>` : ''}</button>`).join('')}</div><div class="pbody">${now.html}</div>`;
}
const need = (todo, err) => err.length ? `<div class="need err"><span class="ms">error</span>${esc(err.join(' · '))}</div>` : todo.length ? `<div class="need"><span class="ms">radio_button_unchecked</span>Still to do: ${esc(todo.join(' · '))}</div>` : ''; // nothing missing: nothing said
// what one part still needs, from the same data as the checklist
function itemNeeds(h, k) {
  const oc = openChoices(h), c = (list, f) => list.filter(f).length, todo = [], err = []; let count = 0; const pl = (n, w) => { count += n; if (n) todo.push(`${n} ${w}${n > 1 ? 's' : ''}`); };
  if (oc.housing.includes(k)) { todo.push('housing'); count++; } pl(c(oc.term, x => x.k === k), 'terminal'); pl(c(oc.seal, x => x.k === k), 'seal'); pl(c(oc.ring, e => e.item === k), 'ring terminal');
  for (const x of oc.nofit) if (x.k === k) err.push(`no ${x.what} fits wire ${x.r.w.num}`); else if (x.e && x.e.item === k) err.push(`no ring terminal fits wire ${x.e.w.num}`);
  for (const x of oc.bad) if (x.k === k) err.push(`cavity ${x.r.pin}: the part no longer fits`); for (const x of oc.nocav) if (x.k === k) err.push(`no cavity ${x.pin}`);
  return { todo, err, n: count + err.length };
}
const sections = (list, tab, ...a) => list.filter(f => (f.tab || 'more') === tab).map(f => f(...a)).join('');
// the one thing to do next, with the button that does it (owner 2026-12-25: fewer signs, not more)
function nextStep(h, p) {
  const oc = openChoices(h), n = openCount(oc), b = (act, icon, text, data) => `<button class="nextb" data-act="${act}" ${data || ''}><span class="ms">${icon}</span>${text}</button>`, first = oc.housing[0] || (oc.term[0] || oc.seal[0] || {}).k || (oc.ring[0] || {}).item, s = q => q > 1 ? 's' : '';
  const next = !p.placed ? '' : p.fr.length ? b('addAllWired', 'add', `Add the ${p.fr.length} part${s(p.fr.length)} wired to it`) : p.toType ? b('lengths', 'straighten', `Type ${p.toType} length${s(p.toType)}`) : oc.auto ? b('autoFill', 'auto_fix', `Fill in ${oc.auto} part${s(oc.auto)}`) : n ? b('cardOpen', 'tune', `Choose ${n} part${s(n)}`, `data-id="${esc(first)}"`) : sheetReadiness(h).length ? b('showTodo', 'error', 'See what does not fit') : b('openSheet', 'print', 'Ready: print its sheet');
  return next ? `<span class="dim">Next:</span>${next}` : '';
}
ACT.showTodo = () => { ST.sel = null; ST.tabs.harness = 'todo'; render(); };
function harnessPanel(x) {
  const h = x.id, p = progress(h), lines = [], s = n => n > 1 ? 's' : '';
  const ck = (cls, icon, text, x2) => { lines.push({ cls, html: `<div class="check ${cls}"><span class="ms">${icon}</span><div>${text}</div>${x2 ? `<div class="x">${x2}</div>` : ''}</div>`, text }); return ''; };
  ck(p.placed ? 'ok' : 'todo', p.placed ? 'check_circle' : 'radio_button_unchecked', `<b>${p.placed}</b> parts on the drawing`);
  ck(p.fr.length ? 'todo' : 'ok', 'radio_button_unchecked', p.fr.length ? `<b>${p.fr.length}</b> wired part${s(p.fr.length)} not on it` : 'Every part wired to it is on it', p.fr.length ? p.fr.map(k => `<span class="chip">${esc(label(k))}</span>`).join('') + `<button class="btn primary" data-act="addAllWired">Add all</button>` : '');
  if (p.segs) ck(p.toType ? 'todo' : 'ok', 'radio_button_unchecked', p.toType ? `<b>${p.toType}</b> length${s(p.toType)} to type` : 'Every length typed', p.toType ? `<button class="btn" data-act="lengths"><span class="ms">straighten</span>Type them (L)</button>` : '');
  const done = p.rs.length && p.routed === p.rs.length; ck(done ? 'ok' : 'todo', 'radio_button_unchecked', `<b>${p.routed}</b> / ${p.rs.length} wires routed`, p.outside.length ? p.outside.slice(0, 6).map(r => `<span class="dim">${esc(r.w.num)}: ${esc(r.why)}</span>`).join('<br>') : '');
  if (p.pieces > 1) ck('warn', 'call_split', `<b>${p.pieces}</b> separate pieces on the drawing`, '<span class="dim">Join them with a bundle (B), or take the odd part off: a harness is one piece the shop builds.</span>');
  if (p.cross.length) ck('err', 'error', `<b>${p.cross.length}</b> wire${s(p.cross.length)} between ${esc(x.tag)} and another harness`, p.cross.map(w => `<span class="dim">${esc(w.num)}: ${esc(pinText(w.a))} → ${esc(pinText(w.b))}</span>`).join('<br>'));
  EXT.checks.forEach(f => f(h, p, ck));
  const rank = { err: 0, todo: 1, warn: 2, '': 3 }, open = lines.filter(l => l.cls !== 'ok').sort((a, b) => rank[a.cls] - rank[b.cls]), ok = lines.filter(l => l.cls === 'ok'), errs = open.filter(l => l.cls === 'err').length;
  const todo = EXT.harnessTop.map(f => f(h)).join('') + open.map(l => l.html).join('') + (ok.length ? `<div class="donel"><b>Done</b>${ok.map(l => `<div><span class="ms">check_circle</span>${l.text}</div>`).join('')}</div>` : '');
  const field = (f, t, ph) => `<div class="field"><label>${t}</label><input data-act="hField" data-f="${f}" value="${esc(x[f] || '')}" placeholder="${ph || ''}"></div>`;
  return `<div class="rhead"><span class="sw" style="background:${x.color}"></span><h3><span class="mono">${esc(x.tag)}</span> ${esc(x.name)}</h3><button class="btn" style="margin-left:auto" data-act="settings" title="What this harness shows, its tables, its sheet"><span class="ms">settings</span>Settings</button></div>`
    + tabbed('harness', [{ id: 'todo', title: 'To do', n: open.length, cls: errs ? 'err' : '', html: todo },
      { id: 'info', title: 'Info', html: field('tag', 'Tag') + field('name', 'Name') + field('pn', 'Part number', 'optional') + sections(EXT.harnessSections, 'info', h) + peek(wiresOfH(h).map(w => w.num), placedItems(h).filter(k => !k.startsWith('cab:')).map(k => k.split('.')[0]), 'the wires of ' + x.tag) },
      { id: 'bom', title: 'Materials', html: sections(EXT.harnessSections, 'bom', h) }]);
}
function itemPanel(k) {
  const h = curH(), on = h && nodeOfItem(h, k), tag = k.startsWith('cab:') ? k.slice(4).split('/')[0] : k.split('.')[0], ws = itemWires(k), hw = ST.hi && ws.find(w => w.id === ST.hi), n = on ? itemNeeds(h, k) : null;
  const where = ownerOf(k) ? chip(ownerOf(k)) : placedHarnesses(k).length ? placedHarnesses(k).map(chip).join(' ') : '<span class="pill none">in no harness</span>';
  return `<div class="rhead"><span class="ms" style="color:var(--accent-ink)">${ICON[itemKind(k)] || 'power'}</span><h3 class="mono">${esc(label(k))}</h3>${on ? `<button class="btn" style="margin-left:auto" data-act="cardOpen" data-id="${esc(k)}" title="Everything of this part in its own window (double click on the drawing)"><span class="ms">tune</span>Properties</button>` : ''}</div>
    <div class="rsub">${esc(itemDesc(k))}<br>${esc(placeName(k))} · ${where}</div>${n ? need(n.todo, n.err) : ''}${h && !on ? `<div class="row" style="padding:4px 12px"><button class="btn primary" data-act="addOne" data-id="${esc(k)}"><span class="ms">add</span>Add to ${esc(htag(h))}</button></div>` : ''}`
    + tabbed('item', [{ id: 'parts', title: 'Parts', n: n ? n.n : 0, cls: n && n.err.length ? 'err' : '', html: sections(EXT.itemSections, 'parts', k, h) },
      { id: 'wires', title: 'Wires', html: `<div style="padding:6px 8px 0"><table class="wt"><thead><tr><th>${k.startsWith('cab:') ? '' : 'Pin'}</th><th>Wire</th><th>Colour</th><th>Goes to</th><th></th></tr></thead><tbody>${wireRows(k, h)}</tbody></table></div>${hw ? `<div class="rsec"><span class="ms">route</span>Wire ${esc(hw.num)} end to end</div>${story(hw.num)}` : ''}${sections(EXT.itemSections, 'wires', k, h)}` },
      { id: 'more', title: 'More', html: sections(EXT.itemSections, 'more', k, h) + peek(ws.map(w => w.num), [tag], label(k) + ' and its wires') + (on ? `<div class="row" style="padding:0 10px 12px"><button class="btn" data-act="removeItem" data-id="${esc(k)}"><span class="ms">remove</span>Take off ${esc(htag(h))}</button></div>` : '') }]);
}
function segPanel(sid, x) {
  const s = topo(x.id).segs[sid], b = bundles(routes(x.id))[sid]; if (!s) return '';
  return `<div class="rhead"><span class="ms" style="color:var(--accent-ink)">polyline</span><h3>Bundle</h3><button class="btn" style="margin-left:auto" data-act="cardSeg" data-id="${sid}"><span class="ms">tune</span>Properties</button></div><div class="rsub">${b ? 'Ø ' + b.d + ' mm · ' + b.n + ' wires' : 'no wire yet'}</div>${need(s.check ? ['length'] : [], [])}
    <div class="field"><label>Length mm</label><input data-act="segLen" value="${s.len}" class="${s.check ? 'open' : ''}"></div>${EXT.segSections.map(f => f(sid, x.id)).join('')}
    <div class="rsec">Wires in it</div><div style="padding:0 8px"><table class="wt"><tbody>${(b ? b.wires : []).map(w => `<tr data-act="hiWire" data-id="${w.id}"><td class="mono"><b>${esc(w.num)}</b></td><td class="mono">${esc(pinText(w.a))} → ${esc(pinText(w.b))}</td></tr>`).join('')}</tbody></table></div>`;
}
function right() {
  const x = ST.h && harness(ST.h), sel = ST.sel, box = $('#right'), y = box.scrollTop, key = JSON.stringify([ST.h, sel, ST.tabs]);
  $('#right').innerHTML = sel && sel.kind === 'item' ? itemPanel(sel.id) : sel && sel.kind === 'seg' && curH() ? segPanel(sel.id, x) : x && x.topology ? harnessPanel(x)
    : x ? `<div class="rhead"><span class="sw" style="background:${x.color}"></span><h3>${esc(x.tag)}</h3></div><div class="field"><label>Name</label><span>${esc(x.name)}</span></div>${peek(wiresOfH(x.id).map(w => w.num), [x.cabinet], 'inside ' + x.cabinet)}`
      : `<div class="empty">Select a part or a bundle.<br>Without a harness yet: start on the left.</div>${peek([], [], 'the machine')}`;
  box.scrollTop = right.key === key ? y : 0; right.key = key;
}
Object.assign(ACT, { ptab: el => { ST.tabs[el.dataset.kind] = el.dataset.id; right(); } });
ST.tabs = {};
