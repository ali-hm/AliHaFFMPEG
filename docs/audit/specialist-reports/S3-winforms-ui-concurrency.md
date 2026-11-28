# S3 Specialist Report: WinForms UI, State Machine & Concurrency

**Audit scope:** AliHaFFMPEG at git commit `15885b83bc28a8669df40d1ecb23b071a6c0c068`  
**Specialist:** S3 (Software Architecture, State Machine, Async/Multithreading, WinForms Desktop UI/UX & Accessibility)  
**Date:** 2026-11-28  
**Mode:** Read-only (Tier 3 Auditor)

---

## 1. Files Examined

| File | Lines |
|------|-------|
| `AliHaFFMPEG/Program.cs` | 23 |
| `AliHaFFMPEG/AppIcon.cs` | 58 |
| `AliHaFFMPEG/ConversionItem.cs` | 21 |
| `AliHaFFMPEG/MainForm.cs` | 2163 |
| `AliHaFFMPEG/MainForm.Designer.cs` | 1148 |
| `AliHaFFMPEG/MainForm.resx` | (binary resource, no code) |
| `AliHaFFMPEG/AboutForm.cs` | 447 |
| `AliHaFFMPEG/AboutForm.Designer.cs` | 226 |
| `AliHaFFMPEG/PresetBrowserForm.cs` | 69 |
| `AliHaFFMPEG/PresetBrowserForm.Designer.cs` | 112 |
| `AliHaFFMPEG/PresetNameForm.cs` | 27 |
| `AliHaFFMPEG/PresetNameForm.Designer.cs` | 107 |
| `AliHaFFMPEG/PresetNameForm.resx` | (binary resource, no code) |
| `DESIGN.md` | design reference |
| `AGENTS.md` | repo rules |
| `AliHaFFMPEG/AliHaFFMPEG.csproj` | 32 |
| `AliHaFFMPEG.Core/ProcessRunner.cs` | 177 |

Collaborators read in full: `CommandBuilder.cs`, `MediaInfoReader.cs`, `EncoderCatalog.cs`, `AppUpdater.cs`, `UpdateChecker.cs`, `FfmpegLocator.cs`, `MyPreset.cs`, `BuiltInPresets.cs`, `CompatibilityChecker.cs`, `ContainerCatalog.cs`, `Downloader.cs`, `FfmpegArgValidator.cs`, `ProgressParser.cs`, `TimeParser.cs`, `ConversionSettings.cs`.

---

## 2. State Machine & UI Traces Performed

- Full startup sequence: `MainForm_Load` -> missing ffmpeg path -> `ShowAboutDialog` -> resume -> `LoadPresets` -> `LoadUiSettings` -> `RefreshEncodersAsync` (async background) -> `CheckForUpdatesSilentlyAsync` (async background).
- Async encoder probe: `RefreshEncodersAsync` -> `EncoderCatalog.DetectAvailableAsync` -> `ApplyCodecAndContainerLists` (Stage 1) -> `EncoderCatalog.ProbeWorkingHardwareEncodersAsync` -> `ApplyCodecAndContainerLists` (Stage 2) -> `BuildParams`.
- Conversion state machine: `btnConvert_Click` -> `CollectItemsToConvert` -> `ConfirmOverwrites` -> `SetConvertingUiState(true)` -> for-loop `RunTwoPassAsync` / `RunFfmpegAsync` -> `RequestStop` path -> `SetConvertingUiState(false)` -> shutdown/notify branch.
- Cross-thread data flow: `Process_ProgressDataReceived` / `Process_LogDataReceived` -> `InvokeAction(UpdateProgressUi)` / `InvokeAction(UpdateLogUi)` -> `BeginInvoke`.
- Form closing: `MainForm_FormClosing` -> `SaveUiSettings` -> `RequestStop(waitForExitSync:true)` -> `_formCts.Cancel`.
- `AboutForm.OnLoad` -> `RefreshFfmpegInfoAsync` + `CheckForUpdatesAsync(silent:true)` concurrent tasks; `btnInstallUpdate_Click` -> `Application.Exit()`; `btnDownloadFfmpeg_Click` -> `DownloadAndInstallAsync` -> `_onToolsChanged?.Invoke()`.
- `PresetNameForm`: `btnOK.DialogResult = OK` unconditional path; `MarkQuickPresetDirty`; `RebindPresets`; `btnDeletePreset_Click` -> `savedPresets.Remove`.
- Contrast audit via `python C:\Users\ali.BEHSAD\.agents\skills\antislop-human\contrast-check.py`.

---

## 3. Findings

### S3-001 | Critical | `MainForm_FormClosing` saves blank settings and `MainForm_Load` crashes with `ObjectDisposedException` when ffmpeg is missing and update installs

**File:** `AboutForm.cs:311`, `MainForm.cs:110-140`, `MainForm.cs:150`, `MainForm.cs:2103-2105`

**Root cause:** `MainForm_Load` (line 73) runs `ShowAboutDialog()` (line 110) BEFORE `LoadPresets()` (line 125) and `LoadUiSettings()` (line 126). `ShowAboutDialog` is modal; if the user clicks `Download and install` inside `AboutForm`, `btnInstallUpdate_Click` calls `Application.Exit()` (line 311). This triggers `MainForm_FormClosing` (line 2103), which calls `SaveUiSettings()` (line 2105) while `txtDestFolder`, `chkShutdown`, `chkNotify`, and `_updateRepository` still hold constructor defaults (empty string, `false`, `false`, `null`). Persisted `settings.json` is overwritten with blank defaults.

Furthermore, `Application.Exit()` closes and disposes `MainForm` (disposing `_formCts` in `MainForm.Designer.cs:13`) while `MainForm_Load` is still suspended at `ShowAboutDialog()`. When `ShowAboutDialog` returns, `MainForm_Load` resumes on a disposed form and calls `_ = RefreshEncodersAsync()` (line 139). Line 150 synchronously executes `CancellationTokenSource.CreateLinkedTokenSource(_formCts.Token)` before the first `await`, throwing `ObjectDisposedException` directly out of `MainForm_Load`.

