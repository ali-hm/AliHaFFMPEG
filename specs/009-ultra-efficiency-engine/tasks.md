---

description: "Executable task list for Ultra-Efficiency Encoding Engine (009-ultra-efficiency-engine)"
---

# Tasks: Ultra-Efficiency Encoding Engine and Throughput Optimization

**Input**: Design documents from `specs/009-ultra-efficiency-engine/`  
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/engine-contracts.md`, `quickstart.md`

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: Maps task to spec user story (`US1`..`US10`)
- Exact repository file paths are cited in every task.

---

## Phase 0: Setup & Foundational Models (Blocking Prerequisites)

**Purpose**: Establish shared additive enums, settings/preset DTOs, extended media metadata, and capability probes used across Phases 1 through 6.

- [X] T001 Add additive enums (`GpuQualityProfile`, `PerceptualMetricMode`, `Mp4FastStartMode`, `ChunkingMode`, `TurboGpuBackendMode`) and backward-compatible properties (synchronizing `ChunkedParallel` with `ChunkingMode`) in `AliHaFFMPEG.Core/ConversionSettings.cs`
- [X] T002 [P] Add nullable backward-compatible preset properties (`GpuQuality`, `GpuSplitEncode`, `GpuDeinterlace`, `PerceptualHevc`, `Av1FastDecode`, `Mp4FastStart`, `ChunkingMode`, `PerceptualMetric`) in `AliHaFFMPEG.Core/MyPreset.cs`
- [X] T003 [P] Extend `MediaInfo` and `MediaInfoReader.ParseMediaInfoJson` / `GetMediaInfoAsync` to capture `AudioSampleRate`, `HasHdrMasteringMetadata` (`side_data_list`), and `ContainerFormatName` in `AliHaFFMPEG.Core/MediaInfoReader.cs`
- [X] T004 [P] Extend `EncoderCapabilities` and `EncoderCatalog` to probe `SupportsXpsnr`, `SupportsLibPlacebo`, `SupportsScdetVulkan`, and Vulkan/D3D12 hardware encoders (`h264_vulkan`, `hevc_vulkan`, `av1_vulkan`, `h264_d3d12va`, `hevc_d3d12va`, `av1_d3d12va`) in `AliHaFFMPEG.Core/EncoderCatalog.cs`

**Checkpoint**: Shared models and probes compile cleanly with zero breaking changes to existing callers.

---

## Roadmap Phase 1: OS Scheduler, Thread Budgeting & GPU Surface Throughput

### User Story 1 - Full-Speed Hybrid CPU Scheduling and Opt-In Background Mode (Priority: P1)

**Goal**: Eliminate Windows 11 hybrid-core EcoQoS throttling by defaulting workers to `Normal` priority with EcoQoS disabled, while providing an opt-in persisted Background / Low Heat toggle.  
**Independent Test**: Verify `ProcessRunner.ApplyExecutionScheduling` applies `Normal` + EcoQoS opt-out by default and `BelowNormal` when Background Mode is enabled; verify UI checkbox persists across restarts in `settings.json`.

- [X] T005 [P] [US1] Add unit tests for `ProcessRunner.ApplyExecutionScheduling` (normal default, background toggle, null/exited process safety) in `AliHaFFMPEG.Core.Tests/SecurityValidatorTests.cs`
- [X] T006 [US1] Implement `ProcessRunner.ApplyExecutionScheduling(Process, bool backgroundMode)` with Windows 11+ `SetProcessInformation(ProcessPowerThrottling)` P/Invoke and apply it to `CaptureCoreAsync` in `AliHaFFMPEG.Core/ProcessRunner.cs`
- [X] T007 [US1] Add persisted `BackgroundMode` toggle (`chkBackgroundMode`) in `AliHaFFMPEG/MainForm.Designer.cs` and wire `ProcessRunner.ApplyExecutionScheduling` in `RunFfmpegForItemAsync` / `RunChunkSegmentFfmpegAsync` / `UiSettings` in `AliHaFFMPEG/MainForm.cs`

### User Story 2 - Automatic Per-Worker Thread and Filter Budgeting (Priority: P1)

**Goal**: Prevent multi-worker CPU thread oversubscription across concurrent file and chunk workers (`libsvtav1` `lp`, `libx265` `pools`/`frame-threads`, `libx264` `-threads`, `-filter_threads`) while respecting explicit user overrides.  
**Independent Test**: Verify generated args for 1, 2, and 4 workers across `libsvtav1`, `libx265`, `libx264`, `libvpx-vp9`, and `libvvenc` plus user-override preservation.

- [X] T008 [P] [US2] Add unit tests for per-worker thread/pool/filter budgeting and user `ExtraArgs` override preservation in `AliHaFFMPEG.Core.Tests/CommandBuilderTests.cs`
- [X] T009 [US2] Implement `MergeX265Params` and worker-aware thread/pool/`-filter_threads` budgeting (`concurrentWorkers`, `logicalCores`) in `AliHaFFMPEG.Core/CommandBuilder.cs`
- [X] T010 [US2] Pass active worker count (`_activeBatchMaxWorkers` / `chunkWorkers`) into `CommandBuilder.BuildArguments` and `BuildChunkEncodeArguments` calls in `AliHaFFMPEG/MainForm.cs`

### User Story 3 - GPU Buffer Sizing, Next-Gen Hardware Tuning & Zero-Copy 10-Bit Pipeline (Priority: P1)

**Goal**: Prevent GPU lookahead clipping and muxer stalls via `-extra_hw_frames` and output `-thread_queue_size`, keep 10-bit GPU pipelines zero-copy (`p010le` / `-highbitdepth 1`), and expose selectable NVENC UHQ / temporal filtering / multi-engine split encoding with automatic conservative retry.  
**Independent Test**: Verify GPU pipeline flags (`-extra_hw_frames`, `-thread_queue_size`, `scale_cuda=format=p010le`, `-tune uhq`, `-tf_level 4 -bf 4`, `-split_encode_mode forced`) and retry fallback detection.

- [X] T011 [P] [US3] Add unit tests for GPU frame buffers, output packet queue, 10-bit zero-copy/highbitdepth, NVENC UHQ/TF/split flags, and `IsGpuAdvancedFlagError` in `AliHaFFMPEG.Core.Tests/MoreCommandBuilderTests.cs`
- [X] T012 [US3] Implement GPU `-extra_hw_frames 24`, output `-thread_queue_size 256`, `GpuQualityProfile` (UHQ, `-b_ref_mode middle`, `-lookahead_level 2`, `-tf_level 4 -bf 4`), `GpuSplitEncode` (`-split_encode_mode forced`), `-highbitdepth 1`, and `IsGpuAdvancedFlagError` in `AliHaFFMPEG.Core/CommandBuilder.cs`
- [X] T013 [US3] Add accessible `cmbGpuQuality` and `chkGpuSplitEncode` controls in `AliHaFFMPEG/MainForm.Designer.cs` and wire preset/settings persistence plus single conservative-GPU fallback retry in `AliHaFFMPEG/MainForm.cs`

- [X] T014 [US1] [US2] [US3] Add live FlaUI UI test verifying `chkBackgroundMode`, `cmbGpuQuality`, `chkGpuSplitEncode` persistence, visibility/accessibility, and multi-worker thread-budgeted conversion in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`
- [X] T015 Validate Roadmap Phase 1: clean Release build, full `AliHaFFMPEG.Core.Tests`, and targeted Phase 1 `AliHaFFMPEG.UiTests`

