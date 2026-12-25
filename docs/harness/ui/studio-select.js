// Harness Studio feature S17: what is put on the harness is handled like the harness itself (owner 2026-12-25: conduit put on
// in one step had to be taken off bundle by bundle and could not be hidden). One rule for conduit, tape, clips, grommets and
// labels: what goes on in one step comes off in one step, and every one of them is selected, shown, hidden, changed and taken
// off the same way, one or many:
//   Selection - a click, Shift + click for more, Shift + drag for a window, Ctrl+A for every bundle, a row of the left panel
//               for all of one kind. Del, the small bar, the right button and the right panel work on all that is selected.
//               Del takes the protection off when the protection is selected; the bundle goes only when the bundle is.
//   Show      - one button with everything the page can show or hide; an eye on each row of the left panel. It is a matter of
//               the page: no undo step, and the prints have everything.
// ST.sel is one { kind: 'seg' | 'node' | 'item', id } or { kind: 'group', what: 'seg' | 'prot' | 'thing', ids }.
'use strict';
const selIds = what => { const s = ST.sel; return !s ? [] : s.kind === 'group' ? s.what === what ? s.ids : [] : what === 'seg' && s.kind === 'seg' ? [s.id] : []; };
function setSel(what, ids) { ids = [...new Set(ids)]; ST.sel = !ids.length ? null : what === 'seg' && ids.length === 1 ? { kind: 'seg', id: ids[0] } : { kind: 'group', what, ids }; }
function select(what, id, add) { const now = selIds(what); setSel(what, !add ? [id] : now.includes(id) ? now.filter(x => x !== id) : now.concat([id])); }
function liveSel(s) { // after a delete or an undo: only what is still there
  if (!s || s.kind === 'item' || s.kind === 'node') return s; const h = curH(); if (!h) return null; const what = s.kind === 'seg' ? 'seg' : s.what, t = topo(h);
  const ids = (s.kind === 'seg' ? [s.id] : s.ids).filter(id => what === 'thing' ? thingsOf(h).some(x => x.id === id) : t.segs[id] && (what === 'seg' || protOf(h, id))); return !ids.length ? null : what === 'seg' && ids.length === 1 ? { kind: 'seg', id: ids[0] } : { kind: 'group', what, ids };
}
const coveredBy = (h, kind) => Object.keys(topo(h).segs).filter(s => (protOf(h, s) || {}).kind === kind);
const thingsLike = (h, kind) => thingsOf(h).filter(x => x.kind === kind).map(x => x.id);
const same = list => list.length && list.every(x => x === list[0]) ? list[0] : undefined;
const metres = (h, ids) => (ids.reduce((n, s) => n + protSpan(h, s).len, 0) / 1000).toFixed(2) + ' m';
const kindIcon = k => TOOL_ICONS[k] || '<span class="ms">sell</span>', s1 = n => n > 1 ? 's' : '';
// what is on the bundles of a harness: one entry per kind
const onHarness = h => [...Object.keys(LIB.protections).map(k => ({ k, what: 'prot', ids: coveredBy(h, k) })), ...[...Object.keys(LIB.fixings), 'label'].map(k => ({ k, what: 'thing', ids: thingsLike(h, k) }))].filter(x => x.ids.length);

function removeBundles(h, ids) { return cmd(ids.length > 1 ? `Remove ${ids.length} bundles` : 'Remove bundle', () => { const t = topo(h), ends = ids.flatMap(id => [t.segs[id].a, t.segs[id].b]); for (const id of ids) delete t.segs[id]; for (const n of ends) pruneFrom(h, n); sweep(); }); }
function takeKindOff(h, kind) { if (kind === 'gland') { takeGlandsOff(h); return; } const thing = !LIB.protections[kind], ids = thing ? thingsLike(h, kind) : coveredBy(h, kind); if (!ids.length) return; if (thing) takeThings(ids); else setCover(h, ids, null); render(); toast(`${kindName(kind)} taken off: ${ids.length} ${thing ? 'piece' : 'bundle'}${s1(ids.length)}`, true); }

