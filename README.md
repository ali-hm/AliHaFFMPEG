# AliHa FFMPEG

A dark-themed Windows GUI on top of **ffmpeg** for everyday media conversion: pick a file,
choose a preset from the live-filtered sidebar, fine-tune any video, audio, trim, or raw CLI
parameter, and watch real progress with ETA.

![Main workbench](docs/screenshots/general-tab.png)

## Features

- **Dark Studio split-pane workbench**: persistent preset sidebar on the left paired with queue actions, `File` / `Output` path strip, drag & drop queue, live media metadata, custom-styled modern controls, and a 6-tab parameter inspector (`General`, `Video`, `Audio`, `Subtitle`, `Advanced`, `Command & Log`)
- **Searchable preset sidebar**: 21 built-in one-click presets (including AV1 10-bit + Opus, HEVC 1080p, and Auto Optimal) with live search filtering, `Modified` indicator when tweaked, full preset browser modal, and saved custom presets
- **Queue & batch processing**: select a single file, use **Add Files**, or **drag & drop** files or folders onto any workbench area (drop a folder directly onto **Output** to set the output folder); parallel batch conversion workers (`Auto` workload-aware slots or explicit `1-4`, calibrated via empirical **Benchmark...**, with automatic GPU session-limit step-down), parallel `ffprobe` intake, live `Est. / Output` size estimates and compression ratios (`~4.8 MB (-52%, 2.1x)` before encoding, exact measured output after completion), **Smart Analyze** sample comparison (`Quick` XPSNR / `Balanced` / `Thorough` depths with 10-bit candidates and multi-threaded `libvmaf`, 3-file representative sampling for >5 files, per-file overrides or shared apply, **Clear Custom**), opt-in **Keep original if output is larger** staged bloat guard (`Kept original` status), opt-in direct-seek LPT **Chunking** (`Fast Keyframe`, `Scene-Cut`, and `Scene-Cut + Target Quality` across 60s+ software encodes with `scdet` and per-scene perceptual calibration), atomic `queue-state.json` restart recovery (`Restore` / `Discard`), per-file status (Pending / Converting / Done / Kept original / Failed / Canceled), Retry Failed, Clear, Remove Selected
- **Windows Explorer context menu**: opt in from **About** (**Add Explorer menu**) to add `"Convert with AliHa FFMPEG"` for folders and supported media files (per-user `HKCU` on Windows 10, plus top-level Windows 11 menu via a lightweight sparse package built alongside `AliHaFFMPEG.exe`, silent when Developer Mode is on or one UAC prompt otherwise with automatic classic fallback), forwarding selections into the running window without shifting settings out of `%APPDATA%`
- **Live media info & savings summary**: source resolution, codecs, frame rate, HDR/bit-depth/color-space detection, file size, duration, and bitrate via ffprobe, plus pre-encode size projections and post-conversion size, savings percentage, and compression ratio
- **Real progress**: percent, speed and ETA from a machine-readable progress pipe
- **Full parameter control**: video/audio codec (including H.266/VVC `libvvenc` and Windows Media Foundation `*_mf` fallback), quality mode (CRF `0-63` with codec sweet-spot hints, fixed bitrate with optional 2-pass, target file size MB, or **Auto Optimal (XPSNR/VMAF/SSIM)** perceptual search across Compact/Balanced/High targets), preset, tune, pixel format (10-bit HEVC/AV1 perceptual defaults including opt-in `Perceptual HEVC` and `AV1 Fast-Decode`), profile/level, scale with **Never upscale** guard, frame rate, container and **MP4 Layout** modes (`Web FastStart`, `Pre-reserved FastStart`, `Fragmented MP4`, `Local Standard`), output naming mode, subtitle handling (copy/mov_text/drop), trim start/end, automatic 10-bit HDR metadata preservation and SDR tone-mapping (`Auto tone-map HDR to SDR`), measured **2-pass loudness normalization (EBU R128)**, and opt-in **Background mode** low-heat scheduling
- **Advanced tab & quick flags**: raw extra FFmpeg arguments with one-click toggle chips (`+faststart`, `-an`, `-vn`, `-map 0`, `yadif`, `Light Denoise`, `AV1 Film Grain`, `Stereo (2ch)`) and live synchronized command preview
- **Zero-copy GPU pipeline, hardware detection & optional Rigaya Turbo GPU backends**: NVENC (multipass fullres, `GPU Quality` presets, split encode, spatial AQ, lookahead), QSV (`extbrc`, `look_ahead_depth`), AMF (`qvbr`, `preanalysis`), GPU deinterlacing (`GPU Deint`), Windows Media Foundation (`*_mf`), hardware decode/scale (`scale_cuda`/`scale_qsv`/`vpp_amf` with automatic CPU fallback and explicit `CPU decode only` override), optional Rigaya `NVEncC`/`QSVEncC`/`VCEEncC` backend routing (`Off` default / `Auto when installed` with hardware-gated verified GitHub download in **About** and automatic FFmpeg fallback), and `libvmaf`/`xpsnr`/`libplacebo`/`scdet_vulkan` filter detection at startup
- **Pre-encode compatibility & optimization hints**: catches codec/container mismatches plus target bloat, low video bitrate budgets, and 10-bit HDR to 8-bit loss before encoding starts
- **Corrupted media repair & missing-`moov` recovery**: dedicated **Repair...** workflow (and a non-blocking queue alert banner when intake probing flags damaged files) escalating non-destructively across Tier 1 lossless remux (`mkv`/`mp4`/`mov`), Tier 2 tolerant re-encode, Tier 3 stream salvage / raw Annex-B re-wrap, and pure-.NET reference-clip `mdat` H.264/HEVC + ADTS AAC carving for `moov`-less MP4/MOV recordings without modifying originals
- **Command & Log tab**: inspect and copy the exact ffmpeg command, view live output log, and open per-job log files
- **Self-updating & High Contrast support**: checks GitHub releases silently on startup, one-click download + install, optional ffmpeg build downloader, and automatic OS High Contrast adaptation
- **Options**: notify when done, shut down PC when done, open output folder

