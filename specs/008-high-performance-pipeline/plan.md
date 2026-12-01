# Implementation Plan: High-Performance Encoding Pipeline and Hardware Optimization

**Branch**: `008-high-performance-pipeline` (working in-place on `master`, spec directory `specs/008-high-performance-pipeline`) | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/008-high-performance-pipeline/spec.md` (with 5 clarifications from Session 2026-11-29)

## Summary

Upgrade `AliHaFFMPEG` across four phased engineering increments to eliminate serial execution bottlenecks, GPU PCIe decode/scale copies, constant-QP GPU defaults, HDR color loss, bloated re-encodes, and single-file CPU scaling limits while preserving the pure `.NET 10` Core/WinForms separation, zero third-party runtime NuGet dependencies, backward-compatible `presets.json`/`settings.json` persistence, and strict security/UIA3 contracts.

- **Phase 1 (P1 - Concurrency & Probe Acceleration)**: Bounded parallel batch conversion workers (`Auto` workload-aware slots + GPU session-limit step-down/retry), parallel `ffprobe` queue intake (`SemaphoreSlim(4)`), and accelerated `QualityOptimizer` probing (parallel slice extraction, overlapped encode + scoring lanes, resolution-matched slices, and multi-threaded/subsampled `libvmaf`).
- **Phase 2 (P1 - Zero-Copy Hardware Pipeline & GPU Rate Control)**: End-to-end VRAM `-hwaccel` decode + `scale_cuda` / `scale_qsv` / `vpp_amf` scaling (with automatic single CPU decode retry on failure and explicit CPU override), plus NVENC `-multipass fullres`, AMD AMF `-rc qvbr -quality -preanalysis 1`, and Intel QSV `-extbrc 1 -look_ahead_depth 40`.
- **Phase 3 (P2/P3 - Color Fidelity, Perceptual Defaults, Safety Guards & Codecs)**: Automatic 10-bit HDR metadata preservation + 8-bit HDR-to-SDR `zscale`/`tonemap` conversion, 10-bit HEVC/AV1 preset & `Balanced` Smart Analysis updates, opt-in staged `Keep original if larger` bloat guard, two-pass EBU R128 `loudnorm`, and `libvvenc` (VVC) + `*_mf` (Windows Media Foundation) codec support.
- **Phase 4 (P3 - Chunked Parallelism & Queue Crash Recovery)**: Opt-in keyframe-aligned parallel segment encoding + lossless `concat` for long software encodes (`>= 60s`), paired with atomic `queue-state.json` persistence and startup `Restore` / `Discard` recovery prompts.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0` Core library, `net10.0-windows` WinForms UI, `Nullable=disable`, `ImplicitUsings=enable`)

**Primary Dependencies**: .NET 10 BCL only (`System.Text.Json`, `System.Diagnostics`, `System.Threading`, `Microsoft.Win32.SystemEvents`); external runtime binaries `ffmpeg.exe` and `ffprobe.exe` (`N-126636` or compatible BtbN builds); zero third-party runtime NuGet packages.

**Storage**: Additive fields in `%APPDATA%\AliHaFFMPEG\settings.json` (`UiSettings`) and `presets.json` (`MyPreset`), plus Phase 4 atomic `queue-state.json` manifest written via `AppUpdater.WriteFileAtomically`; existing `ALIHA_DATA_DIR` isolation supported across all new stores.

**Testing**: `xunit` (`AliHaFFMPEG.Core.Tests`) + live `FlaUI.UIA3` desktop click-through harness (`AliHaFFMPEG.UiTests`) with real `ffmpeg.exe`/`ffprobe.exe` and Roslyn analyzers (`/p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`).

**Target Platform**: Windows 10/11 (`win-x64` + ARM64 fallback via `*_mf`, `HighDpiMode.SystemAware`, Dark Studio + OS `HighContrast` fallback).

**Project Type**: Existing 2-layer desktop application (`AliHaFFMPEG` thin WinForms UI over pure `AliHaFFMPEG.Core`).

