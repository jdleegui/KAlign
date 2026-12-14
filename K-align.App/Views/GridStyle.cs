using System;
using System.Drawing;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>두 표(측정 데이터, 비교 리포트)가 공유하는 밝은 DataGridView 스타일: 연한 머리글, 가로선만, 줄무늬 행.</summary>
    internal static class GridStyle
    {
        public static void Apply(DataGridView dgv, int rowHeight)
        {
            dgv.Font = UiKit.Body;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToResizeRows = false;
            dgv.AllowUserToDeleteRows = false;
            dgv.RowHeadersVisible = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.MultiSelect = false;
            dgv.ReadOnly = true;
            dgv.BorderStyle = BorderStyle.None;
            dgv.BackgroundColor = Color.White;
            dgv.GridColor = ThemeColors.crGridLine;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.EnableHeadersVisualStyles = false;

            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgv.ColumnHeadersHeight = 38;
            DataGridViewCellStyle h = dgv.ColumnHeadersDefaultCellStyle;
            h.BackColor = ThemeColors.crGridHeader;
            h.ForeColor = ThemeColors.crGridHeaderText;
            h.SelectionBackColor = ThemeColors.crGridHeader;
            h.SelectionForeColor = ThemeColors.crGridHeaderText;
            h.Font = new Font(UiKit.FontName, 9f, FontStyle.Bold);
            h.Padding = new Padding(0);
            h.Alignment = DataGridViewContentAlignment.MiddleCenter;
            h.WrapMode = DataGridViewTriState.False;

            DataGridViewCellStyle c = dgv.DefaultCellStyle;
            c.BackColor = Color.White;
            c.ForeColor = ThemeColors.crText;
            c.SelectionBackColor = ThemeColors.crSelect;
            c.SelectionForeColor = ThemeColors.crText;
            c.Alignment = DataGridViewContentAlignment.MiddleCenter;
            c.Padding = new Padding(4, 0, 4, 0);
            dgv.AlternatingRowsDefaultCellStyle.BackColor = ThemeColors.crRowAlt;
            dgv.RowTemplate.Height = Math.Max(rowHeight, 28);
        }
    }
}
