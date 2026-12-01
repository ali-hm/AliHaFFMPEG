# Research: High-Performance Encoding Pipeline and Hardware Optimization

**Feature**: `008-high-performance-pipeline`
**Date**: 2026-11-29
**Verification Basis**: Direct inspection of `AliHaFFMPEG.Core`, `AliHaFFMPEG`, `AliHaFFMPEG.Core.Tests`, `AliHaFFMPEG.UiTests`, and live FFmpeg capability queries against installed `ffmpeg version N-126636-g1ef0d9d701-20260918` (BtbN GPL build).

---

## Phase 1: Concurrency & Probe Acceleration

### 1. Parallel Queue Execution & Intake `ffprobe` Pool
- **Current bottleneck (`AliHaFFMPEG/MainForm.cs`)**:
  - `btnConvert_Click` executes queue items strictly sequentially in a single `for (var i = 0; i < items.Count; i++)` loop backed by a single mutable `Process process`, `_runStopSignal`, `_currentPass`/`_totalPasses`, `_lastOutputSeconds`, and `_lastSpeed`.
  - `RunQueueProbeLoopAsync` pops one `QueueItem` at a time from `_queueProbeBacklog`, awaiting `MediaInfoReader.GetMediaInfoAsync` sequentially and halting when `converting` turns `true`.
- **Decision**:
  - Introduce a `WorkerExecutionPolicy` / `ConcurrencyMode` (`Auto`, `1`, `2`, `3`, `4`) persisted additively in `UiSettings.WorkerConcurrency`.
  - Replace single global `MainForm.process` / progress fields with per-job execution state on `QueueItem` (`ActiveProcess`, `StopSignal`, `LastOutputSeconds`, `LastSpeed`, `CurrentPass`, `TotalPasses`, `WorkerErrorTail`, `LogLines`), coordinating workers via `SemaphoreSlim(maxSlots, maxSlots)`.
  - `Auto` policy (`WorkerConcurrencyPlanner` inside `CommandBuilder` or `QualityOptimizer`):
    - Hardware GPU (`*_nvenc`, `*_qsv`, `*_amf`, `*_mf`) or stream copy (`copy`): `Math.Clamp(Environment.ProcessorCount >= 8 ? 3 : 2, 1, 3)` (capped at `2` when targeting NVENC unless >1080p/modern card signals >2 sessions, with automatic session-limit step-down).
    - Heavy software encodes (`libsvtav1`, `libaom-av1`, `libx265`, `libvpx-vp9`, `libvvenc`): `Environment.ProcessorCount >= 12 ? 2 : 1`.
    - Standard `libx264` / audio-only: `Environment.ProcessorCount >= 8 ? 2 : 1`.
  - **GPU session-limit step-down**: When a parallel GPU encode fails with known session-limit stderr patterns (for example, `OpenEncodeSessionEx failed`, `incompatible client key`, `out of memory`, `maximum number of simultaneous`, or NVENC session limit codes) while >1 worker is active, acquire an internal GPU slot reduction (`activeMaxGpuSlots = Math.Max(1, activeMaxGpuSlots - 1)`), re-queue the failed item once for retry at reduced concurrency, and log `[Worker Pool] GPU session limit reached; stepping down concurrency to N and retrying`.
  - **Intake `ffprobe` parallelism**: Run `RunQueueProbeLoopAsync` with `SemaphoreSlim(4, 4)` (max 4 concurrent `ffprobe` processes) marshaling row updates back onto the UI thread without overlapping `converting` if desired or bounded at 2 during idle.
- **Alternatives Considered**: Thread-affinity pinning or splitting `MainForm` into a background service host. Rejected to respect Constitution Principle II (extend `MainForm` and `QueueItem` directly without extra abstraction layers).

### 2. Accelerated Smart Analysis & Auto Optimal Probing
- **Current bottleneck (`AliHaFFMPEG.Core/QualityOptimizer.cs`)**:
  - Sequential extraction of lossless `ffv1` reference slices (`ref_{s}.mkv`), followed by sequential candidate loop (`6-20` candidates x `1-3` slices x `2` processes: encode + metric compare).
  - `BuildMetricCompareArgs` runs bare `libvmaf` (often defaults to 1 thread or underutilized threading) and always executes `[1:v][0:v]scale2ref=flags=bicubic` even when candidate resolution already matches reference.
