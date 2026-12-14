using System.Collections.Generic;
using System.IO;
using System.Text;
using KAlign.Core.Cmm;
using KAlign.Core.Common;
using KAlign.Core.Model;

namespace KAlign.Core.Engine
{
    public partial class AlignSession
    {
        public class MatchRow
        {
            public string Op, Feature, Status; // Status: "매핑 n" / "이름 불일치" / "공구 불일치" / "직경 불일치"
        }

        /// <summary>정확 일치가 없을 때 공백·대소문자를 무시한 이름 일치를 보조로 쓸지. 기본은 Config.ini [Option] NormalizedNameMatch(없으면 false).
        /// 실험용 환경변수 KALIGN_NORM=1 이면 켠다.</summary>
        public bool UseNormalizedNames
        {
            get
            {
                if (System.Environment.GetEnvironmentVariable("KALIGN_NORM") == "1") return true;
                return Config.GetBool("Option", "NormalizedNameMatch", false);
            }
        }

        /// <summary>
        /// 측정 항목의 툴 번호 목록(T18_T19)과 비교할 때 쓰는 공정의 툴 키. 보조 규칙이 켜져 있을 때만 "T18_MILLING" → "T18" 처럼
        /// 앞의 T+숫자만 쓴다(OP50 7013 의 PH1118 은 MSG 가 "T18_MILLING, D88 …" 로 시작해 툴 번호가 맞지 않았다). 꺼져 있으면 원문 그대로.
        /// </summary>
        private string ToolKey(string cuttingNo)
        {
            // 원본 HDIA(Build 26)는 공정 첫 토큰을 그대로 쓴다. OP50 05002 의 "T18_MILLING" 은 측정 라벨 "T18_T19" 에 포함되지 않아 매핑되지 않는다.
            // 3자 비교에서 원본과 같은 결과를 내려고 보조 정규화(T18_MILLING → T18)는 쓰지 않는다. 호기마다 NC 표기가 다른 경우는 NC 쪽을 "T18 MILLING" 으로 맞춘다.
            return cuttingNo;
        }

