using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using ComfortWellbeing.Desktop.Models;

namespace ComfortWellbeing.Desktop.Services;

/// <summary>
/// 영수증 출력 문서 (A4 세로): 환자정보 + 영수정보 + 처방정보 + 수납금액.
/// 처방이 많으면 다음 쪽으로 이어서 출력하고, 수납금액은 마지막 쪽에 출력한다.
/// </summary>
public static class ReceiptDocument
{
    public const string ClinicName = "척편한 웰빙";

    private const double PageWidth = 210 / 25.4 * 96;   // A4 (mm → 1/96 inch)
    private const double PageHeight = 297 / 25.4 * 96;
    private const double Margin = 18 / 25.4 * 96;
    private const double RowHeight = 26;

    private static readonly FontFamily Font = new("Malgun Gothic");
    private static readonly Brush Ink = Brushes.Black;
    private static readonly Brush Line = Frozen(Color.FromRgb(0x9A, 0xA4, 0xB2));
    private static readonly Brush HeaderFill = Frozen(Color.FromRgb(0xE9, 0xF0, 0xFB));
    private static readonly Brush Accent = Frozen(Color.FromRgb(0x0A, 0x3F, 0x99));
    private static readonly Brush Muted = Frozen(Color.FromRgb(0x5B, 0x6B, 0x85));
    private static readonly Brush Red = Frozen(Color.FromRgb(0xC6, 0x28, 0x28));

    // 처방 행 수: 첫 쪽(제목/영수/환자 정보 아래), 이후 쪽. 수납금액 블록은 약 10행 높이
    private const int FirstPageRows = 22;
    private const int NextPageRows = 30;
    private const int SummaryRows = 10;

    public static FixedDocument Create(ReceiptPrint data, DateTime printedAt)
    {
        var doc = new FixedDocument();
        doc.DocumentPaginator.PageSize = new Size(PageWidth, PageHeight);

        var orders = data.Orders.ToList();
        var pages = new List<List<OrderItem>>();
        var index = 0;
        do
        {
            var capacity = pages.Count == 0 ? FirstPageRows : NextPageRows;
            pages.Add(orders.Skip(index).Take(capacity).ToList());
            index += capacity;
        } while (index < orders.Count);

        // 마지막 쪽에 수납금액을 넣을 자리가 없으면 한 쪽 더
        var lastCapacity = pages.Count == 1 ? FirstPageRows : NextPageRows;
        var needSummaryPage = pages[^1].Count + SummaryRows > lastCapacity;
        if (needSummaryPage) pages.Add(new List<OrderItem>());

        var number = 0;
        for (var p = 0; p < pages.Count; p++)
        {
            var body = new StackPanel { Width = PageWidth - Margin * 2 };

            if (p == 0)
            {
                body.Children.Add(Title(data.Receipt));
                body.Children.Add(Section("영수 정보"));
                body.Children.Add(ReceiptInfo(data.Receipt, printedAt));
                body.Children.Add(Section("환자 정보"));
                body.Children.Add(PatientInfo(data.Patient));
            }
            else
            {
                body.Children.Add(Text($"영수증 (영수번호 {data.Receipt.RcpNo}) - 계속", 12, FontWeights.SemiBold, Muted, margin: new Thickness(0, 0, 0, 8)));
            }

            if (pages[p].Count > 0 || p == 0)
            {
                body.Children.Add(Section("처방 정보"));
                body.Children.Add(OrderTable(pages[p], ref number, isLast: p == pages.Count - 1 || (needSummaryPage && p == pages.Count - 2), all: orders));
            }

            if (p == pages.Count - 1)
            {
                body.Children.Add(Section("수납 정보"));
                body.Children.Add(PaySummary(data.Receipt));
                body.Children.Add(Closing(data.Receipt));
            }

            doc.Pages.Add(Page(body, p + 1, pages.Count, printedAt));
        }
        return doc;
    }

