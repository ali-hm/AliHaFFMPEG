# S1 Specialist Report: Functional Correctness, FFmpeg/Media Domain, Mathematics & Parsing, Requirements Traceability

**Revision audited:** `15885b83bc28a8669df40d1ecb23b071a6c0c068`
**Auditor role:** S1 (Functional Correctness, FFmpeg/Media Domain, Mathematics & Parsing, Requirements Traceability)
**Date:** 2026-11-28

---

## 1. Files Examined (Read in Full at `15885b8`)

| File | Exact Line Range |
|---|---|
| `AliHaFFMPEG.Core/CommandBuilder.cs` | 1-824 |
| `AliHaFFMPEG.Core/CompatibilityChecker.cs` | 1-167 |
| `AliHaFFMPEG.Core/BuiltInPresets.cs` | 1-276 |
| `AliHaFFMPEG.Core/ContainerCatalog.cs` | 1-70 |
| `AliHaFFMPEG.Core/EncoderCatalog.cs` | 1-248 |
| `AliHaFFMPEG.Core/ConversionSettings.cs` | 1-35 |
| `AliHaFFMPEG.Core/MyPreset.cs` | 1-34 |
| `AliHaFFMPEG.Core/MediaInfoReader.cs` | 1-266 |
| `AliHaFFMPEG.Core/ProgressParser.cs` | 1-67 |
| `AliHaFFMPEG.Core/TimeParser.cs` | 1-94 |
| `AliHaFFMPEG.Core/FfmpegLocator.cs` | 1-48 |
| `README.md` | 1-145 |
| `AliHaFFMPEG/MainForm.cs` (caller inspection) | 1-2163 |
| `AliHaFFMPEG/MainForm.Designer.cs` (control items/bounds) | 1-1148 |
| `AliHaFFMPEG/ConversionItem.cs` (queue DTO) | 1-21 |
| `AliHaFFMPEG.Core/FfmpegArgValidator.cs` (supporting validator) | 1-323 |
| `AliHaFFMPEG.Core/ProcessRunner.cs` (supporting runner) | 1-177 |
| `AliHaFFMPEG.Core.Tests/CommandBuilderTests.cs` | 1-253 |
| `AliHaFFMPEG.Core.Tests/MoreCommandBuilderTests.cs` | 1-164 |
| `AliHaFFMPEG.Core.Tests/CompatibilityAndUpdateTests.cs` | 1-230 |
| `AliHaFFMPEG.Core.Tests/ParserTests.cs` | 1-170 |
| `AliHaFFMPEG.Core.Tests/CatalogTests.cs` | 1-86 |
| `AliHaFFMPEG.Core.Tests/BuiltInPresetsTests.cs` | 1-118 |
| `AliHaFFMPEG.Core.Tests/SecurityValidatorTests.cs` | 1-160 |

---

## 2. Features/Workflows Verified and Commands Executed

All empirical media probes ran in isolated `$env:TEMP` workspaces (cleaned after each run) against:
- `D:\projects\AliHaFFMPEG\AliHaFFMPEG\bin\Debug\net10.0-windows\ffmpeg.exe` (`ffmpeg version N-126636-g1ef0d9d701-20260918`, `libavutil 61.7.100`)
- `D:\projects\AliHaFFMPEG\AliHaFFMPEG\bin\Debug\net10.0-windows\ffprobe.exe`
- `D:\projects\AliHaFFMPEG\AliHaFFMPEG.Core\bin\Release\net10.0\AliHaFFMPEG.Core.dll`

### 2.1 End-to-End Execution of All 18 Built-In Presets

Executed every entry in `BuiltInPresets.All` through `CommandBuilder.BuildArguments` and `ProcessRunner.CaptureAsync` against a 2-second H.264/AAC/SRT MKV input (`vid_sub.mkv`):
- All 18 presets succeeded (`Exit=0`, `Warnings=0`).
- `Fit in 25 MB (target size)` ran 2-pass (`pass: 1` to `NUL` + `pass: 2` to `.mkv`); passlog files were isolated inside the passed `-passlogfile` directory with zero CWD leakage.

### 2.2 Audio-Only, Cover-Art (`attached_pic`), and Still-Image Inputs

Probed `aud.mp3` (MP3 audio only), `aud_cover.mp3` (MP3 + MJPEG `attached_pic` stream), and `still.png` (200x200 PNG):
- `audOnly + [Web / YouTube 1080p (H.264 + AAC)]` -> `Exit=0`
- `audOnly + [Fit in 25 MB (target size)]` (Pass 1) -> `Exit=-22`: `[out#0/null] Output file does not contain any stream`
- `audOnly + [Animated GIF (10 fps, 480px)]` -> `Exit=-22`: `Stream map '' matches no streams.`
- `audOnly + [Extract audio (MP3 320k)]` -> `Exit=0`
- `audOnly + [Extract audio (WAV lossless)]` -> `Exit=0`
- `audCover + [Web / YouTube 1080p (H.264 + AAC)]` -> `Exit=0` (`0:V?` skips `attached_pic`)
- `audCover + [Fit in 25 MB (target size)]` (Pass 1) -> `Exit=-22`: `[out#0/null] Output file does not contain any stream`
- `audCover + [Animated GIF (10 fps, 480px)]` -> `Exit=-22`: `[out#0/gif] Error writing trailer: Invalid argument`
- `still.png -> gif` (same filter graph) -> `Exit=-22`: `[out#0/gif] Error writing trailer: Invalid argument`
- `still.png -> mp4` (`-c:v libx264 -pix_fmt yuv420p`) -> `Exit=0`

`ffprobe` outputs verified through `MediaInfoReader`:
- `audCover`: `audio=mp3` (`64000`), `video=mjpeg` (`disposition.attached_pic=1`) -> `MediaInfoReader` skips `attached_pic` and sets `VideoCodec = null`, `AudioCodec = "mp3"`, `AudioBitrateKbps = 64`.
- `coverPng`: `format={}` (no duration/bitrate), `stream` has `codec_name="png"`, `width=200`, `height=200`, no `duration` -> `DurationSeconds = null`, `AudioBitrateKbps = 0`.
- `silentMp4`: video-only -> `AudioCodec = null`, `AudioBitrateKbps = 0`.

### 2.3 Container / Codec / Subtitle / Pixel Format Matrix

1. **Default codecs (blank `VideoCodec` and `AudioCodec`) across all 17 containers**:
   All 17 containers (`mkv`, `mp4`, `mov`, `webm`, `avi`, `ts`, `mpg`, `flv`, `gif`, `mp3`, `m4a`, `aac`, `wav`, `flac`, `ogg`, `opus`, `wma`) exited `0` from `vid.mkv`.
