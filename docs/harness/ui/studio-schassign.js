// Harness Studio feature S8: assign from the schematic (M5). The schematic opens over the Studio (no page change); a click on
// a device selects it (several with more clicks), a click on a wire shows its way through the harnesses; the bar below puts
// the selected devices' connectors in the open harness in one step - each placed next to what it is wired to - or makes a
// new harness with them. A double click selects the part on the drawing and closes the schematic. EPLAN and Capital assign
// from the schematic through a property or a dialog; here the harness is beside it and fills as the engineer picks.
'use strict';
const devParts = tag => allItems().filter(k => !k.startsWith('cab:') && k.split('.')[0] === tag);
// the parts of the selected devices; of an inline connector only the half wired to the other selected devices (its two halves
// belong to two harnesses), both when neither half is
function selectedParts() {
  const all = ST.ovSel.flatMap(devParts), tags = new Set(ST.ovSel);
  return all.filter(k => { const d = dev(k.split('.')[0]); if (!d.inline || d.cabinet) return true;
    const reaches = kk => itemWires(kk).some(w => { const o = otherOf(w, kk); return o && !o.startsWith('cab:') && tags.has(o.split('.')[0]) && o.split('.')[0] !== d.tag; });
    const other = endKey(d.tag, k.split('.')[1] === d.inline.M ? d.inline.F : d.inline.M); return reaches(k) || !reaches(other); });
}
EXT.schClick = (hit, e) => {
  if (hit.num) { ST.ovNums = [hit.num]; ST.ovWire = hit.num; ST.ovDraw(); return; }
  if (e.detail >= 2) { const k = devParts(hit.tag)[0]; $('#overlay').hidden = true; if (k) { ST.sel = { kind: 'item', id: k }; render(); } return; }
  ST.ovWire = null; ST.ovNums = null;
  ST.ovSel = ST.ovSel.includes(hit.tag) ? ST.ovSel.filter(t => t !== hit.tag) : ST.ovSel.concat([hit.tag]); ST.ovDraw();
};
EXT.schBar = () => {
  const h = curH();
  if (ST.ovWire) { const ch = chainOf(ST.ovWire); return `<span class="mono"><b>Wire ${esc(ST.ovWire)}</b></span>&nbsp;${ch.map(c => { const r = wireHarness(c.w); return r.h ? `<span class="hchip"><i style="background:${harness(r.h).color}"></i>${esc(htag(r.h))}-${esc(c.w.num)}</span>` : '<span class="pill none">no harness</span>'; }).join(' → ')}<span class="sp"></span><span class="dim">click devices to select them · double-click one to show it on the drawing</span>`; }
  if (!ST.ovSel.length) return `<span class="dim">Click devices to select them (again to drop one), then put them in ${h ? esc(htag(h)) : 'a new harness'}. Click a wire to see its way through the harnesses. Double-click a device to show it on the drawing.</span>`;
  const parts = selectedParts(), free = parts.filter(k => !(h && nodeOfItem(h, k))), taken = free.filter(k => ownerOf(k) && ownerOf(k) !== h);
  return `<b>${ST.ovSel.length}</b>&nbsp;device${ST.ovSel.length > 1 ? 's' : ''}:&nbsp;<span class="mono">${ST.ovSel.map(esc).join(' ')}</span>&nbsp;· ${parts.length} part${parts.length === 1 ? '' : 's'}${taken.length ? `&nbsp;<span class="pill cross">${taken.length} in another harness</span>` : ''}
    <span class="sp"></span><button class="btn" data-act="ovClear">Clear</button><button class="btn primary" data-act="ovAdd" ${free.length ? '' : 'disabled'}><span class="ms">add</span>${h ? `Add ${free.length} to ${esc(htag(h))}` : `New harness with ${free.length}`}</button>`;
};
Object.assign(ACT, {
  ovClear: () => { ST.ovSel = []; ST.ovDraw(); },
  ovAdd: () => {
    let h = curH(); const made = !h, parts = selectedParts().filter(k => !(h && nodeOfItem(h, k)));
    cmd(made ? `New harness with ${parts.length} parts from the schematic` : `Add ${parts.length} parts from the schematic to ${htag(h)}`, () => {
      if (made) { h = addHarness({ tag: nextTag('W'), name: 'New harness' }); topo(h); harness(h).autoName = true; }
      // place the parts wired to the drawing first, so each hangs next to what it is wired to
      const rest = parts.slice();
      for (let guard = 0; rest.length && guard < 50; guard++) { const i = rest.findIndex(k => itemWires(k).some(w => { const o = otherOf(w, k); return o && nodeOfItem(h, o); })); placeBody(h, rest.splice(i >= 0 ? i : 0, 1)[0]); }
    });
    if (made) setHarness(h);
    ST.ovSel = []; render(); fit(h); render(); ST.ovDraw(); toast(`${parts.length} part${parts.length === 1 ? '' : 's'} put in ${htag(h)} from the schematic`, true);
  },
});
