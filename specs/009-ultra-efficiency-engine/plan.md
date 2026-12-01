# Implementation Plan: Ultra-Efficiency Encoding Engine and Throughput Optimization

**Branch**: `master` (spec directory `specs/009-ultra-efficiency-engine`) | **Date**: 2026-12-01 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/009-ultra-efficiency-engine/spec.md`

## Summary

Deliver six incremental performance and compression-efficiency phases that keep **FFmpeg** as the zero-dependency universal default engine (tuned across Phases 1-4 to reach ~85% to 90% of hardware ceiling, extended in Phase 5 with scene-cut per-scene target quality and worker benchmarking) and add strictly optional **Rigaya `NVEncC` / `QSVEncC` / `VCEEncC`** drop-in turbo GPU backends in Phase 6 (with hardware-gated verified downloaders and automatic transparent fallback to FFmpeg).

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0` Core library, `net10.0-windows` WinForms desktop app, `Nullable=disable`)

**Primary Dependencies**: Zero third-party runtime NuGet packages (.NET 10 BCL only; Win32 P/Invoke for `SetProcessInformation` EcoQoS opt-out; anchored `%SystemRoot%\System32\tar.exe` for `.7z` extraction of optional Rigaya archives). Test-only NuGet: `xunit` 2.9.2 (`AliHaFFMPEG.Core.Tests`), `FlaUI.UIA3` 5.0.0 (`AliHaFFMPEG.UiTests`). External runtime tools (never bundled): `ffmpeg.exe`, `ffprobe.exe`, and optional Phase 6 `NVEncC64.exe` / `QSVEncC64.exe` / `VCEEncC64.exe`.

