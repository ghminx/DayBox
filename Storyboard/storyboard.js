(() => {

"use strict";

const $ = (id) => document.getElementById(id);
const stage = $("desktop");
const panel = $("box-panel");
const head = $("panel-head");
const canvas = $("panel-canvas");
const dialog = $("dialog");
const storageKey = "daybox.storyboard.1";
const demoDate = "2026-11-29";
const glyphs = {
  home:"<path d='M3 10l9-7 9 7v10H3z'/><path d='M9 20v-7h6v7'/>",
  calendar:"<rect x='3' y='5' width='18' height='16' rx='3'/><path d='M7 3v4m10-4v4M3 10h18m-13 4h2m4 0h2m-8 3h2'/>",
  grid:"<rect x='3' y='3' width='7' height='7' rx='1.4'/><rect x='14' y='3' width='7' height='7' rx='1.4'/><rect x='3' y='14' width='7' height='7' rx='1.4'/><rect x='14' y='14' width='7' height='7' rx='1.4'/>",
  tune:"<path d='M4 7h16M4 17h16'/><circle cx='8' cy='7' r='2.5' fill='currentColor' stroke='none'/><circle cx='16' cy='17' r='2.5' fill='currentColor' stroke='none'/>",
  gear:"<path d='M9.5 3.5h5l.6 2.4 1.1.6 2.4-.7 2.5 4.3-1.8 1.7v1.2l1.8 1.7-2.5 4.3-2.4-.7-1.1.6-.6 2.4h-5l-.6-2.4-1.1-.6-2.4.7-2.5-4.3 1.8-1.7v-1.2L2.9 10.1l2.5-4.3 2.4.7 1.1-.6z'/><circle cx='12' cy='12' r='3'/>",
  setting:"<circle cx='12' cy='12' r='3.2'/><path d='M9 4l1-2h4l1 2 2 1 2-.2 2 3-1 2v3l1 2-2 3-2-.2-2 1-1 2h-4l-1-2-2-1-2 .2-2-3 1-2v-3l-1-2 2-3 2 .2z'/>",
  move:"<path d='M12 3v18M3 12h18M9 6l3-3 3 3m-6 12 3 3 3-3M6 9l-3 3 3 3m12-6 3 3-3 3'/>",
  database:"<ellipse cx='12' cy='5' rx='8' ry='3'/><path d='M4 5v14c0 4 16 4 16 0V5M4 12c0 4 16 4 16 0'/>",
  monitor:"<rect x='3' y='4' width='18' height='13' rx='2'/><path d='M9 21h6m-3-4v4'/>",
  columns:"<rect x='3' y='4' width='18' height='16' rx='2'/><path d='M14 4v16'/>",
  reset:"<path d='M4 11a8 8 0 1 1 2 7M4 5v6h6'/>",
  folder:"<path d='M3 7a2 2 0 0 1 2-2h5l2 3h7a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z'/>",
  trash:"<path d='M4 6h16M9 6V3h6v3M6 6l1 14h10l1-14M10 10v6m4-6v6'/>",
  search:"<circle cx='10.5' cy='10.5' r='5.5'/><path d='m15 15 5 5'/>",
  info:"<circle cx='12' cy='12' r='9'/><path d='M12 11v5m0-8h.01'/>",
  more:"<circle cx='5' cy='12' r='1'/><circle cx='12' cy='12' r='1'/><circle cx='19' cy='12' r='1'/>",
  list:"<path d='M8 6h12M8 12h12M8 18h12M4 6h.01M4 12h.01M4 18h.01'/>",
  left:"<path d='m15 6-6 6 6 6'/>",right:"<path d='m9 6 6 6-6 6'/>",
  up:"<path d='m6 15 6-6 6 6'/>",down:"<path d='m6 9 6 6 6-6'/>",
  external:"<path d='M13 4h7v7m0-7-9 9M9 4H5a1 1 0 0 0-1 1v14a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-4'/>",
  star:"<path d='m12 3 2.6 5.7 6.4.7-4.8 4.3 1.4 6.3-5.6-3.3L6.4 20l1.4-6.3L3 9.4l6.4-.7z'/>",
  spark:"<path d='M12 2l2.4 7.6L22 12l-7.6 2.4L12 22l-2.4-7.6L2 12l7.6-2.4z'/>",
  code:"<path d='m8 6-6 6 6 6m8-12 6 6-6 6m-2-15-4 18'/>",
  globe:"<circle cx='12' cy='12' r='9'/><path d='M3 12h18M12 3a15 15 0 0 1 0 18 15 15 0 0 1 0-18z'/>",
  file:"<path d='M5 3h9l5 5v13H5zM14 3v5h5M8 12h8m-8 4h8'/>",
  volume:"<path d='M4 9v6h4l5 4V5L8 9H4m12 0a4 4 0 0 1 0 6m2-8a7 7 0 0 1 0 10'/>",
  mute:"<path d='M4 9v6h4l5 4V5L8 9H4m12 1 5 5m0-5-5 5'/>",
  play:"<path d='M7 4l13 8-13 8z'/>",pause:"<path d='M9 5v14m6-14v14'/>",
  bolt:"<path d='m13 2-9 12h7l-1 8 10-12h-7z'/>",
  activity:"<path d='M2 12h5l3-7 4 14 3-7h5'/>",
  plus:"<path d='M12 5v14M5 12h14'/>",
  minus:"<path d='M5 12h14'/>",
  x:"<path d='m6 6 12 12M18 6 6 18'/>",
  check:"<path d='m5 12 4 4L19 6'/>",
  edit:"<path d='m4 16-1 5 5-1L20 8l-4-4zM13 7l4 4'/>",
  upload:"<path d='M12 16V3m-5 5 5-5 5 5M4 16v5h16v-5'/>",
  download:"<path d='M12 3v13m-5-5 5 5 5-5M4 17v4h16v-4'/>",
  lock:"<rect x='5' y='10' width='14' height='11' rx='2'/><path d='M8 10V7a4 4 0 0 1 8 0v3'/>",
  eye:"<path d='M2 12s4-7 10-7 10 7 10 7-4 7-10 7-10-7-10-7z'/><circle cx='12' cy='12' r='2.5'/>",
  clock:"<circle cx='12' cy='12' r='9'/><path d='M12 7v5l4 2'/>",
  terminal:"<path d='M3 4H21V20H3Z M7 8l4 4-4 4 M13 16h4'/>",
  editor:"<path d='M4 4H20V20H4Z M8.5 9L6 12l2.5 3 M15.5 9l2.5 3-2.5 3 M13 8l-2 8'/>",
  headphones:"<path d='M4 13v-2a8 8 0 0 1 16 0v2 M4 13h4v6H4Z M16 13h4v6h-4Z'/>",
  metrics:"<path d='M4 5v15h17 M8 17v-4 M12 17V8 M16 17v-6 M20 17V6'/>"
};

function icon(key) {
  return `<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${glyphs[key] || glyphs.grid}</svg>`;
}
const esc = (value) => String(value ?? "").replace(/[&<>"']/g, (ch) => ({
  "&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"
}[ch]));
const mark = (key) => `<i aria-hidden="true">${icon(key)}</i>`;
const id = () => globalThis.crypto?.randomUUID?.() || `${Date.now()}-${Math.random().toString(36).slice(2)}`;
const clone = (obj) => JSON.parse(JSON.stringify(obj));
const clamp = (value, low, high) => Math.min(Math.max(value, low), high);
const pad = (number) => String(number).padStart(2, "0");
const isColor = (value) => /^#[0-9a-f]{6}$/i.test(value);
const color = (value, fallback = "#b5a3ff") => isColor(value) ? value : fallback;
const days = ["일요일","월요일","화요일","수요일","목요일","금요일","토요일"];

const scenarios = [
  ["home","home","홈","오늘 일정과 위젯","즐겨찾기를 실행하거나 AI 세션을 눌러 시연 결과를 확인하세요."],
  ["calendar","calendar","달력","이어 보기와 일정 편집","날짜를 선택하거나 더블클릭해 일정을 작성하세요. ‘외 N건’에서 하루치 일정을 볼 수 있습니다."],
  ["deck","grid","실행 덱","버튼 실행과 편집","‘이전 자료’ 버튼으로 경로 오류를 확인하고 ‘덱 편집’에서 버튼을 다시 지정하세요."],
  ["settings","tune","표시 설정","달력 외형과 홈 위젯","배경·글자·간격을 바꿔 미리 보고 적용하세요. 위젯 표시와 순서도 조정할 수 있습니다."],
  ["layout","move","패널 배치","위치 이동과 크기 조절","패널 헤더를 끌어 이동하고 테두리를 끌어 크기를 조절하세요. 적용하거나 Esc로 취소할 수 있습니다."],
  ["data","database","데이터 관리","가져오기와 전체 복원","예제 백업을 선택해 복원 범위를 비교하거나 실제 시연용 백업 파일을 내려받으세요."]
];

const deckKinds = {
  app:["앱","code",true],
  file:["파일","file",true],
  folder:["폴더","folder",true],
  url:["웹 주소","globe",true],
  volume:["볼륨 조절","volume",false],
  mute:["음소거","mute",false],
  media:["재생·일시정지","play",false]
};
const iconOptions = {folder:"폴더",file:"문서",code:"앱",globe:"웹",volume:"볼륨",mute:"음소거",play:"재생",star:"즐겨찾기",bolt:"실행",terminal:"터미널",editor:"코드 편집기",headphones:"헤드폰",metrics:"성능"};
const galleryWidgets = {agenda:["calendar","오늘 일정"],favorites:["star","즐겨찾기"],clock:["clock","시계"],
  ai:["spark","AI 에이전트"],system:["metrics","PC 자원"]};

function homeWidgets(keys = ["agenda","favorites","ai","system"]) {
  return keys.map(key=>({key,span:1}));
}
const demoEvents = [
  ["e1","2026-11-28","목업 검토","15:00","", "#f8d0a7"],
  ["e2","2026-11-29","디자인 리뷰","09:30","다크 테마와 달력 밀도 확인", "#b4a0ff"],
  ["e3","2026-11-29","개발 킥오프","14:00","첫 단계는 탭 패널과 일정 저장", "#9be4c2"],
  ["e4","2026-11-29","회의 자료 정리","17:30","안건과 참고 문서 정리", "#f8d0a7"],
  ["e5","2026-11-29","주간 회고","","다음 주 일정 확인", "#b4a0ff"],
  ["e6","2026-11-30","기획팀 주간 공유","11:00","", "#9be4c2"],
  ["e7","2026-12-01","달력 입력 테스트","10:00","", "#b4a0ff"],
  ["e8","2026-12-03","데모 리허설","15:30","", "#f8d0a7"],
  ["e9","2026-12-05","주간 작업 정리","","", "#9be4c2"],
  ["e10","2026-12-09","배포 계획 검토","13:00","", "#b4a0ff"],
  ["e11","2026-12-11","사용성 인터뷰","11:00","", "#f8d0a7"]
];
const demoDeck = [
  ["a1","프로젝트 폴더","folder","folder","#bfa9ff","C:\\Demo\\DayBox",true],
  ["a2","VS Code","app","editor","#9edcf5","Code.exe",true],
  ["a3","프로젝트 위키","url","globe","#b8f2d4","https://example.com",true],
  ["a4","회의 안건","file","file","#ffd9ae","C:\\Demo\\회의안건.txt",false],
  ["a5","볼륨 +10","volume","volume","#c5b6ff","",false],
  ["a6","음소거","mute","mute","#eac6ff","",false],
  ["a7","재생·일시정지","media","play","#b8f2d4","",false],
  ["a8","이전 자료","folder","folder","#ffbdcb","C:\\Missing\\Archive",false,true]
];

function defaults() {
  return {
    events:demoEvents.map(([id,date,title,time,notes,color])=>({id,date,title,time,notes,color})),
    deck:demoDeck.map(([id,name,kind,icon,color,target,favorite,missing])=>({id,name,kind,icon,color,target,favorite,missing:!!missing})),
    prefs:{opacity:100,bg:"#19172e",dateColor:"#f8f4ff",textColor:"#e2d8f8",font:"nanumsquare",dateSize:14,textSize:12,gap:4,weekStart:0,weeks:5,pastWeeks:1,today:true,weekend:true,view:"rolling",cols:4,homeWidgets:homeWidgets()},
    pages:[], layout:null, backup:null
  };
}
function normalizePrefs(prefs) {
  if (!prefs) return prefs;
  const {widgets,widgetOrder,...settings} = prefs;
  if (settings.font === "paperlogy") settings.font = "nanumsquare";
  if (settings.homeWidgets === undefined && widgets && Array.isArray(widgetOrder)) {
    const order = [...new Set(widgetOrder.map(key=>key==="usage"?"ai":key))];
    const optional = order.filter(key=>key==="ai" ? widgets.ai || widgets.usage : key==="system" && widgets.system);
    settings.homeWidgets = homeWidgets(["agenda","favorites",...optional]);
  }
  return settings;
}
function readState() {
  try {
    const saved = JSON.parse(localStorage.getItem(storageKey));
    const prefs = normalizePrefs(saved?.prefs);
    if (!prefs || !validWidgets(prefs.homeWidgets) || !Array.isArray(saved.events) || !Array.isArray(saved.deck)) return defaults();
    return {...saved,prefs,pages:validPages(saved.pages) ? saved.pages || [] : []};
  } catch { return defaults(); }
}
function persist() {
  try { localStorage.setItem(storageKey, JSON.stringify(state)); } catch { /* 브라우저의 파일 저장소 제한 시 세션 메모리 유지 */ }
}

let state = readState();
let scene = "home";
let pageEdit = false;
let settingsTab = "home";
let prefsDraft = null;
let selectedDay = demoDate;
let calendarCursor = demoDate;
let menu = "";
let hiddenPanel = false;
let editing = false;
let beforeEdit = null;
let rect = null;
let presetMode = "wide";
let dragging = null;
let deckDragId = null;
let modalSubmit = null;
let toastTimer;
let priorFocus;
let volume = 42;
let mute = false;
let playing = false;
let deckFeedback = null;
let dataFeedback = null;
let restoreFile = null;
let restoringMode = "transfer";

function notice(message, kind = "ok") {
  $("stage-status").textContent = message;
  const toast = $("toast");
  toast.textContent = message;
  toast.classList.toggle("error", kind === "error");
  toast.hidden = false;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => {toast.hidden = true;}, 3300);
}
function button(label, action, key, style = "quiet-button", attrs = "") {
  return `<button type="button" class="${style}" data-action="${action}" ${attrs}>${key ? icon(key) : ""}${label}</button>`;
}
function iconButton(label, action, key, attrs = "") {
  return `<button type="button" class="icon-button" data-action="${action}" title="${label}" aria-label="${label}" ${attrs}>${icon(key)}</button>`;
}
function cardHeading(title, key, extra = "") {
  return `<div class="card-head"><div class="card-title">${mark(key)}<h3>${title}</h3></div>${extra}</div>`;
}
function pageHead(title, subtitle, actions = "") {
  return `<div class="page-top"><div><h2>${title}</h2>${subtitle ? `<p>${subtitle}</p>` : ""}</div><div class="button-bar">${actions}</div></div>`;
}
function modal(title, sub, content, submit) {
  if (!dialog.open) priorFocus = document.activeElement;
  modalSubmit = submit;
  dialog.innerHTML = `<div class="dialog-content"><header class="dialog-head"><div><h2 id="dialog-heading">${title}</h2>${sub ? `<p>${sub}</p>` : ""}</div>${iconButton("닫기","close-dialog","x")}</header>${content}</div>`;
  if (!dialog.open) dialog.showModal();
  const initial = dialog.querySelector("[autofocus]") || dialog.querySelector("input:not([type=hidden]),select,textarea");
  initial?.focus();
}
function feedback(entry) {
  if (!entry) return "";
  return `<div class="inline-status ${entry.kind === "error" ? "error" : ""}" role="status">${esc(entry.text)}</div>`;
}

