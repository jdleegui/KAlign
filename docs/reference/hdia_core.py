"""HDIA v0.0.0.21 핵심 엔진 참조 구현 (검증용 Python 포트)

원본: 설치 파일 안 HDIA.exe 를 디컴파일해 읽은 코드(clsCMMData, clsNCData, clsCommon, NCUpdater)를
같은 규칙으로 옮겼다. UI/서버 전송은 포함하지 않는다.
목적: (1) 재구현 설계서의 규칙이 실제 측정/NC 파일에서 동작하는지 확인
      (2) 다른 공정용 프로그램을 만들 때 단위 시험의 기준(oracle)으로 사용
주의: 원본 실행 결과와 대조한 것이 아니라 코드 규칙을 옮긴 것이다. 숫자 반올림은 float32 + Python round 로 근사했다.
"""
from __future__ import annotations

import math
import re
from dataclasses import dataclass, field
from typing import Dict, List, Optional

import numpy as np

f32 = np.float32
NAN = float("nan")


def valid(v) -> bool:  # clsCommon.IsValidValue
    return not (v is None or math.isnan(v) or math.isinf(v))


# ----------------------------------------------------------------- 공통 유틸 (clsCommon)
def detect_encoding(path: str) -> str:
    b = open(path, "rb").read()
    if b[:3] == b"\xef\xbb\xbf":
        return "utf-8-sig"
    if all(x < 128 for x in b):
        return "ascii"
    try:
        b.decode("utf-8")
        return "utf-8"
    except UnicodeDecodeError:
        return "cp949"  # .NET: euc-kr


def read_lines(path: str) -> List[str]:
    enc = detect_encoding(path)
    with open(path, "r", encoding=enc, newline=None) as fp:
        return fp.read().split("\n") if False else fp.read().splitlines()


TAP_TABLE = {
    "M3*0.5": 2.5, "M4*0.7": 3.3, "M5*0.8": 4.2, "M6*1.0": 5.0, "M8*1.25": 6.8,
    "M10*1.5": 8.5, "M12*1.75": 10.2, "M16*2.0": 14.0, "M20*2.5": 17.5,
    "PT1/16*0.907": 6.0, "PT1/8*0.907": 8.6, "PT1/4*1.33": 11.8, "PT1/4*1.337": 11.8,
    "PT3/8*1.33": 14.2, "PT3/8*1.337": 14.2, "PT1/2*1.81": 18.6, "PT1/2*1.814": 18.6,
    "PT3/4*1.81": 24.0, "PT3/4*1.814": 24.0, "PT1*2.30": 30.0, "PT1*2.309": 30.0,
}


def tap_to_drill(info: str) -> float:
    if not info or not info.strip():
        return -1.0
    k = info.strip().replace("×", "*").replace("X", "*").replace("x", "*").replace(" ", "")
    return TAP_TABLE.get(k, -1.0)


def parse_diameters(nc_dia: str, sep: str = "/") -> List[float]:
    out: List[float] = []
    if not nc_dia or not nc_dia.strip():
        return out
    if "PT" in nc_dia.upper():
        d = tap_to_drill(nc_dia)
        if d > 0:
            out.append(d)
        return out
    for t in [x for x in nc_dia.split(sep) if x != ""]:
        if t.startswith("M"):
            d = tap_to_drill(t)
            if d > 0:
                out.append(d)
        else:
            s = "".join(c for c in t.split(" ")[0] if c.isdigit() or c in ".-")
            try:
                out.append(float(s))
            except ValueError:
                pass
    return out


def _trunc3(v) -> float:
    return math.trunc(float(f32(v) * f32(1000))) / 1000.0


def equal_diameter(src: str, target: float) -> bool:
    lst = parse_diameters(src)
    if not lst or math.isnan(target):
        return False
    return any(_trunc3(x) == _trunc3(target) for x in lst)


def format_value(v: float) -> str:
    """val.ToString("0.###") + 정수면 ".0" 붙임 (.NET은 0.5를 올림(AwayFromZero))"""
    from decimal import Decimal, ROUND_HALF_UP
    d = Decimal(repr(float(v))).quantize(Decimal("0.001"), rounding=ROUND_HALF_UP)
    s = format(d, "f").rstrip("0").rstrip(".")
    if s in ("", "-"):
        s = "0"
    if s == "-0":
        s = "0"
    if "." not in s:
        s += ".0"
    return s


def best_translation(items: List["RefInfo"]) -> float:
    if not items:
        return 0.0
    s = f32(0)
    for it in items:
        s = f32(s + f32(it.m.nominal) - f32(it.m.measured))
    return float(f32(round(float(f32(s / f32(len(items)))), 3)))


