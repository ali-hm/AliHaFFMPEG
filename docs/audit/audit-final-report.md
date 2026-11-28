# Final Independent Software Audit & Acceptance Report

- **Project:** `ali-hm/AliHaFFMPEG` (`D:\projects\AliHaFFMPEG`)
- **Audit Protocol:** `docs/full-independent-software-audit.md` (Phases A through G, Sections 14, 16, 17, 18)
- **Starting Baseline Revision:** `15885b83bc28a8669df40d1ecb23b071a6c0c068` (`master`)
- **Evaluated Workspace State:** `HEAD` (`15885b8`) plus Phase D/E/F working-tree remediations (`39` modified tracked files, `1` new test file `AliHaFFMPEG.Core.Tests/NetworkAndInstallRegressionTests.cs`, `docs/full-independent-software-audit.md`, and `docs/audit/*`)
- **Audit Date:** `2026-11-28`
- **Role:** Independent Final Acceptance Auditor (read-only verification; did not author Phase D/E changes)
- **Verdict:** **CONDITIONALLY ACCEPTED**

---

## 1. Executive Summary

An independent read-only acceptance evaluation of `AliHaFFMPEG` was completed against the baseline revision `15885b8` and all Phase A through F audit artifacts under `docs/audit/`. Direct inspection of critical source files (`Downloader.cs`, `AppUpdater.cs`, `UpdateChecker.cs`, `FfmpegLocator.cs`, `CommandBuilder.cs`, `CompatibilityChecker.cs`, `MainForm.cs`, `AboutForm.cs`, `.github/workflows/release.yml`, `.github/workflows/build-and-test.yml`, `scripts/Get-ReleaseNotes.ps1`, `scripts/release.ps1`) and independent test execution confirm that the codebase architecture (`AliHaFFMPEG` thin WinForms layer over `AliHaFFMPEG.Core`), security boundaries, FFmpeg command generation, async cancellation, and accessibility controls are substantially hardened compared to baseline.

Independent Phase G verification confirmed:
- Clean Release solution build: `0 Warning(s)`, `0 Error(s)`.
- Roslyn analyzer build (`EnableNETAnalyzers=true`, `AnalysisLevel=latest-recommended`): `0 Error(s)` (`0` remaining `CA1305`, `CA1310`, `CA2016`; `2` `CA1068` retained on legacy public `Downloader.DownloadFileAsync` signature for backward compatibility).
- Vulnerable package scan: `0` vulnerable NuGet packages across all 4 projects.
- Headless unit and regression suite (`AliHaFFMPEG.Core.Tests`): `298 / 298` passed (`0` failed, `0` skipped, up from `263` baseline).
- Live Windows UI Automation suite (`AliHaFFMPEG.UiTests` via `FlaUI.UIA3`): `5 / 5` passed (`0` failed, `0` skipped, up from `4` baseline), running real `ffmpeg.exe` single-file, 2-pass MP4, cancel mid-run, `Retry Failed`, overwrite prompt, and `settings.json` restart persistence checks.
- `scripts/Get-ReleaseNotes.ps1` executed cleanly against git history, returning `5` commits since `v2.2.0` with `--` range protection and `<`/`>` escaping.

All `1` Critical and `18` High confirmed defects (`AUD-001`..`AUD-019`) have verified fixes on disk with regression coverage. Verification boundary limits and minor workspace items remain and prevent an unconditional `ACCEPTED` rating without explicit owner acknowledgment:
1. Remote GitHub Actions workflows (`.github/workflows/release.yml`, `.github/workflows/build-and-test.yml`) and `release.ps1` remote publishing were verified statically only (no remote push/runner execution).
2. Live public internet downloads from GitHub Releases / `BtbN/FFmpeg-Builds` and full valid-zip live restart replacement of `AliHaFFMPEG.exe` were tested via deterministic `StubHttpHandler` mocks and corrupt-zip `cmd.exe /c` execution rather than live public endpoints.
3. OS-wide interactive paths (`shutdown.exe`, live OS High Contrast theme toggle, interactive corrupt-`settings.json` / UNC prompts, and hardware GPU encoding on an NVENC/QSV/AMF host) were verified by inspection and non-destructive tests.
4. Tracked IDE files (`AliHaFFMPEG.sln.DotSettings.user` and working-tree-modified `AliHaFFMPEG/AliHaFFMPEG.csproj.user`) remain in git awaiting user decision (`AUD-042`), and `docs/audit/audit-state.md` was flagged at audit review time as requiring final Phase G synchronization (synchronized after receipt of this verdict).

