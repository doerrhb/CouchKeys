# CouchKeys milestones

Source of truth: `CouchKeys_Product_Design_Specification_v1.0.md`. Milestones follow the spec's Phases 0–6 (§18). Each hardware-dependent milestone ends with a manual test checklist (§20 item 10). MUST requirements are release-blocking.

## Architecture summary

- **Designer** (`CouchKeys.Designer.exe`, PC1): WPF + WebView2 authoring tool. Writes portable JSON profile folders.
- **Host** (`CouchKeys.Host.exe`, PC2): WinForms tray app. Embedded ASP.NET Core/Kestrel serves the dashboard and a WebSocket. Loads profiles from `Games\` next to the exe. Translates validated control IDs into `SendInput` key events.
- **iPad**: Safari dashboard. Sends control IDs and interaction state only, never raw key codes.
- **Shared renderer**: one HTML/CSS/JS renderer used by the Designer preview and the iPad dashboard.
- **Safety**: foreground-process guard, no `SetForegroundWindow`, reference-counted key state, heartbeat watchdog, release-all on disconnect, focus loss, page switch, and exit.

## Proposed project tree

```
CouchKeys.sln
src/
  CouchKeys.Core/        profile model, JSON schema validation, geometry/layout math   (net10.0)
  CouchKeys.Protocol/    versioned message DTOs, size/sequence/type validation          (net10.0)
  CouchKeys.Input/       key-state ledger, focus guard, SendInput interop              (net10.0-windows)
  CouchKeys.Host/        WinForms tray, Kestrel host, pairing, sessions, watchdog      (net10.0-windows)
  CouchKeys.Designer/    WPF + WebView2 shell, authoring commands, undo/redo           (net10.0-windows)
  renderer/              shared dashboard renderer (plain ES modules + CSS, no build)
tests/
  CouchKeys.Core.Tests/
  CouchKeys.Protocol.Tests/
  CouchKeys.Input.Tests/      key state and release-all against a fake sender
samples/profiles/ExampleABC/  generic sample profile (Appendix A)
docs/
  MILESTONES.md
  adr/                   architecture decision records (one per §19.2 decision)
  profile-schema.md      documented schema and migration policy
