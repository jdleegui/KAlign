using System;
using System.IO;
using System.Text.RegularExpressions;
using KAlign.Core.Engine;

namespace KAlign.Core.Transfer
{
    /// <summary>보정 후 저장된 NC(세션)에서 전송 작업을 만든다.</summary>
    public static class TransferJobBuilder
    {
        static readonly Regex ProgRx = new Regex(@"^\s*;?\s*\(?\s*(O\d{3,5})\b", RegexOptions.IgnoreCase);
        static readonly Regex NameProgRx = new Regex(@"(O\d{3,5})", RegexOptions.IgnoreCase);

        public static TransferJob From(AlignSession s)
        {
            var j = new TransferJob
            {
                SentAt = DateTime.Now, LineName = s.LineName ?? "", IsFanuc = s.IsFanuc, User = s.UserName ?? "", Pc = s.PcName ?? ""
            };
            int u;
            string unit = s.UnitNumber ?? "";
            j.Unit = int.TryParse(unit, out u) ? u.ToString("D2") : unit;
            j.Op = (s.LineNumber ?? "").Length > 0 ? "OP" + s.LineNumber : "OP";
            string selected = (s.LineNumber ?? "").Length > 0 && j.Unit.Length > 0 ? j.Op + "-" + j.Unit : "";

            var c = Describe(s.LastSavedCoordinatePath, "COORD");
            var f = Describe(s.LastSavedFeaturePath, "FEAT");
            if (c != null) j.Files.Add(c);
            if (f != null) j.Files.Add(f);

            string snMachine = ApplyLog.MachineFromSn(c != null ? c.Sn : "");
            if (snMachine.Length == 0) snMachine = ApplyLog.MachineFromSn(f != null ? f.Sn : "");
            // NC 시리얼의 호기가 그 NC 가 만들어진 호기다. 없으면 화면에서 고른 호기.
            j.Machine = snMachine.Length > 0 ? snMachine : selected;
            j.MachineMismatch = snMachine.Length > 0 && selected.Length > 0 && snMachine != selected;
            if (j.Machine.Length > 0 && j.Op == "OP") j.Op = j.Machine.Substring(0, j.Machine.IndexOf('-') > 0 ? j.Machine.IndexOf('-') : j.Machine.Length);
            return j;
        }

        public static TransferFile Describe(string path, string kind)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            var fi = new FileInfo(path);
            var f = new TransferFile { Path = path, Name = fi.Name, Kind = kind, Bytes = fi.Length, CreatedAt = fi.LastWriteTime, Sha1 = ApplyLog.Sha1(path) };
            string[] head = new string[0];
            try
            {
                var lines = File.ReadAllLines(path, KAlign.Core.Common.Util.DetectEncoding(path));
                head = lines;
            }
            catch { }
            f.Sn = ApplyLog.FindSn(head);
            for (int i = 0; i < Math.Min(head.Length, 12); i++)
            {
                Match m = ProgRx.Match(head[i] ?? "");
                if (m.Success) { f.Program = m.Groups[1].Value.ToUpperInvariant(); break; }
            }
            if (f.Program.Length == 0)
            {
                Match m = NameProgRx.Match(fi.Name);
                if (m.Success) f.Program = m.Groups[1].Value.ToUpperInvariant();
                else
                {
                    string b = Path.GetFileNameWithoutExtension(fi.Name);
                    int dot = b.IndexOf('.');
                    f.Program = dot > 0 ? b.Substring(0, dot) : b;
                }
            }
            return f;
        }
    }
}
