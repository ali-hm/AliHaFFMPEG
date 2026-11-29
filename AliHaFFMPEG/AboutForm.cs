using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AliHaFFMPEG.Core;
using Microsoft.Win32;

namespace AliHaFFMPEG
{
    /// <summary>About box: version, author, ffmpeg info, update check and ffmpeg download.</summary>
    public partial class AboutForm : Form
    {
        private readonly string _installDirectory;
        private readonly string _repository;
        private readonly Action _onToolsChanged;
        private readonly Func<bool> _isConversionRunning;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        private UpdateInfo _update;
        private bool _busy;
        private bool _hasExplorerStatusNotice;
        private bool _classicOnlyRemoveNext;
        private Task _activeCheckTask;
        public bool ToolsChanged { get; private set; }

        public AboutForm(
            string installDirectory,
            string repository,
            Action onToolsChanged = null,
            Func<bool> isConversionRunning = null)
        {
            InitializeComponent();
            AppIcon.Apply(this);

            _installDirectory = installDirectory;
            _repository = UpdateChecker.IsValidRepository(repository)
                ? repository.Trim()
                : UpdateChecker.DefaultRepository;
            _onToolsChanged = onToolsChanged;
            _isConversionRunning = isConversionRunning;

            lblFfmpeg.TextChanged += OnStackedTextChanged;
            lblStatus.TextChanged += OnStackedTextChanged;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            ApplyThemeColors();
            StackAboutContent();
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (IsHandleCreated && !IsDisposed)
            {
                BeginInvoke(new Action(ApplyThemeColors));
            }
        }

        private void ApplyThemeColors()
        {
            if (IsDisposed)
            {
                return;
            }
            var highContrast = SystemInformation.HighContrast;
            WorkbenchTheme.ApplyForm(this);
            WorkbenchTheme.StylePrimaryButton(btnClose, highContrast);
            lblVersion.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblAuthor.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextMuted;
            lblDescription.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextSecondary;
            lblFfmpeg.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextMuted;
            lblStatus.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextSecondary;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try { _cts.Cancel(); } catch { }
            base.OnFormClosing(e);
        }

        private bool _stacking;

        private void OnStackedTextChanged(object sender, EventArgs e)
        {
            var label = sender as Label;
            label?.PerformLayout();

            StackAboutContent();

            if (!IsHandleCreated || IsDisposed)
            {
                return;
            }

            BeginInvoke(new Action(StackAboutContent));
        }

        private int ScalePx(int px) => (int)Math.Round(px * DeviceDpi / 96.0);

