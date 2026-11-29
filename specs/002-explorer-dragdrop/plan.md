# Implementation Plan: Full Workbench Drag-and-Drop and Windows Explorer Context Menu

**Branch**: `master` | **Date**: 2026-11-28 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/002-explorer-dragdrop/spec.md`

## Summary

Expand `AliHaFFMPEG` drag-and-drop so every visible non-destination control across the workbench accepts dropped media files and folders (recursively queuing supported formats while skipping directory reparse points), while `txtDestFolder` exclusively accepts single-folder drops to set the output directory. Add opt-in per-user Windows Explorer context menu registration (`"Convert with AliHa FFMPEG"` for folders and all 48 `ContainerCatalog.InputExtensions` under `HKCU\Software\Classes`) via `AboutForm`, paired with profile-scoped single-instance Named Pipe forwarding so multi-item Explorer selections and secondary launches enqueue into the existing running workbench window.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0` Core library, `net10.0-windows` WinForms UI; `Nullable=disable`, `ImplicitUsings=enable`)

**Primary Dependencies**: .NET 10 BCL only (`Microsoft.Win32.Registry`, `System.IO.Pipes`, `System.Security.Cryptography`, `System.Text.Json`, `System.Windows.Forms`). Zero third-party runtime NuGet dependencies.

