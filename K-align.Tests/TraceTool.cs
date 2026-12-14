using System;
using System.Collections.Generic;
using System.Linq;
using KAlign.Core.Engine;

namespace KAlign.Tests
{
    /// <summary>--trace 서버주소 시리얼 [기록파일...] : 실제 파트트래킹 서버를 읽기 전용으로 조회해 부품 NC 조회 결과를 출력한다.</summary>
    internal static class TraceTool
    {
        public static int Run(string baseUrl, string serial, string[] logs)
        {
            string err; bool viaFsn;
            List<PassEvent> passes = PartTrace.FetchHistoryAny(baseUrl, serial, 15000, out err, out viaFsn);
            if (err != null) { Console.WriteLine("서버 조회 실패: " + err); return 2; }
            Console.WriteLine("통과 " + passes.Count + "건" + (viaFsn ? " (완성 시리얼로 조회)" : ""));
            var applies = PartTrace.Merge(logs.Select(PartTrace.ReadApplyLog));
            Console.WriteLine("NC 기록 " + applies.Count + "건");
            foreach (TraceRow r in PartTrace.Match(passes, applies))
            {
                if (r.Pass == null) { Console.WriteLine("가공 호기 통과 이력 없음"); continue; }
                Console.WriteLine(r.Pass.At.ToString("yyyy-MM-dd HH:mm:ss") + "  " + r.Pass.Machine + "  " + r.Kind +
                    (r.Nc != null ? "  O7513=" + r.Nc.CoordAfterSn + "  O7013=" + r.Nc.FeatureAfterSn + "  반영 " + r.Nc.At.ToString("yyyy-MM-dd HH:mm:ss") : "") +
                    (r.Warning.Length > 0 ? "  [" + r.Warning + "]" : ""));
            }
            return 0;
        }
    }
}
