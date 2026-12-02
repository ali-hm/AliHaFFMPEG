# Explicit Project & Working Preferences

Preferences explicitly established in `.specify/memory/constitution.md`, `AGENTS.md`, `DESIGN.md`, and `.github/copilot-instructions.md`.

## Engineering & Scope Discipline

- **Repository first (`YAGNI` / `KISS` / Minimal Diff):** Extend existing owners (`CommandBuilder`, `CompatibilityChecker`, `FfmpegArgValidator`, `UpdateChecker`, `Downloader`, `AppUpdater`, `MainForm`, `AboutForm`) instead of inventing new abstractions, interfaces with one implementation, or extra dependencies.
- **Scope guard:** Avoid unrelated refactoring, gratuitous `.Designer.cs`/`.resx` churn, or modifying tracked `.user` / `.DotSettings.user` files unless requested.
- **Decision boundaries:** Ask before breaking UI defaults, `presets.json`/`settings.json` formats, public `AliHaFFMPEG.Core` signatures, security/updater/release rules, or running destructive/git-mutating actions (`commit`, `push`, `tag`, `reset`, `git rm`).

## Quality, Risk & Validation

- **Risk classification (`AGENTS.md`):** Treat process lifecycle/cancellation, `FfmpegArgValidator`, updater/downloader/archive extraction, and atomic JSON persistence as `HIGH` risk (full validation + independent review when available).
- **Regression-first & honest reporting:** Add focused headless tests in `Core.Tests` that fail without the fix (`UiTests` stays on demand only; never run live GUI tests automatically in regular development or `push`/`PR` CI unless explicitly requested). Never weaken tests or security guards. Report exact pass/fail/skipped/unverified status and never equate headless tests with live GUI checks.
- **No GPL binaries or build outputs in git:** Never commit `ffmpeg.exe`, `ffprobe.exe`, `bin/`, `obj/`, `publish/`, `release/`, secrets, or `%APPDATA%` state.

## UI, Accessibility & Documentation (`During Mode`)

- **Palette & accessibility:** Follow `DESIGN.md` (`ENERGY 1 / RHYTHM 1 / MOTION 1`, `#005A9E` accent, High Contrast `SystemColors`), verify contrast with `antislop-human/contrast-check.py`, maintain sequential `TabIndex` and UIA names (`AccessibleName` on inputs/short buttons, `AccessibleDescription` on dynamic labels), and never rely on color alone.
- **Prose & comments:** Keep docs, UI copy, and release notes factual, free of em dashes (`U+2014`), en dashes (`U+2013`), buzzwords, and unverified numbers. Comment only non-obvious constraints/workarounds concisely in 1-2 sentence-case lines.
- **Clarifying questions:** Always ask clarifying questions with selectable options and the recommended choice marked first (`(Recommended)` via `ask_question` when available).
- **Sync docs on architecture changes:** Keep `README.md`, `DESIGN.md`, `AGENTS.md`, `docs/architecture.md`, `docs/codebase-map.md`, `.github/copilot-instructions.md`, and `docs/memory/` accurate when commands, workflows, or boundaries change, and record changelog-worthy changes under `## [YYYY-MM]` in `docs/CHANGELOG.md` per `AGENTS.md`.
- **Spec Kit workflow:** Automatically run `speckit-specify` -> `speckit-plan` -> `speckit-tasks` -> `speckit-implement` for new features and non-trivial capabilities while staying on `master` (or the active branch) unless a new branch is requested; isolated fixes and doc tweaks stay direct.
- **Commit convention:** Use Conventional Commits (`feat:`, `fix:`, `!:`, `BREAKING CHANGE:`, `docs:`, `test:`, `chore:`, etc.) to drive automated SemVer detection in `scripts/release.ps1`.
