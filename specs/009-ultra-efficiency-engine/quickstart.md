# Quickstart Validation Guide (`009-ultra-efficiency-engine`)

**Date**: 2026-12-01  
**References**: [spec.md](spec.md), [plan.md](plan.md), [data-model.md](data-model.md), [contracts/engine-contracts.md](contracts/engine-contracts.md)

## Prerequisites

- .NET 10 SDK (`dotnet --version` >= 10.0) on Windows 10/11 x64.
- Modern `ffmpeg.exe` + `ffprobe.exe` (FFmpeg 7.1+ / 8.x+ with `xpsnr`, `libplacebo`, `scdet`, `libvmaf`) accessible to `AliHaFFMPEG` and `AliHaFFMPEG.UiTests`.
- Optional (for live Phase 6 hardware runs): NVIDIA/Intel/AMD GPU + Rigaya `NVEncC64.exe` / `QSVEncC64.exe` / `VCEEncC64.exe` (offline unit tests and mock-handler integration tests validate all Phase 6 security, download, routing, and fallback paths without requiring external binaries).

## Standard Build & Validation Commands

```powershell
dotnet build AliHaFFMPEG.sln -c Release
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
dotnet test AliHaFFMPEG.UiTests -c Release --no-build
dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended
```

## Phase-by-Phase End-to-End Verification Scenarios

### Phase 1 - OS Scheduler, Thread Budgeting & GPU Buffers (`US1`-`US3`)
1. Verify `ProcessRunner.ApplyExecutionScheduling` applies `Normal` priority by default (plus EcoQoS opt-out on Win11+) and switches to `BelowNormal` when `BackgroundMode` is checked and persisted in `settings.json`.
2. Verify `CommandBuilder.BuildArguments` with `concurrentWorkers = 4` emits `lp=1` for `libsvtav1` (no `-threads`), `pools=...:frame-threads=1` for `libx265` (no `-threads`), bounded `-threads` for `libx264`, and bounded `-filter_threads`, while respecting user overrides in `ExtraArgs`.
3. Verify GPU pipelines emit `-extra_hw_frames 24`, output `-thread_queue_size 256`, zero-copy `p010le` on 10-bit CUDA/QSV, and selectable NVENC UHQ / temporal filter (`-tf_level 4 -bf 4`) / `-split_encode_mode forced` with single conservative retry on driver error.

### Phase 2 - GPU HDR Tone-Mapping, Vulkan/D3D12 & Hybrid Decode (`US4`-`US5`)
1. Convert a 10-bit HDR10 clip to 8-bit SDR and verify `libplacebo` (`tonemapping=bt.2390:peak_detect=true`) runs ahead of CPU `zscale` when supported, outputs valid `bt709` SDR, and falls back to CPU `zscale` on simulated GPU failure.
2. Verify `vpp_qsv=tonemap=1` is bypassed when `HasHdrMasteringMetadata == false`.
3. Verify `*_vulkan` and `*_d3d12va` encoders are discovered when supported, GPU deinterlace selects `bwdif_cuda`/`bwdif_vulkan`/`deinterlace_qsv`/`deinterlace_d3d12`, and `>= 1440p` slow software encodes emit `-hwaccel <api>` without `-hwaccel_output_format`.

### Phase 3 - Zero-Disk Direct-Seek Chunking, LPT & Packet Keyframes (`US6`)
1. Run `MediaInfoReader.GetKeyframeTimestampsAsync` on a 60s+ test clip and verify packet-header scan finds all keyframes cleanly and faster than frame decoding.
2. Run `Fast Keyframe` chunked encoding on a seekable 62s MP4 clip: confirm zero `src_*.mkv` copies are created in `aliha_chunks_*`, confirm LPT dispatch order, confirm output A/V sync within 50 ms, and test `Restore` / `Discard` crash recovery with direct-seek `ChunkSpans`.

### Phase 4 - `XPSNR`, Odd VMAF, 4K VMAF, Loudnorm `-ar`, 10-Bit SDR & MP4 Layout (`US7`-`US8`)
1. Run Smart Analysis in `Quick` (`Auto` metric -> `XPSNR`), `Balanced` (`VMAF` with odd `n_subsample=3`), and `Thorough` (`n_subsample=1`), verifying `scale=rw:rh`, `-an -sn -dn`, and `vmaf_4k_v0.6.1` for `> 1440p`.
2. Run two-pass loudnorm on a 48 kHz clip and verify output stream `sample_rate` is `48000` (not `192000`).
3. Verify `libsvtav1` Auto pixel format defaults to `yuv420p10le` + `tune=0:enable-variance-boost=1`; verify `libx265` stays 8-bit by default and enables `yuv420p10le` + `aq-mode=3` + smart SAO when `PerceptualHevc` is toggled.
4. Export MP4 under `PreReservedFastStart` (`-moov_size`), `Fragmented`, and `LocalStandard` and verify playable outputs via `ffprobe`.

### Phase 5 - Scene-Cut Chunking, Per-Scene Target Quality & Worker Benchmark (`US9`)
1. Generate a multi-scene 60s+ clip (alternating static and complex scenes), run `Scene-Cut` and `Scene-Cut + Target Quality`, verify scene cuts align with transitions, verify distinct per-scene CRFs logged, and confirm seamless concatenation (`< 50ms` A/V delta).
2. Run Worker Benchmark on a short clip and verify bounded recommendation (`1..4`) without modifying queued files.

### Phase 6 - Optional Rigaya Turbo GPU Backends (`US10`)
1. Verify default unconfigured behavior routes 100% of jobs to FFmpeg with zero prompts and disables Rigaya download actions for GPU vendors not detected on the host.
2. Verify `NativeGpuBackend` unit tests covering: strict `Path.IsPathFullyQualified` trust boundary, GitHub release `sha256:` parsing and fail-closed checksum rejection, zip-slip / 2000-entry / 1 GB archive rejection, hardware-gated vendor enablement, CLI translation (`--avhw`, `--vpp-libplacebo-tonemapping`, `--parallel`, `--hyper-mode`, `--smart-access-video`), progress parsing, and automatic FFmpeg fallback on unsupported jobs or init failure.
3. Verify live FlaUI UI test covering Phase 1-6 controls, persistence, layout containment, accessibility, and fallback flow.
