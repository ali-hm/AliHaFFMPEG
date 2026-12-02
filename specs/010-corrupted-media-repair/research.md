# Research & Technical Decisions: Corrupted Media Repair and Missing-Index Recovery

**Feature**: [spec.md](file:///d:/projects/AliHaFFMPEG/specs/010-corrupted-media-repair/spec.md) | **Date**: 2026-12-02

## 1. FFmpeg & FFprobe Diagnostic Behavior (Verified Live)

Probed against the repository's local test `ffmpeg.exe` / `ffprobe.exe` (`ffmpeg version N-126636-g1ef0d9d701-20260918`):

- **Missing `moov` atom signature:** Inspecting an MP4 truncated before its trailing `moov` box via `ffprobe -v error -show_entries format=format_name,duration -show_entries stream=codec_type,codec_name -of json` exits non-zero and writes:
  - `[mov,mp4,m4a,3gp,3g2,mj2 @ ...] moov atom not found`
  - `<path>: Invalid data found when processing input`
- **Available bitstream & sync filters verified live:**
  - `h264_mp4toannexb` (H.264 AVCC-to-Annex-B extraction)
  - `hevc_mp4toannexb` (HEVC HVCC-to-Annex-B extraction)
  - `aresample` (`aresample=async=1:first_pts=0` for continuous audio timestamp alignment across dropped video/audio frames)

## 2. Design Decisions & Rationale

### Decision 1: Cohesive Core Owner (`AliHaFFMPEG.Core/MediaRepair.cs`) Reusing Existing Infrastructure
- **Decision:** Add one cohesive pure-.NET 10 domain class (`MediaRepair`) in `AliHaFFMPEG.Core` rather than expanding `CommandBuilder.cs` (already ~3,680 lines), reusing `MediaInfoReader`, `ProcessRunner.CaptureAsync`, `CommandBuilder`, and `FfmpegLocator`.
- **Rationale:** Satisfies Constitution Principle II (extend existing process/probe/locator owners without parallel process runners or speculative interfaces) while keeping pure diagnosis, argument building, ISO BMFF header parsing, and Annex-B carving 100% unit-testable without WinForms dependencies.
- **Alternatives Considered:** Adding a third-party MP4/repair NuGet package or bundling external `untrunc` GPL/AGPL binaries (rejected by Constitution Principle III).

### Decision 2: Safer Two-Step Tier 1 Lossless Remux Flags & Mandatory Post-Tier Verification
- **Decision:** Default Tier 1 (`ffmpeg -y -hide_banner -progress pipe:1 -err_detect ignore_err -fflags +genpts+discardcorrupt -i <input> -map 0:v? -map 0:a? -map 0:s? -c copy -max_interleave_delta 0 -avoid_negative_ts make_zero`) preserves subtitles and valid DTS first; if Tier 1 fails or fails playability verification, run a second quick copy retry adding `+igndts` (and dropping subtitles if muxing fails) before escalating to lossy Tier 2 re-encoding.
- **Rationale:** Copilot's single `+genpts+igndts` suggestion fixes broken DTS streams cleanly, yet blind `+igndts` can hurt healthy B-frame MP4/MKV DTS ordering, and keeping subtitles `-map 0:s?` preserves user captions unless subtitles actually poison the muxer. Every tier output MUST pass `VerifyPlayableAsync` (non-zero size + `ffprobe` readable streams + short `ffmpeg -v error -t 3 -f null -` frame decode check).
- **Alternatives Considered:** Trusting `ffmpeg` exit code `0` alone (rejected because corrupt packets can yield exit `0` with zero decoded video frames).

### Decision 3: Tier 3 Stream Salvage Split into Track Isolation (3A) and Elementary Bitstream Re-Wrap (3B)
- **Decision:** In Tier 3, probe and isolate individual tracks first (3A: try lossless video copy + tolerant audio re-encode, or lossless video-only copy when audio crashes muxing), and fall back to Annex-B H.264/HEVC elementary bitstream extraction and re-wrap (`3B`, using `-bsf:v h264_mp4toannexb` / `hevc_mp4toannexb` or pure-C# start-code scanning) when container framing fails completely.
- **Rationale:** Copying healthy video + re-encoding damaged audio avoids unnecessary video re-encoding when only an audio track corrupted the muxer. Raw Annex-B extraction recovers otherwise unopenable video containers with explicit warning text when timing/audio cannot be recovered.

### Decision 4: Pure-C# Reference-Guided `moov`-less MP4/MOV Carver (`H.264` / `HEVC` + Best-Effort Audio)
- **Decision:** Parse ISO BMFF top-level and `moov/trak/mdia/minf/stbl/stsd` boxes directly in C# (`BinaryPrimitives.ReadUInt32BigEndian` / `ReadUInt64BigEndian`) with strict bounds/depth limits (`size >= 8`, `size == 0` EOF handling, `size == 1` 64-bit largesize, `depth <= 16`, monotonic forward offset check, streamed buffered I/O). Extract `avcC` (`SPS`/`PPS` + `nalLengthSize`) or `hvcC` (`VPS`/`SPS`/`PPS` + `nalLengthSize`) + FPS (`mdhd`/`stts`) from the healthy reference clip, scan the broken clip's `mdat` payload in fixed buffers to carve valid length-prefixed/Annex-B NAL units into a temporary `.h264`/`.h265` elementary stream (injecting `SPS`/`PPS`/`VPS` before IDRs), check optional cleanly frameable ADTS AAC / uncompressed PCM tracks where unambiguously identifiable, and re-wrap via FFmpeg (`-fflags +genpts -r <fps>`).
- **Rationale:** Handles camera/OBS/screen-recorder crash files (`moov atom not found`) completely offline in zero-dependency .NET 10 BCL without unbounded memory allocations on multi-GB MP4s. Interleaved non-standard AAC without sample tables (`stsz`/`stco`) can easily inject static glitches, so audio is included only when valid frame headers (such as verified ADTS sync) validate cleanly; otherwise the result surfaces an explicit partial-salvage warning.

### Decision 5: Non-Blocking Queue Intake Quick-Fix Alert + Dedicated `RepairMediaForm`
- **Decision:** Expose `&Repair...` in the main workbench toolbar (`tlpToolbar` next to `btnAbout`) and add a non-blocking inline queue quick-fix bar (`pnlRepairAlert` with `lblRepairAlert` + `btnRepairBroken` inside the queue card) that appears when background `ProbeQueueItemAsync` diagnoses corrupted/missing-`moov` queued items. Clicking either opens `RepairMediaForm` (custom Dark Studio dialog matching `SmartAnalysisForm`).
- **Rationale:** Surfaces automatic repair help immediately on broken queue items without triggering unexpected modal `MessageBox` popups during batch drags or existing automated UI tests, and keeps normal `Convert` behavior isolated from repair heuristics.

### Decision 6: Pre-Screening Guard & Trust Boundaries
- **Decision:** Run fast head/mid/tail sampling in `DiagnoseAsync` to detect all-zero payloads (`0x00`) early before invoking heavy FFmpeg passes, write candidate outputs exclusively to staged temp paths (`_repaired` naming with collision suffixes, never modifying source files in place), cancel active `ffmpeg`/`ffprobe` worker processes promptly on Cancel/Close, and enforce `Path.IsPathFullyQualified` on destination and reference paths via `ProcessStartInfo.ArgumentList`.
