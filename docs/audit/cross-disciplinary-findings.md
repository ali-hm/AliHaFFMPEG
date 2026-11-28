# Cross-Disciplinary Findings & Failure Chains

**Repository:** `D:\projects\AliHaFFMPEG` (`ali-hm/AliHaFFMPEG`)
**Revision:** `15885b83bc28a8669df40d1ecb23b071a6c0c068`
**Date:** `2026-11-28`

This artifact captures defects discovered only at the boundary between specialist domains (`S1` to `S5`), where individual layers look locally reasonable in isolation but compose into critical failures.

---

## Chain 1: Startup Missing FFmpeg + In-Dialog Update + Persistence + CTS Disposal (`S3-001` x `S2-005`)

- **Participating IDs:** `AUD-001`, `AUD-005`, `AUD-036`
- **Domains:** WinForms Lifecycle (`S3`) + Updater Execution (`S2`) + Persistence (`S3`/`S4`)
- **Mechanism:**
  1. `MainForm_Load` checks `_ffmpegPath` and runs modal `ShowAboutDialog()` BEFORE `LoadUiSettings()`.
  2. Inside `AboutForm`, installing an app update invokes `Application.Exit()`.
  3. `MainForm_FormClosing` calls `SaveUiSettings()` before settings were loaded, writing blank defaults into `%APPDATA%\AliHaFFMPEG\settings.json` (erasing user `DestFolder` and `UpdateRepository`).
  4. `MainForm` disposes `_formCts`, `ShowAboutDialog()` unwinds, and `MainForm_Load` calls `RefreshEncodersAsync()`, throwing `ObjectDisposedException` on `_formCts.Token`.
- **Compounded Risk:** Permanent user configuration loss combined with an unhandled startup crash immediately during self-update restart.

---

## Chain 2: Fail-Open Checksum + CWD Binary Hijacking + Unguarded `.bat` Update (`S2-002` x `S2-003` x `S2-005` x `S4-006`)

- **Participating IDs:** `AUD-003`, `AUD-004`, `AUD-005`, `AUD-033`
- **Domains:** Security (`S2`) + Cancellation (`S4`) + Testing (`S5`)
- **Mechanism:**
  1. `Downloader.FfmpegManager` swallows `OperationCanceledException` in `ResolveWindowsBuildAsync` and falls back to an unverified `FallbackWindowsBuildUrl`, or skips SHA256 when `ResolveSha256FromUrlAsync` returns `null`.
  2. `IsAllowedInstallFile` copies arbitrary `*.dll` files from the extracted archive into `AppContext.BaseDirectory`.
  3. Simultaneously, `AppUpdater` and `MainForm` spawn unanchored `cmd.exe`, `powershell`, `xcopy`, `explorer.exe`, and `shutdown`, while `AppUpdater.CreateApplyScript` extracts `.zip` via raw `Expand-Archive` (bypassing `ExtractArchiveSafely`) and lacks UTF-8 codepage setup.
