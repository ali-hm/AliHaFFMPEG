# Copilot Repository Instructions (`AliHaFFMPEG`)

Guidance for GitHub Copilot and coding agents working in `AliHaFFMPEG` (`net10.0` core library + `net10.0-windows` WinForms desktop UI). Also read `AGENTS.md` (governance/antislop rules), `DESIGN.md` (visual/accessibility spec), `docs/architecture.md`, and `docs/codebase-map.md`.

## 1. Architecture & Project Boundaries

- **Keep UI and Core separated:** Place FFmpeg command generation, validation, catalog lookups, process running, media/progress parsing, and GitHub update/download logic in `AliHaFFMPEG.Core` (`net10.0`, zero `System.Windows.Forms` references, zero third-party NuGet dependencies). Keep `AliHaFFMPEG` (`net10.0-windows`) as a thin WinForms view and orchestration layer.
- **Extend existing owners:** Add logic to `CommandBuilder`, `CompatibilityChecker`, `FfmpegArgValidator`, `EncoderCatalog`, `MediaInfoReader`, `UpdateChecker`, `Downloader`/`FfmpegManager`, `AppUpdater`, `MainForm`, or `AboutForm` instead of introducing parallel helper classes or speculative single-implementation interfaces (`YAGNI`/`KISS`).
- **Maintain backward compatibility:** Inspect all callers across `AliHaFFMPEG` and `AliHaFFMPEG.Core.Tests` before modifying public `AliHaFFMPEG.Core` signatures, `ConversionSettings` / `MyPreset` / `UiSettings` JSON fields, `ALIHA_DATA_DIR` handling, or control `AutomationId` / `Name` properties used by `AliHaFFMPEG.UiTests`.

## 2. Verified Build & Validation Commands

```powershell
dotnet build AliHaFFMPEG.sln -c Release
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
```

- Run `AliHaFFMPEG.Core.Tests` (unit and integration tests) in the regular development pipeline after code changes.
- `AliHaFFMPEG.UiTests` (`FlaUI.UIA3` live click-through harness against real `AliHaFFMPEG.exe` and `ffmpeg.exe`) is **on-demand only** (`dotnet test AliHaFFMPEG.UiTests -c Release --no-build` locally or manual `workflow_dispatch` in CI); do not run live GUI tests automatically during regular development unless explicitly requested, and do not present headless unit tests or compilation as GUI verification.
- Run static analyzer spot-checks when touching formatting, parsing, or cancellation code:
  ```powershell
  dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended
  ```

## 3. Coding, Persistence & Security Rules

- **Culture & string safety:** Always pass `CultureInfo.InvariantCulture` when parsing or formatting numbers, bitrates, CRF/CQ values, progress metrics, or durations. Always pass explicit `StringComparison` on `Equals`, `StartsWith`, `EndsWith`, and `IndexOf`.
- **Subprocesses & CLI safety:** Execute external tools exclusively with `ProcessStartInfo.ArgumentList` and `UseShellExecute = false`. Keep `FfmpegArgValidator` safeguards (`-progress` reservation, balanced quote/control-char checks, positional/trailing option checks) and `FfmpegLocator.FindTool` `Path.IsPathFullyQualified` filtering intact. Anchor OS helpers (`cmd.exe`, `powershell.exe`, `xcopy.exe`, `explorer.exe`, `shutdown.exe`) to Windows system directories.
- **Updates & archives:** Preserve HTTPS-only URLs, manual per-hop redirect validation (`AllowAutoRedirect = false`), read-idle and 1 GB download limits, fail-closed SHA256 checks (`SHA256SUMS.txt` first), zip-slip / 2000-entry / 1 GB extraction limits, strict versioned FFmpeg DLL allowlists with copy rollback, and `AppUpdater` batch-unsafe character validation.
- **Persistence:** Store user presets and settings only in `MainForm.PresetsDir` (`%APPDATA%\AliHaFFMPEG` or rooted `ALIHA_DATA_DIR`) as `presets.json` and `settings.json` written atomically via `AppUpdater.WriteFileAtomically`. Never silently import config files from the current working directory, and never overwrite corrupt `settings.json` without backing it up and alerting the user.
- **WinForms concurrency & disposal:** Guard async callbacks (`RefreshEncodersAsync`, `UpdateMediaInfoAsync`, `UpdateProgressUi`, `AboutForm` checks) against `converting` state and `IsDisposed || Disposing`. Protect shared stdout/stderr/progress state under `_errorTailLock` and `_progressLock`. Unsubscribe `SystemEvents.UserPreferenceChanged` in `Dispose(bool)`.
- **Never bundle GPL binaries:** Never commit `ffmpeg.exe`, `ffprobe.exe`, secrets, local `%APPDATA%` state, or build outputs (`bin/`, `obj/`, `publish/`, `release/`).

## 4. UI, Accessibility & Copywriting (`DESIGN.md` & `AGENTS.md`)

- **Palette & Contrast:** Follow `DESIGN.md` (`ENERGY 1 / RHYTHM 1 / MOTION 1`, native Windows surfaces, single `#005A9E` accent). Support `SystemInformation.HighContrast` via `SystemColors.*` in all themed forms and verify normal-text color pairs meet WCAG AA (`>= 4.5:1`). Never communicate status by color alone.
- **Keyboard & UIA3:** Keep sequential visual `TabIndex` order with each `Label` immediately preceding its paired control, set `AcceptButton`/`CancelButton` on dialogs, and keep `AccessibleName` on inputs and short-label buttons (`...`, `Del`). Keep `AccessibleDescription` (not `AccessibleName`) on dynamic status labels such as `lblMediaInfo` so UIA continues exposing live `Text`.
- **Copy & Comments:** Keep UI text, docs, and release notes direct and free of em dashes (`U+2014`), en dashes (`U+2013`), buzzwords, and unverified metrics. Comment only non-obvious WinForms, FFmpeg, or security invariants concisely in 1-2 sentence-case lines.

## 5. Workflows & Docs Maintenance

- For new features or non-trivial capabilities, run the Spec Kit pipeline (`speckit-specify` -> `speckit-plan` -> `speckit-tasks` -> `speckit-implement`) on the current branch (`master` by default unless a feature branch is explicitly requested) per `AGENTS.md` and `.specify/memory/constitution.md`.
- Follow Conventional Commits (`feat:`, `fix:`, optional scope, `!:` or `BREAKING CHANGE:` for major bumps) so `scripts/release.ps1` can auto-detect `Major`/`Minor`/`Patch` versions via `scripts/Get-NextVersion.ps1`.
- Keep `README.md`, `DESIGN.md`, `AGENTS.md`, `docs/architecture.md`, and `docs/codebase-map.md` synchronized when changing workflows, supported presets/containers, persistence formats, or project layout, and follow the calendar-based `docs/CHANGELOG.md` rule in `AGENTS.md` for changelog-worthy changes.
- In `.github/workflows/*.yml`, pass `${{ ... }}` expressions through step `env:` variables rather than inline `pwsh` strings. Preserve `scripts/Get-ReleaseNotes.ps1`'s `$range --` ordering (`git log ... $range --`).
