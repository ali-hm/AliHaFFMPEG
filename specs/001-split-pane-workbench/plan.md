# Implementation Plan: Split-Pane Commercial Workbench UI

**Branch**: `master` | **Date**: 2026-11-28 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/001-split-pane-workbench/spec.md`

## Summary

Redesign the `AliHaFFMPEG` desktop UI into a commercial Dark Studio Split-Pane Workbench (`Option 2` layout) while keeping `AliHaFFMPEG.Core` UI-free and 100% compatible with existing conversion settings, presets (`presets.json`), settings (`settings.json`), validation/security guards, and `AliHaFFMPEG.UiTests`. The layout places a searchable preset sidebar on the left (`txtPresetFilter`, saved presets, all 18 built-in presets, `Modified` indicator, `Presets...`, and hardware summary) and a two-row workbench on the right (queue action toolbar + dual I/O path bar + drag-drop queue + 4-tab parameter inspector `Video` / `Audio & Trim` / `Advanced` / `Command & Log` + shared warning strip + persistent bottom statusbar), styled with `.NET 10` `SystemColorMode.Dark`, WCAG AA verified Dark Studio colors, and automatic Windows `HighContrast` adaptation across `MainForm` and all modal dialogs.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0` Core, `net10.0-windows` WinForms UI, `Nullable=disable`)
**Primary Dependencies**: .NET 10 Base Class Library + `System.Windows.Forms` (`SystemColorMode.Dark`), zero third-party runtime NuGet packages (`xunit` in `Core.Tests`, `FlaUI.UIA3` in `UiTests`)
**Storage**: Local JSON files (`presets.json`, `settings.json`) and rolling `.log` files in `%APPDATA%\AliHaFFMPEG` (or `ALIHA_DATA_DIR`)
**Testing**: `AliHaFFMPEG.Core.Tests` (`xunit`, headless) and `AliHaFFMPEG.UiTests` (`FlaUI.UIA3`, live desktop UI + `ffmpeg.exe`)
**Target Platform**: Windows 10/11 desktop (`HighDpiMode.SystemAware`, `win-x64` single-file release)
**Project Type**: Desktop application (`AliHaFFMPEG` WinForms UI + `AliHaFFMPEG.Core` library)
**Performance Goals**: Immediate non-blocking startup (`ApplyCodecAndContainerLists` fallback, async encoder probing, 100ms debounced `ffprobe` media inspection, throttled log/progress UI updates)
**Constraints**: Zero em/en dashes (`R-02`), WCAG AA `>= 4.5:1` contrast (`R-25`), `SystemInformation.HighContrast` support, preserve all 19 `ConversionSettings` properties, zero clipped/overlapping controls from `1040x680` minimum size through maximized state
**Scale/Scope**: 1 main workbench form, 3 modal dialogs (`AboutForm`, `PresetBrowserForm`, `PresetNameForm`), 1 pure static Core helper addition (`FfmpegArgValidator.ToggleExtraArg`), updated UI tests and docs

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Preserve Existing Architecture & Stack**: PASS. All UI/theming/layout logic remains inside `AliHaFFMPEG` (`net10.0-windows`); `AliHaFFMPEG.Core` remains UI-free (`net10.0`) with zero `System.Windows.Forms` references.
- **II. Reuse Existing Owners & Patterns**: PASS. Extends `FfmpegArgValidator`, `MainForm`, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`, and `Program`; only one focused `WorkbenchTheme` helper consolidates shared dark/high-contrast palette rules across all 4 WinForms windows.
- **III. Zero Unjustified Dependencies**: PASS. Zero third-party NuGet dependencies added; relies exclusively on .NET 10 WinForms (`SystemColorMode.Dark`) and BCL.
- **IV. Backward Compatibility of Public APIs & Persistence Contracts**: PASS. Preserves all existing public `Core` signatures, `presets.json` (`MyPreset`), `settings.json` (`UiSettings`), `ALIHA_DATA_DIR`, and `AutomationId`s (only replacing top-level 3 tabs + `cmbQuickPreset` with the split-pane 4-tab inspector + `lstBuiltInPresets` while keeping all remaining IDs intact).
- **V. Security, Process Trust & Permission Conventions**: PASS. Zero changes to `ArgumentList`, `FfmpegArgValidator` safety rejections, `Downloader`/`AppUpdater` HTTPS/checksum/zip-slip guards, or path qualification rules.
- **VI. Avoid Unrelated Refactoring & Unnecessary File Churn**: PASS. Changes strictly scoped to split-pane workbench UI, `FfmpegArgValidator.ToggleExtraArg`, tests, screenshot script, and synced docs.
- **VII. Minimal, Maintainable, Culture-Safe Changes**: PASS. Uses `CultureInfo.InvariantCulture`, `StringComparison.Ordinal*`, `converting`/`IsDisposed` guards, `UserPreferenceChanged` cleanup, and verified WCAG AA contrast.
- **VIII. Regression Tests for Modified Behavior**: PASS. Adds `FfmpegArgValidator.ToggleExtraArg` tests in `AliHaFFMPEG.Core.Tests` and updates/expands `AliHaFFMPEG.UiTests` to cover the split-pane workbench, preset filter, quick-flag chips, multi-size layout bounds, and full conversion flows.
- **IX. Validate Compatibility with Existing Consumers**: PASS. Callers across `MainForm`, `Core.Tests`, `UiTests`, and `capture-screenshots.ps1` mapped in `docs/codebase-map.md`.
- **X. Ground Planning in Verified Repository Evidence**: PASS. Grounded in direct file reads, `codebase-memory-mcp` coverage checks, `.NET 10` `SystemColorMode` probe, and `contrast-check.py` runs.

**Post-Design Re-check**: All gates PASS with zero violations requiring `Complexity Tracking`.

## Project Structure

### Documentation (this feature)

```text
specs/001-split-pane-workbench/
├── spec.md              # Feature specification
├── plan.md              # This implementation plan
├── research.md          # Phase 0 decisions (WinForms Dark Mode, layout, quick flags)
├── data-model.md        # Preset selection, modified state, and quick-flag state transitions
├── quickstart.md        # Contrast, build, Core test, UI test, and visual capture steps
├── contracts/
│   └── ui-contract.md   # Core helper contract + AutomationId & persistence contract
├── checklists/
│   └── requirements.md  # Spec quality checklist
└── tasks.md             # Phase 2 implementation checklist (/speckit-tasks)
```

### Source Code (repository root)

```text
AliHaFFMPEG.Core/
└── FfmpegArgValidator.cs              # Add pure ToggleExtraArg(existingArgs, flagSequence)

