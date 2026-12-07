window.LiveryPaint3D = function (A) {
  const T = THREE, stage = A.stage;
  const showToast = A.toast;
  let pre = false, preNotes = [];
  A.toast = m => { if (pre) preNotes.push(m); else showToast(m); };
  function RT(w, h, o) { return legacyTarget(new T.WebGLRenderTarget(w, h, o)); }
  function legacyTarget(t) { t.isXRRenderTarget = true; if (t.texture.colorSpace === T.NoColorSpace) t.texture.colorSpace = T.LinearSRGBColorSpace; return t; }
  function legacyShading() {
    const C = T.ShaderChunk;
    if (C.lights_pars_begin.includes('ambientLightColor * PI')) return;
    const swap = (o, k, a, b) => { if (!o[k].includes(a)) throw new Error('Unexpected three.js shader: ' + k); o[k] = o[k].replace(a, b); };
    swap(C, 'lights_pars_begin', 'vec3 irradiance = ambientLightColor;', 'vec3 irradiance = ambientLightColor * PI;');
    swap(C, 'lights_pars_begin', 'vec3 irradiance = mix( hemiLight.groundColor, hemiLight.skyColor, hemiDiffuseWeight );', 'vec3 irradiance = mix( hemiLight.groundColor, hemiLight.skyColor, hemiDiffuseWeight ) * PI;');
    const c = C.lights_pars_begin, a = c.indexOf('float getDistanceAttenuation('), b = c.indexOf('\n}', a);
    if (a < 0 || b < 0) throw new Error('Unexpected three.js shader: lights_pars_begin');
    C.lights_pars_begin = c.slice(0, a) + 'float getDistanceAttenuation( const in float lightDistance, const in float cutoffDistance, const in float decayExponent ) {\n\tif ( cutoffDistance > 0.0 && decayExponent > 0.0 ) return pow( saturate( - lightDistance / cutoffDistance + 1.0 ), decayExponent );\n\treturn 1.0;' + c.slice(b);
    swap(C, 'lights_physical_pars_fragment', 'vec3 irradiance = dotNL * directLight.color;', 'vec3 irradiance = dotNL * directLight.color * PI;');
    swap(C, 'lights_physical_pars_fragment', 'vec3 ccIrradiance = dotNLcc * directLight.color;', 'vec3 ccIrradiance = dotNLcc * directLight.color * PI;');
    swap(C, 'lights_fragment_maps', 'lightMapTexel.rgb * lightMapIntensity;', 'lightMapTexel.rgb * lightMapIntensity * PI;');
    swap(T.ShaderLib.basic, 'fragmentShader', 'lightMapTexel.rgb * lightMapIntensity * RECIPROCAL_PI;', 'lightMapTexel.rgb * lightMapIntensity;');
    const sm = C.shadowmap_pars_fragment, s0 = sm.indexOf('float phi = interleavedGradientNoise', sm.indexOf('float getShadow( sampler2DShadow')), s1 = sm.indexOf(') * 0.2;', s0);
    if (s0 < 0 || s1 < 0) throw new Error('Unexpected three.js shader: shadowmap_pars_fragment');
    const tap = (x, y) => `texture( shadowMap, vec3( shadowCoord.xy + vec2( ${x.toFixed(1)}, ${y.toFixed(1)} ) * radius, shadowCoord.z ) )`;
    const taps = [];
    for (const y of [-1, -0.5, 0, 0.5, 1]) for (const x of [-1, -0.5, 0, 0.5, 1]) taps.push(tap(x, y));
    C.shadowmap_pars_fragment = sm.slice(0, s0) + '\nshadow = ( ' + taps.join(' + ') + ' ) / 25.0;\n' + sm.slice(s1 + 8);
  }
  function carAoShading() {
    const C = T.ShaderChunk;
    if (C.aomap_fragment.includes('CAR_AO')) return;
    C.metalnessmap_fragment = C.metalnessmap_fragment.replace('metalnessFactor *= texelMetalness.b;', '#ifdef SHINE_RED\n\tmetalnessFactor *= texelMetalness.r;\n#else\n\tmetalnessFactor *= texelMetalness.b;\n#endif');
    C.color_pars_vertex += '\n#ifdef CAR_AO\nattribute float carAo;\nvarying float vCarAo;\n#endif\n';
    C.color_vertex += '\n#ifdef CAR_AO\nvCarAo = carAo;\n#endif\n';
    C.color_pars_fragment += '\n#ifdef CAR_AO\nvarying float vCarAo;\n#endif\n';
    C.aomap_fragment += '\n#ifdef CAR_AO\n'
      + '\tfloat carOcc = vCarAo;\n'
      + '\treflectedLight.indirectDiffuse *= carOcc;\n'
      + '\t#if defined( USE_CLEARCOAT )\n\t\tclearcoatSpecularIndirect *= carOcc;\n\t#endif\n'
      + '\t#if defined( USE_SHEEN )\n\t\tsheenSpecularIndirect *= carOcc;\n\t#endif\n'
      + '\t#if defined( USE_ENVMAP ) && defined( STANDARD )\n'
      + '\t\tfloat carNV = saturate( dot( geometryNormal, geometryViewDir ) );\n'
      + '\t\treflectedLight.indirectSpecular *= computeSpecularOcclusion( carNV, carOcc, material.roughness );\n'
      + '\t#endif\n'
      + '#endif\n'
      + '#ifdef CAR_DIM\n'
      + '\tfloat carDim = CAR_DIM;\n'
      + '\t#ifdef CAR_AO\n\t\tcarDim *= vCarAo;\n\t#endif\n'
      + '\treflectedLight.directDiffuse *= carDim;\n'
      + '\treflectedLight.directSpecular *= carDim;\n'
      + '#endif\n';
  }
  const wrap = document.createElement('div');
  wrap.className = 'v3';
  wrap.innerHTML = '<canvas class="v3gl"></canvas><canvas class="v3ov"></canvas>'
    + '<div class="v3bar"><button class="btn v3car" data-v3="load" title="3D car" aria-haspopup="menu"><svg class="v3carIco" viewBox="0 0 18 18" aria-hidden="true"><path d="M2.5 12.5v-2.6c0-.5.3-.9.8-1l2.4-.7 2-2.3c.3-.3.7-.5 1.1-.5h2.9c.5 0 .9.2 1.2.6l1.7 2.2 1.3.4c.4.1.6.5.6.9v3M7 12.5h4" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"/><circle cx="5" cy="12.5" r="1.6" fill="none" stroke="currentColor" stroke-width="1.5"/><circle cx="13" cy="12.5" r="1.6" fill="none" stroke="currentColor" stroke-width="1.5"/></svg><span class="v3carName"></span><svg class="v3carDown" viewBox="0 0 18 18" aria-hidden="true"><path d="M5 7.5l4 4 4-4" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg></button><select class="v3variant hidden" title="Car variant" aria-label="Car variant"></select><span class="tb"><button class="btn ib" data-v3="load" aria-label="Load 3D model" title="Load 3D model"><svg viewBox="0 0 18 18" aria-hidden="true"><path d="M9 11.5V2.5M5.5 6L9 2.5 12.5 6M2.5 11v4.5h13V11" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg></button><button class="btn ib hidden" data-v3="part" aria-pressed="false" aria-label="Paintable part" title="Pick which part of the model your paint goes on"><svg viewBox="0 0 18 18" aria-hidden="true"><circle cx="9" cy="9" r="5.5" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/><circle cx="9" cy="9" r="1.6" fill="currentColor"/><path d="M9 1v2.5M9 14.5V17M1 9h2.5M14.5 9H17" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg></button></span><span class="v3fill"></span>'
    + '<span class="tb"><select class="v3view" title="Camera"><option value="">Camera</option><option value="front3">Front ¾</option><option value="side">Side</option><option value="rear3">Rear ¾</option><option value="front">Front</option><option value="top">Top</option></select><button class="btn ib" data-v3="home" aria-label="Recenter" title="Recenter"><svg viewBox="0 0 18 18" aria-hidden="true"><circle cx="9" cy="9" r="4.5" fill="none" stroke="currentColor" stroke-width="1.6"/><circle cx="9" cy="9" r="1.4" fill="currentColor"/><path d="M9 1.5v2.5M9 14v2.5M1.5 9H4M14 9h2.5" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg></button><button class="btn ib" data-v3="night" aria-pressed="false" aria-label="Night" title="Night"><svg viewBox="0 0 18 18" aria-hidden="true"><path d="M14.5 11.5A6.5 6.5 0 016.5 3.5a6.5 6.5 0 108 8z" fill="currentColor"/></svg></button><button class="btn ib" data-v3="light" aria-pressed="false" aria-label="Adjust light" title="Adjust light"><svg viewBox="0 0 18 18" aria-hidden="true"><path d="M3 4.5h12M3 9h12M3 13.5h12" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/><circle cx="6" cy="4.5" r="1.8" fill="currentColor"/><circle cx="12" cy="9" r="1.8" fill="currentColor"/><circle cx="8" cy="13.5" r="1.8" fill="currentColor"/></svg></button><button class="btn ib" data-v3="spin" aria-pressed="false" aria-label="Turntable" title="Turntable"><svg viewBox="0 0 18 18" aria-hidden="true"><ellipse cx="9" cy="11" rx="7" ry="3" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/><path d="M9 3v5M12.5 14.3l1.6.9-1.6.9" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg></button><button class="btn ib" data-v3="shot" aria-label="Save picture" title="Save picture"><svg viewBox="0 0 18 18" aria-hidden="true"><path d="M2 6h3l1.5-2h5L13 6h3v9H2z" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/><circle cx="9" cy="10.5" r="2.7" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg></button></span></div>'
    + '<span class="v3hint">Right-drag to turn · middle-drag to move · scroll to zoom where you point · hold right-click and use WASD to fly</span>'
    + '<div class="v3light hidden"><div class="f">'
    + '<label class="w v3keep hidden">Scene<select class="v3scene"><option value="studio">Studio</option></select></label><p class="note v3keep v3plainnote hidden" style="grid-column:1/-1;margin:-4px 0 0">The lightest scene, for the smoothest painting.</p><label class="w">Floor<select class="v3room"></select></label><label class="w">Walls<select class="v3walls"></select></label><label class="w">Strips<select class="v3strip"></select></label><label class="w">Ceiling<select class="v3ceil"></select></label>'
    + '<label class="w">Light brightness<input type="range" class="v3lb" min="0.2" max="1.6" step="0.01"></label>'
    + '<label class="v3lcrow">Light color<input type="color" class="v3lc"></label>'
    + '<div class="w v3rings hidden" style="grid-column:1/-1"><label class="chk"><input type="checkbox" class="v3rlink"><span class="v3rlt">Same for all rings</span></label>'
    + '<div class="v3cmap"><canvas class="v3cm" aria-label="Ceiling lights"></canvas><input type="color" class="v3cmc" tabindex="-1" aria-hidden="true"></div>'
    + '<div class="f v3pkx hidden"><span class="v3pkn"></span><label class="w">Brightness<input type="range" class="v3pkb" min="0" max="2" step="0.01"></label></div>'
    + '</div>'
    + '<label class="chk w"><input type="checkbox" class="v3clon">Camera light</label>'
    + '<label class="w">Camera light brightness<input type="range" class="v3cl" min="0.2" max="2" step="0.01"></label>'
    + '<label class="w v3refl">Reflections<input type="range" data-l="refl" min="0" max="2" step="0.05"></label>'
    + '<label class="w v3keep">Field of view<input type="range" data-l="fov" min="15" max="90" step="1"></label>'
    + '<div class="w v3blend v3keep" style="grid-column:1/-1;align-items:center;text-align:center"><button class="btn primary hidden" data-v3="blender2">Render Blender scenes</button><button class="btn hidden" data-v3="blendopen">Open car in Blender</button><p class="note v3blendnote hidden"></p></div>'
    + '</div></div>'
    + '<div class="v3empty hidden"><p class="v3none">No 3D model yet.</p><button class="btn primary hidden" data-v3="dl"></button><button class="btn hidden" data-v3="dlstop">Stop download</button><p class="note v3dlnote hidden">Downloads once, then stays on this PC. Manage downloads in Settings.</p><button class="btn primary" data-v3="load">Load 3D model</button></div>'
    + '<div class="v3empty v3roomfail hidden"><p>The 3D room couldn&#39;t be loaded.</p><button class="btn primary" data-v3="roomretry">Try again</button></div>'
    + '<div class="v3busy hidden"><div class="v3busyCard"><span>Loading the 3D car…</span><span class="v3busyTip hidden">First load on this PC: the 3D materials are being prepared, so this takes longer. After this, cars open much faster.</span><div class="v3busyBar"><i></i></div></div></div>'
    + '<div class="v3job hidden" role="status"><div class="v3jobTop"><span>Rendering in Blender</span><span class="v3jobTime"></span></div><div class="v3busyBar on"><i></i></div><span class="note v3jobText"></span></div>'
    + '<div class="v3blendFrame hidden"><span>This view is what Blender renders. Drag to change the angle.</span></div>'
    + '<div class="modal hidden v3blendM v3shotM" role="dialog" aria-label="Save picture"><div class="card"><div class="v3camRow" role="group" aria-label="Camera views"><span>Camera</span>' + [['front3', 'Front ¾'], ['side', 'Side'], ['rear3', 'Rear ¾'], ['front', 'Front'], ['top', 'Top']].map(([v, n]) => '<button class="btn" data-v3cam="' + v + '">' + n + '</button>').join('') + '<button class="btn ib" data-v3center aria-label="Recenter" title="Recenter: put the car back in the middle"><svg viewBox="0 0 18 18" aria-hidden="true"><circle cx="9" cy="9" r="4.5" fill="none" stroke="currentColor" stroke-width="1.6"/><circle cx="9" cy="9" r="1.4" fill="currentColor"/><path d="M9 1.5v2.5M9 14v2.5M1.5 9H4M14 9h2.5" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg></button></div><div class="v3bHead"><h1>Save picture</h1></div><div class="f"><label class="w">Shape<select class="v3saspect">' + ['16:9', '21:9', '3:2', '4:3', '1:1', '4:5', '9:16'].map(a => '<option value="' + a + '">' + a + '</option>').join('') + '</select></label><label class="w">Picture size<select class="v3ssize"><option value="1280">1280 px wide</option><option value="1920">1920 px wide</option><option value="2560">2560 px wide</option><option value="3840">3840 px wide</option></select></label><label class="w">Format<select class="v3sfmt"><option value="png">PNG</option><option value="jpg">JPG</option></select></label></div><div class="wzNav"><span style="flex:1"></span><button class="btn" data-v3="shotcancel">Cancel</button><button class="btn primary" data-v3="shotgo">Save picture</button></div></div></div>'
    + '<div class="modal hidden v3blendM" role="dialog" aria-label="Render Blender scenes"><div class="card"><div class="v3camRow" role="group" aria-label="Camera views"><span>Camera</span>' + [['front3', 'Front ¾'], ['side', 'Side'], ['rear3', 'Rear ¾'], ['front', 'Front'], ['top', 'Top']].map(([v, n]) => '<button class="btn" data-v3cam="' + v + '">' + n + '</button>').join('') + '<button class="btn ib" data-v3center aria-label="Recenter" title="Recenter: put the car back in the middle"><svg viewBox="0 0 18 18" aria-hidden="true"><circle cx="9" cy="9" r="4.5" fill="none" stroke="currentColor" stroke-width="1.6"/><circle cx="9" cy="9" r="1.4" fill="currentColor"/><path d="M9 1.5v2.5M9 14v2.5M1.5 9H4M14 9h2.5" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg></button></div><div class="v3bHead"><h1>Render Blender scenes</h1><p class="note">Makes a separate picture of this view. The 3D scene doesn’t change.</p></div><div class="f"><label class="w">Shape<select class="v3baspect">' + ['16:9', '21:9', '3:2', '4:3', '1:1', '4:5', '9:16'].map(a => '<option value="' + a + '">' + a + '</option>').join('') + '</select></label><label class="w">Picture size<select class="v3bsize"><option value="1280">1280 px wide</option><option value="1920">1920 px wide</option><option value="2560">2560 px wide</option><option value="3840">3840 px wide</option></select></label><label class="w">Quality<select class="v3bq"><option value="64">Fast</option><option value="128">Balanced</option><option value="512">Best</option></select></label><label class="w">Noise<select class="v3bdn"><option value="0">None</option><option value="0.25">Low</option><option value="0.5">Medium</option><option value="1">High</option></select></label></div><div class="wzNav"><span style="flex:1"></span><button class="btn" data-v3="blendcancel">Cancel</button><button class="btn primary" data-v3="blendgo">Render</button></div></div></div>'
    + '<div class="v3slow hidden" role="status"><span class="v3slowText"></span><div class="v3slowBtns"><button class="btn hidden" data-v3="flat">Use flat sheet</button><button class="btn" data-v3="slowno"></button></div></div>'
    + '<div class="v3slow v3upd hidden" role="status"><span class="v3updText"></span><div class="v3slowBtns"><button class="btn" data-v3="updno">Later</button><button class="btn primary" data-v3="updgo"></button></div></div>'
    + '<div class="v3menu hidden" role="dialog" aria-label="3D car"></div>'
    + '<style>.v3bar:not(.instage) [data-v3=night],.v3bar:not(.instage) [data-v3=light],.v3light:not(.instage){display:none!important}</style>';
  stage.appendChild(wrap);
  const gl = wrap.querySelector('.v3gl'), ov = wrap.querySelector('.v3ov'), ox = ov.getContext('2d');
  const empty = wrap.querySelector('.v3empty'), roomFail = wrap.querySelector('.v3roomfail'), busy = wrap.querySelector('.v3busy'), menu = wrap.querySelector('.v3menu');
  let busyFadeT = 0;
  function busyShow() { clearTimeout(busyFadeT); busy.classList.remove('fade', 'hidden'); }
  function busyHide(fade) {
    clearTimeout(busyFadeT);
    if (!fade || busy.classList.contains('hidden')) { busy.classList.remove('fade'); busy.classList.add('hidden'); return; }
    busy.classList.add('fade');
    busyFadeT = setTimeout(() => { busy.classList.remove('fade'); busy.classList.add('hidden'); }, 200);
  }
  const dlBtn = wrap.querySelector('[data-v3=dl]'), dlStop = wrap.querySelector('[data-v3=dlstop]'), dlNote = wrap.querySelector('.v3dlnote'), ownBtn = empty.querySelector('[data-v3=load]');
  let dlKey = null;
  const mb = n => { const m = n / 1048576; return (m < 10 ? m.toFixed(1) : Math.round(m)) + ' MB'; };
  function offer(st, key) {
    const show = st && (st.state === 'available' || st.state === 'downloading') && !st.demo;
    dlKey = show ? key : null;
    dlBtn.classList.toggle('hidden', !show);
    dlNote.classList.toggle('hidden', !show);
    dlStop.classList.toggle('hidden', !show || st.state !== 'downloading');
    ownBtn.classList.toggle('primary', !show);
    if (!show) return;
    wrap.querySelector('.v3none').textContent = `The 3D model for ${what(key)} isn't downloaded yet.`;
    dlBtn.disabled = st.state === 'downloading';
    dlBtn.textContent = st.state === 'downloading' ? 'Downloading…' : `Download 3D model (${mb(st.size || 0)})`;
  }
  dlBtn.addEventListener('click', async () => {
    const key = dlKey;
    if (!key) return;
    dlBtn.disabled = true; dlBtn.textContent = 'Downloading…'; dlStop.classList.remove('hidden');
    const r = await A.modelGet(key);
    if (r && (r.error || r.stopped)) { if (r.error) A.toast(r.error); A.modelState(key).then(st => { if (dlKey === key) offer(st, key); }); return; }
    markReady(key);
    if (key === loadedKey) load();
  });
  dlStop.addEventListener('click', () => { if (dlKey && A.modelStop) A.modelStop(dlKey); });

  const updBox = wrap.querySelector('.v3upd'), updGo = updBox.querySelector('[data-v3=updgo]'), updLater = new Set(), ownKeys = new Set();
  let updKey = null;
  function hideUpdate() { updKey = null; updBox.classList.add('hidden'); }
  async function checkUpdate(key) {
    if (!key || ownKeys.has(key) || updLater.has(key) || !A.modelUpdate) return;
    const r = await A.modelUpdate(key);
    if (!r || !r.update || key !== shownKey || ownKeys.has(key) || updLater.has(key)) return;
    updKey = key;
    updBox.querySelector('.v3updText').textContent = `A newer 3D model for ${what(key)} is ready.`;
    updGo.disabled = false; updGo.textContent = `Update (${mb(r.size || 0)})`; updNo.textContent = 'Later';
    updBox.classList.remove('hidden');
  }
  const updNo = updBox.querySelector('[data-v3=updno]');
  updNo.addEventListener('click', () => {
    if (updKey && updGo.disabled) { if (A.modelStop) A.modelStop(updKey); return; }
    if (updKey) updLater.add(updKey);
    hideUpdate();
  });
  updGo.addEventListener('click', async () => {
    const key = updKey;
    if (!key) return;
    updGo.disabled = true; updGo.textContent = 'Downloading…'; updNo.textContent = 'Stop download';
    const r = await A.modelGet(key);
    if (r && (r.error || r.stopped)) { if (r.error) A.toast(r.error); if (updKey === key) { updGo.disabled = false; updGo.textContent = r.stopped ? 'Update' : 'Try again'; updNo.textContent = 'Later'; } return; }
    hideUpdate();
    if (key === loadedKey) load(true);
  });

  const variantSel = wrap.querySelector('.v3variant');
  let models = [], modelsCar = null;
  const variantPref = car => 'graphica.variant:' + car;
  const variantsOf = car => models.filter(m => m.car === car && m.variant).sort((a, b) => a.variant.localeCompare(b.variant));
  function markReady(key) { const m = models.find(x => x.key === key); if (m) m.state = 'ready'; renderVariants(); }
  async function syncModels(car, force) {
    if (!force && modelsCar === car) return;
    const r = A.models ? await A.models() : null;
    models = (r && r.list) || [];
    modelsCar = models.length ? car : null;
  }
  function modelKey(car) {
    let pick = null;
    try { pick = localStorage.getItem(variantPref(car)); } catch (e) { }
    return pick && variantsOf(car).some(m => m.key === pick) ? pick : car;
  }
  function variantText(m) {
    if (m.state === 'ready') return m.variant;
    if (m.state === 'downloading') return `${m.variant} · Downloading${m.total > 0 ? ` ${Math.floor(100 * m.done / m.total)}%` : '…'}`;
    return `${m.variant} · Download (${mb(m.size || 0)})`;
  }
  function renderVariants() {
    const car = A.carKey(), list = variantsOf(car);
    variantSel.classList.toggle('hidden', !list.length);
    if (!list.length) { variantSel.innerHTML = ''; return; }
    const base = models.find(m => m.key === car);
    variantSel.innerHTML = `<option value="${esc(car)}">${esc((base && base.label) || 'Standard')}</option>` + list.map(m => `<option value="${esc(m.key)}">${esc(variantText(m))}</option>`).join('');
    variantSel.value = loadedKey && loadedKey.split('.')[0] === car ? loadedKey : modelKey(car);
  }
  variantSel.addEventListener('change', async () => {
    const car = A.carKey(), key = variantSel.value;
    try { localStorage.setItem(variantPref(car), key); } catch (e) { }
    load();
    const m = models.find(x => x.key === key);
    if (!m || m.state === 'ready' || m.state === 'downloading') return;
    m.state = 'downloading'; m.done = 0; m.total = m.size || 0; renderVariants();
    const r = await A.modelGet(key);
    if (r && (r.error || r.stopped)) { if (r.error) A.toast(r.error); m.state = 'available'; renderVariants(); return; }
    markReady(key);
    if (key === loadedKey) load();
  });

  const renderer = new T.WebGLRenderer({ canvas: gl, antialias: true, alpha: true, powerPreference: 'high-performance' });
  renderer.debug.checkShaderErrors = false;
  renderer.outputColorSpace = T.SRGBColorSpace;
  const unpackReset = () => { const c = renderer.getContext(); if (renderer.capabilities.isWebGL2) for (const p of [c.UNPACK_ROW_LENGTH, c.UNPACK_IMAGE_HEIGHT, c.UNPACK_SKIP_PIXELS, c.UNPACK_SKIP_ROWS, c.UNPACK_SKIP_IMAGES]) renderer.state.pixelStorei(p, 0); };
  unpackReset();
  // A graphics driver reset (or VRAM pressure, e.g. with the sim running) drops the WebGL context. three.js re-uploads
  // meshes and image textures by itself, but everything drawn into render targets (room lighting, reflections, the
  // paint texture) is gone, so the car is loaded again the same way a car switch does it.
  let lostWait = 0;
  gl.addEventListener('webglcontextlost', e => {
    e.preventDefault(); A.toast('The graphics driver reset. The 3D view will come back in a moment.');
    clearTimeout(lostWait); lostWait = setTimeout(() => { if (renderer.getContext().isContextLost() && A.gpuStuck) A.gpuStuck(); }, 8000);
  }, false);
  gl.addEventListener('webglcontextrestored', () => {
    clearTimeout(lostWait);
    unpackReset(); pickDirty = true; texDirty = true; shadowsDirty = true; kKey = '';
    garageSet.kind = 'lost'; // the room's mirrors and lighting live in render targets too: frame() -> syncSet() rebuilds it
    trimParked(0); warmedFor = null;
    if (on) load(); else loadedKey = null;
  }, false);
  legacyShading();
  carAoShading();
  T.ShaderChunk.tonemapping_pars_fragment = T.ShaderChunk.tonemapping_pars_fragment.replace('vec3 CustomToneMapping( vec3 color ) { return color; }',
    'vec3 CustomToneMapping( vec3 color ) { color *= toneMappingExposure; float m = max( max( color.r, color.g ), color.b ); if ( m <= 0.8 ) return color; return color * ( ( 0.8 + 0.2 * ( 1.0 - exp( -( m - 0.8 ) / 0.2 ) ) ) / m ); }')
    .replace('vec3 CineonToneMapping( vec3 color ) {',
      'float filmicCurve( float x ) { float t = ( clamp( log2( max( x, 1e-6 ) ), -11.0, 4.0 ) + 3.5 ) / 7.5; float y = ((((((-0.496356 * t + 0.606281) * t + 1.336041) * t - 1.193663) * t - 1.497628) * t + 0.767292) * t + 1.155027) * t + 0.333220; y = clamp( y, 0.0, 1.0 ); return y <= 0.04045 ? y / 12.92 : pow( ( y + 0.055 ) / 1.055, 2.4 ); }\n'
      + 'vec3 CineonToneMapping( vec3 color ) {\ncolor *= toneMappingExposure;\nfloat fm = max( max( color.r, color.g ), color.b );\nreturn fm > 0.0 ? color * ( filmicCurve( fm ) / fm ) : vec3( 0.0 );\n');
  renderer.setClearColor(0x000000, 0);
  const scene = new T.Scene();
  const MAX_FOV = 90, WIDEST_FOV = 140, ROOM_ZOOM = 2.4;
  const baseFov = 35, camera = new T.PerspectiveCamera(baseFov, 1, 0.05, 200);
  const hemi = new T.HemisphereLight(0xffffff, 0x3a3634, 0.55);
  scene.add(hemi);
  const sun = new T.DirectionalLight(0xffffff, 1.1);
  sun.castShadow = true;
  sun.shadow.mapSize.set(2048, 2048);
  sun.shadow.bias = -0.0004;
  sun.shadow.normalBias = 0.02;
  sun.shadow.radius = 2;
  scene.add(sun, sun.target);
  const fill = new T.DirectionalLight(0xffffff, 0.35);
  scene.add(fill, fill.target);
  const camLight = new T.PointLight(0xffffff, 0, 0, 1.5);
  scene.add(camLight);
  const RIM_LIGHT = 0.7;
  const rims = [-1, 1].map(() => { const L = new T.DirectionalLight(0xffffff, RIM_LIGHT); L.visible = false; scene.add(L, L.target); return L; });
  const rimBack = new T.Vector3(), rimSide = new T.Vector3();
  function aimRims() {
    if (!rims[0].visible) return;
    rimBack.subVectors(carCenter, camera.position).setY(0).normalize();
    rimSide.set(-rimBack.z, 0, rimBack.x);
    rims.forEach((L, i) => {
      L.target.position.copy(carCenter);
      L.position.copy(carCenter).addScaledVector(rimBack, radius * 3).addScaledVector(rimSide, (i ? 1 : -1) * radius * 2.2).setY(carCenter.y + radius * 0.9);
      L.target.updateMatrixWorld(); L.updateMatrixWorld();
    });
  }
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = T.PCFShadowMap;
  const ground = new T.Mesh(new T.PlaneGeometry(1, 1), new T.ShadowMaterial({ opacity: 0.35 }));
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  scene.add(ground);
  const starScene = new T.Scene();
  const stars = (() => {
    const N = 2600, pos = new Float32Array(N * 3), col = new Float32Array(N * 3), sz = new Float32Array(N), ph = new Float32Array(N);
    let z = 12345;
    const rnd = () => ((z = Math.imul(z ^ z >>> 15, 2246822507) + 1013904223 | 0) >>> 0) / 4294967296;
    const tints = [[1, 1, 1], [0.78, 0.86, 1], [1, 0.9, 0.76], [0.9, 0.94, 1]];
    for (let i = 0; i < N; i++) {
      const u = rnd() * 2 - 1, a = rnd() * Math.PI * 2, d = 4 + Math.pow(rnd(), 1.4) * 38, h = Math.sqrt(1 - u * u);
      pos[i * 3] = Math.cos(a) * h * d; pos[i * 3 + 1] = u * d; pos[i * 3 + 2] = Math.sin(a) * h * d;
      const t = tints[Math.floor(rnd() * tints.length)], k = 0.55 + Math.pow(rnd(), 3) * 0.6;
      col[i * 3] = t[0] * k; col[i * 3 + 1] = t[1] * k; col[i * 3 + 2] = t[2] * k;
      sz[i] = (1.2 + Math.pow(rnd(), 4) * 2.2) * (1.4 - (d - 4) / 38 * 0.5);
      ph[i] = rnd() * 6.2832;
    }
    const g = new T.BufferGeometry();
    g.setAttribute('position', new T.BufferAttribute(pos, 3));
    g.setAttribute('tint', new T.BufferAttribute(col, 3));
    g.setAttribute('sz', new T.BufferAttribute(sz, 1));
    g.setAttribute('ph', new T.BufferAttribute(ph, 1));
    const px = { value: 1 };
    const m = new T.ShaderMaterial({
      uniforms: { px }, transparent: true, depthWrite: false,
      vertexShader: 'attribute vec3 tint;attribute float sz;attribute float ph;uniform float px;varying vec3 vC;void main(){vec3 v=normalize(cameraPosition-modelMatrix[3].xyz);float f=pow(0.5+0.5*sin(ph+dot(v,normalize(position))*22.0+ph*7.0*v.y),8.0);vC=tint*(1.1+1.4*f);gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0);gl_PointSize=sz*px*(1.0+0.6*f);}',
      fragmentShader: 'varying vec3 vC;void main(){float a=smoothstep(0.5,0.1,length(gl_PointCoord-0.5));gl_FragColor=vec4(vC,a);}'
    });
    const p = new T.Points(g, m);
    p.frustumCulled = false; p.visible = false; p.renderOrder = -1;
    p.onBeforeRender = r => { px.value = r.getPixelRatio(); };
    starScene.add(p);
    return p;
  })();

  const LOOK = { v: 2, tone: 'true', refl: 0.15, exp: 1, az: 35, el: 50, sun: 1.1, fill: 0.15, hemi: 0.1, sunCol: '#ffffff', skyCol: '#ffffff', groundCol: '#404040', env: ['#9aa2ae', '#5a606b', '#5c5f66'], shadow: true };
  const PLAIN_EXPOSURE = 0.93;
  const FOCUS_BLUR = 0.25, DEFAULT_FOV = 50, FOV_V = 2;
  let look = (() => {
    let o = null;
    try { o = JSON.parse(localStorage.getItem('liveryshop-scene') || 'null'); } catch (e) { }
    const num = (k, lo, hi, d) => o && typeof o[k] === 'number' ? Math.max(lo, Math.min(hi, o[k])) : d;
    return { ...LOOK, refl: o && o.v === LOOK.v && typeof o.refl === 'number' ? o.refl : LOOK.refl, fov: o && o.fovV === FOV_V ? num('fov', 15, 90, DEFAULT_FOV) : DEFAULT_FOV, fovV: FOV_V };
  })();

  const D2R = Math.PI / 180, f32 = new Float32Array(1), u32 = new Uint32Array(f32.buffer);
  function half(v) {
    f32[0] = v;
    const x = u32[0], s = (x >>> 16) & 0x8000, e = ((x >>> 23) & 0xff) - 112;
    if (e <= 0) return s;
    if (e >= 31) return s | 0x7bff;
    return s | (e << 10) | ((x & 0x7fffff) >>> 13);
  }
  function lin(hex) {
    const n = parseInt(String(hex).slice(1), 16) || 0;
    return [n >> 16, (n >> 8) & 255, n & 255].map(c => { c /= 255; return c <= 0.04045 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4); });
  }
  const sstep = (a, b, x) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); };

  function shader(L) {
    const c0 = lin(L.env[0]), c1 = lin(L.env[1]), c2 = lin(L.env[2]), sc = lin(L.sunCol);
    const se = Math.sin(L.el * D2R), ce = Math.cos(L.el * D2R);
    return (x, y, z, lonL, out) => {
      const cs = y * se + z * ce, lat = Math.asin(y) / D2R, lon = lonL / D2R;
      let r, g, b, k;
      const add = (col, w) => { r += col[0] * w; g += col[1] * w; b += col[2] * w; };
      if (y >= 0) { const t = y; r = (c1[0] + (c0[0] - c1[0]) * t) * 0.12; g = (c1[1] + (c0[1] - c1[1]) * t) * 0.12; b = (c1[2] + (c0[2] - c1[2]) * t) * 0.12; }
      else { const t = Math.min(1, -y * 3); r = c2[0] * (0.12 + 0.5 * t); g = c2[1] * (0.12 + 0.5 * t); b = c2[2] * (0.12 + 0.5 * t); }
      add(sc, 4 * sstep(Math.cos(24 * D2R), Math.cos(19 * D2R), cs));
      add(sc, 2.2 * sstep(62, 68, lat));
      k = sstep(5, 3.5, Math.abs(Math.abs(lon) - 105)) * sstep(2, 6, lat) * sstep(46, 40, lat);
      add(sc, 5 * k);
      k = sstep(4, 2.5, 180 - Math.abs(lon)) * sstep(6, 10, lat) * sstep(36, 30, lat);
      add(sc, 3 * k);
      out[0] = r; out[1] = g; out[2] = b;
    };
  }

  function envHdr(L) {
    const w = 1024, h = 512, shade = shader(L), o = [0, 0, 0], a = L.az * D2R;
    const head = '#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y ' + h + ' +X ' + w + '\n';
    const out = new Uint8Array(head.length + w * h * 4);
    for (let k = 0; k < head.length; k++) out[k] = head.charCodeAt(k);
    let p = head.length;
    for (let j = h - 1; j >= 0; j--) {
      const lat = ((j + 0.5) / h - 0.5) * Math.PI, y = Math.sin(lat), cl = Math.cos(lat);
      for (let i = 0; i < w; i++, p += 4) {
        const phi = ((i + 0.5) / w - 0.5) * 2 * Math.PI, wx = cl * Math.cos(phi), wz = cl * Math.sin(phi);
        const lonL = Math.atan2(wx, wz) - a, x = cl * Math.sin(lonL), z = cl * Math.cos(lonL);
        shade(x, y, z, Math.atan2(x, z), o);
        const m = Math.max(o[0], o[1], o[2]);
        if (m < 1e-30) continue;
        const e = Math.floor(Math.log2(m)) + 1, k = 256 / Math.pow(2, e);
        out[p] = Math.min(255, o[0] * k); out[p + 1] = Math.min(255, o[1] * k); out[p + 2] = Math.min(255, o[2] * k); out[p + 3] = e + 128;
        if (out[p] === 2 && out[p + 1] === 2) out[p + 1] = 3;
      }
    }
    let bin = '';
    for (let k = 0; k < out.length; k += 0x8000) bin += String.fromCharCode.apply(null, out.subarray(k, k + 0x8000));
    return btoa(bin);
  }

  function proceduralEnv(L) {
    const w = 1024, h = 512, data = new Uint16Array(w * h * 4), shade = shader(L), o = [0, 0, 0], a = L.az * D2R;
    const one = half(1);
    for (let j = 0; j < h; j++) {
      const lat = ((j + 0.5) / h - 0.5) * Math.PI, y = Math.sin(lat), cl = Math.cos(lat);
      for (let i = 0; i < w; i++) {
        const phi = ((i + 0.5) / w - 0.5) * 2 * Math.PI, wx = cl * Math.cos(phi), wz = cl * Math.sin(phi);
        const lonL = Math.atan2(wx, wz) - a, x = cl * Math.sin(lonL), z = cl * Math.cos(lonL);
        shade(x, y, z, Math.atan2(x, z), o);
        const p = (j * w + i) * 4;
        data[p] = half(o[0]); data[p + 1] = half(o[1]); data[p + 2] = half(o[2]); data[p + 3] = one;
      }
    }
    return { w, h, data };
  }


  const floorScene = new T.Scene();
  const mirrorRT = RT(1, 1);
  mirrorRT.texture.colorSpace = T.SRGBColorSpace;
  mirrorRT.texture.internalFormat = 'RGBA8';
  const floorUni = { mirror: { value: mirrorRT.texture }, res: { value: new T.Vector2(1, 1) }, center: { value: new T.Vector2() }, span: { value: new T.Vector2(1, 1) }, size: { value: 1 }, amount: { value: 0 }, clip: { value: 0 }, gap: { value: new T.Vector2() }, rough: { value: 0 }, blurStep: { value: 0 } };
  const floor = new T.Mesh(new T.PlaneGeometry(1, 1), new T.ShaderMaterial({
    uniforms: floorUni, transparent: true, depthWrite: false,
    vertexShader: 'varying vec3 vW;void main(){vec4 w=modelMatrix*vec4(position,1.0);vW=w.xyz;gl_Position=projectionMatrix*viewMatrix*w;}',
    fragmentShader: 'uniform sampler2D mirror;uniform vec2 res;uniform vec2 center;uniform vec2 span;uniform float size;uniform float amount;uniform float clip;uniform vec2 gap;uniform float rough;uniform float blurStep;varying vec3 vW;\n'
      + 'void main(){vec2 s=gl_FragCoord.xy/res;vec2 p=(1.5+rough*5.0)/res;'
      + 'vec4 m;if(blurStep>0.0){vec2 q=blurStep/res;vec4 a=vec4(0.0);float w=0.0;for(int bx=-3;bx<=3;bx++)for(int by=-3;by<=3;by++){float k=exp(-float(bx*bx+by*by)/4.5);a+=texture2D(mirror,s+vec2(float(bx),float(by))*q)*k;w+=k;}m=a/w;}'
      + 'else m=texture2D(mirror,s)*0.4+(texture2D(mirror,s+vec2(p.x,0.0))+texture2D(mirror,s-vec2(p.x,0.0))+texture2D(mirror,s+vec2(0.0,p.y))+texture2D(mirror,s-vec2(0.0,p.y)))*0.15;'
      + 'float d=length(vW.xz-center)/size;'
      + 'if(clip>0.0&&length(vW.xz-center)>clip)discard;if(gap.y>0.0){float gr=length(vW.xz-center);if(gr>gap.x&&gr<gap.y)discard;}gl_FragColor=vec4(m.rgb,m.a*amount*(1.0-smoothstep(0.5,2.2,d)));}'
  }));
  floor.rotation.x = -Math.PI / 2;
  floor.frustumCulled = false;
  floorScene.add(floor);

  const quadCam = new T.OrthographicCamera(-1, 1, 1, -1, 0, 1);
  function bakeContact() {
    if (!model) return;
    const box = new T.Box3().setFromObject(model), size = box.getSize(new T.Vector3()), c = box.getCenter(new T.Vector3());
    const sx = size.x * 1.8 + radius * 0.4, sz = size.z * 1.8 + radius * 0.4;
    floorUni.center.value.set(c.x, c.z);
    floorUni.span.value.set(sx, sz);
  }
  const dof = FOCUS_BLUR;
  const glow = 0.25;
  let shooting = false;
  let slowAsked = false, softwareChecked = false, lastFrameAt = 0;
  const frameGaps = [], SLOW_FRAME_MS = 1000 / 24;
  const perfInfo = { gpu: '', vendor: '', webgl: 0, maxTexture: 0, maxSamples: 0, screen: '', ratio: 1, view: '', fast: false, car: '', loadMs: 0, firstLoad: false, full: null, faster: null, test: null };
  let perfSentAt = 0, loadAt = 0, bench = null;
  const round1 = v => Math.round(v * 10) / 10;
  function perfSend(now) {
    if (!A.perf || (!now && performance.now() - perfSentAt < 30000)) return;
    perfSentAt = performance.now();
    perfInfo.screen = Math.round(screen.width * (devicePixelRatio || 1)) + 'x' + Math.round(screen.height * (devicePixelRatio || 1));
    perfInfo.ratio = devicePixelRatio || 1;
    perfInfo.view = Math.round(W * dpr) + 'x' + Math.round(H * dpr);
    A.perf(perfInfo);
  }
  function frameSummary(gaps) {
    const sorted = gaps.slice().sort((a, b) => a - b);
    return { frameMs: round1(sorted[sorted.length >> 1]), slowMs: round1(sorted[Math.min(sorted.length - 1, Math.floor(sorted.length * 0.95))]), frames: sorted.length };
  }
  const film = 1;
  function lightsKey(kind) { return 'liveryshop-lights-' + kind; }
  function loadLights(kind, fallback) {
    const fixed = kind === 'showroom' ? { night: false, floor: 'original', walls: 'original' } : kind === 'studio' ? { night: false } : {};
    try { const o = JSON.parse(localStorage.getItem(lightsKey(kind)) || 'null'); if (o) return { ...fallback, ...o, ...(o.v === 3 ? {} : { level: fallback.level, v: 3 }), ...fixed }; } catch (e) { }
    return { ...fallback, ...fixed };
  }
  const RING_DEFAULTS = () => [0, 1, 2, 3].map(() => ({ color: '#ffffff', level: 1 }));
  const LIGHT_DEFAULTS = { color: '#ffffff', level: 1, night: false, strips: 'all', ringLink: true, rings: RING_DEFAULTS(), v: 3 };
  let stageLights = loadLights('showroom', LIGHT_DEFAULTS);
  let carParts = [], carPartsStale = false, glowParts = [], glowPreview = null;
  function nightAmount() { return lightView ? lightView.nightK : stageLights.night ? 1 : 0; }
  function stageLevel() { return stageLights.level * (1 - 0.7 * nightAmount()) * (lightView ? lightView.dim : 1); }
  const NIGHT_TINT = new T.Color(0.8, 0.88, 1);
  const NIGHT_MIX = new T.Color();
  let lightView = null;
  function nightTint() { return NIGHT_MIX.setRGB(1, 1, 1).lerp(NIGHT_TINT, nightAmount()); }
  function stageColor() { return new T.Color(garageSet.studio ? '#ffffff' : stageLights.color).multiply(nightTint()); }
  const RING_NAMES = ['Inner ring', 'Second ring', 'Third ring', 'Outer ring'];
  function lightPartKey() {
    const k = stageLights.ceiling;
    return garageSet.studio && k && k !== 'rings' && garageSet.ceilingParts && garageSet.ceilingParts[k] ? k : '';
  }
  function lightParts() {
    const k = lightPartKey();
    if (!k) return { key: '', names: RING_NAMES.slice(0, garageSet.rings || 0), linked: stageLights.ringLink !== false, list: Array.isArray(stageLights.rings) ? stageLights.rings : RING_DEFAULTS() };
    const names = garageSet.ceilingParts[k], st = (stageLights.parts || {})[k] || {};
    return { key: k, names, linked: names.length > 1 && st.link !== false, list: Array.isArray(st.list) ? st.list : [] };
  }
  function stageRings(ringsOnly) {
    const lp = ringsOnly ? { key: '', names: RING_NAMES.slice(0, garageSet.rings || 0), linked: stageLights.ringLink !== false, list: Array.isArray(stageLights.rings) ? stageLights.rings : RING_DEFAULTS() } : lightParts();
    if (!lp.names.length || lp.linked) return null;
    const list = lp.list;
    return lp.names.map((n, i) => {
      const r = list[i] || { color: '#ffffff', level: 1 }, c = new T.Color(r.color || '#ffffff');
      c.multiply(nightTint());
      return { color: '#' + c.getHexString(), level: stageLevel() * Math.max(0, +r.level || 0) };
    });
  }
  const DISC_LIFT = 1.8;
  const RECT_SHEEN = 1.3, INSIDE_SPAN = [0.08, 0.4], CABIN_LIFT = 0.5, CABIN_FADE = 0.15;
  const WHEEL_ZONES = 6, WHEEL_ZONE_GROW = { inboard: 0.6, up: 0.15, around: 0.1 }, WHEEL_FILL = 0.1, WHEEL_SHADOW_LIFT = 0.7, WHEEL_FILL_SPEC = 2, WHEEL_RIM_SPEC = 1, WHEEL_RIM_SPEC_OCC = 6, WHEEL_RIM = [0.68, 0.04], WHEEL_FILL_DEPTH = 0.12, WHEEL_FILL_DEEP = 0.3;
  const ringSpecU = { rsC: { value: [0, 1, 2, 3].map(() => new T.Vector3()) }, rsAx: { value: [0, 1, 2, 3].map(() => new T.Vector2(1, 0)) }, rsA: { value: [0, 0, 0, 0] }, rsR: { value: [0, 0, 0, 0] }, rsW: { value: [0, 0, 0, 0] }, rsLe: { value: [0, 1, 2, 3].map(() => new T.Vector3()) }, rsN: { value: 0 }, rsK: { value: 0.7 }, rsGain: { value: 1 }, psShape: { value: 0 }, psY: { value: 0 }, psC: { value: new T.Vector2() }, psLe: { value: Array.from({ length: 7 }, () => new T.Vector3()) }, whN: { value: 0 }, whMin: { value: Array.from({ length: WHEEL_ZONES }, () => new T.Vector3()) }, whMax: { value: Array.from({ length: WHEEL_ZONES }, () => new T.Vector3()) }, whCMin: { value: Array.from({ length: WHEEL_ZONES }, () => new T.Vector3()) }, whCMax: { value: Array.from({ length: WHEEL_ZONES }, () => new T.Vector3()) }, whAx: { value: Array.from({ length: WHEEL_ZONES }, () => new T.Vector3()) }, whOut: { value: Array.from({ length: WHEEL_ZONES }, () => new T.Vector3()) }, whInv: { value: new T.Matrix4() } };
  const ringSpecGLSL = 'uniform vec3 rsC[ 4 ], rsLe[ 4 ];\nuniform vec2 rsAx[ 4 ];\nuniform float rsA[ 4 ], rsR[ 4 ], rsW[ 4 ];\nuniform int rsN;\nuniform float rsK, rsGain;\nuniform int psShape;\nuniform float psY;\nuniform vec2 psC;\nuniform vec3 psLe[ 7 ];\nuniform int whN;\nuniform vec3 whMin[ ' + WHEEL_ZONES + ' ], whMax[ ' + WHEEL_ZONES + ' ], whCMin[ ' + WHEEL_ZONES + ' ], whCMax[ ' + WHEEL_ZONES + ' ], whAx[ ' + WHEEL_ZONES + ' ], whOut[ ' + WHEEL_ZONES + ' ];\nuniform mat4 whInv;\n'
    + 'float inWheel( vec3 p ) { vec3 q = ( whInv * vec4( p, 1.0 ) ).xyz; for ( int k = 0; k < ' + WHEEL_ZONES + '; k ++ ) { if ( k >= whN ) break; if ( all( greaterThanEqual( q, whMin[ k ] ) ) && all( lessThanEqual( q, whMax[ k ] ) ) ) return 1.0; } return 0.0; }\n'
    + 'float inWheelRim( vec3 p ) { vec3 q = ( whInv * vec4( p, 1.0 ) ).xyz; for ( int k = 0; k < ' + WHEEL_ZONES + '; k ++ ) { if ( k >= whN ) break; if ( all( greaterThanEqual( q, whCMin[ k ] ) ) && all( lessThanEqual( q, whCMax[ k ] ) ) ) { vec3 c = ( whCMin[ k ] + whCMax[ k ] ) * 0.5, h = max( ( whCMax[ k ] - whCMin[ k ] ) * 0.5, vec3( 1e-4 ) ); float r = length( ( q - c ) / h * ( 1.0 - whAx[ k ] ) ), depth = ( whOut[ k ].x - dot( q, whAx[ k ] ) ) * whOut[ k ].y; return mix( ' + WHEEL_FILL_DEEP.toFixed(3) + ', 1.0, 1.0 - smoothstep( 0.0, whOut[ k ].z, depth ) ) * ( 1.0 - smoothstep( ' + (WHEEL_RIM[0] - WHEEL_RIM[1]).toFixed(3) + ', ' + (WHEEL_RIM[0] + WHEEL_RIM[1]).toFixed(3) + ', r ) ); } } return 0.0; }\n'
    + 'float rsPhi( float x ) { return 0.5 * ( 1.0 + tanh( 0.7978845608 * ( x + 0.044715 * x * x * x ) ) ); }\n'
    + 'float pBox( vec2 p, vec2 b, float r ) { vec2 q = abs( p ) - b + r; return length( max( q, 0.0 ) ) + min( max( q.x, q.y ), 0.0 ) - r; }\n'
    + 'float pSeg( vec2 p, vec2 a, vec2 b ) { vec2 pa = p - a, ba = b - a; return length( pa - ba * clamp( dot( pa, ba ) / dot( ba, ba ), 0.0, 1.0 ) ); }\n'
    + 'float pHex( vec2 p ) { p = abs( p ); return max( p.x, p.x * 0.5 + p.y * 0.8660254 ); }\n'
    + 'vec4 pCell( vec2 p ) { float s = 1.7320508; vec2 a = vec2( floor( p.x ) + 0.5, ( floor( p.y / s ) + 0.5 ) * s ), b = vec2( floor( p.x + 0.5 ), floor( p.y / s + 0.5 ) * s ); return dot( p - a, p - a ) < dot( p - b, p - b ) ? vec4( p - a, a ) : vec4( p - b, b ); }\n'
    + 'float pRing( vec2 c ) { float r = c.y / 0.8660254, q = c.x - r * 0.5; return floor( ( abs( q ) + abs( r ) + abs( q + r ) ) * 0.5 + 0.5 ); }\n'
    + 'vec3 panelD( vec2 p ) { float hw = 0.06, d = 1e9, id = 0.0;\n'
    + ' if ( psShape == 1 ) { for ( int k = 0; k < 7; k ++ ) { float y = ( float( k ) - 3.0 ) * 0.75; d = min( d, pSeg( p, vec2( - 3.0, y ), vec2( 3.0, y ) ) - hw * 1.4 ); } return vec3( d, hw * 1.4, clamp( floor( p.y / 0.75 + 0.5 ) + 3.0, 0.0, 6.0 ) ); }\n'
    + ' if ( psShape == 2 ) return vec3( pBox( p, vec2( 2.6, 1.25 ), 0.12 ), 9.0, 0.0 );\n'
    + ' if ( psShape == 3 ) { for ( int i = 0; i < 3; i ++ ) for ( int j = 0; j < 2; j ++ ) d = min( d, pBox( p - vec2( ( float( i ) - 1.0 ) * 1.8, float( j ) * 1.3 - 0.65 ), vec2( 0.78, 0.52 ), 0.06 ) ); return vec3( d, 9.0, ( p.y < 0.0 ? 0.0 : 3.0 ) + ( p.x < - 0.9 ? 0.0 : p.x > 0.9 ? 2.0 : 1.0 ) ); }\n'
    + ' if ( psShape == 4 ) { float best = 1e9; for ( int k = 0; k < 4; k ++ ) { float s = 0.65 + float( k ) * 0.6, a = abs( pBox( p, vec2( s * 1.4, s ), 0.3 ) ); if ( a < best ) { best = a; id = float( k ); } } return vec3( best - hw * 1.3, hw * 1.3, id ); }\n'
    + ' if ( psShape == 5 ) { float j = clamp( floor( p.y / 0.62 + 0.5 ), - 3.0, 3.0 ), u = p.x - ( mod( j, 2.0 ) > 0.5 ? 0.75 : 0.0 ), k = clamp( floor( u / 1.5 + 0.5 ), - 2.0, 2.0 ); return vec3( pBox( vec2( u - k * 1.5, p.y - j * 0.62 ), vec2( 0.55, hw * 1.3 ), hw * 1.3 ), hw * 1.3, j + 3.0 ); }\n'
    + ' if ( psShape == 6 ) { for ( int k = 0; k < 6; k ++ ) { float a = abs( p.y - ( float( k ) - 2.5 ) * 0.8 - 0.22 * sin( p.x * 1.5 + float( k ) ) ); if ( a < d ) { d = a; id = float( k ); } } return vec3( max( d * 0.85 - hw * 1.2, abs( p.x ) - 3.3 ), hw * 1.2, id ); }\n'
    + ' if ( psShape == 7 ) { for ( int k = - 2; k <= 2; k ++ ) { float x = float( k ) * 1.25, a = min( pSeg( p, vec2( x + 0.5, 0.0 ), vec2( x - 0.5, 1.7 ) ), pSeg( p, vec2( x + 0.5, 0.0 ), vec2( x - 0.5, - 1.7 ) ) ); if ( a < d ) { d = a; id = float( k + 2 ); } } return vec3( d - hw * 1.2, hw * 1.2, id ); }\n'
    + ' if ( psShape == 8 ) { vec4 q = pCell( p / 0.95 ); float reg = pHex( p ) - 3.0, r = pRing( q.zw ); id = abs( reg ) < 0.15 ? 3.0 : r <= 1.0 ? 0.0 : r < 2.5 ? 1.0 : 2.0; return vec3( min( max( ( 0.5 - pHex( q.xy ) ) * 0.95 - hw, reg ), abs( reg ) - hw * 1.4 ), hw, id ); }\n'
    + ' if ( psShape == 9 ) { vec4 q = pCell( p / 1.1 ); return vec3( length( q.zw ) * 1.1 > 2.9 ? 0.3 : ( pHex( q.xy ) - 0.5 ) * 1.1 + hw * 0.8, 9.0, min( 3.0, pRing( q.zw ) ) ); }\n'
    + ' return vec3( 1e9, 1.0, 0.0 ); }\n'
    + 'vec3 panelLight( vec3 P, vec3 R, float alpha ) { if ( psShape == 0 || R.y <= 0.02 || P.y >= psY ) return vec3( 0.0 ); float t = ( psY - P.y ) / R.y; vec2 q = P.xz + R.xz * t - psC;'
    + ' if ( abs( q.x ) > 5.0 || abs( q.y ) > 5.0 ) return vec3( 0.0 ); vec3 dd = panelD( q ); float e = 0.01; vec2 gd = vec2( panelD( q + vec2( e, 0.0 ) ).x, panelD( q + vec2( 0.0, e ) ).x ) - dd.x; vec2 u = length( gd ) > 1e-6 ? normalize( gd ) : vec2( 0.0, 1.0 );'
    + ' float sinT = length( R.xz ); vec2 rh = sinT > 1e-4 ? R.xz / sinT : vec2( 0.0 ); float ur = dot( u, rh ); float sg = rsK * max( alpha, 0.002 ) * t * sqrt( ur * ur / max( R.y * R.y, 0.0025 ) + 1.0 - ur * ur ); sg = max( sg, t * 0.0015 );'
    + ' float h = dd.y, c = dd.x + h; return psLe[ int( dd.z + 0.5 ) ] * ( rsPhi( ( c + h ) / sg ) - rsPhi( ( c - h ) / sg ) ) * rsGain; }\n'
    + 'vec3 ringLight( vec3 P, vec3 R, float alpha ) { vec3 sum = vec3( 0.0 ); for ( int k = 0; k < 4; k ++ ) { if ( k >= rsN ) break; vec3 c = rsC[ k ]; if ( R.y <= 0.02 || P.y >= c.y ) continue;'
    + ' float t = ( c.y - P.y ) / R.y; vec3 H = P + R * t; vec2 q = H.xz - c.xz; vec2 ax = rsAx[ k ]; vec2 ay = vec2( - ax.y, ax.x ); float al = dot( q, ax ), pe = dot( q, ay ); float cl = clamp( al, - rsA[ k ], rsA[ k ] );'
    + ' vec2 dv = vec2( al - cl, pe ); float dl = length( dv ); float d = abs( dl - rsR[ k ] ); vec2 u2 = dl > 1e-4 ? dv / dl : vec2( 0.0, 1.0 ); vec2 u = ax * u2.x + ay * u2.y;'
    + ' float sinT = length( R.xz ); vec2 rh = sinT > 1e-4 ? R.xz / sinT : vec2( 0.0 ); float ur = dot( u, rh ); float sg = rsK * max( alpha, 0.002 ) * t * sqrt( ur * ur / max( R.y * R.y, 0.0025 ) + 1.0 - ur * ur ); sg = max( sg, t * 0.0015 );'
    + ' float hw = rsW[ k ] * 0.5; sum += rsLe[ k ] * ( rsPhi( ( d + hw ) / sg ) - rsPhi( ( d - hw ) / sg ) ); } return sum * rsGain; }\n';
  const ringSpecCode = (pos, occ) => '{\nvec3 rsP = ' + pos + ';\nvec3 rsNw = inverseTransformDirection( normal, viewMatrix );\nvec3 rsV = normalize( cameraPosition - rsP );\nfloat rsO = ' + occ + ';\nfloat rsRub = rsO;\n#if !defined( CAR_PAINT ) && !defined( CAR_GLASS )\nrsRub = ' + WHEEL_RIM_SPEC.toFixed(3) + ' * inWheelRim( rsP ) * pow( rsO, ' + WHEEL_RIM_SPEC_OCC.toFixed(1) + ' );\n#endif\n'
    + 'reflectedLight.directSpecular += ( ringLight( rsP, reflect( - rsV, rsNw ), pow2( material.roughness ) ) + panelLight( rsP, reflect( - rsV, rsNw ), pow2( material.roughness ) ) ) * F_Schlick( material.specularColor, material.specularF90, saturate( dot( rsNw, rsV ) ) ) * rsRub;\n'
    + '#ifdef USE_CLEARCOAT\n{ vec3 rsNc = inverseTransformDirection( clearcoatNormal, viewMatrix ); clearcoatSpecularDirect += ( ringLight( rsP, reflect( - rsV, rsNc ), pow2( material.clearcoatRoughness ) ) + panelLight( rsP, reflect( - rsV, rsNc ), pow2( material.clearcoatRoughness ) ) ) * F_Schlick( material.clearcoatF0, material.clearcoatF90, saturate( dot( rsNc, rsV ) ) ) * rsRub; }\n#endif\n}\n';
  const ringSpecPatch = (sh, pos, occ) => {
    if (sh.fragmentShader.includes('ringLight(')) return;
    Object.assign(sh.uniforms, ringSpecU);
    sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>\n' + ringSpecGLSL).replace('#include <lights_fragment_end>', '#include <lights_fragment_end>\n' + ringSpecCode(pos, occ));
  };
  function ringSpecSync() {
    const rs = garageSet.ringSpec, u = ringSpecU, zones = model && model.userData.wheelZones;
    u.whN.value = zones ? Math.min(WHEEL_ZONES, zones.length) : 0;
    if (u.whN.value) { u.whInv.value.copy(model.matrixWorld).invert(); for (let i = 0; i < u.whN.value; i++) { u.whMin.value[i].copy(zones[i].min); u.whMax.value[i].copy(zones[i].max); u.whCMin.value[i].copy(zones[i].core.min); u.whCMax.value[i].copy(zones[i].core.max); u.whAx.value[i].set(zones[i].axle === 'x' ? 1 : 0, zones[i].axle === 'y' ? 1 : 0, zones[i].axle === 'z' ? 1 : 0); u.whOut.value[i].copy(zones[i].out); } }
    u.rsN.value = rs && garageSet.group ? Math.min(4, rs.geo.length) : 0;
    const pn = rs && garageSet.group ? rs.panel : null;
    u.psShape.value = pn ? pn.shape : 0;
    if (pn) { const p0 = garageSet.group.position; u.psY.value = pn.y + p0.y; u.psC.value.set(p0.x, p0.z); pn.le.forEach((v, k) => { if (k < 7) u.psLe.value[k].copy(v); }); u.rsK.value = garageSet.ringSpecK || 0.7; u.rsGain.value = garageSet.ringSpecGain || 1; }
    if (!u.rsN.value) return;
    const gp = garageSet.group.position;
    rs.geo.forEach((g, i) => { if (i > 3) return; u.rsC.value[i].fromArray(g.c).add(gp); u.rsAx.value[i].fromArray(g.ax); u.rsA.value[i] = g.a; u.rsR.value[i] = g.r; u.rsW.value[i] = g.w; u.rsLe.value[i].copy(rs.le[g.k - 1] || rs.le[0]); });
    u.rsK.value = garageSet.ringSpecK || 0.7; u.rsGain.value = garageSet.ringSpecGain || 1;
  }
  const carDiffuseU = { value: 1 }, carInsideU = { value: 1 }, carSpecU = { value: 1 }, carSharpU = { value: 1 }, glassSpecU = { value: 1 };
  const envBoxU = { envBoxMin: { value: new T.Vector3() }, envBoxMax: { value: new T.Vector3() }, envCap: { value: new T.Vector3() }, envBoxOn: { value: 0 } };
  const sharpEnv = (sh, pos) => {
    if (sh.fragmentShader.includes('envBoxDir(')) return;
    Object.assign(sh.uniforms, envBoxU);
    sh.uniforms.carSharp = carSharpU;
    if (pos === 'vGlassW') sh.vertexShader = sh.vertexShader.replace('#include <common>', '#include <common>\nvarying vec3 vGlassW;').replace('#include <project_vertex>', '#include <project_vertex>\nvGlassW = ( modelMatrix * vec4( transformed, 1.0 ) ).xyz;');
    sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>\nuniform float carSharp, envBoxOn;\nuniform vec3 envBoxMin, envBoxMax, envCap;\n' + (pos === 'vGlassW' ? 'varying vec3 vGlassW;\n' : '')
      + 'vec3 envBoxDir( vec3 p, vec3 d ) { vec3 sd = mix( vec3( 1.0 ), sign( d ), step( 1e-5, abs( d ) ) ); vec3 inv = sd / max( abs( d ), vec3( 1e-5 ) ); vec3 tf = max( ( envBoxMin - p ) * inv, ( envBoxMax - p ) * inv ); float t = max( min( min( tf.x, tf.y ), tf.z ), 0.0 ); return normalize( p + d * t - envCap ); }\n')
      .replace('#include <envmap_physical_pars_fragment>', T.ShaderChunk.envmap_physical_pars_fragment.split('roughnessToMip( roughness )').join('roughnessToMip( roughness * carSharp )')
        .split('reflectVec = transformDirectionByInverseViewMatrix( reflectVec, viewMatrix );').join('reflectVec = transformDirectionByInverseViewMatrix( reflectVec, viewMatrix );\nif ( envBoxOn > 0.5 ) reflectVec = envBoxDir( ' + pos + ', reflectVec );'));
  };
  const wheelFillU = { value: new T.Color(0, 0, 0) };
  const envTintU = { value: new T.Vector3(1, 1, 1) }, envLit = { room: false, from: new T.Color(), to: new T.Color(), k: 1 };
  // Ceiling lights switch like real studio lights: a new shape makes the old ceiling light dim out, the shape swaps
  // while it's dark and the new one glows up; Night ramps the brightness and tint instead of jumping. Only the
  // ceiling light's level moves (lightView, read by stageLevel / stageColor / stageRings), so the backdrop stays lit.
  // A shape the page hasn't drawn yet is made off the main thread while the old light dims.
  const DIM_DOWN = 250, DIM_UP = 350, NIGHT_RAMP = 450;
  let shownLights = null;
  const lightAnim = { phase: '', at: 0, ready: false, ask: 0, nightAt: 0, nightFrom: 0, nightTo: 0, nightK: 0, q: false };
  const easeLight = t => { t = Math.max(0, Math.min(1, t)); return t * t * (3 - 2 * t); };
  function lightAnimTick() {
    lightAnim.q = false;
    const now = performance.now();
    let dim = 1;
    if (lightAnim.phase === 'down') {
      dim = 1 - easeLight((now - lightAnim.at) / DIM_DOWN);
      if (dim <= 0 && lightAnim.ready) { lightAnim.phase = 'up'; lightAnim.at = now; dim = 0; }
    } else if (lightAnim.phase === 'up') {
      dim = easeLight((now - lightAnim.at) / DIM_UP);
      if (dim >= 1) lightAnim.phase = '';
    }
    if (lightAnim.nightAt) {
      const k = easeLight((now - lightAnim.nightAt) / NIGHT_RAMP);
      lightAnim.nightK = lightAnim.nightFrom + (lightAnim.nightTo - lightAnim.nightFrom) * k;
      if (k >= 1) lightAnim.nightAt = 0;
    }
    if (!lightAnim.phase && !lightAnim.nightAt) { lightView = null; applyStageLightsNow(); return; }
    lightView = { dim, nightK: lightAnim.nightK };
    if (lightAnim.phase === 'down' && shownLights) {
      const keep = stageLights;
      stageLights = shownLights;
      try { applyStageLightsNow(true); } finally { stageLights = keep; }
    } else applyStageLightsNow();
    lightAnim.q = true;
    requestAnimationFrame(lightAnimTick);
  }
  function lightAnimKick() { if (!lightAnim.q) { lightAnim.q = true; requestAnimationFrame(lightAnimTick); } }
  let nightWas = null, litGroup = null;
  function applyStageLights() {
    const panelNow = garageSet.studio ? stageLights.ceiling || 'rings' : '', nightNow = !!stageLights.night, same = !!garageSet.group && garageSet.group === litGroup;
    const shapeChange = same && !!panelWas && !!panelNow && panelNow !== panelWas, nightChange = same && nightWas !== null && nightNow !== nightWas;
    const animate = on && !!W && !!model && !shooting && !bench;
    if (!animate) { lightAnim.phase = ''; lightAnim.nightAt = 0; lightView = null; applyStageLightsNow(); return; }
    if (nightChange) {
      lightAnim.nightFrom = lightView ? lightView.nightK : nightWas ? 1 : 0;
      lightAnim.nightTo = nightNow ? 1 : 0; lightAnim.nightK = lightAnim.nightFrom; lightAnim.nightAt = performance.now();
      nightWas = nightNow;
    }
    if (shapeChange && lightAnim.phase !== 'down') {
      const dim = lightView ? lightView.dim : 1;
      lightAnim.phase = 'down'; lightAnim.at = performance.now() - (1 - dim) * DIM_DOWN;
    }
    if (lightAnim.phase === 'down' && garageSet.built && garageSet.built.ceilingSoon) {
      const ask = ++lightAnim.ask;
      lightAnim.ready = false;
      garageSet.built.ceilingSoon(panelNow, () => { if (ask === lightAnim.ask) { lightAnim.ready = true; lightAnimKick(); } });
    } else lightAnim.ready = true;
    if (lightAnim.phase || lightAnim.nightAt) { if (!lightView) lightView = { dim: 1, nightK: lightAnim.nightAt ? lightAnim.nightFrom : nightNow ? 1 : 0 }; lightAnimKick(); return; }
    applyStageLightsNow();
  }
  function applyStageLightsNow(old) {
    if (!old) { nightWas = !!stageLights.night; shownLights = stageLights; }
    litGroup = garageSet.group;
    envTintSync();
    syncGlow();
    const panelNow = garageSet.studio ? stageLights.ceiling || 'rings' : '';
    if (garageSet.setLights) garageSet.setLights({ color: '#' + stageColor().getHexString(), level: stageLevel(), rings: stageRings(), night: !!stageLights.night, baseColor: stageLights.color, baseLevel: stageLights.level, strips: stageLights.strips || 'all', floor: stageLights.floor || 'original', walls: stageLights.walls || 'original', ceiling: stageLights.ceiling || 'plain' });
    if (panelNow !== panelWas) { const first = !panelWas; panelWas = panelNow; if (!first && garageSet.group) placeSet(); }
    applyLook();
    captureQuick();
  }
  let panelWas = '';
  let shadowsDirty = true;
  const setScene = new T.Scene();
  const setHemi = new T.HemisphereLight(0xffffff, 0x3a3634, 0.5), setSun = new T.DirectionalLight(0xffffff, 1), setFill = new T.DirectionalLight(0xffffff, 0.3);
  setSun.castShadow = true;
  setSun.shadow.mapSize.set(2048, 2048);
  setSun.shadow.bias = -0.0004;
  setSun.shadow.radius = 2;
  setScene.add(setHemi, setSun, setSun.target, setFill, setFill.target);
  const shadowProxy = new T.Group(), proxyMat = new T.MeshBasicMaterial({ colorWrite: false, depthWrite: false });
  shadowProxy.matrixAutoUpdate = false;
  function syncProxy() {
    shadowsDirty = true;
    while (shadowProxy.children.length) shadowProxy.remove(shadowProxy.children[0]);
    if (!model || !garageSet.group) { setScene.remove(shadowProxy); return; }
    model.updateMatrixWorld(true);
    model.traverse(o => {
      if (!o.isMesh || o.userData.glass || o.userData.glow) return;
      const m = new T.Mesh(o.geometry, proxyMat);
      m.matrixAutoUpdate = false;
      m.matrix.copy(o.matrixWorld);
      m.castShadow = true;
      m.frustumCulled = false;
      shadowProxy.add(m);
    });
    setScene.add(shadowProxy);
    captureSoon();
  }
  const aoHit = new T.MeshBasicMaterial({ side: T.DoubleSide, colorWrite: false });
  const aoPoint = new T.ShaderMaterial({
    glslVersion: T.GLSL3, depthTest: false, depthWrite: false, toneMapped: false,
    blending: T.CustomBlending, blendSrc: T.OneFactor, blendDst: T.OneFactor, blendEquation: T.AddEquation,
    uniforms: { depthMap: { value: null }, lightVP: { value: new T.Matrix4() }, dir: { value: new T.Vector3() }, base: { value: 0 }, outW: { value: 1 }, outH: { value: 1 }, push: { value: 0 }, bias: { value: 0 }, span: { value: 1 }, reach: { value: 1 } },
    vertexShader: 'uniform sampler2D depthMap;uniform mat4 lightVP;uniform vec3 dir;uniform float base,outW,outH,push,bias,span,reach;out vec2 vAo;'
      + 'void main(){float id=float(gl_VertexID)+base;float row=floor(id/outW);float col=id-row*outW;'
      + 'gl_Position=vec4((col+0.5)/outW*2.0-1.0,(row+0.5)/outH*2.0-1.0,0.0,1.0);gl_PointSize=1.0;'
      + 'vec3 n=normalize(mat3(modelMatrix)*normal);float c=dot(n,dir);'
      + 'vec4 p=lightVP*vec4((modelMatrix*vec4(position,1.0)).xyz+n*push+dir*push,1.0);vec3 q=p.xyz/p.w*0.5+0.5;'
      + 'float gap=q.z-textureLod(depthMap,q.xy,0.0).r;float lit=gap<=bias?1.0:smoothstep(0.0,reach,gap*span);float w=max(c,0.0);vAo=vec2(w*lit,w);}',
    fragmentShader: 'in vec2 vAo;out vec4 aoOut;void main(){aoOut=vec4(vAo,0.0,1.0);}'
  });
  function carAoMats(on) {
    let changed = false;
    const all = new Set([bodyMat]);
    for (const m of meshes) for (const x of [m.material, m.userData.orig, m.userData.keep]) if (x && x.isMeshStandardMaterial) all.add(x);
    for (const g of glassOverlays) if (g.material) all.add(g.material);
    for (const x of all) {
      const has = !!(x.defines && 'CAR_AO' in x.defines);
      if (has === on) continue;
      x.defines = { ...(x.defines || {}) };
      if (on) x.defines.CAR_AO = ''; else delete x.defines.CAR_AO;
      x.needsUpdate = true; changed = true;
    }
    if (changed) rewarm();
  }
  const PLAIN_WHEEL_LIGHT = '0.35';
  function wheelDim() {
    const on = plainSet(), all = new Set();
    for (const m of meshes) if (m.userData.wheelPart) for (const x of [m.material, m.userData.orig, m.userData.keep]) if (x && x.isMeshStandardMaterial && x !== bodyMat) all.add(x);
    for (const x of all) {
      if ((!!x.defines && x.defines.CAR_DIM === PLAIN_WHEEL_LIGHT) === on) continue;
      x.defines = { ...(x.defines || {}) };
      if (on) x.defines.CAR_DIM = PLAIN_WHEEL_LIGHT; else delete x.defines.CAR_DIM;
      x.needsUpdate = true;
    }
  }
  async function shadeCar(car) {
    const list = meshes.filter(m => m.geometry.attributes.position && m.geometry.attributes.normal);
    const geos = new Map();
    for (const m of list) if (!geos.has(m.geometry)) geos.set(m.geometry, m);
    let total = 0;
    for (const g of geos.keys()) total += g.attributes.position.count;
    if (!total || !renderer.capabilities.isWebGL2) return false;
    if (baked && typeof baked.ao === 'string') {
      let bytes = null;
      try { bytes = Uint8Array.from(atob(baked.ao), c => c.charCodeAt(0)); } catch (e) { }
      if (bytes && bytes.length === total) {
        let at = 0;
        for (const g of geos.keys()) {
          const n = g.attributes.position.count, ao = new Float32Array(n);
          for (let k = 0; k < n; k++) ao[k] = bytes[at + k] / 255;
          at += n;
          g.setAttribute('carAo', new T.BufferAttribute(ao, 1));
        }
        facts.ao = bytes;
        carAoMats(true);
        return true;
      }
    }
    const floatBlend = renderer.extensions.has('EXT_float_blend') && renderer.extensions.has('EXT_color_buffer_float');
    const outW = 2048, outH = Math.ceil(total / outW), size = 1024, dirs = 256;
    const acc = new T.WebGLRenderTarget(outW, outH, { type: floatBlend ? T.FloatType : T.HalfFloatType, depthBuffer: false, minFilter: T.NearestFilter, magFilter: T.NearestFilter, generateMipmaps: false });
    const depth = new T.WebGLRenderTarget(size, size, { depthTexture: new T.DepthTexture(size, size, T.UnsignedIntType), minFilter: T.NearestFilter, magFilter: T.NearestFilter, generateMipmaps: false });
    const hits = new T.Scene(), points = new T.Scene(), mats = [];
    model.updateMatrixWorld(true);
    for (const m of list) {
      if (!m.visible || m.userData.glass) continue;
      const h = new T.Mesh(m.geometry, m.userData.depthMat || aoHit);
      h.matrixAutoUpdate = false; h.matrix.copy(m.matrixWorld); h.frustumCulled = false;
      hits.add(h);
    }
    let base = 0;
    for (const [g, m] of geos) {
      const pg = new T.BufferGeometry();
      pg.setAttribute('position', g.attributes.position);
      pg.setAttribute('normal', g.attributes.normal);
      const mat = aoPoint.clone();
      mat.uniforms.base.value = base; mat.uniforms.outW.value = outW; mat.uniforms.outH.value = outH;
      const p = new T.Points(pg, mat);
      p.matrixAutoUpdate = false; p.matrix.copy(m.matrixWorld); p.matrixWorld.copy(m.matrixWorld); p.frustumCulled = false;
      points.add(p); mats.push(mat);
      g.userData.aoBase = base;
      base += g.attributes.position.count;
    }
    const box = new T.Box3().setFromObject(model), c = box.getCenter(new T.Vector3()), r = box.getSize(new T.Vector3()).length() / 2;
    const eye = new T.OrthographicCamera(-r, r, r, -r, r * 0.5, r * 3.5), dir = new T.Vector3(), vp = new T.Matrix4(), flat = new T.Camera();
    const keepTarget = renderer.getRenderTarget(), keepAuto = renderer.autoClear, keepShadow = renderer.shadowMap.autoUpdate, keepColor = renderer.getClearColor(new T.Color()), keepAlpha = renderer.getClearAlpha();
    let ok = true;
    try {
      renderer.shadowMap.autoUpdate = false;
      renderer.setClearColor(0x000000, 0);
      renderer.setRenderTarget(acc); renderer.clear(true, false, false);
      let last = performance.now();
      for (let i = 0; i < dirs; i++) {
        const y = 1 - (i + 0.5) / dirs * 2, s = Math.sqrt(1 - y * y), a = i * 2.399963229728653;
        dir.set(Math.cos(a) * s, y, Math.sin(a) * s);
        eye.position.copy(c).addScaledVector(dir, r * 2);
        eye.up.set(Math.abs(y) > 0.99 ? 1 : 0, Math.abs(y) > 0.99 ? 0 : 1, 0);
        eye.lookAt(c); eye.updateMatrixWorld(true);
        vp.multiplyMatrices(eye.projectionMatrix, eye.matrixWorldInverse);
        renderer.autoClear = true;
        renderer.setRenderTarget(depth);
        renderer.render(hits, eye);
        for (const mat of mats) {
          const u = mat.uniforms;
          u.depthMap.value = depth.depthTexture; u.lightVP.value.copy(vp); u.dir.value.copy(dir);
          u.push.value = r * 2 / size * 1.5; u.bias.value = 0.5 / size; u.span.value = r * 3; u.reach.value = r * 0.25;
        }
        renderer.autoClear = false;
        renderer.setRenderTarget(acc);
        renderer.render(points, flat);
        if (performance.now() - last > 40) {
          renderer.setRenderTarget(keepTarget);
          await paintNow();
          last = performance.now();
          if (model !== car) { ok = false; break; }
        }
      }
      if (ok) {
        const n = outW * outH * 4, raw = floatBlend ? new Float32Array(n) : new Uint16Array(n);
        renderer.readRenderTargetPixels(acc, 0, 0, outW, outH, raw);
        const val = floatBlend ? i => raw[i] : i => T.DataUtils.fromHalfFloat(raw[i]);
        let seen = false;
        for (let k = 1; k < n && !seen; k += 4) seen = val(k) > 0;
        if (!seen) throw new Error('No car shading');
        const bytes = new Uint8Array(total);
        for (const g of geos.keys()) {
          const count = g.attributes.position.count, b = g.userData.aoBase, ao = new Float32Array(count);
          for (let k = 0; k < count; k++) { const w = val((b + k) * 4 + 1); ao[k] = w > 1e-4 ? Math.min(1, val((b + k) * 4) / w) : 1; }
          if (bytes) for (let k = 0; k < count; k++) bytes[b + k] = Math.round(ao[k] * 255);
          g.setAttribute('carAo', new T.BufferAttribute(ao, 1));
        }
        facts.ao = bytes;
      }
    } catch (e) {
      ok = false;
    } finally {
      renderer.setRenderTarget(keepTarget);
      renderer.autoClear = keepAuto; renderer.shadowMap.autoUpdate = keepShadow; renderer.setClearColor(keepColor, keepAlpha);
      acc.dispose(); depth.depthTexture.dispose(); depth.dispose();
      for (const p of points.children) { p.geometry.dispose(); p.material.dispose(); }
    }
    if (!ok || model !== car) return false;
    carAoMats(true);
    return true;
  }
  const garageSet = { kind: '', group: null, view: null, seq: 0, occ: null, boxes: [], glowMeshes: [], addedGlow: [] };
  function setOccShown(o, k) {
    const m = o.material;
    if (m && m.userData.thin) m.userData.thin.value = k;
    else if (m) { if (!m.transparent) { m.transparent = true; m.needsUpdate = true; } m.opacity = k; }
    o.visible = k > 0.01;
  }
  function occShown(b) {
    const p = camera.position, q = cam.target;
    let t0 = 0, t1 = 1;
    for (const ax of ['x', 'z']) {
      const d = q[ax] - p[ax];
      if (Math.abs(d) < 1e-9) { if (p[ax] < b.min[ax] || p[ax] > b.max[ax]) return 1; continue; }
      let a = (b.min[ax] - p[ax]) / d, c = (b.max[ax] - p[ax]) / d;
      if (a > c) [a, c] = [c, a];
      t0 = Math.max(t0, a); t1 = Math.min(t1, c);
    }
    if (t0 > t1) return 1;
    const y = Math.max(p.y + (q.y - p.y) * t0, p.y + (q.y - p.y) * t1), lo = b.min.y - 0.4, hi = b.min.y + 0.05;
    const s = Math.max(0, Math.min(1, (y - lo) / (hi - lo)));
    return 1 - s * s * (3 - 2 * s);
  }
  let occCur = [], occTarget = [], occT = 0, occQ = false;
  function applyOcc() { (garageSet.occ || []).forEach((o, i) => setOccShown(o, occCur[i] ?? 1)); }
  function occSettled() { return occTarget.every((v, i) => (occCur[i] ?? 1) === v); }
  function occTick(t) {
    occQ = false;
    const dt = Math.min(0.05, occT ? (t - occT) / 1000 : 0.016), k = 1 - Math.pow(0.0005, dt);
    occT = t;
    occTarget.forEach((v, i) => { let c = occCur[i] ?? 1; c += (v - c) * k; occCur[i] = Math.abs(v - c) < 0.01 ? v : c; });
    applyOcc();
    camRender();
    if (!occSettled()) { occQ = true; requestAnimationFrame(occTick); } else occT = 0;
  }
  function clearView() {
    if (!garageSet.occ) return;
    occTarget = garageSet.boxes.map(occShown);
    garageSet.occ.forEach((o, i) => { const j = garageSet.occ.indexOf(o.userData.fadeWith); if (j >= 0) occTarget[i] = occTarget[j]; });
    occCur.length = occTarget.length;
    applyOcc();
    if (!occSettled() && !occQ) { occQ = true; requestAnimationFrame(occTick); }
  }
  let sets = null, setsP = null;
  function needSets() {
    if (sets) return Promise.resolve(sets);
    return setsP || (setsP = new Promise((ok, no) => {
      if (window.LiverySets) { ok(); return; }
      const add = (src, next) => { const s = document.createElement('script'); s.src = src; s.onload = next; s.onerror = no; document.head.appendChild(s); };
      add('sets.js', ok);
    }).then(() => (sets = window.LiverySets(T, renderer, () => { render(); captureSoon(); }))).finally(() => { setsP = null; }));
  }
  const ROOM_KEY = 'showroom';
  const SCENES = ['studio'], SCENE_KEY = 'liveryshop-3d-scene';
  let setChoice = 'studio';
  try { localStorage.removeItem('graphica-scene'); const s = localStorage.getItem(SCENE_KEY); if (SCENES.includes(s)) setChoice = s; } catch (e) { }
  const plainSet = () => setChoice === 'plain';
  let roomState = null, roomBuf = null, roomP = null;
  const roomReady = () => !!roomState && roomState.state === 'ready';
  function activeSet() { return setChoice === 'studio' ? 'studio' : setChoice === 'showroom' && roomReady() ? 'showroom' : ''; }
  function roomFailed() { return !!model && radius > 1.2 && (garageSet.failed || (setChoice === 'showroom' && !!roomState && !roomReady() && !roomPending())); }
  function roomFailUI() { roomFail.classList.toggle('hidden', !roomFailed()); }
  function roomPending() { return setChoice === 'showroom' && !!model && radius > 1.2 && !garageSet.failed && (!roomState || roomState.state === 'available' || roomState.state === 'downloading'); }
  async function roomData() {
    if (roomBuf) return roomBuf;
    if (!roomP) roomP = (async () => { try { const r = await fetch(roomState.url, { cache: 'no-store' }); if (r.ok) roomBuf = await r.arrayBuffer(); } catch (e) { } roomP = null; return roomBuf; })();
    return roomP;
  }
  function doorLight() {
    const a = look.az * Math.PI / 180, e = look.el * Math.PI / 180;
    return Math.max(0, Math.min(1, Math.cos(e) * Math.sin(a) * 1.6)) * Math.max(0, Math.min(1, (65 - look.el) / 40));
  }
  function syncSetLights() {
    setHemi.intensity = hemi.intensity; setHemi.color.copy(hemi.color); setHemi.groundColor.copy(hemi.groundColor);
    setSun.intensity = sun.intensity; setSun.color.copy(sun.color);
    setFill.intensity = fill.intensity; setFill.color.copy(fill.color);
  }
  function floorY() { return ground.position.y + (garageSet.group ? garageSet.sink || 0 : 0); }
  function placeSet() {
    shadowsDirty = true;
    const sd = new T.Vector3().subVectors(sun.position, sun.target.position).normalize();
    setSun.target.position.copy(sun.target.position);
    setSun.position.copy(sun.target.position).addScaledVector(sd, 40);
    setFill.position.copy(fill.position); setFill.target.position.copy(fill.target.position);
    const sc = setSun.shadow.camera, r = garageSet.group ? 14 : radius * 4;
    sc.left = sc.bottom = -r; sc.right = sc.top = r; sc.near = 1; sc.far = 90;
    sc.updateProjectionMatrix();
    setSun.shadow.normalBias = sun.shadow.normalBias;
    if (garageSet.group) {
      garageSet.group.position.set(floorUni.center.value.x, floorY() - (garageSet.lift || 0), floorUni.center.value.y);
      floorUni.clip.value = garageSet.lift ? garageSet.top : 0;
      if (garageSet.gap) floorUni.gap.value.set(garageSet.gap[0], garageSet.gap[1]); else floorUni.gap.value.set(0, 0);
      garageSet.group.updateMatrixWorld(true);
      if (garageSet.carLights) { garageSet.carLights.position.copy(garageSet.group.position); garageSet.carLights.updateMatrixWorld(true); }
      if (garageSet.fitCar && garageSet.carLights && model && !carBox.isEmpty()) { garageSet.fitCar(carBox.clone().translate(garageSet.carLights.position.clone().negate()), model, renderer); camRender(); }
      garageSet.boxes = (garageSet.occ || []).map(o => new T.Box3().setFromObject(o));
      const l = garageSet.light || { x: 0, y: 4.6, z: 0 };
      overhead.position.set(garageSet.group.position.x + l.x, garageSet.group.position.y + l.y, garageSet.group.position.z + l.z);
      overhead.target.position.copy(carCenter);
      overhead.shadow.normalBias = radius * 0.005;
    }
    const groundSize = garageSet.group && garageSet.lift ? garageSet.top * 1.4 : radius * 8;
    ground.scale.set(groundSize, groundSize, 1);
    overhead.visible = !!garageSet.group && !!garageSet.light;
  }
  const overhead = new T.SpotLight(0xffffff, 0.5, 0, Math.PI / 2.5, 0.9);
  overhead.castShadow = true;
  overhead.shadow.mapSize.set(2048, 2048);
  overhead.shadow.bias = -0.0004;
  overhead.shadow.radius = 2;
  overhead.shadow.camera.near = 0.5;
  overhead.shadow.camera.far = 12;
  overhead.visible = false;
  scene.add(overhead, overhead.target);
  let lightsChunk = null;
  function spotDirect(on) {
    const c = T.ShaderChunk.lights_fragment_begin;
    if (on) { if (lightsChunk) T.ShaderChunk.lights_fragment_begin = lightsChunk; lightsChunk = null; return; }
    if (lightsChunk) return;
    const a = c.indexOf('#if ( NUM_SPOT_LIGHTS > 0 ) && defined( RE_Direct )'), b = a < 0 ? -1 : c.indexOf('#endif', c.indexOf('#pragma unroll_loop_end', a));
    if (a < 0 || b < 0) return;
    lightsChunk = c;
    T.ShaderChunk.lights_fragment_begin = c.slice(0, a) + c.slice(b + 6);
  }
  function disposeTree(root) {
    if (!root) return;
    const keepTex = t => t === scene.environment || t.isRenderTargetTexture || (pmTarget && t === pmTarget.texture);
    root.traverse(o => {
      if (o.geometry) o.geometry.dispose();
      for (const m of Array.isArray(o.material) ? o.material : o.material ? [o.material] : []) {
        for (const k in m) { const v = m[k]; if (v && v.isTexture && !keepTex(v)) v.dispose(); }
        m.dispose();
      }
      if (o.isLight && o.shadow && o.shadow.map) o.shadow.dispose();
    });
  }
  const setCache = new Map();
  function dropSet(r) { disposeTree(r.group); disposeTree(r.carLights); if (r.dispose) r.dispose(); }
  function flushSets() { for (const r of setCache.values()) dropSet(r); setCache.clear(); }
  function buildSet(kind) { return needSets().then(s => kind === 'showroom' ? roomData().then(buf => s.build(kind, buf)) : s.build(kind)); }
  function takeSet(kind) {
    const r = setCache.get(kind);
    if (!r) return null;
    setCache.delete(kind);
    if (r.carFor !== model) { dropSet(r); return null; }
    return r;
  }
  function syncSet() {
    if (!model && garageSet.group && setChoice) return;
    const want = setChoice && model && radius > 1.2 ? activeSet() : '';
    if (want === garageSet.kind) return;
    const leaving = garageSet.kind, leftR = garageSet.built;
    garageSet.kind = want;
    const seq = ++garageSet.seq;
    if (garageSet.group) {
      setScene.remove(garageSet.group);
      spotDirect(true);
      if (garageSet.carLights) scene.remove(garageSet.carLights);
      if (leftR && want) { leftR.carFor = model; setCache.set(leaving, leftR); }
      else { disposeTree(garageSet.group); disposeTree(garageSet.carLights); if (garageSet.dispose) garageSet.dispose(); }
      setMirrorList = [];
      syncMirrors();
      garageSet.backdrop = null; garageSet.carLights = null; garageSet.fitCar = null; garageSet.dispose = null; garageSet.built = null; envLit.room = false; envTintSync(); garageSet.beams = false; garageSet.reflectors = null; garageSet.cutouts = null; setScene.fog = null;
      setScene.background = rawTex;
      garageSet.group = null; garageSet.glowing = false; garageSet.glowMeshes = []; garageSet.addedGlow = []; garageSet.view = null; garageSet.lift = 0; garageSet.top = 0;
      floorUni.clip.value = 0; floorUni.rough.value = 0; garageSet.floorBlur = 0; floorUni.gap.value.set(0, 0); garageSet.gap = null; garageSet.occ = null; garageSet.boxes = []; garageSet.room = null; garageSet.light = null; garageSet.panels = null; garageSet.filmic = false; if (garageSet.tone) garageSet.tone.tex.dispose(); garageSet.tone = null; carDiffuseU.value = 1; carInsideU.value = 1; carSpecU.value = 1; garageSet.envBox = null; envBoxU.envBoxOn.value = 0; garageSet.ringSpec = null; ringSpecU.rsN.value = 0; carSharpU.value = 1; glassSpecU.value = 1; garageSet.blender = null; garageSet.rings = 0; panelVisKey = '';
      overhead.visible = false;
      scene.environment = pmTarget ? pmTarget.texture : null;
      placeFloor();
      syncProxy();
      applyLook();
    }
    if (!want) return;
    garageSet.failed = false;
    const ready = takeSet(want);
    (ready ? Promise.resolve(ready) : buildSet(want)).then(r => {
      if (seq !== garageSet.seq) { if (r) { r.carFor = model; setCache.set(want, r); } return; }
      if (!r) { garageSet.failed = true; busyDone(); render(); return; }
      if (r.sealed) setScene.background = null;
      garageSet.group = r.group; garageSet.view = r.view; garageSet.occ = r.occluders || null; garageSet.room = r.room || null; garageSet.floor = r.floor || null; garageSet.light = r.light || null; garageSet.reflect = r.reflect; garageSet.sealed = !!r.sealed; garageSet.lift = r.lift || 0; garageSet.setLights = r.setLights || null; garageSet.top = r.top || 0; garageSet.gap = r.gap || null; garageSet.panels = r.panels && r.panels.length ? r.panels : null; garageSet.filmic = !!r.filmic; garageSet.studio = !!r.studio; garageSet.studioJob = r.studioJob || null; garageSet.vignette = r.vignette || 0; if (garageSet.tone) garageSet.tone.tex.dispose(); garageSet.tone = r.tone ? toneTable(r.tone) : null; carDiffuseU.value = r.carDiffuse || 1; carInsideU.value = r.carInside || 1; garageSet.ringSpec = r.ringSpec || null; garageSet.ringSpecK = r.ringSpecK || 0; garageSet.ringSpecGain = r.ringSpecGain || 0; garageSet.carSpec = r.carSpec || 1; garageSet.envBox = r.envBox || null; carSpecU.value = r.carSpec || 1; carSharpU.value = r.carSharp || 1; glassSpecU.value = r.glassSpec || 1; garageSet.blender = r.blender || null; garageSet.rings = r.rings || 0;
      garageSet.built = r;
      spotDirect(false);
      setScene.add(r.group);
      garageSet.glowing = markGlow(r.group);
      garageSet.cutouts = [];
      r.group.traverse(o => { if (o.userData.cutout) garageSet.cutouts.push(o); });
      garageSet.backdrop = r.backdrop || null;
      garageSet.carLights = r.carLights || null; garageSet.fitCar = r.fitCar || null; garageSet.dispose = r.dispose || null; garageSet.beams = !!r.beams; setScene.fog = r.fog || null;
      if (r.carLights) scene.add(r.carLights);
      garageSet.reflectors = r.reflectors || null;
      garageSet.mirrorGlow = r.mirrorGlow || null;
      garageSet.bounds = r.bounds || null;
      setMirrorList = (r.mirrors || []).concat(r.mirrorCeil ? [{ mat: r.mirrorCeil.mat, mesh: r.mirrorCeil.mesh, normal: [0, -1, 0], point: [0, r.mirrorCeil.y, 0], blur: r.mirrorCeil.blur || 0, edge: r.mirrorCeil.edge }] : []);
      syncMirrors();
      if (r.mirrorFloor) floorOccPatch(r.mirrorFloor);
      if (r.floorVis) floorVisPatch(r.floorVis);
      if (r.bounds) for (const m of r.reflectors || []) pxPatch(m);
      garageSet.sink = r.sink || 0;
      floorUni.rough.value = r.floorRough || 0;
      garageSet.floorBlur = r.floorBlur || 0;
      garageSet.bloom = r.bloom || null;
      garageSet.exposure = r.exposure || null;
      stageLights = loadLights(want, LIGHT_DEFAULTS);
      garageSet.strips = r.strips || null;
      garageSet.floorIds = r.floorIds || []; garageSet.wallIds = r.wallIds || [];
      garageSet.ceilings = r.ceilings || null;
      garageSet.ceilingParts = r.ceilingParts || null;
      garageSet.ceilingShape = r.ceilingShape || null;
      roomOptions();
      stageUI();
      placeSet();
      syncProxy();
      placeFloor();
      cam.yaw = r.view.yaw; cam.pitch = r.view.pitch;
      if (homeDist < roomHome()) cam.dist = homeDist = roomHome();
      place();
      warmedFor = null;
      applyStageLights();
      warmShaders();
    }).catch(() => { garageSet.failed = true; busyDone(); render(); });
  }

  const cubeRT = new T.WebGLCubeRenderTarget(1024, { type: T.HalfFloatType });
  cubeRT.texture.colorSpace = T.LinearSRGBColorSpace;
  const cubeCam = new T.CubeCamera(0.05, 500, cubeRT);
  for (const c of cubeCam.children) c.layers.enable(1);
  const eqRT = RT(2048, 1024, { type: T.HalfFloatType });
  const eqScene = new T.Scene();
  const eqQuad = new T.Mesh(new T.PlaneGeometry(2, 2), new T.ShaderMaterial({
    uniforms: { cube: { value: cubeRT.texture } }, depthTest: false, depthWrite: false,
    vertexShader: 'varying vec2 vU;void main(){vU=uv;gl_Position=vec4(position.xy,0.0,1.0);}',
    fragmentShader: 'uniform samplerCube cube;varying vec2 vU;void main(){float phi=(vU.x-0.5)*6.2831853;float th=(vU.y-0.5)*3.1415927;vec3 d=vec3(cos(th)*cos(phi),sin(th),cos(th)*sin(phi));gl_FragColor=vec4(textureCube(cube,d).rgb,1.0);}'
  }));
  eqQuad.frustumCulled = false;
  eqScene.add(eqQuad);
  let capT = 0, capFirst = 0;
  const envMix = { from: null, to: null, shown: null, cube: null, pm: null, t: 1, at: 0, q: false };
  const ENV_FADE = 0.45;
  const envMixMat = new T.ShaderMaterial({
    uniforms: { a: { value: null }, b: { value: null }, k: { value: 0 } }, depthTest: false, depthWrite: false, blending: T.NoBlending,
    vertexShader: 'varying vec2 vU;void main(){vU=uv;gl_Position=vec4(position.xy,0.0,1.0);}',
    fragmentShader: 'uniform sampler2D a;uniform sampler2D b;uniform float k;varying vec2 vU;void main(){gl_FragColor=mix(texture2D(a,vU),texture2D(b,vU),k);}'
  });
  function envTarget() { return RT(eqRT.width, eqRT.height, { type: T.HalfFloatType, depthBuffer: false }); }
  function envBlend(a, b, k, out) {
    const keep = renderer.getRenderTarget();
    envMixMat.uniforms.a.value = a.texture; envMixMat.uniforms.b.value = b.texture; envMixMat.uniforms.k.value = k;
    quadPass(envMixMat, out);
    renderer.setRenderTarget(keep);
  }
  function envPublish() {
    const keep = renderer.getRenderTarget();
    envMix.pm = envMix.pm || new T.PMREMGenerator(renderer);
    envMix.cube = envMix.pm.fromEquirectangular(envMix.shown.texture, envMix.cube);
    renderer.setRenderTarget(keep);
    return envMix.cube.texture;
  }
  function envFadeTick(t) {
    envMix.q = false;
    if (!envMix.to || !envMix.from) return;
    const dt = envMix.at ? (t - envMix.at) / 1000 : 0;
    envMix.at = t;
    envMix.t = Math.min(1, envMix.t + dt / ENV_FADE);
    const k = envMix.t * envMix.t * (3 - 2 * envMix.t);
    envBlend(envMix.from, envMix.to, k, envMix.shown);
    envLit.k = k;
    envTintSync();
    envPublish();
    camRender();
    if (envMix.t < 1) { envMix.q = true; requestAnimationFrame(envFadeTick); }
  }
  function stageLight() { return stageColor().multiplyScalar(stageLevel()); }
  function envTintSync() {
    const t = envTintU.value;
    if (garageSet.group) wheelFillU.value.copy(stageLight()).multiplyScalar(WHEEL_FILL); else wheelFillU.value.setRGB(0, 0, 0);
    if (!envLit.room || !garageSet.group) { t.set(1, 1, 1); return; }
    const cur = stageLight(), shown = envLit.from.clone().lerp(envLit.to, envLit.k), f = (c, w) => w > 1e-4 ? Math.min(8, c / w) : 1;
    t.set(f(cur.r, shown.r), f(cur.g, shown.g), f(cur.b, shown.b));
  }
  function showSetEnv(eq, fade) {
    if (!envMix.shown) { envMix.from = envTarget(); envMix.to = envTarget(); envMix.shown = envTarget(); fade = false; }
    if (fade) envBlend(envMix.shown, envMix.shown, 0, envMix.from);
    envBlend(eq, eq, 1, envMix.to);
    if (fade) {
      envMix.t = 0; envMix.at = 0;
      if (!envMix.q) { envMix.q = true; requestAnimationFrame(envFadeTick); }
    } else {
      envMix.t = 1;
      envBlend(envMix.to, envMix.to, 1, envMix.shown);
    }
    return envPublish();
  }
  const pxU = { pxC: { value: new T.Vector3() }, pxR: { value: 1 }, pxH: { value: 1 }, pxP: { value: new T.Vector3() } };
  function pxPatch(m) {
    if (!m || m.userData.px) return;
    m.userData.px = true;
    const prev = m.onBeforeCompile, prevKey = m.customProgramCacheKey;
    m.onBeforeCompile = (sh, r) => {
      if (prev) prev.call(m, sh, r);
      Object.assign(sh.uniforms, pxU);
      sh.vertexShader = sh.vertexShader.replace('#include <common>', '#include <common>\nvarying vec3 vPxW;').replace('#include <fog_vertex>', '#include <fog_vertex>\nvPxW = (modelMatrix * vec4(transformed, 1.0)).xyz;');
      sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>\nvarying vec3 vPxW;uniform vec3 pxC;uniform float pxR;uniform float pxH;uniform vec3 pxP;\n'
        + 'vec3 pxDir(vec3 d){vec3 o=vPxW-pxC;float a=dot(d.xz,d.xz),b=dot(o.xz,d.xz),c=dot(o.xz,o.xz)-pxR*pxR;float t=a>1e-6?(-b+sqrt(max(0.0,b*b-a*c)))/a:1e4;'
        + 'if(d.y>1e-4)t=min(t,(pxH-o.y)/d.y);else if(d.y<-1e-4)t=min(t,(-o.y)/d.y);t=max(t,0.0);return normalize(vPxW+d*t-pxP);}')
        .replace('envmap_physical_pars_fragment>', 'envmap_physical_pars_fragment>');
      sh.fragmentShader = sh.fragmentShader.replace('#include <envmap_physical_pars_fragment>', T.ShaderChunk.envmap_physical_pars_fragment.replace('reflectVec = transformDirectionByInverseViewMatrix( reflectVec, viewMatrix );', 'reflectVec = pxDir( transformDirectionByInverseViewMatrix( reflectVec, viewMatrix ) );'));
    };
    m.customProgramCacheKey = () => (prevKey ? prevKey.call(m) : '') + 'px';
    m.needsUpdate = true;
  }
  let capQuickAt = 0, capQuickQ = false;
  function captureQuick() {
    clearTimeout(capT);
    capT = setTimeout(() => { capT = 0; captureEnv(false); }, 250);
    const go = () => { capQuickQ = false; capQuickAt = performance.now(); captureEnv(false, true); };
    if (performance.now() - capQuickAt >= 60) go();
    else if (!capQuickQ) { capQuickQ = true; requestAnimationFrame(go); }
  }
  function captureSoon() {
    const now = performance.now();
    if (!capT) capFirst = now;
    clearTimeout(capT);
    capT = setTimeout(() => { capT = 0; captureEnv(true); }, Math.max(0, Math.min(200, capFirst + 450 - now)));
  }
  function captureEnv(fade, quick) {
    if (!garageSet.group || !model) return;
    if (warming || warmedFor !== model) { captureSoon(); return; }
    if (!quick) { clearTimeout(capT); capT = 0; }
    for (const o of garageSet.occ || []) setOccShown(o, 1);
    cubeCam.position.set(floorUni.center.value.x, ground.position.y + radius * 0.35, floorUni.center.value.y);
    envBoxU.envBoxOn.value = garageSet.envBox ? 1 : 0;
    if (garageSet.envBox) { const gp = garageSet.group.position; envBoxU.envBoxMin.value.fromArray(garageSet.envBox.lo).add(gp); envBoxU.envBoxMax.value.fromArray(garageSet.envBox.hi).add(gp); envBoxU.envCap.value.copy(cubeCam.position); }
    if (garageSet.bounds) {
      pxU.pxC.value.copy(garageSet.group.position);
      pxU.pxR.value = garageSet.bounds.r;
      pxU.pxH.value = garageSet.bounds.h;
      pxU.pxP.value.copy(cubeCam.position);
    }
    const keepAuto = renderer.shadowMap.autoUpdate, keepOcc = occUni.value;
    renderer.shadowMap.autoUpdate = false;
    occUni.value = 0;
    const reflectors = garageSet.reflectors || [];
    let r = null;
    for (let bounce = quick ? 1 : 0; bounce < 2; bounce++) {
      if (!quick) for (const m of reflectors) {
        const k = bounce ? m.userData.envK || 1 : 0;
        if (m.envMapIntensity !== k || (bounce && m.envMap !== r.texture)) { m.envMap = bounce ? r.texture : m.envMap; m.envMapIntensity = k; m.needsUpdate = true; }
      }
      renderer.shadowMap.needsUpdate = !quick;
      if (garageSet.backdrop) garageSet.backdrop.visible = false;
      { const glowOff = []; if (garageSet.ringSpec && garageSet.group) garageSet.group.traverse(o => { if (o.userData.glow && o.visible) { o.visible = false; glowOff.push(o); } }); cubeCam.update(renderer, setScene); for (const o of glowOff) o.visible = true; }
      if (garageSet.backdrop) garageSet.backdrop.visible = true;
      renderer.setRenderTarget(eqRT);
      renderer.render(eqScene, quadCam);
      renderer.setRenderTarget(null);
      if (quick) break;
      const pm = new T.PMREMGenerator(renderer), next = pm.fromEquirectangular(eqRT.texture);
      pm.dispose();
      if (r) r.dispose();
      r = next;
    }
    renderer.shadowMap.autoUpdate = keepAuto;
    if (r) r.dispose();
    const lit = stageLight(), was = envLit.room ? envLit.from.clone().lerp(envLit.to, envLit.k) : lit;
    const env = showSetEnv(eqRT, !!fade && envReady);
    envLit.room = true; envLit.to.copy(lit);
    if (envMix.t < 1) { envLit.from.copy(was); envLit.k = 0; } else { envLit.from.copy(lit); envLit.k = 1; }
    envTintSync();
    scene.environment = env;
    for (const m of reflectors) { if (m.envMap !== env) m.needsUpdate = true; m.envMap = env; m.envMapIntensity = m.userData.envK || 1; }
    envReady = true;
    clearView();
    if (quick) occUni.value = keepOcc; else bakeOcclusion();
    render();
  }
  const OCC_N = 128, OCC_COLS = 16, OCC_TILE = 256, OCC_W = 2048, OCC_PIX = 32;
  const occUni = { value: 0 }, cabinU = { value: 0 }, occDU = { oc: { value: new T.Vector3() }, orad: { value: 1 }, od: { value: new T.Vector3() } };
  const occGLSL = 'vec3 occDir(float i){float y=1.0-(i+0.5)/' + OCC_N + '.0*2.0;float r=sqrt(max(0.0,1.0-y*y));float a=i*2.399963229728653;return vec3(cos(a)*r,y,sin(a)*r);}\n'
    + 'vec3 occRight(vec3 d){vec3 u=abs(d.y)<0.99?vec3(0.0,1.0,0.0):vec3(1.0,0.0,0.0);return normalize(cross(u,d));}\n';
  const occDepthVS = 'uniform vec3 oc;uniform float orad;uniform vec3 od;varying vec2 vU;\n' + occGLSL
    + 'void main(){vU=uv;vec3 p=(modelMatrix*vec4(position,1.0)).xyz-oc;vec3 r=occRight(od),u=cross(od,r);gl_Position=vec4(dot(p,r)/orad,dot(p,u)/orad,-dot(p,od)/orad,1.0);}';
  const occDepthMat = new T.ShaderMaterial({ uniforms: occDU, side: T.DoubleSide, vertexShader: occDepthVS, fragmentShader: '#include <packing>\nvarying vec2 vU;void main(){gl_FragColor=packDepthToRGBA(gl_FragCoord.z);}' });
  const occLumRT = RT(OCC_N, 1, { type: T.HalfFloatType, minFilter: T.NearestFilter, magFilter: T.NearestFilter, depthBuffer: false });
  const occLumScene = new T.Scene();
  const occLumQuad = new T.Mesh(new T.PlaneGeometry(2, 2), new T.ShaderMaterial({
    uniforms: { eq: { value: eqRT.texture } }, depthTest: false, depthWrite: false,
    vertexShader: 'void main(){gl_Position=vec4(position.xy,0.0,1.0);}',
    fragmentShader: 'uniform sampler2D eq;\n' + occGLSL
      + 'vec3 eqAt(vec3 d){d=normalize(d);return texture2D(eq,vec2(atan(d.z,d.x)/6.2831853+0.5,asin(clamp(d.y,-1.0,1.0))/3.1415927+0.5)).rgb;}\n'
      + 'void main(){float i=floor(gl_FragCoord.x);vec3 d=occDir(i);vec3 r=occRight(d),u=cross(d,r);vec3 s=eqAt(d);'
      + 'for(int k=1;k<48;k++){float f=sqrt(float(k)/48.0)*0.32;float a=float(k)*2.39996;s+=eqAt(d+(r*cos(a)+u*sin(a))*f);}'
      + 'gl_FragColor=vec4(vec3(dot(s/48.0,vec3(0.2126,0.7152,0.0722))),1.0);}'
  }));
  occLumQuad.frustumCulled = false;
  occLumScene.add(occLumQuad);
  const occVisGLSL = 'uniform sampler2D atl;uniform sampler2D lum;uniform vec3 oc;uniform float orad;uniform float fy;uniform float fspan;\n' + occGLSL
    + 'float occVis(vec3 p,float i,vec3 d){vec3 r=occRight(d),u=cross(d,r);vec3 q=p-oc;vec2 xy=vec2(dot(q,r),dot(q,u))/orad*0.5+0.5;if(xy.x<0.0||xy.y<0.0||xy.x>1.0||xy.y>1.0)return 1.0;float t=0.5-0.5*dot(q,d)/orad;'
    + 'vec2 uv=vec2((mod(i,' + OCC_COLS + '.0)+xy.x)/' + OCC_COLS + '.0,(floor(i/' + OCC_COLS + '.0)+xy.y)/' + (OCC_N / OCC_COLS) + '.0);return unpackRGBAToDepth(texture2D(atl,uv))<t-0.003?0.0:1.0;}\n'
    + 'float occL(float i){return texture2D(lum,vec2((i+0.5)/' + OCC_N + '.0,0.5)).r;}\n';
  const OCC_FLOOR = 1024;
  const occFloorRT = RT(OCC_FLOOR, OCC_FLOOR, { depthBuffer: false });
  const occFloorTmp = RT(OCC_FLOOR, OCC_FLOOR, { depthBuffer: false });
  const PANEL_NX = 12, PANEL_NZ = 8, PANEL_MASK = 1024, PANEL_SHARE = 0.5;
  const panelVisRT = RT(OCC_FLOOR, OCC_FLOOR, { depthBuffer: false });
  const panelAccRT = RT(OCC_FLOOR, OCC_FLOOR, { depthBuffer: false, type: T.HalfFloatType });
  const panelMaskRT = RT(PANEL_MASK, PANEL_MASK);
  const panelCam = new T.PerspectiveCamera(60, 1, 0.05, 50);
  const panelUni = { oc: occDU.oc, sw: { value: 1 }, fy: { value: 0 }, fspan: { value: 1 }, lp: { value: new T.Vector3() }, vp: { value: new T.Matrix4() }, mask: { value: panelMaskRT.texture } };
  const panelAccMat = new T.ShaderMaterial({
    uniforms: panelUni, depthTest: false, depthWrite: false, blending: T.CustomBlending, blendEquation: T.AddEquation, blendSrc: T.OneFactor, blendDst: T.OneFactor,
    vertexShader: 'varying vec2 vU;void main(){vU=uv;gl_Position=vec4(position.xy,0.0,1.0);}',
    fragmentShader: 'uniform vec3 oc,lp;uniform float sw,fy,fspan;uniform mat4 vp;uniform sampler2D mask;varying vec2 vU;'
      + 'void main(){vec3 q=vec3(oc.x+(vU.x-0.5)*fspan,fy,oc.z+(vU.y-0.5)*fspan);vec3 L=lp-q;float d2=dot(L,L);float c=max(L.y,0.0)/sqrt(d2);float w=c*c/d2;'
      + 'vec4 h=vp*vec4(q,1.0);float vis=1.0;if(h.w>0.0){vec2 n=h.xy/h.w;if(abs(n.x)<1.0&&abs(n.y)<1.0)vis=1.0-smoothstep(0.2,0.8,texture2D(mask,n*0.5+0.5).r);}'
      + 'gl_FragColor=vec4(w*vis,w,0.0,1.0)*sw;}'
  });
  const panelResolveMat = new T.ShaderMaterial({
    uniforms: { acc: { value: panelAccRT.texture } }, depthTest: false, depthWrite: false,
    vertexShader: 'varying vec2 vU;void main(){vU=uv;gl_Position=vec4(position.xy,0.0,1.0);}',
    fragmentShader: 'uniform sampler2D acc;varying vec2 vU;void main(){vec4 a=texture2D(acc,vU);gl_FragColor=vec4(vec3(a.g>1e-8?a.r/a.g:1.0),1.0);}'
  });
  const panelMaskMat = new T.MeshBasicMaterial({ color: 0xffffff, side: T.DoubleSide, toneMapped: false });
  let panelVisKey = '';
  function panelMaskCut(m) {
    return m.userData.panelCut || (m.userData.panelCut = new T.ShaderMaterial({
      uniforms: { map: { value: m.userData.orig.map } }, side: T.DoubleSide,
      vertexShader: 'varying vec2 vU;void main(){vU=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0);}',
      fragmentShader: m.userData.glass
        ? 'uniform sampler2D map;varying vec2 vU;void main(){if(texture2D(map,vU).a<0.1)discard;gl_FragColor=vec4(1.0);}'
        : 'uniform sampler2D map;varying vec2 vU;void main(){if(texture2D(map,vU).a<0.5)discard;gl_FragColor=vec4(1.0);}'
    }));
  }
  function bakePanelVis(solid) {
    const ps = garageSet.panels, g = garageSet.group;
    if (!ps || !g) return;
    const key = [model.uuid, g.position.x, g.position.y, g.position.z, occFloorMat.uniforms.fspan.value, floorY()].join('|');
    if (key === panelVisKey) return;
    panelUni.fy.value = floorY();
    panelUni.fspan.value = occFloorMat.uniforms.fspan.value;
    const keepSet = new Set(solid), hidden = [];
    scene.traverse(o => { if ((o.isMesh || o.isPoints || o.isLine || o.isSprite) && o.visible && !keepSet.has(o)) { o.visible = false; hidden.push(o); } });
    const keep = solid.map(m => [m, m.material, m.frustumCulled]);
    for (const m of solid) { m.frustumCulled = false; m.material = m.userData.depthMat && m.userData.orig && m.userData.orig.map ? panelMaskCut(m) : panelMaskMat; }
    renderer.setRenderTarget(panelAccRT);
    renderer.setClearColor(0x000000, 0);
    renderer.clear();
    let seed = 7;
    const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    const lp = new T.Vector3();
    for (const p of ps) {
      const c = new T.Vector3().fromArray(p.c).add(g.position), u = new T.Vector3().fromArray(p.u), v = new T.Vector3().fromArray(p.v);
      const nu = u.length() >= v.length() ? PANEL_NX : PANEL_NZ, nv = nu === PANEL_NX ? PANEL_NZ : PANEL_NX;
      panelUni.sw.value = (p.k || 1) / (nu * nv);
      for (let i = 0; i < nu; i++) for (let j = 0; j < nv; j++) {
        const a = ((i + rnd()) / nu) * 2 - 1, b = ((j + rnd()) / nv) * 2 - 1;
        lp.copy(c).addScaledVector(u, a).addScaledVector(v, b);
        const dist = lp.distanceTo(occDU.oc.value);
        panelCam.position.copy(lp);
        panelCam.up.set(0, 0, 1);
        panelCam.lookAt(occDU.oc.value);
        panelCam.fov = Math.min(170, 2 * Math.asin(Math.min(0.999, occDU.orad.value / Math.max(dist, 1e-3))) * 180 / Math.PI * 1.05);
        panelCam.near = Math.max(0.01, dist - occDU.orad.value * 1.1);
        panelCam.far = dist + occDU.orad.value * 1.1;
        panelCam.updateProjectionMatrix();
        panelCam.updateMatrixWorld();
        renderer.setRenderTarget(panelMaskRT);
        renderer.setClearColor(0x000000, 1);
        renderer.clear();
        renderer.render(scene, panelCam);
        panelUni.lp.value.copy(lp);
        panelUni.vp.value.multiplyMatrices(panelCam.projectionMatrix, panelCam.matrixWorldInverse);
        renderer.autoClear = false;
        quadPass(panelAccMat, panelAccRT);
        renderer.autoClear = true;
      }
    }
    for (const [m, mat, fc] of keep) { m.material = mat; m.frustumCulled = fc; }
    for (const o of hidden) o.visible = true;
    quadPass(panelResolveMat, panelVisRT);
    for (let i = 0; i < 2; i++) {
      bloomBlurMat.uniforms.src.value = panelVisRT.texture; bloomBlurMat.uniforms.dir.value.set(1.5 / OCC_FLOOR, 0);
      quadPass(bloomBlurMat, occFloorTmp);
      bloomBlurMat.uniforms.src.value = occFloorTmp.texture; bloomBlurMat.uniforms.dir.value.set(0, 1.5 / OCC_FLOOR);
      quadPass(bloomBlurMat, panelVisRT);
    }
    panelVisKey = key;
  }
  const occFloorScene = new T.Scene();
  const occFloorMat = new T.ShaderMaterial({
    uniforms: { oc: occDU.oc, orad: occDU.orad, atl: { value: null }, lum: { value: occLumRT.texture }, fy: { value: 0 }, fspan: { value: 1 } }, depthTest: false, depthWrite: false,
    vertexShader: 'varying vec2 vU;void main(){vU=uv;gl_Position=vec4(position.xy,0.0,1.0);}',
    fragmentShader: '#include <packing>\nvarying vec2 vU;\n' + occVisGLSL
      + 'void main(){vec3 q=vec3(oc.x+(vU.x-0.5)*fspan,fy+0.02,oc.z+(vU.y-0.5)*fspan);float a=0.0,w=0.0;'
      + 'for(int k=0;k<' + OCC_N + ';k++){float i=float(k);vec3 d=occDir(i);if(d.y>0.0){float L=occL(i)*d.y;w+=L;a+=L*occVis(q,i,d);}}'
      + 'gl_FragColor=vec4(vec3(w>1e-6?a/w:1.0),1.0);}'
  });
  const occFloorQuad = new T.Mesh(new T.PlaneGeometry(2, 2), occFloorMat);
  occFloorQuad.frustumCulled = false;
  occFloorScene.add(occFloorQuad);
  const occGatherVS = '#include <packing>\nuniform float base;uniform vec2 osz;attribute float vid;varying vec2 vO;\n' + occVisGLSL
    + 'void main(){vec3 p=(modelMatrix*vec4(position,1.0)).xyz;vec3 n=normalize(mat3(modelMatrix)*normal);float a=0.0,wa=0.0,b=0.0,wb=0.0;'
    + 'for(int k=0;k<' + OCC_N + ';k++){float i=float(k);vec3 d=occDir(i);float c=dot(n,d);float L=occL(i);'
    + 'if(c>0.0){vec3 s=p+n*0.03;wa+=c*L;a+=c*L*occVis(s,i,d)*step(fy,s.y);}else{vec3 s=p-n*0.03;wb-=c*L;b-=c*L*occVis(s,i,d)*step(fy,s.y);}}'
    + 'vO=vec2(wa>1e-6?a/wa:1.0,wb>1e-6?b/wb:1.0);float id=vid+base;'
    + 'gl_Position=vec4((mod(id,osz.x)+0.5)/osz.x*2.0-1.0,(floor(id/osz.x)+0.5)/osz.y*2.0-1.0,0.0,1.0);gl_PointSize=1.0;}';
  let occAtlas = null, occDepthFor = null, occModel = null, occSeq = 0, occBusy = false;
  const occPixU = { occFlr: { value: occFloorRT.texture }, occPvm: { value: panelVisRT.texture }, occLum: { value: occLumRT.texture }, occOc: occDU.oc, occFy: occFloorMat.uniforms.fy, occSpan: occFloorMat.uniforms.fspan, occPf: { value: 0 } };
  const occPixGLSL = 'varying vec3 vOccW;uniform sampler2D occFlr, occPvm, occLum;uniform vec3 occOc;uniform float occFy, occSpan, occPf;\n'
    + 'vec3 occDirP(float i){float y=1.0-(i+0.5)/' + OCC_N + '.0*2.0;float r=sqrt(max(0.0,1.0-y*y));float a=i*2.399963229728653;return vec3(cos(a)*r,y,sin(a)*r);}\n'
    + 'float occFloorAt(vec2 xz){vec2 uv=(xz-occOc.xz)/occSpan+0.5;if(uv.x<=0.0||uv.y<=0.0||uv.x>=1.0||uv.y>=1.0)return 1.0;return mix(texture2D(occFlr,uv).r,texture2D(occPvm,uv).r,occPf);}\n'
    + 'float occUnder(vec3 p,vec3 g){return mix(1.0,occFloorAt(p.xz),smoothstep(0.3,0.7,-g.y));}\n'
    + 'float occFloorHit(vec3 p,vec3 d){if(d.y>-0.01)return 1.0;return occFloorAt(p.xz+d.xz*(occFy-p.y)/d.y);}\n'
    + 'float occFloorPix(vec3 p,vec3 n,vec3 g){if(p.y<occFy)return 0.0;float a=0.0,w=0.0;'
    + '\nfor(int k=0;k<' + OCC_PIX + ';k++){float i=float(k)*' + (OCC_N / OCC_PIX).toFixed(1) + '+1.0;\n'
    + 'vec3 d=occDirP(i);float c=dot(n,d);if(c<=0.0)continue;'
    + 'float L=c*texture2D(occLum,vec2((i+0.5)/' + OCC_N + '.0,0.5)).r;w+=L;'
    + 'a+=L*clamp(1.0+4.0*dot(d,g),0.0,1.0)*occFloorHit(p,d);}return (w>1e-6?a/w:1.0)*occUnder(p,g);}\n'
    + 'float occFloorRay(vec3 p,vec3 d,vec3 g){if(p.y<occFy)return 0.0;return clamp(1.0+4.0*dot(d,g),0.0,1.0)*occFloorHit(p,d)*occUnder(p,g);}\n';
  function occCompile(sh) {
    sh.uniforms.envOccOn = occUni;
    sh.uniforms.carEnvTint = envTintU;
    sh.uniforms.wheelFill = wheelFillU;
    sh.uniforms.carDiffuse = carDiffuseU;
    sh.uniforms.carInside = carInsideU;
    sh.uniforms.camCabin = cabinU;
    sharpEnv(sh, 'vOccW');
    ringSpecPatch(sh, 'vOccW', '( gl_FrontFacing ? vEnvOcc.x : vEnvOcc.y )');
    if (!sh.fragmentShader.startsWith('#define NO_RECT_SPEC')) sh.fragmentShader = '#define NO_RECT_SPEC\n#define RECT_SHEEN ' + RECT_SHEEN.toFixed(3) + '\n#define WHEEL_SHADOW_LIFT ' + WHEEL_SHADOW_LIFT.toFixed(3) + '\n#define WHEEL_FILL_SPEC ' + WHEEL_FILL_SPEC.toFixed(3) + '\n' + sh.fragmentShader;
    sh.uniforms.carSpec = carSpecU;
    Object.assign(sh.uniforms, occPixU);
    sh.vertexShader = sh.vertexShader.replace('#include <common>', '#include <common>\nattribute vec2 envOcc;\nvarying vec2 vEnvOcc;\nvarying vec3 vOccW;\nvarying vec3 vOccN;').replace('#include <begin_vertex>', '#include <begin_vertex>\nvEnvOcc = envOcc;\nvOccW = ( modelMatrix * vec4( transformed, 1.0 ) ).xyz;\nvOccN = mat3( modelMatrix ) * objectNormal;');
    sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>\nvarying vec2 vEnvOcc;\nvarying vec3 vOccN;\nuniform float envOccOn;\nuniform vec3 carEnvTint;\nuniform vec3 wheelFill;\nuniform float carDiffuse;\nuniform float carInside;\nuniform float carSpec;\nuniform float camCabin;\n' + occPixGLSL)
      .replace('#include <lights_fragment_maps>', '#include <lights_fragment_maps>\n#if defined( RE_IndirectDiffuse )\niblIrradiance *= carEnvTint * carDiffuse;\n#ifdef INSIDE_PART\nfloat insideK = mix( carInside, 1.0, smoothstep( INSIDE_LO, INSIDE_HI, vEnvOcc.x ) );\niblIrradiance *= insideK;\nirradiance *= insideK;\n#endif\n#endif\n#if defined( USE_ENVMAP ) && defined( RE_IndirectSpecular )\nradiance *= carEnvTint;\n#ifdef USE_CLEARCOAT\nclearcoatRadiance *= carEnvTint;\n#endif\n#endif\n{\nbool eoFront = gl_FrontFacing;\nfloat eoSelf = pow( clamp( eoFront ? vEnvOcc.x : vEnvOcc.y, 0.001, 1.0 ), 0.75 );\nvec3 eoG = normalize( vOccN ) * ( eoFront ? 1.0 : -1.0 );\nfloat eoP = occFloorPix( vOccW, inverseTransformDirection( normal, viewMatrix ), eoG );\nif ( !( eoP >= 0.0 && eoP <= 1.0 ) ) eoP = 1.0;\n#ifndef CAR_PAINT\neoP = mix( eoP, 1.0, inWheel( vOccW ) );\n#endif\nfloat eo = mix(1.0, pow( max( eoSelf * eoP, 1e-4 ), 1.0 - camCabin ), envOccOn);\nvec3 eoAlb = clamp( diffuseColor.rgb, 0.0, 1.0 );\nvec3 eoA = 2.0404 * eoAlb - 0.3324, eoB = -4.7951 * eoAlb + 0.6417, eoC = 2.7552 * eoAlb + 0.6903;\nvec3 eoD = max( vec3( eo ), ( ( eo * eoA + eoB ) * eo + eoC ) * eo );\n#if defined( RE_IndirectDiffuse )\nirradiance *= eoD;\niblIrradiance *= eoD;\n#endif\n#if defined( RE_IndirectSpecular )\n{\nvec3 eoN = inverseTransformDirection( normal, viewMatrix );\nvec3 eoR = reflect( normalize( vOccW - cameraPosition ), eoN );\nfloat eoS = mix( 1.0, eoSelf, envOccOn );\nradiance *= eoS * mix( carSpec, 1.0, smoothstep( 0.15, 0.45, roughnessFactor ) );\nclearcoatRadiance *= eoS * carSpec;\n}\n#endif\n}\n#ifndef CAR_PAINT\n{\nfloat wfIn = inWheelRim( vOccW );\n#if defined( RE_IndirectDiffuse )\niblIrradiance += wheelFill * wfIn;\n#endif\n#if defined( RE_IndirectSpecular )\nradiance += wheelFill * ( WHEEL_FILL_SPEC * wfIn );\n#endif\n}\n#endif');
  }
  const floorVisU = { floorVisMap: { value: occFloorRT.texture }, panelVisMap: { value: panelVisRT.texture }, floorVisSpan: occFloorMat.uniforms.fspan, floorVisOc: occDU.oc, carC: { value: new T.Vector3() }, carH: { value: new T.Vector3() } };
  function floorVisPatch(m) {
    if (!m || m.userData.floorVis) return;
    m.userData.floorVis = true;
    m.defines = { ...(m.defines || {}), FLOOR_VIS: '' };
    const prev = m.onBeforeCompile, prevKey = m.customProgramCacheKey;
    m.onBeforeCompile = (sh, r) => {
      if (prev) prev.call(m, sh, r);
      Object.assign(sh.uniforms, floorVisU, { floorVisOn: occUni });
      sh.vertexShader = sh.vertexShader.replace('#include <common>', '#include <common>\nvarying vec3 vFloorW;').replace('#include <worldpos_vertex>', '#include <worldpos_vertex>\nvFloorW = (modelMatrix * vec4(transformed, 1.0)).xyz;');
      sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>\nvarying vec3 vFloorW;uniform sampler2D floorVisMap, panelVisMap;uniform float floorVisSpan, floorVisOn;uniform vec3 floorVisOc, carC, carH;')
        .replace('#include <lights_fragment_begin>', 'vec2 fvUv = (vFloorW.xz - floorVisOc.xz) / floorVisSpan + 0.5;\nbool fvOut = fvUv.x < 0.0 || fvUv.y < 0.0 || fvUv.x > 1.0 || fvUv.y > 1.0;\nfloat fvOn = floorVisOn * smoothstep( 0.9, 0.99, inverseTransformDirection( normal, viewMatrix ).y ) * smoothstep( 0.0, 0.2, min( min( fvUv.x, fvUv.y ), min( 1.0 - fvUv.x, 1.0 - fvUv.y ) ) );\nfloat floorVis = mix(1.0, fvOut ? 1.0 : texture2D( floorVisMap, fvUv ).r, fvOn);\nfloat panelVis = mix(1.0, fvOut ? 1.0 : texture2D( panelVisMap, fvUv ).r, fvOn);\n#include <lights_fragment_begin>')
        .replace('#include <lights_fragment_maps>', m.userData.floorVisOwn ? '#include <lights_fragment_maps>' : '#include <lights_fragment_maps>\n#if defined( RE_IndirectDiffuse )\nirradiance *= floorVis;\niblIrradiance *= floorVis;\n#endif');
    };
    m.customProgramCacheKey = () => (prevKey ? prevKey.call(m) : '') + 'floorVis';
    m.needsUpdate = true;
  }
  function occPatch(m) {
    if (!m || !m.isMeshStandardMaterial || m.userData.occ) return;
    m.userData.occ = true;
    const prev = m.onBeforeCompile;
    m.onBeforeCompile = (sh, r) => { occCompile(sh, r); if (prev) prev.call(m, sh, r); };
    m.needsUpdate = true;
  }
  function occPrep() {
    occModel = null; occDepthFor = null;
    const seen = new Set();
    for (const m of meshes) {
      if (seen.has(m.geometry)) m.geometry = m.geometry.clone();
      seen.add(m.geometry);
      if (!m.geometry.attributes.normal) m.geometry.computeVertexNormals();
      m.geometry.setAttribute('envOcc', new T.BufferAttribute(new Float32Array(m.geometry.attributes.position.count * 2).fill(1), 2));
      occPatch(m.material); occPatch(m.userData.orig);
    }
    occPatch(bodyMat);
  }
  const occCutSpare = [];
  function occCutMat(m) {
    if (m.userData.occCut) return m.userData.occCut;
    const mat = occCutSpare.pop() || new T.ShaderMaterial({
      uniforms: { oc: occDU.oc, orad: occDU.orad, od: occDU.od, map: { value: null } }, side: T.DoubleSide, vertexShader: occDepthVS,
      fragmentShader: '#include <packing>\nuniform sampler2D map;varying vec2 vU;void main(){if(texture2D(map,vU).a<0.5)discard;gl_FragColor=packDepthToRGBA(gl_FragCoord.z);}'
    });
    mat.uniforms.map.value = m.userData.orig.map;
    return (m.userData.occCut = mat);
  }
  let occGatherMat = null;
  function occGather() {
    return occGatherMat || (occGatherMat = new T.ShaderMaterial({
      uniforms: { oc: occDU.oc, orad: occDU.orad, atl: { value: null }, lum: { value: occLumRT.texture }, fy: occFloorMat.uniforms.fy, fspan: occFloorMat.uniforms.fspan, base: { value: 0 }, osz: { value: new T.Vector2(OCC_W, 1) } },
      depthTest: false, depthWrite: false, vertexShader: occGatherVS, fragmentShader: 'varying vec2 vO;void main(){gl_FragColor=vec4(vO,0.0,1.0);}'
    }));
  }
  function bakeOcclusion() {
    if (!model || !garageSet.group || !meshes.length) return;
    const keepRT = renderer.getRenderTarget(), keepAuto = renderer.autoClear, keepShadow = renderer.shadowMap.autoUpdate, keepBg = scene.background;
    const keepClear = renderer.getClearColor(new T.Color()), keepAlpha = renderer.getClearAlpha();
    renderer.shadowMap.autoUpdate = false;
    scene.background = null;
    model.updateMatrixWorld(true);
    const solid = meshes.filter(m => m.visible && !m.userData.glass);
    if (occDepthFor !== model) {
      const box = new T.Box3();
      for (const m of solid) box.expandByObject(m);
      box.getCenter(occDU.oc.value);
      box.getCenter(floorVisU.carC.value); box.getSize(floorVisU.carH.value).multiplyScalar(0.5);
      occDU.orad.value = box.getSize(new T.Vector3()).length() / 2 * 1.02 || 1;
      if (!occAtlas) occAtlas = RT(OCC_COLS * OCC_TILE, OCC_N / OCC_COLS * OCC_TILE, { minFilter: T.NearestFilter, magFilter: T.NearestFilter });
      const keepSet = new Set(solid), hidden = [];
      scene.traverse(o => { if ((o.isMesh || o.isPoints || o.isLine || o.isSprite) && o.visible && !keepSet.has(o)) { o.visible = false; hidden.push(o); } });
      const keep = solid.map(m => [m, m.material, m.frustumCulled]);
      for (const m of solid) {
        m.frustumCulled = false;
        m.material = m.userData.depthMat && m.userData.orig && m.userData.orig.map ? occCutMat(m) : occDepthMat;
      }
      occAtlas.viewport.set(0, 0, occAtlas.width, occAtlas.height);
      occAtlas.scissorTest = false;
      renderer.setRenderTarget(occAtlas);
      renderer.setClearColor(0xffffff, 1);
      renderer.autoClear = false;
      renderer.clear();
      occAtlas.scissorTest = true;
      for (let i = 0; i < OCC_N; i++) {
        const y = 1 - (i + 0.5) / OCC_N * 2, r = Math.sqrt(Math.max(0, 1 - y * y)), a = i * 2.399963229728653;
        occDU.od.value.set(Math.cos(a) * r, y, Math.sin(a) * r);
        const x0 = (i % OCC_COLS) * OCC_TILE, y0 = Math.floor(i / OCC_COLS) * OCC_TILE;
        occAtlas.viewport.set(x0, y0, OCC_TILE, OCC_TILE);
        occAtlas.scissor.set(x0, y0, OCC_TILE, OCC_TILE);
        renderer.setRenderTarget(occAtlas);
        renderer.render(scene, quadCam);
      }
      occAtlas.scissorTest = false;
      occAtlas.viewport.set(0, 0, occAtlas.width, occAtlas.height);
      for (const [m, mat, fc] of keep) { m.material = mat; m.frustumCulled = fc; }
      for (const o of hidden) o.visible = true;
      occDepthFor = model;
    }
    renderer.autoClear = true;
    renderer.setRenderTarget(occLumRT);
    renderer.render(occLumScene, quadCam);
    const fu = occFloorMat.uniforms;
    fu.atl.value = occAtlas.texture;
    fu.fy.value = floorY();
    fu.fspan.value = occDU.orad.value * 4;
    renderer.setRenderTarget(occFloorRT);
    renderer.render(occFloorScene, quadCam);
    for (let i = 0; i < 3; i++) {
      bloomBlurMat.uniforms.src.value = occFloorRT.texture; bloomBlurMat.uniforms.dir.value.set(1.5 / OCC_FLOOR, 0);
      quadPass(bloomBlurMat, occFloorTmp);
      bloomBlurMat.uniforms.src.value = occFloorTmp.texture; bloomBlurMat.uniforms.dir.value.set(0, 1.5 / OCC_FLOOR);
      quadPass(bloomBlurMat, occFloorRT);
    }
    bakePanelVis(meshes.filter(m => m.visible));
    occPixU.occPf.value = garageSet.panels && panelVisKey ? PANEL_SHARE : 0;
    let total = 0;
    const bake = new T.Scene(), parts = [], gather = occGather();
    gather.uniforms.atl.value = occAtlas.texture;
    for (const m of meshes.filter(m => m.visible)) {
      const g = m.geometry, n = g.attributes.position.count;
      if (!g.attributes.vid || g.attributes.vid.count !== n) { const v = new Float32Array(n); for (let i = 0; i < n; i++) v[i] = i; g.setAttribute('vid', new T.BufferAttribute(v, 1)); }
      const pts = new T.Points(g, gather), from = total;
      pts.matrixAutoUpdate = false;
      pts.matrix.copy(m.matrixWorld);
      pts.frustumCulled = false;
      pts.onBeforeRender = () => { gather.uniforms.base.value = from; gather.uniformsNeedUpdate = true; };
      bake.add(pts);
      parts.push([m, total, n]);
      total += n;
    }
    const h = Math.max(1, Math.ceil(total / OCC_W));
    gather.uniforms.osz.value.set(OCC_W, h);
    const out = RT(OCC_W, h, { minFilter: T.NearestFilter, magFilter: T.NearestFilter, depthBuffer: false });
    renderer.setRenderTarget(out);
    renderer.setClearColor(0xffffff, 1);
    renderer.clear();
    renderer.render(bake, quadCam);
    const px = new Uint8Array(OCC_W * h * 4), car = model, seq = ++occSeq;
    let read;
    try { read = renderer.readRenderTargetPixelsAsync(out, 0, 0, OCC_W, h, px); } catch (e) { read = Promise.reject(e); }
    renderer.setRenderTarget(keepRT);
    renderer.setClearColor(keepClear, keepAlpha);
    renderer.autoClear = keepAuto;
    renderer.shadowMap.autoUpdate = keepShadow;
    scene.background = keepBg;
    occBusy = true;
    read.then(() => {
      if (seq !== occSeq || model !== car) return;
      for (const [m, base, n] of parts) {
        const at = m.geometry.attributes.envOcc;
        if (at) { for (let i = 0; i < n; i++) { at.array[i * 2] = px[(base + i) * 4] / 255; at.array[i * 2 + 1] = px[(base + i) * 4 + 1] / 255; } at.needsUpdate = true; m.userData.inside = mostlyEnclosed(at); if (m.userData.wheelPart) for (let i = 0; i < at.array.length; i++) at.array[i] = 1 - (1 - at.array[i]) * 0.85; }
      }
      occModel = car;
      if (meshes.some(m => m.userData.layer && m.userData.inside)) markLayers(meshes.filter(m => m.userData.body));
      markInside();
    }, () => { }).finally(() => {
      out.dispose();
      if (seq !== occSeq) return;
      occBusy = false;
      render();
    });
  }
  function placeFloor() {
    floor.position.set(carCenter.x, floorY() + (garageSet.group ? 0.003 : -0.001), carCenter.z);
    floor.scale.set(radius * 20, radius * 20, 1);
    floorUni.size.value = radius;
  }
  let setMirrorList = [], carMirrorList = [];
  const MIRROR_LIFT = 0.0003, FLAT_GLASS = { flat: 0.98, depth: 0.004 }, CURVED_GLASS = { flat: 0.9, depth: 0.04 }, MIRROR_AREA = [0.002, 0.12], MIRROR_WIDE = [0.35, 0.5], MIRROR_LAYERS = 12, MIRROR_ROOF = 0.35, MIRROR_SIDE = 0.22, MIRROR_CLEAR = 0.3, MIRROR_PAIR = 0.06, MIRROR_SPREAD = 0.25, MIRROR_SHAPE = 1.8, MIRROR_MIN_TRIS = 2, MIRROR_PROUD = 0.15, MIRROR_AHEAD = 1, MIRROR_HOUSING = 0.07, MIRROR_COVER = 0.03, MIRROR_SEAM = 0.003, MIRROR_TWIN = 0.15, MIRROR_PIECES = 5, MIRROR_PAIR_ALONG = 0.25, MIRROR_PAIR_UP = 0.08, MIRROR_PAIR_AREA = 0.75, MIRROR_BELOW = 0.2, MIRROR_NARROW = 0.035, MIRROR_TYRE = 0.35, MIRROR_WHEEL = 1, MIRROR_THIN = 0.04, MIRROR_TYRE_SIZE = [0.4, 1], MIRROR_TALL = 1.6, MIRROR_BEND = 0.978, MIRROR_BACK = 0.15, MIRROR_ABOVE = 0.6, MIRROR_SPILL = 3, MIRROR_FILL = 0.7, MIRROR_MAIN = 0.2, MIRROR_MOSTLY = 0.8, MIRROR_SCRAP = 0.05, MIRROR_PANE_GAP = 0.35, MIRROR_PANE_ROW = 0.5, MIRROR_PANE_AREA = 0.15, MIRROR_PANE_FILL = 0.6, MIRROR_CHUNKY = 0.08;
  function mirrorCluster(tris) {
    const cell = 0.04, key = (x, y, z) => x + ',' + y + ',' + z, cells = new Map(), e1 = new T.Vector3(), e2 = new T.Vector3();
    for (const t of tris) {
      const c = t[0].clone().add(t[1]).add(t[2]).divideScalar(3), k = [Math.floor(c.x / cell), Math.floor(c.y / cell), Math.floor(c.z / cell)];
      const id = key(...k);
      if (!cells.has(id)) cells.set(id, { k, tris: [], area: 0 });
      const b = cells.get(id);
      b.tris.push(t);
      b.area += e1.subVectors(t[1], t[0]).cross(e2.subVectors(t[2], t[0])).length() / 2;
    }
    const seen = new Set(), groups = [];
    for (const [id, start] of cells) {
      if (seen.has(id)) continue;
      const group = { tris: [], area: 0 }, todo = [start];
      seen.add(id);
      while (todo.length) {
        const b = todo.pop();
        group.tris.push(...b.tris); group.area += b.area;
        for (let dx = -1; dx <= 1; dx++) for (let dy = -1; dy <= 1; dy++) for (let dz = -1; dz <= 1; dz++) {
          const nid = key(b.k[0] + dx, b.k[1] + dy, b.k[2] + dz);
          if (!seen.has(nid) && cells.has(nid)) { seen.add(nid); todo.push(cells.get(nid)); }
        }
      }
      groups.push(group);
    }
    return groups.sort((a, b) => b.area - a.area).map(g => g.tris);
  }
  function mirrorNormal(tris, rear) {
    const nrm = new T.Vector3(), e1 = new T.Vector3(), e2 = new T.Vector3();
    for (const t of tris) { e1.subVectors(t[1], t[0]); e2.subVectors(t[2], t[0]); const f = e1.cross(e2); if (f.x * rear < 0) f.negate(); nrm.add(f); }
    return nrm.normalize();
  }
  function mirrorLayers(tris, rear, glass, normal) {
    const flatMin = glass.flat, depth = glass.depth;
    const nrm = normal || mirrorNormal(tris, rear), e1 = new T.Vector3(), e2 = new T.Vector3(), out = [];
    let left = tris.filter(t => { e1.subVectors(t[1], t[0]); e2.subVectors(t[2], t[0]); const f = e1.cross(e2); const l = f.length(); return l > 0 && Math.abs(f.dot(nrm)) / l >= flatMin; });
    const depthOf = t => (t[0].dot(nrm) + t[1].dot(nrm) + t[2].dot(nrm)) / 3, areaOf = t => e1.subVectors(t[1], t[0]).cross(e2.subVectors(t[2], t[0])).length() / 2;
    while (left.length && out.length < MIRROR_LAYERS) {
      let layer = 0, most = -1;
      for (const t of left) { const at = depthOf(t); let sum = 0; for (const u of left) if (Math.abs(depthOf(u) - at) <= depth / 2) sum += areaOf(u); if (sum > most) { most = sum; layer = at; } }
      out.push(left.filter(t => Math.abs(depthOf(t) - layer) <= depth / 2));
      left = left.filter(t => Math.abs(depthOf(t) - layer) > depth / 2);
    }
    return out;
  }
  function mirrorIslands(tris) {
    const up = new Map(), key = v => Math.round(v.x * 1e4) + ',' + Math.round(v.y * 1e4) + ',' + Math.round(v.z * 1e4);
    const find = k => { while (up.get(k) !== k) { up.set(k, up.get(up.get(k))); k = up.get(k); } return k; };
    for (const t of tris) { const ks = t.map(key); for (const k of ks) if (!up.has(k)) up.set(k, k); up.set(find(ks[1]), find(ks[0])); up.set(find(ks[2]), find(ks[0])); }
    const groups = new Map();
    for (const t of tris) { const r = find(key(t[0])); if (!groups.has(r)) groups.set(r, []); groups.get(r).push(t); }
    return [...groups.values()];
  }
  function mirrorCovering(tris, at, n) {
    const p = new T.Vector3(), tri = new T.Triangle(), hit = new T.Vector3();
    const islands = mirrorIslands(tris), plane = new T.Plane();
    const lift = g => { let best = -Infinity; for (const t of g) { tri.set(t[0], t[1], t[2]); tri.getPlane(plane).projectPoint(at, p); const d = hit.subVectors(p, at).dot(n); if (tri.containsPoint(p) && Math.abs(d) <= CURVED_GLASS.depth) best = Math.max(best, d); } return best; };
    const covers = g => lift(g) > -Infinity;
    const boxOf = g => { const b = new T.Box3(); g.forEach(t => t.forEach(v => b.expandByPoint(v))); return b; };
    const ring = g => !covers(g) && boxOf(g).expandByScalar(MIRROR_SEAM).containsPoint(at);
    const start = islands.filter(covers).reduce((best, g) => !best || lift(g) > lift(best) ? g : best, null);
    if (!start) return null;
    const kept = [start], left = islands.filter(g => g !== start && !ring(g));
    const touches = g => g.some(t => t.some(v => kept.some(k => k.some(u => u.some(w => w.distanceToSquared(v) <= MIRROR_SEAM * MIRROR_SEAM)))));
    for (let grew = true; grew;) {
      grew = false;
      for (let i = left.length - 1; i >= 0; i--) if (touches(left[i])) { kept.push(left[i]); left.splice(i, 1); grew = true; }
    }
    return kept.flat();
  }
  function mirrorFill(tris, n) {
    const across = new T.Vector3(0, 1, 0).cross(n).normalize(), upward = n.clone().cross(across).normalize();
    let a0 = Infinity, a1 = -Infinity, u0 = Infinity, u1 = -Infinity, area = 0;
    for (const t of tris) {
      area += new T.Triangle(t[0], t[1], t[2]).getArea();
      for (const v of t) { const a = v.dot(across), u = v.dot(upward); a0 = Math.min(a0, a); a1 = Math.max(a1, a); u0 = Math.min(u0, u); u1 = Math.max(u1, u); }
    }
    return area / Math.max(1e-9, (a1 - a0) * (u1 - u0));
  }
  function mirrorSmooth(start, pool, rear) {
    const toward = mirrorNormal(start, rear);
    const key = v => Math.round(v.x * 1e4) + ',' + Math.round(v.y * 1e4) + ',' + Math.round(v.z * 1e4);
    const faceOf = t => new T.Vector3().subVectors(t[1], t[0]).cross(new T.Vector3().subVectors(t[2], t[0])).normalize();
    const byEdge = new Map(), edges = t => { const k = t.map(key); return [k[0] < k[1] ? k[0] + '/' + k[1] : k[1] + '/' + k[0], k[1] < k[2] ? k[1] + '/' + k[2] : k[2] + '/' + k[1], k[0] < k[2] ? k[0] + '/' + k[2] : k[2] + '/' + k[0]]; };
    for (const t of pool) for (const e of edges(t)) { if (!byEdge.has(e)) byEdge.set(e, []); byEdge.get(e).push(t); }
    const id = t => t.map(key).sort().join('|'), kept = new Map(), todo = [];
    for (const t of start) if (!kept.has(id(t))) { kept.set(id(t), t); todo.push([t, faceOf(t)]); }
    while (todo.length) {
      const [t, f] = todo.pop();
      for (const e of edges(t)) for (const u of byEdge.get(e) || []) {
        if (kept.has(id(u))) continue;
        const g = faceOf(u);
        if (g.dot(f) < MIRROR_BEND || g.dot(toward) < CURVED_GLASS.flat) continue;
        kept.set(id(u), u); todo.push([u, g]);
      }
    }
    return [...kept.values()];
  }
  function mirrorCandidates(root, tris, rear, widest, accept, glass) {
    const out = [];
    for (const group of mirrorCluster(tris)) for (const layer of mirrorLayers(group, rear, glass)) for (const part of mirrorCluster(layer)) {
      let e = mirrorFrom(root, part, rear, widest, accept);
      if (!e) {
        const areaOf = g => g.reduce((sum, t) => sum + new T.Triangle(t[0], t[1], t[2]).getArea(), 0);
        const pieces = mirrorIslands(part).filter(g => g.length >= MIRROR_MIN_TRIS).sort((a, b) => areaOf(b) - areaOf(a));
        if (pieces.length > 1) for (const piece of pieces.slice(0, MIRROR_PIECES)) if ((e = mirrorFrom(root, piece, rear, widest, accept))) break;
      }
      if (e) out.push(e);
    }
    return out;
  }
  function mirrorFrom(root, kept, rear, widest, accept) {
    const seen = new Set();
    kept = kept.filter(t => { const k = t.map(v => Math.round(v.x * 1e4) + ',' + Math.round(v.y * 1e4) + ',' + Math.round(v.z * 1e4)).sort().join('|'); return !seen.has(k) && seen.add(k); });
    const areaOf = g => g.reduce((sum, t) => sum + new T.Triangle(t[0], t[1], t[2]).getArea(), 0), total = areaOf(kept);
    const pieces = mirrorIslands(kept).map(g => ({ g, area: areaOf(g) })), big = pieces.filter(q => q.area >= total * MIRROR_MAIN);
    if (big.reduce((sum, q) => sum + q.area, 0) >= total * MIRROR_MOSTLY) kept = pieces.filter(q => q.area >= total * MIRROR_SCRAP).flatMap(q => q.g);
    const toLocal = root.matrixWorld.clone().invert(), nrm = mirrorNormal(kept, rear), mid = new T.Vector3(), e1 = new T.Vector3(), e2 = new T.Vector3();
    let area = 0;
    const pos = [];
    for (const t of kept) {
      e1.subVectors(t[1], t[0]); e2.subVectors(t[2], t[0]);
      const a = e1.cross(e2).length() / 2;
      area += a;
      mid.addScaledVector(t[0].clone().add(t[1]).add(t[2]), a / 3);
      for (const v of t) { const p = v.clone().addScaledVector(nrm, MIRROR_LIFT).applyMatrix4(toLocal); pos.push(p.x, p.y, p.z); }
    }
    if (kept.length < MIRROR_MIN_TRIS || area < MIRROR_AREA[0] || area > MIRROR_AREA[1]) return null;
    const span = new T.Box3();
    for (const t of kept) for (const v of t) span.expandByPoint(v);
    const spanSize = span.getSize(new T.Vector3());
    if (Math.max(spanSize.x, spanSize.y, spanSize.z) > widest) return null;
    const across = new T.Vector3(0, 1, 0).cross(nrm).normalize(), upward = nrm.clone().cross(across).normalize();
    let a0 = Infinity, a1 = -Infinity, u0 = Infinity, u1 = -Infinity;
    for (const t of kept) for (const v of t) { const a = v.dot(across), u = v.dot(upward); a0 = Math.min(a0, a); a1 = Math.max(a1, a); u0 = Math.min(u0, u); u1 = Math.max(u1, u); }
    if (Math.min(a1 - a0, u1 - u0) < MIRROR_NARROW) return null;
    if (u1 - u0 > (a1 - a0) * MIRROR_TALL) return null;
    const points = kept.flat();
    let longest = 0;
    for (let i = 0; i < points.length; i++) for (let j = i + 1; j < points.length; j++) longest = Math.max(longest, points[i].distanceToSquared(points[j]));
    if (area / Math.sqrt(longest) < MIRROR_THIN) return null;
    mid.divideScalar(area);
    if (accept && !accept(mid, nrm)) return null;
    let gap = 0;
    for (const t of kept) for (const v of t) gap = Math.max(gap, Math.abs(e1.subVectors(v, mid).dot(nrm)));
    const at = mid.clone();
    mid.addScaledVector(nrm, MIRROR_LIFT).applyMatrix4(toLocal);
    const localN = nrm.clone().transformDirection(toLocal);
    const geo = new T.BufferGeometry();
    geo.setAttribute('position', new T.Float32BufferAttribute(pos, 3));
    geo.setAttribute('uv', new T.Float32BufferAttribute(new Float32Array(pos.length / 3 * 2), 2));
    geo.computeVertexNormals();
    const mesh = new T.Mesh(geo, carMirrorMat());
    mesh.castShadow = false; mesh.receiveShadow = false; mesh.userData.carMirror = true;
    return { at, n: nrm.clone(), area, tris: kept, mesh, mat: mesh.material, normal: localN.toArray(), point: mid.toArray(), local: true, clip: true, clipGap: gap + MIRROR_LIFT * 2 + 0.002, blur: 0, scale: 0.5, minPx: 10, gain: { value: 1 }, src: { kept, rear, widest } };
  }
  function findCarMirrors(root) {
    root.updateMatrixWorld(true);
    const toLocal = root.matrixWorld.clone().invert();
    let found;
    if (baked && Array.isArray(baked.mirrors)) {
      found = [];
      for (const b of baked.mirrors) {
        const p = b.tris, kept = [];
        for (let i = 0; i + 8 < p.length; i += 9) kept.push([0, 3, 6].map(j => new T.Vector3(p[i + j], p[i + j + 1], p[i + j + 2]).applyMatrix4(root.matrixWorld)));
        const e = mirrorFrom(root, kept, b.rear, b.widest, null);
        if (e) { root.add(e.mesh); found.push(e); }
      }
    } else found = detectCarMirrors(root);
    facts.mirrors = found.map(e => ({ rear: e.src.rear, widest: e.src.widest, tris: e.src.kept.flat().flatMap(v => v.clone().applyMatrix4(toLocal).toArray().map(x => Math.round(x * 1e5) / 1e5)) }));
    return found;
  }
  function detectCarMirrors(root) {
    root.updateMatrixWorld(true);
    const box = new T.Box3().setFromObject(root), size = box.getSize(new T.Vector3()), mid = box.getCenter(new T.Vector3());
    const a = new T.Vector3(), b = new T.Vector3(), c = new T.Vector3(), e1 = new T.Vector3(), e2 = new T.Vector3(), probe = new T.Vector3();
    const tris = (m, keep) => {
      const out = [], g = m.geometry, p = g.attributes.position, idx = g.index, n = (idx ? idx.count : p.count) / 3, flip = m.matrixWorld.determinant() < 0;
      for (let t = 0; t < n; t++) {
        a.fromBufferAttribute(p, idx ? idx.getX(t * 3) : t * 3).applyMatrix4(m.matrixWorld);
        b.fromBufferAttribute(p, idx ? idx.getX(t * 3 + 1) : t * 3 + 1).applyMatrix4(m.matrixWorld);
        c.fromBufferAttribute(p, idx ? idx.getX(t * 3 + 2) : t * 3 + 2).applyMatrix4(m.matrixWorld);
        if (!keep || keep((a.x + b.x + c.x) / 3, (a.y + b.y + c.y) / 3, (a.z + b.z + c.z) / 3)) out.push(flip ? [a.clone(), c.clone(), b.clone()] : [a.clone(), b.clone(), c.clone()]);
      }
      return out;
    };
    const backward = (t, min) => { e1.subVectors(t[1], t[0]); e2.subVectors(t[2], t[0]); const f = e1.cross(e2), l = f.length(); return l > 0 && -f.x / l > min; };
    const shell = meshes.filter(m => m.visible), ray = new T.Raycaster(), from = new T.Vector3();
    const opaque = shell.filter(m => !m.userData.glass);
    const hits = (at, dir, far, within = shell) => { ray.set(at, dir); ray.far = far; return ray.intersectObjects(within, false).length > 0; };
    const clear = (at, n) => !hits(from.copy(at).addScaledVector(n, 0.01), n, MIRROR_CLEAR, opaque);
    const outward = new T.Vector3(), ahead = new T.Vector3(1, 0, 0), skyward = new T.Vector3(0, 1, 0);
    const outside = (at, n) => {
      if (!clear(at, n) || hits(from.copy(at).addScaledVector(n, MIRROR_BACK), skyward, MIRROR_ABOVE)) return false;
      const side = Math.sign(at.z - mid.z);
      ray.set(from.set(at.x, at.y, mid.z + side * size.z), outward.set(0, 0, -side)); ray.far = size.z * 1.5;
      const h = ray.intersectObjects(shell, false)[0];
      return !!h && Math.abs(h.point.z - at.z) <= MIRROR_PROUD;
    };
    const behindGlass = at => {
      ray.set(from.copy(at), ahead); ray.far = MIRROR_AHEAD;
      const all = ray.intersectObjects(shell, false), pane = x => !!x && (x.object.userData.glass || x.object.userData.body);
      return pane(all[0]) || pane(all.find(x => x.distance > MIRROR_HOUSING));
    };
    const near = (x, y, z) => { const up = (y - box.min.y) / size.y; return up >= 0.45 && up <= 0.85 && Math.abs(z - mid.z) / (size.z / 2) >= MIRROR_SIDE && !onWheel(x, y, z); };
    const round = new Map(), part = new T.Box3(), partSize = new T.Vector3();
    for (const m of meshes) {
      part.setFromObject(m); part.getSize(partSize);
      const s3 = [partSize.x, partSize.y, partSize.z].sort((x, y) => x - y);
      if (s3[2] > 0 && Math.abs(s3[1] - s3[2]) / s3[2] <= 0.08 && s3[0] <= s3[2] * 0.8) round.set(m.userData.gltfMat, (round.get(m.userData.gltfMat) || 0) + 1);
    }
    const tyre = m => { part.setFromObject(m); part.getSize(partSize); const d = Math.max(partSize.x, partSize.y); return d >= MIRROR_TYRE_SIZE[0] && d <= MIRROR_TYRE_SIZE[1] && Math.abs(partSize.x - partSize.y) <= d * 0.12 && partSize.z <= d * 0.8; };
    const wheel = m => (round.get(m.userData.gltfMat) || 0) >= 4 || tyre(m);
    const wheelZones = meshes.filter(m => !m.userData.body && wheelMats.includes(m.userData.gltfMat)).map(m => new T.Box3().setFromObject(m)).filter(b => { const s3 = b.getSize(new T.Vector3()); return Math.max(s3.x, s3.y, s3.z) <= MIRROR_WHEEL; }).map(b => { const s3 = b.getSize(new T.Vector3()); return b.expandByScalar(Math.max(s3.x, s3.y, s3.z) * MIRROR_TYRE); });
    const onWheel = (x, y, z) => wheelZones.some(b => b.containsPoint(probe.set(x, y, z)));
    const solid = meshes.filter(m => m.visible && !m.userData.glass && !wheel(m)).map(m => tris(m, near)).flat();
    const found = [];
    let pair = null;
    const sides = [[], []];
    for (const t of solid) {
      const x = (t[0].x + t[1].x + t[2].x) / 3, z = (t[0].z + t[1].z + t[2].z) / 3, along = (box.max.x - x) / size.x;
      if (along >= 0.2 && along <= 0.55 && backward(t, 0.8)) sides[z > mid.z ? 0 : 1].push(t);
    }
    const left = mirrorCandidates(root, sides[0], -1, MIRROR_WIDE[0], outside, CURVED_GLASS), right = mirrorCandidates(root, sides[1], -1, MIRROR_WIDE[0], outside, CURVED_GLASS);
    const twin = new T.Vector3();
    const lookAcross = (from, into, list) => {
      for (const e of from) {
        twin.set(e.at.x, e.at.y, 2 * mid.z - e.at.z);
        if (list.some(o => o.at.distanceTo(twin) <= MIRROR_PAIR)) continue;
        list.push(...mirrorCandidates(root, into.filter(t => t[0].distanceTo(twin) <= MIRROR_TWIN), -1, MIRROR_WIDE[0], outside, CURVED_GLASS));
      }
    };
    lookAcross(left.slice(), sides[1], right);
    lookAcross(right.slice(), sides[0], left);
    const grow = (e, rear, widest, glass) => {
      const reach = new T.Box3().setFromCenterAndSize(e.at, new T.Vector3(widest * 2, widest * 2, widest * 2));
      const facing = (t, flat) => { e1.subVectors(t[1], t[0]); e2.subVectors(t[2], t[0]); const f = e1.cross(e2), l = f.length(); return l > 0 && Math.abs(f.dot(e.n)) / l >= flat && t.every(v => Math.abs(e1.subVectors(v, e.at).dot(e.n)) <= CURVED_GLASS.depth / 2); };
      const pool = meshes.filter(m => m.visible && !m.userData.glass).map(m => tris(m, (x, y, z) => reach.containsPoint(probe.set(x, y, z)))).flat();
      const plane = pool.filter(t => facing(t, glass.flat));
      const gapTo = g => Math.min(...g.map(t => Math.min(...t.map(v => v.distanceTo(e.at)))));
      const depthOf = g => g.reduce((sum, t) => sum + e1.subVectors(t[0], e.at).dot(e.n), 0) / g.length;
      const settle = (part, piece) => {
        const spread = mirrorSmooth(part, pool, rear), whole = mirrorFrom(root, spread, rear, widest, null);
        if (whole) return mirrorFill(whole.tris, whole.n) >= mirrorFill(piece.tris, piece.n) * MIRROR_FILL ? whole : piece;
        return spread.reduce((sum, t) => sum + new T.Triangle(t[0], t[1], t[2]).getArea(), 0) > piece.area * MIRROR_SPILL ? null : piece;
      };
      for (const normal of [null, e.n]) for (const layer of mirrorLayers(plane, rear, glass, normal).sort((a, b) => depthOf(b) - depthOf(a))) {
        const closest = mirrorCluster(layer).reduce((best, g) => !best || gapTo(g) < gapTo(best) ? g : best, null);
        if (!closest || gapTo(closest) > widest / 2) continue;
        const nearSet = new Set(closest), home = mirrorIslands(layer).filter(g => g.some(t => nearSet.has(t))).flat();
        const middle = g => new T.Box3().setFromPoints(g.flat()).getCenter(new T.Vector3());
        const seeds = [middle(home), e.at, ...mirrorIslands(home).sort((a, b) => b.length - a.length).slice(0, MIRROR_PIECES).map(middle)];
        for (const seed of seeds) {
          const glassPart = mirrorCovering(home, seed, e.n);
          const piece = glassPart && mirrorFrom(root, glassPart, rear, widest, null);
          if (piece) return settle(glassPart, piece);
        }
      }
      return settle(e.tris, e);
    };
    const triKey = t => t.map(v => Math.round(v.x * 1e4) + ',' + Math.round(v.y * 1e4) + ',' + Math.round(v.z * 1e4)).sort().join('|');
    const notTyre = e => {
      const reach = new T.Box3().setFromCenterAndSize(e.at, new T.Vector3(MIRROR_TYRE_SIZE[1] * 2, MIRROR_TYRE_SIZE[1] * 2, MIRROR_TYRE_SIZE[1] * 2));
      const mine = new Set(e.tris.map(triKey));
      const around = meshes.filter(m => m.visible).map(m => tris(m, (x, y, z) => reach.containsPoint(probe.set(x, y, z)))).flat();
      for (const g of mirrorIslands(around)) {
        if (!g.some(t => mine.has(triKey(t)))) continue;
        const b = new T.Box3(); g.forEach(t => t.forEach(v => b.expandByPoint(v)));
        const sz = b.getSize(new T.Vector3()), d = Math.max(sz.x, sz.y);
        if (d >= MIRROR_TYRE_SIZE[0] && d <= MIRROR_TYRE_SIZE[1] && Math.abs(sz.x - sz.y) <= d * 0.12 && sz.z <= d * 0.8) return false;
      }
      return true;
    };
    const keep = e => e && notTyre(e);
    const grownLeft = left.map(e => grow(e, -1, MIRROR_WIDE[0], FLAT_GLASS)).filter(keep), grownRight = right.map(e => grow(e, -1, MIRROR_WIDE[0], FLAT_GLASS)).filter(keep);
    for (const l of grownLeft) for (const r of grownRight) {
      const twins = Math.abs(l.at.z + r.at.z - 2 * mid.z) <= MIRROR_PAIR && Math.abs(l.at.x - r.at.x) <= MIRROR_PAIR_ALONG && Math.abs(l.at.y - r.at.y) <= MIRROR_PAIR_UP && Math.min(l.area, r.area) >= MIRROR_PAIR_AREA * Math.max(l.area, r.area);
      const reach = Math.abs(l.at.z - mid.z) + Math.abs(r.at.z - mid.z);
      if (twins && (!pair || reach > pair.reach + MIRROR_PAIR || (Math.abs(reach - pair.reach) <= MIRROR_PAIR && l.area + r.area > pair.area))) pair = { l, r, reach, area: l.area + r.area };
    }
    if (pair) found.push(pair.l, pair.r);
    const inside = (x, y, z) => {
      const along = (box.max.x - x) / size.x, up = (y - box.min.y) / size.y;
      return along >= 0.4 && along <= 0.6 && up >= 0.62 && up <= 0.85 && Math.abs(z - mid.z) / (size.z / 2) <= 0.45;
    };
    const facing = meshes.filter(m => m.visible && !m.userData.glass).map(m => tris(m, inside)).flat().filter(t => backward(t, 0.8));
    const downDir = new T.Vector3(0, -1, 0), upDir = new T.Vector3(0, 1, 0), sideDirs = [new T.Vector3(0, 0, 1), new T.Vector3(0, 0, -1)], spots = [[0, 0], [MIRROR_SPREAD, 0], [-MIRROR_SPREAD, 0], [0, MIRROR_SPREAD], [0, -MIRROR_SPREAD]];
    const inCabin = (at, n) => {
      if (!clear(at, n) || !behindGlass(at) || hits(from.copy(at).addScaledVector(n, 0.03), downDir, MIRROR_BELOW)) return false;
      const base = at.clone().addScaledVector(n, 0.03);
      return spots.every(([dx, dz]) => hits(from.set(base.x + dx, base.y, base.z + dz), upDir, MIRROR_ROOF)) && sideDirs.some(d => hits(base, d, size.z));
    };
    const wideEnough = e => { const g = e.mesh.geometry; g.computeBoundingBox(); const s = g.boundingBox.getSize(new T.Vector3()); return s.z >= MIRROR_SHAPE * s.y; };
    const rearView = mirrorCandidates(root, facing, -1, MIRROR_WIDE[1], inCabin, CURVED_GLASS).find(wideEnough);
    const withPanes = e => {
      const span = new T.Box3(); e.tris.forEach(t => t.forEach(v => span.expandByPoint(v)));
      const reach = span.clone().expandByScalar(MIRROR_PANE_GAP), mine = new Set(e.tris);
      const near = meshes.filter(m => m.visible && !m.userData.glass).map(m => tris(m, (x, y, z) => reach.containsPoint(probe.set(x, y, z)))).flat().filter(t => {
        e1.subVectors(t[1], t[0]); e2.subVectors(t[2], t[0]);
        const f = e1.cross(e2), l = f.length();
        const edge = Math.max(t[0].distanceToSquared(t[1]), t[1].distanceToSquared(t[2]), t[2].distanceToSquared(t[0]));
        return l > 0 && f.dot(e.n) / l >= CURVED_GLASS.flat && l / 2 >= edge * MIRROR_CHUNKY && Math.abs(e1.subVectors(t[0], e.at).dot(e.n)) <= CURVED_GLASS.depth;
      });
      const extra = [];
      for (const g of mirrorIslands(near)) {
        const box = new T.Box3(); g.forEach(t => t.forEach(v => box.expandByPoint(v)));
        const shared = Math.min(box.max.y, span.max.y) - Math.max(box.min.y, span.min.y);
        const own = mirrorFrom(root, g, -1, MIRROR_WIDE[1], null);
        if (own && !g.some(t => mine.has(t)) && shared >= MIRROR_PANE_ROW * Math.min(box.max.y - box.min.y, span.max.y - span.min.y) && own.area >= e.area * MIRROR_PANE_AREA && mirrorFill(g, own.n) >= MIRROR_PANE_FILL) extra.push(...g);
      }
      return extra.length ? mirrorFrom(root, [...e.tris, ...extra], -1, MIRROR_WIDE[1] * 2, null) || e : e;
    };
    const rearGrown = rearView && grow(rearView, -1, MIRROR_WIDE[1], CURVED_GLASS), rearGlass = rearGrown && withPanes(rearGrown);
    if (rearGlass) found.push(rearGlass);
    const panes = meshes.filter(m => m.visible), overTri = new T.Triangle(), overPlane = new T.Plane(), overAt = new T.Vector3();
    for (const e of found) {
      const g = e.mesh.geometry;
      g.computeBoundingBox();
      const reach = g.boundingBox.clone().applyMatrix4(root.matrixWorld).expandByScalar(0.01);
      let cover = 0;
      const own = new Set(e.tris.map(triKey));
      for (const t of panes.map(m => tris(m, (x, y, z) => reach.containsPoint(probe.set(x, y, z)))).flat()) {
        if (own.has(triKey(t))) continue;
        e1.subVectors(t[1], t[0]); e2.subVectors(t[2], t[0]);
        const f = e1.cross(e2), l = f.length();
        if (!(l > 0 && Math.abs(f.dot(e.n)) / l >= CURVED_GLASS.flat)) continue;
        overTri.set(t[0], t[1], t[2]); overTri.getPlane(overPlane).projectPoint(e.at, overAt);
        if (!overTri.containsPoint(overAt)) continue;
        const ahead = e1.subVectors(overAt, e.at).dot(e.n);
        if (ahead > MIRROR_LIFT * 0.5 && ahead <= MIRROR_COVER) cover = Math.max(cover, ahead);
      }
      if (cover > 0) {
        const shift = cover + MIRROR_LIFT, local = new T.Vector3().fromArray(e.normal).multiplyScalar(shift);
        g.translate(local.x, local.y, local.z);
        e.point = new T.Vector3().fromArray(e.point).add(local).toArray();
        e.clipGap += shift;
      }
      root.add(e.mesh);
    }
    return found;
  }
  const MIRROR_HAZE = 0.35;
  function carMirrorMat() { return new T.MeshStandardMaterial({ color: 0xd8d8d8, metalness: 1, roughness: MIRROR_HAZE, envMapIntensity: 1, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -4 }); }
  function syncMirrors() {
    for (const e of carMirrorList) { if (e.mat) e.mat.dispose(); e.mesh.material = e.mat = carMirrorMat(); }
    setMirrors(setMirrorList.concat(carMirrorList));
  }
  function setMirrors(list) {
    for (const d of list || []) if (d.mat && 'roughness' in d.mat) { d.mat.roughness = Math.max(d.mat.roughness || 0, MIRROR_HAZE); d.mat.needsUpdate = true; }
  }
  function floorOccPatch(m) {
    if (!m || m.userData.floorOcc) return;
    m.userData.floorOcc = true;
    const prev = m.onBeforeCompile, prevKey = m.customProgramCacheKey;
    m.onBeforeCompile = (sh, r) => {
      if (prev) prev.call(m, sh, r);
      sh.uniforms.floorMirror = { value: mirrorRT.texture };
      sh.uniforms.floorMirrorRes = floorUni.res;
      sh.uniforms.floorMirrorOn = floorUni.amount;
      sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>\nuniform sampler2D floorMirror;uniform vec2 floorMirrorRes;uniform float floorMirrorOn;')
        .replace('#include <lights_fragment_end>', '#include <lights_fragment_end>\nif ( floorMirrorOn > 0.0 ) { vec2 fmUv = gl_FragCoord.xy / floorMirrorRes, fmP = 1.5 / floorMirrorRes; float mo = 0.0;\nfor ( int fx = -2; fx <= 2; fx ++ ) for ( int fy = -2; fy <= 2; fy ++ ) mo += texture2D( floorMirror, fmUv + vec2( float( fx ), float( fy ) ) * fmP ).a;\nmo /= 25.0;\nreflectedLight.directSpecular *= 1.0 - mo;\nreflectedLight.indirectSpecular *= 1.0 - mo; }');
    };
    m.customProgramCacheKey = () => (prevKey ? prevKey.call(m) : '') + 'floorOcc';
    m.needsUpdate = true;
  }
  function drawMirror() {
    const fd = (garageSet.floorBlur >= 5 ? 4 : 2), fw = Math.max(1, Math.round(gl.width / fd)), fh = Math.max(1, Math.round(gl.height / fd));
    if (mirrorRT.width !== fw || mirrorRT.height !== fh) mirrorRT.setSize(fw, fh);
    const gv = ground.visible;
    ground.visible = false;
    scene.scale.y = -1;
    scene.position.y = 2 * floorY();
    scene.updateMatrixWorld(true);
    renderer.setRenderTarget(mirrorRT);
    renderer.setClearColor(0x000000, 0);
    renderer.clear();
    const keepShadows = renderer.shadowMap.autoUpdate;
    renderer.shadowMap.autoUpdate = false;
    renderer.render(scene, camera);
    renderer.shadowMap.autoUpdate = keepShadows;
    scene.scale.y = 1;
    scene.position.y = 0;
    scene.updateMatrixWorld(true);
    renderer.setRenderTarget(null);
    ground.visible = gv;
  }

  let envKey = '', envTimer = 0, envSeq = 0, rawTex = null, pmTarget = null;
  function envSig(L) { return [L.env.join(), L.sunCol, L.el, L.az].join('|'); }
  async function buildEnv() {
    const seq = ++envSeq, L = look;
    const src = proceduralEnv(L);
    if (seq !== envSeq) return;
    const t = new T.DataTexture(src.data, src.w, src.h, T.RGBAFormat, T.HalfFloatType);
    t.mapping = T.EquirectangularReflectionMapping;
    t.colorSpace = T.LinearSRGBColorSpace;
    t.minFilter = t.magFilter = T.LinearFilter;
    t.generateMipmaps = false;
    t.wrapS = T.RepeatWrapping;
    t.needsUpdate = true;
    const pm = new T.PMREMGenerator(renderer), r = pm.fromEquirectangular(t);
    pm.dispose();
    if (rawTex) rawTex.dispose();
    if (pmTarget) pmTarget.dispose();
    rawTex = t; pmTarget = r;
    scene.environment = r.texture;
    setScene.environment = r.texture;
    setScene.background = garageSet.group && garageSet.sealed ? null : t;
    if (garageSet.group) captureSoon();
    render();
  }
  function aimLights() {
    const c = carCenter, a = look.az * Math.PI / 180, e = look.el * Math.PI / 180, d = radius * 3;
    sun.position.set(c.x + Math.cos(e) * Math.sin(a) * d, c.y + Math.sin(e) * d, c.z + Math.cos(e) * Math.cos(a) * d);
    sun.target.position.copy(c);
    fill.position.set(c.x - Math.sin(a) * d, c.y + d * 0.3, c.z - Math.cos(a) * d);
    fill.target.position.copy(c);
    const sc = sun.shadow.camera;
    sun.shadow.normalBias = radius * 0.008;
    sc.left = sc.bottom = -radius * 1.3; sc.right = sc.top = radius * 1.3; sc.near = d * 0.2; sc.far = d * 2.5;
    sc.updateProjectionMatrix();
    placeFloor();
    placeSet();
  }
  let toneKey = -1;
  let lookExposure = 1;
  function applyLook() {
    const inside = !!garageSet.group, door = inside ? (garageSet.sealed ? 0 : doorLight()) : 1;
    hemi.intensity = inside ? (garageSet.sealed ? 0 : look.hemi * 0.3 + 0.12) : look.hemi;
    overhead.intensity = 0.5 * (inside && garageSet.sealed ? stageLevel() : 1);
    overhead.color.set(inside && garageSet.sealed ? stageColor() : '#ffffff').lerp(new T.Color(1, 1, 1), 0.5); hemi.color.set(look.skyCol); hemi.groundColor.set(look.groundCol || '#3a3634');
    sun.intensity = look.sun * door; sun.color.set(look.sunCol);
    fill.intensity = garageSet.group && garageSet.sealed ? 0 : look.fill;
    const k = envSig(look);
    if (k !== envKey) {
      const first = !envKey;
      envKey = k;
      clearTimeout(envTimer);
      if (first) buildEnv(); else envTimer = setTimeout(buildEnv, 90);
    }
    const tone = garageSet.group && garageSet.filmic ? T.CineonToneMapping : look.tone === 'true' ? T.CustomToneMapping : T.ACESFilmicToneMapping;
    renderer.toneMapping = tone;
    lookExposure = plainSet() ? PLAIN_EXPOSURE : (look.exp || 1) * (inside ? 0.8 : 1);
    renderer.toneMappingExposure = lookExposure;
    const mats = [bodyMat, ground.material, ...meshes.map(o => o.userData.keep || o.material), ...meshes.map(o => o.userData.orig)];
    const refl = garageSet.group && garageSet.filmic ? 1 : plainSet() ? LOOK.refl : look.refl;
    for (const m of mats) if (m && 'envMapIntensity' in m) m.envMapIntensity = refl;
    scene.environmentIntensity = refl;
    if (tone !== toneKey) {
      toneKey = tone;
      for (const m of mats) if (m) m.needsUpdate = true;
      bodyMat.needsUpdate = true;
      for (const root of [scene, setScene]) root.traverse(o => { if (o.material) for (const m of [].concat(o.material)) m.needsUpdate = true; });
    }
    bodyMat.envMapIntensity = refl;
    ground.visible = !!look.shadow && !!model && !garageSet.group && !plainSet();
    sun.castShadow = !!look.shadow && !garageSet.group && !plainSet();
    stars.visible = plainSet() && !!model;
    wheelDim();
    for (const L of rims) L.visible = stars.visible;
    camLight.visible = !plainSet();
    aimRims();
    const carKeyForFloorShadow = String(A.carKey() || '').toLowerCase();
    ground.material.opacity = carKeyForFloorShadow.includes('porsche911cup') ? 0.14 : 0.4;
    floorUni.amount.value = garageSet.group ? (garageSet.reflect !== undefined ? garageSet.reflect : 0.1) : 0;
    aimLights();
    lightUI();
    syncSetLights();
    for (const L of [hemi, sun, fill, setHemi, setSun, setFill]) L.visible = L.intensity > 0;
    syncSet();
    try { localStorage.setItem('liveryshop-scene', JSON.stringify(look)); } catch (e) { }
    render();
  }

  // The car's paint canvases are drawn on the graphics card: from a CPU canvas every whole-sheet update cost about
  // 22 ms to upload (4096²), so anything that repaints the sheet (a slider, a nudge, undo, a big drag) ran the 3D
  // view at about 27 frames a second. From a GPU canvas the copy stays on the card.
  const tc = document.createElement('canvas'), tx = tc.getContext('2d');
  const tex = new T.CanvasTexture(tc);
  tex.flipY = false;
  // The paint texture is stored as plain RGBA and turned from sRGB to linear in the body shader: the browser converts
  // every changed pixel on the CPU when a canvas goes into an sRGB texture (about 190 ms for a full 4096² sheet), and
  // copies it straight across otherwise.
  tex.colorSpace = T.NoColorSpace;
  tex.anisotropy = renderer.capabilities.getMaxAnisotropy();
  const bodyMat = new T.MeshPhysicalMaterial({ map: tex, side: T.DoubleSide, clearcoatRoughness: 0.06 });
  bodyMat.defines = { ...bodyMat.defines, DECODE_VIDEO_TEXTURE: '', CAR_PAINT: '' };
  const bodyGlassU = { bodyGlassMap: { value: null }, bodyGlassOn: { value: 0 } };
  const specC = document.createElement('canvas'), specX = specC.getContext('2d'), specTex = new T.CanvasTexture(specC);
  specC.width = specC.height = 1024; specTex.flipY = false; specTex.colorSpace = T.NoColorSpace;
  const paintSpecU = { carSpecMap: { value: specTex }, carSpecOn: { value: 0 } };
  function paintSpec(b = null) {
    if (A.finView()) { paintSpecU.carSpecOn.value = 0; return; }
    const k = specC.width / A.S();
    specX.save();
    if (b) { const x0 = Math.max(0, Math.floor(b[0] * k) - 1), y0 = Math.max(0, Math.floor(b[1] * k) - 1), x1 = Math.min(specC.width, Math.ceil(b[2] * k) + 1), y1 = Math.min(specC.height, Math.ceil(b[3] * k) + 1); if (x1 <= x0 || y1 <= y0) { specX.restore(); return; } specX.beginPath(); specX.rect(x0, y0, x1 - x0, y1 - y0); specX.clip(); }
    specX.setTransform(k, 0, 0, k, 0, 0);
    try { A.paintSpec ? A.paintSpec(specX, specC.width) : A.paint(specX, 'spec'); } finally { specX.restore(); }
    specTex.needsUpdate = true; paintSpecU.carSpecOn.value = 1;
  }
  let wheelParts = [], wheelMats = [], wheelHex = null, wheelSwapT = 0, wheelFin = null, wheelFinKey = '';
  const smooth = (a, b, x) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
  function rimWeight(r, g, b) {
    const hi = Math.max(r, g, b), lo = Math.min(r, g, b);
    return hi ? smooth(89, 153, hi) * (1 - smooth(0.12, 0.25, (hi - lo) / hi)) : 0;
  }
  // Which pixels the tint reaches and how strongly depends only on the wheel's picture, so it is worked out once:
  // doing it for every pixel on every colour step made dragging the wheel colour run at about 20 frames a second.
  function wheelRim(part) {
    if (part.rim) return part.rim;
    const src = part.src.data, n = src.length, mask = part.mask;
    let count = 0;
    for (let i = 0; i < n; i += 4) if (mask[i >> 2] && rimWeight(src[i], src[i + 1], src[i + 2]) > 0) count++;
    const at = new Uint32Array(count), by = new Float64Array(count);
    for (let i = 0, j = 0; i < n; i += 4) {
      if (!mask[i >> 2]) continue;
      const m = rimWeight(src[i], src[i + 1], src[i + 2]) * mask[i >> 2] / 255;
      if (m > 0) { at[j] = i; by[j++] = m; }
    }
    return part.rim = { at, by };
  }
  function wheelTint(part, hex) {
    const src = part.src.data, out = part.out.data;
    out.set(src);
    if (hex) {
      const wr = parseInt(hex.slice(1, 3), 16), wg = parseInt(hex.slice(3, 5), 16), wb = parseInt(hex.slice(5, 7), 16);
      const { at, by } = wheelRim(part);
      for (let j = 0; j < at.length; j++) {
        const i = at[j], m = by[j], r = src[i], g = src[i + 1], b = src[i + 2];
        const k = Math.min(1, (0.2126 * r + 0.7152 * g + 0.0722 * b) / 230);
        out[i] = r + (wr * k - r) * m; out[i + 1] = g + (wg * k - g) * m; out[i + 2] = b + (wb * k - b) * m;
      }
    }
    part.ctx.putImageData(part.out, 0, 0);
    part.tex.needsUpdate = true;
  }
  function wheelShade(part) {
    const m = part.mat;
    if (part.shaded === m) return;
    part.shaded = m;
    const prev = m.onBeforeCompile, prevKey = m.customProgramCacheKey;
    m.onBeforeCompile = (sh, r) => {
      if (prev) prev.call(m, sh, r);
      if (sh.fragmentShader.includes('wheelMask')) return;
      Object.assign(sh.uniforms, part.uni);
      sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>\nuniform sampler2D wheelMask;uniform float wheelOn;uniform float wheelRough;uniform float wheelMetal;')
        .replace('#include <roughnessmap_fragment>', '#include <roughnessmap_fragment>\nroughnessFactor = mix(roughnessFactor, wheelRough, wheelOn * texture2D(wheelMask, vMapUv).r);')
        .replace('#include <metalnessmap_fragment>', '#include <metalnessmap_fragment>\nmetalnessFactor = mix(metalnessFactor, wheelMetal, wheelOn * texture2D(wheelMask, vMapUv).r);')
        .replace('#include <lights_physical_fragment>', '#include <lights_physical_fragment>\n#ifdef USE_CLEARCOAT\nmaterial.clearcoat *= texture2D(wheelMask, vMapUv).r;\n#endif');
    };
    m.customProgramCacheKey = () => (prevKey ? prevKey.call(m) : '') + 'wheelFin';
    m.needsUpdate = true;
  }
  function coatOf(fin) { return (1 - fin[2] / 255) * Math.max(0, Math.min(1, 1.4 - fin[1] / 90)); }
  function wheelPart(orig, mask, k) {
    let mat = orig;
    if (!mat.isMeshPhysicalMaterial) {
      mat = new T.MeshPhysicalMaterial();
      T.MeshStandardMaterial.prototype.copy.call(mat, orig);
      mat.defines = { ...(orig.defines || {}) };
      mat.clearcoat = 0; mat.clearcoatRoughness = 0.06;
      for (const m of meshes) {
        if (m.userData.orig === orig) m.userData.orig = mat;
        if (m.material === orig) m.material = mat;
      }
    }
    const map = mat.map, img = map.image, w = img.width, h = img.height;
    const canvas = document.createElement('canvas');
    canvas.width = w; canvas.height = h;
    const ctx = canvas.getContext('2d', { willReadFrequently: true });
    ctx.drawImage(img, 0, 0);
    const tex = new T.CanvasTexture(canvas);
    for (const k of ['flipY', 'colorSpace', 'wrapS', 'wrapT', 'channel', 'anisotropy', 'magFilter', 'minFilter']) tex[k] = map[k];
    tex.offset.copy(map.offset); tex.repeat.copy(map.repeat);
    mat.map = tex; mat.needsUpdate = true;
    const px = ctx.getImageData(0, 0, w, h).data, finMask = new Uint8Array(mask.length);
    for (let i = 0; i < mask.length; i++) finMask[i] = Math.round(mask[i] * rimWeight(px[i * 4], px[i * 4 + 1], px[i * 4 + 2]));
    const maskTex = new T.DataTexture(finMask, w, h, T.RedFormat, T.UnsignedByteType);
    for (const key of ['wrapS', 'wrapT']) maskTex[key] = map[key];
    maskTex.magFilter = maskTex.minFilter = T.LinearFilter;
    maskTex.channel = map.channel; maskTex.flipY = map.flipY; maskTex.offset.copy(map.offset); maskTex.repeat.copy(map.repeat);
    maskTex.needsUpdate = true;
    const part = { mat, k, mask, finMask, maskTex, canvas, ctx, tex, src: ctx.getImageData(0, 0, w, h), out: ctx.createImageData(w, h), uni: { wheelMask: { value: maskTex }, wheelOn: { value: 0 }, wheelRough: { value: 0.5 }, wheelMetal: { value: 0 } } };
    wheelShade(part);
    return part;
  }
  async function wheelMaskPngs(key = 'mask') {
    const out = {};
    for (const part of wheelParts) {
      const w = part.canvas.width, h = part.canvas.height, c = document.createElement('canvas');
      c.width = w; c.height = h;
      const cx = c.getContext('2d'), img = cx.createImageData(w, h);
      for (let i = 0; i < part[key].length; i++) { const v = part[key][i]; img.data[i * 4] = img.data[i * 4 + 1] = img.data[i * 4 + 2] = v; img.data[i * 4 + 3] = 255; }
      cx.putImageData(img, 0, 0);
      const png = await new Promise(ok => c.toBlob(ok, 'image/png'));
      out[part.k] = await new Promise(ok => { const rd = new FileReader(); rd.onload = () => ok(String(rd.result).split(',')[1]); rd.readAsDataURL(png); });
    }
    return out;
  }
  function swapWheelMats() {
    for (const part of wheelParts) {
      const next = part.mat.clone();
      // A clone leaves the shader hooks behind (room occlusion, shine, the wheel finish) while its copied flags say
      // it has them, and resets the shader switches (baked shading, wheel part): the wheels came out brighter and
      // flat after a colour change.
      next.defines = { ...part.mat.defines };
      next.onBeforeCompile = part.mat.onBeforeCompile;
      next.customProgramCacheKey = part.mat.customProgramCacheKey;
      for (const m of meshes) {
        if (m.userData.orig === part.mat) m.userData.orig = next;
        if (m.material === part.mat) m.material = next;
      }
      part.mat.dispose();
      part.mat = next;
      part.shaded = next;
    }
    camRender();
  }
  function syncWheel() {
    const fin = (A.wheelFinish && A.wheelFinish()) || null, finKey = fin ? fin.join() : '';
    if (finKey !== wheelFinKey) {
      wheelFinKey = finKey;
      wheelFin = fin;
      for (const part of wheelParts) {
        part.uni.wheelOn.value = fin ? 1 : 0;
        if (fin) { part.uni.wheelMetal.value = fin[0] / 255; part.uni.wheelRough.value = Math.max(0.04, fin[1] / 255); }
        part.mat.clearcoat = fin ? coatOf(fin) : 0;
      }
      camRender();
    }
    const hex = (A.wheel && A.wheel()) || null;
    if (hex === wheelHex) return;
    const was = wheelHex;
    wheelHex = hex;
    if (!wheelParts.length) return;
    for (const part of wheelParts) { try { wheelTint(part, hex); } catch (e) { } }
    if (was !== undefined) { clearTimeout(wheelSwapT); wheelSwapT = setTimeout(swapWheelMats, 400); }
  }
  function findWheels(root, body) {
    const bodyKey = body.map(m => meshes.indexOf(m)).sort((a, b) => a - b).join();
    const known = baked && baked.wheels && baked.wheels.body === bodyKey && Array.isArray(baked.wheels.mats);
    const hubs = wheelHubs(root, body);
    const rims = known ? new Set(baked.wheels.mats) : findRims(body, hubs);
    facts.wheels = { body: bodyKey, mats: [...rims] };
    const list = [], mats = new Map();
    for (const m of meshes) {
      if (!rims.has(m.userData.gltfMat) || body.includes(m)) continue;
      const mat = m.userData.orig;
      if (mat && mat.map && mat.map.image && !mat.transparent) { if (!mats.has(mat)) mats.set(mat, []); mats.get(mat).push(m); if (!list.includes(m.userData.gltfMat)) list.push(m.userData.gltfMat); }
    }
    wheelParts = [];
    for (const [mat, users] of mats) {
      try {
        const mask = rimMask(mat.map, users, hubs);
        if (mask) wheelParts.push(wheelPart(mat, mask, users[0].userData.gltfMat));
      } catch (e) { }
    }
    return list;
  }
  const RIM_BARREL = 0.85, RIM_FACE = 0.3, RIM_FACE_SHARE = 0.8, RIM_EDGE = 0.66, RIM_EDGE_MIN = 0.45, RIM_LIP = 1.08, WHEEL_SAME = 0.04, WHEEL_STAGGER = 0.7, RIM_SPAN = 1;
  function wheelHubs(root, body) {
    root.updateMatrixWorld(true);
    const car = new T.Box3().setFromObject(root), mid = car.getCenter(new T.Vector3()), size = car.getSize(new T.Vector3()), len = Math.max(size.x, size.y, size.z);
    const round = [], box = new T.Box3(), s = new T.Vector3(), corner = new T.Vector3();
    const roundBig = b => { b.getSize(s); const ax = ['x', 'y', 'z'].sort((a, c) => s[a] - s[c]), thin = s[ax[0]], mid2 = s[ax[1]], big = s[ax[2]]; return big >= 0.04 * len && Math.abs(mid2 - big) / big <= 0.08 && thin <= big * 0.8 ? big : 0; };
    const corners = m => {
      const pos = m.geometry && m.geometry.attributes.position;
      if (!pos) return [];
      const parts = [0, 1, 2, 3].map(() => new T.Box3());
      for (let i = 0; i < pos.count; i++) { corner.fromBufferAttribute(pos, i).applyMatrix4(m.matrixWorld); parts[(corner.x > mid.x ? 1 : 0) + (corner.z > mid.z ? 2 : 0)].expandByPoint(corner); }
      const filled = parts.filter(b => !b.isEmpty());
      return filled.length >= 2 && filled.every(roundBig) ? filled : [];
    };
    for (const m of meshes) {
      if (body.includes(m) || m.userData.glass || !(m.userData.gltfMat >= 0)) continue;
      box.setFromObject(m);
      const boxes = roundBig(box) ? [box.clone()] : corners(m);
      if (!boxes.length) continue;
      for (const b of boxes) round.push({ b, k: m.userData.gltfMat, dia: roundBig(b) });
    }
    round.sort((a, b) => b.dia - a.dia);
    const corner4 = () => {
      const best = [0, 1, 2, 3].map(i => round.find(q => { const c = q.b.getCenter(corner); return (c.x > mid.x ? 1 : 0) + (c.z > mid.z ? 2 : 0) === i; }));
      return best.every(Boolean) && Math.min(...best.map(q => q.dia)) >= Math.max(...best.map(q => q.dia)) * WHEEL_STAGGER ? best : null;
    };
    const byMat = new Map();
    for (const q of round) { if (!byMat.has(q.k)) byMat.set(q.k, []); byMat.get(q.k).push(q); }
    const sameMat = [...byMat.values()].filter(set => set.length >= 4).sort((a, b) => b[0].dia - a[0].dia)[0];
    const tire = sameMat || round.map(r => round.filter(q => Math.abs(q.dia - r.dia) <= r.dia * WHEEL_SAME)).find(set => set.length >= 4) || corner4();
    if (!tire) return [];
    const tireMats = new Set(tire.map(q => q.k));
    const hubs = tire.map(q => q.b).map(b => {
      box.copy(b);
      const size = box.getSize(new T.Vector3()), at = box.getCenter(new T.Vector3()), ax = ['x', 'y', 'z'].sort((a, b) => size[a] - size[b]);
      const side = Math.sign(at[ax[0]] - mid[ax[0]]) || 1, half = size[ax[0]] / 2, r = size[ax[2]] / 2;
      return { at, ax: ax[0], u: ax[1], v: ax[2], side, half, r, rim: RIM_EDGE, box: box.clone().expandByScalar(r * 0.02) };
    });
    const p = new T.Vector3();
    for (const h of hubs) h.inner = Infinity;
    for (const m of meshes) {
      if (!tireMats.has(m.userData.gltfMat) || body.includes(m) || !m.geometry || !m.geometry.attributes.position) continue;
      const pos = m.geometry.attributes.position;
      for (let i = 0; i < pos.count; i++) { const at = wheelAt(hubs, p.fromBufferAttribute(pos, i).applyMatrix4(m.matrixWorld)); if (at) at.h.inner = Math.min(at.h.inner, at.r); }
    }
    for (const h of hubs) if (h.inner >= RIM_EDGE_MIN && h.inner < 1) h.rim = h.inner;
    return hubs;
  }
  function tyreBoxes(list) {
    const out = [], p = new T.Vector3(), size = new T.Vector3();
    for (const m of list) {
      const box = new T.Box3().setFromObject(m);
      box.getSize(size);
      const pos = m.geometry && m.geometry.attributes.position;
      if (Math.max(size.x, size.y, size.z) < 1.2 || !pos) { out.push(box); continue; }
      const c = box.getCenter(new T.Vector3()), corners = [0, 1, 2, 3].map(() => new T.Box3());
      m.updateMatrixWorld(true);
      for (let i = 0; i < pos.count; i++) { p.fromBufferAttribute(pos, i).applyMatrix4(m.matrixWorld); corners[(p.x > c.x ? 1 : 0) + (p.z > c.z ? 2 : 0)].expandByPoint(p); }
      for (const q of corners) if (!q.isEmpty()) out.push(q);
    }
    return out;
  }
  function wheelZones(root, boxes) {
    const merged = [];
    for (const b of boxes) {
      const hit = merged.find(m => m.intersectsBox(b));
      if (hit) hit.union(b); else merged.push(b.clone());
    }
    root.updateMatrixWorld(true);
    const inv = root.matrixWorld.clone().invert(), size = new T.Vector3(), up = new T.Vector3(0, 1, 0).transformDirection(inv);
    const upAxis = ['x', 'y', 'z'].reduce((a, b) => (Math.abs(up[b]) > Math.abs(up[a]) ? b : a));
    const local = merged.slice(0, WHEEL_ZONES).map(b => b.applyMatrix4(inv)), mid = new T.Vector3();
    for (const b of local) mid.add(b.getCenter(new T.Vector3()).divideScalar(local.length));
    return local.map(z => {
      const s = z.getSize(size), d = Math.max(s.x, s.y, s.z), core = z.clone();
      const axle = s.x <= s.y && s.x <= s.z ? 'x' : s.y <= s.z ? 'y' : 'z';
      const side = (z.min[axle] + z.max[axle]) / 2 >= mid[axle] ? 1 : -1;
      const out = new T.Vector3(side > 0 ? z.max[axle] : z.min[axle], side, d * WHEEL_FILL_DEPTH);
      for (const ax of ['x', 'y', 'z']) {
        if (ax === axle) { z.min[ax] -= d * WHEEL_ZONE_GROW.inboard; z.max[ax] += d * WHEEL_ZONE_GROW.inboard; core.min[ax] = z.min[ax]; core.max[ax] = z.max[ax]; }
        else if (ax === upAxis) { if (up[ax] > 0) z.max[ax] += d * WHEEL_ZONE_GROW.up; else z.min[ax] -= d * WHEEL_ZONE_GROW.up; }
        else { z.min[ax] -= d * WHEEL_ZONE_GROW.around; z.max[ax] += d * WHEEL_ZONE_GROW.around; }
      }
      z.core = core; z.axle = axle; z.out = out;
      return z;
    });
  }
  function wheelAt(hubs, p) {
    for (const h of hubs) {
      const du = p[h.u] - h.at[h.u], dv = p[h.v] - h.at[h.v], r = Math.sqrt(du * du + dv * dv) / h.r, t = (p[h.ax] - h.at[h.ax]) * h.side / h.half;
      if (r <= 1.02 && Math.abs(t) <= 1.04) return { h, r, t };
    }
    return null;
  }
  function rimMask(map, users, hubs) {
    const img = map.image, w = img.width, h = img.height;
    if (!hubs.length || !w || !h) return null;
    const canvas = document.createElement('canvas');
    canvas.width = w; canvas.height = h;
    const ctx = canvas.getContext('2d');
    ctx.fillStyle = '#fff'; ctx.strokeStyle = '#fff'; ctx.lineWidth = 2; ctx.lineJoin = 'round';
    const a = new T.Vector3(), b = new T.Vector3(), c = new T.Vector3(), mid = new T.Vector3(), uv = new T.Vector2();
    let drawn = 0;
    for (const m of users) {
      const g = m.geometry, pos = g.attributes.position, uvs = g.attributes[map.channel ? 'uv' + map.channel : 'uv'];
      if (!pos || !uvs) continue;
      const idx = g.index, n = (idx ? idx.count : pos.count) / 3;
      for (let t = 0; t < n; t++) {
        const i0 = idx ? idx.getX(t * 3) : t * 3, i1 = idx ? idx.getX(t * 3 + 1) : t * 3 + 1, i2 = idx ? idx.getX(t * 3 + 2) : t * 3 + 2;
        a.fromBufferAttribute(pos, i0).applyMatrix4(m.matrixWorld); b.fromBufferAttribute(pos, i1).applyMatrix4(m.matrixWorld); c.fromBufferAttribute(pos, i2).applyMatrix4(m.matrixWorld);
        const at = wheelAt(hubs, mid.copy(a).add(b).add(c).divideScalar(3));
        if (!at || at.r > at.h.rim * RIM_LIP || (at.t < 0 && at.r < at.h.rim * RIM_BARREL)) continue;
        ctx.beginPath();
        for (const i of [i0, i1, i2]) {
          uv.fromBufferAttribute(uvs, i); map.transformUv(uv);
          ctx.lineTo(uv.x * w, (map.flipY ? 1 - uv.y : uv.y) * h);
        }
        ctx.closePath(); ctx.fill(); ctx.stroke();
        drawn++;
      }
    }
    if (!drawn) return null;
    const data = ctx.getImageData(0, 0, w, h).data, mask = new Uint8Array(w * h);
    for (let i = 0; i < mask.length; i++) mask[i] = data[i * 4 + 3];
    return mask;
  }
  function findRims(body, hubs) {
    if (!hubs.length) return new Set();
    const bins = 44, reach = new Map(), p = new T.Vector3(), box = new T.Box3();
    for (const m of meshes) {
      if (body.includes(m) || m.userData.glass || !(m.userData.gltfMat >= 0) || !m.geometry || !m.geometry.attributes.position) continue;
      const k = m.userData.gltfMat, st = reach.get(k) || { all: 0, in: 0, hist: new Uint32Array(bins), far: 0 };
      reach.set(k, st);
      const pos = m.geometry.attributes.position, n = pos.count;
      st.all += n;
      box.setFromObject(m);
      const near = hubs.filter(h => h.box.intersectsBox(box));
      if (!near.length) continue;
      for (let i = 0; i < n; i++) {
        const at = wheelAt(near, p.fromBufferAttribute(pos, i).applyMatrix4(m.matrixWorld));
        if (!at) continue;
        st.in++;
        if (at.r > 0.55) { st.far++; st.hist[Math.max(0, Math.min(bins - 1, Math.floor((at.t + 1.1) / 2.2 * bins)))]++; }
      }
    }
    const spans = st => {
      if (!st.far) return 0;
      let lo = -1, hi = -1, sum = 0;
      for (let i = 0; i < bins; i++) { sum += st.hist[i]; if (lo < 0 && sum > st.far * 0.02) lo = i; if (hi < 0 && sum >= st.far * 0.98) hi = i; }
      return (hi - lo) * 2.2 / bins;
    };
    const outboard = st => { let out = 0; for (let i = Math.ceil((RIM_FACE + 1.1) / 2.2 * bins); i < bins; i++) out += st.hist[i]; return st.far > 0 && out >= st.far * RIM_FACE_SHARE; };
    return new Set([...reach].filter(([, st]) => st.all && st.in >= st.all * 0.9 && (spans(st) >= RIM_SPAN || outboard(st))).map(([k]) => k));
  }
  bodyMat.onBeforeCompile = sh => {
    Object.assign(sh.uniforms, bodyGlassU, paintSpecU);
    sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>\nuniform sampler2D bodyGlassMap;uniform float bodyGlassOn;uniform sampler2D carSpecMap;uniform float carSpecOn;')
      .replace('#include <metalnessmap_fragment>', '#include <metalnessmap_fragment>\nvec4 carSp = texture2D( carSpecMap, vMapUv );\nfloat carCoat = ( 1.0 - carSp.b ) * clamp( 1.4 - carSp.g * 255.0 / 90.0, 0.0, 1.0 );\nif ( carSpecOn > 0.5 ) { metalnessFactor = carSp.r; roughnessFactor = max( 0.04, carSp.g ); }')
      .replace('#include <lights_physical_fragment>', '#include <lights_physical_fragment>\nif ( carSpecOn > 0.5 ) {\n#ifdef USE_CLEARCOAT\nmaterial.clearcoat = carCoat;\n#endif\nmaterial.specularColor = mix( vec3( 0.04 ) * ( 1.0 - carCoat ), diffuseColor.rgb, metalnessFactor );\n}')
      .replace('#include <tonemapping_fragment>', 'if ( bodyGlassOn > 0.5 && texture2D( bodyGlassMap, vMapUv ).a < 0.5 ) discard;\n#include <tonemapping_fragment>')
      .replace('void main() {', 'void main() {\nfloat insideSlope = max( abs( dFdx( gl_FragCoord.z ) ), abs( dFdy( gl_FragCoord.z ) ) );\ngl_FragDepth = gl_FragCoord.z + ( gl_FrontFacing ? 0.0 : insideSlope * 4.0 + 0.000002 );');
  };
  bodyMat.customProgramCacheKey = () => 'bodyGlass6';
  let glassOverlays = [];

  const PART_GLOW = { headlight: ['#fff6ea', 5, 0], taillight: ['#ff1e10', 4, 0], brakelight: ['#ff1e10', 4, 0], ledstrip: ['#eef4ff', 5, 0], dashscreen: ['#ffffff', 1.4, 1], numberboard: ['#ffffff', 1.2, 1] };
  const PART_ISLANDS = 1;
  const islandCache = new WeakMap();
  function partIslands(geo) {
    let r = islandCache.get(geo);
    if (r) return r;
    const pos = geo.attributes.position, idx = geo.index, tris = Math.floor((idx ? idx.count : pos.count) / 3);
    const weld = new Map(), vid = new Int32Array(pos.count);
    for (let i = 0; i < pos.count; i++) {
      const k = Math.round(pos.getX(i) * 1e4) + ',' + Math.round(pos.getY(i) * 1e4) + ',' + Math.round(pos.getZ(i) * 1e4);
      let w = weld.get(k);
      if (w === undefined) { w = weld.size; weld.set(k, w); }
      vid[i] = w;
    }
    const up = new Int32Array(weld.size);
    for (let i = 0; i < up.length; i++) up[i] = i;
    const root = a => { while (up[a] !== a) { up[a] = up[up[a]]; a = up[a]; } return a; };
    const at = n => vid[idx ? idx.getX(n) : n];
    for (let t = 0; t < tris; t++) {
      const a = root(at(t * 3));
      for (let j = 1; j < 3; j++) { const b = root(at(t * 3 + j)); if (b !== a) up[b] = a; }
    }
    const ids = new Map(), tri = new Int32Array(tris);
    for (let t = 0; t < tris; t++) {
      const k = root(at(t * 3));
      let n = ids.get(k);
      if (n === undefined) { n = ids.size; ids.set(k, n); }
      tri[t] = n;
    }
    r = { tri, count: ids.size };
    islandCache.set(geo, r);
    return r;
  }
  function partGeometry(mesh, islands) {
    const geo = mesh.geometry, idx = geo.index, isl = partIslands(geo), whole = islands.has(-1), out = [];
    for (let t = 0; t < isl.tri.length; t++) if (whole || islands.has(isl.tri[t])) for (let j = 0; j < 3; j++) out.push(idx ? idx.getX(t * 3 + j) : t * 3 + j);
    if (!out.length) return null;
    const g = new T.BufferGeometry();
    for (const k of Object.keys(geo.attributes)) g.setAttribute(k, geo.attributes[k]);
    g.setIndex(out);
    g.boundingSphere = geo.boundingSphere;
    return g;
  }
  function glowMaterial(mesh, kind) {
    const [hex, strength, own] = PART_GLOW[kind], map = mesh.userData.orig && mesh.userData.orig.map;
    return new T.ShaderMaterial({
      side: T.DoubleSide, transparent: true, depthWrite: false, blending: T.AdditiveBlending,
      polygonOffset: true, polygonOffsetFactor: -1, polygonOffsetUnits: -4,
      uniforms: { map: { value: map || null }, useMap: { value: map ? 1 : 0 }, tint: { value: new T.Color(hex) }, strength: { value: strength * (mesh.userData.glass ? 0.12 : 1) }, own: { value: own } },
      vertexShader: 'varying vec2 vU;varying vec3 vN;varying vec3 vV;void main(){vU=uv;vec4 p=modelViewMatrix*vec4(position,1.0);vN=normalMatrix*normal;vV=-p.xyz;gl_Position=projectionMatrix*p;}',
      fragmentShader: 'uniform sampler2D map;uniform float useMap;uniform vec3 tint;uniform float strength;uniform float own;varying vec2 vU;varying vec3 vN;varying vec3 vV;'
        + 'void main(){vec4 t=useMap>0.5?texture2D(map,vU):vec4(1.0);float m=max(max(t.r,t.g),t.b);float f=abs(dot(normalize(vN),normalize(vV)));'
        + 'vec3 c=own>0.5?t.rgb*strength:tint*strength*(0.3+0.7*m);gl_FragColor=vec4(c*(0.25+0.75*f),1.0);\n#include <tonemapping_fragment>\n#include <colorspace_fragment>\n}'
    });
  }
  function clearGlow() {
    for (const g of glowParts) { if (g.parent) g.parent.remove(g); g.geometry.dispose(); g.material.dispose(); }
    glowParts = [];
  }
  function lightsOn() { return glowPreview !== null ? glowPreview : !!(stageLights.night && garageSet.group); }
  function syncGlow() {
    const show = lightsOn();
    for (const g of glowParts) g.visible = show;
    if (glowParts.length && model) render();
  }
  function buildGlow(parts) {
    clearGlow();
    const byDraw = new Map();
    for (const p of parts || []) {
      if (!PART_GLOW[p.tag] || !meshes[p.draw]) continue;
      let kinds = byDraw.get(p.draw);
      if (!kinds) byDraw.set(p.draw, kinds = new Map());
      let set = kinds.get(p.tag);
      if (!set) kinds.set(p.tag, set = new Set());
      set.add(p.island);
    }
    for (const [draw, kinds] of byDraw) for (const [kind, islands] of kinds) {
      const mesh = meshes[draw], geo = partGeometry(mesh, islands);
      if (!geo) continue;
      const g = new T.Mesh(geo, glowMaterial(mesh, kind));
      g.userData.glow = true;
      g.castShadow = false; g.receiveShadow = false;
      g.renderOrder = 1000;
      mesh.add(g);
      glowParts.push(g);
    }
    syncGlow();
  }
  function readParts(gltf) {
    const x = gltf && gltf.parser && gltf.parser.json && gltf.parser.json.extras, p = x && x.graphicaParts;
    return p && p.v === PART_ISLANDS && Array.isArray(p.parts) ? p.parts.filter(q => Number.isInteger(q.draw) && Number.isInteger(q.island) && typeof q.tag === 'string') : [];
  }

  const pickRT = RT(1, 1);
  const pickBody = new T.ShaderMaterial({
    side: T.DoubleSide, blending: T.NoBlending,
    vertexShader: 'varying vec2 vU;void main(){vU=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0);}',
    fragmentShader: 'precision highp float;varying vec2 vU;void main(){float u=floor(clamp(vU.x,0.0,1.0)*4095.0+0.5),v=floor(clamp(vU.y,0.0,1.0)*4095.0+0.5);gl_FragColor=vec4(floor(u/16.0)/255.0,(mod(u,16.0)*16.0+floor(v/256.0))/255.0,mod(v,256.0)/255.0,1.0);}'
  });
  const pickOther = new T.ShaderMaterial({
    side: T.DoubleSide, blending: T.NoBlending,
    vertexShader: 'void main(){gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0);}',
    fragmentShader: 'void main(){gl_FragColor=vec4(0.0,0.0,0.0,0.5);}'
  });

  let preview = null;
  function showPreviewParts(on) {
    if (preview) for (const o of preview.parts) o.visible = on;
  }
  let on = false, model = null, meshes = [], W = 0, H = 0, dpr = 1, pickDirty = true, renderQ = false, texDirty = true;
  const cam = { yaw: 0.75, pitch: 0.28, dist: 8, target: new T.Vector3(), free: false };
  const carCenter = new T.Vector3(), carBox = new T.Box3(), boxCorner = new T.Vector3();
  let radius = 3, drag = null, hover = null, lastDoc = null, scaleT = null;

  function cabinDepth() {
    if (!model || carBox.isEmpty()) return 0;
    const p = camera.position, lo = carBox.min, hi = carBox.max;
    const depth = Math.min(p.x - lo.x, hi.x - p.x, p.y - lo.y, hi.y - p.y, p.z - lo.z, hi.z - p.z);
    return Math.max(0, Math.min(1, depth / CABIN_FADE));
  }
  function roomHome() { return garageSet.group && garageSet.room && garageSet.room.r && garageSet.room.home !== false ? garageSet.room.r * 1.3 : 0; }
  function keepInRoom(v) {
    const room = garageSet.room;
    if (!room || !garageSet.group) {
      v.y = Math.max(v.y, floorY() + radius * 0.04);
      const off = v.clone().sub(carCenter), far = radius * 10;
      if (off.length() > far) v.copy(carCenter).addScaledVector(off.normalize(), far);
      return v;
    }
    const o = garageSet.group.position, m = 0.15, c = Math.cos(room.yaw || 0), s = Math.sin(room.yaw || 0);
    let x = v.x - o.x, y = v.y - o.y, z = v.z - o.z;
    const lx = x * c - z * s, lz = x * s + z * c;
    x = lx; z = lz;
    if (room.r) {
      const h = Math.hypot(x, z), r = Math.max(0, room.r - m);
      if (h > r) { x *= r / h; z *= r / h; }
    } else {
      x = Math.max(room.x0 + m, Math.min(room.x1 - m, x));
      z = Math.max(room.z0 + m, Math.min(room.z1 - m, z));
    }
    y = Math.max(0.2 + m, Math.min(room.y1 - m, y));
    v.set(o.x + x * c + z * s, o.y + y, o.z - x * s + z * c);
    return v;
  }
  function roomReach(dir, want, from) {
    const room = garageSet.room;
    if (!room || !garageSet.group) return want;
    const at = from || cam.target, o = garageSet.group.position, p = [at.x - o.x, at.y - o.y, at.z - o.z], d = [dir.x, dir.y, dir.z];
    if (room.yaw) {
      const c = Math.cos(room.yaw), s = Math.sin(room.yaw);
      for (const v of [p, d]) { const x = v[0], z = v[2]; v[0] = x * c - z * s; v[2] = x * s + z * c; }
    }
    let t = want;
    if (room.r) {
      const a = d[0] * d[0] + d[2] * d[2], b = p[0] * d[0] + p[2] * d[2], c = p[0] * p[0] + p[2] * p[2] - room.r * room.r;
      if (a > 1e-9) t = Math.min(t, (-b + Math.sqrt(Math.max(0, b * b - a * c))) / a);
      if (d[1] > 1e-6) t = Math.min(t, (room.y1 - p[1]) / d[1]);
      else if (d[1] < -1e-6) t = Math.min(t, (0.2 - p[1]) / d[1]);
    } else {
      const lo = [room.x0, 0.2, room.z0], hi = [room.x1, room.y1, room.z1];
      for (let i = 0; i < 3; i++) {
        if (d[i] > 1e-6) t = Math.min(t, (hi[i] - p[i]) / d[i]);
        else if (d[i] < -1e-6) t = Math.min(t, (lo[i] - p[i]) / d[i]);
      }
    }
    return Math.max(Math.min(want, cam.free ? 0.02 : radius * 0.3), t);
  }
  const shown = { yaw: 0, pitch: 0, dist: 1, init: false, at: new T.Vector3() };
  let easeQ = false, spin = false, easeT = 0, homeDist = 8;
  const homeTarget = new T.Vector3();
  const fly = { keys: new Set(), fast: false, speed: 1, vel: new T.Vector3(), want: new T.Vector3() };
  const FLY_KEYS = { KeyW: [0, 0, 1], KeyS: [0, 0, -1], KeyA: [-1, 0, 0], KeyD: [1, 0, 0], KeyE: [0, 1, 0], KeyQ: [0, -1, 0] };
  function homeView() { return garageSet.view || { yaw: 0.75, pitch: 0.28 }; }
  function viewDir(yaw, pitch) { const cy = Math.cos(pitch); return new T.Vector3(cy * Math.sin(yaw), Math.sin(pitch), cy * Math.cos(yaw)); }
  // The distance that fits the car in the view as it is now (its shape and field of view change after loading).
  function homeDistNow() {
    const vh = (look.fov || baseFov) * Math.PI / 360, hh = Math.atan(Math.tan(vh) * (camera.aspect || 1));
    return homeDist = Math.max(radius / Math.sin(Math.min(vh, hh)) * 0.92, roomHome());
  }
  function recenter() {
    if (!model) return;
    if (cam.free) cam.dist = Math.max(radius * 0.3, camera.position.distanceTo(homeTarget));
    cam.free = false;
    cam.target.copy(homeTarget);
    place();
  }
  function turn(a, b) { let d = (b - a) % (Math.PI * 2); if (d > Math.PI) d -= Math.PI * 2; if (d < -Math.PI) d += Math.PI * 2; return d; }
  function settled() { return shown.at.distanceTo(cam.target) < radius * 1e-4 && Math.abs(turn(shown.yaw, cam.yaw)) < 1e-4 && Math.abs(cam.pitch - shown.pitch) < 1e-4 && Math.abs(cam.dist - shown.dist) < cam.dist * 1e-4; }
  function snapShown() { shown.yaw = cam.yaw; shown.pitch = cam.pitch; shown.dist = cam.dist; shown.at.copy(cam.target); }
  function flying() { return fly.keys.size > 0 || fly.vel.lengthSq() > 1e-8; }
  function flyStep(dt) {
    fly.want.set(0, 0, 0);
    if (fly.keys.size) {
      const right = new T.Vector3().setFromMatrixColumn(camera.matrixWorld, 0), ahead = new T.Vector3().setFromMatrixColumn(camera.matrixWorld, 2).negate();
      for (const k of fly.keys) { const v = FLY_KEYS[k]; fly.want.addScaledVector(right, v[0]).addScaledVector(ahead, v[2]); fly.want.y += v[1]; }
      if (fly.want.lengthSq() > 1e-9) fly.want.normalize().multiplyScalar(radius * 0.6 * fly.speed * (fly.fast ? 3 : 1));
    }
    fly.vel.lerp(fly.want, 1 - Math.pow(0.0002, dt));
    if (!fly.keys.size && fly.vel.lengthSq() < radius * radius * 1e-6) { fly.vel.set(0, 0, 0); return; }
    keepInRoom(cam.target.addScaledVector(fly.vel, dt));
    if (!drag) shown.at.copy(cam.target);
  }
  function kick() { if (!easeQ) { easeQ = true; easeT = 0; requestAnimationFrame(easeTick); } }
  function easeTick(t) {
    easeQ = false;
    if (!on) return;
    const dt = Math.min(0.05, easeT ? (t - easeT) / 1000 : 0.016);
    easeT = t;
    if (spin && !drag) cam.yaw += dt * 0.25;
    if (flying()) flyStep(dt);
    if (drag) snapShown();
    else {
      const k = 1 - Math.pow(0.0015, dt);
      shown.at.lerp(cam.target, k);
      shown.yaw += turn(shown.yaw, cam.yaw) * k; shown.pitch += (cam.pitch - shown.pitch) * k; shown.dist += (cam.dist - shown.dist) * k;
      if (settled()) snapShown();
    }
    setCamera();
    if (spin || flying() || !settled()) { easeQ = true; requestAnimationFrame(easeTick); } else easeT = 0;
  }
  function place() {
    cam.pitch = Math.max(-1.45, Math.min(1.45, cam.pitch));
    if (!plainSet()) cam.pitch = Math.max(cam.pitch, Math.asin(Math.max(-1, Math.min(1, (floorY() + radius * 0.04 - cam.target.y) / Math.max(cam.dist, 1e-6)))));
    if (drag || !shown.init) { snapShown(); shown.init = true; }
    else if (!settled()) { kick(); return; }
    setCamera();
  }
  function setCamera() {
    const dir = viewDir(shown.yaw, shown.pitch);
    const reach = roomReach(dir, shown.dist, shown.at);
    camera.position.copy(shown.at).addScaledVector(dir, reach);
    if (!garageSet.group && !plainSet()) camera.position.y = Math.max(camera.position.y, floorY() + radius * 0.04);
    const lens = look.fov || baseFov, lensTan = Math.tan(lens * Math.PI / 360), widest = Math.tan(MAX_FOV * Math.PI / 360) / Math.tan(baseFov * Math.PI / 360);
    camera.fov = cam.free ? cam.free : reach < shown.dist - 1e-3 ? Math.min(WIDEST_FOV, Math.atan(lensTan * Math.min(widest, shown.dist / reach)) * 360 / Math.PI) : lens;
    camera.lookAt(shown.at);
    camLight.position.copy(camera.position).addScaledVector(camera.up, radius * 0.03);
    aimRims();
    camLight.distance = radius * 2.5;
    camera.near = Math.max(0.005, Math.min(shown.dist / 200, radius * 0.004), Math.min((reach - radius * 1.1) * 0.5, reach / 50));
    camera.far = Math.max(shown.dist * 20 + radius * 4, radius * 48);
    camera.updateProjectionMatrix();
    clearView();
    pickDirty = true;
    camRender();
  }

  function frame() {
    if (!model) return;
    shadowsDirty = true;
    const box = new T.Box3().setFromObject(model), size = box.getSize(new T.Vector3());
    radius = size.length() / 2 || 1;
    carBox.copy(box);
    box.getCenter(cam.target);
    carCenter.copy(cam.target);
    homeTarget.copy(cam.target); cam.free = false;
    const vh = baseFov * Math.PI / 360, hh = Math.atan(Math.tan(vh) * (camera.aspect || 1));
    cam.dist = homeDist = Math.max(radius / Math.sin(Math.min(vh, hh)) * 0.92, roomHome());
    shown.init = false;
    cam.yaw = homeView().yaw; cam.pitch = homeView().pitch;
    ground.position.set(cam.target.x, box.min.y + 0.002, cam.target.z);
    ground.scale.set(radius * 8, radius * 8, 1);
    stars.position.copy(carCenter); stars.scale.setScalar(radius);
    aimLights();
    bakeContact();
    syncSet();
    place();
  }

  function resize(drawNow) {
    const r = (pre && !on ? stage : wrap).getBoundingClientRect();
    if (drawNow && Math.round(r.width) === Math.round(W) && Math.round(r.height) === Math.round(H)) return;
    W = r.width; H = r.height; dpr = devicePixelRatio || 1;
    if (!W || !H) return;
    renderer.setPixelRatio(dpr);
    renderer.setSize(W, H, false);
    ov.width = Math.round(W * dpr); ov.height = Math.round(H * dpr);
    mirrorRT.setSize(Math.max(1, Math.round(W * dpr / 2)), Math.max(1, Math.round(H * dpr / 2)));
    placeBlendFrame();
    sizeTargets();
    pickRT.setSize(Math.round(W * dpr), Math.round(H * dpr));
    camera.aspect = W / H;
    camera.updateProjectionMatrix();
    pickDirty = true;
    if (!drawNow) { render(); return; }
    shadowsDirty = true;
    frameNow();
  }
  new ResizeObserver(() => { if (on) resize(true); }).observe(wrap);

  const ringBox = wrap.querySelector('.v3rings'), ringLink = wrap.querySelector('.v3rlink');
  const cmBox = wrap.querySelector('.v3cmap'), cmCanvas = wrap.querySelector('.v3cm'), cmColor = wrap.querySelector('.v3cmc'), pkBox = wrap.querySelector('.v3pkx'), pkName = pkBox.querySelector('.v3pkn'), pkLevel = pkBox.querySelector('.v3pkb');
  const CM_X = 4.5, CM_Y = 3.4, CM_HW = 0.1, CM_REACH = 0.1, CM_FIND = 8, CM_SCAN = 5, CM_PAD = 0.3, CM_TALL = 1.25;
  let cmMask = null, cmHover = -1, cmPick = -1;
  function cmKey() { return (lightPartKey() || 'rings') + ':' + cmCanvas.width + 'x' + cmCanvas.height; }
  function cmBuild() {
    const w = cmCanvas.width, h = cmCanvas.height, room = garageSet.ceilingShape && garageSet.ceilingShape(lightPartKey() || 'rings'), shape = room && { f: (u, v, hw) => room.f(-v, u, hw), part: (u, v) => room.part(-v, u) };
    let x0 = 1e9, x1 = -1e9, y0 = 1e9, y1 = -1e9;
    if (shape) for (let y = -CM_SCAN; y <= CM_SCAN; y += 0.04) for (let x = -CM_SCAN; x <= CM_SCAN; x += 0.04) if (shape.f(x, y, CM_HW) <= 0) { x0 = Math.min(x0, x); x1 = Math.max(x1, x); y0 = Math.min(y0, y); y1 = Math.max(y1, y); }
    if (x1 < x0) { x0 = -CM_X; x1 = CM_X; y0 = -CM_Y; y1 = CM_Y; }
    const px = Math.max((x1 - x0 + 2 * CM_PAD) / w, (y1 - y0 + 2 * CM_PAD) / h), ox = (x0 + x1) / 2 - w * px / 2, oy = (y0 + y1) / 2 - h * px / 2;
    const cover = new Float32Array(w * h), part = new Int8Array(w * h).fill(-1);
    if (shape) for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) {
      const x = ox + (i + 0.5) * px, y = oy + (j + 0.5) * px, d = shape.f(x, y, CM_HW), k = j * w + i;
      if (d > CM_REACH) continue;
      cover[k] = Math.max(0, Math.min(1, 0.5 - d / px));
      part[k] = shape.part(x, y);
    }
    cmMask = { key: cmKey(), cover, part, w, h };
  }
  function cmPartAt(e) {
    if (!cmMask) return -1;
    const r = cmCanvas.getBoundingClientRect(), i = Math.floor((e.clientX - r.left) / r.width * cmMask.w), j = Math.floor((e.clientY - r.top) / r.height * cmMask.h);
    const R = Math.round(CM_FIND * cmMask.w / r.width);
    let best = -1, bd = 1e9;
    for (let y = Math.max(0, j - R); y <= Math.min(cmMask.h - 1, j + R); y++) for (let x = Math.max(0, i - R); x <= Math.min(cmMask.w - 1, i + R); x++) {
      const k = y * cmMask.w + x, dd = (x - i) ** 2 + (y - j) ** 2;
      if (cmMask.cover[k] > 0.5 && dd < bd) { bd = dd; best = cmMask.part[k]; }
    }
    return bd <= R * R ? best : -1;
  }
  function drawCeilMap() {
    const lp = lightParts();
    cmBox.classList.toggle('hidden', !lp.names.length);
    if (!lp.names.length || !cmBox.clientWidth) return;
    const dpr = devicePixelRatio || 1, w = Math.round(cmBox.clientWidth * dpr), h = Math.round(w * CM_TALL);
    if (cmCanvas.width !== w || cmCanvas.height !== h) { cmCanvas.width = w; cmCanvas.height = h; }
    if (!cmMask || cmMask.key !== cmKey()) cmBuild();
    const focus = cmPick >= 0 ? cmPick : cmHover;
    const fills = lp.names.map((n, i) => {
      const r = lp.linked ? { color: '#ffffff', level: 1 } : lp.list[i] || { color: '#ffffff', level: 1 }, c = new T.Color(r.color || '#ffffff');
      const lit = (0.3 + 0.7 * Math.min(1, Math.max(0, r.level == null ? 1 : +r.level))) * (focus < 0 || i === focus ? 1 : 0.2);
      return [c.r * 255 * lit, c.g * 255 * lit, c.b * 255 * lit, i === focus];
    });
    const ctx = cmCanvas.getContext('2d'), img = ctx.createImageData(w, h), d = img.data, { cover, part } = cmMask;
    for (let k = 0; k < cover.length; k++) {
      const p = part[k];
      if (p < 0 || !fills[p]) continue;
      const f = fills[p], a = cover[k], o = k * 4;
      if (a <= 0) continue;
      d[o] = f[0]; d[o + 1] = f[1]; d[o + 2] = f[2]; d[o + 3] = a * 255;
    }
    ctx.putImageData(img, 0, 0);
    cmCanvas.style.cursor = cmHover >= 0 ? 'pointer' : '';
    cmCanvas.title = cmHover < 0 ? '' : lp.names[cmHover];
  }
  cmCanvas.addEventListener('pointermove', e => { const p = cmPartAt(e); if (p !== cmHover) { cmHover = p; drawCeilMap(); } });
  cmCanvas.addEventListener('pointerleave', () => { if (cmHover >= 0) { cmHover = -1; drawCeilMap(); } });
  cmCanvas.addEventListener('click', e => {
    const p = cmPartAt(e);
    if (p < 0) return;
    if (lightParts().linked) { ringLink.checked = false; ringLink.dispatchEvent(new Event('change')); }
    const lp = lightParts(), r = lp.list[p] || { color: '#ffffff', level: 1 }, box = cmBox.getBoundingClientRect();
    cmColor.style.left = '0px'; cmColor.style.top = (e.clientY - box.top) + 'px';
    cmColor.value = r.color || '#ffffff';
    pkName.textContent = lp.names[p];
    pkLevel.value = r.level == null ? 1 : r.level;
    pkLevel.dispatchEvent(new KeyboardEvent('keyup', { bubbles: true }));
    cmPick = p;
    cmColor.click();
    const cpk = document.querySelector('.cpk');
    if (cpk && !cpk.classList.contains('hidden')) { pkBox.classList.remove('hidden'); cpk.append(pkBox); }
    drawCeilMap();
  });
  new MutationObserver(() => {
    const cpk = document.querySelector('.cpk');
    if (!cpk || !cpk.classList.contains('hidden') || cmPick < 0) return;
    cmPick = -1;
    pkBox.classList.add('hidden');
    cmBox.after(pkBox);
    drawCeilMap();
  }).observe(document.body, { subtree: true, attributes: true, attributeFilter: ['class'] });
  cmColor.addEventListener('input', () => { if (cmPick >= 0) setRing(cmPick, { color: cmColor.value }); });
  pkLevel.addEventListener('input', () => { if (cmPick >= 0) setRing(cmPick, { level: +pkLevel.value }); });
  new ResizeObserver(() => drawCeilMap()).observe(cmBox);
  const wallSel = wrap.querySelector('.v3walls');
  const FLOOR_NAMES = { original: 'White tiles', 'gloss-white': 'Gloss white', 'gloss-black': 'Gloss black', concrete: 'Polished concrete', 'marble-white': 'White marble', 'marble-black': 'Black marble' };
  const WALL_NAMES = { original: 'White panels', 'paint-white': 'Painted white', 'paint-black': 'Painted black' };
  const lightColor = wrap.querySelector('.v3lc'), lightLevel = wrap.querySelector('.v3lb'), nightBtn = wrap.querySelector('[data-v3=night]'), stripSel = wrap.querySelector('.v3strip'), roomSel = wrap.querySelector('.v3room'), ceilSel = wrap.querySelector('.v3ceil');
  function roomOptions() {
    stripSel.innerHTML = Object.entries(garageSet.strips || {}).map(([k, n]) => '<option value="' + k + '">' + n + '</option>').join('');
    stripSel.parentElement.classList.toggle('hidden', !garageSet.strips || !!garageSet.studio);
    const opts = (ids, names) => (ids || []).map(k => '<option value="' + k + '">' + (names[k] || k) + '</option>').join('');
    roomSel.innerHTML = opts(garageSet.floorIds, FLOOR_NAMES);
    roomSel.parentElement.classList.add('hidden');
    wallSel.innerHTML = opts(garageSet.wallIds, WALL_NAMES);
    wallSel.parentElement.classList.add('hidden');
    ceilSel.innerHTML = Object.entries(garageSet.ceilings || {}).map(([k, n]) => '<option value="' + k + '">' + n + '</option>').join('');
    ceilSel.parentElement.classList.toggle('hidden', !garageSet.ceilings);
    ringBox.classList.toggle('hidden', !garageSet.rings);
    stageUI();
  }
  stripSel.addEventListener('change', () => setStageLights({ strips: stripSel.value }));
  roomSel.addEventListener('change', () => setStageLights({ floor: roomSel.value }));
  wallSel.addEventListener('change', () => setStageLights({ walls: wallSel.value }));
  ceilSel.addEventListener('change', () => setStageLights({ ceiling: ceilSel.value }));
  async function fetchRoom() {
    const r = await A.modelGet(ROOM_KEY);
    roomState = r && !r.error ? r : { state: 'none' };
    roomBuf = null;
    syncSet();
    render();
  }
  roomFail.querySelector('[data-v3=roomretry]').addEventListener('click', async () => {
    roomFail.classList.add('hidden');
    garageSet.failed = false; garageSet.kind = ''; roomBuf = null;
    roomState = await A.modelState(ROOM_KEY);
    if (roomState && (roomState.state === 'available' || roomState.state === 'downloading')) { fetchRoom(); return; }
    syncSet();
    render();
  });
  A.modelState(ROOM_KEY).then(st => {
    roomState = st;
    if (st && (st.state === 'available' || st.state === 'downloading')) fetchRoom();
    syncSet();
    render();
  });
  const sceneSel = wrap.querySelector('.v3scene');
  let sceneLoading = 0;
  sceneSel.addEventListener('change', async () => {
    setChoice = SCENES.includes(sceneSel.value) ? sceneSel.value : 'studio';
    try { localStorage.setItem(SCENE_KEY, setChoice); } catch (e) { }
    const mine = ++sceneLoading, showing = model && !plainSet() && busy.classList.contains('hidden');
    const still = showing ? freezeFrame() : null;
    if (showing) {
      busyTip.classList.add('hidden');
      busyLabel.textContent = setChoice === 'showroom' ? 'Loading the showroom…' : 'Loading the studio…';
      busyBar.classList.remove('on'); busyFill.style.width = '';
      busyShow();
      await paintNow(); await paintNow();
      if (mine !== sceneLoading) return;
    }
    syncSet();
    applyLook();
    if (!showing) { thaw(still); return; }
    const seq = garageSet.seq, until = performance.now() + 30000;
    while (mine === sceneLoading && seq === garageSet.seq && garageSet.kind && !garageSet.group && !garageSet.failed && performance.now() < until) await paintNow();
    render();
    await paintNow(); await paintNow();
    while (mine === sceneLoading && model && (warming || warmedFor !== model) && performance.now() < until) await paintNow();
    if (mine === sceneLoading && model) await Promise.race([warmTask, pause(Math.max(0, until - performance.now()))]);
    await paintNow();
    if (mine === sceneLoading && !busyWait) busyHide(false);
    thaw(still);
  });
  function freezeFrame() {
    try {
      drawFrame();
      const c = document.createElement('canvas');
      c.width = gl.width; c.height = gl.height;
      c.getContext('2d').drawImage(gl, 0, 0);
      Object.assign(c.style, { position: 'absolute', left: gl.offsetLeft + 'px', top: gl.offsetTop + 'px', width: gl.clientWidth + 'px', height: gl.clientHeight + 'px', pointerEvents: 'none', transition: 'opacity 0.3s ease' });
      gl.parentElement.insertBefore(c, gl.nextSibling);
      return c;
    } catch (e) { return null; }
  }
  function thaw(c) {
    if (!c) return;
    requestAnimationFrame(() => requestAnimationFrame(() => { c.style.opacity = '0'; setTimeout(() => c.remove(), 350); }));
  }
  for (const el of [stripSel, roomSel, wallSel, ceilSel, sceneSel]) { el.addEventListener('pointerdown', e => e.stopPropagation()); el.addEventListener('keydown', e => e.stopPropagation()); }
  function stageUI() {
    if (lightColor !== document.activeElement) lightColor.value = stageLights.color;
    lightLevel.value = stageLights.level;
    stripSel.value = stageLights.strips || 'all';
    sceneSel.value = setChoice;
    roomSel.value = stageLights.floor || 'original';
    wallSel.value = stageLights.walls || 'original';
    ceilSel.value = stageLights.ceiling || (garageSet.studio ? 'rings' : 'plain');
    nightBtn.setAttribute('aria-pressed', stageLights.night);
    nightBtn.classList.add('hidden');
    lightLevel.parentElement.classList.toggle('hidden', !garageSet.group);
    wrap.querySelector('.v3light').classList.toggle('v3plain', plainSet());
    wrap.querySelector('.v3plainnote').classList.toggle('hidden', !plainSet());
    const lp = lightParts(), linked = lp.linked, rings = lp.list;
    ringBox.classList.toggle('hidden', !lp.names.length);
    ringLink.checked = linked;
    ringLink.parentElement.classList.toggle('hidden', lp.names.length < 2);
    ringLink.parentElement.querySelector('.v3rlt').textContent = lp.key ? 'Same for all' : 'Same for all rings';
    lightColor.parentElement.classList.toggle('hidden', !garageSet.group || !!garageSet.studio || (!!garageSet.rings && !linked));
    drawCeilMap();
    for (const g of glowParts) g.visible = lightsOn();
  }
  let stageQ = false;
  function setStageLights(t) {
    stageLights = { ...stageLights, ...t };
    if (stageQ) return;
    stageQ = true;
    requestAnimationFrame(() => {
      stageQ = false;
      try { localStorage.setItem(lightsKey(garageSet.kind || setChoice), JSON.stringify(stageLights)); } catch (e) { }
      stageUI();
      applyStageLights();
    });
  }
  lightColor.addEventListener('input', () => setStageLights({ color: lightColor.value }));
  function setPartStore(k, t) {
    const all = { ...(stageLights.parts || {}) };
    all[k] = { ...(all[k] || {}), ...t };
    setStageLights({ parts: all });
  }
  function setRing(i, t) {
    const lp = lightParts();
    if (lp.key) {
      const list = lp.names.map((n, j) => ({ color: stageLights.color, level: 1, ...(lp.list[j] || {}) }));
      list[i] = { ...list[i], ...t };
      setPartStore(lp.key, { list });
      return;
    }
    const rings = (Array.isArray(stageLights.rings) ? stageLights.rings : RING_DEFAULTS()).map(r => ({ ...r }));
    rings[i] = { ...(rings[i] || { color: '#ffffff', level: 1 }), ...t };
    setStageLights({ rings });
  }
  ringLink.addEventListener('change', () => {
    const k = lightPartKey();
    if (k) setPartStore(k, { link: ringLink.checked });
    else if (ringLink.checked) setStageLights({ ringLink: true });
    else {
      const was = Array.isArray(stageLights.rings) ? stageLights.rings : null;
      const fresh = !was || was.every(r => (r.color || '#ffffff') === '#ffffff' && (r.level == null || r.level === 1));
      setStageLights({ ringLink: false, rings: fresh ? [0, 1, 2, 3].map(() => ({ color: stageLights.color, level: 1 })) : was });
    }
  });
  lightLevel.addEventListener('input', () => setStageLights({ level: +lightLevel.value }));
  nightBtn.addEventListener('click', () => setStageLights({ night: !stageLights.night }));
  const viewSel = wrap.querySelector('.v3view');
  const VIEWS = { front3: [0.97, 0.12, 1], side: [0, 0.06, 1], rear3: [-0.97, 0.12, 1], front: [Math.PI / 2, 0.08, 1], top: [0.6, 1.25, 1.05] };
  viewSel.addEventListener('change', () => {
    const v = VIEWS[viewSel.value];
    viewSel.value = '';
    if (!v || !model) return;
    cam.free = false; cam.target.copy(homeTarget);
    cam.yaw = shown.yaw + turn(shown.yaw, v[0]); cam.pitch = v[1]; cam.dist = homeDistNow() * v[2];
    place();
  });
  wrap.querySelector('[data-v3=home]').addEventListener('click', recenter);
  wrap.querySelectorAll('[data-v3cam]').forEach(b => b.addEventListener('click', () => { viewSel.value = b.dataset.v3cam; viewSel.dispatchEvent(new Event('change')); }));
  wrap.querySelectorAll('[data-v3center]').forEach(b => b.addEventListener('click', recenter));
  const aimTarget = () => { const s = A.sels(), d = s.filter(l => l.decal); return d.length === 1 && !d[0].hidden && !d[0].locked && s.every(l => l === d[0] || A.carrierOf(l) === d[0]) ? d[0] : null; };
  let faceCam = localStorage.getItem('v3FaceView') !== '0';
  function setFaceCam(on) {
    faceCam = !!on;
    localStorage.setItem('v3FaceView', faceCam ? '1' : '0');
    const L = aimTarget();
    if (L) aimDecal(L);
  }
  const camLightBox = wrap.querySelector('.v3clon');
  const CAM_LIGHT = 0.9, camLevelBox = wrap.querySelector('.v3cl');
  let camLit = false, camLevel = (() => { try { const v = parseFloat(localStorage.getItem('liveryshop-camlight-level')); return v >= 0.2 && v <= 2 ? v : 1; } catch (e) { return 1; } })();
  camLevelBox.value = camLevel;
  function showCamLight(lit) { camLit = lit; camLight.intensity = lit ? CAM_LIGHT * camLevel : 0; camLightBox.checked = lit; camLevelBox.disabled = !lit; }
  camLevelBox.addEventListener('input', () => {
    camLevel = +camLevelBox.value;
    try { localStorage.setItem('liveryshop-camlight-level', String(camLevel)); } catch (e) { }
    showCamLight(camLit);
    render();
  });
  camLightBox.addEventListener('change', () => {
    const lit = camLightBox.checked;
    showCamLight(lit);
    try { localStorage.setItem('liveryshop-camlight', lit ? '1' : ''); } catch (e) { }
    render();
  });
  try { showCamLight(!!localStorage.getItem('liveryshop-camlight')); } catch (e) { }
  const spinBtn = wrap.querySelector('[data-v3=spin]');
  spinBtn.addEventListener('click', () => {
    spin = !spin;
    spinBtn.setAttribute('aria-pressed', spin);
    if (spin && model) { cam.free = false; cam.target.copy(homeTarget); cam.pitch = homeView().pitch; cam.dist = homeDistNow(); place(); }
    if (spin && !easeQ) { easeQ = true; easeT = 0; requestAnimationFrame(easeTick); }
  });
  wrap.querySelector('[data-v3=shot]').addEventListener('click', () => shotAsk());
  for (const el of [viewSel]) { el.addEventListener('pointerdown', e => e.stopPropagation()); el.addEventListener('keydown', e => e.stopPropagation()); }
  const lightBox = wrap.querySelector('.v3light'), lightBtn = wrap.querySelector('[data-v3=light]');
  function lightUI() {
    lightBox.classList.add('instage');
    wrap.querySelector('.v3refl').classList.toggle('hidden', !!(garageSet.group && garageSet.filmic));
    wrap.querySelector('.v3bar').classList.add('instage');
    stageUI();
    for (const el of lightBox.querySelectorAll('[data-l]')) {
      if (el === document.activeElement && el.type !== 'range') continue;
      const v = look[el.dataset.l];
      if (el.type === 'checkbox') el.checked = !!v; else el.value = v;
    }
  }
  lightBtn.addEventListener('click', () => { const open = lightBox.classList.toggle('hidden') === false; lightBtn.setAttribute('aria-pressed', open); if (open) checkBlender(); });
  lightBox.addEventListener('input', e => {
    const el = e.target, k = el.dataset && el.dataset.l;
    if (!k) return;
    look = { ...look, [k]: +el.value };
    if (lookQ) return;
    lookQ = true;
    requestAnimationFrame(() => {
      lookQ = false;
      if (k === 'fov') {
        if (cam.free) cam.free = look.fov;
        try { localStorage.setItem('liveryshop-scene', JSON.stringify(look)); } catch (e) { }
        setCamera();
        return;
      }
      applyLook();
    });
  });
  let lookQ = false;
  for (const el of [lightBox]) { el.addEventListener('pointerdown', e => e.stopPropagation()); el.addEventListener('keydown', e => e.stopPropagation()); }

  // Faster 3D keeps the car's paint texture at the sheet size (a quarter of the memory and upload work of the
  // 2x brush resolution); saved pictures still render it at full resolution.
  const paintHiNow = () => !!A.paintHi && A.PR > 1;
  const texK = () => paintHiNow() ? A.PR : 1;
  const bc = document.createElement('canvas'), bx = bc.getContext('2d');
  let baseOk = false;
  for (const c of [tc, bc]) c.addEventListener('contextrestored', () => { baseOk = false; texDirty = true; render(); });
  function paintTexture(design = true, r = null) {
    const K = texK();
    if (bc.width !== tc.width || bc.height !== tc.height) { bc.width = tc.width; bc.height = tc.height; baseOk = false; }
    if (!baseOk) { design = true; r = null; }
    const [x0, y0, x1, y1] = r || [0, 0, tc.width, tc.height], w = x1 - x0, h = y1 - y0;
    if (design) {
      bx.save();
      bx.setTransform(1, 0, 0, 1, 0, 0);
      bx.beginPath(); bx.rect(x0, y0, w, h); bx.clip();
      bx.clearRect(x0, y0, w, h);
      bx.imageSmoothingQuality = 'high';
      if (paintHiNow()) A.paintHi(bx, A.finView() ? 'spec' : 'color'); else A.paint(bx, A.finView() ? 'spec' : 'color');
      bx.setTransform(K, 0, 0, K, 0, 0);
      if (A.tpl.show && !shooting) A.drawTpl(bx, 1);
      else if (shooting && A.carDecals) A.carDecals(bx);
      bx.restore();
      baseOk = true;
    }
    tx.save();
    tx.setTransform(1, 0, 0, 1, 0, 0);
    tx.beginPath(); tx.rect(x0, y0, w, h); tx.clip();
    tx.clearRect(x0, y0, w, h);
    tx.drawImage(bc, x0, y0, w, h, x0, y0, w, h);
    tx.setTransform(K, 0, 0, K, 0, 0);
    if (!shooting) A.overlay3d(tx, viewK());
    tx.restore();
  }
  const patch = document.createElement('canvas'), patchTex = new T.CanvasTexture(patch), patchAt = new T.Vector2();
  function refreshArea(b, design = true) {
    const K = texK();
    if (tc.width !== A.S() * K) { refreshTexture(); return; }
    const x0 = Math.max(0, Math.floor(b[0] * K) - 2), y0 = Math.max(0, Math.floor(b[1] * K) - 2), x1 = Math.min(tc.width, Math.ceil(b[2] * K) + 2), y1 = Math.min(tc.height, Math.ceil(b[3] * K) + 2);
    if (x1 <= x0 || y1 <= y0) return;
    paintTexture(design, [x0, y0, x1, y1]);
    if (design) paintSpec(b);
    if (uploadArea(x0, y0, x1, y1)) return;
    patch.width = x1 - x0; patch.height = y1 - y0;
    patch.getContext('2d', { willReadFrequently: true }).drawImage(tc, x0, y0, x1 - x0, y1 - y0, 0, 0, x1 - x0, y1 - y0);
    patchAt.set(x0, y0);
    const part = renderer.capabilities.isWebGL2 && tex.generateMipmaps && tex.mipmapsAutoUpdate;
    if (part) tex.mipmapsAutoUpdate = false;
    renderer.copyTextureToTexture(patchTex, tex, null, patchAt);
    if (part) { tex.mipmapsAutoUpdate = true; mipPatch(x0, y0, x1, y1); }
  }
  function uploadArea(x0, y0, x1, y1) {
    const t = renderer.capabilities.isWebGL2 && renderer.properties.get(tex).__webglTexture;
    if (!t) return false;
    const g = glc;
    renderer.state.bindTexture(g.TEXTURE_2D, t);
    g.pixelStorei(g.UNPACK_FLIP_Y_WEBGL, false);
    g.pixelStorei(g.UNPACK_PREMULTIPLY_ALPHA_WEBGL, false);
    g.pixelStorei(g.UNPACK_ALIGNMENT, 4);
    g.pixelStorei(g.UNPACK_SKIP_PIXELS, x0);
    g.pixelStorei(g.UNPACK_SKIP_ROWS, y0);
    g.texSubImage2D(g.TEXTURE_2D, 0, x0, y0, x1 - x0, y1 - y0, g.RGBA, g.UNSIGNED_BYTE, tc);
    g.pixelStorei(g.UNPACK_SKIP_PIXELS, 0);
    g.pixelStorei(g.UNPACK_SKIP_ROWS, 0);
    if (tex.generateMipmaps) mipPatch(x0, y0, x1, y1);
    return true;
  }
  // copyTextureToTexture rebuilds the whole mip chain (all of a 4096² texture every dab); this halves only the
  // changed patch down each level with a linear blit, which is the same 2x2 average generateMipmap makes.
  const glc = renderer.getContext();
  let mipFbs = null;
  gl.addEventListener('webglcontextrestored', () => { mipFbs = null; pickPbo = null; pickAsync = null; motionFence = null; }, false);
  function mipPatch(x0, y0, x1, y1) {
    const t = renderer.properties.get(tex).__webglTexture;
    if (!t) return;
    if (!mipFbs) mipFbs = [glc.createFramebuffer(), glc.createFramebuffer()];
    const g = glc, rb = g.getParameter(g.READ_FRAMEBUFFER_BINDING), db = g.getParameter(g.DRAW_FRAMEBUFFER_BINDING), sc = g.isEnabled(g.SCISSOR_TEST);
    if (sc) g.disable(g.SCISSOR_TEST);
    g.bindFramebuffer(g.READ_FRAMEBUFFER, mipFbs[0]);
    g.bindFramebuffer(g.DRAW_FRAMEBUFFER, mipFbs[1]);
    let w = tc.width, h = tc.height;
    x0 &= ~1; y0 &= ~1;
    for (let l = 1; w > 1 || h > 1; l++) {
      const pw = w, ph = h;
      w = Math.max(1, w >> 1); h = Math.max(1, h >> 1);
      x0 >>= 1; y0 >>= 1; x1 = Math.min(w, (x1 + 1) >> 1); y1 = Math.min(h, (y1 + 1) >> 1);
      g.framebufferTexture2D(g.READ_FRAMEBUFFER, g.COLOR_ATTACHMENT0, g.TEXTURE_2D, t, l - 1);
      g.framebufferTexture2D(g.DRAW_FRAMEBUFFER, g.COLOR_ATTACHMENT0, g.TEXTURE_2D, t, l);
      g.blitFramebuffer(x0 * 2, y0 * 2, Math.min(pw, x1 * 2), Math.min(ph, y1 * 2), x0, y0, x1, y1, g.COLOR_BUFFER_BIT, g.LINEAR);
    }
    g.framebufferTexture2D(g.READ_FRAMEBUFFER, g.COLOR_ATTACHMENT0, g.TEXTURE_2D, null, 0);
    g.framebufferTexture2D(g.DRAW_FRAMEBUFFER, g.COLOR_ATTACHMENT0, g.TEXTURE_2D, null, 0);
    g.bindFramebuffer(g.READ_FRAMEBUFFER, rb);
    g.bindFramebuffer(g.DRAW_FRAMEBUFFER, db);
    if (sc) g.enable(g.SCISSOR_TEST);
  }
  function refreshTexture() {
    motionQuiet = Math.max(motionQuiet, performance.now() + 500); motionN = 0; motionLag = 0;
    const S = A.S();
    const K = texK();
    if (tc.width !== S * K) { tc.width = tc.height = S * K; }
    paintTexture();
    texFresh = !shooting;
    const f = A.finish();
    bodyMat.metalness = f[0] / 255;
    bodyMat.roughness = Math.max(0.04, f[1] / 255);
    bodyMat.clearcoat = A.finView() ? 0 : Math.max(0.001, (1 - f[2] / 255) * Math.max(0, Math.min(1, 1.4 - f[1] / 90)));
    bodyMat.specularIntensity = 1 - bodyMat.clearcoat;
    paintSpec();
    // A whole-sheet repaint goes up the same way a dragged area does once the texture exists at this size: letting
    // three.js re-upload the canvas took about 24 ms a frame at 4096², which made every slider step, colour change or
    // nudge with the 3D view open run at about 27 frames a second.
    const made = renderer.properties.get(tex), w = tc.width, h = tc.height;
    if (!(made.__webglTexture && texUp[0] === w && texUp[1] === h && texUp[2] === tex.version && uploadArea(0, 0, w, h))) { tex.needsUpdate = true; texUp[0] = w; texUp[1] = h; texUp[2] = tex.version; }
  }
  const texUp = [0, 0, -1];

  const hdrOpt = { type: renderer.capabilities.isWebGL2 ? T.HalfFloatType : T.UnsignedByteType, minFilter: T.LinearFilter, magFilter: T.LinearFilter };
  const bloomLevels = [0, 1, 2, 3, 4].map(() => ({ a: RT(1, 1, hdrOpt), b: RT(1, 1, { ...hdrOpt, depthBuffer: false }) }));
  const streakA = RT(1, 1, { ...hdrOpt, depthBuffer: false }), streakB = RT(1, 1, { ...hdrOpt, depthBuffer: false });
  const glowBlack = new T.MeshBasicMaterial({ color: 0x000000, side: T.DoubleSide });
  function markGlow(group) {
    const list = [];
    group.traverse(o => {
      const m = o.isMesh && o.material;
      if (m && (o.userData.glow || (m.isMeshBasicMaterial && Math.max(m.color.r, m.color.g, m.color.b) > 1.05))) { o.layers.enable(1); list.push(o); }
    });
    garageSet.glowMeshes = list;
    garageSet.addedGlow = list.filter(o => o.material.blending === T.AdditiveBlending);
    return list.length > 0;
  }
  const postQuadVS = 'varying vec2 vU;void main(){vU=uv;gl_Position=vec4(position.xy,0.0,1.0);}';
  const brightMat = new T.ShaderMaterial({ uniforms: { tColor: { value: null } }, depthTest: false, depthWrite: false, blending: T.NoBlending, vertexShader: postQuadVS,
    fragmentShader: 'uniform sampler2D tColor;varying vec2 vU;void main(){vec4 c=texture2D(tColor,vU);float l=max(c.r,max(c.g,c.b));gl_FragColor=vec4(c.rgb*smoothstep(0.72,1.0,l),1.0);}' });
  const downMat = new T.ShaderMaterial({ uniforms: { src: { value: null }, px: { value: new T.Vector2() } }, depthTest: false, depthWrite: false, blending: T.NoBlending, vertexShader: postQuadVS,
    fragmentShader: 'uniform sampler2D src;uniform vec2 px;varying vec2 vU;void main(){vec3 s=texture2D(src,vU+vec2(-px.x,-px.y)).rgb+texture2D(src,vU+vec2(px.x,-px.y)).rgb+texture2D(src,vU+vec2(-px.x,px.y)).rgb+texture2D(src,vU+vec2(px.x,px.y)).rgb;gl_FragColor=vec4(min(s*0.25,vec3(24.0)),1.0);}' });
  const bloomBlurMat = new T.ShaderMaterial({ uniforms: { src: { value: null }, dir: { value: new T.Vector2() } }, depthTest: false, depthWrite: false, blending: T.NoBlending, vertexShader: postQuadVS,
    fragmentShader: 'uniform sampler2D src;uniform vec2 dir;varying vec2 vU;void main(){vec3 s=texture2D(src,vU).rgb*0.227+(texture2D(src,vU+dir).rgb+texture2D(src,vU-dir).rgb)*0.195+(texture2D(src,vU+dir*2.0).rgb+texture2D(src,vU-dir*2.0).rgb)*0.122+(texture2D(src,vU+dir*3.0).rgb+texture2D(src,vU-dir*3.0).rgb)*0.054+(texture2D(src,vU+dir*4.0).rgb+texture2D(src,vU-dir*4.0).rgb)*0.016;gl_FragColor=vec4(s,1.0);}' });
  const postQuad = new T.Mesh(new T.PlaneGeometry(2, 2), brightMat);
  postQuad.frustumCulled = false;
  const postScene = new T.Scene();
  postScene.add(postQuad);
  function quadPass(mat, target) { postQuad.material = mat; renderer.setRenderTarget(target); renderer.render(postScene, quadCam); }
  const ssrGeoRT = new T.WebGLRenderTarget(1, 1, { type: T.HalfFloatType, minFilter: T.NearestFilter, magFilter: T.NearestFilter });
  ssrGeoRT.depthTexture = new T.DepthTexture(1, 1);
  ssrGeoRT.depthTexture.type = T.FloatType;
  const ssrOutRT = new T.WebGLRenderTarget(1, 1, { type: T.HalfFloatType, depthBuffer: false });
  const ssrCarMeshes = new Set();
  const ssrGloss = { value: 0 }, ssrSpecOn = { value: 0 };
  const ssrGeoMat = new T.ShaderMaterial({
    uniforms: { gloss: ssrGloss, specOn: ssrSpecOn, specMap: { value: specTex } }, side: T.DoubleSide,
    vertexShader: 'varying vec3 vN;varying vec2 vUv;void main(){vN=normalize(normalMatrix*normal);vUv=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0);}',
    fragmentShader: 'uniform float gloss,specOn;uniform sampler2D specMap;varying vec3 vN;varying vec2 vUv;void main(){vec3 n=normalize(vN)*(gl_FrontFacing?1.0:-1.0);float g=gloss;if(specOn>0.5){vec4 sp=texture2D(specMap,vUv);float coat=(1.0-sp.b)*clamp(1.4-sp.g*255.0/90.0,0.0,1.0);float rough=coat>0.3?0.06:max(0.04,sp.g);g=sp.r>0.5?0.0:clamp(1.0-rough/0.25,0.0,1.0)*(coat>0.3?1.0:0.6);}gl_FragColor=vec4(n*0.5+0.5,g);}'
  });
  ssrGeoMat.onBeforeRender = (r, sc, c, g, obj) => {
    let k = -1;
    if (ssrCarMeshes.has(obj)) {
      k = 0;
      const m = obj.material;
      if (obj.userData.wheelPart) k = 0;
      else if (obj.userData.glass || (m && m.userData && m.userData.glass)) k = 1;
      else if (m && !(m.metalness > 0.5)) {
        const rough = m.clearcoat > 0.3 ? m.clearcoatRoughness : (m.roughnessMap ? 1 : m.roughness);
        k = Math.max(0, Math.min(1, 1 - rough / 0.25)) * (m.clearcoat > 0.3 ? 1 : 0.6);
      }
    }
    ssrGloss.value = k;
    ssrSpecOn.value = obj.material === bodyMat && k >= 0 && !obj.userData.wheelPart && !obj.userData.glass && paintSpecU.carSpecOn.value > 0.5 ? 1 : 0;
    ssrGeoMat.uniformsNeedUpdate = true;
  };
  const ssrMat = new T.ShaderMaterial({
    uniforms: { tColor: { value: null }, tLights: { value: null }, lightsOn: { value: 0 }, tGeo: { value: ssrGeoRT.texture }, tDepth: { value: ssrGeoRT.depthTexture }, tEnv: { value: null }, envOn: { value: 0 }, proj: { value: new T.Matrix4() }, projInv: { value: new T.Matrix4() }, viewInv: { value: new T.Matrix4() }, strength: { value: 1 }, ...envBoxU },
    depthTest: false, depthWrite: false, blending: T.NoBlending, vertexShader: postQuadVS,
    fragmentShader: 'uniform sampler2D tColor, tLights, tGeo, tDepth;uniform samplerCube tEnv;uniform float lightsOn, envOn, strength, envBoxOn;uniform mat4 proj, projInv, viewInv;uniform vec3 envBoxMin, envBoxMax, envCap;uniform vec2 texel;varying vec2 vU;'
      + 'vec3 viewAt(vec2 uv){float d=texture2D(tDepth,uv).r;vec4 p=projInv*vec4(uv*2.0-1.0,d*2.0-1.0,1.0);return p.xyz/p.w;}'
      + 'vec3 envBoxDir(vec3 p,vec3 d){vec3 sd=mix(vec3(1.0),sign(d),step(1e-5,abs(d)));vec3 inv=sd/max(abs(d),vec3(1e-5));vec3 tf=max((envBoxMin-p)*inv,(envBoxMax-p)*inv);float t=max(min(min(tf.x,tf.y),tf.z),0.0);return normalize(p+d*t-envCap);}'
      + 'void main(){vec4 base=texture2D(tColor,vU);vec4 g=texture2D(tGeo,vU);if(g.a<0.02){gl_FragColor=base;return;}'
      + 'vec3 P=viewAt(vU);float z0=P.z;float edge=max(max(abs(viewAt(vU+vec2(texel.x,0.0)).z-z0),abs(viewAt(vU-vec2(texel.x,0.0)).z-z0)),max(abs(viewAt(vU+vec2(0.0,texel.y)).z-z0),abs(viewAt(vU-vec2(0.0,texel.y)).z-z0)));'
      + 'if(edge>0.02*abs(z0)){gl_FragColor=base;return;}'
      + 'vec3 N=normalize(g.xyz*2.0-1.0);vec3 V=normalize(-P);vec3 R=reflect(-V,N);'
      + 'if(R.z>0.3){gl_FragColor=base;return;}'
      + 'float stepLen=0.04;vec3 q=P+N*0.01;vec2 hit=vec2(-1.0);float travel=0.0;float gap=1.0;'
      + 'for(int i=0;i<56;i++){q+=R*stepLen;travel+=stepLen;stepLen*=1.07;vec4 c=proj*vec4(q,1.0);vec2 uv=c.xy/c.w*0.5+0.5;if(uv.x<0.0||uv.y<0.0||uv.x>1.0||uv.y>1.0||c.w<0.0)break;'
      + 'float sz=viewAt(uv).z;float diff=sz-q.z;if(travel>0.08&&diff>0.0&&diff<max(0.06,stepLen*1.5)){vec3 lo=q-R*stepLen,hi=q;for(int j=0;j<6;j++){vec3 m=(lo+hi)*0.5;vec4 cm=proj*vec4(m,1.0);vec2 um=cm.xy/cm.w*0.5+0.5;if(viewAt(um).z-m.z>0.0)hi=m;else lo=m;}vec4 ch=proj*vec4(hi,1.0);hit=ch.xy/ch.w*0.5+0.5;vec4 gh=texture2D(tGeo,hit);gap=abs(viewAt(hit).z-hi.z);if(gh.a<0.0||dot(normalize(gh.xyz*2.0-1.0),R)>0.2)hit=vec2(-1.0);break;}}'
      + 'if(hit.x<0.0){gl_FragColor=base;return;}'
      + 'vec2 e=min(hit,1.0-hit);float conf=smoothstep(0.0,0.08,min(e.x,e.y))*(1.0-smoothstep(-0.1,0.3,R.z))*smoothstep(0.3,1.5,travel)*(1.0-smoothstep(0.01,0.04,gap));'
      + 'vec3 hc=texture2D(tColor,hit).rgb+(lightsOn>0.5?texture2D(tLights,hit).rgb:vec3(0.0));vec3 Rw=normalize((viewInv*vec4(R,0.0)).xyz);vec3 Pw=(viewInv*vec4(P,1.0)).xyz;'
      + 'vec3 ec=vec3(0.0);if(envOn>0.5){vec3 d=envBoxOn>0.5?envBoxDir(Pw,Rw):Rw;ec=textureLod(tEnv,d,0.5).rgb;}'
      + 'float nv=clamp(dot(N,V),0.0,1.0);float F=0.04+0.96*pow(1.0-nv,5.0);'
      + 'gl_FragColor=vec4(max(base.rgb+(hc-ec)*F*g.a*conf*strength,vec3(0.0)),base.a);}'
  });
  function ssrPass(src) {
    const env = scene.environment;
    ssrCarMeshes.clear();
    if (model) model.traverse(o => { if (o.isMesh) ssrCarMeshes.add(o); });
    const keepBg = scene.background, keepSetBg = setScene.background, keepClear = renderer.getClearColor(new T.Color()), keepAlpha = renderer.getClearAlpha();
    scene.overrideMaterial = ssrGeoMat; setScene.overrideMaterial = ssrGeoMat; scene.background = null; setScene.background = null;
    renderer.setRenderTarget(ssrGeoRT);
    renderer.setClearColor(0x000000, 0);
    renderer.autoClear = false;
    renderer.clear();
    renderer.render(setScene, camera);
    showPreviewParts(false);
    renderer.render(scene, camera);
    showPreviewParts(true);
    renderer.autoClear = true;
    scene.overrideMaterial = null; setScene.overrideMaterial = null; scene.background = keepBg; setScene.background = keepSetBg;
    renderer.setClearColor(keepClear, keepAlpha);
    const u = ssrMat.uniforms;
    u.tColor.value = src.texture;
    u.tLights.value = lightsRT.texture; u.lightsOn.value = lightsFresh ? 1 : 0;
    u.tEnv.value = env && env.isCubeTexture ? env : null;
    u.envOn.value = u.tEnv.value ? 1 : 0;
    u.proj.value.copy(camera.projectionMatrix); u.projInv.value.copy(camera.projectionMatrixInverse); u.viewInv.value.copy(camera.matrixWorld);
    u.strength.value = garageSet.carSpec || 1;
    if (!u.texel) u.texel = { value: new T.Vector2() };
    u.texel.value.set(1 / ssrGeoRT.width, 1 / ssrGeoRT.height);
    quadPass(ssrMat, ssrOutRT);
    return ssrOutRT;
  }
  const dofRT = RT(1, 1, { samples: 4, generateMipmaps: true, minFilter: T.LinearMipmapLinearFilter });
  dofRT.texture.colorSpace = T.SRGBColorSpace;
  dofRT.texture.internalFormat = 'RGBA8';
  const hdrRT = RT(1, 1, { samples: 4, type: T.HalfFloatType });
  const lightsRT = RT(1, 1, { samples: 4, type: T.HalfFloatType });
  const lightsDepth = new T.MeshBasicMaterial({ colorWrite: false, side: T.DoubleSide });
  let lightsFresh = false, lightsAll = false;
  const blankTone = new T.Data3DTexture(new Uint8Array(4), 1, 1, 1);
  blankTone.needsUpdate = true;
  function toneTable(t) {
    const raw = atob(t.data), n = t.n, rgba = new Uint8Array(n * n * n * 4);
    for (let i = 0, j = 0; i < raw.length; i += 3, j += 4) { rgba[j] = raw.charCodeAt(i); rgba[j + 1] = raw.charCodeAt(i + 1); rgba[j + 2] = raw.charCodeAt(i + 2); rgba[j + 3] = 255; }
    const tex = new T.Data3DTexture(rgba, n, n, n);
    tex.format = T.RGBAFormat; tex.type = T.UnsignedByteType;
    tex.minFilter = tex.magFilter = T.LinearFilter;
    tex.wrapS = tex.wrapT = tex.wrapR = T.ClampToEdgeWrapping;
    tex.unpackAlignment = 1;
    tex.needsUpdate = true;
    return { tex, n, lo: t.lo, hi: t.hi };
  }
  const toneMat = new T.ShaderMaterial({ uniforms: { src: { value: null }, lights: { value: null }, lightsOn: { value: 0 }, exposure: { value: 1 }, lut: { value: blankTone }, lutOn: { value: 0 }, lutLo: { value: -12 }, lutHi: { value: 10 }, lutN: { value: 33 } }, depthTest: false, depthWrite: false, blending: T.NoBlending, vertexShader: postQuadVS,
    fragmentShader: 'precision highp sampler3D;uniform sampler2D src,lights;uniform float lightsOn,exposure;uniform sampler3D lut;uniform float lutOn,lutLo,lutHi,lutN;varying vec2 vU;'
      + 'vec3 table(vec3 x){vec3 t=clamp((log2(max(x,vec3(exp2(lutLo))))-lutLo)/(lutHi-lutLo),0.0,1.0)*(lutN-1.0)/lutN+0.5/lutN;return texture(lut,vec3(t.r,t.b,t.g)).rgb;}'
      + 'float filmic(float x){float t=(clamp(log2(max(x,1e-6)),-11.0,4.0)+3.5)/7.5;float y=((((((-0.496356*t+0.606281)*t+1.336041)*t-1.193663)*t-1.497628)*t+0.767292)*t+1.155027)*t+0.333220;return clamp(y,0.0,1.0);}'
      + 'vec3 toLin(vec3 c){return mix(c/12.92,pow((c+0.055)/1.055,vec3(2.4)),step(0.04045,c));}vec3 toSrgb(vec3 c){return mix(c*12.92,1.055*pow(c,vec3(1.0/2.4))-0.055,step(0.0031308,c));}'
      + 'vec3 hueFilmic(vec3 x){float m=max(max(x.r,x.g),x.b);return m>0.0?toSrgb(x*(toLin(vec3(filmic(m))).r/m)):vec3(0.0);}'
      + 'vec3 toneOf(vec3 x){x*=exposure;return lutOn>0.5?table(x):hueFilmic(x);}'
      + 'void main(){vec4 c=texture2D(src,vU);vec3 o=toneOf(c.rgb);if(lightsOn>0.5){vec4 g=texture2D(lights,vU);float a=min(g.a,1.0);if(a>0.001)o=mix(o,toneOf(c.rgb+g.rgb/a),a);}gl_FragColor=vec4(o,c.a);}' });
  const eye = { paintAt: 0 };
  const dofDepthRT = RT(1, 1, { minFilter: T.NearestFilter, magFilter: T.NearestFilter });
  const dofDepthMat = new T.MeshDepthMaterial({ depthPacking: T.RGBADepthPacking, side: T.DoubleSide });
  const dofUni = { b0: { value: bloomLevels[0].a.texture }, b1: { value: bloomLevels[1].a.texture }, b2: { value: bloomLevels[2].a.texture }, b3: { value: bloomLevels[3].a.texture }, b4: { value: bloomLevels[4].a.texture }, tStreak: { value: streakA.texture }, film: { value: 0 }, toe: { value: 0 }, vignette: { value: 0 }, seed: { value: 0 }, glow: { value: 0 }, bloomK: { value: new T.Vector2(1, 1) }, tColor: { value: dofRT.texture }, tDepth: { value: dofDepthRT.texture }, res: { value: new T.Vector2(1, 1) }, focus: { value: 5 }, range: { value: 2 }, maxBlur: { value: 8 }, near: { value: 0.1 }, far: { value: 100 } };
  const dofScene = new T.Scene();
  const dofQuad = new T.Mesh(new T.PlaneGeometry(2, 2), new T.ShaderMaterial({
    uniforms: dofUni, depthTest: false, depthWrite: false, blending: T.NoBlending,
    vertexShader: 'varying vec2 vU;void main(){vU=uv;gl_Position=vec4(position.xy,0.0,1.0);}',
    fragmentShader: '#include <packing>\nuniform sampler2D tColor;uniform sampler2D tDepth;uniform vec2 res;uniform float focus;uniform float range;uniform float maxBlur;uniform float near;uniform float far;uniform sampler2D b0;uniform sampler2D b1;uniform sampler2D b2;uniform sampler2D b3;uniform sampler2D b4;uniform sampler2D tStreak;uniform float film;uniform float toe;uniform float vignette;uniform float seed;uniform float glow;uniform vec2 bloomK;varying vec2 vU;\n'
      + 'float hash(vec2 p){return fract(sin(dot(p,vec2(12.9898,78.233))+seed)*43758.5453);}\n'
      + 'float viewZ(vec2 uv){return -perspectiveDepthToViewZ(unpackRGBAToDepth(texture2D(tDepth,uv)),near,far);}\n'
      + 'float cocAt(float z){float zn=max(focus-range,near*4.0),zf=focus+range;float b=z>zf?1.0-zf/z:z<zn?zn/z-1.0:0.0;return (1.0-exp(-b*4.0))*1.3*maxBlur;}\n'
      + 'void main(){float z0=viewZ(vU);float c0=cocAt(z0);vec4 sum=textureLod(tColor,vU,0.0);float wsum=1.0;'
      + 'if(c0>0.5){float lod=max(0.0,log2(c0*0.26)+0.5);for(int i=1;i<48;i++){float r=sqrt(float(i)/48.0)*c0;float a=float(i)*2.39996;vec2 uv=vU+vec2(cos(a),sin(a))*r/res;float zs=viewZ(uv);float cs=cocAt(zs);if(zs>z0)cs=min(cs,c0);float w=smoothstep(r-1.0,r+1.0,cs);sum+=textureLod(tColor,uv,lod)*w;wsum+=w;}}'
      + 'vec4 o=sum/wsum;vec3 h=(texture2D(b0,vU).rgb*0.35+texture2D(b1,vU).rgb*0.55)*bloomK.x+(texture2D(b2,vU).rgb*0.75+texture2D(b3,vU).rgb*0.9+texture2D(b4,vU).rgb*1.0)*bloomK.y;'
      + 'h+=texture2D(tStreak,vU).rgb*vec3(0.7,0.82,1.0)*(0.25+film*0.9);vec3 b=(vec3(1.0)-exp(-h*glow*0.55))*1.15;o.rgb=o.rgb+b*(vec3(1.0)-o.rgb*0.6);'
      + 'if(film>0.0){vec3 c=clamp(o.rgb,0.0,1.0);float l=dot(c,vec3(0.2126,0.7152,0.0722));c=mix(c,c*c*(3.0-2.0*c),film*0.55);'
      + 'c*=mix(vec3(1.0),mix(vec3(0.9,0.98,1.06),vec3(1.05,1.0,0.94),smoothstep(0.15,0.75,l)),film*0.7);'
      + 'vec2 q=(vU-0.5)*vec2(res.x/res.y,1.0);c*=1.0-film*0.6*smoothstep(0.35,1.15,length(q));'
      + 'c+=(hash(floor(vU*res))-0.5)*0.008*film;o.rgb=c;}'
      + 'if(toe>0.0){vec3 c=clamp(o.rgb,0.0,1.0);float m=max(max(c.r,c.g),c.b);float f=mix(m+(m*m*(3.0-2.0*m)-m)*0.45,m,smoothstep(0.3,0.6,m));o.rgb=mix(o.rgb,m>0.0?c*(f/m):c,toe);}'
      + 'if(vignette>0.0){vec2 q=(vU-0.5)*vec2(res.x/res.y,1.0);o.rgb*=1.0-vignette*smoothstep(0.35,1.15,length(q));}'
      + 'o.rgb+=(fract(sin(dot(gl_FragCoord.xy,vec2(12.9898,78.233)))*43758.5453)-0.5)/255.0;'
      + 'o.a=max(o.a,min(1.0,max(b.r,max(b.g,b.b))));gl_FragColor=o;}'
  }));
  dofQuad.frustumCulled = false;
  dofScene.add(dofQuad);
  function sizeTargets() {
    const sd = renderer.getPixelRatio();
    dofRT.setSize(Math.max(1, Math.round(W * sd)), Math.max(1, Math.round(H * sd)));
    if (hdrRT) hdrRT.setSize(dofRT.width, dofRT.height);
    lightsRT.setSize(dofRT.width, dofRT.height);
    ssrOutRT.setSize(dofRT.width, dofRT.height);
    ssrGeoRT.setSize(dofRT.width, dofRT.height);
    dofDepthRT.setSize(dofRT.width, dofRT.height);
    let bw = Math.max(1, Math.round(W * sd / 2)), bh = Math.max(1, Math.round(H * sd / 2));
    for (const L of bloomLevels) { L.a.setSize(bw, bh); L.b.setSize(bw, bh); bw = Math.max(1, bw >> 1); bh = Math.max(1, bh >> 1); }
    streakA.setSize(bloomLevels[1].a.width, Math.max(1, bloomLevels[2].a.height));
    streakB.setSize(streakA.width, streakA.height);
  }
  function blurLevel(L, k) {
    const px = 1 / L.a.width, py = 1 / L.a.height;
    bloomBlurMat.uniforms.src.value = L.a.texture; bloomBlurMat.uniforms.dir.value.set(px * k, 0);
    quadPass(bloomBlurMat, L.b);
    bloomBlurMat.uniforms.src.value = L.b.texture; bloomBlurMat.uniforms.dir.value.set(0, py * k);
    quadPass(bloomBlurMat, L.a);
  }
  function glowSource() {
    const first = bloomLevels[0].a, keepShadows = renderer.shadowMap.autoUpdate, bg = setScene.background, keepTone = renderer.toneMapping;
    renderer.shadowMap.autoUpdate = false;
    renderer.toneMapping = T.NoToneMapping;
    renderer.setRenderTarget(first);
    renderer.setClearColor(0x000000, 1);
    renderer.clear();
    renderer.autoClear = false;
    setScene.background = null;
    for (const o of garageSet.cutouts || []) o.visible = false;
    setScene.overrideMaterial = glowBlack; renderer.render(setScene, camera); setScene.overrideMaterial = null;
    showPreviewParts(false);
    scene.overrideMaterial = glowBlack; renderer.render(scene, camera); scene.overrideMaterial = null;
    showPreviewParts(true);
    for (const o of garageSet.cutouts || []) o.visible = true;
    camera.layers.set(1);
    renderer.render(setScene, camera);
    camera.layers.set(0);
    setScene.background = bg;
    renderer.autoClear = true;
    renderer.setClearColor(0x000000, 0);
    renderer.shadowMap.autoUpdate = keepShadows;
    renderer.toneMapping = keepTone;
  }
  function drawLights() {
    const keepShadows = renderer.shadowMap.autoUpdate, bg = setScene.background, keepTone = renderer.toneMapping;
    const shown = garageSet.addedGlow.filter(o => o.visible), solid = garageSet.glowMeshes.filter(o => o.visible && !garageSet.addedGlow.includes(o));
    renderer.shadowMap.autoUpdate = false;
    renderer.toneMapping = T.NoToneMapping;
    renderer.setRenderTarget(lightsRT);
    renderer.setClearColor(0x000000, 0);
    renderer.clear();
    renderer.autoClear = false;
    setScene.background = null;
    for (const o of garageSet.cutouts || []) o.visible = false;
    for (const o of shown) o.visible = false;
    setScene.overrideMaterial = lightsDepth; renderer.render(setScene, camera); setScene.overrideMaterial = null;
    showPreviewParts(false);
    scene.overrideMaterial = lightsDepth; renderer.render(scene, camera); scene.overrideMaterial = null;
    showPreviewParts(true);
    for (const o of garageSet.cutouts || []) o.visible = true;
    for (const o of shown) o.visible = true;
    for (const o of solid) o.visible = false;
    camera.layers.set(1);
    renderer.render(setScene, camera);
    camera.layers.set(0);
    for (const o of solid) o.visible = true;
    setScene.background = bg;
    renderer.autoClear = true;
    renderer.shadowMap.autoUpdate = keepShadows;
    renderer.toneMapping = keepTone;
    lightsFresh = true;
    lightsAll = !solid.length;
  }
  function bloomPass() {
    if (lightsFresh && lightsAll) { downMat.uniforms.src.value = lightsRT.texture; downMat.uniforms.px.value.set(0.5 / lightsRT.width, 0.5 / lightsRT.height); quadPass(downMat, bloomLevels[0].a); }
    else if (garageSet.group && garageSet.glowing) glowSource();
    else { brightMat.uniforms.tColor.value = dofRT.texture; quadPass(brightMat, bloomLevels[0].a); }
    blurLevel(bloomLevels[0], 1);
    for (let i = 1; i < bloomLevels.length; i++) {
      const src = bloomLevels[i - 1].a;
      downMat.uniforms.src.value = src.texture; downMat.uniforms.px.value.set(0.5 / src.width, 0.5 / src.height);
      quadPass(downMat, bloomLevels[i].a);
      blurLevel(bloomLevels[i], 1.2);
    }
    downMat.uniforms.src.value = bloomLevels[0].a.texture; downMat.uniforms.px.value.set(0.5 / bloomLevels[0].a.width, 0.5 / bloomLevels[0].a.height);
    quadPass(downMat, streakA);
    for (const k of [2, 6, 18]) {
      bloomBlurMat.uniforms.src.value = streakA.texture; bloomBlurMat.uniforms.dir.value.set(k / streakA.width, 0);
      quadPass(bloomBlurMat, streakB);
      bloomBlurMat.uniforms.src.value = streakB.texture; bloomBlurMat.uniforms.dir.value.set(k * 1.7 / streakA.width, 0);
      quadPass(bloomBlurMat, streakA);
    }
  }
  function carDepthSpan() {
    if (carBox.isEmpty()) { const d = camera.position.distanceTo(carCenter); return [d - radius, d + radius]; }
    camera.updateMatrixWorld();
    let lo = Infinity, hi = -Infinity;
    for (let i = 0; i < 8; i++) {
      boxCorner.set(i & 1 ? carBox.max.x : carBox.min.x, i & 2 ? carBox.max.y : carBox.min.y, i & 4 ? carBox.max.z : carBox.min.z);
      const z = -boxCorner.applyMatrix4(camera.matrixWorldInverse).z;
      if (z < lo) lo = z;
      if (z > hi) hi = z;
    }
    return [Math.max(lo, camera.near), Math.max(hi, camera.near)];
  }
  function dofPass(keepDepth = false) {
    const glowOn = glow > 0.01 && !(garageSet.group && garageSet.bloom && !garageSet.bloom[0] && !garageSet.bloom[1]);
    if (glowOn) bloomPass();
    dofUni.glow.value = glowOn ? glow : 0;
    if (garageSet.group && garageSet.bloom) dofUni.bloomK.value.fromArray(garageSet.bloom); else dofUni.bloomK.value.set(1, 1);
    dofUni.film.value = garageSet.group && !garageSet.studio ? film : 0;
    dofUni.vignette.value = garageSet.group && garageSet.studio ? garageSet.vignette || 0 : 0;
    dofUni.toe.value = garageSet.group && garageSet.studio ? 1 : 0;
    dofUni.seed.value = 0;
    if (dof <= 0.01 || garageSet.studio) {
      dofUni.maxBlur.value = 0;
      dofUni.res.value.set(gl.width, gl.height);
      renderer.setRenderTarget(null);
      renderer.render(dofScene, quadCam);
      return;
    }
    if (!keepDepth) dofDepth();
    dofUni.maxBlur.value = dof > 0.01 && !garageSet.studio ? dof * 24 * renderer.getPixelRatio() : 0;
    dofUni.res.value.set(gl.width, gl.height);
    renderer.setRenderTarget(null);
    renderer.render(dofScene, quadCam);
  }
  const depthCut = [], depthScenes = [], depthPanes = [];
  // Clear glass writes no depth, so the background blur treated a light strip reflected in it as being as far away as
  // whatever shows through the glass: sharp over the dashboard, smeared over the far wall. This puts the glass's own
  // depth into the blur's depth picture, only where a strip reflects.
  const stripDepthMat = new T.ShaderMaterial({
    uniforms: ringSpecU, side: T.DoubleSide,
    vertexShader: 'varying vec3 vW;varying vec3 vN;void main(){vec4 w=modelMatrix*vec4(position,1.0);vW=w.xyz;vN=mat3(modelMatrix)*normal;gl_Position=projectionMatrix*viewMatrix*w;}',
    fragmentShader: '#include <packing>\n' + ringSpecGLSL + 'varying vec3 vW;varying vec3 vN;void main(){vec3 N=normalize(vN);vec3 V=normalize(cameraPosition-vW);if(dot(N,V)<0.0)N=-N;vec3 L=ringLight(vW,reflect(-V,N),0.0036)+panelLight(vW,reflect(-V,N),0.0036);vec3 Lr=psShape>0?psLe[0]:rsLe[0];if(max(L.r,max(L.g,L.b))<0.2*rsGain*max(Lr.r,max(Lr.g,Lr.b)))discard;gl_FragColor=packDepthToRGBA(gl_FragCoord.z);}'
  });
  function dofDepth() {
    const bg = setScene.background;
    renderer.setRenderTarget(dofDepthRT);
    renderer.setClearColor(0xffffff, 1);
    renderer.clear();
    setScene.background = null;
    renderer.autoClear = false;
    for (const o of garageSet.cutouts || []) o.visible = false;
    const cut = depthCut;
    cut.length = 0;
    for (const m of meshes) if (m.userData.depthMat && m.visible) cut.push(m);
    for (const m of cut) m.visible = false;
    const sets = depthScenes;
    sets.length = 0;
    if (garageSet.group) sets.push(setScene);
    if (!garageSet.group || floorUni.amount.value > 0) sets.push(floorScene);
    sets.push(scene);
    for (const sc of sets) {
      sc.overrideMaterial = dofDepthMat;
      showPreviewParts(false);
      renderer.render(sc, camera);
      showPreviewParts(true);
      sc.overrideMaterial = null;
    }
    for (const m of cut) { m.visible = true; m.layers.enable(3); m.userData.keepD = m.material; m.material = m.userData.depthMat; }
    camera.layers.set(3);
    renderer.render(scene, camera);
    camera.layers.set(0);
    for (const m of cut) { m.material = m.userData.keepD; m.layers.disable(3); }
    const panes = depthPanes;
    panes.length = 0;
    if (ringSpecU.rsN.value > 0 || ringSpecU.psShape.value > 0) {
      for (const m of meshes) if (m.userData.glass && m.visible) panes.push(m);
      for (const g of glassOverlays) if (g.visible) panes.push(g);
    }
    if (panes.length) {
      for (const m of panes) { m.layers.enable(3); m.userData.keepD = m.material; m.material = stripDepthMat; }
      camera.layers.set(3);
      renderer.render(scene, camera);
      camera.layers.set(0);
      for (const m of panes) { m.material = m.userData.keepD; m.layers.disable(3); }
    }
    for (const o of garageSet.cutouts || []) o.visible = true;
    renderer.autoClear = true;
    setScene.background = bg;
    renderer.setClearColor(0x000000, 0);
    const [nearZ, farZ] = carDepthSpan();
    dofUni.focus.value = (nearZ + farZ) / 2;
    dofUni.range.value = Math.max((farZ - nearZ) / 2, radius * 0.05);
    dofUni.near.value = camera.near;
    dofUni.far.value = camera.far;
  }

  function render() { shadowsDirty = true; camRender(); }
  // A frame asked for only by a brush stroke (paintRender) may reuse the reflections and blur depth from the last
  // full frame when the camera hasn't moved: only the car's paint changed, so those passes would draw the same thing.
  // Any other request (camRender / render) makes the queued frame a full one; the stroke's end redraws everything.
  let paintOnly = false, fullSig = '';
  function camRender() { paintOnly = false; queueFrame(); }
  function paintRender() { if (!renderQ && on) paintOnly = true; queueFrame(); }
  function queueFrame() {
    if (renderQ || !on) return;
    renderQ = true;
    requestAnimationFrame(() => { renderQ = false; const light = paintOnly; paintOnly = false; frameNow(light); });
  }
  // Adaptive resolution: while the view moves or paint goes on, a GPU that can't keep up draws fewer pixels, and the
  // first still frame is drawn at full resolution again. The scale is learned from how long the GPU takes to finish a
  // moving frame (a fence after it), which neither a slow drag nor the browser's input timing can make look slow.
  const MOTION_KEY = () => 'graphica-3d-motion-full';
  let motionK = 1, motionLag = 0, motionN = 0, stillTimer = 0, motionFence = null, motionQuiet = 0;
  function loadMotionK() {
    let k = 1;
    try { k = +localStorage.getItem(MOTION_KEY()) || 1; } catch (e) { }
    motionK = Math.max(0.5, Math.min(1, k)); motionLag = 0; motionN = 0;
  }
  loadMotionK();
  function interacting() { return cameraMoving() || !!drag || performance.now() - eye.paintAt < 250; }
  function setRenderScale(k) {
    const pr = dpr * k;
    if (Math.abs(renderer.getPixelRatio() - pr) < 1e-6) return;
    renderer.setPixelRatio(pr);
    renderer.setSize(W, H, false);
    sizeTargets();
  }
  function motionFrame() {
    const moving = !bench && !shooting && !!model && interacting();
    setRenderScale(moving ? motionK : 1);
    return moving;
  }
  function motionMeasure() {
    if (motionFence || !renderer.capabilities.isWebGL2 || warming || busyWait || performance.now() < motionQuiet) return;
    motionFence = { sync: glc.fenceSync(glc.SYNC_GPU_COMMANDS_COMPLETE, 0), at: performance.now(), k: motionK };
    glc.flush();
    requestAnimationFrame(motionPoll);
  }
  function motionPoll() {
    const f = motionFence;
    if (!f) return;
    const st = glc.clientWaitSync(f.sync, 0, 0);
    if (st === glc.TIMEOUT_EXPIRED) { requestAnimationFrame(motionPoll); return; }
    glc.deleteSync(f.sync);
    motionFence = null;
    if (st === glc.WAIT_FAILED || f.k !== motionK || performance.now() < motionQuiet) return;
    motionLag += performance.now() - f.at;
    if (++motionN < 4) return;
    const mean = motionLag / motionN, was = motionK, up = Math.min(1, motionK + 0.1);
    motionN = 0; motionLag = 0;
    if (mean > 50 && motionK > 0.5) motionK = Math.max(0.5, motionK - 0.15);
    else if (motionK < 1 && mean * (up / motionK) * (up / motionK) < 30) motionK = up;
    if (motionK !== was) try { localStorage.setItem(MOTION_KEY(), String(Math.round(motionK * 100) / 100)); } catch (e) { }
  }
  function stillSoon() {
    clearTimeout(stillTimer);
    stillTimer = setTimeout(() => {
      if (!on) return;
      if (interacting()) { stillSoon(); return; }
      if (Math.abs(renderer.getPixelRatio() - dpr) > 1e-6) camRender();
    }, 150);
  }
  function frameSig() {
    return camera.matrixWorld.elements.join() + '|' + camera.projectionMatrix.elements.join() + '|' + gl.width + 'x' + gl.height + '|' + (model ? model.uuid : '') + '|' + (garageSet.group ? garageSet.group.uuid : '') + '|' + floorUni.amount.value;
  }
  function frameNow(light = false) {
    roomFailUI();
    if (on && W && roomFailed()) { renderer.setRenderTarget(null); renderer.clear(); return; }
    if (!on || !W || warming || (model && warmedFor !== model) || roomPending() || (model && garageSet.kind && !garageSet.group && !garageSet.failed)) return;
    timeFrame();
    const moving = motionFrame();
    const drawAt = bench ? performance.now() : 0;
    drawFrame(light);
    drawOverlay();
    if (pickDirty) pickSoon();
    if (moving) { motionMeasure(); stillSoon(); }
    if (bench) { renderer.getContext().finish(); bench.draws.push(performance.now() - drawAt); }
    if (busyWait) busyCheck();
  }
  function drawFrame(light = false) {
      const sig = frameSig(), keep = light && !shooting && sig === fullSig;
      ringSpecSync();
      if (!keep) fullSig = '';
      occUni.value = garageSet.group && occModel === model ? 1 : 0;
      cabinU.value = cabinDepth() * CABIN_LIFT;
      if (texDirty) { texDirty = false; texBox = null; refreshTexture(); }
      else if (texBox) { const b = texBox; texBox = null; ovBox = null; refreshArea(b); }
      else if (ovBox) { const b = ovBox; ovBox = null; refreshArea(b, false); }
      const blur = (dof > 0.01 || glow > 0.01 || !!garageSet.group) && !!model && !plainSet();
      const keepShadows = renderer.shadowMap.autoUpdate;
      const shadowsWere = shadowsDirty;
      renderer.toneMappingExposure = lookExposure * (garageSet.group && garageSet.exposure ? garageSet.exposure[0] : 1);
      if (garageSet.group) renderer.shadowMap.autoUpdate = shadowsDirty;
      shadowsDirty = false;
      if (model && floorUni.amount.value > 0 && !keep) drawMirror();
      floorUni.blurStep.value = (garageSet.floorBlur || 0) * gl.height / 1080 / 1.5;
      const linear = !!(hdrRT && blur && garageSet.group && garageSet.filmic), keepTone = renderer.toneMapping;
      if (linear) renderer.toneMapping = T.NoToneMapping;
      const ownLights = linear && !!model && garageSet.addedGlow.length > 0, hidden = ownLights ? garageSet.addedGlow.filter(o => o.visible) : [];
      lightsFresh = false;
      const dofSamples = linear ? 0 : 4;
      if (dofRT.samples !== dofSamples) { dofRT.samples = dofSamples; dofRT.dispose(); }
      renderer.setRenderTarget(linear ? hdrRT : blur ? dofRT : null);
      renderer.autoClear = false;
      renderer.clear();
      if (model && garageSet.group) {
        floorUni.res.value.set(gl.width, gl.height);
        for (const o of hidden) o.visible = false;
        renderer.render(setScene, camera);
        for (const o of hidden) o.visible = true;
        if (floorUni.amount.value > 0) renderer.render(floorScene, camera);
        renderer.render(scene, camera);
        if (garageSet.beams) drawBeams();
        if (ownLights) drawLights();
      } else if (model) {
        floorUni.res.value.set(gl.width, gl.height);
        renderer.render(plainSet() ? starScene : floorScene, camera);
        renderer.render(scene, camera);
      } else renderer.render(scene, camera);
      renderer.autoClear = true;
      renderer.toneMapping = keepTone;
      renderer.shadowMap.autoUpdate = false;
      if (linear) {
        const tone = garageSet.tone;
        toneMat.uniforms.lutOn.value = tone ? 1 : 0;
        if (tone) { toneMat.uniforms.lut.value = tone.tex; toneMat.uniforms.lutLo.value = tone.lo; toneMat.uniforms.lutHi.value = tone.hi; toneMat.uniforms.lutN.value = tone.n; }
        const ssrSrc = model ? ssrPass(hdrRT) : hdrRT;
        toneMat.uniforms.src.value = ssrSrc.texture; toneMat.uniforms.lights.value = lightsRT.texture; toneMat.uniforms.lightsOn.value = lightsFresh ? 1 : 0; toneMat.uniforms.exposure.value = renderer.toneMappingExposure; quadPass(toneMat, dofRT);
      }
      if (blur) dofPass(keep);
      if (!keep && !shooting) fullSig = sig;
      renderer.shadowMap.autoUpdate = keepShadows;
  }
  window.__dbg = () => ({ camera, camRender, meshes, model, T, cam, place, eye, renderer, gl, key: loadedKey, render, islands: partIslands, partGeometry, parts: () => carParts, partsStale: () => carPartsStale, partKinds: Object.keys(PART_GLOW), setParts: p => { carParts = p; buildGlow(p); }, previewGlow: v => { glowPreview = v; syncGlow(); }, blenderPictures: picturesForBlender });
  function timeFrame() {
    const t = performance.now(), gap = t - lastFrameAt;
    lastFrameAt = t;
    if (bench) { if (gap < 1000) bench.gaps.push(gap); return; }
    if (!model || gap > 250) return;
    frameGaps.push(gap);
    if (frameGaps.length < 40) return;
    const now = frameSummary(frameGaps), kind = 'full', was = perfInfo[kind];
    frameGaps.length = 0;
    perfInfo[kind] = { frameMs: now.frameMs, slowMs: Math.max(now.slowMs, was ? was.slowMs : 0), frames: now.frames + (was ? was.frames : 0) };
    perfSend(false);
    if (!slowAsked && now.frameMs > SLOW_FRAME_MS) slowNotice(false);
  }
  const slowBox = wrap.querySelector('.v3slow');
  function slowNotice(software) {
    slowAsked = true;
    slowBox.querySelector('.v3slowText').textContent = software
      ? 'Your graphics card isn’t being used, so the 3D view will be slow. Update your graphics driver, then restart Graphica.'
      : 'The 3D view is running slowly on this PC.';
    slowBox.querySelector('[data-v3=slowno]').textContent = software ? 'Close' : 'Not now';
    slowBox.querySelector('[data-v3=flat]').classList.add('hidden');
    slowBox.classList.remove('hidden');
  }
  function firstOpenNotice() {
    try { if (localStorage.getItem('graphica-3d-pc-note')) return; localStorage.setItem('graphica-3d-pc-note', '1'); } catch (e) { return; }
    slowBox.querySelector('.v3slowText').textContent = 'The 3D view needs a gaming PC with a dedicated graphics card. On laptops or office PCs it can be slow. The flat sheet works on any PC.';
    slowBox.querySelector('[data-v3=slowno]').textContent = 'Got it';
    slowBox.querySelector('[data-v3=flat]').classList.remove('hidden');
    slowBox.classList.remove('hidden');
  }
  function checkSoftware() {
    if (softwareChecked) return;
    softwareChecked = true;
    const c = renderer.getContext(), ext = c.getExtension('WEBGL_debug_renderer_info');
    const name = String(ext ? c.getParameter(ext.UNMASKED_RENDERER_WEBGL) : c.getParameter(c.RENDERER));
    perfInfo.gpu = name;
    perfInfo.vendor = String(ext ? c.getParameter(ext.UNMASKED_VENDOR_WEBGL) : c.getParameter(c.VENDOR));
    perfInfo.webgl = renderer.capabilities.isWebGL2 ? 2 : 1;
    perfInfo.maxTexture = c.getParameter(c.MAX_TEXTURE_SIZE) || 0;
    perfInfo.maxSamples = renderer.capabilities.isWebGL2 ? c.getParameter(c.MAX_SAMPLES) || 0 : 0;
    perfSend(true);
    if (/swiftshader|basic render|llvmpipe|software/i.test(name)) slowNotice(true);
  }
  const pause = ms => new Promise(ok => setTimeout(ok, ms));
  slowBox.addEventListener('click', e => {
    const b = e.target.closest('[data-v3]');
    if (!b) return;
    slowBox.classList.add('hidden');
    if (b.dataset.v3 === 'flat' && A.set3d) A.set3d(false);
  });
  slowBox.addEventListener('pointerdown', e => e.stopPropagation());
  function drawBeams() {
    const keepShadows = renderer.shadowMap.autoUpdate, bg = setScene.background;
    renderer.shadowMap.autoUpdate = false;
    setScene.background = null;
    camera.layers.set(2);
    renderer.render(setScene, camera);
    camera.layers.set(0);
    setScene.background = bg;
    renderer.shadowMap.autoUpdate = keepShadows;
  }
  const SHOT_PIXELS = 4096 * 2304;
  async function savePicture(opts) {
    if (!model || !W) return;
    const { ratio, fw, fh } = blendShape(opts.aspect), c = renderer.getContext();
    const most = Math.min(4096, renderer.capabilities.maxTextureSize || 4096, c.getParameter(c.MAX_RENDERBUFFER_SIZE) || 4096, ...(c.getParameter(c.MAX_VIEWPORT_DIMS) || [4096]));
    const fitK = Math.min(1, most / opts.width, most * ratio / opts.width, Math.sqrt(SHOT_PIXELS * ratio) / opts.width), width = Math.round(opts.width * fitK);
    const keepSpin = spin, fullW = W, fullH = H, png = opts.format !== 'jpg';
    spin = false;
    shooting = true;
    texDirty = true;
    let blob = null;
    try {
      W = fw; H = fh; dpr = width / fw;
      renderer.setPixelRatio(dpr);
      renderer.setSize(W, H, false);
      camera.setViewOffset(fullW, fullH, (fullW - fw) / 2, (fullH - fh) / 2, fw, fh);
      sizeTargets();
      mirrorRT.setSize(Math.max(1, Math.round(W * dpr / 2)), Math.max(1, Math.round(H * dpr / 2)));
      drawFrame();
      blob = await new Promise(ok => gl.toBlob(ok, png ? 'image/png' : 'image/jpeg', png ? undefined : 0.92));
    } catch (e) { blob = null; }
    finally {
      camera.clearViewOffset();
      shooting = false;
      texDirty = true;
      spin = keepSpin;
      resize();
    }
    if (!blob) { A.toast('The picture could not be made. Try a smaller size.'); return; }
    const name = (((A.carName && A.carName()) || 'car').replace(/^\(L\) /, '').replace(/[^\w -]+/g, '').trim() || 'car') + ' 3D.' + (png ? 'png' : 'jpg');
    if (A.savePicture) await A.savePicture(name, blob);
    else { const a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = name; document.body.appendChild(a); a.click(); a.remove(); setTimeout(() => URL.revokeObjectURL(a.href), 5000); }
    if (spin && !easeQ) { easeQ = true; easeT = 0; requestAnimationFrame(easeTick); }
  }

  const blendOpen = wrap.querySelector('[data-v3=blendopen]'), blendBtn2 = wrap.querySelector('[data-v3=blender2]'), blendNote = wrap.querySelector('.v3blendnote');
  const job = wrap.querySelector('.v3job'), jobText = job.querySelector('.v3jobText'), jobTime = job.querySelector('.v3jobTime'), jobFill = job.querySelector('.v3busyBar i');
  let jobAt = 0, jobStart = 0, jobClock = 0, jobLeft = '';
  const clockText = s => { s = Math.max(0, Math.round(s)); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0'); };
  function jobStep(text, frac) {
    jobText.textContent = text;
    jobAt = Math.max(jobAt, Math.min(1, frac));
    jobFill.style.width = (jobAt * 100).toFixed(1) + '%';
  }
  function jobTick() { jobTime.textContent = clockText((performance.now() - jobStart) / 1000) + (jobLeft ? ` · about ${jobLeft} left` : ''); }
  function jobOpen() { jobAt = 0; jobLeft = ''; jobStart = performance.now(); job.classList.remove('hidden'); jobStep('Starting Blender…', 0.02); jobTick(); clearInterval(jobClock); jobClock = setInterval(jobTick, 1000); }
  function jobClose() { clearInterval(jobClock); job.classList.add('hidden'); }
  function blenderStatus(t) {
    if (t === 'downloading') jobStep('Getting the showroom for Blender…', 0.03);
    else if (t.startsWith('device')) jobStep('Opening the showroom in Blender…', 0.18);
    else if (t === 'saving') jobStep('Saving the .blend…', 0.9);
    else if (t === 'loading car') jobStep('Loading the car in Blender…', 0.22);
    else if (t === 'rendering') jobStep('Getting the render ready…', 0.26);
    else if (t.startsWith('rendering ')) {
      const [, n, of, left] = t.split(' '), done = +n, total = +of;
      if (!(total > 0)) return;
      const secs = (left || '').split(':').map(Number).reduce((a, b) => a * 60 + b, 0);
      jobLeft = left && secs >= 0 && isFinite(secs) ? clockText(secs) : '';
      jobStep(`Rendering · sample ${done} of ${total}`, 0.28 + 0.66 * Math.min(1, done / total));
      jobTick();
    } else if (t === 'denoising') { jobLeft = ''; jobStep('Removing the noise…', 0.95); jobTick(); }
    else if (t === 'done') { jobLeft = ''; jobStep('Saving the picture…', 1); jobTick(); }
  }
  let blender = null, blendBusy = false, blendCheck = null;
  const blendM = wrap.querySelector('.v3blendM:not(.v3shotM)'), blendSize = wrap.querySelector('.v3bsize'), blendQ = wrap.querySelector('.v3bq'), blendDn = wrap.querySelector('.v3bdn'), blendAspect = wrap.querySelector('.v3baspect');
  const blendOpts = (() => { try { return { width: 1920, samples: 128, aspect: '16:9', ...JSON.parse(localStorage.getItem('graphica-blender') || '{}') }; } catch (e) { return { width: 1920, samples: 128, noise: 0, aspect: '16:9' }; } })();
  blendSize.value = blendOpts.width; blendQ.value = blendOpts.samples; blendDn.value = String(blendOpts.noise ?? (blendOpts.denoise === false ? 1 : 0));
  if (!blendDn.value) blendDn.value = '0';
  blendOpts.noise = +blendDn.value; delete blendOpts.denoise; blendAspect.value = blendOpts.aspect;
  if (!blendAspect.value) blendAspect.value = blendOpts.aspect = '16:9';
  if (!blendSize.value) blendSize.value = blendOpts.width = 1920;
  if (!blendQ.value) blendQ.value = blendOpts.samples = 128;
  function keepBlendOpts() {
    blendOpts.width = +blendSize.value; blendOpts.samples = +blendQ.value; blendOpts.noise = +blendDn.value; blendOpts.aspect = blendAspect.value;
    placeBlendFrame();
    try { localStorage.setItem('graphica-blender', JSON.stringify(blendOpts)); } catch (e) { }
  }
  for (const el of [blendSize, blendQ, blendDn, blendAspect]) { el.addEventListener('change', keepBlendOpts); el.addEventListener('pointerdown', e => e.stopPropagation()); el.addEventListener('keydown', e => e.stopPropagation()); }
  function blendShape(aspect = blendOpts.aspect) {
    const [aw, ah] = (aspect || '16:9').split(':').map(Number), ratio = aw > 0 && ah > 0 ? aw / ah : 16 / 9;
    const fw = Math.min(W, H * ratio), fh = fw / ratio;
    return { ratio, fw, fh };
  }
  function placeBlendFrame() {
    const fr = wrap.querySelector('.v3blendFrame');
    if (!fr || fr.classList.contains('hidden') || !W || !H) return;
    const { fw, fh } = blendShape(shotM && !shotM.classList.contains('hidden') ? shotOpts.aspect : blendOpts.aspect);
    Object.assign(fr.style, { inset: 'auto', left: (W - fw) / 2 + 'px', top: (H - fh) / 2 + 'px', width: fw + 'px', height: fh + 'px' });
  }
  const BLENDER_DOWNLOAD = 'https://www.blender.org/download/';
  function blendUI() {
    const ok = !!(blender && blender.found);
    blendBtn2.classList.toggle('hidden', !blender);
    blendBtn2.disabled = ok && blendBusy;
    blendOpen.classList.toggle('hidden', !(ok && blender.open));
    blendOpen.disabled = blendBusy;
    blendBtn2.textContent = ok ? 'Render Blender scenes' : blender && blender.tooOld ? 'Update Blender' : 'Download Blender';
    const note = !blender ? '' : ok ? "Photo-style renders of this angle, made in Blender scenes, with lighting and reflections the live view can't show." : blender.tooOld
      ? `Blender ${blender.tooOld} is installed. Render in Blender needs ${blender.minimum ? blender.minimum + ' or newer' : 'a newer version'}.`
      : `With Blender${blender.minimum ? ' ' + blender.minimum + ' or newer' : ''} installed, this button renders photo-quality pictures of your livery in this room.`;
    blendNote.textContent = note;
    blendNote.classList.toggle('hidden', !note);
  }
  function checkBlender() {
    if (!A.blender || blendCheck || (blender && blender.found)) return;
    blendCheck = A.blender().then(st => { blender = st && !st.error && st.host !== false ? st : null; blendCheck = null; blendUI(); });
  }
  addEventListener('focus', checkBlender);
  function spaceJob() {
    const suns = [sun, fill, ...rims].filter(L => L.visible && L.intensity > 0).map(L => ({ dir: L.position.clone().sub(L.target.position).normalize().toArray(), color: [L.color.r, L.color.g, L.color.b], power: L.intensity, rim: rims.includes(L) }));
    return { env: envHdr(look), refl: scene.environmentIntensity, hemi: { sky: [hemi.color.r, hemi.color.g, hemi.color.b], ground: [hemi.groundColor.r, hemi.groundColor.g, hemi.groundColor.b], level: hemi.visible ? hemi.intensity : 0 }, suns, exposure: lookExposure };
  }
  async function renderBlender(save) {
    if (blendBusy || !model || !loadedKey) return;
    const space = plainSet() && !garageSet.group, spot = [carCenter.x, ground.position.y, carCenter.z];
    if (!save && !garageSet.group && !space) { A.toast('Render in Blender needs the showroom. Download it in the light panel first.'); return; }
    let blendRoom = save ? { blender: { spot: [0, 0, 0], turn: 0, room: null }, lights: { color: [1, 1, 1], level: 1, rings: [] }, scene: 'car' }
      : space ? { blender: { spot, turn: 0, room: null }, lights: { color: [1, 1, 1], level: 0.5, rings: [] }, scene: 'space', space: spaceJob() }
      : garageSet.studio && garageSet.studioJob ? { blender: { spot: garageSet.group.position.toArray(), turn: 0, room: null }, lights: null, scene: 'studio', studio: garageSet.studioJob() }
      : garageSet.blender ? { blender: garageSet.blender, lights: null } : null;
    if (!blendRoom) {
      const buf = roomReady() ? await roomData() : null;
      const sr = buf ? await (await needSets()).build('showroom', buf) : null;
      if (!sr || !sr.blender) { if (sr) { disposeTree(sr.group); disposeTree(sr.carLights); } A.toast('Render in Blender needs the showroom. Download it in the light panel first.'); return; }
      const keepLights = stageLights, keepRings = garageSet.rings;
      stageLights = loadLights('showroom', LIGHT_DEFAULTS); garageSet.rings = sr.rings || 0;
      sr.setLights({ color: '#' + stageColor().getHexString(), level: stageLevel(), rings: stageRings(), floor: stageLights.floor || 'original', walls: stageLights.walls || 'original' });
      const col0 = stageColor();
      const lights = { color: [col0.r, col0.g, col0.b], level: stageLevel(), rings: (stageRings(true) || []).map(r => { const c = new T.Color(r.color); return { color: [c.r, c.g, c.b], level: r.level }; }) };
      stageLights = keepLights; garageSet.rings = keepRings;
      blendRoom = { blender: { spot: sr.blender.spot, turn: sr.blender.turn, room: () => sr.blender.room() }, lights };
      const job0 = blendRoom.blender.room();
      blendRoom.blender.room = () => job0;
      disposeTree(sr.group); disposeTree(sr.carLights);
    }
    blendBusy = true;
    blendUI();
    jobOpen();
    try {
      const c = document.createElement('canvas'), K = A.paintHi ? A.PR : 1;
      c.width = c.height = A.S() * K;
      const cx = c.getContext('2d');
      if (A.paintHi) A.paintHi(cx, 'color'); else A.paint(cx, 'color');
      if (A.carDecals) { cx.setTransform(K, 0, 0, K, 0, 0); A.carDecals(cx); cx.setTransform(1, 0, 0, 1, 0, 0); }
      const png = await new Promise(ok => c.toBlob(ok, 'image/png'));
      const livery = await new Promise(ok => { const rd = new FileReader(); rd.onload = () => ok(String(rd.result).split(',')[1]); rd.readAsDataURL(png); });
      const fc = document.createElement('canvas'), fx = fc.getContext('2d');
      fc.width = fc.height = Math.min(2048, A.S());
      fx.setTransform(fc.width / A.S(), 0, 0, fc.width / A.S(), 0, 0); A.paint(fx, 'spec');
      const finishMap = fc.toDataURL('image/png').split(',')[1];
      if (!model || (!save && !garageSet.group && !space)) { A.toast('The car changed before the render started. Press Render in Blender again.'); return; }
      model.updateMatrixWorld(true);
      const f = A.finish(), col = stageColor(), body = [];
      const glass = [], cut = [], layers = [];
      for (const m of meshes) {
        const i = m.userData.gltfMat;
        if (!(i >= 0)) continue;
        if (m.userData.body) { body.push(i); if (m.userData.layer) layers.push(i); }
        else if (m.userData.glass) glass.push(i);
        else if (m.userData.depthMat) cut.push(i);
      }
      const shape = blendShape(), width = blendOpts.width, height = Math.round(width / shape.ratio / 2) * 2, [nearZ, farZ] = carDepthSpan();
      const fov = 2 * Math.atan(Math.tan(camera.fov * Math.PI / 360) * shape.fh / H) * 180 / Math.PI;
      const job = {
        camLight: camLight.intensity > 0 && !space && !save ? { at: camLight.position.toArray(), level: camLight.intensity, reach: camLight.distance, decay: camLight.decay } : null,
        mirrors: carMirrorList.filter(e => e.mesh.visible && e.mesh.parent === model).map(e => Array.from(e.mesh.geometry.attributes.position.array, v => Math.round(v * 1e5) / 1e5)),
        focus: { at: (nearZ + farZ) / 2, range: Math.max((farZ - nearZ) / 2, radius * 0.05), near: camera.near, blur: FOCUS_BLUR * 24 * height / shape.fh },
        scene: blendRoom.scene || 'showroom', studio: blendRoom.studio || null, space: blendRoom.space || null,
        width, height, samples: blendOpts.samples, noise: blendOpts.noise, spot: blendRoom.blender.spot, turn: blendRoom.blender.turn, room: blendRoom.blender.room ? blendRoom.blender.room() : null,
        save: !!save, group: save || space ? spot : garageSet.group.position.toArray(), model: model.matrixWorld.elements.slice(),
        camera: { position: camera.position.toArray(), quaternion: camera.quaternion.toArray(), fov },
        lights: blendRoom.lights || { color: [col.r, col.g, col.b], level: stageLevel(), rings: (stageRings(true) || []).map(r => { const c = new T.Color(r.color); return { color: [c.r, c.g, c.b], level: r.level }; }) },
        finish: { metal: f[0] / 255, rough: Math.max(0.04, f[1] / 255), coat: (1 - f[2] / 255) * Math.max(0, Math.min(1, 1.4 - f[1] / 90)) }, finishMap,
        solidParts: meshes.filter(m => m.userData.sunDepthMat && m.userData.gltfPart).map(m => m.userData.gltfPart),
        body, glass, cut, layers: layers.filter(i => !meshes.some(m => m.userData.body && !m.userData.layer && m.userData.gltfMat === i)), bodyGlass: bodyGlassU.bodyGlassOn.value > 0.5,
        wheels: wheelHex || wheelFin ? wheelMats.filter(i => !body.includes(i)) : [], wheelColor: wheelHex ? [1, 3, 5].map(i => parseInt(wheelHex.slice(i, i + 2), 16) / 255) : null,
        wheelFinish: wheelFin ? { metal: wheelFin[0] / 255, rough: Math.max(0.04, wheelFin[1] / 255), coat: coatOf(wheelFin) } : null,
        wheelMasks: wheelHex || wheelFin ? await wheelMaskPngs() : {},
        wheelFinishMasks: wheelFin ? await wheelMaskPngs('finMask') : {}
      };
      if (carCompressed && !(await picturesForBlender(loadedKey))) { A.toast('The car’s pictures couldn’t be prepared for Blender.'); return; }
      const carName = ((A.carName && A.carName()) || '').replace(/^\(L\) /, '').replace(/[^\w -]+/g, '').trim();
      const r = await A.blenderRender({ car: loadedKey, livery, job, name: carName });
      if (save) { A.toast(r && r.path ? 'Opening in Blender. Saved to ' + r.path : (r && r.error) || 'Blender didn’t save the car.'); return; }
      if (!r || r.error || !r.png) { A.toast((r && r.error) || 'Blender didn’t make the picture.'); return; }
      const bin = atob(r.png), bytes = new Uint8Array(bin.length);
      for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
      const name = ((A.carName && A.carName()) || 'car').replace(/^\(L\) /, '').replace(/[^\w -]+/g, '').trim() || 'car';
      A.showRender(name + ' Blender.png', new Blob([bytes], { type: 'image/png' }));
    } finally {
      jobClose();
      blendBusy = false;
      blendUI();
    }
  }
  let blendPanels = null;
  const blendFrame = wrap.querySelector('.v3blendFrame');
  let blendSplit = false;
  const restorePanels = () => { document.documentElement.classList.remove('v3blendOnly'); const nx = window.graphicaNx; nx?.panels?.restore(blendPanels); blendPanels = null; if (blendSplit && nx?.viewMode === '3d') nx.setView('both'); blendSplit = false; };
  function blendAsk() {
    if (blendBusy || !model || !loadedKey) return;
    const nx = window.graphicaNx;
    if (!blendPanels) blendPanels = nx?.panels?.hide() || null;
    if (nx?.viewMode === 'both') { blendSplit = true; nx.setView('3d'); }
    document.documentElement.classList.add('v3blendOnly');
    shotClose();
    blendFrame.firstChild.textContent = 'This view is what Blender renders. Drag to change the angle.';
    blendM.classList.remove('hidden'); blendFrame.classList.remove('hidden'); placeBlendFrame(); blendM.querySelector('[data-v3=blendgo]').focus();
  }
  const blendClose = () => { blendM.classList.add('hidden'); blendFrame.classList.add('hidden'); };
  const blendCancel = () => { blendClose(); restorePanels(); };
  blendM.querySelector('[data-v3=blendcancel]').addEventListener('click', blendCancel);
  blendM.querySelector('[data-v3=blendgo]').addEventListener('click', () => { blendClose(); renderBlender().finally(restorePanels); });
    blendM.addEventListener('keydown', e => { e.stopPropagation(); if (e.key === 'Escape') blendCancel(); });
  blendM.addEventListener('pointerdown', e => e.stopPropagation());
  blendOpen.addEventListener('click', () => { if (blender && blender.found && blender.open) renderBlender(true); });
  blendBtn2.addEventListener('click', () => { if (blender && blender.found) blendAsk(); else window.open(BLENDER_DOWNLOAD, '_blank'); });
  const shotM = wrap.querySelector('.v3shotM'), shotAspect = shotM.querySelector('.v3saspect'), shotSize = shotM.querySelector('.v3ssize'), shotFmt = shotM.querySelector('.v3sfmt');
  const shotOpts = (() => { try { return { width: 1920, aspect: '16:9', format: 'png', ...JSON.parse(localStorage.getItem('graphica-shot') || '{}') }; } catch (e) { return { width: 1920, aspect: '16:9', format: 'png' }; } })();
  shotAspect.value = shotOpts.aspect; if (!shotAspect.value) shotAspect.value = shotOpts.aspect = '16:9';
  shotSize.value = shotOpts.width; if (!shotSize.value) shotSize.value = shotOpts.width = 1920;
  shotFmt.value = shotOpts.format; if (!shotFmt.value) shotFmt.value = shotOpts.format = 'png';
  function keepShotOpts() {
    shotOpts.width = +shotSize.value; shotOpts.aspect = shotAspect.value; shotOpts.format = shotFmt.value;
    placeBlendFrame();
    try { localStorage.setItem('graphica-shot', JSON.stringify(shotOpts)); } catch (e) { }
  }
  for (const el of [shotAspect, shotSize, shotFmt]) { el.addEventListener('change', keepShotOpts); el.addEventListener('pointerdown', e => e.stopPropagation()); el.addEventListener('keydown', e => e.stopPropagation()); }
  function shotAsk() {
    if (blendBusy || shooting || !model || !W) return;
    const nx = window.graphicaNx;
    blendClose();
    if (!blendPanels) blendPanels = nx?.panels?.hide() || null;
    if (nx?.viewMode === 'both') { blendSplit = true; nx.setView('3d'); }
    document.documentElement.classList.add('v3blendOnly');
    blendFrame.firstChild.textContent = 'This is what the picture shows. Drag to change the angle.';
    shotM.classList.remove('hidden'); blendFrame.classList.remove('hidden'); placeBlendFrame(); shotM.querySelector('[data-v3=shotgo]').focus();
  }
  function shotClose() { shotM.classList.add('hidden'); blendFrame.classList.add('hidden'); }
  const shotCancel = () => { shotClose(); restorePanels(); };
  shotM.querySelector('[data-v3=shotcancel]').addEventListener('click', shotCancel);
  shotM.querySelector('[data-v3=shotgo]').addEventListener('click', () => { shotClose(); savePicture({ ...shotOpts }).finally(restorePanels); });
  shotM.addEventListener('keydown', e => { e.stopPropagation(); if (e.key === 'Escape') shotCancel(); });
  shotM.addEventListener('pointerdown', e => e.stopPropagation());
  checkBlender();

  let texFresh = false, texBox = null, ovBox = null;
  const joinBox = (a, b) => a ? [Math.min(a[0], b[0]), Math.min(a[1], b[1]), Math.max(a[2], b[2]), Math.max(a[3], b[3])] : b;
  function redraw() {
    syncWheel();
    const b = (A.strokeBox ? A.strokeBox() : null) || (A.dragBox ? A.dragBox() : null), ob = (A.penBox ? A.penBox() : null) || (A.areaBox ? A.areaBox() : null);
    if (!b && ob && texFresh && !texDirty && !(A.strokeEndBox && A.strokeEndBox(true))) { if (ob.length) { ovBox = joinBox(ovBox, ob); paintRender(); } return; }
    const end = A.strokeEndBox ? A.strokeEndBox() : null;
    if (b) eye.paintAt = performance.now();
    if (!b && end && texFresh && !texDirty) { texBox = texBox ? [Math.min(texBox[0], end[0]), Math.min(texBox[1], end[1]), Math.max(texBox[2], end[2]), Math.max(texBox[3], end[3])] : end; camRender(); return; }
    if (b && !b.length && texFresh && !texDirty) return;
    if (b && b.length && texFresh && !texDirty) texBox = texBox ? [Math.min(texBox[0], b[0]), Math.min(texBox[1], b[1]), Math.max(texBox[2], b[2]), Math.max(texBox[3], b[3])] : b;
    else texDirty = true;
    if (texDirty) camRender(); else paintRender();
  }

  function renderPick() {
    if (!model) return;
    const gv = ground.visible;
    ground.visible = false;
    for (const g of glassOverlays) g.visible = false;
    for (const g of glowParts) g.visible = false;
    const mirOn = carMirrorList.filter(e => e.mesh.visible);
    for (const e of mirOn) e.mesh.visible = false;
    const previewParts = preview ? preview.parts : [];
    for (const o of previewParts) o.visible = false;
    for (const m of meshes) { m.userData.keep = m.material; m.material = m.userData.body ? pickBody : m.userData.pick || pickOther; }
    const keepShadows = renderer.shadowMap.autoUpdate;
    renderer.shadowMap.autoUpdate = false;
    renderer.setRenderTarget(pickRT);
    renderer.setClearColor(0x000000, 0);
    renderer.clear();
    renderer.render(scene, camera);
    renderer.setRenderTarget(null);
    renderer.shadowMap.autoUpdate = keepShadows;
    for (const m of meshes) m.material = m.userData.keep;
    for (const e of mirOn) e.mesh.visible = true;
    for (const o of previewParts) o.visible = true;
    for (const g of glassOverlays) g.visible = true;
    for (const g of glowParts) g.visible = lightsOn();
    ground.visible = gv;
    pickDirty = false;
    pickBufOk = false;
  }

  let pickBuf = null, pickBufOk = false, pickGen = 0;
  // Reading the pick buffer back waits for everything the GPU still has queued (seconds on a slow GPU), so once the
  // camera settles it's read in the background (pixel buffer + fence) and hover / overlay scale never wait for it.
  // A click that comes before the background read is done still reads it straight away.
  let pickPbo = null, pickPboSize = 0, pickAsync = null, pickTimer = 0, noWait = false;
  const pickFresh = () => !pickDirty && pickBufOk;
  function pickSize() {
    const Wd = Math.round(W * dpr), Hd = Math.round(H * dpr);
    if (!pickBuf || pickBuf.length !== Wd * Hd * 4) { pickBuf = new Uint8Array(Wd * Hd * 4); pickBufOk = false; }
    return [Wd, Hd];
  }
  function pickSoon() {
    if (!renderer.capabilities.isWebGL2) return;
    clearTimeout(pickTimer);
    pickTimer = setTimeout(pickStart, 120);
  }
  function pickStart() {
    if (!renderer.capabilities.isWebGL2 || !on || !model || !W || shooting || warming || busyWait || pickAsync || pickFresh()) return;
    if (cameraMoving()) { pickSoon(); return; }
    if (pickDirty) renderPick();
    const [Wd, Hd] = pickSize(), n = Wd * Hd * 4, g = glc;
    if (!pickPbo) { pickPbo = g.createBuffer(); pickPboSize = 0; }
    renderer.setRenderTarget(pickRT);
    g.bindBuffer(g.PIXEL_PACK_BUFFER, pickPbo);
    if (pickPboSize !== n) { g.bufferData(g.PIXEL_PACK_BUFFER, n, g.STREAM_READ); pickPboSize = n; }
    g.readPixels(0, 0, Wd, Hd, g.RGBA, g.UNSIGNED_BYTE, 0);
    g.bindBuffer(g.PIXEL_PACK_BUFFER, null);
    renderer.setRenderTarget(null);
    pickAsync = { fence: g.fenceSync(g.SYNC_GPU_COMMANDS_COMPLETE, 0), n, gen: pickGen, pbo: pickPbo };
    g.flush();
    requestAnimationFrame(pickPoll);
  }
  function pickPoll() {
    const a = pickAsync, g = glc;
    if (!a) return;
    const st = g.clientWaitSync(a.fence, 0, 0);
    if (st === g.TIMEOUT_EXPIRED) { requestAnimationFrame(pickPoll); return; }
    g.deleteSync(a.fence);
    pickAsync = null;
    if (st === g.WAIT_FAILED || a.pbo !== pickPbo) return;
    if (pickDirty) { pickSoon(); return; }
    if (!pickBufOk && a.gen === pickGen && pickBuf && pickBuf.length === a.n) {
      g.bindBuffer(g.PIXEL_PACK_BUFFER, pickPbo);
      g.getBufferSubData(g.PIXEL_PACK_BUFFER, 0, pickBuf);
      g.bindBuffer(g.PIXEL_PACK_BUFFER, null);
      pickBufOk = true; pickGen++;
    }
    pickReady();
  }
  function pickReady() { drawOverlay(); }
  function pickPixels() {
    if (pickDirty) renderPick();
    const [Wd, Hd] = pickSize();
    if (!pickBufOk) { renderer.readRenderTargetPixels(pickRT, 0, 0, Wd, Hd, pickBuf); pickBufOk = true; pickGen++; }
    return { buf: pickBuf, Wd, Hd };
  }

  function lookup(x, y) {
    if (!model || shooting || x < 0 || y < 0 || x >= W || y >= H) return null;
    if (noWait && !pickFresh()) { pickStart(); return null; }
    const { buf: p, Wd, Hd } = pickPixels(), at = (Math.min(Hd - 1, Math.floor((H - y) * dpr)) * Wd + Math.min(Wd - 1, Math.floor(x * dpr))) * 4;
    if (p[at + 3] < 64) return null;
    if (p[at + 3] < 192) return { blocked: true };
    const S = A.S(), u = p[at] * 16 + (p[at + 1] >> 4), v = (p[at + 1] & 15) * 256 + p[at + 2];
    return { x: u / 4095 * S, y: v / 4095 * S };
  }

  function local(x, y) {
    const a = lookup(x, y);
    if (!a || a.blocked) return null;
    const r = lookup(x + 10, y), u = lookup(x, y - 10);
    if (!r || r.blocked || !u || u.blocked) return { at: a };
    const vr = [r.x - a.x, r.y - a.y], vu = [u.x - a.x, u.y - a.y], len = Math.hypot(vr[0], vr[1]);
    if (!len || len > A.S() / 8) return { at: a };
    return { at: a, vr, vu, pxPerDoc: 10 / len };
  }

  let kView = 0, kKey = '';
  function viewK() {
    const key = camera.position.toArray().join() + '|' + camera.fov + '|' + W + '|' + H + '|' + A.S();
    if (kView && key === kKey) return kView;
    if (kView && !pickFresh() && !shooting) { pickSoon(); return kView; }
    const ks = [];
    for (let r = 0; r < Math.min(W, H) / 2 && ks.length < 9; r += 40)
      for (let a = 0; a < (r ? 8 : 1) && ks.length < 9; a++) { const q = [W / 2 + Math.cos(a * Math.PI / 4) * r, H / 2 + Math.sin(a * Math.PI / 4) * r], L = local(q[0], q[1]); if (L && L.pxPerDoc) ks.push(L.pxPerDoc); }
    ks.sort((a, b) => a - b);
    kView = ks.length ? ks[ks.length >> 1] : (W || 800) / A.S(); kKey = key;
    return kView;
  }


  function decalFrame(D) {
    const z = new T.Vector3(...D.z).normalize(), x = new T.Vector3(...D.x), y = new T.Vector3();
    x.addScaledVector(z, -x.dot(z)).normalize(); y.crossVectors(z, x);
    const a = (D.rot || 0) * Math.PI / 180, xr = x.clone().multiplyScalar(Math.cos(a)).addScaledVector(y, Math.sin(a)), yr = new T.Vector3().crossVectors(z, xr), at = new T.Vector3(...D.p);
    const scr = v => { const q = v.clone().project(camera); return [(q.x + 1) / 2 * W, (1 - q.y) / 2 * H]; };
    const c = [[-1, -1], [1, -1], [1, 1], [-1, 1]].map(([i, j]) => scr(at.clone().addScaledVector(xr, i * D.w / 2).addScaledVector(yr, j * D.h / 2)));
    const mid = scr(at), top = [(c[2][0] + c[3][0]) / 2, (c[2][1] + c[3][1]) / 2], len = Math.hypot(top[0] - mid[0], top[1] - mid[1]) || 1;
    const knob = [top[0] + (top[0] - mid[0]) / len * 26, top[1] + (top[1] - mid[1]) / len * 26];
    return { c, mid, top, knob };
  }
  function decalHandleAt(p) {
    for (const L of A.sels()) {
      if (!L.decal || L.hidden || L.locked) continue;
      const f = decalFrame(L.decal), near = q => Math.hypot(q[0] - p[0], q[1] - p[1]) < 11;
      if (near(f.knob)) return { L, kind: 'rot', f };
      if (f.c.some(near)) return { L, kind: 'size', f };
    }
    return null;
  }
  // Where each layer lands on screen, found by reading the pick picture once for all the layers asked for and kept per
  // layer: one full read per selected layer on every frame made moving 12 selected shapes run at 22 ms a frame.
  let boxMemo = new WeakMap();
  const boxKey = L => pickGen + '|' + [L.x, L.y, L.w, L.h, L.rot, L.skew].join();
  function layerScreenBox(L) {
    pickPixels();
    const m = boxMemo.get(L);
    if (m && m.key === boxKey(L)) return m.box;
    screenBoxes([L]);
    return boxMemo.get(L).box;
  }
  function screenBoxes(list) {
    const { buf, Wd, Hd } = pickPixels();
    const S = A.S(), st = Math.max(1, Math.round(2 * dpr));
    const CS = Math.max(6, Math.round(14 * dpr)), cw = Math.ceil(Wd / CS), ch = Math.ceil(Hd / CS), n = cw * ch;
    const todo = [];
    for (const L of list) {
      const key = boxKey(L), m = boxMemo.get(L);
      if (m && m.key === key) continue;
      const a = -(L.rot || 0) * Math.PI / 180, ca = Math.cos(a), sa = Math.sin(a), tk = Math.tan((L.skew || 0) * Math.PI / 180);
      const hw = Math.abs(L.w) / 2, hh = Math.abs(L.h) / 2, reach = Math.hypot(hw + Math.abs(tk) * hh, hh) + 1;
      todo.push({ L, key, x: L.x, y: L.y, ca, sa, tk, hw, hh, reach, cnt: new Int32Array(n), cx0: new Int32Array(n).fill(Wd), cy0: new Int32Array(n).fill(Hd), cx1: new Int32Array(n).fill(-1), cy1: new Int32Array(n).fill(-1) });
    }
    if (!todo.length) return;
    const k = todo.length;
    for (let r = 0; r < Hd; r += st) for (let c = 0; c < Wd; c += st) {
      const o = (r * Wd + c) * 4;
      if (buf[o + 3] < 192) continue;
      const px = (buf[o] * 16 + (buf[o + 1] >> 4)) / 4095 * S, py = ((buf[o + 1] & 15) * 256 + buf[o + 2]) / 4095 * S;
      for (let q = 0; q < k; q++) {
        const t = todo[q], dx = px - t.x, dy = py - t.y;
        if (dx > t.reach || dx < -t.reach || dy > t.reach || dy < -t.reach) continue;
        const Y = dx * t.sa + dy * t.ca, X = dx * t.ca - dy * t.sa - t.tk * Y;
        if (X < -t.hw || X > t.hw || Y < -t.hh || Y > t.hh) continue;
        const sy = Hd - 1 - r, i = ((sy / CS) | 0) * cw + ((c / CS) | 0);
        t.cnt[i]++; if (c < t.cx0[i]) t.cx0[i] = c; if (c > t.cx1[i]) t.cx1[i] = c; if (sy < t.cy0[i]) t.cy0[i] = sy; if (sy > t.cy1[i]) t.cy1[i] = sy;
      }
    }
    for (const t of todo) {
      const { cnt, cx0, cy0, cx1, cy1 } = t, seen = new Uint8Array(n), stack = [];
      let best = null;
      for (let i = 0; i < n; i++) {
        if (!cnt[i] || seen[i]) continue;
        const g = { n: 0, x0: Infinity, y0: Infinity, x1: -Infinity, y1: -Infinity };
        seen[i] = 1; stack.push(i);
        while (stack.length) {
          const j = stack.pop(), gx = j % cw, gy = (j / cw) | 0;
          g.n += cnt[j]; g.x0 = Math.min(g.x0, cx0[j]); g.y0 = Math.min(g.y0, cy0[j]); g.x1 = Math.max(g.x1, cx1[j]); g.y1 = Math.max(g.y1, cy1[j]);
          for (let ny = gy - 1; ny <= gy + 1; ny++) for (let nx = gx - 1; nx <= gx + 1; nx++) {
            if (nx < 0 || ny < 0 || nx >= cw || ny >= ch) continue;
            const q = ny * cw + nx; if (cnt[q] && !seen[q]) { seen[q] = 1; stack.push(q); }
          }
        }
        if (!best || g.n > best.n) best = g;
      }
      boxMemo.set(t.L, { key: t.key, box: best ? { x0: best.x0 / dpr - 4, y0: best.y0 / dpr - 4, x1: best.x1 / dpr + 4, y1: best.y1 / dpr + 4 } : null });
    }
  }
  function cameraMoving() { return spin || flying() || !settled() || !!(drag && ((drag.mode === 'orbit' && !drag.still) || drag.mode === 'pan')); }
  function boxLayers() {
    if (!model || shooting || cameraMoving()) return [];
    return A.sels().filter(L => !L.decal && !L.hidden && !A.fixed(L));
  }
  function layerFrame(L) {
    const b = layerScreenBox(L);
    if (!b) return null;
    const mid = [(b.x0 + b.x1) / 2, (b.y0 + b.y1) / 2];
    return { c: [[b.x0, b.y0], [b.x1, b.y0], [b.x1, b.y1], [b.x0, b.y1]], mid, top: [mid[0], b.y0], knob: [mid[0], b.y0 - 26] };
  }
  function layerHandleAt(p) {
    const list = boxLayers();
    if (list.length !== 1 || list[0].locked) return null;
    const f = layerFrame(list[0]);
    if (!f) return null;
    const near = q => Math.hypot(q[0] - p[0], q[1] - p[1]) < 11;
    if (near(f.knob)) return { L: list[0], kind: 'rot', f };
    if (f.c.some(near)) return { L: list[0], kind: 'size', f };
    return null;
  }
  function mapTurn(at, p) {
    const q = local(at[0], at[1]) || local(p[0], p[1]);
    if (!q || !q.vr) return 1;
    return q.vr[1] * q.vu[0] - q.vr[0] * q.vu[1] >= 0 ? 1 : -1;
  }
  function drawFrameBox(f, handles) {
    ox.beginPath(); f.c.forEach((q, i) => i ? ox.lineTo(q[0], q[1]) : ox.moveTo(q[0], q[1])); ox.closePath();
    const sc = getComputedStyle(document.documentElement).getPropertyValue('--accent').trim() || '#ff7a1a';
    ox.lineWidth = 4; ox.strokeStyle = 'rgba(0,0,0,.45)'; ox.stroke(); ox.lineWidth = 1.75; ox.strokeStyle = sc; ox.stroke();
    if (!handles) return;
    ox.beginPath(); ox.moveTo(f.top[0], f.top[1]); ox.lineTo(f.knob[0], f.knob[1]); ox.lineWidth = 1.75; ox.stroke();
    ox.fillStyle = '#fff'; ox.lineWidth = 1.75;
    for (const q of f.c) { ox.beginPath(); ox.rect(Math.round(q[0]) - 5, Math.round(q[1]) - 5, 10, 10); ox.fill(); ox.stroke(); }
    ox.beginPath(); ox.arc(f.knob[0], f.knob[1], 5.5, 0, Math.PI * 2); ox.fill(); ox.stroke();
  }
  function drawDecalBoxes() {
    const list = shooting ? [] : A.sels().filter(L => L.decal && !L.hidden), layers = boxLayers();
    if (!list.length && !layers.length) return;
    ox.save(); ox.scale(dpr, dpr); ox.lineJoin = 'round';
    for (const L of list) drawFrameBox(decalFrame(L.decal), !L.locked);
    if (layers.length > 1) screenBoxes(layers);
    for (const L of layers) { const f = layerFrame(L); if (f) drawFrameBox(f, layers.length === 1 && !L.locked); }
    ox.restore();
  }
  function drawOverlay() {
    ox.setTransform(1, 0, 0, 1, 0, 0);
    ox.clearRect(0, 0, ov.width, ov.height);
    drawDecalBoxes();
    if (!hover || !A.BRUSH_TOOLS.has(A.tool()) || cameraMoving()) return;
    if (model && !posSoon && !drag) { posSoon = true; (window.requestIdleCallback || setTimeout)(() => { posSoon = false; if (model && !drag) positions(); }); }
    noWait = true;
    let L;
    try { L = local(hover[0], hover[1]); } finally { noWait = false; }
    if (!L || !L.pxPerDoc) return;
    const r = Math.max(2, A.brush.size / 2 * L.pxPerDoc) * dpr;
    ox.lineWidth = 1.5 * dpr;
    ox.beginPath(); ox.arc(hover[0] * dpr, hover[1] * dpr, r, 0, Math.PI * 2); ox.strokeStyle = 'rgba(255,255,255,.9)'; ox.stroke();
    ox.beginPath(); ox.arc(hover[0] * dpr, hover[1] * dpr, r + 1.5 * dpr, 0, Math.PI * 2); ox.strokeStyle = 'rgba(0,0,0,.6)'; ox.stroke();
  }

  function pos(e) { const r = gl.getBoundingClientRect(); return [e.clientX - r.left, e.clientY - r.top]; }

  function decalHit(L, d) {
    const c = A.paintCan(L);
    if (!c) return false;
    const x = Math.floor(d.x * c.width / A.S()), y = Math.floor(d.y * c.height / A.S());
    if (x < 0 || y < 0 || x >= c.width || y >= c.height) return false;
    return c.getContext('2d').getImageData(x, y, 1, 1).data[3] > 24;
  }

  function topLayerAt(d) {
    return [...A.doc.layers].reverse().find(l => !l.hidden && !l.locked && (l.decal ? decalHit(l, d) : A.hit(l, d.x, d.y)));
  }

  const bakeRT = RT(1, 1);
  const bakeMat = new T.ShaderMaterial({
    side: T.DoubleSide, blending: T.NoBlending,
    uniforms: { dec: { value: null }, dm: { value: new T.Matrix4() }, dir: { value: new T.Vector3() }, dmap: { value: null } },
    vertexShader: 'varying vec3 vW;varying vec3 vN;void main(){vec4 w=modelMatrix*vec4(position,1.0);vW=w.xyz;vN=normalize(mat3(modelMatrix)*normal);gl_Position=vec4(uv.x*2.0-1.0,uv.y*2.0-1.0,0.0,1.0);}',
    fragmentShader: '#include <packing>\nprecision highp float;uniform sampler2D dec;uniform sampler2D dmap;uniform mat4 dm;uniform vec3 dir;varying vec3 vW;varying vec3 vN;void main(){vec4 p=dm*vec4(vW,1.0);if(abs(p.x)>0.5||abs(p.y)>0.5||abs(p.z)>0.5)discard;if(dot(normalize(vN),dir)<0.2)discard;vec2 q=vec2(p.x+0.5,p.y+0.5);float near=unpackRGBAToDepth(texture2D(dmap,q));if(0.5-p.z>near+0.03)discard;gl_FragColor=texture2D(dec,q);}'
  });
  const dragRT = RT(1024, 1024);
  const depthRT = RT(1024, 1024, { minFilter: T.NearestFilter, magFilter: T.NearestFilter });
  const depthMat = new T.MeshDepthMaterial({ depthPacking: T.RGBADepthPacking, side: T.DoubleSide });
  const projector = new T.OrthographicCamera(-1, 1, 1, -1, 0, 1);
  const decTex = new Map(), ray = new T.Raycaster();

  function pruneDecals(all, keep) {
    const used = new Set(all ? [] : A.doc.layers.filter(l => l.decal).map(l => l.decal.src));
    if (keep) used.add(keep);
    for (const [src, t] of decTex) if (!used.has(src)) { t.dispose(); decTex.delete(src); }
  }
  function decalTexture(src) {
    let t = decTex.get(src);
    if (t) return Promise.resolve(t);
    return new Promise((ok, no) => {
      const im = new Image();
      im.onload = () => { t = new T.Texture(im); t.needsUpdate = true; t.anisotropy = 4; decTex.set(src, t); pruneDecals(false, src); ok(t); };
      im.onerror = () => no(new Error('That picture could not be read.'));
      im.src = A.asset(src);
    });
  }

  function hitWorld(p) {
    const ndc = new T.Vector2(p[0] / W * 2 - 1, 1 - p[1] / H * 2);
    ray.setFromCamera(ndc, camera);
    const h = ray.intersectObjects(meshes.filter(m => m.userData.body), false)[0];
    return h ? { point: h.point, dir: ray.ray.direction.clone(), mesh: meshes.indexOf(h.object) } : null;
  }

  function decalMeshes(D) {
    return meshes.filter(m => m.userData.body);
  }
  function decalMatrix(D) {
    const z = new T.Vector3(...D.z).normalize(), x = new T.Vector3(...D.x), y = new T.Vector3();
    x.addScaledVector(z, -x.dot(z)).normalize();
    y.crossVectors(z, x);
    const a = (D.rot || 0) * Math.PI / 180, xr = x.clone().multiplyScalar(Math.cos(a)).addScaledVector(y, Math.sin(a)), yr = new T.Vector3().crossVectors(z, xr);
    const at = new T.Vector3(...D.p), depth = Math.max(D.depth, Math.max(D.w, D.h) * 1.5);
    projector.left = -D.w / 2; projector.right = D.w / 2; projector.top = D.h / 2; projector.bottom = -D.h / 2;
    projector.near = 0; projector.far = depth;
    projector.position.copy(at).addScaledVector(z, depth / 2);
    projector.quaternion.setFromRotationMatrix(new T.Matrix4().makeBasis(xr, yr, z));
    projector.updateMatrixWorld(true);
    projector.updateProjectionMatrix();
    const m = new T.Matrix4().makeBasis(xr.clone().multiplyScalar(D.w), yr.clone().multiplyScalar(D.h), z.clone().multiplyScalar(depth));
    m.setPosition(at);
    return { inv: m.invert(), z };
  }

  function depthPass(D) {
    const gv = ground.visible, parts = preview ? preview.parts : [], keep = new Set(decalMeshes(D)), off = [];
    ground.visible = false;
    for (const o of parts) o.visible = false;
    for (const m of meshes) if (m.visible && !keep.has(m)) { m.visible = false; off.push(m); }
    scene.overrideMaterial = depthMat;
    renderer.setRenderTarget(depthRT);
    renderer.setClearColor(0xffffff, 1);
    renderer.clear();
    renderer.render(scene, projector);
    scene.overrideMaterial = null;
    renderer.setRenderTarget(null);
    for (const o of parts) o.visible = true;
    for (const m of off) m.visible = true;
    ground.visible = gv;
  }

  async function bake(L, keep) {
    const D = L.decal, S = keep ? A.S() : Math.min(A.S(), 1024), rt = keep ? bakeRT : dragRT;
    if (!D || !model) return false;
    const car = model;
    const t = await decalTexture(D.src);
    if (model !== car || !t || L.decal !== D) return false;
    if (rt.width !== S) rt.setSize(S, S);
    const { inv, z } = decalMatrix(D);
    bakeMat.uniforms.dec.value = t;
    bakeMat.uniforms.dm.value.copy(inv);
    bakeMat.uniforms.dir.value.copy(z);
    const gv = ground.visible;
    depthPass(D);
    bakeMat.uniforms.dmap.value = depthRT.texture;
    ground.visible = false;
    const hidden = [];
    for (const g of glassOverlays.concat(glowParts, carMirrorList.map(e => e.mesh))) if (g.visible) { g.visible = false; hidden.push(g); }
    const own = new Set(decalMeshes(D));
    for (const m of meshes) {
      if (own.has(m)) { m.userData.keep = m.material; m.material = bakeMat; m.userData.cull = m.frustumCulled; m.frustumCulled = false; }
      else if (m.visible) { m.visible = false; hidden.push(m); }
    }
    renderer.setRenderTarget(rt);
    renderer.setClearColor(0x000000, 0);
    renderer.clear();
    renderer.render(scene, camera);
    const buf = new Uint8Array(S * S * 4);
    renderer.readRenderTargetPixels(rt, 0, 0, S, S, buf);
    renderer.setRenderTarget(null);
    for (const m of own) { m.material = m.userData.keep; m.frustumCulled = m.userData.cull; }
    for (const m of hidden) m.visible = true;
    ground.visible = gv;
    const raw = document.createElement('canvas');
    raw.width = raw.height = S;
    raw.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(buf.buffer), S, S), 0, 0);
    const c = document.createElement('canvas');
    c.width = c.height = S;
    const cx = c.getContext('2d');
    for (const [dx, dy] of [[2, 0], [-2, 0], [0, 2], [0, -2], [1, 1], [-1, -1], [1, -1], [-1, 1], [1, 0], [-1, 0], [0, 1], [0, -1]]) cx.drawImage(raw, dx, dy);
    cx.drawImage(raw, 0, 0);
    A.setLive(L, c);
    if (keep) A.keepLive(L);
    return true;
  }

  function frameAt(hit, wPx, aspect) {
    const depth = camera.position.distanceTo(hit.point);
    const perPx = 2 * depth * Math.tan(camera.fov * Math.PI / 360) / H;
    const w = wPx * perPx, h = w / aspect;
    const right = new T.Vector3().setFromMatrixColumn(camera.matrixWorld, 0);
    return { p: hit.point.toArray(), z: hit.dir.clone().negate().toArray(), x: right.toArray(), w, h, depth: Math.max(w, h) * 0.6, rot: 0 };
  }

  function bodyAt(q) { const d = lookup(q[0], q[1]); return d && !d.blocked ? hitWorld(q) : null; }

  function bodyNear(p) {
    let hit = bodyAt(p);
    for (let r = 20; r < Math.min(W, H) / 2 && !hit; r += 20)
      for (let a = 0; a < 12 && !hit; a++) hit = bodyAt([p[0] + Math.cos(a * Math.PI / 6) * r, p[1] + Math.sin(a * Math.PI / 6) * r]);
    return hit;
  }
  function orient(box) {
    if (!model) return null;
    const b = layerScreenBox({ x: box[0], y: box[1], w: box[2], h: box[3], rot: 0, skew: 0 });
    const q = b && local((b.x0 + b.x1) / 2, (b.y0 + b.y1) / 2);
    if (!q || !q.vr) return null;
    const n = v => { const l = Math.hypot(v[0], v[1]) || 1; return [v[0] / l, v[1] / l]; };
    const ax = n(q.vr), dn = n([-q.vu[0], -q.vu[1]]), d = dn[0] * ax[0] + dn[1] * ax[1];
    return { ax, ay: n([dn[0] - d * ax[0], dn[1] - d * ax[1]]) };
  }
  async function project(L, src, aspect, box) {
    if (!model) return false;
    const b = layerScreenBox({ x: box[0], y: box[1], w: box[2], h: box[3], rot: 0, skew: 0 });
    let wPx = Math.min(280, W * 0.3), hit = null;
    if (b) {
      hit = bodyNear([(b.x0 + b.x1) / 2, (b.y0 + b.y1) / 2]);
      wPx = Math.max(40, Math.min(W * 0.6, b.x1 - b.x0 - 8, (b.y1 - b.y0 - 8) * aspect));
    }
    if (!hit) hit = bodyNear([W / 2, H / 2]);
    if (!hit) return false;
    const D = { src, ...frameAt(hit, wPx, aspect) };
    faceSurface(D);
    L.decal = D;
    let ok = false;
    try { ok = await bake(L, true); } catch (e) { ok = false; }
    if (!ok && L.decal === D) delete L.decal;
    return ok;
  }
  async function bakeNow(L) {
    if (!model || !L.decal) return false;
    try { return await bake(L, true); } catch (e) { return false; }
  }

  async function addDecal(url, name, at, aspect) {
    if (!model) return null;
    const hit = at ? bodyAt(at) : bodyNear([W / 2, H / 2]);
    if (!hit) return null;
    const src = A.addAsset(url);
    const L = A.newPaintLayer(name, { src, ...frameAt(hit, Math.min(280, W * 0.3), aspect || 1) });
    faceSurface(L.decal);
    try { await bake(L, true); } catch (e) { A.toast(e.message || String(e)); return null; }
    return L;
  }

  function moveDecal(L, p, grab) {
    const q = grab ? [p[0] - grab[0], p[1] - grab[1]] : p;
    const hit = bodyAt(q);
    if (!hit) return false;
    L.decal.p = hit.point.toArray();
    faceSurface(L.decal);
    return true;
  }

  const previewMat = new T.ShaderMaterial({
    transparent: true, depthWrite: false, blending: T.CustomBlending, blendSrc: T.SrcAlphaFactor, blendDst: T.OneMinusSrcAlphaFactor, blendSrcAlpha: T.ZeroFactor, blendDstAlpha: T.OneFactor, polygonOffset: true, polygonOffsetFactor: 0, polygonOffsetUnits: -4, side: T.DoubleSide,
    uniforms: { dec: { value: null }, dm: { value: new T.Matrix4() }, dir: { value: new T.Vector3() }, alpha: { value: 1 }, dmap: { value: depthRT.texture } },
    vertexShader: 'varying vec3 vW;varying vec3 vN;void main(){vec4 w=modelMatrix*vec4(position,1.0);vW=w.xyz;vN=normalize(mat3(modelMatrix)*normal);gl_Position=projectionMatrix*(modelViewMatrix*vec4(position,1.0));}',
    fragmentShader: '#include <packing>\nprecision highp float;uniform sampler2D dec;uniform sampler2D dmap;uniform mat4 dm;uniform vec3 dir;uniform float alpha;varying vec3 vW;varying vec3 vN;void main(){vec4 p=dm*vec4(vW,1.0);if(abs(p.x)>0.5||abs(p.y)>0.5||abs(p.z)>0.5)discard;if(dot(normalize(vN),dir)<0.2)discard;vec2 q=vec2(p.x+0.5,p.y+0.5);if(0.5-p.z>unpackRGBAToDepth(texture2D(dmap,q))+0.03)discard;vec4 c=texture2D(dec,q);gl_FragColor=vec4(c.rgb,c.a*alpha);}'
  });
  function startPreview(L) {
    const t = decTex.get(L.decal.src);
    if (!t || !model) return false;
    previewMat.uniforms.dec.value = t;
    previewMat.uniforms.alpha.value = L.opacity == null ? 1 : L.opacity;
    const parts = decalMeshes(L.decal).map(m => {
      const o = new T.Mesh(m.geometry, previewMat);
      o.frustumCulled = false; o.renderOrder = 10; o.castShadow = o.receiveShadow = false;
      m.add(o);
      return o;
    });
    const blank = document.createElement('canvas');
    blank.width = blank.height = 1;
    A.setLive(L, blank);
    preview = { L, parts };
    return true;
  }
  function showPreview() {
    const { inv, z } = decalMatrix(preview.L.decal);
    previewMat.uniforms.dm.value.copy(inv);
    previewMat.uniforms.dir.value.copy(z);
    depthPass(preview.L.decal);
    render();
  }
  function endPreview() {
    if (!preview) return;
    for (const o of preview.parts) o.removeFromParent();
    preview = null;
  }
  function liveDecal(L) {
    if (preview || startPreview(L)) showPreview(); else rebake(L, false);
  }

  function faceView(D) {
    D.z = camera.position.clone().sub(new T.Vector3(...D.p)).normalize().toArray();
    D.x = new T.Vector3().setFromMatrixColumn(camera.matrixWorld, 0).toArray();
  }
  function faceSurface(D) {
    if (faceCam) { faceView(D); return; }
    const at = new T.Vector3(...D.p), right = new T.Vector3().setFromMatrixColumn(camera.matrixWorld, 0), up = new T.Vector3().setFromMatrixColumn(camera.matrixWorld, 1);
    const toCam = camera.position.clone().sub(at).normalize(), sum = new T.Vector3(), body = meshes.filter(m => m.userData.body), q = new T.Vector3(), fn = new T.Vector3();
    for (let i = -1; i <= 1; i++) for (let j = -1; j <= 1; j++) {
      q.copy(at).addScaledVector(right, i * D.w * 0.4).addScaledVector(up, j * D.h * 0.4).project(camera);
      ray.setFromCamera(new T.Vector2(q.x, q.y), camera);
      const h = ray.intersectObjects(body, false)[0];
      if (!h || !h.face) continue;
      fn.copy(h.face.normal).transformDirection(h.object.matrixWorld);
      if (fn.dot(toCam) < 0) fn.negate();
      sum.add(fn);
    }
    if (sum.lengthSq() < 1e-8) { faceView(D); return; }
    D.z = sum.normalize().toArray();
    D.x = right.toArray();
  }
  function aimDecal(L) {
    if (!model || !L || !L.decal) return;
    faceSurface(L.decal);
    bakeAgain = null;
    bake(L, true).then(() => { A.commit(); drawOverlay(); });
  }

  let baking = false, bakeAgain = null;
  let wheelHit = null;
  function rebake(L, keep) {
    if (baking) { bakeAgain = { L, keep: keep || (bakeAgain && bakeAgain.keep) }; return; }
    baking = true;
    bake(L, keep).catch(() => { }).finally(() => requestAnimationFrame(() => { baking = false; const n = bakeAgain; bakeAgain = null; if (n) rebake(n.L, n.keep); }));
  }

  const POS_N = 2048;
  let posSoon = false;
  let posMap = null;
  const posMat = new T.ShaderMaterial({
    side: T.DoubleSide, blending: T.NoBlending,
    vertexShader: 'varying vec3 vW;void main(){vW=(modelMatrix*vec4(position,1.0)).xyz;gl_Position=vec4(uv.x*2.0-1.0,uv.y*2.0-1.0,0.0,1.0);}',
    fragmentShader: 'precision highp float;varying vec3 vW;void main(){gl_FragColor=vec4(vW,1.0);}'
  });
  function positions() {
    const body = meshes.filter(m => m.userData.body), key = model ? model.uuid + body.map(m => m.uuid).join() : '';
    if (posMap && posMap.key === key) return posMap;
    const rt = new T.WebGLRenderTarget(POS_N, POS_N, { type: T.FloatType, minFilter: T.NearestFilter, magFilter: T.NearestFilter });
    const hidden = [], gv = ground.visible;
    ground.visible = false;
    for (const m of meshes) if (m.userData.body) { m.userData.keep = m.material; m.material = posMat; m.userData.cull = m.frustumCulled; m.frustumCulled = false; } else if (m.visible) { m.visible = false; hidden.push(m); }
    const parts = [];
    scene.traverse(o => { if (o.visible && o !== scene && !meshes.includes(o) && o.isMesh && !body.some(m => m === o.parent)) { o.visible = false; parts.push(o); } });
    renderer.setRenderTarget(rt);
    renderer.setClearColor(0x000000, 0);
    renderer.clear();
    renderer.render(scene, camera);
    const buf = new Float32Array(POS_N * POS_N * 4);
    try { renderer.readRenderTargetPixels(rt, 0, 0, POS_N, POS_N, buf); } catch (e) { buf.fill(0); }
    renderer.setRenderTarget(null);
    for (const m of meshes) if (m.userData.body) { m.material = m.userData.keep; m.frustumCulled = m.userData.cull; }
    for (const o of hidden.concat(parts)) o.visible = true;
    ground.visible = gv;
    rt.dispose();
    posMap = { key, buf };
    return posMap;
  }
  function posAt(buf, x, y) {
    const i = (Math.min(POS_N - 1, Math.max(0, Math.round(y))) * POS_N + Math.min(POS_N - 1, Math.max(0, Math.round(x)))) * 4;
    return buf[i + 3] > 0.5 ? [buf[i], buf[i + 1], buf[i + 2]] : null;
  }
  function posNear(buf, x, y) {
    const cx = Math.round(x), cy = Math.round(y);
    for (let r = 0; r <= 24; r += 2) for (let oy = -r; oy <= r; oy += 2) for (let ox = -r; ox <= r; ox += 2) {
      if (Math.max(Math.abs(ox), Math.abs(oy)) !== r) continue;
      const p = posAt(buf, cx + ox, cy + oy);
      if (p) return p;
    }
    return null;
  }
  function nearestTexel(buf, p) {
    let best = Infinity, bx = -1, by = -1;
    for (let y = 0; y < POS_N; y += 4) for (let x = 0, i = y * POS_N * 4; x < POS_N; x += 4, i += 16) {
      if (buf[i + 3] < 0.5) continue;
      const dx = buf[i] - p[0], dy = buf[i + 1] - p[1], dz = buf[i + 2] - p[2], d = dx * dx + dy * dy + dz * dz;
      if (d < best) { best = d; bx = x; by = y; }
    }
    if (bx < 0) return null;
    const x0 = bx, y0 = by;
    for (let y = Math.max(0, y0 - 4); y <= Math.min(POS_N - 1, y0 + 4); y++) for (let x = Math.max(0, x0 - 4); x <= Math.min(POS_N - 1, x0 + 4); x++) {
      const i = (y * POS_N + x) * 4;
      if (buf[i + 3] < 0.5) continue;
      const dx = buf[i] - p[0], dy = buf[i + 1] - p[1], dz = buf[i + 2] - p[2], d = dx * dx + dy * dy + dz * dz;
      if (d < best) { best = d; bx = x; by = y; }
    }
    return [bx, by];
  }
  function mirrorSpot(L) {
    if (!model || carBox.isEmpty()) return null;
    const buf = positions().buf, k = POS_N / A.S();
    const side = carBox.max.x - carBox.min.x <= carBox.max.z - carBox.min.z ? 0 : 2, mid = side ? (carBox.min.z + carBox.max.z) / 2 : (carBox.min.x + carBox.max.x) / 2;
    const across = (x, y, near) => {
      const p = near ? posNear(buf, x * k, y * k) : posAt(buf, x * k, y * k);
      if (!p) return null;
      p[side] = 2 * mid - p[side];
      const t = nearestTexel(buf, p);
      return t && [t[0] / k, t[1] / k];
    };
    const c = across(L.x, L.y, true);
    if (!c) return null;
    const slope = (d, ox, oy) => {
      const a = across(L.x + ox * d, L.y + oy * d), b = across(L.x - ox * d, L.y - oy * d);
      if (a && b) return [(a[0] - b[0]) / (2 * d), (a[1] - b[1]) / (2 * d)];
      if (a) return [(a[0] - c[0]) / d, (a[1] - c[1]) / d];
      if (b) return [(c[0] - b[0]) / d, (c[1] - b[1]) / d];
      return null;
    };
    for (let d = Math.max(6 / k, Math.min(L.w || 0, L.h || 0) / 4); d >= 2 / k; d /= 2) {
      const u = slope(d, 1, 0), v = slope(d, 0, 1);
      if (u && v && Math.hypot(...u) > 0.05 && Math.hypot(...v) > 0.05) return { x: c[0], y: c[1], u, v };
    }
    return null;
  }
  function startMask(d) {
    const m = positions(), c = document.createElement('canvas');
    c.width = c.height = POS_N;
    const k = POS_N / A.S(), at = posAt(m.buf, d.x * k, d.y * k);
    if (!at) return null;
    reach = { c, k, last: at };
    growMask(d, at);
    return c;
  }
  let reach = null;
  let reachCan = null;
  function reachTmp(w, h) { if (!reachCan || reachCan.width < w || reachCan.height < h) { reachCan = document.createElement('canvas'); reachCan.width = Math.max(w, reachCan ? reachCan.width : 0); reachCan.height = Math.max(h, reachCan ? reachCan.height : 0); } const x = reachCan.getContext('2d', { willReadFrequently: false }); x.clearRect(0, 0, w, h); return x; }
  function growMask(d, at) {
    const m = posMap, R = reach;
    if (!m || !R) return;
    const k = R.k, cx = d.x * k, cy = d.y * k, r = Math.max(2, A.brush.size / 2 * k);
    let w3 = Infinity;
    for (const [ox, oy] of [[r, 0], [-r, 0], [0, r], [0, -r]]) { const q = posAt(m.buf, cx + ox, cy + oy); if (q) { const dd = Math.hypot(q[0] - at[0], q[1] - at[1], q[2] - at[2]); if (dd > 0) w3 = Math.min(w3, dd); } }
    if (!isFinite(w3)) w3 = 0.05;
    if (R.lx != null && Math.hypot(cx - R.lx, cy - R.ly) < r * 0.08) return;
    const lim = w3 * 1.35, a = R.last, ab = [at[0] - a[0], at[1] - a[1], at[2] - a[2]], ab2 = ab[0] * ab[0] + ab[1] * ab[1] + ab[2] * ab[2];
    const span = Math.ceil(r * 1.6 + (ab2 > 0 ? Math.hypot(d.x * k - (R.lx ?? cx), d.y * k - (R.ly ?? cy)) : 0));
    const x0 = Math.max(0, Math.floor(cx - span)), y0 = Math.max(0, Math.floor(cy - span)), x1 = Math.min(POS_N, Math.ceil(cx + span)), y1 = Math.min(POS_N, Math.ceil(cy + span));
    if (x1 <= x0 || y1 <= y0) return;
    // A wide brush tests every 2nd or 4th pixel of the reach map and widens the mask's edge by as much: an 800 px
    // brush otherwise walks 1.6 million pixels on every pointer move.
    const st = r >= 256 ? 4 : r >= 96 ? 2 : 1, w = Math.ceil((x1 - x0) / st), h = Math.ceil((y1 - y0) / st), img = new ImageData(w, h), px = img.data, buf = m.buf, lim2 = lim * lim, ax = a[0], ay = a[1], az = a[2], bx = ab[0], by = ab[1], bz = ab[2];
    let any = false;
    for (let y = y0, row = 0; y < y1; y += st, row++) {
      let i = (y * POS_N + x0) * 4, o = row * w * 4;
      for (let x = x0; x < x1; x += st, i += 4 * st, o += 4) {
        if (buf[i + 3] < 0.5) continue;
        const px0 = buf[i] - ax, py0 = buf[i + 1] - ay, pz0 = buf[i + 2] - az;
        let t = ab2 > 0 ? (px0 * bx + py0 * by + pz0 * bz) / ab2 : 0;
        t = t < 0 ? 0 : t > 1 ? 1 : t;
        const qx = px0 - bx * t, qy = py0 - by * t, qz = pz0 - bz * t;
        if (qx * qx + qy * qy + qz * qz > lim2) continue;
        px[o + 3] = 255; any = true;
      }
    }
    if (any) {
      const t = reachTmp(w, h);
      t.putImageData(img, 0, 0);
      const cx2 = R.c.getContext('2d'), e = st > 1 ? 2 + st : 2;
      cx2.imageSmoothingEnabled = false;
      for (const [ox, oy] of [[0, 0], [e, 0], [-e, 0], [0, e], [0, -e]]) cx2.drawImage(t.canvas, 0, 0, w, h, x0 + ox, y0 + oy, w * st, h * st);
    }
    R.last = at; R.lx = cx; R.ly = cy;
  }
  function reachTo(d) {
    if (!reach || !posMap) return;
    const at = posAt(posMap.buf, d.x * reach.k, d.y * reach.k);
    if (at) growMask(d, at);
  }
  function brushTo(p, pr = 1) {
    const d = lookup(p[0], p[1]);
    if (!d || d.blocked) { drag.lost = true; return; }
    if (reach && drag.lost) { reach.last = posAt(posMap.buf, d.x * reach.k, d.y * reach.k) || reach.last; reach.lx = reach.ly = null; }
    if (reach) reachTo(d);
    if (drag.lost || !drag.last) { A.strokeJump(d.x, d.y, pr); }
    else {
      const m = lookup((p[0] + drag.lastP[0]) / 2, (p[1] + drag.lastP[1]) / 2);
      const ex = (d.x + drag.last.x) / 2, ey = (d.y + drag.last.y) / 2, span = Math.hypot(d.x - drag.last.x, d.y - drag.last.y);
      const sameIsland = m && !m.blocked && Math.hypot(m.x - ex, m.y - ey) <= Math.max(6, span * 0.2);
      if (sameIsland || span < Math.max(4, A.brush.size * 0.25)) A.strokeTo(d.x, d.y, pr); else A.strokeJump(d.x, d.y, pr);
    }
    drag.lost = false; drag.last = d; drag.lastP = p;
  }

  let picking = false;
  const partBtn = wrap.querySelector('[data-v3=part]');
  partBtn.addEventListener('click', () => {
    if (!model) return;
    picking = !picking;
    partBtn.setAttribute('aria-pressed', picking);
    if (picking) A.toast('Click the part your paint goes on.');
  });
  function pickPart(p) {
    const ndc = new T.Vector2(p[0] / W * 2 - 1, 1 - p[1] / H * 2);
    ray.setFromCamera(ndc, camera);
    const h = ray.intersectObjects(meshes.filter(m => m.visible), false)[0];
    if (!h) { A.toast('Nothing there. Click on the model.'); return; }
    const img = h.object.userData.orig && h.object.userData.orig.map && h.object.userData.orig.map.image;
    const list = img ? meshes.filter(m => m.userData.orig && m.userData.orig.map && m.userData.orig.map.image === img) : [h.object];
    setBody(list);
    try { localStorage.setItem(partKey(), JSON.stringify(list.map(m => meshes.indexOf(m)))); } catch (e) { }
    picking = false; partBtn.setAttribute('aria-pressed', 'false');
    redraw();
    A.toast('Your paint now goes on that part.');
  }

  gl.addEventListener('contextmenu', e => e.preventDefault());
  gl.addEventListener('auxclick', e => e.preventDefault());
  gl.addEventListener('pointerdown', e => {
    if (!model) return;
    gl.setPointerCapture(e.pointerId);
    const p = pos(e), tool = A.tool();
    if (e.button === 1 || (e.button === 2 && e.shiftKey)) { drag = { mode: 'pan', p }; return; }
    if (e.button === 2 || (e.button === 0 && A.space())) { if (cam.free && !fly.keys.size) pivotOnCar(); drag = { mode: 'orbit', p, p0: p, right: e.button === 2 }; return; }
    if (e.button !== 0) return;
    if (picking) { pickPart(p); return; }
    const d0 = lookup(p[0], p[1]), onCar = !!(d0 && !d0.blocked);
    if (e.altKey && ['brush', 'bucket', 'gradient', 'eyedrop'].includes(tool)) { if (onCar) A.pickAt(d0.x, d0.y, tool === 'eyedrop'); return; }
    if (tool === 'clone' && e.altKey) {
      if (onCar) A.cloneAt(d0.x, d0.y);
      return;
    }
    if (A.BRUSH_TOOLS.has(tool)) {
      const d = lookup(p[0], p[1]);
      if (!d || d.blocked) return;
      reach = null;
      if (A.strokeClip) A.strokeClip(startMask(d));
      drag = A.startStroke(d.x, d.y, A.pressOf(e)) ? { mode: 'brush', last: d, lastP: p } : null;
      return;
    }
    if (tool === 'bucket' || tool === 'wand') {
      const d = lookup(p[0], p[1]);
      if (d && !d.blocked) {
        if (tool === 'bucket') A.bucketFill(d.x, d.y);
        else A.areaWand(d.x, d.y, e.shiftKey ? 'add' : e.altKey ? 'sub' : 'new');
      }
      return;
    }
    if (tool === 'select') {
      const lh = layerHandleAt(p);
      if (lh) {
        const L = lh.L, mid = lh.f.mid;
        drag = { mode: 'layerEdit', kind: lh.kind, L, mid, d0: Math.hypot(p[0] - mid[0], p[1] - mid[1]) || 1, a0: Math.atan2(p[1] - mid[1], p[0] - mid[0]), w: L.w, h: L.h, rot: L.rot || 0, turn: mapTurn(mid, p), moved: false };
        return;
      }
      const h = decalHandleAt(p);
      if (h) {
        const D = h.L.decal;
        faceSurface(D);
        h.f = decalFrame(D);
        drag = { mode: 'decalEdit', kind: h.kind, L: h.L, mid: h.f.mid, d0: Math.hypot(p[0] - h.f.mid[0], p[1] - h.f.mid[1]) || 1, a0: Math.atan2(p[1] - h.f.mid[1], p[0] - h.f.mid[0]), w: D.w, h: D.h, depth: D.depth, rot: D.rot || 0, moved: false };
        return;
      }
    }
    if (tool === 'select' && onCar) {
      const L = topLayerAt(d0);
      if (L && L.decal) {
        const sels = A.sels();
        if (e.shiftKey || e.ctrlKey) A.toggle(L); else if (!sels.includes(L)) A.selectLayer(L, !e.altKey);
        const mid = decalFrame(L.decal).mid; drag = { mode: 'decal', L, grab: [p[0] - mid[0], p[1] - mid[1]], moved: false }; redraw(); return;
      }
    }
    if (onCar) {
      const r = A.down3d(e, d0, viewK());
      if (r === 'drag') { drag = { mode: 'edit' }; redraw(); return; }
      if (r === 'done') { if (tool === 'eyedrop') drawOverlay(); else redraw(); return; }
    }
    drag = { mode: 'orbit', p, p0: p, still: true, clear: tool === 'select' && !e.shiftKey && !e.ctrlKey };
  });
  gl.addEventListener('pointermove', e => {
    const p = pos(e);
    hover = p;
    if (!drag) {
      if (A.BRUSH_TOOLS.has(A.tool())) drawOverlay();
      if (A.link) { noWait = true; let d = null; try { d = model ? lookup(p[0], p[1]) : null; } finally { noWait = false; } A.link(d && !d.blocked ? d : null); }
      return;
    }
    if (drag.mode === 'orbit' && drag.look) {
      cam.yaw -= (p[0] - drag.p[0]) * 0.004;
      cam.pitch = Math.max(-1.45, Math.min(1.45, cam.pitch + (p[1] - drag.p[1]) * 0.004));
      keepInRoom(cam.target.copy(camera.position).addScaledVector(viewDir(cam.yaw, cam.pitch), -cam.dist));
      drag.p = p; place(); return;
    }
    if (drag.mode === 'orbit' && drag.still) return;
    if (drag.mode === 'orbit') {
      cam.yaw -= (p[0] - drag.p[0]) * 0.008;
      cam.pitch = Math.max(-1.45, Math.min(1.45, cam.pitch + (p[1] - drag.p[1]) * 0.008));
      drag.p = p; place(); return;
    }
    if (drag.mode === 'pan') {
      const k = cam.dist * 2 * Math.tan(camera.fov * Math.PI / 360) / H;
      const right = new T.Vector3().setFromMatrixColumn(camera.matrixWorld, 0), up = new T.Vector3().setFromMatrixColumn(camera.matrixWorld, 1);
      keepInRoom(cam.target.addScaledVector(right, -(p[0] - drag.p[0]) * k).addScaledVector(up, (p[1] - drag.p[1]) * k));
      drag.p = p; place(); return;
    }
    if (drag.mode === 'brush') {
      const evs = e.getCoalescedEvents ? e.getCoalescedEvents() : [];
      if (evs.length > 1) { const r = gl.getBoundingClientRect(); for (const ce of evs) brushTo([ce.clientX - r.left, ce.clientY - r.top], A.pressOf(ce)); }
      else brushTo(p, A.pressOf(e));
      return;
    }
    if (drag.mode === 'edit') { const d = lookup(p[0], p[1]); if (d && !d.blocked) A.move3d(e, d); return; }
    if (drag.mode === 'decal') {
      if (moveDecal(drag.L, p, drag.grab)) { drag.moved = true; liveDecal(drag.L); }
      return;
    }
    if (drag.mode === 'decalEdit') {
      const D = drag.L.decal;
      if (drag.kind === 'size') { const k = Math.max(0.05, Math.hypot(p[0] - drag.mid[0], p[1] - drag.mid[1]) / drag.d0); D.w = drag.w * k; D.h = drag.h * k; D.depth = drag.depth * k; }
      else { let r = drag.rot - (Math.atan2(p[1] - drag.mid[1], p[0] - drag.mid[0]) - drag.a0) * 180 / Math.PI; if (e.shiftKey) r = Math.round(r / 15) * 15; D.rot = ((r % 360) + 540) % 360 - 180; }
      drag.moved = true; liveDecal(drag.L); drawOverlay();
      return;
    }
    if (drag.mode === 'layerEdit') {
      const L = drag.L;
      if (drag.kind === 'size') { const k = Math.max(0.05, Math.hypot(p[0] - drag.mid[0], p[1] - drag.mid[1]) / drag.d0); L.w = drag.w * k; L.h = drag.h * k; }
      else { let r = drag.rot + drag.turn * (Math.atan2(p[1] - drag.mid[1], p[0] - drag.mid[0]) - drag.a0) * 180 / Math.PI; if (e.shiftKey) r = Math.round(r / 15) * 15; L.rot = Math.round((((r % 360) + 540) % 360 - 180) * 10) / 10; }
      drag.moved = true; if (A.shapeDrag) A.shapeDrag(true); A.draw(); A.sync();
      return;
    }
    if (drag.mode === 'move') {
      const d = lookup(p[0], p[1]);
      if (!d || d.blocked) return;
      drag.moved = true;
      if (A.shapeDrag) A.shapeDrag(true);
      for (const s of drag.st) { s.L.x = s.x + d.x - drag.start.x; s.L.y = s.y + d.y - drag.start.y; }
      A.draw(); A.sync();
    }
  });
  function up(e) {
    if (!drag) return;
    if (A.shapeDrag) A.shapeDrag(false);
    if (drag.right) { fly.keys.clear(); fly.fast = false; }
    if (drag.mode === 'edit') { drag = null; A.up3d(e); redraw(); return; }
    if (drag.mode === 'orbit' || drag.mode === 'pan') {
      const p = pos(e), still = drag.p0 && Math.hypot(p[0] - drag.p0[0], p[1] - drag.p0[1]) < 4, clear = drag.mode === 'orbit' && drag.clear && still && A.sels().length;
      const menu = drag.mode === 'orbit' && drag.right && still && A.layerMenu;
      drag = null;
      if (menu) {
        const d = lookup(p[0], p[1]), L = d && !d.blocked ? topLayerAt(d) : null;
        drawOverlay();
        if (L || A.sels().length) A.layerMenu(e.clientX, e.clientY, L);
        return;
      }
      if (clear) { A.setSels([]); A.ui(); redraw(); } else drawOverlay();
      return;
    }
    if (drag.mode === 'brush') A.endStroke();
    else if ((drag.mode === 'move' || drag.mode === 'layerEdit') && drag.moved) A.commit();
    else if ((drag.mode === 'decal' || drag.mode === 'decalEdit') && drag.moved) { const L = drag.L; drag = null; bakeAgain = null; endPreview(); bake(L, true).then(() => { A.commit(); render(); }); return; }
    drag = null;
  }
  gl.addEventListener('pointerup', up);
  gl.addEventListener('pointercancel', up);
  gl.addEventListener('dblclick', () => { if (model) { A.dbl3d(); redraw(); } });
  gl.addEventListener('pointerleave', () => { if (!drag) { hover = null; drawOverlay(); if (A.link) A.link(null); } });
  gl.addEventListener('wheel', e => {
    e.preventDefault();
    const dec = A.sels().filter(l => l.decal);
    if (dec.length && (e.ctrlKey || e.altKey)) {
      for (const L of dec) {
        if (e.ctrlKey) { const k = Math.exp(-e.deltaY * 0.0012); L.decal.w *= k; L.decal.h *= k; L.decal.depth *= k; }
        else L.decal.rot = ((L.decal.rot || 0) + (e.deltaY > 0 ? -5 : 5)) % 360;
        rebake(L, false);
      }
      clearTimeout(scaleT); scaleT = setTimeout(() => { for (const L of dec) rebake(L, true); setTimeout(A.commit, 300); }, 400);
      return;
    }
    const sel = A.sels().filter(l => !A.fixed(l));
    if (sel.length && (e.ctrlKey || e.altKey)) {
      if (e.ctrlKey) {
        const k = Math.exp(-e.deltaY * 0.0012);
        for (const L of sel) for (const q of ['w', 'h', ...A.SCALED.filter(q => q !== 'w' && q !== 'h')]) if (typeof L[q] === 'number') L[q] *= k;
      } else {
        for (const L of sel) L.rot = Math.round((((L.rot + (e.deltaY > 0 ? 5 : -5)) % 360) + 540) % 360 - 180);
      }
      A.draw(); A.sync();
      clearTimeout(scaleT); scaleT = setTimeout(A.commit, 400);
      return;
    }
    if (drag && drag.right) {
      fly.speed = Math.max(0.1, Math.min(8, fly.speed * Math.exp(-e.deltaY * 0.0015)));
      return;
    }
    const zdir = viewDir(cam.yaw, cam.pitch);
    const close = radius * 0.08, far = Math.max(close, roomReach(zdir, radius * 2.4) * (garageSet.room ? ROOM_ZOOM : 1));
    const want = cam.dist * Math.exp(e.deltaY * 0.0012);
    if (e.deltaY < 0 && want < close) {
      const step = Math.max(cam.dist - want, radius * 0.012 * Math.min(4, -e.deltaY / 25));
      const keep = Math.max(close, cam.dist - step);
      keepInRoom(cam.target.addScaledVector(zdir, -(step - (cam.dist - keep))));
      cam.dist = keep;
    } else {
      const next = Math.max(close, Math.min(want, Math.max(far, cam.dist)));
      const pw = pos(e), now = performance.now();
      if (!(wheelHit && wheelHit.inn === e.deltaY < 0 && now - wheelHit.t < 150 && Math.hypot(pw[0] - wheelHit.p[0], pw[1] - wheelHit.p[1]) < 4)) wheelHit = { t: now, p: pw, inn: e.deltaY < 0, hit: e.deltaY < 0 ? pointAt(pw) : null };
      else wheelHit.t = now;
      const hit = e.deltaY < 0 ? wheelHit.hit : null;
      if (hit) keepInRoom(cam.target.sub(hit).multiplyScalar(next / cam.dist).add(hit));
      cam.dist = next;
    }
    place();
  }, { passive: false });
  function pointAt(p) {
    if (!W || !H) return null;
    ray.setFromCamera(new T.Vector2(p[0] / W * 2 - 1, 1 - p[1] / H * 2), camera);
    const h = ray.intersectObjects(meshes.filter(m => m.visible), false)[0];
    return h ? h.point.clone() : null;
  }
  function startLook() {
    drag.look = true;
    lookFromHere();
  }
  function pivotOnCar() {
    const ahead = viewDir(cam.yaw, cam.pitch).negate(), d = Math.max(radius * 0.25, ahead.dot(carCenter.clone().sub(camera.position)));
    cam.dist = shown.dist = d;
    cam.target.copy(camera.position).addScaledVector(ahead, d);
    shown.at.copy(cam.target);
  }
  function lookFromHere() {
    cam.free = cam.free || camera.fov;
    cam.dist = shown.dist = Math.min(cam.dist, radius * 0.25);
    keepInRoom(cam.target.copy(camera.position).addScaledVector(viewDir(cam.yaw, cam.pitch), -cam.dist));
    shown.at.copy(cam.target);
  }
  const WALK_KEYS = new Set(['KeyW', 'KeyA', 'KeyS', 'KeyD']);
  addEventListener('keydown', e => {
    if (!on || !model || e.ctrlKey || e.metaKey || e.altKey) return;
    const t = e.target, typing = t && (t.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(t.tagName));
    const looking = !!(drag && drag.right);
    if (typing || !(looking || WALK_KEYS.has(e.code))) return;
    if (e.key === 'Shift') { fly.fast = true; return; }
    if (!FLY_KEYS[e.code]) return;
    e.preventDefault(); e.stopImmediatePropagation();
    if (looking && !drag.look) startLook();
    else if (!looking && !fly.keys.size && cam.dist > radius * 0.25 * 1.001) lookFromHere();
    fly.fast = e.shiftKey;
    fly.keys.add(e.code);
    kick();
  }, true);
  addEventListener('keyup', e => {
    if (e.key === 'Shift') fly.fast = false;
    if (fly.keys.delete(e.code)) { e.preventDefault(); e.stopImmediatePropagation(); }
  }, true);
  addEventListener('blur', () => { fly.keys.clear(); fly.fast = false; });

  function layerOn(r, sc, cam, geo, mat) { mat.polygonOffset = true; mat.polygonOffsetFactor = -1; mat.polygonOffsetUnits = -4; }
  function layerOff(r, sc, cam, geo, mat) { mat.polygonOffset = false; mat.polygonOffsetFactor = 0; mat.polygonOffsetUnits = 0; }
  function markInside() {
    let changed = false;
    const users = new Map();
    for (const m of meshes) for (const x of [m.material, m.userData.orig]) if (x && x.isMeshStandardMaterial) { if (!users.has(x)) users.set(x, []); users.get(x).push(m); }
    for (const [x, list] of users) {
      const on = !list.some(m => m.userData.body || m.userData.glass || m.userData.wheelPart);
      const has = !!(x.defines && 'INSIDE_PART' in x.defines);
      if (on === has) continue;
      x.defines = { ...(x.defines || {}) };
      if (on) Object.assign(x.defines, { INSIDE_PART: '', INSIDE_LO: INSIDE_SPAN[0].toFixed(2), INSIDE_HI: INSIDE_SPAN[1].toFixed(2) }); else { delete x.defines.INSIDE_PART; delete x.defines.INSIDE_LO; delete x.defines.INSIDE_HI; }
      x.needsUpdate = true; changed = true;
    }
    if (changed) rewarm();
  }
  function mostlyEnclosed(at) {
    let dark = 0;
    for (let i = 0; i < at.count; i++) if (at.array[i * 2] < 0.3) dark++;
    return dark > at.count / 2;
  }
  function markLayers(list) {
    const main = list.reduce((a, b) => (!a || b.geometry.attributes.position.count > a.geometry.attributes.position.count ? b : a), null);
    for (const m of meshes) {
      const layer = !!main && m !== main && list.includes(m) && !m.userData.inside;
      m.userData.layer = layer;
      m.onBeforeRender = layer ? layerOn : () => {};
      m.onAfterRender = layer ? layerOff : () => {};
    }
  }
  function setBody(list) {
    for (const m of meshes) { m.userData.body = false; m.material = m.userData.orig; }
    for (const m of list) { m.userData.body = true; m.material = bodyMat; }
    markLayers(list);
    setBodyGlass(list);
    pickDirty = true;
    applyLook();
  }

  const partKey = () => 'liveryshop-part:' + loadedKey;

  function bakedFact(kind, m, work) {
    const i = meshes.indexOf(m), known = baked && baked[kind] ? baked[kind][i] : undefined;
    const v = known === 0 || known === 1 ? known === 1 : work();
    facts[kind][i] = v ? 1 : 0;
    return v;
  }
  const holes = new WeakMap();
  function seeThrough(img) {
    if (holes.has(img)) return holes.get(img);
    let r = false;
    try {
      const s = Math.min(1024, img.width), t = Math.max(1, Math.round(img.height * s / img.width)), c = document.createElement('canvas');
      c.width = s; c.height = t;
      const x = c.getContext('2d');
      x.drawImage(img, 0, 0, s, t);
      const d = x.getImageData(0, 0, s, t).data;
      let clear = 0;
      for (let i = 3; i < d.length; i += 4) if (d[i] < 128) clear++;
      const f = clear / (s * t);
      r = f > 0.0005 && f < 0.98;
    } catch (e) { }
    holes.set(img, r);
    return r;
  }
  const alphaPixels = new WeakMap();
  function alphaOf(img) {
    let a = alphaPixels.get(img);
    if (a) return a;
    const c = document.createElement('canvas');
    c.width = c.height = 512;
    const x = c.getContext('2d');
    x.drawImage(img, 0, 0, 512, 512);
    a = x.getImageData(0, 0, 512, 512).data;
    alphaPixels.set(img, a);
    return a;
  }
  const GLASS_CURVE = 3;
  function glassy(m, map) {
    try {
      const uv = m.geometry.attributes.uv, idx = m.geometry.index;
      if (!uv) return false;
      const a = alphaOf(map.image), tris = (idx ? idx.count : uv.count) / 3, step = Math.max(1, Math.floor(tris / 3000));
      let part = 0, clear = 0, all = 0;
      for (let t = 0; t < tris; t += step) {
        let u = 0, v = 0;
        for (let j = 0; j < 3; j++) { const k = idx ? idx.getX(t * 3 + j) : t * 3 + j; u += uv.getX(k) / 3; v += uv.getY(k) / 3; }
        u -= Math.floor(u); v -= Math.floor(v);
        if (map.flipY) v = 1 - v;
        const al = a[(Math.min(511, Math.floor(v * 512)) * 512 + Math.min(511, Math.floor(u * 512))) * 4 + 3];
        if (al >= 8 && al < 248) part++;
        else if (al < 8) clear++;
        all++;
      }
      return all > 0 && (part / all > 0.3 || clear / all > 0.9);
    } catch (e) { return false; }
  }
  function makeGlass(mat, band) {
    const glass = mat.clone();
    glass.transparent = true; glass.alphaTest = 0; glass.depthWrite = false;
    glass.roughness = Math.min(glass.roughness, 0.06); glass.metalness = 0; glass.normalMap = null;
    glass.blending = T.CustomBlending; glass.blendSrc = T.OneFactor; glass.blendDst = T.OneMinusSrcAlphaFactor;
    glass.userData.occ = false;
    glass.defines = Object.assign({}, glass.defines, { CAR_GLASS: '' });
    glass.onBeforeCompile = sh => {
      sharpEnv(sh, 'vGlassW');
      ringSpecPatch(sh, 'vGlassW', '1.0');
      sh.uniforms.glassSpec = glassSpecU;
      sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>\nuniform float glassSpec;');
      if (!sh.fragmentShader.startsWith('#define NO_RECT_SPEC')) sh.fragmentShader = '#define NO_RECT_SPEC\n#define RECT_SHEEN ' + RECT_SHEEN.toFixed(3) + '\n' + sh.fragmentShader;
      sh.fragmentShader = sh.fragmentShader
        .replace('#include <tonemapping_fragment>', (band ? 'if ( diffuseColor.a >= 0.5 || diffuseColor.a < 0.02 ) discard;\n' : '') + 'float glassA = pow( diffuseColor.a, ' + GLASS_CURVE.toFixed(1) + ' );\ngl_FragColor = vec4( min( ( reflectedLight.directDiffuse + reflectedLight.indirectDiffuse ) * glassA + reflectedLight.indirectSpecular * glassSpec + reflectedLight.directSpecular + totalEmissiveRadiance, vec3( 64.0 ) ), glassA );\n#include <tonemapping_fragment>');
    };
    glass.customProgramCacheKey = () => band ? 'clearGlassBand5' : 'clearGlass5';
    return glass;
  }
  let bodyShadowCut = [];
  function glassShadowDepth(map) {
    const d = new T.MeshDepthMaterial({ depthPacking: T.RGBADepthPacking });
    d.onBeforeCompile = sh => {
      sh.uniforms.cutMap = { value: map };
      sh.vertexShader = sh.vertexShader.replace('#include <common>', '#include <common>' + String.fromCharCode(10) + 'varying vec2 vCutUv;').replace('#include <begin_vertex>', '#include <begin_vertex>' + String.fromCharCode(10) + 'vCutUv = uv;');
      sh.fragmentShader = sh.fragmentShader.replace('#include <common>', '#include <common>' + String.fromCharCode(10) + 'uniform sampler2D cutMap;varying vec2 vCutUv;').replace('#include <clipping_planes_fragment>', '#include <clipping_planes_fragment>' + String.fromCharCode(10) + 'if ( texture2D( cutMap, vCutUv ).a < 0.5 ) discard;');
    };
    d.customProgramCacheKey = () => 'glass-shadow-cut';
    return d;
  }
  function setBodyGlass(list) {
    for (const g of glassOverlays) { if (g.parent) g.parent.remove(g); g.material.dispose(); }
    glassOverlays = [];
    bodyGlassU.bodyGlassOn.value = 0;
    for (const m of bodyShadowCut) { if (m.customDepthMaterial) m.customDepthMaterial.dispose(); m.customDepthMaterial = undefined; }
    bodyShadowCut = [];
    const orig = list.length && list[0].userData.orig, map = orig && orig.map;
    if (!map || !map.image || !bakedFact('see', list[0], () => seeThrough(map.image))) { orderGlass(); return; }
    bodyGlassU.bodyGlassMap.value = map;
    bodyGlassU.bodyGlassOn.value = 1;
    const glass = makeGlass(orig, true);
    for (const m of list) {
      const g = new T.Mesh(m.geometry, glass);
      g.castShadow = false; g.receiveShadow = true;
      m.add(g);
      m.customDepthMaterial = glassShadowDepth(map);
      bodyShadowCut.push(m);
      glassOverlays.push(g);
    }
    orderGlass();
  }
  function orderGlass() {
    const panes = meshes.filter(m => m.userData.glass).concat(glassOverlays);
    const size = m => m.geometry.attributes.position ? m.geometry.attributes.position.count : 0;
    panes.sort((a, b) => size(b) - size(a));
    panes.forEach((m, i) => { m.renderOrder = i + 1; });
  }
  function cutOut(m, isBody) {
    const mat = m.userData.orig, map = mat && mat.map;
    if (!map || !map.image) return;
    if (!isBody && (mat.transparent || bakedFact('glassy', m, () => glassy(m, map)))) {
      const glass = makeGlass(mat, false);
      m.material = m.userData.orig = glass;
      m.userData.glass = true;
      m.castShadow = false;
      m.userData.depthMat = new T.MeshDepthMaterial({ depthPacking: T.RGBADepthPacking, side: T.DoubleSide, map, alphaTest: 0.9 });
    } else {
      if (!bakedFact('see', m, () => seeThrough(map.image))) return;
      mat.alphaTest = 0.5; mat.transparent = false; mat.needsUpdate = true;
      m.userData.depthMat = new T.MeshDepthMaterial({ depthPacking: T.RGBADepthPacking, side: T.DoubleSide, map, alphaTest: 0.5 });
    }
    m.userData.pick = new T.ShaderMaterial({
      side: T.DoubleSide, blending: T.NoBlending, uniforms: { map: { value: map } },
      vertexShader: 'varying vec2 vU;void main(){vU=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0);}',
      fragmentShader: 'uniform sampler2D map;varying vec2 vU;void main(){if(texture2D(map,vU).a<0.5)discard;gl_FragColor=vec4(0.0,0.0,0.0,0.5);}'
    });
  }

  function findBody(root) {
    const groups = new Map(), livery = new Set();
    root.traverse(o => {
      if (!o.isMesh) return;
      meshes.push(o);
      o.userData.orig = o.material;
      const img = o.material && o.material.map && o.material.map.image;
      const n = o.geometry.attributes.position ? o.geometry.attributes.position.count : 0;
      if (img && img.width === img.height && img.width >= 1024) {
        groups.set(img, (groups.get(img) || 0) + n);
        if (/^R8G8B8A8/.test(o.material.userData.sourceFormat || '')) livery.add(img);
      }
    });
    let best = null, most = 0;
    const paintSize = [...groups.keys()].some(i => i.width === 2048);
    const liveryOnly = [...livery].some(i => !paintSize || i.width === 2048);
    for (const [img, n] of groups) if ((!paintSize || img.width === 2048) && (!liveryOnly || livery.has(img)) && n > most) { most = n; best = img; }
    let body = meshes.filter(m => best && m.material.map && m.material.map.image === best);
    if (!body.length && meshes.length) body = [meshes.reduce((a, b) => (a.geometry.attributes.position.count >= b.geometry.attributes.position.count ? a : b))];
    try {
      const saved = JSON.parse(localStorage.getItem(partKey()) || 'null');
      if (Array.isArray(saved) && saved.length && saved.every(i => Number.isInteger(i) && i >= 0 && i < meshes.length)) body = saved.map(i => meshes[i]);
    } catch (e) { }
    for (const m of meshes) { m.castShadow = true; m.receiveShadow = true; }
    for (const m of meshes) if (m.material) { m.material.side = T.DoubleSide; if (m.material.metalness > 0.5 && !m.material.metalnessMap) m.material.metalness = 0.1; }
    for (const m of meshes) cutOut(m, body.includes(m));
    const glassMats = new Set(meshes.filter(m => m.userData.glass).map(m => m.userData.gltfMat));
    for (const m of meshes) {
      const d = m.userData.depthMat;
      if (m.userData.glass || body.includes(m) || !d || !glassMats.has(m.userData.gltfMat)) continue;
      m.userData.sunDepthMat = new T.MeshDepthMaterial({ depthPacking: T.RGBADepthPacking, side: T.DoubleSide, map: d.map, alphaTest: 0.99 });
    }
    for (const m of body) { m.userData.body = true; m.material = bodyMat; }
    wheelMats = findWheels(root, body);
    {
      const zones = tyreBoxes(meshes.filter(m => !m.userData.body && wheelMats.includes(m.userData.gltfMat))).filter(b => { const z = b.getSize(new T.Vector3()); return Math.max(z.x, z.y, z.z) < 1.2; });
      root.userData.wheelZones = wheelZones(root, zones);
      for (const m of meshes) { if (m.userData.body) continue; const b = new T.Box3().setFromObject(m), c = b.getCenter(new T.Vector3()), z = b.getSize(new T.Vector3()); m.userData.wheelPart = wheelMats.includes(m.userData.gltfMat) || (Math.max(z.x, z.y, z.z) < 1.2 && zones.some(w => w.containsPoint(c))); if (m.userData.wheelPart && !wheelMats.includes(m.userData.gltfMat) && m.material && m.material.color && !m.userData.discLift) { m.userData.discLift = true; m.material = m.material.clone(); m.material.color.multiplyScalar(DISC_LIFT); if (m.userData.orig) m.userData.orig = m.material; } }
      for (const m of meshes) if (m.userData.wheelPart && m.userData.glass) m.visible = false;
    }
    wheelHex = undefined; wheelFinKey = null;
    syncWheel();
    wheelDim();
    markLayers(body);
    occPrep();
    setBodyGlass(body);
  }

  // The car you switch away from stays loaded (one car, about 265 MB of graphics memory), so switching back skips the
  // download, the reading and the picture uploads. It is let go when a third car loads or the graphics context is lost.
  let parked = [], shownKey = '';
  function park() {
    if (!model) return;
    if (!on || warming || warmedFor !== model || !shownKey) { clear(); return; }
    carAoMats(false);
    clearGlow();
    scene.remove(model);
    while (shadowProxy.children.length) shadowProxy.remove(shadowProxy.children[0]);
    pruneDecals(true);
    parked.push({ key: shownKey, model, meshes, wheelParts, wheelMats, wheelHex, wheelFinKey, carParts, carPartsStale, carCompressed, facts, baked, mirrors: carMirrorList, glass: glassOverlays, shadowCut: bodyShadowCut, glassOn: bodyGlassU.bodyGlassOn.value, glassMap: bodyGlassU.bodyGlassMap.value });
    glassOverlays = []; bodyShadowCut = []; bodyGlassU.bodyGlassOn.value = 0;
    carParts = []; carPartsStale = false;
    carMirrorList = []; setMirrors(setMirrorList);
    model = null; meshes = []; wheelParts = []; wheelMats = []; clearTimeout(wheelSwapT); shownKey = '';
  }
  function trimParked(keep) { while (parked.length > keep) dropParked(parked.shift()); }
  function dropParked(p) {
    p.model.traverse(o => {
      if (!o.isMesh) return;
      o.geometry.dispose();
      const u = o.userData;
      if (u.pick) u.pick.dispose();
      const m = u.orig || o.material;
      if (m && m !== bodyMat) { for (const k of ['map', 'normalMap', 'roughnessMap', 'metalnessMap', 'emissiveMap', 'aoMap']) if (m[k]) m[k].dispose(); m.dispose(); }
      if (u.occCut) { u.occCut.uniforms.map.value = null; occCutSpare.push(u.occCut); u.occCut = null; }
      for (const k of ['depthMat', 'panelCut', 'sunDepthMat']) if (u[k]) { u[k].dispose(); u[k] = null; }
      if (o.customDepthMaterial) { o.customDepthMaterial.dispose(); o.customDepthMaterial = undefined; }
    });
    for (const part of p.wheelParts) part.maskTex.dispose();
  }
  async function unpark(seq, p) {
    empty.classList.add('hidden');
    busyStart();
    busyStep('Reading the car…', 0.24);
    loadAt = performance.now();
    busyWait = true; envReady = false;
    clearTimeout(busyTimer);
    busyTimer = setTimeout(busyDone, 120000);
    await paintNow();
    if (seq !== loadSeq) { parked.unshift(p); trimParked(1); return; }
    carCompressed = p.carCompressed; facts = p.facts; baked = p.baked;
    flushSets();
    model = p.model; meshes = p.meshes; shownKey = p.key;
    wheelParts = p.wheelParts; wheelMats = p.wheelMats; wheelHex = p.wheelHex; wheelFinKey = p.wheelFinKey;
    glassOverlays = p.glass; bodyShadowCut = p.shadowCut; bodyGlassU.bodyGlassOn.value = p.glassOn; bodyGlassU.bodyGlassMap.value = p.glassMap;
    carParts = p.carParts; carPartsStale = p.carPartsStale;
    if (((A.wheel && A.wheel()) || null) !== wheelHex) wheelHex = undefined;
    syncWheel();
    buildGlow(carParts);
    carMirrorList = p.mirrors;
    syncMirrors();
    scene.add(model);
    checkUpdate(shownKey);
    texDirty = true; pickDirty = true;
    resize();
    frame();
    syncProxy();
    applyLook();
    await shadeCar(model);
    if (seq !== loadSeq) return;
    if (A.modelReady) A.modelReady();
    if (garageSet.kind && !garageSet.group) busyStep('Building the showroom…', 0.32);
    else warmShaders();
  }
  function clear() {
    if (!model) return;
    carAoMats(false);
    clearGlow();
    carParts = []; carPartsStale = false;
    scene.remove(model);
    while (shadowProxy.children.length) shadowProxy.remove(shadowProxy.children[0]);
    model.traverse(o => {
      if (!o.isMesh) return;
      o.geometry.dispose();
      if (o.userData.pick) o.userData.pick.dispose();
      const m = o.userData.orig || o.material;
      if (m && m !== bodyMat) { for (const k of ['map', 'normalMap', 'roughnessMap', 'metalnessMap', 'emissiveMap', 'aoMap']) if (m[k]) m[k].dispose(); m.dispose(); }
    });
    model.traverse(o => { const u = o.userData; if (u.occCut) { u.occCut.uniforms.map.value = null; occCutSpare.push(u.occCut); u.occCut = null; } for (const k of ['depthMat', 'panelCut']) if (u[k]) { u[k].dispose(); u[k] = null; } });
    pruneDecals(true);
    carMirrorList = []; setMirrors(setMirrorList);
    for (const part of wheelParts) part.maskTex.dispose();
    model = null; meshes = []; wheelParts = []; wheelMats = []; clearTimeout(wheelSwapT); shownKey = '';
  }

  function upright(root) {
    root.updateMatrixWorld(true);
    const box = new T.Box3().setFromObject(root), size = box.getSize(new T.Vector3()), c = box.getCenter(new T.Vector3());
    const axes = ['x', 'y', 'z'], len = axes.reduce((a, b) => size[b] > size[a] ? b : a), rest = axes.filter(a => a !== len);
    const off = a => Math.abs(c[a]) / Math.max(size[a], 1e-6);
    const side = off(rest[0]) <= off(rest[1]) ? rest[0] : rest[1], up = side === rest[0] ? rest[1] : rest[0];
    if (off(side) > 0.06 || off(up) < 0.12) return;
    const dir = new T.Vector3();
    dir[up] = box.max[up] >= -box.min[up] ? 1 : -1;
    if (up === 'y' && dir.y > 0) return;
    root.quaternion.premultiply(new T.Quaternion().setFromUnitVectors(dir, new T.Vector3(0, 1, 0)));
    root.updateMatrixWorld(true);
  }
  function level(root) {
    root.updateMatrixWorld(true);
    const all = new T.Box3().setFromObject(root), cx = (all.min.x + all.max.x) / 2, len = all.max.x - all.min.x, front = [], rear = [];
    root.traverse(o => {
      if (!o.isMesh) return;
      const b = new T.Box3().setFromObject(o), s = b.getSize(new T.Vector3()), c = b.getCenter(new T.Vector3());
      if (s.y < 0.3 || s.y > 1.2 || Math.abs(s.x - s.y) > s.y * 0.15 || s.z > s.y * 0.7 || b.min.y > all.min.y + s.y * 0.25) return;
      if (Math.abs(c.x - cx) < len * 0.15) return;
      (c.x < cx ? rear : front).push({ x: c.x, y: b.min.y });
    });
    if (!front.length || !rear.length) return;
    const lowF = front.reduce((a, b) => b.y < a.y ? b : a), lowR = rear.reduce((a, b) => b.y < a.y ? b : a);
    const ang = Math.atan((lowF.y - lowR.y) / (lowR.x - lowF.x));
    if (Math.abs(ang) < 0.0005 || Math.abs(ang) > 0.09) return;
    root.quaternion.premultiply(new T.Quaternion().setFromAxisAngle(new T.Vector3(0, 0, 1), ang));
    root.updateMatrixWorld(true);
  }
  const BAKE_V = 2;
  let baked = null, facts = newFacts(null);
  function newFacts(gltf) {
    let meshCount = 0, verts = 0;
    if (gltf) gltf.scene.traverse(o => { if (!o.isMesh) return; meshCount++; verts += o.geometry.attributes.position ? o.geometry.attributes.position.count : 0; });
    return { meshes: meshCount, verts, shine: null, see: {}, glassy: {}, wheels: null, mirrors: null, ao: null };
  }
  function readBake(gltf, f) {
    const x = gltf.parser.json.extras, b = x && x.graphicaBake;
    return b && b.v === BAKE_V && b.meshes === f.meshes && b.verts === f.verts ? b : null;
  }
  function bakeData() {
    const f = facts;
    if (!model || typeof f.shine !== 'boolean' || !f.wheels || !f.mirrors || !f.ao) return null;
    let s = '';
    for (let i = 0; i < f.ao.length; i += 8192) s += String.fromCharCode.apply(null, f.ao.subarray(i, i + 8192));
    return { v: BAKE_V, meshes: f.meshes, verts: f.verts, shine: f.shine, see: f.see, glassy: f.glassy, wheels: f.wheels, mirrors: f.mirrors, ao: btoa(s) };
  }
  let loadSeq = 0, loadedKey = null, busyWait = false, envReady = false, busyTimer = 0;
  const busyTip = busy.querySelector('.v3busyTip'), firstLoadKey = 'liveryshop-3d-loaded';
  const busyLabel = busy.querySelector('.v3busyCard>span'), busyBar = busy.querySelector('.v3busyBar'), busyFill = busyBar.querySelector('i');
  let busyAt = 0;
  function busyStep(text, frac) {
    busyLabel.textContent = text;
    busyAt = Math.max(busyAt, Math.min(1, frac));
    busyBar.classList.add('on');
    busyFill.style.width = (busyAt * 100).toFixed(1) + '%';
  }
  function seenLoad() { try { return !!localStorage.getItem(firstLoadKey); } catch (e) { return true; } }
  function busyStart() { busyTip.classList.toggle('hidden', seenLoad()); busyAt = 0; busyStep('Opening the 3D model…', 0.02); busyShow(); }
  const paintNow = () => new Promise(ok => requestAnimationFrame(() => setTimeout(ok, 0)));
  async function readModel(url) {
    const r = await fetch(url, { cache: 'no-store' });
    if (!r.ok) return null;
    const total = +r.headers.get('Content-Length') || 0;
    if (!r.body || !total) return r.arrayBuffer();
    const reader = r.body.getReader(), chunks = [];
    let got = 0, told = 0;
    for (;;) {
      const { done, value } = await reader.read();
      if (done) break;
      chunks.push(value); got += value.length;
      const now = performance.now();
      if (now - told > 50) { told = now; busyStep('Opening the 3D model…', 0.02 + 0.2 * Math.min(1, got / total)); }
    }
    const out = new Uint8Array(got);
    let at = 0;
    for (const c of chunks) { out.set(c, at); at += c.length; }
    return out.buffer;
  }
  let warming = false, warmedFor = null;
  // A material changed its shader variant after the car was warmed: warm again, frames wait until the new shaders are ready.
  let materialsOnly = false;
  function rewarm() { if (model && warmedFor === model) { warmedFor = null; materialsOnly = true; setTimeout(warmShaders, 0); } }
  function roomEnvEarly() {
    if (!garageSet.group) return;
    if (!envMix.cube) {
      envMix.pm = envMix.pm || new T.PMREMGenerator(renderer);
      envMix.cube = envMix.pm.fromEquirectangular(eqRT.texture);
      renderer.setRenderTarget(null);
    }
    const env = envMix.cube.texture;
    scene.environment = env;
    for (const m of garageSet.reflectors || []) if (m.envMap !== env) { m.envMap = env; m.needsUpdate = true; }
  }
  function queueShaders() {
    const draw = renderer.render, keepTarget = renderer.getRenderTarget();
    renderer.render = (s, c) => { if (!s.overrideMaterial && c.layers.mask === 1) renderer.compile(s, c); };
    try {
      drawFrame();
      if (garageSet.group) {
        if (garageSet.backdrop) garageSet.backdrop.visible = false;
        { const glowOff = []; if (garageSet.ringSpec && garageSet.group) garageSet.group.traverse(o => { if (o.userData.glow && o.visible) { o.visible = false; glowOff.push(o); } }); cubeCam.update(renderer, setScene); for (const o of glowOff) o.visible = true; }
        if (garageSet.backdrop) garageSet.backdrop.visible = true;
        renderer.setRenderTarget(eqRT);
        renderer.render(eqScene, quadCam);
      }
    } catch (e) { }
    finally { renderer.render = draw; renderer.setRenderTarget(keepTarget); }
    // The occlusion bake's own shaders, built for a render target (a shader built for the screen is a different
    // one) and once for each mix of vertex data the car's parts have (also a different shader each).
    if (garageSet.group && model) {
      const bake = new T.Scene(), kinds = new Set();
      for (const m of meshes) {
        if (!m.visible) continue;
        const kind = Object.keys(m.geometry.attributes).sort().join();
        if (kinds.has(kind)) continue;
        kinds.add(kind);
        bake.add(new T.Points(m.geometry, occGather()), new T.Mesh(m.geometry, occDepthMat));
      }
      try {
        renderer.setRenderTarget(occLumRT);
        renderer.compile(bake, quadCam);
        renderer.compile(occLumScene, quadCam);
        renderer.compile(occFloorScene, quadCam);
      } catch (e) { }
      finally { renderer.setRenderTarget(keepTarget); }
    }
  }
  // The car's and the room's pictures go to the graphics card a few at a time between frames, while the shaders
  // build: all at once they froze the page for up to 0.7 s.
  async function uploadPictures(car) {
    const seen = new Set(), list = [];
    for (const sc of [scene, setScene, floorScene]) sc.traverse(o => {
      for (const m of o.material ? [].concat(o.material) : []) for (const k in m) {
        const t = m[k];
        if (!t || !t.isTexture || t.isRenderTargetTexture || seen.has(t) || !t.image) continue;
        seen.add(t);
        list.push(t);
      }
    });
    let at = performance.now();
    for (const t of list) {
      if (model !== car) return;
      try { renderer.initTexture(t); } catch (e) { }
      if (performance.now() - at > 12) { await new Promise(ok => setTimeout(ok, 0)); at = performance.now(); }
    }
  }
  async function shadersReady(car, quiet) {
    const started = performance.now();
    for (;;) {
      const all = renderer.info.programs, waiting = all.filter(p => !p.isReady()).length;
      if (!waiting || model !== car) return;
      if (quiet) { await new Promise(ok => setTimeout(ok, 30)); continue; }
      if (performance.now() - started > 400 && !seenLoad()) busyTip.classList.remove('hidden');
      busyStep('Preparing the materials…', 0.36 + 0.44 * (1 - waiting / all.length));
      await new Promise(ok => setTimeout(ok, 30));
    }
  }
  let carCompressed = false, carKtx2 = null;
  let ktx2IdleT = 0;
  function dropKtx2() { clearTimeout(ktx2IdleT); ktx2IdleT = setTimeout(() => { if (carKtx2 && !busyWait) carKtx2.workerPool.dispose(); }, 60000); }
  function ktx2() { return carKtx2 || (carKtx2 = new T.KTX2Loader().setTranscoderPath('three/addons/libs/basis/').setWorkerLimit(Math.max(2, Math.min(8, (navigator.hardwareConcurrency || 4) - 2))).detectSupport(renderer)); }
  function basisTranscoder() {
    return new Promise((ok, fail) => {
      const s = document.createElement('script');
      s.src = 'three/addons/libs/basis/basis_transcoder.js';
      s.onerror = fail;
      s.onload = async () => {
        try {
          const wasmBinary = await (await fetch('three/addons/libs/basis/basis_transcoder.wasm')).arrayBuffer();
          const M = { wasmBinary };
          M.onRuntimeInitialized = () => { M.initializeBasis(); ok(M); };
          window.BASIS(M);
        } catch (e) { fail(e); }
        s.remove();
      };
      document.head.appendChild(s);
    });
  }
  async function picturesForBlender(key) {
    try {
      const st = await A.modelState(key);
      if (!st || st.state !== 'ready') return false;
      const buf = await readModel(st.url);
      const dv = new DataView(buf), jsonLength = dv.getUint32(12, true);
      const json = JSON.parse(new TextDecoder().decode(new Uint8Array(buf, 20, jsonLength))), bin = 20 + jsonLength + 8;
      const list = (json.images || []).map((img, i) => [img, i]).filter(([img]) => img.mimeType === 'image/ktx2');
      const M = await basisTranscoder();
      for (let n = 0; n < list.length; n++) {
        const [img, i] = list[n], view = json.bufferViews[img.bufferView];
        jobStep(`Preparing the car for Blender… ${Math.floor(100 * n / list.length)}%`, 0.02);
        const file = new M.KTX2File(new Uint8Array(buf, bin + (view.byteOffset || 0), view.byteLength));
        let w = 0, h = 0, px = null;
        try {
          if (!file.isValid() || !file.startTranscoding()) return false;
          w = file.getWidth(); h = file.getHeight();
          px = new Uint8ClampedArray(file.getImageTranscodedSizeInBytes(0, 0, 0, 13));
          if (!file.transcodeImage(px, 0, 0, 0, 13, 0, -1, -1)) return false;
        } finally { file.close(); file.delete(); }
        let alpha = false;
        for (let k = 3; k < px.length; k += 4) if (px[k] < 255) { alpha = true; break; }
        const c = new OffscreenCanvas(w, h);
        c.getContext('2d').putImageData(new ImageData(px, w, h), 0, 0);
        const mime = alpha ? 'image/png' : 'image/jpeg';
        const blob = await c.convertToBlob(alpha ? { type: mime } : { type: mime, quality: 0.95 });
        const data = await new Promise(ok => { const rd = new FileReader(); rd.onload = () => ok(String(rd.result).split(',')[1]); rd.readAsDataURL(blob); });
        const r = await A.blenderPicture({ car: key, image: i, mime, data });
        if (!r || r.error) return false;
      }
      return true;
    } catch (e) { return false; }
  }
  let warmTask = Promise.resolve();
  function warmShaders() { warmTask = warmShadersNow(); return warmTask; }
  function dropUploadedPictures(car) {
    dropKtx2();
    const seen = new Set();
    car.traverse(o => {
      for (const m of o.material ? [].concat(o.material) : []) for (const k in m) {
        const t = m[k];
        if (!t || !t.isTexture || seen.has(t)) continue;
        seen.add(t);
        if (!renderer.properties.get(t).__webglTexture) continue;
        if (t.isCompressedTexture && t.mipmaps) for (const p of t.mipmaps) p.data = new Uint8Array(0);
        else if (typeof ImageBitmap !== 'undefined' && t.image instanceof ImageBitmap) t.image.close();
      }
    });
  }
  async function warmShadersNow() {
    const car = model;
    if (!car || warmedFor === car) return;
    if (warming) { setTimeout(warmShaders, 50); return; }
    if ((!on && !pre) || !W) { warmedFor = car; render(); return; }
    const quiet = materialsOnly && envReady && occModel === car;
    materialsOnly = false;
    warming = true; warmedFor = car;
    try {
      if (busyWait && !quiet) { busyStep('Preparing the materials…', 0.32); await paintNow(); if (model !== car) return; }
      roomEnvEarly();
      queueShaders();
      await Promise.all([shadersReady(car, quiet), uploadPictures(car)]);
      if (model !== car) return;
      shadowsDirty = true;
      const stepAt = performance.now();
      drawFrame();
      dropUploadedPictures(car);
      if (!quiet) {
        if (performance.now() - stepAt > 400 && !seenLoad()) busyTip.classList.remove('hidden');
        busyStep('Preparing the materials…', 0.9);
      }
    } finally {
      pickDirty = true; kKey = ''; texDirty = true;
      warming = false;
    }
    if (model !== car) return;
    if (garageSet.group && !quiet) { clearTimeout(capT); capT = 0; busyStep('Lighting the car…', 0.92); await paintNow(); if (model !== car) return; captureEnv(); }
    else render();
    if (!on && busyWait) busyCheck();
  }
  const BUSY_FRAMES = 4;
  function busyDone() { busyFrames = 0; motionQuiet = performance.now() + 3000; if (model && busyWait && loadAt) { perfInfo.car = loadedKey || ''; perfInfo.loadMs = Math.round(performance.now() - loadAt); perfInfo.firstLoad = !seenLoad(); loadAt = 0; perfSend(true); } if (model && busyWait) { try { localStorage.setItem(firstLoadKey, '1'); } catch (e) { } } busyWait = false; clearTimeout(busyTimer); busyHide(on); }
  let busyFrames = 0;
  function busyCheck() { if (model && !warming && !occBusy && warmedFor === model && !roomPending() && !(A.paintPending && A.paintPending()) && (!garageSet.kind || (garageSet.group && envReady))) { if (!on || ++busyFrames >= BUSY_FRAMES) busyDone(); else camRender(); } else { busyFrames = 0; clearTimeout(busyPoll); if (busyWait && model) busyPoll = setTimeout(() => { if (busyWait) camRender(); }, 100); } }
  let busyPoll = 0;
  async function load(fresh) {
    const seq = ++loadSeq;
    hideUpdate();
    const car = A.carKey();
    busyHide(false); busyWait = false; clearTimeout(busyTimer);
    loadedKey = car;
    wrap.querySelector('.v3none').textContent = `No 3D model for ${what()} yet.`;
    picking = false; partBtn.setAttribute('aria-pressed', 'false');
    wrap.querySelector('.v3carName').textContent = A.carName();
    park();
    render();
    if (roomReady() && !garageSet.group) needSets().then(() => roomData()).catch(() => { });
    await syncModels(car);
    if (seq !== loadSeq) return;
    const key = modelKey(car);
    loadedKey = key;
    renderVariants();
    let buf = null;
    if (key === car) try { buf = await A.kv('car3d:' + key); } catch (e) { }
    if (seq !== loadSeq) return;
    if (buf) ownKeys.add(key); else ownKeys.delete(key);
    if (fresh === true) for (let i = parked.length - 1; i >= 0; i--) if (parked[i].key === key) dropParked(parked.splice(i, 1)[0]);
    offer(null, key);
    const kept = buf ? -1 : parked.findIndex(p => p.key === key);
    if (kept >= 0) { const p = parked.splice(kept, 1)[0]; trimParked(1); await unpark(seq, p); return; }
    trimParked(1);
    if (!buf) {
      const st = await A.modelState(key);
      if (seq !== loadSeq) return;
      if (st && st.state === 'ready') {
        busyStart();
        // Inside the app the model comes across as shared memory: answering the page's request with it instead makes
        // the browser copy all 75-100 MB before the page sees any of it (0.45-0.65 s a car).
        try { const r = A.modelBytes ? await A.modelBytes(key) : null; buf = r && r.buffer ? r.buffer : await readModel(st.url); } catch (e) { }
        if (seq !== loadSeq) return;
        if (!buf) busyHide(false);
      } else offer(st, key);
    }
    empty.classList.toggle('hidden', !!buf);
    if (!buf) { ox.clearRect(0, 0, ov.width, ov.height); renderer.clear(); return; }
    if (busy.classList.contains('hidden')) busyStart();
    busyStep('Reading the car…', 0.24);
    loadAt = performance.now();
    busyWait = true; envReady = false;
    clearTimeout(busyTimer);
    busyTimer = setTimeout(busyDone, 120000);
    await paintNow();
    if (seq !== loadSeq) return;
    clearTimeout(ktx2IdleT);
    new T.GLTFLoader().setKTX2Loader(ktx2()).register(shineEarly).parse(buf, '', async gltf => {
      if (seq !== loadSeq) return;
      carCompressed = (gltf.parser.json.extensionsUsed || []).includes('KHR_texture_basisu');
      facts = newFacts(gltf);
      baked = readBake(gltf, facts);
      try { await useShineMaps(gltf); } catch (e) { }
      if (seq !== loadSeq) return;
      flushSets();
      model = gltf.scene; shownKey = key;
      model.traverse(o => { if (!o.isMesh) return; const a = gltf.parser.associations.get(o.material); o.userData.gltfMat = a && Number.isInteger(a.materials) ? a.materials : -1; const part = gltf.parser.associations.get(o); o.userData.gltfPart = part && Number.isInteger(part.meshes) && Number.isInteger(part.primitives) ? [part.meshes, part.primitives] : null; });
      upright(model);
      level(model);
      findBody(model);
      carParts = readParts(gltf);
      carPartsStale = !!(gltf.parser.json.extras && gltf.parser.json.extras.graphicaPartsStale);
      gltf.parser.cache.removeAll(); if (gltf.parser.extensions.KHR_binary_glTF) gltf.parser.extensions.KHR_binary_glTF.body = null;
      buildGlow(carParts);
      carMirrorList = findCarMirrors(model);
      syncMirrors();
      scene.add(model);
      checkUpdate(key);
      texDirty = true;
      resize();
      frame();
      syncProxy();
      applyLook();
      if (!(baked && typeof baked.ao === 'string')) busyStep('Lighting the car…', 0.28);
      await shadeCar(model);
      if (seq !== loadSeq) return;
      if (A.modelReady) A.modelReady();
      if (garageSet.kind && !garageSet.group) busyStep('Building the showroom…', 0.32);
      else warmShaders();
    }, err => {
      busyDone();
      empty.classList.remove('hidden');
      A.toast('That 3D model could not be read: ' + (err && err.message || err));
    });
  }

  function blankShine(tex) {
    const img = tex && tex.image;
    if (!img || !img.width) return false;
    const c = document.createElement('canvas');
    c.width = c.height = 64;
    const x = c.getContext('2d', { willReadFrequently: true });
    x.drawImage(img, 0, 0, 64, 64);
    const d = x.getImageData(0, 0, 64, 64).data;
    for (let i = 0; i < d.length; i += 4) if (d[i] > 2) return false;
    return true;
  }
  function shineEarly(parser) {
    return {
      name: 'shineEarly',
      beforeRoot() {
        for (const m of parser.json.materials || []) {
          const regs = m.extras && m.extras.sourcePixelShaderTextureRegisters, shine = regs && regs['2'];
          if (regs && regs['0'] && shine && typeof shine.texture === 'number' && shine.width === shine.height && shine.width >= 64) parser.getDependency('texture', shine.texture).catch(() => { });
        }
        return null;
      }
    };
  }
  async function useShineMaps(gltf) {
    const maps = new Map(), uses = [];
    gltf.scene.traverse(o => {
      if (!o.isMesh || !o.material || !o.material.isMeshStandardMaterial) return;
      const m = o.material, regs = m.userData && m.userData.sourcePixelShaderTextureRegisters, shine = regs && regs['2'];
      if (!regs || !regs['0'] || !shine || typeof shine.texture !== 'number' || shine.width !== shine.height || shine.width < 64) return;
      if (!maps.has(shine.texture)) maps.set(shine.texture, gltf.parser.getDependency('texture', shine.texture));
      uses.push([m, shine.texture]);
    });
    const loaded = new Map();
    await Promise.all([...maps].map(([k, p]) => p.then(t => loaded.set(k, t))));
    const shines = baked && typeof baked.shine === 'boolean' ? baked.shine : ![...loaded.values()].every(blankShine);
    facts.shine = shines;
    if (!shines) return;
    for (const [m, k] of uses) {
      m.roughnessMap = loaded.get(k); m.metalnessMap = loaded.get(k); m.roughness = 1; m.metalness = 1;
      m.defines = { ...(m.defines || {}), SHINE_RED: '' };
      m.needsUpdate = true;
    }
  }

  const what = k => { k = k || A.carKey(); if (k.includes('.') && k.split('.')[0] === A.carKey()) return 'this variant'; return k === A.carKey() ? 'this car' : '“' + A.carName(k) + '”'; };

  let menuList = [], menuClasses = [], menuError = null, menuPick = null;
  const esc = t => String(t).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]);
  const label = k => { const n = A.carName(k), m = menuList.find(x => x.key === k); return n && n !== 'Car' ? n : (m && m.name) || k; };
  const sortName = n => String(n).replace(/^\(L\) /, '');
  const byName = (a, b) => sortName(label(a.key)).localeCompare(sortName(label(b.key)));
  function closeMenu() { menu.classList.add('hidden'); menuPick = null; }
  let menuQuery = '', menuView = '', menuSel = '';
  async function openMenu() {
    menuPick = null; menuQuery = ''; menuView = ''; menuSel = A.carKey();
    menu.innerHTML = '<h3>3D car</h3>';
    menu.classList.remove('hidden');
    const r = await A.models();
    menuList = (r && r.list) || []; menuClasses = (r && r.classes) || []; menuError = r && r.error;
    models = menuList; modelsCar = A.carKey(); renderVariants();
    if (!menu.classList.contains('hidden') && !menuPick) renderMenu();
  }
  function getLabel(m) { return m.state === 'downloading' ? `Downloading… ${m.total > 0 ? Math.floor(100 * m.done / m.total) : 0}%` : `Download (${mb(m.size || 0)})`; }
  function renderMenu() {
    let lists = menu.querySelector('.v3find') && menu.querySelector('.v3lists');
    if (!lists) {
      menu.innerHTML = '<div class="v3pick"><nav class="v3nav"></nav><div class="v3main"><div class="v3mhead"><h3></h3><span class="v3meta"></span></div><label class="v3find"><svg viewBox="0 0 18 18" aria-hidden="true"><circle cx="7.5" cy="7.5" r="5" fill="none" stroke="currentColor" stroke-width="1.6"/><path d="M11.5 11.5l4 4" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg><input type="search" aria-label="Find a car" placeholder="Find a car" spellcheck="false"></label><div class="v3lists"></div><div class="v3go"><button class="btn" data-load="bare">Load without template</button><button class="btn primary" data-load="tpl">Load</button></div></div></div>';
      lists = menu.querySelector('.v3lists');
      const find = menu.querySelector('.v3find input');
      find.value = menuQuery;
      find.addEventListener('input', () => { menuQuery = find.value; renderMenu(); });
      requestAnimationFrame(() => find.focus());
    }
    const cars = menuList.filter(m => !m.variant), cur = A.carKey(), ready = cars.filter(m => m.state === 'ready');
    const classes = classOrder(cars).filter(c => cars.some(m => (m.cls || 'Other') === c));
    if (!menuView || (menuView !== 'all' && menuView !== 'local' && !classes.includes(menuView))) menuView = ready.length ? 'local' : 'all';
    const inView = v => v === 'all' ? cars : v === 'local' ? ready : cars.filter(m => (m.cls || 'Other') === v);
    const navRow = (v, name) => `<button class="v3nrow" data-view="${esc(v)}" aria-current="${v === menuView}"><b>${esc(name)}</b><span>${inView(v).length}</span></button>`;
    menu.querySelector('.v3nav').innerHTML = cars.length ? navRow('all', 'All cars') + navRow('local', 'On this PC') + '<i class="v3div"></i><div class="v3eye">Classes</div><div class="v3ncls">' + classes.map(c => navRow(c, c)).join('') + '</div>' : '';
    const scope = inView(menuView);
    menu.querySelector('.v3mhead h3').textContent = menuView === 'all' ? 'All cars' : menuView === 'local' ? 'On this PC' : menuView;
    menu.querySelector('.v3meta').textContent = cars.length ? plural(scope.length, 'car') + ', ' + total(scope.reduce((s, m) => s + (m.size || 0), 0)) + (menuView !== 'local' && scope.some(m => m.state === 'ready') ? `, ${scope.filter(m => m.state === 'ready').length} on this PC` : '') : '';
    const q = menuQuery.trim().toLowerCase(), hit = m => !q || label(m.key).toLowerCase().includes(q) || m.key.toLowerCase().includes(q) || String(m.cls || '').toLowerCase().includes(q);
    const shown = scope.filter(hit);
    if (!ready.some(m => m.key === menuSel)) menuSel = ready.some(m => m.key === cur) ? cur : '';
    const tpl = A.templates && A.templates();
    const row = m => m.state === 'ready'
      ? `<div class="v3row v3have" role="option" tabindex="0" data-pick="${esc(m.key)}" aria-selected="${m.key === menuSel}"><b title="${esc(label(m.key))}">${esc(label(m.key))}</b><span class="v3sz">${mb(m.size || 0)}</span></div>`
      : `<div class="v3row v3get"><b title="${esc(label(m.key))}">${esc(label(m.key))}</b>${m.state === 'downloading' ? `<button class="btn danger" data-stopget="${esc(m.key)}">Stop download</button>` : ''}<button class="btn" data-get="${esc(m.key)}"${m.state === 'downloading' ? ' disabled' : ''}>${getLabel(m)}</button></div>`;
    const empty = !cars.length ? (menuError || 'Loading the list…') : q ? 'No cars found. Try another name or class.' : menuView === 'local' ? 'No models on this PC yet. Pick All cars to download one.' : '';
    lists.innerHTML = (shown.length ? (menuView === 'all' || menuView === 'local' ? byClass(shown, row, menuView === 'all') : shown.sort(byName).map(row).join('')) : '')
      + (empty && !shown.length ? `<p class="note">${esc(empty)}</p>` : '')
      + (menuError && cars.length ? `<p class="note">${esc(menuError)}</p>` : '');
    const go = menu.querySelector('.v3go');
    go.querySelector('[data-load=bare]').classList.toggle('hidden', !tpl);
    for (const b of go.querySelectorAll('button')) b.disabled = !menuSel;
  }
  function pickRow(key) {
    menuSel = key;
    for (const r of menu.querySelectorAll('[data-pick]')) r.setAttribute('aria-selected', String(r.dataset.pick === key));
    for (const b of menu.querySelectorAll('.v3go button')) b.disabled = !key;
  }
  const plural = (n, word) => `${n} ${word}${n === 1 ? '' : 's'}`;
  const total = n => n >= 1073741824 ? (n / 1073741824).toFixed(1) + ' GB' : mb(n);
  function classOrder(list) { return menuClasses.length ? [...menuClasses, ...new Set(list.map(m => m.cls || 'Other').filter(c => !menuClasses.includes(c)))] : [...new Set(list.map(m => m.cls || 'Other'))]; }
  function byClass(list, card, counts) {
    const order = classOrder(list);
    const rank = c => { const i = order.indexOf(c || 'Other'); return i < 0 ? order.length : i; };
    const groups = new Map();
    for (const m of [...list].sort((a, b) => rank(a.cls) - rank(b.cls) || byName(a, b))) {
      const c = m.cls || 'Other';
      if (!groups.has(c)) groups.set(c, []);
      groups.get(c).push(m);
    }
    return [...groups].map(([c, ms]) => { const here = ms.filter(m => m.state === 'ready').length; return `<div class="v3sec">${esc(c)}${counts && here ? `<span>${here} of ${ms.length} on this PC</span>` : ''}</div>${ms.map(card).join('')}`; }).join('');
  }
  async function showCarChoices(switched) {
    const key = menuPick, all = await A.versions();
    if (menuPick !== key) return;
    const row = x => `<button class="v3ver" data-ver="${x.id}">${x.thumb ? `<img src="${esc(x.thumb)}" alt="">` : '<i></i>'}<span><b>${esc(x.name)}</b><small>${esc(x.date || '')}</small></span></button>`;
    const mine = all.filter(x => x.car === key), other = all.filter(x => !x.car);
    menu.innerHTML = `<h3>${esc(label(key))}</h3><div class="v3acts"><button class="btn primary" data-keep>${switched ? 'Start painting' : 'Keep this design'}</button><button class="btn" data-new>${switched ? 'Set up a new design' : 'Start a new design'}</button></div><div class="v3lists v3vers">`
      + (mine.length ? '<div class="v3sec">Saved versions</div><div class="v3grid">' + mine.map(row).join('') + '</div>' : '')
      + (other.length ? '<div class="v3sec">Other versions</div><div class="v3grid">' + other.map(row).join('') + '</div>' : '') + '</div>';
    menu.versions = all;
  }
  const tplPref = 'graphica.modelTemplates';
  function tplOff() { try { return JSON.parse(localStorage.getItem(tplPref) || '{}') || {}; } catch (e) { return {}; } }
  function withTemplate(key) { const off = tplOff(); return !off[key || A.carKey()]; }
  function rememberTemplate(key, on) {
    const off = tplOff();
    if (on) delete off[key]; else off[key] = true;
    try { localStorage.setItem(tplPref, JSON.stringify(off)); } catch (err) { }
  }
  async function changeCar(key) {
    if (key === A.carKey()) return;
    if (A.switchCar) await A.switchCar(key, label(key)); else A.setCar(key, label(key));
  }
  async function pickCar(key, template) {
    if (typeof template === 'boolean') rememberTemplate(key, template);
    const switched = key !== A.carKey();
    await changeCar(key);
    if (key !== A.carKey()) return;
    if (withTemplate(key) && A.loadTemplate) A.loadTemplate();
    menuPick = key;
    showCarChoices(switched);
  }
  menu.addEventListener('click', async e => {
    const nav = e.target.closest('[data-view]');
    if (nav) {
      menuView = nav.dataset.view; menuQuery = '';
      const find = menu.querySelector('.v3find input');
      if (find) find.value = '';
      renderMenu();
      const lists = menu.querySelector('.v3lists');
      if (lists) lists.scrollTop = 0;
      return;
    }
    const card = e.target.closest('[data-pick]');
    if (card) { if (e.detail > 1) pickCar(card.dataset.pick, true); else pickRow(card.dataset.pick); return; }
    const b = e.target.closest('button');
    if (!b) return;
    if (b.dataset.load) { if (menuSel) pickCar(menuSel, b.dataset.load === 'tpl'); return; }
    if (b.dataset.get) {
      const key = b.dataset.get, m = menuList.find(x => x.key === key);
      if (m) { m.state = 'downloading'; m.done = 0; m.total = m.size || 0; renderMenu(); }
      const r = await A.modelGet(key);
      if (r && (r.error || r.stopped)) { if (r.error) A.toast(r.error); const l = await A.models(); menuList = (l && l.list) || menuList; if (!menuPick && !menu.classList.contains('hidden')) renderMenu(); return; }
      if (m) m.state = 'ready';
      if (!menu.classList.contains('hidden') && !menuPick) { menuSel = key; renderMenu(); }
      else if (key === loadedKey) load();
      return;
    }
    if (b.dataset.stopget) { if (A.modelStop) A.modelStop(b.dataset.stopget); return; }
    if (b.hasAttribute('data-keep')) { closeMenu(); return; }
    if (b.hasAttribute('data-new')) { closeMenu(); A.newDesign(); return; }
    if (b.dataset.ver) {
      const x = (menu.versions || []).find(v => String(v.id) === b.dataset.ver);
      if (!x) return;
      if (!b.dataset.sure) { b.dataset.sure = '1'; b.querySelector('small').textContent = 'Replace current?'; return; }
      closeMenu();
      await A.openVersion(x);
      if (withTemplate() && A.loadTemplate) A.loadTemplate();
    }
  });
  menu.addEventListener('keydown', e => {
    e.stopPropagation();
    if (e.key === 'Escape') closeMenu();
    else if ((e.key === 'Enter' || e.key === ' ') && e.target.matches('[data-pick]')) { e.preventDefault(); if (e.key === 'Enter' && menuSel === e.target.dataset.pick) pickCar(menuSel, true); else pickRow(e.target.dataset.pick); }
  });
  menu.addEventListener('pointerdown', e => e.stopPropagation());
  document.addEventListener('pointerdown', e => { if (!menu.classList.contains('hidden') && !e.target.closest('[data-v3=load]') && !(menuPick && e.target === renderer.domElement)) closeMenu(); });
  for (const b of wrap.querySelectorAll('[data-v3=load]')) b.addEventListener('click', () => { if (menu.classList.contains('hidden')) openMenu(); else closeMenu(); });

  function placeLayer(L, at) {
    if (!model) return false;
    let p = at || [W / 2, H / 2], info = local(p[0], p[1]);
    if (!info && !at) {
      for (let r = 20; r < Math.min(W, H) / 2 && !info; r += 20)
        for (let a = 0; a < 12 && !info; a++) { const q = [W / 2 + Math.cos(a * Math.PI / 6) * r, H / 2 + Math.sin(a * Math.PI / 6) * r]; info = local(q[0], q[1]); if (info) p = q; }
    }
    if (!info) return false;
    L.x = info.at.x; L.y = info.at.y;
    if (info.vr) {
      const rot = Math.atan2(info.vr[1], info.vr[0]) * 180 / Math.PI;
      L.rot = Math.round(rot * 10) / 10;
      const a = rot * Math.PI / 180, upX = Math.sin(a), upY = -Math.cos(a);
      if (info.vu[0] * upX + info.vu[1] * upY < 0) L.fy = !L.fy;
      if (L.type === 'image' || L.type === 'text') {
        const want = Math.min(260, W * 0.3) / info.pxPerDoc, k = want / Math.max(L.w, L.h);
        if (k < 1) { L.w *= k; L.h *= k; }
      }
    }
    return true;
  }

  async function prewarm() {
    if (on || pre || loadedKey) return;
    let st = null;
    try { st = await A.modelState(modelKey(A.carKey())); } catch (e) { }
    if (on || pre || loadedKey || !st || st.state !== 'ready') return;
    pre = true;
    resize();
    if (!W || !H) { pre = false; return; }
    load();
  }
  function set(v) {
    const warmed = v && pre;
    if (warmed) { pre = false; const notes = preNotes; preNotes = []; notes.forEach(showToast); }
    on = v;
    wrap.classList.toggle('on', v);
    stage.classList.toggle('is3d', v);
    if (v) { resize(); firstOpenNotice(); checkSoftware(); if (!loadedKey || loadedKey.split('.')[0] !== A.carKey()) load(); else { if (warmed) { snapShown(); setCamera(); } texDirty = true; render(); kick(); } }
    else {
      const d = drag; hover = null; drag = null; if (A.link) A.link(null);
      if (d && d.mode === 'brush') A.endStroke();
      else if (d && (d.mode === 'move' || d.mode === 'layerEdit') && d.moved) A.commit();
      else if (d && (d.mode === 'decal' || d.mode === 'decalEdit') && d.moved) { bakeAgain = null; endPreview(); bake(d.L, true).then(() => A.commit()); }
    }
  }

  document.getElementById('carDir')?.addEventListener('change', () => { if (on) load(); });

  applyLook();

  return {
    get on() { return on; },
    resize: () => { if (on) resize(); },
    set, prewarm, redraw, cursor: drawOverlay, frame, placeLayer, addDecal, rebake, aimDecal, faceCam: () => faceCam, setFaceCam, project, orient, bakeNow, mirrorSpot, ready: () => !!model,
    blenderProgress(m) { if (blendBusy) blenderStatus(String(m.text || '')); },
    progress(m) {
      // A model being downloaded again replaces the file: a kept copy of that car would be the old one.
      for (let i = parked.length - 1; i >= 0; i--) if (parked[i].key === m.key) dropParked(parked.splice(i, 1)[0]);
      if (m.key === 'showroom-scene' && blendBusy && m.total > 0) jobStep(`Getting the showroom for Blender… ${Math.floor(100 * m.done / m.total)}%`, 0.03 + 0.14 * m.done / m.total);
      if (m.key === ROOM_KEY && m.total > 0 && busyWait) busyStep('Building the showroom…', 0.32 * m.done / m.total);
      if (m.key === dlKey && m.total > 0) { dlStop.classList.remove('hidden'); dlBtn.disabled = true; dlBtn.textContent = `Downloading… ${Math.floor(100 * m.done / m.total)}%`; }
      if (m.key === updKey && m.total > 0) { updNo.textContent = 'Stop download'; updGo.disabled = true; updGo.textContent = `Downloading… ${Math.floor(100 * m.done / m.total)}%`; }
      const x = menuList.find(y => y.key === m.key);
      if (x) {
        const was = x.state;
        x.state = 'downloading'; x.done = m.done; x.total = m.total;
        const b = menu.querySelector(`[data-get="${CSS.escape(m.key)}"]`);
        if (was !== 'downloading' && b) renderMenu(); else if (b) b.textContent = getLabel(x);
      }
      const v = models.find(y => y.key === m.key && y.variant);
      if (v) { v.state = 'downloading'; v.done = m.done; v.total = m.total; const o = [...variantSel.options].find(o => o.value === m.key); if (o) o.textContent = variantText(v); }
    },
    dropPoint(e) { const r = gl.getBoundingClientRect(); return [e.clientX - r.left, e.clientY - r.top]; },
    bakeData
  };
};
