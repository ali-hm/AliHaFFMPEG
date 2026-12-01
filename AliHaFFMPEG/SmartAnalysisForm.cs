using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AliHaFFMPEG.Core;
using Microsoft.Win32;

namespace AliHaFFMPEG
{
    public enum SmartApplyAction
    {
        None,
        ApplyPerFile,
        ApplySharedToAll
    }

    /// <summary>Pre-convert sample analyzer comparing codecs, containers, quality, and speed across queued files.</summary>
    public partial class SmartAnalysisForm : Form
    {
        private readonly string _ffmpegPath;
        private readonly string _ffprobePath;
        private readonly IReadOnlyList<QueueItem> _targetItems;
        private readonly ConversionSettings _baseSettings;
        private readonly IReadOnlyCollection<string> _availableEncoders;
        private readonly IReadOnlyCollection<string> _workingHardwareEncoders;
        private readonly bool _useVmaf;
        private readonly bool _supportsVmafThreads;
        private readonly EncoderCapabilities _capabilities;

        private CancellationTokenSource _cts;
        private Task _activeTask;
        private bool _running;
        private bool _closeAfterCancel;
        private bool _closingNow;
        private bool _suppressOptionSelection;
        private bool _showingSharedOptions;

        private SmartBatchAnalysisResult _lastResult;
        private readonly Dictionary<int, int> _chosenOptionByItem = new Dictionary<int, int>();
        private int _selectedSharedIndex;

        public SmartApplyAction AppliedAction { get; private set; } = SmartApplyAction.None;
        public Dictionary<QueueItem, SmartAnalysisCandidate> PerFileSelections { get; } = new Dictionary<QueueItem, SmartAnalysisCandidate>();
        public SmartAnalysisCandidate SharedSelection { get; private set; }

        public SmartAnalysisForm(
            string ffmpegPath,
            string ffprobePath,
            IReadOnlyList<QueueItem> targetItems,
            ConversionSettings baseSettings,
            IReadOnlyCollection<string> availableEncoders,
            IReadOnlyCollection<string> workingHardwareEncoders,
            bool useVmaf)
            : this(ffmpegPath, ffprobePath, targetItems, baseSettings, availableEncoders, workingHardwareEncoders, useVmaf, supportsVmafThreads: true)
        {
        }

        public SmartAnalysisForm(
            string ffmpegPath,
            string ffprobePath,
            IReadOnlyList<QueueItem> targetItems,
            ConversionSettings baseSettings,
            IReadOnlyCollection<string> availableEncoders,
            IReadOnlyCollection<string> workingHardwareEncoders,
            bool useVmaf,
            bool supportsVmafThreads)
            : this(ffmpegPath, ffprobePath, targetItems, baseSettings,
                new EncoderCapabilities(
                    availableEncoders: availableEncoders,
                    availableFilters: useVmaf ? new[] { "libvmaf", "ssim" } : new[] { "ssim" },
                    workingHardwareEncoders: workingHardwareEncoders,
                    supportsVmafThreads: supportsVmafThreads))
        {
        }

