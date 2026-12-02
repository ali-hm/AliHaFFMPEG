# Codebase Navigation & Impact Map

**Repository:** `D:\projects\AliHaFFMPEG` (`ali-hm/AliHaFFMPEG`)
**Revision:** `441ffc7`

---

## 1. Repository Layout

```text
AliHaFFMPEG/
├── .github/
│   ├── workflows/
│   │   ├── build-and-test.yml      # CI: restore, Release build, Core.Tests, ffmpeg install, UiTests
│   │   └── release.yml             # Tag/dispatch CI: version check, tests, win-x64 publish, zip, SHA256SUMS, GitHub Release
│   └── skills/                     # Spec Kit workflow definitions (speckit-*)
├── .vscode/
│   ├── launch.json                 # Debug launch profiles for Debug net10.0-windows
│   └── tasks.json                  # dotnet build / clean tasks
├── AliHaFFMPEG/                    # WinForms Desktop UI (net10.0-windows)
│   ├── Program.cs                  # STA entry, -Embedding COM host dispatch, SystemAware DPI, Dark/Classic color mode, global exception hooks
│   ├── WorkbenchTheme.cs           # Dark Studio palette tokens, DWM dark titlebar, modern control theme dispatch, High Contrast fallback
│   ├── ModernControls.cs           # Pure .NET 10 Dark Studio control subclasses (TabControl, Button, ComboBox, TextBox, RichTextBox, ListView, ListBox, ProgressBar, CheckBox, CardPanel) + dark uxtheme scrollbars
│   ├── MainForm.cs / .Designer.cs / .resx
│   ├── AboutForm.cs / .Designer.cs
│   ├── PresetBrowserForm.cs / .Designer.cs
│   ├── PresetNameForm.cs / .Designer.cs / .resx
│   ├── SmartAnalysisForm.cs / .Designer.cs # Pre-convert sample analyzer modal dialog
│   ├── RepairMediaForm.cs / .Designer.cs # Corrupted media diagnosis, multi-tier repair & missing-moov recovery dialog
│   ├── AppIcon.cs                  # Embedded icon loader ("AliHaFFMPEG.app.ico")
│   ├── ConversionItem.cs           # QueueItem DTO + QueueStatus enum
│   ├── Assets/
│   │   └── StoreLogo.png           # 150x150 Windows 11 sparse-package shell icon asset
│   ├── app.ico                     # Embedded application icon
│   ├── AliHaFFMPEG.csproj          # Version source of truth (<Version>3.1.0</Version>) + sidecar build target
│   ├── AliHaFFMPEG.csproj.user     # Legacy tracked IDE user hints
│   └── publish commands.txt        # Local single-file publish & release usage notes
├── AliHaFFMPEG.Core/               # UI-free Core Library (net10.0)
│   ├── AliHaFFMPEG.Core.csproj     # AllowUnsafeBlocks + InternalsVisibleTo (AliHaFFMPEG, AliHaFFMPEG.Core.Tests)
│   ├── CommandBuilder.cs           # FFmpeg argv generation, 2-pass bitrate math, output size estimation, non-upscale & codec tuning
│   ├── QualityOptimizer.cs           # Sample-slice VMAF/SSIM binary CRF search, multi-setting batch analyzer & temp cleanup
│   ├── CompatibilityChecker.cs     # Codec/container/subtitle warnings & pre-encode optimization tips
│   ├── BuiltInPresets.cs           # 21 built-in presets + human-readable summaries
│   ├── ContainerCatalog.cs         # 17 output containers, 48 input extensions, safe media traversal & folder-drop check
│   ├── ExplorerContextMenu.cs      # Per-user HKCU + Windows 11 sparse-package Explorer menu install, status & uninstall
│   ├── SparsePackageManager.cs     # AppxManifest/.msix sidecar packer (AppxPackaging.dll), Dev Mode / elevated deploy & COM shutdown
│   ├── ExplorerCommandServer.cs    # Out-of-proc STA IExplorerCommand COM ExeServer (-Embedding) + selection filter
│   ├── SingleInstanceChannel.cs    # Profile-scoped Mutex + NamedPipe launch path forwarding
│   ├── EncoderCatalog.cs           # Preferred video/audio encoders, -encoders parser, GPU probes
│   ├── ConversionSettings.cs       # Core settings DTO + QualityMode/WorkerConcurrencyMode/HardwarePipelineMode/HdrHandlingMode enums
│   ├── QueueRecoveryManifest.cs    # Atomic queue-state.json recovery manifest & safe aliha_chunks_* temp dir guard
│   ├── MyPreset.cs                 # JSON-serialized preset DTO
│   ├── FfmpegArgValidator.cs       # Option/bitrate/fps/CRF/ExtraArgs validation, tokenization & ToggleExtraArg
│   ├── FfmpegLocator.cs            # App directory + qualified PATH tool discovery
│   ├── MediaInfoReader.cs          # ffprobe invocation & stream/format JSON parsing
│   ├── MediaRepair.cs              # Corrupted media diagnosis, multi-tier repair escalation & pure-.NET ISO BMFF carving
│   ├── ProcessRunner.cs            # Async process capture with bounded pipes, timeout, cancellation
│   ├── ProgressParser.cs           # ffmpeg -progress pipe:1 line parser
│   ├── TimeParser.cs               # Trim timestamp parsing & duration formatting
│   ├── UpdateChecker.cs            # GitHub release API parsing, slug validation, SHA256SUMS lookup
│   ├── Downloader.cs               # Shared HTTPS client, redirect checks, FfmpegManager zip install + rollback
│   ├── NativeGpuBackend.cs         # Optional Rigaya NVEncC/QSVEncC/VCEEncC discovery, verified downloader, CLI routing & FFmpeg fallback
│   └── AppUpdater.cs               # AppVersion, SHA256 verification, atomic writes, batch self-updater
├── AliHaFFMPEG.Core.Tests/         # Headless xUnit Unit & Integration Test Project (net10.0, 385 tests)
├── AliHaFFMPEG.UiTests/            # On-Demand FlaUI.UIA3 Live Desktop Test Project (net10.0-windows, 20 tests)
├── scripts/
│   ├── Build-SparsePackage.ps1     # Build-time generator for AppxManifest.xml & AliHaFFMPEG.msix sidecars
│   ├── release.ps1                 # Local / Remote release bump (auto SemVer or explicit -Version), test gate, tag, zip/checksum, gh release
│   ├── Get-NextVersion.ps1         # SemVer resolver (Major/Minor/Patch) from Conventional Commits and docs/CHANGELOG.md
│   ├── Get-ReleaseNotes.ps1        # Git log changelog generator between version tags
│   └── capture-screenshots.ps1     # Automated screenshot capture helper for docs/screenshots/
├── docs/
│   ├── architecture.md             # System architecture, contracts, persistence, security, constraints
│   ├── codebase-map.md             # This repository navigation and impact guide
│   ├── full-independent-software-audit.md
│   ├── audit/                      # Audit phase artifacts (state, coverage, findings, fixes, tests, verdict)
│   └── screenshots/                # README UI screenshots (general-tab, video-tab, audio-tab, subtitle-tab, advanced-tab, command-and-log, smart-analysis, repair-media)
├── anti-slop/                      # Prior UI/code antislop audit ledger & report
├── AGENTS.md                       # Repository rules, antislop workflow, risk policy, completion criteria
├── DESIGN.md                       # WinForms visual system, dial, palette, WCAG AA ratios, accessibility
├── README.md                       # End-user guide, features, build & release workflow
├── LICENSE                         # MIT License
├── AliHaFFMPEG.sln                 # 4-project solution file
├── AliHaFFMPEG.sln.DotSettings.user
└── .gitignore
```

