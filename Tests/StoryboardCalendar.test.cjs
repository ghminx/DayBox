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

test('달력의 일정 이동은 기간을 보존하고 Ctrl 복사는 선택한 회차만 생성한다', () => {
  const context = vm.createContext({
    document: {getElementById: () => ({})},
    matchMedia: () => ({matches: false}),
    dayboxWeather: {create: () => ({})}
  });
  vm.runInContext(preamble + `
    const winter={date:'2027-01-31',endDate:'2027-01-31',repeatMonthly:true,repeatUntil:'2027-02-28'};
    globalThis.winterMove=shiftedCalendarEvent(winter,winter,winter.date,'2027-01-30',false);
    const short={...winter,date:'2027-01-30',endDate:'2027-01-30',repeatUntil:'2027-02-27'};
    globalThis.shortMove=shiftedCalendarEvent(short,short,short.date,'2027-01-31',false);
    const series={id:'meeting',date:'2026-12-10',endDate:'2026-12-11',repeatMonthly:true,repeatUntil:'2027-02-10',time:'18:00'};
    const occurrence={...series,date:'2027-01-10',endDate:'2027-01-11'};
    globalThis.moved=shiftedCalendarEvent(series,occurrence,'2027-01-11','2027-01-13',false);
    globalThis.copied=shiftedCalendarEvent(series,occurrence,'2027-01-11','2027-01-13',true);
  })();`, context);
  assert.equal(context.winterMove.repeatUntil,'2027-02-28');
  assert.equal(context.shortMove.repeatUntil,'2027-01-31');
  assert.equal(context.moved.id,'meeting');
  assert.equal(context.moved.date,'2026-12-12');
  assert.equal(context.moved.repeatUntil,'2027-02-12');
  assert.notEqual(context.copied.id,'meeting');
  assert.equal(context.copied.date,'2027-01-12');
  assert.equal(context.copied.endDate,'2027-01-13');
  assert.equal(context.copied.time,'18:00');
  assert.equal(context.copied.repeatMonthly,false);
  assert.equal(context.copied.repeatUntil,null);
});
