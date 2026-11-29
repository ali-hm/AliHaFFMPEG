# Feature Specification: Modernized Workbench Controls and Tab Layout

**Feature Branch**: `master` (spec directory `specs/004-fluent-controls-tabs`)
**Created**: 2026-04-12
**Status**: Approved
**Input**: User request to modernize primitive WinForms control styles to match the Dark Studio workbench across all forms, add a dedicated `General` default tab with a `General + Video + Audio + Subtitle + Advanced + Command & Log` structure, and update live UI automation tests to match.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Modern Dark Control Styling Across All Forms (Priority: P1)

Users opening the application see cohesive, modern Dark Studio controls across the main workbench and all modal dialogs (`AboutForm`, `PresetBrowserForm`, `PresetNameForm`), without unstyled light-grey tab strips, bright 3D borders, stark white column headers, or glaring light-grey disabled input boxes.

**Why this priority**: Control chrome mismatches currently break visual polish across every surface even though the split-pane structure is modern.

**Independent Test**: Launch `AliHaFFMPEG.exe`, inspect all tabs, disabled inputs (`Video Bitrate` and `Target Size` when `CRF` is active), queue headers, checkboxes, progress bar, and modal dialogs (`About`, `Presets`, `Save Preset`), and toggle Windows High Contrast.

**Acceptance Scenarios**:

1. **Given** Dark Studio mode is active, **When** `MainForm` renders, **Then** the tab strip header area, tab borders, card containers, queue and preset list column headers (`SysHeader32`), disabled text fields, dropdown buttons, checkboxes, and progress bar all render with coordinated dark matte surfaces and WCAG AA contrast (`>= 4.5:1` text, `>= 3.0:1` boundaries and focus rings).
2. **Given** a button, dropdown, checkbox, or text field receives hover, press, focus, or disabled state, **When** the user interacts by mouse or keyboard (`Tab`/`Shift+Tab`, `Enter`/`Space`), **Then** each state provides distinct visual feedback and readable disabled ink without relying on color alone.
3. **Given** Windows High Contrast is enabled, **When** any form loads or receives `UserPreferenceChanged`, **Then** controls revert cleanly to OS `SystemColors.*` rendering with zero unreadable custom colors or clipped borders.

---

### User Story 2 - Dedicated General, Video, Audio, and Subtitle Tabs (Priority: P1)

Users opening conversion settings start directly on a **`General`** tab containing format, output naming, and trim range settings, followed by focused **`Video`**, **`Audio`**, **`Subtitle`**, **`Advanced`**, and **`Command & Log`** tabs, without any feature loss or layout clipping.

**Why this priority**: Putting `Output Format`, `Output Name`, and `Trim` in `General` and isolating `Subtitle` from `Audio` matches user mental models and commercial converter workflows.

**Independent Test**: Open the app on `General`, configure output format/name/trim, inspect `Video`, `Audio`, and `Subtitle` (verifying container guidance text), test quick-flag chips on `Advanced` and live preview/logs on `Command & Log`, and start a conversion to verify all setting tabs lock while converting.

**Acceptance Scenarios**:

1. **Given** `MainForm` starts, **When** the inspector renders, **Then** the **`General`** tab is selected by default and contains `Output Format`, `Output Name`, `Trim Start`, and `Trim End`.
2. **Given** the inspector tab bar, **When** inspecting tab order and contents, **Then** six tabs appear in sequence: `General`, `Video`, `Audio`, `Subtitle`, `Advanced`, and `Command & Log`, with `Audio Codec` and `Audio Bitrate` on `Audio`, and `Subtitles` plus concise format compatibility guidance on `Subtitle`.
3. **Given** a conversion is running, **When** input locking engages, **Then** controls in `General`, `Video`, `Audio`, `Subtitle`, and `Advanced` are disabled uniformly until conversion finishes or cancels.

---

### User Story 3 - Live UIA3 Click-Through Coverage for New Controls and Tabs (Priority: P2)

Developers and CI run `AliHaFFMPEG.UiTests` (`FlaUI.UIA3`) against the real built `AliHaFFMPEG.exe` and `ffmpeg.exe` to verify keyboard/UIA accessibility names, control enable/disable transitions, layout containment across window sizes and modals, drag-drop, and end-to-end conversions across the 6-tab layout.

**Why this priority**: Custom-painted WinForms controls must preserve native HWND/UIA3 semantics and layout bounds under real automation.

**Independent Test**: Build Release and run `dotnet test AliHaFFMPEG.UiTests -c Release --no-build`.

**Acceptance Scenarios**:

1. **Given** custom-styled controls (`TabControl`, `Button`, `ComboBox`, `TextBox`, `ListView`, `CheckBox`, `ProgressBar`), **When** `FlaUI.UIA3` queries `AutomationId`, `Name`, `IsEnabled`, `BoundingRectangle`, Win32 `CB_*` / `BM_CLICK` messages, and `TabItems`, **Then** every control responds identically to native controls with zero unnamed visible controls.
2. **Given** the 6-tab inspector (`General`, `Video`, `Audio`, `Subtitle`, `Advanced`, `Command & Log`), **When** `WinFormsClickThroughTests` checks default, `1040x680`, `1240x710`, and maximized windows plus all 3 modals, **Then** every control stays contained inside its parent with zero overlap or clipping.

### Edge Cases

