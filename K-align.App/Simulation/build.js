/* 단일 HTML 만들기.
 * 사용: node build.js [--demo <HEAD_NC_Files> <검증데이터>] [--out <파일>]
 * 결과: ksim.html (three.js 포함, 서버·네트워크 없이 더블클릭으로 실행). */
'use strict';
const fs = require('fs'), path = require('path');
const here = __dirname;
const arg = (k) => { const i = process.argv.indexOf(k); return i >= 0 ? process.argv.slice(i + 1) : null; };
const rd = (...p) => fs.readFileSync(path.join(here, ...p), 'utf8');
const LS = String.fromCharCode(0x2028), PS = String.fromCharCode(0x2029);
/* <script> 안에 넣어도 닫히지 않게, 그리고 JSON 문자열 안의 줄 구분 문자가 문법을 깨지 않게 처리한다 */
const esc = (s) => s.replace(/<\/(script)/gi, '<\\/$1').split(LS).join('\\u2028').split(PS).join('\\u2029');

const vendor = ['three.min.js', 'OrbitControls.js', 'STLLoader.js', 'LineSegmentsGeometry.js', 'LineSegments2.js', 'LineMaterial.js'];
let scripts = '<script>/* three.js r147 (MIT) - vendor/LICENSE */\n' + vendor.map((f) => esc(rd('vendor', f))).join('\n;\n') + '</script>\n';
scripts += ['core/interp.js', 'core/interp_siemens.js', 'core/model.js', 'core/source.js', 'core/settings.js', 'viewer3d.js', 'app.js'].map((f) => '<script>/* ' + f + ' */\n' + esc(rd('src', f)) + '</script>').join('\n');

let demos = '';
const d = arg('--demo');
if (d && d[0] && d[1]) {
  const HEAD = d[0], DATA = d[1], list = [];
  const rdf = (dir, pat) => {
    const f = fs.readdirSync(dir).filter((x) => x.includes(pat) && x.endsWith('.txt')).sort().pop();
    return fs.readFileSync(path.join(dir, f), 'latin1');
  };
  const SKIP_SIE = /^(QC_|OP\d\d_THETA[12]|.*(_MES|_ORI|_OR|_TEST|_MA|\d{6})\.|.*__1\.|O_7513|O_7013)/i;
  const progs = (unitDir, siemens) => {
    const o = {}, dir = path.join(HEAD, unitDir);
    for (const f of fs.readdirSync(dir)) {
      if (siemens) { if (!/\.(SPF|MPF)$/i.test(f) || SKIP_SIE.test(f)) continue; }
      else if (!/\.nc$/i.test(f) || /^(7513|7013)\.nc$/i.test(f) || fs.statSync(path.join(dir, f)).size === 0) continue;
      o[f] = fs.readFileSync(path.join(dir, f), 'latin1');
    }
    if (siemens) for (const f of ['P_G541.SPF', 'P_G441.SPF']) if (!o[f]) { const q = path.join(HEAD, 'HTH20_OP60', '060A-1', f); if (fs.existsSync(q)) o[f] = fs.readFileSync(q, 'latin1'); }
    return o;
  };
  const MS = { '$A_INA[1]': 1, 'ANG_NUM': 13, 'APP': 2, 'V_[997]': 0, 'V_[998]': 0, 'V_[995]': 0, 'V_[996]': 0 };
  const cases = [
    { dir: 'OP40A-2', op: 'OP40', part: '04002', log: 'LOG_136', title: '예제 1: OP40 정상 보정 (OP40A-2)', unit: 'A-2' },
    { dir: 'OP40A-2', op: 'OP40', part: '04002', log: 'LOG_131', title: '예제 2: OP40 이상 있는 보정 (OP40A-2)', unit: 'A-2' },
    { dir: 'HTH20_OP50/050A-1', op: 'OP50', part: '05002', log: 'LOG_132', title: '예제 3: OP50 정상 보정 (050A-1)', unit: 'A-1', sie: { op: '50', main: 'OP50_THETA3_TGDI' } },
    { dir: 'HTH20_OP60/060A-1', op: 'OP60', part: '06002', log: 'LOG_134', title: '예제 4: OP60 정상 보정 (060A-1)', unit: 'A-1', sie: { op: '60', main: 'OP60_THETA3_TGDI' } },
  ];
  for (const c0 of cases) {
    const c = path.join(DATA, c0.op, c0.part, c0.log), b = path.join(c, '보정전'), a = path.join(c, '보정후');
    list.push({
      meta: { title: c0.title, op: c0.op, unit: c0.unit, serial: c0.part + ' ' + c0.log },
      settings: c0.sie ? { controller: 'siemens', op: c0.sie.op, main: c0.sie.main, machine: { vars: MS } } : undefined,
      programs: progs(c0.dir, !!c0.sie),
      before: { c: rdf(b, '7513'), f: rdf(b, '7013') },
      after: { c: rdf(a, '7513'), f: rdf(a, '7013') },
    });
  }
  demos = '<script>window.KSIM_DEMOS=' + esc(JSON.stringify(list)) + ';</script>\n';
}
/* 공구 3D 윤곽·Creo 헤드 메시: tools/make_sim_data.py 가 src/data 에 만든다. 없으면 공구 막대·측정 범위로 대신한다. */
let dataScripts = '';
for (const [file, varName] of [['tools_data.json', 'KSIM_TOOLS'], ['head_mesh.json', 'KSIM_HEAD']]) {
  const fp = path.join(here, 'src', 'data', file);
  if (fs.existsSync(fp)) dataScripts += '<script>window.' + varName + '=' + esc(fs.readFileSync(fp, 'utf8')) + ';</script>\n';
  else console.log('건너뜀(없음):', file, '- python tools/make_sim_data.py 로 만든다');
}
scripts = dataScripts + scripts;
const html = rd('src', 'index.template.html').replace('<!--PAYLOAD-->', () => demos).replace('<!--SCRIPTS-->', () => scripts);
const o = arg('--out');
const out = o && o[0] ? o[0] : path.join(here, 'ksim.html');
fs.writeFileSync(out, html, 'utf8');
console.log('wrote', out, Math.round(html.length / 1024) + ' KB');