**Checkpoint**: Phase 1 delivers immediate EcoQoS speedup, multi-worker thread hygiene, and safe GPU buffer/NVENC upgrades.

---

## Roadmap Phase 2: GPU HDR Tone-Mapping, Modern GPU Backends & Hybrid Decode

### User Story 4 - GPU-Accelerated Dynamic-Peak HDR-to-SDR Tone-Mapping (Priority: P1)

**Goal**: Prefer GPU dynamic-peak `libplacebo` (`bt.2390`) and metadata-guarded `vpp_qsv=tonemap=1` ahead of CPU `zscale+tonemap`, with automatic single CPU tone-map fallback on runtime failure.  
**Independent Test**: Convert synthetic 10-bit HDR10 clip to 8-bit SDR; verify `libplacebo` is chosen ahead of `zscale`, produces valid BT.709 SDR, guards metadata-less `vpp_qsv`, and retries with CPU `zscale` if GPU tone-map errors.

- [X] T016 [P] [US4] Add unit tests for `libplacebo` priority, zero-copy Vulkan HDR path, metadata-guarded `vpp_qsv=tonemap=1`, `forceCpuToneMap` fallback, and `IsGpuToneMapError` in `AliHaFFMPEG.Core.Tests/CommandBuilderTests.cs`
- [X] T017 [US4] Update `ResolveToneMapFilter`, `ResolveGpuZeroCopyPipeline`, `BuildGpuVideoFilter`, and add `IsGpuToneMapError` in `AliHaFFMPEG.Core/CommandBuilder.cs` (and update HDR hints in `AliHaFFMPEG.Core/CompatibilityChecker.cs`)
- [X] T018 [US4] Wire single automatic `forceCpuToneMap` retry on GPU tone-map runtime error in `AliHaFFMPEG/MainForm.cs`

