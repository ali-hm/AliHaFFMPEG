# Repository Architecture & Technical Analysis

**Repository:** `ali-hm/AliHaFFMPEG` (`D:\projects\AliHaFFMPEG`)
**Analyzed Revision:** `441ffc7` (`master`)
**Verification Basis:** Direct inspection of solution/project files, all `C#`, PowerShell, and workflow sources, `codebase-memory-mcp` static graph, and execution of the Release build and test suites.

---

## 1. Technology Stack & Framework Versions

### Verified Facts

| Layer | Technology / Package | Version / Target | Source Evidence |
|---|---|---|---|
| Core library | .NET / C# (`Microsoft.NET.Sdk`) | `net10.0`, `ImplicitUsings=enable`, `Nullable=disable` | `AliHaFFMPEG.Core/AliHaFFMPEG.Core.csproj` |
| Desktop UI | .NET WinForms (`Microsoft.NET.Sdk`, `WinExe`) | `net10.0-windows`, `UseWindowsForms=true`, `Nullable=disable`, `<Version>3.1.0</Version>` | `AliHaFFMPEG/AliHaFFMPEG.csproj` |
| Core unit tests | `Microsoft.NET.Test.Sdk`, `xunit`, `xunit.runner.visualstudio` | `17.12.0`, `2.9.2`, `2.8.2` on `net10.0` | `AliHaFFMPEG.Core.Tests/AliHaFFMPEG.Core.Tests.csproj` |
| UI automation tests | `FlaUI.UIA3`, `Microsoft.NET.Test.Sdk`, `xunit`, `xunit.runner.visualstudio` | `5.0.0`, `17.12.0`, `2.9.2`, `2.8.2` on `net10.0-windows` | `AliHaFFMPEG.UiTests/AliHaFFMPEG.UiTests.csproj` |
| Core / UI runtime dependencies | .NET BCL only (0 third-party NuGet packages) | `System.Text.Json`, `System.Net.Http`, `System.IO.Compression`, `System.Security.Cryptography`, `Microsoft.Win32.SystemEvents` | `AliHaFFMPEG.Core.csproj`, `AliHaFFMPEG.csproj` |
| External media engine | `ffmpeg.exe` & `ffprobe.exe` (GPL) | Runtime external binaries (not bundled in repo) | `AliHaFFMPEG.Core/FfmpegLocator.cs`, `Downloader.cs`, `README.md` |
| Build / Release tooling | PowerShell (`pwsh`), GitHub CLI (`gh`), GitHub Actions (`windows-latest`, `dotnet-version: 10.0.x`) | `.github/workflows/*.yml`, `scripts/*.ps1` | `.github/workflows/build-and-test.yml`, `release.yml`, `scripts/release.ps1` |

---

## 2. Solution & Project Structure

Defined in `AliHaFFMPEG.sln` with `Debug` and `Release` configurations across `Any CPU`, `x64`, and `x86`:

1. `AliHaFFMPEG.Core`: Pure domain logic, FFmpeg/FFprobe CLI construction and parsing, validation, process execution, HTTPS downloaders, Windows Explorer shell COM/packaging integration (`AllowUnsafeBlocks`), and self-update helpers. Grants internal access to `AliHaFFMPEG` and `AliHaFFMPEG.Core.Tests` via `<InternalsVisibleTo>`.
2. `AliHaFFMPEG`: Thin Windows Forms desktop client referencing `AliHaFFMPEG.Core`. Embeds `app.ico` (`AliHaFFMPEG.app.ico`) and `Assets\StoreLogo.png` (`AliHaFFMPEG.StoreLogo.png`), generates `AppxManifest.xml` / `AliHaFFMPEG.msix` sidecars via `scripts/Build-SparsePackage.ps1`, and configures single-file self-contained `win-x64` publishing (`PublishSingleFile=true`, `IncludeNativeLibrariesForSelfExtract=true`, `PublishTrimmed=false`, `DebugType=none`).
3. `AliHaFFMPEG.Core.Tests`: Headless xUnit suite referencing `AliHaFFMPEG.Core`.
4. `AliHaFFMPEG.UiTests`: Live Windows UI Automation (`FlaUI.UIA3`) suite referencing `AliHaFFMPEG` and launching the compiled `AliHaFFMPEG.exe`.

---

## 3. Application Architecture & Module Boundaries

### Architectural Pattern

The codebase maintains a strict two-layer separation: **thin stateful WinForms UI (`AliHaFFMPEG`)** over **stateless/pure, UI-free domain logic (`AliHaFFMPEG.Core`)**. Static call-graph inspection via `codebase-memory-mcp` confirms `0` dependency cycles: `AliHaFFMPEG.Core` holds zero references to `System.Windows.Forms` or UI types.

