using System;
using System.IO;
using System.Linq;
using KAlign.Core.Config;
using KAlign.Core.Engine;

namespace KAlign.Tests
{
    /// <summary>NC 반영 기록(어느 호기에 어떤 NC 시리얼을 언제 반영했는가) 시험</summary>
    internal static class ApplyLogTests
    {
        public static void Run(string testDataDir)
        {
            TestRunner.Section("NC 반영 기록: 시리얼·호기 해석");
            TestRunner.Equal("OP40-03", ApplyLog.MachineFromSn("HTH2004003M13D20261116WC0002"), "WC0002 → OP40-03");
            TestRunner.Equal("OP50-10", ApplyLog.MachineFromSn("HTH2005010M13D20260811HI0000"), "HI0000 → OP50-10");
            TestRunner.Equal("", ApplyLog.MachineFromSn("HTH20040C13WC000220260616A"), "다른 형식(옛 SN)은 빈 문자열");
            TestRunner.Equal("OP50-01", ApplyLog.MachineFromSn("HTH2005001M1320260812WC0001"), "D 없는 형식도 읽음");
            TestRunner.Equal("", ApplyLog.MachineFromSn(null), "null 안전");
            TestRunner.Equal("HTH2004003M13D20261116WC0002", ApplyLog.FindSn(new[] { "PROC O_7513", "(SN=HTH2004003M13D20261116WC0002)" }), "SN 줄 찾기");
            TestRunner.Equal("", ApplyLog.FindSn(new[] { "없음" }), "SN 줄 없음");

            TestRunner.Section("NC 반영 기록: JSON과 파일 추가");
            string dir = Path.Combine(Path.GetTempPath(), "K-align-apply-" + Guid.NewGuid().ToString("N"));
            string log = Path.Combine(dir, "sub", "apply_log.jsonl");
            var r = new ApplyRecord { Event = "save", At = new DateTime(2026, 11, 30, 9, 5, 7), Machine = "OP40-03", CoordAfterSn = "HTH2004003M13D20261116WC0002", Note = "따옴표\" 역슬래시" + (char)92 + " 줄바꿈\n" };
            string bs = ((char)92).ToString();
            string js = ApplyLog.ToJson(r);
            TestRunner.Check(js.Contains("\"at\":\"2026-11-30 09:05:07\"") && js.Contains("\"machine\":\"OP40-03\""), "JSON 필드", js);
            TestRunner.Check(js.Contains(bs + "\"") && js.Contains(bs + bs) && js.Contains(bs + "n") && js.IndexOf((char)10) < 0, "특수문자 이스케이프, 한 줄 유지");
            string err;
            TestRunner.Check(ApplyLog.Append(log, r, out err), "폴더가 없어도 추가 성공", err);
            TestRunner.Check(ApplyLog.Append(log, r, out err), "두 번째 추가", err);
            TestRunner.Equal(2, File.ReadAllLines(log).Length, "줄 수 2(기존 내용을 지우지 않음)");
            TestRunner.Check(!ApplyLog.Append(Path.Combine(dir, "sub", "apply_log.jsonl", "x"), r, out err) && err != null, "쓸 수 없는 경로는 예외 없이 false");

            TestRunner.Section("NC 반영 기록: 실제 세션 저장 시 기록");
            AppConfig cfg = AppConfig.Load(Path.Combine(testDataDir, "Config.test.ini"));
            string work = Path.Combine(dir, "work");
            var s = new AlignSession(cfg, work) { LineNumber = "40", LineName = "40A", UnitNumber = "1", ApplyLogPath = log, UserName = "tester", PcName = "PC1" };
            s.LoadCmm(Path.Combine(testDataDir, "OP40_4_measure.txt"));
            s.LoadTranslation(Path.Combine(testDataDir, "F9", "O7513_F9.NC"), Path.Combine(testDataDir, "F9", "O7013_F9.NC"), Path.Combine(testDataDir, "HoleChart.xml"));
            s.ApplyAxisConfig(); s.MapFeatures(); s.ComputeAngle(); s.MarkFeatureTargets(); s.ComputeOperation(); s.MarkFeatureTargets(); s.ComputeFeature();
            int before = File.ReadAllLines(log).Length;
            DateTime t0 = DateTime.Now.AddSeconds(-2);
            string[] saved = s.SaveNc(Path.Combine(work, "Result"));
            string[] lines = File.ReadAllLines(log);
            TestRunner.Equal(before + 1, lines.Length, "저장하면 한 줄 추가");
            TestRunner.Check(s.LastApply != null && s.LastApply.Event == "save", "마지막 기록 이벤트 save");
            TestRunner.Check(s.LastApply.At >= t0 && s.LastApply.At <= DateTime.Now.AddSeconds(2), "기록 시각이 지금");
            TestRunner.Check(s.LastApply.CoordSha1.Length == 40 && s.LastApply.CoordSha1 == ApplyLog.Sha1(saved[0]), "저장 파일 SHA1 일치");
            TestRunner.Equal("tester", s.LastApply.User, "사용자");
            TestRunner.Equal(s.ModCoordinateIndex.Count, s.LastApply.CoordChanged, "바뀐 줄 수(좌표계)");
            TestRunner.Check(lines[lines.Length - 1].Contains("\"event\":\"save\""), "파일 마지막 줄이 이번 기록");

            TestRunner.Section("NC 반영 기록: 선택 호기와 NC 시리얼 호기가 다를 때 알림");
            string[] cl = File.ReadAllLines(saved[0]);
            var s2 = new AlignSession(cfg, work) { LineNumber = "40", LineName = "40A", UnitNumber = "5", ApplyLogPath = log };
            s2.LoadTranslation(saved[0], saved[1], Path.Combine(testDataDir, "HoleChart.xml"));
            s2.LastSavedCoordinatePath = saved[0]; s2.LastSavedFeaturePath = saved[1];
            var r2 = s2.RecordApply("send", "시험");
            string sn = ApplyLog.FindSn(cl);
            if (sn.Length > 0 && ApplyLog.MachineFromSn(sn).Length > 0)
                TestRunner.Check(r2.Note.Contains("가 다름"), "다른 호기면 주의 문구", r2.Note);
            else
                TestRunner.Check(r2.Machine == "OP40-05", "시험 NC 는 새 형식 SN 이 아니라 화면 호기(OP40-05)를 씀", r2.Machine);
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
