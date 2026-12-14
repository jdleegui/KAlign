using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using KAlign.Core.Engine;

namespace KAlign.App
{
    /// <summary>
    /// NC 시리얼 조회. 부품 시리얼을 여러 개 붙여 넣어 한 번에 조회하고(부품 검색 화면 table_view 와 같은 용도),
    /// 시리얼마다 기종, 가공 호기, 그 시각에 반영돼 있던 NC 시리얼을 보여 준다.
    /// 부품 이력은 파트트래킹 서버(/plc_history), NC 반영 시각은 K-align 의 apply_log.jsonl 에서 읽는다.
    /// 화면: 위 = 시리얼 입력 + 요약 카드, 가운데 = 상태 필터, 아래 = 부품 목록 / 선택한 부품의 호기별 상세.
    /// </summary>
    internal class FrmPartTrace : Form
    {
        // 검색
        private readonly TextBox txtSerials;
        private readonly RoundButton btnSearch, btnClear, btnCopy, btnSave, btnStop;
        private readonly Label lblHint, lblCount, lblStatus;
        private readonly ProgressBar bar;
        // 요약
        private readonly StatCard cardTotal, cardLinked, cardCheck, cardMissing;
        // 필터
        private readonly ComboBox comboFilter;
        private readonly Label lblShown;
        // 결과
        private readonly DataGridView gridParts, gridDetail;
        private readonly RichTextBox detail;
        private readonly Label lblPartTitle;

        private List<PartResult> _results = new List<PartResult>();
        private Dictionary<int, string> _models = new Dictionary<int, string>();
        private CancellationTokenSource _cts;
        private string _emptyParts = "위에 시리얼을 붙여 넣고 [조회]를 누르세요.";

        private static readonly Color StatusOkFore = ThemeColors.crOk, StatusWarnFore = ThemeColors.crWarn, StatusBadFore = ThemeColors.crDanger;