**Storage**: Atomic JSON files in `MainForm.PresetsDir` (`%APPDATA%\AliHaFFMPEG` or rooted `ALIHA_DATA_DIR`): `settings.json`, `presets.json`, `queue-state.json`, rolling `logs\` (max 100), and Phase 6 optional tools under `<PresetsDir>\tools\<Vendor>\`.

**Testing**: `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build` (headless unit/integration tests) and `dotnet test AliHaFFMPEG.UiTests -c Release --no-build` (live `FlaUI.UIA3` click-through against real `AliHaFFMPEG.exe` and `ffmpeg.exe`), plus Roslyn analyzers (`/p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`).

**Target Platform**: Windows 10/11 x64 (`win-x64` single-file self-contained publish, `HighDpiMode.SystemAware`, Dark Studio + OS High Contrast).

**Project Type**: Windows desktop application (`AliHaFFMPEG` thin WinForms layer over `AliHaFFMPEG.Core` domain library).

**Performance Goals**: Eliminate 2x-3x Win11 EcoQoS throttling; eliminate multi-worker CPU thread oversubscription; achieve >= 3x speedup on 4K GPU HDR tone-mapping (`libplacebo`), >= 2x faster packet-only keyframe scans, >= 95% reduction in pre-encode temp disk writes via direct-seek chunking, >= 3x faster Quick Smart Analysis via `XPSNR`, 5%-15% smaller 10-bit SDR encodes, and zero end-of-job MP4 rewrite delay when opted into pre-reserved/fragmented/local modes.

**Constraints**: Zero third-party runtime dependencies; never bundle GPL or Rigaya binaries; strict path/HTTPS/SHA256/archive trust boundaries; 100% backward compatibility for existing `settings.json`, `presets.json`, `queue-state.json`, public `AliHaFFMPEG.Core` APIs, and UIA3 `AutomationId`s; WCAG AA `>= 4.5:1` contrast and zero em/en dashes.

**Scale/Scope**: 6 phased milestones spanning 10 user stories (`US1`-`US10`), 30 functional requirements (`FR-001`-`FR-030`), and 10 measurable success criteria (`SC-001`-`SC-010`).

## Constitution Check

*GATE: Evaluated before Phase 0 research and re-checked after Phase 1 design.*

- **I. Preserve Existing Architecture & Stack**: PASS. All CLI builders, parsers, capability probes, chunk planners, perceptual scorers, and Rigaya backend/downloader logic reside in `AliHaFFMPEG.Core` (`net10.0`, zero WinForms references); `AliHaFFMPEG` remains a thin WinForms orchestration/view layer.
- **II. Reuse Existing Owners & Patterns**: PASS. Phases 1-5 extend existing owners (`ProcessRunner`, `ConversionSettings`, `MyPreset`, `QueueRecoveryManifest`, `EncoderCatalog`, `MediaInfoReader`, `CommandBuilder`, `CompatibilityChecker`, `BuiltInPresets`, `QualityOptimizer`, `MainForm`, `SmartAnalysisForm`, `AboutForm`). Phase 6 adds one cohesive Core owner (`NativeGpuBackend.cs`) reusing `Downloader`, `FfmpegLocator`, `UpdateChecker`, and `ProcessRunner` rather than bloating `CommandBuilder.cs`.
- **III. Zero Unjustified Dependencies**: PASS. Zero runtime NuGet packages added. `.7z` extraction for Phase 6 Rigaya releases uses built-in Windows `%SystemRoot%\System32\tar.exe` (`libarchive`) with pre-extraction entry validation rather than adding a 7z NuGet package. No GPL or Rigaya binaries are bundled.
- **IV. Backward Compatibility of Public APIs & Persistence Contracts**: PASS. All new `BuildArguments` / `QualityOptimizer` parameters have default values or preserving overloads; all new JSON fields are additive with safe defaults; legacy `ChunkedParallel = true` maps cleanly to `ChunkingMode.FastKeyframe`.
- **V. Security, Process Trust & Permission Conventions**: PASS. Every subprocess (`ffmpeg.exe`, `ffprobe.exe`, `System32\tar.exe`, `NVEncC64.exe`, `QSVEncC64.exe`, `VCEEncC64.exe`) uses `UseShellExecute = false` and `ProcessStartInfo.ArgumentList`. Rigaya paths enforce `Path.IsPathFullyQualified` (never CWD/media dir), and Rigaya downloads enforce HTTPS-only, manual redirects, GitHub `sha256:` fail-closed verification, zip-slip/entry/size caps, and atomic rollback.
- **VI. Avoid Unrelated Refactoring & Unnecessary File Churn**: PASS. Changes target only files required by Phases 1-6.
- **VII. Minimal, Maintainable, Culture-Safe Changes**: PASS. All numeric formatting/parsing uses `CultureInfo.InvariantCulture`, explicit `StringComparison`, `IsDisposed || Disposing` guards, lock hygiene, `DESIGN.md` WCAG AA palette, High Contrast support, sequential `TabIndex`, and zero em/en dashes.
- **VIII. Regression Tests for Modified Behavior**: PASS. Every phase includes paired Core unit tests in `AliHaFFMPEG.Core.Tests` and live `FlaUI.UIA3` click-through coverage in `AliHaFFMPEG.UiTests`.
- **IX. Validate Compatibility with Existing Consumers**: PASS. Every phase gates on clean Release build (`0` warnings/errors), full Core test pass, targeted + final FlaUI UI tests, and Roslyn analyzer spot-checks.
- **X. Ground Planning in Verified Repository Evidence**: PASS. All FFmpeg flags (`xpsnr`, `scale=rw:rh`, `libplacebo`, `scdet`, `lp=1`, `enable-variance-boost=1`, `pools`, `no-sao`), Rigaya release JSON SHA256 digests, and `System32\tar.exe` `.7z` support were probed live on this host before planning.

## Project Structure

### Documentation (this feature)

```text
specs/009-ultra-efficiency-engine/
├── plan.md                         # This implementation plan
├── research.md                     # Verified technical decisions and live probe evidence
├── data-model.md                   # Additive enums, DTOs, checkpoints, and persisted settings
├── quickstart.md                   # End-to-end validation scenarios per phase
├── contracts/
│   └── engine-contracts.md         # Public API, CLI, security, and UIA3 contracts
├── checklists/
│   └── requirements.md             # Spec quality checklist (16/16 pass)
└── tasks.md                        # Generated by /speckit-tasks
```

### Source Code (repository root)

```text
AliHaFFMPEG.Core/
├── ProcessRunner.cs                # Phase 1: Normal priority default + Win11 EcoQoS opt-out
├── ConversionSettings.cs           # Phases 1,4,5,6: additive enums & settings properties
├── MyPreset.cs                     # Phases 1,4,5: additive preset serialization fields
├── EncoderCatalog.cs               # Phases 2,4,5,6: Vulkan/D3D12, xpsnr, libplacebo, scdet_vulkan
├── MediaInfoReader.cs              # Phases 2,3,4,5: sample_rate, HDR metadata, packet keyframes, scdet
├── CommandBuilder.cs               # Phases 1-5: thread budgets, GPU buffers/UHQ/TF/split, libplacebo HDR,
│                                   #   hybrid decode, direct-seek/LPT chunks, loudnorm -ar, 10-bit SDR, MP4 layout
├── CompatibilityChecker.cs         # Phases 1-6: updated GPU/HDR/loudnorm/Rigaya optimization hints
├── BuiltInPresets.cs               # Phase 4: updated AV1 & HEVC 10-bit high-efficiency presets
├── QualityOptimizer.cs             # Phases 4,5: XPSNR, odd VMAF, 4K VMAF, scale=rw:rh, GPU probe, worker benchmark
├── QueueRecoveryManifest.cs        # Phases 3,5: direct-seek ChunkSpans + per-scene CRF checkpointing
└── NativeGpuBackend.cs             # Phase 6: hardware-gated Rigaya NVEncC/QSVEncC/VCEEncC discovery,
                                    #   HTTPS+SHA256+tar.exe downloader, CLI builder, progress parser, fallback

