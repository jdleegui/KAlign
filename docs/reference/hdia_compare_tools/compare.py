"""3자 비교: (1) HDIA 엔진 산출 NC  (2) K-align 산출 NC  (3) 현장 정답(검증데이터 보정후 _modify = 현장 HDIA 가 실제로 만든 파일).
사례마다 7513 / 7013 파일을 줄 단위로 비교해 결과 JSON 을 만든다. SN 줄 날짜(보정한 날)와 정답 파일 끝 빈 줄 모양은 따로 센다.
사용: python compare.py [--tag k]   → out\\compare_<tag>.json
"""
import os, re, sys, json, glob

R = r'C:\Users\2647619\OneDrive - Hyundai Motor and Kia\바탕 화면\광명)3차원측정 공정검토\화성세타 헤드라인 PoC검증\NC_Correction_Data\검증데이터'
OUT = r'C:\Users\2647619\nc_dl\hdia_cmp\harness\out'
tag = 'k'
if '--tag' in sys.argv:
    tag = sys.argv[sys.argv.index('--tag') + 1]


def rdb(p):
    return open(p, 'rb').read()


def lines(b):
    try:
        t = b.decode('utf-8-sig')
    except UnicodeDecodeError:
        t = b.decode('cp949', errors='replace')
    return t.replace('\r\n', '\n').split('\n')


def pick(d, pat, mod):
    r = None
    for f in sorted(os.listdir(d)):
        if f.endswith('.txt') and pat in f and (('_modify' in f) == mod):
            r = os.path.join(d, f)
    return r


SN = re.compile(r'\(SN=(HTH\d+M\d+D)(\d{8})([A-Z])([A-Z])(\d{4})\)')


def norm_sn(l):
    """SN 줄에서 날짜(8자리)만 가린다. 날짜는 '보정한 날'이라 실행일에 따라 달라진다."""
    return SN.sub(lambda m: '(SN=' + m.group(1) + 'DDDDDDDD' + m.group(3) + m.group(4) + m.group(5) + ')', l)


def cmp_files(mine_path, exp_path, org_path):
    """엔진 산출과 정답을 줄 단위 비교. 반환: dict(equal_bytes, same_ignoring_date, tail_diff, value_diff_lines, details[])"""
    bm, be = rdb(mine_path), rdb(exp_path)
    lm, le = lines(bm), lines(be)
    lo = lines(rdb(org_path))
    # 끝 빈 줄 모양은 별도로 센다
    def tail(ls):
        n = 0
        for x in reversed(ls):
            if x.strip() == '':
                n += 1
            else:
                break
        return n
    tail_m, tail_e = tail(lm), tail(le)
    n = min(len(lm), len(le))
    diffs = []
    date_only = 0
    for i in range(n):
        if lm[i] == le[i]:
            continue
        if lm[i].rstrip() == le[i].rstrip():
            continue
        if norm_sn(lm[i]) == norm_sn(le[i]):
            date_only += 1
            continue
        diffs.append({'line': i + 1, 'mine': lm[i].strip()[:170], 'exp': le[i].strip()[:170], 'org': (lo[i].strip()[:170] if i < len(lo) else '')})
    changed = sum(1 for i in range(min(len(lo), len(le))) if lo[i].rstrip() != le[i].rstrip() and not SN.search(le[i]))
    return {
        'equal_bytes': bm == be,
        'date_only': date_only,
        'tail_mine': tail_m, 'tail_exp': tail_e,
        'bytes_equal_except_date': (len(diffs) == 0 and tail_m == tail_e and len(lm) == len(le)),
        'value_diff_lines': len(diffs),
        'details': diffs[:12],
        'exp_changed_lines': changed,
    }


def find_saved(d):
    res = {}
    for f in glob.glob(os.path.join(d, '**', '*'), recursive=True):
        if os.path.isfile(f) and ('7513' in os.path.basename(f) or '7013' in os.path.basename(f)) and (f.upper().endswith('.NC') or f.upper().endswith('.SPF')):
            res['7513' if '7513' in os.path.basename(f) else '7013'] = f
    return res


def main():
    out = {}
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
                base = os.path.join(OUT, 'OP' + op, label if tag == 'k' else label + '__' + tag)
                rec = {'op': op, 'case': label, 'part': part}
                for who in ('hdia', 'kalign'):
                    sv = find_saved(os.path.join(base, who))
                    for kind in ('7513', '7013'):
                        mine = sv.get(kind)
                        exp = pick(os.path.join(cdir, '보정후'), kind, True)
                        org = pick(os.path.join(cdir, '보정전'), kind, False)
                        rec[who + '_' + kind] = cmp_files(mine, exp, org) if (mine and exp and org) else {'missing': True}
                out[op + '/' + label] = rec
    json.dump(out, open(os.path.join(OUT, 'compare_' + tag + '.json'), 'w'), ensure_ascii=False, indent=1)
    # 요약
    for who in ('hdia', 'kalign'):
        for op in ('40', '50', '60'):
            n = same = valdiff = 0
            for k, r in out.items():
                if r['op'] != op:
                    continue
                for kind in ('7513', '7013'):
                    c = r[who + '_' + kind]
                    if c.get('missing'):
                        continue
                    n += 1
                    if c['value_diff_lines'] == 0:
                        same += 1
                    valdiff += c['value_diff_lines']
            print('%-7s OP%s  파일 %2d개 중 값 일치 %2d개, 값이 다른 줄 합계 %d' % (who, op, n, same, valdiff))


main()
