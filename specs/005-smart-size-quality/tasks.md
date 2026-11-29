---

description: "Task list for Smart Compression and Perceptual Quality Optimization (Tier 1 + Tier 2 + Tier 3)"
---

# Tasks: Smart Compression and Perceptual Quality Optimization

**Input**: Design documents from `specs/005-smart-size-quality/`
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/core-contracts.md`, `quickstart.md`

**Organization**: Tasks are grouped by foundational contracts and user stories (`US1` Tier 1, `US3` Tier 3, `US2` Tier 2) so each increment can be verified cleanly with regression tests.

## Phase 1: Setup & Baseline Verification

**Purpose**: Verify baseline solution build and test cleanliness before modifying shared DTOs

- [X] T001 Verify clean Release baseline build and Core unit tests via `dotnet build AliHaFFMPEG.sln -c Release` and `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build`

---

## Phase 2: Foundational (Shared Core DTO Contracts)

**Purpose**: Extend shared pure DTOs with backward-compatible additive properties required across US1, US3, and US2

- [X] T002 [P] Extend `QualityMode` (`AutoOptimal = 3`), add `QualityTargetLevel` (`Balanced = 0`, `High = 1`, `Compact = 2`), and add `PreventUpscale` (`bool`, default `false`), `TwoPass` (`bool`, default `false`), and `TargetQuality` (`QualityTargetLevel`, default `Balanced`) in `AliHaFFMPEG.Core/ConversionSettings.cs`
- [X] T003 [P] Add nullable JSON-safe properties `PreventUpscale` (`bool?`), `TwoPass` (`bool?`), and `TargetQuality` (`string`) to `MyPreset` in `AliHaFFMPEG.Core/MyPreset.cs`

**Checkpoint**: `AliHaFFMPEG.Core` compiles with additive backward-compatible DTO contracts intact

---

## Phase 3: User Story 1 - Compression-First Presets, Quality Range, and Encoder Efficiency (Priority: P1)

**Goal**: Unlock CRF `0..63` with codec sweet-spot guidance, non-upscaling Lanczos scaling, VP9 multi-threading, NVENC adaptive quantization + lookahead, AV1 2-pass + optional Bitrate 2-pass, and modern AV1/HEVC presets

**Independent Test**: Run `AliHaFFMPEG.Core.Tests` covering `CommandBuilder` and `BuiltInPresets`, and verify `MainForm` Video tab presets, CRF dropdown (`0..63`), upscale prevention default, and optional 2-pass Bitrate control

### Implementation & Tests for User Story 1

- [X] T004 [US1] Extend `CommandBuilder` (`SupportsTwoPass` adding `libsvtav1` and `libaom-av1`, VP9 `-deadline good -cpu-used <0..5> -row-mt 1` without emitting `-preset`, NVENC `-spatial-aq 1 -rc-lookahead 32`, `PreventUpscale` `scale=-2:'min(H,ih)':flags=lanczos` vs legacy `scale=-2:H`, `AutoOptimal` fallback CRF, and `RecommendedCrfRange` helper) in `AliHaFFMPEG.Core/CommandBuilder.cs`
- [X] T005 [US1] Preserve all 18 existing preset keys (`Old TV / USB player` unchanged), tune speed/bit-depth defaults on `Discord / WhatsApp (small)`, `Tiny file for email (480p)`, and `Best quality archive (x265 slower)`, enable `PreventUpscale = true` on scaled size presets, add `Smallest size (AV1 10-bit + Opus)`, `Compact universal (HEVC 1080p)`, and `Auto Optimal (smallest good quality)`, and update `Describe` in `AliHaFFMPEG.Core/BuiltInPresets.cs`
- [X] T006 [US1] Add `chkPreventUpscale`, `chkTwoPass`, and updated `cmbQualityMode` (`Auto Optimal (VMAF/SSIM)`) + `cmbTargetQuality` layout rows preserving sequential `TabIndex` and `AccessibleName` inside `tlpVideoGrid` in `AliHaFFMPEG/MainForm.Designer.cs`
- [X] T007 [US1] Unlock `cmbCrf` range `63..0` with neutral annotations, wire `chkPreventUpscale` (default `true` persisted via `UiSettings.PreventUpscale`), `chkTwoPass` (enabled when `QualityMode.Bitrate` + `SupportsTwoPass`), `BuiltInPresets` binding (`ApplyPreset`/`CapturePreset`), `RunTwoPassAsync` for `Bitrate + TwoPass`, VP9 `cmbPreset` enabling, and `lblCodecInfo` CRF sweet-spot range hint in `AliHaFFMPEG/MainForm.cs`
- [X] T008 [P] [US1] Add regression unit tests for `PreventUpscale`, VP9 flags without `-preset`, NVENC AQ/lookahead, `libsvtav1` 2-pass, `RecommendedCrfRange`, and `AutoOptimal` fallback preview in `AliHaFFMPEG.Core.Tests/CommandBuilderTests.cs`
- [X] T009 [P] [US1] Update preset count/validation tests for `21` built-in presets, `AutoOptimal`/`TwoPass`/`PreventUpscale` `MyPreset` mapping, and `Describe` output in `AliHaFFMPEG.Core.Tests/BuiltInPresetsTests.cs`

**Checkpoint**: User Story 1 (`Tier 1`) delivers full compression defaults, presets, and unit tests passing independently

---

## Phase 4: User Story 3 - Automatic Optimal Quality Search (Priority: P1)

**Goal**: Enable `Auto Optimal` mode (`High ~95 VMAF`, `Balanced ~93 VMAF`, `Compact ~90 VMAF`) with `1..3` short representative sample slices, bounded CRF binary search (`<= 6` trials) using `libvmaf` with automatic `ssim` fallback, immediate stop/cancel, and clean temp cleanup

**Independent Test**: Run `QualityOptimizerTests` + `CatalogTests` headless and verify live `Auto Optimal` sample-probe conversion on a sample clip in `MainForm` / `WinFormsClickThroughTests`

### Implementation & Tests for User Story 3

- [X] T010 [P] [US3] Add `ParseFilterList` and `DetectFiltersAsync` (`ffmpeg -hide_banner -filters`) to detect `libvmaf` availability in `AliHaFFMPEG.Core/EncoderCatalog.cs`
- [X] T011 [US3] Implement `QualityOptimizer`, `OptimalProbeTrial`, and `OptimalQualityResult` (slice offset calculation for short/long/trimmed clips, codec CRF search bounds, `VMAF`/`SSIM` output parsing, reference-vs-encoded slice scoring honoring `ScaleHeight`/`PreventUpscale`, bounded `<= 6` binary search, and `finally` temp cleanup) in `AliHaFFMPEG.Core/QualityOptimizer.cs`
- [X] T012 [US3] Integrate startup/cached `libvmaf` filter check, `cmbTargetQuality` (`Balanced`, `High`, `Compact`) visibility/enabled toggling and preset serialization (`ApplyPreset`/`CapturePreset`/`BuildSettings`/`UpdateActiveSummary`), and `RunAutoOptimalAsync` orchestration with per-trial log/progress updates and `Stop` cancellation in `AliHaFFMPEG/MainForm.cs`
- [X] T013 [P] [US3] Add `ParseFilterList` unit tests in `AliHaFFMPEG.Core.Tests/CatalogTests.cs`
- [X] T014 [P] [US3] Create `AliHaFFMPEG.Core.Tests/QualityOptimizerTests.cs` covering slice offsets (trimmed, `< 15s`, `>= 15s`), codec bounds, threshold mapping, `VMAF`/`SSIM` parser variants, and cancellation cleanup

**Checkpoint**: User Stories 1 and 3 (`Tier 1 + Tier 3`) support both manual compression mastery and one-click `Auto Optimal` quality search

---

## Phase 5: User Story 2 - Source-Aware Media Analysis, Bloat Warnings, and Preprocessing Helpers (Priority: P2)

**Goal**: Surface full source stream telemetry (`FileSizeBytes`, `Fps`, `PixelFormat`, `IsHdr`, `AudioChannels`, `VideoBitrateKbps`), show non-blocking pre-encode bloat/audio-budget/10-bit HDR hints, expose `Light Denoise`, `AV1 Film Grain`, and `Stereo Downmix` quick chips on `Advanced`, and report post-encode byte savings

**Independent Test**: Run `ParserTests` and `CompatibilityAndUpdateTests` on extended `ffprobe` payloads and optimization hints, and verify live `lblMediaInfo`, `lblWarnings`, `Advanced` chips, and `lblProgress` size savings

### Implementation & Tests for User Story 2

- [X] T015 [P] [US2] Extend `MediaInfo` (`FileSizeBytes`, `VideoBitrateKbps`, `Fps`, `PixelFormat`, `ColorTransfer`, `IsHdr`, `AudioChannels`) and `MediaInfoReader` (`ffprobe` fields, `FileInfo.Length` fallback, `ParseRationalFps`, `FormatFileSize`, `FormatSavingsSummary`) in `AliHaFFMPEG.Core/MediaInfoReader.cs`
- [X] T016 [P] [US2] Add non-blocking `CompatibilityChecker.GetOptimizationHints(ConversionSettings, string, MediaInfo)` (target >= source bloat check, `TargetSizeMb` audio share > 30% or video < 180 kbps check, 8-bit `yuv420p` on 10-bit/HDR source check, `AutoOptimal` on non-video/image note) while preserving `Validate(ConversionSettings, string)` in `AliHaFFMPEG.Core/CompatibilityChecker.cs`
- [X] T017 [P] [US2] Add `SourceInfo` (`MediaInfo`) and `ResultSummary` (`string`) fields to `QueueItem` in `AliHaFFMPEG/ConversionItem.cs`
- [X] T018 [US2] Add `btnFlagDenoise` (`-vf hqdn3d=1.5:1.5:6:6`), `btnFlagFilmGrain` (`-svtav1-params film-grain=8`), and `btnFlagStereo` (`-ac 2`) quick chips with sequential `TabIndex` and `AccessibleName` inside `flpQuickFlags` in `AliHaFFMPEG/MainForm.Designer.cs`
- [X] T019 [US2] Wire extended `UpdateMediaInfoAsync` readout, live `GetOptimizationHints` rendering in `UpdateInfoLabels`, `RefreshQuickFlagChips` / click handlers for the 3 new `Advanced` chips, `QueueItem.SourceInfo` reuse in `btnConvert_Click`, and post-encode `FormatSavingsSummary` readout in `lblProgress` and logs in `AliHaFFMPEG/MainForm.cs`
- [X] T020 [P] [US2] Add regression unit tests for extended `ffprobe` parsing (`size`, `fps`, `pix_fmt`, `IsHdr`, `channels`), `FormatFileSize`, and `FormatSavingsSummary` in `AliHaFFMPEG.Core.Tests/ParserTests.cs`
- [X] T021 [P] [US2] Add unit tests for `GetOptimizationHints` (target >= source, audio starvation, HDR 8-bit loss, AutoOptimal non-video) in `AliHaFFMPEG.Core.Tests/CompatibilityAndUpdateTests.cs`

**Checkpoint**: All three compression tiers (`Tier 1 + Tier 2 + Tier 3`) operate cohesively and independently

---

## Phase 6: Polish, Live UI Verification & Documentation Synchronization

**Purpose**: Validate real WinForms UI automation (`FlaUI.UIA3`), Roslyn analyzers, contrast/accessibility rules, and synchronized repository docs

- [X] T022 Update `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs` for `21` presets, `cmbCrf` range `0..63`, `chkPreventUpscale`, `chkTwoPass`, `Auto Optimal` + `cmbTargetQuality`, 3 new `Advanced` quick chips, layout containment across window sizes (`1040x680`, `1240x710`, maximized), and a live `Auto Optimal` probe-and-encode test
- [X] T023 [P] Synchronize `README.md`, `DESIGN.md`, `docs/architecture.md`, `docs/codebase-map.md`, `docs/memory/project.md`, and `docs/CHANGELOG.md` (`## [2026-11]` entry) with zero em/en dashes
- [X] T024 Run full Release build, Roslyn analyzer spot-check (`/p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`), `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build`, and `dotnet test AliHaFFMPEG.UiTests -c Release --no-build`, verifying zero temp artifacts or regressions

