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
/// 처방코드별 영양제 병 아이콘 색. 같은 코드는 항상 같은 색 (코드 글자 합으로 팔레트 선택).
/// ConverterParameter: cap(뚜껑) / body(병) / label(라벨) / bg(배경)
/// </summary>
public class HerbColorConverter : IValueConverter
{
    private static readonly string[][] Palettes =
    {
        new[] { "#E8590C", "#F59F00", "#FFF3BF", "#33F59F00" }, // 오렌지
        new[] { "#1C3D7A", "#2F6FD6", "#DBE8FF", "#332F6FD6" }, // 블루
        new[] { "#2B8A3E", "#40C057", "#EBFBEE", "#3340C057" }, // 그린
        new[] { "#5F3DC4", "#845EF7", "#F3F0FF", "#33845EF7" }, // 퍼플
        new[] { "#0B7285", "#15AABF", "#E3FAFC", "#3315AABF" }, // 틸
        new[] { "#A61E4D", "#E64980", "#FFF0F6", "#33E64980" }, // 핑크
    };

    private static readonly Dictionary<string, System.Windows.Media.Brush> Cache = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var code = value as string ?? string.Empty;
        var part = parameter as string ?? "body";
        var palette = Palettes[code.Sum(ch => ch) % Palettes.Length];
        var hex = part switch { "cap" => palette[0], "label" => palette[2], "bg" => palette[3], _ => palette[1] };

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

/// <summary>
/// 처방코드 → 코드관리에서 저장한 약병 이미지 (없으면 null).
/// ConverterParameter=vis: 이미지가 있으면 Visible (img) / 기본 병 그림은 반대 (draw).
/// </summary>
public class HerbImageConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var image = Services.HerbImages.Get(value as string);
        return parameter switch
        {
            "img" => image is null ? Visibility.Collapsed : Visibility.Visible,
            "draw" => image is null ? Visibility.Visible : Visibility.Collapsed,
            _ => image,
        };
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