```mermaid
flowchart TD
    UI["AliHaFFMPEG (WinForms)\nProgram, MainForm, AboutForm, PresetBrowserForm, PresetNameForm, SmartAnalysisForm, RepairMediaForm"]
    CORE["AliHaFFMPEG.Core\nCommandBuilder, CompatibilityChecker, MediaRepair, Catalogs, Parsers, Validators, Updaters"]
    TESTS["AliHaFFMPEG.Core.Tests (xUnit)"]
    UITESTS["AliHaFFMPEG.UiTests (FlaUI.UIA3)"]
    PROCS["External Tools\nffmpeg.exe, ffprobe.exe, cmd.exe, explorer.exe, shutdown.exe"]
    NET["GitHub HTTPS API & Release Assets"]
    FS["Filesystem\n%APPDATA%\\AliHaFFMPEG, Temp, Media Folders"]

    UI --> CORE
    TESTS --> CORE
    UITESTS --> UI
    CORE --> PROCS
    CORE --> NET
    UI --> PROCS
    UI --> FS
    CORE --> FS
```

### Module Responsibilities

- **Command & Domain (`AliHaFFMPEG.Core`):**
  - `ConversionSettings` / `QualityMode` (`Crf`, `Bitrate`, `TargetSizeMb`, `AutoOptimal`) / `QualityTargetLevel` / `WorkerConcurrencyMode` / `HardwarePipelineMode` / `HdrHandlingMode` / `MyPreset`: Plain DTOs decoupling UI state from command generation and JSON persistence, with `ConversionSettings.Clone()` for isolated per-file smart overrides.
  - `CommandBuilder`: Validates settings, plans workload-aware worker concurrency (`ResolveAutoConcurrency`, `IsGpuSessionLimitError`), emits zero-copy GPU decode/scale (`-hwaccel` + `scale_cuda`/`scale_qsv`/`vpp_amf`, `IsGpuDecodeError`), upgrades NVENC (`-multipass fullres`), AMF (`-rc qvbr -preanalysis 1`), and QSV (`-extbrc 1 -look_ahead_depth 40`), preserves 10-bit HDR metadata or injects `zscale`/`tonemap=hable` (`libplacebo` fallback) SDR tone-mapping, merges `-svtav1-params`, supports two-pass EBU R128 `loudnorm` (`LoudnormStats`, `TryParseLoudnormJson`, `BuildLoudnormPass1Arguments`), supports `libvvenc` and Windows Media Foundation `*_mf` encoders, plans keyframe-aligned chunked parallel encoding (`CanUseChunkedEncoding`, `SelectChunkSplitTimes`, `BuildChunkSplitArguments`, `BuildChunkEncodeArguments`, `BuildChunkConcatArguments`), calculates 2-pass target bitrates (`ComputeTargetBitrate`), emits structured `ProcessStartInfo.ArgumentList` lists (`BuildArguments`), and estimates output sizes (`EstimateOutputSize`).
  - `QueueRecoveryManifest` / `QueueRecoveryItem` / `ChunkCheckpointState`: Atomic `queue-state.json` recovery models (`version: 1`) with `IsSafeChunkWorkDir` validation confining temporary chunk deletion strictly to `aliha_chunks_*` directories inside `Path.GetTempPath()`.
  - `QualityOptimizer`: Performs bounded sample-based binary CRF search (`FindOptimalCrfAsync`, <= 6 trials across 1..3 short sample slices) with parallel slice extraction, overlapped encode + async scoring lanes, pre-scaled references, and multi-threaded/subsampled `libvmaf` targeting `QualityTargetLevel` thresholds (`High ~95`, `Balanced ~93`, `Compact ~90` VMAF, with automatic `ssim` fallback), plus pre-convert multi-setting sample analysis (`AnalyzeBatchOptionsAsync`, including 10-bit HEVC/AV1 candidates in `Balanced` depth and `*_mf` fallback) while guaranteeing temp cleanup and immediate cancellation.
  - `CompatibilityChecker`: Non-blocking validator returning warnings (`Validate`) for codec/container/subtitle/filter/pixel-format conflicts and unexpected positional `ExtraArgs` tokens, plus `GetOptimizationHints` for source bloat, low video bitrate budgets, and 10-bit HDR to 8-bit color loss.
  - `ContainerCatalog`, `EncoderCatalog`, `BuiltInPresets`: Authoritative lists of supported containers (`17`), input extensions (`48`), recursive non-reparse media intake (`ExpandMediaPaths`, `TryResolveSingleFolderDrop`), preferred software encoders, hardware encoder + `libvmaf` filter probing (`DetectFiltersAsync`, `ProbeWorkingHardwareEncodersAsync`), and `21` built-in presets.
  - `ExplorerContextMenu`, `SparsePackageManager`, `ExplorerCommandServer`, `ExplorerSelectionEvaluator`, `SingleInstanceChannel`: Per-user (`HKCU\Software\Classes`) Windows Explorer shell verb registration/repair/uninstall (`Directory` + `SystemFileAssociations`), Windows 11 Sparse Package manifest/`.msix` sidecar building (`AppxPackaging.dll`) and deployment (Developer Mode silent or elevated `-AllowUnsigned`), out-of-proc STA `IExplorerCommand` COM `-Embedding` server, and `PresetsDir`-scoped named pipe single-instance launch forwarding.
  - `MediaInfoReader`, `ProgressParser`, `TimeParser`: Parse `ffprobe` JSON (`-of json`), format compact size/ratio summaries (`FormatCompactSavings`), parse `ffmpeg -progress pipe:1` key-value telemetry, and parse user trim strings.
  - `MediaRepair`: Diagnoses broken/truncated containers and missing-`moov` MP4/MOV recordings (`DiagnoseAsync`, `ClassifyProbeResult`, `ScanIsoBmffStructure`), executes non-destructive escalating recovery (`Tier1LosslessRemux`, `Tier2TolerantReencode`, `Tier3StreamSalvage`, `ReferenceMoovRecovery`), verifies output decodability (`VerifyPlayableAsync`), and carves H.264/HEVC `mdat` NAL units plus best-effort ADTS AAC streams using pure-.NET ISO BMFF inspection guided by a healthy reference clip.