**Reproduction:** Launch with no `ffmpeg.exe` present and an existing `settings.json`. Answer "Yes" to download prompt. In `AboutForm`, click "Download and install" when an app update is available. Observe `settings.json` is overwritten with empty defaults and `MainForm_Load` throws `ObjectDisposedException` on `_formCts.Token`.

**Proposed fix:** Load `LoadPresets()` and `LoadUiSettings()` before showing the missing-ffmpeg prompt / `ShowAboutDialog()`. Guard `SaveUiSettings()` with a `_uiSettingsLoaded` flag and avoid saving when `IsDisposed || Disposing`. Guard post-dialog startup steps in `MainForm_Load` (`if (IsDisposed || Disposing) return;`).

**Regression risk:** Low; targeted to startup ordering and disposal guards.

---

### S3-002 | High | `RefreshEncodersAsync` clobbers user selections during active conversion and `CapturePreset` drops pending codecs

**File:** `MainForm.cs:184-196`, `MainForm.cs:199-274`, `MainForm.cs:534-535`

**Root cause:** The final `ApplyCodecAndContainerLists` (line 184) and `BuildParams()` (line 196) calls execute unconditionally after hardware encoder probing completes, with no `if (converting) return;` guard. If conversion starts while hardware probing is still in flight, Stage 2 rebuilds `cmbVideoCodec` and `cmbOutputFormat`, calling `UpdateControlStates()` and overwriting `txtCommandLine.Text` mid-conversion. Separately, `ApplyCodecAndContainerLists` reads `_pendingVideoCodec` (line 202), so if user switches `cmbOutputFormat` to an audio-only format while probing runs, Stage 2 can restore an incompatible `_pendingVideoCodec` or fail unexpectedly. Conversely, `CapturePreset()` (lines 534-535) reads `ComboValue(cmbVideoCodec)` and ignores `_pendingVideoCodec`/`_pendingAudioCodec`, saving `null` if the user clicks Save Preset before probing finishes.

**Reproduction:** Launch on a machine with slow hardware probing, pick an NVENC preset (or start conversion immediately), and wait for Stage 2 to finish. Observe `txtCommandLine.Text` and codec combos re-evaluated mid-conversion, or saving a pending-codec preset loses `VideoCodec`.

**Proposed fix:** Guard Stage 1/2 UI updates in `RefreshEncodersAsync` when `converting || IsDisposed || Disposing`, clear `_pendingVideoCodec` when switching to audio-only/GIF formats, and fall back to `_pendingVideoCodec ?? ComboValue(cmbVideoCodec)` in `CapturePreset()`.

**Regression risk:** Medium; touches codec list refresh and preset capture logic.

---

### S3-003 | High | `CollectItemsToConvert` queue-count boundary: single-file re-convert silently re-adds

**File:** `MainForm.cs:1573-1616`

**Root cause:** `CollectItemsToConvert` (line 1591) checks `if (alreadyInQueue && _queue.Count > 1)` to show "All queued files are already converted." A single-file queue where `_queue.Count == 1` falls through this check to `AddToQueue(txtFilePath.Text)` (line 1601), duplicating the file in the queue with status `Pending` and re-converting it. The original `Done` item remains in `lstQueue`, creating a stale duplicate row that is never cleaned up.

**Reproduction:** Select one file, convert it (Done). Click Convert again. File is added again as a second Pending row; a second conversion begins. After finishing, `lstQueue` has two rows for the same file.

**Proposed fix:** Change condition to `if (alreadyInQueue && _queue.Count >= 1)` or, more directly, `if (alreadyInQueue && allAreDone)` where `allAreDone` checks that all items in the queue have status `Done` or `Canceled`.

**Regression risk:** Medium; changes queue entry logic.

---

### S3-004 | High | `btnConvert_Click` uses `_formCts` for ffprobe during conversion; `Stop` doesn't cancel in-flight probe

**File:** `MainForm.cs:1346-1352`

**Root cause:** The in-loop ffprobe call at line 1348 uses `_formCts.Token` (the form-lifetime token), not a conversion-scoped CTS. `RequestStop` (line 1750) only signals `_runStopSignal` and sets `canceled = true`. It does NOT cancel `_formCts`. Therefore pressing `Stop` while ffprobe is running (e.g., for the second file in a batch) has no effect until ffprobe naturally times out (up to 8 seconds default in `MediaInfoReader`). The form appears frozen in "Stop" state during this window.

**Reproduction:** Batch-queue two large files. Click Convert. Immediately click Stop after the first file finishes and the second file's ffprobe starts. Observe ~8 second hang before the Stop takes effect.

**Proposed fix:** Create a `CancellationTokenSource _conversionCts` derived from `_formCts` at the start of `btnConvert_Click`, use it for the ffprobe call, and cancel it in `RequestStop`.

**Regression risk:** Medium; requires new CTS scope around conversion loop.

---

### S3-005 | High | `chkShutdown` remains interactive during conversion; mid-conversion check bypasses confirmation

**File:** `MainForm.cs:915-930`, `MainForm.Designer.cs:859`