### User Story 5 - Cross-Vendor GPU Backends, GPU Deinterlacing & Hybrid Decode (Priority: P2)

**Goal**: Support Vulkan Video and D3D12VA encoders, GPU-resident deinterlacing, and automatic hardware decode feeding slow `>= 1440p` CPU encodes (`libsvtav1`, `libx265`, `libvvenc`) with CPU decode fallback.  
**Independent Test**: Verify Vulkan/D3D12 capability detection and command building, GPU deinterlace filter selection, hybrid HW decode activation (`>= 1440p` slow CPU only), and single CPU-decode fallback.

- [X] T019 [P] [US5] Add unit tests for Vulkan/D3D12 encoder detection, Vulkan/D3D12 CLI generation, GPU deinterlacing, and hybrid HW decode for `>= 1440p` slow CPU encodes in `AliHaFFMPEG.Core.Tests/CatalogTests.cs` and `AliHaFFMPEG.Core.Tests/MoreCommandBuilderTests.cs`
- [X] T020 [US5] Add Vulkan (`*_vulkan`, `scale_vulkan`, `bwdif_vulkan`, `async_depth`) and D3D12VA (`*_d3d12va`, `scale_d3d12`, `deinterlace_d3d12`, `async_depth`) pipelines, `GpuDeinterlace` handling, and `>= 1440p` hybrid HW decode for slow CPU codecs in `AliHaFFMPEG.Core/CommandBuilder.cs`
- [X] T021 [US5] Add `chkGpuDeinterlace` control in `AliHaFFMPEG/MainForm.Designer.cs` and wire hardware encoder dropdown population for Vulkan/D3D12 plus hybrid HW-decode single CPU retry in `AliHaFFMPEG/MainForm.cs`
- [X] T022 [US4] [US5] Update HDR live FlaUI UI test to verify GPU `libplacebo` HDR-to-SDR tone-mapping and `chkGpuDeinterlace` persistence/layout in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`
- [X] T023 Validate Roadmap Phase 2: clean Release build, full `AliHaFFMPEG.Core.Tests`, and targeted Phase 2 `AliHaFFMPEG.UiTests`

**Checkpoint**: Phase 2 delivers GPU dynamic-peak HDR tone-mapping, Vulkan/D3D12 backends, GPU deinterlace, and hybrid HW decode for 4K CPU encodes.

---

## Roadmap Phase 3: Zero-Disk Chunking, Longest-First Scheduling & Instant Keyframe Scan

### User Story 6 - Zero-Disk Direct-Seek Chunking, LPT Scheduling & Instant Keyframe Discovery (Priority: P1)

**Goal**: Replace frame-decoding keyframe scans with packet-header scans, eliminate full-source temp segment copies via direct-seek chunking on seekable inputs, dispatch chunks Longest-First (LPT), and support crash recovery for direct-seek spans.  
**Independent Test**: Run chunked conversion on a seekable 62s MP4 clip; confirm zero `src_*.mkv` copies written, confirm LPT dispatch order, confirm `< 50ms` A/V sync, and verify `Restore`/`Discard` crash recovery with direct-seek checkpoints.

- [X] T024 [P] [US6] Add unit tests for `ParsePacketKeyframeTimestamps`, `SupportsDirectSeekChunking`, `BuildChunkSpans`, `OrderChunksLongestFirst`, `BuildDirectSeekChunkEncodeArguments`, and direct-seek `QueueRecoveryManifest` round-trip in `AliHaFFMPEG.Core.Tests/ParserTests.cs`, `AliHaFFMPEG.Core.Tests/CommandBuilderTests.cs`, and `AliHaFFMPEG.Core.Tests/SecurityValidatorTests.cs`
- [X] T025 [US6] Upgrade `MediaInfoReader.GetKeyframeTimestampsAsync` to use packet-header scan (`packet=pts_time,flags`) with frame-scan fallback in `AliHaFFMPEG.Core/MediaInfoReader.cs`
- [X] T026 [US6] Add `ChunkTimeSpan` and additive `UseDirectSeek`/`ChunkSpans`/`PerSceneCrf`/`ChunkingMode` fields to `AliHaFFMPEG.Core/QueueRecoveryManifest.cs` and `AliHaFFMPEG/ConversionItem.cs`
- [X] T027 [US6] Implement `SupportsDirectSeekChunking`, `BuildChunkSpans`, `OrderChunksLongestFirst`, and `BuildDirectSeekChunkEncodeArguments` in `AliHaFFMPEG.Core/CommandBuilder.cs`
- [X] T028 [US6] Update `TryRunChunkedEncodeAsync` and `SaveQueueState`/`RestoreQueueFromManifest` to execute zero-disk direct-seek LPT chunking (with automatic `-f segment` fallback for non-seekable sources) in `AliHaFFMPEG/MainForm.cs`
- [X] T029 [US6] Update `ClickThrough_ChunkedParallel_AndQueueCrashRecovery` to assert zero `src_*.mkv` temp copies on seekable MP4, `< 50ms` A/V sync, and direct-seek `Restore`/`Discard` recovery in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`
- [X] T030 Validate Roadmap Phase 3: clean Release build, full `AliHaFFMPEG.Core.Tests`, and Phase 3 `AliHaFFMPEG.UiTests`

