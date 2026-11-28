# Data Model: Split-Pane Commercial Workbench UI

**Feature**: `001-split-pane-workbench`
**Date**: 2026-11-28

## Existing Core Entities (Preserved Unchanged)

1. **`ConversionSettings`** (`AliHaFFMPEG.Core/ConversionSettings.cs`): 19 properties (`VideoCodec`, `Crf`, `QualityMode`, `VideoBitrate`, `TargetSizeMb`, `AudioCodec`, `AudioBitrate`, `Profile`, `Level`, `EncoderPreset`, `Tune`, `PixFormat`, `ScaleHeight`, `Fps`, `Subtitles`, `Format`, `TrimStartSeconds`, `TrimEndSeconds`, `ExtraArgs`). Unchanged.
2. **`MyPreset`** (`AliHaFFMPEG.Core/MyPreset.cs`): JSON-serialized preset entity persisted in `%APPDATA%\AliHaFFMPEG\presets.json` (`Dictionary<string, MyPreset>`). Schema unchanged.
3. **`UiSettings`** (`AliHaFFMPEG/MainForm.cs`): JSON-serialized user preferences (`DestFolder`, `ShutdownWhenDone`, `NotifyWhenDone`, `UpdateRepository`) persisted in `%APPDATA%\AliHaFFMPEG\settings.json`. Schema unchanged.
4. **`QueueItem` & `QueueStatus`** (`AliHaFFMPEG/ConversionItem.cs`): Queue row model (`InputPath`, `OutputPath`, `Status`, `Error`, `TotalSeconds`, `AudioBitrateKbps`, `HasVideoStream`, `IsStillImage`). Status transitions (`Pending` -> `Converting` -> `Done` | `Failed` | `Canceled`, and `Failed`/`Canceled` -> `Pending` via Retry Failed) unchanged.

## Workbench View State Model (UI Layer Only)

### 1. `BuiltInPresetListItem` (Sidebar List Item)

- **Name**: `string` (key from `BuiltInPresets.All`, displayed as primary line)
- **Subtitle**: `string` (compact summary derived via `BuiltInPresets.Describe(Preset)`)
- **Preset**: `MyPreset` (reference from `BuiltInPresets.All`)

### 2. Preset Selection & Modified State Transitions

| User Action | Sidebar Selection (`lstBuiltInPresets`) | Saved Selection (`cmbSavedPresets`) | Modified Badge (`lblPresetModified`) | `lblPresetInfo` |
|---|---|---|---|---|
| App Startup | None selected | Auto-applied if saved presets exist (matches existing `MainForm_Load` flow) | Hidden unless user edits controls | Active preset summary or prompt |
| Select built-in preset (sidebar or `PresetBrowserForm`) | Selected (`SelectedIndex` matches preset; cleared if filtered out) | Cleared (`SelectedIndex = -1`) | Hidden (`Visible = false`) | `"Active preset: <Name> -> <Describe>"` |
| Select saved preset (`cmbSavedPresets`) | Cleared (`SelectedIndex = -1`) | Selected | Hidden (`Visible = false`) | `"Active preset: <Name> (saved) -> <Describe>"` |
| Edit any conversion parameter manually | Cleared (`SelectedIndex = -1`) | Cleared (`SelectedIndex = -1`) | Visible (`"Modified"`) | `"Active preset: custom settings (changed by hand)."` |
| Save preset (`btnSavePreset` succeeds) | Cleared (`SelectedIndex = -1`) | Selects newly saved preset | Hidden (`Visible = false`) | `"Active preset: <Name> (saved) -> <Describe>"` |
| Delete saved preset (`btnDeletePreset`) | Cleared | Next saved preset selected or none | Hidden | Next saved preset summary or default prompt |
| Type in `txtPresetFilter` | Re-filters visible built-in presets case-insensitively across `Name` + `Subtitle`; preserves active built-in selection if visible | Unchanged | Unchanged | Unchanged |

### 3. Quick-Flag Toggle Chip State (`Advanced` Tab)

- **Flag sequence**: One of `"-movflags +faststart"`, `"-an"`, `"-vn"`, `"-map 0"`, `"-vf yadif"`
- **Active condition**: All tokens of the flag sequence appear consecutively in `FfmpegArgValidator.TokenizeExtraArgs(txtExtraArgs.Text)` (case-insensitive for flag names, exact match for filter/value).
- **Toggle rule**:
  - When absent: append sequence tokens cleanly with single-space separation.
  - When present: remove matching sequence occurrence(s) cleanly and re-join remaining tokens without altering other flags or quoted arguments.
  - Triggers `SettingChanged` -> updates `Modified` badge, compatibility validation, and both live command previews (`txtAdvancedCommandPreview` and `txtCommandLine`).
