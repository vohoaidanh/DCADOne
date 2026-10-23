/* dcad UI specification — shared helpers of the HTML mockups (documentation only, not app code).
   Data model used by every page (see schematic.data.js / harness.data.js):
     tab      { id, en, vi, groups: [group] }            contextual tab adds  kinds: ['wire', …]
     group    { id, en, vi, items: [item] }
     item     { id, en, vi, icon, size: 'L'|'S'|'C'|'T', key?, value?, step, does, spec? }
              size L = large button, S = small button, C = combo (value shown), T = toggle
              step  = plan step that owns the item (U2.5, U3.4 …) or a milestone / 'Deferred' when later */
(function(){
  const Spec = {};
  Spec.$ = id => document.getElementById(id);
  Spec.esc = s => String(s ?? '').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;');
  Spec.isLater = step => !/^U[0-4]/.test(step || '');
  Spec.stepTag = step => {
    const c = /^U2/.test(step) ? 'u2' : /^U3/.test(step) ? 'u3' : /^U4/.test(step) ? 'u4' : 'later';
    return `<span class="tag ${c}">${Spec.esc(step)}</span>`;
  };
  Spec.label = (o, lang) => (lang === 'vi' && o.vi) ? o.vi : o.en;

  /* ---------- ribbon ---------- */
  Spec.button = (it, lang, opts = {}) => {
    const later = Spec.isLater(it.step);
    const title = `${it.id} · ${it.en}${it.key ? ' (' + it.key + ')' : ''}${later ? ' — ' + it.step : ''}`;
    const lbl = Spec.esc(Spec.label(it, lang));
    if (it.size === 'C')
      return `<div class="rcombo" title="${Spec.esc(title)}" data-id="${it.id}"><span>${lbl}</span><span>${Spec.esc(it.value || '')}</span></div>`;
    const size = it.size === 'L' ? 'L' : 'S';
    const on = opts.pressed && opts.pressed.includes(it.id) ? ' on' : '';
    return `<button class="rb ${size}${later ? ' later' : ''}${on}" title="${Spec.esc(title)}" data-id="${it.id}" tabindex="-1"><span class="ms">${it.icon}</span><span>${lbl}</span></button>`;
  };
  Spec.renderRibbon = (tabsEl, bodyEl, cfg) => {
    const { tabs, ctx = [], active, lang = 'en', collapsed = false, onTab, pressed = [], fileOn = false, keytips = false } = cfg;
    const all = [...tabs, ...ctx];
    let html = `<button class="rtab file${fileOn ? ' on' : ''}" data-t="__file">${lang === 'vi' ? 'Tệp' : 'File'}</button>`;
    html += tabs.map(t => `<button class="rtab${t.id === active && !fileOn ? ' on' : ''}" data-t="${t.id}">${Spec.esc(Spec.label(t, lang))}</button>`).join('');
    if (ctx.length) {
      html += `<span class="ctxlabel">${Spec.esc(ctx.map(c => c.caption || '').filter(Boolean).join(' · '))}</span>`;
      html += ctx.map(t => `<button class="rtab ctxt${t.id === active && !fileOn ? ' on' : ''}" data-t="${t.id}">${Spec.esc(Spec.label(t, lang))}</button>`).join('');
    }
    html += `<button class="collapse" data-t="__collapse" title="Collapse ribbon (Ctrl+F1)">${collapsed ? '⌄' : '⌃'}</button>`;
    tabsEl.innerHTML = html;
    tabsEl.querySelectorAll('[data-t]').forEach(b => b.addEventListener('click', () => onTab && onTab(b.dataset.t)));
    bodyEl.classList.toggle('collapsed', collapsed);
    const tab = all.find(t => t.id === active) || all[0];
    bodyEl.innerHTML = tab.groups.map(g => {
      const L = g.items.filter(i => i.size === 'L'), S = g.items.filter(i => i.size !== 'L');
      const cols = []; for (let i = 0; i < S.length; i += 3) cols.push(S.slice(i, i + 3));
      return `<div class="rgroup"><div class="items">${L.map(i => Spec.button(i, lang, { pressed })).join('')}${cols.map(c => `<div class="col3">${c.map(i => Spec.button(i, lang, { pressed })).join('')}</div>`).join('')}</div><div class="cap">${Spec.esc(Spec.label(g, lang))}</div></div>`;
    }).join('');
    if (keytips) {
      const box = bodyEl.getBoundingClientRect();
      bodyEl.querySelectorAll('[data-id]').forEach((el, i) => {
        const r = el.getBoundingClientRect(); const k = document.createElement('span');
        k.className = 'keytip'; k.textContent = String.fromCharCode(65 + (i % 26));
        k.style.left = (r.left - box.left + 4) + 'px'; k.style.top = (r.top - box.top + 2) + 'px';
        bodyEl.style.position = 'relative'; bodyEl.appendChild(k);
      });
    }
  };

  /* ---------- catalogue tables ---------- */
  Spec.renderTable = (el, head, rows) => {
    el.innerHTML = `<tr>${head.map(h => `<th>${h}</th>`).join('')}</tr>` + rows.map(r => r.grp
      ? `<tr class="grp"><td colspan="${head.length}">${r.grp}</td></tr>`
      : `<tr>${r.map((c, i) => `<td class="${i === 0 ? 'k' : ''}">${c ?? ''}</td>`).join('')}</tr>`).join('');
  };
  Spec.ribbonRows = tab => {
    const rows = [];
    tab.groups.forEach(g => {
      rows.push({ grp: `${Spec.esc(g.en)} · ${Spec.esc(g.vi)}` });
      g.items.forEach(it => rows.push([
        it.id,
        `<span class="ms">${it.icon}</span>${Spec.esc(it.en)}${it.value ? ` <code>${Spec.esc(it.value)}</code>` : ''}`,
        Spec.esc(it.vi),
        it.key ? `<kbd>${Spec.esc(it.key)}</kbd>` : '',
        { L: 'large', S: 'small', C: 'combo', T: 'toggle' }[it.size] || it.size,
        Spec.stepTag(it.step),
        Spec.esc(it.does) + (it.spec ? ` <span class="mono" style="color:var(--ink-3)">[${Spec.esc(it.spec)}]</span>` : '')
      ]));
    });
    return rows;
  };
  Spec.renderCatalog = (pickEl, tableEl, tabs, initial) => {
    let cur = initial || tabs[0].id;
    const draw = () => {
      pickEl.innerHTML = tabs.map(t => `<button class="${t.kinds ? 'c' : ''}" aria-pressed="${t.id === cur}" data-t="${t.id}">${Spec.esc(t.en)}</button>`).join('');
      pickEl.querySelectorAll('button').forEach(b => b.addEventListener('click', () => { cur = b.dataset.t; draw(); }));
      Spec.renderTable(tableEl, ['ID', 'Item (en)', 'vi', 'Key / alias', 'Size', 'Step', 'Behaviour'], Spec.ribbonRows(tabs.find(t => t.id === cur)));
    };
    draw();
  };
  Spec.listRows = (list, cols) => list.map(o => o.grp ? { grp: o.grp } : cols.map(c => typeof c === 'function' ? c(o) : (c === 'step' ? Spec.stepTag(o.step) : Spec.esc(o[c]))));

  /* ---------- left column ---------- */
  Spec.tree = rows => rows.map(r => `<div class="${r[0]}"><span class="ms">${r[1]}</span><span>${r[2]}</span><span class="cnt">${r[3] || ''}</span></div>`).join('');
  Spec.renderProps = (el, P, tabName = 'Props', lang = 'en') => {
    el.innerHTML = `<div class="ph"><span class="ms">tune</span>${lang === 'vi' ? 'Thuộc tính' : 'Properties'}<span class="tabs" style="margin-left:auto"><span class="on">${tabName}</span><span>Display</span><span>History</span></span></div>
      <div class="pselhd"><span class="ms">${P.icon}</span><span><b>${Spec.esc(P.t)}</b><small>${Spec.esc(P.s)}</small></span></div>
      <div class="props">${P.secs.map(([h, rows]) => `<div class="psec"><div class="h"><span class="ms">expand_more</span>${Spec.esc(h)}</div>${rows.map(([a, b]) => `<div class="prow"><span>${Spec.esc(a)}</span><span>${Spec.esc(b) || '&nbsp;'}</span></div>`).join('')}</div>`).join('')}</div>`;
  };

  /* ---------- callouts ---------- */
  Spec.badges = (appEl, list) => {
    appEl.querySelectorAll('.badge').forEach(b => b.remove());
    list.forEach(c => {
      const b = document.createElement('span'); b.className = 'badge'; b.textContent = c.id;
      b.style.left = `calc(${c.x * 100}% - 12px)`; b.style.top = `calc(${c.y * 100}% - 10px)`;
      appEl.appendChild(b);
    });
  };
  Spec.callouts = (el, list) => {
    el.innerHTML = list.map(c => `<li><span class="n">${c.id}</span><span><b>${Spec.esc(c.t)}.</b> ${c.d}</span></li>`).join('');
  };
  Spec.seg = (id, onPick) => {
    const box = Spec.$(id);
    box.querySelectorAll('button').forEach(b => b.addEventListener('click', () => {
      box.querySelectorAll('button').forEach(x => x.setAttribute('aria-pressed', String(x === b)));
      onPick(b.dataset.v);
    }));
  };
  window.Spec = Spec;
})();
