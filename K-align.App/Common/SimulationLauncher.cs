using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using KAlign.Core.Engine;

namespace KAlign.App
{
    /// <summary>
    /// NC 비교 화면의 "시뮬레이션 검증" 버튼이 쓰는 도구.
    /// 앱 폴더의 Simulation\ksim.html (three.js 포함 단일 파일)에 현재 세션의 보정 전/후 NC 를 끼워 넣은 임시 HTML 을 만들고
    /// 기본 브라우저로 연다. 서버나 인터넷이 필요 없다. WinForms 의 WebBrowser 는 WebGL 이 없어 쓰지 않는다.
    /// </summary>
    internal static class SimulationLauncher
    {
        public static string ViewerPath { get { return Path.Combine(AppEnv.StartupPath, "Simulation", "ksim.html"); } }

        public static string OutputDir { get { return Path.Combine(AppEnv.DataDir, "Simulation"); } }

        /// <summary>앱과 함께 배포되는 기본 가공 NC 프로그램 폴더(OP40A-2 …, HTH20_OP50, HTH20_OP60 이 들어 있다).</summary>
        public static string BuiltInProgramRoot { get { return Path.Combine(AppEnv.StartupPath, "NcPrograms"); } }

        /// <summary>
        /// 가공 프로그램 폴더들의 상위 폴더. Config.ini [Simulation] NcProgramDir 에 적으면 그 폴더를 쓰고(현장에서 NC 가 바뀐 경우),
        /// 비어 있거나 폴더가 없으면 앱에 내장된 NcPrograms 를 쓴다.
        /// </summary>
        public static string ProgramRoot
        {
            get
            {
                string c = (AppEnv.Config.Get("Simulation", "NcProgramDir", "") ?? "").Trim();
                if (c.Length > 0 && Directory.Exists(c)) return c;
                return BuiltInProgramRoot;
            }
        }

        public class Result
        {
            public bool Ok;
            public string Message = "";
            public string Path = "";
            public bool HasPrograms;
        }

        /// <summary>
        /// 입력이 준비되었는지(보정 계산 후인지)만 검사한다. 화면을 열기 전에 호출해 안내 문구를 얻는다.
        /// </summary>
        public static string Precheck(AlignSession s)
        {
            if (s == null || s.ComputeStep == 0 || s.ModCoordinateLines == null || s.ModCoordinateLines.Length == 0)
                return "보정 계산을 먼저 실행하세요. 시뮬레이션은 계산된 변경 NC 를 보정 전 NC 와 비교합니다.";
            if (!File.Exists(ViewerPath))
                return "시뮬레이션 화면 파일을 찾을 수 없습니다: " + ViewerPath;
            return null;
        }

        /// <summary>
        /// 보정 데이터 없이 시뮬레이션 화면만 연다. 화면의 "NC 파일 불러오기" 에서 메인 프로그램(OP40·OP50·OP60)·좌표계(O7513)·개별 형상(O7013)을
        /// 직접 불러와 공정별 가공 시뮬레이션을 한다. 보정 전/후 비교가 필요 없으므로 보정 계산을 요구하지 않는다.
        /// </summary>
        public static Result OpenBlank()
        {
            var r = new Result();
            if (!File.Exists(ViewerPath)) { r.Message = "시뮬레이션 화면 파일을 찾을 수 없습니다: " + ViewerPath; return r; }
            try
            {
                string html = File.ReadAllText(ViewerPath, new UTF8Encoding(false));
                // 입력(KSIM_PAYLOAD)을 넣지 않으면 화면이 안내와 불러오기 창부터 시작한다.
                int at = html.IndexOf("<script>", StringComparison.Ordinal);
                if (at < 0) { r.Message = "시뮬레이션 화면 파일 형식이 올바르지 않습니다."; return r; }
                Directory.CreateDirectory(OutputDir);
                CleanOld(OutputDir);
                r.Path = Path.Combine(OutputDir, "sim_blank_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".html");
                File.WriteAllText(r.Path, html, new UTF8Encoding(false));
                if (!AppEnv.Headless) Process.Start(new ProcessStartInfo(r.Path) { UseShellExecute = true });
                r.Ok = true;
                r.Message = "가공 시뮬레이션 화면을 열었습니다. 화면의 \"NC 파일 불러오기\"에서 메인 프로그램·좌표계·개별 형상을 불러오세요.";
            }
            catch (Exception ex) { r.Message = "시뮬레이션을 열지 못했습니다: " + ex.Message; }
            return r;
        }

        public static Result Open(AlignSession s)
        {
            var r = new Result();
            string pre = Precheck(s);
            if (pre != null) { r.Message = pre; return r; }
            try
            {
                bool fallback;
                string dir = SimulationPayload.FindProgramDirOrDefault(ProgramRoot, s.LineNumber, s.LineName, s.UnitNumber, out fallback);
                // Config.ini 에 적은 폴더에 이 공정이 없으면 내장 NcPrograms 로 되돌아간다(별도로 NC 를 불러올 필요가 없다).
                if (dir == null && !string.Equals(ProgramRoot, BuiltInProgramRoot, StringComparison.OrdinalIgnoreCase))
                    dir = SimulationPayload.FindProgramDirOrDefault(BuiltInProgramRoot, s.LineNumber, s.LineName, s.UnitNumber, out fallback);
                r.HasPrograms = dir != null;
                string title = "OP" + s.LineNumber + (string.IsNullOrEmpty(s.UnitNumber) ? "" : "-" + s.UnitNumber) + " 변경 NC";
                string json = SimulationPayload.Build(s, dir, title);
                string html = File.ReadAllText(ViewerPath, new UTF8Encoding(false));
                // 화면 파일의 앱 코드보다 앞에서 입력을 정의한다(화면이 시작할 때 읽는다).
                int at = html.IndexOf("<script>", StringComparison.Ordinal);
                if (at < 0) { r.Message = "시뮬레이션 화면 파일 형식이 올바르지 않습니다."; return r; }
                string inj = "<script>window.KSIM_PAYLOAD=" + json + ";</script>\n";
                html = html.Substring(0, at) + inj + html.Substring(at);
                Directory.CreateDirectory(OutputDir);
                CleanOld(OutputDir);
                string name = "sim_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".html";
                r.Path = Path.Combine(OutputDir, name);
                File.WriteAllText(r.Path, html, new UTF8Encoding(false));
                if (!AppEnv.Headless) Process.Start(new ProcessStartInfo(r.Path) { UseShellExecute = true });
                r.Ok = true;
                r.Message = r.HasPrograms
                    ? (fallback
                        ? "시뮬레이션 화면을 열었습니다. 이 호기의 NC 폴더가 없어 공정 기준 NC(" + Path.GetFileName(dir) + ")로 3D 궤적을 그렸습니다."
                        : "시뮬레이션 화면을 열었습니다.")
                    : "시뮬레이션 화면을 열었습니다. 가공 프로그램 폴더(Config.ini [Simulation] NcProgramDir)를 찾지 못해 3D 궤적 없이 보정값 비교와 검사만 합니다.";
            }
            catch (Exception ex) { r.Message = "시뮬레이션을 열지 못했습니다: " + ex.Message; }
            return r;
        }

        /// <summary>임시 파일이 쌓이지 않게 1일 지난 것을 지운다.</summary>
        private static void CleanOld(string dir)
        {
            try
            {
                foreach (string f in Directory.GetFiles(dir, "sim_*.html"))
                    if (File.GetLastWriteTime(f) < DateTime.Now.AddDays(-1)) File.Delete(f);
            }
            catch { }
        }
    }
}
