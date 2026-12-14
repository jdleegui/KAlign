using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>
    /// 개발용 보조 실행: --screenshot &lt;폴더&gt;  빈 상태의 각 모드와 대화상자를 캡처
    ///                  --demo &lt;폴더&gt; [측정] [좌표] [개별]  샘플로 끝까지 자동 실행하며 캡처
    /// 실제 사용에는 필요하지 않다.
    /// </summary>
    internal static class DevRunner
    {
        private static string _dir;
        private static FrmMain _f;
        private static readonly List<string> _report = new List<string>();

        public static void Run(string mode, string[] args)
        {
            _dir = args.Length > 1 ? args[1] : Path.Combine(AppEnv.StartupPath, "shots");
            Directory.CreateDirectory(_dir);
            AppEnv.Headless = true;
            AppEnv.Init();
            _f = new FrmMain();
            _f.Show();
            Pump(300);
            try
            {
                if (mode == "--screenshot") Screenshots();
                else Demo(args);
            }
            catch (Exception ex)
            {
                _report.Add("EXCEPTION: " + ex);
            }
            File.WriteAllLines(Path.Combine(_dir, mode.TrimStart('-') + "_report.txt"), _report.ToArray());
            _f.Close();
        }

        private static void Pump(int ms)
        {
            DateTime end = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(15); }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

        private static void Shot(Form f, string name)
        {
            f.Activate();
            Pump(350);
            Size sz = f.Size;
            using (var bmp = new Bitmap(sz.Width, sz.Height))
            {
                bool ok = false;
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    try { ok = PrintWindow(f.Handle, hdc, 2); }   // PW_RENDERFULLCONTENT: RichEdit 등 자식 창까지 포함
                    finally { g.ReleaseHdc(hdc); }
                }
                if (!ok) f.DrawToBitmap(bmp, new Rectangle(0, 0, sz.Width, sz.Height));
                bmp.Save(Path.Combine(_dir, name + ".png"), ImageFormat.Png);
                _report.Add("shot " + name + " (window " + sz.Width + "x" + sz.Height + ", printwindow=" + ok + ")");
            }
        }

        private static void Screenshots()
        {
            // 데이터 없이 버튼을 눌렀을 때의 메시지 확인
            _f.MenuMain.btnMatching.PerformClick();
            _f.MenuSend.RunSend();
            _report.Add("empty-state messages: " + string.Join(" | ", AppEnv.HeadlessMessages.ToArray()));
            AppEnv.HeadlessMessages.Clear();
            Shot(_f, "01_main_empty");
            _f.radioBtnMenuReport.Checked = true; Shot(_f, "02_report_empty");
            _f.radioBtnMenuNC.Checked = true; Shot(_f, "03_nc_empty");
            _f.radioBtnMenuSend.Checked = true; Shot(_f, "04_send_empty");
            _f.radioBtnMenuMain.Checked = true; Pump(200);

            using (var open = new FrmOpen())
            {
                open.StartPosition = FormStartPosition.CenterScreen;
                open.Show(); Shot(open, "05_open"); open.Close();
            }
            using (var axis = new FrmAxisSetting())
            {
                axis.StartPosition = FormStartPosition.CenterScreen;
                axis.Show(); Pump(200); Shot(axis, "06_axis"); axis.Close();
            }
            // 부품 NC 조회: 환경변수 KALIGN_TRACE_SERIALS 에 시리얼(공백 구분)이 있으면 실서버로 조회해 화면을 남긴다
            string sers = Environment.GetEnvironmentVariable("KALIGN_TRACE_SERIALS");
            using (var pt = new FrmPartTrace(string.IsNullOrWhiteSpace(sers) ? "" : sers.Replace(' ', '\n')))
            {
                pt.StartPosition = FormStartPosition.CenterScreen;
                pt.Show();
                Pump(string.IsNullOrWhiteSpace(sers) ? 400 : 9000);
                Shot(pt, "07_part_trace"); pt.Close();
            }
            // 샘플 결과(합성 값, 서버 접속 없음)로 결과 화면을 남긴다
            using (var pt2 = new FrmPartTrace())
            {
                pt2.StartPosition = FormStartPosition.CenterScreen;
                pt2.Show(); Pump(300);
                pt2.ShowResults(SampleTrace(), new Dictionary<int, string> { { 1, "세타 MPI" }, { 2, "세타3 GDI" } });
                Pump(400); Shot(pt2, "07b_nc_serial_sample"); pt2.Close();
            }
        }

        private static List<KAlign.Core.Engine.PartResult> SampleTrace()
        {
            var applies = new List<KAlign.Core.Engine.ApplyEntry>();
            Func<string, string, string, DateTime, KAlign.Core.Engine.ApplyEntry> ap = (m, c, f, at) =>
                new KAlign.Core.Engine.ApplyEntry { Machine = m, CoordAfterSn = c, FeatureAfterSn = f, At = at, Event = "send" };
            DateTime d = new DateTime(2026, 11, 28, 6, 0, 0);
            foreach (string m in new[] { "OP40-03", "OP50-02", "OP60-05", "OP40-07" })
                applies.Add(ap(m, "HTH20M13D20261126WC00" + (m.Length + 10), "HTH20M13D20261126GC00" + (m.Length + 10), d.AddDays(-2)));
            applies.Add(ap("OP40-03", "HTH20M13D20261128WC0007", "HTH20M13D20261128GC0007", d.AddHours(1)));
            var list = new List<KAlign.Core.Engine.PartResult>();
            Func<string, string, int, string[], KAlign.Core.Engine.PartResult> mk = (sn, fsn, model, pts) =>
            {
                var r = new KAlign.Core.Engine.PartResult { Serial = sn };
                DateTime t = d.AddHours(2);
                foreach (string p in pts)
                {
                    int op, unit; KAlign.Core.Engine.PartTrace.ParsePoint(p, out op, out unit);
                    r.Passes.Add(new KAlign.Core.Engine.PassEvent { Plc = "HTH20-" + (op > 0 ? op.ToString() : "10") + "A", Point = p, Sn = sn, Fsn = fsn, At = t, Model = model, Op = op, Unit = unit });
                    t = t.AddMinutes(37);
                }
                r.Rows = KAlign.Core.Engine.PartTrace.Match(r.Passes, applies);
                return r;
            };
            list.Add(mk("261128232013", "WD0123", 2, new[] { "IN", "40A-3", "50B-2", "60A-5", "OUT" }));
            list.Add(mk("261128232014", "WD0124", 2, new[] { "IN", "40A-3", "50B-2", "60A-9", "OUT" }));
            list.Add(mk("261128232015", "", 1, new[] { "IN", "40A-7", "50B-2" }));
            list.Add(mk("261128232016", "", 2, new[] { "IN", "40A-4" }));
            list.Add(new KAlign.Core.Engine.PartResult { Serial = "261128999999" });
            return list;
        }

        /// <summary>실행 파일 위치에서 위로 올라가며 TestData 폴더를 찾는다(저장소를 어디에 두어도 동작).</summary>
        private static string FindTestData()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                string cand = Path.Combine(dir, "TestData");
                if (Directory.Exists(cand)) return cand;
                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
            }
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestData");
        }

        /// <summary>--demo 인자의 NC 가 Siemens 일 때 쓸 공정 번호(환경변수 KALIGN_DEMO_OP, 기본 50)</summary>
        private static string _demoOp { get { string e = Environment.GetEnvironmentVariable("KALIGN_DEMO_OP"); return string.IsNullOrEmpty(e) ? "50" : e; } }

        private static string T(string rel)
        {
            return Path.Combine(FindTestData(), rel);
        }

        private static void Demo(string[] args)
        {
            string cmm = args.Length > 2 ? args[2] : T("OP40_4_measure.txt");
            string coord = args.Length > 3 ? args[3] : T(@"F9\O7513_F9.NC");
            string feat = args.Length > 4 ? args[4] : T(@"F9\O7013_F9.NC");

            Shot(_f, "10_main_empty");

            // 썸네일 시험용 이미지 폴더 (임시 생성: <root>, <root>)
            string imgRoot = Path.Combine(Path.GetTempPath(), "K-align-dev-img");
            foreach (string sub in new[] { "01", "02" })
            {
                Directory.CreateDirectory(Path.Combine(imgRoot, sub));
                using (var bmp = new Bitmap(400, 300))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(sub == "01" ? Color.SteelBlue : Color.SeaGreen);
                    g.DrawString("T" + sub, new Font("Arial", 40), Brushes.White, 20, 20);
                    bmp.Save(Path.Combine(imgRoot, sub, "a.png"), ImageFormat.Png);
                }
            }

            // 1. 열기
            // 공정은 환경변수 KALIGN_DEMO_OP(40·50·60, 기본 40)로 정한다. Siemens 입력(OP50·OP60)을 열 때 지정한다.
            string demoOp = Environment.GetEnvironmentVariable("KALIGN_DEMO_OP"); if (string.IsNullOrEmpty(demoOp)) demoOp = "40";
            _f.OpenDialogHook = delegate(FrmOpen o) { o.SetValues(demoOp, "A", "1", cmm, coord, feat, imgRoot); };
            _f.MenuMain.btnOpen.PerformClick();
            Pump(300);
            _report.Add("after open: ops=" + AppEnv.Session.Ops.Count + " angles=" + AppEnv.Session.Angles.Count + " cmm=" + AppEnv.Session.Cmm.InOrder.Count);
            _f.ViewCMM.SelectFirst();
            Pump(200);
            Shot(_f, "11_main_loaded");

            // 2. 매칭 실행 (각도 보정 -> 리포트 모드로 전환)
            _f.MenuMain.btnMatching.PerformClick();
            Pump(400);
            _report.Add("mode report checked=" + _f.radioBtnMenuReport.Checked + " step=" + AppEnv.Session.ComputeStep);
            Shot(_f, "12_report_angle");

            // 3. 공정매칭
            _f.MenuReport.RunOperationMatching();
            Pump(400);
            _report.Add("after operation: step=" + AppEnv.Session.ComputeStep + " total=" + AppEnv.Session.Total + " ng=" + AppEnv.Session.Ng + " err=" + AppEnv.Session.Error
                        + " featureBtn=" + _f.MenuReport.btnFeatureMatching.Visible);
            _report.Add("report rows (all, after operation): " + _f.ViewReport.DevRowSummary(false));
            Shot(_f, "13_report_operation");
            // 3a. 형상 지도 (공정매칭 직후: NG/ERROR 가 있는 상태): 각 면에서 NG/ERROR 홀 위치와 판정을 캡처하고, 같은 값을 표 쪽 집계와 대조한다
            {
                var un = new List<HoleStatus>();
                List<HoleStatus> hs = HoleStatusBuilder.Build(AppEnv.Session, "전체", un);
                int hOk = 0, hNg = 0, hEr = 0; foreach (HoleStatus h in hs) { if (h.State == HoleState.Ok) hOk++; else if (h.State == HoleState.Ng) hNg++; else if (h.State == HoleState.Error) hEr++; }
                int iNg = 0, iEr = 0, iAll = 0;
                foreach (HoleStatus h in hs) foreach (ItemStatus i in h.Items) { iAll++; if (i.State == HoleState.Ng) iNg++; else if (i.State == HoleState.Error) iEr++; }
                foreach (HoleStatus h in un) foreach (ItemStatus i in h.Items) { iAll++; if (i.State == HoleState.Ng) iNg++; else if (i.State == HoleState.Error) iEr++; }
                _report.Add("holemap: available=" + HoleMapData.Available + " mappedHoles=" + hs.Count + " ok=" + hOk + " ng=" + hNg + " err=" + hEr + " unmapped=" + un.Count
                            + " | items=" + iAll + " ng=" + iNg + " err=" + iEr + " | session Total=" + AppEnv.Session.Total + " Ng=" + AppEnv.Session.Ng + " Error=" + AppEnv.Session.Error);
                using (var hf = new FrmHoleMap("전체") { StartPosition = FormStartPosition.Manual, Location = new Point(10, 10) })
                {
                    hf.Show(); Pump(500); Shot(hf, "13a_holemap"); _report.Add("holemap form: " + hf.DevSummary());
                    hf.DevMap.Fit(); hf.DevMap.Invalidate(); Pump(300); Shot(hf, "13a_holemap_fit");
                    hf.DevPickFace("BOTTOM"); Pump(400); hf.DevMap.Fit(); hf.DevMap.Invalidate(); Pump(300); Shot(hf, "13a_holemap_bottom");
                    hf.Close();
                }
            }

            using (var df = new FrmDevChart("전체") { StartPosition = FormStartPosition.Manual, Location = new Point(20, 20) })
            {
                df.Show(); Pump(300); Shot(df, "13b_devchart_items");
                df.DevSet(1, 0, false); Pump(300); Shot(df, "13c_devchart_groups");
                df.Close();
            }
            if (AppEnv.Session.NgGroups.Count > 0)
            {
                string g0 = AppEnv.Session.NgGroups[0];
                _f.MenuReport.comboBoxOperation.SelectedIndex = _f.MenuReport.comboBoxOperation.FindStringExact(g0);
                Pump(300);
                _report.Add("ng group " + g0 + " " + _f.ViewReport.DevRowSummary(true));
                Shot(_f, "13b_report_ng_group");
                _f.MenuReport.comboBoxOperation.SelectedIndex = 0;
                Pump(200);
            }

            // 4. 개별형상매칭
            if (_f.MenuReport.btnFeatureMatching.Visible)
            {
                _f.MenuReport.RunFeatureMatching();
                Pump(400);
                _report.Add("after feature: step=" + AppEnv.Session.ComputeStep + " total=" + AppEnv.Session.Total + " ng=" + AppEnv.Session.Ng + " err=" + AppEnv.Session.Error);
                Shot(_f, "14_report_feature");
            }

            // 4b. NG/ERROR 행 색 (공정매칭 직후 상태로 되돌릴 수 없으므로 개별매칭 후 상태에서 확인)
            _report.Add("report rows (after feature): " + _f.ViewReport.DevRowSummary(false));

            // 5. NC 비교
            _f.radioBtnMenuNC.Checked = true;
            Pump(500);
            _report.Add("nc mod coord lines=" + AppEnv.Session.ModCoordinateIndex.Count + " feature lines=" + AppEnv.Session.ModFeatureIndex.Count);
            Shot(_f, "15_nc_coord");
            _f.ViewNC.ScrollTo("N1001 (1ST");
            Pump(300);
            Shot(_f, "15b_nc_coord_changed");
            _f.MenuNC.comboBoxFilter.SelectedIndex = 1;
            Pump(500);
            Shot(_f, "16_nc_feature");
            _f.MenuNC.comboBoxFilter.SelectedIndex = 0;
            if (_f.MenuNC.comboBoxOperation.Items.Count > 3) { _f.MenuNC.comboBoxOperation.SelectedIndex = 3; Pump(300); Shot(_f, "17_nc_op_scroll"); }

            // 저장 항목 설정 대화상자 (표시만 확인하고 적용)
            using (var sr = new FrmSaveReport())
            {
                sr.StartPosition = FormStartPosition.CenterScreen;
                sr.Show(); Pump(300); Shot(sr, "18_save_report"); sr.ClickApply();
            }

            // 축 설정 대화상자: 선택/중복 경고/저장
            using (var ax = new FrmAxisSetting())
            {
                ax.StartPosition = FormStartPosition.CenterScreen;
                ax.Show(); Pump(200);
                ax.DevSelectGroup("N1102");
                Shot(ax, "22_axis_loaded");
                AppEnv.HeadlessMessages.Clear();
                ax.DevSetX("Y");            // Y 와 중복
                ax.DevApply();
                _report.Add("axis duplicate message: " + string.Join(" | ", AppEnv.HeadlessMessages.ToArray()));
                AppEnv.HeadlessMessages.Clear();
                ax.DevSetX("Z");            // 원래 값(Z,Y,X,False,False,True)으로 다시 쓴다
                ax.DevApply();
                _report.Add("axis written: [40] N1102 = " + AppEnv.Config.Get("40", "N1102", "?"));
            }
            // 열기 대화상자: 빈 경로 검증 메시지
            using (var fo = new FrmOpen())
            {
                fo.Show(); Pump(150);
                AppEnv.HeadlessMessages.Clear();
                bool ok = fo.DevOkResult();
                _report.Add("open empty ok=" + ok + " msg=" + string.Join(" | ", AppEnv.HeadlessMessages.ToArray()));
                AppEnv.HeadlessMessages.Clear();
            }

            // 5b. 시뮬레이션 검증: 브라우저는 열지 않고(Headless) 화면 파일만 만든다
            {
                // 데모는 열기 대화상자를 거치지 않으므로 공정·열·호기를 직접 지정한다(실제로는 열기 때 채워진다)
                // 인자로 받은 NC 가 Siemens(P_G541 형식)이면 공정 50, 아니면 Fanuc 공정 40 으로 본다
                if (AppEnv.Session.IsFanuc) { AppEnv.Session.LineNumber = "40"; AppEnv.Session.LineName = "40A"; AppEnv.Session.UnitNumber = "2"; }
                else { AppEnv.Session.LineNumber = _demoOp; AppEnv.Session.LineName = _demoOp + "A"; AppEnv.Session.UnitNumber = "1"; }
                SimulationLauncher.Result sim = SimulationLauncher.Open(AppEnv.Session);
                bool injected = false, hasNc = false;
                if (sim.Ok && File.Exists(sim.Path))
                {
                    string h = File.ReadAllText(sim.Path);
                    injected = h.Contains("window.KSIM_PAYLOAD={") && h.Contains(AppEnv.Session.IsFanuc ? "\"controller\":\"fanuc\"" : "\"controller\":\"siemens\"");
                    hasNc = h.Contains(AppEnv.Session.IsFanuc ? "G541" : "P_G541") && h.Contains("\"after\":{\"c\":\"");
                }
                _report.Add("simulation root='" + SimulationLauncher.ProgramRoot + "' line=" + AppEnv.Session.LineNumber + "/" + AppEnv.Session.LineName + "/" + AppEnv.Session.UnitNumber);
                _report.Add("simulation ok=" + sim.Ok + " path=" + sim.Path + " payload=" + injected + " nc=" + hasNc + " programs=" + sim.HasPrograms + " msg=" + sim.Message);
                _f.MenuNC.RunSimulate();
                _report.Add("simulation button log ok");
            }

            // 6. 저장 -> 장비전송
            _f.MenuNC.RunSave();
            Pump(500);
            _report.Add("saved=" + AppEnv.Session.IsSaved + " coord=" + AppEnv.Session.LastSavedCoordinatePath + " feat=" + AppEnv.Session.LastSavedFeaturePath
                        + " mode send checked=" + _f.radioBtnMenuSend.Checked);
            Shot(_f, "19_send");

            // 7. 전송(준비 중 상태)
            var t = _f.ViewSend.SendAsync();
            Pump(300);
            Shot(_f, "20_send_running");
            while (!t.IsCompleted) Pump(100);
            Pump(300);
            Shot(_f, "21_send_done");

            // 8. 최종 측정 전송(보정 없이 지금 측정 결과만 서버로). 서버가 꺼져 있으면 사유 문구만 확인한다.
            _f.radioBtnMenuMain.Checked = true; Pump(200);
            _f.MenuMain.RunFinalSend();
            Pump(400);
            _report.Add("final send: mode send checked=" + _f.radioBtnMenuSend.Checked + " finalMode=" + AppEnv.Session.FinalSendMode);
            Shot(_f, "22_final_send_screen");
            var t2 = _f.ViewSend.SendAsync();
            while (!t2.IsCompleted) Pump(100);
            Pump(300);
            Shot(_f, "23_final_send_done");
            _report.Add("final send status: " + _f.ViewSend.richTextBoxStatus.Text.Replace(Environment.NewLine, " | "));

            _report.Add("messageboxes: " + string.Join(" | ", AppEnv.HeadlessMessages.ToArray()));
        }
    }
}
