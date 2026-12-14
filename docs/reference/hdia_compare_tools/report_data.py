"""HTML 리포트용 집계. 사례(34)마다:
 - 형상 항목별 보정 전 실측 편차 / HDIA 엔진 예측 보정 후 편차 / K-align 예측 보정 후 편차 / (있으면) 현장 재측정(보정 후 실측) 편차
 - 저장 NC: 현장 정답 파일 대비 HDIA엔진·K-align 값 일치 여부
 - 단계별 두 프로그램의 일치(차이 0)
출력: out\\report_data.json
"""
import os, re, json, glob, collections

R = r'C:\Users\2647619\OneDrive - Hyundai Motor and Kia\바탕 화면\광명)3차원측정 공정검토\화성세타 헤드라인 PoC검증\NC_Correction_Data\검증데이터'
H = r'C:\Users\2647619\nc_dl\hdia_cmp\harness'
OUT = os.path.join(H, 'out')
SEP = os.sep


def rdl(p):
    b = open(p, 'rb').read()
    try:
        return b.decode('utf-8-sig').replace('\r\n', '\n').split('\n')
    except UnicodeDecodeError:
        return b.decode('cp949', errors='replace').replace('\r\n', '\n').split('\n')


def fl(x):
    try:
        return float(x)
    except Exception:
        return None


def load_cr(path, stage):
    """덤프의 CR 줄 → {(공정블록, 형상, 측정이름, 축, 순번): dict}"""
    d = collections.OrderedDict()
    cnt = collections.Counter()
    st = 'OPER'
    if not os.path.exists(path):
        return d
    for l in open(path, encoding='utf-8'):
        q = l.rstrip('\n').split('\t')
        if q[0] != 'CR' or q[1] != stage:
            continue
        k = (q[2], q[3], q[4], q[5])
        n = cnt[k]; cnt[k] += 1
        d[k + (n,)] = {'meas': fl(q[6]), 'nom': fl(q[7]), 'up': fl(q[8]), 'lo': fl(q[9]), 'dev': fl(q[10]),
                       'ang': fl(q[11]), 't1': fl(q[12]), 't2': fl(q[13]), 'cv': fl(q[14]), 'cdev': fl(q[15]), 'ok': q[16] == '1', 'err': q[17]}
    return d


def dump_stage(path):
    """마지막 단계(FEAT 가 있으면 FEAT, 없으면 OPER)"""
    st = 'OPER'
    for l in open(path, encoding='utf-8'):
        if l.startswith('COUNT\tFEAT'):
            st = 'FEAT'
    return st


def counts(path):
    c = {}
    for l in open(path, encoding='utf-8'):
        q = l.rstrip('\n').split('\t')
        if q[0] == 'COUNT':
            c[q[1]] = [int(q[2]), int(q[3]), int(q[4])]
    return c


def parse_cmm(p):
    """측정 파일 → {항목번호: {'id','tool','rows':[{ax,meas,nom,up,lo,dev}]}} (번호는 파일의 항목 번호)"""
    feats = collections.OrderedDict()
    cur = None
    for l in rdl(p):
        tok = l.split()
        if tok and tok[0].isdigit():
            m = re.search(r'<▶(.*?)>', l)
            if m:
                parts = [x.strip() for x in m.group(1).split(',')]
                cur = {'id': parts[0], 'tool': parts[1] if len(parts) > 1 else '', 'rows': []}
                feats[int(tok[0])] = cur
            else:
                cur = None
        elif cur is not None and tok:
            c = [l[10:20].strip(), l[20:33].strip(), l[35:45].strip(), l[51:61].strip(), l[65:75].strip(), l[75:88].strip(), l[88:].strip()]
            if c[0] in ('X', 'Y', 'Z'):
                cur['rows'].append({'ax': c[0], 'meas': fl(c[1]), 'nom': fl(c[2]), 'up': fl(c[3]), 'lo': fl(c[4]), 'dev': fl(c[5])})
        elif not tok:
            cur = None
    return feats


