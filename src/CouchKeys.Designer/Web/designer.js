import {
  KEY_CODES, KEY_GROUP_ORDER, CHORD_MODIFIERS, BEHAVIORS, CHORD_BEHAVIORS, CONTROL_TYPES,
  MIN_SIZE, SCREEN_INCHES, displayLimits, emptyProfile, validateProfile, errorsOnly, keyLabel, keyGroup,
  nextId, allControlIds, findPage, findControl, describeAction,
} from "./profile.js";

const HISTORY_LIMIT = 100;
const SNAP = 0.01;
const NUDGE = 0.01;
const ZOOM_STEPS = [0.5, 0.67, 0.8, 1, 1.25, 1.5, 2, 2.5];
const ZOOM_DEFAULT = 3;
const KEY_SET = new Set(KEY_CODES);

const $ = (id) => document.getElementById(id);
const dom = {
  new: $("btn-new"), open: $("btn-open"), save: $("btn-save"),
  undo: $("btn-undo"), redo: $("btn-redo"),
  toolSelect: $("tool-select"), toolButton: $("tool-button"),
  zoomIn: $("zoom-in"), zoomOut: $("zoom-out"), zoomLabel: $("zoom-label"),
  play: $("btn-play"), addPage: $("btn-add-page"),
  alignButtons: document.querySelectorAll("[data-align]"),
  distributeButtons: document.querySelectorAll("[data-distribute]"),
  title: $("title"), pageList: $("page-list"), outline: $("outline"),
  stageWrap: $("stage-wrap"), canvas: $("canvas"), inspector: $("inspector"),
  issues: $("issues"), status: $("status-text"), toast: $("toast"),
};

const state = {
  profile: null,
  path: null,
  savedJson: null,
  pendingSaveJson: null,
  pageId: null,
  selection: [],   // ids of the selected controls on the current page
  tool: "select",
  play: false,
  zoomIndex: ZOOM_DEFAULT,
  undo: [],
  redo: [],
  drag: null,
  listenFor: null,   // { controlId, apply(code) } while waiting for a key press
  issues: [],
  lastDirty: null,
};

// ---------- helpers ----------

const json = () => JSON.stringify(state.profile);
const isDirty = () => json() !== state.savedJson;
const currentPage = () => (state.profile && findPage(state.profile, state.pageId)) || (state.profile?.pages?.[0] ?? null);
const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v));
const r4 = (v) => Math.round(v * 10000) / 10000;
const snapValue = (v, snap) => (snap ? Math.round(v / SNAP) * SNAP : v);
const pct = (v) => `${(v * 100).toFixed(3)}%`;
const pctValue = (v) => Math.round(v * 1000) / 10;

function el(tag, props = {}, children = []) {
  const node = document.createElement(tag);
  for (const [k, v] of Object.entries(props)) {
    if (v === undefined || v === null || v === false) continue;
    if (k === "class") node.className = v;
    else if (k === "text") node.textContent = v;
    else if (k === "value" || k === "checked" || k === "disabled") node[k] = v;
    else if (k === "dataset") Object.assign(node.dataset, v);
    else if (k.startsWith("on")) node.addEventListener(k.slice(2), v);
    else node.setAttribute(k, v === true ? "" : v);
  }
  for (const c of [].concat(children)) {
    if (c === null || c === undefined || c === false) continue;
    node.append(c instanceof Node ? c : document.createTextNode(String(c)));
  }
  return node;
}

function post(message) {
  const webview = window.chrome?.webview;
  if (!webview) return false;
  webview.postMessage(message);
  return true;
}

let toastTimer = null;
function toast(text, ms = 2600) {
  dom.toast.textContent = text;
  dom.toast.hidden = false;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { dom.toast.hidden = true; }, ms);
}

function normalize(profile) {
  profile.pages = Array.isArray(profile.pages) ? profile.pages : [];
  for (const page of profile.pages) page.controls = Array.isArray(page?.controls) ? page.controls : [];
  return profile;
}

function ensurePageAndSelection() {
  if (!findPage(state.profile, state.pageId)) {
    state.pageId = state.profile.defaultPageId && findPage(state.profile, state.profile.defaultPageId)
      ? state.profile.defaultPageId
      : (state.profile.pages[0]?.id ?? null);
  }
  state.selection = state.selection.filter((id) => findControl(state.profile, id));
}

// ---------- history and loading ----------

function pushUndo(before) {
  state.undo.push(before);
  if (state.undo.length > HISTORY_LIMIT) state.undo.shift();
  state.redo = [];
}

// Apply a change to the profile and record it as one undo step.
function edit(fn) {
  const before = json();
  fn(state.profile);
  if (json() !== before) pushUndo(before);
  ensurePageAndSelection();
  render();
}

function undo() {
  if (!state.undo.length) return;
  state.redo.push(json());
  state.profile = normalize(JSON.parse(state.undo.pop()));
  state.listenFor = null;
  ensurePageAndSelection();
  render();
}

