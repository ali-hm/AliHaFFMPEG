# Tasks: Split-Pane Commercial Workbench UI

**Input**: Design documents from `specs/001-split-pane-workbench/`
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/ui-contract.md`, `quickstart.md`

**Organization**: Tasks are grouped by user story (`US1`..`US4`) so each increment is independently buildable and verifiable.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: Maps to `US1`, `US2`, `US3`, `US4` from `specs/001-split-pane-workbench/spec.md`

---

## Phase 1: Setup (Theme & Dark Mode Foundation)

**Purpose**: Establish native `.NET 10` dark mode entry and shared WCAG AA Dark Studio / High Contrast palette tokens across WinForms windows.

- [X] T001 Update `Application.SetColorMode` in `AliHaFFMPEG/Program.cs` to enable `SystemColorMode.Dark` when `SystemInformation.HighContrast` is false before `Application.EnableVisualStyles()`.
- [X] T002 Create `AliHaFFMPEG/WorkbenchTheme.cs` defining Dark Studio surface/ink/accent/status colors verified at >= 4.5:1 WCAG AA (`#1C1E22`, `#22252B`, `#23262D`, `#181A1F`, `#15171B`, `#1B1D23`, `#1F2228`, `#282C34`, `#005A9E`, `#F3F4F6`, `#B4BCC8`, `#CBD5E1`, `#7CC0FF`, `#FCD34D`, `#4ADE80`, `#FCA5A5`, `#E2E8F0`) plus automatic `SystemColors.*` fallback when `SystemInformation.HighContrast` is active.

**Checkpoint**: Dark Studio theme helper compiles cleanly and switches cleanly between Dark Studio and OS High Contrast colors.

---

## Phase 2: Foundational (Core Quick-Flag Toggle & Unit Tests)

**Purpose**: Provide pure UI-free token toggling in `AliHaFFMPEG.Core` before building the `Advanced` inspector tab.

- [X] T003 Implement `FfmpegArgValidator.ToggleExtraArg(string existingArgs, string flagSequence)` in `AliHaFFMPEG.Core/FfmpegArgValidator.cs` to add or remove contiguous flag sequences (`-movflags +faststart`, `-an`, `-vn`, `-map 0`, `-vf yadif`) cleanly while preserving unrelated and quoted options and handling malformed quotes safely.
- [X] T004 Add unit tests covering `FfmpegArgValidator.ToggleExtraArg` (add, remove, preserve neighbors, quoted values, malformed quote fallback, case-insensitive flag matching) in `AliHaFFMPEG.Core.Tests/SecurityValidatorTests.cs`.

**Checkpoint**: `dotnet test AliHaFFMPEG.Core.Tests -c Release` passes including all new `ToggleExtraArg` cases.

---

## Phase 3: User Story 1 - Single-Screen Preset, Path, and Queue Conversion (Priority: P1) MVP

**Goal**: Deliver the split-pane workbench shell with left preset sidebar, top queue action toolbar, dual `File` / `Output` path strip, drag-drop queue, media metadata footer, and persistent bottom status/convert bar inside a resize-safe `TableLayoutPanel` layout (`ClientSize = 1140x720`, `MinimumSize = 1040x680`).

**Independent Test**: Launch app at default/minimum/maximized sizes; verify sidebar, toolbar, I/O path fields (`txtFilePath`, `txtDestFolder`, `btnQueueFile`, `btnOpenOutput`), queue (`lstQueue`, `lblQueueEmpty`), media readout (`lblMediaInfo`), and statusbar (`lblProgress`, `progressBar1`, `chkNotify`, `chkShutdown`, `btnConvert`) work end-to-end without switching top-level screens.

### Implementation for User Story 1

- [X] T005 [US1] Refactor `AliHaFFMPEG/MainForm.Designer.cs` root layout from 3 top-level tabs into the two-column `TableLayoutPanel` split-pane workbench (`pnlSidebar` `264px` + `tlpMain` proportional fill) with top action toolbar (`btnAddFiles`, `btnRemoveSelected`, `btnRetryFailed`, `btnClearQueue`, `btnAbout`, primary `#005A9E` `btnConvert`), compact `File`/`Output` bar (`txtFilePath`, `btnSelectFile`, `btnQueueFile`, `txtDestFolder`, `btnSelectDestFolder`, `btnOpenOutput`), `pnlQueueHost` (`lstQueue`, `lblQueueEmpty`, `lblMediaInfo`, `lblQueueCount`), `pnlInspectorHost` placeholder for the 4-tab `tabs` `TabControl`, and bottom `tlpStatusBar` (`lblProgress`, `progressBar1`, `chkNotify`, `chkShutdown`).
- [X] T006 [US1] Update `AliHaFFMPEG/MainForm.cs` queue, I/O path, drag-drop, single-file queuing (`btnQueueFile_Click`), `lblQueueCount` updates, `CenterQueueEmptyLabel()`, `SetConvertingUiState`, and `ApplyThemeColors()` for the split-pane shell while preserving every existing `AutomationId` and `ConversionItem` flow.

