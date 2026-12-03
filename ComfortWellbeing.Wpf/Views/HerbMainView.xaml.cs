using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using ComfortWellbeing.Desktop.ViewModels;

namespace ComfortWellbeing.Desktop.Views;

public partial class HerbMainView : UserControl
{
    private readonly HerbMainViewModel _vm = new();

    public HerbMainView()
    {
        InitializeComponent();
        DataContext = _vm;

        _vm.FocusPatientRequested += () => PtNoBox.Focus();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        if (DesignerProperties.GetIsInDesignMode(this)) return;

        PtNoBox.Focus();
        await _vm.LoadSetCodesCommand.ExecuteAsync(null);
    }
}
