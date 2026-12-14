using System;
using System.Collections.Generic;
using KAlign.Core.Common;
using KAlign.Core.Model;

namespace KAlign.Core.Engine
{
    /// <summary>각도 → 공정 → 개별 형상 계산과 판정 (설계서 6.3~6.6절)</summary>
    public partial class AlignSession
    {
        private static int AxisIndex(string name)
        {
            switch (name) { case "X": return 0; case "Y": return 1; case "Z": return 2; default: return -1; }
        }

        // ------------------------------------------------------------------ 필터와 선택
        /// <summary>FilterByErrorThreshold: 뒤에서부터 검사, |상한| ≤ 0 또는 |편차|/|상한| &gt; thr 이면 오류 목록으로 이동</summary>
        public static void FilterByErrorThreshold(List<RefInfo> src, List<RefInfo> errors, double thr)
        {
            for (int i = src.Count - 1; i >= 0; i--)
            {
                RefInfo r = src[i];
                float up = Math.Abs(r.Measurement.UpperToleranceLimit);
                float dv = Math.Abs(r.Measurement.Deviation);
                if (up <= 0f || (double)(dv / up) > thr)
                {
                    r.IsErrorThreshold = true;
                    errors.Add(r);
                    src.RemoveAt(i);
                }
            }
        }

        /// <summary>SelectCMMListByCorrectRate: (+) 집합과 (−) 집합 중 비율이 correct_rate 를 넘는 쪽을 채택</summary>
        public static List<RefInfo> SelectByCorrectRate(List<RefInfo> list, float correctRate, List<RefInfo> rest)
        {
            if (list == null || list.Count == 0) return new List<RefInfo>();
            var pos = new List<RefInfo>();
            var neg = new List<RefInfo>();
            foreach (RefInfo c in list) { if (c.Measurement.Deviation >= 0f) pos.Add(c); else neg.Add(c); }
            int n = list.Count;
            float rp = (float)pos.Count / (float)n;
            float rn = (float)neg.Count / (float)n;
            bool fp = rp > correctRate, fn = rn > correctRate;
            if (fp && fn)
            {
                if (rp >= rn) { rest.AddRange(neg); return pos; }
                rest.AddRange(pos); return neg;
            }
            if (fp) { rest.AddRange(neg); return pos; }
            if (fn) { rest.AddRange(pos); return neg; }
            rest.AddRange(list);
            return new List<RefInfo>();
        }

        /// <summary>
        /// CollectByMinCorrectRate: |편차| ÷ (편차&lt;0 ? |하한| : |상한|) ≥ min_rate 인 것만.
        /// 경계값(예 0.045/0.15 = 정확히 30%)에서 float 비교가 JIT(x86 80비트 레지스터)에 따라 달라지므로,
        /// 원본과 같은 한 식(`Math.Abs(dev) / tol >= minRate`)을 그대로 쓴다. 이 PC의 x86 빌드에서 이 식은 False 가 된다.
        /// </summary>
        public static List<RefInfo> CollectByMinRate(List<RefInfo> list, float minRate)
        {
            var res = new List<RefInfo>();
            if (list == null || list.Count == 0) return res;
            foreach (RefInfo c in list)
            {
                float dev = c.Measurement.Deviation;
                float tol = dev < 0f ? Math.Abs(c.Measurement.LowerToleranceLimit) : Math.Abs(c.Measurement.UpperToleranceLimit);
                if (tol <= 0f) continue;
                if (Math.Abs(dev) / tol >= minRate) res.Add(c);
            }
            return res;
        }

        private static float Best(List<RefInfo> items)
        {
            if (items == null || items.Count == 0) return 0f;
            float num = 0f;
            foreach (RefInfo it in items) num += it.Measurement.NominalValue - it.Measurement.MeasuredValue;
            return (float)Math.Round(num / (float)items.Count, 3);
        }

