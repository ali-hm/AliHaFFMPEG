# S4 Specialist Report: Clean Code, Unslopping, Static Analysis, Culture/Localization, Docs & Licensing

Revision audited: `15885b83bc28a8669df40d1ecb23b071a6c0c068`  
Specialist: S4  
Scope: `AliHaFFMPEG.Core/*.cs`, `AliHaFFMPEG/*.cs` (excluding Designer noise), all `.csproj`/`.sln`/config/script/workflow/doc files listed in the audit brief.

---

## 1. Files Examined

**Core library (16 files):**  
`AppUpdater.cs`, `BuiltInPresets.cs`, `CommandBuilder.cs`, `CompatibilityChecker.cs`, `ContainerCatalog.cs`, `ConversionSettings.cs`, `Downloader.cs`, `EncoderCatalog.cs`, `FfmpegArgValidator.cs`, `FfmpegLocator.cs`, `MediaInfoReader.cs`, `MyPreset.cs`, `ProcessRunner.cs`, `ProgressParser.cs`, `TimeParser.cs`, `UpdateChecker.cs`

**UI project (12 files):**  
`AboutForm.cs`, `AboutForm.Designer.cs`, `AppIcon.cs`, `ConversionItem.cs`, `MainForm.cs`, `MainForm.Designer.cs`, `PresetBrowserForm.cs`, `PresetBrowserForm.Designer.cs`, `PresetNameForm.cs`, `PresetNameForm.Designer.cs`, `Program.cs`, `AppIcon.cs`

**Tests:**  
`AliHaFFMPEG.Core.Tests/` (10 files, 263 unit tests)  
`AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs` (4 UI tests)

**Project/config/scripts/docs:**  
All 4 `.csproj`, `AliHaFFMPEG.sln`, `AliHaFFMPEG.sln.DotSettings.user`, `AliHaFFMPEG/AliHaFFMPEG.csproj.user`, `.gitignore`, `.vscode/launch.json`, `.vscode/tasks.json`, `scripts/Get-ReleaseNotes.ps1`, `scripts/capture-screenshots.ps1`, `scripts/release.ps1`, `.github/workflows/build-and-test.yml`, `.github/workflows/release.yml`, `AliHaFFMPEG/publish commands.txt`, `LICENSE`, `README.md`, `DESIGN.md`, `AGENTS.md`, `anti-slop/audit-001-2026-11-27.md`, `anti-slop/report-001-2026-11-27.md`

---

## 2. Static Analysis Results

### 2a. Build with `latest-recommended` analyzers

Command: `dotnet build AliHaFFMPEG.sln -c Release --no-incremental -p:EnableNETAnalyzers=true -p:AnalysisLevel=latest-recommended`

**216 unique warnings** (432 raw lines due to build + summary duplication). Key categories:

| Rule | Count | Location |
|---|---|---|
| `CA1707` (underscore in test names) | 138 | 134 Core.Tests, 4 UiTests |
| `CA1861` (constant array allocation in method) | 25 | Core: `CommandBuilder`, `CompatibilityChecker`, `Downloader`, `EncoderCatalog`, `FfmpegArgValidator`, `FfmpegLocator`, `UpdateChecker`, `AppUpdater` |
| `CA1305` (culture-sensitive format/parse) | 10 | 8 `CommandBuilder.cs`, 1 `MainForm.cs:79`, 1 `BuiltInPresetsTests.cs:60` |
| `CA1310` (locale-sensitive `StartsWith`/`EndsWith`) | 10 | `Downloader.cs`, `EncoderCatalog.cs`, `FfmpegArgValidator.cs`, `ProgressParser.cs` |
| `CA1866` (char overload preferred) | 7 | Core |
| `CA1870` (`SearchValues` preferred) | 5 | Core |
| `CA1051` (public mutable fields) | 3 | `ProgressParser.ProgressLine` fields `Updated`, `OutputSeconds`, `Speed` |
| `CA1510` (`ArgumentNullException.ThrowIfNull`) | 3 | `AppUpdater.cs:157`, `CommandBuilder.cs:269,732` |
| `CA1847` (char literal preferred) | 2 | `Downloader.cs:536`, `TimeParser.cs:23` |
| `CA1835` (`ReadAsync`/`WriteAsync` overload) | 2 | `Downloader.cs:66,72` |
| `CA2249` (`string.Contains` over `IndexOf >= 0`) | 2 | `EncoderCatalog.cs:86`, `UpdateChecker.cs:259` |
| `CA2016` (unforwarded `CancellationToken`) | 2 | `ProcessRunner.cs:114,127` |
| `CA1822` (can be static) | 2 | `AboutForm.cs:410`, `MainForm.cs:1618` |
| `CA1068` (`CancellationToken` not last parameter) | 1 | `Downloader.cs:17` |
| `CA1852` (type can be sealed) | 1 | `MainForm.cs:2040 UiSettings` |
| `CA1846` (`AsSpan` preferred) | 1 | `Downloader.cs:143` |
| `CA1872` (`Convert.ToHexStringLower` preferred) | 1 | `AppUpdater.cs:259` |
| `CA1838` (`StringBuilder` P/Invoke) | 1 | `WinFormsClickThroughTests.cs:614` |

### 2b. Build with `latest-all` analyzers

**Additional notable warnings** (not in `latest-recommended`):

