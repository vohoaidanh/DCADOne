// Harness Studio feature S15: the thing itself opens (owner 2026-12-25: "muốn xem thông tin và thay đổi kích thước đầu cos ta
// click trực tiếp vào đó sẽ cho ra hộp thoại thao tác với mọi chức năng cần thiết"). A window beside what was clicked, drawn as
// the real thing - the face of the connector with its cavities, the stud with its rings, the cut through a bundle -, with
// everything that can be done to it. It does not block the page: a click on another thing shows that one, every change is at once on
// the drawing and is one undo step, Esc closes it. A window is one entry of CARDS - an add-on adds its own.
//   kind: { width, valid(card, h), title(card, h), html(card, h) }
'use strict';
const CARDS = {};
ST.card = null; let cardAt = null; // where the engineer dragged the window to
const CSA = [0.35, 0.5, 0.75, 1, 1.5, 2.5, 4, 6, 10, 16, 25, 35];
function openCard(kind, data, at) { // at: the client box it stands beside, or 'far': out of the way of the harness
  const was = ST.card; ST.card = Object.assign({ kind, scope: 'one' }, data); if (!was) ST.cardPos = cardAt || at || 'far'; else if (kind === 'cut') ST.cardPos = cardAt || 'far'; renderCard(true);
}
function closeCard() { if (!ST.card) return; const cut = ST.card.kind === 'cut'; ST.card = null; renderCard(); if (cut) drawGhost(curH()); }
function renderCard(place) {
  let el = $('#card'); const C = ST.card, h = curH(), K = C && CARDS[C.kind];
  if (!C || !h || !K.valid(C, h)) { if (el) el.remove(); if (C) { ST.card = null; drawGhost(h); } return; }
  if (!el) { el = document.createElement('div'); el.id = 'card'; document.body.appendChild(el); place = true; }
  const b0 = el.querySelector('.cbody'), y = b0 ? b0.scrollTop : 0; el.style.width = (K.width || 560) + 'px';
  el.innerHTML = `<div class="chead">${K.title(C, h)}<span class="sp"></span><button class="tb" data-act="cardClose" title="Close (Esc)"><span class="ms">close</span></button></div><div class="cbody">${K.html(C, h)}</div>`; el.querySelector('.cbody').scrollTop = y;
  if (!place) { const r = el.getBoundingClientRect(); if (r.bottom > innerHeight - 30) el.style.top = Math.max(40, innerHeight - 30 - r.height) + 'px'; return; }
  const W = el.offsetWidth, H = el.offsetHeight, A = ST.cardPos; if (A !== 'far' && A.fixed) { el.style.left = Math.max(8, Math.min(A.x, innerWidth - W - 8)) + 'px'; el.style.top = Math.max(40, Math.min(A.y, innerHeight - H - 30)) + 'px'; return; }
  // where it hides least of the harness: over the right panel costs nothing (the window says the same and more), the thing it is about must stay in sight
  const box = $('#canvas').getBoundingClientRect(), focus = C.kind === 'cut' ? cutBox(h, C) : A === 'far' ? null : A, things = [...document.querySelectorAll('#content .bundle, #content .conn, #content .ring')].map(q => q.getBoundingClientRect()), tables = [...document.querySelectorAll('#content .ctable')].map(q => q.getBoundingClientRect());
  const over = (q, x, y) => Math.max(0, Math.min(q.right, x + W) - Math.max(q.left, x)) * Math.max(0, Math.min(q.bottom, y + H) - Math.max(q.top, y)); let best = null;
  for (let x = box.left + 56; ; x += 40) { x = Math.min(x, innerWidth - W - 8); for (let y = box.top + 6; ; y += 40) { y = Math.min(y, Math.max(box.top + 6, box.bottom - H - 8)); const c = things.reduce((n, q) => n + over(q, x, y) * 3, 0) + tables.reduce((n, q) => n + over(q, x, y), 0) + (focus ? over(focus, x, y) * 60 + Math.hypot(x + W / 2 - (focus.left + focus.right) / 2, y + H / 2 - (focus.top + focus.bottom) / 2) * 4 : 0); if (!best || c < best.c) best = { c, x, y }; if (y >= box.bottom - H - 8) break; } if (x >= innerWidth - W - 8) break; }
  el.style.left = best.x + 'px'; el.style.top = Math.max(40, best.y) + 'px';
}
function cutBox(h, C) { const svg = $('#svg'), q = svg.createSVGPoint(), p = placeAt(h, C.sid, C.mm).p; q.x = p.x; q.y = p.y; const P = q.matrixTransform(svg.getScreenCTM()); return { left: P.x - 90, right: P.x + 90, top: P.y - 60, bottom: P.y + 60 }; }
EXT.after.push(() => renderCard());

// ---- one wire end: the wire (its line, colour and size) and the parts that take it
const sizeRange = p => (p.od ? 'Ø ' : '') + takes(p)[0] + '–' + takes(p)[1] + (p.od ? ' mm' : ' mm²');
function rangeBar(part, all, csa) { // where the wire's size lies in what the part takes
  const v0 = sizeFor(part, csa), lo = Math.log(Math.min(...all.map(p => takes(p)[0]), v0) * .8), hi = Math.log(Math.max(...all.map(p => takes(p)[1]), v0) * 1.25), at = v => (Math.log(v) - lo) / (hi - lo) * 100, ok = fits(part, { csa });
  return `<div class="rng"><i style="left:${at(takes(part)[0])}%;width:${Math.max(3, at(takes(part)[1]) - at(takes(part)[0]))}%"></i><b class="${ok ? '' : 'no'}" style="left:${at(v0)}%"></b></div>`;
}
const PIC = { ring: '<svg viewBox="0 0 64 30" class="tpic"><circle cx="17" cy="15" r="12"/><circle cx="17" cy="15" r="5.5" class="h"/><path d="M28 11h8l3-3h13v14H39l-3-3h-8z"/><path d="M43 8v14M48 8v14" class="l"/><path d="M52 15h12" class="wr"/></svg>',
  P: '<svg viewBox="0 0 64 30" class="tpic"><path d="M2 13l4-1h20v6H6l-4-1z"/><path d="M26 9h9v12h-9zM35 11h5l2-2h11v12H42l-2-2h-5z"/><path d="M45 9v12M49 9v12" class="l"/><path d="M53 15h11" class="wr"/></svg>',
  S: '<svg viewBox="0 0 64 30" class="tpic"><path d="M4 9h22v12H4z"/><path d="M4 13h12v4H4z" class="h"/><path d="M26 9h9v12h-9zM35 11h5l2-2h11v12H42l-2-2h-5z"/><path d="M45 9v12M49 9v12" class="l"/><path d="M53 15h11" class="wr"/></svg>',
  seal: '<svg viewBox="0 0 64 30" class="tpic sl"><path d="M16 7h6v3h4V7h6v3h4V7h6v16h-6v-3h-4v3h-6v-3h-4v3h-6z"/><path d="M4 15h12M42 15h18" class="wr"/></svg>' };