```

## Requirement-to-project mapping (summary)

| Spec area | Project |
|---|---|
| §9 profile schema, §12.4 asset rules | Core |
| §11 protocol, §11.6 network security | Protocol, Host |
| §10 input engine, §11.5 watchdog | Input, Host |
| §6 Host, §8 dashboard | Host, renderer |
| §7 Designer | Designer, renderer (preview) |
| §13 installer | Phase 5 installer project (TBD) |

## Dependencies and deployment implications

| Dependency | License | Deployment implication |
|---|---|---|
| .NET 10 SDK/runtime | MIT | Host single-file publish; runtime included in self-contained builds |
| ASP.NET Core, WinForms, WPF | MIT (in framework) | No extra install |
| Microsoft.Web.WebView2 (SDK) | Microsoft license | Designer needs the Evergreen WebView2 runtime; Phase 4 decides bundling vs. prompt |
| xUnit | Apache 2.0 | Test projects only |

No third-party UI or charting libraries in V1.

## Technical risks

1. **WebView2 runtime** may be absent on PC1. Decide bundling or bootstrap before Phase 4 (§19.2).
2. **iPad HTTP/TLS**: V1 plain HTTP on private LAN with pairing tokens and a user warning (§11.6). TLS needs a trusted approach that avoids self-signed warnings. Decide before broad release.
3. **UIPI**: non-elevated Host cannot inject into elevated games. Detect and explain; never bypass.
4. **Focus detection**: `GetForegroundWindow` plus process/integrity checks. Verify against borderless and exclusive full-screen games.
5. **Stuck keys**: every interruption path needs a test. This is the top safety risk.
6. **Designer/iPad drift**: mitigated by the shared renderer and layout regression tests.

## Open decisions (§19.2) and when they are needed

| Decision | Needed by | Recommendation |
|---|---|---|
| .NET 10 SDK on dev machine | **M0 (now)** | Install .NET 10 SDK; currently only 9.0.321 SDK is present (runtime 10.0.16 is installed) |
| iPad transport | M1 | HTTP on private LAN + pairing tokens + warning, per §11.6 |
| Multi-iPad control lease | M2 | Single active lease; a second device must take over explicitly |
| Live profile reload | M3 | Catalog updates immediately; the active dashboard shows a reload prompt |
| Package convention | M3 | Plain folder; optional `.zip` import later |
| Slider in V1 | M6 | Defer until relative key-pulse behavior is tested |
| Installer technology | M5 | Decide then; code-signing provider is a user decision |
| Auto-select profile on game launch | Post-V1 | Not in V1 |

## Milestones

### M0 — Solution scaffold and build pipeline (Phase 0)

- Solution, projects, and test projects per the tree above.
- Blank Host tray app and blank Designer shell, both launch independently.
- Single-file Host publish; separate Designer publish.
- Build script that runs build and tests from a clean checkout.
- Decide WebView2 deployment; record ADRs.

**Exit:** both executables build, launch, and run independently; no project references between Host and Designer executables.
**Tests:** `dotnet build` and `dotnet test` pass; publish output launches on a clean folder.

### M1 — Host tray and iPad pairing (Phase 1)

- Tray icon with disconnected/connected states.
- Kestrel bound to private LAN interfaces only; configurable port.
- Pairing code and per-device token; `hello`/`pair`/`helloAck`/`pairResult` messages.
- Demo profile listed on the iPad page.
- No console window; no secrets in logs.

**Exit:** PC2 Host runs in tray and iPad Safari connects and pairs over local Wi-Fi.
**Automated tests:** protocol message size/type/version validation; pairing token handling.
**Manual checklist:** H-001, H-002, H-003, H-015 (unpair stops events), I-001, I-002. Also: Host refuses non-private interface binding; cross-origin WebSocket is rejected.

### M2 — Keyboard input and safety slice (Phase 2)

- Typed action model; `SendInput` through a narrow interop layer.
- Simple A/B/C test profile.
- Tap, hold, key-up; pointer IDs for multi-touch.
- Focus guard; no `SetForegroundWindow`.
- Heartbeat watchdog; release-all on disconnect, focus loss, page switch, and exit.
- Duplicate and out-of-order event handling.

**Exit:** iPad sends test keys to a foreground test app; no disconnect or focus loss leaves a key stuck.
**Automated tests:** key-state ledger (reference counts, idempotent release, release-all) against a fake sender; sequence handling.
**Manual checklist:** H-006, H-007, H-008, H-010, H-011, H-012, H-013, H-014, I-005, I-006, I-007, I-008.

### M3 — Portable profile loader and multi-page dashboard (Phase 3)

- JSON validation; catalog reload with debounce; partial copies ignored until valid.
- Game selection, named pages and tabs, responsive scaling, safe-area layout.
- Invalid profiles rejected with diagnostic text; Host does not crash.

**Exit:** an external JSON profile controls the iPad interface end to end, loaded without restart.
**Automated tests:** schema validation (valid, invalid, oversize, bad asset paths); geometry/normalization math.
**Manual checklist:** H-004, H-005, I-003, I-004, I-009, I-010.

### M4 — Designer minimum viable authoring tool (Phase 4)

- New/Open/Save/Save As; page create/rename/reorder/delete.
- Rubber-band creation, select, move, resize; properties inspector.
- Undo/redo; shared-renderer Preview Mode; export/import portable folder.
- Warn on unsaved changes; backup before destructive save.

**Exit:** the A/B/C profile is built entirely in Designer and runs on PC2 and the iPad.
**Automated tests:** D-001 through D-004, D-008, D-010 through D-013 (command/model level).
**Manual checklist:** D-009 and D-005 to D-007 layout checks on the real renderer.

**Status (current build):** `CouchKeys.Designer` launches and loads `Web/designer.html` in WebView2. Implemented: New, Open, Save, Save As (`game.json`, atomic write), dirty-state prompt on New/Open/close, layout editing, undo/redo, and the inspector. Verified: build, WebView2 page load, and the layout preview at 1280×800. Not yet verified: interactive Open/Save dialogs and the dirty prompt. Deferred: asset import, Fit-to-Width, alignment guides, page drag-reorder, slider editing, backup-before-save.

### M5 — Layout tools, installer, and supportability (Phase 5)

- Align, distribute, equal size, Fit to Width; grid snapping and smart guides.
- Macro editor with safeguards.
- Installers for Host and Designer; optional startup; scoped firewall rule; uninstall preserving profiles by default.
- About screen, logs with rotation, diagnostics export.

**Exit:** install and uninstall are repeatable; authoring and runtime are stable.
**Automated tests:** D-005 to D-007 unit tests; log rotation.
**Manual checklist:** §17.4 installer tests.

### M6 — Game profiles and release gate (Phase 6)

- Example Advanced profile (Appendix A); X-Wing and TIE Fighter profiles, verified against the user's DOS version and keyboard configuration.
- Documentation and troubleshooting guides; iPad device testing.

**Exit:** the §17.5 end-to-end release gate passes on real devices.
**Manual checklist:** §17.5, steps 1–10.

## Open questions for you

1. **SDK:** may I install the .NET 10 SDK on this machine? If not, I can scaffold with `net9.0`/`net9.0-windows` now and switch to `net10.0` later. The spec mandates .NET 10, so I'd prefer to install it.
2. **Confirm milestones** M0–M6 and the recommendations above (HTTP plus pairing for V1, single control lease, immediate reload with prompt, plain-JS renderer with no build step).
3. **Game versions:** which DOS/PC versions of TIE Fighter and X-Wing do you own? M6 needs them to verify the key mappings.