function keyDate(date) {
  return `${date.getFullYear()}-${pad(date.getMonth()+1)}-${pad(date.getDate())}`;
}
function at(key) {
  const [year,month,day] = key.split("-").map(Number);
  return new Date(year,month-1,day,12);
}
function plusDays(date, days) {
  const next = new Date(date);
  next.setDate(next.getDate()+days);
  return next;
}
function dateLabel(key, withDay = true) {
  const date = at(key);
  return `${date.getMonth()+1}월 ${date.getDate()}일${withDay ? ` ${days[date.getDay()]}` : ""}`;
}
function eventsFor(key) {
  return state.events.filter(event => event.date === key).sort((a,b) => (a.time || "00:00").localeCompare(b.time || "00:00"));
}

function renderNav() {
  $("story-nav").innerHTML = scenarios.map(([key,svg,title,sub]) =>
    `<button class="scene-button" data-route="${key}" aria-current="${scene === key}">${mark(svg)}<span>${title}<small>${sub}</small></span></button>`).join("") +
    `<button class="scene-button" data-action="tab-new" aria-current="${Boolean(currentPage())}">${mark("plus")}<span>사용자 탭<small>내 위젯 화면 만들기</small></span></button>`;
  $("scene-hint").textContent = scenarios.find(item => item[0] === scene)?.[4] ||
    "탭에 원하는 위젯을 추가하고, 편집에서 순서와 폭을 조절하세요.";
}
function currentPage(route = scene) {
  return state.pages.find(page=>page.id===route);
}
function userTabs() {
  return state.pages.map(page=>[page.id,"grid",page.name]);
}
function renderHead() {
  if (editing) {
    head.innerHTML = `<button type="button" class="quiet-button move-grip" data-drag="move">${icon("move")} 패널 이동</button><div class="layout-tools">${button("취소","layout-cancel","x")}${button("적용","layout-apply","check","action-button")}</div>`;
    return;
  }
  const tabs = [...scenarios.slice(0,3), ...userTabs()];
  const pickerOpen = menu === "tabs" || menu === "all-tabs";
  head.innerHTML = `<div class="panel-brand"><img src="assets/daybox-mark.svg" width="28" height="28" alt=""><span>DayBox</span></div>
  <div class="tab-strip"><div class="panel-tabs" role="tablist" aria-label="DayBox 탭">${tabs.map(([key,,title]) =>
    `<button id="tab-${key}" role="tab" aria-selected="${scene === key}" aria-controls="panel-canvas" data-route="${key}" title="${esc(title)}">${esc(title)}</button>`).join("")}</div>
    ${iconButton("다른 탭","tab-picker","list",`id="tab-overflow" aria-controls="tab-picker" aria-expanded="${menu === "tabs"}" hidden`)}
    ${iconButton("탭 추가","tab-new","plus")}</div>
  <div class="panel-tools">${iconButton("설정","settings","gear")}${iconButton("패널 메뉴","menu","more",`id="panel-menu-trigger" aria-expanded="${menu === "panel" || menu === "all-tabs"}"`)}</div>
  ${menu && !pickerOpen ? `<div class="panel-menu" aria-label="패널 메뉴">
    ${button("모든 탭","tab-picker","list","quiet-button",'data-scope="all"')}${button("위치 및 크기 편집","layout-start","move")}${button("패널 숨기기","hide","eye")}${button("위치·크기 초기화","layout-reset","reset")}${button("데이터 관리","data","database")}
  </div>` : ""}
  <form class="tab-picker" id="tab-picker" aria-label="${menu === "all-tabs" ? "모든 탭" : "다른 탭"}"${pickerOpen ? "" : " hidden"}>
    <input type="search" id="tab-search" aria-label="탭 검색" autocomplete="off" placeholder="탭 이름 검색">
    <div class="tab-results" id="tab-search-results"></div>
  </form>`;
  updateTabOverflow();
}
const clockFormat = new Intl.DateTimeFormat("ko-KR", {hour:"2-digit",minute:"2-digit",second:"2-digit",hourCycle:"h23"});