## Screenshots

| General (Default) | Video |
|---|---|
| ![General tab](docs/screenshots/general-tab.png) | ![Video tab](docs/screenshots/video-tab.png) |

| Audio | Subtitle |
|---|---|
| ![Audio tab](docs/screenshots/audio-tab.png) | ![Subtitle tab](docs/screenshots/subtitle-tab.png) |

| Advanced | Command & Log |
|---|---|
| ![Advanced tab](docs/screenshots/advanced-tab.png) | ![Command and Log tab](docs/screenshots/command-and-log.png) |

### Smart Batch Analysis & Corrupted Media Repair

| Smart Batch Analysis | Corrupted Media Repair |
|---|---|
| ![Smart Batch Analysis](docs/screenshots/smart-analysis.png) | ![Corrupted Media Repair](docs/screenshots/repair-media.png) |

> Screenshots were captured from a Release build on a 100% display-scaled
> Windows 11 machine. Your layout may differ slightly with display scaling.

## Quick start

1. Download the newest `AliHaFFMPEG-win-x64.zip` from the
   [releases page](https://github.com/ali-hm/AliHaFFMPEG/releases) and extract it anywhere.
2. On first run, if `ffmpeg.exe` is missing next to the app, accept the offer to
   download an official Windows build (~85 MB), or place your own
   `ffmpeg.exe` / `ffprobe.exe` beside `AliHaFFMPEG.exe`.
3. Pick a file (or drop in several), choose a preset, press **Convert**.

### Build from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/ali-hm/AliHaFFMPEG.git
cd AliHaFFMPEG
dotnet build AliHaFFMPEG.sln
dotnet test AliHaFFMPEG.Core.Tests
dotnet run --project AliHaFFMPEG
```

The solution contains four projects:

| Project | What it is |
|---|---|
| `AliHaFFMPEG` | WinForms UI (thin view over Core) |
| `AliHaFFMPEG.Core` | Command builder, presets, progress parser, media info, updaters (no UI) |
| `AliHaFFMPEG.Core.Tests` | 385 headless xUnit unit and integration tests for Core |
| `AliHaFFMPEG.UiTests` | 20 on-demand live WinForms UI Automation (`FlaUI.UIA3`) click-through tests |

### Make a release

Two modes. Pass an optional `-Version` (`X.Y.Z`) or omit it to let
`scripts/Get-NextVersion.ps1` auto-detect `Major`, `Minor`, or `Patch` from
Conventional Commits since the previous tag (or pass `-Bump Major|Minor|Patch`).
The script writes the version into the csproj, runs the tests, commits
`chore(release): release vX.Y.Z`, tags it and creates the GitHub Release.
They differ only in **who builds the zip**.

**Mode 1 (Local)** (zip built on this machine; needs [gh](https://cli.github.com)):

```powershell
pwsh ./scripts/release.ps1 -Mode Local                 # auto-detect version
pwsh ./scripts/release.ps1 -Mode Local -Bump Minor     # explicit bump
pwsh ./scripts/release.ps1 -Mode Local -Version 3.0.0  # explicit version
```

1. Refuses a dirty working tree.
2. Resolves the target version (auto-detected via Conventional Commits / changelog
   or explicit `-Version`/`-Bump`) and writes `<Version>X.Y.Z</Version>` into
   `AliHaFFMPEG/AliHaFFMPEG.csproj` (single source of truth for the app version).
3. Runs the tests so a red build can never be released.
4. Commits the bump as `chore(release): release vX.Y.Z` and creates the annotated tag `vX.Y.Z`.
5. Builds + zips `release/AliHaFFMPEG-win-x64.zip`, writes
   `release/SHA256SUMS.txt`, and writes `release/RELEASE_NOTES.md` from the
   commit subjects since the previous tag (`scripts/Get-ReleaseNotes.ps1`).
6. Pushes the branch, then creates the GitHub Release and uploads the local
   zip + checksums. `gh` creates the remote tag at the release commit. Because
   no tag-push event fires, CI does **not** build a second zip.

**Mode 2 (Remote)** (the GitHub workflow builds the zip):

```powershell
pwsh ./scripts/release.ps1 -Mode Remote
```

1-4. Same as Local.
5. Writes `release/RELEASE_NOTES.md` but does **not** build locally.
6. Pushes the branch **and the tag**. The tag push triggers the `release`
   workflow (`.github/workflows/release.yml`), which re-verifies the tag
   matches `<Version>`, builds, tests, zips and attaches the asset.
7. Creates the GitHub Release shell (without assets) if it does not already exist;
   once the workflow attaches the zip and checksums, CI updates the notes with the
   SHA256 digest. Without `gh` installed, the workflow creates the release itself.

**Dry runs** (nothing pushed or published):

```powershell
pwsh ./scripts/Get-NextVersion.ps1                                 # preview next version
pwsh ./scripts/release.ps1 -Mode Local -NoPush                     # full local zip
pwsh ./scripts/release.ps1 -Mode Local -NoPush -SkipBuild          # reuse publish\
pwsh ./scripts/release.ps1 -Mode Remote -NoPush                    # notes only
```

`-Yes` skips the interactive confirmation prompt on auto-detected releases;
`-NoCommit` / `-NoTag` stop before the matching step in either mode.

No duplicate releases: Local never triggers CI (no tag push), and Remote's
workflow is idempotent: it updates the assets + notes if the release already
exists. The in-app "Check for updates" picks the release up from there.

Notes for both paths: the release zip contains `AliHaFFMPEG.exe` (~45 MB, no .NET install required) plus small Windows 11 Explorer integration sidecars (`AppxManifest.xml`, `AliHaFFMPEG.msix`, and `Assets\StoreLogo.png`). ffmpeg is deliberately not bundled; see License below.

## How updates work

On startup the app quietly asks
`https://api.github.com/repos/ali-hm/AliHaFFMPEG/releases/latest` whether a
release is newer than the running version (`vX.Y.Z` tags, matching
`<Version>` in `AliHaFFMPEG.csproj`). If so, the About dialog can download the
`-win-x64.zip` asset and apply it without admin rights for a per-user install
(the updater script waits for the app to exit, copies files, restarts it).

You can point the app at a fork by setting `"UpdateRepository": "owner/repo"`
in `%APPDATA%\AliHaFFMPEG\settings.json`.

## License

- **AliHa FFMPEG itself is MIT licensed** (see [LICENSE](LICENSE)). Do whatever
  you like with it; a credit is appreciated but not required.
- **ffmpeg/ffprobe are GPL-licensed.** We never bundle ffmpeg in this repo or
  in releases; the app downloads an official build at first run. That keeps
  the MIT application and the GPL tools as clearly separate programs.
