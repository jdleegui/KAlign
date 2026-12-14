using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace KAlign.Core.Transfer
{
    /// <summary>
    /// 폴더·파일 이름 템플릿 해석. 보관 파일에 전송일자, 생성일자, 공정, 호기 라벨을 붙이는 규칙이다.
    /// 토큰: {op} OP40, {line} 40A, {machine} OP40-03, {unit} 03, {prog} O7513, {kind} COORD/FEAT, {sn} NC 시리얼,
    ///       {sendDate} 20261203, {sendTime} 093000, {sent} 20261203-093000, {createdDate}, {createdTime}, {created}
    /// </summary>
    public static class TransferLabel
    {
        public const string DefaultFolder = @"{op}\{machine}\{sendDate}";
        public const string DefaultFile = "{prog}_{machine}_C{created}_S{sent}";
        static readonly Regex Tok = new Regex(@"\{(\w+)\}");
        static readonly string[] Known = { "op", "line", "machine", "unit", "prog", "kind", "sn", "sendDate", "sendTime", "sent", "createdDate", "createdTime", "created" };

        /// <summary>모르는 토큰이 있으면 false 와 그 토큰 이름</summary>
        public static bool IsValid(string template, out string badToken)
        {
            badToken = null;
            if (string.IsNullOrWhiteSpace(template)) { badToken = "(비어 있음)"; return false; }
            foreach (Match m in Tok.Matches(template))
                if (Array.IndexOf(Known, m.Groups[1].Value) < 0) { badToken = m.Groups[1].Value; return false; }
            return true;
        }

        public static string Value(string token, TransferJob j, TransferFile f)
        {
            switch (token)
            {
                case "op": return j.Op;
                case "line": return j.LineName;
                case "machine": return j.Machine;
                case "unit": return j.Unit;
                case "prog": return f.Program;
                case "kind": return f.Kind;
                case "sn": return f.Sn;
                case "sendDate": return j.SentAt.ToString("yyyyMMdd");
                case "sendTime": return j.SentAt.ToString("HHmmss");
                case "sent": return j.SentAt.ToString("yyyyMMdd-HHmmss");
                case "createdDate": return f.CreatedAt.ToString("yyyyMMdd");
                case "createdTime": return f.CreatedAt.ToString("HHmmss");
                case "created": return f.CreatedAt.ToString("yyyyMMdd-HHmmss");
            }
            return "";
        }

        public static string Expand(string template, TransferJob j, TransferFile f)
        {
            return Tok.Replace(template, m => Value(m.Groups[1].Value, j, f));
        }

        /// <summary>파일 이름으로 쓸 수 없는 문자를 _ 로 바꾼다. 끝의 점과 공백은 지운다.</summary>
        public static string SafeName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "_";
            var sb = new StringBuilder();
            char[] bad = Path.GetInvalidFileNameChars();
            foreach (char c in s) sb.Append(Array.IndexOf(bad, c) >= 0 ? '_' : c);
            string r = sb.ToString().TrimEnd('.', ' ');
            return r.Length == 0 ? "_" : r;
        }

        /// <summary>경로 템플릿(UNC 포함)을 풀되, 토큰 자리에 들어가는 값만 안전한 이름으로 바꾼다. 템플릿의 구분자는 그대로 둔다.</summary>
        public static string ExpandPath(string template, TransferJob j, TransferFile f)
        {
            return Tok.Replace(template, m => SafeName(Value(m.Groups[1].Value, j, f)));
        }

        /// <summary>폴더 템플릿을 풀어 상대 경로로 만든다(\ 또는 / 로 나눈 조각마다 안전한 이름으로).</summary>
        public static string ExpandFolder(string template, TransferJob j, TransferFile f)
        {
            string[] parts = Expand(template, j, f).Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++) parts[i] = SafeName(parts[i]);
            return string.Join(Path.DirectorySeparatorChar.ToString(), parts);
        }

        /// <summary>같은 이름이 있으면 _2, _3 … 을 붙인 새 경로</summary>
        public static string UniquePath(string dir, string baseName, string ext)
        {
            string p = Path.Combine(dir, baseName + ext);
            for (int n = 2; File.Exists(p) && n < 1000; n++) p = Path.Combine(dir, baseName + "_" + n + ext);
            return p;
        }
    }
}
