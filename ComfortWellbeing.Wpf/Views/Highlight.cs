using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace ComfortWellbeing.Desktop.Views;

/// <summary>
/// TextBlock 에 글자를 표시하면서 검색어와 일치하는 부분을 강조색(노란색) 배경으로 표시.
/// 사용: views:Highlight.Text="{Binding HerbNm}" views:Highlight.Keyword="{Binding DataContext.SetCodeFilter, ...}"
/// </summary>
public static class Highlight
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text", typeof(string), typeof(Highlight), new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty KeywordProperty = DependencyProperty.RegisterAttached(
        "Keyword", typeof(string), typeof(Highlight), new PropertyMetadata(string.Empty, OnChanged));

    public static string GetText(DependencyObject d) => (string)d.GetValue(TextProperty);
    public static void SetText(DependencyObject d, string value) => d.SetValue(TextProperty, value);
    public static string GetKeyword(DependencyObject d) => (string)d.GetValue(KeywordProperty);
    public static void SetKeyword(DependencyObject d, string value) => d.SetValue(KeywordProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock tb) return;

        var text = GetText(tb) ?? string.Empty;
        var keyword = (GetKeyword(tb) ?? string.Empty).Trim();

        tb.Inlines.Clear();
        if (keyword.Length == 0)
        {
            tb.Inlines.Add(new Run(text));
            return;
        }

        var start = 0;
        while (start < text.Length)
        {
            var index = text.IndexOf(keyword, start, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                tb.Inlines.Add(new Run(text[start..]));
                break;
            }
            if (index > start) tb.Inlines.Add(new Run(text[start..index]));

            var match = new Run(text.Substring(index, keyword.Length));
            match.SetResourceReference(TextElement.BackgroundProperty, "HighlightBrush");
            match.SetResourceReference(TextElement.ForegroundProperty, "HighlightTextBrush");
            tb.Inlines.Add(match);
            start = index + keyword.Length;
        }
    }
}
