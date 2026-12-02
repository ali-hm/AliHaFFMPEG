# Repository Agent Rules

These rules govern work in `AliHaFFMPEG` (.NET 10 WinForms desktop UI + `AliHaFFMPEG.Core` + xUnit + FlaUI UI tests). More specific project rules override general defaults.

## Build, Test, and UI Automation

```powershell
dotnet build AliHaFFMPEG.sln -c Release
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
dotnet test AliHaFFMPEG.UiTests -c Release --no-build
```

- `AliHaFFMPEG.Core.Tests`: fast headless unit and integration tests (default test gate in the development pipeline, `scripts/release.ps1`, and push/PR CI).
- `AliHaFFMPEG.UiTests`: live Windows UI Automation (`FlaUI.UIA3`) click-through harness against the real `AliHaFFMPEG.exe`, kept **on demand only** (do not run automatically in regular development tasks unless explicitly requested, or when triggered manually via `workflow_dispatch`).

## Core Principle: Repository First

Preserve the established architecture (`AliHaFFMPEG` thin WinForms view over pure, testable `AliHaFFMPEG.Core`), conventions, and file organization unless the user explicitly approves a change.

### Project Memory (`docs/memory/`)

Use `docs/memory/` to ramp up rapidly without rescanning the full repository unless scope requires it:

1. Start with `docs/memory/project.md` as the fast map, and read only the entries in `docs/memory/decisions.md`, `docs/memory/preferences.md`, and `docs/memory/lessons.md` relevant to the task (consult `docs/architecture.md`, `docs/codebase-map.md`, and `.specify/memory/constitution.md` when broader architectural context is needed).
2. Update `docs/memory/` incrementally whenever architectural decisions, non-obvious invariants, build/test commands, or tricky edge cases change, and fix or remove stale entries immediately.
3. Keep `docs/memory/` concise and durable: record pointers to canonical files rather than duplicating them, and omit temporary task state, commit history, secrets, or generated noise.

Before implementing a non-trivial change:

1. Read `AGENTS.md` and `DESIGN.md` (for UI/copy work).
2. Inspect the closest existing implementation and its callers across `AliHaFFMPEG`, `AliHaFFMPEG.Core`, and test projects.
3. Follow the established local pattern when safe and suitable.
4. If an existing pattern is materially buggy or unsafe, present concrete evidence and the smallest safe alternative before establishing a new convention.

### Spec Kit Feature Workflow (`.specify/` & `.github/skills/speckit-*`)

- **New features & non-trivial capabilities:** Automatically follow the Spec Kit pipeline before editing code: `speckit-specify` -> (`speckit-clarify` when ambiguous) -> `speckit-plan` -> `speckit-tasks` -> (`speckit-analyze` if needed) -> `speckit-implement` (backed by `.specify/memory/constitution.md`, `docs/architecture.md`, and `docs/codebase-map.md`).
- **Small targeted fixes & docs:** Isolated bug fixes, copy/doc edits, comment hygiene, or small explicit script tweaks do not require a `specs/<NNN>-.../` artifact unless requested.
- **Branch handling:** Stay on the user's current branch (`master` by default) while generating `specs/<NNN>-<short-name>/` and `.specify/feature.json`; create or switch git branches only when explicitly requested by the user.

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
- **Delivery Gate (`R-35`):** build, run `AliHaFFMPEG.Core.Tests`, verify contrast and UI accessibility/checklist rules statically, and run `AliHaFFMPEG.UiTests` only on demand when explicitly requested (note UI runtime execution as unverified/on-demand otherwise).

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
- **NORMAL:** new preset/codec/container behavior, WinForms dialog/tab logic, `CommandBuilder`/`CompatibilityChecker`/`TimeParser`/`ProgressParser` changes. Run full build, Roslyn analyzers, and Core tests (`AliHaFFMPEG.UiTests` is on-demand only unless explicitly requested).
- **HIGH:** process lifecycle and cancellation (`ProcessRunner`, `MainForm`), argument validation/escaping (`FfmpegArgValidator`), updater/downloader archive extraction and self-update script (`UpdateChecker`, `Downloader`, `AppUpdater`), atomic `presets.json`/`settings.json` persistence, untrusted binary/media byte carving (`MediaRepair`). Run full build + `Core.Tests` + independent review pass when available.

