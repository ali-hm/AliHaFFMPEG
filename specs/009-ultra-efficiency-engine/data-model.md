# Data Model: Ultra-Efficiency Encoding Engine (`009-ultra-efficiency-engine`)

**Date**: 2026-12-01  
**Persistence Policy**: All new fields are strictly additive with backward-compatible defaults; legacy `presets.json`, `settings.json`, and `queue-state.json` files deserialize cleanly without migrations.

## 1. New Enums (`AliHaFFMPEG.Core/ConversionSettings.cs`)

| Enum | Values | Default | Purpose |
| --- | --- | --- | --- |
| `GpuQualityProfile` | `Standard = 0`, `UltraHighQuality = 1`, `UltraHighQualityTemporal = 2` | `Standard` | Controls NVENC `-tune uhq`, `-b_ref_mode middle`, `-lookahead_level`, and `-tf_level 4 -bf 4` |
| `PerceptualMetricMode` | `Auto = 0`, `Xpsnr = 1`, `Vmaf = 2`, `Ssim = 3` | `Auto` | Controls Smart Analysis / Auto Optimal / per-scene metric (`Auto`: `XPSNR` in Quick, `VMAF` in Balanced/Thorough/AutoOptimal) |
| `Mp4FastStartMode` | `WebFastStart = 0`, `PreReservedFastStart = 1`, `Fragmented = 2`, `LocalStandard = 3` | `WebFastStart` | Controls MP4/MOV finalization (`+faststart` vs `-moov_size` vs fragmented vs no rewrite) |
| `ChunkingMode` | `Off = 0`, `FastKeyframe = 1`, `SceneCut = 2`, `SceneCutTargetQuality = 3` | `Off` | Unified chunking strategy; synchronizes cleanly with legacy boolean `ChunkedParallel` |
| `TurboGpuBackendMode` | `Off = 0`, `AutoWhenInstalled = 1` | `Off` | Controls Phase 6 optional Rigaya drop-in GPU backend routing |

## 2. Additive `ConversionSettings` Fields (`AliHaFFMPEG.Core/ConversionSettings.cs`)

| Property | Type | Default | Validation / Invariant |
| --- | --- | --- | --- |
| `GpuQuality` | `GpuQualityProfile` | `Standard` | Ignored for non-GPU codecs; safe retry drops advanced flags if driver rejects |
| `GpuSplitEncode` | `bool` | `false` | Emits `-split_encode_mode forced` on `hevc_nvenc`/`av1_nvenc` when `-weighted_pred` absent |
| `GpuDeinterlace` | `bool` | `false` | Emits GPU deinterlacer on active GPU pipeline, falls back to `yadif` on CPU |
| `PerceptualHevc` | `bool` | `false` | Opt-in 10-bit SDR + `aq-mode=3` + smart SAO (`no-sao=1` for CRF<=22, `limit-sao=1` otherwise) for `libx265` |
| `Av1FastDecode` | `bool` | `false` | Opt-in `fast-decode=2` for `libsvtav1` |
| `Mp4FastStart` | `Mp4FastStartMode` | `WebFastStart` | Applies to `mp4`/`mov`/`m4a` unless user specifies `-movflags` or `-moov_size` in `ExtraArgs` |
| `ChunkingMode` | `ChunkingMode` | `Off` | Mirrors `ChunkedParallel` (`Off` <-> `false`, non-`Off` <-> `true`) for backward compatibility |
| `PerceptualMetric` | `PerceptualMetricMode` | `Auto` | Used by Smart Analysis, Auto Optimal, and `SceneCutTargetQuality` |
| `TurboGpuBackend` | `TurboGpuBackendMode` | `Off` | Phase 6 opt-in Rigaya routing (auto-fallback to FFmpeg on unsupported jobs) |
| `UseMultiGpuVendorFeature` | `bool` | `false` | Phase 6 opt-in `--hyper-mode` (QSVEncC) / `--smart-access-video` (VCEEncC) / `--parallel` (NVEncC) |

## 3. Additive `MediaInfo` & `EncoderCapabilities` Fields

### `MediaInfo` (`AliHaFFMPEG.Core/MediaInfoReader.cs`)
- `AudioSampleRate` (`int?`): Parsed from `ffprobe` audio stream `sample_rate` (used by 2-pass `loudnorm` pass 2 `-ar` preservation).
- `HasHdrMasteringMetadata` (`bool`): True when `ffprobe` video stream `side_data_list` contains mastering display metadata or content light level (gates `vpp_qsv=tonemap=1`).
- `ContainerFormatName` (`string`): Raw `format.format_name` from `ffprobe` (used to verify container seekability for zero-disk direct-seek chunking).