function redo() {
  if (!state.redo.length) return;
  state.undo.push(json());
  state.profile = normalize(JSON.parse(state.redo.pop()));
  state.listenFor = null;
  ensurePageAndSelection();
  render();
}

function loadProfile(profile, path = null) {
  state.profile = normalize(profile);
  state.path = path;
  state.savedJson = json();
  state.undo = [];
  state.redo = [];
  state.selection = [];
  state.drag = null;
  state.listenFor = null;
  state.play = false;
  state.pageId = state.profile.defaultPageId;
  ensurePageAndSelection();
  render();
}

function newProfile() {
  if (!post({ type: "requestNew" })) loadProfile(emptyProfile(), null);
}

function openProfile() {
  if (!post({ type: "requestOpen" })) toast("Open needs the CouchKeys Designer app.");
}

function save(saveAs = false) {
  const errors = errorsOnly(validateProfile(state.profile));
  if (errors.length) {
    toast(`Fix ${errors.length} error${errors.length === 1 ? "" : "s"} before saving.`, 4000);
    return;
  }
  state.pendingSaveJson = json();
  if (!post({ type: "requestSave", saveAs, profile: state.profile })) {
    toast("Saving needs the CouchKeys Designer app.");
  }
}

// ---------- rendering ----------

function render() {
  renderToolbar();
  renderPages();
  renderStage();
  renderOutline();
  renderInspector();
  renderIssues();
  renderTitle();
}

function renderToolbar() {
  dom.undo.disabled = state.undo.length === 0;
  dom.redo.disabled = state.redo.length === 0;
  dom.toolSelect.setAttribute("aria-pressed", String(state.tool === "select"));
  dom.toolButton.setAttribute("aria-pressed", String(state.tool === "button"));
  dom.toolSelect.disabled = state.play;
  dom.toolButton.disabled = state.play;
  dom.addPage.disabled = state.play;
  dom.play.setAttribute("aria-pressed", String(state.play));
  dom.play.textContent = state.play ? "Edit" : "Preview";
  dom.zoomLabel.textContent = `${Math.round(ZOOM_STEPS[state.zoomIndex] * 100)}%`;
  dom.zoomIn.disabled = state.zoomIndex >= ZOOM_STEPS.length - 1;
  dom.zoomOut.disabled = state.zoomIndex <= 0;
  const n = state.selection.length;
  for (const b of dom.alignButtons) b.disabled = state.play || n === 0;
  for (const b of dom.distributeButtons) b.disabled = state.play || n < 3;
}

function renderPages() {
  const defaultId = state.profile.defaultPageId;
  dom.pageList.replaceChildren(...state.profile.pages.map((p) => el("li", {}, [
    el("button", {
      class: p.id === state.pageId ? "active" : "",
      onclick: () => { state.pageId = p.id; state.selection = []; render(); },
    }, [
      el("span", { text: p.name || p.id }),
      p.id === defaultId ? el("span", { class: "badge", text: "start" }) : null,
    ]),
  ])));
}

function renderTitle() {
  const dirty = isDirty();
  const name = state.profile.name || "Untitled";
  const where = state.path ? ` - ${state.path}` : "";
  dom.title.textContent = `${name}${dirty ? " *" : ""}${where}`;
  document.title = `CouchKeys Designer - ${name}${dirty ? " *" : ""}`;
  if (dirty !== state.lastDirty) {
    state.lastDirty = dirty;
    post({ type: "dirty", dirty });
  }
}

function renderIssues() {
  state.issues = validateProfile(state.profile);
  const errors = state.issues.filter((i) => i.severity === "error").length;
  const warnings = state.issues.length - errors;
  dom.issues.replaceChildren(...(state.issues.length
    ? state.issues.map((i) => el("button", {
        class: `issue ${i.severity}`,
        title: i.message,
        text: `${i.where}: ${i.message}`,
        onclick: () => focusIssue(i),
      }))
    : [el("span", { class: "ok", text: "No problems" })]));
  dom.status.textContent = `${errors} error${errors === 1 ? "" : "s"}, ${warnings} warning${warnings === 1 ? "" : "s"}`;
}

function focusIssue(issue) {
  if (issue.pageId) state.pageId = issue.pageId;
  state.selection = issue.controlId ? [issue.controlId] : [];
  state.play = false;
  render();
}

function renderOutline() {
  const page = currentPage();
  const controls = page ? page.controls : [];
  dom.outline.replaceChildren(...(controls.length
    ? controls.map((c) => el("li", {}, [
        el("button", {
          class: state.selection.includes(c.id) ? "active" : "",
          onclick: (ev) => { if (ev.shiftKey) toggleSelected(c.id); else state.selection = [c.id]; render(); },
        }, [
          el("span", { text: c.label || c.id }),
          el("span", { class: "badge", text: c.type }),
        ]),
      ]))
    : [el("li", { class: "note", text: "No controls yet. Choose Add button, then drag on the page." })]));
}

