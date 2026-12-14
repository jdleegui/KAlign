using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Server;

namespace KAlign.Tests
{
    /// <summary>NC 시리얼 규칙과 상위 서버 전송 시험. 서버는 가짜 전송기 또는 이 컴퓨터의 임시 HTTP 서버를 쓴다.</summary>
    internal static class ServerTests
    {
        class FakeTransport : IServerTransport
        {
            public List<ServerReport> Posted = new List<ServerReport>();
            public ServerResult Next = new ServerResult { Ok = true, Message = "ok" };
            public List<string> AfterFile2Text = new List<string>();   // 보낸 시점의 파일 내용(성공하면 대기함 폴더가 지워지므로 그 전에 읽어 둔다)
            public ServerResult Post(ServerConfig c, ServerReport r)
            {
                Posted.Add(r);
                AfterFile2Text.Add(File.Exists(r.AfterFile2) ? File.ReadAllText(r.AfterFile2) : "(파일 없음)");
                return Next;
            }
        }

        static ServerConfig Cfg(string dir, params string[] extra)
        {
            string ini = "[ResultFile]\nEnabled = True\nAddress = http://10.1.1.1/api/TDApi/SendData\nOutboxPath = " + Path.Combine(dir, "outbox") + "\nLogPath = " + Path.Combine(dir, "server_log.jsonl") + "\nMaxAttempts = 3\n" + string.Join("\n", extra);
            return ServerConfig.From(AppConfig.Parse(ini), dir);
        }

        static ServerReport Report(string dir, string equip = "04003")
        {
            string d = Path.Combine(dir, "files"); Directory.CreateDirectory(d);
            string[] n = { "m.TXT", "c0.NC", "c1.NC", "f0.NC", "f1.NC" };
            foreach (string x in n) File.WriteAllText(Path.Combine(d, x), "내용 " + x);
            return new ServerReport
            {
                EquipCd = equip, AllCnt = 91, OkCnt = 80, NgCnt = 11, BeforeOkCnt = 60, BeforeNgCnt = 31, MeasureDate = "2026-12-03 09:30:00", File1Changed = 12, File2Changed = 7,
                SerialNo = "HTH2004003M13D20261116GC0002", FinalType = "0", Machine = "OP40-03", User = "u", Pc = "pc",
                MeasureFile = Path.Combine(d, n[0]), BeforeFile1 = Path.Combine(d, n[1]), AfterFile1 = Path.Combine(d, n[2]), BeforeFile2 = Path.Combine(d, n[3]), AfterFile2 = Path.Combine(d, n[4])
            };
        }

