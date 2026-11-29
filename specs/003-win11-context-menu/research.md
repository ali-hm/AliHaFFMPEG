# Research: Windows 11 Top-Level Context Menu Without Full MSIX

**Feature:** `003-win11-context-menu`  
**Date:** 2026-11-29  
**Host Verified:** Windows 11 (`10.0.26300`, x64), `.NET SDK 10.0.402`

---

## Decision 1: Pure `.NET 10` Out-of-Proc COM `ExeServer` (`IExplorerCommand`)

- **Decision:** Implement `IExplorerCommand` (`{B7D9E4A2-7F3E-4C4B-9C1F-8E2D4A6B1C90}`) and `IClassFactory` directly inside `AliHaFFMPEG.Core` / `AliHaFFMPEG.exe -Embedding` using .NET 10 BCL `StrategyBasedComWrappers` and `[GeneratedComInterface]` with `CoRegisterClassObject(CLSCTX_LOCAL_SERVER, REGCLS_MULTIPLEUSE)`.
- **Rationale:**
  - Live File Explorer testing on Windows 11 (`10.0.26300`) verified that Windows 11 activates a `.NET 10` out-of-proc `com:ExeServer`, passes `IShellItemArray` file/folder selections to `GetState`, renders `"Convert with AliHa FFMPEG"` with `app.ico` (`"path",0`) directly in the primary Windows 11 context menu, and hides unsupported extensions (such as `.txt`) via `<desktop5:ItemType>`.
  - Avoids introducing a C++ toolchain, native `.dll` compilation, or in-process `explorer.exe` DLL file locking during updates and uninstalls.
  - Benchmark of `PublishSingleFile=true` + `IncludeNativeLibrariesForSelfExtract=true` `-Embedding` startup measured **867 ms** cold (first post-install native extraction) and **85 ms** warm. Keeping the COM server alive for a short idle window (`15s`) makes subsequent right-clicks `< 5 ms`.
- **Alternatives Considered:**
  - *Native C++ `IExplorerCommand` DLL (`DllSurrogate` or in-proc):* Rejected because no C++ toolchain exists in the repo/build pipeline and in-proc shell DLLs stay locked in `explorer.exe` across updates.
  - *Dedicated tiny `.NET` companion `.exe`:* Unnecessary extra 100+ MB self-contained runtime binary (or fragile framework-dependent assumption on clean user PCs) when `-Embedding` short-circuits before WinForms startup in `85 ms` warm.

---

## Decision 2: Unpackaged UI Continuity via `IShellWindows` Desktop `ShellExecute` + `SingleInstanceChannel`

- **Decision:** When `IExplorerCommand::Invoke` runs inside `-Embedding`:
  1. First try `SingleInstanceChannel.TryForwardPathsOnce` over the profile-scoped `CurrentUserOnly` NamedPipe to reach any running `MainForm`.
  2. If no UI is running, launch `AliHaFFMPEG.exe` with no path arguments via `explorer.exe`'s desktop shell (`CLSID_ShellWindows` -> `SWC_DESKTOP` -> `IShellBrowser` -> `IShellView` -> `IShellDispatch2.ShellExecute`) with a `ProcessStartInfo` fallback, then transfer all paths via `SingleInstanceChannel.TryForwardPaths`.
- **Rationale:**
  - **Empirically verified VFS trap:** A process running directly under Sparse Package identity writes `%APPDATA%\AliHaFFMPEG` to virtualized `%LOCALAPPDATA%\Packages\<PFN>\LocalCache\Roaming\AliHaFFMPEG` rather than real `%APPDATA%\AliHaFFMPEG`, splitting user presets and settings.
  - **Empirically verified process-termination trap:** `Remove-AppxPackage` terminates any running process carrying the package token; if `MainForm` ran packaged, clicking `Remove Explorer menu` inside `AboutForm` would kill the open application.
  - **Empirically verified fix:** Launching via desktop `IShellDispatch2.ShellExecute` spawns `MainForm` with `GetCurrentPackageFullName == APPMODEL_ERROR_NO_PACKAGE (15700)`, reading/writing real `%APPDATA%\AliHaFFMPEG`, and `Invoke` transferring paths via `NamedPipe` (already proven cross-boundary between packaged `runFullTrust` client and unpackaged server) eliminates command-line quoting and 32 KB argument-length limits.
  - Signaling a named `EventWaitHandle` (`Local\AliHaFFMPEG_ComShutdown_<profileHash>`) lets `AppUpdater` and `ExplorerContextMenu` close idle `-Embedding` processes cleanly before overwriting `AliHaFFMPEG.exe` or re-registering the package.