- **Compounded Risk:** Any single network glitch, proxy interference, malicious archive entry, or untrusted download folder (`Downloads\`) chains into code execution or broken non-atomic updates, masked by 0% unit coverage in `AppUpdater` and `FfmpegManager.DownloadAndInstallAsync`.

---

## Chain 3: Untrusted `ExtraArgs` / Legacy Presets + Unconditional `-y` + Missing Input Validation (`S1-002` x `S1-012` x `S1-013` x `S2-004`)

- **Participating IDs:** `AUD-006`, `AUD-009`, `AUD-030`, `AUD-031`
- **Domains:** Media Domain (`S1`) + Security (`S2`) + QA Validation (`S5`)
- **Mechanism:**
  1. `MainForm.LoadPresets` imports `presets.settings` from CWD, and `RunFfmpegAsync` appends `-y` unconditionally after all `ExtraArgs` tokens.
  2. Meanwhile, `CommandBuilder` appends `extraTokens` after `-map` and output options (`-c:v`), breaking valid multi-input `-i overlay.png -map 1:v` (even though `SecurityValidatorTests` asserts it works), allowing bare trailing `-vf` to consume `outputPath`, and allowing positional output paths in `ExtraArgs` to silently overwrite arbitrary files while breaking `-n`.
  3. `CompatibilityChecker` and `FormatDisplayArg` also miss `-c:v copy` + `-vf` conflicts and cmd/PowerShell metacharacters (`&|<>()^`).
- **Compounded Risk:** Valid power-user commands fail at runtime, while malicious or malformed `ExtraArgs` / CWD `presets.settings` bypass overwrite protection.

---

## Chain 4: Async Probing + Stop Cancellation + Progress Pipe UI Races (`S3-002` x `S3-004` x `S3-007` x `S1-005` x `S1-010` x `S4-008`)

- **Participating IDs:** `AUD-011`, `AUD-015`, `AUD-017`, `AUD-018`, `AUD-029`, `AUD-034`
- **Domains:** Async/Threading (`S3`) + Media/Parser (`S1`) + Quality (`S4`)
- **Mechanism:**
  1. During batch conversion, `btnConvert_Click` writes `_totalDurationSeconds` without `_progressLock` while `UpdateMediaInfoAsync` can still overwrite `_totalDurationSeconds` and `RefreshEncodersAsync` Stage 2 can still rebuild codec combos mid-conversion.
  2. Pressing Stop leaves in-flight `ffprobe` (`_formCts.Token`) running for up to 8s and leaves `chkShutdown` / `DragDrop` active.
  3. Finally, `ProgressParser` permits `Infinity` and queued `UpdateProgressUi` `BeginInvoke` callbacks fire during post-conversion message boxes, overwriting the final status label.
- **Compounded Risk:** Non-deterministic UI corruption, broken ETA/progress display, delayed Stop response, and unconfirmed shutdown if checked mid-run.

---

## Chain 5: Culture/Locale Sensitivity Across Core + Tests (`S1-006` x `S4-001` x `S4-002` x `S5-005` x `S5-006`)

- **Participating IDs:** `AUD-012`, `AUD-014`
- **Domains:** Math/Parsing (`S1`) + Localization (`S4`) + QA Portability (`S5`)
- **Mechanism:**
  1. `CommandBuilder` emits `Crf`/`qscale`/`qp`/`pass` using `CurrentCulture`, corrupting negative values to `U+2212` on `sv-SE`/`fi-FI`.
  2. `MediaInfoReader.FormatBitrate` uses `CurrentCulture` (`"4,2 Mb/s"` on `de-DE`/`sv-SE`), causing `MediaInfoReaderTests.Json_IsParsedIntoMediaInfo` to fail on non-English Windows systems.
  3. `BuiltInPresetsTests` uses culture-sensitive `double.Parse`, masked today only by integer `"25"`.
- **Compounded Risk:** Silent test suite failures and invalid FFmpeg CLI arguments on European/Arabic Windows locales.

---

## Chain 6: Incomplete Media-Input Profiling + Permissive `CompatibilityChecker` + Uncovered UI Paths (`S1-001` x `S1-004` x `S1-007` x `S5-009`)

- **Participating IDs:** `AUD-007`, `AUD-008`, `AUD-010`, `AUD-013`, `AUD-019`
- **Domains:** Media Domain (`S1`) + QA/UI Coverage (`S5`)
- **Mechanism:**
  1. `MainForm` probes `MediaInfo` before converting, yet discards `probe.VideoCodec` and permits audio-only/cover-art/still-image files to enter 2-pass target-size and GIF graphs (`Exit=-22`).
  2. `CompatibilityChecker` lets fatal `mov_text`, `webm` subtitle copy, `mpg`/`aac`/`wma`/`flv` audio/video errors, and `libx264` 10-bit profile mismatches run unwarned.
  3. `WinFormsClickThroughTests` silently passes if `ffmpeg.exe` is missing and never exercises 2-pass, Stop cancellation, batch overwrite, or Retry Failed.
- **Compounded Risk:** Users hit cryptic `-22` / `-733130664` FFmpeg crashes on everyday audio/GIF/subtitle workflows with zero preflight warning and zero automated UI regression detection.