function renderStage() {
  const d = state.profile.display;
  const aspect = d.referenceWidth / d.referenceHeight;
  const avail = { w: dom.stageWrap.clientWidth - 48, h: dom.stageWrap.clientHeight - 48 };
  const w = Math.max(120, Math.round(Math.min(avail.w, avail.h * aspect) * ZOOM_STEPS[state.zoomIndex]));
  const h = Math.round(w / aspect);
  dom.canvas.style.width = `${w}px`;
  dom.canvas.style.height = `${h}px`;
  dom.canvas.classList.toggle("play", state.play);

  const page = currentPage();
  const nodes = (page ? page.controls : []).map((c) => controlNode(c));
  if ((state.drag?.kind === "draw" || state.drag?.kind === "marquee") && state.drag.rect) {
    const r = state.drag.rect;
    nodes.push(el("div", { class: "ghost", style: `left:${pct(r.x)};top:${pct(r.y)};width:${pct(r.width)};height:${pct(r.height)}` }));
  }
  dom.canvas.replaceChildren(...nodes);
}

function controlNode(c) {
  const selected = !state.play && state.selection.includes(c.id);
  const b = c.bounds || { x: 0, y: 0, width: 0.1, height: 0.1 };
  const node = el("div", {
    class: `ctrl ${c.type}${selected ? " selected" : ""}`,
    dataset: { id: c.id },
    style: `left:${pct(b.x)};top:${pct(b.y)};width:${pct(b.width)};height:${pct(b.height)}`,
  });
  const name = el("span", { text: c.label || (c.type === "pageLink" ? "Page link" : c.id) });
  let sub = null;
  if (c.type === "pageLink") {
    const target = findPage(state.profile, c.targetPageId);
    sub = el("span", { class: "sub", text: `-> ${target ? target.name : "(missing page)"}` });
  } else if (c.action) {
    sub = el("span", { class: "sub", text: describeAction(c.action, state.profile) });
  }
  node.append(name);
  if (sub) node.append(sub);
  if (selected && state.selection.length === 1) {
    for (const h of ["nw", "ne", "sw", "se"]) node.append(el("div", { class: "handle " + h, dataset: { handle: h } }));
  }
  return node;
}

// ---------- inspector ----------

function multiSection() {
  return section(`${state.selection.length} controls selected`, [
    el("p", { class: "note", text: "Drag to move them together. Shift-click adds or removes one. Use the align buttons in the toolbar to line them up." }),
    el("div", { class: "inline-buttons" }, [el("button", { class: "danger", onclick: () => deleteSelected() }, "Delete selected")]),
  ]);
}

function renderInspector() {
  const found = state.selection.length === 1 ? findControl(state.profile, state.selection[0]) : null;
  const nodes = found
    ? controlSection(found)
    : state.selection.length > 1 ? [multiSection()] : [pageSection(), gameSection()];
  dom.inspector.replaceChildren(...nodes);
}

function section(title, children) {
  return el("section", { class: "panel" }, [el("h3", { text: title }), ...children]);
}

function field(label, input, hint) {
  return el("label", { class: "field" }, [el("span", { text: label }), input, hint ? el("span", { class: "hint", text: hint }) : null]);
}

function textField(label, value, onCommit, multiline = false) {
  const input = multiline ? el("textarea", { rows: 2, value: value ?? "" }) : el("input", { type: "text", value: value ?? "" });
  input.addEventListener("change", () => onCommit(input.value));
  return field(label, input);
}

function numberField(label, value, { min, max, step = 1 }, onCommit) {
  const input = el("input", { type: "number", min, max, step, value: value ?? "" });
  input.addEventListener("change", () => {
    const v = Number(input.value);
    if (input.value !== "" && Number.isFinite(v)) onCommit(v);
    else renderInspector();
  });
  return field(label, input);
}

function selectField(label, options, value, onCommit) {
  const sel = el("select", {});
  if (value !== undefined && !options.some(([v]) => v === value)) {
    sel.append(el("option", { value, text: `${value} (unsupported here)` }));
  }
  for (const [v, text] of options) sel.append(el("option", { value: v, text }));
  sel.value = value ?? "";
  sel.addEventListener("change", () => onCommit(sel.value));
  return field(label, sel);
}

function keySelect(value, onCommit) {
  const sel = el("select", {});
  sel.append(el("option", { value: "", text: "Choose a key..." }));
  for (const group of KEY_GROUP_ORDER) {
    const codes = KEY_CODES.filter((c) => keyGroup(c) === group);
    if (!codes.length) continue;
    sel.append(el("optgroup", { label: group }, codes.map((c) => el("option", { value: c, text: `${keyLabel(c)}  (${c})` }))));
  }
  sel.value = value ?? "";
  sel.addEventListener("change", () => { if (sel.value) onCommit(sel.value); });
  return sel;
}

function setOptional(obj, key, value) {
  if (value === "" || value === undefined || value === null) delete obj[key];
  else obj[key] = value;
}

function setBoundField(control, key, percent) {
  const b = control.bounds;
  let v = clamp(percent / 100, 0, 1);
  if (key === "x") v = clamp(v, 0, 1 - b.width);
  if (key === "y") v = clamp(v, 0, 1 - b.height);
  if (key === "width") v = clamp(v, MIN_SIZE, 1 - b.x);
  if (key === "height") v = clamp(v, MIN_SIZE, 1 - b.y);
  b[key] = r4(v);
}

