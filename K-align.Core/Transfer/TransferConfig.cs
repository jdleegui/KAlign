using System;
using System.Collections.Generic;
using System.IO;
using KAlign.Core.Config;

namespace KAlign.Core.Transfer
{
    /// <summary>
    /// Config.ini 의 [Transfer*] 설정을 읽는다.
    /// 설비 쪽 전송(Folder, Focas)은 모두 기본이 꺼짐이다. 켜지 않으면 보관(Archive)까지만 하고 설비에는 아무것도 쓰지 않는다.
    /// </summary>
    public class TransferConfig
    {
        // [Transfer]
        public bool ArchiveEnabled = true;
        public string ArchiveRoot = "";                 // 비우면 공용 데이터 폴더\Transfer
        public string FolderTemplate = TransferLabel.DefaultFolder;
        public string FileTemplate = TransferLabel.DefaultFile;
        public string LogPath = "";                     // 비우면 보관 폴더\transfer_log.jsonl
        public int Retries = 3;
        public int RetryDelayMs = 1500;
        public bool BlockOnMismatch = true;             // 선택한 호기와 NC 시리얼 호기가 다르면 설비로 보내지 않는다

        // [TransferFolder] 네트워크 공유(DNC 서버, 제어기 공유 폴더 등)에 놓기
        public bool FolderEnabled;
        public string FolderPathTemplate = "";          // 예: \\dnc\NC\{op}\{unit}   ({prog} 도 쓸 수 있다)
        public string FolderFileTemplate = "{prog}";    // 설비가 기대하는 이름. 확장자는 원본 확장자를 붙인다(FolderKeepExt)
        public bool FolderKeepExt = true;
        public bool FolderBackupPrevious = true;        // 덮어쓰기 전에 있던 파일을 보관 폴더\_replaced 에 남긴다

        // [TransferFocas] Fanuc FOCAS 이더넷
        public bool FocasEnabled;
        public int FocasPort = 8193;
        public int FocasTimeoutSec = 10;
        public int FocasChunk = 256;
        public bool FocasReplaceExisting;               // 같은 O 번호가 설비에 있으면 지우고 올린다(기본 안 함)
        public string FocasRetryCodes = "-1";           // 이 반환값이면 잠시 뒤 다시 시도(-1 = EW_BUSY). 버퍼 가득 코드는 fwlib32.h 에서 확인해 추가
        public Dictionary<string, string> Machines = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // OP40-03 -> 192.168.0.13[:8193]

        public static TransferConfig From(AppConfig c, string dataDir)
        {
            var t = new TransferConfig();
            t.ArchiveEnabled = c.GetBool("Transfer", "ArchiveEnabled", true);
            t.ArchiveRoot = c.Get("Transfer", "ArchiveRoot", "") ?? "";
            if (string.IsNullOrWhiteSpace(t.ArchiveRoot)) t.ArchiveRoot = Path.Combine(dataDir, "Transfer");
            t.FolderTemplate = Pick(c.Get("Transfer", "FolderTemplate"), TransferLabel.DefaultFolder);
            t.FileTemplate = Pick(c.Get("Transfer", "FileTemplate"), TransferLabel.DefaultFile);
            t.LogPath = c.Get("Transfer", "LogPath", "") ?? "";
            t.Retries = Math.Max(1, (int)c.GetFloat("Transfer", "Retries", 3));
            t.RetryDelayMs = Math.Max(0, (int)c.GetFloat("Transfer", "RetryDelayMs", 1500));
            t.BlockOnMismatch = c.GetBool("Transfer", "BlockOnMismatch", true);

            t.FolderEnabled = c.GetBool("TransferFolder", "Enabled", false);
            t.FolderPathTemplate = c.Get("TransferFolder", "PathTemplate", "") ?? "";
            t.FolderFileTemplate = Pick(c.Get("TransferFolder", "FileTemplate"), "{prog}");
            t.FolderKeepExt = c.GetBool("TransferFolder", "KeepExtension", true);
            t.FolderBackupPrevious = c.GetBool("TransferFolder", "BackupPrevious", true);

            t.FocasEnabled = c.GetBool("TransferFocas", "Enabled", false);
            t.FocasPort = (int)c.GetFloat("TransferFocas", "Port", 8193);
            t.FocasTimeoutSec = Math.Max(1, (int)c.GetFloat("TransferFocas", "TimeoutSec", 10));
            t.FocasChunk = Math.Max(16, Math.Min(1024, (int)c.GetFloat("TransferFocas", "ChunkBytes", 256)));
            t.FocasReplaceExisting = c.GetBool("TransferFocas", "ReplaceExisting", false);
            t.FocasRetryCodes = Pick(c.Get("TransferFocas", "RetryCodes"), "-1");
            Dictionary<string, string> m;
            if (c.Sections.TryGetValue("TransferMachines", out m))
                foreach (var kv in m) if (!string.IsNullOrWhiteSpace(kv.Value)) t.Machines[NormalizeMachine(kv.Key)] = kv.Value.Trim();
            return t;
        }

        static string Pick(string v, string def) { return string.IsNullOrWhiteSpace(v) ? def : v.Trim(); }

        /// <summary>OP40-3, op40-03 → OP40-03</summary>
        public static string NormalizeMachine(string s)
        {
            s = (s ?? "").Trim().ToUpperInvariant();
            var m = System.Text.RegularExpressions.Regex.Match(s, @"^OP(\d+)-(\d+)$");
            return m.Success ? "OP" + int.Parse(m.Groups[1].Value).ToString("D2") + "-" + int.Parse(m.Groups[2].Value).ToString("D2") : s;
        }

        /// <summary>호기의 제어기 주소. 못 찾으면 null. "host" 또는 "host:port" 형식.</summary>
        public bool TryGetMachineAddress(string machine, out string host, out int port)
        {
            host = null; port = FocasPort;
            string v;
            if (!Machines.TryGetValue(NormalizeMachine(machine), out v)) return false;
            int i = v.LastIndexOf(':');
            int p;
            if (i > 0 && int.TryParse(v.Substring(i + 1), out p) && v.IndexOf(':') == i) { host = v.Substring(0, i).Trim(); port = p; }
            else host = v;
            return host.Length > 0;
        }

        public string LogFile { get { return string.IsNullOrWhiteSpace(LogPath) ? Path.Combine(ArchiveRoot, "transfer_log.jsonl") : LogPath; } }
    }
}