**Checkpoint**: Phase 3 eliminates pre-encode full-file temp disk copies and straggler worker stalls on chunked jobs.

---

## Roadmap Phase 4: High-Speed Perceptual Probing, Codec Efficiency & I/O Hygiene

### User Story 7 - Fast Accurate Perceptual Analysis, Odd Subsampling & 4K Modeling (Priority: P1)

**Goal**: Support SIMD `XPSNR` (default in `Quick` under `Auto` metric mode + explicit `Auto`/`XPSNR`/`VMAF` selector), fix VMAF subsampling strictly to odd values (`5`/`3`/`1`), auto-select 4K VMAF above 1440p, replace `scale2ref` with `scale=rw:rh`, pass `-an -sn -dn`, and enable HW-accelerated GPU probes with CPU fallback.  
**Independent Test**: Run `QualityOptimizer` unit tests and live Smart Analysis (`Quick` -> `XPSNR`, `Balanced` -> `VMAF`) + `Auto Optimal` verifying metric formatting, odd subsampling, and GPU probe fallback.

- [X] T031 [P] [US7] Add unit tests for `ParseXpsnrScore`, calibrated `XPSNR` thresholds, `ResolveEffectiveMetric`, odd `ResolveVmafSubsample` (`5`/`3`/`1`), 4K VMAF model selection, `scale=rw:rh`, and `-an -sn -dn` in `AliHaFFMPEG.Core.Tests/ParserTests.cs` and `AliHaFFMPEG.Core.Tests/QualityOptimizerTests.cs`
- [X] T032 [US7] Implement `XPSNR` scoring, `PerceptualMetricMode` routing, odd VMAF subsampling, 4K VMAF model (with fallback), `scale=rw:rh`, `-an -sn -dn`, and HW-accelerated GPU candidate probing (with CPU retry) in `AliHaFFMPEG.Core/QualityOptimizer.cs`
- [X] T033 [US7] Add `cmbPerceptualMetric` (`Auto`, `XPSNR`, `VMAF`) selector and `XPSNR` dB score formatting in `AliHaFFMPEG/SmartAnalysisForm.cs`, `AliHaFFMPEG/MainForm.Designer.cs`, and `AliHaFFMPEG/MainForm.cs`