        // ------------------------------------------------------------------ 초기화
        private void ClearComputeItems()
        {
            foreach (AngleGroup a in Angles.Values) a.ClearComputeData();
            ClearComputeOperations();
        }

        private void ClearComputeOperations()
        {
            foreach (OperationGroup g in Ops.Values)
            {
                g.ClearComputeData();
                foreach (NcFeature f in g.Features) { f.ClearComputeData(); f.IsFeatureCorrection = false; }
            }
        }

        private List<RefInfo>[] CollectAxisLists(IEnumerable<NcFeature> features)
        {
            var L = new[] { new List<RefInfo>(), new List<RefInfo>(), new List<RefInfo>() };
            foreach (NcFeature f in features)
                foreach (CmmFeature c in f.RefCmm)
                    foreach (Measurement m in c.Measurements)
                    {
                        int i = AxisIndex(m.ParameterName);
                        if (i >= 0) L[i].Add(new RefInfo { FeatureId = f.Id, Measurement = m });
                    }
            return L;
        }

        // ------------------------------------------------------------------ ① 각도 보정
        public void ComputeAngle()
        {
            ClearComputeItems();
            foreach (KeyValuePair<string, AngleGroup> kv in Angles.Pairs)
            {
                AngleGroup ag = kv.Value;
                var L = new[] { new List<RefInfo>(), new List<RefInfo>(), new List<RefInfo>() };
                foreach (OperationItem it in ag.Ops)
                {
                    if (!it.CalcInAngle) continue;
                    OperationGroup g;
                    if (!Ops.TryGet(it.OpName, out g)) continue;
                    List<RefInfo>[] sub = CollectAxisLists(g.Features);
                    for (int i = 0; i < 3; i++) L[i].AddRange(sub[i]);
                }
                for (int i = 0; i < 3; i++) ComputeAngleOne(L[i], ag);
            }
            MakeResult();
            UpdateCalcInOperation();
            ComputeStep = 1;
        }

        private void ComputeAngleOne(List<RefInfo> list, AngleGroup ag)
        {
            if (list.Count == 0) return;
            double thr = Config.ApplyErrorAngle ? Config.ErrorAngleThreshold : ag.ErrorThreshold;
            FilterByErrorThreshold(list, ag.ErrorList, thr);
            float v = Best(list) * Config.Rate;
            if (v != 0f && list.Count > 0)
            {
                int i = AxisIndex(list[0].Measurement.ParameterName);
                if (i >= 0) ag.T[i] = v;
            }
        }

        /// <summary>각도 단계 후: 결과가 오류/NG 인 공정만 다음 단계(CalcInOperation)로 넘긴다.</summary>
        private void UpdateCalcInOperation()
        {
            foreach (AngleGroup ag in Angles.Values)
                foreach (OperationItem it in ag.Ops)
                {
                    OperationGroup g = Ops[it.OpName];
                    bool bad = false;
                    foreach (NcFeature f in g.Features)
                    {
                        foreach (CorrectedResult r in f.Results)
                            if (r.ErrAngle || r.ErrCoordinate || r.ErrFeature || !r.Ok) { bad = true; break; }
                        if (bad) break;
                    }
                    it.CalcInOperation = bad;
                }
        }

        // ------------------------------------------------------------------ ② 공정 보정
        public void ComputeOperation()
        {
            ClearComputeOperations();
            foreach (KeyValuePair<string, OperationGroup> kv in Ops.Pairs)
            {
                OperationGroup g = kv.Value;
                AngleGroup ag;
                string ak = g.AngleKey;
                if (!string.IsNullOrEmpty(ak) && Angles.TryGet(ak, out ag) && !ag.IsCalcInOperation(kv.Key)) continue;
                List<RefInfo>[] L = CollectAxisLists(g.Features);
                for (int i = 0; i < 3; i++) ComputeOperationOne(L[i], g);
            }
            ApplyPriority();
            MakeResult();
            ComputeStep = 2;
        }

