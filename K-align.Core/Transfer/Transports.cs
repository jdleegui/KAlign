using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace KAlign.Core.Transfer
{
    internal static class TransportUtil
    {
        /// <summary>복사 후 크기와 SHA1 이 원본과 같은지 확인한다.</summary>
        public static string CopyVerified(string src, string dst, string expectedSha1)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            string tmp = dst + ".part";
            File.Copy(src, tmp, true);
            string got = KAlign.Core.Engine.ApplyLog.Sha1(tmp);
            if (got.Length == 0 || got != expectedSha1)
            {
                try { File.Delete(tmp); } catch { }
                return "복사본의 SHA1 이 원본과 다릅니다.";
            }
            if (File.Exists(dst)) File.Delete(dst);
            File.Move(tmp, dst);
            return null;
        }

        public static string Ext(TransferFile f) { return Path.GetExtension(f.Name); }
    }

    /// <summary>
    /// 보관 전송기. 전송한 NC 를 보관 폴더에 "공정\호기\전송일자" 폴더와 "프로그램_호기_생성일시_전송일시" 파일 이름으로 남긴다.
    /// 설비 연결이 없어도 항상 동작하고, 설비 전송(Folder, Focas)의 기준 사본이 된다.
    /// </summary>
    public class ArchiveTransport : ITransport
    {
        readonly TransferConfig _c;
        public ArchiveTransport(TransferConfig c) { _c = c; }
        public string Name { get { return "Archive"; } }

        public List<TransferResult> Send(TransferJob job)
        {
            var list = new List<TransferResult>();
            foreach (var f in job.Files)
            {
                var r = new TransferResult { Target = Name, File = f.Name, Program = f.Program, Bytes = f.Bytes, Sha1 = f.Sha1 };
                var sw = Stopwatch.StartNew();
                try
                {
                    if (!_c.ArchiveEnabled) { r.Skipped = true; r.Message = "보관 꺼짐(ArchiveEnabled=False)"; list.Add(r); continue; }
                    string rel = TransferLabel.ExpandFolder(_c.FolderTemplate, job, f);
                    string dir = Path.Combine(_c.ArchiveRoot, rel);
                    string name = TransferLabel.SafeName(TransferLabel.Expand(_c.FileTemplate, job, f));
                    string dst = TransferLabel.UniquePath(dir, name, TransportUtil.Ext(f));
                    string err = TransportUtil.CopyVerified(f.Path, dst, f.Sha1);
                    r.Ok = err == null; r.Message = err ?? "보관 완료"; r.Destination = dst; r.Attempts = 1;
                }
                catch (Exception ex) { r.Ok = false; r.Message = "보관 실패: " + ex.Message; }
                r.Ms = sw.ElapsedMilliseconds;
                list.Add(r);
            }
            return list;
        }
    }

    /// <summary>
    /// 폴더 전송기. 설비가 읽는 공유 폴더(DNC 서버, 제어기 공유 폴더 등)에 파일을 놓는다. 기본은 꺼짐.
    /// 경로는 [TransferFolder] PathTemplate 으로 호기마다 정한다. 놓은 뒤 다시 읽어 SHA1 을 비교한다.
    /// </summary>
    public class FolderTransport : ITransport
    {
        readonly TransferConfig _c;
        readonly string _backupRoot;
        public FolderTransport(TransferConfig c) { _c = c; _backupRoot = Path.Combine(c.ArchiveRoot, "_replaced"); }
        public string Name { get { return "Folder"; } }

        public List<TransferResult> Send(TransferJob job)
        {
            var list = new List<TransferResult>();
            foreach (var f in job.Files)
            {
                var r = new TransferResult { Target = Name, File = f.Name, Program = f.Program, Bytes = f.Bytes, Sha1 = f.Sha1 };
                if (!_c.FolderEnabled) { r.Skipped = true; r.Message = "폴더 전송 꺼짐"; list.Add(r); continue; }
                if (string.IsNullOrWhiteSpace(_c.FolderPathTemplate)) { r.Message = "[TransferFolder] PathTemplate 이 비어 있습니다."; list.Add(r); continue; }
                string bad;
                if (!TransferLabel.IsValid(_c.FolderPathTemplate, out bad) || !TransferLabel.IsValid(_c.FolderFileTemplate, out bad))
                { r.Message = "경로 템플릿에 알 수 없는 항목이 있습니다: {" + bad + "}"; list.Add(r); continue; }
                var sw = Stopwatch.StartNew();
                for (int a = 1; a <= _c.Retries; a++)
                {
                    r.Attempts = a;
                    try
                    {
                        string dir = TransferLabel.ExpandPath(_c.FolderPathTemplate, job, f);
                        string name = TransferLabel.SafeName(TransferLabel.Expand(_c.FolderFileTemplate, job, f)) + (_c.FolderKeepExt ? TransportUtil.Ext(f) : "");
                        string dst = Path.Combine(dir, name);
                        if (!Directory.Exists(dir)) throw new DirectoryNotFoundException("설비 폴더에 접근할 수 없습니다: " + dir);
                        if (_c.FolderBackupPrevious && File.Exists(dst))
                        {
                            string bdir = Path.Combine(_backupRoot, TransferLabel.SafeName(job.Machine), job.SentAt.ToString("yyyyMMdd"));
                            Directory.CreateDirectory(bdir);
                            File.Copy(dst, TransferLabel.UniquePath(bdir, TransferLabel.SafeName(name) + "_" + job.SentAt.ToString("HHmmss"), ".bak"), false);
                        }
                        string err = TransportUtil.CopyVerified(f.Path, dst, f.Sha1);
                        if (err != null) throw new IOException(err);
                        r.Ok = true; r.Destination = dst; r.Message = "설비 폴더에 놓음";
                        break;
                    }
                    catch (Exception ex)
                    {
                        r.Ok = false; r.Message = ex.Message;
                        if (a < _c.Retries && _c.RetryDelayMs > 0) Thread.Sleep(_c.RetryDelayMs);
                    }
                }
                r.Ms = sw.ElapsedMilliseconds;
                list.Add(r);
            }
            return list;
        }
    }
}
