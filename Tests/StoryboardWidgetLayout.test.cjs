const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

const fixtures = require('./Fixtures/widget-layout-regressions.json');
const source = fs.readFileSync(path.join(__dirname, '../Storyboard/storyboard.js'), 'utf8');

function storyboard() {
  const stage = {};
  const context = vm.createContext({
    document: {getElementById: id => id === 'desktop' ? stage : ({})}, matchMedia: () => ({matches:false}),
    dayboxWeather: {create: () => ({})}
  });
  vm.runInContext(source.slice(0, source.indexOf('document.addEventListener("click"')) + `
    render = () => {};
    notice = () => {};
    updateGeometry = () => {};
    globalThis.demo = {
      widgetLayout, recommendWidgetLayout, saveWidgetGesture, widgetGestureSlots, deckTargetMissing, deckTargetExamples,
      setPanel: (saved, draft) => {
        state.layout = saved;
        rect = draft ?? saved;
        editing = !!draft;
        presetMode = 'custom';
      },
      resizePanel: (width, height) => {
        stage.clientWidth = width;
        stage.clientHeight = height;
        resizePanelToStage();
        return {...rect};
      },
      setMeasuredRows: (rows) => {
        widgetNaturalSize = (widget) => ({h:rows[widget.key],displayHeight:rows[widget.key]*40-8,info:0,scroll:0,clipped:false});
      },
      launchTile: (item) => { launch(item); return deckFeedback; },
      mediaTimeline: (position, duration, track = 0) => {
        mediaDemoState = "playing";
        mediaElapsed = position;
        mediaTrackIndex = track;
        mediaDemoTracks[track].duration = duration;
        return mediaContent();
      }
    };
  })();`, context);
  return context.demo;
}

test('패널을 임시로 좁은 화면에 맞춘 뒤 다시 넓히면 마지막 적용 위치와 크기로 돌아간다', () => {
  const demo = storyboard();
  const saved = {x:520,y:38,w:480,h:390};
  demo.setPanel(saved);
  assert.equal(demo.resizePanel(430, 470).x, 8);
  assert.deepEqual({...demo.resizePanel(1100, 560)}, saved);
  const draft = {...saved,x:140};
  demo.setPanel(saved, draft);
  assert.deepEqual({...demo.resizePanel(1100, 560)}, draft);
});

function edit(demo, widgets, width, index, edge, change) {
  const layout = demo.widgetLayout(widgets, 'wide', width);
  const widget = widgets[index], key = widget.key, start = layout.get(key);
  const current = {...start, ...change(start)};
  demo.saveWidgetGesture({widget, key, start, current, layout, edge, band:'wide', cols:6}, widgets);
}

test('창 축소 중 다른 카드를 옮겨도 임시 너비와 반대 폭의 저장값이 변하지 않는다', () => {
  const {width, expandedWidth, widgets: input, index, move} = fixtures.projection;
  const demo = storyboard(), widgets = structuredClone(input);
  assert.equal(demo.widgetLayout(widgets, 'wide', width).get('clock').w, 2);
  edit(demo, widgets, width, index, 'move', start => ({y:start.y+move}));
  assert.deepEqual(widgets[0], input[0]);
  assert.deepEqual(widgets[index].slots.narrow, input[index].slots.narrow);
  assert.equal(widgets[index].slots.wide.y, input[index].slots.wide.y+move);
  assert.equal(demo.widgetLayout(JSON.parse(JSON.stringify(widgets)), 'wide', expandedWidth).get('clock').w, 1);
});

test('자동 높이 증가는 저장 좌표의 위아래 순서를 유지한다', () => {
  const {width, widgets, rows, expectedY} = fixtures.growth;
  const demo = storyboard();
  demo.setMeasuredRows(Object.fromEntries(widgets.map((widget, i) => [widget.key, rows[i]])));
  const layout = demo.widgetLayout(widgets, 'wide', width);
  assert.deepEqual(widgets.map(widget => layout.get(widget.key).y), expectedY);
});

test('카드를 옮길 때 간격을 유지하고 실제 높이를 줄일 때만 아래 카드를 당긴다', () => {
  const {width, widgets: input, index, move, shrink, expectedFollowerY} = fixtures.lift;
  const demo = storyboard();
  const moved = structuredClone(input), resized = structuredClone(input);
  edit(demo, moved, width, index, 'move', start => ({y:start.y+move}));
  assert.deepEqual(moved[1], input[1]);
  edit(demo, resized, width, index, 's', start => ({h:start.h+shrink}));
  assert.equal(resized[1].slots.wide.y, expectedFollowerY);
  assert.equal(resized[1].slots.wide.w, input[1].slots.wide.w);
});

test('아래로 늘릴 때 겹치는 카드만 순서대로 밀고 배치 한계를 지킨다', () => {
  const demo = storyboard();
  const widgets = [
    {key:'note', slots:{wide:{x:0,y:0,w:3,h:4}}},
    {key:'clock', slots:{wide:{x:0,y:5,w:3,h:3},narrow:{x:0,y:12,w:3,h:3}}},
    {key:'agenda', slots:{wide:{x:0,y:8,w:3,h:3}}},
    {key:'favorites', slots:{wide:{x:3,y:5,w:3,h:3}}}
  ];
  const layout = demo.widgetLayout(widgets, 'wide', 1000);
  const start = layout.get('note'), current = {...start,h:7};
  const gesture = {widget:widgets[0],band:'wide',cols:6,key:'note',edge:'s',start,current,layout};
  const preview = demo.widgetGestureSlots(gesture,current);
  assert.deepEqual(widgets.map(widget=>preview.get(widget.key).y), [0,7,10,5]);
  assert.equal(demo.widgetGestureSlots({...gesture,edge:'move'},current), null);
  assert.equal(demo.widgetGestureSlots(gesture,{...start,h:639}), null);
  demo.saveWidgetGesture(gesture,widgets);
  assert.deepEqual(widgets.map(widget=>widget.slots.wide.y), [0,7,10,5]);
  assert.equal(widgets[1].slots.narrow.y, 12);
});

