# Quickstart Validation Guide: Smart Compression and Perceptual Quality Optimization

**Feature**: `005-smart-size-quality`

## Prerequisites

- `.NET 10 SDK` installed (`dotnet --version`)
- `ffmpeg.exe` and `ffprobe.exe` available in `AliHaFFMPEG\bin\Release\net10.0-windows` or `PATH` (for live encoding / FlaUI tests; `BtbN` builds include `libsvtav1`, `libopus`, `libvpx-vp9`, and `libvmaf`)

## Validation Scenarios

1. **Build & Core Headless Test Suite**
   ```powershell
   dotnet build AliHaFFMPEG.sln -c Release
   dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
   ```
   - Verifies: CRF `0..63`, `PreventUpscale` Lanczos scaling vs legacy scale compatibility, VP9 multi-thread flags, NVENC AQ/lookahead, `libsvtav1` 2-pass, `BuiltInPresets` (`21` presets, `EveryPreset_ProducesBuildableCommand`), `MediaInfoReader` extended parsing (`size`, `fps`, `pix_fmt`, `IsHdr`, `channels`), `CompatibilityChecker.GetOptimizationHints`, `EncoderCatalog.ParseFilterList`, and `QualityOptimizer` offset planning, VMAF/SSIM score parsing, and binary search convergence.

2. **Live Desktop Click-Through & Perceptual Search Test (`AliHaFFMPEG.UiTests`)**
   ```powershell
   dotnet test AliHaFFMPEG.UiTests -c Release --no-build
   ```
   - Verifies: All `6` inspector tabs + new `Video` controls (`chkPreventUpscale`, `chkTwoPass`, `cmbTargetQuality`), `21` presets in `PresetBrowserForm`, `Advanced` new quick-flag chips (`Light Denoise`, `AV1 Film Grain`, `Stereo Downmix`), full UIA3 names, layout containment across window sizes (`Default`, `1040x680`, `1240x710`, `Maximized`), source media info display, optimization warning banner, and live `Auto Optimal` sample-probe conversion producing smaller output with zero leftover temp directories.

3. **Static Analyzer & Contrast Spot-Check**
   ```powershell
   dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended
   ```
   - Verifies culture-invariant formatting (`CultureInfo.InvariantCulture`), explicit `StringComparison`, cancellation token propagation, and zero build warnings on modified files.
