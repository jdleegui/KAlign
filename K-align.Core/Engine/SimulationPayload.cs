using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace KAlign.Core.Engine
{
    /// <summary>
    /// "시뮬레이션 검증" 이 브라우저 화면(Simulation\ksim.html)에 넘기는 입력을 만든다.
    /// 보정 전/후 O7513·O7013 본문과, 호기별 가공 프로그램 폴더(O0013 등) 중 실행에 필요한 것만 담는다.
    /// 화면은 이 JSON 을 그대로 읽는다(필드: meta, programs, before{c,f}, after{c,f}, settings).
    /// </summary>
    public static class SimulationPayload
    {
        /// <summary>폴더에서 읽는 가공 프로그램의 최대 크기(한 파일). 이보다 크면 NC 가 아닌 파일로 보고 건너뛴다.</summary>
        private const int MaxProgramBytes = 2 * 1024 * 1024;

        /// <summary>
        /// 가공 프로그램 폴더의 프로그램(.nc)을 모두 읽는다. 폴더가 없으면 빈 목록(좌표 비교만 한다).
        /// 어느 프로그램이 실행되는지는 시뮬레이션이 메인(O0013 등)부터 따라가며 정하므로, 호출되지 않는 프로그램은 읽기만 하고 실행하지 않는다.
        /// O7513·O7013(보정 대상)은 보정 전/후 값으로 따로 넣으므로 여기서는 제외한다.
        /// </summary>
        public static Dictionary<string, string> ReadPrograms(string dir)
        {
            var d = new Dictionary<string, string>();
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return d;
            foreach (string p in Directory.GetFiles(dir))
            {
                string ext = Path.GetExtension(p).ToLowerInvariant();
                if (ext != ".nc" && ext != ".spf" && ext != ".mpf") continue;
                string name = Path.GetFileName(p);
                string stem = Path.GetFileNameWithoutExtension(p).ToUpperInvariant();
                // 보정 대상(O7513·O7013 / O_7513·O_7013)은 보정 전/후 값으로 따로 넣는다
                if (stem == "7513" || stem == "7013" || stem == "O_7513" || stem == "O_7013") continue;
                // 시험·측정·원본 사본과 설비 점검용(QC_)은 메인에서 호출되지 않으므로 읽지 않는다
                if (ext != ".nc" && Regex.IsMatch(stem, @"^(QC_|.*(_MES|_ORI|_OR|_TEST|_MA|__\d)$|.*\d{6}$)")) continue;
                var fi = new FileInfo(p);
                if (fi.Length == 0 || fi.Length > MaxProgramBytes) continue;
                d[name] = File.ReadAllText(p, Encoding.GetEncoding("latin1"));
            }
            return d;
        }

        /// <summary>
        /// Siemens(OP50·OP60)에서 보정 줄(P_G541·P_G441)을 실행하는 정의 파일. 현재 OP60 폴더에만 있어, 찾는 폴더에 없으면
        /// 같은 상위 폴더 아래 다른 공정 폴더(HTH20_OP600A-1 등)에서 가져온다. 정의가 없으면 시뮬레이션이 값을 쓰지 못하므로 빈 목록이다.
        /// </summary>
        /// <summary>
        /// 선택한 NC 폴더에 없는 프로그램(Fanuc OP40)을 같은 공정의 다른 호기 폴더에서 보충한다.
        /// 호기 폴더마다 파일이 조금씩 다르다(예: OP40A-4 에는 공구 접촉 검사 8500.nc 가 없다). 메인이 호출하는데 빠진 파일 때문에
        /// 시뮬레이션이 중간에 멈추지 않도록, 폴더 이름 순으로 처음 발견한 같은 이름의 파일을 쓴다. 이미 있는 파일은 건드리지 않는다.
        /// 반환값은 보충한 파일 이름 목록(안내 문구용).
        /// </summary>
        public static List<string> FillMissingFromSiblings(Dictionary<string, string> programs, string programDir)
        {
            var added = new List<string>();
            if (programs == null || string.IsNullOrEmpty(programDir)) return added;
            string cur = programDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string name = Path.GetFileName(cur), parent = Path.GetDirectoryName(cur);
            if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent) || !name.StartsWith("OP", StringComparison.OrdinalIgnoreCase)) return added;
            string prefix = name.Length >= 4 ? name.Substring(0, 4) : name;   // OP40
            string[] sibs = SafeDirs(parent, prefix + "*");
            Array.Sort(sibs, StringComparer.OrdinalIgnoreCase);
            foreach (string sib in sibs)
            {
                if (string.Equals(sib.TrimEnd(Path.DirectorySeparatorChar), cur, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var kv in ReadPrograms(sib))
                    if (!programs.ContainsKey(kv.Key)) { programs[kv.Key] = kv.Value; added.Add(kv.Key); }
            }
            return added;
        }

        public static void AddSharedCycles(Dictionary<string, string> programs, string programDir)
        {
            if (programs == null || string.IsNullOrEmpty(programDir)) return;
            string[] need = { "P_G541.SPF", "P_G441.SPF" };
            bool all = true;
            foreach (string n in need) if (!programs.ContainsKey(n)) all = false;
            if (all) return;
            string top = Path.GetDirectoryName(Path.GetDirectoryName(programDir.TrimEnd(Path.DirectorySeparatorChar)));
            if (string.IsNullOrEmpty(top) || !Directory.Exists(top)) return;
            foreach (string opDir in Directory.GetDirectories(top, "HTH*_OP*"))
                foreach (string unitDir in Directory.GetDirectories(opDir))
                    foreach (string n in need)
                    {
                        string f = Path.Combine(unitDir, n);
                        if (!programs.ContainsKey(n) && File.Exists(f)) programs[n] = File.ReadAllText(f, Encoding.GetEncoding("latin1"));
                    }
        }

        private static readonly Regex ModelRx = new Regex(@"MODEL\s+(\d+)", RegexOptions.IgnoreCase);

        /// <summary>
        /// 실행할 메인 프로그램 번호. 보정 NC(O7513)의 헤더 "MODEL 13" 이 모델 번호이고, 메인은 O00{모델}(O0013)이다.
        /// 찾지 못하면 13(화성 세타3 공용 메인)을 쓴다.
        /// </summary>
        public static int MainProgram(string[] coordinateLines)
        {
            if (coordinateLines != null)
                foreach (string l in coordinateLines)
                {
                    Match m = ModelRx.Match(l ?? "");
                    if (m.Success) { int n; if (int.TryParse(m.Groups[1].Value, out n) && n > 0 && n < 100) return n; }
                }
            return 13;
        }

        /// <summary>
        /// 가공 프로그램 폴더 찾기. Config.ini [Simulation] 의 NcProgramDir(공통 상위 폴더) 아래에서 다음 순서로 찾는다.
        ///   OP40:  OP40A-2 ({공정}{열}-{호기})
        ///   OP50·60: HTH20_OP50 아래의 호기 폴더(예: 050A-1). 호기 폴더가 없으면 그 공정 폴더의 첫 호기 폴더
        /// 마지막으로 폴더 자체에 메인 프로그램이 있으면 그 폴더를 쓴다.
        /// </summary>
        public static string FindProgramDir(string root, string op, string line, string unit)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return null;
            var cand = new List<string>();
            string num = (op ?? "").Trim(), l = (line ?? "").Trim(), u = (unit ?? "").Trim();
            if (num.StartsWith("OP", StringComparison.OrdinalIgnoreCase)) num = num.Substring(2);
            string o = num.Length > 0 ? "OP" + num : "";
            // line 은 공정 번호 뒤에 열이 붙은 이름(40B). 공정 번호로 시작하면 그 뒤가 열이다.
            if (l.StartsWith("OP", StringComparison.OrdinalIgnoreCase)) l = l.Substring(2);
            string col = num.Length > 0 && l.StartsWith(num, StringComparison.Ordinal) ? l.Substring(num.Length) : l;
            if (o.Length > 0 && u.Length > 0) { cand.Add(o + col + "-" + u); cand.Add(o + "-" + u); }
            if (o.Length > 0) cand.Add(o + col);
            foreach (string c in cand)
            {
                string p = Path.Combine(root, c);
                if (Directory.Exists(p)) return p;
            }
            // Siemens: HTH20_OP50(A-1 처럼 공정 폴더 아래에 호기 폴더가 있다
            if (num.Length > 0)
            {
                foreach (string opDir in SafeDirs(root, "HTH*_" + o))
                {
                    var unitNames = new List<string>();
                    if (u.Length > 0) { unitNames.Add("0" + num.Substring(0, 1) + col + "-" + u); unitNames.Add(num + col + "-" + u); }
                    unitNames.Add("0" + num.Substring(0, 1) + col + "-1");
                    foreach (string n in unitNames)
                    {
                        string p = Path.Combine(opDir, n);
                        if (Directory.Exists(p)) return p;
                    }
                    string[] any = SafeDirs(opDir, "*");
                    if (any.Length > 0) return any[0];
                }
            }
            return File.Exists(Path.Combine(root, "0013.nc")) ? root : null;
        }

        /// <summary>
        /// 공정별 기준 프로그램 폴더(올려 주신 전체 NC 1개씩): OP40 = OP40A-2, OP50 = HTH20_OP50(A-1, OP60 = HTH20_OP600A-1.
        /// 열린 호기와 이름이 맞는 폴더가 있으면 그것을 쓰고, 없으면 이 기준 폴더로 대신한다(별도로 NC 를 불러올 필요가 없다).
        /// usedFallback 은 호기와 맞는 폴더가 없어 기준 폴더를 쓴 경우 true. 공정 폴더가 전혀 없으면 null.
        /// </summary>
        public static string FindProgramDirOrDefault(string root, string op, string line, string unit, out bool usedFallback)
        {
            usedFallback = false;
            string exact = FindProgramDir(root, op, line, unit);
            if (exact != null) return exact;
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return null;
            string num = (op ?? "").Trim();
            if (num.StartsWith("OP", StringComparison.OrdinalIgnoreCase)) num = num.Substring(2);
            if (num.Length == 0) return null;
            string o = "OP" + num;
            var cand = new List<string>();
            cand.Add(Path.Combine(root, o + "A-2"));                                   // OP40 기준
            cand.Add(Path.Combine(root, "HTH20_" + o, "0" + num.Substring(0, 1) + "A-1")); // OP50·OP60 기준
            foreach (string c in cand)
                if (Directory.Exists(c)) { usedFallback = true; return c; }
            string[] any = SafeDirs(root, o + "*");
            if (any.Length > 0) { Array.Sort(any, StringComparer.OrdinalIgnoreCase); usedFallback = true; return any[0]; }
            foreach (string opDir in SafeDirs(root, "HTH*_" + o))
            {
                string[] units = SafeDirs(opDir, "*");
                if (units.Length > 0) { Array.Sort(units, StringComparer.OrdinalIgnoreCase); usedFallback = true; return units[0]; }
            }
            return null;
        }

        private static string[] SafeDirs(string dir, string pattern)
        {
            try { return Directory.GetDirectories(dir, pattern); } catch (Exception) { return new string[0]; }
        }

        /// <summary>
        /// Siemens 메인 프로그램 이름. 모델 번호 13(TGDI)의 메인은 OP50_THETA3_TGDI(OP50), OP60_THETA3_TGDI(OP60).
        /// 모델별 이름: 11=MPI, 12=GDI, 13=TGDI, 14=THEV. 폴더에 없으면 null.
        /// </summary>
        public static string SiemensMain(string programDir, string op, int model)
        {
            if (string.IsNullOrEmpty(programDir) || !Directory.Exists(programDir)) return null;
            string o = (op ?? "").Trim();
            if (o.StartsWith("OP", StringComparison.OrdinalIgnoreCase)) o = o.Substring(2);
            string kind = model == 11 ? "MPI" : model == 12 ? "GDI" : model == 14 ? "THEV" : "TGDI";
            string name = "OP" + o + "_THETA3_" + kind;
            return File.Exists(Path.Combine(programDir, name + ".SPF")) ? name : null;
        }

        public static string Build(AlignSession s, string programDir, string title)
        {
            // 프로그램을 먼저 읽는다: 선택한 호기 폴더에 없는 파일을 다른 호기 폴더에서 채운 목록을 meta 에 담기 위해서다.
            Dictionary<string, string> progs = ReadPrograms(programDir);
            if (!s.IsFanuc) AddSharedCycles(progs, programDir);
            // 선택한 호기 폴더에 없는 프로그램은 같은 공정의 다른 호기 폴더에서 채운다(OP40). 어떤 파일을 채웠는지는 화면에 알린다.
            List<string> filled = s.IsFanuc ? FillMissingFromSiblings(progs, programDir) : new List<string>();
            var sb = new StringBuilder(1 << 16);
            sb.Append("{\"meta\":{");
            AppendKv(sb, "title", title, true);
            AppendKv(sb, "op", s.LineNumber, false);
            AppendKv(sb, "unit", s.UnitNumber, false);
            AppendKv(sb, "serial", ApplyLog.FindSn(s.OrgCoordinateLines) ?? "", false);
            AppendKv(sb, "ncFolder", string.IsNullOrEmpty(programDir) ? "" : Path.GetFileName(programDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)), false);
            AppendKv(sb, "filledFiles", string.Join(",", filled.ToArray()), false);
            sb.Append("},\"settings\":{");
            int model = MainProgram(s.OrgCoordinateLines);
            sb.Append("\"controller\":").Append(s.IsFanuc ? "\"fanuc\"" : "\"siemens\"");
            sb.Append(",\"op\":").Append(Q(s.LineNumber));
            if (s.IsFanuc) sb.Append(",\"main\":").Append(model);
            else sb.Append(",\"main\":").Append(Q(SiemensMain(programDir, s.LineNumber, model) ?? ""));
            sb.Append("},");
            sb.Append("\"programs\":{");
            bool first = true;
            foreach (var kv in progs)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(Q(kv.Key)).Append(':').Append(Q(kv.Value));
            }
            sb.Append("},\"before\":{\"c\":").Append(Q(Join(s.OrgCoordinateLines)));
            sb.Append(",\"f\":").Append(Q(Join(s.OrgFeatureLines)));
            sb.Append("},\"after\":{\"c\":").Append(Q(Join(s.ModCoordinateLines)));
            sb.Append(",\"f\":").Append(Q(Join(s.ModFeatureLines))).Append("}}");
            return sb.ToString();
        }

        private static string Join(string[] lines) { return lines == null ? "" : string.Join("\n", lines); }

        private static void AppendKv(StringBuilder sb, string k, string v, bool first)
        {
            if (!first) sb.Append(',');
            sb.Append(Q(k)).Append(':').Append(Q(v ?? ""));
        }

        /// <summary>JSON 문자열. 줄 구분 문자(U+2028/2029)와 &lt;/script 도 안전하게 만든다.</summary>
        public static string Q(string s)
        {
            if (s == null) s = "";
            var b = new StringBuilder(s.Length + 2);
            b.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': break;
                    case '\t': b.Append("\\t"); break;
                    case '<': b.Append("\\u003c"); break;
                    case '\u2028': b.Append("\\u2028"); break;
                    case '\u2029': b.Append("\\u2029"); break;
                    default:
                        if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4"));
                        else b.Append(c);
                        break;
                }
            }
            b.Append('"');
            return b.ToString();
        }
    }
}
