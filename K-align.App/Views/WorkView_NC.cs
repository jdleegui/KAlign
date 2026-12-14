using System;
using System.Drawing;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>원본 NC / 변경 NC 비교</summary>
    internal class WorkView_NC : UserControl
    {
        private readonly NCDiffBox ncDiffBoxData;
        private string CurrentOperation = "전체";
        private int CurrentFilterIndex;

        public WorkView_NC()
        {
            Size = new Size(666, 491);
            BackColor = Color.White;
            Padding = new Padding(14);
            ncDiffBoxData = new NCDiffBox();
            Controls.Add(ncDiffBoxData);
            VisibleChanged += delegate { if (Visible) updateUI(); };
        }

        public void onNCMenuChanged(object sender, WorkMenu_NC.NCMemuChangedEventArgs e)
        {
            CurrentOperation = e.Operation;
            CurrentFilterIndex = e.FilterIndex < 0 ? 0 : e.FilterIndex;
            updateUI();
            if (CurrentOperation != "전체") ncDiffBoxData.ScrollLineToTop(CurrentOperation);
        }

        private void updateUI()
        {
            var s = AppEnv.Session;
            string[] org, mod;
            System.Collections.Generic.List<int> idx;
            if (CurrentFilterIndex == 0) { org = s.OrgCoordinateLines; mod = s.ModCoordinateLines; idx = s.ModCoordinateIndex; }
            else { org = s.OrgFeatureLines; mod = s.ModFeatureLines; idx = s.ModFeatureIndex; }
            ncDiffBoxData.LoadContents(org, s.IncSn(mod));
            foreach (int n in idx)
                if (n >= 0 && n < org.Length && n < mod.Length)
                    ncDiffBoxData.HighlightDiffLine(s.IsFanuc, n, org[n], mod[n], ThemeColors.crDiffHighlight);
        }

        internal void ForceRefresh() { updateUI(); }
        internal bool ScrollTo(string text) { return ncDiffBoxData.ScrollLineToTop(text); }
    }
}
