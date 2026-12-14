"""현장 측정 파일 실행 결과 비교: HDIA 엔진 ↔ K-align (내부 덤프 + 저장 NC 줄 단위)
사용: python compare_field.py [--scen A|B]   → out\\field[_X]\\field_compare.json
"""
import os, sys, json, glob, re, collections

H = r'C:\Users\2647619\nc_dl\hdia_cmp\harness'
sc = sys.argv[sys.argv.index('--scen') + 1] if '--scen' in sys.argv else ''
OUT = os.path.join(H, 'out', 'field_' + sc if sc else 'field')
TOL = 0.00051


def load(p):
    d = collections.OrderedDict()
    if not os.path.exists(p):
        return None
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
            k = ('CR', q[1], q[2], q[3], q[4], q[5])
            n = cnt[k]; cnt[k] += 1
            d[k + (n,)] = q[6:]
    return d


def num(x):
    try: return float(x)
    except Exception: return None


def same(a, b):
    if isinstance(a, list) and isinstance(b, list):
        return len(a) == len(b) and all(same(x, y) for x, y in zip(a, b))
    if a == b: return True
    fa, fb = num(a), num(b)
    return fa is not None and fb is not None and abs(fa - fb) <= TOL


def rdl(p):
    b = open(p, 'rb').read()
    try: t = b.decode('utf-8-sig')
    except UnicodeDecodeError: t = b.decode('cp949', errors='replace')
    return t.replace('\r\n', '\n').split('\n')


SN = re.compile(r'\(SN=(HTH\d+M\d+D)\d{8}')


def saved_lines(d):
    res = {}
    for f in glob.glob(os.path.join(d, '**', '*'), recursive=True):
        bn = os.path.basename(f)
        if os.path.isfile(f) and ('7513' in bn or '7013' in bn) and f.upper().endswith(('.NC', '.SPF')):
            res['7513' if '7513' in bn else '7013'] = [SN.sub(r'(SN=\1DDDDDDDD', l).rstrip() for l in rdl(f)]
    return res


def main():
    meta = json.load(open(os.path.join(OUT, 'meta.json'), encoding='utf-8'))
    out = []
    for m in meta:
        base = os.path.join(OUT, 'OP' + m['op'], m['key'])
        h = load(os.path.join(base, 'hdia', 'hdia_dump.tsv')); k = load(os.path.join(base, 'kalign', 'kalign_dump.tsv'))
        rec = dict(m)
        if h is None or k is None:
            rec['error'] = 'HDIA' if h is None else 'K-align'
            out.append(rec); continue
        diffs = collections.Counter()
        first = []
        for key in set(h) | set(k):
            if key not in h or key not in k or not same(h[key], k[key]):
                diffs[key[0]] += 1
                if len(first) < 5: first.append([str(key), h.get(key), k.get(key)])
        rec['n_hdia'] = len(h); rec['internal_diff'] = sum(diffs.values()); rec['diff_kinds'] = dict(diffs); rec['first'] = first
        # 통계: 총 항목·NG
        cnt = lambda d, st: d.get(('COUNT', st))
        rec['hdia_counts'] = {s: cnt(h, s) for s in ('ANGLE', 'OPER', 'FEAT')}
        rec['kalign_counts'] = {s: cnt(k, s) for s in ('ANGLE', 'OPER', 'FEAT')}
        sh = saved_lines(os.path.join(base, 'hdia')); sk = saved_lines(os.path.join(base, 'kalign'))
        sd = 0
        for kind in ('7513', '7013'):
            a, b = sh.get(kind), sk.get(kind)
            if a is None or b is None:
                sd += 999; continue
            while a and a[-1].strip() == '': a = a[:-1]
            while b and b[-1].strip() == '': b = b[:-1]
            sd += sum(1 for x, y in zip(a, b) if x != y) + abs(len(a) - len(b))
        rec['saved_diff_lines'] = sd
        out.append(rec)
    json.dump(out, open(os.path.join(OUT, 'field_compare.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    byop = collections.defaultdict(lambda: [0, 0, 0])
    for r in out:
        if 'error' in r: byop[r['op']][2] += 1; continue
        byop[r['op']][0] += 1
        byop[r['op']][1] += (r['internal_diff'] == 0 and r['saved_diff_lines'] == 0)
    for op, (n, ok, er) in sorted(byop.items()):
        print('OP%s  비교 %d건 중 내부값·저장 NC 모두 동일 %d건 (실행 오류 %d)' % (op, n, ok, er))
    bad = [r for r in out if 'error' not in r and (r['internal_diff'] or r['saved_diff_lines'])]
    for r in bad[:12]:
        print('  차이:', r['key'], r['file'][:40], r['internal_diff'], r['diff_kinds'], '저장줄', r['saved_diff_lines'])


main()
