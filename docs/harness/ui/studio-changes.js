// Harness Studio feature S7: when the schematic changes. Nothing is synchronised (workflow §13): the harness follows the one
// model at once, and the checklist already shows what no longer holds. This adds what the engineer needs to see it: what
// changed on the schematic since he last looked, with its effect on each harness (a badge on the harness tabs), and the
// release of a harness (revision A, B…) with what changed since (D-H20: a warning on a released harness that changes).
// Changes are compared by run - a wire's number and its real ends - so an inline connector put in on the harness side is
// not a schematic change. The *Schematic edit* menu stands in for the schematic editor in this mockup.
'use strict';
function runFacts() { // number -> { ends (real ends, not on an inline connector), colours, sizes }
  const out = {}, inl = p => { const d = dev(p.dev); return !!(d && d.inline && (p.port === d.inline.M || p.port === d.inline.F)); };
  for (const w of S.wires) { const f = out[w.num] = out[w.num] || { ends: [], color: new Set(), csa: new Set() }; for (const p of [w.a, w.b]) if (!inl(p)) f.ends.push(pinText(p)); f.color.add(w.color); f.csa.add(w.csa); }
  for (const f of Object.values(out)) { f.ends.sort(); f.color = [...f.color].sort().join('/'); f.csa = [...f.csa].sort().join('/'); }
  const devs = {}; for (const d of S.devices) if (!d.madeInHarness) devs[d.tag] = { loc: d.loc || null, cabinet: d.cabinet || null };
  return { runs: out, devs };
}
function diffFacts(a, b) {
  const out = [];
  for (const [n, f] of Object.entries(b.runs)) { const o = a.runs[n];
    if (!o) out.push({ kind: 'add', num: n, text: `wire ${n} added: ${f.ends.join(' → ')}` });
    else { if (o.ends.join() !== f.ends.join()) out.push({ kind: 'move', num: n, text: `wire ${n} now ${f.ends.join(' → ')} (was ${o.ends.join(' → ')})` });
      if (o.csa !== f.csa) out.push({ kind: 'size', num: n, text: `wire ${n} ${o.csa} → ${f.csa} mm²` });
      if (o.color !== f.color) out.push({ kind: 'colour', num: n, text: `wire ${n} ${o.color} → ${f.color}` }); } }
  for (const n of Object.keys(a.runs)) if (!b.runs[n]) out.push({ kind: 'remove', num: n, text: `wire ${n} removed (was ${a.runs[n].ends.join(' → ')})` });
  for (const [t, d] of Object.entries(b.devs)) { const o = a.devs[t]; if (!o) out.push({ kind: 'device', tag: t, text: `${t} added` }); else if (o.loc !== d.loc || o.cabinet !== d.cabinet) out.push({ kind: 'device', tag: t, text: `${t} moved: ${locName(o.loc || '-')} → ${locName(d.loc || '-')}` }); }
  return out;
}
// the harnesses a change touches now
function changeHarnesses(c) {
  if (c.num) return [...new Set(S.wires.filter(w => w.num === c.num).map(w => wireHarness(w).h).filter(Boolean))];
  return [...new Set(connectorEnds().filter(k => k.startsWith(c.tag + '.')).map(k => endHarness(k).h).filter(Boolean))];
}
// what a change does to harness h now, in one line, from the same derived data as the checklist
function effectIn(c, h) {
  if (!h || !harness(h).topology) return '';
  if (c.kind === 'add' || c.kind === 'move') { const r = routes(h).find(x => x.w.num === c.num); const oc = typeof openChoices === 'function' ? openChoices(h) : null, nocav = oc ? oc.nocav.filter(x => x.w.num === c.num) : [];
    return (r ? (r.path ? `routed, cut ${r.cut} mm` : r.why) : 'not in this harness') + (nocav.length ? `; but ${nocav[0].k} has no cavity ${nocav[0].pin}` : ''); }
  if (c.kind === 'size') { const oc = typeof openChoices === 'function' ? openChoices(h) : null, hit = oc ? oc.bad.concat(oc.nofit).filter(x => x.r && x.r.w && x.r.w.num === c.num) : []; return hit.length ? `${hit.length} terminal${hit.length > 1 ? 's' : ''} no longer fit (checklist)` : 'the parts still fit'; }
  if (c.kind === 'remove') return 'its cavities are empty now (a plug where sealed)';
  if (c.kind === 'device') return 'a part placed on the drawing stays where it is';
  return '';
}
const SEEN = { base: null };
// what was changed here (studio-branch.js) is not a change to look at
const unseen = () => SEEN.base ? diffFacts(SEEN.base, runFacts()).filter(c => !(S.byHarness || []).includes(c.num)) : [];
// revisions and what changed since one come later (owner 2026-12-25, D-H52): the page does not offer them
const RELEASES = false;
// ---- releases: a harness's revision keeps the facts of its runs at that time (stored: S.rel[h] = { rev, at, facts, nums })
const relOf = h => (S.rel || {})[h] || null;
function sinceRelease(h) { const r = relOf(h); if (!r) return []; return diffFacts(r.facts, runFacts()).filter(c => (c.num && (r.nums.includes(c.num) || changeHarnesses(c).includes(h))) || (c.tag && changeHarnesses(c).includes(h))); }
function release(h) {
  const r = relOf(h), rev = r ? String.fromCharCode(r.rev.charCodeAt(0) + 1) : 'A';
  cmd(`Release ${htag(h)} revision ${rev}`, () => { S.rel = S.rel || {}; S.rel[h] = { rev, at: '2026-12-25', facts: runFacts(), nums: [...new Set(S.wires.filter(w => wireHarness(w).h === h).map(w => w.num))] }; });
  return rev;
}
// ---- the page
EXT.tabBadges.push(h => { const c = unseen().filter(x => changeHarnesses(x).includes(h)).length, r = relOf(h), since = r ? sinceRelease(h).length : 0;
  return (c ? `<span class="badge" title="${c} change${c > 1 ? 's' : ''} from the schematic not looked at">${c}</span>` : '') + (r ? `<span class="rev ${since ? 'changed' : ''}" title="${since ? 'changed since revision ' + r.rev : 'released, revision ' + r.rev}">${r.rev}${since ? '*' : ''}</span>` : ''); });
