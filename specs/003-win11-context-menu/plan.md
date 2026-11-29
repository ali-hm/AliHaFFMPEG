# Implementation Plan: Windows 11 Top-Level Context Menu Without Full MSIX

**Branch**: `master` (in-place feature directory `specs/003-win11-context-menu`) | **Date**: 2026-11-29 | **Spec**: [specs/003-win11-context-menu/spec.md](spec.md)  
**Input**: Feature specification from `specs/003-win11-context-menu/spec.md`

## Summary

Deliver a native Windows 11 top-level File Explorer context menu (`"Convert with AliHa FFMPEG"`) without converting the portable application into a Store or full MSIX container installer. A pure `.NET 10` out-of-proc COM `ExeServer` (`IExplorerCommand` in `AliHaFFMPEG.Core` activated via `AliHaFFMPEG.exe -Embedding`) filters selections by `ContainerCatalog.InputExtensions` / `Directory` and hands off selected paths through desktop `ShellExecute` + `SingleInstanceChannel` so `MainForm` always runs unpackaged against real `%APPDATA%\AliHaFFMPEG`. External package identity (`uap10:AllowExternalContent=true`) registers silently via `AppxManifest.xml` when Windows Developer Mode is enabled, falls back to elevated `-AllowUnsigned` `AliHaFFMPEG.msix` (built via inbox `AppxPackaging.dll`, zero certificate installs) when Developer Mode is disabled, and preserves the per-user `HKCU` classic fallback menu under a single unified `AboutForm` toggle.

## Technical Context

**Language/Version**: C# / `.NET 10` (`net10.0` Core + `net10.0-windows` WinForms UI)  
**Primary Dependencies**: Zero external runtime NuGet packages; uses .NET 10 BCL (`StrategyBasedComWrappers`, `[GeneratedComInterface]`, `System.IO.Pipes`) + Windows inbox OS APIs (`ole32.dll`, `kernelbase.dll`, `shlwapi.dll`, `urlmon.dll`, `AppxPackaging.dll`, `powershell.exe` `Appx` module). Test projects use `xunit` and `FlaUI.UIA3`.  
**Storage**: Per-user `HKCU\Software\Classes` registry keys + Windows 11 per-user AppX Sparse Package store (`AliHaFFMPEG.Shell`); existing `presets.json`, `settings.json`, and `logs\` remain untouched under `%APPDATA%\AliHaFFMPEG` / `ALIHA_DATA_DIR`.  
**Testing**: `dotnet test AliHaFFMPEG.Core.Tests -c Release` (headless unit/integration tests) and `dotnet test AliHaFFMPEG.UiTests -c Release` (`FlaUI.UIA3` live WinForms UI tests), plus live Windows 11 File Explorer verification.  
**Target Platform**: Windows 11 x64 (`Build >= 22000`) for primary menu; Windows 10 x64 continues classic-only fallback cleanly.  
**Project Type**: Windows desktop utility (`WinExe` + `Core` library).  
**Performance Goals**: COM server warm activation `< 200 ms` (measured `85 ms` warm), `GetState` evaluation `< 5 ms`, repeat right-clicks `< 5 ms` via brief idle reuse (`15 s`), and `< 1 ms` status check via `GetPackagePathByFullName2`.  
**Constraints**: Zero C++ compiler dependency, zero Windows SDK install on user or CI machines, zero certificate store pollution, zero test pollution on host registry/shell state, and safe process breakaway/shutdown across in-app self-updates (`AppUpdater`).  
**Scale/Scope**: Single unified context menu entry across `Directory` + `48` `ContainerCatalog.InputExtensions`, supporting multi-selection up to `SingleInstanceChannel.MaxPathsPerMessage` (`4096`), packaged with 3 lightweight sidecars (`~15 KB`).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Compliance | Notes |
|---|---|---|
| I. Preserve Existing Architecture & Stack | PASS | COM interfaces, manifest/MSIX builder, and deployment orchestration live in UI-free `AliHaFFMPEG.Core` (`net10.0`); WinForms UI stays thin in `AboutForm` and `Program.cs`. |
| II. Reuse Existing Owners & Patterns | PASS | Extends `ExplorerContextMenu`, `SingleInstanceChannel`, `ContainerCatalog`, `AboutForm`, `Program`, `AppUpdater`, `scripts/release.ps1`, and `.github/workflows/release.yml`. |
| III. Zero Unjustified Dependencies | PASS | Zero new NuGet packages; uses .NET 10 BCL + Windows inbox `AppxPackaging.dll`. |
| IV. Backward Compatibility & Contracts | PASS | Preserves existing `ExplorerContextMenu` signatures, `ExplorerMenuState` enum values, `presets.json`/`settings.json`, and `ALIHA_EXPLORER_REG_SUBKEY` test isolation. |
| V. Security, Process Trust & Permissions | PASS | Subprocesses use `ArgumentList` (`UseShellExecute = false`), OS tools anchored to `SystemRoot`/`System32`, zero custom root/machine certs, zip sidecars stay compatible with `AppUpdater`'s zip-slip/byte guards. |
| VI. Avoid Unrelated Refactoring | PASS | Scoped strictly to Explorer/COM integration, `AboutForm` toggle, packaging scripts, tests, and synchronized docs. |
| VII. Minimal, Culture-Safe Changes | PASS | Uses `StringComparison` / `CultureInfo.InvariantCulture`, async `AboutForm` guards (`IsDisposed || Disposing`, `_busy`), High Contrast and `DESIGN.md` compliance. |
| VIII. Regression Tests | PASS | Unit tests cover manifest sync, PublisherId hashing, `IAppxFactory` `.msix` creation, `GetState` filtering, and mocked unified status/fallback; `UiTests` verifies live `AboutForm` and isolated registry behavior. |
| IX. Validate Existing Consumers | PASS | Callers across `AboutForm`, `Program`, `ExplorerAndDragDropTests`, and `WinFormsClickThroughTests` checked and validated via full Release build + analyzers + `Core.Tests` + `UiTests`. |
| X. Grounded in Verified Evidence | PASS | Every OS assumption (`ExeServer` COM activation, `0x800B0109`, `0x80073D2D`, `%APPDATA%` VFS, `Remove-AppxPackage` termination, `IShellWindows` breakaway, `85 ms` warm `-Embedding`) empirically verified on host `10.0.26300`. |

## Project Structure

### Documentation (this feature)

```text
specs/003-win11-context-menu/
├── spec.md                                     # Feature specification (clarified)
├── plan.md                                     # This implementation plan
├── research.md                                 # Empirical Windows 11 OS findings & decisions
├── data-model.md                               # Entities, sidecars, and state transitions
├── quickstart.md                               # Build, test, package, and live Explorer test guide
├── contracts/
│   └── explorer-integration-contract.md        # CLI, COM, manifest, and AboutForm contracts
└── checklists/
    └── requirements.md                         # Specification readiness checklist