**Storage**: Windows Registry `HKCU\Software\Classes` (explicit opt-in via `AboutForm`) + existing atomic JSON persistence under `MainForm.PresetsDir` (`presets.json`, `settings.json`, rolling `logs\`).

**Testing**: `xunit` 2.9.2 (`AliHaFFMPEG.Core.Tests` headless suite) + `FlaUI.UIA3` 5.0.0 (`AliHaFFMPEG.UiTests` live WinForms UI automation with isolated `ALIHA_DATA_DIR` and `ALIHA_EXPLORER_REG_SUBKEY`).

**Target Platform**: Windows 10 / Windows 11 (`win-x64`, `HighDpiMode.SystemAware`, single-file self-contained publish).

**Project Type**: Two-layer Windows desktop application (`AliHaFFMPEG` WinForms UI + `AliHaFFMPEG.Core` UI-free library).

**Performance Goals**: Immediate drag-over feedback (`DragEnter`) across all controls; recursive folder scan skips reparse points safely; secondary Explorer launch connects and forwards paths over `NamedPipeClientStream` within `< 5s` even during concurrent 10-item Explorer multi-select startup.

**Constraints**: Zero UAC elevation; zero automatic registry edits on startup; zero mutations to real `HKCU\Software\Classes` or active desktop sessions during automated tests; zero queue mutation while `converting == true`; invariant culture and explicit `StringComparison`; WCAG AA contrast and sequential `TabIndex` on `AboutForm`.

**Scale/Scope**: 48 supported media extensions (`ContainerCatalog.InputExtensions`) + `Directory` verb (`49` verb keys under `HKCU\Software\Classes`), up to `4096` paths / `1 MiB` per IPC launch batch, ~`80` controls on `MainForm` + `1` toggle button row on `AboutForm`.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

### Pre-Design & Post-Design Gate Evaluation

| Principle | Compliance Check | Status |
|---|---|---|
| I. Preserve Existing Architecture & Stack | Registry (`ExplorerContextMenu`), IPC (`SingleInstanceChannel`), and media traversal (`ContainerCatalog`) live in `AliHaFFMPEG.Core` (`net10.0`) with zero `System.Windows.Forms` references; WinForms forms/Program handle presentation and dispatch only. | PASS |
| II. Reuse Existing Owners & Patterns | Extends `ContainerCatalog`, `MainForm`, `AboutForm`, and `Program` rather than duplicating extension catalogs or drag-intake helpers; adds only two small cohesive Core components (`ExplorerContextMenu`, `SingleInstanceChannel`) not covered by existing owners. | PASS |
| III. Zero Unjustified Dependencies | Uses in-box .NET 10 `Microsoft.Win32.Registry` and `System.IO.Pipes` only; zero NuGet additions; zero GPL binary bundling. | PASS |
| IV. Backward Compatibility of Public APIs & Persistence | Preserves all existing `AliHaFFMPEG.Core` signatures, `presets.json`/`settings.json`, `ALIHA_DATA_DIR`, and UIA `AutomationId`s (`btnExplorerMenu` is additive; `ClickThrough_LayoutContainment` updated to include it). | PASS |
| V. Security, Process Trust & Permission Conventions | `NamedPipeServerStream` uses `PipeOptions.CurrentUserOnly`, 1 MiB / 4096-path caps, and control-char filtering; `ExplorerContextMenu` validates rooted `.exe` path (rejecting `dotnet.exe`), avoids UAC/HKLM, restricts test override strictly to `Software\AliHaFFMPEG_UiTests_*`, and `Uninstall` deletes only `AliHaFFMPEG` keys; folder scan skips reparse points. | PASS |
| VI. Avoid Unrelated Refactoring & File Churn | `ConfigureDragDrop` wires controls cleanly at runtime without massive `.Designer.cs` edits; edits touch only files needed for `002-explorer-dragdrop`. | PASS |
| VII. Minimal, Maintainable, Culture-Safe Changes | Explicit `StringComparison`, `CultureInfo.InvariantCulture`, `OperatingSystem.IsWindows()` guards, `WorkbenchTheme` + `HighContrast` support, `AccessibleName` + sequential `TabIndex` on `btnExplorerMenu`, zero em/en dashes. | PASS |
| VIII. Regression Tests for Modified Behavior | Adds headless Core tests for `ContainerCatalog` folder scan/drop helper, `ExplorerContextMenu` CRUD/status, and `SingleInstanceChannel` IPC + live `FlaUI.UIA3` tests for CLI args, multi-instance forwarding, drag-drop targets, and `AboutForm` context menu toggle. | PASS |
| IX. Validate Compatibility with Existing Consumers | Full solution Release analyzer build + `Core.Tests` + `UiTests` verified after implementation. | PASS |
| X. Ground Planning in Verified Repository Evidence | Grounded in direct inspection of `MainForm.cs`, `AboutForm.cs`, `Program.cs`, `ContainerCatalog.cs`, `WinFormsClickThroughTests.cs`, `docs/architecture.md`, and `docs/codebase-map.md`. | PASS |

## Project Structure

### Documentation (this feature)

```text
specs/002-explorer-dragdrop/
├── plan.md                                  # Implementation plan
├── research.md                              # Phase 0 decisions & alternatives
├── data-model.md                            # Intake, registry status & IPC entities
├── quickstart.md                            # Build, test, and manual validation guide
├── contracts/
│   └── explorer-dragdrop-contract.md        # Core API, IPC, Registry, and UI contracts
└── tasks.md                                 # Created by /speckit-tasks
```

### Source Code (repository root)

```text
AliHaFFMPEG.Core/
├── ContainerCatalog.cs                      # EnumerateMediaFilesSafe + TryResolveSingleFolderDrop
├── ExplorerContextMenu.cs                   # HKCU\Software\Classes install/status/uninstall
└── SingleInstanceChannel.cs                 # Profile-scoped Mutex + NamedPipe forwarding

AliHaFFMPEG/
├── Program.cs                               # CLI args, single-instance Mutex/Pipe orchestration
├── MainForm.cs                              # Recursive drag-drop wiring, txtDestFolder drop, external path intake
├── AboutForm.cs                             # btnExplorerMenu opt-in toggle & status reporting
└── AboutForm.Designer.cs                    # btnExplorerMenu control & TabIndex

AliHaFFMPEG.Core.Tests/
└── ExplorerAndDragDropTests.cs              # Headless tests for traversal, registry CRUD, and pipe IPC

AliHaFFMPEG.UiTests/
└── WinFormsClickThroughTests.cs             # Live UI tests for CLI launch, IPC forwarding, drop targets & AboutForm toggle
```

**Structure Decision**: Retain the existing 4-project solution (`AliHaFFMPEG`, `AliHaFFMPEG.Core`, `AliHaFFMPEG.Core.Tests`, `AliHaFFMPEG.UiTests`) with pure registry/IPC/intake logic in `AliHaFFMPEG.Core` and thin WinForms orchestration in `AliHaFFMPEG`.

## Complexity Tracking

No constitution violations.