**Checkpoint**: MVP split-pane shell builds and performs full queue/path conversion flows on screen without clipping.

---

## Phase 4: User Story 2 - Full Parameter Control & Advanced Argument Customization (Priority: P1)

**Goal**: Populate the 4-tab parameter inspector (`Video`, `Audio & Trim`, `Advanced`, `Command & Log`) exposing all 19 `ConversionSettings` fields, `Output Name`, quick-toggle flag chips, dual live command preview, and inline `lblCodecInfo` / `lblWarnings` across tabs.

**Independent Test**: Switch across `Video`, `Audio & Trim`, `Advanced`, and `Command & Log`; verify all 19 settings + `cmbOutputName` enable/disable rules, inline warnings (`ffv1`, `webm`, missing bitrate/target size), quick-flag chips updating `txtExtraArgs`, and live synchronized previews in `txtAdvancedCommandPreview` and `txtCommandLine`.

### Implementation for User Story 2

- [X] T007 [US2] Build the 4-tab `tabs` `TabControl` inside `AliHaFFMPEG/MainForm.Designer.cs` (`tabVideo` 4-column grid with all 12 video/rate controls, `tabAudioTrim` 4-column grid with container/audio/subtitle/trim/naming controls, `tabAdvanced` with `txtExtraArgs`, 5 quick-flag chip buttons `btnFlagFaststart`/`btnFlagNoAudio`/`btnFlagNoVideo`/`btnFlagMapAll`/`btnFlagDeinterlace`, and `txtAdvancedCommandPreview`, `tabCommand` with `btnCopyCommand`, `btnOpenLastLog`, `txtCommandLine`, `txtLog`), plus shared `lblActiveSummary` header and `lblPresetInfo` / `lblCodecInfo` / `lblWarnings` inspector footer.
- [X] T008 [US2] Wire `MainForm.cs` handlers for the 4 inspector tabs: quick-flag toggle chip click handler calling `FfmpegArgValidator.ToggleExtraArg`, chip active state visual refresh, synchronized command updates between `txtCommandLine` and `txtAdvancedCommandPreview`, `lblActiveSummary` refresh, `SetConvertingUiState` locking all inspector settings tabs during conversion while keeping `Command & Log` inspectable, and `lblWarnings` visibility across tabs.

**Checkpoint**: All 19 `ConversionSettings` fields, quick-flag chips, validation warnings, and command/log outputs operate across all 4 inspector tabs.

---

## Phase 5: User Story 3 - Sidebar Preset Filtering, Custom Saving & Live Diagnostics (Priority: P2)

**Goal**: Implement the searchable sidebar built-in preset list (`txtPresetFilter`, `lstBuiltInPresets`), `Modified` badge (`lblPresetModified`), custom saved preset CRUD (`cmbSavedPresets`, `btnSavePreset`, `btnDeletePreset`), `PresetBrowserForm` sync, and coherent Dark Studio / High Contrast styling across all 3 modals.

**Independent Test**: Filter presets in `txtPresetFilter`, click built-in presets in `lstBuiltInPresets`, edit a parameter to reveal `Modified`, save/reload/delete custom preset, open `PresetBrowserForm` and `AboutForm`, and verify dark/HighContrast consistency and Escape dismissal.

### Implementation for User Story 3

- [X] T009 [US3] Implement sidebar preset controls in `AliHaFFMPEG/MainForm.Designer.cs` and `AliHaFFMPEG/MainForm.cs`: owner-drawn `lstBuiltInPresets` displaying all 18 `BuiltInPresets.All` items with concise summaries, live `txtPresetFilter` filtering preserving selection when visible, `lblPresetModified` badge synced with `MarkQuickPresetDirty()` and preset apply/save/delete, `PresetBrowserForm` selection sync back to `lstBuiltInPresets`, and sidebar `lblHwHint` readout.
- [X] T010 [P] [US3] Apply `WorkbenchTheme` and dynamic `HighContrast` support to `AliHaFFMPEG/AboutForm.cs`, keeping `StackAboutContent()`, `UserPreferenceChanged` unsubscription, and WCAG AA link contrast (`#7CC0FF`, `#C792EA`).
- [X] T011 [P] [US3] Apply `WorkbenchTheme` and dynamic `HighContrast` support to `AliHaFFMPEG/PresetBrowserForm.cs` and `AliHaFFMPEG/PresetNameForm.cs` (including `UserPreferenceChanged` subscription + cleanup in `PresetNameForm.Designer.cs`).

