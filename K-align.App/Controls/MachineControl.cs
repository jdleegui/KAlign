using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>작업자 PC 1대와 가공기 10대(5x2) 배치도. 전송 중에는 대상 가공기가 깜박인다.</summary>
    internal class MachineControl : UserControl
    {
        private readonly string[] tokenMachineInfo = { "", "", "", "" };
        private Rectangle _pc;
        private readonly Rectangle[] _machines = new Rectangle[10];
        private bool _blinkOn;
        private bool _isRunning;
        private Color _glowColor = ThemeColors.crOk;
        private Timer _blinkTimer;
        private int _activeMachineIndex = -1;

        public MachineControl()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            ResizeRedraw = true;
            SetMachineName("40A-1");
        }

        private void LayoutControls()
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            if (W <= 0 || H <= 0) return;
            int senderCol = W * 22 / 100;
            int senderSize = Math.Max(48, Math.Min(Math.Min(senderCol, H) * 70 / 100, 110));
            _pc = new Rectangle((senderCol - senderSize) / 2, (H - senderSize) / 2 - 8, senderSize, senderSize);
            int cols = 5, rows = 2, gapV = 36;
            int areaH = H * 78 / 100;
            int topMargin = (H - areaH) / 2;
            int cellW = (W - senderCol - 10) / cols;
            int cellH = (areaH - gapV) / rows;
            int size = Math.Max(36, Math.Min(Math.Min(cellW, cellH) * 75 / 100, 96));
            for (int i = 0; i < 10; i++)
            {
                int col = i % cols, row = i / cols;
                _machines[i] = new Rectangle(senderCol + col * cellW + (cellW - size) / 2, topMargin + row * (cellH + gapV) + (cellH - size) / 2, size, size);
            }
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); LayoutControls(); Invalidate(); }

        private int ColumnCenterX(int col) { return _machines[col].Left + _machines[col].Width / 2; }
        private int BackboneY { get { return _pc.Top + _pc.Height / 2; } }

        private void activeMachine(int machineIndex, bool bActive)
        {
            if (bActive) _activeMachineIndex = machineIndex;
            else if (_activeMachineIndex == machineIndex) _activeMachineIndex = -1;
            Invalidate();
        }

        public void SetMachineName(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            string[] arr = Regex.Replace(name, "(?<=\\d)(?=[A-Za-z])|(?<=[A-Za-z])(?=\\d)|-", " ").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (arr.Length > 0) tokenMachineInfo[0] = arr[0];
            if (arr.Length > 1) tokenMachineInfo[1] = arr[1];
            if (arr.Length > 2) tokenMachineInfo[2] = arr[2];
            if (_activeMachineIndex > -1) activeMachine(_activeMachineIndex, false);
            int n;
            if (int.TryParse(tokenMachineInfo[2], out n)) activeMachine(n - 1, true);   // 원본은 int.Parse (예외 가능)
        }

        public void Run(bool bStart = true)
        {
            if (bStart)
            {
                if (_blinkTimer == null)
                {
                    _blinkTimer = new Timer { Interval = 400 };
                    _blinkTimer.Tick += BlinkTimer_Tick;
                }
                _isRunning = true;
                _blinkTimer.Start();
            }
            else
            {
                _isRunning = false;
                _blinkOn = true;
                _glowColor = ThemeColors.crOk;
                if (_blinkTimer != null) _blinkTimer.Stop();
                Invalidate();
            }
        }

        private void BlinkTimer_Tick(object sender, EventArgs e)
        {
            if (!_isRunning) return;
            _blinkOn = !_blinkOn;
            _glowColor = _blinkOn ? ThemeColors.crOk : Color.Transparent;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_machines[0].Width == 0) LayoutControls();
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // 연결선: PC → 가로 줄기 → 각 열 → 가공기
            int y = BackboneY;
            using (var pen = new Pen(Color.FromArgb(180, 196, 224), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, _pc.Right, y, ColumnCenterX(4), y);
                for (int i = 0; i < _machines.Length; i++)
                {
                    int x = ColumnCenterX(i % 5);
                    g.DrawLine(pen, x, y, x, _machines[i].Top + _machines[i].Height / 2);
                }
            }

            for (int j = 0; j < _machines.Length; j++)
            {
                bool active = j == _activeMachineIndex;
                DrawMachine(g, _machines[j], active);
                if (active) DrawGlow(g, _machines[j], _glowColor);
            }
            DrawPc(g, _pc);

            DrawName(g, _pc, "작업자 PC", false, false);
            for (int k = 0; k < _machines.Length; k++)
                DrawName(g, _machines[k], tokenMachineInfo[0] + tokenMachineInfo[1] + "-" + (k + 1), k < 5, k == _activeMachineIndex);
        }

        private static void DrawPc(Graphics g, Rectangle r)
        {
            using (GraphicsPath p = UiKit.RoundRect(r, 14f))
            using (var br = new LinearGradientBrush(r, Color.FromArgb(76, 140, 255), Color.FromArgb(32, 82, 196), 60f))
                g.FillPath(br, p);
            float s = r.Width * 0.6f;
            UiKit.DrawIcon(g, IconKind.Terminal, new RectangleF(r.X + (r.Width - s) / 2f, r.Y + (r.Height - s) / 2f, s, s), Color.White, 1.8f);
        }

        private static void DrawMachine(Graphics g, Rectangle r, bool active)
        {
            using (GraphicsPath p = UiKit.RoundRect(r, 12f))
            {
                using (var br = new SolidBrush(active ? Color.FromArgb(236, 253, 243) : ThemeColors.crCardFill)) g.FillPath(br, p);
                using (var pen = new Pen(active ? ThemeColors.crOk : Color.FromArgb(203, 213, 230), active ? 2.2f : 1.4f)) g.DrawPath(pen, p);
            }
            // 단순한 가공기 그림: 몸체, 문, 제어반, 표시등
            Color ink = active ? Color.FromArgb(21, 128, 61) : Color.FromArgb(100, 116, 139);
            float u = r.Width / 24f;
            using (var pen = new Pen(ink, Math.Max(1.5f, u * 1.1f)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var br = new SolidBrush(ink))
            {
                g.DrawRectangle(pen, r.X + 4.5f * u, r.Y + 5f * u, 15f * u, 12f * u);          // 몸체
                g.DrawRectangle(pen, r.X + 7f * u, r.Y + 7.5f * u, 7f * u, 7f * u);             // 창
                g.FillRectangle(br, r.X + 16f * u, r.Y + 8f * u, 2f * u, 2f * u);              // 표시등
                g.FillRectangle(br, r.X + 16f * u, r.Y + 12f * u, 2f * u, 2f * u);
                g.DrawLine(pen, r.X + 7f * u, r.Y + 19.5f * u, r.X + 17f * u, r.Y + 19.5f * u); // 받침
            }
        }

        private static void DrawGlow(Graphics g, Rectangle rect, Color glow)
        {
            if (glow.A == 0) return;
            for (int i = 1; i <= 6; i++)
            {
                using (var pen = new Pen(Color.FromArgb(Math.Max(4, 54 - i * 8), glow), i * 2))
                {
                    pen.LineJoin = LineJoin.Round;
                    using (GraphicsPath p = UiKit.RoundRect(new RectangleF(rect.X - i, rect.Y - i, rect.Width + i * 2, rect.Height + i * 2), 12f + i))
                        g.DrawPath(pen, p);
                }
            }
        }

        private static void DrawName(Graphics g, Rectangle target, string text, bool top, bool active)
        {
            if (string.IsNullOrEmpty(text)) return;
            int gap = 6, h = 22;
            var rc = top ? new Rectangle(target.Left - 10, target.Top - h - gap, target.Width + 20, h)
                         : new Rectangle(target.Left - 10, target.Bottom + gap, target.Width + 20, h);
            TextRenderer.DrawText(g, text, active ? UiKit.Bold : UiKit.Small, rc, active ? ThemeColors.crOk : ThemeColors.crTextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _blinkTimer != null) { _blinkTimer.Stop(); _blinkTimer.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
