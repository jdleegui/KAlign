"""FRONT/BACK(Z축 원통, 평면 X,Y), LEFT/RIGHT(X축 원통, 평면 Y,Z): 현재 번호 위치(v2)를 목표로 CAD 축선 -> 이미지 변환을 탐색한다.
8방향 x 배율 후보 x 이동 합의. 허용 오차 4px."""
import json, sys, math
import numpy as np
from cad_register import axis_group, V2

face = sys.argv[1]; axis = int(sys.argv[2]); scales = [float(s) for s in sys.argv[3].split(',')]
tol = float(sys.argv[4]) if len(sys.argv) > 4 else 4.0
holes = V2[face]['holes']
Q = np.array([[h['x'], h['y']] for h in holes.values()], float)
print(face, '번호', len(Q), 'bbox', Q.min(0).round(), Q.max(0).round())
pts, info, other = axis_group(axis)
rmax = np.array([max(r for r, _ in i) for i in info])
P = pts[rmax < 40]
print('CAD 축선', len(P), 'bbox', P.min(0).round(1), P.max(0).round(1), '평면', ['XYZ'[o] for o in other])
best = None
for swap in (False, True):
    for sx in (1, -1):
        for sy in (1, -1):
            A = np.array([[sx, 0], [0, sy]], float)
            if swap:
                A = A @ np.array([[0, 1], [1, 0]], float)
            for s in scales:
                PP = (P @ A.T) * s
                T = (Q[:, None, :] - PP[None, :, :]).reshape(-1, 2)
                keys = np.round(T / tol).astype(int)
                u, cnt = np.unique(keys, axis=0, return_counts=True)
                for idx in np.argsort(-cnt)[:6]:
                    t = T[(keys == u[idx]).all(1)].mean(0)
                    d = np.hypot(*((PP + t)[:, None, :] - Q[None, :, :]).transpose(2, 0, 1)).min(0)
                    n = int((d < tol).sum())
                    if best is None or n > best[0]:
                        best = (n, swap, sx, sy, s, t, float(np.mean(d[d < tol])) if n else 0)
n, swap, sx, sy, s, t, me = best
print('inlier', n, '/', len(Q), 'swap', swap, 'sx', sx, 'sy', sy, 'scale', s, 't', t.round(2), '평균오차', round(me, 2))
json.dump({'face': face, 'axis': axis, 'swap': swap, 'sx': sx, 'sy': sy, 'scale': s, 't': t.tolist(), 'inliers': n}, open('cad_tf_%s.json' % face, 'w'))
