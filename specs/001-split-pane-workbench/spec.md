# Feature Specification: Split-Pane Commercial Workbench UI

**Feature Branch**: `master`

**Created**: 2026-11-28

**Status**: Draft

**Input**: User description: "Commercial split-pane dark workbench layout (Option 2) with full access to all existing conversion parameters, preset management, direct file and output path editing, queue controls, advanced arguments, command preview, and live logging."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Single-Screen Preset, Path, and Queue Conversion (Priority: P1)

A user opens the converter and sees presets on the left, file input, destination folder, queue actions, and the conversion queue in the upper-right workspace, conversion settings in the lower-right inspector, and a persistent progress/convert bar at the bottom. Without switching away to separate top-level screens, the user can pick a preset, type, browse, or drag-and-drop media files and destination folders, start conversion, monitor progress, and cancel or retry failed items.

**Why this priority**: The primary value of the split-pane workbench is allowing everyday single-file and batch conversions from one unified workspace without losing any direct path entry, queue controls, or conversion options.

**Independent Test**: Can be fully tested by launching the app, picking a built-in preset from the sidebar, adding or typing a valid media file and output folder, converting it, and verifying output creation, queue status transitions, retry/remove/clear actions, and persistent status progress.

**Acceptance Scenarios**:

1. **Given** an empty workbench, **When** the user launches the application, **Then** the preset sidebar, input and destination path fields, empty-queue drop prompt, media metadata prompt, four-tab parameter inspector, and bottom status/convert bar are all visible and usable within the default window size.
2. **Given** media files added by drag-and-drop, file browser, or typed input path, **When** the user selects a file in the queue and clicks Convert, **Then** the application probes and displays media details, runs the conversion with live progress bar and status updates, updates the queue row to Done, and optionally notifies or triggers post-run actions if selected.
3. **Given** a running batch or single conversion, **When** the user clicks Cancel, or later clicks Retry Failed, Remove Selected, or Clear Queue, **Then** each queue operation updates item state and empty/summary cues accurately without requiring tab switches.

---

### User Story 2 - Full Parameter Control & Advanced Argument Customization (Priority: P1)

A power user needs complete control over every video, audio, subtitle, trim, output naming, and custom command-line argument without sacrificing the split-pane layout. Changing any parameter immediately updates the generated command preview, validation warnings, and active preset state indicator.

**Why this priority**: Preserving full parameter parity and user freedom is mandatory so existing workflows, hardware encoding, 2-pass target sizing, trimming, and custom extra arguments work identically to before.

**Independent Test**: Can be fully tested by switching across all four inspector tabs (`Video`, `Audio & Trim`, `Advanced`, `Command & Log`), editing each setting (including quality mode toggles and extra arguments), and verifying live command preview updates, compatibility warnings, and disabled/enabled control rules.

**Acceptance Scenarios**:

1. **Given** the `Video` inspector tab, **When** the user edits Video Codec, Quality Mode (`CRF`, `Video Bitrate`, `Target Size (MB)`), CRF/Quality, Video Bitrate, Target Size, Encoder Preset, Scale, Frame Rate, Pixel Format, Profile, Level, or Tune, **Then** dependent controls enable or disable appropriately, codec guidance and compatibility warnings appear inline, and the generated command reflects every change.
2. **Given** the `Audio & Trim` inspector tab, **When** the user changes Output Format, Audio Codec, Audio Bitrate, Subtitles, Trim Start, Trim End, or Output Naming Mode, **Then** container compatibility checks run immediately and the live command preview updates.
3. **Given** the `Advanced` inspector tab, **When** the user types custom extra arguments or toggles quick flag shortcuts (`+faststart`, `-an`, `-vn`, `-map 0`), **Then** dangerous or malformed options are rejected with a clear validation message, valid options appear immediately in the inline live command preview, and the full command and live log remain inspectable under `Command & Log`.

---

### User Story 3 - Sidebar Preset Filtering, Custom Saving & Live Diagnostics (Priority: P2)

A user wants to filter built-in presets, browse the complete preset catalog, save or delete custom presets, see immediately when manual edits diverge from a selected preset, and copy commands or inspect logs and about/update information.

