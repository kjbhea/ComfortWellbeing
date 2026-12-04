using System.Windows;
using System.Windows.Media;
using Wpf.Ui.Appearance;

namespace ComfortWellbeing.Desktop.Services;

/// <summary>
/// 메인화면 시안(파란 상단 바, 카드 패널, 재고 배지, 검색어 강조)에 쓰는 색.
/// 밝기 모드와 강조색이 바뀔 때마다 앱 리소스를 바꿔 끼우고, 화면은 DynamicResource 로 참조한다.
/// </summary>
public static class DesignBrushes
{
    private sealed record Palette(
        string Background, string Panel, string PanelBorder, string Field, string GridHeader,
        string OkBg, string OkFg, string LowBg, string LowFg, string OutBg, string OutFg,
        string Highlight, string HighlightText, double HeaderDark, double HeaderLight);

    private static readonly Palette Light = new(
        Background: "#EEF3FB", Panel: "#FFFFFF", PanelBorder: "#DFE7F3", Field: "#F7FAFE", GridHeader: "#E9F0FB",
        OkBg: "#DCF5E3", OkFg: "#1C7A3B", LowBg: "#FFF1D6", LowFg: "#A86500", OutBg: "#FDE0E0", OutFg: "#C62828",
        Highlight: "#FFF09A", HighlightText: "#1B2A41", HeaderDark: 0.45, HeaderLight: 0.0);

    private static readonly Palette Dark = new(
        Background: "#14181F", Panel: "#1E232C", PanelBorder: "#2C3340", Field: "#242A34", GridHeader: "#273040",
        OkBg: "#1F3D2A", OkFg: "#7EE2A0", LowBg: "#47361A", LowFg: "#FFC266", OutBg: "#4A2326", OutFg: "#FF8A80",
        Highlight: "#7A6500", HighlightText: "#FFFFFF", HeaderDark: 0.65, HeaderLight: 0.35);

    public static void Apply(ApplicationTheme theme, Color accent)
    {
        var p = theme == ApplicationTheme.Dark ? Dark : Light;
        var r = Application.Current.Resources;

        r["AppBackgroundBrush"] = Solid(p.Background);
        r["PanelBrush"] = Solid(p.Panel);
        r["PanelBorderBrush"] = Solid(p.PanelBorder);
        r["FieldBrush"] = Solid(p.Field);
        r["GridHeaderBrush"] = Solid(p.GridHeader);
        r["BadgeOkBrush"] = Solid(p.OkBg);
        r["BadgeOkTextBrush"] = Solid(p.OkFg);
        r["BadgeLowBrush"] = Solid(p.LowBg);
        r["BadgeLowTextBrush"] = Solid(p.LowFg);
        r["BadgeOutBrush"] = Solid(p.OutBg);
        r["BadgeOutTextBrush"] = Solid(p.OutFg);
        r["HighlightBrush"] = Solid(p.Highlight);
        r["HighlightTextBrush"] = Solid(p.HighlightText);

        // 강조색이 들어간 색: 상단 바(진한 강조색 → 강조색), 버튼/선택 표시
        var header = new LinearGradientBrush(Darken(accent, p.HeaderDark), Darken(accent, p.HeaderLight), 0);
        header.Freeze();
        r["HeaderBarBrush"] = header;
        r["AccentBrush"] = Solid(accent);
        r["AccentSoftBrush"] = Solid(Color.FromArgb(theme == ApplicationTheme.Dark ? (byte)0x40 : (byte)0x1F, accent.R, accent.G, accent.B));
        // 다크 모드에서는 강조색 글자가 너무 어두우므로 밝게
        r["AccentTextBrush"] = Solid(theme == ApplicationTheme.Dark ? Lighten(accent, 0.45) : accent);
    }

    private static Color Darken(Color c, double amount)
        => Color.FromRgb((byte)(c.R * (1 - amount)), (byte)(c.G * (1 - amount)), (byte)(c.B * (1 - amount)));

    private static Color Lighten(Color c, double amount)
        => Color.FromRgb((byte)(c.R + (255 - c.R) * amount), (byte)(c.G + (255 - c.G) * amount), (byte)(c.B + (255 - c.B) * amount));

    private static SolidColorBrush Solid(string hex) => Solid((Color)ColorConverter.ConvertFromString(hex));

    private static SolidColorBrush Solid(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
