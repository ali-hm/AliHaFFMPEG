# Feature Specification: Pre-Convert Smart Multi-Setting Analysis

**Feature Branch**: `master` (spec directory `specs/007-smart-batch-analysis`)
**Created**: 2026-11-29
**Status**: Draft
**Input**: User request: "for each file or all of them there could be a smart analysis button to find settings for smallest and best quality output. it can test multiple settings for small part of the input and compare them. in the end it can give the user some options to choose for each file or a setting for all of them"

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Multi-Setting Sample Analysis from the Queue Bar (Priority: P1)

Users with one or more video files queued click a single **Smart Analyze** button in the queue bar (targeting highlighted files when selected, or all queued files otherwise). Inside the Smart Analysis dialog, they choose the analysis depth (`Quick`, `Balanced`, or `Thorough`), run bounded sample encodes once per sampled file across candidate codecs, containers, quality values, and audio settings, and compare measured size, perceptual quality, and encode speed side by side.

**Why this priority**: Currently users must pick one codec, container, and quality preset upfront before `Auto Optimal` can search a single quality parameter, with no visibility into encode speed or cross-codec/container trade-offs across files.

**Independent Test**: Queue 1 or more sample videos, open Smart Analysis, pick `Quick` or `Balanced`, run analysis, verify progress and clean cancellation, and inspect generated comparison options with real size, quality, and speed estimates.

**Acceptance Scenarios**:

1. **Given** one or more video files are queued, **When** the user clicks `Smart Analyze` with specific rows highlighted (or with no selection), **Then** the Smart Analysis dialog opens scoped to the selected rows (or all queued items when none are selected).
2. **Given** the Smart Analysis dialog is open, **When** the user selects `Quick`, `Balanced` (default), or `Thorough` depth and starts analysis, **Then** short lossless reference slices are extracted once per analyzed video and probed across feasible codecs, containers (`MP4`, `MKV`, `WebM`), quality levels, and efficient audio options while displaying live per-file progress.
3. **Given** sample probes complete for a video, **When** presenting candidate options, **Then** dominated candidates (both slower and larger at no better quality) are pruned and distinct Pareto-optimal choices (`Balanced (Recommended)`, `Smallest Good Size`, `High Quality`, and `Fastest (GPU)` when hardware acceleration produces a competitive option) appear with codec/container summary, projected output size and compression ratio, perceptual quality score (`VMAF` or `SSIM` fallback), and estimated full encode time.
4. **Given** a file is already tightly compressed so re-encoding saves less than 10% or increases size, **When** analysis finishes for that file, **Then** the file displays a clear `Already Compact` warning alongside the best candidate so the user can skip or pick deliberately.

---

### User Story 2 - Per-File Settings Selection vs. Shared Batch Setting (Priority: P1)

After reviewing analysis options, users choose either per-file optimal settings (each file keeps its own best codec, container, quality, and audio configuration while global tabs stay untouched) or one shared setting applied across all analyzed files, with immediate visual feedback in the queue and accurate projected output sizes before clicking **Convert**.

**Why this priority**: Mixed queues (such as a 4K phone clip alongside a screen recording or an already compressed web video) rarely share one ideal setting, while homogeneous batches benefit from applying one consensus choice uniformly.

