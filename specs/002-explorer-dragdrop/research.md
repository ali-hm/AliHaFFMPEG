# Phase 0 Research: Full Workbench Drag-and-Drop and Windows Explorer Context Menu

**Feature**: `002-explorer-dragdrop`
**Date**: 2026-11-28

## Research Decisions

### 1. WinForms Whole-Workbench Drag-and-Drop & Output Folder Drop Target

- **Decision**: Wire `AllowDrop = true` and `MainForm_DragEnter` / `MainForm_DragDrop` recursively across `MainForm` and all non-destination child controls (skipping controls already wired in `MainForm.Designer.cs` to avoid duplicate firing), while wiring `txtDestFolder` exclusively to `DestFolder_DragEnter` / `DestFolder_DragDrop` accepting single-folder drops.
- **Rationale**: In WinForms, OLE `DragEnter` / `DragDrop` events do not bubble upward through child controls; the topmost enabled control under the pointer receives the event. Currently `MainForm.Designer.cs` only attaches drag-drop to `MainForm`, `lstQueue`, `lblQueueEmpty`, `pnlQueueHost`, and `pnlQueueCard`, leaving `pnlSidebar`, `tlpMain`, `pnlTopBar`, `pnlIoBar`, `txtFilePath`, `tabs`, `tabVideo`, `tabAudioTrim`, `tabAdvanced`, `tabCommand`, `txtLog`, and `pnlStatusBar` unresponsive. Recursive wiring in `MainForm` covers all controls (including composite controls such as `NumericUpDown`) with minimal diff and zero `.Designer.cs` churn.
- **Alternatives considered**:
  - Attaching `DragEnter` / `DragDrop` manually to 60+ controls in `MainForm.Designer.cs`: verbose, brittle when controls are added/moved, and high diff noise.
  - Installing an `IMessageFilter` / Win32 `WM_DROPFILES` hook: fails for modern Explorer OLE shell drag-drop (`DataFormats.FileDrop` via `IDropTarget`), whereas standard WinForms `AllowDrop` works natively with OLE drag visuals.

### 2. Authoritative Media Path Expansion & Reparse-Point Safety

- **Decision**: Centralize media path discovery and recursive directory expansion (skipping NTFS directory reparse points) plus single-folder drop validation in `AliHaFFMPEG.Core` (`ContainerCatalog`), reusing `ContainerCatalog.InputExtensions` and `ContainerCatalog.IsInputMediaFile`.
- **Rationale**: Drag-and-drop, startup command-line launch arguments, and forwarded multi-instance paths share identical filtering, deduplication, and symlink-cycle protection rules. Moving the non-UI traversal into `AliHaFFMPEG.Core` lets `AliHaFFMPEG.Core.Tests` test all edge cases headlessly while keeping `MainForm.AddFilesToQueue` focused on UI queue rows and status updates.
- **Alternatives considered**:
  - Leaving `EnumerateFilesSafe` private inside `MainForm.cs`: duplicates traversal logic or blocks headless unit testing of CLI/drop path intake.

### 3. Per-User Windows Explorer Context Menu Registration (`HKCU\Software\Classes`)

- **Decision**: Implement `ExplorerContextMenu` inside `AliHaFFMPEG.Core` using `Microsoft.Win32.Registry` (shipped in-box in `Microsoft.NETCore.App` `net10.0`, zero NuGet dependencies, guarded by `OperatingSystem.IsWindows()` for `CA1416` compliance). Register verbs exclusively under `HKCU\Software\Classes`:
  - Folders: `Directory\shell\AliHaFFMPEG`
  - Supported files (`ContainerCatalog.InputExtensions`, 48 extensions): `SystemFileAssociations\<ext>\shell\AliHaFFMPEG`
  - Verb entries set `(Default) = "Convert with AliHa FFMPEG"`, `Icon = "\"<exePath>\",0"`, `MultiSelectModel = "Player"`, and `command\(Default) = "\"<exePath>\" \"%1\""`.
  - Allow isolated testing only via `ALIHA_EXPLORER_REG_SUBKEY` restricted strictly to a `Software\AliHaFFMPEG_UiTests_` prefix (never altering real user keys during automated tests).
