using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using KAlign.Core.Common;
using KAlign.Core.Model;

namespace KAlign.Core.Engine
{
    /// <summary>보정값을 NC 줄에 더해 기록한다 (NCUpdater, 설계서 6.7절)</summary>
    public partial class AlignSession
    {
        public string[] OrgCoordinateLines = new string[0];
        public string[] ModCoordinateLines = new string[0];
        public readonly List<int> ModCoordinateIndex = new List<int>();
        public string[] OrgFeatureLines = new string[0];
        public string[] ModFeatureLines = new string[0];
        public readonly List<int> ModFeatureIndex = new List<int>();

        public string LastSavedCoordinatePath = "", LastSavedFeaturePath = "";

        // ------------------------------------------------------------------ 축 변환
        /// <summary>측정 축 값 하나를 NC 축 값으로 옮긴다. useInvert=false 이면 부호 반전 플래그를 쓰지 않는다(각도 단계).</summary>
        private static void PutOnNcAxis(float value, int cmmIndex, OperationGroup g, bool useInvert, float[] nc)
        {
            if (!Util.IsValid(value)) return;
            float v = value;
            if (useInvert && g.Invert[cmmIndex]) v = -v;
            switch (g.AxisMap[cmmIndex])
            {
                case Axis.X: nc[0] = v; break;
                case Axis.MinusX: nc[0] = -v; break;
                case Axis.Y: nc[1] = v; break;
                case Axis.MinusY: nc[1] = -v; break;
                case Axis.Z: nc[2] = v; break;
                case Axis.MinusZ: nc[2] = -v; break;
            }
        }

        /// <summary>각도 그룹 전용 축 매핑으로 NC 값을 만든다(Invert 없음).</summary>
        private static void PutAngleOnNc(AngleGroup ag, float[] nc)
        {
            for (int i = 0; i < 3; i++)
            {
                float value = ag.T[i];
                if (!Util.IsValid(value)) continue;
                switch (ag.AxisMap[i])
                {
                    case Axis.X: nc[0] = value; break;
                    case Axis.MinusX: nc[0] = -value; break;
                    case Axis.Y: nc[1] = value; break;
                    case Axis.MinusY: nc[1] = -value; break;
                    case Axis.Z: nc[2] = value; break;
                    case Axis.MinusZ: nc[2] = -value; break;
                }
            }
        }

        private static float[] NewNc() { return new[] { float.NaN, float.NaN, float.NaN }; }
        private static bool AnyValid(float[] a) { return Util.IsValid(a[0]) || Util.IsValid(a[1]) || Util.IsValid(a[2]); }

        // ------------------------------------------------------------------ 줄 값 치환
        private static string ReplaceFanucXyz(string line, float nx, float ny, float nz)
        {
            string[] ax = { "X", "Y", "Z" };
            float[] add = { nx, ny, nz };
            for (int k = 0; k < 3; k++)
            {
                if (float.IsNaN(add[k])) continue;
                Match m = Regex.Match(line, ax[k] + @"([-+]?[0-9]*\.?[0-9]+)");
                if (!m.Success) continue;
                float nv = add[k] + Util.ParseFloat(m.Groups[1].Value);
                line = Regex.Replace(line, ax[k] + @"[-+]?[0-9]*\.?[0-9]+", ax[k] + Util.FormatValue(nv));
            }
            return line;
        }

        /// <summary>값 문자열 앞의 공백(없으면 빈 문자열)</summary>
        private static string Lead(string s)
        {
            int i = 0;
            while (i < s.Length && (s[i] == ' ' || s[i] == (char)9)) i++;
            return s.Substring(0, i);
        }

