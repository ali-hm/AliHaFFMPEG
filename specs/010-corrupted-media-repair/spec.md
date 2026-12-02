# Feature Specification: Corrupted Media Repair and Missing-Index Recovery

**Feature Branch**: `master` (spec directory `specs/010-corrupted-media-repair`)

**Created**: 2026-12-02

**Status**: Draft

**Input**: User request evaluating and adopting an escalating three-tier media repair workflow plus reference-assisted MP4/MOV `moov` atom recovery using Spec Kit.

## Repair Strategy & Escalation Overview

Damaged audio and video files fail for different reasons ranging from truncated container indexes and corrupt packet timestamps to damaged video frames, poisoned secondary tracks, or missing MP4/MOV `moov` header atoms. This feature adds a non-destructive, diagnosis-first media repair workflow that inspects each damaged file, applies escalating recovery tiers while preserving the original file untouched, verifies actual decodability after every tier, and falls back to reference-assisted media payload carving when container headers are absent:

1. **Pre-Repair Diagnosis**: Inspect container headers, stream tables, initial packets, and common failure signatures (for example missing `moov` atom, unreadable audio/subtitle track, broken timestamps/seek table, or zeroed/non-media data) so users know what failed and which tier will run.
2. **Tier 1 - Lossless Container Remux**: Rebuild container index tables, regenerate missing timestamps, skip corrupt packets, and copy healthy streams losslessly (`seconds`, zero quality loss) to a healthy container.
3. **Tier 2 - Tolerant Re-Encode**: When packet or bitstream corruption prevents lossless playback, decode tolerantly past damaged macroblocks, regenerate clean keyframes, and resynchronize drifting audio continuously to timeline timestamps.
4. **Tier 3 - Stream Salvage**: When a damaged secondary track crashes muxing or container framing cannot be remuxed directly, test and isolate healthy tracks independently (for example salvaging intact video while re-encoding or dropping broken audio/subtitles, or extracting raw elementary H.264/HEVC video units and re-wrapping cleanly).
5. **Reference-Guided Missing-Index Recovery (`moov`-less MP4/MOV)**: When interrupted recording leaves media payload data without header metadata (`moov atom not found`), accept a healthy reference recording from the same camera/app/profile, extract stream initialization parameters, carve intact video frames from the broken media payload within strict safety limits, and assemble a playable output file.
6. **Hard Unrecoverable Boundary**: Detect all-zero, non-media, or encrypted payloads early and fail clearly with actionable feedback rather than hanging or emitting misleading `Done` status.

## Clarifications

### Session 2026-12-02

- Q: How should users launch corrupted media repair in AliHaFFMPEG? -> A: Dedicated Repair action (`Repair...`) plus an automatic quick-fix repair prompt when intake probing detects unreadable, corrupt, or missing-`moov` media in the queue, keeping normal `Convert` runs isolated unless repair is chosen.
- Q: How should tier escalation and default output containers behave during repair? -> A: Auto-escalate `Tier 1 -> Tier 2 -> Tier 3` stopping as soon as the earliest tier passes playability verification, defaulting repair output container to `mkv` (with optional user override in repair options) for maximum tolerance of malformed timestamps and mixed streams.
- Q: What scope should pure-C# reference-assisted `moov` recovery cover in v1? -> A: H.264 and HEVC video payload carving via FFmpeg re-wrap plus best-effort ADTS/PCM audio recovery when cleanly frameable without complex interleaved AAC sample tables.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Pre-Repair Damage Diagnosis and Automatic Tiered Escalation (Priority: P1)

Users with broken, unplayable, or truncated recordings run repair on one or more damaged files, receive a clear pre-repair diagnosis of the failure class, and get the fastest lossless recovery that produces a genuinely playable output without risking edits to their original source files.

**Why this priority**: Most interrupted recordings and corrupt downloads have intact video/audio frames trapped behind bad timestamps, missing seek tables, or minor packet errors. Trying fast lossless remux first and only escalating to quality-changing re-encoding or stream salvage after verifying playability saves minutes per file and avoids unnecessary generation loss.

**Independent Test**: Submit representative broken test clips (broken index/PTS MKV/MP4, mid-stream corrupt packet clip, and poisoned-track clip) alongside an untouched source baseline; verify pre-repair diagnosis classifies each failure cleanly, Tier 1 succeeds losslessly on index/timestamp damage, Tier 2/3 activates automatically when Tier 1 fails verification, and every repaired file passes decodability verification while the source file byte hash remains unchanged.

