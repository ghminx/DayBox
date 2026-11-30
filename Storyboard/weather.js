const dayboxWeather = (() => {
  "use strict";

  function condition(code, day = true) {
    if (code === 0) return {icon: day ? "sun" : "moon", label: "맑음"};
    if (code === 1 || code === 2) return {icon: "cloud", label: "구름 조금"};
    if (code === 3) return {icon: "cloud", label: "흐림"};
    if (code === 45 || code === 48) return {icon: "fog", label: "안개"};
    if ([71, 73, 75, 77, 85, 86].includes(code)) return {icon: "snow", label: "눈"};
    if ([51, 53, 55, 56, 57, 61, 63, 65, 66, 67, 80, 81, 82].includes(code)) return {icon: "rain", label: "비"};
    if ([95, 96, 99].includes(code)) return {icon: "bolt", label: "뇌우"};
    return {icon: "cloud", label: "상태 정보 없음"};
  }

  const number = value => Number.isFinite(value) ? value : null;
  const rounded = value => value.toFixed(2);
  const dateTime = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/;
  const date = /^\d{4}-\d{2}-\d{2}$/;
  const refreshAfter = 15 * 60 * 1000;
  const retryAfter = 2 * 60 * 1000;

  function readForecast({current, hourly, daily, timezone}) {
    if (!current || !dateTime.test(current.time) || number(current.temperature_2m) === null) {
      throw new Error("현재 기온을 받지 못했습니다.");
    }
    const hours = [], days = [];
    const currentHour = `${current.time.slice(0, 13)}:00`;
    for (const [index, time] of (hourly?.time ?? []).entries()) {
      if (!dateTime.test(time) || time <= currentHour) continue;
      hours.push({time, temperature: number(hourly.temperature_2m?.[index]),
        condition: condition(hourly.weather_code?.[index], hourly.is_day?.[index] !== 0),
        chance: number(hourly.precipitation_probability?.[index])});
      if (hours.length === 6) break;
    }
    for (const [index, time] of (daily?.time ?? []).entries()) {
      if (!date.test(time) || time < current.time.slice(0, 10)) continue;
      days.push({time, low: number(daily.temperature_2m_min?.[index]), high: number(daily.temperature_2m_max?.[index]),
        condition: condition(daily.weather_code?.[index]), chance: number(daily.precipitation_probability_max?.[index])});
      if (days.length === 7) break;
    }
    return {
      current: {time: current.time, temperature: current.temperature_2m,
        condition: condition(current.weather_code, current.is_day !== 0)},
      hourly: hours, daily: days, timeZone: timezone
    };
  }

  async function load({latitude, longitude}, request = fetch) {
    if (!Number.isFinite(latitude) || Math.abs(latitude) > 90 ||
        !Number.isFinite(longitude) || Math.abs(longitude) > 180) throw new Error("위치를 확인할 수 없습니다.");

    const url = new URL("https://api.open-meteo.com/v1/forecast");
    url.search = new URLSearchParams({
      latitude: rounded(latitude), longitude: rounded(longitude), timezone: "auto", forecast_days: "7",
      current: "temperature_2m,weather_code,is_day",
      hourly: "temperature_2m,weather_code,precipitation_probability,is_day",
      daily: "weather_code,temperature_2m_min,temperature_2m_max,precipitation_probability_max"
    });
    const response = await request(url, {signal: AbortSignal.timeout(10000)});
    if (!response.ok) throw new Error("날씨 요청에 실패했습니다.");
    return readForecast(await response.json());
  }

  const sample = {
    current: {time: "2026-11-29T09:30", temperature: 7, condition: condition(2)},
    hourly: [
      ["10:00", 8, 2, 5], ["11:00", 10, 2, 10], ["12:00", 11, 0, 5],
      ["13:00", 12, 0, 0], ["14:00", 12, 2, 10], ["15:00", 11, 3, 20]
    ].map(([time, temperature, code, chance]) => ({time: `2026-11-29T${time}`, temperature, condition: condition(code), chance})),
    daily: [
      ["11-29", 3, 12, 2, 20], ["11-30", 4, 10, 61, 70], ["12-01", 1, 9, 3, 30], ["12-02", 0, 8, 0, 0],
      ["12-03", -1, 7, 0, 5], ["12-04", 1, 8, 2, 10], ["12-05", 2, 9, 61, 60]
    ].map(([time, low, high, code, chance]) => ({time: `2026-${time}`, low, high, condition: condition(code), chance}))
  };

  function create({locate, loadForecast = load, onChange, now = Date.now}) {
    let view = {status: "sample", live: false, forecast: sample};
    let lastLocation;
    let lastAttempt = -Infinity, lastSuccess = -Infinity;
    let dateFormat = new Intl.DateTimeFormat("sv-SE", {dateStyle: "short"});

    function currentView(at) {
      const forecastDate = view.forecast.current.time.slice(0, 10);
      const today = view.live ? dateFormat.format(at) : forecastDate;
      return {...view, today, stale: view.live && (at - lastSuccess >= refreshAfter || today !== forecastDate)};
    }

    function publish(next) {
      view = next;
      onChange(currentView(now()));
    }

    return {
      get view() { return currentView(now()); },
      shouldRefresh() {
        const at = now();
        return view.status !== "loading" && at - lastAttempt >= retryAfter &&
          (view.status !== "ready" || currentView(at).stale);
      },
      async refresh() {
        if (view.status === "loading") return;
        lastAttempt = now();
        publish({...view, status: "loading"});
        let position;
        try {
          position = await locate();
        } catch (error) {
          publish({status: error?.code === 1 ? "denied" : "location-error", live: false, forecast: sample});
          return;
        }
        const location = `${rounded(position.latitude)},${rounded(position.longitude)}`;
        let forecast;
        try {
          forecast = await loadForecast(position);
          dateFormat = new Intl.DateTimeFormat("sv-SE", {dateStyle: "short", timeZone: forecast.timeZone});
        } catch {
          const keep = view.live && location === lastLocation;
          publish({status: "forecast-error", live: keep, forecast: keep ? view.forecast : sample});
          return;
        }
        lastLocation = location;
        lastSuccess = now();
        publish({status: "ready", live: true, forecast});
      }
    };
  }

  return {load, create};
})();
