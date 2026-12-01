# Technical Research: Ultra-Efficiency Encoding Engine (`009-ultra-efficiency-engine`)

**Date**: 2026-12-01  
**Verified Against**: Local `ffmpeg.exe N-126636-g1ef0d9d701` (SVT-AV1 v4.2.0, FFmpeg 8.x/9.x master), `ffprobe.exe`, Windows 11 `System32\tar.exe` (`bsdtar 3.8.9 / libarchive 3.8.9`), upstream `FFmpeg/FFmpeg`, `rust-av/Av1an`, `rigaya/NVEnc`/`QSVEnc`/`VCEEnc`, `HandBrake/HandBrake`, `Netflix/vmaf`, `alexheretic/ab-av1`, and `videolan/x265`.

## 1. Windows 11 Hybrid CPU Scheduling & EcoQoS Opt-Out (Phase 1 / US1)

- **Decision**: Default child encoding/analysis/chunk worker processes to `ProcessPriorityClass.Normal` and call Win32 `SetProcessInformation(ProcessPowerThrottling)` with `ControlMask = 0x1` (`PROCESS_POWER_THROTTLING_EXECUTION_SPEED`) and `StateMask = 0x0` (disable EcoQoS throttling) on Windows 11+ (`Environment.OSVersion.Version.Build >= 22000`), guarded in `try/catch` so older Windows versions or non-Windows test hosts silently no-op. Provide an opt-in persisted `BackgroundMode` (`BelowNormal` + skip EcoQoS opt-out).
- **Rationale**: `MainForm.cs` currently sets `ProcessPriorityClass.BelowNormal` on hidden (`CreateNoWindow = true`) `ffmpeg.exe` children. On Windows 11 Intel hybrid CPUs under default Balanced power mode, reduced priority + windowless child processes trigger EcoQoS efficiency-core pinning, causing 2x to 3x slowdowns (verified in `microsoft/aspire#21889`, `HandBrake#4173`, `HandBrake#7337`, Blender `winstuff.cc`, Chromium `win_util.cc`).
- **Alternatives considered**:
  - Using `ProcessPriorityClass.High` (rejected: can starve desktop UI/audio/mouse responsiveness).
  - Running `powercfg /powerthrottling` globally (rejected: requires elevation and mutates machine-wide power policy).

## 2. Per-Worker Thread & Filter Budgeting (Phase 1 / US2)

- **Decision**: Pass explicit `workerBudget` (active concurrent file or chunk workers, default `1`) into `CommandBuilder.BuildArguments` / `BuildChunkEncodeArguments`:
  - When `workerCount > 1` and user `ExtraArgs` does not override thread/pool params:
    - `libsvtav1`: inject `lp=1` (when `workerCount >= 4` or `cores <= 8`) or `lp=2` (otherwise) into merged `-svtav1-params` (because `libavcodec/libsvtav1.c` ignores `-threads`, and SVT-AV1 2.3+/4.x uses `lp` 0..6 as Level of Parallelism; verified live on SVT-AV1 v4.2.0 `exit=0`).
    - `libx265`: merge `pools=<max(2, cores/workerCount)>:frame-threads=<workerCount >= 4 ? 1 : 2>` into `-x265-params` (never `-threads`, which `libavcodec/libx265.c:308` maps to `frameNumThreads`, hurting BD-rate and RAM; verified live `exit=0`).
    - `libx264` / `libvpx-vp9` / `libaom-av1` / `libvvenc`: pass `-threads <Math.Clamp(cores / workerCount, 2, 16)>`.
  - Cap `-filter_threads` to `Math.Clamp(cores / Math.Max(1, workerCount), 2, 4)` whenever `workerCount > 1` or GPU zero-copy pipeline is active (and not overridden in `ExtraArgs`).
- **Rationale**: Prevents `W x logical_cores` thread explosion, L2/L3 cache thrashing, RAM bloat, and x265 reference-window shrinkage.
- **Alternatives considered**: Setting CPU affinity masks (`Process.ProcessorAffinity`) (rejected: fights Windows scheduler and hybrid P/E-core topologies).

