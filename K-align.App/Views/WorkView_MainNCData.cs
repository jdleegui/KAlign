using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using KAlign.Core.Common;

namespace KAlign.App
{
    /// <summary>원본 NC 코드(좌표 보정 파일)를 읽기 전용으로 표시</summary>
    internal class WorkView_MainNCData : UserControl
    {
        private readonly RichTextBox richTextBoxNC;

        public WorkView_MainNCData()
        {
            Size = new Size(860, 540);
            BackColor = Color.White;
            Padding = new Padding(14);
            richTextBoxNC = new RichTextBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, ReadOnly = true, WordWrap = false,
                BackColor = ThemeColors.crCardFill, ForeColor = ThemeColors.crText, Font = UiKit.Mono
            };
            Controls.Add(UiKit.Framed(richTextBoxNC));
            Controls[0].Dock = DockStyle.Fill;
            Load += delegate { UpdateViewerContents(); };
        }

        /// <summary>줄이 없으면 기존 내용을 유지한다(원본 동작).</summary>
        public void UpdateViewerContents()
        {
            var s = AppEnv.Session;
            if (string.IsNullOrEmpty(s.CoordinatePath) || !File.Exists(s.CoordinatePath)) return;
            string[] lines = Util.ReadLines(s.CoordinatePath, s.CoordinateEncoding);
            if (lines.Length <= 0) return;
            richTextBoxNC.Clear();
            var sb = new StringBuilder();
            foreach (string l in lines) sb.AppendLine(l);
            richTextBoxNC.Text = sb.ToString();
            richTextBoxNC.SelectionStart = 0;
            richTextBoxNC.ScrollToCaret();
        }
    }
}
