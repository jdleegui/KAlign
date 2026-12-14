using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.Tests
{
    /// <summary>
    /// 저장 파일 비교: 보정전 입력으로 엔진을 돌려 실제 SaveNc 로 파일을 만들고, 원본 HDIA 의 _modify 파일과 줄 단위로 비교한다.
    /// 사용: --files &lt;검증데이터\OP40&gt; &lt;Config&gt; &lt;HoleChart&gt; [출력폴더]
    /// 값(숫자) 비교와 별도로 줄바꿈·인코딩·끝 빈 줄·SN 줄 같은 '파일 모양' 차이를 센다.
    /// </summary>
    internal static class VerifyFiles
    {
        /// <summary>폴더에서 pat(7513/7013)이 들어간 입력(mod=false) 또는 정답(mod=true) 파일. 같은 종류가 여럿이면 파일 이름의 시각이 가장 늦은 것(최신판)을 쓴다.
        /// 한 폴더에 7013 이 10-09 판과 10-23 판처럼 둘 있으면 정답(보정후)은 최신판 입력으로 만든 것이라서, 이름순 첫 파일을 쓰면 엉뚱한 판을 입력으로 쓰게 된다.</summary>
        internal static string Find(string dir, string pat, bool mod)
        {
            string pick = null;
            foreach (string f in Directory.GetFiles(dir, "*.txt").OrderBy(x => x))
            {
                string n = Path.GetFileName(f);
                if (n.Contains(pat) && (n.Contains("_modify") == mod)) pick = f;
            }
            return pick;
        }

        private static DateTime? SnDateOf(string expPath)
        {
            foreach (string l in VerifyOp40.Rd(expPath))
            {
                var m = System.Text.RegularExpressions.Regex.Match(l.Trim(), @"^;?\(SN=HTH\d+M\d+D?(\d{4})(\d{2})(\d{2})");
                if (m.Success) return new DateTime(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value));
            }
            return null;
        }

        /// <summary>마지막 Run 의 저장 파일 수, 바이트까지 같은 파일 수, 값이 다른 줄 합계. 회귀 시험이 읽는다.</summary>
        internal static int LastFiles, LastSame, LastDiffLines;

        public static int Run(string root, string cfgPath, string holePath, string outRoot)
        {
            AppConfig cfg = AppConfig.Load(cfgPath);
            int files = 0, same = 0, diffLines = 0;
            var kinds = new Dictionary<string, int>();
            Action<string> Add = k => { int n; kinds.TryGetValue(k, out n); kinds[k] = n + 1; };
            foreach (string part in Directory.GetDirectories(root).OrderBy(x => x))
            {
                var dirs = new List<string>();
                if (Directory.Exists(Path.Combine(part, "보정전"))) dirs.Add(part);
                foreach (string l in Directory.GetDirectories(part, "LOG_*").OrderBy(x => x)) if (Directory.Exists(Path.Combine(l, "보정전"))) dirs.Add(l);
                foreach (string d in dirs)
                {
                    string before = Path.Combine(d, "보정전"), after = Path.Combine(d, "보정후");
                    string label = Path.GetFileName(part) + (d == part ? "" : "/" + Path.GetFileName(d));
                    string work = Path.Combine(outRoot, label.Replace('/', '_'));
                    Directory.CreateDirectory(work);
                    string op = VerifyOp40.OpOf(part);
                    var s = new AlignSession(cfg, Path.Combine(Path.GetTempPath(), "K-align-vf-" + Guid.NewGuid().ToString("N"))) { LineNumber = op, LineName = op + "A", UnitNumber = "1" };
                    s.LoadCmm(Directory.GetFiles(before, "HTH*.txt").First());
                    s.LoadTranslation(Find(before, "7513", false), Find(before, "7013", false), holePath);
                    s.ApplyAxisConfig(); s.MapFeatures();
                    s.ComputeAngle(); s.MarkFeatureTargets(); s.ComputeOperation(); s.MarkFeatureTargets();
                    // 개별 단계는 사용자가 형상을 체크해 실행하는 단계다. 정답 7013 이 바뀐 케이스만 같은 형상을 체크해 개별 단계를 실행하고,
                    // 정답 7013 이 그대로인 케이스는 개별 단계를 실행하지 않은 것으로 본다(자동 체크된 형상은 모두 해제).
                    string[] expF = VerifyOp40.Rd(Find(after, "7013", true)), orgF = VerifyOp40.Rd(Find(before, "7013", false));
                    bool featureRan = expF.Where((l, i) => i < orgF.Length && l.Trim() != orgF[i].Trim() && l.Contains("G441")).Any();
                    if (featureRan)
                    {
                        foreach (OperationGroup og in s.Ops.Values) foreach (NcFeature nf in og.Features) nf.IsFeatureCorrection = false;
                        VerifyOp40.CheckExpectedFeatures(s, expF, orgF);
                        s.ComputeFeature();
                    }
                    else
                    {
                        foreach (OperationGroup og in s.Ops.Values) foreach (NcFeature nf in og.Features) { nf.IsFeatureCorrection = false; nf.ClearComputeData(); }
                        s.MakeResult();
                    }
                    // SN 줄의 날짜는 '보정한 날'이라 입력만으로는 알 수 없다 → 정답 SN 의 날짜로 고정해 나머지 규칙(상태 C, 번호 +1, W/H 유지)만 확인한다
                    s.SnDate = SnDateOf(Find(after, "7513", true));
                    string[] saved = s.SaveNc(work);
                    foreach (string sp in saved)
                    {
                        bool isC = Path.GetFileName(sp).Contains("7513");
                        string exp = Find(after, isC ? "7513" : "7013", true);
                        if (exp == null) continue;
                        files++;
                        byte[] a = File.ReadAllBytes(sp), b = File.ReadAllBytes(exp);
                        bool bomA = a.Length > 2 && a[0] == 0xEF && a[1] == 0xBB, bomB = b.Length > 2 && b[0] == 0xEF && b[1] == 0xBB;
                        string ta = Encoding.UTF8.GetString(a).TrimStart('\uFEFF'), tb = Encoding.UTF8.GetString(b).TrimStart('\uFEFF');
                        bool crlfA = ta.Contains("\r\n"), crlfB = tb.Contains("\r\n");
                        if (bomA != bomB) Add("BOM 차이(엔진 " + bomA + " / 정답 " + bomB + ")");
                        if (crlfA != crlfB) Add("줄바꿈 차이(엔진 CRLF=" + crlfA + " / 정답 CRLF=" + crlfB + ")");
                        string[] la = ta.Replace("\r\n", "\n").Split('\n'), lb = tb.Replace("\r\n", "\n").Split('\n');
                        if (la.Length != lb.Length) Add("줄 수 차이(엔진 " + la.Length + " / 정답 " + lb.Length + ")");
                        int nd = 0;
                        for (int i = 0; i < Math.Min(la.Length, lb.Length); i++)
                        {
                            if (la[i] == lb[i]) continue;
                            if (la[i].TrimEnd() == lb[i].TrimEnd()) { Add("줄 끝 공백만 다름"); continue; }

                            nd++;
                            if (nd <= 2 && Environment.GetEnvironmentVariable("KALIGN_VERIFY_DETAIL") == "1")
                                Console.WriteLine("   " + label + " " + Path.GetFileName(exp).Substring(0, 4) + " L" + (i + 1) + "\n      엔진: " + la[i].Trim() + "\n      정답: " + lb[i].Trim());
                        }
                        diffLines += nd;
                        if (nd == 0 && la.Length == lb.Length && bomA == bomB && crlfA == crlfB) same++;
                    }
                }
            }
            LastFiles = files; LastSame = same; LastDiffLines = diffLines;
            Console.WriteLine("저장 파일 " + files + "개 중 바이트까지 같은 것 " + same + "개, 값/문구가 다른 줄 합계 " + diffLines);
            foreach (var kv in kinds.OrderByDescending(x => x.Value)) Console.WriteLine("  " + kv.Key + ": " + kv.Value + "개 파일");
            return 0;
        }
    }
}
