---
title: CouchKeys
subtitle: Product Design & Engineering Specification
author: Product & Engineering
date: 12 December 2026
---

# Contents

| Product and architecture | Requirements and delivery |
|---|---|
| Document control | 11. Network protocol and connection lifecycle |
| 1. Executive summary | 12. Security, privacy and trust model |
| 2. Product goals, non-goals and release boundaries | 13. Installer, startup, firewall and uninstall |
| 3. Users, devices and operating context | 14. Commercial product requirements |
| 4. System architecture | 15. Non-functional requirements |
| 5. Core user workflows | 16. Logging, diagnostics and error handling |
| 6. CouchKeys Host requirements | 17. Verification and acceptance criteria |
| 7. CouchKeys Designer requirements | 18. Implementation plan |
| 8. iPad Dashboard requirements | 19. Risks, constraints and decisions to preserve |
| 9. Game profile package and JSON schema | 20. Engineering handoff instructions for the AI coding agent |
| 10. Windows keyboard input engine | Appendices A and B |

---

## Document control

**Document ID:** CK-PDS-001  
**Version:** 1.0  
**Date:** 12 December 2026  
**Status:** Product baseline / engineering handoff  
**Intended audience:** AI software-development agent, software engineer, UX designer, QA engineer, installer/release engineer  
**Product name:** CouchKeys (working name; commercial name clearance remains a pre-release task)

| Item | Definition |
|---|---|
| Product | CouchKeys |
| Product type | Local-network companion control dashboard for PC games |
| Windows applications | CouchKeys Designer and CouchKeys Host; separate executables and separate installation roles |
| Client | Responsive browser interface for iPad Safari; no native iPad app required for v1 |
| Primary deployment | Designer on PC1; Host on PC2 (gaming PC); iPad connects to PC2 over the home LAN |
| Data format | Portable, versioned JSON game profiles plus optional local assets |
| Primary input method | Windows keyboard input injection through the supported Windows input API |
| Cloud dependency | None for core operation |
| Target OS | Windows 11 x64 for v1; other Windows versions are not a v1 commitment |
| Product status | Specification; implementation has not yet begun |

### Change history

| Version | Date | Summary |
|---|---|---|
| 1.0 | 12 Dec 2026 | Initial commercial-product specification. Establishes separate Designer and Host applications, iPad dashboard, portable game profiles, visual editor, network protocol, input safety, deployment and acceptance requirements. |

### How to use this document

This document is the product and engineering source of truth for the initial CouchKeys implementation. The engineering agent must read it before coding, inspect its proposed architecture against the requirements, and maintain traceability from each requirement ID to implementation and tests. If implementation constraints require a deviation, document the reason and propose the smallest change that preserves the user-visible behavior. Do not silently remove requirements.

**Normative language:** “MUST” indicates a release-blocking requirement. “SHOULD” indicates a strong recommendation that may be changed only with documented justification. “MAY” indicates an optional capability. “V1” means the first commercially usable release described here.

---

# 1. Executive summary

CouchKeys is a local-first companion control system for PC gaming. It lets a player build custom touchscreen dashboards on one Windows PC, transfer those dashboards to a separate gaming PC, and operate the game from an iPad placed nearby on the couch.

CouchKeys consists of three runtime/design surfaces and two Windows applications:

1. **CouchKeys Designer** — a standalone Windows application used to create, edit, preview, validate, import and export portable game profiles. It is intended to run on a design workstation (PC1). It does not need to host a network server or inject input into games.
2. **CouchKeys Host** — a separate, lightweight Windows tray application installed on the gaming PC (PC2). It hosts the local web interface, loads game profiles, pairs with the iPad, tracks connection state, validates control actions and injects keyboard input into the currently focused target game.
3. **CouchKeys Dashboard** — a responsive web interface served by the Host and opened in Safari on the iPad. It displays the game library, game-specific pages/tabs and programmable controls. It sends control events to the Host over a persistent local WebSocket connection.

The Designer and Host MUST be separate executables and independently installable. PC1 does not need the Host. PC2 does not need the Designer. The two applications share a versioned game-profile schema and rendering rules. A profile created on PC1 is exported as a portable folder and copied to the Host's `Games` directory on PC2.

The product is designed for couch gaming and games whose controls can be driven through keyboard input. It is not an emulator, a game launcher, a game-state telemetry system, a hardware gamepad driver, or an anti-cheat bypass. It does not need an account, cloud service, paid backend, or external API for core operation.

## 1.1 Product promise

**Build a control panel for a game on one PC. Copy it to the gaming PC. Open it on an iPad. Tap a control. The game receives the configured keyboard action.**

## 1.2 Core user experience

1. The user opens CouchKeys Designer on PC1.
2. The user creates or opens a game profile.
3. The user creates multiple named pages such as Propulsion, Weapons, Targeting, Navigation and Systems.
4. The user draws buttons and other controls on a visual canvas, configures their appearance and assigns keyboard actions.
5. The user previews the design using the same rendering rules as the iPad dashboard.
6. The user saves or exports the game profile folder.
7. The user copies the folder to `CouchKeys\Games` on PC2.
8. CouchKeys Host runs in the Windows system tray on PC2.
9. The iPad connects to the Host over the local Wi-Fi network and pairs with it.
10. The player selects a game, selects a page and operates the dashboard while the game remains in the foreground on PC2.

## 1.3 Product principles

- **Two-app separation:** Designer and Host are distinct products, not modes of a single executable.
- **Local-first:** no cloud, account, subscription, external API or internet connection is required for normal use.
- **Portable profiles:** game configurations are files users own, copy and back up.
- **WYSIWYG:** the Designer preview must match the iPad dashboard as closely as possible.
- **Safe input:** lost connections, focus changes, page changes and application shutdown must not leave synthetic keys held.
- **No focus stealing:** CouchKeys does not bring the game to the foreground automatically.
- **Transparent limitations:** games running elevated, using protected input paths, or enforcing anti-cheat restrictions may reject synthetic keyboard input.
- **Extensible, not overbuilt:** V1 focuses on keyboard control and touchscreen dashboards; future device/output types must not compromise the simple core.

---

# 2. Product goals, non-goals and release boundaries

## 2.1 Goals

| ID | Goal | Priority |
|---|---|---|
| G-001 | Provide a standalone Windows Designer for visual game-dashboard authoring. | MUST |
| G-002 | Provide a separate lightweight Windows Host that runs in the system tray. | MUST |
| G-003 | Serve the iPad dashboard from the gaming PC over the local network. | MUST |
| G-004 | Let the iPad discover/select available game profiles and switch between each game's pages. | MUST |
| G-005 | Translate touchscreen actions into reliable Windows keyboard events. | MUST |
| G-006 | Support tap, hold, repeat-while-held, toggle, key chords and bounded macros. | MUST |
| G-007 | Make all game profiles portable, editable JSON packages. | MUST |
| G-008 | Provide visual rectangle drawing, selection, movement, resizing, preview and layout tools in Designer. | MUST |
| G-009 | Support multiple named pages per game. | MUST |
| G-010 | Provide a straightforward installer, startup option, scoped firewall setup and one-click uninstall. | MUST |
| G-011 | Operate without internet access after installation. | MUST |
| G-012 | Provide robust disconnect and foreground-focus safety. | MUST |
| G-013 | Support a usable landscape iPad dashboard and adaptive resizing. | MUST |
| G-014 | Allow a profile to be created on PC1 and used on PC2 without the Designer installed on PC2. | MUST |
| G-015 | Provide profile validation, useful diagnostics and import/export. | MUST |

## 2.2 Non-goals for V1

The following are explicitly outside the initial release unless later approved:

- A native iPad app or App Store distribution.
- Cloud profile hosting, user accounts, remote access over the public internet or cloud synchronization.
- A game launcher or Steam Big Picture replacement.
- Reading game memory, process injection, game telemetry scraping or modifying game binaries.
- Anti-cheat bypass, stealth input, kernel drivers or virtual HID drivers.
- Full mouse movement, mouse-wheel, gamepad, joystick or MIDI output (future candidates only).
- Automatic detection of the correct game profile from Steam launch events as a release requirement. Manual game selection is the V1 baseline; optional foreground-process matching is supported as a safety guard.
- Automatically determining a game's internal state, such as its exact throttle percentage, target, shield level or weapon state, unless an explicit integration is added in a future version.
- Multi-user collaborative editing or multi-host synchronization.
- Multiple simultaneous iPads independently controlling the same game in V1. Multiple devices may be paired, but one active controller lease is the recommended initial behavior.

## 2.3 Commercial release boundary

V1 must be a polished, installable product rather than a developer-only prototype. It must include signed release binaries, installation and removal flows, profile examples, user documentation, diagnostics, license notices for dependencies and a documented support policy. The working name “CouchKeys” must undergo trademark, product-name and domain clearance before public commercial launch.

