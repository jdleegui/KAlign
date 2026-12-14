"""밸브 열 위치를 CAD 에서 계산해 v2 와 비교.
 - 이미지 y : OP40 과 같은 기계 Z (CAD Z + 19) -> TOP: y = 1.458*Z + 607.76, BOTTOM: y = -1.4584*Z + 235.30 (확정 앵커 오차 0.06px)
 - 이미지 x : 축이 지나는 CAD X.  TOP 은 축이 Y=YDEPTH 평면과 만나는 X, BOTTOM 은 시트 원통 원점(연소실 면) X.
 번호 대응: IN(흡기)=70도 계열(CAD X>0 쪽), EX(배기)=110도 계열.  T15~22=EX 가이드, T23~30=IN 가이드(OP50 Y=180.25 / 227),  BT31~38=IN 시트, BT39~46=EX 시트.
"""
import json, math
import numpy as np
YDEPTH = 65.0
TOP = json.load(open('cad_top_axes.json')); BOT = json.load(open('cad_bottom_axes.json'))
solT = np.array(TOP['sol']); solB = np.array(BOT['sol']); tt = np.array(TOP['t'])   # CAD(X,Z)->기계(Y,Z) 이동량 [208.19, 19.0]
V2 = json.load(open('hole_positions_v2.json', encoding='utf-8'))['faces']
Z_EX = [39.75, -1.75, -56.25, -97.75, -152.25, -193.75, -248.25, -289.75]    # OP50 기계 Z
Z_IN = Z_EX[::-1]                                                              # T23 = Z -289.75 ... T30 = 39.75
# 70도 축(IN): 원점(80.5,158.0) 방향 (cos70, sin70).  110도 축(EX): 원점(-63.5,158.0) 방향 (cos110, sin110)
def x_at_depth(ox, oy, ang):
    th = math.radians(ang)
    return ox + (YDEPTH - oy) * math.cos(th) / math.sin(th)

def timg(X, Zm):
    return (np.array([X + tt[0], Zm, 1.0]) @ solT).tolist()

def bimg(X, Zm):
    return (np.array([X + tt[0], Zm, 1.0]) @ solB).tolist()

res = {}
xin = x_at_depth(80.5, 158.0, 70.0); xex = x_at_depth(-63.5, 158.0, 110.0)
print('가이드 축 X(Y=%.0f): IN %.1f  EX %.1f' % (YDEPTH, xin, xex))
for i in range(8):
    res['T%d' % (15 + i)] = timg(xex, Z_EX[i])
    res['T%d' % (23 + i)] = timg(xin, Z_IN[i])
# 시트: 연소실 면 원점 X (IN Φ37.4: 30.0 / EX Φ30.9: -12.5)
for i in range(8):
    res['BT%d' % (31 + i)] = bimg(30.0, Z_EX[i])
    res['BT%d' % (39 + i)] = bimg(-12.5, Z_EX[i])
json.dump(res, open('cad_valve_pos.json', 'w'))
for k, p in res.items():
    face = 'TOP' if k.startswith('T') else 'BOTTOM'
    h = V2[face]['holes'].get(k)
    cur = (round(h['x']), round(h['y'])) if h else None
    d = round(math.hypot(p[0] - h['x'], p[1] - h['y'])) if h else None
    print('%-5s CAD (%4.0f,%4.0f)  현재 %s [%s]  차이 %s px' % (k, p[0], p[1], cur, h['source'] if h else '-', d))