- **Process, Validation & Updater (`AliHaFFMPEG.Core`):**
  - `FfmpegArgValidator`: Validates option tokens, bitrates, FPS, scale height, CRF, free-text `ExtraArgs` tokenization, and `ToggleExtraArg` flag toggling.
  - `FfmpegLocator`: Searches `AppContext.BaseDirectory` then fully qualified `PATH` directories for `ffmpeg.exe` / `ffprobe.exe`.
  - `ProcessRunner`: Asynchronous subprocess executor with concurrent bounded (`2 MB`) pipe draining, timeouts, and cancellation.
  - `UpdateChecker`, `Downloader`, `FfmpegManager`, `AppUpdater`, `AppVersion`: GitHub release discovery, HTTPS streaming downloads, archive extraction with zip-slip/byte/entry/DLL guards + rollback, and batch-based self-update orchestration.
- **Desktop UI (`AliHaFFMPEG`):**
  - `Program`: Sets `HighDpiMode.SystemAware`, handles `-Embedding` COM host entry (spawning `MainForm` unpackaged via Explorer shell `IShellWindows` + `SingleInstanceChannel` pipe forwarding), initializes visual styles, `SetCompatibleTextRenderingDefault(false)`, and `SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException)` before calling `SetColorMode` (`SystemColorMode.Dark` or `Classic` when `SystemInformation.HighContrast` is active), registers global exception handlers, coordinates single-instance `Mutex`/pipe launch forwarding, and launches `MainForm`.
  - `WorkbenchTheme` & `ModernControls`: Centralizes Dark Studio palette tokens (including disabled, tab strip, and list header tokens verified >= 4.5:1 text contrast and >= 3.0:1 interactive border contrast), DWM immersive dark titlebar attribute, native `uxtheme.dll` dark scrollbar theming (`SetPreferredAppMode`, `AllowDarkModeForWindow`, `DarkMode_Explorer`), pure `.NET 10` custom-painted WinForms subclasses (`ModernTabControl`, `ModernButton`, `ModernComboBox`, `ModernTextBox`, `ModernRichTextBox`, `ModernListView`, `ModernListBox`, `ModernProgressBar`, `ModernCheckBox`, `ModernCardPanel`), and dynamic `SystemColors.*` fallback for High Contrast.
  - `MainForm`: Hosts a two-column `TableLayoutPanel` split-pane workbench (searchable 21-preset sidebar on the left; toolbar with `Repair...`, `File`/`Output` path bar, 3-column `lstQueue` card with `Smart Analyze` / `Clear Custom` header buttons, non-blocking `pnlRepairAlert` broken-media strip, proportional `ClientSizeChanged` sizing, and serialized background `ffprobe` estimation, persistent progress/statusbar, and 6-tab parameter inspector `General` (default) / `Video` (compact 6-row layout) / `Audio` / `Subtitle` / `Advanced` / `Command & Log` on the right), wires whole-workbench drag-and-drop plus folder-only `txtDestFolder` drops, receives startup/IPC launch batches, coordinates queue item states (`QueueItem` including per-item `OverrideSettings`/`OverrideLabel`, `RepairDiagnosis`, `QueueStatus`, `InputSizeBytes`, `OutputSizeBytes`), debounced `ffprobe` probes, background encoder/GPU + `libvmaf` discovery, `AutoOptimal` quality search, quick-flag toggle chips, `ffmpeg` execution (`_convertCts`), rolling log UI, preset/settings persistence, and `SystemEvents.UserPreferenceChanged` High Contrast switching.
  - `AboutForm`, `PresetBrowserForm`, `PresetNameForm`, `SmartAnalysisForm`, `RepairMediaForm`: Modal dialogs styled via `WorkbenchTheme` and `ModernControls` for version/updates/FFmpeg bootstrap, opt-in Windows Explorer context menu registration, searchable preset browsing, custom preset naming, multi-setting sample analysis, and corrupted media repair.