| Rule | Location | Evidence |
|---|---|---|
| `CA2213` (field not disposed) | `MainForm.cs:47` | `private Process process` never disposed in `MainForm.Dispose` |
| `CA2000` (dispose in method) | `Program.cs:20` | `new MainForm()` not explicitly disposed (benign for `Application.Run`) |
| `CA1849` (synchronous methods on async context) | `MainForm.cs:151,1725,1726`, `ProcessRunner.cs:113,124` | `Task.Delay` without cancel token forwarded |
| `CA1515` (public in Exe assembly) | Multiple `MainForm` partial types | Applies because `AliHaFFMPEG` is WinForms Exe |

---

## 3. Culture / Localization Findings

### S4-001 [HIGH] `CommandBuilder.AppendConstantQuality` -- CRF/QP emitted without `InvariantCulture`

**File:** `AliHaFFMPEG.Core/CommandBuilder.cs:679,692,696,703,707,714,716,721`  
**Evidence:** Every `crf.ToString()`, `qscale.ToString()`, `Math.Max(1, crf).ToString()`, `qp.ToString()`, `videoKbps.Value + "k"` in `AppendConstantQuality` / `AppendHardwareQuality` / `AppendQuality` are culture-dependent `ToString()` calls. On `fi-FI`/`sv-SE` locales, negative integers produce Unicode minus (U+2212, `E2 88 92`); on `ar-SA`, numbers acquire Arabic formatting characters. A negative `Crf` value (legal per `ConversionSettings.Crf` -- `int?`, no lower-bound validation in `Validate`) produces `-crf -1` as `-crf [U+2212]1`, which ffmpeg rejects.

**Runtime-verified:** `(-1).ToString()` on `fi-FI` culture = `"\u22121"` (UTF-8 `E2 88 92 31`); ffmpeg treats this as an invalid option value.

**CA1305 fires** at exactly these lines.

**Validation gap:** `CommandBuilder.Validate` checks `TrimStartSeconds >= 0` and `TrimEndSeconds > 0` but does NOT validate `Crf >= 0`. An API caller (or corrupt `presets.json`) can pass `Crf = -1`.

**Proposed fix:**  
1. Change all `crf.ToString()`, `qscale.ToString()`, `qp.ToString()` to `crf.ToString(CultureInfo.InvariantCulture)` etc.  
2. Add `if (s.Crf.HasValue && s.Crf.Value < 0) throw new ArgumentException("CRF must be >= 0.");` in `Validate`.

**Compatibility impact:** Pure ffmpeg command generation fix; no UI/persistence change.

---

### S4-002 [HIGH] `BuiltInPresetsTests.cs:60` -- `double.Parse(preset.TargetSizeMb)` uses `CurrentCulture`

**File:** `AliHaFFMPEG.Core.Tests/BuiltInPresetsTests.cs:60`  
**Evidence:**
```csharp
TargetSizeMb = preset.TargetSizeMb == null ? (double?)null : double.Parse(preset.TargetSizeMb)
```
`double.Parse` with no `IFormatProvider` resolves to `CurrentCulture`. On `de-DE`/`tr-TR`, `"2.5"` parses as `25` (thousands separator). On `fi-FI`/`sv-SE`/`ar-SA`, it throws `FormatException`. The test passes today only because the sole preset using `TargetSizeMb` stores integer `"25"`.

**Proposed fix:** `double.Parse(preset.TargetSizeMb, CultureInfo.InvariantCulture)`

**Compatibility impact:** Test-only; no production code or persistence change.

---

### S4-003 [MEDIUM] `CA1310` -- Locale-sensitive `StartsWith`/`EndsWith` in Core

**Files:** `Downloader.cs:142,545,545`, `EncoderCatalog.cs:89`, `FfmpegArgValidator.cs:285,290,295,299,304`, `ProgressParser.cs:54`  
**Evidence:** All use the two-parameter string overload without `StringComparison`. Linguistic collation can treat soft hyphen (U+00AD) as ignorable, causing false positives/negatives in codec name matching and argument validation on some locales.

**Proposed fix:** Add `StringComparison.OrdinalIgnoreCase` or `StringComparison.Ordinal` where matching is technical (not linguistic). `ProgressParser.cs:54`: `value.EndsWith("x", StringComparison.Ordinal)`.

**Compatibility impact:** Hardening-only; existing behavior unchanged on `en-US`.

---

### S4-004 [LOW] `MediaInfoReader.FormatBitrate` and `MainForm.UpdateProgressUi` display using `CurrentCulture`

**Files:** `MediaInfoReader.cs:262-263`, `MainForm.cs:1898`  
**Evidence:** `$"{bitsPerSecond / 1000000.0:0.#} Mb/s"` and speed formatted in `UpdateProgressUi` use `CurrentCulture` for decimal separators. This is intentional (display to user), but inconsistent: `ParseNullableDouble` in `MainForm.cs:842` forces `InvariantCulture` for `txtTargetSizeMB`, so a `de-DE` user sees `"2,5 Mb/s"` but cannot type `"2,5"` in the target size box.

**Recommendation:** Document the asymmetry or uniformly use `InvariantCulture` for the input and display the UI number with `CurrentCulture`. Low priority; existing behavior is acceptable, but should be noted.

---

## 4. Swallowed Exceptions and Cancellation Bugs

### S4-005 [HIGH] `Downloader.ResolveWindowsBuildAsync` swallows `OperationCanceledException`

**File:** `AliHaFFMPEG.Core/Downloader.cs:326` (bare `catch { return null; }`)  
**Evidence:** When the user cancels the ffmpeg download in `AboutForm.btnDownloadFfmpeg_Click`, `DownloadAndInstallAsync` calls `ResolveWindowsBuildAsync` which catches ALL exceptions including `OperationCanceledException`. The caller then proceeds silently with `FallbackWindowsBuildUrl` even though the user requested cancellation.

