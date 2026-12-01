# Tasks: High-Performance Encoding Pipeline and Hardware Optimization

**Input**: Design documents from `specs/008-high-performance-pipeline/`
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/pipeline-contracts.md`, `quickstart.md`

**Tests**: Paired `AliHaFFMPEG.Core.Tests` and `AliHaFFMPEG.UiTests` (`FlaUI.UIA3`) regression tests are included per `.specify/memory/constitution.md` Principle VIII and `quickstart.md` validation scenarios.

**Organization**: Tasks are organized by User Story (`US1`..`US8`) across the four delivery phases in `spec.md` so each phase and user story can be implemented and validated independently.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: Maps task to a User Story from `spec.md` (`[US1]` through `[US8]`)
- All paths are relative to repository root `D:\projects\AliHaFFMPEG`

---

## Phase 1: Setup (Baseline Verification)

**Purpose**: Confirm clean baseline build and test execution before starting Phase 1 changes.

- [X] T001 Verify clean baseline build with Roslyn analyzers (`dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`) and passing `AliHaFFMPEG.Core.Tests` and `AliHaFFMPEG.UiTests` suites (`AliHaFFMPEG.sln`)

---

## Phase 2: Foundational (Additive Models, Capability Container & Settings Contracts)

**Purpose**: Establish shared backward-compatible enums, `ConversionSettings`, `MyPreset`, `EncoderCapabilities`, and `UiSettings` schemas required across User Stories 1 through 8.

**CRITICAL**: Preserve 100% backward compatibility for existing `presets.json`, `settings.json`, and callers omitting optional parameters.

- [X] T002 [P] Add `WorkerConcurrencyMode` (`Auto = 0`, `One = 1`, `Two = 2`, `Three = 3`, `Four = 4`), `HardwarePipelineMode` (`Auto = 0`, `ForceCpu = 1`), and `HdrHandlingMode` (`Auto = 0`, `DisableToneMapping = 1`) enums plus additive defaulted properties (`HardwarePipeline = HardwarePipelineMode.Auto`, `HdrMode = HdrHandlingMode.Auto`, `TwoPassLoudnorm = false`, `ChunkedParallel = false`) in `AliHaFFMPEG.Core/ConversionSettings.cs`
- [X] T003 [P] Add additive nullable persistence properties (`string HardwarePipeline`, `string HdrMode`, `bool? TwoPassLoudnorm`, `bool? ChunkedParallel`) preserving existing `presets.json` deserialization defaults in `AliHaFFMPEG.Core/MyPreset.cs`
- [X] T004 [P] Add immutable `EncoderCapabilities` model (`AvailableEncoders`, `AvailableFilters`, `AvailableHwAccels`, `WorkingHardwareEncoders`, `SupportsVmafThreads`) and filter/hwaccel discovery helpers (`libvmaf`, `scale_cuda`, `scale_qsv`, `vpp_amf`, `zscale`, `tonemap`, `libplacebo`, `loudnorm`, `cuda`, `qsv`, `d3d11va`, `amf`) in `AliHaFFMPEG.Core/EncoderCatalog.cs`
- [X] T005 [P] Add additive nullable `UiSettings` persistence fields (`WorkerConcurrency` default `"Auto"`, `HardwarePipeline` default `"Auto"`, `HdrMode` default `"Auto"`, `bool? KeepOriginalIfLarger` default `false`, `bool? ChunkedParallel` default `false`) in `AliHaFFMPEG/MainForm.cs`

**Checkpoint**: Foundation models compile with zero warnings and existing `AliHaFFMPEG.Core.Tests` + `AliHaFFMPEG.UiTests` pass unchanged.

---

## Phase 3: User Story 1 - Parallel Queue Execution and Fast Media Intake (Priority: P1, Roadmap Phase 1)

**Goal**: Execute multi-file batch queues across bounded concurrent workers (`Auto` workload-aware slots + GPU session-limit step-down/retry) with isolated per-item progress/logs, clean multi-worker cancellation, and parallel `ffprobe` queue intake.

**Independent Test**: Queue 4 synthetic 1080p clips, set `Workers = 2` (or `Auto`), run Convert, verify simultaneous conversion with isolated per-item log files and clean `Stop` cancellation leaving zero orphaned `ffmpeg.exe` processes; queue 20+ items and verify concurrent metadata population.

### Tests for User Story 1

- [X] T006 [P] [US1] Add unit tests for `CommandBuilder.ResolveAutoConcurrency` (`1-2` for heavy software codecs using `logicalCores >= 12 ? 2 : 1`, `2-3` for hardware/copy, clamped `1..3`) and `CommandBuilder.IsGpuSessionLimitError` stderr patterns in `AliHaFFMPEG.Core.Tests/CommandBuilderTests.cs`
- [X] T007 [P] [US1] Add live `FlaUI.UIA3` tests for `cmbWorkerConcurrency` settings persistence, `tabGeneral` containment at `1040x680`, concurrent batch conversion with per-item log isolation, and clean multi-worker `Stop` cancellation leaving zero orphaned `ffmpeg.exe` processes in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`

