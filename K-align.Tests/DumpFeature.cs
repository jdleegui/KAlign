using System;
using System.IO;
using System.Linq;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.Tests
{
    /// <summary>개발용: 개별 형상 후보의 판정을 덤프한다. --feat &lt;케이스폴더&gt; &lt;Config&gt; &lt;HoleChart&gt; &lt;형상ID,형상ID…&gt;</summary>
    internal static class DumpFeature
    {
        public static int Run(string dir, string cfgPath, string holePath, string ids)
        {
            string before = Path.Combine(dir, "보정전");
            string coord = Directory.GetFiles(before, "*7513*").First(), feat = Directory.GetFiles(before, "*7013*").First();
            string cmm = Directory.GetFiles(before, "HTH*.txt").First();
            var s = new AlignSession(AppConfig.Load(cfgPath), Path.Combine(Path.GetTempPath(), "K-align-feat-" + Guid.NewGuid().ToString("N"))) { LineNumber = "40" };
            s.LoadCmm(cmm); s.LoadTranslation(coord, feat, holePath);
            s.ApplyAxisConfig(); s.MapFeatures();
            s.ComputeAngle(); s.MarkFeatureTargets(); s.ComputeOperation(); s.MarkFeatureTargets();
            var want = ids.Split(',');
            foreach (var kv in s.Ops.Pairs)
                foreach (NcFeature f in kv.Value.Features)
                {
                    if (!want.Contains(f.Id)) continue;
                    Console.WriteLine(kv.Key + " " + f.Id + " 개별대상=" + f.IsFeatureCorrection + " 측정=" + f.RefCmm.Count + " 오류목록=" + f.ErrorList.Count);
                    foreach (CorrectedResult r in f.Results)
                        Console.WriteLine("     " + r.ParameterName + " 측정 " + r.MeasuredValue + " 기준 " + r.NominalValue + " 보정후편차 " + r.CorrectedDeviation + " 판정값 " + r.CorrectedResultValue + " Ok=" + r.Ok + " 각도 " + r.TranslationAngle + " 공정 " + r.Translation1st);
                }
            return 0;
        }
    }
}
