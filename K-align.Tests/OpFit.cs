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
    /// --opfit 검증폴더 Config HoleChart : 공정 블록(예 PH1151)별로 축 설정 48가지(측정축 순열 6 x 부호 반전 8)를 하나씩 바꿔
    /// 실제 엔진(각도→공정)으로 계산하고, 그 블록의 7513 G541 줄이 정답(보정후)과 일치하는 값의 수를 센다.
    /// 출력 줄: "CUR 그룹 설정" 과 "OPFIT 호기 그룹 순열 부호 맞은수 전체수". 분석은 fitop.py 가 한다. 읽기 전용(Config 파일을 바꾸지 않는다).
    /// </summary>
    internal static class OpFit
    {
        static readonly string[][] Perms = { new[] { "X", "Y", "Z" }, new[] { "X", "Z", "Y" }, new[] { "Y", "X", "Z" }, new[] { "Y", "Z", "X" }, new[] { "Z", "X", "Y" }, new[] { "Z", "Y", "X" } };

        static float[] G541(string line, bool siemens)
        {
            string t = line.Trim();
            if (!siemens)
            {
                var r = new float[3]; string[] ax = { "X", "Y", "Z" };
                for (int i = 0; i < 3; i++)
                {
                    Match m = Regex.Match(t, ax[i] + "(-?[0-9]*[.]?[0-9]+)");
                    r[i] = m.Success ? float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0f;
                }
                return r;
            }
            int a = t.IndexOf('('), b = t.LastIndexOf(')');
            if (a < 0 || b < a) return null;
            string[] p = t.Substring(a + 1, b - a - 1).Split(',').Select(x => x.Trim().Trim('"')).ToArray();
            if (p.Length < 7) return null;
            var res = new float[3];
            for (int i = 0; i < 3; i++) { float v; if (!float.TryParse(p[4 + i], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return null; res[i] = v; }
            return res;
        }

        public static int Run(string root, string cfgPath, string holePath, string only)
        {
            string text = File.ReadAllText(cfgPath);
            AppConfig baseCfg = AppConfig.Parse(text);
            foreach (string part in Directory.GetDirectories(root).OrderBy(x => x))
            {
                string before = Path.Combine(part, "보정전"), after = Path.Combine(part, "보정후");
                if (!Directory.Exists(before)) continue;
                string unit = Path.GetFileName(part), op = VerifyOp40.OpOf(part);
                string m7513 = VerifyFiles.Find(before, "7513", false), m7013 = VerifyFiles.Find(before, "7013", false), e7513 = VerifyFiles.Find(after, "7513", true);
                if (m7513 == null || m7013 == null || e7513 == null) continue;
                string[] org = VerifyOp40.Rd(m7513), exp = VerifyOp40.Rd(e7513);
                string cmm = Directory.GetFiles(before, "HTH*.txt").FirstOrDefault();
                if (cmm == null) continue;
                // 이 호기의 공정 블록 이름
                var s0 = new AlignSession(baseCfg, Path.Combine(Path.GetTempPath(), "K-align-of-" + Guid.NewGuid().ToString("N"))) { LineNumber = op, LineName = op + "A", UnitNumber = "1" };
                s0.LoadCmm(cmm); s0.LoadTranslation(m7513, m7013, holePath);
                bool siemens = !s0.IsFanuc;
                var groups = s0.Ops.Pairs.Select(kv => kv.Key).ToList();
                if (!string.IsNullOrEmpty(only)) groups = groups.Where(g => g == only).ToList();
                foreach (string g in groups)
                {
                    string curSpec = baseCfg.Get(op, g);
                    if (curSpec == null) continue;
                    // 정답에서 이 블록의 G541 줄이 바뀌었는가(바뀌지 않은 블록은 축 설정을 가를 수 없다)
                    int bi = -1;
                    for (int i = 0; i < org.Length; i++) if (org[i].Trim().StartsWith(g + ":") || (siemens ? false : org[i].Trim().StartsWith(g + "("))) { bi = i; break; }
                    if (bi < 0) continue;
                    int gi = -1;
                    for (int i = bi; i < Math.Min(org.Length, bi + 6); i++) if (org[i].TrimStart().StartsWith(siemens ? "P_G541" : "G541")) { gi = i; break; }
                    if (gi < 0 || gi >= exp.Length) continue;
                    float[] eb = G541(org[gi], siemens), ea = G541(exp[gi], siemens);
                    if (eb == null || ea == null) continue;
                    bool changed = Math.Abs(ea[0] - eb[0]) > 0.0005f || Math.Abs(ea[1] - eb[1]) > 0.0005f || Math.Abs(ea[2] - eb[2]) > 0.0005f;
                    Console.WriteLine("CUR " + g + " " + curSpec.Replace(' ', '_'));
                    var cands = new List<Tuple<string, string, string>>();   // (perm, signs, 설정문자열)
                    cands.Add(Tuple.Create("cur", "cur", curSpec));
                    foreach (var perm in Perms)
                        for (int bits = 0; bits < 8; bits++)
                        {
                            string spec = perm[0] + "," + perm[1] + "," + perm[2] + "," + ((bits & 1) != 0 ? "True" : "False") + "," + ((bits & 2) != 0 ? "True" : "False") + "," + ((bits & 4) != 0 ? "True" : "False");
                            cands.Add(Tuple.Create(string.Join("", perm), Convert.ToString(bits, 2).PadLeft(3, '0'), spec));
                        }
                    foreach (var c in cands)
                    {
                        // 이 블록 하나만 후보 설정으로 바꾼 Config
                        AppConfig cfg = AppConfig.Parse(text);
                        cfg.Sections[op][g] = c.Item3;
                        int ok = 0, tot = 0;
                        string work = Path.Combine(Path.GetTempPath(), "K-align-of-" + Guid.NewGuid().ToString("N"));
                        try
                        {
                            var s = new AlignSession(cfg, work) { LineNumber = op, LineName = op + "A", UnitNumber = "1" };
                            s.LoadCmm(cmm); s.LoadTranslation(m7513, m7013, holePath);
                            if (s.ApplyAxisConfig() != null) continue;
                            s.MapFeatures(); s.ComputeAngle(); s.MarkFeatureTargets(); s.ComputeOperation();
                            string[] cur = s.ModCoordinateLines;
                            if (gi < cur.Length)
                            {
                                float[] ec = G541(cur[gi], siemens);
                                if (ec != null)
                                    for (int k = 0; k < 3; k++)
                                    {
                                        float d = ea[k] - eb[k];
                                        if (!changed && Math.Abs(ec[k] - eb[k]) < 0.0005f) continue;   // 정답 무변화 + 엔진도 무변화 → 비교 대상 아님
                                        tot++;
                                        if (Math.Abs((ec[k] - eb[k]) - d) < 0.0011f) ok++;
                                    }
                            }
                        }
                        catch { }
                        finally { try { Directory.Delete(work, true); } catch { } }
                        Console.WriteLine("OPFIT " + unit + " " + g + " " + c.Item1 + " " + c.Item2 + " " + ok + " " + tot);
                    }
                }
            }
            return 0;
        }
    }
}