        /// <summary>
        /// 매칭 제외 형상. Config 의 [MatchingExclude_0xx](원본 HDIA 형식, 예 [MatchingExclude_050])나 [MatchingExclude_50] 에
        /// "PH1309_CUT MARKING FACE = True" 처럼 "공정블록_형상이름 = True" 줄이 있으면 그 형상은 측정과 연결하지 않는다
        /// (마킹·가공 안 하는 형상 등 보정에서 빼기로 정한 것). 이 호기 NC 에 없는 이름은 조용히 무시한다.
        /// </summary>
        private bool IsMatchingExcluded(string opName, string featureId)
        {
            string ln = LineNumber ?? "";
            foreach (string sec in new[] { "MatchingExclude_0" + ln, "MatchingExclude_" + ln })
            {
                Dictionary<string, string> d;
                if (!Config.Sections.TryGetValue(sec, out d)) continue;
                string v;
                if (d.TryGetValue(opName + "_" + featureId, out v) && string.Equals(v.Trim(), "True", System.StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>NC 형상 ↔ 측정 형상 매핑 (MappingNCDataWithCMMData, 설계서 6.2절)</summary>
        public List<MatchRow> MapFeatures()
        {
            var rows = new List<MatchRow>();
            var sb = new StringBuilder();
            MapTotal = OrgNg = 0;
            Log("===NC 코드의 데이터와 측정 데이터와 맵핑을 시작합니다.===");
            foreach (KeyValuePair<string, OperationGroup> kv in Ops.Pairs)
            {
                OperationGroup g = kv.Value;
                sb.Append("[" + kv.Key + "]\n");
                foreach (NcFeature f in g.Features)
                {
                    f.RefCmm.Clear();
                    sb.Append("\t[" + f.Id + "]\n");
                    // 원본 HDIA(Build 26)의 [MatchingExclude_0xx] 는 "측정 데이터를 찾지 못했을 때 경고 로그를 남기지 않는" 설정이다.
                    // 측정 데이터가 있으면 제외 설정과 관계없이 그대로 매핑한다(원본 clsNCData.MappingNCDataWithCMMData).
                    // 예전 K-align 은 매핑 자체를 막아 원본과 달랐다(PH1118 CUT IN FACE N0, PH1209 등).
                    bool excluded = IsMatchingExcluded(kv.Key, f.Id);
                    List<CmmFeature> cands = CmmReader.Find(Cmm, f.Id);
                    if (cands.Count == 0 && UseNormalizedNames) cands = CmmReader.FindNormalized(Cmm, f.Id);
                    if (cands.Count == 0 && UseNormalizedNames) cands = CmmReader.FindGroup(Cmm, f.Id);
                    if (cands.Count == 0)
                    {
                        if (!excluded) Log("[" + kv.Key + "] 공정의 [" + f.Id + "] 형상과 형상 이름이 일치하는 측정 데이터를 찾을 수 없습니다.");
                        sb.Append("\t\t[형상 이름이 일치하는 측정 데이터를 찾을 수 없습니다.]\n");
                        rows.Add(new MatchRow { Op = kv.Key, Feature = f.Id, Status = excluded ? "제외 설정" : "이름 불일치" });
                        continue;
                    }
                    var byTool = new List<CmmFeature>();
                    foreach (CmmFeature c in cands)
                        if (!string.IsNullOrEmpty(c.ToolNumbers) && c.ToolNumbers.Contains(ToolKey(g.CuttingNo))) byTool.Add(c);
                    if (byTool.Count == 0)
                    {
                        Log("[" + kv.Key + "] 공정의 [" + f.Id + "] 형상과 툴 번호(" + g.CuttingNo + ")가 일치하는 측정 데이터를 찾을 수 없습니다.");
                        sb.Append("\t\t[툴 번호(" + g.CuttingNo + ")가 일치하는 측정 데이터를 찾을 수 없습니다.]\n");
                        rows.Add(new MatchRow { Op = kv.Key, Feature = f.Id, Status = "공구 불일치" });
                        continue;
                    }
                    foreach (CmmFeature c in byTool)
                    {
                        if (c.Type == FeatureType.Hole)
                        {
                            if (Util.EqualDiameter(g.Diameter, c.GetDiameter())) f.RefCmm.Add(c);
                            else sb.Append("\t\t[공정 직경(" + g.Diameter + ") 과 측정 데이터 직경(" + c.GetDiameter() + ")이 불일치(제외)]\n");
                        }
                        else f.RefCmm.Add(c);
                    }
                    if (f.RefCmm.Count == 0)
                    {
                        Log("[" + kv.Key + "] 공정의 [" + f.Id + "] 형상과 직경이 일치하는 측정 데이터를 찾을 수 없습니다.");
                        sb.Append("\t\t[직경이 일치하는 측정 데이터를 찾을 수 없습니다.]\n");
                        rows.Add(new MatchRow { Op = kv.Key, Feature = f.Id, Status = "직경 불일치" });
                    }
                    else
                    {
                        rows.Add(new MatchRow { Op = kv.Key, Feature = f.Id, Status = "매핑 " + f.RefCmm.Count });
                        CountBeforeCorrection(f);
                    }
                }
            }
            ApplyEquivalentOperationList(rows);
            Log("===NC 코드의 데이터와 측정 데이터와 맵핑을 종료합니다.===");
            MatchingReport = sb.ToString();
            return rows;
        }

        /// <summary>원본 MappingNCDataWithCMMData 의 집계: 매핑된 측정 형상마다 전체 +1, X/Y/Z 측정의 결과 값이 0 이 아니면 보정 전 불량 +1. 동등 공구 복사 전에 센다.</summary>
        private void CountBeforeCorrection(NcFeature f)
        {
            foreach (CmmFeature c in f.RefCmm)
            {
                MapTotal++;
                foreach (Measurement m in c.Measurements)
                {
                    string n = (m.ParameterName ?? "").ToUpperInvariant();
                    if (n != "X" && n != "Y" && n != "Z") continue;
                    float v;
                    if (float.TryParse(m.Result, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) && v != 0f) OrgNg++;
                }
            }
        }

        // ------------------------------------------------------------------ 동등 공구 목록 (원본 HDIA Build 26: [EquivalentOperationList_0xx])
        /// <summary>
        /// Config 의 [EquivalentOperationList_050](또는 _50) 항목 "Item1 = T52,T63" 은 "T52 와 T63 은 같은 홀을 가공하는 동등한 공구"라는 뜻이다.
        /// 측정 데이터와 연결된 형상이 있는 첫 공구(여기서는 T52)의 형상별 측정 연결을 목록의 다른 공구(T63)의 같은 이름 형상에 그대로 복사한다
        /// (측정 프로그램이 홀마다 한 공구 이름으로만 측정 라벨을 붙여서 다른 공구의 형상이 측정과 연결되지 않는 경우를 메운다).
        /// 원본(clsNCData.ApplyEquivalentOperationList)과 같은 순서·같은 규칙: 목록 순서대로 첫 공구 그룹을 원천으로 쓰고,
        /// 대상은 같은 공구 번호의 첫 그룹 하나만 쓴다. 형상 이름은 대소문자를 가리지 않고 비교한다.
        /// </summary>
        private void ApplyEquivalentOperationList(List<MatchRow> rows)
        {
            foreach (List<string> tools in EquivalentOperationLists())
            {
                OperationGroup src = FindEquivalentSource(tools);
                if (src == null) continue;
                foreach (string t in tools)
                {
                    if (string.Equals(t, src.CuttingNo, System.StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (KeyValuePair<string, OperationGroup> kv in Ops.Pairs)
                    {
                        if (!string.Equals(t, kv.Value.CuttingNo, System.StringComparison.OrdinalIgnoreCase)) continue;
                        foreach (NcFeature sf in src.Features)
                            foreach (NcFeature tf in kv.Value.Features)
                                if (string.Equals(tf.Id, sf.Id, System.StringComparison.OrdinalIgnoreCase))
                                {
                                    tf.RefCmm = new List<CmmFeature>(sf.RefCmm);
                                    foreach (MatchRow r in rows)
                                        if (r.Op == kv.Key && r.Feature == tf.Id) r.Status = tf.RefCmm.Count > 0 ? "동등 공구 " + src.CuttingNo + " 에서 매핑 " + tf.RefCmm.Count : r.Status;
                                    break;
                                }
                        break;   // 같은 공구 번호의 첫 그룹 하나만(원본 동작)
                    }
                }
            }
        }

        private OperationGroup FindEquivalentSource(List<string> tools)
        {
            foreach (string name in tools)
                foreach (OperationGroup g in Ops.Values)
                {
                    if (!string.Equals(g.CuttingNo, name, System.StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (NcFeature f in g.Features) if (f.RefCmm.Count > 0) return g;
                }
            return null;
        }

        /// <summary>Config 의 동등 공구 목록: 항목 이름 순서가 아니라 파일에 적힌 순서. [EquivalentOperationList_0xx] 와 [EquivalentOperationList_xx] 를 모두 읽는다.</summary>
        private List<List<string>> EquivalentOperationLists()
        {
            var res = new List<List<string>>();
            string ln = LineNumber ?? "";
            foreach (string sec in new[] { "EquivalentOperationList_0" + ln, "EquivalentOperationList_" + ln })
            {
                Dictionary<string, string> d;
                if (!Config.Sections.TryGetValue(sec, out d)) continue;
                foreach (KeyValuePair<string, string> kv in d)
                {
                    var list = new List<string>();
                    foreach (string t in kv.Value.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries)) list.Add(t.Trim());
                    if (list.Count > 0) res.Add(list);
                }
                break;
            }
            return res;
        }
    }
}
