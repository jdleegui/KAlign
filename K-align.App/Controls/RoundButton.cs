using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace KAlign.App
{
    internal enum ButtonKind { Primary, Secondary, Ghost }

    /// <summary>둥근 버튼. Primary(파란 채움) / Secondary(흰 바탕 + 테두리) / Ghost(어두운 헤더 위 반투명) + 선택적 아이콘.</summary>
    internal class RoundButton : Button
    {
        private bool _over, _down;
        private ButtonKind _kind = ButtonKind.Secondary;
        private IconKind _icon = IconKind.None;
        private bool _iconRight;

        // 이전 코드와의 호환용(모양은 Kind 로 결정한다)
        public Color BorderColor { get; set; }
        public int BorderThickness { get; set; }
        public int CornerRadius { get; set; }

        public ButtonKind Kind { get { return _kind; } set { _kind = value; Invalidate(); } }
        public IconKind Icon { get { return _icon; } set { _icon = value; Invalidate(); } }
        public bool IconRight { get { return _iconRight; } set { _iconRight = value; Invalidate(); } }

        public RoundButton()
        {
            BorderColor = ThemeColors.crBorder;
            BorderThickness = 1;
            CornerRadius = 16;
            UseVisualStyleBackColor = false;
            FlatStyle = FlatStyle.Flat;
            Font = UiKit.Body;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>주요 동작 버튼(파란 채움)으로 만든다.</summary>
        public void ApplyBlue(int borderThickness = 1)
        {
            Kind = ButtonKind.Primary;
            Font = UiKit.Bold;
        }

        protected override void OnMouseEnter(EventArgs e) { _over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _over = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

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

            bool over = _over && Enabled, down = _down && Enabled;
            Color fill, border, fore;
            if (!Enabled)
            {
                fill = Color.FromArgb(Kind == ButtonKind.Ghost ? 18 : 255, ThemeColors.crBorder);
                border = Color.FromArgb(0, 0, 0, 0);
                fore = ThemeColors.crTextMuted;
            }
            else if (Kind == ButtonKind.Primary)
            {
                fill = down ? ThemeColors.crAccentDown : over ? ThemeColors.crAccentHover : ThemeColors.crAccent;
                border = fill;
                fore = Color.White;
            }
            else if (Kind == ButtonKind.Ghost)
            {
                fill = Color.FromArgb(down ? 70 : over ? 48 : 24, 255, 255, 255);
                border = Color.FromArgb(over ? 120 : 76, 255, 255, 255);
                fore = Color.White;
            }
            else
            {
                fill = down ? ThemeColors.crAccentSoft : over ? Color.FromArgb(240, 245, 255) : Color.White;
                border = (over || (Focused && ShowFocusCues)) ? ThemeColors.crAccent : Color.FromArgb(203, 213, 230);
                fore = over ? ThemeColors.crAccentDown : ThemeColors.crText;
            }

            var rc = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
            float radius = Math.Min(CornerRadius > 0 ? CornerRadius / 2f : 8f, Math.Min(Width, Height) / 2f);
            using (GraphicsPath path = UiKit.RoundRect(rc, radius))
            {
                using (var br = new SolidBrush(fill)) g.FillPath(br, path);
                if (border.A > 0) using (var pen = new Pen(border, 1f)) g.DrawPath(pen, path);
            }

            // 내용(아이콘 + 글자)을 가운데로
            const int iconSize = 18, gap = 7;
            bool hasIcon = Icon != IconKind.None;
            Size ts = string.IsNullOrEmpty(Text) ? Size.Empty : TextRenderer.MeasureText(g, Text, Font, new Size(Width, Height), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int total = ts.Width + (hasIcon ? iconSize + (ts.Width > 0 ? gap : 0) : 0);
            int x = Math.Max(6, (Width - total) / 2);
            if (hasIcon && !IconRight)
            {
                UiKit.DrawIcon(g, Icon, new RectangleF(x, (Height - iconSize) / 2f, iconSize, iconSize), fore, 2f);
                x += iconSize + gap;
            }
            if (ts.Width > 0)
            {
                var tr = new Rectangle(x, 0, Math.Max(1, Math.Min(ts.Width + 2, Width - x - 4)), Height);
                TextRenderer.DrawText(g, Text, Font, tr, fore, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                x += ts.Width + gap;
            }
            if (hasIcon && IconRight)
                UiKit.DrawIcon(g, Icon, new RectangleF(x, (Height - iconSize) / 2f, iconSize, iconSize), fore, 2f);
        }
    }
}