### User Story 8 - Perceptual Software Codec Defaults, Loudnorm Sample-Rate Fidelity & Container I/O Optimization (Priority: P2)

**Goal**: Fix 2-pass `loudnorm` `-ar` sample-rate preservation + `-dn` pass 1, auto-enable 10-bit SDR + `enable-variance-boost=1` on `libsvtav1` (Auto pix_fmt), add opt-in `PerceptualHevc` (`libx265` 10-bit + `aq-mode=3` + smart SAO) and `Av1FastDecode`, add updated efficiency presets, and add persisted MP4/MOV finalization mode (`WebFastStart`, `PreReservedFastStart`, `Fragmented`, `LocalStandard`).  
**Independent Test**: Verify 2-pass loudnorm preserves 48 kHz output (not 192 kHz), `libsvtav1` Auto pix_fmt outputs 10-bit + variance boost, `libx265` stays 8-bit unless `PerceptualHevc` enabled, and all 4 MP4 layout modes produce valid outputs.

- [X] T034 [P] [US8] Add unit tests for 2-pass `loudnorm` `-dn`/`-ar` sample-rate preservation, `libsvtav1` 10-bit SDR + variance boost default, `PerceptualHevc`, `Av1FastDecode`, and all 4 `Mp4FastStartMode` modes in `AliHaFFMPEG.Core.Tests/CommandBuilderTests.cs`, `AliHaFFMPEG.Core.Tests/MoreCommandBuilderTests.cs`, and `AliHaFFMPEG.Core.Tests/BuiltInPresetsTests.cs`
- [X] T035 [US8] Implement 2-pass `loudnorm` `-dn` + `-ar` sample-rate preservation, `libsvtav1` 10-bit SDR + `tune=0:enable-variance-boost=1` default + `Av1FastDecode`, opt-in `PerceptualHevc` (`yuv420p10le`, `aq-mode=3`, smart SAO), and `Mp4FastStartMode` (`+faststart`, `-moov_size`, fragmented, local) in `AliHaFFMPEG.Core/CommandBuilder.cs` and update efficiency presets in `AliHaFFMPEG.Core/BuiltInPresets.cs`
- [X] T036 [US8] Add accessible `chkPerceptualHevc`, `chkAv1FastDecode`, and `cmbMp4FastStart` controls in `AliHaFFMPEG/MainForm.Designer.cs` and wire settings/preset persistence plus loudnorm pass-1 overlap in `AliHaFFMPEG/MainForm.cs`
- [X] T037 [US7] [US8] Add/update live FlaUI UI tests verifying `Quick` Smart Analysis `XPSNR` scoring, 2-pass `loudnorm` 48 kHz output sample rate, `PerceptualHevc`, and `Mp4FastStart` persistence/layout in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`
- [X] T038 Validate Roadmap Phase 4: clean Release build, full `AliHaFFMPEG.Core.Tests`, and Phase 4 `AliHaFFMPEG.UiTests`

**Checkpoint**: Phase 4 delivers faster unbiased perceptual probing, smaller 10-bit SDR software encodes, sample-rate-safe loudnorm, and zero-rewrite MP4 options.

---

## Roadmap Phase 5: Scene-Cut Per-Scene Quality Optimization & Empirical Worker Calibration

### User Story 9 - Scene-Cut Chunking, Per-Scene Target Quality & Empirical Worker Benchmarking (Priority: P2)

**Goal**: Upgrade chunked encoding to a unified mode selector (`Off`, `Fast Keyframe`, `Scene-Cut`, `Scene-Cut + Target Quality`), add visual scene-cut detection (`scdet` / `scdet_vulkan`), add bounded per-scene target quality search (`XPSNR`/`VMAF`/`SSIM`), and add an on-demand empirical Worker Benchmark tool.  
**Independent Test**: Run `Scene-Cut + Target Quality` on a multi-scene 60s+ test clip and verify scene-aligned splits, per-scene CRF adaptation, `< 50ms` A/V sync; run Worker Benchmark and confirm bounded `1..4` recommendation.

- [X] T039 [P] [US9] Add unit tests for `ParseSceneCutTimestamps`, `AlignSceneCutsToKeyframes`, `ChunkingMode` legacy `ChunkedParallel` backward mapping, and `BenchmarkWorkersAsync` plateau selection in `AliHaFFMPEG.Core.Tests/ParserTests.cs`, `AliHaFFMPEG.Core.Tests/CommandBuilderTests.cs`, and `AliHaFFMPEG.Core.Tests/QualityOptimizerTests.cs`
- [X] T040 [US9] Implement `MediaInfoReader.ParseSceneCutTimestamps` / `DetectSceneCutsAsync` (`scdet` / `scdet_vulkan`) in `AliHaFFMPEG.Core/MediaInfoReader.cs` and `CommandBuilder.AlignSceneCutsToKeyframes` in `AliHaFFMPEG.Core/CommandBuilder.cs`
- [X] T041 [US9] Implement per-scene bounded CRF probe helper (`FindOptimalSceneCrfAsync`) and empirical worker benchmark (`BenchmarkWorkersAsync`) in `AliHaFFMPEG.Core/QualityOptimizer.cs`
- [X] T042 [US9] Upgrade chunking UI to unified `cmbChunkingMode` (`Off`, `Fast Keyframe`, `Scene-Cut`, `Scene-Cut + Target Quality`) and add `btnBenchmarkWorkers` in `AliHaFFMPEG/MainForm.Designer.cs` and wire scene-cut planning, per-scene target quality encoding/checkpointing, legacy `ChunkedParallel` migration, and worker benchmark dialog in `AliHaFFMPEG/MainForm.cs`
- [X] T043 [US9] Add live FlaUI UI test covering `Scene-Cut + Target Quality` on a multi-scene clip and on-demand Worker Benchmark flow in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`
- [X] T044 Validate Roadmap Phase 5: clean Release build, full `AliHaFFMPEG.Core.Tests`, and Phase 5 `AliHaFFMPEG.UiTests`

