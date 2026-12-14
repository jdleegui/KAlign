using System;
using System.IO;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>출력창 로거 (ui_spec 2.26). 출력창 외에 %ProgramData%\K-align\Logs 에도 한 줄씩 추가한다.</summary>
    internal static class OutputLog
    {
        public static event Action<string> OnLog;

        public static void Write(string msg)
        {
            Action<string> h = OnLog;
            if (h != null) h(msg);
            AppendLogToFile(msg, "K-align", true);
        }

        public static void AttachTextBox(TextBox tb)
        {
            OnLog += delegate(string msg)
            {
                string line = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + msg + Environment.NewLine;
                if (tb.IsDisposed) return;
                if (tb.InvokeRequired) tb.Invoke(new Action(() => tb.AppendText(line)));
                else tb.AppendText(line);
            };
        }

        public static void AppendLogToFile(string msg, string fileName, bool useDate)
        {
            try
            {
                Directory.CreateDirectory(AppEnv.LogDir);
                string name = fileName + (useDate ? "_" + DateTime.Now.ToString("yyyyMMdd") : "") + ".log";
                File.AppendAllText(Path.Combine(AppEnv.LogDir, name),
                    "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg + Environment.NewLine);
            }
            catch { }
        }
    }
}
