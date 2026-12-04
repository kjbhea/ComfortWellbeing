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
        _vm.PickPatient = (keyword, results) =>
        {
            var window = new PatientSearchWindow(keyword, results) { Owner = Window.GetWindow(this) };
            return window.ShowDialog() == true ? window.Selected : null;
        };
        _vm.Orders.CollectionChanged += KeepOrderGridFocus;
        // 편집 중이 아닌 상태의 Delete(행 삭제) 표시: 삭제 후 포커스를 되돌린다
        OrderGrid.PreviewKeyDown += (_, e) =>
            _deletingOrderByKey = e.Key == System.Windows.Input.Key.Delete && !IsEditingCell(OrderGrid);

        // 처방코드가 있는 그리드: 우클릭 → 코드조회
        foreach (var grid in new System.Windows.Controls.DataGrid[] { SetCodeGrid, OrderGrid, ReceiptOrderGrid, PurchaseGrid })
        {
            AttachCodeLookupMenu(grid);
        }
        SetCodeSearchBox.PreviewKeyDown += SetCodeSearchBox_PreviewKeyDown;
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        if (DesignerProperties.GetIsInDesignMode(this)) return;

        PtNoBox.Focus();
        await _vm.InitializeAsync();
    }

    /// <summary>
    /// 약속처방 검색창 키: ↓ 검색 결과 목록으로 이동, Enter 선택한(첫 번째) 결과를 처방내역에 추가,
    /// ESC 검색어 지우기 (검색어가 없으면 기존대로 화면 전체 초기화)
    /// </summary>
    private void SetCodeSearchBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        switch (e.Key)
        {
            case System.Windows.Input.Key.Down:
                if (SetCodeGrid.Items.Count == 0) return;
                e.Handled = true;
                var item = SetCodeGrid.SelectedItem ?? SetCodeGrid.Items[0];
                SetCodeGrid.SelectedItem = item;
                SetCodeGrid.ScrollIntoView(item);
                SetCodeGrid.UpdateLayout();
                SetCodeGrid.CurrentCell = new DataGridCellInfo(item, SetCodeGrid.Columns[1]);
                if (SetCodeGrid.Columns[1].GetCellContent(item)?.Parent is DataGridCell cell) cell.Focus();
                else SetCodeGrid.Focus();
                break;

            case System.Windows.Input.Key.Enter:
                e.Handled = true;
                if (_vm.AddSetCodeCommand.CanExecute(null)) _vm.AddSetCodeCommand.Execute(null);
                break;

            case System.Windows.Input.Key.Escape:
                if (string.IsNullOrEmpty(_vm.SetCodeFilter)) return;
                e.Handled = true;
                _vm.SetCodeFilter = string.Empty;
                break;
        }
    }

    /// <summary>
    /// 처방내역에서 행을 Delete 로 지우면 포커스를 가진 행이 사라져 키보드 포커스가 화면 밖으로 빠지고,
    /// 이후 ESC(전체 초기화) 등 화면 단축키가 동작하지 않는다.
    /// 지운 자리의 다음 행(없으면 그리드)으로 포커스를 되돌린다.
    /// </summary>
    private bool _deletingOrderByKey;

    /// <summary>셀 편집 중(수량 입력란)이면 Delete 는 글자 삭제다</summary>
    private static bool IsEditingCell(System.Windows.Controls.DataGrid grid)
        => grid.IsKeyboardFocusWithin
           && System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase;

    private void KeepOrderGridFocus(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != System.Collections.Specialized.NotifyCollectionChangedAction.Remove) return;
        if (!_deletingOrderByKey && !OrderGrid.IsKeyboardFocusWithin) return;
        _deletingOrderByKey = false;

        var index = e.OldStartingIndex;
        Dispatcher.BeginInvoke(() =>
        {
            if (OrderGrid.Items.Count == 0)
            {
                OrderGrid.Focus();
                return;
            }

            index = Math.Clamp(index, 0, OrderGrid.Items.Count - 1);
            var item = OrderGrid.Items[index];
            OrderGrid.SelectedItem = item;
            OrderGrid.ScrollIntoView(item);
            OrderGrid.UpdateLayout();

            var column = OrderGrid.Columns[1]; // 처방명 (읽기 전용)
            OrderGrid.CurrentCell = new DataGridCellInfo(item, column);
            if (column.GetCellContent(item)?.Parent is DataGridCell cell) cell.Focus();
            else OrderGrid.Focus();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    /// <summary>수납정보 감액율 목록을 다시 불러온다 (감액율관리 후)</summary>
    public Task RefreshMinusRatesAsync() => _vm.LoadMinusRatesAsync();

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

    /// <summary>영수증 출력 (구매 탭): 방금 수납한 영수, 없으면 가장 최근 정상 영수</summary>
    private async void PrintReceipt_Click(object sender, RoutedEventArgs e)
        => ShowReceipt(await _vm.PrepareLatestReceiptPrintAsync());

    /// <summary>영수증 출력 (수납기록 탭): 선택한 영수</summary>
    private async void PrintSelectedReceipt_Click(object sender, RoutedEventArgs e)
        => ShowReceipt(await _vm.PrepareSelectedReceiptPrintAsync());

    private void ShowReceipt(ReceiptPrint? data)
    {
        if (data is null) return;

        var document = Services.ReceiptDocument.Create(data, DateTime.Now);
        var window = new PrintPreviewWindow(document, $"영수증 - 영수번호 {data.Receipt.RcpNo}") { Owner = Window.GetWindow(this) };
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
        if (e.PropertyName == nameof(PurchaseQty.HerbCd))
        {
            // 처방코드: 약병 아이콘 + 코드
            e.Column = new DataGridTemplateColumn
            {
                Header = column?.Caption ?? e.PropertyName,
                CellTemplate = (DataTemplate)FindResource("HerbIconCode"),
                SortMemberPath = e.PropertyName,
                IsReadOnly = true,
                Width = 130,
            };
            return;
        }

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
        else
        {
            text.Width = 220;
        }
    }
}