        public SmartAnalysisForm(
            string ffmpegPath,
            string ffprobePath,
            IReadOnlyList<QueueItem> targetItems,
            ConversionSettings baseSettings,
            EncoderCapabilities capabilities)
        {
            _ffmpegPath = ffmpegPath;
            _ffprobePath = ffprobePath;
            _targetItems = targetItems ?? Array.Empty<QueueItem>();
            _baseSettings = baseSettings?.Clone() ?? new ConversionSettings();
            _capabilities = capabilities ?? new EncoderCapabilities();
            _availableEncoders = _capabilities.AvailableEncoders;
            _workingHardwareEncoders = _capabilities.WorkingHardwareEncoders;
            _useVmaf = _capabilities.AvailableFilters.Contains("libvmaf");
            _supportsVmafThreads = _capabilities.SupportsVmafThreads;

            InitializeComponent();
            AppIcon.Apply(this);
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            lvFiles.AutoFitColumnIndex = 0;
            lvOptions.AutoFitColumnIndex = 1;

            cmbDepth.SelectedIndex = 1;
            cmbPerceptualMetric.SelectedIndex = _baseSettings.PerceptualMetric switch
            {
                PerceptualMetricMode.Xpsnr => 1,
                PerceptualMetricMode.Vmaf => 2,
                PerceptualMetricMode.Ssim => 3,
                _ => 0
            };
            chkSameContainer.Checked = false;
            if (_targetItems.Count > 5)
            {
                cmbBatchStrategy.Items.Add("Sample 3 representative files (shared setting)");
                cmbBatchStrategy.Items.Add($"Analyze all {_targetItems.Count} files individually");
                cmbBatchStrategy.SelectedIndex = 0;
                lblBatchStrategy.Visible = true;
                cmbBatchStrategy.Visible = true;
            }
            else
            {
                lblBatchStrategy.Visible = false;
                cmbBatchStrategy.Visible = false;
            }

            var scopeText = _targetItems.Count == 1 ? "1 file" : $"{_targetItems.Count} files";
            Text = $"Smart Analyze ({scopeText})";
            lblAnalysisStatus.Text = $"Ready to analyze {scopeText}. Choose depth and click Start Analysis.";
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (IsHandleCreated && !IsDisposed)
            {
                BeginInvoke(new Action(ApplyThemeColors));
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ApplyColumnBaseWidths();
            PopulateInitialFiles();
            ApplyThemeColors();
            UpdateActionButtons();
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
            pnlFilesCard.BackColor = hc ? SystemColors.Control : WorkbenchTheme.CardBg;
            pnlOptionsCard.BackColor = hc ? SystemColors.Control : WorkbenchTheme.CardBg;

            lblDepth.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblMetric.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblBatchStrategy.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblFilesTitle.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblOptionsTitle.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblAnalysisStatus.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextSecondary;
            lblFooterHint.ForeColor = hc ? SystemColors.ControlText : WorkbenchTheme.TextMuted;

            if (_running)
            {
                WorkbenchTheme.StyleSecondaryButton(btnStartAnalyze, hc);
                WorkbenchTheme.StyleSecondaryButton(btnApplyPerFile, hc);
                WorkbenchTheme.StyleSecondaryButton(btnApplyShared, hc);
            }
            else if (_lastResult == null)
            {
                WorkbenchTheme.StylePrimaryButton(btnStartAnalyze, hc);
                WorkbenchTheme.StyleSecondaryButton(btnApplyPerFile, hc);
                WorkbenchTheme.StyleSecondaryButton(btnApplyShared, hc);
            }
            else if (btnApplyPerFile.Enabled)
            {
                WorkbenchTheme.StyleSecondaryButton(btnStartAnalyze, hc);
                WorkbenchTheme.StylePrimaryButton(btnApplyPerFile, hc);
                WorkbenchTheme.StyleSecondaryButton(btnApplyShared, hc);
            }
            else if (btnApplyShared.Enabled)
            {
                WorkbenchTheme.StyleSecondaryButton(btnStartAnalyze, hc);
                WorkbenchTheme.StyleSecondaryButton(btnApplyPerFile, hc);
                WorkbenchTheme.StylePrimaryButton(btnApplyShared, hc);
            }
            else
            {
                WorkbenchTheme.StylePrimaryButton(btnStartAnalyze, hc);
                WorkbenchTheme.StyleSecondaryButton(btnApplyPerFile, hc);
                WorkbenchTheme.StyleSecondaryButton(btnApplyShared, hc);
            }

            RefreshFileListColors(hc);
            FitAllColumns();
        }

        private int ScalePx(int px)
        {
            return (int)Math.Round(px * DeviceDpi / 96.0);
        }

        private void ApplyColumnBaseWidths()
        {
            colInputSize.Width = ScalePx(80);
            colSelectedOption.Width = ScalePx(198);
            colEstOutput.Width = ScalePx(136);
            colQuality.Width = ScalePx(114);
            colEstTime.Width = ScalePx(74);
            colStatus.Width = ScalePx(122);
            colFile.Width = ScalePx(220);

            colOptRole.Width = ScalePx(188);
            colOptOutput.Width = ScalePx(136);
            colOptRatio.Width = ScalePx(68);
            colOptQuality.Width = ScalePx(118);
            colOptTime.Width = ScalePx(78);
            colOptSettings.Width = ScalePx(360);
        }

        private void FitAllColumns()
        {
            if (lvFiles != null && !lvFiles.IsDisposed)
            {
                lvFiles.FitAutoColumn();
            }
            if (lvOptions != null && !lvOptions.IsDisposed)
            {
                lvOptions.FitAutoColumn();
            }
        }

        private void lvFiles_SizeChanged(object sender, EventArgs e)
        {
            if (lvFiles != null && !lvFiles.IsDisposed)
            {
                lvFiles.FitAutoColumn();
            }
        }

        private void lvOptions_SizeChanged(object sender, EventArgs e)
        {
            if (lvOptions != null && !lvOptions.IsDisposed)
            {
                lvOptions.FitAutoColumn();
            }
        }

        private void PopulateInitialFiles()
        {
            lvFiles.BeginUpdate();
            try
            {
                lvFiles.Items.Clear();
                for (var i = 0; i < _targetItems.Count; i++)
                {
                    var qItem = _targetItems[i];
                    var sizeText = qItem.InputSizeBytes.HasValue && qItem.InputSizeBytes.Value > 0
                        ? MediaInfoReader.FormatFileSize(qItem.InputSizeBytes.Value)
                        : "-";
                    var lvi = new ListViewItem(Path.GetFileName(qItem.InputPath ?? $"Item {i + 1}")) { Tag = i };
                    lvi.SubItems.Add(sizeText);
                    lvi.SubItems.Add("-");
                    lvi.SubItems.Add("-");
                    lvi.SubItems.Add("-");
                    lvi.SubItems.Add("-");
                    lvi.SubItems.Add("Pending");
                    lvi.ToolTipText = qItem.InputPath ?? string.Empty;
                    lvFiles.Items.Add(lvi);
                }

                if (lvFiles.Items.Count > 0)
                {
                    lvFiles.Items[0].Selected = true;
                }
            }
            finally
            {
                lvFiles.EndUpdate();
            }
            lvFiles.FitAutoColumn();
        }

        private async void btnStartAnalyze_Click(object sender, EventArgs e)
        {
            if (_running)
            {
                try { _cts?.Cancel(); } catch { }
                lblAnalysisStatus.Text = "Canceling analysis...";
                return;
            }

            if (string.IsNullOrEmpty(_ffmpegPath))
            {
                MessageBox.Show(this, "ffmpeg.exe is required before analyzing.", "Smart Analyze",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            await RunAnalysisAsync().ConfigureAwait(true);
        }

        private async Task RunAnalysisAsync()
        {
            var depth = cmbDepth.SelectedIndex switch
            {
                0 => AnalysisDepth.Quick,
                2 => AnalysisDepth.Thorough,
                _ => AnalysisDepth.Balanced
            };
            var requestedMetric = cmbPerceptualMetric.SelectedIndex switch
            {
                1 => PerceptualMetricMode.Xpsnr,
                2 => PerceptualMetricMode.Vmaf,
                3 => PerceptualMetricMode.Ssim,
                _ => PerceptualMetricMode.Auto
            };
            var keepSameContainer = chkSameContainer.Checked;
            var mode = _targetItems.Count > 5 && cmbBatchStrategy.SelectedIndex == 0
                ? SmartBatchMode.SampleRepresentative
                : SmartBatchMode.AnalyzeAll;

            _running = true;
            _lastResult = null;
            _chosenOptionByItem.Clear();
            _selectedSharedIndex = 0;
            _cts?.Dispose();
            _cts = new CancellationTokenSource();

            cmbDepth.Enabled = false;
            cmbPerceptualMetric.Enabled = false;
            chkSameContainer.Enabled = false;
            cmbBatchStrategy.Enabled = false;
            btnApplyPerFile.Enabled = false;
            btnApplyShared.Enabled = false;
            btnStartAnalyze.Text = "&Cancel Analysis";
            prgAnalysis.Value = 0;
            lblAnalysisStatus.Text = "Preparing lossless sample slices...";
            ApplyThemeColors();

            var inputs = new List<SmartAnalysisInput>(_targetItems.Count);
            for (var i = 0; i < _targetItems.Count; i++)
            {
                inputs.Add(new SmartAnalysisInput
                {
                    ItemId = i,
                    InputPath = _targetItems[i].InputPath,
                    SourceInfo = _targetItems[i].SourceInfo,
                    InputSizeBytes = _targetItems[i].InputSizeBytes
                });
            }

            var progress = new Progress<SmartAnalysisProgress>(p =>
            {
                if (IsDisposed || Disposing || !_running)
                {
                    return;
                }
                prgAnalysis.Value = Math.Clamp(p.PercentComplete, 0, 100);
                lblAnalysisStatus.Text = $"File {p.CurrentFileIndex}/{p.TotalFiles}: {p.CurrentFileName} - {p.StageLabel}";
            });

            SmartBatchAnalysisResult result = null;
            Exception error = null;
            var wasCanceled = false;

            try
            {
                _activeTask = QualityOptimizer.AnalyzeBatchOptionsAsync(
                    _ffmpegPath,
                    _ffprobePath,
                    inputs,
                    _baseSettings,
                    depth,
                    mode,
                    _capabilities,
                    requestedMetric,
                    keepSameContainer,
                    progress,
                    logProgress: null,
                    _cts.Token);

                result = await ((Task<SmartBatchAnalysisResult>)_activeTask).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                wasCanceled = true;
            }
            catch (Exception ex)
            {
                error = ex;
            }
            finally
            {
                _running = false;
                _activeTask = null;
            }

            if (IsDisposed || Disposing)
            {
                return;
            }

            if (_closeAfterCancel)
            {
                _closingNow = true;
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }

            cmbDepth.Enabled = true;
            cmbPerceptualMetric.Enabled = true;
            chkSameContainer.Enabled = true;
            cmbBatchStrategy.Enabled = _targetItems.Count > 5;
            btnStartAnalyze.Enabled = true;
            btnStartAnalyze.Text = "&Re-analyze";

            if (wasCanceled)
            {
                prgAnalysis.Value = 0;
                lblAnalysisStatus.Text = "Analysis canceled.";
                btnStartAnalyze.Text = "&Start Analysis";
                UpdateActionButtons();
                ApplyThemeColors();
                return;
            }

            if (error != null)
            {
                prgAnalysis.Value = 0;
                lblAnalysisStatus.Text = "Analysis failed: " + error.Message;
                btnStartAnalyze.Text = "&Start Analysis";
                UpdateActionButtons();
                ApplyThemeColors();
                MessageBox.Show(this, "Smart analysis failed:\n\n" + error.Message, "Smart Analyze",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _lastResult = result;
            prgAnalysis.Value = 100;

            foreach (var fRes in result.FileResults)
            {
                if (!fRes.Skipped && fRes.Options.Count > 0)
                {
                    _chosenOptionByItem[fRes.ItemId] = Math.Clamp(fRes.SelectedCandidateIndex, 0, fRes.Options.Count - 1);
                }
            }

            PopulateCompletedFiles();
            RefreshOptionsListForCurrentSelection();
            UpdateSummaryBanner();
            UpdateActionButtons();
            ApplyThemeColors();
        }

        private void PopulateCompletedFiles()
        {
            if (_lastResult == null)
            {
                return;
            }

            var selectedIdx = lvFiles.SelectedIndices.Count > 0 ? lvFiles.SelectedIndices[0] : 0;
            var hc = SystemInformation.HighContrast;

            lvFiles.BeginUpdate();
            try
            {
                lvFiles.Items.Clear();
                foreach (var fRes in _lastResult.FileResults)
                {
                    var inputBytes = fRes.SourceInfo?.FileSizeBytes ??
                                     (fRes.ItemId >= 0 && fRes.ItemId < _targetItems.Count ? _targetItems[fRes.ItemId].InputSizeBytes : null);
                    var inputSizeText = inputBytes.HasValue && inputBytes.Value > 0
                        ? MediaInfoReader.FormatFileSize(inputBytes.Value)
                        : "-";

                    var lvi = new ListViewItem(fRes.FileName ?? $"Item {fRes.ItemId + 1}") { Tag = fRes.ItemId };
                    lvi.SubItems.Add(inputSizeText);

                    if (fRes.Skipped)
                    {
                        lvi.SubItems.Add("-");
                        lvi.SubItems.Add("-");
                        lvi.SubItems.Add("-");
                        lvi.SubItems.Add("-");
                        lvi.SubItems.Add(fRes.SkipReason ?? "Skipped");
                        lvi.ForeColor = hc ? SystemColors.GrayText : WorkbenchTheme.StatusCanceled;
                        lvi.ToolTipText = fRes.SkipReason ?? string.Empty;
                    }
                    else if (fRes.Options.Count > 0)
                    {
                        var chosenIdx = _chosenOptionByItem.TryGetValue(fRes.ItemId, out var cIdx)
                            ? Math.Clamp(cIdx, 0, fRes.Options.Count - 1)
                            : 0;
                        var opt = fRes.Options[chosenIdx];
                        lvi.SubItems.Add(FormatSelectedOptionCell(opt));
                        lvi.SubItems.Add(FormatCandidateOutputCell(opt, inputBytes));
                        lvi.SubItems.Add(FormatCandidateQualityCell(opt));
                        lvi.SubItems.Add(FormatCandidateTimeCell(opt));
                        lvi.SubItems.Add(fRes.IsAlreadyCompact ? "Already Compact" : "Ready");
                        lvi.ForeColor = hc
                            ? SystemColors.WindowText
                            : (fRes.IsAlreadyCompact ? WorkbenchTheme.StatusConverting : WorkbenchTheme.StatusDone);
                        lvi.ToolTipText = fRes.IsAlreadyCompact && !string.IsNullOrEmpty(fRes.AlreadyCompactNote)
                            ? fRes.AlreadyCompactNote
                            : opt.Summary;
                    }
                    else
                    {
                        lvi.SubItems.Add("-");
                        lvi.SubItems.Add("-");
                        lvi.SubItems.Add("-");
                        lvi.SubItems.Add("-");
                        lvi.SubItems.Add("No options");
                        lvi.ForeColor = hc ? SystemColors.GrayText : WorkbenchTheme.StatusFailed;
                    }

                    lvFiles.Items.Add(lvi);
                }

                if (lvFiles.Items.Count > 0)
                {
                    var clampSel = Math.Clamp(selectedIdx, 0, lvFiles.Items.Count - 1);
                    lvFiles.Items[clampSel].Selected = true;
                }
            }
            finally
            {
                lvFiles.EndUpdate();
            }
            lvFiles.FitAutoColumn();
        }

        private void RefreshSingleFileRow(int itemId)
        {
            if (_lastResult == null || itemId < 0 || itemId >= _lastResult.FileResults.Count)
            {
                return;
            }

            var fRes = _lastResult.FileResults[itemId];
            if (fRes.Skipped || fRes.Options.Count == 0)
            {
                return;
            }

            var chosenIdx = _chosenOptionByItem.TryGetValue(itemId, out var idx)
                ? Math.Clamp(idx, 0, fRes.Options.Count - 1)
                : 0;
            var opt = fRes.Options[chosenIdx];
            var inputBytes = fRes.SourceInfo?.FileSizeBytes ??
                             (itemId < _targetItems.Count ? _targetItems[itemId].InputSizeBytes : null);

            foreach (ListViewItem lvi in lvFiles.Items)
            {
                if (lvi.Tag is int rowItemId && rowItemId == itemId && lvi.SubItems.Count >= 6)
                {
                    lvi.SubItems[2].Text = FormatSelectedOptionCell(opt);
                    lvi.SubItems[3].Text = FormatCandidateOutputCell(opt, inputBytes);
                    lvi.SubItems[4].Text = FormatCandidateQualityCell(opt);
                    lvi.SubItems[5].Text = FormatCandidateTimeCell(opt);
                    lvi.ToolTipText = fRes.IsAlreadyCompact && !string.IsNullOrEmpty(fRes.AlreadyCompactNote)
                        ? fRes.AlreadyCompactNote
                        : opt.Summary;
                    break;
                }
            }
        }

        private void lvFiles_SelectedIndexChanged(object sender, EventArgs e)
        {
            RefreshOptionsListForCurrentSelection();
        }

        private void RefreshOptionsListForCurrentSelection()
        {
            _suppressOptionSelection = true;
            lvOptions.BeginUpdate();
            try
            {
                lvOptions.Items.Clear();
                _showingSharedOptions = false;

                if (_lastResult == null)
                {
                    lblOptionsTitle.Text = "Comparison Options";
                    return;
                }

                var selectedItemId = lvFiles.SelectedItems.Count > 0 && lvFiles.SelectedItems[0].Tag is int id
                    ? id
                    : 0;
                var fRes = selectedItemId >= 0 && selectedItemId < _lastResult.FileResults.Count
                    ? _lastResult.FileResults[selectedItemId]
                    : null;

                if (_lastResult.Mode == SmartBatchMode.SampleRepresentative &&
                    (fRes == null || fRes.Skipped || fRes.Options.Count == 0))
                {
                    ShowSharedOptionsInTable();
                    return;
                }

                if (fRes == null)
                {
                    lblOptionsTitle.Text = "Comparison Options";
                    return;
                }

                if (fRes.Skipped)
                {
                    lblOptionsTitle.Text = $"Options for {fRes.FileName} ({fRes.SkipReason})";
                    return;
                }

                lblOptionsTitle.Text = fRes.IsAlreadyCompact
                    ? $"Options for {fRes.FileName} - Already compact (<10% savings)"
                    : $"Comparison Options for {fRes.FileName}";

                var inputBytes = fRes.SourceInfo?.FileSizeBytes ??
                                 (fRes.ItemId >= 0 && fRes.ItemId < _targetItems.Count ? _targetItems[fRes.ItemId].InputSizeBytes : null);
                var chosenIdx = _chosenOptionByItem.TryGetValue(fRes.ItemId, out var cIdx)
                    ? Math.Clamp(cIdx, 0, fRes.Options.Count - 1)
                    : 0;

                for (var i = 0; i < fRes.Options.Count; i++)
                {
                    var opt = fRes.Options[i];
                    var lvi = CreateCandidateOptionRow(opt, inputBytes, i);
                    lvOptions.Items.Add(lvi);
                    if (i == chosenIdx)
                    {
                        lvi.Selected = true;
                    }
                }
            }
            finally
            {
                lvOptions.EndUpdate();
                _suppressOptionSelection = false;
            }
            lvOptions.FitAutoColumn();
        }

        private void ShowSharedOptionsInTable()
        {
            _showingSharedOptions = true;
            lblOptionsTitle.Text = $"Shared Batch Options (sampled {_lastResult.SampledIndices.Count} representative files)";
            if (_lastResult.SharedOptions.Count == 0)
            {
                return;
            }

            var chosen = Math.Clamp(_selectedSharedIndex, 0, _lastResult.SharedOptions.Count - 1);
            for (var i = 0; i < _lastResult.SharedOptions.Count; i++)
            {
                var opt = _lastResult.SharedOptions[i];
                var lvi = CreateCandidateOptionRow(opt, null, i);
                lvOptions.Items.Add(lvi);
                if (i == chosen)
                {
                    lvi.Selected = true;
                }
            }
        }

        private static ListViewItem CreateCandidateOptionRow(SmartAnalysisCandidate opt, long? inputBytes, int index)
        {
            var hc = SystemInformation.HighContrast;
            var lvi = new ListViewItem(opt.RoleLabel ?? "Option") { Tag = index };
            lvi.SubItems.Add(opt.Summary ?? string.Empty);
            lvi.SubItems.Add(FormatCandidateOutputCell(opt, inputBytes));
            lvi.SubItems.Add(opt.CompressionRatio.HasValue && opt.CompressionRatio.Value > 0
                ? opt.CompressionRatio.Value.ToString("0.0x", CultureInfo.InvariantCulture)
                : "-");
            lvi.SubItems.Add(FormatCandidateQualityCell(opt));
            lvi.SubItems.Add(FormatCandidateTimeCell(opt));
            lvi.ToolTipText = opt.Summary ?? string.Empty;
            if (!hc)
            {
                lvi.ForeColor = opt.Role == CandidateOptionRole.BalancedRecommendation
                    ? WorkbenchTheme.AccentText
                    : WorkbenchTheme.TextPrimary;
            }
            return lvi;
        }

        private void lvOptions_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressOptionSelection || _lastResult == null || lvOptions.SelectedItems.Count == 0)
            {
                return;
            }

            if (!(lvOptions.SelectedItems[0].Tag is int optIdx))
            {
                return;
            }

            if (_showingSharedOptions)
            {
                _selectedSharedIndex = optIdx;
                return;
            }

            if (lvFiles.SelectedItems.Count == 0 || !(lvFiles.SelectedItems[0].Tag is int itemId))
            {
                return;
            }

            _chosenOptionByItem[itemId] = optIdx;
            RefreshSingleFileRow(itemId);
        }

        private void lvOptions_DoubleClick(object sender, EventArgs e)
        {
            if (btnApplyPerFile.Enabled)
            {
                btnApplyPerFile_Click(sender, e);
            }
            else if (btnApplyShared.Enabled)
            {
                btnApplyShared_Click(sender, e);
            }
        }

        private void UpdateSummaryBanner()
        {
            if (_lastResult == null)
            {
                return;
            }

            var analyzedCount = _lastResult.FileResults.Count(r => !r.Skipped && r.Options.Count > 0);
            var compactCount = _lastResult.FileResults.Count(r => !r.Skipped && r.IsAlreadyCompact);

            if (analyzedCount == 0)
            {
                lblAnalysisStatus.Text = "No compatible video options were found for the selected items.";
                return;
            }

            if (_lastResult.Mode == SmartBatchMode.SampleRepresentative)
            {
                lblAnalysisStatus.Text =
                    $"Sampled {_lastResult.SampledIndices.Count} of {_lastResult.TotalTargetFiles} files ({_lastResult.MetricName}). Select a shared option and click Apply One Setting to All.";
                return;
            }

            var compactSuffix = compactCount > 0
                ? $" ({compactCount} already compact, under 10% savings)"
                : string.Empty;
            lblAnalysisStatus.Text =
                $"Analyzed {analyzedCount} file(s) using {_lastResult.MetricName}{compactSuffix}. Pick per-file choices or apply one shared setting.";
        }

        private void UpdateActionButtons()
        {
            var hasPerFile = _lastResult != null &&
                             _lastResult.Mode == SmartBatchMode.AnalyzeAll &&
                             _lastResult.FileResults.Any(r => !r.Skipped && r.Options.Count > 0);
            var hasShared = _lastResult != null &&
                            (_lastResult.SharedOptions.Count > 0 ||
                             _lastResult.FileResults.Any(r => !r.Skipped && r.Options.Count > 0));

            btnApplyPerFile.Enabled = !_running && hasPerFile;
            btnApplyShared.Enabled = !_running && hasShared;

            if (_running)
            {
                AcceptButton = null;
            }
            else if (btnApplyPerFile.Enabled)
            {
                AcceptButton = btnApplyPerFile;
            }
            else if (btnApplyShared.Enabled)
            {
                AcceptButton = btnApplyShared;
            }
            else
            {
                AcceptButton = btnStartAnalyze;
            }
        }

        private void btnApplyPerFile_Click(object sender, EventArgs e)
        {
            if (_lastResult == null || _lastResult.Mode != SmartBatchMode.AnalyzeAll)
            {
                return;
            }

            PerFileSelections.Clear();
            foreach (var fRes in _lastResult.FileResults)
            {
                if (fRes.Skipped || fRes.Options.Count == 0)
                {
                    continue;
                }
                if (fRes.ItemId < 0 || fRes.ItemId >= _targetItems.Count)
                {
                    continue;
                }

                var chosenIdx = _chosenOptionByItem.TryGetValue(fRes.ItemId, out var cIdx)
                    ? Math.Clamp(cIdx, 0, fRes.Options.Count - 1)
                    : 0;
                PerFileSelections[_targetItems[fRes.ItemId]] = fRes.Options[chosenIdx];
            }

            if (PerFileSelections.Count == 0)
            {
                return;
            }

            AppliedAction = SmartApplyAction.ApplyPerFile;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void btnApplyShared_Click(object sender, EventArgs e)
        {
            if (_lastResult == null)
            {
                return;
            }

            SmartAnalysisCandidate picked = null;
            if (_showingSharedOptions && _lastResult.SharedOptions.Count > 0)
            {
                picked = _lastResult.SharedOptions[Math.Clamp(_selectedSharedIndex, 0, _lastResult.SharedOptions.Count - 1)];
            }
            else
            {
                if (lvFiles.SelectedItems.Count > 0 && lvFiles.SelectedItems[0].Tag is int itemId &&
                    itemId >= 0 && itemId < _lastResult.FileResults.Count)
                {
                    var fRes = _lastResult.FileResults[itemId];
                    if (!fRes.Skipped && fRes.Options.Count > 0)
                    {
                        var chosenIdx = _chosenOptionByItem.TryGetValue(itemId, out var cIdx)
                            ? Math.Clamp(cIdx, 0, fRes.Options.Count - 1)
                            : 0;
                        var activeOpt = fRes.Options[chosenIdx];
                        picked = _lastResult.SharedOptions.FirstOrDefault(s =>
                            string.Equals(s.ArchetypeKey, activeOpt.ArchetypeKey, StringComparison.OrdinalIgnoreCase))
                            ?? activeOpt;
                    }
                }

                picked ??= _lastResult.SharedOptions.FirstOrDefault()
                           ?? _lastResult.FileResults.FirstOrDefault(r => !r.Skipped && r.Options.Count > 0)?.Options[0];
            }

            if (picked == null)
            {
                return;
            }

            SharedSelection = picked;
            AppliedAction = SmartApplyAction.ApplySharedToAll;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void btnCancelClose_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_running && _activeTask != null && !_activeTask.IsCompleted && !_closingNow)
            {
                _closeAfterCancel = true;
                e.Cancel = true;
                btnCancelClose.Enabled = false;
                btnStartAnalyze.Enabled = false;
                lblAnalysisStatus.Text = "Canceling analysis...";
                try { _cts?.Cancel(); } catch { }
                return;
            }

            try { _cts?.Cancel(); } catch { }
            base.OnFormClosing(e);
        }

        private void RefreshFileListColors(bool highContrast)
        {
            if (lvFiles == null || lvFiles.IsDisposed || _lastResult == null)
            {
                return;
            }

            foreach (ListViewItem lvi in lvFiles.Items)
            {
                if (!(lvi.Tag is int id) || id < 0 || id >= _lastResult.FileResults.Count)
                {
                    continue;
                }
                var fRes = _lastResult.FileResults[id];
                if (highContrast)
                {
                    lvi.ForeColor = fRes.Skipped ? SystemColors.GrayText : SystemColors.WindowText;
                }
                else
                {
                    lvi.ForeColor = fRes.Skipped
                        ? WorkbenchTheme.StatusCanceled
                        : (fRes.IsAlreadyCompact ? WorkbenchTheme.StatusConverting : WorkbenchTheme.StatusDone);
                }
            }
        }

        private static string FormatSelectedOptionCell(SmartAnalysisCandidate opt)
        {
            var roleTag = opt.Role switch
            {
                CandidateOptionRole.BalancedRecommendation => "Balanced",
                CandidateOptionRole.SmallestGoodSize => "Smallest",
                CandidateOptionRole.HighQuality => "Quality",
                CandidateOptionRole.FastestGpu => "Fastest",
                _ => opt.RoleLabel
            };
            return string.IsNullOrEmpty(roleTag) ? opt.ShortTag : $"{opt.ShortTag} ({roleTag})";
        }

        private static string FormatCandidateOutputCell(SmartAnalysisCandidate opt, long? inputBytes)
        {
            var effectiveInput = inputBytes ?? (opt.CompressionRatio.HasValue && opt.CompressionRatio.Value > 0
                ? (long)Math.Round(opt.EstimatedOutputBytes * opt.CompressionRatio.Value)
                : (long?)null);
            var text = MediaInfoReader.FormatCompactSavings(effectiveInput, opt.EstimatedOutputBytes, approximate: true);
            return !string.IsNullOrEmpty(text)
                ? text
                : "~" + MediaInfoReader.FormatFileSize(opt.EstimatedOutputBytes);
        }

        private static string FormatCandidateQualityCell(SmartAnalysisCandidate opt)
        {
            if (string.Equals(opt.MetricName, "VMAF", StringComparison.OrdinalIgnoreCase))
            {
                return string.Create(CultureInfo.InvariantCulture, $"VMAF {opt.QualityScore:0.0}");
            }
            if (string.Equals(opt.MetricName, "XPSNR", StringComparison.OrdinalIgnoreCase))
            {
                return string.Create(CultureInfo.InvariantCulture, $"XPSNR {opt.QualityScore:0.0} dB");
            }
            return string.Create(CultureInfo.InvariantCulture, $"SSIM {opt.QualityScore:0.000}");
        }

        private static string FormatCandidateTimeCell(SmartAnalysisCandidate opt)
        {
            return opt.EstimatedEncodeSeconds.HasValue
                ? "~" + TimeParser.FormatDuration(opt.EstimatedEncodeSeconds.Value)
                : "-";
        }
    }
}
