using System.Windows;
using ComfortWellbeing.Desktop.Services;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Views;

/// <summary>환경설정: 테마 선택/적용</summary>
public partial class SettingsWindow : FluentWindow
{
    public SettingsWindow()
    {
        InitializeComponent();

        switch (ThemeService.Current)
        {
            case AppThemeMode.Light: RdoLight.IsChecked = true; break;
            case AppThemeMode.Dark: RdoDark.IsChecked = true; break;
            default: RdoSystem.IsChecked = true; break;
        }

        Loaded += (_, _) => ThemeService.Watch(this);
    }

    private AppThemeMode Selected =>
        RdoLight.IsChecked == true ? AppThemeMode.Light :
        RdoDark.IsChecked == true ? AppThemeMode.Dark :
        AppThemeMode.System;

    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        var mode = Selected;
        ThemeService.Apply(mode);

        try
        {
            ThemeService.Save(mode);
        }
        catch (Exception ex)
        {
            await Dialog.ErrorAsync($"테마는 적용했지만 설정을 저장하지 못했습니다.\n{ex.Message}");
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
