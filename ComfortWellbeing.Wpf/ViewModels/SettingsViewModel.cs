using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using ComfortWellbeing.Desktop.Services;

namespace ComfortWellbeing.Desktop.ViewModels;

/// <summary>썸네일 미리보기용 색 묶음</summary>
public sealed record ThumbPalette(Brush Background, Brush Card, Brush Text, Brush Subtle)
{
    public static readonly ThumbPalette Light = new(Hex("#F3F3F3"), Hex("#FFFFFF"), Hex("#1B1B1B"), Hex("#D0D0D0"));
    public static readonly ThumbPalette Dark = new(Hex("#202020"), Hex("#2D2D2D"), Hex("#F2F2F2"), Hex("#4A4A4A"));

    private static Brush Hex(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }
}

/// <summary>밝기 모드 선택지. 시스템 모드는 왼쪽 라이트/오른쪽 다크로 반반 표시.</summary>
public sealed record ModeOption(AppThemeMode Mode, string Name, ThumbPalette Left, ThumbPalette Right);

/// <summary>강조색 선택지</summary>
public sealed record AccentItem(AppAccent Accent, string Name, Brush Brush);

/// <summary>환경설정: 테마 미리보기/선택</summary>
public partial class SettingsViewModel : ObservableObject
{
    public SettingsViewModel()
    {
        _selectedMode = ThemeService.CurrentMode;
        _selectedAccent = ThemeService.CurrentAccent;

        Accents = ThemeService.Accents
            .Select(a => new AccentItem(a.Accent, a.Name, Solid(ThemeService.ColorOf(a.Accent))))
            .ToList();
    }

    public IReadOnlyList<ModeOption> Modes { get; } = new[]
    {
        new ModeOption(AppThemeMode.Light, "라이트", ThumbPalette.Light, ThumbPalette.Light),
        new ModeOption(AppThemeMode.Dark, "다크", ThumbPalette.Dark, ThumbPalette.Dark),
        new ModeOption(AppThemeMode.System, "시스템 설정", ThumbPalette.Light, ThumbPalette.Dark),
    };

    public IReadOnlyList<AccentItem> Accents { get; }

    [ObservableProperty]
    private AppThemeMode _selectedMode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccentBrush))]
    private AppAccent _selectedAccent;

    /// <summary>썸네일에 쓰이는 현재 선택 강조색</summary>
    public Brush AccentBrush => Accents.First(a => a.Accent == SelectedAccent).Brush;

    private static Brush Solid(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
