# Data Model: Windows 11 Top-Level Context Menu Without Full MSIX

**Feature:** `003-win11-context-menu`  
**Date:** 2026-11-29

---

## Entities

### 1. `ExplorerMenuStatus` (`AliHaFFMPEG.Core/ExplorerContextMenu.cs`)
Unified snapshot across per-user classic `HKCU\Software\Classes` shell verbs and Windows 11 Sparse Package registration.

| Field | Type | Description | Validation / Invariants |
|---|---|---|---|
| `State` | `ExplorerMenuState` | Overall status (`NotInstalled`, `InstalledCurrent`, `InstalledDifferentPath`, `PartiallyInstalled`) | Preserves all classic-only semantics when `Win11Eligible == false`; requires `Win11PackageCurrent` when `Win11Eligible == true` to report `InstalledCurrent`. |
| `RegisteredExecutablePath` | `string` | Classic verb target path (or derived from `Win11ExternalLocation` when classic is absent) | Full path if present, `null` otherwise. |
| `DirectoryRegistered` | `bool` | Classic `Directory\shell\AliHaFFMPEG` presence | Matches `HKCU` inspection. |
| `RegisteredExtensionsCount` | `int` | Count of `ContainerCatalog.InputExtensions` registered in `HKCU` | `0..ContainerCatalog.InputExtensions.Length`. |
| `TotalExtensionsCount` | `int` | Total supported extensions (`ContainerCatalog.InputExtensions.Length`) | Fixed at `48` currently. |
| `Win11Eligible` | `bool` | Whether Windows 11 sparse-package integration applies (`Build >= 22000` and non-test-isolated) | `false` on Windows 10 or when isolated via `ALIHA_EXPLORER_REG_SUBKEY`. |
| `Win11PackageInstalled` | `bool` | Whether either `Dev` or `Unsigned` `AliHaFFMPEG.Shell` sparse package is registered for current user | Queried via `GetPackagesByPackageFamily`. |
| `Win11PackageCurrent` | `bool` | `Win11PackageInstalled` AND `ExternalLocation` matches active app folder AND package version matches `<Major>.<Minor>.<Build>.0` | Case-insensitive normalized directory equality (`TrimEnd('\\')`). |
| `Win11DeveloperMode` | `bool` | Current host Developer Mode (`AllowDevelopmentWithoutDevLicense == 1`) | Read-only registry check. |
| `Win11ExternalLocation` | `string` | Registered package external folder (`PackagePathType_EffectiveExternal = 5`) | `null` when not installed. |
| `Win11PackageVersion` | `string` | Registered sparse package version (`x.y.z.0`) | Parsed from `PackageFullName`. |
| `Win11FallbackReason` | `string` | User-readable explanation when classic menu succeeded but Win11 registration was declined/unavailable | `null` unless Win11 registration failed/canceled or missing in classic-only state. |
| `IsClassicOnlyOnWin11` | `bool` (computed) | `Win11Eligible && !Win11PackageInstalled && DirectoryRegistered && RegisteredExtensionsCount == TotalExtensionsCount` | Drives upgrade/classic-only notice in `AboutForm`. |

---

### 2. `SparsePackageIdentity` / `SparsePackageSidecars` (`AliHaFFMPEG.Core/SparsePackageManager.cs`)
Configuration and sidecar bundle anchored to the portable application directory.

| Member / Artifact | Format | Description | Notes |
|---|---|---|---|
| `PackageName` | `AliHaFFMPEG.Shell` | Package identity `<Identity Name="...">` | Shared by Dev Mode and Unsigned modes. |
| `DevPublisher` | `CN=Ali Hamidi` | Publisher string for Developer Mode loose registration (`-Register`) | Maps to PFN `AliHaFFMPEG.Shell_hsk4pm52krm2c`. |
| `UnsignedPublisher` | `CN=Ali Hamidi, OID.2.25.311729368913984317654407730594956997722=1` | Publisher string for `-AllowUnsigned` `.msix` deployment | Maps to PFN `AliHaFFMPEG.Shell_1a22n1nbsrndr`. |
| `CommandClsid` | `{B7D9E4A2-7F3E-4C4B-9C1F-8E2D4A6B1C90}` | COM `IExplorerCommand` CLSID | Bound to `AliHaFFMPEG.exe -Embedding`. |
| `AppxManifest.xml` | UTF-8 XML (`no BOM`) | Loose Developer Mode manifest declaring `uap10:AllowExternalContent=true`, `com:ExeServer`, and `desktop4:FileExplorerContextMenus` (`Directory` + `48` extensions) | Must match `ContainerCatalog.InputExtensions` and `AppVersion`. |
| `AliHaFFMPEG.msix` | Unsigned APPX/MSIX archive | Packed via `AppxPackaging.dll` (`IAppxFactory`) containing Unsigned manifest + `Assets\StoreLogo.png` | Installed via elevated `Add-AppxPackage -AllowUnsigned`. |
| `Assets\StoreLogo.png` | RGBA PNG (`150x150`) | Package visual logo asset derived from `AliHaFFMPEG\app.ico` | Embedded fallback inside `AliHaFFMPEG.exe` as `AliHaFFMPEG.StoreLogo.png`. |

---

### 3. `ExplorerSelectionEvaluation` (`AliHaFFMPEG.Core/ExplorerCommandServer.cs`)
Pure evaluation output of `IExplorerCommand::GetState` / `Invoke` on a File Explorer selection.

| Field | Type | Description | Rules |
|---|---|---|---|
| `RawPaths` | `IReadOnlyList<string>` | Filesystem paths read via `IShellItemArray` (`SIGDN_FILESYSPATH`) | Non-filesystem virtual items skipped safely. |
| `SanitizedPaths` | `IReadOnlyList<string>` | Deduplicated, bounded, control-char-free full paths (`SingleInstanceChannel.SanitizeLaunchPaths`) | Capped at `SingleInstanceChannel.MaxPathsPerMessage` (`4096`). |
| `IsVisible` | `bool` | Whether `"Convert with AliHa FFMPEG"` appears (`ECS_ENABLED` vs `ECS_HIDDEN`) | `true` iff at least one entry in `SanitizedPaths` is an existing directory (`Directory.Exists`) or `ContainerCatalog.IsInputMediaFile(p)` (supports mixed media + unsupported selections cleanly). |

---

## State Transitions: `ExplorerMenuState` on Windows 11

```text
[NotInstalled]
   |-- Install() (Dev Mode ON or UAC accepted) ------------------> [InstalledCurrent] (Classic + Win11)
   |-- Install() (Dev Mode OFF, UAC canceled / Win11 error) -----> [PartiallyInstalled] (IsClassicOnlyOnWin11 = true, Win11FallbackReason set)

[PartiallyInstalled] (e.g. Win11 missing, partial classic, or AppVersion upgraded)
   |-- Install() (re-registers classic + Win11) -----------------> [InstalledCurrent]
   |-- Uninstall() (removes classic + any Win11 pkg) ------------> [NotInstalled]

[InstalledDifferentPath] (Classic path or Win11 ExternalLocation differs from current exe/dir)
   |-- Install() (updates classic + replaces Win11 pkg) ---------> [InstalledCurrent]
   |-- Uninstall() ----------------------------------------------> [NotInstalled]

[InstalledCurrent]
   |-- App moves to Folder B ------------------------------------> [InstalledDifferentPath]
   |-- App updates version (2.2.0 -> 2.3.0) in same folder ------> [PartiallyInstalled] (Win11PackageCurrent = false)
   |-- Uninstall() ----------------------------------------------> [NotInstalled]
```
