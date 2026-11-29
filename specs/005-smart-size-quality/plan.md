# Implementation Plan: Smart Compression and Perceptual Quality Optimization

**Branch**: `master` (spec directory `specs/005-smart-size-quality`) | **Date**: 2026-11-28 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/005-smart-size-quality/spec.md`

## Summary

Deliver Tier 1 (full `0..63` CRF range with codec guidance, non-upscaling Lanczos scaling, VP9/NVENC/AV1 encoding defaults, optional 2-pass bitrate mode, and compression-first AV1/HEVC presets), Tier 2 (extended source probing for file size/FPS/bit depth/HDR/channels, non-blocking bloat and audio-starvation hints, Advanced denoise/film-grain/stereo quick chips, and post-conversion byte savings readouts), and Tier 3 (`Auto Optimal` sample-slice VMAF/SSIM CRF binary search) inside the existing `AliHaFFMPEG` + `AliHaFFMPEG.Core` two-layer architecture with zero external dependencies.

## Technical Context

**Language/Version**: `.NET 10` (`C#`, `Nullable=disable`, `ImplicitUsings=enable`)
**Primary Dependencies**: `.NET 10 BCL` only (`System.Text.Json`, `System.Diagnostics`, `System.Windows.Forms`); zero third-party runtime NuGet packages
**Storage**: Atomic JSON files under `MainForm.PresetsDir` (`%APPDATA%\AliHaFFMPEG` or `ALIHA_DATA_DIR`): `presets.json`, `settings.json`, `logs\`
**Testing**: `xunit` (`AliHaFFMPEG.Core.Tests`) + `FlaUI.UIA3` (`AliHaFFMPEG.UiTests`) with live `ffmpeg.exe`/`ffprobe.exe`
**Target Platform**: Windows (`net10.0` core library, `net10.0-windows` WinForms app)
**Project Type**: Desktop application (`AliHaFFMPEG`) + UI-free domain library (`AliHaFFMPEG.Core`)
**Performance Goals**: Instant UI settings validation (`< 50ms`), bounded sample probing (`<= 6` short 2s-slice iterations in `Auto Optimal` mode), non-blocking async startup filter/encoder probes
**Constraints**: Preserve existing public `AliHaFFMPEG.Core` signatures, `presets.json`/`settings.json` compatibility, `FfmpegArgValidator` and `ArgumentList` process safety, `DESIGN.md` Dark Studio/High Contrast AA ratios, zero em/en dashes
**Scale/Scope**: Single-user Windows desktop converter touching ~8 `Core` files, ~3 UI files, `Core.Tests`, `UiTests`, and repository docs

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Preserve Existing Architecture & Stack**: PASS (`QualityOptimizer` and all CLI/probe/preset/compatibility changes stay strictly in `AliHaFFMPEG.Core` with zero WinForms imports; `MainForm` handles orchestration/UI).
- **II. Reuse Existing Owners & Patterns**: PASS (Extends `CommandBuilder`, `BuiltInPresets`, `EncoderCatalog`, `MediaInfoReader`, `CompatibilityChecker`, `ConversionSettings`, `MyPreset`, `MainForm`, plus one cohesive Tier 3 `QualityOptimizer` class for perceptual CRF search rather than duplicating probe logic in UI).
- **III. Zero Unjustified Dependencies**: PASS (Zero new NuGet packages; uses installed `ffmpeg`/`ffprobe`).
- **IV. Backward Compatibility of Public APIs & Persistence Contracts**: PASS (All existing public method signatures preserved; `PreventUpscale`, `TwoPass`, `TargetQuality` added as backward-compatible fields; `BuiltInPresets` retains all 18 original keys and `Old TV` values untouched).
- **V. Security, Process Trust & Permission Conventions**: PASS (`ArgumentList` only, GUID temp dirs under `Path.GetTempPath()` cleaned in `finally`, `FfmpegArgValidator` checks retained).
- **VI. Avoid Unrelated Refactoring & Unnecessary File Churn**: PASS (Scoped strictly to Tier 1+2+3 files and docs).
- **VII. Minimal, Maintainable, Culture-Safe Changes**: PASS (`CultureInfo.InvariantCulture`, explicit `StringComparison`, `DESIGN.md` Dark Studio + `HighContrast` support, `AccessibleName` on all new controls).
- **VIII. Regression Tests for Modified Behavior**: PASS (Tests added in `AliHaFFMPEG.Core.Tests` and `AliHaFFMPEG.UiTests`).
- **IX. Validate Compatibility with Existing Consumers**: PASS (Release build, Core tests, UI tests, and Roslyn analyzers planned).
- **X. Ground Planning in Verified Repository Evidence**: PASS (Verified `ffmpeg.exe N-126636`, `CommandBuilderTests`, `BuiltInPresetsTests`, `CompatibilityAndUpdateTests`, `WinFormsClickThroughTests`).

## Project Structure

### Documentation (this feature)

```text
specs/005-smart-size-quality/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── core-contracts.md
├── checklists/
│   └── requirements.md
└── tasks.md              # Generated next by /speckit-tasks
```

### Source Code (repository root)

```text
AliHaFFMPEG.Core/
├── ConversionSettings.cs       # QualityMode.AutoOptimal, QualityTargetLevel, PreventUpscale, TwoPass, TargetQuality
├── MyPreset.cs                 # Additive nullable PreventUpscale, TwoPass, TargetQuality
├── BuiltInPresets.cs           # Tune 3 existing presets + add 3 modern compression/optimal presets + Describe()
├── CommandBuilder.cs           # Min(H,ih)+lanczos scale, VP9 good/cpu-used/row-mt, NVENC AQ/lookahead, AV1 2-pass, sweet-spot hints
├── EncoderCatalog.cs           # DetectFiltersAsync + ParseFilterList (libvmaf detection)
├── MediaInfoReader.cs          # FileSizeBytes, VideoBitrateKbps, Fps, PixelFormat, ColorTransfer, IsHdr, AudioChannels, FormatFileSize, FormatSavingsSummary
├── CompatibilityChecker.cs     # Keep Validate() intact + add GetOptimizationHints(settings, format, mediaInfo)
└── QualityOptimizer.cs         # Tier 3 sample slice planning, binary CRF search, VMAF/SSIM output parsing, cleanup

