using System.Globalization;

namespace ComfortWellbeing.Desktop.Services;

/// <summary>표 출력(엑셀/인쇄)용 열 정의. IsNumber 면 오른쪽 정렬·천 단위 구분, Sum 이면 합계 행에 합산.</summary>
public sealed record ReportColumn(string Header, Func<object, object?> Value, double Width, bool IsNumber = false, bool Sum = false);

/// <summary>엑셀/인쇄에 넘기는 표: 제목, 조회조건 줄, 열, 행</summary>
public sealed record ReportTable(string Title, IReadOnlyList<string> Conditions, IReadOnlyList<ReportColumn> Columns, IReadOnlyList<object> Rows)
{
    /// <summary>합계 행 값 (첫 열에 "합계", 합산 열은 합계, 나머지 빈칸)</summary>
    public object?[] Totals()
    {
        var totals = new object?[Columns.Count];
        for (var c = 0; c < Columns.Count; c++)
        {
            if (Columns[c].Sum) totals[c] = Rows.Sum(r => Convert.ToInt64(Columns[c].Value(r) ?? 0L));
        }
        totals[0] = "합계";
        return totals;
    }

    public static string Format(object? value, bool isNumber) => value switch
    {
        null => string.Empty,
        long l when isNumber => l.ToString("N0", CultureInfo.InvariantCulture),
        int i when isNumber => i.ToString("N0", CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    public static string Ymd(string ymd)
        => DateTime.TryParseExact(ymd, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.ToString("yyyy-MM-dd")
            : ymd;
}
