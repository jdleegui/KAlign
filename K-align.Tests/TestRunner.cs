using System;
using System.Collections.Generic;
using System.Linq;

namespace KAlign.Tests
{
    /// <summary>외부 패키지 없이 쓰는 간단한 시험 실행기. 종료 코드 0 = 모두 통과.</summary>
    internal static class TestRunner
    {
        private static int _pass, _fail;
        private static readonly List<string> Failures = new List<string>();

        public static void Check(bool cond, string name, string detail = null)
        {
            if (cond) { _pass++; Console.WriteLine("  PASS  " + name); }
            else
            {
                _fail++;
                string m = "  FAIL  " + name + (detail != null ? "  -> " + detail : "");
                Failures.Add(m);
                Console.WriteLine(m);
            }
        }

        public static void Equal<T>(T expected, T actual, string name)
        {
            bool ok = EqualityComparer<T>.Default.Equals(expected, actual);
            Check(ok, name, ok ? null : "기대 " + expected + " / 실제 " + actual);
        }

        public static void Near(float expected, float actual, float tol, string name)
        {
            bool ok = (float.IsNaN(expected) && float.IsNaN(actual)) || Math.Abs(expected - actual) <= tol;
            Check(ok, name, ok ? null : "기대 " + expected.ToString("0.0000") + " / 실제 " + actual.ToString("0.0000"));
        }

        public static void Section(string title) { Console.WriteLine(); Console.WriteLine("[" + title + "]"); }

        private static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            if (args.Length >= 4 && args[0] == "--verify") return VerifyOp40.Run(args[1], args[2], args[3], args.Length > 4 ? args[4] : null);
            if (args.Length >= 5 && args[0] == "--files") return VerifyFiles.Run(args[1], args[2], args[3], args[4]);
            if (args.Length >= 8 && args[0] == "--hdiacmp") return HdiaCompareDump.Run(args[1], args[2], args[3], args[4], args[5], args[6], args[7], args.Length > 8 ? args[8] : null);
            if (args.Length >= 5 && args[0] == "--feat") return DumpFeature.Run(args[1], args[2], args[3], args[4]);
            if (args.Length >= 4 && args[0] == "--dump") return DumpOp40.Run(args[1], args[2], args[3]);
            if (args.Length >= 4 && args[0] == "--opall") return OpAll.Run(args[1], args[2], args[3]);
            if (args.Length >= 5 && args[0] == "--odetail") return OpDetail.Run(args[1], args[2], args[3], args[4]);
            if (args.Length >= 6 && args[0] == "--adetail") return AngleDetail.Run(args[1], args[2], args[3], args[4], args[5]);
            if (args.Length >= 4 && args[0] == "--map") return MapProbe.Run(args[1], args[2], args[3], args.Length > 4 ? args[4] : null);
            if (args.Length >= 4 && args[0] == "--anglecv") return AngleCv.Run(args[1], args[2], args[3]);
            if (args.Length >= 4 && args[0] == "--opfit") return OpFit.Run(args[1], args[2], args[3], args.Length > 4 ? args[4] : null);
            if (args.Length >= 4 && args[0] == "--angle") return AngleProbe.Run(args[1], args[2], args[3]);
            if (args.Length >= 3 && args[0] == "--trace") return TraceTool.Run(args[1], args[2], args.Skip(3).ToArray());
            try
            {
                UnitTests.Run();
                SampleTests.Run();
                ApplyLogTests.Run(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestData"));
                SkipSaveTests.Run(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "K-align.App", "Config.ini"), System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestData", "HoleChart.xml"));
                GoldenDataTests.Run();
                SimulationPayloadTests.Run(System.IO.Path.GetFullPath(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..")));
                TransferTests.Run();
                ServerTests.Run();
                PartTraceTests.Run(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestData"));
            }
            catch (Exception ex)
            {
                _fail++;
                Console.WriteLine("  FAIL  예외: " + ex);
            }
            Console.WriteLine();
            Console.WriteLine("합계: 통과 " + _pass + ", 실패 " + _fail);
            foreach (string f in Failures) Console.WriteLine(f);
            return _fail == 0 ? 0 : 1;
        }
    }
}
