# Feature Specification: High-Performance Encoding Pipeline and Hardware Optimization

**Feature Branch**: `master` (spec directory `specs/008-high-performance-pipeline`)
**Created**: 2026-11-29
**Status**: Draft
**Input**: User request: "Do we have the most high performance media converter out there? do a deep deep deep research about that and if there is still improvements that we can use tell me" followed by "add all of your findings into the specs as some phases"

## Phased Delivery Roadmap

This specification organizes ten identified throughput, GPU pipeline, perceptual compression, safety, and codec enhancements into four incremental delivery phases:

1. **Phase 1 - Concurrency & Probe Acceleration (Highest ROI)**: Parallel batch queue execution, concurrent media-intake inspection, and accelerated parallel/multi-threaded Smart Analysis and Auto Optimal probing.
2. **Phase 2 - Zero-Copy Hardware Pipeline & GPU Rate-Control Quality**: End-to-end hardware decode/scale/encode in video memory with safe CPU fallback, plus NVENC multipass, AMD QVBR/pre-analysis, and Intel Quick Sync lookahead upgrades.
3. **Phase 3 - Color Fidelity, Perceptual Defaults, Safety Guards & Next-Gen Codecs**: Automatic HDR metadata preservation and SDR tone-mapping, 10-bit/AV1 perceptual defaults, auto-skip/keep-original bloat guard, two-pass EBU R128 loudness normalization, and VVC / Windows Media Foundation encoder support.
4. **Phase 4 - Single-File Chunked Parallelism & Queue Crash Recovery**: Scene/keyframe-aligned parallel encoding for single large video files and persistent queue/chunk checkpointing for safe pause/resume across restarts.

## Clarifications

### Session 2026-11-29

- Q: How should Auto worker concurrency choose slot counts and react if a parallel GPU encode hits a hardware session limit? -> A: Option B - Workload-aware Auto defaults (1-2 workers for heavy CPU encodes scaled by core count, 2-3 for GPU or fast workloads) with automatic concurrency step-down and single retry when a hardware session limit error occurs.
- Q: Should zero-copy hardware decoding and GPU scaling run automatically when a GPU encoder is selected, and how should runtime GPU decode failures be handled? -> A: Option B - Auto-enable zero-copy GPU decode and GPU scaling when filters are GPU-compatible (with a CPU override toggle), and automatically retry once using CPU decode/scale if runtime GPU decoding fails.
- Q: How should the converter handle HDR sources when targeting 10-bit HEVC/AV1 versus 8-bit SDR outputs? -> A: Option A - Automatically preserve HDR color metadata on 10-bit HEVC/AV1 outputs and automatically apply HDR-to-SDR tone-mapping when encoding HDR inputs to 8-bit outputs (with an explicit disable toggle/override).
- Q: When the "Keep original if output is larger" guard triggers, what should happen to the staged output file and which jobs should bypass the check? -> A: Option B - Opt-in toggle (off by default); encode via a temporary staging file before replacing anything, discard larger video re-encodes (copying or stream-copying the original when destination or container differs, or skipping when destination equals source), and bypass the size check when intentional trims, audio-only extraction, or GIF conversion are active.
- Q: When should queue state persist to disk, and how should unfinished items or chunked segments restore when the app restarts? -> A: Option B - Persist pending items, per-file overrides, and active chunk checkpoints atomically; on next startup, if unfinished or interrupted work exists, prompt the user to Restore or Discard (cleaning up stale temporary chunk folders immediately on Discard).

## User Scenarios & Testing *(mandatory)*

### Phase 1: Concurrency & Probe Acceleration

#### User Story 1 - Parallel Queue Execution and Fast Media Intake (Priority: P1)

Users converting multiple files on modern multi-core processors or multi-engine GPUs run bounded concurrent conversions instead of waiting strictly one file at a time, while large batches dropped into the queue inspect media metadata concurrently so size estimates and stream details appear promptly.

**Why this priority**: Serial one-by-one execution leaves dual-NVENC GPUs up to 50% idle and high-core CPUs underutilized during AV1/HEVC/VP9 encodes, while serial metadata inspection stalls large queue additions.

