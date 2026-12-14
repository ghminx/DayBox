const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, '../Storyboard/storyboard.js'), 'utf8');
const preamble = source.slice(0, source.indexOf('document.addEventListener("click"'));

test('공휴일 이름은 날짜 칸에서만 표시되고 일정 건수에 포함되지 않는다', () => {
  const context = vm.createContext({
    document: {getElementById: () => ({})},
    matchMedia: () => ({matches: false}),
    dayboxWeather: {create: () => ({})}
  });
  vm.runInContext(preamble + `
    const range = {start: at('2027-02-09'), count: 1, month: 1};
    globalThis.enabled = renderCalendarGrid(defaults().prefs, range);
    globalThis.disabled = renderCalendarGrid({...defaults().prefs, showHolidays: false}, range);
    globalThis.preview = renderCalendarGrid(defaults().prefs, range, true);
    globalThis.legacy = normalizePrefs({}).showHolidays;
    globalThis.saved = normalizePrefs({showHolidays: false}).showHolidays;
  })();`, context);
  assert.match(context.enabled, /class="cal-holiday"[^>]*>대체공휴일</);
  assert.match(context.enabled, /대체공휴일 일정 0건/);
  assert.doesNotMatch(context.enabled, /class="cal-event/);
  assert.doesNotMatch(context.disabled, /대체공휴일/);
  assert.match(context.preview, /class="cal-holiday"/);
  assert.equal(context.legacy, true);
  assert.equal(context.saved, false);
});

test('주말 강조는 월요일 시작에서도 토요일·일요일과 해당 날짜 칸에 적용된다', () => {
  const context = vm.createContext({
    document: {getElementById: () => ({})},
    matchMedia: () => ({matches: false}),
    dayboxWeather: {create: () => ({})}
  });
  vm.runInContext(preamble + `
    const prefs = {...defaults().prefs, weekStart: 1};
    const range = {start: at('2027-02-01'), count: 7, month: 1};
    globalThis.enabled = renderCalendarGrid(prefs, range);
    globalThis.disabled = renderCalendarGrid({...prefs, weekend: false}, range, true);
  })();`, context);
  assert.match(context.enabled, /<strong>월요일<\/strong>.*class="saturday"><strong>토요일<\/strong>.*class="sunday"><strong>일요일<\/strong>/);
  assert.match(context.enabled, /class="cal-cell weekend saturday[^"]*" data-day="2027-02-06"/);
  assert.match(context.enabled, /class="cal-cell weekend sunday[^"]*" data-day="2027-02-07"/);
  assert.doesNotMatch(context.disabled, /saturday|sunday|weekend/);
});