---

## 2. Source & Feature Coverage

### 2.1 First-Party File Inventory & Reading Coverage

Verified directly against `git ls-files` (`66` tracked files) plus `2` non-generated untracked files (`AliHaFFMPEG.Core.Tests/NetworkAndInstallRegressionTests.cs` and `docs/full-independent-software-audit.md`), matching the `68` items cataloged in `docs/audit/audit-coverage.md`:

| Scope Category | Count | Accounted For | Review Status |
|---|---:|---:|---|
| Core library (`AliHaFFMPEG.Core/*.cs`, `.csproj`) | 17 | 17 (100%) | 17/17 fully read & verified |
| WinForms UI (`AliHaFFMPEG/*.cs`, `.Designer.cs`, `.resx`, `.csproj`, `.csproj.user`, `publish commands.txt`) | 16 | 16 (100%) | 16/16 fully read & verified |
| Binary application icon (`AliHaFFMPEG/app.ico`) | 1 | 1 (100%) | Excluded (justified binary asset; load verified via `AppIcon.cs`) |
| Test suites (`AliHaFFMPEG.Core.Tests/*`, `AliHaFFMPEG.UiTests/*`) | 14 | 14 (100%) | 14/14 fully read & executed |
| CI, scripts, solution & IDE config (`.github/*`, `scripts/*`, `.sln`, `.DotSettings.user`, `.gitignore`, `.vscode/*`) | 10 | 10 (100%) | 10/10 fully read (`parse_partial` PowerShell files read directly from disk) |
| Documentation & audit protocol (`README.md`, `DESIGN.md`, `AGENTS.md`, `LICENSE`, `anti-slop/*`, `docs/full-independent-software-audit.md`) | 7 | 7 (100%) | 7/7 fully read |
| Binary README screenshots (`docs/screenshots/*.png`) | 3 | 3 (100%) | Excluded (justified binary PNG assets) |
| **Total First-Party Inventory** | **68** | **68 (100%)** | **64/64 non-binary files read; 4/4 binary exclusions justified** |

Note: `codebase-memory-mcp` (`D-projects-AliHaFFMPEG`, indexed `2026-11-28T08:13:35Z`) reported `parse_partial` on `scripts/Get-ReleaseNotes.ps1` (lines 24, 39), `scripts/capture-screenshots.ps1` (line 11), and `scripts/release.ps1` (lines 126-127, 252-253). All flagged scripts and critical `.cs`/`.yml` files were spot-read directly from disk in Phase G.

### 2.2 Feature & Requirements Traceability

Verified against `docs/audit/verification-matrix.md` and `docs/audit/architecture-risk-map.md`:

