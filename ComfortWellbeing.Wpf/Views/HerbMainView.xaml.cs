using System.ComponentModel;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using ComfortWellbeing.Desktop.Models;
using ComfortWellbeing.Desktop.ViewModels;
using Wpf.Ui.Controls;
using MenuItem = Wpf.Ui.Controls.MenuItem;

namespace ComfortWellbeing.Desktop.Views;

public partial class HerbMainView : UserControl
{
    private readonly HerbMainViewModel _vm = new();

    public HerbMainView()
    {
        InitializeComponent();
        DataContext = _vm;

        _vm.FocusPatientRequested += () => PtNoBox.Focus();

        // 처방코드가 있는 그리드: 우클릭 → 코드조회
        foreach (var grid in new System.Windows.Controls.DataGrid[] { SetCodeGrid, OrderGrid, ReceiptOrderGrid, PurchaseGrid })
        {
            AttachCodeLookupMenu(grid);
        }
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        if (DesignerProperties.GetIsInDesignMode(this)) return;

        PtNoBox.Focus();
        await _vm.InitializeAsync();
    }

    /// <summary>약속처방 재고를 다시 불러온다 (입고관리 후)</summary>
    public Task RefreshStockAsync() => _vm.LoadSetCodesCommand.ExecuteAsync(null);

    /// <summary>그리드에 "코드조회" 컨텍스트 메뉴를 붙인다. 처방코드가 있는 행 위에서만 열린다.</summary>
    private void AttachCodeLookupMenu(System.Windows.Controls.DataGrid grid)
    {
        var item = new MenuItem { Header = "코드조회", Icon = new SymbolIcon(SymbolRegular.Search24) };
        System.Windows.Automation.AutomationProperties.SetAutomationId(item, "CodeLookupMenu");
        item.Click += (_, _) =>
        {
            if (item.Tag is string herbCd) OpenCodeLookup(herbCd);
        };
        var menu = new ContextMenu { Items = { item }, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        // 그리드에도 붙여 두어야 빈 셀 위에서도 ContextMenuOpening 이 발생한다
        grid.ContextMenu = menu;

        grid.ContextMenuOpening += (_, e) =>
        {
            // WPF-UI 셀 텍스트에는 자체 복사/잘라내기/붙여넣기 메뉴가 있어 그대로 두면 그 메뉴가 열린다.
            // 기본 동작은 막고, 처방코드가 있는 행 위에서만 "코드조회" 메뉴를 직접 연다.
            e.Handled = true;

            var row = FindAncestor<DataGridRow>(e.OriginalSource as DependencyObject);
            var herbCd = row is null ? null : HerbCdOf(row.Item);
            if (string.IsNullOrEmpty(herbCd)) return; // 헤더/빈 영역

            grid.SelectedItem = row!.Item;
            item.Tag = herbCd;
            menu.PlacementTarget = row;
            menu.IsOpen = true;
        };
    }

    /// <summary>주소출력: 기존 RptAddr 와 같은 모양의 문서를 미리보기로 띄운다.</summary>
    private void PrintAddress_Click(object sender, RoutedEventArgs e)
    {
        if (!_vm.HasPatient) return;

        var document = Services.AddressLabelDocument.Create(_vm.Patient);
        var window = new PrintPreviewWindow(document, "주소출력") { Owner = Window.GetWindow(this) };
        window.ShowDialog();
    }

    private static string? HerbCdOf(object? item) => item switch
    {
        SetCode s => s.HerbCd,
        OrderItem o => o.HerbCd,
        DataRowView r when r.Row.Table.Columns.Contains(nameof(PurchaseQty.HerbCd)) => r[nameof(PurchaseQty.HerbCd)] as string,
        _ => null,
    };

    private void OpenCodeLookup(string herbCd)
    {
        var window = new HerbCodeWindow(herbCd) { Owner = Window.GetWindow(this) };
        window.ShowDialog();
    }

    private static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d is not null and not T)
        {
            d = d is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(d)
                : LogicalTreeHelper.GetParent(d);
        }
        return d as T;
    }

    /// <summary>구매내역 피벗: 동적 열의 헤더/폭/정렬 설정</summary>
    private void PurchaseGrid_AutoGeneratingColumn(object? sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        if (sender is not System.Windows.Controls.DataGrid { ItemsSource: DataView view }) return;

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
