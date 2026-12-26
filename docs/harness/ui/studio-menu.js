// Harness Studio feature S21: WHAT every function does, and the menus, bars and keys that offer it (owner 2026-12-26: "mọi thứ phải được tổ chức rõ
// ràng qua hệ thống menu"). One table of commands; none says where it stands: that is studio-layout.js, by the command's name, for the menus,
// the bar, the tray, the small bar, the right button and the keys alike. An add-on adds a command with the menu it asks for (place: 'insert');
// a tool, a table, a print or something to show needs not even that. What the layout does not name still comes into its menu, under More.
//   { id, title, hint, icon, danger, when() -> true or the words that say what is missing, on() -> ticked, sub() -> [{ title, icon, on, run }], stay, place, run({ x, y }) }
'use strict';
const NEED = { h: 'Open a harness first', sel: 'Click a part or a bundle first', part: 'Click a part first', seg: 'Click a bundle first' };
const inH = f => () => !curH() ? NEED.h : f ? f(curH()) : true, anyH = () => ST.h && harness(ST.h) ? true : NEED.h, selPart = () => { const s = ST.sel, h = curH(); return h && s && s.kind === 'item' && nodeOfItem(h, s.id) ? s.id : null; }, selSeg = () => selIds('seg')[0] || selIds('prot')[0] || null, selTable = () => selIds('sheet')[0];
const anySel = inH(() => ST.sel ? true : NEED.sel), onSeg = inH(() => selIds('seg').length === 1 ? true : NEED.seg), onPart = f => inH(h => { const k = selPart(); return !k ? NEED.part : f ? f(k, h) : true; }), onSheetTable = f => inH(h => !selTable() ? 'Click a table of the sheet first' : f ? f(h, selTable()) : true);
const endKeyOf = p => p.dev + '.' + p.port, pinsShared = k => [...new Set(itemWires(k).flatMap(w => [w.a, w.b]).filter(p => endKeyOf(p) === k).map(pinText))].filter(q => runsAt(q).length > 1), partWires = k => [...new Set(itemWires(k).filter(w => wireHarness(w).h === curH()).map(w => w.num))];
const at0 = { x: 200, y: 80 }, data = d => ({ dataset: d, getBoundingClientRect: () => ({ left: at0.x, right: at0.x, top: at0.y, bottom: at0.y, width: 0, height: 0 }) }); // where the button was pressed
function selKind() { const h = curH(), P = selIds('prot'), T = selIds('thing').filter(id => id && thingById(id)); if (!h || !(P.length || T.length)) return null; const kind = same(P.length ? P.map(id => (protOf(h, id) || {}).kind) : T.map(id => thingById(id).kind)); return kind ? { kind, n: P.length || T.length, all: P.length ? coveredBy(h, kind) : thingsLike(h, kind) } : null; }
function stepHarness(d) { const i = S.harnesses.findIndex(x => x.id === ST.h), n = S.harnesses.length; openHarness(S.harnesses[(i + (d > 0 ? 1 : n - 1) + n) % n].id); }
const COMMANDS = [
  { id: 'undo', title: () => undoStack.length ? 'Undo: ' + undoStack[undoStack.length - 1].description : 'Undo', icon: 'undo', when: () => undoStack.length ? true : 'Nothing to undo', run: () => ACT.undo() },
  { id: 'redo', title: 'Redo', icon: 'redo', when: () => redoStack.length ? true : 'Nothing to redo', run: () => ACT.redo() },
  { id: 'select', title: 'Select', hint: 'Select, drag, open. Shift + drag takes everything in a window', icon: 'arrow_selector_tool', tool: 'select', when: inH(), run: () => pickTool('select') },
  { id: 'selectAll', title: 'Every bundle', icon: 'select_all', when: inH(), run: () => ACT.selectAll() },
  { id: 'selectSame', title: () => { const g = selKind(); return g ? `All ${g.all.length}: ${kindName(g.kind).toLowerCase()}` : 'All like the selected one'; }, icon: 'select_all', when: inH(() => { const g = selKind(); return !g ? 'Click a protection, a clip or a label first' : g.all.length > g.n ? true : 'All of them are selected'; }), run: () => NAV.kindSel(selKind().kind) },
  { id: 'selectKind', title: 'All of one kind', icon: 'filter_alt', when: inH(h => onHarness(h).length ? true : 'No protection, clip or label on it yet'), sub: () => onHarness(curH()).map(x => ({ title: kindName(x.k) + ' · ' + x.ids.length, svg: kindIcon(x.k), run: () => NAV.kindSel(x.k) })) },
  { id: 'properties', title: 'Properties…', icon: 'tune', when: anySel, run: () => { const s = ST.sel; if (s.kind === 'item') { openItem(s.id, 'far', ST.pickRow || {}); ST.pickRow = null; } // at the row that was pointed at
     else if (selIds('seg').length) ACT.cardSeg(data({ id: selIds('seg')[0] })); else ACT.selProps(); } },
  { id: 'delete', title: () => { const r = deleteRule(); return r ? r.words(curH()) : 'Delete, or take off'; }, icon: 'delete', danger: true, when: inH(h => { const r = deleteRule(); return !r ? NEED.sel : r.can ? r.can(h) : true; }), run: () => ACT.delSel() }, // what goes: studio-delete.js
  { id: 'turnLeft', title: 'Turn the branch left', icon: 'rotate_left', when: anySel, run: () => turnSelected(-15) },
  { id: 'turnRight', title: 'Turn the branch right', icon: 'rotate_right', when: anySel, run: () => turnSelected(15) },
  { id: 'bendHere', title: 'Corner in the middle of the bundle', icon: 'turn_slight_right', when: onSeg, run: () => segBend(selIds('seg')[0]) },
  { id: 'straighten', title: 'Straighten the bundle', icon: 'horizontal_rule', when: inH(h => { const s = selSeg(); return !s ? NEED.seg : (topo(h).segs[s].bends || []).length ? true : 'This bundle has no corner'; }), run: () => NAV.straight(selSeg()) },
  { id: 'tidy', title: 'Tidy the whole drawing', icon: 'auto_fix_normal', when: inH(), run: () => ACT.tidy() },
  { id: 'bundle', title: 'Bundle', hint: 'Draw a bundle: click, click', icon: 'polyline', tool: 'bundle', when: inH(), run: () => pickTool('bundle') },
  { id: 'cutHere', title: 'Cut the selected bundle…', icon: 'content_cut', when: onSeg, run: () => ACT.segCut(data({ id: selIds('seg')[0] })) },
  { id: 'protection', title: 'Of what is selected…', hint: 'Protection: conduit, braid, shrink, tape, none', icon: 'shield', when: inH(() => selSeg() ? true : NEED.seg), run: at => coverMenu(at.x, at.y) },
  { id: 'sheetMore', title: 'Selected table: one column more', icon: 'view_column_2', when: onSheetTable(), run: () => NAV.tabDo('tabCols', selTable(), 1) },
  { id: 'sheetLess', title: 'Selected table: one column fewer', icon: 'view_agenda', when: onSheetTable(), run: () => NAV.tabDo('tabCols', selTable(), -1) },
  { id: 'sheetAuto', title: 'Selected table: back to where there is room', icon: 'auto_awesome', when: onSheetTable((h, id) => sheetSet(h, id).x !== undefined ? true : 'dcad places it already'), run: () => NAV.tabDo('tabAuto', selTable()) },
  { id: 'newHarness', title: 'New, empty harness', icon: 'add', run: () => ACT.newHarness() },
  { id: 'genAll', title: 'Generate from the schematic', icon: 'auto_awesome', when: () => suggestions().length ? true : 'Every part and wire is in a harness', run: () => ACT.genAll() },
  { id: 'settings', title: 'Settings…', icon: 'settings', when: inH(), run: () => ACT.settings() },
  { id: 'rename', title: 'Rename', icon: 'edit', when: anyH, run: () => { ST.nav = 'harnesses'; NAV.rename(ST.h); } },
  { id: 'colour', title: 'Colour', icon: 'palette', when: anyH, sub: () => HARNESS_COLORS.map(c => ({ title: '', svg: `<i class="mswatch" style="background:${c}"></i>`, on: harness(ST.h).color === c, run: () => NAV.colour(ST.h, c) })) },
  { id: 'merge', title: 'Merge into', icon: 'merge', when: inH(h => S.harnesses.some(o => o.id !== h && o.topology) ? true : 'There is no other harness'), sub: () => S.harnesses.filter(o => o.id !== curH() && o.topology).map(o => ({ title: esc(o.tag + ' ' + o.name), icon: 'merge', run: () => NAV.merge(curH(), o.id) })) },
  { id: 'deleteHarness', title: () => ST.h && harness(ST.h) ? 'Delete ' + htag(ST.h) : 'Delete the harness', icon: 'delete', danger: true, when: () => ST.h && harness(ST.h) ? true : NEED.h, run: () => NAV.remove(ST.h) },
  { id: 'addWired', title: 'Add every part wired to it', icon: 'playlist_add', when: inH(h => frontier(h).length ? true : 'All parts wired to it are on it'), run: () => ACT.addAllWired() },
  { id: 'moveTo', title: 'Move it to', icon: 'drive_file_move', when: onPart((k, h) => itemKind(k) !== 'connector' ? 'Only a connector is moved' : S.harnesses.some(o => o.id !== h && o.topology) ? true : 'There is no other harness'), sub: () => S.harnesses.filter(o => o.id !== curH() && o.topology).map(o => ({ title: esc(o.tag + ' ' + o.name), icon: 'drive_file_move', run: () => NAV.moveTo(selPart(), curH(), o.id) })) },
  { id: 'autoFill', title: 'Fill in where only one fits', icon: 'auto_fix', when: inH(h => openChoices(h).auto ? true : 'Nothing left with only one that fits'), run: () => ACT.autoFill() },
  { id: 'rechoose', title: 'Choose again what no longer fits', icon: 'published_with_changes', when: inH(h => openChoices(h).bad.length ? true : 'Every chosen part fits'), run: () => ACT.rechoose() },
  { id: 'todo', title: 'What is left to do', icon: 'checklist', when: inH(), run: () => { ST.sel = null; ST.tabs.harness = 'todo'; render(); } },
  { id: 'overview', title: 'Overview of the machine', icon: 'account_tree', run: () => ACT.overview() },
  { id: 'schematic', title: () => selPart() ? 'Show the part on the schematic' : 'Show it on the schematic', icon: 'schema', when: () => ST.h && harness(ST.h) ? true : NEED.h, run: () => { const k = selPart(); if (k && !k.startsWith('cab:')) NAV.partSchematic(k); else NAV.schematic(ST.h); } },
  { id: 'nextHarness', title: 'Next harness', icon: 'keyboard_arrow_down', when: () => S.harnesses.length ? true : 'No harness yet', run: () => stepHarness(1) },
  { id: 'prevHarness', title: 'Harness before', icon: 'keyboard_arrow_up', when: () => S.harnesses.length ? true : 'No harness yet', run: () => stepHarness(-1) },
  { id: 'lengths', title: 'Type them on the drawing', icon: 'straighten', when: inH(h => Object.values(topo(h).segs).some(s => s.check) ? true : 'Every length is typed'), run: () => ACT.lengths() },
  { id: 'lengthOf', title: 'Length of the selected bundle', icon: 'straighten', when: onSeg, run: () => ACT.segLenAct(data({ id: selIds('seg')[0] })) },
  { id: 'lenTable', title: 'Table of lengths', icon: 'table_rows', when: inH(), on: () => !!ST.lenTable, run: () => ACT.lenTable() },
  { id: 'branch', title: 'Where a shared signal branches', icon: 'call_split', when: onPart(k => pinsShared(k).length ? true : 'No signal is shared at this part'), sub: () => pinsShared(selPart()).map(q => ({ title: esc(q) + ' · wires ' + runsAt(q).map(esc).join(', '), icon: 'call_split', run: () => branchMenu(runsAt(q)[0], q, data({})) })) },
  { id: 'markPart', title: 'Wires of the selected part', icon: 'ink_highlighter', when: onPart(), hint: 'The lines of its wires, from pin to pin', on: () => { const n = selPart() ? partWires(selPart()) : []; return n.length > 0 && n.every(isMarked); }, run: () => { const n = partWires(selPart()); ACT.markPart(data({ nums: n.join(','), on: n.every(isMarked) ? '' : '1' })); } },
  { id: 'markHarness', title: 'Every wire of the harness', icon: 'ink_highlighter', when: inH(), on: () => !!curH() && wiresOfH(curH()).every(w => isMarked(w.num)), run: () => NAV.mark(curH()) },
  { id: 'markEach', title: 'A colour for each', icon: 'palette', when: () => ST.marks.size > 1 ? true : 'Mark two wires or more first', run: () => ACT.markEach() },
  { id: 'markClear', title: 'Clear the marks', icon: 'ink_eraser', when: () => ST.marks.size ? true : 'No wire is marked', run: () => ACT.markClear() },
  { id: 'fit', title: 'The harness, then the whole sheet', icon: 'fit_screen', when: inH(), run: () => ACT.fit() },
  { id: 'tableOf', title: () => selPart() ? 'Table of ' + label(selPart()) : 'Table of the selected part', icon: 'table_chart', when: onPart(), on: () => !!selPart() && tableOn(curH(), selPart()), stay: true, run: () => ACT.tableOf(data({ id: selPart() })) },
  { id: 'columns', title: 'Columns of the tables', icon: 'view_column', when: inH(), sub: () => TABLE_COLS.map(c => ({ title: esc(c.title), on: colOn(curH(), c), stay: true, run: () => { setCol(curH(), c, !colOn(curH(), c)); render(); } })) },
  { id: 'hideKind', title: () => { const g = selKind(); return g ? `Hide every ${kindName(g.kind).toLowerCase()}` : 'Hide the selected kind'; }, icon: 'visibility_off', when: inH(() => selKind() ? true : 'Click a protection, a clip or a label first'), run: () => NAV.kindEye(selKind().kind) },
  { id: 'showAll', title: 'Show everything', icon: 'visibility', when: inH(), stay: true, run: () => NAV.showAll(true) },
  { id: 'showNone', title: 'Only the harness', icon: 'conversion_path', when: inH(), stay: true, run: () => NAV.showAll(false) },
  { id: 'mm2', title: 'mm²', on: () => !awg(), stay: true, run: () => NAV.wireSize('mm2') },
  { id: 'awg', title: 'AWG', on: () => awg(), stay: true, run: () => NAV.wireSize('awg') },
  { id: 'paper', title: () => curH() ? 'Paper: ' + paperOf(curH()) : 'Paper', icon: 'description', when: inH(), sub: () => Object.keys(PAPERS).map(id => { const mm = letterOn(curH(), id); return { title: id + (mm ? `<span class="mk2">letters ${mm.toFixed(1)} mm${mm < 1.5 ? ', small' : ''}</span>` : ''), on: paperOf(curH()) === id, run: () => NAV.paper(id) }; }) },
  { id: 'titleBlock', title: 'Title block…', icon: 'edit_note', when: inH(), run: () => ACT.titleBlock() },
  { id: 'printMarked', title: 'Marked wires…', icon: 'ink_highlighter', when: inH(h => wiresOfH(h).some(w => ST.marks.has(w.num)) ? true : 'Mark wires first: Wiring'), run: () => openMarkSheet(curH()) },
  { id: 'printOverview', title: 'All harnesses of the machine…', icon: 'account_tree', run: () => openSheet('overview') },
  { id: 'printAll', title: 'Print all of this harness', icon: 'print', when: () => ST.h && harness(ST.h) ? true : NEED.h, run: () => { openSheet(); ACT.printAll(); } },
];
// tools, things to show and prints are lists of their own: whatever is in them is a command too
function allCommands() {
  const t = TOOLS.map(x => ({ id: 'tool:' + x.id, fam: x.fam, tool: x.id, place: 'insert', title: { cut: 'Inline connector: cut in two harnesses', inline: 'Inline connector: service break', bend: 'Corner on a bundle', measure: 'From a distance on the machine' }[x.id] || x.name, hint: x.title, svg: x.icon, when: inH(), run: () => { if (ST.tool !== 'x:' + x.id) pickTool(x.id); }, on: x.fam === 'table' ? () => !!curH() && onSheet(curH(), x.id.slice(4)) : undefined }));
  const s = SHOW.map(x => ({ id: 'show:' + x.id, fam: 'show', place: 'view', title: x.title, icon: x.id === 'tables' ? 'table_chart' : '', when: x.get ? undefined : inH(), on: () => showGet(x), stay: true, run: () => { showSet(x, !showGet(x)); render(); } }));
  const p = PRINTS.map(x => ({ id: 'print:' + x.id, fam: 'print', place: 'output', title: x.title + '…', icon: x.icon, when: () => !ST.h || !harness(ST.h) ? NEED.h : !x.when || x.when(ST.h) ? true : 'This harness has no drawing', run: () => openSheet(x.id) }));
  return COMMANDS.concat(t, s, p);
}
const textOf = v => typeof v === 'function' ? v() : v, canRun = c => c.when ? c.when() : true, cmdOf = id => allCommands().find(c => c.id === id), nameOf = i => Array.isArray(i) ? i[0] : i, keyOf = id => (Object.entries(LAYOUT.keys).find(([, c]) => c === id) || [''])[0];
const named = new Set(JSON.stringify(LAYOUT.menus).match(/"[^"]+"/g).map(x => x.slice(1, -1)));
function expand(list) { const all = allCommands(); return list.flatMap(i => { const n = nameOf(i); if (n[0] !== '*') return [i]; return all.filter(c => c.fam === n.slice(1) && !named.has(c.id)).map(c => c.id); }); }
function menuGroups(m) { const G = m.groups.map(([t, l]) => [t, expand(l).map(cmdOf).filter(Boolean)]), there = new Set(LAYOUT.menus.flatMap(x => x.groups.flatMap(([, l]) => expand(l)))), more = allCommands().filter(c => !there.has(c.id) && (c.place || 'home') === m.id); return more.length ? G.concat([['More', more]]) : G; }
function runCommand(id, at) { const c = cmdOf(id), w = c && canRun(c); if (w !== true) { if (w) toast(w); return false; } Object.assign(at0, at || { x: innerWidth / 2 - 100, y: 120 }); if (c.sub) openSub(c, at0); else c.run(Object.assign({}, at0)); return true; }

// ---- lists: a menu, the right button, a list in a list
const MENU = { open: null, again: null, back: null, list: null };
const rowHtml = (c, i, sub, words) => { const w = sub ? true : canRun(c), on = sub ? c.on : c.on && c.on(); return `<button class="mcmd ${w === true ? '' : 'off'} ${c.danger ? 'danger' : ''}" data-cmd="${sub ? '#' + i : c.id}" title="${w === true ? '' : esc(w)}"><span class="mck ms">${on ? 'check' : ''}</span><span class="mic">${c.svg || `<span class="ms">${c.icon || ''}</span>`}</span><span class="mtx">${sub ? c.title : esc(words || textOf(c.title))}</span><span class="mk2">${c.sub ? '<span class="ms">chevron_right</span>' : esc(sub ? '' : keyOf(c.id))}</span></button>`; };
function listAt(html, x, y, cls) { const m = $('#menu'); m.innerHTML = html; m.className = 'menu mmenu ' + (cls || ''); m.hidden = false; const b = m.getBoundingClientRect(); m.style.left = Math.max(8, Math.min(x, innerWidth - b.width - 8)) + 'px'; m.style.top = Math.max(8, Math.min(y, innerHeight - b.height - 8)) + 'px'; menuBar(); }
function openMenu(id, sub) { const el = document.querySelector(`.menubar [data-menu="${id}"]`), r = el.getBoundingClientRect(), at = { x: r.left, y: r.bottom + 2 }; if (sub) { openSub(cmdOf(sub), at, () => openMenu(id), id); return; }
  Object.assign(MENU, { open: id, again: () => openMenu(id), back: null, at }); listAt(menuGroups(LAYOUT.menus.find(m => m.id === id)).map(([t, l]) => `<div class="mh">${esc(t)}</div>` + l.map(c => rowHtml(c)).join('')).join(''), at.x, at.y); }
function openRight(kind, title, x, y) { const l = expand(LAYOUT.right[kind]).map(i => i === '-' ? i : { c: cmdOf(nameOf(i)), words: Array.isArray(i) ? i[1] : '' }).filter(x => x === '-' || x.c && canRun(x.c) === true); Object.assign(MENU, { open: 'right', again: () => openRight(kind, title, x, y), back: null, at: { x, y } });
  listAt(`<div class="mh">${esc(title)}</div>` + l.map((x, i) => x === '-' ? i && i < l.length - 1 ? '<div class="msep"></div>' : '' : rowHtml(x.c, 0, false, x.words)).join(''), x, y); }
function openSub(c, at, back, open) { Object.assign(MENU, { open: open || 'right', again: () => openSub(c, at, back, open), back: back || null, list: c.sub(), at }); listAt(`<button class="mcmd mback" data-cmd="<">${back ? '<span class="ms">chevron_left</span>' : ''}<span class="mtx">${esc(textOf(c.title))}</span></button><div class="msep"></div>` + MENU.list.map((x, i) => rowHtml(x, i, true)).join(''), at.x, at.y, c.id === 'colour' ? 'mcols' : ''); }
function closeMenu() { if (!MENU.open) return; Object.assign(MENU, { open: null, again: null, back: null }); $('#menu').hidden = true; $('#menu').className = 'menu'; menuBar(); }
function menuBar() { const n = hiddenCount(); $('#menubar').innerHTML = LAYOUT.menus.map(m => `<button data-menu="${m.id}" class="${MENU.open === m.id ? 'on' : ''}">${m.title}${m.id === 'view' && n ? ` <b class="hidn">${n} hidden</b>` : ''}</button>`).join('') + '<span class="sp"></span><span class="mfind"><span class="ms">search</span><input id="cmdFind" placeholder="Find a command ( / )" autocomplete="off"></span>'; }
function findCommands(q) { // the same table, by its words
  const low = q.trim().toLowerCase(), all = LAYOUT.menus.flatMap(m => menuGroups(m).flatMap(([t, l]) => l.map(c => ({ c, where: m.title + ' ▸ ' + t })))), hit = low ? all.filter(x => low.split(/\s+/).every(w => (textOf(x.c.title) + ' ' + (x.c.hint || '') + ' ' + x.where).toLowerCase().includes(w))).slice(0, 12) : []; MENU.open = null; if (!low) { $('#menu').hidden = true; return; }
  const m = $('#menu'), r = $('#cmdFind').getBoundingClientRect(); m.className = 'menu mmenu'; m.innerHTML = hit.length ? hit.map(x => `<div class="mfrom">${rowHtml(x.c)}<i>${esc(x.where)}</i></div>`).join('') : '<div class="mh">No command has these words</div>'; m.hidden = false; const b = m.getBoundingClientRect(); m.style.left = Math.min(r.left - 20, innerWidth - b.width - 8) + 'px'; m.style.top = r.bottom + 6 + 'px';
}
function pickRow(btn) {
  const id = btn.dataset.cmd, at = Object.assign({}, MENU.at || at0); if (id === '<') { if (MENU.back) MENU.back(); return; } if (id[0] === '#') { const x = MENU.list[+id.slice(1)], again = MENU.again; if (!x.stay) closeMenu(); x.run(at); if (x.stay) again(); return; }
  const c = cmdOf(id), w = canRun(c), { open, again } = MENU; if (w !== true) { toast(w); return; } if (c.sub) { openSub(c, at, again, open); return; } if (!c.stay || !again) { closeMenu(); $('#menu').hidden = true; } Object.assign(at0, at); c.run(at); if (c.stay && again) again();
}

// ---- the bar above the drawing, the tray, the small bar: buttons of the same commands
const btnHtml = (i, cls, lit) => { const c = cmdOf(nameOf(i)); if (!c) return ''; const k = keyOf(c.id), t = textOf(c.title), words = Array.isArray(i) ? i[1] : '', pic = Array.isArray(i) && i[2]; return `<button class="${cls} ${c.on && c.on() ? lit : ''}" data-cmd="${c.id}" title="${esc((c.hint ? c.hint : t) + (k ? ' (' + k + ')' : ''))}">${!pic && c.svg || `<span class="ms">${pic || c.icon || 'circle'}</span>`}${esc(words)}</button>`; };
EXT.toolbar.push(() => LAYOUT.bar.map(i => btnHtml(i, 'tb', 'on2')).join(''));
EXT.overCanvas.push(h => { const now = armed(), one = i => { if (i === '-') return '<i></i>'; const n = nameOf(i), words = Array.isArray(i) ? i[1] : null; let c = null, F = null; if (n[0] === '*') { const f = n.slice(1), l = TOOLS.filter(t => t.fam === f); if (!l.length) return ''; F = FAMS[f]; c = cmdOf('tool:' + (l.find(t => t.id === famNow[f]) || l[0]).id); } else c = cmdOf(n); if (!c || !c.tool) return ''; const on = F ? now && now.fam === c.fam : ST.tool === c.tool || ST.tool === 'x:' + c.tool; return toolButton(c.tool, c.svg || `<span class="ms">${c.icon}</span>`, words || textOf(c.title), (F ? F.title : c.hint || textOf(c.title)) + (c.svg ? ' - drag it onto the harness, or pick it and click' : ''), on, keyOf(c.id)); };
  return `<div class="tray" id="tray">${LAYOUT.tray.map(one).join('')}</div>` + (now && now.fam ? toolChoices(h, now) : ''); });
const selType = s => cornerNow() ? 'corner' : tableNow() ? 'endTable' : s.kind === 'item' ? 'part' : s.kind === 'seg' ? 'bundle' : s.kind === 'node' ? 'breakout' : { seg: 'bundles', prot: 'protection', thing: 'thing', sheet: 'sheetTable' }[s.what];
const selTitle = s => { const n = s.kind === 'group' ? s.ids.length : 1, g = selKind(); return cornerNow() ? 'Corner' : tableNow() ? 'Table of ' + label(s.id) : s.kind === 'item' ? label(s.id) : s.kind === 'seg' ? 'Bundle' : s.kind === 'node' ? 'Breakout' : s.what === 'seg' ? n + ' bundles' : s.what === 'sheet' ? tableOf(s.ids[0]).title : (g ? kindName(g.kind) : 'Selected') + (n > 1 ? ' · ' + n : ''); };
const smallBar = s => { const l = (LAYOUT.small[selType(s)] || []).filter(i => { const c = cmdOf(nameOf(i)); return c && canRun(c) === true; }); return l.length ? (s.kind === 'group' ? `<span class="mbt">${esc(selTitle(s))}</span>` : '') + l.map(i => btnHtml(i, '', 'lit')).join('') : ''; };

// ---- the right button: it picks what is under it, then the list for that kind of thing
document.addEventListener('contextmenu', e => {
  const q = s => e.target.closest && e.target.closest(s), row = q('.pitem[data-item]'), hr = q('[data-hrow]'), svg = q('#svg'), h = curH(), x = e.clientX, y = e.clientY; let title = null, kind = null; ST.pickRow = null; ST.part = null; if (!row && !hr && !(svg && h && ST.tool === 'select')) return; e.preventDefault(); e.stopImmediatePropagation(); closeCard();
  if (row) openHarness(row.dataset.from, row.dataset.item); else if (hr) { if (ST.h !== hr.dataset.hrow || ST.page === 'overview') openHarness(hr.dataset.hrow); kind = 'harness'; title = htag(ST.h) + ' ' + harness(ST.h).name; }
  else { const st = q('[data-sheettab]'), th = q('[data-thing]'), pr = q('[data-prot]'), tb = q('.ctable'), it = q('[data-item-on]'), sg = q('[data-seg]'), nd = e.target.dataset.node, k = tb ? tb.querySelector('[data-ttable]').dataset.ttable : it ? it.dataset.itemOn : nd && itemsAt(h, nd)[0], many = (what, id) => { if (!selIds(what).includes(id)) setSel(what, [id]); };
    if (st) ST.sel = { kind: 'group', what: 'sheet', ids: [st.dataset.sheettab] }; else if (k) { const g = q('.trg'); ST.sel = { kind: 'item', id: k }; ST.pickRow = g ? { pin: g.dataset.pin, wid: g.dataset.wid } : null; if (tb) pickPart('table'); } else if (e.target.dataset.bend) { const [id, i] = e.target.dataset.bend.split(':'); ST.sel = { kind: 'seg', id }; pickPart('corner', { i: +i }); } else if (th) many('thing', th.dataset.thing); else if (pr) many('prot', pr.dataset.prot); else if (sg) many('seg', sg.dataset.seg); else if (nd) ST.sel = { kind: 'node', id: nd }; else { kind = 'page'; title = htag(h); } render(); }
  if (!kind) { if (!ST.sel) return; kind = selType(ST.sel); title = selTitle(ST.sel); } if (LAYOUT.right[kind]) openRight(kind, title, x, y);
}, true);

// ---- the pointer and the keys
document.addEventListener('click', e => { const t = e.target.closest && e.target; if (!t) return; const mb = t.closest('.menubar [data-menu]'), b = t.closest('[data-cmd]'); if (!mb && !b) { if (MENU.open && !t.closest('#menu')) closeMenu(); return; } e.stopImmediatePropagation(); e.preventDefault(); if (mb) { if (MENU.open === mb.dataset.menu) closeMenu(); else openMenu(mb.dataset.menu); } else if (b.closest('#menu')) pickRow(b); else { closeMenu(); const r = b.getBoundingClientRect(); runCommand(b.dataset.cmd, { x: r.left, y: r.bottom + 4 }); } }, true);
document.addEventListener('pointerover', e => { const mb = MENU.open && MENU.open !== 'right' && e.target.closest && e.target.closest('.menubar [data-menu]'); if (mb && mb.dataset.menu !== MENU.open) openMenu(mb.dataset.menu); });
document.addEventListener('input', e => { if (e.target.id === 'cmdFind') findCommands(e.target.value); });
document.addEventListener('keydown', e => {
  if (e.target.id === 'cmdFind') { if (e.key === 'Enter') { const b = document.querySelector('#menu .mcmd:not(.off)'); if (b && !$('#menu').hidden) { const r = e.target.getBoundingClientRect(); e.target.value = ''; e.target.blur(); $('#menu').hidden = true; runCommand(b.dataset.cmd, { x: r.left, y: r.bottom + 6 }); } e.stopImmediatePropagation(); } else if (e.key === 'Escape') { e.target.value = ''; e.target.blur(); $('#menu').hidden = true; e.stopImmediatePropagation(); } return; }
  if (e.key === 'Escape' && MENU.open) { closeMenu(); e.stopImmediatePropagation(); return; }
  if (e.target.closest && e.target.closest('input,select,textarea')) return; if (e.key === '/' && $('#overlay').hidden) { e.preventDefault(); $('#cmdFind').focus(); return; }
  const k = e.key === 'Delete' ? 'Del' : e.key.length === 1 ? e.key.toUpperCase() : e.key, id = LAYOUT.keys[(e.ctrlKey || e.metaKey ? 'Ctrl+' : '') + (e.shiftKey ? 'Shift+' : '') + k]; if (!id || e.altKey) return;
  if (!$('#overlay').hidden && !['undo', 'redo'].includes(id)) return; e.preventDefault(); e.stopImmediatePropagation(); if (id[0] === '>') openMenu(id.slice(1)); else runCommand(id === 'tool:tab:bom' && famNow.table ? 'tool:' + famNow.table : id);
}, true);
NAV.wireSize = id => { if ((S.wireSize || 'mm2') !== id) cmd(`Wire sizes in ${id === 'awg' ? 'AWG' : 'mm²'}`, () => { S.wireSize = id; }); render(); }; // of the project: the schematic shows the same
const renderBeforeMenu = render; render = function () { renderBeforeMenu(); if (document.activeElement && document.activeElement.id === 'cmdFind') return; menuBar(); };
menuBar();