function clockMarkup() {
  const time = clockFormat.format(new Date());
  return `<time class="clock" data-clock datetime="${time}">${time}</time>`;
}

function tickClocks() {
  if (document.hidden || panel.hidden) return;
  const clocks = canvas.querySelectorAll("[data-clock]");
  if (!clocks.length) return;
  const time = clockFormat.format(new Date());
  for (const clock of clocks) {
    clock.dateTime = time;
    clock.textContent = time;
  }
}

function homeCards() {
  const events = eventsFor(demoDate);
  const next = events.find(event => event.time >= "10:42") ||
    state.events.filter(event => event.date > demoDate).sort((a,b)=>
      a.date.localeCompare(b.date) || a.time.localeCompare(b.time))[0];
  const shortcuts = state.deck.filter(entry => entry.favorite).slice(0,6);
  return {
    ai: `<section class="card agent-card">${cardHeading("AI 에이전트","spark",'<span class="muted micro">시연 값</span>')}
      ${[["Codex","주간",72,"DayBox 화면 구성","작업 중","12분 전","#c8b7ff","code","working"],["Claude Code","5시간",38,"달력 흐름 정리","최근 활동","38분 전","#f7d2af","spark","recent"]].map(([tool,period,value,title,stateLabel,time,tint,symbol,status]) =>
        `<div class="agent-provider" role="group" aria-label="${tool}">
          <div class="usage-row"><span>${tool} ${period}</span><progress aria-label="${tool} ${period} 사용량" max="100" value="${value}" style="--meter:${tint}"></progress><strong>${value}%</strong></div>
          <button class="session-row" data-action="session" data-tool="${tool}" data-name="${title}"><i class="session-logo" style="--chip:${tint}">${icon(symbol)}</i><span><b>${title}</b><small><span class="session-state ${status}">${stateLabel}</span> · ${time}</small></span><i class="arrow">${icon("external")}</i></button>
        </div>`).join("")}</section>`,
    system: `<section class="card resources">${cardHeading("PC 자원","metrics",'<span class="muted micro">시연 값</span>')}
      <div class="resource-grid">${[["CPU",11,"#a9d5ff"],["GPU",24,"#b2ebd1"],["VRAM",15,"#f4d49f"],["RAM",45,"#c3a7ef"]].map(([name,value,c])=>`<div class="resource-metric" style="--meter:${c}"><span>${name}</span><strong>${value}<small>%</small></strong><progress aria-label="${name}" max="100" value="${value}"></progress></div>`).join("")}</div></section>`,
    agenda: `<section class="card home-agenda"><h3>오늘 일정</h3>
      <ul class="home-agenda-list">${events.length ? events.slice(0,4).map(event=>`<li>${event.time ? `${esc(event.time)} ` : ""}${esc(event.title)}</li>`).join("") : "<li>오늘 등록된 일정이 없습니다.</li>"}
        ${events.length > 4 ? `<li>외 ${events.length - 4}건</li>` : ""}</ul>
      ${events.length ? button("오늘 일정 보기","day-list",null,"quiet-button",`data-date="${demoDate}"`) : ""}
      <div class="home-next"><h3>다음 일정</h3><p>${next ? `${dateLabel(next.date,false)}${next.time ? ` ${esc(next.time)}` : ""} · ${esc(next.title)}` : "예정된 일정이 없습니다."}</p></div></section>`,
    favorites: `<section class="card"><div class="card-head"><h3>즐겨찾기</h3><button type="button" class="quiet-button" data-route="deck">덱 열기</button></div>
      ${shortcuts.length ? `<div class="shortcuts">${shortcuts.map(renderLaunchTile).join("")}</div>` : `<p class="muted">실행 덱에서 즐겨찾기를 지정하세요.</p>`}</section>`,
    clock: `<section class="card">${cardHeading("시계","clock")}${clockMarkup()}</section>`
  };
}
function renderHome() {
  return `<div class="panel-page">
    <div class="home-head"><h2>홈</h2><div class="home-datetime"><span>${dateLabel(demoDate)}</span>${clockMarkup()}</div></div>
    ${renderWidgetGrid(state.prefs.homeWidgets)}
  </div>`;
}

function calendarDates() {
  const prefs = state.prefs;
  const cursor = at(calendarCursor);
  if (prefs.view === "month") {
    const first = new Date(cursor.getFullYear(),cursor.getMonth(),1,12);
    const offset = (first.getDay()-prefs.weekStart+7)%7;
    const last = new Date(cursor.getFullYear(),cursor.getMonth()+1,0,12);
    return {start:plusDays(first,-offset),count:Math.ceil((last.getDate()+offset)/7)*7,label:`${first.getFullYear()}년 ${first.getMonth()+1}월`,month:cursor.getMonth()};
  }
  const start = plusDays(cursor, -((cursor.getDay()-prefs.weekStart+7)%7)-prefs.pastWeeks*7);
  const end = plusDays(start,prefs.weeks*7-1);
  return {start,count:prefs.weeks*7,label:`${start.getMonth()+1}월 ${start.getDate()}일 – ${end.getMonth()+1}월 ${end.getDate()}일`,month:null};
}
function hexChannels(hex) {
  const value = color(hex, "#19172e").slice(1);
  return [0,2,4].map(offset=>parseInt(value.slice(offset,offset+2),16)).join(" ");
}
function calendarFont(value) {
  return value === "mono" ? "'Cascadia Mono','Malgun Gothic',monospace" :
    value === "serif" ? "'Georgia','Batang',serif" : value === "system" ? "'Malgun Gothic','Segoe UI',sans-serif" : "NanumSquare,'Malgun Gothic','Segoe UI',sans-serif";
}
function renderCalendar() {
  const {start,count,label,month} = calendarDates();
  const p = state.prefs;
  const cells = Array.from({length:count},(_,index)=>{
    const date = plusDays(start,index);
    const key = keyDate(date);
    const entries = eventsFor(key);
    const classes = [
      p.weekend && (date.getDay()===0 || date.getDay()===6) ? "weekend" : "",
      key===selectedDay ? "selected" : "",
      p.today && key===demoDate ? "today" : "",
      month !== null && month!==date.getMonth() ? "out-month" : ""
    ].join(" ");
    const list = `data-action="day-list" data-date="${key}"`;
    return `<div class="cal-cell ${classes}" data-day="${key}">
      <button type="button" class="day-num" data-action="select-day" data-date="${key}" aria-label="${dateLabel(key)}" aria-pressed="${key===selectedDay}">${date.getDate()===1 && month===null ? `${date.getMonth()+1}/1` : date.getDate()}</button>
      ${entries.slice(0,2).map(event=>`<button class="cal-event" style="--event:${color(event.color)}" data-action="event-edit" data-id="${esc(event.id)}" title="${esc(event.title)}">${esc(event.title)}</button>`).join("")}
      ${entries.length>2 ? `<button class="cal-more" ${list}>외 ${entries.length-2}건</button>` : ""}
      ${entries.length ? `<button class="cal-more cal-count" ${list} aria-label="${dateLabel(key)} 일정 ${entries.length}건">${entries.length}건</button>` : ""}
    </div>`;
  }).join("");
  const weeks = days.map((_,index)=>days[(index+p.weekStart)%7]);
  return `<div class="panel-page calendar-page" style="--cal-text:${color(p.textColor)};--cal-date:${color(p.dateColor)};--event-size:${p.textSize}px;--date-size:${p.dateSize}px;--cell-gap:${p.gap}px;--calendar-font:${calendarFont(p.font)}">
  ${pageHead(month===null ? `오늘은 ${at(demoDate).getFullYear()}년 ${dateLabel(demoDate)}` : label,month===null ? label : "",`<div class="segment" role="group" aria-label="달력 보기">${button("이어 보기","calendar-view","","",`data-view="rolling" aria-pressed="${p.view==="rolling"}"`)}${button("월간 보기","calendar-view","","",`data-view="month" aria-pressed="${p.view==="month"}"`)}</div>
    <div class="date-controls">${iconButton("이전","calendar-prev","left")}${button("오늘","calendar-today")}${iconButton("다음","calendar-next","right")}</div>`)}
  <div class="calendar-main"><div class="cal-week">${weeks.map(day=>`<span><strong>${day}</strong><b>${day[0]}</b></span>`).join("")}</div><div class="cal-grid">${cells}</div></div>
  <div class="calendar-bottom"><strong id="selected-label">${dateLabel(selectedDay)} 선택됨</strong><div class="button-bar">
    ${button("일정 보기","selected-list")}${button("일정 추가","event-new","plus","action-button")}
  </div></div></div>`;
}


function renderLaunchTile(item) {
  const status = deckFeedback?.id === item.id ? deckFeedback : null;
  const text = status?.detail ?? (item.missing ? "대상 확인 필요" : item.kind === "volume" ? `${volume}%` :
    item.kind === "mute" ? (mute ? "켜짐" : "꺼짐") : deckKinds[item.kind][0]);
  const tone = status?.kind === "ok" ? "success" : status?.kind === "error" || item.missing ? "fail" : "";
  return `<button class="deck-tile" style="--chip:${color(item.color)}" data-action="launch" data-id="${esc(item.id)}" aria-label="${esc(item.name)}">
    <i class="deck-icon">${icon(item.kind === "media" && playing ? "pause" : item.icon)}</i>
    <span class="deck-label"><b>${esc(item.name)}</b><small class="${tone}">${esc(text)}</small></span></button>`;
}

