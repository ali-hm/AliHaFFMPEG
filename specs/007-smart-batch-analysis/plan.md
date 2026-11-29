# Implementation Plan: Pre-Convert Smart Multi-Setting Analysis

**Branch**: `007-smart-batch-analysis` (working in-place on `master`, spec directory `specs/007-smart-batch-analysis`) | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/007-smart-batch-analysis/spec.md`

## Summary

Add a pre-convert **Smart Analyze** workflow initiated from the queue bar (`btnSmartAnalyze` + `btnClearOverrides` inside `tlpQueueHeader`) that opens a Dark Studio / High Contrast modal (`SmartAnalysisForm`). Users select `Quick`, `Balanced` (default), or `Thorough` depth (plus `Sample 3 representative files` vs `Analyze all N files` when targeting `> 5` items), extract lossless video reference slices once per sampled file via `QualityOptimizer` in `AliHaFFMPEG.Core`, probe feasible cross-codec/container/quality/audio/filter candidates, measure projected full output size, perceptual quality (`VMAF` with `SSIM` fallback), and measured speed/ETA, prune dominated options onto a labeled Pareto frontier (flagging already-compact sources `< 10%` savings), and apply choices either **per file** (session-scoped `QueueItem` overrides with status tags, tooltips, and live `Est. / Output` updates) or **one shared setting to all** (updating global inspector controls and clearing overrides).

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0` Core library, `net10.0-windows` WinForms UI, `Nullable=disable`, `ImplicitUsings=enable`)

**Primary Dependencies**: .NET 10 BCL only (`System.Text.Json`, `System.Diagnostics`, `Microsoft.Win32.SystemEvents`); external runtime tools `ffmpeg.exe` and `ffprobe.exe`; zero third-party runtime NuGet packages.

**Storage**: Session-scoped in-memory `QueueItem` overrides (`OverrideSettings`, `OverrideLabel`, `OverrideSummaryTooltip`); zero schema changes to `presets.json` (`MyPreset`) or `settings.json` (`UiSettings`).

**Testing**: `xunit` (`AliHaFFMPEG.Core.Tests`) + live `FlaUI.UIA3` click-through harness (`AliHaFFMPEG.UiTests`) with real `ffmpeg.exe`/`ffprobe.exe`.

**Target Platform**: Windows 10/11 desktop (`win-x64`, `HighDpiMode.SystemAware`, Dark Studio theme + OS `HighContrast` fallback).

**Project Type**: Existing 2-layer desktop application (`AliHaFFMPEG` WinForms UI over `AliHaFFMPEG.Core` domain library).

**Performance Goals**: `Quick` depth ~8-12s/file, `Balanced` ~15-25s/file on 1080p clips; `<= 3` sample slices extracted once per sampled video; immediate cancellation with `< 1s` cleanup of child processes and temporary slice files.

**Constraints**: No `System.Windows.Forms` in `AliHaFFMPEG.Core`; `ProcessStartInfo.ArgumentList` (`UseShellExecute = false`); `CultureInfo.InvariantCulture` + explicit `StringComparison`; strict containment inside `MinimumSize = 1040x680`; WCAG AA `>= 4.5:1` text contrast; zero em/en dashes in UI copy or docs.

**Scale/Scope**: Extends `QualityOptimizer.cs`, `ConversionSettings.cs`, `ConversionItem.cs`, `MainForm.cs` / `.Designer.cs`, adds `SmartAnalysisForm.cs` / `.Designer.cs`, updates `QualityOptimizerTests.cs`, `WinFormsClickThroughTests.cs`, and repository documentation.

## Constitution Check

*GATE: Checked against `.specify/memory/constitution.md` v1.0.0 before Phase 0 and re-checked post-design.*