**Acceptance Scenarios**:

1. **Given** a damaged file with valid compressed video/audio streams and broken timestamps, seek index, or truncated container tail, **When** repair executes, **Then** diagnosis detects recoverable stream structure, Tier 1 lossless remux restores seekability and continuous timestamps in a new output file, post-repair verification confirms readable streams and decoded frames, and escalation stops cleanly at Tier 1.
2. **Given** a damaged file where Tier 1 fails or produces an unplayable or empty stream, **When** auto-escalation runs, **Then** the repair workflow advances automatically to Tier 2 (tolerant decode re-encode with audio timeline resync), logs the tier transition clearly, and verifies the resulting output decodes cleanly.
3. **Given** any input selected for repair, **When** repair completes, fails, or is canceled, **Then** the original source file is never overwritten, truncated, or modified in place, and incomplete staging files are cleaned up rather than presented as valid outputs.

---

### User Story 2 - Stream Salvage When a Single Track or Framing Crashes Recovery (Priority: P1)

Users whose videos contain healthy video trapped alongside an unreadable audio or subtitle track, or broken container framing that blocks remuxing and standard re-encoding, still recover usable video (and playable audio where recoverable) through automated track isolation and raw elementary stream extraction.

**Why this priority**: Camera glitches and interrupted muxers frequently corrupt one auxiliary track (subtitle packet or malformed AAC frame) so whole-file muxing fails unless healthy streams are isolated or raw H.264/HEVC bitstreams are extracted and re-wrapped.

**Independent Test**: Create synthetic multi-track clips where a corrupted secondary audio or subtitle stream breaks standard remux and Tier 2, verify Tier 3 isolates healthy tracks (dropping or salvaging broken tracks) or extracts raw Annex-B video and re-wraps it cleanly, and confirm the salvaged output plays without crashing downstream inspection.

**Acceptance Scenarios**:

1. **Given** a file where an auxiliary audio or subtitle track causes remux or full decode failure while the video stream remains intact, **When** Tier 3 stream salvage runs, **Then** healthy tracks are isolated automatically (recovering video and healthy audio separately or dropping unrecoverable auxiliary tracks) and the salvage summary reports which tracks were kept or omitted.
2. **Given** an H.264 or HEVC container whose container-level muxing fails even on individual tracks, **When** Tier 3 raw bitstream salvage runs, **Then** healthy video units are extracted as a raw elementary bitstream and re-wrapped into a clean container with regenerated timestamps.

---

### User Story 3 - Reference-Guided Recovery for MP4/MOV Files Missing Index Metadata (Priority: P2)

Users with MP4 or MOV recordings cut short by battery loss, app crash, or abrupt power off (`moov atom not found`) recover playable video by providing a short healthy reference clip recorded on the same device and settings.

**Why this priority**: Standard media tools cannot open headerless MP4/MOV payloads at all. Reference-guided payload carving turns otherwise lost footage into recoverable video without requiring external third-party utilities.

**Independent Test**: Strip the `moov` header box from a synthetic H.264 and HEVC MP4 clip (leaving `ftyp` and `mdat` payload), supply a matching healthy clip as reference, verify incompatibility rejection when mismatched, verify repaired output opens and decodes frames cleanly when matched, and confirm strict bounds against malformed oversized/cyclic box headers.

**Acceptance Scenarios**:

1. **Given** diagnosis identifies an MP4/MOV file with missing index metadata (`moov atom not found`) and accessible media payload (`mdat`), **When** the user supplies a healthy reference MP4/MOV file, **Then** the system extracts codec configuration, dimensions, and frame rate from the reference file, validates container/payload compatibility, carves intact video frames from the broken media payload, and wraps them into a verified playable video file.
2. **Given** the user supplies a reference file whose codec or format cannot decode the broken payload, or the broken file payload contains no valid video frames (all zeros or incompatible codec), **When** recovery validates the inputs, **Then** recovery aborts safely before writing junk output and clearly explains why reconstruction failed.
3. **Given** a batch contains a missing-`moov` file and no reference clip has been supplied yet, **When** the user triggers repair, **Then** the workflow clearly identifies the missing-header condition and prompts for or accepts a reference clip path without silently claiming repair succeeded.

---

### User Story 4 - Non-Destructive Repair Workflow, Verification Reporting, and Safe Cancellation (Priority: P2)

