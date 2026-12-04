using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Services;

/// <summary>밝기 모드</summary>
public enum AppThemeMode
{
    /// <summary>Windows 설정을 따름</summary>
    System,
    Light,
    Dark,
}

/// <summary>강조색 (버튼, 선택 표시, 금액 등)</summary>
public enum AppAccent
{
    /// <summary>Windows 강조색을 따름</summary>
    System,
    Blue,
    Green,
    Teal,
    Purple,
    Pink,
    Orange,
    Red,
}

public sealed record AccentOption(AppAccent Accent, string Name, Color Color);

/// <summary>
/// 테마(밝기 모드 + 강조색) 적용 및 저장.
/// 설정은 %LocalAppData%\ComfortWellbeing\settings.json 에 사용자별로 저장한다.
/// </summary>
public static class ThemeService
{
    private const WindowBackdropType Backdrop = WindowBackdropType.Mica;

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ComfortWellbeing", "settings.json");

    // 파일에 항목이 빠져 있으면 기본값(시안: 라이트 + 블루) 사용
    private sealed record UserSettings(AppThemeMode Theme = DefaultMode, AppAccent Accent = DefaultAccent);

    /// <summary>선택 가능한 강조색 목록</summary>
    public static IReadOnlyList<AccentOption> Accents { get; } = new[]
    {
        new AccentOption(AppAccent.System, "시스템", default),
        new AccentOption(AppAccent.Blue, "블루", Color.FromRgb(0x14, 0x62, 0xD6)),
        new AccentOption(AppAccent.Green, "그린", Color.FromRgb(0x10, 0x7C, 0x10)),
        new AccentOption(AppAccent.Teal, "틸", Color.FromRgb(0x03, 0x83, 0x87)),
        new AccentOption(AppAccent.Purple, "퍼플", Color.FromRgb(0x87, 0x64, 0xB8)),
        new AccentOption(AppAccent.Pink, "핑크", Color.FromRgb(0xE3, 0x00, 0x8C)),
        new AccentOption(AppAccent.Orange, "오렌지", Color.FromRgb(0xCA, 0x50, 0x10)),
        new AccentOption(AppAccent.Red, "레드", Color.FromRgb(0xC4, 0x2B, 0x1C)),
    };

    public static AppThemeMode CurrentMode { get; private set; } = DefaultMode;
    public static AppAccent CurrentAccent { get; private set; } = DefaultAccent;

    private static bool _listening;

    /// <summary>설정값이 없을 때의 기본 테마</summary>
    public const AppThemeMode DefaultMode = AppThemeMode.Light;

    /// <summary>설정값이 없을 때의 기본 강조색</summary>
    public const AppAccent DefaultAccent = AppAccent.Blue;

    /// <summary>저장된 설정을 불러온다. 없거나 읽을 수 없으면 기본 테마(시안: 라이트 + 블루).</summary>
    public static (AppThemeMode Mode, AppAccent Accent) Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var s = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(SettingsPath));
                if (s is not null)
                {
                    return (Enum.IsDefined(s.Theme) ? s.Theme : DefaultMode,
                            Enum.IsDefined(s.Accent) ? s.Accent : DefaultAccent);
                }
            }
        }
        catch
        {
            // 설정 파일이 깨졌으면 기본값 사용
        }
        return (DefaultMode, DefaultAccent);
    }

    public static void Save(AppThemeMode mode, AppAccent accent)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new UserSettings(mode, accent)));
    }

    /// <summary>테마를 앱 전체(열려 있는 모든 창)에 적용</summary>
    public static void Apply(AppThemeMode mode, AppAccent accent)
    {
        CurrentMode = mode;
        CurrentAccent = accent;

        var theme = Resolve(mode);

        // 강조색을 먼저 바꾼 뒤 테마 사전을 불러와야 버튼 등 테마 사전이 고정 참조하는 색까지 바뀐다.
        // (강조색은 밝기 모드에 따라 명도가 다르게 계산되므로 theme 을 함께 넘긴다)
        if (accent == AppAccent.System)
        {
            ApplicationAccentColorManager.ApplySystemAccent();
        }
        ApplicationAccentColorManager.Apply(ColorOf(accent), theme, false, accent == AppAccent.System);
        ApplicationThemeManager.Apply(theme, Backdrop, false);
        DesignBrushes.Apply(theme, ColorOf(accent));

        // Windows 테마/강조색 변경 감지 → 시스템 설정을 쓰는 항목이 있으면 다시 적용
        if (!_listening)
        {
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            _listening = true;
        }
    }

    /// <summary>모드가 실제로 어떤 테마(라이트/다크)가 되는지</summary>
    public static ApplicationTheme Resolve(AppThemeMode mode) => mode switch
    {
        AppThemeMode.Light => ApplicationTheme.Light,
        AppThemeMode.Dark => ApplicationTheme.Dark,
        _ => IsSystemDark() ? ApplicationTheme.Dark : ApplicationTheme.Light,
    };

    /// <summary>강조색의 실제 색 (시스템이면 현재 Windows 강조색)</summary>
    public static Color ColorOf(AppAccent accent)
        => accent == AppAccent.System
            ? ApplicationAccentColorManager.GetColorizationColor()
            : Accents.First(a => a.Accent == accent).Color;

    private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General) return;
        if (CurrentMode != AppThemeMode.System && CurrentAccent != AppAccent.System) return;

        Application.Current?.Dispatcher.BeginInvoke(() => Apply(CurrentMode, CurrentAccent));
    }

    public static bool IsSystemDark()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
    }
}
