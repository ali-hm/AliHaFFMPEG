# Research: Pre-Convert Smart Multi-Setting Analysis

**Feature**: `007-smart-batch-analysis`
**Date**: 2026-11-29

## Decisions & Technical Findings

### 1. Core Analysis Owner & Library Boundary
- **Decision**: Extend `AliHaFFMPEG.Core/QualityOptimizer.cs` with multi-setting batch analysis models and methods (`AnalysisDepth`, `CandidateOptionRole`, `SmartCandidateOption`, `SmartFileAnalysisResult`, `SmartBatchAnalysisResult`, `SmartBatchAnalysisProgress`, `AnalyzeBatchOptionsAsync`, `AnalyzeFileOptionsAsync`, `PruneDominatedCandidates`, `SelectRepresentativeIndices`, and `BuildSharedConsensusOption`), plus add `ConversionSettings.Clone()` in `AliHaFFMPEG.Core/ConversionSettings.cs`.
- **Rationale**: Constitution Principles I and II require UI-free domain logic inside `AliHaFFMPEG.Core` and extending existing owners (`QualityOptimizer`) rather than adding parallel service wrappers or unnecessary files. `QualityOptimizer` already owns `ComputeSampleOffsets`, lossless `ffv1` slice extraction, `BuildMetricCompareArgs`, `ParseVmafScore`, `ParseSsimScore`, and temp cleanup guarantees.
- **Alternatives Considered**: Creating a new `BatchQualityAnalyzer` class or embedding ffmpeg probing directly inside `SmartAnalysisForm`. Rejected because splitting sample/metric helpers duplicates existing `QualityOptimizer` logic and putting process execution in WinForms violates Principle I.

### 2. Candidate Matrix Generation per Depth & Encoder Availability
- **Decision**: Dynamically build candidate `ConversionSettings` profiles from base settings, `MediaInfo`, `EncoderCatalog` available encoder set, and probed working hardware encoders (`_workingHardwareEncoders`), strictly gated by `AnalysisDepth`:
  - `Quick`: Up to 2 top efficiency/speed codecs (for example `libx265` + `libsvtav1` or top detected GPU encoder) at 2 representative quality steps (`~Balanced`, `~Compact`), paired with efficient audio (`libopus 96k` for `mkv`/`webm`, `aac 128k` for `mp4`, or `copy` when source audio is already at or below that bitrate in compatible codec).
  - `Balanced` (default): Covers feasible codecs (`libx264`, `libx265`, `libsvtav1`, and detected working GPU encoders such as `hevc_nvenc`/`av1_nvenc`/`hevc_qsv`/`hevc_amf`) across 2-3 CRF/CQ levels plus `libvpx-vp9` (capped to avoid slow probes unless requested) when available.
  - `Thorough`: Adds resolution downscale to `1080` (`ScaleHeight = "1080"`, `PreventUpscale = true`) when `MediaInfo.Height > 1080`, 10-bit pixel format (`yuv420p10le`, mapped via `CommandBuilder.NormalizePixelFormat`) for encoders supporting 10-bit (`libx265`, `libsvtav1`, `libvpx-vp9`, `*_nvenc`/`*_qsv`), and light spatial-temporal denoise (`-vf hqdn3d=1.5:1.5:6:6` in `ExtraArgs`) as optional compression boosters.
- **Rationale**: Probing only encoders confirmed present (and hardware encoders confirmed working via `ProbeWorkingHardwareEncodersAsync`) prevents wasted timeouts and works consistently even when optional encoders such as `libsvtav1` or `libvpx-vp9` or GPU drivers are absent.
- **Alternatives Considered**: Fixed cross-product grid of all codecs x all CRFs x all filters. Rejected because probing unsupported encoders wastes time and causes >60s wait per file.

