using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Transfer;

namespace KAlign.Tests
{
    /// <summary>장비 전송(보관 라벨, 설비 폴더, FOCAS) 시험. 설비 없이 가짜 FOCAS 와 임시 폴더로 한다.</summary>
    internal static class TransferTests
    {
        class FakeFocas : IFocasApi
        {
            public List<string> Calls = new List<string>();
            public MemoryStream Received = new MemoryStream();
            public short ConnectRc, StartRc;
            public short EndRc { get { return 0; } }
            public int BusyFirst;           // 처음 N 번의 Download 는 -1(사용 중)
            public int FailAtByte = -1;     // 이 위치 이후 오류 -7
            public int Accept = 1000;       // 한 번에 받아들이는 최대 바이트(요청보다 작게 받는 제어기 흉내)
            int _busy;
            public short Connect(string host, int port, int t, out ushort h) { Calls.Add("connect " + host + ":" + port); h = ConnectRc == 0 ? (ushort)7 : (ushort)0; return ConnectRc; }
            public short Disconnect(ushort h) { Calls.Add("disconnect"); return 0; }
            public short StartDownload(ushort h) { Calls.Add("start"); return StartRc; }
            public short Download(ushort h, byte[] d, int off, ref int len)
            {
                if (_busy < BusyFirst) { _busy++; Calls.Add("busy"); return -1; }
                if (FailAtByte >= 0 && Received.Length >= FailAtByte) return -7;
                int n = Math.Min(len, Accept);
                Received.Write(d, off, n); len = n; return 0;
            }
            public short EndDownload(ushort h) { Calls.Add("end"); return EndRc; }
            public short Delete(ushort h, int n) { Calls.Add("delete " + n); return 0; }
        }

        static TransferConfig Cfg(string root, params string[] extra)
        {
            string ini = "[Transfer]\nArchiveRoot = " + root + "\nRetries = 2\nRetryDelayMs = 0\n" + string.Join("\n", extra);
            return TransferConfig.From(AppConfig.Parse(ini), root);
        }

        static string MakeNc(string dir, string name, string prog, string sn)
        {
            Directory.CreateDirectory(dir);
            string p = Path.Combine(dir, name);
            File.WriteAllText(p, "%\r\n" + prog + "(SET WORK COORDINATE OFFSET)\r\n(SN=" + sn + ")\r\nG54\r\nM30\r\n%\r\n", Encoding.ASCII);
            return p;
        }

