using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>
    /// 면 이미지 위에 홀 마커(OK 초록, NG 빨강, ERROR 보라, 측정 없음 회색 점)를 그린다.
    /// 휠로 확대·축소(마우스 위치 기준), 왼쪽 버튼 끌기로 이동, 마커 위에 마우스를 올리면 번호와 상태를 말풍선으로 보여 준다.
    /// 마커 클릭은 SpotClicked 로 알린다. 이미지는 한 번 읽어 두고 화면 크기에 맞춰 그린다.
    /// </summary>
    internal class HoleMapView : Control
    {
        public static readonly Color ColOk = Color.FromArgb(34, 160, 84), ColNg = Color.FromArgb(220, 38, 38), ColErr = Color.FromArgb(147, 51, 234),
                                     ColNone = Color.FromArgb(148, 163, 184);

        private Image _img;
        private float _zoom = 1f;             // 이미지 1px 가 화면 몇 px 인가
        private PointF _origin;               // 이미지 (0,0) 의 화면 위치
        private bool _fitted, _drag;
        private Point _dragStart; private PointF _originStart;
        private List<HoleStatus> _holes = new List<HoleStatus>();
        private HoleStatus _hover, _selected;
        private string _emptyText = "";

        public event Action<HoleStatus> SpotClicked;
        public bool ShowLabels = true;           // 번호 글자를 항상 표시(false 면 NG·ERROR 만)
        public bool OnlyProblems;                // true 면 NG·ERROR 홀만 그림
        public float MarkerScale = 1f;

        public HoleMapView()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Color.FromArgb(11, 30, 51);
            TabStop = true;
        }

        public HoleStatus Selected { get { return _selected; } set { _selected = value; Invalidate(); } }

        public void SetFace(string imageFile, List<HoleStatus> holes, string emptyText)
        {
            Image old = _img;
            _img = null;
            if (!string.IsNullOrEmpty(imageFile) && System.IO.File.Exists(imageFile))
            {
                using (var src = Image.FromFile(imageFile)) _img = new Bitmap(src);
            }
            if (old != null) old.Dispose();
            _holes = holes ?? new List<HoleStatus>();
            _emptyText = emptyText ?? "";
            _hover = null; _selected = null; _fitted = false;
            Fit();
            Invalidate();
        }

        public void SetHoles(List<HoleStatus> holes) { _holes = holes ?? new List<HoleStatus>(); _hover = null; Invalidate(); }

        /// <summary>화면에 이미지 전체가 보이게 맞춘다.</summary>
        public void Fit()
        {
            if (_img == null || Width < 10 || Height < 10) return;
            _zoom = Math.Min((Width - 8f) / _img.Width, (Height - 8f) / _img.Height);
            _origin = new PointF((Width - _img.Width * _zoom) / 2f, (Height - _img.Height * _zoom) / 2f);
            _fitted = true;
        }

        /// <summary>그 홀이 화면 가운데 오도록 확대한다.</summary>
        public void FocusOn(HoleStatus h, float minZoomFactor = 2.2f)
        {
            if (_img == null || h == null || h.Spot == null) return;
            float fit = Math.Min((Width - 8f) / _img.Width, (Height - 8f) / _img.Height);
            _zoom = Math.Max(_zoom, fit * minZoomFactor);
            _origin = new PointF(Width / 2f - h.Spot.X * _zoom, Height / 2f - h.Spot.Y * _zoom);
            _selected = h; _fitted = false;
            Invalidate();
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); if (_fitted) Fit(); Invalidate(); }

        private PointF ToScreen(float x, float y) { return new PointF(_origin.X + x * _zoom, _origin.Y + y * _zoom); }

        private static Color ColorOf(HoleState s)
        {
            switch (s) { case HoleState.Ok: return ColOk; case HoleState.Ng: return ColNg; case HoleState.Error: return ColErr; default: return ColNone; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (_img == null)
            {
                using (var br = new SolidBrush(Color.FromArgb(176, 193, 226)))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(string.IsNullOrEmpty(_emptyText) ? "이미지가 없습니다." : _emptyText, UiKit.Body, br, ClientRectangle, sf);
                return;
            }
            g.DrawImage(_img, new RectangleF(_origin.X, _origin.Y, _img.Width * _zoom, _img.Height * _zoom));

            // 마커 크기: 확대할수록 커지되 너무 커지지 않게. 이미지 픽셀 기준 반지름 18px 가 기본.
            float baseR = Math.Max(7f, Math.Min(26f, 18f * _zoom)) * MarkerScale;
            // NG·ERROR 를 마지막에 그려 겹칠 때 위에 보이게 한다
            for (int pass = 0; pass < 3; pass++)
            {
                foreach (HoleStatus h in _holes)
                {
                    if (h.Spot == null) continue;
                    HoleState st = h.State;
                    int rank = st == HoleState.Error || st == HoleState.Ng ? 2 : (st == HoleState.Ok ? 1 : 0);
                    if (rank != pass) continue;
                    if (OnlyProblems && rank < 2) continue;
                    PointF p = ToScreen(h.Spot.X, h.Spot.Y);
                    if (p.X < -40 || p.Y < -40 || p.X > Width + 40 || p.Y > Height + 40) continue;
                    DrawMarker(g, h, p, baseR);
                }
            }
            if (_hover != null && _hover.Spot != null) DrawTip(g, _hover);
        }

        private void DrawMarker(Graphics g, HoleStatus h, PointF p, float r)
        {
            Color c = ColorOf(h.State);
            bool problem = h.State == HoleState.Ng || h.State == HoleState.Error;
            if (h.State == HoleState.None) r *= 0.55f;
            if (problem)
            {
                // 문제 홀은 바깥에 반투명 후광을 더해 멀리서도 보이게 한다
                using (var halo = new SolidBrush(Color.FromArgb(70, c))) g.FillEllipse(halo, p.X - r * 1.9f, p.Y - r * 1.9f, r * 3.8f, r * 3.8f);
            }
            using (var fill = new SolidBrush(Color.FromArgb(h.State == HoleState.None ? 200 : 105, c)))
                g.FillEllipse(fill, p.X - r, p.Y - r, r * 2, r * 2);
            using (var pen = new Pen(Color.White, problem ? 3f : 2f))
                g.DrawEllipse(pen, p.X - r, p.Y - r, r * 2, r * 2);
            using (var pen2 = new Pen(c, problem ? 2.2f : 1.5f))
                g.DrawEllipse(pen2, p.X - r + 1.5f, p.Y - r + 1.5f, r * 2 - 3, r * 2 - 3);
            if (h == _selected)
                using (var sel = new Pen(Color.FromArgb(255, 213, 79), 3f) { DashStyle = DashStyle.Dash })
                    g.DrawEllipse(sel, p.X - r * 1.5f, p.Y - r * 1.5f, r * 3f, r * 3f);
            if (h.Spot.TipOnly && h.State != HoleState.None)
                using (var tip = new Pen(Color.FromArgb(200, 255, 255, 255), 1f) { DashStyle = DashStyle.Dot })
                    g.DrawEllipse(tip, p.X - r - 4, p.Y - r - 4, r * 2 + 8, r * 2 + 8);
            // 번호 글자: 문제 홀은 항상, 정상 홀은 확대했을 때 또는 ShowLabels 일 때
            bool label = problem || (ShowLabels && _zoom > 0.55f) || h == _selected || h == _hover;
            if (label && h.State != HoleState.None)
            {
                float fs = Math.Max(8f, Math.Min(15f, 8.5f + _zoom * 3.2f));
                using (var f = new Font(UiKit.FontName, fs, FontStyle.Bold))
                {
                    SizeF sz = g.MeasureString(h.HoleId, f);
                    var rc = new RectangleF(p.X + r + 3, p.Y - sz.Height / 2, sz.Width + 6, sz.Height);
                    using (var bg = new SolidBrush(Color.FromArgb(problem ? 235 : 205, 8, 22, 38))) g.FillRectangle(bg, rc);
                    using (var pen = new Pen(c, 1.5f)) g.DrawRectangle(pen, rc.X, rc.Y, rc.Width, rc.Height);
                    g.DrawString(h.HoleId, f, Brushes.White, rc.X + 3, rc.Y);
                }
            }
        }

        private static string StateText(HoleState s)
        {
            switch (s) { case HoleState.Ok: return "OK"; case HoleState.Ng: return "NG"; case HoleState.Error: return "ERROR"; default: return "측정 없음"; }
        }

        private void DrawTip(Graphics g, HoleStatus h)
        {
            PointF p = ToScreen(h.Spot.X, h.Spot.Y);
            string line1 = h.HoleId + "   " + StateText(h.State) + (h.Ops.Count > 0 ? "   공정 " + string.Join(", ", h.Ops.ToArray()) : "");
            var lines = new List<string> { line1 };
            if (!string.IsNullOrEmpty(h.Spot.Name)) lines.Add(h.Spot.Name);
            int shown = 0;
            foreach (ItemStatus i in h.Items)
            {
                if (i.State == HoleState.Ok && h.State != HoleState.Ok) continue;
                if (shown++ >= 6) { lines.Add("…"); break; }
                lines.Add(i.Parameter + "  " + (i.State == HoleState.Ok ? "OK" : (i.Why.Length > 0 ? i.Why : "NG")) + "  보정후 " + i.CorrectedDeviation.ToString("0.000"));
            }
            float w = 0, hgt = 0;
            foreach (string l in lines) { SizeF sz = g.MeasureString(l, UiKit.Body); w = Math.Max(w, sz.Width); hgt += sz.Height; }
            var rc = new RectangleF(p.X + 22, p.Y + 18, w + 16, hgt + 12);
            if (rc.Right > Width - 4) rc.X = Math.Max(4, p.X - 22 - rc.Width);
            if (rc.Bottom > Height - 4) rc.Y = Math.Max(4, p.Y - 18 - rc.Height);
            using (var bg = new SolidBrush(Color.FromArgb(240, 8, 22, 38))) g.FillRectangle(bg, rc);
            using (var pen = new Pen(ColorOf(h.State), 2f)) g.DrawRectangle(pen, rc.X, rc.Y, rc.Width, rc.Height);
            float y = rc.Y + 6;
            for (int i = 0; i < lines.Count; i++)
            {
                g.DrawString(lines[i], i == 0 ? UiKit.Bold : UiKit.Body, Brushes.White, rc.X + 8, y);
                y += g.MeasureString(lines[i], UiKit.Body).Height;
            }
        }

        private HoleStatus HitTest(Point pt)
        {
            if (_img == null) return null;
            float r = Math.Max(10f, Math.Min(30f, 18f * _zoom * MarkerScale) + 4f);
            HoleStatus best = null; double bd = r * r;
            foreach (HoleStatus h in _holes)
            {
                if (h.Spot == null) continue;
                if (OnlyProblems && h.State != HoleState.Ng && h.State != HoleState.Error) continue;
                PointF p = ToScreen(h.Spot.X, h.Spot.Y);
                double d = (p.X - pt.X) * (p.X - pt.X) + (p.Y - pt.Y) * (p.Y - pt.Y);
                if (d <= bd) { bd = d; best = h; }
            }
            return best;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_img == null) return;
            float fit = Math.Min((Width - 8f) / _img.Width, (Height - 8f) / _img.Height);
            float nz = _zoom * (e.Delta > 0 ? 1.18f : 1f / 1.18f);
            nz = Math.Max(fit * 0.9f, Math.Min(fit * 14f, nz));
            // 마우스 아래 이미지 점이 움직이지 않게
            float ix = (e.X - _origin.X) / _zoom, iy = (e.Y - _origin.Y) / _zoom;
            _zoom = nz; _origin = new PointF(e.X - ix * _zoom, e.Y - iy * _zoom);
            _fitted = false; Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button == MouseButtons.Left) { _drag = true; _dragStart = e.Location; _originStart = _origin; }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_drag)
            {
                _origin = new PointF(_originStart.X + e.X - _dragStart.X, _originStart.Y + e.Y - _dragStart.Y);
                _fitted = false; Cursor = Cursors.SizeAll; Invalidate(); return;
            }
            HoleStatus h = HitTest(e.Location);
            if (h != _hover) { _hover = h; Cursor = h != null ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool moved = Math.Abs(e.X - _dragStart.X) + Math.Abs(e.Y - _dragStart.Y) > 4;
            _drag = false; Cursor = _hover != null ? Cursors.Hand : Cursors.Default;
            if (e.Button == MouseButtons.Left && !moved)
            {
                HoleStatus h = HitTest(e.Location);
                _selected = h; Invalidate();
                Action<HoleStatus> cb = SpotClicked; if (cb != null && h != null) cb(h);
            }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (_hover != null) { _hover = null; Invalidate(); } }
        protected override void OnDoubleClick(EventArgs e) { base.OnDoubleClick(e); Fit(); Invalidate(); }

        protected override void Dispose(bool disposing) { if (disposing && _img != null) { _img.Dispose(); _img = null; } base.Dispose(disposing); }

        /// <summary>현재 보이는 그대로 PNG 로 저장하기 위한 렌더. 이미지 전체를 지정 폭으로 그려 준다.</summary>
        public Bitmap RenderFull(int width)
        {
            if (_img == null) return null;
            float sc = width / (float)_img.Width;
            var bmp = new Bitmap(width, (int)Math.Round(_img.Height * sc));
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                float oz = _zoom; PointF oo = _origin; HoleStatus ohv = _hover; HoleStatus osel = _selected;
                _zoom = sc; _origin = PointF.Empty; _hover = null; _selected = null;
                g.DrawImage(_img, 0, 0, bmp.Width, bmp.Height);
                float baseR = Math.Max(7f, Math.Min(26f, 18f * sc)) * MarkerScale;
                for (int pass = 0; pass < 3; pass++)
                    foreach (HoleStatus h in _holes)
                    {
                        if (h.Spot == null) continue;
                        int rank = h.State == HoleState.Error || h.State == HoleState.Ng ? 2 : (h.State == HoleState.Ok ? 1 : 0);
                        if (rank != pass || (OnlyProblems && rank < 2)) continue;
                        DrawMarker(g, h, ToScreen(h.Spot.X, h.Spot.Y), baseR);
                    }
                _zoom = oz; _origin = oo; _hover = ohv; _selected = osel;
            }
            return bmp;
        }
    }
}
