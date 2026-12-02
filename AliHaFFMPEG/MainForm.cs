using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AliHaFFMPEG.Core;
using Microsoft.Win32;

namespace AliHaFFMPEG
{
    public partial class MainForm : Form
    {
        private static readonly JsonSerializerOptions JsonReadOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        private static readonly JsonSerializerOptions JsonWriteOptions = new JsonSerializerOptions
        {
            WriteIndented = true
        };

        private sealed class BuiltInPresetListItem
        {
            public string Name { get; set; }
            public string Summary { get; set; }
            public override string ToString() => Name;
        }

        private List<CRFItem> _crfItems;
        private readonly List<BuiltInPresetListItem> _allBuiltInPresets = new List<BuiltInPresetListItem>();
        private MyPreset _currentPreset;
        private Dictionary<string, MyPreset> savedPresets = new Dictionary<string, MyPreset>(StringComparer.OrdinalIgnoreCase);
        private bool _rebindingPresets;
        private bool _suppressQuickPresetReset;
        private bool _applyingPreset;
        private bool _uiSettingsLoaded;
        private bool _settingsCorrupt;
        private string _settingsCorruptBackupPath;

        private string _ffmpegPath;
        private string _ffprobePath;
        private HashSet<string> _availableEncoders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> _availableFilters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> _availableHwAccels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private List<string> _workingHardwareEncoders = new List<string>();
        private EncoderCapabilities _capabilities = new EncoderCapabilities();
        private string _nvEncCPath;
        private string _qsvEncCPath;
        private string _vceEncCPath;
        private string _pendingVideoCodec;
        private string _pendingAudioCodec;
        private string _missingCodecWarning;
        private bool _encoderDetecting;
        private bool _pendingEncoderRefresh;
        private bool _supportsLibVmaf;
        private bool _filtersDetected;
        private string _updateRepository;
        private readonly CancellationTokenSource _formCts = new CancellationTokenSource();
        private CancellationTokenSource _encoderProbeCts;
        private CancellationTokenSource _convertCts;
        private System.Windows.Forms.Timer _mediaInfoTimer;

        private bool canceled;
        private bool converting;
        private double? _totalDurationSeconds;
        private double? _sourceAudioBitrateKbps;
        private bool? _selectedHasVideoStream;
        private bool _selectedIsStillImage;
        private MediaInfo _selectedMediaInfo;
        private DateTime _lastLogUiUpdate = DateTime.MinValue;
        private DateTime _lastProgressUiUpdate = DateTime.MinValue;
        private readonly object _uiLogLock = new object();
        private readonly StringBuilder _uiLogBuffer = new StringBuilder();
        private int _renderedLogLength;
        private readonly object _workersLock = new object();
        private readonly List<QueueItem> _activeWorkers = new List<QueueItem>();
        private readonly Dictionary<QueueItem, ConversionSettings> _activeItemSettings = new Dictionary<QueueItem, ConversionSettings>();
        private readonly object _logFileLock = new object();
        private int _activeBatchTotalItems;
        private int _activeBatchFinishedCount;
        private int _activeBatchMaxWorkers;
        private readonly object _progressLock = new object();
        private readonly object _externalPathsLock = new object();
        private readonly List<string> _pendingExternalPaths = new List<string>();
        private bool _formLoaded;
        private bool _closingConfirmed;
        private bool _suppressQueueStateSave;
        private readonly List<QueueItem> _queue = new List<QueueItem>();
        private readonly Queue<QueueItem> _queueProbeBacklog = new Queue<QueueItem>();
        private bool _queueProbeRunning;
        private string _lastRunArgs;
        private string _lastLogFile;
        private string _lastOutputPath;
        private string _lastRepairTier;
        private string _lastRepairContainer;
        private string _lastRepairReferencePath;

        private sealed class ItemRunOutcome
        {
            public int ExitCode { get; set; }
            public string ProbeLogHeader { get; set; }
            public string ErrorTailSnapshot { get; set; }
            public ConversionSettings EffectiveSettings { get; set; }
            public bool SkipLogWrite { get; set; }
        }

        public MainForm() : this(null)
        {
        }

        public MainForm(IEnumerable<string> startupPaths)
        {
            InitializeComponent();
            AppIcon.Apply(this);
            ConfigureDragDrop();
            if (startupPaths != null)
            {
                var sanitized = SingleInstanceChannel.SanitizeLaunchPaths(startupPaths);
                if (sanitized.Count > 0)
                {
                    _pendingExternalPaths.AddRange(sanitized);
                }
            }
            ofd.Filter = BuildMediaFilter();
            _mediaInfoTimer = new System.Windows.Forms.Timer { Interval = 100 };
            _mediaInfoTimer.Tick += (_, _) =>
            {
                _mediaInfoTimer.Stop();
                if (!IsDisposed && !Disposing)
                {
                    UpdateMediaInfoAsync(txtFilePath.Text);
                }
            };
            Resize += (_, _) => UpdateWrappedLabelWidths();
            pnlSidebar.SizeChanged += (_, _) => UpdateWrappedLabelWidths();
            pnlInspectorFooter.SizeChanged += (_, _) => UpdateWrappedLabelWidths();
            pnlMediaFooter.SizeChanged += (_, _) => UpdateWrappedLabelWidths();
            tabSubtitle.SizeChanged += (_, _) => UpdateWrappedLabelWidths();
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            ApplyThemeColors();
        }

        private int ScalePx(int px) => (int)Math.Round(px * DeviceDpi / 96.0);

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

            pnlSidebar.BackColor = highContrast ? SystemColors.Control : WorkbenchTheme.SidebarBg;
            pnlTopBar.BackColor = highContrast ? SystemColors.Control : WorkbenchTheme.WindowBg;
            pnlIoBar.BackColor = highContrast ? SystemColors.Control : WorkbenchTheme.CardBg;
            pnlQueueCard.BackColor = highContrast ? SystemColors.Control : WorkbenchTheme.CardBg;
            pnlMediaFooter.BackColor = highContrast ? SystemColors.Control : WorkbenchTheme.QueueFooterBg;
            pnlInspectorCard.BackColor = highContrast ? SystemColors.Control : WorkbenchTheme.CardBg;
            tlpInspectorHeader.BackColor = highContrast ? SystemColors.Control : WorkbenchTheme.CardBg;
            pnlInspectorFooter.BackColor = highContrast ? SystemColors.Control : WorkbenchTheme.HintStripBg;
            pnlStatusBar.BackColor = highContrast ? SystemColors.Control : WorkbenchTheme.FooterBg;

            lstBuiltInPresets.BackColor = highContrast ? SystemColors.Window : WorkbenchTheme.SidebarBg;
            lstBuiltInPresets.ForeColor = highContrast ? SystemColors.WindowText : WorkbenchTheme.TextPrimary;
            lstBuiltInPresets.ItemHeight = ScalePx(44);
            lstBuiltInPresets.Invalidate();

            lstQueue.BackColor = highContrast ? SystemColors.Window : WorkbenchTheme.InputBg;
            lstQueue.ForeColor = highContrast ? SystemColors.WindowText : WorkbenchTheme.TextPrimary;
            lstQueue.ApplyThemeMode();

            txtCommandLine.BackColor = highContrast ? SystemColors.Window : WorkbenchTheme.LogBg;
            txtCommandLine.ForeColor = highContrast ? SystemColors.WindowText : WorkbenchTheme.TextPrimary;
            txtAdvancedCommandPreview.BackColor = highContrast ? SystemColors.Window : WorkbenchTheme.LogBg;
            txtAdvancedCommandPreview.ForeColor = highContrast ? SystemColors.WindowText : WorkbenchTheme.TextPrimary;
            txtLog.BackColor = highContrast ? SystemColors.Window : WorkbenchTheme.LogBg;
            txtLog.ForeColor = highContrast ? SystemColors.WindowText : WorkbenchTheme.TextPrimary;

            lblSidebarTitle.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            labelQueue.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblInspectorTitle.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextPrimary;
            lblQueueCount.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextMuted;
            lblActiveSummary.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.AccentText;

            lblQueueEmpty.BackColor = highContrast ? SystemColors.Window : WorkbenchTheme.InputBg;
            lblQueueEmpty.ForeColor = highContrast ? SystemColors.WindowText : WorkbenchTheme.TextMuted;
            lblMediaInfo.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextSecondary;
            lblPresetInfo.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.AccentText;
            lblHwHint.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextMuted;
            lblCodecInfo.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextSecondary;
            lblSubtitleHint.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextMuted;
            lblWarnings.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.StatusFailed;
            lblProgress.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextSecondary;

            lblPresetModified.BackColor = highContrast ? SystemColors.Highlight : WorkbenchTheme.BadgeModifiedBg;
            lblPresetModified.ForeColor = highContrast ? SystemColors.HighlightText : WorkbenchTheme.BadgeModifiedFg;
            if (pnlRepairAlert != null && !pnlRepairAlert.IsDisposed)
            {
                pnlRepairAlert.BackColor = highContrast ? SystemColors.Info : WorkbenchTheme.BadgeModifiedBg;
            }
            if (lblRepairAlert != null && !lblRepairAlert.IsDisposed)
            {
                lblRepairAlert.ForeColor = highContrast ? SystemColors.InfoText : WorkbenchTheme.BadgeModifiedFg;
            }

            WorkbenchTheme.StylePrimaryButton(btnConvert, highContrast);
            WorkbenchTheme.StyleSecondaryButton(btnRepairMedia, highContrast);
            WorkbenchTheme.StyleSecondaryButton(btnRepairBroken, highContrast);
            WorkbenchTheme.ConfigureInspectorTabs(tabs, highContrast);
            RefreshQuickFlagChips();

            foreach (ListViewItem lvi in lstQueue.Items)
            {
                if (lvi.Tag is QueueItem item)
                {
                    lvi.ForeColor = GetQueueItemColor(item, highContrast);
                }
            }
        }

        private static Color GetQueueItemColor(QueueItem item, bool highContrast)
        {
            if (highContrast)
            {
                return SystemColors.WindowText;
            }
            if (item != null &&
                item.Status == QueueStatus.Pending &&
                item.RepairDiagnosis != null &&
                item.RepairDiagnosis.FailureKind != RepairFailureKind.Healthy)
            {
                return WorkbenchTheme.StatusFailed;
            }
            return GetQueueStatusColor(item?.Status ?? QueueStatus.Pending, highContrast);
        }

