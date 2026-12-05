using System;
using System.ComponentModel;
using System.Collections.Generic;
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
    private const int ConsoleRole = 0;
    private const int DeviceNotFound = unchecked((int)0x80070490);

    internal sealed record AudioDevice(string Id, string Name);
    internal sealed record AudioDevices(AudioDevice[] Devices, string? DefaultId);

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

    internal static string Open(DeckAction action, string target, string? newCodeWindow = null)
    {
        if (action == DeckAction.App && DeckTarget.TryInstalledApp(target, out var appId))
        {
            OpenInstalledApp(appId);
            return "열기 요청을 보냈습니다.";
        }
        if (action == DeckAction.Folder && !Directory.Exists(target))
            throw new InvalidOperationException("폴더를 찾을 수 없습니다. 경로를 다시 지정하세요.");
        var settingsPage = action == DeckAction.App ? DeckWindowsSettings.Find(target) : null;
        if (settingsPage is not null && !settingsPage.IsAvailableOn(Environment.OSVersion.Version.Build))
            throw new InvalidOperationException($"{settingsPage.Label}은(는) 이 Windows 버전에서 열 수 없습니다.");
        if (settingsPage is null && (action is DeckAction.App or DeckAction.File) && !File.Exists(target))
            throw new InvalidOperationException("파일을 찾을 수 없습니다. 경로를 다시 지정하세요.");

        if (action == DeckAction.Url && DeckTarget.TryWebUrl(target, out var uri)) target = uri!.AbsoluteUri;
        var start = new ProcessStartInfo(newCodeWindow ?? target) { UseShellExecute = true };
        if (newCodeWindow is not null) start.ArgumentList.Add("--new-window");
        if (action == DeckAction.App && settingsPage is null) start.WorkingDirectory = Path.GetDirectoryName(target)!;
        try { using var process = Process.Start(start); }
        catch (Win32Exception ex) { throw new InvalidOperationException($"Windows에서 대상을 열 수 없습니다. {ex.Message}", ex); }
        return "열기 요청을 보냈습니다.";
    }

    private static void OpenInstalledApp(string appId)
    {
        IApplicationActivationManager? activation = null;
        try
        {
            var type = Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"), throwOnError: true)!;
            activation = (IApplicationActivationManager)Activator.CreateInstance(type)!;
            const uint noErrorDialog = 2;
            var result = activation.ActivateApplication(appId, null, noErrorDialog, out _);
            if (result < 0) throw new COMException("Windows 앱 활성화 실패", result);
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(
                $"설치된 앱을 열지 못했습니다. 설치 상태를 확인하거나 Deck 설정에서 앱을 다시 선택하세요. (0x{ex.HResult:X8})", ex);
        }
        finally { if (activation is not null) Marshal.ReleaseComObject(activation); }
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
            var changed = await ToggleMediaSession(session);
            if (!changed) throw new InvalidOperationException("현재 플레이어에서 재생·일시정지를 사용할 수 없습니다.");
            return "플레이어에 재생·일시정지를 요청했습니다.";
        }
        catch (COMException ex) { throw new InvalidOperationException("Windows 미디어 세션에 연결할 수 없습니다.", ex); }
    }

    internal static async Task<bool> ToggleMediaSession(GlobalSystemMediaTransportControlsSession session)
    {
        var playback = session.GetPlaybackInfo();
        var controls = playback?.Controls;
        return controls?.IsPlayPauseToggleEnabled == true
            ? await session.TryTogglePlayPauseAsync()
            : playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
                ? controls?.IsPauseEnabled == true && await session.TryPauseAsync()
                : controls?.IsPlayEnabled == true && await session.TryPlayAsync();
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

    internal static (AudioDevices Output, AudioDevices Input) ReadAudioDevices()
    {
        IMMDeviceEnumerator? enumerator = null;
        try
        {
            enumerator = CreateDeviceEnumerator();
            return (ReadDeviceList(enumerator, 0), ReadDeviceList(enumerator, 1));
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
        { throw new InvalidOperationException("Windows 오디오 장치를 조회할 수 없습니다.", ex); }
        finally
        {
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    internal static void SetDefaultAudioDevice(bool input, string id)
    {
        IMMDeviceEnumerator? enumerator = null;
        IPolicyConfig? policy = null;
        try
        {
            enumerator = CreateDeviceEnumerator();
            var flow = input ? 1 : 0;
            var console = DefaultDeviceId(enumerator, flow, ConsoleRole);
            var multimedia = DefaultDeviceId(enumerator, flow, MultimediaRole);
            if (id == console && id == multimedia) return;

            var type = Type.GetTypeFromCLSID(new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9"), throwOnError: true)!;
            policy = (IPolicyConfig)Activator.CreateInstance(type)!;
            var consoleChanged = false;
            var multimediaChanged = false;
            try
            {
                if (console != id)
                {
                    Marshal.ThrowExceptionForHR(policy.SetDefaultEndpoint(id, ConsoleRole));
                    consoleChanged = true;
                }
                if (multimedia != id)
                {
                    Marshal.ThrowExceptionForHR(policy.SetDefaultEndpoint(id, MultimediaRole));
                    multimediaChanged = true;
                }
                if (DefaultDeviceId(enumerator, flow, ConsoleRole) != id || DefaultDeviceId(enumerator, flow, MultimediaRole) != id)
                    throw new InvalidOperationException("Windows에서 장치 변경을 확인하지 못했습니다.");
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException or ArgumentException)
            {
                if (consoleChanged && console is not null && policy.SetDefaultEndpoint(console, ConsoleRole) < 0)
                    System.Diagnostics.Trace.TraceWarning("DayBox 기본 콘솔 오디오 장치 복구 실패");
                if (multimediaChanged && multimedia is not null && policy.SetDefaultEndpoint(multimedia, MultimediaRole) < 0)
                    System.Diagnostics.Trace.TraceWarning("DayBox 기본 멀티미디어 오디오 장치 복구 실패");
                throw new InvalidOperationException("기본 장치를 바꾸지 못했습니다. 현재 Windows 장치 상태를 다시 확인하세요.", ex);
            }
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or InvalidCastException)
        { throw new InvalidOperationException("이 Windows 환경에서 기본 장치를 변경할 수 없습니다.", ex); }
        finally
        {
            if (policy is not null) Marshal.ReleaseComObject(policy);
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    private static AudioDevices ReadDeviceList(IMMDeviceEnumerator enumerator, int flow)
    {
        enumerator.EnumAudioEndpoints(flow, 1, out var collection);
        try
        {
            var devices = new List<AudioDevice>();
            collection.GetCount(out var count);
            for (uint index = 0; index < count; index++)
            {
                collection.Item(index, out var device);
                try
                {
                    device.GetId(out var id);
                    devices.Add(new AudioDevice(id, ReadDeviceName(device)));
                }
                finally { Marshal.ReleaseComObject(device); }
            }
            return new AudioDevices(devices.ToArray(), DefaultDeviceId(enumerator, flow, MultimediaRole));
        }
        finally { Marshal.ReleaseComObject(collection); }
    }

    private static string? DefaultDeviceId(IMMDeviceEnumerator enumerator, int flow, int role)
    {
        IMMDevice? device = null;
        try
        {
            enumerator.GetDefaultAudioEndpoint(flow, role, out device);
            device.GetId(out var id);
            return id;
        }
        catch (COMException ex) when (ex.HResult == DeviceNotFound) { return null; }
        finally { if (device is not null) Marshal.ReleaseComObject(device); }
    }

    private static IMMDeviceEnumerator CreateDeviceEnumerator()
    {
        var type = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), throwOnError: true)!;
        return (IMMDeviceEnumerator)Activator.CreateInstance(type)!;
    }

    private static string ReadDeviceName(IMMDevice device)
    {
        IPropertyStore? properties = null;
        PropVariant value = default;
        try
        {
            device.OpenPropertyStore(0, out properties);
            var key = new PropertyKey(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);
            properties.GetValue(in key, out value);
            var name = value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : null;
            return string.IsNullOrWhiteSpace(name) ? "이름을 확인할 수 없음" : name;
        }
        finally
        {
            PropVariantClear(ref value);
            if (properties is not null) Marshal.ReleaseComObject(properties);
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

    [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IApplicationActivationManager
    {
        [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appId,
            [MarshalAs(UnmanagedType.LPWStr)] string? arguments, uint options, out uint processId);
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, uint state, out IMMDeviceCollection devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice endpoint);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        void GetCount(out uint count);
        void Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(ref Guid iid, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.Interface)] out IAudioEndpointVolume volume);
        void OpenPropertyStore(uint access, out IPropertyStore properties);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    // Windows 오디오 정책의 vtable 순서 보존.
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        void GetMixFormat();
        void GetDeviceFormat();
        void ResetDeviceFormat();
        void SetDeviceFormat();
        void GetProcessingPeriod();
        void SetProcessingPeriod();
        void GetShareMode();
        void SetShareMode();
        void GetPropertyValue();
        void SetPropertyValue();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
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