2. **Container + codec/subtitle probes against `ffmpeg.exe`**:
   - `mkv + mov_text subs` -> `Exit=-40`: `[matroska] Subtitle codec mov_text (94213) is not supported.`
   - `webm + mov_text subs` -> `Exit=-22`: `[out#0/webm] Could not write header`
   - `avi + mov_text subs` -> `Exit=-1163346256`: `[out#0/avi] Not yet implemented in FFmpeg`
   - `flv + mov_text subs` -> `Exit=-1094995529`: `[flv] Subtitle codec 'mov_text' for stream 2 is not compatible with FLV`
   - `ts + mov_text subs` -> `Exit=0`
   - `mpg + mov_text subs` -> `Exit=0`
   - `webm + srt subs copy` -> `Exit=-22`: `[webm] Only VP8 or VP9 or AV1 video and Vorbis or Opus audio and WebVTT subtitles are supported for WebM.`
   - `mp4 + srt subs copy` -> `Exit=-22`: `[mp4] Could not find tag for codec subrip`
   - `mpg + aac` / `mpg + libopus` / `mpg + pcm_s16le` -> `Exit=-22`: `[mpeg] Unsupported audio codec. Must be one of mp1, mp2, mp3, 16-bit pcm_dvd, pcm_s16be, ac3 or dts.`
   - `aac + libmp3lame` / `aac + flac` -> `Exit=-22`: `[out#0/adts] Could not write header`
   - `wma + libopus` / `wma + alac` -> `Exit=-1`: `[out#0/asf] Could not write header: Operation not permitted`
   - `wma + libmp3lame` / `ac3` / `eac3` / `libvorbis` / `flac` / `pcm_s16le` -> `Exit=0`
   - `ogg + aac` / `ogg + libmp3lame` -> `Exit=-22`: `[ogg] Unsupported codec id in stream 0`
   - `m4a + libmp3lame` / `m4a + flac` / `m4a + pcm_s16le` -> `Exit=-22`: `[ipod] Could not find tag for codec ...`
   - `m4a + ac3` -> `Exit=0`
   - `flv + mpeg4` -> `Exit=-22`: `Codec mpeg4 is not supported in the official FLV specification, use vstrict=-1`
   - `flv + ffv1` -> `Exit=-40`: `Video codec ffv1 not compatible with flv`
   - `flv + libx265` / `libvpx-vp9` / `libopus` / `flac` / `ac3` -> `Exit=0` (enhanced FLV)
   - `ts + libvpx-vp9` / `libvorbis` / `flac` / `mpeg4` / `ffv1` / `prores` -> `Exit=0`
   - `avi + eac3` / `libx265` -> `Exit=0`
   - `mp4 + libopus` / `mp4 + libvorbis` / `mp4 + pcm_s16le` / `mp4 + pcm_f32le` / `mp4 + libsvtav1` -> `Exit=0`
   - `opus + libvorbis` -> `Exit=0`
   - `mkv` / `webm` / `ogg` / `opus` + native `opus` encoder -> `Exit=-733130664`: `The encoder 'opus' is experimental but experimental codecs are not enabled, add '-strict -2' if you want to use it.`
   - `mp4 + libx264 -pix_fmt yuv420p10le -profile:v high` -> `Exit=-22`: `x264 [error]: high profile doesn't support a bit depth of 10`
3. **2-pass codecs**: `libx264`, `libx265`, `libvpx-vp9`, `libvpx`, `mpeg4`, `mpeg2video`, `mpeg1video` all passed 2-pass and wrote logs strictly under `-passlogfile`.
4. **7.1 audio**: `aac`, `libmp3lame`, `ac3`, `eac3`, `libopus`, `libvorbis`, `flac`, `alac`, `pcm_s16le` all exited `0` in `.mkv`.
5. **10-bit `yuv420p10le`**: `libx264` (without 8-bit profile), `libx265`, `libvpx-vp9`, `libaom-av1`, `libsvtav1`, `libvpx`, `mpeg4`, `mpeg2video`, `prores`, `ffv1` all exited `0`.
6. **Odd dimensions (`321x241`)**:
   - `libx264` no scale -> `Exit=-542398533`: `width not divisible by 2 (321x241)`
   - `libx264` `scale=-2:481` -> `Exit=-542398533`: `height not divisible by 2 (640x481)`
   - `gif` -> `Exit=0`
7. **Other runtime probes**:
   - `ExtraArgs` with `-i cover.png -map 1:v` after `-c:v libx264` -> `Exit=-22`: `Option map (set input stream mapping) cannot be applied to input url ...`
   - `-c:v copy -vf yadif` -> `Exit=-22`: `Filtering and streamcopy cannot be used together.`
   - `ffprobe -dashin.mkv` -> `Exit=1`: `Missing argument for option 'dashin.mkv'`
   - `ffmpeg -i -dashin.mkv -c copy -dashout.mkv` -> `Exit=-1414549496`: `Unrecognized option 'dashout.mkv'`
   - `-ss 1 -i vid.mkv -t 0 -c:v libx264 tiny_t.mp4` -> `Exit=0`, `duration=N/A` (empty output)
   - `-i pts_offset.ts -to 2` (`start_time=101.377`) -> `Exit=0`, `out_dur=2.000000`
   - `-ss 1 -i vid.mkv -t 2 -c:v copy -c:a copy` -> `Exit=0`, `out_dur=3.160000` (keyframe seek alignment)
   - `VFR -> -r 30 -progress pipe:1` -> `Exit=0`, `out_time_us=2866667`, `progress=end`
   - `EncoderCatalog.DetectAvailable` on `ffmpeg.exe`: 235 encoders (`libx264=True`, `libopus=True`, `opus=True`, `wmav2=True`), working HW encoders on this host: `[]`.
8. **Locale probes (`tr-TR`, `de-DE`, `ar-SA`, `sv-SE`)**: `CommandBuilder.Build`, `TimeParser.FormatSeconds`, `TimeParser.FormatDuration`, `ProgressParser.Parse`, `MediaInfoReader` all produced invariant outputs with zero comma-decimal corruption on ffmpeg CLI flags.

---

## 3. Findings

### S1-001 (Confirmed Defect - High)
**Title:** Audio-only and cover-art-only inputs fail in Pass 1 under Target Size (2-pass) mode

**File:line:** `AliHaFFMPEG/MainForm.cs:1363-1384`, `AliHaFFMPEG.Core/CommandBuilder.cs:368-375,460-482`

