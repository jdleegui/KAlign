"""HDIA 엔진 덤프와 K-align 덤프를 단계별(MAP/ANGLE/OPER/FEAT)로 비교해 처음 어긋나는 곳을 보여 준다.
사용: python dumpdiff.py [OP번호] [사례이름 일부]   (기본 전부)
"""
import os, sys, collections

OUT = r'C:\Users\2647619\nc_dl\hdia_cmp\harness\out'
ops = [sys.argv[1]] if len(sys.argv) > 1 and sys.argv[1] in ('40', '50', '60') else ['40', '50', '60']
want = sys.argv[2] if len(sys.argv) > 2 else ''
TOL = 0.00051


def load(p):
    d = collections.OrderedDict()
    if not os.path.exists(p):
        return d
    cnt = collections.Counter()
    for l in open(p, encoding='utf-8'):
        q = l.rstrip('\n').split('\t')
        t = q[0]
        if t == 'MAP':
            d[('MAP', q[1], q[2])] = q[3]
        elif t == 'COUNT':
            d[('COUNT', q[1])] = q[2:5]
        elif t == 'AG':
            d[('AG', q[1], q[2])] = [q[3]] + q[4:7]
        elif t == 'OG':
            d[('OG', q[1], q[2])] = [q[3], q[4]] + q[5:8]
        elif t == 'CHK':
            d[('CHK', q[1], q[2])] = q[3]
        elif t == 'CR':
            k = ('CR', q[1], q[2], q[3], q[4], q[5])
            n = cnt[k]
            cnt[k] += 1
            d[k + (n,)] = q[6:]
    return d


def num(x):
    try:
        return float(x)
    except Exception:
        return None


def same(a, b):
    if isinstance(a, list) and isinstance(b, list):
        if len(a) != len(b):
            return False
        return all(same(x, y) for x, y in zip(a, b))
    if a == b:
        return True
    fa, fb = num(a), num(b)
    if fa is not None and fb is not None:
        return abs(fa - fb) <= TOL
    return False


tot = collections.Counter()
for op in ops:
    base = os.path.join(OUT, 'OP' + op)
    for c in sorted(os.listdir(base)):
        if '__' in c or want not in c:
            continue
        h = load(os.path.join(base, c, 'hdia', 'hdia_dump.tsv'))
        k = load(os.path.join(base, c, 'kalign', 'kalign_dump.tsv'))
        diffs = collections.defaultdict(list)
        for key in h:
            if key not in k:
                diffs[key[0] + ':' + (key[1] if key[0] in ('AG', 'OG', 'CR', 'COUNT', 'MAP', 'CHK') else '')].append(('K없음', key, h[key], None))
            elif not same(h[key], k[key]):
                diffs[key[0] + ':' + key[1]].append(('다름', key, h[key], k[key]))
        for key in k:
            if key not in h:
                diffs[key[0] + ':' + key[1]].append(('HDIA없음', key, None, k[key]))
        n = sum(len(v) for v in diffs.values())
        tot[op] += n
        print('OP%s %-18s 차이 %d  %s' % (op, c, n, {a: len(b) for a, b in diffs.items()}))
        if n and want:
            for a, b in diffs.items():
                for x in b[:6]:
                    print('     ', a, x)
print(dict(tot))
