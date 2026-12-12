// Pure profile model for the CouchKeys Designer: key catalog, defaults, ids, validation.
// No DOM access, so it can be tested with Node. Keep in sync with schemas/game-profile-1.0.schema.json.

export const SCHEMA_VERSION = "1.0";
export const MIN_SIZE = 0.02;
// Physical screen size used for touch advisories (landscape width x height, inches).
export const SCREEN_INCHES = { landscape: [7.5, 6], portrait: [6, 7.5] };

// Largest reference canvas: the iPad 9.7-inch screen in native pixels (2048 x 1536), swapped for portrait.
export function displayLimits(orientation) {
  return orientation === "portrait"
    ? { maxWidth: 1536, maxHeight: 2048 }
    : { maxWidth: 2048, maxHeight: 1536 };
}
export const MIN_TOUCH_INCHES = 0.4;
export const CONTROL_TYPES = ["button", "label", "pageLink", "slider"];
export const ACTION_TYPES = ["none", "key", "keyChord", "pageNavigation"];
export const BEHAVIORS = ["tap", "hold", "repeat", "toggle"];
export const CHORD_BEHAVIORS = ["tap", "hold"];

// KeyboardEvent.code names, identical to the Host's Controls map.
export const KEY_CODES = [
  "Escape", "Digit1", "Digit2", "Digit3", "Digit4", "Digit5", "Digit6", "Digit7", "Digit8", "Digit9", "Digit0",
  "Minus", "Equal", "Backspace", "Tab", "KeyQ", "KeyW", "KeyE", "KeyR", "KeyT", "KeyY", "KeyU", "KeyI", "KeyO", "KeyP",
  "BracketLeft", "BracketRight", "Enter", "ControlLeft", "KeyA", "KeyS", "KeyD", "KeyF", "KeyG", "KeyH", "KeyJ", "KeyK", "KeyL",
  "Semicolon", "Quote", "Backquote", "ShiftLeft", "Backslash", "KeyZ", "KeyX", "KeyC", "KeyV", "KeyB", "KeyN", "KeyM",
  "Comma", "Period", "Slash", "ShiftRight", "NumpadMultiply", "AltLeft", "Space", "CapsLock",
  "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12",
  "NumLock", "ScrollLock", "Numpad7", "Numpad8", "Numpad9", "NumpadSubtract", "Numpad4", "Numpad5", "Numpad6", "NumpadAdd",
  "Numpad1", "Numpad2", "Numpad3", "Numpad0", "NumpadDecimal", "NumpadEnter", "ControlRight", "NumpadDivide", "PrintScreen",
  "AltRight", "Home", "ArrowUp", "PageUp", "ArrowLeft", "ArrowRight", "End", "ArrowDown", "PageDown", "Insert", "Delete",
  "MetaLeft", "MetaRight", "ContextMenu",
];

export const MODIFIER_CODES = ["ControlLeft", "ControlRight", "ShiftLeft", "ShiftRight", "AltLeft", "AltRight", "MetaLeft", "MetaRight"];

// Modifier checkboxes in the inspector map to the left-hand code.
export const CHORD_MODIFIERS = [
  { code: "ControlLeft", label: "Ctrl" },
  { code: "ShiftLeft", label: "Shift" },
  { code: "AltLeft", label: "Alt" },
  { code: "MetaLeft", label: "Win" },
];

const KEY_LABELS = {
  Escape: "Esc", Backspace: "Bksp", Enter: "Enter", Space: "Space", Tab: "Tab", CapsLock: "Caps",
  ControlLeft: "Ctrl L", ControlRight: "Ctrl R", ShiftLeft: "Shift L", ShiftRight: "Shift R",
  AltLeft: "Alt L", AltRight: "Alt R", MetaLeft: "Win L", MetaRight: "Win R", ContextMenu: "Menu",
  ArrowUp: "Up", ArrowDown: "Down", ArrowLeft: "Left", ArrowRight: "Right",
  PageUp: "PgUp", PageDown: "PgDn", Insert: "Ins", Delete: "Del", PrintScreen: "PrtSc",
  ScrollLock: "ScrLk", NumLock: "NumLk", Minus: "-", Equal: "=", BracketLeft: "[", BracketRight: "]",
  Backslash: "\\", Semicolon: ";", Quote: "'", Backquote: "`", Comma: ",", Period: ".", Slash: "/",
  NumpadMultiply: "Num *", NumpadDivide: "Num /", NumpadSubtract: "Num -", NumpadAdd: "Num +",
  NumpadDecimal: "Num .", NumpadEnter: "Num Enter",
};

export function keyLabel(code) {
  if (!code) return "";
  if (KEY_LABELS[code]) return KEY_LABELS[code];
  if (/^Key[A-Z]$/.test(code)) return code.slice(3);
  if (/^Digit\d$/.test(code)) return code.slice(5);
  if (/^Numpad\d$/.test(code)) return "Num " + code.slice(6);
  return code;
}

