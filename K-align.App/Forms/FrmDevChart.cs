using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using KAlign.Core.Engine;

namespace KAlign.App
{
    /// <summary>항목별 편차 보정 전/후 그래프 창. 비교 리포트의 "편차 그래프" 버튼으로 연다.
    /// 값은 세션의 보정 결과에서 읽기만 한다. 공정 선택, 항목/공정 보기, 정렬, NG만 보기, PNG 저장을 제공한다.</summary>
    internal class FrmDevChart : Form
    {
        private readonly DevChart chart;
        private readonly ComboBox comboOp, comboView, comboSort;
        private readonly CheckBox ckbNg;
        private readonly Label labelSummary, labelNote;
        private readonly StatCard cardTotal, cardImp, cardNg, cardMean;
        private readonly RoundButton btnSave, btnClose;
        private readonly Panel chartFrame;
        private List<DevRow> _all = new List<DevRow>();
        private int _skipped;

        public FrmDevChart(string initialOp)
        {
            Font = UiKit.Body;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(1120, 700);
            MinimumSize = new Size(860, 480);
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "항목별 편차 보정 전/후 그래프";
            Icon = UiKit.AppIcon;
            BackColor = ThemeColors.crBackgroundMainForm;
            ShowInTaskbar = false;

            cardTotal = new StatCard { Caption = "표시 항목", Value = "0", Accent = ThemeColors.crAccent, Size = new Size(170, 66) };
            cardImp = new StatCard { Caption = "NG → OK 개선", Value = "0", Accent = ThemeColors.crOk, Size = new Size(170, 66) };
            cardNg = new StatCard { Caption = "NG 건수 (전 → 후)", Value = "0 → 0", Accent = ThemeColors.crDanger, Size = new Size(190, 66) };
            cardMean = new StatCard { Caption = "평균 |편차| (전 → 후)", Value = "-", Accent = Color.FromArgb(217, 119, 6), Size = new Size(260, 66) };

            Label lOp = UiKit.MakeLabel("공정", true), lView = UiKit.MakeLabel("보기", true), lSort = UiKit.MakeLabel("정렬", true);
            comboOp = UiKit.MakeCombo(); comboOp.Width = 230;
            comboView = UiKit.MakeCombo(); comboView.Width = 110; comboView.Items.AddRange(new object[] { "항목별", "공정별" }); comboView.SelectedIndex = 0;
            comboSort = UiKit.MakeCombo(); comboSort.Width = 150; comboSort.Items.AddRange(new object[] { "개선량 큰 순", "보정 후 편차 큰 순", "악화·NG 먼저", "측정 순서" }); comboSort.SelectedIndex = 0;
            ckbNg = new CheckBox { Text = "보정 전/후 NG만", AutoSize = true, ForeColor = ThemeColors.crText, BackColor = Color.Transparent };

            labelSummary = new Label { AutoSize = false, Font = UiKit.Body, ForeColor = ThemeColors.crText, BackColor = Color.Transparent };
            labelNote = new Label { AutoSize = false, Font = UiKit.Small, ForeColor = ThemeColors.crTextMuted, BackColor = Color.Transparent };

            chart = new DevChart();
            chartFrame = UiKit.Framed(chart);

            btnSave = new RoundButton { Text = "PNG 저장", Size = new Size(120, 38), Kind = ButtonKind.Secondary, Icon = IconKind.Save };
            btnSave.Click += delegate { SavePng(); };
            btnClose = new RoundButton { Text = "닫기", Size = new Size(110, 38), Kind = ButtonKind.Primary };
            btnClose.Click += delegate { Close(); };

            // 공정 목록
            AlignSession s = AppEnv.Session;
            comboOp.Items.Add(new ComboBoxItem { Text = "전체", Tag = "전체" });
            foreach (KeyValuePair<string, KAlign.Core.Model.OperationGroup> kv in s.Ops.Pairs)
                comboOp.Items.Add(new ComboBoxItem { Text = kv.Key, Tag = kv.Key });
            int sel = 0;
            for (int i = 0; i < comboOp.Items.Count; i++) if ((string)((ComboBoxItem)comboOp.Items[i]).Tag == initialOp) { sel = i; break; }
            comboOp.SelectedIndex = sel;

            EventHandler reload = delegate { Reload(); };
            comboOp.SelectedIndexChanged += delegate { LoadData(); Reload(); };
            comboView.SelectedIndexChanged += reload; comboSort.SelectedIndexChanged += reload; ckbNg.CheckedChanged += reload;

            Controls.AddRange(new Control[] { lOp, comboOp, lView, comboView, lSort, comboSort, ckbNg, cardTotal, cardImp, cardNg, cardMean, labelSummary, chartFrame, labelNote, btnSave, btnClose });
            Resize += delegate { DoLayout(lOp, lView, lSort); };
            DoLayout(lOp, lView, lSort);
            LoadData();
            Reload();
        }

