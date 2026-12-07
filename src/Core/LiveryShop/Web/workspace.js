(() => {
  const q = s => document.querySelector(s), qa = (s, r = document) => [...r.querySelectorAll(s)];
  const html = document.documentElement;
  const store = { get(k, d) { try { const v = localStorage.getItem('graphica-nx-' + k); return v === null ? d : JSON.parse(v); } catch (e) { return d; } }, set(k, v) { try { localStorage.setItem('graphica-nx-' + k, JSON.stringify(v)); } catch (e) { } } };
  const el = (tag, cls, inner) => { const e = document.createElement(tag); if (cls) e.className = cls; if (inner != null) e.innerHTML = inner; return e; };
  const svg = d => `<svg viewBox="0 0 18 18" aria-hidden="true"><path d="${d}" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"/></svg>`;
  const fsvg = d => `<svg viewBox="0 0 18 18" aria-hidden="true"><path d="${d}" fill="currentColor"/></svg>`;
  const IC = {
    panelL: svg('M2.5 3.5h13v11h-13zM7 3.5v11'), panelR: svg('M2.5 3.5h13v11h-13zM11 3.5v11'),
    dup: svg('M6 6h9v9H6zM3 12V3h9'), del: svg('M3 5h12M7 5V3h4v2M5 5l1 10h6l1-10'), more: '<svg viewBox="0 0 18 18" aria-hidden="true"><circle cx="4" cy="9" r="1.4" fill="currentColor"/><circle cx="9" cy="9" r="1.4" fill="currentColor"/><circle cx="14" cy="9" r="1.4" fill="currentColor"/></svg>',
    mirX: svg('M9 2v14M6.5 5L2.5 9l4 4zM11.5 5l4 4-4 4z'),
    flipX: svg('M9 2v14M7 4.5L3 13.5h4zM11 4.5l4 9h-4z'), flipY: svg('M2 9h14M4.5 7L13.5 3v4zM4.5 11l9 4v-4z'),
    cenX: svg('M9 2v14M4.5 6h9v6h-9z'), cenY: svg('M2 9h14M6 4.5h6v9H6z'),
    front: svg('M6 2.5h9.5V12H6zM2.5 6H4M2.5 6v9.5H12V14'), back: svg('M2.5 6H12v9.5H2.5zM6 4V2.5h9.5V12H14'),
    rotL: svg('M3.5 9a5.5 5.5 0 105.5-5.5H6M8 1.5l-2 2 2 2'), rotR: svg('M14.5 9A5.5 5.5 0 119 3.5h3M10 1.5l2 2-2 2'),
    alL: svg('M2.5 2v14M5 5h9v3H5zM5 10h5v3H5z'), alCX: svg('M9 2v14M4 5h10v3H4zM6.5 10h5v3h-5z'), alR: svg('M15.5 2v14M4 5h9v3H4zM8 10h5v3H8z'),
    alT: svg('M2 2.5h14M5 5v9h3V5zM10 5v5h3V5z'), alCY: svg('M2 9h14M5 4v10h3V4zM10 6.5v5h3v-5z'), alB: svg('M2 15.5h14M5 4v9h3V4zM10 8v5h3V8z'),
    disH: svg('M2.5 2v14M15.5 2v14M6 5.5h2v7H6zM10 5.5h2v7h-2z'), disV: svg('M2 2.5h14M2 15.5h14M5.5 6v2h7V6zM5.5 10v2h7v-2z'), sheet: svg('M2.5 2.5h13v13h-13zM9 6v6M6 9h6'),
    link: svg('M7.5 10.5l3-3M6 8.5L4.5 10a2.5 2.5 0 003.5 3.5L9.5 12M12 9.5L13.5 8A2.5 2.5 0 0010 4.5L8.5 6'),
    unlink: svg('M6 8.5L4.5 10a2.5 2.5 0 003.5 3.5L9.5 12M12 9.5L13.5 8A2.5 2.5 0 0010 4.5L8.5 6M3 3l2 2M15 15l-2-2'),
    group: svg('M2 5h5l1.5 1.5H16V14H2z'), plus: svg('M9 3.5v11M3.5 9h11'), chev: svg('M5 7l4 4 4-4'),
    exp: svg('M9 2.5v9M5.5 8L9 11.5 12.5 8M3 13.5v2h12v-2'),
    nav: svg('M9 16A7 7 0 109 2a7 7 0 000 14zM7 7a2 2 0 113 1.7c-.6.4-1 .8-1 1.6M9 12.6v.1'),
    close: svg('M4.5 4.5l9 9M13.5 4.5l-9 9'), layers: svg('M9 2.5l7 3.5-7 3.5-7-3.5zM2 9.5l7 3.5 7-3.5M2 12.5l7 3.5 7-3.5'),
    rect: fsvg('M2 4h14v10H2z'), ellipse: fsvg('M9 15.5a6.5 6.5 0 100-13 6.5 6.5 0 000 13z'), tri: fsvg('M9 2l7 14H2z'), poly: fsvg('M9 1.5l7 5-2.7 8.5H4.7L2 6.5z'),
    stripe: fsvg('M6 3h10l-4 12H2z'), custom: svg('M3 14l3-9 5 4 4-6M3 14h0M6 5h0M11 9h0M15 3h0'), text: fsvg('M3 3h12v3h-2V5h-3v9h2v2H6v-2h2V5H5v1H3z'),
    arc: svg('M2.5 13a7 7 0 0113 0'), number: '<svg viewBox="0 0 18 18" aria-hidden="true"><rect x="1.5" y="2.5" width="15" height="13" rx="3" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="9" y="12.5" text-anchor="middle" font-size="8.5" font-weight="800" fill="currentColor" font-family="sans-serif">23</text></svg>',
    image: svg('M2.5 3.5h13v11h-13zM4.5 12.5l3-3.5 2.5 2.5 1.5-1.5 2 2.5M12 6.5h0'), library: svg('M2.5 2.5h5.5v5.5H2.5zM10.5 5.25a2.75 2.75 0 105.5 0 2.75 2.75 0 10-5.5 0M5.25 10.5l3 5h-6zM13.25 10.5l.9 1.9 2 .3-1.5 1.4.4 2-1.8-1-1.8 1 .4-2-1.5-1.4 2-.3z'),
    imp: svg('M9 2v9M5 7l4 4 4-4M3 13v3h12v-3'), checker: fsvg('M2 2h4v4H2zM10 2h4v4h-4zM6 6h4v4H6zM14 6h2v4h-2zM2 10h4v4H2zM10 10h4v4h-4zM6 14h4v2H6zM14 14h2v2h-2z'),
    carbon: '<svg viewBox="0 0 18 18" aria-hidden="true"><path d="M2 2h7v7H2zM9 9h7v7H9z" fill="currentColor"/><path d="M9 2h7v7H9zM2 9h7v7H2z" fill="currentColor" opacity=".45"/></svg>',
    halftone: '<svg viewBox="0 0 18 18" aria-hidden="true"><circle cx="3.5" cy="9" r="2.6" fill="currentColor"/><circle cx="9" cy="9" r="1.8" fill="currentColor"/><circle cx="14" cy="9" r="1" fill="currentColor"/></svg>',
    adjust: '<svg viewBox="0 0 18 18" aria-hidden="true"><circle cx="9" cy="9" r="6.5" fill="none" stroke="currentColor" stroke-width="1.5"/><path d="M9 2.5a6.5 6.5 0 010 13z" fill="currentColor"/></svg>',
    brush: svg('M15.5 2.5l-7 7 1.5 1.5 7-7zM7.5 10.5c-2 0-3 1.2-3 2.8 0 1-.8 1.7-2 1.7 1.2 1.5 3.5 2 5.3.8 1.4-1 1.4-3 .2-4.2z')
  };

  const LV = window.graphicaNx;
  if (!q('.main') || !LV) return;
  const histUI = () => LV.histUI();
  const main = q('.main'), stage = q('#stage'), leftP = q('aside.l'), rightP = q('aside.r'), layP = q('#layP');
  const fire = (n, type) => n.dispatchEvent(new Event(type, { bubbles: true }));

  /* ---------- workspace frame ---------- */
  const rail = el('nav', 'nxRail'); rail.setAttribute('aria-label', 'Tools');
  const view = el('div', 'nxView'), bar = el('div', 'nxBar');
  const gl = el('div', 'nxGrip'), gr = el('div', 'nxGrip'); gl.id = 'nxGL'; gr.id = 'nxGR';
  gl.title = 'Drag to resize. Double-click to hide the panel'; gr.title = gl.title;
  main.insertBefore(rail, leftP);
  stage.replaceWith(view); view.append(bar, stage);
  main.insertBefore(gl, view); view.after(gr);
  new MutationObserver(() => { view.classList.toggle('is3d', stage.classList.contains('is3d')); view.classList.toggle('split', stage.classList.contains('split')); }).observe(stage, { attributes: true, attributeFilter: ['class'] });

  const widths = store.get('widths', { l: 256, r: 292 }), hiddenP = store.get('hidden', { l: false, r: false });
  const LIM = { l: [220, 400], r: [260, 460] };
  const fitWidths = () => {
    const room = innerWidth - 40 - 12 - 360;
    for (const k of ['l', 'r']) widths[k] = Math.max(LIM[k][0], Math.min(LIM[k][1], widths[k]));
    if (widths.l + widths.r > room) { const k = room / (widths.l + widths.r); widths.l = Math.max(LIM.l[0], Math.round(widths.l * k)); widths.r = Math.max(LIM.r[0], Math.round(widths.r * k)); }
  };
  const applyPanels = () => {
    fitWidths();
    main.style.setProperty('--nxL', widths.l + 'px'); main.style.setProperty('--nxR', widths.r + 'px');
    main.classList.toggle('nxNoL', !!hiddenP.l); main.classList.toggle('nxNoR', !!hiddenP.r);
    qa('[data-nxpanel]').forEach(b => b.setAttribute('aria-pressed', !hiddenP[b.dataset.nxpanel]));
  };
  addEventListener('resize', applyPanels);
  const togglePanel = (side, force) => { hiddenP[side] = force ?? !hiddenP[side]; store.set('hidden', hiddenP); applyPanels(); };
  LV.panels = { hide() { const was = { l: hiddenP.l, r: hiddenP.r }; hiddenP.l = hiddenP.r = true; applyPanels(); return was; }, restore(was) { if (!was) return; hiddenP.l = was.l; hiddenP.r = was.r; applyPanels(); } };
  for (const [g, side] of [[gl, 'l'], [gr, 'r']]) {
    g.addEventListener('dblclick', () => togglePanel(side));
    g.addEventListener('pointerdown', e => {
      if (e.button !== 0) return;
      e.preventDefault(); g.setPointerCapture(e.pointerId); g.classList.add('on'); html.classList.add('nxResizing');
      const x0 = e.clientX, w0 = hiddenP[side] ? 0 : widths[side], [lo, hi] = LIM[side];
      const mv = ev => {
        const w = side === 'l' ? w0 + ev.clientX - x0 : w0 - (ev.clientX - x0);
        if (w < lo * 0.6) { if (!hiddenP[side]) { hiddenP[side] = true; applyPanels(); } return; }
        hiddenP[side] = false; widths[side] = Math.round(Math.max(lo, Math.min(hi, w))); applyPanels();
      };
      const up = () => { g.classList.remove('on'); html.classList.remove('nxResizing'); g.removeEventListener('pointermove', mv); store.set('widths', widths); store.set('hidden', hiddenP); };
      g.addEventListener('pointermove', mv); g.addEventListener('pointerup', up, { once: true }); g.addEventListener('pointercancel', up, { once: true });
    });
  }

  /* ---------- tool rail ---------- */
  const GROUPS = [['select'], ['brush', 'eraser', 'smudge', 'blurb', 'clone', 'finbrush'], ['pen', 'line'], ['bucket', 'gradient'], ['wand'], ['eyedrop']];
  const NAMES = { select: 'Select', brush: 'Brush', eraser: 'Eraser', smudge: 'Smudge', blurb: 'Blur brush', clone: 'Clone', finbrush: 'Finish brush', pen: 'Pen', line: 'Line', bucket: 'Paint bucket', gradient: 'Gradient', wand: 'Magic wand', eyedrop: 'Eyedropper' };
  const toolBtn = t => q(`.tools [data-tool="${t}"]`) || q(`.nxRail [data-tool="${t}"]`);
  const toolInfo = {};
  for (const b of qa('.tools [data-tool]')) {
    const tt = b.title || '', m = /^([^:]+):\s*(.*)$/.exec(tt), k = /\(([A-Z])\)/.exec(tt), t = b.dataset.tool;
    toolInfo[t] = { name: NAMES[t] || (m ? m[1] : b.textContent.trim()), desc: m ? m[2].replace(/\s*\([A-Z]\)/, '') : '', key: k ? k[1] : '', icon: b.querySelector('svg')?.outerHTML || '' };
    b.title = `${toolInfo[t].name}: ${toolInfo[t].desc}${toolInfo[t].key ? ` (${toolInfo[t].key})` : ''}`;
  }
  GROUPS.forEach((g, i) => { if (i) rail.append(el('hr')); for (const t of g) { const b = toolBtn(t); if (b) rail.append(b); } });
  rail.append(el('div', 'nxFill'));
  const well = el('label', 'nxWell'); well.title = 'Brush color: used by the brush, bucket and gradient';
  well.innerHTML = '<input type="color" aria-label="Brush color">';
  const wellIn = well.querySelector('input'), bColor = q('#bColor');
  wellIn.addEventListener('input', () => { bColor.value = wellIn.value; fire(bColor, 'input'); });
  wellIn.addEventListener('change', () => { bColor.value = wellIn.value; fire(bColor, 'change'); });
  const syncWell = () => { const c = LV.brush.color || bColor.value; if (c && wellIn.value !== c && document.activeElement !== wellIn) wellIn.value = c; };
  bColor.addEventListener('input', syncWell);
  new MutationObserver(syncWell).observe(q('#bChips'), { childList: true });

  /* ---------- left panel: tool settings, insert, colors ---------- */
  const secs = store.get('secs', { insert: true, colors: true, transform: true, appearance: true, material: false, symmetry: false, effects: false, text: true, shape: true, layer: false, align: true, combine: false, group: true, adjust: true, brushAdv: false });
  const section = (id, title, body, cls) => {
    const d = el('details', 'nxSec' + (cls ? ' ' + cls : '')); d.dataset.nxsec = id; if (secs[id] !== false) d.open = true;
    d.innerHTML = `<summary>${title}</summary>`;
    const b = el('div', 'nxSB'); d.append(b); if (body) b.append(...[].concat(body));
    d.addEventListener('toggle', () => { secs[id] = d.open; store.set('secs', secs); });
    return d;
  };
  const toolSec = q('.tools').closest('section');
  const head = el('div', 'nxPH'); head.id = 'nxToolHead';
  const body = el('div', 'nxToolBody');
  const selHint = el('p', 'note', 'Click a shape to pick it. Shift-click or drag a box to pick several. Double-click a shape to edit its points.');
  const brushBox = q('#brushBox'), brushF = brushBox.querySelector('.f');
  const adv = section('brushAdv', 'Advanced', null, 'nxIn nxAdv'), advF = el('div', 'f');
  adv.open = true; adv.querySelector('summary').addEventListener('click', e => e.preventDefault());
  adv.querySelector('.nxSB').append(advF);
  for (const id of ['bFlow', 'bSpace', 'bPress', 'bStdRes']) { const l = q('#' + id)?.closest('label'); if (l) advF.append(l); }
  (q('#brushNote') ? q('#brushNote').before(adv) : brushBox.append(adv));
  body.append(brushBox, q('#areaBox'), q('#penNote'), q('#lineNote'), selHint);

  const addSec = q('.adds').closest('section'), teamBox = q('#teamBox'), swBox = q('#swBox');
  const addBtn = k => addSec.querySelector(`[data-add="${k}"]`);
  const INSERT = [
    ['Shapes', [['rect', 'Rectangle', 'A rectangle you can resize, rotate and round off'], ['ellipse', 'Ellipse', 'A circle or oval'], ['tri', 'Triangle', 'A triangle you can stretch and turn'], ['poly', 'Polygon', 'Any number of sides. Raise Star depth for a star'], ['stripe', 'Stripe', 'A slanted racing stripe'], ['custom', 'Custom', 'Draw your own shape with the Pen tool (P)']]],
    ['Text', [['text', 'Text', 'Words such as a sponsor or driver name'], ['arc', 'Arc text', 'Text that bends along an arc'], ['number', 'Number', 'A race number with a background panel']]],
    ['Graphics', [['image', 'Image', 'Your logo or picture (PNG, SVG, TGA)'], ['library', 'Library', 'Ready-made number panels, stripes, patterns and materials'], ['import', 'Import', 'Pictures or Photoshop layers from your PC. You can also drop files on the editor or paste with Ctrl+V']]]
  ];
  const importB = q('#importB'), adjustB = addBtn('adjust');
  const insertBody = [];
  for (const [g, items] of INSERT) {
    const grid = el('div', 'nxAdds');
    for (const [k, label, tip] of items) {
      let b;
      if (k === 'custom') { b = el('button', 'btn'); b.addEventListener('click', () => LV.ui && q('.nxRail [data-tool=pen]').click()); }
      else if (k === 'library') b = q('#libB');
      else if (k === 'import') b = importB;
      else b = addBtn(k);
      if (!b) continue;
      b.removeAttribute('style'); b.className = 'btn';
      b.innerHTML = `${IC[k === 'import' ? 'imp' : k] || ''}<span class="lbl">${label}</span>`;
      b.title = `${label}: ${tip}`;
      grid.append(b);
    }
    insertBody.push(el('div', 'nxSub', g), grid);
  }
  const insertSec = section('insert', 'Insert', insertBody);
  const recent = el('div', 'chips'); recent.id = 'nxRecent';
  const swHead = el('div', 'nxSub', 'Swatches'), recHead = el('div', 'nxSub', 'Recent');
  const teamHead = el('div', 'nxSub', 'Team colors');
  teamHead.title = 'Pick these in a shape\'s color list to link them. Changing one here recolors every linked shape';
  const lScroll = el('div', 'nxLScroll'), colorsWrap = el('div', 'nxColors');
  lScroll.append(body, insertSec);
  colorsWrap.append(section('colors', 'Colors', [el('div', 'nxSub', 'Brush color'), well, teamHead, teamBox, swHead, swBox, recHead, recent]));
  const parked = el('div', 'hidden'); parked.append(adjustB);
  leftP.replaceChildren(head, lScroll, colorsWrap, parked);
  toolSec.remove(); addSec.remove();

  const toolHead = () => {
    const t = LV.tool, i = toolInfo[t] || { name: t };
    head.innerHTML = `${i.icon || ''}<span class="nxGrow">${i.name}</span>${i.key ? `<kbd title="Shortcut">${i.key}</kbd>` : ''}`;
    selHint.classList.toggle('hidden', t !== 'select');
    insertSec.classList.toggle('hidden', t !== 'select');
    adv.classList.toggle('hidden', !qa('label:not(.hidden)', advF).length);
    const empty = qa('#brushBox,#areaBox,#penNote,#lineNote,.nxToolBody>.note').every(n => n.classList.contains('hidden') || !n.textContent.trim());
    body.classList.toggle('hidden', empty && t !== 'select');
    if (i.desc && t !== 'select' && !qa('.nxToolBody>.note:not(.hidden)').some(n => n.textContent.trim())) {
      let d = body.querySelector('.nxDesc'); if (!d) { d = el('p', 'note nxDesc'); body.prepend(d); }
      d.textContent = i.desc[0].toUpperCase() + i.desc.slice(1) + '.'; d.classList.remove('hidden'); body.classList.remove('hidden');
    } else body.querySelector('.nxDesc')?.classList.add('hidden');
    syncWell(); ranges();
  };

  /* recent colors */
  let recentC = store.get('recent', []);
  const recentUI = () => {
    recent.innerHTML = recentC.length ? recentC.map(c => `<button class="chip" data-nxc="${c}" title="${c}" style="background:${c}"></button>`).join('') : '<span class="nxEmptyLine">Colors you use show here.</span>';
  };
  const pushRecent = c => { c = String(c || '').toLowerCase(); if (!/^#[0-9a-f]{6}$/.test(c)) return; recentC = [c, ...recentC.filter(x => x !== c)].slice(0, 16); store.set('recent', recentC); recentUI(); };
  recent.addEventListener('click', e => { const b = e.target.closest('[data-nxc]'); if (b) { LV.useColour(b.dataset.nxc); pushRecent(b.dataset.nxc); } });
  recent.addEventListener('contextmenu', e => { const b = e.target.closest('[data-nxc]'); if (!b) return; e.preventDefault(); recentC = recentC.filter(c => c !== b.dataset.nxc); store.set('recent', recentC); recentUI(); });
  document.addEventListener('change', e => { const t = e.target; if (t instanceof HTMLInputElement && t.type === 'color' && !t.closest('.team')) pushRecent(t.value); }, true);
  document.addEventListener('click', e => { const b = e.target.closest && e.target.closest('.chip[data-col],.chip[data-sw]'); if (b) pushRecent(b.dataset.col || b.dataset.sw); }, true);
  recentUI();

  /* ---------- view bar ---------- */
  const hud = q('.hud'), vmode = hud.querySelector('.vmode');
  q('#v2dB').title = 'Flat paint sheet (2)'; q('#v3B').title = 'Paint on the 3D car (3)';
  const zoomL = q('#zoomL'), fitB = q('#fitB');
  fitB.title = 'Fit to view: the whole sheet, or the whole car in 3D (0)';
  const zoomTb = el('span', 'tb'); zoomTb.setAttribute('role', 'group'); zoomTb.setAttribute('aria-label', 'Zoom');
  zoomTb.append(fitB, zoomL);
  const pl = el('button', 'btn nxIB', IC.panelL); pl.dataset.nxpanel = 'l'; pl.title = 'Show or hide the left panel (Tab hides both)'; pl.setAttribute('aria-label', 'Left panel');
  const pr = el('button', 'btn nxIB', IC.panelR); pr.dataset.nxpanel = 'r'; pr.title = 'Show or hide the right panel (Tab hides both)'; pr.setAttribute('aria-label', 'Right panel');
  pl.addEventListener('click', () => togglePanel('l')); pr.addEventListener('click', () => togglePanel('r'));
  const expS = el('button', 'btn nxIB', IC.exp); expS.title = 'Export settings: iRacing ID, files, live sync and project files'; expS.setAttribute('aria-label', 'Export settings');
  expS.addEventListener('click', () => openDrawer());
  bar.append(pl, hud, el('span', 'nxGrow'), zoomTb, expS, pr);
  hud.prepend(vmode);

  /* grid & snapping popover */
  const gridB = q('#gridB'), gridS = q('#gridS'), G = LV.grid;
  gridB.title = 'Grid: show a grid on the sheet and the car';
  const gridMore = el('button', 'btn ib nxChev', IC.chev); gridMore.title = 'Grid and snapping options'; gridMore.setAttribute('aria-label', 'Grid and snapping options'); gridMore.setAttribute('aria-haspopup', 'dialog');
  gridS.after(gridMore);
  const pop = el('div', 'nxPop hidden'); pop.setAttribute('role', 'dialog'); pop.setAttribute('aria-label', 'Grid and snapping');
  pop.innerHTML = '<div class="nxSub">Grid</div><div class="f"><label class="chk w"><input type="checkbox" data-g="on">Show grid</label><label class="w nxGs">Spacing</label><label class="w">Opacity<input type="range" data-g="op" min="0.05" max="1" step="0.05"></label></div>'
    + '<p class="note">Lines spread out as you zoom out so they never crowd.</p><div class="nxSub">Snapping</div><div class="f"><label class="chk w"><input type="checkbox" data-g="snap">Snap to the grid</label><label class="chk w"><input type="checkbox" data-g="snapLayers">Snap to shapes, the sheet and guides</label></div><p class="note">Hold Alt while dragging to move freely.</p>';
  pop.querySelector('.nxGs').append(gridS);
  document.body.append(pop);
  const popUI = () => { for (const i of qa('[data-g]', pop)) { if (i.type === 'checkbox') i.checked = !!G[i.dataset.g]; else i.value = G[i.dataset.g]; } ranges(); };
  pop.addEventListener('input', e => { const k = e.target.dataset.g; if (!k) return; G[k] = e.target.type === 'checkbox' ? e.target.checked : +e.target.value; LV.viewUI(); });
  const placePop = (p, anchor) => { const r = anchor.getBoundingClientRect(); p.style.left = Math.max(8, Math.min(innerWidth - p.offsetWidth - 8, r.left - 20)) + 'px'; p.style.top = (r.bottom + 6) + 'px'; };
  gridMore.addEventListener('click', () => { const open = pop.classList.toggle('hidden') === false; gridMore.setAttribute('aria-pressed', open); if (open) { popUI(); placePop(pop, gridMore); } });
  gridB.addEventListener('click', () => setTimeout(popUI));
  document.addEventListener('pointerdown', e => { if (!pop.classList.contains('hidden') && !pop.contains(e.target) && !gridMore.contains(e.target)) { pop.classList.add('hidden'); gridMore.setAttribute('aria-pressed', 'false'); } }, true);

  /* ---------- 3D bar ---------- */
  const CAMS = { front3: ['Front ¾', 'Three-quarter view from the front'], side: ['Side', 'Side view'], rear3: ['Rear ¾', 'Three-quarter view from the back'], front: ['Front', 'Straight on from the front'], top: ['Top', 'From above'] };
  const fix3d = wrap => {
    const vb = wrap.querySelector('.v3bar'), vs = wrap.querySelector('.v3view');
    if (!vb || !vs || vb.dataset.nx) return;
    vb.dataset.nx = '1';
    const tb = vs.closest('.tb'), home = tb.querySelector('[data-v3=home]');
    const camG = el('span', 'nxCams'); camG.setAttribute('role', 'group'); camG.setAttribute('aria-label', 'Camera views');
    [...vs.options].filter(o => o.value).forEach((o, i) => {
      const [name, tip] = CAMS[o.value] || [o.textContent, o.textContent];
      const b = el('button', 'btn nxCam'); b.textContent = name; b.title = `${name}: ${tip} (Alt+${i + 1})`; b.dataset.nxcam = o.value;
      b.addEventListener('click', () => { vs.value = o.value; fire(vs, 'change'); });
      camG.append(b);
    });
    vs.options[0].textContent = 'View';
    tb.insertBefore(camG, vs);
    tb.insertBefore(el('hr'), home);
    if (home) home.title = 'Recenter: put the car back in the middle';
    const nav = el('button', 'btn ib', IC.nav); nav.title = 'Moving around: right-drag turns the car, middle-drag moves it, scroll zooms where you point. Hold right-click and use W A S D to fly';
    nav.setAttribute('aria-label', 'How to move around');
    tb.append(nav);
    const dupLoad = vb.querySelector('.tb [data-v3=load]'); if (dupLoad) dupLoad.classList.add('hidden');
    const carB = vb.querySelector('.v3car'); if (carB) carB.title = '3D car: pick a downloaded model or another version';
    const tips = { part: 'Paintable part: pick which part of the model your paint goes on', night: 'Night: turn the room lights down', light: 'Room and lighting settings', spin: 'Turntable: spin the car slowly', shot: 'Save a picture of this view' };
    for (const [k, t] of Object.entries(tips)) { const b = vb.querySelector(`[data-v3=${k}]`); if (b) b.title = t; }
  };
  const look3d = () => { const w = stage.querySelector('.v3'); if (w) fix3d(w); };
  new MutationObserver(look3d).observe(stage, { childList: true, subtree: true });
  look3d();
  addEventListener('keydown', e => {
    if (!e.altKey || e.ctrlKey || !/^Digit[1-5]$/.test(e.code) || !stage.classList.contains('is3d')) return;
    const b = qa('.v3bar [data-nxcam]')[+e.code.slice(5) - 1]; if (b) { e.preventDefault(); b.click(); }
  }, true);

  /* ---------- right column: layers ---------- */
  const layHead = layP.querySelector('.layHead'), newGroup = q('#newGroup'), layList = q('#layers');
  const tabs = el('div', 'nxTabs'); tabs.setAttribute('role', 'tablist');
  tabs.innerHTML = '<button role="tab" data-nxlt="layers" aria-selected="true">Layers</button><button role="tab" data-nxlt="history" aria-selected="false">History</button><span class="nxGrow"></span>';
  const addLay = el('button', 'ico nxAddLay', IC.plus); addLay.title = 'Add a layer'; addLay.setAttribute('aria-label', 'Add a layer'); addLay.setAttribute('aria-haspopup', 'menu');
  tabs.append(addLay);
  const layOpts = el('div', 'nxLayOpts');
  layOpts.innerHTML = `<select class="nxBlend" aria-label="Blend mode" title="Blend: how the selected layer mixes with the layers under it">${Object.entries(LV.BLENDS).map(([k, v]) => `<option value="${k}">${v}</option>`).join('')}</select>`
    + '<label class="nxOpac" title="Opacity of the selected layer"><span>Opacity</span><input type="range" min="0" max="100" step="1" aria-label="Opacity"><input type="number" min="0" max="100" step="1" aria-label="Opacity in percent"><i>%</i></label>';
  const blendSel = layOpts.querySelector('select'), opR = layOpts.querySelector('input[type=range]'), opN = layOpts.querySelector('input[type=number]');
  const layBody = el('div', 'nxLayBody'), histBody = el('div', 'nxHistBody hidden'), foot = el('div', 'nxLayFoot');
  const histPane = q('[data-pane=history]'); histPane.removeAttribute('data-pane'); histPane.classList.remove('hidden', 'pane');
  histBody.append(...histPane.childNodes); histPane.remove();
  histBody.querySelector('.note').textContent = 'Click a step to go back to it. Your next change drops the faded steps.';
  layHead.remove(); layBody.append(layList);
  const fb = (cls, icon, title, fn) => { const b = el('button', 'ico ' + cls, icon); b.title = title; b.setAttribute('aria-label', title.replace(/[:(].*$/, '').trim()); b.addEventListener('click', fn); return b; };
  newGroup.title = 'Group the selected layers (Ctrl+G)'; newGroup.innerHTML = IC.group;
  const opBtn = (single, multi) => () => { const b = q(`#props [data-op="${single}"]`) || q(`#props [data-mo="${multi || single}"]`); if (b) b.click(); };
  const fMir = fb('nxMir', IC.mirX, 'Mirror copy to the other side of the car (M)', opBtn('mirrorX'));
  const fDup = fb('nxDup', IC.dup, 'Duplicate (Ctrl+D)', opBtn('dup'));
  const fDel = fb('nxDel', IC.del, 'Delete (Del)', opBtn('del'));
  const fMore = fb('nxMore', IC.more, 'More: merge, order, hide, lock and rename', () => {
    const r = fMore.getBoundingClientRect(), L = LV.sels.length ? LV.sels[LV.sels.length - 1] : null;
    if (L) LV.layerMenu(r.left, r.top - 4, L);
  });
  const opV = el('span', 'nxOp');
  foot.append(opV, el('span', 'nxGrow'), newGroup, fMir, fDup, fDel, fMore);
  layP.querySelector('section').replaceChildren(tabs, layOpts, layBody, histBody, foot);
  let layTab = 'layers';
  const setLayTab = n => {
    layTab = n; qa('[data-nxlt]', tabs).forEach(b => b.setAttribute('aria-selected', b.dataset.nxlt === n));
    for (const x of [layBody, foot, layOpts, addLay]) x.classList.toggle('hidden', n !== 'layers');
    histBody.classList.toggle('hidden', n !== 'history');
    if (n === 'history') histUI();
  };
  tabs.addEventListener('click', e => { const b = e.target.closest('[data-nxlt]'); if (b) setLayTab(b.dataset.nxlt); });

  const propIn = k => q(`#props [data-gp="${k}"]`) || q(`#props [data-k="${k}"]`);
  blendSel.addEventListener('change', () => { const i = propIn('blend'); if (i) { i.value = blendSel.value; fire(i, 'change'); } });
  const setOp = (v, type) => { v = Math.max(0, Math.min(100, +v || 0)); opR.value = opN.value = v; const i = propIn('opacity'); if (i) { i.value = v / 100; fire(i, type); } ranges(); };
  opR.addEventListener('input', () => setOp(opR.value, 'input')); opR.addEventListener('change', () => setOp(opR.value, 'change'));
  opN.addEventListener('change', () => setOp(opN.value, 'change'));
  opN.addEventListener('keydown', e => e.stopPropagation());
  const layOptsUI = () => {
    const b = propIn('blend'), o = propIn('opacity');
    blendSel.disabled = !b; opR.disabled = opN.disabled = !o;
    layOpts.classList.toggle('nxOff', !b && !o);
    if (b && document.activeElement !== blendSel) blendSel.value = b.value || 'normal';
    if (o && document.activeElement !== opN) { const v = Math.round(+o.value * 100); opR.value = opN.value = isNaN(v) ? 100 : v; }
    if (!o) opR.value = opN.value = 100;
  };

  const addMenu = el('div', 'nxMenu hidden'); addMenu.setAttribute('role', 'menu');
  const ADDS = [['rect', 'Rectangle', IC.rect], ['text', 'Text', IC.text], ['image', 'Image…', IC.image], ['brush', 'Brush layer', IC.brush], null, ['adjust', 'Adjustment layer', IC.adjust], ['group', 'Group from selection', IC.group, 'Ctrl+G'], null, ['import', 'Import pictures or PSD…', IC.imp]];
  addMenu.innerHTML = ADDS.map(a => a ? `<button role="menuitem" data-nxadd="${a[0]}">${a[2]}<b>${a[1]}</b>${a[3] ? `<span>${a[3]}</span>` : ''}</button>` : '<hr>').join('');
  document.body.append(addMenu);
  const closeAdd = () => addMenu.classList.add('hidden');
  addLay.addEventListener('click', () => {
    if (!addMenu.classList.contains('hidden')) { closeAdd(); return; }
    addMenu.querySelector('[data-nxadd=group]').disabled = LV.sels.length < 1;
    addMenu.classList.remove('hidden');
    const r = addLay.getBoundingClientRect(); addMenu.style.left = Math.max(8, Math.min(innerWidth - addMenu.offsetWidth - 8, r.right - addMenu.offsetWidth)) + 'px'; addMenu.style.top = (r.bottom + 4) + 'px';
  });
  addMenu.addEventListener('click', e => {
    const b = e.target.closest('[data-nxadd]'); if (!b || b.disabled) return; closeAdd();
    const k = b.dataset.nxadd;
    if (k === 'adjust') adjustB.click();
    else if (k === 'group') newGroup.click();
    else if (k === 'import') importB.click();
    else if (k === 'brush') { q('.nxRail [data-tool=brush]').click(); toastSoon('Paint on the sheet or the car. A new brush layer is made when you start.'); }
    else q(`[data-add="${k}"]`)?.click();
  });
  document.addEventListener('pointerdown', e => { if (!addMenu.classList.contains('hidden') && !addMenu.contains(e.target) && !addLay.contains(e.target)) closeAdd(); }, true);
  addEventListener('keydown', e => { if (e.key === 'Escape') { closeAdd(); pop.classList.add('hidden'); } }, true);
  const toastSoon = m => { const t = q('#toast'); if (!t) return; t.textContent = m; t.classList.add('on'); clearTimeout(toastSoon.t); toastSoon.t = setTimeout(() => t.classList.remove('on'), 3200); };

  const rTabs = rightP.querySelector('.tabs');
  rTabs.querySelector('[data-tab=layer]').textContent = 'Properties';
  rTabs.querySelector('[data-tab=car]').textContent = 'Car';
  rTabs.querySelector('[data-tab=export]').remove(); rTabs.querySelector('[data-tab=history]').remove();
  const hsplit = q('#laySplit'); if (hsplit) { hsplit.title = 'Drag to share the space between Layers and Properties'; hsplit.setAttribute('role', 'separator'); hsplit.setAttribute('aria-orientation', 'horizontal'); }

  /* export drawer */
  const scrim = el('div', 'nxScrim'), drawer = el('div', 'nxDrawer');
  drawer.setAttribute('role', 'dialog'); drawer.setAttribute('aria-label', 'Export settings');
  const dHead = el('div', 'nxPH', `${IC.exp}<span class="nxGrow">Export settings</span>`);
  const dClose = el('button', 'ico', IC.close); dClose.title = 'Close (Esc)'; dClose.setAttribute('aria-label', 'Close');
  dHead.append(dClose);
  const dBody = el('div', 'nxDB'), expPane = q('[data-pane=export]');
  expPane.removeAttribute('data-pane'); expPane.classList.remove('hidden');
  const eh = el('h2', null, document.documentElement.classList.contains('nxHost') ? 'Save to iRacing' : 'Paint files'); expPane.querySelector('section').prepend(eh);
  dBody.append(expPane); drawer.append(dHead, dBody); document.body.append(scrim, drawer);
  const openDrawer = () => { LV.imgUI(); scrim.classList.add('on'); drawer.classList.add('on'); setTimeout(() => (drawer.querySelector('#cust') || dClose).focus(), 60); };
  const closeDrawer = () => { scrim.classList.remove('on'); drawer.classList.remove('on'); };
  scrim.addEventListener('click', closeDrawer); dClose.addEventListener('click', closeDrawer);
  addEventListener('keydown', e => { if (e.key === 'Escape' && drawer.classList.contains('on') && !q('.cpk:not(.hidden)') && !q('.pPop:not(.hidden)')) { e.stopPropagation(); closeDrawer(); } }, true);

  /* ---------- hooks into the editor ---------- */
  LV.hook('showTab', (o, n) => { if (n === 'export') { openDrawer(); return; } if (n === 'history') { togglePanel('r', false); setLayTab('history'); return; } o(n); });
  LV.hook('histUI', o => { if (layTab === 'history') { const c = LV.curTab; LV.curTab = 'history'; try { o(); } finally { LV.curTab = c; } } });
  LV.hook('setTool', (o, t) => { o(t); toolHead(); });
  LV.hook('props', o => { LV.showMore = true; o(); shapeProps(); numbers(); ranges(); layOptsUI(); });
  LV.hook('ui', o => { o(); afterUi(); });
  LV.hook('qbarUI', o => { o(); shapeQbar(); });

  const typeIcon = { rect: 'M2.5 4.5h13v9h-13z', ellipse: 'M9 15.5a6.5 6.5 0 100-13 6.5 6.5 0 000 13z', text: 'M3.5 4h11M9 4v10.5', number: 'M2.5 3.5h13v11h-13zM7 6.5v5M10 6.5h2.5L10 11.5', image: 'M2.5 3.5h13v11h-13zM4.5 12.5l3-3.5 2.5 2.5 1.5-1.5 2 2.5', paint: 'M15.5 2.5l-7 7 1.5 1.5 7-7zM7.5 10.5c-2 0-3 1.2-3 2.8 0 1-.8 1.7-2 1.7 1.2 1.5 3.5 2 5.3.8', path: 'M3 14c2-8 9-2 12-10', stripe: 'M6 3h10l-4 12H2z', tri: 'M9 2.5l6.5 12h-13z', poly: 'M9 2l6.5 4.7-2.5 7.8H5L2.5 6.7z', adjust: 'M9 15.5a6.5 6.5 0 100-13zM9 2.5a6.5 6.5 0 010 13', multi: 'M2.5 5.5h9v9h-9zM6.5 2.5h9v9', group: 'M2 5h5l1.5 1.5H16V14H2z' };
  const TEXT_K = new Set(['text', 'font', 'weight', 'italic', 'arc', 'ls', 'onPath', 'pathOff', 'pathFlip']);
  const SHAPE_K = new Set(['sides', 'star', 'smooth', 'closed', 'taper']);
  const MAT_K = new Set(['fin', 'fm', 'fr', 'fc']);
  const keysOf = n => qa('[data-k]', n).map(x => x.dataset.k).concat(n.dataset && n.dataset.k ? [n.dataset.k] : []);
  const grid = (cls) => el('div', 'f' + (cls ? ' ' + cls : ''));
  const mkSec = (id, title, nodes) => nodes.length ? section(id, title, nodes) : null;
  const iconise = (b, icon, title) => { if (!b) return null; b.innerHTML = icon; b.title = title; b.setAttribute('aria-label', title.replace(/[:(].*$/, '').trim()); b.classList.add('nxIB'); return b; };
  const propHead = (icon, nameNode, ...btns) => { const h = el('div', 'nxPropHead', `<svg class="nxType" viewBox="0 0 18 18" aria-hidden="true"><path d="${icon}" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round" stroke-linecap="round"/></svg>`); h.append(nameNode, ...btns.filter(Boolean)); return h; };
  const titleNode = t => { const s = el('span', 'nxPropT'); s.textContent = t; return s; };
  let lockAR = store.get('lockAR', false);

  function shapeProps() {
    const P = q('#props');
    const L = LV.sel, sels = LV.sels;
    if (sels.length > 1) return shapeMulti(P);
    if (!P.querySelector('.more-toggle')) {
      const h = P.querySelector(':scope>h2');
      if (!L && !sels.length && h) {
        h.textContent = 'No layer selected';
        const p = P.querySelector('.empty'); if (p) p.textContent = 'Click a shape on the sheet or the car, or pick one in Layers. Ctrl+A selects everything.';
        P.classList.add('nxNone');
      } else if (L && L.type === 'adjust') shapeAdjust(P, L);
      return;
    }
    P.classList.remove('nxNone');
    const kids = [...P.children], mainF = kids.find(n => n.classList.contains('f'));
    const nameIn = P.querySelector('input[data-k=name]'), nameLabel = nameIn && nameIn.closest('label');
    if (nameIn) { nameIn.title = 'Layer name. Double-click a layer to rename it there too'; nameIn.setAttribute('aria-label', 'Layer name'); }
    const dupB = iconise(P.querySelector('[data-op=dup]'), IC.dup, 'Duplicate (Ctrl+D)'), delB = iconise(P.querySelector('[data-op=del]'), IC.del, 'Delete (Del)');
    const headEl = propHead(typeIcon[L.type] || typeIcon.rect, nameIn || titleNode(L.name), dupB, delB);

    const buckets = { text: grid(), shape: grid(), appearance: grid(), material: grid(), layer: grid() };
    let last = 'appearance';
    const placeNodes = [];
    for (const n of mainF ? [...mainF.children] : []) {
      if (L.type !== 'text' && n.hasAttribute('data-pl')) { placeNodes.push(n); continue; }
      const ks = keysOf(n);
      let b = ks.some(k => TEXT_K.has(k)) ? 'text' : ks.some(k => SHAPE_K.has(k)) || n.querySelector?.('[data-op=pts],[data-op=curves]') ? 'shape' : ks.some(k => MAT_K.has(k)) ? 'material' : ks.length ? 'appearance' : last;
      if (n.classList.contains('chips')) b = 'appearance';
      buckets[b].append(n); last = b;
    }
    const extraApp = kids.filter(n => n !== mainF && (n.classList.contains('warn') || (n.classList.contains('row') && n.querySelector('[data-op=nobg],[data-op=unmask]'))));
    const nameF = nameLabel && nameLabel.closest('.f');
    if (nameF) { nameLabel.remove(); if (nameF.children.length) buckets.text.append(...nameF.children); nameF.remove(); }

    const secsD = qa(':scope>details[data-sec]', P);
    const pos = secsD.find(d => d.dataset.sec === 'pos');
    const xform = [];
    if (pos) xform.push(transformGrid(pos.querySelector('.f'))), pos.remove();
    const lastRow = kids.filter(n => n.classList.contains('row')).pop();
    const ops = k => lastRow && lastRow.querySelector(`[data-op="${k}"]`);
    const ir = el('div', 'nxIconRow');
    const rot = d => { const i = q('#props [data-k=rot]'); if (!i) return; let v = (((+i.value || 0) + d) % 360 + 540) % 360 - 180; i.value = v; fire(i, 'input'); fire(i, 'change'); };
    const rb = (icon, title, d) => { const b = el('button', 'btn nxIB', icon); b.title = title; b.setAttribute('aria-label', title); b.addEventListener('click', () => rot(d)); return b; };
    const items = [['fx', IC.flipX, 'Flip left to right'], ['fy', IC.flipY, 'Flip top to bottom'], 'rot', null, ['cx', IC.cenX, 'Center left to right on the sheet'], ['cy', IC.cenY, 'Center top to bottom on the sheet'], null, ['top', IC.front, 'Bring to the front'], ['bottom', IC.back, 'Send to the back']];
    for (const a of items) {
      if (!a) { ir.append(el('span', 'nxSep')); continue; }
      if (a === 'rot') { if (q('#props [data-k=rot]') || xform.length) { ir.append(rb(IC.rotL, 'Turn 90° to the left', -90), rb(IC.rotR, 'Turn 90° to the right', 90)); } continue; }
      const b = iconise(ops(a[0]), a[1], a[2]); if (b) ir.append(b);
    }
    if (!xform.length) qa('.nxIB', ir).filter(b => !b.dataset.op).forEach(b => b.remove());
    if (ir.querySelector('.btn')) xform.push(ir);
    if (placeNodes.length) { const g = grid(); g.append(...placeNodes); xform.unshift(g); }

    const sym = el('div', 'nxSym');
    const mx = P.querySelector('[data-op=mirrorX]');
    if (mx) { mx.innerHTML = IC.mirX + 'Left / right'; mx.title = 'Mirror copy: put a mirrored copy on the other side of the car (M)'; sym.append(mx); }
    const seam = q('#seamB');
    const symNodes = sym.children.length ? [sym] : [];
    if (seam && L.type !== 'paint') {
      const g = el('label', 'chk'); g.innerHTML = `<input type="checkbox"${seam.getAttribute('aria-pressed') === 'true' ? ' checked' : ''}>Show the mirror guide`;
      g.title = 'Shows where the selected shapes land on the other side of the car';
      g.querySelector('input').addEventListener('change', () => seam.click());
      symNodes.push(g);
    }

    const layerNodes = [];
    const clipF = kids.find(n => n !== mainF && n.classList.contains('f') && n.querySelector('[data-k=clip]'));
    if (clipF && clipF.children.length) layerNodes.push(clipF);
    if (buckets.layer.children.length) layerNodes.push(buckets.layer);
    const ung = ops('ungroup'); if (ung) { const r = el('div', 'row'); r.append(ung); layerNodes.push(r); }

    const fx = secsD.filter(d => d !== pos);
    for (const d of fx) { d.classList.add('nxFx'); const on = qa('input[type=checkbox][data-k]', d).some(c => c.checked) || qa('select[data-k=pat]', d).some(s => s.value !== 'none'); d.classList.toggle('nxOn', on); }

    const out = [headEl,
      mkSec('text', L.type === 'text' ? 'Text' : 'Content', buckets.text.children.length ? [buckets.text] : []),
      mkSec('shape', 'Shape', buckets.shape.children.length ? [buckets.shape] : []),
      mkSec('transform', 'Transform', xform),
      mkSec('appearance', 'Appearance', buckets.appearance.children.length || extraApp.length ? [buckets.appearance, ...extraApp] : []),
      mkSec('material', 'Material', buckets.material.children.length ? [buckets.material] : []),
      mkSec('symmetry', 'Symmetry', symNodes),
      mkSec('effects', 'Effects', fx),
      mkSec('layer', 'Layer', layerNodes)].filter(Boolean);
    P.replaceChildren(...out);
    const mat = out.find(n => n.dataset && n.dataset.nxsec === 'material');
    if (mat && !mat.querySelector('.note')) mat.querySelector('.nxSB').append(el('p', 'note', 'How shiny or metallic it looks in the sim. Press F to see the shine map.'));
  }

  function transformGrid(f) {
    const g = el('div', 'f nxXform'), lab = k => f.querySelector(`[data-k="${k}"]`)?.closest('label');
    const short = { x: ['X', 'Horizontal position of the center'], y: ['Y', 'Vertical position of the center'], w: ['W', 'Width'], h: ['H', 'Height'], rot: ['Angle', 'Rotation in degrees'], skew: ['Slant', 'Slant in degrees'] };
    for (const [k, [t, tip]] of Object.entries(short)) { const l = lab(k); if (!l) continue; const tn = [...l.childNodes].find(n => n.nodeType === 3); if (tn) tn.textContent = t; l.title = tip; l.classList.add('nxIn2'); }
    const lock = el('button', 'btn nxIB nxLock', lockAR ? IC.link : IC.unlink); lock.setAttribute('aria-pressed', lockAR);
    lock.title = 'Keep proportions: changing the width also changes the height'; lock.setAttribute('aria-label', 'Keep proportions');
    lock.addEventListener('click', () => { lockAR = !lockAR; store.set('lockAR', lockAR); lock.setAttribute('aria-pressed', lockAR); lock.innerHTML = lockAR ? IC.link : IC.unlink; });
    const sp = () => el('span', 'nxGap');
    for (const n of [lab('x'), sp(), lab('y'), lab('w'), lock, lab('h'), lab('rot'), sp(), lab('skew')]) if (n) g.append(n);
    for (const n of [...f.children]) { n.classList.add('nxFull'); g.append(n); }
    return g;
  }

  function shapeAdjust(P, L) {
    if (P.querySelector('.nxPropHead')) return;
    const h = P.querySelector(':scope>h2'), f = P.querySelector(':scope>.f'), note = P.querySelector(':scope>.note'), row = P.querySelector(':scope>.row');
    const dupB = iconise(row?.querySelector('[data-op=dup]'), IC.dup, 'Duplicate (Ctrl+D)'), delB = iconise(row?.querySelector('[data-op=del]'), IC.del, 'Delete (Del)');
    const nodes = [f, note].filter(Boolean);
    P.replaceChildren(propHead(typeIcon.adjust, titleNode(h ? h.textContent : L.name), dupB, delB), section('adjust', 'Adjustment', nodes));
  }

  function shapeMulti(P) {
    if (P.querySelector('.nxPropHead')) return;
    const h2s = qa(':scope>h2', P), fs = qa(':scope>.f', P), rows = qa(':scope>.row', P);
    const whole = fs.length > 1 && fs[0].querySelector('[data-gp]');
    const groupF = whole ? fs[0] : null, mF = whole ? fs[1] : fs[0];
    const al = rows.find(r => r.querySelector('[data-al]')), acts = rows.find(r => r.querySelector('[data-mo=dup]')), comb = rows.find(r => r.querySelector('[data-mo=join]'));
    const AL = { l: [IC.alL, 'Align left edges'], cx: [IC.alCX, 'Align centers left to right'], r: [IC.alR, 'Align right edges'], t: [IC.alT, 'Align top edges'], cy: [IC.alCY, 'Align middles top to bottom'], b: [IC.alB, 'Align bottom edges'], dh: [IC.disH, 'Space evenly left to right'], dv: [IC.disV, 'Space evenly top to bottom'], sx: [IC.sheet, 'Center the selection on the sheet'] };
    const ir = el('div', 'nxIconRow');
    if (al) for (const k of ['l', 'cx', 'r', '|', 't', 'cy', 'b', '|', 'dh', 'dv', '|', 'sx']) { if (k === '|') { ir.append(el('span', 'nxSep')); continue; } const b = al.querySelector(`[data-al="${k}"]`); if (b) ir.append(iconise(b, AL[k][0], AL[k][1])); }
    qa('.nxSep', ir).forEach(s => { if (!s.nextElementSibling || s.nextElementSibling.classList.contains('nxSep')) s.remove(); });
    const dupB = iconise(acts?.querySelector('[data-mo=dup]'), IC.dup, 'Duplicate (Ctrl+D)'), delB = acts?.querySelector('[data-mo=del]');
    if (delB) iconise(delB, IC.del, whole ? 'Delete the group and the layers in it (Del)' : 'Delete (Del)');
    const n = LV.sels.length, G = whole ? groupF.querySelector('[data-gp=name]') : null;
    if (G) { G.closest('label')?.remove(); G.title = 'Group name'; G.setAttribute('aria-label', 'Group name'); }
    const head = propHead(whole ? typeIcon.group : typeIcon.multi, G || titleNode(`${n} layers selected`), dupB, delB);
    const arrange = el('div', 'row'); for (const b of qa('button', acts || el('div'))) if (b !== dupB && b !== delB) { if (b.dataset.mo === 'mirrorX') { b.innerHTML = IC.mirX + 'Mirror copy'; b.title = 'Mirror copy: copies on the other side of the car (M)'; } arrange.append(b); }
    const note = el('p', 'note', 'Drag any of them to move them together. Drag a corner square to resize them together.');
    qa(':scope>h2', P).forEach(x => x.remove());
    const out = [head];
    if (groupF && groupF.children.length) out.push(section('group', 'Group', [groupF]));
    out.push(section('appearance', 'Appearance', [mF].filter(Boolean)));
    if (ir.children.length) out.push(section('align', 'Align and distribute', [ir]));
    if (arrange.children.length) out.push(section('layer', 'Arrange', [arrange, note]));
    if (comb) out.push(section('combine', 'Combine into one shape', [comb]));
    P.replaceChildren(...out);
  }

  /* numeric fields: units, scrubbing, proportional width / height */
  const UNITS = { x: 'px', y: 'px', w: 'px', h: 'px', sw: 'px', rad: 'px', rtl: 'px', rtr: 'px', rbl: 'px', rbr: 'px', gls: 'px', isb: 'px', isx: 'px', isy: 'px', shb: 'px', shx: 'px', shy: 'px', pinw: 'px', ping: 'px', blkx: 'px', blky: 'px', ps: 'px', rot: '°', skew: '°', bevs: 'px' };
  function numbers() {
    for (const i of qa('#props input[type=number], #brushBox input[type=number]')) {
      const l = i.closest('label'); if (!l || l.dataset.nxn) continue; l.dataset.nxn = '1';
      const tn = [...l.childNodes].find(n => n.nodeType === 3 && n.textContent.trim());
      if (tn) { tn.textContent = tn.textContent.replace(/\s*[°]\s*$/, ''); const s = el('span', 'nxScrub'); s.textContent = tn.textContent; tn.replaceWith(s); s.title = l.title || ''; }
      const wrap = el('span', 'nxNum'); i.before(wrap); wrap.append(i);
      const u = UNITS[i.dataset.k]; if (u) { wrap.append(el('i', null, u)); wrap.classList.add('nxHasU'); }
    }
  }
  let scrub = null, lockR = null;
  const ratioOf = () => { const L = LV.sel; return L && L.w ? Math.abs(L.h / L.w) : null; };
  document.addEventListener('pointerdown', e => {
    const s = e.target.closest && e.target.closest('.nxScrub'); if (!s || e.button !== 0) return;
    const i = s.closest('label')?.querySelector('input[type=number]'); if (!i || i.disabled) return;
    e.preventDefault(); s.setPointerCapture(e.pointerId);
    lockR = ratioOf();
    scrub = { s, i, x: e.clientX, v: +i.value || 0, step: +i.step || 1, moved: false };
    html.classList.add('nxScrubbing'); hideTip();
  }, true);
  document.addEventListener('pointermove', e => {
    if (!scrub) return;
    const dx = e.clientX - scrub.x; if (!scrub.moved && Math.abs(dx) < 2) return; scrub.moved = true;
    const k = e.shiftKey ? 10 : e.altKey ? 0.1 : 1, min = scrub.i.min === '' ? -Infinity : +scrub.i.min, max = scrub.i.max === '' ? Infinity : +scrub.i.max;
    const v = Math.max(min, Math.min(max, scrub.v + Math.round(dx) * scrub.step * k));
    scrub.i.value = Math.round(v * 10) / 10; fire(scrub.i, 'input');
  }, true);
  const endScrub = () => { if (!scrub) return; const s = scrub; scrub = null; html.classList.remove('nxScrubbing'); if (s.moved) fire(s.i, 'change'); else s.i.focus(); };
  document.addEventListener('pointerup', endScrub, true); document.addEventListener('pointercancel', endScrub, true);
  document.addEventListener('focusin', e => { const k = e.target.dataset && e.target.dataset.k; if ((k === 'w' || k === 'h') && e.target.closest('#props')) lockR = ratioOf(); }, true);
  for (const type of ['input', 'change']) document.addEventListener(type, e => {
    const i = e.target, k = i.dataset && i.dataset.k;
    if (!lockAR || (k !== 'w' && k !== 'h') || !i.closest('#props') || LV.sels.length !== 1) return;
    const r = lockR || ratioOf(), L = LV.sel; if (!r || !L) return;
    const v = +i.value; if (!(v >= 1)) return;
    const ok = (k === 'w' ? 'h' : 'w'), nv = Math.max(1, k === 'w' ? v * r : v / r);
    L[ok] = Math.sign(L[ok] || 1) * nv;
    const other = q(`#props [data-k="${ok}"]`); if (other && other !== document.activeElement) other.value = Math.round(nv * 10) / 10;
  }, true);

  /* floating bar */
  function shapeQbar() {
    const Q = q('#qbar'); if (Q.classList.contains('hidden')) return;
    const b = s => Q.querySelector(`[data-qo="${s}"]`);
    const sel = Q.querySelector('select'), grp = b('group'), mir = b('mirror'), dup = b('dup'), del = b('del');
    if (sel) { sel.title = 'Finish: how shiny or metallic it looks'; const o = sel.querySelector('option[value=base]'); if (o) o.textContent = 'Paint finish'; }
    if (grp) { grp.innerHTML = IC.group + 'Group'; grp.title = 'Group: keep these together (Ctrl+G)'; }
    if (mir) { mir.innerHTML = IC.mirX + 'Mirror'; mir.title = 'Mirror copy: put a copy on the other side of the car (M)'; }
    if (dup) { dup.innerHTML = IC.dup; dup.classList.add('nxIB'); dup.title = 'Duplicate (Ctrl+D)'; dup.setAttribute('aria-label', 'Duplicate'); }
    if (del) { del.innerHTML = IC.del; del.classList.add('nxIB'); del.title = 'Delete (Del)'; del.setAttribute('aria-label', 'Delete'); }
    const first = grp || mir; if (first && sel && !first.previousElementSibling?.classList.contains('sep')) first.before(el('span', 'sep'));
    if (del && !del.previousElementSibling?.classList.contains('sep')) del.before(el('span', 'sep'));
    const ci = Q.querySelector('input[type=color]'); if (ci) ci.title = 'Color';
  }

  function afterUi() {
    const sels = LV.sels, doc = LV.doc, has = sels.length > 0;
    for (const b of [fMir, fDup, fDel, fMore]) b.disabled = !has;
    opV.textContent = !has ? (doc.layers.length ? `${doc.layers.length} layer${doc.layers.length === 1 ? '' : 's'}` : '') : sels.length > 1 ? `${sels.length} selected` : '';
    const byId = new Map(doc.layers.map(l => [String(l.id), l]));
    for (const li of qa('#layers li[data-id]')) {
      const L = byId.get(li.dataset.id); if (!L) continue;
      li.classList.toggle('nxHid', !!L.hidden); li.classList.toggle('nxLocked', !!L.locked);
      const meta = [];
      if (L.blend && L.blend !== 'normal' && LV.BLENDS) meta.push(LV.BLENDS[L.blend]);
      if (L.opacity != null && L.opacity < 1) meta.push(Math.round(L.opacity * 100) + '%');
      const txt = meta.join(' · '), old = li.querySelector('.nxMeta');
      if (old && old.textContent !== txt) old.remove();
      if (meta.length && (!old || old.textContent !== txt)) { const m = el('span', 'nxMeta'); m.textContent = txt; li.querySelector('[data-act=eye]').before(m); }
    }
    qa('#layers li.ghead').forEach(li => li.classList.toggle('nxClosed', !li.nextElementSibling?.classList.contains('ing')));
    const e = q('#layers li.empty');
    if (e) { e.className = 'nxEmpty'; e.innerHTML = `${IC.layers}<b>No layers yet</b><span>Insert a shape from the left panel, press + above, drop a picture here, or start a new design.</span>`; }
    if (layTab === 'history') histUI();
    layOptsUI(); syncWell(); ranges();
  }

  /* ---------- range fill ---------- */
  function ranges() {
    for (const r of qa('input[type=range]')) {
      const lo = +r.min || 0, hi = r.max === '' ? 100 : +r.max, v = +r.value;
      r.style.setProperty('--nxf', hi > lo ? Math.min(1, Math.max(0, (v - lo) / (hi - lo))) : 0);
    }
  }
  document.addEventListener('input', e => { if (e.target.type === 'range') ranges(); }, true);
  addEventListener('keyup', () => ranges());

  /* ---------- color picker extras ---------- */
  const cpkObs = new MutationObserver(() => {
    const box = q('.cpk'); if (!box) return;
    if (!box.dataset.nx) {
      box.dataset.nx = '1';
      const ex = el('div', 'nxCpk'); box.append(ex);
      ex.addEventListener('pointerdown', e => e.preventDefault());
      ex.addEventListener('click', e => {
        const b = e.target.closest('[data-nxpick]'), hex = box.querySelector('.cpkHex');
        if (b) { hex.value = b.dataset.nxpick; fire(hex, 'input'); return; }
        if (e.target.closest('[data-nxeye]') && window.EyeDropper) new EyeDropper().open().then(r => { hex.value = r.sRGBHex; fire(hex, 'input'); hex.focus(); }, () => { });
        if (e.target.closest('[data-nxcopy]')) navigator.clipboard?.writeText(hex.value).catch(() => { });
      });
    }
    if (box.classList.contains('hidden')) return;
    const ex = box.querySelector('.nxCpk');
    const team = LV.doc.team || [], sw = LV.swatches || [];
    const chip = (c, t) => `<button class="chip" data-nxpick="${c}" title="${t ? t + ': ' : ''}${c}" style="background:${c}"></button>`;
    ex.innerHTML = (team.length ? `<div class="nxSub">Team colors</div><div class="chips">${team.map((c, i) => chip(c, ['Primary', 'Secondary', 'Accent'][i])).join('')}</div>` : '')
      + (sw.length ? `<div class="nxSub">Swatches</div><div class="chips">${sw.map(c => chip(c)).join('')}</div>` : '')
      + (recentC.length ? `<div class="nxSub">Recent</div><div class="chips">${recentC.slice(0, 12).map(c => chip(c)).join('')}</div>` : '')
      + `<div class="nxCpkRow">${window.EyeDropper ? '<button class="btn mini" data-nxeye title="Pick a color from anywhere on screen">Pick from screen</button>' : ''}<button class="btn mini" data-nxcopy title="Copy the hex code">Copy hex</button></div>`;
    const r = box.getBoundingClientRect(); if (r.bottom > innerHeight - 8) box.style.top = Math.max(8, innerHeight - 8 - r.height) + 'px';
  });
  cpkObs.observe(document.body, { childList: true, subtree: false });
  const watchCpk = () => { const b = q('.cpk'); if (b && !b.dataset.nxw) { b.dataset.nxw = '1'; cpkObs.observe(b, { attributes: true, attributeFilter: ['class'] }); } };
  new MutationObserver(watchCpk).observe(document.body, { childList: true });

  /* ---------- tooltips ---------- */
  const tip = el('div'); tip.id = 'nxTip'; tip.setAttribute('role', 'tooltip'); document.body.append(tip);
  let tipEl = null, tipT = 0;
  const KEY = /\s*\(((?:Ctrl|Shift|Alt)\+[^()]+|[A-Z0-9]|Del|Tab|Esc|F\d+)\)\s*$/;
  const tipHtml = t => {
    const esc = s => s.replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
    let k = ''; const m = KEY.exec(t); if (m) { k = m[1]; t = t.slice(0, m.index); }
    const kb = k ? k.split('+').map(x => `<kbd>${esc(x)}</kbd>`).join('') : '';
    const c = /^([^:.]{2,32}):\s+(.+)$/s.exec(t);
    if (c) return `<div class="nxTT">${esc(c[1])}${kb}</div><div class="nxTD">${esc(c[2][0].toUpperCase() + c[2].slice(1))}</div>`;
    return `<div class="nxTT">${esc(t)}${kb}</div>`;
  };
  const hideTip = () => { clearTimeout(tipT); tip.classList.remove('on'); if (tipEl && tipEl.dataset.nxtip != null && !tipEl.hasAttribute('title')) tipEl.setAttribute('title', tipEl.dataset.nxtip); tipEl = null; };
  document.addEventListener('pointerover', e => {
    if (e.pointerType === 'touch' || scrub) return;
    const t = e.target.closest && e.target.closest('[title],[data-nxtip]');
    if (!t || t === tipEl) return;
    hideTip();
    if (t.closest('.modal .htext') || (t.closest('#layers li') && !t.matches('button'))) return;
    const text = t.getAttribute('title') ?? t.dataset.nxtip; if (!text) return;
    tipEl = t; t.dataset.nxtip = text; t.removeAttribute('title');
    if (!t.hasAttribute('aria-label') && !t.textContent.trim()) t.setAttribute('aria-label', text.replace(KEY, ''));
    tipT = setTimeout(() => {
      if (tipEl !== t || !t.isConnected || !t.matches(':hover')) return;
      tip.innerHTML = tipHtml(text); tip.classList.add('on');
      const watch = () => { if (tipEl !== t) return; if (!t.isConnected || !t.matches(':hover')) { hideTip(); return; } setTimeout(watch, 250); }; setTimeout(watch, 250);
      const r = t.getBoundingClientRect(), w = tip.offsetWidth, h = tip.offsetHeight;
      let x = r.left + r.width / 2 - w / 2, y = r.bottom + 6;
      if (t.closest('.nxRail')) { x = r.right + 8; y = r.top + r.height / 2 - h / 2; }
      if (y + h > innerHeight - 6) y = r.top - h - 6;
      tip.style.left = Math.round(Math.max(6, Math.min(innerWidth - w - 6, x))) + 'px'; tip.style.top = Math.round(Math.max(6, y)) + 'px';
    }, 420);
  }, true);
  document.addEventListener('pointerout', e => { if (tipEl && (!e.relatedTarget || !tipEl.contains(e.relatedTarget))) hideTip(); }, true);
  for (const ev of ['pointerdown', 'wheel', 'keydown']) document.addEventListener(ev, hideTip, true);

  /* ---------- keys ---------- */
  addEventListener('keydown', e => {
    const ae = document.activeElement, typing = ae && (ae.isContentEditable || /INPUT|SELECT|TEXTAREA/.test(ae.tagName) && !['range', 'checkbox', 'color'].includes(ae.type));
    if (e.key === 'Tab' && !e.ctrlKey && !e.altKey && !typing && !q('.modal:not(.hidden)') && !drawer.classList.contains('on') && (!ae || ae === document.body || ae.closest('#stage,.nxRail,.nxBar'))) {
      e.preventDefault(); const both = hiddenP.l && hiddenP.r; hiddenP.l = hiddenP.r = !both; store.set('hidden', hiddenP); applyPanels();
    }
  }, true);
  const keys = q('#h-keys .keys section:nth-child(3) ul');
  if (keys) keys.insertAdjacentHTML('beforeend', '<li><span>Hide / show panels</span><span class="kk"><kbd>Tab</kbd></span></li><li><span>3D camera views</span><span class="kk"><kbd>Alt</kbd> <kbd>1</kbd>–<kbd>5</kbd></span></li>');
  const mkeys = q('#h-keys .keys section:nth-child(4) ul');
  if (mkeys) mkeys.insertAdjacentHTML('beforeend', '<li><span>Change a number</span><span class="kk">Drag its label</span></li><li><span>Change it faster / finer</span><span class="kk"><kbd>Shift</kbd> / <kbd>Alt</kbd> + drag</span></li>');

  /* ---------- gliding selection marks ----------
     One mark per group (tools, the 2D / 3D / Split switch, each tab row) that moves to the selected button, instead of each button drawing its own. Placed only when the
     selection or the group's size changes, never while painting. */
  function glide(box, sel, kind) {
    if (!box) return; const m = el('i', 'nxGlide nxGlide-' + kind); m.setAttribute('aria-hidden', 'true');
    if (getComputedStyle(box).position === 'static') box.style.position = 'relative';
    box.prepend(m); box.classList.add('nxGl'); let first = true;
    const place = () => {
      const t = box.querySelector(sel); if (!t || !t.offsetWidth) { m.style.opacity = '0'; first = true; return; }
      const a = box.getBoundingClientRect(), b = t.getBoundingClientRect(), cs = getComputedStyle(t);
      if (first) m.style.transition = 'none';
      m.style.opacity = '1'; m.style.width = b.width + 'px'; m.style.height = b.height + 'px'; m.style.borderRadius = kind === 'fill' ? cs.borderRadius : '0';
      m.style.transform = `translate(${b.left - a.left - box.clientLeft + box.scrollLeft}px,${b.top - a.top - box.clientTop + box.scrollTop}px)`;
      if (first) { void m.offsetWidth; m.style.transition = ''; first = false; }
    };
    new MutationObserver(place).observe(box, { attributes: true, attributeFilter: ['aria-pressed', 'aria-selected', 'class'], subtree: true, childList: true });
    new ResizeObserver(place).observe(box); place();
  }
  glide(rail, '[data-tool][aria-pressed=true]', 'fill'); glide(vmode, '.btn[aria-pressed=true]', 'fill');
  glide(q('.nxTabs'), 'button[aria-selected=true]', 'line'); glide(q('aside.r .tabs'), 'button[aria-selected=true]', 'line');
  addEventListener('graphica-saved', () => { expS.classList.remove('nxPulse'); void expS.offsetWidth; expS.classList.add('nxPulse'); });

  applyPanels(); toolHead(); LV.ui(); ranges();
  setTimeout(() => { window.dispatchEvent(new Event('resize')); }, 0);
})();
