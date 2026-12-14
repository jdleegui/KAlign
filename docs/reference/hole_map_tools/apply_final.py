"""최종 위치 확정: v2 + CAD 밸브열 + CAD 축선 맞춤(15px 이내) + 신뢰도 등급.
 conf A : 기계 좌표(측정 파일)와 CAD 원통 축선이 mm 단위로 일치해 확정 (또는 CAD 패턴 Z 가 기계 Z 와 일치한 밸브열)
 conf B : CAD 원통 축선(스펙 지름 일치) 중 현재 위치에서 가장 가까운 것으로 맞춤 (이동량 15px 이하)
 conf C : 차트/도면 근사 (CAD·기계 좌표로 확인 못 함)
출력 hole_positions_final.json (v2 와 같은 구조 + conf, 'pos' 에 'cad')."""
import json, math, re
V2 = json.load(open('hole_positions_v2.json', encoding='utf-8'))
V3 = json.load(open('hole_positions_v3.json', encoding='utf-8'))
CV = json.load(open('cad_valve_pos.json'))
LIM = 15.0
out = json.loads(json.dumps(V2)); rep = {}
for face, f in out['faces'].items():
    cnt = {'A': 0, 'B': 0, 'C': 0}; moved = []; rej = []
    for k, h in f['holes'].items():
        h0 = (h['x'], h['y'])
        if k in CV and ((face == 'TOP' and k.startswith('T')) or (face == 'BOTTOM' and k.startswith('BT'))):
            h['x'], h['y'] = round(CV[k][0], 1), round(CV[k][1], 1); h['pos'] = 'cad'; h['source'] = 'cad 밸브열(기계 Z 일치)'; h['conf'] = 'A'
        elif h['source'].startswith('machine'):
            h['conf'] = 'A'
        else:
            h3 = V3['faces'][face]['holes'][k]
            mv = math.hypot(h3['x'] - h['x'], h3['y'] - h['y'])
            if h3['source'].startswith('cad') and mv <= LIM:
                h['x'], h['y'] = h3['x'], h3['y']; h['pos'] = 'cad'; h['source'] = h3['source']; h['conf'] = 'B'
            else:
                h['conf'] = 'C'
                if h3['source'].startswith('cad'): rej.append((k, round(mv)))
        d = math.hypot(h['x'] - h0[0], h['y'] - h0[1])
        if d > 3: moved.append((k, round(d)))
        cnt[h['conf']] += 1
    rep[face] = {'conf': cnt, 'moved_vs_v2': sorted(moved, key=lambda t: -t[1]), 'cad_move_rejected': rej, 'C': [k for k, h in f['holes'].items() if h['conf'] == 'C']}
    print(face, cnt, '| v2 대비 3px 이상 이동', len(moved), moved[:12])
json.dump(out, open('hole_positions_final.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
json.dump(rep, open('final_report.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
