"""HDIA ↔ K-align 비교 리포트(HTML) 생성. 입력: out\\report_data.json, compare_k/scA/scB.json, field\\field_compare.json, 두 프로그램 덤프.
출력: report_template.html 의 __DATA__ 를 채워 검토 리포트 폴더에 저장."""
import os, json, collections, datetime, re

H = r'C:\Users\2647619\nc_dl\hdia_cmp\harness'
OUT = os.path.join(H, 'out')
DEST = r'C:\Users\2647619\OneDrive - Hyundai Motor and Kia\바탕 화면\광명)3차원측정 공정검토\검토 리포트'
TOL = 0.00051


def jl(p):
    return json.load(open(p, encoding='utf-8'))


rd = jl(os.path.join(OUT, 'report_data.json'))
ck = jl(os.path.join(OUT, 'compare_k.json'))
cA = jl(os.path.join(OUT, 'compare_scA.json'))
cB = jl(os.path.join(OUT, 'compare_scB.json'))
fc = jl(os.path.join(OUT, 'field', 'field_compare.json'))


def num(x):
    try:
        return float(x)
    except Exception:
        return None


def same(a, b):
    if isinstance(a, list) and isinstance(b, list):
        return len(a) == len(b) and all(same(x, y) for x, y in zip(a, b))
    if a == b:
        return True
    fa, fb = num(a), num(b)
    return fa is not None and fb is not None and abs(fa - fb) <= TOL


def load(p):
    d = collections.OrderedDict()
    cnt = collections.Counter()
    for l in open(p, encoding='utf-8'):
        q = l.rstrip('\n').split('\t')
        t = q[0]
        if t == 'MAP': d[('MAP', q[1], q[2])] = q[3]
        elif t == 'COUNT': d[('COUNT', q[1])] = q[2:5]
        elif t == 'AG': d[('AG', q[1], q[2])] = [q[3]] + q[4:7]
        elif t == 'OG': d[('OG', q[1], q[2])] = [q[3], q[4]] + q[5:8]
        elif t == 'CHK': d[('CHK', q[1], q[2])] = q[3]
        elif t == 'CR':
            k = ('CR', q[1], q[2], q[3], q[4], q[5]); n = cnt[k]; cnt[k] += 1
            d[k + (n,)] = q[6:]
    return d


# 단계별 일치: 사례 34개 × (매핑, 각도 값, 공정 값, 판정 결과, 자동 체크)
LAB = {'MAP': '형상 매핑', 'AG': '각도 보정값', 'OG': '공정 보정값', 'CR': '항목별 보정 결과', 'CHK': '개별 보정 자동 체크', 'COUNT': '합계(전체/NG/오류)'}
stage = {op: collections.OrderedDict((k, [0, 0]) for k in LAB) for op in ('40', '50', '60')}
for key, r in ck.items():
    base = os.path.join(OUT, 'OP' + r['op'], r['case'])
    h = load(os.path.join(base, 'hdia', 'hdia_dump.tsv')); k = load(os.path.join(base, 'kalign', 'kalign_dump.tsv'))
    for key2 in set(h) | set(k):
        c = key2[0]
        stage[r['op']][c][0] += 1
        if key2 in h and key2 in k and same(h[key2], k[key2]):
            pass
        else:
            stage[r['op']][c][1] += 1

# 정답 NC 대비 (검증데이터 34사례)
def agg(c, who, ops=None):
    res = collections.defaultdict(lambda: [0, 0, 0])
    for key, r in c.items():
        for kind in ('7513', '7013'):
            x = r[who + '_' + kind]
            if 'value_diff_lines' not in x:
                continue
            a = res[r['op']]
            a[0] += 1; a[1] += (x['value_diff_lines'] == 0); a[2] += x['value_diff_lines']
    return res


base_k = {w: agg(ck, w) for w in ('hdia', 'kalign')}
# OP50: 사례별 정답 생성 시점의 설정(시나리오)을 적용한 결과
LOGSEC = {'05002': 'A', '05006': 'A', '05004_LOG_140': 'A', '05004': 'B', '05004_LOG_145': 'B', '05008': 'B', '05010': 'B'}
scen = {'hdia': [0, 0, 0], 'kalign': [0, 0, 0]}
op50_cases = []
for key, r in cA.items():
    if r['op'] != '50':
        continue
    lab = r['case']
    s = 'A' if (lab.startswith('05002') or lab.startswith('05006') or lab == '05004_LOG_140') else 'B'
    use = cA if s == 'A' else cB
    rr = use[key]
    row = {'case': lab, 'scen': s}
    for who in ('hdia', 'kalign'):
        t = 0
        for kind in ('7513', '7013'):
            x = rr[who + '_' + kind]
            scen[who][0] += 1; scen[who][1] += (x['value_diff_lines'] == 0); t += x['value_diff_lines']
        row[who] = t
        row[who + '_A'] = sum(cA[key][who + '_' + k]['value_diff_lines'] for k in ('7513', '7013'))
        row[who + '_B'] = sum(cB[key][who + '_' + k]['value_diff_lines'] for k in ('7513', '7013'))
    op50_cases.append(row)

# 케이스 표 (34)
cases = []
for key, r in ck.items():
    cases.append({'op': r['op'], 'case': r['case'], 'unit': int(r['part'][-3:]),
                  'h': [r['hdia_7513']['value_diff_lines'], r['hdia_7013']['value_diff_lines']],
                  'k': [r['kalign_7513']['value_diff_lines'], r['kalign_7013']['value_diff_lines']],
                  'exp': [r['kalign_7513'].get('exp_changed_lines'), r['kalign_7013'].get('exp_changed_lines')]})

# 항목 상세: 호기 대표 사례(LOG 제외 15개)
roots = [c for c in rd if '_LOG' not in c['case']]
units = []
items = []
for ci, c in enumerate(roots):
    units.append({'op': c['op'], 'unit': c['unit'], 'case': c['case'], 'remeasure': c['remeasure'] or '', 'stage': c['stage']})
    for it in c['items']:
        items.append([ci, it['blk'], it['feat'] if it['feat'] == it['cmm'] else it['feat'] + ' / ' + it['cmm'], it['ax'], it['nom'], it['lo'], it['up'], it['meas'], it['dev'],
                      it['h_cdev'], it['k_cdev'], it.get('field_dev'), it['h_t']])

# 현장 측정 파일 85건
field = [[f['op'], f['unit'], f['file'], f['autochk'], f.get('internal_diff', -1), f.get('saved_diff_lines', -1), f.get('n_hdia', 0)] for f in fc]

data = {'units': units, 'items': items, 'cases': cases, 'stage': {op: [[LAB[k], v[0], v[1]] for k, v in d.items()] for op, d in stage.items()},
        'base': {w: {op: v for op, v in d.items()} for w, d in base_k.items()}, 'scen': scen, 'op50': op50_cases, 'field': field,
        'generated': datetime.datetime.now().strftime('%Y-%m-%d %H:%M')}
tpl = open(os.path.join(H, 'report_template.html'), encoding='utf-8').read()
html = tpl.replace('__DATA__', json.dumps(data, ensure_ascii=False, separators=(',', ':')))
os.makedirs(DEST, exist_ok=True)
dst = os.path.join(DEST, 'HDIA_vs_K-align_비교리포트.html')
open(dst, 'w', encoding='utf-8').write(html)
print('저장', dst, '%.0f KB' % (len(html.encode('utf-8')) / 1024), '항목', len(items), '현장파일', len(field))
print('시나리오 적용 OP50:', scen)
print('단계별:', {op: [(a[0], a[1], a[2]) for a in v] for op, v in data['stage'].items()})
