# Changelog

All notable user- and operator-facing changes to `AliHaFFMPEG` are recorded in this file, organized by calendar month (`YYYY-MM`).

## [2026-11]

### Added

- Dark Studio split-pane workbench UI (`MainForm`, `WorkbenchTheme`, `Program.cs`) combining a persistent searchable preset sidebar (18 built-in presets, `Modified` indicator, saved preset actions, GPU probe hint), top action bar, compact `File`/`Output` strip, live queue card, persistent progress/statusbar, and a 6-tab parameter inspector (`General` default with output format, naming, and trim; `Video`, `Audio`, `Subtitle`, `Advanced` with one-click quick-flag toggle chips and live CLI preview, `Command & Log`), with automatic OS High Contrast fallback.
- Modernized WinForms controls across all 4 desktop windows (`MainForm`, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`) using pure `.NET 10` custom-painted Dark Studio subclasses (`ModernTabControl`, `ModernButton`, `ModernComboBox`, `ModernTextBox`, `ModernRichTextBox`, `ModernListView`, `ModernProgressBar`, `ModernCheckBox`, `ModernCardPanel`) in `AliHaFFMPEG/ModernControls.cs`, with WCAG AA contrast verified and automatic OS High Contrast fallback preserving all native Win32/UIA3 semantics.
- Full-workbench drag-and-drop across all visible panels, tabs, inputs, and logs (`MainForm`), plus single-folder drops onto the output folder field (`txtDestFolder`) to set the destination directory and blocked drop feedback during active conversions.
- Opt-in Windows Explorer right-click context menu (`"Convert with AliHa FFMPEG"`) in `AboutForm` (`Add Explorer menu` / `Update Explorer menu` / `Remove Explorer menu`) supporting classic per-user (`HKCU\Software\Classes`) verbs for folders and all 48 supported media extensions without elevation plus native Windows 11 top-level File Explorer integration via an out-of-process COM `IExplorerCommand` server (`-Embedding`) and lightweight sparse-package sidecars (`AppxManifest.xml`, `AliHaFFMPEG.msix`, `Assets\StoreLogo.png`), paired with `PresetsDir`-scoped single-instance Named Pipe forwarding and unpackaged UI launch isolation (`SingleInstanceChannel`, `ExplorerContextMenu`, `SparsePackageManager`, `ExplorerCommandServer`).
- `FfmpegArgValidator.ToggleExtraArg` in `AliHaFFMPEG.Core` for safe quoted/unquoted flag toggling.
- **Semantic versioning:** `scripts/Get-NextVersion.ps1` auto-detects `Major`, `Minor`, or `Patch` bumps from Conventional Commits when `-Version` is omitted in `scripts/release.ps1`.
- **Smart compression and perceptual quality optimization** across three tiers (`CommandBuilder`, `BuiltInPresets`, `QualityOptimizer`, `MediaInfoReader`, `CompatibilityChecker`, `EncoderCatalog`, `MainForm`):
  - Full `0-63` CRF range with codec sweet-spot indicators, non-upscaling Lanczos scaling (`Never upscale`, enabled by default in UI), VP9 `-deadline good -cpu-used <N> -row-mt 1` multi-threaded encoding, NVENC spatial AQ and lookahead, `libsvtav1`/`libaom-av1` 2-pass plus optional 2-pass Bitrate checkbox, and three new compression presets (`Smallest size (AV1 10-bit + Opus)`, `Compact universal (HEVC 1080p)`, and `Auto Optimal (smallest good quality)`) bringing built-in presets to 21.
  - Automatic perceptual quality mode (`Auto Optimal (VMAF/SSIM)`) with `High (~95 VMAF)`, `Balanced (~93 VMAF)`, and `Compact (~90 VMAF)` targets that probes representative source slices via bounded CRF binary search (`libvmaf` with automatic `ssim` fallback) before encoding.
  - Extended `ffprobe` telemetry (`FileSizeBytes`, `VideoBitrateKbps`, `Fps`, `PixelFormat`, HDR flag, `AudioChannels`), pre-encode optimization tips (target >= source bloat, audio-starved bitrate budget, 10-bit HDR to 8-bit warning), three `Advanced` preprocessing chips (`Light Denoise`, `AV1 Film Grain`, `Stereo (2ch)`), and post-conversion file-size savings reporting.
- Live per-file `Est. / Output` column in the conversion queue (`CommandBuilder.EstimateOutputSize`, `MediaInfoReader.FormatCompactSavings`, serialized background `ffprobe` inspection) displaying pre-encode size projections, savings percentages, and compression ratios (`~4.8 MB (-52%, 2.1x)`) that update live on settings changes and switch to exact measured output sizes and compression ratios upon completion.

### Changed

- Bumped application version to `3.0.0` (`AliHaFFMPEG.csproj`) with compacted `Video` tab rows (`MinimumSize 1040x680`) and refreshed Release screenshots.

### Fixed

- Startup initialization ordering in `AliHaFFMPEG/Program.cs` so `SetCompatibleTextRenderingDefault` and `SetUnhandledExceptionMode` always execute before `SystemInformation.HighContrast` / `Application.SetColorMode`.
- Responsive `Dock` and `TableLayoutPanel` layouts across the split-pane workbench and modal dialogs at default, resized, and maximized window sizes, plus `PresetBrowserForm` column DPI scaling and `AboutForm` layout spacing.
- Ampersand mnemonic escaping on `"Command & Log"` tab header and UIA tab name (`TextFormatFlags.NoPrefix` across `ModernTabControl`, `ModernButton`, `ModernCheckBox`, and `WorkbenchTheme.DrawInspectorTabItem`).
- `Video` tab minimum-size containment (`cmbTune` stayed within `tabs` at `1040x680` even with multi-line compatibility warnings and thicker runner window frames by compacting `tlpVideoGrid` to 6 rows and setting `tlpRightMain` weights to `26%` / `74%`).
- Dark native Windows 11 scrollbars across `lstQueue`, `lstBuiltInPresets`, `lvPresets`, and `ModernRichTextBox` (`uxtheme.dll` `SetPreferredAppMode`, `AllowDarkModeForWindow`, `FlushMenuThemes`, and `DarkMode_Explorer` with `"ScrollBar"` sub-IDs so both vertical and horizontal bars stay dark under Dark Mode while reverting cleanly under OS High Contrast), plus pre-resize `lstQueue` column fitting (`WM_WINDOWPOSCHANGING` / `WM_SIZE` / `ClientSizeChanged` and stale `WS_HSCROLL` suppression) so shrinking the window never triggers or leaves behind a horizontal scrollbar.