Users can run repairs interactively, monitor which tier (`Diagnose`, `Tier 1`, `Tier 2`, `Tier 3`, or `Reference Recovery`) is executing, inspect exact recovery warnings (for example omitted corrupt tracks or missing audio on raw bitstream salvage), cancel immediately if desired, and open repaired outputs cleanly.

**Why this priority**: Corrupted media often takes unpredictable paths and can produce partial salvage rather than exact copies; transparent status, explicit loss warnings, and responsive cancellation give users control and confidence.

**Independent Test**: Drive the desktop workflow to diagnose a broken clip, cancel mid-repair safely, complete an automated tiered repair, supply a reference clip for a headerless MP4, verify keyboard navigation and accessible labels across any new controls, and confirm layout containment and persistence across restarts.

**Acceptance Scenarios**:

1. **Given** the user initiates repair from the desktop interface, **When** repair progresses through diagnosis, escalation tiers, and verification, **Then** the queue/status view shows the active tier and outcome clearly (such as repaired losslessly, repaired via re-encode, partially salvaged with omitted tracks, or unrecoverable) and detailed diagnostics appear in the log.
2. **Given** repair is actively running on slow or deeply damaged media, **When** the user cancels or closes the operation, **Then** active worker processes terminate promptly, temporary staging files are removed, and the interrupted item is marked canceled without overwriting existing files.

---

### Edge Cases

- What happens when a file is zero-filled (`0x00` blocks), completely encrypted, random noise, or non-media text renamed to `.mp4`? Diagnosis rejects it promptly without hanging or falsely reporting success.
- What happens when a broken MP4 contains an oversized, zero-size, or backward-looping header box length in container bytes? Parsing enforces strict bounds checks, `size >= header` and file-length ceilings so malformed inputs cannot hang, loop infinitely, or allocate unbounded memory.
- What happens when a broken MP4 appears headerless only because recording was interrupted before closing the final media box (`mdat` box size = `0` meaning until EOF)? Payload scanning handles open-ended `mdat` boxes (`size == 0` and 64-bit extended `largesize`) safely.
- What happens when Tier 1 remux exits with status `0` yet outputs a `0`-byte file or an audio-only / corrupt file with undecodable frames? Post-repair verification catches unplayable or zero-frame output and escalates instead of accepting a broken Tier 1 result.
- What happens when the destination already contains a file with the `_repaired` target name? Standard overwrite rules / unique naming protection prevent accidental silent overwriting.
- What happens when source files reside on network shares or paths containing spaces, Unicode characters, or special characters? All file checks and child tool invocations preserve safe path handling without shell interpolation.
- What happens when repair runs with partial salvage (for example video recovered cleanly without audio)? User-facing status and logs explicitly warn that audio or auxiliary streams could not be recovered.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST provide a dedicated `Repair` capability (UI action plus automatic intake quick-fix prompt when probing detects unreadable or missing-`moov` queued files) that keeps normal `Convert` behavior isolated, preserves every damaged source file untouched, and writes repaired outputs to distinct filenames (defaulting to a `_repaired` suffix).
- **FR-002**: System MUST run an automated pre-repair diagnosis on candidate damaged files before executing repair tiers, classifying at minimum: healthy media, container/timestamp/seek corruption, frame/stream decoder corruption, isolated track failure, missing MP4/MOV `moov` header metadata, and unrecoverable/non-media payloads.
- **FR-003**: System MUST implement Tier 1 lossless container repair that ignores non-fatal packet errors, discards unreadable corrupt packets, regenerates missing timestamps, and copies healthy streams without re-encoding.
- **FR-004**: System MUST verify every candidate repaired output file before marking a repair tier successful, checking non-zero file size, readable media streams, valid video frame/packet decoding where video was expected, and clean audio where present.
- **FR-005**: System MUST support automated escalation from Tier 1 to Tier 2 (tolerant frame decode, clean keyframe reconstruction, and continuous A/V timeline synchronization) when Tier 1 fails or fails playability verification.
- **FR-006**: System MUST support escalation to Tier 3 stream salvage when whole-file Tier 1 and Tier 2 fail, testing individual streams to isolate healthy video/audio when damaged auxiliary tracks break muxing and extracting/re-wrapping raw elementary H.264/HEVC bitstreams when container framing is damaged.
- **FR-007**: System MUST default to auto-escalation (`Tier 1 -> Tier 2 -> Tier 3`, stopping at the earliest verified playable tier) targeting `mkv` for maximum tolerance, while allowing users to explicitly lock a specific tier (`Auto`, `Tier 1 Only`, `Tier 2`, `Tier 3`, `Reference Recovery`) or choose an alternate container (`mkv`, `mp4`, `mov`) in repair options.
- **FR-008**: For MP4/MOV inputs diagnosed with missing `moov` header metadata, System MUST accept a user-selected healthy reference MP4/MOV file, validate box headers and codec initialization parameters safely, carve intact H.264 or HEVC payload units (plus best-effort cleanly frameable ADTS/PCM audio when present) from the broken media payload within strict EOF/memory bounds, and produce a repaired playable output file.
- **FR-009**: System MUST handle truncated, zero-length-extended (`size == 0`), 64-bit extended (`size == 1`), cyclic, or out-of-bounds box headers safely without hangs, crashes, or unbounded memory allocation, rejecting non-local/unsafe executable lookups or malformed paths per existing trust boundaries.
- **FR-010**: System MUST surface clear, accurate repair status outcomes (`Repaired (Lossless)`, `Repaired (Re-encoded)`, `Salvaged (Partial)`, `Needs Reference Clip`, `Unrecoverable`, `Canceled`) that distinguish lossless, re-encoded, partial, and failed results in both UI status text and logs.
- **FR-011**: System MUST allow immediate cancellation (`Stop` / `Cancel`) across every repair stage, cleaning up active child processes and temporary staging/bitstream files cleanly on cancellation or failure.
- **FR-012**: System MUST keep new desktop repair controls accessible by keyboard (`Tab`, `Enter`, `Escape`), expose descriptive screen-reader names/descriptions, respect Dark Studio and OS High Contrast palettes at WCAG AA contrast ratios, and keep settings backward-compatible with existing configuration files.