```

### Source Code (repository root)

```text
AliHaFFMPEG.Core/
├── ExplorerCommandServer.cs                    # [NEW] IExplorerCommand COM server, selection evaluator, STA pump
├── SparsePackageManager.cs                     # [NEW] Manifest XML, AppxPackaging .msix builder, Win32 status & deploy
├── ExplorerContextMenu.cs                      # [MOD] Unified classic HKCU + Win11 sparse-package orchestration
└── SingleInstanceChannel.cs                    # [USE] Existing profile-scoped NamedPipe launch forwarding

AliHaFFMPEG/
├── Assets/
│   └── StoreLogo.png                           # [NEW] 150x150 RGBA logo derived from app.ico (also embedded)
├── AliHaFFMPEG.csproj                          # [MOD] Embed StoreLogo.png fallback + run Build-SparsePackage.ps1
├── Program.cs                                  # [MOD] Route -Embedding COM host + unpackaged desktop ShellExecute handoff
└── AboutForm.cs                                # [MOD] Async Explorer toggle, unified/classic-only/version-drift messages, COM shutdown before update

scripts/
├── Build-SparsePackage.ps1                     # [NEW] Build-time AppxManifest.xml + AliHaFFMPEG.msix + Assets generator
└── release.ps1                                 # [MOD] Include sidecars in AliHaFFMPEG-win-x64.zip

.github/workflows/
└── release.yml                                 # [MOD] Include sidecars in AliHaFFMPEG-win-x64.zip + release notes check

AliHaFFMPEG.Core.Tests/
└── ExplorerAndDragDropTests.cs                 # [MOD] Win11 COM selection, manifest sync, MSIX pack, PublisherId & unified status tests

AliHaFFMPEG.UiTests/
└── WinFormsClickThroughTests.cs                # [MOD] Async Explorer UI flow + sidecar presence checks

docs/ + README.md + DESIGN.md + AGENTS.md       # [MOD] Synchronized architecture, codebase map, changelog, memory, and user docs
```

**Structure Decision**: Keep all COM interop, selection filtering, manifest generation, `.msix` building, and deployment logic inside `AliHaFFMPEG.Core` (two clean cohesive files extending `ExplorerContextMenu`), leaving `Program.cs` and `AboutForm.cs` as thin desktop integration layers with zero extra NuGet packages.

## Complexity Tracking

No constitution violations; zero new projects or external dependencies added.