**Performance Goals**: >= 1.8x multi-file batch throughput, >= 2.5x faster metadata queue intake, >= 2.5x faster `Quick`/`Balanced` Smart Analysis, >= 1.5x faster 4K-to-1080p GPU transcode via zero-copy VRAM pipeline, and >= 1.8x faster single-file chunked AV1/HEVC encode on 12+ thread CPUs.

**Constraints**: Zero `System.Windows.Forms` in `AliHaFFMPEG.Core`; `ProcessStartInfo.ArgumentList` (`UseShellExecute = false`); `CultureInfo.InvariantCulture` + explicit `StringComparison`; strict control containment inside `MinimumSize = 1040x680` (`tabVideo` locked at 6 rows; new controls hosted in `tabGeneral` / `tabAudio`); WCAG AA `>= 4.5:1` contrast; zero em/en dashes.

**Scale/Scope**: Incremental 4-phase rollout extending `CommandBuilder`, `EncoderCatalog`, `MediaInfoReader`, `QualityOptimizer`, `CompatibilityChecker`, `BuiltInPresets`, `ConversionSettings`, `MyPreset`, `ConversionItem`, `MainForm`, `Core.Tests`, `UiTests`, and repository docs.

## Constitution Check

*GATE: Checked against `.specify/memory/constitution.md` v1.0.0 before Phase 0 and re-checked post-design.*

| Principle | Gate Status | Compliance Plan |
|---|---|---|
| I. Preserve Existing Architecture & Stack | PASS | All concurrency planning, FFmpeg GPU/HDR/loudnorm/chunk CLI builders, capability models, and JSON parsing stay strictly in `AliHaFFMPEG.Core` (`net10.0`, zero WinForms references); WinForms coordinates async tasks and UI updates cleanly. |
| II. Reuse Existing Owners & Patterns | PASS | Extends existing owners (`CommandBuilder`, `EncoderCatalog`, `MediaInfoReader`, `QualityOptimizer`, `CompatibilityChecker`, `BuiltInPresets`, `ConversionSettings`, `MyPreset`, `QueueItem`, `MainForm`, `AppUpdater.WriteFileAtomically`) with zero speculative interfaces or parallel helper classes. |
| III. Zero Unjustified Dependencies | PASS | Uses strictly .NET 10 BCL (`SemaphoreSlim`, `Stopwatch`, `System.Text.Json`, `ConcurrentQueue`); external `ffmpeg`/`ffprobe` remain unbundled. |
| IV. Backward Compatibility of Public APIs & Persistence | PASS | Preserves every existing public `CommandBuilder` / `QualityOptimizer` / `EncoderCatalog` signature (using overloads/optional defaulted parameters so existing callers and 331+ tests remain untouched); uses additive nullable fields on `MyPreset` and `UiSettings`. |
| V. Security, Process Trust & Permission Conventions | PASS | All new `ffmpeg`/`ffprobe` calls (including chunking, loudnorm pass 1, and multi-worker spawns) use `ProcessStartInfo.ArgumentList` (`UseShellExecute = false`), validate `ExtraArgs` via `FfmpegArgValidator`, write `queue-state.json` atomically in `PresetsDir` (`ALIHA_DATA_DIR`-safe), and stage bloat-guarded outputs in verified destinations before moving. |
| VI. Avoid Unrelated Refactoring & Churn | PASS | Each phase modifies only the owners and tests required for that phase; `tabVideo` and Designer chrome outside scoped controls remain untouched. |
| VII. Minimal, Maintainable, Culture-Safe Changes | PASS | Uses `CultureInfo.InvariantCulture`, explicit `StringComparison`, per-item/UI-thread marshaling (`BeginInvoke` / `ConfigureAwait(true)` + `IsDisposed || Disposing`), sequential `TabIndex`, `AccessibleName`, Dark Studio + High Contrast fallback, and zero em/en dashes. |
| VIII. Regression Tests for Modified Behavior | PASS | Paired `AliHaFFMPEG.Core.Tests` unit/integration tests and live `AliHaFFMPEG.UiTests` (`FlaUI.UIA3`) coverage planned for every phase. |
| IX. Validate Compatibility with Existing Consumers | PASS | All 4 projects built clean in Release with Roslyn analyzers, `Core.Tests`, and `UiTests` verified after each phase; `HIGH`-risk concurrency/process/persistence changes get dedicated review. |
| X. Ground Planning in Verified Repository Evidence | PASS | Grounded in `docs/architecture.md`, `docs/codebase-map.md`, `DESIGN.md`, `AGENTS.md`, `MainForm.cs/.Designer.cs`, `CommandBuilder.cs`, `QualityOptimizer.cs`, `WinFormsClickThroughTests.cs`, and live `ffmpeg N-126636` probe output (`vpp_amf` instead of nonexistent `scale_amf`, `hevc_qsv`/`av1_qsv` omitting `-look_ahead`, etc.). |

