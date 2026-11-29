---

description: "Executable task list for Windows 11 Top-Level Context Menu Without Full MSIX"
---

# Tasks: Windows 11 Top-Level Context Menu Without Full MSIX

**Input**: Design documents from `specs/003-win11-context-menu/` (`spec.md`, `plan.md`, `research.md`, `data-model.md`, `contracts/explorer-integration-contract.md`, `quickstart.md`)  
**Prerequisites**: `.specify/memory/constitution.md`, `AGENTS.md`, `DESIGN.md`

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: User story label (`US1`, `US2`, `US3`) for story-scoped tasks

---

## Phase 1: Setup (Shared Assets & Packaging Foundations)

**Purpose**: Prepare visual assets and baseline build hooks without altering existing app runtime behavior yet.

- [X] T001 Generate `150x150` RGBA PNG `AliHaFFMPEG/Assets/StoreLogo.png` from `AliHaFFMPEG/app.ico` and embed it as `AliHaFFMPEG.StoreLogo.png` plus `<Content Include="Assets\StoreLogo.png" CopyToOutputDirectory="PreserveNewest" />` in `AliHaFFMPEG/AliHaFFMPEG.csproj`

---

## Phase 2: Foundational (Core Manifest, MSIX Builder & Package Query Infrastructure)

**Purpose**: Pure `net10.0` core building blocks required before implementing User Stories 1, 2, and 3.

- [X] T002 Create `ISparsePackageBackend`, `SparsePackageStatus`, `SparsePackageDeploymentResult`, and `SparsePackageManager` in `AliHaFFMPEG.Core/SparsePackageManager.cs` implementing `ComputePublisherId` (Crockford Base32 SHA-256), `NormalizePackageVersion` (`Major.Minor.Build.0`), `BuildManifestXml` (synchronizing `Directory` + `ContainerCatalog.InputExtensions` and fixed `CLSID {B7D9E4A2-7F3E-4C4B-9C1F-8E2D4A6B1C90}`), `BuildMsixPackage` via inbox `AppxPackaging.dll` (`IAppxFactory` / `IAppxPackageWriter`), `IsDeveloperModeEnabled`, `GetInstalledStatus` via `kernelbase.dll` `GetPackagesByPackageFamily` + `GetPackagePathByFullName2(PathType=5)`, `SignalComServerShutdown`, `EnsurePackageSidecars`, `Register` (Dev Mode silent `-Register` vs elevated `-AllowUnsigned` `AliHaFFMPEG.msix` handling `ERROR_CANCELLED`), and `Unregister`
- [X] T003 Expose `MainForm.ResolvePresetsDir()` (or verify `MainForm.PresetsDir` property safety before `MainForm` instantiation) so `-Embedding` COM host resolves the exact same `ALIHA_DATA_DIR` / `%APPDATA%\AliHaFFMPEG` pipe key without creating any WinForms form in `AliHaFFMPEG/MainForm.cs`

**Checkpoint**: Foundation compiles cleanly (`AliHaFFMPEG.Core` stays `net10.0` with zero WinForms or external NuGet references).

---

## Phase 3: User Story 1 - Top-Level Windows 11 File Explorer Menu (Priority: P1) 🎯 MVP

**Goal**: Activate a `.NET 10` out-of-proc COM `IExplorerCommand` `ExeServer` on `-Embedding` that renders `"Convert with AliHa FFMPEG"` + `app.ico` directly in Windows 11's primary context menu, filters selections cleanly (`ECS_ENABLED` vs `ECS_HIDDEN`), and forwards selections to a single unpackaged `MainForm` workbench instance.

**Independent Test**: On Windows 11, register the sparse package, right-click a supported media file, multi-selection, mixed selection (`.mp4` + `.txt`), folder, and unsupported `.txt` in File Explorer, verify top-level visibility and single-instance queueing, and confirm headless `Core.Tests` passes for selection evaluation and COM contract behavior.

### Tests for User Story 1

- [X] T004 [P] [US1] Add unit tests in `AliHaFFMPEG.Core.Tests/ExplorerAndDragDropTests.cs` verifying `ExplorerSelectionEvaluator` (`ECS_ENABLED` for single supported file, directory, multi-select, mixed supported+unsupported selection; `ECS_HIDDEN` for unsupported-only, missing, or empty items), `ComputePublisherId` hashes, `BuildManifestXml` synchronization with all `48` `ContainerCatalog.InputExtensions` + `Directory`, and real `AppxPackaging.dll` `.msix` pack + `IAppxPackageReader` validation in a temp folder

