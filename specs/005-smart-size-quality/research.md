# Phase 0 Research: Smart Compression and Perceptual Quality Optimization

**Feature**: `005-smart-size-quality`
**Date**: 2026-11-28
**Verified Binaries**: Bundled build `ffmpeg N-126636-g1ef0d9d701-20260918` (`BtbN` GPL shared build) and system fallback analysis.

## Research Findings & Technical Decisions

### 1. CRF Scale Unlock (`0..63`) & Codec Sweet-Spot Guidance
- **Decision**: Populate `cmbCrf` with values `63` down to `0` (plus blank entry), keep `"23 (Default)"` compatible for default H.264 startup selection, add neutral sweet-spot annotations (such as `"32 (AV1/VP9 Balance)"`, `"28 (x265 Small)"`, `"23 (Default)"`, `"18 (High Quality)"`, `"63 (Smallest / Lowest Quality)"`), and surface codec-specific sweet-spot hints inside `lblCodecInfo` (`18-24` for H.264, `20-28` for HEVC, `26-38` for AV1, `24-36` for VP9).
- **Rationale**: `CommandBuilder.Validate` already permits `0..63`, while `MainForm_Load` previously capped `cmbCrf` at `51..0`, blocking modern AV1/VP9 compression ranges above `51`. Preserving `"23 (Default)"` avoids breaking user habits and existing presets.
- **Alternatives considered**: Dynamically rebuilding `cmbCrf` items when `VideoCodec` changes; rejected because resetting `ComboBox` `DataSource` causes unnecessary UI flicker and breaks user mental position when switching codecs.

### 2. Non-Upscaling Resampling (`PreventUpscale`)
- **Decision**: Add `bool PreventUpscale` to `ConversionSettings` (default `false` for raw `new ConversionSettings()`, `true` via `chkPreventUpscale` default in UI and compression presets, nullable `bool? PreventUpscale` on `MyPreset`). When `PreventUpscale` is true, emit `scale=-2:'min({H},ih)':flags=lanczos`; when false, keep `scale=-2:{H}`.
- **Rationale**: Existing `CommandBuilderTests` (`FullX264_PresetContainsAllFlags`, `ScaleAndExtraVf_AreChainedIntoSingleFilterGraph`, `EmptyExtraVf_DoesNotEmitLeadingComma`) assert exact `-vf scale=-2:720` / `scale=-2:1080` output for plain `new ConversionSettings()`. Additive opt-in preserves 100% API compatibility (Constitution IV) while preventing upscaling bloat by default in interactive UI usage and smart presets.
- **Alternatives considered**: Changing unconditional `CommandBuilder.BuildArguments` output; rejected because it breaks existing `Core` API expectations.

### 3. VP9, NVENC, and AV1 Encoder Flag Defaults
- **Decision**:
  - `libvpx-vp9`: Emit `-deadline good -cpu-used <mapped or 2> -row-mt 1` after `-crf`/`-b:v 0` unless already present in `ExtraArgs`, mapping `cmbPreset` (`ultrafast->5` .. `medium->2` .. `slower/veryslow/placebo->0`) without emitting `-preset`. Enable `cmbPreset` in UI for `libvpx-vp9`.
  - `*_nvenc`: Emit `-spatial-aq 1 -rc-lookahead 32` on quality/bitrate encodes unless overridden in `ExtraArgs`.
  - `SupportsTwoPass`: Add `libsvtav1` and `libaom-av1` alongside existing H.264/HEVC/VP8/VP9/MPEG encoders (verified `libsvtav1 -pass 1/-pass 2` exit code `0` on `N-126636`).
  - Optional 2-Pass in Bitrate Mode: Add `bool TwoPass` on `ConversionSettings` (`bool?` on `MyPreset`, `chkTwoPass` in UI enabled for `QualityMode.Bitrate` when `SupportsTwoPass(VideoCodec)` is true). `TargetSizeMb` remains automatically two-pass.
- **Rationale**: Verified directly with `ffmpeg -h encoder=libvpx-vp9`, `ffmpeg -h encoder=h264_nvenc`, `ffmpeg -h encoder=av1_nvenc`, and live 2-pass `libsvtav1` encoding. Skipping `-temporal-aq 1` by default avoids failures on older NVENC GPUs or configurations without B-frames (`av1_nvenc`), while `-spatial-aq 1 -rc-lookahead 32` is universally accepted. Preserving `-crf 30 -b:v 0 ` and `-rc vbr -cq N -b:v 0 ` prefix ordering keeps all existing `CommandBuilderTests` substring checks passing.
- **Alternatives considered**: Forcing `-temporal-aq 1` unconditionally; rejected due to hardware B-frame constraints across GPU generations.

