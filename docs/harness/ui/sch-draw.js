// dcad harness mockups - drawing a schematic page of m0-schematic.js as SVG, shared by the schematic side of the M1 page
// (m5-schematic.js) and the Harness Studio (studio.js). Pure: it reads the model (m1-model.js) and returns markup.
'use strict';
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
    if (!next) break; from = next.a.dev === to.dev && next.a.port === other && next.a.pin === to.pin ? next.a : next.b; cur = next;
  }
  return out;
}
const SYM = {
  fuse: s => `<rect x="${s.x - 2.5}" y="${s.y - 7}" width="5" height="14" class="sb"/><line x1="${s.x}" y1="${s.y - 10}" x2="${s.x}" y2="${s.y + 10}" class="sl"/>`,
  coil: s => `<line x1="${s.x}" y1="${s.y - 10}" x2="${s.x}" y2="${s.y - 4}" class="sl"/><line x1="${s.x}" y1="${s.y + 4}" x2="${s.x}" y2="${s.y + 10}" class="sl"/><rect x="${s.x - 5}" y="${s.y - 4}" width="10" height="8" class="sb"/>`,
  contact: s => `<line x1="${s.x}" y1="${s.y - 15}" x2="${s.x}" y2="${s.y - 5}" class="sl"/><line x1="${s.x}" y1="${s.y + 5}" x2="${s.x}" y2="${s.y + 15}" class="sl"/><line x1="${s.x}" y1="${s.y + 5}" x2="${s.x - 4.5}" y2="${s.y - 4}" class="sl"/><line x1="${s.x - 1.5}" y1="${s.y - 5}" x2="${s.x + 1.5}" y2="${s.y - 5}" class="sl"/>`,
  lamp: s => `<line x1="${s.x - 13}" y1="${s.y}" x2="${s.x - 6}" y2="${s.y}" class="sl"/><line x1="${s.x + 6}" y1="${s.y}" x2="${s.x + 13}" y2="${s.y}" class="sl"/><circle cx="${s.x}" cy="${s.y}" r="6" class="sb"/><path d="M${s.x - 4.2},${s.y - 4.2} L${s.x + 4.2},${s.y + 4.2} M${s.x - 4.2},${s.y + 4.2} L${s.x + 4.2},${s.y - 4.2}" class="sl"/>`,
  motor: s => `<circle cx="${s.x}" cy="${s.y}" r="8" class="sb"/><text x="${s.x}" y="${s.y + 2.2}" class="sm" text-anchor="middle">M</text>`,
  battery: s => `<line x1="${s.x - 10}" y1="${s.y}" x2="${s.x - 3}" y2="${s.y}" class="sl"/><line x1="${s.x + 3}" y1="${s.y}" x2="${s.x + 10}" y2="${s.y}" class="sl"/><line x1="${s.x - 3}" y1="${s.y - 6}" x2="${s.x - 3}" y2="${s.y + 6}" class="sl"/><line x1="${s.x + 3}" y1="${s.y - 3.5}" x2="${s.x + 3}" y2="${s.y + 3.5}" class="sl thick"/><text x="${s.x - 6}" y="${s.y - 3}" class="sp" text-anchor="middle">+</text><text x="${s.x + 6}" y="${s.y - 3}" class="sp" text-anchor="middle">−</text>`,
  mainswitch: s => `<line x1="${s.x - 10}" y1="${s.y}" x2="${s.x - 5}" y2="${s.y}" class="sl"/><line x1="${s.x + 5}" y1="${s.y}" x2="${s.x + 10}" y2="${s.y}" class="sl"/><line x1="${s.x - 5}" y1="${s.y}" x2="${s.x + 4}" y2="${s.y - 5}" class="sl"/>`,
  stud: s => `<circle cx="${s.x}" cy="${s.y}" r="2.6" class="sb"/><path d="M${s.x - 1.8},${s.y - 1.8} L${s.x + 1.8},${s.y + 1.8} M${s.x - 1.8},${s.y + 1.8} L${s.x + 1.8},${s.y - 1.8}" class="sl"/>`,
  splice: s => `<circle cx="${s.x}" cy="${s.y}" r="1.7" class="dotf"/>`,
  ground: s => `<line x1="${s.x}" y1="${s.y1}" x2="${s.x}" y2="${s.y2 + 4}" class="sl thick"/>${Object.values(s.pins).map(p => `<line x1="${p[0]}" y1="${p[1]}" x2="${s.x}" y2="${p[1]}" class="sl"/>`).join('')}<path d="M${s.x - 4},${s.y2 + 4} h8 M${s.x - 2.6},${s.y2 + 5.8} h5.2 M${s.x - 1.2},${s.y2 + 7.6} h2.4" class="sl"/>`,
  keyswitch: s => `<rect x="${s.x - 12}" y="${s.y - 10}" width="24" height="20" rx="1.5" class="sb"/><text x="${s.x + 2}" y="${s.y + 1.5}" class="sm2" text-anchor="middle">key</text><text x="${s.x - 10.5}" y="${s.y - 3.6}" class="sp">30</text><text x="${s.x - 10.5}" y="${s.y + 6.4}" class="sp">50</text>`,
  box: s => `<rect x="${s.x - s.w / 2}" y="${s.y - s.h / 2}" width="${s.w}" height="${s.h}" rx="1" class="sb"/>`,
  toggle: s => `<rect x="${s.x - 12}" y="${s.y - 10}" width="24" height="20" rx="1.5" class="sb"/><line x1="${s.x - 2}" y1="${s.y + 4}" x2="${s.x + 6}" y2="${s.y - 4}" class="sl"/><circle cx="${s.x - 2}" cy="${s.y + 4}" r=".8" class="dotf"/>`,
};
function connectorSym(s, hw, label) { // two halves, one row per cavity; IN / M on the left, OUT / F on the right
  const ys = Object.values(s.rows), y0 = Math.min(...ys) - 6, y1 = Math.max(...ys) + 6;
  const hl = s.kind === 'bulkhead' ? ['IN', 'OUT'] : ['M', 'F'];
  let g = `<rect x="${s.x - hw}" y="${y0}" width="${2 * hw}" height="${y1 - y0}" rx="1" class="sb conn"/><line x1="${s.x}" y1="${y0}" x2="${s.x}" y2="${y1}" class="sl"/>`;
  for (const [n, y] of Object.entries(s.rows)) g += `<text x="${s.x - hw / 2}" y="${y + 1}" class="sp" text-anchor="middle">${n}</text><text x="${s.x + hw / 2}" y="${y + 1}" class="sp" text-anchor="middle">${n}</text>`;
  g += `<text x="${s.x - hw / 2}" y="${y1 + 3.2}" class="sh" text-anchor="middle">${hl[0]}</text><text x="${s.x + hw / 2}" y="${y1 + 3.2}" class="sh" text-anchor="middle">${hl[1]}</text>`;
  return g + `<text x="${s.x}" y="${y0 - 6}" class="stag" text-anchor="middle">${esc(s.tag)}</text><text x="${s.x}" y="${y0 - 2}" class="sfn" text-anchor="middle">${label}</text>`;
}
function symPins(s) {
  if (s.rows) { const hl = s.kind === 'bulkhead' ? ['IN', 'OUT'] : ['M', 'F'], hw = s.kind === 'bulkhead' ? 7 : 6, out = {};
    for (const [n, y] of Object.entries(s.rows)) { out[hl[0] + '.' + n] = [s.x - hw, y]; out[hl[1] + '.' + n] = [s.x + hw, y]; } return out; }
  return s.pins;
}
function symLabel(s) {
  if (s.kind === 'row') return '';
  const d = dev(s.tag) || { desc: '' };
  const at = { fuse: [s.x - 4, s.y - 2, 'end'], coil: [s.x + 7, s.y - 1, 'start'], contact: [s.x - 6, s.y - 2, 'end'], lamp: [s.x, s.y - 9, 'middle'], motor: [s.x + 10, s.y - 4, 'start'],
    battery: [s.x, s.y - 9, 'middle'], mainswitch: [s.x, s.y - 9, 'middle'], stud: [s.x - 4, s.y - 4, 'end'], splice: [s.x + 2.5, s.y - 2.5, 'start'], ground: [s.x + 3, s.y1 + 3, 'start'],
    keyswitch: [s.x - 12, s.y - 15, 'start'], toggle: [s.x - 12, s.y - 15, 'start'], box: [s.x - (s.w || 0) / 2, s.y - (s.h || 0) / 2 - 5, 'start'] }[s.kind] || [s.x, s.y - 8, 'middle'];
  const sub = s.kind === 'coil' || s.kind === 'contact' ? (s.kind === 'coil' ? 'coil' : 'contact') : d.desc.split(',')[0];
  return `<text x="${at[0]}" y="${at[1]}" class="stag" text-anchor="${at[2]}">${esc(s.tag)}</text><text x="${at[0]}" y="${at[1] + 3.4}" class="sfn" text-anchor="${at[2]}">${esc(sub)}</text>`;
}
function pinNumber(s, key, p) {
  if (['stud', 'ground', 'splice', 'battery', 'mainswitch', 'keyswitch', 'row'].includes(s.kind) || s.rows) return '';
  const n = key.split('.').pop(), vertical = ['fuse', 'coil', 'contact'].includes(s.kind);
  const top = vertical && p[1] < s.y;
  return vertical ? `<text x="${p[0] + 1.3}" y="${top ? p[1] + 3 : p[1] - 1}" class="sp">${esc(n)}</text>` : `<text x="${p[0] + (p[0] < s.x ? 1 : -1)}" y="${p[1] - 1.2}" class="sp" text-anchor="${p[0] < s.x ? 'start' : 'end'}">${esc(n)}</text>`;
}
function pieceOfGraphic(num, a, b) {
  const same = (p, t) => pinText(p) === t;
  return S.wires.find(w => w.num === num && ((same(w.a, a) && same(w.b, b)) || (same(w.a, b) && same(w.b, a))));
}
// o: { colour, hiNums: Set of wire numbers, hiDevs: Set of tags, zoneHarnesses(zone) -> [harness id], pinHarness(endKey) -> id | null }
// the page as the wires are now (studio-branch.js draws wires changed on the harness side again); as drawn otherwise
let pageNow = pg => pg;
function schematicSvg(pg, o) {
  pg = pageNow(pg);
  const col = w => { if (!w) return '#9aa5b1'; const r = wireHarness(w); return !o.colour ? '#1d2733' : r.h ? harness(r.h).color : r.src === 'cross' ? '#c8372d' : '#9aa5b1'; };
  const dash = w => { if (!w) return '1.2 1.2'; const r = wireHarness(w); return o.colour && !r.h ? (r.src === 'cross' ? '2.4 1.2' : '1.2 1.2') : 'none'; };
  const P = pts => pts.map(p => p[0] + ',' + p[1]).join(' ');
  let zones = '';
  for (const z of pg.zones) {
    const hs = o.zoneHarnesses(z);
    const hl = o.colour && hs.length ? hs.map(h => ` <tspan class="zh" fill="${harness(h).color}">● ${esc(htag(h))}</tspan>`).join('') : o.colour ? ' <tspan class="zn">· no harness yet</tspan>' : '';
    zones += z.cabinet ? `<rect x="${z.x}" y="${z.y}" width="${z.w}" height="${z.h}" class="cab" data-dev="${z.cabinet}"/><text x="${z.x + 3}" y="${z.y + 6}" class="zt">${esc(z.name)}<tspan class="zs"> cabinet · its inside wiring</tspan>${hl}</text>`
      : `<rect x="${z.x}" y="${z.y}" width="${z.w}" height="${z.h}" class="zone"/><text x="${z.x + 3}" y="${z.y + 6}" class="zt">${esc(z.name)}${hl}</text>`;
  }
  const glands = pg.glands.map(gl => `<path d="M${gl.x - 4},${gl.y - 2.6} h8 l-1,5.2 h-6 z" class="gland"/><text x="${gl.x + 5}" y="${gl.y + 6}" class="sfn">${esc(gl.label)}</text>`).join('');
  let under = '', wires = '', labels = '', hits = '';
  for (const [num, a, b, pts] of pg.wires) {
    const w = pieceOfGraphic(num, a, b), r = w ? wireHarness(w) : null;
    if (o.hiNums.has(num)) under += `<polyline points="${P(pts)}" class="swsel"/>`;
    if (w) wires += `<polyline points="${P(pts)}" class="sw" stroke="${col(w)}" stroke-dasharray="${dash(w)}"/>`;
    else { // split later by an inline connector inserted in the harness: each half in its piece's colour
      const ch = chainOf(num), ta = a.split(':')[0], tb = b.split(':')[0], f = ch.find(c => c.from.dev === ta || c.to.dev === ta) || ch[0], l = ch.find(c => c.from.dev === tb || c.to.dev === tb) || f;
      const m = Math.floor(pts.length / 2); wires += `<polyline points="${P(pts.slice(0, m + 1))}" class="sw" stroke="${col(f && f.w)}"/><polyline points="${P(pts.slice(m))}" class="sw" stroke="${col(l && l.w)}"/>`;
      if (f && l && f !== l) labels += `<g class="inlmark" transform="translate(${pts[m][0]},${pts[m][1]})"><rect x="-2.2" y="-2" width="4.4" height="4" rx=".6"/><line x1="0" y1="-2" x2="0" y2="2"/><text x="3" y="-2">${esc(f.to.dev)}</text></g>`;
    }
    let bi = 0, bl = -1; for (let i = 0; i < pts.length - 1; i++) { const L = Math.abs(pts[i + 1][0] - pts[i][0]) + Math.abs(pts[i + 1][1] - pts[i][1]); if (L > bl) { bl = L; bi = i; } }
    const A = pts[bi], B = pts[bi + 1], horiz = A[1] === B[1];
    labels += horiz ? `<text x="${(A[0] + B[0]) / 2}" y="${A[1] - 1.1}" class="wnum" text-anchor="middle">${esc(num)}</text>` : `<text x="${A[0] + 1.2}" y="${(A[1] + B[1]) / 2 + 1}" class="wnum">${esc(num)}</text>`;
    const tip = `Wire ${num} · ${a} → ${b}` + (r ? ' · ' + (r.h ? htag(r.h) : r.src === 'cross' ? 'between ' + r.cross.map(htag).join(' and ') : 'no harness') : '');
    hits += `<polyline points="${P(pts)}" class="swhit" data-num="${esc(num)}"><title>${esc(tip)}</title></polyline>`;
  }
  let syms = '';
  for (const s of pg.symbols) {
    const d = dev(s.tag);
    let body = s.rows ? connectorSym(s, s.kind === 'bulkhead' ? 7 : 6, s.kind === 'bulkhead' ? 'wall connector' : 'inline connector') : SYM[s.kind](s) + symLabel(s);
    for (const [k, p] of Object.entries(symPins(s))) {
      body += pinNumber(s, k, p);
      const key = endKey(s.tag, k.split('.')[0]);
      if (o.colour && takesHarness(key)) { const hh = o.pinHarness(key); body += `<rect x="${p[0] - 1.1}" y="${p[1] - 1.1}" width="2.2" height="2.2" fill="${hh ? harness(hh).color : '#fff'}" class="pinh"><title>${esc(key)} · ${hh ? htag(hh) : 'no harness'}</title></rect>`; }
    }
    syms += `<g class="ssym ${o.hiDevs.has(s.tag) ? 'sel' : ''}" data-dev="${esc(s.tag)}"><title>${esc(s.tag)} · ${esc(d ? d.desc : '')}</title>${body}</g>`;
  }
  const links = (pg.links || []).map(l => `<line x1="${l[0]}" y1="${l[1]}" x2="${l[2]}" y2="${l[3]}" class="mlink"/>`).join('');
  const dots = (pg.dots || []).map(p => `<circle cx="${p[0]}" cy="${p[1]}" r=".9" class="dotf"/>`).join('');
  const cables = (pg.cables || []).map(c => `<ellipse cx="${c.x}" cy="${c.y}" rx="3.2" ry="${c.ry}" class="cablemark"/><text x="${c.x}" y="${c.y - c.ry - 2}" class="sfn" text-anchor="middle">${esc(c.label)}</text>`).join('');
  const notes = (pg.notes || []).map(n => `<text x="${n.x}" y="${n.y}" class="note">${esc(n.text)}</text>`).join('');
  return `<rect x="20" y="20" width="400" height="272" class="sheet"/>
    <g class="tb"><rect x="330" y="276" width="88" height="15"/><text x="333" y="282" class="tbt">${esc(pg.title)}</text><text x="333" y="288" class="tbs">${esc(typeof projectField === 'function' ? [projectField('LegalOwner'), projectField('ProjectName')].filter(Boolean).join(' · ') : 'demo machine')} · page ${pg.n} / ${SCHEMATIC.length}</text></g>
    ${zones}${under}${wires}${glands}${links}${syms}${dots}${cables}${labels}${notes}${hits}`;
}
