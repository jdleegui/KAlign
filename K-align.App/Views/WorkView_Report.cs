using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using KAlign.Core.Common;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.App
{
    /// <summary>비교 리포트: 측정값/보정 결과 표, 요약, 공정별 썸네일 (ui_spec 2.14, 3.1)</summary>
    internal class WorkView_Report : UserControl
    {
        public const int Height_Info_Area = 96;
        public event Action<string> onChangedGroupViewReport;

        private readonly ImagePanel imagePanelOperation;
        internal readonly DataGridView dgvDetail;
        private readonly Panel groupBox_Result;
        private readonly StatCard cardTotal, cardOk, cardNg;
        private readonly Label labelNgJump;
        internal readonly ComboBox comboBoxNG;
        private readonly RoundButton btnRetryMatching;
        private readonly RoundButton btnHoleMap;

        private string LastUpdateOperationName = "";
        private string LastUpdateFeatureID = "";
        private NcFeature LastUpdateFeature;
        private bool PrevVisibleStatus;

        public WorkView_Report()
        {
            SuspendLayout();
            Size = new Size(1088, 609);
            BackColor = Color.White;
            Font = UiKit.Body;

            imagePanelOperation = new ImagePanel { Location = new Point(0, 0), Size = new Size(260, 451) };

            dgvDetail = new DataGridView { Location = new Point(266, 0), Size = new Size(819, 451) };
            GridStyle.Apply(dgvDetail, 28);
            dgvDetail.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            string[] heads = { "공정번호", "형상", "항목", "측정값", "기준값", "상한공차", "하한공차", "편차", "판정", "보정값", "측정보정", "편차보정", "판정보정" };
            foreach (string h in heads) dgvDetail.Columns.Add(h, h);
            for (int i = 0; i < dgvDetail.ColumnCount; i++)
            {
                dgvDetail.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                dgvDetail.Columns[i].Width = 92;
                dgvDetail.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
            }
            dgvDetail.Columns[0].Width = 110;
            dgvDetail.Columns[2].Width = 100;
            dgvDetail.Columns[9].Width = 130;
            dgvDetail.Columns[12].Width = 120;

            groupBox_Result = new Panel { BackColor = Color.White };
            cardTotal = new StatCard { Caption = "전체 형상", Value = "0", Accent = ThemeColors.crAccent };
            cardOk = new StatCard { Caption = "보정 OK", Value = "0", Accent = ThemeColors.crOk };
            cardNg = new StatCard { Caption = "보정 NG / ERROR", Value = "0/0", Accent = ThemeColors.crDanger };
            labelNgJump = UiKit.MakeLabel("NG 공정 바로가기", true);
            comboBoxNG = UiKit.MakeCombo();
            comboBoxNG.SelectedIndexChanged += comboBoxNG_SelectedIndexChanged;
            btnRetryMatching = new RoundButton { Text = "재보정", Size = new Size(110, 40), Kind = ButtonKind.Primary, Icon = IconKind.Play, Visible = false };
            btnRetryMatching.Click += delegate { UpdateUI(); };
            // NG 공정 바로가기 옆: 형상 지도 열기. 홀 지도 파일(HoleMap 폴더)이 없으면 숨긴다.
            btnHoleMap = new RoundButton { Text = "형상 지도", Size = new Size(110, 28), Kind = ButtonKind.Secondary, Icon = IconKind.Chart, Visible = HoleMapData.Available };
            btnHoleMap.Click += delegate { ShowHoleMap(); };
            groupBox_Result.Controls.Add(btnHoleMap);
            groupBox_Result.Controls.Add(btnRetryMatching);
            groupBox_Result.Controls.Add(comboBoxNG);
            groupBox_Result.Controls.Add(labelNgJump);
            groupBox_Result.Controls.Add(cardNg);
            groupBox_Result.Controls.Add(cardOk);
            groupBox_Result.Controls.Add(cardTotal);
            groupBox_Result.Resize += delegate { LayoutResult(); };

            Controls.Add(groupBox_Result);
            Controls.Add(dgvDetail);
            Controls.Add(imagePanelOperation);
            Resize += WorkView_Report_Resize;
            VisibleChanged += WorkView_Report_VisibleChanged;
            ResumeLayout(false);
            WorkView_Report_Resize(null, null);
        }

        // 개발용: 행 색 집계와 NG/ERROR 행 위치로 스크롤
        internal string DevRowSummary(bool scroll)
        {
            int ng = 0, err = 0, first = -1;
            foreach (DataGridViewRow r in dgvDetail.Rows)
            {
                Color c = r.DefaultCellStyle.BackColor;
                if (c == ThemeColors.crdgvNGLine) { ng++; if (first < 0) first = r.Index; }
                else if (c == ThemeColors.crdgvERRORLine) { err++; if (first < 0) first = r.Index; }
            }
            if (scroll && first >= 0)
            {
                // 표가 아직 그려지지 않았거나 행이 많아 표시 공간이 없으면 스크롤을 건너뛴다(개발용 캡처 보조)
                try
                {
                    dgvDetail.FirstDisplayedScrollingRowIndex = Math.Max(0, first - 3);
                    dgvDetail.FirstDisplayedScrollingColumnIndex = 8;
                }
                catch (InvalidOperationException) { }
            }
            return "rows=" + dgvDetail.Rows.Count + " ngRows=" + ng + " errRows=" + err;
        }

        public void sendChangedGroupViewReport(string groupName)
        {
            Action<string> h = onChangedGroupViewReport;
            if (h != null) h(groupName);
        }

        private void WorkView_Report_Resize(object sender, EventArgs e)
        {
            const int m = 14;
            imagePanelOperation.Left = m;
            imagePanelOperation.Width = imagePanelOperation.GetImageCount() > 0 ? 260 : 0;
            imagePanelOperation.Top = m;
            imagePanelOperation.Height = Math.Max(0, ClientSize.Height - Height_Info_Area - m);
            dgvDetail.Left = imagePanelOperation.GetImageCount() > 0 ? imagePanelOperation.Right + m : m;
            dgvDetail.Width = Math.Max(0, ClientSize.Width - dgvDetail.Left - m);
            dgvDetail.Top = imagePanelOperation.Top;
            dgvDetail.Height = imagePanelOperation.Height;
            groupBox_Result.SetBounds(m, dgvDetail.Bottom + m, Math.Max(0, ClientSize.Width - m * 2), Height_Info_Area - m);
            LayoutResult();
        }

        // 요약 카드 3장과 NG 바로가기를 한 줄로 배치한다
        private void LayoutResult()
        {
            if (groupBox_Result == null || cardTotal == null) return;
            int h = groupBox_Result.ClientSize.Height, w = groupBox_Result.ClientSize.Width;
            int right = w;
            if (btnRetryMatching.Visible) { btnRetryMatching.Location = new Point(right - btnRetryMatching.Width, (h - btnRetryMatching.Height) / 2); right = btnRetryMatching.Left - 12; }
            int mapW = btnHoleMap.Visible ? btnHoleMap.Width + 8 : 0;
            comboBoxNG.SetBounds(Math.Max(0, right - 130 - mapW), h - 28 - 12, 130, 28);
            labelNgJump.Location = new Point(comboBoxNG.Left, 10);
            if (btnHoleMap.Visible) btnHoleMap.Location = new Point(comboBoxNG.Right + 8, comboBoxNG.Top);
            right = comboBoxNG.Left - 14;
            int cw = Math.Max(120, Math.Min(190, (right - 20) / 3));
            cardTotal.SetBounds(0, 0, cw, h);
            cardOk.SetBounds(cw + 10, 0, cw, h);
            cardNg.SetBounds((cw + 10) * 2, 0, cw, h);
        }

        private void WorkView_Report_VisibleChanged(object sender, EventArgs e)
        {
            if (Visible && !PrevVisibleStatus) UpdateUI();
            PrevVisibleStatus = Visible;
        }

        /// <summary>항목별 편차 보정 전/후 그래프 창을 연다. 지금 선택한 공정을 처음 값으로 쓴다(계산한 결과를 읽기만 한다).</summary>
        internal void ShowDevChart()
        {
            string op = string.IsNullOrEmpty(LastUpdateOperationName) ? "전체" : LastUpdateOperationName;
            using (var f = new FrmDevChart(op)) f.ShowDialog(FindForm());
        }

        /// <summary>NG 형상 지도 창을 연다. 지금 선택한 공정(과 형상)으로 시작하고, 보정 결과는 읽기만 한다.</summary>
        internal void ShowHoleMap()
        {
            if (!HoleMapData.Available) { Msg.Show(HoleMapData.LoadError.Length > 0 ? HoleMapData.LoadError : "홀 지도 파일이 없습니다."); return; }
            if (AppEnv.Session.ComputeStep < 2 || AppEnv.Session.Ops.Count == 0) { Msg.Show("보정 결과가 없습니다. 메인에서 측정 데이터를 열고 매칭을 실행하세요."); return; }
            string op = string.IsNullOrEmpty(LastUpdateOperationName) ? "전체" : LastUpdateOperationName;
            string feat = LastUpdateFeature != null ? LastUpdateFeature.Id : null;
            using (var f = new FrmHoleMap(op, feat)) f.ShowDialog(FindForm());
        }

        public void onReportMenuChanged(object sender, WorkMenu_Report.ReportMemuChangedEventArgs e)
        {
            LastUpdateOperationName = e.Operation;
            LastUpdateFeatureID = e.FeatureID;
            LastUpdateFeature = e.Feature;
            UpdateUI();
        }

        public void UpdateUI()
        {
            if (string.IsNullOrEmpty(LastUpdateOperationName)) return;
            AlignSession s = AppEnv.Session;
            dgvDetail.SuspendLayout();
            dgvDetail.Rows.Clear();
            comboBoxNG.Items.Clear();
            if (LastUpdateOperationName == "전체")
            {
                if (LastUpdateFeature == null && LastUpdateFeatureID == "전체")
                    foreach (KeyValuePair<string, OperationGroup> kv in s.Ops.Pairs)
                        foreach (NcFeature f in kv.Value.Features) addCMMDataFeature(kv.Value, kv.Key, f);
            }
            else
            {
                OperationGroup g;
                if (s.Ops.TryGet(LastUpdateOperationName, out g))
                {
                    if (LastUpdateFeatureID == "전체")
                        foreach (NcFeature f in g.Features) addCMMDataFeature(g, LastUpdateOperationName, f);
                    else if (LastUpdateFeature != null)
                        addCMMDataFeature(g, LastUpdateOperationName, LastUpdateFeature);
                }
            }
            dgvDetail.ResumeLayout(true);
            resetComboBoxNGItem();
            btnHoleMap.Visible = HoleMapData.Available;
            LayoutResult();
            cardTotal.Value = s.Total.ToString(CultureInfo.InvariantCulture);
            cardOk.Value = (s.Total - s.Ng - s.Error).ToString(CultureInfo.InvariantCulture);
            cardNg.Value = s.Ng + " / " + s.Error;
            dgvDetail.ClearSelection();
            dgvDetail.CurrentCell = null;
            updateOperationImage(LastUpdateOperationName);
        }

        private void resetComboBoxNGItem()
        {
            comboBoxNG.Items.Clear();
            foreach (string g in AppEnv.Session.NgGroups)
                if (comboBoxNG.FindString(g) < 0) comboBoxNG.Items.Add(g);
        }

        private static string F3(float v)
        {
            return v.ToString("F3", CultureInfo.CurrentCulture);
        }

        private static string AxisText(Axis a)
        {
            switch (a)
            {
                case Axis.X: return "X";
                case Axis.MinusX: return "-X";
                case Axis.Y: return "Y";
                case Axis.MinusY: return "-Y";
                case Axis.Z: return "Z";
                case Axis.MinusZ: return "-Z";
                default: return "";
            }
        }

        private void addCMMDataFeature(OperationGroup group, string groupID, NcFeature feature)
        {
            if (feature.Results.Count <= 0 || feature.RefCmm.Count <= 0) return;
            string arg = !string.IsNullOrEmpty(group.AngleA) ? "A" + group.AngleA : "B" + group.AngleB;
            foreach (CorrectedResult r in feature.Results)
            {
                string arg2 = "", arg3 = "";
                int ai = r.ParameterName == "X" ? 0 : r.ParameterName == "Y" ? 1 : r.ParameterName == "Z" ? 2 : -1;
                if (ai >= 0)
                {
                    arg2 = AxisText(group.AxisMap[ai]);
                    if (group.Invert[ai]) arg3 = "(<->)";
                }
                string text = Util.IsValid(r.TranslationAngle) ? F3((float)Math.Round(r.TranslationAngle, 3)) : F3(0f);
                bool flag = Util.IsValid(r.Translation2nd) && r.Translation2nd != 0f;
                if (Util.IsValid(r.Translation1st) && r.Translation1st != 0f) text += "/" + F3((float)Math.Round(r.Translation1st, 3));
                else if (flag) text += "/" + F3(0f);
                if (flag) text += "/" + F3((float)Math.Round(r.Translation2nd, 3));

                int index = dgvDetail.Rows.Add(
                    groupID + "(" + arg + ")", r.FeatureId, r.ParameterName + "(" + arg2 + ")" + arg3,
                    F3(r.MeasuredValue), F3(r.NominalValue), F3(r.Upper), F3(r.Lower), F3(r.Deviation), r.CmmResult,
                    text, F3(r.CorrectedValue), F3(r.CorrectedDeviation), r.Ok ? "OK" : F3(r.CorrectedResultValue));
                DataGridViewRow row = dgvDetail.Rows[index];
                if (!flag && r.ErrAngle) { row.Cells[12].Value = "ERROR_ANGLE"; row.DefaultCellStyle.BackColor = ThemeColors.crdgvERRORLine; continue; }
                if (!flag && r.ErrCoordinate) { row.Cells[12].Value = "ERROR_COORD"; row.DefaultCellStyle.BackColor = ThemeColors.crdgvERRORLine; continue; }
                if (flag && r.ErrFeature) { row.Cells[12].Value = "ERROR_FEATURE"; row.DefaultCellStyle.BackColor = ThemeColors.crdgvERRORLine; continue; }
                if (!r.Ok) row.DefaultCellStyle.BackColor = ThemeColors.crdgvNGLine;
                else row.Cells[12].Value = getOKResultText(r.Upper, r.Lower, r.CorrectedDeviation);
            }
        }

        private static string getOKResultText(float upper, float lower, float dev)
        {
            if (dev == 0f) return "0.000";
            if (dev < 0f)
            {
                int n = (int)Math.Ceiling(Math.Abs(dev) / Math.Abs(lower) * 4f);
                n = Math.Max(0, Math.Min(n, 4));
                return new string('-', n) + "|";
            }
            int p = (int)Math.Ceiling(dev / Math.Abs(upper) * 4f);
            p = Math.Max(0, Math.Min(p, 4));
            return "|" + new string('+', p);
        }

        // ------------------------------------------------------------------ 썸네일
        private void updateOperationImage(string op)
        {
            imagePanelOperation.ClearImages();
            string root = AppEnv.OpenedImageFolder;
            if (string.IsNullOrEmpty(op) || op == "전체")
            {
                if (!string.IsNullOrEmpty(root) && Directory.Exists(root))
                    foreach (string d in Directory.GetDirectories(root)) addImageItem(d, Path.GetFileName(d));
            }
            else
            {
                OperationGroup g;
                if (AppEnv.Session.Ops.TryGet(op, out g) && !string.IsNullOrEmpty(root))
                {
                    string cuttingNo = g.CuttingNo.Replace("T", "");
                    addImageItem(Path.Combine(root, cuttingNo), cuttingNo);
                }
            }
            WorkView_Report_Resize(null, null);
        }

        private void addImageItem(string path, string cuttingNo)
        {
            if (!Directory.Exists(path)) return;
            foreach (string f in Directory.GetFiles(path)) imagePanelOperation.AddImage(f, "T" + cuttingNo);
        }

        private void comboBoxNG_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(comboBoxNG.Text)) sendChangedGroupViewReport(comboBoxNG.Text);
        }
    }
}