function editControl(id, fn) {
  edit((p) => {
    const found = findControl(p, id);
    if (found) fn(found.control, found.page, p);
  });
}

function pageOptions() {
  return state.profile.pages.map((p) => [p.id, p.name || p.id]);
}

function defaultAction(type, pageId) {
  switch (type) {
    case "key": return { type: "key", key: { mode: "physicalKey", code: "KeyA" }, behavior: "tap" };
    case "keyChord": return { type: "keyChord", modifiers: ["ControlLeft"], key: { mode: "physicalKey", code: "KeyA" }, behavior: "tap" };
    case "pageNavigation": return { type: "pageNavigation", pageId };
    default: return undefined;
  }
}

function controlSection({ page, control: c }) {
  const nodes = [];
  const screen = SCREEN_INCHES[state.profile.display.orientation] || SCREEN_INCHES.landscape;

  nodes.push(section(`Control - ${c.id}`, [
    textField("Label", c.label ?? "", (v) => editControl(c.id, (x) => setOptional(x, "label", v.trim()))),
    selectField("Type", [
      ["button", "Button"],
      ["label", "Label (text only)"],
      ["pageLink", "Page link"],
      ...(c.type === "slider" ? [["slider", "Slider (view only)"]] : []),
    ], c.type, (v) => editControl(c.id, (x) => {
      x.type = v;
      if (v === "pageLink") {
        delete x.action;
        if (!x.targetPageId) x.targetPageId = state.profile.pages.find((p) => p.id !== page.id)?.id ?? page.id;
      } else {
        delete x.targetPageId;
      }
      if (v === "label") delete x.action;
    })),
  ]));

  if (c.type === "pageLink") {
    nodes.push(section("Target", [
      selectField("Go to page", pageOptions(), c.targetPageId, (v) => editControl(c.id, (x) => { x.targetPageId = v; })),
    ]));
  }

  if (c.type === "button") {
    nodes.push(actionSection(c, page));
  }

  const b = c.bounds;
  const physW = (b.width * screen[0]).toFixed(2);
  const physH = (b.height * screen[1]).toFixed(2);
  nodes.push(section("Position and size", [
    el("div", { class: "row" }, [
      numberField("X %", pctValue(b.x), { min: 0, max: 100, step: 0.1 }, (v) => editControl(c.id, (x) => setBoundField(x, "x", v))),
      numberField("Y %", pctValue(b.y), { min: 0, max: 100, step: 0.1 }, (v) => editControl(c.id, (x) => setBoundField(x, "y", v))),
    ]),
    el("div", { class: "row" }, [
      numberField("Width %", pctValue(b.width), { min: 0, max: 100, step: 0.1 }, (v) => editControl(c.id, (x) => setBoundField(x, "width", v))),
      numberField("Height %", pctValue(b.height), { min: 0, max: 100, step: 0.1 }, (v) => editControl(c.id, (x) => setBoundField(x, "height", v))),
    ]),
    el("p", { class: "touch", text: `About ${physW} x ${physH} in on a ${screen[0]} x ${screen[1]} in screen.` }),
    el("div", { class: "inline-buttons" }, [
      el("button", {
        class: "danger",
        onclick: () => {
          edit((p) => {
            const pg = findPage(p, page.id);
            const index = pg.controls.findIndex((x) => x.id === c.id);
            if (index >= 0) pg.controls.splice(index, 1);
          });
          state.selection = [];
          render();
        },
      }, "Delete control"),
    ]),
  ]));

  return nodes;
}