export function keyGroup(code) {
  if (/^Key[A-Z]$/.test(code)) return "Letters";
  if (/^Digit\d$/.test(code)) return "Numbers";
  if (/^F\d+$/.test(code)) return "Function";
  if (/^Numpad/.test(code)) return "Numpad";
  if (/^(Control|Shift|Alt|Meta)/.test(code)) return "Modifiers";
  if (/^(Arrow|Home|End|Page|Insert|Delete)/.test(code)) return "Navigation";
  if (/^(Minus|Equal|Bracket|Backslash|Semicolon|Quote|Backquote|Comma|Period|Slash)/.test(code)) return "Punctuation";
  return "Editing and system";
}

export const KEY_GROUP_ORDER = ["Letters", "Numbers", "Function", "Navigation", "Editing and system", "Punctuation", "Numpad", "Modifiers"];

const KEY_SET = new Set(KEY_CODES);
const MODIFIER_SET = new Set(MODIFIER_CODES);
const ID_PATTERN = /^[a-z0-9][a-z0-9-]*$/;

export function emptyProfile(name = "New Game", id = "new-game") {
  return {
    schemaVersion: SCHEMA_VERSION,
    id,
    name,
    version: "1.0.0",
    defaultPageId: "main",
    display: { orientation: "landscape", referenceWidth: 1280, referenceHeight: 1024 },
    pages: [{ id: "main", name: "Main", controls: [] }],
  };
}

export function slugify(text, fallback = "profile") {
  const slug = String(text || "")
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-+|-+$/g, "")
    .slice(0, 60);
  return slug || fallback;
}

// Smallest "<prefix>-<n>" not present in the used set.
export function nextId(prefix, used) {
  let n = 1;
  while (used.has(`${prefix}-${n}`)) n++;
  return `${prefix}-${n}`;
}

export function allControlIds(profile) {
  const ids = new Set();
  for (const page of profile.pages || []) for (const c of page.controls || []) ids.add(c.id);
  return ids;
}

export function findPage(profile, pageId) {
  return (profile.pages || []).find((p) => p.id === pageId) || null;
}

export function findControl(profile, controlId) {
  for (const page of profile.pages || []) {
    const index = (page.controls || []).findIndex((c) => c.id === controlId);
    if (index >= 0) return { page, index, control: page.controls[index] };
  }
  return null;
}

export function isKeyObject(key) {
  return !!key && key.mode === "physicalKey" && KEY_SET.has(key.code);
}

export function describeAction(action, profile) {
  if (!action) return "Not configured";
  switch (action.type) {
    case "key": {
      const base = keyLabel(action.key?.code);
      return action.behavior && action.behavior !== "tap" ? `${base} (${action.behavior})` : base;
    }
    case "keyChord": {
      const mods = (action.modifiers || []).map((m) => keyLabel(m).replace(/ [LR]$/, ""));
      return [...mods, keyLabel(action.key?.code)].join("+");
    }
    case "pageNavigation": {
      const page = profile ? findPage(profile, action.pageId) : null;
      return `Go to ${page ? page.name : action.pageId}`;
    }
    case "macro":
      return `Macro (${(action.steps || []).length} steps)`;
    case "relativeSlider":
      return "Relative slider";
    default:
      return `Unknown (${action.type})`;
  }
}

function boundsIssues(bounds, where, push) {
  if (!bounds || typeof bounds !== "object") {
    push("error", where, "Bounds are missing.");
    return;
  }
  const { x, y, width, height } = bounds;
  const numeric = [x, y, width, height].every((v) => typeof v === "number" && Number.isFinite(v));
  if (!numeric) {
    push("error", where, "Bounds must be numbers.");
    return;
  }
  if (x < 0 || y < 0 || x > 1 || y > 1) push("error", where, "Position must be between 0 and 1.");
  if (width <= 0 || height <= 0) push("error", where, "Width and height must be greater than 0.");
  if (width > 1 || height > 1) push("error", where, "Width and height must be at most 1.");
  if (x + width > 1 + 1e-9 || y + height > 1 + 1e-9) push("error", where, "Control extends past the page edge.");
}

function keyIssues(key, where, push) {
  if (!key || key.mode !== "physicalKey") {
    push("error", where, "Key must use mode physicalKey.");
  } else if (!KEY_SET.has(key.code)) {
    push("error", where, `Unknown key code "${key.code}".`);
  }
}

function actionIssues(action, profile, where, push) {
  if (!action || typeof action !== "object") return;
  switch (action.type) {
    case "key":
      keyIssues(action.key, where, push);
      if (!BEHAVIORS.includes(action.behavior)) push("error", where, "Key behavior is invalid.");
      if (action.behavior === "repeat") {
        const r = action.repeat;
        if (!r || !(r.initialDelayMs >= 0) || !(r.intervalMs >= 10)) {
          push("error", where, "Repeat needs initialDelayMs and intervalMs (at least 10 ms).");
        }
      }
      break;
    case "keyChord":
      if (!Array.isArray(action.modifiers) || action.modifiers.length === 0) {
        push("error", where, "Key chord needs at least one modifier.");
      } else {
        if (action.modifiers.some((m) => !MODIFIER_SET.has(m))) push("error", where, "Key chord has an invalid modifier.");
        if (new Set(action.modifiers).size !== action.modifiers.length) push("error", where, "Key chord repeats a modifier.");
      }
      keyIssues(action.key, where, push);
      if (!CHORD_BEHAVIORS.includes(action.behavior)) push("error", where, "Key chord behavior must be tap or hold.");
      break;
    case "pageNavigation":
      if (!findPage(profile, action.pageId)) push("error", where, `Target page "${action.pageId}" does not exist.`);
      break;
    case "macro":
      if (!Array.isArray(action.steps) || action.steps.length === 0) {
        push("error", where, "Macro needs at least one step.");
      }
      break;
    case "relativeSlider":
      break;
    default:
      push("error", where, `Unknown action type "${action.type}".`);
  }
}

