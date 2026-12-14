using System.Drawing;
using System.Windows.Forms;

namespace KAlign.App
{
    /// <summary>자리표시자. 원본에서도 UI로 도달할 수 없다 (ui_spec 2.13)</summary>
    internal class WorkView_MainResult : UserControl
    {
        public WorkView_MainResult()
        {
            Size = new Size(750, 513);
            Controls.Add(new CheckBox { Text = "Main Result", AutoSize = true, Location = new Point(216, 157) });
        }
    }
}