        private void ComputeOperationOne(List<RefInfo> list, OperationGroup g)
        {
            if (list == null || list.Count == 0) return;
            float[] ta = { 0f, 0f, 0f };
            AngleGroup ag;
            string ak = g.AngleKey;
            // 원본 HDIA Build 26 (computeTranslationOperationGroup): 각도 보정값이 없으면(NaN) 0 으로 본다. Build 21 은 NaN 이 그대로 번져 공정 값이 NaN 이 됐다.
            if (!string.IsNullOrEmpty(ak) && Angles.TryGet(ak, out ag))
                for (int a = 0; a < 3; a++) ta[a] = Util.IsValid(ag.T[a]) ? ag.T[a] : 0f;
            float correctRate = Config.CoordinateThreshold;
            float minRate = Config.MinTolerance;
            float rate = Config.Rate;
            double thr = Config.ApplyErrorCoordinate ? Config.ErrorCoordinateThreshold : g.ErrorThreshold;
            FilterByErrorThreshold(list, g.ErrorList, thr);
            var rest = new List<RefInfo>();
            List<RefInfo> sel = CollectByMinRate(SelectByCorrectRate(list, correctRate, rest), minRate);
            float v = Best(sel) * rate;
            if (v != 0f && sel.Count > 0)
            {
                int i = AxisIndex(sel[0].Measurement.ParameterName);
                if (i >= 0) g.T[i] = v - ta[i];   // 각도 값이 없으면(NaN) 위에서 0 으로 바꿔 둔 값을 쓴다(원본 Build 26)
            }
        }

        private void ApplyPriority()
        {
            foreach (OperationGroup g in Ops.Values)
            {
                string ak = g.AngleKey;
                List<HoleChartItem> hc;
                if (string.IsNullOrEmpty(ak) || !HoleChart.TryGetValue(ak, out hc)) continue;
                foreach (HoleChartItem item in hc)
                {
                    if (!string.IsNullOrEmpty(item.TopPriorityTool) && item.ToolList.Contains(g.CuttingNo) && g.CuttingNo != item.TopPriorityTool)
                    {
                        foreach (OperationGroup og in Ops.Values)
                        {
                            if (og.CuttingNo == item.TopPriorityTool)
                            {
                                for (int i = 0; i < 3; i++) if (Util.IsValid(og.T[i])) g.T[i] = og.T[i];
                                break;
                            }
                        }
                    }
                }
            }
        }

        /// <summary>공정 매칭 직후 화면이 하는 일: NG/오류가 있는 형상을 개별 보정 대상으로 체크 (initCheckedListBoxFeatureAll)</summary>
        public void MarkFeatureTargets()
        {
            float lim = Config.ToleranceLimit;
            foreach (OperationGroup g in Ops.Values)
                foreach (NcFeature f in g.Features)
                {
                    bool bad = false, near = false;
                    foreach (CorrectedResult r in f.Results)
                    {
                        if (r.ErrAngle || r.ErrCoordinate || r.ErrFeature || !r.Ok) bad = true;
                        // 원본은 앞선 항목에 오류·NG 가 없을 때만 경계 검사를 한다(어느 쪽이든 형상은 체크된다)
                        if (!bad && !near && lim > 0f && IsNearLimit(r, lim)) near = true;
                    }
                    if (bad || near) f.IsFeatureCorrection = true;
                }
        }

