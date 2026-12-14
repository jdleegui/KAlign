using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>카드 위쪽 제목 줄: 아이콘 + 제목 + 아래 구분선.</summary>
    internal class CardHeader : Control
    {
        private IconKind _icon = IconKind.None;
        public IconKind Icon { get { return _icon; } set { _icon = value; Invalidate(); } }

        public CardHeader()
        {
            Dock = DockStyle.Top;
            Height = 46;
            BackColor = Color.White;
            Font = UiKit.Title;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnTextChanged(System.EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(ThemeColors.crBorder)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);

            float bubble = Height * 0.6f;
            float x = 14;
            if (Icon != IconKind.None)
            {
                var br = new RectangleF(x, (Height - bubble) / 2f, bubble, bubble);
                using (var fill = new SolidBrush(ThemeColors.crAccentSoft)) g.FillEllipse(fill, br);
                float pad = bubble * 0.2f;
                UiKit.DrawIcon(g, Icon, new RectangleF(br.X + pad, br.Y + pad, br.Width - pad * 2, br.Height - pad * 2), ThemeColors.crAccent, 1.8f);
                x += bubble + 10;
            }
            Font f = Height < 40 ? UiKit.Bold : Font;
            TextRenderer.DrawText(g, Text, f, new Rectangle((int)x, 0, Width - (int)x - 8, Height - 1), ThemeColors.crText,
                TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }
}