// Returns [{ severity: "error" | "warning", where, message, pageId?, controlId? }].
// Errors block saving; warnings are informational.
export function validateProfile(profile) {
  const issues = [];
  const push = (severity, where, message, extra = {}) => issues.push({ severity, where, message, ...extra });

  if (!profile || typeof profile !== "object") {
    push("error", "Profile", "Profile is empty.");
    return issues;
  }
  if (profile.schemaVersion !== SCHEMA_VERSION) {
    push("error", "Profile", `Unsupported schemaVersion "${profile.schemaVersion}". This Designer writes ${SCHEMA_VERSION}.`);
  }
  if (!profile.name || !String(profile.name).trim()) push("error", "Profile", "Game name is required.");
  if (!profile.id || !ID_PATTERN.test(profile.id) || profile.id.length > 80) {
    push("error", "Profile", "Profile id must be lowercase letters, digits and hyphens.");
  }
  if (!profile.version || !String(profile.version).trim()) push("error", "Profile", "Profile version is required.");

  const display = profile.display || {};
  if (!["landscape", "portrait"].includes(display.orientation)) push("error", "Display", "Orientation must be landscape or portrait.");
  const limits = displayLimits(display.orientation);
  for (const [k, max] of [["referenceWidth", limits.maxWidth], ["referenceHeight", limits.maxHeight]]) {
    const v = display[k];
    if (!Number.isInteger(v) || v < 320 || v > max) push("error", "Display", `${k} must be a whole number from 320 to ${max}.`);
  }

  const pages = Array.isArray(profile.pages) ? profile.pages : [];
  if (pages.length === 0) push("error", "Pages", "A profile needs at least one page.");

  const pageIds = new Set();
  const controlIds = new Set();
  for (const page of pages) {
    const pageWhere = `Page "${page?.name || page?.id || "?"}"`;
    if (!page || !page.id) {
      push("error", "Pages", "A page is missing its id.");
      continue;
    }
    if (pageIds.has(page.id)) push("error", pageWhere, `Duplicate page id "${page.id}".`, { pageId: page.id });
    pageIds.add(page.id);
    if (!page.name || !String(page.name).trim()) push("error", pageWhere, "Page name is required.", { pageId: page.id });
    if (!Array.isArray(page.controls)) {
      push("error", pageWhere, "Controls must be a list.", { pageId: page.id });
      continue;
    }
    for (const c of page.controls) {
      const where = `${pageWhere} / ${c?.label || c?.id || "control"}`;
      const at = { pageId: page.id, controlId: c?.id };
      if (!c || !c.id) {
        push("error", pageWhere, "A control is missing its id.", at);
        continue;
      }
      if (controlIds.has(c.id)) push("error", where, `Duplicate control id "${c.id}".`, at);
      controlIds.add(c.id);
      if (!CONTROL_TYPES.includes(c.type)) push("error", where, `Unknown control type "${c.type}".`, at);
      boundsIssues(c.bounds, where, (sev, w, msg) => push(sev, w, msg, at));
      if (c.bounds && (c.type === "button" || c.type === "pageLink")) {
        const [sw, sh] = SCREEN_INCHES[display.orientation] || SCREEN_INCHES.landscape;
        const inW = c.bounds.width * sw;
        const inH = c.bounds.height * sh;
        if (Math.min(inW, inH) < MIN_TOUCH_INCHES) {
          push("warning", where, `Small touch target (${inW.toFixed(2)} x ${inH.toFixed(2)} in). Aim for at least ${MIN_TOUCH_INCHES} in.`, at);
        }
      }
      if (c.type === "pageLink") {
        if (!c.targetPageId) push("error", where, "Page link needs a target page.", at);
        else if (!pages.some((p) => p?.id === c.targetPageId)) {
          push("error", where, `Target page "${c.targetPageId}" does not exist.`, at);
        }
      }
      if (c.action === undefined) {
        if (c.type === "button") push("warning", where, "Button has no action yet.", at);
      } else {
        actionIssues(c.action, profile, where, (sev, w, msg) => push(sev, w, msg, at));
      }
    }
  }

  if (!profile.defaultPageId) push("error", "Profile", "Default page is required.");
  else if (!pageIds.has(profile.defaultPageId)) push("error", "Profile", `Default page "${profile.defaultPageId}" does not exist.`);

  return issues;
}

export function errorsOnly(issues) {
  return issues.filter((i) => i.severity === "error");
}
