# Engine & Interface Contracts (`009-ultra-efficiency-engine`)

**Date**: 2026-12-01  
**Rule**: All existing public method signatures in `AliHaFFMPEG.Core` MUST remain source- and binary-compatible (use optional default parameters or overloads).

## 1. OS Process Scheduling Contract (`ProcessRunner`)

```csharp
public static void ApplyExecutionScheduling(Process process, bool backgroundMode)
```
- `backgroundMode == false` (default): sets `process.PriorityClass = ProcessPriorityClass.Normal` and on Windows 11+ (`build >= 22000`) invokes `SetProcessInformation(ProcessPowerThrottling)` with `ControlMask = 0x1, StateMask = 0x0` (EcoQoS disabled).
- `backgroundMode == true`: sets `process.PriorityClass = ProcessPriorityClass.BelowNormal` and allows OS EcoQoS power management.
- Never throws on exited process, restricted permissions, or older OS builds.

## 2. Thread Budgeting, GPU Buffers, HDR & Codec Defaults (`CommandBuilder`)

### Extended Optional Parameters on `BuildArguments`
```csharp
public static List<string> BuildArguments(
    ConversionSettings s,
    string inputPath,
    string outputPath,
    double? totalDurationSeconds = null,
    double? sourceAudioKbps = null,
    int? pass = null,
    string passLogFile = null,
    bool isStillImage = false,
    EncoderCapabilities capabilities = null,
    MediaInfo sourceInfo = null,
    LoudnormStats loudnormStats = null,
    int concurrentWorkers = 1,
    int? logicalCores = null,
    bool forceCpuToneMap = false,
    bool forceConservativeGpuFlags = false)
```

### Key Behavioral Contracts
- **Thread Budgeting (`concurrentWorkers > 1`)**:
  - `libsvtav1`: merges `lp=1` (if `workers >= 4` or `cores <= 8`) or `lp=2` into `-svtav1-params` unless `lp` already specified. Never emits `-threads` for `libsvtav1`.
  - `libx265`: merges `pools=<max(2, cores/workers)>:frame-threads=<workers >= 4 ? 1 : 2>` into `-x265-params` unless `pools`/`frame-threads` already specified. Never emits `-threads` for `libx265`.
  - `libx264` / `libvpx-vp9` / `libaom-av1` / `libvvenc`: emits `-threads <clamp(cores/workers, 2, 16)>` unless `-threads` already in `ExtraArgs`.
  - Filtergraph: emits `-filter_threads <clamp(cores/max(1,workers), 2, 4)>` when `concurrentWorkers > 1` or GPU zero-copy pipeline active (unless user set `-filter_threads`).
- **GPU Buffers & Modern NVENC Flags**:
  - Zero-copy GPU pipeline emits `-extra_hw_frames 24` (before `-i`, unless user set `-extra_hw_frames`) and output `-thread_queue_size 256` (when not overridden).
  - When `!forceConservativeGpuFlags`:
    - `GpuQuality == UltraHighQuality` on `hevc_nvenc`/`av1_nvenc`: `-tune uhq`, `-b_ref_mode middle`, `-lookahead_level 2`.
    - `GpuQuality == UltraHighQualityTemporal` on `hevc_nvenc`/`av1_nvenc`: adds `-tf_level 4`, `-bf 4`.
    - `GpuSplitEncode == true` on `hevc_nvenc`/`av1_nvenc` (without `-weighted_pred`): `-split_encode_mode forced`.
    - 8-bit source -> 10-bit `hevc_nvenc`/`av1_nvenc` without CUDA filter: `-highbitdepth 1`; with CUDA pipeline: `scale_cuda=...:format=p010le`.
  - `IsGpuAdvancedFlagError(string stderr)`: matches driver rejections of `uhq`/`tf_level`/`split_encode_mode`/`lookahead_level` to trigger a single retry with `forceConservativeGpuFlags: true`.
