using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KAlign.Core.Transfer
{
    /// <summary>
    /// 전송 진행기. 보관(Archive)을 먼저 하고, 켜져 있으면 설비 쪽(Folder, Focas)으로 보낸다. 결과는 transfer_log.jsonl 에 남긴다.
    /// 보관은 설비 전송의 기준 사본이다. 보관이 실패하면 설비로 보내지 않는다.
    /// 호기 불일치(선택한 호기와 NC 시리얼의 호기가 다름)는 보관만 하고 설비로는 보내지 않는다(BlockOnMismatch).
    /// </summary>
    public class TransferService
    {
        readonly TransferConfig _c;
        readonly List<ITransport> _machineSide;
        readonly ITransport _archive;

        public TransferService(TransferConfig c, ITransport archive = null, IEnumerable<ITransport> machineSide = null)
        {
            _c = c;
            _archive = archive ?? new ArchiveTransport(c);
            _machineSide = machineSide != null ? new List<ITransport>(machineSide) : new List<ITransport> { new FolderTransport(c), new FocasTransport(c) };
        }

        public TransferConfig Config { get { return _c; } }

        public TransferReport Run(TransferJob job)
        {
            var rep = new TransferReport { Job = job };
            if (job.Files.Count == 0)
            {
                rep.Results.Add(new TransferResult { Target = "Archive", Message = "전송할 NC 파일이 없습니다." });
                return rep;
            }
            rep.Results.AddRange(_archive.Send(job));
            bool archived = false;
            foreach (var r in rep.Results) if (r.Ok) archived = true;
            bool archiveFailed = false;
            foreach (var r in rep.Results) if (!r.Ok && !r.Skipped) archiveFailed = true;

            foreach (var t in _machineSide)
            {
                List<TransferResult> res;
                if (archiveFailed || (job.MachineMismatch && _c.BlockOnMismatch) || job.Machine.Length == 0)
                {
                    res = new List<TransferResult>();
                    string why = archiveFailed ? "보관이 실패해 설비로 보내지 않음"
                               : job.Machine.Length == 0 ? "호기를 알 수 없어 설비로 보내지 않음"
                               : "선택한 호기와 NC 시리얼의 호기(" + job.Machine + ")가 달라 설비로 보내지 않음";
                    foreach (var f in job.Files) res.Add(new TransferResult { Target = t.Name, File = f.Name, Program = f.Program, Skipped = true, Message = why });
                    // 켜져 있는 설비 전송이 막혔으면 실패로 본다(조용히 넘기지 않는다)
                    if (IsEnabled(t)) foreach (var r in res) r.Skipped = false;
                }
                else res = t.Send(job);
                rep.Results.AddRange(res);
            }
            if (!archived && !archiveFailed) { }   // 보관이 꺼진 경우: 보고서 Ok 는 false 이고 메시지에 사유가 있다
            WriteLog(rep);
            return rep;
        }

        bool IsEnabled(ITransport t)
        {
            return (t.Name == "Folder" && _c.FolderEnabled) || (t.Name == "Focas" && _c.FocasEnabled);
        }

        // ------------------------------------------------------------ 이력 파일 (줄마다 JSON)
        public void WriteLog(TransferReport rep)
        {
            try
            {
                string path = _c.LogFile;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read))
                using (var w = new StreamWriter(fs, new UTF8Encoding(false)))
                    foreach (var r in rep.Results) w.WriteLine(ToJson(rep.Job, r));
            }
            catch { }   // 이력을 못 써도 전송 결과는 그대로 돌려준다
        }

        public static string ToJson(TransferJob j, TransferResult r)
        {
            var kv = new List<string>();
            Action<string, string> s = (k, v) => kv.Add("\"" + k + "\":\"" + KAlign.Core.Engine.ApplyLog.Esc(v) + "\"");
            s("sent_at", j.SentAt.ToString("yyyy-MM-dd HH:mm:ss"));
            s("op", j.Op); s("machine", j.Machine); s("line", j.LineName);
            s("target", r.Target); s("file", r.File); s("program", r.Program);
            kv.Add("\"ok\":" + (r.Ok ? "true" : "false")); kv.Add("\"skipped\":" + (r.Skipped ? "true" : "false"));
            s("message", r.Message); s("destination", r.Destination); s("sha1", r.Sha1);
            kv.Add("\"bytes\":" + r.Bytes); kv.Add("\"attempts\":" + r.Attempts); kv.Add("\"ms\":" + r.Ms);
            s("user", j.User); s("pc", j.Pc);
            return "{" + string.Join(",", kv.ToArray()) + "}";
        }

        /// <summary>화면 표시용 한 줄 요약</summary>
        public static string Describe(TransferResult r)
        {
            string head = r.Target == "Archive" ? "보관" : r.Target == "Folder" ? "설비 폴더" : r.Target == "Focas" ? "FOCAS" : r.Target;
            string st = r.Skipped ? "건너뜀" : r.Ok ? "성공" : "실패";
            return head + " " + st + " : " + (r.File.Length > 0 ? r.File + " - " : "") + r.Message + (r.Destination.Length > 0 && r.Ok ? " → " + r.Destination : "");
        }
    }
}
