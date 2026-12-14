using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace KAlign.Core.Common
{
    /// <summary>수치·인코딩·직경 변환 유틸 (설계서 6.1, 6.2, 6.8절)</summary>
    public static class Util
    {
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static Util()
        {
            // .NET Framework 에서는 기본으로 EUC-KR(CP949)를 쓸 수 있다.
        }

        public static bool IsValid(float v)
        {
            return !(float.IsNaN(v) || float.IsInfinity(v));
        }

        // ------------------------------------------------------------ 인코딩
        public static Encoding DetectEncoding(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            // 원본(clsCommon.DetectEncoding)은 UTF-8 이면 BOM 유무와 무관하게 Encoding.UTF8 을 돌려준다.
            // 저장할 때 BOM 이 붙는 동작이므로 그대로 따른다(옵션으로 바꾸려면 NcWriteOptions 사용).
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return new UTF8Encoding(true);
            bool ascii = true;
            for (int i = 0; i < b.Length; i++) { if (b[i] >= 128) { ascii = false; break; } }
            if (ascii) return Encoding.ASCII;
            if (IsValidUtf8(b)) return new UTF8Encoding(true);
            return Encoding.GetEncoding("euc-kr");
        }

        public static bool IsValidUtf8(byte[] bytes)
        {
            int i = 0;
            while (i < bytes.Length)
            {
                byte c = bytes[i];
                if (c <= 127) { i++; continue; }
                int need;
                if (c >= 194 && c <= 223) need = 1;
                else if (c >= 224 && c <= 239) need = 2;
                else if (c >= 240 && c <= 244) need = 3;
                else return false;
                if (i + need >= bytes.Length) return false;
                for (int k = 1; k <= need; k++)
                    if (bytes[i + k] < 128 || bytes[i + k] > 191) return false;
                i += need + 1;
            }
            return true;
        }

        /// <summary>줄 목록으로 읽는다(File.ReadAllLines 와 같은 방식: \r\n, \n, \r 구분).</summary>
        public static string[] ReadLines(string path, Encoding enc)
        {
            return File.ReadAllLines(path, enc);
        }

        // ------------------------------------------------------------ 숫자 포맷
        /// <summary>val.ToString("0.###") 뒤 소수점이 없으면 ".0" (원본 FormatValue). 문화권은 고정.</summary>
        public static string FormatValue(double val)
        {
            string text = val.ToString("0.###", Inv);
            if (!text.Contains(".")) text += ".0";
            return text;
        }

        public static float TryFloat(string s, float fallback)
        {
            float r;
            if (float.TryParse(s, NumberStyles.Float, Inv, out r)) return r;
            return fallback;
        }

        public static float ParseFloat(string s)
        {
            return float.Parse(s, NumberStyles.Float, Inv);
        }

        // ------------------------------------------------------------ 평균 보정량
        /// <summary>best(L) = round( Σ(Nominal − Measured) ÷ N , 3 ), 비어 있으면 0</summary>
        public static float BestTranslation(IReadOnlyCollection<RefInfoLike> items)
        {
            if (items == null || items.Count == 0) return 0f;
            float num = 0f;
            foreach (RefInfoLike it in items) num += it.Nominal - it.Measured;
            return (float)Math.Round(num / (float)items.Count, 3);
        }

        public interface RefInfoLike
        {
            float Nominal { get; }
            float Measured { get; }
        }

        // ------------------------------------------------------------ 직경·나사
        private static readonly Dictionary<string, float> Tap = new Dictionary<string, float>
        {
            {"M3*0.5", 2.5f}, {"M4*0.7", 3.3f}, {"M5*0.8", 4.2f}, {"M6*1.0", 5f}, {"M8*1.25", 6.8f},
            {"M10*1.5", 8.5f}, {"M12*1.75", 10.2f}, {"M16*2.0", 14f}, {"M20*2.5", 17.5f},
            {"PT1/16*0.907", 6f}, {"PT1/8*0.907", 8.6f},
            {"PT1/4*1.33", 11.8f}, {"PT1/4*1.337", 11.8f},
            {"PT3/8*1.33", 14.2f}, {"PT3/8*1.337", 14.2f},
            {"PT1/2*1.81", 18.6f}, {"PT1/2*1.814", 18.6f},
            {"PT3/4*1.81", 24f}, {"PT3/4*1.814", 24f},
            {"PT1*2.30", 30f}, {"PT1*2.309", 30f},
        };

        public static float TapToDrill(string info)
        {
            if (string.IsNullOrWhiteSpace(info)) return -1f;
            string k = info.Trim().Replace("×", "*").Replace("X", "*").Replace("x", "*").Replace(" ", "");
            float v;
            return Tap.TryGetValue(k, out v) ? v : -1f;
        }

        public static List<float> ParseDiameters(string ncDiameter, char sep)
        {
            var list = new List<float>();
            if (string.IsNullOrWhiteSpace(ncDiameter)) return list;
            if (ncDiameter.ToUpper().Contains("PT"))
            {
                float n = TapToDrill(ncDiameter);
                if (n > 0f) list.Add(n);
                return list;
            }
            foreach (string t in ncDiameter.Split(new[] { sep }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (t.StartsWith("M"))
                {
                    float d = TapToDrill(t);
                    if (d > 0f) list.Add(d);
                }
                else
                {
                    string digits = new string(t.Split(' ')[0].Where(c => char.IsDigit(c) || c == '.' || c == '-').ToArray());
                    float r;
                    if (float.TryParse(digits, NumberStyles.Float, Inv, out r)) list.Add(r);
                }
            }
            return list;
        }

        public static bool EqualDiameter(string ncDia, float cmmDia)
        {
            if (float.IsNaN(cmmDia)) return false;
            List<float> list = ParseDiameters(ncDia, '/');
            foreach (float item in list)
                if (Math.Truncate(item * 1000f) / 1000.0 == Math.Truncate(cmmDia * 1000f) / 1000.0) return true;
            // 원본 HDIA Build 26 (clsCommon.IsEqualDiameter): 위 표에 없는 나사 규격(M8*1.25 처럼 M 으로 시작하는 항목)은
            // 호칭 지름 - 피치 = 밑구멍 지름 ± 0.1 범위에 측정 직경이 들어오면 같다고 본다.
            if (!string.IsNullOrEmpty(ncDia))
                foreach (string part in ncDia.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string t = part.Trim();
                    if (t.StartsWith("M", StringComparison.OrdinalIgnoreCase) && IsTapDrillMatch(t, cmmDia)) return true;
                }
            return false;
        }

        /// <summary>"M8*1.25" → 8 - 1.25 = 6.75 ± 0.1 에 측정 직경이 들어오면 참 (원본 HDIA clsCommon.IsTapDrillMatch)</summary>
        public static bool IsTapDrillMatch(string tapDrillInfo, float targetDia)
        {
            if (string.IsNullOrWhiteSpace(tapDrillInfo)) return false;
            string[] arr = tapDrillInfo.Trim().Replace("×", "*").Replace("X", "*").Replace("x", "*").Replace(" ", "").Substring(1).Split('*');
            if (arr.Length != 2) return false;
            float major, pitch;
            if (!float.TryParse(arr[0], out major)) return false;
            if (!float.TryParse(arr[1], out pitch)) return false;
            float drill = major - pitch;
            return targetDia >= drill - 0.1f && targetDia <= drill + 0.1f;
        }

        // ------------------------------------------------------------ 축 중복 검사
        public static bool HasDuplicateIgnoringSign(string x, string y, string z)
        {
            var list = new[] { x, y, z }.Where(v => !string.IsNullOrEmpty(v)).Select(v => v.Replace("-", "")).ToList();
            return list.Count != list.Distinct().Count();
        }
    }
}
