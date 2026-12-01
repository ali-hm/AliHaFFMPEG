# Pipeline Contracts: High-Performance Encoding & Hardware Optimization

**Feature**: `008-high-performance-pipeline`
**Date**: 2026-11-29

All contracts preserve existing public `AliHaFFMPEG.Core` signatures, UI `AutomationId` values, and security validation rules.

---

## 1. Phase 1 Contracts (Concurrency & Probe Acceleration)

### `CommandBuilder` / Worker Concurrency Planner (`AliHaFFMPEG.Core`)
- `public static int ResolveAutoConcurrency(IReadOnlyList<ConversionSettings> itemSettingsList, int logicalCores)`
  - Returns `1`..`3` based on workload: `1-2` for heavy software codecs (`libsvtav1`, `libaom-av1`, `libx265`, `libvpx-vp9`, `libvvenc`) using `logicalCores >= 12 ? 2 : 1`; `2-3` for hardware encoders (`*_nvenc`, `*_qsv`, `*_amf`, `*_mf`) or stream copy (`copy`); `1-2` for `libx264`/audio.
- `public static bool IsGpuSessionLimitError(string stderr)`
  - Detects hardware session-limit failures (`OpenEncodeSessionEx failed`, `maximum number of simultaneous`, `incompatible client key`, `NVENC` session cap errors) so `MainForm` steps down GPU concurrency and retries once cleanly.

### `QualityOptimizer` Acceleration (`AliHaFFMPEG.Core/QualityOptimizer.cs`)
- `BuildMetricCompareArgs(string encodedSlicePath, string referenceSlicePath, bool useVmaf)` (existing signature preserved!) plus optional overload:
  - `BuildMetricCompareArgs(string encodedSlicePath, string referenceSlicePath, bool useVmaf, int? vmafThreads = null, int? vmafSubsample = null, bool skipScale2Ref = false)`
  - Emits `libvmaf=n_threads=<N>` (and `:n_subsample=<M>` when `M > 1`) safely.
- Slice extraction in `FindOptimalCrfAsync` and `AnalyzeBatchOptionsAsync`:
  - Extracts 1..3 slices in parallel (`Task.WhenAll`) bounded by `SemaphoreSlim`.
  - Overlaps slice encoding (`Stopwatch`-timed uncontested lane) with async perceptual metric evaluation (`SemaphoreSlim(2)` scoring lane), maintaining deterministic temp directory cleanup in `finally`.

### UI Contracts (Phase 1)
- New `MainForm` control in `tlpGeneralGrid` (`tabGeneral`):
  - `cmbWorkerConcurrency` (`AccessibleName = "Concurrent conversion workers"`, `Items = ["Auto", "1", "2", "3", "4"]`, sequential `TabIndex`).
- Parallel execution invariants:
  - Each `QueueItem` maintains its own stderr/log buffer and progress metrics (`_progressLock` / item lock); batch `txtLog` shows active job logs cleanly without interleaving corrupt characters, and per-item log files under `%APPDATA%\AliHaFFMPEG\logs` remain isolated per `QueueItem`.
  - `RequestStop()` signals every active worker `CancellationTokenSource` + child `Process` (`"q"` followed by `Kill(true)` timeout).

---

## 2. Phase 2 Contracts (Zero-Copy GPU Pipeline & GPU Rate Control)