        private void DoLayout(Label lOp, Label lView, Label lSort)
        {
            const int m = 16;
            int x = m, y = 14;
            cardTotal.Location = new Point(x, y); x = cardTotal.Right + 10;
            cardImp.Location = new Point(x, y); x = cardImp.Right + 10;
            cardNg.Location = new Point(x, y); x = cardNg.Right + 10;
            cardMean.Location = new Point(x, y);
            y = cardTotal.Bottom + 12;
            x = m;
            lOp.Location = new Point(x, y + 5); comboOp.Location = new Point(lOp.Right + 6, y + 1); x = comboOp.Right + 18;
            lView.Location = new Point(x, y + 5); comboView.Location = new Point(lView.Right + 6, y + 1); x = comboView.Right + 18;
            lSort.Location = new Point(x, y + 5); comboSort.Location = new Point(lSort.Right + 6, y + 1); x = comboSort.Right + 18;
            ckbNg.Location = new Point(x, y + 4);
            int top = comboOp.Bottom + 10;
            btnClose.Location = new Point(ClientSize.Width - m - btnClose.Width, ClientSize.Height - m - btnClose.Height);
            btnSave.Location = new Point(btnClose.Left - 10 - btnSave.Width, btnClose.Top);
            labelNote.SetBounds(m, btnClose.Top - 2, Math.Max(0, btnSave.Left - m - 12), btnClose.Height + 2);
            labelSummary.SetBounds(m, top, ClientSize.Width - m * 2, 22);
            chartFrame.SetBounds(m, labelSummary.Bottom + 4, ClientSize.Width - m * 2, Math.Max(0, btnClose.Top - 10 - (labelSummary.Bottom + 4)));
        }

        private void LoadData()
        {
            var ci = comboOp.SelectedItem as ComboBoxItem;
            _all = DevData.Build(AppEnv.Session, ci == null ? "전체" : (string)ci.Tag, out _skipped);
        }

        private static string F(double v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }

        private void Reload()
        {
            if (comboView == null || chart == null) return;
            var items = new List<DevRow>();
            foreach (DevRow r in _all) if (!ckbNg.Checked || !r.BeforeOk || !r.AfterOk) items.Add(r);

            int imp = 0, ngB = 0, ngA = 0, worse = 0; double sb = 0, sa = 0;
            foreach (DevRow r in items)
            {
                if (r.Improved) imp++;
                if (!r.BeforeOk) ngB++;
                if (!r.AfterOk) ngA++;
                if (r.Worse) worse++;
                sb += Math.Abs(r.Before); sa += Math.Abs(r.After);
            }
            cardTotal.Value = items.Count.ToString(CultureInfo.InvariantCulture);
            cardImp.Value = imp.ToString(CultureInfo.InvariantCulture);
            cardNg.Value = ngB + " → " + ngA;
            cardMean.Value = items.Count == 0 ? "-" : F(sb / items.Count) + " → " + F(sa / items.Count);

            bool groups = comboView.SelectedIndex == 1;
            List<DevRow> show = groups ? DevData.ByGroup(items) : items;
            Sort(show, comboSort.SelectedIndex, groups);
            string empty = AppEnv.Session.ComputeStep < 2 || AppEnv.Session.Ops.Count == 0
                ? "보정 결과가 없습니다. 메인에서 측정 데이터를 열고 매칭을 실행하세요."
                : (_all.Count == 0 ? "그래프로 그릴 항목이 없습니다." : "조건에 맞는 항목이 없습니다.");
            chart.SetData(show, groups ? DevChart.ChartMode.Groups : DevChart.ChartMode.Items, empty);

            labelSummary.Text = groups ? (show.Count + "개 공정, 막대가 짧을수록 편차가 작습니다.")
                : (show.Count + "개 항목 중 악화 " + worse + "건. 점에 마우스를 올리면 값을 볼 수 있습니다.");
            labelNote.Text = "편차는 기준값 대비 위치도/치수 편차(mm)이며, 보정 전은 측정값, 보정 후는 현재 계산한 보정값 기준입니다."
                + (_skipped > 0 ? " 각도·좌표 계산 오류 " + _skipped + "건은 보정 후 값을 믿을 수 없어 뺐습니다." : "");
        }

        private static void Sort(List<DevRow> l, int mode, bool groups)
        {
            if (mode == 0) l.Sort((a, b) => b.Gain.CompareTo(a.Gain));
            else if (mode == 1) l.Sort((a, b) => Math.Abs(b.After).CompareTo(Math.Abs(a.After)));
            else if (mode == 2) l.Sort((a, b) =>
            {
                int ka = a.AfterOk ? (a.Worse ? 1 : 2) : 0, kb = b.AfterOk ? (b.Worse ? 1 : 2) : 0;
                if (ka != kb) return ka.CompareTo(kb);
                return Math.Abs(b.After).CompareTo(Math.Abs(a.After));
            });
            // 3: 측정 순서 그대로
        }

        private void SavePng()
        {
            if (chart.Rows.Count == 0) { Msg.Show("저장할 그래프가 없습니다."); return; }
            using (var dlg = new SaveFileDialog { Filter = "PNG 이미지|*.png", FileName = "편차_보정전후_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".png", Title = "그래프 저장" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                using (Bitmap bmp = chart.RenderAll(Math.Max(1000, chart.Width)))
                    bmp.Save(dlg.FileName, ImageFormat.Png);
                OutputLog.Write("편차 그래프 저장: " + dlg.FileName);
            }
        }

        // 개발용: 화면 캡처 스크립트에서 조합을 바꿔 가며 쓴다
        internal void DevSet(int view, int sort, bool ngOnly) { comboView.SelectedIndex = view; comboSort.SelectedIndex = sort; ckbNg.Checked = ngOnly; }
        internal Bitmap DevRenderAll() { return chart.RenderAll(Math.Max(1000, chart.Width)); }
    }
}
