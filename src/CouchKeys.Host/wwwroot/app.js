// CouchKeys dashboard: game selector, the built-in keyboard, and game profiles.
// Keyboard layout is in key units (1u = one standard key). The stage is scaled to fit the screen.

// Frame padding around the keys, in units.
const PAD = 0.5;
// Keyboard size in units: 15 columns of main keys, then nav and numpad. Rows 0 to 5.5 plus one unit.
const KB_W = 23.5;
const KB_H = 6.5;
// Keys may be taller than wide, up to this ratio, to use the vertical space.
const MAX_STRETCH = 1.6;
// Heartbeat interval in ms. The Host releases held keys if beats stop.
const BEAT_MS = 2000;
// Protocol version sent in hello. Must match the Host.
const PROTOCOL_VERSION = 2;
// Built-in keyboard profile id on the Host.
const KEYBOARD_ID = 'builtin-keyboard';

const KEYS = [];

// Adds a row. Each item is [code, label, width, altLegend]. A null code is a spacer.
function row(y, x, items) {
  for (const [code, label = '', w = 1, alt = ''] of items) {
    if (code) KEYS.push({ code, label, alt, x, y, w, h: 1 });
    x += w;
  }
}

function keyNamed(code) {
  return KEYS.find((k) => k.code === code);
}

// Function row. Pause is left blank because it is not supported yet.
row(0, 0, [
  ['Escape', 'Esc'], [null, '', 1],
  ['F1', 'F1'], ['F2', 'F2'], ['F3', 'F3'], ['F4', 'F4'], [null, '', 0.5],
  ['F5', 'F5'], ['F6', 'F6'], ['F7', 'F7'], ['F8', 'F8'], [null, '', 0.5],
  ['F9', 'F9'], ['F10', 'F10'], ['F11', 'F11'], ['F12', 'F12'],
]);
row(0, 15.5, [['PrintScreen', 'PrtSc'], ['ScrollLock', 'ScrLk']]);

// Number row
row(1.5, 0, [
  ['Backquote', '`', 1, '~'], ['Digit1', '1', 1, '!'], ['Digit2', '2', 1, '@'],
  ['Digit3', '3', 1, '#'], ['Digit4', '4', 1, '$'], ['Digit5', '5', 1, '%'],
  ['Digit6', '6', 1, '^'], ['Digit7', '7', 1, '&'], ['Digit8', '8', 1, '*'],
  ['Digit9', '9', 1, '('], ['Digit0', '0', 1, ')'], ['Minus', '-', 1, '_'],
  ['Equal', '=', 1, '+'], ['Backspace', 'Backspace', 2],
]);
row(1.5, 15.5, [['Insert', 'Ins'], ['Home', 'Home'], ['PageUp', 'PgUp']]);
row(1.5, 19.5, [['NumLock', 'Num'], ['NumpadDivide', '/'], ['NumpadMultiply', '*'], ['NumpadSubtract', '-']]);

// Top letter row
row(2.5, 0, [
  ['Tab', 'Tab', 1.5],
  ['KeyQ', 'Q'], ['KeyW', 'W'], ['KeyE', 'E'], ['KeyR', 'R'], ['KeyT', 'T'],
  ['KeyY', 'Y'], ['KeyU', 'U'], ['KeyI', 'I'], ['KeyO', 'O'], ['KeyP', 'P'],
  ['BracketLeft', '[', 1, '{'], ['BracketRight', ']', 1, '}'],
  ['Backslash', '\\', 1.5, '|'],
]);
row(2.5, 15.5, [['Delete', 'Del'], ['End', 'End'], ['PageDown', 'PgDn']]);
row(2.5, 19.5, [['Numpad7', '7'], ['Numpad8', '8'], ['Numpad9', '9'], ['NumpadAdd', '+']]);
keyNamed('NumpadAdd').h = 2;

