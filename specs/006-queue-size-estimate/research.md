# Research Notes: Queue Output Size Estimation, Dark Scrollbars, and Responsive Video Layout

**Feature**: `006-queue-size-estimate`
**Date**: 2026-11-28

## 1. Root Cause of CI `Minimum(1040x680)` `Video.cmbTune` Containment Failure

- **Observation from CI output**:
  `Minimum(1040x680) Video.cmbTune ({X=397,Y=548,Width=235,Height=23}) escapes container bounds ({X=283,Y=375,Width=740,Height=192}).`
- **Diagnosis**:
  On `windows-latest` runners, standard window non-client height/frame metrics and multi-line warning banners leave `tabs` (`ModernTabControl`) with only `192px` height at outer `1040x680`. Subtracting the tab strip (`~29px`) and `tabVideo.Padding` (`12px`) leaves only `~151px` inner vertical space. `tlpVideoGrid` currently spans 7 rows (`~182-189px`), pushing `cmbTune` (Row 5) and `flpVideoOptions` (Row 6) past `tabs.Bottom` (`567`).
- **Decision**:
  1. Compact `tlpVideoGrid` from 7 rows to **6 rows** by placing `chkTwoPass` inline next to `txtVideoBitrate` inside `tlpVideoBitrate` (Row 1) and placing `chkPreventUpscale` inline next to `cmbScale` inside `tlpScaleOptions` (Row 3), removing the dedicated Row 6 options row (`-28px` grid height -> `~150px`). Tighten `tabVideo.Padding` to `(10, 4, 10, 4)` (`-4px`).
  2. Rebalance `tlpRightMain` rows from `30F / 70F` to `26F / 74F` (`QueueCard` gets ~`122px` minimum which accommodates `tlpQueueHeader` `26px` + `lstQueue` + `pnlMediaFooter`, while `tabs` expands by `+18-24px` to ~`210-220px` even on `windows-latest`).
  3. Keep `chkTwoPass.Text = "2-Pass"` (with `AccessibleName = "Two-pass bitrate encoding"`) so `txtVideoBitrate` + `chkTwoPass` and `cmbScale` + `chkPreventUpscale` fit comfortably at `1040px` without horizontal truncation.
- **Alternatives Considered**:
  - Increasing `MainForm.MinimumSize` height: Rejected because `WinFormsClickThroughTests` explicitly tests resizing to `1040x680`.
  - Keeping 7 rows and relying on `AutoScroll`: Rejected because `AssertControlsContained` requires every interactive control on the tab to be visible inside `tabs` bounds at `1040x680` without scrolling.

## 2. Dark Theme Scrollbars on `lstQueue` and Scrollable Controls

- **Observation**:
  `Application.SetColorMode(SystemColorMode.Dark)` in `.NET 10` initializes dark app-level menus and DWM titlebars, and `ModernControls.cs` owner-draws borders, headers, and list rows, but classic Win32 controls (`ListView`, `ListBox`, `RichTextBox`) still draw light-mode scrollbars unless `SetWindowTheme(Handle, "DarkMode_Explorer", null)` from `uxtheme.dll` is applied per handle.
- **Decision**:
  Add a safe `ModernNativeMethods.ApplyDarkScrollbars(IntPtr hWnd, bool dark)` P/Invoke helper (`SetWindowTheme(hWnd, dark ? "DarkMode_Explorer" : string.Empty, null)`) wrapped in `try/catch`, invoked on `OnHandleCreated` and `ApplyThemeMode()` of `ModernListView`, `ModernRichTextBox`, and a new `ModernListBox` (replacing plain `ListBox` for `lstBuiltInPresets`, or invoked in `WorkbenchTheme.ApplyChildren`). Revert cleanly under `SystemInformation.HighContrast`.
- **Alternatives Considered**:
  - Full custom owner-drawn scrollbar overlays: Rejected (`YAGNI`, fragile with Win32 `WM_VSCROLL`/UIA3/mouse wheel/DPI). Native `DarkMode_Explorer` preserves accessibility, keyboard scrolling, and DPI behavior identically.

## 3. Per-File Output Size Estimation & Queue Column Layout

- **Decision**:
  - Extend `CommandBuilder` (`AliHaFFMPEG.Core`) with `OutputSizeEstimate` and `EstimateOutputSize(ConversionSettings settings, MediaInfo source)` using invariant math and existing `CommandBuilder.ComputeTargetBitrate` / `GetEffectiveDurationSeconds` / `GetDefaultAutoOptimalCrf` helpers.
  - Distinguish deterministic estimates (`IsApproximate = false` for `TargetSizeMb`, `Bitrate`, explicit audio bitrate / PCM `wav`, and untouched `copy` with known stream bitrate) from heuristic estimates (`IsApproximate = true` prefixed with `~` for `Crf`, `AutoOptimal`, `gif`, lossless video/audio, or trimmed `copy`).
  - Add a third `ColumnHeader` `colEstimatedSize` (`"Est. / Output"`, scaled `~145px`) to `lstQueue` between `File` and `Status`.
  - When pending items have not yet been probed (`SourceInfo == null`), queue a sequential background `ffprobe` pass in `MainForm` (throttled/serialized, guarded by `_formCts`, `_closingConfirmed`, `!converting`, and `IsDisposed || Disposing`) so dropped/added batches populate estimates smoothly.
  - Refresh pending row estimates in `BuildParams()` whenever settings change; for `Done` items, display actual output size + percentage delta (e.g. `14.2 MB (-52%)`) using stored `QueueItem.OutputSizeBytes` and `InputSizeBytes`.
- **Alternatives Considered**:
  - Running sample encodes per queued file automatically: Rejected (too slow and invasive on multi-file drops; reserved for `Auto Optimal` conversion time).

## 4. Major Version 3.0.0 Bump & Screenshot Refresh

- **Decision**:
  Update `<Version>3.0.0</Version>` in `AliHaFFMPEG/AliHaFFMPEG.csproj`, run `dotnet build -c Release`, `dotnet publish` (`win-x64` single-file verification), `Core.Tests`, `UiTests`, Roslyn analyzers, and `./scripts/capture-screenshots.ps1`, synchronize docs and `docs/CHANGELOG.md`, and create a clean local commit on `master` (no tag or push per user selection).
