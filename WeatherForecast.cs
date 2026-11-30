using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DayBox;

internal sealed record WeatherReading(DateTime LocalTime, double? Temperature, int? Code, int? RainChance, double? Low = null, double? High = null);

internal sealed record WeatherForecast(WeatherReading Current, WeatherReading[] Hourly, WeatherReading[] Daily, int UtcOffsetSeconds)
{
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
    { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 128 * 1024 };
    internal static readonly TimeSpan RefreshAfter = TimeSpan.FromMinutes(15);

    internal DateTime Today(DateTimeOffset now) => now.UtcDateTime.AddSeconds(UtcOffsetSeconds).Date;

    internal static async Task<WeatherForecast> LoadAsync(double latitude, double longitude, CancellationToken token, HttpClient? client = null)
    {
        if (!double.IsFinite(latitude) || Math.Abs(latitude) > 90 || !double.IsFinite(longitude) || Math.Abs(longitude) > 180)
            throw new ArgumentOutOfRangeException(nameof(latitude), "위치 좌표의 범위를 벗어났습니다.");
        var url = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={latitude:F2}&longitude={longitude:F2}") +
            "&timezone=auto&forecast_days=7&current=temperature_2m,weather_code&hourly=temperature_2m,weather_code,precipitation_probability" +
            "&daily=weather_code,temperature_2m_min,temperature_2m_max,precipitation_probability_max";
        using var request = await (client ?? Client).GetAsync(url, token).ConfigureAwait(false);
        request.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await request.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
        var root = document.RootElement;
        var current = Get(root, "current");
        var offset = Integer(Get(root, "utc_offset_seconds"));
        if (!Date(Get(current, "time"), "yyyy-MM-dd'T'HH:mm", out var at) ||
            Number(Get(current, "temperature_2m")) is not { } temperature || offset is null or < -50400 or > 50400)
            throw new InvalidDataException("현재 날씨 응답에 필요한 값이 없습니다.");

        var hourly = new List<WeatherReading>();
        var daily = new List<WeatherReading>();
        var hours = Get(root, "hourly");
        var days = Get(root, "daily");
        var currentHour = at.Date.AddHours(at.Hour);
        if (Get(hours, "time") is { ValueKind: JsonValueKind.Array } hourValues)
            for (var i = 0; i < hourValues.GetArrayLength() && hourly.Count < 6; i++)
                if (Date(hourValues[i], "yyyy-MM-dd'T'HH:mm", out var hour) && hour > currentHour)
                    hourly.Add(new(hour, Number(At(hours, "temperature_2m", i)), Integer(At(hours, "weather_code", i)), Integer(At(hours, "precipitation_probability", i))));
        if (Get(days, "time") is { ValueKind: JsonValueKind.Array } dayValues)
            for (var i = 0; i < dayValues.GetArrayLength() && daily.Count < 7; i++)
                if (Date(dayValues[i], "yyyy-MM-dd", out var day) && day >= at.Date)
                    daily.Add(new(day, null, Integer(At(days, "weather_code", i)), Integer(At(days, "precipitation_probability_max", i)),
                        Number(At(days, "temperature_2m_min", i)), Number(At(days, "temperature_2m_max", i))));
        return new(new(at, temperature, Integer(Get(current, "weather_code")), null), hourly.ToArray(), daily.ToArray(), offset.Value);
    }

    internal static string Condition(int? code) => code switch
    {
        0 => "맑음", 1 or 2 => "구름 조금", 3 => "흐림", 45 or 48 => "안개",
        >= 51 and <= 67 or >= 80 and <= 82 => "비", >= 71 and <= 77 or 85 or 86 => "눈", >= 95 and <= 99 => "뇌우",
        _ => "날씨 상태 없음"
    };

    private static JsonElement Get(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var value) ? value : default;

    private static JsonElement At(JsonElement obj, string name, int index) =>
        Get(obj, name) is { ValueKind: JsonValueKind.Array } array && index < array.GetArrayLength() ? array[index] : default;

    private static bool Date(JsonElement value, string format, out DateTime date) =>
        DateTime.TryParseExact(value.ValueKind == JsonValueKind.String ? value.GetString() : null, format,
            CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static double? Number(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) && double.IsFinite(number) ? number : null;

    private static int? Integer(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;
}
