(() => {

"use strict";

const $ = (id) => document.getElementById(id);
const stage = $("desktop");
const panel = $("box-panel");
const head = $("panel-head");
const canvas = $("panel-canvas");
const dialog = $("dialog");
const deckContext = $("deck-context");
const processContext = $("process-context");
const storageKey = "daybox.storyboard.1";
const weatherConsentKey = "daybox.storyboard.weather-location";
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
  battery:"<rect x='2' y='6' width='18' height='12' rx='2'/><path d='M22 10v4M6 10v4m4-4v4m4-4v4'/>",
  keyboard:"<rect x='2' y='6' width='20' height='12' rx='2'/><path d='M6 10h.01m4 0h.01m4 0h.01m4 0h.01M6 14h.01m4 0h8'/>",
  mouse:"<rect x='6' y='2' width='12' height='20' rx='6'/><path d='M12 6v4'/>",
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
  sun:"<circle cx='12' cy='12' r='5'/><path d='M12 2v2M12 20v2M2 12h2M20 12h2M5 5l1.5 1.5m11 11L19 19m0-14-1.5 1.5m-11 11L5 19'/>",
  moon:"<path d='M20 15.5A8.7 8.7 0 0 1 8.5 4 8.7 8.7 0 1 0 20 15.5Z'/>",
  cloud:"<path d='M7 18h10a4 4 0 1 0-.6-8A5.5 5.5 0 0 0 6 11a3.6 3.6 0 0 0 1 7Z'/>",
  fog:"<path d='M5 11a3 3 0 0 1 2-2 5 5 0 0 1 9-.5 3.5 3.5 0 0 1 4 3M4 15h16M7 19h10'/>",
  rain:"<path d='M6 15a3 3 0 0 1 .5-6 5 5 0 0 1 9.5-1 3.5 3.5 0 1 1 2.5 7M9 16l-2 4m7-4-2 4m7-4-2 4'/>",
  snow:"<path d='M12 2v20M3.3 7l17.4 10M3.3 17 20.7 7M9 4l3 3 3-3M9 20l3-3 3 3'/>",
  locate:"<circle cx='12' cy='12' r='6'/><circle cx='12' cy='12' r='2'/><path d='M12 3v3m0 12v3M3 12h3m12 0h3'/>",
  file:"<path d='M5 3h9l5 5v13H5zM14 3v5h5M8 12h8m-8 4h8'/>",
  volume:"<path d='M4 9v6h4l5 4V5L8 9H4m12 0a4 4 0 0 1 0 6m2-8a7 7 0 0 1 0 10'/>",
  mute:"<path d='M4 9v6h4l5 4V5L8 9H4m12 1 5 5m0-5-5 5'/>",
  play:"<path d='M7 4l13 8-13 8z'/>",pause:"<path d='M9 5v14m6-14v14'/>",
  previousTrack:"<path d='M5 5v14m14-14L8 12l11 7z'/>",
  nextTrack:"<path d='M19 5v14M5 5l11 7-11 7z'/>",
  bolt:"<path d='m13 2-9 12h7l-1 8 10-12h-7z'/>",
  power:"<path d='M12 3v9m6-6a9 9 0 1 1-12 0'/>",
  thermometer:"<path d='M10 14V5a2 2 0 0 1 4 0v9a4 4 0 1 1-4 0zM12 11v6'/>",
  droplet:"<path d='M12 3c3 4 6 7.4 6 11a6 6 0 0 1-12 0c0-3.6 3-7 6-11z'/>",
  bulb:"<path d='M9 18v-2c0-2-3-3-3-7a6 6 0 1 1 12 0c0 4-3 5-3 7v2zM10 21h4'/>",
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
  mic:"<rect x='9' y='3' width='6' height='12' rx='3'/><path d='M5 11v1a7 7 0 0 0 14 0v-1M12 19v3m-3 0h6'/>",
  calculator:"<rect x='5' y='3' width='14' height='18' rx='2'/><path d='M8 7h8M8 12h1m6 0h1m-8 4h1m6 0h1'/>",
  notepad:"<path d='M7 5h12v16H7zM4 8h5m-5 5h5m-5 5h5m3-9h4m-4 4h4m-4 4h3'/>",
  checklist:"<path d='m4 7 2 2 3-4m3 2h8M4 13l2 2 3-4m3 2h8m-16 6 2 2 3-4m3 2h8'/>",
  camera:"<path d='M4 7h4l2-3h4l2 3h4a1 1 0 0 1 1 1v11a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V8a1 1 0 0 1 1-1Z'/><circle cx='12' cy='13' r='3'/>",
  mail:"<rect x='3' y='5' width='18' height='14' rx='2'/><path d='m4 8 8 6 8-6'/>",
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
  ["processes","metrics","프로세스 위젯","앱별 CPU와 메모리","앱 이름을 눌러 개별 프로세스를 펼치고, ⋯에서 앱 닫기와 작업 끝내기를 시연할 수 있습니다."],
  ["brightness","sun","화면 밝기","모니터별 밝기와 단축키","모니터별 슬라이더를 움직이거나 단축키를 지정해 보세요."],
  ["batteries","battery","무선 기기 배터리","키보드·마우스·헤드셋 잔량","연결 방식과 배터리 잔량을 확인하세요."],
  ["calendar","calendar","달력","이어 보기와 일정 편집","날짜를 선택하거나 더블클릭해 일정을 작성하세요. ‘외 N건’에서 하루치 일정을 볼 수 있습니다."],
  ["deck","grid","Deck","버튼 실행과 편집","‘이전 자료’ 버튼으로 경로 오류를 확인하고 ‘Deck 편집’에서 버튼을 다시 지정하세요."],
  ["settings","tune","표시 설정","달력 외형과 배치","배경·글자·간격을 바꿔 미리 보고 적용하세요."],
  ["layout","move","패널 배치","위치 이동과 크기 조절","패널 헤더를 끌어 이동하고 테두리를 끌어 크기를 조절하세요. 적용하거나 Esc로 취소할 수 있습니다."],
  ["data","database","데이터 관리","내보내기와 가져오기","전체 데이터와 일정을 각각 파일로 내보내거나 가져올 수 있습니다."]
];
const coreTabs = [["home","home","Home","홈"],["calendar","calendar","Calendar","달력"],["deck","grid","Deck","실행 덱"]];

const deckKinds = {
  app:["앱","code",true],
  file:["파일","file",true],
  folder:["폴더","folder",true],
  url:["웹 주소","globe",true],
  volume:["볼륨 조절","volume",false],
  mute:["음소거","mute",false],
  media:["재생·일시정지","play",false],
  project:["프로젝트 런처","bolt",false]
};
const iconOptions = {folder:"폴더",file:"문서",code:"앱",globe:"웹",volume:"볼륨",mute:"음소거",play:"재생",star:"즐겨찾기",bolt:"실행",terminal:"터미널",editor:"코드 편집기",headphones:"헤드폰",metrics:"성능",
  calculator:"계산기",notepad:"메모장",calendar:"달력",checklist:"체크리스트",camera:"카메라·캡처",mail:"메일",mic:"마이크",monitor:"모니터"};
const galleryWidgets = {agenda:["calendar","오늘 일정"],favorites:["star","즐겨찾기"],clock:["clock","시계"],
  ai:["spark","AI Usage"],system:["metrics","PC Status"],note:["editor","스티커 메모"],
  processes:["metrics","프로세스"],
  brightness:["sun","화면 밝기"],
  batteries:["battery","무선 기기 배터리"],
  wol:["monitor","Wake-on-LAN"],
  media:["headphones","미디어"],
  audio:["headphones","기본 오디오 장치"],
  "weather-summary":["sun","날씨"],
  "home-assistant":["home","Home Assistant"]};
const widgetDescriptions = {agenda:"오늘의 일정과 전체 목록",favorites:"즐겨찾는 Deck 버튼",clock:"초 단위 시계와 날짜",
  ai:"사용 중인 에이전트의 한도와 세션",system:"CPU·RAM·외장 GPU·전용 VRAM·드라이브",note:"탭에 붙여 두는 짧은 메모",
  processes:"실행 중인 앱별 CPU·메모리와 프로세스 수",
  brightness:"연결된 화면의 밝기와 밝기 단축키",
  batteries:"연결된 무선 기기의 배터리 잔량",
  wol:"같은 네트워크의 PC 켜기",
  media:"재생 상태와 YouTube 바로가기",
  audio:"기본 스피커와 마이크 선택",
  "weather-summary":"현재 위치의 기온·시간별·주간 예보",
  "home-assistant":"연결된 조명·가전·센서 상태와 제어"};
const widgetOptions = {
  ai:{key:"providers", title:"AI Usage 제공자", choices:[[1,"Codex"],[2,"Claude Code"]], defaultMask:1},
  system:{key:"metrics", title:"PC Status 설정", choices:[[1,"CPU"],[2,"RAM"],[4,"GPU"],[8,"VRAM"],[16,"드라이브"]], defaultMask:31}
};
const pcAdapter = {name:"RTX 4090",fullName:"GIGABYTE AORUS GeForce RTX 4090 MASTER 24G",load:7,temp:30,used:3.5,total:24};
const pcDrives = [{name:"C:",used:320,total:500},{name:"D:",used:1460,total:2000}];
const weatherSource = dayboxWeather.create({
  locate: () => new Promise((resolve,reject) => {
    if (!navigator.geolocation) { reject(); return; }
    navigator.geolocation.getCurrentPosition(result=>resolve(result.coords),reject,{timeout:8000,maximumAge:120000});
  }),
  onChange: () => updateWeatherCard(canvas.querySelector(".weather-card"))
});
const haDemoDevices = [
  {id:"room-temperature", name:"거실 온도", source:"센서", kind:"reading", icon:"sun", value:"24.0 °C"},
  {id:"room-humidity", name:"거실 습도", source:"센서", kind:"reading", icon:"weather-cloud", value:"42.9%"},
  {id:"air-conditioner", group:"거실 에어컨", name:"거실 에어컨", source:"LG ThinQ", kind:"climate", icon:"sun", value:24, temperature:"23 °C", on:true, mode:"cool", fan:"auto"},
  {id:"ac-readings", climateId:"air-conditioner", name:"거실 에어컨 온습도", kind:"climate-readings"},
  {id:"ac-humidity", group:"거실 에어컨", name:"에어컨 습도", source:"LG ThinQ", kind:"reading", icon:"cloud", value:"58%"},
  {id:"ac-display", group:"거실 에어컨", name:"에어컨 표시등", source:"LG ThinQ", kind:"switch", icon:"bolt", value:false},
  {id:"purifier-power", group:"공기청정기", name:"공기청정기 파워", source:"LG ThinQ", kind:"switch", icon:"power", value:true},
  {id:"purifier-mode", group:"공기청정기", name:"공기청정기 운전 모드", source:"LG ThinQ", kind:"select", icon:"gear", value:"clean", options:[["clean","단일"],["sleep","취침"]]},
  {id:"purifier-speed", group:"공기청정기", name:"공기청정기 속도", source:"LG ThinQ", kind:"select", icon:"gear", value:"auto", options:[["off","꺼짐"],["low","약"],["mid","중"],["high","강"],["power","터보"],["auto","자동"]]},
  {id:"kitchen", name:"주방 조명", source:"Philips Hue", kind:"light", icon:"sun", value:72, on:true},
  {id:"entry-light", name:"현관 조명", source:"미니빅 푸시미니", kind:"switch", icon:"bolt", isLight:true, value:false},
  {id:"minibig-push-mini", name:"거실 전원", source:"미니빅 푸시미니", kind:"switch", icon:"power", isLight:true, value:false},
  {id:"minibig-room", name:"방 전원", source:"미니빅 푸시미니", kind:"switch", icon:"power", isLight:true, value:false},
  {id:"washer", name:"세탁기 남은 시간", source:"LocalThings", kind:"reading", icon:"clock", value:"37분"},
  {id:"ha-core", name:"Home Assistant Core", source:"Supervisor", kind:"reading", icon:"gear", value:"2026.11.3", system:true},
  {id:"ha-backup", name:"자동 백업", source:"Backup", kind:"reading", icon:"database", value:"완료", system:true},
  {id:"ha-minibig-update", name:"MiniBig", source:"Marketplace 업데이트", kind:"reading", icon:"download", value:"꺼짐", system:true},
  {id:"ha-localthings-update", name:"LocalThings", source:"Marketplace 업데이트", kind:"reading", icon:"download", value:"꺼짐", system:true},
  {id:"ha-bluetooth-proxy", name:"DayBox Windows Bluetooth", source:"Bluetooth 프록시", kind:"reading", icon:"gear", value:"연결됨", system:true},
  {id:"ha-zone", name:"집", source:"zone.home", kind:"reading", icon:"home", value:"0", system:true},
  {id:"ha-conversation", name:"Home Assistant", source:"conversation.home_assistant", kind:"reading", icon:"gear", value:"", system:true},
  {id:"ha-person", name:"사용자", source:"person.demo", kind:"reading", icon:"home", value:"집", system:true}
];
let haDemoOffline = false;
let haDemoOnlySystem = false;
const processApps = [
  {icon:"chrome", exe:"chrome.exe", name:"Google Chrome", publisher:"Google LLC", count:14, cpu:2.4, memory:3380},
  {icon:"edge", exe:"msedge.exe", name:"Microsoft Edge", publisher:"Microsoft Corporation", count:8, cpu:1.1, memory:1536},
  {icon:"powershell", exe:"powershell.exe", name:"PowerShell", publisher:"Microsoft Corporation", count:2, cpu:7.8, memory:284},
  {icon:"explorer", exe:"explorer.exe", name:"파일 탐색기", publisher:"Microsoft Corporation", count:3, cpu:0.8, memory:412},
  {icon:"taskmgr", exe:"taskmgr.exe", name:"작업 관리자", publisher:"Microsoft Corporation", count:1, cpu:3.2, memory:106}
];
const processMetrics = [["cpu","CPU",14],["memory","메모리",42]];
const standaloneWidgets = new Set(["processes","brightness","batteries"]);
const brightnessExamples = [
  {id:"dell", name:"DELL S2725QC", level:50},
  {id:"tfg", name:"TFG27U06P2", level:35},
  {id:"unsupported", name:"디스플레이 3", level:null}
];
let brightnessDisplays = clone(brightnessExamples);
let lastSupportedBrightnessDisplays = [];
const mediaDemoTracks = [
  {title:"새벽선",artist:"윤슬",duration:216,seek:true},
  {title:"푸른 창",artist:"여울",duration:192},
  {title:"느린 파도",artist:"해온",duration:0}
];
let mediaDemoState = "paused";
let mediaTrackIndex = 0;
let mediaElapsed = 84;
let mediaUpdatedAt = Date.now();
const brightnessKeyName = key=>({ArrowUp:"↑",ArrowDown:"↓",ArrowLeft:"←",ArrowRight:"→",PageUp:"Page Up",PageDown:"Page Down"}[key] || key);
const brightnessKeyPattern = /^(?:Ctrl\+)?(?:Alt\+)?(?:Shift\+)?(?:[A-Z0-9]|F(?:[1-9]|1[01])|Arrow(?:Up|Down|Left|Right)|Page(?:Up|Down)|Home|End)$/;
let processSort = "cpu";
let processQuery = "";
const expandedProcesses = new Set();
const endedProcesses = new Set();
let processMessage = "";
let processMessageTimer;
const widgetColumns = {wide:6,narrow:3};
const widgetEdges = {n:"위",s:"아래",w:"왼쪽",e:"오른쪽",nw:"왼쪽 위",ne:"오른쪽 위",sw:"왼쪽 아래",se:"오른쪽 아래"};
const widgetRow = 32, widgetGap = 8, maxWidgetRows = 640;
const widgetRowGap = band => band === "narrow" ? 16 : widgetGap;
// 카드별 최소 너비·높이와 자동으로 늘어날 수 있는 높이의 상한
const widgetDimensions = {
  agenda:[204,112,264], favorites:[196,112,226], clock:[135,112,144],
  ai:[208,112,304], system:[206,152,360], note:[174,112,216],
  media:[178,112,192], audio:[206,172,192],
  "weather-summary":[205,152,340], processes:[276,192,302],
  brightness:[220,176,274], batteries:[196,152,250], wol:[208,112,280], "home-assistant":[248,129,440]
};
const legacyHomeSlots = {
  clock:[0,0,2,4,0,3], agenda:[2,0,2,4,3,4], "weather-summary":[4,0,2,4,7,4],
  ai:[0,4,3,5,11,5], system:[3,4,3,5,16,5], favorites:[0,9,3,4,21,5], note:[3,9,3,4,26,4]
};
const tileColors = {
  "#bfa9ff":"라벤더","#9edcf5":"하늘","#b8f2d4":"민트","#73c5bd":"청록","#ffd9ae":"살구",
  "#ffbdcb":"로즈","#cbd0db":"실버","#8faefb":"블루","#dbc67d":"골드","#ee9e87":"코랄"
};
const systemPresets = {
  "메모장":["notepad.exe","notepad"],"계산기":["calc.exe","calculator"],"작업 관리자":["Taskmgr.exe","metrics"],"Windows Terminal":["wt.exe","terminal"]
};
const deckBasicTools=Object.entries(systemPresets).map(([name,[target,glyph]])=>[name,target,glyph]);
// DeckWindowsSettings.cs의 Windows 설정 분류와 검색어를 반영한 시연 목록
const deckSettingsTools = [
  ["Windows 설정 홈","ms-settings:","gear","시스템","settings home 설정 홈"],
  ["제어판","C:\\Windows\\System32\\control.exe","gear","Windows 제어판","control panel"],
  ["제어 센터","ms-settings:controlcenter","gear","시스템","control center"],
  ["PC 정보","ms-settings:about","gear","시스템","시스템 정보 장치 사양 about"],
  ["디스플레이","ms-settings:display","monitor","시스템","화면 모니터 해상도 고급 디스플레이 display screen display-advanced screenrotation"],
  ["야간 모드","ms-settings:nightlight","gear","시스템","야간 조명 블루라이트 night light"],
  ["그래픽","ms-settings:display-advancedgraphics","gear","시스템 · 지원 장치","그래픽 설정 그래픽 카드 GPU graphics"],
  ["기본 그래픽 설정","ms-settings:display-advancedgraphics-default","gear","시스템","GPU graphics"],
  ["알림","ms-settings:notifications","gear","시스템","알림 및 작업 notifications"],
  ["집중 지원","ms-settings:quiethours","gear","시스템","집중 모드 방해 금지 focus assist"],
  ["게임 중 방해 금지","ms-settings:quietmomentsgame","gear","시스템","집중 지원 focus game"],
  ["화면 복제 중 방해 금지","ms-settings:quietmomentspresentation","gear","시스템","디스플레이 발표 집중 지원"],
  ["시간대별 방해 금지","ms-settings:quietmomentsscheduled","gear","시스템","예약 집중 지원"],
  ["전원 및 배터리","ms-settings:powersleep","gear","시스템","전원 및 절전 power sleep"],
  ["배터리 절약 모드","ms-settings:batterysaver","gear","시스템 · 배터리 장치","에너지 절약 battery saver"],
  ["배터리 절약 모드 설정","ms-settings:batterysaver-settings","gear","시스템 · 배터리 장치","에너지 절약"],
  ["배터리 사용량","ms-settings:batterysaver-usagedetails","gear","시스템 · 배터리 장치","전력 사용 battery usage"],
  ["에너지 권장 사항","ms-settings:energyrecommendations","gear","시스템","전원 절약 energy"],
  ["클립보드","ms-settings:clipboard","gear","시스템","복사 붙여넣기 clipboard"],
  ["새 콘텐츠가 저장되는 위치","ms-settings:savelocations","gear","시스템","기본 저장 위치"],
  ["장치 암호화","ms-settings:deviceencryption","gear","시스템 · 지원 장치","BitLocker 디바이스 암호화"],
  ["멀티태스킹","ms-settings:multitasking","gear","시스템","창 맞춤 스냅 multitasking"],
  ["멀티태스킹 업데이트","ms-settings:multitasking-sgupdate","gear","시스템","창 맞춤 스냅"],
  ["이 PC에 화면 표시","ms-settings:project","gear","시스템","이 PC로 투영 무선 디스플레이"],
  ["장치 간 공유","ms-settings:crossdevice","gear","시스템","공유 환경 공유 경험"],
  ["원격 데스크톱","ms-settings:remotedesktop","gear","시스템","RDP remote desktop"],
  ["현재 상태 감지","ms-settings:presence","gear","시스템 · 지원 센서","존재 감지 presence"],
  ["저장소","ms-settings:storagesense","gear","시스템","스토리지 디스크 용량 storage"],
  ["저장소 센스","ms-settings:storagepolicies","gear","시스템","스토리지 센스 저장 공간 센서"],
  ["정리 권장 사항","ms-settings:storagerecommendations","gear","시스템","스토리지 권장 사항"],
  ["디스크 및 볼륨","ms-settings:disksandvolumes","gear","시스템","파티션 디스크 관리 storage"],
  ["소리","ms-settings:sound","volume","소리","오디오 스피커 사운드 sound"],
  ["볼륨 믹서","ms-settings:apps-volume","gear","소리","앱별 볼륨 volume mixer"],
  ["모든 소리 장치","ms-settings:sound-devices","gear","소리","입력 출력 스피커 마이크"],
  ["기본 마이크 속성","ms-settings:sound-defaultinputproperties","gear","소리 · 기본 입력 장치 필요","마이크 사운드 입력"],
  ["기본 스피커 속성","ms-settings:sound-defaultoutputproperties","gear","소리 · 기본 출력 장치 필요","사운드 출력 오디오"],
  ["블루투스","ms-settings:bluetooth","gear","Bluetooth 및 장치","Bluetooth 블루투스 및 장치"],
  ["연결된 장치","ms-settings:connecteddevices","gear","Bluetooth 및 장치","디바이스 연결"],
  ["자동 실행","ms-settings:autoplay","gear","Bluetooth 및 장치","자동 재생 autoplay"],
  ["카메라","ms-settings:camera","gear","Bluetooth 및 장치","웹캠 camera"],
  ["마우스 및 터치패드","ms-settings:mousetouchpad","gear","Bluetooth 및 장치","mouse touchpad"],
  ["터치패드","ms-settings:devices-touchpad","gear","Bluetooth 및 장치 · 터치패드 필요","트랙패드 touchpad"],
  ["터치","ms-settings:devices-touch","gear","Bluetooth 및 장치 · 지원 장치","터치스크린 touch"],
  ["펜 및 Windows Ink","ms-settings:pen","gear","Bluetooth 및 장치","스타일러스 windows ink"],
  ["펜 바로가기 버튼","ms-settings:pen-button","gear","Bluetooth 및 장치","펜 단축 버튼"],
  ["프린터 및 스캐너","ms-settings:printers","gear","Bluetooth 및 장치","printer scanner 인쇄"],
  ["물리 키보드 텍스트 제안","ms-settings:devicestyping-hwkbtextsuggestions","gear","Bluetooth 및 장치","자동 완성 추천"],
  ["입력","ms-settings:typing","gear","Bluetooth 및 장치","타이핑 키보드"],
  ["USB","ms-settings:usb","gear","Bluetooth 및 장치","usb 장치"],
  ["Surface Dial","ms-settings:wheel","gear","Bluetooth 및 장치 · Surface Dial 필요","휠 다이얼 wheel"],
  ["모바일 장치","ms-settings:mobile-devices","gear","Bluetooth 및 장치","휴대폰 연결 Phone Link"],
  ["휴대폰 추가","ms-settings:mobile-devices-addphone","gear","Bluetooth 및 장치","모바일 장치 페어링"],
  ["휴대폰과 연결 열기","ms-settings:mobile-devices-addphone-direct","gear","Bluetooth 및 장치 · 앱 설치 필요","Phone Link 앱"],
  ["장치 사용 방식","ms-settings:deviceusage","gear","Bluetooth 및 장치","디바이스 사용 device usage"],
  ["네트워크 및 인터넷","ms-settings:network-status","gear","네트워크 및 인터넷","네트워크 상태 인터넷 network"],
  ["고급 네트워크 설정","ms-settings:network-advancedsettings","gear","네트워크 및 인터넷","네트워크 어댑터"],
  ["비행기 모드","ms-settings:network-airplanemode","gear","네트워크 및 인터넷","근거리 연결 airplane mode proximity"],
  ["셀룰러 및 SIM","ms-settings:network-cellular","gear","네트워크 및 인터넷 · 셀룰러 장치 필요","모바일 데이터 eSIM"],
  ["전화 접속","ms-settings:network-dialup","gear","네트워크 및 인터넷","dial up"],
  ["DirectAccess","ms-settings:network-directaccess","gear","네트워크 및 인터넷 · DirectAccess 구성 필요","기업 네트워크"],
  ["이더넷","ms-settings:network-ethernet","gear","네트워크 및 인터넷","유선 랜 ethernet"],
  ["알려진 네트워크 관리","ms-settings:network-wifisettings","gear","네트워크 및 인터넷","저장된 Wi-Fi 와이파이"],
  ["모바일 핫스팟","ms-settings:network-mobilehotspot","gear","네트워크 및 인터넷","hotspot 인터넷 공유"],
  ["프록시","ms-settings:network-proxy","gear","네트워크 및 인터넷","proxy"],
  ["VPN","ms-settings:network-vpn","gear","네트워크 및 인터넷","가상 사설망"],
  ["Wi-Fi","ms-settings:network-wifi","gear","네트워크 및 인터넷 · Wi-Fi 어댑터 필요","와이파이 무선 랜 wifi"],
  ["Wi-Fi 프로비저닝","ms-settings:wifi-provisioning","gear","네트워크 및 인터넷 · 지원 구성 필요","와이파이 네트워크 구성"],
  ["개인 설정","ms-settings:personalization","gear","개인 설정","테마 personalization"],
  ["배경","ms-settings:personalization-background","gear","개인 설정","바탕화면 배경화면 wallpaper"],
  ["시작 메뉴에 표시되는 폴더","ms-settings:personalization-start-places","gear","개인 설정","시작 폴더"],
  ["색","ms-settings:personalization-colors","gear","개인 설정","색상 다크 모드 colors colors"],
  ["Copilot 키 사용자 지정","ms-settings:personalization-textinput-copilot-hardwarekey","gear","개인 설정 · Copilot 키 필요","코파일럿 키"],
  ["동적 조명","ms-settings:personalization-lighting","gear","개인 설정 · 지원 장치","RGB 조명 lighting"],
  ["글꼴","ms-settings:fonts","gear","개인 설정","폰트 fonts"],
  ["잠금 화면","ms-settings:lockscreen","gear","개인 설정","lock screen"],
  ["시작 메뉴","ms-settings:personalization-start","gear","개인 설정","start"],
  ["작업 표시줄","ms-settings:taskbar","gear","개인 설정","트레이 taskbar"],
  ["텍스트 입력","ms-settings:personalization-textinput","gear","개인 설정","입력 테마"],
  ["터치 키보드","ms-settings:personalization-touchkeyboard","gear","개인 설정","화면 키보드"],
  ["테마","ms-settings:themes","gear","개인 설정","themes"],
  ["프로그램 추가/제거","ms-settings:appsfeatures","checklist","앱","설치된 앱 앱 및 기능 프로그램 제거 앱 제거 apps features"],
  ["앱 고급 옵션","ms-settings:appsfeatures-app","gear","앱 · 앱에 따라 다름","앱 기능 앱 재설정"],
  ["웹 사이트용 앱","ms-settings:appsforwebsites","gear","앱","앱 웹사이트"],
  ["기본 앱","ms-settings:defaultapps","gear","앱","기본 프로그램 브라우저 파일 연결 default apps"],
  ["선택적 기능","ms-settings:optionalfeatures","gear","앱","추가 기능 Windows 기능"],
  ["오프라인 지도","ms-settings:maps","gear","앱","오프라인 맵 maps"],
  ["지도 다운로드","ms-settings:maps-downloadmaps","gear","앱","오프라인 맵 다운로드"],
  ["시작 프로그램","ms-settings:startupapps","gear","앱","시작 앱 자동 시작 startup"],
  ["비디오 재생","ms-settings:videoplayback","gear","앱","영상 재생 video"],
  ["회사 또는 학교 액세스","ms-settings:workplace","gear","계정","조직 계정 work school"],
  ["전자 메일 및 계정","ms-settings:emailandaccounts","gear","계정","이메일 앱 계정"],
  ["다른 사용자","ms-settings:otherusers","gear","계정","가족 및 기타 사용자 계정 추가"],
  ["가족 그룹","ms-settings:family-group","gear","계정","가족 보호 Family Safety"],
  ["회사 또는 학교 프로비저닝","ms-settings:workplace-provisioning","gear","계정 · 조직 구성 필요","회사 설정 패키지"],
  ["회사 또는 학교 토큰 복구","ms-settings:workplace-repairtoken","gear","계정 · 조직 구성 필요","계정 복구 토큰"],
  ["키오스크 설정","ms-settings:assignedaccess","gear","계정 · Windows 에디션에 따라 다름","키오스크 지정된 액세스"],
  ["로그인 옵션","ms-settings:signinoptions","gear","계정","로그온 비밀번호 sign in"],
  ["동적 잠금","ms-settings:signinoptions-dynamiclock","gear","계정","블루투스 잠금 dynamic lock"],
  ["설정 동기화","ms-settings:sync","gear","계정","Windows 백업 동기화"],
  ["Windows Anywhere","ms-settings:windowsanywhere","gear","계정 · 지원 장치","장치 간 이동"],
  ["Windows Hello 얼굴 인식 설정","ms-settings:signinoptions-launchfaceenrollment","gear","계정 · 지원 카메라","안면 인식 로그인"],
  ["Windows Hello 지문 설정","ms-settings:signinoptions-launchfingerprintenrollment","gear","계정 · 지문 센서 필요","지문 로그인"],
  ["Windows Hello PIN 설정","ms-settings:signinoptions-launchpinenrollment","gear","계정","PIN 로그인"],
  ["보안 키 등록","ms-settings:signinoptions-launchsecuritykeyenrollment","gear","계정","FIDO 보안 키"],
  ["사용자 정보","ms-settings:yourinfo","gear","계정","내 계정 프로필"],
  ["날짜 및 시간","ms-settings:dateandtime","gear","시간 및 언어","시간대 date time"],
  ["지역 형식","ms-settings:regionformatting","gear","시간 및 언어","지역 국가 region"],
  ["언어 및 지역","ms-settings:regionlanguage","gear","시간 및 언어","표시 언어 language"],
  ["키보드 설정","ms-settings:keyboard","gear","시간 및 언어","입력 언어 keyboard"],
  ["고급 키보드 설정","ms-settings:keyboard-advanced","gear","시간 및 언어","기본 입력 방법"],
  ["일본어 입력기","ms-settings:regionlanguage-jpnime","gear","시간 및 언어 · 일본어 입력기 필요","일본어 IME"],
  ["한국어 입력기","ms-settings:regionlanguage-korime","gear","시간 및 언어 · 한국어 입력기 필요","한글 IME"],
  ["중국어 주음 입력기","ms-settings:regionlanguage-bpmfime","gear","시간 및 언어 · 해당 입력기 필요","Bopomofo IME"],
  ["중국어 창힐 입력기","ms-settings:regionlanguage-cangjieime","gear","시간 및 언어 · 해당 입력기 필요","Cangjie IME"],
  ["중국어 간이 창힐 입력기","ms-settings:regionlanguage-quickime","gear","시간 및 언어 · 해당 입력기 필요","Quick IME"],
  ["중국어 병음 입력기","ms-settings:regionlanguage-chsime-pinyin","gear","시간 및 언어 · 해당 입력기 필요","Pinyin IME"],
  ["병음 분야별 사전","ms-settings:regionlanguage-chsime-pinyin-domainlexicon","gear","시간 및 언어 · 해당 입력기 필요","Pinyin 사전"],
  ["병음 키 설정","ms-settings:regionlanguage-chsime-pinyin-keyconfig","gear","시간 및 언어 · 해당 입력기 필요","Pinyin 키보드"],
  ["병음 사용자 지정 구문","ms-settings:regionlanguage-chsime-pinyin-udp","gear","시간 및 언어 · 해당 입력기 필요","Pinyin 개인 구문"],
  ["중국어 오필 입력기","ms-settings:regionlanguage-chsime-wubi","gear","시간 및 언어 · 해당 입력기 필요","Wubi IME"],
  ["오필 사용자 지정 구문","ms-settings:regionlanguage-chsime-wubi-udp","gear","시간 및 언어 · 해당 입력기 필요","Wubi 개인 구문"],
  ["음성 언어","ms-settings:speech","gear","시간 및 언어","음성 언어 팩 speech"],
  ["Xbox Game Bar","ms-settings:gaming-gamebar","gear","게임","게임 바 Xbox"],
  ["캡처","ms-settings:gaming-gamedvr","gear","게임","게임 녹화 캡처 Game DVR"],
  ["게임 모드","ms-settings:gaming-gamemode","gear","게임","game mode"],
  ["Xbox 모드","ms-settings:gaming-fullscreen","gear","게임 · 지원 장치 또는 빌드","전체 화면 Xbox mode"],
  ["접근성 오디오","ms-settings:easeofaccess-audio","gear","접근성","모노 오디오 accessibility audio"],
  ["캡션","ms-settings:easeofaccess-closedcaptioning","gear","접근성","자막 닫힌 자막 caption"],
  ["색 필터","ms-settings:easeofaccess-colorfilter","gear","접근성","색상 필터 색각"],
  ["적응형 색 필터","ms-settings:easeofaccess-colorfilter-adaptivecolorlink","gear","접근성","색 필터 색상"],
  ["블루라이트 색 필터","ms-settings:easeofaccess-colorfilter-bluelightlink","gear","접근성","색 필터 블루라이트"],
  ["접근성 디스플레이","ms-settings:easeofaccess-display","gear","접근성","텍스트 크기 화면"],
  ["눈 제어","ms-settings:easeofaccess-eyecontrol","gear","접근성 · 지원 장치","시선 제어"],
  ["보청기","ms-settings:easeofaccess-hearingaids","gear","접근성 · 24H2 이상 · 지원 장치","청각 장치 hearing aids"],
  ["대비 테마","ms-settings:easeofaccess-highcontrast","gear","접근성","고대비 높은 대비"],
  ["접근성 키보드","ms-settings:easeofaccess-keyboard","gear","접근성","고정 키 필터 키"],
  ["돋보기","ms-settings:easeofaccess-magnifier","gear","접근성","확대 magnifier"],
  ["접근성 마우스","ms-settings:easeofaccess-mouse","gear","접근성","마우스 키"],
  ["마우스 포인터 및 터치","ms-settings:easeofaccess-mousepointer","gear","접근성","포인터 크기 색"],
  ["내레이터","ms-settings:easeofaccess-narrator","gear","접근성","화면 읽기 narrator"],
  ["내레이터 자동 시작","ms-settings:easeofaccess-narrator-isautostartenabled","gear","접근성","내레이터 시작 옵션"],
  ["음성 액세스","ms-settings:easeofaccess-speechrecognition","gear","접근성","음성 인식 음성 제어"],
  ["텍스트 커서","ms-settings:easeofaccess-cursor","gear","접근성","커서 표시기"],
  ["시각 효과","ms-settings:easeofaccess-visualeffects","gear","접근성","애니메이션 투명 효과"],
  ["일반 개인 정보","ms-settings:privacy-general","gear","개인 정보 및 보안","개인 정보 보호 일반 privacy privacy"],
  ["계정 정보 액세스","ms-settings:privacy-accountinfo","gear","개인 정보 및 보안","개인 정보 권한"],
  ["활동 기록","ms-settings:privacy-activityhistory","gear","개인 정보 및 보안","개인 정보 권한"],
  ["앱 진단 액세스","ms-settings:privacy-appdiagnostics","gear","개인 정보 및 보안","개인 정보 권한"],
  ["자동 파일 다운로드","ms-settings:privacy-automaticfiledownloads","gear","개인 정보 및 보안","개인 정보 권한"],
  ["백그라운드 공간 인식","ms-settings:privacy-backgroundspatialperception","gear","개인 정보 및 보안","개인 정보 권한"],
  ["일정 액세스","ms-settings:privacy-calendar","gear","개인 정보 및 보안","달력 권한"],
  ["통화 기록 액세스","ms-settings:privacy-callhistory","gear","개인 정보 및 보안","개인 정보 권한"],
  ["카메라 액세스","ms-settings:privacy-webcam","gear","개인 정보 및 보안","웹캠 권한"],
  ["연락처 액세스","ms-settings:privacy-contacts","gear","개인 정보 및 보안","개인 정보 권한"],
  ["문서 액세스","ms-settings:privacy-documents","gear","개인 정보 및 보안","개인 정보 권한"],
  ["다운로드 폴더 액세스","ms-settings:privacy-downloadsfolder","gear","개인 정보 및 보안","개인 정보 권한"],
  ["전자 메일 액세스","ms-settings:privacy-email","gear","개인 정보 및 보안","이메일 권한"],
  ["시선 추적기 액세스","ms-settings:privacy-eyetracker","gear","개인 정보 및 보안 · 지원 장치","아이트래커 권한"],
  ["진단 및 피드백","ms-settings:privacy-feedback","gear","개인 정보 및 보안","데이터 보내기 diagnostics"],
  ["파일 시스템 액세스","ms-settings:privacy-broadfilesystemaccess","gear","개인 정보 및 보안","파일 권한"],
  ["화면 캡처 권한","ms-settings:privacy-graphicscaptureprogrammatic","gear","개인 정보 및 보안","그래픽 캡처 권한"],
  ["테두리 없는 화면 캡처 권한","ms-settings:privacy-graphicscapturewithoutborder","gear","개인 정보 및 보안","그래픽 캡처 권한"],
  ["수동 입력 및 입력 개인 설정","ms-settings:privacy-speechtyping","gear","개인 정보 및 보안","필기 입력 타이핑 권한"],
  ["위치 액세스","ms-settings:privacy-location","gear","개인 정보 및 보안","위치 서비스 GPS 권한"],
  ["메시지 액세스","ms-settings:privacy-messaging","gear","개인 정보 및 보안","개인 정보 권한"],
  ["마이크 액세스","ms-settings:privacy-microphone","mic","개인 정보 및 보안","마이크 권한 microphone"],
  ["동작 데이터 액세스","ms-settings:privacy-motion","gear","개인 정보 및 보안","모션 권한"],
  ["음악 라이브러리 액세스","ms-settings:privacy-musiclibrary","gear","개인 정보 및 보안","개인 정보 권한"],
  ["알림 액세스","ms-settings:privacy-notifications","gear","개인 정보 및 보안","앱 알림 권한"],
  ["다른 장치 액세스","ms-settings:privacy-customdevices","gear","개인 정보 및 보안","디바이스 권한"],
  ["전화 통화 액세스","ms-settings:privacy-phonecalls","gear","개인 정보 및 보안","개인 정보 권한"],
  ["사진 액세스","ms-settings:privacy-pictures","gear","개인 정보 및 보안","이미지 권한"],
  ["무선 장치 액세스","ms-settings:privacy-radios","gear","개인 정보 및 보안","라디오 권한"],
  ["온라인 음성 인식","ms-settings:privacy-speech","gear","개인 정보 및 보안","음성 개인 정보 권한"],
  ["작업 액세스","ms-settings:privacy-tasks","gear","개인 정보 및 보안","개인 정보 권한"],
  ["비디오 액세스","ms-settings:privacy-videos","gear","개인 정보 및 보안","동영상 권한"],
  ["음성 활성화","ms-settings:privacy-voiceactivation","gear","개인 정보 및 보안","개인 정보 권한"],
  ["내 장치 찾기","ms-settings:findmydevice","gear","개인 정보 및 보안","내 디바이스 찾기"],
  ["Windows 보안","ms-settings:windowsdefender","gear","개인 정보 및 보안","디펜더 Defender"],
  ["개발자용","ms-settings:developers","gear","개인 정보 및 보안","개발자 모드"],
  ["Windows 검색","ms-settings:search","gear","검색","인덱싱 search"],
  ["검색 인덱싱 세부 정보","ms-settings:search-moredetails","gear","검색","검색 세부 정보"],
  ["검색 권한","ms-settings:search-permissions","gear","검색","검색 개인정보"],
  ["Windows 업데이트","ms-settings:windowsupdate","gear","업데이트 및 복구","윈도우 업데이트 Windows Update"],
  ["업데이트 확인","ms-settings:windowsupdate-action","gear","업데이트 및 복구","Windows 업데이트 확인"],
  ["업데이트 사용 시간","ms-settings:windowsupdate-activehours","gear","업데이트 및 복구","활성 시간 active hours"],
  ["Windows 업데이트 고급 옵션","ms-settings:windowsupdate-options","gear","업데이트 및 복구","업데이트 고급 설정"],
  ["선택적 업데이트","ms-settings:windowsupdate-optionalupdates","gear","업데이트 및 복구","드라이버 업데이트"],
  ["업데이트 다시 시작 옵션","ms-settings:windowsupdate-restartoptions","gear","업데이트 및 복구","업데이트 재시작 일정"],
  ["요청 시 Windows 업데이트","ms-settings:windowsupdate-seekerondemand","gear","업데이트 및 복구","선택 업데이트 확인"],
  ["업데이트 기록","ms-settings:windowsupdate-history","gear","업데이트 및 복구","Windows 업데이트 내역 history"],
  ["배달 최적화","ms-settings:delivery-optimization","gear","업데이트 및 복구","다운로드 최적화 Delivery Optimization"],
  ["배달 최적화 활동 모니터","ms-settings:delivery-optimization-activity","gear","업데이트 및 복구","전송량 다운로드 기록"],
  ["배달 최적화 고급 옵션","ms-settings:delivery-optimization-advanced","gear","업데이트 및 복구","업데이트 대역폭"],
  ["Windows 참가자 프로그램","ms-settings:windowsinsider","gear","업데이트 및 복구 · 참가 계정 필요","Windows Insider"],
  ["Windows 참가자 프로그램 가입","ms-settings:windowsinsider-optin","gear","업데이트 및 복구","Windows Insider 가입"],
  ["Windows 정품 인증","ms-settings:activation","gear","업데이트 및 복구","제품 키 activation"],
  ["복구","ms-settings:recovery","gear","업데이트 및 복구","초기화 복원 recovery"],
  ["문제 해결","ms-settings:troubleshoot","gear","업데이트 및 복구","troubleshoot"],
  ["추가 설정","ms-settings:extras","gear","기타 · 지원 앱 설치 필요","엑스트라 extras"],
  ["혼합 현실 오디오 및 음성","ms-settings:holographic-audio","gear","Windows Mixed Reality · 23H2 이하 · 지원 장치","WMR 소리"],
  ["혼합 현실 환경 권한","ms-settings:privacy-holographic-environment","gear","Windows Mixed Reality · 23H2 이하 · 지원 장치","WMR 개인 정보"],
  ["혼합 현실 헤드셋 디스플레이","ms-settings:holographic-headset","gear","Windows Mixed Reality · 23H2 이하 · 지원 장치","WMR 화면"],
  ["혼합 현실 제거 설정","ms-settings:holographic-management","gear","Windows Mixed Reality · 23H2 이하 · 지원 장치","WMR 설치 관리"],
  ["혼합 현실 시작 및 데스크톱","ms-settings:holographic-startupandesktop","gear","Windows Mixed Reality · 23H2 이하 · 지원 장치","WMR 시작 데스크톱"]
];
const installedAppPrefix="shell:AppsFolder\\";
const deckTargetExamples = {
  app:[
    ...deckSettingsTools,
    ...deckBasicTools,
    ["Visual Studio Code","C:\\Demo\\Apps\\Microsoft VS Code\\Code.exe","editor"],
    ["Google Chrome","C:\\Demo\\Apps\\Google Chrome\\chrome.exe","globe"],
    ["Microsoft Store","shell:AppsFolder\\Microsoft.WindowsStore_8wekyb3d8bbwe!App","code"]
  ],
  file:[
    ["회의 안건.txt","C:\\Demo\\회의안건.txt","file"],
    ["프로젝트 일정.xlsx","C:\\Demo\\Documents\\프로젝트 일정.xlsx","file"],
    ["사용 안내.pdf","C:\\Demo\\Documents\\사용 안내.pdf","file"]
  ],
  folder:[
    ["프로젝트 폴더","C:\\Demo\\DayBox","folder"],
    ["문서","C:\\Demo\\Documents","folder"],
    ["다운로드","C:\\Demo\\Downloads","folder"]
  ]
};
const deckTargetCopy = {
  app:["앱 선택"],
  file:["파일 선택","문서나 사진 같은 파일을 연결된 앱에서 엽니다."],
  folder:["폴더 선택","선택한 폴더를 파일 탐색기에서 엽니다."]
};
const audioDevices = {
  "audio-output":[["speakers","내장 스피커","volume"],["headphones","USB 헤드셋","headphones"],["monitor","모니터 오디오","monitor"]],
  "audio-input":[["microphone","내장 마이크","mic"],["headset","헤드셋 마이크","headphones"],["usb-mic","USB 마이크","mic"]]
};
const imageData = value => typeof value === "string" && value.length <= 330000 && /^data:image\/(png|jpeg|webp|gif);base64,[A-Za-z0-9+/=]+$/.test(value);
const demoProgramIcons=new Map([["chrome.exe","chrome"],["msedge.exe","edge"],["taskmgr.exe","taskmgr"],["explorer.exe","explorer"]]);
const programIcon = (target="") => demoProgramIcons.get(target.trim().split(/[\\/]/).at(-1).toLowerCase());
function tileIcon(item) {
  if(imageData(item.image))return `<img src="${esc(item.image)}" alt="" draggable="false">`;
  const sample=item.kind==="app" && item.autoIcon && programIcon(item.target);
  return sample ? `<img src="assets/process-apps/${sample}.png" alt="" draggable="false">` : icon(item.icon);
}

function homeWidgets(legacyKeys) {
  if(legacyKeys)return legacyKeys.map(key=>({key,span:1}));
  return Object.keys(legacyHomeSlots).map(key=>({key,span:1,...(key==="note"?{id:"home-default-note",text:""}:{})}));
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
  ["a5","계산기","app","calculator","#ffd9ae","calc.exe",false],
  ["a6","카카오톡","app","mail","#f4d49f","KakaoTalk.exe",false],
  ["a8","이전 자료","folder","folder","#ffbdcb","C:\\Missing\\Archive",false,true]
];

const themes = {light:"화이트",dark:"다크",system:"시스템"};
const systemTheme = matchMedia("(prefers-color-scheme: dark)");
const themeColors = {
  light:{bg:"#f3f2f8",dateColor:"#252438",textColor:"#343344"},
  dark:{bg:"#181a1c",dateColor:"#f1f2f4",textColor:"#e0e3e7"}
};
const resolvedTheme = prefs => prefs.theme === "system" ? (systemTheme.matches ? "dark" : "light") : prefs.theme;
const displayColor = (prefs,key) => prefs[key] || themeColors[resolvedTheme(prefs)][key];

function defaults() {
  return {
    events:demoEvents.map(([id,date,title,time,notes,color])=>({id,date,title,time,notes,color,...(id==="e8"?{showDDay:true,reminder:3}:{})})),
    deck:demoDeck.map(([id,name,kind,icon,color,target,favorite,missing])=>({id,name,kind,icon,color,target,favorite,missing:!!missing})),
    prefs:{theme:"system",opacity:100,bg:null,dateColor:null,textColor:null,font:"nanumsquare",dateSize:14,textSize:12,gap:4,weekStart:0,weeks:5,pastWeeks:1,today:true,weekend:true,showHolidays:true,view:"rolling",cols:0,homeWidgets:homeWidgets()},
    pages:[], layout:null, backup:null
  };
}
function normalizePrefs(prefs) {
  if (!prefs) return prefs;
  const {widgets,widgetOrder,...settings} = prefs;
  if (settings.theme === undefined) {
    settings.theme = "system";
    for (const [key,oldDefault] of Object.entries({bg:"#19172e",dateColor:"#f8f4ff",textColor:"#e2d8f8"})) {
      if (settings[key] === oldDefault) settings[key] = null;
    }
  }
  settings.showHolidays ??= true;
  if (settings.font === "paperlogy") settings.font = "nanumsquare";
  if (settings.homeWidgets === undefined && widgets && Array.isArray(widgetOrder)) {
    const order = [...new Set(widgetOrder.map(key=>key==="usage"?"ai":key))];
    const optional = order.filter(key=>key==="ai" ? widgets.ai || widgets.usage : key==="system" && widgets.system);
    settings.homeWidgets = homeWidgets(["agenda","favorites",...optional]);
  }
  if(Array.isArray(settings.homeWidgets))settings.homeWidgets=settings.homeWidgets.filter(keepWidget).map(widget=>{
    const original=Object.hasOwn(legacyHomeSlots,widget?.key) && legacyHomeSlots[widget.key];
    if(!original || !widget.slots || typeof widget.slots!=="object" || Array.isArray(widget.slots))return widget;
    const [x,y,w,h,ny,nh]=original;
    const defaults={wide:{x,y,w,h},narrow:{x:0,y:ny,w:3,h:nh}};
    const slots=Object.fromEntries(Object.entries(widget.slots).filter(([band,slot])=>
      !slot || !Object.hasOwn(defaults,band) || slot.autoHeight!==undefined ||
      !Object.keys(defaults[band]).every(key=>slot[key]===defaults[band][key])));
    return {...widget,slots};
  });
  return settings;
}
function readState() {
  try {
    const saved = JSON.parse(localStorage.getItem(storageKey));
    const prefs = normalizePrefs(saved?.prefs);
    if (!validPrefs(prefs) || !Array.isArray(saved.events) || !Array.isArray(saved.deck)) return defaults();
    const pages=normalizePages(saved.pages);
    return {...saved,prefs,pages:validPages(pages) ? pages || [] : []};
  } catch { return defaults(); }
}
function persist() {
  const contents = backupContents();
  if (contents !== lastSavedContents) {
    state.automaticBackupAt = new Date().toISOString();
    lastSavedContents = contents;
  }
  try { localStorage.setItem(storageKey, JSON.stringify(state)); } catch { /* 브라우저의 파일 저장소 제한 시 세션 메모리 유지 */ }
}

function backupContents() {
  const {events,deck,prefs,pages,layout} = state;
  return JSON.stringify({events,deck,prefs,pages,layout});
}

const noteLengthLimit = 500;
let state = readState();
let lastSavedContents = backupContents();
let weatherLocationAllowed = false;
try {
  weatherLocationAllowed = localStorage.getItem(weatherConsentKey) === "1";
} catch { /* 로컬 저장소 미지원 환경의 시연 상태 */ }
let scene = "home";
let lastBuiltinTab = "home";
let widgetDraft = null;
let activeNote = null;
let noteGridRefreshPending = false;
const unsavedNotes = new WeakMap();
let deckDraft = null;
let widgetGesture = null;
let settingsTab = "calendar";
let prefsDraft = null;
let selectedDay = demoDate;
let calendarCursor = demoDate;
let menu = "";
let hiddenPanel = false;
let appExited = false;
let editing = false;
let beforeEdit = null;
let rect = null;
let presetMode = "wide";
let dragging = null;
let deckDrag = null;
let suppressDeckClick = false;
let modalSubmit = null;
let modalBack = null;
let deckTargetDrafts = new Map();
let toastTimer;
let priorFocus;
let volume = 42;
let mute = false;
let playing = false;
let deckFeedback = null;
const initialRunningApps = ["code.exe","kakaotalk.exe"];
const demoRunningApps = new Set(initialRunningApps);
const demoSingleWindowApps = new Set(["kakaotalk.exe"]);
let dataFeedback = null;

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
function modal(title, sub, content, submit, back, closeLabel = "닫기", modeless = false) {
  if (!dialog.open) priorFocus = document.activeElement;
  else if (dialog.matches(":modal") === modeless) dialog.close();
  dialog.classList.toggle("day-list-dialog",modeless);
  modalSubmit = submit;
  modalBack = back;
  dialog.innerHTML = `<div class="dialog-content"><header class="dialog-head"><div><h2 id="dialog-heading">${title}</h2>${sub ? `<p>${sub}</p>` : ""}</div>${iconButton(closeLabel,"close-dialog","x")}</header>${content}</div>`;
  if (!dialog.open) {
    if (modeless) dialog.show();
    else dialog.showModal();
  }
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
function monthlyDates(event, from, through) {
  if(event.repeatUntil && event.repeatUntil<through)through=event.repeatUntil;
  const month=at(from<event.date ? event.date : from);
  month.setDate(1);
  const day=at(event.date).getDate();
  const dates=[];
  for(;month.getFullYear()<=9999 && keyDate(month)<=through;month.setMonth(month.getMonth()+1)){
    const lastDay=new Date(month.getFullYear(),month.getMonth()+1,0).getDate();
    const occurrence=plusDays(month,Math.min(day,lastDay)-1);
    const key=keyDate(occurrence);
    if(key>=from && key>=event.date && key<=through)dates.push(key);
  }
  return dates;
}
function eventsFor(key) {
  return state.events.flatMap(event=>{
    if(!event.repeatMonthly)return [event];
    const days=(Date.parse(event.endDate||event.date)-Date.parse(event.date))/86400000;
    return monthlyDates(event,keyDate(plusDays(at(key),-days)),key).map(date=>
      ({...event,date,endDate:keyDate(plusDays(at(date),days))}));
  }).filter(event=>event.date<=key && (event.endDate||event.date)>=key &&
    !(event.date!==key && event.endDate===key && event.endTime==="00:00"))
    .sort((a,b)=>(a.time || "00:00").localeCompare(b.time || "00:00"));
}

function renderNav() {
  $("story-nav").innerHTML = scenarios.map(([key,svg,title,sub]) =>
    `<button class="scene-button" data-route="${key}" aria-current="${scene === key}">${mark(svg)}<span>${title}<small>${sub}</small></span></button>`).join("") +
    `<button class="scene-button" data-action="tab-manage">${mark("edit")}<span>탭 관리<small>추가, 이름 변경, 순서 이동</small></span></button>
    <button class="scene-button" data-action="startup-recovery">${mark("database")}<span>시작 시 데이터 복구<small>백업 선택과 복구 결과</small></span></button>`;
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
  const tabs = [...coreTabs,...userTabs()];
  const pickerOpen = menu === "tabs" || menu === "all-tabs";
  head.innerHTML = `<div class="panel-nav-preview" ${editing ? "inert" : ""}><div class="panel-brand"><img src="assets/daybox-mark.svg" width="28" height="28" alt=""><span>DayBox</span></div>
  <div class="tab-strip"><div class="panel-tabs" role="tablist" aria-label="DayBox 탭">${tabs.map(([key,,title]) =>
    `<button id="tab-${key}" class="${["home","calendar","deck"].includes(key)?"core-tab":""}" role="tab" aria-selected="${scene === key}" aria-controls="panel-canvas" data-route="${key}" title="${esc(title)}">${esc(title)}</button>`).join("")}</div>
    ${iconButton("다른 탭","tab-picker","list",`id="tab-overflow" aria-controls="tab-picker" aria-expanded="${menu === "tabs"}" hidden`)}</div>
  <div class="panel-tools">${iconButton("탭 관리","tab-manage","edit",'id="tab-manage-trigger" aria-haspopup="dialog"')}${iconButton("설정","settings","gear")}${iconButton("패널 메뉴","menu","more",`id="panel-menu-trigger" aria-expanded="${menu === "panel" || menu === "all-tabs"}"`)}</div>
  ${menu && !pickerOpen ? `<div class="panel-menu" aria-label="패널 메뉴">
    ${button("모든 탭","tab-picker","list","quiet-button",'data-scope="all"')}
    ${button("위치 및 크기 편집","layout-start","move")}${button("패널 숨기기","hide","eye")}${button("위치·크기 초기화","layout-reset","reset")}
    ${button("DayBox 종료","tray-quit","x")}
  </div>` : ""}
  <form class="tab-picker" id="tab-picker" aria-label="${menu === "all-tabs" ? "모든 탭" : "다른 탭"}"${pickerOpen ? "" : " hidden"}>
    <input type="search" id="tab-search" aria-label="탭 검색" autocomplete="off" placeholder="탭 이름 검색">
    <div class="tab-results" id="tab-search-results"></div>
  </form></div>
  ${editing ? `<div class="layout-tools">
    <button type="button" class="quiet-button move-grip" data-drag="move" aria-label="패널 이동" title="패널 이동">${icon("move")}<span>패널 이동</span></button>
    <label class="layout-opacity"><span>배경 불투명도</span><input id="layout-opacity" type="range" aria-label="배경 불투명도" min="35" max="100" value="${state.prefs.opacity}"><output id="layout-opacity-output">${state.prefs.opacity}%</output></label>
    ${button("적용","layout-apply","check","action-button")}${button("취소","layout-cancel","x")}
  </div>` : ""}`;
  $("layout-opacity")?.addEventListener("input",event=>{state.prefs.opacity=Number(event.target.value);updateAppearance();});
  updateTabOverflow();
}
const clockFormat = new Intl.DateTimeFormat("ko-KR", {hour:"2-digit",minute:"2-digit",second:"2-digit",hourCycle:"h23"});

function clockMarkup() {
  const time = clockFormat.format(new Date());
  return `<time class="clock" data-clock datetime="${time}">${clockDigits(time)}</time>`;
}
const clockDigits = time => `<span>${time.slice(0,5)}</span><small>${time.slice(5)}</small>`;

let agentDemoReadAt = new Date();
const agentDemoResetAt = {codex:+agentDemoReadAt+132.5*3600000,claude:+agentDemoReadAt+(3+1/3)*3600000};

const clockDateLabel = today => `${today.getFullYear()}년 ${dateLabel(keyDate(today))}`;
function resetCountdown(reset, now) {
  const minutes = Math.max(0,Math.floor((reset-now)/60000));
  if (minutes < 60) return `${minutes}m`;
  const hours = Math.floor(minutes/60);
  return `${Math.floor(hours/24)}d ${hours%24}h`;
}

function tickClocks() {
  if (document.hidden || panel.hidden) return;
  const today = new Date();
  const time = clockFormat.format(today);
  for (const clock of canvas.querySelectorAll("[data-clock]")) {
    clock.dateTime = time;
    clock.innerHTML = clockDigits(time);
  }
  for (const date of canvas.querySelectorAll("[data-clock-date]")) {
    const text = clockDateLabel(today);
    if (date.textContent !== text) date.textContent = text;
  }
  for (const reset of document.querySelectorAll("[data-agent-reset]")) {
    const text = resetCountdown(Number(reset.dataset.agentReset),today);
    if (reset.textContent !== text) {
      reset.textContent = text;
      reset.setAttribute("aria-label",`한도 재설정까지 ${text}`);
    }
  }
}

function homeCards(widget) {
  const shortcuts=state.deck.filter(entry=>entry.favorite).slice(0,4);
  const sessions=[["DayBox 화면 구성","진행 중","방금","working"],["Deck 아이콘 정리","최근 완료","28분 전","complete"],["위젯 배치 검토","최근 세션","56분 전","recent",true]];
  const agentMask=widget.providers ?? widgetOptions.ai.defaultMask;
  return {
    ai: `<section class="card agent-card" aria-label="AI Usage" data-agent-count="${agentMask===3 ? 2 : 1}">
      ${agentMask&1 ? agentUsage("Codex","주간",24,agentDemoResetAt.codex,sessions,true) : ""}
      ${agentMask&2 ? agentUsage("Claude Code","5시간",38,agentDemoResetAt.claude,
        [["문서 초안 검토","최근 세션","12분 전","recent"]],!(agentMask&1)) : ""}
      </section>`,
    favorites: `<section class="card favorites-card">${cardHeading("즐겨찾기","star",'<button type="button" class="quiet-button widget-action" data-route="deck">Deck</button>')}
      ${shortcuts.length ? `<div class="shortcuts">${shortcuts.map(item=>renderLaunchTile(item)).join("")}</div>` : `<p class="muted">Deck에서 즐겨찾기를 지정하세요.</p>`}</section>`,
    clock: `<section class="card widget-clock">${cardHeading("시계","clock")}
      <div class="widget-clock-reading">${clockMarkup()}<p data-clock-date>${clockDateLabel(new Date())}</p></div></section>`
  };
}
function agendaCard() {
  const events=eventsFor(demoDate);
  const countLabel=limit=>events.length>limit ? `외 ${events.length-limit}건` : "일정 보기";
  const action=events.length ? button([1,2,3].map(limit=>`<span data-agenda-count="${limit}">${countLabel(limit)}</span>`).join(""),
    "day-list",null,"quiet-button widget-action",`data-date="${demoDate}"`) : "";
  return `<section class="card home-agenda"${!events.length ? ' data-agenda-empty="true"' : ""}>${cardHeading("오늘 일정","calendar",action)}
    ${events.length ? `<ul class="home-agenda-list">${events.slice(0,3).map(event=>`<li><span>${event.time ? event.date===demoDate ? esc(event.time) : "계속" : "종일"}</span><b title="${esc(event.title)}">${esc(event.title)}</b></li>`).join("")}</ul>` : '<p class="muted agenda-empty">오늘 등록된 일정이 없습니다.</p>'}
  </section>`;
}
function agentUsage(tool, period, used, reset, sessions, refresh) {
  const remaining = resetCountdown(reset,Date.now());
  const resetDate = new Date(reset);
  const resetLabel = `${resetDate.getMonth()+1}/${resetDate.getDate()} ${pad(resetDate.getHours())}:${pad(resetDate.getMinutes())}`;
  const updated=`마지막 사용량 확인 ${clockFormat.format(agentDemoReadAt)}`;
  return `<div class="agent-provider" role="group" aria-label="${tool}"${tool==="Claude Code" ? ' data-agent="claude"' : ""}>
    <b class="agent-name"><i class="session-logo">${icon(tool==="Codex" ? "code" : "spark")}</i><span>${tool}</span></b>
    ${refresh ? iconButton("사용량 새로고침","agent-refresh","reset") : ""}
    <span class="agent-usage" title="${updated}"><span class="agent-period">${period} 사용량</span><strong class="agent-percent">${used}%</strong>${tool==="Codex" ? '<span class="agent-credits">Credits <b>2,200</b></span>' : ""}</span>
    <progress class="agent-meter" aria-label="${tool} ${period} 사용량" title="${updated}" max="100" value="${used}"></progress>
    <span class="agent-reset">Reset <span class="agent-reset-countdown" data-agent-reset="${reset}" aria-label="한도 재설정까지 ${remaining}">${remaining}</span> · <time datetime="${resetDate.toISOString()}" aria-label="한도 재설정 시각 ${resetLabel}">${resetLabel}</time></span>
    <div class="agent-sessions"><span class="agent-sessions-heading">최근 세션</span>
      ${sessions.map(([name,stateLabel,time,status,desktopError])=>`<div class="agent-session-entry"><button type="button" class="session-row" data-action="session" data-tool="${tool}" data-name="${esc(name)}"${desktopError ? ' data-desktop-error="true"' : ""} title="${esc(name)} · ${time}">
        <i class="session-logo">${icon(tool==="Codex" ? "code" : "spark")}</i><span><b>${esc(name)}</b>${status!=="recent" ? `<small><span class="session-state ${status}">${stateLabel}</span> · ${time}</small>` : ""}</span><i class="arrow">${icon("external")}</i></button>
        ${tool==="Codex" ? iconButton("세션 열기 옵션","session-menu","more",`data-name="${esc(name)}"`) : ""}</div>`).join("")}
    </div></div>`;
}

const demoEthernet = [["이더넷","02:00:00:00:00:01"],["USB 이더넷","02:00:00:00:00:02"]];
const wolMessages = new Map();
function normalizeWolMac(value) {
  const raw = value.trim().replace(/[-:]/g,"").toUpperCase();
  return /^[0-9A-F]{12}$/.test(raw) && raw!=="000000000000" && !(parseInt(raw.slice(0,2),16)&1)
    ? raw.match(/../g).join(":") : null;
}
function validWolIp(value) {
  return /^(\d{1,3}\.){3}\d{1,3}$/.test(value) &&
    value.split(".").every(part=>Number(part)<=255 && String(Number(part))===part) &&
    Number(value.split(".")[0])>0 && Number(value.split(".")[0])<224 && !value.startsWith("127.");
}

function wolCard() {
  const pcs=state.prefs.wolTargets ?? [];
  return `<section class="card wol-card">
    ${cardHeading("Wake-on-LAN","monitor",iconButton("WOL 위젯 설정","wol-settings","gear"))}
    <div class="wol-list">${pcs.length ? pcs.map((pc,index)=>`<div class="wol-row">
      <div><b title="${esc(pc.name)}">${esc(pc.name)}</b><small role="status">${esc(wolMessages.get(pc.mac) ?? "")}</small></div>
      ${button("켜기","wol-wake","bolt","quiet-button",`data-index="${index}" aria-label="${esc(pc.name)} 켜기"`)}
    </div>`).join("") : '<p class="muted">등록된 PC가 없습니다.</p>'}</div></section>`;
}
function wolSettings() {
  const targets=state.prefs.wolTargets ?? [];
  modal("WOL 위젯 설정","",`<div class="wol-list">${targets.length ? targets.map((pc,index)=>`<div class="wol-row"><div><b>${esc(pc.name)}</b><small>${esc(pc.mac)}</small></div>
    ${button("편집","wol-edit","edit","quiet-button",`data-index="${index}"`)}</div>`).join("") : '<p class="muted">등록된 PC가 없습니다.</p>'}</div>
    <div class="dialog-actions">${button("닫기","close-dialog")}${button("PC 추가","wol-edit","plus","action-button")}</div>`);
}
function editWolPc(index) {
  const pcs=state.prefs.wolTargets ?? [];
  const pc=pcs[index];
  modal(pc ? "PC 편집" : "PC 추가","",`<form id="wol-form">
    ${field("PC 이름",`<input name="name" maxlength="40" required value="${esc(pc?.name ?? "")}">`)}
    ${field("유선 랜 MAC 주소",`<input name="mac" required placeholder="AA:BB:CC:DD:EE:FF" value="${esc(pc?.mac ?? "")}">`)}
    ${button("이 PC의 MAC 주소 가져오기","wol-mac","monitor")}
    <div id="wol-adapters" hidden>${field("이 PC의 유선 랜 어댑터",`<select name="adapter"><option value="">어댑터 선택</option>${demoEthernet.map(([name,mac])=>`<option value="${mac}">${name} · ${mac}</option>`).join("")}</select>`)}</div>
    <div class="inline-status error" id="wol-error" role="alert" hidden></div>
    <div class="dialog-actions">${button("취소","wol-settings")}<button class="action-button" type="submit">저장</button></div></form>`,data=>{
      const name=data.get("name").trim(), mac=normalizeWolMac(data.get("mac"));
      const error=!name ? "PC 이름을 입력하세요." : !mac ? "올바른 유선 랜 MAC 주소를 입력하세요."
        : pcs.some((other,i)=>i!==index&&other.mac===mac) ? "이미 등록된 MAC 주소입니다."
        : !pc&&pcs.length>=32 ? "PC는 최대 32대까지 등록할 수 있습니다." : "";
      if(error){$("wol-error").textContent=error;$("wol-error").hidden=false;return;}
      const next={name,mac,...(pc?.mac===mac && pc?.ip ? {ip:pc.ip} : {})};
      state.prefs.wolTargets=pc ? pcs.map((current,i)=>i===index ? next : current) : [...pcs,next];
      if(pc && pc.mac!==mac)wolMessages.delete(pc.mac);
      persist();
      render();
      wolSettings();
  },wolSettings);
}

function widgetActionMenu(markup,x,y,popup=$("widget-context")) {
  if(popup.matches(":popover-open"))popup.hidePopover();
  popup.innerHTML=markup;
  popup.showPopover();
  positionPopup(popup,x,y);
  popup.firstElementChild.focus();
}
function resourceMeter(label,value,tone,detail="") {
  return `<div class="resource-meter" style="--meter:var(--${tone});--used:${value}%">
    <span class="resource-label">${label}</span><strong>${value}%</strong>
    <progress aria-label="${label} 사용량" max="100" value="${value}"></progress>
    ${detail ? `<small class="resource-capacity">${detail}</small>` : ""}</div>`;
}
function pcStatusCard(widget) {
  const showing=flag=>Boolean((widget.metrics ?? widgetOptions.system.defaultMask)&flag);
  const percent=(used,total)=>Math.round(used/total*100);
  const model=(name,fullName,temp)=>`<div class="resource-model"><b title="${esc(fullName)}">${esc(name)}</b><span aria-label="온도 ${temp}도">${temp}°C</span></div>`;
  const cpu=showing(1) ? `<div class="resource-unit">
    ${model("AMD Ryzen 9 9950X","AMD Ryzen 9 9950X 16-Core Processor",48)}
    ${resourceMeter("CPU",12,"pc-cpu")}</div>` : "";
  const ram=showing(2) ? `<div class="resource-unit">${resourceMeter("RAM",43,"pc-ram","26.3 / 61.6 GiB")}</div>` : "";
  const gpu=showing(4), vram=showing(8);
  const graphics=gpu || vram ? `<div class="resource-adapters">
    <div class="resource-adapter" style="--group-metrics:${Number(gpu)+Number(vram)}" role="group" aria-label="${pcAdapter.name}">
      ${model(pcAdapter.name,pcAdapter.fullName,pcAdapter.temp)}
      ${gpu ? resourceMeter("GPU",pcAdapter.load,"pc-gpu") : ""}
      ${vram ? resourceMeter("VRAM",percent(pcAdapter.used,pcAdapter.total),"pc-vram",`${pcAdapter.used} / ${pcAdapter.total} GiB`) : ""}
    </div></div>` : "";
  const storage=showing(16) ? `<div class="resource-drives" aria-label="드라이브 사용량">${pcDrives.map(drive=>
    `<div class="resource-drive"><b>${drive.name}</b><span class="resource-capacity">${drive.used} / ${drive.total} GB ·</span>
      <strong>${percent(drive.used,drive.total)}%</strong>
      <small class="resource-capacity">· 여유 ${drive.total-drive.used} GB</small></div>`).join("")}</div>` : "";
  const meters=Number(!!cpu)+Number(!!ram)+Number(gpu)+Number(vram);
  return `<section class="card resources">${cardHeading("PC Status","metrics",'<span class="resource-uptime muted micro" title="Windows 부팅 후 경과 시간 · 시연 값">Uptime 2d 6h</span>')}
    <div class="resource-grid" style="--metric-count:${Math.max(1,meters)}">
      ${cpu || ram ? `<div class="resource-basic" style="--group-metrics:${Number(!!cpu)+Number(!!ram)}">${cpu}${ram}</div>` : ""}${graphics}${storage}
    </div></section>`;
}
function runningProcessApps() {
  return processApps.map((app,index)=>{
    const processes = Array.from({length:app.count},(_,instance)=>({
      pid:4200+index*200+instance*4, cpu:app.cpu/app.count,
      memory:app.memory/app.count, hasWindow:instance===0
    })).filter(entry=>!endedProcesses.has(entry.pid));
    const fraction = processes.length / app.count;
    return {...app, processes, cpu:app.cpu*fraction, memory:app.memory*fraction, protected:app.icon==="explorer"};
  }).filter(app=>app.processes.length);
}
function processRows(apps) {
  const query = processQuery.trim().toLowerCase();
  const pidMatch = /^(?:pid\s+)?(\d+)$/.exec(query);
  const visible = pidMatch ? apps.filter(app=>app.processes.some(entry=>entry.pid===Number(pidMatch[1])))
    : apps.filter(app=>[app.name, app.exe, app.publisher].some(value=>value.toLowerCase().includes(query)));
  const peak = Object.fromEntries(processMetrics.map(([key])=>[key,Math.max(1,...apps.map(app=>app[key]))]));
  const ordered = visible.sort((a,b)=>b[processSort]-a[processSort] || a.name.localeCompare(b.name));
  const memoryLabel = value=>value>=1024 ? `${(value/1024).toFixed(1)} GB` : `${Math.round(value)} MB`;
  return ordered.map(app=>{
    const expanded = pidMatch || expandedProcesses.has(app.icon);
    const metric = (key,value,label)=>`<td class="process-metric ${key}"${key===processSort && value>0 ? ` style="--heat:${5+18*value/peak[key]}%"` : ""}><b>${label}</b></td>`;
    const menu = (pid="")=>`<td class="process-action">${iconButton(app.protected ? "시스템 또는 보호된 프로세스" : `${esc(app.name)}${pid ? ` PID ${pid}` : ""} 작업`,"process-menu","more",
      `data-app="${app.icon}" data-pid="${pid}" aria-haspopup="true" ${app.protected ? 'disabled' : ""}`)}</td>`;
    return `<tr class="process-group"><th scope="row"><button type="button" class="process-app" data-action="process-expand" data-app="${app.icon}" aria-expanded="${Boolean(expanded)}" ${pidMatch ? "disabled" : ""}>
      ${icon("right")}<img src="assets/process-apps/${app.icon}.png" alt="" width="28" height="28" draggable="false"><span title="${esc(app.name)}">${esc(app.name)}</span>${app.processes.length>1 ? `<small aria-label="프로세스 ${app.processes.length}개">×${app.processes.length}</small>` : ""}</button></th>
      ${metric("cpu",app.cpu,`${app.cpu.toFixed(1)}%`)}${metric("memory",app.memory,memoryLabel(app.memory))}${pidMatch ? '<td class="process-action"></td>' : menu()}</tr>
      ${expanded ? app.processes.filter(entry=>!pidMatch || entry.pid===Number(pidMatch[1])).map(entry=>`<tr class="process-instance"><th scope="row">PID ${entry.pid}</th><td class="process-metric">${entry.cpu.toFixed(1)}%</td><td class="process-metric">${memoryLabel(entry.memory)}</td>${menu(entry.pid)}</tr>`).join("") : ""}`;
  }).join("") || `<tr><td colspan="4">${query ? "검색 결과가 없습니다." : "표시할 프로세스가 없습니다."}</td></tr>`;
}
function processCard() {
  const apps = runningProcessApps();
  const columns = processMetrics.map(([key,label,total])=>`<th scope="col" data-process-column="${key}"${processSort===key ? ' aria-sort="descending"' : ""}>${
    button(`<strong>${total}%</strong><span>${label}<span class="process-sort-arrow" aria-hidden="true"> ↓</span></span>`,"process-sort",null,"process-sort",`data-metric="${key}" aria-label="${label} 사용량 순으로 정렬" title="시스템 전체 ${label} 사용률 ${total}%"`)
  }</th>`).join("");
  return `<section class="card process-card">
    ${cardHeading("프로세스","metrics",'<span class="process-sample">예시 데이터</span>')}
    <div class="process-search">${icon("search")}<input type="text" aria-label="프로세스 검색" placeholder="앱 이름, 게시자 또는 PID" value="${esc(processQuery)}" data-process-search>
    ${iconButton("검색 지우기","process-clear","x",processQuery ? "" : "hidden")}</div>
    <div class="process-summary"><b>${apps.length}</b>개 앱 · <b>${apps.reduce((total,app)=>total+app.processes.length,0)}</b>개 프로세스</div>
    <div class="process-list" role="region" aria-label="앱별 사용량" tabindex="0"><table class="process-table" aria-label="앱별 CPU와 메모리 사용량">
      <thead><tr><th scope="col">앱</th>${columns}<th class="process-action" scope="col" aria-label="작업"></th></tr></thead>
      <tbody>${processRows(apps)}</tbody>
    </table></div>
    <div class="process-message" role="status" ${processMessage ? "" : "hidden"}>${esc(processMessage)}</div>
  </section>`;
}

function closeProcessMenu() {
  if (processContext.matches(":popover-open")) processContext.hidePopover();
}
function currentBrightnessShortcuts() {
  const saved = state.prefs.brightnessShortcuts;
  return saved && Array.isArray(saved.keys) && saved.keys.length===2 && saved.keys.every(key=>key==="" ||
    typeof key==="string" && brightnessKeyPattern.test(key) && /(?:Ctrl|Alt)\+/.test(key)) &&
    typeof saved.target==="string" ? saved : {target:"all",keys:["",""]};
}
function brightnessCard(measuring=false) {
  const monitors = brightnessDisplays.filter(display=>display.level!==null);
  if(monitors.length)lastSupportedBrightnessDisplays=monitors;
  const rows=measuring && !monitors.length ? lastSupportedBrightnessDisplays : monitors;
  return `<section class="card brightness-card">
    ${cardHeading("화면 밝기","sun",`<div class="brightness-actions">${iconButton("현재 밝기 새로고침","brightness-refresh","reset")}${button("단축키 설정","brightness-shortcuts",null,"quiet-button")}</div>`)}
    <div class="brightness-rows" role="region" aria-label="모니터 밝기 목록" tabindex="0">
      ${rows.length ? rows.map(display=>`<div class="brightness-display">
        <div class="brightness-display-head">${mark("monitor")}<b>${display.name}</b><output data-brightness-level="${display.id}">${display.level}%</output></div>
        <input type="range" min="0" max="100" value="${display.level}" data-brightness-display="${display.id}" aria-label="${display.name} 밝기">
      </div>`).join("") : '<p class="muted">밝기를 조절할 수 있는 화면이 없습니다.</p>'}
    </div></section>`;
}
let keyboardBatteryDemoStale = false;
function batteryCard() {
  const devices = [["AULA F108Pro V2","keyboard",80,"USB 동글",false,keyboardBatteryDemoStale],["무선 마우스","mouse",45,"USB 유선",true],
    ["SteelSeries Arctis Nova 5","headphones",15,"USB 동글",false,true]];
  return `<section class="card battery-card">
    ${cardHeading("무선 기기 배터리","battery",iconButton("배터리 새로고침","battery-refresh","reset"))}
    <div class="battery-rows" role="region" aria-label="기기 배터리 목록" tabindex="0">
      ${devices.map(([name,glyph,level,connection,charging,stale])=>`<div class="battery-device">
        <div class="battery-device-head">${mark(glyph)}<b title="${name}">${name}</b><strong>${level}%</strong></div>
        <progress aria-label="${name} 배터리" value="${level}" max="100" data-level="${level<=20?"low":level<60?"mid":"high"}"></progress>
        <small>${connection}${stale ? " · 마지막 확인" : charging ? ' · <span class="battery-charging">충전 중</span>' : ""}</small>
      </div>`).join("")}
    </div>
  </section>`;
}
function showBrightnessShortcuts() {
  const options = currentBrightnessShortcuts();
  const choices = [["all","모든 지원 화면","monitor"],...brightnessDisplays.filter(display=>display.level!==null).map(display=>[display.id,display.name,"monitor"])];
  const labels = ["밝기 올리기","밝기 내리기"];
  const fields = labels.map((label,index)=>`<div class="brightness-key-row">
    ${field(label,`<input readonly data-brightness-key="${index}" data-key-value="${esc(options.keys[index])}" value="${esc(options.keys[index].split("+").map(brightnessKeyName).join(" + "))}" placeholder="키 조합 누르기">`)}
    ${button("지우기","brightness-key-clear",null,"quiet-button",`data-index="${index}" aria-label="${label} 단축키 지우기"`)}</div>`).join("");
  modal("밝기 단축키","한 번 누를 때마다 5%p 조절",`<form>
    ${choiceField("brightness-target","대상 화면",choices,options.target,"brightnessTarget")}
    ${fields}<p id="brightness-key-error" role="status" class="muted"></p>
    <div class="dialog-actions">${button("취소","close-dialog")}<button type="submit" class="action-button">저장</button></div></form>`,data=>{
    const keys = [...dialog.querySelectorAll("[data-brightness-key]")].map(input=>input.dataset.keyValue);
    if(keys[0] && keys[0]===keys[1]) {$("brightness-key-error").textContent="올리기와 내리기에 서로 다른 키를 지정하세요.";return;}
    state.prefs.brightnessShortcuts={target:data.get("brightnessTarget"),keys};
    persist();dialog.close();notice("밝기 단축키를 저장했습니다.");
  });
}
function handleBrightnessKey(event) {
  const input = event.target.closest?.("[data-brightness-key]");
  const key = [event.ctrlKey&&"Ctrl",event.altKey&&"Alt",event.shiftKey&&"Shift",event.key.length===1?event.key.toUpperCase():event.key].filter(Boolean).join("+");
  const valid = !event.metaKey && (event.ctrlKey || event.altKey) && brightnessKeyPattern.test(key);
  if (input && event.key!=="Tab" && event.key!=="Escape") {
    event.preventDefault();
    if(valid) {input.dataset.keyValue=key;input.value=key.split("+").map(brightnessKeyName).join(" + ");}
    $("brightness-key-error").textContent=valid ? "" : "Ctrl 또는 Alt와 함께 키를 지정하세요.";
    return true;
  }
  if (!valid || event.repeat || dialog.open) return false;
  const {target,keys}=currentBrightnessShortcuts(), index=keys.indexOf(key);
  if(index<0)return false;
  event.preventDefault();
  for(const display of brightnessDisplays) {
    if(display.level===null || target!=="all" && target!==display.id)continue;
    display.level=clamp(display.level+(index===0?5:-5),0,100);
  }
  render();
  return true;
}
function processSelection({app:key,pid}) {
  const app = runningProcessApps().find(item=>item.icon===key);
  return app && {name:pid ? `${app.name} · PID ${pid}` : app.name,
    protected:app.protected, entries:pid ? app.processes.filter(entry=>entry.pid===Number(pid)) : app.processes};
}
function showProcessMenu(selection, trigger) {
  closeProcessMenu();
  const {app,pid} = trigger.dataset;
  const attrs = `data-app="${app}" data-pid="${pid}"`;
  processContext.innerHTML = button("앱 닫기","process-close",null,"process-menu-item",`${attrs} ${selection.entries.some(entry=>entry.hasWindow) ? "" : 'disabled title="닫을 기본 창이 없습니다."'}`) +
    button("작업 끝내기","process-end",null,"process-menu-item process-menu-danger",attrs);
  const rect = trigger.getBoundingClientRect();
  processContext.style.left = `${Math.max(8,rect.right-158)}px`;
  processContext.style.top = `${Math.min(rect.bottom+5,innerHeight-102)}px`;
  processContext.showPopover();
  processContext.querySelector("button:not(:disabled)")?.focus();
}
function changeProcessDemo(selection, force) {
  if (!selection || selection.protected) return;
  const targets = selection.entries.filter(entry=>force || entry.hasWindow);
  for (const target of targets) endedProcesses.add(target.pid);
  processMessage = `${selection.name} · ${force ? "종료" : "닫기"} ${targets.length}개 (시연)`;
  clearTimeout(processMessageTimer);
  processMessageTimer = setTimeout(()=>{
    processMessage="";
    const message=canvas.querySelector(".process-message");
    if(message){message.textContent="";message.hidden=true;}
  },4000);
  render();
}
function renderHome() {
  return renderWidgetPage("Home",widgetDraft?.widgets || state.prefs.homeWidgets);
}

function calendarDates(prefs=state.prefs,cursorKey=calendarCursor) {
  const cursor = at(cursorKey);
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
function calendarStyles(p) {
  const customDate = p.dateColor ? `--custom-cal-date:${displayColor(p,"dateColor")};` : "";
  return `${customDate}--cal-text:${displayColor(p,"textColor")};--cal-date:${displayColor(p,"dateColor")};--event-size:${p.textSize}px;--date-size:${p.dateSize}px;--cell-gap:${p.gap}px;--calendar-font:${calendarFont(p.font)}`;
}
let calendarSearchMatch=null;

const alertOptions = {
  timed: [["0","없음"],["1","시작 시각"],["2","5분 전"],["3","10분 전"],["4","30분 전"],["5","1시간 전"]],
  allDay: [["0","없음"],["6","당일 오전 9시"],["7","전날 오전 9시"]]
};

function eventCountdown(event) {
  const days = (Date.parse(event.date) - Date.parse(demoDate)) / 86400000;
  return event.showDDay === true && days > 0 ? "D-"+days : "";
}

function calendarEventLabel(event) {
  const countdown=eventCountdown(event);
  return countdown ? `<span class="cal-event-line"><span class="cal-event-title">${esc(event.title)}</span><span class="cal-event-dday"> - ${countdown}</span></span>` : esc(event.title);
}

function alertPreview(form,date) {
  const choice=form.elements.reminder.value;
  const daily=form.elements.allDay.checked;
  const time=daily?"09:00":form.elements.time.value;
  if(choice==="0" || !validEventDate(date) || !validEventTime(time)) return "";
  const offset = choice==="7" ? 1440 : ({2:5,3:10,4:30,5:60}[choice] ?? 0);
  const stamp=Date.parse(date+"T"+time+":00Z") - offset*60000;
  if(!Number.isFinite(stamp))return "";
  return new Intl.DateTimeFormat("ko-KR",{month:"long",day:"numeric",hour:"numeric",minute:"2-digit",hourCycle:"h23",timeZone:"UTC"}).format(stamp);
}

const calendarHolidayExamples = {
  "2026-12-25":"성탄절", "2027-01-01":"신정", "2027-02-06":"설날 연휴", "2027-02-07":"설날",
  "2027-02-08":"설날 연휴", "2027-02-09":"대체공휴일", "2027-09-14":"추석 연휴", "2027-09-15":"추석",
  "2027-09-16":"추석 연휴"
};

function renderCalendarGrid(p,{start,count,month},preview=false) {
  const weekendClass = day => p.weekend ? ({0:"sunday",6:"saturday"}[day] || "") : "";
  let row=0;
  const cells = Array.from({length:count},(_,index)=>{
    const date = plusDays(start,index);
    const key = keyDate(date);
    const entries = eventsFor(key);
    const holiday = p.showHolidays !== false ? calendarHolidayExamples[key] : null;
    const heading = `<span class="cal-day-heading"><span class="day-num">${date.getDate()}</span>${holiday ?
      `<span class="cal-holiday" title="${holiday}">${holiday}</span>` : ""}</span>`;
    const column=index%7+1;
    if(column===1)row++;
    let boundary="";
    if(month===null && date.getDate()===1){
      boundary=`<time class="cal-month-label" datetime="${key.slice(0,7)}" style="grid-area:${row}/${column}">${date.getMonth()+1}월</time>`;
      row++;
    }
    const cell=`data-day="${key}" style="grid-area:${row}/${column}"`;
    const weekend = weekendClass(date.getDay());
    const classes = [
      weekend ? `weekend ${weekend}` : "",
      !preview && key===selectedDay ? "selected" : "",
      p.today && key===demoDate ? "today" : "",
      month !== null && month!==date.getMonth() ? "out-month" : ""
    ].join(" ");
    if(preview){
      const first=entries[0];
      return `${boundary}<div class="cal-cell ${classes}" ${cell}>
        ${heading}
        ${first ? `<span class="cal-event" style="--event:${color(first.color)}" title="${esc(first.title)}">${esc(first.title)}</span><span class="cal-count">${entries.length}건</span>` : ""}
      </div>`;
    }
    return `${boundary}<button type="button" class="cal-cell ${classes}" ${cell} data-action="day-list" data-date="${key}" aria-label="${dateLabel(key)}${holiday ? ` ${holiday}` : ""} 일정 ${entries.length}건" aria-haspopup="dialog">
      ${heading}
      ${entries.slice(0,2).map(event=>`<span class="cal-event${calendarSearchMatch===event.id && key===selectedDay ? " search-match" : ""}" style="--event:${color(event.color)}" draggable="true" data-start="${event.date}" data-id="${esc(event.id)}">${calendarEventLabel(event)}</span>`).join("")}
      ${entries.length>2 ? `<span class="cal-more">외 ${entries.length-2}건</span>` : ""}
      ${entries.length ? `<span class="cal-more cal-count">${entries.length}건</span>` : ""}
    </button>`;
  }).join("");
  const weeks = days.map((_,index)=>{
    const dayIndex = (index+p.weekStart)%7, day = days[dayIndex], weekend = weekendClass(dayIndex);
    return `<span${weekend ? ` class="${weekend}"` : ""}><strong>${day}</strong><b>${day[0]}</b></span>`;
  }).join("");
  return `<div class="cal-week">${weeks}</div><div class="cal-grid">${cells}</div>`;
}
function renderCalendar() {
  const dates=calendarDates(), {label,month}=dates, p=state.prefs;
  return `<div class="panel-page calendar-page" style="${calendarStyles(p)}">
  ${pageHead(month===null ? `오늘은 ${at(demoDate).getFullYear()}년 ${dateLabel(demoDate)}` : label,month===null ? label : "",`<div class="segment" role="group" aria-label="달력 보기">${button("이어 보기","calendar-view","","",`data-view="rolling" aria-pressed="${p.view==="rolling"}"`)}${button("월간 보기","calendar-view","","",`data-view="month" aria-pressed="${p.view==="month"}"`)}</div>
    <div class="date-controls">${iconButton("이전","calendar-prev","left")}${button("오늘","calendar-today")}${iconButton("다음","calendar-next","right")}${iconButton("일정 검색","calendar-search","search")}</div>`)}
  <div class="calendar-main">${renderCalendarGrid(p,dates)}</div></div>`;
}


function deckAppKey(kind,target) {
  if(kind!=="app")return null;
  const key=target.trim().toLowerCase();
  return !key || deckSettingsTools.some(([,path])=>path.toLowerCase()===key) ? null : key;
}

function renderLaunchTile(item, mode = "launch") {
  const status = deckFeedback?.id === item.id ? deckFeedback : null;
  const running = scene==="deck" && mode==="launch" && demoRunningApps.has(deckAppKey(item.kind,item.target));
  const text = status?.detail ?? (item.kind === "volume" ? `${volume}%` :
    item.kind === "mute" ? (mute ? "켜짐" : "꺼짐") : deckKinds[item.kind][0]);
  const tone = status?.kind === "ok" ? "success" : status?.kind === "error" ? "fail" : "";
  return `<button type="button" class="deck-tile" style="--chip:${color(item.color)}" data-action="${mode}" data-id="${esc(item.id)}"
    aria-label="${esc(item.name)}${running ? " · 실행 중" : ""}" title="${esc(item.name)}${running ? " · 실행 중" : ""}"${mode==="deck-item"?' aria-describedby="deck-edit-help" aria-keyshortcuts="Alt+ArrowLeft Alt+ArrowRight Shift+F10"':""}>
    <i class="deck-icon">${tileIcon(item.kind === "media" && playing ? {...item,icon:"pause"} : item)}</i>
    <span class="deck-label"><b>${esc(item.name)}</b>${running ? '<small class="deck-running">실행 중</small>' : ""}
    ${!running || status?.kind==="error" ? `<small class="${tone}">${esc(text)}</small>` : ""}</span></button>`;
}

function renderDeck() {
  return `<div class="panel-page">${pageHead("Deck","",button("Deck 설정","settings-tab","gear","quiet-button",'data-tab="deck"'))}
    ${state.deck.length ? `<div class="deck-grid" id="deck-grid">${state.deck.map(item=>renderLaunchTile(item)).join("")}</div>` :
    '<div class="card muted">등록된 실행 버튼이 없습니다.</div>'}</div>`;
}

function audioCard() {
  return `<section class="card audio-card">${cardHeading("기본 오디오 장치","headphones",'<span class="muted micro">시연</span>')}
    <div class="form-grid">
      ${choiceField("audio-output","스피커 · 출력",audioDevices["audio-output"],state.prefs["audio-output"])}
      ${choiceField("audio-input","마이크 · 입력",audioDevices["audio-input"],state.prefs["audio-input"])}
    </div></section>`;
}

function renderDeckSettings() {
  const columns = [["0","자동","columns"],...Array.from({length:6},(_,index)=>[String(index+1),`${index+1}열`,"columns"])];
  const editRows=deckDraft.items.map(item=>
    `<div class="deck-edit-cell" data-deck-id="${esc(item.id)}">${renderLaunchTile(item,"deck-item")}</div>`).join("");
  return `<div class="panel-page settings-page">
    ${settingsHeader("deck","Deck 설정",button("취소","deck-cancel","x")+button("적용","deck-apply","check","action-button"))}
    <div class="deck-settings-bar">
      <p class="deck-settings-help" id="deck-edit-help">파일·폴더·링크를 놓아 추가 · 타일을 끌어 순서 변경</p>
      ${choiceField("deck-cols","열 수",columns,String(deckDraft.cols))}
    </div>
    <div class="deck-grid deck-board" id="deck-grid">${editRows}
      ${button("버튼 추가","deck-new","plus","deck-add-tile")}
    </div></div>`;
}

function settingsChoice(key,label,values,value,glyph) {
  return choiceField(`calendar-${key}`,label,Object.entries(values).map(([entry,text])=>[entry,text,glyph]),String(value),key);
}
function colorField(label,name,value,pickerAction) {
  const key=`hex-${name}`;
  return `<div class="field hex-field"><label for="${key}"><span>${label}</span></label><div class="hex-control">
    ${pickerAction
      ? `<button type="button" class="deck-color-swatch" data-action="${pickerAction}" style="--swatch:${value}" aria-label="색상 선택" aria-haspopup="dialog"></button>`
      : `<input type="color" class="hex-swatch" value="${value}" aria-label="${label} 팔레트">`}
    <input type="text" id="${key}" name="${name}" value="${value}" inputmode="text" ${pickerAction ? 'pattern="\\s*#?[0-9A-Fa-f]{6}\\s*"' : 'maxlength="7" pattern="#[0-9A-Fa-f]{6}"'} required data-hex-color spellcheck="false">
  </div></div>`;
}
function choiceField(key,label,items,value,name) {
  const [selected,text,glyph]=items.find(([entry])=>entry===value) || items[0];
  return `<div class="choice-field">
    <span class="choice-label" id="${key}-label">${label}</span>
    <input type="hidden" id="${key}" value="${esc(selected)}"${name?` name="${name}"`:""}>
    <button type="button" class="choice-trigger" data-action="choice-open" aria-haspopup="listbox" aria-expanded="false"
      aria-controls="${key}-menu" aria-labelledby="${key}-label ${key}-value">
      <span class="choice-icon">${icon(glyph)}</span><span class="choice-value" id="${key}-value">${esc(text)}</span>${icon("down")}
    </button>
    <div class="choice-menu" id="${key}-menu" role="listbox" aria-labelledby="${key}-label" popover="manual">
      ${items.map(([entry,title,symbol])=>`<button type="button" class="choice-option" role="option" tabindex="-1" aria-selected="${entry===selected}"
        data-action="choice-select" data-value="${esc(entry)}"><span class="choice-icon">${icon(symbol)}</span>
        <span class="choice-value">${esc(title)}</span><span class="choice-check">${icon("check")}</span></button>`).join("")}
    </div>
  </div>`;
}
function positionPopup(popup,x,y) {
  const bounds=popup.getBoundingClientRect();
  popup.style.left=`${clamp(x,6,Math.max(6,document.documentElement.clientWidth-bounds.width-6))}px`;
  popup.style.top=`${clamp(y,6,Math.max(6,window.innerHeight-bounds.height-6))}px`;
}
function closeChoices(keep=null) {
  for(const popup of document.querySelectorAll(".choice-menu:popover-open")){
    if(popup.parentElement===keep)continue;
    popup.hidePopover();
    popup.previousElementSibling.setAttribute("aria-expanded","false");
  }
}
function openChoice(trigger) {
  const popup=trigger.nextElementSibling;
  const alreadyOpen=popup.matches(":popover-open");
  closeChoices();
  if(alreadyOpen)return;
  const anchor=trigger.getBoundingClientRect();
  const below=window.innerHeight-anchor.bottom-10, above=anchor.top-10;
  popup.style.width=`${Math.min(Math.max(anchor.width,185),document.documentElement.clientWidth-12)}px`;
  popup.style.maxHeight=`${Math.min(260,Math.max(above,below))}px`;
  popup.showPopover();
  const height=popup.getBoundingClientRect().height;
  positionPopup(popup,anchor.left,below<height && above>below ? anchor.top-height-4 : anchor.bottom+4);
  trigger.setAttribute("aria-expanded","true");
  popup.querySelector('[aria-selected="true"]').focus({preventScroll:true});
}
function setChoice(field,value) {
  const selected=[...field.querySelectorAll(".choice-option")].find(option=>option.dataset.value===value);
  if(!selected)return null;
  const input=field.querySelector("input"), trigger=field.querySelector(".choice-trigger");
  input.value=value;
  trigger.querySelector(".choice-icon").innerHTML=selected.querySelector(".choice-icon").innerHTML;
  trigger.querySelector(".choice-value").textContent=selected.querySelector(".choice-value").textContent;
  for(const option of field.querySelectorAll(".choice-option"))option.setAttribute("aria-selected",String(option===selected));
  return input;
}
function field(label, control) {
  return `<label class="field"><span>${label}</span>${control}</label>`;
}
function check(label,name,value) {
  return `<label class="check-row"><input type="checkbox" name="${name}" ${value?"checked":""}> ${label}</label>`;
}
function settingNav(page) {
  return `<nav class="setting-tabs" aria-label="설정 분류">${[
    ["달력 설정","calendar","tune"],["Deck 설정","deck","edit"],["데이터","data","database"]
  ].map(([label,key,svg])=>button(label,"settings-tab",svg,"quiet-button",`data-tab="${key}" aria-current="${key===page}"`)).join("")}</nav>`;
}
function settingsHeader(page,title,actions="") {
  return `<header class="settings-heading">${pageHead(title,"",actions)}${settingNav(page)}</header>`;
}
function calendarSettingsPreview(p) {
  const dates=calendarDates({...p,view:"rolling"},demoDate);
  const following=p.weeks-p.pastWeeks-1;
  const range=[p.pastWeeks ? `지난 ${p.pastWeeks}주` : "", "이번 주", following ? `다음 ${following}주` : ""].filter(Boolean).join(" + ");
  return `<div class="calendar-preview-range"><strong>${dates.label}</strong><span>${range}</span></div>
    <div class="calendar-preview-grid" style="${calendarStyles(p)};--preview-bg:rgb(${hexChannels(displayColor(p,"bg"))} / ${p.opacity/100})">
      ${renderCalendarGrid(p,dates,true)}
    </div>`;
}
function renderSettings() {
  const prefs = prefsDraft || state.prefs;
  const actions = button("취소","settings-cancel","x")+button("적용","settings-apply","check","action-button");
  if (settingsTab === "deck") return renderDeckSettings();
  return `<div class="panel-page settings-page">
    ${settingsHeader("calendar","달력 설정",actions)}
    <div class="settings-grid">
      <section class="card">${cardHeading("배경과 글자","tune")}
        <div class="form-grid">
          ${colorField("패널 배경색","bg",displayColor(prefs,"bg"))}
          ${field(`배경 불투명도 <output id="opacity-output">${prefs.opacity}%</output>`,`<input name="opacity" type="range" min="35" max="100" value="${prefs.opacity}">`)}
          ${colorField("날짜 색","dateColor",displayColor(prefs,"dateColor"))}
          ${colorField("일정 글자 색","textColor",displayColor(prefs,"textColor"))}
          ${field("날짜 글자 크기",`<input name="dateSize" type="number" min="9" max="24" value="${prefs.dateSize}">`)}
          ${field("일정 글자 크기",`<input name="textSize" type="number" min="9" max="22" value="${prefs.textSize}">`)}
        </div>
        <p>${button("테마 기본 색으로 되돌리기","reset-calendar-colors","reset")}</p>
      </section>
      <section class="card">${cardHeading("표시 범위와 강조","calendar")}
        <div class="form-grid">
          ${settingsChoice("font","글꼴",{nanumsquare:"나눔스퀘어",system:"시스템 고딕",serif:"명조",mono:"고정폭"},prefs.font,"editor")}
          ${field("셀 간격",`<input name="gap" type="number" min="0" max="9" value="${prefs.gap}">`)}
          ${settingsChoice("weekStart","시작 요일",{"0":"일요일","1":"월요일"},prefs.weekStart,"calendar")}
          <div class="fields">${check("오늘 강조","today",prefs.today)}${check("주말 강조","weekend",prefs.weekend)}${check("한국 공휴일 표시","showHolidays",prefs.showHolidays !== false)}</div>
        </div>
        <div class="calendar-range-settings">
          <h3>이어 보기 범위</h3>
          <div class="form-grid">
            ${settingsChoice("weeks","표시할 전체 주 수",{"3":"3주","4":"4주","5":"5주","6":"6주"},prefs.weeks,"calendar")}
            ${settingsChoice("pastWeeks","표시 시작 주",{"0":"이번 주부터","1":"1주 전부터","2":"2주 전부터"},prefs.pastWeeks,"calendar")}
          </div>
        </div>
      </section>
      <section class="card calendar-settings-preview">${cardHeading("이어 보기 미리보기","eye")}
        <div id="calendar-settings-preview">${calendarSettingsPreview(prefs)}</div>
      </section>
    </div>
  </div>`;
}
function dataFacts(entries) {
  return `<dl class="data-facts">${entries.map(([label,value])=>`<div><dt>${label}</dt><dd>${value}</dd></div>`).join("")}</dl>`;
}
function renderData() {
  const last = state.backup ? esc(state.backup.name) : "내보낸 파일 없음";
  const automatic = state.automaticBackupAt
    ? new Date(state.automaticBackupAt).toLocaleString("ko-KR")
    : "저장된 변경이 생기면 자동 백업합니다.";
  return `<div class="panel-page settings-page data-settings">
  ${settingsHeader("data","데이터 관리")}
  <div class="data-layout">
    <section class="card data-card">${cardHeading("전체 데이터","database")}
      <p>일정, Deck, 홈 위젯과 화면 설정을 함께 보관합니다.</p>
      ${dataFacts([["최근 전체 백업",last]])}
      <div class="data-card-actions button-bar">${button("전체 내보내기","backup-export","download","quiet-button", 'data-full="true"')}${button("전체 가져오기","backup-import","upload","quiet-button",'data-full="true"')}</div>
    </section>
    <section class="card data-card">${cardHeading("일정만","calendar")}
      <p>일정 ${state.events.length}건을 전송할 수 있습니다. 받는 PC의 Deck과 홈 설정은 유지됩니다.</p>
      <div class="data-card-actions button-bar">${button("일정 내보내기","backup-export","download","action-button")}${button("일정 가져오기","backup-import","upload")}</div>
    </section>
    <section class="card data-card data-recovery">${cardHeading("자동 전체 백업","info")}
      <p>변경을 저장할 때마다 오늘 백업을 갱신하며 최근 7일분을 보관합니다.</p>
      ${dataFacts([["최근 자동 백업",automatic]])}
      ${feedback(dataFeedback)}
      <div class="data-card-actions button-bar">
        ${rollbackSnapshot ? button("가져오기 전으로 되돌리기","restore-undo","reset") : ""}
        ${button("예제 일정","sample-backup")}
        ${button("예제 전체 백업","sample-backup",null,"",'data-full="true"')}
        ${button("손상 파일 시연","bad-backup","info")}
      </div>
    </section>
  </div></div>`;
}
function widgetKey(widget) {
  return widget.id || widget.key;
}
const widgetAreaWidth = () => Math.max(1,canvas.clientWidth-(panel.clientWidth<=530?24:32));
const widgetBand = () => widgetAreaWidth()>=700 ? "wide" : "narrow";
const widgetRows = (height,band) => Math.ceil((height+widgetRowGap(band))/(widgetRow+widgetRowGap(band)));
const widgetSpanWidth = (width,cols,span) => (width+widgetGap)/cols*span-widgetGap;
const widgetLayoutWidth = (widgets,width) => Math.max(width,...widgets.map(widget=>widgetDimensions[widget.key][0]));

function widgetMinimumSpan(widget,band,width) {
  const [minWidth]=widgetDimensions[widget.key], cols=widgetColumns[band];
  return Math.min(cols,Math.ceil((minWidth+widgetGap)*cols/(width+widgetGap)));
}
function widgetMinHeight(widget,width) {
  return widget.key==="audio" && width>=350 ? 96 : widgetDimensions[widget.key][1];
}

function overlapsWidget(a,b) {
  return a.x < b.x+b.w && b.x < a.x+a.w && a.y < b.y+b.h && b.y < a.y+a.h;
}
function widgetDefaultWidth(widget,band) {
  const cols=widgetColumns[band];
  if(band==="narrow" || widget.size==="large" || widget.span===2 || ["processes","brightness"].includes(widget.key) ||
    widget.key==="home-assistant")return cols;
  return widget.size==="small" || ["clock","agenda","weather-summary"].includes(widget.key) ? 2 : 3;
}

function widgetNaturalSize(widget,width,band,markup=widgetCard(widget),inspect=false) {
  if(widget.key==="brightness")markup=brightnessCard(true);
  const [,,maxHeight]=widgetDimensions[widget.key];
  const probe=document.createElement("article");
  probe.className="panel-page widget-tile widget-measure";
  probe.dataset.card=widget.key;
  probe.dataset.heightMode="auto";
  Object.assign(probe.style,{width:`${width}px`,height:`${maxHeight}px`});
  probe.innerHTML=`<div class="widget-live-content" inert>${markup}</div>`;
  canvas.append(probe);
  const card=probe.firstElementChild.firstElementChild;
  let minimum=widgetMinHeight(widget,width);
  if(card.hasAttribute("data-agenda-empty"))minimum=72;
  if(widget.key==="note")minimum=146;
  if(widget.key==="ai")minimum=72;
  if(widget.key==="system" && width>=460 && card.querySelector(".resource-model,.resource-capacity"))minimum=171;
  const measure=()=>clamp(Math.ceil(card.getBoundingClientRect().height),minimum,maxHeight);
  let displayHeight=measure();
  if(widget.key==="agenda"){
    probe.style.height=`${minimum}px`;
    const compactHeight=measure();
    if(compactHeight<=160)displayHeight=compactHeight;
  }
  probe.style.height=`${displayHeight}px`;
  const fittedHeight=measure();
  displayHeight=Math.max(displayHeight,fittedHeight);
  const size={h:widgetRows(displayHeight,band),displayHeight};
  if(inspect){
    probe.style.height=`${displayHeight}px`;
    probe.firstElementChild.style.height=card.style.height="100%";
    Object.assign(size,recommendationContent(widget,card));
  }
  probe.remove();
  return size;
}
function placeWidget(occupied,shape,cols,startRow=0) {
  for(let y=startRow;y+shape.h<=maxWidgetRows;y++) {
    for(let x=0;x+shape.w<=cols;x++) {
      const candidate={x,y,...shape};
      if(!occupied.some(slot=>overlapsWidget(candidate,slot)))return candidate;
    }
  }
  return null;
}
function widgetLayout(widgets,band,width,markups) {
  const cols=widgetColumns[band], result=new Map();
  const order=[...widgets].sort((a,b)=>{
    const aSlot=a.slots?.[band], bSlot=b.slots?.[band];
    if(aSlot && bSlot)return aSlot.y-bSlot.y || aSlot.x-bSlot.x;
    if(aSlot || bSlot)return aSlot ? -1 : 1;
    if(band!=="narrow")return 0;
    const aWide=a.slots?.wide, bWide=b.slots?.wide;
    return (aWide?.y ?? maxWidgetRows)-(bWide?.y ?? maxWidgetRows) || (aWide?.x ?? 0)-(bWide?.x ?? 0);
  });
  const plans=order.map(widget=>{
    const saved=widget.slots?.[band];
    const autoHeight=!saved || saved.autoHeight===true;
    const w=Math.max(widgetMinimumSpan(widget,band,width),saved?.w ?? widgetDefaultWidth(widget,band));
    const slotWidth=widgetSpanWidth(width,cols,w);
    const size=autoHeight ? widgetNaturalSize(widget,slotWidth,band,markups?.get(widgetKey(widget))) :
      {h:Math.max(widgetRows(widgetMinHeight(widget,slotWidth),band),saved.h)};
    return {key:widgetKey(widget),saved,autoHeight,w,size};
  });
  for(const {key,saved,autoHeight,w,size} of plans){
    if(result.has(key))continue;
    const occupied=[...result.values()];
    if(saved?.alignRow && autoHeight){
      const peers=plans.filter(plan=>plan.autoHeight && plan.saved?.alignRow && plan.saved.y===saved.y);
      if(peers.length>1 && peers.every(plan=>plan.w===plan.saved.w)){
        const h=Math.max(...peers.map(plan=>plan.size.h));
        const displayHeight=Math.max(...peers.map(plan=>plan.size.displayHeight));
        const row=peers.map(plan=>({key:plan.key,x:plan.saved.x,w:plan.w,h,displayHeight,autoHeight:true,alignRow:true}));
        const separated=row.slice(1).every((plan,i)=>row[i].x+row[i].w<=plan.x);
        if(separated){
          let y=saved.y;
          while(y+h<=maxWidgetRows){
            const collisions=occupied.filter(other=>row.some(plan=>overlapsWidget({...plan,y},other)));
            if(!collisions.length){
              for(const {key:peer,...slot} of row)result.set(peer,{...slot,y});
              break;
            }
            y=Math.max(...collisions.map(other=>other.y+other.h));
          }
          if(result.has(key))continue;
        }
      }
    }
    const {h}=size;
    let slot;
    if(saved){
      const candidate={x:Math.min(cols-w,saved.x),y:saved.y,w,h};
      while(candidate.y+h<=maxWidgetRows){
        const collisions=occupied.filter(other=>overlapsWidget(candidate,other));
        if(!collisions.length){slot=candidate;break;}
        candidate.y=Math.max(...collisions.map(other=>other.y+other.h));
      }
    }
    slot??=placeWidget(occupied,{w,h},cols);
    if(slot)result.set(key,{...slot,...size,autoHeight});
  }
  return result;
}

const recommendationDetails={
  agenda:{".home-agenda-list li b":2},
  favorites:{".shortcuts .deck-label b":2,".shortcuts .deck-label small":0.5},
  clock:{'[data-clock-date="local"],[data-clock-date="year"]':1},
  ai:{".agent-percent":3,".agent-reset time":1,".session-row b":2},
  system:{".resource-meter strong,.resource-drive strong":2,".resource-model b":1.5,".resource-model span,.resource-capacity":1},
  "weather-summary":{".weather-hourly ul":3,".weather-week ul":4.5},
  brightness:{".brightness-display input":3},
  batteries:{".battery-device strong":2},
  processes:{".process-group,.process-instance":0.75},
  media:{".media-artist,.media-timeline":1},
  audio:{".choice-trigger":2},
};
function recommendationContent(widget,card) {
  const bounds=card.getBoundingClientRect();
  const lists=".brightness-rows,.battery-rows,.process-list,.note-body";
  const isVisible=element=>{
    const rect=element.getBoundingClientRect();
    const viewport=element.closest(lists)?.getBoundingClientRect() ?? bounds;
    return rect.width>0 && rect.height>0 && rect.bottom<=Math.min(bounds.bottom,viewport.bottom)+1 &&
      rect.right<=Math.min(bounds.right,viewport.right)+1;
  };
  const fitsText=element=>element.scrollWidth<=element.clientWidth+1;
  const essentials=card.querySelectorAll(".card-title h3,.card-head :is(button,a),.widget-action,.choice-trigger,.media-playback button");
  const clipped=[...essentials].some(element=>!isVisible(element) || !fitsText(element)) ||
    card.scrollWidth>card.clientWidth+1;
  let info=0, scroll=0;
  for(const [selector,value] of Object.entries(recommendationDetails[widget.key] ?? {})){
    for(const element of card.querySelectorAll(selector)){
      if(isVisible(element))info+=value*(fitsText(element)?1:0.5);
    }
  }
  for(const element of card.querySelectorAll(lists)){
    scroll+=Math.max(0,element.scrollHeight-element.clientHeight);
  }
  if(widget.key==="note" && widget.text?.trim()){
    const body=card.querySelector(".note-body");
    info=6*Math.min(1,body.clientHeight/body.scrollHeight);
  }
  return {info,scroll,clipped};
}

function recommendWidgetLayout(widgets,layout,band,width) {
  const cols=widgetColumns[band];
  const ordered=widgets.map(widget=>({widget,key:widgetKey(widget),slot:layout.get(widgetKey(widget))}))
    .sort((a,b)=>a.slot.y-b.slot.y || a.slot.x-b.slot.x);
  const rowBreaks=ordered.map(({slot},index)=>{
    const previous=ordered[index-1]?.slot;
    return previous && slot.y-previous.y<=2 &&
      (previous.x+previous.w<=slot.x || slot.x+slot.w<=previous.x) ? 4 : 0;
  });
  const options=ordered.map(({widget,slot})=>{
    const saved=widget.slots?.[band];
    const manualHeight=saved && !slot.autoHeight;
    if(manualHeight)return [{w:slot.w,h:slot.h,cost:0,manualHeight:true,saved}];
    const minimum=widgetMinimumSpan(widget,band,width);
    const fixed=band==="narrow" || widget.key==="processes" || widget.size==="large" || widget.span===2;
    const compact=widget.key==="clock" || widget.key==="note" && (widget.text?.length ?? 0)<80;
    const preferred=compact ? Math.max(2,minimum) :
      Math.max(minimum,widgetDefaultWidth(widget,band));
    const first=saved?.manualWidth ? slot.w : fixed ? cols : minimum;
    const last=saved?.manualWidth ? first : cols;
    const markup=widgetCard(widget);
    const measured=Array.from({length:last-first+1},(_,offset)=>{
      const w=first+offset;
      const size=widgetNaturalSize(widget,widgetSpanWidth(width,cols,w),band,markup,true);
      const widthCost=.45*Math.abs(w-preferred)+(compact ? .95*Math.max(0,w-preferred) : 0);
      return {w,...size,cost:widthCost+.035*size.scroll-.7*size.info,saved};
    });
    const valid=measured.filter(shape=>!shape.clipped);
    return valid.length ? valid : measured.slice(-1);
  });
  const best=Array(ordered.length+1);
  best[ordered.length]={cost:0,rows:0};
  for(let start=ordered.length-1;start>=0;start--){
    const row=[];
    function tryRow(next,used,height,area,cost){
      if(row.length && best[next] && height+best[next].rows<=maxWidgetRows){
        const padding=used*height-area;
        const score=1.65*height + .32*(cols-used)*height + .22*padding + cost + best[next].cost + (rowBreaks[next] ?? 0);
        if(!best[start] || score<best[start].cost-1e-8)
          best[start]={cost:score,rows:height+best[next].rows,height,next,shapes:[...row]};
      }
      if(next===ordered.length || used===cols)return;
      for(const shape of options[next]){
        if(used+shape.w>cols)continue;
        row.push(shape);
        tryRow(next+1,used+shape.w,Math.max(height,shape.h),area+shape.w*shape.h,cost+shape.cost);
        row.pop();
      }
    }
    tryRow(start,0,0,0,0);
  }
  if(!best[0])return null;
  const result=new Map();
  for(let start=0,y=0;start<ordered.length;){
    const {shapes,height,next}=best[start];
    const alignRow=shapes.length>1 && shapes.every(shape=>!shape.manualHeight);
    let x=0;
    for(const [index,shape] of shapes.entries()){
      const {saved,manualHeight}=shape;
      result.set(ordered[start+index].key,{x,y,
        w:manualHeight || saved?.manualWidth ? saved.w : shape.w,
        h:manualHeight ? saved.h : alignRow ? height : shape.h,
        autoHeight:!manualHeight,alignRow,manualWidth:saved?.manualWidth});
      x+=shape.w;
    }
    y+=height;
    start=next;
  }
  return result;
}

function widgetGridArea({x,y,w,h}) {
  return `${y+1}/${x+1}/span ${h}/span ${w}`;
}
function widgetDisplayHeight(slot) {
  return slot.autoHeight ? `${slot.displayHeight}px` : "";
}
function storedWidgetSlot({x,y,w,h,autoHeight,alignRow,manualWidth}) {
  return {x,y,w,h,autoHeight,...(alignRow ? {alignRow} : {}),...(manualWidth ? {manualWidth} : {})};
}
function refreshWidgetGrid(surface=canvas.querySelector(".widget-surface")) {
  if(!surface)return;
  if(activeNote){noteGridRefreshPending=true;return;}
  cancelWidgetGesture();
  noteGridRefreshPending=false;
  const route=scene==="layout"?layoutView:scene;
  const widgets=standaloneWidgets.has(route) ? [{key:route}] :
    widgetDraft?.widgets || currentPage(route)?.widgets || state.prefs.homeWidgets;
  surface.outerHTML=renderWidgetGrid(widgets);
}
function renderWidgetGrid(widgets) {
  const edit=!!widgetDraft && !editing;
  if(!widgets.length)return '<div class="card muted">표시할 위젯을 추가하세요.</div>';
  const band=widgetBand(), availableWidth=widgetAreaWidth(), width=widgetLayoutWidth(widgets,availableWidth);
  const markups=new Map(widgets.map(widget=>[widgetKey(widget),widgetCard(widget)]));
  const layout=widgetLayout(widgets,band,width,markups);
  return `<div class="widget-surface ${edit?"is-widget-editing":""}" data-band="${band}" data-width="${width}"
    data-available-width="${availableWidth}" style="--widget-cols:${widgetColumns[band]};--widget-row-gap:${widgetRowGap(band)}px;min-inline-size:${width}px">
    ${widgets.map(widget=>{
      const key=widgetKey(widget), label=galleryWidgets[widget.key][1], slot=layout.get(key);
      if(!slot)return "";
      return `<article class="widget-tile" data-widget-id="${esc(key)}" data-card="${widget.key}"
        data-height-mode="${slot.autoHeight?"auto":"manual"}" style="grid-area:${widgetGridArea(slot)};block-size:${widgetDisplayHeight(slot)}">
        <div class="widget-live-content" ${edit?"inert":""}>${markups.get(key)}</div>
        ${edit?`<button type="button" class="widget-grab" data-widget-handle="move" aria-label="${label} 이동" title="드래그하여 이동"></button>
          ${Object.entries(widgetEdges).map(([edge,side])=>`<button type="button" class="widget-resizer edge-${edge}" data-widget-handle="${edge}" aria-label="${label} ${side} 크기 조절"></button>`).join("")}
          <div class="widget-tile-tools">${widget.key==="wol" ? iconButton("WOL 위젯 설정","wol-settings","gear") : Object.hasOwn(widgetOptions,widget.key) ? iconButton(`${label} 설정`,"widget-options","gear",`data-id="${esc(key)}"`) : ""}
          ${slot.autoHeight && !widget.slots?.[band]?.manualWidth ? "" : iconButton("추천에서 크기 조절 허용","widget-auto-height","reset",`data-id="${esc(key)}"`)}
          ${iconButton("위젯 제거","page-widget-remove","x",`data-id="${esc(key)}"`)}</div>`:""}
      </article>`;
    }).join("")}</div>`;
}
function noteMarkup(text, format) {
  const bullets=new Set(format?.bullets);
  const marks=format?.marks ?? [];
  let offset=0;
  let index=0;
  let listOpen=false;
  let markup="";
  const lines=text.replace(/\r\n?/g,"\n").split("\n");
  for(const [line,value] of lines.entries()){
    let content="";
    let position=0;
    while(index<marks.length && marks[index].start<offset+value.length){
      const {start,length,bold,strike}=marks[index++];
      const column=start-offset;
      content+=esc(value.slice(position,column));
      let styled=esc(value.slice(column,column+length));
      if(bold)styled=`<strong>${styled}</strong>`;
      if(strike)styled=`<s>${styled}</s>`;
      content+=styled;
      position=column+length;
    }
    content=(content+esc(value.slice(position))) || "<br>";
    const bullet=bullets.has(line);
    if(bullet!==listOpen)markup+=bullet?"<ul>":"</ul>";
    listOpen=bullet;
    markup+=bullet?`<li>${content}</li>`:`<div>${content}</div>`;
    offset+=value.length+1;
  }
  return markup+(listOpen?"</ul>":"");
}

function readNote(editor) {
  let text="";
  let line=-1;
  let inLine=false;
  const marks=[];
  const bullets=[];
  function beginLine(bullet){
    if(++line>0)text+="\n";
    if(bullet)bullets.push(line);
    inLine=true;
  }
  function read(node,bold=false,strike=false){
    if(node.nodeType===3){
      if(!inLine)beginLine(false);
      const value=node.data;
      if(value && (bold || strike))marks.push({start:text.length,length:value.length,bold,strike});
      text+=value;
      return;
    }
    if(node.nodeType!==1)return;
    const tag=node.tagName;
    if(tag==="BR"){
      if(!inLine)beginLine(false);
      if(node.nextSibling)beginLine(false);
      return;
    }
    const block=["DIV","P","LI"].includes(tag);
    const previousLine=line;
    if(block)inLine=false;
    if(tag==="LI")beginLine(true);
    const weight=node.style.fontWeight;
    const decoration=node.style.textDecorationLine || node.style.textDecoration;
    const childBold=weight ? (weight==="bold" || Number(weight)>=600) : bold || tag==="B" || tag==="STRONG";
    const childStrike=strike || ["S","STRIKE","DEL"].includes(tag) || decoration.includes("line-through");
    for(const child of node.childNodes)read(child,childBold,childStrike);
    if(block){
      if(line===previousLine)beginLine(false);
      inLine=false;
    }
  }
  for(const child of editor.childNodes)read(child);
  return {text,format:marks.length || bullets.length ? {marks,bullets} : undefined};
}

function validNoteFormat(text,format){
  if(format===undefined)return true;
  if(typeof text!=="string" || text.includes("\r") ||
    !Array.isArray(format?.marks) || !Array.isArray(format.bullets))return false;
  let end=0;
  for(const mark of format.marks){
    if(!mark || !Number.isInteger(mark.start) || !Number.isInteger(mark.length) || mark.start<end ||
      mark.length<1 || mark.start+mark.length>text.length || typeof mark.bold!=="boolean" ||
      typeof mark.strike!=="boolean" || (!mark.bold && !mark.strike) ||
      text.slice(mark.start,mark.start+mark.length).includes("\n"))return false;
    end=mark.start+mark.length;
  }
  const lines=text.split("\n").length;
  return format.bullets.every((number,index)=>Number.isInteger(number) && number>=0 && number<lines &&
    (index===0 || number>format.bullets[index-1]));
}

function noteCard(widget){
  const {text="",format}=unsavedNotes.get(widget) ?? widget;
  const invalid=text.length>noteLengthLimit;
  const formatButton=(command,label,content)=>`<button type="button" class="icon-button" data-note-format="${command}" aria-label="${label}" title="${label}">${content}</button>`;
  return `<section class="card note-card">${cardHeading("스티커 메모","edit",
    iconButton("메모 삭제","page-widget-remove","x",`data-id="${esc(widgetKey(widget))}"`))}
    <div class="note-body" data-note-body data-empty="${!text && !format}" contenteditable="true" role="textbox"
      aria-multiline="true" aria-label="메모 내용" aria-invalid="${invalid}" spellcheck="false">${noteMarkup(text,format)}</div>
    <p class="note-error" role="alert" ${invalid?'':'hidden'}>메모는 ${noteLengthLimit}자까지 저장할 수 있습니다.</p>
    <div class="note-toolbar" role="group" aria-label="메모 서식" hidden>
      ${formatButton("bold","굵게","<strong>B</strong>")}
      ${formatButton("strikeThrough","취소선","<s>ab</s>")}
      ${formatButton("insertUnorderedList","글머리표",icon("list"))}
    </div></section>`;
}

function beginNoteEdit(body){
  const id=body.closest(".widget-tile")?.dataset.widgetId;
  const widget=activeWidgetPage()?.widgets.find(item=>widgetKey(item)===id);
  if(!widget || widgetDraft || editing || activeNote?.body===body)return;
  finishNoteEdit();
  const card=body.closest(".note-card");
  const toolbar=card.querySelector(".note-toolbar");
  activeNote={body,card,toolbar,widget,dirty:false};
  toolbar.hidden=false;
}

function finishNoteEdit(){
  if(!activeNote)return;
  const {body,toolbar,widget,dirty}=activeNote;
  activeNote=null;
  if(dirty){
    const note=readNote(body);
    if(note.text.length>noteLengthLimit)unsavedNotes.set(widget,note);
    else {
      unsavedNotes.delete(widget);
      widget.text=note.text;
      if(note.format)widget.format=note.format;
      else delete widget.format;
      persist();
      if(body.closest('[data-height-mode="auto"]'))noteGridRefreshPending=true;
      body.scrollTop=0;
    }
  }
  if(document.activeElement===body || toolbar.contains(document.activeElement))document.activeElement.blur();
  toolbar.hidden=true;
}

function refreshAfterNoteEdit(){
  if(!activeNote && noteGridRefreshPending)refreshWidgetGrid();
}

function mediaContent() {
  const playing=mediaDemoState==="playing";
  const track=mediaDemoTracks[mediaTrackIndex];
  return `<div class="media-track">
    <div class="media-cover" data-track="${mediaTrackIndex}" role="img" aria-label="${track.title} 앨범 아트"></div>
    <div class="media-track-copy">
      <small class="media-status" data-playing="${playing}">${playing?"재생 중":"일시정지"}</small>
      <h3>${track.title}</h3>
      <p class="media-artist">${track.artist}</p>
    </div>
    <div class="media-playback" role="group" aria-label="미디어 재생 조작">
      ${iconButton("이전 곡","media-previous","previousTrack")}
      ${iconButton(playing?"일시정지":"재생","media-toggle",playing?"pause":"play")}
      ${iconButton("다음 곡","media-next","nextTrack")}
    </div>

  </div>${track.duration > 0 ? `<div class="media-timeline">
    ${track.seek ? `<input class="media-seek" type="range" min="0" max="${track.duration}" value="${Math.floor(mediaElapsed)}"
      aria-label="시연용 재생 위치" aria-valuetext="${mediaTimestamp(mediaElapsed)}">` :
      `<progress value="${mediaElapsed}" max="${track.duration}" aria-label="시연용 곡 진행 상태"></progress>`}
    <div><span>${mediaTimestamp(mediaElapsed)}</span><span>${mediaTimestamp(track.duration)}</span></div>
  </div>` : ""}`;
}

function mediaTimestamp(seconds) {
  const whole=Math.floor(seconds), hours=Math.floor(whole/3600), minutes=Math.floor(whole/60)%60;
  return `${hours ? `${hours}:${pad(minutes)}` : minutes}:${pad(whole%60)}`;
}

function updateMediaClock(now=Date.now()) {
  const track=mediaDemoTracks[mediaTrackIndex];
  if(mediaDemoState==="playing" && track.duration>0)
    mediaElapsed=Math.min(track.duration,mediaElapsed+Math.max(0,now-mediaUpdatedAt)/1000);
  mediaUpdatedAt=now;
  const timeline=canvas.querySelector(".media-timeline");
  const bar=timeline?.querySelector("input,progress");
  if(!bar || bar.matches("input:active"))return;
  bar.value=Math.floor(mediaElapsed);
  if(bar.matches("input"))bar.setAttribute("aria-valuetext",mediaTimestamp(mediaElapsed));
  timeline.querySelector("span").textContent=mediaTimestamp(mediaElapsed);
}

function setMediaDemoState(next) {
  updateMediaClock();
  mediaDemoState=next;
  const active=document.activeElement;
  const card=active.closest(".media-card");
  const action=card && active.dataset.action;
  if(canvas.querySelector(".media-card"))refreshWidgetGrid();
  if(action)canvas.querySelector(`.media-card [data-action="${action}"]`)?.focus({preventScroll:true});
}


function moveMediaTrack(step) {
  mediaUpdatedAt=Date.now();
  mediaTrackIndex=(mediaTrackIndex+step+mediaDemoTracks.length)%mediaDemoTracks.length;
  mediaElapsed=0;
  setMediaDemoState(mediaDemoState);
}

function widgetCard(widget) {
  if(widget.key==="agenda")return agendaCard();
  if(widget.key==="system")return pcStatusCard(widget);
  if(widget.key==="audio")return audioCard();
  if(widget.key==="home-assistant")return homeAssistantCard(widget);
  if(widget.key==="processes")return processCard();
  if(widget.key==="brightness")return brightnessCard();
  if(widget.key==="batteries")return batteryCard();
  if(widget.key==="wol")return wolCard();
  if(widget.key==="media")return `<section class="card media-card" aria-label="미디어">${mediaContent()}</section>`;
  if(widget.key==="note")return noteCard(widget);
  if(widget.key==="weather-summary")return `<section class="card weather-card">${weatherContent()}</section>`;
  return homeCards(widget)[widget.key];
}
function homeAssistantCard(widget) {
  const connected = state.prefs.haDemoConnected === true;
  const devices = (widget.haDevices || []).map(id=>haDemoDevices.find(device=>device.id===id)).filter(Boolean);
  const controls = iconButton("연결 설정","ha-connect","gear") + (devices.length ? iconButton("타일 배치","ha-tile-layout","move") : "") +
    (connected ? iconButton("기기 추가","ha-device-add","plus") : "");
  return `<section class="card ha-card">${cardHeading("Home Assistant","home",`<div class="ha-actions">${controls}</div>`)}
    ${!connected ? `<p class="muted">Home Assistant를 연결해 기기를 추가하세요.</p>${button("연결","ha-connect",null,"action-button")}` : ""}
    ${connected && haDemoOffline ? '<p class="inline-status error" role="status">Home Assistant에 연결할 수 없습니다.</p>' : ""}
    ${connected && !devices.length && !haDemoOffline ? '<p class="muted">위젯에 표시할 기기를 추가하세요.</p>' : ""}
    ${connected && devices.length ? homeAssistantDashboard(devices,widget.haTileSpans || {},widget.haRowStarts || [],widget.haClimateDisplay || {},widget.haSeparateChoices || []) : ""}</section>`;
}

function haMetric(iconKey,label,value) {
  return `<div class="ha-summary ha-metric-${iconKey}">${mark(iconKey)}<span>${label}</span><b>${value}</b></div>`;
}

function haClimateReadings(device) {
  const humidity = haDemoDevices.find(item=>item.group===device.group && item.id==="ac-humidity")?.value;
  return `<div class="ha-summary-grid">${haMetric("thermometer","현재 온도",haDemoOffline ? "—" : device.temperature)}${haMetric("droplet","현재 습도",haDemoOffline ? "—" : humidity || "—")}</div>`;
}

function homeAssistantDashboard(devices,spans,rowStarts,climateDisplay,separateChoices,editing = false) {
  const climate = devices.find(device=>device.kind==="climate");
  const sensors = devices.filter(device=>["room-temperature","room-humidity"].includes(device.id) && spans[device.id]!==2 && !rowStarts.includes(device.id));
  const lights = devices.filter(device=>device.kind==="light" || device.kind==="switch" && device.isLight);
  const summary = [
    ...sensors.map(device=>[device.id==="room-temperature" ? "thermometer" : "droplet",device.name.replace("거실 ",""),device.value]),
    ...(lights.length ? [["bulb","조명",`${lights.filter(device=>device.kind==="light" ? device.on : device.value).length}개 켜짐`]] : [])
  ];
  const overview = sensors.length || lights.length && climate ? `<div class="ha-overview ha-tile"><div class="ha-overview-title">한눈에 보기</div><div class="ha-summary-grid">${summary.map(([symbol,label,value])=>
    haMetric(symbol,label,haDemoOffline ? "—" : value)).join("")}</div></div>` : "";
  let shownOverview = false;
  const choices = new Map();
  for(const device of devices.filter(item=>item.kind==="select" && !separateChoices.includes(item.id) && item.group)) {
    const anchors = devices.filter(item=>item.group===device.group && ["climate","switch","light"].includes(item.kind));
    if(anchors.length===1) choices.set(anchors[0], [...(choices.get(anchors[0]) || []),device]);
  }
  const merged = new Set([...choices.values()].flat());
  const tiles = devices.map(device=>{
    if(merged.has(device)) return "";
    if(climate?.group===device.group && device.id==="ac-humidity" && spans[device.id]!==2 && !rowStarts.includes(device.id)) return "";
    if(!sensors.includes(device)) return homeAssistantTile(device,spans[device.id],rowStarts.includes(device.id),editing,climateDisplay[device.id],choices.get(device));
    if(shownOverview) return "";
    shownOverview = true;
    return overview;
  }).join("");
  return `<div class="ha-dashboard">${shownOverview ? "" : overview}${tiles}</div>`;
}

function homeAssistantTile(device,span,rowStart,editing,climateDisplay,choices = []) {
  const {id,name,source,kind,icon:symbol,value,on} = device;
  const placement = `data-ha-span="${span || (kind==="climate" ? 2 : 1)}" ${rowStart ? 'data-ha-row-start' : ''} ${editing ? `draggable="true" data-ha-layout="${id}"` : ''}`;
  if(kind==="climate-readings") return `<div class="ha-tile ha-climate-readings-tile" ${placement}><b>${name}</b>${haClimateReadings(haDemoDevices.find(item=>item.id===device.climateId))}</div>`;
  const attrs = `data-id="${id}" ${haDemoOffline ? "disabled" : ""}`;
  const select = item=>`<select data-ha-option="${item.id}" aria-label="${item.name}" ${haDemoOffline || editing ? "disabled" : ""}>${haDemoOffline ? '<option>—</option>' :
    item.options.map(([key,caption])=>`<option value="${key}" ${item.value===key ? "selected" : ""}>${caption}</option>`).join("")}</select>`;
  const extra = choices.length ? `<div class="ha-climate-settings">${choices.map(item=>`<label>${item.name.slice(item.group.length).trim()}${select(item)}</label>`).join("")}</div>` : "";
  if(kind==="select") return `<div class="ha-tile ha-select" ${placement}><b>${name}</b>${select(device)}</div>`;
  const current = haDemoOffline ? "연결 끊김" : kind==="reading" ? value : kind==="climate" ? (on ? "켜짐" : "꺼짐") :
    (kind==="light" ? on : value) ? "켜짐" : "꺼짐";
  let control = "";
  if(kind==="switch" || kind==="light") control = button(kind==="light" && on || kind==="switch" && value ? "끄기" : "켜기",
    "ha-toggle","bolt","quiet-button ha-toggle",`${attrs} aria-label="${name} 전원" aria-pressed="${kind==="light" ? on : value}"`);
  if(kind==="light") control += `<label class="ha-slider"><span>밝기 <output>${value}%</output></span><input type="range" min="1" max="100" value="${value}" aria-label="${name} 밝기" data-ha-brightness="${id}" ${haDemoOffline ? "disabled" : ""}></label>`;
  if(kind==="climate") {
    const settingAttrs = `${attrs} ${!on ? "disabled" : ""}`;
    return `<div class="ha-tile ha-climate" ${placement}><header class="ha-climate-head"><div><b>${name}</b><span class="ha-value">${current}</span></div>${iconButton("에어컨 전원","ha-toggle","power",`${attrs} aria-pressed="${on}"`)}</header>
      ${!climateDisplay || climateDisplay==="combined" ? haClimateReadings(device) : ""}
      <div class="ha-climate-settings">
        <label class="ha-climate-mode">모드<select data-ha-mode="${id}" ${settingAttrs}>${[["cool","냉방"],["heat","난방"],["dry","제습"],["fan_only","송풍"]].map(([key,label])=>`<option value="${key}" ${device.mode===key ? "selected" : ""}>${label}</option>`).join("")}</select></label>
        <div class="ha-stepper">${button("−","ha-temperature",null,"quiet-button",`${settingAttrs} data-choice="-1" aria-label="목표 온도 낮추기"`)}<div><small>설정 온도</small><b>${value} °C</b></div>${button("+","ha-temperature",null,"quiet-button",`${settingAttrs} data-choice="1" aria-label="목표 온도 높이기"`)}</div>
        <label>바람 세기<select data-ha-fan="${id}" ${settingAttrs}>${[["auto","자동"],["low","약"],["medium","중"],["high","강"]].map(([key,label])=>`<option value="${key}" ${device.fan===key ? "selected" : ""}>${label}</option>`).join("")}</select></label></div>${extra}</div>`;
  }
  if(choices.length) return `<div class="ha-tile" ${placement}><header class="ha-climate-head"><div><b>${device.group}</b><span class="ha-value">${current}</span></div>
    ${iconButton(`${device.group} 전원`,"ha-toggle","power",`${attrs} aria-pressed="${value}"`)}</header>${extra}</div>`;
  return `<div class="ha-tile ha-${kind}" ${placement}><div class="ha-tile-title">${mark(symbol)}<div><b>${name}</b><small>${source}</small></div></div>
    <strong class="ha-value">${current}</strong>${control}</div>`;
}

function showHaConnection(local="missing") {
  const setup = {
    running: ["Home Assistant를 찾았습니다. 토큰을 발급해 연결하세요.", ""],
    stopped: ["Home Assistant 가상 머신이 꺼져 있습니다.", button("가상 머신 켜기","ha-connect-local","power") + button("시작 응답 지연 시연","ha-start-uncertain")],
    multiple: ["Home Assistant 가상 머신이 여러 대 등록돼 있습니다. VirtualBox에서 사용할 가상 머신을 켜거나 서버 주소를 입력하세요.", button("다시 찾기","ha-connect","reset")],
    uncertain: ["가상 머신 시작 결과를 확인하지 못했습니다. VirtualBox에서 상태를 확인하거나 서버 주소를 입력하세요.", button("서버 다시 찾기","ha-connect-local","reset")],
    missing: ["실행 중인 Home Assistant를 찾지 못했습니다.", button("이 PC에 설치","ha-install-server","plus") + button("여러 가상 머신 시연","ha-connect-multiple")]
  }[local];
  modal("Home Assistant 연결","시연용 연결",`<form>
    ${!state.prefs.haDemoConnected ? `<div class="ha-setup-step ha-first-setup"><p role="status">${setup[0]}</p>${setup[1]}</div>` : ""}
    ${field("서버 주소",'<input name="address" type="url" value="http://127.0.0.1:8123/" required autofocus>')}
    <p class="ha-connection-hint">다른 기기의 Home Assistant에는 HTTPS 주소를 사용하세요.</p>
    ${field("장기 액세스 토큰",'<input name="token" type="password" value="demo-token" required autocomplete="off">')}
    <div class="ha-token-help">${button("토큰 발급 화면 열기","ha-token-help","external")}<p class="ha-connection-hint">Home Assistant에 로그인한 뒤 프로필 → 보안 → 장기 액세스 토큰에서 토큰을 만들고 붙여넣으세요.</p></div>
    ${choiceField("ha-connection-result","연결 결과 시연",[
      ["success","정상 연결","check"],["only-system","기본 항목만 있는 서버","info"],["unreachable","서버 응답 없음","info"],["denied","토큰 거부","info"],
      ["offline","연결 후 서버 끊김","info"]
    ],haDemoOffline ? "offline" : haDemoOnlySystem ? "only-system" : "success","result")}
    <p class="ha-connection-feedback" data-ha-feedback role="status" hidden></p>
    ${state.prefs.haDemoConnected ? button("DayBox 시작 시연","ha-demo-startup","power") : ""}
    <div class="dialog-actions">${button("취소","close-dialog")}<button class="action-button" type="submit">연결</button></div></form>`,form=>{
    const result = form.get("result");
    const message = dialog.querySelector("[data-ha-feedback]");
    const connect = dialog.querySelector("button[type=submit]");
    if(connect.disabled) return;
    const server = new URL(form.get("address"));
    if(server.protocol !== "https:" && !(server.protocol === "http:" &&
        (server.hostname === "localhost" || server.hostname === "[::1]" || /^127(?:\.\d+){3}$/.test(server.hostname)))) {
      message.hidden = false;
      message.classList.add("error");
      message.textContent = "다른 기기의 Home Assistant에는 HTTPS 주소를 사용하세요.";
      return;
    }
    connect.disabled = true;
    message.hidden = false;
    message.classList.remove("error");
    message.textContent = "연결 확인 중…";
    setTimeout(()=>{
      if(!dialog.open || !message.isConnected) return;
      connect.disabled = false;
      if(result==="unreachable" || result==="denied") {
        message.classList.add("error");
        message.textContent = result==="unreachable" ? "Home Assistant에 연결할 수 없습니다. 브라우저에서 서버 주소가 열리는지 확인하세요."
          : "Home Assistant에서 토큰을 거부했습니다.";
        return;
      }
      haDemoOffline = result==="offline";
      haDemoOnlySystem = result==="only-system";
      state.prefs.haDemoConnected = true;
      persist();
      dialog.close();
      render();
    },240);
  });
}

function showHaServerSetup() {
  modal("이 PC에 Home Assistant 설치","시연용 설치",`<div class="fields">
    <div class="ha-setup-step"><p>VirtualBox를 설치합니다.</p><a class="quiet-button" href="https://www.oracle.com/virtualization/technologies/vm/downloads/virtualbox-downloads.html" target="_blank" rel="noopener">VirtualBox 받기</a></div>
    <div class="ha-setup-step"><p>Home Assistant OS 이미지를 받아 가상 머신을 만든 뒤 시작합니다.</p><a class="quiet-button" href="https://www.home-assistant.io/installation/windows/" target="_blank" rel="noopener">Windows 설치 안내</a></div>
    <p class="ha-connection-hint">가상 머신이 켜지면 브라우저에서 Home Assistant를 열어 계정을 만드세요.</p>
    <div class="dialog-actions">${button("뒤로","ha-connect")}${button("설치 후 다시 찾기","ha-connect-installed","reset","action-button")}</div>
    </div>`,undefined,()=>showHaConnection());
}

let haDeviceDraft;
function showHaDevices(selectedDevices) {
  const widget = activeWidgetPage()?.widgets.find(item=>item.key==="home-assistant");
  if(!widget) return;
  const selected = selectedDevices ?? widget.haDevices ?? [];
  const available = haDemoDevices.filter(device=>{
    if(device.kind==="climate-readings") return false;
    if(device.id==="washer") return state.prefs.haDemoWasher===true;
    if(device.id==="minibig-push-mini") return state.prefs.haDemoMiniBigRegistered===true;
    return !haDemoOnlySystem || device.system || selected.includes(device.id);
  });
  const groups = new Map();
  for(const device of available) {
    const key = device.group || device.id;
    if(!groups.has(key)) groups.set(key,[]);
    groups.get(key).push(device);
  }
  const option = device=>`<label class="ha-choice" data-ha-search="${esc(`${device.name} ${device.source} ${device.id}`)}" ${device.system ? "data-ha-system" : ""}><input type="checkbox" name="device" value="${device.id}" ${selected.includes(device.id) ? "checked" : ""}><span><b>${device.name}</b><small>${device.source}</small></span></label>`;
  modal("기기 목록","Home Assistant",`<form>${field("기기 검색",'<input type="search" id="ha-device-search" placeholder="이름 또는 연동 검색" autofocus>')}
    <div class="ha-device-toolbar"><label class="check-row"><input type="checkbox" id="ha-device-show-system"> 시스템 항목 표시</label>${button("목록 갱신","ha-device-refresh","reset")}</div>
    <div class="ha-device-list">${[...groups.values()].map(([primary,...details])=>details.length===0 ? option(primary) :
      `<div data-ha-device-group><div class="ha-device-group-head">${option(primary)}${iconButton(`${primary.group} 세부 항목`,"ha-device-toggle","right",'aria-expanded="false"')}</div>
      <div class="ha-device-details" hidden>${details.map(option).join("")}</div></div>`).join("")}</div>
    <p data-ha-device-empty class="muted" role="status" hidden></p>
    <div class="dialog-actions">${button("기기 추가","ha-new-device","plus","quiet-button leading")}${button("취소","close-dialog","x")}<button class="action-button" type="submit">${icon("check")}적용</button></div></form>`,form=>{
    const selected = form.getAll("device");
    widget.haDevices = [...(widget.haDevices || []).filter(id=>selected.includes(id) ||
      selected.includes(haDemoDevices.find(device=>device.id===id)?.climateId)),...selected.filter(id=>!widget.haDevices?.includes(id))];
    if(widget.haClimateDisplay) widget.haClimateDisplay = Object.fromEntries(Object.entries(widget.haClimateDisplay).filter(([id])=>selected.includes(id)));
    if(widget.haSeparateChoices) widget.haSeparateChoices = widget.haSeparateChoices.filter(id=>selected.includes(id));
    persist();
    dialog.close();
    render();
  });
  filterHaDeviceRows();
}

function filterHaDeviceRows() {
  const query = dialog.querySelector("#ha-device-search").value.trim().toLowerCase();
  const showSystem = dialog.querySelector("#ha-device-show-system").checked;
  let hasDevices = false;
  let matches = false;
  for(const row of dialog.querySelectorAll("[data-ha-search]")) {
    const eligible = showSystem || !row.hasAttribute("data-ha-system");
    row.hidden = !eligible || !row.dataset.haSearch.toLowerCase().includes(query);
    hasDevices ||= eligible;
    matches ||= !row.hidden;
  }
  for(const group of dialog.querySelectorAll("[data-ha-device-group]")) {
    const primary = group.querySelector(".ha-device-group-head [data-ha-search]");
    const details = group.querySelector(".ha-device-details");
    const hasMatches = !!details.querySelector("[data-ha-search]:not([hidden])");
    const detailsOnly = primary.hidden && hasMatches;
    group.hidden = primary.hidden && !hasMatches;
    primary.hidden = group.hidden;
    const expanded = hasMatches && (group.dataset.open === "true" || (detailsOnly && group.dataset.closedFor !== query));
    details.hidden = !expanded;
    group.querySelector("button").setAttribute("aria-expanded",String(expanded));
  }
  const empty = dialog.querySelector("[data-ha-device-empty]");
  empty.hidden = matches;
  empty.textContent = hasDevices ? "일치하는 기기가 없습니다." : "기기가 없습니다.";
}

let haLayoutDraft;
function showHaLayout() {
  const widget = activeWidgetPage()?.widgets.find(item=>item.key==="home-assistant");
  if(!widget?.haDevices?.length) return;
  haLayoutDraft = {ids:[...widget.haDevices],spans:{...widget.haTileSpans},rowStarts:[...widget.haRowStarts || []],climateDisplay:{...widget.haClimateDisplay},separateChoices:[...widget.haSeparateChoices || []]};
  renderHaLayout(widget);
}

function renderHaLayout(widget = haLayoutDraft.widget) {
  haLayoutDraft.widget = widget;
  const {ids,spans,rowStarts,climateDisplay,separateChoices} = haLayoutDraft;
  modal("타일 배치","Home Assistant",`<form><div class="ha-device-list">${ids.map((id,index)=>{
    const device = haDemoDevices.find(item=>item.id===id);
    return `<div class="ha-choice ha-layout-row" draggable="true" data-ha-layout="${id}"><span><b>${device.name}</b>${device.source ? `<small>${device.source}</small>` : ""}</span>
      ${device.kind==="climate" ? `<label class="ha-layout-readings">온습도 배치<select data-ha-climate-display="${id}" aria-label="${device.name} 온습도 배치">${[["combined","함께 표시"],["separate","별도 타일"],["hidden","숨김"]].map(([value,label])=>`<option value="${value}" ${(climateDisplay[id] || "combined")===value ? "selected" : ""}>${label}</option>`).join("")}</select></label>` : ""}
      ${device.kind==="select" ? `<label class="ha-new-row"><input type="checkbox" data-ha-separate-choice="${id}" ${separateChoices.includes(id) ? "checked" : ""}>별도 타일</label>` : ""}
      <select data-ha-span-input="${id}" aria-label="${device.name} 너비"><option value="1" ${(spans[id] || (device.kind==="climate"?2:1))===1 ? "selected" : ""}>기본 폭</option><option value="2" ${(spans[id] || (device.kind==="climate"?2:1))===2 ? "selected" : ""}>넓게</option></select>
      <label class="ha-new-row"><input type="checkbox" data-ha-row-input="${id}" ${rowStarts.includes(id) ? "checked" : ""}>새 줄</label>
      ${button("↑","ha-layout-move",null,"quiet-button",`data-id="${id}" data-choice="-1" aria-label="${device.name} 앞으로" ${index===0 ? "disabled" : ""}`)}
      ${button("↓","ha-layout-move",null,"quiet-button",`data-id="${id}" data-choice="1" aria-label="${device.name} 뒤로" ${index===ids.length-1 ? "disabled" : ""}`)}</div>`;
  }).join("")}</div><div class="ha-layout-preview">${homeAssistantDashboard(ids.map(id=>haDemoDevices.find(device=>device.id===id)),spans,rowStarts,climateDisplay,separateChoices,true)}</div>
    <div class="dialog-actions">${button("취소","close-dialog")}<button class="action-button" type="submit">적용</button></div></form>`,()=>{
    widget.haDevices = ids;
    widget.haTileSpans = spans;
    widget.haRowStarts = rowStarts;
    widget.haClimateDisplay = climateDisplay;
    widget.haSeparateChoices = separateChoices;
    persist();
    dialog.close();
    render();
  });
  dialog.querySelectorAll(".ha-layout-preview button,.ha-layout-preview select,.ha-layout-preview input").forEach(control=>{control.disabled=true;});
  dialog.querySelectorAll("[data-ha-layout]").forEach(row=>{
    row.addEventListener("dragstart",event=>{event.dataTransfer.setData("text/plain",row.dataset.haLayout);event.dataTransfer.effectAllowed="move";});
    row.addEventListener("dragover",event=>{event.preventDefault();event.dataTransfer.dropEffect="move";});
    row.addEventListener("drop",event=>{
      event.preventDefault();
      const from=ids.indexOf(event.dataTransfer.getData("text/plain")), to=ids.indexOf(row.dataset.haLayout);
      if(from<0 || from===to)return;
      ids.splice(to,0,ids.splice(from,1)[0]);
      renderHaLayout();
    });
  });
}

function showHaRegistrationOptions() {
  modal("기기 추가","",`<div class="fields">${button("SAMSUNG 연결하기","ha-local-setup",null)}${button("미니빅 연결하기","ha-minibig-setup",null)}${button("기기 연동하기","ha-link-device","external")}</div>`,
    undefined,()=>showHaDevices(haDeviceDraft));
}

function showHaLinkPage() {
  modal("기기","Home Assistant 브라우저 화면 시연",`<div class="dialog-actions">${button("DayBox로 돌아가기","ha-device-return")}
    ${button("기기 추가","ha-link-add","plus","action-button")}</div>`,undefined,()=>showHaDevices(haDeviceDraft));
}

function showHaLocalThings(message = "") {
  modal("SAMSUNG 연결하기","",`<div class="fields">
    <div class="ha-setup-step"><p>처음 연결할 때는 Home Assistant에 삼성 가전 연동을 설치하세요.</p>
      ${button("설치 페이지 열기","ha-local-install","download","quiet-button")}</div>
    <div class="ha-setup-step"><p>설치가 끝나면 삼성 가전의 내부 IP를 입력하세요.</p>
      ${button("가전 등록 열기","ha-local-register","plus","quiet-button")}</div></div>
    ${message ? feedback({text:message}) : ""}
    <div class="dialog-actions">${button("취소","close-dialog","x")}${button("기기 목록 갱신","ha-device-return","reset","action-button")}</div>`,
    undefined,showHaRegistrationOptions);
}

function showHaLocalThingsInstall() {
  modal("삼성 가전 연동 설치","Home Assistant 화면 시연",`<p class="muted">연결된 Home Assistant의 설치 페이지를 엽니다.</p>
    <div class="dialog-actions">${button("돌아가기","ha-local-setup")}${button("설치 완료 시연","ha-local-installed","check","action-button")}</div>`);
}

function showHaLocalThingsRegistration() {
  if(!state.prefs.haDemoLocalThingsInstalled) { showHaLocalThings("먼저 삼성 가전 연동을 설치하세요."); return; }
  modal("삼성 가전 등록","Home Assistant 화면 시연",`<form>${field("가전 IP 주소",'<input name="device-ip" value="192.168.0.35" required>')}
    <div class="dialog-actions">${button("돌아가기","ha-local-setup")}<button type="submit" class="action-button">등록 완료 시연</button></div></form>`,()=>{
    state.prefs.haDemoWasher = true;
    persist();
    showHaLocalThings("가전이 등록됐습니다. 기기 목록을 갱신하세요.");
  });
}

function showHaMiniBig(message = "") {
  const bridge = state.prefs.haDemoBluetoothBridge === true;
  modal("미니빅 연결하기","",`<div class="fields">
    <div class="ha-setup-step"><p>Marketplace에서 MiniBig을 설치하세요. 재시작 안내가 나오면 Home Assistant를 재시작하세요.</p>
      ${button("설치 페이지 열기","ha-minibig-install","download","quiet-button")}</div>
    <div class="ha-setup-step"><p>이 PC의 Bluetooth를 쓰려면 브리지를 설치하세요. Home Assistant에 이미 Bluetooth가 연결돼 있으면 다음 단계로 넘어가세요.</p>
      ${bridge ? `<p>브리지가 실행 중입니다. Home Assistant의 ESPHome에서 등록하고 암호화 키를 붙여넣으세요.</p>
        ${button("ESPHome 연결 열기","ha-minibig-esphome","external","quiet-button")}
        ${button("암호화 키 복사","ha-minibig-bridge-key",null,"quiet-button")}` :
        button("Bluetooth 브리지 설치 및 실행","ha-minibig-bridge-install","download","quiet-button")}</div>
    <div class="ha-setup-step"><p>Bluetooth 연결 후 발견된 푸시미니를 선택하세요.</p>
      ${button("기기 등록 열기","ha-minibig-register","plus","quiet-button")}</div></div>
    ${message ? feedback({text:message}) : ""}
    <div class="dialog-actions">${button("취소","close-dialog","x")}${button("기기 목록 갱신","ha-device-return","reset","action-button")}</div>`,
    undefined,showHaRegistrationOptions);
}

function showHaMiniBigInstall() {
  modal("MiniBig 설치","Home Assistant 화면 시연",`<div class="dialog-actions">${button("돌아가기","ha-minibig-setup")}
    ${button("설치 완료 시연","ha-minibig-installed","check","action-button")}</div>`,undefined,showHaMiniBig);
}

function showHaMiniBigRegistration() {
  if(!state.prefs.haDemoMiniBigInstalled) { showHaMiniBig("먼저 MiniBig을 설치하세요."); return; }
  modal("MiniBig 기기 등록","Home Assistant 화면 시연",`<div class="fields">${button("거실 푸시미니 등록","ha-minibig-registered","plus","action-button")}</div>`,
    undefined,showHaMiniBig);
}

function weatherContent() {
  const {status,live,today,stale,forecast:{current,hourly,daily}} = weatherSource.view;
  const last = stale || status === "forecast-error";
  const stamp = `${Number(current.time.slice(5,7))}/${Number(current.time.slice(8,10))} ${current.time.slice(11)}`;
  const messages = {
    sample:"예시 데이터 · 위치 사용 가능", loading:"날씨 불러오는 중",
    denied:"위치 권한이 꺼져 있음 · 예시", "location-error":"위치 확인 실패 · 예시",
    "forecast-error":live ? "날씨를 조회하지 못했습니다." : "날씨 조회 실패 · 예시"
  };
  const temperature = value => value === null ? "–" : `${Math.round(value)}°`;
  const currentDay = daily.find(entry=>entry.time===today);
  const chance = value => value === null ? "–" : `${value}%`;
  const conditionIcon = ({icon:key,label}) => `<span class="weather-condition" role="img" aria-label="${label}" title="${label}">${icon(key)}</span>`;
  const refresh = live || weatherLocationAllowed;
  const action = iconButton(refresh ? "현재 위치 날씨 새로고침" : "현재 위치 사용","weather-refresh",refresh ? "reset" : "locate",
    status === "loading" ? 'aria-disabled="true"' : "");
  const dayLabel = time => time === today ? "오늘" : `${Number(time.slice(5,7))}/${Number(time.slice(8,10))}`;
  const reference = `<span class="weather-reference" data-weather-date="${today}" data-weather-stale="${stale}">${live ?
    `${stamp} ${last ? "이전 예보" : "기준"}` : ""}</span>`;
  return `${cardHeading("날씨","sun",`<div class="weather-heading-actions">${reference}${action}</div>`)}
    <div class="weather-body">
    <div class="weather-now">
      ${conditionIcon(current.condition)}<strong>${temperature(current.temperature)}</strong>
      <div class="weather-now-label"><b>${current.condition.label}</b>
        ${currentDay && (currentDay.high!==null || currentDay.low!==null) ? `<span>최고 ${temperature(currentDay.high)} · 최저 ${temperature(currentDay.low)}</span>` : ""}
        <div class="weather-now-meta">
          <span>${live ? (last ? "마지막 조회 위치" : "현재 위치") : "예시 지역"}</span>
          ${hourly.length ? `<span class="weather-hours-label">${last && live ? "마지막 시간별 예보" :
            `<span class="weather-six-hour-label">앞으로 ${hourly.length}시간</span><span class="weather-three-hour-label">앞으로 ${Math.min(3,hourly.length)}시간</span>`}</span>` : ""}
          ${live ? '<a href="https://open-meteo.com/en/licence" aria-label="예보 출처 · Open-Meteo (CC BY 4.0)" target="_blank" rel="noopener noreferrer">Open-Meteo</a>' : ""}
        </div>
      </div>
    </div>
    <section class="weather-hourly" aria-label="시간별 예보">
      ${hourly.length ? `<ul>${hourly.map(entry=>`<li><time>${entry.time.slice(11)}</time>
        ${conditionIcon(entry.condition)}<b>${temperature(entry.temperature)}</b><small aria-label="강수확률 ${chance(entry.chance)}">${chance(entry.chance)}</small></li>`).join("")}</ul>` : '<p class="muted">시간별 예보를 받을 수 없습니다.</p>'}
    </section>
    <section class="weather-week" aria-label="일별 예보">
      <h4>7일 예보 <span>최저 / 최고 · 최대 강수확률</span></h4>
      ${daily.length ? `<ul>${daily.map(entry=>`<li><time datetime="${entry.time}">${dayLabel(entry.time)}</time>
        ${conditionIcon(entry.condition)}<span class="weather-range"><span>${temperature(entry.low)}</span><b>${temperature(entry.high)}</b></span>
        <small aria-label="최대 강수확률 ${chance(entry.chance)}">${chance(entry.chance)}</small></li>`).join("")}</ul>` : '<p class="muted">일별 예보를 받을 수 없습니다.</p>'}
    </section>
    ${messages[status] ? `<footer class="weather-footer" role="status">${messages[status]}</footer>` : ""}
    </div>`;
}
function updateWeatherCard(card) {
  if (!card) return;
  const focused = document.activeElement;
  const focusTarget = card.contains(focused) && (focused.matches("a") ? "a" : "[data-action=weather-refresh]");
  if(card.closest('[data-height-mode="auto"]'))refreshWidgetGrid();
  else card.innerHTML = weatherContent();
  if (focusTarget) canvas.querySelector(`.weather-card ${focusTarget}`)?.focus({preventScroll:true});
}
async function restoreWeather() {
  const visibleCard = () => !document.hidden && !hiddenPanel && !editing && !widgetDraft && scene !== "settings" && canvas.querySelector(".weather-card");
  const card = visibleCard();
  if (!card) return;
  const {today,stale} = weatherSource.view;
  const reference = card.querySelector(".weather-reference");
  if (reference.dataset.weatherDate !== today || reference.dataset.weatherStale !== String(stale)) updateWeatherCard(card);
  if (!weatherLocationAllowed || !weatherSource.shouldRefresh() || !navigator.permissions || !navigator.geolocation) return;
  const permission = await navigator.permissions.query({name:"geolocation"}).catch(()=>null);
  if (permission?.state === "granted" && visibleCard() && weatherSource.shouldRefresh()) void weatherSource.refresh();
}
function widgetEditHint() {
  return `${widgetBand()==="wide"?"넓은":"좁은"} 배치 · 카드를 끌어 이동하고 가장자리를 끌어 크기를 조절하세요.`;
}
function renderWidgetPage(title,widgets) {
  const actions=editing || widgetDraft ? "" : `<div class="widget-page-actions">
    ${button("위젯 편집","widget-layout","edit")}${button("위젯 추가","widget-gallery","plus","action-button")}
  </div>`;
  const toolbar=editing || !widgetDraft ? "" : `<div class="widget-toolbar">
    <span class="widget-edit-hint">${widgetEditHint()}</span>
      ${button("위젯 추가","widget-gallery","plus")}${button("추천 배치","widget-tidy","grid","quiet-button",
        widgetDraft.widgets.length ? 'title="카드 크기를 내용에 맞추고 위쪽부터 정리합니다"' : "disabled")}${button("취소","widget-cancel","x")}${button("적용","widget-apply","check","action-button")}</div>`;
  return `<div class="panel-page">
    <div class="widget-page-heading"><h2 title="${esc(title)}">${esc(title)}</h2>${actions}</div>
    ${toolbar}
    ${widgets.length ? renderWidgetGrid(widgets) : '<p class="empty-user-content">이 탭에 위젯이 없습니다.</p>'}
  </div>`;
}
function render() {
  finishNoteEdit();
  noteGridRefreshPending=false;
  cancelWidgetGesture();
  clearDeckDrag();
  closeDeckMenu();
  closeProcessMenu();
  closeChoices();
  document.documentElement.dataset.theme = resolvedTheme(state.prefs);
  const palette = getComputedStyle(document.documentElement);
  for (const [label,token] of [["panel-color","--ink"],["accent-color","--lav"],["mint-color","--mint-bg"]]) {
    $(label).textContent = palette.getPropertyValue(token).trim().toUpperCase();
  }
  panel.hidden = hiddenPanel || appExited;
  $("tray-trigger").hidden=appExited;
  panel.classList.toggle("is-editing",editing);
  renderNav();
  renderHead();
  const page = scene === "layout" ? layoutView : scene;
  const view = {home:renderHome,calendar:renderCalendar,deck:renderDeck,settings:renderSettings,data:renderData};
  const custom = currentPage(page);
  canvas.innerHTML = custom ? renderWidgetPage(custom.name,widgetDraft?.widgets || custom.widgets) : standaloneWidgets.has(page)
    ? `<div class="panel-page">${renderWidgetGrid([{key:page}])}</div>` : (view[page] || renderHome)();
  const isTab = !editing && (custom || ["home","calendar","deck"].includes(page));
  canvas.setAttribute("role",isTab ? "tabpanel" : "region");
  if (isTab) canvas.setAttribute("aria-labelledby",`tab-${page}`);
  else canvas.removeAttribute("aria-labelledby");
  updateAppearance();
  updateGeometry();
  void restoreWeather();
}
function updateAppearance() {
  const p = scene === "settings" && settingsTab === "calendar" && prefsDraft ? prefsDraft : state.prefs;
  const background = `rgb(${hexChannels(displayColor(p,"bg"))} / ${p.opacity/100})`;
  panel.style.setProperty("--panel-bg",background);
  const sample = $("calendar-settings-preview");
  if(sample)sample.innerHTML=calendarSettingsPreview(p);
  if ($("opacity-output")) $("opacity-output").textContent = `${p.opacity}%`;
  if ($("layout-opacity-output")) $("layout-opacity-output").textContent = `${p.opacity}%`;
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
function resizePanelToStage() {
  if (!rect) return;
  rect = presetMode === "custom" ? fitBox(editing ? rect : state.layout ?? rect) : preset(presetMode);
  updateGeometry();
}
function preset(mode) {
  const area = available();
  const w = Math.min(mode === "narrow" ? 448 : 760,area.width - (area.width > 820 ? 74 : area.width > 530 ? 65 : 0));
  const h = Math.min(mode === "narrow" ? 525 : 560,area.height);
  return fitBox({w,h,x:stage.clientWidth-w-(area.width>820 ? 31 : 16),y:Math.max(8,(area.height-h)/2+8)});
}
const deckColumnCount=width=>Math.max(1,Math.floor((width-44)/136));
function updateGeometry() {
  if (!rect) return;
  Object.assign(panel.style,{left:`${rect.x}px`,top:`${rect.y}px`,width:`${rect.w}px`,height:`${rect.h}px`});
  if (dialog.open && dialog.classList.contains("day-list-dialog")) positionDayList();
  panel.style.setProperty("--panel-height",`${rect.h}px`);
  panel.style.setProperty("--widget-row",`${widgetRow}px`);
  const band=widgetBand(), mode=band==="wide"?"넓은 위젯 배치":"좁은 위젯 배치";
  $("panel-dimensions").textContent = `${Math.round(rect.w)} × ${Math.round(rect.h)} · ${mode}`;
  document.querySelectorAll("[data-action=preset]").forEach(el=>el.setAttribute("aria-pressed",String(el.dataset.mode===presetMode)));
  const grid = $("deck-grid");
  if(grid){
    const capacity=deckColumnCount(canvas.clientWidth);
    const preferred=deckDraft?.cols ?? state.prefs.cols;
    const cols=preferred ? Math.min(preferred,capacity) : capacity;
    grid.style.setProperty("--cols",String(cols));
    if(deckDraft)grid.style.setProperty("--deck-add-span",String(cols-deckDraft.items.length%cols));
  }
  const surface=canvas.querySelector(".widget-surface");
  if(surface && (surface.dataset.band!==band || Number(surface.dataset.availableWidth)!==widgetAreaWidth())){
    refreshWidgetGrid(surface);
  }
  const hint=canvas.querySelector(".widget-edit-hint");
  if(hint && hint.textContent!==widgetEditHint())hint.textContent=widgetEditHint();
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
  const layoutScroll = target === "layout" || (last === "layout" && target === layoutView) ? canvas.scrollTop : null;
  if (target !== last) {
    if(dialog.open && dialog.classList.contains("day-list-dialog"))dialog.close();
    if(target!=="layout" && !(last==="layout" && target===layoutView))widgetDraft=null;
    deckDraft=null;
  }
  if (editing && target !== "layout") finishLayout(false,false);
  if (target === "layout") {
    layoutView = ["home","calendar","deck"].includes(last) || standaloneWidgets.has(last) || currentPage(last) ? last : layoutView;
    if (!editing) {editing=true;beforeEdit={rect:{...rect},mode:presetMode,opacity:state.prefs.opacity};}
  }
  if (target === "settings" && last !== "settings") prefsDraft = clone(state.prefs);
  if (target !== "settings") prefsDraft = null;
  scene = target;
  if (coreTabs.some(([tab])=>tab===target)) lastBuiltinTab = target;
  if(scene==="settings" && settingsTab==="deck" && !deckDraft)deckDraft={items:clone(state.deck),cols:state.prefs.cols};
  hiddenPanel = false;
  appExited = false;
  menu = "";
  if (updateHash) history.replaceState(null,"",`#${target}`);
  render();
  if (target !== last) canvas.scrollTop = layoutScroll ?? 0;
}
function finishLayout(apply, withNavigation = true) {
  if (!editing) return;
  if (apply) {
    state.layout = {...rect};
    presetMode = "custom";
    persist();
    notice("패널 배치를 적용했습니다.");
  } else {
    presetMode = beforeEdit.mode;
    rect = fitBox(presetMode === "custom" ? state.layout ?? beforeEdit.rect : beforeEdit.rect);
    state.prefs.opacity = beforeEdit.opacity;
    if (withNavigation) notice("배치 변경을 취소했습니다.");
  }
  editing = false;
  beforeEdit = null;
  dragging = null;
  if (withNavigation) navigate(layoutView);
}


function openDay(date,matchId=null) {
  selectedDay = date;
  canvas.querySelectorAll("[data-day]").forEach(cell=>{
    cell.classList.toggle("selected",cell.dataset.day === date);
  });
  const list = eventsFor(date);
  modal(dateLabel(date),`일정 ${list.length}건`,`
    <div class="day-agenda">${list.map(event=>`<button type="button" class="day-agenda-row${matchId===event.id?" search-match":""}" data-action="event-edit" data-id="${esc(event.id)}" data-agenda-date="${date}" style="--event:${color(event.color)}"><span class="day-agenda-time">${esc(event.time || "종일")}</span><span class="day-agenda-copy"><b>${calendarEventLabel(event)}</b>${event.notes ? `<small>${esc(event.notes)}</small>` : ""}${event.repeatMonthly ? "<small>매달 반복</small>" : ""}</span>${mark("right")}</button>`).join("") || '<div class="card muted">등록된 일정이 없습니다.</div>'}</div>
    <div class="dialog-actions">${button("일정 추가","event-new","plus","action-button",`data-date="${date}"`)}</div>`,undefined,undefined,"닫기",true);
  const agenda=dialog.querySelector(".day-agenda");
  const popup=document.createElement("div");
  popup.className="deck-context";
  popup.popover="auto";
  agenda.append(popup);
  agenda.oncontextmenu=e=>{
    const row=e.target.closest(".day-agenda-row");
    if(!row)return;
    e.preventDefault();
    widgetActionMenu(button("삭제","event-remove","trash","process-menu-item process-menu-danger",
      `data-id="${esc(row.dataset.id)}" data-agenda-date="${date}" data-from-list="true"`),e.clientX,e.clientY,popup);
  };
  positionDayList();
  priorFocus=canvas.querySelector(".cal-cell.selected") ?? priorFocus;
  (dialog.querySelector(".search-match") || dialog.querySelector(".day-agenda-row, [data-action=event-new]")).focus();
}

function positionDayList() {
  const {left,top,width,height} = panel.getBoundingClientRect();
  const list = dialog.getBoundingClientRect();
  const viewport = document.documentElement;
  const x = clamp(left + (width - list.width) / 2, 12, viewport.clientWidth - list.width - 12);
  const y = clamp(top + (height - list.height) / 2, 12, viewport.clientHeight - list.height - 12);
  dialog.style.setProperty("--day-list-left",`${x}px`);
  dialog.style.setProperty("--day-list-top",`${y}px`);
}

function searchCalendar() {
  modal("일정 검색","",`<form><div class="calendar-search-fields">
    ${field("검색어",'<input name="keyword" type="search" required maxlength="480" autofocus>')}
    <button type="submit" class="action-button">검색</button></div></form>
    <p class="muted" data-search-count role="status"></p><div class="calendar-search-results"></div>`,data=>{
    const keyword=String(data.get("keyword")).trim();
    const matches=keyword ? state.events.map(event=>{
      const text=[event.title,event.notes].filter(Boolean).join(" ");
      const upcoming=event.repeatMonthly ? monthlyDates(event,demoDate,keyDate(plusDays(at(demoDate),92)))[0] : null;
      return {event:upcoming?{...event,date:upcoming}:event,text,index:text.toLowerCase().indexOf(keyword.toLowerCase())};
    }).filter(match=>match.index!==-1).sort((a,b)=>b.event.date.localeCompare(a.event.date) ||
      (a.event.time??"").localeCompare(b.event.time??"")) : [];
    dialog.querySelector("[data-search-count]").textContent=!keyword ? "검색어를 입력하세요." : matches.length ?
      `일정 ${matches.length}건` : "일치하는 일정이 없습니다.";
    dialog.querySelector(".calendar-search-results").innerHTML=matches.map(({event,text,index})=>{
      const end=index+keyword.length;
      const snippet=`${index>30?"…":""}${esc(text.slice(Math.max(0,index-30),index))}<mark>${esc(text.slice(index,end))}</mark>${esc(text.slice(end,end+60))}${end+60<text.length?"…":""}`;
      return `<button type="button" class="quiet-button calendar-search-result" data-action="calendar-search-select" data-id="${esc(event.id)}" data-date="${event.date}">
        <small>${esc(event.date)} · ${esc(event.time || "종일")}</small><span>${snippet}</span></button>`;
    }).join("");
  });
}

function selectCalendarSearchResult(id,date) {
  const event=findEvent(id);
  if(!event)return;
  date ??=event.date;
  calendarSearchMatch=id;
  calendarCursor=selectedDay=date;
  dialog.close();
  render();
  const cell=canvas.querySelector(".cal-cell.selected");
  cell?.scrollIntoView({block:"nearest"});
  const result=cell?.querySelector(".cal-event.search-match");
  if(result?.getClientRects().length)cell.focus({preventScroll:true});
  else openDay(date,id);
}
function confirmDelete(title,name,remove,back) {
  modal(title,esc(name),`<form><div class="dialog-actions">${button("취소","close-dialog")}<button type="submit" class="danger-button">삭제</button></div></form>`,remove,back);
}
function saved(message) {
  persist();dialog.close();render();notice(message);
}
function monthlyCount(event) {
  const first=at(event.date), last=at(event.repeatUntil);
  const months=(last.getFullYear()-first.getFullYear())*12+last.getMonth()-first.getMonth();
  const lastDay=new Date(last.getFullYear(),last.getMonth()+1,0).getDate();
  return months+(last.getDate()>=Math.min(first.getDate(),lastDay)?1:0);
}
function shiftedCalendarEvent(source, occurrence, from, to, copy) {
  const days=(Date.parse(to)-Date.parse(from))/86400000;
  const shift=date=>keyDate(plusDays(at(date),days));
  const base=copy ? occurrence : source;
  const next={...base,date:shift(base.date),endDate:shift(base.endDate||base.date),
    repeatUntil:!copy && source.repeatUntil ? shift(source.repeatUntil) : null};
  if(copy) Object.assign(next,{id:id(),repeatMonthly:false});
  if(next.repeatUntil && monthlyCount(next)!==monthlyCount(source)){
    const first=at(next.date), month=first.getMonth()+monthlyCount(source)-1;
    const lastDay=new Date(first.getFullYear(),month+1,0).getDate();
    next.repeatUntil=keyDate(new Date(first.getFullYear(),month,Math.min(first.getDate(),lastDay)));
  }
  if(next.repeatMonthly && !monthlyDates(next,shift(occurrence.date),shift(occurrence.date)).length)return null;
  return next;
}

function saveEvent(message, agendaDate, eventId) {
  const calendarScroll = canvas.querySelector(".calendar-main")?.scrollTop;
  persist();
  render();
  const calendar = canvas.querySelector(".calendar-main");
  if (calendar) calendar.scrollTop = calendarScroll ?? 0;
  if (!priorFocus?.isConnected) priorFocus=calendar?.querySelector(".cal-cell.selected");
  if(agendaDate)openDay(agendaDate,eventId);
  notice(message);
}
function eventDateTimeField(label,name,type,value="") {
  const format=type==="date"?"YYYY-MM-DD":"HH:mm";
  return `<div class="field"><label for="event-${name}">${label}</label>
    <div class="event-date-time">
      <input id="event-${name}" name="${name}" type="text" value="${esc(value)}" placeholder="${format}" aria-label="${label} (${format})" autocomplete="off">
      <button type="button" class="icon-button" aria-label="${label} 선택">${icon(type==="date"?"calendar":"clock")}</button>
      <input type="${type}" class="event-native-picker" aria-hidden="true" tabindex="-1">
    </div></div>`;
}
const validEventDate = value => /^\d{4}-\d{2}-\d{2}$/.test(value) &&
  Number.isFinite(Date.parse(value+"T00:00:00Z")) && new Date(value+"T00:00:00Z").toISOString().slice(0,10)===value;
const validEventTime = value => /^(?:[01]\d|2[0-3]):[0-5]\d$/.test(value);

function editEvent(agendaDate,event) {
  const date=event?.date ?? agendaDate;
  const occurrence=event?.repeatMonthly ? eventsFor(agendaDate).find(item=>item.id===event.id) : null;
  const reminderChoice=(allDay,value)=>choiceField("event-reminder","알림",
    alertOptions[allDay?"allDay":"timed"].map(([key,label])=>[key,label,"clock"]),value,"reminder");
  const finish=at(date);
  const [hour,minute]=(event?.time || "09:00").split(":").map(Number);
  finish.setHours(hour+1,minute);
  const defaultEndTime=`${pad(finish.getHours())}:${pad(finish.getMinutes())}`;
  modal(event ? "일정 수정" : "일정 추가",dateLabel(date),`<form>
    ${field("일정 내용",`<textarea name="title" maxlength="480" required autofocus>${esc([event?.title,event?.notes].filter(Boolean).join("\n"))}</textarea>`)}
    ${check("종일","allDay",!event?.time)}
    <div class="form-grid">
      ${eventDateTimeField("시작 날짜","startDate","date",date)}
      ${eventDateTimeField("마지막 날짜","endDate","date",event?.endDate || keyDate(finish))}
    </div>
    <div class="form-grid" data-event-times ${event?.time?"":"hidden"}>
      ${eventDateTimeField("시작 시각","time","time",event?.time || "09:00")}
      ${eventDateTimeField("종료 시각","endTime","time",event?.endTime || defaultEndTime)}
    </div>
    ${check("매달 같은 날짜에 반복","repeatMonthly",event?.repeatMonthly)}
    <div class="event-repeat-options" ${event?.repeatMonthly?"":"hidden"}>
      ${eventDateTimeField("반복 종료일 (선택)","repeatUntil","date",event?.repeatUntil)}
      <p class="dialog-note event-repeat-hint"></p>
    </div>
    <div class="event-display-settings">
      ${check("D-Day 표시","showDDay",event?.showDDay===true)}
      <div class="event-reminder-choice">${reminderChoice(!event?.time,String(event?.reminder??0))}</div>
      <p class="dialog-note event-alert-time" role="status" hidden></p>
      <div class="event-alert-demo" popover="auto" role="group" aria-label="Windows 일정 알림 시연">
        <header><img src="assets/daybox-mark.svg" width="18" height="18" alt=""><span>DayBox · 일정 알림</span>
          <button type="button" class="icon-button event-alert-dismiss" aria-label="알림 닫기">${icon("x")}</button>
        </header>
        ${event ? '<button type="button" class="event-alert-body event-alert-open" aria-label="일정 열기">' : '<div class="event-alert-body" role="status">'}
          <strong></strong><span class="event-alert-start"></span>
        ${event ? '</button>' : '</div>'}
      </div>
      <button type="button" class="quiet-button event-alert-preview" hidden>알림 미리 보기</button>
    </div>
    <div id="event-error" class="event-error" role="status"></div>
    <div class="dialog-actions">${event ? button("삭제","event-remove","trash","danger-button leading",`data-id="${esc(event.id)}" data-agenda-date="${agendaDate}"`) : ""}${button("취소","close-dialog","x")}<button type="submit" class="action-button">${icon("check")} 저장</button></div>
  </form>`,data=>{
    const title=data.get("title").trim();
    if (!title) { $("event-error").textContent="일정 내용을 입력하세요."; return; }
    const startDate=data.get("startDate"), endDate=data.get("endDate"), allDay=data.has("allDay");
    const time=allDay?"":data.get("time"), endTime=allDay?"":data.get("endTime");
    if (!validEventDate(startDate) || !validEventDate(endDate)) {
      $("event-error").textContent="날짜는 YYYY-MM-DD 형식으로 입력하세요.";
      return;
    }
    if (!allDay && (!validEventTime(time) || !validEventTime(endTime))) {
      $("event-error").textContent="시각은 HH:mm 형식으로 입력하세요.";
      return;
    }
    if (endDate<startDate || (!allDay && (!time||!endTime||`${endDate}T${endTime}`<=`${startDate}T${time}`))) {
      $("event-error").textContent="종료는 시작보다 늦어야 합니다.";
      return;
    }
    const repeatMonthly=data.has("repeatMonthly"), repeatUntil=repeatMonthly?data.get("repeatUntil")||null:null;
    if(repeatUntil && !validEventDate(repeatUntil)){$("event-error").textContent="반복 종료일을 YYYY-MM-DD 형식으로 입력하세요.";return;}
    if(repeatUntil && repeatUntil<startDate){$("event-error").textContent="반복 종료일은 시작일 이후로 선택하세요.";return;}
    const entry={id:event?.id||id(),date:startDate,endDate,title,time,endTime,notes:"",color:color(event?.color),showDDay:data.has("showDDay"),reminder:Number(data.get("reminder")),repeatMonthly,repeatUntil};
    if (event) state.events[state.events.indexOf(event)]=entry;
    else state.events.push(entry);
    saveEvent(event ? "일정을 수정했습니다." : "일정을 추가했습니다.",agendaDate,entry.id);
  },()=>openDay(agendaDate,event?.id));
  const form=dialog.querySelector("form");
  for(const field of form.querySelectorAll(".event-date-time")){
    const [text,button,picker]=field.children;
    button.addEventListener("click",()=>{
      picker.value=text.value;
      picker.showPicker();
    });
    picker.addEventListener("change",()=>{
      text.value=picker.value;
      text.dispatchEvent(new Event("input",{bubbles:true}));
      text.dispatchEvent(new Event("change",{bubbles:true}));
    });
  }
  const preview=form.querySelector(".event-alert-preview");
  const demo=form.querySelector(".event-alert-demo");
  const summary=form.querySelector(".event-alert-time");
  const repeat=form.querySelector(".event-repeat-options");
  const repeatHint=form.querySelector(".event-repeat-hint");
  let followStartTime=!event, followStartDate=!event;
  function updateDefaultEnd(suggest=false) {
    const {startDate,endDate,time,endTime,allDay}=form.elements;
    if (allDay.checked) {
      if (suggest && followStartDate && validEventDate(startDate.value)) endDate.value=startDate.value;
      return;
    }
    if (!validEventDate(startDate.value) || !validEventTime(time.value)) return;
    const comparableEnd=validEventDate(endDate.value) && validEventTime(endTime.value);
    const needsCorrection=comparableEnd && `${endDate.value}T${endTime.value}`<=`${startDate.value}T${time.value}`;
    if (!needsCorrection && !(suggest && followStartTime)) return;
    const [hours,minutes]=time.value.split(":").map(Number);
    const suggestedDate=keyDate(plusDays(at(startDate.value),hours===23?1:0));
    if (!validEventDate(suggestedDate)) return;
    endTime.value=`${pad((hours+1)%24)}:${pad(minutes)}`;
    if (needsCorrection || followStartDate) endDate.value=suggestedDate;
  }
  form.elements.endTime.addEventListener("input",()=>{followStartTime=false;});
  form.elements.endDate.addEventListener("input",()=>{followStartDate=false;});
  form.elements.time.addEventListener("input",()=>updateDefaultEnd(true));
  form.addEventListener("submit",()=>updateDefaultEnd());
  function previewDate(){
    const start=form.elements.startDate.value;
    return occurrence && start===event.date && form.elements.repeatMonthly.checked ? occurrence.date : start;
  }
  function updateRepeat(){
    repeat.hidden=!form.elements.repeatMonthly.checked;
    const date=form.elements.startDate.value;
    const day=validEventDate(date) ? at(date).getDate() : "";
    repeatHint.textContent=(day?`매달 ${day}일에 표시합니다. `:"")+"해당 날짜가 없는 달은 말일에 표시합니다. 수정·삭제는 반복 일정 전체에 적용됩니다.";
  }
  function updateAlert() {
    const when=alertPreview(form,previewDate());
    summary.textContent=when?when+"에 알려줍니다.":"";
    summary.hidden=preview.hidden=!when;
    if(demo.matches(":popover-open"))demo.hidePopover();
  }
  form.elements.allDay.addEventListener("change",()=>{
    const allDay=form.elements.allDay.checked;
    form.querySelector("[data-event-times]").hidden=allDay;
    updateDefaultEnd(true);
    form.querySelector(".event-reminder-choice").innerHTML=reminderChoice(allDay,"0");
    updateAlert();
  });
  form.addEventListener("change",event=>{
    if(event.target.name==="startDate")updateDefaultEnd(true);
    if(["endDate","endTime"].includes(event.target.name))updateDefaultEnd();
    if(["reminder","repeatMonthly","startDate","time"].includes(event.target.name))updateAlert();
    if(["repeatMonthly","startDate"].includes(event.target.name))updateRepeat();
    if(["repeatMonthly","repeatUntil","startDate"].includes(event.target.name))
      form.querySelector(".event-error").textContent="";
  });
  preview.addEventListener("click",()=>{
    demo.querySelector("strong").textContent=form.elements.title.value.trim().split("\n")[0]||"일정 알림";
    const date=dateLabel(previewDate(),false);
    demo.querySelector(".event-alert-start").textContent=form.elements.allDay.checked
      ? `${date} · 종일` : `${date} ${form.elements.time.value}`;
    demo.showPopover();
    const taskbar=stage.querySelector(".taskbar").getBoundingClientRect();
    positionPopup(demo,taskbar.right-demo.offsetWidth-12,Math.min(taskbar.top,window.innerHeight)-demo.offsetHeight-12);
    (demo.querySelector(".event-alert-open") ?? demo.querySelector(".event-alert-dismiss")).focus({preventScroll:true});
  });
  demo.querySelector(".event-alert-dismiss").addEventListener("click",()=>{demo.hidePopover();preview.focus();});
  form.querySelector(".event-alert-open")?.addEventListener("click",()=>{
    demo.hidePopover();
    if (scene !== "calendar") navigate("calendar");
    selectCalendarSearchResult(event.id,occurrence?.date);
  });
  updateAlert();
  updateRepeat();
}
function editDeckItem(item) {
  const kind=item?.kind || "app";
  const automatic=kind==="app" && (item?.autoIcon ?? !item);
  deckTargetDrafts=new Map(item ? [[kind,{target:item.target}]] : []);
  const actions=Object.entries(deckKinds).filter(([key,[,,hasTarget]])=>hasTarget || key==="project" || key===kind)
    .map(([key,[label,glyph,hasTarget]])=>[key,hasTarget || key==="project" ? label : `${label} (기존)`,glyph]);
  modal(item ? "버튼 편집" : "버튼 추가","",`<form id="deck-form">
    ${choiceField("deck-kind","동작",actions,kind,"kind")}
    <div id="deck-target">${deckTargetFields(kind,item?.target ?? "")}</div>
    <p id="deck-target-error" class="notice" role="alert" hidden></p>
    ${field("버튼 이름",`<input name="name" maxlength="35" value="${esc(item?.name)}" placeholder="대상을 고르면 이름이 채워집니다">`)}
    <section id="project-targets" ${kind==="project"?"":"hidden"}><h3>순서대로 열 대상</h3><div id="target-rows">${(item?.targets||[{kind:"app",target:""},{kind:"folder",target:""}]).map(projectRow).join("")}</div>${button("대상 추가","target-add","plus")}</section>
    <div id="volume-setting" ${kind==="volume"?"":"hidden"}>${field("볼륨 변화량 (%)",`<input name="delta" type="number" min="-100" max="100" value="${Number(item?.delta)||10}">`)}</div>
    <div class="tile-designer">
      <section class="deck-appearance-section deck-icon-fields" aria-labelledby="deck-icon-heading">
        <h3 id="deck-icon-heading">아이콘</h3><input name="icon" type="hidden" value="${esc(item?.icon||deckKinds[kind][1])}"><input name="image" type="hidden" value="${imageData(item?.image)?esc(item.image):""}"><input name="autoIcon" type="hidden" value="${automatic}">
        <div class="program-icon-options" id="deck-program-icon">
          ${button("프로그램 아이콘 자동","program-icon-auto","code","quiet-button",'aria-pressed="false"')}
          <p id="program-icon-status" class="dialog-note" role="status"></p>
        </div>
        <div class="icon-picker">${Object.entries(iconOptions).filter(([key])=>key!=="checklist").map(([key,label])=>iconButton(label,"choose-icon",key,`data-choice="${key}" aria-pressed="false"`)).join("")}</div>
        <div class="image-tools"><label class="upload-label">이미지 선택<input id="deck-image" type="file" accept="image/*,.ico,.tif,.tiff"></label>${button("이미지 지우기","clear-icon-image","x")}</div>
      </section>
      <div class="visual-pickers">
        <section class="tile-preview"><h3>버튼 미리보기</h3><div id="tile-preview" inert></div></section>
        <section class="deck-appearance-section deck-color-fields" aria-labelledby="deck-color-heading"><h3 id="deck-color-heading">타일 색상</h3>
          <div class="swatch-picker">${Object.entries(tileColors).map(([hex,label])=>`<button type="button" class="swatch" style="--swatch:${hex}" data-action="choose-color" data-choice="${hex}" aria-label="${label}" title="${label}" aria-pressed="false"></button>`).join("")}</div>
          ${colorField("사용자 지정 색상","color",color(item?.color ?? Object.keys(tileColors)[0]),"open-deck-color")}</section>
      </div>
    </div>
    ${check("홈 즐겨찾기","favorite",item?.favorite)}
    <div class="dialog-actions">${button("취소","close-dialog","x")}<button type="submit" class="action-button">${icon("check")} 저장</button></div>
  </form><dialog id="deck-target-picker" class="app-dialog deck-target-picker" aria-labelledby="deck-picker-title"></dialog>
  <dialog id="deck-color-picker" class="app-dialog deck-color-picker" aria-labelledby="deck-color-title"></dialog>`,data=>{
    const name=data.get("name").trim();
    const kind=data.get("kind");
    const target=deckKinds[kind][2] ? data.get("target").trim() : "";
    if(deckKinds[kind][2] && !target){
      deckEditorError(kind==="url" ? "열 웹 주소를 입력하세요." : `‘${deckTargetCopy[kind][0]}’에서 대상을 고르세요.`);
      return;
    }
    if(kind==="app" && !/\.(exe|lnk)$/i.test(target) && target!==item?.target &&
      !deckTargetExamples.app.some(([,path])=>path===target)){
      deckEditorError("실행 파일(.exe)이나 Windows 바로가기(.lnk)를 지정하세요.");return;
    }
    if(!name){deckEditorError("버튼 이름을 입력하세요.");$("deck-form").elements.name.focus();return;}
    if(kind==="url" && !/^https?:\/\/[^/\s]+/i.test(target)){deckEditorError("http:// 또는 https:// 주소를 입력하세요.");return;}
    const targets=data.getAll("project-target").map((value,index)=>({target:value.trim(),kind:data.getAll("project-kind")[index]}));
    if(kind==="project" && (targets.length<2 || targets.some(entry=>!entry.target||(entry.kind==="url"&&!/^https?:\/\/[^/\s]+/i.test(entry.target))))){notice("프로젝트 대상 두 개 이상과 웹 주소 형식을 확인하세요.","error");return;}
    const delta=Number(data.get("delta"));
    if(kind==="volume" && (!Number.isInteger(delta)||delta===0||Math.abs(delta)>100)){notice("볼륨 변화량은 0이 아닌 -100~100 사이의 정수를 입력하세요.","error");return;}
    const next={id:item?.id||id(),name,kind,target,icon:data.get("icon"),image:data.get("image"),color:normalizeDeckColor(data.get("color")),favorite:data.has("favorite"),missing:/\\missing\\/i.test(target)};
    if(kind==="app" && data.get("autoIcon")==="true")next.autoIcon=true;
    if(kind==="project") next.targets=targets;
    if(kind==="volume") next.delta=delta;
    const items=deckDraft?.items || state.deck;
    if (item) items[items.indexOf(item)]=next;
    else items.push(next);
    deckFeedback=null;
    if(deckDraft){dialog.close();render();}
    else saved(item ? "실행 버튼을 수정했습니다." : "실행 버튼을 추가했습니다.");
  });
  updateTilePreview();
}
function deckTargetFields(kind,target) {
  if(kind==="url")return field("웹 주소",`<input id="deck-target-value" name="target" maxlength="250" inputmode="url"
    value="${esc(target)}" placeholder="https://example.com">`);
  if(!Object.hasOwn(deckTargetCopy,kind))return "";
  const [label,help]=deckTargetCopy[kind];
  const picker=kind==="app" ? "" : `<input id="deck-native-target" type="file" ${kind==="folder"?"webkitdirectory":""} hidden>`;
  return `<div class="deck-target-controls${kind==="app"?" deck-target-app":""}">
    <div class="deck-target-summary">${button(label,"open-deck-target",deckKinds[kind][1],"quiet-button")}
      <div class="deck-target-caption"><p id="deck-selected-target"></p><p id="deck-selected-path" class="dialog-note"></p></div></div>
    ${help?`<p class="dialog-note deck-target-help">${help}</p>`:""}
    <input id="deck-target-value" name="target" type="hidden" value="${esc(target)}">${picker}</div>`;
}
function deckEditorError(message) {
  const error=$("deck-target-error");
  error.textContent=message;
  error.hidden=!message;
}

function normalizeDeckColor(text) {
  const trimmed=text.trim();
  const value=trimmed.startsWith("#") ? trimmed : `#${trimmed}`;
  return isColor(value) ? value.toUpperCase() : null;
}

function openDeckColorPicker() {
  const fieldColor=$("deck-form").elements.color;
  const initial=normalizeDeckColor(fieldColor.value) ?? fieldColor.dataset.lastValid;
  const picker=$("deck-color-picker");
  picker.innerHTML=`<div class="dialog-content">
    <header class="dialog-head"><h2 id="deck-color-title">색상 선택</h2>${iconButton("닫기","close-deck-color","x")}</header>
    <form novalidate>
      <div class="deck-color-preview" aria-hidden="true"></div>
      ${field("색상 코드",`<input name="hex" value="${initial}" spellcheck="false" autocomplete="off" aria-describedby="deck-color-error" autofocus>`)}
      ${["빨강","초록","파랑"].map((label,index)=>field(label,
        `<input type="range" name="channel-${index}" min="0" max="255" step="1">`)).join("")}
      <p id="deck-color-error" class="event-error" role="alert" hidden></p>
      <div class="dialog-actions">${button("취소","close-deck-color","x")}
        <button type="submit" class="action-button">${icon("check")} 색상 적용</button></div>
    </form></div>`;
  const form=picker.querySelector("form");
  const hex=form.elements.hex;
  const channels=Array.from(form.querySelectorAll('input[type="range"]'));
  const preview=form.querySelector(".deck-color-preview");
  const error=$("deck-color-error");

  function update(value) {
    preview.style.backgroundColor=value;
    channels.forEach((channel,index)=>{channel.value=parseInt(value.slice(1+2*index,3+2*index),16);});
    error.hidden=true;
    hex.removeAttribute("aria-invalid");
  }
  update(initial);
  form.addEventListener("input", event=>{
    if(channels.includes(event.target))
      hex.value="#"+channels.map(channel=>Number(channel.value).toString(16).padStart(2,"0")).join("").toUpperCase();
    const value=normalizeDeckColor(hex.value);
    if(value)update(value);
  });
  form.addEventListener("submit", event=>{
    event.preventDefault();
    event.stopPropagation();
    const value=normalizeDeckColor(hex.value);
    if(!value){
      error.textContent="색상 코드를 #RRGGBB 형식으로 입력하세요.";
      error.hidden=false;
      hex.setAttribute("aria-invalid","true");
      hex.focus();
      return;
    }
    fieldColor.value=value;
    updateTilePreview();
    picker.close();
  });
  picker.showModal();
  hex.select();
}
function updateDeckTargetDisplay() {
  const label=$("deck-selected-target");
  if(!label)return;
  const target=$("deck-target-value").value.trim(), kind=$("deck-form").elements.kind.value;
  const example=deckTargetExamples[kind].find(([,path])=>path===target);
  label.textContent=example?.[0] || target.split(/[/\\]/).filter(Boolean).at(-1) || "선택한 대상 없음";
  const path=$("deck-selected-path");
  path.textContent=path.title=target;
  path.hidden=!target;
}
function openDeckTargetPicker() {
  const kind=$("deck-form").elements.kind.value, picker=$("deck-target-picker");
  if(kind!=="app"){$("deck-native-target").click();return;}
  const [label]=deckTargetCopy.app;
  const options=deckTargetExamples.app.map(([name,path,glyph,description],index)=>{
    const sample=programIcon(path);
    const image=sample ? `<img class="deck-app-icon" src="assets/process-apps/${sample}.png" alt="">` : "";
    return button(`${image}<span>${esc(name)}<small>${esc(description || path)}</small></span>`,"select-deck-target",sample ? null : glyph,
      "gallery-option",`data-target-index="${index}"`);
  });
  const group=(title,entries)=>`<section class="deck-target-group"><h3>${title}</h3>${entries.join("")}</section>`;
  const toolsStart=deckSettingsTools.length, appsStart=toolsStart+deckBasicTools.length;
  const list=`<details class="deck-target-group deck-settings-group">
    <summary>Windows 설정</summary>
    <div class="deck-settings-options">${options.slice(0,toolsStart).join("")}</div>
  </details>`+
    group("Windows 기본 도구",options.slice(toolsStart,appsStart))+
    group("설치된 앱",options.slice(appsStart));
  picker.innerHTML=`<div class="dialog-content">
    <header class="dialog-head"><div><h2 id="deck-picker-title">${label}</h2>
      <p>Windows 설정, 기본 도구와 설치된 앱 · 예시 목록</p></div>
      ${iconButton("닫기","close-deck-target","x")}</header>
    ${field("검색",'<input id="deck-target-search" type="search" placeholder="이름이나 분류로 검색" autofocus>')}
    <div class="deck-target-list">${list}</div>
    <p id="deck-target-empty" class="muted" hidden>일치하는 항목이 없습니다.</p>
    <div class="deck-app-file-controls">
      ${button("실행 파일 선택","browse-deck-app","folder")}<input id="deck-native-app" type="file" accept=".exe,.lnk" hidden>
      <p class="notice" id="deck-app-error" role="alert" hidden></p>
    </div>
  </div>`;
  picker.showModal();
  if(deckSettingsTools.some(([,target])=>target===$("deck-form").elements.target.value))
    picker.querySelector(".deck-settings-group").open=true;
}
function selectDeckTarget(index) {
  const [name,target,glyph]=deckTargetExamples.app[index];
  useDeckTarget(name,target,glyph);
}
function useDeckTarget(name,target,glyph) {
  const form=$("deck-form");
  const kind=form.elements.kind.value;
  const nameInput=form.elements.name;
  if(!nameInput.value.trim() || nameInput.value===nameInput.dataset.suggested){
    nameInput.value=name;
    nameInput.dataset.suggested=name;
  }
  form.elements.target.value=target;
  const iconInput=form.elements.icon;
  if(glyph && kind!=="app" && (iconInput.value===deckKinds[kind][1] || iconInput.value===iconInput.dataset.suggested)){
    iconInput.value=glyph;
    iconInput.dataset.suggested=glyph;
  }
  updateTilePreview();
  deckEditorError("");
  if($("deck-target-picker").open)$("deck-target-picker").close();
}
function projectRow(entry={kind:"app",target:""}) {
  const choices=["app","file","folder","url"].map(key=>[key,...deckKinds[key].slice(0,2)]);
  return `<div class="project-row">${choiceField(`project-kind-${id()}`,"종류",choices,entry.kind,"project-kind")}
    ${field("대상",`<input name="project-target" maxlength="250" value="${esc(entry.target)}">`)}
    ${iconButton("위로","target-up","up")}${iconButton("아래로","target-down","down")}${iconButton("대상 삭제","target-remove","x")}</div>`;
}
function updateTilePreview() {
  const form=$("deck-form");
  if(!form)return;
  updateDeckTargetDisplay();
  const {name,kind,icon,color,image,autoIcon}=form.elements;
  const tileColor=normalizeDeckColor(color.value) ?? color.dataset.lastValid;
  color.dataset.lastValid=tileColor;
  form.querySelector(".deck-color-swatch").style.setProperty("--swatch",tileColor);
  const app=kind.value==="app", automatic=app && autoIcon.value==="true" && !image.value;
  const target=form.elements.target?.value ?? "";
  const programOptions=$("deck-program-icon");
  programOptions.hidden=!app;
  programOptions.querySelector("button").setAttribute("aria-pressed",String(automatic));
  $("program-icon-status").textContent=automatic ? (programIcon(target) ? "선택한 프로그램의 아이콘 · 시연" :
    target.trim() ? "아이콘을 읽을 수 없어 DayBox 기본 아이콘을 표시합니다 · 시연" : "프로그램을 고르면 아이콘을 미리 볼 수 있습니다.") : "";
  $("tile-preview").innerHTML=renderLaunchTile({id:"preview",name:name.value||"버튼 이름",kind:kind.value,target,icon:icon.value,color:tileColor,image:image.value,autoIcon:automatic},"tile-preview");
  form.querySelectorAll("[data-action=choose-icon]").forEach(option=>option.setAttribute("aria-pressed",String(!automatic&&!image.value&&option.dataset.choice===icon.value)));
  form.querySelectorAll("[data-action=choose-color]").forEach(option=>option.setAttribute("aria-pressed",String(option.dataset.choice.toUpperCase()===tileColor)));
}
function updateDeckKind(value) {
  const form=$("deck-form");
  const {target="",name=""}=deckTargetDrafts.get(value) ?? {};
  const nameInput=form.elements.name;
  if(nameInput.value===nameInput.dataset.suggested){nameInput.value=name;nameInput.dataset.suggested=name;}
  $("deck-target").innerHTML=deckTargetFields(value,target);
  deckEditorError("");
  const example=deckTargetExamples[value]?.find(([,path])=>path===target);
  form.elements.icon.value=value==="app" ? deckKinds.app[1] : example?.[2] ?? deckKinds[value][1];
  form.elements.autoIcon.value=String(value==="app");
  form.elements.icon.dataset.suggested=form.elements.icon.value;
  $("project-targets").hidden=value!=="project";
  $("volume-setting").hidden=value!=="volume";
  updateTilePreview();
}
function applyChoice(field,value) {
  const previous=field.querySelector("input").value;
  const input=setChoice(field,value);
  if(!input || previous===value)return;
  if(input.id==="deck-kind"){
    if($("deck-target-value")){
      const name=$("deck-form").elements.name;
      deckTargetDrafts.set(previous,{target:$("deck-target-value").value,name:name.dataset.suggested});
    }
    updateDeckKind(value);
  }else if(input.id==="deck-cols"){
    deckDraft.cols=Number(value);
    updateGeometry();
  }else if(input.id==="event-reminder"){
    input.dispatchEvent(new Event("change",{bubbles:true}));
  }else if(Object.hasOwn(audioDevices,input.id)){
    state.prefs[input.id]=value;
    persist();
    const label=audioDevices[input.id].find(([key])=>key===value)[1];
    notice(`기본 ${input.id==="audio-output"?"출력":"입력"}: ${label} (시연)`);
  }else if(scene==="settings"&&canvas.contains(input)){
    updatePrefs(input);
  }
}
function launch(item, control, choice) {
  if (!item) return;
  const {kind,name,target}=item;
  const reason=deckTargetMissing(item) ? "설치된 앱을 찾지 못했습니다. Deck 설정에서 앱을 다시 선택하세요." :
    item.missing || (deckKinds[kind][2] && !target.trim()) ? "대상을 찾지 못했습니다. 덱 편집에서 경로를 다시 지정하세요." :
    item.needsConfirmation ? "이 PC에서 실행 경로를 확인하고 버튼을 다시 저장하세요." : "";
  const key=deckAppKey(kind,target);
  const running=scene==="deck" && demoRunningApps.has(key);
  if(!reason && running && !choice && !demoSingleWindowApps.has(key)){
    const bounds=control.getBoundingClientRect();
    const attrs=`data-id="${esc(item.id)}"`;
    widgetActionMenu(button("기존 창으로 전환","deck-open-app","external","process-menu-item",`${attrs} data-choice="focus"`) +
      button("새로 열기","deck-open-app","plus","process-menu-item",`${attrs} data-choice="new"`),bounds.left,bounds.bottom+6,$("deck-launch-menu"));
    return;
  }
  if (reason) deckFeedback={id:item.id,kind:"error",text:`${name} · ${reason}`,detail:reason};
  else {
    let detail=`열기 요청 · ${target}`;
    if (kind==="volume") {volume=clamp(volume+(item.delta||10),0,100);detail=`볼륨 ${volume}%`;}
    if (kind==="mute") {mute=!mute;detail=`음소거 ${mute ? "켜짐" : "꺼짐"}`;}
    if (kind==="media") {playing=!playing;detail=playing ? "재생" : "일시정지";}
    if(kind==="project"){
      const targets=item.targets||[], failed=targets.filter(entry=>/\\missing\\/i.test(entry.target) || deckTargetMissing(entry));
      detail=`열기 요청 ${targets.length-failed.length}/${targets.length}건`;
      if(failed.length) detail+=` · 찾지 못함: ${failed.map(entry=>entry.target).join(", ")}`;
      deckFeedback={id:item.id,kind:failed.length?"error":"ok",text:`${name} · ${detail} (시연)`,detail};
    } else {
      if(deckKinds[kind][2]){
        detail=running && choice!=="new" ? "기존 창으로 전환했습니다." : "열기 요청을 보냈습니다.";
        if(key)demoRunningApps.add(key);
      }
      deckFeedback={id:item.id,kind:"ok",text:`${name} · ${detail} (시연)`,detail};
    }
  }
  render();notice(deckFeedback.text,deckFeedback.kind);
  if(deckFeedback.kind==="ok" && (deckKinds[kind][2] || kind==="project")){
    const result=deckFeedback;
    setTimeout(()=>{
      if(deckFeedback!==result)return;
      deckFeedback=null;
      render();
    },2000);
  }
}
function deckTargetMissing({kind,target}) {
  const key=target.toLowerCase();
  return kind==="app" && key.startsWith(installedAppPrefix.toLowerCase()) &&
    !deckTargetExamples.app.some(([,path])=>path.toLowerCase()===key);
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
function scheduleTransfer({events,savedAt}) {
  return {format:"DayBox Storyboard Schedules",version:1,savedAt,events};
}
async function exportBackup(full) {
  const data=full ? snapshot() : scheduleTransfer({events:state.events,savedAt:new Date().toISOString()});
  const suffix=full ? "daybox-demo" : "daybox-schedules-demo";
  const name=`DayBox-${data.savedAt.slice(0,10)}-${data.savedAt.slice(11,19).replaceAll(":","")}.${suffix}`;
  const file=new Blob([JSON.stringify(data,null,2)],{type:"application/json"});
  const canChooseDestination=typeof window.showSaveFilePicker==="function" && location.protocol!=="file:";
  if(canChooseDestination){
    try {
      const destination=await window.showSaveFilePicker({suggestedName:name});
      const writer=await destination.createWritable();
      await writer.write(file);
      await writer.close();
    } catch(error) {
      if(error.name!=="AbortError")dataStatus("파일을 내보내지 못했습니다.","error");
      return;
    }
  }else{
    const url=URL.createObjectURL(file);
    const link=document.createElement("a");
    link.href=url;link.download=name;document.body.append(link);link.click();link.remove();
    setTimeout(()=>URL.revokeObjectURL(url),1500);
  }
  if(full){state.backup={name,date:data.savedAt};persist();}
  const scope=full?"전체 데이터":"일정";
  dataStatus(canChooseDestination?`시연용 ${scope} 파일을 내보냈습니다.`:`시연용 ${scope} 파일 다운로드를 시작했습니다.`);
}
function validPrefs(p) {
  if(!p || !Object.hasOwn(themes,p.theme) || ![p.bg,p.dateColor,p.textColor].every(value=>value===null||isColor(value)))return false;
  const bounds={opacity:[35,100],dateSize:[9,24],textSize:[9,22],gap:[0,9],weekStart:[0,1],weeks:[3,6],pastWeeks:[0,2],cols:[0,6]};
  return Object.entries(bounds).every(([key,[a,b]])=>Number.isInteger(p[key])&&p[key]>=a&&p[key]<=b)
    && ["nanumsquare","system","serif","mono"].includes(p.font) && ["rolling","month"].includes(p.view)
    && typeof p.showHolidays==="boolean" && validWidgets(p.homeWidgets)
    && (p.wolTargets===undefined || validWolTargets(p.wolTargets));
}
function validWolTargets(targets) {
  return Array.isArray(targets) && targets.length<=32 &&
    targets.every(pc=>pc && typeof pc.name==="string" && pc.name.trim().length>0 && pc.name.length<=40 &&
      typeof pc.mac==="string" && normalizeWolMac(pc.mac)===pc.mac && (pc.ip===undefined || typeof pc.ip==="string" && validWolIp(pc.ip))) &&
    new Set(targets.map(pc=>pc.mac)).size===targets.length;
}
function validWidgets(widgets) {
  return Array.isArray(widgets) && widgets.length<=80 && widgets.every(widget=>widget && Object.hasOwn(galleryWidgets,widget.key) &&
    [1,2].includes(widget.span) && (widget.size===undefined || ["small","medium","large"].includes(widget.size)) &&
    (widget.providers===undefined || widget.key==="ai" && Number.isInteger(widget.providers) && widget.providers>=1 && widget.providers<=3) &&
    (widget.metrics===undefined || widget.key==="system" && Number.isInteger(widget.metrics) && widget.metrics>=1 && widget.metrics<=31) &&
    (widget.haDevices===undefined || widget.key==="home-assistant" && Array.isArray(widget.haDevices) &&
      widget.haDevices.length<=haDemoDevices.length && new Set(widget.haDevices).size===widget.haDevices.length &&
      widget.haDevices.every(id=>haDemoDevices.some(device=>device.id===id && (!device.climateId ||
        (widget.haDevices.includes(device.climateId) && widget.haClimateDisplay?.[device.climateId]==="separate"))))) &&
    (widget.haTileSpans===undefined || widget.key==="home-assistant" && widget.haTileSpans &&
      Object.entries(widget.haTileSpans).every(([id,span])=>[1,2].includes(span) && haDemoDevices.some(device=>device.id===id))) &&
    (widget.haRowStarts===undefined || widget.key==="home-assistant" && Array.isArray(widget.haRowStarts) &&
      widget.haRowStarts.every(id=>haDemoDevices.some(device=>device.id===id))) &&
    (widget.haSeparateChoices===undefined || widget.key==="home-assistant" && Array.isArray(widget.haSeparateChoices) &&
      widget.haSeparateChoices.every(id=>widget.haDevices?.includes(id) && haDemoDevices.some(device=>device.id===id && device.kind==="select"))) &&
    (widget.haClimateDisplay===undefined || widget.key==="home-assistant" && widget.haClimateDisplay &&
      Object.entries(widget.haClimateDisplay).every(([id,mode])=>["combined","separate","hidden"].includes(mode) &&
        widget.haDevices?.includes(id) && haDemoDevices.some(device=>device.id===id && device.kind==="climate") &&
        (mode!=="separate" || haDemoDevices.some(device=>device.climateId===id && widget.haDevices.includes(device.id))))) && validWidgetSlots(widget) &&
    (widget.key==="note"
      ? typeof widget.id==="string" && /^[\w-]{1,100}$/.test(widget.id) &&
        (widget.text===undefined || typeof widget.text==="string" && widget.text.length<=noteLengthLimit) &&
        validNoteFormat(widget.text,widget.format)
      : widget.format===undefined))
    && new Set(widgets.map(widgetKey)).size===widgets.length;
}
function validWidgetSlots(widget) {
  if(widget.slots===undefined)return true;
  if(!widget.slots || typeof widget.slots!=="object" || Array.isArray(widget.slots))return false;
  return Object.entries(widget.slots).every(([band,slot])=>Object.hasOwn(widgetColumns,band) && slot &&
    ["x","y","w","h"].every(key=>Number.isInteger(slot[key])) &&
    (slot.autoHeight===undefined || typeof slot.autoHeight==="boolean") &&
    (slot.alignRow===undefined || typeof slot.alignRow==="boolean") &&
    (slot.manualWidth===undefined || typeof slot.manualWidth==="boolean") &&
    slot.x>=0 && slot.y>=0 && slot.w>=1 && slot.h>=1 &&
    slot.x+slot.w<=widgetColumns[band] && slot.y+slot.h<=maxWidgetRows);
}
function validPages(pages) {
  if (pages === undefined) return true;
  return Array.isArray(pages) && pages.every(page => page && typeof page.id==="string" && /^page-[\w-]+$/.test(page.id)
    && typeof page.name==="string" && page.name.length>0 && page.name.length<=32 && validWidgets(page.widgets))
    && new Set(pages.map(page=>page.id)).size===pages.length;
}
function normalizePages(pages) {
  // 이전 시연에서 저장한 제거 대상만 건너뛰어 사용자 탭 유지
  if(Array.isArray(pages))for(const page of pages){
    if(Array.isArray(page?.widgets))page.widgets=page.widgets.filter(keepWidget);
  }
  return pages;
}
function keepWidget(widget) {
  return widget?.key!=="smart" && widget?.key!=="weather" && widget?.key!=="map";
}
function offerRestore(data,name,transfer) {
  const schedulesOnly=data?.format==="DayBox Storyboard Schedules";
  if(schedulesOnly && !transfer)throw Error("일정 전송 파일은 일정 가져오기에서 열어 주세요.");
  if(!schedulesOnly && data?.format!=="DayBox Storyboard") throw Error("시연용 DayBox 파일인지 확인하세요.");
  if(data.version!==1) throw Error("이 스토리보드에서 열 수 없는 백업 버전입니다.");
  if(!schedulesOnly){
    data.prefs = normalizePrefs(data.prefs);
    data.pages = normalizePages(data.pages);
  }
  const strings=(obj,keys)=>keys.every(key=>typeof obj[key]==="string");
  const valid=(list,each)=>Array.isArray(list)&&list.length<=2000&&list.every(item=>item&&each(item))
    &&new Set(list.map(item=>item.id)).size===list.length;
  const validDate=value=>typeof value==="string"&&/^\d{4}-\d{2}-\d{2}$/.test(value)&&keyDate(at(value))===value;
  if(!valid(data.events,item=>strings(item,["id","date","title","time","notes"])&&validDate(item.date)&&isColor(item.color)
    && (item.showDDay===undefined || typeof item.showDDay==="boolean")
    && (item.repeatMonthly===undefined || typeof item.repeatMonthly==="boolean")
    && (item.repeatUntil==null || item.repeatMonthly===true && validDate(item.repeatUntil) && item.repeatUntil>=item.date)
    && (item.reminder===undefined || Number.isInteger(item.reminder) && alertOptions[item.time?"timed":"allDay"].some(([value])=>Number(value)===item.reminder))
    && (item.endDate===undefined || validDate(item.endDate)&&item.endDate>=item.date)
    && (item.endTime===undefined || item.endTime==="" || /^([01]\d|2[0-3]):[0-5]\d$/.test(item.endTime)))
    ||!Number.isFinite(Date.parse(data.savedAt))
    ||(!schedulesOnly && (!valid(data.deck,item=>strings(item,["id","kind","icon","name","target"])&&Object.hasOwn(deckKinds,item.kind)&&Object.hasOwn(iconOptions,item.icon)&&isColor(item.color)
      && (!item.image||imageData(item.image)) && (item.autoIcon===undefined || item.kind==="app" && typeof item.autoIcon==="boolean")
      && (item.delta===undefined||(Number.isInteger(item.delta)&&Math.abs(item.delta)<=100&&item.delta!==0))
      && (item.kind!=="project" || (Array.isArray(item.targets)&&item.targets.length>=2&&item.targets.length<=50
        && item.targets.every(entry=>entry&&["app","file","folder","url"].includes(entry.kind)&&typeof entry.target==="string"&&entry.target.trim().length>0))))
    ||!validPrefs(data.prefs)||!validPages(data.pages)||(data.layout && !["x","y","w","h"].every(key=>Number.isFinite(data.layout[key]))))))
      throw Error("백업 내용이 손상됐거나 올바르지 않습니다.");
  showRestore(data,name,transfer);
}
function showRestore(data,name,transfer) {
  const stamp=new Date(data.savedAt).toLocaleString("ko-KR",{timeZone:"Asia/Seoul"});
  const title=transfer ? "일정 가져오기" : "전체 가져오기";
  modal(title,esc(name),`<form class="restore-form">
    ${dataFacts([
      ["백업 시각",esc(stamp)],["일정",`${state.events.length} → ${data.events.length}건`],
      ["Deck",transfer?"현재 Deck 유지":`${state.deck.length} → ${data.deck.length}개`],
      ["홈·화면 설정",transfer?"현재 설정 유지":"백업 시점으로 복원"]
    ])}
    <div class="notice">${transfer?"현재 일정 전체를 파일의 일정으로 교체합니다.":"일정·Deck·화면 설정을 백업 시점으로 되돌립니다."} 적용 전에 현재 상태를 보존합니다.</div>
    <div class="dialog-actions">${button("취소","close-dialog","x")}<button type="submit" class="action-button">${icon("check")} ${title}</button></div></form>`,()=>{
      applyDemoBackup(data,transfer);
      dialog.close();
      dataStatus(transfer?"일정을 가져왔습니다. 달력과 Home의 오늘 일정에 반영됩니다.":"전체 데이터를 가져왔습니다.");
  });
}
function applyDemoBackup(data,transfer) {
  rollbackSnapshot={saved:snapshot(),transfer};
  state.events=clone(data.events);
  if(!transfer){
    state.deck=clone(data.deck);state.prefs=clone(data.prefs);state.pages=clone(data.pages||[]);
    restoreLayout(data.layout);deckFeedback=null;
  }
  persist();
}
function demoBackup() {
  const d=defaults();
  return {format:"DayBox Storyboard",version:1,savedAt:"2026-11-28T11:15:00+09:00",
    events:d.events.slice(0,6),deck:d.deck.slice(0,5),prefs:{...d.prefs,opacity:77},layout:{w:550,h:482,x:70,y:45}};
}
function startupRecovery(choice) {
  const backup=choice==="sample" ? demoBackup() : null;
  modal("손상된 데이터베이스 복구","DayBox 시작 시 복구 시연",`<form class="restore-form">
    <p class="dialog-note">데이터베이스를 읽을 수 없습니다. 복구할 백업을 선택하세요. Windows 앱은 복구 전에 기존 DB와 SQLite 로그를 보존합니다.</p>
    ${button("백업 선택","startup-backups","folder")}
    ${backup ? dataFacts([["선택한 백업","DayBox-자동백업.daybox · 시연"],["백업 시각","11월 28일 11:15"],
      ["복구할 내용",`일정 ${backup.events.length}건 · Deck ${backup.deck.length}개 · 화면 설정`]]) : ""}
    ${choice==="invalid" ? feedback({kind:"error",text:"백업을 읽을 수 없습니다. 다른 백업을 선택하세요."}) : ""}
    <div class="dialog-actions">${button("취소","close-dialog","x")}<button type="submit" class="action-button" ${backup?"":"disabled"}>${icon("check")} 복구 적용</button></div>
  </form>`,()=>{
    if(!backup)return;
    if(editing)finishLayout(false,false);
    widgetDraft=null;
    applyDemoBackup(backup,false);
    dialog.close();
    navigate("home");
    notice("예제 백업으로 데이터를 복구했습니다 · 시연");
  });
}
function showTrayMenu(trigger) {
  const tray=$("tray-menu");
  if(tray.matches(":popover-open")){tray.hidePopover();return;}
  tray.innerHTML=`${button(hiddenPanel?"패널 표시":"패널 숨기기",hiddenPanel?"launch-daybox":"hide","eye")}
    ${button("위치 및 크기 편집","layout-start","move")}${button("위치·크기 초기화","layout-reset","reset")}
    ${button("바탕화면 다시 연결","tray-reconnect","monitor")}${button("설정","tray-settings","gear")}
    ${button("DayBox 종료","tray-quit","x")}`;
  const anchor=trigger.getBoundingClientRect();
  tray.style.right=`${Math.max(8,document.documentElement.clientWidth-anchor.right)}px`;
  tray.style.bottom=`${window.innerHeight-anchor.top+6}px`;
  tray.showPopover();
  tray.firstElementChild.focus({preventScroll:true});
}
function restoreLayout(layout) {
  state.layout=layout; presetMode=layout?"custom":"wide";rect=layout?fitBox(layout):preset("wide");
}
function undoRestore() {
  if (!rollbackSnapshot)return;
  const {saved,transfer}=rollbackSnapshot;
  state.events=saved.events;
  if(!transfer){
    Object.assign(state,{deck:saved.deck,prefs:saved.prefs,pages:saved.pages});
    restoreLayout(saved.layout);
  }
  rollbackSnapshot=null;persist();dataStatus("가져오기 이전 상태로 되돌렸습니다.");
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
const deckItems=()=>deckDraft?.items || state.deck;
const findDeck=key=>deckItems().find(item=>item.id===key);
function focusDeckTile(id) {
  [...canvas.querySelectorAll('[data-action="deck-item"]')].find(tile=>tile.dataset.id===id)?.focus();
}
function closeDeckMenu(restoreFocus=false) {
  if(!deckContext.matches(":popover-open"))return;
  deckContext.hidePopover();
  if(restoreFocus)focusDeckTile(deckContext.dataset.id);
}
function showDeckMenu(tile,x,y) {
  closeChoices();
  closeDeckMenu();
  const item=findDeck(tile.dataset.id);
  if(!item)return;
  deckContext.dataset.id=item.id;
  deckContext.innerHTML=button("삭제","deck-remove","trash","deck-delete",`data-id="${esc(item.id)}" aria-label="${esc(item.name)} 삭제"`);
  deckContext.showPopover();
  positionPopup(deckContext,x,y);
  deckContext.firstElementChild.focus();
}
function reorderDeckDraft(from,to) {
  const items=deckDraft.items;
  if(from===to || from<0 || to<0 || to>=items.length)return false;
  const [item]=items.splice(from,1);
  items.splice(to,0,item);
  return true;
}
function moveDeckTile(id,to) {
  if(!reorderDeckDraft(deckDraft.items.findIndex(item=>item.id===id),to))return;
  render();
  focusDeckTile(id);
}

function clearDeckDrag() {
  if (!deckDrag) return;
  const drag=deckDrag;
  deckDrag=null;
  cancelAnimationFrame(drag.frame);
  clearTimeout(drag.settle);
  drag.ghost?.remove();
  drag.cells.forEach(cell=>{cell.style.removeProperty("transform");cell.classList.remove("is-grabbed");});
  if(canvas.hasPointerCapture(drag.pointer))canvas.releasePointerCapture(drag.pointer);
}
function previewDeckSlot(drag,to) {
  if(to===drag.to)return;
  drag.to=to;
  drag.cells.forEach((cell,index)=>{
    const target=index===drag.from?to:
      drag.from<index && index<=to?index-1:to<=index && index<drag.from?index+1:index;
    const origin=drag.slots[index], slot=drag.slots[target];
    cell.style.transform=`translate(${slot.x-origin.x}px,${slot.y-origin.y}px)`;
  });
}
function deckSlotAt(drag) {
  const board=drag.board.getBoundingClientRect(), viewport=canvas.getBoundingClientRect();
  const x=drag.x-board.left, y=drag.y-board.top;
  if(drag.x<Math.max(board.left,viewport.left)||drag.x>=Math.min(board.right,viewport.right)||
    drag.y<viewport.top||drag.y>=viewport.bottom||y<drag.slots[0].y||y>=drag.slots.at(-1).bottom)return -1;
  const distance=slot=>Math.hypot(x-slot.cx,y-slot.cy);
  const candidate=drag.slots.reduce((best,slot,i)=>distance(slot)<distance(drag.slots[best])?i:best,drag.to);
  const current=drag.slots[drag.to], next=drag.slots[candidate];
  const buffer=Math.min(18,Math.hypot(next.cx-current.cx,next.cy-current.cy)*.12);
  return distance(current)-distance(next)>buffer ? candidate : drag.to;
}
function stepDeckDrag(drag,now) {
  const viewport=canvas.getBoundingClientRect(), board=drag.board.getBoundingClientRect();
  const elapsed=Math.min(32,now-(drag.lastFrame??now));
  drag.lastFrame=now;
  const edge=Math.min(48,viewport.height/3);
  if(drag.x>=board.left&&drag.x<board.right&&drag.y>=viewport.top&&drag.y<viewport.bottom){
    const rate=clamp((drag.y-(viewport.bottom-edge))/edge,0,1)-clamp(((viewport.top+edge)-drag.y)/edge,0,1);
    canvas.scrollTop+=rate*elapsed*.55;
  }
  drag.ghost.style.transform=`translate3d(${drag.x-drag.offsetX}px,${drag.y-drag.offsetY}px,0)`;
  const slot=deckSlotAt(drag);
  if(slot>=0)previewDeckSlot(drag,slot);
  drag.frame=requestAnimationFrame(next=>stepDeckDrag(drag,next));
}
function finishDeckDrag(drag,drop) {
  if(drag.finishing)return;
  if(!drag.ghost){clearDeckDrag();return;}
  suppressDeckClick=true;
  drag.finishing=true;
  cancelAnimationFrame(drag.frame);
  const candidate=drop?deckSlotAt(drag):-1;
  const target=candidate<0?drag.from:candidate;
  previewDeckSlot(drag,target);
  const moved=candidate>=0 && reorderDeckDraft(drag.from,target);
  const board=drag.board.getBoundingClientRect(), slot=drag.slots[target];
  drag.ghost.classList.add("is-settling");
  drag.ghost.style.transform=`translate3d(${board.left+slot.x}px,${board.top+slot.y}px,0)`;
  const finalize=()=>{
    if(deckDrag!==drag)return;
    const scroll=canvas.scrollTop;
    clearDeckDrag();
    if(moved){render();canvas.scrollTop=scroll;}
    focusDeckTile(drag.id);
  };
  drag.ghost.addEventListener("transitionend",event=>{
    if(event.target===drag.ghost && event.propertyName==="transform")finalize();
  });
  drag.settle=setTimeout(finalize,matchMedia("(prefers-reduced-motion: reduce)").matches?0:220);
}
function editTab(page,tabs=state.pages,returnToList) {
  modal(page ? "탭 이름 변경" : "탭 추가","",`<form>
    ${field("탭 이름",`<input name="name" required maxlength="32" autofocus value="${esc(page?.name)}" placeholder="예: 작업, 집, 이동">`)}
    <div class="dialog-actions">${button("취소","close-dialog","x")}<button class="action-button" type="submit">${page ? "저장" : "추가"}</button></div>
  </form>`,data=>{
    const name = data.get("name").trim();
    const key=name.toLowerCase();
    const used=key!==page?.name.toLowerCase() &&
      (coreTabs.some(([, ,title,label])=>title.toLowerCase()===key || label===key) ||
        tabs.some(tab=>tab!==page && tab.name.toLowerCase()===key));
    if (!name || used) {
      const input=dialog.querySelector("[name=name]");
      input.setCustomValidity(name ? "이미 사용 중인 탭 이름입니다." : "탭 이름을 입력하세요.");
      input.reportValidity();
      return;
    }
    const tab=page ?? {id:`page-${id()}`,widgets:[]};
    tab.name=name;
    if(!page)tabs.push(tab);
    if(returnToList)returnToList(tab.id);
    else saved("탭 이름을 변경했습니다.");
  },returnToList && (()=>returnToList(page?.id)));
  dialog.querySelector("[name=name]").oninput=event=>event.target.setCustomValidity("");
}

function showTabManager(tabs,focusId) {
  const rows=tabs.map(tab=>`<li class="tab-manager-row" data-managed-tab="${tab.id}" draggable="true">
    <span class="tab-manager-grip" aria-hidden="true"></span><b title="${esc(tab.name)}">${esc(tab.name)}</b>
    ${scene===tab.id ? '<small>현재 탭</small>' : ""}
    ${iconButton(`${esc(tab.name)} 탭 옵션`,"tab-options","more",'aria-haspopup="true" aria-controls="tab-manager-menu"')}
    </li>`).join("");
  modal("탭 관리",tabs.length ? "끌어서 순서를 바꾸고, 우클릭으로 이름을 바꾸거나 삭제하세요." : "",`
    <form class="tab-manager-form">
      ${tabs.length ? `<ul id="tab-manager-list" aria-label="사용자 탭 순서">${rows}</ul>` : '<p class="tab-manager-empty">추가한 사용자 탭이 없습니다.</p>'}
      <div class="dialog-actions">${button("탭 추가","tab-add-draft","plus","quiet-button leading")}
        ${button("취소","close-dialog","x")}<button type="submit" class="action-button">${icon("check")}적용</button></div>
    </form>
    <div id="tab-manager-menu" class="deck-context tab-manager-menu" popover="auto" role="group" aria-label="탭 옵션"></div>`,
  ()=>{
    const activeRemoved=Boolean(currentPage()) && !tabs.some(tab=>tab.id===scene);
    state.pages=tabs;
    persist();dialog.close();
    if(activeRemoved)navigate(lastBuiltinTab);
    else render();
    $("tab-manage-trigger").focus();
    notice("탭 구성을 적용했습니다.");
  });

  const back=id=>showTabManager(tabs,id);
  const add=dialog.querySelector('[data-action="tab-add-draft"]');
  add.onclick=()=>editTab(undefined,tabs,back);
  const list=$("tab-manager-list");
  if(!list){add.focus();return;}
  const popup=$("tab-manager-menu");
  const rowFor=event=>event.target.closest("[data-managed-tab]");
  function showOptions(row,x,y) {
    const tab=tabs.find(page=>page.id===row.dataset.managedTab);
    widgetActionMenu(
      `<button type="button" class="process-menu-item" data-tab-command="rename">${icon("edit")}이름 바꾸기</button>
       <button type="button" class="process-menu-item process-menu-danger" data-tab-command="delete">${icon("trash")}삭제</button>`,x,y,popup);
    popup.onclick=event=>{
      const command=event.target.closest("[data-tab-command]")?.dataset.tabCommand;
      if(!command)return;
      popup.hidePopover();
      if(command==="rename")editTab(tab,tabs,back);
      else confirmDelete("탭을 삭제할까요?",`‘${tab.name}’ 탭과 그 안의 위젯을 삭제합니다.`,()=>{
        const index=tabs.indexOf(tab);
        tabs.splice(index,1);
        back(tabs[Math.min(index,tabs.length-1)]?.id);
      },()=>back(tab.id));
    };
  }
  list.oncontextmenu=event=>{
    const row=rowFor(event);
    if(!row)return;
    event.preventDefault();
    row.querySelector("button").focus();
    showOptions(row,event.clientX,event.clientY);
  };
  list.onclick=event=>{
    const options=event.target.closest('[data-action="tab-options"]');
    if(!options)return;
    const rect=options.getBoundingClientRect();
    showOptions(rowFor(event),rect.left,rect.bottom+4);
  };
  list.onkeydown=event=>{
    if(!event.altKey || !["ArrowUp","ArrowDown"].includes(event.key))return;
    const row=rowFor(event);
    if(!row)return;
    event.preventDefault();
    swap(tabs,tabs.findIndex(tab=>tab.id===row.dataset.managedTab),event.key==="ArrowUp" ? -1 : 1);
    back(row.dataset.managedTab);
  };
  let dragged, target;
  const clearTarget=()=>{if(target)delete target.dataset.dropEdge;target=null;};
  list.ondragstart=event=>{
    dragged=rowFor(event);
    if(!dragged)return;
    event.dataTransfer.setData("text/plain",dragged.dataset.managedTab);
    event.dataTransfer.effectAllowed="move";
    dragged.classList.add("is-dragging");
  };
  list.ondragover=event=>{
    if(!dragged)return;
    const row=rowFor(event);
    if(target!==row)clearTarget();
    if(!row || row===dragged)return;
    event.preventDefault();
    event.dataTransfer.dropEffect="move";
    target=row;
    const rect=row.getBoundingClientRect();
    target.dataset.dropEdge=event.clientY<rect.top+rect.height/2 ? "before" : "after";
  };
  list.ondragleave=event=>{if(!list.contains(event.relatedTarget))clearTarget();};
  list.ondragend=()=>{
    clearTarget();
    dragged?.classList.remove("is-dragging");
    dragged=null;
  };
  list.ondrop=event=>{
    if(!dragged || !target || target!==rowFor(event))return;
    event.preventDefault();
    const from=tabs.findIndex(tab=>tab.id===dragged.dataset.managedTab);
    const [tab]=tabs.splice(from,1);
    const to=tabs.findIndex(page=>page.id===target.dataset.managedTab);
    tabs.splice(to+(target.dataset.dropEdge==="after" ? 1 : 0),0,tab);
    back(tab.id);
  };
  (focusId ? list.querySelector(`[data-managed-tab="${focusId}"] button`) : add)?.focus();
}
function renderPickerResults(query) {
  const search = query.trim().normalize("NFC").toLocaleLowerCase("ko-KR");
  const groups = menu === "all-tabs" ? [["기본 탭",coreTabs],["사용자 탭",userTabs()]] :
    [["",userTabs().filter(([route])=>$(`tab-${route}`).hidden)]];
  const results = groups.map(([label,tabs])=>{
    const matches = tabs.filter(([, ,name,alias=""])=>`${name} ${alias}`.normalize("NFC").toLocaleLowerCase("ko-KR").includes(search));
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
  const available = Object.entries(galleryWidgets).filter(([key])=>key==="note" || !present.has(key));
  modal("위젯 추가",esc(page.name),`${field("위젯 검색",'<input type="search" id="gallery-search" autofocus placeholder="이름 또는 기능 검색">')}
    <div class="gallery-grid" id="gallery-options">${available.map(([key,[symbol,label]])=>
    button(`<span>${label}<small>${widgetDescriptions[key]}</small></span>`,"widget-add",symbol,"gallery-option",
      `data-id="${key}"`)).join("")}</div><p class="muted" id="gallery-empty" hidden>일치하는 위젯이 없습니다.</p>
    <div class="dialog-actions">${button("닫기","close-dialog")}</div>`);
}
function activeWidgetPage() {
  const page=scene==="home" ? {name:"Home",widgets:state.prefs.homeWidgets} : currentPage();
  return page && widgetDraft?.route===scene ? {...page,widgets:widgetDraft.widgets} : page;
}
function editPageWidgets(update) {
  const page = activeWidgetPage();
  if (!page) return;
  update(page.widgets);
  if(!widgetDraft)persist();
  render();
}
function fitWidgets(widgets) {
  return widgets.length<=80 && Object.keys(widgetColumns).every(band=>
    widgetLayout(widgets,band,widgetLayoutWidth(widgets,band===widgetBand()?widgetAreaWidth():band==="wide"?700:400)).size===widgets.length);
}
function editWidgetOptions(id) {
  const widget=activeWidgetPage()?.widgets.find(item=>widgetKey(item)===id);
  if(!widgetDraft || !widget || !Object.hasOwn(widgetOptions,widget.key))return;
  const {key,title,choices,defaultMask}=widgetOptions[widget.key];
  modal(title,"",`<form>
      <div class="fields">${choices.map(([flag,label])=>check(label,`flag-${flag}`,Boolean((widget[key] ?? defaultMask)&flag))).join("")}</div>
      <p class="notice" role="alert" id="widget-option-error" hidden></p>
      <div class="dialog-actions">${button("취소","close-dialog","x")}<button type="submit" class="action-button">저장</button></div>
    </form>`,data=>{
    const mask=choices.reduce((sum,[flag])=>data.has(`flag-${flag}`) ? sum|flag : sum,0);
    if(!mask){
      const error=$("widget-option-error");error.hidden=false;error.textContent="표시할 항목을 한 개 이상 선택하세요.";
      return;
    }
    editPageWidgets(()=>{widget[key]=mask;});
    dialog.close();
  });
}
function proposedWidgetSlot(gesture,dx,dy) {
  const {start,edge,cols,min}=gesture;
  const next={...start};
  if(edge==="move"){
    next.x=clamp(start.x+dx,0,cols-start.w);
    next.y=clamp(start.y+dy,0,maxWidgetRows-start.h);
    return next;
  }
  if(edge.includes("e"))next.w=clamp(start.w+dx,min,cols-start.x);
  if(edge.includes("w")){
    next.x=clamp(start.x+dx,0,start.x+start.w-min);
    next.w=start.x+start.w-next.x;
  }
  const minHeight=widgetRows(widgetMinHeight(gesture.widget,widgetSpanWidth(gesture.width,cols,next.w)),gesture.band);
  const minRows=gesture.widget.key==="audio" ? minHeight : Math.min(minHeight,start.h);
  if(dy && edge.includes("s"))next.h=clamp(start.h+dy,minRows,maxWidgetRows-start.y);
  if(dy && edge.includes("n")){
    next.y=clamp(start.y+dy,0,start.y+start.h-minRows);
    next.h=start.y+start.h-next.y;
  }
  if(next.h!==start.h)next.autoHeight=false;
  else if(next.autoHeight && next.w!==start.w){
    if(!gesture.heights.has(next.w))gesture.heights.set(next.w,
      widgetNaturalSize(gesture.widget,widgetSpanWidth(gesture.width,cols,next.w),gesture.band));
    Object.assign(next,gesture.heights.get(next.w));
  }
  return next;
}
function widgetGestureAt(handle) {
  const tile=handle.closest(".widget-tile"), surface=tile.closest(".widget-surface");
  const {band}=surface.dataset, key=tile.dataset.widgetId;
  const widget=widgetDraft.widgets.find(item=>widgetKey(item)===key);
  const width=Number(surface.dataset.width);
  const layout=widgetLayout(widgetDraft.widgets,band,width), start=layout.get(key);
  const min=widgetMinimumSpan(widget,band,width);
  return {tile,surface,band,key,widget,width,layout,start,current:start,heights:new Map(),
    min,cols:widgetColumns[band],edge:handle.dataset.widgetHandle};
}
function widgetGestureSlots(gesture,next) {
  const {layout,key,edge,start}=gesture;
  const insertingAbove=edge==="move" && next.y<start.y;
  const expandingDown=edge.includes("s") && next.h>start.h;
  const ordered=[...layout].sort((a,b)=>a[1].y-b[1].y);
  if(insertingAbove){
    for(let i=ordered.length-1;i>=0;i--){
      const [id,slot]=ordered[i];
      if(id!==key && slot.y<next.y && overlapsWidget(next,slot))next={...next,y:slot.y};
    }
  }
  const placed=new Map([[key,next]]);
  for(const [id,original] of ordered){
    if(id===key)continue;
    let slot=original;
    let obstacle;
    while((obstacle=[...placed.values()].find(other=>overlapsWidget(slot,other)))){
      if(!insertingAbove && (!expandingDown || original.y<start.y+start.h))return null;
      slot={...slot,y:obstacle.y+obstacle.h};
      if(slot.y+slot.h>maxWidgetRows)return null;
    }
    placed.set(id,slot);
  }
  return placed;
}
function previewWidgetSlots(gesture,layout) {
  const animate=gesture.ghost && !matchMedia("(prefers-reduced-motion: reduce)").matches;
  const previous=gesture.preview ?? gesture.layout;
  const updates=[];
  for(const tile of gesture.surface.querySelectorAll(".widget-tile")){
    const slot=layout.get(tile.dataset.widgetId);
    if(!slot)continue;
    const changed=widgetGridArea(slot)!==widgetGridArea(previous.get(tile.dataset.widgetId));
    if(changed || tile===gesture.tile)updates.push({tile,slot,changed,
      before:animate && tile!==gesture.tile ? tile.getBoundingClientRect() : null});
  }
  for(const {tile,slot,changed} of updates){
    if(changed)tile.style.gridArea=widgetGridArea(slot);
    if(tile===gesture.tile){
      tile.style.blockSize=widgetDisplayHeight(slot);
      tile.dataset.heightMode=slot.autoHeight?"auto":"manual";
    }
  }
  for(const {tile,before} of updates){
    if(!before)continue;
    gesture.slides.get(tile)?.cancel();
    const after=tile.getBoundingClientRect();
    gesture.slides.set(tile,tile.animate([
      {transform:`translate(${before.left-after.left}px,${before.top-after.top}px)`},
      {transform:"translate(0,0)"}
    ],{duration:175,easing:"cubic-bezier(.2,.7,.3,1)"}));
  }
  gesture.preview=layout;
}
function moveWidgetGhost(gesture,event) {
  if(!gesture.ghost){
    if(Math.hypot(event.clientX-gesture.x,event.clientY-gesture.y)<6)return false;
    const ghost=gesture.tile.cloneNode(true);
    ghost.querySelectorAll("[id]").forEach(element=>element.removeAttribute("id"));
    ghost.removeAttribute("id");
    ghost.querySelectorAll(".widget-grab,.widget-resizer,.widget-tile-tools").forEach(element=>element.remove());
    ghost.classList.add("widget-drag-ghost");
    ghost.setAttribute("aria-hidden","true");
    ghost.inert=true;
    const {width,height,left,top}=gesture.grab;
    gesture.offsetX=gesture.x-left;
    gesture.offsetY=gesture.y-top;
    ghost.style.inlineSize=`${width}px`;
    ghost.style.blockSize=`${height}px`;
    ghost.style.transformOrigin=`${gesture.offsetX}px ${gesture.offsetY}px`;
    document.body.append(ghost);
    gesture.ghost=ghost;
    gesture.slides=new Map();
    gesture.tile.classList.add("is-grabbed");
  }
  gesture.ghost.style.transform=`translate(${event.clientX-gesture.offsetX}px,${event.clientY-gesture.offsetY}px) scale(1.025)`;
  return true;
}
function changeWidgetSlot(gesture,dx,dy) {
  const proposed=proposedWidgetSlot(gesture,dx,dy);
  const nextWidth=widgetSpanWidth(gesture.width,gesture.cols,proposed.w);
  const tooShort=gesture.widget.key==="audio" && !proposed.autoHeight && proposed.w!==gesture.start.w &&
    proposed.h<widgetRows(widgetMinHeight(gesture.widget,nextWidth),gesture.band);
  const positions=tooShort || proposed.y<0 || proposed.y+proposed.h>maxWidgetRows ? null : widgetGestureSlots(gesture,proposed);
  const next=positions?.get(gesture.key) ?? proposed;
  const blocked=!positions;
  gesture.surface.classList.toggle("has-collision",blocked);
  gesture.blocked=blocked;
  if(gesture.pointer!==undefined){
    if(!gesture.guide){
      gesture.guide=document.createElement("div");
      gesture.guide.className=gesture.ghost ? "widget-drop-guide is-move" : "widget-drop-guide";
      gesture.guide.setAttribute("role","status");
      gesture.surface.append(gesture.guide);
    }
    const {guide,colStep,rowStep}=gesture;
    guide.classList.toggle("is-blocked",blocked);
    guide.style.insetInlineStart=`${next.x*colStep}px`;
    guide.style.insetBlockStart=`${next.y*rowStep}px`;
    guide.style.inlineSize=`${next.w*colStep-widgetGap}px`;
    guide.style.blockSize=(gesture.ghost && widgetDisplayHeight(next)) || `${next.h*rowStep-widgetRowGap(gesture.band)}px`;
    const reason=tooShort ? "최소 높이 필요" : blocked ? "놓을 수 없는 위치" :
      gesture.edge!=="move" && (next.w===gesture.min && dx!==0 || next.h===widgetRows(widgetMinHeight(gesture.widget,
        widgetSpanWidth(gesture.width,gesture.cols,next.w)),gesture.band) && dy!==0) ? "최소 크기" : "";
    if(guide.textContent!==reason)guide.textContent=reason;
  }
  if(blocked)return;
  gesture.current=next;
  previewWidgetSlots(gesture,positions);
}
function finishWidgetGesture(gesture,apply) {
  gesture.surface.classList.remove("has-collision","is-dragging");
  gesture.guide?.remove();
  gesture.ghost?.remove();
  gesture.ghost=null;
  gesture.tile.classList.remove("is-grabbed");
  gesture.slides?.forEach(animation=>animation.cancel());
  const {start,current}=gesture;
  if(!apply || gesture.blocked){
    previewWidgetSlots(gesture,gesture.layout);
    return;
  }
  if(["x","y","w","h"].every(key=>start[key]===current[key]))return;
  saveWidgetGesture(gesture,widgetDraft.widgets);
  refreshWidgetGrid(gesture.surface);
  [...canvas.querySelectorAll(".widget-tile")].find(tile=>tile.dataset.widgetId===gesture.key)
    ?.querySelector(`[data-widget-handle="${gesture.edge}"]`)?.focus({preventScroll:true});
}
function cancelWidgetGesture() {
  if(!widgetGesture)return;
  const gesture=widgetGesture;
  widgetGesture=null;
  finishWidgetGesture(gesture,false);
  if(canvas.hasPointerCapture(gesture.pointer))canvas.releasePointerCapture(gesture.pointer);
}
function saveWidgetGesture(gesture,widgets) {
  const {widget,band,key,edge,start,cols}=gesture;
  const positions=widgetGestureSlots(gesture,gesture.current);
  if(!positions)return;
  const current=positions.get(key);
  const saved=widget.slots?.[band] ?? current;
  const slot={...saved,autoHeight:current.autoHeight,alignRow:false};
  if(start.w!==current.w)slot.manualWidth=true;
  for(const axis of ["x","y","w","h"]){
    if(start[axis]!==current[axis] && (axis!=="h" || !current.autoHeight))slot[axis]=current[axis];
  }
  slot.x=Math.min(slot.x,cols-slot.w);
  slot.y=Math.min(slot.y,maxWidgetRows-slot.h);
  widget.slots={...widget.slots,[band]:storedWidgetSlot(slot)};
  for(const [id,next] of positions){
    if(id===key || next.y===gesture.layout.get(id).y)continue;
    const follower=widgets.find(item=>widgetKey(item)===id);
    const original=follower.slots?.[band] ?? next;
    follower.slots={...follower.slots,[band]:storedWidgetSlot({...original,y:next.y,h:Math.min(original.h,maxWidgetRows-next.y)})};
  }
  if(edge!=="move" && current.h<start.h && current.y+current.h<start.y+start.h){
    const positions=new Map(gesture.layout);
    positions.set(key,current);
    for(const [id,slot] of [...positions].sort((a,b)=>a[1].y-b[1].y)){
      if(id===key || slot.y<start.y+start.h || slot.x>=start.x+start.w || slot.x+slot.w<=start.x)continue;
      const above=[...positions.values()].filter(other=>other.y+other.h<=slot.y &&
        other.x<slot.x+slot.w && slot.x<other.x+other.w);
      const y=Math.max(start.y,...above.map(other=>other.y+other.h));
      if(y===slot.y)continue;
      const next={...slot,y};
      positions.set(id,next);
      const raised=widgets.find(item=>widgetKey(item)===id)?.slots?.[band];
      if(raised && next.y+raised.h<=maxWidgetRows)raised.y=next.y;
    }
  }
}
function showSettingsHub() {
  const sections=[["달력 설정","보기, 글꼴, 색상과 배경","calendar","calendar"],
    ["Deck 설정","실행 버튼, 아이콘 및 순서","deck","edit"],["데이터","백업, 다른 PC에서 가져오기 및 복원","data","database"]];
  modal("설정","",`<div class="settings-hub">
    <div class="card setting-link theme-setting">${mark("tune")}<div><b>화면 테마</b></div>
      <div class="segment theme-picker" role="group" aria-label="화면 테마">${Object.entries(themes).map(([key,label])=>
        button(label,"choose-theme",null,"",`data-theme-choice="${key}" aria-pressed="${state.prefs.theme===key}"`)).join("")}</div></div>
    ${sections.map(([title,detail,tab,glyph])=>
    button(`${mark(glyph)}<span class="setting-copy"><b>${title}</b><small>${detail}</small></span>${icon("right")}`,"hub-section",null,"card setting-link setting-nav-row",`data-tab="${tab}"`)).join("")}
    ${button(`${mark("sun")}<span class="setting-copy"><b>밝기 단축키</b><small>대상 화면과 올리기·내리기 키 설정</small></span>${icon("right")}`,"brightness-shortcuts",null,"card setting-link setting-nav-row")}
    <div class="card setting-link">${mark("monitor")}<div><b>Windows 로그인 시 시작</b><small>로그인 후 DayBox 자동 실행 · 시연</small></div>
    ${button('<span aria-hidden="true"></span>',"startup-demo",null,"setting-switch",`role="switch" aria-checked="${!!state.prefs.startup}" aria-label="Windows 로그인 시 시작"`)}</div>
    ${button(`${mark("info")}<span class="setting-copy"><b>About DayBox</b><small>Version, developer, and license</small></span>${icon("right")}`,"about-daybox",null,"card setting-link setting-nav-row")}</div>
    <div class="dialog-actions">${button("완료","close-dialog","check","action-button")}</div>`);
}
const aboutVersion = "1.0.2";

function showUpdatePreview() {
  modal(`${mark("reset")}업데이트가 있습니다`, "", `<div class="update-offer">
    <strong>DayBox 1.0.4로 업데이트할까요?</strong>
    <p>업데이트가 끝나면 DayBox가 다시 시작됩니다.</p>
    <div class="dialog-actions">${button("나중에", "close-dialog", "x", "quiet-button", "autofocus")}
    ${button(`${icon("check")}<span class="update-spinner" role="status" aria-label="업데이트 중" hidden></span>업데이트`, "preview-update", null, "action-button")}</div></div>`, undefined,
    () => { if (dialog.querySelector(".update-spinner").hidden) dialog.close(); });
}

function showAboutDayBox() {
  const repository = "https://github.com/ghminx/DayBox";
  modal("About DayBox", "Windows desktop dashboard", `<dl class="card about-details">
    <div><dt>Version</dt><dd>${aboutVersion}</dd></div>
    <div><dt>Developer</dt><dd>ghmin</dd></div>
    <div><dt>App License</dt><dd>MIT License</dd></div>
    </dl><div class="about-links">
    <a class="quiet-button" href="${repository}" target="_blank" rel="noopener">${icon("external")}GitHub</a>
    <a class="quiet-button" href="${repository}/releases" target="_blank" rel="noopener">${icon("external")}Releases</a>
    <a class="quiet-button" href="../LICENSE.txt" target="_blank" rel="noopener">${icon("external")}View License</a>
    <a class="quiet-button" href="../docs/third-party-notices.txt" target="_blank" rel="noopener">${icon("external")}Third-Party Notices</a>
    </div>`, undefined, () => {
      showSettingsHub();
      dialog.querySelector('[data-action="about-daybox"]').focus();
    }, "Close");
  dialog.querySelector(".dialog-content").lang = "en";
}

const actions={
  "preview-update":()=>{
    dialog.querySelector('[data-action="preview-update"] svg').setAttribute("hidden", "");
    dialog.querySelector(".update-spinner").hidden = false;
    dialog.querySelectorAll("button").forEach(control => { control.disabled = true; });
    setTimeout(() => dialog.close(), 2500);
  },
  "ha-connect":()=>showHaConnection(),
  "ha-install-server":showHaServerSetup,
  "ha-connect-installed":()=>showHaConnection("stopped"),
  "ha-connect-multiple":()=>showHaConnection("multiple"),
  "ha-start-uncertain":()=>showHaConnection("uncertain"),
  "ha-connect-local":()=>showHaConnection("running"),
  "ha-demo-startup":()=>{
    haDemoOffline = false;
    dialog.close();
    render();
    notice(state.prefs.haDemoBluetoothBridge ? "Home Assistant와 미니빅 브리지가 시작됐습니다." : "Home Assistant가 시작됐습니다.");
  },
  "ha-token-help":()=>modal("토큰 발급","Home Assistant 화면 시연",`<p class="muted">프로필 → 보안 → 장기 액세스 토큰에서 토큰을 만들고 복사하세요.</p>
    <div class="dialog-actions">${button("DayBox로 돌아가기","ha-connect-local")}</div>`,undefined,()=>showHaConnection("running")),
  "ha-device-add":()=>showHaDevices(),
  "ha-device-refresh":()=>showHaDevices(new FormData(dialog.querySelector("form")).getAll("device")),
  "ha-new-device":()=>{
    haDeviceDraft = new FormData(dialog.querySelector("form")).getAll("device");
    showHaRegistrationOptions();
  },
  "ha-device-return":()=>showHaDevices(haDeviceDraft),
  "ha-device-toggle":(_,control)=>{
    const group = control.closest("[data-ha-device-group]");
    const expanded = control.getAttribute("aria-expanded") === "true";
    group.dataset.open = String(!expanded);
    group.dataset.closedFor = expanded ? dialog.querySelector("#ha-device-search").value.trim().toLowerCase() : "";
    filterHaDeviceRows();
  },
  "ha-tile-layout":showHaLayout,
  "ha-layout-move":({id,choice})=>{
    const ids=haLayoutDraft.ids, from=ids.indexOf(id), to=from+Number(choice);
    if(from<0 || to<0 || to>=ids.length)return;
    ids.splice(to,0,ids.splice(from,1)[0]);
    renderHaLayout();
  },
  "ha-link-device":showHaLinkPage,
  "ha-link-add":()=>modal("기기 추가","Home Assistant 브라우저 화면 시연",`<p class="muted">Home Assistant에서 제조사나 연결 방식을 검색해 기기를 등록하세요.</p>
    <div class="dialog-actions">${button("DayBox로 돌아가기","ha-device-return")}</div>`,undefined,()=>showHaDevices(haDeviceDraft)),
  "ha-local-setup":()=>showHaLocalThings(),
  "ha-local-install":showHaLocalThingsInstall,
  "ha-local-installed":()=>{
    state.prefs.haDemoLocalThingsInstalled = true;
    persist();
    showHaLocalThings("설치가 완료됐습니다. 가전 등록을 진행하세요.");
  },
  "ha-local-register":showHaLocalThingsRegistration,
  "ha-minibig-setup":()=>showHaMiniBig(),
  "ha-minibig-install":showHaMiniBigInstall,
  "ha-minibig-installed":()=>{
    state.prefs.haDemoMiniBigInstalled = true;
    persist();
    showHaMiniBig("설치가 완료됐습니다. 기기 등록을 진행하세요.");
  },
  "ha-minibig-bridge-install":()=>{
    state.prefs.haDemoBluetoothBridge = true;
    persist();
    showHaMiniBig("브리지를 설치했습니다. 이제 Home Assistant에서 ESPHome으로 등록하세요.");
  },
  "ha-minibig-bridge-key":()=>showHaMiniBig("예시 암호화 키 복사"),
  "ha-minibig-esphome":()=>showHaMiniBig("Home Assistant의 ESPHome 등록 화면 열기"),
  "ha-minibig-register":showHaMiniBigRegistration,
  "ha-minibig-registered":()=>{
    state.prefs.haDemoMiniBigRegistered = true;
    persist();
    showHaMiniBig("푸시미니가 등록됐습니다. 기기 목록을 갱신하세요.");
  },
  "ha-toggle":({id})=>{
    const device = haDemoDevices.find(item=>item.id===id);
    if(device.kind==="light" || device.kind==="climate") device.on = !device.on;
    else device.value = !device.value;
    render();
  },
  "ha-temperature":({id,choice})=>{
    const device = haDemoDevices.find(item=>item.id===id);
    device.value = clamp(device.value+Number(choice),16,30);
    render();
  },
  preset:({mode})=>{presetMode=mode;rect=preset(mode);updateGeometry();notice(mode==="wide"?"넓은 패널로 전환했습니다.":"좁은 패널로 전환했습니다.");},
  "desktop-icon":({name},element)=>{stage.querySelectorAll(".desktop-shortcuts button").forEach(button=>button.classList.toggle("selected",button===element));$("stage-status").textContent=`${name} 선택 · 바탕화면 시연`;},
  menu:()=>{menu=menu?"":"panel";renderHead();},
  tray:(_,trigger)=>{if(!editing)showTrayMenu(trigger);},
  "launch-daybox":()=>{
    if(!appExited && !hiddenPanel)return;
    const started=appExited;
    hiddenPanel=false;appExited=false;render();
    notice(started?"DayBox를 다시 실행했습니다 · 시연":"패널을 표시했습니다.");
  },
  "tray-reconnect":()=>notice("DayBox를 바탕화면에 다시 연결했습니다 · 시연"),
  "tray-settings":()=>{actions["launch-daybox"]();showSettingsHub();},
  "tray-quit":()=>{
    if(scene==="settings" || scene==="data")navigate("home");
    widgetDraft=null;deckDraft=null;prefsDraft=null;menu="";
    appExited=true;render();
    stage.querySelector('[data-action="launch-daybox"]').focus({preventScroll:true});
    notice("DayBox를 종료했습니다 · 시연");
  },
  hide:()=>{hiddenPanel=true;menu="";render();notice("패널을 숨겼습니다. 작업 표시줄의 DayBox 아이콘을 누르면 복원됩니다.");},
  settings:showSettingsHub,
  "about-daybox":showAboutDayBox,
  "choose-theme":({themeChoice},control)=>{
    state.prefs.theme=themeChoice;
    if(prefsDraft)prefsDraft.theme=themeChoice;
    persist();
    render();
    for(const option of control.parentElement.querySelectorAll("button")) {
      option.setAttribute("aria-pressed",String(option===control));
    }
  },
  "reset-calendar-colors":()=>{
    Object.assign(prefsDraft,{bg:null,dateColor:null,textColor:null});
    render();
  },
  "startup-demo":(_,control)=>{
    state.prefs.startup=!state.prefs.startup;
    persist();
    control.setAttribute("aria-checked",String(state.prefs.startup));
  },
  "hub-section":({tab})=>{dialog.close();actions["settings-tab"]({tab});},
  "choice-open":(_,control)=>openChoice(control),
  "choice-select":({value},control)=>{
    const field=control.closest(".choice-field");
    applyChoice(field,value);
    closeChoices();
    field.querySelector(".choice-trigger").focus({preventScroll:true});
  },
  "layout-start":()=>navigate("layout"),
  "layout-cancel":()=>finishLayout(false),
  "layout-apply":()=>finishLayout(true),
  "layout-reset":()=>{restoreLayout(null);menu="";persist();render();notice("기본 위치와 크기로 돌아갔습니다.");},
  "tab-manage":()=>{
    if(menu){menu="";renderHead();$("tab-manage-trigger").focus();}
    showTabManager(state.pages.map(page=>({...page})));
  },
  "tab-picker":({scope})=>{
    if(menu === "tabs") {closeTabPicker();return;}
    menu = scope === "all" ? "all-tabs" : "tabs";
    renderHead();
    $("tab-search").focus();
  },
  "tab-switch":({tab})=>switchPickedTab(tab),
  "tab-rename":({tab})=>{
    const page=currentPage(tab);
    if(!page)return;
    if($("widget-context").matches(":popover-open"))$("widget-context").hidePopover();
    editTab(page);
  },
  "wol-settings":()=>wolSettings(),
  "wol-edit":({index})=>editWolPc(index===undefined ? -1 : Number(index)),
  "wol-mac":()=>{
    $("wol-adapters").hidden=false;
    $("wol-form").elements.adapter.focus();
  },
  "wol-wake":({index})=>{
    const pc=state.prefs.wolTargets?.[Number(index)];
    if(!pc)return;
    wolMessages.set(pc.mac,"켜기 신호 보냄 · 시연");
    render();
    if(pc.mac===demoEthernet[1][1])setTimeout(()=>{
      if(!wolMessages.has(pc.mac) || !state.prefs.wolTargets?.some(target=>target.mac===pc.mac))return;
      wolMessages.set(pc.mac,"온라인 · 시연");
      if(canvas.querySelector(".wol-card"))render();
    },700);
  },
  "widget-gallery":()=>{const page=activeWidgetPage();if(page)showGallery(page);},
  "media-toggle":()=>setMediaDemoState(mediaDemoState==="playing"?"paused":"playing"),
  "media-previous":()=>moveMediaTrack(-1),
  "media-next":()=>moveMediaTrack(1),
  "brightness-shortcuts":showBrightnessShortcuts,
  "brightness-refresh":()=>{
    const available=brightnessDisplays.some(display=>display.level!==null);
    brightnessDisplays=available ? [] : lastSupportedBrightnessDisplays;
    render();
    notice(available ? "시연용 화면 밝기를 잠시 읽을 수 없습니다." : "시연용 화면 밝기를 다시 확인했습니다.");
  },
  "battery-refresh":()=>{
    keyboardBatteryDemoStale = !keyboardBatteryDemoStale;
    render();
    notice(keyboardBatteryDemoStale ? "키보드 응답이 없어 마지막 잔량을 표시합니다." : "키보드 배터리 잔량을 다시 확인했습니다.");
  },
  "brightness-key-clear":({index})=>{
    const input=dialog.querySelector(`[data-brightness-key="${index}"]`);
    input.value=input.dataset.keyValue="";input.focus();
  },
  "process-sort":({metric},control)=>{
    processSort=metric;
    const card=control.closest(".process-card");
    for(const column of card.querySelectorAll("[data-process-column]")) {
      if(column.dataset.processColumn===metric)column.setAttribute("aria-sort","descending");
      else column.removeAttribute("aria-sort");
    }
    card.querySelector("tbody").innerHTML=processRows(runningProcessApps());
  },
  "process-clear":(_,control)=>{
    const field=control.closest(".process-search").querySelector("input");
    field.value="";
    field.dispatchEvent(new Event("input",{bubbles:true}));
    field.focus();
  },
  "process-expand":({app},control)=>{
    if(!expandedProcesses.delete(app)) expandedProcesses.add(app);
    const body=control.closest("tbody");
    body.innerHTML=processRows(runningProcessApps());
    [...body.querySelectorAll("[data-action=process-expand]")].find(row=>row.dataset.app===app)?.focus({preventScroll:true});
  },
  "process-menu":(target,control)=>{
    const selection=processSelection(target);
    if(selection?.entries.length && !selection.protected)showProcessMenu(selection,control);
  },
  "process-close":target=>{
    closeProcessMenu();
    changeProcessDemo(processSelection(target),false);
  },
  "process-end":target=>{
    closeProcessMenu();
    const selection=processSelection(target);
    if(!selection?.entries.length || selection.protected)return;
    modal("작업 끝내기",esc(selection.name),`<form><p>프로세스 ${selection.entries.length}개를 끝낼까요? 저장하지 않은 작업이 사라질 수 있습니다.</p>
      <div class="dialog-actions">${button("취소","close-dialog",null,"quiet-button","autofocus")}<button type="submit" class="danger-button">작업 끝내기</button></div></form>`,()=>{
        dialog.close();
        changeProcessDemo(selection,true);
      });
  },
  "widget-add":({id:key})=>{
    const page=activeWidgetPage();
    if(!page || (key!=="note" && page.widgets.some(widget=>widget.key===key)))return;
    const widget={key,span:1,...(key==="note"?{id:id(),text:""}:{})};
    if(!fitWidgets([...page.widgets,widget])){notice("넓은 배치 또는 좁은 배치에 공간이 부족합니다.","error");return;}
    if(!widgetDraft)widgetDraft={route:scene,widgets:clone(page.widgets)};
    widgetDraft.widgets.push(widget);
    dialog.close();
    render();
    const tile=[...canvas.querySelectorAll(".widget-tile")].find(entry=>entry.dataset.widgetId===widgetKey(widget));
    tile?.querySelector(".widget-grab").focus();
  },
  "widget-layout":()=>{const page=activeWidgetPage();if(page){widgetDraft={route:scene,widgets:clone(page.widgets)};render();}},
  "widget-apply":()=>{
    const widgets=widgetDraft?.widgets;
    if(!widgets)return;
    if(!fitWidgets(widgets)){notice("넓은 배치 또는 좁은 배치에 공간이 부족합니다.","error");return;}
    widgetDraft=null;editPageWidgets(target=>target.splice(0,target.length,...widgets));notice("위젯 배치를 적용했습니다.");
  },
  "widget-cancel":()=>{widgetDraft=null;render();notice("위젯 배치 변경을 취소했습니다.");},
  "widget-tidy":()=>{
    if(!widgetDraft)return;
    const {widgets}=widgetDraft, band=widgetBand(), width=widgetLayoutWidth(widgets,widgetAreaWidth());
    const layout=widgetLayout(widgets,band,width);
    const packed=layout.size===widgets.length ? recommendWidgetLayout(widgets,layout,band,width) : null;
    if(!packed)return notice("위젯을 정렬할 공간이 부족합니다.","error");
    for(const widget of widgets)widget.slots={...widget.slots,[band]:storedWidgetSlot(packed.get(widgetKey(widget)))};
    refreshWidgetGrid();
    canvas.scrollTop=0;
    notice("추천 배치를 미리 표시했습니다. 적용을 누르면 저장됩니다.");
  },
  "widget-auto-height":({id})=>{
    const band=widgetBand(), widget=widgetDraft?.widgets.find(item=>widgetKey(item)===id);
    if(!widget?.slots?.[band])return;
    widget.slots[band]=storedWidgetSlot({...widget.slots[band],autoHeight:true,manualWidth:false});
    refreshWidgetGrid();
    [...canvas.querySelectorAll(".widget-tile")].find(tile=>tile.dataset.widgetId===id)
      ?.querySelector(".widget-grab")?.focus({preventScroll:true});
  },
  "widget-options":({id})=>editWidgetOptions(id),
  "page-widget-remove":({id})=>{
    const widget=activeWidgetPage()?.widgets.find(item=>widgetKey(item)===id);
    if(!widget)return;
    const remove=()=>editPageWidgets(widgets=>widgets.splice(widgets.indexOf(widget),1));
    if(widget.key==="note")confirmDelete("스티커 메모를 삭제할까요?","스티커 메모",()=>{remove();dialog.close();});
    else remove();
  },
  "calendar-view":({view})=>{state.prefs.view=view;persist();render();},
  "calendar-prev":()=>changeCalendar(-1),
  "calendar-next":()=>changeCalendar(1),
  "calendar-today":()=>{calendarCursor=demoDate;selectedDay=demoDate;render();},
  "calendar-search":searchCalendar,
  "calendar-search-select":({id,date})=>selectCalendarSearchResult(id,date),
  "day-list":({date})=>openDay(date,date===selectedDay ? calendarSearchMatch : null),
  "event-new":({date})=>editEvent(date),
  "event-edit":({id,agendaDate})=>{const event=findEvent(id);if(event)editEvent(agendaDate,event);},
  "event-remove":({id,agendaDate,fromList})=>{const event=findEvent(id);if(event)confirmDelete(event.repeatMonthly?"반복 일정 전체를 삭제할까요?":"일정을 삭제할까요?",event.title,()=>{
    state.events=state.events.filter(item=>item.id!==id);
    saveEvent("일정을 삭제했습니다.",agendaDate);
  },()=>fromList?openDay(agendaDate,id):editEvent(agendaDate,event));},
  launch:({id},control)=>launch(findDeck(id),control),
  "deck-open-app":({id,choice})=>{
    $("deck-launch-menu").hidePopover();
    launch(findDeck(id),null,choice);
    [...canvas.querySelectorAll('[data-action="launch"]')].find(tile=>tile.dataset.id===id)?.focus();
  },
  "deck-apply":()=>{state.deck=deckDraft.items;state.prefs.cols=deckDraft.cols;persist();navigate("deck");notice("Deck 변경을 적용했습니다.");},
  "deck-cancel":()=>{navigate("deck");notice("Deck 변경을 취소했습니다.");},
  "deck-new":()=>editDeckItem(),
  "deck-item":({id})=>editDeckItem(findDeck(id)),
  "deck-remove":({id})=>{
    const items=deckDraft.items,index=items.findIndex(item=>item.id===id);
    if(index<0)return;
    items.splice(index,1);
    if(deckFeedback?.id===id)deckFeedback=null;
    render();
    const next=items[Math.min(index,items.length-1)];
    if(next)focusDeckTile(next.id);
    else canvas.querySelector('[data-action="deck-new"]').focus();
  },
  "open-deck-target":openDeckTargetPicker,
  "close-deck-target":()=>$("deck-target-picker").close(),
  "open-deck-color":openDeckColorPicker,
  "close-deck-color":()=>$("deck-color-picker").close(),
  "select-deck-target":({targetIndex})=>selectDeckTarget(Number(targetIndex)),
  "browse-deck-app":()=>$("deck-native-app").click(),
  "choose-icon":({choice})=>{const form=$("deck-form");form.elements.icon.value=choice;form.elements.autoIcon.value="false";delete form.elements.icon.dataset.suggested;form.elements.image.value="";$("deck-image").value="";updateTilePreview();},
  "program-icon-auto":()=>{const form=$("deck-form");form.elements.autoIcon.value="true";form.elements.icon.value=deckKinds.app[1];form.elements.image.value="";$("deck-image").value="";updateTilePreview();},
  "choose-color":({choice})=>{
    const hex=$("deck-form").elements.color;
    hex.value=choice;
    hex.dispatchEvent(new Event("input",{bubbles:true}));
  },
  "clear-icon-image":()=>{$("deck-form").elements.image.value="";$("deck-image").value="";updateTilePreview();},
  "target-add":()=>{const rows=$("target-rows");if(rows.children.length<50)rows.insertAdjacentHTML("beforeend",projectRow());},
  "target-up":(_,control)=>{const row=control.closest(".project-row");row.previousElementSibling?.before(row);},
  "target-down":(_,control)=>{const row=control.closest(".project-row");row.nextElementSibling?.after(row);},
  "target-remove":(_,control)=>control.closest(".project-row").remove(),
  "agent-refresh":()=>{agentDemoReadAt=new Date();notice("사용량을 새로고침했습니다 · 시연");render();},
  "weather-refresh":()=>{
    if(weatherLocationAllowed){void weatherSource.refresh();return;}
    modal("현재 위치 사용","",`<p class="dialog-note">위치를 허용하면 주변 예보를 표시합니다. Open-Meteo에는 소수점 두 자리로 줄인 좌표를 보냅니다.</p>
      <div class="dialog-actions">${button("취소","close-dialog","x")}${button("위치 사용","weather-location","locate","action-button")}</div>`);
  },
  "weather-location":async()=>{
    dialog.close();
    await weatherSource.refresh();
    const {live,status}=weatherSource.view;
    if(!live && status!=="forecast-error")return;
    weatherLocationAllowed=true;
    try{localStorage.setItem(weatherConsentKey,"1");}catch{ /* 현재 브라우저 세션의 동의 유지 */ }
    updateWeatherCard(canvas.querySelector(".weather-card"));
  },
  session:({tool,name,desktopError})=>{
    if(desktopError){
      modal("Codex Desktop을 열 수 없습니다",esc(name),`<p class="dialog-note">Windows에서 링크를 실행할 수 없습니다. (시연)</p>
        <div class="dialog-actions">${button("닫기","close-dialog")}${button("터미널에서 열기","session-terminal","terminal","action-button",`data-name="${esc(name)}"`)}</div>`);
      return;
    }
    notice(`${name} · ${tool==="Codex" ? "Codex Desktop" : "터미널"}에서 열기 (시연)`);
  },
  "session-menu":({name},control)=>{
    const rect=control.getBoundingClientRect();
    widgetActionMenu(button("터미널에서 열기","session-terminal","terminal","process-menu-item",`data-name="${esc(name)}"`),rect.left,rect.bottom+4);
  },
  "session-terminal":({name})=>{
    if($("widget-context").matches(":popover-open"))$("widget-context").hidePopover();
    if(dialog.open)dialog.close();
    notice(`${name} · 터미널에서 열기 (시연)`);
  },
  "settings-tab":({tab})=>{
    if(scene==="settings" && settingsTab===tab)return;
    deckDraft=null;
    if(tab==="data")navigate("data");
    else{settingsTab=tab;navigate("settings");canvas.scrollTop=0;}
  },
  "settings-apply":()=>{state.prefs={...prefsDraft,homeWidgets:state.prefs.homeWidgets,cols:state.prefs.cols,startup:state.prefs.startup,theme:state.prefs.theme};persist();navigate("calendar");notice("표시 설정을 저장했습니다.");},
  "settings-cancel":()=>{navigate("calendar");notice("설정 변경을 취소했습니다.");},
  "backup-export":({full})=>exportBackup(full==="true"),
  "backup-import":({full})=>{
    const input=$("file-input");
    input.dataset.full=full==="true";
    input.accept=full==="true"?".daybox-demo,.json":".daybox-schedules-demo,.daybox-demo,.json";
    input.value="";input.click();
  },
  "sample-backup":({full})=>full==="true" ? offerRestore(demoBackup(),"DayBox-예제.daybox-demo",false) :
    offerRestore(scheduleTransfer(demoBackup()),"DayBox-예제.daybox-schedules-demo",true),
  "bad-backup":()=>dataStatus("백업을 읽을 수 없습니다. 손상된 파일입니다. 현재 데이터를 유지했습니다.","error"),
  "startup-recovery":({choice})=>startupRecovery(choice),
  "startup-backups":()=>modal("복구할 백업 선택","시연용 백업",`<div class="gallery-grid">
    ${button("DayBox-자동백업.daybox","startup-recovery","database","gallery-option",'data-choice="sample"')}
    ${button("DayBox-손상된-백업.daybox","startup-recovery","info","gallery-option",'data-choice="invalid"')}
    </div><div class="dialog-actions">${button("뒤로","startup-recovery","left")}</div>`),
  "restore-undo":()=>undoRestore(),
  "close-dialog":()=>modalBack ? modalBack() : dialog.close(),
  reset:()=>modal("시연을 초기화할까요?","추가한 일정, 버튼, 표시 설정을 시연 시작 상태로 되돌립니다.",`<form><div class="dialog-actions">${button("취소","close-dialog")}<button class="action-button" type="submit">초기화</button></div></form>`,()=>{
    state=defaults();demoRunningApps.clear();initialRunningApps.forEach(key=>demoRunningApps.add(key));restoreLayout(null);editing=false;beforeEdit=null;deckFeedback=null;dataFeedback=null;rollbackSnapshot=null;
    expandedProcesses.clear();endedProcesses.clear();clearTimeout(processMessageTimer);processMessage="";processSort="cpu";processQuery="";
    brightnessDisplays=clone(brightnessExamples);
    mediaDemoState="paused";
    mediaTrackIndex=0;mediaElapsed=84;
    selectedDay=demoDate;calendarCursor=demoDate;volume=42;mute=false;playing=false;
    lastSavedContents = backupContents();
    persist();dialog.close();navigate("home");notice("시연 데이터를 초기화했습니다.");
  })
};

document.addEventListener("click",event=>{
  if(activeNote){
    const format=event.target.closest("[data-note-format]");
    if(format && activeNote.toolbar.contains(format)){
      activeNote.body.focus();
      document.execCommand(format.dataset.noteFormat);
      return;
    }
    if(!activeNote.card.contains(event.target))finishNoteEdit();
  }
  if(noteGridRefreshPending)requestAnimationFrame(refreshAfterNoteEdit);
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
  if(control && control.dataset.action!=="tray" && $("tray-menu").matches(":popover-open"))$("tray-menu").hidePopover();
  if ((menu === "tabs" || menu === "all-tabs") && !event.target.closest("#tab-picker, #tab-overflow")) {
    const toggle = menu === "all-tabs" && control?.id === "panel-menu-trigger";
    if(toggle){closeTabPicker();return;}
    closeTabPicker(false);
  }
  if(control && Object.hasOwn(actions,control.dataset.action)){actions[control.dataset.action](control.dataset,control);return;}
  if(menu && !event.target.closest(".panel-menu")){menu="";renderHead();}
});
document.addEventListener("pointerdown",event=>{
  if(!event.target.closest("#deck-context"))closeDeckMenu();
  closeChoices(event.target.closest(".choice-field"));
});
document.addEventListener("focusin",event=>{
  if(event.target.matches("[data-note-body]"))beginNoteEdit(event.target);
  closeChoices(event.target.closest(".choice-field"));
  if(!event.target.closest("#deck-context"))closeDeckMenu();
});
document.addEventListener("focusout",event=>{
  if(activeNote && event.target.closest(".note-card")===activeNote.card &&
    event.relatedTarget!==activeNote.body && !activeNote.toolbar.contains(event.relatedTarget))finishNoteEdit();
});
canvas.addEventListener("mousedown",event=>{
  if(event.target.closest("[data-note-format]"))event.preventDefault();
});
canvas.addEventListener("paste",event=>{
  if(!event.target.closest("[data-note-body]"))return;
  event.preventDefault();
  document.execCommand("insertText",false,event.clipboardData.getData("text/plain"));
});
let draggedEvent=null;
function clearEventDrop(){
  canvas.querySelector(".cal-drop")?.classList.remove("cal-drop");
}
canvas.addEventListener("dragstart",e=>{
  const chip=e.target.closest(".cal-event[draggable]");
  if(!chip)return;
  const from=chip.closest(".cal-cell").dataset.date;
  const occurrence=eventsFor(from).find(item=>item.id===chip.dataset.id && item.date===chip.dataset.start);
  if(!occurrence)return;
  draggedEvent={from,occurrence};
  e.dataTransfer.effectAllowed="copyMove";
  e.dataTransfer.setData("application/x-daybox-event","calendar");
});
canvas.addEventListener("dragover",e=>{
  if(!draggedEvent)return;
  clearEventDrop();
  const cell=e.target.closest(".cal-cell[data-date]");
  if(!cell || cell.dataset.date===draggedEvent.from)return;
  e.preventDefault();
  e.dataTransfer.dropEffect=e.ctrlKey?"copy":"move";
  cell.classList.add("cal-drop");
});
canvas.addEventListener("dragleave",e=>{if(!canvas.contains(e.relatedTarget))clearEventDrop();});
canvas.addEventListener("dragend",()=>{draggedEvent=null;clearEventDrop();});
canvas.addEventListener("drop",e=>{
  if(!draggedEvent)return;
  e.preventDefault();
  const {from,occurrence}=draggedEvent;
  draggedEvent=null;
  clearEventDrop();
  const to=e.target.closest(".cal-cell[data-date]")?.dataset.date;
  if(!to || to===from)return;
  const source=findEvent(occurrence.id);
  const next=shiftedCalendarEvent(source,occurrence,from,to,e.ctrlKey);
  if(!next)return notice("이동하면 선택한 날짜에 일정이 표시되지 않습니다.");
  if(next.repeatMonthly && !confirm("반복 일정 전체를 이동할까요?"))return;
  if(e.ctrlKey)state.events.push(next);
  else state.events[state.events.indexOf(source)]=next;
  selectedDay=to;
  calendarSearchMatch=null;
  saveEvent(e.ctrlKey?"일정을 복사했습니다.":"일정을 이동했습니다.");
});

canvas.addEventListener("drop",event=>{
  if(event.target.closest("[data-note-body]"))event.preventDefault();
});
document.addEventListener("keyup",refreshAfterNoteEdit);
window.addEventListener("blur",()=>{finishNoteEdit();refreshAfterNoteEdit();});
window.addEventListener("pagehide",finishNoteEdit);
document.addEventListener("input",event=>{
  if(activeNote?.body===event.target){
    const {body,card}=activeNote;
    const {text,format}=readNote(body);
    activeNote.dirty=true;
    body.dataset.empty=String(!text && !format);
    const invalid=text.length>noteLengthLimit;
    body.setAttribute("aria-invalid",String(invalid));
    card.querySelector(".note-error").hidden=!invalid;
    return;
  }
  if(event.target.matches("[data-process-search]")){
    processQuery=event.target.value;
    const card=event.target.closest(".process-card");
    closeProcessMenu();
    card.querySelector("[data-action=process-clear]").hidden=!processQuery;
    card.querySelector("tbody").innerHTML=processRows(runningProcessApps());
    card.querySelector(".process-list").scrollTop=0;
    return;
  }
  if(event.target.matches("#wol-form [name=adapter]") && event.target.value)
    $("wol-form").elements.mac.value=event.target.value;
  if(event.target.dataset.haOption){
    haDemoDevices.find(item=>item.id===event.target.dataset.haOption).value = event.target.value;
    return;
  }
  if(event.target.dataset.haSeparateChoice){
    const id = event.target.dataset.haSeparateChoice;
    haLayoutDraft.separateChoices = haLayoutDraft.separateChoices.filter(item=>item!==id);
    if(event.target.checked) haLayoutDraft.separateChoices.push(id);
    renderHaLayout();
    dialog.querySelector(`[data-ha-separate-choice="${id}"]`).focus();
    return;
  }
  if(event.target.dataset.haRowInput){
    const id=event.target.dataset.haRowInput;
    haLayoutDraft.rowStarts=haLayoutDraft.rowStarts.filter(item=>item!==id);
    if(event.target.checked)haLayoutDraft.rowStarts.push(id);
    renderHaLayout();
    return;
  }
  if(event.target.dataset.haSpanInput){
    haLayoutDraft.spans[event.target.dataset.haSpanInput]=Number(event.target.value);
    renderHaLayout();
    return;
  }
  if(event.target.dataset.haClimateDisplay){
    const id = event.target.dataset.haClimateDisplay;
    const {ids,climateDisplay} = haLayoutDraft;
    const value = event.target.value;
    const readings = haDemoDevices.find(device=>device.climateId===id).id;
    const index = ids.indexOf(readings);
    climateDisplay[id] = value;
    if(value==="separate" && index<0) ids.splice(ids.indexOf(id)+1,0,readings);
    else if(value!=="separate" && index>=0) ids.splice(index,1);
    renderHaLayout();
    dialog.querySelector(`[data-ha-climate-display="${id}"]`).focus();
    return;
  }
  if(event.target.dataset.haMode || event.target.dataset.haFan){
    const id = event.target.dataset.haMode || event.target.dataset.haFan;
    const device = haDemoDevices.find(item=>item.id===id);
    device[event.target.dataset.haMode ? "mode" : "fan"] = event.target.value;
    return;
  }
  if(event.target.id==="ha-device-search" || event.target.id==="ha-device-show-system"){
    filterHaDeviceRows();
    return;
  }
  if(event.target.dataset.haBrightness){
    const device = haDemoDevices.find(item=>item.id===event.target.dataset.haBrightness);
    device.value = Number(event.target.value);
    event.target.closest("label").querySelector("output").textContent = `${device.value}%`;
    return;
  }
  if(event.target.matches(".media-seek")){
    const text=mediaTimestamp(Number(event.target.value));
    event.target.setAttribute("aria-valuetext",text);
    event.target.closest(".media-timeline").querySelector("span").textContent=text;
    return;
  }
  if(event.target.dataset.brightnessDisplay){
    const display=brightnessDisplays.find(item=>item.id===event.target.dataset.brightnessDisplay);
    display.level=Number(event.target.value);
    event.target.closest(".brightness-display").querySelector("output").textContent=`${display.level}%`;
  }
  if(event.target.id==="tab-search")renderPickerResults(event.target.value);
  if(event.target.matches(".hex-swatch")){
    const hex=event.target.nextElementSibling;
    hex.value=event.target.value;
    hex.dispatchEvent(new Event("input",{bubbles:true}));
    return;
  }
  if(event.target.matches("[data-hex-color]")){
    if(event.target.closest("#deck-form")){
      if(!normalizeDeckColor(event.target.value))return;
    }else{
      if(!isColor(event.target.value))return;
      event.target.previousElementSibling.value=event.target.value;
    }
  }
  if(scene==="settings"&&canvas.contains(event.target))updatePrefs(event.target);
  if(event.target.closest("#deck-form")&&["name","color"].includes(event.target.name))updateTilePreview();
  if(event.target.id==="deck-target-value"){
    updateTilePreview();
    deckEditorError("");
  }
  if(event.target.id==="deck-target-search"){
    const term=event.target.value.trim().toLowerCase();
    const list=$("deck-target-picker").querySelector(".deck-target-list");
    const choices=list.querySelectorAll("button");
    for(const choice of choices){
      const [,target,,,keywords]=deckTargetExamples.app[Number(choice.dataset.targetIndex)];
      choice.hidden=![choice.textContent,target,keywords].filter(Boolean).join(" ").toLowerCase().includes(term);
    }
    for(const group of list.querySelectorAll(".deck-target-group"))group.hidden=!group.querySelector("button:not([hidden])");
    const settings=list.querySelector(".deck-settings-group");
    if(term){
      if(settings.dataset.beforeSearch===undefined)settings.dataset.beforeSearch=String(settings.open);
      settings.open=!settings.hidden;
    }else if(settings.dataset.beforeSearch!==undefined){
      settings.open=settings.dataset.beforeSearch==="true";
      delete settings.dataset.beforeSearch;
    }
    $("deck-target-empty").hidden=Boolean(list.querySelector("button:not([hidden])"));
    list.scrollTop=0;
  }
  if(event.target.id==="gallery-search"){
    const term=event.target.value.trim().toLowerCase();
    const choices=[...$("gallery-options").children];
    choices.forEach(choice=>choice.hidden=!choice.textContent.toLowerCase().includes(term));
    $("gallery-empty").hidden=choices.some(choice=>!choice.hidden);
  }
});
document.addEventListener("change",async event=>{
  if(event.target.matches(".media-seek")){
    mediaElapsed=Number(event.target.value);
    mediaUpdatedAt=Date.now();
    return;
  }
  if(["deck-native-app","deck-native-target"].includes(event.target.id)){
    const file=event.target.files?.[0];
    if(!file)return;
    const kind=$("deck-form").elements.kind.value;
    const name=kind==="folder" ? file.webkitRelativePath.split("/")[0] : file.name;
    if(!name)return;
    if(kind==="app"&&!/\.(exe|lnk)$/i.test(name)){
      const error=$("deck-app-error");error.textContent="실행 파일(.exe) 또는 바로가기(.lnk)를 선택하세요.";
      error.hidden=false;
    }else useDeckTarget(kind==="app"?name.replace(/\.(exe|lnk)$/i,""):name,`C:\\Demo\\${name}`);
    event.target.value="";
  }
  if(event.target.id==="deck-image"){
    const input=event.target, file=input.files?.[0], form=$("deck-form");
    if(!file)return;
    try{
      if(file.size>12*1024*1024)throw new Error();
      const url=URL.createObjectURL(file), image=new Image();
      try {image.src=url;await image.decode();} finally {URL.revokeObjectURL(url);}
      const field=document.createElement("canvas");
      field.width=field.height=128;
      const scale=128/Math.max(image.width,image.height), width=image.width*scale,height=image.height*scale;
      field.getContext("2d").drawImage(image,(128-width)/2,(128-height)/2,width,height);
      if(!form.isConnected||input.files?.[0]!==file)return;
      form.elements.image.value=field.toDataURL("image/png");form.elements.autoIcon.value="false";updateTilePreview();
    }catch{if(input.isConnected)notice("이 시연에서 읽을 수 있는 12MB 이하의 이미지를 선택하세요.","error");}
  }
});
dialog.addEventListener("submit",event=>{event.preventDefault();modalSubmit?.(new FormData(event.target));});
head.addEventListener("submit",event=>{
  if(event.target.id !== "tab-picker")return;
  event.preventDefault();
  const first = $("tab-search-results").querySelector("[data-tab]");
  if(first)switchPickedTab(first.dataset.tab);
});
dialog.addEventListener("cancel",event=>{
  if(modalBack){event.preventDefault();modalBack();}
});
dialog.addEventListener("close",()=>{if(!dialog.open){modalSubmit=modalBack=null;if(priorFocus?.isConnected)priorFocus.focus();}});
$("file-input").addEventListener("change",async event=>{
  const file=event.target.files?.[0];
  if(!file)return;
  if(file.size>5_000_000){dataStatus("시연용 백업은 5MB 이하 파일을 열 수 있습니다.","error");return;}
  const transfer=event.target.dataset.full!=="true";
  try{offerRestore(JSON.parse(await file.text()),file.name,transfer);}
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
canvas.addEventListener("pointerdown",event=>{
  const handle=event.target.closest("[data-widget-handle]");
  if(!widgetDraft || !handle || event.button!==0 || widgetGesture)return;
  handle.focus({preventScroll:true});
  event.preventDefault();
  canvas.setPointerCapture(event.pointerId);
  const gesture=widgetGestureAt(handle);
  const width=gesture.surface.clientWidth;
  widgetGesture={...gesture,pointer:event.pointerId,x:event.clientX,y:event.clientY,scroll:canvas.scrollTop,
    colStep:(width+widgetGap)/gesture.cols,rowStep:widgetRow+widgetRowGap(gesture.band)};
  if(gesture.edge==="move")widgetGesture.grab=gesture.tile.getBoundingClientRect();
  gesture.surface.classList.add("is-dragging");
});
canvas.addEventListener("pointermove",event=>{
  const gesture=widgetGesture;
  if(!gesture || gesture.pointer!==event.pointerId)return;
  if(gesture.edge==="move" && !moveWidgetGhost(gesture,event))return;
  const viewport=canvas.getBoundingClientRect();
  if(gesture.edge==="move" || /[ns]/.test(gesture.edge)){
    if(event.clientY>viewport.bottom-22)canvas.scrollTop+=18;
    if(event.clientY<viewport.top+22)canvas.scrollTop-=18;
  }
  const dx=Math.round((event.clientX-gesture.x)/gesture.colStep);
  const dy=Math.round((event.clientY-gesture.y+canvas.scrollTop-gesture.scroll)/gesture.rowStep);
  if(gesture.ghost && dx===gesture.dx && dy===gesture.dy)return;
  gesture.dx=dx;
  gesture.dy=dy;
  changeWidgetSlot(gesture,dx,dy);
});
for(const type of ["pointerup","pointercancel","lostpointercapture"]){
  canvas.addEventListener(type,event=>{
    if(!widgetGesture || event.pointerId!==widgetGesture.pointer)return;
    const gesture=widgetGesture;
    widgetGesture=null;
    finishWidgetGesture(gesture,type==="pointerup");
  });
}
document.addEventListener("keydown",event=>{
  if(event.key==="Escape" && activeNote && activeNote.card.contains(event.target)){
    event.preventDefault();
    finishNoteEdit();
    refreshAfterNoteEdit();
    return;
  }
  if(event.key==="Escape" && deckDrag?.ghost && !deckDrag.finishing){
    finishDeckDrag(deckDrag,false);
    event.preventDefault();
    return;
  }
  if(event.key==="Escape" && !event.defaultPrevented && dialog.open && dialog.classList.contains("day-list-dialog") &&
      !document.querySelector(":popover-open")){
    dialog.close();
    event.preventDefault();
    return;
  }
  if(event.key==="Escape" && widgetGesture){
    cancelWidgetGesture();
    event.preventDefault();
    return;
  }
  if(handleBrightnessKey(event))return;
  const openMenu=document.querySelector(".choice-menu:popover-open");
  const trigger=event.target.closest(".choice-trigger");
  if(event.key==="Escape" && openMenu){
    event.preventDefault();
    closeChoices();
    openMenu.previousElementSibling.focus();
    return;
  }
  if(event.key==="Escape" && deckContext.matches(":popover-open")){
    event.preventDefault();
    closeDeckMenu(true);
    return;
  }
  if(openMenu?.contains(event.target) && ["ArrowUp","ArrowDown","Home","End"].includes(event.key)){
    const options=[...openMenu.querySelectorAll("[role=option]")], index=options.indexOf(event.target);
    const next=event.key==="Home"?0:event.key==="End"?options.length-1:clamp(index+(event.key==="ArrowUp"?-1:1),0,options.length-1);
    event.preventDefault();
    options[next].focus();
    return;
  }
  if(event.key==="Tab" && openMenu?.contains(event.target)){
    closeChoices();
    openMenu.previousElementSibling.focus();
  }
  if(trigger && ["ArrowUp","ArrowDown"].includes(event.key)){
    event.preventDefault();
    openChoice(trigger);
    return;
  }
  const deckTile=event.target.closest('[data-action="deck-item"]');
  if(deckDraft && deckTile){
    if(event.key==="ContextMenu" || (event.shiftKey && event.key==="F10")){
      const anchor=deckTile.getBoundingClientRect();
      event.preventDefault();
      showDeckMenu(deckTile,anchor.left+12,anchor.top+12);
      return;
    }
    if(event.altKey && ["ArrowLeft","ArrowRight"].includes(event.key)){
      event.preventDefault();
      const index=deckDraft.items.findIndex(item=>item.id===deckTile.dataset.id);
      moveDeckTile(deckTile.dataset.id,index+(event.key==="ArrowLeft"?-1:1));
      return;
    }
  }
  const handle=event.target.closest("[data-widget-handle]");
  const arrows={ArrowLeft:[-1,0],ArrowRight:[1,0],ArrowUp:[0,-1],ArrowDown:[0,1]};
  if(widgetDraft && handle && arrows[event.key]){
    event.preventDefault();
    const gesture=widgetGestureAt(handle);
    changeWidgetSlot(gesture,...arrows[event.key]);
    finishWidgetGesture(gesture,true);
    return;
  }
  const tab=event.target.closest(".panel-tabs [role=tab]");
  if (tab && ["ArrowLeft","ArrowRight","Home","End"].includes(event.key)) {
    const tabs=[...tab.parentElement.querySelectorAll("[role=tab]:not([hidden])")];
    const selected=event.key==="Home" ? tabs[0] : event.key==="End" ? tabs.at(-1) :
      tabs[(tabs.indexOf(tab)+(event.key==="ArrowRight"?1:-1)+tabs.length)%tabs.length];
    event.preventDefault();navigate(selected.dataset.route);
    $(`tab-${selected.dataset.route}`).focus();
    return;
  }
  if(event.key==="Escape"&&!dialog.open){
    if(editing)finishLayout(false);
    else if(widgetDraft)actions["widget-cancel"]();
  }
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
canvas.addEventListener("click",event=>{
  if((event.detail && suppressDeckClick)||deckDrag?.ghost){
    event.preventDefault();
    event.stopPropagation();
  }
},true);
canvas.addEventListener("pointerdown",event=>{
  if(deckDrag?.finishing){event.preventDefault();return;}
  if(event.button!==0||!event.isPrimary)return;
  suppressDeckClick=false;
  const tile=event.target.closest('[data-action="deck-item"]');
  if(!deckDraft||!tile)return;
  const cell=tile.parentElement, board=cell.parentElement, rect=cell.getBoundingClientRect();
  const cells=[...board.querySelectorAll(".deck-edit-cell")];
  const from=cells.indexOf(cell);
  deckDrag={pointer:event.pointerId, id:cell.dataset.deckId, tile, cell, board, cells, from, to:from,
    startX:event.clientX, startY:event.clientY, offsetX:event.clientX-rect.left, offsetY:event.clientY-rect.top};
});
window.addEventListener("pointermove",event=>{
  const drag=deckDrag;
  if(!drag||drag.finishing||event.pointerId!==drag.pointer)return;
  drag.x=event.clientX;
  drag.y=event.clientY;
  if(drag.ghost)return;
  if(Math.hypot(drag.x-drag.startX,drag.y-drag.startY)<6)return;
  closeDeckMenu();
  canvas.setPointerCapture(drag.pointer);
  suppressDeckClick=true;
  const board=drag.board.getBoundingClientRect();
  drag.slots=drag.cells.map(cell=>{
    const rect=cell.getBoundingClientRect(), x=rect.left-board.left, y=rect.top-board.top;
    return {x,y,cx:x+rect.width/2,cy:y+rect.height/2,bottom:y+rect.height};
  });
  const size=drag.cell.getBoundingClientRect();
  const ghost=document.createElement("div");
  ghost.className="deck-drag-ghost";
  ghost.setAttribute("aria-hidden","true");
  ghost.inert=true;
  ghost.style.width=`${size.width}px`;
  ghost.style.height=`${size.height}px`;
  ghost.style.setProperty("--grab-origin",`${drag.offsetX}px ${drag.offsetY}px`);
  ghost.append(drag.tile.cloneNode(true));
  document.body.append(ghost);
  drag.ghost=ghost;
  drag.cell.classList.add("is-grabbed");
  stepDeckDrag(drag,performance.now());
});
window.addEventListener("pointerup",event=>{
  const drag=deckDrag;
  if(!drag||event.pointerId!==drag.pointer)return;
  drag.x=event.clientX;
  drag.y=event.clientY;
  finishDeckDrag(drag,true);
});
canvas.addEventListener("lostpointercapture",event=>{
  if(event.target===canvas&&deckDrag?.pointer===event.pointerId)finishDeckDrag(deckDrag,false);
});
window.addEventListener("pointercancel",event=>{if(deckDrag?.pointer===event.pointerId)finishDeckDrag(deckDrag,false);});
window.addEventListener("blur",()=>{if(deckDrag)finishDeckDrag(deckDrag,false);});
canvas.addEventListener("dragstart",event=>{if(event.target.closest(".deck-edit-cell"))event.preventDefault();});
canvas.addEventListener("dragover",event=>{
  const board=event.target.closest(".deck-board");
  if(deckDraft && board && !deckDrag?.ghost && event.dataTransfer.types.some(type=>["Files","text/uri-list","text/plain"].includes(type))){
    event.preventDefault();
    event.dataTransfer.dropEffect="copy";
    board.classList.add("is-external-drop");
  }
});
canvas.addEventListener("drop",event=>{
  const board=event.target.closest(".deck-board");
  if(deckDraft && board && !deckDrag?.ghost){
    event.preventDefault();
    board.classList.remove("is-external-drop");
    const data=event.dataTransfer, added=[];
    let skipped=0;
    const add=(kind,name,target)=>{
      added.push({id:id(),name:name.slice(0,64),kind,target,icon:deckKinds[kind][1],color:"#bfa9ff",favorite:false,autoIcon:kind==="app"});
    };
    for(const item of data.items){
      if(item.kind!=="file")continue;
      const entry=item.webkitGetAsEntry?.(), file=item.getAsFile();
      const name=entry?.name || file?.name;
      if(!name || !entry?.isDirectory && /\.url$/i.test(name)){skipped++;continue;}
      const kind=entry?.isDirectory ? "folder" : /\.(exe|lnk)$/i.test(name) ? "app" : "file";
      add(kind,kind==="app" ? name.replace(/\.[^.]+$/,"") || name : name,`C:\\Demo\\${name}`);
    }
    const urls=data.getData("text/uri-list") || (!data.files.length ? data.getData("text/plain") : "");
    for(const value of urls.split(/\r?\n/).map(part=>part.trim()).filter(part=>part && !part.startsWith("#"))){
      try {
        const uri=new URL(value);
        if(!/^https?:\/\//i.test(value) || !uri.hostname)throw new TypeError();
        add("url",uri.hostname,uri.href);
      }catch{skipped++;}
    }
    deckDraft.items.push(...added);
    render();
    notice(added.length ? `${added.length}개 추가. 적용을 누르면 저장됩니다.${skipped ? ` 지원하지 않는 대상 ${skipped}개 제외.` : ""}` :
      "파일·폴더·HTTP(S) 웹 주소를 놓아 주세요.",added.length?"ok":"error");
    return;
  }
});
canvas.addEventListener("dragleave",event=>{
  const board=event.target.closest(".deck-board");
  if(board && !board.contains(event.relatedTarget))board.classList.remove("is-external-drop");
});
canvas.addEventListener("contextmenu",event=>{
  const tile=event.target.closest('[data-action="deck-item"]');
  if(!deckDraft || !tile)return;
  event.preventDefault();
  showDeckMenu(tile,event.clientX,event.clientY);
});
head.addEventListener("contextmenu",event=>{
  const route=event.target.closest("[data-route], .tab-result[data-tab]");
  const page=route && currentPage(route.dataset.route ?? route.dataset.tab);
  if(!page || editing)return;
  event.preventDefault();
  widgetActionMenu(button("이름 바꾸기","tab-rename","edit","process-menu-item",`data-tab="${page.id}"`),event.clientX,event.clientY);
});
canvas.addEventListener("scroll",()=>{closeChoices();closeDeckMenu();closeProcessMenu();},{passive:true});
dialog.addEventListener("scroll",()=>closeChoices(),{passive:true});
window.addEventListener("resize",()=>{
  if(deckDrag?.finishing)render();
  else clearDeckDrag();
  closeChoices();closeDeckMenu();closeProcessMenu();
});
$("tray-menu").addEventListener("toggle",event=>$("tray-trigger").setAttribute("aria-expanded",String(event.newState==="open")));
document.querySelectorAll("i[data-icon]").forEach(el=>el.innerHTML=icon(el.dataset.icon));
panel.querySelector(".resize-handles").innerHTML=["n","s","w","e","nw","ne","sw","se"].map(edge=>`<span class="resize-handle ${edge}" data-drag="${edge}"></span>`).join("");
new ResizeObserver(resizePanelToStage).observe(stage);
window.addEventListener("hashchange",()=>navigate(location.hash.slice(1),false));
systemTheme.addEventListener("change",()=>{if(state.prefs.theme==="system")render();});
if(state.layout)presetMode="custom";
rect=state.layout?fitBox(state.layout):preset("wide");
navigate(location.hash.slice(1)||"home",false);
if (new URLSearchParams(location.search).get("preview") === "update") showUpdatePreview();
document.fonts.ready.then(()=>{
  if(!widgetGesture)refreshWidgetGrid();
});
setInterval(tickClocks,1000);
setInterval(updateMediaClock,400);
setInterval(restoreWeather,60000);
document.addEventListener("visibilitychange",restoreWeather);

})();
