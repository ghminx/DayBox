using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace DayBox;

internal static class DeckRunner
{
    private const int MultimediaRole = 1;

    public static bool HasPath(DeckAction action) => action is DeckAction.App or DeckAction.File or DeckAction.Folder;

    public static string? ValidateTarget(DeckAction action, string target) => action switch
    {
        DeckAction.Volume when !TryVolume(target, out _) => "볼륨 변화량을 -100~100 사이의 0이 아닌 정수로 입력하세요.",
        _ => DeckTarget.Validate(action, target)
    };

    public static async Task<DeckRunResult> RunAsync(DeckEntry entry)
    {
        var invalid = ValidateTarget(entry.Action, entry.Target);
        if (invalid is not null) throw new InvalidOperationException(invalid);
        return entry.Action switch
        {
            DeckAction.App or DeckAction.File or DeckAction.Folder or DeckAction.Url => new(Open(entry.Action, entry.Target)),
            DeckAction.Project when entry.LaunchTargets is { } targets => ProjectLauncher.Run(targets, target => Open(target.Action, target.Target)),
            DeckAction.Volume or DeckAction.Mute => new(ChangeVolume(entry.Action, entry.Target)),
            DeckAction.Media => new(await ToggleMedia()),
            _ => throw new InvalidOperationException("지원되지 않는 실행 동작입니다.")
        };
    }

    private static string Open(DeckAction action, string target)
    {
        if (action == DeckAction.Folder && !Directory.Exists(target))
            throw new InvalidOperationException("폴더를 찾을 수 없습니다. 경로를 다시 지정하세요.");
        if (action is DeckAction.App or DeckAction.File && !File.Exists(target))
            throw new InvalidOperationException("파일을 찾을 수 없습니다. 경로를 다시 지정하세요.");

        if (action == DeckAction.Url && DeckTarget.TryWebUrl(target, out var uri)) target = uri!.AbsoluteUri;
        var start = new ProcessStartInfo(target) { UseShellExecute = true };
        if (action == DeckAction.App) start.WorkingDirectory = Path.GetDirectoryName(target)!;
        try { using var process = Process.Start(start); }
        catch (Win32Exception ex) { throw new InvalidOperationException($"Windows에서 대상을 열 수 없습니다. {ex.Message}", ex); }
        return "열기 요청을 보냈습니다.";
    }

    private static bool TryVolume(string target, out int delta) =>
        int.TryParse(target, NumberStyles.Integer, CultureInfo.InvariantCulture, out delta) && delta is >= -100 and <= 100 and not 0;

    private static async Task<string> ToggleMedia()
    {
        try
        {
            var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = manager.GetCurrentSession();
            if (session is null) throw new InvalidOperationException("제어할 미디어 세션이 없습니다.");
            var playback = session.GetPlaybackInfo();
            var controls = playback?.Controls;
            var changed = controls?.IsPlayPauseToggleEnabled == true
                ? await session.TryTogglePlayPauseAsync()
                : playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
                    ? controls?.IsPauseEnabled == true && await session.TryPauseAsync()
                    : controls?.IsPlayEnabled == true && await session.TryPlayAsync();
            if (!changed) throw new InvalidOperationException("현재 플레이어에서 재생·일시정지를 사용할 수 없습니다.");
            return "플레이어에 재생·일시정지를 요청했습니다.";
        }
        catch (COMException ex) { throw new InvalidOperationException("Windows 미디어 세션에 연결할 수 없습니다.", ex); }
    }

    private static string ChangeVolume(DeckAction action, string target)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        IAudioEndpointVolume? volume = null;
        try
        {
            enumerator = CreateDeviceEnumerator();
            enumerator.GetDefaultAudioEndpoint(0, MultimediaRole, out device);
            var iid = typeof(IAudioEndpointVolume).GUID;
            device.Activate(ref iid, 23, IntPtr.Zero, out volume);
            var context = Guid.Empty;
            if (action == DeckAction.Mute)
            {
                volume.GetMute(out var muted);
                volume.SetMute(!muted, ref context);
                return muted ? "음소거 해제" : "음소거";
            }
            TryVolume(target, out var delta);
            volume.GetMasterVolumeLevelScalar(out var current);
            volume.SetMasterVolumeLevelScalar(Math.Clamp(current + delta / 100f, 0, 1), ref context);
            volume.GetMasterVolumeLevelScalar(out var actual);
            return $"볼륨 {Math.Round(actual * 100)}%";
        }
        catch (COMException ex) { throw new InvalidOperationException("기본 오디오 출력 장치를 제어할 수 없습니다.", ex); }
        finally
        {
            if (volume is not null) Marshal.ReleaseComObject(volume);
            if (device is not null) Marshal.ReleaseComObject(device);
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    internal static (string Output, string Input) ReadDefaultAudioDevices()
    {
        IMMDeviceEnumerator? enumerator = null;
        try
        {
            enumerator = CreateDeviceEnumerator();
            return (ReadDeviceName(enumerator, 0), ReadDeviceName(enumerator, 1));
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
        { return ("조회 불가", "조회 불가"); }
        finally
        {
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    private static IMMDeviceEnumerator CreateDeviceEnumerator()
    {
        var type = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), throwOnError: true)!;
        return (IMMDeviceEnumerator)Activator.CreateInstance(type)!;
    }

    private static string ReadDeviceName(IMMDeviceEnumerator enumerator, int flow)
    {
        IMMDevice? device = null;
        IPropertyStore? properties = null;
        PropVariant value = default;
        try
        {
            enumerator.GetDefaultAudioEndpoint(flow, MultimediaRole, out device);
            device.OpenPropertyStore(0, out properties);
            var key = new PropertyKey(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);
            properties.GetValue(in key, out value);
            var name = value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : null;
            return string.IsNullOrWhiteSpace(name) ? "이름을 확인할 수 없음" : name;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
        { return ex.HResult == unchecked((int)0x80070490) ? "장치 없음" : "조회 불가"; }
        finally
        {
            PropVariantClear(ref value);
            if (properties is not null) Marshal.ReleaseComObject(properties);
            if (device is not null) Marshal.ReleaseComObject(device);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct PropertyKey(Guid format, uint id)
    {
        public readonly Guid Format = format;
        public readonly uint Id = id;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public ushort Type, Reserved1, Reserved2, Reserved3;
        public IntPtr Pointer, Extra;
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant value);

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, uint state, out IntPtr devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice endpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(ref Guid iid, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.Interface)] out IAudioEndpointVolume volume);
        void OpenPropertyStore(uint access, out IPropertyStore properties);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(in PropertyKey key, out PropVariant value);
    }

    // Core Audio의 vtable 순서대로 사용하지 않는 슬롯도 선언함.
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IntPtr callback);
        void UnregisterControlChangeNotify(IntPtr callback);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float level, ref Guid context);
        void SetMasterVolumeLevelScalar(float level, ref Guid context);
        void GetMasterVolumeLevel(out float level);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(uint channel, float level, ref Guid context);
        void SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        void GetChannelVolumeLevel(uint channel, out float level);
        void GetChannelVolumeLevelScalar(uint channel, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
}
