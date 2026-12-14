using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using KAlign.Core.Common;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.App
{
    /// <summary>비교 리포트 모드 좌측 메뉴 (ui_spec 2.7)</summary>
    internal class WorkMenu_Report : UserControl
    {
        public class CheckedItem
        {
            public string Text = "";
            public bool IsFeature;
            public string OpName = "";
            public string FeatureID = "";
            public override string ToString() { return Text; }
        }

        public class ReportMemuChangedEventArgs : EventArgs
        {
            public string Operation { get; private set; }
            public string FeatureID { get; private set; }
            public NcFeature Feature { get; private set; }
            public ReportMemuChangedEventArgs(string opName, string featureID, NcFeature feature)
            {
                Operation = opName; FeatureID = featureID; Feature = feature;
            }
        }

        public event EventHandler<ReportMemuChangedEventArgs> onReportMenuChangedEvent;

        private readonly CardHeader headerCard;
        private readonly Label labelOperation;
        internal readonly ComboBox comboBoxOperation;
        private readonly Label labelFeature;
        internal readonly ComboBox comboBoxFeature;
        private readonly SectionBox groupBoxSelect;
        private readonly Label labelAngleGroup;
        internal readonly ComboBox comboBoxAngleGroup;
        internal readonly CheckedListBox checkedListBoxOperation;
        private readonly Panel listFrame;
        internal readonly RoundButton btnOperationMatching;
        internal readonly RoundButton btnFeatureMatching;
        private bool _filling;

        public WorkMenu_Report()
        {
            SuspendLayout();
            Size = new Size(315, 615);
            BackColor = Color.White;
            Dock = DockStyle.Fill;
            Padding = new Padding(0);
            Font = UiKit.Body;

            headerCard = new CardHeader { Text = "필터", Icon = IconKind.List };
            labelOperation = UiKit.MakeLabel("공정", true);
            comboBoxOperation = UiKit.MakeCombo();
            comboBoxOperation.SelectedIndexChanged += comboBoxOperation_SelectedIndexChanged;
            labelFeature = UiKit.MakeLabel("형상", true);
            comboBoxFeature = UiKit.MakeCombo();
            comboBoxFeature.SelectedIndexChanged += comboBoxFeature_SelectedIndexChanged;

            groupBoxSelect = new SectionBox { Caption = "각도별 계산 포함 공정 선택", BackColor = ThemeColors.crCardFill };
            labelAngleGroup = UiKit.MakeLabel("각도", true);
            comboBoxAngleGroup = UiKit.MakeCombo();
            comboBoxAngleGroup.SelectedIndexChanged += comboBoxAngleGroup_SelectedIndexChanged;
            checkedListBoxOperation = new CheckedListBox
            {
                CheckOnClick = true, BorderStyle = BorderStyle.None, BackColor = Color.White, ForeColor = ThemeColors.crText,
                Font = UiKit.Body, IntegralHeight = false, ItemHeight = 22
            };
            checkedListBoxOperation.ItemCheck += checkedListBoxOperation_ItemCheck;
            listFrame = UiKit.Framed(checkedListBoxOperation);
            groupBoxSelect.Controls.Add(labelAngleGroup);
            groupBoxSelect.Controls.Add(comboBoxAngleGroup);
            groupBoxSelect.Controls.Add(listFrame);

            btnOperationMatching = new RoundButton { Text = "공정매칭", Size = new Size(160, 46), Icon = IconKind.Play, Kind = ButtonKind.Primary, Font = UiKit.Bold };
            btnOperationMatching.Click += btnOperationMatching_Click;
            btnFeatureMatching = new RoundButton { Text = "개별형상매칭", Size = new Size(160, 46), Icon = IconKind.Play, Kind = ButtonKind.Primary, Font = UiKit.Bold, Visible = false };
            btnFeatureMatching.Click += btnFeatureMatching_Click;

            Controls.Add(btnFeatureMatching);
            Controls.Add(btnOperationMatching);
            Controls.Add(groupBoxSelect);
            Controls.Add(comboBoxFeature);
            Controls.Add(labelFeature);
            Controls.Add(comboBoxOperation);
            Controls.Add(labelOperation);
            Controls.Add(headerCard);
            Resize += WorkMenu_Report_Resize;
            VisibleChanged += WorkMenu_Report_VisibleChanged;
            ResumeLayout(false);
            WorkMenu_Report_Resize(null, null);
        }

        private void WorkMenu_Report_Resize(object sender, EventArgs e)
        {
            const int m = 14;
            int w = Math.Max(0, ClientSize.Width - m * 2);
            labelOperation.Location = new Point(m + 2, headerCard.Bottom + 14);
            comboBoxOperation.SetBounds(m, labelOperation.Bottom + 4, w, 28);
            labelFeature.Location = new Point(m + 2, comboBoxOperation.Bottom + 10);
            comboBoxFeature.SetBounds(m, labelFeature.Bottom + 4, w, 28);

            // 개별형상매칭 표시 중에는 같은 자리에 겹쳐 표시한다
            btnOperationMatching.SetBounds(m, ClientSize.Height - 46 - m, w, 46);
            btnFeatureMatching.SetBounds(m, ClientSize.Height - 46 - m, w, 46);
            int top = comboBoxFeature.Bottom + 14;
            groupBoxSelect.SetBounds(m, top, w, Math.Max(0, btnOperationMatching.Top - m - top));
            int inner = 12;
            labelAngleGroup.Location = new Point(inner + 2, SectionBox.TitleHeight + 4);
            comboBoxAngleGroup.SetBounds(inner, labelAngleGroup.Bottom + 4, Math.Max(0, groupBoxSelect.Width - inner * 2), 28);
            listFrame.SetBounds(inner, comboBoxAngleGroup.Bottom + 10, comboBoxAngleGroup.Width, Math.Max(0, groupBoxSelect.Height - comboBoxAngleGroup.Bottom - 10 - inner));
        }

        private void WorkMenu_Report_VisibleChanged(object sender, EventArgs e)
        {
            if (Visible) updateOperationUI();
        }

        // ------------------------------------------------------------------ 목록 갱신
        internal void updateOperationUI()
        {
            comboBoxOperation.Items.Clear();
            comboBoxOperation.Items.Add("전체");
            foreach (string k in AppEnv.Session.Ops.Keys) comboBoxOperation.Items.Add(k);
            comboBoxOperation.SelectedIndex = 0;
            updateAngleGroupUI();
        }

        private void updateAngleGroupUI()
        {
            _filling = true;
            comboBoxAngleGroup.Items.Clear();
            checkedListBoxOperation.Items.Clear();
            _filling = false;
            foreach (string k in AppEnv.Session.Angles.Keys) comboBoxAngleGroup.Items.Add(k);
            if (comboBoxAngleGroup.Items.Count > 0) comboBoxAngleGroup.SelectedIndex = 0;
        }

        private void comboBoxOperation_SelectedIndexChanged(object sender, EventArgs e)
        {
            updateFeatureUI();
        }

        private void updateFeatureUI()
        {
            comboBoxFeature.Items.Clear();
            comboBoxFeature.Items.Add(new ComboBoxItem { Text = "전체", Tag = null });
            OperationGroup g;
            if (comboBoxOperation.SelectedIndex > 0 && AppEnv.Session.Ops.TryGet(comboBoxOperation.Text, out g))
                foreach (NcFeature f in g.Features)
                    comboBoxFeature.Items.Add(new ComboBoxItem { Text = f.Id, Tag = f });
            comboBoxFeature.SelectedIndex = 0;
        }

        private void comboBoxFeature_SelectedIndexChanged(object sender, EventArgs e)
        {
            var item = comboBoxFeature.SelectedItem as ComboBoxItem;
            if (item == null) return;
            NcFeature f = item.Tag as NcFeature;
            if (f != null && f.RefCmm.Count <= 0) f = null;
            RaiseMenuSelectEvent(comboBoxOperation.Text, item.Text, f);
        }

        protected virtual void RaiseMenuSelectEvent(string operation, string featureID, NcFeature feature)
        {
            EventHandler<ReportMemuChangedEventArgs> h = onReportMenuChangedEvent;
            if (h != null) h(this, new ReportMemuChangedEventArgs(operation, featureID, feature));
        }

        /// <summary>비교 결과 표의 NG 콤보에서 공정을 고르면 호출된다.</summary>
        public void WorkView_Report_onChangedGroupViewReport(string groupName)
        {
            if (string.IsNullOrEmpty(groupName)) return;
            int idx = comboBoxOperation.FindStringExact(groupName);
            if (idx < 0) return;
            if (comboBoxOperation.SelectedIndex == idx && comboBoxFeature.SelectedIndex > 0) comboBoxFeature.SelectedIndex = 0;
            else comboBoxOperation.SelectedIndex = idx;
        }

        // ------------------------------------------------------------------ 매칭 버튼
        internal void RunOperationMatching() { btnOperationMatching_Click(null, null); }
        internal void RunFeatureMatching() { btnFeatureMatching_Click(null, null); }

        private void btnOperationMatching_Click(object sender, EventArgs e)
        {
            AlignSession s = AppEnv.Session;
            s.ComputeOperation();
            s.MarkFeatureTargets();          // initCheckedListBoxFeatureAll
            updateOperationUI();
            s.ComputeStep = 2;
        }

        private void btnFeatureMatching_Click(object sender, EventArgs e)
        {
            AlignSession s = AppEnv.Session;
            s.ComputeFeature();
            updateOperationUI();
            s.ComputeStep = 3;
        }

        // ------------------------------------------------------------------ 체크 목록
        private bool isActiveFeatureMatching()
        {
            foreach (OperationGroup g in AppEnv.Session.Ops.Values)
                if (Util.IsValid(g.T[0]) || Util.IsValid(g.T[1]) || Util.IsValid(g.T[2])) return true;
            return false;
        }

        private void comboBoxAngleGroup_SelectedIndexChanged(object sender, EventArgs e)
        {
            AlignSession s = AppEnv.Session;
            string key = comboBoxAngleGroup.Text;
            _filling = true;
            checkedListBoxOperation.Items.Clear();
            AngleGroup ag;
            if (s.Angles.TryGet(key, out ag))
            {
                foreach (OperationItem it in ag.Ops)
                {
                    OperationGroup op;
                    if (!s.Ops.TryGet(it.OpName, out op)) continue;
                    var ci = new CheckedItem
                    {
                        Text = s.CombineOpName(it.OpName, op.MachiningType, key, op.CuttingNo),
                        IsFeature = false,
                        OpName = it.OpName
                    };
                    checkedListBoxOperation.Items.Add(ci, it.CalcInOperation);
                    if (isActiveFeatureMatching())
                    {
                        if (!btnFeatureMatching.Visible)
                        {
                            btnOperationMatching.Visible = false;
                            btnFeatureMatching.Visible = true;
                            WorkMenu_Report_Resize(null, null);
                        }
                        addCheckedListBoxFeature(op, it.OpName);
                    }
                    else if (btnFeatureMatching.Visible)
                    {
                        btnFeatureMatching.Visible = false;
                        btnOperationMatching.Visible = true;
                        WorkMenu_Report_Resize(null, null);
                    }
                }
            }
            _filling = false;
        }

        private void addCheckedListBoxFeature(OperationGroup op, string opName)
        {
            foreach (NcFeature f in op.Features)
            {
                bool a = false, c = false, ff = false, ng = false, second = false;
                foreach (CorrectedResult r in f.Results)
                {
                    if (r.ErrAngle) a = true;
                    if (r.ErrCoordinate) c = true;
                    if (r.ErrFeature) ff = true;
                    if (!r.Ok) ng = true;
                    if (Util.IsValid(r.Translation2nd) && r.Translation2nd != 0f) second = true;
                }
                string suffix = "";
                if (!second && a) suffix = "_EA";
                else if (!second && c) suffix = "_EC";
                else if (!second && ff) suffix = "_EF";
                else if (ng) suffix = "_NG";
                var ci = new CheckedItem { Text = "   " + f.Id + suffix, IsFeature = true, OpName = opName, FeatureID = f.Id };
                checkedListBoxOperation.Items.Add(ci, f.IsFeatureCorrection);
            }
        }

        private void checkedListBoxOperation_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (_filling) return;
            bool on = e.NewValue == CheckState.Checked;
            var item = checkedListBoxOperation.Items[e.Index] as CheckedItem;
            if (item == null) return;
            AlignSession s = AppEnv.Session;
            if (!item.IsFeature)
            {
                AngleGroup ag;
                if (s.Angles.TryGet(comboBoxAngleGroup.Text, out ag))
                    foreach (OperationItem it in ag.Ops)
                        if (it.OpName == item.OpName) { it.CalcInOperation = on; break; }
                // 바로 아래에 이어진 형상 항목을 같은 상태로 맞춘다
                for (int i = e.Index + 1; i < checkedListBoxOperation.Items.Count; i++)
                {
                    var f = checkedListBoxOperation.Items[i] as CheckedItem;
                    if (f == null || !f.IsFeature) break;
                    checkedListBoxOperation.SetItemChecked(i, on);
                }
            }
            else
            {
                OperationGroup g;
                if (s.Ops.TryGet(item.OpName, out g))
                    foreach (NcFeature f in g.Features)
                        if (f.Id == item.FeatureID) { f.IsFeatureCorrection = on; break; }
            }
        }
    }
}
