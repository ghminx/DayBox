const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

test('화면 밝기 위젯은 지원 화면별 슬라이더를 표시하고 지정한 단축키 대상만 조절한다', () => {
  const source = fs.readFileSync(path.join(__dirname, '../Storyboard/storyboard.js'), 'utf8');
  const boundary = source.indexOf('document.addEventListener("click"');
  assert.ok(boundary > 0);
  const context = vm.createContext({
    document:{getElementById: () => ({open:false, clientWidth:900})}, dayboxWeather:{create: () => ({})},
    matchMedia: () => ({matches:false})
  });
  vm.runInContext(source.slice(0,boundary) + `
    render = () => {};
    globalThis.demo = {brightnessCard, handleBrightnessKey, applyPrefs: prefs => {state.prefs.brightnessShortcuts=prefs;},
      disconnectSupportedDisplays: () => {brightnessDisplays = brightnessDisplays.filter(display => display.level === null);},
      reconnectSupportedDisplays: () => {brightnessDisplays = lastSupportedBrightnessDisplays;}};
  })();`, context);
  const demo = context.demo;
  assert.match(demo.brightnessCard(), /data-brightness-display="dell"/);
  assert.match(demo.brightnessCard(), /class="brightness-rows" role="region" aria-label="모니터 밝기 목록" tabindex="0"/);
  assert.doesNotMatch(demo.brightnessCard(), /unsupported|제어 미지원/);
  const event = {
    target:{closest: () => null}, key:'ArrowUp', ctrlKey:true, altKey:true,
    repeat:false, prevented:false, preventDefault(){this.prevented=true;}
  };
  assert.equal(demo.handleBrightnessKey(event),false);
  demo.applyPrefs({target:'tfg',keys:['Ctrl+Alt+ArrowUp','Ctrl+Alt+ArrowDown']});
  assert.equal(demo.handleBrightnessKey(event),true);
  assert.equal(event.prevented,true);
  assert.match(demo.brightnessCard(), /data-brightness-level="tfg">40%/);
  assert.match(demo.brightnessCard(), /data-brightness-level="dell">50%/);
  demo.applyPrefs({target:'all',keys:['Ctrl+Alt+ArrowUp','Ctrl+Alt+ArrowDown']});
  assert.equal(demo.handleBrightnessKey({...event,key:'ArrowDown'}),true);
  assert.match(demo.brightnessCard(), /data-brightness-level="dell">45%/);
  assert.match(demo.brightnessCard(), /data-brightness-level="tfg">35%/);
  const available = demo.brightnessCard();
  demo.disconnectSupportedDisplays();
  assert.match(demo.brightnessCard(), /밝기를 조절할 수 있는 화면이 없습니다/);
  assert.doesNotMatch(demo.brightnessCard(), /data-brightness-display=/);
  assert.equal(demo.brightnessCard(true), available);
  demo.reconnectSupportedDisplays();
  assert.equal(demo.brightnessCard(), available);
});
