# Specialist S5 Report: QA, Testing, Boundary/Fuzz & Failure Injection

**Specialist:** S5 (QA Architect, Unit/Integration/UI/Regression, Boundary/Fuzz & Failure-Injection)
**Repository:** `D:\projects\AliHaFFMPEG`
**Revision:** `15885b83bc28a8669df40d1ecb23b071a6c0c068`
**Codebase Graph Index:** `D-projects-AliHaFFMPEG` (indexed 2026-11-28T06:27:16Z, Tier 3 Auditor verification)

---

## 1. Files Examined & Verification Commands

All 13 assigned test files and all Core (`AliHaFFMPEG.Core/*`) and WinForms UI (`AliHaFFMPEG/*`) files were read in full directly from disk.

### 1.1 Assigned Test Files Examined in Full

| # | File | Lines | Scope |
|---:|---|---:|---|
| 1 | `AliHaFFMPEG.Core.Tests\AliHaFFMPEG.Core.Tests.csproj` | 20 | `net10.0`, xUnit 2.9.2, references `AliHaFFMPEG.Core` |
| 2 | `AliHaFFMPEG.Core.Tests\AppUpdaterScriptTests.cs` | 116 | `.bat` update script string generation, `ParseSha256Sums` |
| 3 | `AliHaFFMPEG.Core.Tests\AppVersionTests.cs` | 27 | `AppVersion.GetTitle()`, `GetDisplay()` vs `Get()` |
| 4 | `AliHaFFMPEG.Core.Tests\BuiltInPresetsTests.cs` | 127 | 18 built-in presets, `Describe()`, buildable command |
| 5 | `AliHaFFMPEG.Core.Tests\CatalogTests.cs` | 131 | `EncoderCatalog`, `ContainerCatalog` |
| 6 | `AliHaFFMPEG.Core.Tests\CommandBuilderTests.cs` | 314 | Codecs, containers, pixel formats, presets, tunes, `FormatCommandLine` |
| 7 | `AliHaFFMPEG.Core.Tests\CompatibilityAndUpdateTests.cs` | 248 | `CompatibilityChecker.Validate`, `UpdateChecker` static parsing |
| 8 | `AliHaFFMPEG.Core.Tests\FfmpegManagerTests.cs` | 201 | `FfmpegManager` asset selection, byte/entry caps, DLL pruning |
| 9 | `AliHaFFMPEG.Core.Tests\MoreCommandBuilderTests.cs` | 180 | Target size, two-pass argv, GIF, trims, AMF |
| 10 | `AliHaFFMPEG.Core.Tests\ParserTests.cs` | 206 | `ProgressParser`, `TimeParser`, `MediaInfoReader`, `ProcessRunner` cancel |
| 11 | `AliHaFFMPEG.Core.Tests\SecurityValidatorTests.cs` | 195 | `FfmpegArgValidator`, injection, trim rejection, time/version tags |
| 12 | `AliHaFFMPEG.UiTests\AliHaFFMPEG.UiTests.csproj` | 22 | `net10.0-windows`, `FlaUI.UIA3` 5.0.0, references `AliHaFFMPEG` |
| 13 | `AliHaFFMPEG.UiTests\WinFormsClickThroughTests.cs` | 796 | 4 FlaUI tests (`DisableTestParallelization = true`) |

Cross-checked in full against: `AliHaFFMPEG.Core/*.cs` (`AppUpdater.cs`, `BuiltInPresets.cs`, `CommandBuilder.cs`, `CompatibilityChecker.cs`, `ContainerCatalog.cs`, `ConversionSettings.cs`, `Downloader.cs`, `EncoderCatalog.cs`, `FfmpegArgValidator.cs`, `FfmpegLocator.cs`, `MediaInfoReader.cs`, `MyPreset.cs`, `ProcessRunner.cs`, `ProgressParser.cs`, `TimeParser.cs`, `UpdateChecker.cs`), `AliHaFFMPEG/*.cs` (`MainForm.cs`, `MainForm.Designer.cs`, `AboutForm.cs`, `AboutForm.Designer.cs`, `PresetBrowserForm.cs`, `PresetBrowserForm.Designer.cs`, `PresetNameForm.cs`, `PresetNameForm.Designer.cs`, `ConversionItem.cs`, `Program.cs`, `AppIcon.cs`), `.github/workflows/build-and-test.yml`, and `.github/workflows/release.yml`.

### 1.2 Test, Coverage, and Empirical Probes Executed

1. **Core Unit Tests:**
   - `dotnet test AliHaFFMPEG.Core.Tests -c Release` -> **263 passed, 0 failed, 0 skipped** (294 ms).
2. **UI Automation Tests (FlaUI.UIA3):**
   - `dotnet test AliHaFFMPEG.UiTests\AliHaFFMPEG.UiTests.csproj -c Release --no-build --logger "console;verbosity=detailed"` -> **4 passed, 0 failed, 0 skipped** (28.5 s) with repo-local `ffmpeg.exe` present.
   - Under `Microsoft.CodeCoverage.Console.exe` (`v18.10.0.0`) instrumentation overhead, `ClickThrough_EmptyStates_ValidationDialogs_AndAccessibilityTree` failed once on a 5 s UIA timeout / startup race, then passed when isolated/re-run.
3. **Cobertura Line Coverage Collection (temporary artifacts in `$env:TEMP`, deleted after analysis):**
   - Core: `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build --collect:"Code Coverage" --results-directory $env:TEMP\...` merged via `Microsoft.CodeCoverage.Console.exe`. Result: **77.58% line coverage** on `AliHaFFMPEG.Core.dll` (note: VS coverage Cobertura export emits line hit counts without condition-level branch-rate attributes).
   - UI Subprocess: `Microsoft.CodeCoverage.Console.exe collect -f cobertura -o ... -- dotnet test AliHaFFMPEG.UiTests ...`. Result: **76.6% line coverage** on `AliHaFFMPEG.dll` (including `Designer.cs`) and **53.78%** on `AliHaFFMPEG.Core.dll`.
4. **Live Boundary, Locale, and Injection Probes (`dotnet fsi` against `AliHaFFMPEG.Core.dll` Release):**
   - Verified `sv-SE` / `de-DE` formatting (`MediaInfoReader.ParseMediaInfoJson`, `CommandBuilder.Build`, `TimeParser.FormatSeconds`), `TryParseBitrateKbps` / `RequireSafeBitrate`, `RequireSafeOption`, `TokenizeExtraArgs` / `SanitizeExtraArgs`, `CommandBuilder.Build` (`-vf` trailing token, `-movflags=faststart`, leading-dash outputPath), `UpdateChecker.IsValidRepository("./.")`, `AppVersion.Get()`, `ProgressParser.Parse`, and `TimeParser.FormatDuration(1e20)`.
   - Verified `cmd.exe /c xcopy /E /Y /I "<src>\*" "<dst>\" > nul` behavior in `$env:TEMP` with spaces in paths.

---

