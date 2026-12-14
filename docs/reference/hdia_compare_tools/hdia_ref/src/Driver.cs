// HDIA Build 26 엔진 기준 실행기. 사례 하나(보정전 폴더)를 원본 HDIA 와 같은 순서로 돌려 결과를 TSV 로 덤프한다.
// 순서(원본 화면 흐름): FrmOpen → LoadCMMData / LoadTranslationData → MappingNCDataWithCMMData
//   → [각도 매칭] 축 설정 읽기 + ComputeMatchDataAngleGroup → [공정 매칭] ComputeMatchDataOperationGroup + initCheckedListBoxFeatureAll
//   → (정답이 7013 을 바꾼 사례만) 개별 형상 체크 + ComputeTranslationFeature → NC 저장(SaveNCFile)
// 사용: HdiaRef.exe <사례폴더> <HDIA Config.ini(UTF-8로 변환본)> <HDIA 폴더(Locale.xml, HoleChart.xml)> <작업폴더> <출력폴더> <공정 40|50|60> <호기 알파벳 A..J> [개별체크 형상목록파일]
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace HDIA
{
    internal static class Driver
    {
        static string F(float v) { return float.IsNaN(v) || float.IsInfinity(v) ? "NaN" : v.ToString("0.######", CultureInfo.InvariantCulture); }

        static string Pick(string dir, string pat, bool mod)
        {
            string pick = null;
            foreach (string f in Directory.GetFiles(dir, "*.txt").OrderBy(x => x))
            {
                string n = Path.GetFileName(f);
                if (n.Contains(pat) && (n.Contains("_modify") == mod)) pick = f;
            }
            return pick;
        }

        static int Main(string[] a)
        {
            Console.OutputEncoding = Encoding.UTF8;
            string caseDir = a[0], cfg = a[1], hdiaDir = a[2], work = a[3], outDir = a[4], op = a[5], unit = a[6];
            string featListFile = a.Length > 7 ? a[7] : null;
            Directory.CreateDirectory(work); Directory.CreateDirectory(outDir);
            Env.DataPath = work; Env.StartupPath = hdiaDir; Env.ConfigPath = cfg; Env.LicensePath = Path.Combine(work, "License.dat");
            clsLocale.LocalePath = Path.Combine(hdiaDir, "Locale.xml");
            clsLocale.SetLocaleSetting("KOR");
            IniControl.LoadConfigData();

            string before = Path.Combine(caseDir, "보정전");
            string cmm = Directory.GetFiles(before, "HTH*.txt").OrderBy(x => x).First();
            string c7513 = Pick(before, "7513", false), c7013 = Pick(before, "7013", false);

            // FrmMain.WorkMenuMain_onOpenedData
            clsNCData.IsOpendNewData = true;
            clsCMMData.LoadCMMData(cmm);
            clsNCData.LoadTranslationData(c7513, c7013);
            IniControl.ResetEquivalentOperationList();
            // WorkMenu_Main.btnOpen_Click
            clsNCData.MappingNCDataWithCMMData();

            var sb = new StringBuilder();
            // 헤더
            sb.AppendLine("#CASE\t" + Path.GetFileName(caseDir) + "\tOP=" + clsNCData.OperationName + "\tCOL=" + clsNCData.OperationColumn + "\tMACH=" + clsNCData.MachineNumber + "\tFANUC=" + NCUpdater.IsFanuc + "\tCPCODE=" + NCUpdater.CPCodeOK + "\tOPLIC=" + NCUpdater.OperationOK);

            // 매핑 결과
            foreach (var kv in clsNCData.dicOperationGroup)
                foreach (var f in kv.Value.Features)
                    sb.AppendLine("MAP\t" + kv.Key + "\t" + f.ID + "\t" + f.RefCMMDataFeatureList.Count);

            // WorkMenu_Main.btnMatching_Click: 축 설정 → 각도 계산
            string opName = clsNCData.OperationName;
            foreach (var kv in clsNCData.dicOperationGroup)
            {
                string[] arr = IniControl.dicSectionConfig[opName][kv.Key].ToString().Split(',');
                var ax = new Axis[3];
                for (int i = 0; i < 3; i++)
                {
                    switch (arr[i])
                    {
                        case "X": ax[i] = Axis.eX; break;
                        case "-X": ax[i] = Axis.eMinusX; break;
                        case "Y": ax[i] = Axis.eY; break;
                        case "-Y": ax[i] = Axis.eMinusY; break;
                        case "Z": ax[i] = Axis.eZ; break;
                        case "-Z": ax[i] = Axis.eMinusZ; break;
                    }
                }
                kv.Value.SetAxisOperation(ax[0], ax[1], ax[2]);
                kv.Value.SetAxisOperationInvertSign(bool.Parse(arr[3]), bool.Parse(arr[4]), bool.Parse(arr[5]));
            }
            clsNCData.ComputeMatchDataAngleGroup();
            clsNCData.ComputeStepCount = 1;
            Dump(sb, "ANGLE");

            // WorkMenu_Report.btnOperationMatching_Click
            clsNCData.ComputeMatchDataOperationGroup();
            AutoCheckAll();
            clsNCData.ComputeStepCount = 2;
            Dump(sb, "OPER");
            DumpChecked(sb);

            // 개별 단계: 사용자가 체크한 형상 목록(정답 7013 이 바뀐 형상)이 주어지면 그 형상만 체크하고 실행한다
            if (featListFile != null && File.Exists(featListFile))
            {
                var want = new HashSet<string>(File.ReadAllLines(featListFile, Encoding.UTF8).Select(x => x.Trim()).Where(x => x.Length > 0));
                foreach (var kv in clsNCData.dicOperationGroup)
                    foreach (var f in kv.Value.Features) f.IsFeatureCorrection = want.Contains(kv.Key + "|" + f.ID);
                clsNCData.ComputeTranslationFeature();
                clsNCData.ComputeStepCount = 3;
                Dump(sb, "FEAT");
            }

            // 저장 (WorkMenu_NC.btnSaveModifyNC_Click 가 부르는 NCUpdater.SaveNCFile). 라이선스 확인은 화면 버튼 활성화 조건이라 건너뜀.
            NCUpdater.SaveNCFile();
            sb.AppendLine("SAVED\t" + (NCUpdater.LastSaveCoordinateFilePathName ?? "") + "\t" + (NCUpdater.LastSaveFeatureFilePathName ?? ""));
            {
                int tot = clsNCData.TotalcomputedCount, ngc = clsNCData.NGcomputedCount + clsNCData.ErrorcomputedCount, org = clsNCData.OrgNGcomputedCount;
                int ch1 = NCUpdater.IsCoordinateFileChanged() ? (NCUpdater.ModifiedCoordinateNCLineIndex.Count - 1) : 0;
                int ch2 = NCUpdater.IsFeatureFileChanged() ? (NCUpdater.ModifiedFeatureNCLineIndex.Count - 1) : 0;
                sb.AppendLine("SERVER\t" + clsCommon.GetCurrentEquip_cd() + "\t" + tot + "\t" + (tot - ngc) + "\t" + ngc + "\t" + (tot - org) + "\t" + org + "\t" + ch1 + "\t" + ch2 + "\t" + NCUpdater.OldCMMFileSirialNumber + "\t" + (NCUpdater.IsInitialSirialNumber ? "I" : "C"));
            }
            foreach (string l in OutputLog.Lines) sb.AppendLine("LOG\t" + l.Replace("\r", " ").Replace("\n", " ").Replace("\t", " "));
            File.WriteAllText(Path.Combine(outDir, "hdia_dump.tsv"), sb.ToString(), new UTF8Encoding(false));
            return 0;
        }

        // WorkMenu_Report.initCheckedListBoxFeatureAll + addCheckedListBoxFeature(LIMIT) 와 같은 자동 체크
        static void AutoCheckAll()
        {
            foreach (var kv in clsNCData.dicOperationGroup)
                foreach (var feature in kv.Value.Features)
                {
                    bool bad = false;
                    foreach (var r in feature.CorrectedResultList)
                        if (r.IsErrorMeasurementAngle || r.IsErrorMeasurementCoordinate || r.IsErrorMeasurementFeature || !r.CorrectedResultOK) bad = true;
                    if (bad) feature.IsFeatureCorrection = true;
                }
            float limit = 80f;
            if (IniControl.dicSectionConfig.ContainsKey("Option") && IniControl.dicSectionConfig["Option"].ContainsKey("ToleranceLimit"))
                float.TryParse(IniControl.dicSectionConfig["Option"]["ToleranceLimit"], NumberStyles.Float, CultureInfo.InvariantCulture, out limit);
            limit *= 0.01f;
            // addCheckedListBoxFeature 는 각도 그룹을 고르면 그 그룹의 공정마다 호출된다(원본은 화면 선택 시 일어남). 모든 각도 그룹의 공정에 적용한다.
            foreach (var ag in clsNCData.dicAngleGroup.Values)
                foreach (var oi in ag.OperationKeyList)
                {
                    if (!clsNCData.dicOperationGroup.ContainsKey(oi.OpName)) continue;
                    foreach (var feature in clsNCData.dicOperationGroup[oi.OpName].Features)
                    {
                        bool a = false, c = false, ff = false, ng = false, lim = false;
                        foreach (var r in feature.CorrectedResultList)
                        {
                            if (r.IsErrorMeasurementAngle) a = true;
                            if (r.IsErrorMeasurementCoordinate) c = true;
                            if (r.IsErrorMeasurementFeature) ff = true;
                            if (!r.CorrectedResultOK) ng = true;
                            if (!lim && !a && !c && !ff && !ng && clsCommon.IsValidValue(r.CMMUpperToleranceLimit))
                            {
                                if (Math.Abs(r.CorrectedDivation) >= Math.Abs(r.CMMUpperToleranceLimit) * limit) lim = true;
                            }
                        }
                        // 원본 분기 순서: (!second&&a)→_EA, c→_EC, ff→_EF, ng→_NG, lim→ IsFeatureCorrection = true
                        bool second = false;
                        foreach (var r in feature.CorrectedResultList) if (clsCommon.IsValidValue(r.TranslationValue2nd) && r.TranslationValue2nd != 0f) second = true;
                        if (!second && a) { }
                        else if (!second && c) { }
                        else if (!second && ff) { }
                        else if (ng) { }
                        else if (lim) feature.IsFeatureCorrection = true;
                    }
                }
        }

        static void DumpChecked(StringBuilder sb)
        {
            foreach (var kv in clsNCData.dicOperationGroup)
                foreach (var f in kv.Value.Features)
                    sb.AppendLine("CHK\t" + kv.Key + "\t" + f.ID + "\t" + (f.IsFeatureCorrection ? 1 : 0));
        }

        static void Dump(StringBuilder sb, string stage)
        {
            sb.AppendLine("COUNT\t" + stage + "\t" + clsNCData.TotalcomputedCount + "\t" + clsNCData.NGcomputedCount + "\t" + clsNCData.ErrorcomputedCount);
            foreach (var kv in clsNCData.dicAngleGroup)
                sb.AppendLine("AG\t" + stage + "\t" + kv.Key + "\t" + kv.Value.BlockName + "\t" + F(kv.Value.TranslationCMMX) + "\t" + F(kv.Value.TranslationCMMY) + "\t" + F(kv.Value.TranslationCMMZ));
            foreach (var kv in clsNCData.dicOperationGroup)
            {
                var g = kv.Value;
                sb.AppendLine("OG\t" + stage + "\t" + kv.Key + "\t" + g.GroupCuttingNo + "\t" + (string.IsNullOrEmpty(g.AngleA) ? g.AngleB : g.AngleA) + "\t" + F(g.TranslationCMMX) + "\t" + F(g.TranslationCMMY) + "\t" + F(g.TranslationCMMZ));
                foreach (var f in g.Features)
                    foreach (var r in f.CorrectedResultList)
                        sb.AppendLine("CR\t" + stage + "\t" + kv.Key + "\t" + f.ID + "\t" + r.CMMFeatureID + "\t" + r.CMMParameterName + "\t" + F(r.CMMMeasuredValue) + "\t" + F(r.CMMNominalValue)
                            + "\t" + F(r.CMMUpperToleranceLimit) + "\t" + F(r.CMMLowerToleranceLimit) + "\t" + F(r.CMMDeviation) + "\t" + F(r.TranslationValueAngle) + "\t" + F(r.TranslationValue1st)
                            + "\t" + F(r.TranslationValue2nd) + "\t" + F(r.CorrectedValue) + "\t" + F(r.CorrectedDivation) + "\t" + (r.CorrectedResultOK ? 1 : 0)
                            + "\t" + (r.IsErrorMeasurementAngle ? 1 : 0) + (r.IsErrorMeasurementCoordinate ? 1 : 0) + (r.IsErrorMeasurementFeature ? 1 : 0));
            }
        }
    }
}