        private static string ReplaceSiemensXyz(bool isCoordinate, string line, float nx, float ny, float nz)
        {
            string[] arr = line.Split(',');
            int n = isCoordinate ? 4 : 6;
            // 값 앞의 공백은 입력 줄 그대로 둔다(원본 HDIA 가 만든 OP50·OP60 보정후 파일은 입력의 공백 모양을 유지한다:
            // "..., 0.031, 0.014, -0.007" → "..., 0.033, 0.007, -0.032", "..., -0.01,0.034" → "..., -0.016,0.03").
            // 예전 구현은 X, Y 앞에 공백을 항상 넣고 Z 앞 공백은 지웠다 — OP40(Fanuc)은 이 경로를 쓰지 않는다.
            if (!float.IsNaN(nx)) arr[n] = Lead(arr[n]) + Util.FormatValue(Util.ParseFloat(arr[n]) + nx);
            if (!float.IsNaN(ny)) arr[n + 1] = Lead(arr[n + 1]) + Util.FormatValue(Util.ParseFloat(arr[n + 1]) + ny);
            if (!float.IsNaN(nz))
            {
                string t = arr[n + 2];
                int k = t.IndexOf(')');
                arr[n + 2] = k < 0
                    ? Lead(t) + Util.FormatValue(Util.ParseFloat(t) + nz)
                    : Lead(t) + Util.FormatValue(Util.ParseFloat(t.Substring(0, k)) + nz) + t.Substring(k);
            }
            return string.Join(",", arr);
        }

        // ------------------------------------------------------------------ 좌표계 줄 갱신
        /// <summary>target(예 N1101, PH1101) 로 시작하는 줄 다음의 G541 줄에 더한다. 성공 시 줄 번호, 변경 없음/실패 시 0</summary>
        private int UpdateCoordinateLines(string[] lines, int start, string target, float nx, float ny, float nz)
        {
            for (int i = start; i < lines.Length; i++)
            {
                if (!lines[i].Trim().StartsWith(target)) continue;
                if (target.Contains("PH"))
                {
                    string key = Config.SiemensGroupName;
                    if (i + 2 < lines.Length && lines[i + 2].Trim().StartsWith(key))
                    {
                        string g = ReplaceSiemensXyz(true, lines[i + 2], nx, ny, nz);
                        if (string.CompareOrdinal(lines[i + 2], g) == 0) return 0;
                        lines[i + 2] = g;
                        ModCoordinateIndex.Add(i + 2);
                        return i + 2;
                    }
                    continue;
                }
                string fkey = Config.FanucGroupName;
                if (i + 1 < lines.Length && lines[i + 1].Trim().StartsWith(fkey))
                {
                    string g = ReplaceFanucXyz(lines[i + 1], nx, ny, nz);
                    if (string.CompareOrdinal(lines[i + 1], g) == 0) return 0;
                    lines[i + 1] = g;
                    ModCoordinateIndex.Add(i + 1);
                    return i + 1;
                }
            }
            return 0;
        }

        private int UpdateFeatureLine(string[] lines, int start, string groupId, string featureId, float nx, float ny, float nz)
        {
            string pre = IsFanuc ? "N" : "PH";
            bool inside = false;
            string tag = IsFanuc ? "(" + featureId + ")" : ";" + featureId;
            for (int i = start; i < lines.Length; i++)
            {
                string text = lines[i];
                string t = text.Trim();
                if (!inside && t.StartsWith(groupId)) { inside = true; continue; }
                if (inside && t.StartsWith(pre) && !t.StartsWith(groupId)) break;
                if (inside && text.Contains(tag))
                {
                    string g = IsFanuc ? ReplaceFanucXyz(text, nx, ny, nz) : ReplaceSiemensXyz(false, text, nx, ny, nz);
                    if (text != g)
                    {
                        lines[i] = g;
                        ModFeatureIndex.Add(i);
                        return i + 1;
                    }
                }
            }
            return 0;
        }