---

# 3. Users, devices and operating context

## 3.1 Primary user

A PC gamer who plays from a couch or other distance from the gaming PC, often using Steam Big Picture or another full-screen launcher. The user wants extra controls on a nearby tablet without reaching for a keyboard or remembering complex key combinations.

## 3.2 Design workstation (PC1)

- Windows 11 x64.
- CouchKeys Designer installed.
- Used to create, preview, validate, save, import and export profiles.
- Does not need a game installed or running.
- Does not need CouchKeys Host or an iPad connected.

## 3.3 Gaming PC (PC2)

- Windows 11 x64 for V1.
- CouchKeys Host installed or run portably.
- Runs Steam Big Picture and the target game.
- Stores the game profile folders in a `Games` directory adjacent to the Host executable in the default portable/per-user installation layout.
- Serves the dashboard over a private home LAN/Wi-Fi connection.
- Must run at the same or higher integrity level than the target game for `SendInput` to work under Windows UIPI restrictions. Standard, non-elevated execution is the expected configuration.

## 3.4 Tablet client

- iPad using Safari on a supported iPadOS version.
- Connected to the same trusted private network as PC2.
- Opens the Host's local URL.
- May optionally add the website to the iPad Home Screen as a web app using Safari's Add to Home Screen feature. This is convenience only; Safari browser use is the baseline.
- No App Store installation or Apple account requirement beyond normal device/browser use.

## 3.5 Network assumptions

- PC2 and iPad can communicate directly over the same local network.
- Wi-Fi client isolation, guest-network isolation, VLAN policy or firewall rules may prevent discovery/connection. CouchKeys must diagnose these cases clearly.
- V1 does not traverse NAT, connect over the public internet or depend on a vendor relay service.

---

# 4. System architecture

## 4.1 Logical architecture

```text
PC1 — DESIGN WORKSTATION                         PC2 — GAMING PC
┌──────────────────────────────┐                 ┌──────────────────────────────┐
│ CouchKeys Designer.exe       │                 │ CouchKeys Host.exe           │
│                              │                 │                              │
│  Profile editor              │   Copy/export   │  System tray                  │
│  Page manager                │ ──────────────> │  Profile catalog              │
│  Visual canvas               │  Game package  │  Embedded web server          │
│  Property inspector          │                 │  WebSocket session manager   │
│  Layout/arrange tools        │                 │  Pairing/authentication      │
│  WYSIWYG preview             │                 │  Foreground/focus guard      │
│  JSON validation             │                 │  Keyboard input engine       │
└──────────────────────────────┘                 └──────────────┬───────────────┘
                                                              │ Local Wi-Fi/LAN
                                                              │ HTTP + WebSocket
                                                ┌─────────────▼───────────────┐
                                                │ iPad Safari                 │
                                                │                             │
                                                │ Game selection              │
                                                │ Page tabs                   │
                                                │ Touch controls              │
                                                │ Connection/status UI        │
                                                └─────────────────────────────┘
                                                              │
                                                              ▼
                                                 Windows SendInput API
                                                              │
                                                              ▼
                                                   Foreground target game
```

## 4.2 Application separation

### CouchKeys Designer

- Separate `CouchKeys.Designer.exe` executable.
- Installed on PC1 only if the user wants to design there.
- Provides file-based authoring and preview.
- Does not run a LAN service or inject input.
- Reads and writes portable game-profile packages.
- Can also be installed on PC2 if desired, but is not required there.

### CouchKeys Host

- Separate `CouchKeys.Host.exe` executable.
- Installed or run on PC2.
- Runs as a normal interactive user process with a system-tray icon.
- Hosts embedded HTML/CSS/JavaScript dashboard assets; no separate web server installation is required.
- Reads game profiles from its `Games` folder.
- Receives authenticated WebSocket messages and performs validated input actions.
- Does not include Designer functionality.

### CouchKeys Dashboard

- Browser-based client served by Host.
- No standalone iPad binary for V1.
- Must work in current supported iPad Safari versions.
- Uses responsive layout and touch/pointer events.
- Uses a persistent WebSocket for low-latency control events and connection status.

## 4.3 Recommended technology baseline

The engineering agent may propose alternatives, but must document trade-offs and preserve all product behavior. The recommended implementation baseline is:

| Area | Recommendation | Reason |
|---|---|---|
| Runtime language/platform | C# on .NET 10 LTS, `net10.0-windows` | Mature Windows desktop support, current LTS release track and self-contained publishing options. |
| Designer shell | WPF | Suitable for a rich Windows editor with docking panels, menus, keyboard shortcuts, selection tools and native file dialogs. |
| Designer preview | WebView2 hosting the same dashboard renderer used by iPad | Reduces visual divergence between Designer preview and actual iPad runtime. |
| Host shell/tray | .NET desktop app using NotifyIcon (WinForms) or a minimal WPF shell | Stable system-tray and Windows lifecycle integration. |
| Embedded web host | ASP.NET Core/Kestrel hosted in-process | Serves static dashboard resources and WebSocket endpoint without an external server. |
| Dashboard UI | HTML/CSS/TypeScript or equivalent static browser code | Native Safari compatibility and shared rendering code with Designer preview. |
| Live transport | WebSocket over local TCP | Bidirectional persistent control and status connection. |
| Keyboard injection | Win32 `SendInput` through a narrow, tested interop layer | Supported Windows input synthesis API. |
| Profile format | Versioned JSON with a published schema | Portable, inspectable and extensible. |
| Installer | Separate signed Windows installer package | Creates shortcuts/startup configuration and a scoped firewall rule; supports one-click uninstall. |

As of 12 December 2026, Microsoft lists .NET 10 as an active LTS release supported through November 2028. Confirm the latest servicing patch at implementation and release time. A self-contained single-file Windows build is supported by .NET publishing, although the Host still needs its writable `Games` and settings folders alongside the executable. [R1][R2]

WPF is an established .NET Windows desktop UI framework. WebView2 has documented WPF integration and host/web messaging. ASP.NET Core WebSockets provide persistent two-way communication suitable for interactive dashboards. [R3][R4][R5]

## 4.4 Shared code and rendering

The solution SHOULD be divided into shared, independently testable libraries:

- `CouchKeys.ProfileModel`: profile classes, JSON parsing, validation, schema versioning and migrations.
- `CouchKeys.LayoutEngine`: normalized geometry, orientation handling, safe areas, sizing and arrangement math.
- `CouchKeys.ActionModel`: typed action definitions and validation.
- `CouchKeys.Input`: Windows input abstraction, key-state tracking and `SendInput` implementation (Host only).
- `CouchKeys.Protocol`: versioned network messages and serialization.
- `CouchKeys.DashboardWeb`: shared HTML/CSS/JS dashboard renderer.
- `CouchKeys.Designer`: separate WPF application and WebView2-based canvas/preview.
- `CouchKeys.Host`: separate tray application, Kestrel/WebSocket service and input engine.

The Designer preview and iPad dashboard MUST share the same rendering implementation or a formally tested equivalent. The preview is not allowed to be an approximate mockup with independent layout rules.

---

# 5. Core user workflows

## 5.1 Create a game dashboard on PC1

1. Launch CouchKeys Designer.
2. Choose **New Game Profile** or open an existing profile folder.
3. Enter game name, profile ID, description and optional artwork.
4. Choose the dashboard's reference canvas/orientation.
5. Create pages such as Propulsion, Weapons, Targeting, Navigation and Systems.
6. Select a page and draw controls on the canvas with the Button tool.
7. Configure each control's label, icon, color, bounds, action and behavior.
8. Use alignment, distribution, sizing and Fit to Width tools to polish the page.
9. Switch to Preview Mode to see the dashboard as rendered by the shared client renderer.
10. Validate the profile and save it.
11. Export the game profile folder to a chosen destination.

## 5.2 Transfer a profile to PC2

1. Copy the exported game-profile folder from PC1 to PC2 using USB, file share or another user-controlled transfer method.
2. Place the folder beneath the Host's `Games` directory.
3. Host detects the added/changed profile and validates it.
4. If valid, the game appears in the iPad game-selection list without restarting Host. If invalid, Host logs the exact validation error and excludes or marks the profile as unavailable.

## 5.3 Connect an iPad

1. Start CouchKeys Host on PC2.
2. Host displays its connection URL and pairing information in its tray menu/window.
3. User opens Safari on the iPad and enters the URL or scans a pairing QR code shown by Host.
4. User enters or confirms a short-lived pairing code.
5. Host authorizes the device and establishes a WebSocket session.
6. Host tray icon changes from disconnected to connected state.
7. iPad displays the game library.
8. User selects a game; its default page is displayed.
9. User taps or holds controls; Host validates and sends the associated keyboard events.

