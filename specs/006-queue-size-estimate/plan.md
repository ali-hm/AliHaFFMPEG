# Implementation Plan: Queue Output Size Estimation, Dark Scrollbars, and Responsive Video Layout

**Branch**: `master` (`specs/006-queue-size-estimate`) | **Date**: 2026-11-28 | **Spec**: [spec.md](spec.md)

## Summary

Resolve the `Minimum(1040x680)` `Video.cmbTune` container overflow seen on GitHub Actions `windows-latest`, apply Windows native dark scrollbars (`DarkMode_Explorer`) across queue/preset lists and log views, add per-file live estimated and post-encode output file size display in a new `Est. / Output` queue column (backed by pure Core estimation logic and non-blocking background probing), and ship local version bump `3.0.0` with verified Release/single-file build and refreshed screenshots.

## Technical Context

**Language/Version**: C# / `.NET 10` (`net10.0` Core library, `net10.0-windows` WinForms UI)
**Primary Dependencies**: .NET 10 BCL only in app/core (`xunit` in `Core.Tests`, `FlaUI.UIA3` in `UiTests`)
**Storage**: Existing `%APPDATA%\AliHaFFMPEG` / `ALIHA_DATA_DIR` (`presets.json`, `settings.json`, `logs\`); no new persistent schema
**Testing**: `AliHaFFMPEG.Core.Tests` (xUnit) + `AliHaFFMPEG.UiTests` (`FlaUI.UIA3` against live `AliHaFFMPEG.exe` + `ffmpeg.exe`)
**Target Platform**: Windows 10/11 x64 (`HighDpiMode.SystemAware`, Dark Studio + High Contrast modes)
**Project Type**: Windows Desktop WinForms app (`AliHaFFMPEG`) + pure Core library (`AliHaFFMPEG.Core`)
**Performance Goals**: Instant UI estimate updates (`< 10ms` per queue batch); serialized background `ffprobe` for queued files without blocking UI thread
**Constraints**: Zero em/en dashes, WCAG AA `>= 4.5:1` contrast, preserve `AutomationId`s and public API compatibility
**Scale/Scope**: Desktop batch queues (`1` to `500+` files), `21` built-in presets, `17` containers

## Constitution Check

*GATE: Passed pre-design and post-design checks.*

- **I. Architecture**: Estimation math lives purely in `AliHaFFMPEG.Core` (`CommandBuilder.EstimateOutputSize`, `MediaInfoReader.FormatCompactSavings`), zero WinForms refs.
- **II. Reuse Existing Owners**: Extends `CommandBuilder`, `MediaInfoReader`, `ModernControls`, `WorkbenchTheme`, `QueueItem`, `MainForm`, and existing test files (`MoreCommandBuilderTests`, `ParserTests`, `WinFormsClickThroughTests`). Introduces only `ModernListBox` subclass inside `ModernControls.cs` alongside `ModernListView`/`ModernRichTextBox` (needed to apply `OnHandleCreated` dark scrollbar theme safely on `ListBox`).
- **III. Zero Dependencies**: BCL + `uxtheme.dll` system P/Invoke only.
- **IV. Backward Compatibility**: `QueueItem` properties are additive nullable; existing `CommandBuilder.Build*` and `MediaInfoReader` signatures stay intact; all existing `AutomationId`s preserved.
- **V. Security & Concurrency**: Background queue probing uses existing `MediaInfoReader.GetMediaInfoAsync` (`ArgumentList`, timeout, cancellation), guards `IsDisposed || Disposing` and `converting`, and checks `QueueItem` membership before applying results.
- **VI-X. Minimal Diff / Quality / Docs / Validation**: All UI changes verified via live `FlaUI.UIA3` click-through and refreshed screenshots.

## Project Structure

### Documentation (this feature)

```text
specs/006-queue-size-estimate/
├── spec.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── core-ui-contract.md
├── checklists/
│   └── requirements.md
└── plan.md
```

### Source Code Layout

```text
AliHaFFMPEG.Core/
├── CommandBuilder.cs            # Add OutputSizeEstimate + EstimateOutputSize(...)
└── MediaInfoReader.cs           # Add FormatCompactSavings(...) helper

AliHaFFMPEG/
├── AliHaFFMPEG.csproj           # Bump <Version>2.2.0</Version> -> 3.0.0
├── ModernControls.cs            # Add ApplyDarkScrollbars (uxtheme DarkMode_Explorer), ModernListBox, update ModernListView column 2 status dot
├── WorkbenchTheme.cs            # Apply dark scrollbars to ListBox/TabPage/Modern controls cleanly
├── ConversionItem.cs            # Add InputSizeBytes, OutputSizeBytes, ProbeAttempted
├── MainForm.Designer.cs         # Add colEstimatedSize, compact 6-row tlpVideoGrid, 26F/74F tlpRightMain
└── MainForm.cs                  # Queue size column binding/sizing, background queue probe, live estimate refresh

AliHaFFMPEG.Core.Tests/
└── MoreCommandBuilderTests.cs   # Unit tests for EstimateOutputSize across all modes/cultures/edge cases

AliHaFFMPEG.UiTests/
└── WinFormsClickThroughTests.cs # Verify 1040x680 Video containment (even with warnings), 3-column queue estimates + actual post-encode size

docs/ & root docs
├── README.md, DESIGN.md, docs/architecture.md, docs/codebase-map.md, docs/memory/project.md, docs/CHANGELOG.md
└── docs/screenshots/*.png       # Retaken from v3.0.0 Release build
```

## Complexity Tracking

No constitution violations; no extra projects, external packages, or speculative abstractions needed.