### Implementation for User Story 1

- [X] T008 [P] [US1] Implement `CommandBuilder.ResolveAutoConcurrency(IReadOnlyList<ConversionSettings> itemSettingsList, int logicalCores)` and `CommandBuilder.IsGpuSessionLimitError(string stderr)` using explicit `StringComparison` in `AliHaFFMPEG.Core/CommandBuilder.cs`
- [X] T009 [P] [US1] Move single-run execution state onto `QueueItem` (`ActiveProcess`, `StopSignal`, `LastOutputSeconds`, `LastSpeed`, `CurrentPass`, `TotalPasses`, `WorkerErrorTail`, `LogLines`, `ResultSummary`, `IsRetryingAfterFallback`) with thread-safe locking in `AliHaFFMPEG/ConversionItem.cs`
- [X] T010 [US1] Add `cmbWorkerConcurrency` (`Items = ["Auto", "1", "2", "3", "4"]`, `AccessibleName = "Concurrent conversion workers"`) and paired `lblWorkerConcurrency` to `tlpGeneralGrid` row 2 (cols 0,1) with sequential `TabIndex`, Dark Studio theme, and OS `HighContrast` styling in `AliHaFFMPEG/MainForm.Designer.cs` and `AliHaFFMPEG/MainForm.cs`
- [X] T011 [US1] Refactor `btnConvert_Click` and `RequestStop` to schedule conversions through a `SemaphoreSlim` worker pool, isolate per-item UI/file logs under `MainForm.PresetsDir\logs`, aggregate overall batch progress/ETA, cancel all active worker processes cleanly, and automatically step down GPU concurrency + retry once on `IsGpuSessionLimitError` in `AliHaFFMPEG/MainForm.cs`
- [X] T012 [US1] Parallelize `RunQueueProbeLoopAsync` queue metadata inspection with `SemaphoreSlim(4, 4)` and `IsDisposed || Disposing` marshaled UI updates in `AliHaFFMPEG/MainForm.cs`

**Checkpoint**: User Story 1 completes Roadmap Phase 1 queue/intake parallelism independently with zero log interleaving or process leaks.

---

## Phase 4: User Story 2 - Accelerated Smart Analysis and Auto Optimal Probing (Priority: P1, Roadmap Phase 1)

**Goal**: Accelerate Smart Analysis and `Auto Optimal` probing >= 2.5x via concurrent slice extraction, overlapped encode + async perceptual scoring lanes, fast reference slice encoding, target-resolution pre-matching, and multi-threaded/subsampled `libvmaf`.

**Independent Test**: Run `Smart Analysis` (`Quick` and `Balanced`) and `Auto Optimal` on test videos, confirm wall-clock speedup, identical Pareto winner ranking, `n_threads`/`n_subsample` args, and zero leftover temp directories on cancel.

### Tests for User Story 2

- [X] T013 [P] [US2] Add unit tests for `QualityOptimizer.BuildMetricCompareArgs` optional overload (`n_threads`, `n_subsample=3` Quick / `2` Balanced / `1` Thorough, `skipScale2Ref = true` omitting `scale2ref`) while verifying existing 3-argument signature stays unchanged in `AliHaFFMPEG.Core.Tests/QualityOptimizerTests.cs`
- [X] T014 [P] [US2] Add unit/integration tests verifying parallel reference slice extraction, overlapped encode + scoring lanes, and clean cancellation temp cleanup in `AliHaFFMPEG.Core.Tests/QualityOptimizerTests.cs`

