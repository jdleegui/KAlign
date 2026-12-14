"""F9 시험 입력(K-align\\TestData)을 HDIA Build 26 엔진으로 돌린다.
시험 파일의 SN 줄은 옛 형식('(SN:HTH20040A13HI000020260316A)')이라 Build 26 이 읽지 못한다 → 사본에서만 SN 줄을 Build 26 형식으로 바꾼다. 원본 파일은 건드리지 않는다.
출력: out\\sample\\hdia\\hdia_dump.tsv, 같은 입력의 K-align 덤프(out\\sample\\k\\kalign_dump.tsv)
"""
import os, subprocess, shutil

T = r'C:\Users\2647619\source\repos\K-align\TestData'
H = r'C:\Users\2647619\nc_dl\hdia_cmp\harness'
S = os.path.join(H, 'out', 'sample')
shutil.rmtree(S, ignore_errors=True)
case = os.path.join(S, 'case')
os.makedirs(os.path.join(case, '보정전'))
os.makedirs(os.path.join(case, '보정후'))
shutil.copy(os.path.join(T, 'OP40_4_measure.txt'), os.path.join(case, '보정전', 'HTH2004004M13D20260811GI0000.txt'))
SN = '(SN=HTH2004004M13D20260811{k}I0000)'
for src, dst, k in (('O7513_F9.NC', '7513_F9.txt', 'W'), ('O7013_F9.NC', '7013_F9.txt', 'H')):
    b = open(os.path.join(T, 'F9', src), 'rb').read()
    try:
        t = b.decode('utf-8')
        enc = 'utf-8'
    except UnicodeDecodeError:
        t = b.decode('cp949')
        enc = 'cp949'
    nl = '\r\n' if '\r\n' in t else '\n'
    L = t.split(nl)
    for i, l in enumerate(L[:10]):
        if l.strip().startswith('(SN') or l.strip().startswith(';(SN'):
            L[i] = SN.format(k=k)
            break
    else:
        L.insert(2, SN.format(k=k))
    open(os.path.join(case, '보정전', dst), 'wb').write(nl.join(L).encode(enc))
# HDIA 설정: 운영 Config 에 시험 Config(Config.test.ini) 의 [Output]/[Option]/[40] 을 덮어쓴다
def rd(p):
    return open(p, encoding='utf-8-sig').read().replace('\r', '')
hd = rd(os.path.join(H, 'out', 'hdia_cfg.ini'))
tc = rd(os.path.join(T, 'Config.test.ini'))
import re
def sections(t):
    d, cur = {}, None
    for l in t.split('\n'):
        m = re.match(r'^\[(.+)\]\s*$', l.strip())
        if m:
            cur = m.group(1); d[cur] = []
        elif cur is not None:
            d[cur].append(l)
    return d
ts = sections(tc)
out = []
cur = None
for l in hd.split('\n'):
    m = re.match(r'^\[(.+)\]\s*$', l.strip())
    if m:
        cur = m.group(1)
        out.append(l)
        if cur in ('Option', 'Output') :
            out.extend(ts.get(cur, []))
        if cur == '040':
            out.extend(ts.get('40', []))
        continue
    if cur in ('Option', 'Output', '040'):
        continue   # 시험 Config 값으로 완전히 교체
    out.append(l)
open(os.path.join(S, 'cfg_test.ini'), 'w', encoding='utf-8').write('\n'.join(out))
os.makedirs(os.path.join(S, 'hdia'))
r = subprocess.run([os.path.join(H, 'hdia_ref', 'bin', 'HdiaRef.exe'), case, os.path.join(S, 'cfg_test.ini'), H + r'\out', os.path.join(S, 'hdia', 'work'), os.path.join(S, 'hdia'), '40', 'D'], capture_output=True)
print('HDIA rc', r.returncode, r.stderr.decode('utf-8', 'replace')[-300:])
os.makedirs(os.path.join(S, 'k'))
r = subprocess.run([r'C:\Users\2647619\source\repos\K-align\K-align.Tests\bin\x86\Release\K-align.Tests.exe', '--hdiacmp', case, os.path.join(T, 'Config.test.ini'), os.path.join(T, 'HoleChart.xml'), os.path.join(S, 'k', 'work'), os.path.join(S, 'k'), '40', '4'], capture_output=True)
print('K rc', r.returncode, r.stderr.decode('utf-8', 'replace')[-300:])
