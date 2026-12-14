using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Windows.Forms;
using KAlign.Core.Engine;

namespace KAlign.App
{
    /// <summary>
    /// NG 형상 지도. 비교 리포트의 "형상 지도" 버튼으로 연다.
    /// 6면 이미지 위에 홀번호 마커를 그리고, 보정 결과(공정·항목·형상)에 따라 OK 초록 / NG 빨강 / ERROR 보라로 칠한다.
    ///  - 공정: 위 목록에서 한 공정만 또는 전체
    ///  - 형상: 이미지의 마커, 오른쪽 목록의 홀 한 줄(같은 홀의 항목을 묶음)
    ///  - 항목: 오른쪽 아래 표(X, Y, Z, D, 위치도 등 한 줄씩)
    /// 값은 세션의 보정 결과에서 읽기만 한다.
    /// </summary>
    internal class FrmHoleMap : Form
    {
        private readonly HoleMapView map;
        private readonly ComboBox comboOp, comboFace, comboShow;
        private readonly StatCard cardHoles, cardNg, cardErr, cardOk;
        private readonly DataGridView gridHoles, gridItems;
        private readonly Label labelFace, labelNote, labelDetail;
        private readonly RoundButton btnPrev, btnNext, btnFit, btnSave, btnClose;
        private readonly Panel mapFrame;
        private readonly string[] _faceKeys = HoleMapData.FaceOrder;

        private List<HoleStatus> _all = new List<HoleStatus>();          // 지도에 위치가 있는 홀 전체(공정 선택 반영)
        private List<HoleStatus> _unmapped = new List<HoleStatus>();     // 위치를 모르는 형상 (BottomFace, CutInFace 등)
        private readonly Dictionary<string, List<HoleStatus>> _byFace = new Dictionary<string, List<HoleStatus>>();
        private bool _busy;

