using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using KAlign.Core.Common;
using KAlign.Core.Model;

namespace KAlign.Core.Config
{
    /// <summary>
    /// Config.ini 를 섹션/키 딕셔너리로 읽는다. 원본은 kernel32 INI API 였으나,
    /// 이식성과 시험을 위해 직접 파싱한다(UTF-16/UTF-8/CP949 자동 판별, '#' 시작 줄은 주석).
    /// 값 앞뒤 공백은 제거한다(원본 API 동작과 동일).
    /// </summary>
    public class AppConfig
    {
        public readonly Dictionary<string, Dictionary<string, string>> Sections =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        public static AppConfig Load(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            Encoding enc;
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) enc = Encoding.Unicode;
            else if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) enc = Encoding.BigEndianUnicode;
            else if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF)
                enc = new UTF8Encoding(true, true);
            else enc = Util.DetectEncoding(path);
            return Parse(enc.GetString(b));
        }

        public static AppConfig Parse(string text)
        {
            var cfg = new AppConfig();
            string sec = null;
            foreach (string raw in text.Replace("﻿", "").Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#") || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    sec = line.Substring(1, line.Length - 2).Trim();
                    if (!cfg.Sections.ContainsKey(sec)) cfg.Sections[sec] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    continue;
                }
                if (sec == null) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                cfg.Sections[sec][line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            return cfg;
        }

        public string Get(string section, string key, string defaultValue = null)
        {
            Dictionary<string, string> s;
            string v;
            if (Sections.TryGetValue(section, out s) && s.TryGetValue(key, out v)) return v;
            return defaultValue;
        }

        public bool Has(string section, string key)
        {
            Dictionary<string, string> s;
            return Sections.TryGetValue(section, out s) && s.ContainsKey(key);
        }

        public float GetFloat(string section, string key, float defaultValue)
        {
            string v = Get(section, key);
            return v == null ? defaultValue : Util.ParseFloat(v);
        }

        public bool GetBool(string section, string key, bool defaultValue)
        {
            string v = Get(section, key);
            if (v == null) return defaultValue;
            bool b;
            return bool.TryParse(v, out b) ? b : defaultValue;
        }

        // ---------------------------------------------------- 정책 값 (설계서 4.4)
        public float Rate { get { return Has("Output", "Rate") ? GetFloat("Output", "Rate", 100f) / 100f : 1f; } }
        public float CoordinateThreshold { get { return GetFloat("Option", "CoordinateThreshold", 0f) / 100f; } }
        public float MinTolerance { get { return GetFloat("Option", "MinTolerance", 0f) / 100f; } }

        public bool ApplyErrorAngle { get { return GetBool("Option", "ApplyErrorAngle", false); } }
        public float ErrorAngleThreshold { get { return GetFloat("Option", "ErrorAngleThreshold", 0f) / 100f; } }
        /// <summary>각도 보정값을 NC 에 쓸 때 첫 공정의 부호 반전 플래그(축 설정 4~6번째 칸)도 적용할지. 원본 HDIA 운영 Config 의 축 설정을 그대로 쓰면 True 여야 보정 전후 데이터와 맞는다.
        /// 기본 False(이전 K-align 동작: 각도 블록은 부호 반전 없이 축 이름의 부호만 씀).</summary>
        public bool AngleApplyInvert { get { return GetBool("Option", "AngleApplyInvert", false); } }
        /// <summary>공정 보정 후 OK 여도 |편차|가 공차 상한의 이 비율 이상이면 경계 형상으로 보고 개별 보정 대상으로 자동 체크한다(원본 HDIA 의 ToleranceLimit, % 단위 입력).
        /// 설정이 없으면 원본(WorkMenu_Report.addCheckedListBoxFeature)과 같이 80% 로 본다. 0 이하로 적으면 쓰지 않는다.</summary>
        public float ToleranceLimit { get { return GetFloat("Option", "ToleranceLimit", 80f) / 100f; } }
        public bool ApplyErrorCoordinate { get { return GetBool("Option", "ApplyErrorCoordinate", false); } }
        public float ErrorCoordinateThreshold { get { return GetFloat("Option", "ErrorCoordinateThreshold", 0f) / 100f; } }
        public bool ApplyErrorFeature { get { return GetBool("Option", "ApplyErrorFeature", false); } }
        public float ErrorFeatureThreshold { get { return GetFloat("Option", "ErrorFeatureThreshold", 0f) / 100f; } }

        public string FanucGroupName { get { return Get("Output", "Fanuc_GroupCoordinateName", "G541"); } }
        public string FanucFeatureName { get { return Get("Output", "Fanuc_FeatureCoordinateName", "G441"); } }
        public string SiemensGroupName { get { return Get("Output", "Siemens_GroupCoordinateName", "P_G541"); } }
        public string SiemensFeatureName { get { return Get("Output", "Siemens_FeatureCoordinateName", "P_G441"); } }
        public int AngleWriteStart { get { return int.Parse(Get("Output", "AngleWriteStart", "1001")); } }
        public int AngleWriteEnd { get { return int.Parse(Get("Output", "AngleWriteEnd", "1009")); } }

        // ---------------------------------------------------- 축 매핑 (설계서 4.4)
        public struct AxisSpec
        {
            public Axis[] Map;
            public bool[] Invert;
        }

        /// <summary>
        /// "[라인] 그룹 = X,Y,Z,부호X,부호Y,부호Z" 를 해석한다. 실패 시 메시지를 돌려준다(null 이면 성공).
        /// </summary>
        public string TryGetAxisSpec(string line, string group, out AxisSpec spec)
        {
            spec = new AxisSpec { Map = new[] { Axis.None, Axis.None, Axis.None }, Invert = new[] { false, false, false } };
            if (string.IsNullOrEmpty(line)) return "라인 번호가 비어 있습니다.";
            if (!Sections.ContainsKey(line)) return string.Format("Config.ini 파일에 {0}의 축 설정이 없습니다.", line);
            string v = Get(line, group);
            if (v == null) return string.Format("Config.ini 파일에 {0}의 {1}축 설정이 없습니다.", line, group);
            string[] a = v.Split(',');
            if (a.Length < 6) return string.Format("축 설정이 올바르지 않습니다. {0} 그룹의 축을 확인해주세요.", group);
            for (int i = 0; i < 3; i++)
            {
                string t = a[i].Trim();
                if (t.Length == 0) return "NC 축을 설정하지 않았습니다.  X, Y, Z를 모두 설정하시기 바랍니다.";
                switch (t)
                {
                    case "X": spec.Map[i] = Axis.X; break;
                    case "-X": spec.Map[i] = Axis.MinusX; break;
                    case "Y": spec.Map[i] = Axis.Y; break;
                    case "-Y": spec.Map[i] = Axis.MinusY; break;
                    case "Z": spec.Map[i] = Axis.Z; break;
                    case "-Z": spec.Map[i] = Axis.MinusZ; break;
                }
            }
            if (Util.HasDuplicateIgnoringSign(a[0].Trim(), a[1].Trim(), a[2].Trim())) return "중복된 축이 있습니다.  X, Y, Z를 다시 확인 바랍니다.";
            for (int i = 0; i < 3; i++) spec.Invert[i] = bool.Parse(a[3 + i].Trim());
            return null;
        }
    }
}
