# Tasks: Pre-Convert Smart Multi-Setting Analysis

**Input**: Design documents from `specs/007-smart-batch-analysis/`
**Prerequisites**: `plan.md` (required), `spec.md` (required), `research.md`, `data-model.md`, `contracts/smart-analysis-api.md`, `quickstart.md`

**Organization**: Tasks follow `Phase 1 (Setup)` -> `Phase 2 (Foundational)` -> `Phase 3 (US1: Multi-Setting Analysis)` -> `Phase 4 (US2: Per-File vs Shared Apply)` -> `Phase 5 (US3: Large-Queue Sampling & Safety)` -> `Phase 6 (Polish, Docs & Verification)`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: `US1`, `US2`, or `US3` mapping directly to `spec.md`
- Every task includes exact repository-relative file paths

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Verify baseline solution health before introducing Smart Analysis changes.

- [X] T001 Verify clean Release build and baseline Core/UI tests before editing in `AliHaFFMPEG.sln`

---

## Phase 2: Foundational (Core Contracts & Queue Override Fields)

**Purpose**: Establish shared Core DTOs and session-only queue override storage needed across all user stories.

- [X] T002 [P] Add `ConversionSettings.Clone()` shallow-copy method preserving all fields in `AliHaFFMPEG.Core/ConversionSettings.cs`
- [X] T003 [P] Add `AnalysisDepth` (`Quick`, `Balanced`, `Thorough`), `SmartBatchMode` (`AnalyzeAll`, `SampleRepresentative`), `CandidateOptionRole` (`Standard`, `BalancedRecommendation`, `SmallestGoodSize`, `HighQuality`, `FastestGpu`), `SmartAnalysisInput`, `SmartAnalysisCandidate`, `SmartFileAnalysisResult`, `SmartBatchAnalysisResult`, and `SmartAnalysisProgress` types in `AliHaFFMPEG.Core/QualityOptimizer.cs`
- [X] T004 [P] Add session-scoped `OverrideSettings` (`Core.ConversionSettings`), `OverrideLabel` (`string`), and `OverrideSummaryTooltip` (`string`) properties on `QueueItem` in `AliHaFFMPEG/ConversionItem.cs`

**Checkpoint**: Shared models compile cleanly without breaking existing callers or JSON persistence (`presets.json` / `settings.json`).

---

## Phase 3: User Story 1 - Multi-Setting Sample Analysis from the Queue Bar (Priority: P1)

**Goal**: Enable users to open Smart Analysis from the queue bar, pick depth (`Quick`, `Balanced`, `Thorough`), extract lossless sample slices once per video, probe feasible codec/container/CRF/audio/filter options, measure size/quality/speed, prune dominated options onto a labeled Pareto frontier, and detect already-compact sources.

**Independent Test**: Run `QualityOptimizerTests` for Pareto pruning, candidate building, `Already Compact` warning (`< 10%` savings or size growth), and real `ffmpeg` slice analysis (`Quick` mode); verify `SmartAnalysisForm` opens from `btnSmartAnalyze`, displays progress, and renders options.

### Tests for User Story 1

- [X] T005 [P] [US1] Add unit tests covering `ConversionSettings.Clone()`, `PruneDominatedCandidates`, `BalancedRecommendation`/`SmallestGoodSize`/`HighQuality`/`FastestGpu` role assignment, and `Already Compact` (`< 10%` savings) flagging in `AliHaFFMPEG.Core.Tests/QualityOptimizerTests.cs`
- [X] T006 [P] [US1] Add real-`ffmpeg` `AnalyzeBatchOptionsAsync` test verifying single-extraction multi-candidate size/quality/speed measurement and temp cleanup in `AliHaFFMPEG.Core.Tests/QualityOptimizerTests.cs`

### Implementation for User Story 1

