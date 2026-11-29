# Feature Specification: Windows 11 Top-Level Context Menu Without Full MSIX

**Feature Branch**: `master` (in-place specification directory `specs/003-win11-context-menu`)  
**Created**: 2026-04-17  
**Status**: Draft  
**Input**: User request: "Windows 11 `IExplorerCommand` COM sparse-package top-level menu (classic HKCU verbs appear under "Show more options"), add when MSIX packaging is introduced.. how to achieve this without msix packaging? ... ok lets do it"

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Top-Level Windows 11 File Explorer Menu (Priority: P1)

A Windows 11 user opts into File Explorer integration from the About dialog and immediately sees AliHa FFMPEG directly in the primary Windows 11 right-click menu (above "Show more options") for supported media files and folders, without replacing their portable installation with a Store or full MSIX installer.

**Why this priority**: The classic registry-only verb added earlier is hidden behind "Show more options" on Windows 11; promoting the action to the primary context menu removes an extra click on every conversion workflow while keeping the portable app model intact.

**Independent Test**: On Windows 11, enable Explorer integration from About, right-click a supported media file (single or multi-select) and a folder in File Explorer, and confirm the top-level menu entry appears and queues all selected items into the running or newly launched app.

**Acceptance Scenarios**:

1. **Given** a Windows 11 machine where Explorer integration is not installed, **When** the user enables Explorer integration from About and completes any required trust consent, **Then** both the primary Windows 11 File Explorer context menu and the classic fallback menu become active for the current app location.
2. **Given** Explorer integration is enabled on Windows 11, **When** the user right-clicks one or more supported media files or folders and clicks the top-level menu entry, **Then** AliHa FFMPEG receives every selected path in a single batch and brings the workbench to the foreground without launching duplicate windows.
3. **Given** Explorer integration is enabled, **When** the user right-clicks an unsupported file type (such as `.txt` or `.exe`), **Then** the top-level menu entry does not clutter the context menu for that selection.

---

### User Story 2 - Portable Self-Registration, Repair, and Clean Removal (Priority: P2)

A user who extracts, moves, updates, or deletes a portable copy of AliHa FFMPEG can repair or completely unregister Windows 11 File Explorer integration from the About dialog with clear status feedback, leaving no dangling registration or orphan files when removed.

**Why this priority**: Portable apps frequently move folders or update in place; stale identity registration or silent failures make the menu point to missing files or refuse re-registration.

**Independent Test**: Enable Explorer integration from folder A, move the app to folder B, open About to verify mismatch detection and one-click update, then click Remove and verify File Explorer and system registration no longer list the integration.

**Acceptance Scenarios**:

1. **Given** Windows 11 integration was registered from folder A and the user runs the app from folder B, **When** the user opens About, **Then** About reports that Explorer integration points to a different location and offers a single action to update it to the current folder.
2. **Given** Windows 11 integration is active, **When** the user chooses Remove in About, **Then** the Windows 11 identity registration and classic menu entries are removed cleanly with immediate status confirmation.
3. **Given** the user is running on Windows 10 or a Windows 11 PC where modern registration prerequisites are declined or unavailable, **When** the user enables Explorer integration, **Then** the classic menu still registers cleanly and About explains clearly why only the classic menu is active rather than failing silently.

---

### User Story 3 - Portable Release & In-App Update Continuity (Priority: P3)

A user downloading a portable release or upgrading via the built-in self-updater receives all required components for Windows 11 integration and continues using existing presets, settings, and updates without manual setup steps.

**Why this priority**: Portable users rely on zip extraction and single-click in-app updates; splitting installation into manual developer steps or breaking self-updates would undermine portable distribution.

**Independent Test**: Build a release package, upgrade an older portable folder using the updater flow, and verify the updated build launches cleanly and can enable or refresh Windows 11 integration.

**Acceptance Scenarios**:

1. **Given** a fresh portable release download, **When** the user extracts and runs the app, **Then** all artifacts required for Windows 11 Explorer integration are present or provisioned automatically upon opt-in without external SDK or developer tool installs.
2. **Given** a newer release is applied via the in-app updater, **When** the updated app launches and Explorer integration was previously active, **Then** About accurately detects whether integration needs refreshing and preserves user presets and settings.

