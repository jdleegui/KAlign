using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using KAlign.Core.Common;
using KAlign.Core.Engine;
using KAlign.Core.Model;

namespace KAlign.App
{
    /// <summary>그래프 한 줄: 측정 항목 하나(또는 공정 하나)의 보정 전/후 편차.</summary>
    internal class DevRow
    {
        public string Group = "", Label = "";
        public double Before, After, Lower, Upper;
        public bool BeforeOk, AfterOk;
        // 공정 요약 줄일 때만 쓴다
        public int Count, NgBefore, NgAfter;

        public double Gain { get { return Math.Abs(Before) - Math.Abs(After); } }
        public bool Worse { get { return Math.Abs(After) > Math.Abs(Before) + 0.0005; } }
        public bool Improved { get { return !BeforeOk && AfterOk; } }
    }

    /// <summary>세션의 보정 결과(CorrectedResult)를 그래프용 줄로 바꾼다. 읽기만 한다.
    /// 보정 전 편차는 보정 후 편차와 같은 부호 규칙(기준값보다 절대값이 크면 +)으로 다시 계산해 두 값을 같은 선 위에서 비교한다.</summary>
    internal static class DevData
    {
        public static float Conv(float c, float nom)
        {
            float d = Math.Abs(c - nom);
            float v = Math.Abs(c) > Math.Abs(nom) ? d : (Math.Abs(c) < Math.Abs(nom) ? -d : 0f);
            return (float)Math.Round(v, 3);
        }

        private static bool InTol(double dev, double lower, double upper) { return dev >= lower && dev <= upper; }

        /// <param name="opKey">공정(공구 구간) 키. "전체" 또는 빈 값이면 모든 공정.</param>
        /// <param name="skipped">계산 오류(각도·좌표·형상)로 보정 후 값을 믿을 수 없어 뺀 건수</param>
        public static List<DevRow> Build(AlignSession s, string opKey, out int skipped)
        {
            var rows = new List<DevRow>();
            skipped = 0;
            bool all = string.IsNullOrEmpty(opKey) || opKey == "전체";
            foreach (KeyValuePair<string, OperationGroup> kv in s.Ops.Pairs)
            {
                if (!all && kv.Key != opKey) continue;
                OperationGroup g = kv.Value;
                string gname = kv.Key;
                foreach (NcFeature f in g.Features)
                {
                    foreach (CorrectedResult r in f.Results)
                    {
                        if (!Util.IsValid(r.MeasuredValue) || !Util.IsValid(r.NominalValue) || !Util.IsValid(r.CorrectedDeviation)) continue;
                        bool second = Util.IsValid(r.Translation2nd) && r.Translation2nd != 0f;
                        if (!second && (r.ErrAngle || r.ErrCoordinate)) { skipped++; continue; }
                        if (second && r.ErrFeature) { skipped++; continue; }
                        float lo = Util.IsValid(r.Lower) ? r.Lower : 0f, up = Util.IsValid(r.Upper) ? r.Upper : 0f;
                        float before = Conv(r.MeasuredValue, r.NominalValue);
                        rows.Add(new DevRow
                        {
                            Group = gname,
                            Label = r.FeatureId + " " + r.ParameterName,
                            Before = before, After = r.CorrectedDeviation, Lower = lo, Upper = up,
                            BeforeOk = InTol(before, lo, up), AfterOk = r.Ok
                        });
                    }
                }
            }
            return rows;
        }

        /// <summary>공정별 요약 줄: 평균 |편차| 보정 전/후와 NG 건수.</summary>
        public static List<DevRow> ByGroup(List<DevRow> items)
        {
            var map = new Dictionary<string, DevRow>();
            var order = new List<string>();
            var sumB = new Dictionary<string, double>(); var sumA = new Dictionary<string, double>();
            foreach (DevRow r in items)
            {
                DevRow g;
                if (!map.TryGetValue(r.Group, out g)) { g = new DevRow { Group = r.Group, Label = r.Group }; map[r.Group] = g; order.Add(r.Group); sumB[r.Group] = 0; sumA[r.Group] = 0; }
                g.Count++;
                sumB[r.Group] += Math.Abs(r.Before); sumA[r.Group] += Math.Abs(r.After);
                if (!r.BeforeOk) g.NgBefore++;
                if (!r.AfterOk) g.NgAfter++;
            }
            var res = new List<DevRow>();
            foreach (string k in order)
            {
                DevRow g = map[k];
                g.Before = sumB[k] / g.Count; g.After = sumA[k] / g.Count;
                g.BeforeOk = g.NgBefore == 0; g.AfterOk = g.NgAfter == 0;
                res.Add(g);
            }
            return res;
        }
    }

