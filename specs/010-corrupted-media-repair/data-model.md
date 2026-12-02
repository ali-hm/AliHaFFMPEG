# Data Model: Corrupted Media Repair and Missing-Index Recovery

**Feature**: [spec.md](file:///d:/projects/AliHaFFMPEG/specs/010-corrupted-media-repair/spec.md) | **Date**: 2026-12-02

## Core Domain Types (`AliHaFFMPEG.Core/MediaRepair.cs`)

### Enumerations

```csharp
public enum RepairFailureKind
{
    Healthy,
    ContainerOrTimestampDamage,
    StreamOrFrameCorruption,
    PoisonedSecondaryTrack,
    MissingMoovAtom,
    UnrecoverableOrNonMedia,
    SourceMissingOrUnreadable
}

public enum RepairTier
{
    Auto,
    Tier1LosslessRemux,
    Tier2TolerantReencode,
    Tier3StreamSalvage,
    ReferenceMoovRecovery
}

public enum RepairOutcomeStatus
{
    RepairedLossless,
    RepairedReencoded,
    SalvagedPartial,
    NeedsReferenceClip,
    Unrecoverable,
    Canceled
}

public enum RepairContainer
{
    Mkv,
    Mp4,
    Mov
}
```

### Value & Result Models

- **`RepairDiagnosis`**
  - `string InputPath` (validated full source path)
  - `long FileSizeBytes` (`>= 0`)
  - `RepairFailureKind FailureKind`
  - `bool RequiresReferenceClip` (`true` when `FailureKind == MissingMoovAtom`)
  - `bool IsRecoverable` (`false` for `UnrecoverableOrNonMedia` or `SourceMissingOrUnreadable`)
  - `bool HasPlayableVideo`
  - `bool HasPlayableAudio`
  - `int VideoStreamCount`
  - `int AudioStreamCount`
  - `int SubtitleStreamCount`
  - `string DetectedVideoCodec` (`"h264"`, `"hevc"`, etc.)
  - `string DetectedAudioCodec`
  - `string ProbeErrorSummary` (concise single-line stderr diagnostic)
  - `RepairTier RecommendedTier`
  - `string UserSummary` (human-readable diagnosis string, zero em/en dashes)

- **`RepairOptions`**
  - `RepairTier RequestedTier` (default `RepairTier.Auto`)
  - `RepairContainer TargetContainer` (default `RepairContainer.Mkv`)
  - `string DestinationFolder` (optional; defaults to source parent directory)
  - `string ReferenceFilePath` (required when running `ReferenceMoovRecovery` or repairing `MissingMoovAtom`)
  - `int VideoCrf` (clamped `0..51`, default `20`, used only in Tier 2/3 re-encode fallback)
  - `string VideoEncoder` (optional; defaults to `"libx264"` when available)
  - `bool PreferPreserveSubtitles` (default `true`)

- **`RepairProgress`**
  - `RepairTier ActiveTier`
  - `string StageLabel` (e.g. `"Diagnosing..."`, `"Tier 1: Lossless Remux"`, `"Tier 2: Tolerant Re-encode"`, `"Tier 3: Stream Salvage"`, `"Reference Recovery"`, `"Verifying output..."`)
  - `double? Percent` (`0..100` when duration is known, `null` when indeterminate)
  - `string LogLine` (single status/ffmpeg log line)

- **`RepairVerificationResult`**
  - `bool IsPlayable`
  - `long OutputSizeBytes`
  - `bool HasVideoStream`
  - `bool HasAudioStream`
  - `double? DurationSeconds`
  - `int DecodedProbePackets`
  - `string FailureReason`

- **`RepairResult`**
  - `string InputPath`
  - `string OutputPath` (null/empty if failed, needs reference, or canceled)
  - `RepairOutcomeStatus Status`
  - `RepairTier? WinningTier`
  - `IReadOnlyList<RepairTier> AttemptedTiers`
  - `RepairDiagnosis Diagnosis`
  - `RepairVerificationResult Verification`
  - `IReadOnlyList<string> Warnings` (non-empty on partial salvage or fallback notices)
  - `string Summary`
  - `string CommandPreview`
  - `string Log`

- **`ReferenceStreamProfile`**
  - `string VideoCodec` (`"h264"` or `"hevc"`)
  - `int NalLengthSize` (`1`, `2`, or `4`)
  - `IReadOnlyList<byte[]> ParameterSets` (raw NAL units: `[SPS..., PPS...]` for H.264; `[VPS..., SPS..., PPS...]` for HEVC)
  - `int Width` (`> 0`)
  - `int Height` (`> 0`)
  - `double Fps` (`> 0`, clamped `[1.0, 240.0]`, default `30.0`)
  - `string AudioCodec` (nullable)
  - `int AudioSampleRate` (`0` if absent)
  - `int AudioChannels` (`0` if absent)
  - `byte[] AudioSpecificConfig` (optional raw `esds` config bytes)

## WinForms View & Persistence Extensions

- **`AliHaFFMPEG/ConversionItem.cs` (`QueueItem`)**
  - Additive runtime-only property: `public Core.RepairDiagnosis RepairDiagnosis { get; set; }` (`null` until background probe classifies broken media; never serialized into `queue-state.json` unless needed, preserving full `QueueRecoveryManifest` compatibility).

- **`AliHaFFMPEG/MainForm.cs` (`UiSettings`)**
  - Additive nullable strings preserving existing `settings.json` compatibility:
    - `public string LastRepairTier { get; set; }`
    - `public string LastRepairContainer { get; set; }`
    - `public string LastRepairReferencePath { get; set; }`
