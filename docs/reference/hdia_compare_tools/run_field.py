"""HDIA최종\\261002 측정프로그램\\데이터 의 현장 측정 파일(173개)을 같은 공정·호기의 NC 에 넣어 HDIA 엔진과 K-align 을 비교한다.
- NC: 검증데이터 의 같은 공정·호기 '보정전' 7513/7013 (호기 NC 가 있는 호기만: OP40 2·4·6·7·10, OP50 2·4·6·8·10, OP60 2·4·6·8·10)
- 정답은 없다(두 프로그램의 일치 비교). 같은 입력에서 매핑 · 각도 · 공정 · 자동 체크 · 개별 · 저장 NC 가 같은지 본다.
- 개별 단계: 자동 체크된 형상만으로 실행(두 프로그램 동일 조건)
출력: out\\field\\<OP>\\<호기>\\<파일번호>\\{hdia,kalign}
"""
import os, re, sys, shutil, subprocess, json, hashlib

DATA = r'C:\Users\2647619\OneDrive - Hyundai Motor and Kia\바탕 화면\광명)3차원측정 공정검토\HDIA최종\261002 측정프로그램\데이터'
R = r'C:\Users\2647619\OneDrive - Hyundai Motor and Kia\바탕 화면\광명)3차원측정 공정검토\화성세타 헤드라인 PoC검증\NC_Correction_Data\검증데이터'
H = r'C:\Users\2647619\nc_dl\hdia_cmp\harness'
OUT = os.path.join(H, 'out', 'field')
HDIA = os.path.join(H, 'hdia_ref', 'bin', 'HdiaRef.exe')
KT = r'C:\Users\2647619\source\repos\K-align\K-align.Tests\bin\x86\Release\K-align.Tests.exe'
KCFG = r'C:\Users\2647619\source\repos\K-align\K-align.App\Config.ini'
HCFG = os.path.join(H, 'out', 'hdia_cfg.ini')
HOLE = r'C:\Users\2647619\source\repos\K-align\K-align.App\HoleChart.xml'
sc = ''
if '--scen' in sys.argv:
    sc = sys.argv[sys.argv.index('--scen') + 1]
    KCFG = os.path.join(H, 'cfg', 'k_%s.ini' % sc)
    HCFG = os.path.join(H, 'cfg', 'h_%s.ini' % sc)
    OUT = os.path.join(H, 'out', 'field_' + sc)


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


def machine_dirs():
    """(공정, 호기번호) → 보정전 NC 폴더"""
    m = {}
    for op in ('40', '50', '60'):
        root = os.path.join(R, 'OP' + op)
        for part in sorted(os.listdir(root)):
            u = int(part[-3:])
            m[(op, u)] = os.path.join(root, part, '보정전')
    return m


def run(cmd):
    p = subprocess.run(cmd, capture_output=True, timeout=300)
    return p.returncode


def main():
    md = machine_dirs()
    items = []
    for r, _, fs in os.walk(DATA):
        for f in sorted(fs):
            p = os.path.join(r, f)
            lines = rd(p)
            sp = [l for l in lines[:8] if '특기사항' in l]
            m = re.search(r'OP[-\s]*(\d\d)[-\s]*(\d+)', f + ' ' + (sp[0] if sp else ''))
            if not m:
                continue
            op, u = m.group(1), int(m.group(2))
            if (op, u) in md:
                items.append((op, u, p))
    items.sort()
    print('NC 가 있는 호기의 측정 파일', len(items), '개', flush=True)
    meta = []
    for i, (op, u, p) in enumerate(items):
        key = '%s_%02d_%03d' % (op, u, i)
        base = os.path.join(OUT, 'OP' + op, key)
        shutil.rmtree(base, ignore_errors=True)
        case = os.path.join(base, 'case')
        os.makedirs(os.path.join(case, '보정전'))
        os.makedirs(os.path.join(case, '보정후'))
        src = md[(op, u)]
        for f in os.listdir(src):
            if f.endswith('.txt') and f.startswith(('7', 'O_')):
                shutil.copy(os.path.join(src, f), os.path.join(case, '보정전', f))
        # HDIA·K-align 모두 'HTH...' 로 시작하는 측정 파일을 찾는다. 이름은 NC 의 SN 호기와 맞춘 임의 이름(내용은 현장 측정 파일 그대로)
        sn = [x for x in os.listdir(src) if x.startswith('HTH')]
        nm = sn[0] if sn else 'HTH20%s%03dM13D20260101GI0000.txt' % (op, u)
        shutil.copy(p, os.path.join(case, '보정전', nm))
        hd = os.path.join(base, 'hdia'); kd = os.path.join(base, 'kalign')
        os.makedirs(hd); os.makedirs(kd)
        # 1단계: 자동 체크만으로 실행하려면 HDIA 가 먼저 자동 체크 목록을 만들어야 한다 → HdiaRef 는 개별 목록이 없으면 개별 단계를 건너뛴다.
        rc1 = run([HDIA, case, HCFG, os.path.join(H, 'out'), os.path.join(hd, 'work'), hd, op, 'A'])
        feat = os.path.join(base, 'autochk.txt')
        want = []
        dump = os.path.join(hd, 'hdia_dump.tsv')
        if os.path.exists(dump):
            for l in open(dump, encoding='utf-8'):
                q = l.rstrip('\n').split('\t')
                if q[0] == 'CHK' and q[3] == '1':
                    want.append(q[1] + '|' + q[2])
        open(feat, 'w', encoding='utf-8').write('\n'.join(want))
        if want:
            shutil.rmtree(hd, ignore_errors=True); os.makedirs(hd)
            rc1 = run([HDIA, case, HCFG, os.path.join(H, 'out'), os.path.join(hd, 'work'), hd, op, 'A', feat])
        rc2 = run([KT, '--hdiacmp', case, KCFG, HOLE, os.path.join(kd, 'work'), kd, op, str(u)] + ([feat] if want else []))
        meta.append({'key': key, 'op': op, 'unit': u, 'file': os.path.basename(p), 'src': p, 'autochk': len(want), 'rc': [rc1, rc2]})
        if i % 20 == 0:
            print(i, key, 'autochk', len(want), flush=True)
    json.dump(meta, open(os.path.join(OUT, 'meta.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print('완료', len(meta))


main()