### Hardware Pipeline Arguments (`CommandBuilder.cs`)
- Existing `BuildArguments(...)` signature preserved with zero breaking changes; overload/settings use `s.HardwarePipeline` (`Auto` / `ForceCpu`) and optional `EncoderCapabilities` (default `null` preserves existing unit-test exact CLI string outputs!).
  - **CRITICAL BACKWARD-COMPATIBILITY RULE**: Existing `CommandBuilderTests` and `MoreCommandBuilderTests` call `CommandBuilder.BuildArguments(settings, in, out)` **without** `EncoderCapabilities` and assert exact CLI output for `h264_nvenc`, `hevc_nvenc`, `av1_nvenc`, `h264_qsv`, `h264_amf`, etc.! Therefore:
    - Hardware decode (`-hwaccel` / `scale_cuda` / `scale_qsv` / `vpp_amf`) activates when `EncoderCapabilities` (or explicit `HardwarePipeline == FullGpu` / capabilities passed by `MainForm`) confirms filter/hwaccel support and no CPU filters conflict!
    - Existing calls with `capabilities == null` preserve 100% of existing assertions unless tests opt in to `EncoderCapabilities`!
- **NVENC Multipass**:
  - When `videoCodec.EndsWith("_nvenc")` and `(QualityMode == Bitrate || QualityMode == TargetSizeMb)` and `!HasExtraFlag(extraTokens, "-multipass")`: emit `-rc vbr -multipass fullres` (verified across `h264_nvenc`, `hevc_nvenc`, `av1_nvenc`).
- **AMD AMF QVBR & Quality**:
  - When `videoCodec.EndsWith("_amf")` and `QualityMode` is `Crf`/`AutoOptimal` (with driver capability or default safe mode): emit `-rc qvbr -qvbr_quality_level <N>` plus mapped `-quality <speed|balanced|high_quality>` and `-preanalysis 1` (and `-vbaq 1` on H.264/HEVC AMF, `-pa_paq_mode 1` on AV1 AMF) when verified supported.
- **Intel QSV Lookahead**:
  - `h264_qsv`: `-look_ahead 1 -look_ahead_depth 40 -extbrc 1 -adaptive_i 1 -adaptive_b 1` (when not overridden in `ExtraArgs`).
  - `hevc_qsv` / `av1_qsv`: `-extbrc 1 -look_ahead_depth 40 -adaptive_i 1 -adaptive_b 1` (omits `-look_ahead 1`, which HEVC/AV1 QSV reject).
- **UI Control (`tabGeneral`)**:
  - `cmbHwPipeline` (`AccessibleName = "Hardware acceleration pipeline"`, `Items = ["Auto (GPU decode when possible)", "CPU decode only"]`).

---

## 3. Phase 3 Contracts (HDR, Quality Defaults, Bloat Guard, Loudness & New Codecs)

### HDR Preservation & Tone-Mapping (`CommandBuilder.cs`, `MediaInfoReader.cs`)
- `MediaInfoReader` parses `color_primaries` and `color_space` in addition to `color_transfer`.
- When `sourceInfo?.IsHdr == true`:
  - **10-bit preservation**: If target encoder supports 10-bit and output pixel format is unspecified or 10-bit (`yuv420p10le` / `p010le`), emit 10-bit format + `-color_primaries`, `-color_trc`, `-colorspace` matching source unless overridden in `ExtraArgs`.
  - **8-bit SDR tone-mapping**: When `s.HdrMode == HdrHandlingMode.Auto` and target pixel format/encoder is 8-bit (`yuv420p`, `libx264`, `h264_*`, `mpeg*`) and `zscale` + `tonemap` are available, insert `zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv,format=yuv420p` before scaling and force CPU decode for that job.
- **UI Control (`tabGeneral`)**:
  - `chkHdrToneMap` (`AccessibleName = "Auto tone-map HDR when converting to 8-bit SDR"`, checked by default).

### Keep-Original Bloat Guard (`MainForm.cs`)
- **UI Control (`tabGeneral`)**:
  - `chkKeepOriginalIfLarger` (`AccessibleName = "Keep original file if converted output is larger"`, unchecked by default).