---

## 2. Detailed Module & Test Ownership Map

### Core Library (`AliHaFFMPEG.Core`)

| File | Primary Types / Members | Responsibility | Direct Dependents | Test Coverage |
|---|---|---|---|---|
| `CommandBuilder.cs` | `CommandBuilder` (`Build`, `BuildArguments`, `EstimateOutputSize`, `ComputeTargetBitrate`, `FormatCommandLine`, `Validate`), `OutputSizeEstimate` | Builds structured argv lists, 2-pass bitrates, output size estimation, GIF/audio-only/trim/ExtraArgs `-i` ordering | `MainForm`, `CompatibilityChecker`, `EncoderCatalog` | `CommandBuilderTests.cs`, `MoreCommandBuilderTests.cs` |
| `CompatibilityChecker.cs` | `CompatibilityChecker` (`Validate`, `FindUnexpectedPositionalTokens`) | Non-blocking warnings for muxer/codec/subtitle/filter mismatches and positional `ExtraArgs` | `MainForm` | `CompatibilityAndUpdateTests.cs` |
| `BuiltInPresets.cs` | `BuiltInPresets` (`All`, `Describe`) | Defines `21` curated presets and formatted summary strings | `MainForm`, `PresetBrowserForm` | `BuiltInPresetsTests.cs` |
| `ContainerCatalog.cs` | `ContainerOption`, `MediaIntakeBatch`, `ContainerCatalog` | Output muxer list (`17`), media extension allowlist (`48`), recursive traversal, and single-folder drop helper | `CommandBuilder`, `CompatibilityChecker`, `ExplorerContextMenu`, `MainForm` | `CatalogTests.cs`, `ExplorerAndDragDropTests.cs` |
| `ExplorerContextMenu.cs` | `ExplorerMenuState`, `ExplorerMenuStatus`, `ExplorerContextMenu` | Per-user `HKCU\Software\Classes` and Windows 11 sparse-package Explorer context menu install, drift status, and uninstall | `AboutForm`, `ExplorerCommandServer` | `ExplorerAndDragDropTests.cs` |
| `SparsePackageManager.cs` | `SparsePackageManager`, `ISparsePackageBackend` | Builds `AppxManifest.xml`/`AliHaFFMPEG.msix` sidecars (`AppxPackaging.dll`), queries package paths, registers Dev Mode / `-AllowUnsigned` | `ExplorerContextMenu`, `AboutForm`, `ExplorerCommandServer` | `ExplorerAndDragDropTests.cs` |
| `ExplorerCommandServer.cs` | `ExplorerSelectionEvaluator`, `ExplorerCommandServer` | Out-of-proc COM `-Embedding` `IExplorerCommand` host and selection evaluator for Windows 11 File Explorer | `Program` | `ExplorerAndDragDropTests.cs` |
| `SingleInstanceChannel.cs` | `SingleInstanceChannel` | Profile-scoped `Mutex` and `NamedPipe` server/client launch path forwarding | `Program`, `MainForm` | `ExplorerAndDragDropTests.cs` |
| `EncoderCatalog.cs` | `EncoderOption`, `EncoderCapabilities` (`DetectedRigayaTools`, `SupportsXpsnr`, `SupportsLibPlacebo`, `SupportsScdetVulkan`), `EncoderCatalog` (`DetectAvailableAsync`, `DetectFiltersAsync`, `ProbeWorkingHardwareEncodersAsync`) | Filters supported encoders, checks `libvmaf`/`xpsnr`/`libplacebo`/`scdet_vulkan` filters, and tests NVENC/QSV/AMF encoders | `MainForm`, `CommandBuilder`, `NativeGpuBackend` | `CatalogTests.cs`, `MoreCommandBuilderTests.cs`, `NativeGpuBackendTests.cs` |
| `ConversionSettings.cs` | `QualityMode`, `QualityTargetLevel`, `WorkerConcurrencyMode`, `HardwarePipelineMode`, `HdrHandlingMode`, `GpuQualityProfile`, `PerceptualMetricMode`, `Mp4FastStartMode`, `ChunkingMode`, `TurboGpuBackendMode`, `ConversionSettings` | Pure conversion request contract across all engine, GPU, perceptual, chunking, and Turbo GPU options | `MainForm`, `CommandBuilder`, `CompatibilityChecker`, `QualityOptimizer`, `NativeGpuBackend` | `CommandBuilderTests.cs`, `MoreCommandBuilderTests.cs`, `QualityOptimizerTests.cs`, `NativeGpuBackendTests.cs` |
| `MyPreset.cs` | `MyPreset` | JSON DTO for built-in and `%APPDATA%\AliHaFFMPEG\presets.json` presets | `MainForm`, `BuiltInPresets`, `PresetBrowserForm` | `BuiltInPresetsTests.cs` |
| `FfmpegArgValidator.cs` | `FfmpegArgValidator` (`TokenizeExtraArgs`, `SanitizeExtraArgs`, `ToggleExtraArg`, `RequireSafe*`) | Guards option tokens, bitrates, FPS, scale height, CRF, and balanced `ExtraArgs` quoting | `CommandBuilder`, `CompatibilityChecker`, `MainForm` | `SecurityValidatorTests.cs` |
| `FfmpegLocator.cs` | `FfmpegLocator.FindTool` | Resolves `ffmpeg.exe` / `ffprobe.exe` in app dir or fully qualified `PATH` entries | `MainForm`, `AboutForm` | `NetworkAndInstallRegressionTests.cs` |
| `MediaInfoReader.cs` | `MediaInfo`, `MediaInfoReader` | Runs `ffprobe` (`-of json`), parses duration, streams, FPS, pixel format/HDR, audio channels, size, and compact size/ratio summaries (`FormatCompactSavings`) | `MainForm`, `CompatibilityChecker` | `ParserTests.cs` |
| `ProcessRunner.cs` | `CaptureResult`, `ProcessRunner` (`CaptureAsync`, `CaptureStdoutAsync`) | Subprocess runner using `ArgumentList` and bounded pipe draining | `EncoderCatalog`, `MediaInfoReader`, `MediaRepair`, `FfmpegManager` | `NetworkAndInstallRegressionTests.cs`, `ParserTests.cs` |
| `MediaRepair.cs` | `RepairFailureKind`, `RepairTier`, `RepairOutcomeStatus`, `RepairContainer`, `RepairDiagnosis`, `RepairOptions`, `RepairProgress`, `RepairVerificationResult`, `RepairResult`, `ReferenceStreamProfile`, `IsoBmffBoxSpan`, `IsoBmffScanResult`, `MediaRepair` | Corrupted media diagnosis, non-destructive multi-tier escalation (Tier 1 lossless remux, Tier 2 tolerant re-encode, Tier 3 track salvage/Annex-B re-wrap), playback verification, and pure-.NET ISO BMFF `mdat` H.264/HEVC + ADTS AAC carving for `moov`-less files | `MainForm`, `RepairMediaForm`, `ConversionItem` | `MediaRepairTests.cs` |
| `ProgressParser.cs` | `ProgressLine`, `ProgressParser.Parse` | Parses `out_time_us`, `out_time_ms`, `out_time`, `speed` from `-progress pipe:1` | `MainForm` | `ParserTests.cs` |
| `TimeParser.cs` | `TimeParser` (`ParseTimeString`, `FormatSeconds`, `FormatDuration`) | Parses `HH:MM:SS(.ms)` / seconds and formats invariant FFmpeg timestamps | `CommandBuilder`, `ProgressParser`, `MainForm` | `ParserTests.cs` |
| `UpdateChecker.cs` | `UpdateInfo`, `UpdateChecker` | Queries GitHub latest release, validates `owner/repo`, filters prereleases/drafts, matches `SHA256SUMS.txt` | `MainForm`, `AboutForm`, `Downloader` | `CompatibilityAndUpdateTests.cs`, `NetworkAndInstallRegressionTests.cs` |
| `Downloader` & `FfmpegManager` (`Downloader.cs`), `NativeGpuBackend` (`NativeGpuBackend.cs`), `AppVersion` & `AppUpdater` (`AppUpdater.cs`), `ProcessRunner` (`ProcessRunner.cs`) | `Downloader`, `FfmpegManager`, `NativeGpuBackend`, `AppUpdater`, `ProcessRunner` (`ApplyExecutionScheduling`) | HTTPS client, redirect checks, SHA256 + `.zip`/`.7z` validation & rollback, optional Rigaya Turbo GPU discovery/downloader/CLI routing, self-update scripts, EcoQoS process scheduling | `MainForm`, `AboutForm`, `CompatibilityChecker` | `FfmpegManagerTests.cs`, `NativeGpuBackendTests.cs`, `NetworkAndInstallRegressionTests.cs`, `AppUpdaterScriptTests.cs` |