// Home row
row(3.5, 0, [
  ['CapsLock', 'Caps', 1.75],
  ['KeyA', 'A'], ['KeyS', 'S'], ['KeyD', 'D'], ['KeyF', 'F'], ['KeyG', 'G'],
  ['KeyH', 'H'], ['KeyJ', 'J'], ['KeyK', 'K'], ['KeyL', 'L'],
  ['Semicolon', ';', 1, ':'], ['Quote', "'", 1, '"'],
  ['Enter', 'Enter', 2.25],
]);
row(3.5, 19.5, [['Numpad4', '4'], ['Numpad5', '5'], ['Numpad6', '6']]);

// Shift row
row(4.5, 0, [
  ['ShiftLeft', 'Shift', 2.25],
  ['KeyZ', 'Z'], ['KeyX', 'X'], ['KeyC', 'C'], ['KeyV', 'V'], ['KeyB', 'B'],
  ['KeyN', 'N'], ['KeyM', 'M'],
  ['Comma', ',', 1, '<'], ['Period', '.', 1, '>'], ['Slash', '/', 1, '?'],
  ['ShiftRight', 'Shift', 2.75],
]);
row(4.5, 16.5, [['ArrowUp', '\u2191']]);
row(4.5, 19.5, [['Numpad1', '1'], ['Numpad2', '2'], ['Numpad3', '3'], ['NumpadEnter', 'Enter']]);
keyNamed('NumpadEnter').h = 2;

// Bottom row
row(5.5, 0, [
  ['ControlLeft', 'Ctrl', 1.25], ['MetaLeft', 'Win', 1.25], ['AltLeft', 'Alt', 1.25],
  ['Space', '', 6.25],
  ['AltRight', 'Alt', 1.25], ['MetaRight', 'Win', 1.25], ['ContextMenu', 'Menu', 1.25],
  ['ControlRight', 'Ctrl', 1.25],
]);
row(5.5, 15.5, [['ArrowLeft', '\u2190'], ['ArrowDown', '\u2193'], ['ArrowRight', '\u2192']]);
row(5.5, 19.5, [['Numpad0', '0', 2], ['NumpadDecimal', '.']]);

// ---- State ----
const $ = (sel) => document.querySelector(sel);
const titleEl = $('#title');
const statusEl = $('#status');
const gamesBtn = $('#games-btn');
const selectorView = $('#selector');
const keyboardView = $('#keyboard-view');
const profileView = $('#profile-view');
const gameList = $('#game-list');
const gamesNote = $('#games-note');
const stage = $('#stage');
const frame = $('#case');
const profileStage = $('#profile-stage');
const profileCanvas = $('#profile-canvas');
const pairView = $('#pair-view');
const pairForm = $('#pair-form');
const pairCode = $('#pair-code');
const pairName = $('#pair-name');
const pairError = $('#pair-error');
const pairSubmit = $('#pair-submit');
const VIEWS = [selectorView, keyboardView, profileView, pairView];

let socket = null;
let beatTimer = null;
let connectionText = 'Connecting...';
let statusTimer = null;
let reconnectTimer = null;

// The game or keyboard that is open: { id, name, kind: 'keyboard' | 'profile', json, pageId }.
let current = null;

// Every active touch: pointerId -> { control, el, kind, x, y, axis }. The Host releases keys per pointer.
const pointers = new Map();

// Modifiers latch on tap: they stay down until the next regular key is released, or until tapped again.
// Maps control id -> element.
const MODIFIERS = new Set(['ShiftLeft', 'ShiftRight', 'ControlLeft', 'ControlRight', 'AltLeft', 'AltRight', 'MetaLeft', 'MetaRight']);
const latched = new Map();

// Keyboard key elements, built once.
const keyEls = new Map();

// ---- Connection ----
function isOpen() {
  return socket !== null && socket.readyState === WebSocket.OPEN;
}

function send(message) {
  if (isOpen()) socket.send(JSON.stringify(message));
}

