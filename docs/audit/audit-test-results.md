# Final Verification & Test Results

**Repository:** `D:\projects\AliHaFFMPEG` (`ali-hm/AliHaFFMPEG`)
**Starting Revision:** `15885b83bc28a8669df40d1ecb23b071a6c0c068`
**Verification Date:** `2026-11-28`
**Environment:** Windows (desktop session), .NET SDK 10, `ffmpeg.exe` + `ffprobe.exe` available in `AliHaFFMPEG\bin\Debug\net10.0-windows\`, `FlaUI.UIA3` `5.0.0`, Python (`contrast-check.py`).

---

## 1. Baseline vs. Final Comparison

| Check | Baseline (`15885b8`) | Final Post-Phase E/F | Notes |
|---|---|---|---|
| `dotnet build AliHaFFMPEG.sln -c Release` | 0 warnings, 0 errors | **0 warnings, 0 errors** | Verified clean build (`dotnet clean` + rebuild) |
| Roslyn Analyzers (`EnableNETAnalyzers=true`, `latest-recommended`) | 0 errors; `CA1305` (20), `CA1310` (20), `CA2016` (4), `CA1068` (2) | **0 errors**; `CA1305` (0), `CA1310` (0), `CA2016` (0), `CA1068` (2 legacy public overloads only) | Remaining product diagnostics are non-bug style suggestions (`CA1861`, `CA1865`, `CA1870`, `CA1835`, `CA1051`, `CA1510`, `CA1822`, `CA2249`, `CA1846`, `CA1847`, `CA1852`, `CA1872`) |
| `dotnet list AliHaFFMPEG.sln package --vulnerable --include-transitive` | 0 vulnerable packages | **0 vulnerable packages** | Checked across all 4 projects |
| `AliHaFFMPEG.Core.Tests` (`Release`, headless) | 263 / 263 passed | **298 / 298 passed** (`0` failed, `0` skipped) | +35 new/expanded regression tests |
| `AliHaFFMPEG.UiTests` (`Release`, live `FlaUI.UIA3` against `AliHaFFMPEG.exe`) | 4 / 4 passed | **5 / 5 passed** (`0` failed, `0` skipped) | Added cancel mid-run / Retry Failed / 2-pass / restart persistence / single-file re-convert / modal checks; fails hard if `ffmpeg.exe` missing |
| `scripts/Get-ReleaseNotes.ps1` | Returned empty (`-- $range` bug later fixed) | **5 commits returned cleanly** | Verified live via `powershell -NoProfile -File .\scripts\Get-ReleaseNotes.ps1` |
| Inline UTF-8 BOM scan | 1 (`AliHaFFMPEG/publish commands.txt` at byte 171) | **0 inline BOMs** | Verified across all tracked + untracked text files |
| Em/En dash scan (`\u2013`, `\u2014`) | Untracked audit prompt only | **0** in all modified/created product, test, script, and audit files | Only pre-existing `docs/full-independent-software-audit.md` contains em dashes |

---

## 2. Executed Final Commands & Outcomes

1. **Clean Release Build & NuGet Vulnerability Check:**
   - `dotnet clean AliHaFFMPEG.sln -c Release --nologo`
   - `dotnet build AliHaFFMPEG.sln -c Release --nologo` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
   - `dotnet list AliHaFFMPEG.sln package --vulnerable --include-transitive` -> `0` vulnerable packages in all 4 projects.

2. **Roslyn Analyzer Verification:**
   - `dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended --nologo` -> `0 Error(s), 225 Warning(s)` across solution (`0` `CA1305`, `0` `CA1310`, `0` `CA2016` across `AliHaFFMPEG.Core` and `AliHaFFMPEG`).

3. **Core Unit & Regression Suite:**
   - `dotnet test AliHaFFMPEG.Core.Tests\AliHaFFMPEG.Core.Tests.csproj -c Release --no-build --nologo`
   - Result: **Passed! - Failed: 0, Passed: 298, Skipped: 0, Total: 298, Duration: 7 s**.

4. **Live Windows UI Automation Suite (`FlaUI.UIA3`):**
   - `dotnet test AliHaFFMPEG.UiTests\AliHaFFMPEG.UiTests.csproj -c Release --no-build --nologo`
   - Result: **Passed! - Failed: 0, Passed: 5, Skipped: 0, Total: 5, Duration: 1 m 59 s**.
   - Covered live UI workflows:
     1. Initial launch empty states, control accessibility names, keyboard `Tab` order, and `AboutForm` modal links (`Releases on GitHub`, `Source code on GitHub`).
     2. Preset browser filtering (`16` presets), saving custom presets, blank-name rejection, preset deletion, and Settings/Command preview updates.
     3. Real single-file conversion with `ffmpeg.exe`, `txtLog` integrity from char 0 (`ffmpeg version`), single-file re-convert `"All queued files are already converted."` guard, and `Remove Selected` empty-state restore.
     4. Multi-file queue batch conversion, real modal `Overwrite?` confirmation (`No`), `Clear Queue`, and destination folder cleanup.
     5. Mid-run cancellation (`Stop` -> `Stopping...` -> `"Canceled"` row), `Retry Failed` reset -> real 2-pass MP4 conversion (`TargetSizeMb`), and `settings.json` persistence across real process restart.

5. **WCAG 2.1/2.2 Color Contrast Verification (`antislop-human/contrast-check.py`):**

| Foreground | Background | Ratio | Normal Text (>= 4.5:1) | Usage |
|---|---|---|---|---|
| `#555555` | `#F0F0F0` | `6.54:1` | PASS | Muted hints/labels on WinForms `Control` |
| `#555555` | `#FFFFFF` | `7.46:1` | PASS | Empty queue cue on `ListView` |
| `#005A9E` | `#F0F0F0` | `6.23:1` | PASS | Active preset banner, links on `Control` |
| `#003F73` | `#F0F0F0` | `9.41:1` | PASS | Active link state |
| `#5B2C8E` | `#F0F0F0` | `8.39:1` | PASS | Visited link state |
| `#333333` | `#F0F0F0` | `11.09:1` | PASS | Codec summary label |
| `#B22222` (`Firebrick`) | `#F0F0F0` / `#FFFFFF` | `5.86:1` / `6.68:1` | PASS | Compatibility warning banner / Failed queue row |
| `#944C00` | `#FFFFFF` | `6.38:1` | PASS | `Converting...` queue row |
| `#146C2E` | `#FFFFFF` | `6.53:1` | PASS | `Done` queue row |
| `#696969` (`DimGray`) | `#FFFFFF` | `5.49:1` | PASS | `Canceled` queue row |