### Key Entities

- **RepairDiagnosis**: Structured diagnosis of a candidate damaged media file capturing detected condition category, detected header/box clues, recoverable stream hints, whether a reference clip is required, and recommended initial tier.
- **RepairOptions**: User-selected repair behavior including escalation policy (auto-escalate vs single tier), target container preference, optional reference file path for `moov`-less MP4/MOV files, and re-encode quality fallback settings.
- **RepairResult**: Outcome of a repair attempt tracking executed tiers, final winning tier, output file path, verification status, omitted/unrecoverable track notices, and concise user-facing diagnostic summary.
- **ReferenceStreamProfile**: Codec initialization headers (SPS/PPS/VPS, NAL length prefix size, container timescale/frame rate, dimensions) extracted from a healthy reference MP4/MOV clip for `moov`-less payload recovery.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Damaged files with broken seek indexes, truncated tails, or corrupt timestamps recover in under `5` seconds on typical short clips via Tier 1 lossless repair with `100%` stream preservation (`0` video/audio re-encoding).
- **SC-002**: Damaged files that fail Tier 1 verification escalate automatically through Tier 2 and Tier 3 without manual intervention, achieving playable verified output across malformed-packet and poisoned-track scenarios while leaving source files `100%` unchanged.
- **SC-003**: Truncated H.264 and HEVC MP4/MOV recordings missing header index metadata (`moov`) recover playable video when paired with a valid matching reference recording, while mismatched or zero-filled inputs abort cleanly in under `5` seconds with clear guidance.
- **SC-004**: `100%` of malformed header inputs (zero-size, backward-looping, or oversized box claims) complete or abort safely without application crashes or unbounded memory growth, and cancellations clean up temporary staging files cleanly.
- **SC-005**: All new repair controls meet desktop layout containment, keyboard navigation, accessibility metadata, contrast compliance, and live end-to-end verification tests with zero regressions to existing media conversion workflows.

## Assumptions

- Healthy external `ffmpeg` and `ffprobe` binaries are available using the existing discovery/installer mechanisms (`FfmpegLocator` / `FfmpegManager`), with no external third-party repair executables required or bundled.
- Reference-guided MP4/MOV `moov` recovery requires a healthy reference clip recorded with compatible codec settings; heavily fragmented proprietary non-H.264/HEVC codecs without standard NAL framing or overwritten zero/encrypted sectors remain outside guaranteed recovery and fall back cleanly to partial salvage or `Unrecoverable`.
- Standard conversions remain unaffected by default unless the user invokes repair or acts on a detected corrupt-file condition.
