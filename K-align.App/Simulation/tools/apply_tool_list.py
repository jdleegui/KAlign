"""툴 리스트(xlsx)의 LENGTH 를 기준으로 tools_data.json 의 3D 공구 길이를 맞춘다.

  python apply_tool_list.py <툴 리스트.xlsx>      -> src/data/tools_data.json 갱신, tools/tool_list_report.json 에 변경 내역

리스트 한 칸 = 공구번호, 공구명, DIA, LENGTH. OP40·OP50·OP60 세 블록이 가로로 놓여 있다(B~E, G~J, L~O 열, 4행부터).
LENGTH 는 홀더 게이지선에서 팁까지의 길이(NC 의 TL 과 같은 기준)로 본다.

3D 길이 맞추기: 이미 NC TL 에 맞춰 둔 공구는 tools_data 의 note 에 "(s a~b, rR)" 로 늘리거나 줄인 일정 반지름 구간이 적혀 있다.
그 구간을 리스트 LENGTH - 현재 게이지선 만큼 늘리거나 줄이고, 구간 뒤의 윤곽(홀더·섀프트)은 같은 만큼 옮긴다.
구간이 없는 공구는 임의로 자르지 않는다: 길이 값(gauge_list_mm)만 기록하고 sim_ready 를 '확인 필요' 로 둔다.
"""
import json, os, re, sys
import openpyxl

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, '..', 'src', 'data', 'tools_data.json')
BLOCKS = {'OP40': 1, 'OP50': 6, 'OP60': 11}


def read_list(path):
    ws = openpyxl.load_workbook(path, data_only=True).worksheets[0]
    rows = list(ws.iter_rows(values_only=True))
    out = {}
    for op, c0 in BLOCKS.items():
        out[op] = {}
        for r in rows[3:]:
            no = r[c0] if len(r) > c0 else None
            if no is None or not str(no).strip().startswith('T'):
                continue
            out[op][str(no).strip()] = {'name': r[c0 + 1], 'dia': r[c0 + 2], 'len': r[c0 + 3]}
    return out


def num(x):
    try:
        return float(x)
    except (TypeError, ValueError):
        return None


def flange_end(pr):
    """홀더 플랜지(r>=30.5)가 끝나고 반지름이 4 mm 이상 한 번에 줄어드는 z. 이 위치가 게이지선이다."""
    best = None
    for i in range(len(pr) - 1):
        z0, r0 = pr[i]; z1, r1 = pr[i + 1]
        if r0 >= 30.5 and r1 <= r0 - 4 and (z1 - z0) < 0.2:
            best = z0
    return best


def stretch(profile, a, b, delta):
    """z 가 [a, b] 인 구간을 delta 만큼 늘리고(양수) 그 뒤 점은 전부 delta 만큼 민다."""
    out = []
    for z, r in profile:
        if z <= a + 1e-6:
            out.append((z, r))
        elif z >= b - 1e-6:
            out.append((round(z + delta, 3), r))
        else:   # 구간 안 점은 비율로 늘린다
            out.append((round(a + (z - a) * (b - a + delta) / (b - a), 3), r))
    return out