## Project Structure

### Documentation (this feature)

```text
specs/008-high-performance-pipeline/
├── spec.md                              # Clarified 4-phase specification (FR-001..FR-013, SC-001..SC-008)
├── checklists/
│   └── requirements.md                  # Spec validation checklist (16/16 passing)
├── plan.md                              # This implementation plan
├── research.md                          # Verified FFmpeg N-126636 & codebase research across Phases 1-4
├── data-model.md                        # Additive enums, DTOs, UiSettings, QueueItem & queue-state.json models
├── quickstart.md                        # End-to-end validation & test commands per phase
├── contracts/
│   └── pipeline-contracts.md            # Core APIs, CLI flags, UI AutomationIds & backward-compat contracts
└── tasks.md                             # Generated next via /speckit-tasks
```

### Source Code Scope by Phase (repository root)

```text
Phase 1 (Concurrency & Probe Acceleration):
  AliHaFFMPEG.Core/
    CommandBuilder.cs                    # ResolveAutoConcurrency, IsGpuSessionLimitError
    QualityOptimizer.cs                  # Parallel slice extraction, async metric scoring lane, libvmaf n_threads/n_subsample, pre-scaled refs
  AliHaFFMPEG/
    ConversionItem.cs                    # Per-worker runtime state (process, stop signal, pass, speed, log buffer)
    MainForm.cs / .Designer.cs           # SemaphoreSlim worker pool + GPU step-down retry + parallel ffprobe intake + cmbWorkerConcurrency in tabGeneral
  Tests:
    AliHaFFMPEG.Core.Tests/              # Concurrency planner, session-error parser, QualityOptimizer thread/subsample args
    AliHaFFMPEG.UiTests/                 # Multi-worker batch conversion, concurrent cancel, tabGeneral layout containment

Phase 2 (Zero-Copy Hardware Pipeline & GPU Rate Control):
  AliHaFFMPEG.Core/
    ConversionSettings.cs / MyPreset.cs  # HardwarePipelineMode
    EncoderCatalog.cs                    # EncoderCapabilities (filters + hwaccels + working GPUs)
    CommandBuilder.cs                    # -hwaccel + scale_cuda / scale_qsv / vpp_amf, NVENC -multipass fullres, AMF qvbr/quality/preanalysis, QSV extbrc/look_ahead_depth
    CompatibilityChecker.cs              # Warn on CPU-filter fallback when forcing GPU pipeline
  AliHaFFMPEG/
    MainForm.cs / .Designer.cs           # Cache EncoderCapabilities, cmbHwPipeline in tabGeneral, runtime GPU decode single-retry CPU fallback
  Tests:
    AliHaFFMPEG.Core.Tests/              # CommandBuilder hardware decode/scale/rate-control tests (preserving legacy null-capabilities tests)
    AliHaFFMPEG.UiTests/                 # tabGeneral containment & CPU/Auto toggle UIA checks

Phase 3 (Color Fidelity, Quality Defaults, Bloat Guard, Loudness & Codecs):
  AliHaFFMPEG.Core/
    MediaInfoReader.cs                   # Parse ColorPrimaries & ColorSpace
    ConversionSettings.cs / MyPreset.cs  # HdrHandlingMode, TwoPassLoudnorm
    EncoderCatalog.cs                    # Add libvvenc + h264_mf / hevc_mf / av1_mf
    BuiltInPresets.cs                    # 10-bit HEVC defaults, SVT-AV1 visual defaults, 2-pass loudnorm preset integration
    CommandBuilder.cs                    # 10-bit HDR metadata tags, zscale/tonemap HDR-to-SDR, ParseLoudnormJson + 2-pass loudnorm, libvvenc & *_mf flags
    QualityOptimizer.cs                  # Include 10-bit candidates in Balanced Smart Analysis
    CompatibilityChecker.cs              # Validate HDR filter availability, VVC & MF container compatibility
  AliHaFFMPEG/
    ConversionItem.cs                    # QueueStatus.KeptOriginal
    MainForm.cs / .Designer.cs           # chkHdrToneMap, chkKeepOriginalIfLarger in tabGeneral, chkTwoPassLoudnorm in tabAudio, staged bloat-guard commit, 2-pass loudnorm runner
  Tests:
    AliHaFFMPEG.Core.Tests/              # HDR metadata/tonemap, loudnorm JSON parser, VVC/MF args, 10-bit Balanced candidates
    AliHaFFMPEG.UiTests/                 # Live HDR-to-SDR conversion, Keep-Original bloat guard staging check

Phase 4 (Single-File Chunked Parallelism & Queue Crash Recovery):
  AliHaFFMPEG.Core/
    ConversionSettings.cs / MyPreset.cs  # ChunkedParallel
    CommandBuilder.cs                    # CanUseChunkedEncoding, keyframe segment/concat argv builders
  AliHaFFMPEG/
    ConversionItem.cs                    # ChunkWorkDir, CompletedChunkCount, TotalChunkCount
    MainForm.cs / .Designer.cs           # chkChunkedParallel in tabGeneral, segment/parallel/concat runner, atomic queue-state.json persistence + startup Restore/Discard prompt
  Tests:
    AliHaFFMPEG.Core.Tests/              # Chunk eligibility, segment/concat command builders, queue manifest serialization
    AliHaFFMPEG.UiTests/                 # Chunked encode playback verification + restart Restore/Discard flow

Documentation Sync (across phases as shipped):
  README.md, DESIGN.md, AGENTS.md, docs/architecture.md, docs/codebase-map.md, docs/CHANGELOG.md, docs/memory/*
```

