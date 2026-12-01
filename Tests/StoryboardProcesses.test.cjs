const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

function storyboard() {
  const source = fs.readFileSync(path.join(__dirname, '../Storyboard/storyboard.js'), 'utf8');
  const boundary = source.indexOf('document.addEventListener("click"');
  assert.ok(boundary > 0);
  const dialog = { matches: () => false, close() {} };
  const context = vm.createContext({
    document:{getElementById: () => dialog, activeElement:null}, dayboxWeather:{create: () => ({})},
    matchMedia: () => ({matches:false})
  });
  vm.runInContext(source.slice(0,boundary) + `
    render = () => {};
    let confirmProcess;
    modal = (title, subtitle, content, confirm) => { confirmProcess = {title, subtitle, content, confirm}; };
    globalThis.demo = {processCard, processSelection, actions, runningProcessApps, dialog:() => confirmProcess};
  })();`, context);
  return context.demo;
}

test('프로세스 앱 행을 펼치고 CPU·메모리 정렬을 바꿀 수 있다', () => {
  const demo = storyboard();
  const body = {innerHTML:'', querySelectorAll:() => []};
  const card = {querySelectorAll:() => [], querySelector:() => body};
  const control = {closest:selector => selector === 'tbody' ? body : card};
  const initial = demo.processCard();
  assert.ok(initial.indexOf('PowerShell') < initial.indexOf('Google Chrome'));
  assert.match(initial, /assets\/process-apps\/chrome\.png/);
  assert.match(initial, /<th scope="col" data-process-column="memory"><button[^>]*data-action="process-sort"/);
  demo.actions['process-sort']({metric:'memory'},control);
  assert.ok(body.innerHTML.indexOf('Google Chrome') < body.innerHTML.indexOf('PowerShell'));
  demo.actions['process-expand']({app:'chrome'},control);
  assert.match(body.innerHTML,/aria-expanded="true"/);
  assert.match(body.innerHTML,/>PID 4200</);
});

test('강제 종료는 확인 전까지 목록에 반영되지 않으며 보호된 앱은 시연에서도 종료되지 않는다', () => {
  const demo = storyboard();
  demo.actions['process-end']({app:'chrome',pid:'4204'});
  assert.match(demo.dialog().content,/프로세스 1개/);
  assert.equal(demo.processSelection({app:'chrome'}).entries.length,14);
  demo.dialog().confirm();
  assert.equal(demo.processSelection({app:'chrome'}).entries.length,13);
  demo.actions['process-close']({app:'chrome'});
  assert.equal(demo.processSelection({app:'chrome'}).entries.length,12);
  demo.actions['process-end']({app:'explorer'});
  assert.equal(demo.processSelection({app:'explorer'}).entries.length,3);
  demo.actions['process-end']({app:'edge'});
  assert.match(demo.dialog().content,/프로세스 8개/);
  demo.dialog().confirm();
  assert.equal(demo.processSelection({app:'edge'}),undefined);
});
