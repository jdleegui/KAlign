using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>제목이 있는 둥근 흰색 상자(GroupBox 대체). 자식 컨트롤은 절대 위치로 올린다. 제목 줄은 위쪽 34px.</summary>
    internal class SectionBox : Panel
    {
        public const int TitleHeight = 34;
        public string Caption { get; set; }
        public float Radius { get; set; }

        public SectionBox()
        {
            BackColor = Color.White;
            Caption = "";
            Radius = 9f;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : SystemColors.Control);
            if (Width < 4 || Height < 4) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rc = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
            using (GraphicsPath p = UiKit.RoundRect(rc, Radius))
            {
                using (var br = new SolidBrush(BackColor)) g.FillPath(br, p);
                using (var pen = new Pen(ThemeColors.crBorder)) g.DrawPath(pen, p);
            }
        }

        // 제목 글자는 배경이 아니라 본 그리기에서 그린다. 자식 버튼이 부모 배경을 대신 그릴 때 글자 조각이 딸려 오지 않게 하기 위해서다.
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!string.IsNullOrEmpty(Caption))
                TextRenderer.DrawText(e.Graphics, Caption, UiKit.Bold, new Rectangle(14, 4, Width - 28, TitleHeight - 6), ThemeColors.crText,
                    TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }
}
