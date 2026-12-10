const connection = document.querySelector('#connection');
const connectionState = document.querySelector('#connection-state');
const vmState = document.querySelector('#vm-state');
const bridgeState = document.querySelector('#bridge-state');
const retry = document.querySelector('#retry');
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
  const scenario = document.querySelector('#scenario').value;
  retry.disabled = true;
  connection.dataset.status = 'checking';
  connectionState.textContent = 'Home Assistant 확인 중…';
  vmState.textContent = '확인 중';
  bridgeState.textContent = '확인 중';
  await new Promise(resolve => setTimeout(resolve, 700));

  const [serverLabel, bridgeLabel, connected] = results[scenario];
  connection.dataset.status = connected ? scenario : 'offline';
  connectionState.textContent = serverLabel;
  vmState.textContent = '실행 중';
  bridgeState.textContent = bridgeLabel;
  devices.forEach(device => renderDevice(device, connected));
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
const deleteButton = document.querySelector('#delete-snippet');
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
  deleteButton.hidden = !snippet;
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
    const slot = document.createElement('div');
    slot.className = 'snippet-slot';
    slot.innerHTML = '<button class="snippet" type="button"></button><button class="control edit-tile" type="button"><svg aria-hidden="true"><use href="#more-icon"/></svg></button>';
    const [tile, edit] = slot.querySelectorAll('button');
    tile.textContent = snippet.name;
    tile.setAttribute('aria-label', snippet.name + ' 복사');
    tile.title = snippet.name;
    edit.setAttribute('aria-label', snippet.name + ' 편집');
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
    edit.onclick = () => openEditor(snippet);
    list.append(slot);
  }
}

document.querySelector('#add-snippet').onclick = () => openEditor();
document.querySelector('#cancel-snippet').onclick = () => dialog.close();
deleteButton.onclick = () => {
  snippets.splice(snippets.indexOf(selected), 1);
  dialog.close();
  renderSnippets();
  document.querySelector('#add-snippet').focus();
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