---

## 4. Database Access, Persistence, and Migration Conventions

### Verified Facts

- **No database layer:** The repository uses no SQL/NoSQL engine, ORM, schema, or database migrations (`0` database packages or queries exist).
- **Local JSON & Log Storage:** State is persisted under `MainForm.PresetsDir`, which resolves to `%APPDATA%\AliHaFFMPEG` unless overridden by a rooted `ALIHA_DATA_DIR` environment variable:
  - `presets.json`: `Dictionary<string, MyPreset>` keyed with `StringComparer.OrdinalIgnoreCase`. Read via `System.Text.Json` (`PropertyNameCaseInsensitive = true`, `AllowTrailingCommas = true`); null/blank entries are skipped on load. Written atomically via `AppUpdater.WriteFileAtomically` (write temp file + `File.Move(..., overwrite: true)`).
  - `settings.json`: `UiSettings` (`DestFolder`, `ShutdownWhenDone`, `NotifyWhenDone`, `PreventUpscale`, `WorkerConcurrency`, `HardwarePipeline`, `HdrMode`, `KeepOriginalIfLarger`, `ChunkedParallel`, `ChunkingMode`, `BackgroundMode`, `GpuQuality`, `GpuSplitEncode`, `GpuDeinterlace`, `PerceptualHevc`, `Av1FastDecode`, `Mp4FastStart`, `PerceptualMetric`, `TurboGpuBackend`, `UseMultiGpuVendorFeature`, `NvEncCPath`, `QsvEncCPath`, `VceEncCPath`, `LastRepairTier`, `LastRepairContainer`, `LastRepairReferencePath`, optional non-default `UpdateRepository`). Null/default `UpdateRepository` is omitted on save. On parse failure, `LoadUiSettings` copies a `.corrupt-<UTCtimestamp>` backup and shows a startup warning dialog before default recovery.
  - `queue-state.json`: `QueueRecoveryManifest` (`version: 1`, `updatedUtc`, `chunkTempDirs`, `items` with optional per-item `ChunkCheckpointState` including `UseDirectSeek`, `ChunkSpans`, `PerSceneCrf`, `ChunkingMode`) written atomically via `AppUpdater.WriteFileAtomically` whenever unfinished queue or chunk work exists, silently cleared once a batch finishes, and offered via a startup `Restore` / `Discard` prompt.
  - `logs\`: Per-job UTF-8 log files named `yyyyMMdd_HHmmss_<sanitized_input_name>.log` (with numeric collision suffix), automatically pruned to the newest `100` files.
- **Legacy migration note:** Earlier silent fallback reading `presets.settings` from the working/application directory was removed in commit `441ffc7` (`AUD-006`) to avoid CWD untrusted-file imports; `presets.json` in `PresetsDir` is the single supported preset store. `MyPreset` and `UiSettings` fields remain additive/nullable for backward JSON compatibility.

---

## 5. Public APIs & Compatibility Requirements

### Core Public Surface (`AliHaFFMPEG.Core`)

- **Models & Enums:** `ConversionSettings`, `QualityMode` (`Crf`, `Bitrate`, `TargetSizeMb`, `AutoOptimal`), `QualityTargetLevel` (`Balanced`, `High`, `Compact`), `WorkerConcurrencyMode`, `HardwarePipelineMode`, `HdrHandlingMode`, `GpuQualityProfile`, `PerceptualMetricMode`, `Mp4FastStartMode`, `ChunkingMode`, `TurboGpuBackendMode`, `ChunkTimeSpan`, `WorkerBenchmarkResult`, `RigayaVendor`, `RigayaReleaseAsset`, `RigayaBackendPlan`, `RigayaProgressSnapshot`, `EncoderCapabilities`, `AnalysisDepth` (`Quick`, `Balanced`, `Thorough`), `SmartBatchMode` (`AnalyzeAll`, `SampleRepresentative`), `CandidateOptionRole`, `SmartAnalysisInput`, `SmartAnalysisCandidate`, `SmartFileAnalysisResult`, `SmartBatchAnalysisResult`, `SmartAnalysisProgress`, `RepairFailureKind`, `RepairTier`, `RepairOutcomeStatus`, `RepairContainer`, `RepairDiagnosis`, `RepairOptions`, `RepairProgress`, `RepairVerificationResult`, `RepairResult`, `ReferenceStreamProfile`, `IsoBmffBoxSpan`, `IsoBmffScanResult`, `MyPreset`, `ContainerOption`, `EncoderOption`, `MediaInfo`, `OutputSizeEstimate`, `ProgressLine`, `OptimalProbeTrial`, `OptimalQualityResult`, `UpdateInfo`, `BuildAsset`, `ProcessRunner.CaptureResult`.
- **Static APIs:**
  - `CommandBuilder`: `HardwareEncoderNames`, `Build`, `BuildArguments`, `EstimateOutputSize`, `FormatCommandLine`, `FormatDisplayArg`, `ComputeTargetBitrate`, `GetEffectiveDurationSeconds`, `Validate`, `NormalizeAudioCodec`, `NormalizeEncoderPreset`, `NormalizePixelFormat`, `IsAudioOnlyFormat`, `IsHardwareEncoder`, `IsHevcCodec`, `SupportsCrf`, `NeedsZeroBitrateForCrf`, `SupportsEncoderPreset`, `SupportsTune`, `SupportsTwoPass`, `UsesQScale`, `IgnoresQualitySettings`, `RecommendedCrfRange`, `GetDefaultAutoOptimalCrf`, `MapVp9CpuUsed`.
  - `QualityOptimizer`: `DefaultSampleSeconds`, `MaxProbeTrials`, `TargetVmafScore`, `TargetSsimScore`, `GetCrfBounds`, `ComputeSampleOffsets`, `ParseVmafScore`, `ParseSsimScore`, `FindOptimalCrfAsync`, `SelectRepresentativeIndices`, `PruneDominatedCandidates`, `BuildSharedConsensusOptions`, `AnalyzeBatchOptionsAsync`.
  - `CompatibilityChecker`: `Validate`, `GetOptimizationHints`, `FindUnexpectedPositionalTokens`.
  - `BuiltInPresets`: `All`, `Describe`.
  - `ContainerCatalog`: `All`, `InputExtensions`, `IsInputMediaFile`, `Find`, `EnumerateMediaFilesSafe`, `ExpandMediaPaths`, `TryResolveSingleFolderDrop`.
  - `ExplorerContextMenu`: `MenuLabel`, `VerbKeyName`, `DefaultClassesSubKey`, `ResolveClassesSubKey`, `ResolveExecutablePath`, `GetStatus`, `Install`, `Uninstall`. `ExplorerCommandServer`: `HasEmbeddingArgument`, `Run`. `ExplorerSelectionEvaluator`: `Evaluate`.
  - `SingleInstanceChannel`: `ComputeProfileKey`, `GetMutexName`, `GetPipeName`, `SanitizeLaunchPaths`, `TryForwardPathsOnce`, `TryForwardPaths`, `StartServer`.
  - `EncoderCatalog`: `PreferredVideo`, `PreferredAudio`, `FallbackEncoders`, `ParseEncoderList`, `ParseFilterList`, `AvailableVideoEncoders`, `AvailableAudioEncoders`, `DetectAvailableAsync`, `DetectFiltersAsync`, `ProbeWorkingHardwareEncodersAsync`, `Describe`.
  - `FfmpegArgValidator`: `RequireSafeOption`, `TokenizeExtraArgs`, `SanitizeExtraArgs`, `RequireSafeBitrate`, `TryParseBitrateKbps`, `RequireSafeFps`, `RequireSafeScaleHeight`, `RequireSafeCodecName`, `RequireSafeFlagValue`.
  - `FfmpegLocator`: `FindTool`.
  - `MediaInfoReader`: `ParseDurationOutput`, `GetMediaInfoAsync`, `ParseMediaInfoJson`, `ParseRationalFps`, `FormatBitrate`, `FormatFileSize`, `FormatSavingsSummary`, `FormatCompactSavings`.
  - `MediaRepair`: `GetContainerExtension`, `BuildRepairOutputPath`, `IsAllZeroPayload`, `ScanIsoBmffStructure`, `ClassifyProbeResult`, `DiagnoseAsync`, `BuildTier1Arguments`, `BuildTier2Arguments`, `BuildTier3BitstreamExtractArguments`, `VerifyPlayableAsync`, `RepairAsync`, `ParseReferenceStreamProfile`, `CarveMdatToAnnexBFile`, `GetOutcomeDisplayLabel`.
  - `ProgressParser`: `Parse`.
  - `TimeParser`: `ParseTimeString`, `FormatSeconds`, `FormatDuration`.
  - `ProcessRunner`: `CaptureAsync`, `CaptureStdoutAsync`, `ApplyExecutionScheduling`, `BackgroundModeDefault`.
  - `NativeGpuBackend`: `IsVendorHardwarePresent`, `FindInstalledExecutable`, `DiscoverInstalledTools`, `ParseReleaseAsset`, `DownloadAndInstallAsync`, `TryBuildConversionPlan`, `ParseRigayaProgressLine`, `ParseRigayaProgressSnapshot`, `IsSafeConfiguredExecutablePath`.
  - `UpdateChecker`: `DefaultRepository`, `IsValidRepository`, `BuildApiUrl`, `BuildReleasesPageUrl`, `NormalizeVersion`, `ParseVersionFromTag`, `ParseLatestRelease`, `FindSha256ForAsset`, `ExtractSha256ForAssetFromText`, `CheckForUpdateAsync`.
  - `Downloader` & `FfmpegManager`: `MaxDownloadBytes`, `DownloadFileAsync`; `DefaultBuildRepository`, `FallbackWindowsBuildUrl`, `IsPreferredBuildAsset`, `GetVersionAsync`, `ExtractBuildVersion`, `ParseWindowsBuildAsset`, `ResolveWindowsBuildAsync`, `DownloadAndInstallAsync`, `InstallFromArchive`.
  - `AppVersion` & `AppUpdater`: `Get`, `GetDisplay`, `GetTitle`; `CanWriteToInstallDirectory`, `CreateApplyScript`, `TryStartApplier`, `ComputeSha256`, `ParseSha256Sums`, `ResolveSha256Async`, `ResolveSha256FromUrlAsync`, `VerifyDownloadedFile`, `SanitizeAssetName`, `OpenFolder`, `ValidateBatchSafePath`, `WriteFileAtomically`.

### Compatibility Contracts

- Preserve existing public `AliHaFFMPEG.Core` signatures and parameter order (notably `Downloader.DownloadFileAsync(string url, string targetFile, IProgress<int> progress, CancellationToken cancellationToken = default, long? expectedSize = null)`).
- Preserve JSON property names in `presets.json` (`MyPreset`) and `settings.json` (`UiSettings`), plus `ALIHA_DATA_DIR`.
- Preserve WinForms control `Name` / `AutomationId` values and accessible names/descriptions consumed by `AliHaFFMPEG.UiTests` (`FlaUI.UIA3`).
- Preserve `MainForm.IsDisposed` / Designer initialization contracts and `AppIcon` resource naming (`AliHaFFMPEG.app.ico`).

---

## 6. Authentication, Authorization & Permission Patterns

### Verified Facts

- **No authentication or RBAC:** As a local single-user Windows desktop tool, the application has no user accounts, credentials, login flows, roles, or multi-tenancy.
- **Privilege & Trust-Boundary Controls:**
  - **Unprivileged execution:** Runs without UAC elevation; writes user config/logs under `%APPDATA%\AliHaFFMPEG` and checks directory writability (`AppUpdater.CanWriteToInstallDirectory`) before attempting in-place self-update.
  - **Command & path hardening:** Uses `ProcessStartInfo.ArgumentList` (`UseShellExecute = false`), blocks `-progress`, unbalanced quotes, and control chars via `FfmpegArgValidator`, requires `Path.IsPathFullyQualified` for `PATH` resolution (`FfmpegLocator`) and destination folders (`MainForm`), confirms UNC (`\\server\share`) output targets, skips NTFS reparse-point directories on drag-drop scans, honors last-wins `-n`/`-y` and warns on extra positional outputs in `ConfirmOverwrites`.
  - **Network, archive & OS-tool hardening:** Enforces HTTPS-only URLs and manual per-hop redirect checks (`AllowAutoRedirect = false`, max 8 hops, 1 GB cap, 60s read-idle timeout); validates `owner/repo` slugs; ignores GitHub `draft`/`prerelease` releases; fails closed on missing SHA256 (preferring `SHA256SUMS.txt`); guards zip extraction against traversal, >2000 entries, and >1 GB decompressed bytes; restricts FFmpeg DLL installs to versioned `av*/sw*/postproc-` libraries with rollback on copy errors; anchors OS helpers (`cmd.exe`, `powershell.exe`, `xcopy.exe`, `explorer.exe`, `shutdown.exe`) to Windows system directories; rejects batch metacharacters (`%`, `!`, `^`, `&`, `|`, `<`, `>`, `"`, `` ` ``) in updater paths.
  - **CI permissions:** `build-and-test.yml` specifies `permissions: contents: read`. `release.yml` uses `permissions: contents: write`, enforces `^v\d+\.\d+\.\d+$` tag format matching `<Version>`, and passes workflow context through `env:` variables.