**Proposed fix:**
```csharp
catch (OperationCanceledException) { throw; } // let cancellation propagate
catch { return null; }
```

**Compatibility impact:** Callers already handle `OperationCanceledException` via their own `catch (OperationCanceledException)` blocks.

---

### S4-006 [HIGH] `AppUpdater.ResolveSha256FromUrlAsync` swallows `OperationCanceledException`, silently bypasses SHA256 verification

**File:** `AliHaFFMPEG.Core/AppUpdater.cs:215`, `Downloader.cs:354-367`  
**Evidence:** `ResolveSha256FromUrlAsync` has `catch { return null; }`. When canceled, it returns `null`. `DownloadAndInstallAsync` only verifies SHA256 `if (!string.IsNullOrEmpty(expectedHash))`, so a canceled or failed checksum fetch silently skips integrity verification and completes the install. This is a security-relevant gap.

**Proposed fix for `ResolveSha256FromUrlAsync`:**
```csharp
catch (OperationCanceledException) { throw; }
catch { return null; }
```

**Proposed fix in `DownloadAndInstallAsync`:** When `checksums.sha256` URL is present but `expectedHash` returns null (non-cancel failure), throw or log rather than proceeding silently.

**Compatibility impact:** Requires callers to catch `OperationCanceledException`; they already do.

---

### S4-007 [MEDIUM] `MainForm.Process_LogDataReceived` -- `_lastLogUiUpdate` read/written without lock

**File:** `AliHaFFMPEG/MainForm.cs:1827-1848`  
**Evidence:** `_lastLogUiUpdate` is a `DateTime` field read and written from stderr threadpool callback without any lock:
```csharp
if ((DateTime.UtcNow - _lastLogUiUpdate).TotalMilliseconds < 200) { return; }
_lastLogUiUpdate = DateTime.UtcNow;
```
On x86 (non-atomic 64-bit writes), this is a data race. Practically benign since worst case is a spurious extra UI update, but it violates the memory model.

**Proposed fix:** Use `Interlocked` operations or add to `_progressLock`. Alternatively, compare with the already-locked `_lastProgressUiUpdate` approach.

---

### S4-008 [MEDIUM] `MainForm.UpdateMediaInfoAsync` -- `_totalDurationSeconds` mutation race across batch items

**File:** `AliHaFFMPEG/MainForm.cs:1130, 1141, 1168, 1175`  
**Evidence:** `UpdateMediaInfoAsync` is `async void` and mutates `_totalDurationSeconds` on the UI thread. During batch conversion, `btnConvert_Click` also sets `_totalDurationSeconds` at line 1358. A stale `UpdateMediaInfoAsync` completion (triggered by `txtFilePath_TextChanged`) can overwrite `_totalDurationSeconds` while a batch is running, corrupting the ETA calculation. The stale-path check at line 1164 guards against the path changing, but not against the batch-active state.

**Proposed fix:** Add an early return when `converting == true` at the start of `UpdateMediaInfoAsync`.

---

### S4-009 [MEDIUM] `LoadUiSettings` silently swallows corrupt `settings.json`; `LoadPresets` warns the user

**File:** `AliHaFFMPEG/MainForm.cs:2076`, `MainForm.cs:2097`  
**Evidence:** `LoadUiSettings` and `SaveUiSettings` both have `catch { // settings are optional }`. `LoadPresets` explicitly shows a `MessageBox.Show` warning on JSON parse failure. If `settings.json` is corrupt, the user sees no feedback and the form silently resets to defaults and immediately overwrites on close.

**Proposed fix:** Log the error to `lblProgress` or use the same warning pattern as `LoadPresets`. Do not silently overwrite a corrupt file without warning.

---

### S4-010 [LOW] `MainForm.BuildSettingsLenient` catches exceptions that `strict: false` never throws

**File:** `AliHaFFMPEG/MainForm.cs:817`  
**Evidence:**
```csharp
private ConversionSettings BuildSettingsLenient()
{
    // Best-effort snapshot for the info labels when validation fails.
    try { return BuildSettings(strict: false); } catch { return new ConversionSettings(); }
}
```
`BuildSettings(strict: false)` only throws when `TimeParser.ParseTimeString` itself throws an unrecoverable exception (which it does not). The `catch` is dead for all practical inputs.

**Proposed fix:** Remove the outer try/catch; it hides any real unexpected exceptions. This is a simplification, not a correctness fix.

---

## 5. Dead Code and Unused API Surface

### S4-011 [MEDIUM] `EncoderCatalog.DetectAvailable(string ffmpegPath)` -- zero callers (sync dead method)

**File:** `AliHaFFMPEG.Core/EncoderCatalog.cs:129`  
**Evidence:** `static HashSet<string> DetectAvailable(string ffmpegPath)` -- 0 callers in the entire solution. The async `DetectAvailableAsync` is used by `MainForm`. The sync variant calls `ProcessRunner.CaptureStdout` (itself a sync dead path; see S4-013).

**Proposed fix:** Delete `DetectAvailable(string)`.

---

### S4-012 [MEDIUM] `MediaInfoReader.GetDurationSeconds` / `GetDurationSecondsAsync` -- zero callers

**File:** `AliHaFFMPEG.Core/MediaInfoReader.cs:25,38`  
**Evidence:** Both sync and async simple-duration variants are dead. All callers use `GetMediaInfoAsync` which also returns `DurationSeconds`. `ParseDurationOutput` has one caller (from `GetDurationSeconds`) and is otherwise also dead.