- What happens when `ListView` (`lstQueue` or `lvPresets`) resizes wider than initial column widths? Both owner-drawn headers and trailing header space (`SysHeader32`) fill with dark header background so no bright strip flashes on resize or scrollbar toggle.
- What happens when `TextBox` (`txtVideoBitrate`, `txtTargetSizeMB`) transitions between enabled and disabled (`Enabled = false`)? Native `WM_CTLCOLORSTATIC` reflection paints the dark disabled surface and readable muted foreground cleanly instead of Windows grey.
- What happens when `MainForm` starts with `General` selected while compatibility warnings depend on `Video` + `Output Format`? Changing any control across `General`, `Video`, `Audio`, `Subtitle`, or `Advanced` still triggers `BuildParams()` and updates `lblActiveSummary`, `lblCodecInfo`, `lblWarnings`, and both command previews in real time.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST provide custom-rendered dark Fluent-inspired WinForms control subclasses in `AliHaFFMPEG` (`TabControl`, `Button`, `ComboBox`, `TextBox`, `RichTextBox`, `ListView`, `ProgressBar`, `CheckBox`, and card `Panel` frames) using pure `.NET 10` BCL APIs with zero third-party UI NuGet packages.
- **FR-002**: Custom controls MUST preserve native base classes, Win32 message contracts (`BM_CLICK`, `CB_GETCOUNT`, `CB_SETCURSEL`, `CBN_SELCHANGE`, `TCM_*`), keyboard navigation (`Tab`, `Shift+Tab`, `Enter`, `Space`, `Escape`, `Ctrl+Tab`), and UIA3 `AutomationId`/`Name`/`Value`/`SelectionItem`/`Toggle` patterns.
- **FR-003**: `TabControl` in `MainForm` MUST eliminate unstyled light-grey header strip and 3D light borders in Dark Studio mode, highlight active/hover/focused tabs with crisp contrast and `#3898FF` accent indicator, and restore native rendering automatically under `SystemInformation.HighContrast`.
- **FR-004**: `Button` controls MUST support distinct Primary (`#005A9E` CTA, 6px radius), Secondary (4px radius), and Chip (4px radius) styles with clear hover, pressed, focus ring (`>= 3:1`), and high-contrast readable disabled states (`>= 4.5:1` text) across all 4 forms (`MainForm`, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`).
- **FR-005**: `ComboBox` controls MUST render dark matte surfaces, custom anti-aliased chevron glyphs, rounded focus/hover borders, dark dropdown list items, and dark readable disabled states without bright Win32 GDI dropdown buttons.
- **FR-006**: `TextBox` and `RichTextBox` controls MUST render crisp dark/focus-accent borders, clean horizontal padding, and dark matte disabled backgrounds (`WM_CTLCOLORSTATIC` reflection) so disabled numeric/text fields never flash bright grey.
- **FR-007**: `ListView` (`lstQueue`, `lvPresets`) MUST owner-draw dark column headers including trailing `SysHeader32` space, hover/selected row states, and semantic status dot + text cues without color-only status.
- **FR-008**: `MainForm` inspector MUST organize settings into six tabs in exact order: `General` (default startup tab: `Output Format`, `Output Name`, `Trim Start`, `Trim End`), `Video`, `Audio` (`Audio Codec`, `Audio Bitrate`), `Subtitle` (`Subtitles` + concise guidance hint), `Advanced`, and `Command & Log`, while keeping `chkNotify` and `chkShutdown` accessible in the persistent bottom status bar and locking all setting tabs during active conversion.
- **FR-009**: `PresetBrowserForm` hint copy, `DESIGN.md`, `docs/architecture.md`, `docs/codebase-map.md`, `docs/CHANGELOG.md`, `scripts/capture-screenshots.ps1`, and `README.md` (if tab references/screenshots change) MUST stay synchronized with the 6-tab structure and zero em dashes.
- **FR-010**: `AliHaFFMPEG.UiTests` MUST validate all 6 tabs, `General` default selection, layout containment across window sizes (`1040x680`, `1240x710`, maximized) and modals, and full live ffmpeg conversion + drag-drop flows against the modernized controls.

### Key Entities

- **Inspector Tab Structure**: Six `TabPage` containers (`tabGeneral`, `tabVideo`, `tabAudio`, `tabSubtitle`, `tabAdvanced`, `tabCommand`) preserving all existing `ConversionSettings` fields and persistence keys (`presets.json`, `settings.json`).
- **Modern WinForms Control Family**: Subclasses (`ModernTabControl`, `ModernButton`, `ModernComboBox`, `ModernTextBox`, `ModernRichTextBox`, `ModernListView`, `ModernProgressBar`, `ModernCheckBox`, `ModernCardPanel`) shared across `MainForm`, `AboutForm`, `PresetBrowserForm`, and `PresetNameForm` via `WorkbenchTheme`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: All color pairings (enabled, hover, selected, disabled, focus rings, headers) pass WCAG AA contrast verified with `contrast-check.py` (`>= 4.5:1` normal text, `>= 3.0:1` non-text boundaries).
- **SC-002**: `dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended` completes with `0` warnings and `0` errors.
- **SC-003**: `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build` passes 100% (`306/306` or higher).
- **SC-004**: `dotnet test AliHaFFMPEG.UiTests -c Release --no-build` passes 100% (`8/8` live click-through suites covering all 6 tabs, window sizes, modals, drag-drop, and live conversion).
- **SC-005**: Live rendered screenshots captured by `scripts/capture-screenshots.ps1` confirm zero light-grey tab/header artifacts, zero bright disabled text boxes, and clean visual balance across all tabs.

## Assumptions

- `AliHaFFMPEG.Core` data models (`ConversionSettings`, `MyPreset`, `UiSettings`) require zero breaking schema changes because the tab reorganization only rearranges UI presentation and preserves all control `Name`/`AutomationId` properties and serialized settings.
- `ProgressBar` and `CheckBox` keep their existing `AutomationId` values (`progressBar1`, `chkNotify`, `chkShutdown`) so UI tests and screen readers continue locating them seamlessly.