**Checkpoint**: Phase 5 brings scene-aware per-scene target quality and empirical worker calibration natively into zero-dependency FFmpeg.

---

## Roadmap Phase 6: Optional Rigaya Turbo GPU Backends (`NVEncC` / `QSVEncC` / `VCEEncC`)

### User Story 10 - Drop-In Optional Rigaya Turbo GPU Backends with Automatic FFmpeg Fallback (Priority: P3)

**Goal**: Keep FFmpeg as the zero-dependency default engine while adding optional Rigaya `NVEncC64.exe` / `QSVEncC64.exe` / `VCEEncC64.exe` drop-in turbo GPU backends discovered from rooted `PATH` / user-browsed absolute paths or an optional hardware-gated verified downloader (`HTTPS` + GitHub `sha256:` + `System32\tar.exe` safety-checked `.7z`/`.zip` extraction + rollback), with automatic transparent FFmpeg fallback.  
**Independent Test**: Verify zero impact when unconfigured, hardware-gated downloader enablement (only matching GPU vendor enabled), strict path/checksum/zip-slip validation, CLI translation & progress parsing, and seamless fallback to FFmpeg on unsupported jobs or init errors.

- [X] T045 [P] [US10] Create `AliHaFFMPEG.Core/NativeGpuBackend.cs` implementing `RigayaVendor`, `IsVendorHardwarePresent`, safe `FindInstalledExecutable` (rooted `PATH` / managed `<PresetsDir>\tools\<Vendor>` / explicit rooted path only), GitHub `ParseReleaseAsset` (requiring `sha256:` digest), verified `DownloadAndInstallAsync` (`Downloader` + `System32\tar.exe` pre-validated `.7z`/`.zip` extraction + rollback), `TryBuildConversionPlan` (hardware routing + `--vpp-libplacebo-tonemapping` + `--parallel`/`--hyper-mode`/`--smart-access-video` + FFmpeg bypass reasons), and `ParseRigayaProgressLine`
- [X] T046 [P] [US10] Create comprehensive unit & security tests in `AliHaFFMPEG.Core.Tests/NativeGpuBackendTests.cs` covering hardware gating, path traversal/CWD rejection, mock HTTPS release + SHA256 fail-closed verification, zip-slip / 2000-entry / 1 GB archive guards, CLI mapping, progress parsing, and FFmpeg fallback routing
- [X] T047 [US10] Add Turbo GPU Backend controls (`cmbTurboGpuBackend`, `chkMultiGpuVendor`) in `AliHaFFMPEG/MainForm.Designer.cs` and hardware-gated Rigaya status/browse/download controls in `AliHaFFMPEG/AboutForm.cs` (only enabling download for GPU vendors confirmed in `EncoderCapabilities.WorkingHardwareEncoders`)
- [X] T048 [US10] Wire Rigaya backend execution, live progress/ETA streaming, `Stop` cancellation, clear `[Turbo GPU]` log attribution, and automatic transparent FFmpeg fallback in `AliHaFFMPEG/MainForm.cs` (plus `CompatibilityChecker` notes in `AliHaFFMPEG.Core/CompatibilityChecker.cs`)
- [X] T049 [US10] Add live FlaUI UI test verifying default FFmpeg-only behavior when unconfigured, `AboutForm` hardware-gated Rigaya controls, Turbo GPU setting persistence, and transparent FFmpeg fallback in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`
- [X] T050 Validate Roadmap Phase 6: clean Release build, full `AliHaFFMPEG.Core.Tests`, and Phase 6 `AliHaFFMPEG.UiTests`

**Checkpoint**: Phase 6 completes the hybrid engine architecture (tuned zero-dependency FFmpeg default + hardware-gated optional Rigaya turbo GPU backends with seamless FFmpeg fallback).

---

## Final Phase: Polish, Documentation, Full Verification & Independent Review

- [X] T051 [P] Synchronize `docs/CHANGELOG.md` (under `## [2026-12]`), `README.md`, `DESIGN.md`, `docs/architecture.md`, `docs/codebase-map.md`, `docs/memory/project.md`, and `docs/memory/lessons.md` (zero em/en dashes, WCAG AA verified)
- [X] T052 Run full Release build (`0` warnings/errors), Roslyn analyzer check (`/p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`), full `AliHaFFMPEG.Core.Tests`, and full `AliHaFFMPEG.UiTests` suite
- [X] T053 Run independent `code-review` subagent across Phases 1 through 6 (HIGH-risk OS scheduling, concurrency, direct-seek chunking, and Phase 6 downloader/process security boundaries) and fix any confirmed defects with regression tests

