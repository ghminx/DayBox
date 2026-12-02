/* Home Assistant 기기 ID와 기능 유형으로 기본 카드를 구성하는 시연 데이터 */
const devices = [
  { id: "ac", title: "에어컨", items: [
    { key: "ac-power", label: "전원", type: "power", value: false },
    { key: "ac-readings", label: "현재 온습도", type: "readings", values: [["현재 온도", "23 °C", "temperature"], ["현재 습도", "58%", "humidity"]] },
    { key: "ac-mode", label: "모드", type: "select", options: ["냉방", "제습", "송풍"], requires: "ac-power", value: "냉방" },
    { key: "ac-temperature", label: "설정 온도", type: "temperature", compact: true, requires: "ac-power", value: 24 },
    { key: "ac-fan", label: "바람 세기", type: "select", compact: true, options: ["자동", "약", "중", "강"], requires: "ac-power", value: "자동" }
  ]},
  { id: "purifier", title: "공기청정기", items: [
    { key: "purifier-power", label: "전원", type: "power", value: true },
    { key: "purifier-mode", label: "운전 모드", type: "select", options: ["단일", "취침"], value: "단일" },
    { key: "purifier-speed", label: "속도", type: "select", options: ["자동", "약", "중", "강", "터보"], value: "자동" },
    { key: "purifier-air", label: "공기질", type: "sensor", value: "좋음", extra: true },
    { key: "purifier-filter", label: "필터 잔량", type: "sensor", value: "31%", extra: true }
  ]},
  { id: "room", title: "방", items: [{ key: "room-power", label: "전원", type: "power", value: false }] },
  { id: "living", title: "거실", items: [{ key: "living-power", label: "전원", type: "power", value: false }] }
];
const deviceById = new Map(devices.map(device => [device.id, device]));
const items = new Map(devices.flatMap(device => device.items.map(item => [item.key, { ...item, device: device.id }])));
const defaultLayout = devices.map(device => ({
  id: device.id, wide: false, keys: device.items.filter(item => !item.extra).map(item => item.key)
}));
const storageKey = "daybox.storyboard.ha-layout.1";
const widget = document.querySelector(".layout-widget");
const grid = widget.querySelector(".device-grid");
const compactObserver = new ResizeObserver(() => positionCompactCards());
compactObserver.observe(grid);
const toolbar = widget.querySelector(".layout-actions");
const help = widget.querySelector(".layout-help");
const status = widget.querySelector(".layout-status");
const dialog = document.querySelector(".item-dialog");
const gripIcon = '<svg viewBox="0 0 16 16" fill="currentColor" aria-hidden="true"><circle cx="6" cy="3" r="1.2"/><circle cx="10" cy="3" r="1.2"/><circle cx="6" cy="8" r="1.2"/><circle cx="10" cy="8" r="1.2"/><circle cx="6" cy="13" r="1.2"/><circle cx="10" cy="13" r="1.2"/></svg>';
const icons = {
  ac: '<path d="M3 6h18v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2zM7 13h10M9 20h6"/>',
  purifier: '<rect x="7" y="3" width="10" height="18" rx="3"/><path d="M10 7h4m-4 3h4m-4 3h4m-4 3h4"/>',
  power: '<path d="M12 3v9M7 6.75a8 8 0 1 0 10 0"/>',
  temperature: '<path d="M10 14V5a2 2 0 0 1 4 0v9a4 4 0 1 1-4 0zM12 11v6"/>',
  humidity: '<path d="M12 3c3 4 6 7 6 11a6 6 0 0 1-12 0c0-4 3-7 6-11z"/>'
};
let saved = readLayout();
let draft = null;
let gesture = null;
let press = null;

function readLayout() {
  try {
    const value = JSON.parse(localStorage.getItem(storageKey));
    const seen = new Set();
    const ids = new Set();
    if (Array.isArray(value) && value.length && value.every(card => {
      if (!card || !Array.isArray(card.keys) || !card.keys.length || typeof card.id !== "string" || typeof card.wide !== "boolean" || ids.has(card.id) ||
          card.height != null && (!Number.isInteger(card.height) || card.height < 120 || card.height > 560) ||
          !deviceById.has(card.id) && !/^tile-\d{1,3}$/.test(card.id)) return false;
      ids.add(card.id);
      return card.keys.every(key => items.has(key) && !seen.has(key) && seen.add(key));
    })) return value;
  } catch {
    return structuredClone(defaultLayout);
  }
  return structuredClone(defaultLayout);
}