// ---- the left panel: a row for each kind on the bundles; the row selects all of it, the eye hides it, the bin takes it off
function onRows(h) {
  const list = onHarness(h), here = ST.h === h && ST.page !== 'overview'; if (!list.length) return '';
  return '<div class="pgrp">On the bundles</div>' + list.map(({ k, what, ids }) => { const off = ST.hide[k], sel = here && selIds(what), on = sel && ids.every(id => sel.includes(id));
    return `<div class="pitem onb ${on ? 'on' : ''} ${off ? 'off' : ''}" data-act="kindSel" data-h="${h}" data-id="${k}" title="Click: select all of it"><span class="kic">${kindIcon(k)}</span><b>${esc(kindName(k))}</b><span class="pd">${what === 'prot' ? `${ids.length} bundle${s1(ids.length)} · ${metres(h, ids)}` : ids.length}</span>
      <button data-act="kindEye" data-id="${k}" class="eye" title="${off ? 'Show' : 'Hide'} it on the page"><span class="ms">${off ? 'visibility_off' : 'visibility'}</span></button><button data-act="kindOff" data-h="${h}" data-id="${k}" title="Take all of it off"><span class="ms">delete</span></button></div>`; }).join('');
}

// ---- Show: everything the page can show or hide, in one place
const COVERS = () => Object.keys(LIB.protections);
const SHOW = [ // an add-on adds its own: { id, title, key, get(), set(on) }
  { id: 'tables', title: 'Connector tables', key: 'T', get: () => !!ST.tables, set: on => { ST.tables = on; }, more: 'showCols' },
  { id: 'marks', title: 'Lines of marked wires', key: 'H', get: () => ST.markOn, set: on => { ST.markOn = on; } },
  { id: 'len', title: 'Lengths' }, { id: 'info', title: 'Diameter and number of wires' },
  { id: 'prot', title: 'Protection', get: () => COVERS().some(k => !ST.hide[k]), set: on => COVERS().forEach(k => hideKey(k, !on)) },
  { id: 'fix', title: 'Clips and grommets', get: () => Object.keys(LIB.fixings).some(k => !ST.hide[k]), set: on => Object.keys(LIB.fixings).forEach(k => hideKey(k, !on)) }, { id: 'label', title: 'Labels' },
];
const hideKey = (k, off) => { if (off) ST.hide[k] = true; else delete ST.hide[k]; };
const showGet = x => x.get ? x.get() : !ST.hide[x.id], showSet = (x, on) => x.set ? x.set(on) : hideKey(x.id, !on);
const hiddenCount = () => SHOW.filter(x => x.id !== 'marks' && !showGet(x)).length;
EXT.toolbar.push(Object.assign(() => { const n = hiddenCount(); return `<button class="tb ${n ? 'on2' : ''}" data-act="showMenu" title="What the drawing shows: tables, lengths, protection, clips, labels… (S)"><span class="ms">${n ? 'visibility_off' : 'visibility'}</span>Show${n ? ` <b class="hidn">${n} hidden</b>` : ''}<span class="ms sm">expand_more</span></button>`; }, { at: 1 }));
EXT.toolbar.push(Object.assign(() => '<button class="tb" data-act="fit" title="The harness, or the whole sheet (F)"><span class="ms">fit_screen</span></button>', { at: 4 }));
EXT.keys.s = () => ACT.showMenu(document.querySelector('[data-act="showMenu"]'));
function showList(x, y) { // it stays open while things are ticked
  showMenu(x, y, `<div class="mh">On the drawing</div>` + SHOW.map((s, i) => `<label class="mcheck"><input type="checkbox" data-show="${i}" ${showGet(s) ? 'checked' : ''}>${s.title}<span class="mk2">${s.more ? `<button class="link" data-m="${esc(JSON.stringify([s.more]))}">columns…</button>` : ''}${s.key || ''}</span></label>`).join('') + `<div class="msep"></div><div class="mrow">Wire sizes in <span class="segs">${[['mm2', 'mm²'], ['awg', 'AWG']].map(([id, t]) => `<button class="${(S.wireSize || 'mm2') === id ? 'on' : ''}" data-m="${esc(JSON.stringify(['wireSize', id]))}">${t}</button>`).join('')}</span></div><div class="msep"></div>` + mi('visibility', 'Everything', ['showAll', true]) + mi('conversion_path', 'Only the harness', ['showAll', false]),
    m => m.querySelectorAll('[data-show]').forEach(c => { c.onchange = () => { showSet(SHOW[+c.dataset.show], c.checked); render(); }; }));
}
Object.assign(NAV, {
  showAll: on => { for (const x of SHOW) if (on || x.id !== 'marks') showSet(x, on); render(); }, showCols: () => ACT.tableCols(document.querySelector('[data-act="showMenu"]')),
  cover: () => { const m = $('#menu').getBoundingClientRect(); coverMenu(m.left || coverMenu.x, m.top || coverMenu.y); }, coverScope: id => { ST.coverScope = id; coverMenu(coverMenu.x, coverMenu.y, true); },
  coverSet: kind => { const ids = coverTargets()[ST.coverScope || 'sel'].ids; applyCover(ids, kind || null); }, straight: sid => { cmd('Straighten a bundle', () => { delete topo(curH()).segs[sid].bends; }); render(); },
  kindSel: k => ACT.kindSel({ dataset: { h: curH(), id: k } }), kindEye: k => ACT.kindEye({ dataset: { id: k } }), selOff: () => ACT.selOff(), selProps: () => ACT.selProps(), all: () => ACT.selectAll(), fit: () => ACT.fit(), tidy: () => ACT.tidy(), delSel: () => ACT.delSel(),
  show: () => showList(coverMenu.x, coverMenu.y),
  wireSize: id => { if ((S.wireSize || 'mm2') !== id) cmd(`Wire sizes in ${id === 'awg' ? 'AWG' : 'mm²'}`, () => { S.wireSize = id; }); render(); ACT.showMenu(document.querySelector('[data-act="showMenu"]')); }, // of the project: the schematic shows the same
});

