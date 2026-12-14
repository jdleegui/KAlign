using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.Tests
{
    /// <summary>
    /// --hdiacmp 사례폴더 Config HoleChart 작업폴더 출력폴더 공정 호기 [개별체크목록파일]
    /// HDIA 기준 실행기(HdiaRef.exe)와 같은 TSV 형식으로 K-align 의 계산 결과를 덤프한다(읽기 전용: 입력 파일은 작업 폴더로 복사해서 쓴다).
    /// 개별 체크 목록 파일이 있으면 그 형상만 체크해 개별 단계를 실행한다(HDIA 기준 실행기도 같은 파일을 쓴다).
    /// </summary>
    internal static class HdiaCompareDump
    {
        static string F(float v) { return float.IsNaN(v) || float.IsInfinity(v) ? "NaN" : v.ToString("0.######", CultureInfo.InvariantCulture); }

        public static int Run(string caseDir, string cfgPath, string holePath, string work, string outDir, string op, string unit, string featList)
        {
            Directory.CreateDirectory(work); Directory.CreateDirectory(outDir);
            AppConfig cfg = AppConfig.Load(cfgPath);
            string before = Path.Combine(caseDir, "보정전");
            string cmm = Directory.GetFiles(before, "HTH*.txt").OrderBy(x => x).First();
            var s = new AlignSession(cfg, work) { LineNumber = op, LineName = op + "A", UnitNumber = unit };
            s.LoadCmm(cmm);
            s.LoadTranslation(VerifyFiles.Find(before, "7513", false), VerifyFiles.Find(before, "7013", false), holePath);
            var sb = new StringBuilder();
            sb.AppendLine("#CASE\t" + Path.GetFileName(caseDir) + "\tFANUC=" + s.IsFanuc);
            string err = s.ApplyAxisConfig();
            if (err != null) { sb.AppendLine("ERR\t" + err); File.WriteAllText(Path.Combine(outDir, "kalign_dump.tsv"), sb.ToString(), new UTF8Encoding(false)); return 1; }
            var rows = s.MapFeatures();
            foreach (var kv in s.Ops.Pairs) foreach (var f in kv.Value.Features) sb.AppendLine("MAP\t" + kv.Key + "\t" + f.Id + "\t" + f.RefCmm.Count);

            s.ComputeAngle();
            Dump(sb, s, "ANGLE");
            s.ComputeOperation();
            s.MarkFeatureTargets();
            Dump(sb, s, "OPER");
            foreach (var kv in s.Ops.Pairs) foreach (var f in kv.Value.Features) sb.AppendLine("CHK\t" + kv.Key + "\t" + f.Id + "\t" + (f.IsFeatureCorrection ? 1 : 0));

            if (featList != null && File.Exists(featList))
            {
                var want = new HashSet<string>(File.ReadAllLines(featList, Encoding.UTF8).Select(x => x.Trim()).Where(x => x.Length > 0));
                foreach (var kv in s.Ops.Pairs) foreach (var f in kv.Value.Features) f.IsFeatureCorrection = want.Contains(kv.Key + "|" + f.Id);
                s.ComputeFeature();
                Dump(sb, s, "FEAT");
            }
            s.SnDate = null;
            string[] saved = s.SaveNc(Path.Combine(outDir, "save"));
            sb.AppendLine("SAVED\t" + (saved.Length > 0 ? saved[0] : "") + "\t" + (saved.Length > 1 ? saved[1] : ""));
            {
                // 서버로 보내는 값(보정 전송): 장비 코드, 전체, 성공, 실패, 보정 전 성공, 보정 전 실패, 바뀐 줄(좌표계, 개별), 측정 시리얼, 처음 NC 여부
                var sn = NcSerial.FromLines(File.ReadAllLines(s.FeaturePath, s.FeatureEncoding));
                int tot = s.Total, ngc = s.Ng + s.Error, org = s.OrgNg;
                int ch1 = s.ModCoordinateIndex.Count, ch2 = s.ModFeatureIndex.Count;   // 시리얼 줄은 목록에 없으므로 HDIA 의 (Count - 1) 과 같은 값
                sb.AppendLine("SERVER	" + sn.EquipCd + "	" + tot + "	" + (tot - ngc) + "	" + ngc + "	" + (tot - org) + "	" + org + "	" + ch1 + "	" + ch2 + "	" + sn.CmmSerial + "	" + (sn.IsInitial ? "I" : "C"));
            }
            foreach (string l in s.LogLines) sb.AppendLine("LOG\t" + l.Replace("\r", " ").Replace("\n", " ").Replace("\t", " "));
            File.WriteAllText(Path.Combine(outDir, "kalign_dump.tsv"), sb.ToString(), new UTF8Encoding(false));
            return 0;
        }

        static void Dump(StringBuilder sb, AlignSession s, string stage)
        {
            sb.AppendLine("COUNT\t" + stage + "\t" + s.Total + "\t" + s.Ng + "\t" + s.Error);
            foreach (var kv in s.Angles.Pairs)
                sb.AppendLine("AG\t" + stage + "\t" + kv.Key + "\t" + kv.Value.BlockName + "\t" + F(kv.Value.T[0]) + "\t" + F(kv.Value.T[1]) + "\t" + F(kv.Value.T[2]));
            foreach (var kv in s.Ops.Pairs)
            {
                var g = kv.Value;
                sb.AppendLine("OG\t" + stage + "\t" + kv.Key + "\t" + g.CuttingNo + "\t" + g.AngleKey + "\t" + F(g.T[0]) + "\t" + F(g.T[1]) + "\t" + F(g.T[2]));
                foreach (var f in g.Features)
                    foreach (var r in f.Results)
                        sb.AppendLine("CR\t" + stage + "\t" + kv.Key + "\t" + f.Id + "\t" + r.FeatureId + "\t" + r.ParameterName + "\t" + F(r.MeasuredValue) + "\t" + F(r.NominalValue)
                            + "\t" + F(r.Upper) + "\t" + F(r.Lower) + "\t" + F(r.Deviation) + "\t" + F(r.TranslationAngle) + "\t" + F(r.Translation1st)
                            + "\t" + F(r.Translation2nd) + "\t" + F(r.CorrectedValue) + "\t" + F(r.CorrectedDeviation) + "\t" + (r.Ok ? 1 : 0)
                            + "\t" + (r.ErrAngle ? 1 : 0) + (r.ErrCoordinate ? 1 : 0) + (r.ErrFeature ? 1 : 0));
            }
        }
    }
}