## 2. Test Quality Evaluation

### 2.1 Overall Assessment

`AliHaFFMPEG.Core.Tests` is fast (294 ms), parallel-safe, and genuinely exercises pure command-building, parser, and validator behavior rather than mocking trivial accessors. `SecurityValidatorTests`, `FfmpegManagerTests`, `CommandBuilderTests`, and `MoreCommandBuilderTests` include real adversarial inputs (backslash-escaped quotes, byte-cap exhaustion, DLL ABI pruning, hardware quality flags).

However, the suite suffers from a stark **pure-vs-side-effect boundary split** and several **false-confidence test patterns**:

1. **Zero I/O, network, process-failure, and tool-discovery coverage:** Every method that performs HTTP calls (`Downloader.DownloadFileAsync`, `UpdateChecker.CheckForUpdateAsync`, `AppUpdater.ResolveSha256Async`), file-hash verification (`AppUpdater.VerifyDownloadedFile`, `ComputeSha256`), installer launch (`AppUpdater.CanWriteToInstallDirectory`, `TryStartApplier`), tool lookup (`FfmpegLocator.FindTool`), `ffprobe`/`ffmpeg` invocation (`MediaInfoReader.GetMediaInfoAsync`, `EncoderCatalog.ProbeWorkingHardwareEncodersAsync`), and non-cancel `ProcessRunner` paths has **0% unit test coverage** because static methods instantiate `new HttpClient()` or `new Process()` directly without injection seams.
2. **Tests that silently pass without exercising target behavior:**
   - `WinFormsClickThroughTests.ClickThrough_LiveConversion_QueueLifecycle_AndClear` (`WinFormsClickThroughTests.cs:229-234`) returns cleanly (`Passed`, `Skipped: 0`) if `ffmpeg.exe` is absent.
   - `WinFormsClickThroughTests.ClickThrough_SettingsPresets` wraps `ffv1` quality-disable assertions and `webm` warning assertions in `if (TrySelectComboItemExact(...))` (`WinFormsClickThroughTests.cs:156, 168`). When `ffmpeg.exe` is missing, `EncoderCatalog.FallbackEncoders` lacks `ffv1`, so the `ffv1` assertion block is silently bypassed while reporting pass.
   - `AppVersionTests` (`AppVersionTests.cs:7-25`) asserts `AppVersion.GetDisplay()` matches `AppVersion.Get()`, which resolves to `testhost` (`15.2.402.0` under `dotnet fsi`) rather than `AliHaFFMPEG.exe` (`2.2.0`).
   - `BuiltInPresetsTests.EveryPreset_AudioCodecMatchesEncoderCatalogName` (`BuiltInPresetsTests.cs:105-118`) claims to guard UI combo-box matching against `EncoderCatalog`, yet never checks `EncoderCatalog.PreferredAudio` or `FallbackEncoders`.
3. **Win32 message bypasses & graceful-shutdown blind spot in UI tests:**
   - `WinFormsClickThroughTests` invokes buttons with `PostMessage(WmBmClick)` and switches combo boxes with `SendMessage(CbSetCurSel)` + `WmCommand(CbnSelChange)` (`WinFormsClickThroughTests.cs:493-526`), bypassing pointer hit-testing, Z-order/occlusion checks, and keyboard focus navigation (`Tab`/`Shift+Tab`).
   - `AppSession.Dispose` (`WinFormsClickThroughTests.cs:765-792`) forces `App.Kill()` when closing does not complete cleanly or never relaunches the app, leaving `MainForm.SaveUiSettings` at **0% (0/12 lines)** across all UI runs.
4. **No UI regression gate in CI:** `.github/workflows/build-and-test.yml:28` and `.github/workflows/release.yml:62` only execute `AliHaFFMPEG.Core.Tests`. `AliHaFFMPEG.UiTests` is excluded from automated CI.

---

## 3. Module-by-Module Coverage Assessment

### 3.1 `AliHaFFMPEG.Core` (77.58% Total Line Coverage under Core Tests)

| Module | Covered / Total Lines | Line % | Key Uncovered Methods / Gaps |
|---|---:|---:|---|
| `ProgressParser.cs` | 22 / 22 | 100.0% | Behavior gaps: `out_time_us=0` ignore rule, uppercase `speed=2.5X` |
| `TimeParser.cs` | 36 / 36 | 100.0% | Behavior gaps: huge float saturation (`1e20`), locale invariance explicit tests |
| `ConversionSettings.cs` | 19 / 19 | 100.0% | Complete |
| `BuiltInPresets.cs` | 206 / 209 | 98.6% | `Describe` edge formatting for presets lacking scale/subs |
| `ContainerCatalog.cs` | 37 / 39 | 94.9% | Null/empty extension lookups |
| `FfmpegArgValidator.cs` | 127 / 138 | 92.0% | Lines `33, 43, 179, 195, 208, 252, 270, 280, 306, 307, 312`: >64 char caps, invalid bitrate/fps branches, `TryParseBitrateKbps` threshold edges |
| `CommandBuilder.cs` | 354 / 395 | 89.6% | **`SupportsTwoPass` (0/4, 0%)**; NVENC/QSV/SVT-AV1 preset tables; trailing `-vf`; `-movflags=`; `ComputeTargetBitrate` `sourceAudioKbps==0` and `128.0` fallback |
| `CompatibilityChecker.cs` | 62 / 71 | 87.3% | Lines `23, 43, 96, 109, 115, 125, 135, 140, 145`: `settings==null`, GIF+audio, `mov`, `avi`, `mpg`, `m4a`, `flac`, `ogg`, `opus` branches |
| `MyPreset.cs` | 16 / 19 | 84.2% | Unused/optional properties |
| `UpdateChecker.cs` | 109 / 131 | 83.2% | **`CheckForUpdateAsync` (0/9, 0%)**, **`CreateClient` (0/4, 0%)**, **`BuildReleasesPageUrl` (0/3, 0%)**, `draft`/`prerelease` filtering |
| `ProcessRunner.cs` | 62 / 92 | 67.4% | **`CaptureAsync(string)` (0%)**, **`CaptureStdout` / `CaptureStdoutAsync` (0%)**, timeout (`TimedOut=true`), non-zero exit code, missing binary |
| `MediaInfoReader.cs` | 86 / 128 | 67.2% | **`GetDurationSeconds` (0/7, 0%)**, **`GetDurationSecondsAsync` (0/9, 0%)**, **`GetMediaInfoAsync` (0/14, 0%)**, `GetPositiveInt` string fallback |
| `EncoderCatalog.cs` | 74 / 121 | 61.2% | **`DetectAvailable` (0/6, 0%)**, **`DetectAvailableAsync` (0/8, 0%)**, **`ProbeWorkingHardwareEncodersAsync` (0/28, 0%)** |
| `Downloader.cs` (`Downloader` + `FfmpegManager`) | 153 / 258 | 59.3% | **`DownloadFileAsync` (0/41, 0%)**, **`GetVersion` (0/4, 0%)**, **`GetVersionAsync` (0/6, 0%)**, **`ResolveWindowsBuildAsync` (0/10, 0%)**, **`DownloadAndInstallAsync` (0/21, 0%)**; `ExtractArchiveSafely` zip-slip lines (`538, 543, 547, 548`) & corrupt-zip catch (`573, 575, 577, 579`) |
| `AppUpdater.cs` (`AppVersion` + `AppUpdater`) | 66 / 146 | 45.2% | `AppVersion` 100%; **0% on `CanWriteToInstallDirectory` (0/7), `VerifyDownloadedFile` (0/17), `ComputeSha256` (0/5), `SanitizeAssetName` (0/8), `TryStartApplier` (0/15), `OpenFolder` (0/8), `ResolveSha256Async` (0/6), `ResolveSha256FromUrlAsync` (0/10)** |
| `FfmpegLocator.cs` | 0 / 18 | 0.0% | **`FindTool` (0/18, 0%)** completely untested in Core suite |