    // ---------------------------------------------------------------- 블록

    private static UIElement Title(Receipt r)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        var center = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        center.Children.Add(Text("영  수  증", 28, FontWeights.ExtraBold, Ink, TextAlignment.Center));
        center.Children.Add(Text($"{ClinicName} · 영양제 구매", 12, FontWeights.Normal, Muted, TextAlignment.Center, new Thickness(0, 4, 0, 0)));
        grid.Children.Add(center);

        if (r.IsCanceled)
        {
            // 취소된 영수/취소분: 빨간 도장
            var stamp = new Border
            {
                BorderBrush = Red,
                BorderThickness = new Thickness(2.5),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 2, 12, 4),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                RenderTransform = new RotateTransform(-8),
                Child = Text(r.CalcAmt < 0 ? "취소분" : "수납취소", 18, FontWeights.Bold, Red),
            };
            grid.Children.Add(stamp);
        }
        return grid;
    }

    private static UIElement Section(string title)
    {
        var panel = new DockPanel { Margin = new Thickness(0, 10, 0, 6) };
        var bar = new Border { Width = 4, Height = 14, Background = Accent, Margin = new Thickness(0, 0, 6, 0) };
        DockPanel.SetDock(bar, Dock.Left);
        panel.Children.Add(bar);
        panel.Children.Add(Text(title, 13, FontWeights.Bold, Accent));
        return panel;
    }

    private static UIElement ReceiptInfo(Receipt r, DateTime printedAt) => InfoTable(new[]
    {
        ("영수번호", r.RcpNo.ToString(CultureInfo.InvariantCulture), "수납일자", Ymd(r.RcpDate)),
        ("처방일자", Ymd(r.OrdDate), "출력일시", printedAt.ToString("yyyy-MM-dd HH:mm")),
    });

    private static UIElement PatientInfo(Patient p)
    {
        var table = (Grid)InfoTable(new[]
        {
            ("환자번호", p.PtNo, "환자이름", p.PtKorNm),
            ("휴대폰번호", p.Tel, "", ""),
            ("주소", string.Join(" ", new[] { p.Addr, p.AddrDtl }.Where(s => !string.IsNullOrWhiteSpace(s))), "", ""),
        });
        return table;
    }

    /// <summary>라벨/값 2쌍씩 표. 두 번째 라벨이 비면 값이 오른쪽 끝까지 이어진다.</summary>
    private static UIElement InfoTable((string L1, string V1, string L2, string V2)[] rows)
    {
        var grid = new Grid();
        foreach (var w in new[] { 104.0, 1.0, 104.0, 1.0 })
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = w > 1 ? new GridLength(w) : new GridLength(1, GridUnitType.Star),
            });
        }

        for (var i = 0; i < rows.Length; i++)
        {
            // 긴 주소는 줄바꿈되도록 행 높이는 내용에 맞춘다
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = RowHeight + 2 });
            var (l1, v1, l2, v2) = rows[i];
            var wide = string.IsNullOrEmpty(l2);

            AddCell(grid, i, 0, Cell(l1, HeaderFill, FontWeights.SemiBold, TextAlignment.Center, top: i == 0, left: true));
            AddCell(grid, i, 1, Cell(v1, null, FontWeights.Normal, TextAlignment.Left, top: i == 0, wrap: wide), wide ? 3 : 1);
            if (!wide)
            {
                AddCell(grid, i, 2, Cell(l2, HeaderFill, FontWeights.SemiBold, TextAlignment.Center, top: i == 0));
                AddCell(grid, i, 3, Cell(v2, null, FontWeights.Normal, TextAlignment.Left, top: i == 0));
            }
        }
        return grid;
    }

    private static UIElement OrderTable(List<OrderItem> rows, ref int number, bool isLast, List<OrderItem> all)
    {
        var widths = new[] { 42.0, 86.0, -1, 82.0, 50.0, 46.0, 96.0 };
        var heads = new[] { "No", "처방코드", "처방명", "단가", "수량", "무료", "금액" };
        var aligns = new[] { TextAlignment.Center, TextAlignment.Center, TextAlignment.Left, TextAlignment.Right, TextAlignment.Right, TextAlignment.Center, TextAlignment.Right };

        var grid = new Grid();
        foreach (var w in widths)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = w > 0 ? new GridLength(w) : new GridLength(1, GridUnitType.Star) });
        }

        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(RowHeight) });
        for (var c = 0; c < heads.Length; c++)
        {
            AddCell(grid, 0, c, Cell(heads[c], HeaderFill, FontWeights.SemiBold, TextAlignment.Center, top: true, left: c == 0));
        }

        var r = 1;
        foreach (var o in rows)
        {
            number++;
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(RowHeight) });
            var values = new[]
            {
                number.ToString(CultureInfo.InvariantCulture), o.HerbCd, o.HerbNm, o.BasAmt.ToString("N0"),
                o.Qty.ToString("N0"), o.IsFree ? "무료" : "", o.CalcAmt.ToString("N0"),
            };
            for (var c = 0; c < values.Length; c++)
            {
                AddCell(grid, r, c, Cell(values[c], null, FontWeights.Normal, aligns[c], left: c == 0));
            }
            r++;
        }

        if (rows.Count == 0 && number == 0)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(RowHeight) });
            AddCell(grid, r, 0, Cell("처방 내역이 없습니다.", null, FontWeights.Normal, TextAlignment.Center, left: true), heads.Length);
            r++;
        }

        if (isLast)
        {
            // 합계 행
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(RowHeight) });
            AddCell(grid, r, 0, Cell("합  계", HeaderFill, FontWeights.Bold, TextAlignment.Center, left: true), 4);
            AddCell(grid, r, 4, Cell(all.Sum(o => o.Qty).ToString("N0"), HeaderFill, FontWeights.Bold, TextAlignment.Right));
            AddCell(grid, r, 5, Cell("", HeaderFill, FontWeights.Bold, TextAlignment.Center));
            AddCell(grid, r, 6, Cell(all.Sum(o => o.CalcAmt).ToString("N0"), HeaderFill, FontWeights.Bold, TextAlignment.Right));
        }
        return grid;
    }

    private static UIElement PaySummary(Receipt r)
    {
        var paid = r.CardAmt + r.CashAmt + r.OnLineAmt;
        var methods = new List<string>();
        if (r.CardAmt != 0) methods.Add($"카드 {r.CardAmt:N0}원");
        if (r.CashAmt != 0) methods.Add($"현금 {r.CashAmt:N0}원");
        if (r.OnLineAmt != 0) methods.Add($"계좌이체 {r.OnLineAmt:N0}원");

        var grid = new Grid();
        for (var i = 0; i < 4; i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(RowHeight) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(40) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(RowHeight + 2) });

        var heads = new[] { "총계산금액", "감액금액", "받을금액(수납액)", "결제수단" };
        for (var c = 0; c < heads.Length; c++)
        {
            AddCell(grid, 0, c, Cell(heads[c], HeaderFill, FontWeights.SemiBold, TextAlignment.Center, top: true, left: c == 0));
        }
        AddCell(grid, 1, 0, Cell($"{r.CalcAmt:N0}원", null, FontWeights.SemiBold, TextAlignment.Center, left: true, size: 14));
        AddCell(grid, 1, 1, Cell($"{r.MinusAmt:N0}원", null, FontWeights.SemiBold, TextAlignment.Center, size: 14));
        AddCell(grid, 1, 2, Cell($"{paid:N0}원", null, FontWeights.ExtraBold, TextAlignment.Center, size: 17, color: Accent));
        AddCell(grid, 1, 3, Cell(methods.Count == 0 ? "-" : string.Join("\n", methods), null, FontWeights.Normal, TextAlignment.Center));

        var rate = r.CalcAmt != 0 && r.MinusAmt != 0 ? $" (감액 {r.MinusAmt * 100.0 / r.CalcAmt:0.#}%)" : "";
        AddCell(grid, 2, 0, Cell($"총계산금액 {r.CalcAmt:N0}원 - 감액 {r.MinusAmt:N0}원{rate} = 받을금액 {paid:N0}원",
            null, FontWeights.Normal, TextAlignment.Center, left: true, color: Muted), 4);
        return grid;
    }

    private static UIElement Closing(Receipt r)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 26, 0, 0) };
        panel.Children.Add(Text("위 금액을 정히 영수합니다.", 14, FontWeights.SemiBold, Ink, TextAlignment.Center));
        panel.Children.Add(Text(Ymd(r.RcpDate, "yyyy년 M월 d일"), 13, FontWeights.Normal, Ink, TextAlignment.Center, new Thickness(0, 10, 0, 0)));
        panel.Children.Add(Text(ClinicName, 18, FontWeights.ExtraBold, Accent, TextAlignment.Center, new Thickness(0, 12, 0, 0)));
        return panel;
    }

    private static PageContent Page(StackPanel body, int page, int pageCount, DateTime printedAt)
    {
        var fixedPage = new FixedPage { Width = PageWidth, Height = PageHeight, Background = Brushes.White };
        FixedPage.SetLeft(body, Margin);
        FixedPage.SetTop(body, Margin);
        fixedPage.Children.Add(body);

        var footer = new Grid { Width = PageWidth - Margin * 2 };
        footer.Children.Add(Text($"{ClinicName} · 출력 {printedAt:yyyy-MM-dd HH:mm}", 9, FontWeights.Normal, Muted));
        footer.Children.Add(Text($"{page} / {pageCount}", 9, FontWeights.Normal, Muted, TextAlignment.Right));
        FixedPage.SetLeft(footer, Margin);
        FixedPage.SetTop(footer, PageHeight - Margin + 8);
        fixedPage.Children.Add(footer);

        var content = new PageContent();
        ((System.Windows.Markup.IAddChild)content).AddChild(fixedPage);
        return content;
    }

    // ---------------------------------------------------------------- 공통

    private static Border Cell(string text, Brush? fill, FontWeight weight, TextAlignment align,
        bool top = false, bool left = false, double size = 11.5, Brush? color = null, bool wrap = false) => new()
    {
        Background = fill ?? Brushes.Transparent,
        BorderBrush = Line,
        BorderThickness = new Thickness(left ? 1 : 0, top ? 1 : 0, 1, 1),
        Padding = new Thickness(6, wrap ? 4 : 0, 6, wrap ? 4 : 0),
        Child = Text(text, size, weight, color ?? Ink, align, valign: VerticalAlignment.Center, wrap: wrap),
    };

    private static void AddCell(Grid grid, int row, int column, UIElement cell, int span = 1)
    {
        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, column);
        Grid.SetColumnSpan(cell, span);
        grid.Children.Add(cell);
    }

    private static TextBlock Text(string text, double size, FontWeight weight, Brush color,
        TextAlignment align = TextAlignment.Left, Thickness? margin = null, VerticalAlignment valign = VerticalAlignment.Top,
        bool wrap = false) => new()
    {
        Text = text,
        FontFamily = Font,
        FontSize = size * 96 / 72,
        FontWeight = weight,
        Foreground = color,
        TextAlignment = align,
        TextTrimming = TextTrimming.CharacterEllipsis,
        TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
        VerticalAlignment = valign,
        Margin = margin ?? new Thickness(0),
    };

    private static string Ymd(string ymd, string format = "yyyy-MM-dd")
        => DateTime.TryParseExact(ymd, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.ToString(format)
            : ymd;

    private static Brush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