**Why this priority**: Fast preset discovery, custom preset persistence, and clear modified-state cues make the split-pane layout genuinely faster for repeat workflows while preserving full saved-preset compatibility.

**Independent Test**: Can be fully tested by typing in the preset filter, selecting a built-in preset, tweaking a parameter to trigger the modified indicator, saving a custom preset, restarting the application to verify persistence, deleting the saved preset, opening the full preset browser and about dialog, and using Copy Command / Open Last Log.

**Acceptance Scenarios**:

1. **Given** presets in the sidebar, **When** the user types a filter query, **Then** matching built-in presets remain visible while non-matching items hide until cleared, and clicking `Presets...` opens the full searchable catalog of all 18 built-in presets.
2. **Given** an active built-in or saved preset, **When** the user manually modifies any parameter, **Then** the UI clearly indicates custom/modified settings and lets the user save as a new or overwritten custom preset or delete an existing saved preset.
3. **Given** the `Command & Log` tab or top toolbar, **When** the user clicks Copy Command, Open Last Log, Open Output Folder, or About, **Then** each action executes or opens the corresponding dialog with keyboard Escape dismissal and accessible labels intact.

---

### User Story 4 - High-Contrast Adaptation, Window Resizing & Accessibility (Priority: P3)

A user resizes or maximizes the workbench window, switches Windows High Contrast mode, or navigates strictly by keyboard and assistive technology. Every panel reflows cleanly without overlapping or clipped controls, text remains readable above AA contrast thresholds, and every interactive element retains clear accessible names and visual tab order.

**Why this priority**: Commercial polish requires consistent layout behavior across window sizes and compliant accessibility across dark and high-contrast themes.

**Independent Test**: Can be fully tested by resizing to minimum size, intermediate size, and maximized state, toggling Windows High Contrast, cycling focus with Tab/Shift+Tab, and auditing accessible names and non-overlapping control bounds.

**Acceptance Scenarios**:

1. **Given** the main workbench window at minimum supported dimensions, intermediate sizes, and maximized size, **When** the user resizes the window or switches inspector tabs, **Then** no controls clip, overlap, or spill outside the window bounds, and the sidebar, queue, and inspector remain proportionally usable.
2. **Given** standard dark theme or Windows High Contrast mode, **When** the application renders text, buttons, status pills, warnings, and modal dialogs, **Then** status is always paired with explicit text (never color alone), normal text meets >= 4.5:1 contrast in dark theme, and High Contrast mode switches cleanly to system colors.

### Edge Cases