### Implementation for User Story 2

- [X] T015 [US2] Add `QualityOptimizer.BuildMetricCompareArgs(string encodedSlicePath, string referenceSlicePath, bool useVmaf, int? vmafThreads = null, int? vmafSubsample = null, bool skipScale2Ref = false)` overload emitting `libvmaf=n_threads=<N>:n_subsample=<M>` safely (`CultureInfo.InvariantCulture`) while preserving the 3-argument overload in `AliHaFFMPEG.Core/QualityOptimizer.cs`
- [X] T016 [US2] Upgrade `FindOptimalCrfAsync` and `AnalyzeBatchOptionsAsync` to extract reference slices concurrently (`Task.WhenAll`), pre-scale target-resolution reference slices once, use lightweight fast intermediate reference codec (`utvideo`/`ffvhuff` fallback), overlap uncontested `Stopwatch`-timed slice encoding with async `SemaphoreSlim(2)` metric scoring, and guarantee temp cleanup in `finally` in `AliHaFFMPEG.Core/QualityOptimizer.cs`
- [X] T017 [US2] Pass `EncoderCapabilities.SupportsVmafThreads` and depth thread/subsample configuration from `MainForm` into `QualityOptimizer` and verify live progress reporting in `AliHaFFMPEG/MainForm.cs` and `AliHaFFMPEG/SmartAnalysisForm.cs`

**Checkpoint**: User Stories 1 and 2 (full Roadmap Phase 1) pass Core + UI + benchmark validation.

---

## Phase 5: User Story 3 - Zero-Copy Hardware Decode, Scale, and Encode Pipeline (Priority: P1, Roadmap Phase 2)

**Goal**: Keep hardware-encoded video frames end-to-end in VRAM (`-hwaccel` + `scale_cuda` / `scale_qsv` / `vpp_amf`) when filters allow, offer a CPU-decode override, and automatically retry once on CPU decode if GPU decoding fails at runtime.

**Independent Test**: Verify generated args emit `-hwaccel` + GPU scale filters when `EncoderCapabilities` confirms support, omit GPU decode/scale for CPU `-vf` filters or `ForceCpu`, preserve legacy null-capabilities test outputs, and recover via single CPU retry on simulated GPU decode failure.

### Tests for User Story 3

