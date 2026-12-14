"""SKIP_SAVE_PH1152~1155 가설 검증: 현장 정답(보정후 7513)에서 이 블록이 한 번이라도 바뀌었는지, HDIA 엔진이 이 블록에 값을 계산한 사례가 있는지."""
import os, re

R = r'C:\Users\2647619\OneDrive - Hyundai Motor and Kia\바탕 화면\광명)3차원측정 공정검토\화성세타 헤드라인 PoC검증\NC_Correction_Data\검증데이터\OP50'
H = r'C:\Users\2647619\nc_dl\hdia_cmp\harness\out'


def f(d, pat, mod):
    r = None
    for x in sorted(os.listdir(d)):
        if pat in x and (('_modify' in x) == mod):
            r = os.path.join(d, x)
    return r


def rd(p):
    b = open(p, 'rb').read()
    try:
        return b.decode('utf-8-sig').replace('\r\n', '\n').split('\n')
    except UnicodeDecodeError:
        return b.decode('cp949', errors='replace').replace('\r\n', '\n').split('\n')


def g541(L):
    d = {}
    for i, l in enumerate(L):
        m = re.match(r'^(PH\d+):', l.strip())
        if m:
            for j in (1, 2, 3):
                if i + j < len(L) and L[i + j].strip().startswith('P_G541'):
                    d[m.group(1)] = L[i + j].strip()
                    break
    return d


chg = set()
allb = set()
for p in ('05002', '05004', '05006', '05008', '05010'):
    o = g541(rd(f(os.path.join(R, p, '보정전'), '7513', False)))
    e = g541(rd(f(os.path.join(R, p, '보정후'), '7513', True)))
    allb |= set(o)
    for k in o:
        if re.sub(r'\s', '', o[k]) != re.sub(r'\s', '', e.get(k, '')):
            chg.add(k)
print('정답에서 값이 바뀐 공정/각도 블록(전체 %d개 중 %d개):' % (len(allb), len(chg)), sorted(chg))
print('PH1152~1155 가 바뀐 적 있는가:', [k for k in chg if k in ('PH1152', 'PH1153', 'PH1154', 'PH1155')])
base = os.path.join(H, 'OP50')
for c in sorted(os.listdir(base)):
    if '__' in c:
        continue
    vals = []
    for l in open(os.path.join(base, c, 'hdia', 'hdia_dump.tsv'), encoding='utf-8'):
        if l.startswith('OG\tOPER\tPH115'):
            q = l.rstrip('\n').split('\t')
            if any(v != 'NaN' for v in q[5:8]):
                vals.append(q[2:3] + q[5:8])
    if vals:
        print('HDIA 가 PH115x 공정값을 계산한 사례:', c, vals)
