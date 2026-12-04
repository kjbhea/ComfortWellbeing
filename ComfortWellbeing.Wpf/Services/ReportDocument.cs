using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ComfortWellbeing.Desktop.Services;

/// <summary>
/// ReportTable 을 A4 가로 표로 출력하는 문서 (수입집계표 등).
/// 첫 쪽: 제목 + 조회조건, 각 쪽: 머리글 반복, 마지막 쪽: 합계 행, 아래쪽: 출력일시 / 쪽 번호.
/// </summary>
public static class ReportDocument
{
    private const double PageWidth = 297 / 25.4 * 96;   // A4 가로
    private const double PageHeight = 210 / 25.4 * 96;
    private const double Margin = 14 / 25.4 * 96;
    private const double RowHeight = 24;
    private const int FirstPageRows = 21;
    private const int NextPageRows = 25;

    private static readonly FontFamily Font = new("Malgun Gothic");
    private static readonly Brush Ink = Brushes.Black;
    private static readonly Brush Line = Frozen(Color.FromRgb(0x9A, 0xA4, 0xB2));
    private static readonly Brush HeaderFill = Frozen(Color.FromRgb(0xE9, 0xF0, 0xFB));
    private static readonly Brush Muted = Frozen(Color.FromRgb(0x5B, 0x6B, 0x85));

    public static FixedDocument Create(ReportTable table, DateTime printedAt)
    {
        var doc = new FixedDocument();
        doc.DocumentPaginator.PageSize = new Size(PageWidth, PageHeight);

        // 쪽 나누기 (합계 행 1줄 포함)
        var pages = new List<List<object>>();
        var index = 0;
        do
        {
            var capacity = pages.Count == 0 ? FirstPageRows : NextPageRows;
            pages.Add(table.Rows.Skip(index).Take(capacity).ToList());
            index += capacity;
        } while (index < table.Rows.Count);
        if (pages[^1].Count >= (pages.Count == 1 ? FirstPageRows : NextPageRows)) pages.Add(new List<object>());

        // 열 너비: 화면 너비 비율대로 용지 폭에 맞춘다
        var bodyWidth = PageWidth - Margin * 2;
        var scale = bodyWidth / table.Columns.Sum(c => c.Width);
        var widths = table.Columns.Select(c => c.Width * scale).ToArray();

        var number = 0;
        for (var p = 0; p < pages.Count; p++)
        {
            var body = new StackPanel { Width = bodyWidth };
            if (p == 0)
            {
                body.Children.Add(Text(table.Title, 20, FontWeights.ExtraBold, Ink, TextAlignment.Center, new Thickness(0, 0, 0, 10)));
                foreach (var condition in table.Conditions)
                {
                    body.Children.Add(Text(condition, 10.5, FontWeights.Normal, Muted, margin: new Thickness(0, 0, 0, 2)));
                }
                body.Children.Add(new Border { Height = 8 });
            }
            else
            {
                body.Children.Add(Text($"{table.Title} - 계속", 11, FontWeights.SemiBold, Muted, margin: new Thickness(0, 0, 0, 8)));
            }

            body.Children.Add(TablePart(table, widths, pages[p], ref number, isLast: p == pages.Count - 1));
            doc.Pages.Add(Page(body, p + 1, pages.Count, printedAt));
        }
        return doc;
    }

    private static Grid TablePart(ReportTable table, double[] widths, List<object> rows, ref int number, bool isLast)
    {
        var grid = new Grid();
        foreach (var w in widths) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });

        var r = 0;
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(RowHeight) });
        for (var c = 0; c < table.Columns.Count; c++)
        {
            AddCell(grid, r, c, Cell(table.Columns[c].Header, HeaderFill, FontWeights.SemiBold, TextAlignment.Center, top: true, left: c == 0));
        }

        foreach (var row in rows)
        {
            number++;
            r++;
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(RowHeight) });
            for (var c = 0; c < table.Columns.Count; c++)
            {
                var col = table.Columns[c];
                AddCell(grid, r, c, Cell(ReportTable.Format(col.Value(row), col.IsNumber), null, FontWeights.Normal,
                    col.IsNumber ? TextAlignment.Right : TextAlignment.Left, left: c == 0));
            }
        }

        if (table.Rows.Count == 0)
        {
            r++;
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(RowHeight) });
            AddCell(grid, r, 0, Cell("조회된 내역이 없습니다.", null, FontWeights.Normal, TextAlignment.Center, left: true), table.Columns.Count);
        }

        if (isLast)
        {
            r++;
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(RowHeight) });
            var totals = table.Totals();
            for (var c = 0; c < table.Columns.Count; c++)
            {
                var isNumber = totals[c] is long;
                AddCell(grid, r, c, Cell(ReportTable.Format(totals[c], true), HeaderFill, FontWeights.Bold,
                    isNumber ? TextAlignment.Right : TextAlignment.Center, left: c == 0));
            }
        }
        return grid;
    }

    private static PageContent Page(StackPanel body, int page, int pageCount, DateTime printedAt)
    {
        var fixedPage = new FixedPage { Width = PageWidth, Height = PageHeight, Background = Brushes.White };
        FixedPage.SetLeft(body, Margin);
        FixedPage.SetTop(body, Margin);
        fixedPage.Children.Add(body);

        var footer = new Grid { Width = PageWidth - Margin * 2 };
        footer.Children.Add(Text($"{ReceiptDocument.ClinicName} · 출력 {printedAt:yyyy-MM-dd HH:mm}", 9, FontWeights.Normal, Muted));
        footer.Children.Add(Text($"{page} / {pageCount}", 9, FontWeights.Normal, Muted, TextAlignment.Right));
        FixedPage.SetLeft(footer, Margin);
        FixedPage.SetTop(footer, PageHeight - Margin + 6);
        fixedPage.Children.Add(footer);

        var content = new PageContent();
        ((System.Windows.Markup.IAddChild)content).AddChild(fixedPage);
        return content;
    }

    private static Border Cell(string text, Brush? fill, FontWeight weight, TextAlignment align, bool top = false, bool left = false) => new()
    {
        Background = fill ?? Brushes.Transparent,
        BorderBrush = Line,
        BorderThickness = new Thickness(left ? 1 : 0, top ? 1 : 0, 1, 1),
        Padding = new Thickness(6, 0, 6, 0),
        Child = Text(text, 10.5, weight, Ink, align, valign: VerticalAlignment.Center),
    };

    private static void AddCell(Grid grid, int row, int column, UIElement cell, int span = 1)
    {
        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, column);
        Grid.SetColumnSpan(cell, span);
        grid.Children.Add(cell);
    }

    private static TextBlock Text(string text, double size, FontWeight weight, Brush color,
        TextAlignment align = TextAlignment.Left, Thickness? margin = null, VerticalAlignment valign = VerticalAlignment.Top) => new()
    {
        Text = text,
        FontFamily = Font,
        FontSize = size * 96 / 72,
        FontWeight = weight,
        Foreground = color,
        TextAlignment = align,
        TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = valign,
        Margin = margin ?? new Thickness(0),
    };

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