// ---- the protection of what is selected: for it, for all of the same kind, or for the whole harness
function applyCover(ids, kind) { const n = setCover(curH(), ids, kind); render(); if (n) toast(kind ? `${kindName(kind)} on ${n} bundle${s1(n)}` : `Protection taken off ${n} bundle${s1(n)}`, true); }
function coverTargets() {
  const h = curH(), sel = selIds('seg').concat(selIds('prot')), kind = same(sel.map(s => (protOf(h, s) || {}).kind || '')), like = kind ? coveredBy(h, kind) : [], all = Object.keys(topo(h).segs), out = { sel: { ids: sel, title: sel.length > 1 ? `These ${sel.length}` : 'This bundle' } };
  if (like.length > sel.length) out.like = { ids: like, title: `All ${kindName(kind).toLowerCase()} · ${like.length}` }; if (all.length > sel.length && all.length !== like.length) out.all = { ids: all, title: `Whole harness · ${all.length}` }; return out;
}
function coverMenu(x, y, again) {
  const h = curH(), T = coverTargets(); if (!h || !T.sel.ids.length) return; if (!again || !T[ST.coverScope]) ST.coverScope = 'sel'; Object.assign(coverMenu, { x, y }); const ids = T[ST.coverScope].ids, b = bundles(routes(h)), now = same(ids.map(s => (protOf(h, s) || {}).kind || ''));
  const row = (id, icon, name) => { const z = id && LIB.protections[id].sizes ? [...new Set(ids.map(s => protSize(id, (b[s] || {}).d)))].sort((p, q) => p - q) : []; return `<button class="crow ${now === id ? 'now' : ''}" data-m="${esc(JSON.stringify(['coverSet', id]))}"><span class="kic">${icon}</span>${name}<span class="mk2">${z.length ? (z.length > 2 ? z[0] + '–' + z[z.length - 1] : z.join(', ')) + ' mm' : ''}</span></button>`; };
  showMenu(x, y, (Object.keys(T).length > 1 ? `<div class="mscope">${Object.entries(T).map(([id, t]) => `<button class="${id === ST.coverScope ? 'on' : ''}" data-m="${esc(JSON.stringify(['coverScope', id]))}">${esc(t.title)}</button>`).join('')}</div>` : '<div class="mh">Protection</div>') + row('', '<span class="ms">block</span>', 'None') + Object.keys(LIB.protections).map(id => row(id, kindIcon(id), kindName(id))).join(''));
}

