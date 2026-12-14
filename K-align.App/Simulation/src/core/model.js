/* K-align 시뮬레이션: 보정 전/후 비교 모델.
 * 입력(payload)을 받아 보정 전/후 NC 를 각각 실행하고, 같은 실행 지점끼리 짝지어 좌표·상태 차이와 이상 감지 결과를 만든다.
 * DOM 에 의존하지 않는다(Node 에서 시험 가능). */
(function (root) {
  'use strict';
  var KSim = root.KSim = root.KSim || {};

  var SEV = { alarm: 3, warn: 2, info: 1 };

  /* ---------- 좌표 변환 ----------
   * 프로그램 좌표(면 기준, B각 θ) → 부품 좌표(측정 기준 X,Y,Z).  B0: (x,y,z)=(-Zm, Ym, Xm).
   * 테이블 회전은 G10 L2 P2 의 피벗 오프셋(B0 -130/40, B90 -40/-130, B180 130/-40, B270 40/130)으로 방향을 확인했다. */
  function toPart(bDeg, x, y, z) {
    var t = bDeg * Math.PI / 180, c = Math.cos(t), s = Math.sin(t);
    var px = x * c + z * s, pz = -x * s + z * c;
    return { X: pz, Y: y, Z: -px };
  }
  /* Siemens(OP50·OP60) 프로그램 좌표(x,y,z) + 테이블 각도 → 부품 좌표(측정 기준 X,Y,Z).
   * 면(각도)별 대응은 NC 가 계산한 홀 위치를 측정 파일 기준좌표와 대조해 구했다.
   *   OP50: 프로그램 x = -측정 Z, y = ±측정 Y 또는 -측정 X (면에 따라), z(깊이 방향) = 측정 쪽 나머지 축
   *   OP60: A90 면 x = 측정 Y, y = 측정 Z / A270 면 x = -측정 Y, y = 측정 Z  (깊이 z 는 측정 X) */
  /* 형식: 부품 좌표축 = [프로그램 좌표 성분 번호(0=x,1=y,2=z), 부호]. NC 가 계산한 홀 위치와 측정 기준좌표를 대조해 구했다. */
  var SIEMENS_MAP = {
    50: {
      /* 헤드 위·아래 면(홀 축 = 측정 X). 모든 면은 회전(행렬식 +1)이다.
       * A20·A340: 프로그램 x = -측정 Z, y = 측정 Y, z(깊이) = 측정 X
       * A160~A229: 같은 면을 반대쪽에서 가공하므로 y 와 z 의 부호가 반대(측정 X = -z, 측정 Y = -y) */
      20: { X: [2, 1], Y: [1, 1], Z: [0, -1] },   340: { X: [2, 1], Y: [1, 1], Z: [0, -1] },
      160: { X: [2, -1], Y: [1, -1], Z: [0, -1] }, 180: { X: [2, -1], Y: [1, -1], Z: [0, -1] },
      200: { X: [2, -1], Y: [1, -1], Z: [0, -1] }, 229: { X: [2, -1], Y: [1, -1], Z: [0, -1] },
      /* 흡기·배기면(홀 축 = 측정 Y): 측정 X = -y, 측정 Y = z(깊이), 측정 Z = -x */
      242: { X: [1, -1], Y: [2, 1], Z: [0, -1] }, 250: { X: [1, -1], Y: [2, 1], Z: [0, -1] },
      288: { X: [1, -1], Y: [2, 1], Z: [0, -1] }, 270: { X: [1, -1], Y: [2, 1], Z: [0, -1] },
      0: { X: [2, 1], Y: [1, 1], Z: [0, -1] }
    },
    /* OP60 앞·뒤면(홀 축 = 측정 X): A90 측정 X = z, Y = x, Z = y / A270 측정 X = -z, Y = -x, Z = y. 둘 다 회전이다. */
    60: { 90: { X: [2, 1], Y: [0, 1], Z: [1, 1] }, 270: { X: [2, -1], Y: [0, -1], Z: [1, 1] }, 0: { X: [2, 1], Y: [0, 1], Z: [1, 1] } }
  };
  /* [i, s]: 부품 좌표축 i(0=X,1=Y,2=Z) 는 프로그램 좌표 i번째 성분의 s 배(부호). 대응표에 없는 각도는 가장 가까운 각도를 쓴다. */
  function toPartSiemens(op, aDeg, x, y, z) {
    var tab = SIEMENS_MAP[op] || SIEMENS_MAP[50], keys = Object.keys(tab).map(Number), best = keys[0], bd = 1e9;
    keys.forEach(function (k) { var d = Math.min(Math.abs(k - aDeg), 360 - Math.abs(k - aDeg)); if (d < bd) { bd = d; best = k; } });
    var m = tab[best], p = [x, y, z];
    return { X: m.X[1] * p[m.X[0]], Y: m.Y[1] * p[m.Y[0]], Z: m.Z[1] * p[m.Z[0]] };
  }
  /* Creo 헤드 메시(head_mesh.json)는 OP40 부품 좌표(X40,Y40,Z40)로 저장되어 있다. 이것을 각 공정·각도의 가공 좌표(위 대응표가 만드는 면 좌표)로
   * 옮기는 강체 변환 p' = A·p + t 를 돌려준다. 맞춘 면이 아니면 null(헤드를 그리지 않는다).
   *   OP40: 항등.
   *   OP50: 헤드는 하나의 강체로 테이블 중심을 축으로 NC 각도 B 만큼 돈다. 프로그램 좌표(x,y,z)의 가공 팁을 CAD 홀 축선과 맞추어 구했다.
   *         CAD (cx + 208.19, cy) = R(270 - B)·(z - c0, y) + (0, 28.5),  cz = -x - 19,  c0 = -2.6   (R 은 반시계 회전)
   *         OP40 부품 좌표 p40 = (cy - 95.5, cx + 208.19, cz + 19) 이므로 프로그램 좌표 → p40 이 정해지고, 면 좌표 → p40 은 프로그램→면 선형부 M 으로 이어 붙인다.
   *         모든 면(B20·160·180·200·229·242·250·270·288·340)이 한 개의 모델로 0.08 mm 안에서 맞는다(드릴·리머·보링 팁 84개).
   *   OP60: 앞면 B270·뒷면 B90. 면 좌표 X = -Z40 + 19 + tx, Y = X40 + 67, Z = Y40  (CAD z = Z40 - 19, X = -CADz + tx).
   *         tx 는 측정 파일의 기준면과 홀로 정했다. 앞면 B270 은 측정 앞면 X=-106.5 와 헤드 앞 끝면(CAD z 87.0), 측정 홀 F6·F16·F8 이 모두 -19.5.
   *         뒷면 B90 은 -18.5: 측정 홀 B2(X 347.5)가 CAD 홀 끝(z -366.0)과 일치하고, 리머 T17(B1·B2)·탭 T23(B3~B6)·드릴 T64(B3~B6)가
   *         앞면에서 확정된 정지 패턴(리머 보어 안 0.5, 탭 r2.5 바닥 앞 0.5, 드릴 원뿔 끝)과 같아진다.
   *         뒤 끝면(CAD z -368.7)은 측정 뒷면 X 349.7 보다 0.5 mm 뒤쪽에 놓이는데, 측정 앞·뒷면 사이 길이(456.2)가 CAD 길이(455.7)보다 0.5 mm 긴 것과 같은 차이다. */
  /* 공정 정의. 내장 3개(OP40 Fanuc B축 · OP50/OP60 Siemens A축) 외에 설정에서 공정을 추가하면 registerProcess 로 들어온다.
   * 추가한 Siemens 공정은 axisMap(각도 → 부품 좌표 대응표, SIEMENS_MAP 과 같은 형식)을 주어야 경로 방향이 맞는다.
   * 헤드(Creo) 변환은 내장 3개만 맞춰져 있어, 추가한 공정은 헤드를 그리지 않고 경로·공구만 그린다. */
  var PROCS = { '40': { no: '40', controller: 'fanuc', axis: 'B', builtin: true }, '50': { no: '50', controller: 'siemens', axis: 'A', builtin: true }, '60': { no: '60', controller: 'siemens', axis: 'A', builtin: true } };
  function registerProcess(def) {
    if (!def || !/^\d{2}$/.test(String(def.no))) return false;
    var no = String(def.no), keep = PROCS[no] && PROCS[no].builtin;
    if (!keep) {
      PROCS[no] = { no: no, controller: def.controller === 'fanuc' ? 'fanuc' : 'siemens', axis: def.axis === 'B' ? 'B' : 'A', headAngles: def.headAngles || null, builtin: false };
      if (def.axisMap && PROCS[no].controller === 'siemens') SIEMENS_MAP[parseInt(no, 10)] = def.axisMap;
    }
    return true;
  }
  function processDef(op) { return PROCS[String(op).replace(/^OP/i, '')] || null; }
  var HEAD50 = { c0: -2.6 };
  var HEAD50_ANGLES = [20, 340, 160, 180, 200, 229, 242, 250, 270, 288];
  function headPose(op, aDeg) {
    var o = parseInt(op, 10), a = Math.round((((Number(aDeg) || 0) % 360) + 360) % 360 * 100) / 100;
    if (o === 40) return { A: [[1, 0, 0], [0, 1, 0], [0, 0, 1]], t: [0, 0, 0] };
    if (o === 60) return (a === 90 || a === 270) ? { A: [[0, 0, -1], [1, 0, 0], [0, 1, 0]], t: [a === 270 ? -0.5 : 0.5, 67, 0] } : null;
    if (o !== 50 || HEAD50_ANGLES.indexOf(a) < 0) return null;
    /* 프로그램 좌표 → OP40 부품 좌표(헤드 메시 좌표):  p40 = Mp·prog + tp
     *   th = 270 - B,  c = cos th, s = sin th,  c0 = HEAD50.c0
     *   p40_X = s(z - c0) + c y - 67,  p40_Y = c(z - c0) - s y,  p40_Z = -x
     * 면 좌표 pb = M·prog(M: 프로그램 → 면, toPartSiemens 의 선형부)이므로 prog = Mᵀ pb.  p40 = Mp·Mᵀ·pb + tp.
     * headPose 는 반대 방향(p40 → 면)을 돌려준다: pb = (Mp·Mᵀ)ᵀ (p40 - tp) = M·Mpᵀ·(p40 - tp). 두 행렬 모두 직교다. */
    var th = (270 - a) * Math.PI / 180, c = Math.cos(th), s = Math.sin(th), c0 = HEAD50.c0;
    var Mp = [[0, c, s], [0, -s, c], [-1, 0, 0]], tp = [-s * c0 - 67, -c * c0, 0];
    var o0 = toPartSiemens(50, a, 0, 0, 0), M = [[], [], []];
    [[1, 0, 0], [0, 1, 0], [0, 0, 1]].forEach(function (e, j) { var q = toPartSiemens(50, a, e[0], e[1], e[2]); M[0][j] = q.X - o0.X; M[1][j] = q.Y - o0.Y; M[2][j] = q.Z - o0.Z; });
    var MpT = [[Mp[0][0], Mp[1][0], Mp[2][0]], [Mp[0][1], Mp[1][1], Mp[2][1]], [Mp[0][2], Mp[1][2], Mp[2][2]]], A = [[], [], []];
    for (var i = 0; i < 3; i++) for (var j = 0; j < 3; j++) A[i][j] = M[i][0] * MpT[0][j] + M[i][1] * MpT[1][j] + M[i][2] * MpT[2][j];
    var t = [-(A[0][0] * tp[0] + A[0][1] * tp[1] + A[0][2] * tp[2]), -(A[1][0] * tp[0] + A[1][1] * tp[1] + A[1][2] * tp[2]), -(A[2][0] * tp[0] + A[2][1] * tp[1] + A[2][2] * tp[2])];
    return { A: A, t: t };
  }
  var partFn = toPart;   /* analyze() 가 컨트롤러에 맞춰 바꾼다 */

  /* NC 의 공구 값 → 공구 3D 매니페스트의 TOOL NO.
   * OP40(Fanuc): T52 M6 → 52 → 'T52'.   OP50·OP60(Siemens): 20005052 = 2000 + 공정(50) + 번호(52) → 'T52'.
   * 공구 3D 폴더의 TOOL_NO_매칭표/tool_manifest 가 같은 규칙(tool_code)을 쓴다. */
  function toolKey(op, ncTool) {
    var n = Math.round(Number(ncTool) || 0); if (!n) return '';
    if (n >= 20000000) n = n % 100;            // 2000|50|52 → 마지막 두 자리
    return 'T' + (n < 10 ? '0' + n : String(n));
  }
  var TOOLS = null;   /* 앱이 tools_data.json 을 넣어 준다(setToolData) */
  function setToolData(d) { TOOLS = d && d.tools ? d.tools : null; }
  function toolInfo(op, ncTool) {
    var key = toolKey(op, ncTool), proc = 'OP' + String(op).replace(/^OP/i, '');
    var t = TOOLS && TOOLS[proc] ? TOOLS[proc][key] : null;
    return { key: key, proc: proc, info: t || null };
  }

  function lines(t) { return String(t === undefined || t === null ? '' : t).replace(/\r/g, '').split('\n'); }
  function r3(v) { return Math.round(v * 1000) / 1000; }

  /* ---------- 보정 줄 해석 (Fanuc 문자식 / Siemens 괄호식) ---------- */
  var RX_FC = /^G(541|441)W([\d.]+)(?:H([\d.]+))?(?:C([\d.]+))?E([\d.]+)V([\d.]+)S([\d.]+)X(-?[\d.]+)Y(-?[\d.]+)(?:Z(-?[\d.]+))?/;
  var RX_SC = /^P_G(541|441)\s*\(([^)]*)\)/;
  function parseCorrLine(raw) {
    var l = String(raw).replace(/\s+/g, ''), m = RX_FC.exec(l), r;
    if (m) {
      r = { kind: m[1] === '541' ? 'C' : 'F', w: +m[2], h: m[3] !== undefined ? +m[3] : null, c: m[4] !== undefined ? +m[4] : null,
        e: +m[5], v: +m[6], s: +m[7], x: +m[8], y: +m[9], z: m[10] !== undefined ? +m[10] : 0, fanuc: true };
      var cm = /\(([^)]*)\)\s*$/.exec(String(raw)); r.name = cm ? cm[1].trim() : '';
      return r;
    }
    m = RX_SC.exec(String(raw).trim());
    if (m) {
      var a = m[2].split(',').map(function (s) { return s.trim(); }), n = a.map(function (s) { return parseFloat(s); });
      var cm2 = /;\s*(.*)$/.exec(String(raw)); var nm = cm2 ? cm2[1].trim() : '';
      if (m[1] === '541') return { kind: 'C', w: n[0], h: null, c: null, e: n[1], v: n[2], s: n[3], x: n[4], y: n[5], z: n[6], fanuc: false, name: nm };
      return { kind: 'F', w: n[0], h: n[1], c: n[2], e: n[3], v: n[4], s: n[5], x: n[6], y: n[7], z: n[8] || 0, fanuc: false, name: nm };
    }
    return null;
  }
  function corrKey(r) { return r.kind === 'C' ? 'C:' + r.w : 'F:' + r.w + ':' + r.h + ':' + r.c; }

  /* ---------- 줄 단위 비교 (정렬된 행 목록) ---------- */
  function diffRows(a, b) {
    var A = lines(a), B = lines(b), n = A.length, m = B.length, i = 0, rows = [];
    var pre = 0; while (pre < n && pre < m && A[pre] === B[pre]) pre++;
    var suf = 0; while (suf < n - pre && suf < m - pre && A[n - 1 - suf] === B[m - 1 - suf]) suf++;
    for (i = 0; i < pre; i++) rows.push({ t: 's', a: i, b: i });
    var an = n - pre - suf, bn = m - pre - suf;
    if (an > 0 || bn > 0) {
      if (an * bn > 4000000) { // 너무 크면 위치별 비교
        for (i = 0; i < Math.max(an, bn); i++) rows.push({ t: i < an && i < bn ? 'c' : (i < an ? 'd' : 'a'), a: i < an ? pre + i : -1, b: i < bn ? pre + i : -1 });
      } else {
        var L = []; for (i = 0; i <= an; i++) L.push(new Int32Array(bn + 1));
        for (i = an - 1; i >= 0; i--) for (var j = bn - 1; j >= 0; j--) L[i][j] = A[pre + i] === B[pre + j] ? L[i + 1][j + 1] + 1 : Math.max(L[i + 1][j], L[i][j + 1]);
        i = 0; var jj = 0, dels = [], adds = [];
        function flush() {
          var k = Math.max(dels.length, adds.length);
          for (var q = 0; q < k; q++) rows.push({ t: q < dels.length && q < adds.length ? 'c' : (q < dels.length ? 'd' : 'a'), a: q < dels.length ? dels[q] : -1, b: q < adds.length ? adds[q] : -1 });
          dels = []; adds = [];
        }
        while (i < an || jj < bn) {
          if (i < an && jj < bn && A[pre + i] === B[pre + jj]) { flush(); rows.push({ t: 's', a: pre + i, b: pre + jj }); i++; jj++; }
          else if (jj < bn && (i >= an || L[i][jj + 1] >= L[i + 1][jj])) { adds.push(pre + jj); jj++; }
          else { dels.push(pre + i); i++; }
        }
        flush();
      }
    }
    for (i = 0; i < suf; i++) rows.push({ t: 's', a: n - suf + i, b: m - suf + i });
    return { rows: rows, A: A, B: B };
  }

  /* 같은 줄 안에서 달라진 토큰(숫자 등)을 찾는다 */
  function tokenDiff(a, b) {
    var ta = String(a).match(/[A-Za-z_#]+|-?\d+\.?\d*|\s+|./g) || [], tb = String(b).match(/[A-Za-z_#]+|-?\d+\.?\d*|\s+|./g) || [];
    var oa = [], ob = [], n = Math.max(ta.length, tb.length);
    for (var i = 0; i < n; i++) { if (ta[i] !== tb[i]) { if (i < ta.length) oa.push(i); if (i < tb.length) ob.push(i); } }
    return { ta: ta, tb: tb, ca: oa, cb: ob };
  }

  /* ---------- 7513/7013 값 비교 ---------- */
  function procNames(textLines) {
    var map = {}; textLines.forEach(function (l) { var m = /^N(\d+)\s*\((.*)\)\s*$/.exec(String(l).trim()); if (m) map[+m[1]] = m[2].trim(); });
    return map;
  }
  function compareCorrections(kindName, beforeText, afterText, limits, ctl) {
    var bl = lines(beforeText), al = lines(afterText), names = procNames(bl), out = { items: [], issues: [], counts: { before: 0, after: 0 }, extraLines: [] };
    var bm = {}, am = {}, bi = [], ai = [];
    bl.forEach(function (l, i) { var r = parseCorrLine(l); if (r) { r.line = i + 1; r.pname = names[r.w] || ''; bi.push(r); bm[corrKey(r)] = r; } });
    al.forEach(function (l, i) { var r = parseCorrLine(l); if (r) { r.line = i + 1; r.pname = names[r.w] || ''; ai.push(r); am[corrKey(r)] = r; } });
    out.counts.before = bi.length; out.counts.after = ai.length;
    /* 변수 번호 중복: Siemens(OP50·OP60)는 홀마다 같은 변수(V901 등)를 다시 쓰는 것이 정상이다.
     * 그래서 보정 전에 없던 중복만 이상으로 본다(보정 전·후 모두 같은 중복이면 원래 구조). */
    function dupCount(list) { var seen = {}, c = 0; list.forEach(function (r) { if (seen[r.v]) c++; seen[r.v] = 1; }); return c; }
    var seenV = {};
    if (dupCount(ai) > dupCount(bi)) ai.forEach(function (r) { if (seenV[r.v] !== undefined) out.issues.push({ sev: 'warn', where: kindName + ' L' + r.line, msg: '변수 번호 V' + r.v + ' 가 L' + seenV[r.v] + ' 와 중복됩니다(보정 전에는 없던 중복).' }); seenV[r.v] = r.line; });
    bi.forEach(function (b) {
      var a = am[corrKey(b)], item = { key: corrKey(b), w: b.w, h: b.h, name: b.name || b.pname, pname: b.pname, kind: b.kind, bLine: b.line, aLine: a ? a.line : 0, b: b, a: a, d: { x: 0, y: 0, z: 0 }, changed: false, fieldChanges: [] };
      if (!a) { out.issues.push({ sev: 'alarm', where: kindName + ' L' + b.line, msg: (b.kind === 'C' ? 'W' + b.w : 'W' + b.w + ' H' + b.h) + ' 줄이 보정 후 파일에서 사라졌습니다.' }); item.changed = true; item.removed = true; out.items.push(item); return; }
      item.d = { x: r3(a.x - b.x), y: r3(a.y - b.y), z: r3(a.z - b.z) };
      ['w', 'h', 'c', 'e', 'v', 's'].forEach(function (f) { if (b[f] !== a[f]) item.fieldChanges.push({ f: f.toUpperCase(), b: b[f], a: a[f] }); });
      item.changed = item.d.x !== 0 || item.d.y !== 0 || item.d.z !== 0 || item.fieldChanges.length > 0;
      out.items.push(item);
      var lbl = kindName + ' L' + a.line + ' (W' + a.w + (a.h !== null ? ' H' + a.h : '') + (item.name ? ' ' + item.name : '') + ')';
      item.fieldChanges.forEach(function (fc) {
        if (fc.f !== 'E') out.issues.push({ sev: 'alarm', where: lbl, msg: '좌표값이 아닌 항목 ' + fc.f + ' 가 ' + fc.b + ' → ' + fc.a + ' 로 바뀌었습니다. 변수 번호·단계·공정 번호가 바뀌면 NC 가 다른 변수에 값을 쓰거나 검사에서 정지합니다.' });
        else out.issues.push({ sev: 'warn', where: lbl, msg: '허용오차 E 가 ' + fc.b + ' → ' + fc.a + ' 로 바뀌었습니다.' });
      });
      ['x', 'y', 'z'].forEach(function (ax) {
        var v = a[ax], dv = item.d[ax];
        if (!isFinite(v)) { out.issues.push({ sev: 'alarm', where: lbl, msg: ax.toUpperCase() + ' 값이 숫자가 아닙니다.' }); return; }
        if (b.kind === 'F' && ax === 'z') return;
        var lim = b.kind === 'C' ? limits.cMax : limits.fMax;
        if (Math.abs(v) >= lim) out.issues.push({ sev: 'alarm', where: lbl, msg: ax.toUpperCase() + ' 보정값 ' + v + ' 가 NC 검사 한도 ±' + lim + ' 를 넘어 설비 알람(' + (b.kind === 'C' ? '154/156' : '144/146') + ')으로 정지합니다.' });
        else if (a.e > 0 && Math.abs(v) >= a.e) out.issues.push({ sev: 'alarm', where: lbl, msg: ax.toUpperCase() + ' 보정값 ' + v + ' 가 허용오차 E' + a.e + ' 이상이라 설비 알람(' + (b.kind === 'C' ? '155' : '145') + ')으로 정지합니다.' });
        if (Math.abs(dv) >= limits.stepWarn) out.issues.push({ sev: Math.abs(dv) >= limits.stepAlarm ? 'alarm' : 'warn', where: lbl, msg: ax.toUpperCase() + ' 보정값이 한 번에 ' + dv + ' mm 바뀌었습니다(' + b[ax] + ' → ' + v + ').' });
      });
    });
    ai.forEach(function (a) { if (!bm[corrKey(a)]) out.issues.push({ sev: 'alarm', where: kindName + ' L' + a.line, msg: '보정 전 파일에 없던 줄(' + (a.kind === 'C' ? 'W' + a.w : 'W' + a.w + ' H' + a.h) + ')이 추가되었습니다.' }); });
    // 보정 줄 이외의 본문 변경
    var d = diffRows(beforeText, afterText);
    d.rows.forEach(function (r) {
      if (r.t === 's') return;
      var aLine = r.a >= 0 ? d.A[r.a] : '', bLine = r.b >= 0 ? d.B[r.b] : '';
      var pa = r.a >= 0 ? parseCorrLine(aLine) : null, pb = r.b >= 0 ? parseCorrLine(bLine) : null;
      if (pa && pb) return;
      if (aLine.trim() === '' && bLine.trim() === '') return;
      if (r.a < 0 && bLine.trim() === '' || r.b < 0 && aLine.trim() === '') return; // 파일 끝 빈 줄 개수 차이
      if (/^\(?\s*SN=/.test(aLine.trim()) && /^\(?\s*SN=/.test(bLine.trim())) return;
      if (/^;?\s*\(?SN=/.test(aLine.trim()) && /^;?\s*\(?SN=/.test(bLine.trim())) return;
      out.extraLines.push({ a: r.a + 1, b: r.b + 1, before: aLine, after: bLine });
      /* 주석만 바뀐 줄(Fanuc 은 괄호, Siemens 는 ';' 로 시작)은 실행에 영향이 없으므로 참고로만 남긴다 */
      var aT = aLine.trim(), bT = bLine.trim();
      var aCm = aT === '' || /^;/.test(aT) || /^\([^)]*\)?$/.test(aT), bCm = bT === '' || /^;/.test(bT) || /^\([^)]*\)?$/.test(bT);
      if (aCm && bCm) { out.commentOnly = (out.commentOnly || 0) + 1; return; }
      out.issues.push({ sev: 'warn', where: kindName + ' L' + (r.b >= 0 ? r.b + 1 : r.a + 1), msg: '좌표값 줄이 아닌 NC 본문이 바뀌었습니다: "' + aLine.trim() + '" → "' + bLine.trim() + '"' });
    });
    return out;
  }

  /* ---------- 실행 결과 짝짓기 ---------- */
  function stateDiff(sb, sa) {
    var out = [];
    function add(f, b, a) { if (JSON.stringify(b) !== JSON.stringify(a)) out.push({ f: f, b: b, a: a }); }
    add('공구 T', sb.st.t, sa.st.t); add('회전수 S', sb.st.s, sa.st.s); add('이송 F', sb.st.f, sa.st.f); add('각도 B', sb.st.b, sa.st.b);
    add('좌표계 G5x', sb.st.wcs, sa.st.wcs); add('주축 M3/M4', sb.st.spin, sa.st.spin); add('절삭유 M7/M8', sb.st.cool, sa.st.cool);
    add('G 코드', (sb.g || []).join(','), (sa.g || []).join(',')); add('M 코드', (sb.m || []).join(','), (sa.m || []).join(','));
    if (sb.k === 'move' && sa.k === 'move') {
      add('동작 종류(G0/G1/사이클)', sb.mode, sa.mode); add('이동 점 수', sb.segs.length, sa.segs.length);
      if (sb.segs.length === sa.segs.length) add('절삭/급송 구분', sb.segs.map(function (q) { return q.cut ? 1 : 0; }).join(''), sa.segs.map(function (q) { return q.cut ? 1 : 0; }).join(''));
    }
    if (sb.k !== sa.k) add('블록 종류', sb.k, sa.k);
    if (sb.prog !== undefined || sa.prog !== undefined) add('호출 프로그램', sb.prog, sa.prog);
    return out;
  }

  var TOOL_CHANGE_Z = 400, RAPID_MM_MIN = 30000, TOOL_CHANGE_SEC = 1, DEFAULT_FEED = 1000;
  function simulate(payload, settings) {
    var siemens = settings.controller === 'siemens', machine = settings.machine || {};
    var impl = siemens ? KSim.siemens : KSim;
    var soft = settings.softAlarms === false ? null : { hard: [] };   // 기본: 설비 검사 알람은 기록하고 계속 실행(호기가 달라도 경로를 볼 수 있게)
    /* 시작 위치 = 공구교환(기준점) 위치: 프로그램 좌표. NC 가 RET_TC(Siemens)·G28/G30(Fanuc) 로 돌아가는 곳이다.
     * 설비 값은 NC 에 없어 가정이다: X0 Y0 는 NC 가 처음 이동할 때 쓰는 기준이고, Z 는 NC 블록 끝의 후퇴(Z300·Z400)와 같은 높이 400 으로 둔다.
     * 값이 다르면 settings.start = {x,y,z} 로 바꾼다. 예전에는 0,0,0 에서 시작해 첫 X/Y 급송이 공작물 면(Z0) 안을 지나갔다. */
    var start = Object.assign({ x: 0, y: 0, z: TOOL_CHANGE_Z }, settings.start || {});
    var opt = siemens ? { main: settings.main, settings: { machine: machine, aAxis: settings.aAxis, softAlarms: soft, start: start } }
                      : { main: settings.main, settings: { machine: machine, gMacros: settings.gMacros, softAlarms: soft, start: start } };
    function programs(c, f) {
      var files = {}; for (var n in payload.programs) files[n] = payload.programs[n];
      if (siemens) { files['O_7513.SPF'] = c; files['O_7013.SPF'] = f; }
      else { files['O7513.nc'] = c; files['O7013.nc'] = f; files['7513.nc'] = c; files['7013.nc'] = f; }
      return new impl.ProgramSet(files);
    }
    var pb = programs(payload.before.c, payload.before.f), pa = programs(payload.after.c, payload.after.f);
    var rb = impl.run(pb, opt), ra = impl.run(pa, opt);
    var pnames = {}, mp = siemens ? pb.byKey[String(settings.main).toUpperCase()] : pb.byNo[settings.main];
    if (mp && !siemens) mp.lines.forEach(function (l) { if (l.label !== null && l.comment) pnames[l.label] = l.comment; });
    if (siemens && mp) {
      var cur = null;
      mp.lines.forEach(function (l) {
        var lm = /^PH(\d+)$/.exec(l.label || ''); if (lm) cur = +lm[1];
        var mm = /^MSG\s*\(\s*"([^"]*)"/i.exec(l.code); if (mm && cur !== null && !pnames[cur]) pnames[cur] = mm[1];
      });
    }
    return { rb: rb, ra: ra, pb: pb, pa: pa, pnames: pnames, siemens: siemens };
  }

  /* 메인 결과: frames(재생 단위), steps(짝지은 실행 지점), procs(공정별 표), issues */
  function analyze(payload, settings) {
    var limits = Object.assign({ cMax: 1.2, fMax: 0.9, stepWarn: 0.3, stepAlarm: 0.9, pathWarn: 0.5, pathAlarm: 1.2 }, settings.limits || {});
    var res = { meta: payload.meta || {}, settings: settings, issues: [], coord: null, feat: null, steps: [], frames: [], procs: [], files: [], sim: null, simSkipped: '' };
    res.coord = compareCorrections('7513', payload.before.c, payload.after.c, limits);
    res.feat = compareCorrections('7013', payload.before.f, payload.after.f, limits);
    res.issues = res.issues.concat(res.coord.issues, res.feat.issues);

    // 개수 확인: NC 안의 카운터(#996 좌표계 줄 수, #995 개별 줄 수)와 비교
    var cnt = (payload.programs && settings.controller !== 'siemens') ? countersFrom(payload.programs) : {};
    if (cnt.c !== undefined && res.coord.counts.after !== cnt.c) res.issues.push({ sev: 'alarm', where: '7513', msg: '좌표계 보정 줄이 ' + res.coord.counts.after + '개인데 NC 검사 프로그램(8813)의 기대 개수는 ' + cnt.c + '개입니다. 설비에서 알람 159 로 정지합니다.' });
    if (cnt.f !== undefined && res.feat.counts.after !== cnt.f) res.issues.push({ sev: 'alarm', where: '7013', msg: '개별 보정 줄이 ' + res.feat.counts.after + '개인데 NC 검사 프로그램(8713)의 기대 개수는 ' + cnt.f + '개입니다. 설비에서 알람 149 로 정지합니다.' });

    var canSim = (settings.controller === 'fanuc' || settings.controller === 'siemens') && payload.programs && Object.keys(payload.programs).length > 0;
    partFn = settings.controller === 'siemens' ? function (a, x, y, z) { return toPartSiemens(parseInt(settings.op || '50', 10), a, x, y, z); } : toPart;
    if (!canSim) {
      res.simSkipped = '가공 프로그램이 없어 궤적 시뮬레이션을 하지 않았습니다. ' + (settings.controller === 'siemens' ? 'OP50·OP60 는 해당 공정의 SPF 폴더(예: HTH20_OP50 아래 050A-1)를 ' : 'OP40 는 호기별 NC 폴더(예: OP40A-2)를 ') + 'Config.ini [Simulation] 에 지정하거나 "NC 파일 불러오기" 로 올려 주세요.';
      res.issues.sort(function (x, y) { return SEV[y.sev] - SEV[x.sev]; });
      return res;
    }

    var sim = simulate(payload, settings); res.sim = sim;
    var rb = sim.rb, ra = sim.ra;
    /* 설비 검사 알람(#3000)은 멈추지 않고 기록만 했다. 보정 전에도 같은 줄에서 났다면 NC 본문의 검사 한도(호기별 9015 등) 때문이고,
     * 보정 후에만 났다면 보정값 때문이다. 어느 쪽이든 실제 설비에서는 이 줄에서 멈춘다. */
    var sbKey = {}; (rb.softAlarms || []).forEach(function (a) { sbKey[a.file + ':' + a.line + ':' + a.code] = 1; });
    (ra.softAlarms || []).forEach(function (a) {
      var also = sbKey[a.file + ':' + a.line + ':' + a.code];
      res.issues.push({ sev: 'alarm', where: '보정 후 실행', msg: '설비라면 여기서 알람으로 멈춥니다(시뮬레이션은 계속 진행): #3000=' + a.code + ' ' + a.msg + ' (' + a.file + ' L' + a.line + ')' + (also ? ' — 보정 전 NC 도 같은 줄에서 걸립니다(이 NC 폴더의 검사 한도 때문일 수 있음).' : '') });
    });
    (rb.softAlarms || []).forEach(function (a) {
      if ((ra.softAlarms || []).some(function (b) { return b.file === a.file && b.line === a.line && b.code === a.code; })) return;
      res.issues.push({ sev: 'info', where: '보정 전 실행', msg: '보정 전 NC 는 여기서 알람이 납니다(보정 후는 통과): #3000=' + a.code + ' ' + a.msg + ' (' + a.file + ' L' + a.line + ')' });
    });
    res.softAlarmCount = { before: (rb.softAlarms || []).length, after: (ra.softAlarms || []).length };
    if (rb.alarm) res.issues.push({ sev: 'info', where: '보정 전 실행', msg: '보정 전 NC 도 알람으로 멈춥니다: ' + alarmText(rb.alarm) });
    var alarmIssue = null; if (ra.alarm) { alarmIssue = { sev: 'alarm', where: '보정 후 실행', msg: '보정 후 NC 가 알람으로 멈춥니다: ' + alarmText(ra.alarm) }; res.issues.push(alarmIssue); }
    var seenNote = {};
    rb.notes.concat(ra.notes).forEach(function (n) { if (seenNote[n.msg]) return; seenNote[n.msg] = 1; res.issues.push({ sev: 'info', where: (n.file || '') + (n.line ? ' L' + n.line : ''), msg: n.msg }); });
    // 보정 후에서만 새로 읽힌 미정의 변수
    Object.keys(ra.vacant).forEach(function (k) { if (!rb.vacant[k]) res.issues.push({ sev: 'warn', where: '변수 #' + k, msg: '보정 후 실행에서만 값이 정해지지 않은 변수 #' + k + ' 를 읽습니다(0 으로 처리).' }); });

    var mapA = {}; ra.steps.forEach(function (s, i) { mapA[s.key] = i; });
    var mapB = {}; rb.steps.forEach(function (s, i) { mapB[s.key] = i; });
    var lineSteps = {};
    rb.steps.forEach(function (sb, i) {
      var ia = mapA[sb.key];
      var st = { i: i, b: sb, a: ia === undefined ? null : ra.steps[ia], file: sb.file, line: sb.line, key: sb.key, proc: sb.st.proc, tag: sb.tag || '', changes: [], d: [0, 0, 0], dProg: [0, 0, 0], dOff: [0, 0, 0], dMax: 0, frame0: -1, frames: 0 };
      (lineSteps[sb.file + ':' + sb.line] = lineSteps[sb.file + ':' + sb.line] || []).push(i);
      if (!st.a) {
        st.missing = true;
        if (sb.k === 'move') { // 보정 후 NC 는 여기까지 오지 못했다: 보정 전 경로만 그린다(차이 없음, 도달 안 함 표시)
          st.frame0 = res.frames.length; st.frames = sb.segs.length; st.unreached = true;
          sb.segs.forEach(function (q, j) { var pb0 = partFn(q.p[3], q.p[0], q.p[1], q.p[2]); res.frames.push({ step: i, j: j, cut: q.cut, pb: [pb0.X, pb0.Y, pb0.Z], dv: [0, 0, 0], dm: [0, 0, 0], dp: [0, 0, 0], prog: q.p, progA: q.p, bang: q.p[3], unreached: true }); });
        }
      }
      else {
        st.changes = stateDiff(sb, st.a);
        var dof = [st.a.st.off[0] - sb.st.off[0], st.a.st.off[1] - sb.st.off[1], st.a.st.off[2] - sb.st.off[2]];
        st.dOff = dof.map(r3);
        if (sb.k === 'move' && st.a.k === 'move' && sb.segs.length === st.a.segs.length) {
          st.frame0 = res.frames.length; st.frames = sb.segs.length;
          var prevB = sb.from, prevA = st.a.from;
          sb.segs.forEach(function (q, j) {
            var qa = st.a.segs[j], dp = [qa.p[0] - q.p[0], qa.p[1] - q.p[1], qa.p[2] - q.p[2]], dm = [dp[0] + dof[0], dp[1] + dof[1], dp[2] + dof[2]];
            var pb0 = partFn(q.p[3], q.p[0], q.p[1], q.p[2]);
            var dpart = partFn(q.p[3], dm[0], dm[1], dm[2]); // 벡터도 같은 변환(원점 이동 없음)
            var o0 = partFn(q.p[3], 0, 0, 0);
            res.frames.push({ step: i, j: j, cut: q.cut, pb: [pb0.X, pb0.Y, pb0.Z], dv: [dpart.X - o0.X, dpart.Y - o0.Y, dpart.Z - o0.Z], dm: dm.map(r3), dp: dp.map(r3), prog: q.p, progA: qa.p, bang: q.p[3] });
            var mx = Math.max(Math.abs(dm[0]), Math.abs(dm[1]), Math.abs(dm[2])); if (mx > st.dMax) { st.dMax = mx; st.d = dm.map(r3); st.dProg = dp.map(r3); }
          });
          void prevB; void prevA;
        } else {
          st.d = dof.map(r3); st.dMax = Math.max(Math.abs(dof[0]), Math.abs(dof[1]), Math.abs(dof[2]));
          if (sb.k === 'move' && st.a.k === 'move') st.changes.push({ f: '이동 점 수', b: sb.segs.length, a: st.a.segs.length });
        }
      }
      res.steps.push(st);
    });
    // 보정 후에만 있는 알람 단계(보정 후 NC 가 멈춘 지점)를 목록 끝에 붙여 이동·표시할 수 있게 한다
    ra.steps.forEach(function (x, ix) {
      if (x.k !== 'alarm' || mapB[x.key] !== undefined) return;
      var pairI = res.steps.length, ref = null;
      for (var q = res.steps.length - 1; q >= 0; q--) if (res.steps[q].a && res.steps[q].a === ra.steps[ix - 1]) { ref = res.steps[q]; break; }
      res.steps.push({ i: pairI, b: x, a: x, file: x.file, line: x.line, key: x.key, proc: x.st.proc, tag: '', changes: [], d: [0, 0, 0], dProg: [0, 0, 0], dOff: [0, 0, 0], dMax: 0, frame0: -1, frames: 0, afterAlarm: true, near: ref ? ref.i : -1 });
    });
    var missing = res.steps.filter(function (st) { return st.missing; });
    var extra = ra.steps.filter(function (x) { return mapB[x.key] === undefined && x.k !== 'alarm'; });
    if (missing.length && (!ra.alarm || rb.alarm)) { var m0 = missing[0]; res.issues.push({ sev: 'alarm', where: m0.file + ' L' + m0.line + (m0.proc ? ' (공정 N' + m0.proc + ')' : ''), msg: '보정 후에는 실행되지 않는 블록이 ' + missing.length + '개 있습니다(분기 조건이 바뀜). 첫 위치가 여기입니다.', step: m0.i }); }
    if (extra.length) res.issues.push({ sev: 'alarm', where: extra[0].file + ' L' + extra[0].line, msg: '보정 후에만 실행되는 블록이 ' + extra.length + '개 있습니다(분기 조건이 바뀜).' });
    res.lineSteps = lineSteps;
    if (alarmIssue) { var al = res.steps.filter(function (x) { return x.afterAlarm; })[0]; if (al) alarmIssue.step = al.near >= 0 ? al.near : al.i; }
    // 비좌표 상태 변경 보고(공정별 묶음)
    var seenChg = {};
    res.steps.forEach(function (st) {
      st.changes.forEach(function (c) {
        var k = st.file + '|' + c.f; if (seenChg[k]) { seenChg[k].n++; return; }
        seenChg[k] = { n: 1 };
        res.issues.push({ sev: 'alarm', where: st.file + ' L' + st.line + (st.proc ? ' (공정 N' + st.proc + ')' : ''), msg: '좌표 외 동작이 달라졌습니다: ' + c.f + ' ' + fmtV(c.b) + ' → ' + fmtV(c.a), step: st.i, kindChg: true, key: k });
      });
    });
    // 경로 변위 한도
    var worst = null;
    res.steps.forEach(function (st) { if (!worst || st.dMax > worst.dMax) worst = st; });
    res.maxDelta = worst ? worst.dMax : 0;
    res.steps.forEach(function (st) {
      if (st.dMax >= limits.pathAlarm && !st.alarmed) res.issues.push({ sev: 'alarm', where: st.file + ' L' + st.line + (st.proc ? ' (공정 N' + st.proc + ')' : ''), msg: '보정으로 공구 위치가 ' + r3(st.dMax) + ' mm 달라집니다(한도 ' + limits.pathAlarm + ' mm).', step: st.i });
      else if (st.dMax >= limits.pathWarn) res.issues.push({ sev: 'warn', where: st.file + ' L' + st.line + (st.proc ? ' (공정 N' + st.proc + ')' : ''), msg: '보정으로 공구 위치가 ' + r3(st.dMax) + ' mm 달라집니다(주의 ' + limits.pathWarn + ' mm).', step: st.i });
    });

    // 공정별 표
    var groups = {}, order = [];
    res.steps.forEach(function (st) {
      var g = groups[st.proc];
      if (!g) { g = groups[st.proc] = { proc: st.proc, name: st.proc ? (sim.pnames[st.proc] || '') : '시작/준비', tools: {}, tags: {}, steps: 0, moves: 0, dMax: 0, d: [0, 0, 0], chg: 0, first: st.i, files: {}, alarm: false, dOff: [0, 0, 0] }; order.push(st.proc); }
      g.steps++; if (st.b.k === 'move') g.moves++;
      g.tools[st.b.st.t] = 1; if (st.tag) g.tags[st.tag] = 1; g.files[st.file] = 1;
      g.chg += st.changes.length; if (st.dMax > g.dMax) { g.dMax = st.dMax; g.d = st.d; }
      if (st.b.k === 'alarm' || (st.a && st.a.k === 'alarm')) g.alarm = true;
      if (Math.abs(st.dOff[0]) + Math.abs(st.dOff[1]) + Math.abs(st.dOff[2]) > Math.abs(g.dOff[0]) + Math.abs(g.dOff[1]) + Math.abs(g.dOff[2])) g.dOff = st.dOff;
    });
    if (ra.alarm) { var ap = ra.steps.length ? ra.steps[ra.steps.length - 1].st.proc : 0; if (groups[ap]) groups[ap].alarm = true; }
    res.procs = order.map(function (k) {
      var g = groups[k]; g.tools = Object.keys(g.tools).map(Number).filter(function (t) { return t > 0; }); g.tags = Object.keys(g.tags);
      g.status = g.alarm ? 'alarm' : (g.chg > 0 ? 'alarm' : (g.dMax >= limits.pathWarn ? 'warn' : 'ok')); g.d = g.d.map(r3); g.dMax = r3(g.dMax); return g;
    });
    /* 공구 단위(공정별 TOOL NO 기준): NC 가 공구를 교환할 때마다 한 단위. 같은 공구가 다시 불리면 새 단위로 센다. */
    var opNo = String(settings.op || (payload.meta && payload.meta.op) || '40').replace(/^OP/i, '');
    var units = [], curU = null;
    res.steps.forEach(function (st) {
      var t = st.b.st.t;
      if (!t) return;
      if (!curU || curU.nc !== t) {
        var ti = toolInfo(opNo, t);
        curU = { idx: units.length, nc: t, key: ti.key, info: ti.info, proc: st.proc, procs: {}, steps: [], frames: [], first: st.i, dMax: 0, tags: {}, issues: 0 };
        units.push(curU);
      }
      curU.steps.push(st.i); curU.procs[st.proc] = 1; if (st.tag) curU.tags[st.tag] = 1;
      if (st.frame0 >= 0) for (var q = 0; q < st.frames; q++) curU.frames.push(st.frame0 + q);
      if (st.dMax > curU.dMax) curU.dMax = st.dMax;
      if (st.changes && st.changes.length) curU.issues += st.changes.length;
    });
    units.forEach(function (u) { u.procs = Object.keys(u.procs).map(Number).filter(Boolean); u.tags = Object.keys(u.tags); u.dMax = r3(u.dMax); });
    /* 가공 시간: 프레임마다 이동 거리 ÷ 속도. 절삭은 NC 의 F(mm/min, 5 미만이면 mm/rev × S), 급송은 설비 급송 속도(가정 RAPID_MM_MIN). 공구 교환은 TOOL_CHANGE_SEC. */
    var rapid = Number(settings.rapidMmMin) > 0 ? Number(settings.rapidMmMin) : RAPID_MM_MIN;
    res.rapidMmMin = rapid; res.toolChangeSec = settings.toolChangeSec !== undefined ? Number(settings.toolChangeSec) : TOOL_CHANGE_SEC;
    var startP = Object.assign({ x: 0, y: 0, z: TOOL_CHANGE_Z }, settings.start || {}); res.start = startP;
    units.forEach(function (u) {
      u.tcum = [0]; var t = 0;
      u.steps.forEach(function (si) {
        var st = res.steps[si]; if (st.frame0 < 0) return;
        var prev = st.b.from, sf = st.b.st.f, ss = st.b.st.s, feed = sf >= 5 ? sf : (sf > 0 && ss > 0 ? sf * ss : DEFAULT_FEED);
        for (var q = 0; q < st.frames; q++) {
          var f = res.frames[st.frame0 + q], d = Math.sqrt(Math.pow(f.prog[0] - prev[0], 2) + Math.pow(f.prog[1] - prev[1], 2) + Math.pow(f.prog[2] - prev[2], 2));
          f.dt = Math.max(0.001, d / ((f.cut ? feed : rapid) / 60)); prev = f.prog; t += f.dt; u.tcum.push(t);
        }
      });
      u.time = t;
    });
    /* 전체 사이클: 이동이 있는 공구를 NC 순서로 잇는다. 공구 사이 = (마지막 위치 → 공구교환 위치) 급송 + 교환 시간 + (공구교환 위치 → 다음 공구의 시작 위치) 급송.
     * 대부분은 NC 가 RET_TC·G28/G30 으로 이미 교환 위치에 돌아와 있어 급송 거리는 0 이고 교환 시간만 남는다. */
    function dist3(a, b) { return Math.sqrt(Math.pow(a[0] - b[0], 2) + Math.pow(a[1] - b[1], 2) + Math.pow(a[2] - b[2], 2)); }
    function firstFrom(u) { for (var i = 0; i < u.steps.length; i++) { var st = res.steps[u.steps[i]]; if (st.frame0 >= 0) return st.b.from; } return null; }
    var tcp = [startP.x, startP.y, startP.z], moving = units.filter(function (u) { return u.frames.length; }), off = 0;
    res.seq = moving.map(function (u, i) {
      var e = { ui: u.idx, t0: off, t1: off + u.time, link: null }; off += u.time;
      var nx = moving[i + 1];
      if (nx) {
        var lf = res.frames[u.frames[u.frames.length - 1]], a0 = lf.bang, p0 = lf.prog.slice(0, 3), s1 = firstFrom(nx), a1 = s1[3], p1 = s1.slice(0, 3);
        var d1 = dist3(p0, tcp) / (rapid / 60), d2 = dist3(tcp, p1) / (rapid / 60);
        e.link = { to: nx.idx, t0: off, d1: d1, change: res.toolChangeSec, d2: d2, t1: off + d1 + res.toolChangeSec + d2, p0: p0, a0: a0, tc: tcp, p1: p1, a1: a1 };
        off = e.link.t1;
      }
      return e;
    });
    res.cycleSec = off;
    res.toolUnits = units; res.opNo = opNo;
    /* 공구 축: 프로그램 좌표의 +Z 가 팁 → 홀더 방향이다(공구는 -Z 로 가공한다). 같은 좌표 변환으로 부품 좌표의 방향 벡터를 얻는다. */
    var pf = partFn;
    res.partFn = pf;
    res.headPose = function (angleDeg) { return headPose(opNo, angleDeg); };
    /* 각도별 헤드 자세(기계 쪽에서 본 모습). 헤드 좌표 h = OP40 부품 좌표(Creo 메시·경로를 저장한 좌표).
     *   면 좌표 pb = A·h + t (headPose),  pb = M·prog (partFn 의 선형부, M 은 직교) → prog = Mᵀ·A·h + Mᵀ·t = G·h + g
     * 화면은 헤드 중심을 원점으로 두고 G 만큼 돌리며(헤드 중심 기준 회전), 공구는 기계 좌표 방향(프로그램 +Z)으로 고정한다.
     * ok=false 면 이 각도의 헤드 변환을 맞추지 못한 것이다(경로는 면 좌표 그대로, 헤드는 숨김). */
    var hfCache = {};
    function mT(m) { return [[m[0][0], m[1][0], m[2][0]], [m[0][1], m[1][1], m[2][1]], [m[0][2], m[1][2], m[2][2]]]; }
    function mM(a, b) { var r = []; for (var i = 0; i < 3; i++) { r.push([]); for (var j = 0; j < 3; j++) r[i].push(a[i][0] * b[0][j] + a[i][1] * b[1][j] + a[i][2] * b[2][j]); } return r; }
    function mV(a, v) { return [a[0][0] * v[0] + a[0][1] * v[1] + a[0][2] * v[2], a[1][0] * v[0] + a[1][1] * v[1] + a[1][2] * v[2], a[2][0] * v[0] + a[2][1] * v[1] + a[2][2] * v[2]]; }
    res.headFrame = function (angleDeg) {
      var key = String(Math.round((((Number(angleDeg) || 0) % 360) + 360) % 360 * 100)); if (hfCache[key]) return hfCache[key];
      var ps = headPose(opNo, angleDeg), approx = false, exact = !!ps;
      if (!ps) {   // 맞춘 적 없는 각도(공구 교환 위치 등): 가장 가까운 맞춘 각도의 변환으로 대신하고 approx 로 표시
        var cand = KSim.HEAD_ANGLES(opNo), bd = 1e9, ba = null, aa = (((Number(angleDeg) || 0) % 360) + 360) % 360;
        cand.forEach(function (c) { var d = Math.min(Math.abs(c - aa), 360 - Math.abs(c - aa)); if (d < bd) { bd = d; ba = c; } });
        ps = ba === null ? null : headPose(opNo, ba); approx = true;
      }
      var A = ps ? ps.A : [[1, 0, 0], [0, 1, 0], [0, 0, 1]], t = ps ? ps.t : [0, 0, 0];
      var o = pf(angleDeg, 0, 0, 0), ex = pf(angleDeg, 1, 0, 0), ey = pf(angleDeg, 0, 1, 0), ez = pf(angleDeg, 0, 0, 1);
      var M = [[ex.X - o.X, ey.X - o.X, ez.X - o.X], [ex.Y - o.Y, ey.Y - o.Y, ez.Y - o.Y], [ex.Z - o.Z, ey.Z - o.Z, ez.Z - o.Z]], Mt = mT(M);
      return (hfCache[key] = { ok: exact, approx: approx, A: A, t: t, M: M, G: mM(Mt, A), g: mV(Mt, t) });
    };
    /* 면 좌표 점 → 헤드 좌표 (A 는 직교: h = Aᵀ(pb - t)) */
    res.toHead = function (angleDeg, p) { var f = res.headFrame(angleDeg), v = [p[0] - f.t[0], p[1] - f.t[1], p[2] - f.t[2]]; return mV(mT(f.A), v); };
    /* 면 좌표 변위 벡터 → 헤드 좌표 벡터 */
    res.toHeadVec = function (angleDeg, d) { return mV(mT(res.headFrame(angleDeg).A), d); };
    /* 각도별 화면 회전(3x3). 행 = 화면 x·y·z 축을 헤드 three 좌표(X, Y, -Z)로 쓴 것(헤드 → 화면: d = Rd·(h - 중심)).
     * 화면에서 공구 축(팁 → 홀더)은 항상 오른쪽(+x), 프로그램 +Y 는 위(+y)다. 헤드를 이 회전으로 돌리면 NC 각도별로 그 면이 공구를 향한다.
     * 두 방향 벡터만 쓰므로 항상 진짜 회전이다(헤드가 거울상으로 그려지지 않는다). */
    res.dispRot = function (angleDeg) {
      var o = pf(angleDeg, 0, 0, 0), ez = pf(angleDeg, 0, 0, 1), ey = pf(angleDeg, 0, 1, 0);
      var u = res.toHeadVec(angleDeg, [ez.X - o.X, ez.Y - o.Y, ez.Z - o.Z]), y = res.toHeadVec(angleDeg, [ey.X - o.X, ey.Y - o.Y, ey.Z - o.Z]);
      u = [u[0], u[1], -u[2]]; y = [y[0], y[1], -y[2]];
      function nz(v) { var l = Math.sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]) || 1; return [v[0] / l, v[1] / l, v[2] / l]; }
      var e1 = nz(u), d = y[0] * e1[0] + y[1] * e1[1] + y[2] * e1[2], e2 = nz([y[0] - d * e1[0], y[1] - d * e1[1], y[2] - d * e1[2]]);
      var e3 = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]];
      return [e1, e2, e3];
    };
    res.toolAxis = function (angleDeg) { var o = pf(angleDeg, 0, 0, 0), t = pf(angleDeg, 0, 0, 1); return [t.X - o.X, t.Y - o.Y, t.Z - o.Z]; };
    res.issues.sort(function (x, y) { return SEV[y.sev] - SEV[x.sev]; });
    res.limits = limits;
    return res;
  }

  function fmtV(v) { return v === undefined || v === null || v === '' ? '(없음)' : (typeof v === 'number' ? String(r3(v)) : String(v)); }
  function alarmText(a) { return '#3000=' + a.code + ' ' + a.msg + ' (' + a.file + ' L' + a.line + ')'; }
  function countersFrom(programs) {
    var out = {};
    Object.keys(programs).forEach(function (n) {
      var t = String(programs[n]);
      var m;
      if (/O8813/.test(t) && (m = /#996=(\d+)/.exec(t))) out.c = +m[1];
      if (/O8713/.test(t) && (m = /#995=(\d+)/.exec(t))) out.f = +m[1];
    });
    return out;
  }

  KSim.toPart = toPart;
  KSim.toPartSiemens = toPartSiemens;
  KSim.headPose = headPose;
  KSim.HEAD_ANGLES = function (op) {
    var o = parseInt(op, 10); if (o === 60) return [90, 270]; if (o === 40 || o === 50) return [20, 340, 160, 180, 200, 229, 242, 250, 270, 288];
    var d = PROCS[String(o)]; return d && d.headAngles ? d.headAngles : [];   // 추가한 공정: 맞춘 헤드 각도 없음 → 헤드 숨김
  };
  KSim.registerProcess = registerProcess;
  KSim.processDef = processDef;
  KSim.toolKey = toolKey;
  KSim.toolInfo = toolInfo;
  KSim.setToolData = setToolData;
  KSim.parseCorrLine = parseCorrLine;
  KSim.diffRows = diffRows;
  KSim.tokenDiff = tokenDiff;
  KSim.compareCorrections = compareCorrections;
  KSim.analyze = analyze;
  KSim.procNames = procNames;
})(typeof window !== 'undefined' ? window : globalThis);