**Root cause:** `MainForm.btnConvert_Click` enables 2-pass encoding whenever `settings.QualityMode == QualityMode.TargetSizeMb`, output format is not audio-only/GIF, `CommandBuilder.SupportsTwoPass(settings.VideoCodec)` is true, and `ComputeTargetBitrate(...)` returns a value (`MainForm.cs:1363-1384`). `MainForm` probes the input via `MediaInfoReader.GetMediaInfoAsync` (`MainForm.cs:1347-1356`) but discards `probe.VideoCodec` and never checks whether the input actually contains a non-attached-pic video stream. `CommandBuilder` maps `0:V?` (optional non-attached video) and in Pass 1 appends `-an -sn -f null NUL` (`CommandBuilder.cs:369,473-481`). When the input is audio-only (e.g. `.mp3`, `.wav`) or audio + cover art (`attached_pic`), Pass 1 maps zero streams and FFmpeg aborts.

**Empirical reproduction / evidence:**
- Ran `Fit in 25 MB (target size)` (`libx264`, `TargetSizeMb=25`, `Format=mkv`) via `CommandBuilder.BuildArguments(..., pass: 1, ...)` against `aud.mp3` and `aud_cover.mp3`:
  `audOnly + [Fit in 25 MB (target size)] => Exit=-22 Err=[out#0/null] Output file does not contain any stream`
  `audCover + [Fit in 25 MB (target size)] => Exit=-22 Err=[out#0/null] Output file does not contain any stream`

**Proposed fix:** Record `bool HasVideoStream` (or store `VideoCodec`) on `QueueItem` during probing in `MainForm.cs:1347-1356`. When `HasVideoStream == false` (audio-only / cover-art-only input), skip 2-pass (`useTwoPass = false`), do not emit `-b:v` target bitrate in `CommandBuilder`, or emit a clear compatibility/preflight error if video re-encoding into a video container was explicitly configured.

**Regression risk:** Low. Single-pass audio transcoding (`Exit=0` in our probe for `audOnly` / `audCover` with `Web / YouTube 1080p`) already succeeds when `-pass 1 -an -sn` is not run.

---

### S1-002 (Confirmed Defect - High)
**Title:** `ExtraArgs` containing a second `-i` input always fails at runtime due to argument placement

**File:line:** `AliHaFFMPEG.Core/CommandBuilder.cs:368-524` (cf. `AliHaFFMPEG.Core.Tests/SecurityValidatorTests.cs:26`)

**Root cause:** `CommandBuilder.BuildArguments` emits `-map` flags (`368-375`) and all output encoder/filter options (`-c:v`, `-crf`, `-preset`, `-pix_fmt`, `-vf`, `-c:a`, `-movflags`) before appending `extraTokens` at lines `475` (Pass 1) and `524` (Pass 2 / single-pass). `SecurityValidatorTests.cs:26` explicitly treats `"-i overlay.png -map 1:v"` as a supported `ExtraArgs` use case (`// second input for advanced graphs`). However, placing `-i overlay.png` after `-map 0:V? -c:v libx264 ...` causes FFmpeg to interpret earlier output options (`-map`, `-c:v`, etc.) as input options for `overlay.png`, which FFmpeg rejects immediately.

**Empirical reproduction / evidence:**
`ffmpeg -y -loglevel error -i vid.mkv -map 0:V? -map 0:a? -c:v libx264 -i cover.png -map 1:v extra_in.mkv`
`=> Exit=-22 Err=Option map (set input stream mapping) cannot be applied to input url ... -- you are trying to apply an input option to an output file or vice versa. Move this option before the file it belongs to.`

**Proposed fix:** Either (a) split leading `-i <file>` pairs (and their immediately preceding input options) out of `extraTokens` and emit them immediately after the primary `-i inputPath` before `-map` / output options, or (b) document and reject `-i` in `ExtraArgs` if multi-input graphs are intentionally out of scope (requires updating `SecurityValidatorTests.cs:26`).

**Regression risk:** Low if isolated to tokens containing `-i` in `extraTokens`; must verify `Pass 1` handling and `FormatCommandLine` display quoting.

---

### S1-003 (Confirmed Defect - High)
**Title:** Native `opus` encoder fallback advertised by `EncoderCatalog` always crashes FFmpeg without `-strict -2`

**File:line:** `AliHaFFMPEG.Core/EncoderCatalog.cs:51-52,108-117`, `AliHaFFMPEG.Core/CompatibilityChecker.cs:15`, `AliHaFFMPEG.Core/CommandBuilder.cs:487-492`

**Root cause:** `EncoderCatalog.AvailableAudioEncoders` falls back to `NativeOpusFallback` (`"opus"`) when an FFmpeg build lacks `libopus`, and `CompatibilityChecker` treats `"opus"` as valid in `OpusLike` (`CompatibilityChecker.cs:15`). In FFmpeg (including N-126636), the native `opus` encoder is marked experimental and refuses to initialize unless `-strict -2` (or `-strict experimental`) is passed. `CommandBuilder` emits `-c:a opus` without `-strict -2`.

**Empirical reproduction / evidence:**
- `mkv + opus (native) => Exit=-733130664 [opus] The encoder 'opus' is experimental but experimental codecs are not enabled, add '-strict -2' if you want to use it.`
- `webm + opus (native) => Exit=-733130664` (same error)
- `ogg + opus (native) => Exit=-733130664` (same error)
- `opus + opus (native) => Exit=-733130664` (same error)

**Proposed fix:** Emit `"-strict", "-2"` in `CommandBuilder.BuildArguments` when `string.Equals(audioCodec, "opus", StringComparison.OrdinalIgnoreCase)` (and pass it unless user already supplied `-strict` in `ExtraArgs`), or warn in `CompatibilityChecker` if native `opus` is used without `-strict -2`.

**Regression risk:** Low. `-strict -2` only affects experimental codecs (`opus` here) when `audioCodec == "opus"`.

---

### S1-004 (Confirmed Defect - High)
**Title:** Animated GIF conversion fails on audio-only, cover-art-only, and still-image inputs

**File:line:** `AliHaFFMPEG.Core/CommandBuilder.cs:361-365,451-458`, `AliHaFFMPEG/MainForm.cs:1363-1384`

**Root cause:** For `Format == "gif"`, `CommandBuilder` unconditionally emits `-map 0:v:0` (not optional `?`, and lowercase `v` rather than `V`), followed by `-vf fps=10,scale=-2:{scaleHeight}:flags=lanczos,split[a][b];[a]palettegen[p];[b][p]paletteuse -an -loop 0`.
1. On audio-only inputs (`aud.mp3`), `0:v:0` matches no stream and FFmpeg fails.
2. On audio files with embedded cover art (`aud_cover.mp3` with `attached_pic`), `0:v:0` selects the single-frame `attached_pic` stream, and the GIF muxer fails when writing the trailer.
3. On a single still image (`still.png`), `fps=10` + palette filtergraph produces a 1-frame stream whose trailer fails in `out#0/gif`.

**Empirical reproduction / evidence:**
- `audOnly -> gif => Exit=-22 Err=Stream map '' matches no streams.`
- `audCover -> gif => Exit=-22 Err=[out#0/gif] Error writing trailer: Invalid argument`
- `still.png -> gif => Exit=-22 Err=[out#0/gif] Error writing trailer: Invalid argument`

