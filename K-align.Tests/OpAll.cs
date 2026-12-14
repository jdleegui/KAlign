using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.Tests
{
    /// <summary>
    /// --opall 검증폴더 Config HoleChart : 호기마다 모든 공정 블록의 (엔진 공정값, 정답 Δ, 공정 단계 대상 여부, 측정 항목 수, 상한 대비 최대 편차)를 한 표로 낸다(읽기 전용).
    /// 정답이 공정 블록을 바꾼 경우와 바꾸지 않은 경우를 가르는 조건을 찾는 데 쓴다.
    /// </summary>
    internal static class OpAll
    {
        static float[] G541(string line)
        {
            int a = line.IndexOf('('), b = line.LastIndexOf(')');
            if (a < 0 || b < a) return null;
            string[] p = line.Substring(a + 1, b - a - 1).Split(',').Select(x => x.Trim().Trim('"')).ToArray();
            if (p.Length < 7) return null;
            var r = new float[3];
            for (int i = 0; i < 3; i++) { float v; if (!float.TryParse(p[4 + i], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return null; r[i] = v; }
            return r;
        }

        public static int Run(string root, string cfgPath, string holePath)
        {
            AppConfig cfg = AppConfig.Load(cfgPath);
            Console.WriteLine("호기|공정|각도|정답이 바꿨나|정답Δ(NC)|엔진T(측정)|대상|측정수|최대비|각도후 NG수");
            foreach (string part in Directory.GetDirectories(root).OrderBy(x => x))
            {
                string before = Path.Combine(part, "보정전"), after = Path.Combine(part, "보정후");
                if (!Directory.Exists(before)) continue;
                string op = VerifyOp40.OpOf(part);
                var s = new AlignSession(cfg, Path.Combine(Path.GetTempPath(), "K-align-oa-" + Guid.NewGuid().ToString("N"))) { LineNumber = op, LineName = op + "A", UnitNumber = "1" };
                s.LoadCmm(Directory.GetFiles(before, "HTH*.txt").First());
                s.LoadTranslation(VerifyFiles.Find(before, "7513", false), VerifyFiles.Find(before, "7013", false), holePath);
                if (s.ApplyAxisConfig() != null) continue;
                s.MapFeatures(); s.ComputeAngle(); s.MarkFeatureTargets(); s.ComputeOperation();
                string[] org = VerifyOp40.Rd(VerifyFiles.Find(before, "7513", false)), exp = VerifyOp40.Rd(VerifyFiles.Find(after, "7513", true));
                foreach (var kv in s.Ops.Pairs)
                {
                    OperationGroup g = kv.Value;
                    int bi = -1; for (int i = 0; i < org.Length; i++) if (org[i].Trim().StartsWith(kv.Key + ":")) { bi = i; break; }
                    float[] d = null;
                    if (bi >= 0)
                        for (int j = bi; j < Math.Min(org.Length, bi + 6) && j < exp.Length; j++)
                            if (org[j].TrimStart().StartsWith("P_G541")) { float[] eb = G541(org[j]), ea = G541(exp[j]); if (eb != null && ea != null) d = new[] { ea[0] - eb[0], ea[1] - eb[1], ea[2] - eb[2] }; break; }
                    if (d == null) continue;
                    bool changed = d.Any(v => Math.Abs(v) > 0.0005f);
                    int n = 0; float maxRatio = 0; int ngc = 0;
                    foreach (NcFeature f in g.Features)
                        foreach (CmmFeature c in f.RefCmm)
                            foreach (Measurement m in c.Measurements)
                            {
                                if (m.ParameterName != "X" && m.ParameterName != "Y" && m.ParameterName != "Z") continue;
                                n++; float up = Math.Abs(m.UpperToleranceLimit); if (up > 0) { float r = Math.Abs(m.Deviation) / up; if (r > maxRatio) maxRatio = r; }
                            }
                    foreach (NcFeature f in g.Features) foreach (CorrectedResult r in f.Results) if (!r.Ok) ngc++;
                    AngleGroup ag = null; if (!string.IsNullOrEmpty(g.AngleKey)) s.Angles.TryGet(g.AngleKey, out ag);
                    bool target = ag == null || ag.IsCalcInOperation(kv.Key);
                    Console.WriteLine("{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8:0.00}|{9}", Path.GetFileName(part), kv.Key, g.AngleKey, changed ? "변경" : "-",
                        string.Join(",", d.Select(v => v.ToString("0.000", CultureInfo.InvariantCulture))),
                        string.Join(",", g.T.Select(v => float.IsNaN(v) ? "-" : v.ToString("0.000", CultureInfo.InvariantCulture))), target ? "O" : "x", n, maxRatio, ngc);
                }
            }
            return 0;
        }
    }
}