### 3.2 `AliHaFFMPEG` WinForms UI (76.6% Total Line Coverage under UI Tests)

| Form / Workflow Area | Covered / Total | Coverage & Gaps |
|---|---:|---|
| `MainForm` (non-Designer logic) | ~563 / 788 (~71.4%) | **0% covered:** `RunTwoPassAsync` (0/28), `RequestStop` (0/21), `AddFilesToQueue` (0/26), `MainForm_DragEnter`/`DragDrop` (0/8), `lstQueue_KeyDown` (0/4), `SaveUiSettings` (0/12), `btnOpenLastLog_Click` (0/8), `ReloadTools` (0/5), `BuildSettingsLenient` (0/2), `btnSelectFile_Click`/`btnAddFiles_Click`/`btnSelectDestFolder_Click`. **Partial:** `LoadUiSettings` (4/18, 22.2%), `ConfirmOverwrites` (3/8, 37.5%), `btnRetryFailed_Click` (6/12, 50.0%), `btnConvert_Click` (98/181, 54.1%), `MainForm_FormClosing` (0/11 in full run, 1/11 in isolated run). |
| `AboutForm` (non-Designer logic) | 59 / ~241 (~24.5%) | `AboutForm` constructor/layout/tools info covered; **0% covered:** `CheckForUpdatesAsync` (0/41), `btnCheckUpdate_Click` (0/4), `btnDownloadFfmpeg_Click` (0/38), `btnInstallUpdate_Click` (0/52), `OpenUrl` (0/8), `btnOpenDataFolder_Click` (0/4), `lnkGithub_LinkClicked` (0/2), `lnkReleases_LinkClicked` (0/2). |
| `PresetBrowserForm` & `PresetNameForm` | Covered for basic open/Apply/Save | Interactive controls inside child modals excluded from `AssertInteractiveControlsNamed` audit (`WinFormsClickThroughTests.cs:92, 118, 130`). |

---

## 4. Confirmed Findings & Missing Regression Tests

---

### S5-001 | High | `Downloader.DownloadFileAsync` has 0% coverage across all test suites

- **Location:** `AliHaFFMPEG.Core\Downloader.cs:15-98` (`Downloader.DownloadFileAsync`)
- **Gap:** `DownloadFileAsync` accounts for 0/41 lines covered in both `AliHaFFMPEG.Core.Tests` and `AliHaFFMPEG.UiTests`. No test exercises HTTP non-2xx failure handling (`EnsureSuccessStatusCode`), HTTPS-to-HTTP redirect rejection (`finalUri.Scheme != Uri.UriSchemeHttps` at line 45), `ContentLength > MaxDownloadBytes` (1 GB) header guard (line 50), mid-stream byte-counter abort (`read + count > MaxDownloadBytes` at line 64), `expectedSize` spoofing when `ContentLength` is null, mid-transfer `CancellationToken` cancellation, or cleanup of the `.part-{guid}` temporary file in `finally` (lines 90-96). Because line 39 hardcodes `new HttpClient()`, in-memory `HttpMessageHandler` fault injection cannot run without refactoring or an internal handler seam/loopback server.
- **Concrete Test Scenarios to Add:**
  1. Reject non-HTTPS URI (`http://...`, `file://...`) with `ArgumentException` before opening network or creating `.part-*`.
  2. Redirect from `https://` to `http://` -> assert `IOException` ("redirected to a non-https") and assert no destination or `.part-*` file remains.
  3. Non-2xx response (404, 500, 429) -> assert `HttpRequestException` and `.part-*` cleanup.
  4. Header `Content-Length > MaxDownloadBytes` -> assert `IOException` before reading body.
  5. Missing `Content-Length` (`null`) with `expectedSize: 100`, streaming > `MaxDownloadBytes` (or parameterized test limit) -> assert streaming cap aborts and deletes `.part-*`.
  6. Trigger `CancellationToken` mid-body stream -> assert `OperationCanceledException` and `.part-*` deletion.

---

### S5-002 | High | `FfmpegManagerTests.cs` omits zip-slip traversal tests and ignores fail-open SHA256 verification

- **Location:** `AliHaFFMPEG.Core\Downloader.cs:310-383, 520-581`; `AliHaFFMPEG.Core.Tests\FfmpegManagerTests.cs:1-201`
- **Gap:**
  1. `ExtractArchiveSafely` implements explicit zip-slip traversal checks (`segments.Any(s => s == "..")`, `Path.IsPathRooted`, `:`, `dest.StartsWith(fullRoot)` at lines 536-548), yet lines `538, 543, 547, 548` have **0% coverage**: `FfmpegManagerTests.cs` tests byte caps and entry count caps, but contains **zero zip-slip path traversal tests**. Corrupt-zip / `InvalidDataException` handling (lines 573-579) is likewise uncovered.
  2. `FfmpegManager.DownloadAndInstallAsync` (lines 335-383, 0% covered) silently skips SHA256 verification when `ResolveWindowsBuildAsync` returns `null` (falling back to `FallbackWindowsBuildUrl` with `asset == null`) or when `ResolveSha256FromUrlAsync` fails and returns `null` (lines 354-366). Neither `ResolveWindowsBuildAsync` (0/10 lines), `DownloadAndInstallAsync` (0/21 lines), nor `GetVersion` / `GetVersionAsync` / `ParseFirstLine` (0/14 lines) has any test coverage.
- **Concrete Test Scenarios to Add:**
  1. `InstallFromArchive` with crafted ZIP entries `../evil.exe`, `foo/../../evil.exe`, `C:\evil.exe`, and `\Windows\System32\evil.dll` -> assert "unsafe entry" rejection and verify zero files written outside extract root.
  2. `InstallFromArchive` with truncated/corrupt zip bytes -> assert graceful "not a valid zip archive" message.
  3. `DownloadAndInstallAsync` with mocked HTTP handler: (a) API returns valid release + valid `checksums.sha256` mismatch -> assert `IOException` checksum failure; (b) `checksums.sha256` fails HTTP 500 or API fails -> assert explicit behavior (currently fail-open or fail-closed depending on policy fix).
  4. `FfmpegManager.GetVersionAsync` against missing path, empty stdout, and multi-line `-version` output -> returns first line or `null`.

