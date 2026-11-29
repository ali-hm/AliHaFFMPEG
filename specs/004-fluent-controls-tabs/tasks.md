---
description: "Task list for Modernized Workbench Controls and Tab Layout"
---

# Tasks: Modernized Workbench Controls and Tab Layout

**Input**: Design documents from `/specs/004-fluent-controls-tabs/`
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/ui-controls-contract.md`

## Phase 1: Setup & Theme Tokens

- [X] T001 Verify `.gitignore` excludes `bin/`, `obj/`, `publish/`, `release/` and confirm WCAG AA contrast tokens (`DisabledInputBg`, `DisabledText`, `DisabledButtonBg`, `DisabledButtonText`, `DisabledPrimaryBg`, `DisabledPrimaryText`, `TabStripBg`, `ListHeaderBg`, `ListAltRowBg`) in `AliHaFFMPEG/WorkbenchTheme.cs`

---

## Phase 2: Foundational Modern WinForms Controls

**Purpose**: Pure `.NET 10` control subclasses preserving native Win32/UIA3 contracts and High Contrast fallback before wiring forms.

- [X] T002 Create `AliHaFFMPEG/ModernControls.cs` implementing `ModernTabControl`, `ModernButton`, `ModernComboBox`, `ModernTextBox`, `ModernRichTextBox`, `ModernListView` (with `SysHeader32` trailing-strip subclass), `ModernProgressBar`, `ModernCheckBox`, and `ModernCardPanel` with DPI scaling, High Contrast fallback, and deterministic GDI brush disposal
- [X] T003 Update `AliHaFFMPEG/WorkbenchTheme.cs` to apply and refresh `ModernButton` roles (`Primary`, `Secondary`, `Chip`), `ModernTabControl`, `ModernListView`, `ModernComboBox`, `ModernTextBox`, `ModernRichTextBox`, `ModernProgressBar`, `ModernCheckBox`, and `ModernCardPanel` across theme changes

**Checkpoint**: Solution builds cleanly with `ModernControls.cs` and updated `WorkbenchTheme.cs`.

---

## Phase 3: User Story 1 - Modern Dark Control Styling Across All Forms (Priority: P1)

**Goal**: Apply modern Dark Studio controls cohesively across `MainForm`, `AboutForm`, `PresetBrowserForm`, and `PresetNameForm`.

**Independent Test**: Build Release and launch `MainForm`, `AboutForm`, `PresetBrowserForm`, and `PresetNameForm` to verify zero light tab/header/disabled-input artifacts and clean High Contrast toggling.

- [X] T004 [P] [US1] Wire `ModernButton` and `ModernProgressBar` in `AliHaFFMPEG/AboutForm.Designer.cs` and `AliHaFFMPEG/AboutForm.cs`
- [X] T005 [P] [US1] Wire `ModernListView` and `ModernButton` (and update `lblHint` text) in `AliHaFFMPEG/PresetBrowserForm.Designer.cs` and `AliHaFFMPEG/PresetBrowserForm.cs`
- [X] T006 [P] [US1] Wire `ModernTextBox` and `ModernButton` in `AliHaFFMPEG/PresetNameForm.Designer.cs` and `AliHaFFMPEG/PresetNameForm.cs`
- [X] T007 [US1] Replace `MainForm` controls (`tabs`, buttons, combos, textboxes, rich text boxes, `lstQueue`, `progressBar1`, `chkNotify`, `chkShutdown`, card panels) with `Modern*` subclasses in `AliHaFFMPEG/MainForm.Designer.cs` and `AliHaFFMPEG/MainForm.cs`

**Checkpoint**: All 4 forms share unified Dark Studio control geometry and High Contrast fallback.

---

## Phase 4: User Story 2 - Dedicated General, Video, Audio, and Subtitle Tabs (Priority: P1)

**Goal**: Restructure `MainForm.tabs` into `General` (default), `Video`, `Audio`, `Subtitle`, `Advanced`, and `Command & Log` without losing settings or breaking conversion locking.

**Independent Test**: Launch `MainForm`, verify `General` is selected first with `Output Format`, `Output Name`, `Trim Start`, and `Trim End`; verify `Audio` and `Subtitle` contents; start conversion and confirm all setting grids lock cleanly.

- [X] T008 [US2] Reorganize `MainForm.Designer.cs` inspector `TabControl` into 6 tabs (`tabGeneral` default, `tabVideo`, `tabAudio`, `tabSubtitle`, `tabAdvanced`, `tabCommand`) with `tlpGeneralGrid`, `tlpAudioGrid`, `tlpSubtitleGrid` (plus `lblSubtitleHint`), sequential `TabIndex`, and preserved `AutomationId` names
- [X] T009 [US2] Update `MainForm.cs` `SetConvertingUiState`, `ApplyThemeColors`, `UpdateWrappedLabelWidths`, and `ConfigureDragDrop` so `General`, `Video`, `Audio`, `Subtitle`, and `Advanced` lock during conversion, wrap cleanly, and accept file drops across all 6 tabs

**Checkpoint**: `General` opens by default and all 6 tabs operate cleanly across live settings and conversions.

---

## Phase 5: User Story 3 - Live UIA3 Click-Through Coverage (Priority: P2)

**Goal**: Align `AliHaFFMPEG.UiTests` and `scripts/capture-screenshots.ps1` with the 6-tab structure and modernized controls, and verify every live test passes.

**Independent Test**: Run `dotnet test AliHaFFMPEG.UiTests -c Release --no-build` and `scripts/capture-screenshots.ps1`.

- [X] T010 [US3] Update `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs` to validate `General` default selection, test all 6 tabs (`General`, `Video`, `Audio`, `Subtitle`, `Advanced`, `Command`), verify UIA3 names/enable states/layout containment at Default/`1040x680`/`1240x710`/Maximized sizes and modals, and update `ClickThrough_DragDropTargets_AndDestFolderDrop_Behavior` tab indices
- [X] T011 [US3] Update `scripts/capture-screenshots.ps1` to capture all 6 inspector tabs (`general-tab`, `video-tab`, `audio-tab`, `subtitle-tab`, `advanced-tab`, `command-and-log`) cleanly

**Checkpoint**: `Core.Tests`, `UiTests` (`FlaUI.UIA3`), and live screenshot capture all succeed cleanly.

---

## Phase 6: Polish, Docs & Antislop Delivery Gate

**Purpose**: Synchronize docs, refresh live screenshots, verify Roslyn analyzers, and confirm Delivery Gate checks.

- [X] T012 [P] Update `DESIGN.md`, `README.md`, `docs/architecture.md`, `docs/codebase-map.md`, `docs/CHANGELOG.md`, and `docs/memory/project.md` to reflect modernized controls and the 6-tab layout (`General` default, `Video`, `Audio`, `Subtitle`, `Advanced`, `Command & Log`)
- [X] T013 Run `dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`, `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build`, `dotnet test AliHaFFMPEG.UiTests -c Release --no-build`, capture and visually inspect updated PNG screenshots in `docs/screenshots/`, and mark completed tasks in `specs/004-fluent-controls-tabs/tasks.md`
