using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KAlign.Core.Engine;

namespace KAlign.Tests
{
    /// <summary>부품 시리얼 → 가공 호기 → 그 시각의 NC 조회 시험. 부품 이력은 파트트래킹 서버의 실제 응답 사본을 쓴다.</summary>
    internal static class PartTraceTests
    {
        static ApplyEntry E(string at, string machine, string coord, string feat, string ev = "save")
        {
            return new ApplyEntry { At = DateTime.Parse(at), Machine = machine, CoordAfterSn = coord, FeatureAfterSn = feat, Event = ev };
        }

        public static void Run(string testDataDir)
        {
            TestRunner.Section("부품 NC 조회: 지점 이름 해석");
            int op, u;
            TestRunner.Check(PartTrace.ParsePoint("40A-3", out op, out u) && op == 40 && u == 3, "40A-3 → OP40 3호기");
            TestRunner.Check(PartTrace.ParsePoint("50B-7", out op, out u) && op == 50 && u == 7, "50B-7 → OP50 7호기");
            TestRunner.Check(PartTrace.ParsePoint("100B-10", out op, out u) && op == 100 && u == 10, "100B-10 → OP100 10호기");
            TestRunner.Check(!PartTrace.ParsePoint("IN", out op, out u) && !PartTrace.ParsePoint("BLOW", out op, out u) && !PartTrace.ParsePoint("20A", out op, out u) && !PartTrace.ParsePoint(null, out op, out u), "IN/BLOW/20A/null 은 호기 아님");

            TestRunner.Section("부품 NC 조회: 실제 서버 응답 읽기 (시리얼 261128232013)");
            string json = File.ReadAllText(Path.Combine(testDataDir, "PartTrace", "trace_261128232013.json"));
            List<PassEvent> passes = PartTrace.ParseHistory(json);
            TestRunner.Equal(18, passes.Count, "통과 이력 18건");
            TestRunner.Check(passes.All(p => p.Sn == "261128232013"), "모두 같은 시리얼(필드가 섞이지 않음)");
            TestRunner.Check(passes.SequenceEqual(passes.OrderBy(p => p.At)), "시각순");
            var mp = passes.Where(p => p.IsMachinePoint).ToList();
            TestRunner.Equal(4, mp.Count, "호기 지점 통과 4건(10B-6, 40A-3, 50B-7, 60A-1)");
            PassEvent op40 = mp.First(p => p.Op == 40);
            TestRunner.Equal("OP40-03", op40.Machine, "OP40 통과 호기");
            TestRunner.Equal(new DateTime(2026, 11, 30, 9, 12, 45), op40.At, "OP40-3호기 가공 시각 09:12:45");
            TestRunner.Equal("HTH20-40A", op40.Plc, "PLC 이름");
            TestRunner.Equal(14, op40.Model, "모델 14");
            TestRunner.Equal("", passes[0].Fsn, "fsn null 은 빈 문자열");

            TestRunner.Section("부품 NC 조회: NC 반영 기록과 매칭");
            var applies = new List<ApplyEntry>
            {
                E("2026-11-16 09:47:00", "OP40-03", "HTH2004003M13D20261116WC0001", "HTH2004003M13D20261116HC0001"),
                E("2026-11-16 11:29:22", "OP40-03", "HTH2004003M13D20261116WC0002", "HTH2004003M13D20261116HC0002"),
                E("2026-11-17 07:47:03", "OP40-03", "HTH2004003M13D20261117WC0001", "HTH2004003M13D20261117HC0001"),
                E("2026-11-16 11:29:22", "OP40-04", "HTH2004004M13D20261116WC0009", "HTH2004004M13D20261116HC0009")
            };
            List<TraceRow> rows = PartTrace.Match(passes, applies);
            TestRunner.Equal(4, rows.Count, "호기 지점 4건 모두 결과 줄이 있음");
            TraceRow r40 = rows.First(r => r.Pass.Op == 40);
            TestRunner.Equal(NcMatchKind.Found, r40.Kind, "OP40-03 은 찾음");
            TestRunner.Equal("HTH2004003M13D20261117WC0001", r40.Nc.CoordAfterSn, "11-30 시점에는 11-17 기록이 가장 최근(11-16 WC0002 가 아님)");
            TestRunner.Check(r40.MinutesSinceApply > 12 * 1440, "반영 후 12일 넘게 지남");
            TestRunner.Check(rows.Where(r => r.Pass.Op != 40).All(r => r.Kind == NcMatchKind.NoRecords), "다른 호기는 기록 없음");

            var only16 = applies.Where(a => a.At.Date != new DateTime(2026, 11, 17)).ToList();
            TraceRow b = PartTrace.Match(passes, only16).First(r => r.Pass.Op == 40);
            TestRunner.Equal("HTH2004003M13D20261116WC0002", b.Nc.CoordAfterSn, "11-17 기록이 없으면 WC0002 가 유효");
            TestRunner.Check(b.Nc.FeatureAfterSn.EndsWith("HC0002"), "개별 NC 도 같이 나옴");

            TestRunner.Section("부품 NC 조회: 경계와 경고");
            var later = new List<ApplyEntry> { E("2026-11-30 09:20:00", "OP40-03", "AFTER", "AFTER") };
            TraceRow l = PartTrace.Match(passes, later).First(r => r.Pass.Op == 40);
            TestRunner.Equal(NcMatchKind.BeforeFirstRecord, l.Kind, "가공 이후 반영은 쓰지 않음(기록 이전)");
            TestRunner.Check(l.Nc == null && l.NextNc != null && l.NextNc.CoordAfterSn == "AFTER", "다음 반영만 참고로 표시");
            var soon = new List<ApplyEntry> { E("2026-11-16 11:29:22", "OP40-03", "A", "A"), E("2026-11-30 09:30:00", "OP40-03", "B", "B") };
            TestRunner.Check(PartTrace.Match(passes, soon).First(r => r.Pass.Op == 40).Warning.Contains("30분"), "가공 직후 재반영은 전환 경고");
            var imm = new List<ApplyEntry> { E("2026-11-30 09:05:00", "OP40-03", "A", "A") };
            TestRunner.Check(PartTrace.Match(passes, imm).First(r => r.Pass.Op == 40).Warning.Contains("직후"), "반영 직후 가공 경고");
            var same = new List<ApplyEntry> { E("2026-11-30 09:12:45", "OP40-03", "SAME", "SAME") };
            TestRunner.Equal("SAME", PartTrace.Match(passes, same).First(r => r.Pass.Op == 40).Nc.CoordAfterSn, "같은 시각 반영은 유효");
            var noMachine = new List<PassEvent> { new PassEvent { Plc = "HTH20-30", Point = "OUT", At = DateTime.Now } };
            TestRunner.Equal(NcMatchKind.NoMachinePass, PartTrace.Match(noMachine, applies)[0].Kind, "호기 지점이 없으면 안내 줄");
            TestRunner.Equal(0, PartTrace.ParseHistory("").Count + PartTrace.ParseHistory("{\"data\":[]}").Count + PartTrace.ParseHistory("not json").Count, "빈/잘못된 응답은 예외 없이 0건");

            TestRunner.Section("부품 NC 조회: 반영 기록 파일 읽기(저장·전송 두 줄과 여러 PC)");
            string dir = Path.Combine(Path.GetTempPath(), "K-align-trace-" + Guid.NewGuid().ToString("N"));
            string f1 = Path.Combine(dir, "pc1.jsonl"), f2 = Path.Combine(dir, "pc2.jsonl");
            string err;
            var r1 = new ApplyRecord { Event = "save", At = DateTime.Parse("2026-11-16 11:29:22"), Machine = "OP40-03", CoordAfterSn = "HTH2004003M13D20261116WC0002", FeatureAfterSn = "HTH2004003M13D20261116HC0002", User = "u1", Pc = "PC1" };
            var r2 = new ApplyRecord { Event = "send", At = DateTime.Parse("2026-11-16 11:40:00"), Machine = "OP40-03", CoordAfterSn = "HTH2004003M13D20261116WC0002", FeatureAfterSn = "HTH2004003M13D20261116HC0002", User = "u1", Pc = "PC1", Note = "따옴표\"포함" };
            var r3 = new ApplyRecord { Event = "save", At = DateTime.Parse("2026-11-17 07:47:03"), Machine = "OP40-03", CoordAfterSn = "HTH2004003M13D20261117WC0001", FeatureAfterSn = "HTH2004003M13D20261117HC0001", User = "u2", Pc = "PC2" };
            ApplyLog.Append(f1, r1, out err); ApplyLog.Append(f1, r2, out err); ApplyLog.Append(f2, r3, out err);
            var read1 = PartTrace.ReadApplyLog(f1);
            TestRunner.Equal(2, read1.Count, "저장+전송 두 줄 읽음");
            TestRunner.Equal("따옴표\"포함", read1[1].Note, "이스케이프된 따옴표 복원");
            var merged = PartTrace.Merge(new[] { read1, PartTrace.ReadApplyLog(f2), PartTrace.ReadApplyLog(Path.Combine(dir, "없음.jsonl")) });
            TestRunner.Equal(3, merged.Count, "여러 PC 합치기(없는 파일은 무시)");
            TestRunner.Check(merged.SequenceEqual(merged.OrderBy(a => a.At)), "합친 결과는 시각순");
            TestRunner.Equal("HTH2004003M13D20261117WC0001", PartTrace.Match(passes, merged).First(r => r.Pass.Op == 40).Nc.CoordAfterSn, "파일 두 개를 합쳐 매칭 → 11-17 WC0001");
            try { Directory.Delete(dir, true); } catch { }

            TestRunner.Section("부품 NC 조회: 여러 시리얼 입력 나누기");
            var sp = PartTrace.SplitSerials("261128232013\r\n261130070917, 261130070120;\t261128232013 \"261130064854\"\n\n  ");
            TestRunner.Equal(4, sp.Count, "줄바꿈·쉼표·세미콜론·탭·공백 구분, 중복 제거");
            TestRunner.Equal("261128232013", sp[0], "입력 순서 유지");
            TestRunner.Equal("261130064854", sp[3], "따옴표 제거");
            TestRunner.Equal(0, PartTrace.SplitSerials("  \r\n ").Count + PartTrace.SplitSerials(null).Count, "빈 입력은 0개");

            TestRunner.Section("부품 NC 조회: 기종 이름");
            string modelsJson = "[\"세타 MPI\",\"세타 LPI\",\"세타2 TD\",\"세타2 D-CVVT\",\"세타2 HEV\",\"세타2 GDI\",\"세타2 T-GDI\",\"세타2 개선 GDI\",\"세타2 개선 T-GDI\",\"세타2 개선 FR T-GDI\",\"세타3 MPI\",\"세타3 GDI\",\"세타3 T-GDI\",\"세타3 T-GDI HEV\"]";
            var models = PartTrace.ParseModels(modelsJson);
            TestRunner.Equal(14, models.Count, "기종 14종");
            TestRunner.Equal("세타 MPI", models[1], "번호는 1부터");
            TestRunner.Equal("세타3 T-GDI HEV", PartTrace.ModelName(models, 14), "기종 14 = 세타3 T-GDI HEV");
            TestRunner.Equal("세타3 GDI", PartTrace.ModelName(models, 12), "기종 12 = 세타3 GDI");
            TestRunner.Equal("기종 99", PartTrace.ModelName(models, 99), "표에 없으면 번호로");
            TestRunner.Equal("", PartTrace.ModelName(models, 0), "0 이면 빈 문자열");
            TestRunner.Equal(0, PartTrace.ParseModels("").Count + PartTrace.ParseModels("not json").Count + PartTrace.ParseModels("{}").Count, "빈/잘못된 응답은 0개");
            TestRunner.Equal(13, PartTrace.NcModelOf("HTH2004003M13D20261116WC0002"), "NC 시리얼의 모델 M13");
            TestRunner.Equal(0, PartTrace.NcModelOf("HTH20040C13WC000220260616A"), "다른 형식은 0");

            TestRunner.Section("부품 NC 조회: 한 시리얼 결과의 요약과 내보내기");
            var pr = new PartResult { Serial = "261128232013", Passes = passes, Rows = PartTrace.Match(passes, applies) };
            TestRunner.Equal(14, pr.Model, "기종 번호");
            TestRunner.Equal(4, pr.MachineCount, "가공 호기 4곳");
            TestRunner.Equal(1, pr.LinkedCount, "연계 1곳(OP40-03 만 기록이 있음)");
            TestRunner.Equal(3, pr.MissingCount, "기록 없음 3곳");
            TestRunner.Equal("일부 연계", pr.Status, "상태 일부 연계");
            TestRunner.Equal("10,40,50,60", string.Join(",", pr.Ops), "거친 공정 목록(OP10·40·50·60)");
            TestRunner.Equal("OP50-07", pr.RowOfOp(50).Pass.Machine, "공정 50 의 호기");
            TestRunner.Check(pr.RowOfOp(70) == null, "지나지 않은 공정은 null");
            TestRunner.Equal("OP40-03", pr.RowOfOp(40).Pass.Machine, "공정 40 의 호기");
            // 같은 공정을 두 번 지난 부품(재가공)은 가장 늦은 통과를 공정의 결과로 쓴다
            var twice = new List<PassEvent>
            {
                new PassEvent { Plc = "HTH20-50A", Point = "50A-1", Op = 50, Unit = 1, At = DateTime.Parse("2026-11-30 08:00:00") },
                new PassEvent { Plc = "HTH20-50B", Point = "50B-7", Op = 50, Unit = 7, At = DateTime.Parse("2026-11-30 09:00:00") }
            };
            var tw = new PartResult { Passes = twice, Rows = PartTrace.Match(twice, new List<ApplyEntry>()) };
            TestRunner.Equal("OP50-07", tw.RowOfOp(50).Pass.Machine, "재가공: 가장 늦은 호기가 공정의 결과");
            TestRunner.Equal("50", string.Join(",", tw.Ops), "같은 공정은 한 번만 나열");
            TestRunner.Equal("HTH20-90 IN", new PartResult { Passes = new List<PassEvent> { new PassEvent { Plc = "HTH20-90", Point = "IN", At = DateTime.Now } } }.LastPlace, "마지막 위치");
            var full = new PartResult { Serial = "S", Passes = passes, Rows = PartTrace.Match(passes, applies.Concat(new[]
            {
                E("2026-11-01 00:00:00", "OP10-06", "a", "b"), E("2026-11-01 00:00:00", "OP50-07", "c", "d"), E("2026-11-01 00:00:00", "OP60-01", "e", "f")
            }).OrderBy(a => a.At).ToList(), 90) };
            TestRunner.Equal("전체 연계", full.Status, "모든 호기에 기록이 있으면 전체 연계");
            TestRunner.Equal("기록 없음", new PartResult { Passes = passes, Rows = PartTrace.Match(passes, new List<ApplyEntry>()) }.Status, "기록이 전혀 없으면 기록 없음");
            TestRunner.Equal("이력 없음", new PartResult { Serial = "x" }.Status, "통과 이력이 없으면 이력 없음");
            TestRunner.Equal("조회 실패", new PartResult { Error = "timeout" }.Status, "오류면 조회 실패");
            string tsv = PartTrace.ToTsv(new List<PartResult> { pr, new PartResult { Serial = "999999999999" } }, models);
            string[] tl = tsv.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            TestRunner.Equal(1 + 4 + 1, tl.Length, "머리글 1 + 호기 4 + 이력 없음 1 줄");
            TestRunner.Check(tl[0].StartsWith("부품 S/N\t완성 S/N\t기종번호\t기종\t상태\t공정"), "머리글(공정 열 포함)");
            TestRunner.Check(tl.Any(ln => ln.Contains("OP40-03") && ln.Contains("세타3 T-GDI HEV") && ln.Contains("HTH2004003M13D20261117WC0001") && ln.Contains("연계됨")), "OP40-03 줄에 기종과 NC 시리얼");
            TestRunner.Check(tl.All(ln => ln.Split('\t').Length == 13), "모든 줄이 13열");
            TestRunner.Check(tl.Last().StartsWith("999999999999\t") && tl.Last().Contains("이력 없음"), "없는 시리얼 줄");
        }
    }
}
