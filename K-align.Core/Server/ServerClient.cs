using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using KAlign.Core.Engine;

namespace KAlign.Core.Server
{
    /// <summary>서버로 한 건을 실제로 보내는 부분. 시험에서는 가짜로 바꿔 끼운다.</summary>
    public interface IServerTransport
    {
        ServerResult Post(ServerConfig cfg, ServerReport r);
    }

    /// <summary>
    /// 원본 HDIA 와 같은 방식(multipart/form-data POST): 글자 필드 11개 + 파일 5개.
    /// 성공 판정도 원본과 같다. HTTP 성공 코드이고 응답 본문에 "success" 가 들어 있어야 한다.
    /// </summary>
    public class HttpServerTransport : IServerTransport
    {
        public ServerResult Post(ServerConfig cfg, ServerReport r)
        {
            var res = new ServerResult();
            var streams = new List<Stream>();
            try
            {
                using (var handler = new HttpClientHandler { UseProxy = false })
                using (var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(cfg.TimeoutSec) })
                using (var content = new MultipartFormDataContent())
                {
                    foreach (var kv in r.TextFields()) content.Add(new StringContent(kv.Value), kv.Key);
                    string[] paths = r.FilePaths();
                    for (int i = 0; i < paths.Length; i++)
                    {
                        var fs = new FileStream(paths[i], FileMode.Open, FileAccess.Read, FileShare.Read);
                        streams.Add(fs);
                        var sc = new StreamContent(fs);
                        sc.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
                        content.Add(sc, ServerReport.FileFields[i], Path.GetFileName(paths[i]));
                    }
                    HttpResponseMessage resp = client.PostAsync(cfg.Address, content).GetAwaiter().GetResult();
                    res.Status = (int)resp.StatusCode;
                    res.Body = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult() ?? "";
                    if (!resp.IsSuccessStatusCode)
                    {
                        res.Message = "서버 오류 " + res.Status + (res.Body.Length > 0 ? " - " + Trim(res.Body) : "");
                        // 4xx(요청 자체가 잘못됨)는 같은 내용을 다시 보내도 같다. 408, 429 만 다시 시도한다.
                        res.Retryable = res.Status >= 500 || res.Status == 408 || res.Status == 429;
                        return res;
                    }
                    if (res.Body.IndexOf("success", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        res.Message = "서버가 성공으로 응답하지 않았습니다: " + Trim(res.Body);
                        res.Retryable = true;
                        return res;
                    }
                    res.Ok = true; res.Message = "서버 전송 성공";
                    return res;
                }
            }
            catch (FileNotFoundException ex) { res.Message = "전송할 파일이 없습니다: " + ex.FileName; res.Retryable = false; }
            catch (DirectoryNotFoundException ex) { res.Message = "전송할 파일이 없습니다: " + ex.Message; res.Retryable = false; }
            catch (Exception ex)
            {
                Exception e = ex is AggregateException && ex.InnerException != null ? ex.InnerException : ex;
                if (e.GetType().Name == "TaskCanceledException") res.Message = "서버 응답 시간 초과(" + cfg.TimeoutSec + "초)";
                else res.Message = "서버 연결 실패: " + e.GetType().Name + " - " + (e.InnerException != null ? e.InnerException.Message : e.Message);
            }
            finally { foreach (var s in streams) try { s.Dispose(); } catch { } }
            return res;
        }

        static string Trim(string s) { s = (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim(); return s.Length > 200 ? s.Substring(0, 200) + "…" : s; }
    }

    /// <summary>
    /// 상위 서버 전송 진행기. 서버가 꺼져 있으면 아무것도 하지 않는다.
    /// 보내기 전에 파일을 점검하고(없음, 100MB 초과), 서버에 닿지 못하면 사본과 함께 대기함(Outbox)에 넣어 두었다가 다시 보낸다.
    /// 서버 문제가 보정·장비 전송을 막지 않는다(실패해도 예외 없이 결과만 돌려준다).
    /// </summary>
    public class ServerClient
    {
        readonly ServerConfig _c;
        readonly IServerTransport _t;
        static readonly object Gate = new object();

