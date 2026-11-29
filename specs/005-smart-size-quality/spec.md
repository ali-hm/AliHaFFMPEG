# Feature Specification: Smart Compression and Perceptual Quality Optimization

**Feature Branch**: `master` (spec directory `specs/005-smart-size-quality`)
**Created**: 2026-11-28
**Status**: Draft
**Input**: User request to implement Tier 1 + Tier 2 + Tier 3 compression and quality capabilities so users achieve the best visual quality for the smallest file size (or smallest file size without noticeable quality loss).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Compression-First Presets, Quality Range, and Encoder Efficiency (Priority: P1)

Users wanting noticeably smaller files with strong visual fidelity select modern presets (such as AV1 10-bit with Opus or compact 10-bit HEVC), pick quality values across the full encoder scale (`0` to `63` for AV1 and VP9 as well as `0` to `51` for H.264/HEVC), avoid accidental resolution upscaling on smaller videos, and benefit from sensible rate-control defaults across software and hardware encoders.

**Why this priority**: Current presets rely heavily on fast H.264 presets and 8-bit encodes, quality selection caps at `51`, and target height scaling upscales smaller clips, leaving 30% to 60% of achievable file-size savings untapped.

**Independent Test**: Open presets, select the new AV1 and HEVC compression presets, inspect quality choices up to `63`, confirm scaling smaller sources keeps native height by default, verify Video Bitrate optional two-pass encoding, and encode a sample video.

**Acceptance Scenarios**:

1. **Given** a user opens built-in presets, **When** reviewing available profiles, **Then** dedicated size-and-quality presets (including AV1 10-bit with Opus audio and compact HEVC 1080p) appear alongside existing compatibility presets (`Old TV / USB player` remains unchanged), and existing small-file/archive presets use balanced compression speed and 10-bit depth where supported.
2. **Given** a user selects a modern encoder (`SVT-AV1` or `VP9`) in Quality mode, **When** opening the quality selector, **Then** values from `0` to `63` are selectable with clear guidance showing the recommended sweet spot for the active encoder (`18-24` for H.264, `20-28` for HEVC, `26-38` for AV1, `24-36` for VP9).
3. **Given** a 480p or 720p video and a `1080p` scale limit with upscale prevention enabled (default in UI), **When** converting, **Then** the output preserves the source's native resolution without upscaling while larger inputs (`4K`, `1440p`) downscale cleanly using high-quality resampling.
4. **Given** a user picks `Video Bitrate` mode or hardware GPU encoding (`NVENC`), **When** building conversion settings, **Then** users can enable optional two-pass encoding for accurate bitrate distribution (including AV1), VP9 automatically uses multi-threaded quality mode, and NVENC enables adaptive quantization and frame lookahead automatically.

---

### User Story 2 - Source-Aware Media Analysis, Bloat Warnings, and Preprocessing Helpers (Priority: P2)

Before starting a conversion, users see complete source stream facts (file size on disk, frame rate, color depth/HDR status, video bitrate, and audio channels) and receive immediate actionable warnings whenever chosen settings risk wasting file space, starving video quality, or losing 10-bit/HDR tone fidelity.

**Why this priority**: Even great encoders produce oversized or degraded outputs when users set a target bitrate higher than the source, allocate most of a tight MB budget to high-bitrate surround audio, or feed noisy footage into an encoder without mild noise filtering.

**Independent Test**: Load a small or HDR sample video, test Target Size / Bitrate values above source bitrate and tight Target Size with high audio bitrate, inspect real-time warnings and Media Info summary, toggle preprocessing chips, and inspect post-conversion size savings.

**Acceptance Scenarios**:

1. **Given** a user loads a video file into the queue, **When** media inspection completes, **Then** the media info bar displays source file size, resolution, frame rate, bit depth or HDR status, video bitrate, and audio channel count alongside duration.
2. **Given** the user sets a target bitrate or target file size equal to or larger than the source stream/file, **When** settings validate, **Then** a clear warning informs the user that the output may equal or exceed the source size.
3. **Given** `Target Size (MB)` leaves insufficient video bitrate because audio consumes more than 30% of the budget (or leaves under `180 kbps` for video), **When** settings validate, **Then** a warning advises lowering audio bitrate, switching to Opus, downmixing surround audio to stereo, or downscaling resolution.
4. **Given** a user encodes noisy or 5.1-channel source footage, **When** visiting the `Advanced` tab, **Then** quick chips allow one-click toggling of light spatial/temporal denoising, AV1 film grain synthesis, and stereo audio downmix (`2 channels`).
5. **Given** a conversion completes, **When** reporting completion, **Then** the progress summary shows original vs output file size and percentage saved (or flags if output ended up larger than input).

