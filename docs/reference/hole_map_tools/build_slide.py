"""슬라이드 한 장용 면별 이미지와 배치(layout.json)를 만든다.
  - 칸 모양은 면의 윤곽 비율에 맞춘다(TOP/BOTTOM 세로형, 나머지 가로형). 이미지는 칸 크기 x 400dpi 로 렌더링.
  - 글자 크기(pt)는 면별 목표값. 홀이 빽빽한 TOP/BOTTOM 은 작고, 홀이 적은 면은 크다.
  - 같은 이미지를 슬라이드와 K-align 용 단독 PNG(face_*.png) 둘 다에 쓴다."""
import json, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from render_face import D, FILES, FONT, model_bbox

DPI = 400
SLIDE_W, SLIDE_H = 13.333, 7.5
MX, TOP_Y, BOT_Y, GAP, CAP = 0.4, 1.0, 7.05, 0.2, 0.28      # 좌우 여백, 내용 시작/끝, 칸 간격, 면 이름 줄 높이
RIGHT_W = 3.6
PT = {'TOP': 6.2, 'BOTTOM': 6.2, 'FRONT': 9.0, 'BACK': 11.0, 'LEFT': 8.5, 'RIGHT': 8.5}    # 목표 글자 크기(pt)


def cells():
    ph = BOT_Y - TOP_Y                         # 전체 높이
    pw = (SLIDE_W - 2 * MX - RIGHT_W - 2 * GAP) / 2
    out = {}
    out['TOP'] = (MX, TOP_Y, pw, ph - CAP)
    out['BOTTOM'] = (MX + pw + GAP, TOP_Y, pw, ph - CAP)
    x = SLIDE_W - MX - RIGHT_W
    asp = {}
    for f in ('FRONT', 'BACK', 'LEFT', 'RIGHT'):
        bx0, bx1, by0, by1 = model_bbox(Image.open(D + '\\' + FILES[f]).convert('RGB'))
        asp[f] = (bx1 - bx0) / (by1 - by0)
    y = TOP_Y
    for f in ('FRONT', 'BACK', 'LEFT', 'RIGHT'):
        h = RIGHT_W / asp[f]
        out[f] = (x, y, RIGHT_W, h)
        y += CAP + h + 0.12
    return out, y


def crop_for(im, w_in, h_in, pad=0.035):
    x0, x1, y0, y1 = model_bbox(im)
    aspect = w_in / h_in
    mw, mh = (x1 - x0) * (1 + 2 * pad), (y1 - y0) * (1 + 2 * pad)
    cw = max(mw, mh * aspect); ch = cw / aspect
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    l = min(max(0, cx - cw / 2), im.width - cw); t = min(max(0, cy - ch / 2), im.height - ch)
    return l, t, cw, ch


