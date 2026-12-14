using System;
using System.Collections.Generic;
using KAlign.Core.Cmm;
using KAlign.Core.Common;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.Tests
{
    /// <summary>설계서 6장 규칙을 작은 입력으로 확인하는 단위 시험</summary>
    internal static class UnitTests
    {
        private static RefInfo R(float nominal, float measured, float upper, float lower)
        {
            float dev = measured - nominal;
            return new RefInfo
            {
                FeatureId = "t",
                Measurement = new Measurement { ParameterName = "Y", NominalValue = nominal, MeasuredValue = measured, UpperToleranceLimit = upper, LowerToleranceLimit = lower, Deviation = dev }
            };
        }

        public static void Run()
        {
            TestRunner.Section("직경·나사 환산");
            TestRunner.Equal(6.8f, Util.TapToDrill("M8*1.25"), "M8*1.25 → 6.8");
            TestRunner.Equal(6.8f, Util.TapToDrill("M8×1.25"), "× 기호도 허용");
            TestRunner.Equal(11.8f, Util.TapToDrill("PT1/4*1.33"), "PT1/4 → 11.8");
            TestRunner.Equal(-1f, Util.TapToDrill("M7*1.0"), "표에 없으면 −1");
            TestRunner.Equal(1, Util.ParseDiameters("D11.6 DP68", '/').Count, "D11.6 DP68 → 1개");
            TestRunner.Near(11.6f, Util.ParseDiameters("D11.6 DP68", '/')[0], 1e-6f, "D11.6 DP68 → 11.6");
            TestRunner.Equal(2, Util.ParseDiameters("D6.8/10.5", '/').Count, "D6.8/10.5 → 2개");
            TestRunner.Check(Util.EqualDiameter("D16/16.03", 16.0f), "D16/16.03 와 16.000 일치");
            TestRunner.Check(!Util.EqualDiameter("D11.6", 11.7f), "11.6 ≠ 11.7");
            TestRunner.Check(Util.EqualDiameter("M8*1.25", 6.8f), "M8*1.25 와 6.800 일치");

            TestRunner.Section("숫자 포맷");
            TestRunner.Equal("0.0", Util.FormatValue(0.0), "0 → 0.0");
            TestRunner.Equal("-0.017", Util.FormatValue(-0.017), "-0.017");
            TestRunner.Equal("1.5", Util.FormatValue(1.5), "1.5");
            TestRunner.Equal("2.0", Util.FormatValue(2.0), "2 → 2.0");

            TestRunner.Section("측정 파일 한 줄 파싱");
            var cols = CmmReader.ParseLine("                Y      155.345       155.290         0.106        -0.106        0.055        |+++ ");
            TestRunner.Equal("Y", cols[0], "항목 Y");
            TestRunner.Equal("155.345", cols[1], "측정값");
            TestRunner.Equal("155.290", cols[2], "기준값");
            TestRunner.Equal("0.106", cols[3], "상한");
            TestRunner.Equal("-0.106", cols[4], "하한");
            TestRunner.Equal("0.055", cols[5], "편차");
            TestRunner.Equal("|+++", cols[6], "판정 막대");
            TestRunner.Equal(FeatureType.Cylinder, CmmReader.TypeFromToken("원통1(I)"), "원통");
            TestRunner.Equal(FeatureType.Plane, CmmReader.TypeFromToken("평면2"), "평면");
            TestRunner.Equal(FeatureType.Hole, CmmReader.TypeFromToken("원10(I)"), "원(홀)");

            TestRunner.Section("임계 필터");
            var list = new List<RefInfo> { R(10f, 10.05f, 0.1f, -0.1f), R(10f, 10.5f, 0.1f, -0.1f), R(10f, 10.01f, 0f, 0f) };
            var errs = new List<RefInfo>();
            AlignSession.FilterByErrorThreshold(list, errs, 2.0);
            TestRunner.Equal(1, list.Count, "남는 것 1개(편차 0.05)");
            TestRunner.Equal(2, errs.Count, "제외 2개(편차 5배, 상한 0)");

            TestRunner.Section("+/− 집합 채택 (70%)");
            var pos4 = new List<RefInfo> { R(0, -0.02f, 0.1f, -0.1f), R(0, -0.03f, 0.1f, -0.1f), R(0, -0.04f, 0.1f, -0.1f), R(0, -0.05f, 0.1f, -0.1f), R(0, 0.04f, 0.1f, -0.1f) };
            // Deviation = measured - nominal 이므로 위 4개는 − , 1개는 +
            var rest = new List<RefInfo>();
            var sel = AlignSession.SelectByCorrectRate(pos4, 0.7f, rest);
            TestRunner.Equal(4, sel.Count, "− 집합 80% 채택");
            TestRunner.Equal(1, rest.Count, "나머지 1개");
            var rest2 = new List<RefInfo>();
            var none = AlignSession.SelectByCorrectRate(new List<RefInfo> { R(0, 0.01f, 0.1f, -0.1f), R(0, -0.01f, 0.1f, -0.1f) }, 0.7f, rest2);
            TestRunner.Equal(0, none.Count, "50:50 이면 채택 없음");

            TestRunner.Section("최소 공차 비율 (30%)");
            var mn = AlignSession.CollectByMinRate(new List<RefInfo> { R(0, 0.02f, 0.1f, -0.1f), R(0, 0.04f, 0.1f, -0.1f) }, 0.3f);
            TestRunner.Equal(1, mn.Count, "20% 제외, 40% 채택");

            TestRunner.Section("Config 해석");
            AppConfig cfg = AppConfig.Parse("[Output]\nRate = 80\n[Option]\nCoordinateThreshold = 70\n[40]\nN1104 =-Z,Y,X,False,False,True\nN1999 = Z,Z,X,False,False,False\nN1998 = Z,Y,,False,False,False\n");
            TestRunner.Near(0.8f, cfg.Rate, 1e-6f, "Rate 80 → 0.8");
            AppConfig.AxisSpec sp;
            TestRunner.Equal<string>(null, cfg.TryGetAxisSpec("40", "N1104", out sp), "N1104 해석 성공");
            TestRunner.Equal(Axis.MinusZ, sp.Map[0], "측정 X → NC −Z");
            TestRunner.Equal(Axis.Y, sp.Map[1], "측정 Y → NC Y");
            TestRunner.Equal(Axis.X, sp.Map[2], "측정 Z → NC X");
            TestRunner.Check(sp.Invert[2] && !sp.Invert[0], "부호반전 Z만 true");
            TestRunner.Check(cfg.TryGetAxisSpec("40", "N1999", out sp) != null, "중복 축은 오류");
            TestRunner.Check(cfg.TryGetAxisSpec("40", "N1998", out sp) != null, "빈 축은 오류");
            TestRunner.Check(cfg.TryGetAxisSpec("40", "N0000", out sp) != null, "없는 그룹은 오류");
            TestRunner.Check(cfg.TryGetAxisSpec("50", "N1104", out sp) != null, "없는 라인은 오류");

            TestRunner.Section("저장 파일 모양 (원본 HDIA 보정후 파일과 같은 규칙)");
            string nl = Environment.NewLine;
            TestRunner.Equal("A" + nl + "%" + nl + nl, AlignSession.FileText(new[] { "A", "%" }), "끝 줄바꿈은 정확히 2개 (입력은 '%' 로 끝남)");
            TestRunner.Equal("A" + nl + "%" + nl + nl, AlignSession.FileText(new[] { "A", "%", "", "" }), "이미 빈 줄이 붙어 있어도 2개로 맞춤");
            var snS = new AlignSession(AppConfig.Parse("[Output]\nRate = 80\n"), System.IO.Path.GetTempPath()) { SnDate = new DateTime(2026, 10, 22) };
            string[] snOut = snS.WithSn(new[] { "%", "O7513(X)", "(SN=HTH2004002M13D20260811WI0000)", "(OP40)" });
            TestRunner.Equal("(SN=HTH2004002M13D20261022WC0001)", snOut[2], "SN: 날짜=보정한 날, 상태 I→C, 번호 +1");
            TestRunner.Equal("(OP40)", snOut[3], "SN 이외의 줄은 그대로");
            string[] snH = snS.WithSn(new[] { "%", "O7013(X)", "(SN=HTH2004002M13D20260811HI0000)" });
            TestRunner.Equal("(SN=HTH2004002M13D20261022HC0001)", snH[2], "개별(H) 파일도 H 를 유지");
            string[] snAgain = snS.WithSn(snOut);
            TestRunner.Equal("(SN=HTH2004002M13D20261022WC0002)", snAgain[2], "다시 보정하면 번호가 하나 더 늘어남");
            string[] snNone = snS.WithSn(new[] { "%", "O7513(X)", "(OP40)" });
            TestRunner.Equal("(OP40)", snNone[2], "SN 줄이 없으면 아무것도 바꾸지 않음");
            TestRunner.Equal("(SN=ABC)", snS.WithSn(new[] { "(SN=ABC)" })[0], "형식이 다른 SN 줄은 그대로");

            // ---- Siemens(OP50·OP60): 원본 HDIA 보정후 파일 20개에서 확인한 규칙
            string[] snSi = snS.WithSn(new[] { "PROC O_7513(REAL S_1ST_SEQ) SAVE", ";(SN=HTH2005002M13D20260821WC0002)", "" });
            TestRunner.Equal(";(SN=HTH2005002M13D20261022WC0003)", snSi[1], "Siemens SN 줄(앞의 ';' 유지): 날짜·번호 갱신");
            TestRunner.Equal(";(SN=HTH2006004M13D20261022WC0001)", snS.WithSn(new[] { ";(SN=HTH2006004M13D20260818WC0000)" })[0], "Siemens SN: 번호 0000 → 0001");            TestRunner.Equal("A" + nl + "M17" + nl + nl + nl, AlignSession.FileTextKeepTail(new[] { "A", "M17", "" }), "Siemens 끝 줄바꿈: 입력 끝 LL(읽기 시 빈 줄 1개) → 정답 RRR");
            TestRunner.Equal("A" + nl + "M17" + nl + nl + nl + nl, AlignSession.FileTextKeepTail(new[] { "A", "M17", "", "" }), "입력 LLL → RRRR");
            TestRunner.Equal("A" + nl + "M17" + nl + nl, AlignSession.FileTextKeepTail(new[] { "A", "M17" }), "입력 끝 줄바꿈 하나 → RR (최소 2개)");
            var si = new AlignSession(AppConfig.Parse("[Output]\nRate = 80\n"), System.IO.Path.GetTempPath());
            si.IsFanuc = false;
            TestRunner.Equal("A" + nl + "M17" + nl + nl + nl, si.FileTextFor(new[] { "A", "M17", "" }), "Siemens 세션은 FileTextKeepTail 을 씀");
            si.IsFanuc = true;
            TestRunner.Equal("A" + nl + "%" + nl + nl, si.FileTextFor(new[] { "A", "%" }), "Fanuc 세션은 기존 규칙(정확히 2개)");

            // ---- 이름 보조 일치(정규화 일치, 묶음 이름, 툴 키)
            TestRunner.Equal("F13,F14,F17", string.Join(",", CmmReader.SplitGroupName("F13F14F17")), "묶음 이름 F13F14F17 → F13, F14, F17");
            TestRunner.Equal("F18,F19", string.Join(",", CmmReader.SplitGroupName("F18F19;메모")), "';' 뒤 메모는 무시");
            TestRunner.Equal(0, CmmReader.SplitGroupName("BT31").Count, "묶음이 아닌 이름은 빈 목록");
            TestRunner.Equal(0, CmmReader.SplitGroupName("F13BT14").Count, "접두가 다르면 묶음이 아님");
            TestRunner.Equal(0, CmmReader.SplitGroupName("CUTINFACEN0").Count, "숫자가 하나뿐이면 묶음이 아님");
            var rr = new CmmReader.Result();
            foreach (string nm in new[] { "CutInFaceN0", "CutLotN0", "CutFrontFace", "F6", "F6_1", "N1", "N1_1" })
                rr.InOrder.Add(new CmmFeature { Id = nm });
            TestRunner.Equal(1, CmmReader.FindNormalized(rr, "CUT IN FACE N0").Count, "CUT IN FACE N0 ↔ CutInFaceN0");
            TestRunner.Equal(1, CmmReader.FindNormalized(rr, "CUT LOT N0;0.762").Count, "주석 뒤 값(;0.762)을 떼고 CutLotN0 와 일치");
            TestRunner.Equal(1, CmmReader.FindNormalized(rr, "CUT FRONT FACE").Count, "CUT FRONT FACE ↔ CutFrontFace");
            TestRunner.Equal(0, CmmReader.FindNormalized(rr, "F6").Count, "짧은 이름(F6)은 정규화 일치를 쓰지 않는다");
            TestRunner.Equal(0, CmmReader.FindNormalized(rr, "CUT MARKING FACE").Count, "측정에 없는 이름은 일치하지 않는다");
            TestRunner.Equal(2, CmmReader.Find(rr, "F6").Count, "정확 일치(F6, F6_1)는 기존대로");

            // ---- 저장 제외 설정(SKIP_SAVE_PHxxxx)
            var skipCfg = AppConfig.Parse("[50]\nSKIP_SAVE_PH1152 = True\nskip_save_ph1153 = TRUE\nSKIP_SAVE_PH1154 = False\nSKIP_SAVE_PH9999 = True\nSKIP_SAVE_PH1155 = 네\nPH1152 = Z,Y,X,False,False,False\n");
            var sk = new AlignSession(skipCfg, System.IO.Path.GetTempPath()) { LineNumber = "50" };
            foreach (string nm in new[] { "PH1152", "PH1153", "PH1154", "PH1155", "PH1156" }) sk.Ops.Add(nm, new OperationGroup { Key = nm });
            List<string> skipped = sk.ApplySkipSaveConfig();
            TestRunner.Equal("PH1152,PH1153", string.Join(",", skipped), "True 인 공정만 제외(대소문자 무시)");
            TestRunner.Check(!sk.Ops["PH1152"].IsSave && !sk.Ops["PH1153"].IsSave, "제외한 공정은 IsSave=false");
            TestRunner.Check(sk.Ops["PH1154"].IsSave, "False 로 쓴 공정은 저장 유지");
            TestRunner.Check(sk.Ops["PH1155"].IsSave, "값이 True/False 가 아니면 무시하고 저장 유지");
            TestRunner.Check(sk.Ops["PH1156"].IsSave, "설정이 없는 공정은 저장 유지");
            TestRunner.Check(sk.LogLines.Exists(lg => lg.Contains("SKIP_SAVE_PH1155")), "잘못된 값은 로그로 알림");
            TestRunner.Equal(0, new AlignSession(AppConfig.Parse("[40]\nSKIP_SAVE_PH1152 = True\n"), System.IO.Path.GetTempPath()) { LineNumber = "50" }.ApplySkipSaveConfig().Count, "다른 공정 번호의 섹션 설정은 쓰지 않는다");
            TestRunner.Equal(0, new AlignSession(AppConfig.Parse(""), System.IO.Path.GetTempPath()) { LineNumber = "50" }.ApplySkipSaveConfig().Count, "설정 파일에 섹션이 없어도 예외 없음");

            // ---- 매칭 제외(MatchingExclude_0xx)와 경계 한계(ToleranceLimit)
            var exCfg = AppConfig.Parse("[MatchingExclude_050]\nPH1309_CUT MARKING FACE=True\nPH1110_CUT IN FACE ROUGH N0 = False\n[MatchingExclude_60]\nPH1264_MARKING = true\n");
            var ex50 = new AlignSession(exCfg, System.IO.Path.GetTempPath()) { LineNumber = "50" };
            var exOp = new OperationGroup { Key = "PH1309" }; exOp.Features.Add(new NcFeature { Id = "CUT MARKING FACE" });
            ex50.Ops.Add("PH1309", exOp);
            var exRows = ex50.MapFeatures();
            TestRunner.Equal("제외 설정", exRows[0].Status, "[MatchingExclude_050] 의 형상은 측정 데이터가 없으면 경고 없이 '제외 설정' 으로 기록");
            TestRunner.Check(!ex50.LogLines.Exists(lg => lg.Contains("PH1309")), "제외한 형상은 측정 데이터가 없어도 경고 로그를 남기지 않는다(원본 Build 26)");
            var ex60 = new AlignSession(exCfg, System.IO.Path.GetTempPath()) { LineNumber = "60" };
            var exOp60 = new OperationGroup { Key = "PH1264" }; exOp60.Features.Add(new NcFeature { Id = "MARKING" });
            ex60.Ops.Add("PH1264", exOp60);
            TestRunner.Equal("제외 설정", ex60.MapFeatures()[0].Status, "[MatchingExclude_60](0 없는 표기)도 읽는다, true 소문자 허용");
            var exOp2 = new OperationGroup { Key = "PH1110" }; exOp2.Features.Add(new NcFeature { Id = "CUT IN FACE ROUGH N0" });
            var ex50b = new AlignSession(exCfg, System.IO.Path.GetTempPath()) { LineNumber = "50" }; ex50b.Ops.Add("PH1110", exOp2);
            TestRunner.Check(ex50b.MapFeatures()[0].Status != "제외 설정", "False 로 쓴 형상은 제외하지 않는다");
            var lim = new CorrectedResult { Ok = true, Upper = 0.1f, Lower = -0.1f, CorrectedDeviation = 0.08f };
            TestRunner.Check(AlignSession.IsNearLimit(lim, 0.75f), "OK 지만 공차의 80% → (LIMIT) 경계 형상");
            lim.CorrectedDeviation = -0.07f;
            TestRunner.Check(!AlignSession.IsNearLimit(lim, 0.75f), "공차의 70% 는 경계가 아님");
            lim.CorrectedDeviation = -0.09f;
            TestRunner.Check(AlignSession.IsNearLimit(lim, 0.75f), "음수 편차도 상한 기준으로 90% → 경계(원본 Build 26)");
            lim.CorrectedDeviation = 0.075f;
            TestRunner.Check(AlignSession.IsNearLimit(lim, 0.75f), "정확히 75% 도 경계(≥)");
            lim.Upper = 0f; lim.Lower = 0f; lim.CorrectedDeviation = -0.012f;
            TestRunner.Check(AlignSession.IsNearLimit(lim, 0.75f), "공차 0/0 항목은 0 ≥ 0 이라 경계(원본과 같게)");
            lim.Upper = 0.1f; lim.Lower = -0.1f; lim.CorrectedDeviation = -0.09f;
            lim.Ok = false;
            TestRunner.Check(!AlignSession.IsNearLimit(lim, 0.75f), "이미 NG 인 값은 (LIMIT) 이 아니라 NG 로 따로 처리");
            TestRunner.Equal(0.75f, AppConfig.Parse("[Option]\nToleranceLimit = 75\n").ToleranceLimit, "ToleranceLimit 75 → 0.75");
            TestRunner.Equal(0.8f, AppConfig.Parse("[Option]\n").ToleranceLimit, "없으면 80% (원본 HDIA Build 26 기본값)");
            TestRunner.Equal(0f, AppConfig.Parse("[Option]\nToleranceLimit = 0\n").ToleranceLimit, "0 으로 적으면 쓰지 않음");

            // ---- 원본 HDIA Build 26 과 맞춘 규칙들 (HDIA 엔진 기준 실행기와의 3자 비교에서 찾은 차이)
            // 탭 규격 직경: 표에 없는 규격(M8*1.25 → 6.75±0.1)
            TestRunner.Check(Util.EqualDiameter("M8*1.25", 6.8f), "탭 M8*1.25 와 측정 직경 6.8(표 값)");
            TestRunner.Check(Util.EqualDiameter("M10*1.25", 8.8f), "표에 없는 M10*1.25 → 8.75±0.1 안의 8.8 은 같다");
            TestRunner.Check(!Util.EqualDiameter("M10*1.25", 9.0f), "8.75±0.1 밖의 9.0 은 다르다");
            TestRunner.Check(Util.IsTapDrillMatch("M8*1.25", 6.7f) && !Util.IsTapDrillMatch("M8*1.25", 6.9f), "IsTapDrillMatch 경계");
            // 형상 이름 찾기: 공백을 모두 지우고 대소문자 무시(NC "CUT IN FACE N0" = 측정 "CutInFaceN0")
            var cmmFind = new KAlign.Core.Cmm.CmmReader.Result();
            var cf = new CmmFeature { Id = "CutInFaceN0" }; cmmFind.InOrder.Add(cf);
            var cf2 = new CmmFeature { Id = "CutInFaceN0_FRT" }; cmmFind.InOrder.Add(cf2);
            TestRunner.Equal(2, KAlign.Core.Cmm.CmmReader.Find(cmmFind, "CUT IN FACE N0").Count, "공백·대소문자 무시 + _ 접미 형상");
            TestRunner.Equal(0, KAlign.Core.Cmm.CmmReader.Find(cmmFind, "CUT IN FACE").Count, "접두만 같으면 아니다(^ID($|_.*$))");
            // 판정: 기준과 절대값이 같으면 부호로 판단, 공차 0/0 은 항상 OK
            var jcfg = AppConfig.Parse("[Option]\n");
            var js = new AlignSession(jcfg, System.IO.Path.GetTempPath()) { LineNumber = "40" };
            var jg = new OperationGroup { Key = "N1" }; var jf = new NcFeature { Id = "X" }; jg.Features.Add(jf);
            var jm = new Measurement { ParameterName = "X", MeasuredValue = 0.05f, NominalValue = -0.05f, UpperToleranceLimit = 0.1f, LowerToleranceLimit = -0.1f };
            var jr = typeof(AlignSession).GetMethod("AddResult", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var jres = (CorrectedResult)jr.Invoke(js, new object[] { jg, jf, "X", 0f, 0f, 0f, jm });
            TestRunner.Near(0.1f, jres.CorrectedDeviation, 0.0005f, "|측정|=|기준| 이면 부호가 큰 쪽(+0.05 > -0.05)은 +d");
            var jm0 = new Measurement { ParameterName = "X", MeasuredValue = 5f, NominalValue = 0f, UpperToleranceLimit = 0f, LowerToleranceLimit = 0f };
            var jres0 = (CorrectedResult)jr.Invoke(js, new object[] { jg, jf, "X", 0f, 0f, 0f, jm0 });
            TestRunner.Check(jres0.Ok, "공차 0/0 항목은 항상 OK");

            // 각도 블록 부호 반전(AngleApplyInvert): 첫 공정 축 설정 '-Z,Y,X' 가 아니라 'Z,Y,X,True,...' 로 적힌 원본 형식
            TestRunner.Check(!AppConfig.Parse("[Option]\n").AngleApplyInvert, "AngleApplyInvert 기본 False(이전 동작)");
            TestRunner.Check(AppConfig.Parse("[Option]\nAngleApplyInvert = True\n").AngleApplyInvert, "AngleApplyInvert = True");

            // ---- 각도 블록 전용 축 설정(ANGLE_PHxxxx)
            var angCfg = AppConfig.Parse("[50]\nPH1161 = Z,-Y,-X,True,False,False\nANGLE_PH1001 = -Z,-Y,-X\nANGLE_PH1004 = -Y,Z,-X\nANGLE_PH1009 = Z,Y\n");
            var sa = new AlignSession(angCfg, System.IO.Path.GetTempPath()) { LineNumber = "50" };
            var g1 = new AngleGroup { BlockName = "PH1001" };
            var g4 = new AngleGroup { BlockName = "PH1004" };
            var g5 = new AngleGroup { BlockName = "PH1005" };
            sa.Angles.Add("180", g1); sa.Angles.Add("270", g4); sa.Angles.Add("241.95", g5);
            TestRunner.Equal<string>(null, sa.ApplyAngleAxisConfig(), "각도 전용 축 설정 읽기 성공");
            TestRunner.Check(g1.AxisMap != null && g1.AxisMap[0] == Axis.MinusZ && g1.AxisMap[1] == Axis.MinusY && g1.AxisMap[2] == Axis.MinusX, "ANGLE_PH1001 = -Z,-Y,-X");
            TestRunner.Check(g4.AxisMap != null && g4.AxisMap[0] == Axis.MinusY && g4.AxisMap[1] == Axis.Z && g4.AxisMap[2] == Axis.MinusX, "ANGLE_PH1004 = -Y,Z,-X");
            TestRunner.Check(g5.AxisMap == null, "설정이 없는 각도 블록은 null(첫 공정 축 설정을 쓴다)");
            var angBad = new AlignSession(AppConfig.Parse("[50]\nANGLE_PH1001 = Z,Y\n"), System.IO.Path.GetTempPath()) { LineNumber = "50" };
            angBad.Angles.Add("180", new AngleGroup { BlockName = "PH1001" });
            TestRunner.Check(angBad.ApplyAngleAxisConfig() != null, "축이 3개 미만이면 오류 메시지");
            var angDup = new AlignSession(AppConfig.Parse("[50]\nANGLE_PH1001 = Z,-Z,X\n"), System.IO.Path.GetTempPath()) { LineNumber = "50" };
            angDup.Angles.Add("180", new AngleGroup { BlockName = "PH1001" });
            TestRunner.Check(angDup.ApplyAngleAxisConfig() != null, "중복 축(Z,-Z)은 오류 메시지");
            var angMis = new AlignSession(AppConfig.Parse("[50]\nANGLE_PH1001 = Z,Y,Q\n"), System.IO.Path.GetTempPath()) { LineNumber = "50" };
            angMis.Angles.Add("180", new AngleGroup { BlockName = "PH1001" });
            TestRunner.Check(angMis.ApplyAngleAxisConfig() != null, "알 수 없는 축 문자는 오류 메시지");
            var angClear = new AlignSession(AppConfig.Parse("[50]\n"), System.IO.Path.GetTempPath()) { LineNumber = "50" };
            var gc = new AngleGroup { BlockName = "PH1001", AxisMap = new[] { Axis.X, Axis.Y, Axis.Z } };
            angClear.Angles.Add("180", gc);
            angClear.ApplyAngleAxisConfig();
            TestRunner.Check(gc.AxisMap == null, "설정이 없어지면 이전에 읽은 전용 매핑이 지워진다(재적용 안전)");
        }
    }
}