- **Alternatives Considered:**
  - *`PROC_THREAD_ATTRIBUTE_DESKTOP_APP_POLICY` (`BREAKAWAY_OVERRIDE = 0x04`):* Empirically tested on Windows 11 (`10.0.26300`); launching the package's own `Executable` child kept package identity (`rc=122`).
  - *`<desktop6:FileSystemWriteVirtualization>disabled</desktop6:FileSystemWriteVirtualization>` + `unvirtualizedResources`:* Fixes `%APPDATA%` redirection, but adds a restricted capability and still suffers `Remove-AppxPackage` process termination if `MainForm` runs packaged.

---

## Decision 3: Dual-Mode Sparse Package Registration (Dev Mode Silent vs `-AllowUnsigned` UAC)

- **Decision:** Register external identity using Windows 11 Sparse Packaging (`uap10:AllowExternalContent=true`):
  - **Developer Mode ON** (`HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock\AllowDevelopmentWithoutDevLicense == 1`): Register loose `AppxManifest.xml` (`Publisher="CN=Ali Hamidi"`) silently via `Add-AppxPackage -Register -ExternalLocation <dir> -ForceApplicationShutdown` with zero UAC prompts and zero certificates.
  - **Developer Mode OFF**: Register pre-built unsigned `AliHaFFMPEG.msix` (`Publisher="CN=Ali Hamidi, OID.2.25.311729368913984317654407730594956997722=1"`) via elevated (`Verb="runas"`) `Add-AppxPackage -Path AliHaFFMPEG.msix -AllowUnsigned -ExternalLocation <dir> -ForceApplicationShutdown` (1 standard Windows UAC prompt, zero machine/root certificate installs).
  - **Uninstall**: `Remove-AppxPackage` for both `Dev` and `Unsigned` package family names (`AliHaFFMPEG.Shell_hsk4pm52krm2c` and `AliHaFFMPEG.Shell_1a22n1nbsrndr`), which runs non-elevated for the current user.
  - **Fast Query**: Query installed state and `ExternalLocation` via Win32 `kernelbase.dll` `GetPackagesByPackageFamily` + `GetPackagePathByFullName2(PathType = 5 / EffectiveExternal)` in `< 1 ms`.
- **Rationale:**
  - Empirical testing on Windows 11 (`10.0.26300`) disproved the assumption that `CurrentUser\TrustedPeople` works without elevation: importing a self-signed `.cer` into `CurrentUser\TrustedPeople` failed `Add-AppxPackage` with `0x800B0109` (`CERT_E_UNTRUSTEDROOT`).
  - Empirical testing also revealed `0x80073D2D`: `Add-AppxPackage -Register` rejects `OID.2.25.311729368913984317654407730594956997722=1`, whereas `-AllowUnsigned` requires it. Supporting both publisher families with the same fixed COM CLSID satisfies both Developer Mode and standard Windows 11 machines with zero certificate pollution.
  - `ComputePublisherId` (UTF-16LE SHA-256 first 8 bytes + 0-bit padded to 13 Crockford Base32 lowercase characters) was verified to match Windows `PackageFamilyName` output bit-for-bit.