**Proposed fix:** In `MainForm.btnConvert_Click`, preflight `probe.VideoCodec` before GIF conversion so audio-only / cover-art-only files fail fast with a clear message (`"Selected file has no video stream for GIF output."`). For single-frame/still images (if supported), investigate `loop` / `eof_action` or document that GIF output requires multi-frame video inputs.

**Regression risk:** Low. Video-to-GIF conversions remain unchanged (`vid.mkv -> gif` and `odd.y4m -> gif` exited `0`).

---

### S1-005 (Confirmed Defect - High)
**Title:** `ProgressParser.Parse` accepts `Infinity` for `out_time_us`, `out_time_ms`, and `speed`

**File:line:** `AliHaFFMPEG.Core/ProgressParser.cs:35-61`, `AliHaFFMPEG/MainForm.cs:1895-1902`

**Root cause:** `ProgressParser.Parse` parses `out_time_us`, `out_time_ms`, and `speed` with `double.TryParse(..., NumberStyles.Float, CultureInfo.InvariantCulture, out var ...)` and checks only `> 0`, omitting `double.IsFinite(...)` (unlike `TimeParser.ParseTimeString` and `MediaInfoReader.GetPositiveDouble`). Because `double.PositiveInfinity > 0` is `true`, `"out_time_us=Infinity"` sets `OutputSeconds = +Infinity` (`Updated = true`) and `"speed=Infinityx"` sets `Speed = +Infinity` (`Updated = true`). In `MainForm.UpdateProgressUi`, `+Infinity` drives `progressBar1.Value` to `100` prematurely and formats speed as `∞x`.

**Empirical reproduction / evidence:**
- `ProgressParser.Parse("out_time_us=Infinity")` -> `Updated=True, OutputSeconds=+Infinity`
- `ProgressParser.Parse("speed=Infinityx")` -> `Updated=True, Speed=+Infinity`

**Proposed fix:** Add `double.IsFinite(micro)` and `double.IsFinite(speed)` checks in `ProgressParser.cs:38-40,55-56`.

**Regression risk:** Very low. Valid FFmpeg progress numbers are finite.

---

### S1-006 (Confirmed Defect - High)
**Title:** `ComputeTargetBitrate` saturates/overflows `int` to `2147483647k`, and `TimeParser.FormatSeconds` truncates sub-0.5ms trim spans to `-t 0`

**File:line:** `AliHaFFMPEG.Core/CommandBuilder.cs:338-340,766-769,788-822`, `AliHaFFMPEG.Core/TimeParser.cs:78-81`

**Root cause:** Two numeric boundary defects:
1. `CommandBuilder.ComputeTargetBitrate` computes `double totalKbps = s.TargetSizeMb.Value * 8192.0 / effectiveDuration.Value` and casts `(int)Math.Max(64, Math.Round(totalKbps - audioKbps))` (`CommandBuilder.cs:821`). For large `TargetSizeMb` and very short trimmed `effectiveDuration` (e.g. `5000 MB` over `0.001 s` = `40,959,999,872`), the double exceeds `int.MaxValue` and saturates to `2147483647`, emitting `-b:v 2147483647k` (> 2.1 Tbps).
2. `CommandBuilder.Validate` allows any `TrimEndSeconds > TrimStartSeconds` (`CommandBuilder.cs:766-769`). `TimeParser.FormatSeconds` uses `"0.###"` (`TimeParser.cs:80`). A valid trim such as `1.0` to `1.0004` (`0.0004 s`) formats to `"0"`, emitting `-ss 1 -i "in.mp4" -t 0`, which causes FFmpeg to exit `0` with an empty/frame-less file (`duration=N/A`). Similarly, `TrimStartSeconds = 0.0004` emits `-ss 0`.

**Empirical reproduction / evidence:**
- `ComputeTargetBitrate(5000MB, 0.001s) = 2147483647` (`double` before cast `40959999872`, overflows `Int32.MaxValue`)
- `CommandBuilder.Build(TrimStart=1.0, TrimEnd=1.0004) => -ss 1 -i "in.mp4" -t 0 ...`
- `ffmpeg -y -loglevel error -ss 1 -i vid.mkv -t 0 -c:v libx264 tiny_t.mp4 => Exit=0` and `ffprobe` returns `duration=N/A`

**Proposed fix:**
1. In `ComputeTargetBitrate`, clamp the upper bound safely (e.g. `Math.Clamp(Math.Round(totalKbps - audioKbps), 64.0, 1_000_000.0)` or `int.MaxValue` if intentional, though > 1 Gbps is unrealistic) or use `long` / return `null` on extreme ratios.
2. Change `TimeParser.FormatSeconds` to `"0.######"` (microsecond precision) AND enforce a sensible minimum span (e.g. `>= 0.001` or `>= 1e-6`) in `CommandBuilder.Validate` so `-t 0` can never be emitted.

**Regression risk:** Low. Existing tests assert millisecond or integer outputs (`"1.5"`, `"90"`), which remain identical under `"0.######"`.

---

### S1-007 (Confirmed Defect - High)
**Title:** `CompatibilityChecker.Validate` misses multiple fatal container/subtitle/audio/profile incompatibilities

**File:line:** `AliHaFFMPEG.Core/CompatibilityChecker.cs:18-160`

**Root cause:** `CompatibilityChecker` omits checks for several combinations that fail hard in `ffmpeg.exe` and are directly selectable in the UI dropdowns:
1. **`Subtitles = "mov_text"` outside `mp4`/`mov`/`ts`**: `CompatibilityChecker.cs:99-102` warns on `copy` inside `mp4`/`mov`, but never warns when `mov_text` (e.g. after switching format away from the `Web / YouTube 1080p` preset) is used in `mkv`, `webm`, `avi`, or `flv`. All four fail.
2. **`Subtitles = "copy"` in `webm`**: `CompatibilityChecker.cs:71-82` checks video and audio for `webm`, but ignores subtitles; copying SRT/ASS subtitles into WebM fails.
3. **`mpg` audio codecs**: `CompatibilityChecker.cs:113-116` checks `mpg` video (`mpeg2video`/`mpeg1video`) only. `aac`, `libopus`, `libvorbis`, `flac`, `alac`, and `pcm_s16le` all fail in `mpg`.
4. **`aac` (ADTS) container**: No check exists in `CompatibilityChecker.cs`. Selecting `libmp3lame`, `flac`, `ac3`, `libopus`, `pcm_s16le`, etc. fails in `aac`.
5. **`wma` container**: No check exists in `CompatibilityChecker.cs`, and `EncoderCatalog.PreferredAudio` offers no `wmav2`/`wmav1` option. Selecting `libopus` or `alac` in `wma` fails (`Operation not permitted`).
6. **`flv` container**: No check exists in `CompatibilityChecker.cs`. `flv + mpeg4` fails (`not supported in the official FLV specification`).
7. **`libx264` 8-bit profiles (`baseline`/`main`/`high`) + `yuv420p10le`**: `CompatibilityChecker.cs` does not cross-check `Profile` vs `PixFormat`. FFmpeg fails with `high profile doesn't support a bit depth of 10`.

