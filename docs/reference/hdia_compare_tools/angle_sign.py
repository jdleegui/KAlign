"""각도 블록(PH1001~ / N1001~)의 정답 Δ(NC X,Y,Z) 가 '첫 공정 축 설정의 부호 반전 칸을 적용한 값'과 같은지, '적용하지 않은 값'과 같은지를 사례·블록마다 판정하고
정답 파일 날짜(SN 의 보정일)별로 모은다. HDIA 엔진 덤프(AG 줄)의 측정 축 값 T 와 운영 Config 의 축 설정을 쓴다.
"""
import os, re, sys, json, collections

R = r'C:\Users\2647619\OneDrive - Hyundai Motor and Kia\바탕 화면\광명)3차원측정 공정검토\화성세타 헤드라인 PoC검증\NC_Correction_Data\검증데이터'
OUT = r'C:\Users\2647619\nc_dl\hdia_cmp\harness\out'
CFG = os.path.join(OUT, 'hdia_cfg.ini')


def rd(p):
    b = open(p, 'rb').read()
    try:
        return b.decode('utf-8-sig').replace('\r\n', '\n').split('\n')
    except UnicodeDecodeError:
        return b.decode('cp949', errors='replace').replace('\r\n', '\n').split('\n')


def pick(d, pat, mod):
    r = None
    for f in sorted(os.listdir(d)):
        if f.endswith('.txt') and pat in f and (('_modify' in f) == mod):
            r = os.path.join(d, f)
    return r


def load_axes():
    sec = ''
    ax = {}
    for l in rd(CFG):
        s = l.strip()
        m = re.match(r'^\[(.+)\]$', s)
        if m:
            sec = m.group(1)
            continue
        if sec in ('040', '050', '060') and '=' in s and not s.startswith('#'):
            k, v = s.split('=', 1)
            p = [x.strip() for x in v.split(',')]
            if len(p) >= 6:
                ax[(sec, k.strip())] = p
    return ax


def g541(lines, block):
    """블록 이름(N1001/PH1001)으로 시작하는 줄 다음의 G541 줄에서 X,Y,Z"""
    for i, l in enumerate(lines):
        if l.strip().startswith(block):
            if block.startswith('PH'):
                for j in (2, 1, 3):
                    if i + j < len(lines) and lines[i + j].strip().startswith('P_G541'):
                        s = lines[i + j].strip()
                        a = [x.strip().strip('"') for x in s[s.index('(') + 1:s.rindex(')')].split(',')]
                        try:
                            return [float(a[4]), float(a[5]), float(a[6])]
                        except Exception:
                            return None
            else:
                if i + 1 < len(lines) and lines[i + 1].strip().startswith('G541'):
                    t = lines[i + 1]
                    v = []
                    for k in 'XYZ':
                        m = re.search(k + r'([-+]?[0-9]*\.?[0-9]+)', t)
                        v.append(float(m.group(1)) if m else None)
                    if None not in v:
                        return v
    return None


def nc_from_T(T, amap, inv, use_inv):
    nc = [None, None, None]
    for i in range(3):
        v = T[i]
        if v != v:
            continue
        if use_inv and inv[i]:
            v = -v
        a = amap[i]
        sign = -1 if a.startswith('-') else 1
        idx = 'XYZ'.index(a.lstrip('-'))
        nc[idx] = sign * v
    return nc


def main():
    ax = load_axes()
    res = []
    for op in ('40', '50', '60'):
        root = os.path.join(R, 'OP' + op)
        for part in sorted(os.listdir(root)):
            pdir = os.path.join(root, part)
            cases = []
            if os.path.isdir(os.path.join(pdir, '보정전')):
                cases.append((part, pdir))
            for l in sorted(os.listdir(pdir)):
                if l.startswith('LOG_') and os.path.isdir(os.path.join(pdir, l, '보정전')):
                    cases.append((part + '_' + l, os.path.join(pdir, l)))
            for label, cdir in cases:
                dump = os.path.join(OUT, 'OP' + op, label, 'hdia', 'hdia_dump.tsv')
                org = rd(pick(os.path.join(cdir, '보정전'), '7513', False))
                exp_p = pick(os.path.join(cdir, '보정후'), '7513', True)
                exp = rd(exp_p)
                sn = None
                for l in exp[:8]:
                    m = re.search(r'SN=HTH\d+M\d+D(\d{8})', l)
                    if m:
                        sn = m.group(1)
                        break
                first = {}
                blocks = {}
                T = {}
                for l in open(dump, encoding='utf-8'):
                    q = l.rstrip('\n').split('\t')
                    if q[0] == 'OG' and q[1] == 'ANGLE' and q[4] and q[4] not in first:
                        first[q[4]] = q[2]
                    if q[0] == 'AG' and q[1] == 'ANGLE':
                        blocks[q[2]] = q[3]
                        T[q[2]] = [float(x) if x != 'NaN' else float('nan') for x in q[4:7]]
                for ang, blk in blocks.items():
                    if not blk or ang not in first:
                        continue
                    a = ax.get(('0' + op, first[ang]))
                    if not a:
                        continue
                    amap = a[:3]
                    inv = [x.lower() == 'true' for x in a[3:6]]
                    if not any(inv):
                        continue  # 부호 반전 칸이 없으면 판별할 수 없음
                    o, e = g541(org, blk), g541(exp, blk)
                    if not o or not e:
                        continue
                    d = [round(e[k] - o[k], 3) for k in range(3)]
                    with_inv = nc_from_T(T[ang], amap, inv, True)
                    no_inv = nc_from_T(T[ang], amap, inv, False)

                    def close(x):
                        return all((x[k] is None and abs(d[k]) < 0.0015) or (x[k] is not None and abs(round(x[k], 3) - d[k]) <= 0.0015) for k in range(3))
                    # 반전 칸이 켜진 축에서 값이 충분히 큰 경우만 판별 가능
                    big = [abs(T[ang][i]) > 0.004 for i in range(3) if inv[i]]
                    res.append({'op': op, 'case': label, 'date': sn, 'angle': ang, 'block': blk, 'first': first[ang], 'inv': a[3:6], 'T': T[ang], 'delta': d,
                                'with_inv': close(with_inv), 'no_inv': close(no_inv), 'decidable': any(big)})
    json.dump(res, open(os.path.join(OUT, 'angle_sign.json'), 'w'), ensure_ascii=False, indent=1)
    by = collections.defaultdict(lambda: collections.Counter())
    for r in res:
        if not r['decidable']:
            continue
        k = (r['op'], r['block'], r['first'], ','.join(r['inv']))
        st = 'inv' if (r['with_inv'] and not r['no_inv']) else ('noinv' if (r['no_inv'] and not r['with_inv']) else ('both' if r['with_inv'] and r['no_inv'] else 'neither'))
        by[k][(r['date'], st)] += 1
    for k, c in sorted(by.items()):
        print(k)
        for (d, st), n in sorted(c.items()):
            print('    %s %-8s %d건' % (d, st, n))


main()