        public ServerClient(ServerConfig c, IServerTransport t = null) { _c = c; _t = t ?? new HttpServerTransport(); }
        public ServerConfig Config { get { return _c; } }

        // ------------------------------------------------------------ 보내기
        public ServerOutcome Send(ServerReport r)
        {
            var o = new ServerOutcome();
            if (!_c.Enabled) { o.State = ServerState.Disabled; o.Message = "상위 서버 전송이 꺼져 있습니다([ResultFile] Enabled = False)."; return o; }
            if (!_c.AddressValid) { o.State = ServerState.Failed; o.Message = "상위 서버 주소가 올바르지 않습니다: [" + _c.Address + "]. Config.ini [ResultFile] Address 를 확인하세요."; Log(r, o, 0); return o; }
            string bad = CheckFiles(r);
            if (bad != null) { o.State = ServerState.Failed; o.Message = bad; Log(r, o, 0); return o; }

            ServerResult res = _t.Post(_c, r);
            o.Result = res;
            if (res.Ok) { o.State = ServerState.Sent; o.Message = res.Message; Log(r, o, 1); return o; }
            if (!res.Retryable) { o.State = ServerState.Failed; o.Message = res.Message; Log(r, o, 1); return o; }
            try
            {
                o.QueuedAs = Enqueue(r, res.Message);
                o.State = ServerState.Queued;
                o.Message = res.Message + " → 대기함에 넣었고 " + _c.RetryMinutes + "분마다 다시 보냅니다.";
            }
            catch (Exception ex) { o.State = ServerState.Failed; o.Message = res.Message + " (대기함에도 넣지 못했습니다: " + ex.Message + ")"; }
            Log(r, o, 1);
            return o;
        }

        /// <summary>서버 주소의 호스트와 포트에 TCP 로 닿는지만 본다. 데이터를 보내지 않으므로 서버에 기록이 남지 않는다. 닿으면 null, 아니면 사유.</summary>
        public string Probe(int timeoutMs = 2000)
        {
            if (!_c.AddressValid) return "주소가 올바르지 않습니다";
            Uri u = new Uri(_c.Address);
            try
            {
                using (var tcp = new System.Net.Sockets.TcpClient())
                {
                    IAsyncResult ar = tcp.BeginConnect(u.Host, u.Port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(timeoutMs)) return "응답 없음(" + timeoutMs / 1000 + "초)";
                    tcp.EndConnect(ar);
                    return null;
                }
            }
            catch (Exception ex) { return ex.Message; }
        }

        /// <summary>보낼 파일 점검. 문제가 없으면 null</summary>
        public string CheckFiles(ServerReport r)
        {
            string[] names = { "측정 파일", "좌표계 보정 파일(수정전)", "좌표계 보정 파일(수정후)", "개별 보정 파일(수정전)", "개별 보정 파일(수정후)" };
            string[] p = r.FilePaths();
            for (int i = 0; i < p.Length; i++)
            {
                if (string.IsNullOrEmpty(p[i]) || !File.Exists(p[i])) return names[i] + "이 없거나 경로에 존재하지 않습니다: " + p[i];
                long len = new FileInfo(p[i]).Length;
                if (len > _c.MaxFileBytes) return names[i] + "의 크기(" + len + ")가 최대 크기(" + _c.MaxFileBytes + ")를 넘었습니다.";
            }
            if (string.IsNullOrEmpty(r.EquipCd)) return "장비 코드(공정+호기)를 알 수 없어 서버로 보낼 수 없습니다.";
            return null;
        }

        // ------------------------------------------------------------ 대기함
        const string MetaName = "report.txt";