function sendHello() {
  // The token lets the Host admit this connection even if the browser dropped the device cookie.
  send({ type: 'hello', version: PROTOCOL_VERSION, token: savedToken() ?? undefined });
}

function showStatus(text) {
  statusEl.textContent = text;
}

function flashStatus(text) {
  showStatus(text);
  clearTimeout(statusTimer);
  statusTimer = setTimeout(() => showStatus(connectionText), 4000);
}

function connect() {
  const scheme = location.protocol === 'https:' ? 'wss' : 'ws';
  const ws = new WebSocket(`${scheme}://${location.host}/ws`);
  socket = ws;

  ws.onopen = () => {
    sendHello();
    // A new connection starts with no profile on the Host, so select the open one again.
    if (current) send({ type: 'selectProfile', profileId: current.id });
    connectionText = 'Connected';
    showStatus(connectionText);
    clearInterval(beatTimer);
    beatTimer = setInterval(() => send({ type: 'heartbeat' }), BEAT_MS);
  };

  ws.onmessage = (event) => {
    let message;
    try { message = JSON.parse(event.data); } catch { return; }
    onMessage(message);
  };

  ws.onclose = (event) => {
    clearInterval(beatTimer);
    socket = null;
    clearLocal();
    // 4401: the Host revoked this iPad. Stop and ask for a new pairing instead of reconnecting.
    if (event.code === 4401) {
      showPairing();
      return;
    }
    connectionText = 'Reconnecting...';
    showStatus(connectionText);
    reconnectTimer = setTimeout(resume, 1500);
  };
}

// ---- Pairing ----
// The iPad stays paired until the PC removes it. Its token is kept here and also in an HttpOnly cookie.
const TOKEN_KEY = 'couchkeys.deviceToken';

function savedToken() {
  try { return localStorage.getItem(TOKEN_KEY); } catch { return null; }
}

function saveToken(token) {
  try { localStorage.setItem(TOKEN_KEY, token); } catch { /* the device cookie still keeps it paired */ }
}

function forgetToken() {
  try { localStorage.removeItem(TOKEN_KEY); } catch { /* nothing to clear */ }
}

// Returns 'ok' if this iPad is paired, 'unpaired' if not, or null if the Host cannot be reached.
// A saved token is sent too, so the device cookie comes back if the browser dropped it.
async function checkSession() {
  try {
    const token = savedToken();
    const res = await fetch('/api/session', { cache: 'no-store', headers: token ? { Authorization: `Bearer ${token}` } : {} });
    if (res.status === 401) return 'unpaired';
    return res.ok ? 'ok' : null;
  } catch {
    return null;
  }
}

function showOnly(view) {
  for (const v of VIEWS) v.hidden = v !== view;
}

function enterDashboard() {
  connect();
  showSelector();
}

function stopConnection() {
  clearInterval(beatTimer);
  clearTimeout(reconnectTimer);
  if (socket) {
    const ws = socket;
    socket = null;
    ws.onclose = null;
    ws.close();
  }
}

// Shows the code entry screen. Reconnecting stops, since the Host will not accept this iPad until it pairs.
function showPairing() {
  forgetToken();
  stopConnection();
  clearLocal();
  current = null;
  showOnly(pairView);
  gamesBtn.hidden = true;
  titleEl.textContent = 'CouchKeys';
  document.body.classList.add('home');
  showStatus('Not paired');
  pairCode.focus();
}

// Reconnects after the link drops. Checks pairing first, so an unpaired iPad lands on the code screen.
async function resume() {
  const state = await checkSession();
  if (state === 'unpaired') showPairing();
  else connect();
}

// Opens the dashboard only for a paired iPad. A Host that is not reachable yet is retried.
async function start() {
  const state = await checkSession();
  if (state === 'ok') {
    enterDashboard();
  } else if (state === 'unpaired') {
    showPairing();
  } else {
    showStatus('Connecting...');
    setTimeout(start, 1500);
  }
}

