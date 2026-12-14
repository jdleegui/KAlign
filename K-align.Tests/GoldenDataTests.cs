using System;
using System.IO;

namespace KAlign.Tests
{
    /// <summary>
    /// 현장 검증데이터(TestData\검증데이터\OP40|OP50|OP60: 보정전 입력 → 원본 HDIA 가 만든 보정후 정답)로 하는 회귀 시험.
    /// 기준 수치는 2026-12-07 에 확인한 결과이며, 계산 규칙이나 Config 를 바꿔 수치가 달라지면 이유를 확인한 뒤 갱신한다.
    /// 데이터 폴더가 없으면 건너뛴다.
    /// </summary>
    internal static class GoldenDataTests
    {
        /// <summary>시험 실행 폴더(bin\x86\Release)에서 저장소 루트까지 올라간다.</summary>
        private static string RepoRoot()
        {
            return Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", ".."));
        }

        /// <summary>검증 명령은 진행 상황을 콘솔에 많이 쓰므로 시험 중에는 출력을 버린다.</summary>
        private static void Quiet(Action run)
        {
            TextWriter keep = Console.Out;
            try { Console.SetOut(TextWriter.Null); run(); }
            finally { Console.SetOut(keep); }
        }

        public static void Run()
        {
            string repo = RepoRoot();
            string data = Path.Combine(repo, "TestData", "검증데이터");
            string verifyCfg = Path.Combine(repo, "TestData", "Config.op40_verify.ini");
            string appCfg = Path.Combine(repo, "K-align.App", "Config.ini");
            string chart = Path.Combine(repo, "K-align.App", "HoleChart.xml");
            TestRunner.Section("현장 검증데이터 회귀 (TestData/검증데이터)");
            if (!Directory.Exists(data) || !File.Exists(appCfg) || !File.Exists(chart)) { TestRunner.Check(true, "(검증데이터 폴더가 없어 건너뜀)"); return; }

            string work = Path.Combine(Path.GetTempPath(), "K-align-golden-" + Guid.NewGuid().ToString("N"));
            try
            {
                // OP40: 정답에 맞춰 정한 검증 Config(축 설정 6줄이 앱 Config 와 다름) 로 전부 일치해야 한다.
                Quiet(() => VerifyOp40.Run(Path.Combine(data, "OP40"), verifyCfg, chart, null));
                TestRunner.Check(VerifyOp40.LastCases == 13, "OP40 케이스 13개", "실제 " + VerifyOp40.LastCases);
                TestRunner.Check(VerifyOp40.LastHit == 191 && VerifyOp40.LastMiss == 0, "OP40 7513 값 191/191 일치(검증 Config)", VerifyOp40.LastHit + "/" + VerifyOp40.LastMiss);
                Quiet(() => VerifyFiles.Run(Path.Combine(data, "OP40"), verifyCfg, chart, Path.Combine(work, "f40")));
                TestRunner.Check(VerifyFiles.LastFiles == 26 && VerifyFiles.LastSame == 26 && VerifyFiles.LastDiffLines == 0, "OP40 저장 파일 26/26 바이트까지 같음", VerifyFiles.LastSame + "/" + VerifyFiles.LastFiles);

                // OP60: 현재 앱 Config 그대로 전부 일치해야 한다.
                Quiet(() => VerifyOp40.Run(Path.Combine(data, "OP60"), appCfg, chart, null));
                TestRunner.Check(VerifyOp40.LastCases == 10, "OP60 케이스 10개", "실제 " + VerifyOp40.LastCases);
                TestRunner.Check(VerifyOp40.LastHit == 60 && VerifyOp40.LastMiss == 0, "OP60 7513 값 60/60 일치(앱 Config)", VerifyOp40.LastHit + "/" + VerifyOp40.LastMiss);
                Quiet(() => VerifyFiles.Run(Path.Combine(data, "OP60"), appCfg, chart, Path.Combine(work, "f60")));
                TestRunner.Check(VerifyFiles.LastFiles == 20 && VerifyFiles.LastSame == 20 && VerifyFiles.LastDiffLines == 0, "OP60 저장 파일 20/20 바이트까지 같음", VerifyFiles.LastSame + "/" + VerifyFiles.LastFiles);

                // OP50: 알려진 불일치(PH1007 의 Z 부호, 호기 3개 × 루트/LOG 사본 = 6건)만 남는다. 더 늘어나면 안 된다.
                Quiet(() => VerifyOp40.Run(Path.Combine(data, "OP50"), appCfg, chart, null));
                TestRunner.Check(VerifyOp40.LastCases == 11, "OP50 케이스 11개", "실제 " + VerifyOp40.LastCases);
                TestRunner.Check(VerifyOp40.LastHit >= 274 && VerifyOp40.LastMiss <= 6, "OP50 7513 값 274/280 이상(알려진 PH1007 Z 부호 6건만 불일치)", VerifyOp40.LastHit + "/" + VerifyOp40.LastMiss);
                Quiet(() => VerifyFiles.Run(Path.Combine(data, "OP50"), appCfg, chart, Path.Combine(work, "f50")));
                TestRunner.Check(VerifyFiles.LastFiles == 22 && VerifyFiles.LastSame >= 16 && VerifyFiles.LastDiffLines <= 6, "OP50 저장 파일 22개 중 16개 이상 같음, 다른 줄 6줄 이하", VerifyFiles.LastSame + "/" + VerifyFiles.LastFiles + ", 다른 줄 " + VerifyFiles.LastDiffLines);
            }
            finally { try { Directory.Delete(work, true); } catch { } }
        }
    }
}
