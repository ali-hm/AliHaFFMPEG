# Changelog

All notable user- and operator-facing changes to `AliHaFFMPEG` are recorded in this file, organized by calendar month (`YYYY-MM`).

## [2026-12]

### Added

- **High-performance multi-worker batch conversion and probe acceleration (`CommandBuilder`, `QualityOptimizer`, `MainForm`, `ConversionItem`):**
  - Bounded parallel conversion workers configured in `General` (`cmbWorkerConcurrency`: `Auto` workload-aware 1-3 slots or explicit `1-4`) with isolated per-item progress/log buffers, automatic concurrency step-down and single retry on GPU session-limit errors, and clean multi-worker cancellation (`Stop`).
  - Parallel background `ffprobe` queue inspection (`SemaphoreSlim(4)`) and accelerated Smart Analysis / `Auto Optimal` probing (parallel lossless slice extraction, overlapped encoding + metric scoring lanes, pre-scaled references, and multi-threaded/subsampled `libvmaf`).
- **Zero-copy hardware decode/scale pipeline and upgraded GPU rate control (`EncoderCatalog`, `CommandBuilder`, `CompatibilityChecker`, `MainForm`):**
  - Probed `EncoderCapabilities` snapshot (encoders, filters, hwaccels, `libvmaf` threading, working GPUs) enabling end-to-end VRAM decode and scaling (`-hwaccel cuda`/`scale_cuda`, `-hwaccel qsv`/`scale_qsv`, `-hwaccel d3d11va`/`vpp_amf`) with explicit `General` CPU override (`cmbHwPipeline`) and automatic single-retry CPU fallback on runtime GPU decode errors.
  - Upgraded GPU rate control: NVENC `-rc vbr -multipass fullres` (Bitrate/Target Size), AMD AMF `-rc qvbr -qvbr_quality_level -quality -preanalysis 1` (`-vbaq 1` / `-pa_paq_mode 1`), and Intel QSV `-extbrc 1 -look_ahead_depth 40 -adaptive_i 1 -adaptive_b 1` (with `-look_ahead 1` on `h264_qsv` only).
- **HDR preservation, automatic SDR tone-mapping, perceptual 10-bit defaults, bloat guard, two-pass loudness, and next-gen codecs (`MediaInfoReader`, `BuiltInPresets`, `CommandBuilder`, `EncoderCatalog`, `QualityOptimizer`, `CompatibilityChecker`, `MainForm`):**
  - Automatic 10-bit HDR metadata preservation (`bt2020`, `smpte2084`/`arib-std-b67`, `bt2020nc`) on 10-bit capable codecs and automatic `zscale`/`tonemap=hable` (`libplacebo` fallback) HDR-to-SDR conversion for 8-bit outputs, toggleable via `Auto tone-map HDR to SDR` in `General`.
  - Upgraded HEVC/AV1 compression presets and `Balanced` Smart Analysis candidates to 10-bit (`yuv420p10le`) and SVT-AV1 perceptual defaults (`-svtav1-params tune=0:scd=1` with safe flag merging), leaving legacy 8-bit compatibility presets intact.
  - Opt-in staged `Keep original if output is larger` guard in `General` (staging via `.aliha_tmp_*`, discarding bloated full-length video re-encodes and marking `Kept original`, while bypassing trims, audio-only, and GIF jobs) and measured two-pass EBU R128 loudness normalization (`2-pass loudness normalization` checkbox in `Audio`).
  - Support for `libvvenc` (H.266 / VVC software encoder with `-qp` / `-qpa 1`) and Windows Media Foundation hardware fallback encoders (`h264_mf`, `hevc_mf`, `av1_mf`).
