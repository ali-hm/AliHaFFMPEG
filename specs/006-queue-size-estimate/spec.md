# Feature Specification: Queue Output Size Estimation, Dark Scrollbars, and Responsive Video Layout

**Feature Branch**: `master` (spec directory `specs/006-queue-size-estimate`)
**Created**: 2026-11-28
**Status**: Draft
**Input**: User request: (1) fix GitHub Actions UI test failure where `Video.cmbTune` escapes `tabs` container bounds at `Minimum(1040x680)`, (2) darken light/old-fashioned scrollbars in the queue files list and scrollable workbench controls, (3) display estimated (pre-conversion) and actual (post-conversion) output file size for each queued file in a dedicated queue column, and (4) bump the application version to `3.0.0`, rebuild Release, refresh README screenshots, and commit locally.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Per-File Estimated and Actual Output Size Column (Priority: P1)

Users adding one or multiple media files to the conversion queue see a dedicated `Est. / Output` column showing a live projected output size before conversion starts and the exact actual file size plus percentage delta once each file finishes converting.

**Why this priority**: Users compressing videos or audio want immediate per-file visibility into how codec, quality, target size, bitrate, resolution scale, or trim settings change each queued file's output footprint before waiting for encoding.

**Independent Test**: Add multiple files to the queue, wait for background media probing to finish, verify the `Est. / Output` column updates live when toggling `Target Size`, `Video Bitrate`, `CRF`, `Scale`, `Trim`, or audio-only formats, then convert a sample file and verify the row transitions to the exact measured output size and savings percentage.

**Acceptance Scenarios**:

1. **Given** a user adds one or more files to the queue, **When** media inspection metadata becomes available, **Then** the `Est. / Output` column displays an estimated output size (`~X.Y MB`) for CRF/Auto Optimal modes or a high-precision estimate (`X.Y MB` target/bitrate/audio/copy) reflecting active conversion settings.
2. **Given** queued pending items exist and the user changes quality mode (`CRF`, `Video Bitrate`, `Target Size (MB)`, `Auto Optimal`), codec, scale height, audio bitrate, format, or trim bounds, **When** settings refresh, **Then** every pending queue row recalculates and updates its `Est. / Output` cell without re-running media probes.
3. **Given** a queue item completes conversion successfully, **When** output file size is measured on disk, **Then** the row's `Est. / Output` column updates to the exact formatted output size and percentage change against input size (for example, `14.2 MB (-52%)`), and keeps that exact result even if pending settings are changed afterward.
4. **Given** a newly dropped or queued file has not yet been inspected, **When** `ffprobe` is available and idle, **Then** background probing fills its `SourceInfo` quietly in turn without blocking UI responsiveness, showing `...` or `Estimating...` until metadata arrives and `-` when duration/size cannot be determined.

---

### User Story 2 - Minimum Window Video Tab Containment & Dark Theme Scrollbars (Priority: P1)

Users opening the workbench at minimum size (`1040x680`) on Windows desktop or CI runners see all `Video` tab controls neatly inside tab bounds with zero clipping or overlap, and see dark-themed native scrollbars in the queue files list and other scrollable controls matching Dark Studio mode.

**Why this priority**: CI UI automation fails when `Video.cmbTune` overflows `tabs` at `1040x680` under taller runner caption/border metrics, and light system scrollbars visually clash with the Dark Studio workbench theme.

**Independent Test**: Launch the app, load a multi-file queue exceeding visible list height plus a long preset list, resize to `1040x680`, verify all `Video` controls stay strictly inside `tabs` bounds (including with `lblWarnings` visible), and visually inspect captured screenshots to confirm dark scrollbars on `lstQueue` and scrollable controls while High Contrast keeps system colors.

**Acceptance Scenarios**:

1. **Given** the application runs at `1040x680` minimum size (including runners with thicker window chrome and multi-line warning strips), **When** selecting every inspector tab including `Video`, **Then** every control (`cmbVideoCodec`, `cmbQualityMode`, `cmbCrf`, `txtVideoBitrate`, `chkTwoPass`, `txtTargetSizeMB`, `cmbPreset`, `cmbScale`, `chkPreventUpscale`, `cmbFps`, `cmbPixFormat`, `cmbProfile`, `cmbLevel`, `cmbTune`, `cmbTargetQuality`) fits strictly inside `tabs` bounds.
2. **Given** Dark Studio mode is active and any scrollable control (`lstQueue`, `lstBuiltInPresets`, `lvPresets`, `txtLog`, `txtCommandLine`, `txtAdvancedCommandPreview`) displays vertical or horizontal scrollbars, **When** rendered on Windows, **Then** the scrollbars use native Windows dark explorer styling rather than bright light-mode classic scrollbars.
3. **Given** Windows High Contrast mode is enabled, **When** theme change triggers, **Then** controls revert cleanly to standard system colors and system scrollbar styling.

---

### User Story 3 - Major Version 3.0.0 Release Packaging and Refreshed Screenshots (Priority: P2)

Maintainers bumping the project to `3.0.0` produce a verified Release build and self-contained publish artifact, refresh `docs/screenshots/*.png` against the updated UI, synchronize documentation and changelog history, and commit changes locally without pushing remote tags or publishing external releases prematurely.

**Why this priority**: Major UI and compression enhancements culminating in per-file output estimation merit a clean `3.0.0` build and accurate visual documentation before any release push.

**Independent Test**: Verify `<Version>3.0.0</Version>` in `AliHaFFMPEG.csproj`, run full Release build, single-file publish, `Core.Tests`, `UiTests`, and `./scripts/capture-screenshots.ps1`, inspect updated PNGs, and confirm clean git commit on `master`.

