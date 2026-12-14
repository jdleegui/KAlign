using System;
using System.IO;
using System.Linq;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.Tests
{
    /// <summary>
    /// 저장 제외 설정(SKIP_SAVE_PHxxxx)을 앱 Config.ini 로 실제 OP50 NC 에 적용했을 때의 동작 시험.
    /// OP50 호기 폴더(TestData\검증데이터)가 있을 때만 실행한다(없으면 건너뜀).
    /// </summary>
    internal static class SkipSaveTests
    {
        static readonly string Root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "TestData", "검증데이터", "OP50", "05002", "보정전"));

        public static void Run(string appConfigPath, string holeChartPath)
        {
            TestRunner.Section("저장 제외 설정: 실제 OP50 NC(05002)");
            if (!Directory.Exists(Root) || !File.Exists(appConfigPath)) { TestRunner.Check(true, "(데이터 폴더가 없어 건너뜀)"); return; }
            // 앱 Config 는 SKIP_SAVE 를 모두 끄고(원본 HDIA 와 같은 저장) 있으므로, 기능 시험은 이 시험에서 켠 Config 로 한다.
            string appText = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(appConfigPath, System.Text.Encoding.UTF8), @"(?m)^(SKIP_SAVE_\w+\s*=\s*)False", "${1}True");
            AppConfig cfg = AppConfig.Parse(appText);
            string work = Path.Combine(Path.GetTempPath(), "K-align-skip-" + Guid.NewGuid().ToString("N"));
            var s = new AlignSession(cfg, work) { LineNumber = "50", LineName = "50A", UnitNumber = "2" };
            s.LoadCmm(Directory.GetFiles(Root, "HTH*.txt").First());
            s.LoadTranslation(VerifyFiles.Find(Root, "7513", false), VerifyFiles.Find(Root, "7013", false), holeChartPath);
            foreach (string b in new[] { "PH1152", "PH1153", "PH1154", "PH1155" })
                TestRunner.Check(s.Ops.ContainsKey(b) && !s.Ops[b].IsSave, b + " 은 저장 제외로 읽힘");
            TestRunner.Check(s.Ops.ContainsKey("PH1163") && !s.Ops["PH1163"].IsSave, "OP50 PH1163(메인이 부르지 않는 잔재 블록)도 저장 제외");
            TestRunner.Check(s.Ops.ContainsKey("PH1309") && !s.Ops["PH1309"].IsSave, "OP50 PH1309(잔재 블록)도 저장 제외");
            TestRunner.Check(!s.Ops.ContainsKey("PH1264"), "OP50 에는 PH1264 가 없다(OP60 설정이 새지 않음)");
            TestRunner.Check(s.Ops["PH1161"].IsSave && s.Ops["PH1109"].IsSave, "그 밖의 공정은 저장 대상");
            TestRunner.Check(s.LogLines.Exists(l => l.Contains("저장에서 제외한 공정")), "제외한 공정을 로그로 알림");
            s.ApplyAxisConfig(); s.MapFeatures(); s.ComputeAngle(); s.MarkFeatureTargets(); s.ComputeOperation();
            // 원본 HDIA Build 26 은 공차가 0/0 인 항목(PH1163 BT31~38)을 항상 OK 로 보므로 이 사례에서는 PH1152 공정 보정값이 계산되지 않는다(HDIA 엔진과 같은 결과).
            // 값이 계산되더라도 NC 에는 쓰지 않는다는 것을 아래에서 확인한다.
            TestRunner.Check(s.Ops["PH1152"].T.All(v => float.IsNaN(v) || v == 0f), "PH1152 공정 보정값은 계산되지 않는다(원본 Build 26 과 같음)");
            string[] saved = s.SaveNc(Path.Combine(work, "Result"));
            string[] lines = File.ReadAllLines(saved[0]);
            foreach (string b in new[] { "PH1152", "PH1153", "PH1154", "PH1155" })
            {
                int i = Array.FindIndex(lines, l => l.StartsWith(b + ":"));
                string g = lines.Skip(i).Take(5).First(l => l.TrimStart().StartsWith("P_G541"));
                TestRunner.Check(g.Contains("0.0, 0.0,") || g.Contains("0.0, 0.0, 0.0"), b + " 의 P_G541 줄은 0 그대로", g.Trim());
            }
            try { Directory.Delete(work, true); } catch { }

            // OP60: PH1128 은 제외하고, 같은 이름 PH1163 은 메인이 부르는 실제 블록이라 제외하지 않는다
            string root60 = Root.Replace(@"\OP50\05002\", @"\OP60\06002\");
            if (!Directory.Exists(root60)) { TestRunner.Check(true, "(OP60 데이터 폴더가 없어 건너뜀)"); return; }
            string work60 = Path.Combine(Path.GetTempPath(), "K-align-skip60-" + Guid.NewGuid().ToString("N"));
            var s60 = new AlignSession(cfg, work60) { LineNumber = "60", LineName = "60A", UnitNumber = "2" };
            s60.LoadCmm(Directory.GetFiles(root60, "HTH*.txt").First());
            s60.LoadTranslation(VerifyFiles.Find(root60, "7513", false), VerifyFiles.Find(root60, "7013", false), holeChartPath);
            TestRunner.Check(s60.Ops.ContainsKey("PH1128") && !s60.Ops["PH1128"].IsSave, "OP60 PH1128(잔재 블록)은 저장 제외");
            TestRunner.Check(s60.Ops.ContainsKey("PH1163") && s60.Ops["PH1163"].IsSave, "OP60 PH1163 은 메인이 부르는 실제 블록이라 저장 대상");
            TestRunner.Check(s60.Ops.ContainsKey("PH1264") && !s60.Ops["PH1264"].IsSave, "OP60 PH1264(잔재 블록)도 저장 제외");
            TestRunner.Check(!s60.Ops.ContainsKey("PH1309"), "OP60 에는 PH1309 가 없다(OP50 설정이 새지 않음)");
            TestRunner.Check(s60.Ops["PH1103"].IsSave, "OP60 의 그 밖의 공정은 저장 대상");
            TestRunner.Check(!s60.LogLines.Exists(l => l.Contains("PH1152")), "OP50 의 SKIP_SAVE 가 OP60 에 적용되지 않음");
            try { Directory.Delete(work60, true); } catch { }
        }
    }
}
