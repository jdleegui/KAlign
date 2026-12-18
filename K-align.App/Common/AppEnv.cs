using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using KAlign.Core.Config;
using KAlign.Core.Engine;

namespace KAlign.App
{
    /// <summary>
    /// 원본의 정적 상태(IniControl / clsNCData / clsCMMData / NCUpdater)를 대신하는 앱 공용 상태.
    /// 화면은 항상 AppEnv.Session 을 그때그때 읽는다(데이터를 열 때마다 새 세션으로 교체되므로 캐시 금지).
    /// </summary>
    internal static class AppEnv
    {
        public static readonly string StartupPath = Application.StartupPath;
        public static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "K-align");
        public static readonly string LogDir = Path.Combine(DataDir, "Logs");
        public static readonly string ResultDir = Path.Combine(DataDir, "Result");

        /// <summary>NC 반영 기록 파일(줄마다 JSON). Config.ini [ApplyLog] Path 가 있으면 그 경로(공유 폴더 가능), 없으면 공용 데이터 폴더.</summary>
        public static string ApplyLogPath
        {
            get
            {
                string p = Config.Get("ApplyLog", "Path", "");
                return string.IsNullOrWhiteSpace(p) ? Path.Combine(DataDir, "apply_log.jsonl") : p;
            }
        }

        /// <summary>상위 모니터링 서버 클라이언트. Config.ini 를 다시 읽을 때마다 새로 만든다(주소가 바뀌어도 재시작 없이 반영).</summary>
        public static KAlign.Core.Server.ServerClient NewServerClient()
        {
            return new KAlign.Core.Server.ServerClient(KAlign.Core.Server.ServerConfig.From(Config, DataDir));
        }

        private static System.Threading.Timer _retryTimer;
        private static int _retrying;

        /// <summary>서버로 못 보낸 것(대기함)을 일정 간격으로 다시 보낸다. 서버 전송이 꺼져 있으면 아무것도 하지 않는다.</summary>
        public static void StartServerRetry()
        {
            if (_retryTimer != null) return;
            var cfg = KAlign.Core.Server.ServerConfig.From(Config, DataDir);
            long period = Math.Max(1, cfg.RetryMinutes) * 60L * 1000L;
            _retryTimer = new System.Threading.Timer(delegate
            {
                if (System.Threading.Interlocked.Exchange(ref _retrying, 1) == 1) return;
                try
                {
                    var c = NewServerClient();
                    if (!c.Config.Enabled) return;
                    int n = c.RetryPending(m => OutputLog.AppendLogToFile(m, "ServerRetry", true));
                    if (n > 0) OutputLog.AppendLogToFile("서버 재전송 " + n + "건 성공", "ServerRetry", true);
                }
                catch { }
                finally { System.Threading.Interlocked.Exchange(ref _retrying, 0); }
            }, null, 30 * 1000, period);
        }

        public static string ConfigPath { get { return Path.Combine(StartupPath, "Config.ini"); } }
        public static string HoleChartPath { get { return Path.Combine(StartupPath, "HoleChart.xml"); } }
        public static string VersionPath { get { return Path.Combine(StartupPath, "Version.ini"); } }

        public static AppConfig Config = AppConfig.Parse("");
        public static AlignSession Session;
        public static string OpenedImageFolder = "";

        /// <summary>true 이면 MessageBox 를 띄우지 않고 목록에 기록한다(개발용 자동 시나리오).</summary>
        public static bool Headless;
        public static readonly List<string> HeadlessMessages = new List<string>();

        public static void Init()
        {
            try { Directory.CreateDirectory(DataDir); Directory.CreateDirectory(LogDir); Directory.CreateDirectory(ResultDir); }
            catch { }
            LoadConfig();
            Session = NewSession();
            StartServerRetry();
        }

        public static void LoadConfig()
        {
            try { if (File.Exists(ConfigPath)) Config = AppConfig.Load(ConfigPath); }
            catch (Exception ex) { Config = AppConfig.Parse(""); OutputLog.Write("Config.ini 읽기 실패 : " + ex.Message); }
        }