        // ------------------------------------------------------------------ 각도 블록
        private int UpdateAngleLines()
        {
            int n = 0;
            if (OrgCoordinateLines == null || OrgCoordinateLines.Length < 1)
            {
                Log("각도 적용 실패 : 각도 보정값을 적용할 파일이 로드되어 있지 않습니다.");
                return 0;
            }
            foreach (AngleGroup ag in Angles.Values)
            {
                OperationGroup first = ag.Ops.Count > 0 ? Ops[ag.Ops[0].OpName] : null;
                float[] nc = NewNc();
                if (ag.AxisMap != null)
                    PutAngleOnNc(ag, nc);                     // 각도 블록 전용 축 설정(ANGLE_...)
                else if (first != null)
                    for (int i = 0; i < 3; i++) PutOnNcAxis(ag.T[i], i, first, Config.AngleApplyInvert, nc);
                if (!string.IsNullOrEmpty(ag.BlockName) && AnyValid(nc))
                    n = UpdateCoordinateLines(ModCoordinateLines, n, ag.BlockName, nc[0], nc[1], nc[2]);
            }
            return n;
        }

        // ------------------------------------------------------------------ 전체 재계산 (NCUpdater.Update)
        public void RebuildNc()
        {
            if (string.IsNullOrEmpty(CoordinatePath) || !File.Exists(CoordinatePath)) return;
            OrgCoordinateLines = Util.ReadLines(CoordinatePath, CoordinateEncoding);
            ModCoordinateLines = (string[])OrgCoordinateLines.Clone();
            ModCoordinateIndex.Clear();
            OrgFeatureLines = new string[0]; ModFeatureLines = new string[0]; ModFeatureIndex.Clear();

            int start = UpdateAngleLines();
            foreach (KeyValuePair<string, OperationGroup> kv in Ops.Pairs)
            {
                OperationGroup g = kv.Value;
                if (!g.IsSave) continue;
                float[] nc = NewNc();
                for (int i = 0; i < 3; i++) PutOnNcAxis(g.T[i], i, g, true, nc);
                if (AnyValid(nc)) start = UpdateCoordinateLines(ModCoordinateLines, start, kv.Key, nc[0], nc[1], nc[2]);
            }

            if (string.IsNullOrEmpty(FeaturePath) || !File.Exists(FeaturePath)) return;
            OrgFeatureLines = Util.ReadLines(FeaturePath, FeatureEncoding);
            ModFeatureLines = (string[])OrgFeatureLines.Clone();
            foreach (KeyValuePair<string, OperationGroup> kv in Ops.Pairs)
            {
                OperationGroup g = kv.Value;
                foreach (NcFeature f in g.Features)
                {
                    if (f.Results.Count < 1 || f.RefCmm.Count < 1 || !f.IsSave) continue;
                    float[] nc = NewNc();
                    foreach (CorrectedResult r in f.Results)
                    {
                        if (!Util.IsValid(r.Translation2nd)) continue;
                        int i = AxisIndex(r.ParameterName);
                        if (i >= 0) PutOnNcAxis(r.Translation2nd, i, g, true, nc);
                    }
                    if (AnyValid(nc)) UpdateFeatureLine(ModFeatureLines, 0, kv.Key, f.Id, nc[0], nc[1], nc[2]);
                }
            }
        }

        // ------------------------------------------------------------------ 저장
        /// <summary>저장할 본문. 원본 HDIA 가 만든 보정후 파일(검증데이터 26개 전부)은 마지막 줄 '%' 뒤에 줄바꿈이 2개 붙어 있다
        /// (입력 파일은 '%' 로 끝나고 줄바꿈이 없다). 그대로 따라 한다: 끝의 줄바꿈을 모두 지우고 정확히 2개를 붙인다.</summary>
        internal static string FileText(string[] lines)
        {
            string text = string.Join(Environment.NewLine, lines).TrimEnd('\r', '\n');
            return text + Environment.NewLine + Environment.NewLine;
        }

        /// <summary>
        /// Siemens(OP50·OP60) 저장 본문. 정답 파일 20개(7513·7013 각 10개)는 모두 "입력 끝 줄바꿈 수 + 1"개로 끝난다
        /// (입력 LL → RRR, LLL → RRRR, LLLL → RRRRR, LLLLL → RRRRRR; Fanuc 의 '정확히 2개'와 다르다).
        /// File.ReadAllLines 는 끝 줄바꿈 하나를 떼므로 읽힌 마지막 빈 줄 수 + 2 개를 붙이면 입력 끝 줄바꿈 수 + 1 이 된다.
        /// </summary>
        internal static string FileTextKeepTail(string[] lines)
        {
            int blank = 0;
            for (int i = lines.Length - 1; i >= 0 && lines[i].Trim().Length == 0; i--) blank++;
            string text = string.Join(Environment.NewLine, lines).TrimEnd('\r', '\n');
            var sb = new System.Text.StringBuilder(text);
            for (int k = 0; k < blank + 2; k++) sb.Append(Environment.NewLine);
            return sb.ToString();
        }