        public FrmPartTrace(string initialSerial = "")
        {
            Font = UiKit.Body;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(1280, 820);
            MinimumSize = new Size(1000, 660);
            StartPosition = FormStartPosition.CenterParent;
            Text = "NC 시리얼 조회";
            Icon = UiKit.AppIcon;
            ShowInTaskbar = false;
            BackColor = ThemeColors.crBackgroundMainForm;

            // ---------------------------------------------------------- 머리띠
            var head = new HeaderBar { Dock = DockStyle.Top, Height = 64, Title = "NC 시리얼 조회", Subtitle = "부품 시리얼 → 공정(OP40·OP50·OP60)별 가공 호기 → 그 시각에 반영돼 있던 NC 시리얼" };

            // ---------------------------------------------------------- 검색 카드
            var searchCard = new SectionBox { Caption = "시리얼 입력" };
            txtSerials = new TextBox
            {
                Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true, Font = UiKit.Mono, BorderStyle = BorderStyle.None,
                BackColor = Color.White, ForeColor = ThemeColors.crText, Text = (initialSerial ?? "").Replace("\r\n", "\n").Replace("\n", Environment.NewLine)
            };
            Panel tf = UiKit.Framed(txtSerials);
            lblHint = UiKit.MakeLabel("한 줄에 하나씩, 또는 쉼표·공백으로 구분해 여러 개를 붙여 넣으세요.  투입 S/N, 완성 S/N 모두 됩니다.  Ctrl+Enter 로 바로 조회.", true);
            lblHint.Font = UiKit.Small;
            lblHint.AutoSize = false;
            lblCount = UiKit.MakeLabel("입력 0개", true);
            lblCount.Font = UiKit.Bold; lblCount.AutoSize = false; lblCount.TextAlign = ContentAlignment.MiddleRight;
            btnSearch = new RoundButton { Text = "조회", Kind = ButtonKind.Primary, Icon = IconKind.Check, Size = new Size(112, 38) };
            btnStop = new RoundButton { Text = "중지", Kind = ButtonKind.Secondary, Size = new Size(84, 38), Visible = false };
            btnClear = new RoundButton { Text = "지우기", Kind = ButtonKind.Secondary, Size = new Size(92, 38) };
            searchCard.Controls.AddRange(new Control[] { tf, lblHint, lblCount, btnSearch, btnStop, btnClear });
            searchCard.Resize += delegate
            {
                const int m = 14, bottomH = 50;
                tf.SetBounds(m, SectionBox.TitleHeight + 2, searchCard.Width - m * 2, searchCard.Height - SectionBox.TitleHeight - 2 - bottomH - 6);
                btnSearch.Location = new Point(searchCard.Width - m - btnSearch.Width, searchCard.Height - bottomH + 2);
                btnClear.Location = new Point(btnSearch.Left - 8 - btnClear.Width, btnSearch.Top);
                btnStop.Location = btnClear.Location;
                lblCount.SetBounds(Math.Max(m, btnClear.Left - 8 - 110), btnSearch.Top, 104, btnSearch.Height);
                lblHint.SetBounds(m, btnSearch.Top - 2, Math.Max(60, lblCount.Left - m - 8), btnSearch.Height + 4);
            };

            // ---------------------------------------------------------- 요약 카드 (2 x 2)
            cardTotal = new StatCard { Caption = "조회한 시리얼", Value = "0", Accent = ThemeColors.crAccent };
            cardLinked = new StatCard { Caption = "전체 연계", Value = "0", Accent = ThemeColors.crOk };
            cardCheck = new StatCard { Caption = "일부 연계 · 확인 필요", Value = "0", Accent = ThemeColors.crWarn };
            cardMissing = new StatCard { Caption = "기록 없음 · 이력 없음", Value = "0", Accent = ThemeColors.crDanger };
            var cards = new Panel { Dock = DockStyle.Right, Width = 470, BackColor = ThemeColors.crBackgroundMainForm };
            cards.Controls.AddRange(new Control[] { cardTotal, cardLinked, cardCheck, cardMissing });
            cards.Resize += delegate
            {
                const int gap = 10;
                int w = (cards.Width - 12 - gap) / 2, h = (cards.Height - gap) / 2, x0 = 12;
                cardTotal.SetBounds(x0, 0, w, h); cardLinked.SetBounds(x0 + w + gap, 0, w, h);
                cardCheck.SetBounds(x0, h + gap, w, h); cardMissing.SetBounds(x0 + w + gap, h + gap, w, h);
            };

            var top = new Panel { Dock = DockStyle.Top, Height = 168, BackColor = ThemeColors.crBackgroundMainForm };
            searchCard.Dock = DockStyle.Fill;
            top.Controls.Add(searchCard); top.Controls.Add(cards);

            // ---------------------------------------------------------- 필터 줄
            var bar2 = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = ThemeColors.crBackgroundMainForm };
            Label lf = UiKit.MakeLabel("보기", true); lf.Location = new Point(2, 15);
            comboFilter = UiKit.MakeCombo(); comboFilter.Width = 190; comboFilter.Location = new Point(40, 9);
            comboFilter.Items.AddRange(new object[] { "모두 보기", "전체 연계만", "일부 연계 · 확인 필요", "기록 없음 · 이력 없음" });
            comboFilter.SelectedIndex = 0;
            comboFilter.SelectedIndexChanged += delegate { FillParts(); };
            lblShown = UiKit.MakeLabel("", true); lblShown.Location = new Point(comboFilter.Right + 14, 15);
            bar2.Controls.AddRange(new Control[] { lf, comboFilter, lblShown });

            // ---------------------------------------------------------- 부품 목록
            gridParts = NewGrid(34);
            gridParts.Columns.Add(Col("serial", "부품 S/N", 112, DataGridViewContentAlignment.MiddleLeft));
            gridParts.Columns.Add(Col("status", "상태", 96, DataGridViewContentAlignment.MiddleCenter));
            gridParts.Columns.Add(Col("model", "기종", 100, DataGridViewContentAlignment.MiddleLeft));
            gridParts.Columns.Add(Col("fsn", "완성 S/N", 88, DataGridViewContentAlignment.MiddleLeft));
            gridParts.Columns.Add(Col("first", "라인 투입", 90, DataGridViewContentAlignment.MiddleCenter));
            gridParts.Columns.Add(Col("last", "최종 통과", 90, DataGridViewContentAlignment.MiddleCenter));
            gridParts.Columns.Add(Col("place", "마지막 위치", 108, DataGridViewContentAlignment.MiddleLeft));
            gridParts.Columns.Add(Col("op40", "OP40 호기 · NC", 176, DataGridViewContentAlignment.MiddleLeft));
            gridParts.Columns.Add(Col("op50", "OP50 호기 · NC", 176, DataGridViewContentAlignment.MiddleLeft));
            var c60 = Col("op60", "OP60 호기 · NC", 176, DataGridViewContentAlignment.MiddleLeft);
            c60.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill; c60.MinimumWidth = 176;
            gridParts.Columns.Add(c60);
            gridParts.SelectionChanged += delegate { ShowSelected(); };
            gridParts.CellPainting += GridParts_CellPainting;
            gridParts.Paint += delegate (object s, PaintEventArgs e) { PaintEmpty(gridParts, e.Graphics, _emptyParts); };
            Panel pf = UiKit.Framed(gridParts);