def remeasure(case_dir):
    """보정 후 폴더에 보정 전과 다른 이름의 측정 파일(현장 재측정)이 있으면 (파일 이름, 보정 전 항목들, 재측정 항목들)"""
    bdir = os.path.join(case_dir, '보정전')
    bf = sorted(x for x in os.listdir(bdir) if x.startswith('HTH'))
    af = [x for x in os.listdir(os.path.join(case_dir, '보정후')) if x.startswith('HTH') and x not in bf]
    if not af or not bf:
        return None, None, None
    return af[0], parse_cmm(os.path.join(bdir, bf[0])), parse_cmm(os.path.join(case_dir, '보정후', af[0]))


def main():
    meta = json.load(open(os.path.join(OUT, 'compare_k.json'), encoding='utf-8'))
    cases = []
    for key, r in meta.items():
        op, label = r['op'], r['case']
        base = os.path.join(OUT, 'OP' + op, label)
        part = r['part']
        cdir = os.path.join(R, 'OP' + op, part) if label == part else os.path.join(R, 'OP' + op, part, label.split('_', 1)[1])
        hd = os.path.join(base, 'hdia', 'hdia_dump.tsv'); kd = os.path.join(base, 'kalign', 'kalign_dump.tsv')
        stage_h, stage_k = dump_stage(hd), dump_stage(kd)
        H_, K_ = load_cr(hd, stage_h), load_cr(kd, stage_k)
        before = load_cr(hd, 'ANGLE')   # 각도 단계 직전이 아니라 '보정 전' 값은 meas/nom/dev 로 이미 들어 있다
        name, bef, aft = remeasure(cdir)
        items = []
        for k, v in H_.items():
            kv = K_.get(k)
            items.append({'blk': k[0], 'feat': k[1], 'cmm': k[2], 'ax': k[3], 'n': k[4],
                          'nom': v['nom'], 'up': v['up'], 'lo': v['lo'], 'meas': v['meas'], 'dev': v['dev'],
                          'h_cdev': v['cdev'], 'h_ok': v['ok'], 'k_cdev': kv['cdev'] if kv else None, 'k_ok': kv['ok'] if kv else None,
                          'h_t': round((v['ang'] or 0) + (v['t1'] or 0) + (v['t2'] or 0), 4)})
        if bef is not None:
            # 엔진 항목 → 보정 전 측정 파일의 (항목번호, 축) 를 이름·축·측정값·기준값으로 찾고, 같은 번호의 재측정 값을 붙인다
            avail = collections.defaultdict(list)
            for num, f in bef.items():
                for row in f['rows']:
                    avail[(f['id'], row['ax'], row['meas'], row['nom'])].append((num, row))
            taken = set()
            for it in items:
                for num, row in avail.get((it['cmm'], it['ax'], it['meas'], it['nom']), []):
                    if (num, it['ax']) in taken and it['blk'] != '':
                        pass
                    f2 = aft.get(num)
                    if f2 is None or f2['id'] != bef[num]['id']:
                        continue
                    rr = [x for x in f2['rows'] if x['ax'] == it['ax']]
                    if not rr:
                        continue
                    it['field_meas'] = rr[0]['meas']; it['field_dev'] = rr[0]['dev']; it['no'] = num
                    break
        cases.append({'key': key, 'op': op, 'case': label, 'part': part, 'unit': int(part[-3:]), 'stage': stage_h,
                      'remeasure': name, 'counts_h': counts(hd), 'counts_k': counts(kd), 'items': items,
                      'cmp': {k: r[k] for k in ('hdia_7513', 'hdia_7013', 'kalign_7513', 'kalign_7013')}})
    json.dump(cases, open(os.path.join(OUT, 'report_data.json'), 'w', encoding='utf-8'), ensure_ascii=False)
    print('사례', len(cases), '항목 합계', sum(len(c['items']) for c in cases), '재측정 있는 사례', sum(1 for c in cases if c['remeasure']))


main()