**Independent Test**: Queue 4 medium video clips, set concurrent workers to `2` (or `Auto`), run Convert, verify two items process simultaneously with accurate per-item progress/status/log isolation, and confirm clean cancellation stops all active workers immediately.

**Acceptance Scenarios**:

1. **Given** a multi-file queue and a user-selectable worker concurrency setting (`Auto`, `1`, `2`, `3`, `4`), **When** the user starts conversion with concurrency above `1`, **Then** up to the configured number of independent queue items convert simultaneously while displaying individual active progress and clear overall batch progress/ETA.
2. **Given** a batch of 20 or more media files is dragged or added to the queue, **When** background metadata inspection runs, **Then** multiple items are inspected concurrently without freezing the interface so durations, stream specs, and estimated output sizes populate significantly faster than sequential inspection.
3. **Given** multiple concurrent conversions are active, **When** the user clicks `Stop` or cancels, **Then** every active worker process halts promptly, no partial orphaned output claims completion, and per-item logs remain separated per file without garbled output.

---

#### User Story 2 - Accelerated Smart Analysis and Auto Optimal Probing (Priority: P1)

Users running Smart Batch Analysis or Auto Optimal quality search receive accurate Pareto recommendations and target quality selection in a fraction of the time through concurrent candidate probing, fast reference slice handling, and multi-threaded quality scoring.

**Why this priority**: Running 6 to 20 candidates across 3 slices sequentially with heavyweight intermediate compression and single-threaded perceptual scoring makes `Balanced` and `Thorough` analyses unnecessarily slow even on fast multi-core systems.

**Independent Test**: Run Smart Analysis (`Quick` and `Balanced`) and an `Auto Optimal` conversion on sample clips, verify candidate probes execute concurrently within bounded CPU/GPU limits, confirm total analysis wall time drops significantly while Pareto option ordering and selected quality scores match accuracy targets, and verify clean cleanup on cancel.

**Acceptance Scenarios**:

1. **Given** a user runs Smart Analysis on one or more videos, **When** probing multiple codec and quality candidates across extracted slices, **Then** independent candidate probes execute in bounded parallel worker lanes (separating CPU-heavy candidates from hardware GPU probes so neither starves the other).
2. **Given** perceptual quality scoring (`VMAF` or `SSIM`) runs on candidate slices, **When** measuring quality, **Then** multi-threaded scoring is enabled across available processor threads, and `Quick` / `Balanced` analysis modes may apply bounded frame subsampling without distorting relative candidate ranking.
3. **Given** reference sample slices are extracted once per video at native resolution or target scale, **When** scoring multiple candidates, **Then** intermediate reference storage avoids slow CPU-heavy re-compression overhead and avoids redundant per-probe frame scaling when candidates share target dimensions.

---

### Phase 2: Zero-Copy Hardware Pipeline & GPU Rate-Control Quality

#### User Story 3 - Zero-Copy Hardware Decode, Scale, and Encode Pipeline (Priority: P1)

Users encoding with supported GPU hardware encoders (NVIDIA, Intel Quick Sync, or AMD) automatically benefit from hardware-accelerated video decoding and GPU-side scaling directly in video memory whenever filters allow, avoiding slow CPU decode and RAM-to-VRAM copies.

**Why this priority**: CPU decoding and CPU software scaling of 4K high-framerate footage frequently bottleneck GPU encoders, limiting GPU utilization to 30% to 50% instead of full hardware speed.

**Independent Test**: Configure a supported hardware encoder with 4K input and `1080p` downscale, inspect generated pipeline options to confirm hardware decode and GPU scaling are enabled, run a live conversion to verify valid output dimensions and faster speed, and repeat with a CPU-only video filter to confirm automatic safe fallback.

**Acceptance Scenarios**:

1. **Given** a compatible hardware encoder is selected and active scaling/filters support GPU execution, **When** building conversion instructions, **Then** hardware decoding and GPU-based scaling keep decoded frames in video memory end to end.
2. **Given** the user adds custom video filters that require CPU processing (such as CPU-only deinterlacing or denoising), an incompatible input pixel format, or disables hardware acceleration, **When** validating or running the pipeline, **Then** the converter automatically falls back cleanly to standard CPU decode/filtering so conversions never fail unexpectedly.
3. **Given** hardware-accelerated decoding fails at runtime on an unsupported source stream or profile, **When** running conversion or Smart Analysis, **Then** the converter logs the hardware-decode fallback and automatically retries the item once using CPU decode/scaling without failing the batch, while also offering an explicit toggle to force CPU decoding upfront.

---

#### User Story 4 - Upgraded Hardware Rate Control, Multipass, and Lookahead (Priority: P1)

Users encoding with NVIDIA, AMD, or Intel GPUs achieve noticeably better visual quality per megabyte and tighter target-size compliance through modern single-pass hardware multipass/lookahead and quality-focused GPU rate-control modes instead of naive constant-QP encoding.

**Why this priority**: Currently AMD GPU encodes default to constant-QP (poor compression efficiency) without quality presets, NVIDIA lacks internal multipass in bitrate/target-size modes, and Intel Quick Sync lacks lookahead/adaptive prediction options.

**Independent Test**: Build and run conversions for NVIDIA (`Bitrate` / `Target Size`), Intel Quick Sync, and AMD encoders across supported configurations, verify modern rate-control and lookahead parameters are emitted when supported by the installed tool/GPU, and verify output quality/size improves without compatibility regressions.

**Acceptance Scenarios**:

1. **Given** an NVIDIA hardware encoder runs in `Video Bitrate` or `Target Size (MB)` mode, **When** generating the conversion command, **Then** internal full-resolution hardware multipass is enabled automatically alongside adaptive quantization and lookahead unless overridden by user custom flags.
2. **Given** an AMD hardware encoder is selected, **When** encoding in quality mode, **Then** quality-based variable bitrate control (`QVBR`) and quality/pre-analysis options are used instead of rigid constant-QP where supported by the GPU build, with safe fallback on older drivers.
3. **Given** an Intel Quick Sync hardware encoder runs in compatible quality or bitrate modes, **When** generating conversion instructions, **Then** lookahead depth and adaptive block/B-frame prediction are enabled automatically when supported, respecting custom user overrides.

---

### Phase 3: Color Fidelity, Perceptual Defaults, Safety Guards & Next-Gen Codecs

#### User Story 5 - HDR Metadata Preservation and Automatic SDR Tone-Mapping (Priority: P2)

Users converting 10-bit HDR videos either preserve accurate HDR color metadata automatically when encoding to 10-bit HEVC/AV1 or convert cleanly to vibrant standard dynamic range (SDR) with automatic tone-mapping instead of washed-out grey output.

**Why this priority**: The application already inspects whether input streams carry HDR transfers, yet output commands do not preserve HDR color tags or tone-map HDR inputs when outputting 8-bit SDR files.

**Independent Test**: Load an HDR10 or HLG sample video, verify `10-bit` HEVC/AV1 output preserves color primaries/transfer/matrix metadata, and verify converting to `8-bit` SDR (`yuv420p`) applies tone-mapping so brightness and saturation match SDR expectations.

**Acceptance Scenarios**:

1. **Given** a source video carries HDR color metadata (`PQ` or `HLG`) and the user targets a 10-bit compatible encoder (`HEVC` or `AV1`), **When** building conversion settings, **Then** 10-bit pixel format and matching color primaries, transfer characteristics, and color space metadata are preserved in the output stream unless overridden.
2. **Given** a source video carries HDR color metadata and the user outputs to an 8-bit SDR pixel format, **When** tone-mapping is not explicitly disabled, **Then** automatic HDR-to-SDR tone-mapping converts brightness and BT.2020 gamut cleanly to BT.709 without washed-out colors, and warns cleanly with fallback if the installed media build lacks required color-transform filters.

---

#### User Story 6 - Perceptual 10-Bit Defaults, Keep-Original Bloat Guard, and Two-Pass Loudness (Priority: P2)