function actionSection(c, page) {
  const action = c.action;
  const type = action ? action.type : "none";
  const options = [["none", "No action"], ["key", "Press a key"], ["keyChord", "Key combination"], ["pageNavigation", "Go to page"]];
  const nodes = [
    selectField("Action", options, type, (v) => editControl(c.id, (x) => {
      const next = v === "none" ? undefined : defaultAction(v, state.pageId);
      if (next) x.action = next;
      else delete x.action;
    })),
  ];

  if (type === "key" || type === "keyChord") {
    const listening = state.listenFor && state.listenFor.controlId === c.id;
    const setKeyCode = (code) => editControl(c.id, (x) => { x.action.key = { mode: "physicalKey", code }; });
    nodes.push(field("Key", keySelect(action.key?.code, setKeyCode)));
    nodes.push(el("button", {
      class: listening ? "toggle" : "",
      "aria-pressed": listening ? "true" : "false",
      onclick: () => {
        state.listenFor = listening ? null : { controlId: c.id, apply: setKeyCode };
        renderInspector();
      },
    }, listening ? "Press a key on the keyboard... (click to cancel)" : "Press a key to set"));
  }

  if (type === "keyChord") {
    const mods = action.modifiers || [];
    nodes.push(el("span", { class: "note", text: "Modifiers" }));
    for (const m of CHORD_MODIFIERS) {
      const active = mods.includes(m.code) || mods.includes(m.code.replace("Left", "Right"));
      nodes.push(el("label", { class: "check" }, [
        el("input", {
          type: "checkbox",
          checked: active,
          onchange: (e) => editControl(c.id, (x) => {
            const right = m.code.replace("Left", "Right");
            const list = (x.action.modifiers || []).filter((k) => k !== m.code && k !== right);
            if (e.target.checked) list.push(m.code);
            x.action.modifiers = list;
          }),
        }),
        el("span", { text: m.label }),
      ]));
    }
  }

  if (type === "key" || type === "keyChord") {
    const behaviors = type === "keyChord" ? CHORD_BEHAVIORS : BEHAVIORS;
    nodes.push(selectField("Behavior", behaviors.map((b) => [b, b]), action.behavior ?? "tap", (v) => editControl(c.id, (x) => {
      x.action.behavior = v;
      if (v === "repeat") x.action.repeat = x.action.repeat || { initialDelayMs: 500, intervalMs: 50 };
      else delete x.action.repeat;
    })));
    if (action.behavior === "repeat" && action.repeat) {
      nodes.push(el("div", { class: "row" }, [
        numberField("Start delay ms", action.repeat.initialDelayMs, { min: 0, max: 5000, step: 10 }, (v) => editControl(c.id, (x) => { x.action.repeat.initialDelayMs = v; })),
        numberField("Repeat ms", action.repeat.intervalMs, { min: 10, max: 5000, step: 10 }, (v) => editControl(c.id, (x) => { x.action.repeat.intervalMs = v; })),
      ]));
    }
  }

  if (type === "pageNavigation") {
    nodes.push(selectField("Go to page", pageOptions(), action.pageId, (v) => editControl(c.id, (x) => { x.action.pageId = v; })));
  }

  if (type !== "none" && !["key", "keyChord", "pageNavigation"].includes(type)) {
    nodes.push(el("p", { class: "note", text: `"${type}" actions are edited in the JSON file.` }));
  }

  return section("Action", nodes);
}

function pageSection() {
  const page = currentPage();
  if (!page) {
    return section("Page", [el("p", { class: "note", text: "This profile has no pages. Add one from the Pages list." })]);
  }
  const isDefault = page.id === state.profile.defaultPageId;
  const onlyPage = state.profile.pages.length <= 1;
  return section(`Page - ${page.name || page.id}`, [
    textField("Name", page.name ?? "", (v) => edit((p) => { const pg = findPage(p, page.id); if (pg && v.trim()) pg.name = v.trim(); })),
    el("label", { class: "check" }, [
      el("input", {
        type: "checkbox",
        checked: isDefault,
        disabled: isDefault,
        onchange: () => edit((p) => { p.defaultPageId = page.id; }),
      }),
      el("span", { text: "Start on this page" }),
    ]),
    el("div", { class: "inline-buttons" }, [
      el("button", {
        class: "danger",
        disabled: isDefault || onlyPage,
        onclick: () => {
          if (!confirm(`Delete page "${page.name || page.id}" and its controls?`)) return;
          edit((p) => { p.pages = p.pages.filter((x) => x.id !== page.id); });
          state.pageId = state.profile.defaultPageId;
          state.selection = [];
          render();
        },
      }, "Delete page"),
    ]),
    isDefault ? el("p", { class: "note", text: "The start page cannot be deleted." }) : null,
  ]);
}

function gameSection() {
  const p = state.profile;
  const d = p.display;
  const limits = displayLimits(d.orientation);
  const clampPx = (v, max) => Math.min(max, Math.max(320, Math.round(v)));
  return section("Game", [
    textField("Name", p.name, (v) => edit((x) => { x.name = v.trim(); })),
    textField("ID", p.id, (v) => edit((x) => { x.id = v.trim(); }), false),
    el("p", { class: "note", text: "Lowercase letters, digits and hyphens. Used to match the game on the Host." }),
    textField("Version", p.version, (v) => edit((x) => { x.version = v.trim(); })),
    textField("Description", p.description ?? "", (v) => edit((x) => setOptional(x, "description", v.trim())), true),
    selectField("Orientation", [["landscape", "Landscape"], ["portrait", "Portrait"]], d.orientation, (v) => edit((x) => {
      const dims = x.display;
      if (dims.orientation !== v) {
        [dims.referenceWidth, dims.referenceHeight] = [dims.referenceHeight, dims.referenceWidth];
      }
      dims.orientation = v;
    })),
    el("div", { class: "row" }, [
      numberField("Width px", d.referenceWidth, { min: 320, max: limits.maxWidth, step: 1 }, (v) => edit((x) => { x.display.referenceWidth = clampPx(v, limits.maxWidth); })),
      numberField("Height px", d.referenceHeight, { min: 320, max: limits.maxHeight, step: 1 }, (v) => edit((x) => { x.display.referenceHeight = clampPx(v, limits.maxHeight); })),
    ]),
    el("p", { class: "note", text: `Reference canvas for the layout. Largest size is ${limits.maxWidth} × ${limits.maxHeight} to fit the iPad screen.` }),
  ]);
}