---

## 7. Existing Coding Conventions & Reusable Components

- **Layering & Style:** Keep UI-free business logic, parsers, validators, and network code in `AliHaFFMPEG.Core` (static utility classes + simple DTOs) and keep WinForms code-behind (`MainForm`, dialogs) focused on control binding, async marshaling, and user prompts. Avoid speculative interfaces or factory abstractions (`YAGNI`/`KISS`).
- **Localization & Comparisons:** All CLI flags, numbers, durations, bitrates, and progress strings use `CultureInfo.InvariantCulture`. String comparisons specify `StringComparison.Ordinal` or `StringComparison.OrdinalIgnoreCase`.
- **Concurrency & Disposal:** Async flows accept `CancellationToken`; UI state guards (`converting`, `_encoderDetecting`, `_formCts`, `_convertCts`) prevent stale callbacks and cross-thread/disposed access; locks (`_errorTailLock`, `_progressLock`) protect shared buffers. `SystemEvents.UserPreferenceChanged` handlers are unsubscribed in `Dispose(bool)`.
- **UI & Accessibility (`DESIGN.md`, `AGENTS.md`):** Follows `ENERGY 1 / RHYTHM 1 / MOTION 1`, `WorkbenchTheme` Dark Studio surfaces with `#005A9E` single accent, verified WCAG AA contrast ratios (`>= 4.5:1` text, `>= 3.0:1` interactive borders) with dynamic `SystemInformation.HighContrast` fallback, sequential `TabIndex`, `AcceptButton`/`CancelButton` on modals, and `AccessibleName` on inputs and short-label buttons (using `AccessibleDescription` rather than `AccessibleName` on dynamic status labels like `lblMediaInfo` so UIA exposes live `Text`).
- **Reusable Helpers:** `ProcessRunner.CaptureAsync`, `FfmpegArgValidator`, `AppUpdater.WriteFileAtomically`, `Downloader.SendHttpsAsync`/`GetHttpsStringAsync`, `CommandBuilder`, `CompatibilityChecker`, and `AppIcon.Apply`.