        /// <summary>파일 종류(Fanuc/Siemens)에 맞는 저장 본문</summary>
        internal string FileTextFor(string[] lines) { return IsFanuc ? FileText(lines) : FileTextKeepTail(lines); }

        /// <summary>보정 이력 표시(SN) 줄을 갱신한다. 줄 형식: (SN=HTH2004002M13D20260811WI0000) = 부품 + 모델 + 날짜(8) + 종류(W 좌표계 / H 개별) + 상태(I 처음, C 보정) + 번호(4).
        /// 원본 HDIA 가 만든 보정후 파일 26개 전부에서 날짜는 보정한 날로, 상태는 C 로, 번호는 입력보다 1 큰 값으로 바뀌었다. 같은 규칙을 따른다.
        /// 날짜는 SnDate(없으면 오늘)를 쓴다. SN 줄이 없거나 형식이 다르면 그대로 둔다.</summary>
        public DateTime? SnDate;
        public Func<string[], string[]> IncSn => WithSn;
        internal string[] WithSn(string[] lines)
        {
            var res = (string[])lines.Clone();
            // Fanuc 는 "(SN=...)", Siemens(OP50·OP60) 는 ";(SN=...)" 로 시작한다. 접두(";" 또는 없음)를 그대로 유지한다.
            var rx = new System.Text.RegularExpressions.Regex(@"^(;?)\(SN=(HTH\d+M\d+D)(\d{8})([A-Z])([A-Z])(\d{4})\)\s*$");
            for (int i = 0; i < Math.Min(res.Length, 12); i++)
            {
                var m = rx.Match(res[i].Trim());
                if (!m.Success) continue;
                string date = (SnDate ?? DateTime.Now).ToString("yyyyMMdd");
                int no = int.Parse(m.Groups[6].Value) + 1;
                res[i] = m.Groups[1].Value + "(SN=" + m.Groups[2].Value + date + m.Groups[4].Value + "C" + no.ToString("D4") + ")";
                break;
            }
            return res;
        }

        public string[] SaveNc(string resultDir = null)
        {
            string ext = IsFanuc ? ".NC" : ".SPF";
            if (resultDir == null) resultDir = Path.Combine(Path.GetDirectoryName(CoordinatePath), "Result");
            Directory.CreateDirectory(resultDir);
            LastSavedCoordinatePath = ""; LastSavedFeaturePath = "";
            var saved = new List<string>();
            if (!string.IsNullOrEmpty(CoordinatePath))
            {
                string p = Path.Combine(resultDir, Path.GetFileName(CoordinatePath)) + ext;
                File.WriteAllText(p, FileTextFor(WithSn(ModCoordinateLines)), CoordinateEncoding);
                LastSavedCoordinatePath = p; saved.Add(p);
                Log(p + " 파일을 저장하였습니다.");
            }
            if (!string.IsNullOrEmpty(FeaturePath))
            {
                string p = Path.Combine(resultDir, Path.GetFileName(FeaturePath)) + ext;
                File.WriteAllText(p, FileTextFor(WithSn(ModFeatureLines)), FeatureEncoding);
                LastSavedFeaturePath = p; saved.Add(p);
                Log(p + "파일을 저장하였습니다.");
            }
            if (saved.Count == 0) Log("저장할 파일을 찾을 수 없습니다.");
            else { IsSaved = true; RecordApply("save", "보정 NC 저장"); }
            return saved.ToArray();
        }

