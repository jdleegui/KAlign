using System;
using System.Globalization;
using System.IO;
using System.Linq;
using KAlign.Core.Config;
using KAlign.Core.Engine;

namespace KAlign.Tests
{
    /// <summary>개발용: 한 케이스의 각도·공정 보정값과 NC 줄을 덤프한다. --dump &lt;케이스폴더&gt; &lt;Config&gt; &lt;HoleChart&gt;</summary>
    internal static class DumpOp40
    {
        private static string F(float x) { return float.IsNaN(x) ? "None" : Math.Round(x, 5).ToString("0.#####", CultureInfo.InvariantCulture); }

        public static int Run(string dir, string cfgPath, string holePath)
        {
            string before = Path.Combine(dir, "보정전");
            string coord = Directory.GetFiles(before, "*7513*").First(), feat = Directory.GetFiles(before, "*7013*").First();
            string cmm = Directory.GetFiles(before, "HTH*.txt").First();
            var s = new AlignSession(AppConfig.Load(cfgPath), Path.Combine(Path.GetTempPath(), "K-align-dump-" + Guid.NewGuid().ToString("N"))) { LineNumber = "40" };
            s.LoadCmm(cmm); s.LoadTranslation(coord, feat, holePath);
            s.ApplyAxisConfig(); s.MapFeatures();
            s.ComputeAngle();
            Console.WriteLine("== angle");
            foreach (string l in s.ModCoordinateLines) if (l.StartsWith("G541")) Console.WriteLine(l.Trim());
            s.MarkFeatureTargets(); s.ComputeOperation();
            Console.WriteLine("== operation");
            foreach (string l in s.ModCoordinateLines) if (l.StartsWith("G541")) Console.WriteLine(l.Trim());
            Console.WriteLine("각도 T: " + string.Join(", ", s.Angles.Pairs.Select(kv => kv.Key + ":[" + string.Join(",", kv.Value.T.Select(F)) + "]")));
            Console.WriteLine("공정 T: " + string.Join(", ", s.Ops.Pairs.Where(kv => kv.Value.T.Any(x => !float.IsNaN(x))).Select(kv => kv.Key + ":[" + string.Join(",", kv.Value.T.Select(F)) + "]")));
            return 0;
        }
    }
}