// ---- the settings of a protection and of a clip, a grommet, a label: in the right panel, and in the Properties window
const chips = (act, now, list) => `<div class="kchips">${list.map(([id, icon, name]) => `<button class="${now === id ? 'on' : ''}" data-act="${act}" data-id="${id}">${icon}<span>${esc(name)}</span></button>`).join('')}</div>`;
const endName = (h, s, n) => { const t = topo(h), k = itemsAt(h, n)[0], o = s.a === n ? s.b : s.a; return k ? label(k) : itemsAt(h, o)[0] ? 'the breakout' : t.nodes[n].x <= t.nodes[o].x ? 'the left breakout' : 'the right breakout'; };
function coverSettings(h, ids) {
  const P = ids.map(s => protOf(h, s) || {}), kind = same(P.map(p => p.kind || '')), L = LIB.protections[kind], b = bundles(routes(h)); let html = `<div class="rsec"><span class="ms">shield</span>Protection</div>` + chips('coverPick', kind, [['', '<span class="ms">block</span>', 'None'], ...Object.keys(LIB.protections).map(k => [k, kindIcon(k), kindName(k)])]);
  if (L && L.sizes) { const auto = [...new Set(ids.map(s => protSize(kind, (b[s] || {}).d)))], d = Math.max(0, ...ids.map(s => (b[s] || {}).d || 0)), now = same(P.map(p => p.size || 0));
    html += `<div class="field"><label>Size</label><select data-gp="size">${now === undefined ? '<option selected>varies</option>' : ''}<option value="" ${now === 0 ? 'selected' : ''}>${auto.length > 1 ? 'Each from its bundle' : `From the bundle: ${auto[0]} mm`}</option>${L.sizes.map(z => `<option value="${z}" ${now === z ? 'selected' : ''} ${z < d ? 'disabled' : ''}>${z} mm${z < d ? ' - too small' : ''}</option>`).join('')}</select></div>`; }
  if (L && ids.length === 1) { const s = topo(h).segs[ids[0]], sp = protSpan(h, ids[0]), one = (e, n, v) => `<div class="field"><label>${e === 'from' ? 'Starts' : 'Stops'}</label><span class="mmf"><input class="mmin" data-gp="${e}" value="${v}"><span class="dim ell" title="From the ${esc(datum(h, n))}">mm from ${esc(endName(h, s, n))}</span></span></div>`; html += one('from', s.a, sp.a) + one('to', s.b, sp.b); }
  return html;
}
function thingSettings(h, ids) {
  const X = ids.map(thingById), kind = same(X.map(x => x.kind)), s = ids.length === 1 && topo(h).segs[X[0].seg]; let html = kind !== 'label' ? chips('thingKind', kind, Object.keys(LIB.fixings).map(k => [k, kindIcon(k), kindName(k)])) : '';
  if (kind === 'label') { const t = same(X.map(x => x.text || '')); html += `<div class="field"><label>Words</label><input data-gp="text" value="${esc(t || '')}" placeholder="${t === undefined ? 'varies' : esc(ids.length === 1 ? labelText(h, { seg: X[0].seg, mm: X[0].mm }) : 'from where each one is')}"></div>`; }
  if (s) html += [['mm', s.a, X[0].mm], ['mmb', s.b, s.len - X[0].mm]].map(([f, n, v], i) => `<div class="field"><label>${i ? '' : 'Place'}</label><span class="mmf"><input class="mmin" data-gp="${f}" value="${v}"><span class="dim ell" title="From the ${esc(datum(h, n))}">mm from ${esc(endName(h, s, n))}</span></span></div>`).join('');
  return html;
}
function groupPanel(sel, x) {
  const h = x.id, { what, ids } = sel, n = ids.length, foot = (all, off) => `<div class="row" style="padding:12px 12px 0">${all}<span class="sp"></span><button class="btn" data-act="${what === 'seg' ? 'delSel' : 'selOff'}" style="color:var(--err)"><span class="ms">delete</span>${off}</button></div>`;
  if (what === 'seg') return `<div class="rhead"><span class="ms" style="color:var(--accent-ink)">polyline</span><h3>${n} bundles</h3></div><div class="rsub">${ids.reduce((m, s) => m + topo(h).segs[s].len, 0)} mm together</div>${coverSettings(h, ids)}${foot('', 'Remove the bundles')}`;
  const kind = same(ids.map(id => what === 'prot' ? protOf(h, id).kind : thingById(id).kind)), all = kind ? what === 'prot' ? coveredBy(h, kind) : thingsLike(h, kind) : [], name = !kind ? `${n} selected` : what === 'prot' ? LIB.protections[kind].name.split(',')[0] : (LIB.fixings[kind] || { name: 'Label' }).name.split(',')[0];
  return `<div class="rhead"><span class="kic big">${kind ? kindIcon(kind) : ''}</span><h3>${esc(name)}</h3></div><div class="rsub">${what === 'prot' ? `on ${n} bundle${s1(n)} · ${metres(h, ids)}` : `${n} of ${all.length || n} on ${esc(htag(h))}`}</div>${what === 'prot' ? coverSettings(h, ids) : thingSettings(h, ids)}${foot(all.length > n ? `<button class="btn" data-act="kindSel" data-h="${h}" data-id="${kind}"><span class="ms">select_all</span>Select all ${all.length}</button>` : '', n > 1 ? `Take ${n} off` : 'Take it off')}`;
}
const rightBefore = right;
right = function () { const x = ST.h && harness(ST.h); if (!(ST.sel && ST.sel.kind === 'group' && curH())) { rightBefore(); return; } $('#right').innerHTML = groupPanel(ST.sel, x); };
// the small bar beside a selection of this kind
function groupBar(h, s, b) {
  const n = s.ids.length;
  if (s.what === 'seg') return `<span class="mbt">${n} bundles</span>` + b('coverMenu', 'shield', 'Conduit, braid, shrink, tape, none', '', 'Protection') + b('delSel', 'delete', 'Remove the bundles (Del)');
  const kind = same(s.ids.map(id => s.what === 'prot' ? protOf(h, id).kind : thingById(id).kind)), all = kind ? s.what === 'prot' ? coveredBy(h, kind) : thingsLike(h, kind) : [];
  return `<span class="mbt">${kind ? esc(kindName(kind)) : ''}${n > 1 ? ' · ' + n : ''}</span>` + (all.length > n ? b('kindSel', 'select_all', 'Select every one of this harness', `data-h="${h}" data-id="${kind}"`, 'All ' + all.length) : '') + (s.what === 'prot' ? b('coverMenu', 'swap_horiz', 'Another protection') : '') + (kind ? b('kindEye', 'visibility_off', 'Hide this kind; the left panel or Show brings it back', `data-id="${kind}"`) : '') + b('selOff', 'delete', 'Take off (Del)');
}