def draw_face(face, holes, cell, out_png):
    cx, cy, w_in, h_in = cell
    im = Image.open(D + '\\' + FILES[face]).convert('RGB')
    l, t, cw, ch = crop_for(im, w_in, h_in)
    W, H = int(round(w_in * DPI)), int(round(h_in * DPI))
    sc = W / cw
    base = im.crop((int(l), int(t), int(round(l + cw)), int(round(t + ch)))).resize((W, H), Image.LANCZOS)
    ov = Image.new('RGBA', base.size, (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    pts = {k: ((v['x'] - l) * sc, (v['y'] - t) * sc) for k, v in holes.items()}
    base.save(out_png.replace('slide_', 'base_'), dpi=(DPI, DPI))
    font_px = int(round(PT[face] / 72 * DPI))
    font = ImageFont.truetype(FONT, font_px)
    ring = max(6, int(font_px * 0.34))
    pad = max(3, font_px // 8)
    placed, marks = [], list(pts.values())

    def box(text, x, y, dx, dy):
        tw = d.textlength(text, font=font)
        w, h = tw + pad * 2, font_px + pad * 1.4
        return (x + dx - w / 2, y + dy - h / 2, x + dx + w / 2, y + dy + h / 2)

    def hit(b):
        for p in placed:
            if not (b[2] < p[0] or b[0] > p[2] or b[3] < p[1] or b[1] > p[3]):
                return True
        for mx, my in marks:
            if b[0] - ring < mx < b[2] + ring and b[1] - ring < my < b[3] + ring:
                return True
        return b[0] < 1 or b[1] < 1 or b[2] > W - 1 or b[3] > H - 1

    cand = []
    R = font_px * 1.15
    for r in (1.0, 1.4, 1.9, 2.5, 3.2, 4.0, 5.0):
        for ang in (-50, 50, -130, 130, 0, 180, -90, 90, -20, 20, -160, 160, -70, 70, -110, 110):
            cand.append((R * r * math.cos(math.radians(ang)), R * r * math.sin(math.radians(ang)), r))
    # 가까이 모인 홀부터(자리 잡기 어려운 것 먼저)
    nn = {k: min((math.hypot(x - x2, y - y2) for k2, (x2, y2) in pts.items() if k2 != k), default=999) for k, (x, y) in pts.items()}
    order = sorted(pts, key=lambda k: nn[k])
    far = overflow = 0
    for k in order:
        x, y = pts[k]
        pick = None
        for dx, dy, r in cand:
            b = box(k, x, y, dx, dy)
            if not hit(b):
                pick = (b, r); break
        if pick is None:
            overflow += 1
            b = box(k, x, y, R, -R); pick = (b, 9)
        b, r = pick
        placed.append(b)
        if r > 1.0:
            far += 1
            d.line([(x, y), ((b[0] + b[2]) / 2, (b[1] + b[3]) / 2)], fill=(255, 255, 255, 230), width=max(2, font_px // 16))
    conf = {k: v.get('conf', 'A') for k, v in holes.items()}
    for k in pts:
        x, y = pts[k]
        c = conf[k]
        # A: 흰 원(좌표 확정)  B: 흰 원 + 가운데 점(CAD 원통 축선)  C: 주황 점선 원(차트·도면 근사)
        if c == 'C':
            col = (255, 176, 64, 255)
            for a in range(0, 360, 45):
                d.arc([x - ring, y - ring, x + ring, y + ring], a, a + 26, fill=col, width=max(2, ring // 3))
        else:
            d.ellipse([x - ring, y - ring, x + ring, y + ring], outline=(255, 255, 255, 255), width=max(2, ring // 3))
            d.ellipse([x - ring + 2, y - ring + 2, x + ring - 2, y + ring - 2], outline=(0, 0, 0, 170), width=1)
            if c == 'B':
                r2 = max(2, ring // 5)
                d.ellipse([x - r2, y - r2, x + r2, y + r2], fill=(255, 255, 255, 255))
    for k, b in zip(order, placed):
        d.rounded_rectangle(b, radius=max(3, pad), fill=(8, 22, 38, 225), outline=(255, 255, 255, 235), width=max(1, font_px // 20))
        d.text(((b[0] + b[2]) / 2, (b[1] + b[3]) / 2), k, font=font, fill=(255, 255, 255, 255), anchor='mm')
    Image.alpha_composite(base.convert('RGBA'), ov).convert('RGB').save(out_png, dpi=(DPI, DPI))
    return {'pts': {k: [round(x, 1), round(y, 1)] for k, (x, y) in pts.items()}, 'face': face, 'n': len(pts), 'pt': PT[face], 'px': (W, H), 'far': far, 'overflow': overflow,
            'crop': [round(l, 2), round(t, 2), round(cw, 2), round(ch, 2)], 'scale': round(float(sc), 4)}


if __name__ == '__main__':
    cs, ybot = cells()
    print('right column bottom = %.2f in (limit %.2f)' % (ybot - 0.12, BOT_Y))
    pos = json.load(open('hole_positions.json', encoding='utf-8'))
    layout = {}
    for face, cell in cs.items():
        r = draw_face(face, pos['faces'][face]['holes'], cell, f'slide_{face}.png')
        layout[face] = {'x': round(cell[0], 3), 'y': round(cell[1], 3), 'w': round(cell[2], 3), 'h': round(cell[3], 3), 'img': f'slide_{face}.png', **{k: r[k] for k in ('n', 'pt', 'far', 'overflow')}}
        print(r)
    json.dump(layout, open('layout.json', 'w', encoding='utf-8'), indent=1)
