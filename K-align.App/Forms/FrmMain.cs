using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>메인 창: 상단 남색 띠(로고 + 탭) / 좌측 메뉴 카드 / 우측 작업 카드 / 하단 출력창 카드</summary>
    internal class FrmMain : Form
    {
        private WorkMenu_Main workMenuMain;
        private WorkMenu_Report workMenuReport;
        private WorkMenu_NC workMenuNC;
        private WorkMenu_Send workMenuSend;
        private WorkView_Title workViewTitle;
        private WorkView_MainCMMData workViewMainCMMData;
        private WorkView_MainNCData workViewMainNCData;
        private WorkView_MainResult workViewMainResult;
        private WorkView_Report workViewReport;
        private WorkView_NC workViewNC;
        private WorkView_Send workViewSend;
        private readonly ContextMenuStrip cms = new ContextMenuStrip();

        internal readonly MenuRadioButton radioBtnMenuMain;
        internal readonly MenuRadioButton radioBtnMenuReport;
        internal readonly MenuRadioButton radioBtnMenuNC;
        internal readonly MenuRadioButton radioBtnMenuSend;
        private readonly HeaderBar header;
        private readonly Panel body;
        private readonly ColorSplitContainer splitContainerMain;
        private readonly ColorSplitContainer splitContainerWork;
        internal readonly TextBox textBoxOutput;
        private readonly RoundButton btnOpenAxisFrm;
        private readonly RoundButton btnPartTrace;

        internal WorkMenu_Main MenuMain { get { return workMenuMain; } }
        internal WorkMenu_Report MenuReport { get { return workMenuReport; } }
        internal WorkMenu_NC MenuNC { get { return workMenuNC; } }
        internal WorkMenu_Send MenuSend { get { return workMenuSend; } }
        internal WorkView_Report ViewReport { get { return workViewReport; } }
        internal WorkView_NC ViewNC { get { return workViewNC; } }
        internal WorkView_Send ViewSend { get { return workViewSend; } }
        internal WorkView_MainCMMData ViewCMM { get { return workViewMainCMMData; } }

        /// <summary>FrmOpen 대신 값을 채워 주는 개발용 훅(null 이면 실제 대화상자를 연다)</summary>
        internal Action<FrmOpen> OpenDialogHook;

        public FrmMain()
        {
            AutoScaleMode = AutoScaleMode.None;
            Font = UiKit.Body;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(1280, wa.Width - 24), Math.Min(800, wa.Height - 52));
            MinimumSize = new Size(Math.Min(940, wa.Width), Math.Min(600, wa.Height));
            StartPosition = FormStartPosition.CenterScreen;
            Text = "K-align - 3D 보정 NC 시스템";
            Icon = UiKit.AppIcon;
            BackColor = ThemeColors.crBackgroundMainForm;
            SuspendLayout();

            // ---------- 상단 띠
            header = new HeaderBar { Dock = DockStyle.Top, Height = 64, Title = "K-align", Subtitle = "3D 측정 기반 NC 보정" };
            radioBtnMenuMain = MakeMenuRadio("메인", IconKind.Dashboard);
            radioBtnMenuReport = MakeMenuRadio("비교 리포트", IconKind.Chart);
            radioBtnMenuNC = MakeMenuRadio("NC 비교", IconKind.Code);
            radioBtnMenuSend = MakeMenuRadio("장비전송", IconKind.Send);
            radioBtnMenuMain.Location = new Point(250, 12);
            radioBtnMenuReport.Location = new Point(250 + 148, 12);
            radioBtnMenuNC.Location = new Point(250 + 148 * 2, 12);
            radioBtnMenuSend.Location = new Point(250 + 148 * 3, 12);

            btnOpenAxisFrm = new RoundButton
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right, Kind = ButtonKind.Ghost, Icon = IconKind.Gear,
                Size = new Size(150, 38), Text = "좌표계 설정"
            };
            btnOpenAxisFrm.Click += btnOpenAxisFrm_Click;
            btnPartTrace = new RoundButton
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right, Kind = ButtonKind.Ghost, Icon = IconKind.List,
                Size = new Size(150, 38), Text = "NC 시리얼 조회"
            };
            btnPartTrace.Click += delegate { using (var f = new FrmPartTrace()) f.ShowDialog(this); };
            header.Controls.Add(radioBtnMenuMain);
            header.Controls.Add(radioBtnMenuReport);
            header.Controls.Add(radioBtnMenuNC);
            header.Controls.Add(radioBtnMenuSend);
            header.Controls.Add(btnOpenAxisFrm);
            header.Controls.Add(btnPartTrace);
            header.Resize += delegate { btnOpenAxisFrm.Location = new Point(header.ClientSize.Width - btnOpenAxisFrm.Width - 16, (header.Height - btnOpenAxisFrm.Height) / 2); btnPartTrace.Location = new Point(btnOpenAxisFrm.Left - btnPartTrace.Width - 8, btnOpenAxisFrm.Top); };

            // ---------- 본문
            body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 14, 14, 14), BackColor = ThemeColors.crBackgroundMainForm };
            splitContainerMain = new ColorSplitContainer
            {
                Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 12,
                BackColor = ThemeColors.crBackgroundMainForm, SplitterColor = ThemeColors.crBackgroundMainForm
            };
            splitContainerWork = new ColorSplitContainer
            {
                Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 12,
                BackColor = ThemeColors.crBackgroundMainForm, SplitterColor = ThemeColors.crBackgroundMainForm
            };
            // 각 칸을 1px 테두리가 있는 카드로 보이게 한다
            foreach (Panel p in new[] { splitContainerWork.Panel1, splitContainerWork.Panel2, splitContainerMain.Panel2 })
            {
                p.BackColor = ThemeColors.crBorder;
                p.Padding = new Padding(1);
            }
            splitContainerMain.Panel1.BackColor = ThemeColors.crBackgroundMainForm;

            textBoxOutput = new TextBox
            {
                BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = false,
                BackColor = Color.White, ForeColor = ThemeColors.crText, Font = UiKit.Body
            };
            var outputWrap = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(14, 8, 6, 8) };
            outputWrap.Controls.Add(textBoxOutput);
            var outputHeader = new CardHeader { Text = "출력", Icon = IconKind.Terminal, Height = 38 };
            splitContainerMain.Panel2.Controls.Add(outputWrap);
            splitContainerMain.Panel2.Controls.Add(outputHeader);
            splitContainerMain.Panel1.Controls.Add(splitContainerWork);
            body.Controls.Add(splitContainerMain);

            Controls.Add(body);
            Controls.Add(header);
            ResumeLayout(false);
            Load += FrmMain_Load;
        }

        private MenuRadioButton MakeMenuRadio(string text, IconKind icon)
        {
            var r = new MenuRadioButton { Text = text, Icon = icon, Variant = TabVariant.Header, Size = new Size(140, 40) };
            r.CheckedChanged += radioBtnMenu_CheckedChanged;
            return r;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UiKit.StyleTitleBar(this, ThemeColors.crHeaderLeft, Color.White);
        }

        private void FrmMain_Load(object sender, EventArgs e)
        {
            initControls();
            radioBtnMenuMain.Checked = true;
            var undo = new ToolStripMenuItem("실행 취소", null, delegate { textBoxOutput.Undo(); });
            var cut = new ToolStripMenuItem("잘라내기", null, delegate { textBoxOutput.Cut(); });
            var copy = new ToolStripMenuItem("복사", null, delegate { textBoxOutput.Copy(); });
            var paste = new ToolStripMenuItem("붙여넣기", null, delegate { textBoxOutput.Paste(); });
            var save = new ToolStripMenuItem("저장", null, onSaveText);
            cms.Items.AddRange(new ToolStripItem[] { undo, new ToolStripSeparator(), cut, copy, paste, new ToolStripSeparator(), save });
            textBoxOutput.ContextMenuStrip = cms;
            Text = Text + AppEnv.VersionSuffix();
        }

        private void initControls()
        {
            try
            {
                splitContainerMain.Panel1MinSize = 240;
                splitContainerMain.Panel2MinSize = 70;
                splitContainerMain.FixedPanel = FixedPanel.Panel2;
                splitContainerMain.SplitterDistance = Math.Max(240, splitContainerMain.Height - 170 - splitContainerMain.SplitterWidth);
                splitContainerWork.Panel1MinSize = 250;
                splitContainerWork.FixedPanel = FixedPanel.Panel1;
                splitContainerWork.SplitterDistance = 284;
            }
            catch (InvalidOperationException) { }
            OutputLog.AttachTextBox(textBoxOutput);
            InitWorkMenus();
            InitWorkView();
        }

        private void InitWorkMenus()
        {
            workMenuMain = new WorkMenu_Main();
            workMenuMain.onOpenedData += WorkMenuMain_onOpenedData;
            workMenuReport = new WorkMenu_Report();
            workMenuNC = new WorkMenu_NC();
            workMenuSend = new WorkMenu_Send();
            splitContainerWork.Panel1.Controls.Add(workMenuMain);
            splitContainerWork.Panel1.Controls.Add(workMenuReport);
            splitContainerWork.Panel1.Controls.Add(workMenuNC);
            splitContainerWork.Panel1.Controls.Add(workMenuSend);
        }

        private void InitWorkView()
        {
            workViewMainCMMData = new WorkView_MainCMMData { Dock = DockStyle.Fill };
            workViewMainNCData = new WorkView_MainNCData { Dock = DockStyle.Fill };
            workViewMainResult = new WorkView_MainResult { Dock = DockStyle.Fill };
            workViewReport = new WorkView_Report { Dock = DockStyle.Fill };
            workViewReport.onChangedGroupViewReport += WorkView_Report_onChangedGroupViewReport;
            workViewNC = new WorkView_NC { Dock = DockStyle.Fill };
            workViewSend = new WorkView_Send { Dock = DockStyle.Fill };
            workViewTitle = new WorkView_Title { Dock = DockStyle.Top };
            workViewTitle.onSendDevice += WorkView_Title_onSendDevice;
            workViewTitle.onDevChart += delegate { workViewReport.ShowDevChart(); };
            workViewTitle.onViewModeChanged += WorkView_Title_onViewModeChanged;

            splitContainerWork.Panel2.Controls.Add(workViewMainCMMData);
            splitContainerWork.Panel2.Controls.Add(workViewMainNCData);
            splitContainerWork.Panel2.Controls.Add(workViewMainResult);
            splitContainerWork.Panel2.Controls.Add(workViewReport);
            splitContainerWork.Panel2.Controls.Add(workViewNC);
            splitContainerWork.Panel2.Controls.Add(workViewSend);
            splitContainerWork.Panel2.Controls.Add(workViewTitle);

            GlobalEvents.OnModeChanged += OnGlobalModeChanged;
            workMenuReport.onReportMenuChangedEvent += workMenuReport_onReportMenuChanged;
            workMenuNC.onNCMenuChangedEvent += workMenuNC_onNCMenuChanged;
            workMenuSend.onSendMenuEvent += workMenuSend_onSendMenuEvent;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            GlobalEvents.OnModeChanged -= OnGlobalModeChanged;
            base.OnFormClosed(e);
        }

        // ------------------------------------------------------------------ 모드/뷰 전환
        private void WorkView_Title_onSendDevice()
        {
            Msg.Show("send device : 개발 진행 중");
        }

        private void OnGlobalModeChanged(object sender, eMode newMode)
        {
            switch (newMode)
            {
                case eMode.eMain: radioBtnMenuMain.Checked = true; break;
                case eMode.eReport: radioBtnMenuReport.Checked = true; break;
                case eMode.eNC: radioBtnMenuNC.Checked = true; break;
                case eMode.eSend: radioBtnMenuSend.Checked = true; break;
            }
        }

        private void WorkView_Title_onViewModeChanged(object sender, eViewMode mode)
        {
            workViewMainCMMData.Visible = mode == eViewMode.eViewMainCMMData;
            workViewMainNCData.Visible = mode == eViewMode.eViewMainNCData;
            workViewMainResult.Visible = mode == eViewMode.eViewMainResult;
            workViewReport.Visible = mode == eViewMode.eViewReport;
            workViewNC.Visible = mode == eViewMode.eViewNC;
            workViewSend.Visible = mode == eViewMode.eViewSend;
        }

        private void updateWorkView()
        {
            if (radioBtnMenuMain.Checked)
            {
                workViewTitle.updateControl(eMode.eMain);
                workViewTitle.SetCheckMainViewMenu(eViewMode.eViewMainCMMData);
            }
            else if (radioBtnMenuReport.Checked)
            {
                workViewTitle.updateControl(eMode.eReport);
                WorkView_Title_onViewModeChanged(null, eViewMode.eViewReport);
            }
            else if (radioBtnMenuNC.Checked)
            {
                workViewTitle.updateControl(eMode.eNC);
                WorkView_Title_onViewModeChanged(null, eViewMode.eViewNC);
            }
            else
            {
                workViewTitle.updateControl(eMode.eSend);
                WorkView_Title_onViewModeChanged(null, eViewMode.eViewSend);
            }
        }

        private void updateWorkMenu()
        {
            workMenuMain.Visible = radioBtnMenuMain.Checked;
            workMenuReport.Visible = radioBtnMenuReport.Checked;
            workMenuNC.Visible = radioBtnMenuNC.Checked;
            // 위 3개가 아니면 else 분기(장비전송)
            workMenuSend.Visible = !(radioBtnMenuMain.Checked || radioBtnMenuReport.Checked || radioBtnMenuNC.Checked);
        }

        private void radioBtnMenu_CheckedChanged(object sender, EventArgs e)
        {
            var r = sender as MenuRadioButton;
            if (r != null && r.Checked) updataAll();
        }

        private void updataAll()
        {
            if (workMenuMain == null) return;
            updateWorkMenu();
            updateWorkView();
        }

        // ------------------------------------------------------------------ 핸들러
        private void btnOpenAxisFrm_Click(object sender, EventArgs e)
        {
            using (var f = new FrmAxisSetting()) f.ShowDialog(this);
        }

        private void WorkMenuMain_onOpenedData()
        {
            var f = new FrmOpen();
            bool ok;
            if (OpenDialogHook != null)
            {
                OpenDialogHook(f);
                f.ClickOk();
                ok = f.DialogResult == DialogResult.OK;
            }
            else ok = f.ShowDialog(this) == DialogResult.OK;

            if (ok)
            {
                // 데이터를 열 때마다 새 세션으로 시작한다(원본의 정적 상태 초기화에 해당)
                var s = AppEnv.NewSession();
                AppEnv.Session = s;
                s.LineNumber = f.SelectedOperationName;
                s.LineName = s.LineNumber + f.SelectedColumn;
                s.UnitNumber = f.SelectedMachineNo;
                s.LoadCmm(f.SelectedCMMDataFilePath);
                s.LoadTranslation(f.SelectedCoordinateFilePath, f.SelectedFeatureFilePath, AppEnv.HoleChartPath);
                AppEnv.OpenedImageFolder = f.SelectedImageFilePath;
            }
            workViewMainNCData.UpdateViewerContents();
            workViewMainCMMData.UpdateViewerContents();
        }

        public void workMenuReport_onReportMenuChanged(object sender, WorkMenu_Report.ReportMemuChangedEventArgs e)
        {
            workViewReport.onReportMenuChanged(sender, e);
        }

        public void workMenuSend_onSendMenuEvent(object sender, EventArgs e)
        {
            workViewSend.onSend(sender, e);
        }

        public void workMenuNC_onNCMenuChanged(object sender, WorkMenu_NC.NCMemuChangedEventArgs e)
        {
            workViewNC.onNCMenuChanged(sender, e);
        }

        public void WorkView_Report_onChangedGroupViewReport(string groupName)
        {
            workMenuReport.WorkView_Report_onChangedGroupViewReport(groupName);
        }

        private void onSaveText(object sender, EventArgs e)
        {
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "Text File (*.txt)|*.txt|All Files (*.*)|*.*";
                dlg.FileName = "text.txt";
                if (dlg.ShowDialog() == DialogResult.OK)
                    File.WriteAllText(dlg.FileName, textBoxOutput.Text, Encoding.UTF8);
            }
        }
    }
}