function renderDeck() {
  return `<div class="panel-page">${pageHead("실행 덱","")}
    ${state.deck.length ? `<div class="deck-grid" id="deck-grid">${state.deck.map(renderLaunchTile).join("")}</div>` :
    '<div class="card muted">등록된 실행 버튼이 없습니다.</div>'}</div>`;
}

function renderDeckSettings() {
  const editRows = state.deck.map((item,index)=>`<div class="edit-row" data-deck-id="${esc(item.id)}" draggable="true">
    <i class="deck-icon" style="--chip:${color(item.color)}">${icon(item.icon)}</i>
    <span class="edit-name">${esc(item.name)} · ${esc(deckKinds[item.kind][0])}</span>
    ${iconButton("위로","deck-order","up",`data-id="${esc(item.id)}" data-shift="-1" ${index===0 ? "disabled" : ""}`)}
    ${iconButton("아래로","deck-order","down",`data-id="${esc(item.id)}" data-shift="1" ${index===state.deck.length-1 ? "disabled" : ""}`)}
    ${button("편집","deck-item",null,"quiet-button",`aria-label="${esc(item.name)} 편집" data-id="${esc(item.id)}"`)}
    ${button("삭제","deck-remove",null,"quiet-button",`aria-label="${esc(item.name)} 삭제" data-id="${esc(item.id)}"`)}
  </div>`).join("");
  return `<div class="panel-page">${pageHead("덱 설정","",`
    <select class="deck-columns" id="deck-cols" aria-label="덱 열 수">${options({"1":"1","2":"2","3":"3","4":"4","5":"5","6":"6"},state.prefs.cols)}</select>
    ${button("버튼 추가","deck-new","plus","action-button")}`)}
    ${settingNav("deck")}
    ${editRows ? `<div class="deck-edit">${editRows}</div>` : '<div class="card muted">등록된 실행 버튼이 없습니다.</div>'}</div>`;
}

function options(values,chosen) {
  return Object.entries(values).map(([key,label])=>`<option value="${esc(key)}" ${String(chosen)===key ? "selected" : ""}>${esc(label)}</option>`).join("");
}
function field(label, control) {
  return `<label class="field"><span>${label}</span>${control}</label>`;
}
function check(label,name,value) {
  return `<label class="check-row"><input type="checkbox" name="${name}" ${value?"checked":""}> ${label}</label>`;
}
function settingNav(page) {
  return `<nav class="setting-tabs" aria-label="설정 분류">${[
    ["홈 위젯","home","grid"],["달력 설정","calendar","tune"],["덱 설정","deck","edit"],["데이터","data","database"]
  ].map(([label,key,svg])=>button(label,"settings-tab",svg,"quiet-button",`data-tab="${key}" aria-current="${key===page}"`)).join("")}</nav>`;
}
function renderSettings() {
  const prefs = prefsDraft || state.prefs;
  const actions = button("취소","settings-cancel","x")+button("적용","settings-apply","check","action-button");
  if (settingsTab === "home") return `<div class="panel-page">
    ${pageHead("홈 위젯","",button("위젯 추가","widget-gallery","plus","action-button"))}
    ${settingNav("home")}${renderWidgetControls(state.prefs.homeWidgets)}</div>`;
  if (settingsTab === "deck") return renderDeckSettings();
  return `<div class="panel-page">${pageHead("달력 표시 설정","배경과 글자 설정을 바로 미리 볼 수 있습니다.",actions)}
    ${settingNav("calendar")}
    <div class="settings-grid">
      <section class="card">${cardHeading("배경과 글자","tune")}
        <div class="form-grid">
          ${field("패널 배경색",`<input type="color" name="bg" value="${color(prefs.bg)}">`)}
          ${field(`배경 불투명도 <output id="opacity-output">${prefs.opacity}%</output>`,`<input name="opacity" type="range" min="35" max="100" value="${prefs.opacity}">`)}
          ${field("날짜 색",`<input type="color" name="dateColor" value="${color(prefs.dateColor)}">`)}
          ${field("일정 글자 색",`<input type="color" name="textColor" value="${color(prefs.textColor)}">`)}
          ${field("날짜 글자 크기",`<input name="dateSize" type="number" min="9" max="24" value="${prefs.dateSize}">`)}
          ${field("일정 글자 크기",`<input name="textSize" type="number" min="9" max="22" value="${prefs.textSize}">`)}
        </div>
      </section>
      <section class="card">${cardHeading("격자와 강조","calendar")}
        <div class="form-grid">
          ${field("글꼴",`<select name="font">${options({nanumsquare:"나눔스퀘어",system:"시스템 고딕",serif:"명조",mono:"고정폭"},prefs.font)}</select>`)}
          ${field("셀 간격",`<input name="gap" type="number" min="0" max="9" value="${prefs.gap}">`)}
          ${field("시작 요일",`<select name="weekStart">${options({"0":"일요일","1":"월요일"},prefs.weekStart)}</select>`)}
          ${field("이어 보기 주 수",`<select name="weeks">${options({"3":"3주","4":"4주","5":"5주","6":"6주"},prefs.weeks)}</select>`)}
          ${field("지나간 주",`<select name="pastWeeks">${options({"0":"0주","1":"1주","2":"2주"},prefs.pastWeeks)}</select>`)}
          <div class="fields">${check("오늘 강조","today",prefs.today)}${check("주말 강조","weekend",prefs.weekend)}</div>
        </div>
      </section>
      <section class="card span-wide">${cardHeading("미리보기","eye")}
        <div id="style-preview" class="setting-preview"><span>29</span><b>14:00 개발 킥오프</b></div>
      </section>
    </div>
  </div>`;
}
function renderData() {
  const last = state.backup ? esc(state.backup.name) : "내보낸 파일 없음";
  return `<div class="panel-page">${pageHead("데이터 관리","Windows 앱의 로컬 SQLite 저장과 파일 복원 흐름을 시연합니다.")}
  ${settingNav("data")}
  <div class="backup-grid">
    <section class="card">${cardHeading("이 PC의 데이터","database")}
      <ul class="meta-list"><li>일정<strong>${state.events.length}건</strong></li><li>실행 덱<strong>${state.deck.length}개</strong></li><li>최근 내보내기<strong>${last}</strong></li></ul>
      <p>내보낸 시연용 파일을 여기서 다시 열 수 있습니다.</p>${button("백업 내보내기","backup-export","download","action-button")}
    </section>
    <section class="card">${cardHeading("가져오기·복원","upload")}
      <p>다른 PC에서는 일정·덱을 가져오고, 이 PC의 이전 상태로 돌아갈 때는 전체 복원을 선택합니다.</p>
      <div class="button-bar">${button("파일 선택","backup-import","upload","action-button")}${button("예제 백업","sample-backup")}</div>
      <div class="button-bar" style="margin-top:8px">${button("손상 파일 시연","bad-backup","info")}</div>
    </section>
    <section class="card span-wide">${cardHeading("복원 범위","info")}
      <ul class="meta-list"><li>다른 PC에서 가져오기<strong>일정·덱 교체 · 현재 화면 배치 유지</strong></li><li>전체 복원<strong>일정·덱·화면 설정을 백업 시점으로 복원</strong></li></ul>
      ${feedback(dataFeedback)}${rollbackSnapshot ? button('복원 전 상태로 되돌리기','restore-undo','reset') : ''}
    </section>
  </div></div>`;
}
function renderWidgetGrid(widgets) {
  if (!widgets.length) return '<div class="card muted">설정의 홈 위젯에서 표시할 위젯을 추가할 수 있습니다.</div>';
  const cards = homeCards();
  return `<div class="home-grid custom-grid">${widgets.map(widget=>
    `<div class="custom-card" data-card="${widget.key}" data-span="${widget.span}">${cards[widget.key]}</div>`).join("")}</div>`;
}

function renderWidgetControls(widgets) {
  return widgets.length ? `<div class="deck-edit">${widgets.map(({key,span},i)=>`
    <div class="edit-row page-widget-row" data-widget="${key}">
      <i class="setting-icon" style="--chip:#cbb6ff">${icon(galleryWidgets[key][0])}</i>
      <span class="edit-name">${galleryWidgets[key][1]}</span>
      ${button(span===2 ? "전체 폭" : "한 칸","widget-span","","quiet-button",`data-id="${key}" aria-label="${galleryWidgets[key][1]} 폭 변경, 현재 ${span===2 ? "전체 폭" : "한 칸"}"`)}
      ${iconButton(`${galleryWidgets[key][1]} 위로`,"page-widget-order","up",`data-id="${key}" data-shift="-1" ${i===0 ? "disabled" : ""}`)}
      ${iconButton(`${galleryWidgets[key][1]} 아래로`,"page-widget-order","down",`data-id="${key}" data-shift="1" ${i===widgets.length-1 ? "disabled" : ""}`)}
      ${iconButton(`${galleryWidgets[key][1]} 제거`,"page-widget-remove","x",`data-id="${key}"`)}
    </div>`).join("")}</div>` : '<div class="card muted">표시할 위젯을 추가하세요.</div>';
}

