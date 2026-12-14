"""CAD(STEP) 원통 축 위치 -> 면 이미지 변환을 기존 확정 홀(machine/chart)로 맞춘다. 8가지 방향 x 이동량 x 배율을 탐색해 가장 많은 홀이 가까이 맞는 변환을 고른다."""
import json, itertools, sys
import numpy as np

C = json.load(open('cyl_all.json'))['FINISH']
V2 = json.load(open('hole_positions_v2.json', encoding='utf-8'))['faces']
Z = np.array([c['z'] for c in C]); O = np.array([c['o'] for c in C]); R = np.array([c['r'] for c in C])


def axis_group(a, tol=0.9995):
    """주축 a(0=X,1=Y,2=Z) 평행 원통의 (평면 좌표 2개, 반지름, 축 좌표) 를 반환. 같은 축선·반지름은 하나로 합친다."""
    m = np.abs(Z[:, a]) > tol
    o, r = O[m], R[m]
    other = [i for i in range(3) if i != a]
    keys = {}
    for p, rr in zip(o, r):
        k = (round(p[other[0]], 1), round(p[other[1]], 1))
        keys.setdefault(k, []).append((rr, p[a]))
    pts = np.array(list(keys.keys()))
    info = [keys[k] for k in keys]
    return pts, info, other


def best_transform(P, Q, scale_guess, n_iter=1):
    """P: CAD 평면점(N,2), Q: 이미지 기준 홀(M,2). 8방향(회전/반사) x 이동 후보로 정합, 각 후보의 inlier 수로 선택."""
    best = None
    Qc = Q
    for swap in (False, True):
        for sx in (1, -1):
            for sy in (1, -1):
                A = np.array([[sx, 0], [0, sy]], float)
                if swap:
                    A = A @ np.array([[0, 1], [1, 0]], float)
                for s in scale_guess:
                    PP = (P @ A.T) * s
                    # 이동 후보: Q 한 점과 PP 한 점을 맞춘다(Q 앞 8개 x PP 전체)
                    for q in Qc[:8]:
                        for p in PP:
                            t = q - p
                            d = np.hypot(*(((PP + t)[:, None, :] - Qc[None, :, :])).transpose(2, 0, 1))
                            nn = d.min(0)
                            n = int((nn < 3.0).sum())
                            if best is None or n > best[0]:
                                best = (n, swap, sx, sy, s, t.copy())
    return best


if __name__ == '__main__':
    face = sys.argv[1] if len(sys.argv) > 1 else 'TOP'
    axis = int(sys.argv[2]) if len(sys.argv) > 2 else 2
    holes = V2[face]['holes']
    Q = np.array([[h['x'], h['y']] for h in holes.values() if h['source'].startswith('machine')], float)
    print(face, 'anchors', len(Q))
    pts, info, other = axis_group(axis)
    rmax = np.array([max(r for r, _ in i) for i in info])
    sel = rmax < 12
    P = pts[sel]
    print('CAD 축', 'XYZ'[axis], '축선', len(pts), '반지름<12', sel.sum())
    print('CAD bbox', P.min(0), P.max(0), '이미지 앵커 bbox', Q.min(0), Q.max(0))