Escalate risk whenever scope spreads into concurrency, security, persistence, or shared contracts. Never downgrade risk to reduce effort or validation time.

## Evidence, Validation, and Source-Control Safety

- Establish root-cause evidence before fixing bugs, and add a focused regression test in `AliHaFFMPEG.Core.Tests` (and update `AliHaFFMPEG.UiTests` only for on-demand coverage when warranted) that fails without the fix.
- Never weaken tests, compiler checks, or security guards to make validation pass.
- Report exact validation results honestly: what passed, what failed, and what was skipped or not run. Never describe source inspection, compilation, or Core unit tests as live GUI validation when the real UI was not executed.
- Preserve unrelated working-tree changes. Do not commit, push, tag, reset, rebase, or discard changes unless explicitly requested by the user. When drafting commit messages, inspect the complete pending change set.

## Commit Messages

Follow [Conventional Commits](https://www.conventionalcommits.org/) for all commit messages so `scripts/release.ps1` can automatically determine `Major`, `Minor`, or `Patch` version bumps:

- Use the header format `<type>[optional scope][!]: <concise imperative summary>` (for example, `feat: add WebP output preset`, `fix(core): guard zero-duration trim`, `docs: update release workflow`, `feat(core)!: change preset schema`).
- Standard types: `feat` (new user-visible or operational capability; triggers `Minor`), `fix` (bug or security fix; triggers `Patch`), `perf`, `refactor`, `docs`, `test`, `build`, `ci`, `chore`, `style`, and `revert`.
- Mark breaking changes with `!:` in the header or a `BREAKING CHANGE: <description>` (or `BREAKING-CHANGE: <description>`) footer in the commit body; either triggers `Major`.
- Keep the `Co-authored-by` trailer when creating commits on behalf of the user.

## Changelog

Every changelog-worthy change must add or update entries in `docs/CHANGELOG.md`. Changelog organization is calendar-based and independent of manual releases or version announcements.

- Treat a change as changelog-worthy when it affects user-visible behavior, APIs or contracts, permissions or security, data or migrations, configuration, deployment or operations, compatibility, or materially fixes a defect.
- Add matching entries under the current calendar-month heading `## [YYYY-MM]` in the same category: `Added`, `Changed`, `Fixed`, `Security`, `Deprecated`, or `Removed`. When the month changes, create a new monthly section at the top of the changelog; never add the new month's changes to an older section.
- Write the entry in concise user- or operator-facing language describing the observable result, rather than listing implementation files.
- Do not add entries for tests, documentation-only edits, internal refactoring, formatting, or build cleanup unless they have a meaningful externally observable or operational impact.
- Do not create, rename, or move changelog sections based on releases or versions. Monthly sections remain the permanent history even when a release is performed manually or its version is not communicated.

## Completion Criteria

A task is complete only when:

1. Requested behavior and edge cases are implemented with a minimal, clean diff.
2. Affected callers and persistence/contract compatibility are verified.
3. Directly related docs (`README.md`, `DESIGN.md`, `AGENTS.md`, and `docs/CHANGELOG.md` for changelog-worthy changes) and comments stay synchronized.
4. Build and headless unit/integration tests (`AliHaFFMPEG.Core.Tests`) pass without regressions (and on-demand `AliHaFFMPEG.UiTests` only when explicitly requested).
5. HIGH-risk changes received independent review when available.
6. Working tree contains no accidental generated/temp artifacts, secrets, or unrelated edits.
7. Final response accurately separates verified work from anything unverified.