- **Single-file keyframe-aligned chunked parallel encoding and atomic queue crash recovery (`CommandBuilder`, `MediaInfoReader`, `QueueRecoveryManifest`, `ConversionItem`, `MainForm`):**
  - Opt-in `Chunked parallel encoding (60s+ software video)` toggle in `General` that probes keyframes via `ffprobe`, losslessly splits long software encodes (`libsvtav1`, `libx265`, `libvpx-vp9`, `libaom-av1`, `libvvenc`) into keyframe-aligned chunks, encodes chunks concurrently across workers, and losslessly concatenates video with synchronized audio/subtitles, falling back cleanly when unsuitable.
  - Atomic `queue-state.json` queue and chunk checkpoint persistence in `PresetsDir` (`AppUpdater.WriteFileAtomically`) with startup `Restore` / `Discard` recovery prompt (handling missing source files cleanly without crashing and deleting temporary `aliha_chunks_*` directories on completion, `Discard`, or `Clear Queue`).

### Fixed

- `EncoderCatalog.ParseFilterList` filter detection on modern FFmpeg 7/8+ builds whose `ffmpeg -filters` output uses 2-character capability flag columns (`TS`) instead of 3 characters (`TSC`).
- Preserved prior pass and `[Chunked]` header lines in the `Command & Log` output view when running multi-stage conversions (`appendItemErrorLog`).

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
- **Pre-convert Smart Batch Analysis (`SmartAnalysisForm`, `QualityOptimizer`, `MainForm`, `ConversionItem`):** Added **Smart Analyze** and **Clear Custom** actions in the queue header that probe short lossless sample slices (`ffv1`) across candidate codecs (H.265, AV1, H.264, VP9, and working hardware encoders), safe containers (`mp4` / `mkv` / `webm`), audio, and optional `Thorough` optimizations (`1080p` downscale, `10-bit`, light denoise), rank Pareto-optimal choices (`Balanced Recommendation`, `Smallest Good Size`, `Best Quality`, `Fastest GPU`) by VMAF/SSIM, projected output size, compression ratio, and estimated encode time, flag already-compact inputs (`< 10%` savings), offer 3-file representative sampling for batches over 5 files, and support applying per-file queue overrides (`[Tag]`) or one shared setting across all main tabs.

### Changed

- Bumped application version to `3.0.0` (`AliHaFFMPEG.csproj`) with compacted `Video` tab rows (`MinimumSize 1040x680`) and refreshed Release screenshots.
- Bumped application version to `3.1.0` (`AliHaFFMPEG.csproj`) with refreshed `v3.1.0` Release screenshots reflecting Smart Analyze controls.

### Fixed

- Startup initialization ordering in `AliHaFFMPEG/Program.cs` so `SetCompatibleTextRenderingDefault` and `SetUnhandledExceptionMode` always execute before `SystemInformation.HighContrast` / `Application.SetColorMode`.
- Responsive `Dock` and `TableLayoutPanel` layouts across the split-pane workbench and modal dialogs at default, resized, and maximized window sizes, plus `PresetBrowserForm` column DPI scaling and `AboutForm` layout spacing.
- Ampersand mnemonic escaping on `"Command & Log"` tab header and UIA tab name (`TextFormatFlags.NoPrefix` across `ModernTabControl`, `ModernButton`, `ModernCheckBox`, and `WorkbenchTheme.DrawInspectorTabItem`).
- `Video` tab minimum-size containment (`cmbTune` stayed within `tabs` at `1040x680` even with multi-line compatibility warnings and thicker runner window frames by compacting `tlpVideoGrid` to 6 rows and setting `tlpRightMain` weights to `26%` / `74%`).
- Dark native Windows 11 scrollbars across `lstQueue`, `lstBuiltInPresets`, `lvPresets`, and `ModernRichTextBox` (`uxtheme.dll` `SetPreferredAppMode`, `AllowDarkModeForWindow`, `FlushMenuThemes`, and `DarkMode_Explorer` with `"ScrollBar"` sub-IDs so both vertical and horizontal bars stay dark under Dark Mode while reverting cleanly under OS High Contrast), plus pre-resize `lstQueue` column fitting (`WM_WINDOWPOSCHANGING` / `WM_SIZE` / `ClientSizeChanged` and stale `WS_HSCROLL` suppression) so shrinking the window never triggers or leaves behind a horizontal scrollbar.