function renderUserPage(page) {
  const index = state.pages.indexOf(page);
  const editingControls = pageEdit ? `
    <div class="button-bar page-edit-actions">
      ${button("이름 변경","tab-rename","edit")}
      ${button("탭 왼쪽으로","tab-order","left","quiet-button",`data-shift="-1" ${index===0 ? "disabled" : ""}`)}
      ${button("탭 오른쪽으로","tab-order","right","quiet-button",`data-shift="1" ${index===state.pages.length-1 ? "disabled" : ""}`)}
      ${button("탭 삭제","tab-remove","trash","danger-button")}
    </div>
    ${renderWidgetControls(page.widgets)}` : "";
  return `<div class="panel-page">
    ${pageHead(esc(page.name),`위젯 ${page.widgets.length}개`,
      button(pageEdit ? "편집 완료" : "탭 편집","page-edit",pageEdit ? "check" : "edit")+
      button("위젯 추가","widget-gallery","plus","action-button"))}
    ${editingControls}
    ${page.widgets.length ? renderWidgetGrid(page.widgets) :
      `<div class="card empty-page">${mark("grid")}<h3>이 탭에 위젯을 담아보세요</h3><p>오늘 일정, AI 에이전트, 즐겨찾기 등을 선택할 수 있습니다.</p>${button("위젯 고르기","widget-gallery","plus")}</div>`}
  </div>`;
}
function render() {
  panel.hidden = hiddenPanel;
  panel.classList.toggle("is-editing",editing);
  renderNav();
  renderHead();
  const page = scene === "layout" ? layoutView : scene;
  const view = {home:renderHome,calendar:renderCalendar,deck:renderDeck,settings:renderSettings,data:renderData};
  const custom = currentPage(page);
  canvas.innerHTML = custom ? renderUserPage(custom) : (view[page] || renderHome)();
  const isTab = !editing && (custom || ["home","calendar","deck"].includes(page));
  canvas.setAttribute("role",isTab ? "tabpanel" : "region");
  if (isTab) canvas.setAttribute("aria-labelledby",`tab-${page}`);
  else canvas.removeAttribute("aria-labelledby");
  updateAppearance();
  updateGeometry();
}
function updateAppearance() {
  const p = scene === "settings" && settingsTab === "calendar" && prefsDraft ? prefsDraft : state.prefs;
  panel.style.setProperty("--panel-bg",`rgb(${hexChannels(p.bg)} / ${p.opacity/100})`);
  const sample = $("style-preview");
  if (sample) {
    sample.style.background = `rgb(${hexChannels(p.bg)} / ${p.opacity/100})`;
    sample.style.fontFamily = calendarFont(p.font);
    sample.style.gap = `${p.gap}px`;
    const date = sample.querySelector("span");
    const text = sample.querySelector("b");
    date.style.color = p.dateColor;
    date.style.fontSize = `${p.dateSize}px`;
    text.style.color = p.textColor;
    text.style.fontSize = `${p.textSize}px`;
  }
  if ($("opacity-output")) $("opacity-output").textContent = `${p.opacity}%`;
}

let layoutView = "home";
function available() {
  return {width:stage.clientWidth-16,height:stage.clientHeight-58};
}
function fitBox(box) {
  const area = available();
  const w = clamp(box.w,Math.min(360,area.width),area.width);
  const h = clamp(box.h,Math.min(300,area.height),area.height);
  return {w,h,x:clamp(box.x,8,area.width-w+8),y:clamp(box.y,8,area.height-h+8)};
}
function preset(mode) {
  const area = available();
  const w = Math.min(mode === "narrow" ? 448 : 760,area.width - (area.width > 820 ? 74 : area.width > 530 ? 65 : 0));
  const h = Math.min(mode === "narrow" ? 525 : 560,area.height);
  return fitBox({w,h,x:stage.clientWidth-w-(area.width>820 ? 31 : 16),y:Math.max(8,(area.height-h)/2+8)});
}
function updateGeometry() {
  if (!rect) return;
  Object.assign(panel.style,{left:`${rect.x}px`,top:`${rect.y}px`,width:`${rect.w}px`,height:`${rect.h}px`});
  panel.style.setProperty("--panel-height",`${rect.h}px`);
  const mode = rect.w-2 >= 700 ? "2열 홈" : "1열 홈";
  $("panel-dimensions").textContent = `${Math.round(rect.w)} × ${Math.round(rect.h)} · ${mode}`;
  document.querySelectorAll("[data-mode]").forEach(el=>el.setAttribute("aria-pressed",String(el.dataset.mode===presetMode)));
  const grid = $("deck-grid");
  if (grid) grid.style.setProperty("--cols",String(clamp(Math.floor((rect.w-48)/142),1,state.prefs.cols)));
  updateTabOverflow();
}
function updateTabOverflow() {
  const strip = head.querySelector(".panel-tabs");
  if (!strip || panel.hidden) return;
  const overflow = $("tab-overflow");
  const tabs = [...strip.children];
  const focused = document.activeElement;
  const style = getComputedStyle(strip);
  const gap = parseFloat(style.columnGap);
  const padding = parseFloat(style.paddingLeft) + parseFloat(style.paddingRight);
  const spaceForOverflow = overflow.hidden ? 0 : overflow.getBoundingClientRect().width +
    parseFloat(getComputedStyle(strip.parentElement).columnGap);
  tabs.forEach(tab=>tab.hidden=false);
  const widths = tabs.map((tab,i)=>tab.getBoundingClientRect().width + (i ? gap : 0));
  const total = widths.reduce((sum,width)=>sum+width,padding);
  const hasOverflow = tabs.length > 3 && total > strip.clientWidth + spaceForOverflow;
  overflow.hidden = !hasOverflow;
  let used = padding;
  const available = strip.clientWidth;
  tabs.forEach((tab,i)=>{
    used += widths[i];
    tab.hidden = i >= 3 && used > available;
  });
  overflow.classList.toggle("active",tabs.some(tab=>tab.hidden && tab.dataset.route === scene));
  if (tabs.includes(focused) && focused.hidden) overflow.focus();

  const picker = $("tab-picker");
  if (picker.hidden) return;
  if (menu === "tabs" && !hasOverflow) {
    closeTabPicker();
    return;
  }
  const anchor = menu === "all-tabs" ? $("panel-menu-trigger") : overflow;
  picker.style.setProperty("--picker-end",`${anchor.getBoundingClientRect().right-head.getBoundingClientRect().left}px`);
  if (menu === "tabs" || !$("tab-search-results").childElementCount) renderPickerResults($("tab-search").value);
}

function navigate(target, updateHash = true) {
  if (!scenarios.some(item=>item[0]===target) && !currentPage(target)) target = "home";
  const last = scene;
  if (editing && target !== "layout") finishLayout(false,false);
  if (target === "layout") {
    layoutView = ["home","calendar","deck"].includes(last) || currentPage(last) ? last : layoutView;
    if (!editing) {editing=true;beforeEdit={rect:{...rect},mode:presetMode};}
  }
  if (target !== last && target !== "layout" && last !== "layout") pageEdit = false;
  if (target === "settings" && last !== "settings") prefsDraft = clone(state.prefs);
  if (target !== "settings") prefsDraft = null;
  scene = target;
  hiddenPanel = false;
  menu = "";
  if (updateHash) history.replaceState(null,"",`#${target}`);
  render();
  if (target !== last) canvas.scrollTop = 0;
}
function finishLayout(apply, withNavigation = true) {
  if (!editing) return;
  if (apply) {
    state.layout = {...rect};
    persist();
    notice("패널 배치를 적용했습니다.");
  } else {
    rect = fitBox(beforeEdit.rect);
    presetMode = beforeEdit.mode;
    if (withNavigation) notice("배치 변경을 취소했습니다.");
  }
  editing = false;
  beforeEdit = null;
  dragging = null;
  if (withNavigation) navigate(layoutView);
}