- **HDR Tone-Mapping Priority**:
  - When `NeedsHdrToSdrToneMap(...) && !forceCpuToneMap`:
    1. If `capabilities.SupportsLibPlacebo`: use `libplacebo=tonemapping=bt.2390:peak_detect=true:gamut_mode=perceptual:colorspace=bt709:color_primaries=bt709:color_trc=bt709:format=...` (Vulkan zero-copy when targeting `*_vulkan`).
    2. Else if `*_qsv` + `vpp_qsv` + `sourceInfo.HasHdrMasteringMetadata`: use zero-copy `vpp_qsv=tonemap=1:format=nv12`.
    3. Else CPU `zscale` + `tonemap`.
  - `IsGpuToneMapError(string stderr)`: detects Vulkan/libplacebo/vpp_qsv runtime init errors to trigger single retry with `forceCpuToneMap: true`.
- **Hybrid HW Decode for Slow CPU Encodes**:
  - When `HardwarePipeline == Auto`, `sourceInfo.Height >= 1440 || sourceInfo.Width >= 2560`, codec in `{libsvtav1, libx265, libvvenc}`, no user `-hwaccel`, and `capabilities.AvailableHwAccels` contains `d3d11va`/`cuda`/`qsv`: emit `-hwaccel <best>` (no `-hwaccel_output_format`).
- **Perceptual Software Defaults (Clarification Q1)**:
  - `libsvtav1`: when `PixFormat` is null/empty, default `effectivePixFmt = "yuv420p10le"` and merge `tune=0:enable-variance-boost=1` into `-svtav1-params` (respecting user overrides); if `Av1FastDecode == true`, merge `fast-decode=2`.
  - `libx265`: only when `PerceptualHevc == true`, default `effectivePixFmt = "yuv420p10le"` (if Auto) and merge `aq-mode=3` + (`no-sao=1` if CRF <= 22 else `limit-sao=1`) into `-x265-params`.
- **2-Pass Loudnorm (`FR-020`)**:
  - Pass 1 includes `-map 0:a:0 -vn -sn -dn`.
  - Pass 2 emits `-ar <ResolveLoudnormSampleRate(sourceInfo?.AudioSampleRate)>` (`44100` or `48000`, default `48000`) unless `-ar` is already in `ExtraArgs`.
- **MP4/MOV Finalization (`FR-022`)**:
  - `WebFastStart` -> `-movflags +faststart`
  - `PreReservedFastStart` -> `-moov_size <ComputeReservedMoovBytes(duration, hasSubtitles)>` (clamped `64 KB..16 MB`)
  - `Fragmented` -> `-movflags +frag_keyframe+empty_moov+default_base_moof`
  - `LocalStandard` -> no `-movflags` rewrite flag.

## 3. Fast Keyframes, Direct-Seek Chunking, LPT & Scene Cuts (`MediaInfoReader`, `CommandBuilder`)

```csharp
// MediaInfoReader
public static IReadOnlyList<double> ParsePacketKeyframeTimestamps(string csvOutput)
public static IReadOnlyList<double> ParseSceneCutTimestamps(string ffmpegStderr)
public static Task<IReadOnlyList<double>> DetectSceneCutsAsync(
    string ffmpegPath, string inputFile, bool useVulkanScdet, double threshold = 12.0, CancellationToken ct = default)

// CommandBuilder
public static bool SupportsDirectSeekChunking(string inputPath, MediaInfo sourceInfo)
public static IReadOnlyList<ChunkTimeSpan> BuildChunkSpans(
    IReadOnlyList<double> splitTimes, double totalDurationSeconds)
public static IReadOnlyList<ChunkTimeSpan> OrderChunksLongestFirst(IReadOnlyList<ChunkTimeSpan> spans)
public static IReadOnlyList<double> AlignSceneCutsToKeyframes(
    IReadOnlyList<double> sceneCuts, IReadOnlyList<double> keyframes, double totalDurationSeconds,
    double minChunkSeconds = 8.0, double maxChunkSeconds = 60.0)
public static List<string> BuildDirectSeekChunkEncodeArguments(
    ConversionSettings s, string originalInputPath, string segmentOutputPath,
    double startSeconds, double durationSeconds, int concurrentWorkers = 1,
    int? logicalCores = null, EncoderCapabilities capabilities = null, MediaInfo sourceInfo = null)
```

