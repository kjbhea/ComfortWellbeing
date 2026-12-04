using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ComfortWellbeing.Desktop.Models;
using ComfortWellbeing.Desktop.ViewModels;
using Wpf.Ui.Controls;

namespace ComfortWellbeing.Desktop.Views;

/// <summary>
/// 환자 검색 팝업. 검색창 Enter = 검색, ↓ = 결과 목록, 목록 더블클릭/Enter 또는 [선택] = 선택, ESC = 닫기.
/// </summary>
public partial class PatientSearchWindow : FluentWindow
{
    private readonly PatientSearchViewModel _vm;

    public PatientSearchWindow(string keyword = "", IEnumerable<PatientOption>? results = null)
    {
        InitializeComponent();
        _vm = new PatientSearchViewModel(keyword, results);
        DataContext = _vm;

        _vm.Searched += FocusResults;
        SearchBox.PreviewKeyDown += SearchBox_PreviewKeyDown;
        ResultGrid.PreviewKeyDown += ResultGrid_PreviewKeyDown;
        ResultGrid.MouseDoubleClick += ResultGrid_MouseDoubleClick;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };

        Loaded += (_, _) =>
        {
            // 결과를 가지고 열리면 목록에서 바로 고를 수 있게, 아니면 검색창에 입력
            if (_vm.Results.Count > 0) FocusResults();
            else { SearchBox.Focus(); SearchBox.CaretIndex = SearchBox.Text.Length; }
        };
    }

    /// <summary>선택한 환자 (취소하면 null)</summary>
    public PatientOption? Selected { get; private set; }

    private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (_vm.SearchCommand.CanExecute(null)) _vm.SearchCommand.Execute(null);
        }
        else if (e.Key == Key.Down && _vm.Results.Count > 0)
        {
            e.Handled = true;
            FocusResults();
        }
    }

    private void ResultGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true; // DataGrid 기본 Enter(다음 행 이동) 대신 선택
        Choose();
    }

    private void ResultGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // 머리글이 아닌 행을 더블클릭했을 때만
        if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(ResultGrid, d) is DataGridRow) Choose();
    }

    private void FocusResults()
    {
        if (_vm.Results.Count == 0) return;
        Dispatcher.BeginInvoke(() =>
        {
            var item = _vm.SelectedResult ??= _vm.Results[0];
            ResultGrid.ScrollIntoView(item);
            ResultGrid.UpdateLayout();

            // 선택 행의 첫 셀에 키보드 포커스를 둬야 ↑↓ 이동 / Enter 선택이 목록에서 동작한다
            var column = ResultGrid.Columns[0];
            ResultGrid.CurrentCell = new DataGridCellInfo(item, column);
            if (column.GetCellContent(item)?.Parent is DataGridCell cell) cell.Focus();
            else ResultGrid.Focus();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void Choose()
    {
        if (_vm.SelectedResult is null) return;
        Selected = _vm.SelectedResult;
        DialogResult = true;
    }

    private void Select_Click(object sender, RoutedEventArgs e) => Choose();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