## 5.4 Play and disconnect safely

- The game remains the foreground application on PC2.
- Host does not steal focus or raise another window while injecting input.
- Host checks the foreground target before sending new key-down/tap actions.
- When the iPad disconnects, loses page visibility, switches profile/page while a hold is active, or stops renewing its session, Host releases all CouchKeys-owned synthetic keys.
- When the target game loses foreground focus, Host releases all active synthetic keys and blocks new input until target focus is restored.
- The iPad displays a visible disconnected/not-authorized/not-target-focused state.

---

# 6. CouchKeys Host requirements

The Host is optimized for PC2: small footprint, unobtrusive tray operation, reliable networking and safe keyboard injection.

## 6.1 Process lifecycle and system tray

| ID | Requirement | Priority |
|---|---|---|
| HST-001 | Host MUST run as a normal interactive Windows process, not as a Windows service in V1. | MUST |
| HST-002 | Host MUST provide a system-tray icon and context menu. | MUST |
| HST-003 | Tray icon MUST visibly distinguish disconnected, paired/connected, active and error states. | MUST |
| HST-004 | Tray tooltip SHOULD display status, selected profile and connected device name. | SHOULD |
| HST-005 | Context menu MUST provide Open Dashboard/Status, Open Games Folder, Settings, Connection Details, Logs and Exit. | MUST |
| HST-006 | Closing the status window MUST minimize to tray, not exit, unless user explicitly chooses Exit. | MUST |
| HST-007 | Host MUST release all held synthetic keys before orderly shutdown. | MUST |
| HST-008 | Host MUST prevent accidental duplicate instances or coordinate a single running instance. | MUST |
| HST-009 | Startup behavior MUST be configurable per user. | MUST |
| HST-010 | Host MUST start without requiring elevation for normal operation. | MUST |

## 6.2 Embedded server and profile library

| ID | Requirement | Priority |
|---|---|---|
| HST-020 | Host MUST serve the dashboard web assets from the executable or an internal resource bundle. | MUST |
| HST-021 | Host MUST NOT require IIS, Node.js, Python, Docker or a separately installed web server. | MUST |
| HST-022 | Host MUST expose a configurable local TCP port and display the actual URL. | MUST |
| HST-023 | Host MUST bind only to suitable private LAN interfaces by default, not indiscriminately to all public interfaces. | MUST |
| HST-024 | Host MUST load game-profile packages from its `Games` folder. | MUST |
| HST-025 | Host MUST watch for profile additions, removals and changes, with debouncing and validation. | MUST |
| HST-026 | Host MUST provide a profile list to authenticated clients. | MUST |
| HST-027 | Host MUST reject invalid, unsupported or unsafe profiles without crashing. | MUST |
| HST-028 | Host MUST expose profile schema/version errors in logs and the status UI. | MUST |
| HST-029 | Host MUST allow the user to rescan/reload profiles manually. | SHOULD |
| HST-030 | Host MUST NOT execute scripts, shell commands or arbitrary code from profile files. | MUST |

## 6.3 Profile selection and active controller

- The iPad game list is sourced only from valid profiles installed on PC2.
- The Host maintains one active profile at a time in V1.
- Selecting a game loads its page list and default page.
- Switching games MUST release all held keys before switching.
- Switching pages MUST release held keys from the previous page before displaying the new page.
- Host MUST remember the last selected game/page as a convenience preference, but it must not auto-send input until pairing and focus checks pass.
- V1 should support one active controlling iPad session. Host may remember multiple paired iPads, but must clearly identify which device currently owns the control lease. Additional simultaneous controllers are deferred.

## 6.4 Profile folder layout

Recommended installed/portable layout:

```text
CouchKeys/
  CouchKeys.Host.exe
  Games/
    X-Wing/
      game.json
      assets/
        game-icon.png
        backgrounds/
        icons/
    TIE-Fighter/
      game.json
      assets/
    Example-ABC/
      game.json
  Settings/
    host-settings.json
    paired-devices.json
  Logs/
```

The Host executable is a self-contained executable. The profile and data directories are intentionally external and writable. The default installer should place the Host under a per-user writable installation directory so `Games` can remain adjacent to the executable as requested. A portable ZIP distribution MAY also be supplied.

If a future installer chooses a protected directory such as Program Files, it must preserve the user-facing requirement through a documented data-directory policy; it must not attempt to write profiles into a read-only directory. Do not silently put profile files into a different location without showing the actual path.

---

# 7. CouchKeys Designer requirements

The Designer is a separate Windows application used on PC1. It is a substantial visual authoring tool and must not be conflated with Host.

## 7.1 General

| ID | Requirement | Priority |
|---|---|---|
| DSN-001 | Designer MUST be a separate executable and separately installable from Host. | MUST |
| DSN-002 | Designer MUST work without Host installed or running. | MUST |
| DSN-003 | Designer MUST create, open, read, validate, edit, save and Save As game-profile JSON files. | MUST |
| DSN-004 | Designer MUST import/export complete profile folders including assets. | MUST |
| DSN-005 | Designer MUST show a live preview using the same rendering rules as the iPad dashboard. | MUST |
| DSN-006 | Designer MUST support multiple named pages per game. | MUST |
| DSN-007 | Designer MUST preserve unknown optional extension fields when safely round-tripping profiles, where possible. | SHOULD |
| DSN-008 | Designer MUST provide clear unsaved-change indication and confirmation before discarding edits. | MUST |
| DSN-009 | Designer MUST provide Undo and Redo. | MUST |
| DSN-010 | Designer MUST validate profile structure and action definitions before export. | MUST |

## 7.2 Workspace layout

The primary Designer window SHOULD use a professional visual-editor arrangement:

1. **Menu/command bar:** File, Edit, View, Page, Arrange, Help; New, Open, Save, Save As, Import, Export, Undo, Redo and Preview.
2. **Page navigator:** list or tabs for all pages in the current profile; add, duplicate, rename, delete and reorder pages.
3. **Toolbox:** Select, Button, Label, Slider (if enabled in V1), Page Link and other supported control tools.
4. **Design canvas:** visual representation of the iPad dashboard at a chosen aspect ratio; grid, guides, selection handles and safe-area guides.
5. **Properties inspector:** selected control's name, label, appearance, geometry, action and behavior.
6. **Outline/layers panel:** controls on the current page, ordering, visibility and selection.
7. **Preview controls:** orientation, fit canvas to window, zoom percentage, interactive preview mode.
8. **Status bar:** canvas dimensions, zoom, selected object, pointer coordinates and validation state.

Panels SHOULD be resizable and dockable or have a simple, consistent fixed layout if docking adds disproportionate complexity. The canvas must receive sufficient screen area.

## 7.3 Rubber-band control creation

This is a defining Designer interaction.

- User selects the Button tool.
- User presses the left mouse button on the canvas, drags to define a rectangle, then releases.
- Designer creates a new button whose bounds match the drawn rectangle.
- Designer selects the new button and opens or focuses its properties.
- Default label is a useful placeholder such as `New Button`.
- The new control must have a unique ID and a valid default action placeholder that cannot be executed until configured.
- Minimum width/height rules prevent accidental zero-size controls.
- Dragging in the opposite direction must still create correct positive width/height geometry.
- Escape during creation cancels the in-progress shape.
- Grid snapping can be enabled/disabled and spacing configured.
- Drag/resize feedback must be visible and responsive.

## 7.4 Selection and editing

- Single select, Ctrl-click multi-select and rubber-band multi-select.
- Move selected controls by drag or arrow keys.
- Resize with edge/corner handles.
- Duplicate, copy, paste and delete.
- Bring to front/send to back and reorder through the outline panel.
- Lock position/size (SHOULD) to prevent accidental changes.
- Group/ungroup may be implemented if it does not complicate profile portability; it is not a V1 blocker.
- Keyboard shortcuts for common editing operations.
- Selection decorations MUST NOT appear in iPad runtime/preview mode.

## 7.5 Arrangement and layout commands

The Designer MUST provide the following commands:

- Align Left, Center Horizontally, Align Right.
- Align Top, Center Vertically, Align Bottom.
- Distribute Horizontally and Distribute Vertically.
- Make Same Width, Same Height and Same Size.
- Center in Canvas.
- Bring Forward, Send Backward, Bring to Front and Send to Back.
- Fit to Width.
- Fit Canvas to Window / Zoom to Fit (distinct from Fit to Width).
- Grid snap and configurable grid size.
- Optional smart alignment guides.

