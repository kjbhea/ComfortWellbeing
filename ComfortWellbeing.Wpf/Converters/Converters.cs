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