- [X] T018 [P] [US3] Add unit tests verifying `CommandBuilder.BuildArguments` with `EncoderCapabilities` emits `-hwaccel cuda -hwaccel_output_format cuda` + `scale_cuda`, `-hwaccel qsv -hwaccel_output_format qsv` + `scale_qsv`, and `-hwaccel d3d11va -hwaccel_output_format d3d11` + `vpp_amf` (never `scale_amf`), falls back to CPU decode/scale for incompatible CPU filters or `ForceCpu`, and preserves legacy `capabilities == null` outputs in `AliHaFFMPEG.Core.Tests/CommandBuilderTests.cs` and `AliHaFFMPEG.Core.Tests/MoreCommandBuilderTests.cs`
- [X] T019 [P] [US3] Add `CompatibilityChecker` tests covering CPU-filter fallback warnings under GPU hardware pipeline in `AliHaFFMPEG.Core.Tests/CompatibilityAndUpdateTests.cs`
- [X] T020 [P] [US3] Add `FlaUI.UIA3` UI test verifying `cmbHwPipeline` (`Auto (GPU decode when possible)` / `CPU decode only`), `settings.json` persistence, and `tabGeneral` containment in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`

### Implementation for User Story 3

- [X] T021 [US3] Probe and cache `EncoderCapabilities` (`ffmpeg -filters`, `ffmpeg -hwaccels`, `ffmpeg -h filter=libvmaf`, working GPU list) during `RefreshEncodersAsync` in `AliHaFFMPEG.Core/EncoderCatalog.cs` and `AliHaFFMPEG/MainForm.cs`
- [X] T022 [US3] Extend `CommandBuilder.BuildArguments` with backward-compatible optional `EncoderCapabilities capabilities = null` parameter (preserving exact output when `capabilities == null`) to inject zero-copy `-hwaccel` / `-hwaccel_output_format` and `scale_cuda` / `scale_qsv` / `vpp_amf` when GPU-compatible or fall back to CPU decode/scale on `ForceCpu`/incompatible filters in `AliHaFFMPEG.Core/CommandBuilder.cs`
- [X] T023 [US3] Add GPU pipeline filter compatibility diagnostics in `AliHaFFMPEG.Core/CompatibilityChecker.cs`
- [X] T024 [US3] Add `cmbHwPipeline` (`Items = ["Auto (GPU decode when possible)", "CPU decode only"]`, `AccessibleName = "Hardware acceleration pipeline"`) and `lblHwPipeline` to `tlpGeneralGrid` row 2 (cols 2,3) and add single automatic CPU-decode fallback retry guarded by `QueueItem.IsRetryingAfterFallback` on runtime GPU decode failure in `AliHaFFMPEG/MainForm.Designer.cs` and `AliHaFFMPEG/MainForm.cs`

**Checkpoint**: User Story 3 delivers zero-copy VRAM pipeline with deterministic CPU fallback and preserves all legacy unit test contracts.

---

## Phase 6: User Story 4 - Upgraded Hardware Rate Control, Multipass, and Lookahead (Priority: P1, Roadmap Phase 2)

**Goal**: Upgrade GPU encoder rate control (`NVENC -rc vbr -multipass fullres`, `AMF -rc qvbr -qvbr_quality_level -quality -preanalysis 1`, `QSV -extbrc 1 -look_ahead_depth 40` with codec-safe `-look_ahead`) while honoring `ExtraArgs` overrides.

**Independent Test**: Verify exact emitted flags across NVIDIA, AMD, and Intel encoders in Core unit tests, verify `hevc_qsv`/`av1_qsv` omit unsupported `-look_ahead 1`, and verify `ExtraArgs` always override defaults.

### Tests for User Story 4

- [X] T025 [P] [US4] Add unit tests verifying NVENC `-rc vbr -multipass fullres` (`Bitrate`/`TargetSizeMb`), AMF `-rc qvbr -qvbr_quality_level <N> -quality <speed|balanced|high_quality> -preanalysis 1` (`-vbaq 1` on `h264_amf`/`hevc_amf`, `-pa_paq_mode 1` on `av1_amf`), `h264_qsv` `-look_ahead 1 -look_ahead_depth 40 -extbrc 1 -adaptive_i 1 -adaptive_b 1`, `hevc_qsv`/`av1_qsv` omitting `-look_ahead 1`, and `ExtraArgs` override preservation in `AliHaFFMPEG.Core.Tests/MoreCommandBuilderTests.cs`

### Implementation for User Story 4

- [X] T026 [US4] Update `SupportsEncoderPreset` and rate-control/lookahead emission in `AliHaFFMPEG.Core/CommandBuilder.cs` for `*_nvenc`, `*_amf` (`qvbr` + `quality` + `preanalysis` + codec-specific `vbaq`/`pa_paq_mode` gated via capabilities with `cqp` fallback), and `*_qsv` (`h264_qsv` vs `hevc_qsv`/`av1_qsv`) while honoring `HasExtraFlag` overrides
- [X] T027 [US4] Align GPU Smart Analysis candidate presets/parameters in `AliHaFFMPEG.Core/QualityOptimizer.cs` and wire `EncoderCapabilities` into `MainForm` command construction in `AliHaFFMPEG/MainForm.cs`

**Checkpoint**: User Stories 3 and 4 (full Roadmap Phase 2) pass Core + UI validation with verified hardware flags.

---

## Phase 7: User Story 5 - HDR Metadata Preservation and Automatic SDR Tone-Mapping (Priority: P2, Roadmap Phase 3)

**Goal**: Preserve 10-bit pixel formats and BT.2020/PQ/HLG metadata on 10-bit HEVC/AV1 outputs, and automatically apply `zscale`/`tonemap=hable` HDR-to-SDR conversion on 8-bit SDR outputs unless explicitly disabled.

**Independent Test**: Verify `MediaInfoReader` parses `ColorPrimaries`/`ColorSpace`; verify 10-bit HEVC output preserves `smpte2084`/`bt2020`; convert an HDR10 synthetic clip to 8-bit H.264 and confirm output color transfer is `bt709`.

### Tests for User Story 5

- [X] T028 [P] [US5] Add `MediaInfoReader` parser unit tests for `ColorPrimaries` (`bt2020`, `bt709`), `ColorSpace` (`bt2020nc`, `bt709`), `ColorTransfer` (`smpte2084`, `arib-std-b67`), and `IsHdr` in `AliHaFFMPEG.Core.Tests/ParserTests.cs`
- [X] T029 [P] [US5] Add `CommandBuilder` and `CompatibilityChecker` tests verifying 10-bit HDR metadata tagging, 8-bit SDR `zscale`/`tonemap=hable` insertion when `HdrMode == HdrHandlingMode.Auto`, suppression when `HdrHandlingMode.DisableToneMapping`, and warning when `zscale`/`tonemap` filters are missing in `AliHaFFMPEG.Core.Tests/CommandBuilderTests.cs` and `AliHaFFMPEG.Core.Tests/CompatibilityAndUpdateTests.cs`
- [X] T030 [P] [US5] Add live `ffmpeg` integration test converting an HDR10 clip to 8-bit H.264 SDR (`bt709`) and 10-bit HEVC (`smpte2084`) via `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`

### Implementation for User Story 5

- [X] T031 [US5] Parse `color_primaries` (`ColorPrimaries`) and `color_space` (`ColorSpace`) in `MediaInfoReader` in `AliHaFFMPEG.Core/MediaInfoReader.cs`
- [X] T032 [US5] Implement 10-bit HDR pixel format/metadata passthrough (`-color_primaries`, `-color_trc`, `-colorspace`) and 8-bit SDR `zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv,format=yuv420p` injection (forcing CPU decode) in `AliHaFFMPEG.Core/CommandBuilder.cs`, plus missing-filter warnings in `AliHaFFMPEG.Core/CompatibilityChecker.cs`
- [X] T033 [US5] Add `chkHdrToneMap` (`AccessibleName = "Auto tone-map HDR when converting to 8-bit SDR"`, default `true`) in `tlpGeneralGrid` row 3 (cols 0,1) wired to `UiSettings.HdrMode` and `MyPreset.HdrMode` in `AliHaFFMPEG/MainForm.Designer.cs` and `AliHaFFMPEG/MainForm.cs`

**Checkpoint**: User Story 5 preserves HDR fidelity and prevents washed-out SDR conversions.

---

## Phase 8: User Story 6 - Perceptual 10-Bit Defaults, Keep-Original Bloat Guard, and Two-Pass Loudness (Priority: P2, Roadmap Phase 3)

**Goal**: Enable 10-bit perceptual defaults in compression presets and `Balanced` Smart Analysis, provide an opt-in staged `Keep original if larger` bloat guard, and upgrade EBU R128 loudness normalization to measured two-pass linear filtering.

**Independent Test**: Enable `Keep original if larger` on an already tiny video at low CRF and confirm staged output is discarded cleanly and marked `KeptOriginal`; verify `ParseLoudnormJson` + two-pass `loudnorm` execution and 10-bit `Balanced` Smart Analysis candidates.

### Tests for User Story 6

- [X] T034 [P] [US6] Add `BuiltInPresets` and `QualityOptimizer` unit tests verifying 10-bit HEVC/AV1 compression defaults (`yuv420p10le`, `-svtav1-params tune=0:scd=1` + safe `film-grain` merging), untouched legacy 8-bit compatibility presets (`Old TV / USB player`), and 10-bit candidates in `Balanced` depth in `AliHaFFMPEG.Core.Tests/BuiltInPresetsTests.cs` and `AliHaFFMPEG.Core.Tests/QualityOptimizerTests.cs`
- [X] T035 [P] [US6] Add `CommandBuilder.ParseLoudnormJson` unit tests (valid JSON, partial/malformed JSON fallback) and pass-1/pass-2 `loudnorm` argument builder tests in `AliHaFFMPEG.Core.Tests/ParserTests.cs` and `AliHaFFMPEG.Core.Tests/CommandBuilderTests.cs`
- [X] T036 [P] [US6] Add live `FlaUI.UIA3` UI test verifying `chkKeepOriginalIfLarger` (`KeptOriginal` status, `.aliha_tmp` cleanup, bypass on trim/audio/GIF), `chkTwoPassLoudnorm` persistence, and `tlpGeneralGrid`/`tlpAudioGrid` containment in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`

