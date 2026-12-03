using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using ComfortWellbeing.Desktop.Models;

namespace ComfortWellbeing.Desktop.Services;

/// <summary>
/// 주소출력 문서 (기존 WinForms report/RptAddr 와 같은 배치).
/// RptAddr 는 A4, 0.1mm 단위(Dpi 254) 보고서이므로 같은 좌표를 그대로 옮겨 그린다.
/// </summary>
public static class AddressLabelDocument
{
    // A4 (210 x 297mm)
    private const double PageWidthMm = 210;
    private const double PageHeightMm = 297;

    // RptAddr.Margins: 좌 254, 상 214.3125 (0.1mm)
    private const double MarginLeft = 254;
    private const double MarginTop = 214.3125;

    private static readonly FontFamily Malgun = new("Malgun Gothic");
    private static readonly FontFamily Arial = new("Arial, Malgun Gothic");

    public static FixedDocument Create(Patient patient)
    {
        var page = new FixedPage
        {
            Width = Mm(PageWidthMm),
            Height = Mm(PageHeightMm),
            Background = Brushes.White,
        };

        // 테두리 상자 (xrLabel6: 0,0 / 1104.194 x 435.6805, BorderWidth 3)
        var box = new Border
        {
            Width = Unit(1104.194),
            Height = Unit(435.6805),
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(3),
        };
        Place(page, box, 0, 0);

        // 주소 (xrLabel1), 상세주소 (xrLabel2): 맑은 고딕 11pt, 왼쪽 가운데, 줄바꿈 없음
        AddLabel(page, patient.Addr, 25.40026, 25.40002, 1049.514, 100.7533, Malgun, 11, FontWeights.Normal,
            TextAlignment.Left, VerticalAlignment.Center);
        AddLabel(page, patient.AddrDtl, 25.40026, 126.1534, 1049.514, 100.7533, Malgun, 11, FontWeights.Normal,
            TextAlignment.Left, VerticalAlignment.Center);

        // 환자명 (xrLabel3): 맑은 고딕 14pt 굵게, 오른쪽 가운데
        AddLabel(page, patient.PtKorNm, 492.8306, 252.3066, 484.1876, 100.7534, Malgun, 14, FontWeights.Bold,
            TextAlignment.Right, VerticalAlignment.Center);

        // "님" (xrLabel5): 기본 글꼴(Arial 9.75pt), 가운데
        AddLabel(page, "님", 977.0182, 252.3066, 97.89587, 100.7534, Arial, 9.75, FontWeights.Normal,
            TextAlignment.Center, VerticalAlignment.Center);

        // 전화번호 (xrLabel4): "( 번호 )", 기본 글꼴, 오른쪽 위
        AddLabel(page, string.Concat("( ", patient.Tel, " )"), 492.8307, 353.06, 552.9089, 58.42001, Arial, 9.75, FontWeights.Normal,
            TextAlignment.Right, VerticalAlignment.Top);

        var content = new PageContent();
        ((System.Windows.Markup.IAddChild)content).AddChild(page);

        var doc = new FixedDocument();
        doc.DocumentPaginator.PageSize = new Size(page.Width, page.Height);
        doc.Pages.Add(content);
        return doc;
    }

    private static void AddLabel(FixedPage page, string text, double x, double y, double w, double h,
        FontFamily font, double sizePt, FontWeight weight, TextAlignment align, VerticalAlignment valign)
    {
        // XRLabel Padding(5, 5, 0, 0): 좌우 0.5mm
        var label = new TextBlock
        {
            Text = text,
            FontFamily = font,
            FontSize = sizePt * 96 / 72,
            FontWeight = weight,
            Foreground = Brushes.Black,
            TextAlignment = align,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.None,
            VerticalAlignment = valign,
        };
        var cell = new Grid
        {
            Width = Unit(w),
            Height = Unit(h),
            ClipToBounds = true,
            Margin = new Thickness(0),
        };
        label.Margin = new Thickness(Unit(5), 0, Unit(5), 0);
        cell.Children.Add(label);
        Place(page, cell, x, y);
    }

    /// <summary>Detail 밴드 기준 좌표(0.1mm)를 페이지 좌표로 배치</summary>
    private static void Place(FixedPage page, UIElement element, double x, double y)
    {
        FixedPage.SetLeft(element, Unit(MarginLeft + x));
        FixedPage.SetTop(element, Unit(MarginTop + y));
        page.Children.Add(element);
    }

    /// <summary>0.1mm → WPF 단위(1/96 inch)</summary>
    private static double Unit(double tenthsOfMm) => tenthsOfMm / 254.0 * 96.0;

    private static double Mm(double mm) => Unit(mm * 10);
}
