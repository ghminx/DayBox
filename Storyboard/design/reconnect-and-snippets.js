const connection = document.querySelector('#connection');
const connectionTooltip = document.querySelector('#connection-tooltip');
const retry = document.querySelector('#retry');
const recoveryDialog = document.querySelector('#recovery-dialog');
const devices = [...document.querySelectorAll('.device')];
const results = {
  connected: ['연결됨', '실행 중 · 연결됨', true],
  offline: ['서버 응답 없음', '실행 중 · 연결 확인 불가', false],
  'bridge-offline': ['연결됨', '중지됨 · 연결 끊김', true]
};

function renderDevice(device, connected) {
  const button = device.querySelector('button');
  const on = device.dataset.on === 'true';
  button.disabled = !connected;
  button.classList.toggle('primary', connected && on);
  button.setAttribute('aria-pressed', String(connected && on));
  device.querySelector('p').textContent = connected ? (on ? '켜짐' : '꺼짐') : '연결 끊김';
}

for (const device of devices) {
  device.querySelector('button').onclick = () => {
    device.dataset.on = String(device.dataset.on !== 'true');
    renderDevice(device, true);
  };
}

retry.onclick = async () => {
  let scenario = document.querySelector('#scenario').value;
  retry.disabled = true;
  connection.dataset.busy = 'true';
  connection.dataset.status = 'checking';
  connectionTooltip.textContent = 'Home Assistant 확인 중…';
  await new Promise(resolve => setTimeout(resolve, 700));

  const stalled = scenario === 'stalled';
  if (stalled || scenario === 'damaged') {
    for (const [selector, text] of [['h2','Home Assistant 재시작'], ['p','서버가 응답하지 않습니다. 강제로 재시작하면 저장하지 않은 작업이 사라질 수 있습니다.'], ['.primary','재시작']]) {
      const element = recoveryDialog.querySelector(selector);
      element.dataset.original ??= element.textContent;
      element.textContent = stalled ? text : element.dataset.original;
    }
    connection.dataset.busy = 'false';
    connection.dataset.status = 'offline';
    connectionTooltip.textContent = stalled ? '부팅 후 서버 응답 없음' : '저장 상태 손상 · 처음부터 부팅이 필요합니다.';
    devices.forEach(device => renderDevice(device, false));
    const confirmed = await new Promise(resolve => {
      const events = new AbortController();
      const finish = confirmed => {
        events.abort();
        recoveryDialog.close();
        resolve(confirmed);
      };
      recoveryDialog.querySelector('form').addEventListener('submit', event => {
        event.preventDefault();
        finish(event.submitter?.value === 'boot');
      }, { signal:events.signal });
      recoveryDialog.addEventListener('cancel', event => {
        event.preventDefault();
        finish(false);
      }, { signal:events.signal });
      recoveryDialog.showModal();
    });
    if (!confirmed) {
      retry.disabled = false;
      retry.focus();
      return;
    }
  }
  if (stalled || scenario === 'damaged' || scenario === 'stopped') {
    connection.dataset.busy = 'true';
    connection.dataset.status = 'checking';
    connectionTooltip.textContent = 'Home Assistant 부팅 중…';
    devices.forEach(device => renderDevice(device, false));
    await new Promise(resolve => setTimeout(resolve, 950));
    connection.dataset.status = 'connected';
    connectionTooltip.textContent = '서버 연결됨 · 기기 응답 기다리는 중…';
    await new Promise(resolve => setTimeout(resolve, 700));
    scenario = 'connected';
  }
  const [serverLabel, bridgeLabel, connected] = results[scenario];
  connection.dataset.status = connected ? 'connected' : 'offline';
  connectionTooltip.textContent = serverLabel + '\n가상 머신 · 실행 중\n미니빅 브리지 · ' + bridgeLabel;
  devices.forEach(device => renderDevice(device, connected));
  connection.dataset.busy = 'false';
  retry.disabled = false;
};

