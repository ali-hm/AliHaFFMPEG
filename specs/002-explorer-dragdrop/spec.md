# Feature Specification: Full Workbench Drag-and-Drop and Windows Explorer Context Menu

**Feature Branch**: `master`

**Created**: 2026-11-28

**Status**: Clarified

**Input**: User description: "Also add drag and drop support and windows explorer context menu support for folders and supported files. do we need another spec for these?"

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Drop Files and Folders Anywhere on the Workbench (Priority: P1)

A user drags one or more media files or folders from Windows Explorer onto any visible region of the main workbench window (empty queue, preset sidebar, toolbar, file path field, parameter tabs, command preview, or status bar) and releases them. Supported media files, including supported files nested inside dropped folders, are queued immediately without needing to aim only at the empty queue list, while dropping a folder onto the output folder field sets the destination output directory.

**Why this priority**: Currently only a small queue area accepts drops while adjacent controls show a blocked cursor; universal drop support makes batch intake reliable from anywhere on screen.

**Independent Test**: Can be fully tested by dragging single supported files, mixed supported/unsupported files, and folders onto multiple workbench areas (queue, sidebar, inspector tabs, file field, and output folder field) and verifying queue population, status summaries, blocked state during conversion, and output path assignment.

**Acceptance Scenarios**:

1. **Given** the workbench is idle, **When** a user drags supported media files or folders onto any general area of the main window (preset sidebar, toolbar, file field, queue area, parameter tabs, command/log view, or status bar), **Then** the cursor indicates drop acceptance and releasing adds every non-duplicate supported media file (including nested supported files in dropped folders) to the queue.
2. **Given** the workbench is idle, **When** a user drags and drops a folder directly onto the destination output folder field, **Then** the application sets the destination output folder to that folder without queuing files inside it, while refusing file-only drops onto the output folder field with no-drop cursor feedback.
3. **Given** a conversion is actively running, **When** a user drags files or folders over the window, **Then** the application refuses the drop with clear no-drop visual feedback so the active batch is never altered mid-run.
4. **Given** a user drops unsupported files or an empty folder, **When** the drop completes, **Then** existing queue items remain unchanged and the status readout states clearly that no new supported media files were found.

---

### User Story 2 - Windows Explorer Context Menu for Folders and Supported Files (Priority: P1)

A Windows user opts in from the About dialog to register the Windows Explorer context menu, then right-clicks a folder or any supported media file in Windows Explorer and chooses "Convert with AliHa FFMPEG" to open the workbench (or forward into the active window) with those files or folder contents ready in the queue.

**Why this priority**: Right-clicking directly in Windows Explorer eliminates opening the app and browsing folders manually for one-off or folder-wide conversions.

**Independent Test**: Can be fully tested by enabling the per-user Explorer menu toggle in About, invoking the application with file and folder launch paths (simulating single and multi-item Explorer launches), verifying queue population and existing-window forwarding, and cleanly disabling the integration afterward.

**Acceptance Scenarios**:

1. **Given** a user wants Explorer context menu integration without administrator privileges, **When** the user opens the About dialog and toggles Explorer context menu integration on or off, **Then** the application writes or removes per-user shell associations explicitly on demand without modifying Windows registration automatically on startup.
2. **Given** Explorer integration is enabled, **When** the user right-clicks any supported audio or video file (or any folder) in Windows Explorer, **Then** the context menu displays "Convert with AliHa FFMPEG" with the application label/icon, while unsupported file types remain uncluttered.
3. **Given** the user clicks "Convert with AliHa FFMPEG" in Explorer on one or more files or folders, **When** no window is open, **Then** the application opens and queues every discovered supported media file; **When** a window for the same user profile is already open, **Then** the new items are forwarded to the existing open window's queue and that window is brought forward.

---

### User Story 3 - Safe Uninstallation & Portable Path Refresh (Priority: P2)

A user moves the portable application executable to a new folder, disables Explorer integration, or runs the application under an isolated profile. Integration reflects the current executable path cleanly, leaves no broken entries behind when disabled, and never collides with isolated test or custom-data sessions.

**Why this priority**: Because the application runs as a portable single-file desktop executable without an installer, stale menu paths or cross-profile collisions would break Explorer launches and automated tests.

**Independent Test**: Can be fully tested by toggling context menu registration on, inspecting planned/registered commands and status text, updating after a path change, disabling registration to confirm full removal, and verifying isolated data profiles do not collide.

**Acceptance Scenarios**:

1. **Given** Explorer integration is currently enabled from an older executable path, **When** the user checks integration status or refreshes the toggle from the new location, **Then** the application clearly reports whether registration is active or points to a moved executable and allows one-click repair or removal.
2. **Given** the user removes Explorer integration, **When** the user right-clicks folders or supported media files in Windows Explorer afterward, **Then** the "Convert with AliHa FFMPEG" entry no longer appears and no leftover user-level entries remain.

### Edge Cases

- What happens when a dropped or Explorer-launched folder contains symbolic links or folder junctions pointing in a cycle? Folder traversal skips directory reparse points so scanning completes safely without infinite loops.
- What happens when a user drops or launches from Explorer with duplicate files or files already pending in the queue? Duplicate pending entries are skipped and reported in the added/skipped status message.
- What happens when the user launches the application from Windows Explorer with mixed supported and unsupported files or nonexistent paths? Supported files are queued, invalid/unsupported inputs are ignored safely without modal crashes, and the status bar displays a clear summary.
- What happens when a conversion is actively running and another Explorer context menu action targets an existing window? If forwarding to a running window is enabled, the running window rejects modifying the active batch safely or informs the user rather than corrupting an active conversion.
- What happens when an isolated session runs with a custom application data directory alongside an open desktop instance? Isolated instances never hijack or collide with another profile's desktop session or alter the user's real Explorer shell entries during automated verification.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST accept file and folder drag-and-drop across all visible surfaces of the main workbench window when idle, showing drop feedback during drag-over and refusing drops while a conversion is active.
- **FR-002**: System MUST recursively scan dropped or Explorer-passed folders for supported input media extensions, skip directory symbolic links/reparse points, ignore unsupported extensions, and deduplicate against pending queue entries.
- **FR-003**: System MUST set the destination output folder to a dropped folder when dropped directly onto the output folder input field (without queuing its contents) and refuse non-folder drops on that field.
- **FR-004**: System MUST accept file and folder paths passed at application launch (as invoked by Windows Explorer context menu commands) and enqueue all discovered supported media files into the conversion queue on startup.
- **FR-005**: System MUST provide an opt-in control in the About dialog to add, refresh, or remove per-user Windows Explorer context menu entries ("Convert with AliHa FFMPEG") for folders and all supported input media extensions without requiring administrator elevation and without modifying shell entries automatically on startup.
- **FR-006**: System MUST forward file/folder arguments from secondary launches (including multi-item Explorer selections) to the running window for the same user data profile, queue new supported items, and bring that window to the foreground.
- **FR-007**: System MUST surface clear status feedback when Explorer integration is active, inactive, moved to a different executable path, or fails due to permissions, and remove all created user-scope entries cleanly when disabled.
- **FR-008**: System MUST isolate any instance-coordination channel per user data profile so isolated sessions never interfere with each other or modify user Explorer entries unless explicitly requested.

### Key Entities *(include if feature involves data)*

- **Drop Target Behavior**: Distinguishes general workbench drop surfaces (queue intake) from destination-folder input targets (output folder assignment).
- **Explorer Shell Registration Entry**: Per-user association pairing either directory items or each supported media extension with the "Convert with AliHa FFMPEG" label, icon reference, and current executable launch command.
- **Launch Path Batch**: List of file or folder paths supplied via command-line launch arguments (or forwarded from secondary Explorer invocations) sanitized and queued through the same intake rules as drag-and-drop.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Dropping files or folders onto any of the workbench regions (queue, sidebar, toolbar, inspector tabs, status bar) queues supported media files in 100% of idle drop attempts without forcing the user to aim at the queue list.
- **SC-002**: Users can enable or remove Windows Explorer context menu integration for folders and all supported media extensions in 1 action without administrator UAC prompts.
- **SC-003**: Selecting up to 10 supported files or folders via Windows Explorer context menu queues every unique supported item reliably with zero duplicate pending entries and zero unhandled errors.
- **SC-004**: Turning off Explorer context menu integration leaves zero remaining user-level shell entries for folders or supported extensions.

## Assumptions

- Explorer integration targets the current Windows user scope so portable users can enable and remove it without UAC elevation.
- Supported file extensions for both drag-and-drop and Windows Explorer context menu registration use the application's authoritative supported input media extension list.
- Classic per-user Windows Explorer shell verb registration provides direct context menu access on Windows 10 and under "Show more options" (`Shift+F10`) on Windows 11 without requiring a packaged MSIX identity or native C++ COM shell extension.