EXT.harnessTop.push(h => {
  const all = unseen(), mine = all.filter(c => changeHarnesses(c).includes(h));
  const r = relOf(h), since = r ? sinceRelease(h) : [];
  let html = '';
  if (all.length) html += `<div class="chg"><div class="chgh"><span class="ms">sync_problem</span><b>Changed on the schematic</b> · ${all.length}${mine.length !== all.length ? ` (${mine.length} in ${esc(htag(h))})` : ''}<button class="btn" data-act="seen" style="margin-left:auto">Seen</button></div>
    ${all.map(c => { const hs = changeHarnesses(c); return `<div class="chgl ${hs.includes(h) ? '' : 'other'}"><span class="mono">${esc(c.text)}</span>${hs.length ? ' · ' + hs.map(x => esc(htag(x))).join(', ') : ' · <span class="pill none">in no harness</span>'}${hs.includes(h) ? `<br><span class="dim">${esc(effectIn(c, h))}</span>` : ''}</div>`; }).join('')}</div>`;
  if (RELEASES) html += `<div class="relrow">${r ? `<span class="rev ${since.length ? 'changed' : ''}">rev ${r.rev}</span>&nbsp;released ${r.at}${since.length ? `&nbsp;· <b>${since.length} change${since.length > 1 ? 's' : ''} since</b>` : '&nbsp;· unchanged'}` : '<span class="dim">Not released</span>'}<button class="btn" data-act="release" style="margin-left:auto"><span class="ms">verified</span>Release ${r ? 'rev ' + String.fromCharCode(r.rev.charCodeAt(0) + 1) : 'rev A'}</button></div>
    ${since.length ? `<div class="chg rel">${since.map(c => `<div class="chgl"><span class="mono">${esc(c.text)}</span></div>`).join('')}<div class="dim" style="padding:2px 0">The shop builds revision ${r.rev}: release again when these are right.</div></div>` : ''}`;
  return html;
});
EXT.toolbar.push(() => `<span class="tsep"></span><button class="tb" data-act="schEditMenu" title="Mockup only: stands in for an edit made on the schematic"><span class="ms">edit_note</span>Schematic edit ▾</button>`);
const SCH_EDITS = [
  { text: 'Add wire 26: S3.X1 pin 3 → GP1 (switch light ground, 0.75 BK)', run: () => S.wires.push({ id: 'w' + S.nextWire++, num: '26', a: { dev: 'S3', port: 'X1', pin: '3' }, b: { dev: 'GP1', port: 'P', pin: '6' }, color: 'BK', csa: 0.75, signal: 'ILLUM_GND', gland: null, hand: null }) },
  { text: 'Wire 18 (work light rear) from 1.5 to 2.5 mm²', run: () => S.wires.filter(w => w.num === '18').forEach(w => { w.csa = 2.5; }) },
  { text: 'Delete wire 19 (work light front, ground)', run: () => { S.wires = S.wires.filter(w => w.num !== '19'); } },
  { text: 'Move E2 (work light rear) from the roof to the chassis', run: () => { dev('E2').loc = 'chassis'; } },
  { text: 'Wire 21 (lamp grounds) from 2.5 to 1.5 mm² - fits the DT size 16 cavity', run: () => S.wires.filter(w => w.num === '21').forEach(w => { w.csa = 1.5; }) },
];
Object.assign(ACT, {
  seen: () => { SEEN.base = runFacts(); render(); },
  release: () => { const h = curH(); const rev = release(h); render(); toast(`${htag(h)} released as revision ${rev}: later changes show against it`, true); },
  schEditMenu: el => { const r = el.getBoundingClientRect(), m = $('#menu'); m.innerHTML = `<div class="mh">Mockup: an edit on the schematic</div>` + SCH_EDITS.map((x, i) => `<button data-se="${i}"><span class="ms">edit</span>${esc(x.text)}</button>`).join('');
    m.hidden = false; m.style.left = Math.max(10, r.right - 420) + 'px'; m.style.top = (r.bottom + 4) + 'px';
    m.querySelectorAll('[data-se]').forEach(b => b.onclick = ev => { ev.stopPropagation(); m.hidden = true; const e = SCH_EDITS[+b.dataset.se]; cmd('Schematic: ' + e.text, e.run); render(); toast('On the schematic: ' + e.text + ' - see the harnesses', true); }); },
});
// the engineer has seen the project as it is when the Studio opens (and after Start again)
SEEN.base = runFacts();
const resetBeforeChanges = reset;
reset = function (sc) { resetBeforeChanges(sc); SEEN.base = runFacts(); };