| Workflow / Requirement Area | Status | Evidence Summary |
|---|---|---|
| Startup ordering & missing-FFmpeg safety (`AUD-001`, `AUD-036`, `AUD-050`) | Tested with limitations | `MainForm_Load` loads presets/settings before `ShowAboutDialog()`; `_uiSettingsLoaded` and disposal guards verified on disk; `settings.json` restart persistence verified via `UiTests`; corrupt-`settings.json` dialog and global exception hooks verified by inspection |
| Command generation, catalogs, 2-pass & locale invariance (`AUD-007`..`014`, `AUD-027`..`032`, `AUD-044`..`047`) | Verified | `298/298` Core tests including `sv-SE`/`de-DE` culture tests, live `ffmpeg.exe` probes in `UiTests` (`Remux`, `libx264`, 2-pass `TargetSizeMb`) and Specialist S1 matrix |
| CLI argument safety & overwrite protection (`AUD-006`, `AUD-009`, `AUD-021`, `AUD-024`, `AUD-031`) | Verified | `SecurityValidatorTests`, `MoreCommandBuilderTests`, `CompatibilityAndUpdateTests`, and live `UiTests` `Overwrite?` modal decline + `C:relative` destination block |
| Downloader, self-updater & tool lookup (`AUD-003`..`005`, `AUD-020`, `AUD-023`, `AUD-025`, `AUD-049`) | Tested with limitations | `NetworkAndInstallRegressionTests` (`StubHttpHandler`, zip-slip, DLL allowlist, rollback on lock, `FfmpegLocator`), `AppUpdaterScriptTests` (all 12 batch-unsafe chars, `cmd.exe /c` bad-zip abort); live GitHub HTTP endpoints and live valid-zip app restart not run |
| Process lifecycle, cancellation & concurrency (`AUD-015`..`018`, `AUD-022`, `AUD-033`..`035`, `AUD-038`) | Verified | `ProcessRunner` timeout/cancel/flood tests + live `UiTests` mid-run `Stop` -> `Canceled` -> `Retry Failed`, `txtLog` integrity, single-file re-convert guard |
| WinForms UI, `DESIGN.md` & accessibility (`AUD-039`, `AUD-040`, `AUD-051`, `AUD-052`, `AUD-054`) | Tested with limitations | `5/5` live `UiTests` (`TabIndex`, `AccessibleName`, `AboutForm` links, `Escape`/`Close`, blank preset validation); `SystemInformation.HighContrast` + `UserPreferenceChanged` disposal verified on disk; OS High Contrast mode switch not live-toggled |
| CI/CD & release automation (`AUD-002`, `AUD-042`, `AUD-048`, `AUD-055`) | Tested with limitations | `Get-ReleaseNotes.ps1` verified live (`5` commits); `.github/workflows/release.yml`, `build-and-test.yml`, and `scripts/release.ps1` statically verified; GitHub Actions runners not triggered |

---

## 3. Findings by Severity

All `58` consolidated findings (`AUD-001`..`AUD-058`) from `docs/audit/audit-findings.md` were cross-checked against `docs/audit/audit-fixes.md` and disk state:

| Severity | Total | Fixed | Mitigated (Requires Follow-up) | Documented / Verified Closed | Unresolved Confirmed Defects |
|---|---:|---:|---:|---:|---:|
| Critical | 1 | 1 | 0 | 0 | **0** |
| High | 18 | 18 | 0 | 0 | **0** |
| Medium | 24 | 22 | 1 (`AUD-042`) | 1 (`AUD-043`) | **0** |
| Low / Info | 15 | 13 | 0 | 2 (`AUD-056`, `AUD-058`) | **0** |
| **Total** | **58** | **54** | **1** | **3** | **0** |

