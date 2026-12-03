using System.Windows;
using ComfortWellbeing.Desktop.Services;
using ComfortWellbeing.Desktop.ViewModels;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Views;

/// <summary>환경설정: 테마(밝기 모드 + 테마 색상) 미리보기/적용</summary>
public partial class SettingsWindow : FluentWindow
{
    private readonly SettingsViewModel _vm = new();

    public SettingsWindow()
    {
        InitializeComponent();
        DataContext = _vm;
    }

    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        ThemeService.Apply(_vm.SelectedMode, _vm.SelectedAccent);

        try
        {
            ThemeService.Save(_vm.SelectedMode, _vm.SelectedAccent);
        }
        catch (Exception ex)
        {
            await Dialog.ErrorAsync($"테마는 적용했지만 설정을 저장하지 못했습니다.\n{ex.Message}");
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
