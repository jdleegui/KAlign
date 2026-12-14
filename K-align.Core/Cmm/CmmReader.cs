using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using KAlign.Core.Common;
using KAlign.Core.Model;

namespace KAlign.Core.Cmm
{
    /// <summary>측정(CMM) 텍스트 보고서 파서 (설계서 4.1절). 고정폭 7칸.</summary>
    public class CmmReader
    {
        // (시작, 길이) 길이 -1 = 줄 끝까지
        private static readonly int[][] Cols =
        {
            new[] {10, 10}, new[] {20, 13}, new[] {35, 10}, new[] {51, 10}, new[] {65, 10}, new[] {75, 13}, new[] {88, -1}
        };

        public static string[] ParseLine(string line)
        {
            var r = new string[Cols.Length];
            for (int i = 0; i < Cols.Length; i++)
            {
                int st = Cols[i][0], ln = Cols[i][1];
                if (string.IsNullOrEmpty(line) || line.Length <= st) r[i] = "";
                else if (ln < 0 || line.Length < st + ln) r[i] = line.Substring(st).Trim();
                else r[i] = line.Substring(st, ln).Trim();
            }
            return r;
        }

        public static FeatureType TypeFromToken(string tok)
        {
            if (tok.Contains("원통")) return FeatureType.Cylinder;
            if (tok.Contains("점")) return FeatureType.Point;
            if (tok.Contains("평면")) return FeatureType.Plane;
            return FeatureType.Hole;
        }

        /// <summary>항목 번호(첫 정수) → 형상. 삽입 순서를 유지하기 위해 리스트도 함께 둔다.</summary>
        public class Result
        {
            public readonly Dictionary<int, CmmFeature> ByNumber = new Dictionary<int, CmmFeature>();
            public readonly List<CmmFeature> InOrder = new List<CmmFeature>();
        }

        public static Result Load(string path, string key = "<▶")
        {
            var res = new Result();
            var enc = Util.DetectEncoding(path);
            string[] lines = Util.ReadLines(path, enc);
            bool flag = false;
            int num = -1;
            string lastPlane = string.Empty;
            Regex pat = new Regex(Regex.Escape(key) + "(.*?)>");

            foreach (string raw in lines)
            {
                string[] tok = raw.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                int n;
                if (tok.Length > 0 && int.TryParse(tok[0], NumberStyles.Integer, Util.Inv, out n))
                {
                    Match m = pat.Match(raw);
                    if (!m.Success) continue;
                    var f = new CmmFeature();
                    if (tok.Length < 2) throw new FormatException("형상 시작 줄에 종류 토큰이 없습니다: " + raw);
                    f.Type = TypeFromToken(tok[1]);
                    string inner = m.Groups[1].Value.Trim().Replace("<▶", "").Replace(">", "");
                    string[] parts = inner.Split(',');
                    for (int i = 0; i < parts.Length; i++) parts[i] = parts[i].Trim();
                    if (parts.Length > 0) f.Id = parts[0];
                    if (parts.Length > 1) f.ToolNumbers = parts[1];
                    if (parts.Length > 2) f.Description = parts[2];

                    bool skip = f.Type == FeatureType.Cylinder ||
                                (f.Type == FeatureType.Point && !string.IsNullOrEmpty(lastPlane) && f.Id == lastPlane);
                    if (!skip)
                    {
                        res.ByNumber[n] = f;
                        res.InOrder.Add(f);
                        lastPlane = f.Type == FeatureType.Plane ? f.Id : string.Empty;
                        num = n;
                        flag = true;
                    }
                }
                else
                {
                    if (!flag) continue;
                    if (tok.Length == 0) { flag = false; num = -1; }
                    else if (num > 0 && res.ByNumber.ContainsKey(num))
                    {
                        string[] c = ParseLine(raw);
                        var ms = new Measurement { ParameterName = c[0] };
                        float v;
                        // 원본: 실패하면 직전 값(초기 -1)을 쓰지 않고 필드 기본값(0)을 유지
                        if (float.TryParse(c[1], NumberStyles.Float, Util.Inv, out v)) ms.MeasuredValue = v;
                        if (float.TryParse(c[2], NumberStyles.Float, Util.Inv, out v)) ms.NominalValue = v;
                        if (float.TryParse(c[3], NumberStyles.Float, Util.Inv, out v)) ms.UpperToleranceLimit = v;
                        if (float.TryParse(c[4], NumberStyles.Float, Util.Inv, out v)) ms.LowerToleranceLimit = v;
                        if (float.TryParse(c[5], NumberStyles.Float, Util.Inv, out v)) ms.Deviation = v;
                        ms.Result = c[6];
                        res.ByNumber[num].Measurements.Add(ms);
                    }
                }
            }
            return res;
        }

