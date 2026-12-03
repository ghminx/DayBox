using System.IO;
using System.Reflection;
using Microsoft.Win32;

internal static class UpdateRegistrationTests
{
    internal static void Run()
    {
        var type = Assembly.Load("DayBox").GetType("DayBox.PortableUpdateWorker", throwOnError: true)!;
        var write = type.GetMethod("WriteRegisteredVersion", BindingFlags.NonPublic | BindingFlags.Static)!;
        var keyPath = $@"Software\DayBox.WpfTests-{Guid.NewGuid():N}";
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(keyPath);
            var registeredFolder = Path.Combine(Path.GetTempPath(), "DayBox-test-install");
            var version = new Version(0, 5, 4);
            key.SetValue("InstallLocation", registeredFolder);
            key.SetValue("DisplayVersion", "0.5.3");
            write.Invoke(null, [key, Path.Combine(Path.GetTempPath(), "DayBox-portable"), version]);
            Check(key.GetValue("DisplayVersion") is "0.5.3", "포터블 업데이트 시 설치 버전 값 변경");
            write.Invoke(null, [key, Path.Combine(registeredFolder, "DayBox"), version]);
            Check(key.GetValue("DisplayVersion") is "0.5.4", "등록된 설치 경로의 버전 갱신");
            Console.WriteLine("PASS 설치 경로와 일치할 때만 Windows 버전 정보 갱신");
        }
        finally { Registry.CurrentUser.DeleteSubKey(keyPath, throwOnMissingSubKey: false); }
    }

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }
}