# ----------------------------------------------------------------- 측정(CMM) 모델/파서
@dataclass
class Measurement:
    name: str = ""
    measured: float = 0.0
    nominal: float = 0.0
    upper: float = 0.0
    lower: float = 0.0
    deviation: float = 0.0
    result: str = ""


@dataclass
class CmmFeature:
    type: str = "Hole"  # Hole / Plane / Point / Cylinder
    id: str = ""
    tools: Optional[str] = None
    desc: str = ""
    meas: List[Measurement] = field(default_factory=list)

    def diameter(self) -> float:
        for m in self.meas:
            if m.name.upper() == "D":
                return m.nominal
        return NAN


FIXED_COLS = [(10, 10), (20, 13), (35, 10), (51, 10), (65, 10), (75, 13), (88, -1)]


def fixed_width(line: str):
    out = []
    for st, ln in FIXED_COLS:
        if not line or len(line) <= st:
            out.append("")
        elif ln < 0 or len(line) < st + ln:
            out.append(line[st:].strip())
        else:
            out.append(line[st:st + ln].strip())
    return out


def feature_type_from(tok: str) -> str:
    if "원통" in tok:
        return "Cylinder"
    if "점" in tok:
        return "Point"
    if "평면" in tok:
        return "Plane"
    return "Hole"


def load_cmm(path: str, key: str = "<▶", log=print) -> Dict[int, CmmFeature]:
    feats: Dict[int, CmmFeature] = {}
    flag, num, last_plane = False, -1, ""
    for raw in read_lines(path):
        tok = raw.split()
        is_int = False
        if tok:
            try:
                int(tok[0])
                is_int = True
            except ValueError:
                pass
        if is_int:
            n = int(tok[0])
            m = re.search(re.escape(key) + "(.*?)>", raw)
            if m:
                f = CmmFeature()
                f.type = feature_type_from(tok[1])  # 원본: array[1] (토큰이 1개면 예외 → 로드 중단)
                parts = [t.strip() for t in m.group(1).strip().replace("<▶", "").replace(">", "").split(",")]
                if parts:
                    f.id = parts[0]
                if len(parts) > 1:
                    f.tools = parts[1]
                if len(parts) > 2:
                    f.desc = parts[2]
                if f.type != "Cylinder" and (f.type != "Point" or not last_plane or f.id != last_plane):
                    feats[n] = f
                    last_plane = f.id if f.type == "Plane" else ""
                    num = n
                    flag = True
        else:
            if not flag:
                continue
            if not tok:
                flag, num = False, -1
            elif num > 0 and feats.get(num) is not None:
                c = fixed_width(raw)
                ms = Measurement(name=c[0])

                def num_(s, cur):
                    try:
                        return float(s)
                    except ValueError:
                        return cur

                ms.measured = num_(c[1], 0.0)
                ms.nominal = num_(c[2], 0.0)
                ms.upper = num_(c[3], 0.0)
                ms.lower = num_(c[4], 0.0)
                ms.deviation = num_(c[5], 0.0)
                ms.result = c[6]
                feats[num].meas.append(ms)
    log(f"측정 파일 로드: 형상 {len(feats)}개")
    return feats


def find_cmm(feats: Dict[int, CmmFeature], fid: str) -> List[CmmFeature]:
    rx = re.compile("^" + re.escape(fid) + r"($|_.*$)")
    return [f for f in feats.values() if rx.match(f.id)]


# ----------------------------------------------------------------- NC 모델
@dataclass
class RefInfo:
    feature_id: str
    m: Measurement
    is_error: bool = False


@dataclass
class NcFeature:
    id: str = ""
    error_threshold: float = 100.0
    is_feature_correction: bool = False
    is_save: bool = True
    refs: List[CmmFeature] = field(default_factory=list)
    results: List["Corrected"] = field(default_factory=list)
    tx: List[float] = field(default_factory=list)
    ty: List[float] = field(default_factory=list)
    tz: List[float] = field(default_factory=list)
    avr: List[float] = field(default_factory=lambda: [NAN, NAN, NAN])
    err_list: List[RefInfo] = field(default_factory=list)

    def clear(self):
        self.results.clear()
        self.tx.clear(); self.ty.clear(); self.tz.clear()
        self.avr = [NAN, NAN, NAN]
        self.err_list.clear()


