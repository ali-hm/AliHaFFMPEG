# Specialist S2 Report: Application Security, Threat Modeling, HTTP/TLS, Updater/Downloader, OS/Process Safety, Release & CI Operations

- **Target Repository:** `D:\projects\AliHaFFMPEG` (`ali-hm/AliHaFFMPEG`)
- **Baseline Commit:** `15885b83bc28a8669df40d1ecb23b071a6c0c068`
- **Audit Scope:** Tier 3 Auditor (full direct disk read of all assigned files + caller/graph verification via `codebase-memory-mcp`)
- **Date:** `2026-11-28`

---

## 1. Files & Line Ranges Examined

All 15 assigned files (plus core collaborators and security/updater test suites for caller and assertion verification) were read in full directly from disk:

| # | File | Lines | Notes |
|---|---|---:|---|
| 1 | `AliHaFFMPEG.Core/FfmpegArgValidator.cs` | 1-323 | Option/codec/bitrate/fps/scale validation, `ExtraArgs` tokenizer |
| 2 | `AliHaFFMPEG.Core/ProcessRunner.cs` | 1-177 | Async stdout/stderr process capture, timeouts, cancellation |
| 3 | `AliHaFFMPEG.Core/UpdateChecker.cs` | 1-307 | GitHub release polling, tag parsing, asset/SHA256 selection |
| 4 | `AliHaFFMPEG.Core/Downloader.cs` | 1-583 | HTTPS `DownloadFileAsync`, `FfmpegManager` resolve/install/extract |
| 5 | `AliHaFFMPEG.Core/AppUpdater.cs` | 1-322 | `AppVersion`, `.bat` self-updater, SHA256 verify, `OpenFolder` |
| 6 | `AliHaFFMPEG.Core/FfmpegLocator.cs` | 1-48 | `ffmpeg.exe` / `ffprobe.exe` lookup in app dir and `PATH` |
| 7 | `AliHaFFMPEG.Core/MediaInfoReader.cs` | 1-266 | `ffprobe` invocation and JSON/duration parsing |
| 8 | `AliHaFFMPEG/AboutForm.cs` | 1-447 | About UI, update install flow, FFmpeg download flow, `OpenUrl` |
| 9 | `AliHaFFMPEG/MainForm.cs` | 1-2163 | Presets/settings JSON, queue/drag-drop, `RunFfmpegAsync`, `shutdown`, `explorer`, logs |
| 10 | `.github/workflows/build-and-test.yml` | 1-31 | CI build and unit test workflow |
| 11 | `.github/workflows/release.yml` | 1-149 | Tag/dispatch release build, checksums, GitHub release publishing |
| 12 | `scripts/release.ps1` | 1-300 | Local/Remote release orchestrator (`parse_partial` in graph; full disk read) |
| 13 | `scripts/Get-ReleaseNotes.ps1` | 1-61 | Git commit subject changelog generator (`parse_partial` in graph; full disk read) |
| 14 | `scripts/capture-screenshots.ps1` | 1-98 | Debug UI screenshot capture helper (`parse_partial` in graph; full disk read) |
| 15 | `AliHaFFMPEG/publish commands.txt` | 1-29 | Manual publish/release reference (not tracked in graph; full disk read) |

Supporting files read for caller/contract/test verification: `AliHaFFMPEG.Core/CommandBuilder.cs` (1-824), `AliHaFFMPEG.Core/CompatibilityChecker.cs` (1-167), `AliHaFFMPEG.Core/EncoderCatalog.cs` (1-248), `AliHaFFMPEG.Core/ContainerCatalog.cs` (1-70), `AliHaFFMPEG.Core/MyPreset.cs` (1-34), `AliHaFFMPEG.Core/ConversionSettings.cs` (1-35), `AliHaFFMPEG.Core/TimeParser.cs` (1-94), `AliHaFFMPEG.Core/ProgressParser.cs` (1-67), `AliHaFFMPEG/Program.cs` (1-23), `AliHaFFMPEG/AppIcon.cs` (1-58), `AliHaFFMPEG/PresetBrowserForm.cs` (1-69), `AliHaFFMPEG/PresetNameForm.cs` (1-27), `AliHaFFMPEG/MainForm.resx` (40-126), `.gitignore`, `README.md`, `AGENTS.md`, `DESIGN.md`, `AliHaFFMPEG/*.csproj`, `AliHaFFMPEG.Core.Tests/{AppUpdaterScriptTests,SecurityValidatorTests,FfmpegManagerTests,CompatibilityAndUpdateTests,ParserTests}.cs`.

Graph & coverage verification (`codebase-memory-mcp`):
- `list_projects` confirmed project `D-projects-AliHaFFMPEG` (`1049` nodes, `4370` edges, indexed `2026-11-28T06:27:16Z`).
- `check_index_coverage` on all 16 key paths returned clean coverage for C# files, flagged `parse_partial` on the three `.ps1` scripts, and noted `publish commands.txt` was `not_tracked`; all flagged and unindexed files were read directly from disk.

---

## 2. Threat Model Summary & Verification Probes Run

### Trust Boundaries
1. **Untrusted local media & filesystem inputs:** Input file paths, filenames (including `-` prefixes, non-ASCII, UNC paths), directory trees dropped onto `MainForm` (including NTFS junctions/reparse points), media metadata returned by `ffprobe.exe`, `DestFolder` values, and legacy `./presets.settings` in CWD.
2. **Untrusted user/shared configuration:** `ExtraArgs`, `%APPDATA%\AliHaFFMPEG\presets.json`, `%APPDATA%\AliHaFFMPEG\settings.json` (`UpdateRepository`, `DestFolder`), and environment overrides (`ALIHA_DATA_DIR`, `ALIHA_SKIP_UPDATE_CHECK`). Note that `ExtraArgs` intentionally grants power-user access to FFmpeg flags (`-i`, `-filter_complex`, `-vf movie=...`) when typed by the local user, while `presets.json` / `./presets.settings` can introduce those settings opaquely.
3. **Untrusted network / third-party release surfaces:** GitHub Releases API JSON, `SHA256SUMS.txt` / `checksums.sha256`, HTTP redirect chains, downloaded `.zip`/`.exe` streams, and extracted archive contents from `ali-hm/AliHaFFMPEG`, `BtbN/FFmpeg-Builds`, or a configured fork `UpdateRepository`.
4. **Local process / OS execution boundaries:** `ffmpeg.exe` / `ffprobe.exe` resolution via `AppContext.BaseDirectory` and `PATH`, system utilities (`cmd.exe`, `powershell`, `xcopy`, `explorer.exe`, `shutdown`), and `AppUpdater` `.bat` generation.
5. **CI/CD & release automation boundaries:** `workflow_dispatch` inputs, Git tag refs, commit subjects, local staging directories, and `GITHUB_TOKEN` (`contents: write`).