Representative high-impact findings addressed:
- **Critical (1):** `AUD-001` (startup missing-FFmpeg `AboutForm` exit wiping `settings.json` and causing `_formCts` `ObjectDisposedException`).
- **High (18):** `AUD-002` (GitHub Actions `release.yml` PowerShell expression injection), `AUD-003` (fail-open FFmpeg SHA256 verification and wildcard `*.dll` extraction), `AUD-004` (unanchored `cmd.exe`/`powershell`/`xcopy`/`explorer.exe`/`shutdown.exe` CWD hijack), `AUD-005` (`AppUpdater` `.bat` unguarded `Expand-Archive`, missing `chcp 65001`, silent error relaunch, synchronous UI hashing, active conversion exit race), `AUD-006` (CWD `presets.settings` import, unconditional `-y` breaking `-n`, positional `ExtraArgs` overwrite bypass), `AUD-007`..`AUD-014` (audio/cover-art 2-pass crashes, GIF `0:V:0` / still-image failures, `-i` `ExtraArgs` placement, native `opus` `-strict -2`, `ProgressParser` `Infinity`, `ComputeTargetBitrate` overflow, sub-ms `-t 0` truncation, 7 missing fatal `CompatibilityChecker` rules, culture-sensitive formatting across Core/tests), `AUD-015`..`AUD-018` (`RefreshEncodersAsync` mid-conversion clobber, single-file duplicate re-convert, uncanceled batch `ffprobe`, interactive `chkShutdown`/drag-drop during conversion, stale `UpdateProgressUi` overwrite), and `AUD-019` (major Core/UI test coverage gaps).
- **Medium (24):** `AUD-020`..`AUD-043` covering per-hop HTTPS redirect guards, read-idle timeouts, dash-prefixed `ffprobe`/`ffmpeg` paths, bounded locked `ProcessRunner` pipes, `FfmpegLocator` rooted `PATH` checks, UNC destination confirmation, `UpdateChecker` `draft`/`prerelease`/`IsValidRepository("./.")`/`SHA256SUMS.txt` precedence, NTFS reparse-point loop prevention, `TargetSizeMb` `"0.####"` precision, missing preset codec warnings, `UpdateMediaInfoAsync` 100ms debounce, `UpdateLogUi` scroll-preserving append, unique log filenames, corrupt `settings.json` backup/warning, case-insensitive presets, `AboutForm` concurrent checks & `ToolsChanged`, `PresetNameForm` DPI/blank check, `SystemInformation.HighContrast` theme handling, dead-code removal, `.gitignore`/docs/version tests (`AUD-042`), and `128 kbps` MKV/WebM copy-audio estimation (`AUD-043`).
- **Low / Info (15):** `AUD-044`..`AUD-058` covering compatibility wording, duration saturation bounds, stale disabled profile capture, explicit GIF `Scale = "480"`, CI/release script hardening, `AboutForm.OpenUrl` HTTPS check, `Program.cs` unhandled exception hooks, UIA naming/WCAG 2.5.3/mnemonics/column resizing, comment unslopping, and documentation sync.

---

## 4. Repairs Independently Verified on Disk

Spot-reads and independent test runs verified the following critical changes in actual files on disk:

1. **Downloader & FFmpeg Installer (`AliHaFFMPEG.Core/Downloader.cs`):**
   - `SendHttpsAsync` enforces `AllowAutoRedirect = false`, manual redirect loop up to `MaxRedirects = 8`, per-hop `UriSchemeHttps` validation, and `timeoutCts` (`TimeSpan.FromSeconds(60)` for file downloads; `15s`/`20s` for API/checksum metadata).
   - `DownloadFileAsync` streams via `HttpCompletionOption.ResponseHeadersRead`, enforces `ReadIdleTimeout` (`60s`), `MaxDownloadBytes` (`1 GB`), exact `ContentLength` and `expectedSize` byte checks, atomic `.part-*` sidecar move, and `finally` cleanup.
   - `FfmpegManager.DownloadAndInstallAsync` fails closed when release metadata, `checksums.sha256`, or SHA256 digest is unavailable; rethrows `OperationCanceledException` in `ResolveWindowsBuildAsync` and `ResolveSha256FromUrlAsync`.
   - `FfmpegManager.InstallFromArchive` extracts via `ExtractArchiveSafely` (zip-slip `..`/rooted/`:`/root-prefix checks, `2000` entry cap, streamed `maxExtractedBytes` cap), restricts DLLs via `VersionedFfmpegDllPrefixes` (`avcodec-`, `avdevice-`, `avfilter-`, `avformat-`, `avutil-`, `postproc-`, `swresample-`, `swscale-`), and creates `.bak-*` backups with `RollbackCopies` on `IOException`/`UnauthorizedAccessException` before pruning stale versioned DLLs.
   - Verified by `NetworkAndInstallRegressionTests` (redirect downgrade, redirect loop, chunked streaming, size mismatch, fail-closed SHA256, zip-slip, `version.dll`/`CoreCLR.dll` rejection, live locked-file rollback).

