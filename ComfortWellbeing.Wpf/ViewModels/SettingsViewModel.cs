using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ComfortWellbeing.Desktop.Services;

namespace ComfortWellbeing.Desktop.ViewModels;

/// <summary>썸네일 미리보기용 색 묶음</summary>
public sealed record ThumbPalette(Brush Background, Brush Card, Brush Text, Brush Subtle)
{
    // 메인화면 시안 색 (DesignBrushes 와 같은 계열)
    public static readonly ThumbPalette Light = new(Hex("#EEF3FB"), Hex("#FFFFFF"), Hex("#1B2A41"), Hex("#D4DEF0"));
    public static readonly ThumbPalette Dark = new(Hex("#14181F"), Hex("#1E232C"), Hex("#F2F2F2"), Hex("#3A4252"));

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

    /// <summary>기본 테마(시안: 라이트 + 블루)로 선택을 되돌린다. 적용 버튼을 눌러야 반영된다.</summary>
    [RelayCommand]
    private void ResetToDefault()
    {
        SelectedMode = ThemeService.DefaultMode;
        SelectedAccent = ThemeService.DefaultAccent;
    }

    /// <summary>썸네일에 쓰이는 현재 선택 강조색</summary>
    public Brush AccentBrush => Accents.First(a => a.Accent == SelectedAccent).Brush;

    private static Brush Solid(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