test('아래 카드를 위에 끼워 넣으면 겹친 카드만 내려가고 반대 폭은 유지된다', () => {
  const {width, widgets:input, index, dropY, expectedY} = fixtures.insertAbove;
  const demo = storyboard(), widgets = structuredClone(input);
  const layout = demo.widgetLayout(widgets, 'wide', width);
  const widget = widgets[index], key = widget.key, start = layout.get(key);
  const current = {...start, y:dropY};
  const gesture = {widget, key, start, current, layout, edge:'move', band:'wide', cols:6};
  const preview = demo.widgetGestureSlots(gesture, current);
  assert.deepEqual(widgets.map(item => preview.get(item.key).y), expectedY);
  assert.deepEqual(widgets, input);
  demo.saveWidgetGesture(gesture, widgets);
  const saved = demo.widgetLayout(widgets, 'wide', width);
  assert.deepEqual(widgets.map(item => saved.get(item.key).y), expectedY);
  assert.deepEqual(widgets.map(item => item.slots.narrow), input.map(item => item.slots.narrow));
  assert.deepEqual(widgets[3], input[3]);
});

test('추천은 어긋난 이웃을 같은 줄로 모으고 내용이 늘어도 아랫선을 맞춘다', () => {
  const {width, widgets:input, rows, growthRows} = fixtures.recommendation;
  const demo=storyboard(), widgets=structuredClone(input);
  const measure=heights=>demo.setMeasuredRows(Object.fromEntries(widgets.map((widget,i)=>[widget.key,heights[i]])));
  measure(rows);
  const packed=demo.recommendWidgetLayout(widgets,demo.widgetLayout(widgets,'wide',width),'wide',width);
  for(const widget of widgets)widget.slots.wide=packed.get(widget.key);
  assert.ok(widgets.every(widget=>widget.slots.wide.alignRow && widget.slots.wide.y===0 && widget.slots.wide.h===4));
  assert.equal(widgets.reduce((sum,item)=>sum+item.slots.wide.w,0),6);
  const preview=demo.widgetLayout(widgets,'wide',width);
  const again=demo.recommendWidgetLayout(widgets,preview,'wide',width);
  assert.deepEqual([...again.values()],[...packed.values()]);

  measure(growthRows);
  const grown=demo.widgetLayout(widgets,'wide',width);
  assert.ok([...grown.values()].every(slot=>slot.y===0 && slot.h===6 && slot.displayHeight===232));
  assert.ok(widgets.every(item=>item.slots.wide.h===4));
  edit(demo,widgets,width,0,'s',start=>({h:start.h+1,autoHeight:false}));
  assert.equal(widgets[0].slots.wide.alignRow,undefined);
  assert.ok(widgets.slice(1).every(item=>item.slots.wide.alignRow));
});

test('추천 배치는 직접 지정한 너비와 높이를 유지한다', () => {
  const demo=storyboard(), width=716;
  const widgets=[
    {key:'note',id:'manual',text:'메모',slots:{wide:{x:0,y:0,w:3,h:8,autoHeight:false}}},
    {key:'clock',slots:{wide:{x:3,y:0,w:2,h:3,autoHeight:true}}}
  ];
  demo.setMeasuredRows({note:3,clock:3});
  edit(demo,widgets,width,1,'e',start=>({w:start.w+1}));
  const result=demo.recommendWidgetLayout(widgets,demo.widgetLayout(widgets,'wide',width),'wide',width);
  const [note,clock]=[...result.values()];
  assert.deepEqual([note.w,note.h,note.autoHeight],[3,8,false]);
  assert.deepEqual([clock.w,clock.h,clock.autoHeight],[3,3,true]);
});

test('앱 선택 목록의 계산기는 한 번 표시하고 다른 PC의 미설치 앱을 구분한다', () => {
  const demo = storyboard();
  const calculators = demo.deckTargetExamples.app.filter(([name]) => name === '계산기');
  assert.equal(calculators.length, 1);
  const store = demo.deckTargetExamples.app.find(([name]) => name === 'Microsoft Store');
  const installed = {kind:'app', target:store[1]};
  const missing = {kind:'app', target:'shell:AppsFolder\\Other.Sample_abcdefghijklm!App'};
  assert.equal(demo.deckTargetMissing(installed), false);
  assert.match(demo.launchTile({...missing, name:'다른 PC의 앱'}).detail, /앱을 다시 선택/);
  assert.match(demo.launchTile({kind:'project', name:'프로젝트', target:'', targets:[missing, installed]}).detail,
    /열기 요청 1\/2건/);
});

test('미디어 진행 시간은 한 시간을 넘겨도 누적 시간을 표시한다', () => {
  const demo = storyboard();
  assert.match(demo.mediaTimeline(3599, 3600), /<span>59:59<\/span><span>1:00:00<\/span>/);
  assert.match(demo.mediaTimeline(3900, 4800), /<span>1:05:00<\/span><span>1:20:00<\/span>/);
});

test('미디어는 이동 지원, 읽기 전용 및 길이 없음의 진행 조작을 구분한다', () => {
  const demo = storyboard();
  assert.match(demo.mediaTimeline(42, 216, 0), /type="range"/);
  assert.match(demo.mediaTimeline(15, 192, 1), /<progress/);
  assert.doesNotMatch(demo.mediaTimeline(15, 192, 1), /type="range"/);
  assert.doesNotMatch(demo.mediaTimeline(15, 0, 2), /class="media-timeline"/);
});