**Fit to Width semantics:** The user can select controls or a row. The tool must calculate a layout that uses the available usable canvas width while respecting configured outer margins and inter-control gaps. For a selected row, it should resize/distribute the selected controls so their combined width and gaps fit the row's available width. It must not distort text or icon aspect ratios. The UI must offer sensible defaults and preview the result before committing if the change is substantial.

Fit Canvas to Window only changes editor zoom; it must not modify stored control geometry.

## 7.6 Pages and categorization

Each game profile supports an ordered collection of pages. Examples:

- Propulsion
- Weapons
- Targeting
- Navigation
- Systems
- Communications
- Views
- General

The Designer MUST support:

- Create, rename, duplicate, delete and reorder pages.
- Configure a page title, optional icon, optional color accent and stable page ID.
- Set default page on profile load.
- Change a page's controls independently.
- Drag/drop page reordering.
- Link from a button to a page in the same profile.
- Validate that page links point to existing page IDs.
- Confirm before deleting a page that has incoming page links.

## 7.7 Properties inspector

For a selected control, the inspector must expose applicable properties:

**Identity:** unique ID, display label, optional secondary text/help text.  
**Appearance:** fill color, text color, border, corner radius, font size/weight, optional icon, optional image, opacity, visual state.  
**Geometry:** X, Y, width, height; normalized values and optional pixel preview; alignment/anchor options.  
**Action:** action type, key or key chord, press behavior, repeat timing, macro sequence or page link.  
**Accessibility:** accessible label and optional hint.  
**Runtime behavior:** whether control is enabled, whether action can repeat, hold/toggle state behavior.

The inspector must change based on control type and action type. Invalid combinations must be prevented or clearly reported.

## 7.8 Preview modes

- **Design Mode:** selection handles, rulers/guides, grid, canvas tools and editable properties.
- **Preview Mode:** exact dashboard appearance without editor chrome; controls may be clicked to simulate their visual behavior but MUST NOT inject actual input into the designer PC.
- Orientation preview: landscape required; portrait SHOULD be supported through a separate responsive layout or documented reflow behavior.
- Device/canvas presets: provide a generic tablet landscape preset plus custom canvas ratio.
- Zoom levels and Fit Canvas to Window.

The Designer SHOULD use WebView2 to host the same web renderer shipped by Host. WPF provides Windows-native editing chrome and file dialogs; a shared JavaScript/HTML canvas implementation handles dashboard rendering and pointer interaction. This reduces the risk that Designer preview differs from Safari. WebView2 WPF integration is documented by Microsoft. [R4]

## 7.9 Save, Save As, import/export

- Save writes the current profile to its selected package folder.
- Save As creates a new profile folder and updates the profile ID or prompts the user to preserve/duplicate ID appropriately.
- Import opens an existing profile folder or ZIP package.
- Export creates a self-contained folder or ZIP containing `game.json` and referenced assets.
- Export must not include machine-specific paths, pairing secrets, Host settings or logs.
- Designer must validate file references, missing assets, duplicate IDs and unsupported schema versions.
- Save operations must be atomic or use a temporary file followed by replacement to avoid corrupting profiles on crash.
- Designer must preserve unknown extension data where safe, rather than destroying fields it does not understand.

---

# 8. iPad Dashboard requirements

## 8.1 Main screens

1. **Connection screen:** host URL, pairing status, connection help and reconnection state.
2. **Game library:** cards or a list of available profiles, each with icon, name and optional description.
3. **Game dashboard:** selected game's pages/tabs and controls for current page.
4. **Connection/settings overlay:** host name, device name, selected game, current page and disconnect/reconnect control.

## 8.2 Game library

- Show only profiles successfully loaded by Host.
- Provide search if the library grows beyond a small number of games (SHOULD).
- Use profile icon/thumbnail when supplied; otherwise use a standard fallback.
- Show unavailable/error state for invalid profiles only if a useful user-facing reason can be shown; do not expose raw paths or stack traces.
- Tapping a game loads its default page.
- Provide a clear way to return to the game list.

## 8.3 Pages/tabs

- Display the current game's pages as named tabs or a page selector.
- Page order follows the profile.
- Current page is visually distinct.
- Support horizontal scrolling/overflow when many pages exist.
- Page switching releases all active held inputs before rendering the next page.
- Button-triggered page navigation MUST use stable page IDs.
- Page navigation must not send a key by itself unless explicitly configured.

## 8.4 Control rendering and touch

- Render buttons, labels, sliders and page links from the profile definition.
- Controls must scale responsively while preserving intentional spacing and shape.
- Landscape is the primary V1 tablet orientation.
- Touch controls must use pointer events and support multiple simultaneous touch pointers.
- Prevent browser text selection, accidental double-tap zoom and context menus on the control surface where appropriate, while preserving accessibility and normal browser navigation outside the control area.
- Do not use click-only behavior for hold controls; use pointer down/up/cancel and visibility/disconnect handling.
- Support visual pressed state, disabled state, toggle state and connection feedback.
- A touch cancellation, browser page hide, orientation change, page switch or disconnection MUST release held controls.

## 8.5 Touch target and accessibility

- Minimum recommended touch target: 44 CSS pixels/points in the rendered UI; larger is preferred for couch use.
- User-defined button sizes may be smaller, but Designer should warn when important controls are below the recommended target.
- Labels must remain readable at typical tablet viewing distance.
- Text labels are required even when icons are present unless an accessible label is explicitly configured.
- Color MUST NOT be the only indication of control meaning/state.
- Support sufficient contrast and a high-contrast profile/theme.
- Landscape and portrait support must be tested on a supported iPad model; profile layouts may provide orientation-specific variants.

## 8.6 Slider limitation

V1 may include slider controls in the profile model and dashboard, but the product must be precise about what a keyboard-only slider can do.

A slider mapped to a game that only accepts incremental keyboard keys cannot know the game's current internal throttle value. Therefore:

- A **relative slider** can send configured increase/decrease pulses as the slider moves; it is an approximate command surface, not confirmed game-state telemetry.
- A **repeat control** can hold/repeat a key while pressed.
- An **absolute slider** is only valid when a supported integration or a known game command can set an absolute value. Do not imply absolute accuracy without feedback or a deterministic game command.
- Designer must let authors choose the mode and explain the limitation in the inspector.

This distinction is especially relevant to flight simulators such as TIE Fighter.

---

# 9. Game profile package and JSON schema

## 9.1 Profile package layout

A profile is a portable directory, not just a lone JSON file when it contains images or icons.

```text
TIE-Fighter/
  game.json
  assets/
    game-icon.png
    page-propulsion.png
    icons/
      throttle-up.svg
      throttle-down.svg
```

The Host's `Games` directory contains one folder per profile:

```text
CouchKeys/
  CouchKeys.Host.exe
  Games/
    X-Wing/
      game.json
      assets/
    TIE-Fighter/
      game.json
      assets/
```

Profile folders are portable. Paths must be relative to the profile root. Profiles must not contain arbitrary executable content.

## 9.2 Required top-level fields

| Field | Type | Description |
|---|---|---|
| `schemaVersion` | string | Version of the profile schema, e.g. `1.0`. |
| `id` | string | Stable unique profile ID. |
| `name` | string | User-facing game name. |
| `description` | string, optional | Short description. |
| `version` | string | Profile content version. |
| `icon` | relative path, optional | Profile icon asset. |
| `defaultPageId` | string | Page selected when the game opens. |
| `display` | object | Default orientation and reference canvas. |
| `target` | object, optional | Foreground process allowlist for safe input gating. |
| `pages` | array | Ordered page definitions. |

## 9.3 Page fields

Each page contains:

- `id`: stable unique identifier.
- `name`: user-visible page/tab label.
- `order`: explicit ordering value or array order.
- `icon`: optional relative path or supported icon identifier.
- `accentColor`: optional theme accent.
- `layout`: default and optional orientation-specific layout metadata.
- `controls`: array of controls.

Page IDs are persistent references. Renaming a page must not break links to it. Deleting a page with inbound links requires confirmation and validation.

## 9.4 Control geometry

Use normalized coordinates in the range 0.0 to 1.0 relative to the logical canvas:

```json
"bounds": {
  "x": 0.05,
  "y": 0.10,
  "width": 0.28,
  "height": 0.20
}
```

The runtime calculates final pixel/point positions from the available viewport, safe areas and selected orientation. Designer stores normalized geometry, not absolute screen pixels. Geometry must be clamped/validated so controls do not unintentionally render outside the usable canvas. Intentional edge bleed, if ever supported, must be explicit.

## 9.5 Control types

V1 minimum control types:

- `button`: tap, hold, repeat, toggle or macro action.
- `label`: non-interactive title, separator or note.
- `pageLink`: navigates to another page.
- `slider`: relative/repeat slider and future absolute slider mode with declared support requirements.