### WinForms UI (`AliHaFFMPEG`)

| File | Primary Types | Responsibility | Key Collaborators |
|---|---|---|---|
| `Program.cs` | `Program` | Entry point, `HighDpiMode.SystemAware`, profile-scoped single-instance pipe/mutex coordination, global exception dialog hooks | `MainForm`, `SingleInstanceChannel` |
| `WorkbenchTheme.cs` | `WorkbenchTheme` | Dark Studio palette tokens, DWM dark titlebar, control styling dispatch, High Contrast fallback | All forms, `ModernControls` |
| `ModernControls.cs` | `ModernTabControl`, `ModernButton`, `ModernComboBox`, `ModernTextBox`, `ModernRichTextBox`, `ModernListView`, `ModernListBox`, `ModernProgressBar`, `ModernCheckBox`, `ModernCardPanel` | Pure `.NET 10` custom-painted Dark Studio WinForms controls, `uxtheme` dark scrollbars, and High Contrast fallback | `WorkbenchTheme`, `MainForm`, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`, `RepairMediaForm` |
| `MainForm.cs` / `.Designer.cs` | `MainForm`, `CRFItem`, `UiSettings` | Queue orchestration (`Est. / Output` estimates, background probes + broken-media alert banner `pnlRepairAlert`), toolbar `Repair...` trigger, whole-workbench drag-drop & `txtDestFolder` folder drop, CLI/IPC path intake, `Settings` bindings, `presets.json`/`settings.json`, conversion runner, High Contrast theming | All `Core` modules, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`, `SmartAnalysisForm`, `RepairMediaForm`, `AppIcon` |
| `AboutForm.cs` / `.Designer.cs` | `AboutForm` | Version/ffmpeg readout, update check/download/install trigger, FFmpeg downloader, opt-in Explorer context menu toggle | `AppVersion`, `UpdateChecker`, `Downloader`, `FfmpegManager`, `AppUpdater`, `FfmpegLocator`, `ExplorerContextMenu` |
| `PresetBrowserForm.cs` / `.Designer.cs` | `PresetBrowserForm` | Modal searchable/browsable list of all `21` built-in presets | `BuiltInPresets`, `MainForm`, `AppIcon` |
| `PresetNameForm.cs` / `.Designer.cs` | `PresetNameForm` | Modal dialog validating non-blank custom preset names | `MainForm`, `AppIcon` |
| `RepairMediaForm.cs` / `.Designer.cs` | `RepairMediaForm` | Modal dialog for diagnosing broken/missing-`moov` media, configuring escalation tier / target container / reference clip / destination folder, streaming repair progress/logs, and promoting non-destructive outputs | `MediaRepair`, `MainForm`, `WorkbenchTheme`, `ModernControls`, `AppIcon` |
| `ConversionItem.cs` | `QueueStatus`, `QueueItem` | Per-file queue status (`Pending`/`Converting`/`Done`/`Failed`/`Canceled`), media metadata, `OverrideSettings`/`OverrideLabel`/`OverrideSummaryTooltip`, `RepairDiagnosis`, `InputSizeBytes`/`OutputSizeBytes`/`ProbeAttempted`, error text | `MainForm`, `SmartAnalysisForm` |
| `AppIcon.cs` | `AppIcon` | Loads embedded `AliHaFFMPEG.app.ico` (with loose-file fallback) onto all forms | All forms |

