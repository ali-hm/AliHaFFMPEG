# Validation Quickstart: Modernized Workbench Controls and Tab Layout

## Prerequisites

- `.NET 10` SDK (`net10.0` + `net10.0-windows`)
- Windows 10/11 desktop session with `ffmpeg.exe` available on `PATH` or installed tool folder (for `AliHaFFMPEG.UiTests`)
- Python 3 (for `antislop-human/contrast-check.py`)

## Build & Test Validation

```powershell
dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
dotnet test AliHaFFMPEG.UiTests -c Release --no-build
```

Expected:
- Build completes with `0` warnings and `0` errors.
- All `AliHaFFMPEG.Core.Tests` pass (`306/306`).
- All `AliHaFFMPEG.UiTests` pass (`8/8`), exercising `General`, `Video`, `Audio`, `Subtitle`, `Advanced`, `Command & Log`, custom controls, modals, drag-drop, and live conversion.

## Visual & Contrast Verification

```powershell
powershell -ExecutionPolicy Bypass -File ./scripts/capture-screenshots.ps1
```

Inspect generated PNGs in `docs/screenshots/` (`general-tab.png`, `video-tab.png`, `audio-tab.png`, `subtitle-tab.png`, `advanced-tab.png`, `command-and-log.png`) to confirm:
- `General` opens by default with `Output Format`, `Output Name`, `Trim Start`, `Trim End`.
- Zero light-grey tab background or bright column headers.
- Disabled inputs (`Video Bitrate`, `Target Size`) render dark matte with readable text.
- Rounded buttons, dark dropdowns, checkboxes, and progress bar render cleanly at `100%` and resized widths.
