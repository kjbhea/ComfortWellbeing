using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ComfortWellbeing.Desktop.Services;

/// <summary>
/// 영양제 약병 이미지 (wb_bherbcd.BottleImg).
/// 코드관리에서 고른 이미지 파일을 작은 PNG 로 줄여 저장하고,
/// 약속처방·처방내역의 병 아이콘(App.xaml HerbIcon)이 코드별 이미지를 찾아 보여준다. 없으면 기본 병 그림.
/// </summary>
public static class HerbImages
{
    /// <summary>저장할 이미지의 최대 가로/세로 (아이콘 34px 의 고해상도 표시 여유)</summary>
    public const int MaxSize = 128;

    /// <summary>이미지 파일 선택 대화상자 필터</summary>
    public const string FileFilter = "이미지 파일 (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif";

    private static readonly Dictionary<string, ImageSource> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>이미지 파일을 읽어 최대 128px PNG 바이트로 만든다.</summary>
    public static byte[] FromFile(string path)
    {
        BitmapSource source;
        using (var stream = File.OpenRead(path))
        {
            source = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        }

        var scale = Math.Min(1.0, (double)MaxSize / Math.Max(source.PixelWidth, source.PixelHeight));
        if (scale < 1.0) source = new TransformedBitmap(source, new ScaleTransform(scale, scale));

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();
    }

    /// <summary>PNG 바이트 → 화면용 이미지 (없거나 읽을 수 없으면 null)</summary>
    public static ImageSource? ToImage(byte[]? data)
    {
        if (data is null || data.Length == 0) return null;
        try
        {
            var image = new BitmapImage();
            using var stream = new MemoryStream(data);
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            return null; // 손상된 이미지는 기본 병 그림으로
        }
    }

    /// <summary>코드별 이미지를 등록(없으면 제거)한다. 목록을 불러올 때 갱신.</summary>
    public static void Set(string herbCd, byte[]? data)
    {
        lock (Cache)
        {
            var image = ToImage(data);
            if (image is null) Cache.Remove(herbCd);
            else Cache[herbCd] = image;
        }
    }

    public static ImageSource? Get(string? herbCd)
    {
        if (string.IsNullOrEmpty(herbCd)) return null;
        lock (Cache) return Cache.TryGetValue(herbCd, out var image) ? image : null;
    }
}
