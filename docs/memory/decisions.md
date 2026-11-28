# Architectural & Design Decisions

Durable design decisions established from repository code, project files, and specifications.

| ID | Decision | Rationale & Impact | Evidence |
|---|---|---|---|
| `DEC-01` | Thin WinForms view (`AliHaFFMPEG`) over pure `AliHaFFMPEG.Core` (`net10.0`) | Isolates CLI generation, parsing, validation, and updater logic from Windows UI so `Core` stays headless-testable with zero circular dependencies. | `AliHaFFMPEG.Core.csproj`, `AGENTS.md` |
| `DEC-02` | Zero third-party runtime NuGet packages (`BCL` + `System.Text.Json` only) | Avoids dependency bloat and keeps single-file self-contained `win-x64` output compact; test deps stay confined to test projects. | `AliHaFFMPEG.Core.csproj`, `AliHaFFMPEG.csproj` |
| `DEC-03` | Runtime `BtbN/FFmpeg-Builds` download instead of bundling `ffmpeg`/`ffprobe` | Keeps the MIT-licensed repository and release zip strictly separate from GPL-licensed FFmpeg binaries. | `README.md`, `LICENSE`, `Downloader.cs` |
| `DEC-04` | `ProcessStartInfo.ArgumentList` + `FfmpegArgValidator` (`-progress` locked) | Prevents shell command injection while preserving power-user `ExtraArgs` filters and `-i` inputs; `CompatibilityChecker` emits non-blocking positional warnings. | `FfmpegArgValidator.cs`, `CommandBuilder.cs`, `ProcessRunner.cs` |
| `DEC-05` | Fail-closed HTTPS/SHA256 & atomic zip/rollback install | Enforces manual HTTPS redirects (`AllowAutoRedirect=false`), prefers `SHA256SUMS.txt` over release body, blocks zip-slip/>2000 entries/>1 GB, limits DLLs to versioned FFmpeg libraries, and rolls back on locked-file errors. | `Downloader.cs`, `UpdateChecker.cs`, `AppUpdater.cs` |
| `DEC-06` | Legacy `Downloader.DownloadFileAsync` signature preserved | Retains `(..., CancellationToken, long?)` parameter order for public compatibility despite 2 intentional `CA1068` diagnostics. | `Downloader.cs`, `docs/architecture.md` |
| `DEC-07` | Single local JSON store in `MainForm.PresetsDir` (no CWD fallback, no DB) | Uses `%APPDATA%\AliHaFFMPEG` (or rooted `ALIHA_DATA_DIR`) with atomic writes and `.corrupt-*` backups; legacy CWD `presets.settings` lookup removed to block untrusted directory imports. | `MainForm.cs`, `AppUpdater.cs` |
| `DEC-08` | Single `<Version>` source of truth & dual Local/Remote release modes | `AliHaFFMPEG.csproj` `<Version>` drives app display and CI tag validation (`vX.Y.Z`); `Local` mode avoids tag-push triggers while `Remote` triggers idempotent CI packaging. | `scripts/release.ps1`, `.github/workflows/release.yml`, `README.md` |
| `DEC-09` | Live `FlaUI.UIA3` harness + `DESIGN.md` visual baseline | UI changes are gated against real `AliHaFFMPEG.exe` + `ffmpeg.exe` execution, WCAG AA (`>= 4.5:1`) color pairs, High Contrast system fallback, and `ENERGY 1 / RHYTHM 1 / MOTION 1`. | `DESIGN.md`, `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs` |
| `DEC-10` | Native `opus` fallback retained with automatic `-strict -2` | Preserves Opus support on FFmpeg builds lacking `libopus` while avoiding experimental-encoder crashes (`CommandBuilder` emits `-strict -2`). | `EncoderCatalog.cs`, `CommandBuilder.cs` |
