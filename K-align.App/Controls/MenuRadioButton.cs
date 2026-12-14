using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace KAlign.App
{
    internal enum TabVariant { Header, Segment }

    /// <summary>탭처럼 보이는 라디오 버튼. Header: 어두운 상단 띠 위의 탭 / Segment: 밝은 배경 위의 분할 버튼.</summary>
    internal class MenuRadioButton : RadioButton
    {
        private bool _over;
        private IconKind _icon = IconKind.None;
        private TabVariant _variant = TabVariant.Header;

        public IconKind Icon { get { return _icon; } set { _icon = value; Invalidate(); } }
        public TabVariant Variant { get { return _variant; } set { _variant = value; Invalidate(); } }

        public MenuRadioButton()
        {
            Appearance = Appearance.Button;
            AutoSize = false;
            TextAlign = ContentAlignment.MiddleCenter;
            FlatStyle = FlatStyle.Flat;
            Font = UiKit.Bold;
            Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        // 이전 코드와의 호환용 이름
        public void MenuButton_MouseEnter(object sender, EventArgs e) { _over = true; Invalidate(); }
        public void MenuButton_MouseLeave(object sender, EventArgs e) { _over = false; Invalidate(); }
        public void MenuButton_CheckedChanged(object sender, EventArgs e) { Invalidate(); }

        protected override void OnMouseEnter(EventArgs e) { _over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _over = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }

        private void PaintParent(Graphics g)
        {
            if (Parent == null) { g.Clear(BackColor); return; }
            GraphicsState st = g.Save();
            g.TranslateTransform(-Left, -Top);
            InvokePaintBackground(Parent, new PaintEventArgs(g, new Rectangle(Left, Top, Width, Height)));
            g.Restore(st);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            PaintParent(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            bool on = Checked;
            Color fill, fore, iconColor;
            if (Variant == TabVariant.Header)
            {
                fill = on ? Color.White : _over ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(0, 255, 255, 255);
                fore = on ? ThemeColors.crHeaderLeft : _over ? Color.White : ThemeColors.crTextOnDarkMuted;
                iconColor = on ? ThemeColors.crAccent : fore;
            }
            else
            {
                fill = on ? ThemeColors.crAccent : _over ? ThemeColors.crAccentSoft : Color.FromArgb(240, 243, 249);
                fore = on ? Color.White : _over ? ThemeColors.crAccentDown : ThemeColors.crTextMuted;
                iconColor = fore;
            }

            var rc = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
            using (GraphicsPath path = UiKit.RoundRect(rc, Math.Min(Variant == TabVariant.Header ? 10f : 8f, Height / 2f)))
            using (var br = new SolidBrush(fill))
                g.FillPath(br, path);

            const int iconSize = 18, gap = 7;
            bool hasIcon = Icon != IconKind.None;
            Size ts = TextRenderer.MeasureText(g, Text, Font, new Size(Width, Height), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int total = ts.Width + (hasIcon ? iconSize + gap : 0);
            int x = Math.Max(6, (Width - total) / 2);
            if (hasIcon)
            {
                UiKit.DrawIcon(g, Icon, new RectangleF(x, (Height - iconSize) / 2f, iconSize, iconSize), iconColor, 1.9f);
                x += iconSize + gap;
            }
            var tr = new Rectangle(x, 0, Math.Max(1, Math.Min(ts.Width + 2, Width - x - 4)), Height);
            TextRenderer.DrawText(g, Text, Font, tr, fore, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }
}
