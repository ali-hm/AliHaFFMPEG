# Data Model: Queue Output Size Estimation & Responsive Workbench

**Feature**: `006-queue-size-estimate`
**Date**: 2026-11-28

## 1. Core Models (`AliHaFFMPEG.Core`)

### `OutputSizeEstimate` (in `CommandBuilder.cs`)

Immutable result produced by `CommandBuilder.EstimateOutputSize(ConversionSettings settings, MediaInfo source)`:

| Property | Type | Meaning |
|---|---|---|
| `EstimatedBytes` | `long` | Projected output size in bytes (`>= 1024`). |
| `IsApproximate` | `bool` | `true` for CRF, Auto Optimal, GIF, lossless intermediate, or trimmed copy heuristics; `false` for deterministic Target Size, Bitrate, CBR/PCM audio, or exact stream copy. |
| `FormattedSize` | `string` | Human-readable display label formatted with `CultureInfo.InvariantCulture` (for example `"~14.2 MB"` when approximate, `"25 MB"` when deterministic). |

## 2. UI Queue Model (`AliHaFFMPEG`)

### `QueueItem` (extended in `AliHaFFMPEG/ConversionItem.cs`)

Existing properties preserved unchanged; additive nullable byte tracking properties added:

| Property | Type | Meaning |
|---|---|---|
| `InputSizeBytes` | `long?` | Cached source file size in bytes (from `SourceInfo.FileSizeBytes` or `FileInfo`). |
| `OutputSizeBytes` | `long?` | Measured output file size in bytes recorded upon successful completion (`QueueStatus.Done`). |
| `ProbeAttempted` | `bool` | Distinguishes unprobed pending rows (`...`) from rows where `ffprobe` returned unavailable (`-`). |

### State Transitions for `lstQueue` Row (`Est. / Output` Column)

1. **Queued (`Pending`, `SourceInfo == null`, `!ProbeAttempted`)**: Shows `...` while queued for background probe (or `-` when `ffprobe` is missing).
2. **Queued (`Pending`, `SourceInfo != null`)**: Shows `CommandBuilder.EstimateOutputSize(activeSettings, item.SourceInfo)?.FormattedSize ?? "-"` and recalculates automatically whenever any setting changes.
3. **Queued (`Pending`, `ProbeAttempted && SourceInfo == null`)**: Shows `-`.
4. **Converting (`Converting`)**: Keeps latest estimate (or `...`) during encoding.
5. **Completed (`Done`, `OutputSizeBytes > 0`)**: Shows compact actual output size and savings delta against `InputSizeBytes` (for example `"14.2 MB (-52%)"` or `"14.2 MB (+4%)"`); immune to later settings changes.
6. **Failed / Canceled**: Clears or retains `"-"`, unless retrying resets `Status` to `Pending`.