        private static Color GetQueueStatusColor(QueueStatus status, bool highContrast)
        {
            if (highContrast)
            {
                return SystemColors.WindowText;
            }
            return status switch
            {
                QueueStatus.Converting => WorkbenchTheme.StatusConverting,
                QueueStatus.Done => WorkbenchTheme.StatusDone,
                QueueStatus.KeptOriginal => WorkbenchTheme.AccentText,
                QueueStatus.Failed => WorkbenchTheme.StatusFailed,
                QueueStatus.Canceled => WorkbenchTheme.StatusCanceled,
                _ => WorkbenchTheme.StatusPending
            };
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            _currentPreset = new MyPreset();
            _crfItems = new List<CRFItem> { new CRFItem { Title = string.Empty, Number = -1 } };
            for (var i = 63; i >= 0; i--)
            {
                var title = i.ToString(CultureInfo.InvariantCulture);
                switch (i)
                {
                    case 63: title += " (Smallest / Lowest Quality)"; break;
                    case 34: title += " (AV1 Good Balance)"; break;
                    case 28: title += " (x265 Small)"; break;
                    case 25: title += " (OK for most cases)"; break;
                    case 23: title += " (Default)"; break;
                    case 18: title += " (High Quality)"; break;
                    case 0: title += " (Lossless and Large Output)"; break;
                }
                _crfItems.Add(new CRFItem { Number = i, Title = title });
            }

            cmbCrf.DataSource = _crfItems;
            cmbCrf.SelectedIndex = _crfItems.FindIndex(x => x.Number == 23);

            _ffmpegPath = FfmpegLocator.FindTool("ffmpeg.exe");
            _ffprobePath = FfmpegLocator.FindTool("ffprobe.exe");

            // Populate immediately with fallback lists so startup never freezes the UI thread;
            // real encoder + GPU detection runs asynchronously right below.
            ApplyCodecAndContainerLists(_availableEncoders, _workingHardwareEncoders, detecting: !string.IsNullOrEmpty(_ffmpegPath));
            cmbVideoCodec.SelectedIndex = 0;
            cmbOutputFormat.SelectedIndex = 0;
            cmbOutputName.SelectedIndex = 0;

            _allBuiltInPresets.Clear();
            foreach (var kvp in BuiltInPresets.All)
            {
                _allBuiltInPresets.Add(new BuiltInPresetListItem
                {
                    Name = kvp.Key,
                    Summary = BuiltInPresets.Describe(kvp.Value)
                });
            }
            PopulateBuiltInPresetsList(null);

            cmbQualityMode.SelectedIndex = 0;
            cmbTargetQuality.SelectedIndex = 0;
            cmbGpuQuality.SelectedIndex = 0;
            cmbWorkerConcurrency.SelectedIndex = 0;
            cmbHwPipeline.SelectedIndex = 0;
            cmbChunkingMode.SelectedIndex = 0;
            cmbMp4FastStart.SelectedIndex = 0;
            cmbPerceptualMetric.SelectedIndex = 0;
            cmbTurboGpuBackend.SelectedIndex = 0;
            chkPreventUpscale.Checked = true;
            chkHdrToneMap.Checked = true;
            chkKeepOriginalIfLarger.Checked = false;
            chkBackgroundMode.Checked = false;
            chkMultiGpuVendor.Checked = false;
            chkGpuSplitEncode.Checked = false;
            chkGpuDeinterlace.Checked = false;
            chkPerceptualHevc.Checked = false;
            chkAv1FastDecode.Checked = false;
            chkTwoPassLoudnorm.Checked = false;

            lblPresetInfo.Text = "Active preset: none. Pick a preset from the left sidebar or Browse All Presets.";
            SetPresetModified(false);
            LoadPresets();
            LoadUiSettings();
            RebuildCapabilitiesSnapshot();
            ProcessRunner.BackgroundModeDefault = chkBackgroundMode.Checked;
            _uiSettingsLoaded = true;
            cmbSavedPresets_SelectedIndexChanged(sender, e);
            UpdateControlStates();
            UpdateQueueEmptyState();
            lstQueue.AutoFitColumnIndex = 0;
            colEstimatedSize.Width = ScalePx(170);
            colStatus.Width = ScalePx(174);
            lstQueue_SizeChanged(lstQueue, EventArgs.Empty);
            ApplyThemeColors();
            UpdateWrappedLabelWidths();
            lblProgress.Text = "Ready.";

            var pendingRecovery = PrepareQueueRecoveryOnStartup();
            if (pendingRecovery != null)
            {
                _suppressQueueStateSave = true;
            }

            List<string> startupToQueue = null;
            lock (_externalPathsLock)
            {
                _formLoaded = true;
                if (_pendingExternalPaths.Count > 0)
                {
                    startupToQueue = new List<string>(_pendingExternalPaths);
                    _pendingExternalPaths.Clear();
                }
            }
            if (startupToQueue != null && startupToQueue.Count > 0)
            {
                AddFilesToQueue(startupToQueue);
            }

            if (_settingsCorrupt)
            {
                var backupNote = string.IsNullOrEmpty(_settingsCorruptBackupPath)
                    ? string.Empty
                    : $"\n\nA backup copy was saved to:\n{_settingsCorruptBackupPath}";
                MessageBox.Show(
                    "Your saved settings.json could not be read and default settings were loaded." + backupNote,
                    "Settings Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            if (string.IsNullOrEmpty(_ffmpegPath))
            {
                var answer = MessageBox.Show(
                    "ffmpeg.exe was not found.\n\nPut ffmpeg.exe (and ffprobe.exe) next to AliHaFFMPEG.exe, or add them to your PATH.\n\nDownload the official ffmpeg build now?",
                    "ffmpeg not found", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (answer == DialogResult.Yes)
                {
                    ShowAboutDialog();
                }
            }

            if (IsDisposed || Disposing)
            {
                return;
            }

            if (pendingRecovery != null)
            {
                BeginInvoke(new Action(() => PromptQueueRecoveryOnStartup(pendingRecovery)));
            }

            _ = RefreshEncodersAsync();
            _ = CheckForUpdatesSilentlyAsync();
        }

        private async Task RefreshEncodersAsync()
        {
            var oldCts = _encoderProbeCts;
            _encoderProbeCts = CancellationTokenSource.CreateLinkedTokenSource(_formCts.Token);
            try { oldCts?.Cancel(); } catch { }
            oldCts?.Dispose();
            var ct = _encoderProbeCts.Token;

            var ffmpeg = _ffmpegPath;
            if (string.IsNullOrEmpty(ffmpeg))
            {
                _encoderDetecting = false;
                _filtersDetected = false;
                _supportsLibVmaf = false;
                _availableEncoders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                _workingHardwareEncoders = new List<string>();
                ApplyCodecAndContainerLists(_availableEncoders, _workingHardwareEncoders, detecting: false);
                return;
            }

            _encoderDetecting = true;
            try
            {
                var encodersTask = EncoderCatalog.DetectAvailableAsync(ffmpeg, ct);
                var filtersTask = EncoderCatalog.DetectFiltersAsync(ffmpeg, ct);
                var hwAccelsTask = EncoderCatalog.DetectHwAccelsAsync(ffmpeg, ct);
                await Task.WhenAll(encodersTask, filtersTask, hwAccelsTask).ConfigureAwait(true);
                if (ct.IsCancellationRequested || IsDisposed || Disposing)
                {
                    return;
                }

                var available = await encodersTask;
                var filters = await filtersTask;
                var hwAccels = await hwAccelsTask;
                _supportsLibVmaf = filters.Contains("libvmaf");
                _filtersDetected = true;
                _availableEncoders = available;
                _availableFilters = filters;
                _availableHwAccels = hwAccels;
                _capabilities = new EncoderCapabilities(available, filters, hwAccels, _workingHardwareEncoders);
                if (converting)
                {
                    _pendingEncoderRefresh = true;
                }
                else
                {
                    ApplyCodecAndContainerLists(_availableEncoders, _workingHardwareEncoders, detecting: true);
                }

                var workingHwTask = EncoderCatalog.ProbeWorkingHardwareEncodersAsync(ffmpeg, available, ct);
                var vmafThreadsTask = _supportsLibVmaf
                    ? EncoderCatalog.DetectVmafThreadSupportAsync(ffmpeg, ct)
                    : Task.FromResult(false);
                await Task.WhenAll(workingHwTask, vmafThreadsTask).ConfigureAwait(true);
                if (ct.IsCancellationRequested || IsDisposed || Disposing)
                {
                    return;
                }

                var workingHw = await workingHwTask;
                _workingHardwareEncoders = workingHw;
                _supportsLibVmaf = filters.Contains("libvmaf");
                _filtersDetected = true;
                _capabilities = new EncoderCapabilities(
                    available,
                    filters,
                    hwAccels,
                    workingHw,
                    await vmafThreadsTask,
                    NativeGpuBackend.DiscoverInstalledTools(PresetsDir, _nvEncCPath, _qsvEncCPath, _vceEncCPath));
                _encoderDetecting = false;
                if (converting)
                {
                    _pendingEncoderRefresh = true;
                    UpdateSmartActionStates();
                    return;
                }
                ApplyCodecAndContainerLists(_availableEncoders, _workingHardwareEncoders, detecting: false);
                BuildParams();
                UpdateSmartActionStates();
            }
            catch (OperationCanceledException)
            {
                _encoderDetecting = false;
                UpdateSmartActionStates();
            }
            catch
            {
                _encoderDetecting = false;
                if (!IsDisposed && !Disposing && !converting)
                {
                    ApplyCodecAndContainerLists(_availableEncoders, _workingHardwareEncoders, detecting: false);
                }
                UpdateSmartActionStates();
            }
        }

        private void ApplyCodecAndContainerLists(
            HashSet<string> available, List<string> hardware, bool detecting)
        {
            var selectedVideo = _pendingVideoCodec ?? cmbVideoCodec.SelectedItem as string;
            var selectedAudio = _pendingAudioCodec ?? cmbAudioCodec.SelectedItem as string;
            var selectedFormat = cmbOutputFormat.SelectedItem as string;

            _applyingPreset = true;
            try
            {
                cmbVideoCodec.Items.Clear();
                cmbVideoCodec.Items.Add(string.Empty);
                foreach (var option in EncoderCatalog.AvailableVideoEncoders(available))
                {
                    cmbVideoCodec.Items.Add(option.Name);
                }
                if (hardware != null)
                {
                    foreach (var encoder in hardware)
                    {
                        cmbVideoCodec.Items.Add(encoder);
                    }
                }
                cmbVideoCodec.Items.Add("copy");

                cmbAudioCodec.Items.Clear();
                cmbAudioCodec.Items.Add(string.Empty);
                foreach (var option in EncoderCatalog.AvailableAudioEncoders(available))
                {
                    cmbAudioCodec.Items.Add(option.Name);
                }
                cmbAudioCodec.Items.Add("copy");

                cmbOutputFormat.Items.Clear();
                foreach (var container in ContainerCatalog.All)
                {
                    cmbOutputFormat.Items.Add(container.Extension);
                }

                if (RestoreComboSelection(cmbVideoCodec, selectedVideo, defaultIndex: 0) &&
                    string.Equals(selectedVideo, _pendingVideoCodec, StringComparison.OrdinalIgnoreCase))
                {
                    _pendingVideoCodec = null;
                }
                if (RestoreComboSelection(cmbAudioCodec, CommandBuilder.NormalizeAudioCodec(selectedAudio), defaultIndex: -1) &&
                    string.Equals(selectedAudio, _pendingAudioCodec, StringComparison.OrdinalIgnoreCase))
                {
                    _pendingAudioCodec = null;
                }
                if (!detecting)
                {
                    var dropped = new List<string>();
                    if (!string.IsNullOrEmpty(_pendingVideoCodec))
                    {
                        dropped.Add(_pendingVideoCodec);
                    }
                    if (!string.IsNullOrEmpty(_pendingAudioCodec))
                    {
                        dropped.Add(_pendingAudioCodec);
                    }
                    _missingCodecWarning = dropped.Count > 0
                        ? "Preset codec unavailable in installed ffmpeg: " + string.Join(", ", dropped) + "."
                        : null;
                    _pendingVideoCodec = null;
                    _pendingAudioCodec = null;
                }
                RestoreComboSelection(cmbOutputFormat, selectedFormat, defaultIndex: 0);
            }
            finally
            {
                _applyingPreset = false;
            }

            ofd.Filter = BuildMediaFilter();

            var hwCount = hardware?.Count ?? 0;
            var hwSummary = detecting
                ? "Probing hardware encoders... | "
                : hwCount > 0
                    ? "HW ready: " + string.Join(", ", hardware) + " | "
                    : "CPU encoding | ";

            lblHwHint.Text = hwSummary +
                             EncoderCatalog.AvailableVideoEncoders(available).Count + " video / " +
                             EncoderCatalog.AvailableAudioEncoders(available).Count + " audio encoders, " +
                             ContainerCatalog.All.Length + " containers.";
            UpdateWrappedLabelWidths();
        }

        private static bool RestoreComboSelection(ComboBox cmb, string value, int defaultIndex)
        {
            if (!string.IsNullOrEmpty(value))
            {
                var idx = cmb.FindStringExact(value);
                if (idx >= 0)
                {
                    cmb.SelectedIndex = idx;
                    return true;
                }
            }

            if (defaultIndex >= 0 && defaultIndex < cmb.Items.Count)
            {
                cmb.SelectedIndex = defaultIndex;
            }
            return false;
        }

        private static string BuildMediaFilter()
        {
            var media = string.Join(";", ContainerCatalog.InputExtensions.Select(e => "*" + e));
            var video = string.Join(";", ContainerCatalog.All
                .Where(c => !c.AudioOnly && !c.ImageOnly)
                .Select(c => "*." + c.Extension));
            var audio = string.Join(";", ContainerCatalog.All
                .Where(c => c.AudioOnly)
                .Select(c => "*." + c.Extension));
            return "Media Files|" + media + "|Video Files|" + video + "|Audio Files|" + audio + "|All Files|*.*";
        }

        private void ReloadTools()
        {
            _ffmpegPath = FfmpegLocator.FindTool("ffmpeg.exe");
            _ffprobePath = FfmpegLocator.FindTool("ffprobe.exe");
            _filtersDetected = false;
            _supportsLibVmaf = false;
            RebuildCapabilitiesSnapshot();
            _ = RefreshEncodersAsync();
            BuildParams();
        }

        private string UpdateRepository =>
            UpdateChecker.IsValidRepository(_updateRepository)
                ? _updateRepository
                : UpdateChecker.DefaultRepository;

        private void ShowAboutDialog()
        {
            using (var about = new AboutForm(
                AppContext.BaseDirectory,
                UpdateRepository,
                ReloadTools,
                () => converting,
                _capabilities,
                GetConfiguredRigayaPaths(),
                SetConfiguredRigayaPath))
            {
                about.ShowDialog(this);
                if (!IsDisposed && !Disposing && about.ToolsChanged)
                {
                    if (string.IsNullOrEmpty(_ffmpegPath))
                    {
                        ReloadTools();
                    }
                    else
                    {
                        RebuildCapabilitiesSnapshot();
                        BuildParams();
                    }
                }
            }
        }

        private void btnAbout_Click(object sender, EventArgs e)
        {
            ShowAboutDialog();
        }

        private void btnRepairMedia_Click(object sender, EventArgs e)
        {
            if (converting || _encoderDetecting)
            {
                return;
            }

            var seeds = new List<string>();
            if (lstQueue.SelectedItems.Count > 0)
            {
                foreach (ListViewItem lvi in lstQueue.SelectedItems)
                {
                    if (lvi.Tag is QueueItem qi && !string.IsNullOrWhiteSpace(qi.InputPath))
                    {
                        seeds.Add(qi.InputPath);
                    }
                }
            }
            else if (_queue.Count > 0)
            {
                seeds.AddRange(_queue.Select(x => x.InputPath));
            }
            else if (!string.IsNullOrWhiteSpace(txtFilePath.Text) && File.Exists(txtFilePath.Text.Trim()))
            {
                seeds.Add(txtFilePath.Text.Trim());
            }

            OpenRepairDialog(seeds);
        }

        private void btnRepairBroken_Click(object sender, EventArgs e)
        {
            if (converting || _encoderDetecting)
            {
                return;
            }

            var broken = _queue
                .Where(x => x.Status == QueueStatus.Pending &&
                            x.RepairDiagnosis != null &&
                            x.RepairDiagnosis.FailureKind != RepairFailureKind.Healthy)
                .Select(x => x.InputPath)
                .ToList();
            OpenRepairDialog(broken);
        }

        private void OpenRepairDialog(IReadOnlyList<string> seedFiles)
        {
            var dest = !string.IsNullOrWhiteSpace(txtDestFolder.Text) &&
                       Path.IsPathFullyQualified(txtDestFolder.Text.Trim()) &&
                       Directory.Exists(txtDestFolder.Text.Trim())
                ? txtDestFolder.Text.Trim()
                : null;

            using var dlg = new RepairMediaForm(
                _ffmpegPath,
                _ffprobePath,
                seedFiles,
                dest,
                _lastRepairTier,
                _lastRepairContainer,
                _lastRepairReferencePath);

            dlg.ShowDialog(this);

            _lastRepairTier = dlg.SelectedTier.ToString();
            _lastRepairContainer = dlg.SelectedContainer.ToString();
            _lastRepairReferencePath = string.IsNullOrWhiteSpace(dlg.SelectedReferencePath)
                ? null
                : dlg.SelectedReferencePath;
            SaveUiSettings();

            var estimateSettings = GetEstimateSettings();
            var anyUpdated = false;
            foreach (var res in dlg.CompletedResults)
            {
                var succeeded = res.Status == RepairOutcomeStatus.RepairedLossless ||
                                res.Status == RepairOutcomeStatus.RepairedReencoded ||
                                res.Status == RepairOutcomeStatus.SalvagedPartial;
                if (!succeeded || string.IsNullOrEmpty(res.OutputPath))
                {
                    continue;
                }

                _lastOutputPath = res.OutputPath;
                var updatedMatches = _queue.Where(x =>
                    x.Status != QueueStatus.Converting &&
                    string.Equals(x.InputPath, res.InputPath, StringComparison.OrdinalIgnoreCase)).ToList();
                foreach (var matchingItem in updatedMatches)
                {
                    matchingItem.RepairDiagnosis = null;
                    matchingItem.Error = null;
                    matchingItem.Status = QueueStatus.Done;
                    matchingItem.OutputPath = res.OutputPath;
                    matchingItem.OutputSizeBytes = res.Verification?.OutputSizeBytes;
                    matchingItem.ResultSummary = res.Summary;
                    RefreshQueueRow(matchingItem, estimateSettings);
                    anyUpdated = true;
                }
            }

            if (anyUpdated)
            {
                UpdateRepairAlertBanner();
                SaveQueueState();
                lblProgress.Text = $"Repair finished -> {Path.GetFileName(_lastOutputPath)}";
            }
        }

        private void UpdateRepairAlertBanner()
        {
            if (pnlRepairAlert == null || pnlRepairAlert.IsDisposed ||
                lblRepairAlert == null || lblRepairAlert.IsDisposed)
            {
                return;
            }

            var broken = _queue
                .Where(x => x.Status == QueueStatus.Pending &&
                            x.RepairDiagnosis != null &&
                            x.RepairDiagnosis.FailureKind != RepairFailureKind.Healthy &&
                            (x.RepairDiagnosis.IsRecoverable || x.RepairDiagnosis.RequiresReferenceClip))
                .ToList();

            if (converting || broken.Count == 0)
            {
                pnlRepairAlert.Visible = false;
                return;
            }

            var missingMoovCount = broken.Count(x => x.RepairDiagnosis.RequiresReferenceClip);
            lblRepairAlert.Text = missingMoovCount > 0
                ? $"{broken.Count} broken file(s) detected ({missingMoovCount} missing moov index) - use Repair Broken to recover."
                : $"{broken.Count} damaged file(s) detected in queue - use Repair Broken to recover.";
            pnlRepairAlert.Visible = true;
        }

        private async Task CheckForUpdatesSilentlyAsync()
        {
            if (string.Equals(Environment.GetEnvironmentVariable("ALIHA_SKIP_UPDATE_CHECK"), "1", StringComparison.Ordinal))
            {
                return;
            }

            try
            {
                var info = await UpdateChecker
                    .CheckForUpdateAsync(UpdateRepository, AppVersion.Get(), _formCts.Token)
                    .ConfigureAwait(true);
                if (info == null || IsDisposed || Disposing)
                {
                    return;
                }

                var repoSuffix = string.Equals(UpdateRepository, UpdateChecker.DefaultRepository, StringComparison.OrdinalIgnoreCase)
                    ? string.Empty
                    : $" (from {UpdateRepository})";
                if (MessageBox.Show(
                        "A newer version is available: " + (info.ReleaseName ?? info.TagName) + repoSuffix +
                        "\n\nOpen the About dialog to download and install it?",
                        "Update available", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes &&
                    !IsDisposed && !Disposing)
                {
                    ShowAboutDialog();
                }
            }
            catch
            {
                // offline, canceled, or the repository is not published yet - stay silent on startup
            }
        }

        #region Presets

        internal static string PresetsDir
        {
            get
            {
                var overrideDir = Environment.GetEnvironmentVariable("ALIHA_DATA_DIR");
                if (!string.IsNullOrWhiteSpace(overrideDir) && Path.IsPathRooted(overrideDir))
                {
                    return overrideDir;
                }
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AliHaFFMPEG");
            }
        }

        private static string PresetsPath => Path.Combine(PresetsDir, "presets.json");
        private static string QueueStatePath => Path.Combine(PresetsDir, "queue-state.json");

        private void LoadPresets()
        {
            try
            {
                savedPresets = new Dictionary<string, MyPreset>(StringComparer.OrdinalIgnoreCase);
                if (File.Exists(PresetsPath))
                {
                    var loaded = JsonSerializer.Deserialize<Dictionary<string, MyPreset>>(File.ReadAllText(PresetsPath), JsonReadOptions);
                    if (loaded != null)
                    {
                        foreach (var pair in loaded)
                        {
                            if (!string.IsNullOrWhiteSpace(pair.Key) && pair.Value != null)
                            {
                                savedPresets[pair.Key] = pair.Value;
                            }
                        }
                    }
                }
                else
                {
                    var legacyPath = Path.Combine(AppContext.BaseDirectory, "presets.settings");
                    if (File.Exists(legacyPath))
                    {
                        var loaded = JsonSerializer.Deserialize<Dictionary<string, MyPreset>>(File.ReadAllText(legacyPath), JsonReadOptions);
                        if (loaded != null)
                        {
                            foreach (var pair in loaded)
                            {
                                if (!string.IsNullOrWhiteSpace(pair.Key) && pair.Value != null)
                                {
                                    savedPresets[pair.Key] = pair.Value;
                                }
                            }
                        }
                        SavePresets();
                    }
                }

                RebindPresets();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load presets: " + ex.Message, "Presets",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                savedPresets = new Dictionary<string, MyPreset>(StringComparer.OrdinalIgnoreCase);
                RebindPresets();
            }
        }

        private void SavePresets()
        {
            try
            {
                AppUpdater.WriteFileAtomically(PresetsPath, JsonSerializer.Serialize(savedPresets, JsonWriteOptions));
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save presets: " + ex.Message, "Presets",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void RebindPresets(string selectName = null)
        {
            _rebindingPresets = true;
            try
            {
                cmbSavedPresets.DataSource = savedPresets.Values.Where(v => v != null).ToList();
                if (selectName != null)
                {
                    var items = cmbSavedPresets.Items.Cast<MyPreset>().ToList();
                    var idx = items.FindIndex(p => string.Equals(p.PresetName, selectName, StringComparison.OrdinalIgnoreCase));
                    if (idx >= 0)
                    {
                        cmbSavedPresets.SelectedIndex = idx;
                    }
                }
            }
            finally
            {
                _rebindingPresets = false;
            }
        }

        private static void SelectCombo(ComboBox cmb, string value)
        {
            cmb.SelectedIndex = string.IsNullOrEmpty(value) ? -1 : cmb.FindStringExact(value);
        }

        private void ApplyPreset(MyPreset preset)
        {
            if (preset == null)
            {
                return;
            }

            _applyingPreset = true;
            try
            {
                if (preset.CRF.HasValue)
                {
                    cmbCrf.SelectedIndex = _crfItems.FindIndex(x => x.Number == preset.CRF.Value);
                }
                else
                {
                    cmbCrf.SelectedIndex = -1;
                }

                SelectCombo(cmbVideoCodec, preset.VideoCodec);
                _pendingVideoCodec = !string.IsNullOrEmpty(preset.VideoCodec) && cmbVideoCodec.SelectedIndex < 0
                    ? preset.VideoCodec
                    : null;
                var normalizedAudio = CommandBuilder.NormalizeAudioCodec(preset.AudioCodec);
                SelectCombo(cmbAudioCodec, normalizedAudio);
                _pendingAudioCodec = !string.IsNullOrEmpty(normalizedAudio) && cmbAudioCodec.SelectedIndex < 0
                    ? normalizedAudio
                    : null;
                SelectCombo(cmbProfile, preset.Profile);
                SelectCombo(cmbLevel, preset.Level);
                SelectCombo(cmbPreset, preset.Preset);
                SelectCombo(cmbTune, preset.Tune);
                SelectCombo(cmbPixFormat, preset.PixFormat);
                SelectCombo(cmbOutputFormat, preset.Format);
                SelectCombo(cmbScale, preset.Scale);
                SelectCombo(cmbFps, preset.Fps);
                SelectCombo(cmbAudioBitrate, preset.AudioBitrate);
                SelectCombo(cmbSubs, preset.Subs);
                cmbQualityMode.SelectedIndex = preset.QualityMode == "Bitrate" ? 1 :
                    preset.QualityMode == "TargetSizeMb" ? 2 :
                    string.Equals(preset.QualityMode, "AutoOptimal", StringComparison.OrdinalIgnoreCase) ? 3 : 0;
                cmbTargetQuality.SelectedIndex = string.Equals(preset.TargetQuality, "High", StringComparison.OrdinalIgnoreCase) ? 1 :
                    string.Equals(preset.TargetQuality, "Compact", StringComparison.OrdinalIgnoreCase) ? 2 : 0;
                chkPreventUpscale.Checked = preset.PreventUpscale ?? true;
                chkTwoPass.Checked = preset.TwoPass ?? false;
                chkHdrToneMap.Checked = !string.IsNullOrWhiteSpace(preset.HdrMode) &&
                    string.Equals(preset.HdrMode, "DisableToneMapping", StringComparison.OrdinalIgnoreCase)
                    ? false
                    : true;
                cmbChunkingMode.SelectedIndex = ParseChunkingModeIndex(preset.ChunkingMode, preset.ChunkedParallel);
                chkTwoPassLoudnorm.Checked = preset.TwoPassLoudnorm ?? false;
                cmbGpuQuality.SelectedIndex = ParseGpuQualityIndex(preset.GpuQuality);
                chkGpuSplitEncode.Checked = preset.GpuSplitEncode ?? false;
                chkGpuDeinterlace.Checked = preset.GpuDeinterlace ?? false;
                chkPerceptualHevc.Checked = preset.PerceptualHevc ?? false;
                chkAv1FastDecode.Checked = preset.Av1FastDecode ?? false;
                if (!string.IsNullOrWhiteSpace(preset.Mp4FastStart))
                {
                    cmbMp4FastStart.SelectedIndex = ParseMp4FastStartIndex(preset.Mp4FastStart);
                }
                if (!string.IsNullOrWhiteSpace(preset.PerceptualMetric))
                {
                    cmbPerceptualMetric.SelectedIndex = ParsePerceptualMetricIndex(preset.PerceptualMetric);
                }
                txtVideoBitrate.Text = preset.VideoBitrate ?? string.Empty;
                txtTargetSizeMB.Text = preset.TargetSizeMb ?? string.Empty;
                txtExtraArgs.Text = preset.ExtraArgs ?? string.Empty;
            }
            finally
            {
                _applyingPreset = false;
            }

            BuildParams();
        }

        private void ApplyConversionSettingsToControls(ConversionSettings cs, string summaryLabel)
        {
            if (cs == null)
            {
                return;
            }

            ClearBuiltInPresetSelection();
            if (cmbSavedPresets.SelectedIndex >= 0)
            {
                _rebindingPresets = true;
                try { cmbSavedPresets.SelectedIndex = -1; }
                finally { _rebindingPresets = false; }
            }

            _applyingPreset = true;
            try
            {
                if (cs.Crf.HasValue)
                {
                    cmbCrf.SelectedIndex = _crfItems.FindIndex(x => x.Number == cs.Crf.Value);
                }
                else
                {
                    cmbCrf.SelectedIndex = -1;
                }

                SelectCombo(cmbVideoCodec, cs.VideoCodec);
                _pendingVideoCodec = !string.IsNullOrEmpty(cs.VideoCodec) && cmbVideoCodec.SelectedIndex < 0
                    ? cs.VideoCodec
                    : null;
                var normalizedAudio = CommandBuilder.NormalizeAudioCodec(cs.AudioCodec);
                SelectCombo(cmbAudioCodec, normalizedAudio);
                _pendingAudioCodec = !string.IsNullOrEmpty(normalizedAudio) && cmbAudioCodec.SelectedIndex < 0
                    ? normalizedAudio
                    : null;
                SelectCombo(cmbProfile, cs.Profile);
                SelectCombo(cmbLevel, cs.Level);
                SelectCombo(cmbPreset, cs.EncoderPreset);
                SelectCombo(cmbTune, cs.Tune);
                SelectCombo(cmbPixFormat, cs.PixFormat);
                SelectCombo(cmbOutputFormat, cs.Format);
                SelectCombo(cmbScale, cs.ScaleHeight);
                SelectCombo(cmbFps, cs.Fps);
                SelectCombo(cmbAudioBitrate, cs.AudioBitrate);
                SelectCombo(cmbSubs, cs.Subtitles);
                cmbQualityMode.SelectedIndex = cs.QualityMode switch
                {
                    QualityMode.Bitrate => 1,
                    QualityMode.TargetSizeMb => 2,
                    QualityMode.AutoOptimal => 3,
                    _ => 0
                };
                cmbTargetQuality.SelectedIndex = cs.TargetQuality switch
                {
                    QualityTargetLevel.High => 1,
                    QualityTargetLevel.Compact => 2,
                    _ => 0
                };
                chkPreventUpscale.Checked = cs.PreventUpscale;
                chkTwoPass.Checked = cs.TwoPass;
                chkTwoPassLoudnorm.Checked = cs.TwoPassLoudnorm;
                cmbChunkingMode.SelectedIndex = (int)cs.ChunkingMode;
                chkHdrToneMap.Checked = cs.HdrMode != HdrHandlingMode.DisableToneMapping;
                cmbGpuQuality.SelectedIndex = cs.GpuQuality switch
                {
                    GpuQualityProfile.UltraHighQuality => 1,
                    GpuQualityProfile.UltraHighQualityTemporal => 2,
                    _ => 0
                };
                chkGpuSplitEncode.Checked = cs.GpuSplitEncode;
                chkGpuDeinterlace.Checked = cs.GpuDeinterlace;
                chkPerceptualHevc.Checked = cs.PerceptualHevc;
                chkAv1FastDecode.Checked = cs.Av1FastDecode;
                cmbMp4FastStart.SelectedIndex = (int)cs.Mp4FastStart;
                cmbPerceptualMetric.SelectedIndex = (int)cs.PerceptualMetric;
                txtVideoBitrate.Text = cs.VideoBitrate ?? string.Empty;
                txtTargetSizeMB.Text = cs.TargetSizeMb.HasValue
                    ? cs.TargetSizeMb.Value.ToString("0.####", CultureInfo.InvariantCulture)
                    : string.Empty;
                txtTrimStart.Text = cs.TrimStartSeconds.HasValue
                    ? TimeParser.FormatSeconds(cs.TrimStartSeconds.Value)
                    : string.Empty;
                txtTrimEnd.Text = cs.TrimEndSeconds.HasValue
                    ? TimeParser.FormatSeconds(cs.TrimEndSeconds.Value)
                    : string.Empty;
                txtExtraArgs.Text = cs.ExtraArgs ?? string.Empty;
            }
            finally
            {
                _applyingPreset = false;
            }

            SetPresetModified(false);
            if (lblPresetInfo != null)
            {
                lblPresetInfo.Text = string.IsNullOrEmpty(summaryLabel)
                    ? "Active preset: Smart Analysis (shared)."
                    : "Active preset: Smart Analysis (shared) - " + summaryLabel;
            }
            BuildParams();
        }

        private void CapturePreset()
        {
            _currentPreset = new MyPreset();
            if (cmbCrf.SelectedItem is CRFItem crfItem && crfItem.Number != -1)
            {
                _currentPreset.CRF = crfItem.Number;
            }
            _currentPreset.VideoCodec = _pendingVideoCodec ?? ComboValue(cmbVideoCodec);
            _currentPreset.AudioCodec = _pendingAudioCodec ?? ComboValue(cmbAudioCodec);
            _currentPreset.Profile = ComboValue(cmbProfile);
            _currentPreset.Level = cmbProfile.Enabled && cmbProfile.SelectedIndex > 0 ? ComboValue(cmbLevel) : null;
            _currentPreset.Preset = ComboValue(cmbPreset);
            _currentPreset.Tune = ComboValue(cmbTune);
            _currentPreset.PixFormat = ComboValue(cmbPixFormat);
            _currentPreset.Format = cmbOutputFormat.SelectedItem as string;
            _currentPreset.Scale = ComboValue(cmbScale);
            _currentPreset.PreventUpscale = chkPreventUpscale.Checked ? (bool?)true : false;
            _currentPreset.Fps = ComboValue(cmbFps);
            _currentPreset.AudioBitrate = ComboValue(cmbAudioBitrate);
            _currentPreset.Subs = ComboValue(cmbSubs);
            _currentPreset.QualityMode = cmbQualityMode.SelectedIndex == 1 ? "Bitrate" :
                cmbQualityMode.SelectedIndex == 2 ? "TargetSizeMb" :
                cmbQualityMode.SelectedIndex == 3 ? "AutoOptimal" : "Crf";
            _currentPreset.TargetQuality = cmbQualityMode.SelectedIndex == 3
                ? (cmbTargetQuality.SelectedIndex == 1 ? "High" :
                    cmbTargetQuality.SelectedIndex == 2 ? "Compact" : "Balanced")
                : null;
            _currentPreset.TwoPass = chkTwoPass.Checked ? (bool?)true : null;
            _currentPreset.HdrMode = chkHdrToneMap.Checked ? null : "DisableToneMapping";
            _currentPreset.TwoPassLoudnorm = chkTwoPassLoudnorm.Checked ? (bool?)true : null;
            _currentPreset.ChunkedParallel = cmbChunkingMode.SelectedIndex > 0 ? (bool?)true : null;
            _currentPreset.ChunkingMode = cmbChunkingMode.SelectedIndex switch
            {
                1 => "FastKeyframe",
                2 => "SceneCut",
                3 => "SceneCutTargetQuality",
                _ => null
            };
            _currentPreset.GpuQuality = cmbGpuQuality.SelectedIndex switch
            {
                1 => "UltraHighQuality",
                2 => "UltraHighQualityTemporal",
                _ => null
            };
            _currentPreset.GpuSplitEncode = chkGpuSplitEncode.Checked ? (bool?)true : null;
            _currentPreset.GpuDeinterlace = chkGpuDeinterlace.Checked ? (bool?)true : null;
            _currentPreset.PerceptualHevc = chkPerceptualHevc.Checked ? (bool?)true : null;
            _currentPreset.Av1FastDecode = chkAv1FastDecode.Checked ? (bool?)true : null;
            _currentPreset.Mp4FastStart = cmbMp4FastStart.SelectedIndex switch
            {
                1 => "PreReservedFastStart",
                2 => "Fragmented",
                3 => "LocalStandard",
                _ => null
            };
            _currentPreset.PerceptualMetric = cmbPerceptualMetric.SelectedIndex switch
            {
                1 => "Xpsnr",
                2 => "Vmaf",
                3 => "Ssim",
                _ => null
            };
            _currentPreset.VideoBitrate = NullIfEmpty(txtVideoBitrate.Text.Trim());
            var targetSize = ParseNullableDouble(txtTargetSizeMB.Text);
            _currentPreset.TargetSizeMb = targetSize.HasValue
                ? targetSize.Value.ToString("0.####", CultureInfo.InvariantCulture)
                : null;
            var extra = txtExtraArgs.Text.Trim();
            _currentPreset.ExtraArgs = extra.Length > 0 ? extra : null;
        }

        private void btnSavePreset_Click(object sender, EventArgs e)
        {
            using (var frm = new PresetNameForm())
            {
                if (cmbSavedPresets.SelectedItem is MyPreset myPreset)
                {
                    frm.PresetName = myPreset.PresetName;
                }

                if (frm.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                var newName = (frm.PresetName ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(newName))
                {
                    MessageBox.Show("Invalid Preset Name");
                    return;
                }

                if (savedPresets.ContainsKey(newName) &&
                    MessageBox.Show("Preset Name already exists do you want to overwrite it?", "Confirm",
                        MessageBoxButtons.YesNo) != DialogResult.Yes)
                {
                    return;
                }

                CapturePreset();
                _currentPreset.PresetName = newName;
                savedPresets[newName] = _currentPreset;
                SavePresets();
                RebindPresets(newName);
                SetPresetModified(false);
                lblPresetInfo.Text = "Active preset: " + newName + " (saved) - " +
                                     BuiltInPresets.Describe(_currentPreset);
            }
        }

        private void btnDeletePreset_Click(object sender, EventArgs e)
        {
            if (!(cmbSavedPresets.SelectedItem is MyPreset myPreset))
            {
                return;
            }

            if (MessageBox.Show($"Delete preset \"{myPreset.PresetName}\"?", "Confirm Delete",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            savedPresets.Remove(myPreset.PresetName);
            SavePresets();
            RebindPresets();
            if (cmbSavedPresets.SelectedItem is MyPreset next)
            {
                ApplyPreset(next);
                SetPresetModified(false);
                lblPresetInfo.Text = "Active preset: " + next.PresetName + " (saved) - " +
                                     BuiltInPresets.Describe(next);
            }
            else
            {
                _missingCodecWarning = null;
                SetPresetModified(false);
                lblPresetInfo.Text = "Active preset: none. Pick a preset from the left sidebar or Browse All Presets.";
                BuildParams();
            }
        }

        private void cmbSavedPresets_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_rebindingPresets)
            {
                return;
            }

            if (cmbSavedPresets.SelectedItem is MyPreset myPreset)
            {
                ClearBuiltInPresetSelection();
                ApplyPreset(myPreset);
                SetPresetModified(false);
                lblPresetInfo.Text = "Active preset: " + myPreset.PresetName + " (saved) - " +
                                     BuiltInPresets.Describe(myPreset);
            }
        }

        private void PopulateBuiltInPresetsList(string filter)
        {
            var query = (filter ?? string.Empty).Trim();
            var previousName = (lstBuiltInPresets.SelectedItem as BuiltInPresetListItem)?.Name;

            _suppressQuickPresetReset = true;
            lstBuiltInPresets.BeginUpdate();
            try
            {
                lstBuiltInPresets.Items.Clear();
                foreach (var item in _allBuiltInPresets)
                {
                    if (!string.IsNullOrEmpty(query) &&
                        item.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                        item.Summary.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    lstBuiltInPresets.Items.Add(item);
                }

                if (!string.IsNullOrEmpty(previousName))
                {
                    SelectBuiltInPresetByName(previousName);
                }
            }
            finally
            {
                lstBuiltInPresets.EndUpdate();
                _suppressQuickPresetReset = false;
            }
        }

        private void SelectBuiltInPresetByName(string presetName)
        {
            if (string.IsNullOrEmpty(presetName))
            {
                return;
            }
            for (var i = 0; i < lstBuiltInPresets.Items.Count; i++)
            {
                if (lstBuiltInPresets.Items[i] is BuiltInPresetListItem item &&
                    string.Equals(item.Name, presetName, StringComparison.OrdinalIgnoreCase))
                {
                    lstBuiltInPresets.SelectedIndex = i;
                    return;
                }
            }
        }

        private void ClearBuiltInPresetSelection()
        {
            if (lstBuiltInPresets.SelectedIndex >= 0)
            {
                _suppressQuickPresetReset = true;
                try
                {
                    lstBuiltInPresets.SelectedIndex = -1;
                }
                finally
                {
                    _suppressQuickPresetReset = false;
                }
            }
        }

        private void txtPresetFilter_TextChanged(object sender, EventArgs e)
        {
            PopulateBuiltInPresetsList(txtPresetFilter.Text);
        }

        private void lstBuiltInPresets_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_rebindingPresets || _suppressQuickPresetReset || _applyingPreset)
            {
                return;
            }

            if (lstBuiltInPresets.SelectedItem is BuiltInPresetListItem item &&
                BuiltInPresets.All.TryGetValue(item.Name, out var preset))
            {
                if (cmbSavedPresets.SelectedIndex >= 0)
                {
                    _rebindingPresets = true;
                    try { cmbSavedPresets.SelectedIndex = -1; }
                    finally { _rebindingPresets = false; }
                }

                ApplyPreset(preset);
                SetPresetModified(false);
                lblPresetInfo.Text = "Active preset: " + item.Name + " - " + item.Summary;
            }
        }

        private void lstBuiltInPresets_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= lstBuiltInPresets.Items.Count)
            {
                return;
            }

            if (!(lstBuiltInPresets.Items[e.Index] is BuiltInPresetListItem item))
            {
                return;
            }

            var hc = SystemInformation.HighContrast;
            var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            var bg = hc
                ? (selected ? SystemColors.Highlight : SystemColors.Window)
                : (selected ? WorkbenchTheme.SelectedRowBg : WorkbenchTheme.SidebarBg);
            var titleColor = hc
                ? (selected ? SystemColors.HighlightText : SystemColors.WindowText)
                : (selected ? Color.White : WorkbenchTheme.TextPrimary);
            var subColor = hc
                ? (selected ? SystemColors.HighlightText : SystemColors.GrayText)
                : (selected ? WorkbenchTheme.TextPrimary : WorkbenchTheme.TextMuted);

            using (var backBrush = new SolidBrush(bg))
            {
                e.Graphics.FillRectangle(backBrush, e.Bounds);
            }

            if (selected)
            {
                var barWidth = Math.Max(3, ScalePx(3));
                using var barBrush = new SolidBrush(hc ? SystemColors.HighlightText : WorkbenchTheme.AccentBorder);
                e.Graphics.FillRectangle(barBrush, e.Bounds.X, e.Bounds.Y + 2, barWidth, Math.Max(1, e.Bounds.Height - 4));
            }

            var padX = ScalePx(10);
            var topPad = ScalePx(4);
            var titleHeight = Math.Max(ScalePx(18), e.Font?.Height ?? 16);
            var titleRect = new Rectangle(
                e.Bounds.X + padX,
                e.Bounds.Y + topPad,
                Math.Max(20, e.Bounds.Width - padX - ScalePx(6)),
                titleHeight);
            var subRect = new Rectangle(
                e.Bounds.X + padX,
                e.Bounds.Y + topPad + titleHeight,
                Math.Max(20, e.Bounds.Width - padX - ScalePx(6)),
                Math.Max(14, e.Bounds.Height - topPad - titleHeight - ScalePx(2)));

            using var titleFont = new Font(lstBuiltInPresets.Font, FontStyle.Bold);
            using var subFont = new Font(lstBuiltInPresets.Font.FontFamily, Math.Max(7.5F, lstBuiltInPresets.Font.Size - 0.75F));

            TextRenderer.DrawText(
                e.Graphics,
                item.Name,
                titleFont,
                titleRect,
                titleColor,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            TextRenderer.DrawText(
                e.Graphics,
                item.Summary,
                subFont,
                subRect,
                subColor,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            if (!hc && e.Index < lstBuiltInPresets.Items.Count - 1)
            {
                using var sepPen = new Pen(WorkbenchTheme.BorderSubtle);
                e.Graphics.DrawLine(sepPen, e.Bounds.Left + padX, e.Bounds.Bottom - 1, e.Bounds.Right - ScalePx(6), e.Bounds.Bottom - 1);
            }

            e.DrawFocusRectangle();
        }

        private void SetPresetModified(bool modified)
        {
            if (lblPresetModified != null && !lblPresetModified.IsDisposed)
            {
                lblPresetModified.Visible = modified;
            }
        }

        private void btnBrowsePresets_Click(object sender, EventArgs e)
        {
            using (var frm = new PresetBrowserForm())
            {
                if (frm.ShowDialog(this) != DialogResult.OK || frm.SelectedPreset == null)
                {
                    return;
                }

                ApplyPreset(frm.SelectedPreset);
                SetPresetModified(false);

                if (!string.IsNullOrEmpty(txtPresetFilter.Text))
                {
                    txtPresetFilter.Text = string.Empty;
                }

                _suppressQuickPresetReset = true;
                try
                {
                    SelectBuiltInPresetByName(frm.SelectedPreset.PresetName);
                }
                finally
                {
                    _suppressQuickPresetReset = false;
                }

                lblPresetInfo.Text = "Active preset: " + frm.SelectedPreset.PresetName + " - " +
                                     BuiltInPresets.Describe(frm.SelectedPreset);
            }
        }

        #endregion

        #region Command building

        private void SettingChanged(object sender, EventArgs e)
        {
            if (!_applyingPreset)
            {
                if (ReferenceEquals(sender, cmbVideoCodec))
                {
                    _pendingVideoCodec = null;
                    _missingCodecWarning = null;
                }
                if (ReferenceEquals(sender, cmbAudioCodec))
                {
                    _pendingAudioCodec = null;
                    _missingCodecWarning = null;
                }
                if (ReferenceEquals(sender, cmbOutputFormat))
                {
                    var fmt = cmbOutputFormat.SelectedItem as string;
                    if (CommandBuilder.IsAudioOnlyFormat(fmt))
                    {
                        _pendingVideoCodec = null;
                    }
                    else if (string.Equals(fmt, "gif", StringComparison.OrdinalIgnoreCase))
                    {
                        _pendingVideoCodec = null;
                        _pendingAudioCodec = null;
                    }
                }
            }
            // a manual setting change marks the active preset as modified
            MarkQuickPresetDirty();
            BuildParams();
        }

        private void MarkQuickPresetDirty()
        {
            if (_applyingPreset || _rebindingPresets || _suppressQuickPresetReset)
            {
                return;
            }

            var changed = false;
            if (lstBuiltInPresets.SelectedIndex >= 0)
            {
                ClearBuiltInPresetSelection();
                changed = true;
            }

            if (!_rebindingPresets && cmbSavedPresets.SelectedIndex >= 0)
            {
                _rebindingPresets = true;
                try
                {
                    cmbSavedPresets.SelectedIndex = -1;
                    changed = true;
                }
                finally
                {
                    _rebindingPresets = false;
                }
            }

            if (changed)
            {
                SetPresetModified(true);
                if (lblPresetInfo != null)
                {
                    lblPresetInfo.Text = "Active preset: custom settings (modified).";
                }
            }
        }

        private void txtFilePath_TextChanged(object sender, EventArgs e)
        {
            var prevCts = _mediaInfoCts;
            _mediaInfoCts = null;
            try { prevCts?.Cancel(); } catch { }
            prevCts?.Dispose();

            if (!converting)
            {
                lock (_progressLock) { _totalDurationSeconds = null; }
                _sourceAudioBitrateKbps = null;
                _selectedHasVideoStream = null;
                _selectedIsStillImage = false;
                _selectedMediaInfo = null;
            }

            if (string.IsNullOrEmpty(txtFilePath.Text))
            {
                _mediaInfoTimer?.Stop();
                lblMediaInfo.Text = "Media info appears here when a file is selected.";
            }
            else if (!string.IsNullOrEmpty(_ffprobePath))
            {
                lblMediaInfo.Text = "Reading media info...";
                _mediaInfoTimer?.Stop();
                _mediaInfoTimer?.Start();
            }

            BuildParams();
        }

        private void txtDestFolder_TextChanged(object sender, EventArgs e)
        {
            BuildParams();
        }

        private void BuildParams()
        {
            CapturePreset();
            UpdateControlStates();

            ConversionSettings settings;
            try
            {
                settings = BuildSettings();
                CommandBuilder.Validate(settings, _totalDurationSeconds);
            }
            catch (ArgumentException ex)
            {
                UpdateCommandPreview(string.Empty);
                ConversionSettings lenient;
                try { lenient = BuildSettings(strict: false); } catch { lenient = new ConversionSettings(); }
                UpdateInfoLabels(lenient);
                UpdateActiveSummary(lenient);
                RefreshPendingQueueEstimates(null);
                lblWarnings.Visible = true;
                lblWarnings.Text = "Invalid setting: " + ex.Message;
                UpdateWrappedLabelWidths();
                return;
            }
            UpdateInfoLabels(settings);
            UpdateActiveSummary(settings);
            RefreshPendingQueueEstimates(settings);
            UpdateWrappedLabelWidths();

            if (settings.TurboGpuBackend == TurboGpuBackendMode.AutoWhenInstalled)
            {
                var hasFile = !string.IsNullOrEmpty(txtFilePath.Text) && File.Exists(txtFilePath.Text);
                var sampleIn = hasFile ? txtFilePath.Text : "input.mkv";
                var sampleOut = hasFile ? ComputeOutputPath(txtFilePath.Text) : "output." + (settings.Format ?? "mkv");
                var rigayaPlan = NativeGpuBackend.TryBuildConversionPlan(
                    settings, sampleIn, sampleOut, _selectedMediaInfo, _capabilities,
                    GetConfiguredRigayaPathForCodec(settings.VideoCodec), PresetsDir);
                if (rigayaPlan.CanUse)
                {
                    UpdateCommandPreview(rigayaPlan.DisplayCommand);
                    return;
                }
            }

            if (!string.IsNullOrEmpty(txtFilePath.Text) && File.Exists(txtFilePath.Text))
            {
                UpdateCommandPreview(CommandBuilder.Build(settings, txtFilePath.Text,
                    ComputeOutputPath(txtFilePath.Text),
                    _totalDurationSeconds, _sourceAudioBitrateKbps, _selectedIsStillImage,
                    _capabilities, _selectedMediaInfo));
            }
            else
            {
                UpdateCommandPreview(CommandBuilder.Build(settings, null, null,
                    _totalDurationSeconds, _sourceAudioBitrateKbps, _selectedIsStillImage,
                    _capabilities, _selectedMediaInfo));
            }
        }

        private void UpdateCommandPreview(string commandText)
        {
            var value = commandText ?? string.Empty;
            txtCommandLine.Text = value;
            txtAdvancedCommandPreview.Text = value;
        }

        private void UpdateActiveSummary(ConversionSettings settings)
        {
            if (lblActiveSummary == null || lblActiveSummary.IsDisposed || settings == null)
            {
                return;
            }

            var format = (settings.Format ?? "mkv").ToUpperInvariant();
            if (CommandBuilder.IsAudioOnlyFormat(settings.Format))
            {
                var audio = string.IsNullOrEmpty(settings.AudioCodec) ? "Auto audio" : settings.AudioCodec;
                lblActiveSummary.Text = audio + " | " + format;
                return;
            }
            if (string.Equals(settings.Format, "gif", StringComparison.OrdinalIgnoreCase))
            {
                lblActiveSummary.Text = "GIF";
                return;
            }

            var video = string.IsNullOrEmpty(settings.VideoCodec)
                ? "Auto video"
                : string.Equals(settings.VideoCodec, "copy", StringComparison.OrdinalIgnoreCase)
                    ? "Copy video"
                    : settings.VideoCodec;

            var quality = string.Empty;
            if (!string.Equals(settings.VideoCodec, "copy", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrEmpty(settings.VideoCodec) &&
                !CommandBuilder.IgnoresQualitySettings(settings.VideoCodec))
            {
                quality = settings.QualityMode switch
                {
                    QualityMode.Bitrate when !string.IsNullOrEmpty(settings.VideoBitrate) => " | " + settings.VideoBitrate + (settings.TwoPass ? " 2-pass" : string.Empty),
                    QualityMode.TargetSizeMb when settings.TargetSizeMb.HasValue => " | " + settings.TargetSizeMb.Value.ToString("0.#", CultureInfo.InvariantCulture) + " MB",
                    QualityMode.AutoOptimal => " | Auto (" + settings.TargetQuality + ")",
                    _ when settings.Crf.HasValue => " | CRF " + settings.Crf.Value.ToString(CultureInfo.InvariantCulture),
                    _ => string.Empty
                };
            }

            lblActiveSummary.Text = video + quality + " | " + format;
        }

        private void ToggleQuickFlag(string flagSequence)
        {
            if (converting)
            {
                return;
            }
            txtExtraArgs.Text = FfmpegArgValidator.ToggleExtraArg(txtExtraArgs.Text, flagSequence);
        }

        private void RefreshQuickFlagChips()
        {
            var extra = txtExtraArgs.Text;
            var highContrast = SystemInformation.HighContrast;
            WorkbenchTheme.StyleChipButton(btnFlagFaststart, FfmpegArgValidator.HasExtraArg(extra, "-movflags +faststart"), highContrast);
            WorkbenchTheme.StyleChipButton(btnFlagNoAudio, FfmpegArgValidator.HasExtraArg(extra, "-an"), highContrast);
            WorkbenchTheme.StyleChipButton(btnFlagNoVideo, FfmpegArgValidator.HasExtraArg(extra, "-vn"), highContrast);
            WorkbenchTheme.StyleChipButton(btnFlagMapAll, FfmpegArgValidator.HasExtraArg(extra, "-map 0"), highContrast);
            WorkbenchTheme.StyleChipButton(btnFlagDeinterlace, FfmpegArgValidator.HasExtraArg(extra, "-vf yadif"), highContrast);
            WorkbenchTheme.StyleChipButton(btnFlagDenoise, FfmpegArgValidator.HasExtraArg(extra, "-vf hqdn3d=1.5:1.5:6:6"), highContrast);
            WorkbenchTheme.StyleChipButton(btnFlagFilmGrain, FfmpegArgValidator.HasExtraArg(extra, "-svtav1-params film-grain=8"), highContrast);
            WorkbenchTheme.StyleChipButton(btnFlagStereo, FfmpegArgValidator.HasExtraArg(extra, "-ac 2"), highContrast);
        }

        private ConversionSettings BuildSettings(bool strict = true)
        {
            var videoCodec = ComboValue(cmbVideoCodec);
            var format = cmbOutputFormat.SelectedItem as string;
            var reEncodingVideo = !CommandBuilder.IsAudioOnlyFormat(format) &&
                                  !string.Equals(format, "gif", StringComparison.OrdinalIgnoreCase) &&
                                  !string.IsNullOrEmpty(videoCodec) &&
                                  !string.Equals(videoCodec, "copy", StringComparison.OrdinalIgnoreCase);
            var ignoresQuality = !reEncodingVideo || CommandBuilder.IgnoresQualitySettings(videoCodec);
            var qualityMode = ignoresQuality
                ? QualityMode.Crf
                : (QualityMode)Math.Clamp(cmbQualityMode.SelectedIndex, 0, 3);
            var targetQuality = cmbTargetQuality.SelectedIndex == 1
                ? QualityTargetLevel.High
                : cmbTargetQuality.SelectedIndex == 2
                    ? QualityTargetLevel.Compact
                    : QualityTargetLevel.Balanced;
            var trimStartText = txtTrimStart.Text.Trim();
            var trimStart = TimeParser.ParseTimeString(trimStartText, allowZero: true);
            if (strict && !string.IsNullOrEmpty(trimStartText) && !trimStart.HasValue)
            {
                throw new ArgumentException("Invalid Trim Start (use seconds or hh:mm:ss, e.g. 90 or 1:30).");
            }

            var trimEndText = txtTrimEnd.Text.Trim();
            var trimEnd = TimeParser.ParseTimeString(trimEndText);
            if (strict && !string.IsNullOrEmpty(trimEndText) && !trimEnd.HasValue)
            {
                throw new ArgumentException("Invalid Trim End (use seconds or hh:mm:ss, e.g. 90 or 1:30).");
            }

            var targetSizeText = txtTargetSizeMB.Text.Trim();
            var targetSize = ignoresQuality ? (double?)null : ParseNullableDouble(targetSizeText);
            if (strict && qualityMode == QualityMode.TargetSizeMb &&
                !string.IsNullOrEmpty(targetSizeText) && !targetSize.HasValue)
            {
                throw new ArgumentException("Target Size (MB) must be a positive number.");
            }

            return new ConversionSettings
            {
                VideoCodec = videoCodec,
                Crf = cmbCrf.SelectedItem is CRFItem crfItem && crfItem.Number != -1 ? crfItem.Number : (int?)null,
                QualityMode = qualityMode,
                TargetQuality = targetQuality,
                VideoBitrate = ignoresQuality || qualityMode != QualityMode.Bitrate ? null : NullIfEmpty(txtVideoBitrate.Text.Trim()),
                TargetSizeMb = qualityMode == QualityMode.TargetSizeMb ? targetSize : null,
                TwoPass = qualityMode == QualityMode.Bitrate && !ignoresQuality && chkTwoPass.Checked && CommandBuilder.SupportsTwoPass(videoCodec),
                AudioCodec = ComboValue(cmbAudioCodec),
                AudioBitrate = ComboValue(cmbAudioBitrate),
                Profile = ComboValue(cmbProfile),
                Level = cmbProfile.SelectedIndex > 0 ? ComboValue(cmbLevel) : null,
                EncoderPreset = ComboValue(cmbPreset),
                Tune = ComboValue(cmbTune),
                PixFormat = ComboValue(cmbPixFormat),
                ScaleHeight = ComboValue(cmbScale),
                PreventUpscale = chkPreventUpscale.Checked,
                Fps = ComboValue(cmbFps),
                Subtitles = ComboValue(cmbSubs),
                Format = format,
                TrimStartSeconds = trimStart,
                TrimEndSeconds = trimEnd,
                HardwarePipeline = cmbHwPipeline?.SelectedIndex == 1
                    ? HardwarePipelineMode.ForceCpu
                    : HardwarePipelineMode.Auto,
                HdrMode = chkHdrToneMap != null && !chkHdrToneMap.Checked
                    ? HdrHandlingMode.DisableToneMapping
                    : HdrHandlingMode.Auto,
                TwoPassLoudnorm = chkTwoPassLoudnorm != null && chkTwoPassLoudnorm.Checked,
                ChunkingMode = cmbChunkingMode?.SelectedIndex switch
                {
                    1 => ChunkingMode.FastKeyframe,
                    2 => ChunkingMode.SceneCut,
                    3 => ChunkingMode.SceneCutTargetQuality,
                    _ => ChunkingMode.Off
                },
                GpuQuality = cmbGpuQuality?.SelectedIndex switch
                {
                    1 => GpuQualityProfile.UltraHighQuality,
                    2 => GpuQualityProfile.UltraHighQualityTemporal,
                    _ => GpuQualityProfile.Standard
                },
                GpuSplitEncode = chkGpuSplitEncode != null && chkGpuSplitEncode.Checked,
                GpuDeinterlace = chkGpuDeinterlace != null && chkGpuDeinterlace.Checked,
                PerceptualHevc = chkPerceptualHevc != null && chkPerceptualHevc.Checked,
                Av1FastDecode = chkAv1FastDecode != null && chkAv1FastDecode.Checked,
                Mp4FastStart = cmbMp4FastStart?.SelectedIndex switch
                {
                    1 => Mp4FastStartMode.PreReservedFastStart,
                    2 => Mp4FastStartMode.Fragmented,
                    3 => Mp4FastStartMode.LocalStandard,
                    _ => Mp4FastStartMode.WebFastStart
                },
                PerceptualMetric = cmbPerceptualMetric?.SelectedIndex switch
                {
                    1 => PerceptualMetricMode.Xpsnr,
                    2 => PerceptualMetricMode.Vmaf,
                    3 => PerceptualMetricMode.Ssim,
                    _ => PerceptualMetricMode.Auto
                },
                TurboGpuBackend = cmbTurboGpuBackend?.SelectedIndex == 1
                    ? TurboGpuBackendMode.AutoWhenInstalled
                    : TurboGpuBackendMode.Off,
                UseMultiGpuVendorFeature = chkMultiGpuVendor != null && chkMultiGpuVendor.Checked,
                ExtraArgs = NullIfEmpty(txtExtraArgs.Text.Trim())
            };
        }

        private void UpdateInfoLabels(ConversionSettings settings)
        {
            var container = ContainerCatalog.Find(settings.Format ?? "mkv");
            var crfHint = CommandBuilder.RecommendedCrfRange(settings.VideoCodec);
            var crfNote = string.IsNullOrEmpty(crfHint) ? string.Empty : $" [CRF {crfHint}]";
            lblCodecInfo.Text = "Video: " + EncoderCatalog.Describe(settings.VideoCodec) + crfNote +
                                " | Audio: " + EncoderCatalog.Describe(settings.AudioCodec) +
                                (container != null ? " | Container: " + container.Label : string.Empty);

            var warnings = new List<string>(CompatibilityChecker.Validate(settings, settings.Format));
            if (!string.IsNullOrEmpty(_missingCodecWarning))
            {
                warnings.Insert(0, _missingCodecWarning);
            }
            if (string.Equals(settings.Format, "gif", StringComparison.OrdinalIgnoreCase) &&
                _selectedHasVideoStream == false)
            {
                warnings.Add("Selected file has no video stream - GIF output requires video.");
            }
            var advice = CompatibilityChecker.GetOptimizationHints(settings, settings.Format, _selectedMediaInfo, _capabilities);
            var messages = new List<string>();
            if (warnings.Count > 0)
            {
                messages.Add("Warning: " + string.Join("   ", warnings));
            }
            if (advice.Count > 0)
            {
                messages.Add("Tip: " + string.Join("   ", advice));
            }
            lblWarnings.Visible = messages.Count > 0;
            lblWarnings.Text = messages.Count > 0 ? string.Join("   ", messages) : string.Empty;
        }

        private static string ComboValue(ComboBox cmb)
        {
            return cmb.SelectedIndex > 0 ? cmb.SelectedItem as string : null;
        }

        private static string NullIfEmpty(string value)
        {
            return string.IsNullOrEmpty(value) ? null : value;
        }

        private static double? ParseNullableDouble(string text)
        {
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
                   double.IsFinite(value) && value > 0
                ? value
                : (double?)null;
        }

        private string ComputeOutputPath(string inputPath, HashSet<string> reservedPaths = null, string formatOverride = null)
        {
            var directory = Path.GetDirectoryName(inputPath) ?? string.Empty;
            var dir = string.IsNullOrWhiteSpace(txtDestFolder.Text)
                ? directory.TrimEnd('\\')
                : txtDestFolder.Text.Trim().TrimEnd('\\');
            if (string.IsNullOrEmpty(dir))
            {
                dir = ".";
            }

            var fileName = Path.GetFileNameWithoutExtension(inputPath);
            var format = !string.IsNullOrWhiteSpace(formatOverride)
                ? formatOverride.Trim()
                : (cmbOutputFormat.SelectedItem as string ?? "mkv");

            string outputPath;
            if (cmbOutputName.SelectedIndex == 1)
            {
                // "Keep name only" mode: fixed name, no auto-rename (overwrite mode)
                outputPath = $"{dir}\\{fileName}.{format}";
            }
            else
            {
                outputPath = $"{dir}\\{fileName}_conv.{format}";
                var i = 1;
                while (File.Exists(outputPath) ||
                       (reservedPaths != null && reservedPaths.Contains(Path.GetFullPath(outputPath))))
                {
                    outputPath = $"{dir}\\{fileName}_conv{i}.{format}";
                    i++;
                }
            }

            return outputPath;
        }

        private void UpdateControlStates()
        {
            var videoCodec = ComboValue(cmbVideoCodec);
            var audioCodec = ComboValue(cmbAudioCodec);
            var format = cmbOutputFormat.SelectedItem as string ?? "mkv";
            var isAudioOnly = CommandBuilder.IsAudioOnlyFormat(format);
            var isGif = string.Equals(format, "gif", StringComparison.OrdinalIgnoreCase);
            var isCopyVideo = string.Equals(videoCodec, "copy", StringComparison.OrdinalIgnoreCase);
            var isCopyAudio = string.Equals(audioCodec, "copy", StringComparison.OrdinalIgnoreCase);
            var reEncodingVideo = !isAudioOnly && !isGif && !string.IsNullOrEmpty(videoCodec) && !isCopyVideo;
            var isLosslessOrProfile = CommandBuilder.IgnoresQualitySettings(videoCodec);
            var qualityMode = Math.Max(0, cmbQualityMode.SelectedIndex);

            cmbQualityMode.Enabled = reEncodingVideo && !isLosslessOrProfile;
            cmbCrf.Enabled = reEncodingVideo && qualityMode == 0 && !isLosslessOrProfile;
            cmbPreset.Enabled = reEncodingVideo &&
                                (CommandBuilder.SupportsEncoderPreset(videoCodec) ||
                                 string.Equals(videoCodec, "libvpx-vp9", StringComparison.OrdinalIgnoreCase));
            cmbTune.Enabled = reEncodingVideo && CommandBuilder.SupportsTune(videoCodec);
            cmbPixFormat.Enabled = reEncodingVideo;
            txtVideoBitrate.Enabled = reEncodingVideo && qualityMode == 1 && !isLosslessOrProfile;
            txtTargetSizeMB.Enabled = reEncodingVideo && qualityMode == 2 && !isLosslessOrProfile;
            cmbTargetQuality.Enabled = reEncodingVideo && qualityMode == 3 && !isLosslessOrProfile;
            var isNvencVideo = reEncodingVideo &&
                               !string.IsNullOrEmpty(videoCodec) &&
                               videoCodec.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase);
            cmbGpuQuality.Enabled = isNvencVideo;
            chkGpuSplitEncode.Enabled = isNvencVideo;
            chkGpuDeinterlace.Enabled = reEncodingVideo;
            chkPerceptualHevc.Enabled = reEncodingVideo && string.Equals(videoCodec, "libx265", StringComparison.OrdinalIgnoreCase);
            chkAv1FastDecode.Enabled = reEncodingVideo && string.Equals(videoCodec, "libsvtav1", StringComparison.OrdinalIgnoreCase);
            cmbMp4FastStart.Enabled = string.Equals(format, "mp4", StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(format, "mov", StringComparison.OrdinalIgnoreCase);
            cmbPerceptualMetric.Enabled = !isAudioOnly && !isGif;
            if (chkMultiGpuVendor != null)
            {
                chkMultiGpuVendor.Enabled = cmbTurboGpuBackend != null && cmbTurboGpuBackend.SelectedIndex == 1;
            }
            chkTwoPass.Enabled = reEncodingVideo && qualityMode == 1 && !isLosslessOrProfile && CommandBuilder.SupportsTwoPass(videoCodec);
            cmbScale.Enabled = !isAudioOnly && !isCopyVideo;
            chkPreventUpscale.Enabled = !isAudioOnly && !isCopyVideo && !string.IsNullOrEmpty(ComboValue(cmbScale));
            cmbFps.Enabled = !isAudioOnly && !isGif && !isCopyVideo;
            cmbProfile.Enabled = string.Equals(videoCodec, "libx264", StringComparison.OrdinalIgnoreCase) && !isAudioOnly && !isGif;
            cmbLevel.Enabled = cmbProfile.Enabled && cmbProfile.SelectedIndex > 0;
            cmbAudioCodec.Enabled = !isGif;
            cmbAudioBitrate.Enabled = !isGif && !string.IsNullOrEmpty(audioCodec) && !isCopyAudio;
            chkTwoPassLoudnorm.Enabled = !isGif && !isCopyAudio;
            cmbSubs.Enabled = !isAudioOnly && !isGif;
            cmbOutputName.Enabled = true;
            RefreshQuickFlagChips();
        }

        private void SetConvertingUiState(bool isConverting)
        {
            pnlSidebar.Enabled = !isConverting;
            tlpGeneralGrid.Enabled = !isConverting;
            tlpVideoGrid.Enabled = !isConverting;
            tlpAudioGrid.Enabled = !isConverting;
            tlpSubtitleGrid.Enabled = !isConverting;
            txtExtraArgs.Enabled = !isConverting;
            flpQuickFlags.Enabled = !isConverting;
            txtFilePath.Enabled = !isConverting;
            btnSelectFile.Enabled = !isConverting;
            btnQueueFile.Enabled = !isConverting;
            txtDestFolder.Enabled = !isConverting;
            btnSelectDestFolder.Enabled = !isConverting;
            btnAddFiles.Enabled = !isConverting;
            btnClearQueue.Enabled = !isConverting;
            btnRemoveSelected.Enabled = !isConverting;
            btnRetryFailed.Enabled = !isConverting;
            chkShutdown.Enabled = !isConverting;
            chkNotify.Enabled = !isConverting;
            UpdateSmartActionStates();
        }

        private void UpdateSmartActionStates()
        {
            if (btnSmartAnalyze != null && !btnSmartAnalyze.IsDisposed)
            {
                btnSmartAnalyze.Enabled = !converting && !_encoderDetecting && _queue.Count > 0;
            }
            if (btnClearOverrides != null && !btnClearOverrides.IsDisposed)
            {
                btnClearOverrides.Enabled = !converting && _queue.Any(x => x.OverrideSettings != null);
            }
            if (btnRepairMedia != null && !btnRepairMedia.IsDisposed)
            {
                btnRepairMedia.Enabled = !converting && !_encoderDetecting;
            }
            if (btnRepairBroken != null && !btnRepairBroken.IsDisposed)
            {
                btnRepairBroken.Enabled = !converting && !_encoderDetecting;
            }
            UpdateRepairAlertBanner();
        }

        #endregion

        #region Queue and file selection

        private void btnSelectFile_Click(object sender, EventArgs e)
        {
            if (ofd.ShowDialog(this) == DialogResult.OK && ofd.FileNames.Length > 0)
            {
                txtFilePath.Text = ofd.FileNames[0];
                if (ofd.FileNames.Length > 1)
                {
                    AddFilesToQueue(ofd.FileNames);
                }
            }
        }

        private void btnAddFiles_Click(object sender, EventArgs e)
        {
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                AddFilesToQueue(ofd.FileNames);
            }
        }

        private void btnQueueFile_Click(object sender, EventArgs e)
        {
            if (converting)
            {
                return;
            }
            var path = (txtFilePath.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                MessageBox.Show(this, "Select an existing media file first.", "Queue File",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            AddFilesToQueue(new[] { path });
        }

        private void btnSelectDestFolder_Click(object sender, EventArgs e)
        {
            if (oFolderDialog.ShowDialog(this) == DialogResult.OK)
            {
                txtDestFolder.Text = oFolderDialog.SelectedPath;
                BuildParams();
            }
        }

        private void ConfigureDragDrop()
        {
            // RichTextBox must keep EnableAutoDragDrop off so OLE FileDrop reaches DragEnter/DragDrop.
            txtLog.EnableAutoDragDrop = false;
            flpQuickFlags.ControlAdded += (_, ea) =>
            {
                if (ea.Control != null)
                {
                    WireDragDropRecursive(ea.Control);
                }
            };
            WireDragDropRecursive(this);
        }

        private void WireDragDropRecursive(Control root)
        {
            if (root == txtDestFolder)
            {
                txtDestFolder.AllowDrop = true;
                txtDestFolder.DragEnter += DestFolder_DragEnter;
                txtDestFolder.DragDrop += DestFolder_DragDrop;
                return;
            }

            root.AllowDrop = true;
            var wiredInDesigner =
                root == this ||
                root == lstQueue ||
                root == lblQueueEmpty ||
                root == pnlQueueHost ||
                root == pnlQueueCard;
            if (!wiredInDesigner)
            {
                root.DragEnter += MainForm_DragEnter;
                root.DragDrop += MainForm_DragDrop;
            }

            foreach (Control child in root.Controls)
            {
                WireDragDropRecursive(child);
            }
        }

        internal bool EnqueueExternalPaths(IReadOnlyList<string> paths, bool bringToFront)
        {
            var sanitized = SingleInstanceChannel.SanitizeLaunchPaths(paths);
            lock (_externalPathsLock)
            {
                if (_closingConfirmed || IsDisposed || Disposing)
                {
                    return false;
                }
                if (!_formLoaded)
                {
                    if (sanitized.Count > 0)
                    {
                        _pendingExternalPaths.AddRange(sanitized);
                    }
                    return true;
                }
            }

            if (IsDisposed || Disposing || !IsHandleCreated)
            {
                return false;
            }

            InvokeAction(() =>
            {
                if (_closingConfirmed || IsDisposed || Disposing)
                {
                    return;
                }
                if (bringToFront)
                {
                    BringWorkbenchToForeground();
                }

                if (sanitized.Count == 0)
                {
                    return;
                }

                if (converting)
                {
                    lblProgress.Text = "Conversion in progress - forwarded items were skipped.";
                    return;
                }

                AddFilesToQueue(sanitized);
            });
            return true;
        }

        private void BringWorkbenchToForeground()
        {
            if (IsDisposed || Disposing)
            {
                return;
            }
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Show();
            Activate();
        }

        private void DestFolder_DragEnter(object sender, DragEventArgs e)
        {
            if (!converting &&
                e.Data != null &&
                e.Data.GetDataPresent(DataFormats.FileDrop) &&
                e.Data.GetData(DataFormats.FileDrop) is string[] paths &&
                ContainerCatalog.TryResolveSingleFolderDrop(paths, out _))
            {
                e.Effect = DragDropEffects.Copy;
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void DestFolder_DragDrop(object sender, DragEventArgs e)
        {
            if (converting ||
                e.Data == null ||
                !(e.Data.GetData(DataFormats.FileDrop) is string[] paths) ||
                !ContainerCatalog.TryResolveSingleFolderDrop(paths, out var folder))
            {
                return;
            }

            txtDestFolder.Text = folder;
            BuildParams();
            lblProgress.Text = $"Output folder set to {folder}.";
        }

        private void MainForm_DragEnter(object sender, DragEventArgs e)
        {
            if (!converting && e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void MainForm_DragDrop(object sender, DragEventArgs e)
        {
            if (converting)
            {
                return;
            }
            if (e.Data != null && e.Data.GetData(DataFormats.FileDrop) is string[] files)
            {
                AddFilesToQueue(files, preferUpdateInputPath: ReferenceEquals(sender, txtFilePath));
            }
        }

        private void AddFilesToQueue(IEnumerable<string> paths, bool preferUpdateInputPath = false)
        {
            var pendingPaths = _queue
                .Where(x => x.Status == QueueStatus.Pending)
                .Select(x => x.InputPath);

            var batch = ContainerCatalog.ExpandMediaPaths(paths, pendingPaths);
            foreach (var file in batch.FilesToAdd)
            {
                AddToQueue(file);
            }

            if (batch.AddedCount > 0 &&
                (preferUpdateInputPath || string.IsNullOrEmpty(txtFilePath.Text) || !File.Exists(txtFilePath.Text)))
            {
                txtFilePath.Text = batch.FilesToAdd[0];
            }

            lblProgress.Text = batch.AddedCount > 0
                ? $"Added {batch.AddedCount} file(s) to the queue" + (batch.SkippedCount > 0 ? $" ({batch.SkippedCount} skipped)" : "") + "."
                : "No new supported media files found.";
            if (batch.AddedCount > 0)
            {
                SaveQueueState();
            }
        }

        private void AddToQueue(string path)
        {
            var item = new QueueItem { InputPath = path, Status = QueueStatus.Pending };
            if (_selectedMediaInfo != null &&
                string.Equals(path, txtFilePath.Text, StringComparison.OrdinalIgnoreCase))
            {
                item.SourceInfo = _selectedMediaInfo;
                item.TotalSeconds = _selectedMediaInfo.DurationSeconds;
                item.AudioBitrateKbps = _selectedMediaInfo.AudioBitrateKbps;
                item.HasVideoStream = _selectedMediaInfo.HasVideoStream;
                item.IsStillImage = _selectedMediaInfo.IsStillImage;
                item.InputSizeBytes = _selectedMediaInfo.FileSizeBytes;
                item.ProbeAttempted = true;
            }
            else
            {
                try
                {
                    if (File.Exists(path))
                    {
                        item.InputSizeBytes = new FileInfo(path).Length;
                    }
                }
                catch
                {
                }
            }

            _queue.Add(item);
            var activeSettings = GetEstimateSettings();
            var lvi = new ListViewItem(Path.GetFileName(path)) { Tag = item };
            lvi.SubItems.Add(FormatQueueSizeCell(item, activeSettings));
            lvi.SubItems.Add("Pending");
            lvi.ToolTipText = BuildQueueRowToolTip(item, activeSettings);
            lstQueue.Items.Add(lvi);
            UpdateQueueEmptyState();

            if (item.SourceInfo == null && !item.ProbeAttempted && !string.IsNullOrEmpty(_ffprobePath))
            {
                _queueProbeBacklog.Enqueue(item);
                if (!_queueProbeRunning)
                {
                    _ = RunQueueProbeLoopAsync();
                }
            }
        }

        private ConversionSettings GetEstimateSettings()
        {
            try
            {
                var settings = BuildSettings();
                CommandBuilder.Validate(settings, null);
                return settings;
            }
            catch
            {
                return null;
            }
        }

        private void RefreshPendingQueueEstimates(ConversionSettings activeSettings)
        {
            if (lstQueue == null || lstQueue.IsDisposed || lstQueue.Items.Count == 0)
            {
                return;
            }

            var hasPendingOrConverting = _queue.Any(x => x.Status == QueueStatus.Pending || x.Status == QueueStatus.Converting);
            if (!hasPendingOrConverting)
            {
                return;
            }

            lstQueue.BeginUpdate();
            try
            {
                foreach (ListViewItem lvi in lstQueue.Items)
                {
                    if (lvi.Tag is QueueItem item &&
                        (item.Status == QueueStatus.Pending || item.Status == QueueStatus.Converting))
                    {
                        var effective = item.OverrideSettings ?? activeSettings;
                        if (lvi.SubItems.Count > 1)
                        {
                            lvi.SubItems[1].Text = FormatQueueSizeCell(item, effective);
                        }
                        lvi.ToolTipText = BuildQueueRowToolTip(item, effective);
                    }
                }
            }
            finally
            {
                lstQueue.EndUpdate();
            }
        }

        private async Task RunQueueProbeLoopAsync()
        {
            if (_queueProbeRunning)
            {
                return;
            }

            const int maxConcurrentProbes = 4;
            _queueProbeRunning = true;
            try
            {
                var inFlight = new List<Task>(maxConcurrentProbes);
                while (!IsDisposed && !Disposing && !_closingConfirmed && !_formCts.IsCancellationRequested &&
                       !string.IsNullOrEmpty(_ffprobePath) && !converting &&
                       (_queueProbeBacklog.Count > 0 || inFlight.Count > 0))
                {
                    while (!converting && !IsDisposed && !Disposing && !_closingConfirmed &&
                           !_formCts.IsCancellationRequested &&
                           inFlight.Count < maxConcurrentProbes && _queueProbeBacklog.Count > 0)
                    {
                        var item = _queueProbeBacklog.Dequeue();
                        if (!_queue.Contains(item) || item.SourceInfo != null || item.Status != QueueStatus.Pending)
                        {
                            continue;
                        }

                        inFlight.Add(ProbeQueueItemAsync(item));
                    }

                    if (inFlight.Count == 0)
                    {
                        break;
                    }

                    var finished = await Task.WhenAny(inFlight).ConfigureAwait(true);
                    inFlight.Remove(finished);
                }

                if (inFlight.Count > 0)
                {
                    try { await Task.WhenAll(inFlight).ConfigureAwait(true); } catch { }
                }
            }
            finally
            {
                _queueProbeRunning = false;
            }
        }

        private async Task ProbeQueueItemAsync(QueueItem item)
        {
            MediaInfo info = null;
            try
            {
                info = await MediaInfoReader.GetMediaInfoAsync(_ffprobePath, item.InputPath, _formCts.Token)
                    .ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch
            {
                info = null;
            }

            if (IsDisposed || Disposing || _closingConfirmed ||
                item.Status != QueueStatus.Pending || !_queue.Contains(item))
            {
                return;
            }

            item.ProbeAttempted = true;
            if (info != null)
            {
                item.RepairDiagnosis = null;
                item.SourceInfo = info;
                item.TotalSeconds = info.DurationSeconds;
                item.AudioBitrateKbps = info.AudioBitrateKbps;
                item.HasVideoStream = info.HasVideoStream;
                item.IsStillImage = info.IsStillImage;
                if (info.FileSizeBytes.HasValue && info.FileSizeBytes.Value > 0)
                {
                    item.InputSizeBytes = info.FileSizeBytes;
                }
            }
            else if (File.Exists(item.InputPath) && !_closingConfirmed && !_formCts.IsCancellationRequested)
            {
                try
                {
                    var diag = await MediaRepair.DiagnoseAsync(_ffprobePath, item.InputPath, _formCts.Token)
                        .ConfigureAwait(true);
                    if (IsDisposed || Disposing || _closingConfirmed ||
                        item.Status != QueueStatus.Pending || !_queue.Contains(item))
                    {
                        return;
                    }

                    if (diag != null && diag.FailureKind != RepairFailureKind.Healthy)
                    {
                        item.RepairDiagnosis = diag;
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch
                {
                }
            }

            if (!IsDisposed && !Disposing && !_closingConfirmed &&
                item.Status == QueueStatus.Pending && _queue.Contains(item))
            {
                RefreshQueueRow(item, GetEstimateSettings());
                UpdateRepairAlertBanner();
            }
        }

        private string FormatQueueSizeCell(QueueItem item, ConversionSettings activeSettings)
        {
            if (item == null)
            {
                return "-";
            }

            if (item.Status == QueueStatus.Done)
            {
                var summary = MediaInfoReader.FormatCompactSavings(item.InputSizeBytes, item.OutputSizeBytes);
                return string.IsNullOrEmpty(summary) ? "-" : summary;
            }

            if (item.Status == QueueStatus.KeptOriginal)
            {
                return item.InputSizeBytes.HasValue && item.InputSizeBytes.Value > 0
                    ? MediaInfoReader.FormatFileSize(item.InputSizeBytes.Value) + " (kept)"
                    : "Kept original";
            }

            if (item.Status == QueueStatus.Failed || item.Status == QueueStatus.Canceled)
            {
                return "-";
            }

            var effective = item.OverrideSettings ?? activeSettings;
            if (item.SourceInfo != null)
            {
                if (effective == null)
                {
                    return "-";
                }

                var est = CommandBuilder.EstimateOutputSize(effective, item.SourceInfo);
                if (est == null)
                {
                    return "-";
                }

                return !string.IsNullOrEmpty(est.FormattedWithRatio) ? est.FormattedWithRatio : est.FormattedSize;
            }

            return !item.ProbeAttempted && !string.IsNullOrEmpty(_ffprobePath) ? "..." : "-";
        }

        private static string BuildQueueRowToolTip(QueueItem item, ConversionSettings activeSettings)
        {
            if (item == null)
            {
                return string.Empty;
            }

            var tip = item.InputPath ?? string.Empty;
            var effective = item.OverrideSettings ?? activeSettings;
            if (!string.IsNullOrEmpty(item.OverrideLabel))
            {
                tip += Environment.NewLine + "Custom setting: " + item.OverrideLabel;
                if (!string.IsNullOrEmpty(item.OverrideSummaryTooltip))
                {
                    tip += " (" + item.OverrideSummaryTooltip + ")";
                }
            }
            if (item.Status == QueueStatus.Pending || item.Status == QueueStatus.Converting)
            {
                if (item.SourceInfo != null && effective != null)
                {
                    var est = CommandBuilder.EstimateOutputSize(effective, item.SourceInfo);
                    if (est != null)
                    {
                        var estText = !string.IsNullOrEmpty(est.FormattedWithRatio) ? est.FormattedWithRatio : est.FormattedSize;
                        var inPrefix = item.InputSizeBytes.HasValue && item.InputSizeBytes.Value > 0
                            ? $"Input: {MediaInfoReader.FormatFileSize(item.InputSizeBytes.Value)} | "
                            : string.Empty;
                        tip += Environment.NewLine + inPrefix + "Estimated output: " + estText;
                    }
                }
            }
            if (!string.IsNullOrEmpty(item.ResultSummary))
            {
                tip += Environment.NewLine + item.ResultSummary;
            }
            if (item.RepairDiagnosis != null && !string.IsNullOrEmpty(item.RepairDiagnosis.UserSummary))
            {
                tip += Environment.NewLine + item.RepairDiagnosis.UserSummary;
            }

            if (!string.IsNullOrEmpty(item.Error))
            {
                tip += Environment.NewLine + item.Error;
            }

            return tip;
        }

        private void UpdateQueueEmptyState()
        {
            var count = lstQueue?.Items.Count ?? 0;
            if (lblQueueCount != null && !lblQueueCount.IsDisposed)
            {
                lblQueueCount.Text = count == 1 ? "1 item" : $"{count} items";
            }
            if (lblQueueEmpty != null && !lblQueueEmpty.IsDisposed)
            {
                lblQueueEmpty.Visible = count == 0;
                CenterQueueEmptyLabel();
            }
            UpdateSmartActionStates();
            AdjustQueueColumnWidths();
        }

        private void AdjustQueueColumnWidths()
        {
            if (lstQueue != null && !lstQueue.IsDisposed)
            {
                lstQueue.FitAutoColumn();
            }
        }

        private void CenterQueueEmptyLabel()
        {
            if (lblQueueEmpty != null && lstQueue != null && !lblQueueEmpty.IsDisposed)
            {
                var inset = ScalePx(8);
                lblQueueEmpty.Left = lstQueue.Left + inset;
                lblQueueEmpty.Width = Math.Max(100, lstQueue.ClientSize.Width - (inset * 2));
                lblQueueEmpty.Top = lstQueue.Top + Math.Max(ScalePx(28), (lstQueue.Height - lblQueueEmpty.Height) / 2);
                lblQueueEmpty.BringToFront();
            }
        }

        private void UpdateWrappedLabelWidths()
        {
            if (IsDisposed || Disposing)
            {
                return;
            }

            if (pnlSidebar != null && lblHwHint != null && !lblHwHint.IsDisposed)
            {
                var sideW = Math.Max(ScalePx(160), pnlSidebar.ClientSize.Width - pnlSidebar.Padding.Horizontal - ScalePx(4));
                lblHwHint.MaximumSize = new Size(sideW, 0);
            }

            if (pnlMediaFooter != null && lblMediaInfo != null && !lblMediaInfo.IsDisposed)
            {
                var mediaW = Math.Max(ScalePx(180), pnlMediaFooter.ClientSize.Width - pnlMediaFooter.Padding.Horizontal - ScalePx(4));
                lblMediaInfo.MaximumSize = new Size(mediaW, 0);
            }

            if (pnlInspectorFooter != null)
            {
                var footW = Math.Max(ScalePx(200), pnlInspectorFooter.ClientSize.Width - pnlInspectorFooter.Padding.Horizontal - ScalePx(4));
                if (lblPresetInfo != null && !lblPresetInfo.IsDisposed)
                {
                    lblPresetInfo.MaximumSize = new Size(footW, 0);
                }
                if (lblCodecInfo != null && !lblCodecInfo.IsDisposed)
                {
                    lblCodecInfo.MaximumSize = new Size(footW, 0);
                }
                if (lblWarnings != null && !lblWarnings.IsDisposed)
                {
                    lblWarnings.MaximumSize = new Size(footW, 0);
                }
            }

            if (tabSubtitle != null && lblSubtitleHint != null && !lblSubtitleHint.IsDisposed)
            {
                var subW = Math.Max(ScalePx(200), tabSubtitle.ClientSize.Width - tabSubtitle.Padding.Horizontal - ScalePx(8));
                lblSubtitleHint.MaximumSize = new Size(subW, 0);
            }

            CenterQueueEmptyLabel();
        }

        private void lblQueueEmpty_Click(object sender, EventArgs e)
        {
            lstQueue.Focus();
        }

        private void lstQueue_SizeChanged(object sender, EventArgs e)
        {
            CenterQueueEmptyLabel();
            AdjustQueueColumnWidths();
        }

        private void RefreshQueueRow(QueueItem item, ConversionSettings activeSettings = null)
        {
            var settings = item.OverrideSettings ?? activeSettings ?? GetEstimateSettings();
            var highContrast = SystemInformation.HighContrast;
            foreach (ListViewItem lvi in lstQueue.Items)
            {
                if (!ReferenceEquals(lvi.Tag, item))
                {
                    continue;
                }

                var chunkSuffix = item.TotalChunkCount > 0 &&
                                  (item.Status == QueueStatus.Converting || item.Status == QueueStatus.Pending || item.Status == QueueStatus.Canceled)
                    ? $" ({item.CompletedChunkCount}/{item.TotalChunkCount} chunks)"
                    : string.Empty;
                var baseStatus = item.Status switch
                {
                    QueueStatus.Converting => "Converting" + (chunkSuffix.Length > 0 ? chunkSuffix : "..."),
                    QueueStatus.Done => "Done",
                    QueueStatus.KeptOriginal => "Kept original",
                    QueueStatus.Failed => string.IsNullOrEmpty(item.Error) ? "Failed" : "Failed: " + item.Error,
                    QueueStatus.Canceled => "Canceled" + chunkSuffix,
                    _ => item.RepairDiagnosis != null && item.RepairDiagnosis.FailureKind != RepairFailureKind.Healthy
                        ? (item.RepairDiagnosis.RequiresReferenceClip
                            ? "Missing moov (Repair?)"
                            : (item.RepairDiagnosis.IsRecoverable ? "Damaged (Repair?)" : "Unrecoverable"))
                        : "Pending" + chunkSuffix
                };
                var status = !string.IsNullOrEmpty(item.OverrideLabel)
                    ? $"{baseStatus} [{item.OverrideLabel}]"
                    : baseStatus;

                if (lvi.SubItems.Count > 1)
                {
                    lvi.SubItems[1].Text = FormatQueueSizeCell(item, settings);
                }
                if (lvi.SubItems.Count > 2)
                {
                    lvi.SubItems[2].Text = status;
                }
                lvi.ForeColor = GetQueueItemColor(item, highContrast);
                lvi.ToolTipText = BuildQueueRowToolTip(item, settings);
            }
        }

        private async void btnSmartAnalyze_Click(object sender, EventArgs e)
        {
            if (converting || _encoderDetecting || _queue.Count == 0)
            {
                return;
            }

            if (string.IsNullOrEmpty(_ffmpegPath))
            {
                MessageBox.Show(this,
                    "ffmpeg.exe was not found.\n\nPut ffmpeg.exe (and ffprobe.exe) next to AliHaFFMPEG.exe, or add them to your PATH.",
                    "ffmpeg not found", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            List<QueueItem> targets;
            if (lstQueue.SelectedItems.Count > 0)
            {
                var selectedSet = new HashSet<QueueItem>();
                foreach (ListViewItem lvi in lstQueue.SelectedItems)
                {
                    if (lvi.Tag is QueueItem qi)
                    {
                        selectedSet.Add(qi);
                    }
                }
                targets = _queue.Where(selectedSet.Contains).ToList();
            }
            else
            {
                targets = _queue.ToList();
            }

            if (targets.Count == 0)
            {
                return;
            }

            var caps = _capabilities;
            if (!_filtersDetected)
            {
                var filters = await EncoderCatalog.DetectFiltersAsync(_ffmpegPath, _formCts.Token).ConfigureAwait(true);
                _availableFilters = filters;
                _supportsLibVmaf = filters.Contains("libvmaf");
                _filtersDetected = true;
                caps = new EncoderCapabilities(
                    _availableEncoders,
                    filters,
                    _availableHwAccels,
                    _workingHardwareEncoders,
                    _capabilities.SupportsVmafThreads,
                    NativeGpuBackend.DiscoverInstalledTools(PresetsDir, _nvEncCPath, _qsvEncCPath, _vceEncCPath));
                _capabilities = caps;
            }

            if (IsDisposed || Disposing || converting)
            {
                return;
            }

            ConversionSettings baseSettings;
            try
            {
                baseSettings = BuildSettings();
            }
            catch
            {
                baseSettings = BuildSettings(strict: false);
            }

            using var frm = new SmartAnalysisForm(
                _ffmpegPath,
                _ffprobePath,
                targets,
                baseSettings,
                caps);

            if (frm.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            if (frm.AppliedAction == SmartApplyAction.ApplyPerFile && frm.PerFileSelections.Count > 0)
            {
                var estimateSettings = GetEstimateSettings();
                foreach (var pair in frm.PerFileSelections)
                {
                    var qItem = pair.Key;
                    var cand = pair.Value;
                    qItem.OverrideSettings = cand.Settings?.Clone();
                    qItem.OverrideLabel = cand.ShortTag;
                    qItem.OverrideSummaryTooltip = BuildOverrideSummaryTooltip(cand);
                    RefreshQueueRow(qItem, estimateSettings);
                }
                UpdateSmartActionStates();
                SaveQueueState();
                lblProgress.Text = $"Applied custom settings to {frm.PerFileSelections.Count} queued file(s).";
            }
            else if (frm.AppliedAction == SmartApplyAction.ApplySharedToAll && frm.SharedSelection != null)
            {
                foreach (var qItem in _queue)
                {
                    qItem.OverrideSettings = null;
                    qItem.OverrideLabel = null;
                    qItem.OverrideSummaryTooltip = null;
                }
                ApplyConversionSettingsToControls(frm.SharedSelection.Settings, frm.SharedSelection.Summary);
                var estimateSettings = GetEstimateSettings();
                foreach (var qItem in _queue)
                {
                    RefreshQueueRow(qItem, estimateSettings);
                }
                UpdateSmartActionStates();
                SaveQueueState();
                lblProgress.Text = "Applied shared Smart Analysis setting to all queued files.";
            }
        }

        private void btnClearOverrides_Click(object sender, EventArgs e)
        {
            if (converting)
            {
                return;
            }

            var selectedOverridden = new List<QueueItem>();
            foreach (ListViewItem lvi in lstQueue.SelectedItems)
            {
                if (lvi.Tag is QueueItem qi && qi.OverrideSettings != null)
                {
                    selectedOverridden.Add(qi);
                }
            }

            var toClear = selectedOverridden.Count > 0
                ? selectedOverridden
                : _queue.Where(x => x.OverrideSettings != null).ToList();
            if (toClear.Count == 0)
            {
                return;
            }

            var estimateSettings = GetEstimateSettings();
            foreach (var qItem in toClear)
            {
                qItem.OverrideSettings = null;
                qItem.OverrideLabel = null;
                qItem.OverrideSummaryTooltip = null;
                RefreshQueueRow(qItem, estimateSettings);
            }
            UpdateSmartActionStates();
            SaveQueueState();
            lblProgress.Text = $"Cleared custom settings on {toClear.Count} file(s).";
        }

        private static string BuildOverrideSummaryTooltip(SmartAnalysisCandidate cand)
        {
            if (cand == null)
            {
                return null;
            }

            var metric = string.Equals(cand.MetricName, "VMAF", StringComparison.OrdinalIgnoreCase)
                ? string.Create(CultureInfo.InvariantCulture, $"VMAF {cand.QualityScore:0.0}")
                : string.Create(CultureInfo.InvariantCulture, $"SSIM {cand.QualityScore:0.000}");
            var time = cand.EstimatedEncodeSeconds.HasValue
                ? ", ~" + TimeParser.FormatDuration(cand.EstimatedEncodeSeconds.Value)
                : string.Empty;
            return $"{cand.Summary}, {metric}{time}";
        }

        private void lstQueue_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete && !converting && lstQueue.SelectedItems.Count > 0)
            {
                btnRemoveSelected_Click(sender, e);
                e.Handled = true;
            }
        }

        private void btnClearQueue_Click(object sender, EventArgs e)
        {
            if (converting)
            {
                return;
            }

            foreach (var item in _queue)
            {
                TryDeleteSafeChunkDir(item.ChunkWorkDir);
                item.ClearChunkState();
            }
            _queueProbeBacklog.Clear();
            _queue.Clear();
            lstQueue.Items.Clear();
            UpdateQueueEmptyState();
            SaveQueueState();
        }

        private void btnRemoveSelected_Click(object sender, EventArgs e)
        {
            if (converting)
            {
                return;
            }

            foreach (ListViewItem lvi in lstQueue.SelectedItems)
            {
                if (lvi.Tag is QueueItem item)
                {
                    TryDeleteSafeChunkDir(item.ChunkWorkDir);
                    item.ClearChunkState();
                    _queue.Remove(item);
                }
                lstQueue.Items.Remove(lvi);
            }
            UpdateQueueEmptyState();
            SaveQueueState();
        }

        private CancellationTokenSource _mediaInfoCts;

        private async void UpdateMediaInfoAsync(string path)
        {
            var prevCts = _mediaInfoCts;
            _mediaInfoCts = CancellationTokenSource.CreateLinkedTokenSource(_formCts.Token);
            try { prevCts?.Cancel(); } catch { }
            prevCts?.Dispose();
            var ct = _mediaInfoCts.Token;
            var requestedPath = path;

            if (string.IsNullOrEmpty(path) || !File.Exists(path) || string.IsNullOrEmpty(_ffprobePath))
            {
                if (!converting)
                {
                    lock (_progressLock) { _totalDurationSeconds = null; }
                    _sourceAudioBitrateKbps = null;
                    _selectedHasVideoStream = null;
                    _selectedIsStillImage = false;
                    _selectedMediaInfo = null;
                }
                lblMediaInfo.Text = "Media info appears here when a file is selected.";
                return;
            }

            lblMediaInfo.Text = "Reading media info...";
            MediaInfo info = null;
            try
            {
                info = await MediaInfoReader.GetMediaInfoAsync(_ffprobePath, path, ct).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch
            {
                info = null;
            }
            if (ct.IsCancellationRequested || IsDisposed || Disposing ||
                !string.Equals(requestedPath, txtFilePath.Text, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            if (info == null)
            {
                if (!converting)
                {
                    lock (_progressLock) { _totalDurationSeconds = null; }
                    _sourceAudioBitrateKbps = null;
                    _selectedHasVideoStream = null;
                    _selectedIsStillImage = false;
                    _selectedMediaInfo = null;
                    lblMediaInfo.Text = "Media info unavailable for this file.";
                    BuildParams();
                }
                return;
            }

            if (!converting)
            {
                lock (_progressLock) { _totalDurationSeconds = info.DurationSeconds; }
                _sourceAudioBitrateKbps = info.AudioBitrateKbps;
                _selectedHasVideoStream = info.HasVideoStream;
                _selectedIsStillImage = info.IsStillImage;
                _selectedMediaInfo = info;
            }

            var parts = new List<string>();
            if (info.FileSizeBytes.HasValue && info.FileSizeBytes.Value > 0)
            {
                parts.Add(MediaInfoReader.FormatFileSize(info.FileSizeBytes.Value));
            }
            if (info.Width.HasValue && info.Height.HasValue)
            {
                var res = $"{info.Width}x{info.Height}";
                if (info.Fps.HasValue)
                {
                    res += string.Create(CultureInfo.InvariantCulture, $" @ {info.Fps.Value:0.##}fps");
                }
                parts.Add(res);
            }
            if (!string.IsNullOrEmpty(info.VideoCodec))
            {
                var v = "video: " + info.VideoCodec;
                if (info.IsHdr)
                {
                    v += " (10-bit HDR)";
                }
                else if (!string.IsNullOrEmpty(info.PixelFormat))
                {
                    v += " (" + info.PixelFormat + ")";
                }
                parts.Add(v);
            }
            if (!string.IsNullOrEmpty(info.AudioCodec))
            {
                var a = "audio: " + info.AudioCodec;
                if (info.AudioChannels.HasValue)
                {
                    a += " " + info.AudioChannels.Value.ToString(CultureInfo.InvariantCulture) + "ch";
                }
                parts.Add(a);
            }
            if (info.SubtitleCount > 0)
            {
                parts.Add($"{info.SubtitleCount} sub(s)");
            }
            if (info.DurationSeconds.HasValue)
            {
                parts.Add(TimeParser.FormatDuration(info.DurationSeconds.Value));
            }
            if (!string.IsNullOrEmpty(info.Bitrate))
            {
                parts.Add(info.Bitrate);
            }

            lblMediaInfo.Text = parts.Count > 0 ? string.Join("   |   ", parts) : "Media info unavailable for this file.";
            foreach (var qItem in _queue)
            {
                if (qItem.SourceInfo == null &&
                    string.Equals(qItem.InputPath, requestedPath, StringComparison.OrdinalIgnoreCase))
                {
                    qItem.SourceInfo = info;
                    qItem.TotalSeconds = info.DurationSeconds;
                    qItem.AudioBitrateKbps = info.AudioBitrateKbps;
                    qItem.HasVideoStream = info.HasVideoStream;
                    qItem.IsStillImage = info.IsStillImage;
                    qItem.ProbeAttempted = true;
                    if (info.FileSizeBytes.HasValue && info.FileSizeBytes.Value > 0)
                    {
                        qItem.InputSizeBytes = info.FileSizeBytes;
                    }
                    RefreshQueueRow(qItem, GetEstimateSettings());
                }
            }
            if (!converting)
            {
                BuildParams();
            }
        }

        #endregion

        #region Conversion

        private async void btnConvert_Click(object sender, EventArgs e)
        {
            if (converting)
            {
                RequestStop();
                return;
            }

            if (string.IsNullOrEmpty(_ffmpegPath))
            {
                MessageBox.Show(
                    "ffmpeg.exe was not found.\n\nPut ffmpeg.exe (and ffprobe.exe) next to AliHaFFMPEG.exe, or add them to your PATH.",
                    "ffmpeg not found", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            ConversionSettings settings;
            try
            {
                settings = BuildSettings();
                CommandBuilder.Validate(settings, null);
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show("Invalid setting - fix it before converting:\n\n" + ex.Message,
                    "Invalid setting", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var warnings = CompatibilityChecker.Validate(settings, cmbOutputFormat.SelectedItem as string);
            if (warnings.Count > 0 &&
                MessageBox.Show("Compatibility warnings:\n\n- " + string.Join("\n- ", warnings) +
                                "\n\nContinue anyway?", "Check settings",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            var destText = txtDestFolder.Text.Trim();
            if (!string.IsNullOrEmpty(destText))
            {
                if (!Path.IsPathFullyQualified(destText))
                {
                    MessageBox.Show(
                        "Destination folder must be a full path (for example C:\\Videos\\Out).",
                        "Invalid destination", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (destText.StartsWith(@"\\", StringComparison.Ordinal) &&
                    MessageBox.Show(
                        "Destination folder is a network share (UNC path):\n\n" + destText + "\n\nContinue?",
                        "Confirm network destination", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    return;
                }
            }

            var items = CollectItemsToConvert();
            if (items == null || items.Count == 0)
            {
                return;
            }

            var seenOverrides = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var checkItem in items)
            {
                if (checkItem.OverrideSettings == null)
                {
                    continue;
                }
                try
                {
                    CommandBuilder.Validate(checkItem.OverrideSettings, checkItem.TotalSeconds);
                }
                catch (ArgumentException ex)
                {
                    MessageBox.Show($"Invalid custom setting for {Path.GetFileName(checkItem.InputPath)}:\n\n{ex.Message}",
                        "Invalid setting", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                foreach (var w in CompatibilityChecker.Validate(checkItem.OverrideSettings, checkItem.OverrideSettings.Format))
                {
                    seenOverrides.Add($"{Path.GetFileName(checkItem.InputPath)}: {w}");
                }
            }

            if (seenOverrides.Count > 0 &&
                MessageBox.Show("Custom per-file compatibility warnings:\n\n- " + string.Join("\n- ", seenOverrides) +
                                "\n\nContinue anyway?", "Check custom settings",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            // Pre-pass: every output is planned before the first ffmpeg starts so
            // duplicate basenames auto-uniquify in _conv mode and overwrites are confirmed once.
            var plannedOutputs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var planItem in items)
            {
                string planned;
                string plannedFull;
                string inputFull;
                try
                {
                    planned = ComputeOutputPath(planItem.InputPath, plannedOutputs, planItem.OverrideSettings?.Format);
                    plannedFull = Path.GetFullPath(planned);
                    inputFull = Path.GetFullPath(planItem.InputPath);
                }
                catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
                {
                    MessageBox.Show("Invalid destination folder or output path:\n\n" + ex.Message,
                        "Invalid destination", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                if (string.Equals(plannedFull, inputFull, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("Output would overwrite the input file:\n\n" + planned +
                        "\n\nPick a different destination folder or name mode.",
                        "Output equals input", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (!plannedOutputs.Add(plannedFull))
                {
                    MessageBox.Show("Two queue items would write to the same file:\n\n" + planned +
                        "\n\nRemove one of them or change the name mode.",
                        "Duplicate output", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                planItem.OutputPath = plannedFull;
            }
            if (!ConfirmOverwrites(items, settings))
            {
                return;
            }

            foreach (var dir in items.Select(x => Path.GetDirectoryName(x.OutputPath))
                         .Where(d => !string.IsNullOrEmpty(d))
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    Directory.CreateDirectory(dir);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Cannot create destination folder:\n\n" + dir + "\n\n" + ex.Message,
                        "Invalid destination", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            if (chkShutdown.Checked &&
                MessageBox.Show(
                    $"The PC will SHUT DOWN after converting {items.Count} file(s).\n\nContinue?",
                    "Confirm shutdown", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            btnConvert.Text = "&Stop";
            canceled = false;
            converting = true;
            _convertCts?.Dispose();
            _convertCts = CancellationTokenSource.CreateLinkedTokenSource(_formCts.Token);
            SetConvertingUiState(true);
            progressBar1.Value = 0;
            lblProgress.Visible = true;

            var effectiveMaxWorkers = ResolveConfiguredWorkerCount(items, settings);
            lock (_uiLogLock)
            {
                _uiLogBuffer.Clear();
                _renderedLogLength = 0;
            }
            if (!txtLog.IsDisposed)
            {
                txtLog.Text = effectiveMaxWorkers > 1
                    ? $"Running {items.Count} files across up to {effectiveMaxWorkers} concurrent workers...{Environment.NewLine}"
                    : "Running ffmpeg..." + Environment.NewLine;
            }

            lock (_workersLock)
            {
                _activeWorkers.Clear();
                _activeItemSettings.Clear();
            }
            _activeBatchTotalItems = items.Count;
            _activeBatchFinishedCount = 0;
            _activeBatchMaxWorkers = effectiveMaxWorkers;

            foreach (var q in items)
            {
                q.IsRetryingAfterFallback = false;
                q.StagedTempPath = null;
                q.ResetRunState();
            }
            SaveQueueState();

            var keepOriginalIfLarger = chkKeepOriginalIfLarger.Checked;
            var failed = 0;
            var done = 0;
            var keptOriginal = 0;
            long totalInputBytes = 0;
            long totalOutputBytes = 0;
            var pendingQueue = new Queue<QueueItem>(items);
            var runningTasks = new Dictionary<Task<ItemRunOutcome>, QueueItem>();

            try
            {
                while (pendingQueue.Count > 0 || runningTasks.Count > 0)
                {
                    while (!canceled && pendingQueue.Count > 0 && runningTasks.Count < effectiveMaxWorkers)
                    {
                        var nextItem = pendingQueue.Dequeue();
                        nextItem.Error = null;
                        nextItem.ResultSummary = null;
                        nextItem.StagedTempPath = null;
                        nextItem.Status = QueueStatus.Converting;
                        nextItem.ResetRunState();

                        var effSettings = nextItem.OverrideSettings?.Clone() ?? settings.Clone();
                        if (keepOriginalIfLarger &&
                            !effSettings.TrimStartSeconds.HasValue &&
                            !effSettings.TrimEndSeconds.HasValue &&
                            !CommandBuilder.IsAudioOnlyFormat(effSettings.Format) &&
                            !string.Equals(effSettings.Format, "gif", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(effSettings.VideoCodec, "copy", StringComparison.OrdinalIgnoreCase) &&
                            !HasLastNoOverwriteFlag(effSettings.ExtraArgs))
                        {
                            var srcBytes = nextItem.SourceInfo?.FileSizeBytes ?? nextItem.InputSizeBytes ?? TryGetFileSize(nextItem.InputPath);
                            if (srcBytes > 0)
                            {
                                nextItem.InputSizeBytes = srcBytes;
                                var outDir = Path.GetDirectoryName(nextItem.OutputPath) ?? ".";
                                var outExt = Path.GetExtension(nextItem.OutputPath);
                                nextItem.StagedTempPath = Path.Combine(outDir, $".aliha_tmp_{Guid.NewGuid():N}{outExt}");
                            }
                        }

                        lock (_workersLock)
                        {
                            _activeWorkers.Add(nextItem);
                            _activeItemSettings[nextItem] = effSettings;
                        }
                        RefreshQueueRow(nextItem, effSettings);
                        UpdateProgressUi();

                        var task = ExecuteQueueItemAsync(nextItem, effSettings, isSingleItemRun: items.Count == 1);
                        runningTasks[task] = nextItem;
                    }

                    if (runningTasks.Count == 0)
                    {
                        break;
                    }

                    var finishedTask = await Task.WhenAny(runningTasks.Keys).ConfigureAwait(true);
                    var item = runningTasks[finishedTask];
                    runningTasks.Remove(finishedTask);

                    lock (_workersLock)
                    {
                        _activeWorkers.Remove(item);
                        _activeItemSettings.Remove(item);
                    }

                    if (IsDisposed || Disposing)
                    {
                        TryDeleteTempFile(item.StagedTempPath);
                        item.StagedTempPath = null;
                        break;
                    }

                    ItemRunOutcome outcome;
                    try
                    {
                        outcome = await finishedTask.ConfigureAwait(true);
                    }
                    catch (OperationCanceledException)
                    {
                        outcome = new ItemRunOutcome
                        {
                            ExitCode = -1,
                            EffectiveSettings = item.OverrideSettings?.Clone() ?? settings,
                            SkipLogWrite = true
                        };
                    }
                    catch (Exception ex)
                    {
                        item.Error = ex.Message;
                        outcome = new ItemRunOutcome
                        {
                            ExitCode = -1,
                            EffectiveSettings = item.OverrideSettings?.Clone() ?? settings,
                            ErrorTailSnapshot = ex.Message
                        };
                    }
                    var itemSettings = outcome.EffectiveSettings ?? (item.OverrideSettings?.Clone() ?? settings);

                    if (!canceled &&
                        outcome.ExitCode != 0 &&
                        !item.IsRetryingAfterFallback &&
                        effectiveMaxWorkers > 1 &&
                        CommandBuilder.IsGpuSessionLimitError(outcome.ErrorTailSnapshot))
                    {
                        effectiveMaxWorkers = Math.Max(1, effectiveMaxWorkers - 1);
                        _activeBatchMaxWorkers = effectiveMaxWorkers;
                        item.IsRetryingAfterFallback = true;
                        item.Error = null;
                        item.ResultSummary = null;
                        TryDeleteTempFile(item.StagedTempPath);
                        item.StagedTempPath = null;
                        item.Status = QueueStatus.Pending;
                        item.ResetRunState();
                        AppendWorkerBatchLog(
                            $"[Worker Pool] GPU session limit hit on {Path.GetFileName(item.InputPath)}; stepping down concurrency to {effectiveMaxWorkers} and retrying.");
                        RefreshQueueRow(item, itemSettings);
                        pendingQueue.Enqueue(item);
                        UpdateProgressUi();
                        continue;
                    }

                    _activeBatchFinishedCount++;

                    if (canceled)
                    {
                        TryDeleteTempFile(item.StagedTempPath);
                        item.StagedTempPath = null;
                        item.Status = QueueStatus.Canceled;
                    }
                    else if (outcome.ExitCode != 0)
                    {
                        TryDeleteTempFile(item.StagedTempPath);
                        item.StagedTempPath = null;
                        item.Status = QueueStatus.Failed;
                        var hasCustomError = !string.IsNullOrEmpty(item.Error);
                        if (!hasCustomError)
                        {
                            item.Error = $"exit {outcome.ExitCode}";
                        }
                        failed++;
                        if (items.Count == 1)
                        {
                            var detail = string.IsNullOrWhiteSpace(outcome.ErrorTailSnapshot)
                                ? item.Error
                                : outcome.ErrorTailSnapshot.Trim();
                            var heading = hasCustomError
                                ? item.Error
                                : $"ffmpeg exited with code {outcome.ExitCode}.\n\n{detail}";
                            MessageBox.Show(heading, "Conversion failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                    else
                    {
                        var stagedPath = item.StagedTempPath;
                        item.StagedTempPath = null;
                        var inBytes = item.SourceInfo?.FileSizeBytes ?? item.InputSizeBytes ?? TryGetFileSize(item.InputPath);
                        var keptDueToBloat = false;
                        var stageMoveFailed = false;
                        if (!string.IsNullOrEmpty(stagedPath))
                        {
                            var stagedBytes = TryGetFileSize(stagedPath);
                            if (inBytes > 0 && stagedBytes > 0 && stagedBytes >= inBytes)
                            {
                                TryDeleteTempFile(stagedPath);
                                keptDueToBloat = true;
                                item.Status = QueueStatus.KeptOriginal;
                                item.InputSizeBytes = inBytes;
                                item.OutputSizeBytes = inBytes;
                                item.ResultSummary = $"Kept original ({MediaInfoReader.FormatFileSize(stagedBytes)} >= {MediaInfoReader.FormatFileSize(inBytes)})";
                                keptOriginal++;
                            }
                            else if (File.Exists(stagedPath))
                            {
                                try
                                {
                                    File.Move(stagedPath, item.OutputPath, overwrite: true);
                                }
                                catch (Exception moveEx)
                                {
                                    TryDeleteTempFile(stagedPath);
                                    stageMoveFailed = true;
                                    item.Status = QueueStatus.Failed;
                                    item.Error = "Could not move output file: " + moveEx.Message;
                                    failed++;
                                }
                            }
                        }

                        if (!stageMoveFailed)
                        {
                            // Clean any stale chunk dir if item finished via standard encode or kept original.
                            if (!string.IsNullOrEmpty(item.ChunkWorkDir))
                            {
                                TryDeleteSafeChunkDir(item.ChunkWorkDir);
                                item.ClearChunkState();
                            }
                        }

                        if (!keptDueToBloat && !stageMoveFailed)
                        {
                            item.Status = QueueStatus.Done;
                            _lastOutputPath = item.OutputPath;
                            done++;
                            try
                            {
                                var outBytes = File.Exists(item.OutputPath) ? new FileInfo(item.OutputPath).Length : 0;
                                if (inBytes > 0)
                                {
                                    item.InputSizeBytes = inBytes;
                                }
                                if (outBytes > 0)
                                {
                                    item.OutputSizeBytes = outBytes;
                                }
                                if (inBytes > 0 && outBytes > 0)
                                {
                                    totalInputBytes += inBytes;
                                    totalOutputBytes += outBytes;
                                    item.ResultSummary = MediaInfoReader.FormatSavingsSummary(inBytes, outBytes);
                                }
                            }
                            catch
                            {
                            }
                        }
                    }

                    RefreshQueueRow(item, itemSettings);
                    SaveQueueState();
                    if (!outcome.SkipLogWrite)
                    {
                        WriteLogFile(item, outcome.ExitCode, outcome.ProbeLogHeader);
                    }

                    if (items.Count > 1 && effectiveMaxWorkers > 1)
                    {
                        var statusLabel = item.Status switch
                        {
                            QueueStatus.Done => "Done" + (string.IsNullOrEmpty(item.ResultSummary) ? string.Empty : " (" + item.ResultSummary + ")"),
                            QueueStatus.KeptOriginal => item.ResultSummary ?? "Kept original",
                            QueueStatus.Failed => "Failed: " + (item.Error ?? "unknown error"),
                            QueueStatus.Canceled => "Canceled",
                            _ => item.Status.ToString()
                        };
                        AppendWorkerBatchLog($"=== [{statusLabel}] {Path.GetFileName(item.InputPath)} ===");
                        if (item.Status == QueueStatus.Failed && !string.IsNullOrWhiteSpace(outcome.ErrorTailSnapshot))
                        {
                            var errLines = outcome.ErrorTailSnapshot.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                            foreach (var tailLine in errLines.Skip(Math.Max(0, errLines.Length - 8)))
                            {
                                AppendWorkerBatchLog("  " + tailLine);
                            }
                        }
                    }

                    if (canceled && runningTasks.Count == 0 && pendingQueue.Count > 0)
                    {
                        var remaining = pendingQueue.Count;
                        if (MessageBox.Show(
                                $"Conversion stopped. Convert the remaining {remaining} file(s)?",
                                "Stopped", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                        {
                            while (pendingQueue.Count > 0)
                            {
                                var canceledItem = pendingQueue.Dequeue();
                                canceledItem.Status = QueueStatus.Canceled;
                                _activeBatchFinishedCount++;
                                RefreshQueueRow(canceledItem);
                            }
                            break;
                        }

                        canceled = false;
                        _convertCts?.Dispose();
                        _convertCts = CancellationTokenSource.CreateLinkedTokenSource(_formCts.Token);
                        btnConvert.Enabled = true;
                        btnConvert.Text = "&Stop";
                    }

                    UpdateProgressUi();
                }

                var canceledCount = items.Count(x => x.Status == QueueStatus.Canceled);
                var statusParts = new List<string> { $"{done}/{items.Count} converted" };
                if (keptOriginal > 0) statusParts.Add($"{keptOriginal} kept original");
                if (canceledCount > 0) statusParts.Add($"{canceledCount} canceled");
                if (failed > 0) statusParts.Add($"{failed} failed");
                var savingsNote = done > 0 && totalInputBytes > 0 && totalOutputBytes > 0
                    ? " (" + MediaInfoReader.FormatSavingsSummary(totalInputBytes, totalOutputBytes) + ")"
                    : string.Empty;
                lblProgress.Text = string.Join(", ", statusParts) + savingsNote + ".";
                if (failed == 0 && canceledCount == 0 && (done + keptOriginal) == items.Count && items.Count > 0 &&
                    (_totalDurationSeconds.HasValue || items.Count > 1))
                {
                    progressBar1.Value = 100;
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                {
                    MessageBox.Show("Unexpected error during conversion: " + ex.Message, "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                // Drain any still-running workers before clearing _activeWorkers or disposing _convertCts.
                if (runningTasks.Count > 0)
                {
                    RequestStop();
                    try { await Task.WhenAll(runningTasks.Keys).ConfigureAwait(true); } catch { }
                    foreach (var remainingItem in runningTasks.Values)
                    {
                        if (remainingItem.Status == QueueStatus.Converting)
                        {
                            remainingItem.Status = QueueStatus.Canceled;
                        }
                    }
                    runningTasks.Clear();
                }
                foreach (var cleanupItem in items)
                {
                    TryDeleteTempFile(cleanupItem.StagedTempPath);
                    cleanupItem.StagedTempPath = null;
                }
                converting = false;
                lock (_workersLock)
                {
                    _activeWorkers.Clear();
                    _activeItemSettings.Clear();
                }
                _activeBatchTotalItems = 0;
                _activeBatchFinishedCount = 0;
                _activeBatchMaxWorkers = 1;
                _convertCts?.Dispose();
                _convertCts = null;
                SaveQueueState();
                if (!IsDisposed && !Disposing)
                {
                    SetConvertingUiState(false);
                    btnConvert.Enabled = true;
                    btnConvert.Text = "&Convert";
                    if (_pendingEncoderRefresh)
                    {
                        _pendingEncoderRefresh = false;
                        ApplyCodecAndContainerLists(_availableEncoders, _workingHardwareEncoders, detecting: _encoderDetecting);
                        BuildParams();
                    }
                    if (_queueProbeBacklog.Count > 0 && !_queueProbeRunning && !string.IsNullOrEmpty(_ffprobePath))
                    {
                        _ = RunQueueProbeLoopAsync();
                    }
                }
            }

            if (IsDisposed || Disposing)
            {
                return;
            }

            // Trigger shutdown BEFORE any modal notification dialog so chkNotify never blocks overnight shutdown.
            if (chkShutdown.Checked && !canceled && done > 0)
            {
                try
                {
                    var shutdownExe = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
                    Process.Start(new ProcessStartInfo(shutdownExe, "/s /t 60") { CreateNoWindow = true, UseShellExecute = false });
                    MessageBox.Show("The PC will shut down in 60 seconds.\n\nRun 'shutdown /a' to abort.",
                        "Shutting down", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch
                {
                }
            }
            else if (chkNotify.Checked)
            {
                var summary = failed > 0
                    ? $"Finished: {done} converted, {failed} failed. Check the Command & Log tab or saved logs for details."
                    : $"All conversions finished ({done} converted).";
                MessageBox.Show(summary, "AliHaFFMPEG",
                    MessageBoxButtons.OK, failed > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            }
            else if (items.Count > 1 && failed > 0)
            {
                MessageBox.Show(
                    $"Batch finished: {done} converted, {failed} failed.\n\nUse 'Retry Failed' or 'Open Last Log' for details.",
                    "Batch completed with errors", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private int ResolveConfiguredWorkerCount(List<QueueItem> items, ConversionSettings batchSettings)
        {
            var selected = cmbWorkerConcurrency?.SelectedItem as string;
            if (!string.IsNullOrEmpty(selected) &&
                int.TryParse(selected, NumberStyles.Integer, CultureInfo.InvariantCulture, out var explicitWorkers) &&
                explicitWorkers >= 1 && explicitWorkers <= 4)
            {
                return Math.Min(explicitWorkers, Math.Max(1, items.Count));
            }

            var itemConfigs = items.Select(x => x.OverrideSettings ?? batchSettings).ToList();
            var autoSlots = CommandBuilder.ResolveAutoConcurrency(itemConfigs, Environment.ProcessorCount);
            return Math.Clamp(Math.Min(autoSlots, Math.Max(1, items.Count)), 1, 4);
        }

        private void AppendWorkerBatchLog(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return;
            }

            lock (_uiLogLock)
            {
                _uiLogBuffer.AppendLine(line);
                if (_uiLogBuffer.Length > 64000)
                {
                    _uiLogBuffer.Remove(0, _uiLogBuffer.Length - 32000);
                    _renderedLogLength = -1;
                }
            }

            UpdateLogUi();
        }

        private void cmbWorkerConcurrency_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_uiSettingsLoaded && !converting)
            {
                SaveUiSettings();
            }
        }

        private void cmbHwPipeline_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_applyingPreset || !_uiSettingsLoaded || converting)
            {
                return;
            }
            SaveUiSettings();
            BuildParams();
        }

        private void chkHdrToneMap_CheckedChanged(object sender, EventArgs e)
        {
            if (_applyingPreset)
            {
                return;
            }
            if (_uiSettingsLoaded && !converting)
            {
                SaveUiSettings();
            }
            BuildParams();
        }

        private void chkKeepOriginalIfLarger_CheckedChanged(object sender, EventArgs e)
        {
            if (_applyingPreset || !_uiSettingsLoaded || converting)
            {
                return;
            }
            SaveUiSettings();
        }

        private void cmbChunkingMode_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_applyingPreset)
            {
                return;
            }
            if (_uiSettingsLoaded && !converting)
            {
                SaveUiSettings();
            }
            BuildParams();
        }

        private async void btnBenchmarkWorkers_Click(object sender, EventArgs e)
        {
            if (converting)
            {
                return;
            }
            if (string.IsNullOrEmpty(_ffmpegPath))
            {
                MessageBox.Show(this, "ffmpeg.exe is required before benchmarking workers.", "Benchmark Workers",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string targetPath = null;
            MediaInfo targetInfo = null;
            if (lstQueue.SelectedItems.Count > 0 && lstQueue.SelectedItems[0].Tag is QueueItem selItem)
            {
                targetPath = selItem.InputPath;
                targetInfo = selItem.SourceInfo;
            }
            else if (_queue.Count > 0)
            {
                var first = _queue.FirstOrDefault(x => x.HasVideoStream != false && !x.IsStillImage) ?? _queue[0];
                targetPath = first.InputPath;
                targetInfo = first.SourceInfo;
            }
            else if (!string.IsNullOrWhiteSpace(txtFilePath.Text) && File.Exists(txtFilePath.Text))
            {
                targetPath = txtFilePath.Text;
                targetInfo = _selectedMediaInfo;
            }

            if (string.IsNullOrEmpty(targetPath) || !File.Exists(targetPath))
            {
                MessageBox.Show(this, "Select or queue a video file before benchmarking parallel workers.", "Benchmark Workers",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            btnBenchmarkWorkers.Enabled = false;
            btnBenchmarkWorkers.Text = "Running...";
            btnConvert.Enabled = false;
            lblProgress.Visible = true;
            lblProgress.Text = "Benchmarking parallel workers...";
            try
            {
                if (targetInfo == null && !string.IsNullOrEmpty(_ffprobePath))
                {
                    targetInfo = await MediaInfoReader.GetMediaInfoAsync(_ffprobePath, targetPath, _formCts.Token).ConfigureAwait(true);
                }
                if (IsDisposed || Disposing || converting)
                {
                    return;
                }
                if (targetInfo != null && (!targetInfo.HasVideoStream || targetInfo.IsStillImage))
                {
                    MessageBox.Show(this, "Worker benchmark requires a multi-frame video file.", "Benchmark Workers",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                ConversionSettings settings;
                try
                {
                    settings = BuildSettings(strict: false);
                }
                catch
                {
                    settings = new ConversionSettings { VideoCodec = "libx264", Crf = 23, Format = "mkv" };
                }

                var progress = new Progress<string>(msg =>
                {
                    if (!IsDisposed && !Disposing && !converting)
                    {
                        lblProgress.Text = msg;
                    }
                });

                var result = await QualityOptimizer.BenchmarkWorkersAsync(
                    _ffmpegPath,
                    targetPath,
                    settings,
                    _capabilities,
                    targetInfo,
                    progress,
                    _formCts.Token).ConfigureAwait(true);

                if (IsDisposed || Disposing || converting)
                {
                    return;
                }

                lblProgress.Text = result.Summary ?? "Benchmark complete.";
                var answer = MessageBox.Show(
                    this,
                    result.Summary + Environment.NewLine + Environment.NewLine +
                    $"Apply recommended {result.RecommendedWorkers} parallel worker(s) now?",
                    "Worker Benchmark Results",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information);

                if (answer == DialogResult.Yes)
                {
                    var idx = cmbWorkerConcurrency.FindStringExact(result.RecommendedWorkers.ToString(CultureInfo.InvariantCulture));
                    if (idx >= 0)
                    {
                        cmbWorkerConcurrency.SelectedIndex = idx;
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
                    lblProgress.Text = "Worker benchmark failed.";
                    MessageBox.Show(this, "Worker benchmark failed:\n\n" + ex.Message, "Benchmark Workers",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (!IsDisposed && !Disposing)
                {
                    btnBenchmarkWorkers.Text = "Benchmark...";
                    btnBenchmarkWorkers.Enabled = !converting;
                    btnConvert.Enabled = true;
                }
            }
        }

        private static int ParseChunkingModeIndex(string chunkingMode, bool? legacyChunkedParallel = null)
        {
            if (!string.IsNullOrWhiteSpace(chunkingMode))
            {
                var trimmed = chunkingMode.Trim();
                if (string.Equals(trimmed, "FastKeyframe", StringComparison.OrdinalIgnoreCase))
                {
                    return 1;
                }
                if (string.Equals(trimmed, "SceneCut", StringComparison.OrdinalIgnoreCase))
                {
                    return 2;
                }
                if (string.Equals(trimmed, "SceneCutTargetQuality", StringComparison.OrdinalIgnoreCase))
                {
                    return 3;
                }
                if (string.Equals(trimmed, "Off", StringComparison.OrdinalIgnoreCase))
                {
                    return 0;
                }
            }
            return legacyChunkedParallel == true ? 1 : 0;
        }

        private void chkBackgroundMode_CheckedChanged(object sender, EventArgs e)
        {
            ProcessRunner.BackgroundModeDefault = chkBackgroundMode.Checked;
            if (_applyingPreset || !_uiSettingsLoaded || converting)
            {
                return;
            }
            SaveUiSettings();
        }

        private void cmbGpuQuality_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_applyingPreset)
            {
                return;
            }
            if (_uiSettingsLoaded && !converting)
            {
                SaveUiSettings();
            }
            SettingChanged(sender, e);
        }

        private void chkGpuSplitEncode_CheckedChanged(object sender, EventArgs e)
        {
            if (_applyingPreset)
            {
                return;
            }
            if (_uiSettingsLoaded && !converting)
            {
                SaveUiSettings();
            }
            SettingChanged(sender, e);
        }

        private void chkGpuDeinterlace_CheckedChanged(object sender, EventArgs e)
        {
            if (_applyingPreset)
            {
                return;
            }
            if (_uiSettingsLoaded && !converting)
            {
                SaveUiSettings();
            }
            SettingChanged(sender, e);
        }

        private void chkPerceptualHevc_CheckedChanged(object sender, EventArgs e)
        {
            if (_applyingPreset)
            {
                return;
            }
            if (_uiSettingsLoaded && !converting)
            {
                SaveUiSettings();
            }
            SettingChanged(sender, e);
        }

        private void chkAv1FastDecode_CheckedChanged(object sender, EventArgs e)
        {
            if (_applyingPreset)
            {
                return;
            }
            if (_uiSettingsLoaded && !converting)
            {
                SaveUiSettings();
            }
            SettingChanged(sender, e);
        }

        private void cmbMp4FastStart_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_applyingPreset)
            {
                return;
            }
            if (_uiSettingsLoaded && !converting)
            {
                SaveUiSettings();
            }
            SettingChanged(sender, e);
        }

        private void cmbPerceptualMetric_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_applyingPreset)
            {
                return;
            }
            if (_uiSettingsLoaded && !converting)
            {
                SaveUiSettings();
            }
            SettingChanged(sender, e);
        }

        private void cmbTurboGpuBackend_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_applyingPreset)
            {
                return;
            }
            if (_uiSettingsLoaded && !converting)
            {
                SaveUiSettings();
            }
            BuildParams();
        }

        private void chkMultiGpuVendor_CheckedChanged(object sender, EventArgs e)
        {
            if (_applyingPreset)
            {
                return;
            }
            if (_uiSettingsLoaded && !converting)
            {
                SaveUiSettings();
            }
            BuildParams();
        }

        private void btnTurboGpuSetup_Click(object sender, EventArgs e)
        {
            ShowAboutDialog();
        }

        private static int ParseTurboGpuBackendIndex(string value)
        {
            return !string.IsNullOrWhiteSpace(value) &&
                   string.Equals(value.Trim(), "AutoWhenInstalled", StringComparison.OrdinalIgnoreCase)
                ? 1
                : 0;
        }

        private string GetConfiguredRigayaPathForCodec(string videoCodec)
        {
            if (string.IsNullOrWhiteSpace(videoCodec))
            {
                return null;
            }
            if (videoCodec.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase))
            {
                return _nvEncCPath;
            }
            if (videoCodec.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase))
            {
                return _qsvEncCPath;
            }
            if (videoCodec.EndsWith("_amf", StringComparison.OrdinalIgnoreCase))
            {
                return _vceEncCPath;
            }
            return null;
        }

        private IReadOnlyDictionary<RigayaVendor, string> GetConfiguredRigayaPaths()
        {
            var dict = new Dictionary<RigayaVendor, string>();
            if (!string.IsNullOrWhiteSpace(_nvEncCPath)) { dict[RigayaVendor.NvEncC] = _nvEncCPath; }
            if (!string.IsNullOrWhiteSpace(_qsvEncCPath)) { dict[RigayaVendor.QsvEncC] = _qsvEncCPath; }
            if (!string.IsNullOrWhiteSpace(_vceEncCPath)) { dict[RigayaVendor.VCEEncC] = _vceEncCPath; }
            return dict;
        }

        private void SetConfiguredRigayaPath(RigayaVendor vendor, string path)
        {
            var sanitized = !string.IsNullOrWhiteSpace(path) && NativeGpuBackend.IsSafeConfiguredExecutablePath(path)
                ? Path.GetFullPath(path.Trim())
                : null;
            switch (vendor)
            {
                case RigayaVendor.NvEncC:
                    _nvEncCPath = sanitized;
                    break;
                case RigayaVendor.QsvEncC:
                    _qsvEncCPath = sanitized;
                    break;
                case RigayaVendor.VCEEncC:
                    _vceEncCPath = sanitized;
                    break;
            }
            if (_uiSettingsLoaded && !converting)
            {
                SaveUiSettings();
            }
            RebuildCapabilitiesSnapshot();
            BuildParams();
        }

        private void RebuildCapabilitiesSnapshot()
        {
            _capabilities = new EncoderCapabilities(
                _availableEncoders,
                _availableFilters,
                _availableHwAccels,
                _workingHardwareEncoders,
                _capabilities?.SupportsVmafThreads ?? false,
                NativeGpuBackend.DiscoverInstalledTools(PresetsDir, _nvEncCPath, _qsvEncCPath, _vceEncCPath));
        }

        private static int ParseMp4FastStartIndex(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return 0;
            }
            var trimmed = value.Trim();
            if (string.Equals(trimmed, "PreReservedFastStart", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }
            if (string.Equals(trimmed, "Fragmented", StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }
            if (string.Equals(trimmed, "LocalStandard", StringComparison.OrdinalIgnoreCase))
            {
                return 3;
            }
            return 0;
        }

        private static int ParsePerceptualMetricIndex(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return 0;
            }
            var trimmed = value.Trim();
            if (string.Equals(trimmed, "Xpsnr", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }
            if (string.Equals(trimmed, "Vmaf", StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }
            if (string.Equals(trimmed, "Ssim", StringComparison.OrdinalIgnoreCase))
            {
                return 3;
            }
            return 0;
        }

        private static int ParseGpuQualityIndex(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return 0;
            }
            var trimmed = value.Trim();
            if (string.Equals(trimmed, "UltraHighQuality", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }
            if (string.Equals(trimmed, "UltraHighQualityTemporal", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "UhqTemporalFilter", StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }
            return 0;
        }

        private static bool HasLastNoOverwriteFlag(string extraArgs)
        {
            if (string.IsNullOrWhiteSpace(extraArgs))
            {
                return false;
            }
            try
            {
                var tokens = FfmpegArgValidator.TokenizeExtraArgs(extraArgs);
                var last = tokens.LastOrDefault(t =>
                    string.Equals(t, "-n", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t, "-y", StringComparison.OrdinalIgnoreCase));
                return string.Equals(last, "-n", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static long TryGetFileSize(string path)
        {
            try
            {
                return !string.IsNullOrEmpty(path) && File.Exists(path) ? new FileInfo(path).Length : 0L;
            }
            catch
            {
                return 0L;
            }
        }

        private static void TryDeleteTempFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }

        private async Task<(LoudnormStats Stats, string LogLine)> ResolveTwoPassLoudnormAsync(
            ConversionSettings settings, QueueItem item, bool streamToUiLog)
        {
            if (settings == null || !settings.TwoPassLoudnorm ||
                string.Equals(settings.Format, "gif", StringComparison.OrdinalIgnoreCase))
            {
                return (null, null);
            }

            var audioNorm = CommandBuilder.NormalizeAudioCodec(settings.AudioCodec);
            if (string.Equals(audioNorm, "copy", StringComparison.OrdinalIgnoreCase))
            {
                return (null, null);
            }

            if (item.SourceInfo != null &&
                string.IsNullOrEmpty(item.SourceInfo.AudioCodec) &&
                item.SourceInfo.AudioBitrateKbps.HasValue &&
                item.SourceInfo.AudioBitrateKbps.Value == 0)
            {
                return (null, "[Loudnorm] Skipping 2-pass loudness (input has no audio stream).");
            }

            if (!string.IsNullOrWhiteSpace(settings.ExtraArgs))
            {
                try
                {
                    var tokens = FfmpegArgValidator.TokenizeExtraArgs(settings.ExtraArgs);
                    if (tokens.Any(t =>
                        string.Equals(t, "-an", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(t, "-af", StringComparison.OrdinalIgnoreCase) ||
                        t.StartsWith("-af=", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(t, "-filter:a", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(t, "-filter_complex", StringComparison.OrdinalIgnoreCase)))
                    {
                        return (null, null);
                    }
                }
                catch
                {
                }
            }

            if (streamToUiLog && !IsDisposed && !Disposing)
            {
                lblProgress.Text = "Analyzing EBU R128 loudness (pass 1/2)...";
                if (!txtLog.IsDisposed)
                {
                    txtLog.AppendText("[Loudnorm] Measuring integrated loudness (pass 1/2)..." + Environment.NewLine);
                }
            }

            var pass1Args = CommandBuilder.BuildLoudnormPass1Arguments(settings, item.InputPath, item.TotalSeconds);
            var capture = await ProcessRunner.CaptureAsync(_ffmpegPath, pass1Args, 600000, _convertCts.Token).ConfigureAwait(true);
            if (canceled || IsDisposed || Disposing || capture == null || capture.ExitCode != 0)
            {
                return (null, "[Loudnorm] Pass 1 measurement unavailable; proceeding without loudnorm.");
            }

            var combined = (capture.Stderr ?? string.Empty) + "\n" + (capture.Stdout ?? string.Empty);
            var stats = CommandBuilder.TryParseLoudnormJson(combined);
            if (stats == null)
            {
                return (null, "[Loudnorm] Silent or unmeasurable audio; skipping 2-pass loudness.");
            }

            var note = string.Create(CultureInfo.InvariantCulture,
                $"[Loudnorm] Measured I={stats.InputI:0.0} LUFS, TP={stats.InputTp:0.0} dBTP, LRA={stats.InputLra:0.0} LU, offset={stats.TargetOffset:0.00} dB.");
            if (streamToUiLog && !txtLog.IsDisposed)
            {
                txtLog.AppendText(note + Environment.NewLine);
            }
            return (stats, note);
        }

        private async Task<ItemRunOutcome> ExecuteQueueItemAsync(QueueItem item, ConversionSettings itemSettings, bool isSingleItemRun)
        {
            if (item.SourceInfo == null &&
                _selectedMediaInfo != null &&
                string.Equals(item.InputPath, txtFilePath.Text, StringComparison.OrdinalIgnoreCase))
            {
                item.SourceInfo = _selectedMediaInfo;
                item.TotalSeconds = _selectedMediaInfo.DurationSeconds;
                item.AudioBitrateKbps = _selectedMediaInfo.AudioBitrateKbps;
                item.HasVideoStream = _selectedMediaInfo.HasVideoStream;
                item.IsStillImage = _selectedMediaInfo.IsStillImage;
            }

            if (item.SourceInfo == null && !string.IsNullOrEmpty(_ffprobePath))
            {
                try
                {
                    var probe = await MediaInfoReader
                        .GetMediaInfoAsync(_ffprobePath, item.InputPath, _convertCts.Token)
                        .ConfigureAwait(true);
                    if (IsDisposed || Disposing)
                    {
                        return new ItemRunOutcome { ExitCode = -1, EffectiveSettings = itemSettings, SkipLogWrite = true };
                    }
                    if (probe != null)
                    {
                        item.SourceInfo = probe;
                        item.TotalSeconds = probe.DurationSeconds;
                        item.AudioBitrateKbps = probe.AudioBitrateKbps;
                        item.HasVideoStream = probe.HasVideoStream;
                        item.IsStillImage = probe.IsStillImage;
                    }
                }
                catch (OperationCanceledException) when (canceled && !_formCts.IsCancellationRequested)
                {
                }
            }

            if (isSingleItemRun)
            {
                lock (_progressLock) { _totalDurationSeconds = item.TotalSeconds; }
                // Ensure _totalDurationSeconds resets cleanly in finally if needed }
            }

            int exitCode = -1;
            string probeLogHeader = null;
            if (canceled)
            {
                exitCode = -1;
            }
            else if (string.Equals(itemSettings.Format, "gif", StringComparison.OrdinalIgnoreCase) &&
                     item.HasVideoStream == false)
            {
                item.Error = "Input has no video stream for GIF output.";
                return new ItemRunOutcome
                {
                    ExitCode = -1,
                    EffectiveSettings = itemSettings,
                    ErrorTailSnapshot = item.Error
                };
            }
            else
            {
                var isVideoEncode = !CommandBuilder.IsAudioOnlyFormat(itemSettings.Format) &&
                                    !string.Equals(itemSettings.Format, "gif", StringComparison.OrdinalIgnoreCase) &&
                                    !string.IsNullOrEmpty(itemSettings.VideoCodec) &&
                                    !string.Equals(itemSettings.VideoCodec, "copy", StringComparison.OrdinalIgnoreCase) &&
                                    !CommandBuilder.IgnoresQualitySettings(itemSettings.VideoCodec) &&
                                    item.HasVideoStream != false &&
                                    !item.IsStillImage;

                var useAutoOptimal = isVideoEncode && itemSettings.QualityMode == QualityMode.AutoOptimal;
                var useTwoPass = isVideoEncode &&
                                 CommandBuilder.SupportsTwoPass(itemSettings.VideoCodec) &&
                                 ((itemSettings.QualityMode == QualityMode.TargetSizeMb &&
                                   CommandBuilder.ComputeTargetBitrate(itemSettings, item.TotalSeconds, item.AudioBitrateKbps).HasValue) ||
                                  (itemSettings.QualityMode == QualityMode.Bitrate &&
                                   itemSettings.TwoPass &&
                                   !string.IsNullOrWhiteSpace(itemSettings.VideoBitrate)));

                var targetOutputPath = !string.IsNullOrEmpty(item.StagedTempPath) ? item.StagedTempPath : item.OutputPath;
                var overlapLoudnormWithTwoPass = useTwoPass &&
                                                 itemSettings.TwoPassLoudnorm &&
                                                 !string.Equals(itemSettings.Format, "gif", StringComparison.OrdinalIgnoreCase);

                if (useTwoPass && overlapLoudnormWithTwoPass)
                {
                    var loudnormTask = ResolveTwoPassLoudnormAsync(itemSettings, item, streamToUiLog: false);
                    var (twoPassExit, twoPassLoudnormNote) = await RunTwoPassAsync(
                        itemSettings, item, isSingleItemRun, targetOutputPath, loudnormStats: null, loudnormTask: loudnormTask).ConfigureAwait(true);
                    probeLogHeader = twoPassLoudnormNote;
                    exitCode = twoPassExit;
                }
                else
                {
                    var (loudnormStats, loudnormNote) = await ResolveTwoPassLoudnormAsync(itemSettings, item, isSingleItemRun).ConfigureAwait(true);
                    if (canceled || IsDisposed || Disposing)
                    {
                        return new ItemRunOutcome
                        {
                            ExitCode = -1,
                            EffectiveSettings = itemSettings,
                            ProbeLogHeader = loudnormNote,
                            SkipLogWrite = true
                        };
                    }

                    var isSceneCutTargetQuality = isVideoEncode &&
                                                  itemSettings.ChunkingMode == ChunkingMode.SceneCutTargetQuality &&
                                                  !useTwoPass;
                    var useChunked = isVideoEncode &&
                                     itemSettings.ChunkedParallel &&
                                     !useTwoPass &&
                                     (!useAutoOptimal || isSceneCutTargetQuality);

                    string turboLogNote = null;
                    RigayaBackendPlan turboPlan = null;
                    if (itemSettings.TurboGpuBackend == TurboGpuBackendMode.AutoWhenInstalled)
                    {
                        if (useAutoOptimal && !isSceneCutTargetQuality)
                        {
                            turboLogNote = "[Turbo GPU] Bypassed (Auto Optimal probing uses FFmpeg). Falling back to FFmpeg.";
                        }
                        else if (useTwoPass)
                        {
                            turboLogNote = "[Turbo GPU] Bypassed (Two-pass encoding uses FFmpeg). Falling back to FFmpeg.";
                        }
                        else if (useChunked)
                        {
                            turboLogNote = "[Turbo GPU] Bypassed (Chunked parallel mode uses FFmpeg). Falling back to FFmpeg.";
                        }
                        else
                        {
                            turboPlan = NativeGpuBackend.TryBuildConversionPlan(
                                itemSettings,
                                item.InputPath,
                                targetOutputPath,
                                item.SourceInfo,
                                _capabilities,
                                GetConfiguredRigayaPathForCodec(itemSettings.VideoCodec),
                                PresetsDir);
                            if (!turboPlan.CanUse)
                            {
                                turboLogNote = $"[Turbo GPU] Bypassed ({turboPlan.BypassReason}) Falling back to FFmpeg.";
                            }
                        }

                        if (!string.IsNullOrEmpty(turboLogNote))
                        {
                            AppendWorkerBatchLog(turboLogNote);
                        }
                    }

                    if (useAutoOptimal && !isSceneCutTargetQuality)
                    {
                        (exitCode, probeLogHeader) = await RunAutoOptimalAsync(itemSettings, item, isSingleItemRun, targetOutputPath, loudnormStats).ConfigureAwait(true);
                        if (!string.IsNullOrEmpty(turboLogNote))
                        {
                            probeLogHeader = string.IsNullOrEmpty(probeLogHeader)
                                ? turboLogNote
                                : turboLogNote + Environment.NewLine + probeLogHeader;
                        }
                        if (!string.IsNullOrEmpty(loudnormNote))
                        {
                            probeLogHeader = string.IsNullOrEmpty(probeLogHeader)
                                ? loudnormNote
                                : loudnormNote + Environment.NewLine + probeLogHeader;
                        }
                    }
                    else if (useTwoPass)
                    {
                        probeLogHeader = string.IsNullOrEmpty(turboLogNote)
                            ? loudnormNote
                            : (string.IsNullOrEmpty(loudnormNote) ? turboLogNote : turboLogNote + Environment.NewLine + loudnormNote);
                        (exitCode, _) = await RunTwoPassAsync(itemSettings, item, isSingleItemRun, targetOutputPath, loudnormStats).ConfigureAwait(true);
                    }
                    else
                    {
                        probeLogHeader = string.IsNullOrEmpty(turboLogNote)
                            ? loudnormNote
                            : (string.IsNullOrEmpty(loudnormNote) ? turboLogNote : turboLogNote + Environment.NewLine + loudnormNote);
                        int? chunkExit = null;
                        if (useChunked)
                        {
                            string chunkHeader;
                            (chunkExit, chunkHeader) = await TryRunChunkedEncodeAsync(
                                itemSettings, item, isSingleItemRun, targetOutputPath).ConfigureAwait(true);
                            if (!string.IsNullOrEmpty(chunkHeader))
                            {
                                probeLogHeader = string.IsNullOrEmpty(probeLogHeader)
                                    ? chunkHeader
                                    : probeLogHeader + Environment.NewLine + chunkHeader;
                            }
                        }

                        if (chunkExit.HasValue)
                        {
                            exitCode = chunkExit.Value;
                        }
                        else if (useAutoOptimal)
                        {
                            (exitCode, var autoHeader) = await RunAutoOptimalAsync(itemSettings, item, isSingleItemRun, targetOutputPath, loudnormStats).ConfigureAwait(true);
                            if (!string.IsNullOrEmpty(autoHeader))
                            {
                                probeLogHeader = string.IsNullOrEmpty(probeLogHeader)
                                    ? autoHeader
                                    : probeLogHeader + Environment.NewLine + autoHeader;
                            }
                        }
                        else
                        {
                            var completedWithRigaya = false;
                            if (turboPlan != null && turboPlan.CanUse)
                            {
                                var logToUi = isSingleItemRun || _activeBatchMaxWorkers <= 1;
                                if (logToUi)
                                {
                                    UpdateCommandPreview(turboPlan.DisplayCommand);
                                }
                                lock (item.ExecutionLock)
                                {
                                    item.CurrentPass = 1;
                                    item.TotalPasses = 1;
                                }

                                var vendorName = NativeGpuBackend.GetDisplayName(turboPlan.Vendor!.Value);
                                var startMsg = $"[Turbo GPU] Using {vendorName}: {turboPlan.DisplayCommand}";
                                AppendWorkerBatchLog(startMsg);
                                turboLogNote = startMsg;
                                probeLogHeader = string.IsNullOrEmpty(probeLogHeader)
                                    ? startMsg
                                    : probeLogHeader + Environment.NewLine + startMsg;

                                exitCode = await RunRigayaForItemAsync(item, turboPlan, streamToUiLog: logToUi).ConfigureAwait(true);
                                if (canceled || exitCode == 0)
                                {
                                    completedWithRigaya = true;
                                }
                                else
                                {
                                    try
                                    {
                                        if (File.Exists(targetOutputPath))
                                        {
                                            File.Delete(targetOutputPath);
                                        }
                                    }
                                    catch
                                    {
                                    }

                                    var fallbackMsg = $"[Turbo GPU] {vendorName} failed (exit code {exitCode}); falling back to FFmpeg.";
                                    AppendWorkerBatchLog(fallbackMsg);
                                    turboLogNote = startMsg + Environment.NewLine + fallbackMsg;
                                    probeLogHeader = string.IsNullOrEmpty(probeLogHeader)
                                        ? fallbackMsg
                                        : probeLogHeader + Environment.NewLine + fallbackMsg;

                                    item.Error = null;
                                    item.ResetRunState();
                                }
                            }

                            if (!completedWithRigaya)
                            {
                            var activeWorkerCount = Math.Max(1, _activeBatchMaxWorkers);
                            List<string> args;
                            try
                            {
                                args = CommandBuilder.BuildArguments(
                                    itemSettings, item.InputPath, targetOutputPath,
                                    item.TotalSeconds, item.AudioBitrateKbps, isStillImage: item.IsStillImage,
                                    capabilities: _capabilities, sourceInfo: item.SourceInfo, loudnormStats: loudnormStats,
                                    concurrentWorkers: activeWorkerCount);
                            }
                            catch (ArgumentException ex)
                            {
                                item.Error = ex.Message;
                                return new ItemRunOutcome
                                {
                                    ExitCode = -1,
                                    EffectiveSettings = itemSettings,
                                    ErrorTailSnapshot = ex.Message,
                                    SkipLogWrite = true
                                };
                            }

                            var displayCmd = CommandBuilder.FormatCommandLine(args, item.InputPath, targetOutputPath);
                            if (isSingleItemRun || _activeBatchMaxWorkers <= 1)
                            {
                                UpdateCommandPreview(displayCmd);
                            }
                            lock (item.ExecutionLock)
                            {
                                item.CurrentPass = 1;
                                item.TotalPasses = 1;
                            }
                            exitCode = await RunFfmpegForItemAsync(item, args, displayCmd, streamToUiLog: isSingleItemRun || _activeBatchMaxWorkers <= 1).ConfigureAwait(true);

                            var retriedConservativeGpu = false;
                            var retriedCpuToneMap = false;
                            if (!canceled &&
                                exitCode != 0 &&
                                CommandBuilder.IsHardwareEncoder(itemSettings.VideoCodec))
                            {
                                string advErrSnapshot;
                                lock (item.ExecutionLock)
                                {
                                    advErrSnapshot = item.ErrorTail.ToString();
                                }
                                if (CommandBuilder.IsGpuAdvancedFlagError(advErrSnapshot))
                                {
                                    retriedConservativeGpu = true;
                                    item.Error = null;
                                    item.ResetRunState();
                                    AppendWorkerBatchLog(
                                        $"[GPU Tuning] Advanced GPU flags unsupported on {Path.GetFileName(item.InputPath)}; retrying with conservative GPU flags.");

                                    args = CommandBuilder.BuildArguments(
                                        itemSettings, item.InputPath, targetOutputPath,
                                        item.TotalSeconds, item.AudioBitrateKbps, isStillImage: item.IsStillImage,
                                        capabilities: _capabilities, sourceInfo: item.SourceInfo, loudnormStats: loudnormStats,
                                        concurrentWorkers: activeWorkerCount, forceConservativeGpuFlags: true);
                                    displayCmd = CommandBuilder.FormatCommandLine(args, item.InputPath, targetOutputPath);
                                    if (isSingleItemRun || _activeBatchMaxWorkers <= 1)
                                    {
                                        UpdateCommandPreview(displayCmd);
                                    }
                                    lock (item.ExecutionLock)
                                    {
                                        item.CurrentPass = 1;
                                        item.TotalPasses = 1;
                                    }
                                    exitCode = await RunFfmpegForItemAsync(item, args, displayCmd, streamToUiLog: isSingleItemRun || _activeBatchMaxWorkers <= 1).ConfigureAwait(true);
                                }
                            }

                            if (!canceled &&
                                exitCode != 0 &&
                                !retriedCpuToneMap &&
                                item.SourceInfo?.IsHdr == true &&
                                itemSettings.HdrMode != HdrHandlingMode.DisableToneMapping)
                            {
                                string tmErrSnapshot;
                                lock (item.ExecutionLock)
                                {
                                    tmErrSnapshot = item.ErrorTail.ToString();
                                }
                                if (CommandBuilder.IsGpuToneMapError(tmErrSnapshot))
                                {
                                    retriedCpuToneMap = true;
                                    item.Error = null;
                                    item.ResetRunState();
                                    AppendWorkerBatchLog(
                                        $"[HDR] GPU tone-mapping failed on {Path.GetFileName(item.InputPath)}; retrying with CPU zscale/tonemap.");

                                    args = CommandBuilder.BuildArguments(
                                        itemSettings, item.InputPath, targetOutputPath,
                                        item.TotalSeconds, item.AudioBitrateKbps, isStillImage: item.IsStillImage,
                                        capabilities: _capabilities, sourceInfo: item.SourceInfo, loudnormStats: loudnormStats,
                                        concurrentWorkers: activeWorkerCount, forceCpuToneMap: true, forceConservativeGpuFlags: retriedConservativeGpu);
                                    displayCmd = CommandBuilder.FormatCommandLine(args, item.InputPath, targetOutputPath);
                                    if (isSingleItemRun || _activeBatchMaxWorkers <= 1)
                                    {
                                        UpdateCommandPreview(displayCmd);
                                    }
                                    lock (item.ExecutionLock)
                                    {
                                        item.CurrentPass = 1;
                                        item.TotalPasses = 1;
                                    }
                                    exitCode = await RunFfmpegForItemAsync(item, args, displayCmd, streamToUiLog: isSingleItemRun || _activeBatchMaxWorkers <= 1).ConfigureAwait(true);
                                }
                            }

                            if (!canceled &&
                                exitCode != 0 &&
                                !item.IsRetryingAfterFallback &&
                                itemSettings.HardwarePipeline != HardwarePipelineMode.ForceCpu &&
                                (CommandBuilder.IsHardwareEncoder(itemSettings.VideoCodec) ||
                                 CommandBuilder.IsSlowCpuVideoCodec(itemSettings.VideoCodec)))
                            {
                                string gpuErrSnapshot;
                                lock (item.ExecutionLock)
                                {
                                    gpuErrSnapshot = item.ErrorTail.ToString();
                                }
                                if (CommandBuilder.IsGpuDecodeError(gpuErrSnapshot))
                                {
                                    item.IsRetryingAfterFallback = true;
                                    item.Error = null;
                                    item.ResetRunState();
                                    itemSettings = itemSettings.Clone();
                                    itemSettings.HardwarePipeline = HardwarePipelineMode.ForceCpu;
                                    AppendWorkerBatchLog(
                                        $"[HW Pipeline] GPU decode failed on {Path.GetFileName(item.InputPath)}; retrying with CPU decode/scale.");

                                    args = CommandBuilder.BuildArguments(
                                        itemSettings, item.InputPath, targetOutputPath,
                                        item.TotalSeconds, item.AudioBitrateKbps, isStillImage: item.IsStillImage,
                                        capabilities: _capabilities, sourceInfo: item.SourceInfo, loudnormStats: loudnormStats,
                                        concurrentWorkers: activeWorkerCount, forceCpuToneMap: retriedCpuToneMap, forceConservativeGpuFlags: retriedConservativeGpu);
                                    displayCmd = CommandBuilder.FormatCommandLine(args, item.InputPath, targetOutputPath);
                                    if (isSingleItemRun || _activeBatchMaxWorkers <= 1)
                                    {
                                        UpdateCommandPreview(displayCmd);
                                    }
                                    lock (item.ExecutionLock)
                                    {
                                        item.CurrentPass = 1;
                                        item.TotalPasses = 1;
                                    }
                                    exitCode = await RunFfmpegForItemAsync(item, args, displayCmd, streamToUiLog: isSingleItemRun || _activeBatchMaxWorkers <= 1).ConfigureAwait(true);
                                }
                            }
                            }

                            if ((isSingleItemRun || _activeBatchMaxWorkers <= 1) &&
                                !string.IsNullOrEmpty(turboLogNote) &&
                                !txtLog.IsDisposed)
                            {
                                txtLog.Text = turboLogNote + Environment.NewLine + Environment.NewLine + txtLog.Text;
                            }
                        }
                    }
                }
            }

            string tailSnapshot;
            lock (item.ExecutionLock)
            {
                tailSnapshot = item.ErrorTail.ToString();
            }

            return new ItemRunOutcome
            {
                ExitCode = exitCode,
                ProbeLogHeader = probeLogHeader,
                ErrorTailSnapshot = tailSnapshot,
                EffectiveSettings = itemSettings
            };
        }

        private async Task<(int ExitCode, string ProbeLog)> RunAutoOptimalAsync(
            ConversionSettings settings, QueueItem item, bool streamToUiLog, string targetOutputPath, LoudnormStats loudnormStats)
        {
            var probeLines = new List<string>();
            if (streamToUiLog && !txtLog.IsDisposed)
            {
                txtLog.Text = "Analyzing perceptual quality samples..." + Environment.NewLine;
            }

            var caps = _capabilities;
            if (!_filtersDetected)
            {
                var filters = await EncoderCatalog.DetectFiltersAsync(_ffmpegPath, _convertCts.Token).ConfigureAwait(true);
                _availableFilters = filters;
                _supportsLibVmaf = filters.Contains("libvmaf");
                _filtersDetected = true;
                caps = new EncoderCapabilities(
                    _availableEncoders,
                    filters,
                    _availableHwAccels,
                    _workingHardwareEncoders,
                    _capabilities.SupportsVmafThreads,
                    NativeGpuBackend.DiscoverInstalledTools(PresetsDir, _nvEncCPath, _qsvEncCPath, _vceEncCPath));
                _capabilities = caps;
            }

            var effectiveMetric = QualityOptimizer.ResolveEffectiveMetric(settings.PerceptualMetric, depth: null, caps);

            var logProgress = new Progress<string>(line =>
            {
                if (string.IsNullOrEmpty(line))
                {
                    return;
                }
                probeLines.Add(line);
                if (streamToUiLog && !txtLog.IsDisposed)
                {
                    txtLog.AppendText(line + Environment.NewLine);
                    txtLog.SelectionStart = txtLog.TextLength;
                    txtLog.ScrollToCaret();
                }
            });

            var statusProgress = new Progress<(int Step, int TotalSteps, int CandidateCrf)>(info =>
            {
                if (!IsDisposed && !Disposing && converting && streamToUiLog)
                {
                    lblProgress.Text = $"Analyzing optimal quality: probe {info.Step}/{info.TotalSteps} (CRF {info.CandidateCrf})...";
                }
            });

            OptimalQualityResult optResult;
            try
            {
                optResult = await QualityOptimizer.FindOptimalCrfAsync(
                    _ffmpegPath,
                    settings,
                    item.InputPath,
                    item.SourceInfo,
                    effectiveMetric,
                    caps.SupportsVmafThreads,
                    caps,
                    logProgress,
                    statusProgress,
                    _convertCts.Token).ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (canceled && !_formCts.IsCancellationRequested)
            {
                return (-1, string.Join(Environment.NewLine, probeLines));
            }
            catch (Exception ex)
            {
                item.Error = ex.Message;
                return (-1, string.Join(Environment.NewLine, probeLines));
            }

            if (canceled || IsDisposed || Disposing)
            {
                return (-1, string.Join(Environment.NewLine, probeLines));
            }

            if (optResult.ExceededSourceBitrate)
            {
                var warnLine = "[Auto Optimal] Warning: estimated output bitrate meets or exceeds source bitrate.";
                probeLines.Add(warnLine);
            }

            var resolved = settings.Clone();
            resolved.Crf = optResult.ChosenCrf;
            resolved.QualityMode = QualityMode.Crf;

            List<string> args;
            try
            {
                args = CommandBuilder.BuildArguments(
                    resolved, item.InputPath, targetOutputPath,
                    item.TotalSeconds, item.AudioBitrateKbps, isStillImage: item.IsStillImage,
                    capabilities: _capabilities, sourceInfo: item.SourceInfo, loudnormStats: loudnormStats,
                    concurrentWorkers: Math.Max(1, _activeBatchMaxWorkers));
            }
            catch (ArgumentException ex)
            {
                item.Error = ex.Message;
                return (-1, string.Join(Environment.NewLine, probeLines));
            }

            var displayCmd = CommandBuilder.FormatCommandLine(args, item.InputPath, targetOutputPath);
            if (streamToUiLog)
            {
                UpdateCommandPreview(displayCmd);
            }
            lock (item.ExecutionLock)
            {
                item.CurrentPass = 1;
                item.TotalPasses = 1;
            }
            var exitCode = await RunFfmpegForItemAsync(item, args, displayCmd, streamToUiLog).ConfigureAwait(true);
            var probeHeader = string.Join(Environment.NewLine, probeLines);
            if (streamToUiLog && !string.IsNullOrEmpty(probeHeader) && !txtLog.IsDisposed)
            {
                txtLog.Text = probeHeader + Environment.NewLine + Environment.NewLine + txtLog.Text;
            }
            return (exitCode, probeHeader);
        }

        private async Task<(int ExitCode, string LoudnormNote)> RunTwoPassAsync(
            ConversionSettings settings,
            QueueItem item,
            bool streamToUiLog,
            string targetOutputPath,
            LoudnormStats loudnormStats,
            Task<(LoudnormStats Stats, string LogLine)> loudnormTask = null)
        {
            var passLogDir = Path.Combine(Path.GetTempPath(), "aliha_2pass_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(passLogDir);
            var passLogPrefix = Path.Combine(passLogDir, "passlog");
            string loudnormNote = null;
            try
            {
                var activeWorkerCount = Math.Max(1, _activeBatchMaxWorkers);
                List<string> pass1Args;
                try
                {
                    pass1Args = CommandBuilder.BuildArguments(
                        settings, item.InputPath, targetOutputPath,
                        item.TotalSeconds, item.AudioBitrateKbps, pass: 1, passLogFile: passLogPrefix,
                        capabilities: _capabilities, sourceInfo: item.SourceInfo,
                        concurrentWorkers: activeWorkerCount);
                }
                catch (ArgumentException ex)
                {
                    lock (item.ExecutionLock) item.ErrorTail.Clear();
                    item.Error = ex.Message;
                    return (-1, null);
                }

                var pass1Cmd = CommandBuilder.FormatCommandLine(pass1Args, item.InputPath, null);
                if (streamToUiLog)
                {
                    UpdateCommandPreview(pass1Cmd);
                }
                lock (item.ExecutionLock)
                {
                    item.CurrentPass = 1;
                    item.TotalPasses = 2;
                }
                var code1 = await RunFfmpegForItemAsync(item, pass1Args, pass1Cmd, streamToUiLog).ConfigureAwait(true);
                if (loudnormTask != null)
                {
                    var (measuredStats, measuredNote) = await loudnormTask.ConfigureAwait(true);
                    loudnormStats = measuredStats ?? loudnormStats;
                    loudnormNote = measuredNote;
                    if (!string.IsNullOrEmpty(loudnormNote) && streamToUiLog && !txtLog.IsDisposed)
                    {
                        txtLog.AppendText(loudnormNote + Environment.NewLine);
                    }
                }
                if (code1 != 0 || canceled)
                {
                    return (code1, loudnormNote);
                }

                List<string> pass2Args;
                try
                {
                    pass2Args = CommandBuilder.BuildArguments(
                        settings, item.InputPath, targetOutputPath,
                        item.TotalSeconds, item.AudioBitrateKbps, pass: 2, passLogFile: passLogPrefix,
                        capabilities: _capabilities, sourceInfo: item.SourceInfo, loudnormStats: loudnormStats,
                        concurrentWorkers: activeWorkerCount);
                }
                catch (ArgumentException ex)
                {
                    lock (item.ExecutionLock) item.ErrorTail.Clear();
                    item.Error = ex.Message;
                    return (-1, loudnormNote);
                }

                var pass2Cmd = CommandBuilder.FormatCommandLine(pass2Args, item.InputPath, targetOutputPath);
                if (streamToUiLog)
                {
                    UpdateCommandPreview(pass2Cmd);
                }
                lock (item.ExecutionLock)
                {
                    item.CurrentPass = 2;
                    item.TotalPasses = 2;
                }
                var code2 = await RunFfmpegForItemAsync(item, pass2Args, pass2Cmd, streamToUiLog, appendItemErrorLog: true).ConfigureAwait(true);
                return (code2, loudnormNote);
            }
            finally
            {
                if (loudnormTask != null && !loudnormTask.IsCompleted)
                {
                    try { await loudnormTask.ConfigureAwait(false); } catch { }
                }
                try { Directory.Delete(passLogDir, true); } catch { }
            }
        }

        private List<QueueItem> CollectItemsToConvert()
        {
            var pending = _queue.Where(x => x.Status == QueueStatus.Pending).ToList();
            if (pending.Count == 0 && !string.IsNullOrEmpty(txtFilePath.Text) && File.Exists(txtFilePath.Text))
            {
                var failedOrCanceled = _queue.Count(x => x.Status == QueueStatus.Failed || x.Status == QueueStatus.Canceled);
                var selectedFullPath = Path.GetFullPath(txtFilePath.Text);
                var alreadyInQueue = _queue.Any(x =>
                    string.Equals(Path.GetFullPath(x.InputPath), selectedFullPath, StringComparison.OrdinalIgnoreCase));

                if (alreadyInQueue && failedOrCanceled > 0)
                {
                    MessageBox.Show(
                        $"No pending files in the queue ({failedOrCanceled} failed/canceled).\n\nClick 'Retry Failed' to re-run them, or add new files.",
                        "Nothing pending", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return null;
                }

                if (alreadyInQueue && _queue.Count >= 1)
                {
                    MessageBox.Show(
                        "All queued files are already converted. Clear the queue or select a new file to convert again.",
                        "Queue finished", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return null;
                }

                // Single-file flow: queue the selected file so progress stays visible.
                AddToQueue(txtFilePath.Text);
                pending = _queue.Where(x => x.Status == QueueStatus.Pending).ToList();
            }

            if (pending.Count == 0)
            {
                MessageBox.Show("Add media files to the queue (or select one) before converting.",
                    "Nothing to convert", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }

            return pending;
        }

        /// <summary>
        /// Asks once before overwriting existing files in "Keep name only" mode.
        /// ("Append _conv" mode already assigns unique non-colliding filenames.)
        /// </summary>
        private bool ConfirmOverwrites(List<QueueItem> items, ConversionSettings settings)
        {
            var confirmItems = new List<QueueItem>();
            var extraExisting = new List<string>();
            foreach (var item in items)
            {
                var effectiveExtra = item.OverrideSettings?.ExtraArgs ?? settings?.ExtraArgs;
                var skipByNoOverwrite = false;
                if (!string.IsNullOrWhiteSpace(effectiveExtra))
                {
                    try
                    {
                        var tokens = FfmpegArgValidator.TokenizeExtraArgs(effectiveExtra);
                        var lastOverwriteFlag = tokens.LastOrDefault(t =>
                            string.Equals(t, "-n", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(t, "-y", StringComparison.OrdinalIgnoreCase));
                        if (string.Equals(lastOverwriteFlag, "-n", StringComparison.OrdinalIgnoreCase))
                        {
                            skipByNoOverwrite = true;
                        }
                        else
                        {
                            foreach (var pos in CompatibilityChecker.FindUnexpectedPositionalTokens(tokens))
                            {
                                try
                                {
                                    var full = Path.GetFullPath(pos);
                                    if (File.Exists(full))
                                    {
                                        extraExisting.Add(full);
                                    }
                                }
                                catch
                                {
                                }
                            }
                        }
                    }
                    catch
                    {
                    }
                }
                if (!skipByNoOverwrite)
                {
                    confirmItems.Add(item);
                }
            }

            if (confirmItems.Count == 0)
            {
                return true;
            }

            var existing = confirmItems.Select(x => x.OutputPath)
                .Concat(extraExisting)
                .Where(File.Exists)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (existing.Count == 0)
            {
                return true;
            }
            var names = string.Join("\n", existing.Take(10).Select(x => "- " + x)) +
                (existing.Count > 10 ? $"\n...and {existing.Count - 10} more" : string.Empty);
            return MessageBox.Show(
                $"{existing.Count} output file(s) already exist and will be OVERWRITTEN:\n\n{names}\n\nContinue?",
                "Overwrite?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        private async Task<int> RunFfmpegForItemAsync(
            QueueItem item,
            IList<string> args,
            string displayCommand,
            bool streamToUiLog,
            bool appendItemErrorLog = false)
        {
            if (canceled)
            {
                return -1;
            }

            lock (item.ExecutionLock)
            {
                if (!appendItemErrorLog)
                {
                    item.ErrorTail.Clear();
                }
                else if (item.ErrorTail.Length > 0)
                {
                    item.ErrorTail.AppendLine();
                    item.ErrorTail.AppendLine(CultureInfo.InvariantCulture, $"--- Pass {item.CurrentPass} ---");
                }
                item.LastOutputSeconds = 0;
                item.LastSpeed = 0;
                item.LastProgressUiUpdate = DateTime.MinValue;
                item.LastCommandDisplay = displayCommand;
            }

            _lastRunArgs = displayCommand;
            if (streamToUiLog)
            {
                if (!appendItemErrorLog)
                {
                    lock (_uiLogLock)
                    {
                        _uiLogBuffer.Clear();
                        _renderedLogLength = 0;
                    }
                    if (_activeBatchTotalItems <= 1)
                    {
                        progressBar1.Value = 0;
                    }
                    if (!txtLog.IsDisposed)
                    {
                        // Keep _renderedLogLength at 0 so the first stderr flush replaces this placeholder cleanly.
                        txtLog.Text = "Running ffmpeg..." + Environment.NewLine;
                    }
                }
                else
                {
                    lock (_uiLogLock)
                    {
                        if (_uiLogBuffer.Length > 0)
                        {
                            _uiLogBuffer.AppendLine();
                        }
                    }
                }
            }

            var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stdoutDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stderrDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stopSignal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var startInfo = new ProcessStartInfo
            {
                FileName = _ffmpegPath,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true
            };

            // Pass structured argv elements directly (no command-line re-splitting).
            // Honor explicit -n/-y from ExtraArgs; otherwise pass -y to avoid interactive stalls.
            var hasOverwriteFlag = false;
            foreach (var arg in args)
            {
                if (string.Equals(arg, "-y", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "-n", StringComparison.OrdinalIgnoreCase))
                {
                    hasOverwriteFlag = true;
                }
                startInfo.ArgumentList.Add(arg);
            }
            if (!hasOverwriteFlag)
            {
                startInfo.ArgumentList.Add("-y");
            }
            startInfo.ArgumentList.Add("-progress");
            startInfo.ArgumentList.Add("pipe:1");
            startInfo.ArgumentList.Add("-nostats");

            var proc = new Process
            {
                StartInfo = startInfo,
                EnableRaisingEvents = true
            };

            proc.OutputDataReceived += (_, ea) =>
            {
                if (ea.Data == null) { stdoutDone.TrySetResult(true); }
                else { OnItemProgressDataReceived(item, ea.Data); }
            };
            proc.ErrorDataReceived += (_, ea) =>
            {
                if (ea.Data == null) { stderrDone.TrySetResult(true); }
                else { OnItemLogDataReceived(item, ea.Data, streamToUiLog); }
            };
            proc.Exited += (_, _) =>
            {
                int exitCode;
                try { exitCode = proc.ExitCode; }
                catch { exitCode = -1; }
                completion.TrySetResult(exitCode);
            };

            item.RegisterActiveProcess(proc, stopSignal);

            try
            {
                proc.Start();
            }
            catch (Exception ex)
            {
                item.UnregisterActiveProcess(proc, stopSignal);
                try { proc.Dispose(); } catch { }
                item.Error = "Failed to start ffmpeg: " + ex.Message;
                return -1;
            }

            ProcessRunner.ApplyExecutionScheduling(proc, ProcessRunner.BackgroundModeDefault);

            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            if (canceled)
            {
                stopSignal.TrySetResult(true);
            }

            var first = await Task.WhenAny(completion.Task, stopSignal.Task).ConfigureAwait(true);
            if (first == stopSignal.Task && !completion.Task.IsCompleted)
            {
                try
                {
                    proc.StandardInput.WriteLine("q");
                    proc.StandardInput.Flush();
                }
                catch
                {
                }

                if (await Task.WhenAny(completion.Task, Task.Delay(5000)).ConfigureAwait(true) != completion.Task)
                {
                    try { proc.Kill(true); } catch { }
                    await Task.WhenAny(completion.Task, Task.Delay(3000)).ConfigureAwait(true);
                }
            }

            // Drain async stdout/stderr pipes before disposing so fast-fail error logs are complete.
            var drainTask = Task.WhenAll(stdoutDone.Task, stderrDone.Task);
            if (await Task.WhenAny(drainTask, Task.Delay(2000)).ConfigureAwait(true) != drainTask)
            {
                try { proc.CancelOutputRead(); } catch { }
                try { proc.CancelErrorRead(); } catch { }
            }

            var exit = completion.Task.IsCompleted ? await completion.Task.ConfigureAwait(true) : -1;
            item.UnregisterActiveProcess(proc, stopSignal);
            try { proc.Dispose(); } catch { }
            if (streamToUiLog)
            {
                UpdateLogUi();
            }
            return exit;
        }

        private async Task<int> RunRigayaForItemAsync(QueueItem item, RigayaBackendPlan plan, bool streamToUiLog)
        {
            if (plan == null || !plan.CanUse || string.IsNullOrEmpty(plan.ExecutablePath))
            {
                return -1;
            }

            lock (item.ExecutionLock)
            {
                item.LastOutputSeconds = 0;
                item.LastSpeed = 0;
                item.LastProgressUiUpdate = DateTime.MinValue;
                item.LastCommandDisplay = plan.DisplayCommand;
            }

            _lastRunArgs = plan.DisplayCommand;
            var displayName = NativeGpuBackend.GetDisplayName(plan.Vendor!.Value);
            if (streamToUiLog)
            {
                lock (_uiLogLock)
                {
                    _uiLogBuffer.Clear();
                    _renderedLogLength = 0;
                }
                if (_activeBatchTotalItems <= 1)
                {
                    progressBar1.Value = 0;
                }
                if (!txtLog.IsDisposed)
                {
                    txtLog.Text = $"Running {displayName}..." + Environment.NewLine;
                }
            }

            var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stdoutDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stderrDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stopSignal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var startInfo = new ProcessStartInfo
            {
                FileName = plan.ExecutablePath,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true
            };

            foreach (var arg in plan.Arguments)
            {
                startInfo.ArgumentList.Add(arg);
            }

            var proc = new Process
            {
                StartInfo = startInfo,
                EnableRaisingEvents = true
            };

            void HandleOutputLine(string line)
            {
                var parsed = NativeGpuBackend.ParseRigayaProgressLine(line, item.TotalSeconds);
                if (parsed.Updated)
                {
                    ApplyParsedProgress(item, parsed);
                }
                OnItemLogDataReceived(item, line, streamToUiLog);
            }

            proc.OutputDataReceived += (_, ea) =>
            {
                if (ea.Data == null) { stdoutDone.TrySetResult(true); }
                else { HandleOutputLine(ea.Data); }
            };
            proc.ErrorDataReceived += (_, ea) =>
            {
                if (ea.Data == null) { stderrDone.TrySetResult(true); }
                else { HandleOutputLine(ea.Data); }
            };
            proc.Exited += (_, _) =>
            {
                int exitCode;
                try { exitCode = proc.ExitCode; }
                catch { exitCode = -1; }
                completion.TrySetResult(exitCode);
            };

            item.RegisterActiveProcess(proc, stopSignal);

            try
            {
                proc.Start();
            }
            catch (Exception ex)
            {
                item.UnregisterActiveProcess(proc, stopSignal);
                try { proc.Dispose(); } catch { }
                item.Error = $"Failed to start {displayName}: {ex.Message}";
                return -1;
            }

            ProcessRunner.ApplyExecutionScheduling(proc, ProcessRunner.BackgroundModeDefault);
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            if (canceled)
            {
                stopSignal.TrySetResult(true);
            }

            var first = await Task.WhenAny(completion.Task, stopSignal.Task).ConfigureAwait(true);
            if (first == stopSignal.Task && !completion.Task.IsCompleted)
            {
                try { proc.StandardInput.Close(); } catch { }
                if (await Task.WhenAny(completion.Task, Task.Delay(500)).ConfigureAwait(true) != completion.Task)
                {
                    try { proc.Kill(true); } catch { }
                    await Task.WhenAny(completion.Task, Task.Delay(3000)).ConfigureAwait(true);
                }
            }

            var drainTask = Task.WhenAll(stdoutDone.Task, stderrDone.Task);
            if (await Task.WhenAny(drainTask, Task.Delay(2000)).ConfigureAwait(true) != drainTask)
            {
                try { proc.CancelOutputRead(); } catch { }
                try { proc.CancelErrorRead(); } catch { }
            }

            var exit = completion.Task.IsCompleted ? await completion.Task.ConfigureAwait(true) : -1;
            item.UnregisterActiveProcess(proc, stopSignal);
            try { proc.Dispose(); } catch { }
            if (streamToUiLog)
            {
                UpdateLogUi();
            }
            return exit;
        }

        private static ConversionSettings CloneWithCrf(ConversionSettings settings, int crf)
        {
            var copy = settings.Clone();
            copy.QualityMode = QualityMode.Crf;
            copy.Crf = crf;
            return copy;
        }

        private int ResolveChunkWorkerCount(int segmentCount)
        {
            var selected = cmbWorkerConcurrency?.SelectedItem as string;
            if (!string.IsNullOrEmpty(selected) &&
                int.TryParse(selected, NumberStyles.Integer, CultureInfo.InvariantCulture, out var explicitWorkers) &&
                explicitWorkers >= 1 && explicitWorkers <= 4)
            {
                return Math.Min(explicitWorkers, Math.Max(1, segmentCount));
            }

            var auto = Math.Clamp(Environment.ProcessorCount / 4, 2, 4);
            return Math.Min(auto, Math.Max(1, segmentCount));
        }

        private async Task<(int? ExitCode, string Header)> TryRunChunkedEncodeAsync(
            ConversionSettings itemSettings,
            QueueItem item,
            bool isSingleItemRun,
            string targetOutputPath)
        {
            var logToUi = isSingleItemRun || _activeBatchMaxWorkers <= 1;
            if (!CommandBuilder.CanUseChunkedEncoding(itemSettings, item.SourceInfo, out var preflightReason))
            {
                var skipMsg = $"[Chunked] Skipped ({preflightReason}); using standard single-process encode.";
                if (logToUi && !txtLog.IsDisposed)
                {
                    txtLog.AppendText(skipMsg + Environment.NewLine);
                }
                else
                {
                    AppendWorkerBatchLog(skipMsg);
                }
                return (null, skipMsg);
            }

            string workDir = null;
            var useDirectSeek = false;
            List<string> srcSegments = null;
            List<ChunkTimeSpan> chunkSpans = null;
            HashSet<int> completedIndices = null;
            var resumedCheckpoint = false;
            var settingsFingerprint = QueueRecoveryManifest.ComputeChunkSettingsFingerprint(itemSettings);

            if (!string.IsNullOrEmpty(item.ChunkWorkDir) &&
                QueueRecoveryManifest.IsSafeChunkWorkDir(item.ChunkWorkDir) &&
                Directory.Exists(item.ChunkWorkDir) &&
                string.Equals(item.ChunkSettingsFingerprint, settingsFingerprint, StringComparison.Ordinal))
            {
                if (item.UseDirectSeekChunks &&
                    QueueRecoveryManifest.IsValidChunkSpans(item.ChunkSpans))
                {
                    workDir = item.ChunkWorkDir;
                    useDirectSeek = true;
                    chunkSpans = new List<ChunkTimeSpan>(item.ChunkSpans);
                    completedIndices = new HashSet<int>();
                    if (item.CompletedSegmentIndices != null)
                    {
                        foreach (var idx in item.CompletedSegmentIndices)
                        {
                            if (idx >= 0 && idx < chunkSpans.Count)
                            {
                                var encPath = Path.Combine(workDir, $"enc_{idx:D4}.mkv");
                                if (File.Exists(encPath) && TryGetFileSize(encPath) > 0)
                                {
                                    completedIndices.Add(idx);
                                }
                            }
                        }
                    }
                    resumedCheckpoint = true;
                }
                else if (item.SegmentFiles != null &&
                         item.SegmentFiles.Count >= 2 &&
                         item.SegmentFiles.All(seg => QueueRecoveryManifest.IsSafeSegmentFile(item.ChunkWorkDir, seg) && File.Exists(seg)))
                {
                    workDir = item.ChunkWorkDir;
                    srcSegments = new List<string>(item.SegmentFiles);
                    completedIndices = new HashSet<int>();
                    if (item.CompletedSegmentIndices != null)
                    {
                        foreach (var idx in item.CompletedSegmentIndices)
                        {
                            if (idx >= 0 && idx < srcSegments.Count)
                            {
                                var encPath = Path.Combine(workDir, $"enc_{idx:D4}.mkv");
                                if (File.Exists(encPath) && TryGetFileSize(encPath) > 0)
                                {
                                    completedIndices.Add(idx);
                                }
                            }
                        }
                    }
                    resumedCheckpoint = true;
                }
            }

            if (!resumedCheckpoint && !string.IsNullOrEmpty(item.ChunkWorkDir))
            {
                // Invalidate mismatched or broken checkpoint so stale chunks are never mixed.
                TryDeleteSafeChunkDir(item.ChunkWorkDir);
                item.ClearChunkState();
            }

            if (!resumedCheckpoint)
            {
                IReadOnlyList<double> keyframes;
                try
                {
                    keyframes = await MediaInfoReader
                        .GetKeyframeTimestampsAsync(_ffprobePath, item.InputPath, _convertCts.Token)
                        .ConfigureAwait(true);
                }
                catch (OperationCanceledException)
                {
                    return (-1, null);
                }
                if (canceled || IsDisposed || Disposing)
                {
                    return (-1, null);
                }

                if (!CommandBuilder.CanUseChunkedEncoding(itemSettings, item.SourceInfo, out var kfReason, keyframes.Count))
                {
                    var skipMsg = $"[Chunked] Skipped ({kfReason}); using standard single-process encode.";
                    if (logToUi && !txtLog.IsDisposed)
                    {
                        txtLog.AppendText(skipMsg + Environment.NewLine);
                    }
                    else
                    {
                        AppendWorkerBatchLog(skipMsg);
                    }
                    return (null, skipMsg);
                }

                var duration = item.SourceInfo.DurationSeconds.Value;
                var desiredChunks = Math.Clamp((int)Math.Round(duration / 20.0), 4, 12);
                IReadOnlyList<double> splitTimes = null;
                var usedSceneCuts = false;
                if (itemSettings.ChunkingMode == ChunkingMode.SceneCut ||
                    itemSettings.ChunkingMode == ChunkingMode.SceneCutTargetQuality)
                {
                    AppendWorkerBatchLog($"[Scene-Cut] Scanning visual scene changes for {Path.GetFileName(item.InputPath)}...");
                    var useVulkanScdet = _capabilities.SupportsScdetVulkan &&
                                         itemSettings.HardwarePipeline != HardwarePipelineMode.ForceCpu;
                    var sceneCuts = await MediaInfoReader
                        .DetectSceneCutsAsync(_ffmpegPath, item.InputPath, useVulkanScdet, threshold: 12.0, ct: _convertCts.Token)
                        .ConfigureAwait(true);
                    if (canceled || IsDisposed || Disposing)
                    {
                        return (-1, null);
                    }
                    if (sceneCuts.Count > 0)
                    {
                        var aligned = CommandBuilder.AlignSceneCutsToKeyframes(sceneCuts, keyframes, duration);
                        if (aligned.Count > 0)
                        {
                            splitTimes = aligned;
                            usedSceneCuts = true;
                        }
                    }
                }
                if (splitTimes == null || splitTimes.Count == 0)
                {
                    splitTimes = CommandBuilder.SelectChunkSplitTimes(keyframes, duration, desiredChunks);
                }
                if (splitTimes.Count == 0)
                {
                    var skipMsg = "[Chunked] No interior keyframe split points found; using standard single-process encode.";
                    return (null, skipMsg);
                }

                workDir = Path.Combine(Path.GetTempPath(), "aliha_chunks_" + Guid.NewGuid().ToString("N"));
                useDirectSeek = CommandBuilder.SupportsDirectSeekChunking(item.InputPath, item.SourceInfo);
                if (useDirectSeek)
                {
                    var builtSpans = CommandBuilder.BuildChunkSpans(splitTimes, duration);
                    if (builtSpans.Count < 2)
                    {
                        var skipMsg = "[Chunked] Not enough keyframe spans found; using standard single-process encode.";
                        return (null, skipMsg);
                    }

                    try
                    {
                        Directory.CreateDirectory(workDir);
                    }
                    catch (Exception ex)
                    {
                        item.Error = "Chunk workspace creation failed: " + ex.Message;
                        return (-1, null);
                    }

                    chunkSpans = new List<ChunkTimeSpan>(builtSpans);
                    completedIndices = new HashSet<int>();
                    lock (item.ExecutionLock)
                    {
                        item.ChunkWorkDir = workDir;
                        item.ChunkSettingsFingerprint = settingsFingerprint;
                        item.UseDirectSeekChunks = true;
                        item.ChunkSpans = chunkSpans;
                        item.SegmentFiles = null;
                        item.PerSceneCrf = null;
                        item.CompletedSegmentIndices = completedIndices;
                        item.CompletedChunkCount = 0;
                        item.TotalChunkCount = chunkSpans.Count;
                    }
                    RefreshQueueRow(item, itemSettings);
                    SaveQueueState();
                    if (usedSceneCuts)
                    {
                        AppendWorkerBatchLog($"[Scene-Cut] Aligned {chunkSpans.Count} scene-cut chunks to keyframes.");
                    }
                }
                else
                {
                    ProcessRunner.CaptureResult splitRes;
                    try
                    {
                        Directory.CreateDirectory(workDir);
                        var segPattern = Path.Combine(workDir, "src_%04d.mkv");
                        var splitArgs = CommandBuilder.BuildChunkSplitArguments(item.InputPath, segPattern, splitTimes);
                        splitRes = await ProcessRunner.CaptureAsync(_ffmpegPath, splitArgs, 180000, _convertCts.Token).ConfigureAwait(true);
                    }
                    catch (OperationCanceledException)
                    {
                        TryDeleteSafeChunkDir(workDir);
                        return (-1, null);
                    }
                    catch (Exception ex)
                    {
                        TryDeleteSafeChunkDir(workDir);
                        item.Error = "Chunk split failed: " + ex.Message;
                        return (-1, null);
                    }
                    if (canceled || IsDisposed || Disposing)
                    {
                        TryDeleteSafeChunkDir(workDir);
                        return (-1, null);
                    }

                    var generated = Directory.Exists(workDir)
                        ? Directory.GetFiles(workDir, "src_*.mkv").OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList()
                        : new List<string>();
                    if (splitRes == null || splitRes.ExitCode != 0 || generated.Count < 2)
                    {
                        TryDeleteSafeChunkDir(workDir);
                        var skipMsg = "[Chunked] Lossless segment split unsuitable for this source; using standard single-process encode.";
                        return (null, skipMsg);
                    }

                    srcSegments = generated;
                    completedIndices = new HashSet<int>();
                    lock (item.ExecutionLock)
                    {
                        item.ChunkWorkDir = workDir;
                        item.ChunkSettingsFingerprint = settingsFingerprint;
                        item.UseDirectSeekChunks = false;
                        item.ChunkSpans = null;
                        item.SegmentFiles = srcSegments;
                        item.CompletedSegmentIndices = completedIndices;
                        item.CompletedChunkCount = 0;
                        item.TotalChunkCount = srcSegments.Count;
                    }
                    RefreshQueueRow(item, itemSettings);
                    SaveQueueState();
                }
            }
            else
            {
                var resumedCount = useDirectSeek ? chunkSpans.Count : srcSegments.Count;
                lock (item.ExecutionLock)
                {
                    item.CompletedSegmentIndices = completedIndices;
                    item.CompletedChunkCount = completedIndices.Count;
                    item.TotalChunkCount = resumedCount;
                }
                RefreshQueueRow(item, itemSettings);
            }

            var totalSegments = useDirectSeek ? chunkSpans.Count : srcSegments.Count;

            if (itemSettings.ChunkingMode == ChunkingMode.SceneCutTargetQuality &&
                !CommandBuilder.IgnoresQualitySettings(itemSettings.VideoCodec))
            {
                if (useDirectSeek)
                {
                    var probedAny = false;
                    for (var i = 0; i < chunkSpans.Count; i++)
                    {
                        var sp = chunkSpans[i];
                        if (sp.SelectedCrf.HasValue || completedIndices.Contains(i))
                        {
                            continue;
                        }
                        var sceneCrf = await QualityOptimizer.FindOptimalSceneCrfAsync(
                            _ffmpegPath,
                            itemSettings,
                            item.InputPath,
                            item.SourceInfo,
                            sp.StartSeconds,
                            sp.DurationSeconds,
                            _capabilities,
                            _convertCts.Token).ConfigureAwait(true);
                        if (canceled || IsDisposed || Disposing)
                        {
                            return (-1, null);
                        }
                        sp.SelectedCrf = sceneCrf;
                        probedAny = true;
                    }
                    if (probedAny)
                    {
                        SaveQueueState();
                    }
                    var crfSummary = string.Join(", ", chunkSpans.Select(sp =>
                        sp.SelectedCrf?.ToString(CultureInfo.InvariantCulture) ?? "base"));
                    AppendWorkerBatchLog($"[Scene-Cut] Per-scene target-quality CRFs: [{crfSummary}]");
                }
                else
                {
                    item.PerSceneCrf ??= new Dictionary<int, int>();
                    var segDurEst = (item.TotalSeconds ?? item.SourceInfo?.DurationSeconds ?? 0) / Math.Max(1, srcSegments.Count);
                    var probedAny = false;
                    for (var i = 0; i < srcSegments.Count; i++)
                    {
                        if (item.PerSceneCrf.ContainsKey(i) || completedIndices.Contains(i))
                        {
                            continue;
                        }
                        double? actualSegDur = null;
                        if (!string.IsNullOrEmpty(_ffprobePath))
                        {
                            var segInfo = await MediaInfoReader.GetMediaInfoAsync(
                                _ffprobePath, srcSegments[i], _convertCts.Token).ConfigureAwait(true);
                            actualSegDur = segInfo?.DurationSeconds;
                        }
                        var effectiveSegDur = actualSegDur.HasValue && actualSegDur.Value > 0
                            ? actualSegDur.Value
                            : Math.Max(2.0, segDurEst);
                        var sceneCrf = await QualityOptimizer.FindOptimalSceneCrfAsync(
                            _ffmpegPath,
                            itemSettings,
                            srcSegments[i],
                            item.SourceInfo,
                            0.0,
                            effectiveSegDur,
                            _capabilities,
                            _convertCts.Token).ConfigureAwait(true);
                        if (canceled || IsDisposed || Disposing)
                        {
                            return (-1, null);
                        }
                        item.PerSceneCrf[i] = sceneCrf;
                        probedAny = true;
                    }
                    if (probedAny)
                    {
                        SaveQueueState();
                    }
                }
            }

            var chunkWorkers = _activeBatchMaxWorkers > 1
                ? 1
                : ResolveChunkWorkerCount(totalSegments);
            var effectiveConcurrentWorkers = Math.Max(1, _activeBatchMaxWorkers * chunkWorkers);
            var startNote = resumedCheckpoint
                ? $"[Chunked] Resuming {Path.GetFileName(item.InputPath)}: {completedIndices.Count}/{totalSegments} chunks already encoded ({chunkWorkers} workers, {(useDirectSeek ? "direct-seek" : "segment")})."
                : useDirectSeek
                    ? $"[Chunked] Direct-seek LPT split {Path.GetFileName(item.InputPath)} into {totalSegments} keyframe-aligned chunks with zero temp source copies ({chunkWorkers} parallel workers)."
                    : $"[Chunked] Split {Path.GetFileName(item.InputPath)} into {totalSegments} keyframe-aligned chunks ({chunkWorkers} parallel workers).";
            AppendWorkerBatchLog(startNote);

            var totalDur = item.TotalSeconds ?? item.SourceInfo?.DurationSeconds ?? 0;
            lock (item.ExecutionLock)
            {
                item.CurrentPass = 1;
                item.TotalPasses = 1;
                if (totalDur > 0 && totalSegments > 0)
                {
                    item.LastOutputSeconds = totalDur * completedIndices.Count / totalSegments;
                }
            }
            UpdateProgressUi();

            var encodedPaths = new string[totalSegments];
            for (var i = 0; i < totalSegments; i++)
            {
                encodedPaths[i] = Path.Combine(workDir, $"enc_{i:D4}.mkv");
            }

            var preCompleted = new HashSet<int>(completedIndices);

            // LPT dispatch: run longest spans (or largest segment files) first to avoid tail straggler stalls.
            var dispatchIndices = useDirectSeek
                ? CommandBuilder.OrderChunksLongestFirst(chunkSpans).Select(sp => sp.Index).ToList()
                : Enumerable.Range(0, srcSegments.Count)
                    .OrderByDescending(i => TryGetFileSize(srcSegments[i]))
                    .ThenBy(i => i)
                    .ToList();

            // Pre-build and validate every segment command before launching concurrent chunk tasks.
            var dispatchJobs = new List<(int SegIndex, string SegOut, List<string> EncArgs)>(dispatchIndices.Count);
            foreach (var idx in dispatchIndices)
            {
                if (preCompleted.Contains(idx))
                {
                    continue;
                }

                var segIndex = idx;
                var segOut = encodedPaths[segIndex];
                List<string> encArgs;
                try
                {
                    if (useDirectSeek)
                    {
                        var span = chunkSpans[segIndex];
                        var spanSettings = span.SelectedCrf.HasValue
                            ? CloneWithCrf(itemSettings, span.SelectedCrf.Value)
                            : itemSettings;
                        encArgs = CommandBuilder.BuildDirectSeekChunkEncodeArguments(
                            spanSettings,
                            item.InputPath,
                            segOut,
                            span.StartSeconds,
                            span.DurationSeconds,
                            concurrentWorkers: effectiveConcurrentWorkers,
                            capabilities: _capabilities,
                            sourceInfo: item.SourceInfo);
                    }
                    else
                    {
                        var segIn = srcSegments[segIndex];
                        var segSettings = item.PerSceneCrf != null && item.PerSceneCrf.TryGetValue(segIndex, out var segCrf)
                            ? CloneWithCrf(itemSettings, segCrf)
                            : itemSettings;
                        encArgs = CommandBuilder.BuildChunkEncodeArguments(
                            segSettings, segIn, segOut,
                            segmentDurationSeconds: totalDur > 0 ? totalDur / srcSegments.Count : (double?)null,
                            capabilities: _capabilities,
                            sourceInfo: item.SourceInfo,
                            concurrentWorkers: effectiveConcurrentWorkers);
                    }
                }
                catch (ArgumentException ex)
                {
                    item.Error = ex.Message;
                    return (-1, startNote);
                }

                dispatchJobs.Add((segIndex, segOut, encArgs));
            }

            var failedExit = 0;
            var failLock = new object();
            using var sem = new SemaphoreSlim(chunkWorkers, chunkWorkers);
            var chunkTasks = new List<Task>(dispatchJobs.Count);

            foreach (var job in dispatchJobs)
            {
                var segIndex = job.SegIndex;
                var segOut = job.SegOut;
                var encArgs = job.EncArgs;

                chunkTasks.Add(Task.Run(async () =>
                {
                    var acquired = false;
                    try
                    {
                        await sem.WaitAsync(_convertCts.Token).ConfigureAwait(false);
                        acquired = true;
                        if (canceled || Volatile.Read(ref failedExit) != 0)
                        {
                            return;
                        }

                        var code = await RunChunkSegmentFfmpegAsync(item, segIndex, encArgs).ConfigureAwait(false);
                        if (canceled)
                        {
                            return;
                        }

                        if (code != 0 || !File.Exists(segOut) || TryGetFileSize(segOut) <= 0)
                        {
                            lock (failLock)
                            {
                                if (failedExit == 0)
                                {
                                    failedExit = code != 0 ? code : -1;
                                }
                            }
                            return;
                        }

                        int completedNow;
                        lock (item.ExecutionLock)
                        {
                            completedIndices.Add(segIndex);
                            completedNow = completedIndices.Count;
                            item.CompletedChunkCount = completedNow;
                            if (totalDur > 0)
                            {
                                item.LastOutputSeconds = totalDur * completedNow / totalSegments;
                            }
                        }

                        InvokeAction(() =>
                        {
                            if (!IsDisposed && !Disposing)
                            {
                                RefreshQueueRow(item, itemSettings);
                                UpdateProgressUi();
                                SaveQueueState();
                            }
                        });
                    }
                    catch (OperationCanceledException)
                    {
                    }
                    finally
                    {
                        if (acquired)
                        {
                            sem.Release();
                        }
                    }
                }));
            }

            await Task.WhenAll(chunkTasks).ConfigureAwait(true);

            if (canceled || IsDisposed || Disposing)
            {
                SaveQueueState();
                return (-1, startNote);
            }

            if (failedExit != 0)
            {
                return (failedExit, startNote);
            }

            List<string> concatArgs;
            try
            {
                var concatListPath = Path.Combine(workDir, "concat.txt");
                File.WriteAllText(concatListPath, CommandBuilder.FormatConcatListContent(encodedPaths), new UTF8Encoding(false));
                concatArgs = CommandBuilder.BuildChunkConcatArguments(
                    itemSettings, concatListPath, item.InputPath, targetOutputPath,
                    totalDurationSeconds: item.TotalSeconds ?? item.SourceInfo?.DurationSeconds);
            }
            catch (Exception ex)
            {
                item.Error = "Chunk concat setup failed: " + ex.Message;
                return (-1, startNote);
            }
            var concatCmd = CommandBuilder.FormatCommandLine(concatArgs, item.InputPath, targetOutputPath);
            if (logToUi)
            {
                UpdateCommandPreview(concatCmd);
            }

            var concatExit = await RunFfmpegForItemAsync(item, concatArgs, concatCmd, streamToUiLog: logToUi, appendItemErrorLog: true).ConfigureAwait(true);
            if (!canceled && concatExit == 0)
            {
                TryDeleteSafeChunkDir(workDir);
                lock (item.ExecutionLock)
                {
                    item.ClearChunkState();
                }
            }

            return (concatExit, startNote);
        }

        private async Task<int> RunChunkSegmentFfmpegAsync(QueueItem item, int segIndex, IList<string> args)
        {
            if (canceled)
            {
                return -1;
            }

            var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stderrDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stopSignal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var startInfo = new ProcessStartInfo
            {
                FileName = _ffmpegPath,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardInput = true
            };

            var hasOverwrite = false;
            foreach (var arg in args)
            {
                if (string.Equals(arg, "-y", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "-n", StringComparison.OrdinalIgnoreCase))
                {
                    hasOverwrite = true;
                }
                startInfo.ArgumentList.Add(arg);
            }
            if (!hasOverwrite)
            {
                startInfo.ArgumentList.Add("-y");
            }
            startInfo.ArgumentList.Add("-nostats");

            var proc = new Process
            {
                StartInfo = startInfo,
                EnableRaisingEvents = true
            };

            var errBuf = new StringBuilder();
            proc.ErrorDataReceived += (_, ea) =>
            {
                if (ea.Data == null)
                {
                    stderrDone.TrySetResult(true);
                }
                else
                {
                    lock (errBuf)
                    {
                        errBuf.AppendLine(ea.Data);
                        if (errBuf.Length > 8000)
                        {
                            errBuf.Remove(0, errBuf.Length - 4000);
                        }
                    }
                }
            };
            proc.Exited += (_, _) =>
            {
                int exitCode;
                try { exitCode = proc.ExitCode; }
                catch { exitCode = -1; }
                completion.TrySetResult(exitCode);
            };

            item.RegisterActiveProcess(proc, stopSignal);
            try
            {
                proc.Start();
            }
            catch (Exception ex)
            {
                item.UnregisterActiveProcess(proc, stopSignal);
                try { proc.Dispose(); } catch { }
                lock (item.ExecutionLock)
                {
                    item.ErrorTail.AppendLine(CultureInfo.InvariantCulture, $"[Chunk {segIndex}] Failed to start ffmpeg: {ex.Message}");
                }
                return -1;
            }

            ProcessRunner.ApplyExecutionScheduling(proc, ProcessRunner.BackgroundModeDefault);
            proc.BeginErrorReadLine();

            if (canceled)
            {
                stopSignal.TrySetResult(true);
            }

            var first = await Task.WhenAny(completion.Task, stopSignal.Task).ConfigureAwait(false);
            if (first == stopSignal.Task && !completion.Task.IsCompleted)
            {
                try
                {
                    proc.StandardInput.WriteLine("q");
                    proc.StandardInput.Flush();
                }
                catch
                {
                }
                if (await Task.WhenAny(completion.Task, Task.Delay(4000)).ConfigureAwait(false) != completion.Task)
                {
                    try { proc.Kill(true); } catch { }
                    await Task.WhenAny(completion.Task, Task.Delay(2500)).ConfigureAwait(false);
                }
            }

            if (await Task.WhenAny(stderrDone.Task, Task.Delay(1500)).ConfigureAwait(false) != stderrDone.Task)
            {
                try { proc.CancelErrorRead(); } catch { }
            }

            var exit = completion.Task.IsCompleted ? await completion.Task.ConfigureAwait(false) : -1;
            item.UnregisterActiveProcess(proc, stopSignal);
            try { proc.Dispose(); } catch { }

            if (exit != 0)
            {
                string errText;
                lock (errBuf) { errText = errBuf.ToString().Trim(); }
                if (!string.IsNullOrEmpty(errText))
                {
                    lock (item.ExecutionLock)
                    {
                        item.ErrorTail.AppendLine(CultureInfo.InvariantCulture, $"--- Chunk {segIndex} (exit {exit}) ---");
                        item.ErrorTail.AppendLine(errText);
                    }
                }
            }
            return exit;
        }

        private void RequestStop(bool waitForExitSync = false)
        {
            canceled = true;
            try { _convertCts?.Cancel(); } catch { }

            List<QueueItem> activeSnapshot;
            lock (_workersLock)
            {
                activeSnapshot = _activeWorkers.ToList();
            }

            foreach (var worker in activeSnapshot)
            {
                worker.SignalStopAll();
            }

            if (!waitForExitSync && !IsDisposed && !Disposing && btnConvert.IsHandleCreated)
            {
                btnConvert.Enabled = false;
                btnConvert.Text = "Stopping...";
            }

            ProcessRunner.KillActiveCaptureProcesses();

            if (!waitForExitSync)
            {
                return;
            }

            foreach (var worker in activeSnapshot)
            {
                foreach (var proc in worker.SnapshotActiveProcesses())
                {
                    try
                    {
                        if (proc.HasExited)
                        {
                            continue;
                        }
                        var exeName = Path.GetFileName(proc.StartInfo?.FileName ?? string.Empty);
                        var isRigaya = exeName.StartsWith("NVEncC", StringComparison.OrdinalIgnoreCase) ||
                                       exeName.StartsWith("QSVEncC", StringComparison.OrdinalIgnoreCase) ||
                                       exeName.StartsWith("VCEEncC", StringComparison.OrdinalIgnoreCase);
                        try
                        {
                            if (isRigaya)
                            {
                                proc.StandardInput.Close();
                            }
                            else
                            {
                                proc.StandardInput.WriteLine("q");
                                proc.StandardInput.Flush();
                            }
                        }
                        catch
                        {
                        }
                        if (!proc.WaitForExit(isRigaya ? 300 : 1500))
                        {
                            try { proc.Kill(true); } catch { }
                            try { proc.WaitForExit(1500); } catch { }
                        }
                    }
                    catch
                    {
                    }
                }
            }
        }

        private void OnItemProgressDataReceived(QueueItem item, string data)
        {
            ApplyParsedProgress(item, ProgressParser.Parse(data));
        }

        private void ApplyParsedProgress(QueueItem item, ProgressLine parsed)
        {
            if (!parsed.Updated)
            {
                return;
            }

            var shouldUpdateUi = false;
            lock (item.ExecutionLock)
            {
                if (parsed.OutputSeconds.HasValue)
                {
                    item.LastOutputSeconds = parsed.OutputSeconds.Value;
                }

                if (parsed.Speed.HasValue)
                {
                    item.LastSpeed = parsed.Speed.Value;
                }
            }

            lock (_progressLock)
            {
                var now = DateTime.UtcNow;
                if ((now - _lastProgressUiUpdate).TotalMilliseconds >= 100)
                {
                    _lastProgressUiUpdate = now;
                    shouldUpdateUi = true;
                }
            }

            if (shouldUpdateUi)
            {
                InvokeAction(UpdateProgressUi);
            }
        }

        private void OnItemLogDataReceived(QueueItem item, string data, bool streamToUiLog)
        {
            if (string.IsNullOrEmpty(data))
            {
                return;
            }

            lock (item.ExecutionLock)
            {
                item.ErrorTail.AppendLine(data);
                if (item.ErrorTail.Length > 64000)
                {
                    item.ErrorTail.Remove(0, item.ErrorTail.Length - 32000);
                }
            }

            if (!streamToUiLog)
            {
                return;
            }

            var shouldUpdateUi = false;
            lock (_uiLogLock)
            {
                _uiLogBuffer.AppendLine(data);
                if (_uiLogBuffer.Length > 64000)
                {
                    _uiLogBuffer.Remove(0, _uiLogBuffer.Length - 32000);
                    _renderedLogLength = -1;
                }

                var now = DateTime.UtcNow;
                if ((now - _lastLogUiUpdate).TotalMilliseconds >= 200)
                {
                    _lastLogUiUpdate = now;
                    shouldUpdateUi = true;
                }
            }

            if (shouldUpdateUi)
            {
                InvokeAction(UpdateLogUi);
            }
        }

        private void UpdateLogUi()
        {
            if (txtLog.IsDisposed)
            {
                return;
            }

            string append = null;
            string full = null;
            int newRenderedLength;
            lock (_uiLogLock)
            {
                var len = _uiLogBuffer.Length;
                if (len == 0)
                {
                    newRenderedLength = 0;
                }
                else if (_renderedLogLength >= 0 && len >= _renderedLogLength && txtLog.TextLength > 0 && _renderedLogLength > 0)
                {
                    if (len == _renderedLogLength)
                    {
                        return;
                    }
                    append = _uiLogBuffer.ToString(_renderedLogLength, len - _renderedLogLength);
                    newRenderedLength = len;
                }
                else
                {
                    full = _uiLogBuffer.ToString();
                    newRenderedLength = len;
                }
                _renderedLogLength = newRenderedLength;
            }

            if (append != null)
            {
                var wasAtEnd = txtLog.SelectionStart >= Math.Max(0, txtLog.TextLength - 2);
                txtLog.AppendText(append);
                if (wasAtEnd)
                {
                    txtLog.SelectionStart = txtLog.TextLength;
                    txtLog.ScrollToCaret();
                }
            }
            else if (!string.IsNullOrEmpty(full))
            {
                txtLog.Text = full;
                txtLog.SelectionStart = txtLog.TextLength;
                txtLog.ScrollToCaret();
            }
            else if (!converting)
            {
                txtLog.Text = "No ffmpeg output recorded for the last run.";
            }
        }

        private void UpdateProgressUi()
        {
            if (!converting || IsDisposed || Disposing)
            {
                return;
            }

            List<QueueItem> activeSnapshot;
            ConversionSettings singleSettings = null;
            lock (_workersLock)
            {
                activeSnapshot = _activeWorkers.ToList();
                if (activeSnapshot.Count == 1)
                {
                    _activeItemSettings.TryGetValue(activeSnapshot[0], out singleSettings);
                }
            }

            if (activeSnapshot.Count == 0)
            {
                return;
            }

            if (_activeBatchTotalItems <= 1)
            {
                var w = activeSnapshot[0];
                double outSec, speed;
                int currentPass, totalPasses;
                lock (w.ExecutionLock)
                {
                    outSec = w.LastOutputSeconds;
                    speed = w.LastSpeed;
                    currentPass = w.CurrentPass;
                    totalPasses = w.TotalPasses;
                }

                var effectiveTotal = CommandBuilder.GetEffectiveDurationSeconds(singleSettings, w.TotalSeconds ?? _totalDurationSeconds) ?? 0;
                var passPrefix = totalPasses > 1 ? $"Pass {currentPass}/{totalPasses}  |  " : string.Empty;

                var timeText = TimeParser.FormatDuration(outSec);
                if (effectiveTotal > 0)
                {
                    var totalText = TimeParser.FormatDuration(effectiveTotal);
                    var percent = Math.Min(100.0, 100.0 * outSec / effectiveTotal);
                    progressBar1.Value = (int)Math.Min(100, Math.Max(0, Math.Round(percent)));
                    var etaText = speed > 0.01
                        ? TimeParser.FormatDuration((effectiveTotal - outSec) / speed)
                        : "--:--:--";
                    lblProgress.Text =
                        $"{passPrefix}{percent:0}%  ({timeText} / {totalText})   speed: {speed:0.0#}x   ETA: {etaText}";
                }
                else
                {
                    lblProgress.Text = $"{passPrefix}time= {timeText}" + (speed > 0 ? $"   speed: {speed:0.0#}x" : string.Empty);
                }
                return;
            }

            double activeFractionSum = 0;
            var activeLabels = new List<string>(3);
            foreach (var w in activeSnapshot)
            {
                ConversionSettings wSettings;
                lock (_workersLock)
                {
                    _activeItemSettings.TryGetValue(w, out wSettings);
                }

                double outSec, speed;
                lock (w.ExecutionLock)
                {
                    outSec = w.LastOutputSeconds;
                    speed = w.LastSpeed;
                }

                var effTotal = CommandBuilder.GetEffectiveDurationSeconds(wSettings, w.TotalSeconds) ?? 0;
                var frac = effTotal > 0 ? Math.Clamp(outSec / effTotal, 0.0, 0.99) : 0.15;
                activeFractionSum += frac;

                if (activeLabels.Count < 3)
                {
                    var name = Path.GetFileName(w.InputPath) ?? "file";
                    if (name.Length > 20)
                    {
                        name = name.Substring(0, 17) + "...";
                    }
                    var pctText = effTotal > 0
                        ? string.Create(CultureInfo.InvariantCulture, $"{Math.Round(frac * 100.0):0}%")
                        : TimeParser.FormatDuration(outSec);
                    var spdText = speed > 0 ? string.Create(CultureInfo.InvariantCulture, $" {speed:0.0#}x") : string.Empty;
                    activeLabels.Add($"{name} {pctText}{spdText}");
                }
            }

            var totalBatch = Math.Max(1, _activeBatchTotalItems);
            var overallFrac = Math.Clamp((_activeBatchFinishedCount + activeFractionSum) / totalBatch, 0.0, 0.99);
            var overallPct = (int)Math.Round(overallFrac * 100.0);
            progressBar1.Value = Math.Clamp(overallPct, 0, 100);
            lblProgress.Text =
                $"Workers {activeSnapshot.Count}/{_activeBatchMaxWorkers} | {_activeBatchFinishedCount}/{totalBatch} done ({overallPct}%): {string.Join(", ", activeLabels)}";
        }

        private void WriteLogFile(QueueItem item, int exitCode, string extraHeader = null)
        {
            try
            {
                var logDir = Path.Combine(PresetsDir, "logs");
                Directory.CreateDirectory(logDir);
                var stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
                var safeName = string.Join("_",
                    Path.GetFileNameWithoutExtension(item.InputPath).Split(Path.GetInvalidFileNameChars())).Trim();
                if (string.IsNullOrEmpty(safeName))
                {
                    safeName = "media";
                }
                else if (safeName.Length > 80)
                {
                    safeName = safeName.Substring(0, 80);
                }

                string tail;
                string cmd;
                lock (item.ExecutionLock)
                {
                    tail = item.ErrorTail.ToString();
                    cmd = item.LastCommandDisplay;
                }

                var sb = new StringBuilder();
                sb.AppendLine("Input:    " + item.InputPath);
                sb.AppendLine("Output:   " + item.OutputPath);
                var rawCmd = cmd ?? _lastRunArgs;
                var renderedCmd = string.IsNullOrEmpty(rawCmd)
                    ? "<see Command & Log tab>"
                    : FormatRunnableCommand(rawCmd);
                sb.AppendLine("Command:  " + renderedCmd);
                sb.AppendLine("ExitCode: " + exitCode);
                if (!string.IsNullOrEmpty(item.ResultSummary))
                {
                    sb.AppendLine("Size:     " + item.ResultSummary);
                }
                sb.AppendLine("Finished: " + DateTime.Now);
                sb.AppendLine();
                if (!string.IsNullOrEmpty(extraHeader))
                {
                    sb.AppendLine(extraHeader);
                    sb.AppendLine();
                }
                sb.AppendLine(tail);

                lock (_logFileLock)
                {
                    var logPath = Path.Combine(logDir, $"{stamp}_{safeName}.log");
                    var suffix = 1;
                    while (File.Exists(logPath))
                    {
                        logPath = Path.Combine(logDir, $"{stamp}_{safeName}_{suffix}.log");
                        suffix++;
                    }

                    File.WriteAllText(logPath, sb.ToString());
                    _lastLogFile = logPath;

                    // Keep newest 100 logs to prevent unbounded disk buildup.
                    var oldLogs = Directory.GetFiles(logDir, "*.log")
                        .OrderByDescending(File.GetLastWriteTimeUtc)
                        .Skip(100);
                    foreach (var oldLog in oldLogs)
                    {
                        try { File.Delete(oldLog); } catch { }
                    }
                }
            }
            catch
            {
                // logging must never break conversions
            }
        }

        private static string FormatRunnableCommand(string rawCommand)
        {
            if (string.IsNullOrWhiteSpace(rawCommand))
            {
                return string.Empty;
            }
            var trimmed = rawCommand.TrimStart();
            if (trimmed.StartsWith("\"", StringComparison.Ordinal))
            {
                return trimmed;
            }
            var firstSpace = trimmed.IndexOf(' ');
            var firstToken = firstSpace > 0 ? trimmed.Substring(0, firstSpace) : trimmed;
            return firstToken.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? trimmed
                : "ffmpeg " + trimmed;
        }

        private void btnCopyCommand_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(txtCommandLine.Text))
            {
                return;
            }
            try
            {
                Clipboard.SetText(FormatRunnableCommand(txtCommandLine.Text));
                lblProgress.Text = "Command copied to clipboard.";
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                lblProgress.Text = "Could not access the clipboard - try again.";
            }
        }

        private void btnOpenLastLog_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(_lastLogFile) && File.Exists(_lastLogFile))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(_lastLogFile) { UseShellExecute = true });
                }
                catch
                {
                }
            }
            else
            {
                MessageBox.Show("No log file written yet. Logs are saved after each conversion job.",
                    "Log", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void btnRetryFailed_Click(object sender, EventArgs e)
        {
            if (converting)
            {
                return;
            }

            var reset = 0;
            var estimateSettings = GetEstimateSettings();
            foreach (var item in _queue
                         .Where(x => x.Status == QueueStatus.Failed || x.Status == QueueStatus.Canceled)
                         .ToList())
            {
                item.Error = null;
                item.OutputSizeBytes = null;
                item.ResultSummary = null;
                item.Status = QueueStatus.Pending;
                RefreshQueueRow(item, estimateSettings);
                reset++;
            }

            if (reset > 0)
            {
                SaveQueueState();
                lblProgress.Text = $"{reset} item(s) reset to Pending - press Convert.";
            }
        }

        private void btnOpenOutput_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(_lastOutputPath) && File.Exists(_lastOutputPath))
            {
                try
                {
                    var explorerExe = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                    // Explorer's custom parser expects /select,"<path>" (not "/select,<path>").
                    Process.Start(new ProcessStartInfo(explorerExe, "/select,\"" + _lastOutputPath + "\"")
                    {
                        UseShellExecute = false
                    });
                }
                catch { }
            }
            else if (!string.IsNullOrEmpty(txtDestFolder.Text) && Directory.Exists(txtDestFolder.Text))
            {
                AppUpdater.OpenFolder(txtDestFolder.Text);
            }
            else
            {
                MessageBox.Show("Nothing converted yet. The output folder opens after a successful conversion.",
                    "Open Output", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private class UiSettings
        {
            public string DestFolder { get; set; }
            public bool ShutdownWhenDone { get; set; }
            public bool NotifyWhenDone { get; set; }
            public string UpdateRepository { get; set; }
            public bool? PreventUpscale { get; set; }
            public string WorkerConcurrency { get; set; }
            public string HardwarePipeline { get; set; }
            public string HdrMode { get; set; }
            public bool? KeepOriginalIfLarger { get; set; }
            public bool? ChunkedParallel { get; set; }
            public string ChunkingMode { get; set; }
            public bool? BackgroundMode { get; set; }
            public string GpuQuality { get; set; }
            public bool? GpuSplitEncode { get; set; }
            public bool? GpuDeinterlace { get; set; }
            public bool? PerceptualHevc { get; set; }
            public bool? Av1FastDecode { get; set; }
            public string Mp4FastStart { get; set; }
            public string PerceptualMetric { get; set; }
            public string TurboGpuBackend { get; set; }
            public bool? UseMultiGpuVendorFeature { get; set; }
            public string NvEncCPath { get; set; }
            public string QsvEncCPath { get; set; }
            public string VceEncCPath { get; set; }
            public string LastRepairTier { get; set; }
            public string LastRepairContainer { get; set; }
            public string LastRepairReferencePath { get; set; }
        }

        private void LoadUiSettings()
        {
            var path = Path.Combine(PresetsDir, "settings.json");
            try
            {
                if (!File.Exists(path))
                {
                    return;
                }

                var s = JsonSerializer.Deserialize<UiSettings>(File.ReadAllText(path), JsonReadOptions);
                if (s == null)
                {
                    return;
                }

                txtDestFolder.Text = s.DestFolder ?? string.Empty;
                chkShutdown.Checked = s.ShutdownWhenDone;
                chkNotify.Checked = s.NotifyWhenDone;
                if (s.PreventUpscale.HasValue)
                {
                    _applyingPreset = true;
                    try { chkPreventUpscale.Checked = s.PreventUpscale.Value; }
                    finally { _applyingPreset = false; }
                }
                if (!string.IsNullOrWhiteSpace(s.WorkerConcurrency))
                {
                    var wIdx = cmbWorkerConcurrency.FindStringExact(s.WorkerConcurrency.Trim());
                    cmbWorkerConcurrency.SelectedIndex = wIdx >= 0 ? wIdx : 0;
                }
                if (!string.IsNullOrWhiteSpace(s.HardwarePipeline))
                {
                    cmbHwPipeline.SelectedIndex = string.Equals(s.HardwarePipeline.Trim(), "ForceCpu", StringComparison.OrdinalIgnoreCase)
                        ? 1
                        : 0;
                }
                if (!string.IsNullOrWhiteSpace(s.HdrMode))
                {
                    _applyingPreset = true;
                    try
                    {
                        chkHdrToneMap.Checked = !string.Equals(s.HdrMode.Trim(), "DisableToneMapping", StringComparison.OrdinalIgnoreCase);
                    }
                    finally { _applyingPreset = false; }
                }
                if (s.KeepOriginalIfLarger.HasValue)
                {
                    _applyingPreset = true;
                    try { chkKeepOriginalIfLarger.Checked = s.KeepOriginalIfLarger.Value; }
                    finally { _applyingPreset = false; }
                }
                if (!string.IsNullOrWhiteSpace(s.ChunkingMode) || s.ChunkedParallel.HasValue)
                {
                    _applyingPreset = true;
                    try { cmbChunkingMode.SelectedIndex = ParseChunkingModeIndex(s.ChunkingMode, s.ChunkedParallel); }
                    finally { _applyingPreset = false; }
                }
                if (s.BackgroundMode.HasValue)
                {
                    _applyingPreset = true;
                    try { chkBackgroundMode.Checked = s.BackgroundMode.Value; }
                    finally { _applyingPreset = false; }
                }
                if (!string.IsNullOrWhiteSpace(s.GpuQuality))
                {
                    _applyingPreset = true;
                    try { cmbGpuQuality.SelectedIndex = ParseGpuQualityIndex(s.GpuQuality); }
                    finally { _applyingPreset = false; }
                }
                if (s.GpuSplitEncode.HasValue)
                {
                    _applyingPreset = true;
                    try { chkGpuSplitEncode.Checked = s.GpuSplitEncode.Value; }
                    finally { _applyingPreset = false; }
                }
                if (s.GpuDeinterlace.HasValue)
                {
                    _applyingPreset = true;
                    try { chkGpuDeinterlace.Checked = s.GpuDeinterlace.Value; }
                    finally { _applyingPreset = false; }
                }
                if (s.PerceptualHevc.HasValue)
                {
                    _applyingPreset = true;
                    try { chkPerceptualHevc.Checked = s.PerceptualHevc.Value; }
                    finally { _applyingPreset = false; }
                }
                if (s.Av1FastDecode.HasValue)
                {
                    _applyingPreset = true;
                    try { chkAv1FastDecode.Checked = s.Av1FastDecode.Value; }
                    finally { _applyingPreset = false; }
                }
                if (!string.IsNullOrWhiteSpace(s.Mp4FastStart))
                {
                    _applyingPreset = true;
                    try { cmbMp4FastStart.SelectedIndex = ParseMp4FastStartIndex(s.Mp4FastStart); }
                    finally { _applyingPreset = false; }
                }
                if (!string.IsNullOrWhiteSpace(s.PerceptualMetric))
                {
                    _applyingPreset = true;
                    try { cmbPerceptualMetric.SelectedIndex = ParsePerceptualMetricIndex(s.PerceptualMetric); }
                    finally { _applyingPreset = false; }
                }
                if (!string.IsNullOrWhiteSpace(s.TurboGpuBackend))
                {
                    _applyingPreset = true;
                    try { cmbTurboGpuBackend.SelectedIndex = ParseTurboGpuBackendIndex(s.TurboGpuBackend); }
                    finally { _applyingPreset = false; }
                }
                if (s.UseMultiGpuVendorFeature.HasValue)
                {
                    _applyingPreset = true;
                    try { chkMultiGpuVendor.Checked = s.UseMultiGpuVendorFeature.Value; }
                    finally { _applyingPreset = false; }
                }
                _nvEncCPath = NativeGpuBackend.IsSafeConfiguredExecutablePath(s.NvEncCPath)
                    ? Path.GetFullPath(s.NvEncCPath.Trim())
                    : null;
                _qsvEncCPath = NativeGpuBackend.IsSafeConfiguredExecutablePath(s.QsvEncCPath)
                    ? Path.GetFullPath(s.QsvEncCPath.Trim())
                    : null;
                _vceEncCPath = NativeGpuBackend.IsSafeConfiguredExecutablePath(s.VceEncCPath)
                    ? Path.GetFullPath(s.VceEncCPath.Trim())
                    : null;
                _lastRepairTier = s.LastRepairTier;
                _lastRepairContainer = s.LastRepairContainer;
                var refCandidate = s.LastRepairReferencePath?.Trim();
                if (!string.IsNullOrWhiteSpace(refCandidate) &&
                    refCandidate.IndexOf('\0') < 0 &&
                    Path.IsPathFullyQualified(refCandidate))
                {
                    try
                    {
                        _lastRepairReferencePath = Path.GetFullPath(refCandidate);
                    }
                    catch
                    {
                        _lastRepairReferencePath = null;
                    }
                }
                else
                {
                    _lastRepairReferencePath = null;
                }

                var repo = s.UpdateRepository?.Trim();
                if (!string.IsNullOrEmpty(repo) &&
                    !string.Equals(repo, "AliHamidi/AliHaFFMPEG", StringComparison.OrdinalIgnoreCase) &&
                    UpdateChecker.IsValidRepository(repo))
                {
                    _updateRepository = repo;
                }
            }
            catch
            {
                _settingsCorrupt = true;
                try
                {
                    var backup = path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
                    File.Copy(path, backup, overwrite: true);
                    _settingsCorruptBackupPath = backup;
                }
                catch
                {
                }
            }
        }

        private void SaveUiSettings()
        {
            if (!_uiSettingsLoaded)
            {
                return;
            }
            if (_settingsCorrupt)
            {
                _settingsCorrupt = false;
            }
            try
            {
                var repo = string.Equals(UpdateRepository, UpdateChecker.DefaultRepository, StringComparison.OrdinalIgnoreCase)
                    ? null
                    : UpdateRepository;
                var s = new UiSettings
                {
                    DestFolder = txtDestFolder.Text,
                    ShutdownWhenDone = chkShutdown.Checked,
                    NotifyWhenDone = chkNotify.Checked,
                    UpdateRepository = repo,
                    PreventUpscale = chkPreventUpscale.Checked,
                    WorkerConcurrency = cmbWorkerConcurrency.SelectedItem as string ?? "Auto",
                    HardwarePipeline = cmbHwPipeline.SelectedIndex == 1 ? "ForceCpu" : "Auto",
                    HdrMode = chkHdrToneMap.Checked ? "Auto" : "DisableToneMapping",
                    KeepOriginalIfLarger = chkKeepOriginalIfLarger.Checked,
                    ChunkedParallel = cmbChunkingMode.SelectedIndex > 0,
                    ChunkingMode = cmbChunkingMode.SelectedIndex switch
                    {
                        1 => "FastKeyframe",
                        2 => "SceneCut",
                        3 => "SceneCutTargetQuality",
                        _ => "Off"
                    },
                    BackgroundMode = chkBackgroundMode.Checked,
                    GpuQuality = cmbGpuQuality.SelectedIndex switch
                    {
                        1 => "UltraHighQuality",
                        2 => "UltraHighQualityTemporal",
                        _ => "Standard"
                    },
                    GpuSplitEncode = chkGpuSplitEncode.Checked,
                    GpuDeinterlace = chkGpuDeinterlace.Checked,
                    PerceptualHevc = chkPerceptualHevc.Checked,
                    Av1FastDecode = chkAv1FastDecode.Checked,
                    Mp4FastStart = cmbMp4FastStart.SelectedIndex switch
                    {
                        1 => "PreReservedFastStart",
                        2 => "Fragmented",
                        3 => "LocalStandard",
                        _ => "WebFastStart"
                    },
                    PerceptualMetric = cmbPerceptualMetric.SelectedIndex switch
                    {
                        1 => "Xpsnr",
                        2 => "Vmaf",
                        3 => "Ssim",
                        _ => "Auto"
                    },
                    TurboGpuBackend = cmbTurboGpuBackend.SelectedIndex == 1 ? "AutoWhenInstalled" : "Off",
                    UseMultiGpuVendorFeature = chkMultiGpuVendor.Checked,
                    NvEncCPath = _nvEncCPath,
                    QsvEncCPath = _qsvEncCPath,
                    VceEncCPath = _vceEncCPath,
                    LastRepairTier = _lastRepairTier,
                    LastRepairContainer = _lastRepairContainer,
                    LastRepairReferencePath = _lastRepairReferencePath
                };
                AppUpdater.WriteFileAtomically(Path.Combine(PresetsDir, "settings.json"), JsonSerializer.Serialize(s, JsonWriteOptions));
            }
            catch
            {
                // settings are optional
            }
        }

        #endregion

        #region Persistent Queue State & Recovery

        private void SaveQueueState()
        {
            if (!_uiSettingsLoaded || _suppressQueueStateSave || IsDisposed || Disposing)
            {
                return;
            }

            try
            {
                var manifest = new QueueRecoveryManifest
                {
                    Version = QueueRecoveryManifest.CurrentVersion,
                    UpdatedUtc = DateTime.UtcNow
                };

                var formChunkMode = cmbChunkingMode?.SelectedIndex switch
                {
                    1 => "FastKeyframe",
                    2 => "SceneCut",
                    3 => "SceneCutTargetQuality",
                    _ => "Off"
                };
                var chunkDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in _queue)
                {
                    if (string.IsNullOrWhiteSpace(item?.InputPath))
                    {
                        continue;
                    }

                    ChunkCheckpointState checkpoint = null;
                    lock (item.ExecutionLock)
                    {
                        if (!string.IsNullOrEmpty(item.ChunkWorkDir) &&
                            QueueRecoveryManifest.IsSafeChunkWorkDir(item.ChunkWorkDir))
                        {
                            chunkDirs.Add(Path.GetFullPath(item.ChunkWorkDir));
                            checkpoint = new ChunkCheckpointState
                            {
                                WorkDir = Path.GetFullPath(item.ChunkWorkDir),
                                SettingsFingerprint = item.ChunkSettingsFingerprint,
                                TotalSegments = item.TotalChunkCount,
                                UseDirectSeek = item.UseDirectSeekChunks,
                                ChunkingMode = item.OverrideSettings?.ChunkingMode.ToString() ?? formChunkMode,
                                CompletedSegmentIndices = item.CompletedSegmentIndices != null
                                    ? item.CompletedSegmentIndices.OrderBy(i => i).ToList()
                                    : new List<int>(),
                                SegmentFiles = item.SegmentFiles != null
                                    ? new List<string>(item.SegmentFiles)
                                    : new List<string>(),
                                ChunkSpans = item.ChunkSpans != null
                                    ? item.ChunkSpans.Select(sp => new ChunkTimeSpan
                                    {
                                        Index = sp.Index,
                                        StartSeconds = sp.StartSeconds,
                                        DurationSeconds = sp.DurationSeconds,
                                        SelectedCrf = sp.SelectedCrf
                                    }).ToList()
                                    : new List<ChunkTimeSpan>(),
                                PerSceneCrf = item.PerSceneCrf != null
                                    ? new Dictionary<int, int>(item.PerSceneCrf)
                                    : new Dictionary<int, int>()
                            };
                        }
                    }

                    manifest.Items.Add(new QueueRecoveryItem
                    {
                        InputPath = item.InputPath,
                        OutputPath = item.OutputPath,
                        Status = item.Status.ToString(),
                        OverrideLabel = item.OverrideLabel,
                        OverrideSummaryTooltip = item.OverrideSummaryTooltip,
                        OverrideSettings = item.OverrideSettings?.Clone(),
                        InputSizeBytes = item.InputSizeBytes,
                        OutputSizeBytes = item.OutputSizeBytes,
                        ResultSummary = item.ResultSummary,
                        Error = item.Error,
                        ChunkCheckpoint = checkpoint
                    });
                }

                manifest.ChunkTempDirs.AddRange(chunkDirs);

                if (manifest.HasUnfinishedWork())
                {
                    Directory.CreateDirectory(PresetsDir);
                    AppUpdater.WriteFileAtomically(QueueStatePath, manifest.Serialize());
                }
                else
                {
                    TryDeleteTempFile(QueueStatePath);
                    if (!converting)
                    {
                        foreach (var dir in chunkDirs)
                        {
                            TryDeleteSafeChunkDir(dir);
                        }
                        foreach (var q in _queue)
                        {
                            lock (q.ExecutionLock)
                            {
                                q.ClearChunkState();
                            }
                        }
                    }
                }
            }
            catch
            {
                // queue checkpointing is best-effort
            }
        }

        private QueueRecoveryManifest PrepareQueueRecoveryOnStartup()
        {
            try
            {
                if (!File.Exists(QueueStatePath))
                {
                    return null;
                }

                var raw = File.ReadAllText(QueueStatePath);
                var manifest = QueueRecoveryManifest.TryDeserialize(raw);
                if (manifest == null)
                {
                    TryDeleteTempFile(QueueStatePath);
                    return null;
                }

                if (!manifest.HasUnfinishedWork())
                {
                    TryDeleteTempFile(QueueStatePath);
                    foreach (var dir in manifest.GetAllSafeChunkDirs())
                    {
                        TryDeleteSafeChunkDir(dir);
                    }
                    return null;
                }

                if (string.Equals(Environment.GetEnvironmentVariable("ALIHA_SKIP_QUEUE_RESTORE"), "1", StringComparison.Ordinal))
                {
                    return null;
                }

                return manifest;
            }
            catch
            {
                return null;
            }
        }

        private void PromptQueueRecoveryOnStartup(QueueRecoveryManifest manifest)
        {
            try
            {
                if (manifest == null || IsDisposed || Disposing || _closingConfirmed)
                {
                    return;
                }

                var unfinished = manifest.CountUnfinishedItems();
                var answer = MessageBox.Show(
                    this,
                    $"Unfinished queue found ({unfinished} unfinished item(s) out of {manifest.Items.Count}).\n\nRestore previous queue and resume progress?\n\nClick Yes to Restore, or No to Discard and remove temporary chunk files.",
                    "Restore unfinished queue",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (answer == DialogResult.Yes)
                {
                    RestoreQueueFromManifest(manifest);
                }
                else
                {
                    TryDeleteTempFile(QueueStatePath);
                    foreach (var dir in manifest.GetAllSafeChunkDirs())
                    {
                        TryDeleteSafeChunkDir(dir);
                    }
                    lblProgress.Text = "Discarded previous queue.";
                }
            }
            finally
            {
                _suppressQueueStateSave = false;
                SaveQueueState();
            }
        }

        private void RestoreQueueFromManifest(QueueRecoveryManifest manifest)
        {
            var activeSettings = GetEstimateSettings();
            var existingPending = new HashSet<string>(
                _queue.Select(q => q.InputPath), StringComparer.OrdinalIgnoreCase);

            var restored = 0;
            string firstExistingPath = null;
            foreach (var entry in manifest.Items)
            {
                if (string.IsNullOrWhiteSpace(entry?.InputPath) || !existingPending.Add(entry.InputPath))
                {
                    continue;
                }

                var parsedStatus = Enum.TryParse<QueueStatus>(entry.Status, ignoreCase: true, out var st)
                    ? st
                    : QueueStatus.Pending;

                if (parsedStatus == QueueStatus.Converting ||
                    (parsedStatus == QueueStatus.Canceled &&
                     entry.ChunkCheckpoint != null &&
                     entry.ChunkCheckpoint.TotalSegments > 0))
                {
                    parsedStatus = QueueStatus.Pending;
                }

                var item = new QueueItem
                {
                    InputPath = entry.InputPath,
                    OutputPath = entry.OutputPath,
                    Status = parsedStatus,
                    OverrideSettings = entry.OverrideSettings?.Clone(),
                    OverrideLabel = entry.OverrideLabel,
                    OverrideSummaryTooltip = entry.OverrideSummaryTooltip,
                    InputSizeBytes = entry.InputSizeBytes,
                    OutputSizeBytes = entry.OutputSizeBytes,
                    ResultSummary = entry.ResultSummary,
                    Error = entry.Error
                };

                if (entry.ChunkCheckpoint != null &&
                    QueueRecoveryManifest.IsSafeChunkWorkDir(entry.ChunkCheckpoint.WorkDir) &&
                    Directory.Exists(entry.ChunkCheckpoint.WorkDir) &&
                    !string.IsNullOrWhiteSpace(entry.ChunkCheckpoint.SettingsFingerprint))
                {
                    if (entry.ChunkCheckpoint.UseDirectSeek &&
                        QueueRecoveryManifest.IsValidChunkSpans(entry.ChunkCheckpoint.ChunkSpans))
                    {
                        var validDone = new HashSet<int>();
                        if (entry.ChunkCheckpoint.CompletedSegmentIndices != null)
                        {
                            foreach (var idx in entry.ChunkCheckpoint.CompletedSegmentIndices)
                            {
                                if (idx >= 0 && idx < entry.ChunkCheckpoint.ChunkSpans.Count)
                                {
                                    var encFile = Path.Combine(entry.ChunkCheckpoint.WorkDir, $"enc_{idx:D4}.mkv");
                                    if (File.Exists(encFile) && TryGetFileSize(encFile) > 0)
                                    {
                                        validDone.Add(idx);
                                    }
                                }
                            }
                        }

                        item.ChunkWorkDir = entry.ChunkCheckpoint.WorkDir;
                        item.ChunkSettingsFingerprint = entry.ChunkCheckpoint.SettingsFingerprint;
                        item.UseDirectSeekChunks = true;
                        item.ChunkSpans = new List<ChunkTimeSpan>(entry.ChunkCheckpoint.ChunkSpans);
                        item.CompletedSegmentIndices = validDone;
                        item.CompletedChunkCount = validDone.Count;
                        item.TotalChunkCount = item.ChunkSpans.Count;
                    }
                    else if (entry.ChunkCheckpoint.SegmentFiles != null &&
                             entry.ChunkCheckpoint.SegmentFiles.Count >= 2 &&
                             entry.ChunkCheckpoint.SegmentFiles.All(seg =>
                                 QueueRecoveryManifest.IsSafeSegmentFile(entry.ChunkCheckpoint.WorkDir, seg) && File.Exists(seg)))
                    {
                        var validDone = new HashSet<int>();
                        if (entry.ChunkCheckpoint.CompletedSegmentIndices != null)
                        {
                            foreach (var idx in entry.ChunkCheckpoint.CompletedSegmentIndices)
                            {
                                if (idx >= 0 && idx < entry.ChunkCheckpoint.SegmentFiles.Count)
                                {
                                    var encFile = Path.Combine(entry.ChunkCheckpoint.WorkDir, $"enc_{idx:D4}.mkv");
                                    if (File.Exists(encFile) && TryGetFileSize(encFile) > 0)
                                    {
                                        validDone.Add(idx);
                                    }
                                }
                            }
                        }

                        item.ChunkWorkDir = entry.ChunkCheckpoint.WorkDir;
                        item.ChunkSettingsFingerprint = entry.ChunkCheckpoint.SettingsFingerprint;
                        item.UseDirectSeekChunks = false;
                        item.SegmentFiles = new List<string>(entry.ChunkCheckpoint.SegmentFiles);
                        item.PerSceneCrf = entry.ChunkCheckpoint.PerSceneCrf != null
                            ? new Dictionary<int, int>(entry.ChunkCheckpoint.PerSceneCrf)
                            : null;
                        item.CompletedSegmentIndices = validDone;
                        item.CompletedChunkCount = validDone.Count;
                        item.TotalChunkCount = item.SegmentFiles.Count;
                    }
                }

                if (item.Status == QueueStatus.Pending && !File.Exists(item.InputPath))
                {
                    item.Status = QueueStatus.Failed;
                    item.Error = "Source file missing";
                }
                else if (firstExistingPath == null && File.Exists(item.InputPath))
                {
                    firstExistingPath = item.InputPath;
                }

                _queue.Add(item);
                var lvi = new ListViewItem(Path.GetFileName(item.InputPath)) { Tag = item };
                lvi.SubItems.Add(FormatQueueSizeCell(item, item.OverrideSettings ?? activeSettings));
                lvi.SubItems.Add(string.Empty);
                lstQueue.Items.Add(lvi);
                RefreshQueueRow(item, activeSettings);
                restored++;

                if (item.Status == QueueStatus.Pending && !string.IsNullOrEmpty(_ffprobePath))
                {
                    _queueProbeBacklog.Enqueue(item);
                }
            }

            if (firstExistingPath != null && string.IsNullOrEmpty(txtFilePath.Text))
            {
                txtFilePath.Text = firstExistingPath;
            }

            UpdateQueueEmptyState();
            UpdateSmartActionStates();
            if (_queueProbeBacklog.Count > 0 && !_queueProbeRunning && !string.IsNullOrEmpty(_ffprobePath))
            {
                _ = RunQueueProbeLoopAsync();
            }
            lblProgress.Text = $"Restored {restored} item(s) from previous queue.";
        }

        private static void TryDeleteSafeChunkDir(string dirPath)
        {
            if (!QueueRecoveryManifest.IsSafeChunkWorkDir(dirPath))
            {
                return;
            }

            try
            {
                if (Directory.Exists(dirPath))
                {
                    Directory.Delete(dirPath, recursive: true);
                }
            }
            catch
            {
            }
        }

        #endregion

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (converting)
            {
                if (MessageBox.Show("We are converting. Do you want to stop the conversion and exit?",
                        "Confirm Exit", MessageBoxButtons.YesNo) == DialogResult.Yes)
                {
                    RequestStop(waitForExitSync: true);
                }
                else
                {
                    e.Cancel = true;
                    return;
                }
            }

            lock (_externalPathsLock)
            {
                _closingConfirmed = true;
            }
            SaveQueueState();
            SaveUiSettings();
            _mediaInfoTimer?.Stop();
            try { _formCts.Cancel(); } catch { }
            try { _mediaInfoCts?.Cancel(); } catch { }
            try { _encoderProbeCts?.Cancel(); } catch { }
            try { _convertCts?.Cancel(); } catch { }
        }

        private void InvokeAction(Action act)
        {
            if (IsDisposed || Disposing || !IsHandleCreated)
            {
                return;
            }

            if (this.InvokeRequired)
            {
                try
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        if (!IsDisposed && !Disposing)
                        {
                            act();
                        }
                    });
                }
                catch (ObjectDisposedException)
                {
                }
                catch (InvalidOperationException)
                {
                }
            }
            else
            {
                act();
            }
        }
    }

    public class CRFItem
    {
        public int Number { get; set; }
        public string Title { get; set; }
    }
}