function titleOf(card) {
  return deviceById.get(card.id)?.title ?? items.get(card.keys[0]).label;
}

function icon(name) {
  return `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${icons[name] ?? icons.power}</svg>`;
}

function actionButton(label, command, primary = false) {
  return `<button class="layout-button${primary ? " primary" : ""}" type="button" data-command="${command}">${label}</button>`;
}

function render() {
  widget.classList.toggle("is-editing", !!draft);
  toolbar.innerHTML = draft
    ? actionButton("＋ 항목 추가", "items") + actionButton("취소", "cancel") + actionButton("적용", "apply", true)
    : actionButton("배치 편집", "edit");
  help.hidden = !draft;
  renderGrid();
}

function renderGrid(animate = false) {
  const motion = animate && !matchMedia("(prefers-reduced-motion: reduce)").matches;
  const before = motion ? new Map([...grid.querySelectorAll("[data-card]")].map(node =>
    [node.dataset.card, node.getBoundingClientRect()])) : null;
  const movingItem = gesture?.type === "item";
  const keyboardCard = gesture?.type === "card" && !gesture.pointer;
  grid.classList.toggle("is-moving-item", movingItem);
  grid.classList.toggle("keyboard-move", keyboardCard);
  grid.classList.toggle("is-moving-card", gesture?.type === "card");
  grid.innerHTML = (draft ?? saved).map(card => {
    const title = titleOf(card);
    const first = items.get(card.keys[0]);
    const deviceId = deviceById.has(card.id) ? card.id : first.device;
    const selected = gesture?.type === "card" && gesture.card === card.id;
    const headerPower = first.type === "power" && first.device === card.id;
    const headingLabel = `<span class="device-name">${title}${headerPower ? `<small>${first.value ? "켜짐" : "꺼짐"}</small>` : ""}</span>`;
    const heading = draft
      ? `<button type="button" class="device-grip" data-card-handle="${card.id}" aria-label="${title} 카드 이동"><i>${gripIcon}</i>${headingLabel}</button>`
      : `<i aria-hidden="true">${icon(deviceId)}</i><h2>${headingLabel}</h2>`;
    const start = Number(headerPower);
    return `<section class="device-card${selected ? " is-source" : ""}" data-card="${card.id}" data-wide="${card.wide}" ${headerPower && canBeCompact(card) ? "data-power-only" : ""} ${card.height ? `data-tall style="--card-height:${card.height}px"` : ""}>
      ${keyboardCard && !selected ? `<button type="button" class="slot card-slot" data-place-card="${card.id}" aria-label="${title} 옆 카드 위치"></button>` : ""}
      ${movingItem ? `<button type="button" class="slot split-slot" data-split="${card.id}" aria-label="${title} 앞에 별도 타일 놓기"></button>` : ""}
      <header class="device-heading">${heading}
        ${headerPower ? `<div class="device-heading-power">${slot(card, 0)}${renderItem(first, card, 0, true)}</div>` : ""}
      </header>
      ${card.keys.length > start || movingItem ? `<div class="device-items">
        ${card.keys.slice(start).map((key, position) => {
          const item = items.get(key);
          return `<div class="device-cell" ${item.compact ? "data-compact" : ""}>${slot(card, position + start)}${renderItem(item, card, position + start)}</div>`;
        }).join("")}
        ${movingItem ? `<div class="device-trailing-slot">${slot(card, card.keys.length)}</div>` : ""}
      </div>` : ""}
      ${draft ? ["left", "right"].map(side => `<button type="button" class="width-grip" data-width="${card.id}" data-side="${side}" aria-label="${title} 카드 너비 바꾸기"></button>`).join("") : ""}
      ${draft ? `<button type="button" class="height-grip" data-height-handle="${card.id}" aria-label="${title} 카드 높이 바꾸기"></button>` : ""}
    </section>`;
  }).join("") + (movingItem ? '<button type="button" class="slot new-slot" data-split="">＋ 별도 타일로 놓기</button>' : "");
  positionCompactCards();
  if (!before) return;
  for (const card of grid.querySelectorAll("[data-card]")) {
    if (card.classList.contains("is-source")) continue;
    const previous = before.get(card.dataset.card);
    if (!previous) continue;
    const next = card.getBoundingClientRect();
    const x = previous.x - next.x, y = previous.y - next.y;
    if (x || y) card.animate([{ transform: `translate(${x}px, ${y}px)` }, { transform: "none" }],
      { duration: 170, easing: "cubic-bezier(.2,.65,.3,1)" });
  }
}