def main(xlsx):
    tools = json.load(open(DATA, encoding='utf-8'))
    L = read_list(xlsx)
    rep = {'changed': [], 'flagged': [], 'ok': [], 'list_only': [], 'program_only': []}
    for op, items in L.items():
        d = tools['tools'].get(op, {})
        for k, v in items.items():
            lst = num(v['len'])
            t = d.get(k)
            if t is None:
                # 리스트에만 있는 공구: NC 가 쓰는 공구(예: OP60 T28)면 3D 모델이 없어도 목록에는 나오게 항목을 만든다(3D 는 막대로 표시).
                rep['list_only'].append({'op': op, 'tool': k, 'name': v['name'], 'dia': v['dia'], 'len': lst})
                d[k] = {'tool_code': 'T2000%s%s' % (op[2:], k[1:]), 'tool_type': str(v['name']).upper(), 'nc_dia_label': 'D%g' % num(v['dia']) if num(v['dia']) is not None else str(v['dia']),
                        'nc_tl_mm': str(lst), 'gauge_drawing_mm': str(lst), 'tip_offset_mm': 0.0, 'length_3d_mm': None, 'max_dia_3d_mm': None, 'tip_dia_3d_mm': None,
                        'drawing_tool_no': k, 'status': '툴 리스트에만 있음', 'sim_ready': '확인 필요',
                        'note': '툴 리스트에만 있는 공구(공구 3D 폴더에 STL 없음). 3D 는 막대로 표시한다. 이름·지름·길이는 툴 리스트 값.',
                        'list_name': v['name'], 'list_dia': v['dia'], 'list_len_mm': lst, 'uses': [], 'profile': None}
                continue
            t['list_name'], t['list_dia'], t['list_len_mm'] = v['name'], v['dia'], lst
            nc = num(t.get('nc_tl_mm'))
            off = num(t.get('tip_offset_mm')) or 0.0
            gauge = (nc or 0) + off          # 현재 3D 의 게이지선 z
            if lst is None or nc is None:
                rep['flagged'].append({'op': op, 'tool': k, 'why': 'NC TL 또는 리스트 길이가 없음', 'list': lst, 'nc': nc})
                continue
            delta = lst - gauge
            if abs(delta) < 0.05:
                t['nc_tl_mm'] = str(lst).rstrip('0').rstrip('.') if lst != int(lst) else str(int(lst))
                rep['ok'].append({'op': op, 'tool': k, 'len': lst})
                continue
            m = re.search(r'\(s ([\d.]+)~([\d.]+), r([\d.]+)\)', t.get('note') or '')
            if t.get('profile') and m and (t.get('status') or '').startswith('NC TL'):
                a, b = float(m.group(1)), float(m.group(2))
                if b - a + delta < 1.0:
                    rep['flagged'].append({'op': op, 'tool': k, 'why': '줄일 구간(%.1f mm)이 변화량(%.1f mm)보다 짧음' % (b - a, delta), 'list': lst, 'nc': nc})
                    continue
                old = t['profile']
                t['profile'] = [list(p) for p in stretch([tuple(p) for p in old], a, b, delta)]
                t['length_3d_mm'] = str(round(float(t['length_3d_mm']) + delta, 2))
                t['nc_tl_mm_before_list'] = t['nc_tl_mm']
                t['nc_tl_mm'] = str(lst).rstrip('0').rstrip('.') if lst != int(lst) else str(int(lst))
                t['gauge_drawing_mm'] = str(lst)
                t['status'] = '툴 리스트 LENGTH 로 조정'
                t['note'] = ('툴 리스트 LENGTH %g 기준 조정: %s %.2f mm (s %.1f~%.1f, r%s) | 이전 NC TL %s' % (lst, '늘림' if delta > 0 else '줄임', abs(delta), a, b, m.group(3), nc)) + ' | ' + (t.get('note') or '')
                rep['changed'].append({'op': op, 'tool': k, 'from': gauge, 'to': lst, 'delta': round(delta, 3), 'section': [a, b]})
            elif flange_end(t.get('profile') or []) is not None and abs(flange_end(t['profile']) - lst) < 0.1:
                # 도면 기준으로 만든 3D 라 홀더 플랜지 끝(= 게이지선)이 이미 리스트 LENGTH 와 같다: 3D 는 맞고 NC TL 이 다른 것이다
                t['nc_tl_mm_before_list'] = t['nc_tl_mm']
                t['nc_tl_mm'] = str(lst).rstrip('0').rstrip('.') if lst != int(lst) else str(int(lst))
                t['tip_offset_mm'] = 0.0
                t['gauge_drawing_mm'] = str(lst)
                t['status'] = '툴 리스트 LENGTH 와 3D 가 같음(NC TL 이 다름)'
                t['note'] = ('툴 리스트 LENGTH %g = 3D 홀더 플랜지 끝 z %.2f. 3D 는 그대로 두고 표시 길이만 리스트 값으로 바꿈. 이전 NC TL %s 는 리스트와 %+.2f mm 다름. ' % (lst, flange_end(t['profile']), nc, nc - lst)) + (t.get('note') or '')
                rep['changed'].append({'op': op, 'tool': k, 'from': gauge, 'to': lst, 'delta': round(delta, 3), 'section': None, 'ncOnly': True})
            else:
                t['status'] = '툴 리스트와 길이 다름'
                t['sim_ready'] = '확인 필요'
                t['note'] = ('툴 리스트 LENGTH %g 와 3D 게이지 길이 %g 가 다름(%+.2f mm). 늘리거나 줄일 일정 반지름 구간이 없어 3D 는 그대로 둠. ' % (lst, gauge, delta)) + (t.get('note') or '')
                rep['flagged'].append({'op': op, 'tool': k, 'why': '조정 구간 없음', 'list': lst, 'gauge3d': gauge, 'delta': round(delta, 3)})
        for k in d:
            if k not in items:
                rep['program_only'].append({'op': op, 'tool': k, 'type': d[k].get('tool_type'), 'nc_tl': d[k].get('nc_tl_mm')})
    json.dump(tools, open(DATA, 'w', encoding='utf-8'), ensure_ascii=False, separators=(',', ':'))
    json.dump(rep, open(os.path.join(HERE, 'tool_list_report.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print('변경', len(rep['changed']), '| 확인 필요(구간 없음)', len(rep['flagged']), '| 일치', len(rep['ok']), '| 리스트에만 있음', len(rep['list_only']), '| 프로그램에만 있음', len(rep['program_only']))
    for r in rep['changed']: print('  변경', r['op'], r['tool'], '%.2f → %.2f (%+.2f)' % (r['from'], r['to'], r['delta']))
    for r in rep['flagged']: print('  확인', r['op'], r['tool'], r['why'], r.get('delta', ''))
    for r in rep['list_only']: print('  리스트에만', r['op'], r['tool'], r['name'], r['dia'], r['len'])
    for r in rep['program_only']: print('  프로그램에만', r['op'], r['tool'], r['type'], r['nc_tl'])


if __name__ == '__main__':
    if len(sys.argv) < 2:
        print(__doc__); sys.exit(2)
    main(sys.argv[1])
