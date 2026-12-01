# Data Model: High-Performance Encoding Pipeline and Hardware Optimization

**Feature**: `008-high-performance-pipeline`
**Date**: 2026-11-29

All extensions preserve backward compatibility with existing `presets.json`, `settings.json`, `ConversionSettings`, and `QueueItem` consumers via additive nullable/defaulted properties.

---

## 1. Core Enums & Settings Extensions (`AliHaFFMPEG.Core`)

### `WorkerConcurrencyMode` (enum, Phase 1)
- `Auto = 0` - Workload-aware concurrency (`1-2` for heavy CPU software encodes by core count; `2-3` for GPU or stream-copy workloads).
- `One = 1` - Strict serial execution (`1` worker).
- `Two = 2` - Up to `2` concurrent workers.
- `Three = 3` - Up to `3` concurrent workers.
- `Four = 4` - Up to `4` concurrent workers.

### `HardwarePipelineMode` (enum, Phase 2)
- `Auto = 0` - Enable zero-copy GPU decode and GPU scaling in VRAM when filters/codec allow, with automatic single retry on CPU if runtime GPU decode fails.
- `ForceCpu = 1` - Always decode and filter on CPU before uploading frames to GPU encoder (or software encode).

### `HdrHandlingMode` (enum, Phase 3)
- `Auto = 0` - Preserve 10-bit + BT.2020/PQ/HLG metadata on 10-bit capable codecs, and auto-tone-map HDR to BT.709 SDR on 8-bit outputs.
- `DisableToneMapping = 1` - Preserve HDR metadata on 10-bit when possible, but do not insert HDR-to-SDR tone-mapping filter on 8-bit outputs.

### `ConversionSettings` (extended in `AliHaFFMPEG.Core/ConversionSettings.cs`)
Additive properties (defaulted so existing callers/presets behave identically):
- `HardwarePipelineMode HardwarePipeline { get; set; } = HardwarePipelineMode.Auto;` (Phase 2)
- `HdrHandlingMode HdrMode { get; set; } = HdrHandlingMode.Auto;` (Phase 3)
- `bool TwoPassLoudnorm { get; set; }` (Phase 3, default `false`)
- `bool ChunkedParallel { get; set; }` (Phase 4, default `false`)

### `MyPreset` (extended in `AliHaFFMPEG.Core/MyPreset.cs`)
Additive nullable JSON properties for `presets.json` compatibility:
- `public string HardwarePipeline { get; set; }` (optional `"Auto"` | `"ForceCpu"`, Phase 2)
- `public string HdrMode { get; set; }` (optional `"Auto"` | `"DisableToneMapping"`, Phase 3)
- `public bool? TwoPassLoudnorm { get; set; }` (Phase 3)
- `public bool? ChunkedParallel { get; set; }` (Phase 4)

### `MediaInfo` (extended in `AliHaFFMPEG.Core/MediaInfoReader.cs`, Phase 3)
- `public string ColorPrimaries { get; set; }` (e.g., `"bt2020"`, `"bt709"`)
- `public string ColorSpace { get; set; }` (e.g., `"bt2020nc"`, `"bt709"`)

### `EncoderCapabilities` (added to `AliHaFFMPEG.Core/EncoderCatalog.cs`, Phase 2 & 3)
Lightweight immutable capability record populated once during `RefreshEncodersAsync`:
- `HashSet<string> AvailableEncoders`
- `HashSet<string> AvailableFilters` (checks `libvmaf`, `scale_cuda`, `scale_qsv`, `vpp_amf`, `zscale`, `tonemap`, `libplacebo`, `loudnorm`)
- `HashSet<string> AvailableHwAccels` (`cuda`, `qsv`, `d3d11va`, `amf`)
- `List<string> WorkingHardwareEncoders`
- `bool SupportsVmafThreads` (verified from `ffmpeg -h filter=libvmaf`)

### `LoudnormStats` (added to `AliHaFFMPEG.Core/MediaInfoReader.cs` or `CommandBuilder.cs`, Phase 3)
Parsed JSON telemetry from pass-1 `loudnorm=print_format=json`:
- `double InputI`, `double InputTp`, `double InputLra`, `double InputThresh`, `double TargetOffset`

---

## 2. UI Persistence & Queue State (`AliHaFFMPEG`)

### `UiSettings` (extended in `AliHaFFMPEG/MainForm.cs`, stored in `settings.json`)
Additive properties:
- `public string WorkerConcurrency { get; set; }` (`"Auto"` default, `"1"`..`"4"`, Phase 1)
- `public string HardwarePipeline { get; set; }` (`"Auto"` default, `"ForceCpu"`, Phase 2)
- `public string HdrMode { get; set; }` (`"Auto"` default, `"DisableToneMapping"`, Phase 3)
- `public bool? KeepOriginalIfLarger { get; set; }` (default `false`, Phase 3)
- `public bool? ChunkedParallel { get; set; }` (default `false`, Phase 4)

### `QueueStatus` (extended in `AliHaFFMPEG/ConversionItem.cs`)
- Existing: `Pending`, `Converting`, `Done`, `Failed`, `Canceled`
- Phase 3 addition: `KeptOriginal` (completed cleanly with bloat guard keeping original rather than writing larger output; renders with explicit `"Kept original..."` text and neutral/green status).

### `QueueItem` (extended in `AliHaFFMPEG/ConversionItem.cs`)
Existing fields kept intact, plus per-worker execution state (Phase 1) and chunk resume state (Phase 4):
- `string ResultSummary { get; set; }`
- `string ChunkWorkDir { get; set; }` (Phase 4 temp folder path for segment resume/cleanup)
- `int CompletedChunkCount { get; set; }` / `int TotalChunkCount { get; set; }` (Phase 4 live chunk progress)
- `bool IsRetryingAfterFallback { get; set; }` (Phase 1/2 guard against infinite retry loops)

---

## 3. Persistent Queue & Chunk Checkpoint Manifest (Phase 4)

Stored atomically under `MainForm.PresetsDir` (`queue-state.json`):

```json
{
  "version": 1,
  "updatedUtc": "2026-11-29T12:00:00Z",
  "chunkTempDirs": ["C:\\Users\\...\\AppData\\Local\\Temp\\aliha_chunks_..."],
  "items": [
    {
      "inputPath": "D:\\Videos\\movie.mkv",
      "outputPath": "D:\\Out\\movie_conv.mp4",
      "status": "Pending",
      "overrideLabel": "SVT-AV1 MKV",
      "overrideSummaryTooltip": "...",
      "overrideSettings": { ... },
      "chunkCheckpoint": {
        "workDir": "C:\\Users\\...\\Temp\\aliha_chunks_...",
        "totalSegments": 12,
        "completedSegmentIndices": [0, 1, 2, 3],
        "segmentFiles": ["seg_0000.mkv", "..."]
      }
    }
  ]
}
```

### State Transitions (Queue & Chunk Recovery)
- **Idle / Add / Remove / Override Edit**: Writes `queue-state.json` whenever queue contains unfinished items.
- **Conversion Complete (all `Done` / `KeptOriginal`)**: Clears `queue-state.json` and deletes temp chunk folders.
- **Startup with existing `queue-state.json`**:
  - Unfinished items (`Pending`, `Converting` -> reset to `Pending` on restore, or partial `chunkCheckpoint`) trigger one startup prompt: `Restore` vs `Discard`.
  - `Restore` loads items into `lstQueue`, validates missing paths (`Failed`: `"Source file missing"`), and reuses valid completed chunk files on next `Convert`.
  - `Discard` removes `queue-state.json` and deletes all tracked `chunkTempDirs`.
