# Repository Agent Rules

These rules govern work in `AliHaFFMPEG` (.NET 10 WinForms desktop UI + `AliHaFFMPEG.Core` + xUnit + FlaUI UI tests). More specific project rules override general defaults.

## Build, Test, and UI Automation

```powershell
dotnet build AliHaFFMPEG.sln -c Release
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
dotnet test AliHaFFMPEG.UiTests -c Release --no-build
```

- `AliHaFFMPEG.Core.Tests`: fast headless unit tests (run on every Core/logic change and in CI).
- `AliHaFFMPEG.UiTests`: live Windows UI Automation (`FlaUI.UIA3`) click-through harness against the real `AliHaFFMPEG.exe` (run on WinForms UI changes and antislop R-35 verification).

## Core Principle: Repository First

Preserve the established architecture (`AliHaFFMPEG` thin WinForms view over pure, testable `AliHaFFMPEG.Core`), conventions, and file organization unless the user explicitly approves a change.

Before implementing a non-trivial change:

1. Read `AGENTS.md` and `DESIGN.md` (for UI/copy work).
2. Inspect the closest existing implementation and its callers across `AliHaFFMPEG`, `AliHaFFMPEG.Core`, and test projects.
3. Follow the established local pattern when safe and suitable.
4. If an existing pattern is materially buggy or unsafe, present concrete evidence and the smallest safe alternative before establishing a new convention.

Precedence order:

1. Explicit user decisions.
2. `AGENTS.md` and `DESIGN.md`.
3. Enforced constraints (compiler warnings, xUnit tests, FlaUI UI tests, CI workflows).
4. Closest existing implementation in the same project/layer.
5. Ecosystem best practices only when the repository has no suitable precedent.

## Antislop (During Mode)

Apply the antislop suite in **during** mode for all UI, accessibility, copywriting, documentation, and code-comment work (prevent slop while writing instead of waiting for an after-the-fact pass):

- **Core (`antislop`):** read `DESIGN.md` for visual direction and dials (`ENERGY 1 / RHYTHM 1 / MOTION 1`), then enforce `R-01` through `R-40` and the Delivery Gate.
- **UI & Visual (`antislop-ui`):** follow the `DESIGN.md` palette (native Windows surfaces, neutrals, `#005A9E` accent, semantic status colors), clear hierarchy, and explicit empty/loading/error states (`R-27`).
- **Human & Accessibility (`antislop-human`):** verify every text/status color pair at or above WCAG AA (4.5:1 normal, 3:1 large) with `contrast-check.py` (`R-25`), never rely on color alone, keep sequential visual `TabIndex` (`Tab`/`Shift+Tab`, `Enter`/`Space`, `Escape`), and keep `AccessibleName` on all inputs and short-label buttons (`R-32`, `R-39`).
- **Copywriting (`antislop-copywriting`):** keep UI labels, `README.md`, and release notes direct, factual, and free of em/en dashes (`R-02`), buzzwords (`R-16`), and unverified claims (`R-17`, `R-36`).
- **Code Comments (`antislop-code`):** comment only non-obvious constraints, FFmpeg/WinForms quirks, invariants, or workaround reasons in 1-2 short sentence-case lines. Avoid decorative separator banners, ALL-CAPS headers, step narration, obvious restatements, signature echoes, vague TODOs, and emoji. Never alter executable code during a comment-only pass.
- **Delivery Gate (`R-35`):** build, run tests, run `AliHaFFMPEG.UiTests` for UI changes, and verify the Delivery Gate plus applicable skill checklists before finalizing UI or copy work.

## Implementation Principles

- **YAGNI:** implement only what the task requires. Do not add speculative abstractions, interfaces with one implementation, extra config, or new NuGet dependencies unless clearly justified.
- **KISS:** prefer direct, readable code that fits `AliHaFFMPEG.Core` and standard WinForms patterns over clever indirection.
- **Minimal Diff:** touch only files needed for the task; preserve existing formatting, Designer conventions, line endings, and unrelated code.
- **Extend Existing Owners:** add behavior to existing owners (`CommandBuilder`, `CompatibilityChecker`, `FfmpegArgValidator`, `UpdateChecker`, `Downloader`, `AppUpdater`, `MainForm`, `AboutForm`) rather than creating parallel helpers.

## Decision Boundaries and Shared Contract Safety

