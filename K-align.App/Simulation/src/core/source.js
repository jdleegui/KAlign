/* 시뮬레이션 입력 만들기(화면과 무관한 순수 함수).
 * "NC 파일 불러오기" 창에서 메인 프로그램·좌표계(O7513)·개별형상(O7013)을 따로 불러오면, 이 파일의 함수로
 * 공정(OP40/50/60)·제어기·메인 프로그램·호기를 알아내고 하나의 입력(payload)으로 묶는다.
 * 보정 전/후 비교가 아니라 "가공 시뮬레이션" 용도이므로 보정 전 = 보정 후 = 불러온 NC 로 둔다(meta.standalone). */
(function (root) {
  'use strict';
  var KSim = root.KSim = root.KSim || {};
  var KIND = { 11: 'MPI', 12: 'GDI', 13: 'TGDI', 14: 'THEV' };
  /* 메인에서 호출되지 않는 시험·측정·원본 사본, 설비 점검용(QC_), 다른 기종 메인(THETA1/2)은 읽지 않는다(앱의 SimulationPayload.ReadPrograms 와 같은 규칙) */
  var SKIP_SIE = /^(QC_|OP\d\d_THETA[12]|.*(_MES|_ORI|_OR|_TEST|_MA|\d{6})\.|.*__1\.|O_7513|O_7013)/i;

  /* 공정 번호 → 제어기. 설정에서 공정을 추가하면 setProcesses 로 바뀐다(기본: OP40 = Fanuc, 그 외 = Siemens). */
  var PROC = { '40': 'fanuc', '50': 'siemens', '60': 'siemens' };
  function setProcesses(list) { PROC = {}; (list || []).forEach(function (p) { PROC[String(p.no)] = p.controller === 'fanuc' ? 'fanuc' : 'siemens'; }); }
  function controllerOf(op) { return PROC[String(op)] || (String(op) === '40' ? 'fanuc' : 'siemens'); }

  /* 파일 내용으로 제어기 판별: Siemens = PROC O_7513, Fanuc = O7513( */
  function detectController(text) {
    var head = String(text || '').split(/\r?\n/).slice(0, 12).join('\n');
    if (/PROC\s+O_7[05]13/i.test(head)) return 'siemens';
    if (/^\s*O0*7[05]13\b/m.test(head)) return 'fanuc';
    return null;
  }
  /* 7513(좌표계) 인지 7013(개별 형상) 인지: 처음 나오는 번호 */
  function detectKind(text) {
    var m = /7([05])13/.exec(String(text || '').split(/\r?\n/).slice(0, 10).join('\n'));
    return m ? (m[1] === '5' ? '7513' : '7013') : null;
  }
  function detectModel(text) {
    var m = /MODEL\s+(\d+)/i.exec(String(text || '').split(/\r?\n/).slice(0, 14).join('\n'));
    return m ? parseInt(m[1], 10) : null;
  }
  function snOf(text) {
    var m = /\(SN=([A-Z0-9]+)\)/i.exec(String(text || '').split(/\r?\n/).slice(0, 12).join('\n'));
    return m ? m[1] : '';
  }
  /* 시리얼 HTH2005002M13D20261022WC0003 → 공정 50, 호기 2 */
  function snInfo(sn) {
    var m = /^HTH20(\d{3})(\d{2})M(\d{2})/i.exec(sn || '');
    return m ? { op: String(parseInt(m[1], 10)), unit: parseInt(m[2], 10), model: parseInt(m[3], 10) } : null;
  }
  /* 공정 번호: 시리얼 → 머리글의 OP40/OP50/OP60 순서로 찾는다 */
  function detectOp(text) {
    var si = snInfo(snOf(text));
    if (si && PROC[si.op]) return si.op;
    var m = /\bOP(\d\d)\b/i.exec(String(text || '').split(/\r?\n/).slice(0, 16).join('\n'));
    return m && PROC[m[1]] ? m[1] : null;
  }
  /* NC 폴더 이름: OP40A-2 / 050A-1 → 공정 40/50, 호기 2/1 */
  function folderInfo(name) {
    var n = String(name || '').replace(/^.*[\\/]/, '');
    var m = /^(?:OP)?0?(\d{2})([A-Za-z])-?(\d+)$/i.exec(n);
    return m ? { op: m[1], col: m[2].toUpperCase(), unit: parseInt(m[3], 10) } : null;
  }
  function isProgramFile(name, controller, size) {
    if (controller === 'siemens') return /\.(SPF|MPF)$/i.test(name) && !SKIP_SIE.test(name);
    return /\.nc$/i.test(name) && !/^(7513|7013)\.nc$/i.test(name) && size !== 0;
  }
  function isCorrName(name, kind) { return new RegExp('^(O_?)?' + kind + '\\.(nc|spf|mpf|txt)$', 'i').test(String(name || '')); }

  /* 폴더에서 읽은 파일 목록 [{path,name,size,text}] → 가장 프로그램이 많은 폴더 1개의 {folder, op, programs, c, f}.
   * 상위 폴더(HTH20_OP50)를 골라도 그 안의 호기 폴더(050A-1)를 찾아 쓴다. */
  function pickFolder(files, hintOp) {
    var groups = {}, order = [];
    files.forEach(function (f) {
      var p = String(f.path || f.name).replace(/\\/g, '/'), i = p.lastIndexOf('/'), dir = i >= 0 ? p.slice(0, i) : '';
      if (!groups[dir]) { groups[dir] = []; order.push(dir); }
      groups[dir].push(f);
    });
    var best = null, bestN = -1;
    order.forEach(function (dir) {
      var fi = folderInfo(dir.split('/').pop()), op = fi ? fi.op : null;
      var ctl = op ? controllerOf(op) : (hintOp ? controllerOf(hintOp) : null);
      var n = groups[dir].filter(function (f) { return isProgramFile(f.name, ctl || 'siemens', f.size) || (!ctl && isProgramFile(f.name, 'fanuc', f.size)); }).length;
      if (n > bestN) { bestN = n; best = dir; }
    });
    if (best === null || bestN <= 0) return null;
    var list = groups[best], fi2 = folderInfo(best.split('/').pop()), op2 = fi2 ? fi2.op : null;
    if (!op2) { var mm = /OP(\d\d)_THETA/i.exec(list.map(function (f) { return f.name; }).join(' ')); op2 = mm && PROC[mm[1]] ? mm[1] : (hintOp || null); }
    if (!op2) return null;
    var ctl2 = controllerOf(op2), programs = {}, c = null, f7 = null;
    list.forEach(function (f) {
      if (isCorrName(f.name, '7513')) c = { name: f.name, text: f.text };
      else if (isCorrName(f.name, '7013')) f7 = { name: f.name, text: f.text };
      else if (isProgramFile(f.name, ctl2, f.size)) programs[f.name] = f.text;
    });
    return { folder: best.split('/').pop(), op: op2, programs: programs, c: c, f: f7, count: Object.keys(programs).length };
  }

  /* Fanuc 프로그램 번호가 있는 파일 / Siemens 메인 파일 이름 */
  function mainOfFile(controller, name, text) {
    if (controller === 'fanuc') { var m = /^\s*O0*(\d+)/m.exec(String(text || '')); return m ? parseInt(m[1], 10) : null; }
    return String(name || '').replace(/\.[A-Za-z]+$/, '').toUpperCase();
  }
  /* 모델 번호(13=TGDI 등)에 맞는 메인 프로그램. ok=false 면 폴더에 그 메인이 없다. */
  function mainFor(op, model, programs) {
    var ctl = controllerOf(op), mdl = model || 13;
    if (ctl === 'fanuc') {
      var re = new RegExp('^\\s*O0*' + mdl + '\\b', 'm'), name = '';
      Object.keys(programs).forEach(function (n) { if (!name && re.test(String(programs[n]).slice(0, 400))) name = n; });
      return { main: mdl, name: name, ok: !!name };
    }
    var key = 'OP' + op + '_THETA3_' + (KIND[mdl] || 'TGDI'), have = '';
    Object.keys(programs).forEach(function (n) { if (n.toUpperCase() === key + '.SPF') have = n; });
    if (!have) {   // 표준 이름이 없으면 그 공정의 메인 후보가 하나뿐일 때만 그것을 쓴다
      var cand = Object.keys(programs).filter(function (n) { return new RegExp('^OP' + op + '_.*\\.SPF$', 'i').test(n); });
      if (cand.length === 1) return { main: cand[0].replace(/\.SPF$/i, '').toUpperCase(), name: cand[0], ok: true };
    }
    return { main: key, name: have, ok: !!have };
  }

  /* 입력 묶기. src = { op, folder, programs, c:{name,text}, f:{name,text}, mainOverride, mainName } */
  function buildPayload(src) {
    var op = String(src.op), ctl = controllerOf(op);
    var model = detectModel(src.c.text) || detectModel(src.f.text) || 13;
    var m = src.mainOverride !== undefined && src.mainOverride !== null ? { main: src.mainOverride, name: src.mainName || '', ok: true } : mainFor(op, model, src.programs);
    var sn = snOf(src.c.text) || snOf(src.f.text);
    return {
      meta: { title: '가공 시뮬레이션 OP' + op, op: 'OP' + op, unit: '', serial: sn, ncFolder: src.folder || '', filledFiles: '', standalone: true,
              cName: src.c.name, fName: src.f.name, mainName: m.name, mainMissing: !m.ok, model: model },
      settings: { controller: ctl, op: op, main: m.main },
      programs: src.programs,
      before: { c: src.c.text, f: src.f.text },
      after: { c: src.c.text, f: src.f.text }
    };
  }

  /* 호기 비교: 보정 NC 시리얼의 호기 ↔ 실행하는 NC 폴더의 호기. 3D 화면의 알람이 아니라 메인 프로그램 이름 옆 표시용이다. */
  function unitNote(meta) {
    meta = meta || {};
    var si = snInfo(meta.serial), fi = folderInfo(meta.ncFolder);
    var snUnit = si ? si.unit : null, folderUnit = fi ? fi.unit : null;
    var diff = snUnit !== null && folderUnit !== null && snUnit !== folderUnit;
    var fill = meta.filledFiles ? meta.ncFolder + ' 폴더에 없는 프로그램(' + meta.filledFiles + ')은 같은 공정의 다른 호기 폴더에서 가져와 실행합니다.' : '';
    var label = fi ? folderUnit + '호기' : '';
    var text = diff ? '보정 NC 시리얼은 ' + snUnit + '호기, 실행하는 NC 폴더(' + meta.ncFolder + ')는 ' + folderUnit + '호기입니다. 시뮬레이션은 ' + meta.ncFolder + ' 의 메인·검사 프로그램으로 NC 를 실행합니다.' : '';
    return { folder: meta.ncFolder || '', folderUnit: folderUnit, snUnit: snUnit, diff: diff, label: label, text: text, fill: fill };
  }

  KSim.source = {
    controllerOf: controllerOf, setProcesses: setProcesses, detectController: detectController, detectKind: detectKind, detectModel: detectModel, detectOp: detectOp,
    snOf: snOf, snInfo: snInfo, folderInfo: folderInfo, isProgramFile: isProgramFile, isCorrName: isCorrName, pickFolder: pickFolder,
    mainOfFile: mainOfFile, mainFor: mainFor, buildPayload: buildPayload, unitNote: unitNote
  };
})(typeof window !== 'undefined' ? window : globalThis);
