using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using KAlign.Core.Common;

namespace KAlign.App
{
    /// <summary>축 설정 대화상자: 라인/그룹별 측정 축을 NC 축으로 매핑해 Config.ini 에 저장</summary>
    internal class FrmAxisSetting : Form
    {
        private readonly ComboBox cmbConfigNCFiles;
        private readonly ListBox lsbGroupName;
        private readonly ComboBox comboBoxX, comboBoxY, comboBoxZ;
        private readonly CheckBox ckbXInvertSign, ckbYInvertSign, ckbZInvertSign, checkBoxApplyAll;
        private readonly RoundButton btnApply, btnClose;

        public FrmAxisSetting()
        {
            Font = UiKit.Body;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(560, 440);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            TopMost = true;
            StartPosition = FormStartPosition.CenterParent;
            Text = "좌표계(축) 설정";
            Icon = UiKit.AppIcon;
            BackColor = ThemeColors.crBackgroundMainForm;
            Padding = new Padding(0);
            ShowInTaskbar = false;

            // ---- 왼쪽: 라인/그룹
            var cardLeft = new SectionBox { Caption = "라인번호 및 그룹", Location = new Point(16, 16), Size = new Size(190, 408) };
            cardLeft.Controls.Add(UiKit.MakeLabel("라인번호", true));
            cardLeft.Controls[0].Location = new Point(16, 38);
            cmbConfigNCFiles = UiKit.MakeCombo();
            cmbConfigNCFiles.SetBounds(16, 58, 158, 28);
            cmbConfigNCFiles.SelectedIndexChanged += cbbConfigNCFiles_SelectedIndexChanged;
            cardLeft.Controls.Add(cmbConfigNCFiles);
            Label lg = UiKit.MakeLabel("그룹 목록", true);
            lg.Location = new Point(16, 98);
            cardLeft.Controls.Add(lg);
            lsbGroupName = new ListBox { BorderStyle = BorderStyle.None, Font = UiKit.Body, ItemHeight = 22, IntegralHeight = false, DrawMode = DrawMode.OwnerDrawFixed, BackColor = Color.White, ForeColor = ThemeColors.crText };
            lsbGroupName.DrawItem += lsbGroupName_DrawItem;
            lsbGroupName.SelectedIndexChanged += lsbGroupName_SelectedIndexChanged;
            Panel lf = UiKit.Framed(lsbGroupName);
            lf.SetBounds(16, 120, 158, 272);
            cardLeft.Controls.Add(lf);

            // ---- 오른쪽 위: 축 설정
            var cardAxis = new SectionBox { Caption = "측정 데이터 축 설정", Location = new Point(222, 16), Size = new Size(322, 196) };
            Label hAxis = UiKit.MakeLabel("NC 축", true); hAxis.Location = new Point(82, 40);
            Label hInv = UiKit.MakeLabel("보정값 부호 반대", true); hInv.Location = new Point(190, 40);
            cardAxis.Controls.Add(hAxis);
            cardAxis.Controls.Add(hInv);
            comboBoxX = MakeAxisCombo(); comboBoxY = MakeAxisCombo(); comboBoxZ = MakeAxisCombo();
            ckbXInvertSign = MakeCheck(); ckbYInvertSign = MakeCheck(); ckbZInvertSign = MakeCheck();
            AddAxisRow(cardAxis, "X축", comboBoxX, ckbXInvertSign, 66);
            AddAxisRow(cardAxis, "Y축", comboBoxY, ckbYInvertSign, 108);
            AddAxisRow(cardAxis, "Z축", comboBoxZ, ckbZInvertSign, 150);

            checkBoxApplyAll = new CheckBox { Text = "모든 그룹에 적용", AutoSize = true, Location = new Point(224, 228), ForeColor = ThemeColors.crText, BackColor = Color.Transparent, Font = UiKit.Body };
            btnApply = new RoundButton { Text = "좌표계 적용", Location = new Point(222, 262), Size = new Size(322, 46), Kind = ButtonKind.Primary, Icon = IconKind.Check, Font = UiKit.Bold };
            btnApply.Click += btnApply_Click;
            btnClose = new RoundButton { Text = "닫기", Location = new Point(222, 378), Size = new Size(322, 46), Kind = ButtonKind.Secondary };
            btnClose.Click += delegate { Close(); };

            Controls.Add(cardLeft);
            Controls.Add(cardAxis);
            Controls.Add(checkBoxApplyAll);
            Controls.Add(btnApply);
            Controls.Add(btnClose);
            Load += FrmAxisSetting_Load;
            Shown += delegate { btnApply.Focus(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UiKit.StyleTitleBar(this, ThemeColors.crHeaderLeft, Color.White);
        }

        private static CheckBox MakeCheck()
        {
            return new CheckBox { AutoSize = true, BackColor = Color.Transparent, ForeColor = ThemeColors.crText };
        }

        private static void AddAxisRow(Control card, string caption, ComboBox combo, CheckBox chk, int y)
        {
            Label l = UiKit.MakeLabel(caption);
            l.Font = UiKit.Bold;
            l.Location = new Point(18, y + 4);
            combo.SetBounds(82, y, 90, 28);
            chk.Location = new Point(240, y + 6);
            card.Controls.Add(l);
            card.Controls.Add(combo);
            card.Controls.Add(chk);
        }

        private void lsbGroupName_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var br = new SolidBrush(sel ? ThemeColors.crAccentSoft : Color.White)) e.Graphics.FillRectangle(br, e.Bounds);
            TextRenderer.DrawText(e.Graphics, lsbGroupName.Items[e.Index].ToString(), sel ? UiKit.Bold : UiKit.Body,
                new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height), sel ? ThemeColors.crAccentDown : ThemeColors.crText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
        }

