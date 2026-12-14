"""FINISH 부품 원통면 -> (축 위치, 축 방향, 반지름). 어셈블리 변환 확인. 결과를 cyl_finish.json 으로 저장."""
import pickle, re, json
import numpy as np
D = pickle.load(open(r'C:\Users\2647619\creo_work\holes\step_ents.pkl', 'rb'))
E = D['ents']
AX, PT, DR = E['AXIS2_PLACEMENT_3D'], E['CARTESIAN_POINT'], E['DIRECTION']
num = re.compile(r'[-+]?(?:\d+\.?\d*|\.\d+)(?:[Ee][-+]?\d+)?')


def vec(s):
    return np.array([float(x) for x in num.findall(s.split(',(')[-1] if ',(' in s else s)][:3])


def pt(i):
    s = PT[i]
    return np.array([float(x) for x in num.findall(s[s.index('('):])][:3])


def dr(i):
    s = DR[i]
    return np.array([float(x) for x in num.findall(s[s.index('('):])][:3])


def placement(i):
    s = AX[i]                     # '',#loc,#axis,#refdir
    ids = [int(x) for x in re.findall(r'#(\d+)', s)]
    return pt(ids[0]), dr(ids[1]), dr(ids[2]) if len(ids) > 2 else None


for i in (1616448, 1616469, 3367667, 3367682, 4913373, 4913387, 4913405):
    if i in AX:
        o, z, x = placement(i)
        print('placement', i, np.round(o, 3), np.round(z, 4), None if x is None else np.round(x, 4))

parts = {'OL_TOOL': (0, 1616456), 'TOOL': (1616456, 3367672), 'FINISH': (3367672, 4913377)}
out = {}
for name, (lo, hi) in parts.items():
    rows = []
    for i, s in E['CYLINDRICAL_SURFACE'].items():
        if not (lo <= i < hi):
            continue
        ids = [int(x) for x in re.findall(r'#(\d+)', s)]
        r = float(s.rsplit(',', 1)[-1])
        o, z, _ = placement(ids[0])
        rows.append({'id': i, 'o': o.round(4).tolist(), 'z': z.round(6).tolist(), 'r': r})
    out[name] = rows
    print(name, len(rows))
json.dump(out, open(r'C:\Users\2647619\creo_work\holes\cyl_all.json', 'w'))
f = out['FINISH']
P = np.array([c['o'] for c in f]); R = np.array([c['r'] for c in f])
print('FINISH origin bbox', P.min(0).round(1), P.max(0).round(1))
print('radius quantiles', np.percentile(R, [0, 10, 50, 90, 100]).round(2))