The model should be extensible for future dials, joysticks, radial controls, images and telemetry indicators without requiring an incompatible profile rewrite.

## 9.6 Action types

V1 action types:

- `key`: one keyboard key with tap/hold/repeat/toggle behavior.
- `keyChord`: modifier(s) plus key, e.g. Ctrl+M or Alt+C.
- `macro`: bounded sequence of key-down, key-up and delay actions.
- `pageNavigation`: navigate to an existing page ID.
- `relativeSlider`: translate slider movement into configured incremental key pulses.

The Host MUST interpret actions from the validated profile. The iPad MUST send control identifiers and interaction events, not arbitrary raw Windows virtual-key codes. This prevents the client from turning the Host into an unrestricted remote keyboard endpoint.

## 9.7 Key representation

A key definition must be unambiguous and serializable. Recommended format:

```json
"key": {
  "mode": "virtualKey",
  "code": "M"
}
```

Support an optional scan-code representation for games that are sensitive to keyboard layout or physical key location:

```json
"key": {
  "mode": "scanCode",
  "code": "0x32",
  "extended": false
}
```

The Designer should present a friendly key picker and show the resolved key name. The internal model must distinguish printable character input from physical key input and document keyboard-layout implications.

## 9.8 Example profile excerpt

```json
{
  "schemaVersion": "1.0",
  "id": "com.couchkeys.example.tie-fighter",
  "name": "TIE Fighter",
  "version": "1.0.0",
  "description": "Example multi-page flight control dashboard.",
  "defaultPageId": "propulsion",
  "display": {
    "orientation": "landscape",
    "referenceWidth": 1024,
    "referenceHeight": 768,
    "safeArea": true
  },
  "target": {
    "processNames": ["dosbox.exe"],
    "windowTitleContains": []
  },
  "pages": [
    {
      "id": "propulsion",
      "name": "Propulsion",
      "order": 0,
      "controls": [
        {
          "id": "throttle-up",
          "type": "button",
          "label": "THROTTLE +",
          "bounds": { "x": 0.36, "y": 0.10, "width": 0.28, "height": 0.20 },
          "style": { "variant": "primary", "color": "#234A68" },
          "action": {
            "type": "key",
            "key": { "mode": "virtualKey", "code": "UP" },
            "behavior": "repeat",
            "repeat": { "initialDelayMs": 350, "intervalMs": 90 }
          }
        }
      ]
    }
  ]
}
```

This is illustrative. The actual schema must be published as a JSON Schema file, validated in Designer and Host, and covered by tests. Example game key mappings must be verified from the game's actual control documentation; do not assume the example UP key is correct for TIE Fighter.

## 9.9 Schema evolution

- Every profile includes `schemaVersion`.
- Host must support the current schema version and may support the immediately previous version if a migration exists.
- Designer must offer migration when opening an older version and retain a backup.
- Unknown required features must cause a clear unsupported-profile message; silently dropping controls is forbidden.
- Unknown optional fields should be preserved where possible.
- Schema changes require fixtures, migration tests and release notes.

---

# 10. Windows keyboard input engine

## 10.1 API and boundaries

Use the supported Windows `SendInput` API through a small, isolated C# interop component. Microsoft documents `SendInput` as synthesizing keyboard, mouse and button events. It inserts events into the system input stream and is subject to User Interface Privilege Isolation (UIPI): a process can inject input only into applications at an equal or lower integrity level. [R6]

The Host MUST NOT use kernel drivers, process injection, undocumented input paths or anti-cheat evasion techniques. It must not promise compatibility with every game.

## 10.2 Foreground target guard

`SendInput` does not send input to a process handle chosen by CouchKeys; it inserts events into the system input stream. The foreground application receives normal keyboard input. Therefore the Host must implement a focus guard:

1. Each profile may declare one or more target executable process names and optional window-title match conditions.
2. Before new synthetic key-down/tap/repeat actions, Host checks the current foreground window/process.
3. If the foreground target does not match, Host rejects the action and reports “Game not in foreground” to the iPad.
4. If the target loses foreground focus while keys are held, Host releases CouchKeys-owned synthetic keys and pauses input.
5. Host MUST NOT call `SetForegroundWindow` to force the game to the front.
6. User may configure or disable target matching with an explicit warning, but safe matching is the default.

Some Steam overlays, launchers, exclusive full-screen modes and game wrappers may change the foreground process. The profile must allow the user to configure the correct executable/process name. This behavior requires real-game testing.

## 10.3 UIPI/elevation behavior

- Host runs at standard user integrity by default.
- If target game is elevated above Host, Windows may block injected input.
- Host should detect an obvious elevation mismatch where possible and explain the issue.
- Host must not silently elevate itself.
- Installer must not request permanent Administrator execution for the Host.
- An optional documented manual troubleshooting path may explain that equal integrity levels are required, but product UX should recommend launching the game normally rather than running Host elevated.

## 10.4 Input event model

For every active button, Host maintains explicit state:

- `Released`
- `Pressed`
- `Repeating`
- `ToggledOn`
- `ToggledOff`

Support:

- `Tap`: key-down followed by key-up.
- `Hold`: key-down on pointer-down; key-up on pointer-up/cancel.
- `Repeat`: initial delay followed by repeated key presses or held repeat as configured; exact semantics must be explicit in the profile.
- `Toggle`: alternate between key-down and key-up on each tap, with clear visual state.
- `KeyChord`: modifier down, primary key down/up, modifier up; hold chords must release in reverse/safe order.
- `Macro`: deterministic, bounded sequence; must end in a clean released state.

The model must clearly distinguish “key remains down for as long as control is held” from “send a repeated tap every N milliseconds.” Both are useful and must not be conflated.

## 10.5 Key-state accounting and safety

- Track every key-down initiated by CouchKeys.
- Use reference counting or equivalent ownership accounting when multiple controls/macros hold the same key.
- A release from one control must not release a key still held by another CouchKeys action.
- Page switch, profile switch, connection loss, focus loss, client page hide, Host exit and watchdog expiry trigger release-all for CouchKeys-owned keys.
- Release-all must be idempotent.
- Duplicate pointer-up or network events must not create stuck states.
- Input state must expire if the client stops sending its heartbeat/press lease.
- Host must expose a visible emergency Release All command in its tray/status UI.
- Test interaction with physical keyboard-held keys; do not assume synthetic and physical states are independent. Use Windows keyboard-state queries where appropriate and document any unavoidable limitation. Microsoft notes that `SendInput` does not reset current keyboard state. [R6][R7]

## 10.6 Macros

Macros are limited to predefined keyboard actions and delays. They MUST NOT execute shell commands, scripts, files, URLs or arbitrary code. V1 macro constraints:

- Maximum sequence length and total duration are configurable but bounded.
- Every macro must release all keys it pressed when complete, canceled or interrupted.
- User can cancel all currently running macros through Release All.
- Macro start/stop state is visible in the client.
- Macro execution is serialized or explicitly concurrent according to documented action semantics.

## 10.7 Games and anti-cheat

CouchKeys is a user-driven keyboard accessibility/convenience tool. It does not bypass anti-cheat or game protections. Some games may reject simulated input, prohibit automation or impose terms-of-service restrictions. The product must tell users to follow each game's rules. No stealth, injection evasion or anti-cheat circumvention is in scope.

---

# 11. Network protocol and connection lifecycle

## 11.1 Transport

- HTTP serves the dashboard and profile metadata.
- WebSocket provides persistent bidirectional communication for control events, status changes and heartbeats.
- Server implementation SHOULD use ASP.NET Core/Kestrel hosted within CouchKeys Host.
- WebSocket is appropriate for low-latency two-way dashboard communication. [R3]

## 11.2 Pairing and authorization

- Host generates a pairing secret or short-lived numeric pairing code.
- Host presents a local URL and QR code containing the URL and a short-lived pairing reference, not a permanent unrestricted command token.
- User confirms pairing on the iPad.
- Host creates a per-device revocable credential/token.
- Paired device name and last-connected time are visible in Host.
- User can revoke a device from Host settings.
- A new device cannot send control messages until paired and granted the active controller lease.
- The pairing code expires after a short configurable period and is rate-limited against guessing.

## 11.3 WebSocket message envelope

All messages use a versioned JSON envelope, for example:

```json
{
  "protocolVersion": 1,
  "messageId": "unique-id",
  "type": "controlDown",
  "sessionId": "session-id",
  "sequence": 1042,
  "timestampUtc": "2026-12-12T14:00:00Z",
  "payload": {
    "profileId": "com.couchkeys.example.tie-fighter",
    "pageId": "propulsion",
    "controlId": "throttle-up",
    "pointerId": 1
  }
}
```

The client sends control IDs and interaction state; it does not send arbitrary Windows key codes. Host resolves the action from the validated active profile.