- [X] T007 [US1] Implement `PruneDominatedCandidates` (strict dominance across `EstimatedOutputBytes`, `QualityScore` with `0.05` VMAF / `0.0005` SSIM tie margin, and `EstimatedEncodeSeconds`, plus role labeling and `Already Compact` `< 10%` detection) in `AliHaFFMPEG.Core/QualityOptimizer.cs`
- [X] T008 [US1] Implement depth-aware candidate matrix generation (codec filtering against `availableEncoders` and `workingHardwareEncoders`, auto container switching across `mp4`/`mkv`/`webm` with subtitle-safe `mkv` `copy` when `SubtitleCount > 0`, efficient `libopus 96k`/`aac 128k`/`copy` audio pairing, and `Thorough` 1080p downscale/10-bit/light denoise variants) in `AliHaFFMPEG.Core/QualityOptimizer.cs`
- [X] T009 [US1] Implement `AnalyzeBatchOptionsAsync` sample slice extraction (`<= 3` lossless `ffv1` slices once per video), `Stopwatch`-timed sample encoding, projected full output size/ratio calculation, `VMAF`/`SSIM` metric scoring, live `SmartAnalysisProgress` reporting, and deterministic temp directory cleanup in `AliHaFFMPEG.Core/QualityOptimizer.cs`
- [X] T010 [P] [US1] Create `SmartAnalysisForm` Designer layout with Dark Studio / High Contrast `ModernControls` (`cmbDepth` `Quick`/`Balanced`/`Thorough`, `cmbBatchStrategy`, `btnStartAnalyze`, `prgAnalysis`, `lblAnalysisStatus`, `lvFiles`, `lvOptions`, `btnApplyPerFile`, `btnApplyShared`, `btnCancelClose`), sequential `TabIndex`, `AcceptButton`/`CancelButton`, and WCAG AA contrast / accessible names in `AliHaFFMPEG/SmartAnalysisForm.Designer.cs`
- [X] T011 [US1] Implement `SmartAnalysisForm` code-behind wiring async `AnalyzeBatchOptionsAsync` execution, live `lvFiles`/`lvOptions` population, `Already Compact` status readout, and `SystemEvents.UserPreferenceChanged` cleanup in `AliHaFFMPEG/SmartAnalysisForm.cs`
- [X] T012 [US1] Add `btnSmartAnalyze` (`Smart &Analyze`) and `btnClearOverrides` (`Clear C&ustom`) into `tlpQueueHeader` inside `pnlQueueCard` preserving `labelQueue` -> `lblQueueCount` order and `1040x680` containment in `AliHaFFMPEG/MainForm.Designer.cs`

**Checkpoint**: User Story 1 allows running Smart Analysis on queued videos and viewing Pareto-optimal size, quality, and speed options.

---

## Phase 4: User Story 2 - Per-File Settings Selection vs. Shared Batch Setting (Priority: P1)

**Goal**: Allow users to select per-file options in `SmartAnalysisForm` (`Apply Per-File`) with queue status tags, summary tooltips, live `Est. / Output` size/ratio updates, and conversion execution per override without mutating global tabs, OR apply one shared setting (`Apply One Setting to All`), OR clear overrides via `Clear Custom`.

**Independent Test**: Apply distinct per-file overrides on 2 queued videos, verify queue badges and `Est. / Output` updates while inspector tabs stay unchanged, convert and verify both output extensions/codecs match overrides, then verify `Apply One Setting to All` and `Clear Custom`.

### Tests for User Story 2

