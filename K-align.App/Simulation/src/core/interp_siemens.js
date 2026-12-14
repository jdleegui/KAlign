/* K-align 시뮬레이션: SINUMERIK(Siemens) 부분 해석기. OP50·OP60 의 메인 프로그램(OP50_THETA3_TGDI.SPF 등)을 실제 흐름대로 실행한다.
 * interp.js(Fanuc)와 같은 모양의 결과(steps, alarm, notes, vacant, usedFiles)를 만든다. model.js 는 두 해석기를 구분하지 않는다.
 *
 * 지원: 변수 대입(V_[n], 사용자 변수, 배열 CORR_X[n]), 식(+ - * / < > == <> >= <= AND OR NOT, ABS SQRT SIN COS ROUND TRUNC INT),
 *       G0/G1/G2/G3, G331/G332(탭), G90/G91, G54~G57·G505~G512(작업 좌표계 = A/B 각도 면), TRANS/ATRANS/ROT 중 TRANS,
 *       IF/ELSE/ENDIF, WHILE/ENDWHILE, FOR/ENDFOR, CASE..OF..GOTOF, GOTOF/GOTOB 라벨, 문자열 라벨 GOTOF "PH"<<변수,
 *       서브프로그램 호출(이름 또는 PROC 이름), P_G541/P_G441(보정 줄), RET/M17/M30, SETAL(알람), MSG(메시지).
 * 설비 내장 사이클(RET_TC, CHECK_WO 등)은 정의 파일이 없으면 실행하지 않고 notes 에 한 번만 남긴다(동작은 바꾸지 않는다). */