### Implementation for User Story 1

- [X] T005 [P] [US1] Implement `ExplorerSelectionEvaluator`, `[GeneratedComInterface]` + `StrategyBasedComWrappers` interfaces (`IClassFactory`, `IExplorerCommand`, `IShellItemArray`, `IShellItem`), and `ExplorerCommandServer` (`CoRegisterClassObject`, STA `GetMessageW` / `MsgWaitForMultipleObjects` loop with 15-second idle timeout and named shutdown event) in `AliHaFFMPEG.Core/ExplorerCommandServer.cs`
- [X] T006 [US1] Implement unpackaged UI handoff (`SingleInstanceChannel.TryForwardPathsOnce` first, else desktop `IShellWindows` -> `SWC_DESKTOP` -> `IShellDispatch2.ShellExecute` with `ProcessStartInfo` fallback + `SingleInstanceChannel.TryForwardPaths`) and route `-Embedding` early in `AliHaFFMPEG/Program.cs` before single-instance mutex or WinForms initialization

**Checkpoint**: User Story 1 COM server compiles and handles `-Embedding` selection evaluation and unpackaged handoff independently.

---

## Phase 4: User Story 2 - Portable Self-Registration, Repair, and Clean Removal (Priority: P2)

**Goal**: Unify classic `HKCU` shell verbs and Windows 11 sparse-package registration under `ExplorerContextMenu` and an async `AboutForm` toggle with accurate detection of moved paths, upgraded versions, classic-only fallback notices, and zero test host pollution.

**Independent Test**: Run `AliHaFFMPEG.Core.Tests` with mocked `ISparsePackageBackend` covering all unified states and `AliHaFFMPEG.UiTests` verifying `AboutForm` `btnExplorerMenu` async install/repair/uninstall against isolated `ALIHA_EXPLORER_REG_SUBKEY` without altering host Explorer menus.

### Tests for User Story 2

