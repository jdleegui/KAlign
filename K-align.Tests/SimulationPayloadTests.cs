using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using KAlign.Core.Config;
using KAlign.Core.Engine;

namespace KAlign.Tests
{
    /// <summary>"시뮬레이션 검증" 이 브라우저 화면에 넘기는 입력(JSON)과 폴더 탐색 시험.</summary>
    internal static class SimulationPayloadTests
    {
        public static void Run(string repoRoot)
        {
            TestRunner.Section("시뮬레이션 검증: 입력 만들기");

            // JSON 문자열 이스케이프
            string q = SimulationPayload.Q("a\"b\\c\r\nd\te<script>" + (char)0x2028 + (char)0x2029 + (char)1);
            TestRunner.Check(q == "\"a\\\"b\\\\c\\nd\\te\\u003cscript>\\u2028\\u2029\\u0001\"", "JSON 이스케이프(따옴표·줄바꿈·<·U+2028/9·제어문자)", q);
            TestRunner.Check(!q.Contains("<"), "'<' 가 그대로 남지 않음(</script> 로 HTML 이 끊기지 않음)");

            // 폴더 탐색
            string root = Path.Combine(Path.GetTempPath(), "K-align-simdir-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "OP40A-2"));
                Directory.CreateDirectory(Path.Combine(root, "OP40B-10"));
                Directory.CreateDirectory(Path.Combine(root, "OP40A"));
                File.WriteAllText(Path.Combine(root, "OP40A-2", "0013.nc"), "O0013\r\nM30\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(root, "OP40B-10", "0013.nc"), "O0013\r\nM30\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(root, "OP40B-10", "8600.nc"), "O8600\r\nM99\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(root, "OP40B-10", "9999.nc"), "O9999\r\nM99\r\n", Encoding.ASCII);
                TestRunner.Check(SimulationPayload.FindProgramDir(root, "40", "40A", "2") == Path.Combine(root, "OP40A-2"), "공정 40 · 열 A · 호기 2 → OP40A-2");
                TestRunner.Check(SimulationPayload.FindProgramDir(root, "40", "40B", "10") == Path.Combine(root, "OP40B-10"), "공정 40 · 열 B · 호기 10 → OP40B-10");
                TestRunner.Check(SimulationPayload.FindProgramDir(root, "40", "40A", "") == Path.Combine(root, "OP40A"), "호기 없으면 OP40A");
                TestRunner.Check(SimulationPayload.FindProgramDir(root, "50", "50A", "2") == null, "없는 공정은 null(좌표 비교만)");
                TestRunner.Check(SimulationPayload.FindProgramDir("", "40", "40A", "2") == null && SimulationPayload.FindProgramDir(Path.Combine(root, "없음"), "40", "40A", "2") == null, "설정이 없거나 폴더가 없으면 null");
                TestRunner.Check(SimulationPayload.FindProgramDir(Path.Combine(root, "OP40B-10"), "40", "40B", "99") == Path.Combine(root, "OP40B-10"), "폴더 자체가 프로그램 폴더이면 그대로 사용");

                File.WriteAllText(Path.Combine(root, "OP40B-10", "7513.nc"), "O7513\r\nM99\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(root, "OP40B-10", "7013.nc"), "O7013\r\nM99\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(root, "OP40B-10", "0000.nc"), "", Encoding.ASCII);
                File.WriteAllText(Path.Combine(root, "OP40B-10", "readme.txt"), "무관", Encoding.ASCII);
                Dictionary<string, string> p = SimulationPayload.ReadPrograms(Path.Combine(root, "OP40B-10"));
                TestRunner.Check(p.ContainsKey("0013.nc") && p.ContainsKey("8600.nc") && p.ContainsKey("9999.nc"), "폴더의 .nc 프로그램을 모두 읽음", string.Join(",", p.Keys));
                TestRunner.Check(!p.ContainsKey("7513.nc") && !p.ContainsKey("7013.nc"), "O7513·O7013 은 보정 전/후 값으로 따로 넣으므로 제외", string.Join(",", p.Keys));
                TestRunner.Check(!p.ContainsKey("0000.nc") && !p.ContainsKey("readme.txt"), "빈 파일과 .nc 가 아닌 파일은 읽지 않음", string.Join(",", p.Keys));

                TestRunner.Check(SimulationPayload.MainProgram(new[] { "%", "O7513(SET WORK COORDINATE OFFSET MODEL 13) " }) == 13, "헤더 MODEL 13 → 메인 O0013");
                TestRunner.Check(SimulationPayload.MainProgram(new[] { "O7513(SET WORK COORDINATE OFFSET MODEL 6)" }) == 6, "헤더 MODEL 6 → 메인 O0006");
                TestRunner.Check(SimulationPayload.MainProgram(new[] { "O7513(없음)" }) == 13 && SimulationPayload.MainProgram(null) == 13, "모델 번호가 없으면 13");
                TestRunner.Check(SimulationPayload.ReadPrograms(null).Count == 0 && SimulationPayload.ReadPrograms(Path.Combine(root, "없음")).Count == 0, "폴더가 없으면 빈 목록");

                // Siemens(OP50·OP60): HTH20_OP50\050A-1 아래의 SPF/MPF, 공용 사이클 P_G541·P_G441 은 OP60 폴더에서 가져온다
                string d50 = Path.Combine(root, "HTH20_OP50", "050A-1"), d60 = Path.Combine(root, "HTH20_OP60", "060A-1");
                Directory.CreateDirectory(d50); Directory.CreateDirectory(d60);
                File.WriteAllText(Path.Combine(d50, "OP50_THETA3_TGDI.SPF"), "M30\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(d50, "OP50_THETA3_GDI.SPF"), "M30\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(d50, "O_7513.SPF"), "PROC O_7513(REAL S)\r\nRET\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(d50, "O_7013.SPF"), "PROC O_7013(REAL S)\r\nRET\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(d50, "QC_5410_HEAT_X_AXIS.MPF"), "M30\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(d50, "OP50_THETA3_TGDI_MES.SPF"), "M30\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(d50, "RET_TC.SPF"), "RET\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(d60, "OP60_THETA3_TGDI.SPF"), "M30\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(d60, "P_G541.SPF"), "PROC P_G541(REAL A)\r\nRET\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(d60, "P_G441.SPF"), "PROC P_G441(REAL A)\r\nRET\r\n", Encoding.ASCII);
                TestRunner.Check(SimulationPayload.FindProgramDir(root, "50", "50A", "1") == d50, "공정 50 · 열 A · 호기 1 → HTH20_OP50\\050A-1");
                TestRunner.Check(SimulationPayload.FindProgramDir(root, "60", "60A", "1") == d60, "공정 60 · 열 A · 호기 1 → HTH20_OP60\\060A-1");
                TestRunner.Check(SimulationPayload.FindProgramDir(root, "50", "50A", "9") == d50, "호기 폴더가 없으면 그 공정의 첫 호기 폴더로 대체");
                // 별도 NC 를 불러오지 않아도 되도록: 호기와 맞는 폴더가 없으면 공정 기준 폴더(OP40A-2, 050A-1, 060A-1)로 대신한다
                bool fb;
                TestRunner.Check(SimulationPayload.FindProgramDirOrDefault(root, "40", "40A", "2", out fb) == Path.Combine(root, "OP40A-2") && !fb, "호기에 맞는 폴더가 있으면 그대로(OP40A-2, 대체 아님)");
                TestRunner.Check(SimulationPayload.FindProgramDirOrDefault(root, "40", "40A", "7", out fb) == Path.Combine(root, "OP40A") && !fb, "OP40A-7 이 없어도 OP40A 폴더가 있으면 그것을 쓴다");
                Directory.Delete(Path.Combine(root, "OP40A"), true);
                TestRunner.Check(SimulationPayload.FindProgramDirOrDefault(root, "40", "40C", "7", out fb) == Path.Combine(root, "OP40A-2") && fb, "OP40C-7 은 없으므로 OP40 기준 폴더 OP40A-2 로 대체");
                TestRunner.Check(SimulationPayload.FindProgramDirOrDefault(root, "50", "50B", "4", out fb) == d50 && !fb, "OP50 은 공정 폴더 아래 첫 호기 폴더로 대체(050A-1)");
                TestRunner.Check(SimulationPayload.FindProgramDirOrDefault(root, "60", "60B", "4", out fb) == d60, "OP60 도 060A-1 로 대체");
                TestRunner.Check(SimulationPayload.FindProgramDirOrDefault(root, "70", "70A", "1", out fb) == null && SimulationPayload.FindProgramDirOrDefault(Path.Combine(root, "없음"), "40", "40A", "2", out fb) == null, "공정 폴더가 전혀 없으면 null");
                Dictionary<string, string> sp = SimulationPayload.ReadPrograms(d50);
                TestRunner.Check(sp.ContainsKey("OP50_THETA3_TGDI.SPF") && sp.ContainsKey("OP50_THETA3_GDI.SPF") && sp.ContainsKey("RET_TC.SPF"), "SPF·MPF 프로그램을 읽음", string.Join(",", sp.Keys));
                TestRunner.Check(!sp.ContainsKey("O_7513.SPF") && !sp.ContainsKey("O_7013.SPF"), "O_7513·O_7013 은 보정 전/후 값으로 따로 넣으므로 제외", string.Join(",", sp.Keys));
                TestRunner.Check(!sp.ContainsKey("QC_5410_HEAT_X_AXIS.MPF") && !sp.ContainsKey("OP50_THETA3_TGDI_MES.SPF"), "설비 점검(QC_)·_MES 사본은 읽지 않음", string.Join(",", sp.Keys));
                TestRunner.Check(!sp.ContainsKey("P_G541.SPF"), "OP50 폴더에는 P_G541 이 없다(공용 사이클은 따로 가져옴)");
                SimulationPayload.AddSharedCycles(sp, d50);
                TestRunner.Check(sp.ContainsKey("P_G541.SPF") && sp.ContainsKey("P_G441.SPF"), "공용 사이클 P_G541·P_G441 을 OP60 폴더에서 가져옴", string.Join(",", sp.Keys));
                TestRunner.Check(SimulationPayload.SiemensMain(d50, "50", 13) == "OP50_THETA3_TGDI", "OP50 모델 13 → OP50_THETA3_TGDI");
                TestRunner.Check(SimulationPayload.SiemensMain(d50, "50", 12) == "OP50_THETA3_GDI", "OP50 모델 12 → OP50_THETA3_GDI");
                TestRunner.Check(SimulationPayload.SiemensMain(d60, "60", 13) == "OP60_THETA3_TGDI", "OP60 모델 13 → OP60_THETA3_TGDI");
                TestRunner.Check(SimulationPayload.SiemensMain(d50, "50", 14) == null && SimulationPayload.SiemensMain(null, "50", 13) == null, "없는 메인이나 폴더 없음은 null");

                // 호기 폴더마다 파일이 조금씩 달라(예: OP40A-4 에는 8500.nc 가 없다) 빠진 파일은 같은 공정의 다른 호기 폴더에서 채운다
                string a2 = Path.Combine(root, "OP40A-2"), a4 = Path.Combine(root, "OP40A-4");
                Directory.CreateDirectory(a4);
                File.WriteAllText(Path.Combine(a2, "8500.nc"), "O8500\r\nM99\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(a2, "0013.nc"), "O0013 (A2)\r\nM30\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(a4, "0013.nc"), "O0013 (A4)\r\nM30\r\n", Encoding.ASCII);
                File.WriteAllText(Path.Combine(a4, "5510.nc"), "O5510\r\nM99\r\n", Encoding.ASCII);
                Dictionary<string, string> p4 = SimulationPayload.ReadPrograms(a4);
                List<string> filled = SimulationPayload.FillMissingFromSiblings(p4, a4);
                TestRunner.Check(filled.Contains("8500.nc") && p4.ContainsKey("8500.nc"), "OP40A-4 에 없는 8500.nc 를 다른 호기 폴더에서 채움", string.Join(",", filled));
                TestRunner.Check(p4["0013.nc"].Contains("(A4)"), "이미 있는 파일(0013.nc)은 그대로 둔다(다른 호기 것으로 바꾸지 않음)");
                TestRunner.Check(!filled.Contains("0013.nc") && !filled.Contains("5510.nc"), "있는 파일은 채운 목록에 넣지 않는다", string.Join(",", filled));
                TestRunner.Check(SimulationPayload.FillMissingFromSiblings(null, a4).Count == 0 && SimulationPayload.FillMissingFromSiblings(new Dictionary<string, string>(), Path.Combine(root, "없음")).Count == 0, "입력이 없거나 폴더가 없으면 아무것도 채우지 않음");
                Dictionary<string, string> p50 = SimulationPayload.ReadPrograms(d50);
                TestRunner.Check(SimulationPayload.FillMissingFromSiblings(p50, d50).Count == 0, "OP50(Siemens, 호기 폴더가 하나)은 다른 호기 폴더 보충을 하지 않음");
            }
            finally { try { Directory.Delete(root, true); } catch { } }
            HoleMapChecks(repoRoot);
            ViewerFileChecks(repoRoot);

            // 실제 세션으로 입력 만들기
            string data = Path.Combine(repoRoot, "TestData", "F9");
            string cmm = Path.Combine(repoRoot, "TestData", "OP40_4_measure.txt");
            string chart = Path.Combine(repoRoot, "TestData", "HoleChart.xml");
            string coord = Path.Combine(data, "O7513_F9.NC"), feat = Path.Combine(data, "O7013_F9.NC");
            if (!File.Exists(cmm) || !File.Exists(coord) || !File.Exists(chart)) { TestRunner.Check(true, "(시험 데이터가 없어 세션 입력 시험을 건너뜀)"); return; }
            string work = Path.Combine(Path.GetTempPath(), "K-align-simpay-" + Guid.NewGuid().ToString("N"));
            try
            {
                AppConfig cfg = AppConfig.Load(Path.Combine(repoRoot, "TestData", "Config.op40_verify.ini"));
                var s = new AlignSession(cfg, work) { LineNumber = "40", LineName = "40A", UnitNumber = "2" };
                s.LoadCmm(cmm);
                s.LoadTranslation(coord, feat, chart);
                s.ApplyAxisConfig(); s.MapFeatures(); s.ComputeAngle(); s.MarkFeatureTargets(); s.ComputeOperation();
                string json = SimulationPayload.Build(s, null, "시험");
                TestRunner.Check(json.StartsWith("{\"meta\":{") && json.EndsWith("}}"), "JSON 이 객체로 시작·끝남");
                TestRunner.Check(json.Contains("\"before\":{\"c\":\"") && json.Contains("\"after\":{\"c\":\""), "보정 전·후 7513 포함");
                TestRunner.Check(json.Contains("\"controller\":\"fanuc\"") && json.Contains("\"programs\":{}"), "Fanuc 이고 가공 프로그램 폴더가 없으면 programs 가 비어 있음");
                TestRunner.Check(json.IndexOf('\n') < 0 && json.IndexOf('\r') < 0, "JSON 본문에 실제 줄바꿈이 없음(한 줄)");
                TestRunner.Check(json.Contains("G541"), "NC 본문이 들어 있음");
            }
            finally { try { Directory.Delete(work, true); } catch { } }
        }

        /// <summary>
        /// 시뮬레이션 화면 파일(ksim.html)이 "NC 파일 불러오기"(메인 프로그램·좌표계·개별 형상)와 새 해석기 파일을 포함하는지 확인한다.
        /// 화면 파일은 build.js 가 만들고, 스크립트 목록에서 빠지면 브라우저에서만 실패하므로(Node 시험으로는 안 드러난다) 여기서 잡는다.
        /// </summary>
        private static void ViewerFileChecks(string repoRoot)
        {
            TestRunner.Section("시뮬레이션 화면 파일: NC 파일 불러오기·가공 시뮬레이션");
            string path = Path.Combine(repoRoot, "K-align.App", "Simulation", "ksim.html");
            if (!File.Exists(path)) { TestRunner.Check(false, "ksim.html 이 있다", path); return; }
            string html = File.ReadAllText(path, Encoding.UTF8);
            TestRunner.Check(html.Contains("/* core/source.js */") && html.Contains("KSim.source"), "화면 파일에 core/source.js(폴더·파일 판별)가 들어 있다");
            TestRunner.Check(html.Contains("id=\"btnPickMain\"") && html.Contains("id=\"btnPickC\"") && html.Contains("id=\"btnPickF\""), "불러오기 창에 메인 프로그램·좌표계(O7513)·개별 형상(O7013) 버튼이 있다");
            TestRunner.Check(html.Contains("webkitdirectory"), "메인 프로그램은 폴더 선택으로 올린다(호기 폴더 1개씩)");
            TestRunner.Check(html.Contains("id=\"unitChip\"") && html.Contains("id=\"mainName\""), "실행 중인 가공 프로그램 이름 옆에 호기 표시 자리가 있다");
            TestRunner.Check(html.Contains("openLoad();") && html.Contains("renderEmpty();"), "입력이 없으면 안내를 보이고 불러오기 창부터 시작한다");
            // 설정(라인·공정·메인 프로그램·좌표계·개별 형상·공구·모델)과 예제·STL 버튼 제거
            TestRunner.Check(html.Contains("/* core/settings.js */") && html.Contains("KSim.settings") && html.Contains("id=\"btnSettings\"") && html.Contains("id=\"setDlg\""), "화면 파일에 설정(core/settings.js)과 설정 창이 들어 있다");
            TestRunner.Check(html.Contains("KINDS = ['lines', 'processes', 'mains', 'coords', 'features', 'tools', 'models']"), "설정 종류 7가지(라인·공정·메인·좌표계·개별 형상·공구·모델)가 있다");
            TestRunner.Check(!html.Contains("id=\"btnDemo\"") && !html.Contains("id=\"btnStl\"") && !html.Contains("window.KSIM_DEMOS="), "예제 보기·모델(STL) 추가 버튼과 내장 예제 데이터가 없다");
            // 예전에는 3D 화면 알림에 "시리얼의 호기와 NC 폴더의 호기가 다릅니다" 문장이 들어갔다. 이제 이름 옆 표시로만 알린다.
            int app = html.IndexOf("function ncFolderNote", StringComparison.Ordinal);
            int appEnd = app < 0 ? -1 : html.IndexOf("function renderMainName", app, StringComparison.Ordinal);
            string ncNote = app >= 0 && appEnd > app ? html.Substring(app, appEnd - app) : "";
            TestRunner.Check(ncNote.Length > 0 && ncNote.IndexOf("호기가 다릅니다", StringComparison.Ordinal) < 0, "3D 화면 알림(ncFolderNote)에는 호기 불일치 문장이 없다");
            string src = Path.Combine(repoRoot, "K-align.App", "Simulation", "build.js");
            TestRunner.Check(File.Exists(src) && File.ReadAllText(src, Encoding.UTF8).Contains("core/source.js") && File.ReadAllText(src, Encoding.UTF8).Contains("core/settings.js"), "build.js 스크립트 목록에 core/source.js·core/settings.js 가 있다");
        }

        /// <summary>형상지도(홀번호 지도) 데이터: 50공정 BT43 이 빠져 있던 것을 추가했다. 파일을 직접 읽어 확인한다(앱의 HoleMapData 는 테스트에서 참조하지 않는다).</summary>
        private static void HoleMapChecks(string repoRoot)
        {
            TestRunner.Section("형상지도: 하면(BOTTOM) 50공정 밸브 시트 BT31~BT46");
            string path = Path.Combine(repoRoot, "K-align.App", "HoleMap", "hole_map.json");
            if (!File.Exists(path)) { TestRunner.Check(false, "hole_map.json 이 있다", path); return; }
            string json = File.ReadAllText(path, Encoding.UTF8);
            int fb = json.IndexOf("\"BOTTOM\"", StringComparison.Ordinal), fe = json.IndexOf("\"FRONT\"", fb < 0 ? 0 : fb, StringComparison.Ordinal);
            string bottom = fb >= 0 && fe > fb ? json.Substring(fb, fe - fb) : "";
            TestRunner.Check(bottom.Length > 0, "하면 구간을 찾음");
            var xy = new System.Text.RegularExpressions.Regex("\"(BT\\d+)\":\\s*\\{\\s*\"x\":\\s*(-?[\\d.]+),\\s*\"y\":\\s*(-?[\\d.]+)");
            var pos = new Dictionary<string, double[]>();
            foreach (System.Text.RegularExpressions.Match m in xy.Matches(bottom))
                pos[m.Groups[1].Value] = new[] { double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), double.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture) };
            var missing = new List<string>();
            for (int n = 31; n <= 46; n++) if (!pos.ContainsKey("BT" + n)) missing.Add("BT" + n);
            TestRunner.Check(missing.Count == 0, "밸브 시트 BT31~BT46 16개가 모두 지도에 있다(BT43 추가)", string.Join(",", missing.ToArray()));
            if (missing.Count > 0) return;
            double[] b42 = pos["BT42"], b43 = pos["BT43"], b44 = pos["BT44"];
            TestRunner.Check(Math.Abs(b43[0] - b42[0]) < 0.5 && Math.Abs(b43[0] - b44[0]) < 0.5, "BT43 은 EX 시트 열(BT39~BT46)과 같은 x 에 있다", b43[0].ToString("F1") + " / " + b42[0].ToString("F1"));
            // 측정 Z 간격 BT42→BT43 = 54.5 mm, BT43→BT44 = 41.5 mm 에 지도 y 간격이 비례한다(이미지 단위 258.0, 196.9)
            double d1 = b43[1] - b42[1], d2 = b44[1] - b43[1];
            TestRunner.Check(Math.Abs(d1 - 258.0) < 1.0 && Math.Abs(d2 - 196.9) < 1.0, "BT42→BT43→BT44 간격이 측정 Z 간격(54.5·41.5 mm)에 비례한다", d1.ToString("F1") + " / " + d2.ToString("F1"));
            TestRunner.Check(Math.Abs(d1 / 54.5 - d2 / 41.5) < 0.05, "두 간격의 mm 당 길이가 같다(같은 배율)", (d1 / 54.5).ToString("F3") + " / " + (d2 / 41.5).ToString("F3"));
            int gap = json.IndexOf("chart_holes_without_position", fb, StringComparison.Ordinal), gapEnd = gap < 0 ? -1 : json.IndexOf("]", gap, StringComparison.Ordinal);
            string gapList = gap >= 0 && gapEnd > gap ? json.Substring(gap, gapEnd - gap) : "";
            TestRunner.Check(gapList.Length > 0 && gapList.IndexOf("BT43", StringComparison.Ordinal) < 0, "BT43 이 '차트에는 있는데 위치 없음' 목록에서 빠졌다", gapList.Replace("\r", "").Replace("\n", " "));
        }
    }
}
