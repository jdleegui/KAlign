using System;

namespace KAlign.App
{
    /// <summary>모드 전환 이벤트 버스 (ui_spec 2.22)</summary>
    internal static class GlobalEvents
    {
        public static event Action<object, eMode> OnModeChanged;

        public static void RaiseModeChanged(object sender, eMode mode)
        {
            Action<object, eMode> h = OnModeChanged;
            if (h != null) h(sender, mode);
        }
    }
}
