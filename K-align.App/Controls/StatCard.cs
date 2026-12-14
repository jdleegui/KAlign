using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>요약 수치 카드: 작은 설명 + 큰 숫자 + 왼쪽 색 막대.</summary>
    internal class StatCard : Control
    {
        private string _caption = "", _value = "0";
        private Color _accent = ThemeColors.crAccent;

        public string Caption { get { return _caption; } set { _caption = value; Invalidate(); } }
        public string Value { get { return _value; } set { _value = value; Invalidate(); } }
        public Color Accent { get { return _accent; } set { _accent = value; Invalidate(); } }

        public StatCard()
        {
            Size = new Size(160, 70);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Color.White);
            if (Width < 8 || Height < 8) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rc = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
            using (GraphicsPath p = UiKit.RoundRect(rc, 9f))
            {
                using (var br = new SolidBrush(ThemeColors.crCardFill)) g.FillPath(br, p);
                using (var pen = new Pen(ThemeColors.crBorder)) g.DrawPath(pen, p);
            }
            using (GraphicsPath bar = UiKit.RoundRect(new RectangleF(12, 14, 4, Height - 28), 2f))
            using (var br = new SolidBrush(Accent))
                g.FillPath(br, bar);
            TextRenderer.DrawText(g, Caption, UiKit.Small, new Rectangle(26, 8, Width - 32, 20), ThemeColors.crTextMuted,
                TextFormatFlags.NoPadding | TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g, Value, UiKit.Big, new Rectangle(26, 28, Width - 32, Height - 32), Accent,
                TextFormatFlags.NoPadding | TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }
}