function canBeCompact(card) {
  return card.keys.length === 1 && items.get(card.keys[0]).type === "power";
}

function cardWidth(card) {
  return card.wide ? 4 : card.compact && canBeCompact(card) ? 1 : 2;
}

function resizeCard(card, width) {
  card.wide = width === 4;
  card.compact = width === 1;
}

function positionCompactCards() {
  const layout = draft ?? saved;
  const enabled = grid.clientWidth > 510 && layout.some(card => cardWidth(card) === 1);
  grid.classList.toggle("compact-layout", enabled);
  if (!enabled) {
    grid.style.height = "";
    return;
  }
  const style = getComputedStyle(grid);
  const left = parseFloat(style.paddingLeft), top = parseFloat(style.paddingTop);
  const gap = parseFloat(style.columnGap);
  const width = (grid.clientWidth - left - parseFloat(style.paddingRight) - 3 * gap) / 4;
  const bottoms = [top, top, top, top];
  [...grid.children].forEach((element, index) => {
    const span = index < layout.length ? cardWidth(layout[index]) : 4;
    let column = 0, y = Infinity;
    for (let start = 0; start <= 4 - span; start++) {
      const next = Math.max(...bottoms.slice(start, start + span));
      if (next < y) { column = start; y = next; }
    }
    element.style.setProperty("--card-left", `${left + column * (width + gap)}px`);
    element.style.setProperty("--card-top", `${y}px`);
    element.style.setProperty("--card-width", `${width * span + gap * (span - 1)}px`);
    bottoms.fill(y + element.offsetHeight + gap, column, column + span);
  });
  const height = `${Math.max(...bottoms) - gap + parseFloat(style.paddingBottom)}px`;
  if (grid.style.height !== height) grid.style.height = height;
}

function slot(card, position) {
  if (gesture?.type !== "item") return "";
  return `<button type="button" class="slot item-slot" data-insert="${position}" data-into="${card.id}" aria-label="${titleOf(card)} ${position + 1}번째 위치"></button>`;
}

function renderItem(item, card, position, headerPower = false) {
  const disabled = draft || item.requires && !items.get(item.requires).value ? "disabled" : "";
  const foreign = deviceById.has(card.id) && card.id !== item.device;
  const standalone = !deviceById.has(card.id) && card.keys.length === 1;
  let control;
  switch (item.type) {
    case "power":
      control = `<button type="button" class="layout-button device-power" data-power="${item.key}" aria-label="${deviceById.get(item.device).title} 전원" aria-pressed="${item.value}" ${disabled}>${icon("power")}</button>`;
      break;
    case "select":
      control = `<select data-select="${item.key}" aria-label="${item.label}" ${disabled}>${item.options.map(value =>
        `<option ${item.value === value ? "selected" : ""}>${value}</option>`).join("")}</select>`;
      break;
    case "temperature":
      control = `<div class="device-step"><button class="layout-button" type="button" data-step="-1" data-for="${item.key}" aria-label="설정 온도 낮추기" ${disabled}>−</button>
        <span><small>${item.label}</small><b>${item.value} °C</b></span><button class="layout-button" type="button" data-step="1" data-for="${item.key}" aria-label="설정 온도 높이기" ${disabled}>+</button></div>`;
      break;
    case "readings":
      control = `<div class="device-reading">${item.values.map(([label, value, glyph]) =>
        `<div class="reading-cell" data-metric="${glyph}">${icon(glyph)}<span><small>${label}</small><b>${value}</b></span></div>`).join("")}</div>`;
      break;
    default:
      control = `<b class="readout">${item.value}</b>`;
  }
  const selected = gesture?.type === "item" && gesture.key === item.key;
  const label = headerPower || item.type === "readings" || item.type === "temperature" ? "" :
    `<span class="item-label">${standalone ? "" : item.label}
      ${standalone || foreign ? `<small class="item-origin">${deviceById.get(item.device).title}</small>` : ""}</span>`;
  return `<div class="device-item${selected ? " is-source" : ""}" data-item="${item.key}" data-kind="${item.type}" data-position="${position}">
    ${draft ? `<button type="button" class="device-grip item-grip" data-item-handle="${item.key}" aria-label="${deviceById.get(item.device).title} ${item.label} 이동">${gripIcon}</button>` : ""}
    ${label}${control}
  </div>`;
}

