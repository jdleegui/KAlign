"""샘플 데이터로 hdia_core.Engine 규칙을 검증한다.
좌표계 파일(O7513)은 사용자 폴더에 없으므로, 개별 형상 파일(O7013)의 공정 헤더에서 같은 형식의 가상 파일을 만들어 쓴다.
"""
import os, re, sys, configparser
sys.path.insert(0, os.path.dirname(__file__))
from hdia_core import Engine, load_cmm, read_lines

BASE = r"D:\★★★26년 바탕화면\관리자동화\3차원DATA보정\HD솔루션\260324_프로그램"
CMM = os.path.join(BASE, "측정화일", "OP40_4호기_2.06_1.txt")
NC_BEFORE = os.path.join(BASE, "NC화일", "O7013_20260701_(ZERO)변경전.NC")
NC_AFTER = os.path.join(BASE, "NC화일", "O7013_20260823_(ZERO)변경후.NC")
CFG = r"C:\Users\2647619\hdia_work\inno_out\app\Config.ini"
OUT = r"C:\Users\2647619\hdia_work\spec\reference\out"
os.makedirs(OUT, exist_ok=True)


def load_cfg(path):
    raw = open(path, "rb").read()
    if raw[:2] in (b"\xff\xfe", b"\xfe\xff"):
        t = raw.decode("utf-16")
    else:
        t = raw.decode("utf-8-sig")
    cp = configparser.RawConfigParser(strict=False, interpolation=None, comment_prefixes=("#",))
    cp.optionxform = str
    cp.read_string(t)
    return {s: {k: v.strip() for k, v in cp.items(s)} for s in cp.sections()}


def make_synthetic_coord(feature_file, out_path):
    """O7013 공정 헤더(N11xx (T.., D, L, HOLE.., B..))에서 O7513 형식 파일을 합성한다 (가상)."""
    lines = read_lines(feature_file)
    hdr = [l for l in lines if re.match(r"^N\d+\s*\(\s*T", l.strip())]
    angles = []
    for h in hdr:
        a = re.search(r",\s*([AB]\d+)\)", h)
        if a and a.group(1) not in angles:
            angles.append(a.group(1))
    out = ["%", ""]
    for i, a in enumerate(angles):
        n = 1001 + i
        out.append(f"N{n} (1ST, ANGLE OFFSET, {a})")
        out.append(f"G541 W{n}.0 E0.9 V711.0 S3.0 X0.0 Y0.0 Z0.0")
    out.append("")
    for h in hdr:
        n = re.match(r"^(N\d+)", h.strip()).group(1)
        out.append(h.rstrip())
        out.append(f"G541 W{n[1:]}.0 E0.9 V711.0 S3.0 X0.0 Y0.0 Z0.0")
    out += ["", "%"]
    with open(out_path, "w", encoding="utf-8", newline="") as fp:
        fp.write("\n".join(out))
    return angles


def main():
    cfg = load_cfg(CFG)
    eng = Engine(cfg, holechart_xml=r"C:\Users\2647619\hdia_work\inno_out\app\HoleChart.xml")
    eng.load_cmm(CMM)
    types = {}
    for f in eng.cmm.values():
        types[f.type] = types.get(f.type, 0) + 1
    print("CMM 형상 유형별:", types)

    coord = os.path.join(OUT, "O7513_synthetic.NC")
    angles = make_synthetic_coord(NC_BEFORE, coord)
    print("가상 좌표계 파일 각도:", angles)

    for label, nc in (("변경전", NC_BEFORE), ("변경후", NC_AFTER)):
        eng = Engine(cfg, holechart_xml=r"C:\Users\2647619\hdia_work\inno_out\app\HoleChart.xml", log=lambda *_: None)
        eng.load_cmm(CMM)
        coord_i = os.path.join(OUT, f"coord_{label}.NC")
        make_synthetic_coord(nc, coord_i)
        eng.load_translation(coord_i, nc, "40")
        print(f"\n===== O7013 {label}: 공정 그룹 {len(eng.ops)}, 형상 {sum(len(g.features) for g in eng.ops.values())}, "
              f"각도 그룹 {list(eng.angles)} Fanuc={eng.is_fanuc}")
        miss = [k for k in eng.ops if k not in cfg.get("40", {})]
        print("Config [40]에 축 설정이 없는 공정:", miss)
        # 누락 공정은 기본 매핑 Z,Y,X 로 대체(검증용)
        for k in miss:
            cfg["40"][k] = "Z,Y,X,False,False,False"
        eng.apply_axis_config()
        rows = eng.map_features()
        c = {}
        for _, _, r in rows:
            c[r.split()[0]] = c.get(r.split()[0], 0) + 1
        print("매핑 결과 집계:", c)
        eng.compute_angle()
        print("각도 보정값:", {k: [round(x, 4) for x in a.t] for k, a in eng.angles.items()})
        print("집계(각도 후): total=%d NG=%d ERR=%d" % (eng.total, eng.ng, eng.err))
        eng.mark_feature_targets()
        eng.compute_operation()
        print("집계(공정 후): total=%d NG=%d ERR=%d" % (eng.total, eng.ng, eng.err))
        print("공정 보정값(일부):", {k: [round(x, 4) if x == x else None for x in g.t] for k, g in list(eng.ops.items())[:6]})
        eng.mark_feature_targets()
        eng.compute_feature()
        print("집계(개별 후): total=%d NG=%d ERR=%d" % (eng.total, eng.ng, eng.err))
        paths = eng.save_nc(os.path.join(OUT, label))
        print("저장:", [os.path.basename(p) for p in paths], "변경 줄:", len(eng.mod_coord_idx), len(eng.mod_feat_idx))
        if label == "변경전":
            ng = [(g.key, f.id, r.param, r.corrected_dev, r.corrected_result)
                  for g in eng.ops.values() for f in g.features for r in f.results if not r.ok]
            print("NG 항목 예:", ng[:6])


if __name__ == "__main__":
    main()
