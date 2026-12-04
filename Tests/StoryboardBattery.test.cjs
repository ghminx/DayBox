const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

test('스토리보드 배터리 카드는 기기별 읽기 전용 잔량과 연결 방식을 표시한다', () => {
  const source = fs.readFileSync(path.join(__dirname, '../Storyboard/storyboard.js'), 'utf8');
  const boundary = source.indexOf('document.addEventListener("click"');
  assert.ok(boundary > 0);
  const context = vm.createContext({
    document: {getElementById: () => ({open:false, clientWidth:900})},
    dayboxWeather: {create: () => ({})},
    matchMedia: () => ({matches:false})
  });
  vm.runInContext(source.slice(0,boundary) + `
    render = () => {}; notice = () => {};
    globalThis.demo = {render: () => widgetCard({key:"batteries"}),
      refresh: () => actions["battery-refresh"](),
      standalone: standaloneWidgets.has("batteries")};
  })();`, context);
  const markup = context.demo.render();
  assert.equal(context.demo.standalone, true);
  assert.equal([...markup.matchAll(/<progress/g)].length, 3);
  assert.match(markup, /AULA F108Pro V2 배터리" value="80" max="100" data-level="high"/);
  assert.match(markup, /무선 마우스 배터리" value="45" max="100" data-level="mid"/);
  assert.match(markup, /SteelSeries Arctis Nova 5 배터리" value="15" max="100" data-level="low"/);
  assert.equal((markup.match(/충전 중/g) ?? []).length, 1);
  assert.match(markup, /USB 동글/);
  assert.match(markup, /USB 유선 · <span class="battery-charging">충전 중<\/span>/);
  assert.doesNotMatch(markup, /<input/);
  context.demo.refresh();
  const stale = context.demo.render();
  assert.match(stale, /AULA F108Pro V2 배터리" value="80"[^>]*><\/progress>\s*<small>USB 동글 · 마지막 확인/);
  context.demo.refresh();
  assert.equal(context.demo.render(), markup);
});