---

### S5-003 | High | `AppUpdater` security, hash-verification, permissions, and applier execution have 0% coverage; script tests omit execution and 9 of 12 metacharacters

- **Location:** `AliHaFFMPEG.Core\AppUpdater.cs:48-61, 155-321`; `AliHaFFMPEG.Core.Tests\AppUpdaterScriptTests.cs:1-116`
- **Gap:**
  1. **0% line coverage** across 8 critical `AppUpdater` methods: `CanWriteToInstallDirectory` (0/7), `VerifyDownloadedFile` (0/17), `ComputeSha256` (0/5), `ResolveSha256Async` (0/6), `ResolveSha256FromUrlAsync` (0/10), `SanitizeAssetName` (0/8), `TryStartApplier` (0/15), and `OpenFolder` (0/8).
  2. `AppUpdaterScriptTests` checks generated `.bat` text only via substring indices (`IndexOf`/`Contains`), never actually executing the generated `.bat` via `cmd.exe /c` against a temporary install directory and test `.zip` to verify `Expand-Archive`, `xcopy`, cleanup, and `start` behavior end to end.
  3. `AppUpdaterScriptTests.ApplyScript_RejectsBatchUnsafePaths` (`AppUpdaterScriptTests.cs:77-83`) tests only 3 (`%`, `&`, `!`) of the 12 characters in `UnsafeBatchChars` (`AppUpdater.cs:45-46`), leaving `^`, `|`, `<`, `>`, `"`, `` ` ``, `\r`, `\n`, and `\0` untested, and never tests `exeName` traversal validation (`/` or `\`) or `EscapePowerShellSingleQuote` with single quotes in paths.
- **Concrete Test Scenarios to Add:**
  1. `VerifyDownloadedFile`: test null `info`, missing file (`FileNotFoundException`), size mismatch (`IOException`), missing/`url:` SHA256 (`InvalidOperationException`), wrong SHA256 (`IOException`), and valid case-insensitive SHA256 (passes).
  2. `ResolveSha256FromUrlAsync`: test `http://` rejection (returns `null`), unreachable URL (returns `null`), and valid sums response via mocked handler.
  3. `SanitizeAssetName`: test `""`, `"."`, `".."`, `"a/b.zip"`, `"a\\b.zip"`, `"C:x.zip"`, invalid filename chars -> all throw `ArgumentException`.
  4. `TryStartApplier`: test null/empty/nonexistent script returns `false` with non-null error; test executing a real `CreateApplyScript` `.bat` (minus relaunching GUI or launching a benign sentinel marker) against temp folders with spaces, single quotes `'`, and parentheses `()` via `cmd.exe /c` to prove actual file extraction and copy succeed.
  5. `ApplyScript_RejectsBatchUnsafePaths`: expand `[InlineData]` across all 12 `UnsafeBatchChars`, plus `exeName` containing `\` or `/` or `..`.

---

### S5-004 | High | `UpdateChecker` network paths have 0% coverage; `IsValidRepository("./.")` passes; draft/prerelease JSON not filtered

- **Location:** `AliHaFFMPEG.Core\UpdateChecker.cs:34-42, 53-60, 81-162, 278-305`; `AliHaFFMPEG.Core.Tests\CompatibilityAndUpdateTests.cs:148-247`
- **Gap:**
  1. `UpdateChecker.CheckForUpdateAsync` (0/9), `CreateClient` (0/4), and `BuildReleasesPageUrl` (0/3) have **0% coverage**. There are zero tests for HTTP network errors, non-2xx responses, invalid JSON payloads over HTTP, fork repository selection, or `NormalizeVersion(info.Version) <= NormalizeVersion(currentVersion)` returning `null`.
  2. Verified live via `dotnet fsi`: `UpdateChecker.IsValidRepository("./.")` returns **`true`** (`UpdateChecker.cs:34-42` checks `SafeRepository` + `!trimmed.Contains("..")`, omitting single-dot traversal `"."`). Also `IsValidRepository` rejects nothing for trailing dots like `"owner./repo."`.
  3. `ParseLatestRelease` (`UpdateChecker.cs:111-162`) never checks `"draft": true` or `"prerelease": true` in release JSON, while `ParseVersionFromTag("v2.1.0-beta.1")` (`UpdateChecker.cs:81-108`) strips `-beta.1` and treats a prerelease tag as equal to stable `2.1.0` (`CompatibilityAndUpdateTests.cs:175`).
- **Concrete Test Scenarios to Add:**
  1. `IsValidRepository`: add negative cases `"./."`, `"./repo"`, `"owner/."`, `".owner/repo"`, `"owner/.git"`.
  2. `ParseLatestRelease`: add tests for JSON containing `"draft": true` and `"prerelease": true` (and verify tag suffix `v2.2.0-rc1` does not silently pose as stable `2.2.0`).
  3. `CheckForUpdateAsync` (via injectable handler or internal overload): test invalid repo returns `null` without HTTP call; up-to-date version returns `null`; newer version returns `UpdateInfo`; 403 rate limit / 500 / malformed JSON / timeout propagates or handles cleanly as expected by `AboutForm`.
  4. `BuildReleasesPageUrl`: verify valid repo URL construction and invalid repo `ArgumentException`.

---

### S5-005 | High | `MediaInfoReader.FormatBitrate` is locale-dependent (breaks on `de-DE`/`sv-SE`), and all `ffprobe` invocation paths have 0% coverage

- **Location:** `AliHaFFMPEG.Core\MediaInfoReader.cs:25-89, 259-263`; `AliHaFFMPEG.Core.Tests\ParserTests.cs:126-205`
- **Confirmed Defect & Gap:**
  1. `MediaInfoReader.FormatBitrate` (`MediaInfoReader.cs:259-263`) interpolates `$"{bitsPerSecond / 1000000.0:0.#} Mb/s"` using `CurrentCulture` instead of `CultureInfo.InvariantCulture`. Verified live via `dotnet fsi` under both `de-DE` and `sv-SE`: `MediaInfoReader.ParseMediaInfoJson` returns **`"4,2 Mb/s"`** instead of `"4.2 Mb/s"`. Consequently, existing test `MediaInfoReaderTests.Json_IsParsedIntoMediaInfo` (`ParserTests.cs:126-140`) is **environment/locale-dependent** and fails on machines running German, Swedish, French, etc.
  2. `GetDurationSeconds` (0/7), `GetDurationSecondsAsync` (0/9), and `GetMediaInfoAsync` (0/14) are **0% covered**. Timeout/canceled `ffprobe` returns, non-existent file fast-exit, and corrupt `ffprobe` output in the async wrapper are untested.
  3. `ParseMediaInfoJson` lacks explicit tests for: multiple audio streams (first wins), image-only stream (`png` without `attached_pic` and missing `duration`), empty `{}` JSON object (returns non-null all-null `MediaInfo`), string-encoded `"attached_pic": "1"`, and integer JSON values (`width`, `height`, `bit_rate` as numbers vs strings).
- **Concrete Test Scenarios to Add:**
  1. Run `ParseMediaInfoJson` under `CultureInfo("de-DE")` and `CultureInfo("sv-SE")` (restored in `finally`) -> assert `"4.2 Mb/s"` (fails without `InvariantCulture` fix in `FormatBitrate`).
  2. Multi-audio JSON (`ac3` + `aac`) -> assert first audio stream (`ac3`) wins; image-only `png` JSON -> assert `AudioBitrateKbps == 0` and `DurationSeconds == null`; `attached_pic: "1"` string -> skipped.
  3. `GetMediaInfoAsync` / `GetDurationSecondsAsync`: missing file returns `null`; already-canceled `CancellationToken` throws `OperationCanceledException`; mock/dummy probe script writing garbage returns `null`.

---

### S5-006 | High | `CommandBuilder` numeric formatting under `sv-SE` emits Unicode minus `U+2212` for negative `Crf`; `BuiltInPresetsTests` uses locale-dependent `double.Parse`

- **Location:** `AliHaFFMPEG.Core\CommandBuilder.cs:546, 557, 560, 570, 577, 588, 594, 740-791`; `AliHaFFMPEG.Core.Tests\BuiltInPresetsTests.cs:55`
- **Confirmed Defect & Gap:**
  1. `CommandBuilder.Validate` checks `TrimStartSeconds`, `TrimEndSeconds`, `ScaleHeight`, `Fps`, and bitrates, yet never validates `Crf` bounds (e.g., negative values). When `Crf = -5` is formatted via `.ToString()` without `CultureInfo.InvariantCulture` (in `AppendConstantQuality` and `AppendHardwareQuality`), verified live via `dotnet fsi` under **`sv-SE`**: `CommandBuilder.Build` emits **`-crf −5`** (`U+2212,U+0035`) with a mathematical minus sign instead of ASCII `-`. The same `int.ToString()` pattern appears on `-q:v`, `-cq`, `-global_quality`, `-qp_i`, `-qp_p`, and `-pass`.
  2. `BuiltInPresetsTests.EveryPreset_ProducesBuildableCommand` (`BuiltInPresetsTests.cs:55`) parses `TargetSizeMb` via `double.Parse(preset.TargetSizeMb)` without `CultureInfo.InvariantCulture`, making the test fragile under comma-decimal cultures if any preset uses a fractional MB size.
- **Concrete Test Scenarios to Add:**
  1. Under `CultureInfo("sv-SE")` and `CultureInfo("de-DE")`, run `CommandBuilder.Build` with trim (`1.5`..`10.25`), `TargetSizeMb = 25.5`, `Crf`, QSV/NVENC/AMF, and two-pass -> assert ASCII-only numeric tokens (`U+002D`, `.` decimals, zero non-ASCII signs) and reject or bound-check negative `Crf`.
  2. Fix `BuiltInPresetsTests.cs:55` to test under `CultureInfo.InvariantCulture` (and verify preset invariance across `de-DE`).

---

### S5-007 | High | `ProcessRunner` omits tests for timeout, non-zero exit, missing executable, interleaved stdout/stderr, and sync overloads

- **Location:** `AliHaFFMPEG.Core\ProcessRunner.cs:25-175`; `AliHaFFMPEG.Core.Tests\ParserTests.cs:171-183`
- **Gap:** `ProcessRunner` has 67.4% line coverage from a single test (`ProcessRunner_HonorsCancellationTokenPromptly`). **0% covered methods:** `CaptureAsync(string, string, ...)` (0/4), `CaptureStdoutAsync` (0/4), and both `CaptureStdout` sync overloads (0/12). Uncovered behaviors and defects:
  1. **`TimedOut` path (`ProcessRunner.cs:109-121`):** Never exercised; `CaptureResult.TimedOut = true` and process tree kill on timeout are unverified.
  2. **Non-zero exit code & missing executable (`ProcessRunner.cs:126-132`):** Never verified that exit codes > 0 preserve full stdout/stderr, or that a non-existent binary returns `null` cleanly.
  3. **Already-canceled `CancellationToken` fast-path (`ProcessRunner.cs:64-67`):** Uncovered.
  4. **Negative `timeoutMs` (e.g., `-5`):** `Task.Delay(timeoutMs, linked.Token)` throws `ArgumentOutOfRangeException`, caught silently by outer `catch` returning `null` (indistinguishable from missing binary).
  5. **Interleaved stdout/stderr concurrency hazard (`ProcessRunner.cs:80-89, 114, 125`):** `stdout` and `stderr` `StringBuilder` instances are mutated in async `DataReceived` callbacks without locking. If a slow/hanging child outlives the 2 s drain timeout (`Task.Delay(2000)`), `stdout.ToString()` / `stderr.ToString()` can race with concurrent `AppendLine` calls.
- **Concrete Test Scenarios to Add:**
  1. Missing executable path -> returns `null` promptly.
  2. Already-canceled `CancellationToken` -> returns `Canceled = true, ExitCode = -1` without spawning process.
  3. Short timeout (e.g., 250 ms on a 5 s sleep command) -> returns `TimedOut = true, Canceled = false, ExitCode = -1` and cleans up process tree.
  4. Non-zero exit (e.g., `cmd /c echo out & echo err 1>&2 & exit /b 42`) -> `ExitCode == 42`, `Stdout` contains `out`, `Stderr` contains `err`.
  5. High-volume (> 64 KB) interleaved stdout + stderr child -> completes without pipe deadlock and captures complete streams.

---

### S5-008 | High | `FfmpegLocator.FindTool` has 0% unit test coverage

- **Location:** `AliHaFFMPEG.Core\FfmpegLocator.cs:9-46`
- **Gap:** `0/18` lines covered in `AliHaFFMPEG.Core.Tests` (zero direct test callers). Tool discovery priority (app base directory vs `PATH`), quoted `PATH` segments (`"C:\dir"`), malformed `PATH` segments triggering `ArgumentException`/`NotSupportedException`, and missing-tool `null` return are completely unverified at unit level. (Note: `PATH` mutation tests require non-parallel test collection or process-level isolation, or an internal `FindTool(fileName, baseDirectory, pathEnv)` overload.)
- **Concrete Test Scenarios to Add:**
  1. App-adjacent binary takes precedence over `PATH` binary of the same name.
  2. Quoted directory in `PATH` (`"C:\...\bin";;bad<path>|dir`) resolves without throwing on malformed segments.
  3. Absent binary returns `null`.

---

### S5-009 | High | `AliHaFFMPEG.UiTests` silently bypasses missing-tool assertions, relies on Win32 shortcuts, skips critical workflows, and is excluded from CI

- **Location:** `AliHaFFMPEG.UiTests\WinFormsClickThroughTests.cs:1-796`; `.github\workflows\build-and-test.yml:28`; `.github\workflows\release.yml:62`
- **Gap & Defects:**
  1. **Silent pass blind spots:** `ClickThrough_LiveConversion_QueueLifecycle_AndClear` (`WinFormsClickThroughTests.cs:229-234`) returns early with `Passed` if `LocateFfmpeg()` returns `null`. `ClickThrough_SettingsPresets` (`WinFormsClickThroughTests.cs:156, 168`) skips `ffv1` quality-disable & stale-warning checks and `webm` warnings via `if (TrySelectComboItemExact(...))` when `ffmpeg` is absent (`FallbackEncoders` lacks `ffv1`).
  2. **Win32 shortcuts hide real UI bugs:** `InvokeButtonAsync` (`PostMessage(WmBmClick)`) and `TrySelectComboByPredicate` (`SendMessage(CbSetCurSel)` + `WmCommand`) bypass hit-testing, layout overlap, and focus navigation. `AssertInteractiveControlsNamed` (`WinFormsClickThroughTests.cs:397-430`) skips controls without `AutomationId`, skips offscreen controls, and never checks `PresetBrowserForm` or `PresetNameForm`.
  3. **0% coverage on key user workflows in `MainForm` and `AboutForm`:**
     - **Cancel mid-conversion:** `MainForm.RequestStop` (`MainForm.cs:1744-1780`) is 0/21 lines; multi-file stop prompt ("Convert the remaining N file(s)?") and `QueueStatus.Canceled` row state untested.
     - **2-pass target-size conversion:** `MainForm.RunTwoPassAsync` (`MainForm.cs:1577-1623`) is 0/28 lines; pass 1 -> pass 2 progress prefix and temp `passlog` cleanup untested.
     - **Batch multi-file workflow:** `MainForm.AddFilesToQueue` (0/26), duplicate output auto-uniquification (`_conv`, `_conv1`), drag-and-drop (0/8), and `lstQueue` `Delete` key (0/4) untested.
     - **Retry Failed with real failures:** `btnRetryFailed_Click` only runs against an empty queue; never tested resetting an actually failed/canceled item back to `Pending` and re-converting.
     - **High-risk overwrite & input==output guards:** `MainForm.ConfirmOverwrites` only hits the no-collision fast return (`3/8` lines); `Keep name only` overwrite confirmation (`Overwrite?` Yes/No) and `Output equals input` block are untested.
     - **Validation dialogs:** Invalid trim (start >= end or beyond duration), invalid target size (`abc`), and `-progress` in `txtExtraArgs` modal `"Invalid setting"` flow on Convert click untested.
     - **Persistence across restart:** `MainForm.SaveUiSettings` is 0/12 lines because `AppSession.Dispose` never closes cleanly and checks persisted `settings.json` (`DestFolder`, `chkNotify`, `chkShutdown`, `UpdateRepository` preservation across launch -> close -> relaunch).
     - **Keyboard navigation:** Zero `Tab` / `Shift+Tab` focus-cycling assertions.
     - **`AboutForm` action workflows:** `CheckForUpdatesAsync` (0/41), `btnInstallUpdate_Click` (0/52), `btnDownloadFfmpeg_Click` (0/38) completely unexecuted in UI suite.
  4. **Instrumentation timing race & missing CI execution:** Under coverage instrumentation overhead, `ClickThrough_EmptyStates_ValidationDialogs_AndAccessibilityTree` failed once because `AppSession.Launch` (`WinFormsClickThroughTests.cs:742-750`) polls `GetOpenDialogs` only once immediately after `GetMainWindow` and uses 5 s UIA retries. Neither `build-and-test.yml` nor `release.yml` runs `AliHaFFMPEG.UiTests`.
- **Concrete UI Test Scenarios to Add:**
  1. Require `ffmpeg.exe` explicitly (fail or configurable `Assert.Skip` via xUnit v3 / env flag rather than silent green pass) in live conversion suites; fail unconditionally when expected `FallbackEncoders` / `webm` presets are missing.
  2. Convert a 3-5 s synthetic `lavfi` clip with slow preset / `libx264`, click `Stop` mid-run -> verify `Canceled` status row, cleanup, and `Retry Failed` resets to `Pending` and succeeds on re-run.
  3. Batch test with 2 clips (`clipA.mp4`, `clipA.mp4` in two folders): verify `_conv` + `_conv1` distinct outputs, then switch to `Keep name only` and verify `"Overwrite?"` prompt Cancel aborts cleanly and `"Output equals input"` blocks same-folder overwrite.
  4. Invalid `txtTrimStart = "99"`, `txtExtraArgs = "-progress pipe:2"`, `txtTargetSizeMB = "abc"` -> verify inline `"Invalid setting:"` warning clears `txtCommandLine` and `Convert` shows modal `"Invalid setting"` error.
  5. Close window gracefully (`WM_CLOSE`), restart `AppSession` pointing at the same `ALIHA_DATA_DIR` containing custom `settings.json` (`UpdateRepository: "fork/AliHaFFMPEG"`, custom `DestFolder`), verify `txtDestFolder` persists and `settings.json` still contains `"UpdateRepository": "fork/AliHaFFMPEG"`.
  6. `2-pass` Target Size conversion on a 1 s synthetic clip (`TargetSizeMb = 1`, `libx264`, `mp4`) -> verify `RunTwoPassAsync` produces valid file and deletes `aliha_2pass_*` temp folder.
  7. Keyboard `Tab`/`Shift+Tab` cycle verification across primary tab controls and `Delete` key on selected `lstQueue` row.
  8. Add Windows UI test job in `.github/workflows/build-and-test.yml`.

---

### S5-010 | High | `EncoderCatalog` FFmpeg/hardware probe methods have 0% coverage in unit tests

- **Location:** `AliHaFFMPEG.Core\EncoderCatalog.cs:111-183` (`DetectAvailable`, `DetectAvailableAsync`, `ProbeWorkingHardwareEncodersAsync`)
- **Gap:** All three runtime-detection methods are **0% covered** in `AliHaFFMPEG.Core.Tests` (`DetectAvailable` 0/6, `DetectAvailableAsync` 0/8, `ProbeWorkingHardwareEncodersAsync` 0/28). `ParseEncoderList` is only tested against a single clean multi-line string (`CatalogTests.cs:10-24`), leaving single-column malformed lines, capability strings > 6 chars, missing `ffmpegPath`, timeout during 1-frame hardware encode probe, and non-zero driver failure exits untested at unit level.
- **Concrete Test Scenarios to Add:**
  1. `DetectAvailable` / `DetectAvailableAsync` with `null`/empty/missing binary -> returns empty `HashSet`.
  2. `ProbeWorkingHardwareEncodersAsync` with empty `available` set or no hardware encoders in `available` -> returns empty list without spawning `ffmpeg`.
  3. `ParseEncoderList` fuzzing: lines with `flag.Length == 7`, `S.....` subtitle encoders, tabs, `\r\n`, empty lines, and header rows starting with `.`.

---

### S5-011 | Medium | `FfmpegArgValidator` case-sensitive space guard, `"-progress "` quote bypass, and `TryParseBitrateKbps` inconsistencies

- **Location:** `AliHaFFMPEG.Core\FfmpegArgValidator.cs:43, 183, 208, 252, 270, 280, 296-318`
- **Confirmed Gaps & Edge Behaviors (verified live via `dotnet fsi`):**
  1. `RequireSafeOption("tune", "grain -i evil.mp4")` **allows spaces** because `FfmpegArgValidator.cs:43` matches `"Tune"` etc. with case-sensitive `==` (though `CommandBuilder.Validate` currently passes `"Tune"`).
  2. `TokenizeExtraArgs("\"-progress \"")` yields `["-progress "]` (trailing space inside quotes) and `SanitizeExtraArgs("\"-progress \"")` **does not throw**, bypassing the `-progress` reservation check at lines 181-190 (`bare = token.Split(...)` preserves trailing space).
  3. `TryParseBitrateKbps("1.5 mbps")` returns `(true, 1500.0)`, whereas `RequireSafeBitrate("Bitrate", "1.5 mbps")` **throws** because `SafeBitrate` regex (`^\d+(\.\d+)?[kKmM]?(bps)?$`) rejects whitespace. Additionally, `TryParseBitrateKbps("1000M")` returns `(false, 1000000.0)` (mutates `out kbps` even on `false` return) and bare numbers have a silent 1000x cliff at `"9999"` (`9999.0` kbps) vs `"10000"` (`10.0` kbps).
  4. `> 64` character length caps in `RequireSafeCodecName` / `RequireSafeFlagValue` and invalid `fps` (`".5"`, `"30/"`, `"abc"`) / `scaleHeight` (`"100000"`, `"-5"`) branches are uncovered (lines 208, 252, 270, 280).
- **Concrete Test Scenarios to Add:**
  1. `TokenizeExtraArgs`: test `"-progress "` (space inside quotes) and `"-progress\t"` and verify normalization/rejection.
  2. `RequireSafeOption`: test case-insensitivity on `option` keys (`"tune"`, `"Format"`).
  3. `TryParseBitrateKbps` & `RequireSafeBitrate`: test `9999` vs `10000`, `0`, `-128k`, `1000M` (rejects >= 1 Gbps), `"1.5 mbps"`, and ensure `RequireSafeBitrate` / `TryParseBitrateKbps` share one grammar.
  4. Length > 64 rejection for `RequireSafeCodecName` and `RequireSafeFlagValue`.

---

### S5-012 | Medium | `CommandBuilder` uncovered edge cases: `SupportsTwoPass` 0%, trailing `-vf`, `-movflags=`, leading-dash output path

- **Location:** `AliHaFFMPEG.Core\CommandBuilder.cs:201-207, 258-289, 457-460, 740-822`
- **Confirmed Gaps & Edge Behaviors (verified live via `dotnet fsi`):**
  1. `SupportsTwoPass` (`CommandBuilder.cs:201-207`) has **0% coverage (0/4 lines)**.
  2. Trailing bare `-vf` without value (`ExtraArgs = "-vf"`, `ScaleHeight = "720"`) emits `-vf scale=-2:720 -vf "out.mkv"` (`CommandBuilder.cs:270-289`), causing `ffmpeg` to interpret `"out.mkv"` as the filter value of the second `-vf`.
  3. `-movflags=faststart` / `-tag:v=h264` in `ExtraArgs` bypasses `hasExtraMovflags` / `hasExtraVideoTag` exact string checks (`CommandBuilder.cs:258-262`), emitting duplicate `-movflags +faststart -movflags=faststart`.
  4. Leading-dash `outputPath` (e.g., `"-evil.mp4"`) is appended directly without `--` or `./` protection (`CommandBuilder.cs:457-460`).
  5. Uncovered combinations: two-pass with trim + subtitles + audio copy + GIF; `GetEffectiveDurationSeconds` with `TrimStartSeconds` only + `totalDurationSeconds`; `ComputeTargetBitrate` with `sourceAudioKbps == 0` (silent video) and fallback `128.0`; `Validate` with `s == null`, `NaN`/`Infinity` trim, and `TrimStartSeconds >= totalDurationSeconds`.
- **Concrete Test Scenarios to Add:**
  1. `[Theory]` covering all codecs in `SupportsTwoPass` (true: `libx264`, `libx265`, `libvpx`, `libvpx-vp9`, `mpeg4`, `mpeg2video`, `mpeg1video`; false: `h264_nvenc`, `h264_qsv`, `ffv1`, `prores`, `null`).
  2. `BuildArguments` with `ExtraArgs = "-vf"` or `"-filter:v"` at end of string + `ScaleHeight = "720"` -> assert error or no bare `-vf` left before `outputPath`.
  3. `BuildArguments` with `ExtraArgs = "-movflags=faststart"` and `"-tag:v=h264"` -> assert defaults are suppressed just like space-separated `-movflags +faststart`.
  4. `TwoPass` combined with `TrimStartSeconds = 10, TrimEndSeconds = 30`, `Subtitles = "copy"`, `AudioCodec = "copy"` -> assert pass 1 keeps trim (`-ss 10 -i ... -t 20`) and drops audio/subs (`-an -sn`), while pass 2 restores both.
  5. `ComputeTargetBitrate` with `sourceAudioKbps = 0` (silent source allocates full budget to video) and no audio bitrate specified (uses `128.0` kbps default).

---

### S5-013 | Medium | `AppVersionTests` asserts the test host version instead of `AliHaFFMPEG.exe`'s version

- **Location:** `AliHaFFMPEG.Core.Tests\AppVersionTests.cs:7-25`; `AliHaFFMPEG.Core\AppVersion.cs:14-19`
- **Gap:** `AppVersion.Get()` calls `Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly()`. Inside `dotnet test`, `GetEntryAssembly()` is `testhost` (`15.2.402.0` in `dotnet fsi`). `AppVersionTests` asserts `GetDisplay()` equals three parts of `Get()` (`AppVersionTests.cs:20-24`), making it a tautology on the xUnit test host version while never checking `AliHaFFMPEG` (`2.2.0`).
- **Concrete Test Scenario to Add:** Verify `typeof(MainForm).Assembly.GetName().Version` in a WinForms/app-referencing test (or verify `AliHaFFMPEG.csproj` `<Version>` matches `AliHaFFMPEG.Core` / `MainForm` assembly metadata in UI tests by asserting `lblTitle` / window title contains the expected `AliHaFFMPEG` assembly version).

---

### S5-014 | Medium | `BuiltInPresetsTests` omits `EncoderCatalog` cross-checks and drops preset fields in build validation

- **Location:** `AliHaFFMPEG.Core.Tests\BuiltInPresetsTests.cs:36-62, 105-118` vs `AliHaFFMPEG\MainForm.cs:492-516`
- **Gap:**
  1. `EveryPreset_AudioCodecMatchesEncoderCatalogName` (`BuiltInPresetsTests.cs:105-118`) explicitly states in its comment that it prevents UI `SelectCombo` misses, yet never asserts that each preset's `AudioCodec` exists in `EncoderCatalog.PreferredAudio` (or `FallbackEncoders`) and never performs the same check for `VideoCodec` in `EncoderCatalog.PreferredVideo` or `Format` in `ContainerCatalog.All`.
  2. `EveryPreset_ProducesBuildableCommand` (`BuiltInPresetsTests.cs:36-62`) skips copying `preset.Tune`, `preset.Fps`, `preset.VideoBitrate`, and `preset.PresetName`, diverging from `MainForm.ApplyPreset` (`MainForm.cs:492-516`). If a built-in preset sets an invalid `Fps`, `Tune`, or `VideoBitrate`, `EveryPreset_ProducesBuildableCommand` misses it.
- **Concrete Test Scenarios to Add:**
  1. Assert every built-in preset's `Format` exists in `ContainerCatalog.All`, non-copy `VideoCodec` exists in `EncoderCatalog.PreferredVideo`, and non-copy `AudioCodec` exists in `EncoderCatalog.PreferredAudio`.
  2. Copy `Tune`, `Fps`, and `VideoBitrate` in `EveryPreset_ProducesBuildableCommand`, verify `CompatibilityChecker.Validate` emits zero unexpected errors/warnings for built-in presets, and verify target-size preset emits expected `-b:v` kbps.

---

### S5-015 | Medium | `CompatibilityChecker.Validate` leaves 6 container compatibility branches untested

- **Location:** `AliHaFFMPEG.Core\CompatibilityChecker.cs:23, 43, 96, 109, 115, 125, 135, 140, 145`; `AliHaFFMPEG.Core.Tests\CompatibilityAndUpdateTests.cs:7-146`
- **Gap:** 9 lines in `CompatibilityChecker.Validate` are uncovered: `settings == null` (line 23), `gif` with non-copy audio (`ImageOnly && hasAudio`, line 43), `mov` with unsupported audio (line 96), `avi` with `libopus`/`libvorbis`/`aac`/`flac`/`alac` (line 109), `mpg` with non-`mpeg2video`/`mpeg1video` (line 115), `m4a` with `libmp3lame` (line 125), `flac` with `aac` (line 135), `ogg` with `aac` (line 140), and `opus` with `aac` (line 145).
- **Concrete Test Scenarios to Add:** Add focused theory/fact cases covering `null` settings, `gif + aac`, `mov + libopus`, `avi + aac`, `mpg + libx264`, `m4a + libmp3lame`, `flac + aac`, `ogg + aac`, and `opus + aac`.

---

### S5-016 | Low | `ProgressParser` and `TimeParser.FormatDuration` undocumented boundary behaviors

- **Location:** `AliHaFFMPEG.Core\ProgressParser.cs:30-45`; `AliHaFFMPEG.Core\TimeParser.cs:81-91`
- **Gap (verified live via `dotnet fsi`):**
  1. `ProgressParser.Parse("out_time_us=0")` returns `Updated = false` (only values `> 0` update), which is untested.
  2. `ProgressParser.Parse("speed=2.5X")` (uppercase `X`) returns `Updated = false` because `value.EndsWith("x")` is case-sensitive.
  3. `TimeParser.FormatDuration(1e20)` overflows `(long)Math.Floor(clamped)` to `Int64.MaxValue` (`"2562047788015215:30:07"`), and `TimeParser.ParseTimeString` fuzz cases (`"0:60"`, `"1:00:60"`, `"+10"`, `"1e5"`, `"1:2."`, `"01:02:03.500"`) are only partially covered.
- **Concrete Test Scenarios to Add:** Pin `out_time_us=0`, uppercase/lowercase `speed` suffix, negative/NaN/Infinity/`1e20` `FormatDuration`, and `+10` / `60`-second boundary inputs in `ParserTests.cs`.

---

### S5-017 | Low | `CommandBuilder.FormatDisplayArg` edge formatting and UI pre-convert vs loop-time validation divergence

- **Location:** `AliHaFFMPEG.Core\CommandBuilder.cs:486-520`; `AliHaFFMPEG\MainForm.cs:1229, 1344`
- **Gap:** `FormatDisplayArg(null, ...)` and backslash followed by non-quote in `FormatCommandLine` have 0% coverage. Additionally, `MainForm.btnConvert_Click` validates settings with `totalDurationSeconds: null` upfront (`MainForm.cs:1229`) and only checks per-file duration inside the queue loop (`MainForm.cs:1344`), leaving single-file vs multi-file per-item trim-duration failure error paths (`items.Count == 1` modal vs batch item failure status) untested in `WinFormsClickThroughTests`.
- **Concrete Test Scenarios to Add:**
  1. Unit test `FormatCommandLine(new string[] { null, @"C:\a\b", @"C:\dir\" })` verifying null quoting and non-quote backslashes.
  2. UI test queueing 1 valid clip + 1 short clip with `TrimEnd = 2` -> assert 1 Done, 1 Failed ("Trim end is beyond..."), batch error summary modal, and `Retry Failed` resets only the failed item.

---

## 5. Flakiness, Order-Dependence, and Environment-Dependence Audit

1. **Locale sensitivity (Confirmed Failure):** `MediaInfoReaderTests.Json_IsParsedIntoMediaInfo` (`ParserTests.cs:126-140`) fails on Windows systems where `CultureInfo.CurrentCulture` uses `,` as decimal separator (`de-DE`, `sv-SE`, `fr-FR`, etc.) because `MediaInfoReader.FormatBitrate` omits `CultureInfo.InvariantCulture`.
2. **OS/Timing dependence (`ParserTests.cs:171-183`):** `ProcessRunner_HonorsCancellationTokenPromptly` relies on `cmd.exe /c ping -n 20 127.0.0.1 > nul` taking > 150 ms and canceling in < 4000 ms (Windows-specific and potentially timing-sensitive on heavily loaded CI agents).
3. **UI instrumentation sensitivity (`WinFormsClickThroughTests.cs:47, 742-750`):** `ClickThrough_EmptyStates_ValidationDialogs_AndAccessibilityTree` failed once during coverage instrumentation due to tight 5 s UIA wait timeouts and a single-shot startup `"ffmpeg not found"` dialog check.
4. **Silent pass when `ffmpeg` is missing (`WinFormsClickThroughTests.cs:156, 168, 229-234`):** Live conversion and `ffv1`/`webm` UI checks silently pass when `ffmpeg.exe` is unavailable on the host.
5. **Order independence:** Core tests are fully isolated (`Path.GetTempPath()` + `Guid`), and `AliHaFFMPEG.UiTests` sets `[assembly: CollectionBehavior(DisableTestParallelization = true)]` so desktop UI windows never contend.
