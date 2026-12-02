# Project Memory Map (`AliHaFFMPEG`)

Fast orientation map for AI coding sessions. For full API catalogs, module inventories, and design specs, see the canonical references listed below rather than scanning the whole repository.

## Canonical References

- Governance & engineering principles: `.specify/memory/constitution.md`, `AGENTS.md`, `.github/copilot-instructions.md`
- Detailed architecture & contracts: `docs/architecture.md`
- Directory & change-impact index: `docs/codebase-map.md`
- Visual system & WCAG AA palette: `DESIGN.md`
- User & release workflow docs: `README.md`, `AliHaFFMPEG/publish commands.txt`

## Purpose & Stack

- **What it is:** Windows desktop GUI (`AliHa FFMPEG`, `<Version>3.2.0</Version>`) over external `ffmpeg.exe` and `ffprobe.exe` for single/batch media conversion, presets, live progress/ETA, hardware encoder probing, and self-updates.
- **Stack:** `.NET 10` (`net10.0` Core + `net10.0-windows` WinForms, `Nullable=disable`), pure .NET BCL with `0` third-party runtime NuGet packages. Tests use `xunit` `2.9.2` (`AliHaFFMPEG.Core.Tests`, 385 tests) and `FlaUI.UIA3` `5.0.0` (`AliHaFFMPEG.UiTests`, 20 tests).

## Architecture & Component Boundaries

- **Strict two-layer split:** `AliHaFFMPEG` (thin stateful WinForms UI) -> `AliHaFFMPEG.Core` (UI-free static services & DTOs). Core has `0` UI references and `0` dependency cycles.
- **Entry points:** `AliHaFFMPEG/Program.cs` (`STAThread`, `HighDpiMode.SystemAware`, `SystemColorMode.Dark`/`Classic`, global exception hooks) -> `MainForm` (split-pane workbench with left preset sidebar + 6-tab parameter inspector `General` / `Video` / `Audio` / `Subtitle` / `Advanced` / `Command & Log`), `WorkbenchTheme` + `ModernControls` (Dark Studio palette + pure `.NET 10` custom-painted controls including `ModernListBox` + native `uxtheme` dark scrollbars + OS High Contrast fallback), and modal dialogs (`AboutForm`, `PresetBrowserForm`, `PresetNameForm`, `SmartAnalysisForm`, `RepairMediaForm`).
- **Key runtime flows:**
  - *Startup:* `Program.cs` enforces single-instance `Mutex`/Named Pipe forwarding per `PresetsDir` (`SingleInstanceChannel`) and passes CLI paths to `MainForm_Load`, which loads `presets.json`/`settings.json`, enqueues initial media files/folders, and triggers async encoder/GPU/filter probes (`EncoderCatalog` including `DetectedRigayaTools` for `NativeGpuBackend`) and silent release check (`UpdateChecker`).
  - *Drag-and-drop & Explorer menu:* Whole-workbench drag-and-drop queues supported media recursively across every non-destination surface while dropping a single folder onto `txtDestFolder` assigns the output directory (`ContainerCatalog.ExpandMediaPaths` / `TryResolveSingleFolderDrop`). `AboutForm` offers opt-in Explorer context menu registration (`ExplorerContextMenu`) combining classic `HKCU\Software\Classes` verbs with Windows 11 top-level `IExplorerCommand` COM sparse-package integration (`SparsePackageManager`, `ExplorerCommandServer`, `-Embedding` + unpackaged Explorer `IShellWindows` launch), plus hardware-gated optional Rigaya `NVEncC`/`QSVEncC`/`VCEEncC` discovery, browse/clear, and verified GitHub download controls.
  - *Inspection, queue estimation & Smart Analysis:* `txtFilePath_TextChanged` (100ms debounce) -> `MediaInfoReader.GetMediaInfoAsync` (including `ColorPrimaries`/`ColorSpace`, packet-header `GetKeyframeTimestampsAsync`, and `DetectSceneCutsAsync`) -> `CommandBuilder.BuildArguments` + `CompatibilityChecker.Validate` + `CompatibilityChecker.GetOptimizationHints`. Queued items run parallel background `ffprobe` inspection (`RunQueueProbeLoopAsync`, 4 slots), flagging broken/missing-`moov` inputs with `RepairDiagnosis` (`pnlRepairAlert` -> `RepairMediaForm`) and computing live `Est. / Output` projections (`CommandBuilder.EstimateOutputSize`, `MediaInfoReader.FormatCompactSavings`); `lstQueue` tracks `ClientSizeChanged` so `colFile` stays inside the viewport without spurious horizontal scrollbars. Queue header **Smart Analyze** (`SmartAnalysisForm`, `QualityOptimizer.AnalyzeBatchOptionsAsync`) uses parallel slice extraction, overlapped encode + scoring lanes, `XPSNR` in `Quick` depth, odd `libvmaf` subsampling (`5/3/1`), 10-bit candidates in `Balanced` depth, and multi-threaded `libvmaf`.
  - *Media Repair:* Toolbar **Repair...** (`btnRepairMedia`) or queue **Repair Broken...** (`btnRepairBroken`) opens `RepairMediaForm`, which calls `MediaRepair.DiagnoseAsync` and `MediaRepair.RepairAsync` (auto-escalating Tier 1 lossless remux, Tier 2 tolerant re-encode + async resync, Tier 3 healthy track salvage / raw Annex-B re-wrap, and pure-.NET ISO BMFF `mdat` H.264/HEVC + ADTS AAC carving with a same-device reference MP4/MOV clip for `moov`-less files, verifying playability before atomically promoting `<name>_repaired.<ext>`).
  - *Execution:* `btnConvert_Click` -> output planning + UNC/`ConfirmOverwrites` check -> bounded parallel worker pool (`ResolveAutoConcurrency` / `cmbWorkerConcurrency` calibrated with empirical `Benchmark...`, automatic GPU session-limit step-down retry, and `ProcessRunner.ApplyExecutionScheduling` EcoQoS bypass / opt-in `Background mode`) -> optional Rigaya Turbo GPU execution (`NativeGpuBackend.TryBuildConversionPlan` -> `RunRigayaForItemAsync` with automatic transparent FFmpeg fallback) or FFmpeg execution with zero-copy GPU decode/scale (`EncoderCapabilities` + CPU fallback retry), GPU quality/split/deinterlace tuning, HDR preservation/tone-mapping (`chkHdrToneMap`), staged `.aliha_tmp_*` bloat guard (`chkKeepOriginalIfLarger` -> `QueueStatus.KeptOriginal`), two-pass EBU R128 `loudnorm` (`chkTwoPassLoudnorm` + `-ar`), `AutoOptimal` or 2-pass video encoding, or opt-in direct-seek LPT keyframe/scene-cut chunking (`cmbChunkingMode`: `FastKeyframe`, `SceneCut`, `SceneCutTargetQuality` -> `TryRunChunkedEncodeAsync` + lossless concat) -> isolated per-item logs, atomic `queue-state.json` recovery (`QueueRecoveryManifest` with `UseDirectSeek`/`ChunkSpans`/`PerSceneCrf`), and optional `shutdown.exe` / notify.
  - *Updates & tools:* `AboutForm` -> `UpdateChecker` (`api.github.com`) / `FfmpegManager` (`BtbN/FFmpeg-Builds`) / `NativeGpuBackend` (`rigaya/NVEnc`, `QSVEnc`, `VCEEnc`) -> `Downloader` (HTTPS streaming + SHA256 + rollback; `System32\tar.exe` pre-validated `.7z` extraction) -> `AppUpdater` (batch script).