**Acceptance Scenarios**:

1. **Given** all implementation and validation fixes pass, **When** the project version is updated to `3.0.0`, **Then** the compiled window title, About dialog, and `AppVersionTests` reflect `3.0.0`.
2. **Given** the updated Release binary runs, **When** capturing documentation screenshots, **Then** `docs/screenshots/*.png` display the `3.0.0` title, compact `Video` layout, `Est. / Output` queue column, and dark scrollbars cleanly.

### Edge Cases

- What happens when `QueueItem` uses `TargetSizeMb` (`25 MB`) with a `60s` clip vs a `2h` clip where minimum audio bitrate consumes most of the budget? `OutputSizeEstimator` computes total estimated bytes from `CommandBuilder.ComputeTargetBitrate` + audio stream bitrate so estimates stay faithful to the actual command passed to `ffmpeg`.
- What happens when `QualityMode.AutoOptimal` is selected before conversion starts? Because exact perceptual CRF is only discovered by sampling during encoding, the estimator derives a representative default CRF from `CommandBuilder.GetDefaultAutoOptimalCrf` (adjusted slightly for `High`/`Compact` target levels) and prefixes `~` to make clear the size is approximate.
- What happens when `InputPath` is a still image or missing/zero-duration file, or when `ffprobe` is absent? Estimation returns unavailable (`null`) cleanly without throwing, displaying `-` in `Est. / Output`.
- What happens if queued items are cleared or removed while background queue probing is running? Pending background probe requests observe cancellation/disposal and safely ignore stale items no longer in `_queue`.
- What happens when `lstQueue` or `MainForm` resizes down to `1040x680` or up to `Maximized`? Column widths (`File`, `Est. / Output`, `Status`) scale proportionally so none collapse or clip horizontally.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `AliHaFFMPEG.Core` MUST provide pure, UI-free output size estimation logic (`OutputSizeEstimator`) handling video CRF, Auto Optimal, Bitrate, Target Size (MB), video stream copy, audio-only containers, and GIF/unsupported cases using `CultureInfo.InvariantCulture` formatting and `CommandBuilder` bitrate/duration math.
- **FR-002**: `MainForm` queue (`lstQueue`) MUST include a third `Est. / Output` column (`colEstimatedSize`) showing estimated output size (`~...` or target size) for `Pending` items, updating live when conversion settings change, and showing actual converted output size plus percentage delta when `Done`.
- **FR-003**: Unprobed queued files MUST be inspected quietly in the background (when `ffprobe` is installed and no conversion is running) to populate `QueueItem.SourceInfo` and refresh each item's estimate safely on the UI thread with disposal/cancellation guards.
- **FR-004**: `MainForm.Designer.cs` `Video` tab grid and right-pane split ratio MUST fit all `Video` controls inside `tabs` at `MinimumSize(1040, 680)` even with multi-line warnings and taller window caption/frame metrics, verified by `AliHaFFMPEG.UiTests`.
- **FR-005**: `ModernControls.cs` and `WorkbenchTheme.cs` MUST apply Windows native `DarkMode_Explorer` scrollbar theming to `ModernListView` (`lstQueue`, `lvPresets`), `ModernRichTextBox` (`txtLog`, `txtCommandLine`, `txtAdvancedCommandPreview`), and `ListBox` (`lstBuiltInPresets`) when handle is created or Dark mode is active, reverting cleanly under `SystemInformation.HighContrast`.
- **FR-006**: `AliHaFFMPEG.csproj` `<Version>` MUST be updated to `3.0.0`, Release build + single-file `win-x64` publish verified, `docs/screenshots/*.png` refreshed via `scripts/capture-screenshots.ps1`, documentation (`README.md`, `DESIGN.md`, `docs/architecture.md`, `docs/codebase-map.md`, `docs/memory/project.md`, `docs/CHANGELOG.md`) synchronized without em/en dashes, and all validated changes committed locally on `master`.

### Key Entities

- **OutputSizeEstimate**: Immutable estimation result containing estimated byte count, formatted display text, and an `IsApproximate` indicator (`true` for CRF/Auto Optimal/GIF heuristics; `false` for deterministic Target Size, Bitrate, Audio-only, or Stream Copy calculations).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: `WinFormsClickThroughTests.ClickThrough_LayoutContainment_AcrossTabs_WindowSizes_AndModals` passes at `Minimum(1040x680)`, `Default(1160x680)`/`1240x710`, and `Maximized` with zero containment failures on `Video` tab controls (including when warnings are visible).
- **SC-002**: `lstQueue`, `lstBuiltInPresets`, `lvPresets`, and `txtLog` display dark native scrollbars on Dark Studio mode when content overflows, verified via captured screenshots and clean High Contrast fallback.
- **SC-003**: Every queued item displays a live size estimate in `Est. / Output` once metadata is available, updates immediately when settings change, and displays exact output size + savings percentage upon completion (`Core.Tests` + `UiTests` verified).
- **SC-004**: Application version reports `3.0.0` across assembly metadata, window title, About dialog, and `win-x64` publish output, with clean `Core.Tests`, `UiTests`, Roslyn analyzer build, and refreshed `docs/screenshots/*.png`.

## Assumptions

- Windows 10/11 desktops and `windows-latest` runners support `uxtheme.dll` `SetWindowTheme(hwnd, "DarkMode_Explorer", null)`; calls fail-safe gracefully if unavailable on older builds.
- CRF and Auto Optimal size estimates are inherently scene-complexity approximations; prefixing `~` keeps expectations accurate without misleading users into treating VBR CRF projections as exact byte guarantees.
- Local `v3.0.0` commit stays on `master` without pushing commits, creating tags, or publishing a GitHub release unless later requested.
