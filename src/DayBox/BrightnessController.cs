using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using Microsoft.Data.Sqlite;

namespace DayBox;

internal sealed class BrightnessController : IDisposable
{
    internal const int Step = 5;
    private readonly CalendarStore store;
    private readonly HwndSource hotkeyWindow;
    private readonly SemaphoreSlim hardware = new(1);
    private Dictionary<BrightnessKey, int> registered = [];
    private bool disposed;

    internal BrightnessMonitor[] Monitors { get; private set; } = [];
    internal BrightnessShortcuts Shortcuts { get; private set; } = new();
    internal string Notice { get; private set; } = "";
    internal string ShortcutNotice { get; private set; } = "";
    internal event Action? Changed;

    internal BrightnessController(CalendarStore store)
    {
        this.store = store;
        hotkeyWindow = new HwndSource(new HwndSourceParameters("DayBox.BrightnessKeys") { ParentWindow = new IntPtr(-3) });
        hotkeyWindow.AddHook(OnMessage);
        ReloadShortcuts();
    }

    internal void ReloadShortcuts()
    {
        SuspendShortcuts();
        Shortcuts = store.ReadBrightnessShortcuts();
        ShortcutNotice = TryRegister(Shortcuts, out var next) ?? "";
        if (ShortcutNotice.Length == 0) registered = next;
        Changed?.Invoke();
    }

    internal void SuspendShortcuts()
    {
        foreach (var id in registered.Values) UnregisterHotKey(hotkeyWindow.Handle, id);
        registered.Clear();
    }

    internal string? SaveShortcuts(BrightnessShortcuts value)
    {
        if (!value.IsValid) return "올바른 키 조합을 입력하고 올리기와 내리기에 서로 다른 키를 지정하세요.";
        var conflict = TryRegister(value, out var next);
        if (conflict is not null) return conflict;
        try { store.SaveBrightnessShortcuts(value); }
        catch (SqliteException ex)
        {
            ReleaseNew(next);
            return $"저장하지 못했습니다. {ex.Message}";
        }
        foreach (var (key, id) in registered)
            if (!next.ContainsKey(key)) UnregisterHotKey(hotkeyWindow.Handle, id);
        registered = next;
        Shortcuts = value;
        ShortcutNotice = "";
        Changed?.Invoke();
        return null;
    }

    private string? TryRegister(BrightnessShortcuts value, out Dictionary<BrightnessKey, int> next)
    {
        var requested = new Dictionary<BrightnessKey, int>();
        next = requested;
        foreach (var (key, label) in new[] { (value.Raise, "올리기"), (value.Lower, "내리기") })
        {
            if (key is null) continue;
            if (registered.TryGetValue(key, out var existing)) { next.Add(key, existing); continue; }
            var id = Enumerable.Range(1, 4).First(candidate => !registered.ContainsValue(candidate) && !requested.ContainsValue(candidate));
            if (!RegisterHotKey(hotkeyWindow.Handle, id, key.Modifiers | 0x4000, key.Key))
            {
                var error = Marshal.GetLastWin32Error();
                ReleaseNew(next);
                return error == 1409
                    ? $"밝기 {label} 단축키를 다른 앱에서 이미 사용 중입니다."
                    : $"밝기 {label} 단축키를 등록할 수 없습니다. Windows 오류 {error}을(를) 확인하세요.";
            }
            next.Add(key, id);
        }
        return null;
    }

    private void ReleaseNew(Dictionary<BrightnessKey, int> next)
    {
        foreach (var (key, id) in next)
            if (!registered.ContainsKey(key)) UnregisterHotKey(hotkeyWindow.Handle, id);
    }

    private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message != 0x0312) return IntPtr.Zero;
        var pair = registered.FirstOrDefault(item => item.Value == wParam.ToInt32());
        if (pair.Key is null) return IntPtr.Zero;
        handled = true;
        _ = AdjustAsync(Shortcuts.TargetId, pair.Key == Shortcuts.Raise ? Step : -Step, relative: true);
        return IntPtr.Zero;
    }

    internal Task RefreshAsync() => RunAsync(WindowsBrightness.Read, false);
    internal Task AdjustAsync(string? target, int value, bool relative = false) =>
        RunAsync(() => WindowsBrightness.Adjust(target, value, relative), true);

    private async Task RunAsync(Func<BrightnessReading> read, bool adjustment)
    {
        await hardware.WaitAsync();
        try
        {
            if (disposed) return;
            var result = await Task.Run(read);
            if (disposed) return;
            Monitors = result.Monitors;
            Notice = (adjustment, result.Applied, result.Failed) switch
            {
                (true, 0, 0) => "선택한 밝기 제어 화면을 찾을 수 없습니다.",
                (true, _, > 0) => $"{result.Applied}개 화면 적용 · {result.Failed}개 화면 응답 실패",
                (true, _, _) => "",
                _ when Monitors.Length == 0 => "연결된 화면을 찾을 수 없습니다.",
                _ => ""
            };
            Changed?.Invoke();
        }
        finally { hardware.Release(); }
    }

    public void Dispose()
    {
        disposed = true;
        SuspendShortcuts();
        hotkeyWindow.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr window, int id);
}