function selectDate(date) {
  selectedDay = date;
  canvas.querySelectorAll("[data-day]").forEach(cell=>{
    const selected = cell.dataset.day === date;
    cell.classList.toggle("selected",selected);
    cell.querySelector(".day-num").setAttribute("aria-pressed",String(selected));
  });
  if ($("selected-label")) $("selected-label").textContent = `${dateLabel(date)} 선택됨`;
}
function openDay(date) {
  selectDate(date);
  const list = eventsFor(date);
  modal(dateLabel(date),`일정 ${list.length}건`,`
    <div class="day-agenda">${list.map(event=>`<button type="button" class="day-agenda-row" data-action="event-edit" data-id="${esc(event.id)}" style="--event:${color(event.color)}"><span class="day-agenda-time">${esc(event.time || "종일")}</span><span class="day-agenda-copy"><b>${esc(event.title)}</b>${event.notes ? `<small>${esc(event.notes)}</small>` : ""}</span>${mark("right")}</button>`).join("") || '<div class="card muted">등록된 일정이 없습니다.</div>'}</div>
    <div class="dialog-actions">${button("닫기","close-dialog")}${button("일정 추가","event-new","plus","action-button",`data-date="${date}"`)}</div>`);
}
function confirmDelete(title,name,remove) {
  modal(title,esc(name),`<form><div class="dialog-actions">${button("취소","close-dialog")}<button type="submit" class="danger-button">삭제</button></div></form>`,remove);
}
function saved(message) {
  persist();dialog.close();render();notice(message);
}
function editEvent(date,event) {
  modal(event ? "일정 수정" : "일정 추가",dateLabel(date),`<form>
    ${field("일정 제목",`<input name="title" maxlength="90" required autofocus value="${esc(event?.title)}" placeholder="예: 다음 주 작업 계획">`)}
    <div class="form-grid">${field("시간 · 비우면 종일",`<input name="time" type="time" value="${esc(event?.time)}">`)}${field("표시 색",`<input name="color" type="color" value="${color(event?.color)}">`)}</div>
    ${field("내용",`<textarea name="notes" maxlength="480" placeholder="필요한 사항을 적어 두세요.">${esc(event?.notes)}</textarea>`)}
    <div class="dialog-actions">${event ? button("삭제","event-remove","trash","danger-button leading",`data-id="${esc(event.id)}"`) : ""}${button("취소","close-dialog","x")}<button type="submit" class="action-button">${icon("check")} 저장</button></div>
  </form>`,data=>{
    const title=data.get("title").trim();
    if (!title) {notice("일정 제목을 입력하세요.","error");return;}
    const entry={id:event?.id||id(),date,title,time:data.get("time"),notes:data.get("notes").trim(),color:data.get("color")};
    if (event) state.events[state.events.indexOf(event)]=entry;
    else state.events.push(entry);
    saved(event ? "일정을 수정했습니다." : "일정을 추가했습니다.");
  });
}
function editDeckItem(item) {
  const kind=item?.kind || "app";
  modal(item ? "버튼 편집" : "버튼 추가","지정한 대상은 브라우저에서 실행 요청으로 시연합니다.",`<form id="deck-form">
    ${field("버튼 이름",`<input name="name" maxlength="35" required autofocus value="${esc(item?.name)}" placeholder="예: 프로젝트 폴더">`)}
    <div class="form-grid">
    ${field("동작",`<select name="kind" id="deck-kind">${options(Object.fromEntries(Object.entries(deckKinds).map(([key,value])=>[key,value[0]])),kind)}</select>`)}
    ${field("아이콘",`<select name="icon">${options(iconOptions,item?.icon||"code")}</select>`)}
    </div>
    <div id="deck-target" ${deckKinds[kind][2] ? "" : "hidden"}>${field("대상 경로 또는 주소",`<input name="target" maxlength="250" value="${esc(item?.target)}" ${deckKinds[kind][2] ? "required" : ""} placeholder="예: C:\\Demo\\DayBox 또는 https://example.com">`)}</div>
    <div class="form-grid">${field("아이콘 바탕색",`<input name="color" type="color" value="${color(item?.color)}">`)}${check("홈 즐겨찾기","favorite",item?.favorite)}</div>
    <div class="dialog-actions">${item ? button("삭제","deck-remove","trash","danger-button leading",`data-id="${esc(item.id)}"`) : ""}${button("취소","close-dialog","x")}<button type="submit" class="action-button">${icon("check")} 저장</button></div>
  </form>`,data=>{
    const name=data.get("name").trim();
    const kind=data.get("kind");
    const target=deckKinds[kind][2] ? data.get("target").trim() : "";
    if (!name || (deckKinds[kind][2] && !target)) {notice("이름과 대상을 확인하세요.","error");return;}
    if (kind==="url" && !/^https?:\/\/[^/\s]+/i.test(target)) {notice("http:// 또는 https:// 주소를 입력하세요.","error");return;}
    const next={id:item?.id||id(),name,kind,target,icon:data.get("icon"),color:data.get("color"),favorite:data.has("favorite"),missing:/\\missing\\/i.test(target)};
    if (item) state.deck[state.deck.indexOf(item)]=next;
    else state.deck.push(next);
    deckFeedback=null;
    saved(item ? "실행 버튼을 수정했습니다." : "실행 버튼을 추가했습니다.");
  });
}
function launch(item) {
  if (!item) return;
  const {kind,name,target}=item;
  const reason=item.missing || (deckKinds[kind][2] && !target.trim()) ? "대상을 찾지 못했습니다. 덱 편집에서 경로를 다시 지정하세요." :
    item.needsConfirmation ? "이 PC에서 실행 경로를 확인하고 버튼을 다시 저장하세요." : "";
  if (reason) deckFeedback={id:item.id,kind:"error",text:`${name} · ${reason}`,detail:reason};
  else {
    let detail=`열기 요청 · ${target}`;
    if (kind==="volume") {volume=clamp(volume+10,0,100);detail=`볼륨 ${volume}%`;}
    if (kind==="mute") {mute=!mute;detail=`음소거 ${mute ? "켜짐" : "꺼짐"}`;}
    if (kind==="media") {playing=!playing;detail=playing ? "재생" : "일시정지";}
    deckFeedback={id:item.id,kind:"ok",text:`${name} · ${detail} (시연)`,detail:deckKinds[kind][2] ? "열기 요청 (시연)" : detail};
  }
  render();notice(deckFeedback.text,deckFeedback.kind);
}
function swap(list,index,offset) {
  const next=index+offset;
  if (index>=0 && next>=0 && next<list.length) [list[index],list[next]]=[list[next],list[index]];
}
function snapshot() {
  return {format:"DayBox Storyboard",version:1,savedAt:new Date().toISOString(),events:clone(state.events),deck:clone(state.deck),prefs:clone(state.prefs),pages:clone(state.pages),layout:state.layout};
}
let rollbackSnapshot=null;
function dataStatus(text,kind="ok") {dataFeedback={text,kind};render();notice(text,kind);}
function exportBackup() {
  const data=snapshot();
  const name=`DayBox-${data.savedAt.slice(0,10)}-${data.savedAt.slice(11,19).replaceAll(":","")}.daybox-demo`;
  const url=URL.createObjectURL(new Blob([JSON.stringify(data,null,2)],{type:"application/json"}));
  const link=document.createElement("a");
  link.href=url;link.download=name;document.body.append(link);link.click();link.remove();
  setTimeout(()=>URL.revokeObjectURL(url),1500);
  state.backup={name,date:data.savedAt};persist();
  dataStatus("시연용 백업 내보내기를 요청했습니다.");
}
function validPrefs(p) {
  if(!p || ![p.bg,p.dateColor,p.textColor].every(isColor))return false;
  const bounds={opacity:[35,100],dateSize:[9,24],textSize:[9,22],gap:[0,9],weekStart:[0,1],weeks:[3,6],pastWeeks:[0,2],cols:[1,6]};
  return Object.entries(bounds).every(([key,[a,b]])=>Number.isInteger(p[key])&&p[key]>=a&&p[key]<=b)
    && ["nanumsquare","system","serif","mono"].includes(p.font) && ["rolling","month"].includes(p.view)
    && validWidgets(p.homeWidgets);
}
function validWidgets(widgets) {
  return Array.isArray(widgets) && new Set(widgets.map(widget=>widget?.key)).size===widgets.length
    && widgets.every(widget=>widget && Object.hasOwn(galleryWidgets,widget.key) && [1,2].includes(widget.span));
}
function validPages(pages) {
  if (pages === undefined) return true;
  return Array.isArray(pages) && pages.every(page => page && typeof page.id==="string" && /^page-[\w-]+$/.test(page.id)
    && typeof page.name==="string" && page.name.length>0 && page.name.length<=24 && validWidgets(page.widgets))
    && new Set(pages.map(page=>page.id)).size===pages.length;
}
function offerRestore(data,name) {
  if (data?.format!=="DayBox Storyboard") throw Error("시연용 DayBox 백업 파일인지 확인하세요.");
  if(data.version!==1) throw Error("이 스토리보드에서 열 수 없는 백업 버전입니다.");
  data.prefs = normalizePrefs(data.prefs);
  const strings=(obj,keys)=>keys.every(key=>typeof obj[key]==="string");
  const valid=(list,each)=>Array.isArray(list)&&list.length<=2000&&list.every(item=>item&&each(item))
    &&new Set(list.map(item=>item.id)).size===list.length;
  if(!valid(data.events,item=>strings(item,["id","date","title","time","notes"])&&/^\d{4}-\d{2}-\d{2}$/.test(item.date)&&keyDate(at(item.date))===item.date&&isColor(item.color))
    ||!valid(data.deck,item=>strings(item,["id","kind","icon","name","target"])&&Object.hasOwn(deckKinds,item.kind)&&Object.hasOwn(iconOptions,item.icon)&&isColor(item.color))
    ||!validPrefs(data.prefs)||!validPages(data.pages)||!Number.isFinite(Date.parse(data.savedAt))||(data.layout && !["x","y","w","h"].every(key=>Number.isFinite(data.layout[key]))))
      throw Error("백업 내용이 손상됐거나 올바르지 않습니다.");
  restoreFile={data,name};restoringMode="transfer";showRestore();
}
function showRestore() {
  const {data,name}=restoreFile;
  const transfer=restoringMode==="transfer";
  const stamp=new Date(data.savedAt).toLocaleString("ko-KR",{timeZone:"Asia/Seoul"});
  modal("가져오기·복원 확인",esc(name),`<form>
    <div class="segment" role="group" aria-label="복원 방식">${button("다른 PC에서 가져오기","restore-mode","","",`data-choice="transfer" aria-pressed="${transfer}"`)}${button("전체 복원","restore-mode","","",`data-choice="full" aria-pressed="${!transfer}"`)}</div>
    <ul class="meta-list"><li>백업 시각<strong>${esc(stamp)}</strong></li><li>일정<strong>${state.events.length} → ${data.events.length}건</strong></li><li>실행 덱<strong>${state.deck.length} → ${data.deck.length}개</strong></li><li>화면 설정<strong>${transfer?"현재 PC 설정 유지":"백업 시점으로 복원"}</strong></li></ul>
    <div class="notice">선택한 범위의 데이터가 교체됩니다. 적용 전에 현재 상태를 시연용 안전 복사본으로 보존합니다.</div>
    <div class="dialog-actions">${button("취소","close-dialog","x")}<button type="submit" class="action-button">${icon("check")} ${transfer?"가져오기":"전체 복원"}</button></div></form>`,()=>{
      rollbackSnapshot=snapshot();
      state.events=clone(data.events);state.deck=clone(data.deck);
      if(transfer) state.deck=state.deck.map(item=>({...item,needsConfirmation:deckKinds[item.kind][2]&&item.kind!=="url"}));
      else {state.prefs=clone(data.prefs);state.pages=clone(data.pages||[]);restoreLayout(data.layout);}
      persist();dialog.close();deckFeedback=null;
      dataStatus(transfer?"일정·실행 덱을 가져왔습니다. 화면 설정을 유지했습니다.":"일정·덱·화면 설정의 전체 복원을 완료했습니다.");
  });
}
function restoreLayout(layout) {
  state.layout=layout; presetMode=layout?"custom":"wide";rect=layout?fitBox(layout):preset("wide");
}
function undoRestore() {
  if (!rollbackSnapshot)return;
  const saved=rollbackSnapshot;
  Object.assign(state,{events:saved.events,deck:saved.deck,prefs:saved.prefs,pages:saved.pages});
  restoreLayout(saved.layout);rollbackSnapshot=null;persist();dataStatus("가져오기·복원 이전 상태로 되돌렸습니다.");
}
function changeCalendar(direction) {
  const date=at(calendarCursor);
  calendarCursor=keyDate(state.prefs.view==="month" ? new Date(date.getFullYear(),date.getMonth()+direction,1,12) : plusDays(date,direction*7));
  selectedDay=calendarCursor;render();
}
function updatePrefs(input) {
  const key=input.name;
  if(!key||!prefsDraft)return;
  if(!Object.hasOwn(prefsDraft,key))return;
  if(typeof prefsDraft[key]==="boolean")prefsDraft[key]=input.checked;
  else if(typeof prefsDraft[key]==="number") {
    if(!input.value)return;
    prefsDraft[key]=clamp(Math.round(Number(input.value)),input.min?Number(input.min):0,input.max?Number(input.max):100);
  }else prefsDraft[key]=input.value;
  updateAppearance();
}
const findEvent=key=>state.events.find(event=>event.id===key);
const findDeck=key=>state.deck.find(item=>item.id===key);
function editTab(page) {
  modal(page ? "탭 이름 변경" : "새 탭",page ? "" : "위젯을 담을 새 화면에 이름을 붙이세요.",`<form>
    ${field("탭 이름",`<input name="name" required maxlength="24" autofocus value="${esc(page?.name)}" placeholder="예: 작업, 집, 이동">`)}
    <div class="dialog-actions">${button("취소","close-dialog","x")}<button class="action-button" type="submit">${page ? "저장" : "탭 만들기"}</button></div>
  </form>`,data=>{
    const name = data.get("name").trim();
    if (!name) {notice("탭 이름을 입력하세요.","error");return;}
    if (page) {
      page.name = name;
      saved("탭 이름을 변경했습니다.");
      return;
    }
    const next = {id:`page-${id()}`,name,widgets:[]};
    state.pages.push(next);
    persist();dialog.close();navigate(next.id);
    if (matchMedia("(max-width: 900px)").matches) stage.scrollIntoView({block:"start"});
    notice("탭을 만들었습니다. 위젯을 추가할 수 있습니다.");
  });
}
function renderPickerResults(query) {
  const search = query.trim().normalize("NFC").toLocaleLowerCase("ko-KR");
  const groups = menu === "all-tabs" ? [["기본 탭",scenarios.slice(0,3)],["사용자 탭",userTabs()]] :
    [["",userTabs().filter(([route])=>$(`tab-${route}`).hidden)]];
  const results = groups.map(([label,tabs])=>{
    const matches = tabs.filter(([, ,name])=>name.normalize("NFC").toLocaleLowerCase("ko-KR").includes(search));
    if (!matches.length) return "";
    return `<section>${label ? `<h3>${label}</h3>` : ""}${matches.map(([route,symbol,name])=>
      `<button type="button" class="tab-result" data-action="tab-switch" data-tab="${route}" aria-current="${scene===route ? "page" : "false"}">
        ${mark(symbol)}<span>${esc(name)}</span>${scene===route ? '<small>현재 탭</small>' : mark("right")}
      </button>`).join("")}</section>`;
  }).join("");
  $("tab-search-results").innerHTML = results || '<p class="empty" role="status">일치하는 탭이 없습니다.</p>';
}
function closeTabPicker(restoreFocus = true) {
  const anchorId = menu === "all-tabs" ? "panel-menu-trigger" : "tab-overflow";
  menu = "";
  renderHead();
  if (restoreFocus) focusTab(scene,anchorId);
}
function focusTab(tab, preferredId) {
  const targets = [preferredId && $(preferredId),$(`tab-${tab}`),$("tab-overflow"),$("panel-menu-trigger")];
  targets.find(target=>target && !target.hidden)?.focus();
}
function switchPickedTab(tab) {
  navigate(tab);
  focusTab(tab);
}
function showGallery(page) {
  const present = new Set(page.widgets.map(widget=>widget.key));
  modal("위젯 추가",esc(page.name),`<div class="gallery-grid">${Object.entries(galleryWidgets).map(([key,[symbol,label]])=>
    button(`<span>${label}<small>${present.has(key) ? "추가됨" : `${esc(page.name)}에 추가`}</small></span>`,"widget-add",symbol,"gallery-option",
      `data-id="${key}" ${present.has(key) ? "disabled" : ""}`)).join("")}</div>
    <div class="dialog-actions">${button("닫기","close-dialog")}</div>`);
}
function activeWidgetPage() {
  return scene === "settings" && settingsTab === "home" ? {name:"홈",widgets:state.prefs.homeWidgets} : currentPage();
}
function editPageWidgets(update) {
  const page = activeWidgetPage();
  if (!page) return;
  update(page.widgets);
  persist();
  render();
}
const actions={
  preset:({mode})=>{presetMode=mode;rect=preset(mode);updateGeometry();notice(mode==="wide"?"넓은 패널로 전환했습니다.":"좁은 패널로 전환했습니다.");},
  "desktop-icon":({name},element)=>{stage.querySelectorAll(".desktop-shortcuts button").forEach(button=>button.classList.toggle("selected",button===element));$("stage-status").textContent=`${name} 선택 · 바탕화면 시연`;},
  menu:()=>{menu=menu?"":"panel";renderHead();},
  tray:()=>{if(hiddenPanel){hiddenPanel=false;render();notice("패널을 표시했습니다.");}else if(!editing){menu=menu?"":"tray";renderHead();}},
  hide:()=>{hiddenPanel=true;menu="";render();notice("패널을 숨겼습니다. 작업 표시줄의 DayBox 아이콘을 누르면 복원됩니다.");},
  settings:()=>{settingsTab="home";navigate("settings");},
  data:()=>navigate("data"),
  "layout-start":()=>navigate("layout"),
  "layout-cancel":()=>finishLayout(false),
  "layout-apply":()=>finishLayout(true),
  "layout-reset":()=>{restoreLayout(null);menu="";persist();render();notice("기본 위치와 크기로 돌아갔습니다.");},
  "tab-new":()=>editTab(),
  "tab-picker":({scope})=>{
    if(menu === "tabs") {closeTabPicker();return;}
    menu = scope === "all" ? "all-tabs" : "tabs";
    renderHead();
    $("tab-search").focus();
  },
  "tab-switch":({tab})=>switchPickedTab(tab),
  "page-edit":()=>{pageEdit=!pageEdit;render();},
  "tab-rename":()=>editTab(currentPage()),
  "tab-order":({shift})=>{swap(state.pages,state.pages.indexOf(currentPage()),Number(shift));persist();render();},
  "tab-remove":()=>{
    const page=currentPage();
    if(page)confirmDelete("탭을 삭제할까요?",page.name,()=>{
      state.pages=state.pages.filter(item=>item!==page);persist();dialog.close();navigate("home");
      notice("탭을 삭제했습니다.");
    });
  },
  "widget-gallery":()=>{const page=activeWidgetPage();if(page)showGallery(page);},
  "widget-add":({id})=>{
    const page=activeWidgetPage();
    if(!page || page.widgets.some(widget=>widget.key===id))return;
    editPageWidgets(widgets=>widgets.push({key:id,span:scene!=="settings"&&["ai","system"].includes(id)?2:1}));
    dialog.close();notice(`${galleryWidgets[id][1]} 위젯을 추가했습니다.`);
  },
  "widget-span":({id})=>editPageWidgets(widgets=>{
    const widget=widgets.find(item=>item.key===id);widget.span=widget.span===1?2:1;
  }),
  "page-widget-order":({id,shift})=>editPageWidgets(widgets=>swap(widgets,widgets.findIndex(widget=>widget.key===id),Number(shift))),
  "page-widget-remove":({id})=>editPageWidgets(widgets=>widgets.splice(widgets.findIndex(widget=>widget.key===id),1)),
  "calendar-view":({view})=>{state.prefs.view=view;persist();render();},
  "calendar-prev":()=>changeCalendar(-1),
  "calendar-next":()=>changeCalendar(1),
  "calendar-today":()=>{calendarCursor=demoDate;selectedDay=demoDate;render();},
  "select-day":({date})=>selectDate(date),
  "selected-list":()=>openDay(selectedDay),
  "day-list":({date})=>openDay(date),
  "event-new":({date})=>editEvent(date||selectedDay),
  "event-edit":({id})=>{const event=findEvent(id);if(event)editEvent(event.date,event);},
  "event-remove":({id})=>{const event=findEvent(id);if(event)confirmDelete("일정을 삭제할까요?",event.title,()=>{
    state.events=state.events.filter(item=>item.id!==id);saved("일정을 삭제했습니다.");
  });},
  launch:({id})=>launch(findDeck(id)),
  "deck-new":()=>editDeckItem(),
  "deck-item":({id})=>editDeckItem(findDeck(id)),
  "deck-order":({id,shift})=>{swap(state.deck,state.deck.findIndex(item=>item.id===id),Number(shift));persist();render();notice("버튼 순서를 변경했습니다.");},
  "deck-remove":({id})=>{const item=findDeck(id);if(item)confirmDelete("버튼을 삭제할까요?",item.name,()=>{
    state.deck=state.deck.filter(item=>item.id!==id);saved("실행 버튼을 삭제했습니다.");
  });},
  session:({tool,name})=>modal("AI 세션 다시 열기",`${esc(tool)} · ${esc(name)}`,`<p class="dialog-note">설치된 앱에서 해당 세션 ID를 여는 흐름의 시연입니다.</p><div class="dialog-actions">${button("닫기","close-dialog")}${button("세션 열기 시연","session-open","external","action-button",`data-name="${esc(name)}"`)}</div>`),
  "session-open":({name})=>{dialog.close();notice(`${name} 세션 열기 요청 (시연)`);},
  "settings-tab":({tab})=>{if(tab==="data")navigate("data");else{settingsTab=tab;navigate("settings");}},
  "settings-apply":()=>{state.prefs={...prefsDraft,homeWidgets:state.prefs.homeWidgets,cols:state.prefs.cols};persist();navigate("calendar");notice("표시 설정을 저장했습니다.");},
  "settings-cancel":()=>{navigate("calendar");notice("설정 변경을 취소했습니다.");},
  "backup-export":()=>exportBackup(),
  "backup-import":()=>{$("file-input").value="";$("file-input").click();},
  "sample-backup":()=>{const d=defaults();offerRestore({format:"DayBox Storyboard",version:1,savedAt:"2026-11-28T11:15:00+09:00",events:d.events.slice(0,6),deck:d.deck.slice(0,5),prefs:{...d.prefs,opacity:77},layout:{w:550,h:482,x:70,y:45}},"DayBox-예제.daybox-demo");},
  "bad-backup":()=>dataStatus("백업을 읽을 수 없습니다. 손상된 파일입니다. 현재 데이터를 유지했습니다.","error"),
  "restore-mode":({choice})=>{restoringMode=choice;showRestore();},
  "restore-undo":()=>undoRestore(),
  "close-dialog":()=>dialog.close(),
  reset:()=>modal("시연을 초기화할까요?","추가한 일정, 버튼, 표시 설정을 시연 시작 상태로 되돌립니다.",`<form><div class="dialog-actions">${button("취소","close-dialog")}<button class="action-button" type="submit">초기화</button></div></form>`,()=>{
    state=defaults();restoreLayout(null);editing=false;beforeEdit=null;pageEdit=false;deckFeedback=null;dataFeedback=null;rollbackSnapshot=null;
    selectedDay=demoDate;calendarCursor=demoDate;volume=42;mute=false;playing=false;
    persist();dialog.close();navigate("home");notice("시연 데이터를 초기화했습니다.");
  })
};