@dataclass
class OpGroup:
    key: str = ""
    machining: str = ""
    diameter: str = ""
    angle_a: str = ""
    angle_b: str = ""
    cutting_no: str = ""
    error_threshold: float = 100.0
    t: List[float] = field(default_factory=lambda: [NAN, NAN, NAN])
    axis: List[str] = field(default_factory=lambda: ["", "", ""])
    invert: List[bool] = field(default_factory=lambda: [False, False, False])
    is_save: bool = True
    features: List[NcFeature] = field(default_factory=list)
    err_list: List[RefInfo] = field(default_factory=list)

    @property
    def angle_key(self) -> str:
        return self.angle_a if self.angle_a else self.angle_b  # MakeResultData/계산 단계 (A 우선)

    def clear(self):
        self.t = [NAN, NAN, NAN]
        self.err_list.clear()


@dataclass
class OpItem:
    name: str
    calc_in_angle: bool = True
    calc_in_operation: bool = True


@dataclass
class AngleGroup:
    ops: List[OpItem] = field(default_factory=list)
    t: List[float] = field(default_factory=lambda: [NAN, NAN, NAN])
    error_threshold: float = 100.0
    block: str = ""
    err_list: List[RefInfo] = field(default_factory=list)

    def clear(self):
        self.t = [NAN, NAN, NAN]

    def is_calc_in_operation(self, op: str) -> bool:
        for o in self.ops:
            if o.name == op:
                return o.calc_in_operation
        return False


@dataclass
class Corrected:
    feature_id: str
    param: str
    measured: float
    nominal: float
    upper: float
    lower: float
    deviation: float
    cmm_result: str
    t_angle: float
    t_1st: float
    t_2nd: float
    corrected: float
    corrected_dev: float
    corrected_result: float
    ok: bool
    err_angle: bool
    err_coord: bool
    err_feature: bool


AXIS_INDEX = {"X": 0, "Y": 1, "Z": 2}


