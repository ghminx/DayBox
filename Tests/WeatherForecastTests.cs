using System.Net;
using DayBox;

internal static class WeatherForecastTests
{
    internal static async Task ReadForecastAndRestoreLayout(string folder)
    {
        using var client = new HttpClient(new ForecastReply("""
            {"utc_offset_seconds":32400,"current":{"time":"2026-12-01T23:45","temperature_2m":5.4,"weather_code":3},
             "hourly":{"time":["2026-12-01T23:00","2026-12-02T00:00","2026-12-02T01:00"],
              "temperature_2m":[4.8,4.1,3.0],"weather_code":[3,0,61],"precipitation_probability":[0,null,80]},
             "daily":{"time":["2026-12-01","2026-12-02"],"temperature_2m_min":[-2,null],
              "temperature_2m_max":[7,6],"weather_code":[3,0],"precipitation_probability_max":[30,0]}}
            """));
        var forecast = await WeatherForecast.LoadAsync(37.5665, 126.978, CancellationToken.None, client);
        Check(forecast.Current.Temperature == 5.4 && forecast.Hourly is [{ RainChance: null }, { RainChance: 80 }] &&
            forecast.Daily is [{ Low: -2, High: 7 }, { Low: null, RainChance: 0 }] &&
            forecast.Today(DateTimeOffset.Parse("2026-12-01T15:00:00Z")) == new DateTime(2026, 12, 2),
            "날씨 API의 현지 자정과 다음 시간대·누락 예보를 구분함");
        using var invalid = new HttpClient(new ForecastReply("{}"));
        var rejected = false;
        try { await WeatherForecast.LoadAsync(37.5665, 126.978, CancellationToken.None, invalid); }
        catch (InvalidDataException) { rejected = true; }
        Check(rejected, "현재 기온이 없는 날씨 API 응답을 오류로 처리함");

        var sourceDir = Directory.CreateDirectory(Path.Combine(folder, "weather-source")).FullName;
        var targetDir = Directory.CreateDirectory(Path.Combine(folder, "weather-target")).FullName;
        using var source = new CalendarStore(Path.Combine(sourceDir, "daybox.db"));
        using var target = new CalendarStore(Path.Combine(targetDir, "daybox.db"));
        var card = new HomeWidget(HomeWidgetKind.Weather, NarrowCell: new(0, 0, 3, 6));
        var tab = new UserTab(Guid.NewGuid(), "날씨", [card]);
        source.SaveHomeWidgets([card]);
        source.SaveUserTabsAndPanelState([tab], new(PanelTab.Home, CustomTabId: tab.Id));
        File.WriteAllText(source.WeatherLocationPreference, "1");
        var file = Path.Combine(folder, "weather.daybox");
        source.ExportBackup(file);
        using var backup = target.OpenBackup(file);
        target.RestoreBackup(backup, full: true);
        Check(target.ReadHomeWidgets().Single() == card && target.ReadPanelConfiguration().Tabs.Single().Widgets.Single() == card &&
            !File.Exists(target.WeatherLocationPreference) &&
            WidgetGrid.Density(260, 170, HomeWidgetKind.Weather) == WidgetSize.Small &&
            WidgetGrid.Density(260, 175, HomeWidgetKind.Weather) == WidgetSize.Medium &&
            WidgetGrid.Density(310, 239, HomeWidgetKind.Weather) == WidgetSize.Large,
            "날씨 카드 배치만 다른 PC에 복원하며 크기에 맞게 예보 상세 단계를 선택함");
    }

    private sealed class ForecastReply(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Check(request.RequestUri is { Scheme: "https", Host: "api.open-meteo.com" } url &&
                url.Query.Contains("latitude=37.57&longitude=126.98&timezone=auto", StringComparison.Ordinal),
                "날씨 API에 소수점 두 자리로 줄인 위치만 요청함");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        }
    }

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
        Console.WriteLine($"PASS {label}");
    }
}