function partCards(kind, pic, all, cur, csa) {
  return `<div class="pcards">${all.slice().sort((a, b) => fits(b, { csa }) - fits(a, { csa })).map(p => { const ok = fits(p, { csa }), v = sizeFor(p, csa), on = cur === p.id; return `<button class="pcard ${on ? 'on' : ''} ${ok ? '' : 'nofit'}" ${ok ? '' : 'disabled'} data-act="cardPart" data-kind="${kind}" data-id="${on ? '' : p.id}" title="${on ? 'Chosen - click to take it off' : ok ? 'Put it on' : ''}">${PIC[pic]}<span class="pt">${esc(p.name.split(',')[0])}</span><span class="ps">${sizeRange(p)}</span>${rangeBar(p, all, csa)}<span class="pf">${ok ? on ? 'on the wire' : 'fits' : v > takes(p)[1] ? 'too small for ' + (p.od ? 'Ø ' : '') + v : 'too large for ' + (p.od ? 'Ø ' : '') + v}</span></button>`; }).join('')}</div>`;
}
function wireBox(w) {
  const cab = cableOfWire(w), m = isMarked(w.num), at = [w.a, w.b].flatMap(p => { const q = pinText(p); return runsAt(q).length > 1 ? [q] : []; }), r = runFrom(w.num), P = at[0] || (r && [r.from, r.to].find(q => runsAt(q).length > 1));
  return `<div class="wbox"><div class="wbar" style="background:${WIRE_RGB[w.color] || '#ccc'}"></div><div class="row"><b class="mono wn">${esc(w.num)}</b><span class="mono dim">${esc(pinText(w.a))} → ${esc(pinText(w.b))}</span>${w.signal ? `<span class="chip">${esc(w.signal)}</span>` : ''}</div>
    <div class="row wf">${cab ? `<span>${esc(w.color)} · ${w.csa} mm², a core of cable ${esc(cab.tag)}</span>` : `<label>Size <select data-cc="csa" data-num="${esc(w.num)}">${[...new Set([...CSA, w.csa])].sort((a, b) => a - b).map(v => `<option ${v === w.csa ? 'selected' : ''}>${v}</option>`).join('')}</select> mm²</label><label>Colour <select data-cc="color" data-num="${esc(w.num)}">${Object.keys(WIRE_RGB).filter(c => c !== 'SH').map(c => `<option ${c === w.color ? 'selected' : ''}>${c}</option>`).join('')}</select></label>`}
    <span class="sp"></span><button class="btn ${m ? 'lit' : ''}" data-act="markWire" data-num="${esc(w.num)}" title="Its line on the drawing, from pin to pin"><span class="ms">${m ? 'visibility' : 'visibility_off'}</span>${m ? 'Line shown' : 'Show its line'}</button>${P ? `<button class="btn" data-act="branchAt" data-num="${esc(w.num)}" data-pin="${esc(P)}" title="Its signal is shared: choose where it branches"><span class="ms">call_split</span>Branch at… ▾</button>` : ''}</div></div>`;
}
const scopeBar = (n, what) => n > 1 ? `<div class="scope">Choose for <button class="${ST.card.scope === 'one' ? 'on' : ''}" data-act="cardScope" data-id="one">this one</button><button class="${ST.card.scope === 'one' ? '' : 'on'}" data-act="cardScope" data-id="same">all ${n} ${what}</button></div>` : '';