        /// <summary>
        /// OK 지만 보정 후 편차가 공차 한계(ToleranceLimit) 비율 이상인 경계 값인지(원본의 "(LIMIT)" 형상).
        /// 원본 HDIA Build 26(WorkMenu_Report.addCheckedListBoxFeature)과 같다: |보정후 편차| ≥ |상한| × 비율. 음수 편차도 하한이 아니라 항상 상한을 쓰고,
        /// 같을 때도 경계로 본다(≥). 상한이 0 인 항목(공차 0/0)은 0 ≥ 0 이라 참이 된다. 오류(EA/EC/EF)·NG 가 하나라도 있는 형상은 이 규칙을 보지 않는다.
        /// </summary>
        public static bool IsNearLimit(CorrectedResult r, float limit)
        {
            if (!r.Ok || !Util.IsValid(r.CorrectedDeviation) || !Util.IsValid(r.Upper)) return false;
            return Math.Abs(r.CorrectedDeviation) >= Math.Abs(r.Upper) * limit;
        }

        /// <summary>경계(LIMIT) 값을 가진 형상 수 — 화면·로그 안내용</summary>
        public int CountLimitFeatures()
        {
            float lim = Config.ToleranceLimit;
            if (lim <= 0f) return 0;
            int n = 0;
            foreach (OperationGroup g in Ops.Values)
                foreach (NcFeature f in g.Features)
                    foreach (CorrectedResult r in f.Results)
                        if (IsNearLimit(r, lim)) { n++; break; }
            return n;
        }

        // ------------------------------------------------------------------ ③ 개별 형상 보정
        public void ComputeFeature()
        {
            float rate = Config.Rate;
            foreach (OperationGroup g in Ops.Values)
            {
                AngleGroup ag;
                string ak = g.AngleKey;
                Angles.TryGet(ak, out ag);
                foreach (NcFeature f in g.Features)
                {
                    f.ClearComputeData();
                    if (!f.IsFeatureCorrection) continue;
                    foreach (CmmFeature c in f.RefCmm)
                        foreach (Measurement m in c.Measurements)
                        {
                            int i = AxisIndex(m.ParameterName);
                            if (i < 0) continue;
                            float ta = (ag != null && Util.IsValid(ag.T[i])) ? ag.T[i] : 0f;
                            float tg = Util.IsValid(g.T[i]) ? g.T[i] : 0f;
                            float item = (m.NominalValue - (m.MeasuredValue + ta + tg)) * rate;
                            if (i == 0) f.TranslationX.Add(item); else if (i == 1) f.TranslationY.Add(item); else f.TranslationZ.Add(item);
                        }
                }
            }
            MakeResult();
            ComputeStep = 3;
        }

        // ------------------------------------------------------------------ ④ 판정
        private static float JudgeValue(float dev, float lower, float upper)
        {
            if (dev >= lower && dev <= upper) return 0f;
            if (dev < lower) return dev - lower;
            return (float)Math.Round(dev - upper, 3);
        }

