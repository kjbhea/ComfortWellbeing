using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ComfortWellbeing.Desktop.Converters;

/// <summary>
/// DB 날짜 문자열(yyyyMMdd) ↔ DateTime? (DatePicker) / 표시 문자열(yyyy-MM-dd)
/// </summary>
public class YmdConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var s = value as string;
        var ok = DateTime.TryParseExact(s, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d);

        if (targetType == typeof(string) || targetType == typeof(object))
        {
            return ok ? d.ToString("yyyy-MM-dd") : s ?? string.Empty;
        }
        return ok ? d : null;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is DateTime d ? d.ToString("yyyyMMdd") : string.Empty;
}

/// <summary>long ↔ double? (WPF-UI NumberBox.Value)</summary>
public class LongToDoubleConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is long l ? (double?)l : 0d;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is double d ? (long)Math.Round(d) : 0L;
}

/// <summary>enum 값 == ConverterParameter 이면 true (라디오 버튼용)</summary>
public class EnumBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value?.ToString() == parameter?.ToString();

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true && parameter is string s ? Enum.Parse(targetType, s) : Binding.DoNothing;
}

/// <summary>bool 반전 → Visibility 등에 쓰지 않고 IsEnabled 용</summary>
public class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}

/// <summary>값이 null 이면 Visible, 아니면 Collapsed (빈 상태 안내 문구용).</summary>
public class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is null ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// 영양제 병 아이콘 색. 값이 처방코드(string)면 코드관리에서 고른 약병 색(없으면 코드별 기본색),
/// BottleOption 이면 그 항목의 색 (코드관리 약병 색 콤보박스·미리보기).
/// ConverterParameter: cap(뚜껑) / body(병) / label(라벨) / bg(배경)
/// </summary>
public class HerbColorConverter : IValueConverter
{
    private static readonly Dictionary<string, System.Windows.Media.Brush> Cache = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var (key, herbCd) = value switch
        {
            Services.BottleOption o => (o.Key, o.HerbCd),
            string code => (Services.HerbBottles.Get(code), code),
            _ => (string.Empty, string.Empty),
        };
        var palette = Services.HerbBottles.Palette(key, herbCd);
        var hex = (parameter as string) switch { "cap" => palette[0], "label" => palette[2], "bg" => palette[3], _ => palette[1] };

        lock (Cache)
        {
            if (!Cache.TryGetValue(hex, out var brush))
            {
                brush = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));
                brush.Freeze();
                Cache[hex] = brush;
            }
            return brush;
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>값이 있으면 true (선택 항목이 있을 때만 버튼 활성화 등)</summary>
public class NotNullConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not null;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
