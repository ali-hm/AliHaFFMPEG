# Quickstart Validation: Windows 11 Top-Level Context Menu (`003-win11-context-menu`)

## 1. Build & Automated Verification

```powershell
# Full Release build (also generates AppxManifest.xml, AliHaFFMPEG.msix, and Assets\StoreLogo.png)
dotnet build AliHaFFMPEG.sln -c Release /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended

# Headless unit + integration suite (isolated registry & in-memory package backend; zero host changes)
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build

# Live FlaUI.UIA3 desktop click-through suite (isolated ALIHA_DATA_DIR & ALIHA_EXPLORER_REG_SUBKEY)
dotnet test AliHaFFMPEG.UiTests -c Release --no-build
```

Expected:
- Zero warnings/errors from build and Roslyn analyzers.
- `bin\Release\net10.0-windows\` contains `AliHaFFMPEG.exe`, `AppxManifest.xml`, `AliHaFFMPEG.msix`, and `Assets\StoreLogo.png`.
- 100% pass rate on `Core.Tests` and `UiTests`, with zero leftover `HKCU` entries or `AliHaFFMPEG.Shell` test packages on the host.

---

## 2. Portable Publish & Zip Packaging Validation

```powershell
pwsh ./scripts/release.ps1 -Mode Local -NoPush -Yes -Version 2.2.0
```

Inspect `release\AliHaFFMPEG-win-x64.zip`:
- Contains `AliHaFFMPEG.exe`, `AppxManifest.xml`, `AliHaFFMPEG.msix`, and `Assets\StoreLogo.png`.
- `SHA256SUMS.txt` matches the zip hash.

---

## 3. Live Windows 11 File Explorer Smoke Test

1. Extract `release\AliHaFFMPEG-win-x64.zip` into a writable temp folder (e.g. `%TEMP%\aliha_win11_smoke`).
2. Launch `AliHaFFMPEG.exe` -> open **About** -> click **Add Explorer menu**.
   - On Developer Mode ON: completes silently within ~1-2s; `btnExplorerMenu` becomes **Remove Explorer menu**; `lblStatus` confirms Windows 11 top-level + classic active.
   - On Developer Mode OFF: prompts once for Windows elevation; accepting registers `AliHaFFMPEG.msix` (`-AllowUnsigned`), canceling keeps classic menu and explains why in `lblStatus`.
3. In Windows 11 File Explorer, right-click a supported media file (`.mp4`), a multi-select of `.mp4` + `.mkv`, a mixed selection (`.mp4` + `.txt`), and a folder:
   - `"Convert with AliHa FFMPEG"` with the app icon appears directly in the primary Windows 11 context menu (without clicking **Show more options**).
   - Right-clicking `.txt` alone hides the entry.
   - Clicking the entry queues all valid media items into a single `MainForm` instance and brings it to the foreground.
4. Return to **About** -> click **Remove Explorer menu**:
   - Both classic registry verbs (`HKCU\Software\Classes`) and the `AliHaFFMPEG.Shell` sparse package are removed cleanly (`Get-AppxPackage AliHaFFMPEG.Shell` returns empty).
