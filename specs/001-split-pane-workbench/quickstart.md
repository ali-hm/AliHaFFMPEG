# Quickstart Validation Guide: Split-Pane Commercial Workbench UI

**Feature**: `001-split-pane-workbench`
**Date**: 2026-11-28

## Prerequisites

- Windows 10/11 (`x64`) with `.NET 10 SDK`
- `ffmpeg.exe` and `ffprobe.exe` available on `PATH` or next to built output for live conversion UI tests
- Python 3 (for `contrast-check.py`)

## Validation Steps

1. **Contrast Audit (WCAG AA >= 4.5:1)**:
   ```powershell
   python "$env:USERPROFILE\.agents\skills\antislop-human\contrast-check.py" "#F3F4F6" "#1C1E22"
   ```
   Verify all foreground/background color pairs documented in `DESIGN.md` pass normal text (`>= 4.5:1`).

2. **Clean Release Build & Analyzers**:
   ```powershell
   dotnet build AliHaFFMPEG.sln -c Release
   dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended
   ```
   Expected: `0` errors, `0` warnings on clean Release build.

3. **Core Unit & Integration Tests**:
   ```powershell
   dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
   ```
   Expected: all existing tests plus new `FfmpegArgValidator.ToggleExtraArg` regression tests pass.

4. **Live Desktop UI Automation (`FlaUI.UIA3`)**:
   ```powershell
   dotnet test AliHaFFMPEG.UiTests -c Release --no-build
   ```
   Expected: all click-through tests pass across empty states, UIA3 accessible names, sidebar preset filter/selection, `PresetBrowserForm`, `PresetNameForm`, quality mode toggles, warnings across tabs, quick-flag chips, command preview, `AboutForm`, multi-size layout containment (`MinimumSize`, intermediate resize, `Maximized`, modals), live conversion, cancel/retry, 2-pass MP4, and `settings.json` persistence.

5. **Visual Capture Check**:
   ```powershell
   pwsh ./scripts/capture-screenshots.ps1
   ```
   Inspect generated PNGs under `docs/screenshots/` to verify visual hierarchy, zero clipping/overlap, dark titlebar/controls, and clean typography.
