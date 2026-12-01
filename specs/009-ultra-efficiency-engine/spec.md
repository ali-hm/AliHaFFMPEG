# Feature Specification: Ultra-Efficiency Encoding Engine and Throughput Optimization

**Feature Branch**: `master` (spec directory `specs/009-ultra-efficiency-engine`)

**Created**: 2026-12-01

**Status**: Draft

**Input**: User request: "Do we have the most high performance media converter out there? do a deep deep deep research about that and if there is still improvements that we can use tell me. I need efficiency and high performance" followed by "add them all as phases using speckit skills" and "add this to the phases too: Keep FFmpeg as the zero-dependency default engine (tuned via 009 Phases 1-4 to hit ~85-90% of hardware ceiling), and add optional Rigaya NVEncC/QSVEncC/VCEEncC (009 Phase 5/6) as drop-in turbo GPU backends with automatic fallback to FFmpeg."

## Architecture Strategy & Phased Delivery Roadmap

**Hybrid Engine Strategy**: Keep **FFmpeg** as the zero-dependency universal default engine across all formats, audio, subtitles, and CPU/GPU pipelines (tuned across Phases 1 through 4 to reach approximately 85% to 90% of the hardware performance ceiling out of the box), extend it in Phase 5 with scene-aware per-scene quality optimization and empirical worker calibration, and provide optional **Rigaya `NVEncC` / `QSVEncC` / `VCEEncC`** executables in Phase 6 as drop-in turbo GPU backends with automatic transparent fallback to FFmpeg whenever absent, disabled, unsupported by the active job, or failing initialization.

This specification organizes fourteen post-Phase-4 throughput, hardware pipeline, chunked scheduling, perceptual probing, compression efficiency, and drop-in native GPU backend enhancements into six incremental delivery phases:

1. **Phase 1 - OS Scheduler, Thread Budgeting & GPU Surface Throughput (Highest ROI)**: Eliminate Windows hybrid-core background throttling during active conversions, prevent multi-worker thread oversubscription across concurrent file and chunk workers, size GPU surface and muxer buffers for deep lookahead, and expose modern GPU quality and multi-engine split controls.
2. **Phase 2 - GPU HDR Tone-Mapping, Modern GPU Backends & Hybrid Decode**: Prioritize GPU-accelerated dynamic-peak HDR-to-SDR tone-mapping over CPU tone-mapping, expose cross-vendor Vulkan and Direct3D 12 hardware encoders plus GPU deinterlacing, and offload high-resolution decoding to hardware when feeding slow software encoders.
3. **Phase 3 - Zero-Disk Chunking, Longest-First Scheduling & Instant Keyframe Scan**: Scan keyframes from container packet headers without decoding video frames, eliminate multi-gigabyte temporary source copies via direct-seek chunk encoding on seekable files, and schedule chunks longest-first to remove tail-latency stalls.
4. **Phase 4 - High-Speed Perceptual Probing, Codec Efficiency & I/O Hygiene**: Fix perceptual scoring subsampling bias and 4K model selection, add fast perceptual scoring (`XPSNR`), fix two-pass loudness sample-rate inflation, offer perceptual software defaults (10-bit SDR, variance boosting, fast-decode, dark-scene AQ, smart smoothing), and provide container finalization controls that avoid unnecessary full-file rewrites on large local MP4/MOV outputs.
5. **Phase 5 - Scene-Cut Per-Scene Quality Optimization & Empirical Worker Calibration**: Split chunks at true visual scene transitions with per-scene target quality search and an on-demand empirical worker benchmark pass.
6. **Phase 6 - Optional Rigaya Turbo GPU Backends (`NVEncC` / `QSVEncC` / `VCEEncC`) with Automatic FFmpeg Fallback**: Support optional user-installed Rigaya vendor-native GPU encoders as drop-in turbo backends for compatible hardware jobs (deep GPU surface ring buffers, GPU-resident HDR tone-mapping interop, in-process multi-engine parallel encoding, Intel Hyper Encode, AMD Smart Access Video), preserving FFmpeg as the zero-dependency default engine with automatic seamless fallback.

## Clarifications

### Session 2026-12-01