        /// <summary>이름이 ^ID($|_.*$) 에 맞는 모든 형상 (설계서 6.2절 1)</summary>
        public static List<CmmFeature> Find(Result r, string id)
        {
            // 원본 HDIA Build 26 (clsCMMData.FindFeature): 양쪽 이름에서 공백을 모두 지우고 대소문자를 무시해 ^ID($|_.*$) 로 비교한다.
            // 그래서 NC 주석 "CUT IN FACE N0" 와 측정 라벨 "CutInFaceN0" 가 같은 형상이다. (예전 K-align 은 정확 일치만 해서 보조 옵션으로 흉내 냈다.)
            string key = (id ?? "").Replace(" ", "");
            var rx = new Regex("^" + Regex.Escape(key) + "($|_.*$)", RegexOptions.IgnoreCase);
            var list = new List<CmmFeature>();
            foreach (CmmFeature f in r.InOrder) if (rx.IsMatch((f.Id ?? "").Replace(" ", ""))) list.Add(f);
            return list;
        }

        /// <summary>
        /// 이름 정규화 일치(보조 규칙). 정확 일치(Find)가 없을 때만 쓴다.
        /// NC 주석은 "CUT IN FACE N0", 측정 라벨은 "CutInFaceN0" 처럼 공백·대소문자가 달라 정확 일치에 실패하는 면 형상이 있다
        /// (OP50: CUT IN FACE N0, CUT LOT N0; OP60: CUT FRONT FACE, CUT REAR FACE). 영숫자만 남기고 대문자로 맞춰 ^ID($|_.*$) 로 비교한다.
        /// 7013 주석이 "CUT LOT N0;0.762" 처럼 ';' 뒤에 값을 붙인 경우 ';' 앞까지만 쓴다.
        /// </summary>
        public static List<CmmFeature> FindNormalized(Result r, string id)
        {
            string key = NormName(id.Split(';')[0]);
            var list = new List<CmmFeature>();
            if (key.Length < 6) return list;                 // 너무 짧은 이름(N1, F6 …)은 정확 일치만 쓴다
            foreach (CmmFeature f in r.InOrder)
            {
                string n = NormName(f.Id);
                if (n == key || n.StartsWith(key + "_")) list.Add(f);
            }
            return list;
        }

        /// <summary>
        /// 묶음 이름 풀기. 7013 주석이 "F13F14F17", "F18F19" 처럼 홀 이름을 이어 붙인 경우 같은 글자 접두(F)의 번호 목록으로 읽는다(F13, F14, F17).
        /// 접두 한 글자 이상 + 숫자가 둘 이상 반복되는 모양일 때만 풀고, 아니면 빈 목록을 돌려준다.
        /// </summary>
        public static List<string> SplitGroupName(string id)
        {
            var res = new List<string>();
            if (string.IsNullOrEmpty(id)) return res;
            var m = Regex.Matches(id.Split(';')[0].Trim(), @"([A-Za-z]+)(\d+)");
            if (m.Count < 2) return res;
            string rebuilt = "";
            foreach (Match x in m) rebuilt += x.Value;
            if (rebuilt != id.Split(';')[0].Trim()) return res;            // 딴 글자가 섞여 있으면 묶음이 아니다
            string pre = m[0].Groups[1].Value;
            foreach (Match x in m) if (x.Groups[1].Value != pre) return res;
            foreach (Match x in m) res.Add(x.Value);
            return res;
        }

        /// <summary>묶음 이름(F13F14F17)이면 구성 홀마다 Find 를 해서 합친다. 중복 형상은 한 번만.</summary>
        public static List<CmmFeature> FindGroup(Result r, string id)
        {
            var list = new List<CmmFeature>();
            foreach (string part in SplitGroupName(id))
                foreach (CmmFeature f in Find(r, part)) if (!list.Contains(f)) list.Add(f);
            return list;
        }

        static string NormName(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in s ?? "") if (char.IsLetterOrDigit(c)) sb.Append(char.ToUpperInvariant(c));
            return sb.ToString();
        }
    }
}
