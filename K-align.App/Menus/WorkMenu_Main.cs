using System;
using System.Drawing;
using System.Windows.Forms;
using KAlign.Core.Config;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.App
{
    /// <summary>메인 모드 좌측 메뉴: 데이터 열기, 각도별 공정 선택, 매칭 실행</summary>
    internal class WorkMenu_Main : UserControl
    {
        public event Action onOpenedData;

        private readonly CardHeader headerCard;
        internal readonly RoundButton btnOpen;
        private readonly SectionBox groupBoxSelect;
        private readonly Label labelAngleGroup;
        internal readonly ComboBox comboBoxAngleGroup;
        internal readonly CheckedListBox checkedListBoxOperation;
        private readonly Panel listFrame;
        internal readonly RoundButton btnMatching;
        internal readonly RoundButton btnFinalSend;
        internal readonly RoundButton btnSimOnly;
        private bool _filling;

        public WorkMenu_Main()
        {
            SuspendLayout();
            Size = new Size(304, 644);
            BackColor = Color.White;
            Dock = DockStyle.Fill;
            Padding = new Padding(0);
            Font = UiKit.Body;

            headerCard = new CardHeader { Text = "데이터", Icon = IconKind.Folder };

            btnOpen = new RoundButton { Text = "데이터 열기", Size = new Size(175, 42), Icon = IconKind.Folder, Kind = ButtonKind.Secondary };
            btnOpen.Click += btnOpen_Click;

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

            btnMatching = new RoundButton { Text = "매칭 실행", Size = new Size(175, 46), Icon = IconKind.Play, Kind = ButtonKind.Primary, Font = UiKit.Bold };
            btnMatching.Click += btnMatching_Click;
            // 원본 HDIA 의 "최종 측정 전송": 보정하지 않고 지금 측정 결과만 상위 서버에 보낸다(보정 후 재측정 결과 보고용)
            btnFinalSend = new RoundButton { Text = "최종 측정 전송", Size = new Size(175, 38), Icon = IconKind.Send, Kind = ButtonKind.Secondary };
            btnFinalSend.Click += btnFinalSend_Click;

            // 보정 데이터 없이 공정별 가공 시뮬레이션만 할 때: 화면의 "NC 파일 불러오기" 로 메인·O7513·O7013 을 직접 넣는다
            btnSimOnly = new RoundButton { Text = "가공 시뮬레이션", Size = new Size(175, 38), Icon = IconKind.Play, Kind = ButtonKind.Secondary };
            btnSimOnly.Click += btnSimOnly_Click;

            Controls.Add(btnSimOnly);
            Controls.Add(btnFinalSend);
            Controls.Add(btnMatching);
            Controls.Add(groupBoxSelect);
            Controls.Add(btnOpen);
            Controls.Add(headerCard);
            Resize += WorkMenu_Main_Resize;
            ResumeLayout(false);
            WorkMenu_Main_Resize(null, null);
        }

        private void WorkMenu_Main_Resize(object sender, EventArgs e)
        {
            const int m = 14;
            int w = Math.Max(0, ClientSize.Width - m * 2);
            btnOpen.SetBounds(m, headerCard.Bottom + m, w, 42);
            btnSimOnly.SetBounds(m, ClientSize.Height - 38 - m, w, 38);
            btnFinalSend.SetBounds(m, btnSimOnly.Top - 8 - 38, w, 38);
            btnMatching.SetBounds(m, btnFinalSend.Top - 8 - 46, w, 46);
            groupBoxSelect.SetBounds(m, btnOpen.Bottom + m, w, Math.Max(0, btnMatching.Top - m - (btnOpen.Bottom + m)));
            int inner = 12;
            labelAngleGroup.Location = new Point(inner + 2, SectionBox.TitleHeight + 4);
            comboBoxAngleGroup.SetBounds(inner, labelAngleGroup.Bottom + 4, Math.Max(0, groupBoxSelect.Width - inner * 2), 28);
            listFrame.SetBounds(inner, comboBoxAngleGroup.Bottom + 10, comboBoxAngleGroup.Width, Math.Max(0, groupBoxSelect.Height - comboBoxAngleGroup.Bottom - 10 - inner));
        }

        private void btnSimOnly_Click(object sender, EventArgs e)
        {
            SimulationLauncher.Result r = SimulationLauncher.OpenBlank();
            OutputLog.Write((r.Ok ? "가공 시뮬레이션: " : "가공 시뮬레이션 실패: ") + r.Message + (r.Ok ? " (" + r.Path + ")" : ""));
            if (!r.Ok && !AppEnv.Headless) MessageBox.Show(this, r.Message, "가공 시뮬레이션", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void btnOpen_Click(object sender, EventArgs e)
        {
            Action h = onOpenedData;
            if (h != null) h();
            AfterOpened();
        }

        /// <summary>FrmOpen 처리가 끝난 뒤(취소 포함) 실행되는 부분. 데이터가 있으면 매핑하고 각도 목록을 갱신한다.</summary>
        internal void AfterOpened()
        {
            if (AppEnv.HasMatchData)
            {
                AppEnv.Session.MapFeatures();
                updateAngleGroupUI();
            }
        }

        private void updateAngleGroupUI()
        {
            _filling = true;
            comboBoxAngleGroup.Items.Clear();
            checkedListBoxOperation.Items.Clear();
            _filling = false;
            foreach (string key in AppEnv.Session.Angles.Keys) comboBoxAngleGroup.Items.Add(key);
            if (comboBoxAngleGroup.Items.Count > 0) comboBoxAngleGroup.SelectedIndex = 0;
        }

        private void comboBoxAngleGroup_SelectedIndexChanged(object sender, EventArgs e)
        {
            AlignSession s = AppEnv.Session;
            _filling = true;
            checkedListBoxOperation.Items.Clear();
            AngleGroup ag;
            if (s.Angles.TryGet(comboBoxAngleGroup.Text, out ag))
            {
                foreach (OperationItem it in ag.Ops)
                {
                    OperationGroup op;
                    if (!s.Ops.TryGet(it.OpName, out op)) continue;
                    string angle = string.IsNullOrEmpty(op.AngleA) ? op.AngleB : op.AngleA;
                    string text = s.CombineOpName(it.OpName, op.MachiningType, angle, op.CuttingNo);
                    checkedListBoxOperation.Items.Add(text, it.CalcInAngle);
                }
            }
            _filling = false;
        }

        private void checkedListBoxOperation_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (_filling) return;
            AngleGroup ag;
            if (!AppEnv.Session.Angles.TryGet(comboBoxAngleGroup.Text, out ag)) return;
            string text = checkedListBoxOperation.Items[e.Index] as string;
            if (text == null) return;
            string opName = text.Split('_')[0];
            foreach (OperationItem it in ag.Ops)
                if (it.OpName == opName) { it.CalcInAngle = e.NewValue == CheckState.Checked; break; }
        }

        /// <summary>최종 측정 전송: 보정 없이 현재 측정 결과를 서버에 보내는 화면(장비 전송)으로 간다. 측정 파일이 없으면 알린다.</summary>
        private void btnFinalSend_Click(object sender, EventArgs e)
        {
            AlignSession s = AppEnv.Session;
            if (string.IsNullOrEmpty(s.CmmCopyPath) || !System.IO.File.Exists(s.CmmCopyPath))
            {
                Msg.Show("전송할 측정 파일이 없습니다.");
                return;
            }
            s.FinalSendMode = true;
            s.MeasuredTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            GlobalEvents.RaiseModeChanged(this, eMode.eSend);
        }

        internal void RunFinalSend() { btnFinalSend_Click(null, null); }

        private void btnMatching_Click(object sender, EventArgs e)
        {
            AppEnv.Session.FinalSendMode = false;
            AlignSession s = AppEnv.Session;
            if (!AppEnv.HasMatchData)
            {
                Msg.Show("보정할 데이터가 선택되지 않았습니다.");
                return;
            }
            foreach (System.Collections.Generic.KeyValuePair<string, OperationGroup> kv in s.Ops.Pairs)
            {
                AppConfig.AxisSpec spec;
                if (!GetGroupAxis(kv.Key, out spec)) return;   // 앞선 그룹은 이미 적용된 채로 남는다(원본과 동일)
                kv.Value.AxisMap = spec.Map;
                kv.Value.Invert = spec.Invert;
            }
            // 각도 블록 전용 축 설정(ANGLE_PHxxxx). 없으면 첫 공정의 축 설정을 그대로 쓴다.
            string angErr = s.ApplyAngleAxisConfig();
            if (angErr != null) { Msg.Show(angErr); return; }
            s.ComputeAngle();
            GlobalEvents.RaiseModeChanged(this, eMode.eReport);
            s.ComputeStep = 1;
        }

        /// <summary>Config.ini 의 라인/그룹 축 설정을 읽는다. 실패하면 메시지를 띄우고 false (라인 번호가 비어 있으면 메시지 없이 false).</summary>
        private bool GetGroupAxis(string groupName, out AppConfig.AxisSpec spec)
        {
            spec = new AppConfig.AxisSpec();
            AlignSession s = AppEnv.Session;
            string line = s.LineNumber;
            if (string.IsNullOrEmpty(line)) return false;
            AppConfig cfg = AppEnv.Config;
            if (!cfg.Sections.ContainsKey(line))
            {
                Msg.Show("Config.ini 파일에 " + line + "의 축 설정이 없습니다. 오동작 가능성이 있습니다. ");
                return false;
            }
            if (!cfg.Has(line, groupName))
            {
                Msg.Show("Config.ini 파일에 " + line + "의 " + groupName + "축 설정이 없습니다. 그룹의 축을 확인해주세요.");
                return false;
            }
            string err;
            try { err = cfg.TryGetAxisSpec(line, groupName, out spec); }
            catch (FormatException) { err = "축 설정이 올바르지 않습니다. " + groupName + " 그룹의 축을 확인해주세요."; }
            if (err != null) { Msg.Show(err); return false; }
            return true;
        }
    }
}