# ----------------------------------------------------------------- 엔진
class Engine:
    def __init__(self, cfg: Dict[str, Dict[str, str]], holechart_xml: Optional[str] = None, log=print):
        self.cfg = cfg
        self.log = log
        self.holechart_xml = holechart_xml
        self.cmm: Dict[int, CmmFeature] = {}
        self.ops: Dict[str, OpGroup] = {}
        self.angles: Dict[str, AngleGroup] = {}
        self.holechart: Dict[str, list] = {}
        self.is_fanuc = True
        self.line_number = "40"
        self.coord_lines: List[str] = []
        self.feat_lines: List[str] = []
        self.coord_path = self.feat_path = ""
        self.mod_coord: List[str] = []
        self.mod_feat: List[str] = []
        self.mod_coord_idx: List[int] = []
        self.mod_feat_idx: List[int] = []
        self.total = self.ng = self.err = 0
        self.ng_groups: List[str] = []
        self.step = 0

    # ---- 설정 헬퍼
    def opt(self, sec, key, default=None):
        return self.cfg.get(sec, {}).get(key, default)

    def rate(self) -> float:
        v = self.opt("Output", "Rate")
        return float(v) / 100.0 if v is not None else 1.0

    # ---- 1. 로드
    def load_cmm(self, path):
        self.cmm = load_cmm(path, log=self.log)

    def load_translation(self, coord_path, feat_path, line_number="40"):
        self.ops.clear(); self.angles.clear(); self.holechart.clear()
        self.step = 0
        self.line_number = line_number
        self.coord_path, self.feat_path = coord_path, feat_path
        self.coord_lines = read_lines(coord_path)
        self.feat_lines = read_lines(feat_path)
        self.is_fanuc = self._is_fanuc(self.feat_lines)
        self._create_operation_groups()
        self._create_angle_groups()
        if self.holechart_xml:
            self._load_holechart()
        self.log("보정 파일 로드 완료: 공정 그룹 %d, 각도 그룹 %d" % (len(self.ops), len(self.angles)))

    @staticmethod
    def _is_fanuc(lines):
        for ln in lines:
            s = ln.lstrip()
            if re.match(r"^N\d+", s):
                return True
            if re.match(r"^PH\d+:", s):
                return False
        return True

    def _add_group_info(self, line, g: OpGroup):
        if not line:
            return
        a, b = line.find("("), line.rfind(")")
        if a < 0 or b <= a:
            return
        arr = line[a + 1:b].replace('"', "").split(",")
        t0 = arr[0].strip()
        if not t0:
            return
        w = t0.split(" ")
        g.cutting_no = w[0]
        for x in w[1:]:
            g.machining = (g.machining + " " if g.machining else "") + x
        if len(arr) >= 2:
            g.diameter = arr[1].strip()
        last = arr[-1].strip()
        if len(last) >= 2:
            if last[0] == "A":
                g.angle_a = last[1:]
            elif last[0] == "B":
                g.angle_b = last[1:]

    def _create_operation_groups(self):
        fan = self.is_fanuc
        cur = None
        fkey = self.opt("Output", "Fanuc_FeatureCoordinateName", "G441")
        skey = self.opt("Output", "Siemens_FeatureCoordinateName", "P_G441")
        gkey = self.opt("Output", "Siemens_GroupCoordinateName", "P_G541")
        lines = self.feat_lines
        i = 0
        while i < len(lines):
            ln = lines[i]; i += 1
            s = ln.strip()
            if fan:
                m = re.match(r"^(N\d+)\s*\(\s*T", s)
                if m:
                    cur = m.group(1)
                    g = OpGroup(key=cur)
                    self._add_group_info(ln, g)
                    self.ops[cur] = g
                    continue
                m2 = re.match("^" + re.escape(fkey) + r"\b.*\(\s*([^)]+)\s*\)$", s, re.I)
                if not m2:
                    continue
                f = NcFeature(id=m2.group(1))
                if cur and cur in self.ops:
                    e = re.search(r"E([-+]?[0-9]*\.?[0-9]+)", ln)
                    if e:
                        f.error_threshold = float(e.group(1))
                    self.ops[cur].features.append(f)
            else:
                m = re.search(r"\b(PH\d+):", s)
                if m and i < len(lines):
                    nxt = lines[i]; i += 1
                    if nxt.strip().upper().startswith("MSG"):
                        cur = m.group(1)
                        g = OpGroup(key=cur)
                        self._add_group_info(nxt, g)
                        self.ops[cur] = g
                        continue
                m5 = re.match("^" + re.escape(skey) + r"\b.*;\s*(.+)$", s, re.I)
                if m5:
                    f = NcFeature(id=m5.group(1))
                    if cur and cur in self.ops:
                        f.error_threshold = float(ln.split(",")[3])
                        self.ops[cur].features.append(f)
        # 좌표계 파일: 공정 임계(E)
        lines = self.coord_lines
        i = 0
        cur = None
        while i < len(lines):
            ln = lines[i]; i += 1
            s = ln.strip()
            if fan:
                m = re.match(r"^(N\d+)\s*\(\s*T", s)
                if not m:
                    continue
                cur = m.group(1)
                if i < len(lines):
                    nxt = lines[i]; i += 1
                    e = re.search(r"E([-+]?[0-9]*\.?[0-9]+)", nxt)
                    if e and cur in self.ops:
                        self.ops[cur].error_threshold = float(e.group(1))
            else:
                m = re.search(r"\b(PH\d+):", s)
                if not m or i >= len(lines):
                    continue
                nxt = lines[i]; i += 1
                if not nxt.strip().upper().startswith("MSG"):
                    continue
                cur = m.group(1)
                if cur in self.ops and i < len(lines):
                    nn = lines[i]; i += 1
                    if nn.startswith(gkey):
                        self.ops[cur].error_threshold = float(nn.split(",")[1])

    def _create_angle_groups(self):
        for key, g in self.ops.items():
            a = g.angle_b if g.angle_b else g.angle_a  # createAngleGroup 은 B 우선
            if a:
                self.angles.setdefault(a, AngleGroup()).ops.append(OpItem(key))
        # 각도 블록(N1001~1009 / PH...) 찾기
        pre = "N" if self.is_fanuc else "PH"
        lo = int(self.opt("Output", "AngleWriteStart", "1001"))
        hi = int(self.opt("Output", "AngleWriteEnd", "1009"))
        lines = self.coord_lines
        i = 0
        while i < len(lines):
            ln = lines[i]; i += 1
            if not ln.startswith(pre):
                continue
            m = re.match(r"^(N|PH)(\d+)", ln)
            if not m or not (lo <= int(m.group(2)) <= hi):
                continue
            name = m.group(0)
            if self.is_fanuc:
                a, b = ln.find("("), ln.find(")")
                if a < 0 or b <= a:
                    continue
                arr = ln[a + 1:b].split(",")
                if len(arr) >= 3 and "SPARE OFFSET" not in arr[1].strip().upper():
                    k = arr[2].strip()[1:]
                    if k in self.angles:
                        self.angles[k].block = name
            else:
                if i >= len(lines):
                    break
                nxt = lines[i]; i += 1
                t = nxt.lstrip()
                if not (t.startswith("MSG(") or t.startswith("MSG (")):
                    continue
                a, b = t.find("("), t.find(")")
                arr = t[a + 1:b].replace('"', "").split(",")
                if len(arr) >= 3 and "SPARE OFFSET" not in arr[1].strip().upper():
                    k = arr[2].strip()[1:]
                    if k in self.angles:
                        self.angles[k].block = name

    def _load_holechart(self):
        import xml.etree.ElementTree as ET
        root = ET.parse(self.holechart_xml).getroot()
        node = root.find("OP" + self.line_number)
        if node is None:
            self.log(f"/HoleChart/OP{self.line_number} Node를 찾을 수 없습니다.")
            return
        for ang in node:
            items = ang.findall("ITEM")
            if not items:
                continue
            lst = []
            for it in items:
                lst.append({
                    "hole": it.get("HOLE", ""),
                    "top": it.get("TOP_PRIORITY", ""),
                    "tools": [t.strip() for t in it.get("TOOL_LIST", "").split(",") if t.strip()],
                })
            self.holechart[ang.tag[1:]] = lst

    # ---- 축 설정 (Config [40] 등)
    def apply_axis_config(self):
        sec = self.cfg.get(self.line_number, {})
        for k, g in self.ops.items():
            v = sec.get(k)
            if v is None:
                raise KeyError(f"Config.ini 에 {self.line_number}의 {k} 축 설정이 없습니다.")
            a = [x.strip() for x in v.split(",")]
            if len(a) < 6:
                raise ValueError(f"{k} 축 설정이 올바르지 않습니다.")
            if "" in a[:3]:
                raise ValueError("NC 축을 설정하지 않았습니다.")
            if len({x.replace("-", "") for x in a[:3] if x}) != 3:
                raise ValueError("중복된 축이 있습니다.")
            g.axis = a[:3]
            g.invert = [x.lower() == "true" for x in a[3:6]]

    # ---- 2. 매핑
    def map_features(self):
        rows = []
        for key, g in self.ops.items():
            for f in g.features:
                f.refs.clear()
                cands = find_cmm(self.cmm, f.id)
                if not cands:
                    self.log(f"[{key}] 공정의 [{f.id}] 형상과 형상 이름이 일치하는 측정 데이터를 찾을 수 없습니다.")
                    rows.append((key, f.id, "이름 불일치"))
                    continue
                tool_ok = [c for c in cands if c.tools and g.cutting_no in c.tools]
                if not tool_ok:
                    self.log(f"[{key}] 공정의 [{f.id}] 형상과 툴 번호({g.cutting_no})가 일치하는 측정 데이터를 찾을 수 없습니다.")
                    rows.append((key, f.id, "공구 불일치"))
                    continue
                for c in tool_ok:
                    if c.type == "Hole":
                        if equal_diameter(g.diameter, c.diameter()):
                            f.refs.append(c)
                    else:
                        f.refs.append(c)
                if not f.refs:
                    self.log(f"[{key}] 공정의 [{f.id}] 형상과 직경이 일치하는 측정 데이터를 찾을 수 없습니다.")
                    rows.append((key, f.id, "직경 불일치"))
                else:
                    rows.append((key, f.id, "매핑 %d" % len(f.refs)))
        return rows

    # ---- 3. 계산
    @staticmethod
    def _filter(src: List[RefInfo], errs: List[RefInfo], thr: float):
        for i in range(len(src) - 1, -1, -1):
            r = src[i]
            up = abs(r.m.upper)
            dv = abs(r.m.deviation)
            if up <= 0 or dv / up > thr:
                r.is_error = True
                errs.append(r)
                del src[i]

    @staticmethod
    def _select_by_rate(lst: List[RefInfo], rate: float):
        pos = [x for x in lst if x.m.deviation >= 0]
        neg = [x for x in lst if x.m.deviation < 0]
        n = len(lst)
        rp, rn = len(pos) / n, len(neg) / n
        fp, fn = rp > rate, rn > rate
        if fp and fn:
            return (pos, neg) if rp >= rn else (neg, pos)
        if fp:
            return pos, neg
        if fn:
            return neg, pos
        return [], list(lst)

    @staticmethod
    def _collect_min(lst: List[RefInfo], min_rate: float):
        out = []
        for c in lst:
            d = c.m.deviation
            tol = abs(c.m.lower) if d < 0 else abs(c.m.upper)
            if tol <= 0:
                continue
            if abs(d) / tol >= min_rate:
                out.append(c)
        return out

    def _collect(self, ops_iter):
        L = [[], [], []]
        for fe in ops_iter:
            for c in fe.refs:
                for m in c.meas:
                    ri = RefInfo(fe.id, m)
                    if m.name in AXIS_INDEX:
                        L[AXIS_INDEX[m.name]].append(ri)
        return L

    def compute_angle(self):
        for a in self.angles.values():
            a.clear()
        for g in self.ops.values():
            g.clear()
            for f in g.features:
                f.clear(); f.is_feature_correction = False
        for ang in self.angles.values():
            L = [[], [], []]
            for it in ang.ops:
                if not it.calc_in_angle:
                    continue
                g = self.ops.get(it.name)
                if g is None:
                    continue
                sub = self._collect(g.features)
                for i in range(3):
                    L[i] += sub[i]
            for i in range(3):
                self._angle_one(L[i], ang, i)
        self.make_result()
        for ang in self.angles.values():  # updateCheckedCalcOperaton
            for it in ang.ops:
                g = self.ops[it.name]
                bad = any(r.err_angle or r.err_coord or r.err_feature or not r.ok
                          for f in g.features for r in f.results)
                it.calc_in_operation = bad
        self.step = 1

    def _angle_one(self, lst, ang: AngleGroup, axis_i):
        if not lst:
            return
        apply = False
        thr = 0.0
        if "Option" in self.cfg and "ApplyErrorAngle" in self.cfg["Option"]:
            apply = self.cfg["Option"]["ApplyErrorAngle"].lower() == "true"
            if "ErrorAngleThreshold" in self.cfg["Option"]:
                thr = float(self.cfg["Option"]["ErrorAngleThreshold"]) / 100.0
        self._filter(lst, ang.err_list, thr if apply else ang.error_threshold)
        v = best_translation(lst) * self.rate()
        if v != 0 and lst:
            ang.t[AXIS_INDEX[lst[0].m.name]] = float(f32(v))

    def compute_operation(self):
        for g in self.ops.values():
            g.clear()
            for f in g.features:
                f.clear(); f.is_feature_correction = False
        for key, g in self.ops.items():
            ak = g.angle_key
            ang = self.angles.get(ak)
            if ak and ang is not None and not ang.is_calc_in_operation(key):
                continue
            L = self._collect(g.features)
            for i in range(3):
                self._operation_one(L[i], g)
        self._apply_priority()
        self.make_result()
        self.step = 2

    def _operation_one(self, lst, g: OpGroup):
        if not lst:
            return
        ak = g.angle_key
        ang = self.angles.get(ak) if ak else None
        ta = [ang.t[i] if ang else 0.0 for i in range(3)]
        correct_rate = float(self.opt("Option", "CoordinateThreshold", "0")) / 100.0
        min_rate = float(self.opt("Option", "MinTolerance", "0")) / 100.0
        rate = self.rate()
        apply = False
        thr = 0.0
        if "ApplyErrorCoordinate" in self.cfg.get("Option", {}):
            apply = self.cfg["Option"]["ApplyErrorCoordinate"].lower() == "true"
            if "ErrorCoordinateThreshold" in self.cfg["Option"]:
                thr = float(self.cfg["Option"]["ErrorCoordinateThreshold"]) / 100.0
        self._filter(lst, g.err_list, thr if apply else g.error_threshold)
        if not lst:
            return
        sel, _ = self._select_by_rate(lst, correct_rate)
        sel = self._collect_min(sel, min_rate)
        v = best_translation(sel) * rate
        if v != 0 and sel:
            i = AXIS_INDEX[sel[0].m.name]
            g.t[i] = float(f32(v - ta[i]))  # 원본: 각도값이 NaN이면 결과도 NaN (전파)

    def _apply_priority(self):
        for g in self.ops.values():
            ak = g.angle_key
            if not ak or ak not in self.holechart:
                continue
            for hc in self.holechart[ak]:
                if hc["top"] and g.cutting_no in hc["tools"] and g.cutting_no != hc["top"]:
                    for og in self.ops.values():
                        if og.cutting_no == hc["top"]:
                            for i in range(3):
                                if valid(og.t[i]):
                                    g.t[i] = og.t[i]
                            break

    def compute_feature(self):
        rate = self.rate()
        for key, g in self.ops.items():
            ang = self.angles.get(g.angle_key)
            for f in g.features:
                f.clear()
                if not f.is_feature_correction:
                    continue
                for c in f.refs:
                    for m in c.meas:
                        if m.name not in AXIS_INDEX:
                            continue
                        i = AXIS_INDEX[m.name]
                        ta = ang.t[i] if (ang is not None and valid(ang.t[i])) else 0.0
                        tg = g.t[i] if valid(g.t[i]) else 0.0
                        item = float(f32((f32(m.nominal) - (f32(m.measured) + f32(ta) + f32(tg))) * f32(rate)))
                        [f.tx, f.ty, f.tz][i].append(item)
        self.make_result()
        self.step = 3

    # ---- 4. 결과 생성
    @staticmethod
    def _corrected_result(dev, low, up):
        if low <= dev <= up:
            return 0.0
        if dev < low:
            return dev - low
        return round(dev - up, 3)

    def _add_result(self, g: OpGroup, f: NcFeature, name, ta, t1, t2, m: Measurement) -> Corrected:
        ang = self.angles.get(g.angle_a if g.angle_a else g.angle_b)
        ea = ec = ef = False
        if ang is not None:
            ea = any(r.m is m for r in ang.err_list)
        if not ea:
            ec = any(r.m is m for r in g.err_list)
        if not ec:
            ef = any(r.m is m for r in f.err_list)
        ta = ta if valid(ta) else 0.0
        t1 = t1 if valid(t1) else 0.0
        t2 = t2 if valid(t2) else 0.0
        c = round(float(f32(m.measured) + f32(t2) + f32(t1) + f32(ta)), 3)
        d = abs(c - m.nominal)
        if abs(c) > abs(m.nominal):
            dev = d
        elif abs(c) < abs(m.nominal):
            dev = -d
        else:
            dev = 0.0
        dev = round(dev, 3)
        res = self._corrected_result(dev, m.lower, m.upper)
        return Corrected(name, m.name, m.measured, m.nominal, m.upper, m.lower, m.deviation, m.result,
                         ta, t1, t2, c, dev, res, res == 0.0, ea, ec, ef)

    def make_result(self):
        self.total = self.ng = self.err = 0
        self.ng_groups = []
        for key, g in self.ops.items():
            ang = self.angles.get(g.angle_a if g.angle_a else g.angle_b)
            for f in g.features:
                f.results.clear()
                if not f.refs:
                    continue
                avr = []
                for lst in (f.tx, f.ty, f.tz):
                    avr.append(float(f32(sum(f32(x) for x in lst) / f32(len(lst)))) if lst else 0.0)
                f.avr = avr
                for c in f.refs:
                    self.total += 1
                    for m in c.meas:
                        pn = m.name.upper()
                        if pn not in AXIS_INDEX:
                            continue
                        i = AXIS_INDEX[pn]
                        ta = ang.t[i] if ang is not None else NAN
                        r = self._add_result(g, f, c.id, ta, g.t[i], avr[i], m)
                        second = valid(r.t_2nd) and r.t_2nd != 0
                        if not second and r.err_angle:
                            self.ng_groups.append(key); self.err += 1
                        elif not second and r.err_coord:
                            self.ng_groups.append(key); self.err += 1
                        elif not second and r.err_feature:
                            self.ng_groups.append(key); self.err += 1
                        elif not r.ok:
                            self.ng_groups.append(key); self.ng += 1
                        f.results.append(r)
        self.update_nc()

    def mark_feature_targets(self):
        """WorkMenu_Report.initCheckedListBoxFeatureAll"""
        for g in self.ops.values():
            for f in g.features:
                if any(r.err_angle or r.err_coord or r.err_feature or not r.ok for r in f.results):
                    f.is_feature_correction = True

    # ---- 5. NC 기록 (NCUpdater)
    @staticmethod
    def _to_nc_axes(vals, axis, invert):
        out = [NAN, NAN, NAN]
        for i in range(3):
            v = vals[i]
            if not valid(v):
                continue
            if invert[i]:
                v = -v
            a = axis[i]
            sign = -1.0 if a.startswith("-") else 1.0
            j = AXIS_INDEX[a.lstrip("-")]
            out[j] = sign * v
        return out

    def _replace_n(self, line, nx, ny, nz):
        for ch, val in (("X", nx), ("Y", ny), ("Z", nz)):
            if not math.isnan(val):
                m = re.search(ch + r"([-+]?[0-9]*\.?[0-9]+)", line)
                if m:
                    nv = float(f32(f32(float(m.group(1))) + f32(val)))
                    line = re.sub(ch + r"[-+]?[0-9]*\.?[0-9]+", ch + format_value(nv), line)
        return line

    def _replace_ph(self, is_coord, line, nx, ny, nz):
        arr = line.split(",")
        n = 4 if is_coord else 6
        if not math.isnan(nx):
            arr[n] = " " + format_value(float(f32(f32(float(arr[n])) + f32(nx))))
        if not math.isnan(ny):
            arr[n + 1] = " " + format_value(float(f32(f32(float(arr[n + 1])) + f32(ny))))
        if not math.isnan(nz):
            t = arr[n + 2]
            k = t.find(")")
            if k < 0:
                arr[n + 2] = format_value(float(f32(f32(float(t)) + f32(nz))))
            else:
                arr[n + 2] = format_value(float(f32(f32(float(t[:k])) + f32(nz)))) + t[k:]
        return ",".join(arr)

    def _update_coord_lines(self, lines, start, target, nx, ny, nz):
        for i in range(start, len(lines)):
            if not lines[i].strip().startswith(target):
                continue
            if "PH" in target:
                key = self.opt("Output", "Siemens_GroupCoordinateName", "P_G541")
                if i + 2 < len(lines) and lines[i + 2].strip().startswith(key):
                    new = self._replace_ph(True, lines[i + 2], nx, ny, nz)
                    if new == lines[i + 2]:
                        return 0
                    lines[i + 2] = new
                    self.mod_coord_idx.append(i + 2)
                    return i + 2
                continue
            key = self.opt("Output", "Fanuc_GroupCoordinateName", "G541")
            if i + 1 < len(lines) and lines[i + 1].strip().startswith(key):
                new = self._replace_n(lines[i + 1], nx, ny, nz)
                if new == lines[i + 1]:
                    return 0
                lines[i + 1] = new
                self.mod_coord_idx.append(i + 1)
                return i + 1
        return 0

    def _update_feature_lines(self, lines, start, gid, fid, nx, ny, nz):
        pre = "N" if self.is_fanuc else "PH"
        inside = False
        tag = f"({fid})" if self.is_fanuc else f";{fid}"
        for i in range(start, len(lines)):
            t = lines[i].strip()
            if not inside and t.startswith(gid):
                inside = True
                continue
            if inside and t.startswith(pre) and not t.startswith(gid):
                break
            if inside and tag in lines[i]:
                new = (self._replace_n(lines[i], nx, ny, nz) if self.is_fanuc
                       else self._replace_ph(False, lines[i], nx, ny, nz))
                if new != lines[i]:
                    lines[i] = new
                    self.mod_feat_idx.append(i)
                    return i + 1
        return 0

    def update_nc(self):
        self.mod_coord = list(self.coord_lines)
        self.mod_feat = list(self.feat_lines)
        self.mod_coord_idx, self.mod_feat_idx = [], []
        start = self._update_angle()
        for key, g in self.ops.items():
            if not g.is_save:
                continue
            vals = self._to_nc_axes(g.t, g.axis, g.invert)
            # 주의: 원본은 CMM→NC 변환을 "부호반전 → 축 매핑(±)" 순서로 적용 (위 함수와 동일)
            if any(valid(v) for v in vals):
                start = self._update_coord_lines(self.mod_coord, start, key, *vals)
        for key, g in self.ops.items():
            for f in g.features:
                if f.results and f.refs and f.is_save:
                    nx = ny = nz = NAN
                    for r in f.results:
                        v = r.t_2nd
                        if not valid(v) or r.param not in AXIS_INDEX:
                            continue
                        i = AXIS_INDEX[r.param]
                        if g.invert[i]:
                            v = -v
                        a = g.axis[i]
                        sign = -1.0 if a.startswith("-") else 1.0
                        j = AXIS_INDEX[a.lstrip("-")]
                        if j == 0: nx = sign * v
                        elif j == 1: ny = sign * v
                        else: nz = sign * v
                    if valid(nx) or valid(ny) or valid(nz):
                        self._update_feature_lines(self.mod_feat, 0, key, f.id, nx, ny, nz)

    def _update_angle(self) -> int:
        n = 0
        for ak, a in self.angles.items():
            if not a.ops:
                continue
            first = self.ops[a.ops[0].name]
            vals = self._to_nc_axes_angle(a.t, first)
            if a.block and any(valid(v) for v in vals):
                n = self._update_coord_lines(self.mod_coord, n, a.block, *vals)
        return n

    def _to_nc_axes_angle(self, t, g: OpGroup):
        # 각도값은 부호반전 플래그를 쓰지 않고 축 매핑(±)만 적용 (updateAngleNCFile)
        out = [NAN, NAN, NAN]
        for i in range(3):
            if valid(t[i]):
                a = g.axis[i]
                sign = -1.0 if a.startswith("-") else 1.0
                out[AXIS_INDEX[a.lstrip("-")]] = sign * t[i]
        return out

    def save_nc(self, out_dir: str):
        import os
        os.makedirs(out_dir, exist_ok=True)
        ext = ".NC" if self.is_fanuc else ".SPF"
        res = []
        for src, lines in ((self.coord_path, self.mod_coord), (self.feat_path, self.mod_feat)):
            p = os.path.join(out_dir, os.path.basename(src) + ext)
            enc = detect_encoding(src)
            with open(p, "w", encoding=enc if enc != "ascii" else "utf-8", newline="") as fp:
                fp.write("\r\n".join(lines))  # 원본: string.Join(Environment.NewLine, lines) (Windows)
            res.append(p)
        self.step_saved = True
        return res