AliHaFFMPEG/
├── ConversionItem.cs               # Phases 3,5: direct-seek span & per-scene CRF runtime state
├── MainForm.Designer.cs            # Phases 1-6: concise accessible controls (General/Video/Advanced/About)
├── MainForm.cs                     # Phases 1-6: EcoQoS/background toggle, worker budgets, GPU/HDR/NVENC fallbacks,
│                                   #   direct-seek LPT + scene-cut + per-scene quality, worker benchmark, Rigaya routing
├── SmartAnalysisForm.cs            # Phase 4: metric selector (Auto/XPSNR/VMAF) + XPSNR formatting
└── AboutForm.cs                    # Phase 6: hardware-gated Rigaya turbo GPU backend status/browse/download section

AliHaFFMPEG.Core.Tests/
├── CatalogTests.cs                 # Phase 2,4: Vulkan/D3D12, XPSNR, libplacebo, scdet_vulkan detection
├── CommandBuilderTests.cs          # Phases 1-5: threads, GPU buffers/UHQ, HDR, direct-seek, LPT, loudnorm -ar, MP4
├── MoreCommandBuilderTests.cs      # Phases 1,2,4: hybrid decode, 10-bit SDR, perceptual HEVC, overrides
├── ParserTests.cs                  # Phases 3,4,5: packet keyframes, XPSNR, scdet, AudioSampleRate, HDR metadata
├── QualityOptimizerTests.cs        # Phases 4,5: XPSNR thresholds, odd VMAF, 4K VMAF, scale=rw:rh, worker benchmark
├── CompatibilityAndUpdateTests.cs  # Phases 2,6: HDR/GPU hints, Rigaya release parsing & SHA256 verification
├── SecurityValidatorTests.cs       # Phases 3,6: direct-seek spans, Rigaya path trust & archive zip-slip guards
└── NativeGpuBackendTests.cs        # Phase 6: Rigaya CLI routing, hardware gating, progress parsing, FFmpeg fallback

AliHaFFMPEG.UiTests/
└── WinFormsClickThroughTests.cs    # Phases 1-6: live FlaUI tests for Background mode, XPSNR, direct-seek/scene-cut,
                                    #   MP4 layout, worker benchmark, Rigaya hardware-gating, layout & accessibility
```

**Structure Decision**: Preserves the existing two-project runtime boundary (`AliHaFFMPEG.Core` + `AliHaFFMPEG`) and two test projects (`AliHaFFMPEG.Core.Tests` + `AliHaFFMPEG.UiTests`). Only one new Core file (`NativeGpuBackend.cs`) and one new test file (`NativeGpuBackendTests.cs`) are added so Phase 6 stays isolated and clean.

## Complexity Tracking

No Constitution violations. One cohesive new file (`NativeGpuBackend.cs`) isolates Phase 6 Rigaya protocol/downloader logic while reusing existing `Downloader`, `FfmpegLocator`, `UpdateChecker`, and `ProcessRunner` owners.