- [X] T007 [P] [US2] Add unified lifecycle unit tests in `AliHaFFMPEG.Core.Tests/ExplorerAndDragDropTests.cs` using an in-memory `ISparsePackageBackend` stub covering Win11 Dev Mode silent install, Standard PC UAC cancel (`ERROR_CANCELLED`) classic-only fallback notice, moved `ExternalLocation` repair, version-drift detection after in-app update, clean removal of both layers, and automatic Win11 bypass when `classesSubKey` is test-isolated
- [X] T008 [P] [US2] Update and verify `ClickThrough_CliLaunch_MultiInstanceForwarding_AndAboutExplorerMenuToggle` (plus sidecar presence check) in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs` to validate async `btnExplorerMenu` state updates cleanly under `ALIHA_EXPLORER_REG_SUBKEY` isolation

### Implementation for User Story 2

- [X] T009 [US2] Extend `ExplorerMenuStatus` (additive properties `Win11Eligible`, `Win11PackageInstalled`, `Win11PackageCurrent`, `Win11DeveloperMode`, `Win11ExternalLocation`, `Win11PackageVersion`, `Win11FallbackReason`, `IsClassicOnlyOnWin11`) and `ExplorerContextMenu` (`GetStatus`, `Install`, `Uninstall` accepting optional `ISparsePackageBackend` and bypassing real OS Appx calls whenever `classesSubKey != DefaultClassesSubKey`) in `AliHaFFMPEG.Core/ExplorerContextMenu.cs`
- [X] T010 [US2] Update `AboutForm` (`RefreshExplorerMenuState` for path drift, version drift, classic-only fallback notice; async `btnExplorerMenu_Click` with `_busy`, cancellation/disposal guards, and fallback remove option on declined UAC; signal `SparsePackageManager.SignalComServerShutdown` before `AppUpdater.TryStartApplier`) in `AliHaFFMPEG/AboutForm.cs`

**Checkpoint**: Unified registration, moved-folder/version repair, classic fallback, and clean uninstall work across Win10/Win11 and stay 100% isolated in automated tests.

---

## Phase 5: User Story 3 - Portable Release & In-App Update Continuity (Priority: P3)

**Goal**: Generate `AppxManifest.xml`, `AliHaFFMPEG.msix`, and `Assets\StoreLogo.png` sidecars cleanly during build/publish with zero external SDK installs, ship them inside `AliHaFFMPEG-win-x64.zip`, and verify seamless in-app updater compatibility.

**Independent Test**: Build/publish Release artifacts, verify `AppxManifest.xml` + `AliHaFFMPEG.msix` + `Assets\StoreLogo.png` alongside `AliHaFFMPEG.exe` in `publish/` and `release/AliHaFFMPEG-win-x64.zip`, and test `AppUpdater.CreateApplyScript` extraction/copy of nested `Assets\StoreLogo.png`.

### Tests for User Story 3

- [X] T011 [P] [US3] Add build-output and zip-update verification tests in `AliHaFFMPEG.Core.Tests/ExplorerAndDragDropTests.cs` (and/or `AppUpdaterScriptTests.cs`) checking that `AppContext.BaseDirectory` sidecars (`AppxManifest.xml`, `AliHaFFMPEG.msix`, `Assets\StoreLogo.png`) exist in sync with `ContainerCatalog.InputExtensions` and `AppVersion`

### Implementation for User Story 3

- [X] T012 [P] [US3] Create `scripts/Build-SparsePackage.ps1` (reads `<Version>` from `AliHaFFMPEG/AliHaFFMPEG.csproj` and extensions from `AliHaFFMPEG.Core/ContainerCatalog.cs`, copies `Assets\StoreLogo.png`, writes `AppxManifest.xml`, packs `AliHaFFMPEG.msix` via inbox `AppxPackaging.dll` without requiring SDK install) and wire it into `AliHaFFMPEG/AliHaFFMPEG.csproj` (`AfterTargets="Build;Publish"`)
- [X] T013 [P] [US3] Update `scripts/release.ps1` and `.github/workflows/release.yml` (plus `AliHaFFMPEG/publish commands.txt`) so `AliHaFFMPEG-win-x64.zip` includes `AliHaFFMPEG.exe`, `AppxManifest.xml`, `AliHaFFMPEG.msix`, and `Assets\StoreLogo.png` and release notes accurately describe the portable sidecars

**Checkpoint**: Release zips, CI workflows, build outputs, and in-app updates deliver all sidecar assets automatically.

---

## Phase 6: Polish, Live Explorer Verification & Documentation Sync

**Purpose**: Full automated verification, live Windows 11 File Explorer end-to-end verification (right-click render + click invoke + cleanup), and synchronized repository documentation.

- [X] T014 [P] Update `README.md`, `DESIGN.md`, `docs/architecture.md`, `docs/codebase-map.md`, `docs/CHANGELOG.md` (`## [2026-11]` entry), and `docs/memory/project.md` to reflect Windows 11 sparse-package COM integration and zip sidecar layout
- [X] T015 Run full build (`dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`), `AliHaFFMPEG.Core.Tests`, `AliHaFFMPEG.UiTests`, and a dry release package check (`scripts/release.ps1 -Mode Local -NoPush -Yes -Version 2.2.0` -> inspect zip contents -> clean `publish/` and `release/`)
- [X] T016 Run live Windows 11 File Explorer verification on built portable folder (enable via About, verify top-level right-click render on `.mp4`, `.mp4` + `.mkv`, `.mp4` + `.txt`, folder, hidden on `.txt`, click menu entry to verify `Invoke` queues files into unpackaged `MainForm`, then click `Remove Explorer menu` and confirm clean removal with zero leftover host state)

---

## Dependencies & Execution Order

- **Phase 1 (T001)** -> **Phase 2 (T002, T003)** blocks US1/US2/US3 Core work.
- **US1 (T004-T006)**: Depends on Phase 2; delivers MVP COM server + unpackaged handoff.
- **US2 (T007-T010)**: Depends on Phase 2 & T005 shutdown event; integrates unified status & `AboutForm`.
- **US3 (T011-T013)**: Depends on T001 & T002 manifest schema; wires MSBuild, `release.ps1`, and `release.yml`.
- **Phase 6 (T014-T016)**: Runs after US1-US3 complete.
