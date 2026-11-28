# Contracts: Split-Pane Commercial Workbench UI

**Feature**: `001-split-pane-workbench`
**Date**: 2026-11-28

## 1. Core Helper Contract (`AliHaFFMPEG.Core`)

No existing public `AliHaFFMPEG.Core` signatures are broken. One additive pure static helper is added to `FfmpegArgValidator`:

```csharp
public static string ToggleExtraArg(string existingArgs, string flagSequence)
```

- **Inputs**:
  - `existingArgs`: Current `ExtraArgs` string (`null`, empty, or space/quote-delimited FFmpeg args).
  - `flagSequence`: Flag tokens to toggle (for example `"-movflags +faststart"`, `"-an"`, `"-vn"`, `"-map 0"`, `"-vf yadif"`).
- **Behavior**:
  - Tokenizes both `existingArgs` and `flagSequence` using `FfmpegArgValidator.TokenizeExtraArgs` (preserving quoted tokens).
  - If `existingArgs` contains malformed/unbalanced quotes, falls back cleanly without stripping user input or throwing to UI event handlers: returns `existingArgs` unchanged when `flagSequence` is empty, or appends `flagSequence` trimmed when tokenization of `existingArgs` throws `ArgumentException`.
  - If the exact token sequence from `flagSequence` appears in `existingArgs` tokens (case-insensitive comparison for flags), removes all occurrences of that contiguous sequence and returns remaining tokens joined with spaces (preserving quoting where needed for tokens containing whitespace).
  - Otherwise appends `flagSequence` to `existingArgs` and returns the formatted string.
- **Output**: Updated `ExtraArgs` string (empty string if all tokens were removed).

## 2. WinForms Control & UIA3 `AutomationId` Contract (`AliHaFFMPEG`)

Every existing `AutomationId` (`Control.Name`) required by `AliHaFFMPEG.UiTests` and user workflows is preserved:

| Region | Control `AutomationId` | Role / `AccessibleName` | Notes |
|---|---|---|---|
| Sidebar | `txtPresetFilter` | `TextBox` (`"Filter presets"`) | Filters `lstBuiltInPresets` |
| Sidebar | `cmbSavedPresets` | `ComboBox` (`"Saved presets"`) | Lists user presets from `presets.json` |
| Sidebar | `btnSavePreset` | `Button` (`"Save current preset"`) | Opens `PresetNameForm` |
| Sidebar | `btnDeletePreset` | `Button` (`"Delete saved preset"`) | Deletes selected saved preset |
| Sidebar | `lblPresetModified` | `Label` | Explicit `"Modified"` pill; hidden unless modified |
| Sidebar | `lstBuiltInPresets` | `ListBox` (`"Built-in presets"`) | Replaces `cmbQuickPreset`; shows all 18 built-in presets |
| Sidebar | `btnBrowsePresets` | `Button` (`"Browse built-in presets"`) | Opens `PresetBrowserForm` |
| Sidebar | `lblHwHint` | `Label` | Hardware encoder + catalog count summary |
| Top Bar | `btnAddFiles` | `Button` | Opens multi-file picker |
| Top Bar | `btnRemoveSelected` | `Button` | Removes selected queue items |
| Top Bar | `btnRetryFailed` | `Button` | Resets Failed/Canceled items to Pending |
| Top Bar | `btnClearQueue` | `Button` | Clears all queue items |
| Top Bar | `btnAbout` | `Button` | Opens `AboutForm` |
| Top Bar | `btnConvert` | `Button` | Primary `#005A9E` CTA (`&Convert` / `&Stop`) |
| I/O Bar | `txtFilePath` | `TextBox` (`"Input file path"`) | Editable path; triggers debounced `ffprobe` |
| I/O Bar | `btnSelectFile` | `Button` (`"Browse for input file"`) | `...` file picker |
| I/O Bar | `btnQueueFile` | `Button` (`"Queue selected file"`) | Queues valid file currently in `txtFilePath` |
| I/O Bar | `txtDestFolder` | `TextBox` (`"Destination folder"`) | Editable output folder path |
| I/O Bar | `btnSelectDestFolder` | `Button` (`"Browse for destination folder"`) | `...` folder picker |
| I/O Bar | `btnOpenOutput` | `Button` | Opens last output file or `DestFolder` |
| Queue | `lstQueue` | `ListView` (`"Conversion queue"`) | Drag-drop + columns `File`, `Status` |
| Queue | `lblQueueEmpty` | `Label` | Centered drop prompt when queue is empty |
| Queue | `lblMediaInfo` | `Label` (`AccessibleDescription="Selected media info"`) | Media summary; uses `AccessibleDescription` so UIA reads `Text` |
| Queue | `lblQueueCount` | `Label` | Item count readout (`"0 items"` / `"N items in queue"`) |
| Inspector | `tabs` | `TabControl` | Tabs: `tabVideo` (`"Video"`), `tabAudioTrim` (`"Audio && Trim"`), `tabAdvanced` (`"Advanced"`), `tabCommand` (`"Command && Log"`) |
| Inspector Header | `lblActiveSummary` | `Label` | Compact active encoding summary (`codec / quality / format`) |
| Inspector Footer | `lblPresetInfo` | `Label` | Full active preset status text |
| Inspector Footer | `lblCodecInfo` | `Label` | Codec & container descriptions |
| Inspector Footer | `lblWarnings` | `Label` | Compatibility warnings & validation errors (always visible across tabs when active) |
| Video Tab | `cmbVideoCodec`, `cmbQualityMode`, `cmbCrf`, `txtVideoBitrate`, `txtTargetSizeMB`, `cmbPreset`, `cmbScale`, `cmbFps`, `cmbPixFormat`, `cmbProfile`, `cmbLevel`, `cmbTune` | Standard inputs with `AccessibleName` | Exact 12 video parameters |
| Audio & Trim Tab | `cmbOutputFormat`, `cmbAudioCodec`, `cmbAudioBitrate`, `cmbSubs`, `txtTrimStart`, `txtTrimEnd`, `cmbOutputName` | Standard inputs with `AccessibleName` | Exact 7 audio/container/trim/naming parameters |
| Advanced Tab | `txtExtraArgs`, `btnFlagFaststart`, `btnFlagNoAudio`, `btnFlagNoVideo`, `btnFlagMapAll`, `btnFlagDeinterlace`, `txtAdvancedCommandPreview` | Input, toggle buttons, read-only `RichTextBox` (`"Live FFmpeg command preview"`) | Quick flags toggle `ExtraArgs` via `FfmpegArgValidator.ToggleExtraArg` |
| Command & Log Tab | `btnCopyCommand`, `btnOpenLastLog`, `txtCommandLine`, `txtLog` | Action buttons + read-only `RichTextBox`es | Complete command + rolling live log |
| Bottom Status | `lblProgress`, `progressBar1`, `chkNotify`, `chkShutdown` | Status label, `ProgressBar`, `CheckBox`es | Always visible across inspector tab switches |

## 3. Persistence Compatibility Contract

- `%APPDATA%\AliHaFFMPEG\presets.json` (`ALIHA_DATA_DIR` override supported): identical `Dictionary<string, MyPreset>` JSON schema.
- `%APPDATA%\AliHaFFMPEG\settings.json`: identical `UiSettings` JSON schema (`DestFolder`, `ShutdownWhenDone`, `NotifyWhenDone`, `UpdateRepository`).
- `%APPDATA%\AliHaFFMPEG\logs\*.log`: unchanged per-job log format and 100-file pruning.
