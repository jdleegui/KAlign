using System;
using System.Collections.Generic;

namespace KAlign.Core.Transfer
{
    /// <summary>전송할 NC 파일 한 개(보정 후 저장된 O7513 또는 O7013)</summary>
    public class TransferFile
    {
        public string Path = "";        // 저장된 파일 전체 경로
        public string Name = "";        // 파일 이름(설비에 놓일 이름)
        public string Program = "";     // 프로그램 번호 O7513 / O7013 (못 찾으면 파일 이름 앞부분)
        public string Kind = "";        // COORD(좌표계) / FEAT(개별)
        public string Sn = "";          // NC 시리얼 (SN=...)
        public string Sha1 = "";
        public long Bytes;
        public DateTime CreatedAt;      // 생성일시: K-align 이 이 파일을 쓴 시각(파일 수정 시각)
    }

    /// <summary>한 번의 전송 작업. 어느 공정의 어느 호기에 어떤 파일을 언제 보내는가.</summary>
    public class TransferJob
    {
        public string Op = "";          // OP40
        public string LineName = "";    // 40A
        public string Machine = "";     // OP40-03
        public string Unit = "";        // 03
        public bool IsFanuc = true;     // false 면 Siemens(.SPF)
        public DateTime SentAt;         // 전송일시
        public bool MachineMismatch;    // 화면에서 고른 호기와 NC 시리얼의 호기가 다름 → 설비로는 보내지 않는다
        public string User = "", Pc = "";
        public List<TransferFile> Files = new List<TransferFile>();
    }

    /// <summary>전송기 하나가 파일 하나를 처리한 결과</summary>
    public class TransferResult
    {
        public string Target = "";      // Archive / Folder / Focas
        public string File = "";        // 파일 이름
        public string Program = "";
        public bool Ok;
        public bool Skipped;            // 설정이 없거나 대상이 아니라 건너뜀(실패 아님)
        public string Message = "";
        public string Destination = ""; // 놓인 위치(폴더 경로, 또는 FOCAS 주소)
        public int Attempts;
        public long Ms;
        public string Sha1 = "";
        public long Bytes;
    }

    public interface ITransport
    {
        string Name { get; }
        List<TransferResult> Send(TransferJob job);
    }

    /// <summary>한 번의 전송 전체 결과</summary>
    public class TransferReport
    {
        public TransferJob Job;
        public List<TransferResult> Results = new List<TransferResult>();

        /// <summary>건너뛴 것을 뺀 모든 결과가 성공이고, 보관(Archive)이 한 건 이상 성공했는가</summary>
        public bool Ok
        {
            get
            {
                bool archive = false;
                foreach (var r in Results)
                {
                    if (r.Skipped) continue;
                    if (!r.Ok) return false;
                    if (r.Target == "Archive") archive = true;
                }
                return archive;
            }
        }

        /// <summary>설비(Folder/Focas)에 실제로 올라간 파일이 있는가</summary>
        public bool ReachedMachine
        {
            get
            {
                foreach (var r in Results)
                    if (r.Ok && !r.Skipped && r.Target != "Archive") return true;
                return false;
            }
        }
    }
}
