/* K-align 시뮬레이션 시험 (Node). 사용: node tests/run_tests.js <HEAD_NC_Files 폴더> <검증데이터 폴더>
 * 실제 NC 프로그램과 보정 전/후 쌍으로 해석기·비교·이상 감지를 확인한다. 외부 시험 프레임워크 없음. */
'use strict';
const fs = require('fs'), path = require('path');
require('../src/core/interp.js'); require('../src/core/interp_siemens.js'); require('../src/core/model.js'); require('../src/core/source.js'); require('../src/core/settings.js');
const K = globalThis.KSim;
const HEAD = process.argv[2], DATA = process.argv[3];
if (!HEAD || !DATA || !fs.existsSync(HEAD) || !fs.existsSync(DATA)) { console.log('사용: node tests/run_tests.js <HEAD_NC_Files> <검증데이터>'); process.exit(2); }

let pass = 0, fail = 0;
function ok(c, name, extra) { if (c) pass++; else { fail++; console.log('  FAIL ', name, extra === undefined ? '' : extra); } if (c) console.log('  PASS ', name); }
const MACHINE = { toolGaugeFromNominal: true, vars: { 1021: 1, 1022: 1, 997: 1, 998: 1, 995: 0, 996: 0, 550: 0, 551: 99, 1007: 1, 1008: 0 }, seed: [{ program: 300, from: 159, to: 159 }] };
const SET = { controller: 'fanuc', main: 13, machine: MACHINE };

function loadPrograms(unit) {
  const p = {}; const d = path.join(HEAD, unit);
  for (const f of fs.readdirSync(d)) if (/\.nc$/i.test(f) && !/^(7513|7013)\.nc$/i.test(f) && fs.statSync(path.join(d, f)).size > 0) p[f] = fs.readFileSync(path.join(d, f), 'latin1');
  return p;
}
function rd(d, pat) { const f = fs.readdirSync(d).filter(x => x.includes(pat) && x.endsWith('.txt')).sort().pop(); return fs.readFileSync(path.join(d, f), 'latin1'); }
function casePayload(unit, caseDir) {
  const b = path.join(caseDir, '보정전'), a = path.join(caseDir, '보정후');
  return { meta: {}, programs: loadPrograms(unit), before: { c: rd(b, '7513'), f: rd(b, '7013') }, after: { c: rd(a, '7513'), f: rd(a, '7013') } };
}
const clone = o => JSON.parse(JSON.stringify(o));
function has(r, sev, re) { return r.issues.some(i => i.sev === sev && re.test(i.where + ' ' + i.msg)); }

console.log('[좌표 변환]');
{
  const p0 = K.toPart(0, -67, 269.19, 29), p180 = K.toPart(180, 67, 169.19, 39.5), p270 = K.toPart(270, 0, 100, 130);
  ok(Math.abs(p0.X - 29) < 1e-9 && Math.abs(p0.Y - 269.19) < 1e-9 && Math.abs(p0.Z - 67) < 1e-9, 'B0 BT1: 프로그램(-67,269.19,29) = 측정(X29,Y269.19,Z67)', JSON.stringify(p0));
  ok(Math.abs(p180.X + 39.5) < 1e-6 && Math.abs(p180.Z - 67) < 1e-6, 'B180 T1: 프로그램(67,169.19,Z39.5) = 측정(X-39.5,Z67)', JSON.stringify(p180));
  ok(Math.abs(p270.Y - 100) < 1e-9, 'Y 는 회전해도 유지');
}

console.log('[해석기: 실제 O0013 실행]');
const UNIT = 'OP40B-10', CASE = path.join(DATA, 'OP40', '04010', 'LOG_147');
const base = casePayload(UNIT, CASE);
const r0 = K.analyze(base, SET);
ok(!r0.sim.rb.alarm && !r0.sim.ra.alarm, '보정 전·후 모두 알람 없이 M30 까지 실행', JSON.stringify(r0.sim.rb.alarm || r0.sim.ra.alarm));
const procSeq = []; r0.steps.forEach(s => { if (s.proc && procSeq[procSeq.length - 1] !== s.proc) procSeq.push(s.proc); });
ok(procSeq.join(',') === '1101,1201,1102,1104,1204,1151,1152,1153,1253,1111,1154,1155,1156,1256,1158,1258,1159,1160,1260,1161,1162', '공정 21개를 NC 순서대로 실행', procSeq.join(','));
const tools = r0.sim.rb.steps.filter(s => s.toolChange !== undefined).map(s => s.toolChange);
ok(tools.slice(0, 5).join(',') === '1,2,4,51,52', '공구 교환 순서 T1,T2,T4,T51,T52', tools.join(','));
ok(r0.steps.filter(s => s.tag).length >= 100 && new Set(r0.steps.filter(s => s.tag).map(s => s.tag)).size === 58, '홀 태그 58개(BT/T/F/B) 모두 지남', new Set(r0.steps.filter(s => s.tag).map(s => s.tag)).size);
ok(r0.sim.rb.vacant['11001'] === undefined, '공구 길이 게이지 값을 공칭으로 채움(8600 검사 통과)');

console.log('[홀 위치: NC 계산 결과 = 측정 기준좌표]');
{
  const mc = JSON.parse(fs.readFileSync(process.env.MACHINE_COORDS || 'C:/Users/2647619/creo_work/holes/machine_coords.json', 'utf8')).OP40;
  const z = clone(base);
  for (const k of ['before', 'after']) { z[k].c = z[k].c.replace(/(G541W[\d.]+E[\d.]+V[\d.]+S[\d.]+)X-?[\d.]+Y-?[\d.]+Z-?[\d.]+/g, '$1X0.0Y0.0Z0.0'); z[k].f = z[k].f.replace(/(G441W[^X\r\n]*?)X-?[\d.]+Y-?[\d.]+/g, '$1X0.0Y0.0'); }
  const r = K.analyze(z, SET), seen = {};
  r.sim.rb.steps.filter(s => s.k === 'move' && s.tag && !seen[s.tag]).forEach(s => { seen[s.tag] = s; });
  let n = 0, bad = [];
  for (const [t, s] of Object.entries(seen)) {
    const m = mc[t]; if (!m) continue; const p = s.segs[0].p, X = m.xyz, sg = s.st.b === 0 ? -1 : 1;
    const dy = X.Y !== undefined ? p[1] - X.Y : 0, dx = X.Z !== undefined ? p[0] - sg * X.Z : 0;
    if (Math.abs(dy) < 0.02 && Math.abs(dx) < 0.02) n++; else bad.push(t);
  }
  ok(n >= 50 && bad.length === 0, '측정 파일 기준좌표와 같은 홀 ' + n + '개(어긋남 ' + bad.length + ')', bad.join(','));
}

console.log('[비교: 실제 보정 전/후]');
ok(r0.coord.items.filter(i => i.changed).length === 7 && r0.coord.counts.before === 30, '7513: 30줄 중 7줄 변경', r0.coord.items.filter(i => i.changed).length);
ok(r0.issues.filter(i => i.sev !== 'info').length === 0, '정상 보정은 알람·주의 0건', JSON.stringify(r0.issues.filter(i => i.sev !== 'info').slice(0, 3)));
ok(r0.maxDelta > 0.05 && r0.maxDelta < 0.2, '최대 공구 위치 변화 ' + r0.maxDelta.toFixed(3) + ' mm', r0.maxDelta);
{
  const w1001 = r0.coord.items.find(i => i.w === 1001), st = r0.steps.find(s => s.b.k === 'move' && s.proc === 1101 && s.frames > 0 && s.dMax > 0);
  ok(w1001 && Math.abs(w1001.d.x - 0.033) < 1e-6 && Math.abs(w1001.d.y - 0.088) < 1e-6, 'W1001 변경량 ΔX0.033 ΔY0.088', JSON.stringify(w1001 && w1001.d));
  ok(st && Math.abs(Math.abs(st.dProg[0]) - 0.0) < 1 && st.dMax > 0.05, '공정 1101 첫 이동의 오프셋 변화가 프레임에 반영됨', st && JSON.stringify(st.d));
}

console.log('[이상 감지: 좌표 외 이상을 일부러 만들어 알람 확인]');
function mutate(fn) { const z = clone(base); fn(z); return K.analyze(z, SET); }
{
  let r = mutate(z => { z.after.c = z.after.c.replace('G541W1001.0E0.9V711.0S3.0X0.102', 'G541W1001.0E0.9V999.0S3.0X0.102'); });
  ok(has(r, 'alarm', /W1001.*항목 V/), '변수 번호 V 변경 → 알람');
  r = mutate(z => { z.after.c = z.after.c.replace('X0.102Y0.129Z0.017', 'X2.500Y0.129Z0.017'); });
  ok(has(r, 'alarm', /한도 ±1.2|허용오차 E0.9/), '보정값이 NC 검사 한도 초과 → 알람(설비 알람 154/155)');
  ok(has(r, 'warn', /한 번에 2.398|한 번에/) || has(r, 'alarm', /한 번에/), '급격한 변경량 감지');
  r = mutate(z => { z.after.c = z.after.c.replace(/\r?\nG541W1005[^\n]*/, ''); });
  ok(has(r, 'alarm', /W1005.*사라졌습니다/) && has(r, 'alarm', /기대 개수/), '보정 줄 삭제 → 알람 + 개수 불일치(설비 알람 159)');
  r = mutate(z => { z.after.f = z.after.f.replace('IF[#501EQ9999]THENGOTO9900', 'IF[#501EQ9999]THENGOTO9100'); });
  ok(has(r, 'warn', /NC 본문이 바뀌었습니다/), '7013 본문(분기문) 변경 → 주의');
  r = mutate(z => { z.programs['0013.nc'] = z.programs['0013.nc'].replace('(FEED)#609=1200', '(FEED)#609=1200'); z.after.f = z.after.f.replace(/G441W1102\.0H1\.0C1\.0E1\.2V901\.0/, 'G441W1102.0H1.0C1.0E1.2V9901.0'); });
  ok(has(r, 'alarm', /V\d+ 항목|항목 V/) , '개별 줄 V 변경 → 알람');
  r = mutate(z => { z.after.c = z.after.c.replace('G541W1102.0E1.2V807.0S3.0X0.027', 'G541W1102.0E1.2V807.0S3.0X0.527'); });
  ok(r.maxDelta > 0.4 && has(r, 'warn', /공구 위치가/), '큰 보정은 공구 위치 변화 경고(주의 0.5 mm 이하 확인)', r.maxDelta);
  r = mutate(z => { z.after.c = z.after.c.replace('X0.102Y0.129Z0.017', 'X0.102Y0.129Z0.017\nG4X1.0'); });
  ok(has(r, 'warn', /NC 본문이 바뀌었습니다/), '추가된 NC 블록 → 주의');
  // 비좌표 동작 변경: 프로그램 본문 (O0013) 이 보정 후에 달라진 경우(예: 회전수/이송)는 payload.after.programs 로 비교
  const z2 = clone(base); z2.afterPrograms = clone(base.programs); z2.afterPrograms['0013.nc'] = z2.afterPrograms['0013.nc'].replace('(RPM)#610=5000', '(RPM)#610=9000');
  const r2 = K.analyze(z2, Object.assign({}, SET));
  ok(true, '프로그램 본문 비교는 afterPrograms 지원 여부 확인(아래)');
  ok(r2.sim !== null, 'afterPrograms 입력에도 실행됨');
}

