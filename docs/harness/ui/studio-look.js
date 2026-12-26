// Harness Studio feature S22: what a harness's drawing shows belongs to the harness (owner 2026-12-26: "các tuỳ chọn ẩn hiện thông tin của Harness
// là thuộc tính của từng harness ... cần có các cửa sổ để thiết lập đầy đủ"). Kept with it, one undo step each, and printed as it is shown.
//   S.look = { <harness>: { hide: { <key>: true }, cols: { <column>: yes / no } }, std: the same, for a harness with nothing of its own }
// Only what differs is kept, by the name of the thing: something to show that comes later, an add-on's too, needs no change here, and a
// name nobody knows any more does no harm. Everything is read through hid / colOn and changed through setShown / setCol.
'use strict';
const lookOf = h => (S.look || {})[h] || (S.look || {}).std || {}, hid = (h, k) => !!(lookOf(h).hide || {})[k];
function lookEdit(h) { S.look = S.look || {}; const L = S.look[h] = S.look[h] || JSON.parse(JSON.stringify(S.look.std || {})); L.hide = L.hide || {}; L.cols = L.cols || {}; return L; } // inside a step only
const unhide = (h, k) => { if (hid(h, k)) delete lookEdit(h).hide[k]; }; // inside a step: what is put on is seen
function setShown(h, keys, on, what) { keys = keys.filter(k => hid(h, k) === on); return keys.length > 0 && cmd(`${on ? 'Show' : 'Hide'} ${what || 'it'} on ${htag(h)}`, () => { const L = lookEdit(h); for (const k of keys) if (on) delete L.hide[k]; else L.hide[k] = true; }); }
const colOn = (h, c) => { const v = (lookOf(h).cols || {})[c.id]; return v === undefined ? c.on : v; };
const setCol = (h, c, on) => cmd(`Column ${c.title} ${on ? 'on' : 'off'}, ${htag(h)}`, () => { const L = lookEdit(h); if (on === c.on) delete L.cols[c.id]; else L.cols[c.id] = on; });
function sameForAll(h) { // the look, the paper and which tables are on the sheet; where a table stands and which part has one stay each harness's own
  const on = Object.fromEntries(SHEET_TABLES.map(t => [t.id, onSheet(h, t.id)])), paper = paperOf(h), look = JSON.parse(JSON.stringify(lookOf(h)));
  return cmd(`Every harness is shown as ${htag(h)}`, () => { S.look = { std: look }; S.paper = { std: paper }; const was = S.onSheet || {}, now = { std: on }; for (const x of S.harnesses) { const w = was[x.id]; if (w) now[x.id] = Object.fromEntries(Object.keys(on).map(id => [id, !on[id] ? false : typeof w[id] === 'object' ? w[id] : true])); } S.onSheet = now; });
}

