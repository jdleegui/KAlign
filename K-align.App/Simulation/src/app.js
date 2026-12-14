/* K-align 시뮬레이션 화면 로직: 좌(NC 에디터+Diff) / 중(3D+재생) / 우(공정 표·차이표·알람). */
(function () {
  'use strict';
  var K = window.KSim, $ = function (id) { return document.getElementById(id); };
  var state = { payload: null, settings: null, res: null, viewer: null, view: 'c', side: 'after', frame: 0, unitIdx: 0, play: null, speed: 1, all: false, t: 0, gt: 0, frac: undefined, linkTip: null, quiet: false, last: 0, selStep: -1, procFilter: null, mode: 'all', rowsCache: {}, running: false, onlyChanged: false };

  /* ---------- 유틸 ---------- */
  function esc(s) { return String(s).replace(/[&<>"]/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]; }); }
  function f3(v) { if (v === undefined || v === null || isNaN(v)) return '-'; var r = Math.round(v * 1000) / 1000; return (r > 0 ? '+' : '') + r.toFixed(3); }
  function toast(m) { var t = $('toast'); t.textContent = m; t.hidden = false; clearTimeout(toast._t); toast._t = setTimeout(function () { t.hidden = true; }, 3200); }

  /* ---------- 입력 ---------- */
  /* 보정 NC 의 시리얼 호기와 화면에서 고른 호기가 달라도 시뮬레이션은 한다(새로 만든 보정 프로그램을 다른 호기에서 확인하는 용도).
   * 어느 호기의 NC 폴더로 돌렸는지, 빠진 파일을 다른 호기에서 채웠는지를 알린다. */
  function ncFolderNote(meta) {
    return K.source.unitNote(meta).fill;   // 호기가 다르다는 안내는 3D 화면의 알림이 아니라 메인 프로그램 이름 옆(renderMainName)에 둔다
  }
  /* 가공 시뮬레이션(보정 전 = 후) 모드: 같은 내용을 두 번 보이지 않게 비교 열·차이 관련 버튼을 숨긴다 */
  function setSolo(on) {
    document.body.classList.toggle('solo', on); $('lgA').textContent = on ? '공구·경로' : '보정 후 공구·경로'; $('edSub').textContent = on ? '불러온 NC' : '보정 전 | 보정 후'; $('edHeadL').textContent = on ? '불러온 NC' : '보정 전';
    if (on) state.side = 'after'; $('sideSel').value = state.side;
    if (state.viewer) { state.viewer.showB = !on; $('showB').checked = !on; state.viewer.applyVis(); }   // 보정 전 = 후 이므로 겹쳐 그리지 않는다
  }
  /* 실행 중인 메인 프로그램 이름 옆에 호기를 보인다. 호기가 다르면 칩을 강조하고, 누르면 설명이 나온다. */
  function renderMainName() {
    var p = state.payload || {}, meta = p.meta || {}, un = state.unitNote || K.source.unitNote(meta), set = state.settings || {};
    var name = meta.mainName || (set.controller === 'siemens' ? String(set.main || '') + '.SPF' : (set.main ? 'O' + set.main : ''));
    var el = $('mainName'); el.textContent = name || ''; el.title = meta.ncFolder ? 'NC 폴더 ' + meta.ncFolder : '';
    var chip = $('unitChip'), parts = [];
    if (un.label) parts.push(un.label + (meta.ncFolder ? ' (' + meta.ncFolder + ')' : ''));
    if (un.diff) parts.push('NC ' + un.snUnit + '호기와 다름');
    chip.textContent = parts.join(' · '); chip.hidden = !parts.length;
    chip.className = 'chip clk ' + (un.diff ? 'unit' : 'info');
    chip.title = un.diff ? un.text : (un.fill || '');
  }
  function applyPayload(p) {
    if (!p || !p.before || !p.after) { toast('입력에 before/after 가 없습니다.'); return; }
    state.payload = p;
    var ps = p.settings || {};
    state.settings = Object.assign({ controller: 'fanuc', main: 13, limits: {}, holes: {} }, ps);
    state.settings.machine = ps.machine || defaultMachine(state.settings.controller);
    $('metaTitle').textContent = (p.meta && (p.meta.title || p.meta.serial)) || '시뮬레이션';
    $('metaSub').textContent = [(p.meta && p.meta.op) || '', (p.meta && p.meta.unit) || '', (p.meta && p.meta.serial) || '', (p.meta && p.meta.ncFolder) ? 'NC ' + p.meta.ncFolder : ''].filter(Boolean).join('  ·  ');
    state.ncNote = ncFolderNote(p.meta || {}); state.unitNote = K.source.unitNote(p.meta || {});
    run();
  }
  /* 설비에만 있는 값(신호, 카운터)을 정상 상태로 채운다. 실제 설비 값이 아니라 가정이다(docs/시뮬레이션_검증.md 6절). */
  function defaultMachine(controller) {
    if (controller === 'siemens') return { vars: { '$A_INA[1]': 1, 'ANG_NUM': 13, 'APP': 2, 'V_[997]': 0, 'V_[998]': 0, 'V_[995]': 0, 'V_[996]': 0 } };
    return { toolGaugeFromNominal: true, vars: { 1021: 1, 1022: 1, 997: 1, 998: 1, 995: 0, 996: 0, 550: 0, 551: 99, 1007: 1, 1008: 0 }, seed: [{ program: 300, from: 159, to: 159 }] };
  }

  /* 이 공정에 설정으로 추가한 모델(head_mesh.json)이 있으면 그것을, 없으면 내장 Creo 헤드를 3D 에 올린다. */
  function applyHeadModel(opNo) {
    if (!state.viewer) return;
    var st = state.set, pr = st && st.processes.filter(function (x) { return x.no === String(opNo); })[0];
    var mm = pr ? st.models.filter(function (x) { return x.proc === pr.id; }) : [], mesh = mm.length ? mm[mm.length - 1].mesh : window.KSIM_HEAD;
    var key = mm.length ? mm[mm.length - 1].id : 'builtin';
    if (state.headKey === key) return;
    try { state.viewer.setHeadMesh(mesh || null); state.headKey = key; } catch (e) { toast('모델을 올리지 못했습니다: ' + e.message); }
  }
  function run() {
    var p = state.payload; if (!p) return;
    $('busy').hidden = false;
    setTimeout(function () {
      try {
        var t0 = performance.now();
        var td = state.toolData || window.KSIM_TOOLS; if (td) K.setToolData(td);
        state.res = K.analyze(p, state.settings); state.rowsCache = {}; applyHeadModel(state.res.opNo);
        state.res.ms = Math.round(performance.now() - t0);
        state.frame = 0; state.selStep = -1; state.procFilter = null; state.unitIdx = firstUnitWithMotion();
        renderAll();
      } catch (e) { toast('실행 중 오류: ' + (e && e.message ? e.message : e)); console.error(e); }
      $('busy').hidden = true;
    }, 20);
  }

  /* ---------- 렌더 ---------- */
  function renderAll() {
    var r = state.res;
    renderBanner(); renderEditor(); renderToolList(); renderProcTable(); renderDiffTable(); renderAlarms();
    var simMsg = r.simSkipped || state.ncNote || ''; state.noteText = simMsg; $('noteChip').hidden = !simMsg; hidePop();
    renderMainName(); setSolo(!!(state.payload && state.payload.meta && state.payload.meta.standalone));
    $('cycleInfo').textContent = r.cycleSec ? '전체 사이클 ' + fmtTime(r.cycleSec) + ' (공구 교환 ' + r.toolChangeSec + '초)' : '';
    selectUnit(state.unitIdx, true);
  }
  function counts() { var c = { alarm: 0, warn: 0, info: 0 }; state.res.issues.forEach(function (i) { c[i.sev]++; }); return c; }
  function renderBanner() {
    var c = counts(), b = $('banner'), r = state.res;
    var cls = c.alarm ? 'alarm' : c.warn ? 'warn' : 'ok'; b.className = 'banner ' + cls;
    $('bannerIcon').textContent = c.alarm ? '!' : c.warn ? '!' : '✓';
    $('bannerText').textContent = c.alarm ? '이상 ' + c.alarm + '건: 이 보정 NC 는 저장·전송 전에 확인이 필요합니다' : c.warn ? '주의 ' + c.warn + '건: 확인 후 진행하세요' : '이상 없음: 좌표 외 동작 변경이 없습니다';
    var s = [], solo = !!(state.payload && state.payload.meta && state.payload.meta.standalone);
    if (solo) {   // 가공 시뮬레이션 모드: 보정 전 = 후 이므로 보정 줄·위치 변화는 의미가 없다
      $('bannerText').textContent = c.alarm ? '이상 ' + c.alarm + '건: NC 실행 중 알람이 있습니다' : c.warn ? '주의 ' + c.warn + '건' : '가공 시뮬레이션: 알람 없이 끝까지 실행됩니다';
      s.push(r.coord.counts.before + ' 좌표계 줄 (7513)', r.feat.counts.before + ' 개별 형상 줄 (7013)');
      if (r.sim) s.push('실행 ' + r.steps.length + '단계');
    } else {
      s.push('보정 줄 ' + (r.coord.items.filter(function (i) { return i.changed; }).length) + '/' + r.coord.counts.before + ' (7513)');
      s.push((r.feat.items.filter(function (i) { return i.changed; }).length) + '/' + r.feat.counts.before + ' (7013)');
      if (r.sim) s.push('실행 ' + r.steps.length + '단계 · 최대 위치 변화 ' + (Math.round(r.maxDelta * 1000) / 1000) + ' mm');
    }
    $('bannerSub').textContent = s.join('   ');
    $('cntAlarm').textContent = c.alarm; $('cntWarn').textContent = c.warn; $('cntInfo').textContent = c.info;
  }

  /* 좌측: 에디터 */
  function viewFiles() {
    var r = state.res, p = state.payload, list = [{ id: 'c', name: 'O7513 좌표계', b: p.before.c, a: p.after.c }, { id: 'f', name: 'O7013 개별 형상', b: p.before.f, a: p.after.f }];
    return list;
  }
  function renderEditor() {
    var tabs = $('fileTabs'); tabs.innerHTML = '';
    viewFiles().forEach(function (f) {
      var rows = K.diffRows(f.b, f.a); state.rowsCache[f.id] = rows;
      var n = rows.rows.filter(function (r) { return r.t !== 's'; }).length;
      var b = document.createElement('button'); b.className = 'tab' + (state.view === f.id ? ' on' : ''); b.setAttribute('role', 'tab'); b.setAttribute('aria-selected', state.view === f.id);
      b.innerHTML = esc(f.name) + (n ? ' <span class="pill">' + n + '</span>' : ''); b.onclick = function () { state.view = f.id; renderEditor(); };
      tabs.appendChild(b);
    });
    var f = viewFiles().filter(function (x) { return x.id === state.view; })[0] || viewFiles()[0];
    var d = state.rowsCache[f.id] || (state.rowsCache[f.id] = K.diffRows(f.b, f.a));
    var host = $('editor'), html = [], A = d.A, B = d.B, only = state.onlyChanged, ctx = 2, show = {};
    if (only) d.rows.forEach(function (r, i) { if (r.t !== 's') for (var k = i - ctx; k <= i + ctx; k++) show[k] = 1; });
    var gap = false;
    d.rows.forEach(function (r, i) {
      if (only && !show[i]) { gap = true; return; }
      if (gap) { html.push('<div class="gap">⋯ 변경 없는 줄 생략 ⋯</div>'); gap = false; }
      var la = r.a >= 0 ? A[r.a] : '', lb = r.b >= 0 ? B[r.b] : '';
      var corrB = r.b >= 0 ? K.parseCorrLine(lb) : null, corrA = r.a >= 0 ? K.parseCorrLine(la) : null;
      var cls = r.t === 's' ? '' : r.t === 'c' ? 'chg' : r.t === 'd' ? 'del' : 'add';
      var left, right;
      if (r.t === 'c') { var td = K.tokenDiff(la, lb); left = tokHtml(td.ta, td.ca, 'x-del'); right = tokHtml(td.tb, td.cb, 'x-add'); }
      else { left = esc(la); right = esc(lb); }
      var tag = (corrB || corrA) ? ' data-w="' + ((corrB || corrA).w) + '" data-h="' + (((corrB || corrA).h === null) ? '' : (corrB || corrA).h) + '"' : '';
      html.push('<div class="ln ' + cls + '" data-i="' + i + '"' + tag + '>' +
        '<span class="no">' + (r.a >= 0 ? r.a + 1 : '') + '</span><span class="code l">' + left + '</span>' +
        '<span class="no">' + (r.b >= 0 ? r.b + 1 : '') + '</span><span class="code r">' + right + '</span></div>');
    });
    host.innerHTML = html.join('');
    host.onclick = function (e) {
      var ln = e.target.closest('.ln'); if (!ln) return;
      var w = ln.getAttribute('data-w'), h = ln.getAttribute('data-h');
      if (w) { selectCorrection(parseFloat(w), h === '' ? null : parseFloat(h)); markLine(ln); }
    };
    $('lnCount').textContent = '변경 ' + d.rows.filter(function (r) { return r.t !== 's'; }).length + '줄';
  }
  function tokHtml(tokens, idx, cls) {
    var set = {}; idx.forEach(function (i) { set[i] = 1; });
    return tokens.map(function (t, i) { return set[i] && t.trim() !== '' ? '<mark class="' + cls + '">' + esc(t) + '</mark>' : esc(t); }).join('');
  }
  function markLine(el) { var c = document.querySelector('.ln.sel'); if (c) c.classList.remove('sel'); if (el) el.classList.add('sel'); }

  /* 가공 프로그램 에디터(실행 위치 하이라이트) */
  function renderProgramView() {
    var r = state.res, host = $('progView'); if (!r.sim) { host.innerHTML = '<div class="empty">이 화면에 가공 NC 프로그램이 없어 실행 위치를 표시하지 못합니다. K-align 의 시뮬레이션 검증 버튼으로 열면 공정별 기준 NC(OP40A-2, 050A-1, 060A-1)가 자동으로 들어갑니다.</div>'; return; }
    var st = r.steps[state.selStep]; if (!st) { host.innerHTML = '<div class="empty">재생하거나 단계를 선택하면 실행 중인 줄이 표시됩니다.</div>'; return; }
    var prog = (state.side === 'before' ? r.sim.pb : r.sim.pa).list.filter(function (p) { return p.name === st.file; })[0];
    if (!prog) { host.innerHTML = ''; return; }
    var lo = Math.max(0, st.line - 9), hi = Math.min(prog.lines.length, st.line + 10), out = ['<div class="pf">' + esc(st.file) + '  ·  L' + st.line + '</div>'];
    var raw = (state.payload.programs && state.payload.programs[st.file]) || (st.file === 'O7513.nc' ? state.payload[state.side].c : st.file === 'O7013.nc' ? state.payload[state.side].f : '');
    var rl = String(raw).replace(/\r/g, '').split('\n');
    for (var i = lo; i < hi; i++) out.push('<div class="pl' + (i + 1 === st.line ? ' now' : '') + '"><span class="no">' + (i + 1) + '</span><span class="code">' + esc(rl[i] === undefined ? '' : rl[i]) + '</span></div>');
    host.innerHTML = out.join('');
    var n = host.querySelector('.now'); if (n) n.scrollIntoView({ block: 'center' });
  }

  /* ---------- 공구 1개 단위 ---------- */
  function firstUnitWithMotion() {
    var u = (state.res && state.res.toolUnits) || [];
    for (var i = 0; i < u.length; i++) if (u[i].frames.length) return i;
    return 0;
  }
  function curUnit() { var u = state.res && state.res.toolUnits; return u && u[state.unitIdx] ? u[state.unitIdx] : null; }
  /* 공구 이름: 툴 리스트(화성세타헤드 툴 리스트.xlsx)가 있으면 그 공구명·지름을 쓰고, 없으면 NC 의 이름·지름 라벨을 쓴다. */
  function unitName(u) {
    var inf = u.info; if (!inf) return '3D 모델 없음';
    if (inf.list_name) return inf.list_name + ' ' + (inf.list_dia !== undefined && inf.list_dia !== null && inf.list_dia !== '' ? (isNaN(Number(inf.list_dia)) ? inf.list_dia : 'D' + Number(inf.list_dia)) : (inf.nc_dia_label || ''));
    return inf.tool_type + ' ' + (inf.nc_dia_label || '');
  }
  /* 공구 3D 가 NC 와 다를 때의 안내문. 화면에는 "확인 필요" 칩만 두고, 칩을 누르면 이 글이 나온다. */
  function unitWarnText(u) {
    var inf = u.info;
    if (inf && inf.sim_ready === '확인 필요') return '3D 공구가 NC 와 다릅니다: ' + (inf.note || inf.status);
    if (!inf) return '공구 3D 자료에 OP' + state.res.opNo + ' ' + (u.key || 'T' + u.nc) + ' 이(가) 없습니다.';
    if (!inf.profile) return '이 공구는 3D 모양이 없어 가는 막대로 표시합니다.';
    return '';
  }
  function unitBadge(u) {
    var m = unitWarnText(u); if (!m) return '';
    return '<span class="chip warn clk" data-msg="' + esc(m) + '">' + (!u.info || !u.info.profile ? '3D 없음' : '확인 필요') + '</span>';
  }
  function fmtTime(s) { s = Math.round(s); var m = Math.floor(s / 60), x = s % 60; return (m ? m + '분 ' : '') + x + '초'; }
  function showPop(txt) { var p = $('warnPop'); if (!txt) { p.hidden = true; return; } if (!p.hidden && p.textContent === txt) { p.hidden = true; return; } p.textContent = txt; p.hidden = false; }
  function hidePop() { $('warnPop').hidden = true; }
  function renderToolList() {
    var r = state.res, host = $('toolList'), units = r.toolUnits || [];
    if (!r.sim || !units.length) { host.innerHTML = '<div class="empty">공구 정보가 없습니다(궤적 시뮬레이션 없음).</div>'; return; }
    var lim = r.limits ? r.limits.pathWarn : 0.5;
    host.innerHTML = units.map(function (u, i) {
      var cls = 'tl' + (i === state.unitIdx ? ' on' : '') + (u.issues ? ' alarm' : u.dMax >= lim ? ' warn' : '');
      return '<button class="' + cls + '" data-u="' + i + '" role="option" aria-selected="' + (i === state.unitIdx) + '">' +
        '<span class="tn">' + esc(u.key || ('T' + u.nc)) + '</span><span class="tt">' + esc(unitName(u)) + '</span>' +
        '<span class="tm">홀 ' + u.tags.length + ' · 최대Δ ' + (u.dMax ? u.dMax.toFixed(3) : '-') + '</span>' + unitBadge(u) + '</button>';
    }).join('');
    host.onclick = function (e) {
      var b = e.target.closest('button[data-u]'); if (!b) return;
      var chip = e.target.closest('.chip[data-msg]'), idx = parseInt(b.getAttribute('data-u'), 10);
      if (idx !== state.unitIdx) selectUnit(idx, true);
      if (chip) showPop(chip.getAttribute('data-msg'));
    };
  }
  function selectUnit(i, fit) {
    var r = state.res, units = r.toolUnits || []; stopPlay(); hidePop();
    if (!units.length) { state.unitIdx = 0; if (state.viewer) state.viewer.showUnit(r, null); renderPlayer(); updateCursor(false); return; }
    state.unitIdx = Math.max(0, Math.min(units.length - 1, i)); state.frame = 0;
    var u = units[state.unitIdx];
    Array.prototype.forEach.call(document.querySelectorAll('#toolList .tl'), function (b) {
      var on = parseInt(b.getAttribute('data-u'), 10) === state.unitIdx; b.classList.toggle('on', on); b.setAttribute('aria-selected', on); if (on) b.scrollIntoView({ block: 'nearest' });
    });
    var inf = u.info;
    $('toolTitle').textContent = (u.key || 'T' + u.nc) + (inf ? '  ' + unitName(u) : '');
    var sub = [];
    if (inf) { sub.push((inf.list_len_mm !== undefined && inf.list_len_mm !== null ? '툴 리스트 길이 ' + inf.list_len_mm : 'NC 길이 ' + inf.nc_tl_mm) + ' mm'); if (inf.length_3d_mm) sub.push('3D 전장 ' + inf.length_3d_mm + ' mm'); if (inf.nc_tl_mm_before_list !== undefined && Math.abs(Number(inf.nc_tl_mm_before_list) - Number(inf.nc_tl_mm)) > 0.05) sub.push('NC TL ' + inf.nc_tl_mm_before_list + ' 와 다름'); }
    else sub.push('3D 모델이 없어 가는 막대로 표시합니다');
    sub.push('공정 N' + u.procs.join(', N'));
    $('toolSub').textContent = sub.join(' · ');
    var warn = unitWarnText(u);
    if (state.viewer) state.viewer.showUnit(r, u);
    $('toolChip').hidden = !warn; $('toolChip').textContent = !inf || !inf.profile ? '3D 없음' : '확인 필요'; state.toolWarnText = warn;
    renderPlayer(); updateCursor(false); if (fit && state.viewer) state.viewer.fit();
  }
  function unitFrames() { var u = curUnit(); return u ? u.frames : []; }
  function unitFrame(i) { var r = state.res, u = curUnit(); return u && u.frames[i] !== undefined ? r.frames[u.frames[i]] : null; }

  /* 우측 */
  /* 내용 칸: 공구명 + 공구경 + 가공명(홀/면/마킹) 만 보인다. 공구 번호·홀 이름·길이·각도는 T 열과 마우스를 올리면 나오는 전체 이름에 있다. */
  function briefName(n) {
    var s = String(n || '').replace(/\s+/g, ' ').trim(); if (!s) return '';
    var parts = s.split(/\s*,\s*/), head = parts[0].replace(/^T\d+[ _]*/i, '').trim();
    if (!head || head.length > 22 || /=/.test(head)) return s.slice(0, 20);
    head = head.replace(/^MILLING ROUGH$/i, 'MILL ROUGH').replace(/^MILLING$/i, 'MILL').replace(/^ENDMILL$/i, 'ENDMILL').replace(/^BORRING$/i, 'BORING');
    var dia = '';
    for (var i = 1; i < parts.length; i++) { var p = parts[i].replace(/\s+DP\S+$/i, ''); if (/^(D\d|M\d|PT\d|G\d|R\d)/i.test(p)) { dia = p; break; } }
    var work = /\bMARKING\b/i.test(s) ? '마킹' : (/\bHOLE\b/i.test(s) ? '홀' : (/\b(CUT|FACE)\b/i.test(s) ? '면' : ''));
    // 보링처럼 지름이 여러 개(D11.5/31.84/36.9/…)인 공구는 첫 두 개만 보이고 나머지는 마우스를 올리면 전체 이름에 나온다
    var ds = dia.split('/'); if (ds.length > 2) dia = ds[0] + '/…'; else if (dia.length > 12) dia = dia.slice(0, 11) + '…';
    return (head + (dia ? ' ' + dia : '') + (work ? ' · ' + work : '')).trim();
  }
  function renderProcTable() {
    var r = state.res, solo = !!(state.payload && state.payload.meta && state.payload.meta.standalone);
    var rows = ['<tr><th>공정</th><th>공구 · 가공 · 공구경</th><th>T</th>' + (solo ? '' : '<th>Δ</th>') + '<th title="정상 / 주의 / 이상">●</th></tr>'];
    r.procs.forEach(function (g) {
      var sel = state.procFilter === g.proc ? ' sel' : '', st = g.status === 'alarm' ? '이상' : g.status === 'warn' ? '주의' : '정상';
      // T 열 = 이름 맨 앞의 공구 번호(예: "T01 MILLING …" → T01). 이름에 번호가 없는 준비 구간은 '-'.
      var tm = /^T(\d+)/i.exec(g.name || ''), own = tm ? 'T' + (tm[1].length < 2 ? '0' + tm[1] : tm[1]) : '-';
      rows.push('<tr class="' + g.status + sel + '" data-p="' + g.proc + '" title="' + esc(g.name) + '"><td class="num">' + (g.proc || '-') + '</td><td class="nm">' + esc(briefName(g.name) || '준비') + '</td><td class="num">' + esc(own) + '</td>' + (solo ? '' : '<td class="num ' + (g.dMax >= 0.5 ? 'big' : '') + '">' + (g.dMax ? g.dMax.toFixed(3) : '-') + '</td>') + '<td title="' + st + '"><span class="dot ' + g.status + '" role="img" aria-label="' + st + '"></span></td></tr>');
    });
    var t = $('procTable'); t.innerHTML = rows.join('');
    t.onclick = function (e) {
      var tr = e.target.closest('tr[data-p]'); if (!tr) return; var p = parseInt(tr.getAttribute('data-p'), 10);
      state.procFilter = state.procFilter === p ? null : p; renderProcTable();
      var g = r.procs.filter(function (x) { return x.proc === p; })[0]; if (g && state.procFilter === p) { jumpToStep(g.first); } if (state.viewer) state.viewer.highlightSteps(state.procFilter === null ? [] : r.steps.filter(function (s) { return s.proc === p; }).map(function (s) { return s.i; }));
    };
    if (!r.sim) t.innerHTML = '<tr><td class="empty" colspan="5">궤적 시뮬레이션이 없어 공정 표를 만들지 못했습니다.</td></tr>';
  }
  function shortName(n) { return String(n || '').replace(/\s+/g, ' ').replace(/,\s*B\d+\s*$/, '').slice(0, 44); }

  function renderDiffTable() {
    var r = state.res, host = $('diffTable'), rows = [];
    var items = r.coord.items.concat(r.feat.items).filter(function (i) { return i.changed; });
    rows.push('<tr><th>줄</th><th>대상</th><th>ΔX</th><th>ΔY</th><th>ΔZ</th><th>다른 항목</th></tr>');
    if (!items.length) rows.push('<tr><td colspan="6" class="empty">변경된 보정 줄이 없습니다.</td></tr>');
    items.forEach(function (it) {
      var file = it.kind === 'C' ? '7513' : '7013', nm = (it.kind === 'C' ? 'W' + it.w : 'W' + it.w + ' H' + it.h) + (it.name ? ' ' + it.name : '');
      var other = it.fieldChanges.filter(function (f) { return f.f !== 'E'; }).map(function (f) { return f.f + ' ' + f.b + '→' + f.a; }).concat(it.fieldChanges.filter(function (f) { return f.f === 'E'; }).map(function (f) { return 'E ' + f.b + '→' + f.a; })).join(', ');
      rows.push('<tr class="' + (it.fieldChanges.some(function (f) { return f.f !== 'E'; }) ? 'alarm' : '') + '" data-k="' + it.kind + '" data-w="' + it.w + '" data-h="' + (it.h === null ? '' : it.h) + '"><td class="num">' + file + ' L' + (it.aLine || it.bLine) + '</td><td class="nm" title="' + esc(it.pname) + '">' + esc(nm) + '</td>' +
        '<td class="num ' + dcls(it.d.x) + '">' + f3(it.d.x) + '</td><td class="num ' + dcls(it.d.y) + '">' + f3(it.d.y) + '</td><td class="num ' + dcls(it.d.z) + '">' + (it.kind === 'F' ? '-' : f3(it.d.z)) + '</td><td>' + esc(other || '-') + '</td></tr>');
    });
    host.innerHTML = rows.join('');
    host.onclick = function (e) { var tr = e.target.closest('tr[data-w]'); if (!tr) return; selectCorrection(parseFloat(tr.getAttribute('data-w')), tr.getAttribute('data-h') === '' ? null : parseFloat(tr.getAttribute('data-h')), tr.getAttribute('data-k')); };
  }
  function dcls(v) { return v === 0 ? 'z' : Math.abs(v) >= 0.3 ? 'big' : 'sm'; }

  function renderAlarms() {
    var r = state.res, host = $('alarmList'), out = [];
    var order = { alarm: 0, warn: 1, info: 2 }, lbl = { alarm: '이상', warn: '주의', info: '참고' };
    if (!r.issues.length) out.push('<div class="ok-note">좌표값 이외의 변경, 실행 오류, 한도 초과가 발견되지 않았습니다.</div>');
    r.issues.slice().sort(function (a, b) { return order[a.sev] - order[b.sev]; }).forEach(function (it, idx) {
      out.push('<button class="iss ' + it.sev + '" data-i="' + r.issues.indexOf(it) + '"><span class="sev">' + lbl[it.sev] + '</span><span class="wh">' + esc(it.where) + '</span><span class="ms">' + esc(it.msg) + '</span></button>');
    });
    host.innerHTML = out.join('');
    host.onclick = function (e) {
      var b = e.target.closest('.iss'); if (!b) return; var it = r.issues[parseInt(b.getAttribute('data-i'), 10)];
      if (it.step !== undefined) jumpToStep(it.step);
      else { var m = /^(7513|7013) L(\d+)/.exec(it.where); if (m) { state.view = m[1] === '7513' ? 'c' : 'f'; renderEditor(); var n = document.querySelector('#editor .ln .no'); focusLine(parseInt(m[2], 10)); } }
    };
  }
  function focusLine(no) {
    var host = $('editor'), nodes = host.querySelectorAll('.ln');
    for (var i = 0; i < nodes.length; i++) { var r = state.rowsCache[state.view].rows[parseInt(nodes[i].getAttribute('data-i'), 10)]; if (r && r.b + 1 === no) { markLine(nodes[i]); nodes[i].scrollIntoView({ block: 'center' }); return; } }
  }

  /* 코드 줄 선택: 상세표(ΔX ΔY ΔZ F S 각도) + 3D 강조 */
  function selectCorrection(w, h, kind) {
    var r = state.res, it = r.coord.items.concat(r.feat.items).filter(function (x) { return x.w === w && (h === null ? x.h === null : x.h === h) && (!kind || x.kind === kind); })[0];
    if (!it) { return; }
    var tag = (it.name || '').replace(/\s.*$/, '');
    // 해당 공정/홀의 실행 단계 찾기
    var steps = r.steps.filter(function (s) { return s.proc === w && (!tag || !s.tag || s.tag === tag || it.kind === 'C'); });
    var s = steps.filter(function (x) { return x.frames > 0; })[0] || steps[0];
    var rows = [];
    function row(k, b, a, d) { rows.push('<tr><th>' + k + '</th><td class="num">' + b + '</td><td class="num">' + a + '</td><td class="num ' + (d === '0.000' || d === '-' ? 'z' : 'big') + '">' + d + '</td></tr>'); }
    function ch(a, b) { return f3(b - a); }
    var bb = it.b, aa = it.a || {};
    row('X 보정값', bb.x, aa.x, ch(bb.x, aa.x)); row('Y 보정값', bb.y, aa.y, ch(bb.y, aa.y)); if (it.kind === 'C') row('Z 보정값', bb.z, aa.z, ch(bb.z, aa.z));
    var st = s ? s.b.st : null, sa = s && s.a ? s.a.st : null;
    row('이송 F', st ? st.f : '-', sa ? sa.f : '-', st && sa ? f3(sa.f - st.f) : '-');
    row('회전수 S', st ? st.s : '-', sa ? sa.s : '-', st && sa ? f3(sa.s - st.s) : '-');
    row('각도 B', st ? st.b : '-', sa ? sa.b : '-', st && sa ? f3(sa.b - st.b) : '-');
    row('공구 T', st ? 'T' + st.t : '-', sa ? 'T' + sa.t : '-', st && sa ? (st.t === sa.t ? '0.000' : '다름') : '-');
    if (s) { row('위치 ΔX(부품)', '', '', f3(s.d[0])); row('위치 ΔY(부품)', '', '', f3(s.d[1])); row('위치 ΔZ(부품)', '', '', f3(s.d[2])); }
    $('detailHead').textContent = (it.kind === 'C' ? '7513 L' : '7013 L') + (it.aLine || it.bLine) + '  ·  W' + w + (h !== null ? ' H' + h : '') + (it.name ? '  ' + it.name : '');
    $('detailTable').innerHTML = '<tr><th></th><th>보정 전</th><th>보정 후</th><th>차이</th></tr>' + rows.join('');
    $('detailBox').hidden = false;
    if (s) jumpToStep(s.i, true);
    if (state.viewer && steps.length) state.viewer.highlightSteps(steps.map(function (x) { return x.i; }));
  }

  /* ---------- 재생 (선택한 공구 1개의 프레임만) ---------- */
  function renderPlayer() {
    if (state.all) return;   // 전체 재생 중에는 이어서 재생하므로 위치 막대를 건드리지 않는다
    var r = state.res, u = curUnit(), n = u ? u.frames.length : 0, sl = $('seek'); sl.max = Math.max(0, n - 1); sl.value = 0;
    $('frameTotal').textContent = n; stopPlay();
    var m = $('marks'); m.innerHTML = '';
    if (!n) return;
    var lim = r.limits || { pathWarn: 0.5, pathAlarm: 1.2 }, seen = {};
    u.frames.forEach(function (k, i) {
      var f = r.frames[k], st = r.steps[f.step]; if (seen[f.step]) return; seen[f.step] = 1;
      if (st.dMax >= lim.pathWarn) { var d = document.createElement('i'); d.style.left = (i / n * 100) + '%'; d.className = st.dMax >= lim.pathAlarm ? 'a' : 'w'; m.appendChild(d); }
      if (f.unreached) { var e = document.createElement('i'); e.className = 'a'; e.style.left = (i / n * 100) + '%'; m.appendChild(e); }
    });
  }
  function updateCursor(focus, keepFrac) {
    var r = state.res; if (!r) return; if (!keepFrac) { state.frac = undefined; if (!state.all) state.linkTip = null; } var u = curUnit(), f = unitFrame(state.frame), n = u ? u.frames.length : 0;
    $('frameNo').textContent = n ? state.frame + 1 : 0; $('seek').value = state.frame;
    if (!f) {
      renderProgramView(); $('liveProc').textContent = '-'; $('liveTool').textContent = '-'; $('liveTag').textContent = '-';
      $('liveDelta').textContent = '이 공구는 이동 경로가 없습니다'; $('liveDelta').className = ''; $('liveTable').innerHTML = ''; $('liveChg').innerHTML = ''; return;
    }
    var st = r.steps[f.step]; state.selStep = f.step;
    var pg = r.procs.filter(function (g) { return g.proc === st.proc; })[0];
    $('liveProc').textContent = st.proc ? 'N' + st.proc + ' ' + shortName(pg ? pg.name : '') : '준비';
    var tbl = String(r.opNo) === '40' ? 'B축 로터리 테이블' : 'A축 틸팅 테이블', pose = state.viewer && state.viewer.headMesh && state.viewer.headPoseOk === false;
    $('liveTool').textContent = (u.key || 'T' + u.nc) + '  S' + st.b.st.s + '  F' + st.b.st.f;
    $('liveAng').textContent = (String(r.opNo) === '40' ? 'B ' : 'A ') + f.bang + '° · ' + tbl + (pose ? ' · 이 각도는 헤드 변환 없음(헤드 숨김)' : '');
    $('liveTag').textContent = st.tag || '-';
    $('liveDelta').textContent = f.unreached ? '보정 후 NC 는 여기까지 실행되지 못함(알람 정지)' : 'Δ ' + f3(f.dm[0]) + ' / ' + f3(f.dm[1]) + ' / ' + f3(f.dm[2]);
    $('liveDelta').className = f.unreached ? 'big' : Math.max(Math.abs(f.dm[0]), Math.abs(f.dm[1]), Math.abs(f.dm[2])) >= (r.limits ? r.limits.pathWarn : 0.5) ? 'big' : '';
    if (state.viewer) { state.viewer.setCursor(state.frame, focus, state.frac); if (state.linkTip) state.viewer.setTipProg(state.linkTip.ang, state.linkTip.p); }
    if (state.linkTip) { $('liveProc').textContent = '공구 교환 구간'; $('liveDelta').textContent = state.linkTip.msg; $('liveDelta').className = ''; }
    renderProgramView(); renderLive(st, f);
  }
  function renderLive(st, f) {
    var t = $('liveTable'), rows = ['<tr><th></th><th>보정 전</th><th>보정 후</th><th>차이</th></tr>'];
    var pb = f.prog, pa = f.progA;
    function row(k, b, a, d) { rows.push('<tr><th>' + k + '</th><td class="num">' + b + '</td><td class="num">' + a + '</td><td class="num ' + (d === '-' || d === '0.000' || d === '+0.000' ? 'z' : 'big') + '">' + d + '</td></tr>'); }
    row('X (프로그램)', pb[0].toFixed(3), pa[0].toFixed(3), f3(pa[0] - pb[0])); row('Y (프로그램)', pb[1].toFixed(3), pa[1].toFixed(3), f3(pa[1] - pb[1])); row('Z (프로그램)', pb[2].toFixed(3), pa[2].toFixed(3), f3(pa[2] - pb[2]));
    var a = st.a ? st.a.st : null, b = st.b.st;
    row('좌표계 오프셋 X', b.off[0].toFixed(3), a ? a.off[0].toFixed(3) : '-', a ? f3(a.off[0] - b.off[0]) : '-');
    row('좌표계 오프셋 Y', b.off[1].toFixed(3), a ? a.off[1].toFixed(3) : '-', a ? f3(a.off[1] - b.off[1]) : '-');
    row('좌표계 오프셋 Z', b.off[2].toFixed(3), a ? a.off[2].toFixed(3) : '-', a ? f3(a.off[2] - b.off[2]) : '-');
    row('이송 F', b.f, a ? a.f : '-', a ? f3(a.f - b.f) : '-'); row('회전수 S', b.s, a ? a.s : '-', a ? f3(a.s - b.s) : '-'); row('각도', b.b, a ? a.b : '-', a ? f3(a.b - b.b) : '-');
    t.innerHTML = rows.join('');
    var ch = st.changes.map(function (c) { return '<div class="chg-line">' + esc(c.f) + ': ' + esc(String(c.b)) + ' → ' + esc(String(c.a)) + '</div>'; }).join('');
    $('liveChg').innerHTML = ch || '<div class="muted">좌표 외 동작 차이 없음</div>';
  }
  /* 단계(si) 로 이동: 그 단계가 속한 공구를 고르고 그 단계의 첫 프레임에 둔다 */
  function jumpToStep(si, focus) {
    var r = state.res, st = r.steps[si]; if (!st) return; stopPlay();
    var units = r.toolUnits || [], ui = -1, i, j, k;
    for (i = 0; i < units.length; i++) if (units[i].steps.indexOf(si) >= 0) { ui = i; break; }
    if (ui < 0) for (j = 0; j < units.length; j++) if (units[j].first <= si) ui = j;
    if (ui >= 0 && ui !== state.unitIdx) selectUnit(ui, true);
    var u = curUnit(); if (!u) { state.selStep = si; renderProgramView(); return; }
    var fi = -1;
    if (st.frame0 >= 0) fi = u.frames.indexOf(st.frame0);
    if (fi < 0) for (k = 0; k < u.frames.length; k++) if (r.frames[u.frames[k]].step >= si) { fi = k; break; }
    if (fi >= 0) { state.frame = fi; updateCursor(focus !== false); } else { state.selStep = si; renderProgramView(); }
  }
  /* ---------- 재생: 실제 시간 기준 ----------
   * 1× = 가공 속도 그대로(절삭은 NC 의 F, 급송은 설비 급송 속도 가정). 공구 1개 재생은 그 공구의 시간(u.tcum), 전체 재생은 res.seq 의 시간표를 따른다. */
  function stopPlay() {
    if (state.keepPlay) return;
    if (state.play) { clearInterval(state.play); state.play = null; }
    state.all = false; state.linkTip = null;
    $('btnPlay').textContent = '▶ 재생'; $('btnPlay').setAttribute('aria-pressed', 'false');
    $('btnAll').textContent = '▶ 전체 재생'; $('btnAll').setAttribute('aria-pressed', 'false');
  }
  function frameAt(tcum, t) {   // tcum[k] <= t < tcum[k+1] 인 k (이분 탐색)
    var lo = 0, hi = tcum.length - 2; if (hi < 0) return 0;
    while (lo < hi) { var mid = (lo + hi + 1) >> 1; if (tcum[mid] <= t) lo = mid; else hi = mid - 1; }
    return lo;
  }
  function showFrameAt(u, t) {
    var k = frameAt(u.tcum, t), span = u.tcum[k + 1] - u.tcum[k], fr = span > 0 ? Math.min(1, Math.max(0, (t - u.tcum[k]) / span)) : 1;
    state.frac = fr;
    if (k !== state.frame) { state.frame = k; state.linkTip = null; updateCursor(false, true); }
    else if (state.viewer) state.viewer.setCursor(k, false, fr);
  }
  function startTimer(tick) {
    state.last = performance.now();
    state.play = setInterval(function () {
      var now = performance.now(), dt = Math.min(0.25, (now - state.last) / 1000) * state.speed; state.last = now; tick(dt);
    }, 40);
  }
  function startPlay() {
    var u = curUnit(), n = unitFrames().length; if (!u || !n) return;
    stopPlay(); state.all = false;
    if (state.frame >= n - 1) state.frame = 0;
    state.t = u.tcum[state.frame];
    $('btnPlay').textContent = '❚❚ 정지'; $('btnPlay').setAttribute('aria-pressed', 'true');
    startTimer(function (dt) {
      state.t += dt;
      if (state.t >= u.time) { state.frame = n - 1; state.frac = 1; stopPlay(); updateCursor(false); return; }
      showFrameAt(u, state.t);
    });
  }
  /* 전체 재생: 모든 공구를 NC 순서대로. 공구 사이는 (마지막 위치 → 공구교환 위치) → 교환 → (공구교환 위치 → 다음 시작 위치). */
  function startAll() {
    var r = state.res; if (!r || !r.seq || !r.seq.length) { toast('재생할 이동이 있는 공구가 없습니다.'); return; }
    stopPlay(); state.all = true; state.gt = 0; state.phase = ''; state.curSeq = -1;
    $('btnAll').textContent = '❚❚ 정지'; $('btnAll').setAttribute('aria-pressed', 'true');
    startTimer(function (dt) {
      state.gt += dt;
      if (state.gt >= r.cycleSec) { var lastE = r.seq[r.seq.length - 1], lu = r.toolUnits[lastE.ui]; state.frame = lu.frames.length - 1; state.frac = 1; stopPlay(); $('cycleInfo').textContent = '전체 사이클 ' + fmtTime(r.cycleSec) + ' 재생 완료'; updateCursor(false); return; }
      allTick(r, state.gt);
    });
  }
  function allTick(r, gt) {
    var i = state.curSeq >= 0 && r.seq[state.curSeq] && gt >= r.seq[state.curSeq].t0 ? state.curSeq : 0, e;
    while (i < r.seq.length - 1 && gt >= (r.seq[i].link ? r.seq[i].link.t1 : r.seq[i].t1)) i++;
    e = r.seq[i]; state.curSeq = i;
    $('cycleInfo').textContent = '전체 재생 ' + fmtTime(gt) + ' / ' + fmtTime(r.cycleSec) + '  · 공구 ' + (i + 1) + '/' + r.seq.length;
    var L = e.link;
    if (gt < e.t1 || !L) {   // 공구 가공 구간
      var u = r.toolUnits[e.ui];
      if (state.unitIdx !== e.ui || state.phase !== 'cut' + i) { state.keepPlay = true; try { selectUnit(e.ui, false); } finally { state.keepPlay = false; } state.phase = 'cut' + i; state.frame = -1; $('seek').max = u.frames.length - 1; $('frameTotal').textContent = u.frames.length; }
      state.linkTip = null; showFrameAt(u, Math.max(0, gt - e.t0)); return;
    }
    var w = gt - e.t1, tc = L.tc, p, ang, msg, ph;
    if (w < L.d1) { ph = 'd1' + i; var f1 = L.d1 > 0 ? w / L.d1 : 1; p = lerp3(L.p0, tc, f1); ang = L.a0; msg = '공구 교환 위치로 복귀(급송)'; }
    else if (w < L.d1 + L.change) { ph = 'ch' + i; p = tc; ang = L.a1; msg = '공구 교환 ' + L.change + '초 · ' + (r.toolUnits[L.to].key || 'T' + r.toolUnits[L.to].nc) + ' 로 교체'; }
    else { ph = 'd2' + i; var f2 = L.d2 > 0 ? (w - L.d1 - L.change) / L.d2 : 1; p = lerp3(tc, L.p1, f2); ang = L.a1; msg = '다음 공구 시작 위치로 이동(급송)'; }
    if (state.phase !== ph) {
      state.phase = ph;
      if (ph.indexOf('ch') === 0 || ph.indexOf('d2') === 0) { if (state.unitIdx !== L.to) { state.keepPlay = true; try { selectUnit(L.to, false); } finally { state.keepPlay = false; } } state.frame = 0; }
      else state.frame = r.toolUnits[e.ui].frames.length - 1;
      state.frac = undefined; state.linkTip = { ang: ang, p: p, msg: msg }; updateCursor(false, true);
    }
    state.linkTip = { ang: ang, p: p, msg: msg };
    $('liveDelta').textContent = msg;
    if (state.viewer) state.viewer.setTipProg(ang, p);
  }
  function lerp3(a, b, t) { return [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t]; }
  function stepFrame(d) { stopPlay(); var n = unitFrames().length; if (!n) return; state.frame = Math.max(0, Math.min(n - 1, state.frame + d)); updateCursor(true); }
  function nextDiff(dir) {
    var r = state.res, fs = unitFrames(), th = 0.002; stopPlay();
    var cur = unitFrame(state.frame);
    for (var k = state.frame + dir; k >= 0 && k < fs.length; k += dir) {
      var f = r.frames[fs[k]];
      if (Math.max(Math.abs(f.dm[0]), Math.abs(f.dm[1]), Math.abs(f.dm[2])) >= th && (!cur || f.step !== cur.step)) { state.frame = k; updateCursor(true); return; }
    }
    toast(dir > 0 ? '이 공구에서 이후에 위치가 달라지는 지점이 없습니다.' : '이 공구에서 이전에 위치가 달라지는 지점이 없습니다.');
  }
  function nextIssue(dir) {
    var r = state.res, list = r.issues.filter(function (i) { return i.step !== undefined && i.sev !== 'info'; }).map(function (i) { return i.step; }).sort(function (a, b) { return a - b; });
    var cur = state.selStep, pick = null, i, j;
    if (dir > 0) { for (i = 0; i < list.length; i++) if (list[i] > cur) { pick = list[i]; break; } } else { for (j = list.length - 1; j >= 0; j--) if (list[j] < cur) { pick = list[j]; break; } }
    if (pick === null) toast('이동할 이상 지점이 없습니다.'); else jumpToStep(pick, true);
  }
  function stepUnit(d) {
    var u = (state.res.toolUnits || []); if (!u.length) return; var i = state.unitIdx + d;
    if (i < 0 || i >= u.length) { toast(d > 0 ? '마지막 공구입니다.' : '첫 공구입니다.'); return; }
    selectUnit(i, true);
  }

  /* ---------- 초기화 ---------- */
  function boot() {
    var cv = $('gl');
    try { state.viewer = new K.Viewer(cv, { dark: matchMedia('(prefers-color-scheme: dark)').matches }); }
    catch (e) { $('glFail').hidden = false; $('glFail').textContent = '3D 를 표시할 수 없습니다: ' + e.message; }
    window.addEventListener('resize', function () { if (state.viewer) state.viewer.resize(); });
    new ResizeObserver(function () { if (state.viewer) state.viewer.resize(); }).observe($('viewport'));
    $('btnPlay').onclick = function () { state.play && !state.all ? stopPlay() : startPlay(); };
    $('btnAll').onclick = function () { state.play && state.all ? stopPlay() : startAll(); };
    $('toolChip').onclick = function () { showPop(state.toolWarnText); };
    $('noteChip').onclick = function () { showPop(state.noteText); };
    $('warnPop').onclick = hidePop;
    $('btnPrev').onclick = function () { stepFrame(-1); }; $('btnNext').onclick = function () { stepFrame(1); };
    $('btnDiffPrev').onclick = function () { nextDiff(-1); }; $('btnDiffNext').onclick = function () { nextDiff(1); };
    $('btnIssuePrev').onclick = function () { nextIssue(-1); }; $('btnIssueNext').onclick = function () { nextIssue(1); };
    $('btnReset').onclick = function () { stopPlay(); state.frame = 0; updateCursor(true); };
    $('btnToolPrev').onclick = function () { stepUnit(-1); }; $('btnToolNext').onclick = function () { stepUnit(1); };
    $('seek').oninput = function () { stopPlay(); state.frame = parseInt(this.value, 10); updateCursor(false); };
    $('speed').onchange = function () { state.speed = parseFloat(this.value); };
    $('amp').oninput = function () { $('ampV').textContent = '×' + this.value; if (state.viewer) state.viewer.setAmp(parseFloat(this.value)); };
    $('headOpacity').oninput = function () { if (state.viewer) state.viewer.setHeadOpacity(parseFloat(this.value)); };
    ['B', 'A', 'Arrows', 'Holes', 'Rapid', 'Head', 'Tool'].forEach(function (k) { $('show' + k).onchange = function () { if (!state.viewer) return; state.viewer['show' + k] = this.checked; state.viewer.applyVis(); }; });
    ['iso', 'top', 'front', 'side'].forEach(function (v) { $('v_' + v).onclick = function () { if (state.viewer) state.viewer.view(v); }; });
    $('v_fit').onclick = function () { if (state.viewer) state.viewer.fit(); };
    $('onlyChanged').onchange = function () { state.onlyChanged = this.checked; renderEditor(); };
    $('sideSel').onchange = function () { state.side = this.value; renderProgramView(); };
    $('btnSnap').onclick = function () { if (!state.viewer) return; var a = document.createElement('a'); a.href = state.viewer.snapshot(); a.download = 'simulation.png'; a.click(); };
    $('btnReport').onclick = function () { exportReport(); };
    $('btnFile').onclick = openLoad;
    $('btnLoadCancel').onclick = closeLoad; $('btnLoadRun').onclick = runLoaded; $('btnLoadSet').onclick = function () { closeLoad(); openSettings('mains'); };
    $('btnPickMain').onclick = function () { $('inMain').click(); };
    $('btnPickC').onclick = function () { $('inC').click(); }; $('btnPickF').onclick = function () { $('inF').click(); };
    $('btnPickCmp').onclick = function () { $('fileIn').click(); };
    $('inMain').onchange = function () { onMain(this.files); this.value = ''; };
    $('inC').onchange = function () { onCorr('c', this.files[0]); this.value = ''; };
    $('inF').onchange = function () { onCorr('f', this.files[0]); this.value = ''; };
    $('fileIn').onchange = function () { closeLoad(); loadFiles(this.files); this.value = ''; };
    $('loadDlg').onclick = function (e) { if (e.target === this) closeLoad(); };
    $('unitChip').onclick = function () { var u = state.unitNote; showPop(u && (u.text || u.fill) ? [u.text, u.fill].filter(Boolean).join(' ') : ''); };
    $('btnSettings').onclick = function () { openSettings(); };
    $('btnSetClose').onclick = closeSettings; $('setDlg').onclick = function (e) { if (e.target === this) closeSettings(); };
    $('setDirIn').onchange = function () { onSetDir(this.files); this.value = ''; };
    $('setFileIn').onchange = function () { onSetFile(this.files[0]); this.value = ''; };
    $('btnSetExport').onclick = exportSettings; $('btnSetImport').onclick = function () { $('setImportIn').click(); };
    $('setImportIn').onchange = function () { importSettings(this.files[0]); this.value = ''; };
    document.addEventListener('keydown', function (e) {
      if (/INPUT|SELECT|TEXTAREA/.test(e.target.tagName)) return;
      if (e.key === ' ') { e.preventDefault(); state.play ? stopPlay() : startPlay(); }
      else if (e.key === 'Escape') { hidePop(); closeLoad(); closeSettings(); }
      else if (e.key === 'ArrowRight') stepFrame(e.shiftKey ? 20 : 1); else if (e.key === 'ArrowLeft') stepFrame(e.shiftKey ? -20 : -1);
      else if (e.key === 'n') nextDiff(1); else if (e.key === 'N') nextDiff(-1); else if (e.key === 'a') nextIssue(1);
      else if (e.key === ']') stepUnit(1); else if (e.key === '[') stepUnit(-1);
    });
    var cvEl = $('gl'), downAt = null;
    cvEl.addEventListener('pointerdown', function (e) { downAt = [e.clientX, e.clientY]; });
    cvEl.addEventListener('pointerup', function (e) {
      if (!downAt || Math.abs(e.clientX - downAt[0]) + Math.abs(e.clientY - downAt[1]) > 4 || !state.viewer) return;
      var h = state.viewer.pick(e.clientX, e.clientY); if (h) { jumpToStep(h.step, true); toast('홀 ' + h.tag); }
    });
    window.addEventListener('message', function (e) { var d = e.data; if (d && d.type === 'ksim-payload') applyPayload(d.payload); });
    loadSettings();
    if (window.KSIM_HEAD && state.viewer) { try { state.viewer.setHeadMesh(window.KSIM_HEAD); state.headKey = 'builtin'; } catch (e) { console.error(e); } }
    window.KSimApp = { load: applyPayload, state: state, run: run, selectUnit: selectUnit };
    if (window.KSIM_PAYLOAD) applyPayload(window.KSIM_PAYLOAD);
    else { renderEmpty(); openLoad(); }   // 입력이 없으면(앱의 "가공 시뮬레이션" 버튼·직접 열기) 불러오기 창부터 시작한다
  }
  function renderEmpty() { $('editor').innerHTML = '<div class="empty big">상단의 “NC 파일 불러오기” 에서 메인 프로그램(OP40·OP50·OP60), 좌표계(O7513), 개별 형상(O7013)을 불러오면 공정별 가공 시뮬레이션을 합니다.<br>K-align 의 NC 비교 화면에서 “시뮬레이션 검증” 으로 열면 보정 전/후 NC 로 자동으로 채워집니다.</div>'; }

  function loadFiles(list) {
    var files = Array.prototype.slice.call(list || []); if (!files.length) return;
    var reads = files.map(function (f) { return new Promise(function (res) { var r = new FileReader(); r.onload = function () { res({ name: f.name, path: f.webkitRelativePath || f.name, text: r.result }); }; r.readAsText(f, 'latin1'); }); });
    Promise.all(reads).then(function (all) {
      if (all.length === 1 && /\.json$/i.test(all[0].name)) { try { applyPayload(JSON.parse(all[0].text)); } catch (e) { toast('JSON 을 읽을 수 없습니다: ' + e.message); } return; }
      var pick = function (re, mod) { return all.filter(function (f) { return re.test(f.name) && (mod === undefined || /modify/i.test(f.path) === mod || /보정후|after/i.test(f.path) === mod); }); };
      var b7513 = all.filter(function (f) { return /7513/.test(f.name) && !/modify|보정후|after/i.test(f.path); })[0], a7513 = all.filter(function (f) { return /7513/.test(f.name) && /modify|보정후|after/i.test(f.path); })[0];
      var b7013 = all.filter(function (f) { return /7013/.test(f.name) && !/modify|보정후|after/i.test(f.path); })[0], a7013 = all.filter(function (f) { return /7013/.test(f.name) && /modify|보정후|after/i.test(f.path); })[0];
      if (!b7513 || !a7513 || !b7013 || !a7013) { toast('7513/7013 의 보정 전·후 4개 파일이 필요합니다(파일명에 modify 또는 폴더명 보정후).'); return; }
      var programs = {}, sie = all.some(function (f) { return /\.(spf|mpf)$/i.test(f.name); });
      all.forEach(function (f) {
        if (/\.nc$/i.test(f.name) && !/^(7513|7013)\.nc$/i.test(f.name)) programs[f.name] = f.text;
        else if (/\.(spf|mpf)$/i.test(f.name) && !/^O_(7513|7013)\.spf$/i.test(f.name)) programs[f.name] = f.text;
      });
      var opNo = (/OP(\d\d)_THETA3/i.exec(Object.keys(programs).join(' ')) || [])[1] || '50';
      var st = sie ? { controller: 'siemens', op: opNo, main: 'OP' + opNo + '_THETA3_TGDI' } : undefined;
      applyPayload({ meta: { title: '불러온 파일', op: '', unit: '', serial: '' }, programs: programs, before: { c: b7513.text, f: b7013.text }, after: { c: a7513.text, f: a7013.text }, settings: st });
    });
  }


  /* ---------- NC 파일 불러오기: 메인 프로그램 폴더 + 좌표계(O7513) + 개별 형상(O7013) ----------
   * K-align 의 "시뮬레이션 검증" 이 아니라 이 화면에서 직접 공정별 가공 시뮬레이션을 할 때 쓴다.
   * 보정 전/후 비교가 아니므로 보정 전 = 보정 후 = 불러온 NC 로 둔다. 메인 프로그램은 호기 폴더 1개씩 올린다. */
  var load = { main: null, c: null, f: null };
  function readText(file) { return new Promise(function (res, rej) { var r = new FileReader(); r.onload = function () { res(r.result); }; r.onerror = function () { rej(new Error(file.name + ' 을(를) 읽지 못했습니다')); }; r.readAsText(file, 'latin1'); }); }
  function setSt(id, text, cls) { var el = $(id); el.textContent = text; el.className = 'lst' + (cls ? ' ' + cls : ''); }
  function loadMsg(text, cls) { var el = $('loadMsg'); el.textContent = text || ''; el.className = 'lmsg' + (cls ? ' ' + cls : ''); }
  /* 설정에 저장해 둔 메인 프로그램·좌표계·개별 형상이 있으면 비어 있는 칸에 채운다(직접 고른 것이 우선). 공정이 여러 개면 가장 최근 항목. */
  function fillFromSettings() {
    var st = state.set; if (!st) return;
    function last(kind, procId) { var l = st[kind].filter(function (x) { return !procId || x.proc === procId; }); return l.length ? l[l.length - 1] : null; }
    if (!load.main) {
      var m = last('mains', null);
      if (m) { var p = st.processes.filter(function (x) { return x.id === m.proc; })[0]; if (p) load.main = { folder: m.folder, op: p.no, programs: m.programs, count: Object.keys(m.programs).length, c: null, f: null, fromSettings: true }; }
    }
    if (load.main) {
      var pr = st.processes.filter(function (x) { return x.no === load.main.op; })[0];
      if (pr && !load.c) { var c = last('coords', pr.id); if (c) load.c = describeCorr(c.name, c.text); }
      if (pr && !load.f) { var f = last('features', pr.id); if (f) load.f = describeCorr(f.name, f.text); }
    }
  }
  function openLoad() { fillFromSettings(); $('loadDlg').hidden = false; refreshLoad(); $('btnPickMain').focus(); }
  function closeLoad() { $('loadDlg').hidden = true; }
  function refreshLoad() {
    var S = K.source, lines = [], cls = '', ok = !!(load.main && load.c && load.f);
    if (load.main) setSt('stMain', 'OP' + load.main.op + '  ' + load.main.folder + '  (프로그램 ' + load.main.count + '개)', 'ok');
    if (load.c) setSt('stC', load.c.name + (load.c.sn ? '  ' + load.c.sn : ''), 'ok');
    if (load.f) setSt('stF', load.f.name + (load.f.sn ? '  ' + load.f.sn : ''), 'ok');
    if (load.main) {
      var op = load.main.op;
      [load.c, load.f].forEach(function (x) { if (x && x.op && x.op !== op) { lines.push(x.name + ' 은 OP' + x.op + ' 파일이라 OP' + op + ' 메인과 맞지 않습니다.'); ok = false; cls = 'bad'; } });
      [load.c, load.f].forEach(function (x) { if (x && x.ctl && x.ctl !== S.controllerOf(op)) { lines.push(x.name + ' 은 ' + (x.ctl === 'siemens' ? 'Siemens(OP50·OP60)' : 'Fanuc(OP40)') + ' 형식이라 OP' + op + ' 와 맞지 않습니다.'); ok = false; cls = 'bad'; } });
      if (load.c && load.c.kind !== '7513') { lines.push(load.c.name + ' 은 O7513(좌표계) 파일이 아닙니다.'); ok = false; cls = 'bad'; }
      if (load.f && load.f.kind !== '7013') { lines.push(load.f.name + ' 은 O7013(개별 형상) 파일이 아닙니다.'); ok = false; cls = 'bad'; }
      if (ok) {
        var un = S.unitNote({ serial: load.c.sn || load.f.sn, ncFolder: load.main.folder });
        if (un.diff) { lines.push('참고: NC 시리얼은 ' + un.snUnit + '호기, 메인 프로그램 폴더는 ' + un.folderUnit + '호기입니다. 그대로 실행하며 호기 차이는 실행 화면의 메인 프로그램 이름 옆에 표시됩니다.'); cls = 'warn'; }
        var mf = S.mainFor(op, S.detectModel(load.c.text) || 13, load.main.programs);
        if (!mf.ok) { lines.push('이 폴더에 메인 프로그램(' + (S.controllerOf(op) === 'fanuc' ? 'O' + (S.detectModel(load.c.text) || 13) : 'OP' + op + '_THETA3_TGDI.SPF') + ')이 없습니다. 3D 궤적 없이 NC 만 표시합니다.'); cls = 'warn'; }
      }
    } else if (load.c || load.f) lines.push('메인 프로그램 폴더를 먼저 불러오면 공정과 맞는지 확인합니다.');
    var miss = []; if (!load.main) miss.push('메인 프로그램'); if (!load.c) miss.push('좌표계(O7513)'); if (!load.f) miss.push('개별 형상(O7013)');
    if (miss.length) lines.push('아직 불러오지 않은 것: ' + miss.join(', '));
    loadMsg(lines.join('\n'), cls); $('btnLoadRun').disabled = !ok;
  }
  function onMain(files) {
    var S = K.source, all = Array.prototype.slice.call(files || []); if (!all.length) return;
    loadMsg('폴더를 읽는 중…');
    Promise.all(all.map(function (f) { return readText(f).then(function (t) { return { path: f.webkitRelativePath || f.name, name: f.name, size: f.size, text: t }; }); })).then(function (list) {
      var pick = S.pickFolder(list, load.c ? load.c.op : (load.f ? load.f.op : null));
      if (!pick || !pick.count) { load.main = null; setSt('stMain', '이 폴더에서 가공 프로그램을 찾지 못했습니다', 'bad'); loadMsg('OP40 은 .nc 파일(OP40A-2 등), OP50·OP60 은 .SPF 파일이 있는 호기 폴더(050A-1, 060A-1)를 고르세요.', 'bad'); $('btnLoadRun').disabled = true; return; }
      // 다른 공정의 메인을 고르면 이전 공정의 좌표계·개별 형상은 비운다(공정이 섞이지 않게). 같은 공정이면 그대로 둔다.
      if (load.main && load.main.op !== pick.op) { load.c = null; load.f = null; setSt('stC', '파일을 고르세요'); setSt('stF', '파일을 고르세요'); }
      load.main = pick;
      // 폴더 안에 O7513·O7013 이 있으면 비어 있는 칸에만 채운다(직접 고른 파일이 우선)
      ['c', 'f'].forEach(function (k) { if (!load[k] && pick[k]) load[k] = describeCorr(pick[k].name, pick[k].text); });
      refreshLoad();
    }).catch(function (e) { loadMsg(e.message, 'bad'); });
  }
  function describeCorr(name, text) {
    var S = K.source, sn = S.snOf(text);
    return { name: name, text: text, kind: S.detectKind(text), ctl: S.detectController(text), op: S.detectOp(text), sn: sn, model: S.detectModel(text) };
  }
  function onCorr(slot, file) {
    if (!file) return;
    readText(file).then(function (t) { load[slot] = describeCorr(file.name, t); refreshLoad(); }).catch(function (e) { loadMsg(e.message, 'bad'); });
  }
  function runLoaded() {
    var S = K.source, m = load.main; if (!m || !load.c || !load.f) return;
    var mf = S.mainFor(m.op, S.detectModel(load.c.text) || 13, m.programs);
    var p = S.buildPayload({ op: m.op, folder: m.folder, programs: m.programs, c: { name: load.c.name, text: load.c.text }, f: { name: load.f.name, text: load.f.text } });
    if (!mf.ok) p.settings.main = S.controllerOf(m.op) === 'fanuc' ? 0 : '';
    closeLoad(); applyPayload(p);
    toast('불러왔습니다: OP' + m.op + ' ' + m.folder);
  }

  /* ---------- 설정: 라인 · 공정 · 메인 프로그램 · 좌표계 · 개별 형상 · 공구 · 모델 ----------
   * 설정은 이 PC 의 브라우저 저장소(localStorage)에 저장한다. K-align 이 시뮬레이션 화면을 열 때마다 새 이름의 파일을 만들지만
   * 같은 file:// 저장소를 쓰므로 다시 열어도 남아 있다(브라우저 사이트 데이터를 지우면 사라진다 → 내보내기/가져오기로 백업). */
  var LS_KEY = 'ksim.settings.v1';
  var KIND_NAME = { lines: '라인', processes: '공정', mains: '메인 프로그램', coords: '좌표계', features: '개별 형상', tools: '공구', models: '모델' };
  var setUi = { tab: 'lines', draft: {} };
  function lsGet() { try { return JSON.parse(localStorage.getItem(LS_KEY) || 'null'); } catch (e) { return null; } }
  function lsSet(v) { try { localStorage.setItem(LS_KEY, JSON.stringify(v)); return true; } catch (e) { return false; } }
  function loadSettings() {
    var S = K.settings;
    state.set = S.merge(window.KSIM_SETTINGS || null, lsGet());
    applySettings();
  }
  /* 설정 → 시뮬레이션 엔진(공정 목록, 공구 자료, 헤드 모델) */
  function applySettings() {
    var S = K.settings, st = state.set;
    st.processes.forEach(function (p) { K.registerProcess({ no: p.no, controller: p.controller, axis: p.axis }); });
    K.source.setProcesses(S.processList(st));
    state.toolData = S.toolDataFrom(st, window.KSIM_TOOLS || null);
  }
  function saveSettings(msg) {
    var ok = lsSet(K.settings.toStored(state.set));
    applySettings();
    setMsg(ok ? (msg || '저장했습니다.') : '브라우저 저장소에 저장하지 못했습니다(이 창에서만 유지됩니다). 내보내기로 파일에 백업하세요.', ok ? '' : 'warn');
  }
  function setMsg(t, cls) { var el = $('setMsg'); el.textContent = t || ''; el.className = 'lmsg' + (cls ? ' ' + cls : ''); }
  function procName(id) { var p = state.set.processes.filter(function (x) { return x.id === id; })[0]; return p ? p.name : id; }
  function procOptions(sel) { return state.set.processes.map(function (p) { return '<option value="' + esc(p.id) + '"' + (p.id === sel ? ' selected' : '') + '>' + esc(p.name) + '</option>'; }).join(''); }
  function lineOptions(sel) { return state.set.lines.map(function (l) { return '<option value="' + esc(l.id) + '"' + (l.id === sel ? ' selected' : '') + '>' + esc(l.name) + '</option>'; }).join(''); }
  function openSettings(tab) { if (tab) setUi.tab = tab; $('setDlg').hidden = false; renderSettings(); $('btnSetClose').focus(); }
  function closeSettings() { $('setDlg').hidden = true; }
  function renderSettings() {
    var S = K.settings, tabs = $('setTabs'); tabs.innerHTML = '';
    S.KINDS.forEach(function (k) {
      var n = state.set[k].filter(function (x) { return !x.builtin; }).length;
      var b = document.createElement('button'); b.className = 'tab' + (setUi.tab === k ? ' on' : ''); b.setAttribute('role', 'tab'); b.setAttribute('aria-selected', setUi.tab === k);
      b.innerHTML = esc(KIND_NAME[k]) + (n ? ' <span class="pill">' + n + '</span>' : ''); b.onclick = function () { setUi.tab = k; setMsg(''); renderSettings(); };
      tabs.appendChild(b);
    });
    var d = S.describe(state.set); $('setInfo').textContent = '추가한 항목: 라인 ' + (d.lines - 1) + ' · 공정 ' + (d.processes - 3) + ' · 메인 ' + d.mains + ' · 좌표계 ' + d.coords + ' · 개별 형상 ' + d.features + ' · 공구 ' + d.tools + ' · 모델 ' + d.models;
    var host = $('setBody'), k = setUi.tab, st = state.set, h = [];
    var list = st[k];
    function tr(cells, id, builtin) { return '<tr>' + cells.map(function (c) { return '<td>' + c + '</td>'; }).join('') + '<td>' + (builtin ? '<span class="bi">내장</span>' : '<button class="btn" data-del="' + esc(id) + '">삭제</button>') + '</td></tr>'; }
    if (k === 'lines') {
      h.push('<div class="hint">라인은 공정을 묶는 이름입니다. 내장: 화성 세타3 GDI 헤드. 다른 기종·공장의 라인을 추가해 그 아래에 공정을 둘 수 있습니다.</div>');
      h.push('<div class="frm"><label class="grow">라인 이름<input id="f_name" placeholder="예) 광명 카파 블록"></label><button class="btn pri" id="f_add">라인 추가</button></div>');
      h.push('<table><tr><th>라인</th><th>공정 수</th><th></th></tr>' + list.map(function (l) { return tr([esc(l.name), st.processes.filter(function (p) { return p.line === l.id; }).length], l.id, l.builtin); }).join('') + '</table>');
    } else if (k === 'processes') {
      h.push('<div class="hint">공정은 제어기(Fanuc 은 .nc, Siemens 는 .SPF)와 회전축(B 로터리 / A 틸팅)으로 정해집니다. 내장 OP40·OP50·OP60 은 좌표 변환·헤드 위치가 맞춰져 있습니다. 추가한 공정은 경로와 공구는 그리지만 <b>헤드(Creo)는 위치를 맞춘 적이 없어 그리지 않습니다</b>(모델 탭에서 메시를 넣어도 각도별 변환이 필요합니다).</div>');
      h.push('<div class="frm"><label>공정 번호<input id="f_no" size="4" placeholder="70"></label><label>이름<input id="f_name" class="grow" placeholder="OP70 …"></label><label>라인<select id="f_line">' + lineOptions() + '</select></label><label>제어기<select id="f_ctl"><option value="siemens">Siemens (.SPF)</option><option value="fanuc">Fanuc (.nc)</option></select></label><label>회전축<select id="f_axis"><option value="A">A 틸팅</option><option value="B">B 로터리</option></select></label><button class="btn pri" id="f_add">공정 추가</button></div>');
      h.push('<table><tr><th>공정</th><th>라인</th><th>제어기</th><th>축</th><th></th></tr>' + list.map(function (p) { var ln = st.lines.filter(function (l) { return l.id === p.line; })[0]; return tr([esc(p.name), esc(ln ? ln.name : p.line), p.controller === 'fanuc' ? 'Fanuc' : 'Siemens', p.axis, ''].slice(0, 4), p.id, p.builtin); }).join('') + '</table>');
    } else if (k === 'mains') {
      h.push('<div class="hint">호기 폴더 1개를 저장해 두면, 불러오기 창에서 폴더를 다시 고르지 않고 목록에서 쓸 수 있습니다. 용량이 크므로 필요한 호기만 저장하세요(브라우저 저장소 약 5MB).</div>');
      h.push('<div class="frm"><label>공정<select id="f_proc">' + procOptions(setUi.draft.proc) + '</select></label><button class="btn" id="f_pick">호기 폴더 고르기…</button><span class="lst" id="f_st">' + esc(setUi.draft.mainText || '') + '</span><button class="btn pri" id="f_add"' + (setUi.draft.main ? '' : ' disabled') + '>추가</button></div>');
      h.push('<table><tr><th>공정</th><th>호기 폴더</th><th>프로그램</th><th>크기</th><th></th></tr>' + list.map(function (m) { var n = Object.keys(m.programs).length, sz = Object.keys(m.programs).reduce(function (a, x) { return a + m.programs[x].length; }, 0); return tr([esc(procName(m.proc)), esc(m.folder), n + '개', Math.round(sz / 1024) + ' KB'], m.id, m.builtin); }).join('') + '</table>');
    } else if (k === 'coords' || k === 'features') {
      var lbl = k === 'coords' ? 'O7513 좌표계' : 'O7013 개별 형상';
      h.push('<div class="hint">공정마다 ' + lbl + ' 파일 1개를 저장해 둡니다. 불러오기 창에서 비워 두면 이 파일이 자동으로 들어갑니다.</div>');
      h.push('<div class="frm"><label>공정<select id="f_proc">' + procOptions(setUi.draft.proc) + '</select></label><button class="btn" id="f_pick">' + lbl + ' 파일 고르기…</button><span class="lst" id="f_st">' + esc(setUi.draft.fileText || '') + '</span><button class="btn pri" id="f_add"' + (setUi.draft.file ? '' : ' disabled') + '>추가</button></div>');
      h.push('<table><tr><th>공정</th><th>파일</th><th>줄 수</th><th></th></tr>' + list.map(function (f) { return tr([esc(procName(f.proc)), esc(f.name), String(f.text).split(/\r?\n/).length], f.id, f.builtin); }).join('') + '</table>');
    } else if (k === 'tools') {
      h.push('<div class="hint">공구 3D 윤곽을 추가합니다. 윤곽은 <b>[[z, 반지름], …]</b> 형식(팁 z=0 에서 홀더 쪽으로, mm)이고, 공구 번호는 NC 의 T 번호(T07)입니다. 같은 공정·번호가 내장에 있으면 추가한 것이 우선합니다.</div>');
      h.push('<div class="frm"><label>공정<select id="f_proc">' + procOptions(setUi.draft.proc) + '</select></label><label>공구 번호<input id="f_key" size="5" placeholder="T07"></label><label>이름<input id="f_name" placeholder="GROOVE D5"></label><label>NC 길이(mm)<input id="f_len" size="6" placeholder="120"></label></div>');
      h.push('<div class="frm"><label class="grow">윤곽 [[z, r], …]<input id="f_prof" placeholder="[[0,2.5],[10,2.5],[12,10],[80,10]]"></label><button class="btn pri" id="f_add">공구 추가</button></div>');
      h.push('<table><tr><th>공정</th><th>공구</th><th>이름</th><th>점 수</th><th></th></tr>' + list.map(function (t) { return tr([esc(procName(t.proc)), esc(t.key), esc(t.info.list_name || t.name || ''), t.info.profile.length], t.id, t.builtin); }).join('') + '</table>');
      var bt = (window.KSIM_TOOLS && window.KSIM_TOOLS.tools) || {}; h.push('<div class="hint">내장 공구 3D: ' + Object.keys(bt).map(function (k2) { return k2 + ' ' + Object.keys(bt[k2]).length + '종'; }).join(' · ') + '</div>');
    } else if (k === 'models') {
      h.push('<div class="hint">부품(헤드) 3D 메시를 공정에 연결합니다. 내장: Creo 가공 후 헤드(OP40·OP50·OP60 공용). 추가하는 파일은 K-align 의 make_sim_data.py 가 만드는 <b>head_mesh.json</b> 형식입니다. 추가한 메시는 해당 공정의 3D 화면에서 내장 헤드 대신 그려지며, 각도별 위치는 내장 공정만 맞춰져 있습니다.</div>');
      h.push('<div class="frm"><label>공정<select id="f_proc">' + procOptions(setUi.draft.proc) + '</select></label><button class="btn" id="f_pick">head_mesh.json 고르기…</button><span class="lst" id="f_st">' + esc(setUi.draft.fileText || '') + '</span><button class="btn pri" id="f_add"' + (setUi.draft.file ? '' : ' disabled') + '>추가</button></div>');
      h.push('<table><tr><th>공정</th><th>이름</th><th>정점</th><th></th></tr>' + (window.KSIM_HEAD ? '<tr><td>OP40 · OP50 · OP60</td><td>Creo 가공 후 헤드</td><td>' + (window.KSIM_HEAD.nv || '') + '</td><td><span class="bi">내장</span></td></tr>' : '') + list.map(function (m) { return tr([esc(procName(m.proc)), esc(m.name), m.mesh.nv || ''], m.id, m.builtin); }).join('') + '</table>');
    }
    host.innerHTML = h.join('');
    wireSettings();
  }
  function wireSettings() {
    var k = setUi.tab, S = K.settings, add = $('f_add'), pick = $('f_pick');
    var v = function (id) { var e = $(id); return e ? e.value.trim() : ''; };
    $('setBody').querySelectorAll('[data-del]').forEach(function (b) {
      b.onclick = function () { var res = S.remove(state.set, k, b.getAttribute('data-del')); if (!res.ok) { setMsg(res.error, 'bad'); return; } state.set = res.settings; saveSettings('삭제했습니다.'); renderSettings(); };
    });
    var pr = $('f_proc'); if (pr) pr.onchange = function () { setUi.draft.proc = pr.value; };
    if (pr && !setUi.draft.proc) setUi.draft.proc = pr.value;
    if (pick) pick.onclick = function () { (k === 'mains' ? $('setDirIn') : $('setFileIn')).click(); };
    if (!add) return;
    add.onclick = function () {
      var item, proc = setUi.draft.proc || v('f_proc');
      if (k === 'lines') item = { name: v('f_name') };
      else if (k === 'processes') item = { no: v('f_no'), name: v('f_name') || ('OP' + v('f_no')), line: v('f_line'), controller: v('f_ctl'), axis: v('f_axis') };
      else if (k === 'mains') item = setUi.draft.main && { proc: proc, folder: setUi.draft.main.folder, programs: setUi.draft.main.programs };
      else if (k === 'coords' || k === 'features') item = setUi.draft.file && { proc: proc, name: setUi.draft.file.name, text: setUi.draft.file.text };
      else if (k === 'tools') {
        var prof; try { prof = JSON.parse(v('f_prof')); } catch (e) { setMsg('윤곽을 읽지 못했습니다: [[z, r], …] 형식의 JSON 이어야 합니다.', 'bad'); return; }
        var len = parseFloat(v('f_len')); item = { proc: proc, key: v('f_key').toUpperCase(), name: v('f_name'), info: { tool_code: v('f_key').toUpperCase(), tool_type: v('f_name'), list_name: v('f_name'), nc_tl_mm: isFinite(len) ? String(len) : '', list_len_mm: isFinite(len) ? len : undefined, sim_ready: '예', status: '사용자 추가', note: '', profile: prof } };
      }
      else if (k === 'models') item = setUi.draft.file && { proc: proc, name: setUi.draft.file.name, mesh: setUi.draft.file.mesh };
      if (!item) { setMsg('먼저 파일을 고르세요.', 'bad'); return; }
      var res = S.upsert(state.set, k, item);
      if (!res.ok) { setMsg(res.error, 'bad'); return; }
      state.set = res.settings; setUi.draft = { proc: setUi.draft.proc }; saveSettings(KIND_NAME[k] + ' 항목을 추가했습니다.'); renderSettings();
    };
  }
  /* 설정 창의 파일 입력: 메인(폴더) / 좌표계·개별 형상 / 모델(JSON) */
  function onSetDir(files) {
    var all = Array.prototype.slice.call(files || []); if (!all.length) return; setMsg('폴더를 읽는 중…');
    Promise.all(all.map(function (f) { return readText(f).then(function (t) { return { path: f.webkitRelativePath || f.name, name: f.name, size: f.size, text: t }; }); })).then(function (list) {
      var proc = $('f_proc') ? $('f_proc').value : setUi.draft.proc, p = state.set.processes.filter(function (x) { return x.id === proc; })[0];
      var pick = K.source.pickFolder(list, p ? p.no : null);
      if (!pick || !pick.count) { setMsg('이 폴더에서 가공 프로그램을 찾지 못했습니다.', 'bad'); return; }
      if (p && pick.op !== p.no) { setMsg('이 폴더는 OP' + pick.op + ' 입니다. 공정을 OP' + pick.op + ' 로 바꾸거나 맞는 폴더를 고르세요.', 'bad'); return; }
      setUi.draft.main = pick; setUi.draft.mainText = pick.folder + '  (프로그램 ' + pick.count + '개)'; setMsg(''); renderSettings();
    }).catch(function (e) { setMsg(e.message, 'bad'); });
  }
  function onSetFile(file) {
    if (!file) return; var k = setUi.tab;
    if (k === 'models') {
      readText(file).then(function (t) { var m; try { m = JSON.parse(t); } catch (e) { setMsg('JSON 을 읽지 못했습니다.', 'bad'); return; } setUi.draft.file = { name: file.name, mesh: m }; setUi.draft.fileText = file.name + (m.nv ? '  (정점 ' + m.nv + ')' : ''); setMsg(''); renderSettings(); });
      return;
    }
    readText(file).then(function (t) {
      var want = k === 'coords' ? '7513' : '7013', got = K.source.detectKind(t);
      if (got !== want) { setMsg(file.name + ' 은 ' + (want === '7513' ? 'O7513(좌표계)' : 'O7013(개별 형상)') + ' 파일이 아닙니다.', 'bad'); return; }
      setUi.draft.file = { name: file.name, text: t }; setUi.draft.fileText = file.name; setMsg(''); renderSettings();
    }).catch(function (e) { setMsg(e.message, 'bad'); });
  }
  function exportSettings() {
    var json = JSON.stringify(K.settings.toStored(state.set));
    var a = document.createElement('a'); a.href = 'data:application/json;charset=utf-8,' + encodeURIComponent(json); a.download = 'ksim_settings.json'; a.click();
    setMsg('내보냈습니다(ksim_settings.json). 브라우저 다운로드 폴더를 확인하세요.');
  }
  function importSettings(file) {
    if (!file) return;
    readText(file).then(function (t) {
      var o; try { o = JSON.parse(t); } catch (e) { setMsg('JSON 을 읽지 못했습니다.', 'bad'); return; }
      var before = K.settings.describe(state.set); state.set = K.settings.merge(K.settings.toStored(state.set), o); var after = K.settings.describe(state.set);
      saveSettings('가져왔습니다. 추가된 항목 ' + ((after.mains + after.coords + after.features + after.tools + after.models + after.processes + after.lines) - (before.mains + before.coords + before.features + before.tools + before.models + before.processes + before.lines)) + '개'); renderSettings();
    });
  }

  /* 보고서(요약 HTML 저장) */
  function exportReport() {
    var r = state.res; if (!r) return; var c = counts();
    var h = ['<!doctype html><meta charset="utf-8"><title>시뮬레이션 검증 결과</title><style>body{font:14px system-ui;margin:24px;color:#1b2430}table{border-collapse:collapse}td,th{border:1px solid #c9d1d9;padding:4px 8px;text-align:left}.alarm{color:#b3261e;font-weight:600}.warn{color:#8a5a00}</style>'];
    h.push('<h2>NC 시뮬레이션 검증 결과</h2><p>' + esc($('metaTitle').textContent + ' ' + $('metaSub').textContent) + '</p>');
    h.push('<p>이상 ' + c.alarm + ' · 주의 ' + c.warn + ' · 참고 ' + c.info + ' / 최대 위치 변화 ' + (Math.round(r.maxDelta * 1000) / 1000) + ' mm</p><h3>이상 내용</h3><table><tr><th>구분</th><th>위치</th><th>내용</th></tr>');
    r.issues.forEach(function (i) { h.push('<tr class="' + i.sev + '"><td>' + ({ alarm: '이상', warn: '주의', info: '참고' })[i.sev] + '</td><td>' + esc(i.where) + '</td><td>' + esc(i.msg) + '</td></tr>'); });
    h.push('</table><h3>보정 변경 줄</h3><table><tr><th>줄</th><th>대상</th><th>ΔX</th><th>ΔY</th><th>ΔZ</th></tr>');
    r.coord.items.concat(r.feat.items).filter(function (i) { return i.changed; }).forEach(function (i) { h.push('<tr><td>' + (i.kind === 'C' ? '7513' : '7013') + ' L' + (i.aLine || i.bLine) + '</td><td>W' + i.w + (i.h !== null ? ' H' + i.h : '') + ' ' + esc(i.name) + '</td><td>' + f3(i.d.x) + '</td><td>' + f3(i.d.y) + '</td><td>' + (i.kind === 'F' ? '-' : f3(i.d.z)) + '</td></tr>'); });
    h.push('</table>');
    var a = document.createElement('a'); a.href = 'data:text/html;charset=utf-8,' + encodeURIComponent(h.join('')); a.download = 'simulation_report.html'; a.click();
  }

  document.addEventListener('DOMContentLoaded', boot);
})();
