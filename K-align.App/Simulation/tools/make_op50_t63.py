"""OP50 T63 (BORING Ø38.4, 툴 리스트 L138.15) 3D 모델 만들기.

NC 는 T63(T20005063)을 부르는데(BT31~BT38, A20), 공구 3D 폴더에는 도면 T63 시트가 T52 로 옮겨져 있다
(OP50_T52: 도면 GAUGE 138.15 를 NC T52 의 TL 128.15 로 10 mm 줄인 것). 툴 리스트의 T63 은 L138.15 · Ø38.4 로 도면과 같으므로,
T52 의 회전 윤곽에서 줄인 구간(s 55.0~112.1)을 10 mm 되돌려 도면 길이를 복원하고 T63 로 만든다.

  python make_op50_t63.py <K-align_공구3D_시뮬레이션 폴더>
    -> <폴더>/공구3D/OP50/OP50_T63.stl (회전체, 중심선 +Z, 팁 Z=0) 와 src/data/tools_data.json 의 OP50 T63 항목 갱신
STEP 은 만들지 않는다(윤곽에서 STL 만 만든다). 도면에서 직접 뽑은 모델이 아니므로 sim_ready 는 '예'로 두되 note 에 출처를 적는다.
"""
import json, math, os, struct, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, '..', 'src', 'data', 'tools_data.json')
A, B, DELTA = 55.0, 112.1, 10.0          # T52 에서 줄였던 구간과 양


def stretch(profile, a, b, delta):
    out = []
    for z, r in profile:
        if z <= a + 1e-6: out.append((z, r))
        elif z >= b - 1e-6: out.append((round(z + delta, 3), r))
        else: out.append((round(a + (z - a) * (b - a + delta) / (b - a), 3), r))
    return out


def lathe_stl(profile, path, seg=96):
    """(z, r) 윤곽을 Z 축 둘레로 돌린 이진 STL. 팁 쪽(z 최소)과 끝(z 최대)은 원판으로 막는다."""
    tris = []
    ring = [[(r * math.cos(2 * math.pi * k / seg), r * math.sin(2 * math.pi * k / seg), z) for k in range(seg)] for z, r in profile]
    for i in range(len(profile) - 1):
        for k in range(seg):
            k2 = (k + 1) % seg
            a, b, c, d = ring[i][k], ring[i][k2], ring[i + 1][k2], ring[i + 1][k]
            tris.append((a, b, c)); tris.append((a, c, d))
    for idx, flip in ((0, True), (len(profile) - 1, False)):
        z = profile[idx][0]; ctr = (0.0, 0.0, z)
        for k in range(seg):
            k2 = (k + 1) % seg
            p, q = ring[idx][k], ring[idx][k2]
            tris.append((ctr, q, p) if flip else (ctr, p, q))
    with open(path, 'wb') as f:
        f.write(b'K-align OP50 T63 lathe from T52 drawing'.ljust(80, b' '))
        f.write(struct.pack('<I', len(tris)))
        for t in tris:
            n = np.cross(np.subtract(t[1], t[0]), np.subtract(t[2], t[0])); l = float(np.linalg.norm(n)) or 1.0
            f.write(struct.pack('<3f', *(n / l)))
            for v in t: f.write(struct.pack('<3f', *v))
            f.write(b'\x00\x00')
    return len(tris)


def main(src):
    tools = json.load(open(DATA, encoding='utf-8'))
    t52 = tools['tools']['OP50']['T52']
    t63 = tools['tools']['OP50']['T63']
    prof = [tuple(p) for p in stretch([tuple(p) for p in t52['profile']], A, B, DELTA)]
    fl = [z for (z, r), (z2, r2) in zip(prof, prof[1:]) if r >= 30.5 and r2 <= r - 4 and z2 - z < 0.2][-1]
    assert abs(fl - 138.15) < 0.05, fl
    out_stl = os.path.join(src, '공구3D', 'OP50', 'OP50_T63.stl')
    n = lathe_stl(prof, out_stl)
    rmax = max(r for _, r in prof)
    t63.update({
        'tool_code': 'T20005063', 'tool_type': 'BORRING', 'nc_dia_label': 'D11.5/31.84/36.9/38.4/10.5/37.4',
        'nc_tl_mm': '138.15', 'gauge_drawing_mm': '138.15', 'tip_offset_mm': 0.0,
        'length_3d_mm': '%.2f' % prof[-1][0], 'max_dia_3d_mm': '%.2f' % (2 * rmax), 'tip_dia_3d_mm': '%.2f' % (2 * prof[0][1]),
        'drawing_tool_no': 'T63', 'status': '툴 리스트와 일치', 'sim_ready': '예',
        'step_file': '', 'stl_file': '공구3D/OP50/OP50_T63.stl', 'shape_source': '도면 윤곽(T52 시트에서 길이 복원)',
        'note': "NC 가 부르는 T63(BT31~BT38, A20). 3D 폴더의 OP50_T52 가 도면 T63 시트(GAUGE 138.15, 보링 Ø36.9/38.4)를 NC T52(TL 128.15)에 맞춰 10 mm 줄인 것이라, 줄인 구간(s 55.0~112.1)을 되돌려 도면 길이 138.15 를 복원했다. 툴 리스트 T63(Ø38.4 L138.15)과 같다.",
        'uses': [{'angle': 'A20', 'holes': 'HOLE BT31-BT38', 'nc_dia': 'D11.5/31.84/36.9/38.4/10.5/37.4'}],
        'profile': [list(p) for p in prof],
    })
    json.dump(tools, open(DATA, 'w', encoding='utf-8'), ensure_ascii=False, separators=(',', ':'))
    print('T63 윤곽 %d점, 전장 %.2f, 최대 Ø%.2f, 게이지선(플랜지 끝) %.2f' % (len(prof), prof[-1][0], 2 * rmax, fl))
    print('STL 삼각형 %d -> %s' % (n, out_stl))


if __name__ == '__main__':
    if len(sys.argv) < 2: print(__doc__); sys.exit(2)
    main(sys.argv[1])
