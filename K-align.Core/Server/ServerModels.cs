using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using KAlign.Core.Config;

namespace KAlign.Core.Server
{
    /// <summary>
    /// 상위 모니터링 서버 설정. Config.ini [ResultFile] 섹션을 쓴다(원본 HDIA 와 같은 섹션·키 이름).
    /// 서버 이관으로 IP 가 바뀌면 Address 만 고치면 된다.
    /// </summary>
    public class ServerConfig
    {
        public bool Enabled;                    // 기본 꺼짐: 켜지 않으면 서버로 아무것도 보내지 않는다
        public string Address = "";             // 예: http://10.166.134.78/api/TDApi/SendData
        public int TimeoutSec = 30;
        public int RetryMinutes = 5;            // 못 보낸 것을 다시 보내는 간격
        public int MaxAttempts = 50;            // 이 횟수 넘게 실패하면 더 이상 자동으로 보내지 않고 .failed 로 남긴다
        public long MaxFileBytes = 104857600;   // 원본과 같은 파일당 100MB 제한
        public string OutboxDir = "";           // 못 보낸 것을 모아 두는 폴더
        public string LogPath = "";

        public static ServerConfig From(AppConfig c, string dataDir)
        {
            var s = new ServerConfig();
            s.Enabled = c.GetBool("ResultFile", "Enabled", false);
            s.Address = (c.Get("ResultFile", "Address", "") ?? "").Trim();
            s.TimeoutSec = Math.Max(3, (int)c.GetFloat("ResultFile", "TimeoutSec", 30));
            s.RetryMinutes = Math.Max(1, (int)c.GetFloat("ResultFile", "RetryMinutes", 5));
            s.MaxAttempts = Math.Max(1, (int)c.GetFloat("ResultFile", "MaxAttempts", 50));
            string ob = (c.Get("ResultFile", "OutboxPath", "") ?? "").Trim();
            s.OutboxDir = ob.Length > 0 ? ob : Path.Combine(dataDir, "ServerOutbox");
            string lg = (c.Get("ResultFile", "LogPath", "") ?? "").Trim();
            s.LogPath = lg.Length > 0 ? lg : Path.Combine(dataDir, "server_log.jsonl");
            return s;
        }

        /// <summary>주소가 http/https 절대 주소인가</summary>
        public bool AddressValid
        {
            get
            {
                Uri u;
                return Uri.TryCreate(Address, UriKind.Absolute, out u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);
            }
        }

        public string HostAndPort
        {
            get { Uri u; return Uri.TryCreate(Address, UriKind.Absolute, out u) ? u.Host + ":" + u.Port : ""; }
        }
    }

    /// <summary>
    /// 서버로 보내는 한 건. 필드 이름과 값은 원본 HDIA(WorkView_Send.uploadResultData)와 같다.
    /// </summary>
    public class ServerReport
    {
        public string EquipCd = "";             // equip_cd   공정 3자리 + 호기 2자리 (04003)
        public int AllCnt, OkCnt, NgCnt;        // all_cnt, ok_cnt, ng_cnt        (보정 후 예측 기준)
        public int BeforeOkCnt, BeforeNgCnt;    // before_ok_cnt, before_ng_cnt   (보정 전 측정 기준)
        public string MeasureDate = "";         // measure_date  yyyy-MM-dd HH:mm:ss
        public int File1Changed, File2Changed;  // file_1_changed(좌표계), file_2_changed(개별) 바뀐 줄 수
        public string SerialNo = "";            // serial_no  측정 파일 시리얼
        public string FinalType = "0";          // final_type 0 보정 전송, 1 최종 결과(보정된 NC), 2 최종 결과(처음 NC)
        public string MeasureFile = "", BeforeFile1 = "", AfterFile1 = "", BeforeFile2 = "", AfterFile2 = "";

        // 화면·이력용(서버로는 보내지 않는다)
        public string Machine = "";
        public string User = "", Pc = "";

        public static readonly string[] FileFields = { "measure_file", "before_file_1", "after_file_1", "before_file_2", "after_file_2" };

        public List<KeyValuePair<string, string>> TextFields()
        {
            var l = new List<KeyValuePair<string, string>>();
            Action<string, string> a = (k, v) => l.Add(new KeyValuePair<string, string>(k, v ?? ""));
            a("equip_cd", EquipCd);
            a("all_cnt", AllCnt.ToString(CultureInfo.InvariantCulture));
            a("ok_cnt", OkCnt.ToString(CultureInfo.InvariantCulture));
            a("ng_cnt", NgCnt.ToString(CultureInfo.InvariantCulture));
            a("before_ok_cnt", BeforeOkCnt.ToString(CultureInfo.InvariantCulture));
            a("before_ng_cnt", BeforeNgCnt.ToString(CultureInfo.InvariantCulture));
            a("measure_date", MeasureDate);
            a("file_1_changed", File1Changed.ToString(CultureInfo.InvariantCulture));
            a("file_2_changed", File2Changed.ToString(CultureInfo.InvariantCulture));
            a("serial_no", SerialNo);
            a("final_type", FinalType);
            return l;
        }

        public string[] FilePaths() { return new[] { MeasureFile, BeforeFile1, AfterFile1, BeforeFile2, AfterFile2 }; }
    }

    public class ServerResult
    {
        public bool Ok;
        public bool Retryable = true;       // 다시 보내 볼 만한 실패인가(네트워크·서버 오류). 파일 없음 등은 false
        public int Status;                  // HTTP 상태 코드, 연결 실패면 0
        public string Body = "";
        public string Message = "";
    }

    public enum ServerState { Disabled, Sent, Queued, Failed }

    public class ServerOutcome
    {
        public ServerState State;
        public string Message = "";
        public string QueuedAs = "";
        public ServerResult Result;
    }
}
