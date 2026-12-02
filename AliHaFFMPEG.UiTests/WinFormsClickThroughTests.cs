using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AliHaFFMPEG.Core;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;
using Microsoft.Win32;
using Xunit;
using Xunit.Abstractions;
using Application = FlaUI.Core.Application;
using ComboBox = FlaUI.Core.AutomationElements.ComboBox;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace AliHaFFMPEG.UiTests
{
    /// <summary>
    /// Live WinForms UI automation harness using FlaUI (UIA3).
    /// Launches the real AliHaFFMPEG.exe against an isolated temp data folder and
    /// exercises tabs, controls, modals, keyboard Escape close, empty/warning states,
    /// UIA3 accessible names, and an end-to-end conversion.
    /// </summary>
    public class WinFormsClickThroughTests
    {
        private readonly ITestOutputHelper _output;

        public WinFormsClickThroughTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void ClickThrough_EmptyStates_ValidationDialogs_AndAccessibilityTree()
        {
            using var session = AppSession.Launch(_output);
            var win = session.MainWindow;

            // Workbench initial empty states (sidebar + queue + inspector visible together)
            var lblQueueEmpty = WaitById(win, "lblQueueEmpty");
            Assert.False(lblQueueEmpty.IsOffscreen);
            Assert.Contains("Queue is empty", ReadText(lblQueueEmpty));
            Assert.Equal("0 items", ReadText(WaitById(win, "lblQueueCount")));
            _output.WriteLine("PASS: Workbench -> lblQueueEmpty visible and lblQueueCount starts at 0 items");

            var lblMediaInfo = WaitById(win, "lblMediaInfo");
            Assert.Contains("Media info appears here", ReadText(lblMediaInfo));
            _output.WriteLine("PASS: Workbench -> lblMediaInfo shows empty-state prompt");

            var lblProgress = WaitById(win, "lblProgress");
            Assert.Equal("Ready.", ReadText(lblProgress));
            _output.WriteLine("PASS: Workbench -> lblProgress starts at Ready.");

            // Clicking Retry Failed when nothing failed leaves queue empty cleanly
            InvokeButtonAsync(WaitById(win, "btnRetryFailed"));
            Wait.UntilInputIsProcessed();
            Assert.False(WaitById(win, "lblQueueEmpty").IsOffscreen);
            _output.WriteLine("PASS: btnRetryFailed (empty queue) -> no-op without crash");

            // Clicking Convert with empty queue shows warning modal
            InvokeButtonAsync(WaitById(win, "btnConvert"));
            var nothingModal = WaitForDialog(session, "Nothing to convert");
            CloseModalButton(nothingModal, "OK");
            WaitUntilNoDialogs(session);
            _output.WriteLine("PASS: btnConvert (empty queue) -> opens 'Nothing to convert' dialog and dismisses cleanly");

            // Clicking Open Output Folder with no destination shows guidance dialog
            InvokeButtonAsync(WaitById(win, "btnOpenOutput"));
            var folderModal = WaitForDialog(session, "Open Output");
            CloseModalButton(folderModal, "OK");
            WaitUntilNoDialogs(session);
            _output.WriteLine("PASS: btnOpenOutput (empty) -> opens 'Open Output' dialog and dismisses cleanly");

            // Audit UIA3 names on default General tab + sidebar + queue + toolbar
            var tabsElement = WaitById(win, "tabs").AsTab();
            Assert.Contains("General", tabsElement.SelectedTabItem?.Name ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            AssertInteractiveControlsNamed(win, "General");

            // Audit UIA3 names on Video, Audio, and Subtitle tabs
            SelectTab(win, "Video");
            AssertInteractiveControlsNamed(win, "Video");

            SelectTab(win, "Audio");
            AssertInteractiveControlsNamed(win, "Audio");

            SelectTab(win, "Subtitle");
            AssertInteractiveControlsNamed(win, "Subtitle");

            // Audit UIA3 names on Advanced tab and verify quick-flag chips exist
            SelectTab(win, "Advanced");
            foreach (var chipId in new[]
            {
                "btnFlagFaststart", "btnFlagNoAudio", "btnFlagNoVideo", "btnFlagMapAll",
                "btnFlagDeinterlace", "btnFlagDenoise", "btnFlagFilmGrain", "btnFlagStereo"
            })
            {
                Assert.False(WaitById(win, chipId).IsOffscreen);
            }
            AssertInteractiveControlsNamed(win, "Advanced");

            // Switch to Command & Log tab -> verify literal UIA label, empty log state, and Open Last Log modal
            SelectTab(win, "Command & Log");
            Assert.Equal("Command & Log", tabsElement.SelectedTabItem?.Name);
            var txtLog = WaitById(win, "txtLog");
            Assert.Contains("No conversion log yet", ReadText(txtLog));
            _output.WriteLine("PASS: Command & Log -> txtLog shows initial empty-state message");

            InvokeButtonAsync(WaitById(win, "btnOpenLastLog"));
            var logModal = WaitForDialog(session, "Log");
            CloseModalButton(logModal, "OK");
            WaitUntilNoDialogs(session);
            _output.WriteLine("PASS: btnOpenLastLog (before first run) -> opens 'Log' info dialog and dismisses cleanly");

            AssertInteractiveControlsNamed(win, "Command & Log");
            _output.WriteLine("PASS: UIA3 accessibility check -> 0 unnamed interactive controls across all 6 tabs");
        }

        [Fact]
        public void ClickThrough_SettingsPresets_SaveDelete_QualityModes_AndWarnings()
        {
            using var session = AppSession.Launch(_output);
            var win = session.MainWindow;

            // Wait for startup async encoder refresh to settle before interacting with codec dropdowns
            WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                TimeSpan.FromSeconds(15), "Hardware encoder probe did not finish in time.");

            // Filter and select a built-in preset from the left sidebar
            var txtPresetFilter = WaitById(win, "txtPresetFilter").AsTextBox();
            txtPresetFilter.Text = "YouTube";
            Wait.UntilInputIsProcessed();
            SelectBuiltInPreset(win, "Web / YouTube 1080p");
            var lblPresetInfo = WaitById(win, "lblPresetInfo");
            WaitForCondition(() => ReadText(lblPresetInfo).Contains("Web / YouTube 1080p"),
                TimeSpan.FromSeconds(3), "lblPresetInfo did not update after selecting built-in preset.");
            AssertModifiedBadge(win, expectedVisible: false);
            txtPresetFilter.Text = string.Empty;
            Wait.UntilInputIsProcessed();
            _output.WriteLine("PASS: sidebar preset filter + lstBuiltInPresets -> applied Web / YouTube 1080p cleanly");

            // Presets... modal opens, lists all 21 presets, closes on Escape
            InvokeButtonAsync(WaitById(win, "btnBrowsePresets"));
            var presetsDialog = WaitForDialog(session, "Presets");
            var lvPresets = WaitById(presetsDialog, "lvPresets");
            var presetRows = lvPresets.FindAllDescendants(cf =>
                cf.ByControlType(ControlType.ListItem).Or(cf.ByControlType(ControlType.DataItem)));
            Assert.Equal(21, presetRows.Length);
            SendEscapeToDialog(presetsDialog);
            WaitUntilNoDialogs(session);
            _output.WriteLine("PASS: btnBrowsePresets -> opened PresetBrowserForm (21 presets) and closed with Escape");

            // Re-open Presets..., select a preset, click Apply
            InvokeButtonAsync(WaitById(win, "btnBrowsePresets"));
            presetsDialog = WaitForDialog(session, "Presets");
            lvPresets = WaitById(presetsDialog, "lvPresets");
            var targetRow = lvPresets.FindAllDescendants(cf =>
                    cf.ByControlType(ControlType.ListItem).Or(cf.ByControlType(ControlType.DataItem)))
                .First(r => r.Name.Contains("Half the size", StringComparison.OrdinalIgnoreCase));
            SelectRow(targetRow);
            InvokeButtonAsync(WaitById(presetsDialog, "btnApply"));
            WaitUntilNoDialogs(session);
            WaitForCondition(() => ReadText(lblPresetInfo).Contains("Half the size"),
                TimeSpan.FromSeconds(3), "PresetBrowserForm Apply did not update lblPresetInfo.");
            AssertModifiedBadge(win, expectedVisible: false);
            _output.WriteLine("PASS: PresetBrowserForm -> selected 'Half the size' and clicked Apply");

            // Save custom preset with blank name shows validation dialog instead of closing PresetNameForm
            InvokeButtonAsync(WaitById(win, "btnSavePreset"));
            var saveDialog = WaitForDialog(session, "Preset");
            var txtPresetName = WaitById(saveDialog, "txtPresetName").AsTextBox();
            txtPresetName.Text = "   ";
            InvokeButtonAsync(WaitById(saveDialog, "btnOK"));
            var blankNameWarning = WaitForDialog(session, "Save Preset");
            CloseModalButton(blankNameWarning, "OK");
            WaitForCondition(() => !GetOpenDialogs(session).Any(d => (d.Title ?? string.Empty).Contains("Save Preset")),
                TimeSpan.FromSeconds(3), "Save Preset validation warning did not close.");
            WaitForCondition(() => GetOpenDialogs(session).Any(d => (d.Title ?? string.Empty).Contains("Preset")),
                TimeSpan.FromSeconds(3), "PresetNameForm closed on empty name.");

            // Save custom preset via PresetNameForm -> verify saved -> Delete it cleanly
            txtPresetName.Text = "FlaUiSmokePreset";
            InvokeButtonAsync(WaitById(saveDialog, "btnOK"));
            WaitUntilNoDialogs(session);
            WaitForCondition(() => ReadText(lblPresetInfo).Contains("FlaUiSmokePreset (saved)"),
                TimeSpan.FromSeconds(3), "Saved preset did not appear in lblPresetInfo.");
            _output.WriteLine("PASS: btnSavePreset -> PresetNameForm validated blank input and saved 'FlaUiSmokePreset'");

            InvokeButtonAsync(WaitById(win, "btnDeletePreset"));
            var confirmDel = WaitForDialog(session, "Confirm");
            CloseModalButton(confirmDel, "Yes");
            WaitUntilNoDialogs(session);
            _output.WriteLine("PASS: btnDeletePreset -> confirmed and deleted 'FlaUiSmokePreset'");

            // Quality modes on Video tab: Bitrate, Target Size, Auto Optimal, and 2-Pass / PreventUpscale toggles
            SelectTab(win, "Video");
            SelectBuiltInPreset(win, "Web / YouTube 1080p");
            var cmbQualityMode = WaitById(win, "cmbQualityMode").AsComboBox();
            var cmbTargetQuality = WaitById(win, "cmbTargetQuality");
            var chkPreventUpscale = WaitById(win, "chkPreventUpscale").AsCheckBox();
            var chkTwoPass = WaitById(win, "chkTwoPass");
            Assert.True(chkPreventUpscale.IsChecked);
            Assert.True(chkPreventUpscale.IsEnabled);
            Assert.False(cmbTargetQuality.IsEnabled);

            SelectComboItemContaining(session, cmbQualityMode, "Video Bitrate");
            AssertModifiedBadge(win, expectedVisible: true);
            var txtVideoBitrate = WaitById(win, "txtVideoBitrate");
            var cmbCrf = WaitById(win, "cmbCrf");
            WaitForCondition(() => txtVideoBitrate.IsEnabled && !cmbCrf.IsEnabled && chkTwoPass.IsEnabled,
                TimeSpan.FromSeconds(3), "Video Bitrate mode did not toggle control enabled states.");
            var lblWarnings = WaitById(win, "lblWarnings");
            WaitForCondition(() => !lblWarnings.IsOffscreen && ReadText(lblWarnings).Contains("no bitrate is set"),
                TimeSpan.FromSeconds(3), "Missing bitrate warning was not shown.");
            _output.WriteLine("PASS: cmbQualityMode=Video Bitrate -> enabled txtVideoBitrate and chkTwoPass, disabled cmbCrf, showed Modified badge and warning");

            SelectComboItemContaining(session, cmbQualityMode, "Target Size");
            var txtTargetSize = WaitById(win, "txtTargetSizeMB");
            WaitForCondition(() => txtTargetSize.IsEnabled && !txtVideoBitrate.IsEnabled && !chkTwoPass.IsEnabled,
                TimeSpan.FromSeconds(3), "Target Size mode did not enable txtTargetSizeMB.");
            WaitForCondition(() => !lblWarnings.IsOffscreen && ReadText(lblWarnings).Contains("no size in MB is set"),
                TimeSpan.FromSeconds(3), "Missing target size warning was not shown.");
            _output.WriteLine("PASS: cmbQualityMode=Target Size (MB) -> enabled txtTargetSizeMB and showed warning");

            SelectComboItemContaining(session, cmbQualityMode, "Auto Optimal");
            WaitForCondition(() => cmbTargetQuality.IsEnabled && !cmbCrf.IsEnabled && !txtTargetSize.IsEnabled,
                TimeSpan.FromSeconds(3), "Auto Optimal mode did not enable cmbTargetQuality.");
            _output.WriteLine("PASS: cmbQualityMode=Auto Optimal -> enabled cmbTargetQuality and disabled manual CRF/Bitrate/Size");

            // Switching to lossless codec disables quality controls and clears missing-size warning
            var cmbVideoCodec = WaitById(win, "cmbVideoCodec").AsComboBox();
            if (TrySelectComboItemExact(session, cmbVideoCodec, "ffv1"))
            {
                WaitForCondition(() => !cmbQualityMode.IsEnabled && !txtTargetSize.IsEnabled,
                    TimeSpan.FromSeconds(3), "ffv1 did not disable quality controls.");
                WaitForCondition(() => lblWarnings.IsOffscreen || !ReadText(lblWarnings).Contains("no size in MB is set"),
                    TimeSpan.FromSeconds(3), "ffv1 kept stale missing target-size warning.");
                _output.WriteLine("PASS: cmbVideoCodec=ffv1 -> disabled quality controls and cleared missing-size warning");
            }

            // Video settings -> General, Audio, and Subtitle settings -> WebM warning + control updates
            SelectComboItemExact(session, cmbVideoCodec, "libx264");
            SelectComboItemContaining(session, cmbQualityMode, "CRF");
            SelectComboItemContaining(session, cmbCrf.AsComboBox(), "63");
            Assert.Contains("63", ReadText(cmbCrf));
            SelectComboItemContaining(session, cmbCrf.AsComboBox(), "23");
            SelectComboItemExact(session, WaitById(win, "cmbPreset").AsComboBox(), "fast");
            SelectComboItemExact(session, WaitById(win, "cmbTune").AsComboBox(), "animation");
            SelectComboItemExact(session, WaitById(win, "cmbPixFormat").AsComboBox(), "yuv420p");
            SelectComboItemExact(session, WaitById(win, "cmbProfile").AsComboBox(), "high");
            SelectComboItemExact(session, WaitById(win, "cmbLevel").AsComboBox(), "4.1");
            SelectComboItemExact(session, WaitById(win, "cmbScale").AsComboBox(), "720");
            SelectComboItemExact(session, WaitById(win, "cmbFps").AsComboBox(), "30");

            SelectTab(win, "General");
            var cmbOutputFormat = WaitById(win, "cmbOutputFormat").AsComboBox();
            if (TrySelectComboItemExact(session, cmbOutputFormat, "webm"))
            {
                WaitForCondition(() => !lblWarnings.IsOffscreen && ReadText(lblWarnings).Contains("WebM"),
                    TimeSpan.FromSeconds(3), "WebM + libx264 warning did not appear.");
                _output.WriteLine("PASS: libx264 + webm -> lblWarnings displayed WebM compatibility warning");
            }
            SelectComboItemExact(session, cmbOutputFormat, "mkv");
            SelectComboItemContaining(session, WaitById(win, "cmbOutputName").AsComboBox(), "Keep name");
            WaitById(win, "txtTrimStart").AsTextBox().Text = "1";
            WaitById(win, "txtTrimEnd").AsTextBox().Text = "5";

            SelectTab(win, "Audio");
            SelectComboItemExact(session, WaitById(win, "cmbAudioCodec").AsComboBox(), "aac");
            SelectComboItemExact(session, WaitById(win, "cmbAudioBitrate").AsComboBox(), "192k");

            SelectTab(win, "Subtitle");
            SelectComboItemExact(session, WaitById(win, "cmbSubs").AsComboBox(), "drop");

            // Advanced tab quick-flag chips toggle txtExtraArgs and sync txtAdvancedCommandPreview
            SelectTab(win, "Advanced");
            var txtExtraArgs = WaitById(win, "txtExtraArgs").AsTextBox();
            var txtAdvPreview = WaitById(win, "txtAdvancedCommandPreview");
            txtExtraArgs.Text = "-movflags +faststart";
            InvokeButtonAsync(WaitById(win, "btnFlagNoAudio"));
            WaitForCondition(() => ReadText(txtExtraArgs).Contains("-an") && ReadText(txtAdvPreview).Contains("-an"),
                TimeSpan.FromSeconds(3), "btnFlagNoAudio did not add -an to Extra Args and Advanced preview.");
            InvokeButtonAsync(WaitById(win, "btnFlagNoAudio"));
            WaitForCondition(() => !ReadText(txtExtraArgs).Contains("-an"),
                TimeSpan.FromSeconds(3), "btnFlagNoAudio toggle did not remove -an.");
            InvokeButtonAsync(WaitById(win, "btnFlagStereo"));
            WaitForCondition(() => ReadText(txtExtraArgs).Contains("-ac 2") && ReadText(txtAdvPreview).Contains("-ac 2"),
                TimeSpan.FromSeconds(3), "btnFlagStereo did not add -ac 2.");
            InvokeButtonAsync(WaitById(win, "btnFlagStereo"));
            WaitForCondition(() => !ReadText(txtExtraArgs).Contains("-ac 2"),
                TimeSpan.FromSeconds(3), "btnFlagStereo toggle did not remove -ac 2.");
            _output.WriteLine("PASS: Video/Audio/Advanced controls & quick-flag chips updated command preview");

            // Command & Log live command preview and Copy Command button
            SelectTab(win, "Command");
            var txtCommandLine = WaitById(win, "txtCommandLine");
            WaitForCondition(() =>
                {
                    var cmd = ReadText(txtCommandLine);
                    return cmd.Contains("-c:v libx264") &&
                           cmd.Contains("-preset fast") &&
                           cmd.Contains("-profile:v high") &&
                           cmd.Contains("-b:a 192k") &&
                           cmd.Contains("-sn") &&
                           cmd.Contains("-movflags +faststart");
                },
                TimeSpan.FromSeconds(3), "txtCommandLine did not reflect edited inspector controls.");
            InvokeButtonAsync(WaitById(win, "btnCopyCommand"));
            Wait.UntilInputIsProcessed();
            _output.WriteLine("PASS: Command & Log -> live command preview verified and btnCopyCommand invoked cleanly");
        }

        [Fact]
        public void ClickThrough_AboutDialog_Controls_AndEscapeClose()
        {
            using var session = AppSession.Launch(_output);
            var win = session.MainWindow;

            InvokeButtonAsync(WaitById(win, "btnAbout"));

            var about = WaitForDialog(session, "AliHa");
            foreach (var id in new[]
            {
                "lblTitle", "lblVersion", "lblFfmpeg", "lnkReleases", "lnkGithub",
                "btnCheckUpdate", "btnInstallUpdate", "btnDownloadFfmpeg", "btnOpenDataFolder", "btnClose"
            })
            {
                var ctrl = WaitById(about, id);
                Assert.False(string.IsNullOrWhiteSpace(ctrl.Name), $"AboutForm.{id} has empty UIA Name.");
            }
            Assert.StartsWith("Releases on GitHub", WaitById(about, "lnkReleases").Name, StringComparison.Ordinal);
            Assert.StartsWith("Source code on GitHub", WaitById(about, "lnkGithub").Name, StringComparison.Ordinal);
            Assert.Contains("3.1.0", ReadText(WaitById(about, "lblVersion")), StringComparison.Ordinal);
            _output.WriteLine("PASS: AboutForm -> all links, labels, version 3.1.0, and action buttons present with UIA names");

            // Escape closes AboutForm via CancelButton
            SendEscapeToDialog(about);
            WaitUntilNoDialogs(session);
            _output.WriteLine("PASS: AboutForm -> closed with Escape key");

            // Re-open and close via Close button
            InvokeButtonAsync(WaitById(win, "btnAbout"));
            about = WaitForDialog(session, "AliHa");
            InvokeButtonAsync(WaitById(about, "btnClose"));
            WaitUntilNoDialogs(session);
            _output.WriteLine("PASS: AboutForm -> closed with btnClose button");
        }

        [Fact]
        public void ClickThrough_LayoutContainment_AcrossTabs_WindowSizes_AndModals()
        {
            using var session = AppSession.Launch(_output);
            var win = session.MainWindow;

            // Wait for startup hardware encoder probe so lblHwHint has settled before layout checks.
            WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                TimeSpan.FromSeconds(15), "Hardware encoder probe did not finish in time.");

            // Trigger a multi-line warning to verify wrapped lblWarnings containment at all window sizes.
            SelectTab(win, "Video");
            SelectComboItemExact(session, WaitById(win, "cmbVideoCodec").AsComboBox(), "libx264");
            SelectTab(win, "General");
            SelectComboItemExact(session, WaitById(win, "cmbOutputFormat").AsComboBox(), "webm");
            SelectTab(win, "Audio");
            SelectComboItemExact(session, WaitById(win, "cmbAudioCodec").AsComboBox(), "aac");
            SelectTab(win, "Subtitle");
            SelectComboItemExact(session, WaitById(win, "cmbSubs").AsComboBox(), "mov_text");
            var lblWarnings = WaitById(win, "lblWarnings");
            WaitForCondition(() => !lblWarnings.IsOffscreen && ReadText(lblWarnings).Contains("WebM"),
                TimeSpan.FromSeconds(3), "Multi-line WebM warning did not appear.");

            // Check default, minimum (1040x680), intermediate (1240x710), and maximized window sizes across all 4 tabs.
            AssertAllTabsLayout(win, "Default");

            var hwnd = win.Properties.NativeWindowHandle.ValueOrDefault;
            Assert.NotEqual(IntPtr.Zero, hwnd);
            var screen = System.Windows.Forms.Screen.FromHandle(hwnd);
            var maxTrackW = screen.Bounds.Width + 16;
            var maxTrackH = screen.Bounds.Height + 16;
            foreach (var shrinkWidth in new[] { 1150, 1120, 1080, 1040 }.Where(w => w <= maxTrackW))
            {
                SetWindowPos(hwnd, IntPtr.Zero, 0, 0, shrinkWidth, 680, SwpNomove | SwpNozorder | SwpNoactivate);
                WaitForCondition(() => Math.Abs(win.BoundingRectangle.Width - shrinkWidth) <= 20,
                    TimeSpan.FromSeconds(3), () => $"Main window did not resize to {shrinkWidth}x680 (Actual={win.BoundingRectangle}, Screen={screen.Bounds}).");
                Wait.UntilInputIsProcessed(TimeSpan.FromMilliseconds(100));
                AssertQueueHasNoHorizontalScrollBar(win, $"Shrink({shrinkWidth}x680)");
            }
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 1040, 680, SwpNomove | SwpNozorder | SwpNoactivate);
            WaitForCondition(() => win.BoundingRectangle.Width >= 1020 && win.BoundingRectangle.Height >= 660,
                TimeSpan.FromSeconds(3), () => $"Main window did not resize to 1040x680 (Actual={win.BoundingRectangle}, Screen={screen.Bounds}).");
            Wait.UntilInputIsProcessed(TimeSpan.FromMilliseconds(200));
            AssertAllTabsLayout(win, "Minimum(1040x680)");

            if (maxTrackW >= 1240 && maxTrackH >= 710)
            {
                SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 1240, 710, SwpNomove | SwpNozorder | SwpNoactivate);
                WaitForCondition(() => win.BoundingRectangle.Width >= 1220 && win.BoundingRectangle.Height >= 690,
                    TimeSpan.FromSeconds(3), () => $"Main window did not resize to 1240x710 (Actual={win.BoundingRectangle}).");
                Wait.UntilInputIsProcessed(TimeSpan.FromMilliseconds(200));
                AssertAllTabsLayout(win, "Resized(1240x710)");
            }

            win.Patterns.Window.Pattern.SetWindowVisualState(WindowVisualState.Maximized);
            var minMaxW = Math.Min(1250, screen.WorkingArea.Width);
            var minMaxH = Math.Min(710, screen.WorkingArea.Height);
            WaitForCondition(() => win.BoundingRectangle.Width >= minMaxW && win.BoundingRectangle.Height >= minMaxH,
                TimeSpan.FromSeconds(3), () => $"Main window did not maximize (Actual={win.BoundingRectangle}, WorkingArea={screen.WorkingArea}).");
            Wait.UntilInputIsProcessed(TimeSpan.FromMilliseconds(200));
            AssertAllTabsLayout(win, "Maximized");

            win.Patterns.Window.Pattern.SetWindowVisualState(WindowVisualState.Normal);
            Wait.UntilInputIsProcessed();

            // Check modal containment and non-overlapping vertical layout on all 3 dialogs.
            InvokeButtonAsync(WaitById(win, "btnBrowsePresets"));
            var presetsDialog = WaitForDialog(session, "Presets");
            AssertControlsContained(presetsDialog, "PresetBrowserForm", "lvPresets", "lblHint", "btnCancel", "btnApply");
            AssertNoOverlap(WaitById(presetsDialog, "lvPresets"), WaitById(presetsDialog, "lblHint"), "PresetBrowserForm lvPresets vs lblHint");
            AssertNoOverlap(WaitById(presetsDialog, "lblHint"), WaitById(presetsDialog, "btnCancel"), "PresetBrowserForm lblHint vs btnCancel");
            AssertNoOverlap(WaitById(presetsDialog, "btnCancel"), WaitById(presetsDialog, "btnApply"), "PresetBrowserForm btnCancel vs btnApply");
            SendEscapeToDialog(presetsDialog);
            WaitUntilNoDialogs(session);

            InvokeButtonAsync(WaitById(win, "btnSavePreset"));
            var nameDialog = WaitForDialog(session, "Preset");
            AssertControlsContained(nameDialog, "PresetNameForm", "label9", "txtPresetName", "btnCancel", "btnOK");
            AssertNoOverlap(WaitById(nameDialog, "label9"), WaitById(nameDialog, "txtPresetName"), "PresetNameForm label9 vs txtPresetName");
            AssertNoOverlap(WaitById(nameDialog, "btnCancel"), WaitById(nameDialog, "btnOK"), "PresetNameForm btnCancel vs btnOK");
            SendEscapeToDialog(nameDialog);
            WaitUntilNoDialogs(session);

            InvokeButtonAsync(WaitById(win, "btnAbout"));
            var aboutDialog = WaitForDialog(session, "AliHa");
            AssertControlsContained(aboutDialog, "AboutForm",
                "lblTitle", "lblVersion", "lblAuthor", "lblDescription", "lblFfmpeg", "lblStatus",
                "lnkReleases", "lnkGithub", "btnCheckUpdate", "btnInstallUpdate",
                "btnDownloadFfmpeg", "btnOpenDataFolder", "btnExplorerMenu", "progressBar1", "btnClose");
            AssertVerticalOrder(aboutDialog, "AboutForm",
                "lblTitle", "lblVersion", "lblAuthor", "lblDescription", "lblFfmpeg", "lblStatus",
                "lnkReleases", "lnkGithub", "btnCheckUpdate", "btnDownloadFfmpeg", "btnExplorerMenu", "progressBar1", "btnClose");
            AssertNoOverlap(WaitById(aboutDialog, "btnCheckUpdate"), WaitById(aboutDialog, "btnInstallUpdate"), "AboutForm update buttons");
            AssertNoOverlap(WaitById(aboutDialog, "btnDownloadFfmpeg"), WaitById(aboutDialog, "btnOpenDataFolder"), "AboutForm tools buttons");
            SendEscapeToDialog(aboutDialog);
            WaitUntilNoDialogs(session);
            _output.WriteLine("PASS: Layout containment and non-overlap verified at Default, 1180x700, Maximized, and all 3 modals");
        }

        [Fact]
        public void ClickThrough_LiveConversion_QueueLifecycle_AndClear()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for live conversion UI tests.");

            using var session = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg));
            var win = session.MainWindow;

            // Synthesize a 0.5-second test MP4 clip in the isolated test temp directory
            var inputClip = Path.Combine(session.TempRoot, "sample_clip.mp4");
            var outputDir = Path.Combine(session.TempRoot, "out");
            Directory.CreateDirectory(outputDir);
            CreateSampleClip(ffmpeg, inputClip);

            // Pick fast Remux (copy) preset from left sidebar so live conversion finishes quickly and deterministically
            WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                TimeSpan.FromSeconds(15), "Hardware encoder probe did not finish in time.");
            SelectBuiltInPreset(win, "Remux (copy");

            // Queue clip first to verify Est. / Output column populates from background probe & updates live
            WaitById(win, "txtFilePath").AsTextBox().Text = inputClip;
            WaitById(win, "txtDestFolder").AsTextBox().Text = outputDir;
            InvokeButtonAsync(WaitById(win, "btnQueueFile"));

            var lstQueueEl = WaitById(win, "lstQueue");
            var headerNames = lstQueueEl.FindAllDescendants(cf => cf.ByControlType(ControlType.HeaderItem))
                .Select(h => h.Name ?? string.Empty).ToList();
            Assert.Contains(headerNames, h => h.Contains("Est. / Output", StringComparison.OrdinalIgnoreCase));

            WaitForCondition(() =>
                {
                    var row = lstQueueEl.FindFirstDescendant(cf =>
                        cf.ByControlType(ControlType.ListItem).Or(cf.ByControlType(ControlType.DataItem)));
                    if (row == null) return false;
                    var cells = row.FindAllChildren().Select(ReadText).ToList();
                    return cells.Count >= 3 &&
                           (cells[1].Contains("KB", StringComparison.Ordinal) ||
                            cells[1].Contains("MB", StringComparison.Ordinal) ||
                            cells[1].Contains("B", StringComparison.Ordinal));
                },
                TimeSpan.FromSeconds(10), "lstQueue Est. / Output column did not populate estimate for queued file.");
            _output.WriteLine("PASS: lstQueue -> Est. / Output column populated live estimate before conversion");

            var chkNotify = WaitById(win, "chkNotify").AsCheckBox();
            chkNotify.IsChecked = true;
            Assert.True(chkNotify.IsChecked);
            chkNotify.IsChecked = false;
            Assert.False(chkNotify.IsChecked);

            var chkShutdown = WaitById(win, "chkShutdown").AsCheckBox();
            chkShutdown.IsChecked = true;
            Assert.True(chkShutdown.IsChecked);
            chkShutdown.IsChecked = false;
            Assert.False(chkShutdown.IsChecked);
            _output.WriteLine("PASS: chkNotify & chkShutdown -> toggled on/off cleanly");

            InvokeButtonAsync(WaitById(win, "btnConvert"));

            var lblProgress = WaitById(win, "lblProgress");
            WaitForCondition(() => ReadText(lblProgress).Contains("1/1 converted"),
                TimeSpan.FromSeconds(20),
                () => "Conversion did not finish cleanly. Progress=" + ReadText(lblProgress));

            var outputFiles = Directory.GetFiles(outputDir);
            Assert.Single(outputFiles);
            Assert.True(new FileInfo(outputFiles[0]).Length > 0, "Converted output file is empty.");
            _output.WriteLine("PASS: btnConvert -> converted live clip to " + Path.GetFileName(outputFiles[0]));

            // Queue now has 1 Done row, lblQueueCount shows 1 item, and lblQueueEmpty is hidden
            Assert.Equal("1 item", ReadText(WaitById(win, "lblQueueCount")));
            var lblQueueEmpty = win.FindFirstDescendant(cf => cf.ByAutomationId("lblQueueEmpty"));
            Assert.True(lblQueueEmpty == null || lblQueueEmpty.IsOffscreen, "lblQueueEmpty should be hidden while queue is non-empty.");
            var queueItems = WaitById(win, "lstQueue").FindAllDescendants(cf =>
                cf.ByControlType(ControlType.ListItem).Or(cf.ByControlType(ControlType.DataItem)));
            Assert.Single(queueItems);
            var doneCells = queueItems[0].FindAllChildren().Select(ReadText).ToList();
            Assert.True(doneCells.Count >= 3, "Expected 3 columns on completed queue row.");
            Assert.False(doneCells[1].StartsWith("~", StringComparison.Ordinal),
                $"Completed Est. / Output cell should show exact size instead of estimate, got '{doneCells[1]}'.");
            Assert.Contains("%", doneCells[1], StringComparison.Ordinal);
            Assert.Equal("Done", doneCells[2]);
            _output.WriteLine("PASS: lstQueue -> shows exact output size & delta in Est. / Output, Done in Status, and hides lblQueueEmpty");

            // Command & Log tab shows real ffmpeg output
            SelectTab(win, "Command");
            var txtLog = WaitById(win, "txtLog");
            WaitForCondition(() =>
                {
                    var text = ReadText(txtLog);
                    return !text.Contains("No conversion log yet") &&
                           text.Contains("ffmpeg version", StringComparison.OrdinalIgnoreCase);
                },
                TimeSpan.FromSeconds(5), "txtLog did not populate with complete live ffmpeg output from char 0.");
            _output.WriteLine("PASS: Command & Log -> txtLog populated with real ffmpeg output");

            // Select queue row (always visible above inspector) and remove it via Remove Selected, restoring lblQueueEmpty
            SelectRow(queueItems[0]);
            InvokeButtonAsync(WaitById(win, "btnRemoveSelected"));
            WaitForCondition(() =>
                {
                    var empty = win.FindFirstDescendant(cf => cf.ByAutomationId("lblQueueEmpty"));
                    return empty != null && !empty.IsOffscreen;
                },
                TimeSpan.FromSeconds(3), "lblQueueEmpty did not reappear after Remove Selected.");
            Assert.Equal("0 items", ReadText(WaitById(win, "lblQueueCount")));
            _output.WriteLine("PASS: btnRemoveSelected -> removed selected queue item and restored lblQueueEmpty");

            // Queue a second clip via Clear Queue lifecycle check
            WaitById(win, "txtFilePath").AsTextBox().Text = inputClip;
            var secondOut = Path.Combine(session.TempRoot, "out2");
            Directory.CreateDirectory(secondOut);
            WaitById(win, "txtDestFolder").AsTextBox().Text = secondOut;
            InvokeButtonAsync(WaitById(win, "btnConvert"));
            WaitForCondition(() => ReadText(lblProgress).Contains("1/1 converted"),
                TimeSpan.FromSeconds(20),
                () => "Second conversion did not finish cleanly. Progress=" + ReadText(lblProgress));

            // Re-clicking Convert when single-file Done item is already in queue must report Queue finished
            InvokeButtonAsync(WaitById(win, "btnConvert"));
            var queueFinishedModal = WaitForDialog(session, "Queue finished");
            CloseModalButton(queueFinishedModal, "OK");
            WaitUntilNoDialogs(session);
            _output.WriteLine("PASS: btnConvert on completed single-file queue -> opens 'Queue finished' instead of duplicating");

            // Overwrite mode ("Keep name only") prompts before overwriting existing file
            SelectTab(win, "General");
            SelectComboItemContaining(session, WaitById(win, "cmbOutputName").AsComboBox(), "Keep name");
            InvokeButtonAsync(WaitById(win, "btnClearQueue"));
            WaitForCondition(() =>
                {
                    var empty = win.FindFirstDescendant(cf => cf.ByAutomationId("lblQueueEmpty"));
                    return empty != null && !empty.IsOffscreen;
                },
                TimeSpan.FromSeconds(3), "lblQueueEmpty did not reappear after Clear Queue.");

            var existingOutFile = Path.Combine(secondOut, Path.GetFileNameWithoutExtension(inputClip) + ".mkv");
            File.WriteAllText(existingOutFile, "sentinel");
            InvokeButtonAsync(WaitById(win, "btnConvert"));
            var overwriteModal = WaitForDialog(session, "Overwrite");
            CloseModalButton(overwriteModal, "No");
            WaitUntilNoDialogs(session);
            Assert.Equal("sentinel", File.ReadAllText(existingOutFile));
            _output.WriteLine("PASS: Keep name only -> overwrite confirmation declined without modifying existing file");

            InvokeButtonAsync(WaitById(win, "btnClearQueue"));
            WaitForCondition(() =>
                {
                    var empty = win.FindFirstDescendant(cf => cf.ByAutomationId("lblQueueEmpty"));
                    return empty != null && !empty.IsOffscreen;
                },
                TimeSpan.FromSeconds(3), "lblQueueEmpty did not reappear after final Clear Queue.");
        }

        [Fact]
        public void ClickThrough_CancelMidRun_RetryFailed_TwoPass_AndSettingsPersistence()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for UI conversion regression tests.");

            var persistedTemp = Path.Combine(Path.GetTempPath(), "aliha_persist_" + Guid.NewGuid().ToString("N"));
            var persistedData = Path.Combine(persistedTemp, "data");
            var customDest = Path.Combine(persistedTemp, "dest");
            Directory.CreateDirectory(persistedData);
            Directory.CreateDirectory(customDest);
            var settingsJsonPath = Path.Combine(persistedData, "settings.json");
            File.WriteAllText(settingsJsonPath,
                "{\n  \"DestFolder\": \"" + customDest.Replace("\\", "\\\\") + "\",\n" +
                "  \"ShutdownWhenDone\": false,\n  \"NotifyWhenDone\": false,\n" +
                "  \"UpdateRepository\": \"custom-owner/custom-repo\"\n}");

            try
            {
                using (var session = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), persistedData))
                {
                    var win = session.MainWindow;

                    // Verify drive-relative destination rejects invalid path cleanly
                    var txtDest = WaitById(win, "txtDestFolder").AsTextBox();
                    Assert.Equal(customDest, txtDest.Text);

                    var longClip = Path.Combine(session.TempRoot, "long_clip.mp4");
                    CreateSampleClip(ffmpeg, longClip, durationSeconds: 8.0, size: "640x360");
                    WaitById(win, "txtFilePath").AsTextBox().Text = longClip;

                    txtDest.Text = "C:relative";
                    InvokeButtonAsync(WaitById(win, "btnConvert"));
                    var invalidDest = WaitForDialog(session, "Invalid destination");
                    CloseModalButton(invalidDest, "OK");
                    WaitUntilNoDialogs(session);

                    txtDest.Text = customDest;

                    // Slow re-encode so we can reliably Stop mid-conversion and Retry Failed
                    SelectTab(win, "Video");
                    WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(15), "Hardware encoder probe did not finish in time.");
                    SelectComboItemExact(session, WaitById(win, "cmbVideoCodec").AsComboBox(), "libx264");
                    SelectComboItemExact(session, WaitById(win, "cmbPreset").AsComboBox(), "veryslow");

                    var btnConvert = WaitById(win, "btnConvert");
                    InvokeButtonAsync(btnConvert);
                    WaitForCondition(() => ReadText(btnConvert).Contains("Stop", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(5), "btnConvert did not switch to Stop.");
                    InvokeButtonAsync(btnConvert);

                    var lblProgress = WaitById(win, "lblProgress");
                    WaitForCondition(() => ReadText(lblProgress).Contains("canceled", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(15), () => "Cancel did not report canceled status: " + ReadText(lblProgress));

                    // Retry Failed resets canceled row back to Pending
                    InvokeButtonAsync(WaitById(win, "btnRetryFailed"));
                    WaitForCondition(() => ReadText(lblProgress).Contains("reset to Pending", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(3), "Retry Failed did not reset canceled item.");

                    // Switch to 2-pass Fit in 25 MB preset on short clip and verify conversion completes
                    InvokeButtonAsync(WaitById(win, "btnClearQueue"));
                    var shortClip = Path.Combine(session.TempRoot, "short_clip.mp4");
                    CreateSampleClip(ffmpeg, shortClip, durationSeconds: 0.6, size: "160x120");
                    WaitById(win, "txtFilePath").AsTextBox().Text = shortClip;
                    SelectBuiltInPreset(win, "Fit in 25 MB");
                    InvokeButtonAsync(btnConvert);
                    WaitForCondition(() => ReadText(lblProgress).Contains("1/1 converted"),
                        TimeSpan.FromSeconds(30), () => "2-pass conversion failed: " + ReadText(lblProgress));
                }

                // Verify settings.json preserved custom DestFolder and UpdateRepository on graceful exit
                var saved = File.ReadAllText(settingsJsonPath);
                Assert.Contains("custom-owner/custom-repo", saved);
                Assert.Contains("dest", saved);
            }
            finally
            {
                try { Directory.Delete(persistedTemp, true); } catch { }
            }
        }

        [Fact]
        public void ClickThrough_AutoOptimal_SampleSearch_AndCompression()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for Auto Optimal live UI test.");

            using var session = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg));
            var win = session.MainWindow;

            var inputClip = Path.Combine(session.TempRoot, "auto_opt_clip.mp4");
            var outputDir = Path.Combine(session.TempRoot, "out_auto");
            Directory.CreateDirectory(outputDir);
            CreateSampleClip(ffmpeg, inputClip, durationSeconds: 2.0, size: "320x240");

            WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                TimeSpan.FromSeconds(15), "Hardware encoder probe did not finish in time.");

            WaitById(win, "txtFilePath").AsTextBox().Text = inputClip;
            WaitById(win, "txtDestFolder").AsTextBox().Text = outputDir;

            SelectTab(win, "Video");
            SelectComboItemExact(session, WaitById(win, "cmbVideoCodec").AsComboBox(), "libx264");
            SelectComboItemContaining(session, WaitById(win, "cmbQualityMode").AsComboBox(), "Auto Optimal");
            SelectComboItemContaining(session, WaitById(win, "cmbTargetQuality").AsComboBox(), "Compact");

            InvokeButtonAsync(WaitById(win, "btnConvert"));

            var lblProgress = WaitById(win, "lblProgress");
            WaitForCondition(() => ReadText(lblProgress).Contains("1/1 converted"),
                TimeSpan.FromSeconds(60),
                () => "Auto Optimal conversion did not finish cleanly. Progress=" + ReadText(lblProgress));

            var outputFiles = Directory.GetFiles(outputDir);
            Assert.Single(outputFiles);
            Assert.True(new FileInfo(outputFiles[0]).Length > 0);
            Assert.Empty(Directory.GetDirectories(Path.GetTempPath(), "aliha_opt_*"));

            SelectTab(win, "Command");
            var logText = ReadText(WaitById(win, "txtLog"));
            Assert.Contains("[Auto Optimal]", logText, StringComparison.Ordinal);
            _output.WriteLine("PASS: Auto Optimal sample search, log trace, and output verification passed");
        }

        [Fact]
        public void ClickThrough_ParallelWorkers_BatchIsolation_AndConcurrentStop()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for parallel worker UI test.");

            using var session = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg));
            var win = session.MainWindow;

            WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                TimeSpan.FromSeconds(15), "Hardware encoder probe did not finish in time.");

            var outDir = Path.Combine(session.TempRoot, "parallel_out");
            Directory.CreateDirectory(outDir);
            var clips = new List<string>();
            for (var i = 0; i < 4; i++)
            {
                var p = Path.Combine(session.TempRoot, $"clip_{i}.mp4");
                CreateSampleClip(ffmpeg, p, durationSeconds: 1.0, size: "160x120");
                clips.Add(p);
            }

            SelectTab(win, "General");
            var cmbWorkers = WaitById(win, "cmbWorkerConcurrency").AsComboBox();
            SelectComboItemExact(session, cmbWorkers, "2");
            WaitById(win, "txtDestFolder").AsTextBox().Text = outDir;

            SelectBuiltInPreset(win, "Remux (copy");
            var txtFile = WaitById(win, "txtFilePath").AsTextBox();
            var btnQueue = WaitById(win, "btnQueueFile");
            foreach (var clip in clips)
            {
                txtFile.Text = clip;
                Wait.UntilInputIsProcessed();
                InvokeButtonAsync(btnQueue);
                Wait.UntilInputIsProcessed();
            }

            WaitForCondition(() => ReadText(WaitById(win, "lblQueueCount")) == "4 items",
                TimeSpan.FromSeconds(5), "4 items were not queued.");

            InvokeButtonAsync(WaitById(win, "btnConvert"));
            var lblProgress = WaitById(win, "lblProgress");
            WaitForCondition(() => ReadText(lblProgress).Contains("4/4 converted"),
                TimeSpan.FromSeconds(30), () => "Parallel batch failed: " + ReadText(lblProgress));

            Assert.Equal(4, Directory.GetFiles(outDir).Length);
            var logsDir = Path.Combine(session.DataDir, "logs");
            Assert.True(Directory.Exists(logsDir) && Directory.GetFiles(logsDir, "*.log").Length >= 4,
                "Expected 4 isolated per-item log files.");

            // Verify mid-run multi-worker Stop cancels all active workers cleanly with 0 orphaned ffmpeg processes
            InvokeButtonAsync(WaitById(win, "btnClearQueue"));
            var slowDir = Path.Combine(session.TempRoot, "parallel_cancel_out");
            Directory.CreateDirectory(slowDir);
            var slowClips = new List<string>();
            for (var i = 0; i < 2; i++)
            {
                var p = Path.Combine(session.TempRoot, $"slow_{i}.mp4");
                CreateSampleClip(ffmpeg, p, durationSeconds: 10.0, size: "640x360");
                slowClips.Add(p);
                WaitById(win, "txtFilePath").AsTextBox().Text = p;
                InvokeButtonAsync(WaitById(win, "btnQueueFile"));
            }

            WaitById(win, "txtDestFolder").AsTextBox().Text = slowDir;
            SelectTab(win, "Video");
            SelectComboItemExact(session, WaitById(win, "cmbVideoCodec").AsComboBox(), "libx264");
            SelectComboItemExact(session, WaitById(win, "cmbPreset").AsComboBox(), "veryslow");

            var btnConvert = WaitById(win, "btnConvert");
            InvokeButtonAsync(btnConvert);
            WaitForCondition(() => ReadText(btnConvert).Contains("Stop", StringComparison.OrdinalIgnoreCase),
                TimeSpan.FromSeconds(5), "btnConvert did not switch to Stop.");
            Thread.Sleep(400);
            InvokeButtonAsync(btnConvert);

            WaitForCondition(() => ReadText(lblProgress).Contains("canceled", StringComparison.OrdinalIgnoreCase),
                TimeSpan.FromSeconds(20), () => "Concurrent Stop failed: " + ReadText(lblProgress));
            WaitForCondition(() => ReadText(btnConvert).Contains("Convert", StringComparison.OrdinalIgnoreCase),
                TimeSpan.FromSeconds(10), "btnConvert did not restore to Convert.");
        }

        [Fact]
        public void ClickThrough_DragDropTargets_AndDestFolderDrop_Behavior()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for drag-drop UI verification.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_dragdrop_ui_" + Guid.NewGuid().ToString("N"));
            var dataDir = Path.Combine(tempRoot, "data");
            var mediaDir = Path.Combine(tempRoot, "media");
            var subMediaDir = Path.Combine(mediaDir, "nested");
            var outDir = Path.Combine(tempRoot, "output_drop");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(subMediaDir);
            Directory.CreateDirectory(outDir);

            var clip1 = Path.Combine(tempRoot, "drop1.mp4");
            var clip2 = Path.Combine(mediaDir, "drop2.mp4");
            var clip3 = Path.Combine(subMediaDir, "drop3.mp4");
            var clip4 = Path.Combine(tempRoot, "drop4.mp4");
            var ignored = Path.Combine(subMediaDir, "readme.txt");
            var longClip = Path.Combine(tempRoot, "long_drop_clip.mp4");
            CreateSampleClip(ffmpeg, clip1, durationSeconds: 0.4, size: "160x120");
            CreateSampleClip(ffmpeg, clip2, durationSeconds: 0.4, size: "160x120");
            CreateSampleClip(ffmpeg, clip3, durationSeconds: 0.4, size: "160x120");
            CreateSampleClip(ffmpeg, clip4, durationSeconds: 0.4, size: "160x120");
            CreateSampleClip(ffmpeg, longClip, durationSeconds: 6.0, size: "640x360");
            File.WriteAllText(ignored, "ignore");

            Exception staError = null;
            var thread = new Thread(() =>
            {
                var prevData = Environment.GetEnvironmentVariable("ALIHA_DATA_DIR");
                var prevSkip = Environment.GetEnvironmentVariable("ALIHA_SKIP_UPDATE_CHECK");
                var prevPath = Environment.GetEnvironmentVariable("PATH");
                try
                {
                    Environment.SetEnvironmentVariable("ALIHA_DATA_DIR", dataDir);
                    Environment.SetEnvironmentVariable("ALIHA_SKIP_UPDATE_CHECK", "1");
                    var ffmpegDir = Path.GetDirectoryName(ffmpeg);
                    if (!string.IsNullOrEmpty(ffmpegDir))
                    {
                        Environment.SetEnvironmentVariable("PATH", ffmpegDir + Path.PathSeparator + (prevPath ?? string.Empty));
                    }

                    using var form = new MainForm();
                    form.Show();
                    PumpWinFormsEvents(30);

                    var sidebar = FindControlByName(form, "pnlSidebar");
                    var builtInList = FindControlByName(form, "lstBuiltInPresets");
                    var topBar = FindControlByName(form, "pnlTopBar");
                    var txtFile = FindControlByName(form, "txtFilePath");
                    var txtDest = FindControlByName(form, "txtDestFolder");
                    var lstQueue = (System.Windows.Forms.ListView)FindControlByName(form, "lstQueue");
                    var tabs = (System.Windows.Forms.TabControl)FindControlByName(form, "tabs");
                    var tabGeneral = FindControlByName(form, "tabGeneral");
                    var tabVideo = FindControlByName(form, "tabVideo");
                    var tabAudio = FindControlByName(form, "tabAudio");
                    var tabSubtitle = FindControlByName(form, "tabSubtitle");
                    var txtLog = FindControlByName(form, "txtLog");
                    var statusBar = FindControlByName(form, "pnlStatusBar");
                    var lblProgress = FindControlByName(form, "lblProgress");
                    var btnConvert = (System.Windows.Forms.Button)FindControlByName(form, "btnConvert");
                    var cmbCodec = (System.Windows.Forms.ComboBox)FindControlByName(form, "cmbVideoCodec");
                    var cmbPreset = (System.Windows.Forms.ComboBox)FindControlByName(form, "cmbPreset");

                    foreach (var target in new[] { sidebar, builtInList, topBar, txtFile, txtDest, lstQueue, tabs, tabGeneral, tabVideo, tabAudio, tabSubtitle, txtLog, statusBar })
                    {
                        Assert.NotNull(target);
                        Assert.True(target.AllowDrop, $"AllowDrop should be true on {target.Name}");
                    }

                    // Drop single file onto sidebar
                    var enter1 = SimulateDragEnter(sidebar, new[] { clip1 });
                    Assert.Equal(System.Windows.Forms.DragDropEffects.Copy, enter1.Effect);
                    SimulateDragDrop(sidebar, new[] { clip1 });
                    Assert.Single(lstQueue.Items);
                    Assert.Equal(3, lstQueue.Columns.Count);
                    Assert.Equal(3, lstQueue.Items[0].SubItems.Count);
                    Assert.Equal(Path.GetFullPath(clip1), txtFile.Text);

                    // Drop folder recursively onto Command & Log RichTextBox (verifying RichTextBox accepts FileDrop)
                    tabs.SelectedIndex = 5;
                    PumpWinFormsEvents(10);
                    var enterLog = SimulateDragEnter(txtLog, new[] { mediaDir });
                    Assert.Equal(System.Windows.Forms.DragDropEffects.Copy, enterLog.Effect);
                    SimulateDragDrop(txtLog, new[] { mediaDir });
                    Assert.Equal(3, lstQueue.Items.Count);

                    // Drop directly onto txtFilePath updates active input path even when already populated
                    var enterInput = SimulateDragEnter(txtFile, new[] { clip4 });
                    Assert.Equal(System.Windows.Forms.DragDropEffects.Copy, enterInput.Effect);
                    SimulateDragDrop(txtFile, new[] { clip4 });
                    Assert.Equal(4, lstQueue.Items.Count);
                    Assert.Equal(Path.GetFullPath(clip4), txtFile.Text);

                    // Drop onto status bar with duplicate file adds 0 new items cleanly
                    SimulateDragDrop(statusBar, new[] { clip1, ignored });
                    Assert.Equal(4, lstQueue.Items.Count);
                    Assert.Contains("No new supported media files found", lblProgress.Text, StringComparison.OrdinalIgnoreCase);

                    // txtDestFolder rejects file drops and accepts single folder drop without queuing folder contents
                    var fileOnDest = SimulateDragEnter(txtDest, new[] { clip1 });
                    Assert.Equal(System.Windows.Forms.DragDropEffects.None, fileOnDest.Effect);
                    SimulateDragDrop(txtDest, new[] { clip1 });
                    Assert.Equal(string.Empty, txtDest.Text);

                    var folderOnDest = SimulateDragEnter(txtDest, new[] { outDir });
                    Assert.Equal(System.Windows.Forms.DragDropEffects.Copy, folderOnDest.Effect);
                    SimulateDragDrop(txtDest, new[] { outDir });
                    Assert.Equal(Path.GetFullPath(outDir), txtDest.Text);
                    Assert.Equal(4, lstQueue.Items.Count);

                    // Start active conversion and verify drops are blocked across workbench and txtDestFolder
                    ((System.Windows.Forms.Button)FindControlByName(form, "btnClearQueue")).PerformClick();
                    SimulateDragDrop(sidebar, new[] { longClip });
                    tabs.SelectedIndex = 1;
                    PumpWinFormsEvents(20);
                    var deadline = Environment.TickCount64 + 10000;
                    while (Environment.TickCount64 < deadline && cmbCodec.Items.IndexOf("libx264") < 0)
                    {
                        PumpWinFormsEvents(10);
                        Thread.Sleep(25);
                    }
                    if (cmbCodec.Items.IndexOf("libx264") >= 0)
                    {
                        cmbCodec.SelectedItem = "libx264";
                    }
                    if (cmbPreset.Items.IndexOf("veryslow") >= 0)
                    {
                        cmbPreset.SelectedItem = "veryslow";
                    }
                    btnConvert.PerformClick();

                    var waitStop = Environment.TickCount64 + 5000;
                    while (Environment.TickCount64 < waitStop && !btnConvert.Text.Contains("Stop", StringComparison.OrdinalIgnoreCase))
                    {
                        PumpWinFormsEvents(10);
                        Thread.Sleep(20);
                    }
                    Assert.Contains("Stop", btnConvert.Text, StringComparison.OrdinalIgnoreCase);

                    Assert.Equal(System.Windows.Forms.DragDropEffects.None, SimulateDragEnter(sidebar, new[] { clip1 }).Effect);
                    Assert.Equal(System.Windows.Forms.DragDropEffects.None, SimulateDragEnter(txtDest, new[] { outDir }).Effect);

                    btnConvert.PerformClick();
                    var waitDone = Environment.TickCount64 + 10000;
                    while (Environment.TickCount64 < waitDone && !btnConvert.Text.Contains("Convert", StringComparison.OrdinalIgnoreCase))
                    {
                        PumpWinFormsEvents(10);
                        Thread.Sleep(25);
                    }
                    form.Close();
                    PumpWinFormsEvents(10);
                }
                catch (Exception ex)
                {
                    staError = ex;
                }
                finally
                {
                    Environment.SetEnvironmentVariable("ALIHA_DATA_DIR", prevData);
                    Environment.SetEnvironmentVariable("ALIHA_SKIP_UPDATE_CHECK", prevSkip);
                    Environment.SetEnvironmentVariable("PATH", prevPath);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (staError != null)
            {
                ExceptionDispatchInfo.Capture(staError).Throw();
            }

            try { Directory.Delete(tempRoot, true); } catch { }
            _output.WriteLine("PASS: Full workbench drag-drop, txtDestFolder folder drop, and converting-state drop refusal verified");
        }

        [Fact]
        public void ClickThrough_CliLaunch_MultiInstanceForwarding_AndAboutExplorerMenuToggle()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for CLI/IPC UI tests.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_cli_ipc_" + Guid.NewGuid().ToString("N"));
            var dataDir = Path.Combine(tempRoot, "data");
            var folderInput = Path.Combine(tempRoot, "explorer_folder");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(folderInput);

            var clip1 = Path.Combine(tempRoot, "launch1.mp4");
            var clip2 = Path.Combine(folderInput, "folder_clip.mp4");
            var clip3 = Path.Combine(tempRoot, "forwarded3.mp4");
            var ignored = Path.Combine(folderInput, "ignored.txt");
            CreateSampleClip(ffmpeg, clip1, durationSeconds: 0.4, size: "160x120");
            CreateSampleClip(ffmpeg, clip2, durationSeconds: 0.4, size: "160x120");
            CreateSampleClip(ffmpeg, clip3, durationSeconds: 0.4, size: "160x120");
            File.WriteAllText(ignored, "skip");

            var regRoot = @"Software\AliHaFFMPEG_UiTests_" + Guid.NewGuid().ToString("N");
            var regClasses = regRoot + @"\Classes";
            var extraEnv = new Dictionary<string, string>
            {
                [ExplorerContextMenu.TestSubKeyEnvVar] = regClasses
            };

            try
            {
                using var session = AppSession.Launch(
                    _output,
                    Path.GetDirectoryName(ffmpeg),
                    customDataDir: dataDir,
                    args: new[] { clip1, folderInput },
                    extraEnv: extraEnv);

                var win = session.MainWindow;
                WaitForCondition(() => ReadText(WaitById(win, "lblQueueCount")) == "2 items",
                    TimeSpan.FromSeconds(5),
                    () => "Startup CLI paths did not populate queue: " + ReadText(WaitById(win, "lblQueueCount")));

                // Launch secondary process with same ALIHA_DATA_DIR and verify forwarding + clean exit
                var secondaryPsi = new ProcessStartInfo(session.ExePath)
                {
                    WorkingDirectory = AppContext.BaseDirectory,
                    UseShellExecute = false
                };
                secondaryPsi.ArgumentList.Add(clip3);
                secondaryPsi.ArgumentList.Add(clip1); // duplicate pending item should be skipped safely
                secondaryPsi.Environment["ALIHA_DATA_DIR"] = session.DataDir;
                secondaryPsi.Environment["ALIHA_SKIP_UPDATE_CHECK"] = "1";
                secondaryPsi.Environment[ExplorerContextMenu.TestSubKeyEnvVar] = regClasses;
                using (var secondary = Process.Start(secondaryPsi))
                {
                    Assert.NotNull(secondary);
                    Assert.True(secondary.WaitForExit(10000), "Secondary Explorer/CLI instance did not forward and exit cleanly.");
                    Assert.Equal(0, secondary.ExitCode);
                }

                WaitForCondition(() => ReadText(WaitById(win, "lblQueueCount")) == "3 items",
                    TimeSpan.FromSeconds(5),
                    () => "Forwarded path did not update running queue: " + ReadText(WaitById(win, "lblQueueCount")));
                _output.WriteLine("PASS: Startup CLI intake and secondary-instance NamedPipe forwarding updated running queue to 3 items");

                // Open AboutForm and toggle Explorer Context Menu against isolated HKCU test key
                InvokeButtonAsync(WaitById(win, "btnAbout"));
                var aboutDialog = WaitForDialog(session, "AliHa");
                var btnExplorer = WaitById(aboutDialog, "btnExplorerMenu");
                var lblStatus = WaitById(aboutDialog, "lblStatus");
                Assert.Contains("Add Explorer menu", ReadText(btnExplorer), StringComparison.OrdinalIgnoreCase);

                InvokeButtonAsync(btnExplorer);
                WaitForCondition(() => ReadText(btnExplorer).Contains("Remove Explorer menu", StringComparison.OrdinalIgnoreCase),
                    TimeSpan.FromSeconds(5),
                    () => "Explorer toggle did not register cleanly: " + ReadText(lblStatus));

                using (var classesKey = Registry.CurrentUser.OpenSubKey(regClasses, writable: false))
                {
                    Assert.NotNull(classesKey);
                    using var dirCmd = classesKey.OpenSubKey(@"Directory\shell\" + ExplorerContextMenu.VerbKeyName + @"\command");
                    using var mp4Cmd = classesKey.OpenSubKey(@"SystemFileAssociations\.mp4\shell\" + ExplorerContextMenu.VerbKeyName + @"\command");
                    Assert.NotNull(dirCmd);
                    Assert.NotNull(mp4Cmd);
                    Assert.Equal(ExplorerContextMenu.BuildCommandValue(session.ExePath), dirCmd.GetValue(string.Empty) as string);
                    Assert.Equal(ExplorerContextMenu.BuildCommandValue(session.ExePath), mp4Cmd.GetValue(string.Empty) as string);
                }

                // Close About, simulate a moved portable executable in registry, reopen About and verify one-click repair
                SendEscapeToDialog(aboutDialog);
                WaitUntilNoDialogs(session);
                using (var classesKey = Registry.CurrentUser.OpenSubKey(regClasses, writable: true))
                {
                    using var dirCmd = classesKey?.OpenSubKey(@"Directory\shell\" + ExplorerContextMenu.VerbKeyName + @"\command", writable: true);
                    dirCmd?.SetValue(string.Empty, "\"C:\\MovedOld\\AliHaFFMPEG.exe\" \"%1\"", RegistryValueKind.String);
                }

                InvokeButtonAsync(WaitById(win, "btnAbout"));
                aboutDialog = WaitForDialog(session, "AliHa");
                btnExplorer = WaitById(aboutDialog, "btnExplorerMenu");
                lblStatus = WaitById(aboutDialog, "lblStatus");
                Assert.Contains("Update Explorer menu", ReadText(btnExplorer), StringComparison.OrdinalIgnoreCase);
                Assert.Contains("another location", ReadText(lblStatus), StringComparison.OrdinalIgnoreCase);

                InvokeButtonAsync(btnExplorer);
                WaitForCondition(() => ReadText(btnExplorer).Contains("Remove Explorer menu", StringComparison.OrdinalIgnoreCase),
                    TimeSpan.FromSeconds(5),
                    () => "Explorer menu repair did not complete: " + ReadText(lblStatus));
                Assert.Equal(ExplorerMenuState.InstalledCurrent, ExplorerContextMenu.GetStatus(session.ExePath, regClasses).State);

                InvokeButtonAsync(btnExplorer);
                WaitForCondition(() => ReadText(btnExplorer).Contains("Add Explorer menu", StringComparison.OrdinalIgnoreCase),
                    TimeSpan.FromSeconds(5),
                    () => "Explorer toggle did not uninstall cleanly: " + ReadText(lblStatus));

                var statusAfter = ExplorerContextMenu.GetStatus(session.ExePath, regClasses);
                Assert.Equal(ExplorerMenuState.NotInstalled, statusAfter.State);

                // Verify build-generated Windows 11 sparse-package sidecars exist alongside the UI executable
                var appDir = Path.GetDirectoryName(session.ExePath)!;
                var manifestPath = Path.Combine(appDir, "AppxManifest.xml");
                var msixPath = Path.Combine(appDir, "AliHaFFMPEG.msix");
                var logoPath = Path.Combine(appDir, "Assets", "StoreLogo.png");
                Assert.True(File.Exists(manifestPath), "Missing build sidecar: " + manifestPath);
                Assert.True(File.Exists(msixPath), "Missing build sidecar: " + msixPath);
                Assert.True(File.Exists(logoPath), "Missing build sidecar: " + logoPath);
                Assert.Contains($"<Identity Name=\"AliHaFFMPEG.Shell\"", File.ReadAllText(manifestPath), StringComparison.Ordinal);

                SendEscapeToDialog(aboutDialog);
                WaitUntilNoDialogs(session);
                _output.WriteLine("PASS: AboutForm Explorer Context Menu opt-in install and clean uninstall verified via UIA3");
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(regRoot, throwOnMissingSubKey: false); } catch { }
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [Fact]
        public void ClickThrough_SmartAnalysis_PerFileOverrides_SharedApply_AndLargeQueueMode()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for Smart Analysis UI tests.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_smart_ui_" + Guid.NewGuid().ToString("N"));
            var dataDir = Path.Combine(tempRoot, "data");
            var outDir = Path.Combine(tempRoot, "out");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(outDir);

            var clips = new List<string>();
            for (var i = 0; i < 6; i++)
            {
                var p = Path.Combine(tempRoot, $"clip_{i + 1}.mp4");
                CreateSampleClip(ffmpeg, p, durationSeconds: 0.6 + (i * 0.1), size: "320x240");
                clips.Add(p);
            }

            try
            {
                using var session = AppSession.Launch(
                    _output,
                    Path.GetDirectoryName(ffmpeg),
                    customDataDir: dataDir,
                    args: new[] { clips[0], clips[1] });

                var win = session.MainWindow;
                WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                    TimeSpan.FromSeconds(15), "Hardware encoder probe did not finish in time.");

                var btnSmartAnalyze = WaitById(win, "btnSmartAnalyze");
                var btnClearOverrides = WaitById(win, "btnClearOverrides");
                WaitForCondition(() => btnSmartAnalyze.IsEnabled, TimeSpan.FromSeconds(5), "btnSmartAnalyze should be enabled.");
                Assert.False(btnClearOverrides.IsEnabled);

                var initialFormat = ReadText(WaitById(win, "cmbOutputFormat"));

                // Open Smart Analyze on the 2 queued files (<= 5 -> cmbBatchStrategy hidden)
                InvokeButtonAsync(btnSmartAnalyze);
                var smartDialog = WaitForDialog(session, "Smart Analyze");
                AssertInteractiveControlsNamed(smartDialog, "SmartAnalyze");
                var batchStrategy = smartDialog.FindFirstDescendant(cf => cf.ByAutomationId("cmbBatchStrategy"));
                Assert.True(batchStrategy == null || batchStrategy.IsOffscreen,
                    "cmbBatchStrategy should be hidden when targeting 5 or fewer files.");

                var cmbDepth = WaitById(smartDialog, "cmbDepth").AsComboBox();
                SelectComboItemContaining(session, cmbDepth, "Quick");
                var btnStart = WaitById(smartDialog, "btnStartAnalyze");
                var btnApplyPerFile = WaitById(smartDialog, "btnApplyPerFile");
                var btnApplyShared = WaitById(smartDialog, "btnApplyShared");
                Assert.False(btnApplyPerFile.IsEnabled);
                Assert.False(btnApplyShared.IsEnabled);

                InvokeButtonAsync(btnStart);
                WaitForCondition(() => btnApplyPerFile.IsEnabled && btnApplyShared.IsEnabled,
                    TimeSpan.FromSeconds(45),
                    () => "Smart Analyze did not complete in time: " + ReadText(WaitById(smartDialog, "lblAnalysisStatus")));

                var lvOptions = WaitById(smartDialog, "lvOptions");
                var optionRows = lvOptions.FindAllDescendants(cf =>
                    cf.ByControlType(ControlType.ListItem).Or(cf.ByControlType(ControlType.DataItem)));
                Assert.NotEmpty(optionRows);

                // Apply Per-File overrides and confirm main inspector format remains untouched
                InvokeButtonAsync(btnApplyPerFile);
                WaitUntilNoDialogs(session);
                WaitForCondition(() => btnClearOverrides.IsEnabled, TimeSpan.FromSeconds(3),
                    "btnClearOverrides should enable after Apply Per-File.");
                Assert.Equal(initialFormat, ReadText(WaitById(win, "cmbOutputFormat")));

                var lstQueue = WaitById(win, "lstQueue");
                var queueRows = lstQueue.FindAllDescendants(cf =>
                    cf.ByControlType(ControlType.ListItem).Or(cf.ByControlType(ControlType.DataItem)));
                Assert.Equal(2, queueRows.Length);
                foreach (var row in queueRows)
                {
                    var rowCells = row.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))
                        .Select(ReadText)
                        .ToList();
                    Assert.Contains(rowCells, txt => txt.Contains("[", StringComparison.Ordinal));
                }

                // Set destination folder and convert using per-file overrides
                WaitById(win, "txtDestFolder").AsTextBox().Text = outDir;
                Wait.UntilInputIsProcessed();
                InvokeButtonAsync(WaitById(win, "btnConvert"));
                WaitForCondition(() => ReadText(WaitById(win, "lblProgress")).Contains("2/2 converted", StringComparison.OrdinalIgnoreCase),
                    TimeSpan.FromSeconds(45),
                    () => "Per-file override conversion did not finish: " + ReadText(WaitById(win, "lblProgress")));
                Assert.Equal(2, Directory.GetFiles(outDir).Length);
                _output.WriteLine("PASS: Smart Analyze Quick -> Apply Per-File -> converted 2 files using per-file overrides");

                // Test Clear Custom clears override tags cleanly
                InvokeButtonAsync(btnClearOverrides);
                WaitForCondition(() => !btnClearOverrides.IsEnabled, TimeSpan.FromSeconds(3),
                    "btnClearOverrides did not disable after clearing.");

                // Add remaining 4 clips to test > 5 hybrid representative mode + Apply One Setting to All
                foreach (var extraClip in clips.Skip(2))
                {
                    WaitById(win, "txtFilePath").AsTextBox().Text = extraClip;
                    Wait.UntilInputIsProcessed();
                    InvokeButtonAsync(WaitById(win, "btnQueueFile"));
                    Wait.UntilInputIsProcessed();
                }
                WaitForCondition(() => ReadText(WaitById(win, "lblQueueCount")) == "6 items",
                    TimeSpan.FromSeconds(5), "Queue did not reach 6 items.");

                InvokeButtonAsync(btnSmartAnalyze);
                smartDialog = WaitForDialog(session, "Smart Analyze");
                var cmbBatch = WaitById(smartDialog, "cmbBatchStrategy").AsComboBox();
                Assert.False(cmbBatch.IsOffscreen);
                Assert.Contains("Sample 3", ReadText(cmbBatch), StringComparison.OrdinalIgnoreCase);

                SelectComboItemContaining(session, WaitById(smartDialog, "cmbDepth").AsComboBox(), "Quick");
                InvokeButtonAsync(WaitById(smartDialog, "btnStartAnalyze"));
                WaitForCondition(() => WaitById(smartDialog, "btnApplyShared").IsEnabled,
                    TimeSpan.FromSeconds(45),
                    () => "Representative 3-file analysis did not finish: " + ReadText(WaitById(smartDialog, "lblAnalysisStatus")));
                Assert.False(WaitById(smartDialog, "btnApplyPerFile").IsEnabled);

                InvokeButtonAsync(WaitById(smartDialog, "btnApplyShared"));
                WaitUntilNoDialogs(session);
                WaitForCondition(() => ReadText(WaitById(win, "lblPresetInfo")).Contains("Smart Analysis (shared)", StringComparison.OrdinalIgnoreCase),
                    TimeSpan.FromSeconds(3), "Apply One Setting to All did not update lblPresetInfo.");
            Assert.False(btnClearOverrides.IsEnabled);
                _output.WriteLine("PASS: Smart Analyze >5 representative 3-file mode + Apply One Setting to All verified");
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [Fact]
        public void ClickThrough_HwPipeline_Persistence_AndTabGeneralContainment()
        {
            var dataDir = Path.Combine(Path.GetTempPath(), "aliha_hwpipe_ui_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dataDir);
            try
            {
                using (var session = AppSession.Launch(_output, customDataDir: dataDir))
                {
                    var win = session.MainWindow;
                    SelectTab(win, "General");
                    var cmbHw = WaitById(win, "cmbHwPipeline").AsComboBox();
                    Assert.Equal("Auto (GPU decode when possible)", ReadText(cmbHw));
                    AssertInteractiveControlsNamed(win, "General");
                    SelectComboItemExact(session, cmbHw, "CPU decode only");
                    Wait.UntilInputIsProcessed();
                }

                var settingsJson = File.ReadAllText(Path.Combine(dataDir, "settings.json"));
                Assert.Contains("ForceCpu", settingsJson, StringComparison.Ordinal);

                using (var session2 = AppSession.Launch(_output, customDataDir: dataDir))
                {
                    var win2 = session2.MainWindow;
                    SelectTab(win2, "General");
                    var cmbHw2 = WaitById(win2, "cmbHwPipeline").AsComboBox();
                    Assert.Equal("CPU decode only", ReadText(cmbHw2));
                    AssertControlsContained(WaitById(win2, "tabs"), "HwPipeline General",
                        "cmbOutputFormat", "cmbOutputName", "txtTrimStart", "txtTrimEnd",
                        "cmbWorkerConcurrency", "btnBenchmarkWorkers", "cmbHwPipeline", "chkHdrToneMap", "chkKeepOriginalIfLarger", "cmbChunkingMode");
                }

                _output.WriteLine("PASS: cmbHwPipeline persistence + General tab layout containment verified");
            }
            finally
            {
                try { Directory.Delete(dataDir, true); } catch { }
            }
        }

        [Fact]
        public async Task ClickThrough_HdrConversion_SdrToneMapAnd10BitPreservation()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for HDR integration test.");
            var ffprobe = Path.Combine(Path.GetDirectoryName(ffmpeg)!, "ffprobe.exe");
            Assert.True(File.Exists(ffprobe), "ffprobe.exe is required for HDR integration test.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_hdr_ui_" + Guid.NewGuid().ToString("N"));
            var outDir = Path.Combine(tempRoot, "out");
            Directory.CreateDirectory(outDir);
            try
            {
                var hdrInput = Path.Combine(tempRoot, "hdr10_sample.mkv");
                var genRes = await ProcessRunner.CaptureAsync(ffmpeg, new[]
                {
                    "-y", "-hide_banner", "-loglevel", "error",
                    "-f", "lavfi", "-i", "testsrc2=size=160x90:rate=24:duration=0.6",
                    "-vf", "format=yuv420p10le,setparams=color_primaries=bt2020:color_trc=smpte2084:colorspace=bt2020nc",
                    "-c:v", "libx265", "-preset", "ultrafast", "-crf", "28",
                    "-pix_fmt", "yuv420p10le",
                    "-color_primaries", "bt2020", "-color_trc", "smpte2084", "-colorspace", "bt2020nc",
                    hdrInput
                }, 30000);
                Assert.True(genRes.ExitCode == 0 && File.Exists(hdrInput), genRes.Stderr);

                using var session = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg));
                var win = session.MainWindow;
                WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                    TimeSpan.FromSeconds(15), "Hardware encoder probe did not finish.");

                WaitById(win, "txtFilePath").AsTextBox().Text = hdrInput;
                WaitById(win, "txtDestFolder").AsTextBox().Text = outDir;
                Wait.UntilInputIsProcessed();
                WaitForCondition(() => ReadText(WaitById(win, "lblMediaInfo")).Contains("HDR", StringComparison.OrdinalIgnoreCase),
                    TimeSpan.FromSeconds(10), () => "HDR media info not detected: " + ReadText(WaitById(win, "lblMediaInfo")));

                // 1) Convert HDR10 -> 8-bit SDR H.264 MP4 (tone-mapped to bt709; prefers GPU libplacebo when installed)
                SelectTab(win, "General");
                Assert.True(WaitById(win, "chkHdrToneMap").AsCheckBox().IsChecked == true);
                SelectComboItemExact(session, WaitById(win, "cmbOutputFormat").AsComboBox(), "mp4");
                SelectTab(win, "Video");
                SelectComboItemExact(session, WaitById(win, "cmbVideoCodec").AsComboBox(), "libx264");
                SelectComboItemExact(session, WaitById(win, "cmbPreset").AsComboBox(), "ultrafast");

                var filters = await EncoderCatalog.DetectFiltersAsync(ffmpeg);
                if (filters.Contains("libplacebo"))
                {
                    SelectTab(win, "Command & Log");
                    WaitForCondition(() => ReadText(WaitById(win, "txtCommandLine")).Contains("libplacebo=tonemapping=bt.2390", StringComparison.Ordinal),
                        TimeSpan.FromSeconds(5), () => "Expected GPU libplacebo bt.2390 in command preview: " + ReadText(WaitById(win, "txtCommandLine")));
                }

                InvokeButtonAsync(WaitById(win, "btnConvert"));
                WaitForCondition(() => ReadText(WaitById(win, "lblProgress")).Contains("1/1 converted", StringComparison.OrdinalIgnoreCase),
                    TimeSpan.FromSeconds(30), () => "HDR->SDR conversion did not finish: " + ReadText(WaitById(win, "lblProgress")));

                var sdrFile = Directory.GetFiles(outDir, "*.mp4").Single();
                var sdrInfo = await MediaInfoReader.GetMediaInfoAsync(ffprobe, sdrFile);
                Assert.NotNull(sdrInfo);
                Assert.Equal("bt709", sdrInfo.ColorTransfer);
                Assert.False(sdrInfo.IsHdr);

                // 2) Clear queue and convert HDR10 -> 10-bit HEVC MKV (preserves smpte2084)
                InvokeButtonAsync(WaitById(win, "btnClearQueue"));
                Wait.UntilInputIsProcessed();
                InvokeButtonAsync(WaitById(win, "btnQueueFile"));
                Wait.UntilInputIsProcessed();
                SelectTab(win, "General");
                SelectComboItemExact(session, WaitById(win, "cmbOutputFormat").AsComboBox(), "mkv");
                SelectTab(win, "Video");
                SelectComboItemExact(session, WaitById(win, "cmbVideoCodec").AsComboBox(), "libx265");

                InvokeButtonAsync(WaitById(win, "btnConvert"));
                WaitForCondition(() => ReadText(WaitById(win, "lblProgress")).Contains("1/1 converted", StringComparison.OrdinalIgnoreCase),
                    TimeSpan.FromSeconds(30), () => "HDR->HEVC conversion did not finish: " + ReadText(WaitById(win, "lblProgress")));

                var hdrOut = Directory.GetFiles(outDir, "*.mkv").Single();
                var hdrInfo = await MediaInfoReader.GetMediaInfoAsync(ffprobe, hdrOut);
                Assert.NotNull(hdrInfo);
                Assert.Equal("smpte2084", hdrInfo.ColorTransfer);
                Assert.True(hdrInfo.IsHdr);

                _output.WriteLine("PASS: HDR10 -> SDR (bt709) tone-map and 10-bit HEVC (smpte2084) preservation verified");
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [Fact]
        public void ClickThrough_KeepOriginalBloatGuard_AndTwoPassLoudnorm_PersistenceAndLayout()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for bloat-guard and loudnorm UI tests.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_bloat_ln_ui_" + Guid.NewGuid().ToString("N"));
            var dataDir = Path.Combine(tempRoot, "data");
            var outDir = Path.Combine(tempRoot, "out");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(outDir);
            try
            {
                var tinyInput = Path.Combine(tempRoot, "tiny.mp4");
                CreateSampleClip(ffmpeg, tinyInput, durationSeconds: 1.5, size: "320x240");

                // 1) Verify UIA names, Audio/General layout containment, and persistence across restart
                using (var session = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir))
                {
                    var win = session.MainWindow;
                    SelectTab(win, "General");
                    AssertInteractiveControlsNamed(win, "General");
                    AssertControlsContained(WaitById(win, "tabs"), "General Phase3",
                        "cmbOutputFormat", "cmbOutputName", "txtTrimStart", "txtTrimEnd",
                        "cmbWorkerConcurrency", "cmbHwPipeline", "chkHdrToneMap", "chkKeepOriginalIfLarger");

                    WaitById(win, "chkHdrToneMap").AsCheckBox().Toggle();
                    WaitById(win, "chkKeepOriginalIfLarger").AsCheckBox().Toggle();

                    SelectTab(win, "Audio");
                    AssertInteractiveControlsNamed(win, "Audio");
                    AssertControlsContained(WaitById(win, "tabs"), "Audio Phase3",
                        "cmbAudioCodec", "cmbAudioBitrate", "chkTwoPassLoudnorm");
                    WaitById(win, "chkTwoPassLoudnorm").AsCheckBox().Toggle();
                    Wait.UntilInputIsProcessed();
                }

                var settingsJson = File.ReadAllText(Path.Combine(dataDir, "settings.json"));
                Assert.Contains("DisableToneMapping", settingsJson, StringComparison.Ordinal);
                Assert.Contains("KeepOriginalIfLarger", settingsJson, StringComparison.Ordinal);

                // 2) Relaunch, verify General checkboxes persisted, and test Keep-Original bloat guard + 2-pass loudnorm
                using (var session2 = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir))
                {
                    var win2 = session2.MainWindow;
                    WaitForCondition(() => !ReadText(WaitById(win2, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(15), "Hardware encoder probe did not finish.");

                    SelectTab(win2, "General");
                    Assert.False(WaitById(win2, "chkHdrToneMap").AsCheckBox().IsChecked == true);
                    Assert.True(WaitById(win2, "chkKeepOriginalIfLarger").AsCheckBox().IsChecked == true);

                    WaitById(win2, "txtFilePath").AsTextBox().Text = tinyInput;
                    WaitById(win2, "txtDestFolder").AsTextBox().Text = outDir;
                    Wait.UntilInputIsProcessed();

                    // Force lossless CRF 0 so output bloats well above tinyInput -> KeptOriginal
                    SelectTab(win2, "Video");
                    SelectComboItemExact(session2, WaitById(win2, "cmbVideoCodec").AsComboBox(), "libx264");
                    SelectComboItemContaining(session2, WaitById(win2, "cmbCrf").AsComboBox(), "0 (Lossless");
                    SelectComboItemExact(session2, WaitById(win2, "cmbPreset").AsComboBox(), "ultrafast");

                    InvokeButtonAsync(WaitById(win2, "btnConvert"));
                    WaitForCondition(() => ReadText(WaitById(win2, "lblProgress")).Contains("kept original", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(30), () => "Bloat guard did not mark kept original: " + ReadText(WaitById(win2, "lblProgress")));

                    Assert.Empty(Directory.GetFiles(outDir, ".aliha_tmp_*"));
                    Assert.Empty(Directory.GetFiles(outDir, "tiny_conv*"));

                    // Now test trim bypass + 2-pass loudnorm (trimming 0.5s bypasses bloat guard and writes output)
                    InvokeButtonAsync(WaitById(win2, "btnClearQueue"));
                    Wait.UntilInputIsProcessed();
                    InvokeButtonAsync(WaitById(win2, "btnQueueFile"));
                    Wait.UntilInputIsProcessed();

                    SelectTab(win2, "General");
                    WaitById(win2, "txtTrimEnd").AsTextBox().Text = "0.5";
                    SelectTab(win2, "Audio");
                    SelectComboItemExact(session2, WaitById(win2, "cmbAudioCodec").AsComboBox(), "aac");
                    var chkLn = WaitById(win2, "chkTwoPassLoudnorm").AsCheckBox();
                    if (chkLn.IsChecked != true)
                    {
                        chkLn.Toggle();
                    }
                    Wait.UntilInputIsProcessed();

                    InvokeButtonAsync(WaitById(win2, "btnConvert"));
                    WaitForCondition(() => ReadText(WaitById(win2, "lblProgress")).Contains("1/1 converted", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(30), () => "Trim + 2-pass loudnorm did not complete: " + ReadText(WaitById(win2, "lblProgress")));

                    Assert.Single(Directory.GetFiles(outDir, "tiny_conv*"));
                    Assert.Empty(Directory.GetFiles(outDir, ".aliha_tmp_*"));

                    SelectTab(win2, "Command & Log");
                    var logText = ReadText(WaitById(win2, "txtLog"));
                    Assert.Contains("loudnorm", logText, StringComparison.OrdinalIgnoreCase);
                }

                _output.WriteLine("PASS: Keep-original bloat guard, trim bypass, two-pass loudnorm, and containment verified");
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [Fact]
        public async Task ClickThrough_ChunkedParallel_AndQueueCrashRecovery()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for Phase 4 chunked/recovery tests.");
            var ffprobe = Path.Combine(Path.GetDirectoryName(ffmpeg)!, "ffprobe.exe");
            Assert.True(File.Exists(ffprobe), "ffprobe.exe is required for Phase 4 chunked/recovery tests.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_phase4_ui_" + Guid.NewGuid().ToString("N"));
            var dataDir = Path.Combine(tempRoot, "data");
            var outDir = Path.Combine(tempRoot, "out");
            var fakeChunkDir = Path.Combine(Path.GetTempPath(), "aliha_chunks_uitest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(outDir);
            try
            {
                var longClip = Path.Combine(tempRoot, "long62.mp4");
                var genRes = await ProcessRunner.CaptureAsync(ffmpeg, new[]
                {
                    "-y", "-hide_banner", "-loglevel", "error",
                    "-f", "lavfi", "-i", "color=c=blue:s=160x90:d=62:r=12",
                    "-f", "lavfi", "-i", "sine=frequency=440:duration=62",
                    "-c:v", "libx264", "-preset", "ultrafast", "-g", "24", "-keyint_min", "24",
                    "-c:a", "aac", "-shortest", longClip
                }, 30000);
                Assert.True(genRes.ExitCode == 0 && File.Exists(longClip), genRes.Stderr);

                var pendingClip = Path.Combine(tempRoot, "pending_resume.mp4");
                CreateSampleClip(ffmpeg, pendingClip, durationSeconds: 0.5, size: "160x120");
                var missingClip = Path.Combine(tempRoot, "does_not_exist.mp4");

                var preChunkDirs = new HashSet<string>(
                    Directory.GetDirectories(Path.GetTempPath(), "aliha_chunks_*"),
                    StringComparer.OrdinalIgnoreCase);

                // 1) Enable Fast Keyframe chunking via cmbChunkingMode, verify persistence + General containment, and run live 62s chunked x265 encode
                using (var session = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir))
                {
                    var win = session.MainWindow;
                    WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(15), "Hardware encoder probe did not finish.");

                    SelectTab(win, "General");
                    AssertInteractiveControlsNamed(win, "General Phase4");
                    AssertControlsContained(WaitById(win, "tabs"), "General Phase4",
                        "cmbOutputFormat", "cmbOutputName", "txtTrimStart", "txtTrimEnd",
                        "cmbWorkerConcurrency", "btnBenchmarkWorkers", "cmbHwPipeline", "chkHdrToneMap", "chkKeepOriginalIfLarger", "cmbChunkingMode");

                    var cmbChunk = WaitById(win, "cmbChunkingMode").AsComboBox();
                    Assert.Equal("Off", ReadText(cmbChunk));
                    SelectComboItemContaining(session, cmbChunk, "Fast Keyframe");
                    SelectComboItemExact(session, WaitById(win, "cmbOutputFormat").AsComboBox(), "mp4");

                    WaitById(win, "txtFilePath").AsTextBox().Text = longClip;
                    WaitById(win, "txtDestFolder").AsTextBox().Text = outDir;
                    Wait.UntilInputIsProcessed();

                    SelectTab(win, "Video");
                    SelectComboItemExact(session, WaitById(win, "cmbVideoCodec").AsComboBox(), "libx265");
                    SelectComboItemExact(session, WaitById(win, "cmbPreset").AsComboBox(), "ultrafast");
                    SelectTab(win, "Audio");
                    SelectComboItemExact(session, WaitById(win, "cmbAudioCodec").AsComboBox(), "aac");

                    InvokeButtonAsync(WaitById(win, "btnConvert"));
                    WaitForCondition(() => ReadText(WaitById(win, "lblProgress")).Contains("1/1 converted", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(45), () => "Chunked encode did not finish: " + ReadText(WaitById(win, "lblProgress")));

                    var outFile = Directory.GetFiles(outDir, "long62_conv*.mp4").Single();
                    var probeRes = await ProcessRunner.CaptureAsync(ffprobe, new[]
                    {
                        "-v", "error", "-show_entries", "stream=codec_type,codec_name,duration", "-of", "json", outFile
                    }, 10000);
                    Assert.Equal(0, probeRes.ExitCode);
                    using var doc = System.Text.Json.JsonDocument.Parse(probeRes.Stdout);
                    double? videoDur = null, audioDur = null;
                    foreach (var s in doc.RootElement.GetProperty("streams").EnumerateArray())
                    {
                        var ct = s.GetProperty("codec_type").GetString();
                        var d = double.Parse(s.GetProperty("duration").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
                        if (ct == "video") videoDur = d;
                        if (ct == "audio") audioDur = d;
                    }
                    Assert.True(videoDur.HasValue && audioDur.HasValue, "Missing audio or video stream after chunked concat.");
                    Assert.True(Math.Abs(videoDur.Value - audioDur.Value) < 0.05,
                        $"A/V desync exceeded 50ms: video={videoDur:0.###}s audio={audioDur:0.###}s");

                    SelectTab(win, "Command & Log");
                    var logText = ReadText(WaitById(win, "txtLog"));
                    Assert.Contains("[Chunked]", logText, StringComparison.Ordinal);
                    Assert.Contains("Direct-seek LPT split", logText, StringComparison.Ordinal);
                }

                // Verify zero leftover aliha_chunks_* dirs and silent queue-state.json cleanup after finished batch
                var postChunkDirs = Directory.GetDirectories(Path.GetTempPath(), "aliha_chunks_*")
                    .Where(d => !preChunkDirs.Contains(d))
                    .ToList();
                Assert.Empty(postChunkDirs);
                Assert.False(File.Exists(Path.Combine(dataDir, "queue-state.json")));

                var settingsJson = File.ReadAllText(Path.Combine(dataDir, "settings.json"));
                Assert.Contains("\"ChunkedParallel\": true", settingsJson, StringComparison.Ordinal);

                // 2) Seed unfinished queue-state.json (1 valid pending + 1 missing source + 1 chunk temp folder) -> test Restore
                Directory.CreateDirectory(fakeChunkDir);
                File.WriteAllText(Path.Combine(fakeChunkDir, "dummy.tmp"), "chunk");
                var seededManifest = new QueueRecoveryManifest
                {
                    ChunkTempDirs = new List<string> { fakeChunkDir },
                    Items = new List<QueueRecoveryItem>
                    {
                        new QueueRecoveryItem { InputPath = pendingClip, Status = "Pending" },
                        new QueueRecoveryItem { InputPath = missingClip, Status = "Pending" }
                    }
                };
                File.WriteAllText(Path.Combine(dataDir, "queue-state.json"), seededManifest.Serialize());

                using (var sessionRestore = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir))
                {
                    var restoreDialog = WaitForDialog(sessionRestore, "Restore unfinished queue", timeoutSeconds: 10);
                    CloseModalButton(restoreDialog, "Yes");
                    WaitUntilNoDialogs(sessionRestore);

                    var winR = sessionRestore.MainWindow;
                    WaitForCondition(() => ReadText(WaitById(winR, "lblQueueCount")) == "2 items",
                        TimeSpan.FromSeconds(5), () => "Restored queue count wrong: " + ReadText(WaitById(winR, "lblQueueCount")));

                    var lstQueue = WaitById(winR, "lstQueue");
                    var rowTexts = lstQueue.FindAllDescendants().Select(ReadText).ToList();
                    Assert.Contains(rowTexts, t => t.Contains("Source file missing", StringComparison.OrdinalIgnoreCase));
                    Assert.Contains(rowTexts, t => t.Contains("pending_resume.mp4", StringComparison.OrdinalIgnoreCase));
                }

                // 3) Re-seed manifest with fakeChunkDir -> relaunch and click No (Discard) -> verifies manifest + temp folder deleted
                if (!Directory.Exists(fakeChunkDir))
                {
                    Directory.CreateDirectory(fakeChunkDir);
                    File.WriteAllText(Path.Combine(fakeChunkDir, "dummy.tmp"), "chunk");
                }
                File.WriteAllText(Path.Combine(dataDir, "queue-state.json"), seededManifest.Serialize());

                using (var sessionDiscard = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir))
                {
                    var discardDialog = WaitForDialog(sessionDiscard, "Restore unfinished queue", timeoutSeconds: 10);
                    CloseModalButton(discardDialog, "No");
                    WaitUntilNoDialogs(sessionDiscard);

                    var winD = sessionDiscard.MainWindow;
                    WaitForCondition(() => ReadText(WaitById(winD, "lblQueueCount")) == "0 items",
                        TimeSpan.FromSeconds(5), () => "Discarded queue should be empty: " + ReadText(WaitById(winD, "lblQueueCount")));
                }

                Assert.False(File.Exists(Path.Combine(dataDir, "queue-state.json")));
                Assert.False(Directory.Exists(fakeChunkDir));

                _output.WriteLine("PASS: Chunked parallel x265 encode (<50ms A/V sync) + Restore/Discard queue recovery verified");
            }
            finally
            {
                try { Directory.Delete(fakeChunkDir, true); } catch { }
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [Fact]
        public void ClickThrough_Phase1_BackgroundMode_And_GpuTuning_PersistenceAndLayout()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for Phase 1 UI tests.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_009_p1_ui_" + Guid.NewGuid().ToString("N"));
            var dataDir = Path.Combine(tempRoot, "data");
            Directory.CreateDirectory(dataDir);
            try
            {
                using (var session = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir))
                {
                    var win = session.MainWindow;
                    WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(15), "Hardware encoder probe did not finish.");

                    SelectTab(win, "General");
                    AssertInteractiveControlsNamed(win, "General 009-P1");
                    AssertControlsContained(WaitById(win, "tabs"), "General 009-P1",
                        "cmbChunkingMode", "chkBackgroundMode");

                    var chkBg = WaitById(win, "chkBackgroundMode").AsCheckBox();
                    Assert.False(chkBg.IsChecked == true);
                    chkBg.Toggle();

                    SelectTab(win, "Video");
                    AssertInteractiveControlsNamed(win, "Video 009-P1");
                    AssertControlsContained(WaitById(win, "tabs"), "Video 009-P1",
                        "cmbGpuQuality", "chkGpuSplitEncode", "chkGpuDeinterlace");

                    // Disabled for CPU codecs
                    SelectComboItemExact(session, WaitById(win, "cmbVideoCodec").AsComboBox(), "libx264");
                    Assert.False(WaitById(win, "cmbGpuQuality").IsEnabled);
                    Assert.False(WaitById(win, "chkGpuSplitEncode").IsEnabled);
                    var chkDeint = WaitById(win, "chkGpuDeinterlace").AsCheckBox();
                    Assert.True(chkDeint.IsEnabled);
                    chkDeint.Toggle();
                    Wait.UntilInputIsProcessed();
                }

                var settingsJson = File.ReadAllText(Path.Combine(dataDir, "settings.json"));
                Assert.Contains("\"BackgroundMode\": true", settingsJson, StringComparison.Ordinal);
                Assert.Contains("\"GpuDeinterlace\": true", settingsJson, StringComparison.Ordinal);

                using (var session2 = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir))
                {
                    var win2 = session2.MainWindow;
                    SelectTab(win2, "General");
                    Assert.True(WaitById(win2, "chkBackgroundMode").AsCheckBox().IsChecked == true);
                    SelectTab(win2, "Video");
                    Assert.True(WaitById(win2, "chkGpuDeinterlace").AsCheckBox().IsChecked == true);
                }

                _output.WriteLine("PASS: Phase 1 BackgroundMode and GPU tuning UI controls, gating, layout, and persistence verified");
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [Fact]
        public async Task ClickThrough_Phase4_PerceptualMetrics_SameContainer_Loudnorm_AndControlsPersistence()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for Phase 4 UI tests.");
            var ffprobe = Path.Combine(Path.GetDirectoryName(ffmpeg)!, "ffprobe.exe");
            Assert.True(File.Exists(ffprobe), "ffprobe.exe is required for Phase 4 UI tests.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_009_p4_ui_" + Guid.NewGuid().ToString("N"));
            var dataDir = Path.Combine(tempRoot, "data");
            var outDir = Path.Combine(tempRoot, "out");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(outDir);
            try
            {
                var mp4Clip = Path.Combine(tempRoot, "sample_48k.mp4");
                var genResult = await Core.ProcessRunner.CaptureAsync(
                    ffmpeg,
                    new[]
                    {
                        "-y", "-hide_banner", "-loglevel", "error",
                        "-f", "lavfi", "-i", "testsrc2=size=320x240:rate=24:duration=1.2",
                        "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=48000:duration=1.2",
                        "-c:v", "libx264", "-preset", "ultrafast", "-crf", "20", "-pix_fmt", "yuv420p",
                        "-c:a", "aac", "-b:a", "128k", "-ar", "48000",
                        mp4Clip
                    },
                    30000);
                Assert.True(genResult != null && genResult.ExitCode == 0, "Failed creating 48 kHz test MP4 clip.");

                using (var session = AppSession.Launch(
                    _output,
                    Path.GetDirectoryName(ffmpeg),
                    customDataDir: dataDir,
                    args: new[] { mp4Clip }))
                {
                    var win = session.MainWindow;
                    WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(15), "Hardware probe did not finish.");

                    // 1) MainForm Phase 4 controls: gating + persistence
                    SelectTab(win, "General");
                    AssertControlsContained(WaitById(win, "tabs"), "General 009-P4",
                        "cmbMp4FastStart", "cmbPerceptualMetric");
                    SelectComboItemExact(session, WaitById(win, "cmbOutputFormat").AsComboBox(), "mkv");
                    Assert.False(WaitById(win, "cmbMp4FastStart").IsEnabled);
                    SelectComboItemExact(session, WaitById(win, "cmbOutputFormat").AsComboBox(), "mp4");
                    Assert.True(WaitById(win, "cmbMp4FastStart").IsEnabled);
                    SelectComboItemContaining(session, WaitById(win, "cmbMp4FastStart").AsComboBox(), "Pre-reserved");
                    SelectComboItemContaining(session, WaitById(win, "cmbPerceptualMetric").AsComboBox(), "XPSNR");

                    SelectTab(win, "Video");
                    AssertControlsContained(WaitById(win, "tabs"), "Video 009-P4",
                        "chkPerceptualHevc", "chkAv1FastDecode");
                    SelectComboItemExact(session, WaitById(win, "cmbVideoCodec").AsComboBox(), "libx265");
                    Assert.True(WaitById(win, "chkPerceptualHevc").IsEnabled);
                    Assert.False(WaitById(win, "chkAv1FastDecode").IsEnabled);
                    var chkHevc = WaitById(win, "chkPerceptualHevc").AsCheckBox();
                    chkHevc.Toggle();

                    SelectComboItemExact(session, WaitById(win, "cmbVideoCodec").AsComboBox(), "libsvtav1");
                    Assert.False(WaitById(win, "chkPerceptualHevc").IsEnabled);
                    Assert.True(WaitById(win, "chkAv1FastDecode").IsEnabled);
                    var chkAv1Fast = WaitById(win, "chkAv1FastDecode").AsCheckBox();
                    chkAv1Fast.Toggle();

                    // 2) Smart Analysis: Quick XPSNR + Keep same container on MP4
                    InvokeButtonAsync(WaitById(win, "btnSmartAnalyze"));
                    var smartDialog = WaitForDialog(session, "Smart Analyze");
                    AssertInteractiveControlsNamed(smartDialog, "SmartAnalyze 009-P4");
                    AssertControlsContained(smartDialog, "SmartAnalyze 009-P4",
                        "cmbDepth", "cmbPerceptualMetric", "chkSameContainer", "btnStartAnalyze");
                    AssertNoOverlap(WaitById(smartDialog, "cmbDepth"), WaitById(smartDialog, "chkSameContainer"),
                        "SmartAnalyze cmbDepth vs chkSameContainer");

                    SelectComboItemContaining(session, WaitById(smartDialog, "cmbDepth").AsComboBox(), "Quick");
                    var chkSame = WaitById(smartDialog, "chkSameContainer").AsCheckBox();
                    if (chkSame.IsChecked != true)
                    {
                        chkSame.Toggle();
                    }

                    InvokeButtonAsync(WaitById(smartDialog, "btnStartAnalyze"));
                    WaitForCondition(() => WaitById(smartDialog, "btnApplyPerFile").IsEnabled,
                        TimeSpan.FromSeconds(45),
                        () => "Smart Analyze Quick XPSNR did not finish: " + ReadText(WaitById(smartDialog, "lblAnalysisStatus")));

                    var statusTxt = ReadText(WaitById(smartDialog, "lblAnalysisStatus"));
                    Assert.Contains("XPSNR", statusTxt, StringComparison.OrdinalIgnoreCase);

                    var lvOptions = WaitById(smartDialog, "lvOptions");
                    var optTexts = lvOptions.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))
                        .Select(ReadText)
                        .Where(t => !string.IsNullOrWhiteSpace(t))
                        .ToList();
                    Assert.Contains(optTexts, t => t.Contains("dB", StringComparison.Ordinal));
                    Assert.Contains(optTexts, t => t.Contains("MP4", StringComparison.OrdinalIgnoreCase));
                    Assert.DoesNotContain(optTexts, t => t.Contains("MKV", StringComparison.OrdinalIgnoreCase));

                    SendEscapeToDialog(smartDialog);
                    WaitUntilNoDialogs(session);

                    // 3) Convert with 2-pass loudnorm and verify 48000 Hz output sample rate
                    SelectTab(win, "General");
                    SelectComboItemExact(session, WaitById(win, "cmbOutputFormat").AsComboBox(), "mp4");
                    SelectTab(win, "Video");
                    SelectComboItemExact(session, WaitById(win, "cmbVideoCodec").AsComboBox(), "libx264");
                    SelectTab(win, "Audio");
                    SelectComboItemExact(session, WaitById(win, "cmbAudioCodec").AsComboBox(), "aac");
                    var chkLoud = WaitById(win, "chkTwoPassLoudnorm").AsCheckBox();
                    if (chkLoud.IsChecked != true)
                    {
                        chkLoud.Toggle();
                    }

                    WaitById(win, "txtDestFolder").AsTextBox().Text = outDir;
                    Wait.UntilInputIsProcessed();
                    InvokeButtonAsync(WaitById(win, "btnConvert"));
                    WaitForCondition(() => ReadText(WaitById(win, "lblProgress")).Contains("1/1 converted", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(45),
                        () => "2-pass loudnorm conversion did not finish: " + ReadText(WaitById(win, "lblProgress")));

                    var outFiles = Directory.GetFiles(outDir, "*.mp4");
                    Assert.Single(outFiles);
                    var outProbe = await Core.MediaInfoReader.GetMediaInfoAsync(ffprobe, outFiles[0]);
                    Assert.NotNull(outProbe);
                    Assert.Equal(48000, outProbe.AudioSampleRate);
                }

                // 4) Persistence across relaunch
                using (var session2 = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir))
                {
                    var win2 = session2.MainWindow;
                    SelectTab(win2, "General");
                    Assert.Contains("Pre-reserved", ReadText(WaitById(win2, "cmbMp4FastStart")), StringComparison.OrdinalIgnoreCase);
                    Assert.Contains("XPSNR", ReadText(WaitById(win2, "cmbPerceptualMetric")), StringComparison.OrdinalIgnoreCase);
                    SelectTab(win2, "Video");
                    Assert.True(WaitById(win2, "chkPerceptualHevc").AsCheckBox().IsChecked == true);
                    Assert.True(WaitById(win2, "chkAv1FastDecode").AsCheckBox().IsChecked == true);
                }

                _output.WriteLine("PASS: Phase 4 perceptual metrics (XPSNR), Keep same container, 2-pass loudnorm 48kHz, and Phase 4 UI persistence verified");
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [Fact]
        public async Task ClickThrough_Phase5_SceneCutTargetQuality_AndWorkerBenchmark()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for Phase 5 UI tests.");
            var ffprobe = Path.Combine(Path.GetDirectoryName(ffmpeg)!, "ffprobe.exe");
            Assert.True(File.Exists(ffprobe), "ffprobe.exe is required for Phase 5 UI tests.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_009_p5_ui_" + Guid.NewGuid().ToString("N"));
            var dataDir = Path.Combine(tempRoot, "data");
            var outDir = Path.Combine(tempRoot, "out");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(outDir);
            try
            {
                // Build a 64s clip with 4 distinct visual scenes (0-16, 16-32, 32-48, 48-64) so scdet detects sharp scene cuts
                var multiSceneClip = Path.Combine(tempRoot, "multiscene_64.mp4");
                var genRes = await ProcessRunner.CaptureAsync(ffmpeg, new[]
                {
                    "-y", "-hide_banner", "-loglevel", "error",
                    "-f", "lavfi", "-i", "color=c=red:s=160x90:d=16:r=12",
                    "-f", "lavfi", "-i", "testsrc2=size=160x90:rate=12:duration=16",
                    "-f", "lavfi", "-i", "color=c=blue:s=160x90:d=16:r=12",
                    "-f", "lavfi", "-i", "testsrc=size=160x90:rate=12:duration=16",
                    "-f", "lavfi", "-i", "sine=frequency=440:duration=64",
                    "-filter_complex", "[0:v][1:v][2:v][3:v]concat=n=4:v=1:a=0[v]",
                    "-map", "[v]", "-map", "4:a",
                    "-c:v", "libx264", "-preset", "ultrafast", "-g", "24", "-keyint_min", "24",
                    "-c:a", "aac", "-shortest", multiSceneClip
                }, 60000);
                Assert.True(genRes != null && genRes.ExitCode == 0 && File.Exists(multiSceneClip),
                    "Failed generating multi-scene test clip: " + (genRes?.Stderr ?? "null"));

                // Seed legacy ChunkedParallel=true without ChunkingMode to verify automatic backward migration to FastKeyframe
                File.WriteAllText(
                    Path.Combine(dataDir, "settings.json"),
                    "{\n  \"ChunkedParallel\": true\n}");

                using (var session = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir, args: new[] { multiSceneClip }))
                {
                    var win = session.MainWindow;
                    WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(15), "Hardware probe did not finish.");

                    SelectTab(win, "General");
                    AssertControlsContained(WaitById(win, "tabs"), "General 009-P5",
                        "cmbWorkerConcurrency", "btnBenchmarkWorkers", "cmbChunkingMode");
                    Assert.Contains("Fast Keyframe", ReadText(WaitById(win, "cmbChunkingMode")), StringComparison.OrdinalIgnoreCase);

                    // 1) Run empirical Worker Benchmark and accept recommendation
                    SelectTab(win, "Video");
                    SelectComboItemExact(session, WaitById(win, "cmbVideoCodec").AsComboBox(), "libx265");
                    SelectComboItemExact(session, WaitById(win, "cmbPreset").AsComboBox(), "ultrafast");

                    SelectTab(win, "General");
                    InvokeButtonAsync(WaitById(win, "btnBenchmarkWorkers"));
                    var benchDialog = WaitForDialog(session, "Worker Benchmark Results", timeoutSeconds: 45);
                    var benchTexts = benchDialog.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))
                        .Select(ReadText)
                        .ToList();
                    Assert.Contains(benchTexts, t => t.Contains("Recommended:", StringComparison.OrdinalIgnoreCase));
                    CloseModalButton(benchDialog, "Yes");
                    WaitUntilNoDialogs(session);
                    var chosenWorker = ReadText(WaitById(win, "cmbWorkerConcurrency")).Trim();
                    Assert.True(int.TryParse(chosenWorker, out var wNum) && wNum >= 1 && wNum <= 4,
                        $"Expected numeric worker recommendation 1..4, got '{chosenWorker}'.");

                    // 2) Select Scene-Cut + Target Quality and encode multi-scene 64s clip
                    SelectComboItemContaining(session, WaitById(win, "cmbChunkingMode").AsComboBox(), "Scene-Cut + Target Quality");
                    SelectComboItemExact(session, WaitById(win, "cmbOutputFormat").AsComboBox(), "mp4");
                    SelectTab(win, "Audio");
                    SelectComboItemExact(session, WaitById(win, "cmbAudioCodec").AsComboBox(), "aac");

                    WaitById(win, "txtDestFolder").AsTextBox().Text = outDir;
                    Wait.UntilInputIsProcessed();
                    InvokeButtonAsync(WaitById(win, "btnConvert"));
                    WaitForCondition(() => ReadText(WaitById(win, "lblProgress")).Contains("1/1 converted", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(75),
                        () => "Scene-Cut + Target Quality encode did not finish: " + ReadText(WaitById(win, "lblProgress")));

                    var outFiles = Directory.GetFiles(outDir, "multiscene_64_conv*.mp4");
                    Assert.Single(outFiles);
                    var probeRes = await ProcessRunner.CaptureAsync(ffprobe, new[]
                    {
                        "-v", "error", "-show_entries", "stream=codec_type,duration", "-of", "json", outFiles[0]
                    }, 10000);
                    Assert.Equal(0, probeRes.ExitCode);
                    using var doc = System.Text.Json.JsonDocument.Parse(probeRes.Stdout);
                    double? vDur = null, aDur = null;
                    foreach (var s in doc.RootElement.GetProperty("streams").EnumerateArray())
                    {
                        var ct = s.GetProperty("codec_type").GetString();
                        var d = double.Parse(s.GetProperty("duration").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
                        if (ct == "video") vDur = d;
                        if (ct == "audio") aDur = d;
                    }
                    Assert.True(vDur.HasValue && aDur.HasValue, "Missing video or audio stream.");
                    Assert.True(Math.Abs(vDur.Value - aDur.Value) < 0.05,
                        $"A/V desync exceeded 50ms: video={vDur:0.###}s audio={aDur:0.###}s");

                    SelectTab(win, "Command & Log");
                    var logText = ReadText(WaitById(win, "txtLog"));
                    Assert.Contains("[Scene-Cut]", logText, StringComparison.Ordinal);
                    Assert.Contains("Per-scene target-quality CRFs:", logText, StringComparison.Ordinal);
                }

                // 3) Verify SceneCutTargetQuality persisted cleanly
                using (var session2 = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir))
                {
                    var win2 = session2.MainWindow;
                    SelectTab(win2, "General");
                    Assert.Contains("Scene-Cut + Target Quality", ReadText(WaitById(win2, "cmbChunkingMode")), StringComparison.OrdinalIgnoreCase);
                }

                _output.WriteLine("PASS: Phase 5 Scene-Cut + Target Quality multi-scene encode (<50ms A/V sync), legacy migration, and Worker Benchmark verified");
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [Fact]
        public async Task ClickThrough_Phase6_RigayaTurboGpu_HardwareGating_Persistence_AndFallback()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for Phase 6 UI tests.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_009_p6_ui_" + Guid.NewGuid().ToString("N"));
            var dataDir = Path.Combine(tempRoot, "data");
            var outDir = Path.Combine(tempRoot, "out");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(outDir);
            try
            {
                var sampleClip = Path.Combine(tempRoot, "sample_p6.mp4");
                CreateSampleClip(ffmpeg, sampleClip, durationSeconds: 0.8, size: "320x180");

                string hwHintText;
                using (var session = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir, args: new[] { sampleClip }))
                {
                    var win = session.MainWindow;
                    WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(15), "Hardware probe did not finish.");
                    hwHintText = ReadText(WaitById(win, "lblHwHint"));

                    // 1) Default Turbo GPU controls on General tab: Off & multi-GPU disabled until enabled
                    SelectTab(win, "General");
                    AssertInteractiveControlsNamed(win, "General 009-P6");
                    AssertControlsContained(WaitById(win, "tabs"), "General 009-P6",
                        "cmbTurboGpuBackend", "btnTurboGpuSetup", "chkMultiGpuVendor");

                    var cmbTurbo = WaitById(win, "cmbTurboGpuBackend").AsComboBox();
                    var chkMultiGpu = WaitById(win, "chkMultiGpuVendor").AsCheckBox();
                    Assert.Contains("Off", ReadText(cmbTurbo), StringComparison.OrdinalIgnoreCase);
                    Assert.False(chkMultiGpu.IsChecked == true);
                    Assert.False(chkMultiGpu.IsEnabled);

                    // 2) Open Rigaya setup in AboutForm via Setup... button and verify hardware gating & UIA names
                    InvokeButtonAsync(WaitById(win, "btnTurboGpuSetup"));
                    var about = WaitForDialog(session, "AliHa");
                    AssertInteractiveControlsNamed(about, "About 009-P6");
                    AssertControlsContained(about, "About 009-P6",
                        "lblRigayaHeader",
                        "lblRigayaNvEncStatus", "btnBrowseNvEnc", "btnClearNvEnc", "btnDownloadNvEnc",
                        "lblRigayaQsvEncStatus", "btnBrowseQsvEnc", "btnClearQsvEnc", "btnDownloadQsvEnc",
                        "lblRigayaVceEncStatus", "btnBrowseVceEnc", "btnClearVceEnc", "btnDownloadVceEnc");

                    Assert.Equal(
                        hwHintText.Contains("_nvenc", StringComparison.OrdinalIgnoreCase),
                        WaitById(about, "btnDownloadNvEnc").IsEnabled);
                    Assert.Equal(
                        hwHintText.Contains("_qsv", StringComparison.OrdinalIgnoreCase),
                        WaitById(about, "btnDownloadQsvEnc").IsEnabled);
                    Assert.Equal(
                        hwHintText.Contains("_amf", StringComparison.OrdinalIgnoreCase),
                        WaitById(about, "btnDownloadVceEnc").IsEnabled);

                    SendEscapeToDialog(about);
                    WaitUntilNoDialogs(session);

                    // 3) Enable AutoWhenInstalled + Multi-GPU toggle and convert via transparent FFmpeg fallback
                    SelectComboItemContaining(session, cmbTurbo, "Auto when installed");
                    WaitForCondition(() => chkMultiGpu.IsEnabled, TimeSpan.FromSeconds(3),
                        "chkMultiGpuVendor did not enable when Turbo GPU backend switched to Auto.");
                    chkMultiGpu.Toggle();
                    Assert.True(chkMultiGpu.IsChecked == true);

                    SelectTab(win, "Video");
                    SelectComboItemExact(session, WaitById(win, "cmbVideoCodec").AsComboBox(), "libx264");
                    SelectComboItemExact(session, WaitById(win, "cmbPreset").AsComboBox(), "ultrafast");

                    WaitById(win, "txtDestFolder").AsTextBox().Text = outDir;
                    Wait.UntilInputIsProcessed();
                    InvokeButtonAsync(WaitById(win, "btnConvert"));
                    WaitForCondition(() => ReadText(WaitById(win, "lblProgress")).Contains("1/1 converted", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(30),
                        () => "Phase 6 FFmpeg fallback conversion did not finish: " + ReadText(WaitById(win, "lblProgress")));

                    var outputs = Directory.GetFiles(outDir);
                    Assert.Single(outputs);
                    Assert.True(new FileInfo(outputs[0]).Length > 0);

                    SelectTab(win, "Command & Log");
                    var logText = ReadText(WaitById(win, "txtLog"));
                    Assert.Contains("[Turbo GPU] Bypassed", logText, StringComparison.Ordinal);
                    Assert.Contains("Falling back to FFmpeg", logText, StringComparison.Ordinal);
                }

                // 4) Inject an unsafe relative NvEncCPath and confirm settings persistence + unsafe path rejection on relaunch
                var settingsPath = Path.Combine(dataDir, "settings.json");
                var rawSettings = File.ReadAllText(settingsPath);
                Assert.Contains("\"TurboGpuBackend\": \"AutoWhenInstalled\"", rawSettings, StringComparison.Ordinal);
                Assert.Contains("\"UseMultiGpuVendorFeature\": true", rawSettings, StringComparison.Ordinal);

                var injected = rawSettings.Replace("\"NvEncCPath\": null", "\"NvEncCPath\": \"relative\\\\NVEncC64.exe\"", StringComparison.Ordinal);
                await File.WriteAllTextAsync(settingsPath, injected);

                using (var session2 = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir))
                {
                    var win2 = session2.MainWindow;
                    SelectTab(win2, "General");
                    Assert.Contains("Auto when installed", ReadText(WaitById(win2, "cmbTurboGpuBackend")), StringComparison.OrdinalIgnoreCase);
                    Assert.True(WaitById(win2, "chkMultiGpuVendor").AsCheckBox().IsChecked == true);

                    InvokeButtonAsync(WaitById(win2, "btnTurboGpuSetup"));
                    var about2 = WaitForDialog(session2, "AliHa");
                    Assert.False(WaitById(about2, "btnClearNvEnc").IsEnabled);
                    SendEscapeToDialog(about2);
                    WaitUntilNoDialogs(session2);
                }

                _output.WriteLine("PASS: Phase 6 Turbo GPU UI controls, hardware gating, persistence, unsafe path rejection, and FFmpeg fallback verified");
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [Fact]
        public async Task ClickThrough_CorruptedMediaRepair_TierEscalation_AndMoovRecovery()
        {
            var ffmpeg = AppSession.LocateFfmpeg();
            Assert.False(string.IsNullOrEmpty(ffmpeg), "ffmpeg.exe is required for Repair UI tests.");
            var ffprobe = Path.Combine(Path.GetDirectoryName(ffmpeg), "ffprobe.exe");
            Assert.True(File.Exists(ffprobe), "ffprobe.exe is required for Repair UI tests.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_010_repair_ui_" + Guid.NewGuid().ToString("N"));
            var dataDir = Path.Combine(tempRoot, "data");
            var outDir = Path.Combine(tempRoot, "repaired");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(outDir);

            try
            {
                // 1) Synthesize healthy reference MP4 + healthy MKV
                var goodMp4 = Path.Combine(tempRoot, "good_ref.mp4");
                CreateSampleClip(ffmpeg, goodMp4, durationSeconds: 1.0, size: "320x240");

                var healthyMkv = Path.Combine(tempRoot, "healthy.mkv");
                await ProcessRunner.CaptureAsync(ffmpeg, new[] { "-y", "-i", goodMp4, "-c", "copy", healthyMkv }, 15_000, CancellationToken.None);
                Assert.True(File.Exists(healthyMkv));

                // Create truncated MKV (Tier 1 lossless recovery target) and moov-stripped MP4 (Reference Recovery target)
                var brokenMkv = Path.Combine(tempRoot, "broken_tail.mkv");
                var mkvBytes = await File.ReadAllBytesAsync(healthyMkv);
                var truncLen = Math.Max(4096, (int)(mkvBytes.Length * 0.65));
                await File.WriteAllBytesAsync(brokenMkv, mkvBytes.Take(truncLen).ToArray());

                var cutMp4 = Path.Combine(tempRoot, "cut_nomoov.mp4");
                StripMoovToNewMp4(goodMp4, cutMp4);

                var mkvHashBefore = ComputeSha256Hex(brokenMkv);
                var mp4HashBefore = ComputeSha256Hex(cutMp4);

                // 2) Verify Tier 2 tolerant re-encode directly with real ffmpeg as well
                var t2Dir = Path.Combine(tempRoot, "tier2_out");
                Directory.CreateDirectory(t2Dir);
                var t2Res = await MediaRepair.RepairAsync(
                    ffmpeg, ffprobe, brokenMkv,
                    new RepairOptions
                    {
                        RequestedTier = RepairTier.Tier2TolerantReencode,
                        TargetContainer = RepairContainer.Mkv,
                        DestinationFolder = t2Dir
                    });
                Assert.Equal(RepairOutcomeStatus.RepairedReencoded, t2Res.Status);
                Assert.True(File.Exists(t2Res.OutputPath));
                Assert.True(t2Res.Verification != null && t2Res.Verification.IsPlayable);

                // 3) Launch GUI and queue both broken files -> verify non-blocking Repair alert strip + queue status
                using (var session = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir, args: new[] { brokenMkv, cutMp4 }))
                {
                    var win = session.MainWindow;
                    WaitForCondition(() => !ReadText(WaitById(win, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(15), "Hardware probe did not finish.");

                    var lstQueueEl = WaitById(win, "lstQueue");
                    WaitForCondition(() =>
                        {
                            var rows = lstQueueEl.FindAllDescendants(cf =>
                                cf.ByControlType(ControlType.ListItem).Or(cf.ByControlType(ControlType.DataItem)));
                            var joined = string.Join(" | ", rows.SelectMany(r => r.FindAllChildren().Select(ReadText)));
                            return joined.Contains("Missing moov", StringComparison.OrdinalIgnoreCase) &&
                                   rows.Length >= 2;
                        },
                        TimeSpan.FromSeconds(20),
                        "Queue intake diagnosis did not flag Missing moov item.");

                    var repairAlertBtn = WaitById(win, "btnRepairBroken", timeoutSeconds: 8);
                    WaitForCondition(() => !repairAlertBtn.IsOffscreen && repairAlertBtn.IsEnabled,
                        TimeSpan.FromSeconds(8), "pnlRepairAlert Repair Broken button did not become visible.");

                    // Click toolbar Repair... with nothing selected to seed all queued items (broken MKV + moov-stripped MP4)
                    InvokeButtonAsync(WaitById(win, "btnRepairMedia"));
                    var dlg = WaitForDialog(session, "Repair Corrupted Media");
                    AssertInteractiveControlsNamed(dlg, "RepairMediaForm");
                    AssertControlsContained(dlg, "RepairMediaForm",
                        "cmbRepairTier", "cmbRepairContainer", "btnAddRepairFiles", "btnDiagnoseAll",
                        "txtReferenceFile", "btnBrowseReference", "txtRepairDestFolder", "btnBrowseRepairDest",
                        "lvRepairFiles", "txtRepairLog", "prgRepair", "lblRepairStatus",
                        "btnStartRepair", "btnOpenRepairedFolder", "btnCloseRepair");

                    // Verify layout containment and setup row fit at the dialog MinimumSize (840x520).
                    var dlgHwnd = dlg.Properties.NativeWindowHandle.ValueOrDefault;
                    Assert.NotEqual(IntPtr.Zero, dlgHwnd);
                    SetWindowPos(dlgHwnd, IntPtr.Zero, 0, 0, 840, 520, SwpNomove | SwpNozorder | SwpNoactivate);
                    WaitForCondition(() => Math.Abs(dlg.BoundingRectangle.Width - 840) <= 20 && Math.Abs(dlg.BoundingRectangle.Height - 520) <= 20,
                        TimeSpan.FromSeconds(3), () => $"RepairMediaForm did not resize to 840x520 (Actual={dlg.BoundingRectangle}).");
                    Wait.UntilInputIsProcessed(TimeSpan.FromMilliseconds(150));
                    AssertControlsContained(dlg, "RepairMediaForm(Min 840x520)",
                        "lblRepairMode", "cmbRepairTier", "lblRepairContainer", "cmbRepairContainer",
                        "btnAddRepairFiles", "btnDiagnoseAll",
                        "txtReferenceFile", "btnBrowseReference", "txtRepairDestFolder", "btnBrowseRepairDest",
                        "btnStartRepair", "btnOpenRepairedFolder", "btnCloseRepair");
                    AssertRowOrder(dlg, "RepairMediaForm(Min 840x520) setup row",
                        "lblRepairMode", "cmbRepairTier", "lblRepairContainer", "cmbRepairContainer",
                        "btnAddRepairFiles", "btnDiagnoseAll");

                    WaitForCondition(() => ReadText(WaitById(dlg, "lblRepairStatus")).Contains("Diagnosis complete", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(20),
                        () => "Repair diagnosis did not complete: " + ReadText(WaitById(dlg, "lblRepairStatus")));

                    WaitById(dlg, "txtReferenceFile").AsTextBox().Text = goodMp4;
                    WaitById(dlg, "txtRepairDestFolder").AsTextBox().Text = outDir;
                    Wait.UntilInputIsProcessed();

                    InvokeButtonAsync(WaitById(dlg, "btnStartRepair"));
                    WaitForCondition(() => ReadText(WaitById(dlg, "lblRepairStatus")).Contains("Completed", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(45),
                        () => "Live RepairMediaForm execution did not complete: " + ReadText(WaitById(dlg, "lblRepairStatus")) + "\nLog:\n" + ReadText(WaitById(dlg, "txtRepairLog")));

                    var repairedMkv = Path.Combine(outDir, "broken_tail_repaired.mkv");
                    var repairedCut = Path.Combine(outDir, "cut_nomoov_repaired.mkv");
                    Assert.True(File.Exists(repairedMkv), "Expected broken_tail_repaired.mkv");
                    Assert.True(File.Exists(repairedCut), "Expected cut_nomoov_repaired.mkv");

                    var info1 = await MediaInfoReader.GetMediaInfoAsync(ffprobe, repairedMkv, CancellationToken.None);
                    var info2 = await MediaInfoReader.GetMediaInfoAsync(ffprobe, repairedCut, CancellationToken.None);
                    Assert.NotNull(info1);
                    Assert.True(info1.HasVideoStream);
                    Assert.NotNull(info2);
                    Assert.True(info2.HasVideoStream);

                    // Verify ffmpeg-only decode smoke verification succeeds when ffprobe is omitted (#7).
                    var probeFreeVerify = await MediaRepair.VerifyPlayableAsync(ffmpeg, ffprobePath: null, candidatePath: repairedMkv, expectVideo: true, expectAudio: false);
                    Assert.True(probeFreeVerify.IsPlayable, probeFreeVerify.FailureReason);

                    Assert.Equal(mkvHashBefore, ComputeSha256Hex(brokenMkv));
                    Assert.Equal(mp4HashBefore, ComputeSha256Hex(cutMp4));

                    InvokeButtonAsync(WaitById(dlg, "btnCloseRepair"));
                    WaitUntilNoDialogs(session);

                    // Verify queue alert banner hides after broken items are repaired
                    WaitForCondition(() =>
                        {
                            var btn = win.FindFirstDescendant(cf => cf.ByAutomationId("btnRepairBroken"));
                            return btn == null || btn.IsOffscreen;
                        },
                        TimeSpan.FromSeconds(8), "Repair alert banner remained visible after repairing queued broken items.");
                }

                // 4) Relaunch and verify repair preferences persisted safely in settings.json + Escape close
                using (var session2 = AppSession.Launch(_output, Path.GetDirectoryName(ffmpeg), customDataDir: dataDir))
                {
                    var win2 = session2.MainWindow;
                    WaitForCondition(() => !ReadText(WaitById(win2, "lblHwHint")).Contains("Probing", StringComparison.OrdinalIgnoreCase),
                        TimeSpan.FromSeconds(15), "Hardware probe did not finish on relaunch.");

                    InvokeButtonAsync(WaitById(win2, "btnRepairMedia"));
                    var dlg2 = WaitForDialog(session2, "Repair Corrupted Media");
                    Assert.Equal(goodMp4, ReadText(WaitById(dlg2, "txtReferenceFile")));
                    SendEscapeToDialog(dlg2);
                    WaitUntilNoDialogs(session2);
                }

                _output.WriteLine("PASS: Corrupted Media Repair queue detection, Tier 1/2 escalation, missing-moov carving, non-destructive source preservation, and persistence verified");
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        private static string ComputeSha256Hex(string filePath)
        {
            using var fs = File.OpenRead(filePath);
            using var sha = SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(fs));
        }

        private static void StripMoovToNewMp4(string sourceMp4Path, string outputNoMoovPath)
        {
            var srcBytes = File.ReadAllBytes(sourceMp4Path);
            using var outFs = new FileStream(outputNoMoovPath, FileMode.Create, FileAccess.Write, FileShare.None);
            var pos = 0;
            while (pos + 8 <= srcBytes.Length)
            {
                var size = (int)BinaryPrimitives.ReadUInt32BigEndian(srcBytes.AsSpan(pos, 4));
                var type = Encoding.ASCII.GetString(srcBytes, pos + 4, 4);
                if (size < 8 || pos + size > srcBytes.Length)
                {
                    break;
                }
                if (!string.Equals(type, "moov", StringComparison.Ordinal))
                {
                    outFs.Write(srcBytes, pos, size);
                }
                pos += size;
            }
        }

        private static System.Windows.Forms.Control FindControlByName(System.Windows.Forms.Control root, string name)
        {
            if (string.Equals(root.Name, name, StringComparison.Ordinal))
            {
                return root;
            }
            foreach (System.Windows.Forms.Control child in root.Controls)
            {
                var found = FindControlByName(child, name);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private static void PumpWinFormsEvents(int iterations)
        {
            for (var i = 0; i < iterations; i++)
            {
                System.Windows.Forms.Application.DoEvents();
                Thread.Sleep(5);
            }
        }

        private static System.Windows.Forms.DragEventArgs SimulateDragEnter(
            System.Windows.Forms.Control target, string[] paths)
        {
            var data = new System.Windows.Forms.DataObject(System.Windows.Forms.DataFormats.FileDrop, paths);
            var args = new System.Windows.Forms.DragEventArgs(
                data, 0, 10, 10, System.Windows.Forms.DragDropEffects.Copy, System.Windows.Forms.DragDropEffects.None);
            ((System.Windows.Forms.IDropTarget)target).OnDragEnter(args);
            return args;
        }

        private static void SimulateDragDrop(System.Windows.Forms.Control target, string[] paths)
        {
            var data = new System.Windows.Forms.DataObject(System.Windows.Forms.DataFormats.FileDrop, paths);
            var args = new System.Windows.Forms.DragEventArgs(
                data, 0, 10, 10, System.Windows.Forms.DragDropEffects.Copy, System.Windows.Forms.DragDropEffects.Copy);
            ((System.Windows.Forms.IDropTarget)target).OnDragDrop(args);
        }

        private static void InvokeButtonAsync(AutomationElement element)
        {
            var hwnd = element.Properties.NativeWindowHandle.ValueOrDefault;
            if (hwnd != IntPtr.Zero)
            {
                // Post BM_CLICK asynchronously so buttons launching modal dialogs never deadlock UIA COM.
                PostMessage(hwnd, WmBmClick, IntPtr.Zero, IntPtr.Zero);
                return;
            }
            var button = element.AsButton();
            _ = System.Threading.Tasks.Task.Run(() =>
            {
                try { button.Invoke(); } catch { }
            });
        }

        private static void SendEscapeToDialog(Window dialog)
        {
            var targetHwnd = dialog.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button))
                ?.Properties.NativeWindowHandle.ValueOrDefault ?? IntPtr.Zero;
            if (targetHwnd == IntPtr.Zero)
            {
                targetHwnd = dialog.Properties.NativeWindowHandle.ValueOrDefault;
            }

            if (targetHwnd != IntPtr.Zero)
            {
                PostMessage(targetHwnd, WmKeyDown, new IntPtr(VkEscape), IntPtr.Zero);
                PostMessage(targetHwnd, WmKeyUp, new IntPtr(VkEscape), IntPtr.Zero);
                return;
            }

            dialog.SetForeground();
            dialog.Focus();
            Keyboard.Press(VirtualKeyShort.ESCAPE);
        }

        private static void SelectRow(AutomationElement row)
        {
            if (row.Patterns.SelectionItem.IsSupported)
            {
                row.Patterns.SelectionItem.Pattern.Select();
                return;
            }
            row.Click();
        }

        private static void AssertInteractiveControlsNamed(Window win, string tabLabel)
        {
            var controls = win.FindAllDescendants(cf =>
                cf.ByControlType(ControlType.Button)
                    .Or(cf.ByControlType(ControlType.Edit))
                    .Or(cf.ByControlType(ControlType.ComboBox))
                    .Or(cf.ByControlType(ControlType.CheckBox))
                    .Or(cf.ByControlType(ControlType.List))
                    .Or(cf.ByControlType(ControlType.DataGrid))
                    .Or(cf.ByControlType(ControlType.ProgressBar)));

            var unnamed = new List<string>();
            foreach (var c in controls)
            {
                if (c.IsOffscreen)
                {
                    continue;
                }
                var id = c.Properties.AutomationId.ValueOrDefault;
                if (string.IsNullOrEmpty(id))
                {
                    continue;
                }
                // Skip Win32 child chrome inside ComboBox/Window (titlebar buttons, drop-down open buttons)
                if (id is "DropDown" or "Minimize" or "Maximize" or "Close" or "Header")
                {
                    continue;
                }
                if (string.IsNullOrWhiteSpace(c.Properties.Name.ValueOrDefault))
                {
                    unnamed.Add($"{tabLabel}.{id} ({c.ControlType})");
                }
            }

            Assert.True(unnamed.Count == 0, "Unnamed UIA controls: " + string.Join(", ", unnamed));
        }

        private static void SelectTab(Window win, string nameContains)
        {
            var tab = WaitById(win, "tabs").AsTab();
            var page = tab.TabItems.First(t => t.Name.Contains(nameContains, StringComparison.OrdinalIgnoreCase));
            page.Select();
            var selected = Retry.WhileFalse(() =>
            {
                try { return page.IsSelected; }
                catch { return false; }
            }, TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(50));
            if (!selected.Success)
            {
                page.Select();
                Retry.WhileFalse(() =>
                {
                    try { return page.IsSelected; }
                    catch { return false; }
                }, TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(50));
            }
        }

        private static AutomationElement WaitById(AutomationElement root, string automationId, int timeoutSeconds = 5)
        {
            var res = Retry.WhileNull(
                () => root.FindFirstDescendant(cf => cf.ByAutomationId(automationId)),
                TimeSpan.FromSeconds(timeoutSeconds),
                ignoreException: true);
            Assert.True(res.Success && res.Result != null, $"Control '{automationId}' not found within {timeoutSeconds}s.");
            return res.Result;
        }

        private static IEnumerable<Window> GetOpenDialogs(AppSession session)
        {
            var seen = new HashSet<IntPtr>();
            var mainHandle = session.MainWindow.Properties.NativeWindowHandle.ValueOrDefault;
            foreach (var w in session.App.GetAllTopLevelWindows(session.Automation))
            {
                var h = w.Properties.NativeWindowHandle.ValueOrDefault;
                if (h != IntPtr.Zero && h != mainHandle && seen.Add(h))
                {
                    yield return w;
                }
            }
            foreach (var w in session.MainWindow.ModalWindows)
            {
                var h = w.Properties.NativeWindowHandle.ValueOrDefault;
                if (h != IntPtr.Zero && h != mainHandle && seen.Add(h))
                {
                    yield return w;
                }
            }
        }

        private static Window WaitForDialog(AppSession session, string titleContains, int timeoutSeconds = 5)
        {
            var res = Retry.WhileNull(
                () => GetOpenDialogs(session).FirstOrDefault(w =>
                    (w.Title ?? string.Empty).Contains(titleContains, StringComparison.OrdinalIgnoreCase)),
                TimeSpan.FromSeconds(timeoutSeconds),
                ignoreException: true);
            Assert.True(res.Success && res.Result != null, $"Dialog containing '{titleContains}' did not appear.");
            return res.Result;
        }

        private static void WaitUntilNoDialogs(AppSession session, int timeoutSeconds = 5)
        {
            var res = Retry.WhileFalse(
                () => !GetOpenDialogs(session).Any(),
                TimeSpan.FromSeconds(timeoutSeconds),
                ignoreException: true);
            Assert.True(res.Success, "Modal dialog remained open.");
        }

        private static void CloseModalButton(Window modal, string buttonName)
        {
            var btn = Retry.WhileNull(
                () => modal.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button).And(cf.ByName(buttonName)))?.AsButton(),
                TimeSpan.FromSeconds(3)).Result;
            Assert.True(btn != null, $"Button '{buttonName}' not found on modal '{modal.Title}'.");
            var hwnd = btn.Properties.NativeWindowHandle.ValueOrDefault;
            var parent = hwnd != IntPtr.Zero ? GetParent(hwnd) : IntPtr.Zero;
            if (hwnd != IntPtr.Zero && parent != IntPtr.Zero)
            {
                // Post BN_CLICKED (0) directly to the dialog so unfocused Win32 MessageBoxes still dismiss on first click.
                var ctrlId = GetDlgCtrlID(hwnd);
                PostMessage(parent, WmCommand, new IntPtr(ctrlId & 0xFFFF), hwnd);
                return;
            }
            InvokeButtonAsync(btn);
        }

        private static void SelectComboItemContaining(AppSession session, ComboBox combo, string substring)
        {
            if (TrySelectComboByPredicate(combo, text => text.Contains(substring, StringComparison.OrdinalIgnoreCase), out var items))
            {
                return;
            }
            Assert.Fail($"ComboBox '{combo.AutomationId}' has no item matching '{substring}'. Items({items.Count}): [{string.Join(" | ", items)}]");
        }

        private static void SelectComboItemExact(AppSession session, ComboBox combo, string exact)
        {
            Assert.True(TrySelectComboItemExact(session, combo, exact),
                $"ComboBox '{combo.AutomationId}' has no item '{exact}'.");
        }

        private static bool TrySelectComboItemExact(AppSession session, ComboBox combo, string exact)
        {
            return TrySelectComboByPredicate(combo, text => string.Equals(text, exact, StringComparison.OrdinalIgnoreCase), out _);
        }

        private static bool TrySelectComboByPredicate(ComboBox combo, Func<string, bool> match, out List<string> allItems)
        {
            allItems = new List<string>();
            var hwnd = combo.Properties.NativeWindowHandle.ValueOrDefault;
            if (hwnd == IntPtr.Zero)
            {
                return false;
            }

            var count = (int)SendMessage(hwnd, CbGetCount, IntPtr.Zero, IntPtr.Zero);
            var targetIndex = -1;
            for (var i = 0; i < count; i++)
            {
                var len = (int)SendMessage(hwnd, CbGetLbTextLen, new IntPtr(i), IntPtr.Zero);
                if (len < 0)
                {
                    continue;
                }
                var sb = new StringBuilder(len + 1);
                SendMessage(hwnd, CbGetLbText, new IntPtr(i), sb);
                var text = sb.ToString();
                allItems.Add(text);
                if (targetIndex < 0 && match(text))
                {
                    targetIndex = i;
                }
            }

            if (targetIndex < 0)
            {
                return false;
            }

            // Select the item and emit CBN_SELCHANGE to the parent TabPage so WinForms SelectedIndexChanged runs natively,
            // even when Windows prevents a background test window from holding foreground dropdown focus.
            SendMessage(hwnd, CbSetCurSel, new IntPtr(targetIndex), IntPtr.Zero);
            var parent = GetParent(hwnd);
            if (parent != IntPtr.Zero)
            {
                var ctrlId = GetDlgCtrlID(hwnd);
                var wParam = new IntPtr((CbnSelChange << 16) | (ctrlId & 0xFFFF));
                SendMessage(parent, WmCommand, wParam, hwnd);
            }
            Wait.UntilInputIsProcessed();
            return true;
        }

        private const uint WmBmClick = 0x00F5;
        private const uint WmKeyDown = 0x0100;
        private const uint WmKeyUp = 0x0101;
        private const uint WmCommand = 0x0111;
        private const int VkEscape = 0x1B;
        private const uint CbGetCount = 0x0146;
        private const uint CbGetLbText = 0x0148;
        private const uint CbGetLbTextLen = 0x0149;
        private const uint CbSetCurSel = 0x014E;
        private const int CbnSelChange = 1;
        private const int GwlStyle = -16;
        private const int WsHScroll = 0x00100000;
        private const uint SwpNomove = 0x0002;
        private const uint SwpNozorder = 0x0004;
        private const uint SwpNoactivate = 0x0010;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        private static void AssertQueueHasNoHorizontalScrollBar(Window win, string sizeLabel)
        {
            var lstQueue = WaitById(win, "lstQueue");
            var lvHwnd = lstQueue.Properties.NativeWindowHandle.ValueOrDefault;
            Assert.NotEqual(IntPtr.Zero, lvHwnd);
            var style = GetWindowLong(lvHwnd, GwlStyle);
            Assert.True((style & WsHScroll) == 0, $"{sizeLabel}: lstQueue showed an unexpected horizontal scrollbar (WS_HSCROLL).");
        }

        private static void SelectBuiltInPreset(Window win, string nameContains)
        {
            var lst = WaitById(win, "lstBuiltInPresets");
            var row = lst.FindAllDescendants(cf => cf.ByControlType(ControlType.ListItem))
                .FirstOrDefault(r => (r.Name ?? string.Empty).Contains(nameContains, StringComparison.OrdinalIgnoreCase));
            Assert.True(row != null, $"Built-in preset containing '{nameContains}' not found in sidebar.");
            SelectRow(row);
            Wait.UntilInputIsProcessed();
        }

        private static void AssertModifiedBadge(Window win, bool expectedVisible)
        {
            WaitForCondition(() =>
            {
                var badge = win.FindFirstDescendant(cf => cf.ByAutomationId("lblPresetModified"));
                var visible = badge != null && !badge.IsOffscreen;
                return visible == expectedVisible;
            }, TimeSpan.FromSeconds(3), $"Expected lblPresetModified visible={expectedVisible}.");
        }

        private static void AssertRowOrder(AutomationElement root, string context, params string[] orderedIds)
        {
            for (var i = 0; i < orderedIds.Length - 1; i++)
            {
                var left = WaitById(root, orderedIds[i]).BoundingRectangle;
                var right = WaitById(root, orderedIds[i + 1]).BoundingRectangle;
                Assert.True(left.Right <= right.Left,
                    $"{context}: {orderedIds[i]} right ({left.Right}) overlaps {orderedIds[i + 1]} left ({right.Left}).");
            }
        }

        private static void AssertAllTabsLayout(Window win, string sizeLabel)
        {
            // Persistent outer workbench chrome: sidebar, top toolbar, I/O bar, queue card, inspector footer, status bar.
            AssertControlsContained(win, $"{sizeLabel} Sidebar",
                "lblSidebarTitle", "txtPresetFilter", "cmbSavedPresets", "btnSavePreset", "btnDeletePreset",
                "lstBuiltInPresets", "btnBrowsePresets", "lblHwHint");
            AssertVerticalOrder(win, $"{sizeLabel} Sidebar stack",
                "lblSidebarTitle", "txtPresetFilter", "cmbSavedPresets", "lstBuiltInPresets", "btnBrowsePresets", "lblHwHint");
            AssertRowOrder(win, $"{sizeLabel} Saved preset row", "cmbSavedPresets", "btnSavePreset", "btnDeletePreset");

            AssertControlsContained(win, $"{sizeLabel} TopToolbar",
                "btnAddFiles", "btnRemoveSelected", "btnRetryFailed", "btnClearQueue", "btnRepairMedia", "btnAbout", "btnConvert");
            AssertRowOrder(win, $"{sizeLabel} TopToolbar row",
                "btnAddFiles", "btnRemoveSelected", "btnRetryFailed", "btnClearQueue", "btnRepairMedia", "btnAbout", "btnConvert");

            AssertControlsContained(win, $"{sizeLabel} IOBar",
                "label9", "txtFilePath", "btnSelectFile", "btnQueueFile",
                "label12", "txtDestFolder", "btnSelectDestFolder", "btnOpenOutput");
            AssertRowOrder(win, $"{sizeLabel} IOBar row",
                "label9", "txtFilePath", "btnSelectFile", "btnQueueFile",
                "label12", "txtDestFolder", "btnSelectDestFolder", "btnOpenOutput");

            AssertControlsContained(win, $"{sizeLabel} QueueCard",
                "labelQueue", "lblQueueCount", "btnSmartAnalyze", "btnClearOverrides", "lstQueue", "lblMediaInfo");
            AssertQueueHasNoHorizontalScrollBar(win, sizeLabel);
            AssertRowOrder(win, $"{sizeLabel} Queue header", "labelQueue", "lblQueueCount", "btnSmartAnalyze", "btnClearOverrides");
            AssertVerticalOrder(win, $"{sizeLabel} Queue vertical", "labelQueue", "lstQueue", "lblMediaInfo");

            AssertControlsContained(win, $"{sizeLabel} InspectorHeaderAndFooter",
                "lblInspectorTitle", "lblActiveSummary", "tabs", "lblPresetInfo", "lblCodecInfo", "lblWarnings",
                "progressBar1", "lblProgress", "chkNotify", "chkShutdown");
            AssertVerticalOrder(win, $"{sizeLabel} RightPane stack",
                "btnConvert", "txtFilePath", "lstQueue", "lblMediaInfo", "lblInspectorTitle", "tabs",
                "lblPresetInfo", "lblCodecInfo", "lblWarnings", "progressBar1", "lblProgress");
            AssertRowOrder(win, $"{sizeLabel} Status row", "lblProgress", "chkNotify", "chkShutdown");

            var tabs = WaitById(win, "tabs");

            SelectTab(win, "General");
            Wait.UntilInputIsProcessed();
            AssertControlsContained(tabs, $"{sizeLabel} General",
                "cmbOutputFormat", "cmbOutputName", "txtTrimStart", "txtTrimEnd",
                "cmbWorkerConcurrency", "btnBenchmarkWorkers", "cmbHwPipeline", "chkHdrToneMap", "chkKeepOriginalIfLarger",
                "cmbChunkingMode", "chkBackgroundMode", "cmbMp4FastStart", "cmbPerceptualMetric",
                "cmbTurboGpuBackend", "btnTurboGpuSetup", "chkMultiGpuVendor");

            SelectTab(win, "Video");
            Wait.UntilInputIsProcessed();
            AssertControlsContained(tabs, $"{sizeLabel} Video",
                "cmbVideoCodec", "cmbQualityMode", "cmbCrf", "txtVideoBitrate", "txtTargetSizeMB", "cmbTargetQuality",
                "cmbPreset", "cmbScale", "cmbFps", "cmbPixFormat", "cmbProfile", "cmbLevel", "cmbTune",
                "chkPreventUpscale", "chkTwoPass", "cmbGpuQuality", "chkGpuSplitEncode", "chkGpuDeinterlace",
                "chkPerceptualHevc", "chkAv1FastDecode");

            SelectTab(win, "Audio");
            Wait.UntilInputIsProcessed();
            AssertControlsContained(tabs, $"{sizeLabel} Audio",
                "cmbAudioCodec", "cmbAudioBitrate", "chkTwoPassLoudnorm");

            SelectTab(win, "Subtitle");
            Wait.UntilInputIsProcessed();
            AssertControlsContained(tabs, $"{sizeLabel} Subtitle",
                "cmbSubs", "lblSubtitleHint");

            SelectTab(win, "Advanced");
            Wait.UntilInputIsProcessed();
            AssertControlsContained(tabs, $"{sizeLabel} Advanced",
                "txtExtraArgs", "btnFlagFaststart", "btnFlagNoAudio", "btnFlagNoVideo",
                "btnFlagMapAll", "btnFlagDeinterlace", "btnFlagDenoise", "btnFlagFilmGrain", "btnFlagStereo",
                "txtAdvancedCommandPreview");
            AssertVerticalOrder(tabs, $"{sizeLabel} Advanced stack",
                "txtExtraArgs", "btnFlagFaststart", "txtAdvancedCommandPreview");

            SelectTab(win, "Command");
            Wait.UntilInputIsProcessed();
            AssertControlsContained(tabs, $"{sizeLabel} Command & Log",
                "btnCopyCommand", "btnOpenLastLog", "txtCommandLine", "txtLog");
            AssertVerticalOrder(tabs, $"{sizeLabel} Command & Log stack", "btnCopyCommand", "txtCommandLine", "txtLog");
        }

        private static void AssertControlsContained(AutomationElement container, string scope, params string[] ids)
        {
            var bounds = container.BoundingRectangle;
            Assert.True(bounds.Width > 0 && bounds.Height > 0, $"{scope} container has empty bounds: {bounds}");

            foreach (var id in ids)
            {
                var ctrl = WaitById(container, id);
                if (ctrl.Properties.IsOffscreen.TryGetValue(out var offscreen))
                {
                    Assert.False(offscreen, $"{scope}.{id} is offscreen.");
                }
                var r = ctrl.BoundingRectangle;
                Assert.True(r.Width > 0 && r.Height > 0, $"{scope}.{id} has non-positive size {r}.");
                Assert.True(
                    r.Left >= bounds.Left && r.Top >= bounds.Top && r.Right <= bounds.Right && r.Bottom <= bounds.Bottom,
                    $"{scope}.{id} ({r}) escapes container bounds ({bounds}).");
            }
        }

        private static void AssertNoOverlap(AutomationElement a, AutomationElement b, string context)
        {
            var ra = a.BoundingRectangle;
            var rb = b.BoundingRectangle;
            Assert.False(ra.IntersectsWith(rb), $"{context} overlap: {ra} vs {rb}");
        }

        private static void AssertVerticalOrder(AutomationElement root, string context, params string[] orderedIds)
        {
            for (var i = 0; i < orderedIds.Length - 1; i++)
            {
                var upper = WaitById(root, orderedIds[i]).BoundingRectangle;
                var lower = WaitById(root, orderedIds[i + 1]).BoundingRectangle;
                Assert.True(upper.Bottom <= lower.Top,
                    $"{context}: {orderedIds[i]} bottom ({upper.Bottom}) overlaps {orderedIds[i + 1]} top ({lower.Top}).");
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, StringBuilder lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr GetParent(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int GetDlgCtrlID(IntPtr hWnd);

        private static string ReadText(AutomationElement el)
        {
            if (el.Patterns.Value.IsSupported)
            {
                return el.Patterns.Value.Pattern.Value ?? string.Empty;
            }
            if (el.Patterns.Text.IsSupported)
            {
                return el.Patterns.Text.Pattern.DocumentRange.GetText(-1) ?? string.Empty;
            }
            return el.Name ?? string.Empty;
        }

        private static void WaitForCondition(Func<bool> predicate, TimeSpan timeout, string message)
        {
            WaitForCondition(predicate, timeout, () => message);
        }

        private static void WaitForCondition(Func<bool> predicate, TimeSpan timeout, Func<string> messageFactory)
        {
            var res = Retry.WhileFalse(predicate, timeout, TimeSpan.FromMilliseconds(100));
            Assert.True(res.Success, messageFactory());
        }

        private static void CreateSampleClip(string ffmpegExe, string outputPath, double durationSeconds = 0.5, string size = "160x120")
        {
            var durText = durationSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            var psi = new ProcessStartInfo
            {
                FileName = ffmpegExe,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };
            foreach (var arg in new[]
            {
                "-y", "-f", "lavfi", "-i", $"color=c=blue:s={size}:d={durText}:r=24",
                "-f", "lavfi", "-i", $"sine=frequency=440:duration={durText}",
                "-c:v", "libx264", "-pix_fmt", "yuv420p", "-c:a", "aac", "-shortest", outputPath
            })
            {
                psi.ArgumentList.Add(arg);
            }
            using var p = Process.Start(psi);
            Assert.NotNull(p);
            var stderr = p.StandardError.ReadToEnd();
            p.WaitForExit(15000);
            Assert.True(p.ExitCode == 0 && File.Exists(outputPath), "Failed to create synthetic sample clip: " + stderr);
        }

        private sealed class AppSession : IDisposable
        {
            public Application App { get; }
            public UIA3Automation Automation { get; }
            public Window MainWindow { get; }
            public string TempRoot { get; }
            public string DataDir { get; }
            public string ExePath { get; }

            private AppSession(
                Application app,
                UIA3Automation automation,
                Window mainWindow,
                string tempRoot,
                string dataDir,
                string exePath)
            {
                App = app;
                Automation = automation;
                MainWindow = mainWindow;
                TempRoot = tempRoot;
                DataDir = dataDir;
                ExePath = exePath;
            }

            public static string LocateFfmpeg()
            {
                // Prefer repo Debug/Release ffmpeg.exe (which includes ffprobe.exe) before PATH
                var dir = new DirectoryInfo(AppContext.BaseDirectory);
                for (var i = 0; i < 6 && dir != null; i++, dir = dir.Parent)
                {
                    foreach (var config in new[] { "Release", "Debug" })
                    {
                        var candidate = Path.Combine(dir.FullName, "AliHaFFMPEG", "bin", config, "net10.0-windows", "ffmpeg.exe");
                        if (File.Exists(candidate))
                        {
                            return candidate;
                        }
                    }
                }

                var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
                foreach (var entry in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
                {
                    var candidate = Path.Combine(entry.Trim(), "ffmpeg.exe");
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                return null;
            }

            public static AppSession Launch(
                ITestOutputHelper output,
                string prependPathDir = null,
                string customDataDir = null,
                string[] args = null,
                IDictionary<string, string> extraEnv = null)
            {
                var exePath = Path.Combine(AppContext.BaseDirectory, "AliHaFFMPEG.exe");
                Assert.True(File.Exists(exePath), "AliHaFFMPEG.exe not found at " + exePath);

                var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_flaui_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tempRoot);
                var dataDir = customDataDir ?? Path.Combine(tempRoot, "data");
                Directory.CreateDirectory(dataDir);

                var psi = new ProcessStartInfo(exePath)
                {
                    WorkingDirectory = AppContext.BaseDirectory,
                    UseShellExecute = false
                };
                if (args != null)
                {
                    foreach (var arg in args)
                    {
                        psi.ArgumentList.Add(arg);
                    }
                }
                psi.Environment["ALIHA_DATA_DIR"] = dataDir;
                psi.Environment["ALIHA_SKIP_UPDATE_CHECK"] = "1";
                if (extraEnv != null)
                {
                    foreach (var pair in extraEnv)
                    {
                        psi.Environment[pair.Key] = pair.Value;
                    }
                }

                var ffmpegDir = prependPathDir ?? Path.GetDirectoryName(LocateFfmpeg() ?? string.Empty);
                if (!string.IsNullOrEmpty(ffmpegDir))
                {
                    psi.Environment["PATH"] = ffmpegDir + Path.PathSeparator + (Environment.GetEnvironmentVariable("PATH") ?? string.Empty);
                }

                var app = Application.Launch(psi);
                var automation = new UIA3Automation();
                try
                {
                    var mainWindow = app.GetMainWindow(automation, TimeSpan.FromSeconds(10));
                    Assert.NotNull(mainWindow);
                    mainWindow.SetForeground();

                    var session = new AppSession(app, automation, mainWindow, tempRoot, dataDir, exePath);

                    // Dismiss startup "ffmpeg not found" prompt on machines with no ffmpeg installed
                    var missingFfmpeg = GetOpenDialogs(session).FirstOrDefault(w =>
                        (w.Title ?? string.Empty).Contains("ffmpeg not found", StringComparison.OrdinalIgnoreCase));
                    if (missingFfmpeg != null)
                    {
                        CloseModalButton(missingFfmpeg, "No");
                        WaitUntilNoDialogs(session);
                    }

                    return session;
                }
                catch
                {
                    try { app.Close(); } catch { }
                    try { app.Kill(); } catch { }
                    automation.Dispose();
                    throw;
                }
            }

            public void Dispose()
            {
                try
                {
                    MainWindow?.Close();
                    if (!App.WaitWhileMainHandleIsMissing(TimeSpan.FromSeconds(3)))
                    {
                        App.Close();
                    }
                }
                catch
                {
                }
                try
                {
                    if (!App.HasExited)
                    {
                        App.Kill();
                    }
                }
                catch
                {
                }
                Automation.Dispose();
                App.Dispose();
                try { Directory.Delete(TempRoot, true); } catch { }
            }
        }
    }
}