### Implementation for User Story 6

- [X] T037 [P] [US6] Upgrade compression presets (`Compact universal`, `Half the size`, AV1 presets) to `yuv420p10le` and `-svtav1-params tune=0:scd=1` while preserving legacy 8-bit compatibility presets in `AliHaFFMPEG.Core/BuiltInPresets.cs`, and safely merge `-svtav1-params` options in `AliHaFFMPEG.Core/CommandBuilder.cs`
- [X] T038 [P] [US6] Include 10-bit HEVC/SVT-AV1 candidates in `Balanced` Smart Analysis depth in `AliHaFFMPEG.Core/QualityOptimizer.cs`
- [X] T039 [P] [US6] Add `LoudnormStats` DTO, `CommandBuilder.ParseLoudnormJson(string output)` (`CultureInfo.InvariantCulture`), and pass-1 (`print_format=json`) / pass-2 (`measured_I`/`measured_TP`/`measured_LRA`/`measured_thresh`/`offset`/`linear=true`) `loudnorm` helpers in `AliHaFFMPEG.Core/CommandBuilder.cs`
- [X] T040 [P] [US6] Add `QueueStatus.KeptOriginal` enum value with explicit non-color-only `"Kept original..."` status formatting in `AliHaFFMPEG/ConversionItem.cs`
- [X] T041 [US6] Add `chkKeepOriginalIfLarger` (`AccessibleName = "Keep original file if converted output is larger"`, default `false`) in `tlpGeneralGrid` row 3 (cols 2,3) and `chkTwoPassLoudnorm` (`AccessibleName = "Two-pass loudness normalization"`, default `false`) in `tlpAudioGrid` row 1 in `AliHaFFMPEG/MainForm.Designer.cs` and `AliHaFFMPEG/MainForm.cs`
- [X] T042 [US6] Implement staged `.aliha_tmp.<ext>` bloat-guard evaluation (bypassed for trim, audio-only, GIF, or `copy`; deleting larger staged files, copying/stream-copying original only if destination/container differs, else marking `KeptOriginal`) and two-pass `loudnorm` pass-1 measurement + single-pass fallback in `AliHaFFMPEG/MainForm.cs`

