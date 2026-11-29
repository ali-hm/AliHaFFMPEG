# Quickstart Validation Guide: Full Workbench Drag-and-Drop and Windows Explorer Context Menu

**Feature**: `002-explorer-dragdrop`
**Spec**: [spec.md](spec.md)
**Contracts**: [explorer-dragdrop-contract.md](contracts/explorer-dragdrop-contract.md)

## Prerequisites

- .NET 10 SDK (`net10.0` / `net10.0-windows`)
- `ffmpeg.exe` and `ffprobe.exe` available on `PATH` or next to built output for UI automation (`AliHaFFMPEG.UiTests`)

## 1. Build & Core Headless Tests

```powershell
dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
```

Expected outcomes:
- Build succeeds with `0` errors and `0` warnings on touched files.
- Core tests validate:
  - `ContainerCatalog.EnumerateMediaFilesSafe` recursive scan + reparse-point loop skip + extension filtering + `TryResolveSingleFolderDrop`.
  - `ExplorerContextMenu` install, status detection (`NotInstalled` / `InstalledCurrent` / `InstalledDifferentPath` / `PartiallyInstalled`), path parsing, and full uninstall inside an isolated temporary `HKCU` test subkey (`Software\AliHaFFMPEG_Tests_...`).
  - `SingleInstanceChannel` profile key isolation, argument sanitization, 4096-path / 1 MiB bounds, and multi-client Named Pipe forwarding.

## 2. Live WinForms UI Automation (`FlaUI.UIA3`)

```powershell
dotnet test AliHaFFMPEG.UiTests -c Release --no-build
```

Expected outcomes:
- All existing 6 click-through suites continue passing.
- New UI tests verify (under isolated `ALIHA_DATA_DIR` and `ALIHA_EXPLORER_REG_SUBKEY`):
  - Launching `AliHaFFMPEG.exe` with media file and folder CLI paths enqueues supported files automatically on startup.
  - Launching a second `AliHaFFMPEG.exe` with the same `ALIHA_DATA_DIR` forwards paths into the existing running instance's queue and exits cleanly without spawning a duplicate window.
  - Dragging/dropping (via UI/integration drag-drop checks and control `AllowDrop` / drop target verification across sidebar, tabs, status bar, `txtFilePath`, and `txtDestFolder`) populates queue or sets `txtDestFolder` and refuses drops while converting.
  - Opening `AboutForm`, clicking `btnExplorerMenu` toggles registration on/off against the isolated registry test subkey, updates `lblStatus` and button text accurately, and preserves `AboutForm` layout containment & vertical order.

## 3. Manual Smoke Check (Optional Interactive Windows Explorer)

1. Run `AliHaFFMPEG.exe`, open **About**, click **Add Explorer menu**.
2. Right-click a `.mp4` file or media folder in Windows Explorer (on Windows 11, open **Show more options** if using classic shell verbs) and select **Convert with AliHa FFMPEG**.
3. Verify the running workbench receives all selected items in the queue and restores focus.
4. Drag a folder onto the **Output** folder text box (`txtDestFolder`) and verify the destination path updates without queuing files; drag a media folder onto the sidebar or parameter tabs and verify media files queue recursively.
5. Return to **About** and click **Remove Explorer menu**; confirm the entry no longer appears in Windows Explorer.