---

## 8. Unit Tests, Integration Tests & Build Commands

Verified locally at commit `441ffc7`:

```powershell
dotnet build AliHaFFMPEG.sln -c Release
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
dotnet test AliHaFFMPEG.UiTests -c Release --no-build
```

- **Build:** `dotnet build AliHaFFMPEG.sln -c Release` succeeds with `0` warnings and `0` errors. Static analysis probe (`dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`) passes with `0` errors (`0` `CA1305`/`CA1310`/`CA2016`).
- **`AliHaFFMPEG.Core.Tests` (`385/385` passing, headless):** Covers `CommandBuilder` (including `EstimateOutputSize`), `QualityOptimizer`, `MediaRepair` (diagnosis classification, ISO BMFF structure/carving, ADTS carving, Tier 1/2/3 command generation, verification edge cases), `NativeGpuBackend` (hardware gating, local path safety, HTTPS/SHA-256/`tar.exe` install, CLI mapping, progress parsing), `CompatibilityChecker`, `FfmpegArgValidator`, `BuiltInPresets`, `ContainerCatalog`, `ExplorerContextMenu`, `SparsePackageManager`, `ExplorerCommandServer`, `ExplorerSelectionEvaluator`, `SingleInstanceChannel`, `EncoderCatalog`, `TimeParser`, `ProgressParser`, `MediaInfoReader` (including `FormatCompactSavings`), `AppVersion`, `UpdateChecker`, `AppUpdater` (including live `cmd.exe /c` bad-zip abort test), `FfmpegManager` zip-slip/DLL/rollback, `FfmpegLocator`, `ProcessRunner` timeout/flood/cancel, and `Downloader` via in-memory `StubHttpHandler`.
- **`AliHaFFMPEG.UiTests` (`20/20` passing when run on demand, interactive desktop):** Maintained for manual on-demand local runs and GitHub Actions `workflow_dispatch` (excluded from regular dev and automatic `push`/`PR` CI pipelines). Uses `FlaUI.UIA3` against `AliHaFFMPEG.exe` with isolated `ALIHA_DATA_DIR` / `ALIHA_EXPLORER_REG_SUBKEY` and real `ffmpeg.exe`, verifying empty states, `Tab` focus cycling, split-pane preset sidebar filtering and `Modified` badge, 6-tab inspector controls (`General` default, `Video` including `Auto Optimal` and `Never upscale`/`2-Pass`, `Audio`, `Subtitle`, `Advanced` 8 quick-flag chips + `txtAdvancedCommandPreview`, `Command & Log`), `AboutForm`/`PresetBrowserForm`/`PresetNameForm`/`SmartAnalysisForm`/`RepairMediaForm` UIA names and layout containment across window sizes (including `Minimum(1040x680)` with warnings and `RepairMediaForm(Min 840x520)`), 3-column `lstQueue` live `Est. / Output` size estimates and post-encode size/ratio updates, whole-workbench and `txtDestFolder` drag-and-drop targets, CLI startup queuing, Named Pipe secondary-instance forwarding, `AboutForm` Explorer menu toggle/repair and sparse-package sidecars, quality modes, single-file & batch conversion (including parallel workers, chunked direct-seek encoding, and queue Restore/Discard recovery), corrupted media queue alerts + Tier 1/2/missing-`moov` repair escalation, `Auto Optimal` sample-based CRF search, Rigaya Turbo GPU hardware gating/persistence/fallback, `txtLog` integrity, overwrite prompt, mid-run Cancel -> `Canceled` -> `Retry Failed` -> 2-pass MP4 conversion, and `settings.json` restart persistence. Requires Windows desktop session and `ffmpeg.exe`.
- **Single-File Publish:**
  ```powershell
  dotnet publish AliHaFFMPEG/AliHaFFMPEG.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true /p:PublishTrimmed=false /p:DebugType=none -o publish
  ```

