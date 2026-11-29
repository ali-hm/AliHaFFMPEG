# Contracts: Smart Multi-Setting Analysis Core & UI

**Feature**: `007-smart-batch-analysis`
**Date**: 2026-11-29

## 1. `AliHaFFMPEG.Core.ConversionSettings` Additive Extension

```csharp
public ConversionSettings Clone()
```
- Returns a shallow-cloned `ConversionSettings` instance copying all existing fields cleanly without mutating the source instance.
- All existing constructors, properties, and `presets.json` / `MyPreset` serialization behavior remain untouched.

## 2. `AliHaFFMPEG.Core.QualityOptimizer` Additive Public APIs

Existing `FindOptimalCrfAsync`, `GetTargetThreshold`, `GetSearchBounds`, `ComputeSampleOffsets`, `ParseVmafScore`, `ParseSsimScore`, `BuildMetricCompareArgs`, and `BuildProbeExtraArgs` remain 100% unchanged in signature and behavior.

New additive APIs on `QualityOptimizer`:

```csharp
public static IReadOnlyList<int> SelectRepresentativeIndices(
    IReadOnlyList<MediaInfo> items,
    int maxSamples = 3);

public static IReadOnlyList<SmartAnalysisCandidate> PruneDominatedCandidates(
    IReadOnlyList<SmartAnalysisCandidate> rawCandidates,
    bool useVmaf,
    long? sourceFileSizeBytes);

public static IReadOnlyList<SmartAnalysisCandidate> BuildSharedConsensusOptions(
    IReadOnlyList<SmartFileAnalysisResult> fileResults,
    bool useVmaf);

public static Task<SmartBatchAnalysisResult> AnalyzeBatchOptionsAsync(
    string ffmpegPath,
    string ffprobePath,
    IReadOnlyList<SmartAnalysisInput> inputs,
    ConversionSettings baseSettings,
    AnalysisDepth depth,
    SmartBatchMode mode,
    IReadOnlyCollection<string> availableEncoders,
    IReadOnlyCollection<string> workingHardwareEncoders,
    bool useVmaf,
    IProgress<SmartAnalysisProgress> progress = null,
    IProgress<string> logProgress = null,
    CancellationToken ct = default);
```

### Contract Guarantees
1. **Validation**: Throws `ArgumentException` when `ffmpegPath` is missing/empty, `ArgumentNullException` when `inputs` or `baseSettings` is `null`.
2. **Isolation**: Never references `System.Windows.Forms` or mutates `baseSettings`. Each candidate holds its own cloned `ConversionSettings`.
3. **Resilience**: Non-video items (`!HasVideoStream` or `IsStillImage`), missing files, or failed `ffprobe` items produce `SmartFileAnalysisResult { Skipped = true, SkipReason = ... }` rather than failing the whole batch. Individual codec probe failures are skipped cleanly while retaining remaining valid candidates.
4. **Pareto Dominance Rule**: Candidate `A` strictly dominates `B` when `A.EstimatedOutputBytes <= B.EstimatedOutputBytes`, `A.QualityScore >= B.QualityScore` (within `0.05` VMAF / `0.0005` SSIM tie tolerance only when strictly better on another axis), and `(A.EstimatedEncodeSeconds ?? double.MaxValue) <= (B.EstimatedEncodeSeconds ?? double.MaxValue)`, with at least one strict advantage.
5. **Cancellation & Temp Cleanup**: On cancellation (`ct`) or error, every spawned child `ffmpeg`/`ffprobe` process is terminated via `ProcessRunner.CaptureAsync` and all temporary `aliha_smart_*` sample directories are deleted in `finally` blocks.

## 3. UI & Accessibility Contract (`AliHaFFMPEG`)

### Queue Header Controls (`MainForm.Designer.cs` inside `tlpQueueHeader`)
| Control Name | Type | AccessibleName | Behavior |
|---|---|---|---|
| `btnSmartAnalyze` | `ModernButton` | `"Smart analyze queue settings"` | Text `"Smart &Analyze"`. Enabled when `!converting && !_encoderDetecting && _queue.Count > 0`. Targets `lstQueue.SelectedItems` if any are selected, otherwise all `_queue` items. |
| `btnClearOverrides` | `ModernButton` | `"Clear per-file custom settings"` | Text `"Clear C&ustom"`. Enabled when `!converting && _queue.Any(x => x.OverrideSettings != null)`. Clears overrides on selected overridden items (if any selected item has an override) or all items otherwise. |

### `SmartAnalysisForm` Modal Contract (`AliHaFFMPEG/SmartAnalysisForm.cs`)
- Inherits `Form`, themed with `WorkbenchTheme.ApplyForm` + `AppIcon.Apply` + `SystemEvents.UserPreferenceChanged` subscription/unsubscription in `Dispose(bool)`.
- `AcceptButton` and `CancelButton` set cleanly so `Enter` and `Escape` work natively.
- Required `Name` / `AutomationId` and `AccessibleName` identifiers:
  - `cmbDepth` (`ModernComboBox`, `"Analysis depth"`): `Quick`, `Balanced (Recommended)`, `Thorough` (default index `1`).
  - `cmbBatchStrategy` (`ModernComboBox`, `"Batch sampling strategy"`): visible & enabled when target items `> 5` (`Sample 3 representative files (shared setting)` vs `Analyze all N files individually`); disabled/hidden when `<= 5`.
  - `btnStartAnalyze` (`ModernButton`, `"Start or stop smart analysis"`): toggles `Start Analysis` / `Cancel Analysis` (Primary CTA while idle).
  - `prgAnalysis` (`ModernProgressBar`, `"Smart analysis progress"`).
  - `lblAnalysisStatus` (`Label`, concise live stage/warning/already-compact readout).
  - `lvFiles` (`ModernListView`, `"Analyzed files"`, columns: `File`, `Input Size`, `Selected Option`, `Est. Output`, `Quality`, `Est. Time`, `Status`).
  - `lvOptions` (`ModernListView`, `"Candidate options for selected file"`, columns: `Recommendation`, `Settings`, `Est. Output`, `Ratio`, `Quality`, `Est. Time`).
  - `btnApplyPerFile` (`ModernButton`, `"Apply selected option per file"`): returns per-file chosen candidate mappings to `MainForm` without modifying global inspector tabs.
  - `btnApplyShared` (`ModernButton`, `"Apply one shared setting to all files"`): applies chosen consensus option (`SharedOptions` or active option) to global inspector tabs and clears per-file overrides.
  - `btnCancelClose` (`ModernButton`, `"Close smart analysis dialog"`): cancels any active probe or closes modal cleanly with `DialogResult.Cancel`.
- Output result properties exposed cleanly to `MainForm`:
  - `AppliedAction` (`SmartApplyAction`: `None`, `ApplyPerFile`, `ApplySharedToAll`)
  - `PerFileSelections` (`IReadOnlyDictionary<QueueItem, SmartAnalysisCandidate>`)
  - `SharedSelection` (`SmartAnalysisCandidate`)