function startMove(type, card, key, pointerEvent, source) {
  const snapshot = structuredClone(draft);
  gesture = { type, card, key, snapshot, pointer: pointerEvent?.pointerId };
  if (pointerEvent) {
    const rect = source.getBoundingClientRect();
    const ghost = source.cloneNode(true);
    ghost.classList.add("drag-copy");
    ghost.setAttribute("inert", "");
    ghost.setAttribute("aria-hidden", "true");
    ghost.style.width = `${rect.width}px`;
    widget.append(ghost);
    Object.assign(gesture, { ghost, dx: press.x - rect.left, dy: press.y - rect.top });
    moveGhost(pointerEvent);
  }
  renderGrid();
  status.textContent = "놓을 위치를 선택하세요.";
  if (!pointerEvent) grid.querySelector(type === "item" ? ".item-slot" : ".card-slot")?.focus();
}

function moveGhost(event) {
  const { ghost, dx, dy } = gesture;
  ghost.style.left = `${event.clientX - dx}px`;
  ghost.style.top = `${event.clientY - dy}px`;
}

function reorderCard(targetId, event) {
  const from = draft.findIndex(card => card.id === gesture.card);
  const to = draft.findIndex(card => card.id === targetId);
  if (to < 0 || from === to) return;
  if (event) {
    const cards = [...grid.querySelectorAll("[data-card]")];
    const reference = cards[to].getBoundingClientRect();
    const source = cards[from].getBoundingClientRect();
    const sameRow = Math.abs(reference.top - source.top) < 6;
    const horizontal = sameRow && !draft[to].wide;
    const distance = horizontal ? event.clientX - reference.left - reference.width / 2 :
      event.clientY - reference.top - reference.height / 2;
    if ((to > from ? distance : -distance) < 7) return;
  }
  draft.splice(to, 0, draft.splice(from, 1)[0]);
  renderGrid(true);
}

function itemTarget(hit, x, y) {
  const split = hit?.closest("[data-split]");
  if (split) return split;
  const slot = hit?.closest("[data-insert]");
  if (slot) return slot;
  const card = hit?.closest("[data-card]");
  const row = hit?.closest("[data-item]");
  if (row) {
    const bounds = row.getBoundingClientRect();
    const compact = row.closest("[data-compact]") && getComputedStyle(row.closest(".device-items")).gridTemplateColumns.split(" ").length > 1;
    const after = compact ? x >= bounds.left + bounds.width / 2 : y >= bounds.top + bounds.height / 2;
    return card.querySelector(`[data-insert="${Number(row.dataset.position) + Number(after)}"]`);
  }
  return card?.querySelector(".item-slot");
}

function dropItem(target) {
  if (!target) return;
  const { card, key } = gesture;
  const from = draft.find(entry => entry.id === card);
  const oldIndex = from.keys.indexOf(key);
  const into = draft.find(entry => entry.id === target.dataset.into);
  const slotIndex = Number(target.dataset.insert);
  if (into === from && from.keys.length === 1) return;
  from.keys.splice(oldIndex, 1);
  if (into) into.keys.splice(slotIndex - Number(into === from && oldIndex < slotIndex), 0, key);
  if (!from.keys.length) draft.splice(draft.indexOf(from), 1);
  if (!into) {
    const before = draft.findIndex(entry => entry.id === target.dataset.split);
    let nextId = 1;
    while (draft.some(entry => entry.id === `tile-${nextId}`)) nextId++;
    draft.splice(before < 0 ? draft.length : before, 0, { id: `tile-${nextId}`, wide: false, keys: [key] });
  }
}

