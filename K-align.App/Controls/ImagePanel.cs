using System.Drawing;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>공정별 썸네일 이미지 목록</summary>
    internal class ImagePanel : UserControl
    {
        private readonly FlowLayoutPanel _flow;

        public ImagePanel()
        {
            Size = new Size(412, 560);
            _flow = new FlowLayoutPanel
            {
                AutoScroll = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                Dock = DockStyle.Fill,
                BackColor = ThemeColors.crCardFill,
                ForeColor = ThemeColors.crText
            };
            Controls.Add(_flow);
            BackColor = ThemeColors.crBorder;
            Padding = new Padding(1);
        }

        public int GetImageCount() { return _flow.Controls.Count; }

        public void AddImage(string filePath, string name)
        {
            int w = _flow.Width - 20 - SystemInformation.VerticalScrollBarWidth;
            if (w < 40) w = 240 - SystemInformation.VerticalScrollBarWidth;   // 폭 0 으로 추가되는 경우 대비
            int h = (int)(w * 3.0 / 4.0);
            Image img;
            try
            {
                // 파일을 잠그지 않도록 복사본을 쓴다
                using (var src = Image.FromFile(filePath)) img = new Bitmap(src);
            }
            catch { return; }

            var item = new Panel { Width = w, Height = h + 28, Margin = new Padding(8), BackColor = Color.White, Padding = new Padding(4) };
            var pic = new PictureBox { Image = img, SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill, BackColor = Color.White };
            var lbl = new Label
            {
                Text = name,
                TextAlign = ContentAlignment.MiddleCenter,
                Dock = DockStyle.Bottom,
                Height = 24,
                Font = UiKit.Bold,
                ForeColor = ThemeColors.crAccentDown,
                BackColor = ThemeColors.crAccentSoft
            };
            item.Controls.Add(pic);
            item.Controls.Add(lbl);
            _flow.Controls.Add(item);
        }

        public void ClearImages()
        {
            foreach (Control c in _flow.Controls)
            {
                foreach (Control cc in c.Controls)
                {
                    var pb = cc as PictureBox;
                    if (pb != null && pb.Image != null) pb.Image.Dispose();
                }
            }
            _flow.Controls.Clear();
        }
    }
}