// ---------- stage pointer editing ----------

// Selection and group helpers. Positions are fractions of the canvas, as in the schema.

function toggleSelected(id) {
  state.selection = state.selection.includes(id)
    ? state.selection.filter((x) => x !== id)
    : [...state.selection, id];
}

function selectAll() {
  if (state.play) return;
  state.selection = currentPage()?.controls.map((c) => c.id) ?? [];
  render();
}

function selectedFound() {
  return state.selection.map((id) => findControl(state.profile, id)).filter(Boolean);
}

function boundsSnapshot(ids) {
  const origs = {};
  for (const id of ids) {
    const found = findControl(state.profile, id);
    if (found) origs[id] = { ...found.control.bounds };
  }
  return origs;
}

// Moves every control in `origs` by the same offset, clamped so the whole group stays on the canvas.
function moveControls(origs, dx, dy) {
  const all = Object.values(origs);
  if (!all.length) return;
  dx = clamp(dx, Math.max(...all.map((o) => -o.x)), Math.min(...all.map((o) => 1 - o.x - o.width)));
  dy = clamp(dy, Math.max(...all.map((o) => -o.y)), Math.min(...all.map((o) => 1 - o.y - o.height)));
  for (const [id, o] of Object.entries(origs)) {
    const found = findControl(state.profile, id);
    if (!found) continue;
    found.control.bounds.x = r4(o.x + dx);
    found.control.bounds.y = r4(o.y + dy);
  }
}

function overlaps(r, b) {
  return r.x < b.x + b.width && r.x + r.width > b.x && r.y < b.y + b.height && r.y + r.height > b.y;
}

// PowerPoint-style alignment. One control aligns to the canvas; several align to their combined bounds.
function alignSelected(mode) {
  const found = selectedFound();
  if (!found.length) return;
  const boxes = found.map((f) => f.control.bounds);
  const left = Math.min(...boxes.map((b) => b.x));
  const top = Math.min(...boxes.map((b) => b.y));
  const right = Math.max(...boxes.map((b) => b.x + b.width));
  const bottom = Math.max(...boxes.map((b) => b.y + b.height));
  const box = found.length === 1
    ? { x: 0, y: 0, width: 1, height: 1 }
    : { x: left, y: top, width: right - left, height: bottom - top };
  edit(() => {
    for (const { control } of found) {
      const b = control.bounds;
      if (mode === "left") b.x = r4(box.x);
      else if (mode === "center") b.x = r4(box.x + (box.width - b.width) / 2);
      else if (mode === "right") b.x = r4(box.x + box.width - b.width);
      else if (mode === "top") b.y = r4(box.y);
      else if (mode === "middle") b.y = r4(box.y + (box.height - b.height) / 2);
      else if (mode === "bottom") b.y = r4(box.y + box.height - b.height);
    }
  });
}

// Spaces three or more controls evenly. The outermost two stay where they are.
function distributeSelected(axis) {
  const found = selectedFound();
  if (found.length < 3) return;
  const [pos, size] = axis === "x" ? ["x", "width"] : ["y", "height"];
  const items = found.map((f) => f.control.bounds).sort((a, b) => a[pos] - b[pos]);
  const start = Math.min(...items.map((b) => b[pos]));
  const end = Math.max(...items.map((b) => b[pos] + b[size]));
  const total = items.reduce((sum, b) => sum + b[size], 0);
  const gap = (end - start - total) / (items.length - 1);
  edit(() => {
    let cursor = start;
    for (const b of items) {
      b[pos] = r4(cursor);
      cursor += b[size] + gap;
    }
  });
}

function pointFromEvent(e) {
  const r = dom.canvas.getBoundingClientRect();
  return {
    x: clamp((e.clientX - r.left) / r.width, 0, 1),
    y: clamp((e.clientY - r.top) / r.height, 0, 1),
  };
}

function rectFrom(a, b, snap) {
  const x0 = clamp(snapValue(Math.min(a.x, b.x), snap), 0, 1);
  const y0 = clamp(snapValue(Math.min(a.y, b.y), snap), 0, 1);
  const x1 = clamp(snapValue(Math.max(a.x, b.x), snap), 0, 1);
  const y1 = clamp(snapValue(Math.max(a.y, b.y), snap), 0, 1);
  return { x: r4(x0), y: r4(y0), width: r4(x1 - x0), height: r4(y1 - y0) };
}

