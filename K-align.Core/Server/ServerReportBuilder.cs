using System;
using System.IO;
using KAlign.Core.Common;
using KAlign.Core.Engine;

namespace KAlign.Core.Server
{
    /// <summary>
    /// 세션(보정 결과)에서 서버로 보낼 한 건을 만든다. 값 계산은 원본 HDIA(WorkView_Send.uploadResultData)를 따른다.
    ///  보정 전송    : ok/ng = 보정 후 예측(전체 - (NG+오류)), before = 보정 전 측정, 바뀐 줄 수 = 저장한 NC 에서 바뀐 줄, final_type 0
    ///  최종 측정 전송: 보정하지 않고 지금 측정 결과만 보낸다. ok/ng = 보정 전 측정 기준, 바뀐 줄 0, NC 는 열어 놓은 것 그대로, final_type 1(보정된 NC) / 2(처음 NC)
    /// </summary>
    public static class ServerReportBuilder
    {
        /// <summary>보낼 수 있으면 null, 없으면 사유를 error 로 돌려준다.</summary>
        public static ServerReport Build(AlignSession s, bool finalMode, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(s.CmmCopyPath) || !File.Exists(s.CmmCopyPath)) { error = "전송할 측정 파일이 없습니다."; return null; }
            if (string.IsNullOrEmpty(s.CoordinatePath) || string.IsNullOrEmpty(s.FeaturePath)) { error = "NC 파일이 열려 있지 않습니다."; return null; }

            NcSerial sn = NcSerial.FromLines(Util.ReadLines(s.FeaturePath, s.FeatureEncoding));
            string equip = sn.Valid ? sn.EquipCd : "";
            if (equip.Length == 0) equip = FromSelection(s);
            if (equip.Length == 0) { error = "장비 코드(공정+호기)를 알 수 없습니다. NC 시리얼 또는 선택한 호기를 확인하세요."; return null; }

            var r = new ServerReport { EquipCd = equip, User = s.UserName ?? "", Pc = s.PcName ?? "" };
            r.Machine = sn.Valid && sn.MachineName.Length > 0 ? sn.MachineName : (s.LineNumber.Length > 0 ? "OP" + s.LineNumber + "-" + s.UnitNumber : "");
            r.MeasureDate = string.IsNullOrEmpty(s.MeasuredTime) ? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") : s.MeasuredTime;

            // 측정 파일 사본: 이름과 첫 줄을 측정 시리얼(G 종류)로 한다. 원본 측정 파일과 작업 사본은 건드리지 않는다.
            string serial = sn.Valid ? sn.CmmSerial : Path.GetFileNameWithoutExtension(s.CmmCopyPath);
            r.SerialNo = serial;
            string dir = Path.Combine(s.WorkDir, "ServerCmm");
            r.MeasureFile = sn.Valid ? NcSerial.WriteCmmCopy(s.CmmCopyPath, dir, serial) : s.CmmCopyPath;

            // 전체 건수: 계산을 한 뒤에는 결과 집계(Total), 아직이면 매핑 집계(MapTotal). 원본 TotalcomputedCount 와 같다.
            int total = s.ComputeStep > 0 && s.Total > 0 ? s.Total : s.MapTotal;
            if (finalMode)
            {
                r.AllCnt = total; r.NgCnt = s.OrgNg; r.OkCnt = total - s.OrgNg;
                r.BeforeNgCnt = s.OrgNg; r.BeforeOkCnt = total - s.OrgNg;
                r.File1Changed = r.File2Changed = 0;
                r.BeforeFile1 = r.AfterFile1 = s.CoordinatePath;
                r.BeforeFile2 = r.AfterFile2 = s.FeaturePath;
                r.FinalType = sn.Valid && !sn.IsInitial ? "1" : "2";
                return r;
            }

            if (string.IsNullOrEmpty(s.LastSavedCoordinatePath) || string.IsNullOrEmpty(s.LastSavedFeaturePath)) { error = "보정한 NC 파일을 저장하지 않았습니다."; return null; }
            int ng = s.Ng + s.Error;
            r.AllCnt = total; r.NgCnt = ng; r.OkCnt = total - ng;
            r.BeforeNgCnt = s.OrgNg; r.BeforeOkCnt = total - s.OrgNg;
            // 바뀐 줄 수: 원본 HDIA 는 NC 시리얼 줄도 바뀐 줄 목록에 넣고, 서버에 보낼 때 그 한 줄을 뺀다(Count - 1, 변경이 없으면 0).
            // K-align 은 시리얼 줄을 목록에 넣지 않으므로 목록 크기가 곧 서버에 보내는 값이다. 같은 NC 에서 두 프로그램의 값이 같다.
            r.File1Changed = s.ModCoordinateIndex.Count; r.File2Changed = s.ModFeatureIndex.Count;
            r.BeforeFile1 = s.CoordinatePath; r.AfterFile1 = s.LastSavedCoordinatePath;
            r.BeforeFile2 = s.FeaturePath; r.AfterFile2 = s.LastSavedFeaturePath;
            r.FinalType = "0";
            return r;
        }

        static string FromSelection(AlignSession s)
        {
            int op, u;
            if (!int.TryParse(s.LineNumber, out op) || !int.TryParse(s.UnitNumber, out u) || u <= 0) return "";
            return op.ToString("D3") + u.ToString("D2");
        }
    }
}