2. **Self-Updater & Binary Resolution (`AliHaFFMPEG.Core/AppUpdater.cs`, `AliHaFFMPEG.Core/UpdateChecker.cs`, `AliHaFFMPEG.Core/FfmpegLocator.cs`):**
   - `AppUpdater.CreateApplyScript` writes UTF-8 without BOM, sets `chcp 65001 > nul` and `cd /d "%SystemRoot%\System32"`, anchors `powershell.exe` and `xcopy.exe` to `%SystemRoot%\System32`, replaces `Expand-Archive` with inline `System.IO.Compression.ZipFile` traversal/entry (`2000`)/byte (`1 GB`) guards, checks `if errorlevel 1 goto :cleanup` / `:done` before deleting or relaunching, extends `Wait-Process` timeout to `60s`, and rejects all 12 `UnsafeBatchChars`.
   - `AppUpdater.TryStartApplier` and `OpenFolder` anchor `cmd.exe`/`explorer.exe` to Windows system folders and use `ArgumentList`.
   - `UpdateChecker` rejects `"./."` and dot-edge owner/repo names, ignores `"draft": true` and `"prerelease": true`, validates `https://` URLs at parse time, and prioritizes `SHA256SUMS.txt` ahead of whole-token line matches in release notes.
   - `FfmpegLocator.FindTool` checks `Path.IsPathFullyQualified` on `PATH` segments, ignoring `.` and drive-relative entries.
   - Verified by `AppUpdaterScriptTests` (all 12 unsafe chars, live `cmd.exe /c` bad-zip abort test, `VerifyDownloadedFile`, `TryStartApplier`), `CompatibilityAndUpdateTests`, and `NetworkAndInstallRegressionTests`.