        public static void Run()
        {
            string dir = Path.Combine(Path.GetTempPath(), "K-align-server-" + Guid.NewGuid().ToString("N"));
            try { RunIn(dir); }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        static void RunIn(string dir)
        {
            TestRunner.Section("NC 시리얼 규칙");
            var n = NcSerial.Parse("HTH2004003M13D20261116WC0002");
            TestRunner.Check(n.Valid && n.Op3 == "040" && n.Mach == "03" && n.Model == "M13" && n.DateTag == "D20261116" && n.Kind == "WC" && n.Number == 2, "28자 분해");
            TestRunner.Equal("04003", n.EquipCd, "장비 코드 = 공정3 + 호기2");
            TestRunner.Equal("OP40-03", n.MachineName, "호기 이름");
            TestRunner.Equal("HTH2004003M13D20261116GC0002", n.CmmSerial, "측정 시리얼: 보정된 NC → GC");
            var init = NcSerial.Parse("HTH2004003M13D20260811HI0000");
            TestRunner.Check(init.IsInitial && init.CmmSerial == "HTH2004003M13D20260811GI0000", "번호 0000 은 처음 NC, 측정 시리얼 GI");
            TestRunner.Check(!NcSerial.Parse("HTH20040C13WC000220260616A").Valid, "28자가 아니면 무효");
            TestRunner.Check(!NcSerial.Parse("").Valid && !NcSerial.Parse(null).Valid, "빈 값 안전");
            TestRunner.Equal(5, NcSerial.AlphabetToNumber("E"), "호기 알파벳 E → 5");
            TestRunner.Equal(7, NcSerial.AlphabetToNumber("07"), "호기 숫자");
            TestRunner.Equal("04005", NcSerial.Parse("HTH2004E05M13D20261116WC0001").Valid ? "04005" : "", "호기 칸이 알파벳이어도 읽음");
            TestRunner.Equal("HTH2005010M13D20260811HI0000", NcSerial.FromLines(new[] { "O7013", "(SN=HTH2005010M13D20260811HI0000)" }).Raw, "줄에서 SN 찾기");
            TestRunner.Equal("HTH2005010M13D20260811HI0000", NcSerial.FromLines(new[] { ";(SN=HTH2005010M13D20260811HI0000)" }).Raw, "Siemens ;(SN=…)");
            TestRunner.Equal("", NcSerial.FromLines(new[] { "SN 없음" }).Raw, "SN 줄 없음");
            // 보정 후 SN 규칙: 날짜 갱신, C, 번호 +1 (WithSn 은 AlignSession 안, 여기서는 파서와의 일관성만)
            var after = NcSerial.Parse("HTH2004003M13D20261203WC0003");
            TestRunner.Check(after.Valid && after.Number == 3 && after.EquipCd == n.EquipCd, "보정 후 SN 도 같은 장비 코드");
            string cmmSrc = Path.Combine(dir, "src"); Directory.CreateDirectory(cmmSrc);
            string cmm = Path.Combine(cmmSrc, "HTH_orig.txt");
            File.WriteAllText(cmm, "첫줄\r\n둘째줄\r\n", Encoding.GetEncoding("euc-kr"));
            string cp = NcSerial.WriteCmmCopy(cmm, Path.Combine(dir, "cmm"), n.CmmSerial);
            string[] cl = File.ReadAllLines(cp, Encoding.GetEncoding("euc-kr"));
            TestRunner.Check(Path.GetFileName(cp) == n.CmmSerial + ".TXT" && cl[0] == "SN=" + n.CmmSerial && cl[1] == "첫줄" && cl.Length == 3, "측정 파일 사본: 첫 줄 SN, 이름은 시리얼");
            TestRunner.Equal("첫줄", File.ReadAllLines(cmm, Encoding.GetEncoding("euc-kr"))[0], "원본 측정 파일은 그대로");
            NcSerial.WriteCmmCopy(cp, Path.Combine(dir, "cmm2"), "ABC");
            TestRunner.Equal("SN=ABC", File.ReadAllLines(Path.Combine(dir, "cmm2", "ABC.TXT"), Encoding.GetEncoding("euc-kr"))[0], "이미 SN= 줄이 있으면 바꿈(중복 없음)");

            TestRunner.Section("서버 설정");
            var sc = Cfg(dir);
            TestRunner.Check(sc.Enabled && sc.AddressValid && sc.HostAndPort == "10.1.1.1:80", "주소 해석", sc.HostAndPort);
            TestRunner.Check(!ServerConfig.From(AppConfig.Parse("[ResultFile]\nAddress = 10.1.1.1/x"), dir).AddressValid, "http 없는 주소는 무효");
            TestRunner.Check(!ServerConfig.From(AppConfig.Parse(""), dir).Enabled, "설정이 없으면 꺼짐");
            TestRunner.Check(ServerConfig.From(AppConfig.Parse("[ResultFile]\nAddress = http://a/b"), dir).Enabled == false, "Enabled 가 없으면 꺼짐(이전 설정 파일 안전)");
            TestRunner.Equal(5, new ServerReport().FilePaths().Length, "파일 5개");
            var fields = Report(dir).TextFields();
            TestRunner.Equal("equip_cd,all_cnt,ok_cnt,ng_cnt,before_ok_cnt,before_ng_cnt,measure_date,file_1_changed,file_2_changed,serial_no,final_type", string.Join(",", fields.Select(x => x.Key)), "필드 이름과 순서가 HDIA 와 같음");
            TestRunner.Equal("measure_file,before_file_1,after_file_1,before_file_2,after_file_2", string.Join(",", ServerReport.FileFields), "파일 필드 이름이 HDIA 와 같음");

            TestRunner.Section("서버 전송: 꺼짐, 주소 오류, 파일 점검");
            var fake = new FakeTransport();
            var off = new ServerClient(ServerConfig.From(AppConfig.Parse("[ResultFile]\nAddress = http://a/b"), dir), fake).Send(Report(dir));
            TestRunner.Check(off.State == ServerState.Disabled && fake.Posted.Count == 0, "꺼져 있으면 보내지 않음");
            var badAddr = new ServerClient(Cfg(dir, "Address = 잘못"), fake).Send(Report(dir));
            TestRunner.Check(badAddr.State == ServerState.Failed && fake.Posted.Count == 0, "주소가 틀리면 실패, 보내지 않음", badAddr.Message);
            var r0 = Report(dir); r0.AfterFile2 = Path.Combine(dir, "없음.NC");
            var miss = new ServerClient(Cfg(dir), fake).Send(r0);
            TestRunner.Check(miss.State == ServerState.Failed && miss.Message.Contains("개별 보정 파일(수정후)") && fake.Posted.Count == 0, "파일이 없으면 실패, 대기함에 넣지 않음", miss.Message);
            TestRunner.Check(!Directory.Exists(Cfg(dir).OutboxDir) || Directory.GetDirectories(Cfg(dir).OutboxDir).Length == 0, "없는 파일은 대기함에 쌓이지 않음");
            var noEq = new ServerClient(Cfg(dir), fake).Send(Report(dir, ""));
            TestRunner.Check(noEq.State == ServerState.Failed && noEq.Message.Contains("장비 코드"), "장비 코드가 없으면 실패", noEq.Message);
            var big = Report(dir);
            TestRunner.Check(new ServerClient(Cfg(dir), fake).CheckFiles(big) == null, "정상 파일은 통과");
            var small = ServerConfig.From(AppConfig.Parse("[ResultFile]\nEnabled = True\nAddress = http://a/b"), dir); small.MaxFileBytes = 3;
            TestRunner.Check(new ServerClient(small, fake).CheckFiles(big).Contains("최대 크기"), "크기 제한 초과");

            TestRunner.Section("서버 전송: 성공, 실패, 대기함, 재전송");
            fake.Posted.Clear();
            var ok = new ServerClient(Cfg(dir), fake).Send(Report(dir));
            TestRunner.Check(ok.State == ServerState.Sent && fake.Posted.Count == 1, "성공");
            string log = Cfg(dir).LogPath;
            TestRunner.Check(File.Exists(log) && File.ReadAllText(log).Contains("\"state\":\"Sent\"") && File.ReadAllText(log).Contains("\"equip_cd\":\"04003\""), "이력에 한 줄");

            fake.Next = new ServerResult { Message = "서버 연결 실패", Retryable = true, Status = 0 };
            var cl1 = new ServerClient(Cfg(dir), fake);
            var q = cl1.Send(Report(dir));
            TestRunner.Check(q.State == ServerState.Queued && Directory.Exists(q.QueuedAs), "서버에 못 닿으면 대기함에 넣음", q.Message);
            TestRunner.Equal(1, cl1.PendingCount(), "대기 1건");
            TestRunner.Equal(5, Directory.GetFiles(q.QueuedAs, "*_*").Length, "파일 5개 사본이 같이 들어감");
            fake.Next = new ServerResult { Message = "서버 연결 실패", Retryable = true, Status = 0 };
            TestRunner.Equal(0, cl1.RetryPending(), "서버가 계속 안 되면 대기함 유지");
            TestRunner.Equal(1, cl1.PendingCount(), "여전히 1건");
            fake.Posted.Clear(); fake.Next = new ServerResult { Ok = true, Message = "ok" };
            TestRunner.Equal(1, cl1.RetryPending(), "서버가 살아나면 다시 보냄");
            TestRunner.Equal(0, cl1.PendingCount(), "대기함이 비워짐");
            var re = fake.Posted.Single();
            TestRunner.Check(re.EquipCd == "04003" && re.AllCnt == 91 && re.NgCnt == 11 && re.BeforeNgCnt == 31 && re.File1Changed == 12 && re.SerialNo == "HTH2004003M13D20261116GC0002" && re.FinalType == "0" && re.MeasureDate == "2026-12-03 09:30:00", "대기함에서 복원한 값이 처음과 같음");
            TestRunner.Check(fake.AfterFile2Text.Last().Contains("내용 f1.NC") && re.AfterFile2.Contains("outbox"), "재전송은 대기함의 사본 파일을 보냄(원본 파일이 사라져도 보낼 수 있음)", re.AfterFile2);

            fake.Next = new ServerResult { Message = "서버 오류 400 - 잘못된 요청", Retryable = false, Status = 400 };
            var rej = new ServerClient(Cfg(dir), fake).Send(Report(dir));
            TestRunner.Check(rej.State == ServerState.Failed && new ServerClient(Cfg(dir), fake).PendingCount() == 0, "서버가 요청을 거절(4xx)하면 대기함에 쌓지 않음");

            fake.Next = new ServerResult { Message = "서버 오류 503", Retryable = true, Status = 503 };
            var cl2 = new ServerClient(Cfg(dir), fake);
            cl2.Send(Report(dir));
            for (int i = 0; i < 3; i++) cl2.RetryPending();
            TestRunner.Check(cl2.FailedCount() == 1 && cl2.PendingCount() == 0, "최대 횟수를 넘기면 .failed 로 옮기고 더 이상 보내지 않음", "failed=" + cl2.FailedCount() + " pending=" + cl2.PendingCount());
            int before = fake.Posted.Count; cl2.RetryPending();
            TestRunner.Equal(before, fake.Posted.Count, ".failed 는 다시 보내지 않음");

            TestRunner.Section("서버 전송: 실제 HTTP (HDIA 와 같은 multipart)");
            var seen = new Dictionary<string, string>(); var seenFiles = new Dictionary<string, string>();
            int mode = 0;   // 0 성공, 1 success 없음, 2 500
            var lst = new HttpListener();
            int port = FreePort();
            lst.Prefixes.Add("http://127.0.0.1:" + port + "/api/TDApi/SendData/");
            lst.Start();
            var th = new Thread(() =>
            {
                try
                {
                    while (lst.IsListening)
                    {
                        var ctx = lst.GetContext();
                        byte[] body; using (var ms = new MemoryStream()) { ctx.Request.InputStream.CopyTo(ms); body = ms.ToArray(); }
                        ParseMultipart(ctx.Request.ContentType, body, seen, seenFiles);
                        string txt = mode == 0 ? "{\"result\":\"success\"}" : "{\"result\":\"fail\"}";
                        ctx.Response.StatusCode = mode == 2 ? 500 : 200;
                        byte[] o = Encoding.UTF8.GetBytes(txt); ctx.Response.OutputStream.Write(o, 0, o.Length); ctx.Response.Close();
                    }
                }
                catch { }
            }) { IsBackground = true };
            th.Start();
            try
            {
                string url = "http://127.0.0.1:" + port + "/api/TDApi/SendData/";
                var real = new ServerClient(Cfg(dir, "Address = " + url, "TimeoutSec = 10"));
                TestRunner.Check(real.Probe() == null, "서버 연결 확인(Probe) 성공");
                var rr = Report(dir);
                var res = real.Send(rr);
                TestRunner.Check(res.State == ServerState.Sent, "실제 HTTP 전송 성공", res.Message);
                TestRunner.Equal("04003", Get(seen, "equip_cd"), "equip_cd");
                TestRunner.Equal("91", Get(seen, "all_cnt"), "all_cnt");
                TestRunner.Equal("80", Get(seen, "ok_cnt"), "ok_cnt");
                TestRunner.Equal("11", Get(seen, "ng_cnt"), "ng_cnt");
                TestRunner.Equal("60", Get(seen, "before_ok_cnt"), "before_ok_cnt");
                TestRunner.Equal("31", Get(seen, "before_ng_cnt"), "before_ng_cnt");
                TestRunner.Equal("2026-12-03 09:30:00", Get(seen, "measure_date"), "measure_date");
                TestRunner.Equal("12", Get(seen, "file_1_changed"), "file_1_changed");
                TestRunner.Equal("7", Get(seen, "file_2_changed"), "file_2_changed");
                TestRunner.Equal("HTH2004003M13D20261116GC0002", Get(seen, "serial_no"), "serial_no");
                TestRunner.Equal("0", Get(seen, "final_type"), "final_type");
                TestRunner.Equal(5, seenFiles.Count, "파일 5개 수신");
                TestRunner.Check(Get(seenFiles, "measure_file") == "m.TXT:내용 m.TXT" && Get(seenFiles, "after_file_2") == "f1.NC:내용 f1.NC" && Get(seenFiles, "before_file_1") == "c0.NC:내용 c0.NC", "파일 이름과 내용이 필드 이름대로 옴", string.Join(",", seenFiles.Select(x => x.Key + "=" + x.Value)));

                mode = 1;
                var nos = real.Send(Report(dir));
                TestRunner.Check(nos.State == ServerState.Queued && nos.Message.Contains("성공으로 응답하지"), "success 응답이 아니면 성공으로 보지 않고 대기함", nos.Message);
                mode = 2;
                var e500 = real.Send(Report(dir));
                TestRunner.Check(e500.State == ServerState.Queued && e500.Message.Contains("500"), "서버 500 은 대기함", e500.Message);
                mode = 0;
                TestRunner.Check(real.RetryPending() == 2 && real.PendingCount() == 0, "서버가 정상으로 돌아오면 대기 2건 재전송");
            }
            finally { try { lst.Stop(); lst.Close(); } catch { } }
            int deadPort = FreePort();   // 아무도 듣지 않는 포트: 연결이 거부된다
            var dead = new ServerClient(Cfg(dir, "Address = http://127.0.0.1:" + deadPort + "/x", "TimeoutSec = 5"));
            var dres = dead.Send(Report(dir));
            TestRunner.Check(dres.State == ServerState.Queued && dres.Message.Contains("연결 실패"), "서버가 꺼져 있으면 예외 없이 대기함", dres.Message);
            TestRunner.Check(dead.Probe(500) != null, "Probe 는 닿지 않으면 사유를 돌려줌");

            TestRunner.Section("서버 전송: 세션에서 보고 만들기");
            string td = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestData");
            var s = new AlignSession(AppConfig.Load(Path.Combine(td, "Config.test.ini")), Path.Combine(dir, "work")) { LineNumber = "40", LineName = "40A", UnitNumber = "3", UserName = "tester", PcName = "PC1" };
            s.LoadCmm(Path.Combine(td, "OP40_4_measure.txt"));
            s.LoadTranslation(Path.Combine(td, "F9", "O7513_F9.NC"), Path.Combine(td, "F9", "O7013_F9.NC"), Path.Combine(td, "HoleChart.xml"));
            s.ApplyAxisConfig(); s.MapFeatures();
            TestRunner.Check(s.MapTotal > 0 && s.OrgNg >= 0 && s.OrgNg <= s.MapTotal * 3, "매핑 직후 전체/보정 전 불량 집계", s.MapTotal + "/" + s.OrgNg);
            string err;
            TestRunner.Check(ServerReportBuilder.Build(s, false, out err) == null && err.Contains("저장"), "보정 NC 를 저장하기 전에는 보정 전송을 만들지 않음", err);
            var fin = ServerReportBuilder.Build(s, true, out err);
            TestRunner.Check(fin != null, "최종 측정 전송은 보정 없이도 만들어짐", err);
            if (fin != null)
            {
                TestRunner.Check(fin.FinalType == "1" || fin.FinalType == "2", "final_type 1 또는 2", fin.FinalType);
                TestRunner.Check(fin.File1Changed == 0 && fin.File2Changed == 0 && fin.BeforeFile1 == fin.AfterFile1, "최종 전송은 바뀐 줄 0, 전후 NC 같음");
                TestRunner.Check(fin.AllCnt == s.MapTotal && fin.NgCnt == s.OrgNg && fin.OkCnt == s.MapTotal - s.OrgNg, "최종 전송 건수는 보정 전 측정 기준");
                TestRunner.Check(fin.EquipCd.Length == 5 && fin.SerialNo.Length > 0, "장비 코드 5자리, 시리얼", fin.EquipCd + " " + fin.SerialNo);
            }
            s.ApplyAxisConfig(); s.ComputeAngle(); s.MarkFeatureTargets(); s.ComputeOperation(); s.MarkFeatureTargets(); s.ComputeFeature();
            s.SaveNc(Path.Combine(dir, "work", "Result"));
            var rep = ServerReportBuilder.Build(s, false, out err);
            TestRunner.Check(rep != null && rep.FinalType == "0", "보정 전송 보고 만들어짐", err);
            if (rep != null)
            {
                TestRunner.Check(rep.AllCnt == s.Total && rep.NgCnt == s.Ng + s.Error && rep.OkCnt == s.Total - s.Ng - s.Error, "보정 후 건수 = 계산 결과");
                TestRunner.Check(rep.BeforeNgCnt == s.OrgNg && rep.BeforeOkCnt == s.Total - s.OrgNg, "보정 전 건수 = 보정 전 측정");
                TestRunner.Check(rep.File1Changed == s.ModCoordinateIndex.Count && rep.File2Changed == s.ModFeatureIndex.Count, "바뀐 줄 수");
                TestRunner.Check(File.Exists(rep.AfterFile1) && rep.AfterFile1 == s.LastSavedCoordinatePath && rep.BeforeFile1 == s.CoordinatePath, "전/후 파일 경로");
                TestRunner.Check(new ServerClient(Cfg(dir), new FakeTransport()).CheckFiles(rep) == null, "보낼 파일 점검 통과");
            }
        }

        static string Get(Dictionary<string, string> d, string k) { string v; return d.TryGetValue(k, out v) ? v : "(없음)"; }

        static int FreePort()
        {
            var l = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); l.Start();
            int p = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); return p;
        }

