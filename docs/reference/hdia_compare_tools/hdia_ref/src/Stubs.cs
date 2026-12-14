// HDIA Build 26 엔진을 UI 없이 돌리기 위한 대체 파일. HDIA 소스(HDIA.*.cs)는 디컴파일 사본 그대로 두고, 아래 세 가지만 바꾼다.
//  1) clsLocale  : 원본은 HDLocale.dll + Locale.xml 을 읽는다 → 같은 Locale.xml 을 읽어 KOR 문구를 돌려준다(원본 문구 그대로)
//  2) OutputLog  : 화면 출력창 → 파일/콘솔
//  3) ProcessBox : 확인 창 (엔진 계산에는 쓰이지 않음)
using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace HDIA
{
    public class clsLocale
    {
        private static Dictionary<string, string> _d;
        public static string LocalePath = "";
        public static void SetLocaleSetting(string code = "KOR") { Load(code); }
        private static void Load(string code)
        {
            _d = new Dictionary<string, string>();
            if (!File.Exists(LocalePath)) return;
            var x = new XmlDocument(); x.Load(LocalePath);
            foreach (XmlNode n in x.DocumentElement.ChildNodes)
            {
                if (n.NodeType != XmlNodeType.Element) continue;
                XmlNode k = n.SelectSingleNode(code);
                _d[n.Name] = k == null ? "" : k.InnerText;
            }
        }
        public static string GetString(string ids) { if (_d == null) Load("KOR"); string v; return _d.TryGetValue(ids, out v) ? v : ids; }
    }

    public static class OutputLog
    {
        public static event Action<string> OnLog;
        public static readonly List<string> Lines = new List<string>();
        public static void Write(string msg) { Lines.Add(msg); if (OnLog != null) OnLog(msg); }
        public static void WriteToFile(string msg, string fileName, bool bUseDate = false) { }
        public static void AppendLogToFile(string msg, string fileName, bool bUseDate = false) { }
    }

    public static class Env
    {
        /// <summary>HDIA 가 Environment.SpecialFolder.CommonApplicationData\HDSolutions\HDIA 에 쓰던 작업 폴더(사례마다 별도 폴더)</summary>
        public static string DataPath = "";
        public static string StartupPath = "";
        public static string ConfigPath = "";
        public static string LicensePath = "";
    }
}