            // ---------------------------------------------------------- 선택한 부품의 호기별 상세
            lblPartTitle = UiKit.MakeLabel("부품을 선택하면 호기별 상세가 나옵니다.", true);
            lblPartTitle.Font = UiKit.Bold;
            gridDetail = NewGrid(32);
            gridDetail.Columns.Add(Col("at", "가공 시각", 108, DataGridViewContentAlignment.MiddleCenter));
            gridDetail.Columns.Add(Col("mach", "호기", 78, DataGridViewContentAlignment.MiddleCenter));
            gridDetail.Columns.Add(Col("coord", "좌표계 NC (O7513)", 215, DataGridViewContentAlignment.MiddleLeft));
            gridDetail.Columns.Add(Col("feat", "개별 NC (O7013)", 215, DataGridViewContentAlignment.MiddleLeft));
            gridDetail.Columns.Add(Col("apply", "NC 반영", 108, DataGridViewContentAlignment.MiddleCenter));
            gridDetail.Columns.Add(Col("ago", "반영 후", 70, DataGridViewContentAlignment.MiddleCenter));
            gridDetail.Columns.Add(Col("verdict", "판정", 100, DataGridViewContentAlignment.MiddleCenter));
            gridDetail.Columns["coord"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill; gridDetail.Columns["coord"].MinimumWidth = 200;
            gridDetail.Columns["feat"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill; gridDetail.Columns["feat"].MinimumWidth = 200;
            gridDetail.Columns["coord"].DefaultCellStyle.Font = UiKit.Mono; gridDetail.Columns["feat"].DefaultCellStyle.Font = UiKit.Mono;
            gridDetail.CellPainting += GridDetail_CellPainting;
            gridDetail.CellDoubleClick += GridDetail_CellDoubleClick;
            gridDetail.Paint += delegate (object s, PaintEventArgs e) { if (gridDetail.RowCount == 0) PaintEmpty(gridDetail, e.Graphics, _results.Count == 0 ? "" : "선택한 부품에 가공 호기 통과 이력이 없습니다."); };
            Panel df = UiKit.Framed(gridDetail);

            detail = new RichTextBox { ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = ThemeColors.crCardFill, ForeColor = ThemeColors.crText, Font = UiKit.Body };
            Panel dtf = UiKit.Framed(detail);

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 10, BackColor = ThemeColors.crBackgroundMainForm };
            split.Panel1.BackColor = ThemeColors.crBackgroundMainForm; split.Panel2.BackColor = ThemeColors.crBackgroundMainForm;
            pf.Dock = DockStyle.Fill; split.Panel1.Controls.Add(pf);

            var lower = new Panel { Dock = DockStyle.Fill, BackColor = ThemeColors.crBackgroundMainForm };
            var lowerLeft = new Panel { Dock = DockStyle.Fill };
            df.Dock = DockStyle.Fill; lowerLeft.Controls.Add(df);
            lblPartTitle.AutoSize = false; lblPartTitle.Height = 28; lblPartTitle.TextAlign = ContentAlignment.MiddleLeft; lblPartTitle.Dock = DockStyle.Top;
            lowerLeft.Controls.Add(lblPartTitle);
            dtf.Dock = DockStyle.Right; dtf.Width = 320;
            var gapp = new Panel { Dock = DockStyle.Right, Width = 10 };
            lower.Controls.Add(lowerLeft); lower.Controls.Add(gapp); lower.Controls.Add(dtf);
            lower.Dock = DockStyle.Fill; split.Panel2.Controls.Add(lower);

            // ---------------------------------------------------------- 하단 막대
            var foot = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = ThemeColors.crSurface };
            lblStatus = UiKit.MakeLabel("", true); lblStatus.Location = new Point(14, 16); lblStatus.AutoSize = false; lblStatus.Size = new Size(560, 22);
            bar = new ProgressBar { Style = ProgressBarStyle.Continuous, Size = new Size(200, 12), Visible = false };
            btnCopy = new RoundButton { Text = "표 복사", Kind = ButtonKind.Secondary, Size = new Size(100, 36), Enabled = false };
            btnSave = new RoundButton { Text = "파일 저장", Kind = ButtonKind.Secondary, Icon = IconKind.Save, Size = new Size(120, 36), Enabled = false };
            foot.Controls.AddRange(new Control[] { lblStatus, bar, btnCopy, btnSave });
            foot.Resize += delegate
            {
                btnSave.Location = new Point(foot.Width - 14 - btnSave.Width, 8);
                btnCopy.Location = new Point(btnSave.Left - 8 - btnCopy.Width, 8);
                bar.Location = new Point(btnCopy.Left - 16 - bar.Width, 20);
                lblStatus.Width = Math.Max(120, bar.Left - 28);
            };