**Checkpoint**: Preset sidebar search, custom presets, `Modified` indicator, and all 3 modal dialogs share coherent Dark Studio / High Contrast styling.

---

## Phase 6: User Story 4 - High-Contrast Adaptation, Window Resizing & Accessibility (Priority: P3)

**Goal**: Verify sequential `TabIndex`, `AccessibleName`/`AccessibleDescription`, non-overlapping responsive layout across minimum (`1040x680`), intermediate (`1180x700`), and maximized windows, contrast >= 4.5:1, and full automated `FlaUI.UIA3` click-through test coverage.

**Independent Test**: Run `contrast-check.py`, `AliHaFFMPEG.Core.Tests`, and updated `AliHaFFMPEG.UiTests` covering every workbench screen, preset filter, quick-flag chip, modal, multi-size containment check, and conversion lifecycle.

### Implementation for User Story 4

- [X] T012 [US4] Audit and finalize visual `TabIndex` order (`Label` immediately before paired control) and `AccessibleName` / `AccessibleDescription` on all new and relocated controls in `AliHaFFMPEG/MainForm.Designer.cs`.
- [X] T013 [US4] Update and extend `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs` for the split-pane 4-tab workbench: verify empty states, `txtPresetFilter` + `lstBuiltInPresets`, `lblPresetModified` badge, `PresetBrowserForm` (18 presets), `PresetNameForm` save/blank validation/delete, quality modes & `ffv1`/`webm` warnings, all 4 inspector tabs (`Video`, `Audio & Trim`, `Advanced` quick-flag chip toggle + `txtAdvancedCommandPreview`, `Command & Log`), `AboutForm`, layout containment at Default/Minimum/Resized/Maximized + all 3 modals, UIA3 accessible names, live conversion, cancel/retry, 2-pass MP4, and `settings.json` persistence.

**Checkpoint**: Clean Release build passes with 0 warnings; all `Core.Tests` and `UiTests` (`FlaUI.UIA3`) pass on desktop.

---

## Phase 7: Polish, Visual Verification & Documentation Sync

**Purpose**: Update screenshot automation, capture/inspect live UI screenshots, synchronize repository docs and changelog, and clean transient artifacts.

- [X] T014 [P] Update `scripts/capture-screenshots.ps1` for the 4 inspector tabs (`video`, `audio-trim`, `advanced`, `command-and-log`) and run it against the built binary to refresh `docs/screenshots/`, then visually inspect the captured screenshots.
- [X] T015 [P] Synchronize `DESIGN.md`, `README.md`, `docs/architecture.md`, `docs/codebase-map.md`, `docs/memory/project.md`, and `docs/CHANGELOG.md` (`## [2026-11]` entry) with the Dark Studio Split-Pane Workbench and `WorkbenchTheme.cs`, avoiding any em or en dashes (`R-02`).
- [X] T016 Clean up transient `.playwright-mcp/` directory if present, run final `contrast-check.py` audit, clean `dotnet build AliHaFFMPEG.sln -c Release`, `/p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended` check, `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build`, and `dotnet test AliHaFFMPEG.UiTests -c Release --no-build`.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 (Setup)**: Starts immediately (`Program.cs`, `WorkbenchTheme.cs`).
- **Phase 2 (Foundational)**: Parallelizable with Phase 1 (`FfmpegArgValidator.cs`, `SecurityValidatorTests.cs`).
- **Phase 3 (US1 MVP)**: Depends on Phase 1; establishes the split-pane Designer layout and queue/I/O wiring.
- **Phase 4 (US2)**: Depends on Phase 2 (`ToggleExtraArg`) and Phase 3 (`pnlInspectorHost`).
- **Phase 5 (US3)**: `T009` depends on Phase 3/4 (`MainForm`); `T010` and `T011` depend only on Phase 1 (`WorkbenchTheme.cs`) and run in parallel.
- **Phase 6 (US4)**: Depends on Phases 3, 4, 5.
- **Phase 7 (Polish)**: Depends on Phase 6.

### Implementation Strategy

1. Complete Phases 1 and 2 first (`WorkbenchTheme`, `Program.cs`, `FfmpegArgValidator.ToggleExtraArg` + unit tests).
2. Complete Phases 3, 4, and 5 sequentially inside `MainForm` (with `T010` and `T011` modals in parallel).
3. Complete Phase 6 (`WinFormsClickThroughTests.cs`) and run live UI tests + `capture-screenshots.ps1` inspection before syncing documentation (`Phase 7`).