## 3. GPU Surface Buffers, Muxer Queues & Modern NVENC Flags (Phase 1 / US3)

- **Decision**:
  - Emit `-extra_hw_frames 24` (when user has not set `-extra_hw_frames`) on active zero-copy GPU pipelines (CUDA/QSV/D3D11VA/Vulkan/D3D12VA) and `-thread_queue_size 256` on output muxers during GPU pipelines when safe, avoiding silent NVENC `lookaheadDepth` clipping (`libavcodec/nvenc.c:1108`) and muxer disk stalls.
  - Expose selectable GPU tuning options in `ConversionSettings`:
    - `GpuQualityMode`: `Standard` (default), `UltraHighQuality` (`-tune uhq` + `-b_ref_mode middle` + `-lookahead_level 2` on `hevc_nvenc`/`av1_nvenc`), `UltraHighQualityTemporal` (adds `-tf_level 4 -bf 4`).
    - `GpuSplitEncode`: opt-in bool emitting `-split_encode_mode forced` on `hevc_nvenc`/`av1_nvenc` (when `-weighted_pred` is not set).
    - Direct 10-bit NVENC: when encoding 8-bit source to `p010le`/`yuv420p10le` on `hevc_nvenc`/`av1_nvenc`, ensure zero-copy `scale_cuda=format=p010le` when CUDA pipeline is active, or `-highbitdepth 1` when no CUDA filter is active and source is 8-bit.
  - Detect unsupported newer NVENC option errors in stderr (`Unknown option`, `unsupported`, `not supported`, `tune`, `tf_level`, `split_encode_mode`, `lookahead_level`) and fall back once to conservative hardware flags automatically.
- **Rationale**: Verified directly in `FFmpeg/FFmpeg:libavcodec/nvenc.c` and local `ffmpeg -h encoder=hevc_nvenc` / `av1_nvenc`.
- **Alternatives considered**: Enabling `-tune uhq` + `-tf_level 4` unconditionally (rejected per Clarification Q3: older Pascal/Turing GPUs or older drivers reject them).

## 4. GPU Dynamic-Peak HDR Tone-Mapping, Vulkan/D3D12 Backends & Hybrid Decode (Phase 2 / US4, US5)

- **Decision**:
  - **HDR Tone-Mapping Priority**:
    1. If `libplacebo` is available: prefer `libplacebo=tonemapping=bt.2390:peak_detect=true:gamut_mode=perceptual:colorspace=bt709:color_primaries=bt709:color_trc=bt709:format=yuv420p` (or `format=nv12` in zero-copy Vulkan pipeline `-init_hw_device vulkan=vk:0 -filter_hw_device vk -hwaccel vulkan -hwaccel_output_format vulkan` when targeting `*_vulkan`). Verified live `exit=0` for both software-frame and Vulkan-frame `libplacebo` on this host!
    2. For Intel QSV (`*_qsv`) with `vpp_qsv` available AND verified static HDR mastering metadata (`HasMasteringMetadata == true` from `ffprobe` `side_data_list`): allow zero-copy `vpp_qsv=tonemap=1:format=nv12`. When static metadata is absent, bypass `vpp_qsv` so HDR is never silently skipped.
    3. Fallback to CPU `zscale+tonemap` if GPU `libplacebo` is unavailable or fails at runtime (automatic single retry with `ForceCpuToneMap`).
  - **Cross-Vendor GPU Backends**: Add `h264_vulkan`, `hevc_vulkan`, `av1_vulkan`, `h264_d3d12va`, `hevc_d3d12va`, `av1_d3d12va` to `EncoderCatalog` probing (with `async_depth=4` and proper `rc_mode`/`qp` quality mapping) and GPU deinterlace mapping (`bwdif_cuda`, `bwdif_vulkan`, `deinterlace_qsv`, `deinterlace_d3d12`) when deinterlace is requested on an active GPU pipeline.
  - **Hybrid HW Decode for Slow CPU Encodes**: When `HardwarePipeline == Auto`, source resolution `>= 1440` height (or width `>= 2560`), and video codec is a slow software codec (`libsvtav1`, `libx265`, `libvvenc`) with no user `-hwaccel`: emit `-hwaccel d3d11va` (or `cuda` / `qsv` based on `AvailableHwAccels`) WITHOUT `-hwaccel_output_format` so frames decode on fixed-function GPU ASIC and read back to RAM for CPU encoding. Skip for fast encoders (`libx264` etc.) and retry once without `-hwaccel` on decode failure.