## 4. Perceptual Scoring & Worker Benchmarking (`QualityOptimizer`)

```csharp
public static double? ParseXpsnrScore(string output)
public static double GetTargetThreshold(QualityTargetLevel level, PerceptualMetricMode resolvedMetric)
public static int? ResolveVmafSubsample(AnalysisDepth depth) // Quick=5, Balanced=3, Thorough=1 (always odd!)
public static PerceptualMetricMode ResolveEffectiveMetric(
    PerceptualMetricMode requested, AnalysisDepth? depth, EncoderCapabilities caps)
public static Task<WorkerBenchmarkResult> BenchmarkWorkersAsync(
    string ffmpegPath, string inputPath, ConversionSettings settings,
    EncoderCapabilities capabilities, MediaInfo sourceInfo,
    IProgress<string> statusProgress = null, CancellationToken ct = default)
```
- Metric filtergraph contract:
  - Always passes `-an -sn -dn`.
  - When scaling needed: `[0:v][1:v]scale=rw:rh:flags=bicubic[d];[d]setpts=PTS-STARTPTS[ds];[1:v]setpts=PTS-STARTPTS[r];[ds][r]<metricFilter>`.
  - When `sourceHeight > 1440` and `VMAF`: appends `model=version=vmaf_4k_v0.6.1` (with automatic retry without explicit model if build omits it).
  - GPU candidates probe using `HardwarePipelineMode.Auto` (single retry with `ForceCpu` on probe failure).

## 5. Optional Rigaya Turbo GPU Backends (`NativeGpuBackend`)

```csharp
public static bool IsVendorHardwarePresent(RigayaVendor vendor, EncoderCapabilities capabilities)
public static string FindInstalledExecutable(RigayaVendor vendor, string configuredPath, string presetsDir)
public static RigayaReleaseAsset ParseReleaseAsset(RigayaVendor vendor, string releaseJson)
public static Task<string> DownloadAndInstallAsync(
    RigayaVendor vendor, string presetsDir, IProgress<int> progress, CancellationToken ct = default)
public static RigayaBackendPlan TryBuildConversionPlan(
    ConversionSettings s, string inputPath, string outputPath, MediaInfo sourceInfo,
    EncoderCapabilities capabilities, string configuredExePath, string presetsDir)
public static ProgressInfo ParseRigayaProgressLine(string line, double? totalDurationSeconds)
```
- **Security invariants**:
  - `configuredPath` rejected unless `Path.IsPathFullyQualified(configuredPath)` and file exists.
  - `DownloadAndInstallAsync`: HTTPS-only, manual redirect validation, required `sha256:` digest verification (fail-closed), `.7z` validated via `System32\tar.exe -tf` (zip-slip, <= 2000 entries, <= 1 GB) before extraction, atomic swap with rollback into `<PresetsDir>\tools\<Vendor>\`.
  - `TryBuildConversionPlan`: returns `CanUse = false` with explicit `BypassReason` whenever tool absent, hardware vendor mismatches codec, 2-pass loudnorm/GIF/audio-only/unsupported `-vf`/custom `ExtraArgs` present -> caller runs FFmpeg seamlessly.

## 6. UI Automation & Accessibility Contract (`MainForm`, `SmartAnalysisForm`)

- Preserve all existing `Name`/`AutomationId` identifiers consumed by `AliHaFFMPEG.UiTests`.
- Keep legacy `chkChunkedParallel` test compatibility or update `AliHaFFMPEG.UiTests` cleanly while naming new controls deterministically (`chkBackgroundMode`, `cmbChunkingMode`, `cmbMp4FastStart`, `cmbGpuQuality`, `chkGpuSplitEncode`, `chkGpuDeinterlace`, `chkPerceptualHevc`, `chkAv1FastDecode`, `cmbPerceptualMetric`, `btnBenchmarkWorkers`, `cmbTurboGpuBackend`, `btnTurboGpuSetup`).
- Every new control has sequential `TabIndex`, `AccessibleName`, tooltip, `DESIGN.md` Dark Studio + High Contrast styling (`>= 4.5:1`), and zero em/en dashes.