function finishMove(commit, target = null) {
  if (!gesture) return;
  const { card, key, type, ghost, snapshot, pointer } = gesture;
  if (!commit) draft = snapshot;
  else if (type === "item") dropItem(target);
  ghost?.remove();
  gesture = null;
  press = null;
  if (pointer !== undefined && widget.hasPointerCapture(pointer)) widget.releasePointerCapture(pointer);
  renderGrid(true);
  const handle = type === "height" ? `[data-height-handle="${card}"]` : type === "resize" ? `[data-width="${card}"]` :
    type === "card" ? `[data-card-handle="${card}"]` : `[data-item-handle="${key}"]`;
  grid.querySelector(handle)?.focus({ preventScroll: true });
  status.textContent = commit ? type === "height" || type === "resize" ? "크기를 변경했습니다." : "위치를 변경했습니다." : "변경을 취소했습니다.";
}

grid.addEventListener("pointerdown", event => {
  if (!draft || gesture || event.button !== 0) return;
  const handle = event.target.closest("[data-card-handle], [data-item-handle], [data-width], [data-height-handle]");
  if (!handle) return;
  press = { handle, x: event.clientX, y: event.clientY, pointer: event.pointerId };
});

document.addEventListener("pointermove", event => {
  if (!press || press.pointer !== event.pointerId) return;
  const { handle, x, y } = press;
  const card = handle.closest("[data-card]").dataset.card;
  if (!gesture) {
    if (Math.hypot(x - event.clientX, y - event.clientY) < 6) return;
    widget.setPointerCapture(event.pointerId);
    if (handle.dataset.width || handle.dataset.heightHandle) {
      gesture = { type: handle.dataset.heightHandle ? "height" : "resize", card,
        snapshot: structuredClone(draft), pointer: event.pointerId, initialHeight: handle.closest("[data-card]").offsetHeight };
    } else {
      const key = handle.dataset.itemHandle;
      startMove(key ? "item" : "card", card, key, event, handle.closest(key ? "[data-item]" : "[data-card]"));
    }
  }
  if (gesture.type === "height") {
    const entry = draft.find(item => item.id === card);
    const next = Math.max(120, Math.min(560, Math.round(gesture.initialHeight + event.clientY - y)));
    if (entry.height !== next) {
      entry.height = next;
      renderGrid();
    }
    return;
  }
  if (gesture.type === "resize") {
    const entry = draft.find(item => item.id === card);
    const original = gesture.snapshot.find(item => item.id === card);
    const delta = (event.clientX - x) * (handle.dataset.side === "left" ? -1 : 1);
    const start = cardWidth(original);
    const next = delta >= 34 ? (start === 1 ? 2 : 4) : delta <= -34
      ? (start === 4 ? 2 : canBeCompact(original) ? 1 : 2) : start;
    if (cardWidth(entry) !== next) {
      resizeCard(entry, next);
      renderGrid(true);
    }
    return;
  }
  moveGhost(event);
  const hit = document.elementFromPoint(event.clientX, event.clientY);
  if (gesture.type === "card") {
    reorderCard(hit?.closest("[data-card]")?.dataset.card, event);
  } else {
    const next = itemTarget(hit, event.clientX, event.clientY);
    grid.querySelector(".is-target")?.classList.remove("is-target");
    next?.classList.add("is-target");
  }
  const edge = 54;
  if (event.clientY < edge) window.scrollBy(0, -12);
  else if (event.clientY > innerHeight - edge) window.scrollBy(0, 12);
});

document.addEventListener("pointerup", event => {
  if (!press || press.pointer !== event.pointerId) return;
  press = null;
  if (!gesture) return;
  const hit = document.elementFromPoint(event.clientX, event.clientY);
  const target = gesture.type === "item" ? itemTarget(hit, event.clientX, event.clientY) : null;
  const valid = gesture.type === "height" || gesture.type === "resize" || (gesture.type === "card" ? grid.contains(hit) : !!target);
  finishMove(valid, target);
}, true);