    /// <summary>항목별 보정 전 → 후 편차 그래프(막대 아령형). 줄마다 공차 띠 위에 보정 전(주황 원)과 보정 후(파랑 점)를 찍고 선으로 잇는다.</summary>
    internal class DevChart : Control
    {
        public enum ChartMode { Items, Groups }

        private static readonly Color crBefore = Color.FromArgb(217, 119, 6);
        private static readonly Color crAfter = ThemeColors.crAccent;
        private static readonly Color crBand = Color.FromArgb(222, 244, 229);
        private static readonly Color crWorse = ThemeColors.crDanger;
        private static readonly Color crImprove = ThemeColors.crOk;

        private const int HeaderH = 56, LabelW = 300, ValueW = 190, GroupW = 136;
        private readonly VScrollBar vs;
        private readonly ToolTip tip = new ToolTip { InitialDelay = 200, ReshowDelay = 100, AutoPopDelay = 12000 };
        private List<DevRow> _rows = new List<DevRow>();
        private ChartMode _mode = ChartMode.Items;
        private int _hover = -1;
        private double _lo, _hi, _step;
        private string _empty = "";

        public DevChart()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Color.White;
            vs = new VScrollBar { Dock = DockStyle.Right, Enabled = false };
            vs.Scroll += delegate { Invalidate(); };
            Controls.Add(vs);
        }

        public int RowHeight { get { return _mode == ChartMode.Items ? 26 : 44; } }
        public List<DevRow> Rows { get { return _rows; } }

        public void SetData(List<DevRow> rows, ChartMode mode, string emptyText)
        {
            _rows = rows; _mode = mode; _empty = emptyText; _hover = -1;
            vs.Value = 0;
            ComputeAxis();
            UpdateScroll();
            Invalidate();
        }

        // ------------------------------------------------------------------ 축
        private void ComputeAxis()
        {
            var vals = new List<double>();
            foreach (DevRow r in _rows)
            {
                vals.Add(r.Before); vals.Add(r.After);
                if (_mode == ChartMode.Items) { vals.Add(r.Lower); vals.Add(r.Upper); }
            }
            double lo = 0, hi = 0.1;
            if (vals.Count > 0)
            {
                vals.Sort();
                // 항목이 적으면 실제 값 전체가 보여야 하므로 최소~최대를 쓴다. 값이 많을 때만 1%~99% 로 줄여
                // 아주 큰 값 몇 개가 축을 늘리지 않게 하고, 넘는 점은 가장자리 화살표로 표시한다
                int n = vals.Count;
                double pLo = n >= 200 ? vals[(int)Math.Floor((n - 1) * 0.01)] : vals[0];
                double pHi = n >= 200 ? vals[(int)Math.Ceiling((n - 1) * 0.99)] : vals[n - 1];
                lo = Math.Min(0, pLo); hi = Math.Max(0.05, pHi);
                if (_mode == ChartMode.Groups) lo = 0;
            }
            double span = hi - lo;
            lo = lo < 0 ? lo - span * 0.06 : 0; hi = hi + span * 0.08;
            double raw = (hi - lo) / 8.0, mag = Math.Pow(10, Math.Floor(Math.Log10(raw))), m = raw / mag;
            _step = (m <= 1 ? 1 : m <= 2 ? 2 : m <= 5 ? 5 : 10) * mag;
            _lo = lo < 0 ? Math.Floor(lo / _step) * _step : 0;
            _hi = Math.Ceiling(hi / _step) * _step;
            if (_hi <= _lo) _hi = _lo + _step;
        }