        private CorrectedResult AddResult(OperationGroup g, NcFeature f, string name, float ta, float t1, float t2, Measurement m)
        {
            bool ea = false, ec = false, ef = false;
            AngleGroup ag;
            string ak = !string.IsNullOrEmpty(g.AngleA) ? g.AngleA : g.AngleB;
            if (!string.IsNullOrEmpty(ak) && Angles.TryGet(ak, out ag))
                foreach (RefInfo r in ag.ErrorList) if (ReferenceEquals(m, r.Measurement)) { ea = true; break; }
            if (!ea)
                foreach (RefInfo r in g.ErrorList) if (ReferenceEquals(m, r.Measurement)) { ec = true; break; }
            if (!ec)
                foreach (RefInfo r in f.ErrorList) if (ReferenceEquals(m, r.Measurement)) { ef = true; break; }

            if (!Util.IsValid(ta)) ta = 0f;
            if (!Util.IsValid(t1)) t1 = 0f;
            if (!Util.IsValid(t2)) t2 = 0f;
            float c = (float)Math.Round(m.MeasuredValue + t2 + t1 + ta, 3);
            float d = Math.Abs(c - m.NominalValue);
            // 원본 HDIA Build 26 (clsNCData.addCorrectedResult): 절대값이 같으면(예: 기준 0 에 대한 ±값) 부호를 보고 크면 +d, 작으면 -d.
            // Build 21 은 이때 0 이었다. 기준값이 0 인 위치도 항목에서 편차가 나온다.
            float dev = Math.Abs(c) > Math.Abs(m.NominalValue) ? d
                      : (Math.Abs(c) < Math.Abs(m.NominalValue) ? -d
                      : (c > m.NominalValue ? d : (c < m.NominalValue ? -d : 0f)));
            dev = (float)Math.Round(dev, 3);
            float res = JudgeValue(dev, m.LowerToleranceLimit, m.UpperToleranceLimit);
            // 공차가 0/0 인 항목은 판정 대상이 아니라 항상 OK 이고 오류 표시도 하지 않는다(원본 Build 26).
            if (m.LowerToleranceLimit == 0f && m.UpperToleranceLimit == 0f) { res = 0f; ea = false; ec = false; ef = false; }
            return new CorrectedResult
            {
                FeatureId = name, ParameterName = m.ParameterName,
                MeasuredValue = m.MeasuredValue, NominalValue = m.NominalValue, Upper = m.UpperToleranceLimit, Lower = m.LowerToleranceLimit,
                Deviation = m.Deviation, CmmResult = m.Result,
                TranslationAngle = ta, Translation1st = t1, Translation2nd = t2,
                CorrectedValue = c, CorrectedDeviation = dev, CorrectedResultValue = res, Ok = res == 0f,
                ErrAngle = ea, ErrCoordinate = ec, ErrFeature = ef,
            };
        }

        /// <summary>결과 생성 + 집계. 끝에서 NC 줄을 다시 계산한다(원본 MakeResultData → NCUpdater.Update)</summary>
        public void MakeResult()
        {
            Total = Ng = Error = 0;
            NgGroups.Clear();
            foreach (KeyValuePair<string, OperationGroup> kv in Ops.Pairs)
            {
                OperationGroup g = kv.Value;
                AngleGroup ag = null;
                string ak = !string.IsNullOrEmpty(g.AngleA) ? g.AngleA : g.AngleB;
                if (ak != null) Angles.TryGet(ak, out ag);
                foreach (NcFeature f in g.Features)
                {
                    f.Results.Clear();
                    if (f.RefCmm.Count <= 0) continue;
                    float[] avr = { 0f, 0f, 0f };
                    List<float>[] lists = { f.TranslationX, f.TranslationY, f.TranslationZ };
                    for (int i = 0; i < 3; i++)
                    {
                        if (lists[i].Count > 0)
                        {
                            float s = 0f;
                            foreach (float x in lists[i]) s += x;
                            avr[i] = s / (float)lists[i].Count;
                        }
                    }
                    f.Avr = avr;
                    foreach (CmmFeature c in f.RefCmm)
                    {
                        Total++;
                        foreach (Measurement m in c.Measurements)
                        {
                            int i = AxisIndex(m.ParameterName.ToUpper());
                            if (i < 0) continue;
                            float ta = ag != null ? ag.T[i] : float.NaN;
                            CorrectedResult r = AddResult(g, f, c.Id, ta, g.T[i], avr[i], m);
                            bool second = Util.IsValid(r.Translation2nd) && r.Translation2nd != 0f;
                            if (!second && r.ErrAngle) { NgGroups.Add(kv.Key); Error++; }
                            else if (!second && r.ErrCoordinate) { NgGroups.Add(kv.Key); Error++; }
                            else if (!second && r.ErrFeature) { NgGroups.Add(kv.Key); Error++; }
                            else if (!r.Ok) { NgGroups.Add(kv.Key); Ng++; }
                            f.Results.Add(r);
                        }
                    }
                }
            }
            RebuildNc();
            MeasuredTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        // 서버 전송용 값 (WorkView_Send.uploadResult)
        public int OkCount { get { return Total - (Ng + Error); } }
        public int NgCount { get { return Ng + Error; } }
    }
}