6. **Direct Tool / Runtime Probes Performed During Audit & Phase D-E:**
   - Verified `ffmpeg.exe` / `ffprobe.exe` behavior across still-image GIF (`stats_mode=single` exit `0` vs `fps=10` exit `-22`), `-strict -2` native `opus` across `.mkv`/`.webm`/`.ogg`/`.opus` (`exit=0`), `-i overlay.png` ordering, `mov_text`, `webm + copy`, `mpg`, `aac`, `wma`, `flv + mpeg4`, and `libx264` 10-bit `Profile`.
   - Verified `AppUpdater.CreateApplyScript` `.bat` error abort path via live `cmd.exe /c` execution against a corrupt zip inside `AppUpdaterScriptTests`.
   - Verified `powershell -NoProfile -File .\scripts\Get-ReleaseNotes.ps1` returns all 5 commits since `v2.2.0`.

---

## 3. Residual Limitations & Out-of-Scope Boundaries

- **GitHub Actions Remote Workflows:** `.github/workflows/build-and-test.yml` and `.github/workflows/release.yml` changes were statically verified against GitHub workflow expression-injection rules (`env:` indirection); live GitHub-hosted runner execution occurs only upon commit/push to GitHub (`forbidden` per workspace git policy without explicit user consent).
- **Live GitHub/BtbN Network Downloads & Self-Update Restart:** Verified end-to-end against deterministic in-memory `StubHttpHandler` mocks (`ResponseHeadersRead` chunked streaming, HTTP redirect downgrade rejection, `expectedSize` mismatch, `SHA256SUMS.txt` fail-closed guards, `CheckForUpdateAsync` prerelease filtering) and isolated temp-dir `cmd.exe /c` batch execution; live remote `api.github.com` release fetching and self-updating the running `AliHaFFMPEG.exe` process were not triggered over public internet in this test run.
- **Interactive Shutdown & Manual UNC Prompts:** `shutdown.exe` execution, live High Contrast OS theme switch broadcast, and interactive corrupt-`settings.json` / UNC destination `MessageBox` paths are verified by code inspection and unit/integration checks rather than host-destructive OS reboots or toggling Windows system-wide accessibility mode during the test session.
- **Tracked User Settings Files (`AUD-042`):** `.gitignore` now ignores `*.user` and `*.DotSettings.user`; removing already-tracked `AliHaFFMPEG.sln.DotSettings.user` and `AliHaFFMPEG/AliHaFFMPEG.csproj.user` via `git rm --cached` remains deferred to explicit user confirmation per workspace git rules.