---

## 9. External Integrations & Important Dependencies

- **`ffmpeg.exe` & `ffprobe.exe`:** External CLI binaries discovered next to `AliHaFFMPEG.exe` or on qualified `PATH` entries. Used for encoder discovery (`-encoders`), 1-frame hardware encoder probes, JSON stream/format probing, and media conversion (`-progress pipe:1`).
- **GitHub API & Release Hosting:**
  - App updates: `https://api.github.com/repos/ali-hm/AliHaFFMPEG/releases/latest` (configurable via `UpdateRepository` in `settings.json` for valid `owner/repo` slugs).
  - FFmpeg builds: `https://api.github.com/repos/BtbN/FFmpeg-Builds/releases/latest` (selecting `win64-gpl-shared` `.zip` + `checksums.sha256`).
  - Optional Rigaya Turbo GPU builds: `https://api.github.com/repos/rigaya/NVEnc|QSVEnc|VCEEnc/releases/latest` (hardware-gated in `AboutForm`, selecting x64 `.7z`/`.zip` with required `sha256:` release digest).
- **Windows OS Services:** `cmd.exe`, Windows PowerShell `ZipFile`, `%SystemRoot%\System32\tar.exe` (`libarchive` `.7z` validation/extraction), `xcopy.exe` (self-updater batch), `explorer.exe /select`, `shutdown.exe /s /t 60`, and Win32/UIA3 accessibility.
- **NuGet Vulnerability Status:** `dotnet list AliHaFFMPEG.sln package --vulnerable --include-transitive` reports `0` vulnerable packages across all `4` projects.