function onPointerDown(e) {
  if (state.play || e.button !== 0) return;
  e.preventDefault();
  dom.canvas.setPointerCapture(e.pointerId);
  const pt = pointFromEvent(e);
  const node = e.target.closest?.(".ctrl");
  const handle = e.target.dataset?.handle;

  if (node) {
    const id = node.dataset.id;
    if (!findControl(state.profile, id)) return;
    if (e.shiftKey) {
      toggleSelected(id);
      if (!state.selection.includes(id)) { render(); return; }
    } else if (!state.selection.includes(id)) {
      state.selection = [id];
    }
    const ids = state.selection;
    const single = ids.length === 1;
    state.drag = {
      kind: handle && single ? "resize" : "move",
      handle: single ? handle : undefined,
      id,
      start: pt,
      orig: boundsSnapshot([id])[id],
      origs: boundsSnapshot(ids),
      before: json(),
      // A plain click on one control of a multi-selection narrows the selection to it on release.
      collapseTo: !e.shiftKey && !single ? id : null,
    };
  } else if (state.tool === "button" && currentPage()) {
    state.selection = [];
    state.drag = { kind: "draw", start: pt, rect: null, pageId: currentPage().id };
  } else {
    // Rubber-band select on empty canvas. Shift keeps the current selection and adds to it.
    const base = e.shiftKey ? [...state.selection] : [];
    state.selection = base;
    state.drag = { kind: "marquee", start: pt, rect: null, base };
  }
  render();
}

function onPointerMove(e) {
  const d = state.drag;
  if (!d) return;
  const pt = pointFromEvent(e);
  const snap = !e.altKey;

  if (d.kind === "draw") {
    d.rect = rectFrom(d.start, pt, snap);
    renderStage();
    return;
  }

  if (d.kind === "marquee") {
    d.rect = rectFrom(d.start, pt, false);
    const hits = (currentPage()?.controls ?? []).filter((c) => overlaps(d.rect, c.bounds)).map((c) => c.id);
    const next = [...new Set([...d.base, ...hits])];
    if (next.join() !== state.selection.join()) {
      state.selection = next;
      render();
    } else {
      renderStage();
    }
    return;
  }

  const found = findControl(state.profile, d.id);
  if (!found) return;
  const b = found.control.bounds;
  const o = d.orig;

  if (d.kind === "move") {
    // The grabbed control snaps; the rest of the group keeps its offsets.
    const p = d.origs[d.id];
    const dx = snapValue(p.x + pt.x - d.start.x, snap) - p.x;
    const dy = snapValue(p.y + pt.y - d.start.y, snap) - p.y;
    moveControls(d.origs, dx, dy);
  } else {
    let left = o.x;
    let right = o.x + o.width;
    let top = o.y;
    let bottom = o.y + o.height;
    if (d.handle.includes("w")) left = clamp(snapValue(pt.x, snap), 0, right - MIN_SIZE);
    if (d.handle.includes("e")) right = clamp(snapValue(pt.x, snap), left + MIN_SIZE, 1);
    if (d.handle.includes("n")) top = clamp(snapValue(pt.y, snap), 0, bottom - MIN_SIZE);
    if (d.handle.includes("s")) bottom = clamp(snapValue(pt.y, snap), top + MIN_SIZE, 1);
    b.x = r4(left);
    b.y = r4(top);
    b.width = r4(right - left);
    b.height = r4(bottom - top);
  }
  renderStage();
}

function onPointerUp(e) {
  const d = state.drag;
  if (!d) return;
  state.drag = null;
  try { dom.canvas.releasePointerCapture(e.pointerId); } catch { /* already released */ }

  if (d.kind === "marquee") {
    // The selection was already updated during the drag.
  } else if (d.kind === "draw") {
    const r = d.rect;
    const page = findPage(state.profile, d.pageId);
    if (r && r.width >= MIN_SIZE && r.height >= MIN_SIZE && page) {
      const before = json();
      const id = nextId("button", allControlIds(state.profile));
      page.controls.push({ id, type: "button", label: id.replace("-", " ").replace(/^./, (s) => s.toUpperCase()), bounds: r });
      pushUndo(before);
      state.selection = [id];
      state.tool = "select";
    }
  } else if (json() !== d.before) {
    pushUndo(d.before);
  } else if (d.collapseTo) {
    state.selection = [d.collapseTo];
  }
  ensurePageAndSelection();
  render();
}

function onCanvasClick(e) {
  if (!state.play) return;
  const node = e.target.closest?.(".ctrl");
  if (!node) return;
  const found = findControl(state.profile, node.dataset.id);
  if (!found) return;
  const c = found.control;

  if (c.type === "pageLink" || c.action?.type === "pageNavigation") {
    const targetId = c.type === "pageLink" ? c.targetPageId : c.action.pageId;
    if (findPage(state.profile, targetId)) {
      state.pageId = targetId;
      render();
    } else {
      toast("That link points at a page that does not exist.");
    }
    return;
  }
  if (c.action) {
    toast(`Would send: ${describeAction(c.action, state.profile)}`);
    node.classList.add("flash");
    setTimeout(() => node.classList.remove("flash"), 200);
  }
}

// ---------- keyboard ----------

function isTextTarget(target) {
  return !!target && (target.tagName === "INPUT" || target.tagName === "TEXTAREA" || target.tagName === "SELECT");
}

function nudgeSelected(dx, dy) {
  if (!state.selection.length) return;
  const origs = boundsSnapshot(state.selection);
  edit(() => moveControls(origs, dx, dy));
}

function deleteSelected() {
  if (!state.selection.length) return;
  const ids = new Set(state.selection);
  edit((p) => {
    for (const page of p.pages) page.controls = page.controls.filter((c) => !ids.has(c.id));
  });
  state.selection = [];
  render();
}

