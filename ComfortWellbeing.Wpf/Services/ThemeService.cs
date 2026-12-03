using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Services;

public enum AppThemeMode
{
    /// <summary>Windows 설정을 따름</summary>
    System,
    Light,
    Dark,
}

/// <summary>
/// 테마 적용 및 저장.
/// 설정은 %LocalAppData%\ComfortWellbeing\settings.json 에 사용자별로 저장한다.
/// </summary>
public static class ThemeService
{
    private const WindowBackdropType Backdrop = WindowBackdropType.Mica;

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ComfortWellbeing", "settings.json");

    private sealed record UserSettings(AppThemeMode Theme);

    public static AppThemeMode Current { get; private set; } = AppThemeMode.System;

    /// <summary>저장된 테마를 불러온다. 없거나 읽을 수 없으면 System.</summary>
    public static AppThemeMode Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var s = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(SettingsPath));
                if (s is not null && Enum.IsDefined(s.Theme)) return s.Theme;
            }
        }
        catch
        {
            // 설정 파일이 깨졌으면 기본값 사용
        }
        return AppThemeMode.System;
    }

    public static void Save(AppThemeMode mode)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new UserSettings(mode)));
    }

    /// <summary>테마를 앱 전체(열려 있는 모든 창)에 적용</summary>
    public static void Apply(AppThemeMode mode)
    {
        Current = mode;

        var theme = mode switch
        {
            AppThemeMode.Light => ApplicationTheme.Light,
            AppThemeMode.Dark => ApplicationTheme.Dark,
            _ => IsSystemDark() ? ApplicationTheme.Dark : ApplicationTheme.Light,
        };
        ApplicationThemeManager.Apply(theme, Backdrop, true);

        // '시스템 설정'일 때만 Windows 테마 변경을 따라감
        foreach (var window in Application.Current.Windows.OfType<Window>())
        {
            Watch(window);
        }
    }

    /// <summary>창이 새로 열릴 때 호출: 시스템 모드면 Windows 테마 변경 감시</summary>
    public static void Watch(Window window)
    {
        SystemThemeWatcher.UnWatch(window);
        if (Current == AppThemeMode.System)
        {
            SystemThemeWatcher.Watch(window, Backdrop, true);
        }
    }

    private static bool IsSystemDark()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
    }
}
