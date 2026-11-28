# Research: Split-Pane Commercial Workbench UI

**Feature**: `001-split-pane-workbench`
**Date**: 2026-11-28

## Decisions & Rationale

### 1. Native .NET 10 Dark Mode (`SystemColorMode.Dark`) Layered with Explicit Dark Studio Palette

- **Decision**: Call `Application.SetColorMode(SystemColorMode.Dark)` before `Application.EnableVisualStyles()` in `Program.Main()` when `SystemInformation.HighContrast` is false, and layer explicit Dark Studio surface/ink/accent tokens via a small `WorkbenchTheme` helper across `MainForm`, `AboutForm`, `PresetBrowserForm`, and `PresetNameForm`. When `SystemInformation.HighContrast` is true (either at startup or on `SystemEvents.UserPreferenceChanged`), revert all custom colors to `SystemColors.*`.
- **Rationale**: Verified against `.NET 10.0` (`net10.0-windows`): `SystemColorMode.Dark` is built into `System.Windows.Forms` with zero warnings and zero third-party packages, handling native dark titlebars, dark scrollbars, dark ListView column headers, dark ToolTips, and dark `OpenFileDialog`/`FolderBrowserDialog`/`MessageBox` dialogs automatically. Explicit Dark Studio surface colors (`#1C1E22` workspace, `#22252B` sidebar, `#23262D` cards/inspector, `#181A1F` inputs/lists, `#15171B` live log, `#005A9E` primary CTA) match the approved Option 2 visual direction while every foreground/background pair verified with `contrast-check.py` achieves `6.29:1` to `15.82:1` (exceeding WCAG AA `4.5:1`).
- **Alternatives considered**:
  - Custom P/Invoke `DwmSetWindowAttribute` + `SetWindowTheme` + full owner-draw across every Win32 dialog: rejected because .NET 10 natively provides `SystemColorMode.Dark` and full custom P/Invoke still misses native file/folder/message dialogs.
  - Third-party WinForms theming NuGet library: rejected per Constitution Principle III (`Zero Unjustified Dependencies`).

### 2. Split-Pane Workbench Layout Using Nested `TableLayoutPanel` and `Dock`

- **Decision**: Replace the top-level 3-tab `MainForm` container with a `TableLayoutPanel` two-column workbench (`264px` fixed-scale left sidebar + proportional fill right workbench) inside `ClientSize = 1140x720`, `MinimumSize = 1040x680`. Right workbench rows hold: top action toolbar, two-column `File` / `Output` path strip, queue container (`42%`), 4-tab parameter inspector (`58%`) containing `Video`, `Audio & Trim`, `Advanced`, and `Command & Log`, plus shared inline warning/codec readout strip and bottom persistent statusbar.
- **Rationale**: Preserves the proportional `TableLayoutPanel` + `Dock` resize discipline established earlier so controls wrap/reflow cleanly from `1040x680` minimum size through `1920x1080` maximized state with zero overlap or clipping. Keeping `lblCodecInfo` and `lblWarnings` docked below the inspector tab pages ensures users see codec compatibility and validation messages immediately regardless of which inspector tab (`Video`, `Audio & Trim`, `Advanced`, or `Command & Log`) is active.
- **Alternatives considered**:
  - Fixed absolute control coordinates or `SplitContainer` with fragile splitter persistence: rejected because `TableLayoutPanel` scales cleanly under `AutoScaleMode.Font` (`SystemAware` DPI) without user splitter mis-drags hiding panels.

### 3. Sidebar Built-In Preset List + Filter Input + Full Modal Browser Parity

- **Decision**: Place a filter `TextBox` (`txtPresetFilter`), Saved Presets (`cmbSavedPresets`, `btnSavePreset`, `btnDeletePreset`), a keyboard-accessible `ListBox` (`lstBuiltInPresets`, `DrawMode.OwnerDrawVariable` showing preset title and compact subtitle for all 18 `BuiltInPresets.All` entries, filtered live by `txtPresetFilter`), `btnBrowsePresets` (`Browse All 18 Presets...`), and hardware/encoder readout (`lblHwHint`) in the left sidebar. Display a clear `Modified` badge (`lblPresetModified`) alongside `lblPresetInfo` whenever settings diverge from the active preset.
- **Rationale**: Gives immediate one-click access and live keyword search for all 18 built-in presets in the sidebar (matching Option 2) without removing the searchable `PresetBrowserForm` modal (`btnBrowsePresets`) or custom preset CRUD (`cmbSavedPresets`, `btnSavePreset`, `btnDeletePreset`). Native WinForms `ListBox` provides built-in `Up`/`Down` keyboard navigation, scrollbars, and UIA3 `ListItem` exposure.
- **Alternatives considered**:
  - Dynamically creating 18 `Button` controls inside a `FlowLayoutPanel`: rejected because `ListBox` gives native single-selection keyboard semantics (`Up`/`Down`/`Home`/`End`), clean UIA3 list semantics, and simpler focus management (`Tab` steps cleanly into/out of the list).

### 4. Pure Quick-Flag Toggle Logic in `FfmpegArgValidator`

- **Decision**: Add `FfmpegArgValidator.ToggleExtraArg(string existingArgs, string flagSequence)` in `AliHaFFMPEG.Core` to add or remove quick-toggle option pairs (`-movflags +faststart`, `-an`, `-vn`, `-map 0`, `-vf yadif`) cleanly at token boundaries while preserving existing `ExtraArgs` tokens.
- **Rationale**: Keeps `MainForm` thin per Constitution Principles I and II, handles quoted strings and multi-token flags (`-movflags +faststart`, `-map 0`, `-vf yadif`) accurately instead of naive string substring replacement, and is directly unit-testable via `AliHaFFMPEG.Core.Tests`.
- **Alternatives considered**:
  - Substring `.Contains` / `.Replace` inside `MainForm.cs`: rejected because substring replacement can corrupt neighboring flags or produce double spaces when toggling multi-token pairs.

### 5. Dual Command Preview Synchronization (`Advanced` + `Command & Log`)

- **Decision**: Keep `txtCommandLine` (`RichTextBox`, `AutomationId = "txtCommandLine"`) on the `Command & Log` tab alongside `btnCopyCommand`, `btnOpenLastLog`, and `txtLog`, and mirror its exact text into a read-only preview box (`txtAdvancedCommandPreview`) on the `Advanced` tab whenever `BuildParams()` or `RunFfmpegAsync()` updates the command.
- **Rationale**: Allows power users editing `Extra Args` or clicking quick flags on `Advanced` to see the live validated `ffmpeg` command immediately (as approved in Option 2) while keeping `Command & Log`'s `txtCommandLine` `AutomationId` intact and free of duplicate `CommandBuilder` calls.
- **Alternatives considered**:
  - Reparenting `txtCommandLine` dynamically across tabs on `SelectedIndexChanged`: rejected because reparenting a WinForms handle on tab switch risks focus jumps, scroll resets, and flaky UIA tree detection.
