using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace DayBox;

internal sealed class DesktopTile : IDisposable
{
    private const int WmContextMenu = 0x007B;
    private readonly string name;
    private readonly System.Windows.FrameworkElement content;
    private HwndSource? source;
    private nint desktop;
    private Size regionSize;
    private int regionCorner;
    private double contentScale = 1;

    public DesktopTile(string name, System.Windows.FrameworkElement content)
    {
        this.name = name;
        this.content = content;
    }

    public bool IsConnected => source is { IsDisposed: false } current && IsWindow(current.Handle) &&
        IsWindow(desktop) && GetParent(current.Handle) == desktop;

    public void Connect(PanelAppearance appearance)
    {
        if (IsConnected) return;
        Dispose();
        nint view = 0;
        var className = new StringBuilder(64);
        EnumWindows((window, _) =>
        {
            GetClassName(window, className, className.Capacity);
            if (className.ToString() is not ("Progman" or "WorkerW")) return true;
            view = FindWindowEx(window, 0, "SHELLDLL_DefView", null);
            return view == 0 || FindWindowEx(view, 0, "SysListView32", null) == 0;
        }, 0);
        if (view == 0 || FindWindowEx(view, 0, "SysListView32", null) == 0)
            throw new InvalidOperationException("바탕화면 아이콘 창을 찾을 수 없습니다.");

        desktop = view;
        var bounds = ReadDisplayLayout().Restore(appearance);
        var origin = ClientPoint(bounds.Location);
        var parameters = new HwndSourceParameters(name)
        {
            ParentWindow = desktop,
            WindowStyle = 0x40000000 | 0x04000000, // WS_CHILD | WS_CLIPSIBLINGS
            UsesPerPixelTransparency = true,
            PositionX = origin.X, PositionY = origin.Y,
            Width = bounds.Width, Height = bounds.Height
        };
        try
        {
            source = new HwndSource(parameters);
            source.AddHook(HandlePanelMessage);
            source.SizeToContent = System.Windows.SizeToContent.Manual;
            source.RootVisual = content;
            Move(bounds);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static nint HandlePanelMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        // 패널의 기본 우클릭 메시지가 탐색기 부모 창을 동기 호출하는 경로 차단
        if (message == WmContextMenu && wParam == window) handled = true;
        return 0;
    }

    public Rectangle Bounds
    {
        get
        {
            if (!GetWindowRect(source?.Handle ?? 0, out var rect)) throw WindowError("패널 위치를 읽을 수 없습니다.");
            return Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        }
    }

    public void Move(Rectangle bounds, bool resizingOrMoving = false)
    {
        var origin = ClientPoint(bounds.Location);
        var handle = source?.Handle ?? 0;
        if (!SetWindowPos(handle, 0, origin.X, origin.Y, bounds.Width, bounds.Height, 0x0010))
            throw WindowError("패널을 이동하거나 크기를 변경할 수 없습니다.");

        var rect = new Rect32 { Left = bounds.Left, Top = bounds.Top, Right = bounds.Right, Bottom = bounds.Bottom };
        var scale = MonitorScale(MonitorFromRect(ref rect, 2));
        var nativeDpi = GetDpiForWindow(handle);
        var nextScale = nativeDpi == 0 ? 1 : scale * 96 / nativeDpi;
        // 탐색기 자식 창이 부모의 DPI를 유지하는 환경에서 대상 모니터의 배율 적용
        if (!resizingOrMoving && Math.Abs(contentScale - nextScale) > 0.001)
        {
            content.LayoutTransform = nextScale == 1 ? Transform.Identity : new ScaleTransform(nextScale, nextScale);
            contentScale = nextScale;
        }
        var corner = Pixels(28, scale);
        if (regionSize == bounds.Size && regionCorner == corner) return;

        // 모서리 바깥의 클릭과 드래그를 탐색기로 직접 전달
        var region = CreateRoundRectRgn(0, 0, bounds.Width + 1, bounds.Height + 1, corner, corner);
        if (region == 0) throw WindowError("패널의 모서리 영역을 만들 수 없습니다.");
        if (SetWindowRgn(handle, region, true) == 0)
        {
            DeleteObject(region);
            throw WindowError("패널의 모서리 영역을 적용할 수 없습니다.");
        }
        regionSize = bounds.Size;
        regionCorner = corner;
    }

    private Point32 ClientPoint(Point location)
    {
        var point = new Point32 { X = location.X, Y = location.Y };
        if (!ScreenToClient(desktop, ref point)) throw WindowError("바탕화면 좌표를 변환할 수 없습니다.");
        return point;
    }

    internal static Rectangle FitPlacement(PanelBounds? placement, Rectangle work, double scale)
    {
        var margin = Pixels(16, scale);
        var size = FitSize(work, scale, placement?.Width ?? 760, placement?.Height ?? 560);
        if (placement is null)
        {
            var minimum = FitSize(work, scale, 0, 0);
            size.Width = Math.Min(size.Width, Math.Max(minimum.Width, work.Width - 2 * margin));
            size.Height = Math.Min(size.Height, Math.Max(minimum.Height, work.Height - 2 * margin));
        }
        var x = placement is null ? work.Right - size.Width - margin
            : work.Left + Pixels(Math.Clamp(placement.X, 0, work.Width / scale), scale);
        var y = placement is null ? work.Top + margin
            : work.Top + Pixels(Math.Clamp(placement.Y, 0, work.Height / scale), scale);
        return new Rectangle(Math.Clamp(x, work.Left, work.Right - size.Width),
            Math.Clamp(y, work.Top, work.Bottom - size.Height), size.Width, size.Height);
    }

    internal static DisplayLayout ReadDisplayLayout()
    {
        var displays = new List<Display>();
        var remote = Forms.SystemInformation.TerminalServerSession;
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info)) return true;
            var work = Rectangle.FromLTRB(info.Work.Left, info.Work.Top, info.Work.Right, info.Work.Bottom);
            if (work.Width <= 0 || work.Height <= 0) return true;
            displays.Add(new Display(monitor, info.Device, remote ? info.Device : MonitorId(info.Device),
                new Point(info.Bounds.Left, info.Bounds.Top), work, (info.Flags & 1) != 0, MonitorScale(monitor)));
            return true;
        }, 0);
        if (displays.Count == 0) throw new Win32Exception("현재 연결된 모니터를 찾을 수 없습니다.");
        return new DisplayLayout(remote, displays);
    }

    internal sealed record Display(nint Handle, string Device, string Id, Point Origin, Rectangle Work, bool Primary, double Scale);

    internal sealed class DisplayLayout
    {
        private readonly Display[] displays;
        private readonly bool remote;
        internal string Key { get; }

        internal DisplayLayout(bool remote, IEnumerable<Display> displays)
        {
            this.remote = remote;
            this.displays = displays.OrderBy(display => display.Origin.X).ThenBy(display => display.Origin.Y)
                .ThenBy(display => display.Device, StringComparer.OrdinalIgnoreCase).ToArray();
            var columns = this.displays.Select(display => display.Origin.X).Distinct().ToArray();
            var rows = this.displays.Select(display => display.Origin.Y).Distinct().Order().ToArray();
            // 원격 가상 화면은 재연결 시 장치 이름이 바뀔 수 있어 화면의 상대 배치로 구분
            var arrangement = this.displays.Select(display => new
            {
                Id = remote ? null : display.Id.ToUpperInvariant(),
                Column = Array.IndexOf(columns, display.Origin.X),
                Row = Array.IndexOf(rows, display.Origin.Y),
                display.Primary
            });
            Key = (remote ? "rdp:" : "local:") + Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(arrangement)));
        }

        internal Rectangle Restore(PanelAppearance appearance)
        {
            if (appearance.DisplayPlacements?.TryGetValue(Key, out var saved) == true)
                return Fit(saved);
            return Fit(remote ? null : appearance.Bounds);
        }

        internal Rectangle Fit(PanelBounds? bounds)
        {
            var index = bounds is null ? -1 : Array.FindIndex(displays, display =>
                string.Equals(display.Id, bounds.Monitor, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Slot(display), bounds.Monitor, StringComparison.Ordinal));
            var display = index < 0 ? displays.FirstOrDefault(item => item.Primary) ?? displays[0] : displays[index];
            return FitPlacement(index < 0 ? null : bounds, display.Work, display.Scale);
        }

        internal PanelBounds Capture(Rectangle bounds)
        {
            var rect = new Rect32 { Left = bounds.Left, Top = bounds.Top, Right = bounds.Right, Bottom = bounds.Bottom };
            var monitor = MonitorFromRect(ref rect, 2);
            var display = displays.FirstOrDefault(item => item.Handle == monitor)
                ?? throw new Win32Exception("화면 구성이 변경되었습니다. 배치 편집을 다시 열어 주세요.");
            return new PanelBounds(Slot(display), (bounds.X - display.Work.X) / display.Scale, (bounds.Y - display.Work.Y) / display.Scale,
                bounds.Width / display.Scale, bounds.Height / display.Scale);
        }

        private string Slot(Display display) => $"slot:{Array.IndexOf(displays, display)}";
    }

    public static Size MinimumSize(Forms.Screen screen) => FitSize(screen.WorkingArea, MonitorScale(screen), 0, 0);

    private static Size FitSize(Rectangle area, double scale, double width, double height)
    {
        return new Size(Pixels(Math.Clamp(width, Math.Min(360, area.Width / scale), area.Width / scale), scale),
            Pixels(Math.Clamp(height, Math.Min(300, area.Height / scale), area.Height / scale), scale));
    }

    private static int Pixels(double value, double scale) => (int)Math.Round(value * scale);

    private static Win32Exception WindowError(string message) => new(Marshal.GetLastWin32Error(), message);

    private static double MonitorScale(Forms.Screen screen)
    {
        var center = new Point32 { X = screen.Bounds.Left + screen.Bounds.Width / 2, Y = screen.Bounds.Top + screen.Bounds.Height / 2 };
        return MonitorScale(MonitorFromPoint(center, 2));
    }

    private static double MonitorScale(nint monitor) =>
        GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 ? dpi / 96.0 : GetDpiForSystem() / 96.0;

    private static string MonitorId(string name)
    {
        var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        return EnumDisplayDevices(name, 0, ref device, 1) && !string.IsNullOrEmpty(device.Id) ? device.Id : name;
    }

    public void SetVisible(bool visible)
    {
        if (source is { IsDisposed: false } current) ShowWindow(current.Handle, visible ? 8 : 0);
    }

    public void Dispose()
    {
        source?.Dispose();
        source = null;
        desktop = 0;
        regionSize = Size.Empty;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32 { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32 { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect32 Bounds;
        public Rect32 Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }
    private delegate bool EnumWindow(nint window, nint data);
    private delegate bool EnumMonitor(nint monitor, nint deviceContext, nint bounds, nint data);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint window, StringBuilder name, int capacity);
    [DllImport("user32")] private static extern bool EnumWindows(EnumWindow callback, nint data);
    [DllImport("user32")] private static extern bool IsWindow(nint window);
    [DllImport("user32")] private static extern nint GetParent(nint window);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern nint FindWindowEx(nint parent, nint after, string name, string? title);
    [DllImport("user32", SetLastError = true)] private static extern bool ScreenToClient(nint window, ref Point32 point);
    [DllImport("user32", SetLastError = true)] private static extern bool GetWindowRect(nint window, out Rect32 rect);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice data, uint flags);
    [DllImport("user32")] private static extern bool EnumDisplayMonitors(nint deviceContext, nint clip, EnumMonitor callback, nint data);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32")] private static extern nint MonitorFromPoint(Point32 point, uint flags);
    [DllImport("user32")] private static extern nint MonitorFromRect(ref Rect32 rect, uint flags);
    [DllImport("shcore")] private static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);
    [DllImport("user32", SetLastError = true)] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32")] private static extern uint GetDpiForSystem();
    [DllImport("user32")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32")] private static extern int SetWindowRgn(nint window, nint region, bool redraw);
    [DllImport("gdi32")] private static extern nint CreateRoundRectRgn(int left, int top, int right, int bottom, int width, int height);
    [DllImport("gdi32")] private static extern bool DeleteObject(nint handle);
}

