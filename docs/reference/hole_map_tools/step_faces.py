"""FINISH 부품의 원통면별 축방향 범위(t_min,t_max) 를 면 경계 꼭짓점에서 구한다.
ADVANCED_FACE -> FACE_(OUTER_)BOUND -> EDGE_LOOP -> ORIENTED_EDGE -> EDGE_CURVE -> VERTEX_POINT -> CARTESIAN_POINT"""
import re, json, pickle, collections
import numpy as np
SRC = r'C:\Users\2647619\creo_work\step_out\kalign_head_asm.stp'
LO, HI = 3367672, 4913377
cyl = json.load(open('cyl_all.json'))['FINISH']
cyl_by_id = {c['id']: c for c in cyl}
head = re.compile(r'^#(\d+)\s*=\s*([A-Z_0-9]+)\s*\((.*)\)\s*;?\s*$', re.S)
ids = re.compile(r'#(\d+)')
face_surf, face_bounds, bound_loop, loop_edges, oedge, edge_v, vp, cp = {}, {}, {}, {}, {}, {}, {}, {}
buf = []
with open(SRC, 'r', encoding='latin-1', errors='replace') as f:
    for line in f:
        line = line.rstrip('\r\n')
        if not buf and not line.startswith('#'):
            continue
        buf.append(line)
        if not line.rstrip().endswith(';'):
            continue
        txt = ''.join(buf); buf = []
        m = head.match(txt)
        if not m:
            continue
        i = int(m.group(1))
        if i < LO or i > HI:
            continue
        typ, rest = m.group(2), m.group(3)
        if typ == 'ADVANCED_FACE':
            r = [int(x) for x in ids.findall(rest)]
            face_surf[i] = r[-1]; face_bounds[i] = r[:-1]
        elif typ in ('FACE_OUTER_BOUND', 'FACE_BOUND'):
            bound_loop[i] = int(ids.findall(rest)[0])
        elif typ == 'EDGE_LOOP':
            loop_edges[i] = [int(x) for x in ids.findall(rest)]
        elif typ == 'ORIENTED_EDGE':
            oedge[i] = int(ids.findall(rest)[0])
        elif typ == 'EDGE_CURVE':
            r = [int(x) for x in ids.findall(rest)]
            edge_v[i] = (r[0], r[1])
        elif typ == 'VERTEX_POINT':
            vp[i] = int(ids.findall(rest)[0])
        elif typ == 'CARTESIAN_POINT':
            nums = re.findall(r'[-+]?(?:\d+\.?\d*|\.\d+)(?:[Ee][-+]?\d+)?', rest[rest.index('('):])
            cp[i] = (float(nums[0]), float(nums[1]), float(nums[2]))
print('faces', len(face_surf), 'cp', len(cp))
out = {}
for fid, sid in face_surf.items():
    c = cyl_by_id.get(sid)
    if not c:
        continue
    o = np.array(c['o']); z = np.array(c['z'])
    ts = []
    for b in face_bounds[fid]:
        lp = bound_loop.get(b)
        for oe in loop_edges.get(lp, []):
            e = oedge.get(oe)
            for v in edge_v.get(e, ()):
                p = cp.get(vp.get(v))
                if p:
                    ts.append(float(np.dot(np.array(p) - o, z)))
    if ts:
        out.setdefault(sid, []).append((min(ts), max(ts)))
res = {}
for sid, rngs in out.items():
    res[sid] = [min(r[0] for r in rngs), max(r[1] for r in rngs)]
json.dump(res, open('cyl_extent.json', 'w'))
print('원통 범위 확보', len(res), '/', len(cyl))