**Checkpoint**: User Story 6 delivers 10-bit compression defaults, safe bloat guard, and accurate two-pass loudness.

---

## Phase 9: User Story 7 - Next-Gen VVC Software Codec and Windows Media Foundation Fallback (Priority: P3, Roadmap Phase 3)

**Goal**: Discover and safely configure `libvvenc` (VVC / H.266) and Windows Media Foundation hardware encoders (`h264_mf`, `hevc_mf`, `av1_mf`) when available in the user's FFmpeg build.

**Independent Test**: Verify `EncoderCatalog` discovery/labels and `CommandBuilder` / `CompatibilityChecker` flag emission and container checks for `libvvenc` and `*_mf` encoders.

### Tests for User Story 7

- [X] T043 [P] [US7] Add unit tests for `EncoderCatalog` (`libvvenc`, `h264_mf`, `hevc_mf`, `av1_mf`), `CommandBuilder` (`libvvenc` `-qp` / `-qpa 1` / `faster..slower` presets; `*_mf` `-rate_control u_vbr -quality -hw_encoding true`, x264-only flag suppression), and `CompatibilityChecker` container checks in `AliHaFFMPEG.Core.Tests/CatalogTests.cs`, `AliHaFFMPEG.Core.Tests/MoreCommandBuilderTests.cs`, and `AliHaFFMPEG.Core.Tests/CompatibilityAndUpdateTests.cs`

### Implementation for User Story 7