**Proposed fix:** Delete both methods and `ParseDurationOutput`, or keep `ParseDurationOutput` only if it has test coverage.

Note: `BuiltInPresetsTests.cs` does not call these; they have 0 callers and 0 tests.

---

### S4-013 [MEDIUM] `ProcessRunner.CaptureAsync(string, string, int)` and `CaptureStdout(string, string, int)` -- dead raw-string overloads violating `AGENTS.md`

**File:** `AliHaFFMPEG.Core/ProcessRunner.cs:24, 148`  
**Evidence:** `CaptureAsync(string fileName, string arguments, ...)` takes a raw `arguments` string and stores it in `ProcessStartInfo.Arguments`. `AGENTS.md` mandates `ProcessStartInfo.ArgumentList`. This overload has 0 callers. `CaptureStdout(string, string, int)` at line 148 also uses `Arguments` and has 0 callers. Both violate the injection-safety rule even though they are not reachable. `CaptureStdout(string, IEnumerable<string>, int)` at line 162 is the only sync variant called, and only by `FfmpegManager.GetVersion` (itself dead; see S4-014).

**Proposed fix:** Delete `CaptureAsync(string, string, int, CancellationToken)`, `CaptureStdout(string, string, int)`, and `CaptureStdout(string, IEnumerable<string>, int)`. If sync capture is needed, add a sync variant using `ArgumentList`.

---

### S4-014 [MEDIUM] `FfmpegManager.GetVersion(string ffmpegPath)` -- zero callers

**File:** `AliHaFFMPEG.Core/Downloader.cs:163`  
**Evidence:** `static string GetVersion(string ffmpegPath)` -- 0 callers. `AboutForm` uses `GetVersionAsync`. This method also calls dead `ProcessRunner.CaptureStdout(string, IEnumerable<string>, int)`.

**Proposed fix:** Delete `GetVersion`.

---

### S4-015 [LOW] `FfmpegManager.PreferredAssetSuffix` -- constant never referenced

**File:** `AliHaFFMPEG.Core/Downloader.cs:108`  
**Evidence:** `public const string PreferredAssetSuffix = "win64-gpl-shared.zip"`. Zero references. The actual matching logic in `IsPreferredBuildAsset` does not use this constant (it hardcodes the `"win64-gpl-shared"` marker inline).

**Proposed fix:** Delete the constant or replace the inline string with it.

---

### S4-016 [LOW] `CommandBuilder.AudioOnlyFormats` -- stale 3-item fallback subset, public but no external callers

**File:** `AliHaFFMPEG.Core/CommandBuilder.cs:18`  
**Evidence:** `public static readonly string[] AudioOnlyFormats = { "mp3", "m4a", "wav" }` is a 3-item subset of the 8 audio-only entries in `ContainerCatalog.All`. `IsAudioOnlyFormat` already delegates to `ContainerCatalog.Find(format)` and only falls back to `AudioOnlyFormats.Contains` for unknown containers. If a caller passes `"flac"` or `"ogg"` (which are in `ContainerCatalog` but not `AudioOnlyFormats`), the fallback branch would incorrectly return `false` -- but `ContainerCatalog.Find` will already have returned `true`, so the fallback is unreachable for all known containers. The array is therefore dead as a fallback and misleading as documentation.

**Proposed fix:** Remove `AudioOnlyFormats` and its fallback branch in `IsAudioOnlyFormat`; the `ContainerCatalog.Find(format)?.AudioOnly == true` path covers all supported containers.

---

### S4-017 [LOW] `AboutForm` constructor parameter `ffmpegPath` -- completely unused

**File:** `AliHaFFMPEG/AboutForm.cs:23`  
**Evidence:** `public AboutForm(string ffmpegPath, string installDirectory, string repository, ...)`. The `ffmpegPath` parameter is never stored or used. `RefreshFfmpegInfoAsync` calls `FfmpegLocator.FindTool("ffmpeg.exe")` directly.

**Proposed fix:** Remove the `ffmpegPath` parameter from the constructor and update `ShowAboutDialog` in `MainForm.cs:308` accordingly.

**Compatibility impact:** No callers outside the solution; trivial update.

---

### S4-018 [LOW] `MainForm.LoadAppIcon()` -- trivial 1-line wrapper adding no value

**File:** `AliHaFFMPEG/MainForm.cs:142`  
**Evidence:**
```csharp
private static Icon LoadAppIcon() { return AppIcon.Get(); }
```
`MainForm_Load` calls `Icon = LoadAppIcon()` but all other forms call `AppIcon.Apply(this)` directly. The wrapper adds an indirection for no benefit and has a stale XML doc comment claiming it falls back to a loose `app.ico` (which is actually handled inside `AppIcon.Get()`).

**Proposed fix:** Call `AppIcon.Apply(this)` directly in `MainForm_Load` (consistent with all other forms) and delete `LoadAppIcon`.

---

### S4-019 [LOW] `MainForm.UpdateMediaInfo(string)` -- 1-line forwarding wrapper

**File:** `AliHaFFMPEG/MainForm.cs:1123`  
**Evidence:**
```csharp
private void UpdateMediaInfo(string path) { UpdateMediaInfoAsync(path); }
```
Called only from `txtFilePath_TextChanged`. No value is added; the async method can be called directly.

**Proposed fix:** Inline `UpdateMediaInfoAsync(path)` at the call site and delete `UpdateMediaInfo`.

---

### S4-020 [LOW] `AppUpdater.TryStartApplier` -- raw `cmd.exe /c "script"` argument concatenation

