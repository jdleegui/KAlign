using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.Tests
{
    /// <summary>
    /// --map 호기폴더 Config HoleChart [각도블록] : 각도 그룹마다 속한 공정, 형상, 그 형상에 매핑된 측정 항목과 축별 측정 수를 보여 준다.
    /// 각도 보정값이 어떤 측정값에서 나오는지(어느 축에 몇 개가 모이는지) 확인하는 읽기 전용 진단 도구.
    /// </summary>
    internal static class MapProbe
    {
        public static int Run(string partDir, string cfgPath, string holePath, string only)
        {
            string before = Path.Combine(partDir, "보정전");
            string op = VerifyOp40.OpOf(partDir);
            var s = new AlignSession(AppConfig.Load(cfgPath), Path.Combine(Path.GetTempPath(), "K-align-map-" + Guid.NewGuid().ToString("N"))) { LineNumber = op, LineName = op + "A", UnitNumber = "1" };
            s.LoadCmm(Directory.GetFiles(before, "HTH*.txt").First());
            s.LoadTranslation(VerifyFiles.Find(before, "7513", false), VerifyFiles.Find(before, "7013", false), holePath);
            string err = s.ApplyAxisConfig();
            if (err != null) { Console.WriteLine("축 설정 오류: " + err); return 1; }
            s.MapFeatures();
            foreach (var kv in s.Angles.Pairs)
            {
                AngleGroup ag = kv.Value;
                if (only != null && ag.BlockName != only && kv.Key != only) continue;
                Console.WriteLine("=== 각도 " + kv.Key + "  블록 " + ag.BlockName + "  공정 " + ag.Ops.Count + "개");
                var cnt = new int[3]; var cntAll = new int[3];
                foreach (OperationItem it in ag.Ops)
                {
                    OperationGroup g = s.Ops[it.OpName];
                    string feats = "";
                    int nm = 0;
                    foreach (NcFeature f in g.Features)
                    {
                        feats += f.Id + "(" + f.RefCmm.Count + ") ";
                        foreach (CmmFeature c in f.RefCmm)
                            foreach (Measurement m in c.Measurements)
                            {
                                int a = m.ParameterName == "X" ? 0 : m.ParameterName == "Y" ? 1 : m.ParameterName == "Z" ? 2 : -1;
                                if (a >= 0) { cntAll[a]++; if (it.CalcInAngle) cnt[a]++; nm++; }
                            }
                    }
                    Console.WriteLine("   " + it.OpName + " 각도계산=" + it.CalcInAngle + " 형상: " + (feats.Length == 0 ? "(없음)" : feats) + " 측정값 " + nm);
                }
                Console.WriteLine("   → 각도 계산에 쓰이는 측정값 X/Y/Z = " + cnt[0] + "/" + cnt[1] + "/" + cnt[2] + "  (전체 " + cntAll[0] + "/" + cntAll[1] + "/" + cntAll[2] + ")");
            }
            if (Environment.GetEnvironmentVariable("KALIGN_MAPREPORT") == "1") Console.WriteLine(s.MatchingReport);
            return 0;
        }
    }
}