        public FrmHoleMap(string initialOp, string initialFeature = null)
        {
            Font = UiKit.Body;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(1360, 820);
            MinimumSize = new Size(1040, 600);
            StartPosition = FormStartPosition.CenterParent;
            Text = "NG 형상 지도";
            Icon = UiKit.AppIcon;
            ShowInTaskbar = false;
            BackColor = ThemeColors.crBackgroundMainForm;

            cardHoles = new StatCard { Caption = "표시 형상(홀)", Value = "0", Accent = ThemeColors.crAccent, Size = new Size(150, 62) };
            cardOk = new StatCard { Caption = "OK", Value = "0", Accent = ThemeColors.crOk, Size = new Size(110, 62) };
            cardNg = new StatCard { Caption = "NG", Value = "0", Accent = ThemeColors.crDanger, Size = new Size(110, 62) };
            cardErr = new StatCard { Caption = "ERROR", Value = "0", Accent = Color.FromArgb(147, 51, 234), Size = new Size(110, 62) };

            Label lOp = UiKit.MakeLabel("공정", true), lFace = UiKit.MakeLabel("면", true), lShow = UiKit.MakeLabel("표시", true);
            comboOp = UiKit.MakeCombo(); comboOp.Width = 230;
            comboFace = UiKit.MakeCombo(); comboFace.Width = 160;
            comboShow = UiKit.MakeCombo(); comboShow.Width = 150;
            comboShow.Items.AddRange(new object[] { "전체 홀", "NG·ERROR 만" }); comboShow.SelectedIndex = 0;

            labelFace = new Label { AutoSize = false, Font = UiKit.Title, ForeColor = ThemeColors.crText, BackColor = Color.Transparent };
            labelNote = new Label { AutoSize = false, Font = UiKit.Small, ForeColor = ThemeColors.crTextMuted, BackColor = Color.Transparent };
            labelDetail = new Label { AutoSize = false, Font = UiKit.Bold, ForeColor = ThemeColors.crText, BackColor = Color.Transparent };

            map = new HoleMapView();
            mapFrame = UiKit.Framed(map);

            gridHoles = new DataGridView(); GridStyle.Apply(gridHoles, 26);
            gridItems = new DataGridView(); GridStyle.Apply(gridItems, 26);
            foreach (string h in new[] { "홀", "상태", "NG", "ERR", "공정", "명칭" }) gridHoles.Columns.Add(h, h);
            gridHoles.Columns[0].Width = 64; gridHoles.Columns[1].Width = 64; gridHoles.Columns[2].Width = 40; gridHoles.Columns[3].Width = 42; gridHoles.Columns[4].Width = 150;
            gridHoles.Columns[5].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (string h in new[] { "공정", "항목", "측정 편차", "보정 후 편차", "공차", "판정" }) gridItems.Columns.Add(h, h);
            gridItems.Columns[0].Width = 130; gridItems.Columns[1].Width = 54; gridItems.Columns[2].Width = 80; gridItems.Columns[3].Width = 92; gridItems.Columns[4].Width = 110;
            gridItems.Columns[5].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (DataGridView g in new[] { gridHoles, gridItems })
            {
                g.ReadOnly = true; g.AllowUserToAddRows = false; g.AllowUserToDeleteRows = false; g.RowHeadersVisible = false;
                g.SelectionMode = DataGridViewSelectionMode.FullRowSelect; g.MultiSelect = false;
                g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
                foreach (DataGridViewColumn c in g.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
            }

            btnPrev = new RoundButton { Text = "이전 NG", Size = new Size(96, 34), Kind = ButtonKind.Secondary, Icon = IconKind.ArrowLeft };
            btnNext = new RoundButton { Text = "다음 NG", Size = new Size(96, 34), Kind = ButtonKind.Secondary, Icon = IconKind.ArrowRight, IconRight = true };
            btnFit = new RoundButton { Text = "전체 보기", Size = new Size(100, 34), Kind = ButtonKind.Secondary };
            btnSave = new RoundButton { Text = "PNG 저장", Size = new Size(110, 38), Kind = ButtonKind.Secondary, Icon = IconKind.Save };
            btnClose = new RoundButton { Text = "닫기", Size = new Size(100, 38), Kind = ButtonKind.Primary };
            btnPrev.Click += delegate { StepProblem(-1); };
            btnNext.Click += delegate { StepProblem(1); };
            btnFit.Click += delegate { map.Fit(); map.Invalidate(); };
            btnSave.Click += delegate { SavePng(); };
            btnClose.Click += delegate { Close(); };

            // 공정 목록
            AlignSession s = AppEnv.Session;
            comboOp.Items.Add(new ComboBoxItem { Text = "전체", Tag = "전체" });
            foreach (KeyValuePair<string, KAlign.Core.Model.OperationGroup> kv in s.Ops.Pairs) comboOp.Items.Add(new ComboBoxItem { Text = kv.Key, Tag = kv.Key });
            int sel = 0;
            for (int i = 0; i < comboOp.Items.Count; i++) if ((string)((ComboBoxItem)comboOp.Items[i]).Tag == initialOp) { sel = i; break; }
            comboOp.SelectedIndex = sel;

            comboOp.SelectedIndexChanged += delegate { if (!_busy) { Rebuild(null); } };
            comboFace.SelectedIndexChanged += delegate { if (!_busy) ShowFace(); };
            comboShow.SelectedIndexChanged += delegate { map.OnlyProblems = comboShow.SelectedIndex == 1; map.Invalidate(); };
            map.SpotClicked += delegate(HoleStatus h) { SelectHole(h, false); };
            gridHoles.SelectionChanged += delegate { if (!_busy) OnHoleRowSelected(); };

            Controls.AddRange(new Control[] { lOp, comboOp, lFace, comboFace, lShow, comboShow, cardHoles, cardOk, cardNg, cardErr, labelFace, mapFrame, gridHoles, labelDetail, gridItems,
                                              labelNote, btnPrev, btnNext, btnFit, btnSave, btnClose });
            Resize += delegate { DoLayout(lOp, lFace, lShow); };
            DoLayout(lOp, lFace, lShow);
            Rebuild(initialFeature);
        }

        private void DoLayout(Label lOp, Label lFace, Label lShow)
        {
            const int m = 16;
            int x = m, y = 12;
            cardHoles.Location = new Point(x, y); x = cardHoles.Right + 8;
            cardOk.Location = new Point(x, y); x = cardOk.Right + 8;
            cardNg.Location = new Point(x, y); x = cardNg.Right + 8;
            cardErr.Location = new Point(x, y); x = cardErr.Right + 24;
            lOp.Location = new Point(x, y + 6); comboOp.Location = new Point(lOp.Right + 6, y + 2); x = comboOp.Right + 14;
            lFace.Location = new Point(x, y + 6); comboFace.Location = new Point(lFace.Right + 6, y + 2); x = comboFace.Right + 14;
            lShow.Location = new Point(x, y + 6); comboShow.Location = new Point(lShow.Right + 6, y + 2);
            int top = cardHoles.Bottom + 8;
            int rightW = Math.Max(380, Math.Min(520, ClientSize.Width / 3));
            btnClose.Location = new Point(ClientSize.Width - m - btnClose.Width, ClientSize.Height - m - btnClose.Height);
            btnSave.Location = new Point(btnClose.Left - 8 - btnSave.Width, btnClose.Top);
            btnNext.Location = new Point(m + 0, btnClose.Top + 2); btnPrev.Location = new Point(btnNext.Right + 8, btnClose.Top + 2);
            btnPrev.Location = new Point(m, btnClose.Top + 2); btnNext.Location = new Point(btnPrev.Right + 8, btnClose.Top + 2); btnFit.Location = new Point(btnNext.Right + 8, btnClose.Top + 2);
            labelNote.SetBounds(btnFit.Right + 14, btnClose.Top - 2, Math.Max(0, btnSave.Left - btnFit.Right - 24), btnClose.Height + 4);
            int bottom = btnClose.Top - 10;
            labelFace.SetBounds(m, top, ClientSize.Width - rightW - m * 3, 22);
            mapFrame.SetBounds(m, labelFace.Bottom + 2, ClientSize.Width - rightW - m * 3, Math.Max(0, bottom - labelFace.Bottom - 2));
            int rx = mapFrame.Right + m;
            int half = (bottom - top - 6) / 2;
            gridHoles.SetBounds(rx, top, rightW, Math.Max(0, half));
            labelDetail.SetBounds(rx, gridHoles.Bottom + 6, rightW, 22);
            gridItems.SetBounds(rx, labelDetail.Bottom + 2, rightW, Math.Max(0, bottom - labelDetail.Bottom - 2));
        }

        // ------------------------------------------------------------------ 데이터
        private void Rebuild(string focusFeature)
        {
            _busy = true;
            try
            {
                var ci = comboOp.SelectedItem as ComboBoxItem;
                string op = ci == null ? "전체" : (string)ci.Tag;
                _unmapped = new List<HoleStatus>();
                _all = HoleStatusBuilder.Build(AppEnv.Session, op, _unmapped);
                _byFace.Clear();
                foreach (HoleStatus h in _all)
                {
                    List<HoleStatus> l;
                    if (!_byFace.TryGetValue(h.Spot.Face, out l)) { l = new List<HoleStatus>(); _byFace[h.Spot.Face] = l; }
                    l.Add(h);
                }
                int ok = 0, ng = 0, er = 0;
                foreach (HoleStatus h in _all) { if (h.State == HoleState.Ok) ok++; else if (h.State == HoleState.Ng) ng++; else if (h.State == HoleState.Error) er++; }
                cardHoles.Value = _all.Count.ToString(CultureInfo.InvariantCulture);
                cardOk.Value = ok.ToString(CultureInfo.InvariantCulture); cardNg.Value = ng.ToString(CultureInfo.InvariantCulture); cardErr.Value = er.ToString(CultureInfo.InvariantCulture);

                // 면 목록: 그 공정에 형상이 있는 면만, NG 건수를 같이 표시
                string keep = comboFace.SelectedItem is ComboBoxItem ? (string)((ComboBoxItem)comboFace.SelectedItem).Tag : null;
                comboFace.Items.Clear();
                string firstProblem = null, firstAny = null;
                foreach (string fk in _faceKeys)
                {
                    List<HoleStatus> l;
                    if (!_byFace.TryGetValue(fk, out l) || l.Count == 0) continue;
                    int p = 0; foreach (HoleStatus h in l) if (h.State == HoleState.Ng || h.State == HoleState.Error) p++;
                    comboFace.Items.Add(new ComboBoxItem { Text = HoleMapData.FaceTitle[fk] + "  (" + l.Count + (p > 0 ? ", NG " + p : "") + ")", Tag = fk });
                    if (firstAny == null) firstAny = fk;
                    if (p > 0 && firstProblem == null) firstProblem = fk;
                }
                string pick = null;
                if (focusFeature != null) { HoleSpot sp = HoleMapData.Find(focusFeature); if (sp != null && _byFace.ContainsKey(sp.Face)) pick = sp.Face; }
                if (pick == null && keep != null && _byFace.ContainsKey(keep)) pick = keep;
                if (pick == null) pick = firstProblem ?? firstAny;
                for (int i = 0; i < comboFace.Items.Count; i++) if ((string)((ComboBoxItem)comboFace.Items[i]).Tag == pick) comboFace.SelectedIndex = i;
                if (comboFace.SelectedIndex < 0 && comboFace.Items.Count > 0) comboFace.SelectedIndex = 0;
            }
            finally { _busy = false; }
            ShowFace(focusFeature);
        }

        private string CurrentFace()
        {
            var ci = comboFace.SelectedItem as ComboBoxItem;
            return ci == null ? null : (string)ci.Tag;
        }

        private void ShowFace(string focusFeature = null)
        {
            string fk = CurrentFace();
            AlignSession s = AppEnv.Session;
            if (fk == null)
            {
                string why = !HoleMapData.Available ? HoleMapData.LoadError
                    : (s.ComputeStep < 2 || s.Ops.Count == 0 ? "보정 결과가 없습니다. 메인에서 측정 데이터를 열고 매칭을 실행하세요." : "이 공정에는 홀 지도에 위치가 있는 형상이 없습니다.");
                map.SetFace(null, null, why);
                labelFace.Text = ""; FillHoles(new List<HoleStatus>()); labelNote.Text = NoteText(null);
                return;
            }
            HoleFace face = HoleMapData.Face(fk);
            List<HoleStatus> holes = _byFace.ContainsKey(fk) ? _byFace[fk] : new List<HoleStatus>();
            map.SetFace(face == null ? null : face.ImageFile, holes, "");
            map.OnlyProblems = comboShow.SelectedIndex == 1;
            int ng = 0, er = 0; foreach (HoleStatus h in holes) { if (h.State == HoleState.Ng) ng++; else if (h.State == HoleState.Error) er++; }
            labelFace.Text = (face == null ? fk : face.Title) + "   홀 " + holes.Count + "개  ·  NG " + ng + "  ERROR " + er;
            FillHoles(holes);
            labelNote.Text = NoteText(face);
            HoleStatus target = null;
            if (focusFeature != null) { HoleSpot sp = HoleMapData.Find(focusFeature); if (sp != null) target = holes.Find(h => string.Equals(h.HoleId, sp.Id, StringComparison.OrdinalIgnoreCase)); }
            if (target == null) target = holes.Find(h => h.State == HoleState.Ng || h.State == HoleState.Error);
            if (target != null) SelectHole(target, true); else { ClearDetail(); }
        }

        private string NoteText(HoleFace face)
        {
            string t = "마커 위에 마우스를 올리면 항목이 보입니다. 휠 확대·끌기 이동·더블클릭 전체 보기.";
            if (face != null && face.MaxErrorPx > 2) t += "  이 면은 홀 위치가 약 " + face.MaxErrorPx.ToString("0") + "px 어긋날 수 있습니다.";
            if (_unmapped.Count > 0)
            {
                var names = new List<string>(); foreach (HoleStatus u in _unmapped) { if (names.Count < 4) names.Add(u.HoleId); }
                t += "  지도에 위치가 없는 형상 " + _unmapped.Count + "개(" + string.Join(", ", names.ToArray()) + (_unmapped.Count > 4 ? " …" : "") + ")는 표에서만 확인하세요.";
            }
            return t;
        }

        private static string StateText(HoleState s) { return s == HoleState.Ok ? "OK" : s == HoleState.Ng ? "NG" : s == HoleState.Error ? "ERROR" : "-"; }
        private static Color RowColor(HoleState s) { return s == HoleState.Ng ? ThemeColors.crdgvNGLine : (s == HoleState.Error ? ThemeColors.crdgvERRORLine : Color.White); }

        private void FillHoles(List<HoleStatus> holes)
        {
            _busy = true;
            gridHoles.SuspendLayout();
            gridHoles.Rows.Clear();
            // NG·ERROR 먼저, 그다음 번호 순
            var sorted = new List<HoleStatus>(holes);
            sorted.Sort((a, b) =>
            {
                int ra = a.State == HoleState.Error ? 0 : a.State == HoleState.Ng ? 1 : 2, rb = b.State == HoleState.Error ? 0 : b.State == HoleState.Ng ? 1 : 2;
                if (ra != rb) return ra.CompareTo(rb);
                return NumKey(a.HoleId).CompareTo(NumKey(b.HoleId));
            });
            foreach (HoleStatus h in sorted)
            {
                int i = gridHoles.Rows.Add(h.HoleId, StateText(h.State), h.NgCount, h.ErrCount, string.Join(", ", h.Ops.ToArray()), h.Spot != null ? h.Spot.Name : "");
                gridHoles.Rows[i].Tag = h;
                gridHoles.Rows[i].DefaultCellStyle.BackColor = RowColor(h.State);
            }
            gridHoles.ClearSelection(); gridHoles.CurrentCell = null;
            gridHoles.ResumeLayout(true);
            _busy = false;
        }

        private static long NumKey(string id)
        {
            int k = 0; while (k < id.Length && !char.IsDigit(id[k])) k++;
            int n; int.TryParse(k < id.Length ? id.Substring(k) : "0", out n);
            return (long)(id.Substring(0, k).GetHashCode() & 0xFFFF) * 100000L + n;
        }

        private void OnHoleRowSelected()
        {
            if (gridHoles.SelectedRows.Count == 0) return;
            HoleStatus h = gridHoles.SelectedRows[0].Tag as HoleStatus;
            if (h != null) SelectHole(h, true);
        }

        private void SelectHole(HoleStatus h, bool zoom)
        {
            if (h == null) return;
            _busy = true;
            try
            {
                foreach (DataGridViewRow r in gridHoles.Rows)
                    if (r.Tag == h) { r.Selected = true; if (r.Index >= 0) gridHoles.FirstDisplayedScrollingRowIndex = Math.Max(0, r.Index - 2); break; }
                map.Selected = h;
                if (zoom) map.FocusOn(h);
                labelDetail.Text = h.HoleId + "   " + StateText(h.State) + (h.Spot != null && !string.IsNullOrEmpty(h.Spot.Name) ? "   " + h.Spot.Name : "")
                    + (h.Spot != null && h.Spot.TipOnly ? "   (위치 근사)" : "");
                gridItems.Rows.Clear();
                foreach (ItemStatus i in h.Items)
                {
                    int ix = gridItems.Rows.Add(i.Op, i.Parameter, F(i.Deviation), F(i.CorrectedDeviation), F(i.Lower) + " ~ " + F(i.Upper),
                                               i.State == HoleState.Ok ? "OK" : (i.Why.Length > 0 ? i.Why : "NG"));
                    gridItems.Rows[ix].DefaultCellStyle.BackColor = RowColor(i.State);
                }
                gridItems.ClearSelection(); gridItems.CurrentCell = null;
            }
            finally { _busy = false; }
        }

        private void ClearDetail() { labelDetail.Text = "홀을 고르면 항목별 결과가 보입니다."; gridItems.Rows.Clear(); map.Selected = null; }

        private static string F(float v) { return float.IsNaN(v) || float.IsInfinity(v) ? "-" : v.ToString("0.000", CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ NG 건너뛰기
        private void StepProblem(int dir)
        {
            var list = new List<HoleStatus>();
            foreach (string fk in _faceKeys)
            {
                List<HoleStatus> l; if (!_byFace.TryGetValue(fk, out l)) continue;
                var ps = l.FindAll(h => h.State == HoleState.Ng || h.State == HoleState.Error);
                ps.Sort((a, b) => NumKey(a.HoleId).CompareTo(NumKey(b.HoleId)));
                list.AddRange(ps);
            }
            if (list.Count == 0) { Msg.Show("NG 또는 ERROR 형상이 없습니다."); return; }
            int cur = map.Selected == null ? -1 : list.IndexOf(map.Selected);
            int next = cur < 0 ? (dir > 0 ? 0 : list.Count - 1) : (cur + dir + list.Count) % list.Count;
            HoleStatus h2 = list[next];
            if (CurrentFace() != h2.Spot.Face)
            {
                for (int i = 0; i < comboFace.Items.Count; i++) if ((string)((ComboBoxItem)comboFace.Items[i]).Tag == h2.Spot.Face) { comboFace.SelectedIndex = i; break; }
            }
            SelectHole(h2, true);
        }

        private void SavePng()
        {
            using (var dlg = new SaveFileDialog { Filter = "PNG 이미지|*.png", FileName = "NG형상지도_" + (CurrentFace() ?? "면") + "_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".png", Title = "NG 형상 지도 저장" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                using (Bitmap bmp = map.RenderFull(1800))
                {
                    if (bmp == null) { Msg.Show("저장할 이미지가 없습니다."); return; }
                    bmp.Save(dlg.FileName, ImageFormat.Png);
                }
                OutputLog.Write("NG 형상 지도 저장: " + dlg.FileName);
            }
        }

        // 개발용(화면 캡처 스크립트)
        internal void DevPickFace(string key) { for (int i = 0; i < comboFace.Items.Count; i++) if ((string)((ComboBoxItem)comboFace.Items[i]).Tag == key) { comboFace.SelectedIndex = i; return; } }
        internal HoleMapView DevMap { get { return map; } }
        internal string DevSummary() { return "holes=" + _all.Count + " unmapped=" + _unmapped.Count + " faces=" + comboFace.Items.Count; }
    }
}
