using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>작업 공정 설정 대화상자: 공정/열/가공기 선택과 데이터 파일 경로 지정</summary>
    internal class FrmOpen : Form
    {
        private readonly ComboBox comboBoxOperationName, comboBoxColumn, comboBoxMachineNo;
        private readonly TextBox textBoxCMMDataPathName, textBoxCoordinatePathName, textBoxFeaturePathName, textBoxImagePathName;
        private readonly RoundButton btnOK, btnCancel;

        public string SelectedCMMDataFilePath { get { return textBoxCMMDataPathName.Text; } }
        public string SelectedImageFilePath { get { return textBoxImagePathName.Text; } }
        public string SelectedCoordinateFilePath { get { return textBoxCoordinatePathName.Text; } }
        public string SelectedFeatureFilePath { get { return textBoxFeaturePathName.Text; } }
        public string SelectedOperationName { get { return comboBoxOperationName.Text; } }
        public string SelectedColumn { get { return comboBoxColumn.Text; } }
        public string SelectedMachineNo { get { return comboBoxMachineNo.Text; } }

        public FrmOpen()
        {
            Font = UiKit.Body;
            AutoScaleMode = AutoScaleMode.None;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(900, wa.Width - 20), Math.Min(590, wa.Height - 60));
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "작업 공정 설정";
            Icon = UiKit.AppIcon;
            ShowInTaskbar = false;
            BackColor = ThemeColors.crBackgroundMainForm;

            int W = ClientSize.Width, m = 18, cw = W - m * 2;

            // ---- 공정 설정 카드
            var cardOp = new SectionBox { Caption = "작업 공정", Location = new Point(m, m), Size = new Size(cw, 92) };
            comboBoxOperationName = MakeCombo(new[] { "40", "50", "60" });
            comboBoxColumn = MakeCombo(new[] { "A", "B" });
            comboBoxMachineNo = MakeCombo(null);
            for (int i = 1; i <= 10; i++) comboBoxMachineNo.Items.Add(i.ToString());
            PlaceField(cardOp, "공정 번호", comboBoxOperationName, 16, 150);
            PlaceField(cardOp, "열", comboBoxColumn, 16 + 170, 110);
            PlaceField(cardOp, "가공기 번호", comboBoxMachineNo, 16 + 170 + 130, 130);

            // ---- 측정 데이터 카드
            var cardCmm = new SectionBox { Caption = "측정 데이터", Location = new Point(m, cardOp.Bottom + 12), Size = new Size(cw, 92) };
            textBoxCMMDataPathName = MakeFileRow(cardCmm, "측정 데이터 파일", 16, delegate { openFileDialog(textBoxCMMDataPathName, "측정 데이터 파일 열기", "Text files (*.txt)|*.txt|All files (*.*)|*.*"); });

            // ---- 보정 데이터 카드
            var cardNc = new SectionBox { Caption = "보정 대상 NC", Location = new Point(m, cardCmm.Bottom + 12), Size = new Size(cw, 134) };
            textBoxCoordinatePathName = MakeFileRow(cardNc, "좌표 보정 파일", 16, delegate { openFileDialog(textBoxCoordinatePathName, "좌표를 보정할 데이터 파일 열기", "All files (*.*)|*.*"); });
            textBoxFeaturePathName = MakeFileRow(cardNc, "개별 보정 파일", 16 + 50, delegate { openFileDialog(textBoxFeaturePathName, "개별 형상을 보정할 데이터 파일 열기", "All files (*.*)|*.*"); });

            // ---- 썸네일 카드
            var cardImg = new SectionBox { Caption = "썸네일 이미지 (선택)", Location = new Point(m, cardNc.Bottom + 12), Size = new Size(cw, 92) };
            textBoxImagePathName = MakeFileRow(cardImg, "이미지 폴더", 16, btnImageFileOpen_Click);
            ClientSize = new Size(ClientSize.Width, cardImg.Bottom + 16 + 40 + m);

            btnCancel = new RoundButton { Text = "취소", Size = new Size(110, 40), Kind = ButtonKind.Secondary };
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            btnOK = new RoundButton { Text = "확인", Size = new Size(130, 40), Kind = ButtonKind.Primary, Icon = IconKind.Check, Font = UiKit.Bold };
            btnOK.Click += btnOK_Click;
            btnCancel.Location = new Point(W - m - btnCancel.Width, ClientSize.Height - m - 40);
            btnOK.Location = new Point(btnCancel.Left - 10 - btnOK.Width, btnCancel.Top);

            Controls.Add(cardOp);
            Controls.Add(cardCmm);
            Controls.Add(cardNc);
            Controls.Add(cardImg);
            Controls.Add(btnOK);
            Controls.Add(btnCancel);
            AcceptButton = null;

            comboBoxOperationName.SelectedIndexChanged += delegate { setOperationPathName(comboBoxOperationName.Text); };
            Load += FrmOpen_Load;
            Shown += delegate { btnOK.Focus(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UiKit.StyleTitleBar(this, ThemeColors.crHeaderLeft, Color.White);
        }

        private static ComboBox MakeCombo(string[] items)
        {
            ComboBox c = UiKit.MakeCombo();
            if (items != null) c.Items.AddRange(items);
            return c;
        }

        private static void PlaceField(Control card, string caption, ComboBox combo, int x, int width)
        {
            Label l = UiKit.MakeLabel(caption, true);
            l.Location = new Point(x, SectionBox.TitleHeight - 2);
            combo.SetBounds(x, l.Top + 18, width, 28);
            card.Controls.Add(l);
            card.Controls.Add(combo);
        }

        private static TextBox MakeFileRow(Control card, string caption, int top, EventHandler browse)
        {
            Label l = UiKit.MakeLabel(caption, true);
            l.Location = new Point(16, SectionBox.TitleHeight - 2 + (top > 16 ? top - 16 : 0));
            var tb = new TextBox { BorderStyle = BorderStyle.FixedSingle, Font = UiKit.Body, BackColor = Color.White, ForeColor = ThemeColors.crText };
            tb.SetBounds(16, l.Top + 18, card.Width - 16 * 2 - 118, 26);
            var b = new RoundButton { Text = "찾아보기", Icon = IconKind.Folder, Kind = ButtonKind.Secondary, Size = new Size(106, 30) };
            b.Location = new Point(tb.Right + 8, tb.Top - 2);
            b.Click += browse;
            card.Controls.Add(l);
            card.Controls.Add(tb);
            card.Controls.Add(b);
            return tb;
        }

        private void FrmOpen_Load(object sender, EventArgs e)
        {
            if (comboBoxColumn.Items.Count > 0) comboBoxColumn.SelectedIndex = 0;
            if (comboBoxMachineNo.Items.Count > 0) comboBoxMachineNo.SelectedIndex = 0;
            if (comboBoxOperationName.Items.Count > 0) comboBoxOperationName.SelectedIndex = 0;
        }

        private void setOperationPathName(string op)
        {
            var cfg = AppEnv.Config;
            const string sec = "DefaultFolderPath";
            if (!cfg.Sections.ContainsKey(sec)) return;
            if (cfg.Has(sec, op + "_CMMFolder")) textBoxCMMDataPathName.Text = cfg.Get(sec, op + "_CMMFolder");
            if (cfg.Has(sec, op + "_CoordinateFolder")) textBoxCoordinatePathName.Text = cfg.Get(sec, op + "_CoordinateFolder");
            if (cfg.Has(sec, op + "_FeatureFolder")) textBoxFeaturePathName.Text = cfg.Get(sec, op + "_FeatureFolder");
            if (cfg.Has(sec, op + "_ImageFolder")) textBoxImagePathName.Text = cfg.Get(sec, op + "_ImageFolder");
        }

        private void openFileDialog(TextBox tb, string title, string filter)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = title;
                dlg.Filter = filter;
                dlg.FilterIndex = 1;
                dlg.Multiselect = false;
                dlg.CheckFileExists = true;
                dlg.CheckPathExists = true;
                string t = tb.Text;
                if (!string.IsNullOrWhiteSpace(t))
                {
                    if (File.Exists(t))
                    {
                        Directory.SetCurrentDirectory(Path.GetDirectoryName(t));
                        dlg.InitialDirectory = Path.GetDirectoryName(t);
                        dlg.FileName = t;
                    }
                    else if (Directory.Exists(t))
                    {
                        Directory.SetCurrentDirectory(t);
                        dlg.InitialDirectory = t;
                        dlg.FileName = "";
                    }
                }
                if (dlg.ShowDialog(this) == DialogResult.OK) tb.Text = dlg.FileName;
            }
        }

        private void btnImageFileOpen_Click(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "썸네일 폴더를 선택하세요";
                if (Directory.Exists(textBoxImagePathName.Text)) dlg.SelectedPath = textBoxImagePathName.Text;
                if (dlg.ShowDialog(this) == DialogResult.OK) textBoxImagePathName.Text = dlg.SelectedPath;
            }
        }

        private static void focusAndSelectAll(TextBox tb)
        {
            tb.Focus();
            tb.SelectAll();
        }

        private void btnOK_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(textBoxCMMDataPathName.Text) || !File.Exists(textBoxCMMDataPathName.Text))
            {
                Msg.Show("측정 데이터 파일의 경로가 없거나 파일을 열 수 없습니다.");
                focusAndSelectAll(textBoxCMMDataPathName);
                return;
            }
            if (string.IsNullOrEmpty(textBoxCoordinatePathName.Text) || !File.Exists(textBoxCoordinatePathName.Text))
            {
                Msg.Show("좌표 보정에 필요한 파일의 경로가 없거나 파일을 열 수 없습니다.");
                focusAndSelectAll(textBoxCoordinatePathName);
                return;
            }
            if (string.IsNullOrEmpty(textBoxFeaturePathName.Text) || !File.Exists(textBoxFeaturePathName.Text))
            {
                Msg.Show("개별 보정에 필요한 파일의 경로가 없거나 파일을 열 수 없습니다.");
                focusAndSelectAll(textBoxFeaturePathName);
                return;
            }
            // 원본은 폴더 경로에도 File.Exists 를 써서 유효한 폴더여도 항상 이 로그가 나온다. 폴더는 Directory.Exists 로 확인한다.
            if (string.IsNullOrEmpty(textBoxImagePathName.Text) || !Directory.Exists(textBoxImagePathName.Text))
                OutputLog.Write("썸네일 이미지 폴더 설정이 되어 있지 않아 이미지를 표시하지 않습니다.");
            DialogResult = DialogResult.OK;
            Close();
        }

        // 개발용 자동 시나리오에서 값을 직접 채울 때 쓴다
        internal void SetValues(string op, string col, string unit, string cmm, string coord, string feat, string image)
        {
            comboBoxOperationName.Text = op; comboBoxColumn.Text = col; comboBoxMachineNo.Text = unit;
            textBoxCMMDataPathName.Text = cmm; textBoxCoordinatePathName.Text = coord;
            textBoxFeaturePathName.Text = feat; textBoxImagePathName.Text = image;
        }

        internal bool DevOkResult() { btnOK_Click(null, null); return DialogResult == DialogResult.OK; }

        internal void ClickOk() { btnOK_Click(null, null); }
    }
}