---

## Dependencies & Execution Order

- **Phase 0 (`T001`-`T004`)**: Blocking foundation; `T002`, `T003`, `T004` run in parallel after `T001`.
- **Roadmap Phase 1 (`T005`-`T015`)**: MVP throughput increment; depends on Phase 0.
- **Roadmap Phase 2 (`T016`-`T023`)**: Depends on Phase 0 + Phase 1 (`CommandBuilder` GPU pipeline).
- **Roadmap Phase 3 (`T024`-`T030`)**: Depends on Phase 0 + Phase 1 (worker thread budgets for chunks).
- **Roadmap Phase 4 (`T031`-`T038`)**: Depends on Phase 0 (`MediaInfo`, `EncoderCapabilities`).
- **Roadmap Phase 5 (`T039`-`T044`)**: Depends on Phase 3 (direct-seek LPT chunks) + Phase 4 (`XPSNR`).
- **Roadmap Phase 6 (`T045`-`T050`)**: Depends on Phase 0 + Phase 1 (`ProcessRunner.ApplyExecutionScheduling`, `EncoderCapabilities`).
- **Final Polish (`T051`-`T053`)**: Depends on all Phases 1 through 6 complete.

## Implementation Strategy

Execute sequentially phase-by-phase (`Phase 0 -> Phase 1 -> Phase 2 -> Phase 3 -> Phase 4 -> Phase 5 -> Phase 6 -> Final Polish`), validating every checkpoint with clean Release build, full `AliHaFFMPEG.Core.Tests`, and targeted live `FlaUI.UIA3` UI tests before advancing. Mark each completed task `[X]` immediately upon verification.
