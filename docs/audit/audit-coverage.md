# Audit Coverage Ledger

- **Baseline Revision:** `15885b83bc28a8669df40d1ecb23b071a6c0c068`
- **Total First-Party Inventory:** `68` files (`66` tracked in Git + `1` untracked audit protocol `docs/full-independent-software-audit.md` + `1` new test file `AliHaFFMPEG.Core.Tests/NetworkAndInstallRegressionTests.cs`; excludes generated `docs/audit/*` artifacts)

Status legend:
- **Reading:** `Not reviewed` | `Partially reviewed` | `Fully read` | `Excluded (justified)`
- **Static:** `Pending` | `Completed` | `Excluded (justified)`
- **Behavioral:** `Pending` | `Tested` | `Tested with limitations` | `Not applicable`
- **Remediation:** `Pending` | `Not needed` | `Fixed` | `Mitigated`
- **Re-verify:** `Pending` | `Completed` | `Not needed`

| # | Path | Role / Feature | Specialists | Reading | Static | Behavioral | Remediation | Re-verify | Scope / Exclusion Note |
|---|---|---|---|---|---|---|---|---|---|
| 1 | `AliHaFFMPEG.Core/CommandBuilder.cs` | FFmpeg CLI builder & 2-pass bitrate math | S1, S4 | Fully read | Completed | Tested | Fixed | Completed | `AUD-007`..`009`,`012`,`014`,`021`,`030`,`031`,`041`,`043`,`053`,`057` |
| 2 | `AliHaFFMPEG.Core/CompatibilityChecker.cs` | Codec/container/subtitle warning checks | S1, S4 | Fully read | Completed | Tested | Fixed | Completed | `AUD-006`,`013`,`030`,`041`,`044` |
| 3 | `AliHaFFMPEG.Core/BuiltInPresets.cs` | 18 built-in presets & summaries | S1, S4 | Fully read | Completed | Tested | Fixed | Completed | `AUD-047`,`054` |
| 4 | `AliHaFFMPEG.Core/ContainerCatalog.cs` | Output containers & input extension allowlist | S1, S4 | Fully read | Completed | Tested | Not needed | Completed | Included |
| 5 | `AliHaFFMPEG.Core/EncoderCatalog.cs` | Encoder descriptions, detect & GPU probe | S1, S4 | Fully read | Completed | Tested with limitations | Fixed | Completed | No local GPU hardware probe; `AUD-010`,`032`,`041` |
| 6 | `AliHaFFMPEG.Core/ConversionSettings.cs` | Core conversion DTO & `QualityMode` enum | S1, S4 | Fully read | Completed | Tested | Not needed | Completed | Included |
| 7 | `AliHaFFMPEG.Core/MyPreset.cs` | JSON-serialized preset DTO | S1, S4 | Fully read | Completed | Tested | Not needed | Completed | Included |
| 8 | `AliHaFFMPEG.Core/MediaInfoReader.cs` | `ffprobe` invocation & JSON parser | S1, S2, S4 | Fully read | Completed | Tested | Fixed | Completed | `AUD-007`,`014`,`021`,`041`,`045` |
| 9 | `AliHaFFMPEG.Core/ProgressParser.cs` | `-progress pipe:1` line parser | S1, S4 | Fully read | Completed | Tested | Fixed | Completed | `AUD-011`,`032`,`045` |
| 10 | `AliHaFFMPEG.Core/TimeParser.cs` | Trim time parser & duration formatter | S1, S4 | Fully read | Completed | Tested | Fixed | Completed | `AUD-012`,`045` |
| 11 | `AliHaFFMPEG.Core/FfmpegArgValidator.cs` | Input/flag/ExtraArgs/bitrate validation | S2, S1, S4 | Fully read | Completed | Tested | Fixed | Completed | High-risk; `AUD-006`,`026`,`031`,`032` |
| 12 | `AliHaFFMPEG.Core/FfmpegLocator.cs` | Tool path discovery (app dir + PATH) | S2, S1, S4 | Fully read | Completed | Tested | Fixed | Completed | `AUD-023` |
| 13 | `AliHaFFMPEG.Core/ProcessRunner.cs` | Async process runner & cancellation | S2, S3, S4 | Fully read | Completed | Tested | Fixed | Completed | High-risk; `AUD-017`,`022`,`041` |
| 14 | `AliHaFFMPEG.Core/UpdateChecker.cs` | GitHub release check & version comparison | S2, S4 | Fully read | Completed | Tested with limitations | Fixed | Completed | Mocked HTTP (`StubHttpHandler`); `AUD-020`,`025`,`041` |
| 15 | `AliHaFFMPEG.Core/Downloader.cs` | Safe HTTPS downloads & FFmpeg archive install | S2, S4 | Fully read | Completed | Tested with limitations | Fixed | Completed | Mocked HTTP + live `InstallFromArchive` rollback; `AUD-003`,`020`,`032`,`033`,`041`,`053` |
| 16 | `AliHaFFMPEG.Core/AppUpdater.cs` | SHA256 verify & Windows batch self-updater | S2, S4 | Fully read | Completed | Tested with limitations | Fixed | Completed | Live `cmd.exe /c` bad-zip abort + mocked HTTP; `AUD-003`..`005`,`020` |
| 17 | `AliHaFFMPEG.Core/AliHaFFMPEG.Core.csproj` | Core project manifest | S4 | Fully read | Completed | Tested | Fixed | Completed | `AUD-042` (`InternalsVisibleTo` / analyzer clean) |
| 18 | `AliHaFFMPEG/Program.cs` | App entry point & global config | S3, S4 | Fully read | Completed | Tested | Fixed | Completed | `AUD-050`,`054` |
| 19 | `AliHaFFMPEG/AppIcon.cs` | Embedded icon loader | S3, S4 | Fully read | Completed | Tested | Not needed | Completed | Included |
| 20 | `AliHaFFMPEG/ConversionItem.cs` | Queue item model & status enum | S3, S4 | Fully read | Completed | Tested | Fixed | Completed | `AUD-007`,`008` |
| 21 | `AliHaFFMPEG/MainForm.cs` | Main WinForms controller, queue, ffmpeg runner, persistence | S3, S2, S4 | Fully read | Completed | Tested with limitations | Fixed | Completed | Live UIA3 covers core/cancel/2-pass/persist; shutdown/UNC/HC verified by inspection; `AUD-001`..`046` |
| 22 | `AliHaFFMPEG/MainForm.Designer.cs` | MainForm layout, TabIndex, AccessibleName | S3 | Fully read | Completed | Tested | Fixed | Completed | `AUD-040`,`051`,`052` |
| 23 | `AliHaFFMPEG/MainForm.resx` | MainForm WinForms resource metadata | S3 | Fully read | Completed | Tested | Not needed | Completed | XML resource metadata checked |
| 24 | `AliHaFFMPEG/AboutForm.cs` | About, update download, ffmpeg installer | S3, S2, S4 | Fully read | Completed | Tested with limitations | Fixed | Completed | UIA3 modal open/close/links tested; live install UI tested via Core; `AUD-001`,`005`,`038`,`049`,`051`,`053` |
| 25 | `AliHaFFMPEG/AboutForm.Designer.cs` | AboutForm layout, links, accessibility | S3 | Fully read | Completed | Tested | Fixed | Completed | `AUD-040`,`051` |
| 26 | `AliHaFFMPEG/PresetBrowserForm.cs` | Preset browser modal logic | S3, S4 | Fully read | Completed | Tested | Fixed | Completed | `AUD-040`,`052` |
| 27 | `AliHaFFMPEG/PresetBrowserForm.Designer.cs` | Preset browser layout & a11y | S3 | Fully read | Completed | Tested | Fixed | Completed | `AUD-052` |
| 28 | `AliHaFFMPEG/PresetNameForm.cs` | Save preset name dialog logic | S3, S4 | Fully read | Completed | Tested | Fixed | Completed | `AUD-039` |
| 29 | `AliHaFFMPEG/PresetNameForm.Designer.cs` | Save preset name dialog layout & a11y | S3 | Fully read | Completed | Tested | Fixed | Completed | `AUD-039` |
| 30 | `AliHaFFMPEG/PresetNameForm.resx` | PresetNameForm WinForms resource metadata | S3 | Fully read | Completed | Tested | Not needed | Completed | XML resource metadata checked |
| 31 | `AliHaFFMPEG/AliHaFFMPEG.csproj` | WinForms app project & `<Version>` | S3, S4 | Fully read | Completed | Tested | Not needed | Completed | `AUD-042` assessed |
| 32 | `AliHaFFMPEG/AliHaFFMPEG.csproj.user` | IDE user hint metadata | S4 | Fully read | Completed | Not applicable | Mitigated | Completed | `AUD-042` (`.gitignore` updated; tracked removal left to user) |
| 33 | `AliHaFFMPEG/publish commands.txt` | Developer publish/release notes | S2, S4 | Fully read | Completed | Tested | Fixed | Completed | `AUD-042` (inline UTF-8 BOM removed + `/p:DebugType=none`) |
| 34 | `AliHaFFMPEG/app.ico` | Application icon binary | S3 | Excluded (justified) | Excluded (justified) | Tested | Not needed | Not needed | Binary ICO asset; embedded load checked via `AppIcon.cs` |
| 35 | `AliHaFFMPEG.Core.Tests/AliHaFFMPEG.Core.Tests.csproj` | Unit test project manifest | S5, S4 | Fully read | Completed | Tested | Not needed | Completed | Included |
| 36 | `AliHaFFMPEG.Core.Tests/AppUpdaterScriptTests.cs` | Updater script & path validation tests | S5, S2 | Fully read | Completed | Tested | Fixed | Completed | Expanded for `AUD-005`,`019` |
| 37 | `AliHaFFMPEG.Core.Tests/AppVersionTests.cs` | Version display & compiled DLL checks | S5 | Fully read | Completed | Tested | Fixed | Completed | `AUD-042` (`S5-013`) |
| 38 | `AliHaFFMPEG.Core.Tests/BuiltInPresetsTests.cs` | Built-in presets validation tests | S5, S1 | Fully read | Completed | Tested | Fixed | Completed | `AUD-014`,`042` (`S5-014`) |
| 39 | `AliHaFFMPEG.Core.Tests/CatalogTests.cs` | Encoder/container catalog tests | S5, S1 | Fully read | Completed | Tested | Not needed | Completed | Included |
| 40 | `AliHaFFMPEG.Core.Tests/CommandBuilderTests.cs` | CommandBuilder tests | S5, S1 | Fully read | Completed | Tested | Not needed | Completed | Included |
| 41 | `AliHaFFMPEG.Core.Tests/CompatibilityAndUpdateTests.cs` | Compatibility & UpdateChecker tests | S5, S1, S2 | Fully read | Completed | Tested | Fixed | Completed | Expanded for `AUD-013`,`019`,`025` |
| 42 | `AliHaFFMPEG.Core.Tests/FfmpegManagerTests.cs` | Archive install & zip-slip/bomb tests | S5, S2 | Fully read | Completed | Tested | Not needed | Completed | Included |
| 43 | `AliHaFFMPEG.Core.Tests/MoreCommandBuilderTests.cs` | Target-size/2-pass/GIF/ExtraArgs/locale tests | S5, S1 | Fully read | Completed | Tested | Fixed | Completed | Expanded for `AUD-008`..`014` |
| 44 | `AliHaFFMPEG.Core.Tests/ParserTests.cs` | TimeParser/ProgressParser/MediaInfo tests | S5, S1 | Fully read | Completed | Tested | Fixed | Completed | Expanded for `AUD-011`,`014`,`019`,`045` |
| 45 | `AliHaFFMPEG.Core.Tests/SecurityValidatorTests.cs` | Arg validator & injection tests | S5, S2 | Fully read | Completed | Tested | Not needed | Completed | Included |
| 46 | `AliHaFFMPEG.Core.Tests/NetworkAndInstallRegressionTests.cs` | HTTP redirects, SHA256 fail-closed, zip-slip DLLs, locator, ProcessRunner | S5, S2 | Fully read | Completed | Tested | Fixed | Completed | Added in Phase D (`AUD-019`) |
| 47 | `AliHaFFMPEG.UiTests/AliHaFFMPEG.UiTests.csproj` | FlaUI UI test project manifest | S5, S4 | Fully read | Completed | Tested | Not needed | Completed | Included |
| 48 | `AliHaFFMPEG.UiTests/WinFormsClickThroughTests.cs` | Live FlaUI UIA3 click-through tests | S5, S3 | Fully read | Completed | Tested | Fixed | Completed | Expanded (`5/5` pass, fails if `ffmpeg.exe` missing; `AUD-019`) |
| 49 | `.github/workflows/build-and-test.yml` | CI build and test workflow | S2, S4 | Fully read | Completed | Tested with limitations | Fixed | Completed | `AUD-048` (static review only; no push) |
| 50 | `.github/workflows/release.yml` | CI tag release & asset publish workflow | S2, S4 | Fully read | Completed | Tested with limitations | Fixed | Completed | `AUD-002`,`048` (static review only; no push) |
| 51 | `scripts/Get-ReleaseNotes.ps1` | Changelog generator from git subjects | S2, S4 | Fully read | Completed | Tested | Fixed | Completed | Verified live against git history (`AUD-048`) |
| 52 | `scripts/capture-screenshots.ps1` | Screenshot automation helper | S2, S4 | Fully read | Completed | Not applicable | Not needed | Completed | Included |
| 53 | `scripts/release.ps1` | Local/Remote release orchestrator | S2, S4 | Fully read | Completed | Tested with limitations | Fixed | Completed | `AUD-048` (static review; `-SkipBuild` version check added) |
| 54 | `AliHaFFMPEG.sln` | Visual Studio solution definition | S4 | Fully read | Completed | Tested | Not needed | Completed | Included |
| 55 | `AliHaFFMPEG.sln.DotSettings.user` | Rider/ReSharper solution settings | S4 | Fully read | Completed | Not applicable | Mitigated | Completed | `AUD-042` (`.gitignore` updated; tracked removal left to user) |
| 56 | `.gitignore` | Git ignore rules | S4 | Fully read | Completed | Not applicable | Fixed | Completed | `AUD-042` (`*.user`, `*.DotSettings.user`) |
| 57 | `.vscode/launch.json` | VS Code debug configuration | S4 | Fully read | Completed | Not applicable | Not needed | Completed | `AUD-058` |
| 58 | `.vscode/tasks.json` | VS Code build/test tasks | S4 | Fully read | Completed | Not applicable | Not needed | Completed | Included |
| 59 | `AGENTS.md` | Repository agent & antislop instructions | S3, S4 | Fully read | Completed | Not applicable | Not needed | Completed | Included |
| 60 | `DESIGN.md` | Visual design direction & palette spec | S3, S4 | Fully read | Completed | Not applicable | Not needed | Completed | Included |
| 61 | `README.md` | User & build/release documentation | S1, S4 | Fully read | Completed | Not applicable | Fixed | Completed | `AUD-042`,`055` |
| 62 | `LICENSE` | MIT License text | S4 | Fully read | Completed | Not applicable | Not needed | Completed | Included |
| 63 | `anti-slop/audit-001-2026-11-27.md` | Prior antislop audit ledger | S4 | Fully read | Completed | Not applicable | Not needed | Completed | Historical audit ledger |
| 64 | `anti-slop/report-001-2026-11-27.md` | Prior antislop follow-up report | S4 | Fully read | Completed | Not applicable | Not needed | Completed | Historical audit report |
| 65 | `docs/screenshots/files-and-queue.png` | README screenshot | S4 | Excluded (justified) | Excluded (justified) | Not applicable | Not needed | Not needed | Binary PNG image |
| 66 | `docs/screenshots/settings.png` | README screenshot | S4 | Excluded (justified) | Excluded (justified) | Not applicable | Not needed | Not needed | Binary PNG image |
| 67 | `docs/screenshots/command-and-log.png` | README screenshot | S4 | Excluded (justified) | Excluded (justified) | Not applicable | Not needed | Not needed | Binary PNG image |
| 68 | `docs/full-independent-software-audit.md` | Governing audit protocol | Lead | Fully read | Completed | Not applicable | Not needed | Not applicable | Governing protocol |