**Empirical reproduction / evidence:**
- `mkv + mov_text => Exit=-40` (`Subtitle codec mov_text (94213) is not supported.`)
- `webm + mov_text => Exit=-22`; `avi + mov_text => Exit=-1163346256`; `flv + mov_text => Exit=-1094995529`
- `webm + srt copy => Exit=-22`
- `mpg + aac => Exit=-22`; `mpg + libopus => Exit=-22`; `mpg + pcm_s16le => Exit=-22`
- `aac + libmp3lame => Exit=-22`; `aac + flac => Exit=-22`
- `wma + libopus => Exit=-1`; `wma + alac => Exit=-1`
- `flv + mpeg4 => Exit=-22`
- `mp4 + libx264 -pix_fmt yuv420p10le -profile:v high => Exit=-22`
`CompatibilityChecker.Validate` returned `0` warnings for every one of these combinations.

**Proposed fix:** Add rules for:
- `mov_text` outside `mp4`/`mov`/`ts`
- `webm` with `Subtitles == "copy"` (warn that WebM only accepts WebVTT)
- `mpg` audio allowlist (`mp2`, `libmp3lame`/`mp3`, `ac3`, `dts`)
- `aac` container allowlist (`AacLike`)
- `wma` warning for known incompatible codecs (`alac`, `OpusLike`) and consider adding `wmav2` to `PreferredAudio` (or documenting blank audio codec for WMA)
- `flv` warning for `mpeg4` (and `ffv1`, already warned by generic `ffv1` rule)
- `libx264` with `PixFormat` containing `10` when `Profile` is `baseline`, `main`, or `high`.

**Regression risk:** Low. Warnings are advisory only and existing passing tests (`CompatibilityAndUpdateTests.cs`) are unaffected.

---

### S1-008 (Confirmed Defect - Medium)
**Title:** `MainForm.CapturePreset` rounds `TargetSizeMb` to 1 decimal place (`"0.#"`), corrupting sub-0.05 MB values to `"0"` and losing precision on save

**File:line:** `AliHaFFMPEG/MainForm.cs:544-547,825-830`

**Root cause:** `MainForm.CapturePreset` writes:
```csharp
_currentPreset.TargetSizeMb = targetSize.HasValue
    ? targetSize.Value.ToString("0.#", CultureInfo.InvariantCulture)
    : null;
```
1. Entering `1.25` MB and saving a preset persists `"1.2"`, silently changing the target size.
2. Entering `0.04` MB (valid positive value per `ParseNullableDouble`, e.g. for a short clip or small audio/video test) formats as `"0"`. When that saved preset is later loaded, `BuildSettings()` parses `"0"` via `ParseNullableDouble` (`value > 0` check at `MainForm.cs:828`), gets `null`, and throws `ArgumentException("Target Size (MB) must be a positive number.")`.

**Empirical reproduction / evidence:**
`(0.04).ToString("0.#", CultureInfo.InvariantCulture)` evaluates to `"0"`, and `ParseNullableDouble("0")` returns `null`.

**Proposed fix:** Format `TargetSizeMb` with `"0.####"` or `"G17"` (or preserve `targetSizeText` when valid) so positive decimals round-trip accurately without rounding to `"0"`.

**Regression risk:** Very low.

---

### S1-009 (Confirmed Defect - Medium)
**Title:** Saved presets or pending codecs absent from `PreferredVideo`/`PreferredAudio` or missing on the current GPU are silently dropped

**File:line:** `AliHaFFMPEG/MainForm.cs:233-250,491-499,745`

**Root cause:** `ApplyPreset` calls `SelectCombo(cmbVideoCodec, preset.VideoCodec)` (`MainForm.cs:491`) and stores `_pendingVideoCodec` only while `RefreshEncodersAsync` is detecting. Once detection completes, `ApplyCodecAndContainerLists(..., detecting: false)` clears `_pendingVideoCodec = null` and `_pendingAudioCodec = null` (`MainForm.cs:243-247`). If a user's `presets.json` specifies an encoder not in `EncoderCatalog.PreferredVideo`/`PreferredAudio` (e.g. `mpeg1video`, `libxvid`, `wmav2`, `libfdk_aac`) or a hardware encoder unavailable on the machine (`h264_nvenc` on a CPU-only machine), `cmbVideoCodec.SelectedIndex` becomes `-1`. `ComboValue(cmbVideoCodec)` (`MainForm.cs:815-818`) returns `null`, silently erasing `-c:v` / `-c:a` and reverting to container defaults without any warning.

**Empirical reproduction / evidence:** Code trace across `MainForm.cs:233-250`, `491-499`, and `815-818`; verified on this machine where `ProbeWorkingHardwareEncodersAsync` returns `[]` so any saved `h264_nvenc` preset drops to `SelectedIndex = -1` (`VideoCodec = null`).

**Proposed fix:** If a preset specifies a non-empty codec not found in the combo box after `detecting == false`, either add it temporarily (or display a warning in `lblWarnings` / `lblPresetInfo`) instead of silently dropping it.

**Regression risk:** Low.

---

### S1-010 (Confirmed Defect - Medium)
**Title:** `RunTwoPassAsync` misreports `ArgumentException` validation errors as `"ffmpeg exited with code -1"`, and `UpdateMediaInfoAsync` retains stale duration/bitrate while probing

**File:line:** `AliHaFFMPEG/MainForm.cs:1130-1147,1417-1431,1526-1548`

**Root cause:**
1. In single-pass mode (`MainForm.cs:1395-1406`), `CommandBuilder.BuildArguments` throwing `ArgumentException` (e.g. `TrimEndSeconds > item.TotalSeconds` discovered after per-file `ffprobe` in batch or newly queued conversion) shows `"Invalid setting for <file>..."`. In `RunTwoPassAsync` (`MainForm.cs:1544-1548`), the same `ArgumentException` sets `item.Error = ex.Message` and returns `-1`, falling into the generic `exitCode != 0` branch (`MainForm.cs:1417-1431`) which pops up `"ffmpeg exited with code -1"` even though `ffmpeg.exe` never ran.
2. In `UpdateMediaInfoAsync` (`MainForm.cs:1130-1147`), when `path` exists, `_totalDurationSeconds` and `_sourceAudioBitrateKbps` are NOT cleared before `await MediaInfoReader.GetMediaInfoAsync(...)`. While probing is in flight, any `BuildParams()` call triggered by settings changes uses the previous file's duration and audio bitrate for `TargetSizeMb` and trim validation.

