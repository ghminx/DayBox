using DayBox;
using System.Text.Json;

internal static class PcResourceTests
{
    public static void ShortenHardwareDisplayNames()
    {
        Check(PcResourceSnapshot.CpuDisplayName("AMD Ryzen 9 9950X 16-Core Processor") == "AMD Ryzen 9 9950X" &&
              PcResourceSnapshot.CpuDisplayName("AMD Ryzen 7 7840U w/ Radeon 780M Graphics") == "AMD Ryzen 7 7840U" &&
              PcResourceSnapshot.CpuDisplayName("13th Gen Intel(R) Core(TM) i9-13900K CPU @ 3.00GHz") == "Intel Core i9-13900K",
            "CPU 모델 표시에 제품 번호를 유지하고 설명·클럭을 생략함");
        Check(PcResourceSnapshot.GpuDisplayName("NVIDIA GeForce RTX 3090Ti") == "RTX 3090 Ti" &&
              PcResourceSnapshot.GpuDisplayName("NVIDIA GeForce RTX 4070 SUPER") == "RTX 4070 SUPER" &&
              PcResourceSnapshot.GpuDisplayName("SAPPHIRE NITRO+ AMD Radeon RX 7900 XTX Vapor-X") == "RX 7900 XTX" &&
              PcResourceSnapshot.GpuDisplayName("Intel(R) Arc(TM) Graphics") == "Intel(R) Arc(TM) Graphics",
            "GPU 모델 표시에 Ti·SUPER·XTX를 유지하고 알 수 없는 이름은 원문 사용");
    }

    public static void ShowOnlyDiscreteGraphics()
    {
        var snapshot = PcResourceSnapshot.Create(25, 8, 16, [
            new("luid_0x00000000_0x00000001", "내장 그래픽", 512, true),
            new("luid_0x00000000_0x00000002", "외장 GPU A", 8192, false),
            new("luid_0x00000000_0x00000003", "외장 GPU B", 4096, false),
            new("luid_0x00000000_0x00000004", "유형 미확인", 1024, null)
        ], [
            new("pid_1_luid_0x00000000_0x00000002_phys_0_eng_0_engtype_3D", 15),
            new("pid_2_luid_0x00000000_0x00000002_phys_0_eng_0_engtype_3D", 25),
            new("pid_1_luid_0x00000000_0x00000002_phys_0_eng_1_engtype_Copy", 30),
            new("pid_1_luid_0x00000000_0x00000001_phys_0_eng_0_engtype_3D", 99)
        ], [new("luid_0x00000000_0x00000002_phys_0", 6144)]);

        Check(snapshot.Gpus is [var first, var second] && first.Name == "외장 GPU A" &&
              first.Utilization == 40 && first.DedicatedUsed == 6144 && first.DedicatedTotal == 8192 &&
              second.Name == "외장 GPU B" && second.Utilization is null && second.DedicatedUsed is null,
            "외장 GPU만 표시하고 엔진별 합계의 최댓값을 사용하며 측정 불가 값을 구분함");
        var integratedOnly = PcResourceSnapshot.Create(0, 0, 16,
            [new("luid_0x00000000_0x00000001", "내장 그래픽", 0, true)], [], []);
        Check(integratedOnly.Gpus.Length == 0 && integratedOnly.Cpu == 0 && integratedOnly.RamUsed == 0,
            "내장 GPU만 있을 때 CPU와 RAM의 유효한 0 값을 유지함");
    }

    public static void RestoreMetricChoices(string folder)
    {
        var path = Path.Combine(folder, "resources.db");
        var tabId = Guid.NewGuid();
        using (var store = new CalendarStore(path))
        {
            store.SaveHomeWidgets([new(HomeWidgetKind.PcResources, ResourceMetrics: PcMetric.Cpu | PcMetric.Ram | PcMetric.Disk)]);
            store.SaveUserTabsAndPanelState([new(tabId, "성능", [
                new(HomeWidgetKind.PcResources, FullWidth: true, ResourceMetrics: PcMetric.Vram)])], new(CustomTabId: tabId));
        }
        using var reopened = new CalendarStore(path);
        Check(reopened.ReadHomeWidgets().Single().ResourceMetrics == (PcMetric.Cpu | PcMetric.Ram | PcMetric.Disk) &&
              reopened.ReadPanelConfiguration().Tabs.Single().Widgets.Single() == new HomeWidget(
                  HomeWidgetKind.PcResources, FullWidth: true, ResourceMetrics: PcMetric.Vram),
            "홈과 사용자 탭의 PC 자원 표시 설정·폭이 독립적으로 복원됨");
    }

    public static void ReadThermalSensors()
    {
        using var fixture = JsonDocument.Parse("""
            {"Children":[
              {"HardwareId":"/lpc/test","Children":[{"Text":"CPU Package","Type":"Temperature","RawValue":65}]},
              {"HardwareId":"/intelcpu/0","Children":[{"Text":"CPU Package","Type":"Temperature","RawValue":48}]},
              {"HardwareId":"/gpu-nvidia/0","Text":"NVIDIA GeForce GTX 1660","Children":[{"Text":"GPU Core","Type":"Temperature","RawValue":30}]},
              {"HardwareId":"/gpu-amd/0","Text":"AMD Radeon RX 7900","Children":[{"Text":"GPU Package","Type":"Temperature","Value":"46,5 °C"}]},
              {"HardwareId":"/gpu-amd/1","Text":"Hotspot Only","Children":[{"Text":"GPU Hot Spot","Type":"Temperature","RawValue":55}]}
            ]}
            """);
        var result = WindowsThermalReader.ParseMonitor(fixture.RootElement);
        Check(result.Cpu == 48 && result.ForGpu("GeForce GTX 1660") == 30 &&
            result.ForGpu("AMD Radeon RX 7900") == 46.5 && result.ForGpu("Hotspot Only") is null,
            "정확한 CPU·GPU 온도 센서만 사용하고 대체 온도는 계산하지 않음");
    }

    private static void Check(bool passed, string description)
    {
        if (!passed) throw new InvalidOperationException(description);
        Console.WriteLine($"PASS {description}");
    }
}
