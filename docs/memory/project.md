# Project Memory Map (`AliHaFFMPEG`)

Fast orientation map for AI coding sessions. For full API catalogs, module inventories, and design specs, see the canonical references listed below rather than scanning the whole repository.

## Canonical References

- Governance & engineering principles: `.specify/memory/constitution.md`, `AGENTS.md`, `.github/copilot-instructions.md`
- Detailed architecture & contracts: `docs/architecture.md`
- Directory & change-impact index: `docs/codebase-map.md`
- Visual system & WCAG AA palette: `DESIGN.md`
- User & release workflow docs: `README.md`, `AliHaFFMPEG/publish commands.txt`

## Purpose & Stack

- **What it is:** Windows desktop GUI (`AliHa FFMPEG`, `<Version>3.1.0</Version>`) over external `ffmpeg.exe` and `ffprobe.exe` for single/batch media conversion, presets, live progress/ETA, hardware encoder probing, and self-updates.
- **Stack:** `.NET 10` (`net10.0` Core + `net10.0-windows` WinForms, `Nullable=disable`), pure .NET BCL with `0` third-party runtime NuGet packages. Tests use `xunit` `2.9.2` (`AliHaFFMPEG.Core.Tests`, 331 tests) and `FlaUI.UIA3` `5.0.0` (`AliHaFFMPEG.UiTests`, 10 tests).

## Architecture & Component Boundaries

- **Strict two-layer split:** `AliHaFFMPEG` (thin stateful WinForms UI) -> `AliHaFFMPEG.Core` (UI-free static services & DTOs). Core has `0` UI references and `0` dependency cycles.
- **Entry points:** `AliHaFFMPEG/Program.cs` (`STAThread`, `HighDpiMode.SystemAware`, `SystemColorMode.Dark`/`Classic`, global exception hooks) -> `MainForm` (split-pane workbench with left preset sidebar + 6-tab parameter inspector `General` / `Video` / `Audio` / `Subtitle` / `Advanced` / `Command & Log`), `WorkbenchTheme` + `ModernControls` (Dark Studio palette + pure `.NET 10` custom-painted controls including `ModernListBox` + native `uxtheme` dark scrollbars + OS High Contrast fallback), and modal dialogs (`AboutForm`, `PresetBrowserForm`, `PresetNameForm`, `SmartAnalysisForm`).
- **Key runtime flows:**
  - *Startup:* `Program.cs` enforces single-instance `Mutex`/Named Pipe forwarding per `PresetsDir` (`SingleInstanceChannel`) and passes CLI paths to `MainForm_Load`, which loads `presets.json`/`settings.json`, enqueues initial media files/folders, and triggers async encoder/GPU probes (`EncoderCatalog`) and silent release check (`UpdateChecker`).
  - *Drag-and-drop & Explorer menu:* Whole-workbench drag-and-drop queues supported media recursively across every non-destination surface while dropping a single folder onto `txtDestFolder` assigns the output directory (`ContainerCatalog.ExpandMediaPaths` / `TryResolveSingleFolderDrop`). `AboutForm` offers opt-in Explorer context menu registration (`ExplorerContextMenu`) combining classic `HKCU\Software\Classes` verbs with Windows 11 top-level `IExplorerCommand` COM sparse-package integration (`SparsePackageManager`, `ExplorerCommandServer`, `-Embedding` + unpackaged Explorer `IShellWindows` launch).
  - *Inspection, queue estimation & Smart Analysis:* `txtFilePath_TextChanged` (100ms debounce) -> `MediaInfoReader.GetMediaInfoAsync` -> `CommandBuilder.BuildArguments` + `CompatibilityChecker.Validate` + `CompatibilityChecker.GetOptimizationHints`. Queued items run serialized background `ffprobe` inspection (`RunQueueProbeLoopAsync`) and compute live `Est. / Output` projections (`CommandBuilder.EstimateOutputSize`, `MediaInfoReader.FormatCompactSavings`) updated whenever settings change; `lstQueue` tracks `ClientSizeChanged` so `colFile` stays inside the viewport without spurious horizontal scrollbars. Queue header **Smart Analyze** (`SmartAnalysisForm`, `QualityOptimizer.AnalyzeBatchOptionsAsync`) compares multi-codec/container sample slices (`Quick`/`Balanced`/`Thorough`, 3-file representative sampling for >5 files) and attaches per-file `QueueItem.OverrideSettings` or applies one shared setting to main tabs.
  - *Execution:* `btnConvert_Click` -> output planning + UNC/`ConfirmOverwrites` check -> optional `QualityOptimizer.FindOptimalCrfAsync` sample search (`AutoOptimal`) + single-pass or 2-pass `RunFfmpegAsync` (`-progress pipe:1`, `ProgressParser`, rolling log, `logs\`, per-row `OutputSizeBytes` & size-savings summary, optional `shutdown.exe` / notify).
  - *Updates & tools:* `AboutForm` -> `UpdateChecker` (`api.github.com`) / `FfmpegManager` (`BtbN/FFmpeg-Builds`) -> `Downloader` (HTTPS streaming + SHA256 + rollback) -> `AppUpdater` (batch script).

## Storage, Auth & External Integrations

- **Database:** None.
- **Authentication / RBAC:** None (local unprivileged desktop app; enforces CLI, path, HTTPS, SHA256, and zip-extraction security boundaries instead).
- **Local persistence (`MainForm.PresetsDir`):** `%APPDATA%\AliHaFFMPEG` (or rooted `ALIHA_DATA_DIR`, used by `UiTests`):
  - `presets.json` (custom `MyPreset` dictionary, `OrdinalIgnoreCase`), written atomically via `AppUpdater.WriteFileAtomically`.
  - `settings.json` (`DestFolder`, `ShutdownWhenDone`, `NotifyWhenDone`, optional non-default `UpdateRepository`), backed up as `.corrupt-<UTCtimestamp>` with user warning on parse failure.
  - `logs\`: per-job logs capped at newest `100` files.
- **External integrations:** `ffmpeg.exe` / `ffprobe.exe` (external GPL binaries, never bundled), GitHub Releases API (`ali-hm/AliHaFFMPEG`, `BtbN/FFmpeg-Builds`), Windows OS helpers (`cmd.exe`, `powershell.exe`, `xcopy.exe`, `explorer.exe`, `shutdown.exe` anchored to system dirs).

## Build, Test & Release Commands

```powershell
dotnet build AliHaFFMPEG.sln -c Release
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
dotnet test AliHaFFMPEG.UiTests -c Release --no-build
```

- **Roslyn analyzer check:** `dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`
- **Single-file publish:** `dotnet publish AliHaFFMPEG/AliHaFFMPEG.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true /p:PublishTrimmed=false /p:DebugType=none -o publish`
- **CI / Releases:** `.github/workflows/build-and-test.yml` (PR/push CI running Core + FlaUI UI tests), `.github/workflows/release.yml` (tag/dispatch publish), `scripts/release.ps1` (`-Mode Local|Remote` with optional `-Version` / `-Bump Auto|Major|Minor|Patch`), `scripts/Get-NextVersion.ps1` (Conventional Commits SemVer resolver), `scripts/Get-ReleaseNotes.ps1`. Note: remote GitHub Actions workflows and live public GitHub fetches are not runnable offline in local test runs.