document.addEventListener("pointercancel", event => {
  if (press?.pointer !== event.pointerId) return;
  press = null;
  finishMove(false);
});

document.addEventListener("keydown", event => {
  if (event.key !== "Escape" || dialog.open || !draft) return;
  event.preventDefault();
  if (gesture) finishMove(false);
  else stopEditing(false);
});

function stopEditing(apply) {
  if (gesture) finishMove(false);
  if (apply) {
    saved = draft;
    try { localStorage.setItem(storageKey, JSON.stringify(saved)); } catch { /* 저장소 제한 환경에서 현재 시연 유지 */ }
  }
  draft = null;
  render();
  toolbar.querySelector("button").focus();
  status.textContent = apply ? "배치를 적용했습니다." : "편집을 취소했습니다.";
}

toolbar.addEventListener("click", event => {
  const action = event.target.closest("button")?.dataset.command;
  if (action === "edit") {
    draft = structuredClone(saved);
    render();
    grid.querySelector("[data-card-handle]")?.focus();
  } else if (action === "apply" || action === "cancel") {
    stopEditing(action === "apply");
  } else if (action === "items") {
    if (gesture) finishMove(false);
    const visible = new Set(draft.flatMap(card => card.keys));
    const available = [...items.values()].filter(item => !visible.has(item.key));
    dialog.querySelector(".available-items").innerHTML = available.length ? available.map(item =>
      `<button type="button" class="layout-button" data-add="${item.key}"><span>${item.label}</span><small>${deviceById.get(item.device).title}</small></button>`).join("") :
      "<p>추가할 수 있는 항목이 없습니다.</p>";
    dialog.showModal();
  }
});

dialog.addEventListener("click", event => {
  const button = event.target.closest("button");
  if (button?.dataset.command === "close-items") dialog.close();
  if (!button?.dataset.add) return;
  const item = items.get(button.dataset.add);
  const card = draft.find(entry => entry.id === item.device);
  if (card) card.keys.push(item.key);
  else draft.push({ id: item.device, wide: false, keys: [item.key] });
  dialog.close();
  renderGrid();
  grid.querySelector(`[data-item-handle="${item.key}"]`)?.focus();
});

grid.addEventListener("click", event => {
  const button = event.target.closest("button");
  if (!button) return;
  if (!draft) {
    const key = button.dataset.power || button.dataset.for;
    if (!key) return;
    const item = items.get(key);
    if (button.dataset.power) item.value = !item.value;
    else item.value = Math.min(30, Math.max(16, item.value + Number(button.dataset.step)));
    renderGrid();
    const next = button.dataset.power ? `[data-power="${key}"]` :
      `[data-for="${key}"][data-step="${button.dataset.step}"]`;
    grid.querySelector(next)?.focus({ preventScroll: true });
    return;
  }
  if (gesture && !gesture.pointer) {
    if (gesture.type === "card" && button.dataset.placeCard) {
      reorderCard(button.dataset.placeCard);
      finishMove(true);
    } else if (gesture.type === "item" && button.matches("[data-insert], [data-split]")) {
      finishMove(true, button);
    }
  } else if (!gesture) {
    if (button.dataset.cardHandle || button.dataset.itemHandle) {
      startMove(button.dataset.cardHandle ? "card" : "item", button.closest("[data-card]").dataset.card, button.dataset.itemHandle);
    } else if (button.dataset.width) {
      const card = draft.find(item => item.id === button.dataset.width);
      const width = cardWidth(card);
      resizeCard(card, width === 4 ? 2 : width === 2 && canBeCompact(card) ? 1 : 4);
      renderGrid(true);
      grid.querySelector(`[data-width="${card.id}"][data-side="${button.dataset.side}"]`)?.focus();
    } else if (button.dataset.heightHandle) {
      const card = draft.find(item => item.id === button.dataset.heightHandle);
      card.height = card.height ? null : Math.min(560, button.closest("[data-card]").offsetHeight + 100);
      renderGrid();
      grid.querySelector(`[data-height-handle="${card.id}"]`)?.focus();
    }
  }
});

grid.addEventListener("change", event => {
  const key = event.target.dataset.select;
  if (!draft && key) items.get(key).value = event.target.value;
});

render();
