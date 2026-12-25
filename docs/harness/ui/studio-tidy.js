// Harness Studio feature N2 (proposed 2026-12-25, built to try it): tidy the drawing in one step. The topology stays as it
// is; only where things are drawn changes: the longest path from where the harness starts becomes a straight trunk, the
// branches leave it at right angles, alternately above and below, their own longest path straight on and their side
// branches at 45°; drawn spacing follows the real lengths (within limits); bends go, connector tables are placed again.
// The engineer can still turn or move anything after (one undo step brings the old drawing back).
'use strict';
function tidy(h) {
  const t = topo(h), num = id => parseInt(id.slice(1)) || 0, withItems = Object.keys(t.nodes).filter(id => itemsAt(h, id).length).sort((a, b) => num(a) - num(b));
  const start = withItems[0] || trunkStart(h); if (!start) return false;
  const kids = {}, seen = new Set([start]), q = [start];
  while (q.length) { const u = q.shift(); kids[u] = []; for (const v of neighbours(h, u)) if (!seen.has(v)) { seen.add(v); kids[u].push(v); q.push(v); } }
  const depthMemo = {}, depth = n => depthMemo[n] || (depthMemo[n] = 1 + Math.max(0, ...(kids[n] || []).map(depth)));
  return cmd(`Tidy the drawing of ${htag(h)}`, () => {
    const t2 = topo(h);
    const gap = (a, b) => { const s = segBetween(h, a, b); return Math.max(180, Math.min(320, (s ? s.len : 400) * 0.3)); };
    const place = (n, x, y, ang, trunk) => {
      t2.nodes[n].x = Math.round(x); t2.nodes[n].y = Math.round(y);
      const ks = (kids[n] || []).slice().sort((a, b) => depth(b) - depth(a)); if (!ks.length) return;
      const [main, ...side] = ks, d = gap(n, main);
      place(main, x + Math.cos(ang) * d, y + Math.sin(ang) * d, ang, trunk);
      side.forEach((k, i) => { const turn = (trunk ? Math.PI / 2 : Math.PI / 4) * (i % 2 ? 1 : -1) * (1 + Math.floor(i / 2) * (trunk ? -0.33 : 0.6)), a = ang + turn, dd = gap(n, k);
        place(k, x + Math.cos(a) * dd, y + Math.sin(a) * dd, a, false); });
    };
    const s0 = t2.nodes[start]; place(start, s0.x, s0.y, 0, true);
    for (const s of Object.values(t2.segs)) delete s.bends;
    t2.tables = {};
  });
}
EXT.toolbar.push(Object.assign(() => `<button class="tb" data-act="tidy" title="Tidy the drawing: a straight trunk, branches at right angles, spacing by length; the harness itself does not change"><span class="ms">auto_fix_normal</span>Tidy</button>`, { at: 3 }));
Object.assign(ACT, { tidy: () => { const h = curH(); if (!h) return; if (tidy(h)) { render(); fit(h); render(); toast('Drawing tidied: the harness itself is unchanged; Ctrl+Z brings the old drawing back', true); } } });