### Tests & Automation

| Project / Area | Files | Scope |
|---|---|---|
| `AliHaFFMPEG.Core.Tests` | `CommandBuilderTests.cs`, `MoreCommandBuilderTests.cs`, `CompatibilityAndUpdateTests.cs`, `BuiltInPresetsTests.cs`, `CatalogTests.cs`, `ExplorerAndDragDropTests.cs`, `MediaRepairTests.cs`, `ParserTests.cs`, `QualityOptimizerTests.cs`, `NativeGpuBackendTests.cs`, `SecurityValidatorTests.cs`, `AppUpdaterScriptTests.cs`, `AppVersionTests.cs`, `FfmpegManagerTests.cs`, `NetworkAndInstallRegressionTests.cs` | `385` headless unit/integration tests covering Core logic, concurrency & GPU pipeline args, HDR/10-bit/loudnorm/`libvvenc`/`*_mf`, chunked encoding & `queue-state.json` recovery, perceptual search & multi-setting smart batch analysis (`QualityOptimizer`), corrupted media diagnosis/repair & pure-.NET ISO BMFF carving (`MediaRepair`), optional Rigaya Turbo GPU hardware gating, SHA-256/`tar.exe` archive validation, CLI mapping & progress parsing (`NativeGpuBackend`), locales (`sv-SE`/`de-DE`), mocked HTTP (`StubHttpHandler`), archive security, isolated registry/IPC, sparse-package `.msix`/COM selection, and `cmd.exe /c` batch abort |
| `AliHaFFMPEG.UiTests` | `WinFormsClickThroughTests.cs` (`AppSession`, `WinFormsClickThroughTests`) | `20` on-demand live `FlaUI.UIA3` desktop click-through suites (run manually or via CI `workflow_dispatch`, excluded from automatic dev/`push` pipelines) exercising `AliHaFFMPEG.exe` (including parallel batch workers, HW pipeline, HDR tone-map/preservation, Keep-Original bloat guard, 2-pass loudnorm, chunked parallel encoding, queue Restore/Discard recovery, `SmartAnalysisForm`, `RepairMediaForm` Tier 1/2/missing-`moov` recovery & alert banner, and Rigaya Turbo GPU hardware gating/persistence/fallback) with `ALIHA_DATA_DIR` / `ALIHA_EXPLORER_REG_SUBKEY` isolation and real `ffmpeg.exe` |
| CI & Release Scripts | `.github/workflows/build-and-test.yml`, `.github/workflows/release.yml`, `scripts/release.ps1`, `scripts/Get-NextVersion.ps1`, `scripts/Get-ReleaseNotes.ps1`, `scripts/capture-screenshots.ps1` | CI validation (Core tests automatic on `push`/`PR`; `UiTests` gated behind `workflow_dispatch`), SemVer auto-bump, single-file `win-x64` packaging, changelog generation, and GitHub Release publishing |

