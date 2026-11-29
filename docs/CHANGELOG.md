# Changelog

All notable user- and operator-facing changes to `AliHaFFMPEG` are recorded in this file, organized by calendar month (`YYYY-MM`).

## [2026-11]

### Added

- Dark Studio split-pane workbench UI (`MainForm`, `WorkbenchTheme`, `Program.cs`) combining a persistent searchable preset sidebar (18 built-in presets, `Modified` indicator, saved preset actions, GPU probe hint), top action bar, compact `File`/`Output` strip, live queue card, persistent progress/statusbar, and a 6-tab parameter inspector (`General` default with output format, naming, and trim; `Video`, `Audio`, `Subtitle`, `Advanced` with one-click quick-flag toggle chips and live CLI preview, `Command & Log`), with automatic OS High Contrast fallback.
- Modernized WinForms controls across all 4 desktop windows (`MainForm`, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`) using pure `.NET 10` custom-painted Dark Studio subclasses (`ModernTabControl`, `ModernButton`, `ModernComboBox`, `ModernTextBox`, `ModernRichTextBox`, `ModernListView`, `ModernProgressBar`, `ModernCheckBox`, `ModernCardPanel`) in `AliHaFFMPEG/ModernControls.cs`, with WCAG AA contrast verified and automatic OS High Contrast fallback preserving all native Win32/UIA3 semantics.
- Full-workbench drag-and-drop across all visible panels, tabs, inputs, and logs (`MainForm`), plus single-folder drops onto the output folder field (`txtDestFolder`) to set the destination directory and blocked drop feedback during active conversions.
- Opt-in Windows Explorer right-click context menu (`"Convert with AliHa FFMPEG"`) in `AboutForm` (`Add Explorer menu` / `Update Explorer menu` / `Remove Explorer menu`) supporting classic per-user (`HKCU\Software\Classes`) verbs for folders and all 48 supported media extensions without elevation plus native Windows 11 top-level File Explorer integration via an out-of-process COM `IExplorerCommand` server (`-Embedding`) and lightweight sparse-package sidecars (`AppxManifest.xml`, `AliHaFFMPEG.msix`, `Assets\StoreLogo.png`), paired with `PresetsDir`-scoped single-instance Named Pipe forwarding and unpackaged UI launch isolation (`SingleInstanceChannel`, `ExplorerContextMenu`, `SparsePackageManager`, `ExplorerCommandServer`).
- `FfmpegArgValidator.ToggleExtraArg` in `AliHaFFMPEG.Core` for safe quoted/unquoted flag toggling.
- Automatic semantic version calculation (`Major`, `Minor`, or `Patch`) in the release script from Conventional Commits when `-Version` is omitted, with explicit `-Bump` override and pre-publish summary confirmation.

### Fixed

- Startup initialization ordering in `AliHaFFMPEG/Program.cs` so `SetCompatibleTextRenderingDefault` and `SetUnhandledExceptionMode` always execute before `SystemInformation.HighContrast` / `Application.SetColorMode`.
- Responsive `Dock` and `TableLayoutPanel` layouts across the split-pane workbench and modal dialogs at default, resized, and maximized window sizes, plus `PresetBrowserForm` column DPI scaling and `AboutForm` layout spacing.
- Ampersand mnemonic escaping on `"Command & Log"` tab header and UIA tab name (`TextFormatFlags.NoPrefix` across `ModernTabControl`, `ModernButton`, `ModernCheckBox`, and `WorkbenchTheme.DrawInspectorTabItem`).
