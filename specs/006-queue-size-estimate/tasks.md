# Tasks: Queue Output Size Estimation, Dark Scrollbars, and Responsive Video Layout

**Input**: Design documents from `specs/006-queue-size-estimate/`
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/core-ui-contract.md`

## Phase 1: Foundational (Core Helpers & Contracts)

**Purpose**: Pure Core output size estimation and compact savings formatting shared across queue items and unit tests.

- [X] T001 [P] Add `OutputSizeEstimate` and `CommandBuilder.EstimateOutputSize(ConversionSettings s, MediaInfo source)` in `AliHaFFMPEG.Core/CommandBuilder.cs`
- [X] T002 [P] Add `MediaInfoReader.FormatCompactSavings(long? inputBytes, long? outputBytes)` in `AliHaFFMPEG.Core/MediaInfoReader.cs`
- [X] T003 [P] Add unit tests for `CommandBuilder.EstimateOutputSize` and `MediaInfoReader.FormatCompactSavings` (covering CRF, Auto Optimal, Bitrate, Target Size, Audio-only, Stream Copy, Trim, `-an`/`-vn`, missing duration/size, and non-English `sv-SE` culture) in `AliHaFFMPEG.Core.Tests/MoreCommandBuilderTests.cs` and `AliHaFFMPEG.Core.Tests/ParserTests.cs`

---

## Phase 2: User Story 2 - Responsive Minimum Video Layout & Dark Scrollbars (Priority: P1)

**Goal**: Eliminate `Video.cmbTune` overflow at `Minimum(1040x680)` even with thicker runner frames and warning banners, and theme Win32 scrollbars dark across `lstQueue`, `lstBuiltInPresets`, `lvPresets`, and `ModernRichTextBox`.

**Independent Test**: Run `AliHaFFMPEG.UiTests` `ClickThrough_LayoutContainment_AcrossTabs_WindowSizes_AndModals` at `Minimum(1040x680)` (including warning-banner state) and verify dark scrollbars via live screenshot overflow inspection.

- [X] T004 [US2] Add `SetWindowTheme` (`DarkMode_Explorer`) helper `ModernNativeMethods.ApplyDarkScrollbars`, add `ModernListBox` subclass, apply dark scrollbars on handle creation / theme change in `ModernListView` and `ModernRichTextBox`, and move semantic queue status dot rendering to column index `2` in `AliHaFFMPEG/ModernControls.cs`
- [X] T005 [US2] Apply dark scrollbar theming to `ListBox` (`lstBuiltInPresets`) and scrollable theme transitions on High Contrast switch in `AliHaFFMPEG/WorkbenchTheme.cs`
- [X] T006 [US2] Compact `tlpVideoGrid` from 7 rows to 6 rows (inline `tlpVideoBitrate` with `txtVideoBitrate` + `chkTwoPass` in Row 1 and `tlpScaleOptions` with `cmbScale` + `chkPreventUpscale` in Row 3), adjust `tlpRightMain` row weights (`26F` / `74F`), tighten `tabVideo.Padding` `(10, 4, 10, 4)`, switch `lstBuiltInPresets` to `ModernListBox`, and add `colEstimatedSize` (`"Est. / Output"`) between `colFile` and `colStatus` in `AliHaFFMPEG/MainForm.Designer.cs`

---

## Phase 3: User Story 1 - Per-File Estimated and Actual Output Size Column (Priority: P1)

**Goal**: Show live pre-conversion output estimates and exact post-conversion actual sizes for every queued file, backed by serialized non-blocking background probing.

**Independent Test**: Queue multiple files, verify `Est. / Output` updates live across `CRF`, `Target Size (MB)`, `Video Bitrate`, `Auto Optimal`, and `mp3` changes, convert a sample file, and verify exact output size + delta percentage persists on completion.

- [X] T007 [US1] Extend `QueueItem` with additive `InputSizeBytes`, `OutputSizeBytes`, and `ProbeAttempted` fields in `AliHaFFMPEG/ConversionItem.cs`
- [X] T008 [US1] Update `MainForm` queue binding, `lstQueue_SizeChanged` 3-column proportional sizing, live `RefreshPendingQueueEstimates()` on `BuildParams()`, serialized background queue probing (`EnqueueQueueProbe` / `RunQueueProbeLoopAsync`) with disposal/cancellation guards, and post-conversion `OutputSizeBytes` recording in `AliHaFFMPEG/MainForm.cs`
- [X] T009 [US1] Extend `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs` to verify `Minimum(1040x680)` containment (including with warnings active on `Video`), 3-column `lstQueue` header & `Est. / Output` updates before/after conversion, and `AboutForm` v3.0.0 version check

---

## Phase 4: User Story 3 - Major Version 3.0.0 Build, Screenshots, and Docs (Priority: P2)

**Goal**: Bump `<Version>` to `3.0.0`, validate Release build + single-file publish + full test suites + Roslyn analyzers, retake and inspect screenshots, sync docs/changelog, and commit locally on `master`.

**Independent Test**: Build Release + `win-x64` single-file publish, pass `Core.Tests` + `UiTests` + analyzer checks, capture and visually inspect `docs/screenshots/*.png`, and verify clean `git status` after local commit.

- [X] T010 [US3] Bump `<Version>2.2.0</Version>` to `<Version>3.0.0</Version>` in `AliHaFFMPEG/AliHaFFMPEG.csproj`
- [X] T011 [US3] Run Release build with Roslyn analyzers, `Core.Tests`, `UiTests`, single-file `win-x64` publish, and `./scripts/capture-screenshots.ps1` (plus temporary overflow screenshot check of `lstQueue` dark scrollbar), inspecting resulting PNGs via `view`
- [X] T012 [P] [US3] Synchronize `README.md`, `DESIGN.md`, `docs/architecture.md`, `docs/codebase-map.md`, `docs/memory/project.md`, and `docs/CHANGELOG.md` (under `## [2026-11]`) with zero em/en dashes (`U+2014`/`U+2013`)
- [X] T013 [US3] Verify working tree cleanliness (zero stray temp files), confirm full validation passes, and commit locally on `master` with Conventional Commit + `Co-authored-by` trailer (without pushing or tagging)

## Dependencies & Execution Order

- **Phase 1 (`T001`-`T003`)**: Pure Core logic + unit tests first; `T001` and `T002` can run in parallel, followed by `T003`.
- **Phase 2 (`T004`-`T006`)**: `T004` + `T005` (`ModernControls`/`WorkbenchTheme`) complete before `T006` (`MainForm.Designer.cs` references `ModernListBox` and `colEstimatedSize`).
- **Phase 3 (`T007`-`T009`)**: `T007` (`QueueItem`) + `T008` (`MainForm.cs`) depend on `T001`, `T002`, `T004`, `T006`; `T009` (`UiTests`) runs after `T008`.
- **Phase 4 (`T010`-`T013`)**: `T010` version bump + `T011` build/test/publish/screenshots + `T012` doc sync + `T013` final local commit.
