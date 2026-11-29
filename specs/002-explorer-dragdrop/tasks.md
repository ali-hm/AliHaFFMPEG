# Tasks: Full Workbench Drag-and-Drop and Windows Explorer Context Menu

**Input**: Design documents from `specs/002-explorer-dragdrop/`
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/explorer-dragdrop-contract.md`, `quickstart.md`

**Organization**: Tasks are grouped by user story to enable independent implementation and testing. Regression tests in `AliHaFFMPEG.Core.Tests` and `AliHaFFMPEG.UiTests` are included per Constitution Principle VIII and `AGENTS.md`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: User story label (`[US1]`, `[US2]`, `[US3]`)
- Exact file paths included in every task description

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Confirm clean baseline build and existing test health before modifying source files.

- [X] T001 Verify baseline Release build (`AliHaFFMPEG.sln -c Release`), `AliHaFFMPEG.Core.Tests`, and `AliHaFFMPEG.UiTests` pass cleanly before edits

---

## Phase 2: Foundational (Core Media Traversal & Drop Validation)

**Purpose**: Centralize recursive media discovery, reparse-point cycle protection, deduplication, and single-folder drop validation in `AliHaFFMPEG.Core` so drag-and-drop, CLI launch, and IPC forwarding share identical intake rules.

- [X] T002 Add `MediaIntakeBatch`, `ContainerCatalog.EnumerateMediaFilesSafe`, `ContainerCatalog.ExpandMediaPaths` (recursive folder scan skipping `FileAttributes.ReparsePoint`, `IsInputMediaFile`, `Path.GetFullPath`, `StringComparer.OrdinalIgnoreCase` deduplication against pending paths), and `ContainerCatalog.TryResolveSingleFolderDrop` (exact single `Directory.Exists` validation) in `AliHaFFMPEG.Core/ContainerCatalog.cs`
- [X] T003 [P] Add unit tests for `ContainerCatalog.ExpandMediaPaths` (recursive scan, reparse-point skip, duplicate pending skip, mixed supported/unsupported/missing inputs) and `ContainerCatalog.TryResolveSingleFolderDrop` (single folder accepted; file, missing path, and multi-item rejected) in `AliHaFFMPEG.Core.Tests/ExplorerAndDragDropTests.cs`

**Checkpoint**: Foundational Core media intake helpers and headless tests ready.

---

## Phase 3: User Story 1 - Drop Files and Folders Anywhere on the Workbench (Priority: P1) 🎯 MVP

**Goal**: Allow dropping files and folders onto any visible non-destination region of `MainForm` to queue supported media files recursively, while dropping a single folder onto `txtDestFolder` assigns the output directory, and refusing drops when `converting == true`.

**Independent Test**: Verify `AllowDrop` across workbench regions (`pnlSidebar`, `tlpMain`, `pnlTopBar`, `pnlIoBar`, `txtFilePath`, `lstQueue`, `tabs`, `txtLog`, `pnlStatusBar`), recursive queuing + `txtFilePath` update on drop, single-folder output assignment on `txtDestFolder` (rejecting file/multi-item drops), and blocked behavior while converting.

### Implementation & Tests for User Story 1

- [X] T004 [US1] Implement recursive `ConfigureDragDrop()` wiring in `AliHaFFMPEG/MainForm.cs` attaching `AllowDrop = true` and `MainForm_DragEnter` / `MainForm_DragDrop` across `MainForm` and all non-destination child controls (skipping controls already wired in `MainForm.Designer.cs` to avoid duplicate events, refusing when `converting == true`, and updating `txtFilePath.Text` when dropped directly on `txtFilePath`)
- [X] T005 [US1] Wire `txtDestFolder` exclusively to `DestFolder_DragEnter` / `DestFolder_DragDrop` in `AliHaFFMPEG/MainForm.cs` using `ContainerCatalog.TryResolveSingleFolderDrop` (setting `txtDestFolder.Text`, calling `BuildParams()`, updating `lblProgress.Text` to `"Output folder set to <folder>."`, and refusing non-folder or multi-item drops with `DragDropEffects.None`)
- [X] T006 [US1] Refactor `MainForm.AddFilesToQueue` in `AliHaFFMPEG/MainForm.cs` to delegate traversal and deduplication to `ContainerCatalog.ExpandMediaPaths` while preserving queue status summaries (`Added N file(s) to the queue` / `No new supported media files found.`) and removing redundant private traversal code
- [X] T007 [US1] Add live `FlaUI.UIA3` UI verification in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs` validating whole-workbench drop-target readiness, `txtFilePath` and `txtDestFolder` drop behavior, and conversion-state refusal