document.addEventListener("click",event=>{
  const route=event.target.closest("[data-route]");
  if(route){
    event.preventDefault();
    const showStage = route.closest("#story-nav") && matchMedia("(max-width: 900px)").matches;
    navigate(route.dataset.route);
    if (showStage) {
      requestAnimationFrame(() => {
        document.querySelector(".stage-frame").scrollIntoView({block:"start"});
      });
    }
    return;
  }
  const control=event.target.closest("[data-action]");
  if ((menu === "tabs" || menu === "all-tabs") && !event.target.closest("#tab-picker, #tab-overflow")) {
    const toggle = menu === "all-tabs" && control?.id === "panel-menu-trigger";
    if(toggle){closeTabPicker();return;}
    closeTabPicker(false);
  }
  if(control && Object.hasOwn(actions,control.dataset.action)){actions[control.dataset.action](control.dataset,control);return;}
  if(menu && !event.target.closest(".panel-menu")){menu="";renderHead();}
});
document.addEventListener("dblclick",event=>{
  const day=event.target.closest("[data-action=select-day]");
  if(day&&!editing)editEvent(day.dataset.date);
});
document.addEventListener("input",event=>{
  if(event.target.id==="tab-search")renderPickerResults(event.target.value);
  if(scene==="settings"&&canvas.contains(event.target))updatePrefs(event.target);
});
document.addEventListener("change",event=>{
  if(event.target.id==="deck-cols"){state.prefs.cols=Number(event.target.value);persist();updateGeometry();}
  if(event.target.id==="deck-kind"){
    const form=$("deck-form"),kind=deckKinds[event.target.value];
    $("deck-target").hidden=!kind[2];form.elements.target.required=kind[2];form.elements.icon.value=kind[1];
  }
});
dialog.addEventListener("submit",event=>{event.preventDefault();modalSubmit?.(new FormData(event.target));});
head.addEventListener("submit",event=>{
  if(event.target.id !== "tab-picker")return;
  event.preventDefault();
  const first = $("tab-search-results").querySelector("[data-tab]");
  if(first)switchPickedTab(first.dataset.tab);
});
dialog.addEventListener("close",()=>{modalSubmit=null;if(priorFocus?.isConnected)priorFocus.focus();});
$("file-input").addEventListener("change",async event=>{
  const file=event.target.files?.[0];
  if(!file)return;
  if(file.size>5_000_000){dataStatus("시연용 백업은 5MB 이하 파일을 열 수 있습니다.","error");return;}
  try{offerRestore(JSON.parse(await file.text()),file.name);}
  catch(error){dataStatus(error instanceof SyntaxError?"시연용 백업을 읽을 수 없습니다.":error.message,"error");}
});