### `EncoderCapabilities` (`AliHaFFMPEG.Core/EncoderCatalog.cs`)
- `SupportsXpsnr` (`bool`): `AvailableFilters.Contains("xpsnr")`.
- `SupportsLibPlacebo` (`bool`): `AvailableFilters.Contains("libplacebo")`.
- `SupportsScdetVulkan` (`bool`): `AvailableFilters.Contains("scdet_vulkan")`.
- `SupportsVmaf4kModel` (`bool`): Detected from `libvmaf` / build probe (defaults true when `libvmaf` present, retried without explicit 4K model on fallback).
- `DetectedRigayaTools` (`IReadOnlyDictionary<RigayaVendor, string>`): Optional snapshot of verified local Rigaya executables (`NvEncC`, `QsvEncC`, `VCEEncC`).

## 4. Direct-Seek Chunk Checkpoint & Recovery (`AliHaFFMPEG.Core/QueueRecoveryManifest.cs`)

### `ChunkTimeSpan`
- `Index` (`int`): Original temporal chunk index (`0..N-1`).
- `StartSeconds` (`double`): Exact keyframe start timestamp (`>= 0`, finite).
- `EndSeconds` (`double`): Exact keyframe end timestamp (`> StartSeconds`, finite).
- `DurationSeconds` (`double`, computed): `EndSeconds - StartSeconds` (used for LPT longest-first sorting).
- `ChosenCrf` (`int?`): Optional per-scene CRF chosen by Phase 5 `SceneCutTargetQuality`.

### Additive `ChunkCheckpointState` Fields
- `UseDirectSeek` (`bool`): True when chunks are read directly via `-ss`/`-t` without `src_*.mkv` copies.
- `ChunkSpans` (`List<ChunkTimeSpan>`): Persisted time spans for direct-seek / scene-cut resume.
- `PerSceneCrf` (`Dictionary<int, int>`): Optional persisted per-scene CRF map for crash resume.
- `ChunkingMode` (`string`): Persisted chunking mode name (included in `ComputeChunkSettingsFingerprint`).

### State Transitions
1. `Pending` -> `ChunkDiscovering` (packet-header keyframe scan or `scdet` scene-cut scan) -> `ChunkEncoding` (LPT dispatch; optional per-scene probe before each scene encode) -> `ChunkConcat` (ascending `0..N-1` lossless concat + audio remux) -> `Done` (temp dir deleted).
2. Interrupted mid-`ChunkEncoding` -> atomic `queue-state.json` persists `ChunkSpans` + `CompletedSegmentIndices` + `SettingsFingerprint` -> startup `Restore` verifies `IsSafeChunkWorkDir`, matching `SettingsFingerprint`, and existing `enc_XXXX.mkv` files, then encodes only remaining spans in LPT order.

## 5. Persisted UI Settings & Presets (`AliHaFFMPEG/MainForm.cs` `UiSettings`, `AliHaFFMPEG.Core/MyPreset.cs`)

### Additive `UiSettings` Fields (`settings.json`)
- `BackgroundMode` (`bool`, default `false`)
- `GpuQuality` (`string`, default `"Standard"`)
- `GpuSplitEncode` (`bool`, default `false`)
- `GpuDeinterlace` (`bool`, default `false`)
- `PerceptualHevc` (`bool`, default `false`)
- `Av1FastDecode` (`bool`, default `false`)
- `Mp4FastStart` (`string`, default `"WebFastStart"`)
- `ChunkingMode` (`string`, default `"Off"`)
- `PerceptualMetric` (`string`, default `"Auto"`)
- `TurboGpuBackend` (`string`, default `"Off"`)
- `UseMultiGpuVendorFeature` (`bool`, default `false`)
- `NvEncCPath` (`string`, nullable, must satisfy `Path.IsPathFullyQualified`)
- `QsvEncCPath` (`string`, nullable, must satisfy `Path.IsPathFullyQualified`)
- `VceEncCPath` (`string`, nullable, must satisfy `Path.IsPathFullyQualified`)

### Additive `MyPreset` Fields (`presets.json`)
- `GpuQuality` (`string`, nullable)
- `GpuSplitEncode` (`bool?`, nullable)
- `GpuDeinterlace` (`bool?`, nullable)
- `PerceptualHevc` (`bool?`, nullable)
- `Av1FastDecode` (`bool?`, nullable)
- `Mp4FastStart` (`string`, nullable)
- `ChunkingMode` (`string`, nullable)
- `PerceptualMetric` (`string`, nullable)

## 6. Phase 6 Rigaya Backend Entities (`AliHaFFMPEG.Core/NativeGpuBackend.cs`)

- **`RigayaVendor`**: `NvEncC`, `QsvEncC`, `VCEEncC`.
- **`RigayaReleaseAsset`**: `Vendor`, `Name`, `Version`, `Url` (HTTPS only), `Size`, `Sha256` (required 64-hex digest from GitHub API).
- **`RigayaBackendPlan`**: `CanUse` (`bool`), `Vendor`, `ExecutablePath`, `Arguments` (`List<string>`), `DisplayCommand` (`string`), `BypassReason` (`string`, populated whenever job falls back to FFmpeg).
- **`WorkerBenchmarkResult`**: `Codec`, `Results` (`List<(int Workers, double AggregateFps, double ElapsedSeconds)>`), `RecommendedWorkers` (`int`), `Summary` (`string`).
