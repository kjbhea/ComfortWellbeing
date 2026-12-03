using System.ComponentModel;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ComfortWellbeing.Desktop.Models;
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

    /// <summary>구매내역 피벗: 동적 열의 헤더/폭/정렬 설정</summary>
    private void PurchaseGrid_AutoGeneratingColumn(object? sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        if (sender is not DataGrid { ItemsSource: DataView view }) return;

        var column = view.Table!.Columns[e.PropertyName];
        e.Column.Header = column?.Caption ?? e.PropertyName;
        e.Column.IsReadOnly = true;

        if (e.Column is not DataGridTextColumn text) return;

        if (e.PropertyName.StartsWith(HerbMainViewModel.DateColumnPrefix, StringComparison.Ordinal))
        {
            // 날짜 열: 수량 오른쪽 정렬
            var path = ((Binding)text.Binding).Path.Path;
            text.Binding = new Binding(path) { Mode = BindingMode.OneWay, StringFormat = "N0" };
            text.ElementStyle = (Style)FindResource("RightCell");
            text.HeaderStyle = (Style)FindResource("RightHeader");
            text.Width = 110;
        }
        else if (e.PropertyName == nameof(PurchaseQty.HerbCd))
        {
            text.ElementStyle = (Style)FindResource("CenterCell");
            text.Width = 100;
        }
        else
        {
            text.Width = 220;
        }
    }
}