// ---- what the buttons do
const targetIds = what => { const C = ST.card; return what === 'thing' && C && C.kind === 'thing' ? [C.id] : what === 'seg' ? selIds('seg').concat(selIds('prot')) : selIds(what); };
Object.assign(ACT, {
  showMenu: el => { const r = el.getBoundingClientRect(); showList(r.left, r.bottom + 4); },
  kindSel: el => { const k = el.dataset.id, h = el.dataset.h; if (h !== curH()) openHarness(h); delete ST.hide[k]; ST.hi = null; ST.tool = 'select'; if (LIB.protections[k]) setSel('prot', coveredBy(h, k)); else setSel('thing', thingsLike(h, k)); render(); },
  kindEye: el => { const k = el.dataset.id; hideKey(k, !ST.hide[k]); if (ST.hide[k] && ST.sel && ST.sel.kind === 'group' && ST.sel.what !== 'seg') ST.sel = null; render(); },
  kindOff: el => { takeKindOff(el.dataset.h || curH(), el.dataset.id); const t = armed(); if (t) toolPrompt(t); },
  coverRest: el => { const h = curH(), bare = Object.keys(topo(h).segs).filter(s => !protOf(h, s)); applyCover(bare, el.dataset.id); const t = armed(); if (t) toolPrompt(t); },
  coverPick: el => applyCover(targetIds('seg'), el.dataset.id || null),
  coverMenu: el => { const r = el.getBoundingClientRect(); coverMenu(r.left, r.bottom + 4); },
  thingKind: el => { const ids = targetIds('thing'), k = el.dataset.id; if (ids.every(id => thingById(id).kind === k)) return; delete ST.hide[k]; cmd(`${kindName(k)} instead`, () => { for (const id of ids) thingById(id).kind = k; }); render(); },
  selOff: () => { const h = curH(), P = selIds('prot'), T = targetIds('thing'), n = (P.length || T.length); if (P.length) setCover(h, P, null); else if (T.length) takeThings(T); else return; ST.sel = null; render(); toast(`Taken off: ${n} ${P.length ? 'bundle' : 'piece'}${s1(n)}`, true); },
  selProps: () => { const T = selIds('thing'), P = selIds('prot'); if (T.length) openCard('thing', { id: T[0] }, 'far'); else if (P.length) openCard('bundle', { sid: P[0] }, 'far'); },
  selectAll: () => { const h = curH(); if (!h) return; ST.tool = 'select'; setSel('seg', Object.keys(topo(h).segs)); render(); },
});
document.addEventListener('change', e => {
  const f = e.target.dataset && e.target.dataset.gp, h = curH(); if (!f || !h) return; const v = e.target.value.trim(), num = Math.round(+v);
  if (f === 'size') { const ids = targetIds('seg').filter(s => protOf(h, s)); cmd(`Size of ${ids.length} protection${s1(ids.length)}`, () => { for (const s of ids) if (v) S.prot[h][s].size = +v; else delete S.prot[h][s].size; }); }
  else if (f === 'from' || f === 'to') { const sid = targetIds('seg')[0], sp = protSpan(h, sid), max = topo(h).segs[sid].len - 20 - (f === 'from' ? sp.b : sp.a); if (v === '') cmd('End of a protection', () => { delete S.prot[h][sid][f]; }); else if (num >= 0 && num <= max) cmd('End of a protection', () => { S.prot[h][sid][f] = num; }); else toast(`Between 0 and ${max} mm`); }
  else if (f === 'mm' || f === 'mmb') { const x = thingById(targetIds('thing')[0]), L = topo(h).segs[x.seg].len, mm = f === 'mm' ? num : L - num; if (mm >= 5 && mm <= L - 5) cmd('Place of a ' + kindName(x.kind).toLowerCase(), () => { thingById(x.id).mm = mm; }); else toast(`Between 5 and ${L - 5} mm`); }
  else if (f === 'text') { const ids = targetIds('thing'); cmd('Words of a label', () => { for (const id of ids) if (v) thingById(id).text = v; else delete thingById(id).text; }); }
  render();
});
// ---- the right button on what is selected here, and on the empty page
function selectMenu(e) {
  const h = curH(), q = s => e.target.closest(s), th = q('[data-thing]'), pr = q('[data-prot]'), sid = e.target.dataset.seg, x = e.clientX, y = e.clientY; Object.assign(coverMenu, { x, y });
  if (q('[data-item-on]') || q('.ctable') || q('[data-cable]')) return false;
  if (th || pr) { const what = th ? 'thing' : 'prot', id = th ? th.dataset.thing : pr.dataset.prot; if (!selIds(what).includes(id)) setSel(what, [id]); render(); const kind = th ? thingById(id).kind : protOf(h, id).kind, n = selIds(what).length, all = th ? thingsLike(h, kind).length : coveredBy(h, kind).length;
    showMenu(x, y, `<div class="mh">${esc(kindName(kind))}${n > 1 ? ' · ' + n : ''}</div>` + (n === 1 ? mi('tune', 'Properties…', ['selProps']) : '') + (all > n ? mi('select_all', `Select all ${all}`, ['kindSel', kind]) : '') + (pr ? mi('shield', 'Another protection…', ['cover']) : '') + mi('visibility_off', 'Hide ' + kindName(kind).toLowerCase(), ['kindEye', kind]) + '<div class="msep"></div>' + mi('delete', n > 1 ? `Take ${n} off` : 'Take it off', ['selOff'], 'danger')); return true; }
  if (sid && selIds('seg').length > 1 && selIds('seg').includes(sid)) { const n = selIds('seg').length; showMenu(x, y, `<div class="mh">${n} bundles</div>` + mi('shield', 'Protection…', ['cover']) + '<div class="msep"></div>' + mi('delete', `Remove ${n} bundles`, ['delSel'], 'danger')); return true; }
  if (e.target.classList.contains('bg')) { showMenu(x, y, mi('visibility', 'Show…<span class="mk2">S</span>', ['show']) + mi('select_all', 'Select every bundle<span class="mk2">Ctrl+A</span>', ['all']) + mi('auto_fix_normal', 'Tidy', ['tidy']) + mi('fit_screen', 'Fit<span class="mk2">F</span>', ['fit'])); return true; }
  return false;
}
// ---- Shift + drag on the empty page: every bundle the window touches
document.addEventListener('pointerdown', e => { const h = curH(); if (!h || !e.shiftKey || e.button || ST.tool !== 'select' || !e.target.classList || !e.target.classList.contains('bg')) return; e.stopImmediatePropagation(); ST.justDragged = false; ST.band = { a: svgPoint(e), h }; }, true);
document.addEventListener('pointermove', e => { const B = ST.band; if (!B) return; e.stopImmediatePropagation(); const p = B.b = svgPoint(e), x = Math.min(B.a.x, p.x), y = Math.min(B.a.y, p.y); ST.ghost = { tool: { preview: () => inBand(B).map(s => segLine(B.h, s, 'gway')).join('') + `<rect x="${x}" y="${y}" width="${Math.abs(p.x - B.a.x)}" height="${Math.abs(p.y - B.a.y)}" class="gband"/>` }, hit: {} }; drawGhost(B.h); }, true);
document.addEventListener('pointerup', e => { const B = ST.band; if (!B) return; ST.band = null; ST.ghost = null; e.stopImmediatePropagation(); if (!B.b) return; ST.justDragged = true; setSel('seg', inBand(B)); render(); }, true);
function inBand(B) { const t = topo(B.h), [x0, x1] = [B.a.x, B.b.x].sort((a, b) => a - b), [y0, y1] = [B.a.y, B.b.y].sort((a, b) => a - b); return Object.values(t.segs).filter(s => { const p = segPts(t, s); return p.slice(1).some((q, i) => lineInBox(p[i], q, x0, y0, x1, y1)); }).map(s => s.id); }