- **Alternatives Considered:**
  - *Self-signed cert into `LocalMachine\TrustedPeople` or `CurrentUser\Root`:* Still requires elevation or OS Root CA security warnings while mutating certificate stores; rejected per user selection (`unsigned_uac_with_dev_silent`).
  - *Non-admin `-AllowUnsigned`:* Empirically failed on Windows 11 with `0x80073D2B` for packages declaring `com:ExeServer` executable activations.

---

## Decision 4: Zero-SDK `.msix` Packaging via Windows Inbox `AppxPackaging.dll` & Sidecar Zip Layout

- **Decision:** Build `AliHaFFMPEG.msix` using Windows built-in `AppxPackaging.dll` (`IAppxFactory` / `IAppxPackageWriter`) and ship 3 lightweight sidecar artifacts alongside `AliHaFFMPEG.exe` (`AppxManifest.xml`, `AliHaFFMPEG.msix`, `Assets\StoreLogo.png`, ~15 KB combined):
  - Build/publish automation (`scripts/Build-SparsePackage.ps1` invoked by `AliHaFFMPEG.csproj` `AfterTargets="Build;Publish"`) generates `AppxManifest.xml`, copies `Assets\StoreLogo.png`, and builds `AliHaFFMPEG.msix` directly from `AliHaFFMPEG.csproj` `<Version>` and `ContainerCatalog.cs` `InputExtensions` with zero Windows SDK installation required on build or CI hosts.
  - `SparsePackageManager.EnsurePackageSidecars` also embeds the same manifest + `IAppxFactory` packer in `AliHaFFMPEG.Core` (with embedded `AliHaFFMPEG.StoreLogo.png` fallback) so self-healing works if sidecars are missing when a user runs `Add Explorer menu`.
  - Both `scripts/release.ps1` and `.github/workflows/release.yml` include the sidecars in `AliHaFFMPEG-win-x64.zip`; `AppUpdater.CreateApplyScript`'s existing `xcopy /E /Y /I` deploys them automatically during in-app updates.
- **Rationale:**
  - Preserves Constitution Principle III (zero NuGet dependencies, zero Windows SDK build dependencies) and delivers a portable zip that works immediately after extraction.
- **Alternatives Considered:**
  - *Hard-requiring `makeappx.exe` from `Microsoft.Windows.SDK.BuildTools`:* Unnecessary build dependency when `C:\Windows\System32\AppxPackaging.dll` (`IAppxFactory`) ships on every Windows 10/11 desktop and CI runner.

---

## Decision 5: Unified `AboutForm` Integration, Version Drift Repair, & Test Isolation

- **Decision:** Extend `ExplorerContextMenu` and `AboutForm`:
  - Keep `ExplorerMenuState` enum values untouched (`NotInstalled`, `InstalledCurrent`, `InstalledDifferentPath`, `PartiallyInstalled`) and add Windows 11 fields (`Win11Eligible`, `Win11PackageInstalled`, `Win11PackageCurrent`, `Win11DeveloperMode`, `Win11ExternalLocation`, `Win11PackageVersion`, `Win11FallbackReason`, `IsClassicOnlyOnWin11`) to `ExplorerMenuStatus`.
  - If `AliHaFFMPEG` is updated in-place (same folder, newer `<Version>`), `Win11PackageCurrent` becomes `false`, surfacing `"Update Explorer menu"` in `AboutForm` to refresh the sparse package to the new version/extension list.
  - Run `btnExplorerMenu_Click` asynchronously (`async void` with `_busy` lock and cancellation guard) so UAC or `Add-AppxPackage` never freezes the UI thread.
  - Keep test isolation strict: whenever `classesSubKey != ExplorerContextMenu.DefaultClassesSubKey` (via `ALIHA_EXPLORER_REG_SUBKEY`) and no injected `ISparsePackageBackend` is passed, Windows 11 Appx deployment is bypassed completely so `Core.Tests` and `UiTests` never alter the real machine's Windows Shell registration.
- **Rationale:** Preserves backward compatibility with all existing callers and `AliHaFFMPEG.UiTests` assertions while covering every new state and edge case.
