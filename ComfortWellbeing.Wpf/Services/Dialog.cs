using System.Windows;
using Wpf.Ui.Controls;
using UiMessageBox = Wpf.Ui.Controls.MessageBox;
using UiMessageBoxResult = Wpf.Ui.Controls.MessageBoxResult;

namespace ComfortWellbeing.Desktop.Services;

/// <summary>WPF-UI 스타일 메시지 박스 헬퍼</summary>
public static class Dialog
{
    public static Task InfoAsync(string message, string title = "알림") => ShowAsync(title, message, null);

    public static Task ErrorAsync(string message, string title = "오류") => ShowAsync(title, message, null);

    public static async Task<bool> ConfirmAsync(string message, string title = "확인")
        => await ShowAsync(title, message, "예") == UiMessageBoxResult.Primary;

    private static Task<UiMessageBoxResult> ShowAsync(string title, string message, string? primaryText)
    {
        var box = new UiMessageBox
        {
            Title = title,
            Content = message,
            CloseButtonText = primaryText is null ? "확인" : "아니오",
            PrimaryButtonText = primaryText ?? string.Empty,
            IsPrimaryButtonEnabled = primaryText is not null,
            PrimaryButtonAppearance = ControlAppearance.Primary,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };

        var owner = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                    ?? Application.Current.MainWindow;
        if (owner is not null && owner != box && owner.IsLoaded)
        {
            box.Owner = owner;
        }

        return box.ShowDialogAsync();
    }
}