**Empirical reproduction / evidence:** Verified by direct code inspection of `MainForm.cs:1130-1147,1417-1431,1526-1548`.

**Proposed fix:** Clear `_totalDurationSeconds = null; _sourceAudioBitrateKbps = null;` immediately at `MainForm.cs:1145` when starting a new probe, and distinguish preflight `ArgumentException` from non-zero `ffmpeg` exit in `RunTwoPassAsync` / `btnConvert_Click`.

**Regression risk:** Very low.

---

### S1-011 (Confirmed Defect - Medium)
**Title:** Relative paths starting with `-` break `ffprobe` and `ffmpeg` output argument parsing

**File:line:** `AliHaFFMPEG.Core/MediaInfoReader.cs:31,47,76`, `AliHaFFMPEG.Core/CommandBuilder.cs:529`

**Root cause:** Both `MediaInfoReader` (passing `inputFile` directly at the end of `ffprobe` arguments) and `CommandBuilder.BuildArguments` (passing `outputPath` directly at the end of `ffmpeg` arguments) omit a `./` prefix or `file:` protocol prefix when a relative path begins with `-`. Both `ffprobe` and `ffmpeg` parse a leading `-` as an option flag.

**Empirical reproduction / evidence:**
- `ffprobe -v error -show_entries format=duration -of default=nw=1:nk=1 -dashin.mkv => Exit=1 Err=Missing argument for option 'dashin.mkv'`
- `ffmpeg -y -loglevel error -i -dashin.mkv -c copy -dashout.mkv => Exit=-1414549496 Err=Unrecognized option 'dashout.mkv'`

