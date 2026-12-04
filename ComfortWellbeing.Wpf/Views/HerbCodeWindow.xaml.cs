using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using ComfortWellbeing.Desktop.Models;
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

        CodeGrid.PreviewMouseLeftButtonDown += CodeGrid_PreviewMouseLeftButtonDown;
        CodeGrid.PreviewMouseMove += CodeGrid_PreviewMouseMove;
        CodeGrid.DragOver += CodeGrid_DragOver;
        CodeGrid.DragLeave += (_, _) => HideDropLine();
        CodeGrid.Drop += CodeGrid_Drop;
    }

    /// <summary>코드조회 화면: 영양제 목록과 편집 버튼 없이 해당 코드의 내용만 읽기 전용으로 보여준다.</summary>
    public HerbCodeWindow(string herbCd) : this()
    {
        _lookupHerbCd = herbCd;
        Title = "코드조회";
        TitleBarControl.Title = $"코드조회 · {herbCd}";
        EditButtons.Visibility = Visibility.Collapsed;
        ListCard.Visibility = Visibility.Collapsed;
        ListColumn.Width = new GridLength(0);
        GapColumn.Width = new GridLength(0);
        Width = 760;
        MinWidth = 600;
    }

    private readonly string? _lookupHerbCd;

    /// <summary>저장/삭제/순서 변경이 있었는지 (닫은 뒤 메인화면 약속처방 새로고침)</summary>
    public bool Changed => _vm.Changed;

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        if (_lookupHerbCd is not null)
        {
            await _vm.LoadLookupAsync(_lookupHerbCd);
            return;
        }
        await _vm.SearchCommand.ExecuteAsync(null);
    }

    // ---------------------------------------------------------------- 목록 행 드래그 → 정렬순서 변경

    private const string DragFormat = "ComfortWellbeing.SetCode";
    private Point _dragStart;
    private SetCode? _dragCode;
    private DropLineAdorner? _dropLine;

    private void CodeGrid_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragCode = RowFrom(e.OriginalSource)?.Item as SetCode;
        _dragStart = e.GetPosition(CodeGrid);
    }

    private void CodeGrid_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragCode is null || e.LeftButton != MouseButtonState.Pressed) return;

        var pos = e.GetPosition(CodeGrid);
        if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        var code = _dragCode;
        _dragCode = null;
        try
        {
            DragDrop.DoDragDrop(CodeGrid, new DataObject(DragFormat, code), DragDropEffects.Move);
        }
        finally
        {
            HideDropLine();
        }
    }

    private void CodeGrid_DragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (e.Data.GetData(DragFormat) is not SetCode)
        {
            e.Effects = DragDropEffects.None;
            return;
        }

        e.Effects = DragDropEffects.Move;
        AutoScroll(e.GetPosition(CodeGrid).Y);
        ShowDropLine(DropIndex(e));
    }

    private async void CodeGrid_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        HideDropLine();
        if (e.Data.GetData(DragFormat) is not SetCode code) return;

        // 놓은 자리(그 행 앞 0..Count) → 옮긴 뒤의 위치
        var to = DropIndex(e);
        var from = _vm.Codes.IndexOf(code);
        if (from < 0) return;
        if (to > from) to--;
        if (to == from) return;

        await _vm.MoveCodeAsync(code, to);
        CodeGrid.ScrollIntoView(code);
    }

    /// <summary>놓을 자리: 행의 위쪽 절반이면 그 행 앞, 아래쪽 절반이면 그 행 뒤 (0..Count)</summary>
    private int DropIndex(DragEventArgs e)
    {
        if (RowFrom(e.OriginalSource) is { Item: SetCode code } row)
        {
            var index = _vm.Codes.IndexOf(code);
            return e.GetPosition(row).Y > row.ActualHeight / 2 ? index + 1 : index;
        }

        // 머리글 위면 맨 앞, 마지막 행 아래 빈 곳이면 맨 뒤
        return FindAncestor<DataGridColumnHeadersPresenter>(e.OriginalSource as DependencyObject) is not null ? 0 : _vm.Codes.Count;
    }

    private DataGridRow? RowFrom(object source)
        => source is DependencyObject d ? ItemsControl.ContainerFromElement(CodeGrid, d) as DataGridRow : null;

    private static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d is not null and not T) d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        return d as T;
    }

    /// <summary>목록 위/아래 끝 가까이 끌면 스크롤</summary>
    private void AutoScroll(double y)
    {
        if (FindDescendant<ScrollViewer>(CodeGrid) is not { } sv) return;
        const double edge = 28;
        if (y < edge + 32) sv.LineUp();               // 머리글 높이만큼 여유
        else if (y > CodeGrid.ActualHeight - edge) sv.LineDown();
    }

    private static T? FindDescendant<T>(DependencyObject d) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var child = VisualTreeHelper.GetChild(d, i);
            if (child is T t) return t;
            if (FindDescendant<T>(child) is { } found) return found;
        }
        return null;
    }

    private void ShowDropLine(int index)
    {
        // 놓을 자리의 y: index 행의 위쪽, 맨 뒤면 마지막 행의 아래쪽
        var count = _vm.Codes.Count;
        if (count == 0) return;
        var rowIndex = Math.Min(index, count - 1);
        if (CodeGrid.ItemContainerGenerator.ContainerFromIndex(rowIndex) is not DataGridRow row || !row.IsVisible)
        {
            HideDropLine();
            return;
        }
        var y = row.TranslatePoint(new Point(0, index >= count ? row.ActualHeight : 0), CodeGrid).Y;

        if (_dropLine is null)
        {
            var layer = AdornerLayer.GetAdornerLayer(CodeGrid);
            if (layer is null) return;
            _dropLine = new DropLineAdorner(CodeGrid);
            layer.Add(_dropLine);
        }
        _dropLine.Y = y;
    }

    private void HideDropLine()
    {
        if (_dropLine is null) return;
        AdornerLayer.GetAdornerLayer(CodeGrid)?.Remove(_dropLine);
        _dropLine = null;
    }

    /// <summary>끌어 놓을 자리를 보여주는 가로 줄</summary>
    private sealed class DropLineAdorner : Adorner
    {
        private double _y;

        public DropLineAdorner(UIElement element) : base(element) => IsHitTestVisible = false;

        public double Y
        {
            get => _y;
            set { if (Math.Abs(_y - value) > 0.1) { _y = value; InvalidateVisual(); } }
        }

        protected override void OnRender(DrawingContext dc)
        {
            var brush = (Application.Current.TryFindResource("SystemAccentColorPrimaryBrush") as Brush) ?? Brushes.DodgerBlue;
            var pen = new Pen(brush, 2.5);
            var width = AdornedElement.RenderSize.Width;
            dc.DrawLine(pen, new Point(6, _y), new Point(width - 6, _y));
            dc.DrawEllipse(brush, null, new Point(6, _y), 4, 4);
            dc.DrawEllipse(brush, null, new Point(width - 6, _y), 4, 4);
        }
    }
}