- Q: Should 10-bit SDR encoding and perceptual codec tuning apply automatically by default for AV1 and HEVC software encodes, or stay opt-in? -> A: Option B - Auto-enable 10-bit SDR (`yuv420p10le`) and perceptual variance boosting for `libsvtav1` whenever Pixel Format is Auto, while keeping 10-bit SDR and perceptual tuning opt-in (or preset-driven) for `libx265` to preserve legacy HEVC playback compatibility.
- Q: When fast SIMD perceptual scoring (`XPSNR`) is available alongside `VMAF`, where should `XPSNR` be used by default? -> A: Option A - Use `XPSNR` by default in `Quick` Smart Analysis, keep odd-subsampled `VMAF` (plus 4K model above 1440p) as the default in `Balanced`, `Thorough`, and `Auto Optimal`, and expose a metric selector (`Auto`, `XPSNR`, `VMAF`).
- Q: How aggressively should modern GPU tuning flags (NVENC UHQ, temporal filtering, split-encode) and hardware decode for slow 4K software encodes activate by default? -> A: Option A - Auto-enable safe universal gains (expanded hardware frame buffers, output packet queue, zero-copy 10-bit surface format, and hardware decode for >=1440p slow CPU encodes with single CPU fallback), while making NVENC UHQ, temporal filtering, and multi-engine split-encode selectable controls with safe automatic retry fallback if unsupported.
- Q: How should keyframe chunking (Phase 3), scene-cut chunking, and per-scene target quality (Phase 5) be exposed in the UI? -> A: Option A - Unify chunking under a single mode selector (`Off`, `Fast Keyframe`, `Scene-Cut`, `Scene-Cut + Target Quality`) using `XPSNR` (falling back to `VMAF`/`SSIM`) for fast per-scene search plus an on-demand Worker Benchmark action, mapping legacy `ChunkedParallel = true` presets/settings cleanly to `Fast Keyframe`.
- Q: How should Phase 6 discover and manage optional Rigaya GPU encoder binaries (`NVEncC64.exe`, `QSVEncC64.exe`, `VCEEncC64.exe`)? -> A: Option A plus a hardware-gated built-in downloader (matching the FFmpeg downloader's HTTPS, redirect, archive-safety, and integrity checks): detect locally from rooted `PATH` entries or user-browsed explicit paths (never CWD/input folder), offer an opt-in Turbo GPU toggle (`Off` / `Auto when installed`) with automatic FFmpeg fallback, and enable on-demand download only for the Rigaya backend matching detected local GPU hardware (NVENC -> `NVEncC`, QSV -> `QSVEncC`, AMF -> `VCEEncC`).

## User Scenarios & Testing *(mandatory)*

### Phase 1: OS Scheduler, Thread Budgeting & GPU Surface Throughput

#### User Story 1 - Full-Speed Hybrid CPU Scheduling and Opt-In Background Mode (Priority: P1)

Users encoding videos on modern hybrid-core Windows desktops and laptops get full performance-core CPU speed automatically even when the converter runs hidden worker processes or is minimized, while users who prefer quieter, low-heat background encoding can explicitly opt into reduced-priority background mode.

**Why this priority**: Running hidden encoding workers at reduced process priority triggers Windows efficiency-core throttling on hybrid CPUs, cutting encoding throughput by 2x to 3x during normal unattended batch jobs.

**Independent Test**: Run a multi-minute software encode on a Windows hybrid-core machine with the converter active and minimized; verify full performance-core utilization by default, then enable Background Mode and verify reduced priority scheduling takes effect cleanly and persists across restarts.

**Acceptance Scenarios**:

1. **Given** default performance settings on Windows, **When** a user starts a conversion, analysis probe, or chunked job, **Then** encoding workers run at normal execution priority with efficiency-core power throttling disabled so performance cores stay saturated even if the main window loses focus or is minimized.
2. **Given** the user enables the explicit Background / Low Heat toggle, **When** a conversion starts, **Then** encoding workers run at reduced priority and allow OS background power management, and the toggle state persists across restarts.
3. **Given** the user toggles Background Mode between jobs, **When** the next job starts, **Then** the new scheduling policy applies immediately without restarting the application.

---

#### User Story 2 - Automatic Per-Worker Thread and Filter Budgeting (Priority: P1)

Users running multiple parallel file workers or parallel chunk workers saturate their processor cleanly without excessive thread contention, memory spikes, or degraded compression quality caused by every worker spawning a full-CPU thread pool.

**Why this priority**: Launching 2 to 4 concurrent software encoders with unconstrained default threading spawns dozens or hundreds of competing threads, causing cache thrashing, higher RAM usage, and worse bitrate efficiency on HEVC and AV1 encodes.

**Independent Test**: Run a 2-worker or 4-worker parallel batch and a 4-worker chunked encode using AV1, HEVC, and H.264 encoders; verify per-worker thread/pool limits and filter thread caps are generated automatically, respect user overrides in custom extra arguments, and finish faster with lower peak memory than unconstrained runs.

**Acceptance Scenarios**:

1. **Given** a multi-worker batch (`workers > 1`) or parallel chunked encode using a software video encoder, **When** the converter builds per-worker instructions, **Then** each worker receives a bounded encoder parallelism budget appropriate to its codec and the machine's logical core count divided by active workers.
2. **Given** a multi-worker batch, chunked encode, or GPU pipeline run, **When** video filters run, **Then** filter graph threading is capped per worker so concurrent workers do not each spawn full-CPU filter pools.
3. **Given** the user manually specifies explicit thread or pool controls in custom extra arguments, **When** building conversion instructions, **Then** the user's explicit values are preserved untouched without duplicate conflicting options.

---

#### User Story 3 - GPU Buffer Sizing, Next-Gen Hardware Tuning & Zero-Copy 10-Bit Pipeline (Priority: P1)

Users encoding on modern NVIDIA, Intel, or AMD GPUs achieve full hardware speed and maximum hardware compression quality without silent lookahead truncation, surface stalls, or hidden 10-bit CPU round-trips.

**Why this priority**: Insufficient hardware frame buffers silently clip encoder lookahead depth or stall GPU pipelines; meanwhile, modern GPUs support ultra-high-quality tuning, temporal filtering, native 10-bit zero-copy encoding, and multi-engine frame splitting that remain unused today.

**Independent Test**: Configure a hardware encode with lookahead and 10-bit output (and optional advanced hardware quality or split-frame mode on supported hardware); verify extra hardware frame buffers, expanded output packet queues, zero-copy 10-bit surface conversion, and valid hardware quality flags are emitted, and confirm safe fallback when an older GPU driver rejects a newer option.

**Acceptance Scenarios**:

1. **Given** an active zero-copy hardware encode pipeline with lookahead or B-frames enabled, **When** constructing the pipeline, **Then** sufficient hardware frame buffers and output muxer packet queues are provisioned so lookahead depth is not clipped and the encoder never stalls waiting on disk writes.
2. **Given** a supported modern GPU encoder (such as NVIDIA Ada/Blackwell), **When** the user selects advanced GPU quality or multi-engine split controls (or converts 8-bit video to 10-bit output), **Then** supported features (such as Ultra High Quality tuning, temporal filtering with required B-frame depth, lookahead level, B-frame references, direct 10-bit hardware output, and opt-in multi-engine split encoding) are applied cleanly and retried once with conservative flags if rejected by an older GPU generation or driver.
3. **Given** a 10-bit hardware encode using a zero-copy GPU pipeline, **When** scaling or converting pixel formats, **Then** conversion stays in GPU-native 10-bit surface format end to end without silently downloading frames to system RAM.

---

### Phase 2: GPU HDR Tone-Mapping, Modern GPU Backends & Hybrid Decode

#### User Story 4 - GPU-Accelerated Dynamic-Peak HDR-to-SDR Tone-Mapping (Priority: P1)

Users converting 4K HDR10 or HLG videos to 8-bit SDR complete tone-mapping at GPU speed with accurate dynamic scene-by-scene brightness mapping instead of waiting on slow CPU software tone-mapping.

**Why this priority**: CPU HDR-to-SDR tone-mapping on 4K60 footage bottlenecks conversions to a fraction of hardware capability and produces inferior static highlights compared to modern perceptual GPU tone-mappers.

**Independent Test**: Convert a synthetic 10-bit HDR10 clip to 8-bit SDR on a system with GPU tone-mapping support; verify the GPU dynamic-peak tone-mapper is selected ahead of CPU tone-mapping, output colors match standard SDR (BT.709), and disabling or simulating GPU tone-mapper failure cleanly falls back to CPU tone-mapping.

**Acceptance Scenarios**:

1. **Given** an HDR source converted to an 8-bit SDR output on a system with GPU tone-mapping support, **When** tone-mapping is enabled, **Then** the converter selects GPU dynamic-peak perceptual tone-mapping ahead of CPU tone-mapping, keeping frames on the GPU end to end when targeting a compatible GPU pipeline or performing at most a single GPU-to-CPU transfer when targeting a software encoder.
2. **Given** an Intel Quick Sync HDR source with static HDR mastering metadata targeting an 8-bit Quick Sync output, **When** GPU tone-mapping runs, **Then** native zero-copy GPU video-processor tone-mapping may be used; if static HDR metadata is absent, the converter avoids broken silent pass-through and falls back to a tone-mapper that handles metadata-less HDR.
3. **Given** GPU tone-mapping is unavailable in the local media engine or fails at runtime, **When** converting an HDR source to SDR, **Then** the converter automatically falls back once to CPU tone-mapping, logs the fallback clearly, and completes with valid BT.709 SDR output.

---

#### User Story 5 - Cross-Vendor GPU Backends, GPU Deinterlacing & Hardware Decode for Slow CPU Encodes (Priority: P2)

Users on diverse Windows GPUs (including systems without vendor-specific SDKs or needing Vulkan zero-copy HDR pipelines) can select Vulkan or Direct3D 12 hardware encoders and GPU deinterlacing, while users running slow 4K software encodes automatically offload video decoding to hardware decoders.

**Why this priority**: Exposing Vulkan and Direct3D 12 encoders unlocks zero-copy GPU HDR tone-mapping pipelines and broad GPU compatibility, while hardware decoding during slow 4K AV1/HEVC/VVC CPU encodes frees CPU cores exclusively for encoding.

**Independent Test**: Verify detected Vulkan and Direct3D 12 encoders appear in the hardware encoder catalog when supported by the installed media engine and driver, verify a 4K slow software encode uses hardware decode without forcing GPU-only pixel formats (and skips hardware decode for fast low-resolution H.264 presets), and verify runtime decode errors fall back to CPU decoding cleanly.

**Acceptance Scenarios**:

1. **Given** a local media engine and GPU driver supporting Vulkan Video or Direct3D 12 Video encoding, **When** hardware capability detection completes, **Then** verified working Vulkan and Direct3D 12 encoders are offered alongside existing hardware encoders with appropriate asynchronous pipeline depth and rate-control settings.
2. **Given** a high-resolution video (such as 1440p or 4K) encoded with a slow software codec (AV1, HEVC, or VVC) and hardware acceleration enabled, **When** starting the encode, **Then** hardware decoding offloads input decoding from the CPU while still delivering system-memory frames to the software encoder; fast lightweight encodes (such as fast-preset 1080p H.264) retain CPU decoding to avoid readback overhead.
3. **Given** interlaced video conversion on an active GPU pipeline where GPU deinterlacing is available, **When** the user selects deinterlacing, **Then** GPU-resident deinterlacing runs in video memory without breaking zero-copy acceleration, falling back to CPU deinterlacing when unavailable.

---

### Phase 3: Zero-Disk Chunking, Longest-First Scheduling & Instant Keyframe Scan

#### User Story 6 - Zero-Disk Direct-Seek Chunking, LPT Scheduling & Instant Keyframe Discovery (Priority: P1)

Users enabling chunked parallel encoding on large single video files start encoding almost immediately without copying tens of gigabytes of temporary video to disk, discover keyframe split points in a fraction of a second without decoding frames, and finish faster because the longest chunks are scheduled first.

**Why this priority**: Copying a 50 GB source file into temporary segments before encoding begins wastes time and SSD endurance; decoding keyframes with a full video decoder risks timeouts on long 4K movies; and running chunks in sequential order leaves most workers idle waiting on a single slow trailing chunk.

**Independent Test**: Run chunked parallel encoding on a seekable multi-minute video clip; verify keyframe discovery reads packet headers without video decoding, verify zero full-source temporary segment copies are written to disk on seekable inputs, verify chunks dispatch longest-first across workers, verify crash recovery resumes incomplete direct-seek chunks accurately, and confirm frame-accurate seamless concatenation with audio sync under 50 ms.

**Acceptance Scenarios**:

1. **Given** a video queued for chunked parallel encoding, **When** scanning keyframe timestamps, **Then** the converter reads container packet headers directly without decoding video frames, completing significantly faster and avoiding timeouts on multi-hour 4K sources.
2. **Given** a seekable source container eligible for chunked encoding, **When** chunked encoding starts, **Then** each worker seeks directly to its assigned keyframe timestamp range in the original input without creating full-file duplicate source segments on disk; non-seekable or timestamp-broken containers automatically fall back to lossless temporary segment splitting.
3. **Given** a video split into chunks of uneven duration or complexity, **When** dispatching chunks to parallel workers, **Then** chunks are queued Longest-First (LPT order) so the largest chunks start immediately and worker idle tail time at the end of the job is minimized.
4. **Given** a direct-seek chunked encode is interrupted or crashed mid-run, **When** the user chooses Restore on restart, **Then** previously completed encoded chunks (matching the same settings fingerprint) are reused and only remaining chunk spans are encoded before final concatenation.

---

### Phase 4: High-Speed Perceptual Probing, Codec Efficiency & I/O Hygiene

#### User Story 7 - Fast Accurate Perceptual Analysis, Odd Subsampling & 4K Modeling (Priority: P1)

Users running Smart Batch Analysis or Auto Optimal quality search get unbiased perceptual scores, accurate 4K scoring, realistic GPU speed estimates, and an optional ultra-fast SIMD perceptual metric (`XPSNR`) that completes analysis dramatically faster than full CPU VMAF.

**Why this priority**: Even-numbered frame subsampling systematically biases VMAF scores on modern B-frame hierarchies; default 1080p VMAF under-penalizes 4K artifacts; CPU-forced GPU probes misreport GPU encode speed; and built-in SIMD `XPSNR` delivers near-VMAF perceptual accuracy at a fraction of the compute cost.

**Independent Test**: Run Smart Analysis in Quick, Balanced, and Thorough depths on 1080p and 4K inputs; verify odd subsampling intervals (never even), verify 4K quality modeling activates above 1440p, verify fast perceptual scoring (`XPSNR`) runs cleanly when selected or in Quick mode, verify non-video streams are excluded during scoring, and verify GPU candidates probe with hardware acceleration enabled so predicted encode times reflect real GPU runs.

**Acceptance Scenarios**:

1. **Given** Smart Analysis or Auto Optimal uses perceptual frame subsampling, **When** building metric comparison commands, **Then** only odd subsampling intervals (such as `1`, `3`, or `5`) are used so hierarchical reference frames are sampled without parity skew.
2. **Given** a source video exceeding 1440p (such as 4K UHD), **When** perceptual VMAF scoring runs, **Then** the 4K perceptual scoring model is selected automatically if available, unused audio/subtitle/data streams are dropped during comparison, and non-deprecated scaling syntax is used.
3. **Given** the user runs `Quick` Smart Analysis under the default `Auto` metric setting (or explicitly selects `XPSNR` in the metric selector for any analysis depth or `Auto Optimal`), **When** the local media engine supports `XPSNR`, **Then** candidate quality scoring uses SIMD `XPSNR` with calibrated perceptual thresholds for dramatically faster probing while preserving accurate ranking; under `Auto`, `Balanced`, `Thorough`, and `Auto Optimal` default to odd-subsampled `VMAF` (with the 4K model above 1440p) whenever `VMAF` is available.
4. **Given** Smart Analysis evaluates a GPU hardware encoder candidate on a compatible source, **When** probing sample slices, **Then** the probe uses the same hardware acceleration pipeline as full conversion (falling back to CPU probe on error) so predicted encode time and speed ratios accurately reflect real GPU throughput.

---

#### User Story 8 - Perceptual Software Codec Defaults, Loudnorm Sample-Rate Fidelity & Container I/O Optimization (Priority: P2)

Users get smaller, cleaner software encodes by default (10-bit SDR encoding, perceptual variance boosting, dark-scene protection, optional fast-decode and film-grain controls), preserve proper audio sample rates during two-pass loudness normalization, and can avoid slow end-of-job MP4 full-file rewrites when exporting large local files.

**Why this priority**: Uncorrected two-pass loudness normalization inflates output audio to 192 kHz (wasting CPU and risking encoder errors); 10-bit SDR encoding cuts AV1/HEVC file size by 5% to 15% with zero banding; and forcing MP4 fast-start rewrites 100% of multi-gigabyte files at job completion, doubling disk writes.

**Independent Test**: Run a two-pass loudnorm conversion and verify output audio preserves standard sample rate (48 kHz or source rate, never inflated to 192 kHz); run software AV1/HEVC conversions with perceptual defaults enabled and verify 10-bit pixel format and codec tuning flags; export a large MP4 with container finalization set to pre-reserved header or streaming/no-rewrite mode and confirm valid playback without full-file rewrite delay.

**Acceptance Scenarios**:

1. **Given** two-pass loudness normalization is enabled on a file, **When** pass 1 and pass 2 run, **Then** pass 1 ignores video, subtitle, and data streams (and may overlap with pre-encode probing where safe), and pass 2 explicitly sets the output audio sample rate to preserve the source rate (or standard 48 kHz) rather than leaving audio at the filter's internal 192 kHz rate.
2. **Given** a user encodes 8-bit SDR video with `libsvtav1` using Auto pixel format, **When** building conversion instructions, **Then** 10-bit encoding (`yuv420p10le`) and perceptual variance boosting apply automatically without overriding explicit user pixel format or codec-parameter overrides; for `libx265`, 10-bit SDR and perceptual tuning (`aq-mode=3` and smart smoothing) remain opt-in via a toggle or efficiency presets to preserve compatibility with legacy 8-bit HEVC players.
3. **Given** the user exports MP4 or MOV files, **When** configuring MP4 finalization behavior (`Fast-start (Web)`, `Pre-reserved fast-start (No rewrite)`, `Fragmented / Crash-safe`, or `Standard (Local, fastest)`), **Then** the converter applies the chosen container layout (preserving web fast-start as the backward-compatible default for standard exports while letting users eliminate 2x disk rewrites on large local videos).

---

### Phase 5: Scene-Cut Per-Scene Quality Optimization & Empirical Worker Calibration

#### User Story 9 - Scene-Cut Chunking, Per-Scene Target Quality & Empirical Worker Benchmarking (Priority: P2)

Power users seeking maximum compression efficiency on single files can split chunked encodes at true visual scene cuts rather than fixed time windows, run per-scene target quality search so easy scenes shrink dramatically while action scenes retain sharpness, and optionally run a short empirical worker benchmark to determine the fastest worker count for their machine.

**Why this priority**: Splitting mid-scene causes unnecessary keyframe spikes and suboptimal rate control; applying one fixed quality factor to an entire movie wastes bits on calm dialogue scenes or blurs complex motion scenes; and static core heuristics cannot account for memory bandwidth, thermal limits, or dual-GPU topologies.

**Independent Test**: Run scene-cut chunked encoding with per-scene target quality enabled on a multi-scene test video; verify split points align with detected scene transitions, verify distinct scenes receive adapted quality values based on measured perceptual scores, verify clean seamless output with A/V sync under 50 ms, and run the worker benchmark calibration to verify it recommends a bounded worker count without altering queued files.

**Acceptance Scenarios**:

1. **Given** a user selects `Scene-Cut` or `Scene-Cut + Target Quality` in the unified chunking mode selector (`Off`, `Fast Keyframe`, `Scene-Cut`, `Scene-Cut + Target Quality`) on an eligible video, **When** preparing chunks, **Then** visual scene transitions are detected (using GPU scene detection when available, otherwise fast CPU scene detection) and mapped to clean chunk boundaries while enforcing minimum and maximum scene duration bounds.
2. **Given** a user selects `Scene-Cut + Target Quality` mode, **When** encoding each scene chunk, **Then** a short bounded quality search using `XPSNR` (falling back to `VMAF` or `SSIM` if unavailable) selects the highest compression value meeting the user's target perceptual threshold independently per scene before encoding that scene.
3. **Given** a user triggers the Auto Worker Benchmark calibration on a sample or selected queue item, **When** benchmarking completes, **Then** the converter tests ascending worker counts until aggregate throughput plateaus and reports (with an option to apply) the optimal worker count for the active codec family.

---

### Phase 6: Optional Rigaya Turbo GPU Backends (`NVEncC` / `QSVEncC` / `VCEEncC`)

#### User Story 10 - Drop-In Optional Rigaya Turbo GPU Backends with Automatic FFmpeg Fallback (Priority: P3)

Power users with external vendor-native Rigaya GPU encoder tools (`NVEncC`, `QSVEncC`, or `VCEEncC`) installed locally can opt into drop-in turbo GPU execution for compatible hardware encodes to unlock deep GPU surface ring buffers, GPU-resident HDR tone-mapping interop, in-process multi-NVENC parallel splitting, or multi-GPU features (Intel Hyper Encode / AMD Smart Access Video), while FFmpeg remains the zero-dependency default engine and automatic transparent fallback whenever native tools are absent, disabled, or incompatible with a job.

**Why this priority**: Even maximally tuned FFmpeg CLI pipelines (Phases 1 through 4, ~85% to 90% of hardware ceiling) cannot match native vendor ring-buffered GPU pipelines, zero-copy CUDA/QSV/AMF-to-Vulkan `libplacebo` interop, or multi-GPU vendor features like Intel Hyper Encode and AMD Smart Access Video; making Rigaya backends strictly optional drop-in accelerators preserves zero-dependency simplicity for everyday users while unlocking the full hardware ceiling for enthusiasts.

**Independent Test**: Verify zero-dependency FFmpeg default behavior when no Rigaya binary is configured; configure an optional verified path to a Rigaya GPU encoder binary (`NVEncC64.exe`, `QSVEncC64.exe`, or `VCEEncC64.exe`) and verify strict path validation, drop-in routing for compatible hardware encodes, live progress/ETA reporting, and immediate cancellation; then test a job with unsupported filters, audio-only output, or a missing/failing Rigaya executable to confirm automatic transparent fallback to FFmpeg with a clear status note.

**Acceptance Scenarios**:

1. **Given** no Rigaya GPU executable is installed or Turbo GPU Backend mode is disabled (default), **When** converting any file, **Then** FFmpeg handles all jobs as the zero-dependency default engine with zero warnings, prompts, or extra overhead.
2. **Given** the application detects working local GPU hardware (NVIDIA NVENC, Intel QSV, or AMD AMF), **When** the user opens Turbo GPU Backend settings, **Then** the user can locate an existing binary (from rooted `PATH` entries or an explicit browsed path) or trigger the optional verified built-in downloader only for the Rigaya backend matching their detected GPU hardware (download actions for non-matching GPU vendors remain disabled/unavailable).
3. **Given** a trusted local or downloaded Rigaya executable (`NVEncC64.exe`, `QSVEncC64.exe`, or `VCEEncC64.exe`) is available and Turbo GPU Backend mode is enabled (`Auto when installed`), **When** running a compatible hardware video conversion (including GPU scaling, GPU-resident HDR tone-mapping, multi-engine parallel splitting, or multi-GPU vendor acceleration), **Then** the converter routes the job automatically to the matching Rigaya backend via structured arguments, streams live progress/ETA into the existing queue UI, and supports immediate `Stop` cancellation.
4. **Given** a queued job uses CPU codecs, GIF/audio-only formats, two-pass audio loudness normalization, custom filters unsupported by the Rigaya backend, or the Rigaya executable fails initialization at runtime, **When** starting the job, **Then** the converter logs why the turbo backend was bypassed and automatically runs the tuned FFmpeg engine seamlessly without failing the queue.

---

### Edge Cases

- **Non-hybrid CPUs and older Windows versions**: Disabling efficiency-core power throttling must silently no-op on Windows versions or CPUs that do not support the power-throttling control without logging errors or breaking startup.
- **User-supplied thread or codec parameter overrides**: When custom `Extra Args` already specify explicit thread counts, encoder parallelism/pool limits, filter threads, hardware frame buffer counts, audio sample rates, or MP4 container layout options, automatic defaults must never inject conflicting duplicates or override the user's explicit choice.
- **Older GPU drivers / older GPU generations**: Hardware features like NVENC Ultra High Quality tuning, hardware temporal filtering, multi-engine split encoding, Vulkan Video, or D3D12VA may be absent on Pascal/Turing GPUs or older drivers; capability probing or single automatic retry with conservative hardware flags must guarantee zero broken encodes.
- **HDR10 clips missing static mastering metadata on Intel QSV**: Native Intel GPU video-processor tone-mapping skips clips lacking static mastering metadata; the converter must detect missing metadata or prefer Vulkan GPU tone-mapping so HDR output is never left washed out.
- **Non-seekable or broken-timestamp containers in direct-seek chunking**: Transport streams (`.ts`, `.m2ts`), raw bitstreams, variable-framerate clips with malformed timestamps, or containers where direct-seek chunk output produces timestamp gaps must automatically fall back to lossless temporary segment splitting or single-process encoding.
- **Chunk duration mismatch / A/V drift on direct-seek chunking**: Seeking directly with keyframe spans must align precisely on source keyframe timestamps (`t_i` to `t_{i+1}`) without duplicating or dropping boundary frames, and final concatenation must verify segment presence and preserve audio/subtitle streams from the original source.
- **Pre-reserved MP4 header overflow**: If an unusually complex or long multi-track MP4 exceeds the pre-reserved header byte budget, the converter must either budget conservatively with stream/duration awareness or automatically fall back cleanly without corrupting the output file.
- **Scene-cut detection on static/single-scene clips**: If a video has zero or too few detected scene cuts, scene-cut chunking must gracefully fall back to keyframe-interval chunking or single-process encoding.
- **Untrusted external native GPU binaries and downloads (Phase 6)**: Rigaya GPU tool paths (`NVEncC`, `QSVEncC`, `VCEEncC`) must obey the same strict security boundary as the default FFmpeg engine (fully qualified paths only, never loaded implicitly from the current working directory or input media folder, executed via structured argument lists without shell interpretation). On-demand downloads must enforce HTTPS-only URLs, manual per-hop redirect validation, download size/idle caps, archive zip-slip/entry/decompressed-size limits, integrity verification, atomic install/rollback into the app data directory, and remain disabled when matching GPU hardware is not detected.
- **Corrupt or outdated configuration files**: All new settings, preset fields, and queue recovery checkpoint metadata must remain purely additive with safe defaults so existing presets, settings, and recovery files from earlier versions load seamlessly.

## Requirements *(mandatory)*

### Functional Requirements

#### Phase 1: OS Scheduler, Thread Budgeting & GPU Surface Throughput

- **FR-001**: System MUST run encoding, analysis, and chunk worker processes at normal OS priority by default and explicitly disable efficiency-core power throttling on supported Windows versions so performance cores remain utilized when the window is minimized or unfocused.
- **FR-002**: System MUST provide an opt-in, persisted "Background / Low Heat" scheduling option that switches worker processes to reduced priority and allows OS background power throttling.
- **FR-003**: System MUST automatically compute and apply per-worker thread/parallelism budgets for concurrent batch and chunked software encodes (codec-appropriate parallelism limits for AV1, thread-pool and frame-thread caps for HEVC, thread caps for H.264, and bounded filter graph threads) whenever the user has not explicitly supplied overriding thread flags.
- **FR-004**: System MUST provision expanded hardware frame pools and output muxer packet queues on active hardware pipelines so deep encoder lookahead and B-frame reordering are not silently truncated or stalled.
- **FR-005**: System MUST expose selectable advanced hardware encoder controls for modern GPUs (including NVENC Ultra High Quality tuning, temporal filtering paired with required B-frame count, lookahead level, B-frame references, direct 10-bit hardware output for 8-bit inputs, and opt-in multi-engine split encoding) with capability awareness and single automatic fallback to conservative hardware flags if rejected by the local driver/GPU.
- **FR-006**: System MUST keep 10-bit GPU pipelines in GPU-native 10-bit surface formats end to end without forcing silent GPU-to-CPU-to-GPU pixel format round-trips.

#### Phase 2: GPU HDR Tone-Mapping, Modern GPU Backends & Hybrid Decode

- **FR-007**: System MUST prefer GPU-accelerated dynamic-peak HDR-to-SDR tone-mapping over CPU software tone-mapping when supported by the local media engine, keeping frames GPU-resident on compatible GPU pipelines and falling back automatically to CPU tone-mapping if GPU tone-mapping is unavailable or fails at runtime.
- **FR-008**: System MUST avoid using GPU tone-mappers that silently skip tone-mapping when source HDR static mastering metadata is absent.
- **FR-009**: System MUST detect and expose working Vulkan Video and Direct3D 12 Video hardware encoders when supported by the installed media engine and GPU driver, configured with appropriate asynchronous pipeline depth and rate-control defaults.
- **FR-010**: System MUST support GPU-accelerated deinterlacing when an active GPU pipeline and compatible GPU deinterlace filter are available, falling back cleanly to CPU deinterlacing otherwise.
- **FR-011**: System MUST automatically enable hardware video decoding (delivering decoded frames to system memory) when feeding high-resolution (`>= 1440p`) sources into slow software video encoders (`libsvtav1`, `libx265`, `libvvenc`) whenever hardware acceleration is not disabled by the user and custom flags are compatible, while skipping hardware decode for lightweight fast software encodes where GPU readback adds net overhead, and automatically retrying once with CPU decode on runtime failure.

#### Phase 3: Zero-Disk Chunking, Longest-First Scheduling & Instant Keyframe Scan

- **FR-012**: System MUST scan keyframe timestamps from container packet metadata without decoding video frames, falling back to frame-level inspection only if packet-header scanning yields no usable timestamps.
- **FR-013**: System MUST execute parallel chunk encoding via direct keyframe-aligned input seeking on seekable containers without creating full-source duplicate segment files in temporary storage, falling back automatically to temporary lossless segment splitting for non-seekable or problematic containers.
- **FR-014**: System MUST dispatch parallel chunks in Longest-First (LPT) order across workers while preserving exact original temporal sequence during final lossless concatenation.
- **FR-015**: System MUST persist direct-seek chunk span definitions and completed chunk checkpoints in the atomic queue recovery manifest so interrupted jobs resume cleanly across restarts and validate compatibility via the settings fingerprint.

#### Phase 4: High-Speed Perceptual Probing, Codec Efficiency & I/O Hygiene

- **FR-016**: System MUST restrict perceptual quality subsampling in Smart Analysis and Auto Optimal strictly to odd intervals (`1`, `3`, `5`) to prevent B-frame hierarchy parity bias.
- **FR-017**: System MUST automatically select 4K perceptual quality models when scoring sources above 1440p, strip non-video streams during metric comparison, and use non-deprecated reference-scaling filter syntax.
- **FR-018**: System MUST detect and support built-in SIMD `XPSNR` perceptual scoring with calibrated thresholds mapped to `Compact`, `Balanced`, and `High` quality targets, using `XPSNR` by default for `Quick` Smart Analysis under an `Auto` metric mode (while defaulting `Balanced`, `Thorough`, and `Auto Optimal` to odd-subsampled `VMAF` when available) and providing an explicit metric selector (`Auto`, `XPSNR`, `VMAF`) with fallback to `SSIM` when neither is available.
- **FR-019**: System MUST benchmark hardware encoder candidates in Smart Analysis using the active hardware acceleration pipeline (with CPU fallback on probe error) so estimated encode duration and speed ratios reflect actual hardware performance.
- **FR-020**: System MUST fix two-pass loudness normalization to drop unused data streams on pass 1, explicitly preserve standard target audio sample rate on pass 2 (preventing 192 kHz inflation), and overlap pass 1 audio analysis with pre-encode probing when safe.
- **FR-021**: System MUST automatically apply 10-bit SDR encoding (`yuv420p10le`) and perceptual variance boosting for `libsvtav1` when Pixel Format is Auto (unless overridden by explicit user settings), while providing opt-in controls and updated efficiency presets for `libx265` 10-bit SDR, dark-scene adaptive quantization, smart smoothing control, AV1 fast-decode mode, and AV1 film-grain denoise control.
- **FR-022**: System MUST provide a persisted MP4/MOV container finalization preference supporting web fast-start (backward-compatible default), pre-reserved header fast-start (zero rewrite), crash-safe fragmented MP4, and standard non-rewritten local output.

#### Phase 5: Scene-Cut Per-Scene Quality Optimization & Empirical Worker Calibration

- **FR-023**: System MUST provide a unified chunking mode selector (`Off`, `Fast Keyframe`, `Scene-Cut`, `Scene-Cut + Target Quality`) that maps legacy boolean `ChunkedParallel = true` settings/presets cleanly to `Fast Keyframe` and performs visual scene-cut detection (preferring GPU scene detection when available, falling back to CPU scene detection) within configurable minimum/maximum chunk durations for scene-cut modes.
- **FR-024**: System MUST perform bounded per-scene target quality search in `Scene-Cut + Target Quality` mode using fast `XPSNR` (falling back to `VMAF` or `SSIM` when unavailable) so each scene independently receives the highest compression factor meeting the user's perceptual target.
- **FR-025**: System MUST provide an on-demand empirical Worker Benchmark tool that measures throughput across ascending worker counts on a short sample and recommends the throughput-optimal worker count without mutating user files.

#### Phase 6: Optional Rigaya Turbo GPU Backends (`NVEncC` / `QSVEncC` / `VCEEncC`)

- **FR-026**: System MUST retain FFmpeg as the zero-dependency default engine for all formats and workflows, while supporting optional Rigaya vendor-native GPU encoder executables (`NVEncC`, `QSVEncC`, `VCEEncC`) discovered safely from rooted `PATH` entries, explicit user-browsed absolute paths, or an optional hardware-gated verified downloader under strict executable path and download trust boundaries, exposing native GPU capabilities (deep GPU surface ring buffers, GPU-resident HDR tone-mapping interop, in-process multi-engine parallel encoding, Intel Hyper Encode, and AMD Smart Access Video where supported) with automatic transparent fallback to FFmpeg whenever a tool is absent, disabled, incompatible with the job, or fails initialization.
- **FR-027**: System MUST provide Turbo GPU Backend settings (`Off` / `Auto when installed`), path browsing, hardware-gated on-demand download actions (enabled only for GPU vendors confirmed present on the host: NVENC -> `NVEncC`, QSV -> `QSVEncC`, AMF -> `VCEEncC`), and clear log attribution indicating which backend executed each item.

#### Cross-Cutting Requirements

- **FR-028**: All new settings, preferences, presets, and recovery manifest fields MUST be strictly additive and backward-compatible with existing user configuration and preset files.
- **FR-029**: All new UI controls MUST meet accessibility, keyboard navigation, contrast, and high-contrast standards, and keep all new performance/efficiency controls concise and discoverable without cluttering the default workflow.
- **FR-030**: System MUST NOT bundle GPL binaries or third-party external encoder executables inside the repository or release packages.

### Key Entities *(include if feature involves data)*

- **Worker Execution Policy**: Persisted scheduling and resource allocation configuration specifying foreground vs background priority mode, power-throttling opt-out state, per-worker encoder/filter thread budget, and optional calibrated worker recommendation.
- **Hardware Pipeline Capabilities**: Detected snapshot of local GPU capabilities covering available hardware acceleration APIs, GPU scaling/deinterlace/tone-mapping filters, working vendor/Vulkan/D3D12 encoders, advanced hardware encoder features (UHQ, temporal filtering, split-encode, 10-bit surface support), and optional verified external native GPU backend executables.
- **Direct-Seek Chunk Plan & Checkpoint**: Represents a video divided into ordered keyframe- or scene-aligned time spans (`start`, `end`, estimated duration/complexity) dispatched in Longest-First priority order, storing per-chunk completion status, optional per-scene chosen quality factor, and settings fingerprint for atomic crash recovery without storing duplicate full-source segments on disk.
- **Perceptual Probe Profile**: Metric selection (`XPSNR`, `VMAF`, `SSIM`), odd subsampling interval, resolution-appropriate model selection (1080p vs 4K), hardware-vs-CPU probe flag, and calibrated target thresholds for `Compact`, `Balanced`, and `High` modes.
- **Container Finalization Mode**: User preference defining MP4/MOV output layout (`WebFastStart`, `PreReservedFastStart`, `Fragmented`, `LocalStandard`) balancing progressive streaming compatibility against end-of-job disk rewrite overhead.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: On Windows hybrid-core processors under default Balanced power mode, unattended or minimized software conversions achieve at least 1.8x to 2.5x higher throughput than reduced-priority background-throttled runs, while Background Mode visibly lowers CPU scheduling priority on demand.
- **SC-002**: Multi-worker parallel batch and chunked software encodes (`2` to `4` workers) eliminate thread oversubscription, reducing peak memory overhead and improving aggregate throughput compared to unconstrained per-worker default threading while maintaining or improving visual quality at equal file size.
- **SC-003**: GPU pipelines with deep lookahead and 10-bit output complete with zero silent lookahead clipping and zero unintended CPU pixel-format round-trips on supported GPUs, and degrade safely with 100% completion rate on older GPUs via automatic fallback.
- **SC-004**: GPU-accelerated dynamic-peak HDR-to-SDR tone-mapping completes 4K HDR conversions at least 3x faster than CPU software tone-mapping on systems with compatible GPU drivers while producing valid BT.709 SDR output and falling back cleanly when unavailable.
- **SC-005**: Keyframe discovery via packet headers completes at least 2x faster than frame-decoding scans on 1080p clips (and completes well under 5 seconds on multi-hour 4K files), while direct-seek chunked encoding reduces temporary disk writes before encoding begins by at least 95% compared to full-source segment copying.
- **SC-006**: Longest-First (LPT) chunk scheduling reduces end-of-job worker idle tail time on uneven-duration chunked jobs compared to sequential dispatch, while preserving frame-accurate concatenation with audio/video sync within 50 milliseconds.
- **SC-007**: Smart Analysis using `XPSNR` completes `Quick` analysis at least 3x faster than full CPU `VMAF` scoring while retaining consistent Pareto candidate ordering; odd subsampling eliminates frame-parity VMAF bias across all analysis depths; and GPU candidate time estimates align within 25% of actual full-file GPU encode speed.
- **SC-008**: Two-pass loudness normalization outputs preserve target audio sample rates (never inflating 44.1/48 kHz audio to 192 kHz), 10-bit SDR perceptual software presets deliver 5% to 15% smaller outputs at equivalent visual quality on representative video content, and non-rewriting MP4 finalization modes eliminate the post-encode 100% file rewrite delay on multi-gigabyte MP4 exports.
- **SC-009**: Scene-cut chunking with per-scene target quality produces lower overall bitrate at equal minimum perceptual quality than uniform-CRF encoding on mixed-complexity multi-scene footage, and empirical worker benchmarking converges within 30 seconds on a sample clip.
- **SC-010**: Optional native GPU backend integration operates with zero impact when unconfigured, enforces strict executable path and argument trust boundaries, and achieves 100% batch completion via transparent fallback whenever a job uses features unsupported by the native backend.

## Assumptions

- **Platform & Runtime**: The application retains FFmpeg as its zero-dependency universal default engine across Phases 1 through 5 (pure domain logic separated from the WinForms UI, zero third-party runtime dependencies, reaching approximately 85% to 90% of hardware ceiling in Phases 1 through 4); Phase 6 adds strictly optional, user-installed Rigaya (`NVEncC` / `QSVEncC` / `VCEEncC`) drop-in turbo GPU backends with automatic fallback to FFmpeg.
- **Backward Compatibility**: Default behavior preserves full compatibility for existing user presets and workflows: web fast-start remains the default MP4 finalization option unless changed by the user; Background Mode defaults to off (full performance); `libsvtav1` auto-enables 10-bit SDR and perceptual variance boosting only when Pixel Format is Auto without altering explicit user overrides, while `libx265` 10-bit SDR and scene-cut per-scene optimization stay opt-in; and Phase 6 external Rigaya GPU backends remain strictly opt-in and never bundled.
- **Hardware Variance**: Not all user machines possess hybrid Intel CPUs, dual-NVENC Ada/Blackwell GPUs, Vulkan/D3D12 Video drivers, or external native GPU tools. Every hardware-specific optimization must be capability-probed and degrade transparently without errors on older or CPU-only machines.
- **Local Verification**: Exact hardware speedups (EcoQoS recovery, Vulkan `libplacebo` HDR speed, `XPSNR` vs `VMAF`, NVENC UHQ/split-encode) vary by CPU/GPU generation and should be validated with automated unit tests, live UI automation tests, and local benchmark runs on target hardware during planning and implementation.