**Structure Decision**: Extends the existing 4-project solution (`AliHaFFMPEG`, `AliHaFFMPEG.Core`, `AliHaFFMPEG.Core.Tests`, `AliHaFFMPEG.UiTests`) sequentially across Phases 1 through 4. Each phase compiles cleanly, ships independently testable user value, and never requires breaking prior contracts.

## Phased Architecture & Risk Strategy

| Phase | Risk Classification | Key Invariants & Failure Guards |
|---|---|---|
| Phase 1 | **HIGH** (`MainForm` worker lifecycle & cancellation, `QualityOptimizer` parallel probes) | Per-item isolated log/progress state; never mutate WinForms controls from worker threads; cancel linked CTS + terminate all child `Process` trees; `SpeedRatio` measured in uncontested encode lane while scoring overlaps asynchronously. |
| Phase 2 | **NORMAL-HIGH** (`CommandBuilder` hardware CLI flags + retry loop) | Keep legacy `CommandBuilder.BuildArguments(..., EncoderCapabilities? = null)` 100% unchanged when `capabilities == null`; auto-retry once with `ForceCpu` on GPU decode error with `IsRetryingAfterFallback` guard against loops. |
| Phase 3 | **NORMAL-HIGH** (`KeepOriginalIfLarger` filesystem staging + `loudnorm` / HDR filters) | Stage to `.aliha_tmp.<ext>` before any overwrite; never delete source input; verify `zscale`/`tonemap` presence before auto-inserting filter; keep `Old TV / USB player` and legacy presets intact. |
| Phase 4 | **HIGH** (Segment splitting/concat + atomic `queue-state.json` recovery) | Use keyframe segment copy (`-f segment -c:v copy -an -sn`) to preserve exact PTS; pre-flight fallback to 1-process encode on short/unsuitable inputs; atomic `WriteFileAtomically` writes; deterministic `aliha_chunks_*` cleanup on Discard/Clear/Done. |

## Complexity Tracking

No Constitution violations or exceptions required.
