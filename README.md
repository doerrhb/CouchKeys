# CouchKeys

<img width="400" height="218" alt="1" src="https://github.com/user-attachments/assets/b4a0ed7a-1159-4697-9767-89163d5c7792" />

CouchKeys is a local-first companion control system for PC gaming. Build a touchscreen control panel for a game on one Windows PC, copy it to your gaming PC, open it on an iPad, and tap a control. The game receives the configured keyboard action.

<img width="1150" height="864" alt="example" src="https://github.com/user-attachments/assets/107c8dc6-afde-4310-8aad-1ab4157c2f7e" />

It is not an emulator, a game launcher, a gamepad driver, a game-state reader, or an anti-cheat bypass. It needs no account, cloud service, or internet connection.

> **Security:** the iPad must be paired once with a code shown on the gaming PC before it can use the dashboard. The Host accepts requests only from private LAN addresses (and this PC), and refuses everything else. Traffic is plain HTTP on your LAN, with no TLS, so use a network you trust. See [Pairing an iPad](#pairing-an-ipad) and [Known limitations](#known-limitations).

## Contents

- [How it works](#how-it-works)
- [Status](#status)
- [Repository layout](#repository-layout)
- [Requirements](#requirements)
- [Build and run](#build-and-run)
- [Quick start](#quick-start)
- [Pairing an iPad](#pairing-an-ipad)
- [Using the Designer](#using-the-designer)
- [Game profile format](#game-profile-format)
- [Control types and actions](#control-types-and-actions)
- [The iPad dashboard](#the-ipad-dashboard)
- [Host protocol](#host-protocol)
- [Input safety](#input-safety)
- [Known limitations](#known-limitations)
- [Documentation](#documentation)
- [License](#license)

## How it works

CouchKeys has two Windows applications and one web client.

| Component | Runs on | What it does |
|---|---|---|
| **CouchKeys Designer** (WPF + WebView2) | Design PC (PC1) | Creates, edits, previews, validates, saves and exports game profiles. Opens no network port and sends no input. |
| **CouchKeys Host** (WinForms tray app + Kestrel) | Gaming PC (PC2) | Loads profiles from `Games\`, serves the dashboard over HTTP, receives control events over WebSocket, and injects keyboard input with `SendInput`. |
| **CouchKeys Dashboard** (`wwwroot/`, plain JavaScript) | iPad browser (Safari) | Shows the game library, game pages, and controls. Sends touch events to the Host. |

Data flow:

```
Designer (PC1)  --export folder-->  Games\<game>\game.json  (PC2)
iPad Safari  --HTTP GET /  and  WebSocket /ws-->  CouchKeys Host (PC2)
CouchKeys Host  --SendInput (scan codes)-->  focused game window (PC2)
```

The Designer and the Host are separate executables, but they ship in one installer (`CouchKeys-1.0.0-Setup.exe`) and install into the same folder. This departs from the specification, which describes them as separate installation roles. A profile is a portable folder of JSON that you can copy, back up, or edit by hand.

## Status

CouchKeys 1.0.0 is the first release. The features below are in place and have been installed and tested on Windows with an iPad. See [`docs/MILESTONES.md`](docs/MILESTONES.md) for the full plan and [`docs/CouchKeys_Product_Design_Specification_v1.0.md`](docs/CouchKeys_Product_Design_Specification_v1.0.md) for the product specification.

Included in 1.0.0:

- **Host:** tray icon with dashboard URL and exit; embedded web server on port 5055; game catalog scanned from `Games\`; profile validation; keyboard output with scan codes; reference-counted held keys; watchdog and heartbeat; release-all on disconnect, page change and exit.
- **Dashboard:** game library with a built-in "Full Keyboard" tile; game pages and page-link tabs; tap, hold, repeat, toggle and slider controls; multi-touch; latched modifiers.
- **Designer:** new, open, save and save-as; multiple named pages; rubber-band selection; Shift-select; group move; align and distribute; undo and redo; zoom; property inspector; validation issues panel; preview ("Play").
- **Pairing:** one-time pairing with a 6-character code; each iPad keeps its own token, and several iPads can be paired at once. Paired iPads can be removed from the tray menu.
- **LAN-only access:** requests from outside private address ranges are refused with 403.
- **Installer:** one `CouchKeys-1.0.0-Setup.exe` installs the Host and Designer into the same folder, with Start Menu shortcuts for both, optional desktop shortcuts, an optional startup entry, and a firewall rule for port 5055.
- **Sample profile:** `Games\TieFighter` (a converted TIE Fighter profile).

Not yet implemented: focus guard, sequence numbers, automated tests, the shared Core/Protocol/Input projects, and the iPad live-reload prompt. See [Known limitations](#known-limitations).

## Repository layout

```
CouchKeys.sln
docs/
  CouchKeys_Product_Design_Specification_v1.0.md   Product specification
  MILESTONES.md                                    Milestone plan
  couchkeyslogo.svg / .ico                         Logo
  couchkeysdesigner.svg / .ico                     Designer icon
schemas/
  game-profile-1.0.schema.json                     JSON Schema for game.json
installer/
  CouchKeys.Host.iss                               Inno Setup script for the installer
src/
  CouchKeys.Host/                                  Tray app, server, input engine
    Program.cs                 Entry point, Kestrel setup
    TrayApplicationContext.cs  Tray icon and menu
    DashboardServer.cs         HTTP routes and WebSocket endpoint
    ControlSession.cs          Protocol handling, watchdog, heartbeat
    KeyboardOutput.cs          SendInput wrapper, held-key reference counts
    GameCatalog.cs             Scans Games\ and validates profiles
    GameProfile.cs             Profile model and parser
    Controls.cs                Key names to scan codes
    Games\TieFighter\          Sample profile
    wwwroot/                   Dashboard (index.html, app.js, app.css)
  CouchKeys.Designer/                              WPF visual editor
    MainWindow.xaml.cs         Window, file commands, WebView2 host
    ProfileStore.cs            Load and save profile folders
    Web/                       Editor UI (designer.html, designer.js, designer.css, profile.js)
```

## Requirements

- Windows 10 or 11, x64.
- .NET 10 SDK to build. The projects target `net10.0-windows`.
- Microsoft Edge WebView2 Runtime for the Designer. It is preinstalled on most current Windows systems. The installer checks for it after installing and shows a download link if it is missing. It is not bundled.
- A Wi-Fi network shared by the gaming PC and the iPad.
- Safari on iPad (any recent iPadOS).

Games that run elevated (as administrator), or that block synthetic input, will ignore keystrokes from a non-elevated Host. Run the Host elevated if your game needs it, at your own risk.

## Build and run

```powershell
git clone https://github.com/doerrhb/CouchKeys.git
cd CouchKeys
dotnet build CouchKeys.sln
```

Run the Host on the gaming PC:

```powershell
dotnet run --project src/CouchKeys.Host
```

or launch `src\CouchKeys.Host\bin\Debug\net10.0-windows\CouchKeys.Host.exe`. The Host appears in the system tray. Its menu shows the dashboard URL, for example `http://192.168.1.20:5055`.

Run the Designer on the design PC:

```powershell
dotnet run --project src/CouchKeys.Designer
```

To build the installer, publish both apps and then compile the Inno Setup script (Inno Setup 6 required):

```powershell
dotnet publish src/CouchKeys.Host -c Release -r win-x64 --self-contained -o publish/host
dotnet publish src/CouchKeys.Designer -c Release -r win-x64 --self-contained -o publish/designer
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\CouchKeys.Host.iss
```

Each app publishes as a single self-contained EXE (the .NET runtime is bundled inside it). The Host folder also holds `wwwroot` and `Games`, and the Designer folder holds `Web`. The output is `publish\installer\CouchKeys-1.0.0-Setup.exe`. The installer requires administrator rights (UAC prompt) and installs to `C:\Program Files\CouchKeys`. The Host's paired-iPad list stays writable by normal users through the `Settings` folder permissions. The Designer keeps its WebView2 data in `%LOCALAPPDATA%\CouchKeys\WebView2`.

## Pairing an iPad

Pair each iPad once:

1. On the gaming PC, choose **Pair an iPad...** in the CouchKeys tray menu. A six-character code is shown and expires after 5 minutes.
2. On the iPad, open the dashboard URL and enter the code.
3. The iPad stays paired after that. Its token is kept in the browser's local storage and in a device cookie. The PC stores only a SHA-256 hash of the token.

Rules:

- A code works once. Choose **New code** for a fresh one.
- After 5 wrong codes, pairing is locked until a new code is made.
- One PC can pair many iPads. Each appears under **Paired iPads** in the tray menu, where you can remove it. A removed iPad is disconnected and must pair again.
- Pairing and dashboard requests are refused unless they come from a private LAN address (or this PC) and name this PC in the `Host` header.

## Quick start

1. In the Designer, create a new profile, set its name and orientation, and add a page.
2. Draw buttons, set their labels and key actions in the Inspector, and save.
3. Copy the profile folder into `Games\` next to the Host executable (see [Profile layout](#profile-layout)).
4. Start the Host on the gaming PC. Note the dashboard URL in its tray menu.
5. Open that URL in Safari on the iPad, then [pair the iPad](#pairing-an-ipad) once with the code from the tray menu.
6. Tap the game tile, and then tap controls while the game has focus on the gaming PC.

The Host does not bring the game to the foreground. Click the game window once on the gaming PC before you start.

## Using the Designer

| Area | What it does |
|---|---|
| Toolbar | New, Open, Save, Undo, Redo, select and button tools, zoom, Play (preview), Add Page, align and distribute buttons. |
| Page list | Switch between pages and add pages. |
| Canvas | Draw a control by dragging on empty space with the button tool. Drag on empty space with the select tool to rubber-band select. Shift adds to the selection. Drag a selection to move it as a group. |
| Outline | Lists the controls on the current page. |
| Inspector | Edits the selected control: label, type, bounds, appearance and action. |
| Issues panel | Shows validation errors and warnings. |

Coordinates are stored as fractions of the screen (0 to 1), so a profile scales to any iPad size. The Designer preview uses the same rules as the dashboard, but it is separate code. See [Known limitations](#known-limitations).

## Game profile format

A profile is a folder containing `game.json`. Each profile is validated by the Host and by the JSON Schema at [`schemas/game-profile-1.0.schema.json`](schemas/game-profile-1.0.schema.json).

### Profile layout

```
Games/
  MyGame/
    game.json
```

The folder name does not matter. The `id` field inside `game.json` identifies the game and must be unique across the library.

### Minimal example

```json
{
  "schemaVersion": "1.0",
  "id": "my-game",
  "name": "My Game",
  "version": "1.0.0",
  "description": "Example profile",
  "display": { "orientation": "landscape" },
  "defaultPageId": "main",
  "pages": [
    {
      "id": "main",
      "name": "Main",
      "controls": [
        {
          "id": "fire",
          "type": "button",
          "label": "Fire",
          "bounds": { "x": 0.10, "y": 0.20, "width": 0.15, "height": 0.20 },
          "action": {
            "type": "key",
            "key": { "mode": "physicalKey", "code": "Space" },
            "behavior": "hold"
          }
        }
      ]
    }
  ]
}
```

Check the exact required fields against the schema before you rely on a hand-written file. The Designer's validator is the most complete check.

## Control types and actions

Control types: `button`, `label`, `pageLink`, `slider`.

| Action type | Purpose |
|---|---|
| `key` | One key with behavior `tap`, `hold`, `repeat` or `toggle`. |
| `chord` | Modifier keys plus one key, with behavior `tap` or `hold`. |
| `macro` | Up to 128 steps of `down`, `up` or `delay` (delays up to 10 seconds). |
| `slider` | Relative input. Each move sends a bounded number of short pulses. |

Keys use physical key codes (`KeyboardEvent.code` style: `KeyA`, `Digit1`, `ArrowUp`, `Space`, `F5`, and so on). Modifier keys for chords are `ControlLeft`, `ControlRight`, `ShiftLeft`, `ShiftRight`, `AltLeft`, `AltRight`, `MetaLeft`, `MetaRight`.

Timing defaults: a tap is a 40 ms key press. A slider pulse is 30 ms, with at most 20 pulses per move. The Host rejects incoming WebSocket messages over 4 KB.

## The iPad dashboard

- **Library:** shows the "Full Keyboard" tile and every valid profile in `Games\`.
- **Pages:** `pageLink` controls switch pages. Page changes release all held keys.
- **Touch:** each finger is tracked by a pointer ID, so several buttons can be held at once.
- **Modifiers:** modifier keys in the built-in keyboard can latch, so you can tap Shift and then a key.
- **Heartbeat:** the dashboard sends a heartbeat every 2 seconds. If the Host hears nothing for 10 seconds, it releases all keys.
- **Layout:** the dashboard scales controls from the profile's fractional coordinates. It does not reload profiles automatically when you change them. Refresh the page after you copy a new profile to `Games\`.

The iPad page is served at the Host's root URL, for example `http://192.168.1.20:5055/`.

## Host protocol

The dashboard talks to the Host over `GET /ws`. Other HTTP routes:

- `GET /api/session`: whether this browser is paired.
- `POST /api/pair`: exchange a pairing code for a device token.
- `GET /api/games`: list of valid profiles. Requires pairing.
- `GET /api/games/{id}`: one profile as JSON. Requires pairing.

The WebSocket closes with code 4401 if the iPad is not paired or has been removed. The dashboard then asks for a new pairing.

WebSocket messages (JSON):

| Direction | Type | Purpose |
|---|---|---|
| Client → Host | `hello` | Open a session. Sends `version` (currently `2`). |
| Host → Client | `helloAck` | Confirms the protocol version. |
| Client → Host | `selectProfile` | Choose a game profile for this session. |
| Client → Host | `controlDown` | A control was pressed. |
| Client → Host | `controlMove` | A slider moved. |
| Client → Host | `controlUp` | A control was released. |
| Client → Host | `releaseAll` | Release every held key now. |
| Client → Host | `heartbeat` | Keeps the watchdog alive. |

Messages are limited to 4096 bytes.

## Input safety

- Keys are sent as hardware scan codes through `SendInput`.
- Each key has a reference count, so a key held by two controls stays down until both are released.
- Keys are released on: control release, client disconnect, page change, heartbeat timeout (10 s), and Host exit.
- The installer stops a running Host before it updates files. If the Host is force-stopped, a key may stay held until you press and release it on the keyboard.
- The Host never brings a window to the foreground.

The Host does not check which window has focus. Keystrokes go to whichever window Windows sends them to, so click the game before you start.

## Known limitations

These are real gaps in the current code, not future promises.

1. **Plain-text LAN traffic.** Pairing tokens and keystrokes travel over plain HTTP and WebSocket with no TLS. Anyone who can capture traffic on your Wi-Fi can read them. Use a network you trust.
2. **Binds to all interfaces.** The Host listens on `0.0.0.0:5055` and filters by source address. It accepts only private LAN and loopback addresses, not the public internet, but it does not bind to one LAN address.
3. **No focus guard.** Input is sent without checking the foreground window.
4. **No sequence numbers.** Out-of-order or duplicated messages are not detected.
5. **No automated tests.** The solution contains only the Host and Designer projects.
6. **Shared rendering is not shared code.** The Designer preview (`Web/designer.js`) and the dashboard (`wwwroot/app.js`) are separate implementations of the same rules.
7. **No live reload.** The Host rescans `Games\` on each request, but the dashboard does not prompt you to reload when a profile changes.
8. **Per-user shortcuts and startup.** The installer runs as administrator. Desktop shortcuts and the optional startup entry are created for the account that ran setup, not for every user on the PC. Start Menu shortcuts are for all users.
9. **Designer gaps.** Asset import, page reordering, and backup-before-save are not implemented.
10. **Milestone items open.** Focus guard, sequencing, tests, and the M5–M6 items are not started. See `docs/MILESTONES.md`.

## Documentation

- [`docs/CouchKeys_Product_Design_Specification_v1.0.md`](docs/CouchKeys_Product_Design_Specification_v1.0.md): product specification, requirements, schema rules, and the input engine design.
- [`docs/MILESTONES.md`](docs/MILESTONES.md): milestone plan and open decisions.
- [`schemas/game-profile-1.0.schema.json`](schemas/game-profile-1.0.schema.json): JSON Schema for `game.json`.

## License

CouchKeys is released under the MIT License. See [LICENSE](LICENSE).