**File:** `AliHaFFMPEG.Core/AppUpdater.cs:290`  
**Evidence:**
```csharp
Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + scriptPath + "\"") { ... });
```
`scriptPath` has already passed `ValidateBatchSafePath` (which rejects `%`, `!`, `^`, `&`, `|`, `<`, `>`, `"`, `` ` ``), so this is safe in practice. However, it uses `ProcessStartInfo.Arguments` (raw string) rather than `ArgumentList` as `AGENTS.md` mandates.

**Proposed fix:**
```csharp
Process.Start(new ProcessStartInfo("cmd.exe")
{
    ArgumentList = { "/c", scriptPath },
    CreateNoWindow = true,
    UseShellExecute = false
});
```

---

## 6. Duplicate Logic and Oversized Code

### S4-021 [MEDIUM] `isAudioOnly / isGif / isCopyVideo / reEncodingVideo` logic duplicated 4 times

**Files:** `CommandBuilder.cs:275-280`, `MainForm.cs:760-766`, `MainForm.cs:888-894`, `CompatibilityChecker.cs:30-33`  
**Evidence:** The same 4-5 boolean derivations from `VideoCodec`, `AudioCodec`, and `Format` are computed independently in each location. Any change to the semantics (e.g. adding a new `gif`-like format) requires 4 synchronized edits.

**Proposed fix:** Add a small `ConversionProfile` value type or static helper in `CommandBuilder` that returns these booleans given a `ConversionSettings`, then reuse it in `CompatibilityChecker` and `MainForm`. The `CommandBuilder` already has this logic in `BuildArguments`; extract it.

---

### S4-022 [MEDIUM] `HttpClient` setup duplicated in 4 places

**Files:** `UpdateChecker.cs:297`, `AppUpdater.cs:208`, `Downloader.cs:43`, `Downloader.cs:314`  
**Evidence:** Each creates `new HttpClient { Timeout = TimeSpan.FromSeconds(N) }` and sets `UserAgent("AliHaFFMPEG-Updater")` and sometimes `Accept("application/vnd.github+json")` independently. `FfmpegManager.ResolveWindowsBuildAsync` skips the `IsValidRepository` check that `UpdateChecker` performs.

**Proposed fix:** Add a `static HttpClient CreateHttpClient(TimeSpan timeout, bool acceptGitHub = false)` factory shared across updater types. For `ResolveWindowsBuildAsync`, add an `IsValidRepository` guard matching `UpdateChecker.BuildApiUrl`.

---

### S4-023 [MEDIUM] `WriteFileAtomically` pattern duplicated

**Files:** `MainForm.cs:424`, `Downloader.cs:38-42` (temp-sidecar write)  
**Evidence:** Both implement the temp-file-then-move atomic write idiom independently. The Core already has the pattern for downloads; the UI re-implements it for JSON files.

**Proposed fix:** Move `WriteFileAtomically` to `AliHaFFMPEG.Core` as a shared utility. This is a low-risk extraction.

---

### S4-024 [LOW] `GetString` / `GetLong` JSON helpers duplicated in `MediaInfoReader` and `UpdateChecker`

**Files:** `MediaInfoReader.cs:224+`, `UpdateChecker.cs:258+`  
**Evidence:** Both define private `static string GetString(JsonElement, string)` and similar helpers. The logic is identical.

**Recommendation:** Note for future refactor; not worth introducing a shared internal helper now given YAGNI.

---

### S4-025 [LOW] Release notes template duplicated in `release.ps1` and `release.yml`

**Files:** `scripts/release.ps1:197-212` (Local), `scripts/release.ps1:216-224` (Remote), `.github/workflows/release.yml:118-131`  
**Evidence:** All three compose the same release notes structure (boilerplate lines + `$changelog` + SHA256 line) independently. A change to the format requires 3 edits.

**Proposed fix:** Extract a `Build-ReleaseNotes.ps1` helper that takes `$Tag`, `$Changelog`, and optionally `$Sha256Hash`, and returns the notes string. Both `release.ps1` and `release.yml` call it.

---

### S4-026 [LOW] `btnConvert_Click` is 312 lines; `BuildArguments` is 274 lines

**Files:** `MainForm.cs:1210-1521` (`btnConvert_Click`), `CommandBuilder.cs:261-534` (`BuildArguments`)  
**Evidence:** Both methods are significantly over the guideline for single-responsibility functions. `btnConvert_Click` handles pre-pass planning, overwrite confirmation, directory creation, shutdown confirmation, the per-item loop, two-pass dispatch, error reporting, shutdown triggering, and notification. `BuildArguments` has 10+ distinct codec/container branches.

**Proposed fix:** `btnConvert_Click` can be factored into `PlanConversion()`, `ValidateOutputPaths()`, `RunBatchAsync()`. `BuildArguments` codec branches are inherently complex but could extract `AppendVideoStream()` and `AppendAudioStream()`.

**Note:** This is a simplification item, not a defect. Prioritize only if the method size is causing maintenance bugs.

---

## 7. Comment Hygiene (`antislop-code`)

Overall comment quality is **good**. Most comments explain non-obvious platform quirks, security invariants, or ffmpeg protocol constraints. The following are specific issues found:

### S4-027 [LOW] `MainForm.cs:46` -- decorative section label `// conversion state`

```csharp
// conversion state
private Process process;
```
This labels an already-obvious group of fields. The comment adds no information not conveyed by the field names and their proximity in the class.

**Fix:** Delete it.

---

### S4-028 [LOW] `BuiltInPresets.cs:179` -- over-explained constructor comment

```csharp
// every built-in carries its own name so it can be looked up and shown
foreach (var pair in All) { if (string.IsNullOrEmpty(pair.Value.PresetName)) { ... } }
```
The comment narrates the code rather than explaining why the `static` constructor exists (back-fills `PresetName` to allow built-ins to be treated as `MyPreset` without duplicating the string). A one-line constraint note is better.

**Fix:** `// Backfill PresetName so built-ins can be used anywhere MyPreset is expected.`

---

### S4-029 [LOW] `AppIcon.cs:54` -- inline comment `// the icon is cosmetic only` appended to `return null`

```csharp
return null; // the icon is cosmetic only
```
This is a valid note, but the same sentiment is in the XML doc on `Apply`. Acceptable as-is; redundant if the doc is present.

---

### S4-030 [LOW] `AppUpdater.cs:318` -- `// cosmetic only` on `OpenFolder` exception swallow

```csharp
catch { // cosmetic only }
```
Correct and brief; acceptable per `antislop-code`. No change needed.

---

### S4-031 [LOW] `Program.cs` -- triple-line Visual Studio default XML doc comment on `Main`

```csharp
/// <summary>
///  The main entry point for the application.
/// </summary>
```
This is standard VS boilerplate with a double-space indent artifact. The comment adds no value not conveyed by `[STAThread] static void Main()`.

**Fix:** Delete the XML doc comment on `Main`.

---

## 8. Project, Build, and Config Hygiene

### S4-032 [HIGH] `AliHaFFMPEG/publish commands.txt` -- stray mid-file UTF-8 BOM at byte 171

**File:** `AliHaFFMPEG/publish commands.txt`  
**Evidence:** Bytes `0xEF 0xBB 0xBF` appear at offset 171, the start of line 3, before the second `dotnet publish` command. This breaks `cmd.exe` execution (the `dotnet` command receives a BOM prefix as part of its name). Additionally, line 3 lacks `/p:DebugType=none` present in `release.ps1` and `release.yml`, making it out of sync with the actual release command.

**Proposed fix:** Remove the stray BOM. This file is primarily a reference doc; consider converting it to a Markdown code block in `README.md` and deleting it, since `README.md` already documents the full release workflow.

---

### S4-033 [MEDIUM] Per-user IDE files committed to Git

**Files:** `AliHaFFMPEG.sln.DotSettings.user`, `AliHaFFMPEG/AliHaFFMPEG.csproj.user`  
**Evidence:** Both files are tracked in Git and missing from `.gitignore`. They contain per-machine ReSharper/Rider state and VS `SubType` metadata respectively. The `.csproj.user` stores `<SubType>Form</SubType>` for `MainForm.cs` while `AboutForm.cs`/`PresetBrowserForm.cs` have no such entry anywhere (Designer functionality still works; the `SubType` is cosmetic to VS).

**Proposed fix:** Add to `.gitignore`:
```
*.user
*.DotSettings.user
```
Then `git rm --cached AliHaFFMPEG.sln.DotSettings.user AliHaFFMPEG/AliHaFFMPEG.csproj.user`.

**Compatibility impact:** No build impact; developers may need to re-configure personal IDE settings.

---

### S4-034 [MEDIUM] `<Nullable>disable</Nullable>` across all projects; `<ImplicitUsings>` missing in `AliHaFFMPEG.csproj`; redundant `System.*` usings in Core

**Files:** `AliHaFFMPEG.Core.csproj`, `AliHaFFMPEG.Core.Tests.csproj`, `AliHaFFMPEG.UiTests.csproj` have `<Nullable>disable</Nullable>`; `AliHaFFMPEG.csproj` omits `<Nullable>` entirely (defaults to disabled) and omits `<ImplicitUsings>enable</ImplicitUsings>`.

**Evidence:** With `<ImplicitUsings>enable</ImplicitUsings>` in Core but not in `AliHaFFMPEG`, UI files need explicit `using System;` etc. Core files include redundant `using System;`, `using System.Collections.Generic;`, `using System.Linq;` (already in implicit usings).

**Proposed fixes:**
1. Enable `<Nullable>enable</Nullable>` incrementally per project, starting with new code.
2. Add `<ImplicitUsings>enable</ImplicitUsings>` to `AliHaFFMPEG.csproj`.
3. Remove redundant `System.*` usings from Core files once nullable warnings are managed.

**Compatibility impact:** Enabling nullable annotations may expose latent null dereferences; do in a separate branch with IDE null-fix pass.

---

### S4-035 [LOW] No `Directory.Build.props`, `.editorconfig`, or `EnableNETAnalyzers` in project files

**Evidence:** Analyzer enforcement and code style rules require passing `-p:EnableNETAnalyzers=true` on every build. Without a `Directory.Build.props`, each developer's default build skips analyzers.

**Proposed fix:** Add `Directory.Build.props` at the repo root:
```xml
<Project>
  <PropertyGroup>
    <EnableNETAnalyzers>true</EnableNETAnalyzers>
    <AnalysisLevel>latest-recommended</AnalysisLevel>
  </PropertyGroup>
</Project>
```
Add an `.editorconfig` with at minimum `trim_trailing_whitespace = true` and `charset = utf-8-bom` (Windows) or `utf-8`.

---

### S4-036 [LOW] `.vscode/launch.json` -- paths correctly reference `net10.0-windows` (no mismatch)

**Evidence verified:** Both launch configurations point to `${workspaceFolder}/AliHaFFMPEG/bin/Debug/net10.0-windows/AliHaFFMPEG.exe`. No TFM mismatch with `net8.0` or other. No action needed.

---

## 9. README and Documentation Drift

### S4-037 [MEDIUM] `README.md:94` contradicts `scripts/release.ps1:286-290` on Remote mode notes behavior

**File:** `README.md` line 94:
> "if the workflow created it first, the script just refreshes the notes"

**Actual behavior in `release.ps1:286-290`:**
```powershell
# Never overwrite notes on an existing release, because CI appends the SHA256 line.
gh release view $Tag ...
if ($LASTEXITCODE -eq 0) {
    Write-Host "Release $Tag already exists (workflow created it) - keeping its assets and notes."
```
The script explicitly does NOT refresh notes when the release already exists; it keeps existing notes to preserve the CI-appended SHA256 line.

**Fix:** Change `README.md:94` to: `"if the workflow created it first, the script skips editing the notes to preserve the CI-appended SHA256 line."

---

### S4-038 [LOW] `README.md:11` omits `Canceled` from queue status list

**File:** `README.md:11`  
**Evidence:** Lists `Pending / Converting / Done / Failed`. Actual statuses in `ConversionItem.cs`: `Pending`, `Converting`, `Done`, `Failed`, `Canceled`. The UI shows "Canceled" after user stops mid-batch.

**Fix:** Add `Canceled` to the list.

---

### S4-039 [LOW] `build-and-test.yml:4` CI comment says `140+ unit tests`; actual count is 263

**File:** `.github/workflows/build-and-test.yml:4`
```yaml
# Validates every push and pull request: full solution build + 140+ unit tests.
```
Actual count verified: `263` tests in `AliHaFFMPEG.Core.Tests`. `README.md` correctly says `260+`.

**Fix:** Update CI comment to `260+ unit tests` to match README.

---

### S4-040 [LOW] CI (`build-and-test.yml`) does not run `AliHaFFMPEG.UiTests`

**File:** `.github/workflows/build-and-test.yml`  
**Evidence:** The workflow runs on `windows-latest` but only tests `AliHaFFMPEG.Core.Tests`. The 4 FlaUI click-through tests in `AliHaFFMPEG.UiTests` are never run in CI. `AGENTS.md` requires these for UI changes.

**Recommendation:** Add `dotnet test AliHaFFMPEG.UiTests -c Release --no-build` to CI when feasible. These tests require a live desktop session, so they may need a specific runner configuration (interactive/unattended Windows agent).

---

### S4-041 [LOW] `README.md` screenshots taken from pre-antislop-audit Debug build (commit `f240301`)

**Evidence:** The README notes:
> Screenshots were captured from a Debug build on a 150% display-scaled Windows 11 machine.

The `f240301` commit predates the antislop UI fixes at `15885b8`. Screenshots may not reflect the current font sizes, label colors, or layout from `DESIGN.md`.

**Recommendation:** Recapture screenshots from a Release build after antislop fixes, as `scripts/capture-screenshots.ps1` does.

---

## 10. Licensing

**MIT:** `LICENSE` is correctly MIT, `Copyright (c) 2026 Ali Hamidi`. Copyright year `2026` is consistent with `build-and-test.yml:3` and `release.yml:3`.

**GPL compliance:** `git ls-files` lists zero GPL binaries (`ffmpeg.exe`, `ffprobe.exe`, `*.dll`). NuGet dependencies are `xunit`, `Microsoft.NET.Test.Sdk`, and `FlaUI.UIA3` (all test-time only, MIT-compatible). No GPL contamination in tracked files.

**Note:** The app downloads a GPL `ffmpeg` build at runtime. `README.md` and `AboutForm` correctly disclose this.

---

## 11. Character Encoding Scan

**U+2014 em dashes:** 0 found in any tracked text file.  
**U+2013 en dashes:** 0 found in any tracked text file.  
**UTF-8 BOM (EF BB BF):** Found at byte offset 171 in `AliHaFFMPEG/publish commands.txt` (see S4-032). All other `.cs`/`.md`/`.yml`/`.json` files either have no BOM or have a leading BOM only on files where VS traditionally writes one (some `.cs` files, harmless for the C# compiler).

---

## 12. Summary Table

| ID | Severity | Category | Location | Description |
|---|---|---|---|---|
| S4-001 | HIGH | Culture/Locale | `CommandBuilder.cs:679+` | CRF/QP emitted without `InvariantCulture`; breaks ffmpeg on `fi-FI`/`sv-SE`/`ar-SA` |
| S4-002 | HIGH | Culture/Test | `BuiltInPresetsTests.cs:60` | `double.Parse` without `InvariantCulture`; throws on `fi-FI` |
| S4-003 | MEDIUM | Culture | `Downloader.cs`, `EncoderCatalog.cs`, etc. | `CA1310` -- `StartsWith`/`EndsWith` without `StringComparison.Ordinal` |
| S4-004 | LOW | Culture/UX | `MediaInfoReader.cs:262`, `MainForm.cs:1898` | Display vs input decimal separator asymmetry |
| S4-005 | HIGH | Cancellation | `Downloader.cs:326` | `OperationCanceledException` swallowed; cancellation ignored in ffmpeg download |
| S4-006 | HIGH | Security | `AppUpdater.cs:215`, `Downloader.cs:367` | `OperationCanceledException` swallowed; SHA256 silently skipped on cancel/failure |
| S4-007 | MEDIUM | Concurrency | `MainForm.cs:1827` | `_lastLogUiUpdate` read/written from threadpool without lock |
| S4-008 | MEDIUM | Concurrency | `MainForm.cs:1130` | `_totalDurationSeconds` mutation race during batch conversion |
| S4-009 | MEDIUM | UX/Reliability | `MainForm.cs:2076` | `settings.json` corruption silently swallowed and overwritten |
| S4-010 | LOW | Dead Code | `MainForm.cs:817` | `BuildSettingsLenient` outer catch never triggered |
| S4-011 | MEDIUM | Dead Code | `EncoderCatalog.cs:129` | `DetectAvailable(string)` -- 0 callers |
| S4-012 | MEDIUM | Dead Code | `MediaInfoReader.cs:25,38` | `GetDurationSeconds`, `GetDurationSecondsAsync` -- 0 callers |
| S4-013 | MEDIUM | Dead Code + Security | `ProcessRunner.cs:24,148` | Raw `Arguments` overloads -- dead and violate `ArgumentList` rule |
| S4-014 | MEDIUM | Dead Code | `Downloader.cs:163` | `FfmpegManager.GetVersion` -- 0 callers |
| S4-015 | LOW | Dead Code | `Downloader.cs:108` | `PreferredAssetSuffix` constant -- 0 references |
| S4-016 | LOW | Dead Code | `CommandBuilder.cs:18` | `AudioOnlyFormats` -- stale and unreachable fallback |
| S4-017 | LOW | Dead Code | `AboutForm.cs:23` | Constructor `ffmpegPath` parameter unused |
| S4-018 | LOW | Unslopping | `MainForm.cs:142` | `LoadAppIcon()` trivial wrapper; stale doc comment |
| S4-019 | LOW | Unslopping | `MainForm.cs:1123` | `UpdateMediaInfo(string)` 1-line forwarding wrapper |
| S4-020 | LOW | Security/Style | `AppUpdater.cs:290` | `TryStartApplier` uses `ProcessStartInfo.Arguments` not `ArgumentList` |
| S4-021 | MEDIUM | Duplicate Logic | Multiple files | `isAudioOnly/isGif/isCopyVideo` boolean derivations in 4 places |
| S4-022 | MEDIUM | Duplicate Logic | `UpdateChecker.cs:297`, `AppUpdater.cs:208`, `Downloader.cs` | `HttpClient` setup duplicated 4 times; `ResolveWindowsBuildAsync` skips slug validation |
| S4-023 | MEDIUM | Duplicate Logic | `MainForm.cs:424`, `Downloader.cs:38` | `WriteFileAtomically` pattern duplicated |
| S4-024 | LOW | Duplicate Logic | `MediaInfoReader.cs`, `UpdateChecker.cs` | `GetString`/`GetLong` JSON helpers duplicated |
| S4-025 | LOW | Duplicate Logic | `release.ps1`, `release.yml` | Release notes template in 3 places |
| S4-026 | LOW | Oversized | `MainForm.cs`, `CommandBuilder.cs` | 312-line and 274-line methods |
| S4-027 | LOW | Comments | `MainForm.cs:46` | Decorative field group label |
| S4-028 | LOW | Comments | `BuiltInPresets.cs:179` | Narrating comment; replace with constraint note |
| S4-029 | LOW | Comments | `AppIcon.cs:54` | Minor redundancy; acceptable |
| S4-030 | LOW | Comments | `AppUpdater.cs:318` | Acceptable brief swallow comment |
| S4-031 | LOW | Comments | `Program.cs` | Delete VS default doc comment on `Main` |
| S4-032 | HIGH | Build/Config | `publish commands.txt` | Stray mid-file BOM breaks `cmd.exe`; command out of sync |
| S4-033 | MEDIUM | Build/Config | `.sln.DotSettings.user`, `.csproj.user` | Per-user IDE files committed; missing from `.gitignore` |
| S4-034 | MEDIUM | Build/Config | All `.csproj` | `<Nullable>disable</Nullable>` everywhere; missing `<ImplicitUsings>` in UI project |
| S4-035 | LOW | Build/Config | Repo root | No `Directory.Build.props` or `.editorconfig` |
| S4-036 | INFO | Build/Config | `.vscode/launch.json` | Paths verified correct (`net10.0-windows`); no action needed |
| S4-037 | MEDIUM | Docs | `README.md:94` | Contradicts actual Remote mode script behavior on existing releases |
| S4-038 | LOW | Docs | `README.md:11` | Missing `Canceled` status in feature list |
| S4-039 | LOW | Docs | `build-and-test.yml:4` | `140+` unit tests comment; actual count is `263` |
| S4-040 | LOW | CI | `build-and-test.yml` | FlaUI UI tests not run in CI |
| S4-041 | LOW | Docs | `README.md` | Screenshots predate antislop UI fixes |

---

## 13. Limitations and Disclaimers

- Static analysis was run with `EnableNETAnalyzers=true` and both `latest-recommended` and `latest-all` levels. Results are from the build output, not an IDE session.
- Culture runtime probes were executed as inline PowerShell/C# snippets on this Windows machine; results for `fi-FI`, `sv-SE`, and `ar-SA` are based on direct `.NET` culture behavior verification.
- UI-visible behaviors were not live-executed; conclusions about `MainForm` are based on direct source inspection.
- Caller counts are based on `grep`-verified symbol search across all `.cs` files in the solution. No MCP graph queries were used for caller-count claims; all were confirmed with direct search.
- S4-007 (data race severity) is marked MEDIUM because the field is a `DateTime` (8 bytes, non-atomic on 32-bit), but the practical impact is a cosmetic extra UI update at worst. Treat as MEDIUM-LOW.
- This report uses no U+2014 (em dash) or U+2013 (en dash) characters per `AGENTS.md` R-02 (verified with PowerShell byte scan after writing).
