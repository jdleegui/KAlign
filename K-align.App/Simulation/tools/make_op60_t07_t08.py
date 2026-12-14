"""OP60 T07·T08 (GROOVE, 툴 리스트 Ø14.35·Ø14.94, L154) 를 툴 리스트 지름 기준으로 다시 만든다.

도면 윤곽의 절삭부(z 0~40)는 홈 가공 날 Ø28 + 목 Ø31.5 라 리스트 지름(Ø14.35·Ø14.94)과 다르다.
리스트 지름은 F7 홀 CAD 보어(Ø14.9, 깊이 13.15 mm)와 맞으므로 절삭 지름으로 보고,
절삭부(z 0~40)를 리스트 지름의 원통(팁 모따기 0.25 mm)으로 바꾸고 홀더 쪽(z 40 이후, 게이지선 154)은 도면 그대로 둔다.

  python make_op60_t07_t08.py <K-align_공구3D_시뮬레이션 폴더>
    -> <폴더>/공구3D/OP60/OP60_T07_listdia.stl, OP60_T08_listdia.stl (원본 STL·STEP 은 그대로), 매니페스트·tools_data.json 갱신
"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_op50_t63 import lathe_stl

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, '..', 'src', 'data', 'tools_data.json')
CUT_END = 40.0     # 도면에서 목(r15.75)이 끝나고 홀더 원뿔이 시작하는 z


def rebuild(profile, dia):
    r = dia / 2.0
    head = [(0.0, round(r - 0.25, 3)), (0.25, round(r, 3)), (CUT_END - 0.05, round(r, 3))]
    tail = [tuple(p) for p in profile if p[0] >= CUT_END - 1e-6]
    return head + tail


def main(src):
    tools = json.load(open(DATA, encoding='utf-8'))
    mp = os.path.join(src, '공구3D', 'tool_manifest.json')
    man = json.load(open(mp, encoding='utf-8'))
    for k in ('T07', 'T08'):
        t = tools['tools']['OP60'][k]
        dia = float(t['list_dia'])
        old = [tuple(p) for p in t['profile']]
        # 도면 윤곽: 원본 STL(OP60_Txx.stl, 이 스크립트가 바꾸지 않는다)에서 다시 읽는다. 이미 바꾼 뒤에도 같은 결과가 나온다.
        from make_sim_data import read_stl, profile_of
        drawing = profile_of(read_stl(os.path.join(src, '공구3D', 'OP60', 'OP60_%s.stl' % k)))
        prof = rebuild(drawing, dia)
        fl = [z for (z, r), (z2, r2) in zip(prof, prof[1:]) if r >= 30.5 and r2 <= r - 4 and z2 - z < 0.2][-1]
        assert abs(fl - 154.0) < 0.05, fl
        stl = os.path.join(src, '공구3D', 'OP60', 'OP60_%s_listdia.stl' % k)
        n = lathe_stl(prof, stl)
        t.update({'tip_dia_3d_mm': '%.2f' % dia, 'status': '툴 리스트 지름 기준', 'sim_ready': '확인 필요', 'gauge_drawing_mm': '154.0',
                  'note': '툴 리스트 지름 Ø%g 기준으로 절삭부(z 0~40)를 원통으로 만들었다(팁 모따기 0.25). 도면 윤곽(홈 날 Ø28 + 목 Ø31.5)은 원본 OP60_%s.stl 에 그대로 있다. 홀더 쪽(z 40~, 게이지선 154)은 도면 그대로. 리스트 Ø%g 는 F7 CAD 보어 Ø14.9 와 맞는다. NC 는 이 공구의 TL 을 ***, 지름을 D%s 로 적어 두었다.' % (dia, k, dia, t.get('nc_dia_label', '').lstrip('D')),
                  'profile': [list(p) for p in prof]})
        for e in man['tools']:
            if e['process'] == 'OP60' and e['tool_no'] == k:
                e.update({'stl_file': '공구3D/OP60/OP60_%s_listdia.stl' % k, 'tip_dia_3d_mm': '%.2f' % dia, 'shape_source': '툴 리스트 지름 기준(절삭부 원통, 홀더는 도면)',
                          'status': '툴 리스트 지름 기준', 'sim_ready': '확인 필요', 'note': t['note']})
        print('%s 팁 Ø%.2f, 절삭부 0~40, 게이지선 %.2f, 전장 %.2f, STL 삼각형 %d' % (k, dia, fl, prof[-1][0], n))
    json.dump(tools, open(DATA, 'w', encoding='utf-8'), ensure_ascii=False, separators=(',', ':'))
    json.dump(man, open(mp, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)


if __name__ == '__main__':
    if len(sys.argv) < 2: print(__doc__); sys.exit(2)
    main(sys.argv[1])