(Note: In `MainForm.ComputeOutputPath`, empty `DestFolder` with relative `-dashin.mkv` produces `".\\-dashin_conv.mkv"`, which avoids the crash in the UI's default path builder, but `CommandBuilder.BuildArguments` and `MediaInfoReader` remain vulnerable when called directly or when `txtFilePath` is `-dashin.mkv`.)

**Proposed fix:** Prefix bare relative paths starting with `-` with `".\\"` (on Windows) / `"./"` or `"file:"` before passing to `ffprobe` or `ffmpeg` output position.

**Regression risk:** Low, though unit tests passing `"out.mkv"` are unaffected since those do not start with `-`.

---

### S1-012 (Confirmed Defect - Medium)
**Title:** `ExtraArgs` containing `-vf` alongside `VideoCodec = "copy"`, or `-filter_complex` alongside `ScaleHeight`, causes FFmpeg failure

**File:line:** `AliHaFFMPEG.Core/CommandBuilder.cs:296-317,432-440`

**Root cause:** `builderOwnsVf` is `false` when `isCopyVideo` is `true` (`CommandBuilder.cs:296`). Consequently, if `VideoCodec = "copy"` and `ExtraArgs = "-vf yadif"`, `CommandBuilder` emits both `-c:v copy` and `-vf yadif`. Similarly, if `ScaleHeight` is set (emitting `-vf scale=-2:...`) and `ExtraArgs` contains `-filter_complex ...`, FFmpeg rejects using both `-vf` and `-filter_complex`.

**Empirical reproduction / evidence:**
`ffmpeg -y -loglevel error -i vid.mkv -c:v copy -vf yadif cpvf.mkv => Exit=-22 Err=[vost#0:0/copy] Filtergraph 'yadif' was specified, but codec copy was selected. Filtering and streamcopy cannot be used together.`

**Proposed fix:** Warn in `CompatibilityChecker.Validate` when `isCopyVideo` is paired with `-vf` / `-filter:v` / `-filter_complex` in `ExtraArgs`, or when `ScaleHeight` is paired with `-filter_complex` in `ExtraArgs`.

**Regression risk:** Low.

---

### S1-013 (Confirmed Defect - Medium)
**Title:** `CommandBuilder.Validate` omits bounds checks for `Crf` and evenness check for `ScaleHeight`; `FormatDisplayArg` leaves shell metacharacters unquoted in copied commands

**File:line:** `AliHaFFMPEG.Core/CommandBuilder.cs:559-567,730-780`, `AliHaFFMPEG.Core/FfmpegArgValidator.cs:221-232`, `AliHaFFMPEG/MainForm.cs:1959`

**Root cause:**
1. `CommandBuilder.Validate` does not validate `s.Crf` bounds. Passing `Crf = -5` succeeds in `Validate` and emits `-crf -5`, which fails at runtime in `libx264` (`Exit=-34`).
2. `FfmpegArgValidator.RequireSafeScaleHeight` permits any 1-to-5-digit positive integer (`^\d{1,5}$`), including odd heights such as `"481"`. `scale=-2:481` produces odd vertical resolution (`640x481`), which `libx264` (`yuv420p`) rejects.
3. `CommandBuilder.FormatDisplayArg` only quotes tokens containing `' '`, `'\t'`, `'"'`, `';'`, `'['`, `']'`. Values containing `&`, `|`, `<`, `>`, `(`, `)`, `^`, `'`, `$` (e.g. `-metadata title=A&B` or paths with `&`/`(` in PowerShell/cmd) are copied unquoted by `MainForm.btnCopyCommand_Click` (`"ffmpeg " + txtCommandLine.Text`), breaking shell execution when pasted.

**Empirical reproduction / evidence:**
- `Validate` with `Crf=-5` passed; `ffmpeg -i vid.mkv -c:v libx264 -crf -5 negcrf.mp4 => Exit=-34` (`Value -5.000000 for parameter 'crf' out of range`)
- `ffmpeg -i odd.y4m -c:v libx264 -pix_fmt yuv420p -vf scale=-2:481 odd2.mp4 => Exit=-542398533` (`height not divisible by 2 (640x481)`)

**Proposed fix:**
1. Validate `s.Crf` in `CommandBuilder.Validate` (e.g. `0..63`, covering x264/x265 `0..51` and VP9/AV1 `0..63`).
2. Reject or warn on odd `ScaleHeight` (or use `scale=-2:trunc(H/2)*2`).
3. Expand `FormatDisplayArg`'s `needsQuote` character set to include `&`, `|`, `<`, `>`, `(`, `)`, `^`, `'`, `%`, `$` (keep `=` and `,` unquoted so existing command-preview tests remain exact).

**Regression risk:** Low; existing tests do not pass `&`/`|`/etc. in unquoted assertions.

---

### S1-014 (Confirmed Defect - Low)
**Title:** `CompatibilityChecker.Validate` emits false-positive warnings for valid `opus + libvorbis` and `mp4 + libopus/libvorbis` combinations

**File:line:** `AliHaFFMPEG.Core/CompatibilityChecker.cs:94-97,143-146`

**Root cause:**
1. Line `143` warns `"The opus container only accepts the opus codec."` for any non-Opus audio codec in `.opus`, yet `opus + libvorbis` succeeds (`Exit=0`, Ogg encapsulation).
2. Line `94` warns `"'{audio}' in mp4 is often unsupported - use aac, ac3, alac or mp3."` for `libopus` and `libvorbis` in `.mp4`, though modern FFmpeg muxes both cleanly (`Exit=0`, standardized `Opus` in ISOBMFF).
3. Similarly, `CompatibilityChecker.cs:123` omits `ac3` for `m4a` (`m4a + ac3 => Exit=0`), and `CompatibilityChecker.cs:105` allows `eac3` in `avi` (`Exit=0`) without warning (already accurate).

**Empirical reproduction / evidence:**
- `opus + libvorbis => Exit=0`
- `mp4 + libopus => Exit=0`
- `mp4 + libvorbis => Exit=0`
- `m4a + ac3 => Exit=0`

**Proposed fix:** Keep legacy player warnings phrased accurately (e.g., clarify legacy player support vs muxer failure) or add `libopus`/`libvorbis` to MP4 and `ac3` to M4A if targeting modern playback.

**Regression risk:** Low; check `CompatibilityAndUpdateTests.cs` assertions before changing warning wording.

---

### S1-015 (Confirmed Defect - Low)
**Title:** `TimeParser.FormatDuration` overflows `(long)` for extreme finite doubles, `MediaInfoReader` accepts unphysical `1e30` durations, and `ParseMediaInfoJson("{}")` returns non-null

**File:line:** `AliHaFFMPEG.Core/TimeParser.cs:84-92`, `AliHaFFMPEG.Core/MediaInfoReader.cs:55-65,90-170,221-237`

**Root cause:**
1. `TimeParser.FormatDuration` computes `(long)Math.Floor(clamped)`. For `1e20` or `double.MaxValue` (`double.IsFinite` is true), the cast overflows `Int64`, producing `"2562047788015215:30:07"`.
2. `MediaInfoReader.ParseDurationOutput` and `GetPositiveDouble` accept `1e30` (`double.IsFinite(1e30) && 1e30 > 0`).
3. `MediaInfoReader.ParseMediaInfoJson("{}")` (which `ffprobe` emits when failing on missing/corrupt streams) returns a non-null empty `MediaInfo` object instead of `null`, and `GetMediaInfoAsync` (`MediaInfoReader.cs:87`) never checks `result.ExitCode != 0`.

**Empirical reproduction / evidence:**
- `TimeParser.FormatDuration(1e20)` -> `"2562047788015215:30:07"`
- `TimeParser.FormatDuration(double.MaxValue)` -> `"2562047788015215:30:07"`
- `MediaInfoReader.ParseDurationOutput("1e30")` -> `1E+30`
- `MediaInfoReader.ParseMediaInfoJson("{\n}")` -> non-null `MediaInfo` with all fields `null`/`0`.

**Proposed fix:** Cap `FormatDuration` input at a safe upper bound below `long.MaxValue` (e.g. `Math.Min(clamped, 360_000_000.0)` = 100,000 hours), reject unphysical durations above `1e9` seconds in `MediaInfoReader`, and check `result.ExitCode == 0` / return `null` from `ParseMediaInfoJson` when neither `format` nor `streams` yielded data.

**Regression risk:** Very low.

---

### S1-016 (Confirmed Defect - Low)
**Title:** `MainForm.CapturePreset` saves stale `Profile`/`Level` when `cmbProfile` is disabled; `BuiltInPresetsTests` uses current culture for `double.Parse`

**File:line:** `AliHaFFMPEG/MainForm.cs:534-535,904-905`, `AliHaFFMPEG.Core.Tests/BuiltInPresetsTests.cs:55`

**Root cause:**
1. Applying `"Old TV / USB player (H.264 High 4.1)"` sets `cmbProfile = "high"`, `cmbLevel = "4.1"`. Switching `VideoCodec` to `libx265` disables `cmbProfile` and `cmbLevel` (`MainForm.cs:904-905`), but `CapturePreset()` (`MainForm.cs:534-535`) reads `ComboValue(cmbProfile)` without checking `cmbProfile.Enabled`, saving H.264 `Profile`/`Level` into non-x264 saved presets.
2. `BuiltInPresetsTests.cs:55` calls `double.Parse(preset.TargetSizeMb)` without `CultureInfo.InvariantCulture`. While current integer `"25"` passes everywhere, any fractional built-in preset `"25.5"` would parse as `255` under `de-DE`/`tr-TR`.

**Proposed fix:** Guard `cmbProfile.Enabled` in `CapturePreset()`, and pass `CultureInfo.InvariantCulture` in `BuiltInPresetsTests.cs:55`.

**Regression risk:** Very low.

---

### S1-017 (Risk - Medium)
**Title:** `ComputeTargetBitrate` assumes 128 kbps audio when `AudioCodec = "copy"` and `ffprobe` returns `null` stream bitrate

**File:line:** `AliHaFFMPEG.Core/CommandBuilder.cs:813-819`, `AliHaFFMPEG.Core/MediaInfoReader.cs:148-152`

**Root cause:** In Matroska (`.mkv`) and WebM containers, per-stream `bit_rate` is frequently absent in `ffprobe` JSON (`info.AudioBitrateKbps` remains `null` even when an audio stream exists). When `QualityMode == TargetSizeMb` and `AudioCodec == "copy"`, `ComputeTargetBitrate` falls back to `128.0` kbps (`CommandBuilder.cs:817`). For high-bitrate copied audio (e.g. DTS/FLAC/PCM 1500 kbps), the resulting video bitrate calculation overshoots `TargetSizeMb`.

**Empirical reproduction / evidence:**
- `TargetSizeMb=25, Duration=600s, AudioCodec="copy", sourceAudioKbps=null => 213 kbps` (deducted 128 kbps)
- `TargetSizeMb=25, Duration=600s, AudioCodec="copy", sourceAudioKbps=256 => 85 kbps`

**Mitigation / recommendation:** Document this assumption in Target Size UI text, or estimate audio bitrate from `format.bit_rate` minus `video.bit_rate` / tags (`BPS`) when per-stream `bit_rate` is missing.

---

### S1-018 (Risk - Low)
**Title:** `BuiltInPresets["Animated GIF (10 fps, 480px)"]` relies on implicit `CommandBuilder` fallback values (`480`, `10 fps`) and `ScaleHeight` is hard-coupled to `10 fps`

**File:line:** `AliHaFFMPEG.Core/BuiltInPresets.cs:175-178`, `AliHaFFMPEG.Core/CommandBuilder.cs:451-458`

**Root cause:** The GIF preset specifies only `Format = "gif"`. `BuiltInPresets.Describe` outputs `"GIF"` (not `"10 fps"` or `"480p"`), while `CommandBuilder` hard-codes `fps=10` and falls back to `ScaleHeight = "480"`, ignoring `s.Fps` completely even if the user sets `Fps` (though `MainForm` disables `cmbFps` for GIF).

**Mitigation / recommendation:** Set `Scale = "480"` explicitly on the GIF preset (preserving user overrides) and optionally honor `s.Fps` in `CommandBuilder` when specified for GIF.

---

## 4. Missing Test Coverage

| Missing Test Case | Priority | Related Finding |
|---|---|---|
| `CommandBuilder` + `ExtraArgs = "-i overlay.png -map 1:v"` option ordering vs runtime `ffmpeg` | High | S1-002 |
| `CommandBuilder` + `AudioCodec = "opus"` emitting `-strict -2` | High | S1-003 |
| `ProgressParser.Parse` rejecting `"Infinity"` / `"NaN"` for `out_time_us`, `out_time_ms`, and `speed` | High | S1-005 |
| `CommandBuilder.ComputeTargetBitrate` overflow clamping on tiny duration + large `TargetSizeMb` | High | S1-006 |
| `TimeParser.FormatSeconds` & `CommandBuilder.Validate` sub-millisecond trim spans (avoiding `-t 0`) | High | S1-006 |
| `CompatibilityChecker.Validate` for `mov_text` outside `mp4`/`mov`/`ts`, `webm` + `copy` subs, `mpg` audio, `aac`, `wma`, `flv`, `libx264` 8-bit profile + 10-bit `pix_fmt` | High | S1-007 |
| Audio-only and cover-art-only inputs under `TargetSizeMb` 2-pass and `gif` format | High | S1-001, S1-004 |
| `CommandBuilder.Validate` negative `Crf` and odd `ScaleHeight` rejection | Medium | S1-013 |
| `TimeParser.FormatDuration` clamping above `long.MaxValue` (`1e20`) and `MediaInfoReader` upper duration bound | Low | S1-015 |
| Multi-locale (`tr-TR`, `de-DE`, `ar-SA`, `sv-SE`) suite covering `CommandBuilder`, `TimeParser`, `ProgressParser`, `MediaInfoReader` | Low | Verified safe, unguarded by CI tests |

---

## 5. Verified Correct Behaviors

- All 18 built-in presets produce `Exit=0` outputs on video+audio+subtitle MKV inputs with `ffmpeg.exe` N-126636.
- All 7 codecs in `CommandBuilder.SupportsTwoPass` (`libx264`, `libx265`, `libvpx-vp9`, `libvpx`, `mpeg4`, `mpeg2video`, `mpeg1video`) honor `-pass 1/-pass 2 -passlogfile <prefix>` with zero passlog leakage to CWD.
- Locale invariance (`tr-TR`, `de-DE`, `ar-SA`, `sv-SE`): `CommandBuilder.Build`, `TimeParser`, `ProgressParser`, and `MediaInfoReader` use `CultureInfo.InvariantCulture` / `OrdinalIgnoreCase` / `ToLowerInvariant` without emitting locale commas into FFmpeg arguments.
- `MediaInfoReader` skips `attached_pic` streams when selecting `VideoCodec`/`Width`/`Height` and sets `AudioBitrateKbps = 0` for silent video files.
- `CommandBuilder` stream mapping `0:V?` excludes `attached_pic` cover art from video muxers, and `0:a:0 -vn` prevents multi-audio mux failures in audio-only containers.
- `CommandBuilder.FormatCommandLine` correctly escapes trailing backslashes before quotes (`CommandLineToArgvW` rules).
- `ProgressParser` handles `out_time_us`, legacy `out_time_ms` (microseconds), >24h `out_time`, and `progress=end` without errors.
- `FfmpegLocator.FindTool` checks `AppContext.BaseDirectory` before `PATH` and strips whitespace/quotes safely.

---

## 6. Unverified Assumptions

- **Hardware encoders (`*_nvenc`, `*_qsv`, `*_amf`)**: Host had no supported GPU hardware encoders (`ProbeWorkingHardwareEncodersAsync` returned `[]`). Preset normalization (`p1..p7`), pixel-format mapping (`nv12`/`p010le`), and quality flags (`-rc vbr -cq`, `-global_quality`, `-rc cqp -qp_i/-qp_p`) were verified by code inspection and unit tests only, not live GPU encoding.
- **Image-based subtitles (`hdmv_pgs_subtitle` / `dvd_subtitle`)**: Not tested against `mov_text` transcode in MP4 (expected to fail in FFmpeg because `mov_text` is text-only).
- **2-pass + `ExtraArgs` overrides**: Only `-af loudnorm` was tested in Pass 1 (`Exit=0`); custom `-f` or `-c:a` flags in `ExtraArgs` during Pass 1 remain partially characterized.
- **Multi-hour (>24h) real encode**: Verified in `TimeParser` / `ProgressParser` unit/synthetic tests; not run against a >24h synthetic video stream.

---

## 7. Requirements Traceability (`README.md` -> Implementation)

| `README.md` Claim | Implementation Owner | Status |
|---|---|---|
| 18 built-in one-click presets | `BuiltInPresets.All` (18 items) | Verified end-to-end |
| Live media info via `ffprobe` | `MediaInfoReader.GetMediaInfoAsync`, `MainForm.UpdateMediaInfoAsync` | Verified; edge gaps in S1-010, S1-015 |
| Real progress: percent, speed, ETA from progress pipe | `ProgressParser.Parse`, `MainForm.UpdateProgressUi` | Verified; `Infinity` gap in S1-005 |
| Hardware encoding (NVENC/QSV/AMF) auto-detected | `EncoderCatalog.ProbeWorkingHardwareEncodersAsync`, `MainForm.RefreshEncodersAsync` | Code-verified; no GPU on host |
| Codec/container compatibility warnings | `CompatibilityChecker.Validate` | Partial; gaps in S1-007, S1-014 |
| Quality modes: CRF, fixed bitrate, target size (MB) | `CommandBuilder.AppendQuality`, `ComputeTargetBitrate`, `MainForm.RunTwoPassAsync` | Verified; edge defects in S1-001, S1-006, S1-008 |
| Trim start/end | `TimeParser.ParseTimeString`, `CommandBuilder.BuildArguments` | Verified; precision/min-span gap in S1-006 |
| Copy command from Command & Log tab | `CommandBuilder.FormatCommandLine`, `MainForm.btnCopyCommand_Click` | Partial; shell metacharacter gap in S1-013 |
| Animated GIF preset | `BuiltInPresets`, `CommandBuilder` GIF branch | Works on video; fails on audio/still inputs (S1-004) |