- [X] T044 [P] [US7] Register `libvvenc` in `EncoderCatalog.PreferredVideo` and `h264_mf`, `hevc_mf`, `av1_mf` in `EncoderCatalog.HardwareEncoderNames` / `ProbeWorkingHardwareEncodersAsync` with descriptive labels in `AliHaFFMPEG.Core/EncoderCatalog.cs`
- [X] T045 [US7] Implement `libvvenc` and `*_mf` preset/quality flag mapping and container compatibility rules in `AliHaFFMPEG.Core/CommandBuilder.cs`, `AliHaFFMPEG.Core/CompatibilityChecker.cs`, and `AliHaFFMPEG.Core/ContainerCatalog.cs`

**Checkpoint**: All Roadmap Phase 3 user stories (US5, US6, US7) pass Core + UI validation.

---

## Phase 10: User Story 8 - Scene/Keyframe-Aligned Chunked Parallel Encoding and Persistent Queue Resume (Priority: P3, Roadmap Phase 4)

**Goal**: Saturate high-core CPUs on single long software encodes via keyframe-aligned parallel segment encoding + lossless audio/subtitle concat, and persist pending queues and chunk checkpoints atomically across restarts with `Restore` / `Discard` recovery.

**Independent Test**: Enable `ChunkedParallel` on a `>= 60s` multi-GOP clip with `libx265`, verify playback sync (`ffprobe` A/V duration diff `< 50ms`) and zero leftover `aliha_chunks_*` folders; stop mid-batch, restart app, test both `Restore` (no duplicate chunk re-encoding) and `Discard` (deletes `queue-state.json` + temp chunks).

### Tests for User Story 8

- [X] T046 [P] [US8] Add unit tests for `CommandBuilder.CanUseChunkedEncoding` (duration `>= 60s`, eligible software codec, single-pass, no stateful filters, keyframe count `>= 4`), keyframe-probe / segment / concat argument builders, and `queue-state.json` manifest round-trip / corrupt tolerance in `AliHaFFMPEG.Core.Tests/CommandBuilderTests.cs` and `AliHaFFMPEG.Core.Tests/SecurityValidatorTests.cs`
- [X] T047 [P] [US8] Add live `FlaUI.UIA3` + `ffmpeg` tests for `chkChunkedParallel` conversion (`< 50ms` A/V sync, clean chunk folder removal) and restart recovery (`Restore` missing-file handling + `Discard` temp cleanup under isolated `ALIHA_DATA_DIR`) in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`

### Implementation for User Story 8

- [X] T048 [P] [US8] Implement `CommandBuilder.CanUseChunkedEncoding`, `ffprobe` keyframe timestamp parsing (`MediaInfoReader`), segment split args (`-f segment -c:v copy -an -sn`), per-chunk encode args, and final audio/subtitle remux `concat` args (`-f concat -safe 0`) in `AliHaFFMPEG.Core/CommandBuilder.cs` and `AliHaFFMPEG.Core/MediaInfoReader.cs`
- [X] T049 [P] [US8] Extend `QueueItem` (`ChunkWorkDir`, `CompletedChunkCount`, `TotalChunkCount`) and add `QueueRecoveryManifest`, `QueueRecoveryItem`, and `ChunkCheckpointState` serialization models (`version: 1`, `updatedUtc`, `chunkTempDirs`, `items`) in `AliHaFFMPEG/ConversionItem.cs`
- [X] T050 [US8] Add `chkChunkedParallel` (`AccessibleName = "Chunked parallel encoding for long videos"`, default `false`) in `tlpGeneralGrid` row 4 (cols 0,1) and wire pre-flight eligibility fallback + keyframe-segment -> worker pool -> concat execution into `MainForm` in `AliHaFFMPEG/MainForm.Designer.cs` and `AliHaFFMPEG/MainForm.cs`
- [X] T051 [US8] Implement atomic `queue-state.json` persistence in `MainForm.PresetsDir` via `AppUpdater.WriteFileAtomically`, silent clear for finished-only manifests, startup `Restore` / `Discard` prompt (marking missing restored sources `"Source file missing"` without crashing), and recursive `aliha_chunks_*` cleanup on `Discard` or `Clear Queue` in `AliHaFFMPEG/MainForm.cs`

**Checkpoint**: User Story 8 (Roadmap Phase 4) delivers safe single-file CPU scaling and crash/restart recovery.

---

## Phase 11: Polish & Cross-Cutting Concerns

**Purpose**: Documentation sync, accessibility/contrast compliance, static analysis, and final verification across all phases.

- [X] T052 [P] Synchronize `README.md`, `DESIGN.md`, `AGENTS.md`, `docs/architecture.md`, `docs/codebase-map.md`, `docs/CHANGELOG.md` (`## [2026-11]`), and `docs/memory/` with delivered Phase 1-4 behavior using zero em/en dashes
- [X] T053 [P] Verify WCAG AA (`>= 4.5:1`) contrast, High Contrast fallback, sequential `TabIndex`, and UIA3 `AccessibleName` coverage across all added controls in `AliHaFFMPEG` and `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`
- [X] T054 Run full validation suite (`dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`, `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build`, `dotnet test AliHaFFMPEG.UiTests -c Release --no-build`), verify `0` warnings and `0` temp/build artifacts in `git status` (`AliHaFFMPEG.sln`)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies - verify clean baseline first (`T001`).
- **Foundational (Phase 2)**: Depends on `T001` - blocks all user stories (`T002`..`T005` run in parallel).
- **Roadmap Phase 1 (`US1` + `US2`)**: Start after Phase 2 (`T002`..`T005`). `US2` (`QualityOptimizer`) can proceed in parallel with `US1` (`MainForm` worker pool) until `T017` wires `EncoderCapabilities` into `MainForm`.
- **Roadmap Phase 2 (`US3` + `US4`)**: Start after Phase 2; integrates smoothly onto `US1`'s per-item `MainForm` worker loop (`T011`). `US4` (`T025`..`T027`) builds on `EncoderCapabilities` (`T021`) and `CommandBuilder` (`T022`).
- **Roadmap Phase 3 (`US5`, `US6`, `US7`)**: `US5` (HDR), `US6` (10-bit/Bloat/Loudnorm), and `US7` (`libvvenc`/`*_mf`) are independent of each other after Phase 2 + `US3` `EncoderCapabilities` (`T021`) and can run in parallel.
- **Roadmap Phase 4 (`US8`)**: Depends on `US1` worker pool (`T011`) and `Foundational` models (`T002`, `T005`).
- **Polish (Phase 11)**: Runs after selected phases complete.

