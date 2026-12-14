using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.Tests
{
    /// <summary>
    /// --anglecv 검증폴더 Config HoleChart : 각도 블록 전용 축 설정(ANGLE_…)의 교차검증.
    /// 호기 하나를 빼고 나머지 호기로 각도 블록마다 축 설정(순열 6 x 부호 8)을 고른 뒤, 빠진 호기의 정답 Δ 와 엔진 값이 맞는지 센다.
    /// 같은 자료로 고르고 같은 자료로 평가하는 착시를 막는다. Config 파일은 바꾸지 않는다.
    /// </summary>
    internal static class AngleCv
    {
        class Row { public string Unit; public float[] T; public float[] D; }

        static float? F(string s) { float v; return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? (float?)v : null; }

        static float[] G541(string line, bool siemens)
        {
            string t = line.Trim();
            if (!siemens)
            {
                var r = new float[3]; string[] ax = { "X", "Y", "Z" };
                for (int i = 0; i < 3; i++) { Match m = Regex.Match(t, ax[i] + "(-?[0-9]*[.]?[0-9]+)"); r[i] = m.Success ? float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0f; }
                return r;
            }
            int a = t.IndexOf('('), b = t.LastIndexOf(')');
            if (a < 0 || b < a) return null;
            string[] p = t.Substring(a + 1, b - a - 1).Split(',').Select(x => x.Trim().Trim('"')).ToArray();
            if (p.Length < 7) return null;
            var res = new float[3];
            for (int i = 0; i < 3; i++) { float? v = F(p[4 + i]); if (v == null) return null; res[i] = v.Value; }
            return res;
        }

        static readonly int[][] Perms = { new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } };

        static int Score(int[] perm, int[] sg, IEnumerable<Row> rows, out int tot)
        {
            int ok = 0; tot = 0;
            foreach (Row r in rows)
                for (int i = 0; i < 3; i++)
                {
                    if (float.IsNaN(r.T[i])) continue;
                    tot++;
                    if (Math.Abs(r.D[perm[i]] - sg[i] * r.T[i]) < 0.0011f) ok++;
                }
            return ok;
        }

        public static int Run(string root, string cfgPath, string holePath)
        {
            AppConfig cfg = AppConfig.Load(cfgPath);
            var byBlk = new Dictionary<string, List<Row>>();
            var cur = new Dictionary<string, Axis[]>();
            foreach (string part in Directory.GetDirectories(root).OrderBy(x => x))
            {
                string before = Path.Combine(part, "보정전"), after = Path.Combine(part, "보정후");
                if (!Directory.Exists(before)) continue;
                string op = VerifyOp40.OpOf(part);
                string work = Path.Combine(Path.GetTempPath(), "K-align-acv-" + Guid.NewGuid().ToString("N"));
                try
                {
                    var s = new AlignSession(cfg, work) { LineNumber = op, LineName = op + "A", UnitNumber = "1" };
                    s.LoadCmm(Directory.GetFiles(before, "HTH*.txt").First());
                    s.LoadTranslation(VerifyFiles.Find(before, "7513", false), VerifyFiles.Find(before, "7013", false), holePath);
                    if (s.ApplyAxisConfig() != null) continue;
                    s.MapFeatures(); s.ComputeAngle();
                    string[] exp = VerifyOp40.Rd(VerifyFiles.Find(after, "7513", true)), org = VerifyOp40.Rd(VerifyFiles.Find(before, "7513", false));
                    foreach (var kv in s.Angles.Pairs)
                    {
                        AngleGroup ag = kv.Value;
                        if (string.IsNullOrEmpty(ag.BlockName) || ag.Ops.Count == 0) continue;
                        int bi = -1; for (int i = 0; i < org.Length; i++) if (org[i].Trim().StartsWith(ag.BlockName)) { bi = i; break; }
                        if (bi < 0) continue;
                        int gi = s.IsFanuc ? bi + 1 : bi + 2;
                        if (gi >= org.Length || gi >= exp.Length) continue;
                        float[] eb = G541(org[gi], !s.IsFanuc), ea = G541(exp[gi], !s.IsFanuc);
                        if (eb == null || ea == null) continue;
                        if (!byBlk.ContainsKey(ag.BlockName)) byBlk[ag.BlockName] = new List<Row>();
                        byBlk[ag.BlockName].Add(new Row { Unit = Path.GetFileName(part), T = (float[])ag.T.Clone(), D = new[] { ea[0] - eb[0], ea[1] - eb[1], ea[2] - eb[2] } });
                        cur[ag.BlockName] = s.Ops[ag.Ops[0].OpName].AxisMap;
                    }
                }
                finally { try { Directory.Delete(work, true); } catch { } }
            }
            Console.WriteLine("각도 블록 | 호기 수 | 현재 설정 | 교차검증 선택 | 전체 선택");
            int sumCur = 0, sumCv = 0, sumAll = 0, sumTot = 0;
            foreach (var kv in byBlk.OrderBy(x => x.Key))
            {
                List<Row> rows = kv.Value; var units = rows.Select(r => r.Unit).Distinct().ToList();
                if (units.Count < 3) continue;
                Axis[] ca = cur[kv.Key];
                int[] cperm = ca.Select(a => a == Axis.X || a == Axis.MinusX ? 0 : a == Axis.Y || a == Axis.MinusY ? 1 : 2).ToArray();
                int[] csg = ca.Select(a => a == Axis.MinusX || a == Axis.MinusY || a == Axis.MinusZ ? -1 : 1).ToArray();
                int t0; int cs = Score(cperm, csg, rows, out t0);
                // 교차검증
                int cv = 0, tt = 0;
                foreach (string u in units)
                {
                    var train = rows.Where(r => r.Unit != u).ToList(); var test = rows.Where(r => r.Unit == u).ToList();
                    int bestOk = -1, bestClose = -1; int[] bp = null, bs = null;
                    foreach (int[] p in Perms)
                        for (int bits = 0; bits < 8; bits++)
                        {
                            int[] sg = { (bits & 1) != 0 ? -1 : 1, (bits & 2) != 0 ? -1 : 1, (bits & 4) != 0 ? -1 : 1 };
                            int tr; int ok = Score(p, sg, train, out tr);
                            int close = (p[0] == cperm[0] ? 1 : 0) + (p[1] == cperm[1] ? 1 : 0) + (p[2] == cperm[2] ? 1 : 0) + (sg[0] == csg[0] ? 1 : 0) + (sg[1] == csg[1] ? 1 : 0) + (sg[2] == csg[2] ? 1 : 0);
                            if (ok > bestOk || (ok == bestOk && close > bestClose)) { bestOk = ok; bestClose = close; bp = p; bs = sg; }
                        }
                    int tt1; cv += Score(bp, bs, test, out tt1); tt += tt1;
                }
                int ba = -1, bc = -1; int[] ap = null, asg = null;
                foreach (int[] p in Perms)
                    for (int bits = 0; bits < 8; bits++)
                    {
                        int[] sg = { (bits & 1) != 0 ? -1 : 1, (bits & 2) != 0 ? -1 : 1, (bits & 4) != 0 ? -1 : 1 };
                        int tr; int ok = Score(p, sg, rows, out tr);
                        int close = (p[0] == cperm[0] ? 1 : 0) + (p[1] == cperm[1] ? 1 : 0) + (p[2] == cperm[2] ? 1 : 0) + (sg[0] == csg[0] ? 1 : 0) + (sg[1] == csg[1] ? 1 : 0) + (sg[2] == csg[2] ? 1 : 0);
                        if (ok > ba || (ok == ba && close > bc)) { ba = ok; bc = close; ap = p; asg = sg; }
                    }
                Func<int[], int[], string> name = (p, sg) => string.Join(",", Enumerable.Range(0, 3).Select(i => (sg[i] < 0 ? "-" : "") + "XYZ"[p[i]]));
                Console.WriteLine("  {0} | {1} | {2} 맞은 {3}/{4} | 교차검증 {5}/{6} | 전체 {7}/{4}  ({8})", kv.Key, units.Count, name(cperm, csg), cs, t0, cv, tt, ba, name(ap, asg));
                sumCur += cs; sumCv += cv; sumAll += ba; sumTot += t0;
            }
            Console.WriteLine("합계: 현재 {0} / 교차검증 {1} / 전체 선택 {2} (비교한 값 {3})", sumCur, sumCv, sumAll, sumTot);
            return 0;
        }
    }
}
