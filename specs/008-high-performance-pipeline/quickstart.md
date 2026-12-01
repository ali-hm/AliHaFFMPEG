# Quickstart Validation Guide: High-Performance Encoding Pipeline

**Feature**: `008-high-performance-pipeline`
**Date**: 2026-11-29

## Prerequisites

- Windows 10/11 x64 desktop session with .NET 10 SDK (`dotnet --version`)
- `ffmpeg.exe` and `ffprobe.exe` (BtbN GPL build with `libsvtav1`, `libx265`, `libvmaf`, `zscale`, `tonemap`, `loudnorm`, `libvvenc`) on `PATH` or next to `AliHaFFMPEG.exe`

## Standard Build & Test Gate (Required After Every Phase)

```powershell
dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
dotnet test AliHaFFMPEG.UiTests -c Release --no-build
```

All builds and tests must report `0` warnings and `0` failures.

---

## Phase Validation Scenarios

### Phase 1 Validation (Concurrency & Probe Acceleration)
1. **Unit checks (`AliHaFFMPEG.Core.Tests`)**:
   - `ResolveAutoConcurrency` scales properly across core counts and software vs GPU workloads.
   - `IsGpuSessionLimitError` detects NVENC/QSV session errors cleanly.
   - `QualityOptimizer.BuildMetricCompareArgs` emits `libvmaf=n_threads=...` and `n_subsample=...` for `Quick`/`Balanced` and omits redundant `scale2ref` when matching dimensions.
2. **Live UI / Performance check (`AliHaFFMPEG.UiTests` + manual benchmark)**:
   - Queue 4 synthetic 1080p clips, select `Workers = 2` (or `Auto`), run Convert, verify concurrent `Converting...` progress, isolated per-item log files in `ALIHA_DATA_DIR\logs`, and clean mid-run Stop canceling all active workers with `0` orphaned `ffmpeg.exe` processes.
   - Run `Smart Analyze` (`Balanced`) on a 1080p clip and verify wall-clock time drops >= 2.5x vs baseline while producing valid Pareto winners (`Balanced`, `Smallest Good Size`, `High Quality`).

### Phase 2 Validation (Zero-Copy GPU Pipeline & Rate Control)
1. **Unit checks (`AliHaFFMPEG.Core.Tests`)**:
   - `CommandBuilder.BuildArguments` with `EncoderCapabilities` injects `-hwaccel cuda -hwaccel_output_format cuda` + `scale_cuda` (or `scale_qsv` / `vpp_amf`) when scaling without CPU-only filters, and omits GPU decode/scale when CPU `-vf yadif` or `ForceCpu` is active.
   - `CommandBuilder` emits `-multipass fullres` for NVENC VBR/TargetSize, `-rc qvbr -qvbr_quality_level ... -quality ...` for AMF (when capability enabled), and `-extbrc 1 -look_ahead_depth 40` (without `-look_ahead` on HEVC/AV1 QSV) for Intel Quick Sync.
   - Existing calls without `EncoderCapabilities` preserve 100% backward-compatible test assertions.
2. **Hardware/Fallback check**:
   - On a system with NVENC/QSV/AMF GPU, run a 4K-to-1080p GPU transcode and verify output dimensions + speedup.
   - Simulate/trigger an incompatible stream on GPU decode and confirm single automatic retry succeeds via CPU decode fallback.

### Phase 3 Validation (HDR, Bloat Guard, Loudness & Codecs)
1. **Unit checks (`AliHaFFMPEG.Core.Tests`)**:
   - `MediaInfoReader` parses `ColorPrimaries`, `ColorSpace`, `ColorTransfer`, and `IsHdr`.
   - `CommandBuilder` preserves BT.2020/PQ/HLG metadata on 10-bit HEVC/AV1 and injects `zscale` + `tonemap=hable` on 8-bit SDR output when `HdrMode == Auto` (and omits when `DisableToneMapping`).
   - `CommandBuilder.ParseLoudnormJson` parses EBU R128 pass-1 metrics and builds accurate pass-2 `measured_*` linear filter args.
   - `EncoderCatalog` + `CommandBuilder` handle `libvvenc` (`-qp`, `-preset`) and `h264_mf`/`hevc_mf`/`av1_mf` (`-rate_control`, `-quality`, `-hw_encoding`).
2. **Live UI check (`AliHaFFMPEG.UiTests`)**:
   - Enable `Keep original if larger`, convert an already tiny/high-CRF clip at low CRF (`CRF 10`), verify staged temp file is deleted, source remains intact, and queue item finishes as `KeptOriginal`.
   - Convert an HDR10 synthetic clip (`color=...` with `smpte2084` / `bt2020` tags) to 8-bit `libx264` and verify `ffprobe` confirms output color transfer is `bt709`.

### Phase 4 Validation (Chunked Parallelism & Queue Recovery)
1. **Unit & live ffmpeg checks**:
   - `CanUseChunkedEncoding` validates duration, keyframe count, codec eligibility, and stateful filter exclusions.
   - Encode a 60s+ multi-GOP clip with `ChunkedParallel` + `libx265` across 2+ workers; verify concatenated output plays smoothly with matching audio/video duration (`ffprobe` diff `< 50ms`) and `0` leftover `aliha_chunks_*` directories.
2. **Recovery check (`AliHaFFMPEG.UiTests`)**:
   - Queue 2 files (or start chunked conversion), stop mid-batch so `queue-state.json` persists, relaunch app, verify `Restore` prompt restores queue cleanly without duplicating completed items/chunks, and verify `Discard` removes `queue-state.json` + temp chunks.
