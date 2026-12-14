"""기계 좌표(mm) 홀 (OP, 두 축) <-> CAD 원통 축선 (두 축) 을 mm 단위로 직접 맞춘다 (배율 1). 8방향 x 이동량 합의. 허용 오차 0.6mm."""
import json, sys, itertools
import numpy as np
from cad_register import axis_group

MC = json.load(open('machine_coords.json', encoding='utf-8'))


def machine_pts(op, prefix, axes):
    out = {}
    for k, v in MC.get(op, {}).items():
        if not k.startswith(prefix) or not all(a in v['xyz'] for a in axes):
            continue
        if not v['spread'] or max(v['spread'].values()) > 0.3:
            continue
        out[k] = np.array([v['xyz'][a] for a in axes], float)
    return out


def match(P, Q, tol=0.6):
    """P: CAD(N,2), Q: 기계(M,2). Q = A P + t. 후보 이동량은 (q_i - A p_j) 중 합의가 가장 큰 것."""
    best = None
    for swap in (False, True):
        for sx in (1, -1):
            for sy in (1, -1):
                A = np.array([[sx, 0], [0, sy]], float)
                if swap:
                    A = A @ np.array([[0, 1], [1, 0]], float)
                PP = P @ A.T
                T = (Q[:, None, :] - PP[None, :, :]).reshape(-1, 2)
                # 이동량 후보를 격자 투표로 센 뒤 상위 후보만 정밀 평가
                keys = np.round(T / tol).astype(int)
                u, cnt = np.unique(keys, axis=0, return_counts=True)
                for idx in np.argsort(-cnt)[:5]:
                    t = T[(keys == u[idx]).all(1)].mean(0)
                    d = np.hypot(*((PP + t)[:, None, :] - Q[None, :, :]).transpose(2, 0, 1)).min(0)
                    n = int((d < tol).sum())
                    if best is None or n > best[0]:
                        best = (n, swap, sx, sy, t)
    return best


if __name__ == '__main__':
    op, prefix = sys.argv[1], sys.argv[2]
    maxis = sys.argv[3]            # 기계 좌표 두 축 예: YZ
    cad_axis = int(sys.argv[4])    # CAD 원통 축 방향 0/1/2
    qd = machine_pts(op, prefix, list(maxis))
    names = list(qd); Q = np.array([qd[k] for k in names])
    pts, info, other = axis_group(cad_axis)
    rmax = np.array([max(r for r, _ in i) for i in info])
    P = pts[rmax < 40]
    print(op, prefix, maxis, '기계 홀', len(Q), '| CAD', 'XYZ'[cad_axis], '축선', len(P), '(축 평면좌표', ['XYZ'[o] for o in other], ')')
    n, swap, sx, sy, t = match(P, Q)
    print('일치', n, '/', len(Q), 'swap', swap, 'sx', sx, 'sy', sy, 't', t.round(2))
