# Contracts: Drag-and-Drop, Explorer Shell Registration & Single-Instance IPC

**Feature**: `002-explorer-dragdrop`
**Date**: 2026-11-28

## 1. Core Public / Internal API Contracts (`AliHaFFMPEG.Core`)

### `ContainerCatalog` Extensions (`AliHaFFMPEG.Core/ContainerCatalog.cs`)

- `static IEnumerable<string> EnumerateMediaFilesSafe(string rootDirectory)`
  - Iteratively traverses `rootDirectory`, skipping directories with `FileAttributes.ReparsePoint`, returning file paths safely even when individual subdirectories throw IO/permission errors.
- `static bool TryResolveSingleFolderDrop(IEnumerable<string> paths, out string folderPath)`
  - Returns `true` and the normalized directory path only when `paths` contains exactly one existing directory (`Directory.Exists`). Returns `false` for files, empty input, or multiple items.

### `ExplorerContextMenu` (`AliHaFFMPEG.Core/ExplorerContextMenu.cs`)

- Constants:
  - `MenuLabel = "Convert with AliHa FFMPEG"`
  - `VerbKeyName = "AliHaFFMPEG"`
  - `DefaultClassesSubKey = @"Software\Classes"`
- `static string ResolveClassesSubKey()`
  - Returns `DefaultClassesSubKey` in production; permits `ALIHA_EXPLORER_REG_SUBKEY` override only when starting with `Software\AliHaFFMPEG_UiTests_` (preventing test runs from mutating real user Explorer entries).
- `static string ResolveExecutablePath(string overridePath = null)`
  - Resolves `overridePath ?? Environment.ProcessPath`, validates rooted `.exe` path (`File.Exists`), rejects `dotnet.exe` host paths.
- `static string BuildCommandValue(string exePath)` -> `$"\"{exePath}\" \"%1\""`
- `static string BuildIconValue(string exePath)` -> `$"\"{exePath}\",0"`
- `static string ExtractExecutablePathFromCommand(string commandValue)`
  - Parses quoted or unquoted executable path from shell `command` `(Default)` value for status/moved-exe detection.
- `static ExplorerMenuStatus GetStatus(string exePath = null, string classesSubKey = null)`
  - Reads `HKCU\<classesSubKey>\Directory\shell\AliHaFFMPEG` and `SystemFileAssociations\<ext>\shell\AliHaFFMPEG` across `ContainerCatalog.InputExtensions` (guarded with `OperatingSystem.IsWindows()`).
- `static ExplorerMenuStatus Install(string exePath = null, string classesSubKey = null)`
  - Writes `Directory\shell\AliHaFFMPEG` and `SystemFileAssociations\<ext>\shell\AliHaFFMPEG` for all `ContainerCatalog.InputExtensions` with `(Default)`, `Icon`, `MultiSelectModel = "Player"`, and `command\(Default)`.
- `static int Uninstall(string classesSubKey = null)`
  - Deletes `Directory\shell\AliHaFFMPEG` and deletes `AliHaFFMPEG` under every `SystemFileAssociations\*\shell` subkey (plus `ContainerCatalog.InputExtensions`), returning count of removed verb keys without deleting Windows keys or unrelated verbs.

### `SingleInstanceChannel` (`AliHaFFMPEG.Core/SingleInstanceChannel.cs`)

- `static string ComputeProfileKey(string dataDir)`
  - Deterministic 16-char uppercase SHA-256 hex digest of normalized `dataDir`.
- `static string GetMutexName(string dataDir)` -> `$"Local\\AliHaFFMPEG_Inst_{ComputeProfileKey(dataDir)}"`
- `static string GetPipeName(string dataDir)` -> `$"AliHaFFMPEG_Pipe_{ComputeProfileKey(dataDir)}"`
- `static IReadOnlyList<string> SanitizeLaunchPaths(IEnumerable<string> rawArgs)`
  - Strips accidental surrounding quotes, rejects empty strings or strings containing control characters, resolves valid local paths via `Path.GetFullPath`, deduplicates (OrdinalIgnoreCase), caps at `4096`.
- `static bool TryForwardPaths(string pipeName, IReadOnlyList<string> paths, int timeoutMs = 5000)`
  - Connects via `NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly)`, retries until `timeoutMs` on `TimeoutException` / `IOException`, writes bounded UTF-8 JSON line (`{"paths":[...]}\n`), waits for `"OK\n"` ACK.
- `IDisposable StartServer(string pipeName, Action<IReadOnlyList<string>> onPathsReceived, CancellationToken cancellationToken)`
  - Listens using `NamedPipeServerStream(pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly)`, enforces 1 MiB read cap, invokes `onPathsReceived`, replies `"OK\n"`.

## 2. WinForms UI & Accessibility Contract (`AliHaFFMPEG`)

### `MainForm` Drop Surfaces & Startup/IPC Intake

- `MainForm` and every visible non-destination child control (`pnlSidebar`, `lstBuiltInPresets`, `txtPresetSearch`, `pnlTopBar`, `pnlIoBar`, `txtFilePath`, `pnlQueueCard`, `pnlQueueHost`, `lstQueue`, `lblQueueEmpty`, `pnlInspectorCard`, `tabs`, `tabVideo`, `tabAudioTrim`, `tabAdvanced`, `tabCommand`, `txtLog`, `pnlStatusBar`) accept `DataFormats.FileDrop` when `!converting` (`DragDropEffects.Copy`), refusing with `DragDropEffects.None` when `converting == true`.
- `txtDestFolder` accepts `DataFormats.FileDrop` **only** when `!converting && ContainerCatalog.TryResolveSingleFolderDrop(paths, out _)`, setting `txtDestFolder.Text`, calling `BuildParams()`, and updating `lblProgress.Text` to `"Output folder set to <folder>."`; non-folder or multi-item drops on `txtDestFolder` show `DragDropEffects.None`.
- Dropping files onto `txtFilePath` sets `txtFilePath.Text` to the first dropped supported media file (in addition to queuing all dropped supported files).
- Startup CLI arguments and IPC-forwarded batches flow into `EnqueueExternalPaths(IReadOnlyList<string> paths, bool bringToFront)`. When `converting == true`, queue mutation is refused safely and `lblProgress.Text` explains why.

### `AboutForm` Context Menu Control (`btnExplorerMenu`)

- `Name` / `AutomationId`: `btnExplorerMenu`
- `AccessibleDescription`: `"Add, update, or remove the Windows Explorer right-click context menu for folders and supported media files."` (keeping live `Text` as UIA `Name` so state labels remain exposed to assistive technologies)
- Button states:
  - `NotInstalled`: text `"Add Explorer menu"`
  - `InstalledDifferentPath` or `PartiallyInstalled`: text `"Update Explorer menu"`
  - `InstalledCurrent`: text `"Remove Explorer menu"`
- `lblStatus` displays actionable confirmation (`"Explorer context menu added for folders and supported media files."`, `"Explorer context menu updated to this app location."`, `"Explorer context menu removed."`, or explicit failure message).
- Layout invariant: placed on its own row below `btnDownloadFfmpeg` / `btnOpenDataFolder` and above `progressBar1` via `StackAboutContent()`, respecting `WorkbenchTheme` and `SystemInformation.HighContrast`.
