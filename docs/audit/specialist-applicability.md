# Specialist Applicability Matrix

Repository profile: Windows-only `.NET 10` desktop WinForms GUI (`AliHaFFMPEG`) over a pure class library (`AliHaFFMPEG.Core`), xUnit unit suite (`AliHaFFMPEG.Core.Tests`), `FlaUI.UIA3` Windows UI Automation suite (`AliHaFFMPEG.UiTests`), PowerShell release/screenshot scripts, and GitHub Actions workflows. No database, ORM, web server, container, authentication system, multi-tenancy, or AI/LLM runtime exists in the application.

## Applicability Decisions

| Discipline / Specialist | Status | Assigned Team | Justification | Technologies & Modules | Risks & Priority |
|---|---|---|---|---|---|
| Functional correctness engineer | Required | `S1`, `S3` | Core FFmpeg command generation, preset resolution, media probing, batch queue, settings persistence | C#/.NET 10, `AliHaFFMPEG.Core`, `AliHaFFMPEG` | High |
| Requirements & product coherence specialist | Required | `S1`, `S5` | Verify `README.md` feature claims, presets, and user workflows against actual implementation | `README.md`, `BuiltInPresets`, `MainForm`, `AboutForm` | Normal |
| FFmpeg / media domain specialist | Required | `S1` | Codec/container/pixel-format/bitrate/2-pass/stream-mapping rules against real `ffmpeg.exe` & `ffprobe.exe` | `CommandBuilder`, `CompatibilityChecker`, `EncoderCatalog`, `ContainerCatalog`, `MediaInfoReader` | High |
| Systems engineer | Required | `S1`, `S2`, `S3` | End-to-end process pipeline: UI -> Core -> `ffmpeg`/`ffprobe` -> progress pipe -> logs -> OS shell | Cross-project boundaries | High |
| Mathematical & algorithm engineer | Required | `S1` | 2-pass target-size kbps math, CRF/qscale/AMF-QP mappings, time parsing, percentage/ETA calculations | `CommandBuilder`, `TimeParser`, `ProgressParser`, `FfmpegArgValidator` | Normal |
| State machine specialist | Required | `S3` | Batch conversion, pause/cancel/shutdown, preset-loading suppression flags, About update busy/check states | `MainForm`, `AboutForm` | High |
| Software architect & API design engineer | Required | `S3`, `S4` | Thin-UI / pure-Core separation, public DTO/method contracts, `presets.json`/`settings.json` compatibility | Solution-wide | Normal |
| Clean code & unslopping specialist | Required | `S4` | Bloat, duplication, oversized handlers (`MainForm.cs` 2163 lines), dead code, stale comments | All C# & PowerShell sources | Normal |
| C#/.NET language & static analysis specialist | Required | `S4` | Roslyn `latest-recommended` diagnostics (`CA1305`, `CA1310`, `CA2016`, disposal, nullability) | `.csproj`, all `.cs` files | Normal |
| Refactoring & compatibility engineer | Required | `S4` | Preserve existing JSON schemas and public signatures while simplifying hot spots | `MyPreset`, `ConversionSettings`, `CommandBuilder` | Normal |
| Application security & threat modeling specialist | Required | `S2` | Command/argument injection (`ExtraArgs`, paths), zip-slip/zip-bomb, batch command injection, untrusted JSON/metadata | `FfmpegArgValidator`, `ProcessRunner`, `Downloader`, `AppUpdater`, `MainForm` | High |
| HTTP / TLS / network resilience engineer | Required | `S2` | GitHub API update checks, redirect HTTPS enforcement, download streaming limits, timeouts, cancellation | `UpdateChecker`, `Downloader` | High |
| Supply chain, release & DevOps specialist | Required | `S2`, `S4` | GitHub Actions workflows, SHA256 release verification, NuGet vulnerability checks, GPL binary separation | `.github/workflows/*`, `scripts/*`, `.csproj` | Normal |
| Performance, memory & async/multithreading engineer | Required | `S2`, `S3` | Process stdout/stderr pipe deadlocks, `CancellationTokenSource` races/disposal, WinForms UI thread marshaling, unbounded buffers | `ProcessRunner`, `MainForm`, `AboutForm`, `EncoderCatalog` | High |
| Storage & filesystem engineer | Required | `S2`, `S3` | Atomic JSON writes, temp directory cleanup, filename sanitization, log rotation, read-only install dirs | `AppUpdater`, `Downloader`, `MainForm` | High |
| Desktop (WinForms), UI/UX & accessibility specialist | Required | `S3` | DPI scaling, control enable/disable sync, `TabIndex`, `AccessibleName`, contrast (`DESIGN.md`), keyboard `Escape`/`Enter`/`Delete` | `MainForm`, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`, `DESIGN.md` | High |
| File format & parsing specialist | Required | `S1`, `S2` | `ffprobe` JSON parsing, `-progress pipe:1` key/value parsing, time/bitrate parsing, `ExtraArgs` Windows argv tokenization, JSON deserialization | `MediaInfoReader`, `ProgressParser`, `TimeParser`, `FfmpegArgValidator`, `MainForm` | High |
| Date/time & localization/culture specialist | Required | `S1`, `S4` | 24h+ duration formatting/parsing, locale decimal separator (`tr-TR`, `de-DE`, etc.) in FFmpeg flags & bitrate math | `TimeParser`, `ProgressParser`, `CommandBuilder`, `MainForm` | High |
| QA architect & testing specialist (unit/UI/fuzz/failure) | Required | `S5` | Coverage of Core error paths, fuzz/malformed inputs, UI automation gaps, assertion quality | `AliHaFFMPEG.Core.Tests`, `AliHaFFMPEG.UiTests` | High |
| Operating system (Windows) specialist | Required | `S2`, `S3` | Win32 `ProcessStartInfo.ArgumentList`, `cmd.exe` batch self-update, Explorer `/select`, `shutdown.exe`, NTFS permissions | `AppUpdater`, `MainForm`, `FfmpegLocator` | High |
| Dependency & licensing specialist | Required | `S4` | MIT license vs GPL FFmpeg non-bundling, NuGet dependency footprint (`FlaUI.UIA3`, `xunit`) | `LICENSE`, `README.md`, `.csproj`, `scripts/release.ps1` | Normal |
| Documentation & observability specialist | Required | `S4`, `S1` | Accuracy of `README.md`, `AGENTS.md`, `DESIGN.md`; per-job log files, redaction, error diagnostics | `README.md`, `AGENTS.md`, `DESIGN.md`, `MainForm` | Low |
| Database / SQL / DBA / ORM / Migrations / Backup | Not Applicable | - | Application uses local JSON files (`presets.json`, `settings.json`) and no database engine or SQL | None | - |
| Distributed systems / Web server / Cloud / Containers / Load balancing / Real-time (WS/SSE) | Not Applicable | - | Standalone single-user Windows desktop utility; only outbound HTTP GET to GitHub Releases | None | - |
| Authentication / Authorization / Multi-tenancy / Cryptography (at rest) / Privacy (PII) | Conditional -> Resolved N/A | `S2` | No user accounts, login, roles, tenant boundaries, or encrypted storage; only SHA256 integrity hashing (verified by `S2` under supply chain/integrity) | `AppUpdater`, `Downloader` | - |
| Web browser compatibility / Responsive mobile layout | Not Applicable | - | Native Windows WinForms desktop app (`net10.0-windows`); `MinSize` desktop dialog | None | - |
| AI/LLM & AI agent systems | Not Applicable | - | Application has zero AI/LLM features or runtime prompts (`AGENTS.md` governs developer workflow only) | None | - |
| Financial calculation specialist | Not Applicable | - | No monetary or accounting calculations (numeric focus is media bitrate/duration covered by `S1`) | None | - |
| Reporting & analytics / Data import-export | Not Applicable | - | Only preset/settings JSON persistence covered by `S1`/`S3` | None | - |