// ---- a connector: its face, a cavity of it
const likeCavity = (h, H, csa) => connectorsOf(h).flatMap(k => { const G = LIB.housings[chartOf(k).housing]; return G && G.term === H.term ? chartRows(h, k).filter(r => r.w && r.w.csa === csa).map(r => ({ k, r })) : []; });
function faceSvg(h, k, pin) {
  const rows = chartRows(h, k), H = LIB.housings[chartOf(k).housing], n = Math.max(rows.length, 2), per = n <= 3 ? n : Math.ceil(n / 2), lines = Math.ceil(n / per), spot = i => { const y = Math.floor(i / per), x = y % 2 ? per - 1 - (i % per) : i % per; return { x: ST.faceMate ? per - 1 - x : x, y }; }, // the library gives the face of each housing; here: numbered round it
     CW = 44, CH = 56, W = per * CW + 24, HH = lines * CH + 20;
  let g = `<rect x="1" y="7" width="${W}" height="${HH}" rx="12" class="fb"/><rect x="${W / 2 - 16}" y="1" width="32" height="7" rx="2" class="fl"/>`;
  rows.forEach((r, i) => { const x = 13 + CW / 2 + spot(i).x * CW, y = 32 + spot(i).y * CH, w = r.w, bad = H && w && (r.termBad || r.sealBad || (!r.term && !r.termOpts.length)), ok = w && r.term && !bad && (r.seal || !r.sealOpts.length || H.seal !== 'single');
    g += `<g class="cv ${pin === r.pin ? 'on' : ''} ${bad ? 'bad' : w ? ok ? 'ok' : 'todo' : 'none'}" data-act="cardPin" data-id="${r.pin}"><title>${w ? `Cavity ${r.pin}: wire ${esc(w.num)}, ${esc(w.color)} ${w.csa} mm²${ok ? '' : bad ? ', no part fits' : ', to choose'}` : `Cavity ${r.pin}: ${r.plug ? 'a plug' : 'empty'}`}</title><circle cx="${x}" cy="${y}" r="15" class="cr"/>${w ? `<circle cx="${x}" cy="${y}" r="9.5" style="fill:${WIRE_RGB[w.color] || '#ccc'}" class="cw"/>${r.term ? `<circle cx="${x}" cy="${y}" r="3.6" class="ct"/>` : ''}` : `<path d="M${x - 5},${y - 5}l10,10M${x + 5},${y - 5}l-10,10" class="cx"/>`}<text x="${x - 17}" y="${y - 11}" class="cn">${r.pin}</text><text x="${x}" y="${y + 26}" class="cl">${w ? esc(w.num) : r.plug ? 'plug' : ''}</text></g>`; });
  return `<svg viewBox="0 0 ${W + 2} ${HH + 8}" style="width:${Math.min(270, (W + 2) * 1.05)}px" class="face">${g}</svg>`;
}
// its tabs: an add-on adds one more to CARD_TABS.connector { id, title, html(card, h) }
const CARD_TABS = { connector: [
  { id: 'cav', title: 'Cavities', html: (C, h) => cavityTab(C, h) },
  { id: 'wires', title: 'Wires', html: (C, h) => wiresTab(C, h) },
  { id: 'table', title: 'Table on the drawing', html: (C, h) => tableTab(C, h) },
] };
CARDS.connector = {
  width: 640, valid: (C, h) => !!nodeOfItem(h, C.k), title: C => `<span class="ms">power</span><b class="mono">${esc(label(C.k))}</b><span class="dim">${esc(itemDesc(C.k))} · ${esc(placeName(C.k))}</span>`,
  html: (C, h) => { const T = CARD_TABS.connector, now = T.find(t => t.id === C.tab) || T[0], N = itemNeeds(h, C.k); return `<div class="ctabs">${T.map(t => `<button class="${t === now ? 'on' : ''}" data-act="cardTab" data-id="${t.id}">${t.title}</button>`).join('')}</div>${need(N.todo, N.err)}${now.html(C, h)}`; },
};
function cavityTab(C, h) {
    const k = C.k, c = chartOf(k), H = LIB.housings[c.housing], opts = LIB.mating[k] || [], rows = chartRows(h, k), r = rows.find(x => x.pin === C.pin) || rows.find(x => x.w) || rows[0]; C.pin = r && r.pin;
    const leftSide = `<div class="cleft">${faceSvg(h, k, C.pin)}<button class="link" data-act="cardFlip" title="Turn it round">Seen from the ${ST.faceMate ? 'mating' : 'wire'} side ⇄</button>
      ${H ? `<div class="hsel"><b>${esc(H.name)}</b><span class="dim">${[H.lock, H.seal === 'mat' ? 'sealed by the housing' : H.seal === 'single' ? 'a seal on each wire' : 'unsealed'].filter(Boolean).map(esc).join(' · ')}</span><button class="link" data-act="cardHousing" data-id="">change</button></div>` : `<div class="hsel"><b>Housing: click the one that goes on it</b>${opts.map(id => `<button class="btn primary" data-act="cardHousing" data-id="${id}">${esc(LIB.housings[id].name)}</button>`).join('') || '<span class="dim">No mating part known</span>'}</div>`}</div>`;
    let rightSide;
    if (!r || !r.w) rightSide = `<div class="ctitle">Cavity ${esc(C.pin || '-')}</div><div class="lnote" style="padding:4px 0">${r && r.plug ? `Empty: closed with a ${esc(H.plug)}.` : 'Empty.'}</div>`;
    else { const n = H ? likeCavity(h, H, r.w.csa).length : 0, i = rows.filter(x => x.w), at = i.indexOf(r);
      rightSide = `<div class="ctitle">Cavity ${esc(r.pin)}<span class="sp"></span><button class="tb" data-act="cardPin" data-id="${i[(at + i.length - 1) % i.length].pin}" title="The cavity before"><span class="ms">chevron_left</span></button><button class="tb" data-act="cardPin" data-id="${i[(at + 1) % i.length].pin}" title="The next cavity"><span class="ms">chevron_right</span></button></div>${wireBox(r.w)}`
        + (!H ? '<div class="lnote" style="padding:8px 0">Choose the housing first: it says which terminals go in.</div>' : scopeBar(n, `like it in ${htag(h)} (${r.w.csa} mm²)`)
          + `<div class="psec">Terminal</div>${partCards('term', H.term.endsWith('P') ? 'P' : 'S', LIB.terminals[H.term], r.term, r.w.csa)}${r.termOpts.length ? '' : `<div class="need err"><span class="ms">error</span>No terminal of this housing takes ${r.w.csa} mm²: a smaller wire, or a larger cavity</div>`}`
          + (H.seal === 'single' ? `<div class="psec">Wire seal</div>${partCards('seal', 'seal', LIB.seals[H.sealFam], r.seal, r.w.csa)}` : '')); }
    return `<div class="ccols">${leftSide}<div class="cright">${rightSide}</div></div>` + (openChoices(h).auto ? `<div class="cfoot"><button class="btn" data-act="autoFill"><span class="ms">auto_fix</span>Fill in every part of ${esc(htag(h))} where only one fits</button></div>` : '');
}
function wiresTab(C, h) { // every wire of it: which lines the drawing shows, its colour, where it goes
  const rows = tableRows(h, C.k), nums = [...new Set(rows.map(r => r.w.num))], all = nums.length && nums.every(isMarked), rs = routes(h);
  return `<div class="row" style="padding-bottom:8px"><span>Lines on the drawing, from pin to pin:</span><button class="btn" data-act="markPart" data-nums="${esc(nums.join(','))}" data-on="1" ${all ? 'disabled' : ''}>Show all</button><button class="btn" data-act="markPart" data-nums="${esc(nums.join(','))}" data-on="" ${nums.some(isMarked) ? '' : 'disabled'}>Hide all</button><span class="sp"></span><span class="dim">Not on the harness sheet</span></div>
    <table class="wt"><thead><tr><th>Line</th><th></th><th>Cav</th><th>Wire</th><th>Colour</th><th>mm²</th><th>Terminal</th><th>Goes to</th><th>Cut mm</th></tr></thead><tbody>${rows.map(r => { const w = r.w, on = isMarked(w.num), cv = (chartOf(C.k).cav || {})[r.pin] || {}, rt = rs.find(x => x.w.id === w.id) || {}; return `<tr class="${on ? 'hi' : ''}" data-act="markWire" data-num="${esc(w.num)}"><td><span class="ms" style="font-size:18px;color:var(--accent-ink)">${on ? 'check_box' : 'check_box_outline_blank'}</span></td><td>${on ? `<button class="msw s" data-act="markOne" data-num="${esc(w.num)}" style="background:${markColour(w.num)}" title="Colour of this line"></button>` : ''}</td><td class="mono">${esc(r.pin)}</td><td class="mono"><b>${esc(w.num)}</b></td><td><span class="swc" style="background:${WIRE_RGB[w.color] || '#ccc'}"></span>${esc(w.color)}</td><td>${w.csa}</td><td><button class="link" data-act="cardCav" data-id="${esc(r.pin)}">${cv.term ? esc(termById(cv.term).short) : 'choose'}</button></td><td class="mono">${esc(r.to)}</td><td class="mono">${rt.cut ? rt.cut + (rt.check ? ' ?' : '') : '-'}</td></tr>`; }).join('')}</tbody></table>`;
}
function tableTab(C, h) { // what the shop reads on the print
  const t = topo(h), off = (t.noTable || {})[C.k], moved = t.tables && t.tables[C.k];
  return `<label class="mchk" style="font-weight:600"><input type="checkbox" data-cc="tableOn" ${off ? '' : 'checked'}> This connector has its table on the drawing</label><div class="row" style="padding:8px 0 2px"><button class="btn" data-act="cardTableHome" ${moved ? '' : 'disabled'}>Put it back where dcad places it</button><span class="dim">Drag the table to move it</span></div>
    <div class="psec">Columns, in every table of the drawings</div><div class="colpick">${TABLE_COLS.map((c, i) => `<label class="mchk"><input type="checkbox" data-cc="col" data-i="${i}" ${c.on ? 'checked' : ''}> ${esc(c.title)}</label>`).join('')}</div>`;
}
// ---- a stud or a ground point: the rings on it, those of other harnesses too
CARDS.ring = {
  width: 620, valid: (C, h) => !!nodeOfItem(h, C.k) && ringEnds(h).some(e => e.item === C.k), title: C => `<span class="ms">radio_button_checked</span><b class="mono">${esc(label(C.k))}</b><span class="dim">${esc(itemDesc(C.k))} · ${esc(placeName(C.k))}</span>`,
  html: (C, h) => {
    const ends = ringEnds(h).filter(e => e.item === C.k), e = ends.find(x => x.w.id === C.wid) || ends[0], others = itemWires(C.k).filter(w => !ends.some(x => x.w.id === w.id)), N = itemNeeds(h, C.k); C.wid = e.w.id;
    const all = [...others.map(w => ({ w, other: wireHarness(w).h })), ...ends.map(x => ({ w: x.w, e: x }))], H = all.length * 26 + 66;
    const pic = `<svg viewBox="0 0 230 ${H}" class="face" style="width:230px"><rect x="66" y="10" width="28" height="${H - 24}" rx="3" class="stud"/>${Array.from({ length: Math.floor((H - 30) / 7) }, (x, i) => `<path d="M66,${17 + i * 7}h28" class="thr"/>`).join('')}<rect x="48" y="16" width="64" height="16" rx="3" class="nut"/><rect x="24" y="${H - 18}" width="112" height="14" class="plate"/>
      ${all.map((x, i) => { const y = 38 + i * 26, on = x.e === e, st = x.other ? 'oth' : S.rings && S.rings[x.e.key] ? 'ok' : x.e.opts.length ? 'todo' : 'bad'; return `<g class="rg ${st} ${on ? 'on' : ''}" ${x.other ? '' : `data-act="cardWire" data-id="${x.w.id}"`}><title>${x.other ? `Wire ${esc(x.w.num)}, of ${esc(htag(x.other))}` : `Wire ${esc(x.w.num)}: ${st === 'ok' ? esc(ringById(S.rings[x.e.key]).name) : 'to choose'}`}</title><rect x="50" y="${y}" width="60" height="12" rx="3" class="r1"/><rect x="110" y="${y + 1}" width="26" height="10" class="r1"/><rect x="136" y="${y + 3}" width="40" height="6" style="fill:${WIRE_RGB[x.w.color] || '#ccc'}" class="cw"/><text x="182" y="${y + 10}" class="cl2">${esc(x.w.num)}${x.other ? ' · ' + esc(htag(x.other)) : ''}</text></g>`; }).join('')}</svg>`;
    const n = ends.filter(x => x.w.csa === e.w.csa).length, sizes = LIB.rings.filter(r => r.stud === e.stud);
    return need(N.todo, N.err) + `<div class="ccols"><div class="cleft">${pic}<div class="cap2">Stud ${esc(e.stud)} · click a ring</div></div><div class="cright"><div class="ctitle">Ring of wire ${esc(e.w.num)}</div>${wireBox(e.w)}${scopeBar(n, `of ${e.w.csa} mm² here`)}<div class="psec">Ring terminal for ${esc(e.stud)}</div>${partCards('ring', 'ring', sizes, (S.rings || {})[e.key], e.w.csa)}</div></div>`;
  },
};
// ---- a bundle: the cut through it
function packWires(ds) { // circles beside each other, the thickest in the middle
  const out = []; for (const d of ds) { const r = d.od / 2; if (!out.length) { out.push({ ...d, r, x: 0, y: 0 }); continue; } let best = null;
    const tryAt = (x, y) => { if (out.every(o => Math.hypot(o.x - x, o.y - y) >= o.r + r - 1e-3)) { const q = Math.hypot(x, y) + r; if (!best || q < best.q) best = { x, y, q }; } };
    for (const a of out) for (let i = 0; i < 36; i++) { const t = i * Math.PI / 18; tryAt(a.x + Math.cos(t) * (a.r + r), a.y + Math.sin(t) * (a.r + r)); }
    out.push({ ...d, r, x: best.x, y: best.y }); }
  return out;
}
function sectionSvg(h, sid, b) {
  const ws = b ? b.wires : [], cabs = [...new Set(ws.map(cableOfWire).filter(Boolean))], list = ws.filter(w => !cableOfWire(w)).map(w => ({ w, od: OD[w.csa] || 2 })).concat(cabs.map(c => ({ c, od: c.od }))).sort((a, q) => q.od - a.od), P = packWires(list), R = Math.max(3, ...P.map(p => Math.hypot(p.x, p.y) + p.r)), pr = protOf(h, sid), full = R * (pr ? 1.32 : 1.12);
  const core = (x, y, r, w) => `<g class="xs ${isMarked(w.num) ? 'on' : ''}" data-act="markWire" data-num="${esc(w.num)}"><title>Wire ${esc(w.num)}, ${esc(w.color)} ${w.csa} mm²: click for its line</title><circle cx="${x}" cy="${y}" r="${r * .95}" style="fill:${WIRE_RGB[w.color] || '#ccc'};${isMarked(w.num) ? `stroke:${markColour(w.num)}` : ''}"/>${r > R * .13 ? `<text x="${x}" y="${y + r * .32}" style="font-size:${r * .85}px;fill:${['BK', 'BN', 'BU', 'RD', 'GN', 'VT'].includes(w.color) ? '#fff' : '#1d2733'}">${esc(w.num)}</text>` : ''}</g>`;
  return `<svg viewBox="${-full} ${-full} ${full * 2} ${full * 2}" class="face xsec" style="width:200px">${pr ? `<circle r="${R * 1.2}" class="xp xp-${pr.kind}" style="stroke-width:${R * (pr.kind === 'tape' ? .08 : .16)}"/>` : ''}${P.map(p => p.w ? core(p.x, p.y, p.r, p.w) : `<circle cx="${p.x}" cy="${p.y}" r="${p.r * .97}" class="xc"/>` + coresOf(p.c).map((w, i, a) => core(p.x + Math.cos(i * 2 * Math.PI / a.length) * p.r * .5, p.y + Math.sin(i * 2 * Math.PI / a.length) * p.r * .5, p.r * .32, w)).join('')).join('')}</svg>`;
}
const datum = (h, n) => { const k = itemsAt(h, n)[0], kind = k && itemKind(k); return !k ? 'centre of the breakout' : kind === 'connector' ? `back of the ${label(k)} housing` : kind === 'gland' ? `wall at ${label(k)}` : kind === 'splice' ? `centre of ${label(k)}` : `centre of the ring on ${label(k)}`; };
CARDS.bundle = {
  width: 600, valid: (C, h) => !!topo(h).segs[C.sid], title: (C, h) => { const b = bundles(routes(h))[C.sid]; return `<span class="ms">polyline</span><b>Bundle</b><span class="dim">${b ? `Ø ${b.d} mm · ${b.n} wires` : 'no wire yet'}</span>`; },
  html: (C, h) => {
    const s = topo(h).segs[C.sid], b = bundles(routes(h))[C.sid], p = protOf(h, C.sid), segs = Object.keys(topo(h).segs).length, nums = b ? b.wires.map(w => w.num) : [], all = nums.length && nums.every(isMarked);
    return `<div class="ccols"><div class="cleft">${sectionSvg(h, C.sid, b)}<div class="cap2">Cut through it · click a wire for its line</div><button class="btn" data-act="markPart" data-nums="${esc(nums.join(','))}" data-on="${all ? '' : '1'}" ${nums.length ? '' : 'disabled'}><span class="ms">${all ? 'visibility_off' : 'visibility'}</span>${all ? 'Hide' : 'Show'} the lines of its wires</button></div>
      <div class="cright"><div class="psec" style="margin-top:0">Length</div><div class="row"><input class="biglen ${s.check ? 'open' : ''}" data-cc="len" value="${s.len}"> mm </div><div class="dim" style="padding-top:4px">from the ${esc(datum(h, s.a))} to the ${esc(datum(h, s.b))}</div>
      <div class="psec">Protection</div>${scopeBar(segs, `bundles of ${htag(h)}`)}<div class="pcards">${[['', { name: 'None' }], ...Object.entries(LIB.protections)].map(([id, x]) => `<button class="pcard sm ${(p ? p.kind : '') === id ? 'on' : ''}" data-act="cardProt" data-id="${id}">${id ? TOOL_ICONS[id] || '' : '<span class="ms">block</span>'}<span class="pt">${esc(x.name.split(',')[0].replace(' 19 mm', ''))}</span><span class="ps">${id ? x.sizes ? protSize(id, b && b.d) + ' mm' : 'half overlap' : '&nbsp;'}</span></button>`).join('')}</div>
      <div class="psec">On this bundle</div><div class="row"><button class="btn" data-act="cardCut"><span class="ms">content_cut</span>Cut here…</button><button class="btn" data-act="cardBend"><span class="ms">turn_slight_right</span>Bend</button><button class="btn" data-act="cardDel" style="color:var(--err)"><span class="ms">delete</span>Remove</button></div></div></div>`;
  },
};
// ---- a splice, a gland: its wires
CARDS.point = {
  width: 460, valid: (C, h) => !!nodeOfItem(h, C.k), title: C => `<span class="ms">${ICON[itemKind(C.k)]}</span><b class="mono">${esc(label(C.k))}</b><span class="dim">${esc(itemDesc(C.k))}</span>`,
  html: (C, h) => { const ws = itemWires(C.k).filter(w => wireHarness(w).h === h), sp = itemKind(C.k) === 'splice'; return ws.map(wireBox).join('') + (sp && ws.length === 2 ? `<div class="row" style="padding-top:6px"><button class="btn" data-act="dropSplice" data-tag="${esc(C.k.split('.')[0])}">Take it out: its two wires become one</button></div>` : ''); },
};
CARDS.cable = {
  width: 460, valid: (C, h) => cableList().some(c => c.tag === C.tag), title: C => `<span class="ms">cable</span><b class="mono">${esc(C.tag)}</b><span class="dim">${esc(cableList().find(c => c.tag === C.tag).name)}</span>`,
  html: (C, h) => { const c = cableList().find(x => x.tag === C.tag), ws = coresOf(c).filter(w => wireHarness(w).h === h), len = Math.max(0, ...routes(h).filter(r => ws.includes(r.w)).map(r => r.cut || 0)), nums = ws.map(w => w.num), all = nums.every(isMarked); return `<div class="field"><label>Outside Ø</label><span>${c.od} mm</span></div><div class="field"><label>Length</label><span>${len || '-'} mm, its longest core</span></div><div class="row" style="padding:4px 0 8px"><button class="btn" data-act="markPart" data-nums="${esc(nums.join(','))}" data-on="${all ? '' : '1'}"><span class="ms">visibility</span>${all ? 'Hide' : 'Show'} the lines of its cores</button></div>${ws.map(wireBox).join('')}`; },
};
CARDS.fixing = {
  width: 320, valid: (C, h) => !!fixOf(h, C.n), title: (C, h) => `<span class="ms">push_pin</span><b>${esc(LIB.fixings[fixOf(h, C.n)].name)}</b>`,
  html: (C, h) => `<div class="pcards">${Object.entries(LIB.fixings).map(([id, x]) => `<button class="pcard sm ${fixOf(h, C.n) === id ? 'on' : ''}" data-act="cardFix" data-id="${id}">${TOOL_ICONS[id] || ''}<span class="pt">${esc(x.name.split(',')[0])}</span></button>`).join('')}</div><div class="row" style="padding-top:8px"><button class="btn" data-act="cardFix" data-id="" style="color:var(--err)"><span class="ms">delete</span>Take it off</button></div>`,
};
// ---- the cut: where, and what becomes of the two sides; the drawing shows it at the same time (studio-tools.js)
CARDS.cut = {
  width: 480, valid: (C, h) => !!topo(h).segs[C.sid], title: (C, h) => `<span class="ms">content_cut</span><b>Cut ${esc(htag(h))} here</b>`,
  html: (C, h) => {
    const s = topo(h).segs[C.sid], P = cutPlan(h, C.sid, C.far), chips = ks => ks.slice(0, 7).map(k => `<span class="chip">${esc(label(k))}</span>`).join('') + (ks.length > 7 ? ` <span class="dim">+${ks.length - 7}</span>` : ''), tag = C.tag || nextTag('W'), end = i => P.items[i].length ? label(P.items[i][0]) : 'its open end';
    if (!P.wires.length) return '<div class="need err"><span class="ms">error</span>No wire goes through this bundle: nothing to cut</div>'; if (P.loop) return '<div class="need err"><span class="ms">error</span>The harness goes round here: a cut would not part it</div>';
    return `<div class="cutpos"><label>from the ${esc(end(0))} side<input data-cc="mm0" value="${C.mm}"> mm</label><div class="cutbar"><i style="left:${C.mm / s.len * 100}%"></i></div><label>from the ${esc(end(1))} side<input data-cc="mm1" value="${s.len - C.mm}"> mm</label></div>
      <button class="pick ${C.mode === 'split' ? 'on' : ''}" data-act="cardMode" data-id="split"><span class="ms">call_split</span><span><b>Two harnesses</b><br><span class="dim">Each is built and replaced on its own.</span><span class="sides"><span><b class="mono" style="color:${harness(h).color}">${esc(htag(h))}</b> ${chips(P.items[P.near])}</span><span><b class="mono" style="color:${farColour()}">${esc(tag)}</b> ${chips(P.items[P.far])}</span></span></span></button>${C.mode === 'split' ? `<div style="margin:-2px 0 8px 4px"><button class="link" data-act="cardSwap">The other side becomes ${esc(tag)}</button></div>` : ''}
      <button class="pick ${C.mode === 'break' ? 'on' : ''}" data-act="cardMode" data-id="break"><span class="ms">link</span><span><b>One harness, a service break</b><br><span class="dim">It opens there, both halves stay in ${esc(htag(h))}.</span></span></button>
      <div class="lnote" style="padding:6px 0">A new ${P.ways}-way inline connector takes ${P.wires.length} wire${P.wires.length > 1 ? 's' : ''}: ${P.wires.map(w => esc(w.num)).join(', ')}. Each keeps its number on both sides.</div>${P.too ? `<div class="need err"><span class="ms">error</span>More wires than the largest inline connector takes (${P.ways})</div>` : ''}
      <div class="row">${C.mode === 'split' ? `<label>New harness <input data-cc="tag" value="${esc(tag)}" style="width:70px"></label>` : ''}<span class="sp"></span><button class="btn" data-act="cardClose">Cancel</button><button class="btn primary" data-act="cardDoCut" ${P.too ? 'disabled' : ''}><span class="ms">content_cut</span>Cut</button></div>`;
  },
};
CARDS.measure = {
  width: 400, valid: (C, h) => !!nodeOfItem(h, C.a) && !!nodeOfItem(h, C.b), title: C => `<span class="ms">straighten</span><b class="mono">${esc(label(C.a))} to ${esc(label(C.b))}</b>`,
  html: (C, h) => `<div class="dim" style="padding-bottom:8px">On the drawing: ${esc(distanceText(h, C.a, C.b))}</div><div class="row"><input class="biglen" id="cardMm" placeholder="measured"> mm on the machine <span class="sp"></span><button class="btn primary" data-act="cardMeasure">Use it</button></div><div class="lnote" style="padding:8px 0 0">The bundles on the way that are not typed yet take the difference.</div>`,
};