**Root cause:** `SetConvertingUiState(bool isConverting)` (line 915) explicitly disables `tabSettings`, `txtFilePath`, `btnSelectFile`, `txtDestFolder`, `btnSelectDestFolder`, `btnAddFiles`, `btnClearQueue`, `btnRemoveSelected`, `btnRetryFailed`, but NOT `chkShutdown` (TabIndex 14, `tabFiles`) or `chkNotify` (TabIndex 15). Both are on `tabFiles` which remains enabled. If the user checks `chkShutdown` AFTER clicking Convert (without having been asked the confirmation in `btnConvert_Click`'s pre-conversion block), conversion completes and `shutdown /s /t 60` is started without warning. The pre-conversion confirmation dialog (`"Are you sure you want to shut down the PC..."`) is shown only if `chkShutdown.Checked` before clicking Convert.

**Reproduction:** Start a long conversion with `chkShutdown` unchecked. Mid-conversion, check `chkShutdown`. When conversion completes, the PC begins shutting down without having shown the pre-convert confirmation dialog.

**Proposed fix:** Disable `chkShutdown` and `chkNotify` in `SetConvertingUiState(true)`. Re-enable in `SetConvertingUiState(false)`.

**Regression risk:** Low; straightforward enable/disable.

---

### S3-006 | High | `DragDropEffects.Copy` shown while converting; dropped files silently discarded

**File:** `MainForm.cs:961-979`

**Root cause:** `MainForm_DragEnter` (line 961) always returns `DragDropEffects.Copy` without checking `converting`. `MainForm_DragDrop` (line 969) silently returns when `converting == true`. The user sees the green copy cursor and drops files; the files are silently lost with no feedback, violating UX expectations.

**Reproduction:** Start a conversion, drag a file over the form. The cursor shows Copy effect. Release. No file is added, no message shown.

**Proposed fix:** In `MainForm_DragEnter`, check `if (converting) { e.Effect = DragDropEffects.None; return; }`.

**Regression risk:** Low.

---

### S3-007 | High | `UpdateProgressUi` runs after final status label is set; stale progress overwrites completion text

**File:** `MainForm.cs:1821-1848`, `MainForm.cs:1869-1905`, `MainForm.cs:1481-1485`

**Root cause:** `Process_ProgressDataReceived` posts `InvokeAction(UpdateProgressUi)` via `BeginInvoke` on the UI thread. After `RunFfmpegAsync` returns, `converting = false` is set (line 1481) and `lblProgress.Text = $"{done}/{items.Count} converted...";` (line 1479) is set. Any `UpdateProgressUi` calls that were queued before the process exit but not yet executed by the message loop will execute AFTER this final status assignment, overwriting the final label. This is especially likely when a MessageBox is shown (which pumps the message loop), allowing queued `BeginInvoke` delegates to execute.

**Reproduction:** Convert a file. If a notification MessageBox appears post-conversion, observe `lblProgress.Text` briefly shows stale percent/ETA from the queue, then maybe restores. Race depends on timing.

**Proposed fix:** Add `if (!converting) return;` at the top of `UpdateProgressUi`. Alternatively, capture a conversion-scoped sequence number and discard stale updates.

**Regression risk:** Low.

---

### S3-008 | Medium | `txtLog.Text = tail` every update resets scroll and selection

**File:** `MainForm.cs:1861`

**Root cause:** `UpdateLogUi` (line 1850) sets `txtLog.Text = tail` unconditionally. Assigning `Text` on `RichTextBox` resets the caret to position 0, destroys any user text selection, and scrolls the view to the top. During active conversion this fires up to once per 200 ms (based on caller frequency in `Process_LogDataReceived`). Users cannot read or select log text while conversion is running.

**Proposed fix:** Append only new lines rather than replacing the entire text. Track an offset into `_errorTail` and append new content with `txtLog.AppendText(newPart)` or use `txtLog.Select(txtLog.TextLength, 0); txtLog.ScrollToCaret()` after assignment.

**Regression risk:** Low; display-only change.

---

### S3-009 | Medium | `WriteLogFile` uses 1-second timestamp; same-second same-name files overwrite each other

**File:** `MainForm.cs:1906-1953`

**Root cause:** Log file name format is `yyyy-MM-dd_HH-mm-ss_{safeName}.log` (line 1920). Two queue items with the same input filename (from different directories) completing in the same second produce identical log paths; the second item's log silently overwrites the first. This can occur in batch conversions of large queues.

**Proposed fix:** Add a monotonic queue-item counter or use a GUID suffix: `{stamp}_{safeName}_{Guid.NewGuid():N}.log` or `{stamp}_{i:D3}_{safeName}.log`.

**Regression risk:** Low.

---

### S3-010 | Medium | `RequestStop` does not re-disable `btnConvert` during 5-second graceful-exit window

**File:** `MainForm.cs:1750-1788`

**Root cause:** `RequestStop` (line 1750) sets `canceled = true` and calls `_runStopSignal?.TrySetResult(true)`, then returns. The calling path in `btnConvert_Click` awaits `RunFfmpegAsync`, which then awaits up to 5 seconds for ffmpeg to respond to `q`, then up to 3 seconds for Kill, then 2 seconds for pipe drain. During those up to 10 seconds, `btnConvert` remains labeled "Stop" and further clicks silently succeed on `_runStopSignal?.TrySetResult(true)` (already set) with no feedback.

**Proposed fix:** Set `btnConvert.Enabled = false` inside `RequestStop` and re-enable in the `finally` block of `btnConvert_Click`.

**Regression risk:** Low.

---

### S3-011 | Medium | Corrupt `presets.json` or `settings.json` silently swallowed and overwritten; `FormClosing` saves even when exit is canceled

**File:** `MainForm.cs:381-409`, `MainForm.cs:2048-2118`

**Root cause:** `LoadUiSettings` (line 2048) and `LoadPresets` (line 381) catch exceptions silently. `SaveUiSettings` (line 2082) runs at line 2105 of `MainForm_FormClosing` BEFORE checking `if (converting)` and `e.Cancel = true` (line 2114). Consequently: (1) if `settings.json` was corrupt on load, closing the app silently overwrites it with defaults without preserving a `.bak` copy or notifying the user; (2) clicking window Close during conversion and then clicking "No" in `Confirm Exit` saves settings prematurely even though close was aborted; (3) `SaveUiSettings` unconditionally persists `UpdateRepository` (line 2091) even when uncustomized, and saves invalid/non-existent `DestFolder` strings.

**Proposed fix:** Move `SaveUiSettings()` after the `e.Cancel` check in `MainForm_FormClosing`, back up malformed JSON before overwriting (or skip saving on load failure), and persist `UpdateRepository` only when overridden (`_updateRepository != null`).

**Regression risk:** Low.

---

### S3-012 | Medium | Saved-preset label and selection drift across edits, deletions, and Quick Preset switches

**File:** `MainForm.cs:556-677`, `MainForm.cs:692-717`

**Root cause:** Three state-sync bugs affect preset selection and `lblPresetInfo`:
1. `MarkQuickPresetDirty` (line 692) resets `lblPresetInfo` to `"custom settings"` only when `cmbQuickPreset.SelectedIndex > 0`. Editing controls after loading a **Saved** preset (`cmbSavedPresets`) leaves `cmbQuickPreset.SelectedIndex == 0`, so `lblPresetInfo` stays `"Active preset: <name> (saved) -> ..."` even after settings diverge.
2. `btnDeletePreset_Click` (lines 607-610) calls `RebindPresets()` inside `_rebindingPresets = true`, which suppresses `cmbSavedPresets_SelectedIndexChanged` without updating `lblPresetInfo`, leaving `lblPresetInfo` displaying the deleted preset.
3. Selecting a Quick Preset (`cmbQuickPreset_SelectedIndexChanged`, line 630) or using `PresetBrowserForm` (`btnBrowsePresets_Click`, line 645) does not clear `cmbSavedPresets`, so a later `Save` pre-fills `PresetNameForm` with the unrelated previously selected saved preset name.

**Proposed fix:** Track active saved preset explicitly, clear `lblPresetInfo` in `SettingChanged` whenever user edits diverge from any active preset (quick or saved), update `lblPresetInfo` after `RebindPresets()` in `btnDeletePreset_Click`, and clear/sync `cmbSavedPresets` when applying a Quick Preset.

**Regression risk:** Low; UI state synchronization only.

---

### S3-013 | Medium | `RebindPresets(selectName)` throws `NullReferenceException` when `presets.json` has a `null` entry value

**File:** `MainForm.cs:393`, `MainForm.cs:451-457`

**Root cause:** `presets.json` deserializes as `Dictionary<string, MyPreset>` (line 393). If a manually edited or corrupt `presets.json` contains `"SomeKey": null`, `RebindPresets` populates `cmbSavedPresets.DataSource = savedPresets.Select(x => x.Value).ToList()` (line 451) with a `null` element. Calling `RebindPresets("NewPreset")` after saving then executes `items.FindIndex(p => p.PresetName == selectName)` (line 457), dereferencing `null` `p` and throwing `NullReferenceException`.

**Proposed fix:** Filter null values in `LoadPresets`: `savedPresets = loaded.Where(kv => kv.Value != null).ToDictionary(...)` and null-guard `p?.PresetName == selectName` in `RebindPresets`.

**Regression risk:** Low.

---

### S3-014 | Medium | `btnDeletePreset_Click` removes by `PresetName` key; case-sensitive dictionary mismatch silently fails

**File:** `MainForm.cs:31`, `MainForm.cs:577-586`, `MainForm.cs:607`

**Root cause:** `savedPresets` uses default ordinal case-sensitive equality (`new Dictionary<string, MyPreset>()` at line 31). `btnSavePreset_Click` checks `savedPresets.ContainsKey(newName)` (line 577), allowing `"MyPreset"` and `"mypreset"` to coexist as separate entries. In addition, if `presets.json` was edited so a dictionary key differs in case from `MyPreset.PresetName`, `btnDeletePreset_Click` calls `savedPresets.Remove(myPreset.PresetName)` (line 607), which returns `false` silently and resurrects the preset on restart.

**Proposed fix:** Initialize `savedPresets` with `StringComparer.OrdinalIgnoreCase` and remove by matching entry reference or normalized key.

**Regression risk:** Low.

---

### S3-015 | Medium | `AboutForm.CheckForUpdatesAsync(false)` returns immediately if `_checkingUpdate == true`; zero feedback

**File:** `AboutForm.cs:170-237`

**Root cause:** `CheckForUpdatesAsync(bool silent)` (line 170) returns immediately on `if (_checkingUpdate) return;` (line 172). When `OnLoad` launches the silent check (`_checkingUpdate = true`) and the user immediately clicks "Check for updates", `btnCheckUpdate_Click` silently returns while `lblStatus.Text` remains `"Ready."` and `btnCheckUpdate` stays enabled.

**Proposed fix:** Update `lblStatus.Text = "Checking for updates..."` if an update check is already running, or await/join the active check task and show its outcome for manual clicks.

**Regression risk:** Low.

---

### S3-016 | Medium | `AboutForm` cancellation swallows cancel in `ResolveWindowsBuildAsync`, leaves `_onToolsChanged` uninvoked, and hashes synchronously on UI thread

**File:** `AboutForm.cs:304`, `AboutForm.cs:376-408`, `Downloader.cs:309-330`, `Downloader.cs:370-383`

**Root cause:**
1. `FfmpegManager.ResolveWindowsBuildAsync` (`Downloader.cs:312-329`) uses a bare `catch { return null; }`, catching `OperationCanceledException` when `AboutForm` closes mid-lookup. `DownloadAndInstallAsync` (`Downloader.cs:341-353`) then ignores cancellation and starts `Downloader.DownloadFileAsync` to `FallbackWindowsBuildUrl` before the canceled token fails inside `Downloader`.
2. `InstallFromArchive` (`Downloader.cs:370, 383`) has no `CancellationToken`; if the user closes `AboutForm` during extraction, `OnFormClosing` cancels `_cts` and `ShowAboutDialog` disposes `AboutForm`, so `_onToolsChanged?.Invoke()` (`AboutForm.cs:386`) never runs and `MainForm` stays unaware of the newly installed `ffmpeg.exe`.
3. `btnInstallUpdate_Click` calls `AppUpdater.VerifyDownloadedFile(target, _update)` synchronously on the UI thread (`AboutForm.cs:304`), freezing the window while hashing large release zips/installers.

**Proposed fix:** Rethrow `OperationCanceledException` in `ResolveWindowsBuildAsync`, run `VerifyDownloadedFile` via `Task.Run`, and pass installation changes back via `FfmpegLocator.FindTool` check after `ShowAboutDialog()` closes in `MainForm`.

**Regression risk:** Low.

---

### S3-017 | Medium | `AddFilesToQueue` sets `txtFilePath` to oldest queue item; batch mutates `_totalDurationSeconds` unlocked

**File:** `MainForm.cs:1023-1026`, `MainForm.cs:1352`, `MainForm.cs:1875`

**Root cause:**
1. When `txtFilePath.Text` is empty or points to a missing file, `AddFilesToQueue` sets `txtFilePath.Text = _queue[0].InputPath` (line 1024). If `_queue` already contains completed/failed items, `_queue[0]` is an old item rather than the newly added file.
2. In `btnConvert_Click`, `_totalDurationSeconds = item.TotalSeconds;` (line 1352) writes `_totalDurationSeconds` without `_progressLock` while `UpdateProgressUi` reads `_totalDurationSeconds` inside `lock (_progressLock)` (line 1875), leaves `_sourceAudioBitrateKbps` out of sync with the batch item, and never restores `_totalDurationSeconds` for `txtFilePath.Text` after the batch ends.

**Proposed fix:** Assign `txtFilePath.Text` to the first newly added item; update `_totalDurationSeconds` inside `lock (_progressLock)` during conversion and restore single-file probe state (or re-trigger `UpdateMediaInfo`) once conversion completes.

**Regression risk:** Low.

---

### S3-018 | Medium | `btnConvert_Click` misreports canceled runs, misformats two-pass validation errors, and un-debounced `txtFilePath_TextChanged` blocks UI on UNC paths

**File:** `MainForm.cs:718-722`, `MainForm.cs:1417-1466`, `MainForm.cs:1508-1515`, `MainForm.cs:1544-1548`

**Root cause:**
1. When single-file conversion is stopped by the user (`canceled == true`), `btnConvert_Click` sets `lblProgress.Text = "0/1 converted."` (line 1465) with no cancellation wording, and if `chkNotify.Checked`, displays `"All conversions finished (0 converted)."` (line 1513). Also `progressBar1.Value = 100` (line 1468) is skipped when `_totalDurationSeconds` is null (`ffprobe.exe` absent).
2. `RunTwoPassAsync` catches `ArgumentException` (line 1544), sets `item.Error = ex.Message`, and returns `-1`, causing `btnConvert_Click` (line 1419) to display `"ffmpeg exited with code -1"` (with `ex.Message` only in detail) and write a `.log` file even though `ffmpeg` never launched, inconsistent with single-pass validation handling at lines 1383-1391.
3. `txtFilePath_TextChanged` (line 718) synchronously invokes `File.Exists` on the UI thread for every keystroke (blocking up to tens of seconds on unreachable UNC paths) and spawns `ffprobe` on every character without debounce.

**Proposed fix:** Show explicit `"Canceled"` status in `lblProgress` and `chkNotify` summaries; propagate validation failure distinctly from `RunTwoPassAsync`; debounce `txtFilePath_TextChanged` and move `File.Exists` off the UI thread or gate on valid path format / debounce timer.

**Regression risk:** Low.

---

### S3-019 | Medium | `PresetNameForm` uses legacy `AutoScaleDimensions(6F, 13F)` and closes before validating empty names

**File:** `PresetNameForm.Designer.cs:59`, `PresetNameForm.Designer.cs:81`

**Root cause:**
1. `AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F)` (line 81) is the legacy 8.25pt metric instead of `(7F, 15F)` (Segoe UI 9pt used by `MainForm`, `AboutForm`, and `PresetBrowserForm`). At 100% DPI WinForms scales `PresetNameForm` up by `~1.17x x 1.15x`, and at 150% DPI by `~1.75x`.
2. `btnOK.DialogResult = DialogResult.OK` (line 59) closes the modal immediately on Enter or click even when `txtPresetName.Text` is blank/whitespace, forcing `MainForm.btnSavePreset_Click` (lines 571-575) to reject it with a secondary `MessageBox` and discard the dialog.

**Proposed fix:** Update `AutoScaleDimensions` to `new SizeF(7F, 15F)` (and resize `txtPresetName`/`btnOK` heights to `23` to match `MainForm`), and validate non-whitespace input inside `PresetNameForm` before setting `DialogResult = DialogResult.OK`.

**Regression risk:** Low; dialog layout and validation only.

---

### S3-020 | Low | `Program.cs` uses `HighDpiMode.SystemAware` and registers no global exception handlers

**File:** `Program.cs:17-20`

**Root cause 1 (DPI):** `Application.SetHighDpiMode(HighDpiMode.SystemAware)` (line 17) bitmap-scales windows on secondary monitors with different DPI scaling factors. `PerMonitorV2` avoids blurriness on mixed-DPI setups, though switching requires verifying `StackAboutContent` and column widths.

**Root cause 2 (exceptions):** `Program.Main` (lines 15-21) registers no `Application.ThreadException`, `AppDomain.CurrentDomain.UnhandledException`, or `TaskScheduler.UnobservedTaskException` handlers despite multiple `async void` handlers (`btnConvert_Click`, `btnInstallUpdate_Click`, `btnDownloadFfmpeg_Click`, `UpdateMediaInfoAsync`, `CheckForUpdatesSilentlyAsync`, `RefreshFfmpegInfoAsync`).

**Proposed fix:** Register `Application.ThreadException` and `TaskScheduler.UnobservedTaskException` before `Application.Run`. Evaluate `HighDpiMode.PerMonitorV2` after DPI-scaling dynamic layouts.

**Regression risk:** Low for exception handlers; Medium for DPI mode change.

---

### S3-021 | Low | `lblMediaInfo` uses `AccessibleDescription` instead of `AccessibleName`

**File:** `MainForm.Designer.cs:332`

**Root cause:** `lblMediaInfo.AccessibleDescription = "Selected media info"` is set, leaving `AccessibleName` null so screen readers announce the full dynamic media-info text as the primary name.

**Proposed fix:** Set `lblMediaInfo.AccessibleName = "Media info"` while keeping `AccessibleDescription` as supplementary context.

**Regression risk:** None.

---

### S3-022 | Low | `AboutForm` links can overlap on long repository names, use hardcoded pixel gaps, and violate WCAG 2.5.3 Label in Name

**File:** `AboutForm.Designer.cs:93-117`, `AboutForm.cs:64-93`, `AboutForm.cs:102-103`

**Root cause:**
1. `lnkGithub` sits at fixed `X = 322` (`AboutForm.Designer.cs:111`) while `lnkReleases` starts at `X = 22` with `AutoSize = true` (`AboutForm.Designer.cs:95, 97`) and no `MaximumSize`. A custom `UpdateRepository` longer than ~42 chars in `settings.json` extends `lnkReleases` past `X = 322` into `lnkGithub`.
2. `OnLoad` (`AboutForm.cs:102-103`) overwrites `lnkReleases.Text` and `lnkGithub.Text` with `"github.com/{_repository}/releases"` and `"github.com/{_repository}"`, while `AccessibleName` stays `"Releases on GitHub"` and `"Source code on GitHub"` (`AboutForm.Designer.cs:93, 107`), omitting the visible link text (WCAG 2.5.3 Label in Name).
3. `StackAboutContent` (`AboutForm.cs:64-93`) adds unscaled pixel gaps (`+ 6`, `+ 8`, `+ 10`, `+ 16`) instead of font/DPI-scaled spacing.

**Proposed fix:** Set `lnkReleases.MaximumSize = new Size(290, 0)` or stack vertically, update `AccessibleName` dynamically to include the visible URL text, and scale `StackAboutContent` gaps via `DeviceDpi / 96f` (or `TableLayoutPanel`).

**Regression risk:** Low.

---

### S3-023 | Low | `lblQueueEmpty` Z-order over `lstQueue` steals focus and does not stay vertically centered when maximized

**File:** `MainForm.Designer.cs:307-319`, `MainForm.Designer.cs:885-886`

**Root cause:** `lblQueueEmpty` (`TabStop = false`, `Anchor = Top|Left|Right`) sits in front of `lstQueue` in `tabFiles` Z-order (added at line 885 before `lstQueue` at line 886). Clicking the empty queue surface targets `lblQueueEmpty` without focusing `lstQueue`, and maximizing the window stretches `lstQueue` (`Anchor = Top|Bottom|Left|Right`) downward while `lblQueueEmpty` stays pinned near `Y = 146`.

**Proposed fix:** Forward `lblQueueEmpty.Click` to `lstQueue.Focus()` and re-center `lblQueueEmpty` vertically inside `lstQueue.ClientRectangle` on `Resize`.

**Regression risk:** Low.

---

### S3-024 | Low | `lstQueue` column widths do not scale with DPI or resize; `PresetBrowserForm` lacks item tooltips

**File:** `MainForm.Designer.cs:843-855`, `PresetBrowserForm.Designer.cs:29-56`

**Root cause:** `colFile.Width = 740` and `colStatus.Width = 160` (`MainForm.Designer.cs:847-855`) are unscaled pixel values; `AutoScaleMode.Font` does not resize `ColumnHeader.Width`, leaving empty space at 150% DPI or when maximized, and truncating `"Failed: ..."` status details at `160px`. In `PresetBrowserForm.Designer.cs`, `lvPresets` omits `ShowItemToolTips = true` (unlike `lstQueue`), truncating long `"What it does"` preset descriptions at fixed `colDetails.Width = 540` with no tooltip fallback.

**Proposed fix:** Scale/resize `lstQueue` columns dynamically in `OnResize` / `DpiChangedAfterParent`, and enable `lvPresets.ShowItemToolTips = true` (setting `item.ToolTipText` in `PresetBrowserForm.OnLoad`).

**Regression risk:** Low.

---

### S3-025 | Low | Layout polish: Designer `tabFiles`/`tabSettings` height mismatch, fixed-height info boxes, `lblProgress` unclipped, `label12` offset, and dead horizontal gap

**File:** `MainForm.Designer.cs:206`, `MainForm.Designer.cs:324-370`, `MainForm.Designer.cs:634-715`, `MainForm.Designer.cs:765-773`, `MainForm.Designer.cs:953-1035`

**Root cause:**
1. `tabFiles`, `tabSettings`, and `tabCommand` declare Designer `Size(956, 482)` inside `tabs.Size(964, 544)`, causing a `+34px` vertical stretch at runtime.
2. `lblPresetInfo` (line 765), `lblHwHint` (line 340), and `lblCodecInfo` (line 350) are fixed `Size(924, 42)` (`AutoSize = false`), silently clipping a 3rd wrapped line if multiple hardware encoders or long descriptions wrap.
3. `lblProgress` (`AutoSize = true`, line 324) has no `MaximumSize`, allowing long filenames in `"File 1/5: <long name>"` to clip past the right edge of `tabFiles`.
4. `label12` ("Dest Folder") is at `X = 30` (line 206) vs `X = 16` for `label9` and `labelQueue`; `txtFilePath`/`txtDestFolder` (`Size(270, 23)`) + browse buttons (`X = 396..439`) leave a `261px` horizontal gap before `btnAddFiles` (`X = 700`).
5. `btnSelectFile` uses the stale Designer `ofd.Filter` (`MainForm.Designer.cs:973`, missing `.opus`/`.ogv`/`.m2ts`/`.mts`) instead of `BuildMediaFilter()` (`MainForm.cs:294`), and `MainForm` applies its icon late in `MainForm_Load` (`MainForm.cs:137`) instead of `AppIcon.Apply(this)` in the constructor like the other three forms.

**Proposed fix:** Align `label12.X = 16`, widen `txtFilePath`/`txtDestFolder` or reposition `btnAddFiles`, give `lblProgress` an anchor/MaxWidth, use `TableLayoutPanel` or dynamic sizing for `tabSettings` info labels, share `BuildMediaFilter()` in `btnSelectFile`, and apply `AppIcon.Apply(this)` in `MainForm()`.

**Regression risk:** Low.

---

### S3-026 | Low | `btnAbout` is hidden on `Files & Queue` and `Command & Log` tabs

**File:** `MainForm.Designer.cs:1014-1026`, `MainForm.Designer.cs:373-380`

**Root cause:** `btnAbout` (`TabIndex = 51`) sits only inside `tabSettings.Controls`, reducing discoverability for users checking ffmpeg status or updates from `tabFiles` or `tabCommand`.

**Proposed fix:** Place an About/Help button or status link in a persistent form-level header/footer outside the `TabControl`, or mirror quick access across tabs.

**Regression risk:** Low; layout change.

---

### S3-027 | Low | No `&` mnemonic shortcuts on interactive labels or buttons; no UIA live-region notifications for status labels

**File:** `MainForm.Designer.cs`, `AboutForm.Designer.cs`, `PresetBrowserForm.Designer.cs`, `PresetNameForm.Designer.cs`

**Root cause:** None of the interactive labels or buttons across the 4 forms define `&` keyboard mnemonics (for example `&Convert`, `&Save`, `&Delete`, `&Video Codec`), limiting `Alt+<key>` keyboard navigation. In addition, dynamic status labels (`lblProgress`, `lblWarnings`, `lblMediaInfo`, `AboutForm.lblStatus`) are standard passive `Label` controls with no UIA `LiveSetting` announcement or `AccessibleRole` hint, so screen reader users do not receive spoken updates when conversion progress or validation warnings appear.

**Proposed fix:** Add non-conflicting `&` mnemonics paired with sequential `TabIndex` values, and add UIA live-region notifications (`AutomationProperties.LiveSetting` / `UiaRaiseAutomationEvent` or `AccessibleObject`) for progress and warning banners.

**Regression risk:** None for mnemonics; Low for accessible notifications.

---

### S3-028 | Low | `ProcessRunner` pipe-drain timeout can race `StringBuilder`, and sync overloads block via `.GetAwaiter().GetResult()`

**File:** `AliHaFFMPEG.Core/ProcessRunner.cs:78-87`, `AliHaFFMPEG.Core/ProcessRunner.cs:114-126`, `AliHaFFMPEG.Core/ProcessRunner.cs:151-174`

**Root cause:**
1. After `Task.WhenAny(Task.WhenAll(stdoutDone.Task, stderrDone.Task), Task.Delay(2000))` times out (lines 114 and 122), if a descendant still holds pipe handles open, `OutputDataReceived`/`ErrorDataReceived` callbacks continue mutating `stdout`/`stderr` `StringBuilder` instances concurrently while `stdout.ToString()` / `stderr.ToString()` executes (lines 116-117, 126), which is not thread-safe.
2. Synchronous overloads `CaptureStdout(string, string, int)` and `CaptureStdout(string, IEnumerable<string>, int)` (lines 151, 164) call `CaptureAsync(...).GetAwaiter().GetResult()`. Calling them from the WinForms UI thread risks thread-pool starvation or synchronization context deadlocks if future code inside `CaptureCoreAsync` loses `ConfigureAwait(false)`.

**Proposed fix:** Guard `stdout` and `stderr` `StringBuilder` reads/writes with per-stream locks (or call `CancelOutputRead`/`CancelErrorRead` before `ToString()`), and avoid calling the synchronous `CaptureStdout` wrappers from the UI thread.

**Regression risk:** Low.

---

## 4. Contrast Verification

All audits executed with `python C:\Users\ali.BEHSAD\.agents\skills\antislop-human\contrast-check.py`.

### Default Windows light theme (`SystemColors.Control = #F0F0F0`, `SystemColors.Window = #FFFFFF`)

| Foreground | Background | Ratio | WCAG AA Normal (4.5:1) | WCAG AA Large (3:1) |
|---|---|---|---|---|
| `#333333` (`lblCodecInfo`) | `#F0F0F0` | 11.09:1 | PASS | PASS |
| `#555555` (`lblHint`, `lblFfmpeg`, `lblHwHint`) | `#F0F0F0` | 6.54:1 | PASS | PASS |
| `#005A9E` (`lblPresetInfo`, `AboutForm` links) | `#F0F0F0` | 6.23:1 | PASS | PASS |
| `#B22222` / `Firebrick` (`lblWarnings`) | `#F0F0F0` | 5.86:1 | PASS | PASS |
| `#000000` (`txtCommandLine`, `txtLog` ReadOnly) | `#F0F0F0` | 18.43:1 | PASS | PASS |
| `#555555` (`lblQueueEmpty`) | `#FFFFFF` | 7.46:1 | PASS | PASS |
| `#005A9E` (Link / accent on white) | `#FFFFFF` | 7.10:1 | PASS | PASS |
| `#146C2E` (Done status) | `#FFFFFF` | 6.53:1 | PASS | PASS |
| `#944C00` (Converting status) | `#FFFFFF` | 6.38:1 | PASS | PASS |
| `#B22222` / `Firebrick` (Failed status) | `#FFFFFF` | 6.68:1 | PASS | PASS |
| `#696969` / `DimGray` (Canceled status) | `#FFFFFF` | 5.49:1 | PASS | PASS |

**All 11 default light-theme pairs PASS WCAG AA.**

### Windows High Contrast Black theme (`#000000` background override)

| Foreground | Background (forced) | Ratio | WCAG AA Normal (4.5:1) | WCAG AA Large (3:1) |
|---|---|---|---|---|
| `#333333` | `#000000` | 1.66:1 | FAIL | FAIL |
| `#555555` | `#000000` | 2.82:1 | FAIL | FAIL |
| `#005A9E` | `#000000` | 2.96:1 | FAIL | FAIL |
| `#B22222` / `Firebrick` | `#000000` | 3.14:1 | FAIL | PASS |
| `#146C2E` | `#000000` | 3.21:1 | FAIL | PASS |
| `#944C00` | `#000000` | 3.29:1 | FAIL | PASS |
| `#696969` / `DimGray` | `#000000` | 3.83:1 | FAIL | PASS |

**All 7 hardcoded foreground colors FAIL WCAG AA (4.5:1) normal text under High Contrast Black** (`#333333`, `#555555`, `#005A9E` also fail 3.0:1 large text). Under High Contrast mode, hardcoded RGB `ForeColor` values override the system theme foreground while Windows switches surface `BackColor` to black.

**Proposed fix (global):** Check `SystemInformation.HighContrast` (and listen to `SystemEvents.UserPreferenceChanged`) or use `SystemColors` (`SystemColors.ControlText`, `SystemColors.GrayText`, `SystemColors.HotTrack`) when `SystemInformation.HighContrast` is active.

---

## 5. Missing UI / Concurrency Tests and Unverified Assumptions

### Missing tests

The existing `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs` covers 4 FlaUI scenarios (happy-path UI launch, single convert, UIA names, Escape close). The following concurrency and state-machine scenarios have no automated coverage:

1. Startup with missing ffmpeg -> `AboutForm` modal opened before `LoadUiSettings` -> settings not clobbered and no `_formCts` `ObjectDisposedException` (S3-001).
2. Stop during ffprobe in multi-file batch -> up to 8-second hang confirmed (S3-004).
3. Mid-conversion `chkShutdown` toggle -> shutdown triggered without confirmation (S3-005).
4. Drag-drop while converting -> `DragDropEffects.Copy` shown and drop silently discarded (S3-006).
5. Single-file re-convert -> duplicate queue row added (S3-003).
6. `RefreshEncodersAsync` completion during active conversion -> combos clobbered (S3-002).
7. Cancel during `btnConvert_Click` -> `"0/1 converted."` status & `chkNotify` message (S3-018).
8. Corrupt `presets.json` (`{"k": null}`) and `settings.json` -> `NullReferenceException` / overwrite on close (S3-011, S3-013).
9. Saved-preset edit dirty-state tracking and delete-preset label refresh (S3-012, S3-014).
10. Same-second log collision in batch (S3-009).
11. Windows High Contrast Mode color resolution and `PresetNameForm` 150% DPI scaling (S3-019, Section 4).
12. Concurrent `btnCheckUpdate` click during silent check -> no feedback (S3-015).

### Unverified assumptions

- `InvokeAction` guard (`if (IsDisposed || Disposing || !IsHandleCreated)`) is assumed sufficient to prevent `ObjectDisposedException` on `BeginInvoke` after form close. Correct in typical order, though `BeginInvoke` queued immediately before handle destruction still requires the inner `!IsDisposed && !Disposing` check (present at `MainForm.cs:2139`).
- `ProcessRunner.CaptureStdout` synchronous overloads are assumed to be called only off the UI thread. Verified only for current `FfmpegLocator` / `EncoderCatalog` usage in `MainForm_Load` / `AboutForm.OnLoad`.
- `Downloader.DownloadAndInstallAsync` temp cleanup via `finally { Directory.Delete(tempRoot, true); }` runs regardless of cancellation (`Downloader.cs:373-376`).
- `AppUpdater.CreateApplyScript` and `TryStartApplier` shell safety were not re-audited as part of S3 scope.

---

## 6. Summary of Findings by Severity

| ID | Severity | Title |
|----|----------|-------|
| S3-001 | Critical | Blank settings.json overwrite and `_formCts` `ObjectDisposedException` when ffmpeg missing and update installs |
| S3-002 | High | RefreshEncodersAsync clobbers combos during active conversion; CapturePreset drops pending codecs |
| S3-003 | High | Single-file re-convert adds duplicate queue row |
| S3-004 | High | Stop does not cancel in-flight ffprobe; up to 8-second hang |
| S3-005 | High | chkShutdown interactable during conversion; bypasses confirmation |
| S3-006 | High | DragDropEffects.Copy shown while converting; drop silently discarded |
| S3-007 | High | Stale UpdateProgressUi BeginInvoke overwrites final status label |
| S3-008 | Medium | txtLog.Text assignment resets scroll/selection every 200ms |
| S3-009 | Medium | Same-second log filename collision in batch overwrites log |
| S3-010 | Medium | btnConvert stays Stop-labeled and enabled during kill/drain window |
| S3-011 | Medium | Corrupt JSON silently swallowed; SaveUiSettings runs even when FormClosing cancels |
| S3-012 | Medium | Saved-preset label and selection drift across edits, deletions, and Quick Preset switches |
| S3-013 | Medium | RebindPresets NullReferenceException on null preset value in presets.json |
| S3-014 | Medium | btnDeletePreset Remove case-sensitive mismatch silently fails |
| S3-015 | Medium | CheckForUpdatesAsync returns silently; no feedback during silent check |
| S3-016 | Medium | AboutForm swallows cancel in ResolveWindowsBuildAsync, skips _onToolsChanged, hashes on UI thread |
| S3-017 | Medium | AddFilesToQueue sets txtFilePath to oldest item; batch mutates _totalDurationSeconds unlocked |
| S3-018 | Medium | Canceled run reports "0/1 converted", RunTwoPassAsync returns -1 on validation error, UI File.Exists un-debounced |
| S3-019 | Medium | PresetNameForm AutoScaleDimensions (6F,13F) mismatch and DialogResult=OK before validation |
| S3-020 | Low | HighDpiMode.SystemAware; no global exception handlers |
| S3-021 | Low | lblMediaInfo uses AccessibleDescription instead of AccessibleName |
| S3-022 | Low | lnkReleases/lnkGithub overlap risk, unscaled StackAboutContent gaps, WCAG 2.5.3 Label in Name |
| S3-023 | Low | lblQueueEmpty steals focus over lstQueue; not vertically centered |
| S3-024 | Low | lstQueue column widths do not scale with DPI; PresetBrowserForm lacks item tooltips |
| S3-025 | Low | Layout polish: tab page size mismatch, 42px clipped labels, lblProgress MaxWidth, label12 offset, ofd.Filter/icon |
| S3-026 | Low | btnAbout hidden on Files & Queue and Command & Log tabs |
| S3-027 | Low | No mnemonic shortcuts; no UIA live-region notifications for status labels |
| S3-028 | Low | ProcessRunner StringBuilder drain race and sync .GetAwaiter().GetResult() deadlock risk |

---

*Report generated by S3 specialist agent. No source, test, or documentation files were modified. All analysis is read-only against commit `15885b83bc28a8669df40d1ecb23b071a6c0c068`.*
