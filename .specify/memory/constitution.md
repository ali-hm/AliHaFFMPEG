<!--
Sync Impact Report
- Version change: template (0.0.0) -> 1.0.0 (initial project ratification)
- Principles added:
  - I. Preserve Existing Architecture & Stack
  - II. Reuse Existing Owners & Patterns
  - III. Zero Unjustified Dependencies
  - IV. Backward Compatibility of Public APIs & Persistence Contracts
  - V. Security, Process Trust & Permission Conventions
  - VI. Avoid Unrelated Refactoring & Unnecessary File Churn
  - VII. Minimal, Maintainable, Culture-Safe Changes
  - VIII. Regression Tests for Modified Behavior
  - IX. Validate Compatibility with Existing Consumers
  - X. Ground Planning in Verified Repository Evidence
- Sections added:
  - Technology & Operational Constraints
  - Development Workflow & Quality Gates
  - Governance
- Sections removed: None (template placeholders replaced with verified project standards)
- Follow-up TODOs: None
-->

# AliHa FFMPEG Constitution

## Core Principles

### I. Preserve Existing Architecture & Stack

Contributors MUST preserve the established two-layer desktop architecture: `AliHaFFMPEG`
(`.NET 10` WinForms presentation and orchestration layer targeting `net10.0-windows`)
consuming `AliHaFFMPEG.Core` (pure, UI-free domain, CLI builder, parsing, validation, and
update library targeting `net10.0`). `AliHaFFMPEG.Core` MUST NOT introduce references to
`System.Windows.Forms`, WinForms UI types, or circular project dependencies.

### II. Reuse Existing Owners & Patterns

New capabilities and defect fixes MUST extend existing owners (`CommandBuilder`,
`CompatibilityChecker`, `FfmpegArgValidator`, `EncoderCatalog`, `ContainerCatalog`,
`BuiltInPresets`, `MediaInfoReader`, `ProgressParser`, `TimeParser`, `FfmpegLocator`,
`ProcessRunner.CaptureAsync`, `UpdateChecker`, `Downloader`/`FfmpegManager`, `AppUpdater`,
`AppIcon.Apply`, `MainForm`, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`) rather than
introducing parallel helper classes, wrapper layers, or speculative single-implementation
abstractions (`YAGNI`/`KISS`).

### III. Zero Unjustified Dependencies

`AliHaFFMPEG` and `AliHaFFMPEG.Core` MUST maintain zero third-party runtime NuGet
dependencies and rely solely on the .NET 10 Base Class Library unless an explicit dependency
change is justified and approved. Test dependencies (`xunit` in `AliHaFFMPEG.Core.Tests` and
`FlaUI.UIA3` in `AliHaFFMPEG.UiTests`) MUST remain isolated to test projects. GPL-licensed
`ffmpeg.exe` and `ffprobe.exe` binaries MUST NEVER be committed to the repository or bundled
inside release archives.

### IV. Backward Compatibility of Public APIs & Persistence Contracts

Existing public types, methods, JSON field contracts, and test hooks MUST remain backward
compatible unless an explicit breaking change is authorized. This includes public signatures
in `AliHaFFMPEG.Core` (such as `Downloader.DownloadFileAsync` parameter ordering), the
`presets.json` (`MyPreset`) and `settings.json` (`UiSettings`) serialization schemas,
`ALIHA_DATA_DIR` isolation support, and WinForms `Name`/`AutomationId` accessibility
identifiers consumed by `AliHaFFMPEG.UiTests`. No SQL database or schema migration engine
exists in this codebase; additive nullable properties MUST be used when extending JSON DTOs.

### V. Security, Process Trust & Permission Conventions

This application is an unprivileged local Windows desktop utility with no user login,
credential storage, or RBAC system; contributors MUST NOT invent authentication layers and
MUST enforce all established OS, CLI, and network trust-boundary rules instead:
- External binaries MUST execute with `UseShellExecute = false` and `ProcessStartInfo.ArgumentList`.
- `FfmpegArgValidator` (`-progress` reservation, balanced quotes, control-char, trailing and
  positional checks), `Path.IsPathFullyQualified` on `PATH` and `DestFolder`, UNC destination
  confirmation, NTFS reparse-point skipping, and last-wins `-n`/`-y` overwrite confirmation
  MUST remain intact.
- Updates and downloads MUST enforce HTTPS-only URLs, manual per-hop redirect validation,
  size/idle limits, `UpdateChecker.IsValidRepository`, fail-closed SHA256 verification
  (`SHA256SUMS.txt` first), zip-slip/entry-count/byte caps, versioned FFmpeg DLL allowlists
  with copy rollback, `System32`-anchored OS helpers, batch-safe path checks, and CI `env:`
  indirection.

### VI. Avoid Unrelated Refactoring & Unnecessary File Churn

Edits MUST stay strictly scoped to the assigned task. Unrelated healthy application logic,
`.Designer.cs`/`.resx` scaffolding, or per-user IDE files MUST NOT be modified gratuitously.
Generated build or runtime outputs (`bin/`, `obj/`, `publish/`, `release/`, `%APPDATA%\AliHaFFMPEG`)
MUST NOT be edited as source or committed.

### VII. Minimal, Maintainable, Culture-Safe Changes

Changes MUST favor the smallest clean diff that resolves the root cause:
- Numeric formatting/parsing across CLI flags, progress streams, durations, bitrates, and JSON
  helpers MUST use `CultureInfo.InvariantCulture`, and string comparisons MUST pass explicit
  `StringComparison`.
- WinForms async operations MUST guard `converting` state, `_encoderDetecting`, `IsDisposed || Disposing`,
  thread locks (`_errorTailLock`, `_progressLock`), and `SystemEvents.UserPreferenceChanged` disposal.
- UI, copy, documentation, and comments MUST comply with `DESIGN.md` (`ENERGY 1 / RHYTHM 1 / MOTION 1`,
  `#005A9E` accent, WCAG AA `>= 4.5:1` contrast with High Contrast support, sequential `TabIndex`,
  `AccessibleName` / `AccessibleDescription`, zero em/en dashes, and concise non-obvious comments).

