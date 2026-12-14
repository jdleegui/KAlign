using System;
using System.Drawing;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>NC 비교 모드 좌측 메뉴: 공정/파일 종류 선택, 저장 항목 설정, 변경 NC 저장</summary>
    internal class WorkMenu_NC : UserControl
    {
        public class NCMemuChangedEventArgs : EventArgs
        {
            public string Operation { get; private set; }
            public int FilterIndex { get; private set; }
            public NCMemuChangedEventArgs(string opName, int index) { Operation = opName; FilterIndex = index; }
        }

        public event EventHandler<NCMemuChangedEventArgs> onNCMenuChangedEvent;

        private readonly CardHeader headerCard;
        private readonly Label labelOperation;
        internal readonly ComboBox comboBoxOperation;
        private readonly Label labelFilter;
        internal readonly ComboBox comboBoxFilter;
        internal readonly RoundButton btnSetting;
        internal readonly RoundButton btnSimulate;
        internal readonly RoundButton btnSaveModifyNC;

        public WorkMenu_NC()
        {
            SuspendLayout();
            Size = new Size(306, 581);
            BackColor = Color.White;
            Dock = DockStyle.Fill;
            Padding = new Padding(0);
            Font = UiKit.Body;

            headerCard = new CardHeader { Text = "옵션", Icon = IconKind.Gear };
            labelOperation = UiKit.MakeLabel("공정", true);
            comboBoxOperation = UiKit.MakeCombo();
            comboBoxOperation.SelectedIndexChanged += delegate { select(); };
            labelFilter = UiKit.MakeLabel("보기", true);
            comboBoxFilter = UiKit.MakeCombo();
            comboBoxFilter.Items.Add("좌표계수정파일");
            comboBoxFilter.Items.Add("개별형상수정파일");
            comboBoxFilter.SelectedIndexChanged += delegate { select(); };

            btnSetting = new RoundButton { Text = "저장 항목 설정", Size = new Size(175, 44), Icon = IconKind.Gear, Kind = ButtonKind.Secondary };
            btnSetting.Click += roundButtonSetting_Click;
            btnSimulate = new RoundButton { Text = "시뮬레이션 검증", Size = new Size(175, 44), Icon = IconKind.Play, Kind = ButtonKind.Secondary };
            btnSimulate.Click += btnSimulate_Click;
            btnSaveModifyNC = new RoundButton { Text = "변경 NC 저장", Size = new Size(175, 46), Icon = IconKind.Save, Kind = ButtonKind.Primary, Font = UiKit.Bold };
            btnSaveModifyNC.Click += btnSaveModifyNC_Click;

            Controls.Add(btnSaveModifyNC);
            Controls.Add(btnSimulate);
            Controls.Add(btnSetting);
            Controls.Add(comboBoxFilter);
            Controls.Add(labelFilter);
            Controls.Add(comboBoxOperation);
            Controls.Add(labelOperation);
            Controls.Add(headerCard);
            Resize += WorkMenu_NC_Resize;
            VisibleChanged += WorkMenu_NC_VisibleChanged;
            ResumeLayout(false);
            comboBoxFilter.SelectedIndex = 0;
            WorkMenu_NC_Resize(null, null);
        }

        private void WorkMenu_NC_Resize(object sender, EventArgs e)
        {
            const int m = 14;
            int w = Math.Max(0, ClientSize.Width - m * 2);
            labelOperation.Location = new Point(m + 2, headerCard.Bottom + 14);
            comboBoxOperation.SetBounds(m, labelOperation.Bottom + 4, w, 28);
            labelFilter.Location = new Point(m + 2, comboBoxOperation.Bottom + 10);
            comboBoxFilter.SetBounds(m, labelFilter.Bottom + 4, w, 28);
            btnSaveModifyNC.SetBounds(m, ClientSize.Height - 46 - m, w, 46);
            btnSimulate.SetBounds(m, btnSaveModifyNC.Top - 10 - 44, w, 44);
            btnSetting.SetBounds(m, btnSimulate.Top - 10 - 44, w, 44);
        }

        private void WorkMenu_NC_VisibleChanged(object sender, EventArgs e)
        {
            if (Visible) updateOperationUI();
        }

        private void updateOperationUI()
        {
            comboBoxOperation.Items.Clear();
            comboBoxOperation.Items.Add("전체");
            foreach (string k in AppEnv.Session.Ops.Keys) comboBoxOperation.Items.Add(k);
            comboBoxOperation.SelectedIndex = 0;
        }

        private void select()
        {
            if (comboBoxOperation.SelectedItem != null)
                RaiseMenuSelectEvent(comboBoxOperation.SelectedItem.ToString(), comboBoxFilter.SelectedIndex);
        }

        protected virtual void RaiseMenuSelectEvent(string operation, int filterIndex)
        {
            EventHandler<NCMemuChangedEventArgs> h = onNCMenuChangedEvent;
            if (h != null) h(this, new NCMemuChangedEventArgs(operation, filterIndex));
        }

        internal void RunSave() { btnSaveModifyNC_Click(null, null); }

        private void btnSaveModifyNC_Click(object sender, EventArgs e)
        {
            var s = AppEnv.Session;
            if (s.ComputeStep == 0 || s.ModCoordinateLines.Length == 0)
            {
                OutputLog.Write("저장할 파일을 찾을 수 없습니다.");
                return;
            }
            s.SaveNc(AppEnv.ResultDir);
            if (!string.IsNullOrEmpty(s.LastSavedCoordinatePath) || !string.IsNullOrEmpty(s.LastSavedFeaturePath))
                GlobalEvents.RaiseModeChanged(this, eMode.eSend);
        }

        internal void RunSetting(Func<Form> factory)
        {
            using (Form f = factory())
            {
                if (f.ShowDialog() == DialogResult.OK)
                {
                    AppEnv.Session.RebuildNc();   // NCUpdater.Update
                    select();
                }
            }
        }

        /// <summary>변경 NC 를 저장하기 전에, 보정 전/후 NC 의 가공 거동 차이와 이상 여부를 3D 로 확인한다.</summary>
        internal void RunSimulate() { btnSimulate_Click(null, null); }

        private void btnSimulate_Click(object sender, EventArgs e)
        {
            SimulationLauncher.Result r = SimulationLauncher.Open(AppEnv.Session);
            OutputLog.Write((r.Ok ? "시뮬레이션 검증: " : "시뮬레이션 검증 실패: ") + r.Message + (r.Ok ? " (" + r.Path + ")" : ""));
            if (!r.Ok && !AppEnv.Headless) MessageBox.Show(this, r.Message, "시뮬레이션 검증", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void roundButtonSetting_Click(object sender, EventArgs e)
        {
            RunSetting(() => new FrmSaveReport());
        }
    }
}