### 3. Container Auto-Switching & Subtitle Safety
- **Decision**: Pair each candidate codec with its natural best container across `mp4`, `mkv`, and `webm` (`auto_switch`), while safeguarding subtitles:
  - When `baseSettings.Subtitles == "drop"`, preserve `"drop"` across all containers (`mp4`, `mkv`, `webm`).
  - When `MediaInfo.SubtitleCount > 0` and subtitles are kept (`""` or `"copy"` or `"mov_text"`), prefer `mkv` with `Subtitles = "copy"` (capable of holding SRT, ASS, PGS, and VobSub tracks safely without conversion failures), avoid `webm` unless subtitles are dropped, and switch `mp4` candidates to `mkv` (`copy`) when `SubtitleCount > 0` unless user keeps `mov_text`-safe settings, so sample probes (`-sn`) never recommend a setting that fails final subtitle muxing.
  - When `mp4` is chosen for `h264`/`hevc`, append `-movflags +faststart` cleanly unless already present.
- **Rationale**: `CompatibilityChecker.Validate` warns that `MP4` rejects many non-text subtitle streams and `WebM` rejects non-WebVTT subtitles. Keeping subtitle-bearing files on `mkv` (`copy`) avoids silent runtime failures when converting.
- **Alternatives Considered**: Unconditionally recommending `mp4`/`webm` even when bitmap subtitles exist. Rejected because sample extraction uses `-sn` and would otherwise fail later during full `Convert`.

### 4. Three Measured Axes: Projected Size, Quality Score, and Encode Speed
- **Decision**: Measure all three metrics per candidate slice run using `Stopwatch`:
  1. **Projected Size & Compression Ratio**: Compute `sampleVideoBitrateKbps` from encoded sample file bytes (`sampleBytes * 8.0 / totalSliceSeconds / 1000.0`), resolve effective audio bitrate (from planned `AudioCodec`/`AudioBitrate` or source audio when copying), compute full `EstimatedBytes` using `effectiveDuration * (videoKbps + audioKbps) * 1.015 / 8.0`, then compute `SavingsPercent` and `CompressionRatio` (`InputSizeBytes / EstimatedBytes`).
  2. **Perceptual Quality Score**: Measure `VMAF` via `QualityOptimizer.BuildMetricCompareArgs(..., useVmaf: true)` when `libvmaf` is available, or `SSIM` automatically when `libvmaf` is absent.
  3. **Estimated Full Duration**: Measure wall-clock `Stopwatch` duration across the candidate's video slice encodes (`encodeSeconds`), compute `SpeedRatio = totalSliceSeconds / encodeSeconds`, and project `EstimatedEncodeSeconds = effectiveDuration / SpeedRatio`.
- **Rationale**: Combining measured sample bitrate with known audio plan produces deterministic size projections across codecs without requiring full-file encodes, and measured slice speed distinguishes slow `libsvtav1`/`libx265` from fast GPU/x264 runs accurately.
- **Alternatives Considered**: Relying purely on `CommandBuilder.EstimateOutputSize` heuristic constants or guessing speed from preset strings. Rejected because static bitrate heuristics ignore real content complexity (grain, motion, compressibility) and CPU/GPU speed differences.

### 5. Pareto Pruning, Role Labeling, and Already-Compact Detection
- **Decision**: Keep all non-dominated candidates on the 3D Pareto frontier (`smaller EstimatedBytes`, `higher Score`, or `faster EstimatedEncodeSeconds`) and assign up to 4 clear roles:
  - `BalancedRecommendation`: Best trade-off among options meeting balanced threshold (`>= 93.0` VMAF or `>= 0.975` SSIM).
  - `SmallestGoodSize`: Smallest `EstimatedBytes` among options meeting compact threshold (`>= 90.0` VMAF or `>= 0.960` SSIM).
  - `HighQuality`: Highest quality/efficiency option meeting high threshold (`>= 96.0` VMAF or `>= 0.985` SSIM) or highest observed score when below threshold.
  - `FastestGpu`: Fastest qualifying hardware-accelerated candidate (`>= 90.0` VMAF / `>= 0.960` SSIM) if meaningfully faster than software options.
  - Flag `IsAlreadyCompact = true` when the best qualifying option saves less than `10%` vs `InputSizeBytes` (or projects larger than source), surfacing an explicit warning badge so users do not needlessly re-encode tight media.