        /// <summary>Repositions wrapped labels and buttons top-down so variable-height text never overlaps lower controls.</summary>
        private void StackAboutContent()
        {
            if (_stacking || IsDisposed) { return; }
            _stacking = true;
            try
            {
                var gap4 = ScalePx(4);
                var gap6 = ScalePx(6);
                var gap8 = ScalePx(8);
                var gap10 = ScalePx(10);
                var padBottom = ScalePx(16);

                lblVersion.Top = lblTitle.Bottom + gap4;
                lblAuthor.Top = lblVersion.Bottom + gap4;
                lblDescription.Top = lblAuthor.Bottom + gap6;
                var y = lblDescription.Top;
                lblFfmpeg.Top = y + lblDescription.Height + gap6;
                y = lblFfmpeg.Top + lblFfmpeg.Height + gap6;
                lblStatus.Top = y;
                y += lblStatus.Height + gap8;
                lnkReleases.Top = y;
                y += lnkReleases.Height + gap6;
                lnkGithub.Top = y;
                y += lnkGithub.Height + gap10;
                btnCheckUpdate.Top = y;
                btnInstallUpdate.Top = y;
                y += btnCheckUpdate.Height + gap8;
                btnDownloadFfmpeg.Top = y;
                btnOpenDataFolder.Top = y;
                y += btnDownloadFfmpeg.Height + gap8;
                btnExplorerMenu.Top = y;
                y += btnExplorerMenu.Height + gap8;
                progressBar1.Top = y;
                y += progressBar1.Height + gap8;
                btnClose.Top = y;
                ClientSize = new Size(ClientSize.Width, y + btnClose.Height + padBottom);
            }
            finally
            {
                _stacking = false;
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            lblVersion.Text = AppVersion.GetTitle();
            lblAuthor.Text = "Author: Ali Hamidi";
            Text = AppVersion.GetTitle();
            lnkReleases.Text = "Releases on GitHub (" + _repository + ")";
            lnkReleases.AccessibleName = lnkReleases.Text;
            lnkGithub.Text = "Source code on GitHub (" + _repository + ")";
            lnkGithub.AccessibleName = lnkGithub.Text;
            lblStatus.Text = "Ready.";
            RefreshExplorerMenuState(updateStatusIfNeedsRepair: true);
            ApplyThemeColors();
            StackAboutContent();

            _ = RefreshFfmpegInfoAsync();
            if (!string.Equals(Environment.GetEnvironmentVariable("ALIHA_SKIP_UPDATE_CHECK"), "1", StringComparison.Ordinal))
            {
                _ = CheckForUpdatesAsync(true);
            }
        }

        private async Task RefreshFfmpegInfoAsync()
        {
            // Always re-resolve so a newly downloaded local ffmpeg supersedes an older PATH copy.
            var path = FfmpegLocator.FindTool("ffmpeg.exe");
            if (string.IsNullOrEmpty(path))
            {
                if (!IsDisposed)
                {
                    lblFfmpeg.Text = "ffmpeg: NOT FOUND" + Environment.NewLine +
                                     "   use 'Download ffmpeg' below to install it";
                    StackAboutContent();
                }
                return;
            }

            if (!IsDisposed)
            {
                lblFfmpeg.Text = "ffmpeg: checking version..." + Environment.NewLine + "   " + path;
                StackAboutContent();
            }

            string version = null;
            try
            {
                version = await FfmpegManager.GetVersionAsync(path, _cts.Token).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch
            {
                version = null;
            }

            if (IsDisposed || Disposing)
            {
                return;
            }

            lblFfmpeg.Text = "ffmpeg: " + (version ?? "unknown version") + Environment.NewLine +
                             "   " + path;
            StackAboutContent();
        }

        private void SetActionButtonsEnabled(bool enabled)
        {
            if (IsDisposed || Disposing)
            {
                return;
            }
            btnCheckUpdate.Enabled = enabled;
            btnDownloadFfmpeg.Enabled = enabled;
            btnExplorerMenu.Enabled = enabled;
            btnInstallUpdate.Enabled = enabled && _update != null && !string.IsNullOrEmpty(_update.AssetUrl);
        }

        private Task CheckForUpdatesAsync(bool silent)
        {
            if (_activeCheckTask != null && !_activeCheckTask.IsCompleted)
            {
                if (!silent && !IsDisposed)
                {
                    lblStatus.Text = "Checking GitHub for updates...";
                }
                return _activeCheckTask;
            }
            _activeCheckTask = RunCheckForUpdatesAsync(silent);
            return _activeCheckTask;
        }

        private async Task RunCheckForUpdatesAsync(bool silent)
        {
            try
            {
                if (!silent && !IsDisposed)
                {
                    lblStatus.Text = "Checking GitHub for updates...";
                }

                var info = await UpdateChecker.CheckForUpdateAsync(_repository, AppVersion.Get(), _cts.Token).ConfigureAwait(true);
                if (IsDisposed || Disposing)
                {
                    return;
                }

                if (info == null)
                {
                    if (!silent || (!_busy && !_hasExplorerStatusNotice))
                    {
                        lblStatus.Text = silent
                            ? "Up to date (checked silently)."
                            : "You are running the newest version.";
                    }
                    _update = null;
                    btnInstallUpdate.Enabled = false;
                    return;
                }

                _update = info;
                var hasAsset = !string.IsNullOrEmpty(info.AssetUrl);
                btnInstallUpdate.Enabled = !_busy && hasAsset;
                btnInstallUpdate.Text = "Install " + (info.TagName ?? info.Version.ToString());
                if (!silent || (!_busy && !_hasExplorerStatusNotice))
                {
                    lblStatus.Text = "Update available: " + (info.ReleaseName ?? info.TagName) +
                                     (string.IsNullOrEmpty(info.AssetName) || !hasAsset
                                         ? "  (no downloadable asset in the release)"
                                         : "  (" + info.AssetName + ")");
                    StackAboutContent();
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (IsDisposed || Disposing)
                {
                    return;
                }
                if (!silent || (!_busy && !_hasExplorerStatusNotice))
                {
                    lblStatus.Text = silent
                        ? "Update check failed (offline, or the repository is not published yet)."
                        : "Update check failed: " + ex.Message;
                    StackAboutContent();
                }
                btnInstallUpdate.Enabled = false;
            }
        }

        private async void btnCheckUpdate_Click(object sender, EventArgs e)
        {
            if (_busy)
            {
                return;
            }
            var inFlight = _activeCheckTask;
            if (inFlight != null && !inFlight.IsCompleted)
            {
                lblStatus.Text = "Checking GitHub for updates...";
                await inFlight.ConfigureAwait(true);
                if (!IsDisposed && !Disposing && _update == null)
                {
                    await CheckForUpdatesAsync(false).ConfigureAwait(true);
                }
                return;
            }
            await CheckForUpdatesAsync(false).ConfigureAwait(true);
        }

        private async void btnInstallUpdate_Click(object sender, EventArgs e)
        {
            if (_busy)
            {
                return;
            }
            if (_isConversionRunning?.Invoke() == true)
            {
                lblStatus.Text = "Stop the active conversion before installing an update.";
                return;
            }
            if (_update == null || string.IsNullOrEmpty(_update.AssetUrl))
            {
                lblStatus.Text = "This release has no downloadable asset.";
                return;
            }

            if (!AppUpdater.CanWriteToInstallDirectory(_installDirectory))
            {
                lblStatus.Text = "Cannot write to " + _installDirectory +
                                 " - download the update manually from the releases page.";
                return;
            }

            string target = null;
            _busy = true;
            SetActionButtonsEnabled(false);
            try
            {
                var progress = new Progress<int>(p =>
                {
                    if (!IsDisposed && !Disposing)
                    {
                        progressBar1.Value = Math.Min(100, Math.Max(0, p));
                    }
                });
                var safeName = AppUpdater.SanitizeAssetName(_update.AssetName);
                // Stage in TEMP so a bare .exe asset never collides with the running exe in _installDirectory.
                target = Path.Combine(Path.GetTempPath(), "aliha_update_" + Guid.NewGuid().ToString("N") + "_" + safeName);

                lblStatus.Text = "Resolving checksum...";
                var resolved = await AppUpdater.ResolveSha256Async(_update, _cts.Token).ConfigureAwait(true);
                if (IsDisposed || Disposing)
                {
                    return;
                }
                if (!string.IsNullOrEmpty(resolved) && !resolved.StartsWith("url:", StringComparison.OrdinalIgnoreCase))
                {
                    _update.ExpectedSha256 = resolved;
                }

                lblStatus.Text = "Downloading " + safeName + "...";
                await Downloader.DownloadFileAsync(_update.AssetUrl, target, progress,
                    _cts.Token, _update.AssetSize > 0 ? _update.AssetSize : (long?)null).ConfigureAwait(true);
                if (IsDisposed || Disposing)
                {
                    return;
                }

                lblStatus.Text = "Verifying checksum...";
                await Task.Run(() => AppUpdater.VerifyDownloadedFile(target, _update), _cts.Token).ConfigureAwait(true);
                if (IsDisposed || Disposing)
                {
                    return;
                }

                SparsePackageManager.SignalComServerShutdown(_installDirectory);
                var script = AppUpdater.CreateApplyScript(target, _installDirectory, "AliHaFFMPEG.exe", Environment.ProcessId);
                lblStatus.Text = "Installing - the app will close and restart automatically.";

                if (AppUpdater.TryStartApplier(script, out var error))
                {
                    Application.Exit();
                }
                else
                {
                    try { if (File.Exists(target)) { File.Delete(target); } } catch { }
                    lblStatus.Text = "Could not start the updater: " + error;
                    AppUpdater.OpenFolder(_installDirectory);
                }
            }
            catch (OperationCanceledException)
            {
                try { if (target != null && File.Exists(target)) { File.Delete(target); } } catch { }
            }
            catch (Exception ex)
            {
                try { if (target != null && File.Exists(target)) { File.Delete(target); } } catch { }
                if (!IsDisposed && !Disposing)
                {
                    lblStatus.Text = "Update failed: " + ex.Message;
                }
            }
            finally
            {
                _busy = false;
                if (!IsDisposed && !Disposing)
                {
                    progressBar1.Value = 0;
                    SetActionButtonsEnabled(true);
                }
            }
        }

        private async void btnDownloadFfmpeg_Click(object sender, EventArgs e)
        {
            if (_busy)
            {
                return;
            }
            if (!AppUpdater.CanWriteToInstallDirectory(_installDirectory))
            {
                lblStatus.Text = "Cannot write to " + _installDirectory +
                                 " - run from a writable folder or install ffmpeg manually.";
                return;
            }
            if (MessageBox.Show(
                    "Download the latest BtbN ffmpeg shared build for Windows (~85 MB: ffmpeg.exe, ffprobe.exe and the shared DLLs) and install it into:\n\n" +
                    _installDirectory + "\n\nContinue?",
                    "Download ffmpeg", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            _busy = true;
            SetActionButtonsEnabled(false);
            try
            {
                var progress = new Progress<int>(p =>
                {
                    if (!IsDisposed && !Disposing)
                    {
                        progressBar1.Value = Math.Min(100, Math.Max(0, p));
                    }
                });
                lblStatus.Text = "Resolving the newest win64 shared build on GitHub...";

                var report = await FfmpegManager
                    .DownloadAndInstallAsync(_installDirectory, progress, FfmpegManager.DefaultBuildRepository, _cts.Token)
                    .ConfigureAwait(true);

                ToolsChanged = true;
                _onToolsChanged?.Invoke();

                if (IsDisposed || Disposing)
                {
                    return;
                }

                lblStatus.Text = report;
                await RefreshFfmpegInfoAsync().ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                {
                    lblStatus.Text = "ffmpeg download failed: " + ex.Message;
                }
            }
            finally
            {
                _busy = false;
                if (!IsDisposed && !Disposing)
                {
                    progressBar1.Value = 0;
                    SetActionButtonsEnabled(true);
                }
            }
        }

        private static void OpenUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            {
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri)
                {
                    UseShellExecute = true
                });
            }
            catch
            {
                // ignore
            }
        }

        private void btnOpenDataFolder_Click(object sender, EventArgs e)
        {
            var dataDir = MainForm.PresetsDir;
            try { Directory.CreateDirectory(dataDir); } catch { }
            AppUpdater.OpenFolder(dataDir);
        }

        private void RefreshExplorerMenuState(bool updateStatusIfNeedsRepair)
        {
            try
            {
                var status = ExplorerContextMenu.GetStatus(classesSubKey: ExplorerContextMenu.ResolveClassesSubKey());
                _classicOnlyRemoveNext = false;
                btnExplorerMenu.Text = status.State switch
                {
                    ExplorerMenuState.InstalledCurrent => "Remove Explorer menu",
                    ExplorerMenuState.InstalledDifferentPath => "Update Explorer menu",
                    ExplorerMenuState.PartiallyInstalled => "Update Explorer menu",
                    _ => "Add Explorer menu"
                };

                if (updateStatusIfNeedsRepair)
                {
                    if (status.State == ExplorerMenuState.InstalledDifferentPath)
                    {
                        _hasExplorerStatusNotice = true;
                        lblStatus.Text = "Explorer context menu points to another location (" +
                                         (status.RegisteredExecutablePath ?? status.Win11ExternalLocation ?? "unknown") +
                                         "). Click 'Update Explorer menu' to repair.";
                    }
                    else if (status.State == ExplorerMenuState.PartiallyInstalled)
                    {
                        _hasExplorerStatusNotice = true;
                        if (status.IsClassicOnlyOnWin11)
                        {
                            lblStatus.Text = "Classic Explorer menu is active (under 'Show more options'). Click 'Update Explorer menu' to enable the Windows 11 top-level menu.";
                        }
                        else if (status.Win11Eligible && status.Win11PackageInstalled && !status.Win11PackageCurrent)
                        {
                            lblStatus.Text = "Explorer context menu was registered by another version (" +
                                             (status.Win11PackageVersion ?? "older") +
                                             "). Click 'Update Explorer menu' to refresh.";
                        }
                        else
                        {
                            lblStatus.Text = "Explorer context menu registration is incomplete. Click 'Update Explorer menu' to repair.";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                btnExplorerMenu.Text = "Add Explorer menu";
                if (updateStatusIfNeedsRepair)
                {
                    _hasExplorerStatusNotice = true;
                    lblStatus.Text = "Explorer menu unavailable: " + ex.Message;
                }
            }
        }

        private async void btnExplorerMenu_Click(object sender, EventArgs e)
        {
            if (_busy)
            {
                return;
            }

            var subKey = ExplorerContextMenu.ResolveClassesSubKey();
            var removeClassicOnly = _classicOnlyRemoveNext;
            var logoBytes = LoadStoreLogoBytes();

            _busy = true;
            SetActionButtonsEnabled(false);
            try
            {
                var current = ExplorerContextMenu.GetStatus(classesSubKey: subKey);
                if (current.State == ExplorerMenuState.InstalledCurrent || removeClassicOnly)
                {
                    lblStatus.Text = "Removing Explorer context menu...";
                    StackAboutContent();

                    var removed = await Task.Run(() => ExplorerContextMenu.Uninstall(subKey), _cts.Token)
                        .ConfigureAwait(true);
                    if (IsDisposed || Disposing)
                    {
                        return;
                    }

                    _classicOnlyRemoveNext = false;
                    btnExplorerMenu.Text = "Add Explorer menu";
                    _hasExplorerStatusNotice = false;
                    lblStatus.Text = removed > 0
                        ? "Explorer context menu removed."
                        : "Explorer context menu was not registered.";
                }
                else
                {
                    lblStatus.Text = current.Win11Eligible && !current.Win11DeveloperMode
                        ? "Registering Windows 11 Explorer menu (approve Administrator prompt if shown)..."
                        : "Registering Explorer context menu...";
                    StackAboutContent();

                    var installed = await Task.Run(
                            () => ExplorerContextMenu.Install(
                                exePath: null,
                                classesSubKey: subKey,
                                win11Backend: null,
                                appVersion: AppVersion.Get(),
                                fallbackStoreLogoPng: logoBytes),
                            _cts.Token)
                        .ConfigureAwait(true);
                    if (IsDisposed || Disposing)
                    {
                        return;
                    }

                    if (!string.IsNullOrEmpty(installed.Win11FallbackReason))
                    {
                        _classicOnlyRemoveNext = true;
                        btnExplorerMenu.Text = "Remove Explorer menu";
                        _hasExplorerStatusNotice = true;
                        lblStatus.Text = installed.Win11FallbackReason;
                    }
                    else if (installed.Win11PackageCurrent)
                    {
                        _classicOnlyRemoveNext = false;
                        btnExplorerMenu.Text = "Remove Explorer menu";
                        _hasExplorerStatusNotice = false;
                        lblStatus.Text = current.State == ExplorerMenuState.NotInstalled
                            ? $"Explorer context menu added (Windows 11 top-level + classic, {installed.RegisteredExtensionsCount} media types + folders)."
                            : $"Explorer context menu updated (Windows 11 top-level + classic, {installed.RegisteredExtensionsCount} media types + folders).";
                    }
                    else
                    {
                        _classicOnlyRemoveNext = false;
                        btnExplorerMenu.Text = "Remove Explorer menu";
                        _hasExplorerStatusNotice = false;
                        lblStatus.Text = current.State == ExplorerMenuState.NotInstalled
                            ? $"Explorer context menu added ({installed.RegisteredExtensionsCount} media types + folders)."
                            : $"Explorer context menu updated ({installed.RegisteredExtensionsCount} media types + folders).";
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                {
                    lblStatus.Text = "Explorer context menu update failed: " + ex.Message;
                }
            }
            finally
            {
                _busy = false;
                if (!IsDisposed && !Disposing)
                {
                    SetActionButtonsEnabled(true);
                    StackAboutContent();
                }
            }
        }

        private static byte[] LoadStoreLogoBytes()
        {
            try
            {
                using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AliHaFFMPEG.StoreLogo.png");
                if (stream == null)
                {
                    return null;
                }
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                return ms.ToArray();
            }
            catch
            {
                return null;
            }
        }

        private void lnkGithub_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            OpenUrl("https://github.com/" + _repository);
        }

        private void lnkReleases_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            OpenUrl(UpdateChecker.BuildReleasesPageUrl(_repository));
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            Close();
        }
    }
}
