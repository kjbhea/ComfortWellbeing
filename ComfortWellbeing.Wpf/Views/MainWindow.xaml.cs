using System.Windows;
using ComfortWellbeing.Desktop.Services;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Views;

public partial class MainWindow : FluentWindow
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => ThemeService.Watch(this);
    }

    private void OpenHerbCode_Click(object sender, RoutedEventArgs e)
    {
        var window = new HerbCodeWindow { Owner = this };
        window.ShowDialog();
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        var window = new SettingsWindow { Owner = this };
        window.ShowDialog();
    }
}
