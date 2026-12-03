using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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

        // WPF-UI TextBox 내부 ScrollViewer 는 스크롤바가 없는 템플릿을 써서 세로 스크롤바가 보이지 않는다
        // → 성분 입력란의 내부 ScrollViewer 에 WPF-UI 기본 ScrollViewer 스타일을 적용하고 세로 스크롤바를 켠다
        IngredientBox.Loaded += (_, _) =>
        {
            if (FindDescendant<ScrollViewer>(IngredientBox) is { } sv)
            {
                sv.SetResourceReference(StyleProperty, typeof(ScrollViewer));
                sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
                sv.Padding = new Thickness(0); // 다른 입력란과 글자 시작 위치를 맞춤
            }
        };
    }

    private static T? FindDescendant<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T found) return found;
            if (FindDescendant<T>(child) is { } deeper) return deeper;
        }
        return null;
    }

    /// <summary>코드조회 화면: 영양제 목록과 편집 버튼 없이 해당 코드의 내용만 읽기 전용으로 보여준다.</summary>
    public HerbCodeWindow(string herbCd) : this()
    {
        _lookupHerbCd = herbCd;
        Title = "코드조회";
        TitleBarControl.Title = "코드조회";
        HeaderText.Text = $"영양제 코드조회 · {herbCd}";
        EditButtons.Visibility = Visibility.Collapsed;
        ListCard.Visibility = Visibility.Collapsed;
        ListColumn.Width = new GridLength(0);
        GapColumn.Width = new GridLength(0);
        Width = 760;
        MinWidth = 600;
    }

    private readonly string? _lookupHerbCd;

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
}
