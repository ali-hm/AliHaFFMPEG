# AliHa FFMPEG Design Direction

Design Read: Dark Studio split-pane desktop media conversion workbench for Windows users, in a calm `.NET 10` WinForms language, Dial: ENERGY 1 / RHYTHM 1 / MOTION 1.

## Identity & Dials

- **Product:** Native Windows WinForms GUI over `ffmpeg` and `ffprobe` for single-file and batch media conversion.
- **Dial:** `ENERGY 1 / RHYTHM 1 / MOTION 1` (quiet dark chrome, disciplined split-pane hierarchy, zero decorative animation).
- **Focal point per region:**
  - **Left Preset Sidebar (`266px`):** Custom saved presets dropdown (`Save` / `Del`), live search box (`txtPresetFilter`), all 21 built-in presets with concise technical subtitles and `Browse All...`, `Modified` dirty badge, and detected GPU/VMAF summary.
  - **Main Workbench (`tlpMain`):** Top action bar with primary `#005A9E` `Convert` CTA and dedicated `Repair...` action (`btnRepairMedia`), compact `File` and `Output` bar (`Browse...`, `Queue File`, `Open Output`), live media/queue card (`lblMediaInfo`, `lblQueueCount`, `btnSmartAnalyze`, `btnClearOverrides`, non-blocking `pnlRepairAlert` notice strip using verified `BadgeModifiedFg` on `BadgeModifiedBg` + `btnRepairBroken` when `ffprobe` flags broken media, and 3-column `lstQueue` with `File`, `Est. / Output` size/ratio readout, and `Status`), and bottom 6-tab Parameter Inspector.
  - **Inspector Tabs:** `General` (default startup tab: `Output Format`, `Output Name`, `Trim Start`, `Trim End`, `Workers` + `Benchmark...`, `HW Decode`, `Auto tone-map HDR to SDR`, `Keep original if output is larger`, `Chunking` (`Off` / `Fast Keyframe` / `Scene-Cut` / `Scene-Cut + Target Quality`), `Background mode`, `MP4 Layout`, `Quality Metric`, `Turbo GPU` + `Setup...`, and `Multi-GPU vendor mode`), `Video` (codec, quality mode including `Auto Optimal`, target quality level, CRF `0-63` / bitrate + `2-Pass (bitrate)` / size, preset, scale + `Never upscale`, FPS, pixel format, profile, level, tune, `GPU Quality` / `Split Encode` / `Deinterlace`, `Perceptual HEVC`, `AV1 Fast-Decode`), `Audio` (`Audio Codec`, `Audio Bitrate`, `2-pass loudness normalization`), `Subtitle` (`Subtitles` + concise container compatibility guidance), `Advanced` (raw `ExtraArgs`, 8 quick-toggle flag chips including `Light Denoise`, `AV1 Film Grain`, and `Stereo (2ch)`, live command preview), and `Command & Log` (`Copy`, `Open Last Log`, live CLI preview, rolling log).
  - **Controls & Dialogs (`ModernControls.cs`, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`, `SmartAnalysisForm`, `RepairMediaForm`):** Pure `.NET 10` custom-painted WinForms controls (`ModernTabControl`, `ModernButton`, `ModernComboBox`, `ModernTextBox`, `ModernRichTextBox`, `ModernListView`, `ModernListBox`, `ModernProgressBar`, `ModernCheckBox`, `ModernCardPanel`) delivering cohesive Dark Studio chrome, rounded borders, focus rings, dark `SysHeader32` headers, native `uxtheme` dark scrollbars, and dark disabled inputs while preserving native Win32/UIA3 contracts and OS `HighContrast` fallback (`AboutForm` also hosts the opt-in Windows Explorer context menu toggle supporting classic `HKCU` verbs and the Windows 11 sparse-package top-level command, plus hardware-gated optional Rigaya `NVEncC`/`QSVEncC`/`VCEEncC` status, custom path browse/clear, and verified GitHub download controls; `SmartAnalysisForm` compares pre-convert codec/container sample results and applies per-file overrides or shared settings; `RepairMediaForm` (`ClientSize = 900x580`, `MinimumSize = 840x520`) diagnoses and orchestrates non-destructive multi-tier repair and missing-`moov` reference recovery using existing `WorkbenchTheme` status/surface tokens).
- **Identity motif:** Matte slate surfaces (`#1C1E22` / `#22252B` / `#23262D`) paired with one restrained steel-blue accent (`#005A9E` CTA, `#7CC0FF` active text, `#3898FF` active tab indicator/focus border) and monospace (`Consolas`) reserved for CLI previews and live `ffmpeg` logs.

## Color Palette

Implemented in `AliHaFFMPEG/WorkbenchTheme.cs` with automatic `SystemColors.*` and `SystemColorMode.Classic` fallback whenever `SystemInformation.HighContrast` is active. Every Dark Studio pairing below was verified with `antislop-human/contrast-check.py`.

| Role | Hex | Surface | Measured Ratio | Purpose (R-25, R-31) |
|---|---|---|---|---|
| Window canvas (`WindowBg`) | `#1C1E22` | Root form | Base | Main workbench frame and dialog backdrop |
| Sidebar surface (`SidebarBg`) | `#22252B` | Left preset rail | Base | Grounds preset browser and GPU hint away from main canvas |
| Inspector / card surface (`CardBg`) | `#23262D` | Tabs / headers | Base | Active tab page and inspector card surface |
| Input / queue surface (`InputBg`) | `#181A1F` | Inputs / queue | Base | Recessed input controls, dropdowns, and queue list |
| Tab strip surface (`TabStripBg`) | `#1E2026` | Tab header strip | 8.50:1 (`#B4BCC8`) | Inactive inspector tabs and unused tab strip background |
| List header surface (`ListHeaderBg`) | `#202228` | Column headers | 10.71:1 (`#CBD5E1`) | `ModernListView` header cells and trailing `SysHeader32` strip |
| List alternating row (`ListAltRowBg`) | `#1C1F26` | Queue / preset rows | 14.54:1 (`#F3F4F6`) | Subtle alternating dark row contrast in `ModernListView` |
| Disabled input surface & text (`DisabledInputBg` / `DisabledText`) | `#1E2026` / `#A0AAB8` | Disabled inputs | 6.93:1 | Dark disabled `TextBox`, `ComboBox`, and `CheckBox` state |
| Disabled secondary/chip (`DisabledButtonBg` / `DisabledButtonText`) | `#21242B` / `#9EA7B5` | Disabled buttons | 6.40:1 | Readable disabled secondary and quick-flag chip buttons |
| Disabled primary CTA (`DisabledPrimaryBg` / `DisabledPrimaryText`) | `#243447` / `#94A3B8` | Disabled CTA | 4.94:1 | Disabled primary buttons (`Install Update`, etc.) |
| Log / footer surfaces (`LogBg` / `FooterBg`) | `#15171B` / `#181A1E` | Logs / statusbar | Base | Low-glare rolling output log and persistent bottom status bar |
| Primary ink (`TextPrimary`) | `#F3F4F6` | `#1C1E22` / `#23262D` / `#181A1F` | 15.17:1 / 13.76:1 / 15.82:1 | Labels, inputs, active values, and secondary buttons |
| Secondary ink (`TextSecondary`) | `#CBD5E1` | `#181A1E` / `#1F2228` / `#181A1F` | 11.73:1 / 10.73:1 / 11.72:1 | Checkboxes, inactive chips, and inspector summary banner |
| Muted ink (`TextMuted`) | `#B4BCC8` | `#22252B` / `#23262D` / `#202228` | 8.02:1 / 7.91:1 / 8.30:1 | Hints, empty prompts, inactive tabs, and `Canceled` status |
| Primary CTA (`AccentPrimary`) | `#005A9E` | `#FFFFFF` foreground | 7.10:1 | Primary `Convert`, `Apply Preset`, `OK`, and `Check for Updates` buttons |
| Selected / accent text (`AccentText`) | `#7CC0FF` | `#23262D` / `#22252B` / `#1C1E22` | 7.82:1 / 7.93:1 / 8.62:1 | Active tab labels, preset readout, and GitHub links |
| Visited link (`VisitedLink`) | `#C792EA` | `#23262D` / `#1C1E22` | 6.29:1 / 6.94:1 | Visited external links |
| Interactive control border (`BorderControl`) | `#707887` | `#282C34` / `#23262D` / `#181A1F` | 3.15:1 / 3.41:1 / 3.92:1 | Button and inactive chip borders (WCAG 1.4.11 >= 3.0:1) |
| Active border (`AccentBorder`) | `#3898FF` | `#1C1E22` / `#23262D` | 5.65:1 / 5.12:1 | Active tab underline, CTA border, and active chip outline |
| Modified badge (`BadgeModifiedFg` / `Bg`) | `#FCD34D` on `#3D2E14` | `#3D2E14` | 9.11:1 | Flags when an active built-in preset was customized |
| Status: Converting (`StatusConverting`) | `#FCD34D` | `#181A1F` | 12.07:1 | Warm amber paired with `"Converting..."` text |
| Status: Done (`StatusDone`) | `#4ADE80` | `#181A1F` | 9.99:1 | Bright mint green paired with `"Done"` text |
| Status: Kept original (`AccentText`) | `#7CC0FF` | `#181A1F` | 8.99:1 | Steel blue paired with `"Kept original"` text when bloat guard skips larger output |
| Status: Failed / Warning (`StatusFailed`) | `#FCA5A5` | `#181A1F` / `#23262D` | 9.17:1 / 7.98:1 | Soft coral error and compatibility warnings with explicit text |
| Status: Pending (`StatusPending`) | `#E2E8F0` | `#181A1F` | 14.12:1 | Crisp light neutral paired with `"Pending"` text |

Status is never communicated by color alone: every queue row, badge, toggle chip, and warning displays explicit text.

## Typography

- **UI font:** `Segoe UI`, 9pt regular for controls, tabs, and labels (native Windows legibility and DPI scaling).
- **Emphasis:** `Segoe UI`, 8.5pt-9pt bold for `lblSidebarTitle`, `lblActiveSummary`, `lblPresetInfo`, `lblWarnings`, and `btnConvert`; 15pt bold for `AboutForm` title (`lblTitle`).
- **Monospace:** `Consolas`, 8.5pt strictly for `txtCommandLine`, `txtAdvancedCommandPreview`, `txtExtraArgs`, `txtLog`, and `PresetBrowserForm` preview.

## Layout, States & Accessibility

- **Layout:** Responsive `Dock` and `TableLayoutPanel` two-column workbench (`ClientSize = 1160x680`, `MinimumSize = 1040x680`) keeping queue, paths, presets, and parameters visible together while adapting cleanly across default, resized, and maximized windows.
- **UI States (R-27):** Every data surface renders explicit empty, loading, and error states (queue empty prompt, preset search empty match state, media info default/probing text, log idle/running text, compatibility warning banner).
- **Keyboard & Screen Readers (R-32, R-39):**
  - `TabIndex` follows visual order across sidebar, toolbar, I/O strip, queue, all 6 inspector tabs, and statusbar, with each `Label` immediately preceding its paired control.
  - Every input, list, progress bar, toggle chip, and short-label button (`...`, `Del`) defines `AccessibleName`; dynamic status readouts (`lblMediaInfo`) use `AccessibleDescription` so UIA exposes live `Text`.
  - Every modal dialog sets `AcceptButton` and `CancelButton` so `Enter` and `Escape` work natively.