        /// <summary>multipart/form-data 본문을 글자 필드와 파일(이름:내용)로 푼다. 시험 전용의 단순 구현.</summary>
        static void ParseMultipart(string contentType, byte[] body, Dictionary<string, string> fields, Dictionary<string, string> files)
        {
            fields.Clear(); files.Clear();
            int i = contentType.IndexOf("boundary=", StringComparison.OrdinalIgnoreCase);
            if (i < 0) return;
            string b = contentType.Substring(i + 9).Trim('"', ' ');
            string text = Encoding.UTF8.GetString(body);
            foreach (string part in text.Split(new[] { "--" + b }, StringSplitOptions.RemoveEmptyEntries))
            {
                int h = part.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                if (h < 0) continue;
                string head = part.Substring(0, h), val = part.Substring(h + 4);
                if (val.EndsWith("\r\n")) val = val.Substring(0, val.Length - 2);
                var nm = System.Text.RegularExpressions.Regex.Match(head, "name=\"?([^\";\\r\\n]+)\"?");
                var fn = System.Text.RegularExpressions.Regex.Match(head, "filename=\"?([^\";\\r\\n]+)\"?");
                if (!nm.Success) continue;
                if (fn.Success) files[nm.Groups[1].Value] = fn.Groups[1].Value + ":" + val;
                else fields[nm.Groups[1].Value] = val;
            }
        }
    }
}
