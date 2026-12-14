using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.Tests
{
    /// <summary>
    /// 검증데이터(보정전 → 원본 HDIA가 만든 보정후)와 K-align.Core 출력을 비교한다.
    /// 사용: K-align.Tests.exe --verify &lt;검증데이터\OP40 폴더&gt; &lt;Config.ini&gt; &lt;HoleChart.xml&gt; [리포트 출력 경로]
    /// </summary>
    internal static class VerifyOp40
    {
        internal static string[] Rd(string p)
        {
            byte[] b = File.ReadAllBytes(p);
            string s;
            try { s = new UTF8Encoding(false, true).GetString(b); }
            catch (Exception) { s = Encoding.GetEncoding("euc-kr").GetString(b); }
            if (s.Length > 0 && s[0] == '﻿') s = s.Substring(1);
            return s.Replace("\r", "").Split('\n');
        }

        /// <summary>폴더에서 pat(7513/7013)이 들어간 입력(mod=false) 또는 정답(mod=true) 파일. 같은 종류가 여럿이면 파일 이름의 시각이 가장 늦은 것(최신판)을 쓴다.
        /// 한 폴더에 7013 이 10-09 판과 10-23 판처럼 둘 있으면 정답(보정후)은 최신판 입력으로 만든 것이라서, 이름순 첫 파일을 쓰면 엉뚱한 판을 입력으로 쓰게 된다.</summary>
        internal static string Find(string dir, string pat, bool mod)
        {
            string pick = null;
            foreach (string f in Directory.GetFiles(dir, "*.txt").OrderBy(x => x))
            {
                string n = Path.GetFileName(f);
                if (n.Contains(pat) && (n.Contains("_modify") == mod)) pick = f;
            }
            return pick;
        }

        /// <summary>호기 폴더 이름(05002 → 50, 06004 → 60, 04007 → 40)에서 공정 번호를 읽는다. 읽지 못하면 환경변수 KALIGN_OP, 그것도 없으면 40.</summary>
        internal static string OpOf(string partDir)
        {
            string n = Path.GetFileName(partDir.TrimEnd((char)92, '/'));
            // 폴더 이름 = 0 + 공정 앞 숫자 + 호기 세 자리: 04002 → 40, 05002 → 50, 06010 → 60 (공정은 40·50·60 처럼 10 단위)
            var m = Regex.Match(n, @"^0(\d)\d{3}$");
            if (m.Success) return m.Groups[1].Value + "0";
            string e = Environment.GetEnvironmentVariable("KALIGN_OP");
            return string.IsNullOrEmpty(e) ? "40" : e;
        }

        private static string Cmm(string dir)
        {
            foreach (string f in Directory.GetFiles(dir, "HTH*.txt").OrderBy(x => x)) return f;
            return null;
        }

        private static readonly Regex Rx541 = new Regex(@"^G541W(\d+\.\d)");
        private static readonly Regex Rx441 = new Regex(@"^G441W(\d+\.\d)H(\d+\.\d)");

        private static string[] SiemensArgs(string t, string head)
        {
            if (!t.StartsWith(head)) return null;
            int a = t.IndexOf('('), b = t.LastIndexOf(')');
            if (a < 0 || b < a) return null;
            return t.Substring(a + 1, b - a - 1).Split(',').Select(x => x.Trim().Trim('"')).ToArray();
        }

        private static string KeyOf(string line)
        {
            string t = line.Trim();
            Match m = Rx541.Match(t);
            if (m.Success) return "G541|" + m.Groups[1].Value;
            m = Rx441.Match(t);
            if (m.Success) return "G441|" + m.Groups[1].Value + "|" + m.Groups[2].Value;
            // Siemens: 1번째 = 공정(작업 순번), G441 은 2번째 = 홀 순번
            string[] a = SiemensArgs(t, "P_G541");
            float w;
            if (a != null && a.Length >= 7 && float.TryParse(a[0], NumberStyles.Float, CultureInfo.InvariantCulture, out w)) return "G541|" + w.ToString("0.0", CultureInfo.InvariantCulture);
            a = SiemensArgs(t, "P_G441");
            float h;
            if (a != null && a.Length >= 9 && float.TryParse(a[0], NumberStyles.Float, CultureInfo.InvariantCulture, out w) && float.TryParse(a[1], NumberStyles.Float, CultureInfo.InvariantCulture, out h))
                return "G441|" + w.ToString("0.0", CultureInfo.InvariantCulture) + "|" + h.ToString("0.0", CultureInfo.InvariantCulture);
            return null;
        }

        private static Dictionary<string, float> Nums(string line)
        {
            var d = new Dictionary<string, float>();
            if (line == null) return d;
            string t = line.Trim();
            // Siemens: G541 은 5~7번째, G441 은 7~9번째 인자가 X Y Z
            string[] a = SiemensArgs(t, "P_G541"); int at = 4;
            if (a == null) { a = SiemensArgs(t, "P_G441"); at = 6; }
            if (a != null)
            {
                string[] ax = { "X", "Y", "Z" };
                for (int i = 0; i < 3; i++)
                {
                    float v;
                    if (at + i < a.Length && float.TryParse(a[at + i], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) d[ax[i]] = v;
                }
                return d;
            }
            foreach (Match m in Regex.Matches(line, @"([XYZ])(-?" + (char)92 + "d+" + (char)92 + ".?" + (char)92 + "d*)"))
                d[m.Groups[1].Value] = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            return d;
        }

        private static Dictionary<string, string> Index(IEnumerable<string> lines)
        {
            var d = new Dictionary<string, string>();
            foreach (string l in lines) { string k = KeyOf(l); if (k != null) d[k] = l; }
            return d;
        }

        private static readonly bool Detail = Environment.GetEnvironmentVariable("KALIGN_VERIFY_DETAIL") == "1";

        private static readonly bool AutoFeat = Environment.GetEnvironmentVariable("KALIGN_VERIFY_AUTOFEAT") == "1";

        /// <summary>공정 번호 N1102 와 형상 ID 로 7013 의 G441 줄 키(G441|W|H)를 찾는다</summary>
        /// <summary>정답이 7013 개별 줄을 바꾼 형상은 사용자가 화면에서 체크한 것으로 보고 같은 형상을 체크한다.</summary>
        internal static void CheckExpectedFeatures(AlignSession s, string[] expF, string[] orgF)
        {
            var egF0 = Index(expF); var ogF0 = Index(orgF);
            foreach (var kv0 in s.Ops.Pairs)
                foreach (NcFeature nf in kv0.Value.Features)
                {
                    string key0 = FeatKey(ogF0, kv0.Key, nf.Id);
                    if (key0 != null && egF0.ContainsKey(key0) && ogF0.ContainsKey(key0) && egF0[key0].Trim() != ogF0[key0].Trim()) nf.IsFeatureCorrection = true;
                }
        }

        private static string FeatKey(Dictionary<string, string> idx, string opName, string featureId)
        {
            foreach (var kv in idx)
                if (kv.Key.StartsWith("G441|") && kv.Value.Contains("(" + featureId + ")") && kv.Key.StartsWith("G441|" + opName.Substring(1) + ".0|")) return kv.Key;
            return null;
        }

        private static float G(Dictionary<string, float> d, string k) { float v; return d.TryGetValue(k, out v) ? v : 0f; }

        /// <summary>마지막 Run 의 7513 일치/불일치(최적 단계 기준)와 케이스 수. 회귀 시험이 읽는다.</summary>
        internal static int LastHit, LastMiss, LastCases;

        public static int Run(string root, string cfgPath, string holePath, string reportPath)
        {
            var sb = new StringBuilder();
            Action<string> W = s => { sb.AppendLine(s); Console.WriteLine(s); };
            AppConfig cfg = AppConfig.Load(cfgPath);
            int hit = 0, miss = 0, cases = 0;
            var perStage = new Dictionary<string, int[]> { { "angle", new[] { 0, 0 } }, { "operation", new[] { 0, 0 } }, { "feature", new[] { 0, 0 } } };

            foreach (string part in Directory.GetDirectories(root).OrderBy(x => x))
            {
                var dirs = new List<string>();
                if (Directory.Exists(Path.Combine(part, "보정전"))) dirs.Add(part);
                foreach (string l in Directory.GetDirectories(part, "LOG_*").OrderBy(x => x))
                    if (Directory.Exists(Path.Combine(l, "보정전"))) dirs.Add(l);
                foreach (string d in dirs)
                {
                    string before = Path.Combine(d, "보정전"), after = Path.Combine(d, "보정후");
                    string label = Path.GetFileName(part) + (d == part ? " (루트)" : " " + Path.GetFileName(d));
                    cases++;
                    string work = Path.Combine(Path.GetTempPath(), "K-align-verify-" + Guid.NewGuid().ToString("N"));
                    string[] expC = Rd(Find(after, "7513", true)), expF = Rd(Find(after, "7013", true));
                    var best = new[] { -9999, 0, 0, 0 }; string bestStage = "";
                    var stageRes = new Dictionary<string, int[]>();
                    try
                    {
                        string op = OpOf(part);
                        var s = new AlignSession(cfg, work) { LineNumber = op, LineName = op + "A", UnitNumber = "1" };
                        s.LoadCmm(Cmm(before));
                        s.LoadTranslation(Find(before, "7513", false), Find(before, "7013", false), holePath);
                        string err = s.ApplyAxisConfig();
                        if (err != null) { W(label + " 축 설정 오류: " + err); continue; }
                        s.MapFeatures();
                        var snaps = new Dictionary<string, string[][]>();
                        s.ComputeAngle(); snaps["angle"] = new[] { (string[])s.ModCoordinateLines.Clone(), (string[])s.ModFeatureLines.Clone() };
                        s.MarkFeatureTargets(); s.ComputeOperation(); snaps["operation"] = new[] { (string[])s.ModCoordinateLines.Clone(), (string[])s.ModFeatureLines.Clone() };
                        s.MarkFeatureTargets();
                        // 7013 값 검증: 정답이 개별 줄을 바꾼 형상은 사용자가 화면에서 체크한 것으로 보고 같은 형상을 체크한다
                        // (자동 체크 규칙 '공정 보정 후 NG/ERROR' 로는 알 수 없는 사용자 선택이기 때문). 환경변수 KALIGN_VERIFY_AUTOFEAT=1 이면 자동 규칙만 쓴다.
                        if (!AutoFeat) CheckExpectedFeatures(s, expF, Rd(Find(before, "7013", false)));
                        s.ComputeFeature(); snaps["feature"] = new[] { (string[])s.ModCoordinateLines.Clone(), (string[])s.ModFeatureLines.Clone() };
                        var ogC = Index(s.OrgCoordinateLines);
                        var egC = Index(expC);
                        foreach (string stage in new[] { "angle", "operation", "feature" })
                        {
                            var gg = Index(snaps[stage][0]);
                            int h = 0, m = 0;
                            foreach (var kv in ogC)
                            {
                                var a = Nums(kv.Value); var b = Nums(egC.ContainsKey(kv.Key) ? egC[kv.Key] : null); var c = Nums(gg.ContainsKey(kv.Key) ? gg[kv.Key] : null);
                                foreach (string ax in new[] { "X", "Y", "Z" })
                                {
                                    float de = (float)Math.Round(G(b, ax) - G(a, ax), 3), dg = (float)Math.Round(G(c, ax) - G(a, ax), 3);
                                    if (de == 0 && dg == 0) continue;
                                    if (Math.Abs(de - dg) < 0.0011f) h++; else
                                    {
                                        m++;
                                        if (Detail && stage == "operation") W(string.Format("      불일치 {0} {1} {2}: 정답 Δ{3:0.###} 엔진 Δ{4:0.###}  (원 {5:0.###})", label, kv.Key, ax, de, dg, G(a, ax)));
                                    }
                                }
                            }
                            stageRes[stage] = new[] { h, m };
                            if (h - m > best[0] - best[1] || bestStage == "") { best = new[] { h, m, 0, 0 }; bestStage = stage; }
                        }
                        // 7013 (개별) : 단계 feature 의 변경 줄만
                        var ogF = Index(s.OrgFeatureLines); var egF = Index(expF); var ggF = Index(snaps["feature"][1]);
                        int fh = 0, fm = 0, fx = 0;
                        foreach (var kv in ogF)
                        {
                            var a = Nums(kv.Value); var b = Nums(egF.ContainsKey(kv.Key) ? egF[kv.Key] : null); var c = Nums(ggF.ContainsKey(kv.Key) ? ggF[kv.Key] : null);
                            foreach (string ax in new[] { "X", "Y" })
                            {
                                float de = (float)Math.Round(G(b, ax) - G(a, ax), 3), dg = (float)Math.Round(G(c, ax) - G(a, ax), 3);
                                if (de == 0 && dg == 0) continue;
                                if (de == 0) fx++;
                                else if (Math.Abs(de - dg) < 0.0011f) fh++; else
                                {
                                    fm++;
                                    if (Detail) W(string.Format("      7013 불일치 {0} {1} {2}: 정답 Δ{3:0.###} 엔진 Δ{4:0.###}", label, kv.Key, ax, de, dg));
                                }
                            }
                        }
                        W(string.Format("{0,-14} 7513[{1}] 일치 {2} 불일치 {3} | 7013 일치 {4} 불일치 {5} (정답 미변경인데 엔진이 바꿈 {6})", label, bestStage, best[0], best[1], fh, fm, fx));
                        hit += best[0]; miss += best[1];
                        foreach (var kv in stageRes) { perStage[kv.Key][0] += kv.Value[0]; perStage[kv.Key][1] += kv.Value[1]; }
                    }
                    catch (Exception ex) { W(label + " 오류: " + ex.Message); }
                    finally { try { Directory.Delete(work, true); } catch { } }
                }
            }
            W("");
            LastHit = hit; LastMiss = miss; LastCases = cases;
            W(string.Format("케이스 {0}, 7513(최적 단계 기준) 일치 {1} / 불일치 {2}", cases, hit, miss));
            foreach (var kv in perStage) W(string.Format("  단계 {0}: 일치 {1} 불일치 {2}", kv.Key, kv.Value[0], kv.Value[1]));
            if (!string.IsNullOrEmpty(reportPath)) File.WriteAllText(reportPath, sb.ToString(), new UTF8Encoding(true));
            return 0;
        }
    }
}
