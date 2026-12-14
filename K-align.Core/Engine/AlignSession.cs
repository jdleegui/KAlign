using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using KAlign.Core.Cmm;
using KAlign.Core.Common;
using KAlign.Core.Config;
using KAlign.Core.Model;

namespace KAlign.Core.Engine
{
    /// <summary>
    /// 한 번의 보정 작업(측정 파일 + 보정 NC 2개)을 담는 세션. 원본의 정적 클래스(clsNCData 등)를 캡슐화했다.
    /// 규칙은 설계서 4~6장을 따르며, 파일은 부분 클래스로 나뉜다:
    ///   AlignSession.cs        상태·로드·그룹 구성
    ///   AlignSession.Match.cs  매핑
    ///   AlignSession.Compute.cs 각도/공정/개별 계산·판정
    ///   AlignSession.Write.cs  NC 기록·저장
    /// </summary>
    public partial class AlignSession
    {
        public readonly AppConfig Config;
        public string LineNumber = "40";   // 공정 번호(40/50/60) = Config 축 섹션 이름, HoleChart 의 OP 번호
        public string LineName = "";       // 공정 + 열 (예 40A)
        public string UnitNumber = "";     // 가공기 번호

        public CmmReader.Result Cmm = new CmmReader.Result();
        public readonly OrderedMap<OperationGroup> Ops = new OrderedMap<OperationGroup>();
        public readonly OrderedMap<AngleGroup> Angles = new OrderedMap<AngleGroup>();
        public readonly Dictionary<string, List<HoleChartItem>> HoleChart = new Dictionary<string, List<HoleChartItem>>();

        public bool IsFanuc = true;
        public string WorkDir;
        public string CmmCopyPath = "";
        public string CoordinatePath = "";     // 작업 폴더로 복사된 좌표계 파일
        public string FeaturePath = "";        // 작업 폴더로 복사된 개별 형상 파일
        public Encoding CoordinateEncoding = Encoding.ASCII, FeatureEncoding = Encoding.ASCII;

        public int Total, Ng, Error;
        /// <summary>매핑 직후의 전체 측정 형상 수와 "보정 전 측정" 불량 수(원본 HDIA TotalcomputedCount, OrgNGcomputedCount). 서버 전송에 쓴다.
        /// 불량은 X/Y/Z 측정 중 결과 값이 0 이 아닌 측정 개수다(형상 개수가 아니다. 원본과 같은 방식).</summary>
        public int MapTotal, OrgNg;
        /// <summary>"최종 측정 전송" 중인가: 보정하지 않고 지금 측정 결과만 서버에 보낸다(원본 IsClickedFinalSendButton).</summary>
        public bool FinalSendMode;
        public readonly List<string> NgGroups = new List<string>();
        public string MeasuredTime = "";
        public int ComputeStep;                // 0 없음, 1 각도, 2 공정, 3 개별
        public bool IsSaved;

        public event Action<string> LogMessage;
        public readonly List<string> LogLines = new List<string>();
        public string MatchingReport = "";

        public AlignSession(AppConfig config, string workDir)
        {
            Config = config;
            WorkDir = workDir;
        }

        public void Log(string msg)
        {
            LogLines.Add(msg);
            Action<string> h = LogMessage;
            if (h != null) h(msg);
        }

        // ------------------------------------------------------------------ 로드
        public void LoadCmm(string path)
        {
            if (!File.Exists(path)) { Log("파일이 존재하지 않습니다: " + path); return; }
            Directory.CreateDirectory(WorkDir);
            CmmCopyPath = Path.Combine(WorkDir, Path.GetFileName(path));
            File.Copy(path, CmmCopyPath, true);
            Cmm = CmmReader.Load(CmmCopyPath);
            Log(Path.GetFileName(path) + " 파일이 모두 로드되었습니다.");
        }