### Parallel Opportunities

- **Within Phase 2**: `T002`, `T003`, `T004`, `T005` modify independent files (`ConversionSettings.cs`, `MyPreset.cs`, `EncoderCatalog.cs`, `MainForm.cs`) and can execute together.
- **Within US1**: `T006`, `T007`, `T008`, `T009` touch four separate files (`CommandBuilderTests.cs`, `WinFormsClickThroughTests.cs`, `CommandBuilder.cs`, `ConversionItem.cs`).
- **Within Roadmap Phase 3**: Core tasks `T031` (`MediaInfoReader.cs`), `T037` (`BuiltInPresets.cs`), `T038` (`QualityOptimizer.cs`), `T040` (`ConversionItem.cs`), `T044` (`EncoderCatalog.cs`) can proceed in parallel without file collisions.

---

## Implementation Strategy

### Phased Delivery (Matching Spec Roadmap)

1. **MVP / Roadmap Phase 1 (`Phase 1` + `Phase 2` + `US1` + `US2`)**: Delivers immediate `1.8x-4x` batch throughput, `2.5x+` queue intake speed, and `2.5x+` Smart Analysis speedup. Stop and validate `Core.Tests` + `UiTests` + benchmark timings.
2. **Roadmap Phase 2 (`US3` + `US4`)**: Delivers zero-copy VRAM GPU decode/scale and upgraded NVENC/AMF/QSV rate control. Stop and validate hardware/CPU fallback + `Core.Tests` + `UiTests`.
3. **Roadmap Phase 3 (`US5` + `US6` + `US7`)**: Delivers HDR preservation/tone-mapping, 10-bit defaults, Keep-Original bloat guard, two-pass EBU R128 loudness, and `libvvenc`/`*_mf`. Stop and validate.
4. **Roadmap Phase 4 (`US8` + `Polish`)**: Delivers single-file chunked parallelism and `queue-state.json` restart recovery, followed by doc sync and full analyzer/test verification.