- **Empirical FFmpeg check (`ffmpeg -h filter=libvmaf`)**:
  - Verified exact filter options: `n_threads=<int>` (`0..UINT32_MAX`) and `n_subsample=<int>` (`1..UINT32_MAX`).
- **Decision**:
  - **Parallel candidate/slice lanes**: Run candidate probes via two coordinated `SemaphoreSlim` pools: a CPU probe pool (`Math.Clamp(Environment.ProcessorCount / 4, 1, 4)` workers, keeping each software probe bounded or avoiding core oversubscription) and a GPU probe lane (`SemaphoreSlim(1, 2)`), so GPU probes overlap cleanly with CPU probes without competing for GPU sessions. Keep `Stopwatch` encode-time measurement fair per candidate (`SpeedRatio` measured on wall time per slice while accounting for single-candidate latency when concurrency > 1: note that running 2 CPU-saturating candidates in parallel splits CPU cores, so **either** run `AutoOptimal` slices for the single CRF in parallel while keeping `SmartAnalysis` CPU-heavy candidates at `1-2` + overlapping GPU lane + overlapping metric scoring with the *next* encode!).
  - **Pipeline overlap (Producer-Consumer)**: Even more accurate for `SpeedRatio`! Run **encode** in the foreground CPU/GPU lane (so each candidate's `Stopwatch` speed measurement is uncontested and accurate!) while running **`libvmaf` / `ssim` scoring** asynchronously in a separate bounded scoring lane (`SemaphoreSlim(2)`) as soon as a slice finishes encoding! That preserves 100% accurate single-job `EstimatedEncodeSeconds` while overlapping metric scoring with the next encode AND parallelizing `ref` slice extraction across the 1-3 offsets (`Task.WhenAll`).
  - **Lightweight reference slice storage**: Use `-c:v utvideo` (or `-c:v ffvhuff`, falling back to `rawvideo`/`ffv1`) or check `-c:v utvideo` speed vs `ffv1`; and **pre-scale** reference slices when `baseSettings.ScaleHeight` (or `1080p` Thorough downscale) applies so `BuildMetricCompareArgs` omits `scale2ref` whenever `encoded` and `reference` already share dimensions (keeping `scale2ref` only when candidate alters scale).
  - **Multi-threaded / subsampled `libvmaf`**:
    - Always pass `n_threads=<Math.Clamp(Environment.ProcessorCount, 1, 16)>` when `useVmaf` is enabled (probed safely or via `libvmaf=n_threads=N:n_subsample=M` with fallback if `libvmaf` rejects an option).
    - Pass `n_subsample=3` in `Quick` depth, `n_subsample=2` in `Balanced` depth, and `n_subsample=1` (every frame) in `Thorough` and `AutoOptimal` modes.
- **Alternatives Considered**: Unbounded `Parallel.ForEach` across all 20 candidates simultaneously. Rejected because 20 simultaneous `libsvtav1`/`libx265` processes would distort `SpeedRatio` (`EstimatedEncodeSeconds`) due to heavy thread contention and could OOM on 4K clips. Producer-consumer overlap (uncontested encode lane + async metric lane + parallel GPU/CPU non-competing lanes + parallel slice extraction + `n_threads`/`n_subsample`) gives the 2.5x+ speedup while keeping `EstimatedEncodeSeconds` accurate!

---

## Phase 2: Zero-Copy Hardware Pipeline & GPU Rate-Control Quality

### 3. Zero-Copy Hardware Decode, Scale, and Encode Pipeline
- **Empirical FFmpeg check (`ffmpeg -hwaccels` & filter probes)**:
  - Supported `hwaccels`: `cuda`, `qsv`, `d3d11va`, `d3d12va`, `amf`, `vulkan`, `dxva2`, `opencl`.
  - Verified exact GPU scale filters in installed BtbN build:
    - NVIDIA CUDA: `scale_cuda=w=<w>:h=<h>:interp_algo=lanczos` (also supports `force_original_aspect_ratio`, `force_divisible_by=2`, `format=nv12`/`p010le`).
    - Intel QSV: `scale_qsv=w=<w>:h=<h>:mode=hq` (also `format=nv12`/`p010le`).
    - AMD AMF: `scale_amf` does **NOT** exist; the real filter is **`vpp_amf`** (`vpp_amf=w=-2:h=1080:force_original_aspect_ratio=decrease:force_divisible_by=2`!).
- **Decision**:
  - Add `HardwarePipelineMode` enum (`Auto`, `ForceCpu`) on `ConversionSettings` (default `Auto`), surfaced cleanly in `MainForm` (`chkHwDecode` / `cmbHwDecode` on `General` tab).
  - When `HardwarePipelineMode == Auto` and `CommandBuilder.IsHardwareEncoder(videoCodec)` and `s.Format != "gif"` and no CPU-only filters exist in `ExtraArgs` (`yadif`, `hqdn3d`, `loudnorm` ok since audio, `-vf` / `-filter_complex` containing CPU filters, `tonemap` HDR-to-SDR CPU filter):
    - **`*_nvenc`** (when build has `cuda` + `scale_cuda` if scaling): prepend `-hwaccel cuda -hwaccel_output_format cuda` before `-i`. When scaling (`ScaleHeight`), emit `scale_cuda=w=-2:h='min(H,ih)':interp_algo=lanczos` (note: check `scale_cuda` expression support on `min(H,ih)` during Phase 2 integration test - if `scale_cuda` rejects `min(H,ih)`, compute clamped target height directly when `MediaInfo.Height` is known, or pass `force_original_aspect_ratio=decrease`!). Note: `-pix_fmt` on NVENC CUDA surface frames is passed inside `scale_cuda=...:format=nv12/p010le` or skipped when `hwaccel_output_format cuda` stays native (`p010le`/`nv12` handled via `hwdownload,format=...` only if needed).
    - **`*_qsv`** (when build has `qsv` + `scale_qsv`): `-hwaccel qsv -hwaccel_output_format qsv` + `scale_qsv=w=-2:h=<H>:mode=hq`.
    - **`*_amf`**: `-hwaccel d3d11va -hwaccel_output_format d3d11` + `vpp_amf=w=-2:h=<H>` (or `-hwaccel amf` if `vpp_amf` accepts `amf` frames - verify live in Phase 2 tests, with `Auto` fallback if probe/runtime fails!).
  - **Runtime fallback (Clarified Q2 = Option B)**: If a conversion using `hwaccel` exits non-zero with hardware decode/surface failure patterns (or any non-zero exit when `hwaccel` was auto-injected and output was not yet produced/zero progress), `MainForm` logs `[HW Pipeline] GPU decode failed; retrying with CPU decode/scale` and retries the item once with `HardwarePipelineMode.ForceCpu`.
- **Alternatives Considered**: `d3d11va` without `hwaccel_output_format` (still copies VRAM -> RAM -> VRAM). Zero-copy `hwaccel_output_format` + GPU filter keeps frames in VRAM for full speed, with automatic single CPU fallback.

### 4. Upgraded Hardware Rate Control, Multipass & Lookahead
- **Empirical FFmpeg check (`ffmpeg -h encoder=...`)**:
  - **`*_nvenc` (`h264_nvenc`, `hevc_nvenc`, `av1_nvenc`)**:
    - All three support `-multipass fullres` (exact enum `fullres` = `2`, `qres` = `1`, `disabled` = `0`).
    - When `QualityMode` is `Bitrate` or `TargetSizeMb` and user has not set `-multipass` in `ExtraArgs`, emit `-rc vbr -multipass fullres` (alongside existing `-spatial-aq 1 -rc-lookahead 32`), plus `-b_ref_mode middle` on `h264_nvenc` / `hevc_nvenc` when supported (verify `av1_nvenc` `b_ref_mode` support carefully during probe/tests; existing research note in `specs/005` flagged older NVENC B-frame constraints for `-temporal-aq`, so keep `-multipass fullres` scoped safely and guard driver-dependent flags!).
  - **`*_amf` (`h264_amf`, `hevc_amf`, `av1_amf`)**:
    - Currently `CommandBuilder` emits `-rc cqp -qp_i N -qp_p N` and `SupportsEncoderPreset` returns `false`!
    - Verified AMF options:
      - `-rc qvbr -qvbr_quality_level <N>` exists across ALL THREE (`h264_amf`, `hevc_amf`, `av1_amf`)! (`av1_amf` `qvbr_quality_level` range is `-1..51`, matching CRF scale cleanly instead of multiplying by 5 for `cqp`!)
      - `-quality` (`balanced`, `speed`, `high_quality`) exists across ALL THREE (`h264_amf`, `hevc_amf`, `av1_amf`), mapped from UI `EncoderPreset` (`ultrafast..fast` -> `speed`, `medium` -> `balanced`, `slow..placebo` -> `high_quality`)!
      - `-preanalysis 1` exists across ALL THREE (`h264_amf`, `hevc_amf`, `av1_amf`), and `-vbaq 1` exists on `h264_amf` / `hevc_amf` (while `av1_amf` uses `-pa_paq_mode 1`).
      - Probe/gate `qvbr` / `preanalysis` cleanly or emit when detected in `EncoderCapabilities`, with fallback to `cqp` if AMF driver rejects `qvbr`!
  - **`*_qsv` (`h264_qsv`, `hevc_qsv`, `av1_qsv`)**:
    - `h264_qsv` supports `-look_ahead 1 -look_ahead_depth 40` + `-extbrc 1 -adaptive_i 1 -adaptive_b 1`.
    - `hevc_qsv` and `av1_qsv` support `-extbrc 1 -look_ahead_depth 40 -adaptive_i 1 -adaptive_b 1` (they do NOT accept `-look_ahead 1`!).

---

## Phase 3: Color Fidelity, Perceptual Defaults, Safety Guards & Next-Gen Codecs

### 5. HDR Metadata Preservation & Automatic SDR Tone-Mapping
- **Current gap (`MediaInfoReader.cs` -> `CommandBuilder.cs`)**:
  - `MediaInfo` already captures `ColorTransfer` (`smpte2084` / `arib-std-b67`), `IsHdr`, and `PixelFormat`, and `CompatibilityChecker` warns when 8-bit `PixFormat` is used on an HDR source. `CommandBuilder` does not act on `IsHdr` yet.
- **Empirical FFmpeg check (`zscale`, `tonemap`, `libplacebo`)**:
  - Both `zscale` + `tonemap=hable` (`libzimg`) and `libplacebo` exist in standard BtbN FFmpeg builds.
- **Decision**:
  - Extend `MediaInfo` (in `MediaInfoReader.cs`) to also parse `color_primaries` and `color_space` from `ffprobe` streams (`ColorPrimaries`, `ColorSpace`) alongside `color_transfer`.
  - Add `HdrHandlingMode` (`Auto` default, `DisableToneMapping`) or `DisableHdrToneMapping` flag on `ConversionSettings` + UI toggle (`General` tab).
  - **10-bit HDR preservation**: When `MediaInfo.IsHdr == true` and targeting a 10-bit-capable encoder (`libx265`, `libsvtav1`, `libaom-av1`, `libvpx-vp9`, `hevc_nvenc`, `av1_nvenc`, `hevc_qsv`, `av1_qsv`, `hevc_amf`, `av1_amf`, `libvvenc`) with empty or 10-bit `PixFormat` (`yuv420p10le`/`p010le`), automatically select 10-bit (`yuv420p10le` normalized via `NormalizePixelFormat`) and preserve `-color_primaries`, `-color_trc`, `-colorspace` (e.g. `bt2020`, `smpte2084` or `arib-std-b67`, `bt2020nc`) unless overridden in `ExtraArgs`.
  - **Automatic HDR-to-SDR tone-mapping (Clarified Q3 = Option A)**: When `MediaInfo.IsHdr == true` and output targets 8-bit (`PixFormat` explicitly `yuv420p`/`nv12`, or codec is 8-bit `libx264`/`h264_*`/`mpeg*`) and tone-mapping is not disabled:
    - If `zscale` + `tonemap` are in `_availableFilters`, prepend `zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv,format=yuv420p` into the `-vf` chain (before scaling or after deinterlace/before scale, forcing CPU pipeline for that step) + tag `-color_primaries bt709 -color_trc bt709 -colorspace bt709`.
    - If `zscale`/`tonemap` are absent, emit compatibility warning instead of failing.

### 6. Perceptual 10-Bit Defaults, Keep-Original Guard & Two-Pass Loudness
- **10-bit & SVT-AV1 visual tuning**:
  - Update `BuiltInPresets`: `"Compact universal (HEVC 1080p)"` (`PixFormat = "yuv420p10le"`), `"Half the size (H.265 / x265)"` (`PixFormat = "yuv420p10le"`), and append `-svtav1-params tune=0:scd=1` for SVT-AV1 compression presets / `CommandBuilder` defaults when user hasn't specified `-svtav1-params` (with care to merge or honor `film-grain=8` when Quick Chip is toggled - see `FfmpegArgValidator` / `CommandBuilder` param merging!).
  - In `QualityOptimizer.BuildCandidatePlans`, include `10-bit` candidates (`libx265 yuv420p10le`, `libsvtav1 yuv420p10le`) in `Balanced` depth (not only `Thorough`), keeping `Quick` compact.
- **Keep-original / skip-if-larger guard (Clarified Q4 = Option B)**:
  - Opt-in `UiSettings.KeepOriginalIfLarger` (default `false`), exposed via checkbox on `General` tab.
  - Only runs on full-length video re-encodes (bypassed when `TrimStartSeconds`/`TrimEndSeconds` are set, `IsAudioOnlyFormat`, `gif`, or `VideoCodec == "copy"`).
  - Stages output to `<dir>\<name>.aliha_tmp.<ext>` (so original input is never overwritten before checking!).
  - If `stagedBytes >= inputBytes`:
    - Delete `stagedPath`.
    - If `outputPath` is the same file as `inputPath` (or output dir/container equals input): leave original untouched and mark `QueueItem.Status = QueueStatus.KeptOriginal` (or `Done` with clear `"Kept original (output +X% larger)"` summary).
    - If destination path or container differs: run fast `-c copy` remux (when container differs and compatible) or `File.Copy(inputPath, outputPath, overwrite: true)` when container is identical, and report `"Kept original"` summary.
  - Otherwise move staged file atomically to `outputPath`.
- **Two-pass EBU R128 loudness (`loudnorm`)**:
  - Verify `ffmpeg -h filter=loudnorm`: supports `print_format=json` on pass 1 (`-af loudnorm=I=-16:TP=-1.5:LRA=11:print_format=json -f null NUL`), producing JSON keys `input_i`, `input_tp`, `input_lra`, `input_thresh`, `target_offset`.
  - Pass 2 runs `-af loudnorm=I=-16:TP=-1.5:LRA=11:measured_I=...:measured_TP=...:measured_LRA=...:measured_thresh=...:offset=...:linear=true:print_format=summary`.
  - Trigger two-pass loudness cleanly whenever `ConversionSettings.TwoPassLoudnorm` is enabled (or `ExtraArgs` requests `-af loudnorm` via the `Loudness fix (EBU R128)` preset / Quick Chip, with single-pass fallback if JSON metrics fail to parse).

### 7. VVC (`libvvenc`) & Windows Media Foundation (`*_mf`) Codecs
- **Empirical FFmpeg check (`libvvenc`, `h264_mf`, `hevc_mf`, `av1_mf`)**:
  - `libvvenc`: accepts `-preset` (`faster`, `fast`, `medium`, `slow`, `slower`), `-qp <0..63>` (does NOT use `-crf`!), `-qpa 1`, `-tier main`.
  - `h264_mf`, `hevc_mf`, `av1_mf`: accept `-rate_control <u_vbr|pc_vbr|cbr>`, `-quality <0..100>`, `-hw_encoding true`. Add to `HardwareEncoderNames` (or separate MF probe in `ProbeWorkingHardwareEncodersAsync`) and `EncoderCatalog.PreferredVideo` (`libvvenc`), map presets (`NormalizeEncoderPreset`), map quality (`AppendQuality` using `-qp` for `libvvenc` and `-rate_control u_vbr -quality <mapped>` for `*_mf`), and add container checks (`CompatibilityChecker` + `ContainerCatalog` guidance).

---

## Phase 4: Single-File Chunked Parallelism & Queue Crash Recovery

### 8. Keyframe/Scene-Aligned Chunked Parallel Encoding
- **Eligibility**:
  - Opt-in `ConversionSettings.ChunkedParallel` (default `false`) + `UiSettings`.
  - Requires: video re-encode, software codec (`libsvtav1`, `libx265`, `libvpx-vp9`, `libaom-av1`, `libvvenc`), `QualityMode` in (`Crf`, `AutoOptimal`, or `Bitrate` 1-pass), `effectiveDuration >= 60s`, no time-stateful filters (`minterpolate`, `loudnorm`, `yadif` is fine per-GOP if overlap/exact timestamps hold, though safest to require simple filter graph or no stateful multi-frame filters), and `ffprobe` confirming `>= 4` video packets/keyframes and constant/clean timestamps. Otherwise automatically fall back to standard single-process encode with a status log note.
- **Pipeline**:
  1. Probe keyframe timestamps using `ffprobe -select_streams v:0 -skip_frame nokey -show_entries packet=pts_time -of csv=p=0` (or fast index read).
  2. Partition keyframe list into `N` roughly equal segments (`targetChunkSeconds ~ 20-45s`, minimum 4 segments / capped cleanly so disk overhead stays bounded).
  3. Extract/encode each video chunk cleanly (`-ss <k_i> -to <k_{i+1}>` or lossless segment copy `-f segment -segment_times` + parallel encode with `-an -sn` so timestamps align identically!). Using `-f segment -c:v copy -an -sn` avoids seeking inaccuracy and variable-FPS drift when cutting!
  4. Encode chunks across the Phase 1 `SemaphoreSlim` worker pool, persisting each completed chunk in the job's checkpoint manifest.
  5. Remux audio/subtitles (`-an` omitted on final mux) via `ffmpeg -f concat -safe 0 -i concat_list.txt -i <original_input> -map 0:v:0 -map 1:a? -map 1:s? -c:v copy -c:a <audio> -c:s <subs> <output>`.
  6. Note: Verify `concat` with `-i <original_input>` handles trim windows (`-ss`/`-to` on input 1) and clean cleanup of chunk temp folder!

### 9. Persistent Queue & Chunk Checkpointing (Clarified Q5 = Option B)
- **Storage**: `%APPDATA%\AliHaFFMPEG\queue-state.json` (or `ALIHA_DATA_DIR\queue-state.json`), written atomically via `AppUpdater.WriteFileAtomically`.
- **Save triggers**: On queue add/remove/clear/override change, on batch start, and on each completed file or chunk.
- **Startup lifecycle (Clarified Q5 = Option B)**:
  - On `MainForm` load: if `queue-state.json` exists and contains unfinished (`Pending`, `Converting`, `Paused`, or partially chunked) items, prompt once: `"Unfinished batch found (N items). Restore previous queue and resume progress?"` (`Restore` / `Discard`).
  - If all recorded items were already `Done`/`Failed`/`Canceled` with no active chunk checkpoint, clear `queue-state.json` silently.
  - On `Restore`: verify source files exist (mark missing inputs as `Failed` / `"Source file missing"` without crashing), restore `OverrideSettings`/`OverrideLabel`, and preserve chunk folder references so `Convert` skips already-encoded segments.
  - On `Discard` (or `Clear Queue`): delete `queue-state.json` and recursively clean up any orphaned `aliha_chunks_*` temp directories tracked in the manifest.