## Storage, Auth & External Integrations

- **Database:** None.
- **Authentication / RBAC:** None (local unprivileged desktop app; enforces CLI, path, HTTPS, SHA256, and archive-extraction security boundaries instead).
- **Local persistence (`MainForm.PresetsDir`):** `%APPDATA%\AliHaFFMPEG` (or rooted `ALIHA_DATA_DIR`, used by `UiTests`):
  - `presets.json` (custom `MyPreset` dictionary, `OrdinalIgnoreCase`), written atomically via `AppUpdater.WriteFileAtomically`.
  - `settings.json` (`DestFolder`, `ShutdownWhenDone`, `NotifyWhenDone`, `PreventUpscale`, `WorkerConcurrency`, `HardwarePipeline`, `HdrMode`, `KeepOriginalIfLarger`, `ChunkedParallel`, `ChunkingMode`, `BackgroundMode`, `GpuQuality`, `GpuSplitEncode`, `GpuDeinterlace`, `PerceptualHevc`, `Av1FastDecode`, `Mp4FastStart`, `PerceptualMetric`, `TurboGpuBackend`, `UseMultiGpuVendorFeature`, rooted `NvEncCPath`/`QsvEncCPath`/`VceEncCPath`, `LastRepairTier`, `LastRepairContainer`, rooted `LastRepairReferencePath`, optional non-default `UpdateRepository`), backed up as `.corrupt-<UTCtimestamp>` with user warning on parse failure.
  - `queue-state.json` (`QueueRecoveryManifest` atomic unfinished-queue and chunk checkpoint store with startup `Restore` / `Discard` recovery and safe `aliha_chunks_*` cleanup).
  - `tools\<Vendor>\`: managed optional Rigaya executables installed via `AboutForm`.
  - `logs\`: per-job logs capped at newest `100` files.
- **External integrations:** `ffmpeg.exe` / `ffprobe.exe` (external GPL binaries, never bundled), optional Rigaya `NVEncC64.exe`/`QSVEncC64.exe`/`VCEEncC64.exe`, GitHub Releases API (`ali-hm/AliHaFFMPEG`, `BtbN/FFmpeg-Builds`, `rigaya/*`), Windows OS helpers (`cmd.exe`, `powershell.exe`, `xcopy.exe`, `explorer.exe`, `shutdown.exe`, `tar.exe` anchored to system dirs).

## Build, Test & Release Commands

```powershell
dotnet build AliHaFFMPEG.sln -c Release
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
```

- **On-demand live UI tests (excluded from dev/`push` pipelines):** `dotnet test AliHaFFMPEG.UiTests -c Release --no-build` (or manual CI `workflow_dispatch`)

- **Roslyn analyzer check:** `dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`
- **Single-file publish:** `dotnet publish AliHaFFMPEG/AliHaFFMPEG.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true /p:PublishTrimmed=false /p:DebugType=none -o publish`
- **CI / Releases:** `.github/workflows/build-and-test.yml` (PR/push CI running Core + FlaUI UI tests), `.github/workflows/release.yml` (tag/dispatch publish), `scripts/release.ps1` (`-Mode Local|Remote` with optional `-Version` / `-Bump Auto|Major|Minor|Patch`), `scripts/Get-NextVersion.ps1` (Conventional Commits SemVer resolver), `scripts/Get-ReleaseNotes.ps1`. Note: remote GitHub Actions workflows and live public GitHub fetches are not runnable offline in local test runs.
