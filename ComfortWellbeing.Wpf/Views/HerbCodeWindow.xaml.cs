using System.Windows;
using ComfortWellbeing.Desktop.ViewModels;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Views;

public partial class HerbCodeWindow : FluentWindow
{
    private readonly HerbCodeViewModel _vm = new();

    public HerbCodeWindow()
    {
        InitializeComponent();
        DataContext = _vm;

        _vm.FocusCodeRequested += () => HerbCdBox.Focus();
        Loaded += OnLoaded;
        Loaded += (_, _) => Services.ThemeService.Watch(this);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await _vm.SearchCommand.ExecuteAsync(null);
    }
}
