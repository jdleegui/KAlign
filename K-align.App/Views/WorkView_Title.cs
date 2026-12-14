using System;
using System.Drawing;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>작업 영역 상단 띠: 현재 화면 이름, 메인 서브뷰 선택, 이전/다음 버튼</summary>
    internal class WorkView_Title : UserControl
    {
        public eMode CurrentMode = eMode.eMain;
        public event Action onSendDevice;
        public event Action onDevChart;
        public event Action<object, eViewMode> onViewModeChanged;

        private readonly Label labelCaption;
        private readonly MenuRadioButton radioBtnMainMenuCMMData;
        private readonly MenuRadioButton radioBtnMainMenuNCData;
        private readonly MenuRadioButton radioBtnMainMenuResult;
        internal readonly RoundButton btnPrev;
        internal readonly RoundButton btnNext;
        internal readonly RoundButton btnDevChart;

        public WorkView_Title()
        {
            SuspendLayout();
            Size = new Size(825, 58);
            BackColor = Color.White;
            ForeColor = ThemeColors.crText;
            Font = UiKit.Body;
            SetStyle(ControlStyles.ResizeRedraw, true);

            labelCaption = new Label
            {
                AutoSize = true, Text = "", Location = new Point(18, 17), Font = UiKit.Title, ForeColor = ThemeColors.crText, BackColor = Color.Transparent
            };
            radioBtnMainMenuCMMData = MakeRadio("측정 데이터", IconKind.List);
            radioBtnMainMenuNCData = MakeRadio("NC 데이터", IconKind.Code);
            radioBtnMainMenuResult = MakeRadio("비교 결과", IconKind.Chart);
            radioBtnMainMenuCMMData.CheckedChanged += delegate { if (radioBtnMainMenuCMMData.Checked) changeMainViewMenu(eViewMode.eViewMainCMMData); };
            radioBtnMainMenuNCData.CheckedChanged += delegate { if (radioBtnMainMenuNCData.Checked) changeMainViewMenu(eViewMode.eViewMainNCData); };
            radioBtnMainMenuResult.CheckedChanged += delegate { if (radioBtnMainMenuResult.Checked) changeMainViewMenu(eViewMode.eViewMainResult); };

            btnPrev = new RoundButton { Text = "이전", Size = new Size(110, 38), Kind = ButtonKind.Secondary, Icon = IconKind.ArrowLeft };
            btnNext = new RoundButton { Text = "다음", Size = new Size(140, 38), Kind = ButtonKind.Primary, Icon = IconKind.ArrowRight, IconRight = true, Font = UiKit.Bold };
            btnDevChart = new RoundButton { Text = "편차 그래프", Size = new Size(134, 38), Kind = ButtonKind.Secondary, Icon = IconKind.Chart, Visible = false };
            btnDevChart.Click += delegate { Action h = onDevChart; if (h != null) h(); };
            btnNext.Click += btnNext_Click;
            btnPrev.Click += btnPrev_Click;

            Controls.Add(radioBtnMainMenuResult);
            Controls.Add(radioBtnMainMenuNCData);
            Controls.Add(radioBtnMainMenuCMMData);
            Controls.Add(btnDevChart);
            Controls.Add(btnNext);
            Controls.Add(btnPrev);
            Controls.Add(labelCaption);
            Resize += WorkView_Title_Resize;
            Load += delegate { radioBtnMainMenuCMMData.Checked = true; };
            ResumeLayout(false);
            LayoutItems();
        }

        private static MenuRadioButton MakeRadio(string text, IconKind icon)
        {
            return new MenuRadioButton { Text = text, Icon = icon, Variant = TabVariant.Segment, Size = new Size(132, 36), Font = UiKit.Bold };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(ThemeColors.crBorder)) e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }

        public void updateControl(eMode mode)
        {
            CurrentMode = mode;
            btnDevChart.Visible = mode == eMode.eReport;
            switch (mode)
            {
                case eMode.eMain:
                    labelCaption.Text = "보기";
                    btnPrev.Visible = false;
                    SetNext("비교 리포트", true);
                    radioBtnMainMenuCMMData.Visible = true;
                    radioBtnMainMenuNCData.Visible = true;
                    radioBtnMainMenuResult.Visible = false;
                    break;
                case eMode.eReport:
                    labelCaption.Text = "오차 비교";
                    btnPrev.Visible = true;
                    btnPrev.Text = "메인";
                    SetNext("NC 비교", true);
                    HideSubRadios();
                    break;
                case eMode.eNC:
                    labelCaption.Text = "NC 데이터 오차 보정 비교";
                    btnPrev.Visible = true;
                    btnPrev.Text = "비교 리포트";
                    SetNext("장비 전송", true);
                    HideSubRadios();
                    break;
                case eMode.eSend:
                    btnPrev.Visible = false;
                    labelCaption.Text = "장비 전송";
                    SetNext("장비 전송", false);
                    HideSubRadios();
                    break;
            }
            LayoutItems();
        }

        private void SetNext(string text, bool arrow)
        {
            btnNext.Text = text;
            btnNext.Icon = arrow ? IconKind.ArrowRight : IconKind.Send;
            btnNext.IconRight = arrow;
            btnNext.Width = Math.Max(130, TextRenderer.MeasureText(text, btnNext.Font).Width + 70);
        }

        private void HideSubRadios()
        {
            radioBtnMainMenuCMMData.Visible = false;
            radioBtnMainMenuNCData.Visible = false;
            radioBtnMainMenuResult.Visible = false;
        }

        private void LayoutItems()
        {
            if (labelCaption == null) return;
            int top = (ClientSize.Height - 36) / 2;
            labelCaption.Top = (ClientSize.Height - labelCaption.Height) / 2;
            int x = labelCaption.Right + 18;
            foreach (MenuRadioButton r in new[] { radioBtnMainMenuCMMData, radioBtnMainMenuNCData, radioBtnMainMenuResult })
            {
                r.Location = new Point(x, top);
                x += r.Width + 8;
            }
            btnNext.Location = new Point(ClientSize.Width - btnNext.Width - 14, (ClientSize.Height - btnNext.Height) / 2);
            btnPrev.Location = new Point(btnNext.Left - btnPrev.Width - 8, (ClientSize.Height - btnPrev.Height) / 2);
            btnDevChart.Location = new Point((btnPrev.Visible ? btnPrev.Left : btnNext.Left) - btnDevChart.Width - 8, (ClientSize.Height - btnDevChart.Height) / 2);
        }

        private void WorkView_Title_Resize(object sender, EventArgs e)
        {
            LayoutItems();
        }

        private void btnPrev_Click(object sender, EventArgs e)
        {
            if (CurrentMode != eMode.eMain) GlobalEvents.RaiseModeChanged(this, CurrentMode - 1);
        }

        private void btnNext_Click(object sender, EventArgs e)
        {
            if (CurrentMode < eMode.eSend) GlobalEvents.RaiseModeChanged(this, CurrentMode + 1);
            else { Action h = onSendDevice; if (h != null) h(); }
        }

        private void changeMainViewMenu(eViewMode mode)
        {
            Action<object, eViewMode> h = onViewModeChanged;
            if (h != null) h(this, mode);
        }

        public void SetCheckMainViewMenu(eViewMode mode)
        {
            switch (mode)
            {
                case eViewMode.eViewMainCMMData:
                    if (radioBtnMainMenuCMMData.Checked) changeMainViewMenu(mode); else radioBtnMainMenuCMMData.Checked = true;
                    break;
                case eViewMode.eViewMainNCData:
                    if (radioBtnMainMenuNCData.Checked) changeMainViewMenu(mode); else radioBtnMainMenuNCData.Checked = true;
                    break;
                case eViewMode.eViewMainResult:
                    if (radioBtnMainMenuResult.Checked) changeMainViewMenu(mode); else radioBtnMainMenuResult.Checked = true;
                    break;
            }
        }
    }
}