- **Rationale**: `libplacebo` runs dynamic-peak perceptual tone-mapping on Vulkan GPU cleanly on this machine; `vpp_qsv` metadata guard prevents known upstream FFmpeg silent-skip defect; hybrid decode frees CPU cores on 4K slow encodes while avoiding readback overhead on fast 1080p encodes.
- **Alternatives considered**: `tonemap_cuda` (does not exist in upstream FFmpeg / BtbN builds), `tonemap_opencl` (slower and lacks dynamic peak detection vs `libplacebo`).

## 5. Zero-Disk Direct-Seek Chunking, LPT Scheduling & Packet Keyframe Scan (Phase 3 / US6)

- **Decision**:
  - **Keyframe Scan**: Change `MediaInfoReader.GetKeyframeTimestampsAsync` primary query to `-v error -select_streams v:0 -show_entries packet=pts_time,flags -of csv=p=0` and parse rows where flags starts with `K` (zero video frame decoding; measured `395ms` vs `808ms` on 2-min 1080p H.264 locally, orders of magnitude faster on 2h 4K HEVC/AV1). Fall back to `-skip_frame nokey -show_entries frame=pts_time` only if packet scan returns empty.
  - **Direct-Seek Chunking**: For seekable containers (`.mp4`, `.mkv`, `.mov`, `.webm`, `.m4v`, `.avi`), compute exact keyframe spans `(StartSeconds, EndSeconds)` and encode each chunk directly via `-ss <start> -i <input> -t <end - start>` (with `-ss` on exact keyframe boundary, `-an -sn -dn`) into `enc_XXXX.mkv` inside temp `aliha_chunks_<guid>`, writing ZERO `src_*.mkv` source copies to disk! Keep `-f segment -c:v copy` as automatic fallback for transport streams (`.ts`, `.m2ts`, `.mpg`, `.vob`, `.flv`) or if direct-seek fails.
  - **LPT Scheduling**: Sort pending chunk indices by descending span duration (`End - Start`) before dispatching to the worker semaphore so longest chunks run first, while writing `concat.txt` strictly in ascending temporal index order `0..N-1`.
  - **Recovery Manifest**: Extend `ChunkCheckpointState` additively with `DirectSeekSpans` (`List<ChunkTimeSpan>`) while keeping legacy `SegmentFiles` intact so old checkpoints still load cleanly.
- **Rationale**: Cuts temporary disk writes by >=95% on large seekable files, eliminates pre-encode copy stall, and removes trailing worker idle time.
- **Alternatives considered**: Piping Y4M via VapourSynth/BestSource (violates Constitution III zero-dependency rule for default engine).

## 6. Fast Perceptual Probing (`XPSNR`), Odd VMAF Subsampling, 4K VMAF, Loudnorm `-ar`, 10-bit SDR & MP4 Layout (Phase 4 / US7, US8)