Users targeting maximum quality-per-byte get 10-bit efficiency by default in compression-first presets and balanced Smart Analysis, never accidentally bloat already-compact files thanks to an optional keep-original/skip guard, and get artifact-free audio loudness normalization via measured two-pass EBU R128 processing.

**Why this priority**: 10-bit encoding eliminates gradient banding and saves 10% to 15% bitrate on HEVC/AV1, blind re-encoding can still enlarge already tight inputs, and single-pass dynamic loudness normalization introduces pumping compared to measured two-pass linear normalization.

**Independent Test**: Verify compression presets and `Balanced` Smart Analysis test 10-bit HEVC/AV1 candidates; enable the bloat guard on an already compact video and confirm conversion skips or keeps original instead of producing a larger file; run two-pass loudness normalization and confirm measured gain offsets apply cleanly.

**Acceptance Scenarios**:

1. **Given** compression-focused HEVC/AV1 presets or `Balanced` Smart Analysis run, **When** evaluating options, **Then** 10-bit encoding and perceptual AV1 visual-quality/scene-cut tuning are included alongside existing compatibility presets (leaving explicit 8-bit compatibility presets such as H.264 High 4.1 unchanged).
2. **Given** the opt-in "Keep original / skip if output is larger" guard is enabled on a full-length video re-encode, **When** the staged conversion output equals or exceeds the source file size, **Then** the application discards the larger staged file before replacing any target, preserves the original (copying or stream-copying to the destination only if the destination path or container differs), and marks the queue item clearly as kept/skipped, while bypassing the size guard for trimmed, audio-only, or GIF jobs.
3. **Given** the user chooses `Loudness fix (EBU R128)` normalization, **When** converting, **Then** an initial audio measurement pass captures exact integrated loudness and true peak before the final pass applies clean linear EBU R128 normalization without single-pass pumping artifacts.

---

#### User Story 7 - Next-Gen VVC Software Codec and Windows Media Foundation Fallback (Priority: P3)

Users with modern media builds containing VVC (`H.266`) encoders or Windows systems with ARM64 / generic DirectX GPUs lacking CUDA/QSV/AMF drivers can discover and select those encoders cleanly with safe preset/compatibility guidance.

**Why this priority**: Future-proofing codec discovery unlocks maximum archival compression (`VVC`) where supported and brings hardware acceleration to Snapdragon/ARM64 Windows laptops and non-NVIDIA/Intel/AMD GPUs.

**Independent Test**: Mock or run against an `ffmpeg` build listing VVC and Windows Media Foundation encoders, confirm encoder discovery exposes supported encoders with appropriate labels/compatibility checks, and verify safe validation and command generation.

**Acceptance Scenarios**:

1. **Given** the installed media tool includes a VVC software encoder (`libvvenc`) or Windows Media Foundation hardware encoders (`h264_mf`, `hevc_mf`, `av1_mf`), **When** startup probing finishes, **Then** working encoders appear in encoder lists with clear labels and recommended container compatibility guidance.
2. **Given** a Media Foundation or VVC encoder is selected, **When** validating settings and building commands, **Then** incompatible flags (such as x264-only profiles or unsupported rate-control flags) are suppressed safely and valid arguments are generated.

---

### Phase 4: Single-File Chunked Parallelism & Queue Crash Recovery

#### User Story 8 - Scene/Keyframe-Aligned Chunked Parallel Encoding and Persistent Queue Resume (Priority: P3)

Users encoding single massive video files with slow high-efficiency software encoders (`AV1`, `HEVC`, `VP9`) can enable chunked parallel encoding to saturate all CPU cores, and users running long batches can pause or recover from unexpected restarts without losing progress on completed files or segments.

**Why this priority**: Single-file AV1/HEVC software encodes rarely scale cleanly past 8 to 12 threads on 16-to-32-core systems, and multi-hour conversions risk losing all progress on cancellation, reboot, or crash.

**Independent Test**: Enable chunked parallel encoding on a multi-GOP test video with `libsvtav1` or `libx265`, confirm segment splitting, parallel chunk encoding, audio alignment, and lossless final concatenation produce a playable synced video; interrupt mid-batch, restart the application, and confirm queue state and completed segments resume without re-encoding finished work.

