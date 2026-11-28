# Architecture & Risk Map

## Module & Dependency Graph

```mermaid
flowchart TD
    UI["AliHaFFMPEG (WinForms UI)\nProgram, MainForm, AboutForm, PresetBrowserForm, PresetNameForm"]
    CORE["AliHaFFMPEG.Core\nCommandBuilder, CompatibilityChecker, Catalogs, Parsers, Validators, Updaters"]
    TESTS["AliHaFFMPEG.Core.Tests (xUnit)"]
    UITESTS["AliHaFFMPEG.UiTests (FlaUI.UIA3)"]
    EXT_FF["External Processes\nffmpeg.exe / ffprobe.exe / explorer.exe / shutdown.exe / cmd.exe"]
    EXT_NET["External Network\napi.github.com / github.com (HTTPS)"]
    EXT_FS["Local Filesystem\nMedia inputs/outputs, %APPDATA%\\AliHaFFMPEG, Temp, InstallDir"]

    UI --> CORE
    TESTS --> CORE
    UITESTS --> UI
    CORE --> EXT_FF
    CORE --> EXT_NET
    UI --> EXT_FF
    UI --> EXT_FS
    CORE --> EXT_FS
```

No circular project dependencies exist (`0` call-graph cycles detected by `codebase-memory-mcp`).

## Entry Points & Critical Workflows

1. **Application Startup (`Program.Main` -> `MainForm_Load`):**
   - Resolves `ffmpeg.exe` / `ffprobe.exe` via `FfmpegLocator.FindTool`.
   - Applies fallback codec/container lists, loads `presets.json` and `settings.json`, triggers async `EncoderCatalog.DetectAvailableAsync` + `ProbeWorkingHardwareEncodersAsync`, and triggers silent `UpdateChecker.CheckForUpdateAsync`.
2. **Media Inspection (`txtFilePath_TextChanged` -> `MediaInfoReader.ProbeAsync`):**
   - Runs `ffprobe.exe -v quiet -print_format json -show_format -show_streams <path>`, parses streams/duration/audio bitrate, updates `lblMediaInfo` and target-size bitrate calculation.
3. **Command Generation & Validation (`MainForm.BuildParams` -> `CommandBuilder.BuildArguments`):**
   - Validates settings and `ExtraArgs` (`FfmpegArgValidator.TokenizeExtraArgs`), computes 2-pass target bitrate (`ComputeTargetBitrate`), emits `ProcessStartInfo.ArgumentList` tokens, checks `CompatibilityChecker.Validate`.
4. **Single/Batch Conversion (`btnConvert_Click` -> `RunTwoPassAsync` / `RunFfmpegAsync`):**
   - Plans outputs, prompts overwrite once, runs `ffmpeg.exe` with `-progress pipe:1`, streams progress/errors to `ProgressParser` and rolling `_errorTail`, writes per-job logs, handles Cancel (`q` -> `Kill(true)`), handles form exit cleanup, optionally runs `shutdown.exe` or notifies user.
5. **Self-Update & FFmpeg Installer (`AboutForm` -> `UpdateChecker`, `Downloader`, `FfmpegManager`, `AppUpdater`):**
   - Fetches GitHub Releases API JSON, validates repo/HTTPS/redirects/size caps, verifies SHA256 against `SHA256SUMS.txt` / release body, safely extracts zip entries (zip-slip, entry count, streamed byte cap), or writes and spawns `cmd.exe` self-update `.bat` script.
6. **Release & CI Automation (`.github/workflows/*`, `scripts/*.ps1`):**
   - Version bumping, test gating, release note generation from git subjects, single-file publishing, SHA256 generation, and GitHub Release publishing.

## Trust Boundaries & Risk Map

| Boundary / Area | Untrusted Inputs / Assets | Threats & Failure Modes | Risk |
|---|---|---|---|
| CLI Execution (`FfmpegArgValidator`, `CommandBuilder`, `ProcessRunner`, `MainForm`) | `ExtraArgs`, file paths starting with `-`, `presets.json` fields, custom destination paths | Argument smuggling/injection, `ffmpeg` interpreting filenames as flags, stdout/stderr pipe deadlock, orphan `ffmpeg` processes, disposal/UI-thread races | **HIGH** |
| GitHub Updates & Downloads (`UpdateChecker`, `Downloader`, `AppUpdater`, `AboutForm`) | GitHub API JSON, `UpdateRepository` config, HTTP redirects, downloaded `.zip`/`.exe`, archive entry paths/sizes | Arbitrary repo redirect, HTTP downgrade, zip-slip traversal, zip-bomb (header spoofing / entry count), batch metacharacter injection in `.bat`, partial self-update overwrite | **HIGH** |
| Local Persistence & Filesystem (`MainForm`, `AppUpdater`, `Downloader`) | `%APPDATA%\AliHaFFMPEG\presets.json`, `settings.json`, media folders, log files | Corrupt partial JSON writes, path traversal/invalid `DestFolder`, symlink/junction issues, filename collision, disk/permission failures | **HIGH** |
| Media Parsing & Math (`MediaInfoReader`, `ProgressParser`, `TimeParser`, `CommandBuilder`) | Untrusted `ffprobe` JSON, `ffmpeg` stderr/stdout, trim strings, user locale settings | Culture-specific number formatting/parsing (`CA1305`), NaN/Infinity/overflow, null/missing streams, >24h time truncation, silent wrong codec/container flags | **HIGH** |
| WinForms State & Accessibility (`MainForm`, `AboutForm`, `PresetBrowserForm`, `PresetNameForm`) | User clicks, drag/drop, async completion callbacks, DPI scaling | Race between async encoder probe / ffprobe / conversion / FormClosing, disabled-control state leaks, contrast/focus/UIA regressions | **NORMAL** |
| Release Scripts & CI (`.github/workflows/*`, `scripts/*.ps1`) | Git commit subjects, tags, `Version`, remote URLs | Tag/version mismatch, shell/markdown injection via commit titles, partial local release artifacts | **NORMAL** |