pairCode.addEventListener('input', () => {
  pairCode.value = pairCode.value.replace(/\D/g, '').slice(0, 6);
});

pairForm.addEventListener('submit', async (e) => {
  e.preventDefault();
  pairError.textContent = '';
  const code = pairCode.value;
  if (code.length !== 6) {
    pairError.textContent = 'Enter the 6-digit code shown on the PC.';
    return;
  }

  pairSubmit.disabled = true;
  try {
    const res = await fetch('/api/pair', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      cache: 'no-store',
      body: JSON.stringify({ code, name: pairName.value.trim() }),
    });
    const data = await res.json().catch(() => ({}));
    if (!res.ok) {
      pairError.textContent = data.error || `Pairing failed (HTTP ${res.status}).`;
      pairCode.select();
      return;
    }

    saveToken(data.token);
    pairCode.value = '';
    enterDashboard();
  } catch {
    pairError.textContent = 'Could not reach the PC. Check that CouchKeys is running.';
  } finally {
    pairSubmit.disabled = false;
  }
});

function onMessage(message) {
  switch (message.type) {
    case 'profileSelected':
      if (current?.kind === 'profile' && message.profileId === current.id) renderPage(message.pageId);
      break;
    case 'pageSelected':
      renderPage(message.pageId);
      break;
    case 'error':
      flashStatus(message.message);
      break;
  }
}

// ---- Input ----
// Starts a press for one pointer. The Host holds the key(s) for this control until endPointer.
function holdControl(control, el, e, kind) {
  if (!isOpen() || pointers.has(e.pointerId)) return false;
  pointers.set(e.pointerId, { control, el, kind, x: e.clientX, y: e.clientY, axis: el.dataset.axis });
  el.classList.add('down');
  send({ type: 'controlDown', control, pointerId: e.pointerId });
  return true;
}

function endPointer(pointerId) {
  const p = pointers.get(pointerId);
  if (!p) return;
  pointers.delete(pointerId);
  p.el.classList.remove('down');
  send({ type: 'controlUp', pointerId });
  if (p.kind === 'key') unlatchAll();
}

// Tapping a modifier latches it down, or releases it if it is already latched. The Host toggles on every controlDown.
function toggleLatch(control, el) {
  if (!isOpen()) return;
  if (latched.has(control)) {
    unlatch(control);
    return;
  }
  latched.set(control, el);
  el.classList.add('latched');
  send({ type: 'controlDown', control });
}

function unlatch(control) {
  const el = latched.get(control);
  latched.delete(control);
  el?.classList.remove('latched');
  send({ type: 'controlDown', control });
}

function unlatchAll() {
  for (const control of [...latched.keys()]) unlatch(control);
}

// Clears visual and local state without sending anything (used when the socket drops or the page changes).
function clearLocal() {
  for (const p of pointers.values()) p.el.classList.remove('down');
  pointers.clear();
  for (const el of latched.values()) el.classList.remove('latched');
  latched.clear();
}

// Releases every key held from this dashboard.
function releaseAll() {
  clearLocal();
  send({ type: 'releaseAll' });
}

// Slider drag: pixels moved in reference-canvas units, so pixelsPerPulse means the same on any screen.
function sliderDelta(p, e) {
  const canvas = profileCanvas.getBoundingClientRect();
  const scaleX = current.json.display.referenceWidth / canvas.width;
  const scaleY = current.json.display.referenceHeight / canvas.height;
  const delta = p.axis === 'x'
    ? (e.clientX - p.x) * scaleX
    : (p.y - e.clientY) * scaleY; // dragging up increases a vertical slider
  p.x = e.clientX;
  p.y = e.clientY;
  return delta;
}

