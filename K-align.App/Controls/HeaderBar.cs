using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>상단 남색 그라데이션 띠: 로고와 앱 이름. 탭 버튼은 이 위에 올린다.</summary>
    internal class HeaderBar : Panel
    {
        public string Title { get; set; }
        public string Subtitle { get; set; }

        public HeaderBar()
        {
            Title = "K-align";
            Subtitle = "";
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (ClientRectangle.Width <= 0 || ClientRectangle.Height <= 0) return;
            using (var br = new LinearGradientBrush(ClientRectangle, ThemeColors.crHeaderLeft, ThemeColors.crHeaderRight, 0f))
                e.Graphics.FillRectangle(br, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            int logo = 40;
            UiKit.DrawLogo(g, new Rectangle(18, (Height - logo) / 2, logo, logo));
            using (var f = new Font(UiKit.FontName, 14f, FontStyle.Bold))
                TextRenderer.DrawText(g, Title, f, new Point(70, 9), ThemeColors.crTextOnDark, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Subtitle, UiKit.Small, new Point(71, 36), ThemeColors.crTextOnDarkMuted, TextFormatFlags.NoPadding);
        }
    }
}