// ---- what the windows do
const boxOf = el => el ? el.getBoundingClientRect() : null;
function openItem(k, at, more) { const kind = itemKind(k); ST.sel = { kind: 'item', id: k }; ST.hi = null; openCard(kind === 'connector' ? 'connector' : ringEnds(curH()).some(e => e.item === k) ? 'ring' : 'point', Object.assign({ k }, more), at); render(); }
function setWire(num, f, what) { // a wire is one thing on the schematic and in every harness it runs through
  const before = S.harnesses.filter(x => x.topology).reduce((n, x) => n + openChoices(x.id).bad.length, 0); if (!cmd(what, () => { for (const w of S.wires) if (w.num === num) Object.assign(w, f); S.byHarness = [...new Set((S.byHarness || []).concat([num]))]; })) return;
  render(); const now = S.harnesses.filter(x => x.topology).reduce((n, x) => n + openChoices(x.id).bad.length, 0); toast(`${what}, on the schematic too${now > before ? `: ${now - before} part${now - before > 1 ? 's' : ''} on it no longer fit` : ''}`, true);
}
Object.assign(ACT, {
  cardTab: el => { ST.card.tab = el.dataset.id; renderCard(); }, cardCav: el => { ST.card.tab = 'cav'; ST.card.pin = el.dataset.id; renderCard(); }, cardTableHome: () => { const h = curH(), k = ST.card.k; cmd(`Table of ${label(k)} back in its place`, () => { delete topo(h).tables[k]; }); render(); },
  cardFlip: () => { ST.faceMate = !ST.faceMate; renderCard(); }, cardClose: () => closeCard(), cardOpen: (el) => openItem(el.dataset.id, boxOf(document.querySelector(`#svg [data-item-on="${CSS.escape(el.dataset.id)}"]`)) || 'far'),
  cardSeg: el => { openCard('bundle', { sid: el.dataset.id }, 'far'); }, cardPin: el => { ST.card.pin = el.dataset.id; renderCard(); }, cardWire: el => { ST.card.wid = el.dataset.id; renderCard(); }, cardScope: el => { ST.card.scope = el.dataset.id; renderCard(); }, cardMode: el => { ST.card.mode = el.dataset.id; renderCard(); drawGhost(curH()); },
  cardHousing: el => { const k = ST.card.k, id = el.dataset.id || null; cmd(id ? `Housing of ${label(k)}` : `No housing on ${label(k)}`, () => { PS(); const c = S.chart[k] = S.chart[k] || {}; c.cav = c.cav || {}; c.housing = id; }); render(); },
  cardPart: el => { const h = curH(), C = ST.card, kind = el.dataset.kind, id = el.dataset.id || null, name = id ? ((kind === 'ring' ? ringById : kind === 'seal' ? sealById : termById)(id) || {}).name : 'no ' + kind; let list;
    if (kind === 'ring') { const ends = ringEnds(h).filter(e => e.item === C.k), e = ends.find(x => x.w.id === C.wid); list = C.scope === 'one' ? [e] : ends.filter(x => x.w.csa === e.w.csa); cmd(`${list.length > 1 ? list.length + ' × ' : ''}${name}`, () => { PS(); for (const x of list) if (id) S.rings[x.key] = id; else delete S.rings[x.key]; }); }
    else { const r = chartRows(h, C.k).find(x => x.pin === C.pin); list = C.scope === 'one' ? [{ k: C.k, r }] : likeCavity(h, LIB.housings[chartOf(C.k).housing], r.w.csa); cmd(`${list.length > 1 ? list.length + ' × ' : ''}${name}`, () => { PS(); for (const x of list) { const c = S.chart[x.k], cv = c.cav[x.r.pin] = c.cav[x.r.pin] || {}; if (id) cv[kind] = id; else delete cv[kind]; } }); }
    render(); if (list.length > 1) toast(`${name} on ${list.length} wires`, true); },
  cardProt: el => { const h = curH(), id = el.dataset.id, segs = ST.card.scope === 'one' ? [ST.card.sid] : Object.keys(topo(h).segs); cmd(id ? `${LIB.protections[id].name} on ${segs.length} bundle${segs.length > 1 ? 's' : ''}` : 'No protection', () => { PS(); S.prot[h] = S.prot[h] || {}; for (const s of segs) if (id) S.prot[h][s] = { kind: id }; else delete S.prot[h][s]; }); render(); },
  cardFix: el => { const h = curH(), id = el.dataset.id, n = ST.card.n; cmd(id ? LIB.fixings[id].name : 'Take a fixing off', () => { if (id) S.fix[h][n] = id; else delete S.fix[h][n]; }); render(); },
  cardSwap: () => { const C = ST.card; C.far = 1 - cutPlan(curH(), C.sid, C.far).far; renderCard(); drawGhost(curH()); },
  cardCut: () => { const s = topo(curH()).segs[ST.card.sid]; openCard('cut', { sid: s.id, mm: Math.round(s.len / 20) * 10, mode: 'split' }, 'far'); drawGhost(curH()); }, cardBend: () => segBend(ST.card.sid), cardDel: () => { ST.sel = { kind: 'seg', id: ST.card.sid }; ACT.delSel(); },
  cardMeasure: () => { const v = Math.round(+$('#cardMm').value), C = ST.card; if (!(v > 0)) { toast('Type the distance in mm'); return; } const r = measure(curH(), C.a, C.b, v); if (r && r.err) { toast(r.err); return; } closeCard(); render(); toast(`${label(C.a)} to ${label(C.b)}: ${v} mm`, true); },
  cardDoCut: () => { const h = curH(), C = ST.card, tag = C.tag || nextTag('W'); if (C.mode === 'split' && (S.harnesses.some(x => x.tag === tag) || dev(tag))) { toast(`${tag} is already used`); return; }
    const res = cutAt(h, C.sid, placeAt(h, C.sid, C.mm).p, C.mode === 'split', C.mm, tag, cutPlan(h, C.sid, C.far).far); if (!res) return; closeCard(); ST.sel = null; if (res.h2) { ST.nav = 'harnesses'; delete ST.view[res.h2]; } render(); toast(res.h2 ? `${htag(h)} is cut: the part beyond is ${htag(res.h2)}, joined by a new inline connector, ${res.n} wires` : `Service break in ${htag(h)}, ${res.n} wires`, true); },
  segBendAct: el => segBend(el.dataset.id), segCut: el => { const s = topo(curH()).segs[el.dataset.id]; openCard('cut', { sid: s.id, mm: Math.round(s.len / 20) * 10, mode: 'split' }, 'far'); drawGhost(curH()); }, segLenAct: el => editLength(curH(), el.dataset.id),
});
function segBend(sid) { const h = curH(), s = topo(h).segs[sid], q = placeAt(h, sid, s.len / 2); if (addBend(h, sid, q.p)) { render(); toast('Drag the corner; a double click takes it out. The length does not change', true); } }
document.addEventListener('change', e => {
  const t = e.target, f = t.dataset && t.dataset.cc, h = curH(), C = ST.card; if (!f || !h || !C) return;
  if (f === 'csa') setWire(t.dataset.num, { csa: +t.value }, `Wire ${t.dataset.num} is ${t.value} mm²`); else if (f === 'color') setWire(t.dataset.num, { color: t.value }, `Wire ${t.dataset.num} is ${t.value}`);
  else if (f === 'len') { const n = Math.round(+t.value); if (n > 0) cmd(`Length ${n} mm`, () => { const s = topo(h).segs[C.sid]; s.len = n; s.check = false; }); render(); }
  else if (f === 'mm0' || f === 'mm1') { const L = topo(h).segs[C.sid].len, v = Math.round(+t.value) || 0, mm = f === 'mm0' ? v : L - v; if (mm >= 10 && mm <= L - 10) C.mm = mm; else toast(`Between 10 and ${L - 10} mm`); renderCard(); drawGhost(h); }
  else if (f === 'tableOn') { cmd(`${t.checked ? 'Show' : 'No'} table of ${label(C.k)}`, () => { const T = topo(h); T.noTable = T.noTable || {}; if (t.checked) delete T.noTable[C.k]; else T.noTable[C.k] = true; }); render(); } else if (f === 'col') { TABLE_COLS[+t.dataset.i].on = t.checked; render(); }
  else if (f === 'tag') { C.tag = t.value.trim() || null; renderCard(); }
});
// ---- opening: a click selects, a double click opens the Properties - of a part, a table (at its row), a bundle, a protection, a
// cable tag, a clip; the menu of the right button and the small bar have Properties too. While a window is open, a click shows the
// next thing in it.
document.addEventListener('click', e => {
  if (!e.target.closest || !e.target.closest('#svg') || ST.tool !== 'select' || ST.justDragged) return; const h = curH(), q = s => e.target.closest(s); if (!h) return;
  const tab = q('.ctable'), row = q('.trg'), prot = q('[data-prot]'), cab = q('[data-cable]'), fix = q('[data-fix]'), lab = q('[data-label]'), it = q('[data-item-on]'), node = e.target.dataset.node, k = tab ? tab.querySelector('[data-ttable]').dataset.ttable : it ? it.dataset.itemOn : node && itemsAt(h, node)[0], sid = prot ? prot.dataset.prot : e.target.dataset.seg;
  if (!k && !sid && !cab && !fix && !lab) return; e.stopPropagation(); $('#menu').hidden = true; const open = e.detail >= 2 || !!ST.card;
  if (k) { if (open) openItem(k, boxOf(tab || it || e.target), row ? { pin: row.dataset.pin, wid: row.dataset.wid } : {}); else { ST.sel = { kind: 'item', id: k }; ST.hi = null; render(); } }
  else if (lab) { if (open) openCard('label', { id: lab.dataset.label }, boxOf(lab)); } else if (cab) { if (open) openCard('cable', { tag: cab.dataset.cable }, boxOf(cab)); } else if (fix) { if (open) openCard('fixing', { n: fix.dataset.fix }, boxOf(fix)); }
  else { ST.sel = { kind: 'seg', id: sid }; ST.hi = null; if (open) openCard('bundle', { sid }, boxOf(document.querySelector(`#svg [data-len="${sid}"]`)) || 'far'); render(); }
}, true);
document.addEventListener('keydown', e => { if (e.key !== 'Escape') return; if (ST.card && !(e.target.closest && e.target.closest('#menu')) && $('#overlay').hidden) { closeCard(); ST.ghost = null; e.stopImmediatePropagation(); e.preventDefault(); } else { ST.ghost = null; ST.meas1 = null; } }, true);
document.addEventListener('pointerdown', e => { const hd = e.target.closest && e.target.closest('.chead'); if (!hd || e.target.closest('button')) return; const r = $('#card').getBoundingClientRect(), dx = e.clientX - r.left, dy = e.clientY - r.top; e.preventDefault();
  const mv = q => { cardAt = { fixed: true, x: q.clientX - dx, y: Math.max(36, q.clientY - dy) }; $('#card').style.left = cardAt.x + 'px'; $('#card').style.top = cardAt.y + 'px'; }, up = () => { document.removeEventListener('pointermove', mv); document.removeEventListener('pointerup', up); }; document.addEventListener('pointermove', mv); document.addEventListener('pointerup', up); });

