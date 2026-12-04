namespace ComfortWellbeing.Desktop.Services;

/// <summary>약병 색 선택 항목 (Key 가 빈 값이면 기본색 = 회색 약병)</summary>
public sealed record BottleOption(string Key, string Name)
{
    public bool IsDefault => Key.Length == 0;

    /// <summary>콤보박스 항목의 화면 읽기/자동화 이름</summary>
    public override string ToString() => Name;
}

/// <summary>
/// 영양제 약병 색 (wb_bherbcd.BottleColor).
/// 코드관리에서 6가지 색 중 고르면 약속처방·처방내역 병 아이콘이 그 색으로 그려진다.
/// 고르지 않으면(기본색) 회색 약병.
/// </summary>
public static class HerbBottles
{
    /// <summary>[뚜껑, 병, 라벨, 배경]</summary>
    private static readonly Dictionary<string, string[]> Palettes = new()
    {
        ["RED"] = new[] { "#A51D1D", "#E03131", "#FFE3E3", "#33E03131" },
        ["ORANGE"] = new[] { "#D9480F", "#FD7E14", "#FFF4E6", "#33FD7E14" },
        ["YELLOW"] = new[] { "#E67700", "#FAB005", "#FFF9DB", "#33FAB005" },
        ["GREEN"] = new[] { "#2B8A3E", "#40C057", "#EBFBEE", "#3340C057" },
        ["BLUE"] = new[] { "#1C3D7A", "#2F6FD6", "#DBE8FF", "#332F6FD6" },
        ["PURPLE"] = new[] { "#5F3DC4", "#845EF7", "#F3F0FF", "#33845EF7" },
    };

    /// <summary>기본색 (색 미지정): 회색 약병</summary>
    private static readonly string[] DefaultPalette = { "#495057", "#868E96", "#F1F3F5", "#33868E96" };

    /// <summary>코드관리 콤보박스 항목</summary>
    public static IReadOnlyList<BottleOption> Options { get; } = new[]
    {
        new BottleOption("", "기본색"),
        new BottleOption("RED", "빨간색"),
        new BottleOption("ORANGE", "주황색"),
        new BottleOption("YELLOW", "노란색"),
        new BottleOption("GREEN", "초록색"),
        new BottleOption("BLUE", "파란색"),
        new BottleOption("PURPLE", "보라색"),
    };

    private static readonly Dictionary<string, string> CodeColors = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>저장된 값을 알려진 색 키로 정리 (모르는 값·빈 값 = 기본색)</summary>
    public static string Normalize(string? color)
    {
        var key = (color ?? string.Empty).Trim().ToUpperInvariant();
        return Palettes.ContainsKey(key) ? key : string.Empty;
    }

    /// <summary>코드별 약병 색 등록 (목록을 불러올 때 갱신)</summary>
    public static void Set(string herbCd, string? color)
    {
        lock (CodeColors)
        {
            var key = Normalize(color);
            if (key.Length == 0) CodeColors.Remove(herbCd);
            else CodeColors[herbCd] = key;
        }
    }

    public static string Get(string? herbCd)
    {
        if (string.IsNullOrEmpty(herbCd)) return string.Empty;
        lock (CodeColors) return CodeColors.TryGetValue(herbCd, out var key) ? key : string.Empty;
    }

    /// <summary>색 키의 [뚜껑, 병, 라벨, 배경] (없으면 기본색 회색)</summary>
    public static string[] Palette(string colorKey)
        => Palettes.TryGetValue(colorKey, out var palette) ? palette : DefaultPalette;
}
