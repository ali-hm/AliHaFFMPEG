# Implementation Plan: Corrupted Media Repair and Missing-Index Recovery

**Branch**: `master` (spec directory `specs/010-corrupted-media-repair`) | **Date**: 2026-12-02 | **Spec**: [spec.md](file:///d:/projects/AliHaFFMPEG/specs/010-corrupted-media-repair/spec.md)

**Input**: Feature specification from `specs/010-corrupted-media-repair/spec.md`

## Summary

Add a non-destructive, diagnosis-first Corrupted Media Repair capability across `AliHaFFMPEG.Core` and `AliHaFFMPEG`. Media repair inspects candidate files via fast byte screening + `ffprobe` classification (`MediaRepair`), escalates automatically through **Tier 1 (Lossless Remux)** -> **Tier 2 (Tolerant Re-encode with `-af aresample=async=1:first_pts=0`)** -> **Tier 3 (Track Isolation & Elementary Annex-B Bitstream Salvage)** stopping as soon as post-tier verification passes (`VerifyPlayableAsync`), and includes a bounded pure-C# ISO BMFF `mdat` H.264/HEVC carver (`ParseReferenceStreamProfile` + `CarveMdatToAnnexBFile`) for interrupted `moov`-less MP4/MOV recordings paired with a user-supplied healthy reference file. Expose the workflow in `MainForm` via a toolbar `Repair...` action and a non-blocking queue quick-fix alert bar launching a Dark Studio `RepairMediaForm` dialog.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0` Core library, `net10.0-windows` WinForms desktop app, `Nullable=disable`)

**Primary Dependencies**: Zero third-party runtime NuGet packages (.NET 10 BCL only, including `System.Buffers.Binary.BinaryPrimitives` for big-endian ISO BMFF box parsing). Test-only NuGet: `xunit` 2.9.2 (`AliHaFFMPEG.Core.Tests`) and `FlaUI.UIA3` 5.0.0 (`AliHaFFMPEG.UiTests`). External binaries (never bundled): `ffmpeg.exe` and `ffprobe.exe`.

**Storage**: Additive backward-compatible properties in `settings.json` (`LastRepairTier`, `LastRepairContainer`, `LastRepairReferencePath`) via `AppUpdater.WriteFileAtomically`, plus transient staged repair files cleaned up automatically on completion, failure, or cancellation.

**Testing**: `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build`, `dotnet test AliHaFFMPEG.UiTests -c Release --no-build`, and Roslyn analyzers (`/p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`).

**Target Platform**: Windows 10/11 x64 (`win-x64` single-file self-contained publish, `HighDpiMode.SystemAware`, Dark Studio + OS High Contrast).

**Project Type**: Windows desktop application (`AliHaFFMPEG` thin WinForms layer over `AliHaFFMPEG.Core` domain library).

**Performance Goals**: Fast head/mid/tail payload screening (< 50 ms on typical files before heavy probing), sub-5s Tier 1 lossless remux on typical short clips, constant bounded streaming memory (`<= 4 MB` buffer) during `mdat` payload carving so multi-GB broken MP4s never cause memory exhaustion.

**Constraints**: Zero third-party dependencies or external `untrunc` binaries; strict bounds checks on untrusted media bytes (`size >= 8`, depth cap, monotonic box progression); `UseShellExecute = false` + `ProcessStartInfo.ArgumentList`; non-destructive `_repaired` output naming with staged atomic promotion; WCAG AA `>= 4.5:1` contrast, `HighContrast` fallback, and zero em/en dashes.

**Scale/Scope**: 4 user stories (`US1`-`US4`), 12 functional requirements (`FR-001`-`FR-012`), 5 measurable success criteria (`SC-001`-`SC-005`).

## Constitution Check

*GATE: Evaluated before Phase 0 research and re-checked after Phase 1 design.*

- **I. Preserve Existing Architecture & Stack**: PASS. All diagnosis, repair tier command construction, playability verification, ISO BMFF parsing, and Annex-B payload carving reside in `AliHaFFMPEG.Core` (`net10.0`, zero WinForms dependencies); `AliHaFFMPEG` handles only toolbar/queue quick-fix triggers and `RepairMediaForm` UI.
- **II. Reuse Existing Owners & Patterns**: PASS. Extends `MediaInfoReader`, `ConversionItem`, `MainForm`, and reuses `ProcessRunner.CaptureAsync`, `FfmpegLocator`, `AppIcon`, `WorkbenchTheme`, and `ModernControls`, adding one cohesive Core owner (`MediaRepair.cs`) and one dedicated Dark Studio dialog (`RepairMediaForm`) parallel to `SmartAnalysisForm`.
- **III. Zero Unjustified Dependencies**: PASS. Zero NuGet dependencies added; pure C# `BinaryPrimitives` + `FileStream` handles ISO BMFF box scanning and NAL unit carving; `ffmpeg`/`ffprobe` remain external.
- **IV. Backward Compatibility of Public APIs & Persistence Contracts**: PASS. `UiSettings` adds nullable properties with safe defaults; `QueueItem` adds a runtime-only `RepairDiagnosis` property ignored by serialization; existing `CommandBuilder`, `MyPreset`, `QueueRecoveryManifest`, and existing UIA3 `AutomationId`s stay untouched.
- **V. Security, Process Trust & Permission Conventions**: PASS. All subprocesses execute via `UseShellExecute = false` and `ProcessStartInfo.ArgumentList`; file/box lengths from untrusted broken MP4s enforce strict bounds, overflow checks, recursion caps, and streamed chunk reads; original source files are read-only and never overwritten.
- **VI. Avoid Unrelated Refactoring & Unnecessary File Churn**: PASS. Changes stay scoped to `MediaRepair.cs`, `MediaRepairTests.cs`, `ConversionItem.cs`, `MainForm*`, `RepairMediaForm*`, `WinFormsClickThroughTests.cs`, and synced docs.
- **VII. Minimal, Maintainable, Culture-Safe Changes**: PASS. Uses `CultureInfo.InvariantCulture`, explicit `StringComparison`, `IsDisposed || Disposing` and `_closingNow` guards, `DESIGN.md` colors, sequential `TabIndex`, `AccessibleName`, and zero em/en dashes.
- **VIII. Regression Tests for Modified Behavior**: PASS. Adds `AliHaFFMPEG.Core.Tests/MediaRepairTests.cs` and `ClickThrough_CorruptedMediaRepair_*` in `AliHaFFMPEG.UiTests`.
- **IX. Validate Compatibility with Existing Consumers**: PASS. Gated on clean Release build, Roslyn analyzers, full `Core.Tests`, and full `UiTests`.
- **X. Ground Planning in Verified Repository Evidence**: PASS. Probed `ffmpeg`/`ffprobe` `moov atom not found`, `h264_mp4toannexb`, `hevc_mp4toannexb`, and `aresample` live on this machine and verified `MainForm.Designer.cs` / `SmartAnalysisForm` layout dimensions before designing changes.

## Project Structure

### Documentation (this feature)

```text
specs/010-corrupted-media-repair/
├── spec.md                         # Feature specification + session clarifications
├── plan.md                         # This implementation plan
├── research.md                     # Probed FFmpeg findings & architecture decisions
├── data-model.md                   # Enums, DTOs, ReferenceStreamProfile, UiSettings additions
├── quickstart.md                   # Build, unit test, and FlaUI test commands
├── contracts/
│   └── repair-contracts.md         # Public Core APIs, CLI flags, UIA3 accessibility contracts
├── checklists/
│   └── requirements.md             # Spec quality checklist (16/16 pass)
└── tasks.md                        # Generated by /speckit-tasks
```

### Source Code (repository root)

```text
AliHaFFMPEG.Core/
└── MediaRepair.cs                  # Diagnosis, Tier 1-3 orchestrator, playability verification,
                                    #   ISO BMFF box parser & H.264/HEVC mdat Annex-B carver

AliHaFFMPEG/
├── ConversionItem.cs               # Additive in-memory RepairDiagnosis on QueueItem
├── MainForm.Designer.cs            # btnRepairMedia toolbar button + non-blocking pnlRepairAlert bar
├── MainForm.cs                     # Background broken-file diagnosis, quick-fix trigger, UiSettings sync
├── RepairMediaForm.Designer.cs     # Dark Studio Repair dialog layout, Accessibility, High Contrast hooks
└── RepairMediaForm.cs              # Multi/single file diagnosis, Tier/Container/Ref pickers, cancel/progress/log

AliHaFFMPEG.Core.Tests/
└── MediaRepairTests.cs             # Diagnosis, CLI flags, BMFF bounds safety, NAL carving, ffmpeg integration

AliHaFFMPEG.UiTests/
└── WinFormsClickThroughTests.cs    # Live FlaUI click-through repair, moov reference recovery, layout/a11y tests
```

## Risk Classification (`AGENTS.md`)

- **HIGH**: Subprocess cancellation and temporary staging file cleanup across multi-tier `ffmpeg` invocations (`MediaRepair`, `RepairMediaForm`) plus untrusted byte parsing (`ScanIsoBmffStructure`, `ParseReferenceStreamProfile`, `CarveMdatToAnnexBFile`). Require focused bounds/fuzz-style negative unit tests, disposal/cancel cleanup tests, full Release + analyzer pass, and an independent `research` subagent review pass before completion.