        string Enqueue(ServerReport r, string why)
        {
            lock (Gate)
            {
                string id = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "_" + Sanitize(r.EquipCd) + "_f" + r.FinalType;
                string dir = Path.Combine(_c.OutboxDir, id);
                Directory.CreateDirectory(dir);
                var sb = new StringBuilder();
                string[] paths = r.FilePaths();
                var local = new string[5];
                for (int i = 0; i < 5; i++)
                {
                    local[i] = Path.Combine(dir, (i + 1) + "_" + Path.GetFileName(paths[i]));
                    File.Copy(paths[i], local[i], true);
                }
                foreach (var kv in r.TextFields()) sb.AppendLine(kv.Key + "=" + Esc(kv.Value));
                for (int i = 0; i < 5; i++) sb.AppendLine(ServerReport.FileFields[i] + "=" + Esc(Path.GetFileName(local[i])));
                sb.AppendLine("machine=" + Esc(r.Machine)); sb.AppendLine("user=" + Esc(r.User)); sb.AppendLine("pc=" + Esc(r.Pc));
                sb.AppendLine("queued_at=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine("attempts=1");
                sb.AppendLine("last_error=" + Esc(why));
                File.WriteAllText(Path.Combine(dir, MetaName), sb.ToString(), new UTF8Encoding(false));
                return dir;
            }
        }

        static string Sanitize(string s) { var sb = new StringBuilder(); foreach (char c in s ?? "") sb.Append(char.IsLetterOrDigit(c) ? c : '_'); return sb.Length == 0 ? "x" : sb.ToString(); }
        static string Esc(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n"); }
        static string Unesc(string s) { return (s ?? "").Replace("\\n", "\n").Replace("\\r", "\r").Replace("\\\\", "\\"); }

        public int PendingCount()
        {
            try { return Directory.Exists(_c.OutboxDir) ? Directory.GetDirectories(_c.OutboxDir).Length - FailedCount() : 0; }
            catch { return 0; }
        }

        public int FailedCount()
        {
            try { return Directory.Exists(_c.OutboxDir) ? Directory.GetDirectories(_c.OutboxDir, "*.failed").Length : 0; }
            catch { return 0; }
        }

        /// <summary>대기함의 것을 오래된 순서로 다시 보낸다. 한 번 호출에 서버가 닿지 않으면 나머지는 멈춘다. 돌려주는 값: 이번에 성공한 건수</summary>
        public int RetryPending(Action<string> note = null)
        {
            if (!_c.Enabled || !_c.AddressValid || !Directory.Exists(_c.OutboxDir)) return 0;
            int sent = 0;
            lock (Gate)
            {
                var dirs = new List<string>(Directory.GetDirectories(_c.OutboxDir));
                dirs.Sort(StringComparer.Ordinal);
                foreach (string dir in dirs)
                {
                    if (dir.EndsWith(".failed", StringComparison.OrdinalIgnoreCase)) continue;
                    var meta = ReadMeta(Path.Combine(dir, MetaName));
                    if (meta == null) { SafeRename(dir, dir + ".failed"); continue; }
                    var r = FromMeta(dir, meta);
                    int attempts; int.TryParse(Get(meta, "attempts"), out attempts);
                    string bad = CheckFiles(r);
                    ServerResult res = bad != null ? new ServerResult { Message = bad, Retryable = false } : _t.Post(_c, r);
                    attempts++;
                    var o = new ServerOutcome { Result = res };
                    if (res.Ok)
                    {
                        o.State = ServerState.Sent; o.Message = "대기함에서 다시 보내 성공";
                        Log(r, o, attempts);
                        try { Directory.Delete(dir, true); } catch { }
                        sent++;
                        if (note != null) note("서버 재전송 성공: " + r.EquipCd + " " + r.SerialNo);
                        continue;
                    }
                    o.State = ServerState.Failed; o.Message = res.Message;
                    if (!res.Retryable || attempts >= _c.MaxAttempts)
                    {
                        Log(r, o, attempts);
                        SafeRename(dir, dir + ".failed");
                        if (note != null) note("서버 재전송 포기: " + r.EquipCd + " " + r.SerialNo + " - " + res.Message);
                        continue;
                    }
                    meta["attempts"] = attempts.ToString(CultureInfo.InvariantCulture); meta["last_error"] = res.Message;
                    WriteMeta(Path.Combine(dir, MetaName), meta);
                    Log(r, o, attempts);
                    if (res.Status == 0) break;     // 서버에 닿지 못했다: 나머지도 같으니 다음 주기에
                }
            }
            return sent;
        }

        static void SafeRename(string a, string b) { try { Directory.Move(a, b); } catch { } }

        static SortedDictionary<string, string> ReadMeta(string path)
        {
            if (!File.Exists(path)) return null;
            var d = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (string l in File.ReadAllLines(path, Encoding.UTF8))
            {
                int i = l.IndexOf('=');
                if (i > 0) d[l.Substring(0, i)] = Unesc(l.Substring(i + 1));
            }
            return d;
        }

        static void WriteMeta(string path, SortedDictionary<string, string> d)
        {
            var sb = new StringBuilder();
            foreach (var kv in d) sb.AppendLine(kv.Key + "=" + Esc(kv.Value));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        static string Get(IDictionary<string, string> d, string k) { string v; return d.TryGetValue(k, out v) ? v : ""; }

        static ServerReport FromMeta(string dir, IDictionary<string, string> m)
        {
            Func<string, int> n = k => { int v; int.TryParse(Get(m, k), NumberStyles.Integer, CultureInfo.InvariantCulture, out v); return v; };
            return new ServerReport
            {
                EquipCd = Get(m, "equip_cd"), AllCnt = n("all_cnt"), OkCnt = n("ok_cnt"), NgCnt = n("ng_cnt"), BeforeOkCnt = n("before_ok_cnt"), BeforeNgCnt = n("before_ng_cnt"),
                MeasureDate = Get(m, "measure_date"), File1Changed = n("file_1_changed"), File2Changed = n("file_2_changed"), SerialNo = Get(m, "serial_no"), FinalType = Get(m, "final_type"),
                MeasureFile = Path.Combine(dir, Get(m, "measure_file")), BeforeFile1 = Path.Combine(dir, Get(m, "before_file_1")), AfterFile1 = Path.Combine(dir, Get(m, "after_file_1")),
                BeforeFile2 = Path.Combine(dir, Get(m, "before_file_2")), AfterFile2 = Path.Combine(dir, Get(m, "after_file_2")),
                Machine = Get(m, "machine"), User = Get(m, "user"), Pc = Get(m, "pc")
            };
        }

        // ------------------------------------------------------------ 이력 (줄마다 JSON)
        void Log(ServerReport r, ServerOutcome o, int attempt)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_c.LogPath));
                var kv = new List<string>();
                Action<string, string> s = (k, v) => kv.Add("\"" + k + "\":\"" + ApplyLog.Esc(v) + "\"");
                s("at", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                s("state", o.State.ToString()); s("message", o.Message);
                s("address", _c.Address); s("equip_cd", r.EquipCd); s("machine", r.Machine); s("serial_no", r.SerialNo); s("final_type", r.FinalType);
                kv.Add("\"all_cnt\":" + r.AllCnt); kv.Add("\"ok_cnt\":" + r.OkCnt); kv.Add("\"ng_cnt\":" + r.NgCnt);
                kv.Add("\"before_ok_cnt\":" + r.BeforeOkCnt); kv.Add("\"before_ng_cnt\":" + r.BeforeNgCnt);
                kv.Add("\"file_1_changed\":" + r.File1Changed); kv.Add("\"file_2_changed\":" + r.File2Changed);
                kv.Add("\"http\":" + (o.Result != null ? o.Result.Status : 0)); kv.Add("\"attempt\":" + attempt);
                s("user", r.User); s("pc", r.Pc);
                File.AppendAllText(_c.LogPath, "{" + string.Join(",", kv.ToArray()) + "}" + Environment.NewLine, new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