- **Decision**:
  - **Metric & Subsampling**:
    - Detect `xpsnr` in `EncoderCatalog.AvailableFilters`. Parse `XPSNR y:... u:... v:... (minimum: <val>)` (treating `inf` as `100.0`). Calibrated thresholds aligned with `ab-av1` / Fraunhofer HHI: `Compact = 38.0 dB`, `Balanced = 42.0 dB`, `High = 46.0 dB`.
    - Add `PerceptualMetricMode` (`Auto`, `Xpsnr`, `Vmaf`, `Ssim`): under `Auto`, `Quick` Smart Analysis uses `XPSNR` (if available) while `Balanced`, `Thorough`, and `Auto Optimal` default to `VMAF` (if available), falling back to `XPSNR` -> `SSIM`.
    - Fix VMAF subsampling to strictly **odd** values: `Quick = 5`, `Balanced = 3`, `Thorough = 1` (eliminates `Netflix/vmaf#1214` even-parity bias).
    - Auto-select `model=version=vmaf_4k_v0.6.1` when source height `> 1440` (with fallback retry without explicit model if build omits 4K model).
    - Replace deprecated `scale2ref` with `[0:v][1:v]scale=rw:rh:flags=bicubic[d];...` and add `-an -sn -dn` on all metric comparison commands.
    - For GPU candidates in Smart Analysis, extract reference slices compatible with GPU or allow `HardwarePipelineMode.Auto` with single CPU fallback on probe error so GPU speed ratios match real encodes.
  - **2-Pass Loudnorm**: Add `-dn` to Pass 1, capture source `AudioSampleRate` in `MediaInfoReader.GetMediaInfoAsync` (`stream=sample_rate`), and append `-ar <sourceRate clamped to 44100/48000 or 48000>` on Pass 2 whenever `-ar` is not already in `ExtraArgs`.
  - **Perceptual Software Defaults (Clarification Q1)**:
    - `libsvtav1`: when `PixFormat` is null/Auto, default to `yuv420p10le`, and automatically merge `tune=0:enable-variance-boost=1` into `-svtav1-params` unless overridden in `ExtraArgs`. Keep `fast-decode=2` and `film-grain` opt-in (since SVT-AV1 v4.2.0 warns `--fast-decode` is optimized for `tune=1`).
    - `libx265`: add opt-in `PerceptualHevc` (or updated built-in `HEVC 10-bit High Efficiency` preset + opt-in toggle) applying `yuv420p10le` + `-x265-params aq-mode=3:no-sao=1` (when CRF <= 22) or `aq-mode=3:limit-sao=1` (when CRF > 22), leaving default 8-bit `libx265` manual encodes backward-compatible for legacy TVs.
  - **MP4/MOV Container Finalization**: Add `Mp4FastStartMode` (`WebFastStart` default `+faststart`, `PreReservedFastStart` emitting `-moov_size <budgetBytes>` scaled by duration/streams, `Fragmented` emitting `-movflags +frag_keyframe+empty_moov+default_base_moof`, `LocalStandard` omitting `+faststart`).
- **Rationale**: Every flag verified live on local `ffmpeg N-126636` with exit code `0`.

## 7. Scene-Cut Chunking, Per-Scene Target Quality & Worker Benchmark (Phase 5 / US9)

- **Decision**:
  - Replace/upgrade boolean `ChunkedParallel` UI control with unified `ChunkingMode` enum (`Off`, `FastKeyframe`, `SceneCut`, `SceneCutTargetQuality`) while keeping `ConversionSettings.ChunkedParallel` and `UiSettings.ChunkedParallel` synchronized for 100% JSON/preset backward compatibility (`ChunkedParallel = true` <-> `FastKeyframe` when `ChunkingMode` is absent).
  - **Scene Detection**: Run `scdet=threshold=12` (or `scdet_vulkan` when Vulkan hwaccel is available) on downscaled/fast video stream (`-an -sn -dn -f null NUL`), parse `lavfi.scd.time: <sec>` from stderr (verified live on `N-126636`!), snap scene timestamps to nearest container keyframe within tolerance (or enforce `minDuration = 8s`, `maxDuration = 60s`), and fall back to keyframe-interval splits if fewer than 2 scenes detected.
  - **Per-Scene Target Quality**: Before encoding each scene chunk in `SceneCutTargetQuality` mode, run a bounded binary search (`max 4` probes on the chunk span itself or a 3-second mid-chunk sample) using fast `XPSNR` (falling back to `VMAF`/`SSIM`) against the user's `TargetQuality` (`Compact`/`Balanced`/`High`) to pick the optimal per-scene CRF, then encode the scene at that CRF.
  - **Worker Benchmark**: On-demand modal/action taking a short 5-second sample slice of the selected file (or synthetic test input) and timing `1`, `2`, `3`, `4` concurrent encodes of the active codec until aggregate throughput plateaus (`< 5%` gain), displaying measured FPS/speedup per worker count with a one-click "Apply" button to update `cmbWorkerConcurrency`.
