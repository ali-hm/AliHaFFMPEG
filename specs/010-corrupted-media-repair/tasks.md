---

description: "Actionable, dependency-ordered tasks for Corrupted Media Repair and Missing-Index Recovery"
---

# Tasks: Corrupted Media Repair and Missing-Index Recovery

**Input**: Design documents from `specs/010-corrupted-media-repair/`
**Prerequisites**: [plan.md](file:///d:/projects/AliHaFFMPEG/specs/010-corrupted-media-repair/plan.md), [spec.md](file:///d:/projects/AliHaFFMPEG/specs/010-corrupted-media-repair/spec.md), [research.md](file:///d:/projects/AliHaFFMPEG/specs/010-corrupted-media-repair/research.md), [data-model.md](file:///d:/projects/AliHaFFMPEG/specs/010-corrupted-media-repair/data-model.md), [repair-contracts.md](file:///d:/projects/AliHaFFMPEG/specs/010-corrupted-media-repair/contracts/repair-contracts.md), [quickstart.md](file:///d:/projects/AliHaFFMPEG/specs/010-corrupted-media-repair/quickstart.md)

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: User story label (`[US1]`, `[US2]`, `[US3]`, `[US4]`) matching `spec.md`

---

## Phase 1: Setup

**Purpose**: Create feature file skeletons and wire non-breaking UI/data extension slots

- [X] T001 Create `AliHaFFMPEG.Core/MediaRepair.cs` class skeleton and `AliHaFFMPEG.Core.Tests/MediaRepairTests.cs` xUnit test fixture
- [X] T002 [P] Add runtime `Core.RepairDiagnosis RepairDiagnosis` property to `QueueItem` in `AliHaFFMPEG/ConversionItem.cs` and additive nullable `LastRepairTier`, `LastRepairContainer`, and `LastRepairReferencePath` properties to `UiSettings` in `AliHaFFMPEG/MainForm.cs`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Shared repair models, non-destructive output naming, and safe bounds-checked ISO BMFF box scanning used across all repair tiers

- [X] T003 Define `RepairFailureKind`, `RepairTier`, `RepairOutcomeStatus`, `RepairContainer`, `RepairDiagnosis`, `RepairOptions` (`VideoCrf` clamped `0..51`, default `TargetContainer = RepairContainer.Mkv`), `RepairProgress`, `RepairVerificationResult`, `RepairResult`, and `ReferenceStreamProfile` (`Fps` clamped `1.0..240.0`, default `30.0`, `NalLengthSize` in `{1, 2, 4}`) in `AliHaFFMPEG.Core/MediaRepair.cs`
- [X] T004 Implement non-destructive `BuildRepairOutputPath` (`<name>_repaired.<ext>`, collision-safe `_repaired_2+` suffixes, never equal to `inputPath`, enforcing `Path.IsPathFullyQualified` on optional destination folders) and staged temp cleanup helpers in `AliHaFFMPEG.Core/MediaRepair.cs`
- [X] T005 Implement bounds-checked `ScanIsoBmffStructure` (`maxBoxes = 100_000`, recursion depth `<= 16`, 32-bit `size`, `size == 1` 64-bit `largesize`, `size == 0` open-ended `mdat` to EOF, rejecting `size < 8` or non-monotonic offsets) in `AliHaFFMPEG.Core/MediaRepair.cs`

**Checkpoint**: Foundational models, safe path naming, and ISO BMFF scanner ready

---

## Phase 3: User Story 1 - Pre-Repair Damage Diagnosis, Tier 1 Remux & Tier 2 Escalation (Priority: P1) [MVP]

**Goal**: Diagnose candidate files accurately, execute fast Tier 1 lossless remux first, verify genuine decodability, and auto-escalate to Tier 2 tolerant re-encoding while keeping source files untouched

**Independent Test**: Run `MediaRepairTests` on healthy, zero-filled, missing-`moov`, container-damaged MKV/MP4, and packet-damaged streams; verify diagnosis classification, Tier 1/Tier 2 CLI flags, `VerifyPlayableAsync`, and clean source preservation

- [X] T006 [P] [US1] Write failing unit and integration tests for zero-payload screening, `ClassifyProbeResult`, `BuildTier1Arguments`, `BuildTier2Arguments`, `VerifyPlayableAsync`, and live Tier 1 / Tier 2 `ffmpeg` escalation in `AliHaFFMPEG.Core.Tests/MediaRepairTests.cs`
- [X] T007 [US1] Implement fast head/mid/tail payload screening (`IsAllZeroPayload`), deterministic `ClassifyProbeResult`, and `DiagnoseAsync` (`ffprobe` via `ProcessRunner.CaptureAsync`) in `AliHaFFMPEG.Core/MediaRepair.cs`
- [X] T008 [US1] Implement `BuildTier1Arguments` (`-err_detect ignore_err -fflags +genpts+discardcorrupt`, optional `+igndts` retry, `-map 0:v? -map 0:a? -map 0:s? -c copy -max_interleave_delta 0 -avoid_negative_ts make_zero`) and `BuildTier2Arguments` (`-ec favor_inter+deblock`, `-g 48`, `-af aresample=async=1:first_pts=0`) in `AliHaFFMPEG.Core/MediaRepair.cs`
- [X] T009 [US1] Implement `VerifyPlayableAsync` (non-zero output size, `ffprobe` stream validation, and short `ffmpeg -v error -t 3 -f null -` decode verification) in `AliHaFFMPEG.Core/MediaRepair.cs`
- [X] T010 [US1] Implement `RepairAsync` orchestration loop (`Diagnose -> Tier 1 -> Tier 2` auto-escalation stopping immediately on earliest passing tier with staged temp promotion and `finally` cleanup) in `AliHaFFMPEG.Core/MediaRepair.cs`

**Checkpoint**: MVP lossless Tier 1 + tolerant Tier 2 escalation verified independently via `AliHaFFMPEG.Core.Tests`

---

## Phase 4: User Story 2 - Tier 3 Stream Salvage (Track Isolation & Elementary Bitstream Extraction) (Priority: P1)

**Goal**: Recover playable video (and audio when possible) even when a corrupt auxiliary track crashes muxing or container framing cannot demux normally

**Independent Test**: Construct synthetic broken multi-track clips where corrupt audio/subtitle data breaks Tier 1/Tier 2 and raw container headers fail; verify Tier 3 track isolation and H.264/HEVC Annex-B bitstream extraction produce verified playable video with explicit salvage warnings

- [X] T011 [P] [US2] Write failing tests for Tier 3 isolated-track recovery, `BuildTier3BitstreamExtractArguments` (`h264_mp4toannexb` / `hevc_mp4toannexb`), and pure-C# Annex-B start-code carving fallback in `AliHaFFMPEG.Core.Tests/MediaRepairTests.cs`
- [X] T012 [US2] Implement Tier 3A isolated-track salvage (probing/copying healthy video alongside tolerant audio re-encode, or video-only copy/re-encode dropping poisoned tracks with `SalvagedPartial` warnings) in `AliHaFFMPEG.Core/MediaRepair.cs`
- [X] T013 [US2] Implement Tier 3B raw elementary H.264/HEVC bitstream extraction (`BuildTier3BitstreamExtractArguments` plus bounded byte-level Annex-B start-code scanner fallback) and `-fflags +genpts` FFmpeg re-wrap inside `RepairAsync` in `AliHaFFMPEG.Core/MediaRepair.cs`

**Checkpoint**: Tiers 1 through 3 automated escalation complete and verified in `AliHaFFMPEG.Core.Tests`

---

## Phase 5: User Story 3 - Reference-Guided `moov`-less MP4/MOV Recovery (Priority: P2)

**Goal**: Recover playable video (plus cleanly frameable ADTS/PCM audio when detectable) from interrupted `moov`-less MP4/MOV recordings using a healthy reference file in pure .NET 10 C#

**Independent Test**: Strip `moov` from synthetic H.264 and HEVC MP4 clips, reject mismatched references and zero-filled/oversized/cyclic malformed boxes safely, and recover verified playable outputs when matched with healthy reference clips

- [X] T014 [P] [US3] Write failing tests for `ParseReferenceStreamProfile` (`avcC`, `hvcC`, `mdhd`/`stts` FPS, `esds`), malformed box rejection (oversized, `size < 8`, cyclic, depth `> 16`), open-ended `mdat` (`size == 0`), and live stripped-`moov` H.264 & HEVC recovery in `AliHaFFMPEG.Core.Tests/MediaRepairTests.cs`
- [X] T015 [US3] Implement bounded `ParseReferenceStreamProfile` (`<= 16 MB` header read cap, extracting `avcC` SPS/PPS, `hvcC` VPS/SPS/PPS, `NalLengthSize`, resolution, FPS, and optional `mp4a` `esds` config) in `AliHaFFMPEG.Core/MediaRepair.cs`
- [X] T016 [US3] Implement streamed `CarveMdatToAnnexBFile` (`<= 4 MB` rolling read buffer, AVCC/HVCC NAL length framing and Annex-B validation, parameter set injection before IDRs, zero-padding skip, plus best-effort validated ADTS audio carving) in `AliHaFFMPEG.Core/MediaRepair.cs`
- [X] T017 [US3] Wire `ReferenceMoovRecovery` inside `RepairAsync` (returning `RepairOutcomeStatus.NeedsReferenceClip` when `ReferenceFilePath` is absent, muxing carved streams with FFmpeg, and verifying playability) in `AliHaFFMPEG.Core/MediaRepair.cs`

**Checkpoint**: All Core diagnosis, Tiers 1-3, and pure-C# reference `moov` recovery tests passing in `AliHaFFMPEG.Core.Tests`

---

## Phase 6: User Story 4 - Desktop Repair Workbench (`RepairMediaForm` & `MainForm` Quick-Fix Integration) (Priority: P2)

**Goal**: Deliver an accessible Dark Studio desktop repair workflow (`Repair...` toolbar button, non-blocking broken-queue alert strip, `RepairMediaForm` multi-tier + reference picker dialog) tested end-to-end with `FlaUI.UIA3`

**Independent Test**: Run live `ClickThrough_CorruptedMediaRepair_*` desktop tests covering queue intake broken-file detection alert, Tier 1 repair preservation/output, stripped-`moov` reference recovery flow, keyboard navigation, layout containment at `1040x680`, and `settings.json` persistence

- [X] T018 [US4] Implement Dark Studio & High Contrast `AliHaFFMPEG/RepairMediaForm.Designer.cs` and `AliHaFFMPEG/RepairMediaForm.cs` (sequential `TabIndex`, UIA `AccessibleName`, `AcceptButton`/`CancelButton`, diagnosis list `lvRepairFiles`, tier/container selectors, reference clip picker, cancelable worker execution, live log, and `Open Output`)
- [X] T019 [US4] Add `btnRepairMedia` in `tlpToolbar` and non-blocking inline `pnlRepairAlert` (`lblRepairAlert`, `btnRepairBroken`) to `AliHaFFMPEG/MainForm.Designer.cs` preserving `1040x680` layout clearance and sequential `TabIndex`
- [X] T020 [US4] Wire background diagnosis of failed/corrupted queue probes (`ProbeQueueItemAsync`), `pnlRepairAlert` visibility updates, `RepairMediaForm` launch (`OpenRepairDialog`), and `LastRepair*` `settings.json` persistence in `AliHaFFMPEG/MainForm.cs`
- [X] T021 [US4] Add live `FlaUI.UIA3` click-through test `ClickThrough_CorruptedMediaRepair_TierEscalation_AndMoovRecovery` (and extend `AssertAllTabsLayout` / `btnRepairMedia` containment checks) in `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs`

**Checkpoint**: End-to-end WinForms UI and Core recovery flows working cleanly in Debug & Release builds

---

## Final Phase: Review, Documentation Sync & Full Verification

**Purpose**: Independent audit of high-risk byte parsing & process/cleanup lifecycle, doc sync, zero dash / WCAG checks, and full suite gate

- [X] T022 Run independent `research` subagent review across `AliHaFFMPEG.Core/MediaRepair.cs`, `AliHaFFMPEG/RepairMediaForm.cs`, `AliHaFFMPEG/MainForm.cs`, `AliHaFFMPEG/ConversionItem.cs`, and tests (`HIGH`-risk untrusted MP4 byte carving, subprocess timeouts/cancellation, temp staging cleanup, and UI disposal safety) and fix any confirmed defects with regression tests
- [X] T023 [P] Synchronize `docs/CHANGELOG.md` (`## [2026-12]`), `DESIGN.md`, `README.md`, `docs/architecture.md`, `docs/codebase-map.md`, `docs/memory/project.md`, and `docs/memory/preferences.md` (recording option+recommendation question preference; zero em/en dashes; verify WCAG AA if any UI tokens added)
- [X] T024 Run clean Release build (`0` warnings/errors), Roslyn analyzer check (`/p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`), full `AliHaFFMPEG.Core.Tests`, and full `AliHaFFMPEG.UiTests` suite
- [X] T025 Mark `T001` through `T025` `[X]` in `specs/010-corrupted-media-repair/tasks.md` and verify clean git status with no untracked build/temp artifacts

---

## Dependencies & Execution Order

- **Phase 1 (Setup)** -> **Phase 2 (Foundational)** blocks all user stories (`US1`-`US4`)
- **US1 (`Phase 3`, Tier 1 & Tier 2 MVP)** blocks **US2 (`Phase 4`, Tier 3)** and **US3 (`Phase 5`, Reference `moov`)** orchestration wiring (`RepairAsync`), though `US3` (`ParseReferenceStreamProfile` / `CarveMdatToAnnexBFile`) builds directly on `Phase 2` `ScanIsoBmffStructure` (`T005`)
- **US4 (`Phase 6`, Desktop UI)** depends on `US1`-`US3` Core `MediaRepair` APIs (`T001`-`T017`)
- **Final Phase** runs only after all implementation and test tasks finish