## 11.4 Message types

Minimum message types:

**Client to Host:** `hello`, `pair`, `selectProfile`, `selectPage`, `controlDown`, `controlUp`, `controlTap`, `pointerCancel`, `heartbeat`, `releaseAll`, `requestStatus`.  
**Host to Client:** `helloAck`, `pairResult`, `profileCatalog`, `profileSelected`, `pageSelected`, `hostStatus`, `focusStatus`, `actionResult`, `heartbeatAck`, `error`, `forceRelease`, `profileCatalogChanged`.

Message schema must be versioned and documented. Validate message size, type, sequence and expected session/profile/page/control IDs. Reject unknown message types and rate-limit abusive clients.

## 11.5 Connection health and watchdog

- Client sends heartbeat periodically (recommended every 2–3 seconds).
- Host expires a session after a bounded missed-heartbeat interval (recommended 8–12 seconds; tune during testing).
- When a session expires, Host immediately revokes its control lease and releases all active keys.
- Client attempts reconnection with bounded exponential backoff.
- After reconnection, client must revalidate selected profile/page and may not assume held keys remain down.
- Host sends status updates for focus lost/restored, profile reload, page change, connection loss and errors.

## 11.6 Network security baseline

V1 is intended for trusted private home networks. Host must:

- Bind only to private LAN interfaces by default.
- Require paired-device authorization for WebSocket control messages.
- Use an unpredictable per-installation secret and per-device credentials.
- Reject cross-origin browser requests not matching the Host origin/expected local dashboard.
- Avoid exposing administrative profile editing or arbitrary commands over the network.
- Limit payload size and action rates.
- Never execute profile content as code.
- Provide an explicit “disable network access” setting and a visible Host status.

The initial HTTP/WebSocket local-network deployment does not encrypt traffic. This trade-off must be stated in the security documentation. Before broad commercial release, evaluate a trusted TLS approach that remains practical for iPad Safari on a private LAN. Do not ship a self-signed-certificate workflow that produces unexplained browser warnings. If HTTP remains the V1 design, use pairing tokens, private-subnet binding, no internet listener, a user warning and documented threat model.

---

# 12. Security, privacy and trust model

## 12.1 Data CouchKeys stores

- Game-profile JSON and user-supplied assets.
- Host settings (port, startup preference, selected profile, network binding preference).
- Paired-device identifiers and revocable authentication tokens.
- Local diagnostic logs.

CouchKeys does not need to collect game content, passwords, Steam credentials, personal identity data or telemetry from the game.

## 12.2 Privacy principles

- No account required.
- No cloud service required.
- No analytics or telemetry enabled by default.
- No upload of profiles, logs or crash reports without explicit user consent.
- Logs must not contain pairing secrets or full authentication tokens.
- User profiles are user-owned and may be exported, copied or deleted.
- Provide a clear privacy statement for any future optional online update-check or diagnostics feature.

## 12.3 Threat model

| Threat | Mitigation |
|---|---|
| Unknown device on LAN sends key events | Pairing, per-device tokens, active controller lease, local interface binding |
| Web page from another origin attempts to send control messages | Origin validation, token authorization, WebSocket handshake validation |
| Replayed/duplicated event leaves key stuck | Sequence numbers, idempotent release, watchdog, release-all on disconnect |
| Malformed profile causes crash or code execution | JSON schema validation, no script execution, safe asset paths, bounded sizes |
| Profile asset path escapes profile folder | Canonicalize and enforce root-bound relative path access |
| Elevated game rejects input | UIPI detection/explanation; no silent elevation or bypass |
| Host accepts commands while desktop or wrong application is active | Foreground process guard and explicit profile target configuration |
| User's home network is untrusted/guest network | Warn, bind to private network only, pair only intended iPad, document local HTTP risk |
| Malicious profile or macro performs dangerous action | Typed action whitelist; no shell/script execution; bounded macros |

## 12.4 Safe asset handling

- Only allow relative asset paths within the profile package.
- Reject `..` traversal and absolute paths.
- Allow a documented safe set of image formats in V1 (PNG, JPEG, SVG only if sanitized, otherwise raster only).
- Enforce asset size/dimension limits.
- Do not execute SVG scripts or embedded HTML.

---

# 13. Installer, startup, firewall and uninstall

## 13.1 Separate install roles

- CouchKeys Designer installer targets PC1.
- CouchKeys Host installer targets PC2.
- A combined installer MAY offer component selection, but the two applications remain separate binaries and can be installed independently.
- PC2 must not need Designer.
- PC1 must not need Host.

## 13.2 Host installation

Recommended options:

- Install per-user into a writable directory such as `%LOCALAPPDATA%\Programs\CouchKeys` so the `Games` folder can remain adjacent to Host executable as required.
- Create `Games`, `Settings` and `Logs` directories.
- Create Start Menu shortcut.
- Optional desktop shortcut.
- Optional run at user sign-in.
- Optional Windows Firewall rule.
- Display a pairing QR code and local URL after first run.
- Do not require administrator privileges for normal runtime.

## 13.3 Startup

- Startup is optional and off/on choice is shown during install and in Host settings.
- Use a per-user Windows startup mechanism; avoid a system service for V1.
- Startup can be disabled from Host settings and Windows Startup Apps.
- If Host fails to start, it must not block Windows login.

Windows documents current-user startup registration and the Startup Apps interface. [R8]

## 13.4 Firewall setup

- Host uses a configurable local TCP port.
- Installer may add an inbound application/port rule limited to Private network profile and local subnet where technically supported.
- Never open the port to Public networks by default.
- Explain why the rule is needed: to let the iPad connect to PC2.
- Request elevation only for the firewall operation if required.
- If the user declines, Host must still run locally and provide manual instructions/status showing that remote access may be blocked.
- Provide a “Repair firewall rule” action.

Microsoft recommends narrow, well-documented firewall rules and application/port scope. [R9]

## 13.5 Uninstall

One-click uninstall MUST:

- Stop Host and release all active keys.
- Remove startup registration and shortcuts.
- Remove the CouchKeys firewall rule if CouchKeys created it.
- Remove Host/Designer binaries and registered components.
- Offer the user a clear choice to preserve or delete game profiles and assets.
- Remove paired-device tokens and local credentials.
- Preserve user data by default unless user explicitly chooses full removal.
- Not remove unrelated firewall rules, startup entries or files.

## 13.6 Updating

V1 may use a manual update package. If an automatic update check is added later:

- It must be opt-in or clearly disclosed.
- It must fetch only signed release metadata/binaries from the official distribution source.
- Verify signatures/hashes before replacement.
- Never update profile JSON without user consent.
- Maintain rollback or backup of the last working executable/configuration.

---

# 14. Commercial product requirements

## 14.1 Packaging and signing

- Release executables and installer should be Authenticode-signed.
- Build artifacts should be reproducible where practical.
- Publish a dependency inventory/SBOM and third-party license notices.
- Include version information, product metadata, publisher identity and support URL in file properties.
- Maintain separate version numbers for Host, Designer, protocol and profile schema.
- Provide x64 release first. ARM64 may be considered after demand and compatibility testing.

## 14.2 Product identity

- Product name “CouchKeys” is provisional pending trademark, product-name and domain clearance.
- Visual identity should be consistent across Designer, Host tray icon, installer and iPad dashboard.
- Do not bundle third-party game logos, screenshots, soundtracks or game artwork unless rights are secured. Sample profiles should use generic placeholder assets or user-supplied artwork.

## 14.3 Licensing and profile sharing

- CouchKeys software licensing is separate from game-profile licensing.
- Profile packages should include optional author, profile version, description and license metadata.
- Users must have rights to redistribute included artwork/assets.
- No game executables, game files, manuals or copyrighted game resources should be distributed with sample profiles.

## 14.4 Supportability

- Provide About/version screen, logs directory, diagnostics export and clear connection troubleshooting.
- Provide documented minimum/recommended network configuration.
- Support Windows 11 x64 and current supported iPadOS/Safari versions for launch; publish exact compatibility matrix.
- Keep profiles readable/editable outside the app, with documented schema and migration policy.

---

# 15. Non-functional requirements

## 15.1 Performance targets

Targets to verify on representative hardware; they are acceptance goals, not guarantees independent of network/game load.

| Metric | Target |
|---|---|
| Host idle CPU | Near-zero average on modern Windows 11 PC; no busy polling |
| Host idle memory | Target under 150 MB for the Host process excluding browser memory on iPad |
| Host launch to tray-ready | Target under 3 seconds on supported PC |
| Dashboard initial load over home Wi-Fi | Target under 2 seconds after first connection |
| Host input dispatch | Target under 10 ms from validated message receipt to SendInput call |
| End-to-end touch-to-key (healthy local Wi-Fi) | Target p95 under 100 ms; measure and report actual values |
| Profile catalog refresh | Target under 1 second for 100 small profiles |
| Designer canvas | Smooth drag/resize at 60 Hz on a typical modern Windows 11 PC |

