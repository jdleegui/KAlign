using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using KAlign.Core.Model;

namespace KAlign.App
{
    /// <summary>측정 데이터: 형상 목록 + 선택 형상의 측정 항목 표</summary>
    internal class WorkView_MainCMMData : UserControl
    {
        private readonly ListView listViewFeature;
        private readonly Panel listFrame;
        private readonly Label listCaption;
        private readonly DataGridView dgvDetail;
        private readonly Label emptyHint;

        public WorkView_MainCMMData()
        {
            SuspendLayout();
            Size = new Size(860, 540);
            BackColor = Color.White;
            Font = UiKit.Body;

            listCaption = UiKit.MakeLabel("형상 목록", true);
            listViewFeature = new ListView
            {
                Font = UiKit.Body, MultiSelect = false, HideSelection = false, BorderStyle = BorderStyle.None,
                BackColor = Color.White, ForeColor = ThemeColors.crText,
                View = View.Details, HeaderStyle = ColumnHeaderStyle.None, FullRowSelect = true
            };
            listViewFeature.Columns.Add("", 160, HorizontalAlignment.Left);
            listViewFeature.SelectedIndexChanged += listViewFeature_SelectedIndexChanged;
            // 행 높이를 키우기 위한 빈 이미지 목록
            listViewFeature.SmallImageList = new ImageList { ImageSize = new Size(1, 26) };
            listFrame = UiKit.Framed(listViewFeature);

            dgvDetail = new DataGridView();
            GridStyle.Apply(dgvDetail, 30);
            dgvDetail.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvDetail.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            foreach (string h in new[] { "항목", "측정값", "기준값", "상한공차", "하한공차", "편차", "판정" })
            {
                int i = dgvDetail.Columns.Add(h, h);
                dgvDetail.Columns[i].MinimumWidth = 60;
                dgvDetail.Columns[i].FillWeight = h == "항목" ? 90 : 100;
            }

            emptyHint = new Label
            {
                Text = "왼쪽 '데이터 열기'로 측정 파일을 불러오세요.", ForeColor = ThemeColors.crTextMuted, Font = UiKit.Medium,
                AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.White
            };

            Controls.Add(emptyHint);
            Controls.Add(dgvDetail);
            Controls.Add(listFrame);
            Controls.Add(listCaption);
            Resize += WorkView_MainCMMData_Resize;
            ResumeLayout(false);
            WorkView_MainCMMData_Resize(null, null);
        }

        private void WorkView_MainCMMData_Resize(object sender, EventArgs e)
        {
            const int m = 14;
            listCaption.Location = new Point(m + 2, m);
            listFrame.SetBounds(m, listCaption.Bottom + 6, 168,Math.Max(0, ClientSize.Height - listCaption.Bottom - 6 - m));
            if (listViewFeature.Columns.Count > 0) listViewFeature.Columns[0].Width = Math.Max(40, listViewFeature.ClientSize.Width - 4);
            dgvDetail.SetBounds(listFrame.Right + m, m, Math.Max(0, ClientSize.Width - listFrame.Right - m * 2), Math.Max(0, ClientSize.Height - m * 2));
            emptyHint.Bounds = dgvDetail.Bounds;
            emptyHint.Visible = listViewFeature.Items.Count == 0;
        }

        /// <summary>목록만 갱신한다. 표는 비우지 않는다(원본 동작).</summary>
        public void UpdateViewerContents()
        {
            listViewFeature.Items.Clear();
            foreach (CmmFeature f in AppEnv.Session.Cmm.InOrder)
                listViewFeature.Items.Add(f.Id + f.Description).Tag = f;
            emptyHint.Visible = listViewFeature.Items.Count == 0;
        }

        private void listViewFeature_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (listViewFeature.SelectedItems.Count == 0) return;
            CmmFeature f = listViewFeature.SelectedItems[0].Tag as CmmFeature;
            if (f == null) return;
            dgvDetail.Rows.Clear();
            foreach (Measurement m in f.Measurements)
            {
                dgvDetail.Rows.Add(m.ParameterName, Num(m.MeasuredValue), Num(m.NominalValue), Num(m.UpperToleranceLimit),
                                   Num(m.LowerToleranceLimit), Num(m.Deviation), m.Result);
            }
        }

        private static string Num(float v) { return v.ToString(CultureInfo.CurrentCulture); }

        internal void SelectFirst()
        {
            if (listViewFeature.Items.Count > 0) listViewFeature.Items[0].Selected = true;
        }
    }
}
