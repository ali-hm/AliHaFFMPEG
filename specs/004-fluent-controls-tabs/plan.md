# Implementation Plan: Modernized Workbench Controls and Tab Layout

**Branch**: `master` (`specs/004-fluent-controls-tabs`) | **Date**: 2026-04-12 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/004-fluent-controls-tabs/spec.md`

## Summary

Modernize WinForms controls across all 4 desktop forms (`MainForm`, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`) using pure `.NET 10` custom-painted control subclasses (`ModernControls.cs` integrated via `WorkbenchTheme.cs`) with verified WCAG AA contrast and automatic High Contrast fallback, reorganize `MainForm` inspector settings into 6 focused tabs (`General` default, `Video`, `Audio`, `Subtitle`, `Advanced`, `Command & Log`), and update `AliHaFFMPEG.UiTests`, `scripts/capture-screenshots.ps1`, and repository docs to match.

## Technical Context

**Language/Version**: C# / `.NET 10` (`net10.0` Core, `net10.0-windows` WinForms UI + UI tests)
**Primary Dependencies**: Zero external runtime NuGet packages (`System.Windows.Forms`, `System.Drawing`, Win32 `user32`/`gdi32`/`dwmapi` P/Invoke only); `xunit` and `FlaUI.UIA3` in test projects
**Storage**: Unchanged (`%APPDATA%\AliHaFFMPEG\presets.json` and `settings.json` via `AppUpdater.WriteFileAtomically`)
**Testing**: `dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build` + live `dotnet test AliHaFFMPEG.UiTests -c Release --no-build` + `contrast-check.py` + `scripts/capture-screenshots.ps1`
**Target Platform**: Windows 10 / Windows 11 (`x64`, `HighDpiMode.SystemAware`)
**Project Type**: Windows Desktop GUI (`AliHaFFMPEG`) over pure domain library (`AliHaFFMPEG.Core`)
**Performance Goals**: Zero UI thread flicker or blocking during paint/resize (`DoubleBuffered` / `OptimizedDoubleBuffer` and cached GDI resources)
**Constraints**: Preserve all `ConversionSettings`/`MyPreset`/`UiSettings` serialization compatibility, Win32 `CB_*`/`BM_CLICK` test messages, UIA3 `AutomationId`/`Name` patterns, and `HighContrast` OS theme support.
**Scale/Scope**: 4 WinForms dialogs/windows (`MainForm`, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`), 6 inspector tabs, 1 live UI test suite (`8` test methods).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Preserve Existing Architecture & Stack**: PASS (`AliHaFFMPEG.Core` untouched; all WinForms styling lives in `AliHaFFMPEG`).
- **II. Reuse Existing Owners & Patterns**: PASS (Extends `WorkbenchTheme`, `MainForm`, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`, and `WinFormsClickThroughTests`; one cohesive `ModernControls.cs` file for WinForms subclass overrides).
- **III. Zero Unjustified Dependencies**: PASS (Zero third-party NuGet dependencies).
- **IV. Backward Compatibility of Public APIs & Persistence**: PASS (No Core signatures or `presets.json`/`settings.json` schemas change; all control `Name`/`AutomationId` properties preserved except splitting `tabAudioTrim` cleanly).
- **V. Security, Process Trust & Permission Conventions**: PASS (No subprocess/updater/trust-boundary behavior modified; custom GDI brushes properly disposed).
- **VI. Avoid Unrelated Refactoring & Unnecessary File Churn**: PASS (Scoped strictly to control styles, 6-tab layout, UI tests, screenshot helper, and synchronized docs).
- **VII. Minimal, Maintainable, Culture-Safe Changes**: PASS (WCAG AA contrast verified via `contrast-check.py`, `HighContrast` fallback preserved, sequential `TabIndex`, zero em dashes).
- **VIII. Regression Tests for Modified Behavior**: PASS (`AliHaFFMPEG.UiTests` updated to test all 6 tabs, `General` default, containment across sizes, and live controls).
- **IX. Validate Compatibility with Existing Consumers**: PASS (`Core.Tests`, `UiTests`, Roslyn analyzers, and live screenshot capture).
- **X. Ground Planning in Verified Repository Evidence**: PASS (`docs/architecture.md`, `docs/codebase-map.md`, `DESIGN.md`, `WorkbenchTheme.cs`, all 4 forms, and `WinFormsClickThroughTests.cs` inspected).

## Project Structure

### Documentation (this feature)

```text
specs/004-fluent-controls-tabs/
├── spec.md
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── checklists/
│   └── requirements.md
└── contracts/
    └── ui-controls-contract.md
```

### Source Code (repository root)

```text
AliHaFFMPEG/
├── ModernControls.cs                   # Pure .NET 10 WinForms subclasses (Tab, Button, ComboBox, TextBox, RichTextBox, ListView, ProgressBar, CheckBox, CardPanel)
├── WorkbenchTheme.cs                   # Extended Dark Studio tokens (disabled/tab/header states) + styling dispatchers
├── MainForm.Designer.cs / .cs          # 6-tab layout (General default, Video, Audio, Subtitle, Advanced, Command & Log) + modern control types + SetConvertingUiState updates
├── AboutForm.Designer.cs / .cs         # ModernButton + ModernProgressBar integration
├── PresetBrowserForm.Designer.cs / .cs # ModernListView + ModernButton + updated lblHint text
└── PresetNameForm.Designer.cs / .cs    # ModernTextBox + ModernButton integration
AliHaFFMPEG.UiTests/
└── WinFormsClickThroughTests.cs        # Updated 6-tab tests (General default, Audio, Subtitle, layout containment, drag-drop indices, live conversion)
scripts/
└── capture-screenshots.ps1             # Updated to capture all 6 inspector tabs cleanly
```

**Structure Decision**: Single cohesive `AliHaFFMPEG/ModernControls.cs` file implements all pure `.NET 10` WinForms custom-painted subclasses consumed directly by Designer files and `WorkbenchTheme.cs`, keeping `AliHaFFMPEG.Core` untouched.

## Complexity Tracking

No constitution violations; no extra projects or third-party dependencies introduced.
