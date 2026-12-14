using System.Drawing;

namespace KAlign.App
{
    /// <summary>화면 색상 팔레트. 밝은 업무용 테마: 연한 회청색 배경 + 흰 카드 + 남색 헤더 + 파란 강조색.</summary>
    internal static class ThemeColors
    {
        // 바탕
        public static readonly Color crBackgroundMainForm = Color.FromArgb(241, 244, 249);   // 앱 바탕
        public static readonly Color crSurface = Color.White;                                 // 카드/패널
        public static readonly Color crCardFill = Color.FromArgb(247, 249, 252);              // 카드 안쪽
        public static readonly Color crBorder = Color.FromArgb(221, 227, 238);
        public static readonly Color crBgSplitterLine = crBackgroundMainForm;

        // 헤더(상단 띠)
        public static readonly Color crHeaderLeft = Color.FromArgb(20, 33, 61);
        public static readonly Color crHeaderRight = Color.FromArgb(31, 66, 128);
        public static readonly Color crTextOnDark = Color.White;
        public static readonly Color crTextOnDarkMuted = Color.FromArgb(176, 193, 226);

        // 강조색
        public static readonly Color crAccent = Color.FromArgb(47, 111, 235);
        public static readonly Color crAccentHover = Color.FromArgb(73, 130, 244);
        public static readonly Color crAccentDown = Color.FromArgb(31, 85, 196);
        public static readonly Color crAccentSoft = Color.FromArgb(226, 236, 253);
        public static readonly Color crDisabled = Color.FromArgb(184, 196, 217);

        // 글자
        public static readonly Color crText = Color.FromArgb(30, 41, 59);
        public static readonly Color crTextMuted = Color.FromArgb(100, 116, 139);

        // 영역별 배경(호환용 이름 유지)
        public static readonly Color crWorkMenuBgColor = crSurface;
        public static readonly Color crWorkViewerBgColor = crSurface;
        public static readonly Color crWorkViewerTitleBgColor = crSurface;

        // 표
        public static readonly Color crGridLine = Color.FromArgb(230, 235, 243);
        public static readonly Color crGridHeader = Color.FromArgb(237, 242, 250);
        public static readonly Color crGridHeaderText = Color.FromArgb(51, 65, 85);
        public static readonly Color crRowAlt = Color.FromArgb(249, 251, 254);
        public static readonly Color crSelect = Color.FromArgb(219, 234, 254);

        // 판정 색
        public static readonly Color crOk = Color.FromArgb(22, 163, 74);
        public static readonly Color crDanger = Color.FromArgb(220, 38, 38);
        public static readonly Color crOkSoft = Color.FromArgb(220, 252, 231);
        public static readonly Color crWarn = Color.FromArgb(180, 83, 9);
        public static readonly Color crWarnSoft = Color.FromArgb(254, 243, 199);
        public static readonly Color crDangerSoft = Color.FromArgb(254, 226, 226);
        public static readonly Color crNeutralSoft = Color.FromArgb(235, 239, 246);
        public static readonly Color crdgvNGLine = Color.FromArgb(255, 241, 194);        // NG 행
        public static readonly Color crdgvERRORLine = Color.FromArgb(255, 214, 219);     // ERROR 행
        public static readonly Color crDiffHighlight = Color.FromArgb(255, 211, 107);    // NC 비교에서 바뀐 값
    }
}