AliHaFFMPEG/
├── ConversionItem.cs           # SourceInfo, ResultSummary
├── MainForm.Designer.cs        # cmbQualityMode (+Auto Optimal), cmbTargetQuality, chkPreventUpscale, chkTwoPass, 3 Advanced quick chips
└── MainForm.cs                 # CRF 0..63, codec guidance, preset binding, media info readout, optimization hints, 2-pass bitrate, RunAutoOptimalAsync, savings report

AliHaFFMPEG.Core.Tests/
├── CommandBuilderTests.cs      # VP9 flags, NVENC AQ, AV1 2-pass, PreventUpscale vs legacy scale, AutoOptimal fallback
├── BuiltInPresetsTests.cs      # New presets + 21 count + untouched Old TV check
├── CatalogTests.cs             # ParseFilterList tests
├── ParserTests.cs              # Extended MediaInfoReader JSON + FormatSavingsSummary tests
├── CompatibilityAndUpdateTests.cs  # GetOptimizationHints bloat/starvation/HDR tests
└── QualityOptimizerTests.cs    # Slice offset math, search bounds, VMAF/SSIM parser tests

AliHaFFMPEG.UiTests/
└── WinFormsClickThroughTests.cs  # 21 presets, new Video/Advanced UIA controls, layout containment, live AutoOptimal conversion
```

**Structure Decision**: Keep all domain logic, command building, source media probing, compatibility hints, and perceptual CRF binary search inside `AliHaFFMPEG.Core` (`net10.0`), keeping `AliHaFFMPEG` (`net10.0-windows`) as a thin WinForms view/orchestration layer.

## Complexity Tracking

> No Constitution violations; one cohesive `QualityOptimizer` class added in `AliHaFFMPEG.Core` solely for Tier 3 perceptual CRF search so `CommandBuilder` remains focused on single-pass CLI generation.