// ---- the window of a harness: all of its settings
const tickRow = (key, text, on, more, off) => `<label class="mchk lk ${off ? 'dim' : ''}"><input type="checkbox" data-lk="${esc(key)}" ${on ? 'checked' : ''} ${off ? 'disabled' : ''}>${text}${more ? `<span class="mk2">${more}</span>` : ''}</label>`;
const SETTINGS = [ // an add-on adds a page of its own: { id, title, html(h) }
  { id: 'general', title: 'General', html: h => { const x = harness(h), f = (k, t, ph) => `<div class="field"><label>${t}</label><input data-act="hField" data-f="${k}" value="${esc(x[k] || '')}" placeholder="${ph || ''}"></div>`; return f('tag', 'Tag') + f('name', 'Name') + f('pn', 'Part number', 'optional') + `<div class="field"><label>Colour</label><span class="mswrow" style="padding:0">${HARNESS_COLORS.map(c => `<button class="msw ${x.color === c ? 'on' : ''}" data-act="lookColour" data-id="${c}" style="background:${c}"></button>`).join('')}</span></div>`; } },
  { id: 'show', title: 'On the drawing', html: h => { const n = onHarness(h), many = k => { const q = n.find(x => x.k === k); return q ? q.ids.length : '-'; }, one = (k, t, more) => tickRow('k:' + k, t, !hid(h, k), more); return `<div class="lkcols"><div><div class="psec">Harness</div>${one('len', 'Lengths')}${one('info', 'Diameter and number of wires')}${one('cable', 'Tags of the cables')}${one('paper', 'Sheet and title block')}<div class="psec">Protection</div>${COVERS().map(k => one(k, kindName(k), many(k))).join('')}</div><div><div class="psec">On the bundles</div>${Object.keys(LIB.fixings).concat(['label']).map(k => one(k, kindName(k), many(k))).join('')}${EXT.lookRows.map(f => f(h)).join('')}</div></div>`; } },
  { id: 'tables', title: 'Tables at the ends', html: h => { const off = hid(h, 'tables'), ks = placedItems(h); return tickRow('k:tables', '<b>Tables beside the connectors and rings</b>', !off) + `<div class="lkcols"><div><div class="psec">Which parts have one <button class="link" data-act="lookParts" data-on="1" ${off ? 'disabled' : ''}>all</button> <button class="link" data-act="lookParts" data-on="" ${off ? 'disabled' : ''}>none</button></div>${ks.map(k => tickRow('t:' + k, `<b class="mono">${esc(label(k))}</b>&nbsp;<span class="dim">${esc(itemDesc(k).split(' · ')[0])}</span>`, tableSet(h, k), '', off)).join('')}</div><div><div class="psec">Columns</div>${TABLE_COLS.map(c => tickRow('c:' + c.id, esc(c.title), colOn(h, c), '', off)).join('')}</div></div>`; } },
  { id: 'sheet', title: 'Sheet', html: h => `<div class="lkcols"><div><div class="psec">Paper</div>${Object.keys(PAPERS).map(id => { const mm = letterOn(h, id); return `<label class="mchk lk"><input type="radio" name="lkpaper" data-lk="p:${id}" ${paperOf(h) === id ? 'checked' : ''}>${id}<span class="mk2">${mm ? `letters ${mm.toFixed(1)} mm${mm < 1.5 ? ', small' : ''}` : ''}</span></label>`; }).join('')}<div class="psec">Tables on the sheet</div>${SHEET_TABLES.map(t => tickRow('s:' + t.id, esc(t.title), onSheet(h, t.id), onSheet(h, t.id) && noRoom(h, t.id) ? 'no room: on its own page' : '')).join('')}</div><div class="lktb">${EXT.harnessSections.filter(f => f.titleBlock).map(f => f(h)).join('')}</div></div>` },
];
EXT.lookRows = [];
CARDS.harness = {
  width: 660, valid: (C, h) => { C.h = h; return !!h; }, title: C => `<span class="sw" style="background:${harness(C.h).color}"></span><b class="mono">${esc(htag(C.h))}</b><span class="dim">${esc(harness(C.h).name)} · settings</span>`,
  html: (C, h) => { const now = SETTINGS.find(t => t.id === C.tab) || SETTINGS[0]; return `<div class="ctabs">${SETTINGS.map(t => `<button class="${t === now ? 'on' : ''}" data-act="cardTab" data-id="${t.id}">${t.title}</button>`).join('')}</div>${now.html(h)}` + (now.id === 'general' ? '' : `<div class="cfoot row"><span class="dim">Only for ${esc(htag(h))}.</span><span class="sp"></span><button class="btn" data-act="lookAll" title="What is shown, the columns, the paper and the tables on the sheet, for every harness of the project and the new ones">Same for every harness</button></div>`); },
};
Object.assign(ACT, {
  settings: el => { if (!curH()) return; openCard('harness', { h: curH(), tab: (el && el.dataset && el.dataset.id) || 'general' }, 'far'); },
  lookColour: el => { NAV.colour(curH(), el.dataset.id); },
  lookAll: () => { const h = curH(); if (sameForAll(h)) { ST.sheetAt = {}; ST.sheetPlan = null; render(); toast(`Every harness is shown as ${htag(h)} now, new ones too`, true); } },
  lookParts: el => { const h = curH(), on = !!el.dataset.on; cmd(`${on ? 'Every part has' : 'No part has'} its table, ${htag(h)}`, () => { const T = topo(h).noTable = {}; for (const k of placedItems(h)) if (TABLE_KINDS.includes(itemKind(k)) !== on) T[k] = !on; }); render(); },
  lookShow: () => { const h = curH(); setShown(h, Object.keys(lookOf(h).hide || {}), true, 'everything'); render(); openPrints(); },
});
NAV.settings = h => { openHarness(h); ACT.settings(); };
document.addEventListener('change', e => {
  const v = e.target.dataset && e.target.dataset.lk, h = curH(); if (!v || !h) return; const i = v.indexOf(':'), what = v.slice(0, i), id = v.slice(i + 1), on = e.target.checked;
  if (what === 'k') setShown(h, [id], on, id === 'tables' ? 'the tables' : id === 'len' ? 'the lengths' : id === 'info' ? 'the diameters' : id === 'paper' ? 'the sheet' : id === 'cable' ? 'the tags of the cables' : kindName(id).toLowerCase()); else if (what === 't') setTable(h, id, on); else if (what === 'c') setCol(h, TABLE_COLS.find(c => c.id === id), on); else if (what === 'p') { NAV.paper(id); return; } else if (what === 's') { setOnSheet(h, id, on); sheetChanged(h); return; }
  render();
});