---

### User Story 3 - Automatic Optimal Quality Search (Smallest Size Without Noticeable Loss) (Priority: P1)

Users who do not want to guess quality numbers select **Auto Optimal** mode and pick a visual fidelity target (`High`, `Balanced`, or `Compact`). Before running the full conversion, the application samples short representative slices of the video across multiple quality settings, measures perceptual visual fidelity against the original, automatically picks the highest compression level that meets the target quality, and encodes the full file at that setting.

**Why this priority**: A single fixed quality number over-allocates bytes on simple videos and under-allocates on complex footage; sample-driven perceptual search removes guesswork and reliably minimizes size at consistent visual quality.

**Independent Test**: Load a multi-second test video, choose `Auto Optimal` quality mode (`Balanced`), start conversion, verify sample probes and selected quality number appear in the log and status updates, and confirm full output produces a valid smaller video; repeat with cancellation mid-search.

**Acceptance Scenarios**:

1. **Given** a user selects `Auto Optimal` quality mode on the `Video` tab, **When** choosing a target tier (`High`, `Balanced`, or `Compact`), **Then** manual CRF, Video Bitrate, and Target Size inputs disable cleanly while the target quality tier selector becomes active.
2. **Given** a queue item using `Auto Optimal` mode starts converting, **When** the optimization pass runs, **Then** the application extracts short representative slices from the video (avoiding black intro/outro frames on longer videos), searches quality steps using perceptual scoring (`VMAF` when supported by the installed media tool, falling back automatically to structural similarity `SSIM`), logs each probe score and size delta, selects the tightest quality value meeting the target, and runs the full encode using that quality value.
3. **Given** the user clicks `Cancel` during the sample search phase, **When** cancellation is requested, **Then** active sampling stops immediately, temporary probe files are removed, and the queue transitions cleanly to cancelled state.
4. **Given** the user converts an image, audio-only preset, stream-copy codec, lossless codec, or a clip too short for multi-slice sampling, **When** `Auto Optimal` cannot apply, **Then** compatibility warnings guide the user or safely fall back to a single clean sample/default quality without failing.

### Edge Cases

