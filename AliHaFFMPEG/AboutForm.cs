using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AliHaFFMPEG.Core;

namespace AliHaFFMPEG
{
    /// <summary>About box: version, author, ffmpeg info, update check and ffmpeg download.</summary>
    public partial class AboutForm : Form
    {
        private readonly string _installDirectory;
        private readonly string _repository;
        private readonly Action _onToolsChanged;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        private UpdateInfo _update;
        private bool _busy;
        private bool _checkingUpdate;

        public AboutForm(string ffmpegPath, string installDirectory, string repository, Action onToolsChanged = null)
        {
            InitializeComponent();
            AppIcon.Apply(this);

            _installDirectory = installDirectory;
            _repository = UpdateChecker.IsValidRepository(repository)
                ? repository.Trim()
                : UpdateChecker.DefaultRepository;
            _onToolsChanged = onToolsChanged;

            lblFfmpeg.TextChanged += OnStackedTextChanged;
            lblStatus.TextChanged += OnStackedTextChanged;

            StackAboutContent();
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

        /// <summary>
        /// Stacks the variable-height text blocks top-down so a long wrapped
        /// ffmpeg path or multi-line status can never cover the links/buttons
        /// below them (fixed Designer coordinates cannot know the wrapped height).
        /// </summary>
        private void StackAboutContent()
        {
            if (_stacking || IsDisposed) { return; }
            _stacking = true;
            try
            {
                var y = lblDescription.Top;
                lblFfmpeg.Top = y + lblDescription.Height + 6;
                y = lblFfmpeg.Top + lblFfmpeg.Height + 6;
                lblStatus.Top = y;
                y += lblStatus.Height + 8;
                lnkReleases.Top = y;
                lnkGithub.Top = y;
                y += Math.Max(lnkReleases.Height, lnkGithub.Height) + 10;
                btnCheckUpdate.Top = y;
                btnInstallUpdate.Top = y;
                y += btnCheckUpdate.Height + 8;
                btnDownloadFfmpeg.Top = y;
                btnOpenDataFolder.Top = y;
                y += btnDownloadFfmpeg.Height + 8;
                progressBar1.Top = y;
                y += progressBar1.Height + 8;
                btnClose.Top = y;
                ClientSize = new System.Drawing.Size(ClientSize.Width, y + btnClose.Height + 16);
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
            lnkReleases.Text = "github.com/" + _repository + "/releases";
            lnkGithub.Text = "github.com/" + _repository;
            lblStatus.Text = "Ready.";
            StackAboutContent();

            _ = RefreshFfmpegInfoAsync();
            _ = CheckForUpdatesAsync(true);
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
            btnInstallUpdate.Enabled = enabled && _update != null && !string.IsNullOrEmpty(_update.AssetUrl);
        }

        private async Task CheckForUpdatesAsync(bool silent)
        {
            if (_checkingUpdate)
            {
                return;
            }
            _checkingUpdate = true;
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
                    if (!silent || !_busy)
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
                if (!silent || !_busy)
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
                if (!silent || !_busy)
                {
                    lblStatus.Text = silent
                        ? "Update check failed (offline, or the repository is not published yet)."
                        : "Update check failed: " + ex.Message;
                    StackAboutContent();
                }
                btnInstallUpdate.Enabled = false;
            }
            finally
            {
                _checkingUpdate = false;
            }
        }

        private async void btnCheckUpdate_Click(object sender, EventArgs e)
        {
            if (_busy)
            {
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
                AppUpdater.VerifyDownloadedFile(target, _update);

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

                if (IsDisposed || Disposing)
                {
                    return;
                }

                lblStatus.Text = report;
                _onToolsChanged?.Invoke();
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

        private void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url)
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
            var dataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AliHaFFMPEG");
            try { Directory.CreateDirectory(dataDir); } catch { }
            AppUpdater.OpenFolder(dataDir);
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
