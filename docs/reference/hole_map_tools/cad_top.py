"""TOP: CAD(Y축 원통, 평면 X,Z) -> 이미지. OP40 기계 좌표 일치 홀로 변환(스케일 1.458 근처 상사변환) 확정 후, 번호별 CAD 후보를 대응시킨다."""
import json, math
import numpy as np
from cad_register import axis_group, V2
from cad_mm import machine_pts, match

holes = V2['TOP']['holes']
qd = machine_pts('OP40', 'T', ['Y', 'Z'])
names = list(qd); Q = np.array([qd[k] for k in names])
pts, info, other = axis_group(1)
rmax = np.array([max(r for r, _ in i) for i in info])
rmin = np.array([min(r for r, _ in i) for i in info])
ymean = np.array([np.mean([a for _, a in i]) for i in info])
n, swap, sx, sy, t = match(pts[rmax < 40], Q)
print('mm 일치', n)
# CAD(X,Z) -> 기계(Y,Z)
M = pts + t                                         # (N,2) 기계 Y,Z
# 이미지 변환: 기계 (Y,Z) -> 이미지(x,y)  (확정 홀로 최소제곱 + 배율 자유 상사)
mc_img = {}
for k in names:
    h = holes.get(k)
    if h and h['source'].startswith('machine'):
        mc_img[k] = ((qd[k]), (h['x'], h['y']))
P = np.array([v[0] for v in mc_img.values()]); I = np.array([v[1] for v in mc_img.values()])
A = np.c_[P, np.ones(len(P))]
sol, *_ = np.linalg.lstsq(A, I, rcond=None)
res = np.hypot(*(A @ sol - I).T)
print('기계->이미지 아핀', sol.round(4).tolist(), '앵커', len(P), '평균오차', res.mean().round(2), '최대', res.max().round(2))
img = np.c_[M, np.ones(len(M))] @ sol               # 모든 CAD 축선의 이미지 위치
out = []
for i in range(len(pts)):
    out.append({'cadX': float(pts[i][0]), 'cadZ': float(pts[i][1]), 'mY': float(M[i][0]), 'mZ': float(M[i][1]), 'x': float(img[i][0]), 'y': float(img[i][1]),
                'rmin': float(rmin[i]), 'rmax': float(rmax[i]), 'ymean': float(ymean[i]), 'n': len(info[i])})
json.dump({'sol': sol.tolist(), 't': t.tolist(), 'axes': out}, open('cad_top_axes.json', 'w'))
print('CAD 축선', len(out))
# 번호별 최근접 CAD 축선
print('번호  출처     현재위치      최근접 CAD(이미지px 차이)  반지름  기계Y,Z')
rows = []
for k, h in sorted(holes.items(), key=lambda kv: int(''.join(c for c in kv[0] if c.isdigit()) or 0)):
    d = np.hypot(img[:, 0] - h['x'], img[:, 1] - h['y'])
    j = int(np.argmin(d))
    rows.append((k, h['source'].split()[0], round(h['x']), round(h['y']), round(float(d[j]), 1), round(rmin[j], 1), round(rmax[j], 1), round(M[j][0], 1), round(M[j][1], 1)))
for r in rows:
    print('%-5s %-8s (%4d,%4d)  d=%5.1f  r=%4.1f~%4.1f  Y%6.1f Z%6.1f' % r)