- [X] T013 [P] [US2] Add `BuildSharedConsensusOptions` unit test confirming multi-file shared candidate ranking and container preservation in `AliHaFFMPEG.Core.Tests/QualityOptimizerTests.cs`
- [X] T014 [P] [US2] Add live `FlaUI.UIA3` test exercising `btnSmartAnalyze`, `Quick` analysis run, `Apply Per-File` queue tags/estimates preservation, multi-file conversion respecting per-item override container, `Clear Custom`, and `Apply One Setting to All` in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`

### Implementation for User Story 2

- [X] T015 [US2] Implement `BuildSharedConsensusOptions` in `AliHaFFMPEG.Core/QualityOptimizer.cs` and wire option selection (`lvFiles` selection sync + per-file selection memory + `btnApplyPerFile` + `btnApplyShared`) in `AliHaFFMPEG/SmartAnalysisForm.cs`
- [X] T016 [US2] Update `MainForm` queue presentation (`FormatQueueSizeCell`, `BuildQueueRowToolTip`, `RefreshQueueRow`, `RefreshPendingQueueEstimates`, `btnSmartAnalyze_Click`, `btnClearOverrides_Click`, `ApplyConversionSettingsToControls`, `UpdateSmartActionStates`) in `AliHaFFMPEG/MainForm.cs`
- [X] T017 [US2] Update `MainForm.btnConvert_Click`, `ComputeOutputPath` (`formatOverride`), `CompatibilityChecker` pre-flight loop, and `ConfirmOverwrites` so each `QueueItem` uses `item.OverrideSettings?.Clone() ?? settings` cleanly in `AliHaFFMPEG/MainForm.cs`

**Checkpoint**: User Stories 1 and 2 work end-to-end across Core, `SmartAnalysisForm`, and `MainForm` conversion execution.

---

## Phase 5: User Story 3 - Smart Large-Queue Sampling and Safe Fallbacks (Priority: P2)

**Goal**: Provide hybrid 3-file representative sampling (`AnalyzeAll` vs `SampleRepresentative`) when targeting `> 5` files, skip non-video items (`audio-only` / `still images`) with clear messages, and enforce immediate cancellation cleanup (`0` leaked processes or temp dirs).

**Independent Test**: Queue 6+ clips plus an audio/still file, verify `cmbBatchStrategy` switches between 3-file sampling and full analysis, verify skipped non-video files report explicit reasons, and verify mid-analysis cancel deletes temp directories cleanly.

### Tests for User Story 3

- [X] T018 [P] [US3] Add unit/integration tests for `SelectRepresentativeIndices` (`<= 3` shortest/median/longest indices), non-video/still-image skip reasons, and mid-run `CancellationToken` cleanup in `AliHaFFMPEG.Core.Tests/QualityOptimizerTests.cs`

### Implementation for User Story 3

- [X] T019 [US3] Implement `SelectRepresentativeIndices` and representative-sampling merge behavior (`SampleRepresentative` mode populating `SharedOptions` cleanly) in `AliHaFFMPEG.Core/QualityOptimizer.cs`
- [X] T020 [US3] Enforce `> 5` target hybrid strategy selector behavior (`cmbBatchStrategy`), mid-run cancellation cleanup in `FormClosing`/Cancel button, and `btnSmartAnalyze`/`btnClearOverrides` disable guards while `converting` or `_encoderDetecting` in `AliHaFFMPEG/SmartAnalysisForm.cs` and `AliHaFFMPEG/MainForm.cs`

**Checkpoint**: All three user stories pass independently and handle large queues, mixed media types, and cancellation safely.

---

## Phase 6: Polish, Documentation & Verification Gate

**Purpose**: Synchronize layout tests, visual inspection, Roslyn analyzers, documentation, and memory entries.

- [X] T021 Update `AssertAllTabsLayout` in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs` to assert `btnSmartAnalyze` and `btnClearOverrides` containment inside `QueueCard` across `Default`, `Minimum(1040x680)`, and `Maximized` windows
- [X] T022 [P] Inspect `SmartAnalysisForm` and updated `MainForm` at `1040x680` with live `PrintWindow` capture and verify `DESIGN.md` / WCAG AA compliance (removing temporary screenshots afterward)
- [X] T023 [P] Update `README.md`, `DESIGN.md`, `docs/architecture.md`, `docs/codebase-map.md`, `docs/CHANGELOG.md`, `docs/memory/project.md`, and `docs/memory/lessons.md`
- [X] T024 Run full Release build, Roslyn analyzer check (`/p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`), `AliHaFFMPEG.Core.Tests`, and `AliHaFFMPEG.UiTests`, and validate clean working state (no temporary files left in repo or `%TEMP%`)

---

## Dependencies & Execution Order

### Phase Dependencies
- **Phase 1 (Setup)**: Starts immediately.
- **Phase 2 (Foundational)**: Depends on Phase 1; T002, T003, T004 can run in parallel.
- **Phase 3 (US1)**: Depends on Phase 2; T007 -> T008 -> T009 sequentially in `QualityOptimizer.cs`, while T010 (`SmartAnalysisForm.Designer.cs`) and T012 (`MainForm.Designer.cs`) can run in parallel before T011 (`SmartAnalysisForm.cs`).
- **Phase 4 (US2)**: Depends on Phase 3 (`QualityOptimizer` candidate pipeline + `SmartAnalysisForm` + `MainForm.Designer.cs` buttons). T015 (`BuildSharedConsensusOptions` + dialog wiring) precedes T016 and T017 (`MainForm.cs`).
- **Phase 5 (US3)**: Depends on Phase 3/4 (`AnalyzeBatchOptionsAsync` + `SmartAnalysisForm`). T019 precedes T020.
- **Phase 6 (Polish)**: Depends on Phases 3-5 complete.

### Parallel Opportunities
- Foundational DTO tasks (`T002`, `T003`, `T004`) modify disjoint files and run in parallel.
- Designer tasks (`T010`, `T012`) modify separate `.Designer.cs` files and run in parallel with Core test drafting (`T005`, `T006`).
- Documentation updates (`T023`) and `PrintWindow` capture review (`T022`) run in parallel once UI/Core code stabilizes.

## Implementation Strategy

### MVP First (User Story 1 + User Story 2)
1. Complete Setup (`T001`) + Foundational (`T002`-`T004`).
2. Deliver Core multi-setting probe & Pareto engine (`T007`-`T009`) + `SmartAnalysisForm` (`T010`-`T011`) + queue buttons (`T012`).
3. Wire Per-File / Shared apply & per-item conversion execution (`T015`-`T017`).
4. Add Large-Queue sampling & cancellation safeguards (`T019`-`T020`).
5. Validate every Core test, UIA3 test, analyzer rule, and live screenshot (`T021`-`T024`).