        private ComboBox MakeAxisCombo()
        {
            ComboBox c = UiKit.MakeCombo();
            c.Items.AddRange(new object[] { "X", "-X", "Y", "-Y", "Z", "-Z" });
            return c;
        }

        private void FrmAxisSetting_Load(object sender, EventArgs e)
        {
            InitControlItems();
            InitLineNumberCombobox();
        }

        private void InitControlItems()
        {
            cmbConfigNCFiles.Items.Clear();
            string list = AppEnv.Config.Get("Option", "NCFiles", null);
            if (list == null) { OutputLog.Write("Config.ini 의 [Option] NCFiles 설정이 없습니다."); return; }
            foreach (string s in list.Split(',')) cmbConfigNCFiles.Items.Add(s);   // 원본과 같이 Trim 하지 않는다
        }

        private void InitLineNumberCombobox()
        {
            string now = AppEnv.Session.LineNumber;
            int idx = cmbConfigNCFiles.Items.IndexOf(now);
            if (idx >= 0) cmbConfigNCFiles.SelectedIndex = idx;
        }

        private void cbbConfigNCFiles_SelectedIndexChanged(object sender, EventArgs e)
        {
            InitGroupNameListbox();
            comboBoxX.SelectedIndex = -1; comboBoxY.SelectedIndex = -1; comboBoxZ.SelectedIndex = -1;
        }

        private void InitGroupNameListbox()
        {
            lsbGroupName.Items.Clear();
            Dictionary<string, string> sec;
            if (AppEnv.Config.Sections.TryGetValue(cmbConfigNCFiles.Text, out sec))
                foreach (string k in sec.Keys) lsbGroupName.Items.Add(k);
        }

        private void lsbGroupName_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (lsbGroupName.SelectedItem == null) return;
            string v = AppEnv.Config.Get(cmbConfigNCFiles.Text, lsbGroupName.SelectedItem.ToString(), "");
            string[] a = v.Split(',');
            if (a.Length < 6) return;
            comboBoxX.SelectedItem = a[0].Trim(); comboBoxY.SelectedItem = a[1].Trim(); comboBoxZ.SelectedItem = a[2].Trim();
            bool b;
            ckbXInvertSign.Checked = bool.TryParse(a[3].Trim(), out b) && b;
            ckbYInvertSign.Checked = bool.TryParse(a[4].Trim(), out b) && b;
            ckbZInvertSign.Checked = bool.TryParse(a[5].Trim(), out b) && b;
        }

        private void btnApply_Click(object sender, EventArgs e)
        {
            if (cmbConfigNCFiles.SelectedIndex < 0)
            {
                Msg.Show("공정(라인번호)이 선택되지 않았습니다.");
                return;
            }
            SaveSelectedValue();
        }

        // 개발용 시나리오 지원
        internal void DevSelectGroup(string name) { lsbGroupName.SelectedIndex = lsbGroupName.Items.IndexOf(name); }
        internal void DevSetX(string axis) { comboBoxX.SelectedItem = axis; }
        internal void DevApply() { btnApply_Click(null, null); }

        internal bool SaveSelectedValue()
        {
            if (cmbConfigNCFiles.SelectedIndex < 0) return false;
            if (comboBoxX.SelectedItem == null || comboBoxY.SelectedItem == null || comboBoxZ.SelectedItem == null) return false;
            string x = comboBoxX.SelectedItem.ToString(), y = comboBoxY.SelectedItem.ToString(), z = comboBoxZ.SelectedItem.ToString();
            if (Util.HasDuplicateIgnoringSign(x, y, z))
            {
                Msg.Show("중복된 축이 있습니다.  X, Y, Z를 다시 확인 바랍니다.");
                return false;
            }
            string value = x + "," + y + "," + z + "," + ckbXInvertSign.Checked + "," + ckbYInvertSign.Checked + "," + ckbZInvertSign.Checked;
            string line = cmbConfigNCFiles.Text;
            var keys = new List<string>();
            if (checkBoxApplyAll.Checked) foreach (object o in lsbGroupName.Items) keys.Add(o.ToString());
            else if (lsbGroupName.SelectedItem != null) keys.Add(lsbGroupName.SelectedItem.ToString());
            else return false;
            foreach (string k in keys) AppEnv.WriteConfig(line, k, value);
            return true;
        }
    }
}