        public static AlignSession NewSession()
        {
            var s = new AlignSession(Config, DataDir);
            s.LineNumber = ""; s.LineName = ""; s.UnitNumber = "";
            s.LogMessage += OutputLog.Write;
            s.ApplyLogPath = ApplyLogPath;
            s.UserName = Environment.UserName; s.PcName = Environment.MachineName;
            return s;
        }

        /// <summary>매칭에 쓸 수 있는 데이터가 로드되었는가 (dicOperationGroup.Count>0 && dicFeatures.Count>0)</summary>
        public static bool HasMatchData
        {
            get { return Session.Ops.Count > 0 && Session.Cmm.InOrder.Count > 0; }
        }

        // ---------------------------------------------------------------- Version.ini
        public static string VersionSuffix()
        {
            if (!File.Exists(VersionPath)) return "";
            int ma = ReadInt("Major"), mi = ReadInt("Minor"), re = ReadInt("Release"), bu = ReadInt("Build");
            return " - V" + ma + "." + mi + "." + re + "." + bu;
        }

        private static int ReadInt(string key)
        {
            var sb = new StringBuilder(32);
            GetPrivateProfileString("Version", key, "0", sb, sb.Capacity, VersionPath);
            int v;
            return int.TryParse(sb.ToString().Trim(), out v) ? v : 0;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetPrivateProfileString(string section, string key, string def, StringBuilder ret, int size, string file);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool WritePrivateProfileString(string section, string key, string val, string file);

        private static readonly object ConfigWriteLock = new object();
        /// <summary>UTF-8 BOM으로 설정을 저장하고 기존 주석과 설정을 유지한다.</summary>
        /// <summary>Config.ini 에 한 값을 쓰고 메모리 사전도 갱신한다.</summary>
        public static bool WriteConfig(string section, string key, string value)
        {
            lock (ConfigWriteLock)
            {
                string temp = null;
                try
                {
                    string path = ConfigPath;
                    var encoding = new UTF8Encoding(true, true);
                    var lines = File.Exists(path)
                        ? new List<string>(File.ReadAllLines(path, encoding))
                        : new List<string>();
                    string current = null;
                    int insertAt = -1;
                    int found = -1;
                    for (int i = 0; i < lines.Count; i++)
                    {
                        string line = lines[i].Trim();
                        if (line.StartsWith("[") && line.EndsWith("]"))
                        {
                            current = line.Substring(1, line.Length - 2).Trim();
                        }
                        if (!string.Equals(current, section, StringComparison.OrdinalIgnoreCase))
                            continue;
                        insertAt = i + 1;
                        if (line.StartsWith("#") || line.StartsWith(";")) continue;
                        int eq = line.IndexOf('=');
                        if (eq > 0 && string.Equals(line.Substring(0, eq).Trim(), key,
                            StringComparison.OrdinalIgnoreCase)) found = i;
                    }
                    string entry = key + " = " + (value ?? "");
                    if (found >= 0) lines[found] = entry;
                    else if (insertAt >= 0) lines.Insert(insertAt, entry);
                    else
                    {
                        if (lines.Count > 0) lines.Add("");
                        lines.Add("[" + section + "]");
                        lines.Add(entry);
                    }
                    temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    File.WriteAllLines(temp, lines, encoding);
                    if (File.Exists(path)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                    Dictionary<string, string> sec;
                    if (!Config.Sections.TryGetValue(section, out sec))
                    {
                        sec = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        Config.Sections[section] = sec;
                    }
                    sec[key] = value ?? "";
                    return true;
                }
                catch (Exception ex)
                {
                    OutputLog.Write("Config.ini 저장 실패: " + ex.Message);
                    return false;
                }
                finally
                {
                    if (temp != null) { try { File.Delete(temp); } catch { } }
                }
            }
        }
    }

    /// <summary>MessageBox 래퍼. 개발용 자동 시나리오에서는 대화상자 대신 기록만 남긴다.</summary>
    internal static class Msg
    {
        public static void Show(string text)
        {
            if (AppEnv.Headless) { AppEnv.HeadlessMessages.Add(text); return; }
            MessageBox.Show(text);
        }
    }
}
