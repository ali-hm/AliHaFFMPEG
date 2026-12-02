# Interface & Behavioral Contracts: Corrupted Media Repair

**Feature**: [spec.md](file:///d:/projects/AliHaFFMPEG/specs/010-corrupted-media-repair/spec.md) | **Date**: 2026-12-02

## 1. `AliHaFFMPEG.Core.MediaRepair` Public Contract

### Diagnosis & Verification
- `Task<RepairDiagnosis> DiagnoseAsync(string ffprobePath, string inputPath, CancellationToken ct = default)`
  - Inspects `inputPath` non-destructively (read-only). Never modifies source bytes.
  - Detects zero-byte / all-zero (`0x00`) files prior to FFmpeg passes -> `RepairFailureKind.UnrecoverableOrNonMedia`.
  - Detects MP4/MOV `moov atom not found` + valid `ftyp`/`mdat` container hints -> `RepairFailureKind.MissingMoovAtom` (`RequiresReferenceClip = true`).
  - Returns explicit `RepairFailureKind.SourceMissingOrUnreadable` if path is invalid, non-local/missing, or inaccessible.
- `RepairDiagnosis ClassifyProbeResult(string inputPath, long fileSizeBytes, bool isAllZeroPayload, IsoBmffScanResult bmffScan, MediaInfo parsedInfo, string probeStderr, int probeExitCode)`
  - Pure deterministic classifier unit-tested against synthetic inputs.
- `Task<RepairVerificationResult> VerifyPlayableAsync(string ffmpegPath, string ffprobePath, string candidatePath, bool expectVideo, bool expectAudio, CancellationToken ct = default)`
  - Verifies non-zero size, `ffprobe` stream presence, and short decode verification (`ffmpeg -v error -i <candidate> -t 3 -f null -`). Returns `IsPlayable = false` if file fails stream detection or fails frame decode.

### CLI Builders (`CultureInfo.InvariantCulture`, `ArgumentList`-safe tokens)
- `string BuildRepairOutputPath(string inputPath, RepairContainer container, string destFolder = null)`
  - Produces unique `<name>_repaired.<ext>` path avoiding collisions (`_repaired_2`, etc.) and never equals `inputPath`.
- `IReadOnlyList<string> BuildTier1Arguments(string inputPath, string stagedOutputPath, RepairContainer container, bool ignoreDts, bool includeSubtitles)`
  - Uses `-y -hide_banner -progress pipe:1 -err_detect ignore_err -fflags +genpts+discardcorrupt` (plus `+igndts` when `ignoreDts = true`), `-i <input>`, `-map 0:v? -map 0:a?` (plus `-map 0:s?` when `includeSubtitles = true`), `-c copy -max_interleave_delta 0 -avoid_negative_ts make_zero` (plus `-movflags +faststart` for MP4/MOV).
- `IReadOnlyList<string> BuildTier2Arguments(string inputPath, string stagedOutputPath, RepairOptions options, string resolvedVideoEncoder, bool hasVideo, bool hasAudio)`
  - Uses `-y -hide_banner -progress pipe:1 -err_detect ignore_err -fflags +genpts+discardcorrupt -ec favor_inter+deblock -i <input>`, clean keyframe video rebuild (`libx264 -preset fast -crf <crf> -pix_fmt yuv420p -g 48` when `hasVideo`), continuous audio resync (`-af aresample=async=1:first_pts=0 -c:a aac -b:a 192k` when `hasAudio`).
- `IReadOnlyList<string> BuildTier3BitstreamExtractArguments(string inputPath, string elementaryOutputPath, string videoCodec)`
  - Maps `h264` -> `-bsf:v h264_mp4toannexb -f h264` and `hevc` -> `-bsf:v hevc_mp4toannexb -f hevc` cleanly.

### Execution & Reference `moov` Recovery
- `Task<RepairResult> RepairAsync(string ffmpegPath, string ffprobePath, string inputPath, RepairOptions options = null, IProgress<RepairProgress> progress = null, Action<Process> registerActiveProcess = null, CancellationToken ct = default)`
  - Escalates `Diagnose -> Tier 1 -> Tier 2 -> Tier 3` automatically when `RequestedTier == RepairTier.Auto`, stopping immediately once a tier produces a verified playable file and promoting staged `.aliha_repair_tmp_*` output to `BuildRepairOutputPath`.
  - Cleans up staged and temporary elementary/audio files in `finally` on completion, error, or cancellation.
- `IsoBmffScanResult ScanIsoBmffStructure(string filePath, int maxBoxes = 100_000)`
  - Bounds-checked ISO BMFF box walker: handles standard 32-bit `size`, `size == 1` 64-bit `largesize`, `size == 0` open-ended `mdat` to EOF, rejects malformed `size < 8`, backward/zero offsets, and `depth > 16`.
- `ReferenceStreamProfile ParseReferenceStreamProfile(string referencePath)`
  - Extracts `avcC` / `hvcC` parameter sets, `NalLengthSize`, width, height, FPS (`mdhd`/`stts`), and optional `mp4a` `esds` config using bounded in-memory box reads (`<= 16 MB` header metadata ceiling).
- `long CarveMdatToAnnexBFile(string brokenFilePath, ReferenceStreamProfile referenceProfile, string outputElementaryPath, CancellationToken ct = default)`
  - Stream-scans `mdat` payload in fixed chunks (`4 MB`), extracts valid length-prefixed/Annex-B H.264/HEVC NAL units with `SPS`/`PPS`/`VPS` injection before IDRs, skips zero-padding spans, and returns written byte count (0 if no valid frames exist).

## 2. WinForms & Accessibility Contracts (`AliHaFFMPEG`)

- **`MainForm`:**
  - Toolbar repair button: `Name = "btnRepairMedia"`, `AccessibleName = "Repair corrupted media"`, opens `RepairMediaForm` pre-seeded with broken/selected queue items.
  - Non-blocking queue alert banner: `pnlRepairAlert` (`lblRepairAlert`, `btnRepairBroken`) visible when `>= 1` queued item has `RepairDiagnosis?.IsRecoverable == true || RequiresReferenceClip` and no conversion is running. Never pops blocking modal dialogs automatically during file drop/enqueue.
- **`RepairMediaForm`:**
  - Modal Dark Studio dialog implementing `WorkbenchTheme`, `SystemInformation.HighContrast` fallback, `AppIcon.Apply(this)`, sequential `TabIndex`, `AcceptButton`/`CancelButton` (`Escape` cancels/closes cleanly), and unique UIA `Name` / `AccessibleName` (`lvRepairFiles`, `cmbRepairTier`, `cmbRepairContainer`, `txtReferenceFile`, `btnBrowseReference`, `txtRepairDestFolder`, `btnBrowseRepairDest`, `btnStartRepair`, `btnOpenRepairedFolder`, `btnCloseRepair`, `prgRepair`, `lblRepairStatus`, `txtRepairLog`).
