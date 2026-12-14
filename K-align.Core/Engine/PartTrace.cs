using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace KAlign.Core.Engine
{
    /// <summary>파트트래킹이 기록한 통과 한 건 (/plc_history 한 줄)</summary>
    public class PassEvent
    {
        public string Plc = "", Point = "", Sn = "", Fsn = "";
        public DateTime At;
        public int Model;
        /// <summary>40A-3 같은 호기 지점이면 공정 40, 호기 3. 아니면 0.</summary>
        public int Op, Unit;
        public bool IsMachinePoint { get { return Op > 0 && Unit > 0; } }
        /// <summary>OP40-03 형식. 호기 지점이 아니면 빈 문자열.</summary>
        public string Machine { get { return IsMachinePoint ? "OP" + Op.ToString("D2") + "-" + Unit.ToString("D2") : ""; } }
    }

    /// <summary>NC 반영 기록(ApplyLog 파일 한 줄)을 읽은 값</summary>
    public class ApplyEntry
    {
        public string Event = "", Machine = "", CoordAfterSn = "", FeatureAfterSn = "", CoordBeforeSn = "", FeatureBeforeSn = "", User = "", Pc = "", Note = "", Source = "";
        public DateTime At;
    }

    public enum NcMatchKind { None, Found, BeforeFirstRecord, NoRecords, NoMachinePass }

    /// <summary>부품 시리얼 한 개를 가공 호기별로 풀고, 그 가공 시각에 유효했던 NC 를 반영 기록에서 찾은 결과 한 줄</summary>
    public class TraceRow
    {
        public PassEvent Pass;
        public ApplyEntry Nc;               // 가공 시각 직전에 반영된 기록(없으면 null)
        public ApplyEntry NextNc;           // 가공 시각 직후에 반영된 기록(없으면 null) — 시각 근처 변경 여부 확인용
        public NcMatchKind Kind;
        public double MinutesSinceApply;    // 반영 후 가공까지 걸린 분
        public string Warning = "";
    }

    /// <summary>시리얼 한 개의 조회 결과 전체: 통과 이력, 호기별 NC 매칭, 요약 값</summary>
    public class PartResult
    {
        public string Serial = "";
        public bool ViaFsn;
        public string Error = "";
        public List<PassEvent> Passes = new List<PassEvent>();
        public List<TraceRow> Rows = new List<TraceRow>();

        public bool Found { get { return Passes.Count > 0; } }
        public PassEvent First { get { return Passes.Count > 0 ? Passes[0] : null; } }
        public PassEvent Last { get { return Passes.Count > 0 ? Passes[Passes.Count - 1] : null; } }
        public string FinalSn { get { foreach (var p in Passes) if (!string.IsNullOrEmpty(p.Fsn)) return p.Fsn; return ""; } }
        /// <summary>가장 많이 나온 기종 번호(한 부품이 여러 기종 값을 가질 일은 없지만 방어한다).</summary>
        public int Model { get { return Passes.Count > 0 ? Passes[Passes.Count - 1].Model : 0; } }
        public int MachineCount { get { int n = 0; foreach (var r in Rows) if (r.Pass != null) n++; return n; } }
        public int LinkedCount { get { int n = 0; foreach (var r in Rows) if (r.Kind == NcMatchKind.Found && r.Warning.Length == 0) n++; return n; } }
        public int CheckCount { get { int n = 0; foreach (var r in Rows) if (r.Kind == NcMatchKind.Found && r.Warning.Length > 0) n++; return n; } }
        public int MissingCount { get { return MachineCount - LinkedCount - CheckCount; } }

        /// <summary>목록에 보일 한 단어 상태</summary>
        public string Status
        {
            get
            {
                if (Error.Length > 0) return "조회 실패";
                if (!Found) return "이력 없음";
                if (MachineCount == 0) return "가공 전";
                if (MissingCount == 0 && CheckCount == 0) return "전체 연계";
                if (LinkedCount + CheckCount == 0) return "기록 없음";
                return "일부 연계";
            }
        }

        /// <summary>이 부품이 거친 가공 공정 번호(40, 50, 60 …)를 작은 것부터. 같은 공정을 여러 번 지나면 한 번만.</summary>
        public List<int> Ops { get { return Rows.Where(r => r.Pass != null).Select(r => r.Pass.Op).Distinct().OrderBy(x => x).ToList(); } }

        /// <summary>공정 번호(예 40)에서 이 부품이 가공된 호기 한 건(가장 늦은 통과). 지나지 않았으면 null.</summary>
        public TraceRow RowOfOp(int op)
        {
            TraceRow best = null;
            foreach (var r in Rows) if (r.Pass != null && r.Pass.Op == op && (best == null || r.Pass.At > best.Pass.At)) best = r;
            return best;
        }

        /// <summary>가장 최근에 통과한 공정/지점을 사람이 읽는 말로. 예: HTH20-60A 60A-1</summary>
        public string LastPlace { get { return Last == null ? "" : Last.Plc + " " + Last.Point; } }
    }

    public static class PartTrace
    {
        /// <summary>서버의 /models 응답(["세타 MPI", ...])을 읽어 기종 번호(1부터) → 이름 표로 만든다.</summary>
        public static Dictionary<int, string> ParseModels(string json)
        {
            var map = new Dictionary<int, string>();
            if (string.IsNullOrEmpty(json)) return map;
            int i = json.IndexOf('[');
            if (i < 0) return map;
            int n = 0; bool inStr = false; var sb = new StringBuilder();
            for (int k = i + 1; k < json.Length; k++)
            {
                char c = json[k];
                if (inStr)
                {
                    if (c == '\\' && k + 1 < json.Length) { sb.Append(json[++k]); continue; }
                    if (c == '"') { inStr = false; n++; string name = sb.ToString().Trim(); if (name.Length > 0) map[n] = Unescape(name); sb.Clear(); continue; }
                    sb.Append(c);
                }
                else if (c == '"') inStr = true;
                else if (c == ']') break;
            }
            return map;
        }

        public static Dictionary<int, string> FetchModels(string baseUrl, int timeoutMs)
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(baseUrl.TrimEnd('/') + "/models");
                req.Method = "GET"; req.Timeout = timeoutMs; req.ReadWriteTimeout = timeoutMs;
                using (var res = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(res.GetResponseStream(), Encoding.UTF8))
                    return ParseModels(sr.ReadToEnd());
            }
            catch { return new Dictionary<int, string>(); }
        }

        /// <summary>붙여 넣은 글에서 시리얼 목록을 뽑는다. 줄바꿈, 쉼표, 세미콜론, 탭, 공백으로 나누고 중복과 빈 값은 뺀다(처음 나온 순서 유지).</summary>
        public static List<string> SplitSerials(string text)
        {
            var list = new List<string>(); var seen = new HashSet<string>();
            if (string.IsNullOrEmpty(text)) return list;
            foreach (string t in text.Split(new[] { '\r', '\n', ',', ';', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string s = t.Trim().Trim('"', '\'');
                if (s.Length == 0 || !seen.Add(s)) continue;
                list.Add(s);
            }
            return list;
        }

        /// <summary>시리얼 한 개를 서버에서 읽어 NC 매칭까지 마친 결과를 돌려준다. 실패해도 예외를 던지지 않고 Error 에 사유를 담는다.</summary>
        public static PartResult Lookup(string baseUrl, string serial, List<ApplyEntry> applies, int timeoutMs, double maxAgeDays)
        {
            var r = new PartResult { Serial = serial };
            string err; bool viaFsn;
            r.Passes = FetchHistoryAny(baseUrl, serial, timeoutMs, out err, out viaFsn);
            r.ViaFsn = viaFsn;
            if (err != null) { r.Error = err; return r; }
            if (r.Passes.Count > 0) r.Rows = Match(r.Passes, applies, maxAgeDays);
            return r;
        }

        /// <summary>여러 시리얼을 차례로(서버에 부담을 주지 않도록 한 번에 하나씩) 조회한다. progress 는 (끝난 개수, 전체)를 알려 준다.</summary>
        public static List<PartResult> LookupMany(string baseUrl, List<string> serials, List<ApplyEntry> applies, int timeoutMs, double maxAgeDays,
            Action<int, int> progress = null, Func<bool> cancelled = null)
        {
            var res = new List<PartResult>();
            for (int i = 0; i < serials.Count; i++)
            {
                if (cancelled != null && cancelled()) break;
                res.Add(Lookup(baseUrl, serials[i], applies, timeoutMs, maxAgeDays));
                if (progress != null) progress(i + 1, serials.Count);
            }
            return res;
        }

        /// <summary>결과 전체를 표(탭 구분 텍스트)로. 엑셀에 붙여 넣기 좋은 형식이며 시리얼×호기 단위로 한 줄이다.</summary>
        public static string ToTsv(List<PartResult> results, Dictionary<int, string> models)
        {
            var sb = new StringBuilder();
            sb.AppendLine("부품 S/N\t완성 S/N\t기종번호\t기종\t상태\t공정\t가공 시각\t호기\tO7513 NC\tO7013 NC\tNC 반영 시각\t판정\t경고");
            foreach (PartResult r in results)
            {
                string mn = ModelName(models, r.Model);
                if (r.Rows.Count == 0)
                {
                    sb.AppendLine(string.Join("\t", new[] { r.Serial, r.FinalSn, r.Found ? r.Model.ToString() : "", mn, r.Status, "", "", "", "", "", "", "", r.Error }));
                    continue;
                }
                foreach (TraceRow t in r.Rows)
                {
                    if (t.Pass == null) { sb.AppendLine(string.Join("\t", new[] { r.Serial, r.FinalSn, r.Model.ToString(), mn, r.Status, "", "", "", "", "", "", "호기 통과 없음", "" })); continue; }
                    sb.AppendLine(string.Join("\t", new[]
                    {
                        r.Serial, r.FinalSn, r.Model.ToString(), mn, r.Status, "OP" + t.Pass.Op, t.Pass.At.ToString("yyyy-MM-dd HH:mm:ss"), t.Pass.Machine,
                        t.Nc != null ? t.Nc.CoordAfterSn : "", t.Nc != null ? t.Nc.FeatureAfterSn : "",
                        t.Nc != null ? t.Nc.At.ToString("yyyy-MM-dd HH:mm:ss") : "", Verdict(t), t.Warning
                    }));
                }
            }
            return sb.ToString();
        }

        /// <summary>NC 시리얼의 모델 번호. HTH2004003M13D20261116WC0002 → 13. 읽지 못하면 0.</summary>
        public static int NcModelOf(string ncSn)
        {
            if (string.IsNullOrEmpty(ncSn)) return 0;
            Match m = Regex.Match(ncSn, @"M(\d+)D?\d{8}[A-Z][A-Z]\d{4}$");
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        public static string ModelName(Dictionary<int, string> models, int model)
        {
            string n;
            if (models != null && models.TryGetValue(model, out n)) return n;
            return model > 0 ? "기종 " + model : "";
        }

        public static string Verdict(TraceRow t)
        {
            if (t == null || t.Pass == null) return "";
            if (t.Kind == NcMatchKind.Found) return t.Warning.Length > 0 ? "확인 필요" : "연계됨";
            return t.Kind == NcMatchKind.BeforeFirstRecord ? "기록 이전" : "기록 없음";
        }

        static readonly Regex PointRx = new Regex(@"^(\d{2,3})[AB]-(\d{1,2})$", RegexOptions.IgnoreCase);

        /// <summary>지점 이름에서 공정과 호기를 읽는다. 40A-3 → (40, 3), 50B-7 → (50, 7). 그 밖(IN, OUT, BLOW, SPC, 20A)은 (0, 0).</summary>
        public static bool ParsePoint(string point, out int op, out int unit)
        {
            op = 0; unit = 0;
            if (string.IsNullOrEmpty(point)) return false;
            Match m = PointRx.Match(point.Trim());
            if (!m.Success) return false;
            op = int.Parse(m.Groups[1].Value); unit = int.Parse(m.Groups[2].Value);
            return true;
        }

        // ---------------------------------------------------------------- 파트트래킹 응답(JSON) 읽기
        public static List<PassEvent> ParseHistory(string json)
        {
            var list = new List<PassEvent>();
            if (string.IsNullOrEmpty(json)) return list;
            // 응답: {"data":[{...}, {...}], ...}. 객체 단위로 나눠 필드를 읽는다(외부 JSON 라이브러리 없이).
            int d = json.IndexOf("\"data\"", StringComparison.Ordinal);
            if (d < 0) return list;
            foreach (string obj in SplitObjects(json.Substring(d)))
            {
                var e = new PassEvent
                {
                    Plc = Str(obj, "plc_name"), Point = Str(obj, "point"), Sn = Str(obj, "sn"), Fsn = Str(obj, "fsn")
                };
                int mdl; int.TryParse(Str(obj, "model"), out mdl); e.Model = mdl;
                DateTime t;
                if (!DateTime.TryParse(Str(obj, "timestamp"), CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) continue;
                e.At = t;
                int op, unit;
                if (ParsePoint(e.Point, out op, out unit)) { e.Op = op; e.Unit = unit; }
                list.Add(e);
            }
            list.Sort((a, b) => a.At.CompareTo(b.At));
            return list;
        }

        /// <summary>가장 바깥 배열 안의 중괄호 객체를 문자열 단위로 나눈다(문자열 안의 중괄호는 무시).</summary>
        static IEnumerable<string> SplitObjects(string s)
        {
            int depth = 0, start = -1; bool inStr = false;
            int arr = s.IndexOf('[');
            if (arr < 0) yield break;
            for (int i = arr + 1; i < s.Length; i++)
            {
                char c = s[i];
                if (inStr) { if (c == '\\') i++; else if (c == '"') inStr = false; continue; }
                if (c == '"') { inStr = true; continue; }
                if (c == '{') { if (depth++ == 0) start = i; }
                else if (c == '}') { if (--depth == 0 && start >= 0) { yield return s.Substring(start, i - start + 1); start = -1; } }
                else if (c == ']' && depth == 0) yield break;
            }
        }

        /// <summary>객체 문자열에서 "key": 값 을 읽는다. 문자열은 따옴표를 벗기고, 숫자/null 은 그대로 돌려준다(null → 빈 문자열).</summary>
        public static string Str(string obj, string key)
        {
            Match m = Regex.Match(obj, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(\"((?:[^\"\\\\]|\\\\.)*)\"|null|[-0-9.eE+]+|true|false)");
            if (!m.Success) return "";
            if (m.Groups[2].Success) return Unescape(m.Groups[2].Value);
            string v = m.Groups[1].Value;
            return v == "null" ? "" : v;
        }

        static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    if (n == 'n') sb.Append('\n'); else if (n == 't') sb.Append('\t'); else if (n == 'r') sb.Append('\r');
                    else if (n == 'u' && i + 4 < s.Length) { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
                    else sb.Append(n);
                }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }

        // ---------------------------------------------------------------- NC 반영 기록 읽기
        public static List<ApplyEntry> ReadApplyLog(string path)
        {
            var list = new List<ApplyEntry>();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return list;
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                if (line.Length < 2 || line[0] != '{') continue;
                DateTime t;
                if (!DateTime.TryParse(Str(line, "at"), CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) continue;
                list.Add(new ApplyEntry
                {
                    Event = Str(line, "event"), At = t, Machine = Str(line, "machine"),
                    CoordBeforeSn = Str(line, "coord_before_sn"), CoordAfterSn = Str(line, "coord_after_sn"),
                    FeatureBeforeSn = Str(line, "feature_before_sn"), FeatureAfterSn = Str(line, "feature_after_sn"),
                    User = Str(line, "user"), Pc = Str(line, "pc"), Note = Str(line, "note"), Source = path
                });
            }
            return list;
        }

        /// <summary>여러 PC 의 기록 파일을 합친다. 같은 호기·시각·NC 시리얼이 여러 번 있으면(저장과 전송) 시각이 이른 것을 그 NC 의 반영 시각으로 본다.</summary>
        public static List<ApplyEntry> Merge(IEnumerable<List<ApplyEntry>> sources)
        {
            var all = new List<ApplyEntry>();
            foreach (var s in sources) all.AddRange(s);
            all.Sort((a, b) => a.At.CompareTo(b.At));
            return all;
        }

        // ---------------------------------------------------------------- 매칭
        /// <summary>
        /// 부품의 통과 이력에서 호기 지점(40A-3 등) 통과마다, 그 시각 직전에 그 호기에 반영된 NC 를 찾는다.
        /// 기준은 "가공 시각 이전에 반영된 가장 늦은 기록"이다. 반영과 가공이 같은 호기에서만 비교한다.
        /// 반영 후 가공까지 maxAgeDays 일이 넘으면 오래된 기록이라 경고만 붙인다(찾기는 한다).
        /// </summary>
        public static List<TraceRow> Match(List<PassEvent> passes, List<ApplyEntry> applies, double maxAgeDays = 30)
        {
            var rows = new List<TraceRow>();
            foreach (PassEvent p in passes)
            {
                if (!p.IsMachinePoint) continue;
                var row = new TraceRow { Pass = p, Kind = NcMatchKind.NoRecords };
                ApplyEntry best = null, next = null; bool any = false;
                foreach (ApplyEntry a in applies)
                {
                    if (a.Machine != p.Machine) continue;
                    any = true;
                    if (a.At <= p.At) { if (best == null || a.At >= best.At) best = a; }
                    else { if (next == null || a.At < next.At) next = a; }
                }
                row.Nc = best; row.NextNc = next;
                if (best != null)
                {
                    row.Kind = NcMatchKind.Found;
                    row.MinutesSinceApply = (p.At - best.At).TotalMinutes;
                    if (row.MinutesSinceApply > maxAgeDays * 1440) row.Warning = "반영한 지 " + Math.Round(row.MinutesSinceApply / 1440) + "일 지난 기록";
                    if (next != null && (next.At - p.At).TotalMinutes < 30) row.Warning = Join(row.Warning, "가공 후 30분 안에 NC 가 다시 반영됨(전환 시점일 수 있음)");
                    if (best.At.Date == p.At.Date && row.MinutesSinceApply < 10) row.Warning = Join(row.Warning, "반영 직후 가공(설비에 실제로 올라갔는지 확인 필요)");
                }
                else if (any) row.Kind = NcMatchKind.BeforeFirstRecord;
                rows.Add(row);
            }
            if (rows.Count == 0) rows.Add(new TraceRow { Kind = NcMatchKind.NoMachinePass });
            return rows;
        }

        static string Join(string a, string b) { return string.IsNullOrEmpty(a) ? b : a + " | " + b; }

        // ---------------------------------------------------------------- 서버 호출
        /// <summary>파트트래킹 서버에서 부품 시리얼의 통과 이력을 읽는다(읽기 전용 GET).</summary>
        public static List<PassEvent> FetchHistory(string baseUrl, string serial, int timeoutMs, out string error)
        {
            error = null;
            try
            {
                string url = baseUrl.TrimEnd('/') + "/plc_history?sn=" + Uri.EscapeDataString(serial.Trim()) + "&rows=500&sidx=timestamp&sord=asc&jump=1";
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET"; req.Timeout = timeoutMs; req.ReadWriteTimeout = timeoutMs;
                using (var res = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(res.GetResponseStream(), Encoding.UTF8))
                    return ParseHistory(sr.ReadToEnd());
            }
            catch (Exception ex) { error = ex.Message; return new List<PassEvent>(); }
        }

        /// <summary>완성 시리얼(fsn)로도 찾을 수 있게 한다. sn 으로 없으면 fsn 으로 다시 읽는다.</summary>
        public static List<PassEvent> FetchHistoryAny(string baseUrl, string serial, int timeoutMs, out string error, out bool viaFsn)
        {
            viaFsn = false;
            var r = FetchHistory(baseUrl, serial, timeoutMs, out error);
            if (r.Count > 0 || error != null) return r;
            try
            {
                string url = baseUrl.TrimEnd('/') + "/plc_history?fsn=" + Uri.EscapeDataString(serial.Trim()) + "&rows=500&sidx=timestamp&sord=asc&jump=1";
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET"; req.Timeout = timeoutMs; req.ReadWriteTimeout = timeoutMs;
                using (var res = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(res.GetResponseStream(), Encoding.UTF8))
                { r = ParseHistory(sr.ReadToEnd()); viaFsn = r.Count > 0; return r; }
            }
            catch (Exception ex) { error = ex.Message; return new List<PassEvent>(); }
        }
    }
}
