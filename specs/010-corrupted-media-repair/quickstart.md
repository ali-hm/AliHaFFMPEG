# Validation Quickstart: Corrupted Media Repair

**Feature**: [spec.md](file:///d:/projects/AliHaFFMPEG/specs/010-corrupted-media-repair/spec.md) | **Date**: 2026-12-02

## Prerequisites

- `.NET 10` SDK on Windows 10/11
- External `ffmpeg.exe` and `ffprobe.exe` resolved by `FfmpegLocator` (for live integration and FlaUI desktop tests)

## Validation Scenarios

1. **Core Build & Headless Repair Tests (`AliHaFFMPEG.Core.Tests`)**
   - Command:
     `dotnet build AliHaFFMPEG.sln -c Release`
     `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build`
   - Covers:
     - Diagnosis classification across zeroed payload, truncated `moov`-less MP4, container damage, poisoned stream, and missing source.
     - Tier 1/Tier 2/Tier 3 command builder invariants (`_repaired` naming, non-destructive source preservation, `aresample=async=1:first_pts=0`, `h264_mp4toannexb` / `hevc_mp4toannexb`, `ArgumentList` tokens).
     - Synthetic ISO BMFF `ftyp`/`moov`/`mdat` parsing (`avcC`, `hvcC`), malformed cyclic/oversized/zero-size header bounds rejection, open-ended `mdat` (`size == 0`) scanning, and `moov`-less H.264 & HEVC payload carving round-trips verified with `ffmpeg`/`ffprobe` when available.

2. **Live Desktop Click-Through Verification (`AliHaFFMPEG.UiTests`)**
   - Command:
     `dotnet test AliHaFFMPEG.UiTests -c Release --no-build --filter "FullyQualifiedName~ClickThrough_CorruptedMediaRepair"`
   - Covers:
     - Dropping/adding a damaged file into `MainForm`, non-blocking queue alert banner appearance, launching `RepairMediaForm`.
     - Tier 1 lossless repair on a damaged MP4/MKV clip (verifying source hash untouched and `_repaired.mkv` created cleanly).
     - Headerless (`moov` stripped) MP4 diagnosis (`Needs Reference Clip`), supplying a healthy reference MP4, completing reference recovery, and verifying playable output.
     - Dialog layout containment across sizes, `TabIndex` navigation, `Escape` close, and `settings.json` persistence of repair defaults.

3. **Full Suite & Static Analyzer Gate**
   - Commands:
     `dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended --no-incremental`
     `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build`
     `dotnet test AliHaFFMPEG.UiTests -c Release --no-build --verbosity normal`
