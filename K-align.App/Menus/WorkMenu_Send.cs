using System;
using System.Drawing;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>장비전송 모드 좌측 메뉴: 전송 정보 요약과 전송 버튼</summary>
    internal class WorkMenu_Send : UserControl
    {
        public event EventHandler onSendMenuEvent;

        private readonly CardHeader headerCard;
        private readonly Label labelName, labelNameValue;
        private readonly Label labelAddress, labelAddressValue;
        private readonly Label labelTranslationResult, labelTranslationResultValue;
        private readonly Label labelCMMFile, labelCMMFileValue;
        internal readonly RoundButton btnSend;

        public WorkMenu_Send()
        {
            SuspendLayout();
            Size = new Size(324, 643);
            BackColor = Color.White;
            Dock = DockStyle.Fill;
            Padding = new Padding(0);
            Font = UiKit.Body;

            headerCard = new CardHeader { Text = "장비", Icon = IconKind.Send };
            labelName = UiKit.MakeLabel("보정 공정", true);
            labelNameValue = MakeValue();
            labelAddress = UiKit.MakeLabel("전송 경로", true);
            labelAddressValue = MakeValue();
            labelTranslationResult = UiKit.MakeLabel("보정 결과", true);
            labelTranslationResultValue = MakeValue();
            labelCMMFile = UiKit.MakeLabel("측정 파일", true);
            labelCMMFileValue = MakeValue();

            btnSend = new RoundButton { Text = "전송하기", Size = new Size(175, 46), Icon = IconKind.Send, Kind = ButtonKind.Primary, Font = UiKit.Bold };
            btnSend.Click += btnSend_Click;

            Controls.Add(btnSend);
            foreach (Label l in new[] { labelCMMFileValue, labelCMMFile, labelTranslationResultValue, labelTranslationResult, labelAddressValue, labelAddress, labelNameValue, labelName })
                Controls.Add(l);
            Controls.Add(headerCard);
            Resize += delegate { DoLayout(); };
            // 원본은 UserControl 이 아니라 labelAddress 의 VisibleChanged 에 연결되어 있다
            labelAddress.VisibleChanged += labelAddress_VisibleChanged;
            ResumeLayout(false);
            DoLayout();
        }

        private static Label MakeValue()
        {
            return new Label { Text = "-", AutoSize = false, Height = 40, Font = UiKit.Bold, ForeColor = ThemeColors.crText, BackColor = Color.Transparent };
        }

        private void DoLayout()
        {
            const int m = 16;
            int w = Math.Max(0, ClientSize.Width - m * 2);
            int y = headerCard.Bottom + 18;
            foreach (var pair in new[] { new[] { labelName, labelNameValue }, new[] { labelAddress, labelAddressValue }, new[] { labelTranslationResult, labelTranslationResultValue }, new[] { labelCMMFile, labelCMMFileValue } })
            {
                pair[0].Location = new Point(m, y);
                pair[1].SetBounds(m, pair[0].Bottom + 2, w, 40);
                y = pair[1].Bottom + 8;
            }
            btnSend.SetBounds(m, ClientSize.Height - 46 - 14, w, 46);
        }

        private void labelAddress_VisibleChanged(object sender, EventArgs e)
        {
            if (labelAddress.Visible) updateUI();
        }

        internal void updateUI()
        {
            var s = AppEnv.Session;
            if (string.IsNullOrEmpty(s.LineName) || string.IsNullOrEmpty(s.UnitNumber))
            {
                labelNameValue.Text = ""; labelAddressValue.Text = "";
                labelTranslationResultValue.Text = ""; labelCMMFileValue.Text = "";
                return;
            }
            labelNameValue.Text = "0" + s.LineName + "-" + s.UnitNumber;
            var sv = KAlign.Core.Server.ServerConfig.From(AppEnv.Config, AppEnv.DataDir);
            var tc = KAlign.Core.Transfer.TransferConfig.From(AppEnv.Config, AppEnv.DataDir);
            string mach = (tc.FolderEnabled ? "설비 폴더 " : "") + (tc.FocasEnabled ? "FOCAS " : "");
            string server = sv.Enabled ? "서버 " + sv.HostAndPort : "서버 꺼짐";
            labelAddressValue.Text = s.FinalSendMode ? server : tc.ArchiveRoot + (mach.Length > 0 ? "  + " + mach.Trim() : "  (보관만)") + "  / " + server;
            if (s.FinalSendMode)
            {
                labelTranslationResultValue.Text = "전체 : " + s.MapTotal + ", 성공 : " + (s.MapTotal - s.OrgNg) + ", 실패 : " + s.OrgNg;
                btnSend.Text = "최종 측정 파일 전송하기";
            }
            else
            {
                labelTranslationResultValue.Text = "전체 : " + s.Total + ", 성공 : " + (s.Total - (s.Ng + s.Error)) + ", 실패 : " + (s.Ng + s.Error);
                btnSend.Text = "전송하기";
            }
            labelCMMFileValue.Text = s.CmmCopyPath;
        }

        internal void RunSend() { btnSend_Click(null, null); }

        private void btnSend_Click(object sender, EventArgs e)
        {
            var s = AppEnv.Session;
            if (s.FinalSendMode)
            {
                // 최종 측정 전송은 보정·저장 없이 서버에만 보낸다
                EventHandler fh = onSendMenuEvent;
                if (fh != null) fh(this, EventArgs.Empty);
                return;
            }
            if (s.ComputeStep == 0)
            {
                Msg.Show("계산된 항목이 없어 전송할 수 없습니다.");
                return;
            }
            if (!s.IsSaved)
            {
                Msg.Show("보정값이 적용된 NC 파일을 저장하지 않아 전송할 수 없습니다.");
                return;
            }
            EventHandler h = onSendMenuEvent;
            if (h != null) h(this, EventArgs.Empty);
        }
    }
}