**Checkpoint**: User Story 1 complete and independently testable across all workbench surfaces.

---

## Phase 4: User Story 2 - Windows Explorer Context Menu for Folders and Supported Files (Priority: P1)

**Goal**: Provide opt-in per-user Explorer context menu registration (`"Convert with AliHa FFMPEG"`) in `AboutForm` for folders and all 48 `ContainerCatalog.InputExtensions`, launch queuing from CLI arguments, and profile-scoped Named Pipe forwarding to an already-open window.

**Independent Test**: Verify isolated `HKCU` test subkey registration from `ExplorerContextMenu` and `AboutForm` `btnExplorerMenu`, CLI startup queuing for files/folders, and multi-instance forwarding over `SingleInstanceChannel` within the same `ALIHA_DATA_DIR` profile.

### Implementation & Tests for User Story 2

- [X] T008 [P] [US2] Create `AliHaFFMPEG.Core/SingleInstanceChannel.cs` implementing `ComputeProfileKey` (16-char uppercase SHA-256 of normalized `dataDir`), `GetMutexName`, `GetPipeName`, `SanitizeLaunchPaths` (quote trimming, control-char rejection, `4096` path cap), `TryForwardPaths` (5s retry loop, `PipeOptions.CurrentUserOnly`, UTF-8 JSON line + `"OK\n"` ACK), and `StartServer` (`NamedPipeServerStream` with `PipeOptions.CurrentUserOnly` and `1 MiB` payload cap)
- [X] T009 [P] [US2] Create `AliHaFFMPEG.Core/ExplorerContextMenu.cs` implementing `MenuLabel` (`"Convert with AliHa FFMPEG"`), `VerbKeyName` (`"AliHaFFMPEG"`), `DefaultClassesSubKey` (`Software\Classes`), `ResolveClassesSubKey` (restricted to `Software\AliHaFFMPEG_UiTests_` prefix for test isolation), `ResolveExecutablePath` (rooted `.exe`, rejects `dotnet.exe`), `GetStatus`, `Install` (`Directory\shell\AliHaFFMPEG` + all `48` `SystemFileAssociations\<ext>\shell\AliHaFFMPEG` with `Icon`, `MultiSelectModel = "Player"`, and `command`), and `Uninstall`, guarded by `OperatingSystem.IsWindows()`
- [X] T010 [P] [US2] Add headless unit tests in `AliHaFFMPEG.Core.Tests/ExplorerAndDragDropTests.cs` covering `SingleInstanceChannel` (`ComputeProfileKey`, `SanitizeLaunchPaths` control-char/4096-cap handling, concurrent `StartServer`/`TryForwardPaths` forwarding) and `ExplorerContextMenu` (`ResolveClassesSubKey` safety guard, `ResolveExecutablePath` validation, and isolated `HKCU` test-key `Install`/`GetStatus`/`Uninstall`)
- [X] T011 [US2] Update `AliHaFFMPEG/Program.cs` (`Main(string[] args)`) to acquire profile-scoped `Mutex` for `MainForm.PresetsDir`, forward sanitized CLI paths (or empty activation ping) to an active primary instance via `SingleInstanceChannel.TryForwardPaths` with safe shutdown-race fallback, and start `SingleInstanceChannel.StartServer` before `Application.Run` buffering early arrivals until `MainForm` loads
- [X] T012 [US2] Add startup CLI path intake and `EnqueueExternalPaths(IReadOnlyList<string> paths, bool bringToFront)` in `AliHaFFMPEG/MainForm.cs` to queue supported media files and folders on load and IPC arrival, restore/focus the workbench window (`WindowState` normal + `Activate()`), and refuse queue changes with clear status feedback while `converting == true`
- [X] T013 [US2] Add `btnExplorerMenu` (`Name = "btnExplorerMenu"`, `AccessibleName = "Windows Explorer context menu"`, sequential `TabIndex`, themed via `WorkbenchTheme`, positioned in `StackAboutContent()`) to `AliHaFFMPEG/AboutForm.Designer.cs` and `AliHaFFMPEG/AboutForm.cs` to toggle registration on demand with status updates in `lblStatus`
- [X] T014 [US2] Add `FlaUI.UIA3` UI tests in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs` verifying CLI file/folder startup queuing, secondary-instance forwarding into the active window for the same `ALIHA_DATA_DIR`, and `AboutForm` `btnExplorerMenu` layout containment/vertical order + live isolated `ALIHA_EXPLORER_REG_SUBKEY` toggle

**Checkpoint**: User Stories 1 and 2 complete and independently verified.

---

## Phase 5: User Story 3 - Safe Uninstallation & Portable Path Refresh (Priority: P2)

**Goal**: Accurately detect moved executable registrations (`InstalledDifferentPath`) or incomplete registrations (`PartiallyInstalled`), update all entries in one click, and remove every `AliHaFFMPEG` shell entry across `Directory` and `SystemFileAssociations\*` without leaving stale entries or deleting unrelated Windows/app keys.

**Independent Test**: Register an older executable path under an isolated HKCU key, verify `GetStatus` detects `InstalledDifferentPath`, click update in `AboutForm` / call `Install` to rewrite all entries, and run `Uninstall` to verify zero leftover `AliHaFFMPEG` subkeys across `Directory` and `SystemFileAssociations`.

### Implementation & Tests for User Story 3

- [X] T015 [US3] Implement `InstalledDifferentPath` / `PartiallyInstalled` status inspection, `ExtractExecutablePathFromCommand`, and wildcard `SystemFileAssociations\*\shell\AliHaFFMPEG` cleanup in `AliHaFFMPEG.Core/ExplorerContextMenu.cs` and `"Update Explorer menu"` status copy in `AliHaFFMPEG/AboutForm.cs`
- [X] T016 [US3] Add regression tests for moved-exe detection, partial-registration repair, stale extension cleanup on uninstall, and cross-profile IPC isolation in `AliHaFFMPEG.Core.Tests/ExplorerAndDragDropTests.cs` and `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`

**Checkpoint**: All user stories (US1, US2, US3) complete and verified.

---

## Phase 6: Polish & Cross-Cutting Verification

**Purpose**: Synchronize repository documentation, run full static analyzers and test suites, and perform final quality/security checks.

- [X] T017 [P] Update `README.md`, `DESIGN.md`, `docs/architecture.md`, `docs/codebase-map.md`, `docs/memory/project.md`, and `docs/CHANGELOG.md` (`## [2026-11]`) for full-window drag-and-drop, `txtDestFolder` drop, `AboutForm` Explorer context menu opt-in, and single-instance launch forwarding (zero em/en dashes)
- [X] T018 Run `dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`, `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build`, `dotnet test AliHaFFMPEG.UiTests -c Release --no-build`, perform an independent code review on registry/IPC/process changes, and verify zero stray `AliHaFFMPEG.exe` processes remain

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 (Setup)**: Starts immediately.
- **Phase 2 (Foundational)**: Depends on Phase 1; blocks Phase 3 (`US1`) and Phase 4 (`US2` startup intake).
- **Phase 3 (`US1`)** & **Phase 4 (`US2`)**: Both P1; `T008`/`T009`/`T010` can begin in parallel right after Phase 1 while `US1` proceeds on `MainForm`.
- **Phase 5 (`US3`)**: Depends on Phase 4 (`ExplorerContextMenu` & `AboutForm`).
- **Phase 6 (Polish)**: Depends on all implementation and test phases.

### Parallel Opportunities

- `T002` and `T003` (Core media helpers and unit tests) can be authored together; `T008`, `T009`, and `T010` (`SingleInstanceChannel`, `ExplorerContextMenu`, and Core tests) modify separate files and can run in parallel.
- `T017` documentation updates can run in parallel once behavior stabilizes prior to `T018` final build/test gate.

### MVP Scope

- Completing Phases 1 through 3 delivers **User Story 1 (Full Workbench Drag-and-Drop + Output Folder Drop)** as an immediately shippable increment before Phases 4-5 add Windows Explorer context menu registration and multi-instance IPC forwarding.
