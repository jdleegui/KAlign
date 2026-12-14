using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace KAlign.Core.Engine
{
    /// <summary>
    /// NC 반영 기록. 보정 NC 를 저장하거나 설비로 전송하는 시점에 "어느 호기에 어떤 NC 시리얼이 언제 반영됐는가"를 한 줄(JSON)로 남긴다.
    /// 파트트래킹(가공품 시리얼 + 호기 + 통과 시각)과 맞물려 가공품에 쓰인 NC 를 찾는 데 쓴다.
    /// 파일은 추가만 하고 고치지 않는다(UTF-8, 줄마다 JSON 한 개).
    /// </summary>
    public class ApplyRecord
    {
        public string Event = "";            // save(보정 NC 저장) / send(설비 전송)
        public DateTime At;                  // 기록 시각(이 컴퓨터 시계)
        public string Machine = "";          // 예: OP40-03
        public string LineNumber = "", LineName = "", Unit = "";
        public string CoordBeforeSn = "", CoordAfterSn = "";   // 좌표계(O7513) 전후 SN
        public string FeatureBeforeSn = "", FeatureAfterSn = "";  // 개별(O7013) 전후 SN
        public string CoordFile = "", FeatureFile = "";        // 저장된(또는 전송한) 파일 경로
        public string CoordSha1 = "", FeatureSha1 = "";
        public int CoordChanged, FeatureChanged;              // 바뀐 줄 수
        public string MeasureFile = "", MeasureSn = "", MeasuredAt = "";
        public string User = "", Pc = "";
        public string Note = "";
    }

    public static class ApplyLog
    {
        static readonly Regex SnRx = new Regex(@"\(SN=([A-Z0-9]+)\)", RegexOptions.IgnoreCase);

        /// <summary>파일 앞쪽 줄에서 (SN=...) 를 찾는다. 없으면 빈 문자열.</summary>
        public static string FindSn(string[] lines)
        {
            if (lines == null) return "";
            for (int i = 0; i < Math.Min(lines.Length, 12); i++)
            {
                Match m = SnRx.Match(lines[i] ?? "");
                if (m.Success) return m.Groups[1].Value;
            }
            return "";
        }

        /// <summary>NC 시리얼에서 호기를 읽는다. 예 HTH2004003M13D20261116WC0002 → OP40-03. 형식이 다르면 빈 문자열.</summary>
        public static string MachineFromSn(string sn)
        {
            if (string.IsNullOrEmpty(sn)) return "";
            // HTH20 + 공정(3자리 040) + 호기(2자리 03) + M모델 + [D] + 날짜8 + 종류(W/H) + 상태(I/C) + 번호4
            Match m = Regex.Match(sn, @"^HTH20(\d{3})(\d{2})M\d+D?\d{8}[A-Z][A-Z]\d{4}$");
            if (!m.Success) return "";
            return "OP" + int.Parse(m.Groups[1].Value).ToString("D2") + "-" + m.Groups[2].Value;
        }

        public static string Sha1(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "";
                using (var sha = SHA1.Create())
                using (var fs = File.OpenRead(path))
                {
                    var h = sha.ComputeHash(fs);
                    var sb = new StringBuilder();
                    foreach (byte b in h) sb.Append(b.ToString("x2"));
                    return sb.ToString();
                }
            }
            catch { return ""; }
        }

        public static string Esc(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (c == '"') sb.Append("\\\"");
                else if (c == '\\') sb.Append("\\\\");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < 0x20) sb.Append("\\u" + ((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        public static string ToJson(ApplyRecord r)
        {
            var kv = new List<string>();
            Action<string, string> s = (k, v) => kv.Add("\"" + k + "\":\"" + Esc(v) + "\"");
            Action<string, int> n = (k, v) => kv.Add("\"" + k + "\":" + v);
            s("event", r.Event);
            s("at", r.At.ToString("yyyy-MM-dd HH:mm:ss"));
            s("machine", r.Machine); s("line", r.LineNumber); s("line_name", r.LineName); s("unit", r.Unit);
            s("coord_before_sn", r.CoordBeforeSn); s("coord_after_sn", r.CoordAfterSn);
            s("feature_before_sn", r.FeatureBeforeSn); s("feature_after_sn", r.FeatureAfterSn);
            s("coord_file", r.CoordFile); s("feature_file", r.FeatureFile);
            s("coord_sha1", r.CoordSha1); s("feature_sha1", r.FeatureSha1);
            n("coord_changed", r.CoordChanged); n("feature_changed", r.FeatureChanged);
            s("measure_file", r.MeasureFile); s("measure_sn", r.MeasureSn); s("measured_at", r.MeasuredAt);
            s("user", r.User); s("pc", r.Pc); s("note", r.Note);
            return "{" + string.Join(",", kv.ToArray()) + "}";
        }

        /// <summary>한 줄을 파일 끝에 덧붙인다. 실패해도 예외를 던지지 않고 false 를 돌려준다(보정 작업을 막지 않는다).</summary>
        public static bool Append(string logPath, ApplyRecord r, out string error)
        {
            error = null;
            try
            {
                string dir = Path.GetDirectoryName(logPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                using (var fs = new FileStream(logPath, FileMode.Append, FileAccess.Write, FileShare.Read))
                using (var w = new StreamWriter(fs, new UTF8Encoding(false)))
                    w.WriteLine(ToJson(r));
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }
    }
}