### Edge Cases

- What happens when the user right-clicks a mixed selection containing both supported media files and unsupported files?
- What happens when Windows Developer Mode is turned off and the user cancels a certificate trust or elevation prompt during Windows 11 registration?
- What happens when the app is located on a read-only folder, network share, or path containing spaces or non-ASCII characters?
- What happens when an existing older version of the external identity registration is already installed for the current user from a previous location?
- What happens when the user clicks "Show more options" (`Shift+F10`) alongside the primary Windows 11 menu (classic and modern entries must not create confusing failures or broken invocations)?

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST grant external package identity to the portable desktop application on Windows 11 without packaging the application into a Store or full container installer, preserving normal portable filesystem access for user presets, settings, FFmpeg binaries, and updates.
- **FR-002**: System MUST expose a single unified opt-in action in the About dialog (`Explorer menu`) that registers a single top-level `"Convert with AliHa FFMPEG"` entry on Windows 11 alongside the classic fallback menu, and updates or removes both cleanly together.
- **FR-003**: The Windows 11 primary context menu MUST appear for supported media file types and folders, remain hidden for unsupported file types, and deliver multi-file and folder selections into the single-instance workbench queue.
- **FR-004**: On Windows 11, per-user identity registration MUST register silently without prompts or certificates when Windows Developer Mode is enabled, and MUST fall back to standard elevation approval without installing custom certificates into machine or root certificate stores when Developer Mode is disabled.
- **FR-005**: System MUST deliver the Windows 11 external identity package and manifest assets alongside `AliHaFFMPEG.exe` inside the portable distribution zip and preserve full in-place updates through the built-in self-updater without requiring external SDKs or developer tools on user machines.
- **FR-006**: System MUST keep the classic per-user Explorer menu functional as a fallback for Windows 10 and for Windows 11 environments where modern identity registration is declined, unsupported, or unavailable.
- **FR-007**: System MUST surface clear, accurate registration state in the About dialog (not installed, installed for current folder, pointing to another folder, or classic-only fallback with actionable reason) and support one-click repair and complete uninstallation.
- **FR-008**: System MUST never perform Explorer or identity registration silently on startup; registration MUST happen only when explicitly requested by the user.
- **FR-009**: Automated headless unit tests and UI automation tests MUST remain safe and isolated so running tests never modifies the developer or CI host's real File Explorer menus.

### Key Entities *(include if feature involves data)*

- **Explorer Integration State**: Unified status across classic shell verbs and Windows 11 identity registration, tracking whether each layer is absent, active for the current app folder, pointing to a different folder, or blocked by trust/OS prerequisites.
- **Identity Registration Bundle**: The manifest, identity package, and shell command handler files anchored to the active portable application folder.
- **Shell Selection Batch**: The file and folder paths passed from a File Explorer right-click invocation to the single-instance application workbench.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: On Windows 11, after a single opt-in flow from About, right-clicking any supported media file or folder displays the AliHa FFMPEG action directly in the top-level File Explorer menu within 1 second, without opening "Show more options".
- **SC-002**: Invoking the top-level menu on 1 to 20 selected files or folders adds all valid media items into the active workbench queue in one batch without spawning duplicate windows.
- **SC-003**: Right-clicking unsupported file extensions does not show the AliHa FFMPEG top-level entry.
- **SC-004**: Clicking Remove in About completely removes both the Windows 11 identity registration and classic menu entries so neither appears in File Explorer afterward.
- **SC-005**: Running the automated test suite leaves zero persistent changes to the host machine's File Explorer configuration and achieves 100% pass rate across core and UI tests.

## Assumptions

- Windows 10 users continue using the existing classic File Explorer menu and are never prompted with Windows 11 identity installation steps.
- Multi-instance behavior, `PresetsDir`-scoped pipe forwarding, and recursive folder scanning from feature `002-explorer-dragdrop` are reused rather than duplicated.
- End users run Windows 11 x64 (Build 22000 or later) for top-level modern context menu support.
