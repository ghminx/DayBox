using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DayBox;

internal static class DeckIconImage
{
    private const string Prefix = "data:image/png;base64,";
    private const int IconPixels = 128;

    public static string Import(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > 12 * 1024 * 1024)
            throw new FormatException("12MB 이하의 이미지 파일을 선택하세요.");

        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand);
        var source = decoder.Frames.MaxBy(frame => (long)frame.PixelWidth * frame.PixelHeight)!;
        if (source.PixelWidth is <= 0 or > 4096 || source.PixelHeight is <= 0 or > 4096)
            throw new FormatException("가로·세로 4,096픽셀 이하의 이미지를 선택하세요.");

        var scale = (double)IconPixels / Math.Max(source.PixelWidth, source.PixelHeight);
        var width = source.PixelWidth * scale;
        var height = source.PixelHeight * scale;
        var drawing = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(drawing, BitmapScalingMode.HighQuality);
        using (var context = drawing.RenderOpen())
            context.DrawImage(source, new Rect((IconPixels - width) / 2, (IconPixels - height) / 2, width, height));

        var pixels = new RenderTargetBitmap(IconPixels, IconPixels, 96, 96, PixelFormats.Pbgra32);
        pixels.Render(drawing);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(pixels));
        using var output = new MemoryStream();
        encoder.Save(output);
        return Prefix + Convert.ToBase64String(output.ToArray());
    }

    public static BitmapSource? Read(string? value)
    {
        if (value is null || value.Length > 100_000 || !value.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        try
        {
            var bytes = Convert.FromBase64String(value[Prefix.Length..]);
            if (bytes.Length < 24 || !bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ||
                BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4)) != IconPixels ||
                BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4)) != IconPixels) return null;
            using var stream = new MemoryStream(bytes, writable: false);
            var image = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (IsImageError(ex)) { return null; }
    }

    public static bool IsImageError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or FormatException or NotSupportedException or
            InvalidOperationException or ArgumentException or COMException;
}