        private void UpdateScroll()
        {
            int total = _rows.Count * RowHeight, view = Math.Max(1, Height - HeaderH);
            vs.Enabled = total > view;
            if (vs.Enabled)
            {
                vs.Minimum = 0; vs.LargeChange = view; vs.SmallChange = RowHeight; vs.Maximum = total - 1;
                if (vs.Value > total - view) vs.Value = Math.Max(0, total - view);
            }
            else vs.Value = 0;
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateScroll(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!vs.Enabled) return;
            int max = vs.Maximum - vs.LargeChange + 1;
            vs.Value = Math.Max(0, Math.Min(max, vs.Value - Math.Sign(e.Delta) * RowHeight * 3));
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = e.Y < HeaderH ? -1 : (e.Y - HeaderH + vs.Value) / RowHeight;
            if (idx >= _rows.Count) idx = -1;
            if (idx == _hover) return;
            _hover = idx; Invalidate();
            if (idx < 0) { tip.Hide(this); return; }
            tip.Show(TipText(_rows[idx]), this, Math.Min(e.X + 16, Math.Max(0, Width - 330)), e.Y + 22, 12000);
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = -1; tip.Hide(this); Invalidate(); }

        private static string F(double v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }
        private static string Pct(DevRow r)
        {
            double b = Math.Abs(r.Before);
            if (b < 0.0005) return "-";
            return ((b - Math.Abs(r.After)) / b * 100.0).ToString("+0;-0;0", CultureInfo.InvariantCulture) + "%";
        }

        private string TipText(DevRow r)
        {
            if (_mode == ChartMode.Groups)
                return r.Group + "\r\n항목 " + r.Count + "건\r\n평균 |편차|  " + F(r.Before) + " → " + F(r.After) + "\r\nNG 건수  " + r.NgBefore + " → " + r.NgAfter;
            return r.Group + "\r\n" + r.Label + "\r\n보정 전 편차  " + F(r.Before) + (r.BeforeOk ? "  OK" : "  NG")
                + "\r\n보정 후 편차  " + F(r.After) + (r.AfterOk ? "  OK" : "  NG")
                + "\r\n공차  " + F(r.Lower) + " ~ " + F(r.Upper) + "\r\n개선량  " + F(r.Gain) + " (" + Pct(r) + ")";
        }

        // ------------------------------------------------------------------ 그리기
        protected override void OnPaint(PaintEventArgs e)
        {
            Render(e.Graphics, Width - (vs.Visible ? vs.Width : 0), Height, vs.Value, true);
        }

        /// <summary>PNG 저장용: 모든 줄을 담은 이미지를 만든다.</summary>
        public Bitmap RenderAll(int width)
        {
            int h = HeaderH + Math.Max(1, _rows.Count) * RowHeight + 16;
            var bmp = new Bitmap(width, h);
            using (Graphics g = Graphics.FromImage(bmp)) Render(g, width, h, 0, false);
            return bmp;
        }

