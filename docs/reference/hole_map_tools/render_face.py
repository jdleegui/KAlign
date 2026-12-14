"""면 이미지 위에 홀번호를 얹는다.
- 모델 영역만 잘라 확대(가로 폭에 맞춤)한 뒤 그 위에 표기한다. 확대 배율은 면마다 다르다.
- 표기: 홀 위치에 작은 링(마커) + 번호 라벨. 라벨은 홀 근처 8방향 후보 중 다른 라벨·마커와 겹치지 않는 곳을 고르고,
  멀어지면 가는 지시선을 그린다. 라벨 박스는 어두운 반투명 바탕 + 흰 글자(배경 파랑/주황 위에서도 읽힘).
- OP 별 색: 번호 글자 왼쪽에 작은 색 띠 (K-align 이 OK/NG 색으로 대체할 자리).
"""
import json, math, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

D = r'C:\Users\2647619\OneDrive - Hyundai Motor and Kia\바탕 화면\광명)3차원측정 공정검토\검토 리포트\22111-2S800_헤드_6면'
FILES = {'FRONT': '1_FRONT.png', 'BACK': '2_BACK.png', 'TOP': '3_TOP.png', 'BOTTOM': '4_BOTTOM.png', 'LEFT': '5_LEFT.png', 'RIGHT': '6_RIGHT.png'}
FONT = r'C:\Windows\Fonts\malgunbd.ttf'

OPCOL = {10: (255, 140, 0), 40: (66, 165, 245), 50: (102, 187, 106), 60: (171, 71, 188), 100: (255, 213, 79), 110: (38, 198, 218),
         120: (255, 112, 67), 180: (141, 110, 99), 0: (200, 200, 200)}


def model_bbox(im):
    a = np.asarray(im).astype(int)
    m = np.abs(a - a[:, 3:4, :]).sum(axis=2) > 40
    ys, xs = np.where(m)
    return xs.min(), xs.max(), ys.min(), ys.max()


def crop_box(im, holes, pad=0.05, aspect=1645 / 884):
    x0, x1, y0, y1 = model_bbox(im)
    w, h = (x1 - x0) * (1 + 2 * pad), (y1 - y0) * (1 + 2 * pad)
    cw = max(w, h * aspect); ch = cw / aspect
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    l = min(max(0, cx - cw / 2), im.width - cw); t = min(max(0, cy - ch / 2), im.height - ch)
    return l, t, cw, ch


def render(face, holes, opmap, out, out_w=2400, font_px=None):
    im = Image.open(D + '\\' + FILES[face]).convert('RGB')
    l, t, cw, ch = crop_box(im, holes)
    sc = out_w / cw
    base = im.crop((int(l), int(t), int(l + cw), int(t + ch))).resize((out_w, int(round(ch * sc))), Image.LANCZOS)
    ov = Image.new('RGBA', base.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(ov)
    pts = {k: ((v['x'] - l) * sc, (v['y'] - t) * sc, v['pos']) for k, v in holes.items()}
    # 글자 크기: 홀 밀도에 맞춰 면마다 다르게
    if font_px is None:
        nn = []
        for k, (x, y, _) in pts.items():
            nn.append(min((math.hypot(x - x2, y - y2) for k2, (x2, y2, _) in pts.items() if k2 != k), default=999))
        med = sorted(nn)[len(nn) // 2] if nn else 200
        font_px = int(max(20, min(46, med * 0.42)))
    font = ImageFont.truetype(FONT, font_px)
    ring = max(7, font_px // 3)
    placed = []     # 이미 놓은 라벨 박스
    marks = [(x, y) for x, y, _ in pts.values()]

    def box_for(text, x, y, dx, dy):
        tw = d.textlength(text, font=font); th = font_px
        pad = 4
        w, h = tw + pad * 2 + font_px * 0.45, th + pad * 2
        cx, cy = x + dx, y + dy
        return (cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2)

    def hit(b):
        for p in placed:
            if not (b[2] < p[0] or b[0] > p[2] or b[3] < p[1] or b[1] > p[3]):
                return True
        for mx, my in marks:
            if b[0] - ring < mx < b[2] + ring and b[1] - ring < my < b[3] + ring:
                return True
        return b[0] < 2 or b[1] < 2 or b[2] > base.width - 2 or b[3] > base.height - 2

    order = sorted(pts, key=lambda k: (pts[k][1], pts[k][0]))
    R = font_px * 1.5
    cand = []
    for r in (1.0, 1.55, 2.2, 3.0, 4.0):
        for ang in (-45, 45, -135, 135, 0, 180, -90, 90, -22, 22, -158, 158, -68, 68, -112, 112):
            cand.append((R * r * math.cos(math.radians(ang)), R * r * math.sin(math.radians(ang)), r))
    n_far = 0
    for k in order:
        x, y, kind = pts[k]
        chosen = None
        for dx, dy, r in cand:
            b = box_for(k, x, y, dx, dy)
            if not hit(b):
                chosen = (b, dx, dy, r); break
        if chosen is None:
            b = box_for(k, x, y, R, -R); chosen = (b, R, -R, 9)
        b, dx, dy, r = chosen
        placed.append(b)
        ops = opmap.get(k) or [0]
        col = OPCOL.get(ops[0], (200, 200, 200))
        if r > 1.0:
            d.line([(x, y), (b[0] + (b[2] - b[0]) / 2, b[1] + (b[3] - b[1]) / 2)], fill=(255, 255, 255, 235), width=max(2, font_px // 14))
            n_far += 1
        d.ellipse([x - ring, y - ring, x + ring, y + ring], outline=(255, 255, 255, 255), width=max(2, ring // 3))
        d.ellipse([x - ring + 2, y - ring + 2, x + ring - 2, y + ring - 2], outline=(0, 0, 0, 200), width=1)
        d.rounded_rectangle(b, radius=5, fill=(10, 24, 40, 218), outline=col + (255,), width=max(2, font_px // 14))
        d.text(((b[0] + b[2]) / 2, (b[1] + b[3]) / 2), k, font=font, fill=(255, 255, 255, 255), anchor='mm')
        if kind == 'tip':           # 위치가 지시선 끝점 기준(원 중심 확정 아님)이면 점선 링으로 구분
            d.ellipse([x - ring - 5, y - ring - 5, x + ring + 5, y + ring + 5], outline=(255, 90, 90, 230), width=2)
    res = Image.alpha_composite(base.convert('RGBA'), ov).convert('RGB')
    res.save(out)
    return {'face': face, 'holes': len(pts), 'font_px': font_px, 'out': res.size, 'far': n_far, 'scale': round(sc, 3)}


if __name__ == '__main__':
    pos = json.load(open('hole_positions.json', encoding='utf-8'))
    chart = json.load(open('chart_groups.json', encoding='utf-8'))
    opmap = {}
    for g in chart:
        for h in g['holes']:
            opmap.setdefault(h, sorted(set(opmap.get(h, []) + g['ops'])))
    for face in sys.argv[1:] or FILES:
        r = render(face, pos['faces'][face]['holes'], opmap, f'face_{face}.png')
        print(r)
