using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ComfortWellbeing.Desktop.ViewModels;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Views;

/// <summary>감액율관리 (pam.wb_bbasminusrate)</summary>
public partial class MinusRateWindow : FluentWindow
{
    private readonly MinusRateViewModel _vm = new();
    private bool _closeConfirmed;

    public MinusRateWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        Loaded += OnLoaded;
        Closing += OnClosing;

        // 추가한 행의 명칭 셀을 바로 편집
        _vm.RowAdded += row => Dispatcher.BeginInvoke(() =>
        {
            RateGrid.ScrollIntoView(row);
            RateGrid.CurrentCell = new DataGridCellInfo(row, RateGrid.Columns[0]);
            RateGrid.Focus();
            RateGrid.BeginEdit();
        }, System.Windows.Threading.DispatcherPriority.Input);

        RateGrid.PreviewKeyDown += RateGrid_PreviewKeyDown;

        // 버튼을 누를 때 편집 중인 셀 값을 먼저 반영 (편집 중에는 행을 지울 수 없다)
        foreach (var button in new[] { BtnAdd, BtnDelete, BtnSave })
        {
            button.PreviewMouseDown += (_, _) => CommitGridEdit();
            button.PreviewKeyDown += (_, _) => CommitGridEdit();
        }
    }

    /// <summary>
    /// Tab / Shift+Tab: 명칭 → 감액율 → 표시순서 → 사용 → 다음 행 명칭 순서로 이동하고 글자 칸은 바로 편집.
    /// (기본 동작은 편집 중 Tab 이 감액율·표시순서를 건너뛰어 사용 칸으로 간다)
    /// </summary>
    private void RateGrid_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Tab) return;

        var item = RateGrid.CurrentCell.Item;
        var column = RateGrid.CurrentCell.Column;
        if (item is null || column is null || item == CollectionView.NewItemPlaceholder) return;

        var back = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0;
        var col = column.DisplayIndex + (back ? -1 : 1);
        var row = RateGrid.Items.IndexOf(item);
        if (col >= RateGrid.Columns.Count) { col = 0; row++; }
        if (col < 0) { col = RateGrid.Columns.Count - 1; row--; }
        if (row < 0 || row >= RateGrid.Items.Count) return; // 처음/끝이면 기본 동작(그리드 밖으로)

        e.Handled = true;
        CommitGridEdit();

        var next = RateGrid.Items[row];
        var nextColumn = RateGrid.Columns.First(c => c.DisplayIndex == col);
        RateGrid.SelectedItem = next;
        RateGrid.ScrollIntoView(next, nextColumn);
        RateGrid.CurrentCell = new DataGridCellInfo(next, nextColumn);
        RateGrid.UpdateLayout();
        if (nextColumn.GetCellContent(next)?.Parent is DataGridCell cell) cell.Focus();
        if (nextColumn is DataGridTextColumn) RateGrid.BeginEdit();
    }

    /// <summary>감액율이 저장되어 메인화면 콤보박스를 다시 불러와야 하는지</summary>
    public bool Changed => _vm.Changed;

    private void CommitGridEdit()
    {
        RateGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        RateGrid.CommitEdit(DataGridEditingUnit.Row, true);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await _vm.InitializeAsync();
    }

    /// <summary>저장하지 않은 변경이 있으면 닫기 전에 확인</summary>
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_closeConfirmed) return;
        CommitGridEdit();
        if (!_vm.IsDirty) return;

        e.Cancel = true;
        if (await _vm.ConfirmDiscardAsync())
        {
            _closeConfirmed = true;
            // 확인 창이 닫히는 도중이라 바로 Close() 하면 예외가 난다 → 확인 창이 다 닫힌 뒤에 닫는다
            _ = Dispatcher.BeginInvoke(Close);
        }
    }
}
