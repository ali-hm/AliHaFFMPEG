# Validation Quickstart (`006-queue-size-estimate`)

## 1. Build & Core Tests

```powershell
dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
```

Expected: `0` compiler/analyzer warnings, all `AliHaFFMPEG.Core.Tests` passing including new `OutputSizeEstimator` and queue size formatting tests across cultures (`sv-SE`, `de-DE`, `en-US`).

## 2. Live UI Automation (`FlaUI.UIA3`)

```powershell
dotnet test AliHaFFMPEG.UiTests -c Release --no-build
```

Expected:
- `ClickThrough_LayoutContainment_AcrossTabs_WindowSizes_AndModals` passes at `Minimum(1040x680)` (both normal and with warnings active), `Default(1240x710)`, and `Maximized` with zero `Video` containment failures.
- Queue tests confirm 3 columns (`File`, `Est. / Output`, `Status`), live estimate updates across modes (`CRF`, `Target Size`, `Auto Optimal`, `mp3`), and exact actual output size display after conversion.

## 3. Version 3.0.0 Publish, Screenshot Verification & Visual Scrollbar Audit

```powershell
dotnet publish AliHaFFMPEG/AliHaFFMPEG.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true /p:PublishTrimmed=false /p:DebugType=none -o publish
powershell -NoProfile -ExecutionPolicy Bypass -File ./scripts/capture-screenshots.ps1
```

Expected:
- `AliHaFFMPEG.exe` titlebar & `About` report `v3.0.0`.
- Visual inspection of `docs/screenshots/*.png` (and temporary overflow screenshot of `lstQueue` / `lstBuiltInPresets` with 10+ items) confirms dark native scrollbars, clean 3-column queue header, and clean 6-row `Video` tab alignment.