        /// <summary>좌표계(O7513)·개별 형상(O7013) 파일을 작업 폴더로 복사하고 그룹을 구성한다.</summary>
        public void LoadTranslation(string coordinatePath, string featurePath, string holeChartXml = null)
        {
            ClearAll();
            if (!File.Exists(coordinatePath)) { Log("좌표 보정 파일이 존재하지 않습니다: " + coordinatePath); return; }
            if (!File.Exists(featurePath)) { Log("개별 형상 보정 파일이 존재하지 않습니다: " + featurePath); return; }
            Directory.CreateDirectory(WorkDir);
            CoordinatePath = Path.Combine(WorkDir, Path.GetFileName(coordinatePath));
            File.Copy(coordinatePath, CoordinatePath, true);
            CoordinateEncoding = Util.DetectEncoding(CoordinatePath);
            FeaturePath = Path.Combine(WorkDir, Path.GetFileName(featurePath));
            File.Copy(featurePath, FeaturePath, true);
            FeatureEncoding = Util.DetectEncoding(FeaturePath);

            string[] featLines = Util.ReadLines(FeaturePath, FeatureEncoding);
            string[] coordLines = Util.ReadLines(CoordinatePath, CoordinateEncoding);
            IsFanuc = DetectFanuc(featLines);
            CreateOperationGroups(featLines, coordLines);
            CreateAngleGroups(coordLines);
            List<string> skip = ApplySkipSaveConfig();
            if (skip.Count > 0) Log("Config.ini 설정으로 저장에서 제외한 공정: " + string.Join(", ", skip.ToArray()));
            if (holeChartXml != null) LoadHoleChart(holeChartXml);
            Log(coordinatePath + " 파일이 모두 로드되었습니다.");
            Log(featurePath + " 파일이 모두 로드되었습니다.");
        }

        private void ClearAll()
        {
            Ops.Clear(); Angles.Clear(); HoleChart.Clear();
            Total = Ng = Error = 0; NgGroups.Clear();
            MapTotal = OrgNg = 0; FinalSendMode = false;
            ComputeStep = 0; IsSaved = false;
        }

