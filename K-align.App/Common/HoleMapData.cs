using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.App
{
    /// <summary>한 면 이미지 위의 홀 한 개(번호, 이미지 픽셀 위치, 가공 OP, 명칭).</summary>
    internal sealed class HoleSpot
    {
        public string Id = "", Face = "", Name = "", Spec = "";
        public float X, Y;
        public bool TipOnly;           // 위치 근사: 도면 지시선 끝점 또는 차트 변환 기준(좌표·CAD 로 확정하지 못함)
        public string Confidence = ""; // A 기계좌표·CAD 일치, B CAD 원통 축선, C 근사
        public int[] Ops = new int[0];
    }

    internal sealed class HoleFace
    {
        public string Key = "", ImageFile = "", Title = "";
        public Size ImageSize;
        public double MaxErrorPx;
        public readonly Dictionary<string, HoleSpot> Holes = new Dictionary<string, HoleSpot>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 홀 지도(6면 이미지 + 홀번호별 좌표). 앱 폴더의 HoleMap\hole_map.json 을 읽는다. 파일이 없으면 Available 이 false 이고 버튼을 숨긴다.
    /// JSON 은 외부 라이브러리 없이 필요한 부분만 읽는 작은 해석기로 읽는다(.NET 4.6.1, 추가 참조 없음).
    /// </summary>
    internal static class HoleMapData
    {
        private static readonly Dictionary<string, HoleFace> _faces = new Dictionary<string, HoleFace>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, HoleSpot> _byId = new Dictionary<string, HoleSpot>(StringComparer.OrdinalIgnoreCase);
        private static bool _loaded;
        public static string LoadError = "";

        public static string Dir { get { return Path.Combine(AppEnv.StartupPath, "HoleMap"); } }
        public static readonly string[] FaceOrder = { "TOP", "BOTTOM", "FRONT", "BACK", "LEFT", "RIGHT" };
        public static readonly Dictionary<string, string> FaceTitle = new Dictionary<string, string>
        {
            { "TOP", "상면 TOP" }, { "BOTTOM", "하면 BOTTOM" }, { "FRONT", "전면 FRONT" }, { "BACK", "후면 BACK" },
            { "LEFT", "배기측 LEFT" }, { "RIGHT", "흡기측 RIGHT" }
        };

        public static bool Available { get { Load(); return _faces.Count > 0; } }
        public static IEnumerable<HoleFace> Faces { get { Load(); foreach (string k in FaceOrder) { HoleFace f; if (_faces.TryGetValue(k, out f)) yield return f; } } }
        public static HoleFace Face(string key) { Load(); HoleFace f; return _faces.TryGetValue(key, out f) ? f : null; }

        /// <summary>측정 파일의 형상 이름을 홀번호로 바꾼다. "T1_1", "BT31_2" 처럼 뒤에 _숫자가 붙은 것은 같은 홀의 추가 측정이므로 뗀다.
        /// 지도에 없으면 null (면 전체 가공 BottomFace/CutInFaceN0 등, 또는 위치를 못 구한 홀).</summary>
        public static HoleSpot Find(string featureId)
        {
            Load();
            if (string.IsNullOrEmpty(featureId)) return null;
            string id = featureId.Trim();
            HoleSpot s;
            if (_byId.TryGetValue(id, out s)) return s;
            string b = Regex.Replace(id, @"_\d+$", "");
            if (b != id && _byId.TryGetValue(b, out s)) return s;
            // 이름 안에 공백·';' 같은 꾸밈이 붙은 형태(예: "T75;1")도 앞의 번호만 본다
            Match m = Regex.Match(id, @"^(BT|T|N|E|F|B)(\d{1,3})(?![0-9])");
            if (m.Success && _byId.TryGetValue(m.Groups[1].Value + m.Groups[2].Value, out s)) return s;
            return null;
        }

        public static void Reload() { _loaded = false; Load(); }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _faces.Clear(); _byId.Clear(); LoadError = "";
            string path = Path.Combine(Dir, "hole_map.json");
            if (!File.Exists(path)) { LoadError = "홀 지도 파일이 없습니다: " + path; return; }
            try
            {
                object root = Json.Parse(File.ReadAllText(path, System.Text.Encoding.UTF8));
                var faces = Json.Obj(Json.Get(root, "faces"));
                if (faces == null) { LoadError = "hole_map.json 에 faces 가 없습니다."; return; }
                foreach (KeyValuePair<string, object> fk in faces)
                {
                    string imgName = Json.Str(Json.Get(fk.Value, "image"));
                    string imgPath = Path.Combine(Dir, imgName);
                    if (!File.Exists(imgPath)) continue;
                    var face = new HoleFace { Key = fk.Key, ImageFile = imgPath, Title = FaceTitle.ContainsKey(fk.Key) ? FaceTitle[fk.Key] : fk.Key };
                    var size = Json.Arr(Json.Get(fk.Value, "size"));
                    if (size != null && size.Count == 2) face.ImageSize = new Size((int)Json.Num(size[0]), (int)Json.Num(size[1]));
                    face.MaxErrorPx = Json.Num(Json.Get(fk.Value, "alignment_max_error_px_in_3d_image"));
                    var holes = Json.Obj(Json.Get(fk.Value, "holes"));
                    if (holes != null)
                        foreach (KeyValuePair<string, object> hk in holes)
                        {
                            var spot = new HoleSpot
                            {
                                Id = hk.Key, Face = fk.Key, X = (float)Json.Num(Json.Get(hk.Value, "x")), Y = (float)Json.Num(Json.Get(hk.Value, "y")),
                                Confidence = Json.Str(Json.Get(hk.Value, "confidence")),
                                TipOnly = Json.Str(Json.Get(hk.Value, "confidence")) == "C" || Json.Str(Json.Get(hk.Value, "position")) == "tip",
                                Name = Json.Str(Json.Get(hk.Value, "name")), Spec = Json.Str(Json.Get(hk.Value, "spec"))
                            };
                            var ops = Json.Arr(Json.Get(hk.Value, "ops"));
                            if (ops != null) { spot.Ops = new int[ops.Count]; for (int i = 0; i < ops.Count; i++) spot.Ops[i] = (int)Json.Num(ops[i]); }
                            face.Holes[hk.Key] = spot;
                            if (!_byId.ContainsKey(hk.Key)) _byId[hk.Key] = spot;
                        }
                    _faces[fk.Key] = face;
                }
            }
            catch (Exception ex) { LoadError = "홀 지도를 읽지 못했습니다: " + ex.Message; _faces.Clear(); _byId.Clear(); }
        }
    }

    /// <summary>필요한 만큼만 해석하는 JSON 읽기(객체, 배열, 문자열, 숫자, true/false/null). 순서를 지킨다.</summary>
    internal static class Json
    {
        public static object Parse(string s) { int i = 0; object v = Value(s, ref i); return v; }
        public static object Get(object o, string key)
        {
            var d = o as List<KeyValuePair<string, object>>;
            if (d == null) return null;
            foreach (var kv in d) if (kv.Key == key) return kv.Value;
            return null;
        }
        public static List<KeyValuePair<string, object>> Obj(object o) { return o as List<KeyValuePair<string, object>>; }
        public static List<object> Arr(object o) { return o as List<object>; }
        public static string Str(object o) { return o as string ?? ""; }
        public static double Num(object o) { return o is double ? (double)o : 0.0; }

        private static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        private static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON 이 끝났습니다.");
            char c = s[i];
            if (c == '{')
            {
                i++; var list = new List<KeyValuePair<string, object>>();
                Ws(s, ref i);
                if (s[i] == '}') { i++; return list; }
                while (true)
                {
                    Ws(s, ref i);
                    string k = (string)Value(s, ref i);
                    Ws(s, ref i); if (s[i] != ':') throw new FormatException("':' 가 필요합니다 (" + i + ")"); i++;
                    list.Add(new KeyValuePair<string, object>(k, Value(s, ref i)));
                    Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return list; }
                    throw new FormatException("',' 또는 '}' 가 필요합니다 (" + i + ")");
                }
            }
            if (c == '[')
            {
                i++; var arr = new List<object>();
                Ws(s, ref i);
                if (s[i] == ']') { i++; return arr; }
                while (true)
                {
                    arr.Add(Value(s, ref i));
                    Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return arr; }
                    throw new FormatException("',' 또는 ']' 가 필요합니다 (" + i + ")");
                }
            }
            if (c == '"')
            {
                i++; var sb = new System.Text.StringBuilder();
                while (i < s.Length && s[i] != '"')
                {
                    if (s[i] == '\\' && i + 1 < s.Length)
                    {
                        i++;
                        switch (s[i])
                        {
                            case 'n': sb.Append('\n'); break;
                            case 't': sb.Append('\t'); break;
                            case 'r': sb.Append('\r'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; break;
                            default: sb.Append(s[i]); break;
                        }
                    }
                    else sb.Append(s[i]);
                    i++;
                }
                i++; return sb.ToString();
            }
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (st == i) throw new FormatException("알 수 없는 값 (" + i + ")");
            return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
        }
    }
}
