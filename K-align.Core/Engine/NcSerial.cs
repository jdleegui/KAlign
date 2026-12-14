using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using KAlign.Core.Common;

namespace KAlign.Core.Engine
{
    /// <summary>
    /// NC 시리얼(SN) 28자 규칙. 원본 HDIA(clsNCData.parsSN)와 같은 자리 나눔이다.
    ///   HTH 20 040 03 M13 D20261116 WC 0002
    ///   0-2 3-4 5-7 8-9 10-12 13-21  22-23 24-27
    ///   CP코드(HTH)+버전(20), 공정(3자리), 호기(2자리), 모델, D+보정일(8), 종류(W 좌표계 / H 개별)+상태(I 처음, B, C 보정), 번호(4)
    /// 보정하면 날짜는 보정한 날, 상태는 C, 번호는 +1 이 된다. 번호 0000 은 아직 한 번도 보정하지 않은 처음 NC 다.
    /// 상위 서버에는 이 SN 에서 장비 코드(공정+호기)와 측정 파일 시리얼(G 종류)을 만들어 보낸다.
    /// </summary>
    public class NcSerial
    {
        static readonly Regex SnRx = new Regex(@"\(SN=(?<sn>[A-Za-z0-9]+)\)");

        public string Raw = "";
        public bool Valid;
        public string Head = "", Op3 = "", Mach = "", Model = "", DateTag = "", Kind = "", Num = "";
        public int Number;

        public bool IsInitial { get { return Valid && Number == 0; } }

        /// <summary>서버 장비 코드 = 공정 3자리 + 호기 2자리 (예 04003)</summary>
        public string EquipCd { get { return Valid ? Op3 + MachineTwoDigits : ""; } }

        /// <summary>호기를 두 자리 숫자로. 숫자면 그대로, 알파벳이면 A=1…(원본 AlphabetToNumber).</summary>
        public string MachineTwoDigits
        {
            get
            {
                int n = AlphabetToNumber(Mach);
                return n > 0 ? n.ToString("D2") : "";
            }
        }

        /// <summary>측정 파일 시리얼: 처음 NC 면 GI, 보정된 NC 면 GC. 예 HTH2004003M13D20261116GC0002</summary>
        public string CmmSerial { get { return Valid ? Head + Op3 + Mach + Model + DateTag + (Number == 0 ? "GI" : "GC") + Num : ""; } }

        /// <summary>HDIA 의 "OP40-03" 형 호기 이름. 읽을 수 없으면 빈 문자열</summary>
        public string MachineName { get { string m = MachineTwoDigits; int op; return Valid && m.Length > 0 && int.TryParse(Op3, out op) ? "OP" + op.ToString("D2") + "-" + m : ""; } }

        public static NcSerial Parse(string sn)
        {
            var r = new NcSerial { Raw = sn ?? "" };
            if (string.IsNullOrEmpty(sn) || sn.Length != 28) return r;
            r.Head = sn.Substring(0, 3) + sn.Substring(3, 2);
            r.Op3 = sn.Substring(5, 3); r.Mach = sn.Substring(8, 2); r.Model = sn.Substring(10, 3);
            r.DateTag = sn.Substring(13, 9); r.Kind = sn.Substring(22, 2); r.Num = sn.Substring(24, 4);
            int n;
            if (!int.TryParse(r.Num, out n)) return r;
            r.Number = n;
            r.Valid = true;
            return r;
        }

        /// <summary>줄 목록 전체에서 (SN=…) 를 찾는다. 28자가 아닌 것은 건너뛰고, 여러 개면 마지막 28자 SN(원본이 줄마다 덮어쓰는 방식)</summary>
        public static NcSerial FromLines(IEnumerable<string> lines)
        {
            NcSerial last = new NcSerial();
            if (lines == null) return last;
            foreach (string l in lines)
            {
                if (string.IsNullOrWhiteSpace(l)) continue;
                Match m = SnRx.Match(l);
                if (!m.Success) continue;
                NcSerial s = Parse(m.Groups["sn"].Value);
                if (s.Valid) last = s;
                else if (!last.Valid) last = s;
            }
            return last;
        }

        public static int AlphabetToNumber(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            text = text.Trim().ToUpperInvariant();
            int n;
            if (int.TryParse(text, out n) && n >= 0 && n <= 99) return n;
            char c = text[0];
            if (c < 'A' || c > 'Z') return 0;
            return c - 'A' + 1;
        }

        /// <summary>
        /// 측정 파일 사본을 만들고 첫 줄을 "SN=시리얼" 로 한다(원본 HDIA 와 같음). 이미 첫 줄이 SN= 이면 그 줄을 바꾼다.
        /// 원본 측정 파일은 건드리지 않는다. 인코딩은 원본 그대로 유지한다.
        /// </summary>
        public static string WriteCmmCopy(string srcPath, string dstDir, string serial)
        {
            Directory.CreateDirectory(dstDir);
            string dst = Path.Combine(dstDir, serial + ".TXT");
            Encoding enc = Util.DetectEncoding(srcPath);
            var lines = new List<string>(File.ReadAllLines(srcPath, enc));
            string sn = "SN=" + serial;
            if (lines.Count > 0 && lines[0].StartsWith("SN=", StringComparison.OrdinalIgnoreCase)) lines[0] = sn;
            else lines.Insert(0, sn);
            File.WriteAllLines(dst, lines, enc);
            return dst;
        }
    }
}