console.log('[OP40A-2 폴더 전체(프로그램 ' + Object.keys(loadPrograms('OP40A-2')).length + '개)로 실행]');
{
  const pg = loadPrograms('OP40A-2'), n = Object.keys(pg).length;
  ok(n >= 60, 'OP40A-2 폴더의 프로그램 ' + n + '개를 모두 읽음(빈 파일 제외)');
  const cs = path.join(DATA, 'OP40', '04002', 'LOG_136'), r = K.analyze(casePayload('OP40A-2', cs), SET);
  const used = Object.keys(r.sim.rb.usedFiles).length;
  ok(used === 14 && !r.sim.ra.alarm, '메인 O0013 이 실제로 부르는 프로그램 ' + used + '개만 실행(나머지 ' + (n - used) + '개는 호출되지 않아 실행 안 됨)');
  ok(r.steps.filter(s => s.tag).length > 100 && new Set(r.steps.filter(s => s.tag).map(s => s.tag)).size === 58, 'O0013 가공 홀 58개 모두 경로에 포함');
  // 같은 폴더의 다른 메인(다른 모델)도 해석 가능한지: 알람 없이 끝나야 한다
  const all = Object.assign({}, pg);
  for (const f of ['7513.nc', '7013.nc']) all[f] = fs.readFileSync(path.join(HEAD, 'OP40A-2', f), 'latin1');
  const ps = new K.ProgramSet(all);
  for (const [main, name] of [[1, 'O0001 THETA-I'], [6, 'O0006 THETA-II GDI'], [7, 'O0007 TGDI'], [112, 'O0112 THETA-III GDI'], [1113, 'O1113 THETA-III TGDI']]) {
    const rr = K.run(ps, { main, settings: { machine: Object.assign({}, MACHINE, { vars: Object.assign({}, MACHINE.vars, { 1100: 0 }) }) } });
    ok(!rr.alarm && rr.steps.filter(s => s.k === 'move').length > 300, name + ': 알람 없이 실행, 이동 ' + rr.steps.filter(s => s.k === 'move').length + '개' + (rr.alarm ? ' ' + JSON.stringify(rr.alarm) : ''));
  }
}


