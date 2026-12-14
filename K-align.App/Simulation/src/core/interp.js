/* K-align 시뮬레이션: Fanuc Macro B 부분 해석기.
 * 호기별 메인 프로그램(0013 등)과 매크로(5013, 8813, 7513, 7013 ...)를 실제 NC 처럼 실행해
 * 공구 위치(프로그램 좌표), 공구·회전수·이송·M 코드, 설비 알람(#3000)을 steps 로 남긴다.
 * 지원: G0/G1/G2/G3, G81~G89 고정 사이클(G98/G99), G90/G91, G10 L2, G54~G59, G65/M98/M99,
 *       사용자 G 매크로(G541/G441), 변수 #n/#[식], IF/THEN/GOTO/WHILE-DO-END, ABS SQRT SIN COS ROUND FIX FUP MOD.
 * 지원하지 않는 G 코드는 동작에 반영하지 않고 notes 에 한 번만 남긴다. */
(function (root) {
  'use strict';
  var KSim = root.KSim = root.KSim || {};
  var ARG = { A: 1, B: 2, C: 3, I: 4, J: 5, K: 6, D: 7, E: 8, F: 9, H: 11, M: 13, Q: 17, R: 18, S: 19, T: 20, U: 21, V: 22, W: 23, X: 24, Y: 25, Z: 26 };
  var MAX_STEPS = 300000, MAX_DEPTH = 16, MAX_ITER = 4000000;
  var IGNORED_G = [9, 31, 40, 41, 42, 43, 44, 49, 50, 51, 52, 53, 64, 66, 67, 68, 69, 94, 95, 96, 97, 20, 21, 15, 16];
  var HOLE_TAG = /^\s*((?:BT|T|F|B|E|N)\d+)\s*$/;

  /* ---------- 프로그램 파싱 ---------- */
  function parseProgram(name, text) {
    var raw = String(text).replace(/\r/g, '').split('\n'), lines = [], oNo = null;
    for (var i = 0; i < raw.length; i++) {
      var cm = '';
      var code = raw[i].replace(/^﻿/, '').replace(/\(([^)]*)\)/g, function (_, c) { if (!cm) cm = c; return ''; });
      var p = code.indexOf('(');
      if (p >= 0) { if (!cm) cm = code.slice(p + 1); code = code.slice(0, p); }
      code = code.replace(/\s+/g, '').toUpperCase();
      if (code === '%') code = '';
      var m = /^O(\d+)/.exec(code);
      if (m && oNo === null) { oNo = parseInt(m[1], 10); code = code.slice(m[0].length); }
      var label = null, mm = /^N(\d+)/.exec(code);
      if (mm) { label = parseInt(mm[1], 10); code = code.slice(mm[0].length); }
      lines.push({ no: i + 1, code: code, comment: cm.trim(), label: label });
    }
    if (oNo === null) { var fm = /(\d+)/.exec(name); oNo = fm ? parseInt(fm[1], 10) : -1; }
    var labels = {}, whileOf = {}, endOf = {}, stack = [];
    lines.forEach(function (l, idx) {
      if (l.label !== null) (labels[l.label] = labels[l.label] || []).push(idx);
      var w = /^WHILE\[.*\]DO(\d+)/.exec(l.code);
      if (w) stack.push({ n: +w[1], idx: idx });
      var e = /^END(\d+)/.exec(l.code);
      if (e) for (var s = stack.length - 1; s >= 0; s--) if (stack[s].n === +e[1]) { whileOf[idx] = stack[s].idx; endOf[stack[s].idx] = idx; stack.splice(s, 1); break; }
    });
    return { name: name, oNo: oNo, lines: lines, labels: labels, whileOf: whileOf, endOf: endOf };
  }

  function ProgramSet(files) {
    this.byNo = {}; this.list = [];
    for (var n in files) { var p = parseProgram(n, files[n]); this.list.push(p); if (p.oNo >= 0) this.byNo[p.oNo] = p; }
  }

  /* ---------- 식 계산 ---------- */
  function num(v) { return v === null || v === undefined ? 0 : v; }
  function Env(ctx, loc) { this.ctx = ctx; this.loc = loc; }
  Env.prototype.get = function (n) {
    if (n === 0) return null;
    if (n >= 1 && n <= 33) { var l = this.loc[n]; return l === undefined ? null : l; }
    if (n >= 5041 && n <= 5048) return this.ctx.pos(n - 5041);
    if (n === 5044) return this.ctx.pos(3);
    var g = this.ctx.vars[n];
    if (g === undefined) { this.ctx.vacant[n] = (this.ctx.vacant[n] || 0) + 1; return null; }
    return g;
  };
  Env.prototype.set = function (n, v) { if (n >= 1 && n <= 33) this.loc[n] = v; else this.ctx.vars[n] = v; };

  function Parser(s, env) { this.s = s; this.i = 0; this.env = env; }
  Parser.prototype.peek = function (str) { return this.s.substr(this.i, str.length) === str; };
  Parser.prototype.cmp = function () {
    var a = this.add(), ops = ['EQ', 'NE', 'GT', 'LT', 'GE', 'LE'];
    for (var k = 0; k < ops.length; k++) if (this.peek(ops[k])) {
      this.i += 2; var b = this.add(), op = ops[k];
      if (op === 'EQ' || op === 'NE') {
        var eq = (a === null || b === null) ? (a === null && b === null) : Math.abs(a - b) < 1e-9;
        return (op === 'EQ') === eq ? 1 : 0;
      }
      a = num(a); b = num(b);
      return (op === 'GT' ? a > b : op === 'LT' ? a < b : op === 'GE' ? a >= b - 1e-9 : a <= b + 1e-9) ? 1 : 0;
    }
    return a;
  };
  Parser.prototype.add = function () {
    var a = this.mul();
    for (;;) {
      var c = this.s[this.i];
      if (c === '+') { this.i++; a = num(a) + num(this.mul()); }
      else if (c === '-') { this.i++; a = num(a) - num(this.mul()); }
      else if (this.peek('XOR')) { this.i += 3; a = (num(a) !== 0) !== (num(this.mul()) !== 0) ? 1 : 0; }
      else if (this.peek('OR')) { this.i += 2; a = (num(a) !== 0 || num(this.mul()) !== 0) ? 1 : 0; }
      else return a;
    }
  };
  Parser.prototype.mul = function () {
    var a = this.un();
    for (;;) {
      var c = this.s[this.i];
      if (c === '*') { this.i++; a = num(a) * num(this.un()); }
      else if (c === '/') { this.i++; var d = num(this.un()); a = d === 0 ? 0 : num(a) / d; }
      else if (this.peek('AND')) { this.i += 3; a = (num(a) !== 0 && num(this.un()) !== 0) ? 1 : 0; }
      else if (this.peek('MOD')) { this.i += 3; var m = num(this.un()); a = m === 0 ? 0 : num(a) % m; }
      else return a;
    }
  };
  Parser.prototype.un = function () {
    var c = this.s[this.i];
    if (c === '-') { this.i++; var v = this.un(); return v === null ? null : -v; }
    if (c === '+') { this.i++; return this.un(); }
    return this.prim();
  };
  Parser.prototype.prim = function () {
    var s = this.s, c = s[this.i], m, rest = s.slice(this.i);
    if (c === '[') { this.i++; var v = this.cmp(); this.expect(']'); return v; }
    if (c === '#') { this.i++; return this.env.get(this.varNo()); }
    m = /^(\d+\.?\d*|\.\d+)/.exec(rest);
    if (m) { this.i += m[0].length; return parseFloat(m[0]); }
    m = /^(ABS|SQRT|SIN|COS|TAN|ATAN|ROUND|FIX|FUP|BIN|BCD)\[/.exec(rest);
    if (m) {
      this.i += m[0].length; var a = num(this.cmp()); this.expect(']');
      switch (m[1]) {
        case 'ABS': return Math.abs(a); case 'SQRT': return Math.sqrt(a);
        case 'SIN': return Math.sin(a * Math.PI / 180); case 'COS': return Math.cos(a * Math.PI / 180);
        case 'TAN': return Math.tan(a * Math.PI / 180); case 'ATAN': return Math.atan(a) * 180 / Math.PI;
        case 'ROUND': return Math.round(a); case 'FIX': return Math.floor(a); case 'FUP': return Math.ceil(a); default: return a;
      }
    }
    throw new Error('식을 읽을 수 없습니다: ' + rest.slice(0, 12));
  };
  Parser.prototype.expect = function (ch) { if (this.s[this.i] !== ch) throw new Error("'" + ch + "' 가 필요합니다: " + this.s.slice(Math.max(0, this.i - 8), this.i + 8)); this.i++; };
  Parser.prototype.varNo = function () {
    if (this.s[this.i] === '[') { this.i++; var v = num(this.cmp()); this.expect(']'); return Math.round(v); }
    var m = /^\d+/.exec(this.s.slice(this.i));
    if (!m) throw new Error('변수 번호가 필요합니다');
    this.i += m[0].length; return parseInt(m[0], 10);
  };
  Parser.prototype.value = function () {
    var sign = 1, c = this.s[this.i], v;
    if (c === '-') { sign = -1; this.i++; } else if (c === '+') this.i++;
    if (this.s[this.i] === '[') { this.i++; v = this.cmp(); this.expect(']'); }
    else if (this.s[this.i] === '#') { this.i++; v = this.env.get(this.varNo()); }
    else {
      var m = /^(\d+\.?\d*|\.\d+)/.exec(this.s.slice(this.i));
      if (!m) throw new Error('워드 값이 없습니다: ' + this.s.slice(this.i, this.i + 10));
      this.i += m[0].length; v = parseFloat(m[0]);
    }
    return v === null ? null : sign * v;
  };

  /* ---------- 실행기 ---------- */
  /* opts: { main: 프로그램번호, settings: {machine:{vars,seed,preRun}, gMacros} } */
  function run(progs, opts) {
    opts = opts || {};
    var st0 = opts.settings || {}, machine = st0.machine || {}, gMacro = st0.gMacros || { '541': 9015, '441': 9014 };
    var ctx = { vars: {}, vacant: {}, pos: null };
    var steps = [], notes = [], noteSeen = {}, stack = [], visit = {}, iter = 0;
    var res = { steps: steps, alarm: null, notes: notes, vacant: ctx.vacant, vars: ctx.vars, usedFiles: {} };
    var st1 = st0.start || { x: 0, y: 0, z: 0 };   // 시작 위치 = 공구교환(기준점) 위치. 없으면 0,0,0
    var S = { x: st1.x || 0, y: st1.y || 0, z: st1.z || 0, b: 0, abs: true, mode: 0, wcs: 54, tool: 0, pend: 0, s: 0, f: 0, spin: 0, cool: 0, ret: 98, cyc: null };
    ctx.pos = function (k) { return k === 0 ? S.x : k === 1 ? S.y : k === 2 ? S.z : k === 3 ? S.b : 0; };

    var seeds = machine.vars || {}; for (var sk in seeds) ctx.vars[+sk] = seeds[sk];
    (machine.seed || []).forEach(function (sd) {
      var p = progs.byNo[sd.program]; if (!p) { note('초기값 프로그램 O' + sd.program + ' 없음'); return; }
      p.lines.forEach(function (l) { var m = /^#(\d+)=(-?[\d.]+)$/.exec(l.code); if (m) ctx.vars[+m[1] - sd.from + sd.to] = parseFloat(m[2]); });
    });
    if (ctx.vars[501] === undefined) ctx.vars[501] = 0;
    // 공구 길이 게이지(#11001~)는 설비가 가진 값이라 NC 에 없다. 8600 이 NC 에 적힌 공칭 길이(#751~)와 비교하므로 공칭값으로 채운다.
    if (machine.toolGaugeFromNominal) {
      var p8600 = progs.byNo[8600];
      if (p8600) p8600.lines.forEach(function (l) { var m = /^#(75\d|7[6-9]\d|80\d)=(-?[\d.]+)$/.exec(l.code); if (m) { var t = +m[1] - 750; if (ctx.vars[11000 + t] === undefined) ctx.vars[11000 + t] = parseFloat(m[2]); } });
    }

    function note(msg, frame, line) {
      var k = msg; if (noteSeen[k]) return; noteSeen[k] = 1;
      notes.push({ file: frame ? frame.prog.name : '', line: line ? line.no : 0, msg: msg });
    }
    function offOf(w) { var b = 5201 + 20 * (w - 53); return [num(ctx.vars[b]), num(ctx.vars[b + 1]), num(ctx.vars[b + 2])]; }
    function pushStep(o, frame, line) {
      o.file = frame.prog.name; o.line = line ? line.no : 0; o.depth = stack.length;
      var key = o.file + ':' + o.line; visit[key] = (visit[key] || 0) + 1; o.key = key + '#' + visit[key];
      o.st = { t: S.tool, s: S.spin ? S.s : 0, f: S.f, b: S.b, wcs: S.wcs, off: offOf(S.wcs), g54: offOf(54), proc: num(ctx.vars[501]), cool: S.cool, spin: S.spin };
      steps.push(o);
      if (steps.length > MAX_STEPS) throw new Error('실행 단계가 너무 많습니다(무한 반복 의심)');
      return o;
    }
    /* 설비 알람. 기본은 거기서 멈춘다. opts.settings.softAlarms 에 든 코드의 설비 검사 알람(#3000)은 "경고로 기록하고 계속 실행"한다:
     * 보정 NC 를 다른 호기 NC 로 확인할 때 호기마다 다른 검사 한도 때문에 시작 직후 멈춰 아무것도 못 보는 일을 막는다.
     * 기록(res.softAlarms)은 알람 줄·코드·메시지를 남겨 이상 감지에 그대로 보인다. 프로그램을 찾지 못하는 등 실행이 불가능한 오류는 항상 멈춘다. */
    var soft = st0.softAlarms || null; res.softAlarms = [];
    function fail(code, msg, frame, line) {
      var info = { code: code, msg: msg, file: frame.prog.name, line: line ? line.no : 0, stack: stack.map(function (f) { return f.prog.name; }) };
      if (soft && soft.hard !== undefined && !isHard(code)) { res.softAlarms.push(info); pushStep({ k: 'soft', alarm: info }, frame, line); return; }
      res.alarm = info;
      pushStep({ k: 'alarm', alarm: res.alarm }, frame, line);
      throw { alarmStop: true };
    }
    function isHard(code) { return soft.hard.indexOf(code) >= 0 || code === 78 || code === 128 || code === 129 || code === 5 || code === 9000 || code === 9001; }

    function execLine(frame, line) {
      var code = line.code; if (!code) return null;
      var env = new Env(ctx, frame.loc), P, m;
      function ev(s) { var p = new Parser(s, env), v = p.cmp(); if (p.i < s.length) throw new Error('식 끝에 남는 글자: ' + s.slice(p.i, p.i + 10)); return v; }
      function gotoLabel(n) {
        var arr = frame.prog.labels[n];
        if (!arr) fail(128, '순서 번호 N' + n + ' 를 찾을 수 없습니다(GOTO)', frame, line);
        var j = arr.filter(function (x) { return x > frame.idx; })[0];
        frame.idx = (j === undefined ? arr[0] : j) - 1;
      }
      function statement(c) {
        if (c === '') return null;
        if (/^GOTO/.test(c)) { gotoLabel(Math.round(num(ev(c.slice(4))))); return null; }
        if (c.charAt(0) === '#') {
          P = new Parser(c, env); P.i = 1; var n = P.varNo(); P.expect('=');
          var val = P.cmp(); if (P.i < c.length) throw new Error('대입식 끝에 남는 글자: ' + c.slice(P.i, P.i + 8));
          env.set(n, val);
          if (n === 3000 && num(val) !== 0) fail(Math.round(num(val)), line.comment || '사용자 알람', frame, line);
          return null;
        }
        return block(c);
      }
      function block(c) {
        P = new Parser(c, env);
        var gs = [], ms = [], w = {};
        while (P.i < c.length) {
          var L = c[P.i++];
          if (!/[A-Z]/.test(L)) throw new Error('알 수 없는 글자 ' + L);
          var v = P.value();
          if (L === 'G') gs.push(v); else if (L === 'M') ms.push(v); else w[L] = v;
        }
        return exec(gs, ms, w);
      }
      function exec(gs, ms, w) {
        var tag = HOLE_TAG.test(line.comment) ? line.comment.trim() : '';
        var step = { k: 'blk', tag: tag, g: gs.slice(), m: ms.slice(), w: w };
        var callProg = null, isSub = false, isMacro = false;
        gs.forEach(function (g) { if (g === 65) { callProg = Math.round(num(w.P)); isMacro = true; } else if (gMacro[String(g)] !== undefined) { callProg = gMacro[String(g)]; isMacro = true; } });
        ms.forEach(function (mm) { if (mm === 98) { callProg = Math.round(num(w.P)); isSub = true; } });
        if (!isMacro) {
          if (ms.indexOf(6) >= 0) { S.tool = w.T !== undefined ? Math.round(num(w.T)) : S.pend; ctx.vars[506] = S.tool; ctx.vars[507] = S.tool; step.toolChange = S.tool; }
          else if (w.T !== undefined) S.pend = Math.round(num(w.T));
          if (w.S !== undefined) S.s = num(w.S);
          if (w.F !== undefined) S.f = num(w.F);
          ms.forEach(function (mm) { if (mm === 3 || mm === 4) S.spin = mm; else if (mm === 5) S.spin = 0; else if (mm === 7 || mm === 8) S.cool = mm; else if (mm === 9) S.cool = 0; });
        }
        var dwell = false, g10 = false, home = false;
        if (!isMacro) gs.forEach(function (g) {
          if (g === 90) S.abs = true; else if (g === 91) S.abs = false;
          else if (g >= 54 && g <= 59) S.wcs = g;
          else if (g === 98 || g === 99) S.ret = g;
          else if (g === 4) dwell = true; else if (g === 10) g10 = true; else if (g === 30 || g === 28) home = true;
          else if (g >= 0 && g <= 3) { S.mode = g; S.cyc = null; }
          else if (g >= 81 && g <= 89) { S.cyc = { g: g, z: S.cyc ? S.cyc.z : 0, r: S.cyc ? S.cyc.r : 0 }; S.mode = g; }
          else if (g === 80) { S.cyc = null; S.mode = 0; }
          else if (g === 17 || g === 18 || g === 19) { /* 평면 선택: XY 만 사용 */ }
          else if (IGNORED_G.indexOf(g) < 0) note(g >= 100 ? 'G' + g + ' 는 설비에 등록된 사용자 G 코드(호출 프로그램 알 수 없음)라 실행하지 못했습니다. 이 줄의 동작은 시뮬레이션에 없습니다.' : '해석하지 않는 G' + g + ' (동작에 반영하지 않음)', frame, line);
        });
        var ctl = null;
        if (ms.indexOf(99) >= 0) ctl = { k: 'ret' };
        if (ms.indexOf(30) >= 0 || ms.indexOf(2) >= 0) ctl = { k: 'end' };
        if (g10) {
          var pn = Math.round(num(w.P)), base = 5201 + 20 * pn;
          if (num(w.L) === 2) ['X', 'Y', 'Z', 'B'].forEach(function (a, ix) { if (w[a] !== undefined) ctx.vars[base + ix] = S.abs ? w[a] : num(ctx.vars[base + ix]) + w[a]; });
          step.k = 'g10'; step.g10 = { p: pn, v: [ctx.vars[base], ctx.vars[base + 1], ctx.vars[base + 2]] };
          pushStep(step, frame, line); return ctl;
        }
        if (home) {   // G28/G30: 적힌 축은 기준점(= 시작·공구교환 위치)으로 돌아간다. 축 이름이 하나도 없으면 전 축.
          var ax = ['X', 'Y', 'Z'].filter(function (a) { return w[a] !== undefined; }); if (!ax.length) ax = ['X', 'Y', 'Z'];
          var hf = [S.x, S.y, S.z, S.b], hs = [];
          if (ax.indexOf('Z') >= 0 && S.z !== st1.z) { S.z = st1.z; hs.push({ p: [S.x, S.y, S.z, S.b], cut: false }); }
          if ((ax.indexOf('X') >= 0 && S.x !== st1.x) || (ax.indexOf('Y') >= 0 && S.y !== st1.y)) { if (ax.indexOf('X') >= 0) S.x = st1.x; if (ax.indexOf('Y') >= 0) S.y = st1.y; hs.push({ p: [S.x, S.y, S.z, S.b], cut: false }); }
          step.k = hs.length ? 'move' : 'home'; if (hs.length) { step.from = hf; step.segs = hs; step.mode = 0; step.tc = true; }
          pushStep(step, frame, line);
          return ctl;
        }
        if (callProg !== null) { step.k = isSub ? 'm98' : 'call'; step.prog = callProg; pushStep(step, frame, line); return { k: 'call', prog: callProg, args: isSub ? null : w }; }
        if (dwell) { step.k = 'dwell'; pushStep(step, frame, line); return ctl; }

        var from = [S.x, S.y, S.z, S.b], segs = [];
        var hasAxis = ['X', 'Y', 'Z', 'B'].some(function (a) { return w[a] !== undefined; });
        function target() {
          var t = { x: S.x, y: S.y, z: S.z, b: S.b };
          [['X', 'x'], ['Y', 'y'], ['Z', 'z'], ['B', 'b']].forEach(function (p) { if (w[p[0]] !== undefined) t[p[1]] = S.abs ? num(w[p[0]]) : t[p[1]] + num(w[p[0]]); });
          return t;
        }
        if (S.cyc) {
          if (w.Z !== undefined) S.cyc.z = S.abs ? num(w.Z) : S.cyc.r + num(w.Z);
          if (w.R !== undefined) S.cyc.r = S.abs ? num(w.R) : S.z + num(w.R);
          if (w.X !== undefined || w.Y !== undefined) {
            var t2 = target(), z0 = S.z, cy = S.cyc, back = S.ret === 98 ? z0 : cy.r;
            if (S.x !== t2.x || S.y !== t2.y) segs.push({ p: [t2.x, t2.y, z0, S.b], cut: false });
            segs.push({ p: [t2.x, t2.y, cy.r, S.b], cut: false });
            segs.push({ p: [t2.x, t2.y, cy.z, S.b], cut: true });
            segs.push({ p: [t2.x, t2.y, back, S.b], cut: cy.g === 84 || cy.g === 85 });
            S.x = t2.x; S.y = t2.y; S.z = back; step.cycle = cy.g;
          }
        } else if ((S.mode === 2 || S.mode === 3) && (hasAxis || w.I !== undefined || w.J !== undefined)) {
          var e = target(), I = num(w.I), J = num(w.J), cx = from[0] + I, cy2 = from[1] + J;
          var r = Math.sqrt(I * I + J * J), a0 = Math.atan2(from[1] - cy2, from[0] - cx), a1 = Math.atan2(e.y - cy2, e.x - cx);
          var ccw = S.mode === 3, da = a1 - a0;
          if (Math.abs(e.x - from[0]) < 1e-9 && Math.abs(e.y - from[1]) < 1e-9) da = ccw ? 2 * Math.PI : -2 * Math.PI;
          else if (ccw) { while (da <= 1e-9) da += 2 * Math.PI; } else { while (da >= -1e-9) da -= 2 * Math.PI; }
          var n = Math.max(8, Math.ceil(Math.abs(da) / (Math.PI / 24)));
          for (var q = 1; q <= n; q++) { var a = a0 + da * q / n; segs.push({ p: [cx + r * Math.cos(a), cy2 + r * Math.sin(a), from[2] + (e.z - from[2]) * q / n, e.b], cut: true }); }
          S.x = e.x; S.y = e.y; S.z = e.z; S.b = e.b;
        } else if (hasAxis && (S.mode === 0 || S.mode === 1)) {
          var t = target(); S.x = t.x; S.y = t.y; S.z = t.z; S.b = t.b;
          segs.push({ p: [S.x, S.y, S.z, S.b], cut: S.mode === 1 });
        }
        if (segs.length) { step.k = 'move'; step.from = from; step.segs = segs; step.mode = S.cyc ? S.cyc.g : S.mode; }
        pushStep(step, frame, line);
        return ctl;
      }

      if (/^IF\[/.test(code)) {
        P = new Parser(code, env); P.i = 2; P.expect('['); var cond = P.cmp(); P.expect(']');
        var rest = code.slice(P.i); if (rest.indexOf('THEN') === 0) rest = rest.slice(4);
        return (cond !== null && cond !== 0) ? statement(rest) : null;
      }
      if (/^WHILE\[/.test(code)) {
        P = new Parser(code, env); P.i = 5; P.expect('['); var c2 = P.cmp(); P.expect(']');
        if (num(c2) === 0) { var endI = frame.prog.endOf[frame.idx]; if (endI === undefined) fail(129, 'WHILE 에 대응하는 END 가 없습니다', frame, line); frame.idx = endI; }
        return null;
      }
      if (/^END\d+/.test(code)) { var wi = frame.prog.whileOf[frame.idx]; if (wi === undefined) fail(129, 'END 에 대응하는 WHILE 이 없습니다', frame, line); frame.idx = wi - 1; return null; }
      m = null;
      return statement(code);
    }

    function runProgram(no, args, isSub, parent) {
      var p = progs.byNo[no];
      if (!p) { var pf = parent || stack[stack.length - 1]; fail(78, 'O' + no + ' 프로그램을 찾을 수 없습니다', pf || { prog: { name: '' } }, null); }
      if (stack.length >= MAX_DEPTH) fail(5, '호출 깊이 초과', parent, null);
      var loc = isSub ? parent.loc : [];
      if (!isSub && args) Object.keys(args).forEach(function (L) { if (ARG[L]) loc[ARG[L]] = args[L]; });
      res.usedFiles[p.name] = true;
      return { prog: p, idx: 0, loc: loc };
    }

    var main = opts.main !== undefined ? progs.byNo[opts.main] : null;
    if (!main) { notes.push({ file: '', line: 0, msg: '메인 프로그램 O' + opts.main + ' 이(가) 없습니다' }); return res; }
    var seq = (machine.preRun || []).filter(function (n) { return progs.byNo[n]; }).map(function (n) { return { no: n, pre: true }; });
    seq.push({ no: opts.main });
    try {
      seq.forEach(function (job) {
        var base = runProgram(job.no, null, false, null); stack.push(base);
        var endAll = false;
        while (stack.length && !endAll) {
          var frame = stack[stack.length - 1];
          if (frame.idx >= frame.prog.lines.length) { stack.pop(); continue; }
          if (++iter > MAX_ITER) throw new Error('반복 횟수 초과(무한 루프 의심)');
          var line = frame.prog.lines[frame.idx], ctl;
          try { ctl = execLine(frame, line); }
          catch (e) { if (e && e.alarmStop) throw e; fail(9000, '해석 오류: ' + (e && e.message ? e.message : e) + '  [' + line.code.slice(0, 60) + ']', frame, line); }
          if (ctl && ctl.k === 'call') { frame.idx++; stack.push(runProgram(ctl.prog, ctl.args, ctl.args === null, frame)); continue; }
          if (ctl && ctl.k === 'ret') { stack.pop(); continue; }
          if (ctl && ctl.k === 'end') { endAll = true; stack.length = 0; continue; }
          frame.idx++;
        }
        if (job.pre) steps.length = 0, visit = {};
      });
    } catch (e) {
      if (!(e && e.alarmStop)) res.alarm = res.alarm || { code: 9001, msg: String(e && e.message || e), file: '', line: 0, stack: [] };
    }
    return res;
  }

  KSim.parseProgram = parseProgram;
  KSim.ProgramSet = ProgramSet;
  KSim.run = run;
})(typeof window !== 'undefined' ? window : globalThis);