- What happens when the window is resized down to its minimum allowed width and height while a multi-line compatibility warning is active? Warning text wraps or fits inside its allocated space without hiding action buttons or clipping inspector controls.
- What happens when a user switches from a video preset to an audio-only format (`mp3`, `m4a`, `wav`) or `gif`? Video-only and incompatible controls disable cleanly without clearing user-visible layout structure, and warnings/command preview update consistently.
- What happens when an existing user upgrades with saved `presets.json` and `settings.json` files? All previously saved presets, destination folder, and post-run preferences load cleanly without schema breakage or silent overwrites.
- What happens when `ffmpeg.exe` is missing at startup or a preset references an encoder absent from the local binary? Hardware summary and missing-codec warnings remain clearly visible inside the workbench, and the missing-tool prompt still guides the user to the About dialog.
- What happens when the user presses `Enter` inside single-line inputs or `Escape` in modal dialogs (`About`, `Presets`, `Save Preset`)? Dialogs close or confirm cleanly via default/cancel actions without unintended side effects.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST present a split-pane workbench layout containing: (a) a left preset and hardware summary sidebar, (b) a top action bar for queue actions (`Add Files`, `Remove Selected`, `Retry Failed`, `Clear Queue`, `About`, primary `Convert` / `Cancel`), (c) editable input file and destination folder path controls (`...` browse, add single file to queue, `Open Output Folder`), (d) a conversion queue with drag-and-drop and selected media metadata summary, (e) a four-tab parameter inspector (`Video`, `Audio & Trim`, `Advanced`, `Command & Log`), and (f) a bottom progress bar with `Show message when done` and `Shut down PC when done` options.
- **FR-002**: System MUST expose every conversion parameter available in the current product without omissions: `Video Codec`, `Quality Mode` (`CRF`, `Video Bitrate`, `Target Size (MB)`), `CRF / Quality`, `Video Bitrate`, `Target Size (MB)`, `Encoder Preset`, `Scale`, `Frame Rate`, `Pixel Format`, `Profile`, `Level`, `Tune`, `Output Format`, `Audio Codec`, `Audio Bitrate`, `Subtitles`, `Trim Start`, `Trim End`, `Output Name`, and `Extra Args`.
- **FR-003**: System MUST provide quick-toggle flag shortcuts in the `Advanced` inspector tab that append or remove common FFmpeg flags (such as `-movflags +faststart`, `-an`, `-vn`, `-map 0`) in `Extra Args`, validate all `Extra Args` against existing argument safety rules, and display a live read-only command preview directly beneath `Extra Args`.
- **FR-004**: System MUST display codec guidance, hardware encoder detection summary, compatibility warnings, and invalid-setting errors inside the workbench so users receive immediate feedback on the active tab without switching away.
- **FR-005**: System MUST support sidebar preset filtering by keyword, single-click selection from curated built-in presets, access to the full 18-preset catalog (`Presets...`), custom saved preset selection/saving/overwriting/deletion (`Saved`, `Save`, `Del`), and an explicit visual indicator (`Modified` / custom status) whenever parameters are edited away from the active preset.
- **FR-006**: System MUST preserve full backward compatibility with existing persisted `presets.json` and `settings.json` formats, `ALIHA_DATA_DIR` isolation, queue duplicate/overwrite checks, two-pass bitrate conversions, per-job log saving, and keyboard/screen-reader accessibility identifiers across all controls and modal dialogs.
- **FR-007**: System MUST render a commercial dark studio color palette by default where all normal text and status pairs meet >= 4.5:1 contrast, never communicate queue or warning state by color alone, and automatically adapt to Windows `HighContrast` system colors when enabled (including main window and modal dialogs).
- **FR-008**: System MUST enforce minimum window dimensions sufficient to display the split-pane workbench cleanly and dynamically reflow/wrap layouts from minimum size through maximized state without clipped, overlapping, or offscreen controls.

### Key Entities

- **Workbench Preset View**: Combines built-in presets, custom saved presets, keyword filter state, and whether current parameters match a preset or have been manually modified.
- **Conversion Parameter State**: All 19 conversion settings plus output naming mode, validation errors, compatibility warnings, and derived live command string.
- **Queue Item**: Media path, probed metadata summary, active conversion status (`Ready`, `Converting`, `Done`, `Failed`, `Canceled`), and failure/cancellation details.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Users can access 100% of existing conversion parameters, queue actions, path inputs, preset save/delete/browse tools, and command/log outputs within one split-pane window without needing hidden menus or losing any pre-existing setting.
- **SC-002**: 100% of verified automated unit tests (`298` core checks) continue passing with zero regressions to command building, validation, preset compatibility, or persistence.
- **SC-003**: 100% of end-to-end live desktop UI verification flows (empty states, preset save/delete/browse, quality mode switching, warning banners, live command preview, multi-size layout containment across minimum/intermediate/maximized windows, modal dialogs, conversion lifecycle, cancel/retry, and restart persistence) pass with zero overlapping or offscreen controls.
- **SC-004**: 100% of foreground/background color pairs used for text and status readouts in the dark workbench achieve >= 4.5:1 contrast ratio under WCAG AA evaluation, and zero interactive controls lack accessible names.

## Assumptions

- **Default Theme & High Contrast**: The dark studio theme approved during design review is the default visual presentation for the workbench, with automatic OS High Contrast fallback rather than adding an extra Light/Dark switcher unless requested later.
- **Modal Dialog Scope**: `About`, `Presets`, and `Save Preset` dialogs preserve their existing purpose and workflows while updating theme consistency so they do not visually clash with the dark workbench.
- **External Tools**: Media probing, hardware encoder detection, and conversion continue to rely on external `ffmpeg.exe` and `ffprobe.exe` binaries on the user's machine.
