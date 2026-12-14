using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KAlign.App
{
    internal enum IconKind
    {
        None, Dashboard, Chart, Code, Send, Gear, Folder, Play, Save, ArrowLeft, ArrowRight, Check, List, Terminal, Info
    }

    /// <summary>글꼴, 둥근 사각형, 벡터 아이콘, 앱 로고, 제목 표시줄 색 등 화면 공통 도구.</summary>
    internal static class UiKit
    {
        public const string FontName = "맑은 고딕";
        public static readonly Font Regular = new Font(FontName, 9f);
        public static readonly Font Body = new Font(FontName, 9.5f);
        public static readonly Font Medium = new Font(FontName, 10f);
        public static readonly Font Bold = new Font(FontName, 9.5f, FontStyle.Bold);
        public static readonly Font Title = new Font(FontName, 10.5f, FontStyle.Bold);
        public static readonly Font Small = new Font(FontName, 8.5f);
        public static readonly Font Big = new Font(FontName, 18f, FontStyle.Bold);
        public static readonly Font Mono = new Font("Consolas", 10f);

        // ------------------------------------------------------------------ 도형
        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            float d = Math.Max(0.01f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Label MakeLabel(string text, bool muted = false)
        {
            return new Label { Text = text, AutoSize = true, Font = UiKit.Body, ForeColor = muted ? ThemeColors.crTextMuted : ThemeColors.crText, BackColor = Color.Transparent };
        }

        public static ComboBox MakeCombo(int height = 28)
        {
            // 시스템 모양(테두리와 화살표 포함)을 그대로 쓴다. 글꼴만 맞춘다.
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = UiKit.Body, IntegralHeight = false, ItemHeight = 20 };
            c.GotFocus += delegate { if (c.DropDownStyle == ComboBoxStyle.DropDownList && c.Parent != null) c.SelectionLength = 0; };
            return c;
        }

        /// <summary>안쪽 컨트롤에 1px 테두리를 둘러 주는 틀. 위치와 크기는 반환된 틀에 지정한다.</summary>
        public static Panel Framed(Control inner)
        {
            var p = new Panel { BackColor = ThemeColors.crBorder, Padding = new Padding(1) };
            inner.Dock = DockStyle.Fill;
            p.Controls.Add(inner);
            return p;
        }

        // ------------------------------------------------------------------ 아이콘 (24x24 격자 기준 선 그림)
        public static void DrawIcon(Graphics g, IconKind kind, RectangleF r, Color color, float stroke = 2f)
        {
            if (kind == IconKind.None) return;
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(r.Width, r.Height) / 24f;
            g.TranslateTransform(r.X + (r.Width - 24f * s) / 2f, r.Y + (r.Height - 24f * s) / 2f);
            g.ScaleTransform(s, s);
            using (var pen = new Pen(color, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var br = new SolidBrush(color))
            {
                switch (kind)
                {
                    case IconKind.Dashboard:
                        foreach (var rc in new[] { new RectangleF(3, 3, 8, 8), new RectangleF(13, 3, 8, 5), new RectangleF(13, 10, 8, 11), new RectangleF(3, 13, 8, 8) })
                            using (GraphicsPath p = RoundRect(rc, 1.6f)) g.DrawPath(pen, p);
                        break;
                    case IconKind.Chart:
                        foreach (var rc in new[] { new RectangleF(4, 13, 4, 8), new RectangleF(10, 8, 4, 13), new RectangleF(16, 3, 4, 18) })
                            using (GraphicsPath p = RoundRect(rc, 1.2f)) g.DrawPath(pen, p);
                        break;
                    case IconKind.Code:
                        g.DrawLines(pen, new[] { new PointF(8, 7), new PointF(3, 12), new PointF(8, 17) });
                        g.DrawLines(pen, new[] { new PointF(16, 7), new PointF(21, 12), new PointF(16, 17) });
                        g.DrawLine(pen, 14, 5, 10, 19);
                        break;
                    case IconKind.Send:
                        g.DrawPolygon(pen, new[] { new PointF(3, 11), new PointF(21, 3), new PointF(14, 21), new PointF(11, 13) });
                        g.DrawLine(pen, 11, 13, 21, 3);
                        break;
                    case IconKind.Gear:
                        using (var spoke = new Pen(color, 3.6f) { StartCap = LineCap.Flat, EndCap = LineCap.Flat })
                            for (int i = 0; i < 8; i++)
                            {
                                double a = i * Math.PI / 4;
                                g.DrawLine(spoke, 12 + (float)Math.Cos(a) * 8f, 12 + (float)Math.Sin(a) * 8f, 12 + (float)Math.Cos(a) * 10.5f, 12 + (float)Math.Sin(a) * 10.5f);
                            }
                        g.DrawEllipse(pen, 5.5f, 5.5f, 13f, 13f);
                        g.DrawEllipse(pen, 9.2f, 9.2f, 5.6f, 5.6f);
                        break;
                    case IconKind.Folder:
                        g.DrawPolygon(pen, new[] { new PointF(3, 6), new PointF(9.5f, 6), new PointF(12, 9), new PointF(21, 9), new PointF(21, 19), new PointF(3, 19) });
                        break;
                    case IconKind.Play:
                        var tri = new[] { new PointF(8, 5), new PointF(19, 12), new PointF(8, 19) };
                        g.FillPolygon(br, tri);
                        g.DrawPolygon(pen, tri);
                        break;
                    case IconKind.Save:
                        using (GraphicsPath p = RoundRect(new RectangleF(4, 4, 16, 16), 2f)) g.DrawPath(pen, p);
                        g.DrawRectangle(pen, 8, 4, 8, 5);
                        g.DrawRectangle(pen, 7, 13, 10, 7);
                        break;
                    case IconKind.ArrowLeft:
                        g.DrawLine(pen, 20, 12, 5, 12);
                        g.DrawLines(pen, new[] { new PointF(11, 6), new PointF(5, 12), new PointF(11, 18) });
                        break;
                    case IconKind.ArrowRight:
                        g.DrawLine(pen, 4, 12, 19, 12);
                        g.DrawLines(pen, new[] { new PointF(13, 6), new PointF(19, 12), new PointF(13, 18) });
                        break;
                    case IconKind.Check:
                        g.DrawLines(pen, new[] { new PointF(5, 12.5f), new PointF(10, 17.5f), new PointF(19, 7) });
                        break;
                    case IconKind.List:
                        for (int i = 0; i < 3; i++)
                        {
                            g.FillEllipse(br, 3.5f, 5.5f + i * 6f, 2.6f, 2.6f);
                            g.DrawLine(pen, 9, 6.8f + i * 6f, 21, 6.8f + i * 6f);
                        }
                        break;
                    case IconKind.Terminal:
                        using (GraphicsPath p = RoundRect(new RectangleF(3, 4, 18, 16), 2.4f)) g.DrawPath(pen, p);
                        g.DrawLines(pen, new[] { new PointF(7, 9), new PointF(11, 12), new PointF(7, 15) });
                        g.DrawLine(pen, 13, 15, 17, 15);
                        break;
                    case IconKind.Info:
                        g.DrawEllipse(pen, 3f, 3f, 18f, 18f);
                        g.DrawLine(pen, 12, 11, 12, 16.5f);
                        g.FillEllipse(br, 10.9f, 6.9f, 2.2f, 2.2f);
                        break;
                }
            }
            g.Restore(st);
        }

        // ------------------------------------------------------------------ 로고
        public static void DrawLogo(Graphics g, Rectangle r)
        {
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (GraphicsPath p = RoundRect(r, r.Width * 0.24f))
            using (var br = new LinearGradientBrush(r, Color.FromArgb(76, 140, 255), Color.FromArgb(32, 82, 196), 45f))
                g.FillPath(br, p);
            using (var f = new Font("Segoe UI", r.Height * 0.52f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString("K", f, Brushes.White, new RectangleF(r.X - r.Width * 0.02f, r.Y - r.Height * 0.02f, r.Width, r.Height), sf);
            float d = r.Width * 0.15f;
            using (var dot = new SolidBrush(Color.FromArgb(94, 234, 212)))
                g.FillEllipse(dot, r.Right - d * 1.9f, r.Bottom - d * 1.9f, d, d);
            g.Restore(st);
        }

        public static Bitmap LogoBitmap(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                DrawLogo(g, new Rectangle(0, 0, size, size));
            }
            return bmp;
        }

        private static Icon _appIcon;
        public static Icon AppIcon
        {
            get
            {
                if (_appIcon == null)
                {
                    using (Bitmap b = LogoBitmap(32))
                    {
                        IntPtr h = b.GetHicon();
                        _appIcon = (Icon)Icon.FromHandle(h).Clone();
                        DestroyIcon(h);
                    }
                }
                return _appIcon;
            }
        }

        /// <summary>PNG 압축 방식의 .ico 파일을 만든다(16~256). 개발용: K-align.exe --make-icon 경로</summary>
        public static void WriteIco(string path)
        {
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
            var datas = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++)
                using (Bitmap b = LogoBitmap(sizes[i]))
                using (var ms = new MemoryStream())
                {
                    b.Save(ms, ImageFormat.Png);
                    datas[i] = ms.ToArray();
                }
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    byte sz = (byte)(sizes[i] >= 256 ? 0 : sizes[i]);
                    w.Write(sz); w.Write(sz); w.Write((byte)0); w.Write((byte)0);
                    w.Write((short)1); w.Write((short)32);
                    w.Write(datas[i].Length); w.Write(offset);
                    offset += datas[i].Length;
                }
                for (int i = 0; i < sizes.Length; i++) w.Write(datas[i]);
            }
        }

        // ------------------------------------------------------------------ 제목 표시줄 (Windows 11)
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private static int Colorref(Color c) { return c.R | (c.G << 8) | (c.B << 16); }

        /// <summary>제목 표시줄을 헤더 색과 맞춘다. 지원하지 않는 Windows 에서는 아무 일도 하지 않는다.</summary>
        public static void StyleTitleBar(Form f, Color caption, Color text)
        {
            try
            {
                int dark = 1;
                DwmSetWindowAttribute(f.Handle, 20, ref dark, 4);              // 버튼 아이콘을 밝게
                int c = Colorref(caption), t = Colorref(text);
                DwmSetWindowAttribute(f.Handle, 35, ref c, 4);                 // 캡션 색
                DwmSetWindowAttribute(f.Handle, 36, ref t, 4);                 // 캡션 글자색
                DwmSetWindowAttribute(f.Handle, 34, ref c, 4);                 // 테두리 색
            }
            catch { }
        }
    }
}