**Acceptance Scenarios**:

1. **Given** a single video exceeds a minimum duration threshold and chunked parallel mode is enabled for a compatible software encoder, **When** conversion begins, **Then** the source is split cleanly at keyframe/scene boundaries, segments encode in parallel across configured worker slots, audio/subtitles mux once cleanly, and segments concatenate without audio-video desync or visible seam glitches.
2. **Given** a queue has pending items or partially chunked conversions saved to disk, **When** the user stops/closes or the application restarts after an unexpected exit, **Then** startup detects the unfinished recovery state and prompts the user to `Restore` pending items and remaining unencoded chunks or `Discard` them (immediately deleting stale temporary chunk folders on discard, while silently clearing finished-only queues).
3. **Given** chunked mode encounters a single-GOP clip, variable-frame-rate edge case incompatible with clean segment copy, or user stream-copy mode, **When** pre-flight checking runs, **Then** it transparently falls back to standard single-process encoding with a clear status note.

---

### Edge Cases

- What happens when parallel conversion workers exceed available GPU hardware encoder sessions (for example, older NVIDIA cards capped at 3 to 5 concurrent NVENC sessions)? The worker pool automatically steps down concurrent GPU slots and retries the failed item once at reduced concurrency with a status/log note, falling back cleanly rather than silently corrupting outputs.
- What happens when `Auto` concurrency must decide worker count for mixed hardware GPU and software CPU jobs? Workload-aware `Auto` caps heavy software encodes at `1` to `2` slots based on logical CPU cores while allowing `2` to `3` slots for hardware GPU or stream-copy workloads so CPU, memory, and disk I/O stay responsive.
- What happens when zero-copy hardware decode encounters an unsupported bit depth, codec profile, or custom CPU video filter in `Extra Args`? Compatibility checks automatically omit GPU decode/filters upfront for known incompatible filters/formats, and any unexpected runtime GPU decode failure triggers an automatic single retry using CPU decode/scaling without aborting the batch.
- What happens when the user's media tool build lacks multi-threaded perceptual scoring support, tone-mapping color filters, or advanced GPU pre-analysis/multipass options on an older driver? Startup or targeted capability detection skips unsupported options cleanly and degrades gracefully without breaking baseline conversions.
- What happens when "Keep original / skip if output is larger" runs with "Keep name only" overwrite mode targeting the same file or a different folder/container? Conversions stage to a temporary sibling file first so the original input is never overwritten before checking sizes; if the staged output equals or exceeds the source on an untrimmed video re-encode, the larger staged file is deleted, the item is marked kept/skipped when writing to the same path, or the original is copied/stream-copied when the destination path or container differs.
- What happens when resuming a persisted queue after source files were moved/deleted or output files were modified? When the user chooses `Restore` at the startup prompt, missing inputs mark clearly as unavailable without crashing startup, and choosing `Discard` or clearing the queue immediately deletes all stale chunk directories and recovery manifests.

## Requirements *(mandatory)*

### Functional Requirements

#### Phase 1 Requirements (Concurrency & Probe Acceleration)

- **FR-001**: The queue and settings MUST provide configurable worker concurrency (`Auto` default or explicit `1` to `4` parallel slots) where `Auto` allocates `1` to `2` workers for heavy CPU encodes by core count and `2` to `3` workers for GPU/fast workloads, supporting independent per-item progress tracking, aggregated overall status/ETA, per-item log isolation, coordinated cancellation of all active workers, and automatic step-down plus one retry if a GPU hardware session limit error occurs.
- **FR-002**: Background queue metadata inspection MUST execute concurrently with bounded parallelism rather than strictly sequentially, and MUST remain responsive even when many files or folders are dropped at once.
- **FR-003**: Smart Batch Analysis and Auto Optimal probing MUST execute independent candidate/slice probes across bounded parallel worker lanes, replace slow intermediate slice re-compression with fast lightweight slice extraction/caching, pre-match target resolution to eliminate redundant per-metric rescaling, and enable multi-threaded perceptual scoring (`VMAF` thread utilization and optional bounded subsampling in `Quick` and `Balanced` depths).