        /// <summary>NC 반영 기록을 남길 파일. 비어 있으면 기록하지 않는다. 앱이 정한다(기본: 공용 데이터 폴더의 apply_log.jsonl).</summary>
        public string ApplyLogPath = "";
        /// <summary>마지막으로 남긴 NC 반영 기록(화면 표시와 시험용).</summary>
        public ApplyRecord LastApply;
        public string UserName = "", PcName = "";

        /// <summary>
        /// 보정 NC 를 저장하거나 설비로 전송할 때 "이 호기에 이 NC 시리얼을 언제 반영했는가"를 남긴다.
        /// 실패해도 보정 작업은 계속하고 로그에 사유만 적는다. 같은 파일 내용(SHA1)으로 같은 이벤트가 이미 마지막 줄이면 중복 기록하지 않는다.
        /// </summary>
        public ApplyRecord RecordApply(string evt, string note)
        {
            var r = new ApplyRecord
            {
                Event = evt, At = DateTime.Now, LineNumber = LineNumber, LineName = LineName, Unit = UnitNumber,
                CoordBeforeSn = ApplyLog.FindSn(OrgCoordinateLines), CoordAfterSn = ApplyLog.FindSn(string.IsNullOrEmpty(LastSavedCoordinatePath) ? null : Util.ReadLines(LastSavedCoordinatePath, CoordinateEncoding)),
                FeatureBeforeSn = ApplyLog.FindSn(OrgFeatureLines), FeatureAfterSn = ApplyLog.FindSn(string.IsNullOrEmpty(LastSavedFeaturePath) ? null : Util.ReadLines(LastSavedFeaturePath, FeatureEncoding)),
                CoordFile = LastSavedCoordinatePath, FeatureFile = LastSavedFeaturePath,
                CoordSha1 = ApplyLog.Sha1(LastSavedCoordinatePath), FeatureSha1 = ApplyLog.Sha1(LastSavedFeaturePath),
                CoordChanged = ModCoordinateIndex.Count, FeatureChanged = ModFeatureIndex.Count,
                MeasureFile = string.IsNullOrEmpty(CmmCopyPath) ? "" : Path.GetFileName(CmmCopyPath), MeasuredAt = MeasuredTime,
                User = UserName, Pc = PcName, Note = note ?? ""
            };
            // 호기: NC 시리얼이 우선(설비에 올라가는 NC 의 이름), 없으면 화면에서 고른 공정과 호기
            string m = ApplyLog.MachineFromSn(r.CoordAfterSn);
            if (m.Length == 0) m = ApplyLog.MachineFromSn(r.FeatureAfterSn);
            if (m.Length == 0 && LineNumber.Length > 0 && UnitNumber.Length > 0)
            {
                int u; m = "OP" + LineNumber + "-" + (int.TryParse(UnitNumber, out u) ? u.ToString("D2") : UnitNumber);
            }
            r.Machine = m;
            // 화면의 호기와 NC 시리얼의 호기가 다르면 기록은 하되 알린다(엉뚱한 호기에 올리는 실수를 찾기 위해)
            int uu; string sel = LineNumber.Length > 0 && int.TryParse(UnitNumber, out uu) ? "OP" + LineNumber + "-" + uu.ToString("D2") : "";
            if (sel.Length > 0 && r.Machine.Length > 0 && sel != r.Machine && ApplyLog.MachineFromSn(r.CoordAfterSn).Length > 0)
            {
                r.Note = (r.Note.Length > 0 ? r.Note + " | " : "") + "주의: 선택한 호기(" + sel + ")와 NC 시리얼 호기(" + r.Machine + ")가 다름";
                Log("주의: 선택한 호기(" + sel + ")와 NC 시리얼 호기(" + r.Machine + ")가 다릅니다.");
            }
            LastApply = r;
            if (string.IsNullOrEmpty(ApplyLogPath)) return r;
            string err;
            if (ApplyLog.Append(ApplyLogPath, r, out err)) Log("NC 반영 기록: " + r.Machine + " " + r.CoordAfterSn + " (" + r.At.ToString("yyyy-MM-dd HH:mm:ss") + ")");
            else Log("NC 반영 기록 실패(작업은 계속): " + err);
            return r;
        }
    }
}
