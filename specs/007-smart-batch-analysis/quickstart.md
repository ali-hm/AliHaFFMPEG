# Quickstart Validation Guide: Pre-Convert Smart Multi-Setting Analysis

**Feature**: `007-smart-batch-analysis`
**Date**: 2026-11-29

## Prerequisites
- .NET 10 SDK (`dotnet --version` >= 10.0)
- `ffmpeg.exe` and `ffprobe.exe` available on `PATH` or beside `AliHaFFMPEG.exe` (verified automatically by `AliHaFFMPEG.UiTests`)

## Build & Test Commands

```powershell
dotnet build AliHaFFMPEG.sln -c Release
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
dotnet test AliHaFFMPEG.UiTests -c Release --no-build
```

Static analyzer check on modified parsing/formatting/concurrency paths:

```powershell
dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended
```

## Validation Scenarios

### Scenario 1: Core Unit Tests (No UI)
1. Verify `ConversionSettings.Clone()` copies every field without mutating the source instance.
2. Verify `QualityOptimizer.PruneDominatedCandidates` drops strictly larger + slower candidates and assigns `BalancedRecommendation`, `SmallestGoodSize`, `HighQuality`, and `FastestGpu` roles.
3. Verify `QualityOptimizer.SelectRepresentativeIndices` selects `[shortest, median, longest]` indices deterministically for `> 5` items.
4. Verify `QualityOptimizer.BuildSharedConsensusOptions` aggregates multi-file results into ranked shared recommendations.
5. Verify real short-clip `AnalyzeBatchOptionsAsync` in `Quick` depth measures non-zero size, speed, and quality (`VMAF` or `SSIM` fallback), skips audio-only/still-image files with explicit reasons, cleans temporary directories on completion and cancellation, and passes `sv-SE`/`de-DE` invariant culture checks.

### Scenario 2: Live UIA3 Click-Through (`AliHaFFMPEG.UiTests`)
1. Launch `AliHaFFMPEG.exe` with two synthetic test clips generated via `ffmpeg`.
2. Verify `btnSmartAnalyze` and `btnClearOverrides` render inside `QueueCard` across `Default`, `Minimum(1040x680)`, and `Maximized` windows with zero containment overlaps or horizontal queue scrollbars.
3. Select 2 clips in `lstQueue`, invoke `btnSmartAnalyze`, pick `Quick`, run analysis, inspect `lvFiles` and `lvOptions` columns, select distinct choices if available, and click `Apply Per-File`.
4. Verify queue rows update `Status` tags and `Est. / Output` projections while global inspector controls remain unchanged and `btnClearOverrides` becomes enabled.
5. Run `Convert` and verify output files respect each item's selected container extension (`mp4`/`mkv`/`webm`).
6. Re-open `Smart Analyze` on 6 queued clips and confirm `cmbBatchStrategy` offers representative 3-file sampling vs full analysis; test `Apply One Setting to All` updates inspector controls and clears overrides, and test `Clear Custom` clears overrides cleanly.
7. Run `PrintWindow` inspection against `SmartAnalysisForm` and updated `MainForm` at `1040x680` to verify visual clarity and WCAG AA contrast.