#### Phase 2 Requirements (Zero-Copy Hardware Pipeline & GPU Rate Control)

- **FR-004**: When encoding with supported hardware encoders (`NVENC`, `QSV`, `AMF`) and compatible scaling/filters, the pipeline MUST auto-enable zero-copy hardware decoding and GPU-side scaling in video memory by default, provide an explicit toggle to force CPU decode, omit GPU decode/filters upfront when incompatible filters or formats are detected, and automatically retry once using CPU decode/scaling if GPU decoding fails at runtime.
- **FR-005**: Hardware rate-control generation MUST enable single-command internal multipass lookahead for NVIDIA encoders in bitrate and target-size modes, upgrade AMD `AMF` encoders from constant-QP to variable quality rate control (`QVBR`) with quality/pre-analysis tuning where supported by the GPU driver, and enable lookahead/adaptive prediction options on Intel Quick Sync where supported, while always honoring explicit user overrides in `Extra Args`.

#### Phase 3 Requirements (Color Fidelity, Perceptual Defaults, Safety Guards & Codecs)

- **FR-006**: Media conversion MUST automatically preserve 10-bit pixel format and HDR color metadata (`BT.2020`, `PQ`/`HLG` transfer, color matrix) when converting HDR inputs to 10-bit HEVC/AV1 outputs, and MUST automatically apply HDR-to-SDR tone-mapping by default whenever converting HDR sources to 8-bit SDR outputs (with an explicit user toggle to disable tone-mapping).
- **FR-007**: Compression-oriented presets (`Compact universal`, `Half the size`, AV1 presets) and `Balanced` Smart Analysis MUST include 10-bit depth options and perceptual AV1 tuning (visual-quality tune and scene-cut detection) while keeping all existing compatibility presets and public API defaults backward compatible.
- **FR-008**: The converter MUST offer an opt-in (default off) "Keep original / skip if output is not smaller" safety mode that encodes to a temporary staging file before finalizing, discards staged full-length video re-encodes that equal or exceed source size (copying or stream-copying the original when writing to a different destination or container, or skipping when destination equals source), bypasses the check for trimmed, audio-only, or GIF jobs, and reports kept/skipped status accurately in the queue.
- **FR-009**: Loudness normalization (`Loudness fix (EBU R128)`) MUST support a measured two-pass workflow (measuring integrated loudness, LRA, and true peak before applying linear gain) instead of relying solely on single-pass dynamic normalization.
- **FR-010**: Encoder discovery, compatibility checks, and command generation MUST support detecting and using VVC (`libvvenc`) and Windows Media Foundation hardware encoders (`h264_mf`, `hevc_mf`, `av1_mf`) when present and functional on the user's system.

#### Phase 4 Requirements (Chunked Parallelism & Queue Recovery)

- **FR-011**: For single video files exceeding a configurable minimum duration using slow software encoders (`AV1`, `HEVC`, `VP9`), the application MUST offer opt-in keyframe/scene-aligned chunked parallel encoding that encodes segments concurrently across worker slots and concatenates video, audio, and subtitles into a synchronized output file, falling back cleanly when source structure is unsuitable for splitting.
- **FR-012**: Pending queue items, per-file overrides, and active chunk progress MUST persist atomically to the application data directory (`%APPDATA%\AliHaFFMPEG` or `ALIHA_DATA_DIR`); on startup, if unfinished or interrupted work exists, the app MUST prompt the user to `Restore` (resuming without re-encoding completed chunks/files) or `Discard` (clearing the checkpoint and removing all stale temporary chunk directories), while silently clearing finished-only state.

#### Cross-Cutting Requirements

- **FR-013**: All new user-facing controls, presets, and settings MUST maintain additive backward compatibility with `presets.json` and `settings.json`, preserve WCAG AA Dark Studio and Windows High Contrast accessibility (`TabIndex`, `AccessibleName`, `AccessibleDescription`), preserve all CLI/security validation guarantees, and remain free of third-party runtime dependencies or bundled GPL media binaries.

