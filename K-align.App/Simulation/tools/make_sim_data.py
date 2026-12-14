"""시뮬레이션용 데이터 만들기: 공구 3D 윤곽과 Creo 헤드(FINISH) 메시.

  python make_sim_data.py tools  <공구3D_시뮬레이션 폴더>            -> src/data/tools_data.json
  python make_sim_data.py head   <finish_tris.pkl>                  -> src/data/head_mesh.json

공구: 공구3D\OPxx\OPxx_Tnn.stl 은 중심선이 +Z, 팁이 Z=0 인 회전체이므로, z 별 최대 반지름 윤곽(z, r)만 뽑아 화면에서 회전시킨다.
      tool_manifest.json 의 길이·직경·상태·사용 구멍을 같이 담는다.
헤드: Creo 어셈블리에서 뽑은 FINISH(가공 후 헤드) 삼각형(CAD 좌표)을 부품 좌표(측정 기준 X,Y,Z)로 바꾸고 삼각형 수를 줄인다.
      부품 X = CAD Y - 95.5, 부품 Y = CAD X + 208.19, 부품 Z = CAD Z + 19.0
      Y·Z 는 홀 좌표(측정 기준)와 mm 단위로 맞춘 정합이다. X 는 T04 카운터보어(Ø24) 깊이로 정했다:
      CAD 큰 단 길이 50.0 ↔ NC 깊이 50.5, 바닥 CAD Y=55.9 ↔ 측정 X=-39.5, 위면 CAD Y=5.9 ↔ X=-89.6 (TopFace -90).
"""
import json, os, struct, sys, base64
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', 'src', 'data')
CAD_TO_PART = {'x_off': -95.5, 'y_off': 208.19, 'z_off': 19.0}   # 부품 X = CAD Y + x_off, 부품 Y = CAD X + y_off, 부품 Z = CAD Z + z_off


def read_stl(path):
    b = open(path, 'rb').read()
    n = struct.unpack('<I', b[80:84])[0]
    if 84 + n * 50 != len(b):
        raise ValueError('이진 STL 이 아닙니다: ' + path)
    a = np.frombuffer(b, dtype=np.dtype([('n', '<f4', 3), ('v', '<f4', (3, 3)), ('a', '<u2')]), count=n, offset=84)
    return a['v'].reshape(-1, 3).astype(np.float64)


def profile_of(v, tol=0.04):
    """회전체 윤곽: z 별 최대 반지름. 같은 z(0.02 mm 단위)로 묶고 직선 위 점을 줄인다."""
    r = np.hypot(v[:, 0], v[:, 1]); z = v[:, 2]
    key = np.round(z / 0.02).astype(np.int64)
    order = np.argsort(key, kind='stable'); key = key[order]; r = r[order]; z = z[order]
    bounds = np.flatnonzero(np.diff(key)) + 1
    starts = np.r_[0, bounds]; ends = np.r_[bounds, len(key)]
    pts = [(float(z[s:e].mean()), float(r[s:e].max())) for s, e in zip(starts, ends)]
    # 윤곽이 날카로운 단(같은 z 에서 반지름이 바뀌는 경우)을 살리려면 z 가 같은 점도 필요하지만, 0.02 mm 이하라 무시한다
    return simplify(pts, tol)


def simplify(pts, tol):
    if len(pts) < 3: return pts
    keep = [0, len(pts) - 1]
    def dist(p, a, b):
        (x, y), (x1, y1), (x2, y2) = p, a, b
        dx, dy = x2 - x1, y2 - y1
        if dx == 0 and dy == 0: return ((x - x1) ** 2 + (y - y1) ** 2) ** 0.5
        t = ((x - x1) * dx + (y - y1) * dy) / (dx * dx + dy * dy)
        t = max(0, min(1, t)); return ((x - (x1 + t * dx)) ** 2 + (y - (y1 + t * dy)) ** 2) ** 0.5
    stack = [(0, len(pts) - 1)]
    while stack:
        i, j = stack.pop()
        best, bi = -1, -1
        for k in range(i + 1, j):
            d = dist(pts[k], pts[i], pts[j])
            if d > best: best, bi = d, k
        if best > tol:
            keep.append(bi); stack += [(i, bi), (bi, j)]
    keep = sorted(set(keep))
    return [(round(pts[k][0], 3), round(pts[k][1], 3)) for k in keep]


