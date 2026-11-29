# Research: Modernized Workbench Controls and Tab Layout

## 1. Custom Dark WinForms Controls Without Third-Party Packages

- **Decision**: Subclass native WinForms controls (`TabControl`, `Button`, `ComboBox`, `TextBox`, `RichTextBox`, `ListView`, `ProgressBar`, `CheckBox`, `Panel`) inside `AliHaFFMPEG/ModernControls.cs` and wire them through `WorkbenchTheme.cs` and Designer declarations.
- **Rationale**:
  - `.NET 10` WinForms `Application.SetColorMode(SystemColorMode.Dark)` still delegates `SysTabControl32` background/border, `Button` `FlatStyle.Flat` geometry, disabled `EDIT` (`WM_CTLCOLORSTATIC`), `ComboBox` GDI dropdown buttons, `ListView` `SysHeader32` headers, `ProgressBar`, and `Panel` `FixedSingle` frames to legacy light/sharp Win32 chrome.
  - Subclassing the real controls keeps every native HWND class (`SysTabControl32`, `BUTTON`, `COMBOBOX`, `EDIT`, `RICHEDIT50W`, `SysListView32`), Win32 automation message (`BM_CLICK`, `CB_GETCOUNT`, `CB_SETCURSEL`, `CBN_SELCHANGE`), keyboard behavior (`Tab`, `Ctrl+Tab`, `Enter`, `Space`, `Escape`), and UIA3 pattern (`TabItem`, `Invoke`, `Value`, `SelectionItem`, `Toggle`) intact while introducing zero NuGet dependencies (Constitution Principle III).
- **Alternatives considered**:
  - Third-party WinForms skinning NuGet libraries (ReaLTaiizor, MetroFramework, Syncfusion): Rejected under Constitution Principle III and maintainability risk.
  - Replacing native controls with custom `UserControl` / `Label` panels: Rejected because it breaks Win32 `CB_*`/`BM_CLICK` messages, keyboard navigation, and UIA3 `ControlType` semantics (`antislop-human` R-39).

## 2. Disabled TextBox & ListView Header Painting Mechanics

- **Decision**: Override reflected `WM_CTLCOLORSTATIC` (`0x2138`) and `WM_CTLCOLOREDIT` (`0x2133`) plus `WM_NCPAINT` (`0x0085`) and `EM_SETMARGINS` (`0x00D3`) in `ModernTextBox`, and pair `OwnerDraw = true` with a child `SysHeader32` (`LVM_GETHEADER = 0x101F`) `NativeWindow` subclass in `ModernListView`.
- **Rationale**:
  - Windows `EDIT` ignores `.BackColor` when `Enabled = false` and queries `WM_CTLCOLORSTATIC` from the parent (reflected back to the control by WinForms). Returning a cached dark `HBRUSH` with `#A0AAB8` text on `#1E2026` (`6.93:1` WCAG AA) completely eliminates glaring light-grey disabled boxes (`txtVideoBitrate`, `txtTargetSizeMB`) without wrapping inputs in extra `Panel` containers that alter layout containment or `AutomationId` rects.
  - `ListView.OwnerDraw` paints defined column headers (`File`, `Status`, `Preset`, `What it does`), while subclassing the child `SysHeader32` fills any trailing empty header width and bottom border in `TabHeaderBg` (`#202228`).
- **Alternatives considered**:
  - Setting `ReadOnly = true` instead of `Enabled = false`: Rejected because `ReadOnly` inputs remain tab-stoppable/editable-looking and break `txt.IsEnabled == false` assertions in `AliHaFFMPEG.UiTests`.

## 3. High Contrast & Accessibility Verification

- **Decision**: Gate all custom painting on `!SystemInformation.HighContrast` (reverting to `SystemColors.*` and native styles whenever High Contrast is toggled via `UserPreferenceChanged`), and enforce `>= 4.5:1` text contrast and `>= 3.0:1` non-text boundary/focus contrast verified via `contrast-check.py`.
- **Rationale**: Ensures compliance with `DESIGN.md`, `AGENTS.md`, `antislop-human` (`R-25`, `R-32`, `R-34`, `R-39`), and Constitution Principle VII.

## 4. Six-Tab Inspector Layout (`General` Default)

- **Decision**: Organize `MainForm` inspector tabs into `General` (selected by default), `Video`, `Audio`, `Subtitle`, `Advanced`, and `Command & Log`.
- **Rationale**:
  - Moves `Output Format`, `Output Name`, `Trim Start`, and `Trim End` into `General` so format, naming, and clip range are immediately visible at launch.
  - Separates `Audio` (`Audio Codec`, `Audio Bitrate`) and `Subtitle` (`Subtitles` + concise container compatibility guidance) cleanly instead of crowding unrelated controls into `Audio & Trim`.
  - Retains `chkNotify` and `chkShutdown` in the persistent bottom status bar (`pnlStatusBar`) so users can toggle post-conversion actions from any active tab.
- **Alternatives considered**:
  - Moving `chkNotify`/`chkShutdown` into `General`: Rejected because burying completion toggles inside one tab hides them while monitoring progress on `Video` or `Command & Log`, and breaks persistent status-bar discovery.