**Independent Test**: Run Smart Analysis on 2 distinct clips, assign a different option per file and apply per-file overrides (confirming queue badges, updated `Est. / Output` sizes, and conversion using each file's override), then test `Apply One Setting to All` and `Clear Custom`.

**Acceptance Scenarios**:

1. **Given** Smart Analysis results are displayed for analyzed files, **When** the user picks an option per file and clicks `Apply Per-File`, **Then** each analyzed file stores its custom configuration without overwriting the global inspector controls, shows a concise custom tag and full summary tooltip in the queue list, and immediately updates its `Est. / Output` column with the override's projected size and ratio.
2. **Given** one or more queued files have per-file custom settings, **When** the user runs `Convert`, **Then** each item converts using its assigned custom settings (including its chosen container extension and codec/audio parameters) while unmodified items continue using the active global settings.
3. **Given** any queued item holds per-file custom settings, **When** the user clicks `Clear Custom`, **Then** custom overrides on targeted/all queued items are cleared, queue tags disappear, and `Est. / Output` recalculates from global settings.
4. **Given** Smart Analysis results cover multiple analyzed files, **When** the user selects a shared option and clicks `Apply One Setting to All`, **Then** any per-file overrides are cleared and the shared configuration updates the main inspector controls so all queued items use that unified setting.

---

### User Story 3 - Smart Large-Queue Sampling and Safe Fallbacks (Priority: P2)

When analyzing more than 5 queued files at once, the Smart Analysis dialog offers choosing between analyzing every file individually or sampling up to 3 representative files to recommend one shared setting quickly, while safely skipping or warning on still images, audio-only items, and active conversions.

**Why this priority**: Analyzing 20+ videos sequentially takes several minutes; offering a 3-file representative sample when the user wants one unified batch setting keeps turnaround fast without sacrificing accuracy.

**Independent Test**: Queue 6 files, click `Smart Analyze`, verify the `Sample 3 representative files` vs `Analyze all N files` selector appears and works; verify `Smart Analyze` disables during active conversion and skips/notes non-video items cleanly.

**Acceptance Scenarios**:

1. **Given** more than 5 target files are passed to Smart Analysis, **When** opening the setup section, **Then** users can choose between `Analyze all N files individually` and `Sample 3 representative files (find 1 shared setting)`, whereas queues of 5 or fewer files analyze all target files directly.
2. **Given** the queue contains non-video items (audio-only tracks or still images) alongside videos, **When** analysis runs, **Then** non-video items are skipped with an explicit reason instead of failing the batch.
3. **Given** the user cancels analysis mid-run or closes the dialog, **When** cancellation triggers, **Then** active child processes terminate immediately, all temporary reference and encoded slice files are removed deterministically, and existing queue items remain unchanged.

---

### Edge Cases

- What happens when `Smart Analyze` is clicked with an empty queue, or while a conversion or encoder probe is already active? `Smart Analyze` stays disabled when the queue is empty or during conversion/startup probe, preventing conflicting background processes.
- What happens when `ffprobe` metadata is missing or an encoder listed by the catalog fails on a specific source pixel format/resolution during slice probing? Failed candidate probes are skipped cleanly without aborting remaining candidates, falling back safely if no candidate passes.
- What happens when the installed media tool lacks `VMAF` filter support? Analysis falls back once per session to `SSIM`, adapts target quality thresholds cleanly, and labels scores with `SSIM` rather than `VMAF`.
- What happens when `auto_switch` suggests switching from `MP4` to `MKV` or `WebM` on a file that has subtitles enabled? Subtitle compatibility rules are honored (text/compatible subtitle formats or safe container choice) so selected options never generate broken commands during conversion.
- What happens when a user edits output folder or naming pattern after applying per-file overrides? Output path resolution preserves the item's override container extension combined with the current destination folder and naming rule.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The queue bar MUST expose a single `Smart Analyze` action targeting highlighted queue rows when selected (or all queued items when none are selected) and a `Clear Custom` action enabled whenever any queued item holds per-file override settings.
- **FR-002**: Clicking `Smart Analyze` MUST open a dedicated `Smart Analysis` dialog supporting user-selectable analysis depth (`Quick`, `Balanced` default, `Thorough`) before starting probes, plus a choice between `Analyze all N files` and `Sample 3 representative files (shared setting)` whenever more than 5 files are targeted.
- **FR-003**: For each sampled video file, analysis MUST extract short representative reference slices once (`<= 3` slices, scaled for very short clips) and probe feasible encoding candidates matching `Depth` and detected available encoders across codecs, containers (`MP4`, `MKV`, `WebM`), quality levels, audio codecs (`AAC`, `Opus`, or `copy`), and optional 1080p downscale / 10-bit / denoise in `Thorough` mode.
- **FR-004**: Each candidate probe MUST measure sample encoded bytes (combining video sample bitrate and planned audio bitrate for full projected output size and compression ratio), perceptual score (`VMAF` with automatic `SSIM` fallback), and measured sample encode speed (projected full conversion duration).
- **FR-005**: Candidate pruning MUST remove strictly dominated options (higher size and slower speed without better quality) and surface distinct labeled trade-offs per file (`Balanced (Recommended)`, `Smallest Good Size`, `High Quality`, `Fastest (GPU)` when hardware encoding qualifies, plus `Already Compact` warning when savings are under 10% or output grows).
- **FR-006**: Users MUST be able to apply chosen options **per file** (storing overrides per queued item, tagging items in the queue list with summary tooltips, updating the `Est. / Output` column immediately, and keeping global inspector controls unchanged) or **one shared setting to all** (updating main inspector controls and clearing per-file overrides).
- **FR-007**: Conversion execution and live queue size estimation MUST honor each queued item's per-file override when present (including container extension and settings validation) and preserve existing global-settings behavior when absent.
- **FR-008**: Cancellation or dialog dismissal during analysis MUST stop active probes immediately, leave existing queue overrides untouched, and delete all temporary sample files deterministically.
- **FR-009**: The new capability MUST preserve backward compatibility with `presets.json`, `settings.json`, public core library APIs, WCAG AA Dark Studio / High Contrast theming, sequential keyboard navigation, UIA3 automation names, and existing security/CLI validation rules.

### Key Entities

- **Analysis Depth Profile**: User-selected breadth/time trade-off (`Quick`, `Balanced`, `Thorough`) controlling which codecs, quality steps, and preprocessing trials run per file.
- **Candidate Option**: Measured configuration pairing encoding parameters (video codec, container, quality/CRF, pixel format, optional downscale/denoise, audio settings) with projected output bytes, savings percentage, compression ratio, perceptual score (`VMAF`/`SSIM`), estimated full duration, and recommendation role.
- **File Analysis Summary**: Per-file outcome bundling source info, candidate options, recommended default option, cross-file shared option contribution, `Already Compact` flag, or skip/error reason.
- **Queue Item Override**: Optional per-file encoding configuration and label stored alongside a queued item without mutating persisted presets or global inspector state.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Users can launch `Smart Analyze` on 1 or more queued videos, test multiple candidate settings on short sample slices, and inspect side-by-side size, quality, and speed trade-offs in `Quick` (~8-12s/file) or `Balanced` (~15-25s/file) mode.
- **SC-002**: Applying per-file selections updates `100%` of targeted queue rows with visible custom tags and projected `Est. / Output` figures immediately, and converting executes each item with its selected settings without modifying global inspector tabs.
- **SC-003**: Applying one shared setting to all updates global inspector controls and clears per-file overrides in a single step, and `Clear Custom` resets per-file overrides cleanly.
- **SC-004**: Canceling mid-analysis leaves `0` orphaned temporary probe directories/files and `0` leftover child `ffmpeg` processes.
- **SC-005**: Clean Release build, existing + new headless Core unit tests, and live desktop UI automation checks pass with `0` warnings and `0` accessibility or layout containment regressions.

## Assumptions

- Built-in `Quick` / `Balanced` / `Thorough` timings assume typical short 1080p consumer clips on multi-core desktop CPUs (`~8-35s/file`); high-resolution 4K clips on older CPUs scale proportionally with slice encode speed.
- Representative 3-file sampling for large batches selects shortest, median, and longest/largest target video files so shared settings account for diverse clip durations and bitrates.
- Per-file overrides remain session-scoped to the current queue (not persisted to `settings.json` / `presets.json`) so existing persistence schemas stay untouched.
