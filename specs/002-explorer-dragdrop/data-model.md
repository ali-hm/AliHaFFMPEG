# Data Model: Full Workbench Drag-and-Drop and Windows Explorer Context Menu

**Feature**: `002-explorer-dragdrop`
**Date**: 2026-11-28

## Entities & State Models

### 1. Media Intake Result (`MediaIntakeBatch`, `AliHaFFMPEG.Core`)

Represents the outcome of expanding raw file/folder inputs from WinForms drag-and-drop, startup arguments, or forwarded IPC launches.

| Field | Type | Constraints / Semantics |
|---|---|---|
| `FilesToAdd` | `IReadOnlyList<string>` | Full normalized paths of unique supported media files not already pending in the queue |
| `AddedCount` | `int` | Count of `FilesToAdd` (`>= 0`) |
| `SkippedCount` | `int` | Count of unsupported extensions, nonexistent paths, unreadable directories, or duplicate pending paths (`>= 0`) |

Validation and intake rules:
- Folder entries are traversed recursively; directory reparse points (`FileAttributes.ReparsePoint`) are skipped to avoid symlink/junction loops.
- Files must pass `File.Exists` and `ContainerCatalog.IsInputMediaFile(path)`.
- Paths are normalized via `Path.GetFullPath` and deduplicated with `StringComparer.OrdinalIgnoreCase` against existing `Pending` queue items and within the incoming batch.
- Destination folder drop target (`TryResolveSingleFolderDrop`) requires exact `1` existing directory (`Directory.Exists`); files or multi-item drops are rejected.

### 2. Explorer Context Menu Status (`ExplorerMenuState`, `ExplorerMenuStatus`, `AliHaFFMPEG.Core`)

Represents the inspected state of per-user Windows Explorer shell registrations under `HKCU\<classesSubKey>`.

| Type / Field | Type | Values / Rules |
|---|---|---|
| `ExplorerMenuState` | `enum` | `NotInstalled`, `InstalledCurrent`, `InstalledDifferentPath`, `PartiallyInstalled` |
| `State` | `ExplorerMenuState` | Derived from `Directory\shell\AliHaFFMPEG` and `SystemFileAssociations\<ext>\shell\AliHaFFMPEG` |
| `RegisteredExecutablePath` | `string` | Normalized `.exe` path extracted from existing `command` value (nullable if absent/malformed) |
| `DirectoryRegistered` | `bool` | Whether `Directory\shell\AliHaFFMPEG\command` is present |
| `RegisteredExtensionsCount` | `int` | Number of `ContainerCatalog.InputExtensions` currently registered (`0..48`) |
| `TotalExtensionsCount` | `int` | `ContainerCatalog.InputExtensions.Length` (`48`) |

State transitions (`AboutForm` -> `ExplorerContextMenu`):
- `NotInstalled` -> (`Install`) -> `InstalledCurrent` (all `Directory` + `48` extension verbs written for current `.exe`).
- `InstalledDifferentPath` / `PartiallyInstalled` -> (`Install`) -> `InstalledCurrent` (all entries rewritten to current `.exe`).
- `InstalledCurrent` -> (`Uninstall`) -> `NotInstalled` (all `Directory` + any `SystemFileAssociations\*\shell\AliHaFFMPEG` subkeys removed).

### 3. Single-Instance Launch Message (`InstanceLaunchMessage`, `AliHaFFMPEG.Core`)

UTF-8 JSON newline-framed IPC packet sent from secondary launches to the primary running instance for the same `PresetsDir` profile.

| Field | Type | Validation / Bounds |
|---|---|---|
| `Paths` | `List<string>` | Optional sanitized file/folder paths (`0..4096` entries); empty list requests window foreground focus only |

Wire limits & security:
- Profile key: 16 uppercase hex chars from SHA-256 of `Path.GetFullPath(PresetsDir).TrimEnd('\\', '/').ToUpperInvariant()`.
- Pipe transport: `NamedPipeServerStream` / `NamedPipeClientStream` with `PipeOptions.CurrentUserOnly`.
- Payload limit: max `1 MiB` UTF-8 line read per client connection; malformed JSON or control characters (`\0`, `\r`, `\n`) in paths are rejected safely without throwing unhandled exceptions.
- Conversion guard on primary receiver: when `converting == true`, incoming path additions are refused cleanly without modifying `_queue`, window activates, and status readout reports `"Conversion in progress - forwarded items were skipped."`.