---

## 10. Legacy Code & Technical Constraints

### Verified Constraints

1. **Windows-Only Runtime (`net10.0-windows`):** WinForms UI and `FlaUI.UIA3` tests require Windows; non-Windows build/publish targets are unsupported.
2. **Legacy Public Signature Retention:** `Downloader.DownloadFileAsync(url, targetFile, progress, cancellationToken, expectedSize)` keeps `CancellationToken` before optional `long? expectedSize` to preserve public binary/source compatibility (producing `2` `CA1068` analyzer diagnostics).
3. **Nullable Disabled & Designer Files:** All four `.csproj` files set `<Nullable>disable</Nullable>`, and WinForms `.Designer.cs` / `.resx` files follow Visual Studio Designer conventions (`AutoScaleMode.Font`, `AutoScaleDimensions(7F, 15F)`).
4. **Native `opus` & Audio-Copy Bitrate Heuristics:** `EncoderCatalog` retains `opus` fallback when `libopus` is absent (paired with `-strict -2` in `CommandBuilder`). In `TargetSizeMb` 2-pass mode with `AudioCodec = "copy"`, `ComputeTargetBitrate` falls back to `128 kbps` if source container metadata (e.g., MKV/WebM) omits stream `bit_rate`.
5. **Updater Path & Power-User `ExtraArgs` Bounds:** `AppUpdater` refuses self-update if paths contain Windows batch metacharacters (`%`, `!`, `^`, `&`, `|`, `<`, `>`, `"`, `` ` ``). `FfmpegArgValidator` intentionally preserves broad FFmpeg CLI flexibility in `ExtraArgs` (blocking `-progress` and control/quote breakouts while leaving unknown filter/muxer arguments to `ffmpeg`).
6. **Tracked User IDE Settings:** `.gitignore` ignores `*.user` and `*.DotSettings.user`, though `AliHaFFMPEG.sln.DotSettings.user` and `AliHaFFMPEG/AliHaFFMPEG.csproj.user` remain tracked in Git.

### Facts vs. Assumptions & Verification Boundaries

- **Verified by execution & direct inspection:** Solution compilation, Roslyn analyzer counts, NuGet vulnerability scan, `385` headless unit/integration tests (including mocked HTTPS handlers and live `cmd.exe /c` bad-zip abort), `20` live `FlaUI.UIA3` tests with real `ffmpeg.exe`, `scripts/Get-ReleaseNotes.ps1` changelog output, and all color contrast pairs.
- **Verified by static inspection only (unexecuted in current environment):** GitHub-hosted Actions runners (`.github/workflows/build-and-test.yml`, `release.yml`), `scripts/release.ps1` remote push/tag execution, live public network fetches from `api.github.com` / `BtbN/FFmpeg-Builds`, live full restart replacement of a running `AliHaFFMPEG.exe`, GPU hardware encoding (`NVENC`/`QSV`/`AMF` absent on test host), and interactive OS `shutdown.exe` / system High Contrast theme broadcasts.