- **Rationale**: Brings Av1an's core compression and auto-calibration gains natively into zero-dependency FFmpeg.

## 8. Optional Rigaya Turbo GPU Backends & Hardware-Gated Downloader (Phase 6 / US10)

- **Decision**:
  - Create cohesive Core owner `AliHaFFMPEG.Core/NativeGpuBackend.cs` (zero UI deps, reusing `Downloader`, `FfmpegLocator`, `UpdateChecker`, `ProcessRunner`):
    - **Vendors**: `RigayaVendor` (`NvEncC` -> `rigaya/NVEnc` / `NVEncC64.exe`, `QsvEncC` -> `rigaya/QSVEnc` / `QSVEncC64.exe`, `VCEEncC` -> `rigaya/VCEEnc` / `VCEEncC64.exe`).
    - **Hardware Gating**: A vendor's download/enable UI is active ONLY when `EncoderCapabilities.WorkingHardwareEncoders` confirms matching GPU hardware (`*_nvenc` -> `NvEncC`, `*_qsv` -> `QsvEncC`, `*_amf` -> `VCEEncC`).
    - **Safe Discovery**: Check (1) persisted user-browsed absolute path (`Path.IsPathFullyQualified`), (2) managed install folder `<PresetsDir>\tools\<Vendor>\<Exe>`, (3) `FfmpegLocator.FindTool(<Exe>)` (rooted `PATH` entries only; never CWD or input media folder).
    - **Verified Downloader**: Fetch GitHub `releases/latest` JSON over HTTPS (`Downloader.GetHttpsStringAsync`), select `*_x64.7z` (or `.zip` if present), require SHA256 digest from GitHub release asset `digest` field (`sha256:<hex>`), download via `Downloader.DownloadFileAsync` (HTTPS-only, manual redirects, 1 GB cap, 60s idle timeout), verify SHA256 fail-closed, validate archive entries before extraction (no `..`, no rooted paths, <= 2000 entries, <= 1 GB total), extract `.7z` via anchored `%SystemRoot%\System32\tar.exe` (`ArgumentList`, `UseShellExecute = false`) or `.zip` via `ZipFile`, stage into temp folder, and atomically swap into `<PresetsDir>\tools\<Vendor>\` with rollback on failure.
    - **Compatibility Router & CLI Builder**: Route single-pass compatible hardware jobs (`h264`/`hevc`/`av1` matching vendor, supported containers `mp4`/`mkv`/`mov`, no unsupported FFmpeg `-vf` filters or 2-pass loudnorm) to Rigaya CLI (`--avhw`, `-c h264|hevc|av1`, `--vbr`/`--qvbr`/`--cqp`, `--output-depth 10`, `--vpp-resize`, `--vpp-libplacebo-tonemapping` for GPU HDR-to-SDR, `--parallel` / `--hyper-mode` / `--smart-access-video` when enabled, `--audio-copy` / `--audio-codec`, `--sub-copy`, `-o <output>`). Parse Rigaya stderr progress (`[XX.X%] N frames: F fps, ...`) into existing `ProgressInfo`. Any incompatible option or non-zero init exit falls back automatically to FFmpeg with a clear `[Turbo GPU] ... falling back to FFmpeg` log line.
- **Rationale**: Verified live that all three Rigaya repos publish official `*_x64.7z` releases with `sha256:` digests in GitHub API and Windows `System32\tar.exe` (`libarchive 3.8.9`) extracts `.7z` natively with zero third-party NuGet dependencies.
