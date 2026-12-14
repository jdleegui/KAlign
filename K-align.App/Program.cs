using System;
using System.Windows.Forms;

namespace KAlign.App
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 개발용 인자: --screenshot <폴더> / --demo <폴더> [측정 좌표 개별]
            if (args.Length > 0 && (args[0] == "--screenshot" || args[0] == "--demo"))
            {
                DevRunner.Run(args[0], args);
                return;
            }

            AppEnv.Init();
            Application.Run(new FrmMain());
        }
    }
}
