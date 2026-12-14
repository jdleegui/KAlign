using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using KAlign.Core.Cmm;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.Tests
{
    /// <summary>사용자 샘플 파일로 끝까지 실행하고 참조 엔진(expected.txt)과 대조한다.</summary>
    internal static class SampleTests
    {
        private static string T(string name)
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestData", name);
        }

        private static string F4(float x) { return float.IsNaN(x) ? "nan" : x.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture); }
        private static string Join(float[] a) { return string.Join(",", a.Select(F4)); }

        public static void Run()
        {
            TestRunner.Section("샘플: 측정 파일");
            CmmReader.Result cmm = CmmReader.Load(T("OP40_4_measure.txt"));
            TestRunner.Equal(73, cmm.InOrder.Count, "형상 73개");
            TestRunner.Equal(58, cmm.InOrder.Count(f => f.Type == FeatureType.Hole), "Hole 58");
            TestRunner.Equal(2, cmm.InOrder.Count(f => f.Type == FeatureType.Plane), "Plane 2");
            TestRunner.Equal(13, cmm.InOrder.Count(f => f.Type == FeatureType.Point), "Point 13");
            CmmFeature bt56 = cmm.InOrder.First(f => f.Id == "BT56");
            TestRunner.Equal("T02", bt56.ToolNumbers, "BT56 공구 T02");
            TestRunner.Near(11.6f, bt56.GetDiameter(), 1e-4f, "BT56 직경 기준 11.6");
            TestRunner.Near(155.345f, bt56.Measurements.First(m => m.ParameterName == "Y").MeasuredValue, 1e-4f, "BT56 Y 측정값");

            TestRunner.Section("샘플: 세션 실행 (F9 폴더의 실제 O7513 + O7013)");
            AppConfig cfg = AppConfig.Load(T("Config.test.ini"));
            string work = Path.Combine(Path.GetTempPath(), "K-align-test-" + Guid.NewGuid().ToString("N"));
            var s = new AlignSession(cfg, work) { LineNumber = "40", LineName = "40A", UnitNumber = "1" };
            s.LoadCmm(T("OP40_4_measure.txt"));
            s.LoadTranslation(T("F9/O7513_F9.NC"), T("F9/O7013_F9.NC"), T("HoleChart.xml"));
            string err = s.ApplyAxisConfig();
            TestRunner.Equal<string>(null, err, "축 매핑 적용 성공");
            List<AlignSession.MatchRow> rows = s.MapFeatures();

            var exp = ReadExpected(T("expected.txt"));

            TestRunner.Equal(exp["ops"], s.Ops.Count.ToString(), "공정 그룹 수");
            TestRunner.Equal(exp["features"], s.Ops.Values.Sum(g => g.Features.Count).ToString(), "개별 형상 수");
            TestRunner.Equal(exp["angles"], s.Angles.Count.ToString(), "각도 그룹 수");
            TestRunner.Check(s.IsFanuc, "Fanuc 판정");
            TestRunner.Equal(exp["blocks"], string.Join(";", s.Angles.Pairs.Select(kv => kv.Key + ":" + kv.Value.BlockName)), "각도 블록 이름(N1001~N1006)");
            TestRunner.Equal(exp["op_E"], string.Join(";", s.Ops.Pairs.Take(3).Select(kv => kv.Key + ":" + kv.Value.ErrorThreshold.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))), "공정 임계 E(O7513 공정 블록 = 1.2)");
            TestRunner.Check(s.Ops.Values.All(g => g.ErrorThreshold == 1.2f), "21개 공정 E 모두 1.2");
            TestRunner.Check(s.Angles.Values.All(a => a.ErrorThreshold == 100f), "각도 그룹은 임계 100(O7513 각도 블록의 E 0.9는 읽지 않음)");
            TestRunner.Equal(exp["map_ok"], rows.Count(r => r.Status.StartsWith("매핑")).ToString(), "매핑 성공 수");
            TestRunner.Equal(exp["map_name_miss"], rows.Count(r => r.Status.StartsWith("이름")).ToString(), "이름 불일치 수");

            s.ComputeAngle();
            string angleT = string.Join(";", s.Angles.Pairs.Select(kv => kv.Key + ":" + Join(kv.Value.T)));
            TestRunner.Equal(exp["angle_T"], angleT, "각도 보정값(Rate 적용)");
            TestRunner.Equal(exp["after_angle"], string.Format("total={0} ng={1} err={2}", s.Total, s.Ng, s.Error), "각도 단계 후 집계");

            s.MarkFeatureTargets();
            s.ComputeOperation();
            string opT = string.Join(";", s.Ops.Pairs.Where(kv => kv.Value.T.Any(x => !float.IsNaN(x))).Select(kv => kv.Key + ":" + Join(kv.Value.T)));
            TestRunner.Equal(exp["op_T"], opT, "공정 보정값");
            TestRunner.Equal(exp["after_operation"], string.Format("total={0} ng={1} err={2}", s.Total, s.Ng, s.Error), "공정 단계 후 집계");

            s.MarkFeatureTargets();
            s.ComputeFeature();
            TestRunner.Equal(exp["after_feature"], string.Format("total={0} ng={1} err={2}", s.Total, s.Ng, s.Error), "개별 단계 후 집계");

            TestRunner.Section("샘플: NC 기록");
            TestRunner.Equal(exp["mod_coord_lines"], s.ModCoordinateIndex.Count.ToString(), "좌표계 변경 줄 수");
            TestRunner.Equal(exp["mod_feat_lines"], s.ModFeatureIndex.Count.ToString(), "개별 변경 줄 수");
            var featLines = s.ModFeatureIndex.Select(i => s.ModFeatureLines[i].Trim()).ToList();
            var coordLines = s.ModCoordinateIndex.Select(i => s.ModCoordinateLines[i].Trim()).ToList();
            TestRunner.Equal(exp["FEAT_LINE"], string.Join("|", featLines), "개별 변경 줄 내용");
            TestRunner.Equal(exp["COORD_LINE"], string.Join("|", coordLines), "좌표계 변경 줄 내용");

            // 바뀐 줄 외에는 원본과 같아야 한다
            int diff = 0;
            for (int i = 0; i < s.OrgFeatureLines.Length; i++)
                if (s.OrgFeatureLines[i] != s.ModFeatureLines[i]) diff++;
            TestRunner.Equal(s.ModFeatureIndex.Count, diff, "개별 파일: 변경된 줄만 다름");
            diff = 0;
            for (int i = 0; i < s.OrgCoordinateLines.Length; i++)
                if (s.OrgCoordinateLines[i] != s.ModCoordinateLines[i]) diff++;
            TestRunner.Equal(s.ModCoordinateIndex.Count, diff, "좌표계 파일: 변경된 줄만 다름");

            string[] saved = s.SaveNc(Path.Combine(work, "Result"));
            TestRunner.Equal(2, saved.Length, "저장 파일 2개");
            TestRunner.Check(saved.All(File.Exists), "저장 파일 존재");
            TestRunner.Check(saved[1].EndsWith("O7013_F9.NC.NC"), "확장자는 원본명 뒤에 .NC 가 붙음(원본 동작)", saved[1]);
            TestRunner.Check(s.IsSaved, "저장 플래그");
            try { Directory.Delete(work, true); } catch { }

            TestRunner.Section("샘플: 변경후 O7013 (공정 구성이 다른 파일)");
            var s2 = new AlignSession(cfg, Path.Combine(Path.GetTempPath(), "K-align-test-" + Guid.NewGuid().ToString("N"))) { LineNumber = "40" };
            s2.LoadCmm(T("OP40_4_measure.txt"));
            // 변경후 O7013 은 공정 구성이 다르지만(N1204 포함 21개 동일), 같은 O7513 과 짝지어도 그룹이 구성되어야 한다.
            s2.LoadTranslation(T("F9/O7513_F9.NC"), T("O7013_after.NC"), T("HoleChart.xml"));
            TestRunner.Equal(21, s2.Ops.Count, "공정 그룹 21");
            TestRunner.Equal(57, s2.Ops.Values.Sum(g => g.Features.Count), "개별 형상 57");
            TestRunner.Equal<string>(null, s2.ApplyAxisConfig(), "축 매핑 적용");
            List<AlignSession.MatchRow> rows2 = s2.MapFeatures();
            TestRunner.Equal(55, rows2.Count(r => r.Status.StartsWith("매핑")), "매핑 55");
            TestRunner.Equal(2, rows2.Count(r => r.Status.StartsWith("이름")), "이름 불일치 2");
            s2.ComputeAngle();
            TestRunner.Equal(66, s2.Total, "보정 대상 66");

            TestRunner.Section("축 설정 누락 시 중단 (원본 동작)");
            AppConfig bad = AppConfig.Parse("[Output]\nRate = 80\n[Option]\nCoordinateThreshold = 70\nMinTolerance = 30\n[40]\nN1101 = Z,Y,X,False,False,False\n");
            var s3 = new AlignSession(bad, Path.Combine(Path.GetTempPath(), "K-align-test-" + Guid.NewGuid().ToString("N"))) { LineNumber = "40" };
            s3.LoadTranslation(T("F9/O7513_F9.NC"), T("F9/O7013_F9.NC"));
            string e3 = s3.ApplyAxisConfig();
            TestRunner.Check(e3 != null && e3.Contains("N1201"), "다음 그룹(N1201) 설정이 없으면 오류 메시지", e3);
        }

        private static Dictionary<string, string> ReadExpected(string path)
        {
            var d = new Dictionary<string, string>();
            var multi = new Dictionary<string, List<string>>();
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("[")) continue;
                if (line.StartsWith("blocks=") || line.StartsWith("op_E=")) { int q = line.IndexOf('='); d[line.Substring(0, q)] = line.Substring(q + 1); continue; }
                if (line.StartsWith("FEAT_LINE=") || line.StartsWith("COORD_LINE="))
                {
                    int eq = line.IndexOf('=');
                    string k = line.Substring(0, eq);
                    if (!multi.ContainsKey(k)) multi[k] = new List<string>();
                    multi[k].Add(line.Substring(eq + 1));
                    continue;
                }
                foreach (string part in SplitKv(line))
                {
                    int eq = part.IndexOf('=');
                    d[part.Substring(0, eq)] = part.Substring(eq + 1);
                }
            }
            foreach (var kv in multi) d[kv.Key] = string.Join("|", kv.Value);
            // after_* 줄은 "after_angle total=.. ng=.. err=.." 형식
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                foreach (string p in new[] { "after_angle ", "after_operation ", "after_feature " })
                    if (line.StartsWith(p)) d[p.Trim()] = line.Substring(p.Length);
            }
            return d;
        }

        private static IEnumerable<string> SplitKv(string line)
        {
            // "a=1 b=2" 또는 "angle_T=0:..;..." (공백 없는 긴 값)
            if (line.StartsWith("angle_T=") || line.StartsWith("op_T=")) { yield return line; yield break; }
            if (line.StartsWith("after_")) yield break;
            foreach (string p in line.Split(' ')) if (p.Contains("=")) yield return p;
        }
    }
}
