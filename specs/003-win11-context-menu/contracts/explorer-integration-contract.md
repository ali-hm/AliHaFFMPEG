# Contracts: Windows 11 File Explorer Integration (`003-win11-context-menu`)

## 1. CLI Activation Contract (`AliHaFFMPEG.exe`)

| Invocation | Mode | Behavior |
|---|---|---|
| `AliHaFFMPEG.exe` (no args) | Normal Desktop UI | Acquires profile mutex, starts `SingleInstanceChannel` pipe server, launches `MainForm` (unpackaged). |
| `AliHaFFMPEG.exe <path1> [<path2> ...]` | Normal / Classic Explorer Launch | Sanitizes paths; if primary instance exists, forwards over `SingleInstanceChannel` pipe and exits `0`; else opens `MainForm` with queued paths. |
| `AliHaFFMPEG.exe -Embedding` (any case, anywhere in COM activation args) | Out-of-Proc COM Server | Skips single-instance mutex and `MainForm` creation; initializes STA message pump, registers `IClassFactory` for `{B7D9E4A2-7F3E-4C4B-9C1F-8E2D4A6B1C90}` via `CoRegisterClassObject(CLSCTX_LOCAL_SERVER, REGCLS_MULTIPLEUSE)`, services `IExplorerCommand`, and exits cleanly after 15s idle or when signaled on `Local\AliHaFFMPEG_ComShutdown_<profileKey>`. |

---

## 2. COM Shell Contract (`IExplorerCommand`)

- **Interface IIDs:**
  - `IExplorerCommand`: `a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9`
  - `IShellItemArray`: `b63ea76d-1f85-456f-a19c-48159efa858b`
  - `IShellItem`: `43826d1e-e718-42ee-bc55-a1e261c37bfe`
  - `IClassFactory`: `00000001-0000-0000-C000-000000000046`
- **Method Guarantees:**
  - `GetTitle`: returns `"Convert with AliHa FFMPEG"` (`ExplorerContextMenu.MenuLabel`) via `CoTaskMemAlloc`.
  - `GetIcon`: returns `$"\"{exePath}\",0"` (`ExplorerContextMenu.BuildIconValue`) via `CoTaskMemAlloc`.
  - `GetCanonicalName`: returns `B7D9E4A2-7F3E-4C4B-9C1F-8E2D4A6B1C90`.
  - `GetState`: returns `ECS_ENABLED (0)` if `ExplorerSelectionEvaluator.Evaluate(paths).IsVisible` is `true`; returns `ECS_HIDDEN (2)` otherwise.
  - `Invoke`: forwards sanitized `paths` to running `MainForm` via `SingleInstanceChannel.TryForwardPathsOnce`; if not running, spawns `AliHaFFMPEG.exe` unpackaged via desktop `IShellWindows` -> `IShellDispatch2.ShellExecute` (with `Process.Start` fallback) and delivers `paths` via `SingleInstanceChannel.TryForwardPaths`.
  - `GetFlags`: returns `ECF_DEFAULT (0)`.
  - `GetToolTip` / `EnumSubCommands`: returns `E_NOTIMPL` (`0x80004001`).

---

## 3. Sparse Package Manifest & Sidecar Contract

- **Files in distribution root (`AliHaFFMPEG-win-x64.zip` and build output):**
  - `AliHaFFMPEG.exe`
  - `AppxManifest.xml` (Developer Mode manifest, `Publisher="CN=Ali Hamidi"`)
  - `AliHaFFMPEG.msix` (Unsigned MSIX generated via `AppxPackaging.dll`, containing Unsigned manifest with `OID.2.25.311729368913984317654407730594956997722=1` + `Assets\StoreLogo.png`)
  - `Assets\StoreLogo.png`
- **Manifest Synchronization Invariant:**
  - Every extension in `ContainerCatalog.InputExtensions` (`48` items) plus `"Directory"` MUST appear as `<desktop5:ItemType Type="...">` inside `<desktop4:FileExplorerContextMenus><desktop4:ItemType ...>` -> `<desktop5:Extension Category="windows.fileExplorerContextMenus">`.
  - `<Identity Version="X.Y.Z.0" />` MUST match `<Version>X.Y.Z</Version>` in `AliHaFFMPEG/AliHaFFMPEG.csproj`.
- **Host Safety / Test Isolation Invariant:**
  - Whenever `ExplorerContextMenu` is called with a non-default `classesSubKey` (such as `ALIHA_EXPLORER_REG_SUBKEY=Software\AliHaFFMPEG_UiTests_...`) and no explicit `ISparsePackageBackend` mock, real OS `Add-AppxPackage` / `Remove-AppxPackage` calls MUST NOT run.

---

## 4. `AboutForm` User-Facing Status & Button Contract

| Condition | `btnExplorerMenu.Text` | `lblStatus.Text` (when surfaced) |
|---|---|---|
| Neither layer installed | `Add Explorer menu` | `Explorer context menu removed.` (after uninstall) or unchanged |
| Classic + Win11 both active & current | `Remove Explorer menu` | `Explorer context menu added (Windows 11 top-level + classic, ...)` / `updated (...)` |
| Classic active on Windows 10 | `Remove Explorer menu` | `Explorer context menu added (48 media types + folders).` |
| Classic active on Win11, Win11 package missing (`IsClassicOnlyOnWin11`) | `Update Explorer menu` (switches to `Remove Explorer menu` for current dialog session if user just canceled UAC) | Clear fallback reason (e.g. UAC canceled / classic-only notice) |
| Classic or Win11 points to another path | `Update Explorer menu` | `Explorer context menu points to another location (<path>). Click 'Update Explorer menu' to repair.` |
| Win11 installed version differs from running app version | `Update Explorer menu` | `Explorer context menu was registered by an older version (<ver>). Click 'Update Explorer menu' to refresh.` |