Make routine, reversible decisions using local conventions without asking. Resolve uncertainty through read-only inspection first.

Ask the user before changing:

- externally visible UI workflows or default behaviors;
- `presets.json` or `settings.json` persistence compatibility;
- public `AliHaFFMPEG.Core` signatures or models with breaking impact on `AliHaFFMPEG` or tests;
- security boundaries, updater/downloader behavior, or release workflows;
- destructive operations or new long-term dependencies/conventions.

Before changing any shared `AliHaFFMPEG.Core` method, DTO, catalog, or serialized field, inspect all callers in `AliHaFFMPEG` and `AliHaFFMPEG.Core.Tests`, preserve backward compatibility unless a breaking change is explicitly requested, and validate affected callers.

## Security, Process Execution, and External Systems

- Never commit secrets, tokens, or personal data, and never bundle GPL `ffmpeg`/`ffprobe` binaries in the repository or release zips.
- Treat file paths, media metadata, `ExtraArgs`, JSON presets/settings, GitHub API responses, and downloaded archives as untrusted input.
- Pass child process arguments via `ProcessStartInfo.ArgumentList` (never raw shell concatenation) and keep `FfmpegArgValidator` checks intact.
- Preserve HTTPS-only download/redirect checks, archive zip-slip / entry-count / streamed decompressed-byte caps, repository slug validation, and batch-safe updater path validation.
- Never publish releases, push tags, or invoke destructive OS actions (such as `shutdown`) without explicit user authorization.

## Generated and Runtime Files

- Do not edit `bin/`, `obj/`, `publish/`, or `release/` outputs as source.
- Do not commit runtime logs, local `%APPDATA%\AliHaFFMPEG` settings, temporary files, or build artifacts.

## Touched-Code Quality Review

Inspect directly affected code for correctness, security, concurrency/disposal safety, and clarity: misleading names, duplicate logic, dead code, resource leaks (`Process`, `CancellationTokenSource`, `Stream`), unguarded WinForms cross-thread/disposed access, missing validation, and stale comments. Fix low-risk issues directly coupled to the task; report unrelated issues without broadening the diff.

## Change-Risk Policy

Classify changes before editing:

- **LOW:** docs, copy, comments, isolated WinForms `TabIndex`/`AccessibleName`/contrast fixes, straightforward test additions. Run focused validation.
- **NORMAL:** new preset/codec/container behavior, WinForms dialog/tab logic, `CommandBuilder`/`CompatibilityChecker`/`TimeParser`/`ProgressParser` changes. Run full build, Core tests, and UI tests when UI is affected.
- **HIGH:** process lifecycle and cancellation (`ProcessRunner`, `MainForm`), argument validation/escaping (`FfmpegArgValidator`), updater/downloader archive extraction and self-update script (`UpdateChecker`, `Downloader`, `AppUpdater`), atomic `presets.json`/`settings.json` persistence. Run full validation plus an independent review pass when available.

Escalate risk whenever scope spreads into concurrency, security, persistence, or shared contracts. Never downgrade risk to reduce effort or validation time.

## Evidence, Validation, and Source-Control Safety

- Establish root-cause evidence before fixing bugs, and add a focused regression test in `AliHaFFMPEG.Core.Tests` (or `AliHaFFMPEG.UiTests` for UI flows) that fails without the fix.
- Never weaken tests, compiler checks, or security guards to make validation pass.
- Report exact validation results honestly: what passed, what failed, and what was skipped. Never describe source inspection, compilation, or Core unit tests as live GUI validation when the real UI was not executed.
- Preserve unrelated working-tree changes. Do not commit, push, tag, reset, rebase, or discard changes unless explicitly requested by the user. When drafting commit messages, inspect the complete pending change set.

## Completion Criteria

A task is complete only when:

1. Requested behavior and edge cases are implemented with a minimal, clean diff.
2. Affected callers and persistence/contract compatibility are verified.
3. Directly related docs (`README.md`, `DESIGN.md`, `AGENTS.md`) and comments stay synchronized.
4. Build, unit tests, and (for UI work) live FlaUI tests pass without regressions.
5. HIGH-risk changes received independent review when available.
6. Working tree contains no accidental generated/temp artifacts, secrets, or unrelated edits.
7. Final response accurately separates verified work from anything unverified.
