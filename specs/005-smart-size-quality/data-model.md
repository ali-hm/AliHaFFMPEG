# Data Model: Smart Compression and Perceptual Quality Optimization

**Feature**: `005-smart-size-quality`

## Enumerations & Domain DTOs (`AliHaFFMPEG.Core`)

### `QualityMode` (extended)
- `Crf = 0`: Manual constant quality / CQ / qscale.
- `Bitrate = 1`: Explicit target video bitrate (`-b:v`), optionally two-pass (`TwoPass = true`).
- `TargetSizeMb = 2`: Exact MB target using effective duration and audio budget deduction (two-pass when supported).
- `AutoOptimal = 3`: Sample-slice perceptual CRF search targeting `TargetQuality`, then full encode at winning CRF.

### `QualityTargetLevel` (new)
- `Balanced = 0`: Default perceptual target (`VMAF >= 93.0` or `SSIM >= 0.975`).
- `High = 1`: Visually transparent target (`VMAF >= 95.0` or `SSIM >= 0.985`).
- `Compact = 2`: Maximum compression while keeping clean visual detail (`VMAF >= 90.0` or `SSIM >= 0.960`).

### `ConversionSettings` (additive properties, backward-compatible)
- Existing fields preserved unchanged (`VideoCodec`, `Crf`, `QualityMode`, `VideoBitrate`, `TargetSizeMb`, `AudioCodec`, `AudioBitrate`, `Profile`, `Level`, `EncoderPreset`, `Tune`, `PixFormat`, `ScaleHeight`, `Fps`, `Subtitles`, `Format`, `TrimStartSeconds`, `TrimEndSeconds`, `ExtraArgs`).
- `PreventUpscale` (`bool`, default `false` on raw DTO; `true` default in UI): When `true` and `ScaleHeight` is set, emits `scale=-2:'min(H,ih)':flags=lanczos`.
- `TwoPass` (`bool`, default `false`): Enables 2-pass encoding in `QualityMode.Bitrate` when `CommandBuilder.SupportsTwoPass(VideoCodec)` is true.
- `TargetQuality` (`QualityTargetLevel`, default `Balanced`): Perceptual target tier used when `QualityMode == QualityMode.AutoOptimal`.

### `MyPreset` (additive nullable properties for `presets.json` compatibility)
- Existing fields preserved unchanged.
- `PreventUpscale` (`bool?`, optional): `null` leaves UI checkbox behavior intact (`true` when unset on UI presets, `false` on legacy `CommandBuilder` direct construction unless requested). Wait: for saved JSON presets created before this feature, `null` preserves prior behavior (`false`) or UI default; specifically, built-in presets explicitly set `PreventUpscale = true` where intended, and `ApplyPreset` sets `chkPreventUpscale.Checked = preset.PreventUpscale ?? true` for new presets or `preset.PreventUpscale ?? false`? Wait: setting `preset.PreventUpscale ?? true` for built-ins that omit `PreventUpscale` would change legacy custom presets! Better: if `preset.PreventUpscale.HasValue`, apply it; if `null` (legacy preset without field), default `chkPreventUpscale.Checked = true` ONLY if `string.IsNullOrEmpty(preset.Scale)`, or keep `preset.PreventUpscale ?? false`? Wait: if a user loads `"Web / YouTube 1080p"` (which has `Scale = "1080"`), we WANT `PreventUpscale = true` on `"Web / YouTube 1080p"` too (so 720p videos aren't upscaled to 1080p!). Explicitly setting `PreventUpscale = true` on `BuiltInPresets` entries that define `Scale` (and defaulting `chkPreventUpscale.Checked = preset.PreventUpscale ?? true` in UI) ensures users never accidentally upscale when picking any built-in or newly created preset while keeping raw `new ConversionSettings()` at `false`!
- `TwoPass` (`bool?`, optional): Serialized when `true`.
- `TargetQuality` (`string`, optional): `"High"`, `"Balanced"`, `"Compact"` when `QualityMode == "AutoOptimal"`.

### `MediaInfo` (additive properties in `MediaInfoReader.cs`)
- `FileSizeBytes` (`long?`): Disk or container size in bytes.
- `VideoBitrateKbps` (`double?`): Primary video stream bitrate in kb/s (or derived fallback when container bitrate is known and single video stream).
- `Fps` (`double?`): Parsed rational frame rate (`avg_frame_rate` / `r_frame_rate`).
- `PixelFormat` (`string`): Source video pixel format (`yuv420p`, `yuv420p10le`, etc.).
- `ColorTransfer` (`string`): Transfer characteristics (`smpte2084`, `arib-std-b67`, `bt709`, etc.).
- `IsHdr` (`bool`): `true` when `ColorTransfer` indicates HDR PQ/HLG.
- `AudioChannels` (`int?`): Channel count of primary audio stream (`2`, `6`, `8`, etc.).

### `OptimalQualityResult` (new in `QualityOptimizer.cs`)
- `ChosenCrf` (`int`): Selected CRF/CQ integer within codec bounds.
- `MetricName` (`string`): `"VMAF"` or `"SSIM"`.
- `AchievedScore` (`double`): Perceptual score at `ChosenCrf`.
- `EstimatedBitrateKbps` (`double?`): Projected full video bitrate at `ChosenCrf`.
- `Trials` (`IReadOnlyList<OptimalProbeTrial>`): Each `(Crf, Score, SampleBitrateKbps)` evaluated during search.
- `ExceededSourceBitrate` (`bool`): True when projected video bitrate meets/exceeds source video bitrate despite search.

### `QueueItem` (additive in `AliHaFFMPEG/ConversionItem.cs`)
- `SourceInfo` (`MediaInfo`): Full probed metadata cached once per item to avoid duplicate `ffprobe` runs and drive post-conversion savings summary.
- `ResultSummary` (`string`): Post-encode size delta summary (`"42.0 MB -> 12.4 MB, 70% saved"`).

### `UiSettings` (additive in `AliHaFFMPEG/MainForm.cs`)
- `PreventUpscale` (`bool?`): Persisted user preference (defaults to `true` when absent).