### Key Entities

- **Worker Execution Policy**: Concurrency configuration (`Auto` or explicit `1-4` slots) governing parallel file conversion, metadata probing, and Smart Analysis worker lanes without oversubscribing GPU sessions or CPU cores.
- **Hardware Pipeline Mode**: Hardware decode and GPU filter state (`Auto`, `Force CPU`, or `Full GPU`) capturing whether a conversion can run end-to-end in VRAM or requires CPU filter fallback.
- **Color & Tone Profile**: Source color characteristics (`bit depth`, `SDR` vs `HDR PQ/HLG`, color primaries/matrix) driving automatic HDR metadata passthrough or HDR-to-SDR tone-mapping.
- **Chunked Job Checkpoint**: Persistent per-file and per-segment manifest tracking keyframe split ranges, completed segment files, output paths, and per-file overrides for crash-safe batch and chunk recovery.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Multi-file batches (4 or more 1080p clips) achieve at least `1.8x` faster total queue completion with parallel worker slots enabled compared to single-worker serial execution on 8+ core CPUs or dual-engine GPUs, with `0` log interleaving or orphaned outputs on cancellation.
- **SC-002**: Adding 25 or more video files populates queue metadata and projected size estimates at least `2.5x` faster than sequential inspection without stalling UI responsiveness.
- **SC-003**: Smart Batch Analysis (`Quick` and `Balanced`) completes at least `2.5x` faster per video than baseline serial lossless-slice probing + single-thread scoring while preserving identical Pareto-winner accuracy on benchmark clips.
- **SC-004**: 4K-to-1080p hardware GPU transcodes using the zero-copy GPU pipeline execute at least `1.5x` faster than CPU-decode + CPU-scale GPU encodes, and upgraded GPU rate-control (`NVENC` multipass / `AMF` QVBR / `QSV` lookahead) improves perceptual quality (`VMAF`) at matched bitrates on supported hardware.
- **SC-005**: HDR-to-10-bit HEVC/AV1 outputs preserve HDR transfer/color metadata in `100%` of compatible encodes, and HDR-to-8-bit SDR outputs with tone-mapping enabled maintain valid BT.709 color ranges without washed-out luminance.
- **SC-006**: Enabling "Keep original / skip if output is larger" prevents bloated output creation in `100%` of cases where re-encoding exceeds input size, and two-pass EBU R128 loudness outputs hit target loudness within `+/- 0.5 LU` without single-pass dynamic gain pumping.
- **SC-007**: Opt-in chunked parallel encoding on a long 1080p/4K clip using `AV1`/`HEVC` improves wall-clock speed by at least `1.8x` on 12+ thread processors without audio-video desync or missing frames, and interrupted batches resume from the last completed file or segment with `0` duplicate work.
- **SC-008**: Every phase maintains `0` compiler warnings, passes all existing and newly added headless core unit tests plus live desktop UI automation tests, and preserves zero regressions across accessibility, security validation, and backward compatibility.

## Assumptions

- Hardware features (`NVENC multipass`, `AMF QVBR/preanalysis`, `QSV lookahead`, `scale_cuda`/`scale_qsv`, `libvmaf n_threads`, `libvvenc`, `*_mf`) depend on the user's installed `ffmpeg` build and GPU driver; capability probing detects availability and falls back cleanly when absent.
- Workload-aware `Auto` worker concurrency chooses `1` to `2` concurrent slots for heavy software encodes (scaled by logical CPU cores and memory) and `2` to `3` slots for hardware GPU or fast remux workloads so normal desktop usage stays responsive.
- Chunked parallel encoding targets longer clips (for example, `>= 60` seconds with multiple GOPs) and requires writable temporary workspace space; short clips bypass chunking overhead automatically.
- All phases can be designed and delivered sequentially (`Phase 1` -> `Phase 2` -> `Phase 3` -> `Phase 4`) via `/speckit-plan` and `/speckit-tasks` without requiring breaking changes to earlier phases.
