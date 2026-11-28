# Changelog

All notable user- and operator-facing changes to `AliHaFFMPEG` are recorded in this file, organized by calendar month (`YYYY-MM`).

## [2026-11]

### Added

- Dark Studio split-pane workbench UI (`MainForm`, `WorkbenchTheme`, `Program.cs`) combining a persistent searchable preset sidebar (18 built-in presets, `Modified` indicator, saved preset actions, GPU probe hint), top action bar, compact `File`/`Output` strip, live queue card, persistent progress/statusbar, and a 4-tab parameter inspector (`Video`, `Audio & Trim`, `Advanced` with one-click quick-flag toggle chips and live CLI preview, `Command & Log`), with automatic OS High Contrast fallback.
- `FfmpegArgValidator.ToggleExtraArg` in `AliHaFFMPEG.Core` for safe quoted/unquoted flag toggling.
- Automatic semantic version calculation (`Major`, `Minor`, or `Patch`) in the release script from Conventional Commits when `-Version` is omitted, with explicit `-Bump` override and pre-publish summary confirmation.

### Fixed

- Startup initialization ordering in `AliHaFFMPEG/Program.cs` so `SetCompatibleTextRenderingDefault` and `SetUnhandledExceptionMode` always execute before `SystemInformation.HighContrast` / `Application.SetColorMode`.
- Responsive `Dock` and `TableLayoutPanel` layouts across the split-pane workbench and modal dialogs at default, resized, and maximized window sizes, plus `PresetBrowserForm` column DPI scaling and `AboutForm` layout spacing.
