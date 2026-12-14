using System;
using System.Drawing;
using System.Windows.Forms;
using KAlign.Core.Model;

namespace KAlign.App
{
    /// <summary>NC 파일에 저장할 공정 그룹과 형상 선택 (ui_spec 2.5)</summary>
    internal class FrmSaveReport : Form
    {
        private readonly TreeView treeViewReport;
        private readonly CheckBox checkBoxApplyAllCheck;
        private bool _internalCheck;

        public FrmSaveReport()
        {
            Font = UiKit.Body;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(340, 520);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "저장 항목 설정";
            Icon = UiKit.AppIcon;
            ShowInTaskbar = false;
            BackColor = ThemeColors.crBackgroundMainForm;

            var card = new SectionBox { Caption = "저장할 공정과 형상", Location = new Point(16, 16), Size = new Size(308, 400) };
            Label hint = UiKit.MakeLabel("저장하지 않을 항목은 체크를 해제하세요.", true);
            hint.Location = new Point(14, SectionBox.TitleHeight);
            treeViewReport = new TreeView { CheckBoxes = true, BorderStyle = BorderStyle.None, Font = UiKit.Body, ItemHeight = 24, ShowLines = false, ShowRootLines = true, BackColor = Color.White, ForeColor = ThemeColors.crText };
            Panel tf = UiKit.Framed(treeViewReport);
            tf.SetBounds(14, hint.Bottom + 8, card.Width - 28, card.Height - hint.Bottom - 8 - 52);
            checkBoxApplyAllCheck = new CheckBox { Text = "모두 선택 / 해제", AutoSize = true, Location = new Point(16, card.Height - 36), BackColor = Color.Transparent, ForeColor = ThemeColors.crText };
            checkBoxApplyAllCheck.CheckedChanged += delegate { CheckAllNodes(treeViewReport.Nodes, checkBoxApplyAllCheck.Checked); };
            card.Controls.Add(hint);
            card.Controls.Add(tf);
            card.Controls.Add(checkBoxApplyAllCheck);

            var btnSave = new RoundButton { Text = "적용", Location = new Point(16, 432), Size = new Size(308, 46), Kind = ButtonKind.Primary, Icon = IconKind.Check, Font = UiKit.Bold };
            btnSave.Click += btnSave_Click;
            Controls.Add(card);
            Controls.Add(btnSave);
            Load += delegate { InitTree(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UiKit.StyleTitleBar(this, ThemeColors.crHeaderLeft, Color.White);
        }

        private void InitTree()
        {
            treeViewReport.AfterCheck += treeViewReport_AfterCheck;
            foreach (System.Collections.Generic.KeyValuePair<string, OperationGroup> kv in AppEnv.Session.Ops.Pairs)
            {
                OperationGroup g = kv.Value;
                var root = new TreeNode(kv.Key) { Checked = g.IsSave, Tag = g };
                foreach (NcFeature f in g.Features)
                {
                    if (f.ErrorList.Count > 0)   // 원본: CmmErrorThresholdList.Count>0
                        root.Nodes.Add(new TreeNode(f.Id) { Checked = f.IsSave, Tag = f });
                }
                if (g.ErrorList.Count > 0 || root.Nodes.Count > 0) treeViewReport.Nodes.Add(root);
            }
            treeViewReport.ExpandAll();
        }

        private void treeViewReport_AfterCheck(object sender, TreeViewEventArgs e)
        {
            if (_internalCheck) return;
            _internalCheck = true;
            try
            {
                treeViewReport.SelectedNode = e.Node;
                if (e.Node.Parent == null && !e.Node.Checked)
                    foreach (TreeNode c in e.Node.Nodes) c.Checked = false;
            }
            finally { _internalCheck = false; }
        }

        private void CheckAllNodes(TreeNodeCollection nodes, bool check)
        {
            foreach (TreeNode n in nodes)
            {
                n.Checked = check;
                CheckAllNodes(n.Nodes, check);
            }
        }

        private void SaveAllNodes(TreeNodeCollection nodes)
        {
            foreach (TreeNode n in nodes)
            {
                OperationGroup g = n.Tag as OperationGroup;
                NcFeature f = n.Tag as NcFeature;
                if (g != null) g.IsSave = n.Checked;
                else if (f != null) f.IsSave = n.Checked;
                SaveAllNodes(n.Nodes);
            }
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            SaveAllNodes(treeViewReport.Nodes);
            DialogResult = DialogResult.OK;
            Close();
        }

        internal void ClickApply() { btnSave_Click(null, null); }
    }
}