// ---- the small bar beside what is selected: what is done most to it, at one click
EXT.drawn.push(h => {
  const box = $('#canvas'); let bar = $('#minibar'); if (bar) bar.remove(); const s = ST.sel; if (!s || !box || ST.card || ST.tool !== 'select' || (ST.drag && ST.drag.moved && ST.drag.kind !== 'pan')) return;
  const t = topo(h), b = (act, icon, title, data, text) => `<button data-act="${act}" ${data || ''} title="${title}"><span class="ms">${icon}</span>${text || ''}</button>`, turn = b('turn', 'rotate_left', 'Turn the branch 15° left (Shift+R)', 'data-deg="-15"') + b('turn', 'rotate_right', 'Turn the branch 15° right (R)', 'data-deg="15"'), v = viewOf(h); let html = '', at, w = 200;
  if (s.kind === 'item' && nodeOfItem(h, s.id)) { const n = nodeOfItem(h, s.id), N = t.nodes[n], m = neighbours(h, n)[0], O = m && t.nodes[m], nums = [...new Set(itemWires(s.id).filter(x => wireHarness(x).h === h).map(x => x.num))], all = nums.length && nums.every(isMarked); html = b('cardOpen', 'tune', 'Everything of it (double click)', `data-id="${esc(s.id)}"`, 'Properties') + b('markPart', all ? 'visibility_off' : 'visibility', all ? 'Hide the lines of its wires' : 'Show the lines of its wires', `data-nums="${esc(nums.join(','))}" data-on="${all ? '' : '1'}"`) + turn + b('removeItem', 'delete', 'Take it off the harness (Del)', `data-id="${esc(s.id)}"`);
    const flat = O && Math.abs(O.x - N.x) > Math.abs(O.y - N.y); at = { x: N.x + (flat ? 0 : 40 / v.s + 100 / v.s), y: N.y - (flat ? 56 / v.s : 0) }; }
  else if (s.kind === 'seg' && t.segs[s.id]) { const q = placeAt(h, s.id, t.segs[s.id].len / 2), up = Math.abs(Math.cos(q.ang)) > .7; w = 170; html = b('cardSeg', 'tune', 'Everything of it (double click)', `data-id="${s.id}"`, 'Properties') + b('segLenAct', 'straighten', 'Type its length', `data-id="${s.id}"`) + b('segCut', 'content_cut', 'Cut the harness here', `data-id="${s.id}"`) + b('segBendAct', 'turn_slight_right', 'Bend', `data-id="${s.id}"`) + turn + b('delSel', 'delete', 'Remove the bundle (Del)'); w = 230; at = { x: q.p.x + (up ? 0 : 160 / v.s), y: q.p.y - (up ? 58 / v.s : 0) }; }
  else if (s.kind === 'node' && t.nodes[s.id]) { html = turn + b('delSel', 'delete', 'Remove the breakout (Del)'); w = 100; at = { x: t.nodes[s.id].x, y: t.nodes[s.id].y - 46 / v.s }; }
  if (!html) return; bar = document.createElement('div'); bar.id = 'minibar'; bar.innerHTML = html; box.appendChild(bar); const W = bar.offsetWidth;
  bar.style.left = Math.max(60, Math.min((at.x - v.x) * v.s - W / 2, box.clientWidth - W - 8)) + 'px'; bar.style.top = Math.max(6, Math.min((at.y - v.y) * v.s - 16, box.clientHeight - 70)) + 'px';
});
// rings in the small tables of studs and ground points
SMALL_COLS.splice(3, 0, { id: 'ring', title: 'Terminal', w: 58, get: r => { const e = ringEnds(curH()).find(x => x.item === r.k && x.w.id === r.w.id), c = e && (S.rings || {})[e.key]; return c ? ringById(c).stud + ' ' + ringById(c).mm2.join('-') : ''; } });
