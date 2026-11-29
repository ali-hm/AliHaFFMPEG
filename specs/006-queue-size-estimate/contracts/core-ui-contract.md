# Core & UI Contracts (`006-queue-size-estimate`)

## 1. Core Estimation API (`AliHaFFMPEG.Core.CommandBuilder`)

- `public sealed class OutputSizeEstimate` (`EstimatedBytes`, `IsApproximate`, `FormattedSize`)
- `public static OutputSizeEstimate EstimateOutputSize(ConversionSettings s, MediaInfo source)`
  - Pure, side-effect-free, invariant-culture calculation.
  - Returns `null` when `s == null`, `source == null`, `effectiveDuration <= 0`, or required mode inputs (`VideoBitrate` in `Bitrate` mode, `TargetSizeMb` in `TargetSizeMb` mode, or missing bitrate/size for stream `copy`) are missing.
  - Formats sizes using `MediaInfoReader.FormatFileSize(EstimatedBytes)` with `"~"` prefix iff `IsApproximate == true`.
- `public static string FormatQueueOutputSize(long? inputBytes, long? outputBytes)` (in `MediaInfoReader` or `CommandBuilder`)
  - Produces compact queue cell text: `"14.2 MB (-52%)"` or `"14.2 MB (+4%)"` or `"14.2 MB"` when `inputBytes` is absent.

## 2. Queue Table (`MainForm.lstQueue`)

- Columns in order:
  1. `colFile` (`"File"`, proportional flex width, min `160px`)
  2. `colEstimatedSize` (`"Est. / Output"`, scaled `148px`)
  3. `colStatus` (`"Status"`, scaled `140px`)
- SubItem index invariant:
  - `lvi.SubItems[0]`: File name
  - `lvi.SubItems[1]`: Estimated / actual size
  - `lvi.SubItems[2]`: Status (`Pending`, `Converting...`, `Done`, `Failed...`, `Canceled`)
- Note on `ModernListView.OnDrawSubItem`: status indicator dot renders on **`e.ColumnIndex == 2`** (`Status` column, previously `1`) so the semantic dot stays attached to the `Status` text.

## 3. Video Tab Layout Contract (`MainForm.tlpVideoGrid` + `tlpRightMain`)

- `tlpRightMain` row shares: `26F` (`pnlQueueCard`) / `74F` (`pnlInspectorCard`).
- `tlpVideoGrid` uses 6 rows (`RowCount = 6`):
  - Row 0: `Video Codec` | `Quality Mode`
  - Row 1: `CRF / Quality` | `Video Bitrate` + inline `chkTwoPass` (`"2-Pass"`)
  - Row 2: `Target Size (MB)` | `Encoder Preset`
  - Row 3: `Scale` + inline `chkPreventUpscale` (`"Never upscale"`) | `Frame Rate`
  - Row 4: `Pixel Format` | `Profile` + `Level`
  - Row 5: `Tune` | `Target Quality`
- All `AutomationId` values (`cmbVideoCodec`, `cmbQualityMode`, `cmbCrf`, `txtVideoBitrate`, `chkTwoPass`, `txtTargetSizeMB`, `cmbPreset`, `cmbScale`, `chkPreventUpscale`, `cmbFps`, `cmbPixFormat`, `cmbProfile`, `cmbLevel`, `cmbTune`, `cmbTargetQuality`) remain unchanged for `AliHaFFMPEG.UiTests`.

## 4. Scrollbar Theme Contract (`ModernControls.cs` / `WorkbenchTheme.cs`)

- `ModernNativeMethods.ApplyDarkScrollbars(IntPtr hWnd, bool dark)` calls `uxtheme.dll` `SetWindowTheme(hWnd, dark ? "DarkMode_Explorer" : string.Empty, null)`.
- Applied by `ModernListView`, `ModernListBox` (`lstBuiltInPresets`), and `ModernRichTextBox` on handle creation and `ApplyThemeMode()`, reverting automatically when `SystemInformation.HighContrast` becomes true.