panel.addEventListener("pointerdown",event=>{
  const grip=event.target.closest("[data-drag]");
  if(!editing||!grip||event.button!==0)return;
  event.preventDefault();grip.setPointerCapture(event.pointerId);
  dragging={edge:grip.dataset.drag,x:event.clientX,y:event.clientY,box:{...rect}};
});
panel.addEventListener("pointermove",event=>{
  if(!dragging)return;
  const {edge,x,y,box}=dragging, dx=event.clientX-x, dy=event.clientY-y;
  if(edge==="move")rect=fitBox({...box,x:box.x+dx,y:box.y+dy});
  else {
    const bounds=available(), minW=Math.min(360,bounds.width), minH=Math.min(300,bounds.height), next={...box};
    if(edge.includes("e"))next.w=clamp(box.w+dx,minW,bounds.width+8-box.x);
    if(edge.includes("s"))next.h=clamp(box.h+dy,minH,bounds.height+8-box.y);
    if(edge.includes("w")){next.x=clamp(box.x+dx,8,box.x+box.w-minW);next.w=box.x+box.w-next.x;}
    if(edge.includes("n")){next.y=clamp(box.y+dy,8,box.y+box.h-minH);next.h=box.y+box.h-next.y;}
    rect=fitBox(next);
  }
  presetMode="custom";updateGeometry();
});
for(const type of ["pointerup","pointercancel","lostpointercapture"])panel.addEventListener(type,()=>{dragging=null;});
document.addEventListener("keydown",event=>{
  const tab=event.target.closest(".panel-tabs [role=tab]");
  if (tab && ["ArrowLeft","ArrowRight","Home","End"].includes(event.key)) {
    const tabs=[...tab.parentElement.querySelectorAll("[role=tab]:not([hidden])")];
    const selected=event.key==="Home" ? tabs[0] : event.key==="End" ? tabs.at(-1) :
      tabs[(tabs.indexOf(tab)+(event.key==="ArrowRight"?1:-1)+tabs.length)%tabs.length];
    event.preventDefault();navigate(selected.dataset.route);
    $(`tab-${selected.dataset.route}`).focus();
    return;
  }
  if(event.key==="Escape"&&editing&&!dialog.open)finishLayout(false);
  if(event.key==="Escape"&&(menu === "tabs" || menu === "all-tabs")) {
    event.preventDefault();closeTabPicker();
  } else if(event.key==="Escape"&&menu){menu="";renderHead();}
  const shifts={ArrowLeft:[-1,0],ArrowRight:[1,0],ArrowUp:[0,-1],ArrowDown:[0,1]};
  if(editing&&event.target.closest(".move-grip")&&shifts[event.key]){
    const [dx,dy]=shifts[event.key], speed=event.shiftKey?10:1;
    event.preventDefault();
    rect=fitBox(event.altKey?{...rect,w:rect.w+dx*speed,h:rect.h+dy*speed}:{...rect,x:rect.x+dx*speed,y:rect.y+dy*speed});
    presetMode="custom";updateGeometry();
  }
});
canvas.addEventListener("dragstart",event=>{
  const row=event.target.closest("[data-deck-id]");
  if(!row)return;
  deckDragId=row.dataset.deckId;event.dataTransfer.setData("text/plain",deckDragId);event.dataTransfer.effectAllowed="move";
});
canvas.addEventListener("dragover",event=>{if(deckDragId&&event.target.closest("[data-deck-id]"))event.preventDefault();});
canvas.addEventListener("drop",event=>{
  const row=event.target.closest("[data-deck-id]");
  if(!row||!deckDragId||row.dataset.deckId===deckDragId)return;
  event.preventDefault();
  const from=state.deck.findIndex(item=>item.id===deckDragId), to=state.deck.findIndex(item=>item.id===row.dataset.deckId);
  const [item]=state.deck.splice(from,1);state.deck.splice(to,0,item);deckDragId=null;persist();render();notice("버튼 순서를 변경했습니다.");
});
canvas.addEventListener("dragend",()=>{deckDragId=null;});
document.querySelectorAll("i[data-icon]").forEach(el=>el.innerHTML=icon(el.dataset.icon));
panel.querySelector(".resize-handles").innerHTML=["n","s","w","e","nw","ne","sw","se"].map(edge=>`<span class="resize-handle ${edge}" data-drag="${edge}"></span>`).join("");
new ResizeObserver(()=>{if(rect){rect=presetMode==="custom"?fitBox(rect):preset(presetMode);updateGeometry();}}).observe(stage);
window.addEventListener("hashchange",()=>navigate(location.hash.slice(1),false));
if(state.layout)presetMode="custom";
rect=state.layout?fitBox(state.layout):preset("wide");
navigate(location.hash.slice(1)||"home",false);
setInterval(tickClocks,1000);

})();

