using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DayBox;

internal static class DeckIconImage
{
    public const string Automatic = "app-icon:";
    internal const string WindowsTerminalAppId = "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App";
    private const string Prefix = "data:image/png;base64,";
    private const int IconPixels = 128;
    private static readonly Lazy<string> TerminalAliasIcon = new(() => FromInstalledApp(WindowsTerminalAppId));

    public static bool IsAutomatic(string value) => value.StartsWith(Automatic, StringComparison.Ordinal);

    public static string Import(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > 12 * 1024 * 1024)
            throw new FormatException("12MB 이하의 이미지 파일을 선택하세요.");

        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand);
        var source = decoder.Frames.MaxBy(frame => (long)frame.PixelWidth * frame.PixelHeight)!;
        if (source.PixelWidth is <= 0 or > 4096 || source.PixelHeight is <= 0 or > 4096)
            throw new FormatException("가로·세로 4,096픽셀 이하의 이미지를 선택하세요.");

        return Encode(source);
    }

    internal static bool IsWindowsTerminalAlias(string path) =>
        string.Equals(Path.GetFileName(path), "wt.exe", StringComparison.OrdinalIgnoreCase) &&
        Path.GetDirectoryName(path)?.EndsWith(@"\Microsoft\WindowsApps", StringComparison.OrdinalIgnoreCase) == true;

    public static string FromProgram(string path) => IsWindowsTerminalAlias(path) ? TerminalAliasIcon.Value :
        DeckTarget.TryInstalledApp(path, out var appId) ? FromInstalledApp(appId) :
        File.Exists(path) ? FromShellItem(path) : Automatic;

    internal static string FromInstalledApp(string appId) => FromShellItem(@"shell:AppsFolder\" + appId);

    private static string FromShellItem(string path)
    {
        try { return Automatic + Encode(ReadShellIcon(path, IconPixels)); }
        catch (Exception ex) when (IsImageError(ex)) { return Automatic; }
    }

    internal static BitmapSource? ReadAppListIcon(string path)
    {
        if (IsWindowsTerminalAlias(path)) return Read(TerminalAliasIcon.Value);
        if (!DeckTarget.TryInstalledApp(path, out _) && !File.Exists(path)) return null;
        try { return ReadShellIcon(path, 32); }
        catch (Exception ex) when (IsImageError(ex)) { return null; }
    }

    private static BitmapSource ReadShellIcon(string path, int size)
    {
        var interfaceId = typeof(IShellItemImageFactory).GUID;
        SHCreateItemFromParsingName(path, IntPtr.Zero, ref interfaceId, out var item);
        try
        {
            const int iconOnly = 0x4;
            item.GetImage(new PixelSize(size, size), iconOnly, out var handle);
            try
            {
                var bitmap = Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero, Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                bitmap.Freeze();
                return bitmap;
            }
            finally { DeleteObject(handle); }
        }
        finally { Marshal.ReleaseComObject(item); }
    }

    private static string Encode(BitmapSource source)
    {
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
        if (value is not null && IsAutomatic(value)) value = value[Automatic.Length..];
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

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct PixelSize(int Width, int Height);

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        void GetImage(PixelSize size, int flags, out IntPtr bitmap);
    }

    [DllImport("shell32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string path, IntPtr bindContext, ref Guid interfaceId,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr handle);
}
