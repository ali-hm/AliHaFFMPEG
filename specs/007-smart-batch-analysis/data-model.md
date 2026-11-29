# Data Model: Pre-Convert Smart Multi-Setting Analysis

**Feature**: `007-smart-batch-analysis`
**Date**: 2026-11-29

## Core Entities (`AliHaFFMPEG.Core`)

### `AnalysisDepth` (enum)
Controls candidate breadth vs. probe latency per analyzed video.
- `Quick` — Fast shortlist of top software/GPU encoders (~2 quality steps, no filter variants).
- `Balanced` (default) — Cross-codec/container comparison (`libx264`, `libx265`, `libsvtav1`, optional `libvpx-vp9`, working GPU encoders, efficient audio).
- `Thorough` — `Balanced` plus optional `1080p` downscale (when source height `> 1080`), 10-bit pixel format (`yuv420p10le` / `p010le`), and light denoise (`-vf hqdn3d=1.5:1.5:6:6`).

### `SmartBatchMode` (enum)
Controls batch scope when invoked from the queue bar.
- `AnalyzeAll` — Probe every targeted video item individually (`<= 5` items always, or user-chosen for `> 5` items).
- `SampleRepresentative` — Probe up to 3 representative videos (shortest, median, longest/largest) when `> 5` items are targeted to derive a fast shared batch recommendation.

### `CandidateOptionRole` (enum)
Distinct Pareto trade-off classification surfaced in comparison results.
- `Standard` — Non-dominated option retained on frontier without primary badge.
- `BalancedRecommendation` — Best size/quality/speed compromise meeting `>= 93 VMAF` (or `>= 0.975 SSIM`).
- `SmallestGoodSize` — Smallest projected file size meeting `>= 90 VMAF` (or `>= 0.960 SSIM`).
- `HighQuality` — Visually near-lossless option (`>= 96 VMAF` or `>= 0.985 SSIM`, or best available quality).
- `FastestGpu` — Fastest qualifying hardware-accelerated candidate (`>= 90 VMAF` / `>= 0.960 SSIM`).

### `SmartAnalysisCandidate` (class)
Represents one measured, Pareto-pruned encoding option for an analyzed file.
- `Id` (`string`) — Deterministic candidate key (for shared cross-file matching, e.g., `"libsvtav1|mkv|crf34|opus96"`).
- `ArchetypeKey` (`string`) — Normalized strategy key used to match equivalent options across different files (`"libsvtav1|mkv|balanced|opus96"`).
- `Role` (`CandidateOptionRole`) — Pareto role label.
- `RoleLabel` (`string`) — Human-readable display badge (`"Balanced (Recommended)"`, `"Smallest Good Size"`, `"High Quality"`, `"Fastest (GPU)"`, `"Option"`).
- `ShortTag` (`string`) — Concise queue tag (e.g., `"SVT-AV1 MKV"`, `"x265 MP4"`, `"NVENC MP4"`, `"VP9 WebM"`).
- `Summary` (`string`) — Concise technical description (`"libsvtav1 CRF 34, MKV, Opus 96k"`).
- `Settings` (`ConversionSettings`) — Complete cloned configuration ready for `CommandBuilder` or per-item override.
- `MetricName` (`string`) — `"VMAF"` or `"SSIM"`.
- `QualityScore` (`double`) — Average measured quality score across extracted reference slices.
- `MetBalancedThreshold` (`bool`) — `true` if score meets balanced target (`93 VMAF` / `0.975 SSIM`).
- `SampleVideoBitrateKbps` (`double?`) — Measured video bitrate of encoded sample slices.
- `EstimatedOutputBytes` (`long`) — Projected full output size (`video + planned audio + container overhead`).
- `SavingsPercent` (`double?`) — Projected percentage saved vs `InputSizeBytes` (negative if output grows).
- `CompressionRatio` (`double?`) — Projected ratio (`InputSizeBytes / EstimatedOutputBytes`).
- `SpeedRatio` (`double`) — Measured encode throughput (`sampleDurationSeconds / encodeElapsedSeconds`).
- `EstimatedEncodeSeconds` (`double?`) — Projected full encode duration (`effectiveDurationSeconds / SpeedRatio`).

