using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AliHaFFMPEG.Core;
using Microsoft.Win32;

namespace AliHaFFMPEG
{
    /// <summary>Dark Studio modal dialog for diagnosing and recovering corrupted media files.</summary>
    public partial class RepairMediaForm : Form
    {
        private sealed class RepairTargetEntry
        {
            public string FilePath { get; init; } = string.Empty;
            public RepairDiagnosis Diagnosis { get; set; }
            public RepairResult Result { get; set; }
        }

        private readonly string _ffmpegPath;
        private readonly string _ffprobePath;
        private readonly List<RepairTargetEntry> _targets = new List<RepairTargetEntry>();
        private CancellationTokenSource _cts;
        private Task _activeTask;
        private bool _running;
        private bool _closeAfterCancel;
        private bool _closingNow;
        private string _lastSuccessfulOutputPath;

        public IReadOnlyList<RepairResult> CompletedResults =>
            _targets.Where(t => t.Result != null).Select(t => t.Result).ToList();

        public RepairTier SelectedTier => cmbRepairTier.SelectedIndex switch
        {
            1 => RepairTier.Tier1LosslessRemux,
            2 => RepairTier.Tier2TolerantReencode,
            3 => RepairTier.Tier3StreamSalvage,
            4 => RepairTier.ReferenceMoovRecovery,
            _ => RepairTier.Auto
        };

        public RepairContainer SelectedContainer => cmbRepairContainer.SelectedIndex switch
        {
            1 => RepairContainer.Mp4,
            2 => RepairContainer.Mov,
            _ => RepairContainer.Mkv
        };

        public string SelectedReferencePath => txtReferenceFile.Text?.Trim() ?? string.Empty;

        public RepairMediaForm(
            string ffmpegPath,
            string ffprobePath,
            IEnumerable<string> initialFiles,
            string defaultDestFolder = null,
            string initialTier = null,
            string initialContainer = null,
            string initialReferencePath = null)
        {
            _ffmpegPath = ffmpegPath;
            _ffprobePath = ffprobePath;

            InitializeComponent();
            AppIcon.Apply(this);
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            lvRepairFiles.AutoFitColumnIndex = 0;

            cmbRepairTier.SelectedIndex = ParseTierIndex(initialTier);
            cmbRepairContainer.SelectedIndex = ParseContainerIndex(initialContainer);
            if (!string.IsNullOrWhiteSpace(defaultDestFolder))
            {
                txtRepairDestFolder.Text = defaultDestFolder.Trim();
            }
            if (!string.IsNullOrWhiteSpace(initialReferencePath))
            {
                txtReferenceFile.Text = initialReferencePath.Trim();
            }

            if (initialFiles != null)
            {
                AddTargets(initialFiles);
            }
        }

        private static int ParseTierIndex(string value)
        {
            return value?.Trim() switch
            {
                nameof(RepairTier.Tier1LosslessRemux) => 1,
                nameof(RepairTier.Tier2TolerantReencode) => 2,
                nameof(RepairTier.Tier3StreamSalvage) => 3,
                nameof(RepairTier.ReferenceMoovRecovery) => 4,
                _ => 0
            };
        }