def build_tools(src):
    man = json.load(open(os.path.join(src, '공구3D', 'tool_manifest.json'), encoding='utf-8-sig'))
    out = {'units': 'mm', 'axis': '중심선 +Z, 팁 Z=0', 'tools': {}}
    nprof = 0
    for t in man['tools']:
        proc, no = t['process'], t['tool_no']
        item = {k: t.get(k) for k in ('tool_code', 'tool_type', 'nc_dia_label', 'nc_tl_mm', 'gauge_drawing_mm', 'tip_offset_mm', 'length_3d_mm', 'max_dia_3d_mm', 'tip_dia_3d_mm', 'drawing_tool_no', 'status', 'sim_ready', 'note')}
        item['uses'] = t.get('uses', [])
        stl = os.path.join(src, t['stl_file'].replace('/', os.sep)) if t.get('stl_file') else ''
        if stl and os.path.exists(stl):
            item['profile'] = profile_of(read_stl(stl)); nprof += 1
        else:
            item['profile'] = None
        out['tools'].setdefault(proc, {})[no] = item
    p = os.path.join(OUT, 'tools_data.json')
    os.makedirs(OUT, exist_ok=True)
    json.dump(out, open(p, 'w', encoding='utf-8'), ensure_ascii=False, separators=(',', ':'))
    print('tools', sum(len(v) for v in out['tools'].values()), '3D 윤곽', nprof, '->', p, os.path.getsize(p) // 1024, 'KB')


def build_head(pkl, target_tris=150000):
    import pickle
    import vtk
    from vtk.util import numpy_support as ns
    tris = np.array(pickle.load(open(pkl, 'rb')), dtype=np.float64)          # (N,3,3) CAD 좌표
    v = tris.reshape(-1, 3)
    part = np.empty_like(v)
    part[:, 0] = v[:, 1] + CAD_TO_PART['x_off']
    part[:, 1] = v[:, 0] + CAD_TO_PART['y_off']
    part[:, 2] = v[:, 2] + CAD_TO_PART['z_off']
    # 좌표계가 반사(CAD x,y,z → 부품 y,x,z)이므로 삼각형 방향을 뒤집어 법선을 바깥으로 유지한다
    tri = part.reshape(-1, 3, 3)[:, [0, 2, 1], :]
    pts = vtk.vtkPoints(); pts.SetData(ns.numpy_to_vtk(tri.reshape(-1, 3), deep=True))
    cells = vtk.vtkCellArray()
    n_tri = len(tri)
    offsets = np.arange(0, n_tri * 3 + 1, 3, dtype=np.int64)          # VTK 9: 오프셋 + 연결 배열
    conn = np.arange(n_tri * 3, dtype=np.int64)
    cells.SetData(ns.numpy_to_vtkIdTypeArray(offsets, deep=True), ns.numpy_to_vtkIdTypeArray(conn, deep=True))
    pd = vtk.vtkPolyData(); pd.SetPoints(pts); pd.SetPolys(cells)
    cl = vtk.vtkCleanPolyData(); cl.SetInputData(pd); cl.SetTolerance(1e-6); cl.ToleranceIsAbsoluteOn(); cl.Update()
    print('정점 병합', cl.GetOutput().GetNumberOfPoints(), '삼각형', cl.GetOutput().GetNumberOfCells())
    dec = vtk.vtkQuadricDecimation(); dec.SetInputData(cl.GetOutput())
    dec.SetTargetReduction(max(0.0, 1.0 - target_tris / float(cl.GetOutput().GetNumberOfCells()))); dec.Update()
    o = dec.GetOutput()
    P = ns.vtk_to_numpy(o.GetPoints().GetData()).astype(np.float32)
    C = ns.vtk_to_numpy(o.GetPolys().GetConnectivityArray()).reshape(-1, 3).astype(np.uint32)
    print('감소 후 정점', len(P), '삼각형', len(C), 'bbox', P.min(0).round(1), P.max(0).round(1))
    out = {'units': 'mm', 'frame': '부품 좌표(측정 기준 X,Y,Z)', 'offset': CAD_TO_PART,
           'v': base64.b64encode(P.tobytes()).decode('ascii'), 'i': base64.b64encode(C.tobytes()).decode('ascii'),
           'nv': int(len(P)), 'nt': int(len(C))}
    p = os.path.join(OUT, 'head_mesh.json'); os.makedirs(OUT, exist_ok=True)
    json.dump(out, open(p, 'w'), separators=(',', ':'))
    print('->', p, os.path.getsize(p) // 1024, 'KB')


if __name__ == '__main__':
    if len(sys.argv) < 3 or sys.argv[1] not in ('tools', 'head'):
        print(__doc__); sys.exit(2)
    (build_tools if sys.argv[1] == 'tools' else build_head)(sys.argv[2])