- What happens when the user's installed media tool lacks perceptual `VMAF` filter support (older builds)? The system automatically detects filter availability once and falls back to built-in `SSIM` targets (`0.985` for High, `0.975` for Balanced, `0.960` for Compact) and notes the active metric in the log.
- What happens when even the most aggressive tested quality setting in `Auto Optimal` still projects a file size larger than the input video? The application warns clearly in the log and completion summary rather than silently claiming size savings, and picks the best passing quality found.
- What happens when a video is very short (under 15 seconds) during `Auto Optimal` sampling? Sampling adapts cleanly to a single short centered slice (capped to clip duration) instead of failing out-of-range seek offsets.
- What happens when `Trim Start` / `Trim End` or resolution scaling (`720p`) is active during `Auto Optimal` search? Perceptual comparison scales the reference or encoded slice consistently at the target resolution within the trimmed window so scoring remains valid and accurate.
- What happens when a user loads older saved presets (`presets.json`) or settings (`settings.json`) created before this feature? Missing new settings default safely so all existing saved presets, UI choices, and commands behave identically to prior versions.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Quality controls MUST permit values from `0` through `63` (covering H.264/HEVC `0-51` and AV1/VP9 `0-63`) and display encoder-specific sweet-spot guidance alongside encoder info whenever the selected video codec changes.
- **FR-002**: Built-in presets MUST include modern compression presets (`Smallest size (AV1 10-bit + Opus)` and `Compact universal (HEVC 1080p)`) and tuned small-size/archive defaults while keeping all previously shipped preset keys intact (`Old TV / USB player (H.264 High 4.1)` behavior unchanged).
- **FR-003**: Resolution scaling MUST support preventing accidental upscaling of smaller sources (default active in the UI and smart compression presets) while preserving explicit opt-out and backward-compatible command output for legacy presets/callers.
- **FR-004**: Encoder command generation MUST apply clean multi-threaded quality settings for VP9 (`good` deadline and `row-mt`), adaptive quantization and lookahead defaults for NVENC encoders (`spatial-aq`, `temporal-aq`, lookahead), two-pass encoding support for AV1 alongside H.264/HEVC/VP9, and optional two-pass toggle for `Video Bitrate` mode.
- **FR-005**: Media inspection MUST capture and expose source file size on disk, frame rate, pixel format / bit depth, HDR color transfer indicator, video bitrate, and audio channel count, displaying key attributes in the media info summary.
- **FR-006**: Compatibility checks MUST evaluate optional source metadata to warn before encoding when target size/bitrate meets or exceeds source size/bitrate, when audio consumes excessive share of a Target Size budget, or when 10-bit/HDR sources are encoded with an 8-bit pixel format.
- **FR-007**: `Advanced` quick-flag chips MUST include one-click toggles for light denoising, AV1 film grain synthesis, and stereo audio downmixing without interfering with existing custom extra flags.
- **FR-008**: Quality mode MUST support a fourth option (`Auto Optimal`) paired with three target tiers (`High`, `Balanced` default, `Compact`) persisted cleanly alongside existing presets and UI settings via additive fields.
- **FR-009**: `Auto Optimal` execution MUST probe short representative video slices via bounded binary search using `VMAF` when available (or `SSIM` fallback), clean up temporary sample files deterministically (`finally`), honor immediate cancellation, and encode the final video with the chosen optimal quality value.
- **FR-010**: Post-conversion reporting and logs MUST show source vs output byte sizes and net percentage saved (or growth warning) for completed items.
- **FR-011**: Existing public library APIs, `presets.json` / `settings.json` persistence, security/argument validation boundaries, accessibility names, keyboard order, High Contrast support, and existing `UiTests` behaviors MUST remain intact and synchronized in documentation.

### Key Entities

- **Source Media Profile**: Extended media metadata attached to each inspected input file (duration, total and video bitrates, dimensions, frame rate, pixel format, HDR flag, audio channels, and disk byte size).
- **Compression Target Tier**: User-selectable perceptual quality level (`High`, `Balanced`, `Compact`) used by `Auto Optimal` mode to select target VMAF/SSIM thresholds without exposing raw metric math as required input.
- **Probe Trial Result**: Single sample-encode measurement pairing candidate quality value (`CRF`), measured perceptual score (`VMAF` or `SSIM`), and projected full-duration bitrate/size.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Users can select the new `Smallest size (AV1 10-bit + Opus)` or `Auto Optimal` (`Balanced`) workflow and reduce sample 1080p video file size by at least `35%` to `60%` compared to legacy `veryfast` H.264 defaults while maintaining perceptual quality (`>= 93` VMAF or `>= 0.975` SSIM).
- **SC-002**: Setting a target height (`1080p`) on a smaller source (`480p`/`720p`) with upscale prevention enabled produces output dimensions equal to the source in `100%` of cases without wasted upscaled pixels.
- **SC-003**: Users configuring wasteful targets (target bitrate >= source bitrate, starved video budget under Target Size, or 8-bit output for HDR/10-bit sources) see a clear warning in under `500ms` after inspection or setting change.
- **SC-004**: `Auto Optimal` perceptual sampling completes within a bounded number of short-slice probe passes (`<= 6` iterations) with deterministic temporary-file cleanup (`0` orphaned probe files after completion or cancellation).
- **SC-005**: All existing unit tests, new regression tests covering Tier 1/2/3 behaviors, and live desktop UI automation checks pass with zero regressions and zero accessibility regressions.

## Assumptions

- `ffmpeg.exe` and `ffprobe.exe` installed via the built-in downloader (`BtbN` builds) include `libsvtav1`, `libopus`, `libvpx-vp9`, `libvmaf`, and `ssim`; older user-supplied `ffmpeg` binaries that lack `libvmaf` fall back automatically to `ssim` without blocking `Auto Optimal` mode.
- Hardware GPU encoders (`h264_nvenc`, `hevc_nvenc`, `av1_nvenc`) still respect user-supplied `ExtraArgs` so custom flags are never overridden silently.
- Existing built-in preset keys in `BuiltInPresets` are preserved (additive new presets rather than removing/renaming existing ones) so saved settings and external documentation links stay valid.