            // 쌓는 순서: 채우는 칸(split)을 가장 앞에 두고, 위쪽 칸은 아래→위 순서로 더한다
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 12, 14, 8), BackColor = ThemeColors.crBackgroundMainForm };
            body.Controls.Add(split); body.Controls.Add(bar2); body.Controls.Add(top);
            Controls.Add(body); Controls.Add(foot); Controls.Add(head);

            btnSearch.Click += delegate { DoSearch(); };
            btnStop.Click += delegate { if (_cts != null) _cts.Cancel(); };
            btnClear.Click += delegate { txtSerials.Clear(); txtSerials.Focus(); };
            btnCopy.Click += delegate { CopyTable(); };
            btnSave.Click += delegate { SaveTable(); };
            txtSerials.TextChanged += delegate { UpdateCount(); };
            txtSerials.KeyDown += (s, e) => { if (e.Control && e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoSearch(); } };
            Load += delegate
            {
                split.SplitterDistance = Math.Max(160, (int)(split.Height * 0.46));
                txtSerials.Focus();
                UpdateCount();
                if (!string.IsNullOrWhiteSpace(initialSerial)) DoSearch();
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UiKit.StyleTitleBar(this, ThemeColors.crHeaderLeft, Color.White);
        }

        private void UpdateCount()
        {
            int n = PartTrace.SplitSerials(txtSerials.Text).Count;
            lblCount.Text = "입력 " + n + "개";
            lblCount.ForeColor = n > 0 ? ThemeColors.crText : ThemeColors.crTextMuted;
        }

        // ---------------------------------------------------------------- 표 만들기 도우미
        private static DataGridView NewGrid(int rowHeight)
        {
            var g = new DataGridView();
            GridStyle.Apply(g, rowHeight);
            g.AllowUserToResizeColumns = true;
            g.ColumnHeadersHeight = 36;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            return g;
        }

        private static DataGridViewTextBoxColumn Col(string name, string header, int width, DataGridViewContentAlignment align)
        {
            var c = new DataGridViewTextBoxColumn { Name = name, HeaderText = header, Width = width, SortMode = DataGridViewColumnSortMode.Automatic };
            c.DefaultCellStyle.Alignment = align;
            return c;
        }

        private static void PaintEmpty(DataGridView g, Graphics gr, string text)
        {
            if (g.RowCount > 0 || string.IsNullOrEmpty(text)) return;
            Rectangle area = new Rectangle(0, g.ColumnHeadersHeight, g.ClientSize.Width, Math.Max(0, g.ClientSize.Height - g.ColumnHeadersHeight));
            TextRenderer.DrawText(gr, text, UiKit.Medium, area, ThemeColors.crTextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }

        private static string BaseUrl { get { return AppEnv.Config.Get("PartTrack", "Address", ""); } }

        // ---------------------------------------------------------------- 상태 색 / 배지
        private static void VerdictColors(string v, out Color back, out Color fore)
        {
            back = ThemeColors.crNeutralSoft; fore = ThemeColors.crTextMuted;
            if (v == "전체 연계" || v == "연계됨") { back = ThemeColors.crOkSoft; fore = ThemeColors.crOk; }
            else if (v == "일부 연계" || v == "확인 필요") { back = ThemeColors.crWarnSoft; fore = ThemeColors.crWarn; }
            else if (v == "기록 없음" || v == "기록 이전" || v == "이력 없음" || v == "조회 실패") { back = ThemeColors.crDangerSoft; fore = ThemeColors.crDanger; }
        }

        private static void DrawPill(Graphics g, Rectangle cell, string text, Color back, Color fore)
        {
            if (string.IsNullOrEmpty(text)) return;
            Size ts = TextRenderer.MeasureText(g, text, UiKit.Bold, new Size(cell.Width, cell.Height), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int w = Math.Min(cell.Width - 10, ts.Width + 22), h = 22;
            var rc = new RectangleF(cell.X + (cell.Width - w) / 2f, cell.Y + (cell.Height - h) / 2f, w, h);
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = UiKit.RoundRect(rc, 11f)) using (var br = new SolidBrush(back)) g.FillPath(br, p);
            g.SmoothingMode = old;
            TextRenderer.DrawText(g, text, UiKit.Bold, Rectangle.Round(rc), fore, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void GridParts_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string name = gridParts.Columns[e.ColumnIndex].Name;
            bool isOp = name == "op40" || name == "op50" || name == "op60";
            if (name != "status" && !isOp) return;
            e.PaintBackground(e.CellBounds, true);
            string text = Convert.ToString(e.FormattedValue);
            if (name == "status")
            {
                Color back, fore; VerdictColors(text, out back, out fore);
                DrawPill(e.Graphics, e.CellBounds, text, back, fore);
            }
            else
            {
                string verdict = Convert.ToString(gridParts.Rows[e.RowIndex].Cells[e.ColumnIndex].Tag);
                if (text.Length == 0)
                    TextRenderer.DrawText(e.Graphics, "-", UiKit.Body, new Rectangle(e.CellBounds.X + 12, e.CellBounds.Y, e.CellBounds.Width - 16, e.CellBounds.Height), ThemeColors.crDisabled, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                else
                {
                    Color back, fore; VerdictColors(verdict, out back, out fore);
                    var dot = new RectangleF(e.CellBounds.X + 12, e.CellBounds.Y + (e.CellBounds.Height - 9) / 2f, 9, 9);
                    SmoothingMode old = e.Graphics.SmoothingMode; e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var br = new SolidBrush(fore)) e.Graphics.FillEllipse(br, dot);
                    e.Graphics.SmoothingMode = old;
                    // "03호기  1128WC0007": 호기는 본문 글꼴, NC 시리얼 꼬리는 고정폭 글꼴. 기록 없음/이전은 옅게
                    int sep = text.IndexOf("  ");
                    string unitTxt = sep > 0 ? text.Substring(0, sep) : text, rest = sep > 0 ? text.Substring(sep + 2) : "";
                    bool noRec = rest.StartsWith("기록");
                    int x = e.CellBounds.X + 28;
                    TextRenderer.DrawText(e.Graphics, unitTxt, UiKit.Body, new Rectangle(x, e.CellBounds.Y, 48, e.CellBounds.Height), ThemeColors.crText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    if (rest.Length > 0)
                        TextRenderer.DrawText(e.Graphics, rest, noRec ? UiKit.Body : UiKit.Mono, new Rectangle(x + 52, e.CellBounds.Y, Math.Max(10, e.CellBounds.Right - x - 54), e.CellBounds.Height), noRec ? fore : ThemeColors.crText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                }
            }
            e.Handled = true;
        }

        private void GridDetail_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || gridDetail.Columns[e.ColumnIndex].Name != "verdict") return;
            e.PaintBackground(e.CellBounds, true);
            string text = Convert.ToString(e.FormattedValue);
            Color back, fore; VerdictColors(text, out back, out fore);
            DrawPill(e.Graphics, e.CellBounds, text, back, fore);
            e.Handled = true;
        }

        private void GridDetail_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string name = gridDetail.Columns[e.ColumnIndex].Name;
            if (name != "coord" && name != "feat") return;
            string v = Convert.ToString(gridDetail.Rows[e.RowIndex].Cells[e.ColumnIndex].Value);
            if (v.Length == 0) return;
            try { Clipboard.SetText(v); SetStatus("NC 시리얼을 복사했습니다: " + v, StatusOkFore); }
            catch (Exception ex) { SetStatus("복사 실패: " + ex.Message, StatusBadFore); }
        }

        // ---------------------------------------------------------------- 조회
        private async void DoSearch()
        {
            var serials = PartTrace.SplitSerials(txtSerials.Text);
            if (serials.Count == 0) { SetStatus("시리얼을 입력하세요.", StatusWarnFore); return; }
            if (BaseUrl.Length == 0) { SetStatus("Config.ini 에 [PartTrack] Address 가 없습니다.", StatusBadFore); return; }
            int limit = int.Parse(AppEnv.Config.Get("PartTrack", "MaxBatch", "300"));
            if (serials.Count > limit) { SetStatus("한 번에 " + limit + "개까지 조회합니다. (" + serials.Count + "개 입력됨. 나누어 조회하세요)", StatusWarnFore); return; }

            SetBusy(true);
            _results = new List<PartResult>(); gridParts.Rows.Clear(); gridDetail.Rows.Clear(); detail.Clear();
            _emptyParts = "조회 중입니다...";
            gridParts.Invalidate();
            lblPartTitle.Text = "조회 중...";
            int timeout = int.Parse(AppEnv.Config.Get("PartTrack", "TimeoutMs", "15000"));
            double maxAge = double.Parse(AppEnv.Config.Get("PartTrack", "MaxAgeDays", "30"));
            var applies = LoadApplyLogs();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            bar.Maximum = serials.Count; bar.Value = 0;
            List<PartResult> res = null; Dictionary<int, string> models = null;
            var uiCtx = SynchronizationContext.Current;
            await Task.Run(() =>
            {
                models = PartTrace.FetchModels(BaseUrl, timeout);
                res = PartTrace.LookupMany(BaseUrl, serials, applies, timeout, maxAge,
                    (done, total) => uiCtx.Post(_ => { if (!IsDisposed) { bar.Value = Math.Min(bar.Maximum, done); SetStatus("조회 중... " + done + " / " + total, ThemeColors.crTextMuted); } }, null),
                    () => token.IsCancellationRequested);
            });
            SetBusy(false);
            ShowResults(res ?? new List<PartResult>(), models);
            int canceled = serials.Count - _results.Count;
            SetStatus(_results.Count + "개 조회 완료" + (canceled > 0 ? " (중지됨: " + canceled + "개 건너뜀)" : "") + "  ·  NC 반영 기록 " + applies.Count + "건 사용", ThemeColors.crTextMuted);
        }

        /// <summary>조회 결과를 화면에 올린다. 화면 캡처 도구도 이 길로 샘플 결과를 올린다.</summary>
        internal void ShowResults(List<PartResult> results, Dictionary<int, string> models)
        {
            _models = models ?? new Dictionary<int, string>();
            _results = results ?? new List<PartResult>();
            _emptyParts = "위에 시리얼을 붙여 넣고 [조회]를 누르세요.";
            comboFilter.SelectedIndex = 0;
            FillParts();
        }

        private void SetBusy(bool busy)
        {
            btnSearch.Enabled = !busy; btnClear.Enabled = !busy; btnClear.Visible = !busy; btnStop.Visible = busy; bar.Visible = busy;
            txtSerials.ReadOnly = busy;
            btnCopy.Enabled = btnSave.Enabled = !busy && _results.Count > 0;
        }

        private void SetStatus(string text, Color color) { lblStatus.Text = text; lblStatus.ForeColor = color; }

        /// <summary>내 PC 의 기록 + Config.ini [ApplyLog] SharedPaths(세미콜론 구분, 다른 PC 의 공유 기록)를 합친다.</summary>
        private static List<ApplyEntry> LoadApplyLogs()
        {
            var srcs = new List<List<ApplyEntry>>();
            var paths = new List<string> { AppEnv.ApplyLogPath };
            foreach (string p in AppEnv.Config.Get("ApplyLog", "SharedPaths", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                if (p.Trim().Length > 0) paths.Add(p.Trim());
            foreach (string p in paths) { try { srcs.Add(PartTrace.ReadApplyLog(p)); } catch { } }
            return PartTrace.Merge(srcs);
        }

        // ---------------------------------------------------------------- 목록 채우기
        /// <summary>0 = 전체 연계, 1 = 일부 연계 · 확인 필요, 2 = 기록 없음 · 이력 없음(가공 전 포함)</summary>
        private static int GroupOf(PartResult r)
        {
            if (r.Status == "전체 연계") return 0;
            if (r.Status == "일부 연계" || r.CheckCount > 0) return 1;
            return 2;
        }

        private void FillParts()
        {
            gridParts.Rows.Clear();
            int[] cnt = new int[3];
            foreach (PartResult r in _results) cnt[GroupOf(r)]++;
            int f = comboFilter.SelectedIndex;       // 0 모두, 1~3 은 그룹 0~2
            int shown = 0;
            foreach (PartResult r in _results)
            {
                if (f > 0 && GroupOf(r) != f - 1) continue;
                int idx = gridParts.Rows.Add(r.Serial, r.Status,
                    r.Found ? PartTrace.ModelName(_models, r.Model) : "", r.FinalSn,
                    r.First != null ? r.First.At.ToString("MM-dd HH:mm") : "", r.Last != null ? r.Last.At.ToString("MM-dd HH:mm") : "",
                    r.LastPlace, OpCell(r, 40), OpCell(r, 50), OpCell(r, 60));
                DataGridViewRow row = gridParts.Rows[idx];
                row.Tag = r;
                row.Cells["op40"].Tag = OpVerdict(r, 40); row.Cells["op50"].Tag = OpVerdict(r, 50); row.Cells["op60"].Tag = OpVerdict(r, 60);
                shown++;
            }
            cardTotal.Value = _results.Count.ToString();
            cardLinked.Value = cnt[0].ToString();
            cardCheck.Value = cnt[1].ToString();
            cardMissing.Value = cnt[2].ToString();
            lblShown.Text = _results.Count == 0 ? "" : shown + " / " + _results.Count + "건 표시";
            btnCopy.Enabled = btnSave.Enabled = _results.Count > 0;
            if (_results.Count > 0 && shown == 0) _emptyParts = "이 상태에 해당하는 부품이 없습니다.";
            if (gridParts.Rows.Count > 0) { gridParts.ClearSelection(); gridParts.Rows[0].Selected = true; gridParts.CurrentCell = gridParts.Rows[0].Cells[0]; }
            else { gridDetail.Rows.Clear(); detail.Clear(); lblPartTitle.Text = _results.Count == 0 ? "부품을 선택하면 호기별 상세가 나옵니다." : "조건에 맞는 부품이 없습니다."; }
            gridParts.Invalidate();
        }

        private static string OpVerdict(PartResult r, int op) { return PartTrace.Verdict(r.RowOfOp(op)); }

        /// <summary>한 공정 칸: "03호기  WC0002" 처럼 호기와 좌표계 NC 시리얼 뒤쪽을 짧게. 기록이 없으면 "03호기  기록 없음", 지나지 않았으면 빈칸.</summary>
        private static string OpCell(PartResult r, int op)
        {
            TraceRow t = r.RowOfOp(op);
            if (t == null) return "";
            string unit = t.Pass.Unit.ToString("D2") + "호기  ";
            if (t.Nc == null) return unit + (t.Kind == NcMatchKind.BeforeFirstRecord ? "기록 이전" : "기록 없음");
            string sn = t.Nc.CoordAfterSn ?? "";
            string tail = sn.Length > 10 ? sn.Substring(sn.Length - 10) : sn;   // 20261116WC0002
            return unit + tail + (t.Warning.Length > 0 ? " ※" : "");
        }

        // ---------------------------------------------------------------- 선택한 시리얼 상세
        private void ShowSelected()
        {
            gridDetail.Rows.Clear(); detail.Clear();
            if (gridParts.SelectedRows.Count == 0) return;
            var r = gridParts.SelectedRows[0].Tag as PartResult;
            if (r == null) return;
            lblPartTitle.Text = r.Serial + (r.FinalSn.Length > 0 ? "   (완성 " + r.FinalSn + ")" : "") + "   ·   " + (r.Found ? PartTrace.ModelName(_models, r.Model) : "이력 없음");

            Action<string, Font, Color> w = (s, fnt, c) => { int st = detail.TextLength; detail.AppendText(s + Environment.NewLine); detail.Select(st, s.Length); detail.SelectionFont = fnt; detail.SelectionColor = c; detail.Select(detail.TextLength, 0); };
            if (r.Error.Length > 0) { w("서버 조회 실패", UiKit.Bold, ThemeColors.crDanger); w(r.Error, UiKit.Body, ThemeColors.crText); return; }
            if (!r.Found) { w("이 시리얼의 통과 이력이 없습니다.", UiKit.Bold, ThemeColors.crDanger); w("투입 S/N 또는 완성 S/N 을 다시 확인하세요.", UiKit.Body, ThemeColors.crTextMuted); return; }

            foreach (TraceRow t in r.Rows)
            {
                if (t.Pass == null) continue;
                string ago = t.Nc != null ? FormatAgo(t.MinutesSinceApply) : "";
                gridDetail.Rows.Add(t.Pass.At.ToString("MM-dd HH:mm:ss"), t.Pass.Machine,
                    t.Nc != null ? t.Nc.CoordAfterSn : "", t.Nc != null ? t.Nc.FeatureAfterSn : "",
                    t.Nc != null ? t.Nc.At.ToString("MM-dd HH:mm:ss") : "", ago, PartTrace.Verdict(t));
                gridDetail.Rows[gridDetail.Rows.Count - 1].Tag = t;
            }
            gridDetail.ClearSelection();

            w("부품 정보", UiKit.Bold, ThemeColors.crText);
            w("  기종  " + PartTrace.ModelName(_models, r.Model) + " (번호 " + r.Model + ")", UiKit.Body, ThemeColors.crText);
            w("  투입  " + r.First.At.ToString("yyyy-MM-dd HH:mm:ss") + "  " + r.First.Plc + " " + r.First.Point, UiKit.Body, ThemeColors.crText);
            w("  최종  " + r.Last.At.ToString("yyyy-MM-dd HH:mm:ss") + "  " + r.Last.Plc + " " + r.Last.Point, UiKit.Body, ThemeColors.crText);
            w("  통과  " + r.Passes.Count + "건, 가공 호기 " + r.MachineCount + "곳" + (r.ViaFsn ? " (완성 S/N 으로 조회)" : ""), UiKit.Body, ThemeColors.crText);
            // 부품 기종과 NC 모델의 대응은 확인되지 않았으므로 단정하지 않고 값만 나란히 보여 준다
            var withNc = r.Rows.Where(t => t.Nc != null).ToList();
            if (withNc.Count > 0)
            {
                int ncm = PartTrace.NcModelOf(withNc[0].Nc.CoordAfterSn);
                if (ncm > 0) w("  NC 모델  M" + ncm + "  (부품 기종번호 " + r.Model + " 와 대응은 확인되지 않음)", UiKit.Small, ThemeColors.crTextMuted);
            }
            w("", UiKit.Body, ThemeColors.crText);
            w("호기별 판정", UiKit.Bold, ThemeColors.crText);
            foreach (TraceRow t in r.Rows)
            {
                if (t.Pass == null) { w("  가공 호기 통과 이력 없음 (IN/OUT 지점만)", UiKit.Body, ThemeColors.crTextMuted); continue; }
                string v = PartTrace.Verdict(t);
                Color back, c; VerdictColors(v, out back, out c);
                w("  " + t.Pass.Machine + "  " + v, UiKit.Bold, c);
                if (t.Warning.Length > 0) w("     ※ " + t.Warning, UiKit.Small, ThemeColors.crWarn);
                if (t.Kind == NcMatchKind.NoRecords) w("     이 호기의 NC 반영 기록이 없습니다.", UiKit.Small, ThemeColors.crTextMuted);
                if (t.Kind == NcMatchKind.BeforeFirstRecord) w("     기록은 있으나 모두 가공 이후입니다(K-align 사용 이전 NC).", UiKit.Small, ThemeColors.crTextMuted);
            }
            w("", UiKit.Body, ThemeColors.crText);
            w("※ NC 반영 시각은 K-align 에서 저장·전송한 시각이며 설비에 실제로 올라간 시각과 다를 수 있습니다.", UiKit.Small, ThemeColors.crTextMuted);
            w("※ 좌표계·개별 NC 시리얼 칸을 더블클릭하면 복사됩니다.", UiKit.Small, ThemeColors.crTextMuted);
            detail.Select(0, 0);
        }

        private static string FormatAgo(double minutes)
        {
            if (minutes < 60) return Math.Max(0, (int)minutes) + "분";
            if (minutes < 1440) return Math.Round(minutes / 60.0, 1) + "시간";
            return Math.Round(minutes / 1440.0, 1) + "일";
        }

        // ---------------------------------------------------------------- 내보내기
        private void CopyTable()
        {
            try { Clipboard.SetText(PartTrace.ToTsv(_results, _models)); SetStatus("표를 복사했습니다. 엑셀에 붙여 넣을 수 있습니다.", ThemeColors.crOk); }
            catch (Exception ex) { SetStatus("복사 실패: " + ex.Message, StatusBadFore); }
        }

        private void SaveTable()
        {
            using (var dlg = new SaveFileDialog { Filter = "탭 구분 텍스트(*.txt)|*.txt|CSV(*.csv)|*.csv", FileName = "NC시리얼조회_" + DateTime.Now.ToString("yyyyMMdd_HHmm") })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string tsv = PartTrace.ToTsv(_results, _models);
                    if (dlg.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                        tsv = string.Join(Environment.NewLine, tsv.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None).Select(l => string.Join(",", l.Split('\t').Select(CsvCell))));
                    File.WriteAllText(dlg.FileName, tsv, new UTF8Encoding(true));
                    SetStatus("저장했습니다: " + dlg.FileName, ThemeColors.crOk);
                }
                catch (Exception ex) { SetStatus("저장 실패: " + ex.Message, StatusBadFore); }
            }
        }

        private static string CsvCell(string s) { return s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s; }
    }
}
