using System;
using System.IO;
using System.Linq;
using System.Globalization;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.Tests
{
    /// <summary>--odetail 호기폴더 Config HoleChart 공정블록 : 공정 단계가 그 블록의 각 축 값을 어떤 측정으로 만들었는지(필터, +/- 선택, 최소비율) 단계별로 보여 준다(읽기 전용).</summary>
    internal static class OpDetail
    {
        public static int Run(string partDir, string cfg, string hole, string opName)
        {
            string before = Path.Combine(partDir, "보정전");
            string op = VerifyOp40.OpOf(partDir);
            var s = new AlignSession(AppConfig.Load(cfg), Path.Combine(Path.GetTempPath(), "K-align-od-" + Guid.NewGuid().ToString("N"))) { LineNumber = op, LineName = op + "A", UnitNumber = "1" };
            s.LoadCmm(Directory.GetFiles(before, "HTH*.txt").First());
            s.LoadTranslation(VerifyFiles.Find(before, "7513", false), VerifyFiles.Find(before, "7013", false), hole);
            if (s.ApplyAxisConfig() != null) return 1;
            s.MapFeatures(); s.ComputeAngle(); s.MarkFeatureTargets();
            OperationGroup g = s.Ops[opName];
            string ak = g.AngleKey; AngleGroup ag = null; if (!string.IsNullOrEmpty(ak)) s.Angles.TryGet(ak, out ag);
            Console.WriteLine("공정 " + opName + " 각도 " + ak + " 각도T(측정축 X,Y,Z)=" + (ag == null ? "-" : string.Join(",", ag.T.Select(v => float.IsNaN(v) ? "-" : v.ToString("0.000", CultureInfo.InvariantCulture)))) + "  이 공정이 각도 후 공정 계산 대상=" + (ag == null ? "(각도 없음)" : ag.IsCalcInOperation(opName).ToString()));
            foreach (string axn in new[] { "X", "Y", "Z" })
            {
                foreach (NcFeature f in g.Features)
                    foreach (CmmFeature c in f.RefCmm)
                        foreach (Measurement m in c.Measurements)
                            if (m.ParameterName == axn)
                            {
                                float up = Math.Abs(m.UpperToleranceLimit), ratio = up > 0 ? Math.Abs(m.Deviation) / up : 99f;
                                Console.WriteLine("   {0} {1} {2}: 기준-측정 {3:0.000} 편차 {4:0.000} 상한 {5:0.000} 비 {6:0.00}", axn, f.Id, c.Id, m.NominalValue - m.MeasuredValue, m.Deviation, up, ratio);
                            }
            }
            s.ComputeOperation();
            Console.WriteLine("엔진 공정 T(측정축 X,Y,Z) = " + string.Join(",", g.T.Select(v => float.IsNaN(v) ? "-" : v.ToString("0.000", CultureInfo.InvariantCulture))));
            return 0;
        }
    }
}
