using System;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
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

            // 측정 데이터 카드 제목은 파일 경로 변경 및 최초 복원 시 자동 갱신한다.
            textBoxCMMDataPathName.TextChanged += delegate
            {
                string info = GetCMMFileInfo(textBoxCMMDataPathName.Text.Trim());
                cardCmm.Caption = string.IsNullOrEmpty(info)
                    ? "측정 데이터"
                    : $"측정 데이터 ({info})";
                cardCmm.Invalidate();
            };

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

            l.AutoSize = true;
            l.Location = new Point(16, SectionBox.TitleHeight - 2 + (top > 16 ? top - 16 : 0));
            var tb = new TextBox { BorderStyle = BorderStyle.FixedSingle, Font = UiKit.Body, BackColor = Color.White, ForeColor = ThemeColors.crText };
            tb.SetBounds(16, l.Top + 18, card.Width - 16 * 2 - 118, 26);
            var b = new RoundButton { Text = "찾아보기", Icon = IconKind.Folder, Kind = ButtonKind.Secondary, Size = new Size(106, 30) };
            b.Location = new Point(tb.Right + 8, tb.Top - 2);

            tb.TextChanged += delegate
            {
                string path = tb.Text.Trim();
                string name = "";
                if (caption == "이미지 폴더")
                {
                    if (Directory.Exists(path))
                    {
                        name = Path.GetFileName(path.TrimEnd(
                            Path.DirectorySeparatorChar,
                            Path.AltDirectorySeparatorChar));
                        if (string.IsNullOrEmpty(name))
                            name = path;
                    }

                    SectionBox section = card as SectionBox;
                    if (section != null)
                    {
                        section.Caption = string.IsNullOrEmpty(name)
                            ? "썸네일 이미지 (선택)"
                            : $"썸네일 이미지 (선택) ({name})";
                        section.Invalidate();
                    }
                }
                else
                {
                    string correction = "";

                    if (File.Exists(path))
                    {
                        name = Path.GetFileName(path);

                        if (caption == "좌표 보정 파일")
                            correction = GetNCCorrectionType(path, "G541");
                        else if (caption == "개별 보정 파일")
                            correction = GetNCCorrectionType(path, "G441");
                    }

                    l.Text = string.IsNullOrEmpty(name)
                        ? caption
                        : $"{caption} ({name})";

                    if (!string.IsNullOrEmpty(correction))
                        l.Text += " - " + correction;
                }
            };

            b.Click += browse;
            card.Controls.Add(l);
            card.Controls.Add(tb);
            card.Controls.Add(b);
            return tb;
        }

        private static string GetCMMFileInfo(string path)
        {
            if (!File.Exists(path)) return "";

            try
            {
                var rx = new Regex(
                    @"(?<![A-Za-z0-9_])SN=" +
                    @"(HTH|HNU)(10|20|30)([0-9]{3})([0-9]{2})" +
                    @"M([0-9]{2})D([0-9]{8})" +
                    @"(WI|WB|WC|HI|HB|HC|GI|GB|GC)([0-9]{4})" +
                    @"(?![A-Za-z0-9_])");

                foreach (string line in File.ReadLines(path, KAlign.Core.Common.Util.DetectEncoding(path)))
                {
                    Match m = rx.Match(line);
                    if (!m.Success) continue;

                    string factory = m.Groups[1].Value == "HTH" ? "화성쎄타" : "화성누우";
                    string part = m.Groups[2].Value == "10" ? "블럭"
                        : m.Groups[2].Value == "20" ? "헤드" : "크랑크";
                    string operation = m.Groups[3].Value;
                    string machine = m.Groups[4].Value;
                    string model = m.Groups[5].Value;
                    string date = m.Groups[6].Value;
                    string state = m.Groups[7].Value;
                    string sequence = m.Groups[8].Value;

                    return $"공장={factory}, 부위={part}, 공정={operation}, 호기={machine}, " +
                           $"모델={model}, 날짜={date}, 데이터상태={state}, 순번={sequence}";
                }
                return "";
            }
            catch (Exception ex)
            {
                OutputLog.Write("측정 데이터 분석 실패: " + ex.Message);
                return "";
            }
        }

        private static string GetNCCorrectionType(string path, string code)
        {
            try
            {
                var rx = new Regex(
                    @"^\s*(P_)?" + Regex.Escape(code) + @"(?![0-9])");

                foreach (string line in File.ReadLines(
                    path, KAlign.Core.Common.Util.DetectEncoding(path)))
                {
                    Match m = rx.Match(line);

                    if (m.Success)
                        return m.Groups[1].Success
                            ? "지멘스 보정"
                            : "화낙 보정";
                }
            }
            catch (Exception ex)
            {
                OutputLog.Write("NC 보정 파일 분석 실패: " + ex.Message);
            }

            return "";
        }

        private const string LastOpenedSection = "LastOpenedFiles";

        private void FrmOpen_Load(object sender, EventArgs e)
        {
            if (!AppEnv.Headless) AppEnv.LoadConfig();
            SelectSavedItem(comboBoxOperationName, "LastOperation", "40");
            SelectSavedItem(comboBoxColumn, "LastColumn", "A");
            SelectSavedItem(comboBoxMachineNo, "LastMachine", "1");

            setOperationPathName(comboBoxOperationName.Text);

            comboBoxOperationName.SelectedIndexChanged += delegate { setOperationPathName(comboBoxOperationName.Text); };
        }

        private static void SelectSavedItem(ComboBox combo, string key, string fallback)
        {
            if (combo.Items.Count == 0) return;
            string value = AppEnv.Config.Get(LastOpenedSection, key, fallback);
            int index = combo.Items.IndexOf(value);
            combo.SelectedIndex = index >= 0 ? index : 0;
        }

        private static string RestorePath(string op, string lastKey, string defaultKey, bool folder)
        {
            var cfg = AppEnv.Config;
            string path = cfg.Get(LastOpenedSection, op + "_" + lastKey, "");
            if (folder ? Directory.Exists(path) : File.Exists(path)) return path;
            return cfg.Get("DefaultFolderPath", op + "_" + defaultKey, "");
        }

        private void setOperationPathName(string op)
        {
            textBoxCMMDataPathName.Text = RestorePath(op, "CMMFile", "CMMFolder", false);
            textBoxCoordinatePathName.Text = RestorePath(op, "CoordinateFile", "CoordinateFolder", false);
            textBoxFeaturePathName.Text = RestorePath(op, "FeatureFile", "FeatureFolder", false);
            textBoxImagePathName.Text = RestorePath(op, "ImageFolder", "ImageFolder", true);
        }

        private void SaveLastOpenedFiles()
        {
            // 개발용 자동 시나리오가 실제 사용자 설정을 덮어쓰지 않도록 한다.
            if (AppEnv.Headless) return;
            string op = comboBoxOperationName.Text;
            try
            {
                bool ok = true;
                ok &= AppEnv.WriteConfig(LastOpenedSection, "LastOperation", op);
                ok &= AppEnv.WriteConfig(LastOpenedSection, "LastColumn", comboBoxColumn.Text);
                ok &= AppEnv.WriteConfig(LastOpenedSection, "LastMachine", comboBoxMachineNo.Text);
                ok &= AppEnv.WriteConfig(LastOpenedSection, op + "_CMMFile", textBoxCMMDataPathName.Text);
                ok &= AppEnv.WriteConfig(LastOpenedSection, op + "_CoordinateFile", textBoxCoordinatePathName.Text);
                ok &= AppEnv.WriteConfig(LastOpenedSection, op + "_FeatureFile", textBoxFeaturePathName.Text);
                ok &= AppEnv.WriteConfig(LastOpenedSection, op + "_ImageFolder", textBoxImagePathName.Text);
                AppEnv.LoadConfig();
                if (!ok)
                {
                    string message = "마지막 파일 경로 저장 실패: Config.ini 쓰기 권한을 확인하세요.\n" + AppEnv.ConfigPath;
                    OutputLog.Write(message);
                    Msg.Show(message);
                }
            }
            catch (Exception ex)
            {
                string message = "마지막 파일 경로 저장 실패: " + ex.Message + "\n" + AppEnv.ConfigPath;
                OutputLog.Write(message);
                Msg.Show(message);
            }
        }

        private void openFileDialog(TextBox tb, string title, string filter)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = title;
                dlg.Filter = filter;
                dlg.RestoreDirectory = true;

                string t = tb.Text;

                if (File.Exists(t))
                {
                    dlg.InitialDirectory = Path.GetDirectoryName(
                        Path.GetFullPath(t));

                    dlg.FileName = t;
                }
                else if (Directory.Exists(t))
                {
                    dlg.InitialDirectory = t;
                }

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    tb.Text = dlg.FileName;
                }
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
            if (!File.Exists(textBoxCMMDataPathName.Text))
            {
                Msg.Show("측정 데이터 파일의 경로가 없거나 파일을 열 수 없습니다.");
                focusAndSelectAll(textBoxCMMDataPathName);
                return;
            }

            if (!File.Exists(textBoxCoordinatePathName.Text))
            {
                Msg.Show("좌표 보정에 필요한 파일의 경로가 없거나 파일을 열 수 없습니다.");
                focusAndSelectAll(textBoxCoordinatePathName);
                return;
            }

            if (!File.Exists(textBoxFeaturePathName.Text))
            {
                Msg.Show("개별 보정에 필요한 파일의 경로가 없거나 파일을 열 수 없습니다.");
                focusAndSelectAll(textBoxFeaturePathName);
                return;
            }

            // 원본은 폴더 경로에도 File.Exists 를 써서 유효한 폴더여도 항상 이 로그가 나온다. 폴더는 Directory.Exists 로 확인한다.
            if (!Directory.Exists(textBoxImagePathName.Text))
                OutputLog.Write("썸네일 이미지 폴더 설정이 되어 있지 않아 이미지를 표시하지 않습니다.");

            SaveLastOpenedFiles();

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