        private static int ParseContainerIndex(string value)
        {
            return value?.Trim() switch
            {
                nameof(RepairContainer.Mp4) => 1,
                nameof(RepairContainer.Mov) => 2,
                _ => 0
            };
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ApplyColumnWidths();
            RefreshTargetList();
            ApplyThemeColors();
            UpdateActionButtons();

            if (_targets.Count > 0)
            {
                _ = DiagnoseAllAsync();
            }
            else
            {
                lblRepairStatus.Text = "Add broken media files, then run Diagnose or Start Repair.";
            }
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (!IsHandleCreated || IsDisposed || Disposing || _closingNow)
            {
                return;
            }

            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (!IsDisposed && !Disposing && !_closingNow)
                    {
                        ApplyThemeColors();
                    }
                }));
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        private int ScalePx(int px) => (int)Math.Round(px * DeviceDpi / 96.0);

        private void ApplyColumnWidths()
        {
            colRepairDiagnosis.Width = ScalePx(250);
            colRepairStatus.Width = ScalePx(170);
            colRepairFile.Width = ScalePx(230);
            lvRepairFiles.FitAutoColumn();
        }

        private void ApplyThemeColors()
        {
            if (IsDisposed)
            {
                return;
            }

            var hc = SystemInformation.HighContrast;
            WorkbenchTheme.ApplyForm(this);

            pnlSetup.BackColor = hc ? SystemColors.Control : WorkbenchTheme.CardBg;
            pnlPaths.BackColor = hc ? SystemColors.Control : WorkbenchTheme.CardBg;
            pnlFilesCard.BackColor = hc ? SystemColors.Control : WorkbenchTheme.CardBg;
            pnlLogCard.BackColor = hc ? SystemColors.Control : WorkbenchTheme.CardBg;

            txtRepairLog.BackColor = hc ? SystemColors.Window : WorkbenchTheme.LogBg;
            txtRepairLog.ForeColor = hc ? SystemColors.WindowText : WorkbenchTheme.TextPrimary;

            lblRepairMode.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblRepairContainer.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblReferenceFile.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblRepairDest.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblFilesTitle.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblLogTitle.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblReferenceHint.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextMuted;
            lblRepairStatus.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextSecondary;
            lblFooterNote.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextMuted;

            if (_running)
            {
                WorkbenchTheme.StyleSecondaryButton(btnStartRepair, hc);
            }
            else
            {
                WorkbenchTheme.StylePrimaryButton(btnStartRepair, hc);
            }

            WorkbenchTheme.StyleSecondaryButton(btnAddRepairFiles, hc);
            WorkbenchTheme.StyleSecondaryButton(btnDiagnoseAll, hc);
            WorkbenchTheme.StyleSecondaryButton(btnBrowseReference, hc);
            WorkbenchTheme.StyleSecondaryButton(btnBrowseRepairDest, hc);
            WorkbenchTheme.StyleSecondaryButton(btnOpenRepairedFolder, hc);
            WorkbenchTheme.StyleSecondaryButton(btnCloseRepair, hc);
            RefreshRowColors(hc);
        }

        private void AddTargets(IEnumerable<string> paths)
        {
            var existing = new HashSet<string>(_targets.Select(t => t.FilePath), StringComparer.OrdinalIgnoreCase);
            foreach (var raw in paths)
            {
                if (string.IsNullOrWhiteSpace(raw) || raw.IndexOf('\0') >= 0 || !Path.IsPathFullyQualified(raw))
                {
                    continue;
                }

                var full = Path.GetFullPath(raw.Trim());
                if (existing.Add(full))
                {
                    _targets.Add(new RepairTargetEntry { FilePath = full });
                }
            }
        }

        private void RefreshTargetList()
        {
            lvRepairFiles.BeginUpdate();
            try
            {
                lvRepairFiles.Items.Clear();
                foreach (var target in _targets)
                {
                    var diagLabel = target.Diagnosis == null
                        ? "Pending diagnosis"
                        : $"{target.Diagnosis.FailureKind}";
                    var statusLabel = target.Result == null
                        ? (target.Diagnosis?.RequiresReferenceClip == true ? "Needs Reference Clip" : "Ready")
                        : MediaRepair.GetOutcomeDisplayLabel(target.Result.Status);

                    var lvi = new ListViewItem(Path.GetFileName(target.FilePath)) { Tag = target };
                    lvi.SubItems.Add(diagLabel);
                    lvi.SubItems.Add(statusLabel);
                    lvi.ToolTipText = target.Result?.Summary ?? target.Diagnosis?.UserSummary ?? target.FilePath;
                    lvRepairFiles.Items.Add(lvi);
                }
                RefreshRowColors(SystemInformation.HighContrast);
            }
            finally
            {
                lvRepairFiles.EndUpdate();
            }
            lvRepairFiles.FitAutoColumn();
        }

        private void RefreshRowColors(bool highContrast)
        {
            foreach (ListViewItem lvi in lvRepairFiles.Items)
            {
                if (!(lvi.Tag is RepairTargetEntry entry))
                {
                    continue;
                }

                if (highContrast)
                {
                    lvi.ForeColor = SystemColors.WindowText;
                    continue;
                }

                if (entry.Result != null)
                {
                    lvi.ForeColor = entry.Result.Status switch
                    {
                        RepairOutcomeStatus.RepairedLossless => WorkbenchTheme.StatusDone,
                        RepairOutcomeStatus.RepairedReencoded => WorkbenchTheme.AccentText,
                        RepairOutcomeStatus.SalvagedPartial => WorkbenchTheme.StatusConverting,
                        RepairOutcomeStatus.NeedsReferenceClip => WorkbenchTheme.StatusConverting,
                        RepairOutcomeStatus.Canceled => WorkbenchTheme.StatusCanceled,
                        _ => WorkbenchTheme.StatusFailed
                    };
                }
                else if (entry.Diagnosis != null)
                {
                    lvi.ForeColor = !entry.Diagnosis.IsRecoverable
                        ? WorkbenchTheme.StatusFailed
                        : (entry.Diagnosis.RequiresReferenceClip ? WorkbenchTheme.StatusConverting : WorkbenchTheme.TextPrimary);
                }
                else
                {
                    lvi.ForeColor = WorkbenchTheme.TextPrimary;
                }
            }
        }

        private void UpdateActionButtons()
        {
            btnAddRepairFiles.Enabled = !_running;
            btnDiagnoseAll.Enabled = !_running && _targets.Count > 0;
            cmbRepairTier.Enabled = !_running;
            cmbRepairContainer.Enabled = !_running;
            txtReferenceFile.Enabled = !_running;
            btnBrowseReference.Enabled = !_running;
            txtRepairDestFolder.Enabled = !_running;
            btnBrowseRepairDest.Enabled = !_running;
            btnOpenRepairedFolder.Enabled = !_running && !string.IsNullOrEmpty(_lastSuccessfulOutputPath) && File.Exists(_lastSuccessfulOutputPath);
            btnStartRepair.Text = _running ? "&Cancel" : "&Start Repair";
            btnStartRepair.Enabled = _running || _targets.Count > 0;
            btnCloseRepair.Enabled = !_closeAfterCancel;
            ApplyThemeColors();
        }

        private void AppendLogLine(string line)
        {
            if (IsDisposed || Disposing || string.IsNullOrWhiteSpace(line))
            {
                return;
            }

            if (txtRepairLog.TextLength > 0)
            {
                txtRepairLog.AppendText(Environment.NewLine);
            }
            txtRepairLog.AppendText(line.TrimEnd());
        }

        private async Task DiagnoseAllAsync()
        {
            if (_running || _targets.Count == 0)
            {
                return;
            }

            _running = true;
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            prgRepair.Style = ProgressBarStyle.Marquee;
            lblRepairStatus.Text = "Diagnosing target files...";
            UpdateActionButtons();

            _activeTask = RunDiagnosisBatchAsync(ct);
            try
            {
                await _activeTask;
            }
            catch (OperationCanceledException)
            {
                if (!IsDisposed && !Disposing && !_closingNow)
                {
                    lblRepairStatus.Text = "Diagnosis canceled.";
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing && !_closingNow)
                {
                    lblRepairStatus.Text = $"Diagnosis failed: {ex.Message}";
                    AppendLogLine($"[Diagnosis Error] {ex.Message}");
                }
            }
            finally
            {
                _running = false;
                if (!IsDisposed && !Disposing)
                {
                    if (_closeAfterCancel)
                    {
                        _closingNow = true;
                        Close();
                    }
                    else
                    {
                        prgRepair.Style = ProgressBarStyle.Blocks;
                        prgRepair.Value = 0;
                        RefreshTargetList();
                        UpdateActionButtons();
                    }
                }
            }
        }

        private async Task RunDiagnosisBatchAsync(CancellationToken ct)
        {
            var anyMissingMoov = false;
            foreach (var entry in _targets)
            {
                ct.ThrowIfCancellationRequested();
                entry.Diagnosis = await MediaRepair.DiagnoseAsync(_ffprobePath, entry.FilePath, ct);
                if (IsDisposed || Disposing || _closingNow)
                {
                    return;
                }
                if (entry.Diagnosis.RequiresReferenceClip)
                {
                    anyMissingMoov = true;
                }
                AppendLogLine($"[Diagnosis] {Path.GetFileName(entry.FilePath)}: {entry.Diagnosis.FailureKind} - {entry.Diagnosis.UserSummary}");
                RefreshTargetList();
            }

            if (!IsDisposed && !Disposing && !_closingNow)
            {
                lblRepairStatus.Text = anyMissingMoov
                    ? "Diagnosis complete: select a Reference Clip for missing-moov MP4/MOV items, then click Start Repair."
                    : "Diagnosis complete. Click Start Repair to run recovery.";
            }
        }

        private async void btnStartRepair_Click(object sender, EventArgs e)
        {
            if (_running)
            {
                lblRepairStatus.Text = "Canceling repair...";
                try { _cts?.Cancel(); } catch { }
                return;
            }

            if (_targets.Count == 0)
            {
                MessageBox.Show(this, "Add one or more damaged media files first.", "No Files Selected",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var destFolder = txtRepairDestFolder.Text?.Trim();
            if (!string.IsNullOrEmpty(destFolder) && (!Path.IsPathFullyQualified(destFolder) || !Directory.Exists(destFolder)))
            {
                MessageBox.Show(this, "Destination folder must be an existing full directory path.", "Invalid Destination Folder",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var refPath = txtReferenceFile.Text?.Trim();
            if (!string.IsNullOrEmpty(refPath) && (!Path.IsPathFullyQualified(refPath) || !File.Exists(refPath)))
            {
                MessageBox.Show(this, "Reference MP4/MOV clip path does not exist or is invalid.", "Invalid Reference Clip",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var options = new RepairOptions
            {
                RequestedTier = SelectedTier,
                TargetContainer = SelectedContainer,
                DestinationFolder = string.IsNullOrEmpty(destFolder) ? null : destFolder,
                ReferenceFilePath = string.IsNullOrEmpty(refPath) ? null : refPath
            };

            _running = true;
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            prgRepair.Style = ProgressBarStyle.Blocks;
            prgRepair.Value = 0;
            UpdateActionButtons();

            _activeTask = RunRepairBatchAsync(options, ct);
            try
            {
                await _activeTask;
            }
            catch (OperationCanceledException)
            {
                if (!IsDisposed && !Disposing && !_closingNow)
                {
                    lblRepairStatus.Text = "Repair canceled. Source files remained untouched.";
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing && !_closingNow)
                {
                    lblRepairStatus.Text = $"Repair failed: {ex.Message}";
                    AppendLogLine($"[Repair Error] {ex.Message}");
                }
            }
            finally
            {
                _running = false;
                if (!IsDisposed && !Disposing)
                {
                    if (_closeAfterCancel)
                    {
                        _closingNow = true;
                        Close();
                    }
                    else
                    {
                        RefreshTargetList();
                        UpdateActionButtons();
                    }
                }
            }
        }

        private async Task RunRepairBatchAsync(RepairOptions options, CancellationToken ct)
        {
            var repairedCount = 0;
            var partialCount = 0;
            var failedCount = 0;
            var canceledCount = 0;
            var targetCount = _targets.Count;

            for (var idx = 0; idx < targetCount; idx++)
            {
                ct.ThrowIfCancellationRequested();
                var itemNumber = idx + 1;
                var entry = _targets[idx];
                var fileName = Path.GetFileName(entry.FilePath);

                var progress = new Progress<RepairProgress>(p =>
                {
                    if (IsDisposed || Disposing || _closingNow)
                    {
                        return;
                    }

                    lblRepairStatus.Text = $"[{itemNumber}/{targetCount}] {fileName}: {p.StageLabel}";
                    if (p.Percent.HasValue)
                    {
                        prgRepair.Style = ProgressBarStyle.Blocks;
                        prgRepair.Value = Math.Clamp((int)Math.Round(p.Percent.Value), 0, 100);
                    }
                    if (!string.IsNullOrWhiteSpace(p.LogLine))
                    {
                        AppendLogLine(p.LogLine);
                    }
                });

                var res = await MediaRepair.RepairAsync(_ffmpegPath, _ffprobePath, entry.FilePath, options, progress, ct);
                if (IsDisposed || Disposing || _closingNow)
                {
                    return;
                }

                entry.Result = res;
                entry.Diagnosis = res.Diagnosis ?? entry.Diagnosis;

                if (res.Status == RepairOutcomeStatus.RepairedLossless || res.Status == RepairOutcomeStatus.RepairedReencoded)
                {
                    repairedCount++;
                    _lastSuccessfulOutputPath = res.OutputPath;
                }
                else if (res.Status == RepairOutcomeStatus.SalvagedPartial)
                {
                    partialCount++;
                    _lastSuccessfulOutputPath = res.OutputPath;
                }
                else if (res.Status == RepairOutcomeStatus.Canceled)
                {
                    canceledCount++;
                }
                else
                {
                    failedCount++;
                }

                RefreshTargetList();
            }

            if (IsDisposed || Disposing || _closingNow)
            {
                return;
            }

            if (canceledCount > 0)
            {
                lblRepairStatus.Text = "Repair canceled.";
            }
            else if (repairedCount + partialCount > 0 && failedCount == 0)
            {
                lblRepairStatus.Text = partialCount > 0
                    ? $"Completed: {repairedCount} repaired, {partialCount} partial salvage."
                    : $"Completed: {repairedCount} file(s) repaired.";
            }
            else
            {
                lblRepairStatus.Text = $"Finished: {repairedCount + partialCount} recovered, {failedCount} unrecoverable or needs reference clip.";
            }
        }

        private void btnAddRepairFiles_Click(object sender, EventArgs e)
        {
            if (_running) return;
            if (ofdRepair.ShowDialog(this) == DialogResult.OK && ofdRepair.FileNames.Length > 0)
            {
                AddTargets(ofdRepair.FileNames);
                RefreshTargetList();
                UpdateActionButtons();
                _ = DiagnoseAllAsync();
            }
        }

        private void btnDiagnoseAll_Click(object sender, EventArgs e)
        {
            _ = DiagnoseAllAsync();
        }

        private void btnBrowseReference_Click(object sender, EventArgs e)
        {
            if (_running) return;
            if (ofdReference.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(ofdReference.FileName))
            {
                txtReferenceFile.Text = ofdReference.FileName;
            }
        }

        private void btnBrowseRepairDest_Click(object sender, EventArgs e)
        {
            if (_running) return;
            if (fbdRepairDest.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(fbdRepairDest.SelectedPath))
            {
                txtRepairDestFolder.Text = fbdRepairDest.SelectedPath;
            }
        }

        private void btnOpenRepairedFolder_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_lastSuccessfulOutputPath) || !File.Exists(_lastSuccessfulOutputPath))
            {
                return;
            }

            try
            {
                var explorerExe = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                // Explorer's custom parser expects /select,"<path>" (not "/select,<path>").
                Process.Start(new ProcessStartInfo(explorerExe, "/select,\"" + _lastSuccessfulOutputPath + "\"")
                {
                    UseShellExecute = false
                });
            }
            catch
            {
            }
        }

        private void btnCloseRepair_Click(object sender, EventArgs e)
        {
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_running && _activeTask != null && !_activeTask.IsCompleted && !_closingNow)
            {
                _closeAfterCancel = true;
                e.Cancel = true;
                btnStartRepair.Enabled = false;
                btnCloseRepair.Enabled = false;
                lblRepairStatus.Text = "Canceling active repair...";
                try { _cts?.Cancel(); } catch { }
                return;
            }

            try { _cts?.Cancel(); } catch { }
            base.OnFormClosing(e);
        }
    }
}
