"""K-align 용 데이터 패키지: 면별 번호 없는 베이스 PNG + 홀 좌표 JSON(+ OP 매핑) + README."""
import json, os, re, shutil, datetime
SRC = r'C:\Users\2647619\creo_work\holes'
DEST = r'C:\Users\2647619\OneDrive - Hyundai Motor and Kia\바탕 화면\광명)3차원측정 공정검토\검토 리포트\22111-2S800_홀번호지도'
os.makedirs(DEST, exist_ok=True)
pos = json.load(open(os.path.join(SRC, 'hole_positions.json'), encoding='utf-8'))
chart = json.load(open(os.path.join(SRC, 'chart_groups.json'), encoding='utf-8'))
layout = json.load(open(os.path.join(SRC, 'layout.json'), encoding='utf-8'))
cov = json.load(open(os.path.join(SRC, 'coverage.json'), encoding='utf-8'))
ops, name, spec = {}, {}, {}
for g in chart:
    for h in g['holes']:
        ops.setdefault(h, set()).update(g['ops']); name.setdefault(h, g['name']); spec.setdefault(h, g['spec'])
# slide_*.png 의 좌표계(번호 없는 base_*.png 와 같은 크기) 로 홀 좌표를 낸다. build_slide 의 pts 를 다시 계산하지 않고 layout 의 crop 으로 변환한다.
import importlib.util
sp = importlib.util.spec_from_file_location('bs', os.path.join(SRC, 'build_slide.py'))
out = {'generated': datetime.datetime.now().strftime('%Y-%m-%d %H:%M'), 'dpi': 400, 'faces': {}}
import sys; sys.path.insert(0, SRC); os.chdir(SRC)
import build_slide as B
cells, _ = B.cells()
from PIL import Image
for face, f in pos['faces'].items():
    im = Image.open(os.path.join(B.D, B.FILES[face])).convert('RGB')
    l, t, cw, ch = B.crop_for(im, cells[face][2], cells[face][3])
    W = int(round(cells[face][2] * B.DPI)); sc = W / cw
    holes = {}
    for k, v in f['holes'].items():
        holes[k] = {'x': round((v['x'] - l) * sc, 1), 'y': round((v['y'] - t) * sc, 1), 'position': v['pos'], 'confidence': v.get('conf', 'C'), 'source': v.get('source', ''),
                    'ops': sorted(ops.get(k, [])), 'name': name.get(k, ''), 'spec': spec.get(k, '')}
    shutil.copyfile(os.path.join(SRC, f'base_{face}.png'), os.path.join(DEST, f'{face}_base.png'))
    shutil.copyfile(os.path.join(SRC, f'slide_{face}.png'), os.path.join(DEST, f'{face}_numbered.png'))
    w, h = Image.open(os.path.join(SRC, f'base_{face}.png')).size
    out['faces'][face] = {'image': f'{face}_base.png', 'size': [w, h], 'alignment_max_error_px_in_3d_image': f.get('max_px'),
                          'chart_holes_without_position': cov[face]['missing'], 'holes_not_in_chart': cov[face]['not_in_chart'], 'holes': holes}
json.dump(out, open(os.path.join(DEST, 'hole_map.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print('files', sorted(os.listdir(DEST)))
for face, f in out['faces'].items():
    print(face, len(f['holes']), 'holes', f['size'])