// ---- Keyboard build and layout ----
function buildKeyboard() {
  for (const k of KEYS) {
    const el = document.createElement('button');
    el.type = 'button';
    el.className = 'key' + (k.label.length > 1 ? ' mod' : '');
    el.dataset.code = k.code;
    el.setAttribute('aria-label', k.code);
    el.style.setProperty('--x', k.x + PAD);
    el.style.setProperty('--y', k.y + PAD);
    el.style.setProperty('--w', k.w);
    el.style.setProperty('--h', k.h);

    if (k.alt) {
      const alt = document.createElement('span');
      alt.className = 'alt';
      alt.textContent = k.alt;
      el.append(alt);
    }
    el.append(document.createTextNode(k.label));

    el.addEventListener('pointerdown', (e) => {
      e.preventDefault();
      if (MODIFIERS.has(k.code)) {
        toggleLatch(k.code, el);
        return;
      }
      el.setPointerCapture(e.pointerId);
      holdControl(k.code, el, e, 'key');
    });
    el.addEventListener('pointerup', (e) => endPointer(e.pointerId));
    el.addEventListener('pointercancel', (e) => endPointer(e.pointerId));
    el.addEventListener('lostpointercapture', (e) => endPointer(e.pointerId));

    keyEls.set(k.code, el);
    frame.append(el);
  }
}

function layoutKeyboard() {
  const availW = stage.clientWidth;
  const availH = stage.clientHeight;
  if (availW === 0 || availH === 0) return;

  const totalW = KB_W + 2 * PAD;
  const totalH = KB_H + 2 * PAD;
  const sx = availW / totalW;
  const sy = Math.min(availH / totalH, sx * MAX_STRETCH);

  frame.style.width = `${totalW * sx}px`;
  frame.style.height = `${totalH * sy}px`;
  frame.style.setProperty('--sx', `${sx}px`);
  frame.style.setProperty('--sy', `${sy}px`);
  frame.style.setProperty('--gap', `${sx * 0.06}px`);
}

// ---- Game profiles ----
// Shows one page of the open profile. Controls are placed by their normalized bounds.
function renderPage(pageId) {
  const page = current?.json?.pages.find((p) => p.id === pageId);
  if (!page) return;
  clearLocal();
  current.pageId = pageId;
  profileCanvas.replaceChildren();
  for (const control of page.controls) {
    profileCanvas.append(makeControl(control));
  }
}

function makeControl(c) {
  const el = document.createElement(c.type === 'label' ? 'div' : 'button');
  el.className = `control ${c.type}`;
  el.dataset.control = c.id;
  if (c.type === 'slider') el.dataset.axis = c.bounds.width >= c.bounds.height ? 'x' : 'y';
  el.style.left = `${c.bounds.x * 100}%`;
  el.style.top = `${c.bounds.y * 100}%`;
  el.style.width = `${c.bounds.width * 100}%`;
  el.style.height = `${c.bounds.height * 100}%`;
  el.textContent = c.label || '';
  if (c.accessibleLabel) el.setAttribute('aria-label', c.accessibleLabel);

  const enabled = c.enabled !== false;
  if (c.type === 'label' || !enabled) {
    el.classList.add(enabled ? 'static' : 'disabled');
    return el;
  }

  el.addEventListener('pointerdown', (e) => {
    e.preventDefault();
    el.setPointerCapture(e.pointerId);
    holdControl(c.id, el, e, c.type);
  });
  el.addEventListener('pointermove', (e) => {
    const p = pointers.get(e.pointerId);
    if (!p || p.kind !== 'slider') return;
    const delta = sliderDelta(p, e);
    if (delta !== 0) send({ type: 'controlMove', pointerId: e.pointerId, delta });
  });
  el.addEventListener('pointerup', (e) => endPointer(e.pointerId));
  el.addEventListener('pointercancel', (e) => endPointer(e.pointerId));
  el.addEventListener('lostpointercapture', (e) => endPointer(e.pointerId));
  return el;
}