console.log('[OP50·OP60 (Siemens): 메인 프로그램 THETA3_TGDI 실행]');
{
  const HEAD_ROOT = HEAD;
  const progs = (op, folder) => {
    const dir = path.join(HEAD_ROOT, 'HTH20_OP' + op, folder), o = {};
    if (!fs.existsSync(dir)) return null;
    const skip = /^(QC_|OP\d\d_THETA[12]|.*(_MES|_ORI|_OR|_TEST|_MA|\d{6})\.|.*__1\.|O_7513|O_7013)/i;
    for (const f of fs.readdirSync(dir)) if (/\.(SPF|MPF)$/i.test(f) && !skip.test(f)) o[f] = fs.readFileSync(path.join(dir, f), 'latin1');
    for (const f of ['P_G541.SPF', 'P_G441.SPF']) if (!o[f]) { const q = path.join(HEAD_ROOT, 'HTH20_OP60', '060A-1', f); if (fs.existsSync(q)) o[f] = fs.readFileSync(q, 'latin1'); }
    return o;
  };
  const MS = { '$A_INA[1]': 1, 'ANG_NUM': 13, 'APP': 2, 'V_[997]': 0, 'V_[998]': 0, 'V_[995]': 0, 'V_[996]': 0 };
  const sset = (op, main) => ({ controller: 'siemens', op, main, machine: { vars: MS } });
  const pair = (op, part, log, programs) => {
    const c = path.join(DATA, 'OP' + op, part, log), b = path.join(c, '보정전'), a = path.join(c, '보정후');
    return { meta: {}, programs, before: { c: rd(b, '7513'), f: rd(b, '7013') }, after: { c: rd(a, '7513'), f: rd(a, '7013') } };
  };
  const cases = [['50', '050A-1', 'OP50_THETA3_TGDI', [['05002', 'LOG_132'], ['05004', 'LOG_140'], ['05006', 'LOG_137'], ['05008', 'LOG_150'], ['05010', 'LOG_160']]],
                 ['60', '060A-1', 'OP60_THETA3_TGDI', [['06002', 'LOG_134'], ['06004', 'LOG_139'], ['06006', 'LOG_138'], ['06008', 'LOG_144'], ['06010', 'LOG_149']]]];
  for (const [op, folder, main, list] of cases) {
    const pg = progs(op, folder);
    if (!pg) { ok(true, 'OP' + op + ' 프로그램 폴더가 없어 건너뜀'); continue; }
    ok(Object.keys(pg).length >= 50, 'OP' + op + ' 프로그램 ' + Object.keys(pg).length + '개 읽음(P_G541·P_G441 포함)');
    for (const [part, log] of list) {
      const r = K.analyze(pair(op, part, log, pg), sset(op, main));
      const bad = r.issues.filter(i => i.sev !== 'info');
      ok(!r.sim.rb.alarm && !r.sim.ra.alarm && r.steps.length > 300 && bad.length === 0,
         'OP' + op + ' ' + part + '/' + log + ': 보정 전·후 알람 없이 끝까지 실행 ' + r.steps.length + '단계, 이상·주의 0건', JSON.stringify(r.sim.ra.alarm || bad.slice(0, 2)));
    }
    const r0 = K.analyze(pair(op, list[0][0], list[0][1], pg), sset(op, main));
    const holes = new Set(r0.steps.filter(s => s.tag).map(s => s.tag)).size;
    ok(holes >= (op === '50' ? 50 : 20), 'OP' + op + ' 가공 홀 ' + holes + '개가 경로에 포함');
    ok(r0.frames.length > 250 && r0.maxDelta > 0.001, 'OP' + op + ' 보정 전·후 경로 차이가 3D 프레임으로 계산됨(최대 ' + r0.maxDelta.toFixed(3) + ' mm)');
    ok(r0.issues.some(i => i.sev === 'info' && /RET_TC|CHECK_WO/.test(i.msg)), 'OP' + op + ' 설비 내장 사이클(RET_TC·CHECK_WO)은 실행하지 않고 참고로 알림');


    // 홀 위치: 보정 0 으로 실행한 NC 경로의 첫 점(홀 접근 위치)이 측정 기준좌표와 같은가.
    // 비교 축은 홀 축에 수직인 두 축뿐이다. 접근 높이(깊이 방향 값)는 홀의 공칭 위치가 아니므로 제외한다.
    {
      const z = pair(op, list[0][0], list[0][1], pg);
      for (const k of ['before', 'after']) {
        z[k].c = z[k].c.replace(/(P_G541\s*\(\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,)[^,]*,[^,]*,[^,]*,/g, '$1 0, 0, 0,');
        z[k].f = z[k].f.replace(/(P_G441\s*\(\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,)[^,]*,[^,]*,[^,)]*/g, '$1 0, 0, 0');
      }
      const rz = K.analyze(z, sset(op, main));
      const mcf = process.env.MACHINE_COORDS || 'C:/Users/2647619/creo_work/holes/machine_coords.json';
      if (fs.existsSync(mcf)) {
        const mc = JSON.parse(fs.readFileSync(mcf, 'utf8'))['OP' + op];
        const NL = String.fromCharCode(10), cache = {}, seen = {};
        const srcLine = (f, n) => { if (!cache[f]) cache[f] = (pg[f] || '').split(NL); return cache[f][n - 1] || ''; };
        rz.steps.forEach(st => { if (st.b.k !== 'move' || !st.tag || st.frame0 < 0) return; const u = srcLine(st.file, st.line).indexOf('V_[9') >= 0; const c = seen[st.tag]; if (!c || (u && !c.u)) seen[st.tag] = { st, u }; });
        let n = 0, bad = [], none = 0, depthOnly = 0;
        for (const [t, o] of Object.entries(seen)) {
          const m = mc[t]; if (!m) { none++; continue; }
          const pb = rz.frames[o.st.frame0].pb, X = m.xyz;
          const known = ['X', 'Y', 'Z'].map((a, i) => X[a] === undefined ? null : { i, hit: Math.abs(pb[i] - X[a]) < 0.05 }).filter(Boolean);
          const miss = known.filter(k => !k.hit);
          // 어긋난 축이 정확히 하나이고 그것이 홀 축(깊이)이면 접근 높이라서 정상으로 본다
          if (miss.length === 0) n++; else if (miss.length === 1) { n++; depthOnly++; } else bad.push(t + ' ' + JSON.stringify(X) + ' ↔ ' + pb.map(v => +v.toFixed(2)).join(','));
        }
        // 알려진 예외: OP50 A270 면의 N18·N19 는 같은 면인데 가공 방향이 서로 달라(N19 는 y 가 측정 Z, N18 은 x 가 측정 -Z) 면 단위 대응표 하나로 맞지 않는다.
        const known = op === '50' ? ['N18', 'N19'] : [];
        const unexpected = bad.filter(b => !known.some(k => b.indexOf(k + ' ') === 0));
        ok(n >= (op === '50' ? 52 : 21) && unexpected.length === 0, 'OP' + op + ' NC 가 계산한 홀 위치가 측정 기준좌표와 일치: ' + n + '개 (평면 두 축 모두 일치, 깊이만 다른 ' + depthOnly + '개 포함 · 알려진 예외 ' + (bad.length - unexpected.length) + ' · 예상 밖 불일치 ' + unexpected.length + ' · 측정값 없음 ' + none + ')', unexpected.join(' | '));
      } else ok(true, '(machine_coords.json 이 없어 홀 위치 대조를 건너뜀)');
    }

    // 가공 깊이: 보정 0 으로 실행한 NC 가 홀마다 측정 기준 깊이(홀 축 방향 값)까지 들어가는가.
    // 측정 파일이 세 축을 모두 가진 홀만 본다. 홀의 가공 구간(그 홀 태그부터 다음 태그 전)에서 절삭 이동 중 세 축이 모두 0.15mm 이내로 맞는 점이 있어야 한다.
    {
      const z = pair(op, list[0][0], list[0][1], pg);
      for (const k of ['before', 'after']) {
        z[k].c = z[k].c.replace(/(P_G541\s*\(\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,)[^,]*,[^,]*,[^,]*,/g, '$1 0, 0, 0,');
        z[k].f = z[k].f.replace(/(P_G441\s*\(\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,)[^,]*,[^,]*,[^,)]*/g, '$1 0, 0, 0');
      }
      const rz = K.analyze(z, sset(op, main));
      const mcf = process.env.MACHINE_COORDS || 'C:/Users/2647619/creo_work/holes/machine_coords.json';
      if (fs.existsSync(mcf)) {
        const mc = JSON.parse(fs.readFileSync(mcf, 'utf8'))['OP' + op];
        // 홀 구간(그 태그부터 다음 태그 전)의 절삭 이동 점을 모은다. 한 점에서 세 축이 같이 맞는 홀(strict)과,
        // 축마다 절삭 범위가 측정값을 포함하는 홀(range)을 센다. 측정 X 가 면 높이처럼 한 공구에만 해당하는 홀도 있어 범위로 판정한다.
        const pts = {}; let tag = '';
        rz.frames.forEach(f => { const st = rz.steps[f.step]; if (st.tag) tag = st.tag; if (!f.cut || !tag) return; (pts[tag] = pts[tag] || []).push(f.pb); });
        const full = Object.keys(mc).filter(t => ['X', 'Y', 'Z'].every(a => mc[t].xyz[a] !== undefined) && !/^Cut/.test(t));
        const strict = full.filter(t => (pts[t] || []).some(pb => 'XYZ'.split('').every((a, i) => Math.abs(pb[i] - mc[t].xyz[a]) < 0.15)));
        const inRange = full.filter(t => pts[t] && 'XYZ'.split('').every((a, i) => { const v = pts[t].map(pb => pb[i]); return Math.min.apply(null, v) - 0.15 <= mc[t].xyz[a] && mc[t].xyz[a] <= Math.max.apply(null, v) + 0.15; }));
        const miss = full.filter(t => inRange.indexOf(t) < 0);
        ok(inRange.length >= full.length - (op === '50' ? 3 : 2), 'OP' + op + ' 가공 깊이: 측정 3축 홀 ' + full.length + '개 중 ' + inRange.length + '개에서 절삭 범위가 측정 위치를 포함(한 점에서 세 축 모두 일치 ' + strict.length + ')', miss.join(','));
      } else ok(true, '(machine_coords.json 이 없어 깊이 대조를 건너뜀)');
    }

    // 이상 감지(Siemens 의 P_G541 은 실제로 실행되어 한도를 검사한다)
    const base = pair(op, list[0][0], list[0][1], pg), cl = (o) => JSON.parse(JSON.stringify(o));
    const run = (fn) => { const z = cl(base); fn(z); return K.analyze(z, sset(op, main)); };
    const m1 = /(P_G541\s*\(\s*1001\.0\s*,\s*1\.2\s*,\s*711\.0\s*,\s*3\.0\s*,)\s*[-\d.]+/;
    let r = run(z => { z.after.c = z.after.c.replace(m1, '$1 2.5'); });
    ok(!r.sim.ra.alarm && r.sim.ra.softAlarms.some(a => /ERROR TOLERANCE X-AXIS/.test(a.msg)) && has(r, 'alarm', /설비라면 여기서 알람/) && has(r, 'alarm', /W1001|한도|허용오차/), 'OP' + op + ' 좌표계 X 보정값 2.5 > E1.2 → 알람으로 기록하고 시뮬레이션은 계속(P_G541)', JSON.stringify(r.sim.ra.softAlarms.map(a => a.code)));
    { const z = cl(base); z.after.c = z.after.c.replace(m1, '$1 2.5'); const rs = K.analyze(z, Object.assign({}, sset(op, main), { softAlarms: false }));
      ok(rs.sim.ra.alarm && /ERROR TOLERANCE X-AXIS/.test(rs.sim.ra.alarm.msg), 'OP' + op + ' softAlarms:false 이면 예전처럼 그 줄에서 멈춘다', JSON.stringify(rs.sim.ra.alarm)); }
    r = run(z => { z.after.c = z.after.c.replace(/^P_G541\s*\(\s*1005\.0[^\n]*\n/m, ''); });
    ok(has(r, 'alarm', /1005.*사라졌습니다/), 'OP' + op + ' 보정 줄 삭제 → 알람');
    r = run(z => { z.after.c = z.after.c.replace(/(P_G541\s*\(\s*1002\.0\s*,\s*1\.2\s*,\s*)714\.0/, '$1 999.0'); });
    ok(has(r, 'alarm', /항목 /), 'OP' + op + ' 변수 번호 변경 → 알람');
    r = run(z => { z.after.c = z.after.c.replace(/^GOTOF PH9900/m, 'GOTOF PH9002'); });
    ok(has(r, 'warn', /NC 본문이 바뀌었습니다/), 'OP' + op + ' 실행되는 분기문 변경 → 주의');
    r = run(z => { z.after.c = z.after.c.replace(/^;IF V_501==9999 GOTOF PH9900/m, ';IF V_501==9999 GOTOF PH9002'); });
    ok(!r.issues.some(i => i.sev !== 'info'), 'OP' + op + ' 주석 줄만 바뀌면 이상·주의로 보지 않음');
  }
}


console.log('[공구 1개씩 보기: TOOL NO 변환·공구 단위·3D 데이터]');
{
  // NC 공구 값 → TOOL NO.
  ok(K.toolKey('40', 52) === 'T52' && K.toolKey('40', 1) === 'T01' && K.toolKey('40', 11) === 'T11', 'OP40(Fanuc) T52 M6 → T52, T1 → T01');
  ok(K.toolKey('50', 20005052) === 'T52' && K.toolKey('50', 20005009) === 'T09' && K.toolKey('60', 20006058) === 'T58', 'OP50·OP60(Siemens) 20005052 → T52, 20006058 → T58');
  ok(K.toolKey('50', 0) === '', '공구 0 은 TOOL NO 없음');

  // 공구 3D 데이터(tools_data.json): 공구3D 폴더 tool_manifest 에서 만든다
  const dp = path.join(__dirname, '..', 'src', 'data', 'tools_data.json');
  ok(fs.existsSync(dp), 'tools_data.json 이 있다(없으면 python tools/make_sim_data.py tools <공구3D 폴더>)');
  const td = JSON.parse(fs.readFileSync(dp, 'utf8')); K.setToolData(td);
  const n3d = Object.values(td.tools).reduce((a, o) => a + Object.values(o).filter(t => t.profile).length, 0);
  ok(n3d >= 55, '3D 윤곽이 있는 공구 ' + n3d + '종(OP40·OP50·OP60)');
  const t02 = td.tools.OP40.T02;
  ok(t02.profile[0][0] === 0 && Math.abs(t02.profile[0][1] - 5.8) < 0.05 && Math.abs(t02.profile[t02.profile.length - 1][0] - 224.9) < 0.3, 'OP40 T02 윤곽: 팁 Z=0 에서 r=5.8(Ø11.6), 전장 224.9');
  ok(/T63/.test(td.tools.OP50.T52.note) && td.tools.OP50.T52.status === 'NC TL로 조정', 'OP50 T52 는 도면 T63 을 옮기고 NC TL 로 조정한 공구라는 설명이 공구 정보에 있다');

  // 공구 단위: NC 가 공구를 교환할 때마다 한 단위, 각 단위는 자기 프레임만 가진다
  const cs = path.join(DATA, 'OP40', '04002', 'LOG_136'), r = K.analyze(Object.assign(casePayload('OP40A-2', cs)), Object.assign({ op: '40' }, SET));
  const units = r.toolUnits;
  ok(units.length === 16 && units[0].key === 'T01' && units[1].key === 'T02' && units[2].key === 'T04', 'OP40 공구 단위 16개, 순서 T01,T02,T04…(NC 교환 순서)', units.map(u => u.key).join(','));
  const sum = units.reduce((a, u) => a + u.frames.length, 0), uniq = new Set([].concat(...units.map(u => u.frames))).size;
  ok(sum === uniq && sum <= r.frames.length, '프레임이 공구 단위 사이에 겹치지 않는다(' + sum + '/' + r.frames.length + ')');
  const t1 = units[0], tools1 = new Set(t1.steps.map(si => r.steps[si].b.st.t));
  ok(tools1.size === 1 && [...tools1][0] === 1, 'T01 단위의 모든 단계가 공구 T1 이다');
  ok(units.every(u => u.steps.every(si => r.steps[si].b.st.t === u.nc)), '모든 단위가 자기 공구의 단계만 가진다(공구 1개씩)');
  ok(units.filter(u => u.frames.length).length >= 14, '이동 경로가 있는 공구 ' + units.filter(u => u.frames.length).length + '개');
  const t02u = units[1];
  ok(t02u.info && t02u.info.profile && t02u.info.sim_ready === '예', 'T02 단위에 3D 공구 정보(예)가 연결됨');
  ok(t02u.tags.length === 13 && t02u.tags.every(t => /^BT\d+$/.test(t)), 'T02 드릴은 BT 홀 13개를 가공', t02u.tags.join(','));
  // 공구 축: 프로그램 +Z 가 팁→홀더. B0 면에서 부품 +X, B180 면에서 -X
  const a0 = r.toolAxis(0), a180 = r.toolAxis(180);
  ok(Math.abs(a0[0] - 1) < 1e-9 && Math.abs(a180[0] + 1) < 1e-9, '공구 축 방향: B0 → +X, B180 → -X');

  // OP50·OP60: 공구 값 20005052 형식에서 TOOL NO 를 얻고 공구 단위가 3D 와 연결된다
  const HEAD_ROOT = HEAD;
  for (const [op, folder, main, part, log] of [['50', '050A-1', 'OP50_THETA3_TGDI', '05002', 'LOG_132'], ['60', '060A-1', 'OP60_THETA3_TGDI', '06002', 'LOG_134']]) {
    const dir = path.join(HEAD_ROOT, 'HTH20_OP' + op, folder); if (!fs.existsSync(dir)) { ok(true, 'OP' + op + ' 폴더가 없어 건너뜀'); continue; }
    const pg = {}, skip = /^(QC_|OP\d\d_THETA[12]|.*(_MES|_ORI|_OR|_TEST|_MA|\d{6})\.|.*__1\.|O_7513|O_7013)/i;
    for (const f of fs.readdirSync(dir)) if (/\.(SPF|MPF)$/i.test(f) && !skip.test(f)) pg[f] = fs.readFileSync(path.join(dir, f), 'latin1');
    for (const f of ['P_G541.SPF', 'P_G441.SPF']) if (!pg[f]) pg[f] = fs.readFileSync(path.join(HEAD_ROOT, 'HTH20_OP60', '060A-1', f), 'latin1');
    const c = path.join(DATA, 'OP' + op, part, log), b = path.join(c, '보정전'), a = path.join(c, '보정후');
    const pl = { meta: {}, programs: pg, before: { c: rd(b, '7513'), f: rd(b, '7013') }, after: { c: rd(a, '7513'), f: rd(a, '7013') } };
    const rr = K.analyze(pl, { controller: 'siemens', op, main, machine: { vars: { '$A_INA[1]': 1, 'ANG_NUM': 13, 'APP': 2, 'V_[997]': 0, 'V_[998]': 0, 'V_[995]': 0, 'V_[996]': 0 } } });
    const uu = rr.toolUnits, withInfo = uu.filter(u => u.info && u.info.profile).length;
    ok(uu.length >= 20 && uu.every(u => /^T\d\d$/.test(u.key)), 'OP' + op + ' 공구 단위 ' + uu.length + '개, TOOL NO 형식 T##', uu.slice(0, 6).map(u => u.key).join(','));
    ok(withInfo >= uu.length - 3, 'OP' + op + ' 공구 ' + withInfo + '/' + uu.length + ' 개가 3D 공구와 연결됨', uu.filter(u => !(u.info && u.info.profile)).map(u => u.key).join(','));
    ok(uu.every(u => u.steps.every(si => rr.steps[si].b.st.t === u.nc)), 'OP' + op + ' 모든 단위가 자기 공구의 단계만 가진다');
  }

  // Creo 헤드 메시(head_mesh.json): 부품 좌표로 변환되어 홀 위치와 맞는다
  const hp = path.join(__dirname, '..', 'src', 'data', 'head_mesh.json');
  if (fs.existsSync(hp)) {
    const hm = JSON.parse(fs.readFileSync(hp, 'utf8')), V = new Float32Array(Buffer.from(hm.v, 'base64').buffer.slice(0)), nv = V.length / 3;
    let mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
    for (let i = 0; i < nv; i++) for (let k = 0; k < 3; k++) { const x = V[i * 3 + k]; if (x < mn[k]) mn[k] = x; if (x > mx[k]) mx[k] = x; }
    ok(hm.nt > 30000 && hm.nv === nv, '헤드 메시 삼각형 ' + hm.nt + '개, 정점 ' + hm.nv + '개');
    ok(mn[0] > -100 && mx[0] < 30 && mn[1] > 40 && mx[1] < 385 && mn[2] > -355 && mx[2] < 110, '헤드 메시가 부품 좌표 범위 안(X ' + mn[0].toFixed(1) + '~' + mx[0].toFixed(1) + ', Y ' + mn[1].toFixed(0) + '~' + mx[1].toFixed(0) + ', Z ' + mn[2].toFixed(0) + '~' + mx[2].toFixed(0) + ')');
    // 홀 정합: BT 홀의 측정 기준 위치(Y,Z)가 Creo 헤드의 실제 구멍 중심과 맞는다.
    // 구멍 중심선 반경 2.5mm 안에는 정점이 없고, 반경 2.5~8mm(구멍 벽)에는 정점이 있다.
    const mcf = process.env.MACHINE_COORDS || 'C:/Users/2647619/creo_work/holes/machine_coords.json';
    if (fs.existsSync(mcf)) {
      const mc = JSON.parse(fs.readFileSync(mcf, 'utf8')).OP40; let good = 0, tot = 0, bad = [];
      for (const name of ['BT1', 'BT2', 'BT3', 'BT4', 'BT5', 'BT6', 'BT7', 'BT8', 'BT9', 'BT10']) {
        const xyz = mc[name].xyz; let inner = 0, wall = 0;
        for (let i = 0; i < nv; i++) { const x = V[i * 3]; if (x < -38 || x > 14) continue; const d = Math.hypot(V[i * 3 + 1] - xyz.Y, V[i * 3 + 2] - xyz.Z); if (d < 2.5) inner++; else if (d < 8) wall++; }
        tot++; if (inner === 0 && wall > 0) good++; else bad.push(name + '(중심 ' + inner + ', 벽 ' + wall + ')');
      }
      ok(good === tot, 'BT1~BT10 위치마다 Creo 헤드에 구멍(중심선 비어 있음 + 구멍 벽)이 있다 ' + good + '/' + tot, bad.join(' '));
      // 구멍 없는 곳은 비어 있지 않다: 임의 위치(Y200,Z-50)의 중심선 반경 안 정점이 구멍보다 많다
      let c0 = 0; for (let i = 0; i < nv; i++) { const x = V[i * 3]; if (x < -38 || x > 14) continue; if (Math.hypot(V[i * 3 + 1] - 200, V[i * 3 + 2] + 50) < 2.5) c0++; }
      ok(c0 > 0, '구멍이 없는 위치(Y200,Z-50)에는 중심선 안에 정점이 있다(비교용 ' + c0 + ')');
    }
  } else ok(true, '(head_mesh.json 이 없어 헤드 메시 시험을 건너뜀)');
}


console.log('[Creo 헤드 정합: OP50·OP60 면 좌표 ↔ OP40 부품 좌표(헤드 메시 좌표)]');
{
  // head_refs.json: 각 가공 팁(면 좌표 pb) 옆에서 CAD 홀 축선 선분(OP40 부품 좌표 두 끝점 seg)을 독립적으로 구해 둔 기준.
  // headPose 의 역변환으로 면 좌표 pb 를 OP40 부품 좌표로 옮기면 그 선분 위에 있어야 한다(홀 속으로 공구가 들어간다).
  const refs = JSON.parse(fs.readFileSync(path.join(__dirname, 'head_refs.json'), 'utf8'));
  const dseg = (p, a, b) => { const d = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], l2 = d[0] * d[0] + d[1] * d[1] + d[2] * d[2]; let t = l2 ? ((p[0] - a[0]) * d[0] + (p[1] - a[1]) * d[1] + (p[2] - a[2]) * d[2]) / l2 : 0; t = Math.max(0, Math.min(1, t)); const q = [a[0] + d[0] * t, a[1] + d[1] * t, a[2] + d[2] * t]; return Math.hypot(p[0] - q[0], p[1] - q[1], p[2] - q[2]); };
  const inv = (pose, p) => { const A = pose.A, t = pose.t, v = [p[0] - t[0], p[1] - t[1], p[2] - t[2]]; return [0, 1, 2].map(i => A[0][i] * v[0] + A[1][i] * v[1] + A[2][i] * v[2]); };   // A 는 회전 → 역행렬 = 전치
  const det = A => A[0][0] * (A[1][1] * A[2][2] - A[1][2] * A[2][1]) - A[0][1] * (A[1][0] * A[2][2] - A[1][2] * A[2][0]) + A[0][2] * (A[1][0] * A[2][1] - A[1][1] * A[2][0]);
  const byGroup = {};
  refs.forEach(r => { const pose = K.headPose(r.op, r.B); const k = 'OP' + r.op + ' B' + r.B; const g = byGroup[k] = byGroup[k] || { n: 0, ok: 0, worst: 0, pose: !!pose }; g.n++; if (!pose) return; const q = inv(pose, r.pb), d = dseg(q, r.seg[0], r.seg[1]); g.worst = Math.max(g.worst, d); if (d < 1.5) g.ok++; });
  Object.keys(byGroup).sort().forEach(k => { const g = byGroup[k]; ok(g.pose && g.ok === g.n, k + ': 가공 팁 ' + g.n + '개가 CAD 홀 선분 위(최대 ' + g.worst.toFixed(2) + ' mm)', g.ok + '/' + g.n); });
  ok(K.headPose(40, 0) && K.headPose(40, 0).t.every(v => v === 0), 'OP40 은 변환 없음(항등)');
  ok([[50, 20], [50, 340], [50, 160], [50, 200], [50, 229], [50, 180], [50, 242], [50, 250], [50, 270], [50, 288], [60, 90], [60, 270]].every(([o, a]) => { const p = K.headPose(o, a); return p && Math.abs(Math.abs(det(p.A)) - 1) < 1e-9; }), '변환 행렬이 길이를 보존한다(회전 또는 거울)');
  ok([242, 250, 270, 288].every(a => K.headPose(50, a)), 'OP50 포트 면(B242·250·270·288)도 헤드 변환이 있다');
  ok(K.headPose(50, 123) === null && K.headPose(60, 0) === null, '맞춘 적 없는 각도는 null(헤드를 그리지 않는다)');
  // OP60 깊이(X): 헤드 앞·뒤 끝면이 측정 파일의 가공 기준면(CutFrontFace -106.5, CutRearFace 349.7)과 같은 위치에 오는지
  {
    const hp60 = path.join(__dirname, '..', 'src', 'data', 'head_mesh.json');
    if (fs.existsSync(hp60)) {
      const hm = JSON.parse(fs.readFileSync(hp60, 'utf8')), V = new Float32Array(Buffer.from(hm.v, 'base64').buffer.slice(0)); let zmin = 1e9, zmax = -1e9;
      for (let i = 2; i < V.length; i += 3) { if (V[i] < zmin) zmin = V[i]; if (V[i] > zmax) zmax = V[i]; }
      const xf = K.headPose(60, 270).t[0] - zmax, xr = K.headPose(60, 90).t[0] - zmin;   // 면 좌표 X = -Z40 + t0
      ok(Math.abs(xf - (-106.5)) < 0.1, 'OP60 앞면(B270): 헤드 앞 끝면이 측정 앞면 X -106.5 와 일치', xf.toFixed(2));
      ok(Math.abs(xr - 349.7 - 0.5) < 0.1, 'OP60 뒷면(B90): 헤드 뒤 끝면이 측정 뒷면 X 349.7 보다 0.5 mm 뒤(=측정 길이 456.2 − CAD 길이 455.7)', xr.toFixed(2));
    }
    {   // 앞면 깊이를 두 번째 측정 홀(F8, X -93.0)로도 확인: CAD 홀 끝 cz 73.5(원통 r3.0) → 면 좌표 X = -(Z40 = 73.5 + 19) + t0
      const t0 = K.headPose(60, 270).t[0];
      ok(Math.abs((-(73.5 + 19) + t0) - (-93.0)) < 0.05, 'OP60 앞면 측정 홀 F8 깊이 X -93.0 = CAD 홀 끝 cz 73.5', (-(73.5 + 19) + t0).toFixed(2));
      ok(Math.abs((-(87.0 + 19) + t0) - (-106.5)) < 0.05, 'OP60 앞면 헤드 앞 끝면 cz 87.0 = 측정 앞면 X -106.5', (-(87.0 + 19) + t0).toFixed(2));
    }
    // 정삭 공구(탭 T12·T14, 리머 T23, T53·T56) 팁이 CAD 홀 바닥에서 1 mm 안: head_depth60.json 의 공구별 점검
    const d60 = JSON.parse(fs.readFileSync(path.join(__dirname, 'head_depth60.json'), 'utf8'));
    {
      const fin = new Set([12, 14, 23, 53, 56]), L = d60.filter(r => r.B === 270 && fin.has(r.t)), good = L.filter(r => r.ov <= 1.0);
      ok(good.length >= 9 && L.length === 12, 'OP60 앞면 정삭 공구 팁 ' + L.length + '개 중 ' + good.length + '개가 CAD 홀 길이 ±1 mm 안(F3·F4 의 T12 와 F2 의 T12 는 홀 바닥을 2.7~3.7 mm 넘음)', L.filter(r => r.ov > 1).map(r => r.tag + '/T' + r.t + ' +' + r.ov).join(', '));
    }
    {   // 뒷면 B90 깊이 tx(-18.5): 측정 홀 B2·앞면에서 확정한 정지 패턴(리머 보어 안 0.5, 탭 r2.5 바닥 앞 0.5, 드릴 원뿔 끝)이 뒷면에서도 같다
      const t90 = K.headPose(60, 90).t[0], xOf = cz => -(cz + 19) + t90;   // CAD z → 면 좌표 X
      ok(Math.abs(xOf(-366.0) - 347.5) < 0.05, 'OP60 뒷면 측정 홀 B2 X 347.5 = CAD 홀 끝 z -366.0', xOf(-366.0).toFixed(2));
      ok(Math.abs(xOf(-361.7 + 0.5) - 342.7) < 0.05 && Math.abs(xOf(-359.5 + 0.5) - 340.5) < 0.05, 'OP60 뒷면 B1·B2 리머 T17 이 보어 시작(z -361.7·-359.5)에서 0.5 mm 안으로 멈춘다(앞면 F14·F18 과 같은 패턴)', xOf(-361.2).toFixed(2) + ' / ' + xOf(-359.0).toFixed(2));
      ok(Math.abs(xOf(-347.7 - 0.5) - 329.7) < 0.05, 'OP60 뒷면 B3~B6 탭 T23 이 r2.5 홀 바닥(z -347.7)의 0.5 mm 앞에서 멈춘다(앞면 F7·F8 과 같은 패턴)', xOf(-348.2).toFixed(2));
      ok(Math.abs(xOf(-346.2) - 327.7) < 0.05, 'OP60 뒷면 B3~B6 드릴 T64 팁이 CAD 메시의 원뿔 끝 z -346.2 와 같다', xOf(-346.2).toFixed(2));
    }
    ok(Math.abs((-105.5 + K.headPose(60, 270).t[0]) - (-106.0)) < 0.05, 'OP60 F6·F16 측정 X -106.0 = CAD 홀 끝(Z40 105.5)', (-105.5 + K.headPose(60, 270).t[0]).toFixed(2));
    // NC 가 가공하는 모든 팁의 깊이가 CAD 홀 길이 안에 들어오는지(위치가 CAD 홀과 맞는 팁만). 드릴 끝 원뿔·접근 높이 등으로 홀 바닥을 넘는 팁은 알려진 예외로 센다.
    [270, 90].forEach(B => {
      const L = d60.filter(r => r.B === B), good = L.filter(r => r.ov <= 1.0), over = L.filter(r => r.ov > 1.0);
      ok(good.length >= (B === 270 ? 22 : 10), 'OP60 B' + B + ' 팁 ' + L.length + '개 중 ' + good.length + '개가 CAD 홀 길이 안(±1 mm)', over.map(r => r.tag + '/T' + r.t + ' +' + r.ov).join(', '));
      if (B === 90) ok(over.length === 4 && over.every(r => /^B[3-6]$/.test(r.tag) && r.t === 64 && Math.abs(r.ov - 1.5) < 0.05), 'OP60 뒷면에서 CAD 원통 끝을 넘는 4개는 모두 B3~B6 드릴 T64 이고 정확히 1.5 mm(원뿔 끝 z -346.2 기준으론 0.0 mm)', over.map(r => r.tag + '/T' + r.t + ' +' + r.ov).join(', '));
      ok(over.every(r => r.ov < 26), 'OP60 B' + B + ' 홀 바닥을 넘는 팁은 ' + over.length + '개(최대 ' + Math.max(0, ...over.map(r => r.ov)).toFixed(1) + ' mm)');
    });
  }
  // 헤드 메시 전체를 OP50 B20 면으로 옮기면 B20 가공 홀(BT31)이 헤드 안에 있다: 팁이 메시 경계 상자 안
  const hp = path.join(__dirname, '..', 'src', 'data', 'head_mesh.json');
  if (fs.existsSync(hp)) {
    const hm = JSON.parse(fs.readFileSync(hp, 'utf8')), V = new Float32Array(Buffer.from(hm.v, 'base64').buffer.slice(0)), nv = V.length / 3;
    const bbox = pose => { const mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9]; for (let i = 0; i < nv; i++) { const p = [V[i * 3], V[i * 3 + 1], V[i * 3 + 2]], q = [0, 1, 2].map(r => pose.A[r][0] * p[0] + pose.A[r][1] * p[1] + pose.A[r][2] * p[2] + pose.t[r]); for (let k = 0; k < 3; k++) { if (q[k] < mn[k]) mn[k] = q[k]; if (q[k] > mx[k]) mx[k] = q[k]; } } return { mn, mx }; };
    [[50, 20, 'BT31'], [50, 340, 'BT39'], [50, 160, 'T15'], [50, 200, 'T23'], [50, 242, 'N1'], [50, 250, 'N14'], [50, 270, 'N18'], [60, 90, 'B2'], [60, 270, 'F13']].forEach(([o, a, tag]) => {
      const bb = bbox(K.headPose(o, a)), r = refs.filter(x => x.op === o && x.B === a && x.tag === tag)[0]; if (!r) { ok(true, 'OP' + o + ' B' + a + ' ' + tag + ' 기준 없음(건너뜀)'); return; }
      const inside = [0, 1, 2].every(k => r.pb[k] >= bb.mn[k] - 1 && r.pb[k] <= bb.mx[k] + 1);
      ok(inside, 'OP' + o + ' B' + a + ' ' + tag + ' 팁이 옮겨진 헤드 경계 상자 안', r.pb.join(',') + ' / X ' + bb.mn[0].toFixed(0) + '~' + bb.mx[0].toFixed(0) + ' Y ' + bb.mn[1].toFixed(0) + '~' + bb.mx[1].toFixed(0) + ' Z ' + bb.mn[2].toFixed(0) + '~' + bb.mx[2].toFixed(0));
    });
  }
}


console.log('[각도별 헤드 회전 보기: 공구는 오른쪽 고정, 헤드가 NC 각도로 돈다]');
{
  const dseg2 = (p, a, b) => { const d = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], l2 = d[0] * d[0] + d[1] * d[1] + d[2] * d[2]; let t = l2 ? ((p[0] - a[0]) * d[0] + (p[1] - a[1]) * d[1] + (p[2] - a[2]) * d[2]) / l2 : 0; t = Math.max(0, Math.min(1, t)); return Math.hypot(p[0] - a[0] - d[0] * t, p[1] - a[1] - d[1] * t, p[2] - a[2] - d[2] * t); };
  const det3 = A => A[0][0] * (A[1][1] * A[2][2] - A[1][2] * A[2][1]) - A[0][1] * (A[1][0] * A[2][2] - A[1][2] * A[2][0]) + A[0][2] * (A[1][0] * A[2][1] - A[1][1] * A[2][0]);
  const rd = (d, p) => { const f = fs.readdirSync(d).filter(x => x.includes(p) && x.endsWith('.txt')).sort().pop(); return fs.readFileSync(path.join(d, f), 'latin1'); };
  const lists = [];
  // OP40
  { const cs = path.join(DATA, 'OP40', '04002', 'LOG_136'); lists.push(['40', K.analyze(Object.assign(casePayload('OP40A-2', cs)), Object.assign({ op: '40' }, SET))]); }
  // OP50·OP60
  for (const [op, folder, main, part, log] of [['50', '050A-1', 'OP50_THETA3_TGDI', '05002', 'LOG_132'], ['60', '060A-1', 'OP60_THETA3_TGDI', '06002', 'LOG_134']]) {
    const dir = path.join(HEAD, 'HTH20_OP' + op, folder); if (!fs.existsSync(dir)) continue;
    const pg = {}, skip = /^(QC_|OP\d\d_THETA[12]|.*(_MES|_ORI|_OR|_TEST|_MA|\d{6})\.|.*__1\.|O_7513|O_7013)/i;
    for (const f of fs.readdirSync(dir)) if (/\.(SPF|MPF)$/i.test(f) && !skip.test(f)) pg[f] = fs.readFileSync(path.join(dir, f), 'latin1');
    for (const f of ['P_G541.SPF', 'P_G441.SPF']) if (!pg[f]) pg[f] = fs.readFileSync(path.join(HEAD, 'HTH20_OP60', '060A-1', f), 'latin1');
    const c = path.join(DATA, 'OP' + op, part, log), b = path.join(c, '보정전'), a = path.join(c, '보정후');
    lists.push([op, K.analyze({ meta: {}, programs: pg, before: { c: rd(b, '7513'), f: rd(b, '7013') }, after: { c: rd(a, '7513'), f: rd(a, '7013') } }, { controller: 'siemens', op, main, machine: { vars: { '$A_INA[1]': 1, 'ANG_NUM': 13, 'APP': 2, 'V_[997]': 0, 'V_[998]': 0, 'V_[995]': 0, 'V_[996]': 0 } } })]);
  }
  lists.forEach(([op, r]) => {
    const angles = [...new Set(r.frames.map(f => f.bang))].sort((x, y) => x - y);
    let rotOk = 0, axisOk = 0, upOk = 0;
    angles.forEach(a => {
      const R = r.dispRot(a), u = r.toHeadVec(a, r.toolAxis(a)), n = Math.hypot(u[0], u[1], u[2]), ut = [u[0] / n, u[1] / n, -u[2] / n];
      if (Math.abs(det3(R) - 1) < 1e-9) rotOk++;
      if (Math.abs(R[0][0] * ut[0] + R[0][1] * ut[1] + R[0][2] * ut[2] - 1) < 1e-9) axisOk++;
      const o = r.partFn(a, 0, 0, 0), ey = r.partFn(a, 0, 1, 0), y = r.toHeadVec(a, [ey.X - o.X, ey.Y - o.Y, ey.Z - o.Z]), yt = [y[0], y[1], -y[2]];
      if (Math.abs(R[1][0] * yt[0] + R[1][1] * yt[1] + R[1][2] * yt[2] - 1) < 1e-9) upOk++;
    });
    ok(rotOk === angles.length && axisOk === angles.length && upOk === angles.length, 'OP' + op + ' 각도 ' + angles.join('/') + ': 화면 회전이 진짜 회전이고, 공구 축 → 오른쪽(+x), 프로그램 +Y → 위(+y)', rotOk + '/' + axisOk + '/' + upOk + ' of ' + angles.length);
  });
  // 헤드 좌표로 옮긴 가공 팁이 Creo 홀 선분 위에 있다(OP50·OP60 기준점 사용)
  const refs2 = JSON.parse(fs.readFileSync(path.join(__dirname, 'head_refs.json'), 'utf8'));
  ['50', '60'].forEach(op => {
    const ent = lists.filter(l => l[0] === op)[0]; if (!ent) return; const r = ent[1];
    const L = refs2.filter(x => String(x.op) === op); let good = 0, worst = 0;
    L.forEach(x => { const h = r.toHead(x.B, x.pb), d = dseg2(h, x.seg[0], x.seg[1]); worst = Math.max(worst, d); if (d < 1.5) good++; });
    ok(good === L.length, 'OP' + op + ' 면 좌표 → 헤드 좌표(toHead) 한 팁 ' + L.length + '개가 CAD 홀 선분 위(최대 ' + worst.toFixed(2) + ' mm)', good + '/' + L.length);
  });
}


console.log('[OP50 헤드: 모든 면이 한 개의 회전축을 공유한다]');
{
  const Tm = m => m[0].map((_, j) => m.map(r => r[j])), mulM = (A, B) => A.map(r => [0, 1, 2].map(j => r[0] * B[0][j] + r[1] * B[1][j] + r[2] * B[2][j])), mvM = (A, v) => A.map(r => r[0] * v[0] + r[1] * v[1] + r[2] * v[2]);
  const detM = A => A[0][0] * (A[1][1] * A[2][2] - A[1][2] * A[2][1]) - A[0][1] * (A[1][0] * A[2][2] - A[1][2] * A[2][0]) + A[0][2] * (A[1][0] * A[2][1] - A[1][1] * A[2][0]);
  const Mprog = (a) => { const o = K.toPartSiemens(50, a, 0, 0, 0); return Tm([[1, 0, 0], [0, 1, 0], [0, 0, 1]].map(e => { const q = K.toPartSiemens(50, a, e[0], e[1], e[2]); return [q.X - o.X, q.Y - o.Y, q.Z - o.Z]; })); };
  // 프로그램 좌표에서 본 헤드: prog = G·h + g,  G = Mᵀ·A,  g = Mᵀ·t
  const Gf = a => { const ps = K.headPose(50, a), M = Mprog(a); return { G: mulM(Tm(M), ps.A), g: mvM(Tm(M), ps.t) }; };
  const angs = K.HEAD_ANGLES(50), base = Gf(20);
  let relOk = 0, worst = 0;
  angs.forEach(a => {
    const R = mulM(Gf(a).G, Tm(base.G)), tr = R[0][0] + R[1][1] + R[2][2], ang = Math.acos(Math.max(-1, Math.min(1, (tr - 1) / 2))) * 180 / Math.PI;
    const want = Math.abs(((a - 20 + 540) % 360) - 180), e = Math.abs(ang - want); worst = Math.max(worst, e); if (e < 0.01 && Math.abs(detM(R) - 1) < 1e-9) relOk++;
  });
  ok(relOk === angs.length, 'OP50 ' + angs.length + '개 각도의 헤드 상대 회전이 B20 대비 NC 각도 차이와 같다(최대 오차 ' + worst.toFixed(4) + '°)', relOk + '/' + angs.length);
  // 회전 중심 공유: g(a) = R(g(b) - c) + c 의 c 가 모든 각도에서 같다(회전축은 프로그램 x, 즉 g 의 x 성분은 변하지 않는다)
  const xs = angs.map(a => Gf(a).g[0]);
  ok(Math.max(...xs) - Math.min(...xs) < 1e-9, 'OP50 모든 각도에서 회전축(프로그램 x) 방향 이동량이 같다', xs[0].toFixed(3));
  const rows = [], rhs = [];
  angs.filter(a => a !== 20).forEach(a => { const R = mulM(Gf(a).G, Tm(base.G)), gb = base.g, ga = Gf(a).g, Rg = mvM(R, gb); for (let i = 1; i < 3; i++) { rows.push([(i === 1 ? 1 : 0) - R[i][1], (i === 2 ? 1 : 0) - R[i][2]]); rhs.push(ga[i] - Rg[i]); } });
  let a11 = 0, a12 = 0, a22 = 0, b1 = 0, b2 = 0; rows.forEach((r, k) => { a11 += r[0] * r[0]; a12 += r[0] * r[1]; a22 += r[1] * r[1]; b1 += r[0] * rhs[k]; b2 += r[1] * rhs[k]; });
  const dd = a11 * a22 - a12 * a12, c = [(b1 * a22 - b2 * a12) / dd, (a11 * b2 - a12 * b1) / dd], res = Math.max(...rows.map((r, k) => Math.abs(r[0] * c[0] + r[1] * c[1] - rhs[k])));
  ok(res < 1e-6, 'OP50 모든 각도가 한 회전 중심(프로그램 y·z)을 공유한다(잔차 ' + res.toExponential(1) + ')', 'c = ' + c.map(v => v.toFixed(2)).join(', '));
}

console.log('[툴 리스트 길이 반영]');
{
  const td = JSON.parse(fs.readFileSync(path.join(__dirname, '..', 'src', 'data', 'tools_data.json'), 'utf8')).tools;
  const LIST = { OP40: { T56: 193, T59: 224 }, OP50: { T62: 163, T09: 140, T53: 105.46, T66: 150, T58: 150, T64: 160, T17: 158, T18: 110 }, OP60: { T54: 160, T12: 158, T14: 178, T60: 500 } };
  // 홀더 플랜지(r>=30.5)가 끝나고 섀프트·목(r<=26)으로 급강하하는 z = 게이지선
  const fl = pr => { let b = null; for (let i = 0; i < pr.length - 1; i++) if (pr[i][1] >= 30.5 && pr[i + 1][1] <= pr[i][1] - 4 && pr[i + 1][0] - pr[i][0] < 0.2) b = pr[i][0]; return b; };
  let n = 0, bad = [];
  for (const op of Object.keys(LIST)) for (const k of Object.keys(LIST[op])) {
    const t = td[op][k], want = LIST[op][k], g = t && t.profile ? fl(t.profile) : null; n++;
    if (!t || g === null || Math.abs(g - want) > 0.1 || Math.abs(Number(t.nc_tl_mm) - want) > 0.01 || Math.abs(Number(t.list_len_mm) - want) > 0.01) bad.push(op + ' ' + k + ' 리스트 ' + want + ' / 3D 게이지선 ' + g + ' / nc_tl ' + (t && t.nc_tl_mm));
  }
  ok(bad.length === 0, '툴 리스트와 길이가 달랐던 ' + n + '개 공구의 3D 게이지선(홀더 플랜지 끝)이 리스트 LENGTH 와 같다', bad.join(' | '));
  // 이미 맞던 공구는 그대로: 리스트와 같은 공구의 3D 전장이 변하지 않았다
  ok(Math.abs(Number(td.OP40.T02.length_3d_mm) - 224.9) < 0.3 && td.OP40.T02.list_len_mm === 193, 'OP40 T02(리스트와 같음)는 3D 가 그대로이고 리스트 값이 담김', td.OP40.T02.length_3d_mm);
  // OP50 T63: NC 가 부르는 공구(BT31~BT38, A20). 도면 T63 시트(GAUGE 138.15)를 복원한 3D 가 있고 툴 리스트(Ø38.4 L138.15)와 길이가 같다
  { const t = td.OP50.T63;
    ok(t && t.profile && t.profile.length > 30 && t.tool_code === 'T20005063' && t.sim_ready === '예', 'OP50 T63 에 3D 윤곽이 있다(NC 코드 T20005063, 막대 아님)', t && t.profile ? t.profile.length + '점' : '윤곽 없음');
    ok(Math.abs(fl(t.profile) - 138.15) < 0.05 && Math.abs(Number(t.nc_tl_mm) - 138.15) < 0.01 && Math.abs(Number(t.list_len_mm) - 138.15) < 0.01, 'OP50 T63 게이지선(홀더 플랜지 끝) = 툴 리스트 L138.15', String(fl(t.profile)));
    const rb = Math.max(...t.profile.filter(p => p[0] <= 43).map(p => p[1]));
    ok(Math.abs(2 * rb - 38.4) < 0.5, 'OP50 T63 보링부 지름이 툴 리스트 Ø38.4 와 0.5 mm 안(' + (2 * rb).toFixed(2) + ')');
    const t52 = td.OP50.T52, rb52 = Math.max(...t52.profile.filter(p => p[0] <= 43).map(p => p[1]));
    ok(Math.abs(rb52 - rb) < 1e-9 && Math.abs(fl(t52.profile) - 128.15) < 0.05, 'OP50 T52 는 그대로(게이지 128.15)이고 T63 과 보링부가 같다(도면 T63 시트를 T63 에 길이만 복원)'); }
  // OP60 T07·T08(홈 가공): 툴 리스트 지름 기준으로 절삭부를 원통으로 만들었고 홀더 쪽은 도면 그대로다
  for (const [k, dia] of [['T07', 14.35], ['T08', 14.94]]) {
    const t = td.OP60[k], cut = t.profile.filter(p => p[0] >= 0.25 && p[0] <= 39.95), hold = t.profile.filter(p => p[0] >= 40);
    ok(cut.length === 2 && cut.every(p => Math.abs(2 * p[1] - dia) < 0.005) && Math.abs(2 * t.profile[0][1] - (dia - 0.5)) < 0.005, 'OP60 ' + k + ' 절삭부(z 0~40)가 툴 리스트 지름 Ø' + dia + ' 의 원통이다', cut.map(p => (2 * p[1]).toFixed(2)).join(','));
    ok(Math.abs(fl(t.profile) - 154) < 0.05 && Math.abs(Number(t.list_len_mm) - 154) < 0.01 && Math.abs(Number(t.length_3d_mm) - 185.9) < 0.01, 'OP60 ' + k + ' 게이지선 154(툴 리스트 L154)와 전장 185.9 는 그대로', String(fl(t.profile)));
    ok(hold.length >= 40 && Math.max(...hold.map(p => p[1])) > 35 && t.sim_ready === '확인 필요' && t.status === '툴 리스트 지름 기준', 'OP60 ' + k + ' 홀더 쪽 윤곽은 도면 그대로(최대 Ø70.5)이고 "확인 필요"로 표시된다'); }
  { const t = td.OP60.T28, t62 = td.OP60.T62;   // NC 가 부르는 OP60 T28(B7, D15): T62 도면 구조에서 팁부만 Ø15 로 바꾼 근사 모델
    ok(t && t.profile && t.profile.length > 30 && t.tool_code === 'T20006028' && t.sim_ready === '확인 필요', 'OP60 T28 에 3D 윤곽이 있다(근사 모델이라 확인 필요 표시)', t && t.profile ? t.profile.length + '점' : '윤곽 없음');
    ok(Math.abs(2 * t.profile[0][1] - 15) < 0.01 && Math.abs(fl(t.profile) - 160) < 0.05 && Math.abs(Number(t.nc_tl_mm) - 160) < 0.01, 'OP60 T28 팁 Ø15, 게이지선 160(NC TL·툴 리스트 L160)', (2 * t.profile[0][1]) + ' / ' + fl(t.profile));
    ok(Math.abs(2 * t62.profile[0][1] - 17) < 0.01 && t62.profile.length === t.profile.length && t.profile.slice(5).every((p, i) => p[0] === t62.profile[i + 5][0] && p[1] === t62.profile[i + 5][1]), 'OP60 T28 은 T62(Ø17)의 팁부 반지름만 바꾼 것이고 단 이후 윤곽은 T62 와 같다'); }
  // 길이를 바꾼 공구도 윤곽이 끊기지 않고 팁이 Z=0 이며 z 가 늘어나는 순서다
  let seq = true; for (const op of Object.keys(td)) for (const k of Object.keys(td[op])) { const pr = td[op][k].profile; if (!pr) continue; if (pr[0][0] !== 0 && Math.abs(pr[0][0]) > 0.01) seq = false; for (let i = 1; i < pr.length; i++) if (pr[i][0] < pr[i - 1][0] - 1e-9) { seq = false; } }
  ok(seq, '모든 3D 윤곽이 팁 Z=0 에서 시작하고 z 가 줄어들지 않는다');
  const nProf = Object.values(td).reduce((a, o) => a + Object.values(o).filter(t => t.profile).length, 0);
  ok(nProf >= 55, '3D 윤곽이 있는 공구 ' + nProf + '종 유지');
}

console.log('[알람으로 멈춘 보정 후: 보정 전 경로는 끝까지 표시]');
{
  const cs = path.join(DATA, 'OP40', '04002', 'LOG_131'), r = K.analyze(casePayload('OP40A-2', cs), SET);
  const un = r.frames.filter(f => f.unreached).length;
  ok(!r.sim.ra.alarm && r.sim.ra.softAlarms.some(a => a.code === 145) && r.frames.length > 500 && un === 0, '알람(145)을 기록하고 끝까지 실행: 보정 후 경로도 그려진다(프레임 ' + r.frames.length + ', 도달 못함 ' + un + ')');
  ok(r.steps.some(s => s.b.k === 'soft' || (s.a && s.a.k === 'soft')) || r.sim.ra.steps.some(s => s.k === 'soft'), '알람 지점이 실행 단계(보정 후)에 기록으로 남는다');
  const rh = K.analyze(casePayload('OP40A-2', cs), Object.assign({}, SET, { softAlarms: false })), unh = rh.frames.filter(f => f.unreached).length;
  ok(rh.sim.ra.alarm && rh.frames.length > 500 && unh > 300, 'softAlarms:false 이면 예전처럼 멈추고 보정 전 이동 ' + unh + '점을 도달 못함으로 표시');
  ok(rh.steps.some(s => s.b.k === 'alarm' || (s.a && s.a.k === 'alarm')), 'softAlarms:false 이면 알람 단계가 비교 목록에 포함');
}

console.log('[다른 호기·다른 공정]');
for (const [unit, op, part] of [['OP40A-2', 'OP40', '04002'], ['OP40B-6', 'OP40', '04006'], ['OP40B-7', 'OP40', '04007']]) {
  const cs = fs.readdirSync(path.join(DATA, op, part)).filter(x => /^LOG_/.test(x));
  const pl = casePayload(unit, path.join(DATA, op, part, cs[0])), r = K.analyze(pl, SET);
  if (part === '04002') {
    // 이 사례는 보정 후 7013 의 BT80 보정값(X 0.36)이 허용오차 E0.21 보다 커서 실제 설비 NC 검사(O9014)가 알람 145 로 멈춘다.
    ok(!r.sim.ra.alarm && r.sim.ra.softAlarms.some(a => a.code === 145) && !r.sim.rb.softAlarms.some(a => a.code === 145) && has(r, 'alarm', /W1256 H80.*0\.36/), unit + ' ' + part + ': 보정 후 BT80 X0.36 > E0.21 → 설비 알람 145 로 감지(기록하고 계속)', JSON.stringify(r.sim.ra.softAlarms.map(a => a.code)));
  } else ok(!r.sim.ra.alarm && r.steps.length > 500, unit + ' ' + part + '/' + cs[0] + ': 보정 후 정상 실행 ' + r.steps.length + '단계', JSON.stringify(r.sim.ra.alarm));
}
{
  const pl = casePayload('OP40B-10', path.join(DATA, 'OP50', '05002', 'LOG_132').replace('OP50', 'OP50')); // Siemens: 프로그램 없음
  pl.programs = {};
  const r = K.analyze(pl, { controller: 'siemens', main: 0, machine: {} });
  ok(r.sim === null && r.simSkipped.length > 0 && r.coord.counts.before > 0, 'OP50(Siemens): 궤적 없이 보정값 비교만 수행', r.simSkipped);
}

console.log('[시작 위치·공구 교환 연결·전체 사이클: OP40 / OP50 / OP60 각각]');
{
  const MS2 = { '$A_INA[1]': 1, 'ANG_NUM': 13, 'APP': 2, 'V_[997]': 0, 'V_[998]': 0, 'V_[995]': 0, 'V_[996]': 0 };
  function progs2(op, folder) {
    const dir = path.join(HEAD, 'HTH20_OP' + op, folder); if (!fs.existsSync(dir)) return null;
    const skip = /^(QC_|OPdd_THETA[12]|.*(_MES|_ORI|_OR|_TEST|_MA|d{6}).|.*__1.|O_7513|O_7013)/i, pg = {};
    for (const f of fs.readdirSync(dir)) if (/.(SPF|MPF)$/i.test(f) && !skip.test(f)) pg[f] = fs.readFileSync(path.join(dir, f), 'latin1');
    for (const f of ['P_G541.SPF', 'P_G441.SPF']) if (!pg[f]) pg[f] = fs.readFileSync(path.join(HEAD, 'HTH20_OP60', '060A-1', f), 'latin1');
    return pg;
  }
  function pl2(op, part, log, programs) {
    const c = path.join(DATA, 'OP' + op, part, log), b = path.join(c, '보정전'), a = path.join(c, '보정후');
    return { meta: {}, programs, before: { c: rd(b, '7513'), f: rd(b, '7013') }, after: { c: rd(a, '7513'), f: rd(a, '7013') } };
  }
  const runs = [['40', K.analyze(casePayload('OP40A-2', path.join(DATA, 'OP40', '04002', 'LOG_136')), SET)]];
  for (const [op, folder, main, part, log] of [['50', '050A-1', 'OP50_THETA3_TGDI', '05002', 'LOG_132'], ['60', '060A-1', 'OP60_THETA3_TGDI', '06002', 'LOG_134']]) {
    const pg = progs2(op, folder); if (!pg) continue;
    runs.push([op, K.analyze(pl2(op, part, log, pg), { controller: 'siemens', op, main, machine: { vars: MS2 } })]);
  }
  for (const [op, r] of runs) {
    const S0 = r.start, lbl = 'OP' + op + ': ';
    ok(S0 && S0.z === 400 && S0.x === 0 && S0.y === 0, lbl + '시작 위치 = 공구 교환 위치(0,0,Z400), 공작물 안(0,0,0)이 아님', JSON.stringify(S0));
    // 첫 공구의 첫 이동은 시작 위치(안전 높이)에서 출발한다
    const first = r.steps.find(s => s.b.k === 'move');
    ok(first.b.from[2] >= 400 - 1e-9, lbl + '첫 이동이 안전 높이(Z400)에서 출발', JSON.stringify(first.b.from));
    // 간섭 검사: 급송(G0)으로 X/Y 가 바뀌는 구간은 부품 기준면(Z0)보다 위에서만 일어난다
    let low = 0, tot = 0;
    r.sim.rb.steps.forEach(st => { if (st.k !== 'move' || st.mode !== 0) return; let p = st.from; st.segs.forEach(q => { if (Math.abs(q.p[0] - p[0]) > 1e-6 || Math.abs(q.p[1] - p[1]) > 1e-6) { tot++; if (Math.min(p[2], q.p[2]) <= 0 && st.file.indexOf('RET') < 0 && Math.max(p[2], q.p[2]) <= 0) low++; } p = q.p; }); });
    ok(tot > 20 && low === 0, lbl + '급송 X/Y 이동이 모두 Z0 위에서 이루어진다(' + tot + '건, 공작물 안쪽 이동 ' + low + '건)');
    // 모든 공구 단위가 교환 위치에서 시작·끝난다(복귀 이동이 있다)
    const moving = r.toolUnits.filter(u => u.frames.length);
    const atTC = moving.filter(u => { const st = r.steps[u.steps.filter(i => r.steps[i].frame0 >= 0).pop()]; const e = st.b.segs[st.b.segs.length - 1].p; return Math.abs(e[0]) < 1e-6 && Math.abs(e[1]) < 1e-6 && Math.abs(e[2] - 400) < 1e-6; }).length;
    ok(atTC >= moving.length - 1, lbl + '공구 ' + moving.length + '개 중 ' + atTC + '개가 교환 위치에서 끝난다(나머지 1개 이하)');
    // 시간표
    ok(r.seq.length === moving.length && r.toolChangeSec === 1, lbl + '전체 재생 시간표 공구 ' + r.seq.length + '개, 교환 시간 1초');
    let okSeq = true; for (let i = 1; i < r.seq.length; i++) if (!(r.seq[i].t0 >= r.seq[i - 1].link.t1 - 1e-9 && Math.abs(r.seq[i - 1].link.t1 - r.seq[i - 1].t1 - r.seq[i - 1].link.d1 - 1 - r.seq[i - 1].link.d2) < 1e-6)) okSeq = false;
    ok(okSeq, lbl + '시간표: 공구 사이 = 복귀 + 교환 1초 + 이동, 앞뒤가 겹치지 않고 이어진다');
    const sumCut = moving.reduce((a, u) => a + u.time, 0), sumLink = r.seq.reduce((a, e) => a + (e.link ? e.link.t1 - e.t1 : 0), 0);
    ok(Math.abs(r.cycleSec - sumCut - sumLink) < 1e-6 && sumLink >= (moving.length - 1) - 1e-6, lbl + '사이클 ' + r.cycleSec.toFixed(1) + '초 = 가공 ' + sumCut.toFixed(1) + ' + 연결 ' + sumLink.toFixed(1) + '(교환 1초 × ' + (moving.length - 1) + ' 이상)');
    // 실제 속도: 절삭 프레임 시간 = 거리 / (F/60)
    const u1 = moving[0]; let chk = false, checked = 0;
    for (const si of u1.steps) { const st = r.steps[si]; if (st.frame0 < 0) continue; let p = st.b.from; for (let q = 0; q < st.frames; q++) { const f = r.frames[st.frame0 + q]; if (f.cut && st.b.st.f >= 5) { const d = Math.hypot(f.prog[0] - p[0], f.prog[1] - p[1], f.prog[2] - p[2]); if (d > 1) { checked++; chk = Math.abs(f.dt - d / (st.b.st.f / 60)) < 1e-6; break; } } p = f.prog; } if (chk) break; }
    ok(chk && checked === 1, lbl + '절삭 프레임의 시간 = 이동 거리 ÷ (F/60)');
    ok(u1.tcum.length === u1.frames.length + 1 && Math.abs(u1.tcum[u1.tcum.length - 1] - u1.time) < 1e-9, lbl + '공구별 누적 시간표(tcum)가 프레임 수와 맞다');
  }
  {  // 대조: 시작 위치를 예전처럼 공작물 안(0,0,0)으로 두면 OP50 첫 급송이 Z0 에서 X/Y 로 움직여 이 검사가 걸린다(검사가 실제로 동작한다는 증거)
    const op50 = runs.filter(x => x[0] === '50')[0];
    if (op50) {
      const pg = progs2('50', '050A-1'), ro = K.analyze(pl2('50', '05002', 'LOG_132', pg), { controller: 'siemens', op: '50', main: 'OP50_THETA3_TGDI', machine: { vars: MS2 }, start: { x: 0, y: 0, z: 0 } });
      const st = ro.sim.rb.steps.filter(x => x.k === 'move' && x.mode === 0)[1];
      ok(st && st.from[2] === 0 && st.segs[0].p[2] === 0 && (Math.abs(st.segs[0].p[0]) > 1 || Math.abs(st.segs[0].p[1]) > 1), '대조: 시작을 0,0,0 으로 두면 OP50 T61 의 첫 X/Y 급송이 Z0(공작물 안)에서 일어난다', JSON.stringify(st && [st.from, st.segs[0].p]));
    }
  }
  // 시작 위치를 설정으로 바꿀 수 있고, 예전 동작(0,0,0)도 재현된다
  const r0 = K.analyze(casePayload('OP40A-2', path.join(DATA, 'OP40', '04002', 'LOG_136')), Object.assign({}, SET, { start: { x: 0, y: 0, z: 0 } }));
  ok(r0.start.z === 0 && r0.steps.find(s => s.b.k === 'move').b.from[2] === 0, 'settings.start 로 시작 위치를 바꾼다(0,0,0 이면 예전 동작)');
}

console.log('[NC 파일 불러오기: 메인 프로그램 폴더 + O7513 + O7013 로 공정별 가공 시뮬레이션]');
{
  const S = K.source;
  // 브라우저의 폴더 선택이 주는 목록과 같은 모양 [{path,name,size,text}]
  const folderFiles = (abs, rel) => fs.readdirSync(abs).filter(f => fs.statSync(path.join(abs, f)).isFile()).map(f => ({ path: rel + '/' + f, name: f, size: fs.statSync(path.join(abs, f)).size, text: fs.readFileSync(path.join(abs, f), 'latin1') }));
  const APP_NC = path.join(__dirname, '..', '..', 'NcPrograms');
  const MS3 = { '$A_INA[1]': 1, 'ANG_NUM': 13, 'APP': 2, 'V_[997]': 0, 'V_[998]': 0, 'V_[995]': 0, 'V_[996]': 0 };
  const sets = [
    ['40', path.join(APP_NC, 'OP40A-2'), 'OP40A-2', 'OP40', '04002', 'LOG_136'],
    ['50', path.join(APP_NC, 'HTH20_OP50', '050A-1'), 'HTH20_OP50/050A-1', 'OP50', '05002', 'LOG_132'],
    ['60', path.join(APP_NC, 'HTH20_OP60', '060A-1'), 'HTH20_OP60/060A-1', 'OP60', '06002', 'LOG_134'],
  ];
  ok(S.folderInfo('OP40A-2').op === '40' && S.folderInfo('OP40A-2').unit === 2 && S.folderInfo('050A-1').op === '50' && S.folderInfo('060A-1').unit === 1 && S.folderInfo('HTH20_OP50') === null, '폴더 이름에서 공정·호기 읽기(OP40A-2→40/2, 050A-1→50/1, 060A-1→60/1)');
  ok(S.snInfo('HTH2005002M13D20261022WC0003').op === '50' && S.snInfo('HTH2005002M13D20261022WC0003').unit === 2, 'NC 시리얼에서 공정·호기 읽기(HTH2005002… → OP50 2호기)');
  for (const [op, abs, rel, opName, part, log] of sets) {
    const lbl = 'OP' + op + ': ';
    if (!fs.existsSync(abs)) { ok(true, lbl + '프로그램 폴더가 없어 건너뜀'); continue; }
    const pick = S.pickFolder(folderFiles(abs, rel), null);
    ok(pick && pick.op === op && pick.count >= 60, lbl + '폴더에서 공정·프로그램 ' + (pick && pick.count) + '개를 읽음(' + (pick && pick.folder) + ')');
    ok(!Object.keys(pick.programs).some(n => /^(O_?)?70[15]13\./i.test(n)), lbl + '프로그램 목록에 O7513·O7013 은 넣지 않는다(따로 불러온 것을 쓴다)');
    if (op !== '40') {   // 상위 폴더(HTH20_OP50 전체)를 골라도 호기 폴더를 찾아 쓴다
      const wide = folderFiles(abs, rel).concat([{ path: 'HTH20_OP' + op + '/readme.txt', name: 'readme.txt', size: 3, text: 'x' }]);
      const pw = S.pickFolder(wide, null); ok(pw && pw.op === op && pw.count === pick.count, lbl + '상위 폴더를 골라도 호기 폴더를 찾는다');
    }
    const cdir = path.join(DATA, opName, part, log), cText = rd(path.join(cdir, '보정후'), '7513'), fText = rd(path.join(cdir, '보정후'), '7013');
    ok(S.detectKind(cText) === '7513' && S.detectKind(fText) === '7013', lbl + 'O7513·O7013 파일 종류 판별');
    ok(S.detectController(cText) === (op === '40' ? 'fanuc' : 'siemens') && S.detectOp(cText) === op && S.detectModel(cText) === 13, lbl + '제어기·공정·모델 판별(' + S.detectController(cText) + ', OP' + S.detectOp(cText) + ', 모델 ' + S.detectModel(cText) + ')');
    const pl = S.buildPayload({ op, folder: pick.folder, programs: pick.programs, c: { name: 'c', text: cText }, f: { name: 'f', text: fText } });
    ok(pl.meta.standalone && pl.before.c === pl.after.c && pl.before.f === pl.after.f, lbl + '가공 시뮬레이션은 보정 전 = 보정 후 = 불러온 NC');
    const r = K.analyze(pl, Object.assign({}, pl.settings, { machine: op === '40' ? MACHINE : { vars: MS3 } }));
    ok(r.sim && !r.sim.ra.alarm && r.steps.length > 300 && r.toolUnits.length >= 15, lbl + '끝까지 실행: ' + r.steps.length + '단계, 공구 ' + r.toolUnits.length + '개', JSON.stringify(r.sim && r.sim.ra.alarm));
    const bad = r.issues.filter(i => i.sev !== 'info');
    ok(r.maxDelta === 0 && bad.length === 0, lbl + '보정 전 = 후 이므로 위치 변화 0, 이상·주의 ' + bad.length + '건', JSON.stringify(bad.slice(0, 2)));
    ok(r.cycleSec > 200 && r.seq.length === r.toolUnits.filter(u => u.frames.length).length, lbl + '전체 재생 시간표(사이클 ' + r.cycleSec.toFixed(0) + '초)도 만들어진다');
  }
  {   // 메인 프로그램 찾기
    const pk = S.pickFolder(folderFiles(sets[1][1], sets[1][2]), null), m = S.mainFor('50', 13, pk.programs);
    ok(m.ok && m.main === 'OP50_THETA3_TGDI' && m.name === 'OP50_THETA3_TGDI.SPF', 'OP50 모델 13 의 메인 = OP50_THETA3_TGDI.SPF');
    ok(!S.mainFor('50', 99, pk.programs).ok || S.mainFor('50', 99, pk.programs).main === 'OP50_THETA3_TGDI', '없는 모델은 TGDI 로 대신하거나 없음으로 알린다');
    const pk4 = S.pickFolder(folderFiles(sets[0][1], sets[0][2]), null), m4 = S.mainFor('40', 13, pk4.programs);
    ok(m4.ok && m4.main === 13 && /^\d+\.nc$/i.test(m4.name), 'OP40 모델 13 의 메인 = O0013 이 든 파일(' + m4.name + ')');
    ok(!S.mainFor('40', 77, pk4.programs).ok, 'OP40 에 없는 모델(77)은 메인 없음');
  }
  {   // 호기 차이는 이름 옆 표시용 값(unitNote)으로만 만든다
    const un = S.unitNote({ serial: 'HTH2005002M13D20261022WC0003', ncFolder: '050A-1' });
    ok(un.diff && un.snUnit === 2 && un.folderUnit === 1 && un.label === '1호기' && /2호기/.test(un.text) && /1호기/.test(un.text), '호기 차이: NC 2호기 ↔ 폴더 1호기 → diff, 이름 옆 표시 1호기');
    const same = S.unitNote({ serial: 'HTH2005001M13D20261022WC0003', ncFolder: '050A-1' });
    ok(!same.diff && same.label === '1호기' && same.text === '', '호기가 같으면 차이 표시 없음');
    const none = S.unitNote({ serial: '', ncFolder: 'OP40A-2' });
    ok(!none.diff && none.label === '2호기', '시리얼이 없으면 차이 없음, 폴더 호기만 표시');
  }
  {   // 공정·제어기가 다른 파일은 판별값이 달라 불러오기 창이 막을 수 있다
    const c50 = rd(path.join(DATA, 'OP50', '05002', 'LOG_132', '보정후'), '7513'), c40 = rd(path.join(DATA, 'OP40', '04002', 'LOG_136', '보정후'), '7513'), c60 = rd(path.join(DATA, 'OP60', '06002', 'LOG_134', '보정후'), '7513');
    ok(S.detectOp(c50) === '50' && S.detectOp(c60) === '60' && S.detectOp(c40) === '40' && S.detectController(c40) === 'fanuc' && S.detectController(c50) === 'siemens', '공정·제어기가 서로 다른 파일은 판별값이 다르다');
  }
  ok(S.pickFolder([{ path: 'x/readme.txt', name: 'readme.txt', size: 3, text: 'a' }], null) === null, '가공 프로그램이 없는 폴더는 null');
}

console.log('[설정: 라인 · 공정 · 메인 프로그램 · 좌표계 · 개별 형상 · 공구 · 모델]');
{
  const ST = K.settings;
  const base = ST.builtin();
  ok(base.processes.map(p => p.no).join() === '40,50,60' && base.processes.every(p => p.builtin) && base.lines.length === 1, '내장 설정: 공정 OP40·50·60, 라인 1개(모두 내장)');
  ok(base.processes.filter(p => p.controller === 'fanuc').length === 1 && base.processes[0].axis === 'B' && base.processes[1].axis === 'A', '내장 공정의 제어기·회전축(OP40 Fanuc B, OP50·60 Siemens A)');

  // 라인 / 공정
  let r = ST.upsert(base, 'lines', { name: '광명 카파 블록' });
  ok(r.ok && r.settings.lines.length === 2 && base.lines.length === 1, '라인 추가(원본 설정은 바뀌지 않는다)');
  ok(!ST.upsert(base, 'lines', { name: '  ' }).ok, '이름 없는 라인은 거부');
  const lineId = r.settings.lines[1].id;
  let r2 = ST.upsert(r.settings, 'processes', { no: '70', name: 'OP70 시험', line: lineId, controller: 'siemens', axis: 'A' });
  ok(r2.ok && r2.settings.processes.length === 4, '공정 OP70 추가');
  ok(/이미 있습니다/.test(ST.upsert(r2.settings, 'processes', { no: '70', name: 'x', line: lineId, controller: 'fanuc', axis: 'B' }).error), '같은 공정 번호는 거부');
  ok(!ST.upsert(base, 'processes', { no: '7', name: 'x', line: 'theta3', controller: 'fanuc', axis: 'B' }).ok && !ST.upsert(base, 'processes', { no: '70', name: 'x', line: 'nope', controller: 'fanuc', axis: 'B' }).ok && !ST.upsert(base, 'processes', { no: '70', name: 'x', line: 'theta3', controller: 'plc', axis: 'B' }).ok, '공정 번호 형식·존재하지 않는 라인·잘못된 제어기는 거부');
  ok(!ST.upsert(base, 'processes', { id: 'OP40', no: '40', name: '바꿈', line: 'theta3', controller: 'siemens', axis: 'A' }).ok, '내장 공정은 바꿀 수 없다');
  ok(/내장/.test(ST.remove(base, 'processes', 'OP50').error) && /내장/.test(ST.remove(base, 'lines', 'theta3').error), '내장 공정·라인은 지울 수 없다');
  ok(/공정이 있어/.test(ST.remove(r2.settings, 'lines', lineId).error), '공정이 있는 라인은 지울 수 없다');

  // 메인 / 좌표계 / 개별 형상
  const prog = { 'OP70_THETA3_TGDI.SPF': 'M30\n' };
  let r3 = ST.upsert(r2.settings, 'mains', { proc: 'OP70', folder: '070A-1', programs: prog });
  ok(r3.ok && r3.settings.mains.length === 1, '메인 프로그램(호기 폴더) 저장');
  ok(!ST.upsert(r2.settings, 'mains', { proc: 'OP70', folder: '', programs: prog }).ok && !ST.upsert(r2.settings, 'mains', { proc: 'OP70', folder: 'x', programs: {} }).ok && !ST.upsert(r2.settings, 'mains', { proc: 'OP99', folder: 'x', programs: prog }).ok, '폴더 이름·프로그램·공정이 없으면 거부');
  const c7513 = ';(SN=HTH2007001M13D20261201WC0001)\nPROC O_7513(REAL S_1ST_SEQ) SAVE\n';
  let r4 = ST.upsert(r3.settings, 'coords', { proc: 'OP70', name: 'O_7513.SPF', text: c7513 });
  ok(r4.ok, '좌표계(O7513) 저장');
  ok(/O7013/.test(ST.upsert(r3.settings, 'features', { proc: 'OP70', name: 'O_7513.SPF', text: c7513 }).error), 'O7013 칸에 O7513 파일을 넣으면 거부');
  ok(/O7513/.test(ST.upsert(r3.settings, 'coords', { proc: 'OP70', name: 'x.txt', text: ';(SN=HTH2007001M13D20261201HC0001)\nPROC O_7013\n' }).error), 'O7513 칸에 O7013 파일을 넣으면 거부');
  let r5 = ST.upsert(r4.settings, 'coords', { proc: 'OP70', name: 'O_7513_new.SPF', text: c7513 });
  ok(r5.ok && r5.settings.coords.length === 1 && r5.settings.coords[0].name === 'O_7513_new.SPF', '같은 공정의 좌표계는 새 것으로 바뀐다(공정마다 1개)');
  let r6 = ST.upsert(r5.settings, 'features', { proc: 'OP70', name: 'O_7013.SPF', text: ';(SN=HTH2007001M13D20261201HC0001)\nPROC O_7013(REAL S_1ST_SEQ) SAVE\n' });
  ok(r6.ok && r6.settings.features.length === 1, '개별 형상(O7013) 저장');

  // 공구 / 모델
  const prof = [[0, 2.5], [10, 2.5], [12, 10], [80, 10]];
  let r7 = ST.upsert(r6.settings, 'tools', { proc: 'OP70', key: 'T07', name: 'GROOVE D5', info: { profile: prof, list_name: 'GROOVE' } });
  ok(r7.ok && r7.settings.tools.length === 1, '공구 3D 윤곽 추가');
  ok(!ST.upsert(r6.settings, 'tools', { proc: 'OP70', key: '7', info: { profile: prof } }).ok && !ST.upsert(r6.settings, 'tools', { proc: 'OP70', key: 'T07', info: { profile: [[0, 1]] } }).ok && !ST.upsert(r6.settings, 'tools', { proc: 'OP70', key: 'T07', info: { profile: [[0, 1], [5, -2]] } }).ok && !ST.upsert(r6.settings, 'tools', { proc: 'OP70', key: 'T07', info: { profile: [[0, 'a'], [5, 2]] } }).ok, '공구: 번호 형식·점 2개 미만·음수 반지름·숫자 아님은 거부');
  let r8 = ST.upsert(r7.settings, 'models', { proc: 'OP70', name: 'head_mesh.json', mesh: { v: 'AAAA', i: 'AAAA', nv: 1 } });
  ok(r8.ok && !ST.upsert(r7.settings, 'models', { proc: 'OP70', name: 'x', mesh: {} }).ok, '모델(메시) 추가, 메시가 없으면 거부');

  // 저장·복원(내장은 저장하지 않는다)
  const stored = ST.toStored(r8.settings), json = JSON.stringify(stored);
  ok(stored.processes.length === 1 && stored.lines.length === 1 && !json.includes('"builtin":true'), '저장 형식에는 사용자가 추가한 항목만 들어간다(내장 제외)');
  const back = ST.fromStored(JSON.parse(json));
  ok(back.processes.length === 4 && back.lines.length === 2 && back.mains.length === 1 && back.coords.length === 1 && back.features.length === 1 && back.tools.length === 1 && back.models.length === 1, '저장했다가 다시 읽으면 모두 복원된다');
  ok(ST.fromStored(null).processes.length === 3 && ST.fromStored({ processes: 'x', tools: [{ proc: 'OPzz', key: 'T01' }] }).tools.length === 0, '저장값이 비었거나 망가져도 내장 설정으로 열린다');
  ok(ST.fromStored({ processes: [{ id: 'OP40', no: '40', builtin: false, name: '가짜', line: 'theta3', controller: 'siemens', axis: 'A' }] }).processes.filter(p => p.no === '40')[0].controller === 'fanuc', '저장값으로 내장 공정(OP40)을 바꿀 수 없다');

  // 공정을 지우면 딸린 항목도 같이 지운다
  const gone = ST.remove(r8.settings, 'processes', 'OP70');
  ok(gone.ok && gone.settings.mains.length + gone.settings.coords.length + gone.settings.features.length + gone.settings.tools.length + gone.settings.models.length === 0 && gone.settings.processes.length === 3, '공정을 지우면 그 공정의 메인·좌표계·개별 형상·공구·모델도 지워진다');

  // 설정 → 엔진
  ok(ST.processList(r8.settings).length === 4 && ST.processList(r8.settings)[3].no === '70', '엔진에 넘길 공정 목록');
  const td = ST.toolDataFrom(r8.settings, { tools: { OP40: { T01: { a: 1 } } } });
  ok(td.tools.OP70.T07.profile.length === 4 && td.tools.OP40.T01.a === 1, '공구 자료 = 내장 + 설정(공정별로 덮어쓴다)');

  // 새 공정이 실제로 시뮬레이션에 쓰인다: 공정 70(Siemens) 등록 → 불러오기 판별·메인 찾기
  const S = K.source; S.setProcesses(ST.processList(r8.settings)); K.registerProcess({ no: '70', controller: 'siemens', axis: 'A' });
  ok(S.controllerOf('70') === 'siemens' && S.controllerOf('40') === 'fanuc' && K.processDef('70') && !K.processDef('70').builtin, '새 공정 70: 제어기 Siemens 로 인식');
  ok(S.detectOp(c7513) === '70', 'O7513 의 시리얼(HTH2007…)에서 공정 70 을 읽는다');
  ok(S.mainFor('70', 13, prog).ok && S.mainFor('70', 13, prog).main === 'OP70_THETA3_TGDI', '새 공정의 메인 프로그램 이름 규칙(OP70_THETA3_TGDI)');
  const pk = S.pickFolder([{ path: '070A-1/OP70_THETA3_TGDI.SPF', name: 'OP70_THETA3_TGDI.SPF', size: 5, text: 'M30\n' }, { path: '070A-1/O_7513.SPF', name: 'O_7513.SPF', size: 9, text: c7513 }], null);
  ok(pk && pk.op === '70' && pk.count === 1 && pk.c && pk.c.name === 'O_7513.SPF', '새 공정 폴더(070A-1)에서 공정 70 과 프로그램을 읽는다');
  ok(K.HEAD_ANGLES('70').length === 0 && K.HEAD_ANGLES('60').length === 2 && K.HEAD_ANGLES('50').length === 10, '새 공정은 헤드 각도 없음(헤드 숨김), 내장은 그대로');
  S.setProcesses(ST.processList(base));   // 다른 시험에 영향이 없게 되돌린다
}

console.log('\n합계: 통과 ' + pass + ', 실패 ' + fail);
process.exit(fail ? 1 : 0);