        /// <summary>처음 나오는 N#### / PH####: 줄로 방언을 판정. 없으면 Fanuc.</summary>
        public static bool DetectFanuc(IEnumerable<string> lines)
        {
            foreach (string l in lines)
            {
                if (string.IsNullOrWhiteSpace(l)) continue;
                string s = l.TrimStart();
                if (Regex.IsMatch(s, @"^N\d+")) return true;
                if (Regex.IsMatch(s, @"^PH\d+:")) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ 공정 그룹 헤더
        private static void AddGroupInfo(string line, OperationGroup g)
        {
            if (string.IsNullOrEmpty(line)) return;
            int a = line.IndexOf('('), b = line.LastIndexOf(')');
            if (a < 0 || b <= a) return;
            string[] arr = line.Substring(a + 1, b - a - 1).Replace("\"", "").Split(',');
            if (arr.Length == 0) return;
            string t0 = arr[0].Trim();
            if (t0.Length == 0) return;
            string[] w = t0.Split(' ');
            if (w.Length == 0) return;
            g.CuttingNo = w[0];
            for (int i = 1; i < w.Length; i++)
            {
                if (g.MachiningType.Length > 0) g.MachiningType += " ";
                g.MachiningType += w[i];
            }
            if (arr.Length >= 2) g.Diameter = arr[1].Trim();
            string last = arr[arr.Length - 1].Trim();
            if (last.Length >= 2)
            {
                char c = last[0];
                string v = last.Substring(1);
                if (c == 'A') g.AngleA = v;
                else if (c == 'B') g.AngleB = v;
            }
        }

        private void CreateOperationGroups(string[] feat, string[] coord)
        {
            string cur = null;
            var rxGroup = new Regex(@"^(N\d+)\s*\(\s*T");
            string fKey = Config.Get("Output", "Fanuc_FeatureCoordinateName", "G441");
            string sKey = Config.Get("Output", "Siemens_FeatureCoordinateName", "P_G441");
            string gKey = Config.Get("Output", "Siemens_GroupCoordinateName", "P_G541");
            // 원본 v21 은 \b 라서 'G441W1102.0…'(공백 없는 형식)을 읽지 못한다. 검증 데이터가 이 형식이라 숫자만 아니면 허용한다.
            var rxFanucFeat = new Regex("^" + Regex.Escape(fKey) + @"(?![0-9]).*\(\s*([^)]+)\s*\)$", RegexOptions.IgnoreCase);
            var rxSiemFeat = new Regex("^" + Regex.Escape(sKey) + @"\b.*;\s*(.+)$", RegexOptions.IgnoreCase);
            var rxPh = new Regex(@"\b(PH\d+):");
            var rxE = new Regex(@"E([-+]?[0-9]*\.?[0-9]+)");

            int i = 0;
            while (i < feat.Length)
            {
                string line = feat[i++];
                string s = line.Trim();
                if (IsFanuc)
                {
                    Match m = rxGroup.Match(s);
                    if (m.Success)
                    {
                        cur = m.Groups[1].Value;
                        var g = new OperationGroup { Key = cur };
                        AddGroupInfo(line, g);
                        Ops.Add(cur, g);
                        continue;
                    }
                    Match mf = rxFanucFeat.Match(s);
                    if (!mf.Success) continue;
                    var f = new NcFeature { Id = mf.Groups[1].Value };
                    OperationGroup og;
                    if (!string.IsNullOrEmpty(cur) && Ops.TryGet(cur, out og))
                    {
                        Match e = rxE.Match(line);
                        if (e.Success) f.ErrorThreshold = Util.ParseFloat(e.Groups[1].Value);
                        og.Features.Add(f);
                    }
                }
                else
                {
                    Match mp = rxPh.Match(s);
                    if (mp.Success)
                    {
                        string nxt = i < feat.Length ? feat[i++] : null;
                        if (!string.IsNullOrEmpty(nxt) && nxt.Trim().StartsWith("MSG", StringComparison.OrdinalIgnoreCase))
                        {
                            cur = mp.Groups[1].Value;
                            var g = new OperationGroup { Key = cur };
                            AddGroupInfo(nxt, g);
                            Ops.Add(cur, g);
                            continue;
                        }
                    }
                    Match ms = rxSiemFeat.Match(s);
                    if (ms.Success)
                    {
                        // 주석이 "CUT LOT N0;0.762" 처럼 ';' 로 값을 더 붙인 줄은 원본 HDIA(Build 26)도 마지막 ';' 뒤(0.762)를 형상 이름으로 읽는다.
                        // 그래서 원본에서는 이 형상이 측정과 연결되지 않고(PH1209), 보정 대상에서도 빠진다. 같은 결과를 내려고 K-align 도 같은 방식으로 읽는다.
                        // (예전에는 보조 규칙이 켜져 있으면 첫 ';' 뒤만 이름으로 읽어 연결했지만, 원본과 달라 3자 비교에서 어긋났다.)
                        string featId = ms.Groups[1].Value;
                        var f = new NcFeature { Id = featId };
                        OperationGroup og;
                        if (!string.IsNullOrEmpty(cur) && Ops.TryGet(cur, out og))
                        {
                            string[] arr = line.Split(',');
                            f.ErrorThreshold = Util.ParseFloat(arr[3]);
                            og.Features.Add(f);
                        }
                    }
                }
            }

            // 좌표계 파일에서 공정 임계(E)
            i = 0;
            while (i < coord.Length)
            {
                string line = coord[i++];
                string s = line.Trim();
                if (IsFanuc)
                {
                    Match m = rxGroup.Match(s);
                    if (!m.Success) continue;
                    cur = m.Groups[1].Value;
                    if (i < coord.Length)
                    {
                        string nxt = coord[i++];
                        Match e = rxE.Match(nxt);
                        OperationGroup og;
                        if (e.Success && Ops.TryGet(cur, out og)) og.ErrorThreshold = Util.ParseFloat(e.Groups[1].Value);
                    }
                }
                else
                {
                    Match m = rxPh.Match(s);
                    if (!m.Success) continue;
                    string nxt = i < coord.Length ? coord[i++] : null;
                    if (string.IsNullOrEmpty(nxt) || !nxt.Trim().StartsWith("MSG", StringComparison.OrdinalIgnoreCase)) continue;
                    cur = m.Groups[1].Value;
                    OperationGroup og;
                    if (Ops.TryGet(cur, out og))
                    {
                        string nn = i < coord.Length ? coord[i++] : null;
                        if (!string.IsNullOrEmpty(nn) && nn.StartsWith(gKey))
                        {
                            string[] arr = nn.Split(',');
                            og.ErrorThreshold = Util.ParseFloat(arr[1]);
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ 각도 그룹
        private void CreateAngleGroups(string[] coord)
        {
            if (Ops.Count == 0) return;
            Angles.Clear();
            foreach (KeyValuePair<string, OperationGroup> kv in Ops.Pairs)
            {
                OperationGroup g = kv.Value;
                string key = string.IsNullOrEmpty(g.AngleB) ? g.AngleA : g.AngleB; // 원본: B 우선
                if (string.IsNullOrEmpty(key)) continue;
                AngleGroup ag;
                if (!Angles.TryGet(key, out ag)) { ag = new AngleGroup(); Angles.Add(key, ag); }
                ag.Ops.Add(new OperationItem { OpName = kv.Key });
            }
            AssignAngleBlocks(coord);
        }

        private string FindAngleBlockName(string line)
        {
            string pre = IsFanuc ? "N" : "PH";
            if (!line.StartsWith(pre)) return null;
            int lo = Config.AngleWriteStart, hi = Config.AngleWriteEnd;
            Match m = Regex.Match(line, @"^(N|PH)(\d+)");
            if (!m.Success) return null;
            int n = int.Parse(m.Groups[2].Value);
            return (n >= lo && n <= hi) ? m.Value : null;
        }

        private void AssignAngleBlocks(string[] coord)
        {
            int i = 0;
            while (i < coord.Length)
            {
                string line = coord[i++];
                string name = FindAngleBlockName(line);
                if (string.IsNullOrEmpty(name)) continue;
                string src;
                if (IsFanuc)
                {
                    src = line;
                    int a = src.IndexOf('('), b = src.IndexOf(')');
                    if (a < 0 || b <= a) continue;
                    src = src.Substring(a + 1, b - a - 1);
                }
                else
                {
                    string nxt = i < coord.Length ? coord[i++] : null;
                    if (string.IsNullOrEmpty(nxt)) continue;
                    string t = nxt.TrimStart();
                    if (!t.StartsWith("MSG(") && !t.StartsWith("MSG (")) continue;
                    int a = t.IndexOf('('), b = t.IndexOf(')');
                    if (a < 0 || b <= a) continue;
                    src = t.Substring(a + 1, b - a - 1).Replace("\"", "");
                }
                string[] arr = src.Split(',');
                if (arr.Length >= 3 && !arr[1].Trim().ToUpper().Contains("SPARE OFFSET"))
                {
                    string k = arr[2].Trim();
                    if (k.Length < 1) continue;
                    k = k.Substring(1);
                    AngleGroup ag;
                    if (Angles.TryGet(k, out ag)) ag.BlockName = name;
                }
            }
        }

        // ------------------------------------------------------------------ HoleChart.xml
        public void LoadHoleChart(string xmlPath)
        {
            HoleChart.Clear();
            if (!File.Exists(xmlPath)) { Log(xmlPath + " 파일을 찾을 수 없어 Hole Chart를 적용할 수 없습니다."); return; }
            var doc = new XmlDocument();
            doc.Load(xmlPath);
            string xp = "/HoleChart/OP" + LineNumber;
            XmlNode node = doc.SelectSingleNode(xp);
            if (node == null) { Log(xp + " Node를 찾을 수 없습니다."); return; }
            foreach (XmlNode child in node.ChildNodes)
            {
                if (child.NodeType != XmlNodeType.Element) continue;
                XmlNodeList items = child.SelectNodes("ITEM");
                if (items.Count <= 0) continue;
                var list = new List<HoleChartItem>();
                foreach (XmlNode it in items)
                {
                    var h = new HoleChartItem();
                    h.HoleName = it.Attributes["HOLE"] != null ? it.Attributes["HOLE"].Value : "";
                    h.TopPriorityTool = it.Attributes["TOP_PRIORITY"] != null ? it.Attributes["TOP_PRIORITY"].Value : "";
                    string tl = it.Attributes["TOOL_LIST"] != null ? it.Attributes["TOOL_LIST"].Value : "";
                    foreach (string t in tl.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) h.ToolList.Add(t.Trim());
                    list.Add(h);
                }
                HoleChart[child.Name.Substring(1)] = list;
            }
        }

        /// <summary>화면의 공정 체크리스트 문구: {공정}_{가공방법}[_{홀이름}[*]] (CombineOPNameHoleChart)</summary>
        public string CombineOpName(string opName, string machiningType, string angle, string toolName)
        {
            string text = opName + "_" + machiningType;
            List<HoleChartItem> list;
            if (angle != null && HoleChart.TryGetValue(angle, out list))
            {
                foreach (HoleChartItem item in list)
                {
                    if (item.ToolList.Contains(toolName))
                    {
                        text += "_" + item.HoleName;
                        if (toolName == item.TopPriorityTool) text += "*";
                    }
                }
            }
            return text;
        }

        // ------------------------------------------------------------------ 축 설정 적용 (WorkMenu_Main.btnMatching_Click 앞부분)
        /// <summary>모든 공정에 Config 축 매핑을 적용. 실패하면 메시지를 돌려주고 중단(앞서 적용된 것은 유지, 원본과 동일). 성공이면 null.</summary>
        public string ApplyAxisConfig()
        {
            foreach (KeyValuePair<string, OperationGroup> kv in Ops.Pairs)
            {
                AppConfig.AxisSpec spec;
                string err = Config.TryGetAxisSpec(LineNumber, kv.Key, out spec);
                if (err != null) return err;
                kv.Value.AxisMap = spec.Map;
                kv.Value.Invert = spec.Invert;
            }
            return ApplyAngleAxisConfig();
        }

        /// <summary>
        /// 저장 제외 설정. Config 의 [공정] 에 "SKIP_SAVE_PH1152 = True" 같은 줄이 있으면 그 공정 블록은 NC 에 쓰지 않는다
        /// (원본 HDIA 의 보정후 파일에서 이 공정이 바뀌지 않았다 — 사용자가 저장 대상에서 뺀 것으로 보인다).
        /// 화면의 "저장 항목 설정"에서 바꾼 값은 이 함수가 다음에 불릴 때(데이터를 다시 열 때) 설정값으로 되돌아간다.
        /// 반환: 적용한 공정 블록 이름 목록. 이름이 공정에 없거나 값이 True/False 가 아니면 Log 로 알리고 무시한다.
        /// </summary>
        public List<string> ApplySkipSaveConfig()
        {
            var skipped = new List<string>();
            Dictionary<string, string> sec;
            if (!Config.Sections.TryGetValue(LineNumber ?? "", out sec)) return skipped;
            foreach (KeyValuePair<string, string> kv in sec)
            {
                if (!kv.Key.StartsWith("SKIP_SAVE_", StringComparison.OrdinalIgnoreCase)) continue;
                string name = kv.Key.Substring("SKIP_SAVE_".Length).Trim();
                bool on;
                if (!bool.TryParse(kv.Value.Trim(), out on)) { Log("Config.ini 의 " + kv.Key + " 값이 True/False 가 아닙니다: " + kv.Value); continue; }
                // 이 호기 NC 에 없는 공정은 조용히 무시(호기마다 NC 가 다를 수 있다). 이름은 대소문자를 가리지 않는다.
                string real = null;
                foreach (string k in Ops.Keys) if (string.Equals(k, name, StringComparison.OrdinalIgnoreCase)) { real = k; break; }
                if (real == null) continue;
                if (on) { Ops[real].IsSave = false; skipped.Add(real); }
            }
            return skipped;
        }

        /// <summary>Config 의 [공정] 에 "ANGLE_PH1004 = -Y,Z,-X" 같은 줄이 있으면 그 각도 블록은 이 매핑으로 쓴다(앞 3칸만 사용, 부호 반전 칸은 무시).
        /// 블록 이름은 각도 블록 이름(BlockName)이다. 형식이 틀리면 메시지를 돌려준다.</summary>
        public string ApplyAngleAxisConfig()
        {
            foreach (AngleGroup ag in Angles.Values)
            {
                ag.AxisMap = null;
                if (string.IsNullOrEmpty(ag.BlockName)) continue;
                string v = Config.Get(LineNumber, "ANGLE_" + ag.BlockName);
                if (v == null) continue;
                string[] a = v.Split(',');
                if (a.Length < 3) return string.Format("Config.ini 의 ANGLE_{0} 축 설정이 올바르지 않습니다.", ag.BlockName);
                var map = new Axis[3];
                for (int i = 0; i < 3; i++)
                {
                    switch (a[i].Trim())
                    {
                        case "X": map[i] = Axis.X; break;
                        case "-X": map[i] = Axis.MinusX; break;
                        case "Y": map[i] = Axis.Y; break;
                        case "-Y": map[i] = Axis.MinusY; break;
                        case "Z": map[i] = Axis.Z; break;
                        case "-Z": map[i] = Axis.MinusZ; break;
                        default: return string.Format("Config.ini 의 ANGLE_{0} 축 설정이 올바르지 않습니다. ({1})", ag.BlockName, a[i].Trim());
                    }
                }
                if (Util.HasDuplicateIgnoringSign(a[0].Trim(), a[1].Trim(), a[2].Trim())) return string.Format("Config.ini 의 ANGLE_{0} 에 중복된 축이 있습니다.", ag.BlockName);
                ag.AxisMap = map;
            }
            return null;
        }
    }
}