---

## 3. Change-Impact Guide

| If modifying... | Also check... | Required validation |
|---|---|---|
| `CommandBuilder`, `CompatibilityChecker`, `FfmpegArgValidator`, catalogs, parsers | `MainForm.BuildParams`, `MainForm.ApplyCodecAndContainerLists`, `CompatibilityAndUpdateTests`, `MoreCommandBuilderTests` | `dotnet build AliHaFFMPEG.sln -c Release` + `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build` |
| `BuiltInPresets` or `ContainerCatalog` | `MainForm` preset dropdowns/descriptions, `PresetBrowserForm`, `WinFormsClickThroughTests` (expected preset counts/names), `README.md` | Build + `Core.Tests` (+ `UiTests` on demand) |
| `Downloader`, `AppUpdater`, `UpdateChecker`, `FfmpegLocator`, `ProcessRunner` | `AboutForm`, `MainForm` startup/update/shutdown hooks, `NetworkAndInstallRegressionTests`, `AppUpdaterScriptTests`, `AGENTS.md` High-risk rules | Build + `Core.Tests` + independent diff review |
| `MainForm`, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`, `WorkbenchTheme`, `ModernControls`, `*.Designer.cs` | `DESIGN.md` palette/dials, `TabIndex`, `AccessibleName` / `AccessibleDescription`, `HighContrast` colors, `WinFormsClickThroughTests` AutomationIds | Build + `Core.Tests` + `contrast-check.py` (+ `UiTests` on demand) |
| `AliHaFFMPEG.csproj` `<Version>` or `scripts/release.ps1` / `.github/workflows/release.yml` | `AppVersionTests`, `scripts/Get-ReleaseNotes.ps1`, `AliHaFFMPEG/publish commands.txt`, `README.md` | Build + `Core.Tests` + `./scripts/Get-ReleaseNotes.ps1` dry check |

### Call-Graph Hotspots (`codebase-memory-mcp`)

High fan-in symbols requiring caller audits before any signature or behavior change:
1. `CommandBuilder.Build` / `CommandBuilder.BuildArguments` (`50` combined inbound callers across UI & Core tests)
2. `ContainerOption.ToString` (`30` inbound references)
3. `CompatibilityChecker.Validate` (`19` inbound callers)
4. `ProgressParser.Parse` (`10` inbound callers)
5. `MainForm.BuildParams` (`9` inbound callers across event handlers)
6. `UpdateChecker.IsValidRepository` (`8` inbound callers across `UpdateChecker`, `Downloader`, `MainForm`, `AboutForm`, tests)
7. `BuiltInPresets.Describe` & `AppUpdater.CreateApplyScript` (`8` inbound callers each)