        public static void Run()
        {
            string dir = Path.Combine(Path.GetTempPath(), "K-align-transfer-" + Guid.NewGuid().ToString("N"));
            try { RunIn(dir); }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        static void RunIn(string dir)
        {
            TestRunner.Section("장비 전송: 라벨 규칙");
            var job0 = new TransferJob { Op = "OP40", LineName = "40A", Machine = "OP40-03", Unit = "03", SentAt = new DateTime(2026, 12, 3, 9, 30, 0) };
            var f0 = new TransferFile { Program = "O7513", Kind = "COORD", Sn = "SN1", CreatedAt = new DateTime(2026, 12, 3, 9, 15, 0), Name = "O7513.NC" };
            TestRunner.Equal(@"OP40" + Path.DirectorySeparatorChar + "OP40-03" + Path.DirectorySeparatorChar + "20261203", TransferLabel.ExpandFolder(TransferLabel.DefaultFolder, job0, f0), "폴더 = 공정\\호기\\전송일자");
            TestRunner.Equal("O7513_OP40-03_C20261203-091500_S20261203-093000", TransferLabel.Expand(TransferLabel.DefaultFile, job0, f0), "파일 = 프로그램_호기_생성_전송");
            string bad;
            TestRunner.Check(!TransferLabel.IsValid("{op}\\{nope}", out bad) && bad == "nope", "모르는 토큰 거부", bad);
            TestRunner.Check(TransferLabel.IsValid(TransferLabel.DefaultFolder, out bad) && TransferLabel.IsValid(TransferLabel.DefaultFile, out bad), "기본 템플릿은 유효");
            TestRunner.Equal("a_b_c", TransferLabel.SafeName("a:b*c"), "파일 이름 금지 문자 치환");
            TestRunner.Equal("_", TransferLabel.SafeName("..."), "점만 있으면 _");
            var evil = new TransferJob { Op = "OP40", Machine = "..\\..\\x", SentAt = job0.SentAt };
            string ef = TransferLabel.ExpandFolder("{op}\\{machine}", evil, f0);
            TestRunner.Check(!ef.Contains(".." + Path.DirectorySeparatorChar + "..") && ef.Split(Path.DirectorySeparatorChar).All(x => x != ".."), "호기 값으로 상위 폴더 탈출 불가", ef);

            TestRunner.Section("장비 전송: 호기 설정 읽기");
            var tc = Cfg(dir, "[TransferMachines]", "op40-3 = 192.168.0.13", "OP40-04 = 10.0.0.4:8200");
            string host; int port;
            TestRunner.Check(tc.TryGetMachineAddress("OP40-03", out host, out port) && host == "192.168.0.13" && port == 8193, "OP40-3 → OP40-03, 기본 포트", host + ":" + port);
            TestRunner.Check(tc.TryGetMachineAddress("OP40-04", out host, out port) && host == "10.0.0.4" && port == 8200, "주소:포트", host + ":" + port);
            TestRunner.Check(!tc.TryGetMachineAddress("OP40-09", out host, out port), "없는 호기는 false");

            TestRunner.Section("장비 전송: 보관(Archive)");
            string src = Path.Combine(dir, "src");
            string cp = MakeNc(src, "O7513.NC", "O7513", "HTH2004003M13D20261203WC0001");
            string fp = MakeNc(src, "O7013.NC", "O7013", "HTH2004003M13D20261203HC0001");
            File.SetLastWriteTime(cp, new DateTime(2026, 12, 3, 9, 15, 0)); File.SetLastWriteTime(fp, new DateTime(2026, 12, 3, 9, 15, 1));
            var cf = TransferJobBuilder.Describe(cp, "COORD");
            TestRunner.Equal("O7513", cf.Program, "프로그램 번호 O7513");
            TestRunner.Equal("HTH2004003M13D20261203WC0001", cf.Sn, "SN 읽기");
            TestRunner.Equal(new DateTime(2026, 12, 3, 9, 15, 0), cf.CreatedAt, "생성일시 = 파일 저장 시각");
            TestRunner.Check(TransferJobBuilder.Describe(Path.Combine(src, "없음.NC"), "COORD") == null, "없는 파일은 null");

            var job = new TransferJob { Op = "OP40", LineName = "40A", Machine = "OP40-03", Unit = "03", IsFanuc = true, SentAt = new DateTime(2026, 12, 3, 9, 30, 0), User = "u", Pc = "pc" };
            job.Files.Add(cf); job.Files.Add(TransferJobBuilder.Describe(fp, "FEAT"));
            string arch = Path.Combine(dir, "arch");
            var svc = new TransferService(Cfg(arch));
            var rep = svc.Run(job);
            TestRunner.Check(rep.Ok && !rep.ReachedMachine, "보관 성공, 설비 전송은 꺼짐이라 설비에 안 감");
            string want1 = Path.Combine(arch, "OP40", "OP40-03", "20261203", "O7513_OP40-03_C20261203-091500_S20261203-093000.NC");
            TestRunner.Check(File.Exists(want1), "라벨 붙은 경로에 보관", want1);
            TestRunner.Equal(cf.Sha1, ApplyLog.Sha1(want1), "보관본 SHA1 = 원본");
            TestRunner.Check(File.Exists(Path.Combine(arch, "OP40", "OP40-03", "20261203", "O7013_OP40-03_C20261203-091501_S20261203-093000.NC")), "O7013 도 보관");
            var rep2 = svc.Run(job);
            TestRunner.Check(File.Exists(Path.Combine(arch, "OP40", "OP40-03", "20261203", "O7513_OP40-03_C20261203-091500_S20261203-093000_2.NC")), "같은 이름이 있으면 _2 (덮어쓰지 않음)");
            string log = Path.Combine(arch, "transfer_log.jsonl");
            string[] lines = File.ReadAllLines(log);
            TestRunner.Check(lines.Length >= 4 && lines[0].Contains("\"machine\":\"OP40-03\"") && lines[0].Contains("\"target\":\"Archive\"") && lines[0].Contains("\"ok\":true"), "이력 파일에 한 줄씩", lines.Length > 0 ? lines[0] : "");
            TestRunner.Check(rep2.Ok, "두 번째 전송도 성공");

            TestRunner.Section("장비 전송: 파일 없음, 보관 꺼짐");
            var jobEmpty = new TransferJob { Op = "OP40", Machine = "OP40-03" };
            TestRunner.Check(!svc.Run(jobEmpty).Ok, "파일이 없으면 실패");
            var repOff = new TransferService(Cfg(arch, "ArchiveEnabled = False")).Run(job);
            TestRunner.Check(!repOff.Ok && repOff.Results.All(r => r.Skipped || r.Target != "Archive"), "보관이 꺼지면 성공으로 보지 않음");

            TestRunner.Section("장비 전송: 설비 폴더(Folder)");
            string mach = Path.Combine(dir, "dnc", "OP40", "03");
            Directory.CreateDirectory(mach);
            File.WriteAllText(Path.Combine(mach, "O7513.NC"), "이전 내용");
            string tpl = Path.Combine(dir, "dnc") + "\\{op}\\{unit}";
            var repF = new TransferService(Cfg(Path.Combine(dir, "arch2"), "[TransferFolder]", "Enabled = True", "PathTemplate = " + tpl)).Run(job);
            TestRunner.Check(repF.Ok && repF.ReachedMachine, "설비 폴더 전송 성공", string.Join(" | ", repF.Results.Select(TransferService.Describe)));
            TestRunner.Equal(cf.Sha1, ApplyLog.Sha1(Path.Combine(mach, "O7513.NC")), "설비 폴더 파일 = 보정 NC");
            TestRunner.Check(Directory.GetFiles(Path.Combine(dir, "arch2", "_replaced"), "*.bak", SearchOption.AllDirectories).Length == 1, "덮어쓴 이전 파일을 _replaced 에 남김");
            TestRunner.Check(!Directory.GetFiles(mach, "*.part").Any(), "임시 .part 파일이 남지 않음");
            var repF2 = new TransferService(Cfg(Path.Combine(dir, "arch3"), "[TransferFolder]", "Enabled = True", "PathTemplate = " + Path.Combine(dir, "없는폴더") + "\\{unit}")).Run(job);
            TestRunner.Check(!repF2.Ok && repF2.Results.Any(r => r.Target == "Folder" && !r.Ok && r.Attempts == 2), "설비 폴더가 없으면 실패, 재시도 2회", string.Join(" | ", repF2.Results.Select(TransferService.Describe)));
            var repF3 = new TransferService(Cfg(Path.Combine(dir, "arch3"), "[TransferFolder]", "Enabled = True", "PathTemplate = " + tpl + "\\{bogus}")).Run(job);
            TestRunner.Check(!repF3.Ok && repF3.Results.Any(r => r.Message.Contains("bogus")), "경로 템플릿 오타를 알려 줌");

            TestRunner.Section("장비 전송: 호기 불일치와 보관 실패는 설비로 보내지 않음");
            var jobMis = new TransferJob { Op = "OP40", Machine = "OP40-03", Unit = "05", IsFanuc = true, SentAt = job.SentAt, MachineMismatch = true };
            jobMis.Files.AddRange(job.Files);
            string dnc2 = Path.Combine(dir, "dnc2"); Directory.CreateDirectory(Path.Combine(dnc2, "OP40", "05"));
            var repM = new TransferService(Cfg(Path.Combine(dir, "arch4"), "[TransferFolder]", "Enabled = True", "PathTemplate = " + dnc2 + "\\{op}\\{unit}")).Run(jobMis);
            TestRunner.Check(!repM.Ok && !repM.ReachedMachine && !Directory.GetFiles(Path.Combine(dnc2, "OP40", "05")).Any(), "불일치면 설비에 아무것도 쓰지 않음");
            TestRunner.Check(File.Exists(Path.Combine(dir, "arch4", "OP40", "OP40-03", "20261203", "O7513_OP40-03_C20261203-091500_S20261203-093000.NC")), "불일치여도 보관은 함");
            var jobNoM = new TransferJob { Op = "OP40", Machine = "", SentAt = job.SentAt }; jobNoM.Files.AddRange(job.Files);
            TestRunner.Check(!new TransferService(Cfg(Path.Combine(dir, "arch5"), "[TransferFolder]", "Enabled = True", "PathTemplate = " + dnc2)).Run(jobNoM).ReachedMachine, "호기를 모르면 설비로 보내지 않음");
            var repOffMach = new TransferService(Cfg(Path.Combine(dir, "arch6")), null, null).Run(jobMis);
            TestRunner.Check(repOffMach.Ok, "설비 전송을 켜지 않았으면 불일치여도 보관은 성공으로 끝남");

            TestRunner.Section("장비 전송: FOCAS (가짜 제어기)");
            var fc = Cfg(Path.Combine(dir, "arch7"), "[TransferFocas]", "Enabled = True", "ChunkBytes = 64", "[TransferMachines]", "OP40-03 = 192.168.0.13");
            var fake = new FakeFocas { Accept = 40 };
            var ft = new FocasTransport(fc, fake);
            var res = ft.Send(job);
            TestRunner.Check(res.All(r => r.Ok), "두 파일 모두 성공", string.Join(" | ", res.Select(r => r.Message)));
            string got = Encoding.ASCII.GetString(fake.Received.ToArray());
            TestRunner.Check(got.StartsWith("%\nO7513") && !got.Contains("\r") && got.Contains("O7013") && got.TrimEnd().EndsWith("%"), "줄 끝 LF 로 보냄, 내용 순서 유지", got.Replace("\n", "|"));
            TestRunner.Check(fake.Calls.Count(c => c == "start") == 2 && fake.Calls.Count(c => c == "end") == 2 && fake.Calls.Count(c => c == "disconnect") == 2, "파일마다 시작·종료·연결 해제");
            TestRunner.Check(fake.Calls[0] == "connect 192.168.0.13:8193", "주소로 연결", fake.Calls[0]);
            TestRunner.Check(!fake.Calls.Any(c => c.StartsWith("delete")), "ReplaceExisting 꺼짐이면 지우지 않음");

            var fakeB = new FakeFocas { BusyFirst = 5 };
            var resB = new FocasTransport(fc, fakeB).Send(job);
            TestRunner.Check(resB.All(r => r.Ok) && fakeB.Calls.Count(c => c == "busy") == 5, "사용 중(-1)이면 쉬고 같은 조각을 다시 보냄");
            TestRunner.Equal(fake.Received.Length, fakeB.Received.Length, "재시도해도 중복 없이 같은 길이");

            var fakeE = new FakeFocas { FailAtByte = 20 };
            var resE = new FocasTransport(fc, fakeE).Send(job);
            TestRunner.Check(resE.All(r => !r.Ok && r.Message.Contains("-7")), "전송 중 오류는 실패와 코드를 알림", resE[0].Message);
            TestRunner.Check(fakeE.Calls.Contains("end") && fakeE.Calls.Contains("disconnect"), "실패해도 내려받기 종료와 연결 해제를 함");

            var fakeC = new FakeFocas { ConnectRc = -16 };
            var resC = new FocasTransport(fc, fakeC).Send(job);
            TestRunner.Check(resC.All(r => !r.Ok && r.Message.Contains("-16") && r.Attempts == 2), "연결 실패 후 재시도 2회", resC[0].Message);
            TestRunner.Check(!fakeC.Calls.Contains("start"), "연결 못 하면 내려받기를 시작하지 않음");

            var fakeS = new FakeFocas { StartRc = 5 };
            var resS = new FocasTransport(fc, fakeS).Send(job);
            TestRunner.Check(resS.All(r => !r.Ok && r.Message.Contains("5")) && !fakeS.Calls.Contains("end"), "시작 실패면 종료 호출 없음");

            var fakeR = new FakeFocas();
            new FocasTransport(Cfg(Path.Combine(dir, "arch7"), "[TransferFocas]", "Enabled = True", "ReplaceExisting = True", "[TransferMachines]", "OP40-03 = h"), fakeR).Send(job);
            TestRunner.Check(fakeR.Calls.Contains("delete 7513") && fakeR.Calls.Contains("delete 7013"), "ReplaceExisting 켜면 O7513, O7013 을 지우고 올림");

            var noAddr = new FocasTransport(Cfg(Path.Combine(dir, "arch7"), "[TransferFocas]", "Enabled = True"), new FakeFocas()).Send(job);
            TestRunner.Check(noAddr.All(r => !r.Ok && !r.Skipped && r.Message.Contains("주소")), "호기 주소가 없으면 실패로 알림");
            var sieJob = new TransferJob { Op = "OP50", Machine = "OP50-02", IsFanuc = false, SentAt = job.SentAt }; sieJob.Files.AddRange(job.Files);
            var sie = new FocasTransport(fc, new FakeFocas()).Send(sieJob);
            TestRunner.Check(sie.All(r => r.Skipped && !r.Ok), "Siemens 는 FOCAS 를 건너뜀");
            var off = new FocasTransport(Cfg(Path.Combine(dir, "arch7")), new FakeFocas()).Send(job);
            TestRunner.Check(off.All(r => r.Skipped), "꺼져 있으면 건너뜀");

            TestRunner.Section("장비 전송: 서비스와 FOCAS 연결");
            var fakeSvc = new FakeFocas();
            var repS = new TransferService(fc, null, new ITransport[] { new FocasTransport(fc, fakeSvc) }).Run(job);
            TestRunner.Check(repS.Ok && repS.ReachedMachine, "보관 후 FOCAS 까지 성공", string.Join(" | ", repS.Results.Select(TransferService.Describe)));
            var fakeFail = new FakeFocas { ConnectRc = -16 };
            var repX = new TransferService(fc, null, new ITransport[] { new FocasTransport(fc, fakeFail) }).Run(job);
            TestRunner.Check(!repX.Ok && File.Exists(Path.Combine(dir, "arch7", "OP40", "OP40-03", "20261203", "O7513_OP40-03_C20261203-091500_S20261203-093000.NC")), "FOCAS 가 실패해도 보관은 남음");

            TestRunner.Section("장비 전송: 실제 세션에서 작업 만들기");
            string testData = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestData");
            var s = new AlignSession(AppConfig.Load(Path.Combine(testData, "Config.test.ini")), Path.Combine(dir, "work")) { LineNumber = "40", LineName = "40A", UnitNumber = "3", UserName = "tester", PcName = "PC1" };
            s.LoadCmm(Path.Combine(testData, "OP40_4_measure.txt"));
            s.LoadTranslation(Path.Combine(testData, "F9", "O7513_F9.NC"), Path.Combine(testData, "F9", "O7013_F9.NC"), Path.Combine(testData, "HoleChart.xml"));
            s.ApplyAxisConfig(); s.MapFeatures(); s.ComputeAngle(); s.MarkFeatureTargets(); s.ComputeOperation(); s.MarkFeatureTargets(); s.ComputeFeature();
            s.SaveNc(Path.Combine(dir, "work", "Result"));
            var sj = TransferJobBuilder.From(s);
            TestRunner.Equal(2, sj.Files.Count, "저장된 NC 두 개");
            TestRunner.Check(sj.Op == "OP40" && sj.Unit == "03" && sj.Machine.StartsWith("OP40-"), "공정·호기", sj.Op + " " + sj.Unit + " " + sj.Machine);
            TestRunner.Check(sj.Files[0].Program == "O7513" && sj.Files[1].Program == "O7013", "프로그램 번호", sj.Files[0].Program + " " + sj.Files[1].Program);
            TestRunner.Check(sj.Files.All(x => x.Sha1.Length == 40 && x.CreatedAt > DateTime.Now.AddMinutes(-5)), "SHA1 과 생성일시");
            var rs = new TransferService(Cfg(Path.Combine(dir, "arch8"))).Run(sj);
            TestRunner.Check(rs.Ok, "세션에서 만든 작업 보관 성공");
            string today = DateTime.Now.ToString("yyyyMMdd");
            TestRunner.Check(Directory.GetFiles(Path.Combine(dir, "arch8"), "O7513_*_C" + today + "-*_S" + today + "-*", SearchOption.AllDirectories).Length == 1, "O7513 보관 파일에 생성일과 전송일 라벨");
        }
    }
}