AliHaFFMPEG.Core.Tests/
└── SecurityValidatorTests.cs          # Add unit tests for ToggleExtraArg

AliHaFFMPEG/
├── Program.cs                         # Set SystemColorMode.Dark when !HighContrast
├── WorkbenchTheme.cs                  # Dark Studio + HighContrast tokens and WinForms styling helpers
├── MainForm.Designer.cs               # Split-pane workbench TableLayoutPanel layout + 4 inspector tabs
├── MainForm.cs                        # Sidebar preset filter/list, Modified badge, quick flags, dual command sync, theme hooks
├── AboutForm.cs                       # Apply WorkbenchTheme + HighContrast link/surface colors
├── PresetBrowserForm.cs               # Apply WorkbenchTheme + HighContrast list/surface colors
└── PresetNameForm.cs                  # Apply WorkbenchTheme + HighContrast input/surface colors

AliHaFFMPEG.UiTests/
└── WinFormsClickThroughTests.cs       # Update & extend FlaUI click-through and layout containment tests

scripts/
└── capture-screenshots.ps1            # Update inspector tab capture for docs/screenshots/

docs/ & root docs:
├── DESIGN.md                          # Document Dark Studio palette, WCAG AA ratios, split-pane hierarchy
├── README.md                          # Update UI overview / screenshots
├── docs/architecture.md               # Update UI module summary
├── docs/codebase-map.md               # Update UI file table (WorkbenchTheme.cs)
└── docs/CHANGELOG.md                  # Add [2026-11] Changed entry for Split-Pane Workbench UI
```

**Structure Decision**: Keep the existing two-project `AliHaFFMPEG` + `AliHaFFMPEG.Core` solution structure unchanged, adding only `AliHaFFMPEG/WorkbenchTheme.cs` in the UI project to centralize palette and control styling across all four WinForms windows.

## Complexity Tracking

No Constitution Principle violations.
