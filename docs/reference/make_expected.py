"""참조 엔진(hdia_core.py)으로 기대값 파일(expected.txt)을 만든다. K-align.Tests 가 이 값과 대조한다."""
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import run_sample as r
from hdia_core import Engine

T = r"C:\Users\2647619\source\repos\K-align\TestData"
cfg = r.load_cfg(os.path.join(T, "Config.test.ini"))
lines = []


def fmt(a):
    return ",".join("nan" if x != x else f"{x:.4f}" for x in a)


def run(label, nc, coord):
    e = Engine(cfg, holechart_xml=os.path.join(T, "HoleChart.xml"), log=lambda *_: None)
    e.load_cmm(os.path.join(T, "OP40_4_measure.txt"))
    e.load_translation(coord, nc, "40")
    e.apply_axis_config()
    rows = e.map_features()
    cnt = {}
    for _, _, s in rows:
        k = s.split()[0]
        cnt[k] = cnt.get(k, 0) + 1
    lines.append(f"[{label}]")
    lines.append(f"ops={len(e.ops)} features={sum(len(g.features) for g in e.ops.values())} angles={len(e.angles)}")
    lines.append(f"map_ok={cnt.get('매핑', 0)} map_name_miss={cnt.get('이름', 0)}")
    e.compute_angle()
    lines.append("angle_T=" + ";".join(f"{k}:" + fmt(a.t) for k, a in e.angles.items()))
    lines.append(f"after_angle total={e.total} ng={e.ng} err={e.err}")
    e.mark_feature_targets()
    e.compute_operation()
    lines.append("op_T=" + ";".join(f"{k}:" + fmt(g.t) for k, g in e.ops.items() if any(x == x for x in g.t)))
    lines.append(f"after_operation total={e.total} ng={e.ng} err={e.err}")
    e.mark_feature_targets()
    e.compute_feature()
    lines.append(f"after_feature total={e.total} ng={e.ng} err={e.err}")
    lines.append(f"mod_coord_lines={len(e.mod_coord_idx)} mod_feat_lines={len(e.mod_feat_idx)}")
    for i in e.mod_feat_idx:
        lines.append("FEAT_LINE=" + e.mod_feat[i].strip())
    for i in e.mod_coord_idx:
        lines.append("COORD_LINE=" + e.mod_coord[i].strip())


run("before", os.path.join(T, "O7013_before.NC"), os.path.join(T, "O7513_synthetic_before.NC"))
open(os.path.join(T, "expected.txt"), "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
print("\n".join(lines))