function onKeyDown(e) {
  if (state.listenFor) {
    e.preventDefault();
    e.stopPropagation();
    if (KEY_SET.has(e.code)) {
      const { apply } = state.listenFor;
      state.listenFor = null;
      apply(e.code);
    } else {
      toast(`${e.code} is not a key CouchKeys can send.`);
    }
    return;
  }

  const mod = e.ctrlKey || e.metaKey;
  const key = e.key.length === 1 ? e.key.toLowerCase() : e.key;

  if (mod && (key === "s")) { e.preventDefault(); save(e.shiftKey); return; }
  if (mod && (key === "o")) { e.preventDefault(); openProfile(); return; }
  if (mod && (key === "n")) { e.preventDefault(); newProfile(); return; }
  if (mod && key === "a") {
    if (isTextTarget(e.target) || state.play) return;
    e.preventDefault();
    selectAll();
    return;
  }
  if (mod && (key === "z" || key === "y")) {
    if (isTextTarget(e.target)) return;
    e.preventDefault();
    if (key === "y" || e.shiftKey) redo(); else undo();
    return;
  }
  if (isTextTarget(e.target) || mod || e.altKey) return;

  if (key === "Delete" || key === "Backspace") {
    if (state.selection.length && !state.play) { e.preventDefault(); deleteSelected(); }
    return;
  }
  if (key === "Escape") {
    state.selection = [];
    render();
    return;
  }
  if (state.play) return;
  const step = e.shiftKey ? NUDGE * 5 : NUDGE;
  if (key === "ArrowLeft") { e.preventDefault(); nudgeSelected(-step, 0); return; }
  if (key === "ArrowRight") { e.preventDefault(); nudgeSelected(step, 0); return; }
  if (key === "ArrowUp") { e.preventDefault(); nudgeSelected(0, -step); return; }
  if (key === "ArrowDown") { e.preventDefault(); nudgeSelected(0, step); return; }
  if (key === "b" || key === "B") { setTool("button"); return; }
  if (key === "v" || key === "V") { setTool("select"); return; }
}

function setTool(tool) {
  state.tool = tool;
  render();
}

// ---------- host messages and wiring ----------

function handleHostMessage(message) {
  switch (message?.type) {
    case "load":
      loadProfile(message.profile, message.path ?? null);
      break;
    case "saved":
      state.path = message.path ?? state.path;
      state.savedJson = state.pendingSaveJson ?? json();
      render();
      toast("Saved.");
      break;
    case "error":
      toast(message.message || "Something went wrong.", 5000);
      break;
    case "new":
      loadProfile(emptyProfile(), null);
      break;
  }
}

function addPage() {
  edit((p) => {
    const used = new Set(p.pages.map((x) => x.id));
    const id = nextId("page", used);
    p.pages.push({ id, name: `Page ${p.pages.length + 1}`, controls: [] });
    state.pageId = id;
    state.selection = [];
  });
}

function setupEvents() {
  dom.new.addEventListener("click", newProfile);
  dom.open.addEventListener("click", openProfile);
  dom.save.addEventListener("click", () => save(false));
  dom.undo.addEventListener("click", undo);
  dom.redo.addEventListener("click", redo);
  dom.toolSelect.addEventListener("click", () => setTool("select"));
  dom.toolButton.addEventListener("click", () => setTool("button"));
  dom.zoomIn.addEventListener("click", () => { state.zoomIndex = Math.min(ZOOM_STEPS.length - 1, state.zoomIndex + 1); render(); });
  dom.zoomOut.addEventListener("click", () => { state.zoomIndex = Math.max(0, state.zoomIndex - 1); render(); });
  dom.play.addEventListener("click", () => { state.play = !state.play; state.drag = null; state.selection = []; render(); });
  dom.addPage.addEventListener("click", addPage);
  for (const b of dom.alignButtons) b.addEventListener("click", () => alignSelected(b.dataset.align));
  for (const b of dom.distributeButtons) b.addEventListener("click", () => distributeSelected(b.dataset.distribute));

  dom.canvas.addEventListener("pointerdown", onPointerDown);
  dom.canvas.addEventListener("pointermove", onPointerMove);
  dom.canvas.addEventListener("pointerup", onPointerUp);
  dom.canvas.addEventListener("pointercancel", onPointerUp);
  dom.canvas.addEventListener("click", onCanvasClick);

  document.addEventListener("keydown", onKeyDown, true);
  window.chrome?.webview?.addEventListener("message", (e) => handleHostMessage(e.data));
  new ResizeObserver(() => renderStage()).observe(dom.stageWrap);
  window.addEventListener("beforeunload", (e) => {
    if (isDirty()) { e.preventDefault(); e.returnValue = ""; }
  });
}

// Test hook for running the Designer in a plain browser without the desktop app.
window.CouchKeysDesigner = {
  load: (profile) => loadProfile(profile, null),
  get: () => state.profile,
};

setupEvents();
loadProfile(emptyProfile(), null);