### 4. Built-In Presets Expansion (`18` -> `21`)
- **Decision**: Retain all 18 existing preset names (`Old TV / USB player (H.264 High 4.1)` completely untouched), tune three existing size/archive presets (`Discord / WhatsApp (small)` -> `medium` + `PreventUpscale`, `Tiny file for email (480p)` -> `medium` + `PreventUpscale`, `Best quality archive (x265 slower)` -> `yuv420p10le`), and add three modern compression presets:
  1. `Smallest size (AV1 10-bit + Opus)` (`libsvtav1`, CRF `34`, `medium`, `yuv420p10le`, `1080p` no-upscale, `libopus 96k`, `mkv`, `subs: copy`)
  2. `Compact universal (HEVC 1080p)` (`libx265`, CRF `25`, `slow`, `1080p` no-upscale, `aac 128k`, `mp4`, `subs: mov_text`)
  3. `Auto Optimal (smallest good quality)` (`libsvtav1`, `AutoOptimal`, `Balanced`, `medium`, `yuv420p10le`, no-upscale, `libopus 96k`, `mkv`, `subs: copy`)
- **Rationale**: `BuiltInPresetsTests` requires exact keys (`Old TV`, `Web / YouTube 1080p`, `Discord / WhatsApp`, `Fit in 25 MB`, etc.) and `Count >= 18`. Adding 3 new presets and updating `WinFormsClickThroughTests` (`21` rows in `PresetBrowserForm`) keeps all existing saved workflows intact.

### 5. Source Media Intelligence & Non-Blocking Optimization Hints
- **Decision**: Extend `MediaInfo` with `FileSizeBytes`, `VideoBitrateKbps`, `Fps`, `PixelFormat`, `AudioChannels`, `ColorTransfer`, and `IsHdr`. Probe them in the single existing `ffprobe` call (plus `new FileInfo(fullPath).Length` fallback). Keep `CompatibilityChecker.Validate(settings, format)` focused on command-failing muxer/codec issues (`btnConvert_Click` confirmation gate), and add `CompatibilityChecker.GetOptimizationHints(settings, format, mediaInfo)` for non-blocking advisory warnings (bloat vs source, audio budget >30% or video <180 kbps in TargetSizeMb, 8-bit `yuv420p` on 10-bit/HDR source, AutoOptimal on image/audio-only).
- **Rationale**: Separating non-blocking efficiency hints from muxer-failure `CompatibilityChecker.Validate` alerts users immediately in `lblWarnings` while preventing unwanted `"Continue anyway?"` modal popups when users run `"Fit in 25 MB"` on small clips (including `WinFormsClickThroughTests.ClickThrough_CancelMidRun_RetryFailed_TwoPass_AndSettingsPersistence`).

### 6. Tier 3 Perceptual Quality Search (`AutoOptimal`)
- **Decision**: Add `QualityMode.AutoOptimal` with `QualityTargetLevel` (`Balanced` default ~93 VMAF / 0.975 SSIM, `High` ~95 VMAF / 0.985 SSIM, `Compact` ~90 VMAF / 0.960 SSIM). Extract `1..3` short representative stream-copied slices (`2s` each at `20%`, `50%`, `80%` of effective trimmed duration, or single centered slice when `< 15s`), run bounded CRF binary search (`<= 6` trials) inside codec search bounds (`libsvtav1`/`libaom-av1` `20..50`, `libvpx-vp9` `20..46`, `libx265`/`hevc_*` `18..36`, `libx264`/`h264_*`/`*_qsv`/`*_amf` `16..32`), score encoded slice against reference slice (scaling reference to target height if scaled) with `libvmaf` (detected once via `ffmpeg -hide_banner -filters`) or universal `ssim` fallback, clean temp folder inside `finally`, support immediate `CancellationToken` stop, and encode the full video at the winning CRF.
- **Rationale**: Verified `[0:v][1:v]libvmaf` (`VMAF score: 97.684308`) and `[0:v][1:v]ssim` (`All:0.999034`) on installed `ffmpeg.exe`. Placing pure slice planning, score parsing, and probe execution in `AliHaFFMPEG.Core/QualityOptimizer.cs` keeps `CommandBuilder.cs` focused and enables fast headless unit tests for parsing, bounds, and binary-search convergence.
- **Alternatives considered**: Searching via full-video trial encodes; rejected as orders of magnitude too slow for long videos.