### `SmartFileAnalysisResult` (class)
Outcome for one queue item (or representative item).
- `ItemId` (`int`) — Caller-supplied index matching the queue target entry.
- `InputPath` (`string`) — Source file full path.
- `FileName` (`string`) — Display filename.
- `SourceInfo` (`MediaInfo`) — Probed source metadata (populated if not already cached).
- `Skipped` (`bool`) — `true` for non-video / audio-only / still-image items or failed probes.
- `SkipReason` (`string`) — Explicit explanation (`"Audio-only track skipped"`, `"Still image skipped"`, `"Media probe failed"`).
- `IsAlreadyCompact` (`bool`) — `true` when best qualifying option saves `< 10%` or projects larger than source.
- `AlreadyCompactNote` (`string`) — Clear explanation when `IsAlreadyCompact` is `true`.
- `MetricName` (`string`) — `"VMAF"` or `"SSIM"`.
- `Options` (`IReadOnlyList<SmartAnalysisCandidate>`) — Pareto-filtered options ordered with `BalancedRecommendation` first.
- `SelectedCandidateIndex` (`int`) — Default recommended option index (`0` when options exist, `-1` when skipped).

### `SmartBatchAnalysisResult` (class)
Aggregated result of a batch Smart Analysis run.
- `Depth` (`AnalysisDepth`) — Depth used.
- `Mode` (`SmartBatchMode`) — Whether all files or 3 representative files were probed.
- `MetricName` (`string`) — `"VMAF"` or `"SSIM"`.
- `TotalTargetFiles` (`int`) — Number of targeted items in queue.
- `SampledIndices` (`IReadOnlyList<int>`) — Indices of items actually probed.
- `FileResults` (`IReadOnlyList<SmartFileAnalysisResult>`) — Results ordered by `ItemId`.
- `SharedOptions` (`IReadOnlyList<SmartAnalysisCandidate>`) — Aggregated consensus options suitable for `Apply One Setting to All` across analyzed files.
- `RecommendedSharedIndex` (`int`) — Default recommended index in `SharedOptions` (`-1` if none).
- `SkippedCount` (`int`) — Count of non-video / unprobeable items skipped.

### `SmartAnalysisProgress` (class)
Live UI progress update emitted before/during each file and candidate probe.
- `CurrentFileIndex` (`int`) — 1-based sampled file index.
- `TotalFiles` (`int`) — Total sampled files.
- `CurrentFileName` (`string`) — Active filename.
- `CurrentCandidateIndex` (`int`) — 1-based candidate index within file (`0` during extraction).
- `TotalCandidates` (`int`) — Total planned candidates for current file.
- `StageLabel` (`string`) — Concise status line (for example `"Extracting lossless sample slices..."` or `"Probing libsvtav1 CRF 34 (MKV)..."`).
- `PercentComplete` (`int`) — Clamped `0..100` aggregate progress.

## UI Entities (`AliHaFFMPEG`)

### `QueueItem` (extended in `AliHaFFMPEG/ConversionItem.cs`)
Existing fields preserved identically, plus session-only override metadata:
- `OverrideSettings` (`Core.ConversionSettings`) — Optional cloned per-file encoding configuration (`null` uses global inspector settings).
- `OverrideLabel` (`string`) — Concise queue status badge tag (for example `"SVT-AV1 MKV"`), displayed as `"Pending [SVT-AV1 MKV]"` when non-empty.
- `OverrideSummaryTooltip` (`string`) — Optional measured summary appended to tooltip (`"Smart Analyze: ~42.1 MB (-64%), VMAF 94.2, ~18s"`).

### Validation & State Transitions
- **Queue Item Override State**:
  - `No Override` (`OverrideSettings == null`) -> `Apply Per-File` sets cloned `OverrideSettings`, `OverrideLabel`, and `OverrideSummaryTooltip` -> Queue row refreshes `Status`, `Est. / Output` (using `OverrideSettings`), and `ToolTipText`; `btnClearOverrides.Enabled = true`.
  - `Has Override` -> `Clear Custom` or `Apply One Setting to All` clears `OverrideSettings = null`, `OverrideLabel = null`, `OverrideSummaryTooltip = null` -> Queue row recalculates `Est. / Output` from global inspector settings.
- **Persistence Isolation**: `OverrideSettings` is strictly session-scoped to `QueueItem` in memory and never alters `presets.json` or `settings.json` schemas.