(function (root) {
  'use strict';
  var KSim = root.KSim = root.KSim || {};
  var MAX_STEPS = 300000, MAX_DEPTH = 24, MAX_ITER = 4000000;
  var HOLE_TAG = /(?:^|[\s(])((?:BT|T|F|B|E|N)\d+)\s*$/;
  var BUILTIN = { STOPRE: 1, SUPA: 1, FNORM: 1, FFWOF: 1, SOFT: 1, MSG: 1, SETAL: 1, CLT: 1, SPOS: 1, ENDIF: 1, TRC: 1 };
  var IGNORE_G = { 17: 1, 18: 1, 19: 1, 40: 1, 41: 1, 42: 1, 500: 1, 603: 1, 9: 1, 60: 1, 64: 1, 94: 1, 95: 1, 96: 1, 97: 1, 53: 1, 153: 1, 70: 1, 71: 1, 700: 1, 710: 1, 74: 1 };
  /* 작업 좌표계 번호 → 각도(A/B 축) 는 ZOS 프로그램이 정한다. 값은 ZOS 에서 읽는다. */
  var WCS_NAME = { 54: 1, 55: 2, 56: 3, 57: 4, 505: 5, 506: 6, 507: 7, 508: 8, 509: 9, 510: 10, 511: 11, 512: 12 };

  function num(v) { return v === null || v === undefined || isNaN(v) ? 0 : v; }

  /* ---------- 프로그램 파싱 ---------- */
  function parseProgram(name, text) {
    var raw = String(text).replace(/\r/g, '').split('\n'), lines = [], proc = null, labels = {};
    for (var i = 0; i < raw.length; i++) {
      var s = raw[i].replace(/^﻿/, ''), cm = '', p = s.indexOf(';');
      if (p >= 0) { cm = s.slice(p + 1).trim(); s = s.slice(0, p); }
      var code = s.trim();
      var m = /^PROC\s+([A-Za-z_][A-Za-z0-9_]*)\s*\(([^)]*)\)/i.exec(code);
      if (m && proc === null) { proc = { name: m[1].toUpperCase(), params: m[2].split(',').map(function (x) { var q = /(?:REAL|INT|BOOL|STRING|CHAR|AXIS|FRAME)\s*(?:\[[^\]]*\])?\s*([A-Za-z_][A-Za-z0-9_]*)/i.exec(x.trim()); return q ? q[1].toUpperCase() : ''; }) }; code = ''; }
      else if (/^PROC\s+[A-Za-z_]/i.test(code) && proc === null) { proc = { name: /^PROC\s+([A-Za-z0-9_]+)/i.exec(code)[1].toUpperCase(), params: [] }; code = ''; }
      var lm = /^([A-Za-z_][A-Za-z0-9_]*):\s*(.*)$/.exec(code);
      var label = null;
      if (lm && !/^(CASE|DEFAULT|DEF|IF|WHILE|FOR|ELSE)$/i.test(lm[1])) { label = lm[1].toUpperCase(); code = lm[2].trim(); }
      lines.push({ no: i + 1, code: code, comment: cm, label: label });
      if (label) labels[label] = lines.length - 1;
    }
    /* 블록 구조: IF/ELSE/ENDIF, WHILE/ENDWHILE, FOR/ENDFOR */
    var st = [], match = {};
    lines.forEach(function (l, idx) {
      var c = l.code.toUpperCase();
      if (/^IF\b/.test(c) && !/\bGOTO[FB]?\b/.test(c)) st.push({ t: 'IF', i: idx, els: -1 });
      else if (/^IF\b/.test(c)) { /* 한 줄 IF ... GOTOF */ }
      else if (/^ELSE\b/.test(c)) { for (var a = st.length - 1; a >= 0; a--) if (st[a].t === 'IF') { st[a].els = idx; break; } }
      else if (/^ENDIF\b/.test(c)) { for (var b = st.length - 1; b >= 0; b--) if (st[b].t === 'IF') { match[st[b].i] = { els: st[b].els, end: idx }; if (st[b].els >= 0) match[st[b].els] = { end: idx }; st.splice(b, 1); break; } }
      else if (/^WHILE\b/.test(c)) st.push({ t: 'WHILE', i: idx });
      else if (/^ENDWHILE\b/.test(c)) { for (var d = st.length - 1; d >= 0; d--) if (st[d].t === 'WHILE') { match[st[d].i] = { end: idx }; match[idx] = { start: st[d].i }; st.splice(d, 1); break; } }
      else if (/^FOR\b/.test(c)) st.push({ t: 'FOR', i: idx });
      else if (/^ENDFOR\b/.test(c)) { for (var e = st.length - 1; e >= 0; e--) if (st[e].t === 'FOR') { match[st[e].i] = { end: idx }; match[idx] = { start: st[e].i }; st.splice(e, 1); break; } }
    });
    var key = (proc ? proc.name : name.replace(/\.[A-Za-z]+$/, '').toUpperCase());
    return { name: name, key: key, proc: proc, lines: lines, labels: labels, match: match };
  }

  function ProgramSet(files) {
    this.byKey = {}; this.list = [];
    for (var n in files) { var p = parseProgram(n, files[n]); this.list.push(p); this.byKey[p.key] = p; var stem = n.replace(/\.[A-Za-z]+$/, '').toUpperCase(); if (!this.byKey[stem]) this.byKey[stem] = p; }
  }

  /* ---------- 토큰·식 ---------- */
  function tokenize(s) {
    var out = [], i = 0, m, rest;
    while (i < s.length) {
      var c = s[i];
      if (c === ' ' || c === '\t') { i++; continue; }
      rest = s.slice(i);
      if (c === '"') { var q = s.indexOf('"', i + 1); if (q < 0) q = s.length; out.push({ t: 's', v: s.slice(i + 1, q) }); i = q + 1; continue; }
      if ((m = /^(\d+\.?\d*(?:[Ee][-+]?\d+)?|\.\d+)/.exec(rest))) { out.push({ t: 'n', v: parseFloat(m[1]) }); i += m[1].length; continue; }
      if ((m = /^\$[A-Za-z_][A-Za-z0-9_]*/.exec(rest))) { out.push({ t: 'i', v: m[0].toUpperCase() }); i += m[0].length; continue; }
      if ((m = /^([XYZABCFSDHKIJ])(-?\d*\.?\d+)(?![A-Za-z_0-9])/.exec(rest))) { out.push({ t: 'i', v: m[1] }); out.push({ t: 'n', v: parseFloat(m[2]) }); i += m[0].length; continue; }
      if ((m = /^[A-Za-z_][A-Za-z0-9_]*/.exec(rest))) { out.push({ t: 'i', v: m[0].toUpperCase() }); i += m[0].length; continue; }
      if ((m = /^(<<|<>|>=|<=|==)/.exec(rest))) { out.push({ t: 'o', v: m[1] }); i += 2; continue; }
      out.push({ t: 'o', v: c }); i++;
    }
    return out;
  }

  function Eval(toks, ctx) { this.t = toks; this.i = 0; this.c = ctx; }
  Eval.prototype.peek = function () { return this.t[this.i]; };
  Eval.prototype.isOp = function (v) { var k = this.t[this.i]; return k && k.t === 'o' && k.v === v; };
  Eval.prototype.isId = function (v) { var k = this.t[this.i]; return k && k.t === 'i' && k.v === v; };
  Eval.prototype.expr = function () { return this.or(); };
  Eval.prototype.or = function () { var a = this.and(); while (this.isId('OR') || this.isId('XOR')) { var x = this.t[this.i++].v; var b = this.and(); a = x === 'OR' ? ((num(a) || num(b)) ? 1 : 0) : ((!!num(a)) !== (!!num(b)) ? 1 : 0); } return a; };
  Eval.prototype.and = function () { var a = this.cmp(); while (this.isId('AND')) { this.i++; var b = this.cmp(); a = (num(a) && num(b)) ? 1 : 0; } return a; };
  Eval.prototype.cmp = function () {
    var a = this.cat(); var k = this.t[this.i];
    while (k && k.t === 'o' && (k.v === '==' || k.v === '<>' || k.v === '<' || k.v === '>' || k.v === '>=' || k.v === '<=')) {
      this.i++; var b = this.cat();
      var x = (typeof a === 'string' || typeof b === 'string') ? a : num(a), y = (typeof a === 'string' || typeof b === 'string') ? b : num(b);
      if (typeof a !== 'string' && typeof b !== 'string') { a = k.v === '==' ? (Math.abs(x - y) < 1e-9) : k.v === '<>' ? (Math.abs(x - y) >= 1e-9) : k.v === '<' ? x < y : k.v === '>' ? x > y : k.v === '>=' ? x >= y - 1e-9 : x <= y + 1e-9; }
      else a = k.v === '==' ? (String(x) === String(y)) : k.v === '<>' ? (String(x) !== String(y)) : false;
      a = a ? 1 : 0; k = this.t[this.i];
    }
    return a;
  };
  Eval.prototype.cat = function () { var a = this.add(); while (this.isOp('<<')) { this.i++; var b = this.add(); a = String(typeof a === 'number' ? fmtNum(a) : a) + String(typeof b === 'number' ? fmtNum(b) : b); } return a; };
  Eval.prototype.add = function () {
    var a = this.mul();
    for (;;) { if (this.isOp('+')) { this.i++; a = num(a) + num(this.mul()); } else if (this.isOp('-')) { this.i++; a = num(a) - num(this.mul()); } else return a; }
  };
  Eval.prototype.mul = function () {
    var a = this.un();
    for (;;) {
      if (this.isOp('*')) { this.i++; a = num(a) * num(this.un()); }
      else if (this.isOp('/')) { this.i++; var d = num(this.un()); a = d === 0 ? 0 : num(a) / d; }
      else if (this.isId('DIV')) { this.i++; var d2 = num(this.un()); a = d2 === 0 ? 0 : Math.trunc(num(a) / d2); }
      else if (this.isId('MOD')) { this.i++; var d3 = num(this.un()); a = d3 === 0 ? 0 : num(a) % d3; }
      else return a;
    }
  };
  Eval.prototype.un = function () {
    if (this.isOp('-')) { this.i++; return -num(this.un()); }
    if (this.isOp('+')) { this.i++; return this.un(); }
    if (this.isId('NOT')) { this.i++; return num(this.un()) ? 0 : 1; }
    return this.prim();
  };
  Eval.prototype.args = function () {
    var out = []; if (!this.isOp('(')) return out; this.i++;
    if (this.isOp(')')) { this.i++; return out; }
    for (;;) { out.push(this.expr()); if (this.isOp(',')) { this.i++; continue; } break; }
    if (this.isOp(')')) this.i++; return out;
  };
  Eval.prototype.prim = function () {
    var k = this.t[this.i]; if (!k) throw new Error('식이 끝났습니다');
    if (k.t === 'n') { this.i++; return k.v; }
    if (k.t === 's') { this.i++; return k.v; }
    if (k.t === 'o' && k.v === '(') { this.i++; var v = this.expr(); if (this.isOp(')')) this.i++; return v; }
    if (k.t === 'o' && k.v === '=') { throw new Error("'=' 위치가 올바르지 않습니다"); }
    if (k.t === 'i') {
      this.i++; var id = k.v;
      var fn = { ABS: Math.abs, SQRT: Math.sqrt, SIN: function (x) { return Math.sin(x * Math.PI / 180); }, COS: function (x) { return Math.cos(x * Math.PI / 180); }, TAN: function (x) { return Math.tan(x * Math.PI / 180); }, ATAN2: null, ROUND: Math.round, TRUNC: Math.trunc, INT: Math.trunc, POT: function (x) { return x * x; }, SQR: function (x) { return x * x; }, DC: function (x) { return x; }, AC: function (x) { return x; }, IC: function (x) { return x; } }[id];
      if (fn !== undefined && this.isOp('(')) { var a = this.args(); return fn(num(a[0])); }
      if (id === 'ATAN2' && this.isOp('(')) { var b = this.args(); return Math.atan2(num(b[0]), num(b[1])) * 180 / Math.PI; }
      if (id === 'INDEX' && this.isOp('(')) { var c = this.args(); var pos = String(c[0] === undefined ? '' : c[0]).indexOf(String(c[1] === undefined ? '' : c[1])); return pos; }
      if (id === 'TRUE') return 1; if (id === 'FALSE') return 0;
      return this.c.getVar(id, this);
    }
    throw new Error('식을 읽을 수 없습니다: ' + k.v);
  };
  function fmtNum(v) { return v === Math.round(v) ? String(Math.round(v)) : String(v); }

  /* ---------- 실행기 ---------- */
  /* opts: { main: 프로그램 이름(키), settings: { machine:{vars,toolGaugeFromNominal}, aAxis:'A'|'B' } } */
  function run(progs, opts) {
    opts = opts || {};
    var machine = (opts.settings || {}).machine || {}, axisName = (opts.settings || {}).aAxis || 'A';
    var vars = {}, vacant = {}, steps = [], notes = [], noteSeen = {}, stack = [], visit = {}, iter = 0, usedFiles = {};
    var res = { steps: steps, alarm: null, notes: notes, vacant: vacant, vars: vars, usedFiles: usedFiles };
    var st0 = (opts.settings || {}).start || { x: 0, y: 0, z: 0 };   // 시작 위치 = 공구교환 위치(설비가 RET_TC 로 돌아가 있는 곳). 없으면 0,0,0
    var S = { x: st0.x || 0, y: st0.y || 0, z: st0.z || 0, a: 0, abs: true, mode: 0, wcs: 54, tool: 0, pend: 0, s: 0, f: 0, spin: 0, cool: 0, cyc: null, trans: [0, 0, 0], tcount: 0 };
    var uifr = {};           // 작업 좌표계(G54..) 별 오프셋. ZOS 가 만든 값을 읽는다
    var frameAng = {};       // 작업 좌표계 → 각도

    var seeds = machine.vars || {}; for (var sk in seeds) vars[String(sk).toUpperCase()] = seeds[sk];
    if (vars['$A_INA[1]'] === undefined) vars['$A_INA[1]'] = 1;
    if (vars['V_[501]'] === undefined) vars['V_[501]'] = 0;

    function note(msg, frame, line) { if (noteSeen[msg]) return; noteSeen[msg] = 1; notes.push({ file: frame ? frame.prog.name : '', line: line ? line.no : 0, msg: msg }); }
    function pushStep(o, frame, line) {
      o.file = frame.prog.name; o.line = line ? line.no : 0; o.depth = stack.length;
      var key = o.file + ':' + o.line; visit[key] = (visit[key] || 0) + 1; o.key = key + '#' + visit[key];
      o.st = { t: S.tool, s: S.spin ? S.s : 0, f: S.f, b: S.a, wcs: S.wcs, off: S.trans.slice(), g54: S.trans.slice(), proc: num(vars['MCODEH33']), cool: S.cool, spin: S.spin };
      steps.push(o); if (steps.length > MAX_STEPS) throw new Error('실행 단계가 너무 많습니다(무한 반복 의심)');
      return o;
    }
    /* interp.js 와 같은 규칙: opts.settings.softAlarms 가 있으면 설비 검사 알람(보정 줄 한도·SETAL)은 기록하고 계속 실행한다.
     * 라벨을 찾지 못함·호출 깊이 초과·해석 오류처럼 실행이 불가능한 오류는 항상 멈춘다. */
    var soft = (opts.settings || {}).softAlarms || null; res.softAlarms = [];
    function fail(code, msg, frame, line) {
      var info = { code: code, msg: msg, file: frame.prog.name, line: line ? line.no : 0, stack: stack.map(function (f) { return f.prog.name; }) };
      if (soft && soft.hard !== undefined && code !== 14000 && code !== 5 && code !== 9000 && code !== 9001) { res.softAlarms.push(info); pushStep({ k: 'soft', alarm: info }, frame, line); return null; }
      res.alarm = info;
      pushStep({ k: 'alarm', alarm: res.alarm }, frame, line); throw { alarmStop: true };
    }

    var ctxBase = {
      getVar: function (id, ev) {
        var frame = stack[stack.length - 1], name = id;
        if (ev.isOp('[')) {
          ev.i++; var ix = Math.round(num(ev.expr()));
          if (id === '$P_UIFR' && ev.isOp(',')) { /* $P_UIFR[n,X,FI] : n 번 작업 좌표계의 미세 오프셋 */
            ev.i++; var axk = ev.t[ev.i] ? ev.t[ev.i].v : 'X'; ev.i++; if (ev.isOp(',')) { ev.i++; ev.i++; } if (ev.isOp(']')) ev.i++;
            var fo = uifr[ix] || [0, 0, 0]; return axk === 'X' ? fo[0] : axk === 'Y' ? fo[1] : fo[2];
          }
          if (ev.isOp(']')) ev.i++; name = id + '[' + ix + ']';
        }
        else if (ev.isOp('(') && false) { /* 함수형 호출은 위에서 처리 */ }
        if (frame && frame.loc.hasOwnProperty(name)) return frame.loc[name];
        if (vars.hasOwnProperty(name)) return vars[name];
        if (name === 'APP') return num(vars.APP === undefined ? 4 : vars.APP);
        if (name === 'TAO' || name === 'MCODEH33' || name === 'MCODEH30' || name === 'NREP') return 0;
        vacant[name] = (vacant[name] || 0) + 1; return 0;
      }
    };
    function varName(toks, i) { /* 대입 대상 이름(배열 인덱스는 값으로 계산) */
      var id = toks[i].v, name = id, j = i + 1;
      if (toks[j] && toks[j].t === 'o' && toks[j].v === '[') {
        var sub = [], depth = 0; j++;
        while (j < toks.length) { var q = toks[j]; if (q.t === 'o' && q.v === '[') depth++; if (q.t === 'o' && q.v === ']') { if (depth === 0) break; depth--; } sub.push(q); j++; }
        var ev = new Eval(sub, ctxBase); name = id + '[' + Math.round(num(ev.expr())) + ']'; j++;
      }
      return { name: name, next: j };
    }
    function evalToks(toks) { var ev = new Eval(toks, ctxBase); var v = ev.expr(); if (ev.i < toks.length) throw new Error('식 끝에 남는 글자: ' + toks[ev.i].v); return v; }
    function setVar(name, val, frame) {
      if (frame.loc.hasOwnProperty(name)) frame.loc[name] = val; else vars[name] = val;
    }

    function execLine(frame, line) {
      var code = line.code; if (!code) return null;
      var toks = tokenize(code), first = toks[0] && toks[0].t === 'i' ? toks[0].v : '', k;
      var up = code.toUpperCase();

      /* ----- 제어문 ----- */
      if (first === 'IF') {
        var gi = -1; for (k = 1; k < toks.length; k++) if (toks[k].t === 'i' && /^GOTO[FB]?$|^GOTOF$|^GOTOB$/.test(toks[k].v)) { gi = k; break; }
        var cond = evalToks(toks.slice(1, gi < 0 ? toks.length : gi));
        if (gi >= 0) { if (num(cond)) return jump(frame, line, toks.slice(gi)); return null; }
        var mt = frame.prog.match[frame.idx];
        if (!num(cond)) { if (mt && mt.els >= 0) frame.idx = mt.els; else if (mt) frame.idx = mt.end; }
        return null;
      }
      if (first === 'ELSE') { var me = frame.prog.match[frame.idx]; if (me) frame.idx = me.end; return null; }
      if (first === 'ENDIF') return null;
      if (first === 'WHILE') { var mw = frame.prog.match[frame.idx]; var cw = evalToks(toks.slice(1)); if (!num(cw) && mw) frame.idx = mw.end; return null; }
      if (first === 'ENDWHILE') { var ms = frame.prog.match[frame.idx]; if (ms) frame.idx = ms.start - 1; return null; }
      if (first === 'FOR') {
        var mf = frame.prog.match[frame.idx], nm = varName(toks, 1), to = -1;
        for (k = nm.next; k < toks.length; k++) if (toks[k].t === 'i' && toks[k].v === 'TO') { to = k; break; }
        var start = evalToks(toks.slice(nm.next + 1, to)), end = evalToks(toks.slice(to + 1));
        var key = 'FOR@' + frame.prog.key + ':' + frame.idx; var cur = frame.loops[key];
        if (cur === undefined) cur = start; else cur += 1;
        if (cur > end) { delete frame.loops[key]; if (mf) frame.idx = mf.end; return null; }
        frame.loops[key] = cur; setVar(nm.name, cur, frame); return null;
      }
      if (first === 'ENDFOR') { var mfe = frame.prog.match[frame.idx]; if (mfe) frame.idx = mfe.start - 1; return null; }
      if (first === 'CASE') {
        var of = -1; for (k = 1; k < toks.length; k++) if (toks[k].t === 'i' && toks[k].v === 'OF') { of = k; break; }
        var sel = evalToks(toks.slice(1, of)); var gk = -1; for (k = of; k < toks.length; k++) if (toks[k].t === 'i' && /^GOTO[FB]$/.test(toks[k].v)) { gk = k; break; }
        var want = evalToks(toks.slice(of + 1, gk));
        if (num(sel) === num(want)) return jump(frame, line, toks.slice(gk));
        return null;
      }
      if (first === 'DEFAULT') return jump(frame, line, toks.slice(1));
      if (first === 'GOTOF' || first === 'GOTOB' || first === 'GOTO') return jump(frame, line, toks);
      if (first === 'DEF') { for (k = 2; k < toks.length; k++) { if (toks[k].t === 'i' && !/^(REAL|INT|BOOL|STRING|CHAR|AXIS|FRAME|VAR)$/.test(toks[k].v) && !(toks[k - 1].t === 'o' && toks[k - 1].v === '[')) { var d = varName(toks, k); var nxt = toks[d.next]; var dv = 0; if (nxt && nxt.t === 'o' && nxt.v === '=') { var e2 = d.next + 1, e3 = e2; while (e3 < toks.length && !(toks[e3].t === 'o' && toks[e3].v === ',')) e3++; dv = evalToks(toks.slice(e2, e3)); k = e3; } else k = d.next - 1; frame.loc[d.name] = dv; } } return null; }
      if (first === 'EXTERN') return null;
      if (first === 'RET' || first === 'M17' || first === 'M30' || first === 'M2' || first === 'M02') { return { k: first === 'RET' || first === 'M17' ? 'ret' : 'end' }; }
      if (first === 'MSG') return null;
      if (first === 'SETAL') { var ag = toks.slice(1); var a0 = []; var depth = 0, cur2 = []; ag.forEach(function (t) { if (t.t === 'o' && t.v === '(') { depth++; if (depth === 1) return; } if (t.t === 'o' && t.v === ')') { depth--; if (depth === 0) return; } if (depth === 1 && t.t === 'o' && t.v === ',') { a0.push(cur2); cur2 = []; return; } cur2.push(t); }); a0.push(cur2); var code2 = Math.round(num(evalToks(a0[0]))); var msg = a0[1] ? String(evalToks(a0[1])) : '알람'; fail(code2, msg, frame, line); }
      if (first === 'STOPRE' || first === 'SUPA' || first === 'FNORM' || first === 'FFWOF' || first === 'SOFT') return null;

      /* ----- 프레임 대수: $P_UIFR[n]=…:CFINE(X,dx,Y,dy,Z,dz) → 작업 좌표계 n 의 미세 오프셋만 읽는다 ----- */
      if (/^\$P_UIFR\[/.test(up)) {
        var fm = /^\$P_UIFR\[(\d+)\]\s*=/.exec(up);
        var cf = /CFINE\s*\(([^)]*)\)/.exec(code);
        if (fm && cf) {
          var parts = cf[1].split(','), o = [0, 0, 0];
          for (var pi = 0; pi + 1 < parts.length; pi += 2) { var axn = parts[pi].trim().toUpperCase(); var ix = axn === 'X' ? 0 : axn === 'Y' ? 1 : axn === 'Z' ? 2 : -1; if (ix >= 0) o[ix] = num(evalToks(tokenize(parts[pi + 1]))); }
          uifr[+fm[1]] = o;
        }
        var rm = /CROT\s*\(\s*([XYZ])\s*,\s*(-?[\d.]+)\s*\)\s*:[^:]*:\s*CROT/i.exec(code);
        if (rm) frameAng[+fm[1]] = Math.abs(parseFloat(rm[2]));
        return null;
      }
      if (/^[A-Z_][A-Z0-9_]*\s*=\s*DEF_POS\[/.test(up) || /^(DE_MACH_AX1|DE_POS_\d+):?$/.test(up)) return null;
      /* ----- 한 줄에 대입이 여러 개: 'CORR_X[1]=0 CORR_Y[1]=0 CORR_Z[1]=-0.15' ----- */
      if (toks[0] && toks[0].t === 'i' && /^[A-Z_][A-Z0-9_]*$/.test(first) && !/^(G\d|M\d|T\d|TRANS|ATRANS|IF|WHILE|FOR|DEF|CASE|P_G)/.test(first)) {
        var asg = splitAssignments(toks);
        if (asg && asg.length > 1) { asg.forEach(function (a) { var tn2 = varName(a, 0); var v2 = evalToks(a.slice(tn2.next + 1)); setVar(tn2.name, v2, frame); }); return null; }
      }
      /* ----- 배열 초기화: NAME[n]=SET(a,b,c) → NAME[n], NAME[n+1], NAME[n+2] ----- */
      var sm = /^([A-Za-z_][A-Za-z0-9_]*)\s*\[\s*(\d+)\s*\]\s*=\s*SET\s*\((.*)\)\s*$/i.exec(code);
      if (sm) {
        var base = parseInt(sm[2], 10), items = sm[3].split(',');
        items.forEach(function (it, ix) { var vv = it.trim() === '' ? 0 : evalToks(tokenize(it)); setVar(sm[1].toUpperCase() + '[' + (base + ix) + ']', vv, frame); });
        return null;
      }
      /* ----- 대입 ----- */
      if (toks[0] && toks[0].t === 'i' && !/^G\d+$|^M\d+$/.test(first)) {
        var tn = varName(toks, 0), nt = toks[tn.next];
        if (nt && nt.t === 'o' && nt.v === '=' && !/^(G\d|X|Y|Z|A|B|C|F|S|T|D|H|M)$/.test(first) || (nt && nt.t === 'o' && nt.v === '=' && /^(MCODEH|TAO|NREP|A_ANG|B_ANG)/.test(first))) {
          var val = evalToks(toks.slice(tn.next + 1)); setVar(tn.name, val, frame);
          if (tn.name === 'A_ANG' || tn.name === 'B_ANG') S.angTarget = val;
          return null;
        }
        if (first === 'TRANS' || first === 'ATRANS') return trans(toks, frame, line, first === 'ATRANS');
        if (first === 'P_G541' || first === 'P_G441') return corrLine(frame, line, toks, first === 'P_G541');
        if (/^T\d+$/.test(first) && !toks[1]) { S.pend = parseInt(first.slice(1), 10); return null; }
      }
      /* ----- 이동 블록 ----- */
      if (isMotion(toks)) return motion(frame, line, toks);
      /* ----- 호출 ----- */
      if (toks[0] && toks[0].t === 'i') return call(frame, line, toks, false);
      return null;
    }

    /* 토큰열을 '이름[..]=식' 단위로 나눈다. 식 안에서 새 대입이 시작되는 지점(식별자 [ ... ] = )을 경계로 삼는다. */
    function splitAssignments(toks) {
      var starts = [], i = 0, d = 0;
      for (i = 0; i < toks.length; i++) {
        var t = toks[i]; if (t.t === 'o' && (t.v === '(' || t.v === '[')) d++; else if (t.t === 'o' && (t.v === ')' || t.v === ']')) d--;
        if (d !== 0 || t.t !== 'i') continue;
        var j = i + 1; if (toks[j] && toks[j].t === 'o' && toks[j].v === '[') { var dd = 0; while (j < toks.length) { if (toks[j].v === '[') dd++; if (toks[j].v === ']') { dd--; if (dd === 0) { j++; break; } } j++; } }
        if (toks[j] && toks[j].t === 'o' && toks[j].v === '=' && !(toks[j + 1] && toks[j + 1].v === '=')) starts.push(i);
      }
      if (!starts.length || starts[0] !== 0) return null;
      var out = []; for (var q = 0; q < starts.length; q++) out.push(toks.slice(starts[q], q + 1 < starts.length ? starts[q + 1] : toks.length));
      return out;
    }
    function isMotion(toks) { for (var i = 0; i < toks.length; i++) { var t = toks[i]; if (t.t === 'i' && /^(G\d+|M\d+|X|Y|Z|A|B|C|F|S|T|D|SPOS|K)$/.test(t.v)) return true; if (t.t === 'i' && /^(G|M|X|Y|Z|A|B)\d*(\.\d+)?$/.test(t.v)) return true; if (t.t === 'i' && /^T\d+$/.test(t.v)) return true; } return false; }

    function jump(frame, line, toks) {
      var dir = toks[0].v, ix = 1, lab;
      if (toks[ix] && toks[ix].t === 's') { lab = toks[ix].v; ix++; while (toks[ix] && toks[ix].t === 'o' && toks[ix].v === '<<') { var e = evalToks([toks[ix + 1]]); lab += (typeof e === 'number' ? fmtNum(e) : e); ix += 2; } }
      else { var q = []; for (; ix < toks.length; ix++) q.push(toks[ix]); var ev = new Eval(q, ctxBase); lab = labelOf(q, ev); }
      lab = String(lab).toUpperCase();
      var at = frame.prog.labels[lab];
      if (at === undefined) fail(14000, "라벨 '" + lab + "' 을(를) 찾을 수 없습니다(" + dir + ")", frame, line);
      frame.idx = at - 1; return null;
    }
    function labelOf(q) {
      /* GOTOF LABEL  /  GOTOF "PH"<<MCODEH33  /  GOTOF LABEL<<VAR */
      var s = '', i = 0;
      while (i < q.length) { var t = q[i]; if (t.t === 's') s += t.v; else if (t.t === 'i') { if (i > 0 && q[i - 1].t === 'o' && q[i - 1].v === '<<') { var v = ctxBase.getVar(t.v, new Eval(q.slice(i + 1), ctxBase)); s += typeof v === 'number' ? fmtNum(v) : v; } else s += t.v; } else if (t.t === 'n') s += fmtNum(t.v); i++; }
      return s;
    }

    function trans(toks, frame, line, add) {
      var t = add ? S.trans.slice() : [0, 0, 0], i = 1;
      while (i < toks.length) {
        var ax = toks[i] && toks[i].v; if (ax !== 'X' && ax !== 'Y' && ax !== 'Z') { i++; continue; }
        if (!(toks[i + 1] && toks[i + 1].v === '=')) { i++; continue; }
        var j = i + 2; while (j < toks.length && !(toks[j].t === 'i' && /^(X|Y|Z)$/.test(toks[j].v) && toks[j + 1] && toks[j + 1].v === '=')) j++;
        var v = evalToks(toks.slice(i + 2, j)); var ix = ax === 'X' ? 0 : ax === 'Y' ? 1 : 2; t[ix] = add ? t[ix] + v : v; i = j;
      }
      S.trans = t; pushStep({ k: 'g10', g10: { p: 0, v: t.slice() }, g: [], m: [], w: {} }, frame, line); return null;
    }

    function motion(frame, line, toks) {
      var gs = [], ms = [], w = {}, i = 0, tag = HOLE_TAG.exec(line.comment || '') ? HOLE_TAG.exec(line.comment)[1] : '';
      var callName = null;
      while (i < toks.length) {
        var t = toks[i], id = t.t === 'i' ? t.v : '';
        var gm = /^G(\d+)$/.exec(id), mm = /^M(\d+)$/.exec(id);
        if (gm) { gs.push(parseInt(gm[1], 10)); i++; continue; }
        if (mm) { ms.push(parseInt(mm[1], 10)); i++; if (toks[i] && toks[i].v === '(') { var d = 0, st = i; while (i < toks.length) { if (toks[i].v === '(') d++; if (toks[i].v === ')') { d--; if (d === 0) { i++; break; } } i++; } w.Marg = evalToks(toks.slice(st + 1, i - 1)); } continue; }
        if (/^(CLT|SPOS)$/.test(id)) { i++; if (toks[i] && toks[i].v === '=') i++; if (toks[i] && toks[i].t === 'n') i++; else if (toks[i] && toks[i].t === 'i' && id === 'CLT') { w.pendTool = toks[i].v; i++; } continue; }
        if (/^T\d+$/.test(id)) { w.T = parseInt(id.slice(1), 10); i++; continue; }
        var ax = /^(X|Y|Z|A|B|C|F|S|D|H|K|I|J|R)$/.exec(id);
        if (ax) {
          var L = ax[1]; i++; var hasEq = toks[i] && toks[i].t === 'o' && toks[i].v === '='; if (hasEq) i++;
          var j = i, depth = 0;
          if (toks[j] && toks[j].t === 'o' && toks[j].v === '(') { do { if (toks[j].v === '(') depth++; if (toks[j].v === ')') depth--; j++; } while (j < toks.length && depth > 0); }
          else if (hasEq) { /* X=식 : 다음 단어(축/G/M 문자 + = 또는 숫자)가 나오기 전까지 */ while (j < toks.length && !(toks[j].t === 'i' && /^(X|Y|Z|A|B|C|F|S|D|H|K|I|J|R|G\d+|M\d+|T\d+|CLT|SPOS)$/.test(toks[j].v) && (j + 1 >= toks.length || toks[j + 1].v === '=' || toks[j + 1].t === 'n' || toks[j + 1].v === '(' || toks[j + 1].v === '-') && !(toks[j - 1] && toks[j - 1].t === 'o' && /^[-+*\/(<>=,]$/.test(toks[j - 1].v)))) j++; }
          else { if (toks[j] && toks[j].t === 'o' && toks[j].v === '-') j++; if (toks[j]) j++; }
          var v = evalToks(toks.slice(i, j)); w[L] = v; i = j; continue;
        }
        var dc = /^(DC|AC|IC)$/.exec(id); if (dc) { i++; continue; }
        if (id) { if (!callName) callName = id; i++; continue; }
        i++;
      }
      if (callName && !gs.length && !ms.length && !Object.keys(w).length) return call(frame, line, toks, false);
      return block(frame, line, gs, ms, w, tag);
    }

    function block(frame, line, gs, ms, w, tag) {
      var step = { k: 'blk', tag: tag, g: gs.slice(), m: ms.slice(), w: w };
      if (ms.indexOf(6) >= 0) { S.tool = w.T !== undefined ? w.T : S.pend; step.toolChange = S.tool; if (w.Marg !== undefined) S.a = num(w.Marg); }
      if (w.T !== undefined && ms.indexOf(6) < 0) S.pend = w.T;
      if (w.S !== undefined) S.s = w.S; if (w.F !== undefined) S.f = w.F;
      ms.forEach(function (m) { if (m === 3 || m === 4) S.spin = m; else if (m === 5) S.spin = 0; else if (m === 7 || m === 8) S.cool = m; else if (m === 9) S.cool = 0; });
      var dwell = false, cyc331 = false, cyc332 = false, fixedPt = false;
      gs.forEach(function (g) {
        if (g === 90) S.abs = true; else if (g === 91) S.abs = false;
        else if (WCS_NAME[g] !== undefined) S.wcs = g;
        else if (g === 4) dwell = true;
        else if (g >= 0 && g <= 3) { S.mode = g; S.cyc = null; }
        else if (g === 331) cyc331 = true; else if (g === 332) cyc332 = true;
        else if (g === 75) fixedPt = true;   // G75 FP=n: 기계 고정점으로 이동. 적힌 축(X0 Y0 Z0)은 값이 아니라 어떤 축이 가는지를 뜻한다
        else if (!IGNORE_G[g]) note('해석하지 않는 G' + g + ' (동작에 반영하지 않음)', frame, line);
      });
      if (w.A !== undefined) S.a = num(w.A);
      if (w.B !== undefined) S.a = num(w.B);
      if (dwell) { step.k = 'dwell'; pushStep(step, frame, line); return null; }
      var from = [S.x, S.y, S.z, S.a], segs = [];
      if (fixedPt) {   // 고정점 = 공구교환 위치(시작 위치). Z 먼저, 그다음 X/Y
        if (w.Z !== undefined && S.z !== st0.z) { S.z = st0.z; segs.push({ p: [S.x, S.y, S.z, S.a], cut: false }); }
        if ((w.X !== undefined && S.x !== st0.x) || (w.Y !== undefined && S.y !== st0.y)) { if (w.X !== undefined) S.x = st0.x; if (w.Y !== undefined) S.y = st0.y; segs.push({ p: [S.x, S.y, S.z, S.a], cut: false }); }
        if (segs.length) { step.k = 'move'; step.from = from; step.segs = segs; step.mode = 0; step.tc = true; }
        pushStep(step, frame, line); return null;
      }
      var hasAxis = ['X', 'Y', 'Z', 'A', 'B'].some(function (a) { return w[a] !== undefined; });
      function tgt() { var t = { x: S.x, y: S.y, z: S.z }; if (w.X !== undefined) t.x = S.abs ? w.X : t.x + w.X; if (w.Y !== undefined) t.y = S.abs ? w.Y : t.y + w.Y; if (w.Z !== undefined) t.z = S.abs ? w.Z : t.z + w.Z; return t; }
      if (cyc331 || cyc332) { var tz = tgt(); segs.push({ p: [S.x, S.y, tz.z, S.a], cut: true }); S.z = tz.z; step.cycle = cyc331 ? 331 : 332; }
      else if ((S.mode === 2 || S.mode === 3) && hasAxis) {
        var e = tgt(), I = num(w.I), J = num(w.J), cx = from[0] + I, cy = from[1] + J, r = Math.sqrt(I * I + J * J);
        if (!r && w.CR) r = num(w.CR);
        var a0 = Math.atan2(from[1] - cy, from[0] - cx), a1 = Math.atan2(e.y - cy, e.x - cx), ccw = S.mode === 3, da = a1 - a0;
        if (Math.abs(e.x - from[0]) < 1e-9 && Math.abs(e.y - from[1]) < 1e-9) da = ccw ? 2 * Math.PI : -2 * Math.PI; else if (ccw) { while (da <= 1e-9) da += 2 * Math.PI; } else { while (da >= -1e-9) da -= 2 * Math.PI; }
        var n = Math.max(8, Math.ceil(Math.abs(da) / (Math.PI / 24)));
        for (var q = 1; q <= n; q++) { var an = a0 + da * q / n; segs.push({ p: [cx + r * Math.cos(an), cy + r * Math.sin(an), from[2] + (e.z - from[2]) * q / n, S.a], cut: true }); }
        S.x = e.x; S.y = e.y; S.z = e.z;
      } else if (hasAxis) { var t2 = tgt(); S.x = t2.x; S.y = t2.y; S.z = t2.z; segs.push({ p: [S.x, S.y, S.z, S.a], cut: S.mode === 1 }); }
      if (segs.length) { step.k = 'move'; step.from = from; step.segs = segs; step.mode = step.cycle || S.mode; }
      pushStep(step, frame, line); return null;
    }

    /* P_G541(좌표계) / P_G441(개별) 보정 줄.
     * 변수 쓰기는 P_G541.SPF / P_G441.SPF 와 같다: V_[시작변수+0..2] = X,Y,Z (좌표계는 +3,+4 = B,A 허용값).
     * 오차 한도는 정의 파일의 고정값(0.9) 대신 보정 줄의 E(2번째/4번째 인자)로 판정한다.
     * 정의 파일은 OP60 폴더에만 있고 OP50 폴더에는 없어서, 같은 줄 형식으로 두 공정이 공용으로 쓰는 것으로 본다. */
    function corrLine(frame, line, toks, isCoord) {
      var args = [], d = 0, cur = [], i;
      for (i = 1; i < toks.length; i++) { var t = toks[i]; if (t.t === 'o' && t.v === '(') { d++; if (d === 1) continue; } if (t.t === 'o' && t.v === ')') { d--; if (d === 0) break; } if (d === 1 && t.t === 'o' && t.v === ',') { args.push(cur); cur = []; continue; } cur.push(t); }
      args.push(cur);
      var a = args.map(function (x) { if (!x.length) return 0; if (x.length === 1 && x[0].t === 's') return x[0].v; return evalToks(x); });
      var seq = a[0], er, vr, stepN, X, Y, Z, label;
      if (isCoord) { er = a[1]; vr = a[2]; stepN = a[3]; X = a[4]; Y = a[5]; Z = a[6]; label = 'W' + seq; }
      else { er = a[3]; vr = a[4]; stepN = a[5]; X = a[6]; Y = a[7]; Z = a[8]; label = 'W' + seq + ' H' + a[1]; }
      if (!seq || !er || !vr || !stepN) fail(isCoord ? 69542 : 69442, 'FAULT ' + (isCoord ? 'WORK COORDINATE' : 'HOLE OFFSET') + ' NULL (' + label + ')', frame, line);
      if (seq < 1000 || seq > 1599) fail(isCoord ? 69543 : 69443, 'FAULT RANGE (' + label + ')', frame, line);
      if (vr < 500 || vr > 999) fail(isCoord ? 69543 : 69443, 'FAULT RANGE_VARIABLE (' + label + ')', frame, line);
      var vals = [X, Y, Z], nm = ['X', 'Y', 'Z'], n = Math.min(stepN, 3);
      for (var q = 0; q < n; q++) {
        var abs = Math.abs(num(vals[q]));
        if (abs >= num(er)) fail(isCoord ? 69545 : 69445, 'FAULT ERROR TOLERANCE ' + nm[q] + '-AXIS (' + label + ': ' + vals[q] + ' >= E' + er + ')', frame, line);
        vars['V_[' + (vr + q) + ']'] = num(vals[q]);
      }
      if (isCoord) { vars['V_[996]'] = num(vars['V_[996]']) - 1; vars['V_[' + (vr + 3) + ']'] = 0.001; vars['V_[' + (vr + 4) + ']'] = 0.001; }
      else vars['V_[995]'] = num(vars['V_[995]']) - 1;
      usedFiles[isCoord ? 'P_G541(보정 줄)' : 'P_G441(보정 줄)'] = true;
      return null;
    }

    /* RET_TC(RETURN TOOL CHANGE POS): 설비 내장 사이클이라 정의 파일이 없다. 공구교환 위치(opts.settings.start)로 돌아가는 급송으로 본다.
     * 공작물과 부딪히지 않게 Z 를 먼저 올린 뒤 X/Y 를 옮긴다. 이미 그 위치면 이동 없음. */
    function tcReturn(frame, line) {
      var step = { k: 'blk', tag: '', g: [0], m: [], w: {} }, from = [S.x, S.y, S.z, S.a], segs = [];
      if (S.z !== st0.z) { S.z = st0.z; segs.push({ p: [S.x, S.y, S.z, S.a], cut: false }); }
      if (S.x !== st0.x || S.y !== st0.y) { S.x = st0.x; S.y = st0.y; segs.push({ p: [S.x, S.y, S.z, S.a], cut: false }); }
      if (segs.length) { step.k = 'move'; step.from = from; step.segs = segs; step.mode = 0; step.tc = true; }
      pushStep(step, frame, line);
    }

    var DEFINED_CALLS = null;
    function call(frame, line, toks, isCorr) {
      var name = toks[0].v;
      if (BUILTIN[name]) return null;
      var args = [];
      if (toks[1] && toks[1].t === 'o' && toks[1].v === '(') {
        var d = 0, cur = [], i;
        for (i = 1; i < toks.length; i++) { var t = toks[i]; if (t.t === 'o' && t.v === '(') { d++; if (d === 1) continue; } if (t.t === 'o' && t.v === ')') { d--; if (d === 0) break; } if (d === 1 && t.t === 'o' && t.v === ',') { args.push(cur); cur = []; continue; } cur.push(t); }
        args.push(cur);
      }
      var prog = progs.byKey[name];
      if (isCorr && !prog) prog = progs.byKey[name];
      if (!prog && name === 'RET_TC') { tcReturn(frame, line); return null; }
      if (!prog) {
        if (/^(RET_TC|CHECK_WO|TOOL_LENGTH_CHECK|TOOL_CHECK|RET_[A-Z_]+)$/.test(name) || true) note(name + ' 는 설비 내장 사이클이라 이 PC 에 정의가 없어 실행하지 못했습니다. 이 호출의 동작은 시뮬레이션에 없습니다.', frame, line);
        return null;
      }
      if (stack.length >= MAX_DEPTH) fail(5, '호출 깊이 초과', frame, line);
      var loc = {}, plist = prog.proc ? prog.proc.params : [];
      args.forEach(function (a, ix) { if (!a.length) return; var pn = plist[ix]; if (!pn) return; var isVar = a.length === 1 && a[0].t === 'i' && frame.loc.hasOwnProperty(a[0].v) && Array.isArray(frame.loc[a[0].v]); loc[pn] = a.length ? evalToks(a) : 0; });
      usedFiles[prog.name] = true;
      frame.idx++; stack.push({ prog: prog, idx: 0, loc: loc, loops: {} });
      return { k: 'pushed' };
    }

    function run1(mainKey, pre) {
      var mp = progs.byKey[mainKey];
      if (!mp) { notes.push({ file: '', line: 0, msg: '메인 프로그램 ' + mainKey + ' 이(가) 없습니다' }); return false; }
      usedFiles[mp.name] = true;
      stack.push({ prog: mp, idx: 0, loc: {}, loops: {} });
      var endAll = false;
      while (stack.length && !endAll) {
        var frame = stack[stack.length - 1];
        if (frame.idx >= frame.prog.lines.length) { stack.pop(); continue; }
        if (++iter > MAX_ITER) throw new Error('반복 횟수 초과(무한 루프 의심)');
        var line = frame.prog.lines[frame.idx], ctl;
        try { ctl = execLine(frame, line); }
        catch (e) { if (e && e.alarmStop) throw e; fail(9000, '해석 오류: ' + (e && e.message ? e.message : e) + '  [' + line.code.slice(0, 60) + ']', frame, line); }
        if (ctl && ctl.k === 'pushed') continue;
        if (ctl && ctl.k === 'ret') { stack.pop(); continue; }
        if (ctl && ctl.k === 'end') { endAll = true; stack.length = 0; continue; }
        frame.idx++;
      }
      return true;
    }

    try {
      (machine.preRun || []).forEach(function (k) { if (progs.byKey[String(k).toUpperCase()]) { run1(String(k).toUpperCase(), true); steps.length = 0; visit = {}; } });
      run1(String(opts.main).toUpperCase(), false);
    } catch (e) { if (!(e && e.alarmStop)) res.alarm = res.alarm || { code: 9001, msg: String(e && e.message || e), file: '', line: 0, stack: [] }; }
    return res;
  }

  KSim.siemens = { parseProgram: parseProgram, ProgramSet: ProgramSet, run: run, tokenize: tokenize };
})(typeof window !== 'undefined' ? window : globalThis);
