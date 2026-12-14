using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>원본/수정 NC 를 좌우로 비교하고 변경 축 값을 강조 (ui_spec 5.5)</summary>
    internal class NCDiffBox : UserControl
    {
        public class SyncRichTextBox : RichTextBox
        {
            public event Action<Message> HScrollMessage;

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 276)   // WM_HSCROLL
                {
                    Action<Message> h = HScrollMessage;
                    if (h != null) h(m);
                }
                base.WndProc(ref m);
            }
        }

        public struct AxisToken
        {
            public char Axis;
            public string Value;
            public int Start;
            public int Length;
            public AxisToken(char axis, string value, int start, int length) { Axis = axis; Value = value; Start = start; Length = length; }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        private const int EM_GETSCROLLPOS = 1245;
        private const int EM_SETSCROLLPOS = 1246;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref POINT lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private readonly SplitContainer split;
        private readonly SyncRichTextBox rtbOrgNC;
        private readonly SyncRichTextBox rtbModifyNC;
        private bool _syncing;

        public NCDiffBox()
        {
            Dock = DockStyle.Fill;
            split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, BackColor = Color.White, SplitterWidth = 14 };
            rtbOrgNC = new SyncRichTextBox
            {
                Dock = DockStyle.Fill,
                Font = UiKit.Mono,
                ReadOnly = true,
                WordWrap = false,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.Horizontal,
                BackColor = ThemeColors.crCardFill,
                ForeColor = ThemeColors.crText
            };
            rtbModifyNC = new SyncRichTextBox
            {
                Dock = DockStyle.Fill,
                Font = UiKit.Mono,
                ReadOnly = true,
                WordWrap = false,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.Both,
                BackColor = ThemeColors.crCardFill,
                ForeColor = ThemeColors.crText
            };
            rtbModifyNC.VScroll += delegate { SyncVScroll(); };
            rtbModifyNC.MouseWheel += delegate { SyncVScroll(); };
            rtbModifyNC.KeyUp += delegate { SyncVScroll(); };
            rtbModifyNC.Resize += delegate { SyncVScroll(); };
            rtbModifyNC.HScrollMessage += SyncHScroll;
            rtbOrgNC.HScrollMessage += SyncHScroll;
            // 왼쪽(원본) / 오른쪽(보정 후) 각각 제목 줄이 있는 테두리 상자
            split.Panel1.Controls.Add(Wrap(rtbOrgNC, "원본 NC"));
            split.Panel2.Controls.Add(Wrap(rtbModifyNC, "보정 후 NC"));
            Controls.Add(split);
            Load += delegate { try { split.SplitterDistance = Math.Max(1, ClientSize.Width / 2); } catch { } };
            Resize += delegate { try { if (ClientSize.Width > 2) split.SplitterDistance = ClientSize.Width / 2; } catch { } };
        }

        private static Panel Wrap(Control inner, string title)
        {
            var frame = new Panel { Dock = DockStyle.Fill, BackColor = ThemeColors.crBorder, Padding = new Padding(1) };
            var box = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            inner.Dock = DockStyle.Fill;
            box.Controls.Add(inner);
            box.Controls.Add(new CardHeader { Text = title, Icon = IconKind.Code, Height = 38 });
            frame.Controls.Add(box);
            return frame;
        }

        public void LoadContents(string[] orgContents, string[] modifyContents)
        {
            rtbOrgNC.Clear();
            rtbModifyNC.Clear();
            if (orgContents != null) rtbOrgNC.Text = string.Join(Environment.NewLine, orgContents);
            if (modifyContents != null) rtbModifyNC.Text = string.Join(Environment.NewLine, modifyContents);
            SyncVScroll();
        }

        public void HighlightDiffLine(bool bFanuc, int lineIndex, string orgLine, string modifyLine, Color highlightColor)
        {
            int first = rtbModifyNC.GetFirstCharIndexFromLine(lineIndex);
            if (first < 0) return;
            foreach (AxisToken t in GetChangedAxisTokens(bFanuc, orgLine, modifyLine))
            {
                rtbModifyNC.Select(first + t.Start, t.Length);
                rtbModifyNC.SelectionBackColor = highlightColor;
            }
            rtbModifyNC.Select(rtbModifyNC.TextLength, 0);
        }

        public bool ScrollLineToTop(string searchText)
        {
            if (string.IsNullOrEmpty(searchText)) return false;
            int idx = rtbModifyNC.Find(searchText, RichTextBoxFinds.None);
            if (idx < 0) return false;
            int line = rtbModifyNC.GetLineFromCharIndex(idx);
            int first = rtbModifyNC.GetFirstCharIndexFromLine(line);
            rtbModifyNC.SelectionStart = first;
            rtbModifyNC.SelectionLength = 0;
            rtbModifyNC.ScrollToCaret();
            SyncVScroll();
            return true;
        }

        // ------------------------------------------------------------ 차이 토큰
        private static List<AxisToken> GetChangedAxisTokens(bool bFanuc, string orgLine, string modifyLine)
        {
            var result = new List<AxisToken>();
            List<AxisToken> org = bFanuc ? ParseAxisTokens(orgLine) : ParseAxisTokensByComma(orgLine);
            List<AxisToken> mod = bFanuc ? ParseAxisTokens(modifyLine) : ParseAxisTokensByComma(modifyLine);
            foreach (AxisToken m in mod)
            {
                AxisToken? found = null;
                foreach (AxisToken o in org)
                    if (o.Axis == m.Axis) { found = o; break; }
                if (!found.HasValue || found.Value.Value != m.Value) result.Add(m);
            }
            return result;
        }

        private static void AddHash998Token(List<AxisToken> list, string line)
        {
            int p = line.IndexOf("998=", StringComparison.Ordinal);
            if (p < 0) return;
            int s = p + "998=".Length;
            int i = s;
            while (i < line.Length && !char.IsWhiteSpace(line[i]) && line[i] != '(') i++;
            string v = line.Substring(s, i - s);
            list.Add(new AxisToken('#', v, s, v.Length));
        }

        private static List<AxisToken> ParseAxisTokens(string line)
        {
            var list = new List<AxisToken>();
            if (string.IsNullOrEmpty(line)) return list;
            int i = 0;
            while (i < line.Length)
            {
                char c = line[i];
                if (c == 'X' || c == 'Y' || c == 'Z')
                {
                    i++;
                    int s = i;
                    while (i < line.Length && (char.IsDigit(line[i]) || line[i] == '.' || line[i] == '-')) i++;
                    if (i > s) list.Add(new AxisToken(c, line.Substring(s, i - s), s, i - s));
                }
                else i++;
            }
            AddHash998Token(list, line);
            return list;
        }

        private static List<AxisToken> ParseAxisTokensByComma(string line)
        {
            var list = new List<AxisToken>();
            int a = line.IndexOf('('), b = line.LastIndexOf(')');
            if (a < 0 || b <= a) { AddHash998Token(list, line); return list; }
            string body = line.Substring(a + 1, b - a - 1);
            string key = AppEnv.Config.Get("Output", "Siemens_FeatureCoordinateName", "P_G441");
            string[] tokens = body.Split(',');
            int n = line.Contains(key) ? 6 : 4;
            AddAxisToken(list, tokens, a + 1, n, 'X');
            AddAxisToken(list, tokens, a + 1, n + 1, 'Y');
            AddAxisToken(list, tokens, a + 1, n + 2, 'Z');
            AddHash998Token(list, line);
            return list;
        }

        private static void AddAxisToken(List<AxisToken> list, string[] tokens, int bodyStart, int index, char axis)
        {
            if (tokens.Length <= index) return;
            string t = tokens[index];
            string tr = t.Trim();
            int off = 0;
            for (int i = 0; i < index; i++) off += tokens[i].Length + 1;
            off += t.Length - t.TrimStart().Length;
            list.Add(new AxisToken(axis, tr, bodyStart + off, tr.Length));
        }

        // ------------------------------------------------------------ 스크롤 동기화
        private void SyncVScroll()
        {
            if (_syncing) return;
            if (!rtbModifyNC.IsHandleCreated || !rtbOrgNC.IsHandleCreated) return;
            _syncing = true;
            try
            {
                var pt = new POINT();
                SendMessage(rtbModifyNC.Handle, EM_GETSCROLLPOS, IntPtr.Zero, ref pt);
                SendMessage(rtbOrgNC.Handle, EM_SETSCROLLPOS, IntPtr.Zero, ref pt);
            }
            finally { _syncing = false; }
        }

        private void SyncHScroll(Message m)
        {
            if (_syncing) return;
            try
            {
                _syncing = true;
                RichTextBox target = m.HWnd == rtbOrgNC.Handle ? (RichTextBox)rtbModifyNC : rtbOrgNC;
                if (target.IsHandleCreated) SendMessage(target.Handle, m.Msg, m.WParam, m.LParam);
            }
            finally { _syncing = false; }
        }
    }
}
