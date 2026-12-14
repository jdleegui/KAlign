using System;
using System.IO;
using System.Linq;
using System.Globalization;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.Tests
{
    /// <summary>--adetail 호기폴더 Config HoleChart 각도블록 축(X/Y/Z) : 각도 보정값 한 축이 어떤 측정 항목들의 평균으로 만들어졌는지 항목별로 보여 준다(읽기 전용).</summary>
    internal static class AngleDetail
    {
        public static int Run(string partDir, string cfg, string hole, string blk, string axis)
        {
            string before = Path.Combine(partDir, "보정전");
            string op = VerifyOp40.OpOf(partDir);
            var s = new AlignSession(AppConfig.Load(cfg), Path.Combine(Path.GetTempPath(), "K-align-ad-" + Guid.NewGuid().ToString("N"))) { LineNumber = op, LineName = op + "A", UnitNumber = "1" };
            s.LoadCmm(Directory.GetFiles(before, "HTH*.txt").First());
            s.LoadTranslation(VerifyFiles.Find(before, "7513", false), VerifyFiles.Find(before, "7013", false), hole);
            if (s.ApplyAxisConfig() != null) return 1;
            s.MapFeatures(); s.ComputeAngle();
            foreach (var kv in s.Angles.Pairs)
            {
                AngleGroup ag = kv.Value;
                if (ag.BlockName != blk) continue;
                int ai = axis == "X" ? 0 : axis == "Y" ? 1 : 2;
                Console.WriteLine("각도 " + blk + " 축 " + axis + "  T=" + (float.IsNaN(ag.T[ai]) ? "없음" : ag.T[ai].ToString("0.000", CultureInfo.InvariantCulture)) + "  임계 " + (s.Config.ApplyErrorAngle ? s.Config.ErrorAngleThreshold : ag.ErrorThreshold));
                float sum = 0; int n = 0;
                foreach (OperationItem it in ag.Ops)
                {
                    if (!it.CalcInAngle) continue;
                    OperationGroup g = s.Ops[it.OpName];
                    foreach (NcFeature f in g.Features)
                        foreach (CmmFeature c in f.RefCmm)
                            foreach (Measurement m in c.Measurements)
                            {
                                if (m.ParameterName != axis) continue;
                                float up = Math.Abs(m.UpperToleranceLimit); float ratio = up > 0 ? Math.Abs(m.Deviation) / up : 99f;
                                bool inErr = ag.ErrorList.Any(e => ReferenceEquals(e.Measurement, m));
                                Console.WriteLine("   {0} {1} {2}: 기준-측정 {3:0.000} 편차 {4:0.000} 상한 {5:0.000} 비 {6:0.00} {7}", it.OpName, f.Id, c.Id, m.NominalValue - m.MeasuredValue, m.Deviation, up, ratio, inErr ? "(오류목록: 제외)" : "");
                                if (!inErr) { sum += m.NominalValue - m.MeasuredValue; n++; }
                            }
                }
                Console.WriteLine("   사용 " + n + "개 평균 " + (n > 0 ? (sum / n).ToString("0.0000", CultureInfo.InvariantCulture) : "-") + " ×Rate " + s.Config.Rate + " → " + (n > 0 ? (Math.Round(sum / n, 3) * s.Config.Rate).ToString("0.0000", CultureInfo.InvariantCulture) : "-"));
            }
            return 0;
        }
    }
}