3. **FFmpeg Command Builder, Compatibility & Parsers (`AliHaFFMPEG.Core/CommandBuilder.cs`, `CompatibilityChecker.cs`, `FfmpegArgValidator.cs`, `MediaInfoReader.cs`, `ProgressParser.cs`, `TimeParser.cs`, `ProcessRunner.cs`):**
   - `CommandBuilder` hoists `-i <path>` pairs from `ExtraArgs` before `-map`, preserves `0:V:0` + `stats_mode=single` for still-image GIFs, emits `-strict -2` for native `opus`, clamps `ComputeTargetBitrate` (`64..1,000,000`), enforces `Crf` (`0..63`) and trim span `>= 0.0001s` (`0.######` formatting), quotes Windows shell metacharacters in `FormatDisplayArg`, protects leading-dash relative output paths with `.\`, and applies `CultureInfo.InvariantCulture` throughout.
   - `CompatibilityChecker` catches positional `ExtraArgs` tokens, `-vf`+`copy`, `ScaleHeight`+`-filter_complex`, odd scale heights, `libx264` 8-bit profiles with 10-bit pixel formats, `mov_text` outside `mp4`/`mov`/`ts`/`mpg`, `webm` subtitle `copy`, and `mpg`/`aac`/`wma`/`flv` mismatches.
   - `MediaInfoReader` passes `-i` with `Path.GetFullPath`, checks `ExitCode != 0`, bounds `MaxReasonableDurationSeconds` (`1e9`), formats bitrate with `CultureInfo.InvariantCulture`, sets `HasVideoStream` and `IsStillImage`, and rejects `{}` empty payloads.
   - `ProgressParser` checks `double.IsFinite` and `OrdinalIgnoreCase` `"x"` suffix; `ProcessRunner` bounds stdout/stderr (`2M` chars) under locks, cancels pipes if drain times out, validates `timeoutMs >= 0`, and removed raw-`Arguments` overloads.
   - Verified across `298/298` `AliHaFFMPEG.Core.Tests` including `sv-SE`/`de-DE` culture tests.

4. **WinForms UI, State Machine & Accessibility (`AliHaFFMPEG/MainForm.cs`, `AboutForm.cs`, `PresetBrowserForm.cs`, `PresetNameForm.cs`, `Program.cs`, Designer files):**
   - `MainForm_Load` calls `LoadPresets()` and `LoadUiSettings()` before the missing-FFmpeg prompt, protects close saves with `_uiSettingsLoaded`, backs up and warns on corrupt `settings.json`, disables `chkShutdown`/`chkNotify` and `DragEnter` (`None`) while converting, cancels batch `ffprobe` via `_convertCts`, enforces `Path.IsPathFullyQualified` and UNC confirmation on `DestFolder`, guards `CollectItemsToConvert` at `_queue.Count >= 1`, preserves `-n`/`-y` in `RunFfmpegAsync`, checks extra positional outputs in `ConfirmOverwrites`, stops `UpdateProgressUi` after `!converting`, prevents `RefreshEncodersAsync` clobbering during conversion, tracks `SystemInformation.HighContrast` with `UserPreferenceChanged` unsubscription in `Dispose` across all themed forms, and fixes `PresetNameForm` blank validation and `AutoScaleDimensions(7F, 15F)`.
   - `AboutForm` blocks updates while conversions run, verifies checksums via `Task.Run`, validates `UriSchemeHttps` in `OpenUrl`, updates `AccessibleName` to match visible link text, and scales stacked gaps by `DeviceDpi`.
   - Verified by `5/5` live `FlaUI.UIA3` `WinFormsClickThroughTests`.

5. **CI/CD, Scripts & Docs (`.github/workflows/release.yml`, `build-and-test.yml`, `scripts/Get-ReleaseNotes.ps1`, `scripts/release.ps1`, `README.md`, `publish commands.txt`):**
   - `.github/workflows/release.yml` moves all `${{ ... }}` expressions into `env:` variables and validates `^v\d+\.\d+\.\d+$`.
   - `.github/workflows/build-and-test.yml` adds `permissions: contents: read`, installs `ffmpeg` if absent, and adds `dotnet test AliHaFFMPEG.UiTests`.
   - `scripts/Get-ReleaseNotes.ps1` adds `--` before git log range and escapes `<`/`>`; verified live returning `5` commits.
   - `AliHaFFMPEG/publish commands.txt` removed the mid-file UTF-8 BOM and added `/p:DebugType=none`; `README.md` documents `Canceled` status and Remote note preservation.

---

## 5. Unresolved Issues, Residual Risks & Verification Limitations

No confirmed Critical or High defects remain open. The following residual items, governance notes, and verification boundaries remain:

| Item / ID | Classification | Description & Impact | Required Owner Decision / Mitigation |
|---|---|---|---|
| Remote CI Execution (`.github/workflows/release.yml`, `build-and-test.yml`, `scripts/release.ps1`) | Verification limitation | Workflows and release orchestration passed static review only; live GitHub Actions runners (`choco install ffmpeg`, `UiTests` on `windows-latest`, `release.yml` publish) could not run without pushing commits/tags | Verify first CI run on `master` push / PR and dry-run next tag release |
| Live Public Network & Live App Self-Update (`Downloader`, `UpdateChecker`, `AppUpdater`) | Verification limitation | HTTP checks used deterministic `StubHttpHandler` mocks; `AppUpdater` `.bat` execution tested corrupt-zip abort in `cmd.exe /c` rather than live valid-zip replacement of a running `AliHaFFMPEG.exe` over public GitHub CDN | Accept mock + isolated integration evidence, or smoke-test once against a published release asset |
| Interactive OS & GPU-Specific Paths (`shutdown.exe`, High Contrast OS toggle, GPU encoders, corrupt `settings.json` / UNC dialogs) | Verification limitation | Verified via source inspection rather than host-destructive OS shutdown, system-wide accessibility switch, or GPU hardware (`ProbeWorkingHardwareEncodersAsync` returned `[]` on audit host) | Accept inspection evidence; test on GPU-equipped/High-Contrast workstation if targeted |
| Tracked User IDE Files (`AUD-042`) | Mitigated / Workspace debt | `.gitignore` ignores future `*.user` and `*.DotSettings.user`, but `AliHaFFMPEG.sln.DotSettings.user` and `AliHaFFMPEG/AliHaFFMPEG.csproj.user` remain tracked in Git, and `AliHaFFMPEG.csproj.user` has `+6` working-tree lines from Designer usage | Decide whether to run `git checkout -- AliHaFFMPEG/AliHaFFMPEG.csproj.user` and/or `git rm --cached AliHaFFMPEG.sln.DotSettings.user AliHaFFMPEG/AliHaFFMPEG.csproj.user` before committing |
| `docs/audit/audit-state.md` Checkpoint Lag | Documentation lag (non-product) | `docs/audit/audit-state.md` was flagged during Phase G audit as still reflecting Phase D; updated immediately after receipt of this report | Synchronized in final Phase G closeout |
| `AUD-043` Copy-Audio Bitrate Estimate | Accepted domain heuristic | When `AudioCodec = "copy"` and MKV/WebM omits stream `bit_rate`, `ComputeTargetBitrate` falls back to `128 kbps`; lossless copied audio (e.g., DTS/FLAC) can overshoot `TargetSizeMb` | Accepted design limitation unless container-level bitrate subtraction is added later |
| Batch-Unsafe Path Guard (`AppUpdater`) & Remaining System Calls (`MainForm.cs`) | Accepted design constraint / Low note | Paths containing `%`, `!`, `^`, `&`, `|`, `<`, `>`, `"`, `` ` `` reject self-update cleanly; `MainForm.cs` `shutdown.exe` (`"/s /t 60"`) and `explorer.exe` (`"/select,\"...\""`) remain anchored to system directories with raw argument syntax (constant literal and Explorer-required `/select` syntax) | No immediate action required |

---

## 6. Results by Discipline

| Discipline Cluster | Independent Assessment | Evidence & Notes |
|---|---|---|
| **Functional Correctness, Media Domain & Math (`S1`)** | **Verified** | All 18 presets, audio-only/cover-art/still-image edge cases, 2-pass clamping, sub-ms trims, `-i` `ExtraArgs` hoisting, native `opus`, and 7 compatibility rules confirmed fixed and covered by `Core.Tests` + `UiTests` |
| **Security, Updater, Network & OS Safety (`S2`)** | **Tested with limitations** | Injection (`release.yml`), fail-closed SHA256, zip-slip/byte/entry caps, DLL allowlist, rollback, per-hop HTTPS redirects, `System32` anchoring, relative `PATH` rejection, `-n` preservation, and reparse-point skip verified on disk and via `StubHttpHandler`/unit tests; live GitHub network and CI runner unexecuted |
| **Architecture, WinForms State Machine, Concurrency & Accessibility (`S3`)** | **Tested with limitations** | Startup/disposal order (`AUD-001`), batch CTS cancellation, UI lockouts, `UpdateProgressUi` guard, `RefreshEncodersAsync` deferral, `HighContrast` + `UserPreferenceChanged` unsubscription, `TabIndex`, `AccessibleName`, and `5/5` live `FlaUI.UIA3` suite pass; live OS High Contrast switch and `shutdown.exe` verified by inspection |
| **Clean Code, Unslopping, Static Analysis, Culture & Docs (`S4`)** | **Verified (with minor git hygiene follow-up)** | `0` build warnings, `0` analyzer errors (`0` `CA1305`/`CA1310`/`CA2016`), `0` inline BOMs, `0` em/en dashes, invariant culture across numeric CLI/JSON formatting, dead sync/raw-`Arguments` wrappers removed; tracked `.user` / `.csproj.user` cleanup and `audit-state.md` sync noted |
| **QA, Testing, Boundary & Failure Injection (`S5`)** | **Verified** | `298/298` Core tests (+35 added/expanded) and `5/5` live UI tests (`ffmpeg.exe` required, no silent skip) executed cleanly with `0` failures and `0` vulnerable packages |

---

## 7. Section 18 Acceptance Gate Results

| # | Gate | Target | Measured Result & Evidence | Status |
|---:|---|---|---|---|
| 1 | First-party source inventory | 100% accounted for | `68 / 68` items accounted for (`66` tracked + `NetworkAndInstallRegressionTests.cs` + `audit` protocol) in `audit-coverage.md` | **PASS** |
| 2 | Applicable first-party source review | 100% fully read and reviewed | `64 / 64` non-binary files read; `4` binary assets excluded with justification | **PASS** |
| 3 | Specialist applicability | 100% assessed and documented | `29 / 29` candidate disciplines classified with justifications in `specialist-applicability.md` | **PASS** |
| 4 | Implemented features mapped | 100% | Mapped across `architecture-risk-map.md`, `audit-coverage.md`, and `verification-matrix.md` | **PASS** |
| 5 | Requirements traceability | 100% accounted for; gaps documented | `README.md`, `DESIGN.md`, `AGENTS.md` traced in `verification-matrix.md`; ambiguity/limits documented | **PASS** |
| 6 | Critical workflow verification | 100% verified | Core & local conversion/UI workflows verified (`298` Core + `5` FlaUI); remote CI, live GitHub network, OS High Contrast toggle, and `shutdown.exe` tested with limitations / inspection | **PARTIAL (Documented limitations)** |
| 7 | Security-critical workflow verification | 100% verified | Validator, `ArgumentList`, zip-slip, DLL allowlist, rollback, `FfmpegLocator`, and batch error abort tested live; HTTPS redirects/checksums tested via `StubHttpHandler`; `release.yml` reviewed statically | **PARTIAL (Documented limitations)** |
| 8 | Unresolved confirmed Critical defects | 0 | `0` (`AUD-001` fixed and verified) | **PASS** |
| 9 | Unresolved confirmed High defects | 0 | `0` (`AUD-002`..`AUD-019` fixed and verified) | **PASS** |
| 10 | Unresolved actionable Medium defects | 0 unless authorized | `0` unaddressed (`22` fixed; `AUD-042` mitigated awaiting git index choice; `AUD-043` documented domain risk) | **PASS (With accepted items)** |
| 11 | Low-severity defects | Resolve where practical; document remainder | `13 / 15` fixed; `2` documented/closed (`AUD-056`, `AUD-058`) | **PASS** |
| 12 | Unexplained test failures | 0 | `0` failures (`298/298` Core tests, `5/5` FlaUI UI tests, `0` build warnings, `0` analyzer errors, `0` vulnerable packages) | **PASS** |
| 13 | Regression verification of significant fixes | 100% | Regression coverage added in `NetworkAndInstallRegressionTests.cs`, `AppUpdaterScriptTests.cs`, `MoreCommandBuilderTests.cs`, `ParserTests.cs`, `CompatibilityAndUpdateTests.cs`, `BuiltInPresetsTests.cs`, `AppVersionTests.cs`, and `WinFormsClickThroughTests.cs` | **PASS** |
| 14 | Unjustified review exclusions | 0 | `0` (`app.ico` and `docs/screenshots/*.png` explicitly justified) | **PASS** |

---

## 8. Independent Acceptance Verdict

**Verdict: CONDITIONALLY ACCEPTED**

Per Section 14 Phase G of `docs/full-independent-software-audit.md`, the software is **CONDITIONALLY ACCEPTED** rather than unconditionally `ACCEPTED` because, although zero unresolved Critical/High defects exist and all automated build, analyzer, dependency, Core unit (`298/298`), and live WinForms UI (`5/5`) checks pass cleanly, Gates 6 and 7 carry explicit environment-boundary limitations (mocked external GitHub HTTP/CDN endpoints, unexecuted remote GitHub Actions workflows, non-live `shutdown.exe` / OS High Contrast toggle / GPU probe, and tracked `.user` workspace state `AUD-042`) that require authorized acceptance by the repository maintainer before release. This verdict is an independent technical evaluation and does not constitute human release authorization.

---

## 9. Recommended Next Steps

1. **Resolve tracked IDE user files (`AUD-042`):** Decide whether to revert `AliHaFFMPEG/AliHaFFMPEG.csproj.user` (`git checkout -- AliHaFFMPEG/AliHaFFMPEG.csproj.user`) and untrack both user files (`git rm --cached AliHaFFMPEG.sln.DotSettings.user AliHaFFMPEG/AliHaFFMPEG.csproj.user`) so `.gitignore` takes effect.
2. **Review and commit:** Review `git diff` across the `39` modified files plus new tests/audit artifacts, then commit on `master` (or an audit branch) once accepted.
3. **Verify CI & live release path on first push:** Confirm `.github/workflows/build-and-test.yml` passes both `Core.Tests` and `UiTests` on `windows-latest`, and perform an end-to-end live check of in-app update download/restart against a real GitHub Release when publishing the next version.
