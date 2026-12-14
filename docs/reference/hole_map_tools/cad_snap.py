"""기계 좌표로 확정되지 않은 홀을 CAD 원통 축선으로 옮긴다.
조건: 면 변환(CAD->이미지)이 기계 좌표 앵커로 확정된 면(TOP/BOTTOM/FRONT/BACK), 스펙 지름(Φ)과 같은 반지름의 원통이 있는 축선,
현재 위치에서 허용 거리 이내, 같은 번호 계열 안에서 한 축선은 번호 한 개만(이미 쓰인 축선은 제외).
결과: hole_positions_v3.json (source 'cad' 추가), cad_snap_report.json"""
import json, re, math
import numpy as np
from cad_register import axis_group

V2 = json.load(open('hole_positions_v2.json', encoding='utf-8'))
HM = json.load(open(r'C:\Users\2647619\OneDrive - Hyundai Motor and Kia\바탕 화면\광명)3차원측정 공정검토\검토 리포트\22111-2S800_홀번호지도\hole_map.json', encoding='utf-8'))
SHEET = {'TOP': 'TOP', 'BOTTOM': 'BOTTOM', 'FRONT': 'FRONT', 'BACK': 'BACK'}
TOL = {'TOP': 40.0, 'BOTTOM': 40.0, 'FRONT': 60.0, 'BACK': 60.0}
RTOL = 0.16


def spec_radii(spec):
    r = set()
    for m in re.finditer(r'[Φφ]\s*(\d+(?:\.\d+)?)', spec or ''):
        r.add(round(float(m.group(1)) / 2, 3))
    return r


def top_bottom_transform(face):
    d = json.load(open('cad_%s_axes.json' % face.lower()))
    sol = np.array(d['sol']); t = np.array(d['t'])
    return lambda p: np.r_[p + t, 1.0] @ sol


def side_transform(face):
    d = json.load(open('cad_tf_%s.json' % face))
    A = np.array([[d['sx'], 0], [0, d['sy']]], float)
    if d['swap']:
        A = A @ np.array([[0, 1], [1, 0]], float)
    return lambda p: (p @ A.T) * d['scale'] + np.array(d['t'])


def num(k):
    return int(re.sub(r'\D', '', k) or 0)


out = json.loads(json.dumps(V2))
report = {}
for face, axis in (('TOP', 1), ('BOTTOM', 1), ('FRONT', 2), ('BACK', 2)):
    tf = top_bottom_transform(face) if face in ('TOP', 'BOTTOM') else side_transform(face)
    pts, info, other = axis_group(axis)
    rset = [set(round(r, 3) for r, _ in i) for i in info]
    img = np.array([tf(p) for p in pts])
    holes = out['faces'][face]['holes']
    hm = HM['faces'][face]
    used = {}
    # 이미 기계 좌표로 확정된 홀이 쓰는 축선은 예약
    for k, h in holes.items():
        if h['source'].startswith('machine'):
            j = int(np.argmin(np.hypot(*(img - [h['x'], h['y']]).T)))
            if math.hypot(*(img[j] - [h['x'], h['y']])) < 2.0:
                used.setdefault(j, k)
    rep = []
    order = sorted([k for k, h in holes.items() if not h['source'].startswith('machine')], key=num)
    for k in order:
        h = holes[k]
        spec = (hm['holes'].get(k, {}) if 'holes' in hm else hm.get(k, {})).get('spec', '') if isinstance(hm, dict) else ''
        want = spec_radii(spec)
        if not want:
            rep.append((k, 'nospec', None)); continue
        d = np.hypot(*(img - [h['x'], h['y']]).T)
        cand = [j for j in np.argsort(d)[:60] if d[j] <= TOL[face] and any(abs(a - b) <= RTOL for a in want for b in rset[j]) and j not in used]
        if not cand:
            rep.append((k, 'nocand', None)); continue
        j = cand[0]
        used[j] = k
        mv = float(d[j])
        rep.append((k, 'snap', round(mv, 1)))
        h['x'], h['y'] = round(float(img[j][0]), 1), round(float(img[j][1]), 1)
        h['pos'] = 'cad'; h['source'] = 'cad ' + h['source'].split()[0]
    cnt = {s: sum(1 for r in rep if r[1] == s) for s in ('snap', 'nocand', 'nospec')}
    report[face] = {'counts': cnt, 'moves': [r for r in rep if r[1] == 'snap'], 'unresolved': [r[0] for r in rep if r[1] != 'snap']}
    big = sorted([r for r in rep if r[1] == 'snap'], key=lambda r: -r[2])[:10]
    print(face, cnt, '큰 이동', big)
    print('   미해결', report[face]['unresolved'])
json.dump(out, open('hole_positions_v3.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
json.dump(report, open('cad_snap_report.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
