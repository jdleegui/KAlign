"""OP60 T28 (DRILL Ø15, TL160) 3D 모델 만들기.

NC 는 T28(T20006028, B7 홀, B90)을 부른다(OP60 메인 L695~). 7013/7513 에는 T28 줄과 T62 줄이 둘 다 B7 로 있다.
공구 3D 폴더의 도면 시트(ITM WATER HOLE B7)는 홀더 HSK63A-D20-L090 + 버니싱 드릴 DNOS(17/18-26.75/120X20)GS, 게이지 160 으로 T62 와 같고,
팁 반경이 그림에서 r7.5(Ø15), 시트 텍스트에서 Ø17 이라 서로 다르다. NC 는 T28 = D15, T62 = D17 로 두 공구를 따로 부른다.
따라서 T28 은 T62 와 같은 도면 구조(게이지 160, 팁부 길이 25.25 mm, 단 26.75)에서 팁부 반지름만 7.5(Ø15)로 한 회전체로 만든다.

  python make_op60_t28.py <K-align_공구3D_시뮬레이션 폴더>
    -> <폴더>/공구3D/OP60/OP60_T28.stl, 매니페스트 항목, src/data/tools_data.json 의 OP60 T28 항목 갱신
도면에서 직접 뽑은 모델이 아니라 T62 윤곽의 팁부 반지름만 바꾼 근사 모델이다.
"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_op50_t63 import lathe_stl

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, '..', 'src', 'data', 'tools_data.json')
TIP_R_NEW, TIP_R_OLD = 7.5, 8.502      # T62 팁부 반지름 -> T28 (Ø15)


def main(src):
    tools = json.load(open(DATA, encoding='utf-8'))
    t62 = tools['tools']['OP60']['T62']; t28 = tools['tools']['OP60']['T28']
    prof = []
    for z, r in t62['profile']:
        # 팁부(0 ~ 25.25 mm)의 일정 반지름만 바꾼다. 단(26.75)에서 r10.002 로 커지는 구간부터는 도면 그대로.
        prof.append((z, TIP_R_NEW if abs(r - TIP_R_OLD) < 0.01 and z <= 25.3 else r))
    assert abs(prof[0][1] - TIP_R_NEW) < 1e-9
    fl = [z for (z, r), (z2, r2) in zip(prof, prof[1:]) if r >= 30.5 and r2 <= r - 4 and z2 - z < 0.2][-1]
    assert abs(fl - 160.0) < 0.05, fl
    out_stl = os.path.join(src, '공구3D', 'OP60', 'OP60_T28.stl')
    n = lathe_stl(prof, out_stl)
    rmax = max(r for _, r in prof)
    t28.update({
        'tool_code': 'T20006028', 'tool_type': 'DRILL', 'nc_dia_label': 'D15', 'nc_tl_mm': '160', 'gauge_drawing_mm': '160.0', 'tip_offset_mm': 0.0,
        'length_3d_mm': '%.2f' % prof[-1][0], 'max_dia_3d_mm': '%.2f' % (2 * rmax), 'tip_dia_3d_mm': '%.2f' % (2 * prof[0][1]),
        'drawing_tool_no': 'T28', 'status': '일치(근사 모델)', 'sim_ready': '확인 필요',
        'step_file': '', 'stl_file': '공구3D/OP60/OP60_T28.stl', 'shape_source': '근사(T62 도면 윤곽에서 팁부 반지름만 7.5 로 변경)',
        'note': "NC 가 부르는 T28(B7, B90, D15, TL160). 도면 시트(ITM WATER HOLE B7)의 공구가 T62(D17)와 같은 구조라 T62 의 윤곽을 쓰되 팁부(0~25.25 mm) 반지름을 도면 그림의 r7.5(Ø15)로 바꿨다. 도면에서 직접 뽑은 모델이 아니므로 확인 필요.",
        'uses': [{'angle': 'B90', 'holes': 'HOLE B7', 'nc_dia': 'D15'}],
        'profile': [list(p) for p in prof],
    })
    json.dump(tools, open(DATA, 'w', encoding='utf-8'), ensure_ascii=False, separators=(',', ':'))
    # 공구 3D 폴더 매니페스트
    mp = os.path.join(src, '공구3D', 'tool_manifest.json')
    man = json.load(open(mp, encoding='utf-8'))
    if not any(x['process'] == 'OP60' and x['tool_no'] == 'T28' for x in man['tools']):
        base = [x for x in man['tools'] if x['process'] == 'OP60' and x['tool_no'] == 'T62'][0]
        e = json.loads(json.dumps(base))
        e.update({'tool_no': 'T28', 'tool_code': 'T20006028', 'nc_dia_label': 'D15', 'tip_dia_3d_mm': '%.2f' % (2 * prof[0][1]),
                  'stl_file': '공구3D/OP60/OP60_T28.stl', 'step_file': '', 'drawing_tool_no': 'T28', 'shape_source': t28['shape_source'],
                  'status': '일치(근사 모델)', 'sim_ready': '확인 필요', 'note': t28['note'], 'uses': t28['uses']})
        man['tools'].insert(man['tools'].index(base) + 1, e)
        json.dump(man, open(mp, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print('T28 윤곽 %d점, 전장 %.2f, 팁 Ø%.2f, 최대 Ø%.2f, 게이지선 %.2f, STL 삼각형 %d' % (len(prof), prof[-1][0], 2 * prof[0][1], 2 * rmax, fl, n))


if __name__ == '__main__':
    if len(sys.argv) < 2: print(__doc__); sys.exit(2)
    main(sys.argv[1])