        private void Render(Graphics g, int w, int h, int scroll, bool interactive)
        {
            g.Clear(Color.White);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            if (_rows.Count == 0)
            {
                TextRenderer.DrawText(g, _empty, UiKit.Medium, new Rectangle(0, 0, w, h), ThemeColors.crTextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            int plotL = LabelW, plotR = Math.Max(plotL + 120, w - ValueW - 14);
            Func<double, float> X = v => (float)(plotL + (Math.Max(_lo, Math.Min(_hi, v)) - _lo) / (_hi - _lo) * (plotR - plotL));
            int rh = RowHeight;
            int first = Math.Max(0, scroll / rh), last = Math.Min(_rows.Count - 1, (scroll + h - HeaderH) / rh);

            // 공차 띠, 줄 바탕, 값
            GraphicsState clipState = g.Save();
            g.SetClip(new Rectangle(0, HeaderH, w, Math.Max(0, h - HeaderH)));
            for (int i = first; i <= last; i++)
            {
                DevRow r = _rows[i];
                int y = HeaderH + i * rh - scroll;
                if (i == _hover && interactive) using (var br = new SolidBrush(ThemeColors.crSelect)) g.FillRectangle(br, 0, y, w, rh);
                else if (i % 2 == 1) using (var br = new SolidBrush(ThemeColors.crRowAlt)) g.FillRectangle(br, 0, y, w, rh);
                if (_mode == ChartMode.Items)
                {
                    float x1 = X(r.Lower), x2 = X(r.Upper);
                    using (var br = new SolidBrush(crBand)) g.FillRectangle(br, x1, y + 4, Math.Max(2f, x2 - x1), rh - 8);
                }
            }
            // 세로 눈금선, 0 선
            using (var pen = new Pen(ThemeColors.crGridLine))
                for (double t = Math.Ceiling(_lo / _step) * _step; t <= _hi + _step * 0.001; t += _step)
                    g.DrawLine(pen, X(t), HeaderH, X(t), h);
            using (var pen = new Pen(Color.FromArgb(120, 134, 160), 1.4f)) g.DrawLine(pen, X(0), HeaderH, X(0), h);

            for (int i = first; i <= last; i++)
            {
                DevRow r = _rows[i];
                int y = HeaderH + i * rh - scroll;
                if (_mode == ChartMode.Items) DrawItem(g, r, y, rh, plotL, plotR, w, X);
                else DrawGroup(g, r, y, rh, plotL, plotR, w, X);
            }
            g.Restore(clipState);

            DrawHeader(g, w, plotL, plotR, X);
        }

        private void DrawItem(Graphics g, DevRow r, int y, int rh, int plotL, int plotR, int w, Func<double, float> X)
        {
            int cy = y + rh / 2;
            TextRenderer.DrawText(g, r.Group, UiKit.Small, new Rectangle(8, y, GroupW, rh), ThemeColors.crTextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, r.Label, UiKit.Body, new Rectangle(GroupW + 14, y, LabelW - GroupW - 20, rh), ThemeColors.crText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            float xb = X(r.Before), xa = X(r.After);
            Color line = r.Worse ? crWorse : (Math.Abs(r.Gain) < 0.0005 ? ThemeColors.crDisabled : crImprove);
            using (var pen = new Pen(line, 2f)) g.DrawLine(pen, xb, cy, xa, cy);
            Marker(g, xb, cy, r.Before, crBefore, false, r.BeforeOk, plotL, plotR);
            Marker(g, xa, cy, r.After, r.AfterOk ? crAfter : crWorse, true, r.AfterOk, plotL, plotR);
            string txt = F(r.Before) + " → " + F(r.After);
            TextRenderer.DrawText(g, txt, UiKit.Mono, new Rectangle(plotR + 10, y, ValueW - 56, rh), ThemeColors.crText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Pct(r), UiKit.Small, new Rectangle(plotR + ValueW - 44, y, 50, rh), line == ThemeColors.crDisabled ? ThemeColors.crTextMuted : line, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private void Marker(Graphics g, float x, float cy, double v, Color c, bool filled, bool ok, int plotL, int plotR)
        {
            const float R = 5.2f;
            bool clipped = v > _hi || v < _lo;
            if (clipped)
            {
                bool right = v > _hi;
                var tri = right ? new[] { new PointF(x + 2, cy - 6), new PointF(x + 2, cy + 6), new PointF(x + 10, cy) } : new[] { new PointF(x - 2, cy - 6), new PointF(x - 2, cy + 6), new PointF(x - 10, cy) };
                using (var br = new SolidBrush(c)) g.FillPolygon(br, tri);
                return;
            }
            var rc = new RectangleF(x - R, cy - R, R * 2, R * 2);
            if (filled) using (var br = new SolidBrush(c)) g.FillEllipse(br, rc);
            else
            {
                using (var br = new SolidBrush(Color.White)) g.FillEllipse(br, rc);
                using (var pen = new Pen(c, 2f)) g.DrawEllipse(pen, rc);
            }
            if (!ok) using (var pen = new Pen(crWorse, 1.6f)) g.DrawEllipse(pen, x - R - 2.5f, cy - R - 2.5f, (R + 2.5f) * 2, (R + 2.5f) * 2);
        }

        private void DrawGroup(Graphics g, DevRow r, int y, int rh, int plotL, int plotR, int w, Func<double, float> X)
        {
            TextRenderer.DrawText(g, r.Group, UiKit.Body, new Rectangle(8, y, LabelW - 14, rh - 14), ThemeColors.crText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, r.Count + "건", UiKit.Small, new Rectangle(8, y + rh - 18, LabelW - 14, 14), ThemeColors.crTextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            float x0 = X(0), xb = X(r.Before), xa = X(r.After);
            using (var br = new SolidBrush(crBefore)) g.FillRectangle(br, x0, y + 8, Math.Max(1f, xb - x0), 11);
            using (var br = new SolidBrush(crAfter)) g.FillRectangle(br, x0, y + 23, Math.Max(1f, xa - x0), 11);
            TextRenderer.DrawText(g, F(r.Before), UiKit.Small, new Rectangle((int)xb + 6, y + 6, 70, 14), ThemeColors.crTextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, F(r.After), UiKit.Small, new Rectangle((int)xa + 6, y + 21, 70, 14), ThemeColors.crText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            string ng = "NG " + r.NgBefore + " → " + r.NgAfter;
            Color nc = r.NgAfter < r.NgBefore ? crImprove : (r.NgAfter > r.NgBefore ? crWorse : ThemeColors.crTextMuted);
            TextRenderer.DrawText(g, ng, UiKit.Bold, new Rectangle(plotR + 10, y, ValueW, rh), nc, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private void DrawHeader(Graphics g, int w, int plotL, int plotR, Func<double, float> X)
        {
            using (var br = new SolidBrush(Color.White)) g.FillRectangle(br, 0, 0, w, HeaderH);
            // 범례
            int lx = 8, ly = 7;
            bool items = _mode == ChartMode.Items;
            if (items)
            {
                Legend(g, ref lx, ly, "보정 전", crBefore, 0);
                Legend(g, ref lx, ly, "보정 후", crAfter, 1);
                Legend(g, ref lx, ly, "보정 후 NG", crWorse, 1);
                Legend(g, ref lx, ly, "공차 범위", crBand, 2);
                Legend(g, ref lx, ly, "개선", crImprove, 3);
                Legend(g, ref lx, ly, "악화", crWorse, 3);
            }
            else
            {
                Legend(g, ref lx, ly, "보정 전 평균 |편차|", crBefore, 2);
                Legend(g, ref lx, ly, "보정 후 평균 |편차|", crAfter, 2);
            }
            // 축
            int ay = HeaderH - 6;
            using (var pen = new Pen(ThemeColors.crBorder)) g.DrawLine(pen, 0, HeaderH - 1, w, HeaderH - 1);
            for (double t = Math.Ceiling(_lo / _step) * _step; t <= _hi + _step * 0.001; t += _step)
            {
                float x = X(t);
                using (var pen = new Pen(ThemeColors.crTextMuted)) g.DrawLine(pen, x, ay - 4, x, ay);
                string s = Math.Abs(t) < _step * 0.001 ? "0" : t.ToString("0.###", CultureInfo.InvariantCulture);
                TextRenderer.DrawText(g, s, UiKit.Small, new Rectangle((int)x - 30, ay - 22, 60, 16), ThemeColors.crTextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            TextRenderer.DrawText(g, items ? "항목  (편차 mm, 공차를 벗어나면 NG)" : "공정  (평균 |편차| mm)", UiKit.Small, new Rectangle(8, ay - 22, LabelW - 10, 16), ThemeColors.crTextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, items ? "전 → 후   개선율" : "NG 건수 전 → 후", UiKit.Small, new Rectangle(plotR + 40, ay - 22, ValueW - 30, 16), ThemeColors.crTextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        // shape: 0 빈 원, 1 채운 원, 2 사각, 3 선
        private static void Legend(Graphics g, ref int x, int y, string text, Color c, int shape)
        {
            float cy = y + 8;
            if (shape == 0) { using (var pen = new Pen(c, 2f)) g.DrawEllipse(pen, x, cy - 5, 10, 10); }
            else if (shape == 1) { using (var br = new SolidBrush(c)) g.FillEllipse(br, x, cy - 5, 10, 10); }
            else if (shape == 2) { using (var br = new SolidBrush(c)) g.FillRectangle(br, x, cy - 5, 14, 10); }
            else { using (var pen = new Pen(c, 2.4f)) g.DrawLine(pen, x, cy, x + 14, cy); }
            int adv = shape >= 2 ? 20 : 16;
            Size sz = TextRenderer.MeasureText(text, UiKit.Small, new Size(400, 16), TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, text, UiKit.Small, new Rectangle(x + adv, y, sz.Width + 4, 16), ThemeColors.crText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            x += adv + sz.Width + 16;
        }
    }
}
