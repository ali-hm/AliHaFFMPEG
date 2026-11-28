# Technical Lessons & Recurring Pitfalls

Costly-to-rediscover behaviors and invariants verified directly in this repository.

## WinForms & UI Automation (`FlaUI.UIA3`)

- **Do not set `AccessibleName` on dynamic status `Label`s:** Setting `AccessibleName` on controls like `lblMediaInfo` overrides `Label.Text` in UIA `Name`, hiding live resolution/codec/duration values from screen readers and `FlaUI` tests. Use `AccessibleDescription` on dynamic labels and reserve `AccessibleName` for inputs and short-label buttons (`...`, `Del`).
- **Keyboard `&` mnemonics work cleanly with UIA:** WinForms buttons with `UseMnemonic = true` (e.g., `&Convert`) strip `&` when exposing UIA `Name` (`"Convert"`), enabling `Alt+<key>` shortcuts without breaking `FlaUI` selectors.
- **DPI & stacked layout scaling:** Keep `AutoScaleDimensions(7F, 15F)` consistently on Designer forms (`PresetNameForm` previously drifted to `(6F, 13F)`), scale programmatic vertical layout gaps by `DeviceDpi` (`AboutForm.StackAboutContent`), and re-size `lstQueue` columns proportionally on resize.
- **WinForms `Dock` + `TableLayoutPanel` over `TabPage` `Anchor`:** Use `Dock = DockStyle.Fill` with `TableLayoutPanel` rows/columns inside `TabPage`s instead of raw `Anchor` offsets (and avoid `Form.MaximumSize` so Maximize fills the screen); raw `Anchor` inside WinForms `TabPage` computes resize deltas against default `(200, 100)` if `Controls.Add` runs before `SuspendLayout`/`Size`/`PerformLayout`.
- **Initial log flush offset:** In `MainForm.RunFfmpegAsync`, leaving `txtLog.Text = "Running ffmpeg..."` while setting `_renderedLogLength = txtLog.TextLength` slices off the first 18 characters of the initial `ffmpeg` stderr flush in `UpdateLogUi`. Keep `_renderedLogLength = 0` at run start so the first flush replaces the banner intact.
- **Startup dialog & probe race conditions:** `MainForm_Load` must load `presets.json` and `settings.json` before `ShowAboutDialog()` (whose `Application.Exit()` triggers `FormClosing` and disposes `_formCts`). Keep `_encoderDetecting` separate from `converting` so Stage-1 encoder detection finishing mid-conversion does not drop pending GPU codecs before Stage-2 finishes.
- **Unsubscribe OS theme hooks:** Subscribe `SystemEvents.UserPreferenceChanged` in themed forms (`MainForm`, `AboutForm`, `PresetBrowserForm`) and unsubscribe in `Dispose(bool)` to avoid leaks.

## FFmpeg, FFprobe & Media Domain

- **Cover art (`attached_pic`) and still-image GIF pitfalls:** `0:v:0` matches embedded MP3/M4A/MP4 album art; use `-map 0:V:0` to select true video streams only. Still-image GIF conversions fail (`exit -22`) under `fps=10,palettegen`; detect `MediaInfo.IsStillImage` and emit `stats_mode=single` without `fps=10`.
- **`ExtraArgs` `-i` ordering and last-wins overwrite flags:** Extra `-i <path>` input arguments in `ExtraArgs` must be hoisted before `-map` and output codec flags (`CommandBuilder`). For overwrite flags, FFmpeg evaluates the final `-n`/`-y` token (unconditionally appending `-y` after `-n` crashes FFmpeg; check last-wins `-n` in both `ConfirmOverwrites` and `RunFfmpegAsync`).
- **Culture & numeric precision traps:** Under `sv-SE`/`de-DE`, unformatted numeric interpolation produces comma decimals or `U+2212` minus signs; always use `CultureInfo.InvariantCulture`. Clamp `ComputeTargetBitrate` in `double` before `(int)` conversion to prevent overflow, format trims with `0.######` (`>= 0.0001s` minimum span so `-t` never truncates to `0`), and guard `ProgressParser` against `"Infinity"` (`double.IsFinite`) and `out_time_ms` (which FFmpeg emits in microseconds).
- **Audio-copy 2-pass target-size limitation:** When `AudioCodec = "copy"` and MKV/WebM source streams omit `bit_rate`, `ComputeTargetBitrate` falls back to `128 kbps`, so lossless copied audio (DTS/FLAC) can overshoot `TargetSizeMb`.

## Windows OS, Networking & Release Scripts

- **`Path.IsPathRooted` is unsafe on Windows:** `Path.IsPathRooted` returns `true` for drive-relative (`C:foo`) and drive-root-relative (`\foo`) paths. Always use `Path.IsPathFullyQualified` (`FfmpegLocator` `PATH` filtering, `MainForm` destination validation).
- **`HttpClient` + `ResponseHeadersRead` streaming:** Never dispose a per-call `HttpClient`/`SocketsHttpHandler` inside a helper before the caller consumes `response.Content.ReadAsStreamAsync()`. Share one static `SocketsHttpHandler` (`AllowAutoRedirect = false`) and wrap per-request timeouts in linked `CancellationTokenSource` instances.
- **Windows batch (`.bat`) updater constraints:** `cmd.exe` defaults to OEM CP437, corrupting non-ASCII paths unless scripts emit UTF-8 without BOM and run `chcp 65001 > nul`. Always anchor `cmd.exe`, `powershell.exe`, `xcopy.exe`, `explorer.exe`, and `shutdown.exe` to Windows system directories, reject all 12 batch-unsafe characters in paths (`AppUpdater.UnsafeBatchChars`), and exit cleanly before relaunch on zip/copy errors.
- **`explorer.exe /select` quoting:** Explorer's non-standard CLI parser expects `/select,"<path>"` (`UseShellExecute = false`), not separate arguments.
- **Git `--` option terminator in PowerShell:** `git log ... -- $range` interprets `$range` as a pathspec and returns empty history; put revision ranges before `--` (`git -C $root log --format=%s --no-merges $range --`, verified in `scripts/Get-ReleaseNotes.ps1`).