## 15.2 Reliability

- Host must continue running when iPad disconnects/reconnects.
- Invalid profile must not crash Host.
- Host restart must not leave keys logically pressed; restart begins with all keys released.
- Network message retries/duplicates must not cause repeated unintended actions.
- File watcher events must be debounced; partially copied profile folders must not be loaded until complete/valid.
- Designer autosave/recovery is a SHOULD; at minimum, warn on unsaved changes and retain backup before destructive save.

## 15.3 Compatibility

- Windows 11 x64 Host and Designer for V1.
- iPad Safari on a published support matrix.
- Common home Wi-Fi router configurations.
- USB/keyboard/game use cases with Steam Big Picture and direct desktop game launch.
- Test with windowed, borderless and exclusive full-screen games when available.
- Do not claim support for elevated games, protected games or anti-cheat games unless verified and permitted.

## 15.4 Accessibility and usability

- Designer controls accessible by keyboard where practical.
- Clear focus indicators in Designer.
- Meaningful error text, not raw stack traces.
- Touch targets sized for use at a distance.
- Color contrast and text-size considerations.
- Avoid reliance on color alone.
- Provide user control over button label size, colors and density.

---

# 16. Logging, diagnostics and error handling

## 16.1 Host logs

Logs should include:

- Host start/stop and version.
- Local listener start/stop and selected port/interface (avoid logging secrets).
- Pairing success/failure category (not the code/token).
- Device connect/disconnect and lease ownership.
- Profile load/validation errors.
- Active game/process focus status.
- Input dispatch success/failure counts and reason categories.
- Watchdog releases and emergency release-all events.
- Firewall status if queryable.

Logs should rotate and have a configurable retention limit. The user can export a diagnostic bundle. No logs or profiles are uploaded automatically.

## 16.2 User-facing errors

Examples:

- “iPad is not on the same network as this PC.”
- “Windows Firewall may be blocking CouchKeys. Check the Private network rule.”
- “This device is not paired. Pair it from CouchKeys Host.”
- “The game is not in the foreground. Return to the game to resume controls.”
- “The game is running as Administrator. CouchKeys cannot inject input into a higher-privilege app.”
- “This game profile uses an unsupported schema version.”
- “Control action is invalid or missing a key mapping.”
- “Connection lost. All held keys have been released.”

Every error must include a user-understandable explanation and a next action where possible.

---

# 17. Verification and acceptance criteria

The engineering agent must maintain automated tests for profile parsing, validation, layout math, protocol handling and input state. Hardware/manual tests are required for iPad Safari and real Windows game input.

## 17.1 Designer acceptance tests

| Test ID | Scenario | Expected result |
|---|---|---|
| D-001 | Create new profile | Valid profile scaffold and default page created |
| D-002 | Open existing game.json | Game profile and all pages/controls load |
| D-003 | Draw a button using drag rectangle | Button created at matching bounds and selected |
| D-004 | Resize/move button | Geometry updates accurately and persists |
| D-005 | Select multiple buttons and align left | All selected controls align to common left edge |
| D-006 | Distribute controls | Equal gaps or centers are calculated according to command definition |
| D-007 | Fit a row to width | Selected row uses usable width with configured margins/gaps |
| D-008 | Add/rename/reorder pages | Tab names/order update and persist |
| D-009 | Preview mode | No editor handles; rendering matches dashboard client |
| D-010 | Save As to new folder | Portable folder written with valid JSON/assets |
| D-011 | Invalid key action | Validation error shown and export blocked or warning handled according to severity |
| D-012 | Missing image asset | Clear error shown; no crash |
| D-013 | Open older schema version | Migration path offered; original backup retained |

## 17.2 Host acceptance tests

| Test ID | Scenario | Expected result |
|---|---|---|
| H-001 | Start Host | Tray icon appears; server starts; no console window |
| H-002 | No iPad connected | Disconnected tray state shown |
| H-003 | iPad pairs | Tray changes to connected state and device is shown |
| H-004 | Add profile folder | Valid profile appears without restarting Host |
| H-005 | Invalid JSON | Profile is rejected and diagnostic explains why |
| H-006 | iPad controlTap | Correct key-down/up reaches foreground test app |
| H-007 | iPad hold/release | Key remains down while held and is released on pointer-up |
| H-008 | Network disconnect during hold | Watchdog releases all CouchKeys-owned keys |
| H-009 | Switch page during hold | Previous page key released before new page active |
| H-010 | Wrong app has focus | Input blocked and iPad shows focus warning |
| H-011 | Target loses focus during hold | All held keys released immediately |
| H-012 | Elevated target | UIPI/integrity limitation explained; no silent elevation |
| H-013 | Exit Host while holding key | All keys released before process exits |
| H-014 | Duplicate WebSocket event | No duplicate or stuck key state |
| H-015 | Unpair device | Device can no longer send control events |

## 17.3 iPad acceptance tests

| Test ID | Scenario | Expected result |
|---|---|---|
| I-001 | Open Host URL in Safari | Connection/pairing page loads |
| I-002 | Pair device | Device receives authorized state and game library |
| I-003 | Select game | Default page displayed |
| I-004 | Switch tabs | Correct page and controls displayed |
| I-005 | Simultaneous two-finger interaction | Both control events tracked independently |
| I-006 | Touch cancel/orientation change | Active held controls released |
| I-007 | Safari background/lock screen | Host eventually expires session and releases held keys |
| I-008 | Reconnect after Wi-Fi loss | Session re-establishes safely; no held state resurrected |
| I-009 | Profile refresh on Host | Updated game library is received |
| I-010 | Small viewport/portrait | Controls reflow or orientation-specific layout works as specified |

## 17.4 Installer acceptance tests

- Install Host without Designer and verify Host runs.
- Install Designer without Host and verify profile editing works.
- Optional startup enabled/disabled as selected.
- Firewall rule added only when selected, limited to Private network scope, and removed on uninstall.
- Declining firewall elevation does not prevent local Host startup.
- Uninstall removes application/shortcuts/startup/rule and offers profile preservation/deletion.
- Portable profile directory survives app upgrade.
- Reinstall can discover and reuse preserved profiles.

## 17.5 End-to-end release gate

V1 must not ship until the following path passes on real devices:

1. Design a profile in Designer on PC1.
2. Export profile folder.
3. Copy folder to PC2 Host `Games` directory.
4. Start Host in tray.
5. Pair an iPad using Safari over home Wi-Fi.
6. Select the game and page.
7. Press, hold and release multiple controls while the game runs in foreground.
8. Verify no key remains stuck after page switch, Wi-Fi drop, Safari background or Host exit.
9. Verify game continues receiving ordinary physical keyboard/controller input normally.
10. Verify profile can be modified in Designer, re-exported and replaced on PC2 without corrupting the library.

---

# 18. Implementation plan

The sequence prioritizes proof of the complete two-PC/iPad architecture before building a large feature set.

## Phase 0 — Architecture and repository baseline

- Establish a clean solution and build pipeline.
- Create shared profile-model and protocol libraries.
- Confirm single-file Host publish and separate Designer publish.
- Create blank Host tray app and blank Designer shell.
- Decide WebView2 deployment and verify preview renderer can be shared.
- Document installer approach and app-data paths.

**Exit criteria:** both Windows executables build, launch and are independently usable; no coupling requires both on one PC.

## Phase 1 — Host and iPad connectivity vertical slice

- Host tray icon and status window.
- Embedded HTTP server.
- Pairing and WebSocket session.
- Basic iPad game-library page with one built-in demo profile.
- Connection/disconnection indicator on Host tray.

**Exit criteria:** PC2 Host runs in tray and iPad Safari connects/pairs locally.

## Phase 2 — Keyboard input vertical slice

- Typed action model.
- `SendInput` implementation.
- Simple A/B/C test profile.
- Tap, hold, key-up, focus guard and emergency release-all.
- Heartbeat watchdog and multi-touch pointer identifiers.

**Exit criteria:** iPad can send test key events to a foreground test application; disconnect/focus loss never leaves a key stuck.

## Phase 3 — Multi-page dashboard and portable profile loader

- JSON profile validation and catalog reload.
- Game selection, multiple named pages and tabs.
- Button appearance and responsive scaling.
- Copy profile folder to PC2 and load without restart.

**Exit criteria:** external JSON profile controls the iPad interface end-to-end.

## Phase 4 — Designer minimum viable authoring tool

