using System;
using System.Collections.Generic;
using KAlign.Core.Common;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.App
{
    internal enum HoleState { None = 0, Ok = 1, Ng = 2, Error = 3 }

    /// <summary>한 항목(X/Y/Z/D/위치도 등)의 보정 결과 한 줄.</summary>
    internal sealed class ItemStatus
    {
        public string Op = "", FeatureId = "", Parameter = "";
        public float Measured, Nominal, Upper, Lower, Deviation, CorrectedDeviation;
        public HoleState State;
        public string Why = "";        // ERROR_ANGLE 등
    }

    /// <summary>같은 홀번호의 모든 공정·항목을 모은 것. 상태는 가장 나쁜 항목을 따른다(ERROR > NG > OK).</summary>
    internal sealed class HoleStatus
    {
        public string HoleId = "";
        public HoleSpot Spot;                      // null 이면 홀 지도에 위치가 없는 형상
        public readonly List<ItemStatus> Items = new List<ItemStatus>();
        public readonly List<string> Ops = new List<string>();      // 이 홀이 속한 공정 키
        public HoleState State
        {
            get
            {
                HoleState worst = HoleState.None;
                foreach (ItemStatus i in Items) if ((int)i.State > (int)worst) worst = i.State;
                return worst;
            }
        }
        public int NgCount { get { int n = 0; foreach (ItemStatus i in Items) if (i.State == HoleState.Ng) n++; return n; } }
        public int ErrCount { get { int n = 0; foreach (ItemStatus i in Items) if (i.State == HoleState.Error) n++; return n; } }
    }

    /// <summary>세션의 보정 결과(CorrectedResult)를 홀번호 기준으로 모은다. 읽기만 하고 계산 결과는 바꾸지 않는다.
    /// 판정은 비교 리포트 표(WorkView_Report.addCMMDataFeature)와 같은 규칙이다: 개별 보정이 없으면 각도·좌표 오류를 ERROR, 개별 보정이 있으면 개별 오류만 ERROR, 그 밖에 !Ok 는 NG.</summary>
    internal static class HoleStatusBuilder
    {
        public static HoleState Classify(CorrectedResult r, out string why)
        {
            why = "";
            bool second = Util.IsValid(r.Translation2nd) && r.Translation2nd != 0f;
            if (!second && r.ErrAngle) { why = "ERROR_ANGLE"; return HoleState.Error; }
            if (!second && r.ErrCoordinate) { why = "ERROR_COORD"; return HoleState.Error; }
            if (second && r.ErrFeature) { why = "ERROR_FEATURE"; return HoleState.Error; }
            return r.Ok ? HoleState.Ok : HoleState.Ng;
        }

        /// <param name="opKey">"전체" 또는 빈 값이면 모든 공정, 아니면 그 공정 키만</param>
        /// <param name="unmapped">지도에 위치가 없는 형상 이름 (면 전체 가공 BottomFace 등)</param>
        public static List<HoleStatus> Build(AlignSession s, string opKey, List<HoleStatus> unmapped)
        {
            bool all = string.IsNullOrEmpty(opKey) || opKey == "전체";
            var byId = new Dictionary<string, HoleStatus>(StringComparer.OrdinalIgnoreCase);
            var order = new List<HoleStatus>();
            foreach (KeyValuePair<string, OperationGroup> kv in s.Ops.Pairs)
            {
                if (!all && kv.Key != opKey) continue;
                foreach (NcFeature f in kv.Value.Features)
                {
                    foreach (CorrectedResult r in f.Results)
                    {
                        HoleSpot spot = HoleMapData.Find(r.FeatureId);
                        string id = spot != null ? spot.Id : StripSuffix(r.FeatureId);
                        HoleStatus hs;
                        if (!byId.TryGetValue(id, out hs)) { hs = new HoleStatus { HoleId = id, Spot = spot }; byId[id] = hs; order.Add(hs); }
                        if (!hs.Ops.Contains(kv.Key)) hs.Ops.Add(kv.Key);
                        string why;
                        HoleState st = Classify(r, out why);
                        hs.Items.Add(new ItemStatus
                        {
                            Op = kv.Key, FeatureId = r.FeatureId, Parameter = r.ParameterName,
                            Measured = r.MeasuredValue, Nominal = r.NominalValue, Upper = r.Upper, Lower = r.Lower,
                            Deviation = r.Deviation, CorrectedDeviation = r.CorrectedDeviation, State = st, Why = why
                        });
                    }
                }
            }
            var mapped = new List<HoleStatus>();
            foreach (HoleStatus h in order) { if (h.Spot != null) mapped.Add(h); else if (unmapped != null) unmapped.Add(h); }
            return mapped;
        }

        private static string StripSuffix(string id)
        {
            return System.Text.RegularExpressions.Regex.Replace(id ?? "", @"_\d+$", "");
        }
    }
}
