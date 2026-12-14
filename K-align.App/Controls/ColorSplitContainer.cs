using System.Drawing;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>분할선(여백) 색을 지정할 수 있는 SplitContainer. 카드 사이 간격으로 쓴다.</summary>
    internal class ColorSplitContainer : SplitContainer
    {
        public Color SplitterColor { get; set; }

        public ColorSplitContainer()
        {
            SplitterColor = ThemeColors.crBgSplitterLine;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var br = new SolidBrush(SplitterColor))
            {
                if (Orientation == Orientation.Horizontal)
                    e.Graphics.FillRectangle(br, 0, SplitterDistance, Width, SplitterWidth);
                else
                    e.Graphics.FillRectangle(br, SplitterDistance, 0, SplitterWidth, Height);
            }
        }
    }
}
