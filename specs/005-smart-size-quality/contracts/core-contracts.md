# Core Contracts: `005-smart-size-quality`

All contracts live in `AliHaFFMPEG.Core` (`net10.0`, UI-free) and preserve backward compatibility with existing signatures (Constitution IV).

## 1. `CommandBuilder` Additions (`AliHaFFMPEG.Core/CommandBuilder.cs`)

- Existing `Build`, `BuildArguments`, `ComputeTargetBitrate`, `Validate`, `SupportsTwoPass`, `SupportsCrf`, `NeedsZeroBitrateForCrf`, `SupportsEncoderPreset`, `NormalizeEncoderPreset`, `NormalizePixelFormat` keep identical signatures and behavior for existing inputs.
- **VP9 Quality Defaults**: When `VideoCodec == "libvpx-vp9"` and re-encoding video, emits `-deadline good`, `-cpu-used <0..5>` (mapped from `EncoderPreset`, defaulting to `2`), and `-row-mt 1` after `-crf` / `-b:v`, omitting any flag already present in `ExtraArgs`. Never emits `-preset` for VP9.
- **NVENC Quality Defaults**: When `VideoCodec` ends with `_nvenc` and re-encoding video, emits `-spatial-aq 1 -rc-lookahead 32` after `-rc vbr -cq N -b:v 0` (or `-b:v`), omitting any flag already present in `ExtraArgs`.
- **Scaling**: When `ScaleHeight` is non-empty and `PreventUpscale == true`, emits `scale=-2:'min(H,ih)':flags=lanczos` (composed after any `-vf` from `ExtraArgs`). When `PreventUpscale == false`, emits legacy `scale=-2:H`.
- **Two-Pass Support**: `SupportsTwoPass` adds `libsvtav1` and `libaom-av1` (`true`).
- **Helper**: `RecommendedCrfRange(string videoCodec)` returns concise range guidance (e.g., `"26-38"` for `libsvtav1`, `"20-28"` for `libx265`, `"18-24"` for `libx264`, `"24-36"` for `libvpx-vp9`) or `null` for copy/lossless/empty.
- **Helper**: `GetDefaultAutoOptimalCrf(string videoCodec)` returns safe preview/fallback CRF (`32` for AV1, `30` for VP9/VP8, `25` for HEVC, `22` for H.264/others).

## 2. `EncoderCatalog` Filter Probe (`AliHaFFMPEG.Core/EncoderCatalog.cs`)

- `DetectFiltersAsync(string ffmpegPath, CancellationToken ct = default) : Task<HashSet<string>>`
  - Executes `ffmpeg -hide_banner -filters` via `ProcessRunner.CaptureStdoutAsync` (15s timeout).
  - `ParseFilterList(string output) : HashSet<string>` extracts filter names deterministically for unit testing (`libvmaf`, `ssim`, `hqdn3d`, etc.).

## 3. `MediaInfoReader` Additions (`AliHaFFMPEG.Core/MediaInfoReader.cs`)

- Probes `format=format_name,duration,bit_rate,size` and `stream=...,r_frame_rate,avg_frame_rate,pix_fmt,color_transfer,channels`.
- `GetMediaInfoAsync` populates `FileSizeBytes` from `format.size` with `new FileInfo(fullPath).Length` fallback when container omits `size`.
- `ParseRationalFps(string text)` parses `"30000/1001"` or `"60"` cleanly with `CultureInfo.InvariantCulture`.
- `FormatFileSize(long bytes)` formats B / KB / MB / GB using `CultureInfo.InvariantCulture`.
- `FormatSavingsSummary(long inputBytes, long outputBytes)` formats `"42.0 MB -> 12.1 MB (71% saved)"` or `"12.0 MB -> 14.5 MB (+21% larger)"`.

## 4. `CompatibilityChecker` Source Analysis (`AliHaFFMPEG.Core/CompatibilityChecker.cs`)

- **Existing contract preserved**: `Validate(ConversionSettings settings, string format) : IList<string>` unchanged.
- **New non-blocking analyzer**: `GetOptimizationHints(ConversionSettings settings, string format, MediaInfo mediaInfo) : IList<string>`
  - Checks: target bitrate/size >= source bitrate/size, TargetSizeMb audio budget > 30% or remaining video < 180 kbps, 8-bit `yuv420p` on 10-bit/HDR source, `AutoOptimal` on non-video/image.

## 5. `QualityOptimizer` Perceptual Search (`AliHaFFMPEG.Core/QualityOptimizer.cs`)

- `ComputeSampleOffsets(double effectiveStartSeconds, double effectiveDurationSeconds) : IReadOnlyList<(double StartSeconds, double DurationSeconds)>`
  - Videos `>= 15s`: up to 3 slices (`2.0s` each at `20%`, `50%`, `80%` inside trimmed range).
  - Videos `< 15s`: 1 centered slice (`min(2.0, duration)` seconds, avoiding `0s` only if duration `>= 4s`).
- `GetSearchBounds(string videoCodec) : (int MinCrf, int MaxCrf)`
  - `libsvtav1` / `libaom-av1`: `(20, 50)`
  - `libvpx-vp9`: `(20, 46)`
  - `libx265` / `hevc_*`: `(18, 36)`
  - `libx264` / `h264_*` / others: `(16, 32)`
- `GetTargetThreshold(QualityTargetLevel level, bool useVmaf) : double`
  - VMAF: `High = 95.0`, `Balanced = 93.0`, `Compact = 90.0`
  - SSIM: `High = 0.985`, `Balanced = 0.975`, `Compact = 0.960`
- `ParseVmafScore(string ffmpegOutput) : double?` (parses `"VMAF score: 97.684308"`)
- `ParseSsimScore(string ffmpegOutput) : double?` (parses `"All:0.999034"` or `"All: 0.999034"`)
- `FindOptimalCrfAsync(string ffmpegPath, ConversionSettings settings, string inputPath, MediaInfo mediaInfo, bool useVmaf, IProgress<string> logProgress, IProgress<(int Step, int TotalSteps, int CandidateCrf)> statusProgress, CancellationToken ct) : Task<OptimalQualityResult>`
  - Creates isolated GUID folder in `Path.GetTempPath()`, cleans inside `finally`.
  - Runs at most `6` binary-search probes; selects highest passing CRF (or tightest tested CRF if none pass, flagging `ExceededSourceBitrate` if projected bitrate >= source bitrate).