const list = document.querySelector('#snippets');
const heightControl = document.querySelector('#snippet-height');
heightControl.onchange = () => {
  const height = heightControl.value;
  list.parentElement.toggleAttribute('data-height', Boolean(height));
  list.parentElement.style.setProperty('--snippet-height', height ? height + 'px' : '');
};
const feedback = document.querySelector('#copy-feedback');
const dialog = document.querySelector('#snippet-dialog');
const form = document.querySelector('#snippet-form');
const nameInput = document.querySelector('#snippet-name');
const textInput = document.querySelector('#snippet-text');
const snippetMenu = document.querySelector('#snippet-menu');
const deleteDialog = document.querySelector('#delete-snippet-dialog');
const snippets = [
  { name: '회귀 테스트', text: '변경한 기능의 회귀 테스트를 진행하고, 시나리오별 결과와 확인하지 못한 범위를 알려줘.' },
  { name: '표 검토 기준', text: '원본과 비교해 표의 수치, 단위, 소수점 자릿수를 확인해줘.\n수정이 필요한 셀과 이유를 알려줘.' },
  { name: '인수인계', text: '완료한 작업과 남은 작업을 구분하고, 다음 작업자가 확인할 파일과 검증 결과를 정리해줘.' }
];
let selected = null;
let feedbackTimer;

function openEditor(snippet = null) {
  selected = snippet;
  document.querySelector('#snippet-dialog-title').textContent = snippet ? '문구 편집' : '문구 추가';
  nameInput.value = snippet?.name ?? '';
  textInput.value = snippet?.text ?? '';
  dialog.showModal();
  nameInput.focus();
}

function renderSnippets() {
  clearTimeout(feedbackTimer);
  feedback.textContent = '';
  list.replaceChildren();
  if (!snippets.length) {
    const empty = document.createElement('p');
    empty.className = 'empty';
    empty.textContent = '등록된 문구가 없습니다.';
    list.append(empty);
  }
  for (const snippet of snippets) {
    const tile = document.createElement('button');
    tile.type = 'button';
    tile.className = 'snippet';
    tile.textContent = snippet.name;
    tile.setAttribute('aria-label', snippet.name + ' 복사');
    tile.title = snippet.name;
    tile.setAttribute('aria-haspopup', 'menu');
    tile.onclick = async () => {
      clearTimeout(feedbackTimer);
      for (const copied of list.querySelectorAll('[data-copied]')) {
        delete copied.dataset.copied;
      }
      try {
        await navigator.clipboard.writeText(snippet.text);
        tile.dataset.copied = 'true';
        feedback.dataset.error = 'false';
        feedback.textContent = snippet.name + ' 복사됨';
      } catch {
        feedback.dataset.error = 'true';
        feedback.textContent = '복사할 수 없습니다. 브라우저의 클립보드 권한을 확인해 주세요.';
      }
      feedbackTimer = setTimeout(() => {
        delete tile.dataset.copied;
        feedback.textContent = '';
      }, 2200);
    };
    tile.oncontextmenu = event => {
      event.preventDefault();
      selected = snippet;
      const bounds = tile.getBoundingClientRect();
      const x = event.clientX || bounds.left;
      const y = event.clientY || bounds.bottom;
      if (!snippetMenu.matches(':popover-open')) snippetMenu.showPopover();
      snippetMenu.style.left = Math.max(0, Math.min(x, innerWidth - snippetMenu.offsetWidth)) + 'px';
      snippetMenu.style.top = Math.max(0, Math.min(y, innerHeight - snippetMenu.offsetHeight)) + 'px';
      snippetMenu.firstElementChild.focus();
    };
    list.append(tile);
  }
}

document.querySelector('#add-snippet').onclick = () => openEditor();
document.querySelector('#cancel-snippet').onclick = () => dialog.close();
snippetMenu.onkeydown = event => {
  if (event.key !== 'ArrowDown' && event.key !== 'ArrowUp') return;
  event.preventDefault();
  const next = event.target === snippetMenu.firstElementChild ? snippetMenu.lastElementChild : snippetMenu.firstElementChild;
  next.focus();
};
document.querySelector('#edit-snippet').onclick = () => {
  snippetMenu.hidePopover();
  openEditor(selected);
};
document.querySelector('#delete-snippet').onclick = () => {
  snippetMenu.hidePopover();
  document.querySelector('#delete-snippet-label').textContent = '‘' + selected.name + '’ 문구를 삭제할까요?';
  deleteDialog.showModal();
};
deleteDialog.querySelector('form').onsubmit = event => {
  if (event.submitter?.value === 'delete') {
    snippets.splice(snippets.indexOf(selected), 1);
    renderSnippets();
  }
};
form.onsubmit = event => {
  event.preventDefault();
  const name = nameInput.value.trim();
  const content = textInput.value;
  if (!name || !content.trim()) {
    (!name ? nameInput : textInput).focus();
    return;
  }
  if (selected) Object.assign(selected, { name, text: content });
  else snippets.push({ name, text: content });
  const index = selected ? snippets.indexOf(selected) : snippets.length - 1;
  dialog.close();
  renderSnippets();
  list.querySelectorAll('.snippet')[index].focus();
};

renderSnippets();