- **Rationale**:
  - `HKCU\Software\Classes` requires zero UAC elevation, works for portable single-file executables resolved via `Environment.ProcessPath`, never overwrites default media player associations (`ProgID`), and removes cleanly via `DeleteSubKeyTree("AliHaFFMPEG", throwOnMissingSubKey: false)` across `Directory\shell` and all `SystemFileAssociations\*\shell` subkeys.
  - `"MultiSelectModel" = "Player"` preserves the context menu entry when selecting multiple files or folders in Windows Explorer.
- **Alternatives considered**:
  - `HKLM\Software\Classes`: requires administrator UAC elevation, breaking portable non-admin usage.
  - `*\shell\AliHaFFMPEG` wildcard for all files: clutters right-click menus on unsupported non-media files (`.txt`, `.pdf`, `.exe`), violating FR-005 / User Story 2.
  - Native C++ IExplorerCommand COM shell extension / MSIX sparse package: requires separate native DLL or package identity, contradicting single-file portable deployment and zero-dependency rules.

### 4. Profile-Scoped Single-Instance Coordination & Launch Path Forwarding

- **Decision**: Implement `SingleInstanceChannel` in `AliHaFFMPEG.Core` using a profile-scoped named `Mutex` (`Local\AliHaFFMPEG_Inst_<sha256_16>`) and `NamedPipeServerStream` / `NamedPipeClientStream` (`PipeOptions.CurrentUserOnly`, name `AliHaFFMPEG_Pipe_<sha256_16>`), keyed from `Path.GetFullPath(MainForm.PresetsDir)`.
  - Wire payload: UTF-8 JSON line (`{"paths":[...]}\n`), capped at 1 MiB and 4096 paths per message, returning `"OK\n"` acknowledgment.
  - Primary process starts the pipe listener immediately after winning the mutex (before `Application.Run`) and buffers incoming IPC batches until `MainForm_Load` finishes, then drains and brings the window to the foreground.
  - Secondary processes retry pipe connection up to 5 seconds (handling parallel Explorer multi-select launches while primary initializes), forward sanitized CLI args (or empty activation when launched with no args), wait briefly for exiting primary mutex release during rapid restarts, and exit cleanly.
- **Rationale**:
  - Scoping mutex and pipe names to `MainForm.PresetsDir` guarantees default user sessions share one workbench while isolated `ALIHA_DATA_DIR` test sessions (`AliHaFFMPEG.UiTests`) never collide with an open user window or parallel test profiles.
  - `PipeOptions.CurrentUserOnly` restricts connections to the same Windows user security principal.
  - Starting the pipe server before `MainForm_Load` prevents dropped files when Windows Explorer spawns 2 to 15 concurrent processes for a multi-file selection.
- **Alternatives considered**:
  - `WM_COPYDATA` HWND broadcasting: fails to catch secondary launches created during the 150-300ms window before `MainForm` creates its Win32 handle.
  - Unscoped global mutex/pipe name: breaks `AliHaFFMPEG.UiTests` isolation when the developer has `AliHaFFMPEG.exe` open.

### 5. `AboutForm` Opt-In UI Placement & Accessibility

- **Decision**: Add `btnExplorerMenu` on Row 3 inside `AboutForm` (between `btnDownloadFfmpeg` / `btnOpenDataFolder` and `progressBar1`), positioned dynamically in `StackAboutContent()`, themed with `WorkbenchTheme`, assigned sequential `TabIndex` and clear `AccessibleName`, and reporting registration status/errors in `lblStatus`.
- **Rationale**: `AboutForm` already hosts system/tool integration controls (`Check for updates`, `Download ffmpeg`, `Open data folder`) and scales vertically via `StackAboutContent()`. Placing `btnExplorerMenu` in its own clean row gives full horizontal width (`240px`) for readable labels (`"Add to Explorer menu"`, `"Update Explorer menu"`, `"Remove Explorer menu"`) without text truncation or overlap.
- **Alternatives considered**:
  - Auto-registering on startup or adding a toolbar button on `MainForm`: violates user clarification (`about_opt_in`), clutters the primary conversion toolbar, and violates `DESIGN.md` low-noise workbench hierarchy.