| Principle | Gate Status | Compliance Plan |
|---|---|---|
| I. Preserve Existing Architecture & Stack | PASS | All probe scheduling, candidate generation, size/speed/VMAF-SSIM math, Pareto pruning, and representative sampling live in `AliHaFFMPEG.Core`; WinForms remains thin presentation/orchestration. |
| II. Reuse Existing Owners & Patterns | PASS | Extends `QualityOptimizer`, `ConversionSettings`, `CommandBuilder`, `CompatibilityChecker`, `QueueItem`, `MainForm`, and `ModernControls` / `WorkbenchTheme` without inventing parallel helper abstractions. |
| III. Zero Unjustified Dependencies | PASS | Uses only .NET 10 BCL types (`Stopwatch`, `List`, `ProcessRunner`). |
| IV. Backward Compatibility of Public APIs & Persistence | PASS | Only additive members on `QualityOptimizer`, `ConversionSettings` (`Clone()`), and `QueueItem`. Existing `FindOptimalCrfAsync`, `presets.json`, `settings.json`, and existing UI `AutomationId`s stay untouched. |
| V. Security, Process Trust & Permission Conventions | PASS | Uses `ProcessRunner.CaptureAsync` (`ArgumentList`), `CommandBuilder.BuildArguments` + `FfmpegArgValidator`, `ConfirmOverwrites`, and safe temp folder creation/cleanup. |
| VI. Avoid Unrelated Refactoring & Churn | PASS | Edits strictly scoped to Smart Analysis Core/UI/tests/docs. |
| VII. Minimal, Maintainable, Culture-Safe Changes | PASS | `CultureInfo.InvariantCulture`, explicit `StringComparison`, `IsDisposed`/`Disposing` + `converting` guards, `SystemEvents.UserPreferenceChanged` cleanup, Dark Studio + High Contrast theming, sequential `TabIndex`, accessible names. |
| VIII. Regression Tests for Modified Behavior | PASS | Unit tests in `QualityOptimizerTests.cs` + live `FlaUI.UIA3` integration in `WinFormsClickThroughTests.cs`. |
| IX. Validate Compatibility with Existing Consumers | PASS | Full Release build (`0` warnings/errors), `Core.Tests`, `UiTests`, Roslyn analyzers, and live screenshot check. |
| X. Ground Planning in Verified Repository Evidence | PASS | Grounded in `docs/architecture.md`, `docs/codebase-map.md`, `DESIGN.md`, `AGENTS.md`, `QualityOptimizer.cs`, `CommandBuilder.cs`, `MainForm.cs`, `MainForm.Designer.cs`, and `WinFormsClickThroughTests.cs`. |

## Project Structure

### Documentation (this feature)

```text
specs/007-smart-batch-analysis/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── smart-analysis-api.md
└── tasks.md             # Generated by /speckit-tasks
```

### Source Code (repository root)

```text
AliHaFFMPEG.Core/
├── ConversionSettings.cs     # Add Clone()
└── QualityOptimizer.cs       # Add multi-setting batch analysis, Pareto pruning, consensus & sampling

AliHaFFMPEG/
├── ConversionItem.cs         # Add OverrideSettings, OverrideLabel, OverrideSummaryTooltip
├── MainForm.cs               # Wire btnSmartAnalyze/btnClearOverrides, per-item overrides, conversion & size preview
├── MainForm.Designer.cs      # Add btnSmartAnalyze & btnClearOverrides in tlpQueueHeader
├── SmartAnalysisForm.cs      # Modal dialog for depth, >5 hybrid toggle, progress, file/option lists & apply actions
└── SmartAnalysisForm.Designer.cs

AliHaFFMPEG.Core.Tests/
└── QualityOptimizerTests.cs  # Unit & real-ffmpeg integration tests for Pareto pruning, consensus, sampling, batch analysis

AliHaFFMPEG.UiTests/
└── WinFormsClickThroughTests.cs # Layout containment + live click-through test for SmartAnalyze, Per-File, Shared & Clear

docs/
├── architecture.md
├── codebase-map.md
├── CHANGELOG.md
└── memory/
    ├── project.md
    └── lessons.md
README.md
```

**Structure Decision**: Existing 4-project solution (`AliHaFFMPEG`, `AliHaFFMPEG.Core`, `AliHaFFMPEG.Core.Tests`, `AliHaFFMPEG.UiTests`) with zero new projects or third-party dependencies.

## Complexity Tracking

No Constitution violations or exceptions required.