// ---- Game selector ----
function makeTile(name, desc, version, onPick) {
  const tile = document.createElement('button');
  tile.type = 'button';
  tile.className = 'tile';

  const nameEl = document.createElement('span');
  nameEl.className = 'name';
  nameEl.textContent = name;
  tile.append(nameEl);

  if (desc) {
    const descEl = document.createElement('span');
    descEl.className = 'desc';
    descEl.textContent = desc;
    tile.append(descEl);
  }
  if (version) {
    const verEl = document.createElement('span');
    verEl.className = 'ver';
    verEl.textContent = `Version ${version}`;
    tile.append(verEl);
  }

  tile.addEventListener('click', onPick);
  return tile;
}

async function loadGames() {
  gameList.replaceChildren();
  gamesNote.textContent = 'Loading games...';
  gameList.append(makeTile('Full Keyboard', 'All Keyboard keys in one page, no game profile', '', () => openGame(KEYBOARD_ID, 'Full Keyboard')));

  try {
    const res = await fetch('/api/games', { cache: 'no-store' });
    if (res.status === 401) { showPairing(); return; }
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    const data = await res.json();
    const games = data.games || [];
    const errors = data.errors || [];

    for (const g of games) {
      gameList.append(makeTile(g.name, g.description, g.version, () => openGame(g.id, g.name)));
    }

    const parts = [];
    if (games.length === 0) {
      parts.push('No game profiles found. Put a profile .json file anywhere in the Games folder next to CouchKeys.Host.exe.');
    } else {
      parts.push('Select a dashboard profile.');
    }
    if (errors.length > 0) parts.push(`Skipped: ${errors.join('; ')}`);
    gamesNote.textContent = parts.join(' ');
  } catch {
    gamesNote.textContent = 'Could not load games from the Host.';
  }
}

function showSelector() {
  releaseAll();
  current = null;
  showOnly(selectorView);
  gamesBtn.hidden = true;
  titleEl.textContent = 'CouchKeys';
  document.body.classList.add('home');
  loadGames();
}

// Opens the built-in keyboard or a game profile and tells the Host which one is active.
async function openGame(id, name) {
  let json = null;
  if (id !== KEYBOARD_ID) {
    try {
      const res = await fetch(`/api/games/${encodeURIComponent(id)}`, { cache: 'no-store' });
      if (res.status === 401) { showPairing(); return; }
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      json = await res.json();
    } catch {
      flashStatus(`Could not load ${name}.`);
      return;
    }
  }

  releaseAll();
  current = { id, name, kind: id === KEYBOARD_ID ? 'keyboard' : 'profile', json, pageId: null };
  showOnly(current.kind === 'keyboard' ? keyboardView : profileView);
  gamesBtn.hidden = false;
  titleEl.textContent = name;
  document.body.classList.remove('home');
  if (current.kind === 'keyboard') layoutKeyboard();
  send({ type: 'selectProfile', profileId: id });
}

// ---- Startup ----
gamesBtn.addEventListener('click', showSelector);

// Release held keys when the page loses focus or is hidden, so nothing sticks.
window.addEventListener('blur', () => { if (isOpen()) releaseAll(); });
document.addEventListener('visibilitychange', () => {
  if (document.hidden && isOpen()) releaseAll();
});
document.addEventListener('contextmenu', (e) => e.preventDefault());

// Measures the header strip so the views can reserve it. Views shrink to fit below it.
const hudEls = document.querySelectorAll('.hud');
function measureTopInset() {
  let bottom = 0;
  for (const el of hudEls) bottom = Math.max(bottom, el.getBoundingClientRect().bottom);
  document.documentElement.style.setProperty('--top-inset', `${Math.ceil(bottom) + 8}px`);
}
const hudObserver = new ResizeObserver(measureTopInset);
for (const el of hudEls) hudObserver.observe(el);
measureTopInset();

buildKeyboard();
new ResizeObserver(layoutKeyboard).observe(stage);
start();
