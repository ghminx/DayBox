const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

function loadWeather() {
  const source = fs.readFileSync(path.join(__dirname, '../Storyboard/weather.js'), 'utf8');
  const context = vm.createContext({URL, URLSearchParams, AbortSignal});
  vm.runInContext(source, context);
  return vm.runInContext('dayboxWeather', context);
}

function forecast() {
  return {
    timezone: 'Asia/Seoul',
    current: {time: '2026-12-01T23:15', temperature_2m: 4.4, weather_code: 3, is_day: 0},
    hourly: {
      time: ['2026-12-01T23:00', '2026-12-02T00:00', '2026-12-02T01:00'],
      temperature_2m: [4, 3.5, 1], weather_code: [3, 3, 71], precipitation_probability: [0, null, 80]
    },
    daily: {
      time: ['2026-12-01', '2026-12-02'], weather_code: [3, 71],
      temperature_2m_min: [-1, null], temperature_2m_max: [7, 4], precipitation_probability_max: [0, 80]
    }
  };
}

test('현재 위치의 다음 시간대와 현지 날짜 예보를 표시하는 공통 데이터를 만든다', async () => {
  const weather = loadWeather();
  const result = await weather.load({latitude: 37.5665, longitude: 126.978}, async url => {
    assert.equal(url.origin, 'https://api.open-meteo.com');
    assert.equal(url.searchParams.get('latitude'), '37.57');
    assert.equal(url.searchParams.get('longitude'), '126.98');
    assert.equal(url.searchParams.get('timezone'), 'auto');
    assert.equal(url.searchParams.get('forecast_days'), '7');
    return {ok: true, json: async () => forecast()};
  });

  assert.equal(result.current.temperature, 4.4);
  assert.equal(result.current.condition.label, '흐림');
  assert.equal(result.hourly.length, 2);
  assert.equal(result.hourly[0].time, '2026-12-02T00:00');
  assert.equal(result.hourly[0].chance, null);
  assert.equal(result.hourly[1].condition.label, '눈');
  assert.equal(result.daily[0].chance, 0);
  assert.equal(result.daily[1].low, null);
});

test('위치 권한이 없으면 날씨 서비스에 요청하지 않고 다시 시도할 수 있다', async () => {
  const weather = loadWeather();
  let granted = false;
  const statuses = [];
  const data = {current: {time: '2026-12-01T23:15', temperature: 12}, timeZone: 'Asia/Seoul'};
  const source = weather.create({
    locate: async () => {
      if (!granted) throw {code: 1};
      return {latitude: 35.2, longitude: 128.7};
    },
    loadForecast: async position => {
      assert.ok(granted);
      assert.equal(position.latitude, 35.2);
      return data;
    },
    onChange: view => statuses.push(view.status)
  });
  assert.equal(source.view.status, 'sample');
  await source.refresh();
  assert.equal(source.view.status, 'denied');
  assert.equal(source.view.live, false);
  granted = true;
  await source.refresh();
  assert.equal(source.view.forecast, data);
  assert.equal(source.view.live, true);
  assert.deepEqual(statuses, ['loading', 'denied', 'loading', 'ready']);
});

test('예보 요청이 실패하면 이전 값을 마지막 조회로 보이고 다른 위치에서는 예시로 돌아간다', async () => {
  const weather = loadWeather();
  let latitude = 35.2;
  let next = {ok: true, json: async () => forecast()};
  const source = weather.create({
    locate: async () => ({latitude, longitude: 128.7}),
    loadForecast: position => weather.load(position, async () => next),
    onChange: () => {}
  });
  await source.refresh();
  const previous = source.view.forecast;
  next = {ok: false, status: 503};
  await source.refresh();
  assert.equal(source.view.status, 'forecast-error');
  assert.equal(source.view.forecast, previous);
  assert.equal(source.view.live, true);

  latitude = 36;
  next = {ok: true, json: async () => ({current: {time: '2026-12-01T23:15'}})};
  await source.refresh();
  assert.equal(source.view.status, 'forecast-error');
  assert.equal(source.view.live, false);
  assert.notEqual(source.view.forecast, previous);
});

test('현지 자정이 지나면 이전 예보를 표시하고 다시 조회할 수 있다', async () => {
  const weather = loadWeather();
  let time = Date.parse('2026-12-01T14:57:00Z');
  let currentTime = '2026-12-01T23:45';
  const source = weather.create({
    now: () => time,
    locate: async () => ({latitude: 37.56, longitude: 126.97}),
    loadForecast: async () => ({current: {time: currentTime}, timeZone: 'Asia/Seoul'}),
    onChange: () => {}
  });
  assert.equal(source.shouldRefresh(), true);
  await source.refresh();
  assert.equal(source.view.today, '2026-12-01');
  assert.equal(source.view.stale, false);
  assert.equal(source.shouldRefresh(), false);

  time = Date.parse('2026-12-01T15:00:00Z');
  assert.equal(source.view.today, '2026-12-02');
  assert.equal(source.view.stale, true);
  assert.equal(source.shouldRefresh(), true);
  currentTime = '2026-12-02T00:00';
  await source.refresh();
  assert.equal(source.view.stale, false);
  assert.equal(source.shouldRefresh(), false);
});

test('오래 열린 카드가 갱신 대상이 되고 실패 뒤에는 2분 간격을 지킨다', async () => {
  const weather = loadWeather();
  const start = Date.parse('2026-12-01T01:00:00Z');
  const minute = 60000;
  let time = start;
  let fail = false;
  const source = weather.create({
    now: () => time,
    locate: async () => ({latitude: 37.56, longitude: 126.97}),
    loadForecast: async () => {
      if (fail) throw Error('예보 서비스 연결 실패');
      return {current: {time: '2026-12-01T10:00'}, timeZone: 'Asia/Seoul'};
    },
    onChange: () => {}
  });
  await source.refresh();
  time = start + 14 * minute;
  assert.equal(source.shouldRefresh(), false);
  time += minute;
  assert.equal(source.view.stale, true);
  assert.equal(source.shouldRefresh(), true);
  fail = true;
  await source.refresh();
  assert.equal(source.view.live, true);
  assert.equal(source.view.stale, true);
  assert.equal(source.shouldRefresh(), false);
  time += 2 * minute;
  assert.equal(source.shouldRefresh(), true);
});
