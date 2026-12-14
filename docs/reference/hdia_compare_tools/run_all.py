"""34개 사례(OP40 13 + OP50 11 + OP60 10)를 HDIA 엔진 / K-align 으로 각각 돌려 덤프한다. 읽기 전용(입력은 복사해서 사용).
출력: harness\\out\\<OP>\\<사례>\\{hdia,kalign}\\*_dump.tsv, 저장 NC
사용: python run_all.py [--kconfig 경로]  (K-align Config 기본: K-align.App\\Config.ini)
"""
import os, re, sys, subprocess, shutil, json, time

R = r'C:\Users\2647619\OneDrive - Hyundai Motor and Kia\바탕 화면\광명)3차원측정 공정검토\화성세타 헤드라인 PoC검증\NC_Correction_Data\검증데이터'
HERE = r'C:\Users\2647619\nc_dl\hdia_cmp\harness'
OUT = os.path.join(HERE, 'out')
HDIA = os.path.join(HERE, 'hdia_ref', 'bin', 'HdiaRef.exe')
KT = r'C:\Users\2647619\source\repos\K-align\K-align.Tests\bin\x86\Release\K-align.Tests.exe'
KCFG = r'C:\Users\2647619\source\repos\K-align\K-align.App\Config.ini'
HCFG = os.path.join(OUT, 'hdia_cfg.ini')
HOLE = r'C:\Users\2647619\source\repos\K-align\K-align.App\HoleChart.xml'
args = sys.argv[1:]
if '--kconfig' in args:
    KCFG = args[args.index('--kconfig') + 1]
tag = 'k'
if '--tag' in args:
    tag = args[args.index('--tag') + 1]
if '--hconfig' in args:
    HCFG = args[args.index('--hconfig') + 1]
ONLY = args[args.index('--only') + 1] if '--only' in args else ''   # 예: --only 50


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


def key441(line):
    t = line.strip()
    m = re.match(r'^G441W(\d+\.\d)H(\d+\.\d)', t)
    if m:
        return ('N', m.group(1), m.group(2))
    m = re.match(r'^P_G441\s*\(\s*([\d.]+)\s*,\s*([\d.]+)', t)
    if m:
        return ('P', m.group(1), m.group(2))
    return None


def changed_feature_list(case):
    """정답(보정후) 7013 에서 값이 바뀐 G441 줄의 형상 이름 → '공정블록|형상' 목록(사용자가 화면에서 체크한 형상)."""
    org = rd(pick(os.path.join(case, '보정전'), '7013', False))
    exp = rd(pick(os.path.join(case, '보정후'), '7013', True))
    res = []
    cur = None
    for a, b in zip(org, exp):   # 정답 파일은 끝에 빈 줄이 더 붙으므로 짧은 쪽까지만 비교한다
        t = a.strip()
        mg = re.match(r'^(N\d+)\s*\(\s*T', t) or None
        if mg:
            cur = mg.group(1)
        mp = re.match(r'^(PH\d+):', t)
        if mp:
            cur = mp.group(1)
        if a.strip() != b.strip() and ('G441' in a):
            m = re.search(r'\(\s*([^)]+?)\s*\)\s*$', a.strip())  # Fanuc: 끝 (이름)
            if m and a.strip().startswith('G441'):
                res.append(cur + '|' + m.group(1))
            else:
                m2 = re.search(r';\s*(.+)$', a.strip())
                if m2:
                    res.append(cur + '|' + m2.group(1).strip())
    return res


def run(cmd, timeout=180):
    p = subprocess.run(cmd, capture_output=True, timeout=timeout)
    return p.returncode, (p.stdout.decode('utf-8', 'replace') + p.stderr.decode('utf-8', 'replace'))


def main():
    summary = []
    for op in ('40', '50', '60'):
        if ONLY and op != ONLY:
            continue
        root = os.path.join(R, 'OP' + op)
        for part in sorted(os.listdir(root)):
            pdir = os.path.join(root, part)
            cases = []
            if os.path.isdir(os.path.join(pdir, '보정전')):
                cases.append((part, pdir))
            for l in sorted(os.listdir(pdir)):
                if l.startswith('LOG_') and os.path.isdir(os.path.join(pdir, l, '보정전')):
                    cases.append((part + '_' + l, os.path.join(pdir, l)))
            unit = chr(64 + int(part[-3:]))  # 002 -> B ... 알파벳은 호기번호(1=A) 와 다르게 쓰일 수 있어 번호도 같이 넘김
            for label, cdir in cases:
                base = os.path.join(OUT, 'OP' + op, label)
                if tag != 'k':
                    base = os.path.join(OUT, 'OP' + op, label + '__' + tag)
                os.makedirs(base, exist_ok=True)
                fl = changed_feature_list(cdir)
                flp = os.path.join(base, 'feat.txt')
                if os.path.exists(flp) and tag == 'k':
                    pass
                open(flp, 'w', encoding='utf-8').write('\n'.join(fl))
                featarg = [flp] if fl else []
                t0 = time.time()
                if tag == 'k' or '--hconfig' in args:
                    # 기본 실행에서는 HDIA 엔진 결과가 없을 때만 돌린다. --hconfig 가 있으면 시나리오 설정으로 다시 돌린다
                    hd = os.path.join(base, 'hdia')
                    if '--hconfig' in args or not os.path.exists(os.path.join(hd, 'hdia_dump.tsv')):
                        shutil.rmtree(hd, ignore_errors=True)
                        os.makedirs(hd, exist_ok=True)
                        rc, so = run([HDIA, cdir, HCFG, OUT, os.path.join(hd, 'work'), hd, op, unit] + featarg)
                        if rc != 0:
                            print('HDIA 실패', label, so[-300:])
                kd = os.path.join(base, 'kalign')
                shutil.rmtree(kd, ignore_errors=True)
                os.makedirs(kd, exist_ok=True)
                rc, so = run([KT, '--hdiacmp', cdir, KCFG, HOLE, os.path.join(kd, 'work'), kd, op, str(int(part[-3:]))] + featarg)
                if rc != 0:
                    print('K-align 실패', label, so[-300:])
                summary.append((op, label, len(fl)))
                print('%s %-18s 개별체크 %2d  %.1fs' % ('OP' + op, label, len(fl), time.time() - t0), flush=True)
    json.dump(summary, open(os.path.join(OUT, 'cases_' + tag + '.json'), 'w'))


main()