### Non-Destructive Probes Executed
All behavioral probes ran read-only or inside isolated `$env:TEMP` directories and cleaned up immediately:
1. **Test & dependency baseline:** `dotnet test AliHaFFMPEG.Core.Tests -c Release` (`263/263` passed, `0` failed) and `dotnet list AliHaFFMPEG.sln package --vulnerable --include-transitive` (`0` vulnerable NuGet packages across all 4 projects).
2. **`ffprobe.exe` & `ffmpeg.exe` argument probes** (using `AliHaFFMPEG\bin\Debug\net10.0-windows\ffprobe.exe` and `ffmpeg.exe`):
   - `ffprobe -v error -show_entries format=duration -of default=nw=1:nk=1 "-version"` printed the ffprobe version banner to stdout and exited `0`; positional `"-test.mp4"` in CWD failed with `Missing argument for option 'test.mp4'` (exit `1`), whereas `-i "-test.mp4"` succeeded (`0.120000`, exit `0`).
   - `ffmpeg ... "-\test.mkv"` failed with `Unrecognized option '\test.mkv'`.
   - `ffmpeg ... -n <main_out> -y` aborted with `Error, both -y and -n supplied. Exiting.` (breaking `-n` in `ExtraArgs`).
   - `ffmpeg ... -i <in> <victim_existing> <main_out> -y` silently overwrote `<victim_existing>` (file length changed from `13` to `1373` bytes) without error.
3. **`.NET 10` `Path.GetFullPath` probe:** Confirmed `Path.GetFullPath("-\out.mkv")` and `Path.GetFullPath("http://evil.com/x\a.mkv")` succeed without throwing by resolving relative to CWD.
4. **Win32 `CreateProcess` CWD hijacking probes:** Placed an invalid 4-byte `MZ` decoy file in an isolated temp CWD and invoked `ProcessStartInfo("cmd.exe")`, `ProcessStartInfo("explorer.exe")`, and `ProcessStartInfo("shutdown")` with `UseShellExecute = false`: all three hit the CWD decoy instead of `C:\Windows\System32` (`not a valid application for this OS platform`). Running `cmd.exe /c` on a batch file calling unanchored `powershell` with CWD set to the temp folder also hit the CWD `powershell.exe` decoy (`exit=1`).
5. **Batch UTF-8 codepage probe:** On system OEM code page `437`, executing a UTF-8 no-BOM `.bat` file containing non-ASCII characters (`tést_ü_پوشه`) failed with `The system cannot find the path specified.` (`exists=False`).
6. **`publish commands.txt` byte check:** Line 3 begins with hex `EF BB BF 64 6F 74` (inline UTF-8 BOM immediately before `dotnet publish`).

---

## 3. Findings

### Summary Table