- Staging & cleanup contract:
  - Always writes video re-encode to temporary sibling path `.aliha_tmp.<ext>` before final placement when guard applies.
  - Bypasses guard if `TrimStartSeconds`/`TrimEndSeconds` are set, `IsAudioOnlyFormat`, `gif`, or `VideoCodec == "copy"`.
  - Never touches/deletes original input file; deletes temporary `.aliha_tmp` when `stagedBytes >= inputBytes`, copies/stream-copies original only when destination path/container differs, and sets `QueueItem.Status = QueueStatus.KeptOriginal`.

### Two-Pass EBU R128 Loudness (`CommandBuilder.cs` + `MainForm.cs`)
- `CommandBuilder.ParseLoudnormJson(string output)` extracts `input_i`, `input_tp`, `input_lra`, `input_thresh`, `target_offset`.
- Pass 1 measures with `loudnorm=I=-16:TP=-1.5:LRA=11:print_format=json`; Pass 2 injects `measured_I`, `measured_TP`, `measured_LRA`, `measured_thresh`, `offset`, `linear=true`.

### VVC & Media Foundation Codecs (`EncoderCatalog.cs`, `CommandBuilder.cs`, `CompatibilityChecker.cs`)
- `EncoderCatalog.PreferredVideo` adds `libvvenc` (`VVC / H.266 - highest compression, very slow`).
- `EncoderCatalog.HardwareEncoderNames` adds `h264_mf`, `hevc_mf`, `av1_mf` (Windows Media Foundation).
- `CommandBuilder` emits `-qp <N> -qpa 1` for `libvvenc` (and maps preset to `faster..slower`) and `-rate_control u_vbr -quality <mapped> -hw_encoding true` for `*_mf`.
- `FfmpegArgValidator` and `CompatibilityChecker` preserve all existing security bounds (no `-progress`, balanced quotes, container checks for VVC/MF).

---

## 4. Phase 4 Contracts (Chunked Parallelism & Queue Recovery)

### Chunked Parallel Encoding (`CommandBuilder.cs` / `QualityOptimizer.cs` + `MainForm.cs`)
- **UI Control (`tabGeneral`)**:
  - `chkChunkedParallel` (`AccessibleName = "Chunked parallel encoding for long videos"`, unchecked by default).
- Pre-flight eligibility check (`CanUseChunkedEncoding(settings, mediaInfo)`): requires video re-encode, compatible software codec (`libsvtav1`, `libx265`, `libvpx-vp9`, `libaom-av1`, `libvvenc`), single-pass CRF/Bitrate/AutoOptimal, duration `>= 60s`, no time-stateful filters (`loudnorm`, `minterpolate`), and `ffprobe` keyframes >= 4; otherwise logs reason and uses standard single-process execution.
- Deterministic cleanup of `aliha_chunks_<guid>` on completion or explicit `Discard`/`Clear Queue`.

### Persistent Queue Checkpoint (`MainForm.cs`)
- File path: `Path.Combine(MainForm.PresetsDir, "queue-state.json")`, written via `AppUpdater.WriteFileAtomically`.
- Startup prompt (`MessageBox` Yes/No: `Restore` / `Discard`) appears only when unfinished work (`Pending`, `Converting`, or partial chunks) exists in `queue-state.json` and `ALIHA_SKIP_QUEUE_RESTORE != "1"` (test/automation safe override if needed, plus tested explicitly in UI tests).

---

## 5. Layout Containment & Accessibility Guarantees

- `tabVideo` stays strictly at 6 rows (`<= 192px`) so `Minimum(1040x680)` containment (`WinFormsClickThroughTests`) never breaks.
- New Phase 1-4 controls go cleanly into `tlpGeneralGrid` (`tabGeneral`, expanding from 2 rows to 5 compact rows inside `192px` height with `AutoScroll = true`) and `tlpAudioGrid` (`tabAudio`, adding row 1 `chkTwoPassLoudnorm`).
- Every new interactive control defines explicit `AccessibleName`, sequential `TabIndex` paired with its `Label`, Dark Studio styling (`WorkbenchTheme`), and OS `HighContrast` (`SystemColors.*`) fallback.
