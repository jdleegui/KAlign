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
    /// --angle 검증폴더 Config HoleChart : 각도 블록(PH1001~1009 / N1001~1009)의 정답 Δ(보정후 - 보정전)와 엔진의 각도 보정값(ag.T, 측정축 기준)을
    /// 같은 표에 놓고, 정답 Δ 가 어느 측정축·어느 부호로 나온 값인지 호기별로 보여 준다. 읽기 전용 진단 도구.
    /// 열: 호기, 각도, 측정축(X/Y/Z), 엔진 T(측정축), NC축 매핑(첫 공정), 정답 Δ(NC X/Y/Z)
    /// </summary>
    internal static class AngleProbe
    {
        static float? F(string s) { float v; return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? (float?)v : null; }

        static float[] G541(string line, bool siemens)
        {
            string t = line.Trim();
            if (siemens)
            {
                int a = t.IndexOf('('), b = t.LastIndexOf(')');
                if (a < 0 || b < a) return null;
                string[] p = t.Substring(a + 1, b - a - 1).Split(',').Select(x => x.Trim().Trim('"')).ToArray();
                if (p.Length < 7) return null;
                var r = new float[3];
                for (int i = 0; i < 3; i++) { float? v = F(p[4 + i]); if (v == null) return null; r[i] = v.Value; }
                return r;
            }
            var res = new float[3]; string[] ax = { "X", "Y", "Z" };
            for (int i = 0; i < 3; i++)
            {
                Match m = Regex.Match(t, ax[i] + "(-?[0-9]*[.]?[0-9]+)");
                res[i] = m.Success ? float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0f;
            }
            return res;
        }

        public static int Run(string root, string cfgPath, string holePath)
        {
            AppConfig cfg = AppConfig.Load(cfgPath);
            Console.WriteLine("호기 | 각도블록 | 측정축별 엔진 T | 첫공정 축설정 | 정답 Δ(NC X,Y,Z) | 엔진이 NC 에 쓰는 값(매핑만) | 정답과의 관계");
            foreach (string part in Directory.GetDirectories(root).OrderBy(x => x))
            {
                string before = Path.Combine(part, "보정전"), after = Path.Combine(part, "보정후");
                if (!Directory.Exists(before)) continue;
                string op = VerifyOp40.OpOf(part);
                string work = Path.Combine(Path.GetTempPath(), "K-align-ap-" + Guid.NewGuid().ToString("N"));
                try
                {
                    var s = new AlignSession(cfg, work) { LineNumber = op, LineName = op + "A", UnitNumber = "1" };
                    s.LoadCmm(Directory.GetFiles(before, "HTH*.txt").First());
                    s.LoadTranslation(VerifyFiles.Find(before, "7513", false), VerifyFiles.Find(before, "7013", false), holePath);
                    string err = s.ApplyAxisConfig();
                    if (err != null) { Console.WriteLine(Path.GetFileName(part) + " 축 설정 오류: " + err); continue; }
                    s.MapFeatures(); s.ComputeAngle();
                    string[] exp = VerifyOp40.Rd(VerifyFiles.Find(after, "7513", true)), org = VerifyOp40.Rd(VerifyFiles.Find(before, "7513", false));
                    foreach (var kv in s.Angles.Pairs)
                    {
                        AngleGroup ag = kv.Value;
                        if (string.IsNullOrEmpty(ag.BlockName) || ag.Ops.Count == 0) continue;
                        OperationGroup first = s.Ops[ag.Ops[0].OpName];
                        // 정답 Δ : 블록 이름 다음의 G541 줄(Fanuc 은 다음 줄, Siemens 는 MSG 다음 줄)
                        float[] eo = null, ee = null;
                        for (int i = 0; i < org.Length && i < exp.Length; i++)
                        {
                            if (!org[i].Trim().StartsWith(ag.BlockName)) continue;
                            int j = s.IsFanuc ? i + 1 : i + 2;
                            if (j < org.Length) { eo = G541(org[j], !s.IsFanuc); ee = G541(exp[j], !s.IsFanuc); }
                            break;
                        }
                        if (eo == null || ee == null) continue;
                        float[] d = { ee[0] - eo[0], ee[1] - eo[1], ee[2] - eo[2] };
                        // 엔진이 NC 에 쓰는 값(원본 규칙: 매핑만 적용, Invert 미적용)
                        float[] w = { float.NaN, float.NaN, float.NaN };
                        for (int i = 0; i < 3; i++)
                        {
                            if (float.IsNaN(ag.T[i])) continue;
                            switch (first.AxisMap[i])
                            {
                                case Axis.X: w[0] = ag.T[i]; break; case Axis.MinusX: w[0] = -ag.T[i]; break;
                                case Axis.Y: w[1] = ag.T[i]; break; case Axis.MinusY: w[1] = -ag.T[i]; break;
                                case Axis.Z: w[2] = ag.T[i]; break; case Axis.MinusZ: w[2] = -ag.T[i]; break;
                            }
                        }
                        var rel = new List<string>();
                        string[] nm = { "X", "Y", "Z" };
                        for (int k = 0; k < 3; k++)
                        {
                            if (Math.Abs(d[k]) < 0.0005f && float.IsNaN(w[k])) continue;
                            if (float.IsNaN(w[k])) { rel.Add(nm[k] + ":엔진없음"); continue; }
                            if (Math.Abs(d[k] - w[k]) < 0.0011f) rel.Add(nm[k] + ":일치");
                            else if (Math.Abs(d[k] + w[k]) < 0.0011f) rel.Add(nm[k] + ":부호반대");
                            else rel.Add(nm[k] + ":값다름");
                        }
                        string inv = string.Join(",", first.Invert.Select(b => b ? "T" : "F"));
                        string map = string.Join(",", first.AxisMap.Select(a => a.ToString()));
                        Console.WriteLine(string.Format("{0} | {1} {2} | T={3} | {4} inv={5} | Δ=({6}) | w=({7}) | {8}",
                            Path.GetFileName(part), ag.BlockName, kv.Key,
                            string.Join(",", ag.T.Select(v => float.IsNaN(v) ? "-" : v.ToString("0.000", CultureInfo.InvariantCulture))),
                            map, inv,
                            string.Join(",", d.Select(v => v.ToString("0.000", CultureInfo.InvariantCulture))),
                            string.Join(",", w.Select(v => float.IsNaN(v) ? "-" : v.ToString("0.000", CultureInfo.InvariantCulture))),
                            string.Join(" ", rel)));
                    }
                }
                catch (Exception ex) { Console.WriteLine(Path.GetFileName(part) + " 오류: " + ex.Message); }
                finally { try { Directory.Delete(work, true); } catch { } }
            }
            return 0;
        }
    }
}