| ID | Severity | Status | Component | Summary |
|---|---|---|---|---|
| `S2-001` | High | Confirmed defect | `.github/workflows/release.yml` | GitHub Actions PowerShell script injection via `${{ ... }}` interpolation |
| `S2-002` | High | Confirmed defect | `AliHaFFMPEG.Core/Downloader.cs` | `FfmpegManager` fails open on missing/failed SHA256 and copies any `*.dll` into app directory non-atomically |
| `S2-003` | High | Confirmed defect | `AppUpdater.cs`, `MainForm.cs` | Unanchored `cmd.exe`, `powershell`, `xcopy`, `explorer.exe`, and `shutdown` allow CWD/app-dir binary hijacking |
| `S2-004` | High | Confirmed defect | `MainForm.cs`, `FfmpegArgValidator.cs` | `ExtraArgs` + unconditional `-y` enables silent overwrite via untrusted presets / CWD `presets.settings` and breaks `-n` |
| `S2-005` | High | Confirmed defect | `AppUpdater.cs`, `AboutForm.cs` | Self-updater `.bat` uses unguarded `Expand-Archive`, breaks non-ASCII paths, restarts after errors, and races active conversions |
| `S2-006` | Medium | Confirmed defect | `UpdateChecker.cs`, `Downloader.cs`, `AppUpdater.cs` | Missing HTTPS redirect enforcement, unbounded `GetStringAsync` reads, missing read-idle timeout, and unverified download size |
| `S2-007` | Medium | Confirmed defect | `AliHaFFMPEG.Core/MediaInfoReader.cs` | Positional `inputFile` to `ffprobe` causes option confusion on dash-prefixed filenames |
| `S2-008` | Medium | Confirmed defect | `AliHaFFMPEG.Core/ProcessRunner.cs` | Unbounded stdout/stderr buffering, pipe-drain race on `Dispose()`, and raw `string arguments` overloads |
| `S2-009` | Medium | Confirmed defect | `AliHaFFMPEG.Core/FfmpegLocator.cs` | Unrooted/relative `PATH` entries resolve `ffmpeg.exe`/`ffprobe.exe` from CWD |
| `S2-010` | Medium | Confirmed defect | `MainForm.cs`, `CommandBuilder.cs` | `item.OutputPath` retains un-normalized `DestFolder` paths (breaks `-` prefixes, drive-relative `C:`, and exposes UNC SMB leaks) |
| `S2-011` | Medium | Confirmed defect | `AliHaFFMPEG/MainForm.cs` | Conversion loop `ffprobe` ignores Stop cancellation; `RunFfmpegAsync` and `FormClosing` have pipe-drain/disposal races |
| `S2-012` | Medium | Risk / Design tradeoff | `MainForm.cs`, `UpdateChecker.cs`, `AppUpdater.cs` | `UpdateRepository` override lacks prompt provenance and cryptographic signatures; `ParseLatestRelease` ignores `draft`/`prerelease` and prefers release notes over `SHA256SUMS.txt` |
| `S2-013` | Medium | Risk / Design tradeoff | `FfmpegArgValidator.cs`, `CommandBuilder.cs`, `MainForm.cs` | Unconstrained FFmpeg network/filter protocols (`http://`, `ffconcat`, `movie=`) and junction traversal in `Directory.EnumerateFiles` |
| `S2-014` | Low | Confirmed defect | `scripts/release.ps1` | `-Mode Local -SkipBuild` can ship a stale zip under a new tag; `-Mode Remote` publishes assetless non-draft releases |
| `S2-015` | Low | Confirmed defect | `AliHaFFMPEG/publish commands.txt` | Inline UTF-8 BOM on line 3 breaks `cmd.exe` execution and omits `/p:DebugType=none` |
| `S2-016` | Low | Improvement | `AboutForm.cs`, `MainForm.cs`, `README.md` | `OpenUrl` lacks HTTPS check; auto-running `ffmpeg.exe` from `AppContext.BaseDirectory` on launch risks `Downloads\` extraction |
| `S2-017` | Low | Improvement | `.github/workflows/*`, `scripts/*.ps1` | Unpinned Actions (`@v4`), missing `build-and-test.yml` least-privilege `permissions`, unescaped git subjects in release notes |

---

### Detailed Findings

#### `S2-001` [High] [Confirmed defect] GitHub Actions PowerShell script injection via `${{ ... }}` in `release.yml`
- **Location:** `.github/workflows/release.yml:25-26, 39-40, 70, 72, 119, 129`
- **Evidence:**
  Lines 25-26 interpolate untrusted expression values directly inside a `pwsh` double-quoted string:
  ```yaml
  $tag = "${{ github.event.inputs.tag }}"
  if ([string]::IsNullOrWhiteSpace($tag)) { $tag = "${{ github.ref_name }}" }
  ```
  Subsequent steps (`check_existing` lines 39-40, `Verify tag matches <Version>` line 72, `Create or update GitHub release` lines 119, 129) also directly interpolate `${{ steps.tag.outputs.tag }}`, `${{ github.event_name }}`, and `${{ steps.package.outputs.sha256 }}` into `pwsh` scripts. The workflow grants `permissions: contents: write` (`line 15`).
- **Exploit / Failure Scenario:** Any caller able to trigger `workflow_dispatch` with a crafted `tag` input (e.g., `v2.2.0"; $(Invoke-WebRequest ...); #`) or push a matching `v*` tag containing PowerShell subexpressions (`$()`), backticks, or quotes achieves arbitrary command execution on the GitHub Actions runner before the `<Version>` verification step, with access to `GITHUB_TOKEN` (`contents: write`) to tamper with releases or tags.
- **Proposed Fix:** Pass all GitHub context and step output expressions via `env:` mappings and read `$env:...` in PowerShell, plus enforce `if ($tag -notmatch '^v\d+\.\d+\.\d+$') { throw ... }` in the initial resolve step.
- **Regression Risk:** Low. Preserves identical `workflow_dispatch` and tag-push release semantics.

#### `S2-002` [High] [Confirmed defect] `FfmpegManager` fails open on missing/failed SHA256 checksums and copies arbitrary `*.dll` files non-atomically
- **Location:** `AliHaFFMPEG.Core/Downloader.cs:342-370, 421-469, 486-502`
- **Evidence:**
  1. In `DownloadAndInstallAsync` (`342-345`), if `ResolveWindowsBuildAsync` returns `null` (API outage, 403/429 rate limit, or timeout), it falls back to `FallbackWindowsBuildUrl` with `asset == null` and skips checksum verification altogether.
  2. Even when `asset` is resolved, lines `354-366` only compute/compare SHA256 `if (!string.IsNullOrEmpty(asset?.ChecksumsUrl))` AND `if (!string.IsNullOrEmpty(expectedHash))`. If `checksums.sha256` is absent, returns HTTP 5xx, is truncated, or lacks `fileName`, `ResolveSha256FromUrlAsync` returns `null` and `InstallFromArchive` executes without verification. (By contrast, `AppUpdater.VerifyDownloadedFile` fails closed.)
  3. `IsAllowedInstallFile` (`486-502`) permits *any* `*.dll` up to 128 characters from the extracted `bin` directory and copies it directly into `installDirectory` (`AppContext.BaseDirectory`, the host application directory).
  4. `InstallFromArchive` (`421-469`) copies files one-by-one directly into `installDirectory` and prunes stale FFmpeg DLLs only after the loop succeeds.
- **Exploit / Failure Scenario:**
  - Network/API unavailability or an attacker suppressing `api.github.com` / `checksums.sha256` forces an unverified download install.
  - A compromised upstream archive or mirror can include a DLL named `hostfxr.dll`, `coreclr.dll`, `version.dll`, `winmm.dll`, or `AliHaFFMPEG.Core.dll` inside `bin\`, hijacking `AliHaFFMPEG.exe` on next startup or API call.
  - An `IOException` mid-copy (e.g., locked `ffprobe.exe`) leaves mismatched `avcodec`/`avformat`/`avutil` DLLs in `installDirectory`, breaking installed FFmpeg binaries.
- **Proposed Fix:**
  - Fail closed in `DownloadAndInstallAsync` when `asset` or `expectedHash` cannot be obtained (or require explicit user confirmation on fallback when offline/unverified, never silent install).
  - Restrict `IsAllowedInstallFile` DLLs to known FFmpeg/MinGW shared library prefixes (or check exact names from BtbN shared builds: `avcodec-*`, `avdevice-*`, `avfilter-*`, `avformat-*`, `avutil-*`, `postproc-*`, `swresample-*`, `swscale-*`, plus any explicit compiler/codec runtime allowlist), rejecting `.NET` / Windows system DLL names.
  - Back up or stage existing files before replacing in `installDirectory` and roll back on mid-copy failure.
- **Regression Risk:** Medium. Restricting DLL names requires auditing current BtbN `win64-gpl-shared` DLL names (`av*`, `sw*`, `postproc*`, and check if BtbN bundles any other helper DLLs like `libwinpthread-1.dll`; BtbN builds statically link dependencies into `av*.dll` except `av*`/`sw*`/`postproc*`, which should be checked before locking down the allowlist).

#### `S2-003` [High] [Confirmed defect] Unanchored system executables (`cmd.exe`, `powershell`, `xcopy`, `explorer.exe`, `shutdown`) allow CWD / app-dir binary hijacking
- **Location:** `AliHaFFMPEG.Core/AppUpdater.cs:91, 95, 100, 104, 290, 311`; `AliHaFFMPEG/MainForm.cs:1502, 2022`
- **Evidence:**
  - `AppUpdater.TryStartApplier` (`290`): `new ProcessStartInfo("cmd.exe", ...) { UseShellExecute = false }`
  - `AppUpdater.OpenFolder` (`311`): `new ProcessStartInfo { FileName = "explorer.exe", UseShellExecute = false }`
  - `AppUpdater.CreateApplyScript` (`91, 95, 100, 104`): invokes `powershell ...` and `xcopy ...` without directory prefixes inside a `.bat` launched with inherited CWD.
  - `MainForm.btnConvert_Click` (`1502`): `new ProcessStartInfo("shutdown", "/s /t 60") { CreateNoWindow = true }` (`UseShellExecute` defaults to `false` in .NET 10).
  - `MainForm.btnOpenOutput_Click` (`2022`): `new ProcessStartInfo("explorer.exe", ...) { UseShellExecute = false }`.
  - **Probe result:** Placing a 4-byte `MZ` decoy in CWD caused `ProcessStartInfo("cmd.exe")`, `ProcessStartInfo("explorer.exe")`, `ProcessStartInfo("shutdown")`, and `powershell` inside a batch script to attempt executing the CWD decoy instead of `C:\Windows\System32`.
- **Exploit / Failure Scenario:** On Windows, `CreateProcessW` searches the application directory (`AppContext.BaseDirectory`) and Current Working Directory before `System32`. Because `AliHaFFMPEG.exe` is distributed as a portable single-file binary often launched from `Downloads\` or shared folders, a co-located malicious `cmd.exe`, `powershell.exe`, `xcopy.exe`, `explorer.exe`, or `shutdown.exe` executes arbitrary code when the user opens output folders, updates the app, or enables shutdown-on-complete.
- **Proposed Fix:** Resolve full system paths: `Path.Combine(Environment.SystemDirectory, "cmd.exe")` / `"shutdown.exe"`, `Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")`, and inside `.bat` scripts use `"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"` and `"%SystemRoot%\System32\xcopy.exe"`.
- **Regression Risk:** Low. Standard Windows system locations; optionally fall back to `FileName` only if anchored path does not exist (never needed on standard Windows).

#### `S2-004` [High] [Confirmed defect] `ExtraArgs` + unconditional `-y` allows silent file overwrites via untrusted presets / CWD `presets.settings` and breaks `-n`
- **Location:** `AliHaFFMPEG/MainForm.cs:391-398, 516, 1618-1630, 1671`; `AliHaFFMPEG.Core/FfmpegArgValidator.cs:64-169`; `AliHaFFMPEG.Core/CommandBuilder.cs:295-325, 493-501`
- **Evidence:**
  1. `MainForm.LoadPresets` (`391-398`) checks `File.Exists("presets.settings")` in CWD when `presets.json` is missing and silently imports and saves it.
  2. `MainForm.ApplyPreset` (`516`) assigns `preset.ExtraArgs` directly into `txtExtraArgs.Text`, which runs on Convert (and in Pass 1 + Pass 2 of `RunTwoPassAsync`).
  3. `MainForm.RunFfmpegAsync` (`1671`) unconditionally adds `startInfo.ArgumentList.Add("-y")` at the end of `ArgumentList`.
  4. **Probe results:** Passing `-n` in `ExtraArgs` (explicitly tested as valid in `SecurityValidatorTests.cs:14`) with trailing `-y` causes `ffmpeg` to fail (`Error, both -y and -n supplied. Exiting.`). Passing an extra positional output path in `ExtraArgs` alongside `-y` silently overwrote an existing victim file (`ORIGINAL_CONTENT` -> `1373` bytes) while bypassing `ConfirmOverwrites(items)` (`1618-1630`) and `outputEqualsInput` (`1278`).
- **Exploit / Failure Scenario:**
  - A malicious `presets.settings` planted in a media download directory (or an imported untrusted `presets.json`) injects `ExtraArgs` containing an arbitrary output path (overwritten silently by `-y`), network `-i https://...` / UNC `\\attacker\share\...` (SSRF / NTLMv2 leak), or `-filter_complex` file-read filters without user review when the user clicks Convert.
  - Power users typing `-n` in `ExtraArgs` to prevent overwrites experience guaranteed conversion failure instead.
- **Proposed Fix:**
  - Stop reading `presets.settings` from CWD (check only `AppContext.BaseDirectory`, or require user import); warn/require confirmation before applying presets with non-empty `ExtraArgs` loaded from external/migrated files.
  - In `RunFfmpegAsync`, do not append `"-y"` if `args` already contains `"-n"` or `"-y"` (or handle `-n` explicitly in `CommandBuilder`/`MainForm`).
  - Inspect tokenized `ExtraArgs` for unflagged positional output paths (warn or reject in preset/UI mode, or enforce `ConfirmOverwrites` over any output paths detected).
- **Regression Risk:** Low-Medium. Preserves `-y`/`-n` power-user behavior while fixing `-n` failure; migrating `presets.settings` only from `AppContext.BaseDirectory` preserves legitimate legacy upgrades.

#### `S2-005` [High] [Confirmed defect] `AppUpdater.CreateApplyScript` batch defects: unguarded `Expand-Archive`, broken non-ASCII paths, error-ignoring restart, and 30s PID race
- **Location:** `AliHaFFMPEG.Core/AppUpdater.cs:64-138, 280-303`; `AliHaFFMPEG/AboutForm.cs:311-313`
- **Evidence:**
  1. Line `100` extracts `.zip` updates via PowerShell `Expand-Archive` instead of `FfmpegManager.ExtractArchiveSafely`, omitting zip-slip, entry-count, and streamed decompressed-byte caps.
  2. Line `136` calls `File.WriteAllLines(script, lines)`, writing UTF-8 without BOM and without `chcp 65001`. **Probe result:** Under Windows OEM `chcp 437`, non-ASCII directory paths fail with `The system cannot find the path specified.`.
  3. Lines `103-119`: On `Expand-Archive` error (`if errorlevel 1 goto :cleanup`), `:cleanup` removes `extractDir` and falls directly into `start "" "<exeFullPath>"` with zero error message, silently relaunching the old version. If `xcopy` fails mid-copy, the app restarts in a broken partial state.
  4. Line `91`: `Wait-Process -Id {waitForPid.Value} -Timeout 30 -ErrorAction SilentlyContinue` continues after 30s even if the parent process has not exited. `AboutForm.btnInstallUpdate_Click` (`313`) invokes `Application.Exit()` without blocking updates while `MainForm` is converting; if a conversion is running, `MainForm_FormClosing` blocks exit with a modal `MessageBox`, causing `xcopy`/`copy` to collide with the locked running executable after 30s.
  5. `TryStartApplier` (`290`) builds `"/c \"" + scriptPath + "\""` without validating `scriptPath` via `ValidateBatchSafePath`, and `ValidateBatchSafePath` itself rejects common valid Windows path characters (`%`, `!`, `&`, `^`) in usernames/temp paths, breaking updates for affected users.
- **Exploit / Failure Scenario:** Non-ASCII Windows profiles fail self-update; users whose `%TEMP%` or install path contains `&` or `%` cannot update; a tampered/malicious update zip (e.g., via fork `UpdateRepository`) triggers zip-slip or zip-bomb via `Expand-Archive`; a failed/partial update silently relaunches broken binaries.
- **Proposed Fix:**
  - Extract and validate the `.zip` archive in C# using `ExtractArchiveSafely` (already hardened against zip-slip/zip-bomb/ADS) *before* launching the `.bat` swapper, so the `.bat` only swaps staged files.
  - Pass `src`, `dst`, `exe`, and `extractDir` via `ProcessStartInfo.Environment` (`%ALIHA_SRC%`, `%ALIHA_DST%`, etc.) and prepend `chcp 65001 > nul` (or use a small native/PowerShell `-EncodedCommand` script) to handle both non-ASCII paths and batch metacharacters safely; validate `scriptPath` in `TryStartApplier`.
  - On `copy`/`xcopy` failure, skip restarting (or restore `.bak` backup) and surface an error log/message; block `btnInstallUpdate_Click` if a conversion is active.
- **Regression Risk:** Medium. High-risk updater path (`AGENTS.md`); requires updating `AppUpdaterScriptTests.cs` expectations if `.bat` structure changes and careful testing with simulated locked/non-ASCII/special-char paths.

#### `S2-006` [Medium] [Confirmed defect] Missing HTTPS redirect validation, unbounded `GetStringAsync` reads, missing read-idle timeouts, and unverified download size
- **Location:** `AliHaFFMPEG.Core/UpdateChecker.cs:278-306`; `AliHaFFMPEG.Core/AppUpdater.cs:199-220`; `AliHaFFMPEG.Core/Downloader.cs:17-99, 309-330`
- **Evidence:**
  1. `UpdateChecker.CheckForUpdateAsync` (`287`), `FfmpegManager.ResolveWindowsBuildAsync` (`319`), and `AppUpdater.ResolveSha256FromUrlAsync` (`211`) instantiate default `HttpClient` (`AllowAutoRedirect = true`) and call `GetStringAsync(...)` with no check against `https -> http` redirects and no response size cap.
  2. `Downloader.DownloadFileAsync` (`48-51`) checks `finalUri.Scheme != Uri.UriSchemeHttps` only *after* `GetAsync` returns. An intermediate `https -> http -> https` redirect chain passes `finalUri` checks, and a final `https -> http` redirect already transmits an unencrypted HTTP request before failing.
  3. `Downloader.DownloadFileAsync` (`43`) sets `Timeout = TimeSpan.FromMinutes(60)` with no per-read idle timeout on `source.ReadAsync`, and ignores `expectedSize` mismatch on completion (`expectedSize` is used only for progress bar calculation).
- **Exploit / Failure Scenario:** An HTTP downgrade redirect or slow-loris / stalled response on update metadata, `SHA256SUMS.txt`, or binary download either leaks/downgrades requests or buffers/hangs indefinitely.
- **Proposed Fix:** Extract one shared `HttpClient` / redirect-safe fetch helper in `AliHaFFMPEG.Core` using `SocketsHttpHandler { AllowAutoRedirect = false }` with a manual redirect loop (max 5 hops) verifying `UriSchemeHttps` on every hop, enforcing strict byte caps (e.g., 2 MB for API JSON/checksums, 1 GB for asset downloads) and per-read idle timeouts (e.g., 60s), and verifying exact downloaded byte length when `expectedSize > 0`.
- **Regression Risk:** Low. Redirects on GitHub (`api.github.com` -> `github.com` -> `objects.githubusercontent.com` / Azure CDN) are all HTTPS and within 2-3 hops.

#### `S2-007` [Medium] [Confirmed defect] `MediaInfoReader` passes `inputFile` positionally to `ffprobe`, enabling option confusion on dash-prefixed filenames
- **Location:** `AliHaFFMPEG.Core/MediaInfoReader.cs:34, 49, 82`
- **Evidence:** `GetDurationSeconds`, `GetDurationSecondsAsync`, and `GetMediaInfoAsync` construct `ffprobe` arguments with `inputFile` as the trailing positional argument without `-i` or `Path.GetFullPath`.
  **Probe result:** In a directory containing `-test.mp4`, `ffprobe -v error -show_entries ... "-test.mp4"` failed with `Missing argument for option 'test.mp4'` (exit `1`), and `"-version"` printed version text and exited `0`; adding `"-i"` returned `0.120000` (exit `0`).
- **Exploit / Failure Scenario:** Relative filenames or paths starting with `-` (e.g., pasted into `txtFilePath` or passed via Core API) are interpreted as `ffprobe` options instead of input media files.
- **Proposed Fix:** Normalize with `Path.GetFullPath(inputFile)` and pass `"-i", Path.GetFullPath(inputFile)` to `ffprobe`.
- **Regression Risk:** Low. Verify with `MediaInfoReaderTests` against real `ffprobe.exe` and mock/stub paths.

#### `S2-008` [Medium] [Confirmed defect] Unbounded stdout/stderr buffering, pipe-drain race on `Process.Dispose()`, and raw `string arguments` overloads in `ProcessRunner`
- **Location:** `AliHaFFMPEG.Core/ProcessRunner.cs:25-32, 71-137, 151-162`
- **Evidence:**
  1. `OutputDataReceived` and `ErrorDataReceived` (`87-94`) append unconditionally to `stdout` and `stderr` `StringBuilder`s with no capacity cap.
  2. When `Task.WhenAny(Task.WhenAll(stdoutDone.Task, stderrDone.Task), Task.Delay(2000))` (`111`, `123`) exits after 2000ms (e.g., child or grandchild still holds pipe open), `stdout.ToString()`, `stderr.ToString()`, and `finally { process?.Dispose(); }` (`136`) execute while `OutputDataReceived`/`ErrorDataReceived` callbacks may still run concurrently against unsynchronized `StringBuilder` instances.
  3. `CaptureAsync(string, string, ...)` (`25-32`) and `CaptureStdout(string, string, ...)` (`151-162`) remain `public` using `startInfo.Arguments = arguments ?? string.Empty` (raw string command-line splitting), unused by any production caller.
- **Exploit / Failure Scenario:** Malformed media causing `ffprobe`/`ffmpeg` error floods can exhaust memory before timeout; hung stdout/stderr handles after 2s drain timeout can trigger `StringBuilder` corruption (`IndexOutOfRangeException`) or `ObjectDisposedException`; future callers using the `string arguments` overload risk argument injection.
- **Proposed Fix:** Lock access to bounded `StringBuilder` buffers (e.g., 1-2 MB cap), invoke `CancelOutputRead()`/`CancelErrorRead()` before `Dispose()` if drain times out, and remove or mark `[Obsolete]` the raw `string arguments` overloads.
- **Regression Risk:** Low. No production code calls the raw string overloads.

#### `S2-009` [Medium] [Confirmed defect] `FfmpegLocator.FindTool` probes unrooted/relative `PATH` entries (CWD binary hijacking)
- **Location:** `AliHaFFMPEG.Core/FfmpegLocator.cs:19-40`
- **Evidence:** `FindTool` splits `Environment.GetEnvironmentVariable("PATH")` on `;`, strips quotes/whitespace, and checks `File.Exists(Path.Combine(cleaned, fileName))` without verifying `Path.IsPathRooted(cleaned)` or normalizing via `Path.GetFullPath`.
- **Exploit / Failure Scenario:** When `PATH` contains `.` or a relative path (e.g., `tools`), `FindTool("ffmpeg.exe")` resolves `.\ffmpeg.exe` in Current Working Directory. Because `MainForm_Load` calls `RefreshEncodersAsync()` automatically on launch, starting the app with CWD in an untrusted directory containing `ffmpeg.exe` runs that binary immediately before user interaction.
- **Proposed Fix:** Skip any `PATH` segment where `!Path.IsPathRooted(cleaned)` and return `Path.GetFullPath(candidate)` (also apply `Path.GetFullPath` to `local`).
- **Regression Risk:** Low. Intentional portable `ffmpeg.exe` beside `AliHaFFMPEG.exe` (`AppContext.BaseDirectory`) is unaffected.

#### `S2-010` [Medium] [Confirmed defect] `MainForm` `DestFolder` / `ComputeOutputPath` leaves un-normalized relative/dash-prefixed/UNC paths in `item.OutputPath`
- **Location:** `AliHaFFMPEG/MainForm.cs:850-883, 1267-1292, 2064`; `AliHaFFMPEG.Core/CommandBuilder.cs:544-547`
- **Evidence:**
  1. `btnConvert_Click` (`1267-1292`) validates `plannedFull = Path.GetFullPath(planned)` against `inputFull` and `plannedOutputs`, then assigns un-normalized `planItem.OutputPath = planned`.
  2. `ComputeOutputPath` (`852-855`) computes `txtDestFolder.Text.Trim().TrimEnd('\\')`. If `txtDestFolder.Text` (user-entered or persisted in `settings.json`) is `-` or `-foo`, `Directory.CreateDirectory("-")` creates folder `-` in CWD, `Path.GetFullPath` succeeds, and `ffmpeg` aborts treating `-\file_conv.mkv` as an invalid flag (verified by probe).
  3. If `txtDestFolder.Text` is `C:` (without `\`), `TrimEnd('\\')` strips any slash and `$"{dir}\\{fileName}..."` targets `C:\file_conv.mkv` (drive root).
  4. If `txtDestFolder.Text` or `inputPath` is a UNC path (`\\attacker\share`), `Directory.CreateDirectory` / `ffmpeg` initiates SMB connections automatically.
- **Exploit / Failure Scenario:** Malformed or tampered `settings.json` `DestFolder` causes unexpected CWD writes, drive-root writes (`C:\`), CLI flag failures (`-foo`), or outbound SMB/NTLMv2 credential leaks.
- **Proposed Fix:** Store `plannedFull` on `planItem.OutputPath`, require `txtDestFolder.Text` (when non-empty) to be a rooted non-drive-relative path (`Path.IsPathFullyQualified`), confirm before writing to UNC shares, and validate/guard `outputPath` against leading `-` in `CommandBuilder.BuildArguments` (prefix with `.\` or normalize).
- **Regression Risk:** Low. Preserves all valid local directory and `FolderBrowserDialog` selections.

#### `S2-011` [Medium] [Confirmed defect] Conversion loop `ffprobe` ignores Stop cancellation; `RunFfmpegAsync` and `MainForm_FormClosing` have drain/disposal races
- **Location:** `AliHaFFMPEG/MainForm.cs:1346-1356, 1738-1743, 2106-2122`
- **Evidence:**
  1. In `btnConvert_Click` (`1348-1350`), `MediaInfoReader.GetMediaInfoAsync` receives `_formCts.Token`, not a per-conversion CTS canceled by `RequestStop()`.
  2. In `RunFfmpegAsync` (`1738-1743`), after `Task.WhenAny(Task.WhenAll(stdoutDone.Task, stderrDone.Task), Task.Delay(2000))`, `proc.Dispose()` runs unconditionally even if the 2s timeout fired while pipe callbacks are still active.
  3. In `MainForm_FormClosing` (`2109-2114`), `MessageBox.Show(...)` runs a nested message loop while `converting == true`, during which `RunFfmpegAsync` can finish and null/dispose `process`, and `RequestStop(waitForExitSync: true)` ignores failures if `Kill(true)` does not finish within 1500ms.
- **Exploit / Failure Scenario:** Clicking Stop during an uncached queue item's `ffprobe` step stalls UI cancellation for up to 8s per file; slow pipe teardown or exit confirmation during conversion can leak child `ffmpeg.exe` processes or race `Dispose()`.
- **Proposed Fix:** Create a per-conversion `CancellationTokenSource` linked to `_formCts.Token` and cancel it in `RequestStop()`; call `CancelOutputRead()`/`CancelErrorRead()` when pipe drain times out; track/synchronize active `Process` ownership cleanly across `RunFfmpegAsync` and `FormClosing`.
- **Regression Risk:** Medium. Concurrency/UI lifecycle code (`AGENTS.md` HIGH risk); validate with `UiTests` and cancellation stress tests.

#### `S2-012` [Medium] [Risk / Design tradeoff] `UpdateRepository` redirection lacks provenance/signing; `UpdateChecker` ignores `draft`/`prerelease` and prefers release notes over `SHA256SUMS.txt`
- **Location:** `AliHaFFMPEG/MainForm.cs:314-317, 348-352, 2065-2070`; `AliHaFFMPEG.Core/UpdateChecker.cs:34-42, 106-237`; `AliHaFFMPEG.Core/AppUpdater.cs:155-185`
- **Evidence:**
  1. `settings.json` `"UpdateRepository"` redirects all update queries and downloads (`MainForm.cs:2065-2070`) without displaying the active repository in `MainForm`'s update dialog (`348-352`).
  2. Neither release zip/exe binaries nor `SHA256SUMS.txt` carry Authenticode or cryptographic signatures; SHA256 verification relies solely on trusting the GitHub Release payload over TLS.
  3. `UpdateChecker.ParseLatestRelease` (`106-164`) does not reject `"draft": true` or `"prerelease": true` payloads, does not validate `AssetUrl` / `HtmlUrl` / `sumsUrl` schemes/hosts at parse time, and `FindSha256ForAsset` (`171-208`) checks markdown release `body` text (matching any 64-hex token on a line mentioning `assetName`) before `SHA256SUMS.txt`. `IsValidRepository` (`34-42`) also allows `"."` / `"./."`.
- **Exploit / Failure Scenario:** Tampering with `settings.json` redirects silent update prompts to an attacker-controlled GitHub repository without alerting the user in the confirmation popup; if release notes contain a commit SHA or unrelated 64-hex hash on a line mentioning the zip filename, update verification fails or trusts the wrong digest.
- **Proposed Fix:** Include `_repository` explicitly in `MainForm`'s update prompt (and warn if it differs from `UpdateChecker.DefaultRepository`); prefer `SHA256SUMS.txt` over release body parsing; reject `draft`/`prerelease` in `ParseLatestRelease`; validate `https://` URLs at parse time and tighten `IsValidRepository` against `.` segments. Long-term, consider Authenticode / GitHub artifact attestations.
- **Regression Risk:** Low.

#### `S2-013` [Medium] [Risk / Design tradeoff] Unconstrained FFmpeg network/filter protocols and NTFS junction traversal in queue folder drop
- **Location:** `AliHaFFMPEG.Core/FfmpegArgValidator.cs:64-169`; `AliHaFFMPEG.Core/CommandBuilder.cs:275-325`; `AliHaFFMPEG/MainForm.cs:995-1009`
- **Evidence:**
  - Power-user `ExtraArgs` intentionally allows `-i`, `-filter_complex`, `-vf movie=...` (`SecurityValidatorTests.cs`), and `txtFilePath.Text` allows arbitrary paths beyond `ContainerCatalog.InputExtensions`. Because `ffmpeg` defaults to allowing network/playlist/filter protocols (`http`, `https`, `tcp`, `concat`, `subfile`), an untrusted preset or playlist/`.ffconcat` input can trigger outbound HTTP requests (SSRF) or local file inclusion.
  - `MainForm.AddFilesToQueue` (`995`) enumerates dropped folders via `Directory.EnumerateFiles(entry, "*", SearchOption.AllDirectories)` without `AttributesToSkip = FileAttributes.ReparsePoint`.
- **Exploit / Failure Scenario:** Importing an untrusted preset or converting a maliciously crafted playlist/folder containing recursive junctions or `http://` references can cause SSRF or infinite/unintended directory traversal.
- **Proposed Fix:** Pass `new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = true }` in `AddFilesToQueue`; consider optional `-protocol_whitelist file,pipe` enforcement when `ExtraArgs` is empty or flag untrusted `ExtraArgs` network schemes (`http://`, `\\`) with a UI confirmation.
- **Regression Risk:** Low-Medium (must preserve valid power-user `ExtraArgs` tests in `SecurityValidatorTests.cs`).

#### `S2-014` [Low] [Confirmed defect] `scripts/release.ps1` stale zip risk with `-SkipBuild` and premature live release in `-Mode Remote`
- **Location:** `scripts/release.ps1:164-213, 248-262`
- **Evidence:**
  - In `-Mode Local -SkipBuild`, `release.ps1` skips publishing/zipping (`164`) and hashes/uploads whatever `release/AliHaFFMPEG-win-x64.zip` already exists on disk without checking that its `AliHaFFMPEG.exe` assembly/file version matches `$Version`.
  - In `-Mode Remote` (`256-260`), `release.ps1` calls `gh release create $Tag ...` immediately without `--draft` and without assets while CI is still building.
- **Exploit / Failure Scenario:** Releasing with `-SkipBuild` after forgetting a rebuild publishes an old `AliHaFFMPEG.exe` under the new tag `vX.Y.Z`, locking users into an endless self-update prompt loop (`installed < latest`). In `-Mode Remote`, users checking `releases/latest` while CI runs (or if CI fails) see an assetless release.
- **Proposed Fix:** In `-SkipBuild`, extract/inspect `AliHaFFMPEG.exe` `FileVersionInfo` (or check `publish\AliHaFFMPEG.exe` timestamp/version) against `$Version` and fail on mismatch. In `-Mode Remote`, let `release.yml` create the release atomically with its assets (or create as `--draft` and publish after `release.yml` uploads assets).
- **Regression Risk:** Low.

#### `S2-015` [Low] [Confirmed defect] Inline UTF-8 BOM in `AliHaFFMPEG/publish commands.txt` breaks line-3 command execution
- **Location:** `AliHaFFMPEG/publish commands.txt:3`
- **Evidence:** Byte inspection confirmed line 3 begins with `EF BB BF` (`\uFEFF`) immediately before `dotnet publish ...`, and omits `/p:DebugType=none` used by `release.yml` and `scripts/release.ps1`.
- **Exploit / Failure Scenario:** Copying line 3 or executing `publish commands.txt` in `cmd.exe` fails with `'∩╗┐dotnet' is not recognized as an internal or external command`.
- **Proposed Fix:** Remove the mid-file BOM and align `/p:DebugType=none` with `release.yml` and `scripts/release.ps1`.
- **Regression Risk:** None.

#### `S2-016` [Low] [Improvement] `AboutForm.OpenUrl` lacks HTTPS scheme check; portable `Downloads\` extraction triggers immediate `ffmpeg.exe` lookup on launch
- **Location:** `AliHaFFMPEG/AboutForm.cs:410-423`; `AliHaFFMPEG/MainForm.cs:88, 138, 147-197`; `AliHaFFMPEG.Core/FfmpegLocator.cs:10-16`
- **Evidence:** `AboutForm.OpenUrl` passes `url` directly to `ProcessStartInfo(url) { UseShellExecute = true }` without verifying `UriSchemeHttps` (safe today only because its two callers build `https://github.com/` URLs). Separately, if a user extracts `AliHaFFMPEG.exe` directly into `Downloads\` instead of a dedicated subfolder, `MainForm_Load` calls `FfmpegLocator.FindTool("ffmpeg.exe")` (`AppContext.BaseDirectory`) and runs `RefreshEncodersAsync()` automatically on launch.
- **Proposed Fix:** Enforce `Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps` inside `OpenUrl`; advise users in `README.md` to extract into a dedicated folder rather than shared `Downloads\`.
- **Regression Risk:** None.

#### `S2-017` [Low] [Improvement] CI/Release workflow supply-chain hardening (`build-and-test.yml`, `release.yml`, `Get-ReleaseNotes.ps1`, `release.ps1`)
- **Location:** `.github/workflows/build-and-test.yml:1-31`; `.github/workflows/release.yml:11-48, 87-105`; `scripts/Get-ReleaseNotes.ps1:39-55`; `scripts/release.ps1:229-234`
- **Evidence:**
  - `build-and-test.yml` lacks top-level `permissions: contents: read`; both workflows use mutable tags (`actions/checkout@v4`, `actions/setup-dotnet@v4`) rather than pinned commit SHAs.
  - `release.yml` skips CI build on tag push whenever `AliHaFFMPEG-win-x64.zip` already exists (`39-48`), and runs `dotnet publish` without `--no-restore` after `dotnet test`.
  - `Get-ReleaseNotes.ps1` emits raw `%s` commit subjects directly into GitHub release markdown without escaping HTML/links and passes `$range` to `git log` without a `--` separator.
  - `release.ps1:231` validates `$repoSlug` with loose `^[^/]+/[^/]+$` instead of `^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$`.
- **Proposed Fix:** Add `permissions: contents: read` to `build-and-test.yml`, pin action versions by commit SHA, add `--no-restore` on `dotnet publish` + `dotnet list package --vulnerable` check in CI, add `--` before `$range` in `Get-ReleaseNotes.ps1`, and tighten `$repoSlug` regex in `release.ps1`.
- **Regression Risk:** Low.

---

## 4. Missing Security Tests & Unverified Assumptions

### Missing Security Tests
1. **Updater / Downloader HTTP resilience & redirect tests:** No unit or local loopback integration tests exercise `https -> http` redirect downgrades in `UpdateChecker.CheckForUpdateAsync`, `AppUpdater.ResolveSha256FromUrlAsync`, `FfmpegManager.ResolveWindowsBuildAsync`, or multi-hop `https -> http -> https` chains in `Downloader.DownloadFileAsync`, nor read-idle timeouts / `Content-Length` mismatch checks.
2. **Fail-closed FFmpeg download checksum tests:** `FfmpegManagerTests.cs` tests `ParseWindowsBuildAsset` and `InstallFromArchive` zip-slip/bomb caps, but has zero tests for `DownloadAndInstallAsync` failing closed when `checksums.sha256` is missing, unreachable, or mismatched, nor for blocking non-FFmpeg DLL names (`hostfxr.dll`, `AliHaFFMPEG.Core.dll`).
3. **Updater `.bat` non-ASCII, special characters, and failure-path tests:** `AppUpdaterScriptTests.cs` tests happy-path script strings, not execution under OEM CP437 with non-ASCII paths, error exit handling when `Expand-Archive`/`xcopy` fails, or `TryStartApplier` rejection of unsafe `scriptPath` values.
4. **Anchored system executable & `PATH` relative-entry tests:** No tests verify `FfmpegLocator.FindTool` ignores relative `PATH` entries (`.` or `rel\dir`) or that `AppUpdater`/`MainForm` invoke anchored system paths.
5. **CLI option confusion & `-n`/overwrite tests:** No tests cover `MediaInfoReader` with dash-prefixed filenames (`-test.mp4`), `CommandBuilder`/`MainForm` `-n` preservation against `-y`, or untrusted `ExtraArgs` output/protocol rejection.
6. **Thread-safety & bounded buffering tests for `ProcessRunner`:** `ParserTests.cs` tests cancellation timing, not large stdout/stderr flooding or hung grandchild pipe drain before `Dispose()`.

### Unverified Assumptions
1. **BtbN companion DLL inventory:** When tightening `FfmpegManager.IsAllowedInstallFile`, verify whether any BtbN `win64-gpl-shared` build includes non-`av*`/`sw*`/`postproc*` helper DLLs in `bin\`.
2. **Live GitHub Actions & Windows multi-locale execution:** CI workflow (`release.yml`) and live self-update restart against locked binaries / non-US Windows locales were validated by static inspection and isolated `$env:TEMP` probes, not by running a live GitHub release workflow or mutating `%APPDATA%\AliHaFFMPEG`.
3. **Interactive UI & `AliHaFFMPEG.UiTests`:** `AliHaFFMPEG.UiTests` was not re-run in this S2 security audit (confirmed passing `4/4` in Phase A baseline at `15885b8`; `AliHaFFMPEG.Core.Tests` was directly re-run and passed `263/263`).
