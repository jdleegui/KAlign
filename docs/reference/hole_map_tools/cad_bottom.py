"""BOTTOM: OP40 BT 기계 좌표 <-> CAD(Y축 원통 X,Z) mm 일치, 이미지 변환(기계 Y,Z -> 이미지)을 확정 홀로 구하고,
BT51/BT52 등 기계 좌표가 없는 홀의 CAD 후보(스펙 반지름 일치, Y축 원통)를 이미지 위치와 함께 낸다."""
import json, math
import numpy as np
from cad_register import axis_group, V2
from cad_mm import machine_pts, match

holes = V2['BOTTOM']['holes']
qd = machine_pts('OP40', 'BT', ['Y', 'Z'])
names = list(qd); Q = np.array([qd[k] for k in names])
pts, info, other = axis_group(1)
rmax = np.array([max(r for r, _ in i) for i in info]); rmin = np.array([min(r for r, _ in i) for i in info])
ymean = np.array([np.mean([a for _, a in i]) for i in info])
n, swap, sx, sy, t = match(pts[rmax < 40], Q)
print('OP40 BT 기계홀', len(Q), 'CAD 일치', n, 'sx', sx, 'sy', sy, 't', t.round(2))
M = pts + t
P, I, nm = [], [], []
for k in names:
    h = holes.get(k)
    if h and h['source'].startswith('machine'):
        P.append(qd[k]); I.append((h['x'], h['y'])); nm.append(k)
P = np.array(P); I = np.array(I)
A = np.c_[P, np.ones(len(P))]
sol, *_ = np.linalg.lstsq(A, I, rcond=None)
res = np.hypot(*(A @ sol - I).T)
print('기계->이미지', sol.round(4).tolist(), '앵커', len(P), '오차 평균/최대', res.mean().round(2), res.max().round(2))
img = np.c_[M, np.ones(len(M))] @ sol
json.dump({'sol': sol.tolist(), 't': t.tolist(), 'axes': [{'mY': float(M[i][0]), 'mZ': float(M[i][1]), 'x': float(img[i][0]), 'y': float(img[i][1]), 'rmin': float(rmin[i]), 'rmax': float(rmax[i]), 'ymean': float(ymean[i])} for i in range(len(pts))]}, open('cad_bottom_axes.json', 'w'))
for k in ('BT51', 'BT52', 'BT53', 'BT54', 'BT55', 'BT56', 'BT57', 'BT58', 'BT59', 'BT60'):
    h = holes.get(k)
    if not h:
        print(k, '없음'); continue
    d = np.hypot(img[:, 0] - h['x'], img[:, 1] - h['y'])
    order = np.argsort(d)[:4]
    print(k, h['source'], (round(h['x']), round(h['y'])), '스펙', V2['BOTTOM']['holes'][k].get('spec', '')[:30], '| 후보', [(round(float(img[j][0])), round(float(img[j][1])), round(float(d[j])), '%.1f~%.1f' % (rmin[j], rmax[j])) for j in order])
