/* 시뮬레이션 설정: 라인 → 공정 → (메인 프로그램, 좌표계, 개별 형상) + 공구 + 모델.
 * 화면과 무관한 순수 함수라 Node 에서 시험한다. 저장·불러오기(localStorage, 앱이 넣어 주는 파일)는 app.js 가 맡는다.
 *
 * 설정 항목 6가지(향후 확장 단위):
 *   lines      라인          예) 화성 세타3 GDI 헤드
 *   processes  공정          예) OP40 / OP50 / OP60  (제어기 Fanuc·Siemens, 회전축 B·A, 소속 라인)
 *   mains      메인 프로그램  공정 + 호기 폴더 이름 + 프로그램 파일들(최근 올린 것)
 *   coords     좌표계        공정별 O7513 파일
 *   features   개별 형상      공정별 O7013 파일
 *   tools      공구          공정별 공구 3D 윤곽(profile)과 이름·길이
 *   models     모델          공정별 부품(헤드) 3D 메시
 * 내장 자료(OP40·OP50·OP60, 공구 3D, Creo 헤드)는 builtin:true 로 늘 들어 있고 지울 수 없다. 사용자가 추가한 항목만 저장한다. */
(function (root) {
  'use strict';
  var KSim = root.KSim = root.KSim || {};
  var VERSION = 1;
  var KINDS = ['lines', 'processes', 'mains', 'coords', 'features', 'tools', 'models'];

  /* 내장 기본값 */
  function builtin() {
    return {
      version: VERSION,
      lines: [{ id: 'theta3', name: '화성 세타3 GDI 헤드', builtin: true }],
      processes: [
        { id: 'OP40', no: '40', name: 'OP40 B축 로터리 테이블', line: 'theta3', controller: 'fanuc', axis: 'B', builtin: true },
        { id: 'OP50', no: '50', name: 'OP50 A축 틸팅 테이블', line: 'theta3', controller: 'siemens', axis: 'A', builtin: true },
        { id: 'OP60', no: '60', name: 'OP60 A축 틸팅 테이블', line: 'theta3', controller: 'siemens', axis: 'A', builtin: true }
      ],
      mains: [], coords: [], features: [], tools: [], models: []
    };
  }

  function clone(o) { return JSON.parse(JSON.stringify(o)); }
  function str(v) { return v === undefined || v === null ? '' : String(v); }
  function slug(s) { return str(s).trim().replace(/[^0-9A-Za-z가-힣._-]+/g, '_').replace(/^_+|_+$/g, ''); }

  /* 항목 종류별 검증. 문제가 있으면 한국어 사유를 돌려주고(null = 정상), 저장하지 않는다. */
  function validate(kind, item, st) {
    st = st || builtin();
    if (KINDS.indexOf(kind) < 0) return '알 수 없는 설정 종류: ' + kind;
    if (!item || typeof item !== 'object') return '내용이 비어 있습니다.';
    var procIds = st.processes.map(function (p) { return p.id; });
    if (kind === 'lines') { if (!str(item.name).trim()) return '라인 이름을 입력하세요.'; return null; }
    if (kind === 'processes') {
      if (!/^\d{2}$/.test(str(item.no))) return '공정 번호는 두 자리 숫자입니다(예: 70).';
      if (item.controller !== 'fanuc' && item.controller !== 'siemens') return '제어기를 고르세요(Fanuc 또는 Siemens).';
      if (item.axis !== 'A' && item.axis !== 'B') return '회전축을 고르세요(A 또는 B).';
      if (!st.lines.some(function (l) { return l.id === item.line; })) return '소속 라인을 고르세요.';
      var dup = st.processes.filter(function (p) { return p.no === str(item.no) && p.id !== item.id; })[0];
      if (dup) return '공정 ' + item.no + ' 은(는) 이미 있습니다(' + dup.name + ').';
      return null;
    }
    if (kind === 'tools' || kind === 'models' || kind === 'mains' || kind === 'coords' || kind === 'features') {
      if (procIds.indexOf(item.proc) < 0) return '공정을 고르세요.';
    }
    if (kind === 'mains') {
      if (!str(item.folder).trim()) return '호기 폴더 이름이 없습니다.';
      if (!item.programs || !Object.keys(item.programs).length) return '프로그램 파일이 없습니다.';
      return null;
    }
    if (kind === 'coords' || kind === 'features') {
      if (!str(item.name).trim() || !str(item.text).trim()) return '파일 내용이 비어 있습니다.';
      var want = kind === 'coords' ? '7513' : '7013', head = str(item.text).split(/\r?\n/).slice(0, 10).join('\n');
      if (head.indexOf(want) < 0) return (kind === 'coords' ? 'O7513(좌표계)' : 'O7013(개별 형상)') + ' 파일이 아닙니다.';
      return null;
    }
    if (kind === 'tools') {
      if (!/^T\d{2}$/.test(str(item.key))) return '공구 번호는 T07 처럼 T 와 두 자리 숫자입니다.';
      if (!item.info || !Array.isArray(item.info.profile) || item.info.profile.length < 2) return '공구 윤곽(profile)이 필요합니다: [[z, r], …] 두 점 이상.';
      for (var i = 0; i < item.info.profile.length; i++) { var q = item.info.profile[i]; if (!Array.isArray(q) || q.length !== 2 || !isFinite(q[0]) || !isFinite(q[1]) || q[1] < 0) return '공구 윤곽 ' + (i + 1) + '번째 점이 올바르지 않습니다.'; }
      return null;
    }
    if (kind === 'models') {
      if (!item.mesh || !item.mesh.v || !item.mesh.i) return '모델 메시(v, i)가 없습니다. STL 이 아니라 K-align 이 만든 head_mesh.json 형식입니다.';
      return null;
    }
    return null;
  }

  /* 항목 추가(같은 id 가 있으면 바꾼다). 새 설정 객체를 돌려준다(원본은 바꾸지 않는다). { ok, settings, error } */
  function upsert(st, kind, item) {
    var s = clone(st || builtin()), err = validate(kind, item, s);
    if (err) return { ok: false, settings: s, error: err };
    var it = clone(item);
    if (!it.id) it.id = kind === 'processes' ? 'OP' + it.no : kind === 'lines' ? 'line_' + slug(it.name) : kind + '_' + slug((it.proc || '') + '_' + (it.folder || it.name || it.key || '')) + '_' + Date.now().toString(36);
    var list = s[kind], ix = -1;
    list.forEach(function (x, i) { if (x.id === it.id) ix = i; });
    if (ix >= 0 && list[ix].builtin) return { ok: false, settings: s, error: '내장 항목은 바꿀 수 없습니다.' };
    // 공정별로 하나만 두는 종류: 같은 공정의 같은 대상은 새것으로 바꾼다
    if (kind === 'coords' || kind === 'features') s[kind] = list.filter(function (x) { return !(x.proc === it.proc && x.id !== it.id); });
    if (kind === 'mains') s[kind] = list.filter(function (x) { return !(x.proc === it.proc && x.folder === it.folder && x.id !== it.id); });
    if (kind === 'tools') s[kind] = list.filter(function (x) { return !(x.proc === it.proc && x.key === it.key && x.id !== it.id); });
    if (kind === 'models') s[kind] = list.filter(function (x) { return !(x.proc === it.proc && x.id !== it.id); });
    list = s[kind]; ix = -1; list.forEach(function (x, i) { if (x.id === it.id) ix = i; });
    if (ix >= 0) list[ix] = it; else list.push(it);
    return { ok: true, settings: s, error: '', id: it.id };
  }

  /* 항목 지우기. 내장 항목은 지울 수 없다. 공정을 지우면 그 공정에 딸린 항목도 같이 지운다. */
  function remove(st, kind, id) {
    var s = clone(st || builtin()), list = s[kind] || [], it = list.filter(function (x) { return x.id === id; })[0];
    if (!it) return { ok: false, settings: s, error: '항목을 찾지 못했습니다.' };
    if (it.builtin) return { ok: false, settings: s, error: '내장 항목은 지울 수 없습니다.' };
    s[kind] = list.filter(function (x) { return x.id !== id; });
    if (kind === 'processes') ['mains', 'coords', 'features', 'tools', 'models'].forEach(function (k) { s[k] = s[k].filter(function (x) { return x.proc !== id; }); });
    if (kind === 'lines') { if (s.processes.some(function (p) { return p.line === id; })) return { ok: false, settings: clone(st), error: '이 라인에 공정이 있어 지울 수 없습니다. 공정을 먼저 지우세요.' }; }
    return { ok: true, settings: s, error: '' };
  }

  /* 저장용: 내장 항목을 뺀 사용자 항목만. 불러올 때 내장과 합친다. */
  function toStored(st) {
    var o = { version: VERSION };
    KINDS.forEach(function (k) { o[k] = (st[k] || []).filter(function (x) { return !x.builtin; }); });
    return o;
  }
  function fromStored(stored) {
    var b = builtin();
    if (!stored || typeof stored !== 'object') return b;
    KINDS.forEach(function (k) { if (Array.isArray(stored[k])) stored[k].forEach(function (x) { if (x && !x.builtin) { var res = upsert(b, k, x); if (res.ok) b = res.settings; } }); });
    return b;
  }
  /* 앱 설정 파일(KSIM_SETTINGS)과 화면 저장소(localStorage)를 합친다. 같은 id 는 화면 저장소가 이긴다. */
  function merge(base, over) {
    var b = fromStored(base), o = over && typeof over === 'object' ? over : {};
    KINDS.forEach(function (k) { (o[k] || []).forEach(function (x) { if (x && !x.builtin) { var res = upsert(b, k, x); if (res.ok) b = res.settings; } }); });
    return b;
  }

  /* 설정 → 시뮬레이션이 쓰는 값 */
  function processList(st) { return st.processes.map(function (p) { return { no: p.no, controller: p.controller, axis: p.axis, builtin: !!p.builtin }; }); }
  function toolDataFrom(st, base) {
    // 내장 공구 자료(tools_data.json)에 설정의 공구를 덮어쓴다
    var d = base ? clone(base) : { tools: {} }; d.tools = d.tools || {};
    st.tools.forEach(function (t) { var p = st.processes.filter(function (x) { return x.id === t.proc; })[0]; if (!p) return; var k = 'OP' + p.no; d.tools[k] = d.tools[k] || {}; d.tools[k][t.key] = t.info; });
    return d;
  }
  function describe(st) {
    var n = function (k, builtinToo) { return st[k].filter(function (x) { return builtinToo || !x.builtin; }).length; };
    return { lines: st.lines.length, processes: st.processes.length, mains: n('mains'), coords: n('coords'), features: n('features'), tools: n('tools'), models: n('models') };
  }

  KSim.settings = { KINDS: KINDS, builtin: builtin, validate: validate, upsert: upsert, remove: remove, toStored: toStored, fromStored: fromStored, merge: merge, processList: processList, toolDataFrom: toolDataFrom, describe: describe };
})(typeof window !== 'undefined' ? window : globalThis);
