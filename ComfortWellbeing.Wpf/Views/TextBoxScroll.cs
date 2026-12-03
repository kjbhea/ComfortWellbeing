using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ComfortWellbeing.Desktop.Views;

/// <summary>
/// WPF-UI TextBox 의 세로 스크롤바 표시.
/// WPF-UI TextBox 내부 ScrollViewer 는 스크롤바가 없는 템플릿을 쓰고
/// ScrollViewer.VerticalScrollBarVisibility 도 전달하지 않아 스크롤바가 보이지 않는다.
/// 이 첨부 속성을 지정하면 내부 ScrollViewer 에 WPF-UI 기본 ScrollViewer 스타일을 입히고 세로 스크롤바를 켠다.
/// 사용: &lt;ui:TextBox views:TextBoxScroll.VerticalScrollBar="Visible" ... /&gt;
/// </summary>
public static class TextBoxScroll
{
    public static readonly DependencyProperty VerticalScrollBarProperty =
        DependencyProperty.RegisterAttached(
            "VerticalScrollBar", typeof(ScrollBarVisibility?), typeof(TextBoxScroll),
            new PropertyMetadata(null, OnVerticalScrollBarChanged));

    public static ScrollBarVisibility? GetVerticalScrollBar(DependencyObject d) => (ScrollBarVisibility?)d.GetValue(VerticalScrollBarProperty);
    public static void SetVerticalScrollBar(DependencyObject d, ScrollBarVisibility? value) => d.SetValue(VerticalScrollBarProperty, value);

    private static void OnVerticalScrollBarChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox box) return;

        box.Loaded -= OnLoaded;
        box.Loaded += OnLoaded;
        if (box.IsLoaded) Apply(box);
    }

    private static void OnLoaded(object sender, RoutedEventArgs e) => Apply((TextBox)sender);

    private static void Apply(TextBox box)
    {
        if (GetVerticalScrollBar(box) is not { } visibility) return;
        if (FindDescendant<ScrollViewer>(box) is not { } sv) return;

        sv.SetResourceReference(FrameworkElement.StyleProperty, typeof(ScrollViewer));
        sv.VerticalScrollBarVisibility = visibility;
        sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        sv.Padding = new Thickness(0); // 다른 입력란과 글자 시작 위치를 맞춤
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
}