- New/Open/Save/Save As.
- Page creation/rename/reorder/delete.
- Rubber-band button creation, selection, movement and resize.
- Properties inspector for label, appearance, geometry, key action and behavior.
- Undo/Redo.
- Shared renderer Preview Mode.
- Export/import portable profile folder.

**Exit criteria:** user can create the A/B/C demo profile entirely through Designer and run it on PC2/iPad.

## Phase 5 — Layout quality and commercial controls

- Alignment/distribution/equal size/Fit to Width.
- Grid snapping and smart guides.
- Macro/action editor with safeguards.
- Installer and uninstaller.
- Firewall setup and startup option.
- Signed binaries, logs, diagnostics, version/about and dependency notices.

**Exit criteria:** commercial beta installation and uninstallation are repeatable; profile authoring and runtime are stable.

## Phase 6 — Game profiles and polish

- X-Wing profile.
- TIE Fighter profile with Propulsion page as a showcase.
- Additional sample profile using generic assets.
- Documentation and troubleshooting guides.
- iPad responsiveness and device testing.

**Exit criteria:** complete end-to-end release gate passes.

---

# 19. Risks, constraints and decisions to preserve

| Risk/constraint | Required handling |
|---|---|
| `SendInput` is subject to UIPI | Keep Host non-elevated by default; explain elevated-game incompatibility; do not bypass UIPI. |
| `SendInput` targets the global input stream | Foreground process guard; never steal focus; release on focus loss. |
| Some games ignore synthetic input or prohibit automation | Publish compatibility caveat; no anti-cheat evasion; test supported games. |
| Wi-Fi loss during a hold | Heartbeat, input lease and release-all watchdog. |
| Designer preview differs from iPad | Shared dashboard renderer and screenshot/layout regression tests. |
| Profile copied with missing assets | Self-contained package, relative paths, validation and missing-asset warnings. |
| User modifies JSON manually and breaks it | Schema validation, clear errors and backup before migration. |
| iPad aspect ratio changes | Normalized layout, safe areas, orientation testing and optional orientation-specific variants. |
| Slider cannot know game state | Clearly distinguish relative key-pulse slider from true absolute control. |
| HTTP on private LAN is unencrypted | Pairing/authentication, private interface binding, explicit warning and TLS review before broad release. |
| Game profiles could contain unsafe content | Typed allowlisted actions; no script or command execution. |
| Commercial name conflict | Treat CouchKeys as working name pending trademark/domain clearance. |

## 19.1 Decisions already made

The following are settled product requirements and should not be revisited without a concrete technical reason:

1. Product name currently used in the project is CouchKeys.
2. Designer and Host are separate Windows applications/executables.
3. Designer runs on PC1; Host runs on PC2; iPad connects to PC2.
4. Designer creates JSON game profiles and exports portable folders.
5. Host reads profiles from its `Games` folder next to the executable in the default installation layout.
6. Host runs in the Windows system tray.
7. Tray icon visibly indicates iPad connection state.
8. iPad browser displays a game-selection menu and each game's named pages/tabs.
9. Multiple pages per game are fundamental, e.g. Propulsion, Weapons, Targeting, Systems and Navigation.
10. Designer supports drag/rubber-band rectangle creation of controls.
11. Designer supports visual selection/move/resize, Preview, Save, Save As and layout tools including Fit to Width.
12. iPad control presses are translated by Host into keyboard events.
13. The Host must release keys reliably after all interruption conditions.
14. The core product is local-first and does not require cloud accounts or subscriptions.
15. The installer offers startup and scoped firewall options; uninstall is straightforward and preserves user data by default.

## 19.2 Open engineering decisions

The engineering agent should investigate and recommend, then record the decision:

- Exact Designer WebView2 version/runtime deployment behavior and fallback if runtime is missing.
- Exact local-network HTTP/TLS approach acceptable to iPad Safari and commercial security review.
- Whether one or multiple iPads may be paired and how the single active control lease is transferred.
- Whether Host profile changes apply immediately to an active dashboard or require a reload prompt.
- Exact profile folder ZIP/package convention and import behavior.
- Whether V1 slider control is included or deferred until relative key-pulse behavior is tested.
- Exact supported Windows/iPadOS versions and minimum device/browser matrix.
- Installer technology and code-signing/distribution provider.
- Whether an optional process-launch integration is needed later to select the correct profile automatically.

Do not block initial development on optional future functionality. Implement the smallest secure version that satisfies the MUST requirements.

---

# 20. Engineering handoff instructions for the AI coding agent

The coding agent must follow this workflow:

1. Read the entire specification and summarize the architecture and major constraints before making code changes.
2. Inspect the current repository or create a clean repository structure if none exists.
3. Produce a proposed solution/project tree and a requirement-to-project mapping.
4. Implement the shared profile schema and validator before large UI work.
5. Implement Host and Designer as genuinely separate executables from the start.
6. Implement the Host/iPad connection and keyboard safety vertical slice before polishing the Designer.
7. Build automated tests for profile validation, geometry, protocol sequencing, key state and release-all behavior.
8. Keep the iPad runtime and Designer preview on the same renderer.
9. Maintain a working build at each milestone. Do not create a large unbuildable code dump.
10. Provide an explicit manual test checklist after each hardware-dependent milestone.
11. Keep README, architecture decision records and profile-schema docs current.
12. Do not claim support for an input behavior or game without a test demonstrating it.
13. Never bypass Windows security restrictions or anti-cheat mechanisms to make a demonstration appear to work.
14. Before release, complete the acceptance tests and create signed, versioned artifacts for Host, Designer and installer.

## 20.1 Required first engineering response

Before writing implementation code, the AI agent should return:

- A concise architecture summary.
- A proposed repository/project structure.
- A dependency list with license and deployment implications.
- A list of technical risks, especially WebView2, HTTP/TLS on iPad Safari, `SendInput`/UIPI, and focus detection.
- A milestone-1 implementation plan with tests.

The agent should then proceed with Phase 0 and Phase 1 unless the user explicitly requests a different sequence.

---

# Appendix A — Initial sample profile plan

The first sample profile should be deliberately small and generic:

**Example ABC**
- One game profile.
- One page.
- Three buttons A, B and C.
- A sends A, B sends B, C sends C.
- Demonstrates tap and visual pressed state.

The next profile should prove all essential interaction categories:

**Example Advanced**
- Page 1: Buttons (tap/hold/repeat/toggle).
- Page 2: Key chords and macros.
- Page 3: Navigation/page links.
- At least one two-finger interaction.

Then use the real gaming profiles:

**TIE Fighter**
- Propulsion, Weapons, Targeting, Systems, Navigation and General pages.
- Propulsion is the first demonstration page, especially relative throttle controls.
- The key mapping must be based on the user's selected TIE Fighter DOS/PC version and verified against its actual control configuration.

**X-Wing**
- Flight, Targeting, Systems, Wingmen and Views pages.
- Control mappings must be verified for the user's actual X-Wing DOS version and chosen keyboard configuration.

Do not bundle game files or copyrighted artwork with CouchKeys. Example profiles should contain generic graphics or artwork supplied/licensed by the profile author.

---

# Appendix B — Reference documentation

The following sources inform the recommended implementation. They are engineering references, not a substitute for testing the actual product and target games. URLs were checked on 12 December 2026.

- **[R1] .NET official support policy** — current .NET releases, LTS/STS tracks and end-of-support information: https://dotnet.microsoft.com/en-us/platform/support/policy
- **[R2] .NET single-file deployment** — single-file, self-contained Windows publishing and deployment considerations: https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview
- **[R3] ASP.NET Core WebSockets** — persistent bidirectional WebSocket communication in ASP.NET Core: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/websockets?view=aspnetcore-10.0
- **[R4] WebView2 in WPF** — embedding WebView2 in WPF applications and host/web communication: https://learn.microsoft.com/en-us/microsoft-edge/webview2/get-started/wpf
- **[R5] WPF documentation** — Windows desktop UI framework overview and capabilities: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/overview
- **[R6] Win32 SendInput** — simulated keyboard/mouse input and UIPI restrictions: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput
- **[R7] GetAsyncKeyState** — querying key state and caveats: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getasynckeystate
- **[R8] Windows startup applications** — Startup Apps and current-user registry startup locations: https://support.microsoft.com/en-us/windows/experience/startup-boot/configure-startup-applications-in-windows
- **[R9] Windows Firewall rules** — application/port rules and scoping recommendations: https://learn.microsoft.com/en-us/windows/security/operating-system-security/network-security/windows-firewall/rules
- **[R10] Apple iPad Safari web apps** — add a website to the Home Screen and open it as a web app: https://support.apple.com/en-us/guide/ipad/ipad8f1f7a29/ipados

---

**End of specification — CouchKeys CK-PDS-001 v1.0**