### VIII. Regression Tests for Modified Behavior

Every behavioral change or defect fix MUST include focused headless unit/integration regression tests in `AliHaFFMPEG.Core.Tests` for Core logic, parsers, validators, and updaters when applicable. On-demand `FlaUI.UIA3` click-through tests in `AliHaFFMPEG.UiTests` remain supported for manual verification of WinForms UI flows when requested, without blocking regular development iterations. Existing assertions, compiler checks, or security guards MUST NEVER be weakened to achieve a passing run.

### IX. Validate Compatibility with Existing Consumers

Before completing any change, contributors MUST inspect callers across `AliHaFFMPEG`, `AliHaFFMPEG.Core.Tests`, and `AliHaFFMPEG.UiTests` and verify compatibility with clean `dotnet build AliHaFFMPEG.sln -c Release` (`0` warnings/errors), `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build`, plus Roslyn analyzers (`/p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended`) when touching parsing, formatting, or cancellation paths. Live GUI execution (`dotnet test AliHaFFMPEG.UiTests -c Release --no-build`) is on-demand only unless explicitly requested.

### X. Ground Planning in Verified Repository Evidence

Before planning or implementing work, contributors MUST review `docs/architecture.md` and
`docs/codebase-map.md` (in addition to `AGENTS.md` and `DESIGN.md` for UI/copy tasks). Technical
claims, diagnoses, and completion reports MUST rely on observed source files and executed tool
runs rather than assumptions, explicitly distinguishing live execution from static inspection.

## Technology & Operational Constraints

- **Platform & Packaging:** Desktop UI and UI tests target Windows (`net10.0-windows`,
  `HighDpiMode.SystemAware`, `Nullable=disable`). Production releases publish a single-file
  self-contained `win-x64` executable (`AliHaFFMPEG.csproj` `<Version>` as version source of
  truth) accompanied by `SHA256SUMS.txt`.
- **Persistence & Diagnostics:** Runtime presets (`presets.json`), settings (`settings.json`),
  and rolling logs (`logs\`, capped at `100` files) reside exclusively under `MainForm.PresetsDir`
  (`%APPDATA%\AliHaFFMPEG` or rooted `ALIHA_DATA_DIR`), written atomically via
  `AppUpdater.WriteFileAtomically`, with `.corrupt-<UTCtimestamp>` backup and user warning on
  corrupt settings.
- **Release & CI Automation:** Pull requests and pushes to `master` are gated by
  `.github/workflows/build-and-test.yml` (`Core.Tests` + `UiTests` with `ffmpeg`), while tag
  releases follow `scripts/release.ps1`, `scripts/Get-ReleaseNotes.ps1`, and
  `.github/workflows/release.yml`.

## Development Workflow & Quality Gates

1. Read `docs/architecture.md`, `docs/codebase-map.md`, `AGENTS.md`, and `DESIGN.md` before
   designing changes.
2. Classify risk (`LOW`, `NORMAL`, `HIGH` per `AGENTS.md`) and trace all affected callers before
   editing shared contracts, concurrency, persistence, or updater/process security boundaries.
3. Implement minimal changes inside existing owners with paired regression tests.
4. Synchronize directly related docs (`README.md`, `DESIGN.md`, `AGENTS.md`,
   `docs/architecture.md`, `docs/codebase-map.md`, `.github/copilot-instructions.md`) when
   architecture, commands, or workflows change.
5. Verify clean Release build, Core tests, and (for UI/shared changes) live `FlaUI.UIA3` tests;
   request independent review on `HIGH`-risk changes when available and disclose any unverified
   environments honestly.

## Governance

This constitution supersedes ad-hoc practices across specifications, plans, tasks, and reviews
in `AliHaFFMPEG`. Runtime agent guidance lives in `.github/copilot-instructions.md`, `AGENTS.md`,
and `DESIGN.md`.

**Amendment & Versioning Policy:**
- Amendments require concrete repository evidence, synchronization across runtime guidance docs
  if behavior or architecture boundaries change, and passing verification checks.
- **MAJOR** (`X.0.0`): Backward-incompatible removal or redefinition of a core principle.
- **MINOR** (`0.X.0`): New principle/section added or material expansion of governance rules.
- **PATCH** (`0.0.X`): Clarifications, wording precision, or non-semantic refinements.

**Compliance Review:** Every specification, plan, task breakdown, and PR review MUST verify
alignment with Principles I through X and document any explicitly approved exception.

**Version**: 1.0.0 | **Ratified**: 2026-11-28 | **Last Amended**: 2026-11-28