- **Rationale**: Surfacing 3-4 distinct, non-redundant Pareto choices gives users immediate decision clarity without exposing 15 nearly identical rows.
- **Alternatives Considered**: Showing all raw trials in a massive unpruned table. Rejected as overwhelming and full of strictly worse choices.

### 6. Hybrid Large-Queue Strategy (`> 5` Files)
- **Decision**: When target item count `<= 5`, run per-file analysis on all targeted items directly. When target item count `> 5`, expose a mode selector inside `SmartAnalysisForm` defaulting to `Sample 3 representative files (find 1 shared setting)` vs `Analyze all N files individually`. Representative sampling chooses up to 3 distinct video items sorted by effective duration (shortest, median, longest/largest). Shared consensus scoring ranks normalized candidate archetypes (`VideoCodec` + `Format` + relative CRF tier + filter profile) by average savings and lowest failure/threshold miss across sampled files.
- **Rationale**: Keeps large batch analysis fast (~30-60s instead of 10+ minutes) while still giving users full per-file control whenever needed.
- **Alternatives Considered**: Always analyzing all files or silently sampling without telling the user. Rejected per explicit design requirement (`hybrid_choice`).

### 7. Queue Header Placement & `1040x680` Layout Containment
- **Decision**: Place `btnSmartAnalyze` (`Smart &Analyze`) and `btnClearOverrides` (`Clear C&ustom`) in `tlpQueueHeader` inside `pnlQueueCard`, right alongside `labelQueue` and `lblQueueCount` (`[labelQueue (100%)] [lblQueueCount] [btnSmartAnalyze] [btnClearOverrides]`), rather than appending to `tlpToolbar`.
- **Rationale**: At `MinimumSize = 1040x680`, `tlpToolbar` has only `~100px` of remaining width, so adding two buttons there would cause horizontal overflow (`ClickThrough_LayoutContainment` failure). By contrast, `tlpQueueHeader` inside `pnlQueueCard` has `~360px` of spare width, keeps `labelQueue` strictly left of `lblQueueCount` (preserving `WinFormsClickThroughTests.AssertRowOrder` and `AssertVerticalOrder`), keeps queue actions visually anchored to the queue, and avoids horizontal scrollbar or layout jump by keeping `btnClearOverrides` disabled when no overrides exist.
- **Alternatives Considered**: Putting `Smart Analyze` in `tlpToolbar` or wrapping a second toolbar row. Rejected to preserve compact vertical height for `lstQueue` and tabs at `1040x680`.

### 8. Per-File Override Flow in `MainForm` & `QueueItem`
- **Decision**: Extend `QueueItem` (`AliHaFFMPEG/ConversionItem.cs`) with `OverrideSettings` (`ConversionSettings`), `OverrideLabel` (`string`), and `OverrideSummaryTooltip` (`string`). Update:
  - `FormatQueueSizeCell` & `BuildQueueRowToolTip` to evaluate `item.OverrideSettings ?? activeSettings`.
  - `RefreshQueueRow` to show `Status [OverrideLabel]` (e.g., `Pending [SVT-AV1 MKV]`) and rich tooltip details without altering global inspector controls.
  - `btnConvert_Click` planning and conversion loop to resolve per-item `itemSettings = item.OverrideSettings?.Clone() ?? settings`, validate `itemSettings`, plan `ComputeOutputPath(planItem.InputPath, plannedOutputs, itemSettings.Format)`, and drive `RunAutoOptimalAsync`, `RunTwoPassAsync`, or `CommandBuilder.BuildArguments` using `itemSettings`.
  - `Apply One Setting to All` applies the shared `ConversionSettings` via a new `_applyingPreset = true` helper `ApplyConversionSettingsToControls(ConversionSettings, string summaryLabel)` and clears all queue item overrides.
- **Rationale**: Zero changes to `presets.json` or `settings.json` persistence contracts (Constitution Principle IV), non-destructive to global settings when per-file overrides are chosen, and transparent output path/size previewing prior to conversion.
- **Alternatives Considered**: Persisting queue overrides to disk across launches or storing raw CLI strings per queue row. Rejected because queue lists are session-scoped and raw CLI strings bypass `CommandBuilder`/`FfmpegArgValidator`/`EstimateOutputSize`.