---

## Dependencies & Execution Order

- **Phase 1 (T001)** -> **Phase 2 (T002, T003 in parallel)** -> blocks Phases 3, 4, and 5
- **Phase 3 (`US1`)**, **Phase 4 (`US3`)**, and **Phase 5 (`US2`)**: Pure `Core` tasks (`T004`/`T005`, `T010`/`T011`, `T015`/`T016`/`T017`) can progress in parallel before integrating `MainForm.Designer.cs` and `MainForm.cs` sequentially (`T006` -> `T007` -> `T012` -> `T018` -> `T019`)
- **Phase 6 (`T022`-`T024`)**: Runs after all story implementations pass `Core.Tests`

## Parallel Execution Examples

```text
# Parallel Core foundation (Phase 2):
T002 (ConversionSettings.cs) || T003 (MyPreset.cs)

# Parallel Core tests (Phase 3 / Phase 4 / Phase 5):
T008 (CommandBuilderTests.cs) || T009 (BuiltInPresetsTests.cs)
T013 (CatalogTests.cs) || T014 (QualityOptimizerTests.cs)
T020 (ParserTests.cs) || T021 (CompatibilityAndUpdateTests.cs)
```

## Implementation Strategy

1. Complete Phase 1 + Phase 2 DTO contracts first.
2. Implement and test `US1` (`Tier 1`: `CommandBuilder`, `BuiltInPresets`, `MainForm` CRF/scale/2-pass/presets).
3. Implement and test `US3` (`Tier 3`: `EncoderCatalog` filter detection, `QualityOptimizer`, `MainForm` `Auto Optimal` pipeline).
4. Implement and test `US2` (`Tier 2`: `MediaInfoReader`, `CompatibilityChecker.GetOptimizationHints`, `Advanced` quick chips, savings summary).
5. Finish with `AliHaFFMPEG.UiTests` (`FlaUI.UIA3`), Roslyn analyzers, documentation sync, and clean final verification.
