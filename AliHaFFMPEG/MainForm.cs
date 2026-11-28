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

        private List<CRFItem> _crfItems;
        private MyPreset _currentPreset;
        private Dictionary<string, MyPreset> savedPresets = new Dictionary<string, MyPreset>();
        private bool _rebindingPresets;
        private bool _suppressQuickPresetReset;
        private bool _applyingPreset;

        private string _ffmpegPath;
        private string _ffprobePath;
        private HashSet<string> _availableEncoders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private List<string> _workingHardwareEncoders = new List<string>();
        private string _pendingVideoCodec;
        private string _pendingAudioCodec;
        private string _updateRepository;
        private readonly CancellationTokenSource _formCts = new CancellationTokenSource();
        private CancellationTokenSource _encoderProbeCts;

        // conversion state
        private Process process;
        private TaskCompletionSource<bool> _runStopSignal;
        private bool canceled;
        private bool converting;
        private double? _totalDurationSeconds;
        private double? _sourceAudioBitrateKbps;
        private ConversionSettings _activeConversionSettings;
        private int _currentPass;
        private int _totalPasses;
        private double _lastOutputSeconds;
        private double _lastSpeed;
        private DateTime _lastLogUiUpdate = DateTime.MinValue;
        private DateTime _lastProgressUiUpdate = DateTime.MinValue;
        private readonly object _errorTailLock = new object();
        private readonly StringBuilder _errorTail = new StringBuilder();
        private readonly object _progressLock = new object();
        private readonly List<QueueItem> _queue = new List<QueueItem>();
        private string _lastRunArgs;
        private string _lastLogFile;
        private string _lastOutputPath;

        public MainForm()
        {
            InitializeComponent();
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            _currentPreset = new MyPreset();
            _crfItems = new List<CRFItem> { new CRFItem { Title = string.Empty, Number = -1 } };
            for (var i = 51; i >= 0; i--)
            {
                var title = i.ToString();
                switch (i)
                {
                    case 51: title += " (Worst Quality)"; break;
                    case 25: title += " (OK for most cases)"; break;
                    case 23: title += " (Default)"; break;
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

            cmbQuickPreset.Items.Add(string.Empty);
            foreach (var name in BuiltInPresets.All.Keys)
            {
                cmbQuickPreset.Items.Add(name);
            }
            cmbQuickPreset.SelectedIndex = 0;

            cmbQualityMode.SelectedIndex = 0;

            lblPresetInfo.Text = "Active preset: none - pick one from Quick Preset, or click Presets... to browse all " +
                                 BuiltInPresets.All.Count + " built-in presets.";
            LoadPresets();
            LoadUiSettings();
            cmbSavedPresets_SelectedIndexChanged(sender, e);
            UpdateControlStates();
            UpdateQueueEmptyState();
            lblProgress.Text = "Ready.";

            Icon = LoadAppIcon();

            _ = RefreshEncodersAsync();
            _ = CheckForUpdatesSilentlyAsync();
        }

        /// <summary>
        /// Loads the window icon from the embedded resource (works in single-file and
        /// published builds), falling back to a loose app.ico beside the exe.
        /// </summary>
        private static Icon LoadAppIcon()
        {
            return AppIcon.Get();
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
                _availableEncoders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                _workingHardwareEncoders = new List<string>();
                ApplyCodecAndContainerLists(_availableEncoders, _workingHardwareEncoders, detecting: false);
                return;
            }

            try
            {
                var available = await EncoderCatalog.DetectAvailableAsync(ffmpeg, ct).ConfigureAwait(true);
                if (ct.IsCancellationRequested || IsDisposed || Disposing)
                {
                    return;
                }

                _availableEncoders = available;
                ApplyCodecAndContainerLists(_availableEncoders, _workingHardwareEncoders, detecting: true);

                var workingHw = await EncoderCatalog
                    .ProbeWorkingHardwareEncodersAsync(ffmpeg, available, ct)
                    .ConfigureAwait(true);
                if (ct.IsCancellationRequested || IsDisposed || Disposing)
                {
                    return;
                }

                _workingHardwareEncoders = workingHw;
                ApplyCodecAndContainerLists(_availableEncoders, _workingHardwareEncoders, detecting: false);
                BuildParams();
            }
            catch (OperationCanceledException)
            {
            }
            catch
            {
                if (!IsDisposed && !Disposing)
                {
                    ApplyCodecAndContainerLists(_availableEncoders, _workingHardwareEncoders, detecting: false);
                }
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
                ? "Probing hardware encoders...   |   "
                : hwCount > 0
                    ? "Hardware encoders ready: " + string.Join(", ", hardware) + "   |   "
                    : "No usable hardware encoders detected (CPU encoding).   |   ";

            lblHwHint.Text = hwSummary +
                             EncoderCatalog.AvailableVideoEncoders(available).Count + " video / " +
                             EncoderCatalog.AvailableAudioEncoders(available).Count + " audio encoders, " +
                             ContainerCatalog.All.Length + " containers.";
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
            _ = RefreshEncodersAsync();
            BuildParams();
        }

        private string UpdateRepository =>
            UpdateChecker.IsValidRepository(_updateRepository)
                ? _updateRepository
                : UpdateChecker.DefaultRepository;

        private void ShowAboutDialog()
        {
            using (var about = new AboutForm(_ffmpegPath, AppContext.BaseDirectory, UpdateRepository, ReloadTools))
            {
                about.ShowDialog(this);
            }
        }

        private void btnAbout_Click(object sender, EventArgs e)
        {
            ShowAboutDialog();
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

                if (MessageBox.Show(
                        "A newer version is available: " + (info.ReleaseName ?? info.TagName) +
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

        private void LoadPresets()
        {
            try
            {
                if (File.Exists(PresetsPath))
                {
                    savedPresets =
                        JsonSerializer.Deserialize<Dictionary<string, MyPreset>>(File.ReadAllText(PresetsPath), JsonReadOptions) ??
                        new Dictionary<string, MyPreset>();
                }
                else if (File.Exists("presets.settings"))
                {
                    // migrate legacy presets stored next to the old working-directory file
                    savedPresets =
                        JsonSerializer.Deserialize<Dictionary<string, MyPreset>>(File.ReadAllText("presets.settings"), JsonReadOptions) ??
                        new Dictionary<string, MyPreset>();
                    SavePresets();
                }

                RebindPresets();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load presets: " + ex.Message, "Presets",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                savedPresets = new Dictionary<string, MyPreset>();
                RebindPresets();
            }
        }

        private void SavePresets()
        {
            try
            {
                WriteFileAtomically(PresetsPath, JsonSerializer.Serialize(savedPresets, JsonWriteOptions));
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save presets: " + ex.Message, "Presets",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static void WriteFileAtomically(string path, string content)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            var tmp = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(tmp, content);
                File.Move(tmp, path, overwrite: true);
                tmp = null;
            }
            finally
            {
                if (tmp != null)
                {
                    try { if (File.Exists(tmp)) { File.Delete(tmp); } } catch { }
                }
            }
        }

        private void RebindPresets(string selectName = null)
        {
            _rebindingPresets = true;
            try
            {
                cmbSavedPresets.DataSource = savedPresets.Select(x => x.Value).ToList();
                if (selectName != null)
                {
                    var items = cmbSavedPresets.Items.Cast<MyPreset>().ToList();
                    var idx = items.FindIndex(p => p.PresetName == selectName);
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
                    preset.QualityMode == "TargetSizeMb" ? 2 : 0;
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

        private void CapturePreset()
        {
            _currentPreset = new MyPreset();
            if (cmbCrf.SelectedItem is CRFItem crfItem && crfItem.Number != -1)
            {
                _currentPreset.CRF = crfItem.Number;
            }
            _currentPreset.VideoCodec = ComboValue(cmbVideoCodec);
            _currentPreset.AudioCodec = ComboValue(cmbAudioCodec);
            _currentPreset.Profile = ComboValue(cmbProfile);
            _currentPreset.Level = cmbProfile.SelectedIndex > 0 ? ComboValue(cmbLevel) : null;
            _currentPreset.Preset = ComboValue(cmbPreset);
            _currentPreset.Tune = ComboValue(cmbTune);
            _currentPreset.PixFormat = ComboValue(cmbPixFormat);
            _currentPreset.Format = cmbOutputFormat.SelectedItem as string;
            _currentPreset.Scale = ComboValue(cmbScale);
            _currentPreset.Fps = ComboValue(cmbFps);
            _currentPreset.AudioBitrate = ComboValue(cmbAudioBitrate);
            _currentPreset.Subs = ComboValue(cmbSubs);
            _currentPreset.QualityMode = cmbQualityMode.SelectedIndex == 1 ? "Bitrate" :
                cmbQualityMode.SelectedIndex == 2 ? "TargetSizeMb" : "Crf";
            _currentPreset.VideoBitrate = NullIfEmpty(txtVideoBitrate.Text.Trim());
            var targetSize = ParseNullableDouble(txtTargetSizeMB.Text);
            _currentPreset.TargetSizeMb = targetSize.HasValue
                ? targetSize.Value.ToString("0.#", CultureInfo.InvariantCulture)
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
                lblPresetInfo.Text = "Active preset: " + newName + " (saved)   ->   " +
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
            BuildParams();
        }

        private void cmbSavedPresets_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_rebindingPresets)
            {
                return;
            }

            if (cmbSavedPresets.SelectedItem is MyPreset myPreset)
            {
                // applying a saved preset invalidates the quick preset selection
                MarkQuickPresetDirty();
                ApplyPreset(myPreset);
                lblPresetInfo.Text = "Active preset: " + myPreset.PresetName + " (saved)   ->   " +
                                     BuiltInPresets.Describe(myPreset);
            }
        }

        private void cmbQuickPreset_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_rebindingPresets || _suppressQuickPresetReset || _applyingPreset)
            {
                return;
            }

            if (cmbQuickPreset.SelectedIndex > 0 && cmbQuickPreset.SelectedItem is string name &&
                BuiltInPresets.All.TryGetValue(name, out var preset))
            {
                ApplyPreset(preset);
                lblPresetInfo.Text = "Active preset: " + name + "   ->   " + BuiltInPresets.Describe(preset);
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

                // reflect the choice in the Quick Preset combo so it stays visible
                var index = cmbQuickPreset.Items.IndexOf(frm.SelectedPreset.PresetName);
                if (index >= 0)
                {
                    _suppressQuickPresetReset = true;
                    try
                    {
                        cmbQuickPreset.SelectedIndex = index;
                    }
                    finally
                    {
                        _suppressQuickPresetReset = false;
                    }
                }

                lblPresetInfo.Text = "Active preset: " + frm.SelectedPreset.PresetName + "   ->   " +
                                     BuiltInPresets.Describe(frm.SelectedPreset);
            }
        }

        #endregion

        #region Command building

        private void SettingChanged(object sender, EventArgs e)
        {
            if (!_applyingPreset)
            {
                if (ReferenceEquals(sender, cmbVideoCodec)) _pendingVideoCodec = null;
                if (ReferenceEquals(sender, cmbAudioCodec)) _pendingAudioCodec = null;
            }
            // a manual setting change invalidates the selected quick preset
            MarkQuickPresetDirty();
            BuildParams();
        }

        private void MarkQuickPresetDirty()
        {
            if (_applyingPreset || _rebindingPresets || _suppressQuickPresetReset)
            {
                return;
            }

            if (cmbQuickPreset.SelectedIndex > 0)
            {
                _suppressQuickPresetReset = true;
                try
                {
                    cmbQuickPreset.SelectedIndex = 0;
                }
                finally
                {
                    _suppressQuickPresetReset = false;
                }

                if (lblPresetInfo != null)
                {
                    lblPresetInfo.Text = "Active preset: custom settings (changed by hand).";
                }
            }
        }

        private void txtFilePath_TextChanged(object sender, EventArgs e)
        {
            UpdateMediaInfo(txtFilePath.Text);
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
                txtCommandLine.Text = string.Empty;
                UpdateInfoLabels(BuildSettingsLenient());
                lblWarnings.Visible = true;
                lblWarnings.Text = "Invalid setting: " + ex.Message;
                return;
            }
            UpdateInfoLabels(settings);

            if (!string.IsNullOrEmpty(txtFilePath.Text) && File.Exists(txtFilePath.Text))
            {
                txtCommandLine.Text = CommandBuilder.Build(settings, txtFilePath.Text,
                    ComputeOutputPath(txtFilePath.Text), _totalDurationSeconds, _sourceAudioBitrateKbps);
            }
            else
            {
                txtCommandLine.Text = CommandBuilder.Build(settings, null, null, _totalDurationSeconds, _sourceAudioBitrateKbps);
            }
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
                : (QualityMode)Math.Max(0, cmbQualityMode.SelectedIndex);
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
                VideoBitrate = ignoresQuality || qualityMode != QualityMode.Bitrate ? null : NullIfEmpty(txtVideoBitrate.Text.Trim()),
                TargetSizeMb = qualityMode == QualityMode.TargetSizeMb ? targetSize : null,
                AudioCodec = ComboValue(cmbAudioCodec),
                AudioBitrate = ComboValue(cmbAudioBitrate),
                Profile = ComboValue(cmbProfile),
                Level = cmbProfile.SelectedIndex > 0 ? ComboValue(cmbLevel) : null,
                EncoderPreset = ComboValue(cmbPreset),
                Tune = ComboValue(cmbTune),
                PixFormat = ComboValue(cmbPixFormat),
                ScaleHeight = ComboValue(cmbScale),
                Fps = ComboValue(cmbFps),
                Subtitles = ComboValue(cmbSubs),
                Format = format,
                TrimStartSeconds = trimStart,
                TrimEndSeconds = trimEnd,
                ExtraArgs = NullIfEmpty(txtExtraArgs.Text.Trim())
            };
        }

        private ConversionSettings BuildSettingsLenient()
        {
            // Best-effort snapshot for the info labels when validation fails.
            try { return BuildSettings(strict: false); } catch { return new ConversionSettings(); }
        }

        private void UpdateInfoLabels(ConversionSettings settings)
        {
            var container = ContainerCatalog.Find(settings.Format ?? "mkv");
            lblCodecInfo.Text = "Video: " + EncoderCatalog.Describe(settings.VideoCodec) +
                                "     Audio: " + EncoderCatalog.Describe(settings.AudioCodec) +
                                (container != null ? "     Container: " + container.Label : string.Empty);

            var warnings = CompatibilityChecker.Validate(settings, settings.Format);
            lblWarnings.Visible = warnings.Count > 0;
            lblWarnings.Text = warnings.Count > 0 ? "Warning: " + string.Join("   ", warnings) : string.Empty;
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

        private string ComputeOutputPath(string inputPath, HashSet<string> reservedPaths = null)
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
            var format = cmbOutputFormat.SelectedItem as string ?? "mkv";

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
            cmbPreset.Enabled = reEncodingVideo && CommandBuilder.SupportsEncoderPreset(videoCodec);
            cmbTune.Enabled = reEncodingVideo && CommandBuilder.SupportsTune(videoCodec);
            cmbPixFormat.Enabled = reEncodingVideo;
            txtVideoBitrate.Enabled = reEncodingVideo && qualityMode == 1 && !isLosslessOrProfile;
            txtTargetSizeMB.Enabled = reEncodingVideo && qualityMode == 2 && !isLosslessOrProfile;
            cmbScale.Enabled = !isAudioOnly && !isCopyVideo;
            cmbFps.Enabled = !isAudioOnly && !isGif && !isCopyVideo;
            cmbProfile.Enabled = string.Equals(videoCodec, "libx264", StringComparison.OrdinalIgnoreCase) && !isAudioOnly && !isGif;
            cmbLevel.Enabled = cmbProfile.Enabled && cmbProfile.SelectedIndex > 0;
            cmbAudioCodec.Enabled = !isGif;
            cmbAudioBitrate.Enabled = !isGif && !string.IsNullOrEmpty(audioCodec) && !isCopyAudio;
            cmbSubs.Enabled = !isAudioOnly && !isGif;
            cmbOutputName.Enabled = true;
        }

        private void SetConvertingUiState(bool isConverting)
        {
            tabSettings.Enabled = !isConverting;
            txtFilePath.Enabled = !isConverting;
            btnSelectFile.Enabled = !isConverting;
            txtDestFolder.Enabled = !isConverting;
            btnSelectDestFolder.Enabled = !isConverting;
            btnAddFiles.Enabled = !isConverting;
            btnClearQueue.Enabled = !isConverting;
            btnRemoveSelected.Enabled = !isConverting;
            btnRetryFailed.Enabled = !isConverting;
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

        private void btnSelectDestFolder_Click(object sender, EventArgs e)
        {
            if (oFolderDialog.ShowDialog(this) == DialogResult.OK)
            {
                txtDestFolder.Text = oFolderDialog.SelectedPath;
                BuildParams();
            }
        }

        private void MainForm_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        private void MainForm_DragDrop(object sender, DragEventArgs e)
        {
            if (converting)
            {
                return;
            }
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
            {
                AddFilesToQueue(files);
            }
        }

        private void AddFilesToQueue(IEnumerable<string> paths)
        {
            var pendingPaths = new HashSet<string>(
                _queue.Where(x => x.Status == QueueStatus.Pending).Select(x => Path.GetFullPath(x.InputPath)),
                StringComparer.OrdinalIgnoreCase);

            var added = 0;
            var skipped = 0;
            foreach (var entry in paths)
            {
                if (Directory.Exists(entry))
                {
                    try
                    {
                        foreach (var nested in Directory.EnumerateFiles(entry, "*", SearchOption.AllDirectories))
                        {
                            if (ContainerCatalog.IsInputMediaFile(nested) && pendingPaths.Add(Path.GetFullPath(nested)))
                            {
                                AddToQueue(nested);
                                added++;
                            }
                            else
                            {
                                skipped++;
                            }
                        }
                    }
                    catch
                    {
                        skipped++;
                    }
                    continue;
                }

                if (!File.Exists(entry) || !ContainerCatalog.IsInputMediaFile(entry) || !pendingPaths.Add(Path.GetFullPath(entry)))
                {
                    skipped++;
                    continue;
                }

                AddToQueue(entry);
                added++;
            }

            if (added > 0 && (string.IsNullOrEmpty(txtFilePath.Text) || !File.Exists(txtFilePath.Text)))
            {
                txtFilePath.Text = _queue[0].InputPath;
            }

            lblProgress.Text = added > 0
                ? $"Added {added} file(s) to the queue" + (skipped > 0 ? $" ({skipped} skipped)" : "") + "."
                : "No new supported media files found.";
        }

        private void AddToQueue(string path)
        {
            var item = new QueueItem { InputPath = path, Status = QueueStatus.Pending };
            _queue.Add(item);
            var lvi = new ListViewItem(Path.GetFileName(path)) { Tag = item, ToolTipText = path };
            lvi.SubItems.Add("Pending");
            lstQueue.Items.Add(lvi);
            UpdateQueueEmptyState();
        }

        private void UpdateQueueEmptyState()
        {
            if (lblQueueEmpty != null && !lblQueueEmpty.IsDisposed)
            {
                lblQueueEmpty.Visible = lstQueue.Items.Count == 0;
            }
        }

        private void RefreshQueueRow(QueueItem item)
        {
            foreach (ListViewItem lvi in lstQueue.Items)
            {
                if (!ReferenceEquals(lvi.Tag, item))
                {
                    continue;
                }

                string status;
                Color color;
                switch (item.Status)
                {
                    case QueueStatus.Converting: status = "Converting..."; color = Color.FromArgb(148, 76, 0); break;
                    case QueueStatus.Done: status = "Done"; color = Color.FromArgb(20, 108, 46); break;
                    case QueueStatus.Failed:
                        status = string.IsNullOrEmpty(item.Error) ? "Failed" : "Failed: " + item.Error;
                        color = Color.Firebrick;
                        break;
                    case QueueStatus.Canceled: status = "Canceled"; color = Color.DimGray; break;
                    default: status = "Pending"; color = SystemColors.ControlText; break;
                }

                lvi.SubItems[1].Text = status;
                lvi.ForeColor = color;
                lvi.ToolTipText = string.IsNullOrEmpty(item.Error)
                    ? item.InputPath
                    : item.InputPath + Environment.NewLine + item.Error;
            }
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

            _queue.Clear();
            lstQueue.Items.Clear();
            UpdateQueueEmptyState();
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
                    _queue.Remove(item);
                }
                lstQueue.Items.Remove(lvi);
            }
            UpdateQueueEmptyState();
        }

        private void UpdateMediaInfo(string path)
        {
            UpdateMediaInfoAsync(path);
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
                _totalDurationSeconds = null;
                _sourceAudioBitrateKbps = null;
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
                return; // stale probe for a path the user already left
            }
            if (info == null)
            {
                _totalDurationSeconds = null;
                _sourceAudioBitrateKbps = null;
                lblMediaInfo.Text = "Media info unavailable for this file.";
                BuildParams();
                return;
            }

            _totalDurationSeconds = info.DurationSeconds;
            _sourceAudioBitrateKbps = info.AudioBitrateKbps;

            var parts = new List<string>();
            if (info.Width.HasValue && info.Height.HasValue)
            {
                parts.Add($"{info.Width}x{info.Height}");
            }
            if (!string.IsNullOrEmpty(info.VideoCodec))
            {
                parts.Add("video: " + info.VideoCodec);
            }
            if (!string.IsNullOrEmpty(info.AudioCodec))
            {
                parts.Add("audio: " + info.AudioCodec);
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
            // Refresh command line preview now that duration / source audio bitrate are known (e.g. Target Size mode + trim bounds).
            BuildParams();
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

            var items = CollectItemsToConvert();
            if (items == null || items.Count == 0)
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
                    planned = ComputeOutputPath(planItem.InputPath, plannedOutputs);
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
                planItem.OutputPath = planned;
            }
            if (!ConfirmOverwrites(items))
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

            btnConvert.Text = "Stop";
            canceled = false;
            converting = true;
            _activeConversionSettings = settings;
            SetConvertingUiState(true);
            progressBar1.Value = 0;
            lblProgress.Visible = true;

            var failed = 0;
            var done = 0;
            try
            {
                for (var i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    item.Error = null;
                    item.Status = QueueStatus.Converting;
                    RefreshQueueRow(item);
                    lblProgress.Text = items.Count > 1
                        ? $"File {i + 1}/{items.Count}: {Path.GetFileName(item.InputPath)}"
                        : "Converting...";

                    if (!item.TotalSeconds.HasValue && !string.IsNullOrEmpty(_ffprobePath))
                    {
                        var probe = await MediaInfoReader
                            .GetMediaInfoAsync(_ffprobePath, item.InputPath, _formCts.Token)
                            .ConfigureAwait(true);
                        if (IsDisposed || Disposing)
                        {
                            return;
                        }
                        item.TotalSeconds = probe?.DurationSeconds;
                        item.AudioBitrateKbps = probe?.AudioBitrateKbps;
                    }
                    _totalDurationSeconds = item.TotalSeconds;

                    int exitCode;
                    if (canceled)
                    {
                        exitCode = -1;
                    }
                    else
                    {
                        var useTwoPass = settings.QualityMode == QualityMode.TargetSizeMb &&
                                         !CommandBuilder.IsAudioOnlyFormat(settings.Format) &&
                                         !string.Equals(settings.Format, "gif", StringComparison.OrdinalIgnoreCase) &&
                                         CommandBuilder.SupportsTwoPass(settings.VideoCodec) &&
                                         CommandBuilder.ComputeTargetBitrate(settings, item.TotalSeconds, item.AudioBitrateKbps).HasValue;

                        if (useTwoPass)
                        {
                            exitCode = await RunTwoPassAsync(settings, item).ConfigureAwait(true);
                        }
                        else
                        {
                            List<string> args;
                            try
                            {
                                args = CommandBuilder.BuildArguments(
                                    settings, item.InputPath, item.OutputPath,
                                    item.TotalSeconds, item.AudioBitrateKbps);
                            }
                            catch (ArgumentException ex)
                            {
                                item.Status = QueueStatus.Failed;
                                item.Error = ex.Message;
                                failed++;
                                RefreshQueueRow(item);
                                if (items.Count == 1)
                                {
                                    MessageBox.Show("Invalid setting for " + Path.GetFileName(item.InputPath) + ":\n\n" + ex.Message,
                                        "Invalid setting", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                }
                                continue;
                            }

                            var displayCmd = CommandBuilder.FormatCommandLine(args, item.InputPath, item.OutputPath);
                            txtCommandLine.Text = displayCmd;
                            _currentPass = 1;
                            _totalPasses = 1;
                            exitCode = await RunFfmpegAsync(args, displayCmd).ConfigureAwait(true);
                        }
                    }

                    if (IsDisposed || Disposing)
                    {
                        return;
                    }

                    if (canceled)
                    {
                        item.Status = QueueStatus.Canceled;
                    }
                    else if (exitCode != 0)
                    {
                        item.Status = QueueStatus.Failed;
                        if (string.IsNullOrEmpty(item.Error))
                        {
                            item.Error = $"exit {exitCode}";
                        }
                        failed++;
                        if (items.Count == 1)
                        {
                            string tail;
                            lock (_errorTailLock) tail = _errorTail.ToString();
                            var detail = string.IsNullOrWhiteSpace(tail) ? item.Error : tail.Trim();
                            MessageBox.Show($"ffmpeg exited with code {exitCode}.\n\n{detail}",
                                "Conversion failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                    else
                    {
                        item.Status = QueueStatus.Done;
                        _lastOutputPath = item.OutputPath;
                        done++;
                    }

                    RefreshQueueRow(item);
                    WriteLogFile(item, exitCode);

                    if (canceled && i < items.Count - 1)
                    {
                        var remaining = items.Count - i - 1;
                        if (MessageBox.Show(
                                $"Conversion stopped. Convert the remaining {remaining} file(s)?",
                                "Stopped", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                        {
                            for (var j = i + 1; j < items.Count; j++)
                            {
                                items[j].Status = QueueStatus.Canceled;
                                RefreshQueueRow(items[j]);
                            }
                            break;
                        }

                        canceled = false;
                    }
                }

                lblProgress.Text = $"{done}/{items.Count} converted" + (failed > 0 ? $", {failed} failed" : "") + ".";
                if (failed == 0 && done == items.Count && _totalDurationSeconds.HasValue)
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
                converting = false;
                _activeConversionSettings = null;
                _currentPass = 0;
                _totalPasses = 0;
                if (!IsDisposed && !Disposing)
                {
                    SetConvertingUiState(false);
                    btnConvert.Text = "Convert";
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
                    Process.Start(new ProcessStartInfo("shutdown", "/s /t 60") { CreateNoWindow = true });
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

        private async Task<int> RunTwoPassAsync(ConversionSettings settings, QueueItem item)
        {
            var passLogDir = Path.Combine(Path.GetTempPath(), "aliha_2pass_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(passLogDir);
            var passLogPrefix = Path.Combine(passLogDir, "passlog");
            try
            {
                List<string> pass1Args;
                List<string> pass2Args;
                try
                {
                    pass1Args = CommandBuilder.BuildArguments(
                        settings, item.InputPath, item.OutputPath,
                        item.TotalSeconds, item.AudioBitrateKbps, pass: 1, passLogFile: passLogPrefix);
                    pass2Args = CommandBuilder.BuildArguments(
                        settings, item.InputPath, item.OutputPath,
                        item.TotalSeconds, item.AudioBitrateKbps, pass: 2, passLogFile: passLogPrefix);
                }
                catch (ArgumentException ex)
                {
                    lock (_errorTailLock) _errorTail.Clear();
                    item.Error = ex.Message;
                    return -1;
                }

                var pass1Cmd = CommandBuilder.FormatCommandLine(pass1Args, item.InputPath, null);
                txtCommandLine.Text = pass1Cmd;
                _currentPass = 1;
                _totalPasses = 2;
                var code1 = await RunFfmpegAsync(pass1Args, pass1Cmd).ConfigureAwait(true);
                if (code1 != 0 || canceled)
                {
                    return code1;
                }

                var pass2Cmd = CommandBuilder.FormatCommandLine(pass2Args, item.InputPath, item.OutputPath);
                txtCommandLine.Text = pass2Cmd;
                _currentPass = 2;
                _totalPasses = 2;
                return await RunFfmpegAsync(pass2Args, pass2Cmd).ConfigureAwait(true);
            }
            finally
            {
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

                if (alreadyInQueue && _queue.Count > 1)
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
        private bool ConfirmOverwrites(List<QueueItem> items)
        {
            var existing = items.Where(x => File.Exists(x.OutputPath)).ToList();
            if (existing.Count == 0)
            {
                return true;
            }
            var names = string.Join("\n", existing.Take(10).Select(x => "- " + x.OutputPath)) +
                (existing.Count > 10 ? $"\n...and {existing.Count - 10} more" : string.Empty);
            return MessageBox.Show(
                $"{existing.Count} output file(s) already exist and will be OVERWRITTEN:\n\n{names}\n\nContinue?",
                "Overwrite?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        private async Task<int> RunFfmpegAsync(IList<string> args, string displayCommand)
        {
            if (canceled)
            {
                return -1;
            }

            lock (_errorTailLock) _errorTail.Clear();
            lock (_progressLock) { _lastOutputSeconds = 0; _lastSpeed = 0; }
            _lastProgressUiUpdate = DateTime.MinValue;
            progressBar1.Value = 0;
            _lastRunArgs = displayCommand;
            if (!txtLog.IsDisposed)
            {
                txtLog.Text = "Running ffmpeg...";
            }

            var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stdoutDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stderrDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stopSignal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _runStopSignal = stopSignal;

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
            // -y prevents overwrite prompts; omit -nostdin so RequestStop's "q" finalizes partial files cleanly.
            foreach (var arg in args)
            {
                startInfo.ArgumentList.Add(arg);
            }
            startInfo.ArgumentList.Add("-y");
            startInfo.ArgumentList.Add("-progress");
            startInfo.ArgumentList.Add("pipe:1");
            startInfo.ArgumentList.Add("-nostats");

            var proc = new Process
            {
                StartInfo = startInfo,
                EnableRaisingEvents = true
            };

            proc.OutputDataReceived += (s, ea) =>
            {
                if (ea.Data == null) { stdoutDone.TrySetResult(true); }
                else { Process_ProgressDataReceived(s, ea); }
            };
            proc.ErrorDataReceived += (s, ea) =>
            {
                if (ea.Data == null) { stderrDone.TrySetResult(true); }
                else { Process_LogDataReceived(s, ea); }
            };
            proc.Exited += (s, ea) =>
            {
                int exitCode;
                try { exitCode = proc.ExitCode; }
                catch { exitCode = -1; }
                completion.TrySetResult(exitCode);
            };

            process = proc;
            try
            {
                proc.Start();
            }
            catch (Exception ex)
            {
                process = null;
                _runStopSignal = null;
                try { proc.Dispose(); } catch { }
                MessageBox.Show("Failed to start ffmpeg: " + ex.Message, "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return -1;
            }

            try { proc.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }

            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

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
            await Task.WhenAny(Task.WhenAll(stdoutDone.Task, stderrDone.Task), Task.Delay(2000)).ConfigureAwait(true);

            var exit = completion.Task.IsCompleted ? await completion.Task.ConfigureAwait(true) : -1;
            process = null;
            _runStopSignal = null;
            try { proc.Dispose(); } catch { }
            UpdateLogUi();
            return exit;
        }

        private void RequestStop(bool waitForExitSync = false)
        {
            canceled = true;
            _runStopSignal?.TrySetResult(true);

            if (!waitForExitSync)
            {
                return;
            }

            var proc = process;
            if (proc == null)
            {
                return;
            }
            try
            {
                if (proc.HasExited)
                {
                    return;
                }
                try
                {
                    proc.StandardInput.WriteLine("q");
                    proc.StandardInput.Flush();
                }
                catch
                {
                }
                if (!proc.WaitForExit(1500))
                {
                    try { proc.Kill(true); } catch { }
                    try { proc.WaitForExit(1500); } catch { }
                }
            }
            catch
            {
            }
        }

        private void Process_ProgressDataReceived(object sender, DataReceivedEventArgs e)
        {
            var parsed = ProgressParser.Parse(e.Data);
            if (!parsed.Updated)
            {
                return;
            }

            var shouldUpdateUi = false;
            lock (_progressLock)
            {
                if (parsed.OutputSeconds.HasValue)
                {
                    _lastOutputSeconds = parsed.OutputSeconds.Value;
                }

                if (parsed.Speed.HasValue)
                {
                    _lastSpeed = parsed.Speed.Value;
                }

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

        private void Process_LogDataReceived(object sender, DataReceivedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.Data))
            {
                return;
            }

            lock (_errorTailLock)
            {
                _errorTail.AppendLine(e.Data);
                if (_errorTail.Length > 64000)
                {
                    _errorTail.Remove(0, _errorTail.Length - 32000);
                }
            }

            // throttle live log UI updates
            if ((DateTime.UtcNow - _lastLogUiUpdate).TotalMilliseconds < 200)
            {
                return;
            }
            _lastLogUiUpdate = DateTime.UtcNow;
            InvokeAction(UpdateLogUi);
        }

        private void UpdateLogUi()
        {
            if (txtLog.IsDisposed)
            {
                return;
            }

            string tail;
            lock (_errorTailLock) tail = _errorTail.ToString();
            if (!string.IsNullOrEmpty(tail))
            {
                txtLog.Text = tail;
            }
            else if (!converting)
            {
                txtLog.Text = "No ffmpeg output recorded for the last run.";
            }
        }

        private void UpdateProgressUi()
        {
            if (IsDisposed || Disposing)
            {
                return;
            }

            double outSec, speed;
            double? total;
            lock (_progressLock)
            {
                outSec = _lastOutputSeconds;
                speed = _lastSpeed;
                total = _totalDurationSeconds;
            }

            var effectiveTotal = CommandBuilder.GetEffectiveDurationSeconds(_activeConversionSettings, total) ?? 0;
            var passPrefix = _totalPasses > 1 ? $"Pass {_currentPass}/{_totalPasses}  |  " : string.Empty;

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
        }

        private void WriteLogFile(QueueItem item, int exitCode)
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
                var logPath = Path.Combine(logDir, $"{stamp}_{safeName}.log");

                string tail;
                lock (_errorTailLock) tail = _errorTail.ToString();

                var sb = new StringBuilder();
                sb.AppendLine("Input:    " + item.InputPath);
                sb.AppendLine("Output:   " + item.OutputPath);
                sb.AppendLine("Command:  ffmpeg " + (_lastRunArgs ?? "<see Command tab>"));
                sb.AppendLine("ExitCode: " + exitCode);
                sb.AppendLine("Finished: " + DateTime.Now);
                sb.AppendLine();
                sb.AppendLine(tail);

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
            catch
            {
                // logging must never break conversions
            }
        }

        private void btnCopyCommand_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(txtCommandLine.Text))
            {
                return;
            }
            try
            {
                Clipboard.SetText("ffmpeg " + txtCommandLine.Text);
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
            foreach (var item in _queue
                         .Where(x => x.Status == QueueStatus.Failed || x.Status == QueueStatus.Canceled)
                         .ToList())
            {
                item.Error = null;
                item.Status = QueueStatus.Pending;
                RefreshQueueRow(item);
                reset++;
            }

            if (reset > 0)
            {
                lblProgress.Text = $"{reset} item(s) reset to Pending - press Convert.";
            }
        }

        private void btnOpenOutput_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(_lastOutputPath) && File.Exists(_lastOutputPath))
            {
                try
                {
                    // Explorer's custom parser expects /select,"<path>" (not "/select,<path>").
                    Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + _lastOutputPath + "\"")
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
        }

        private void LoadUiSettings()
        {
            try
            {
                var path = Path.Combine(PresetsDir, "settings.json");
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
                // settings are optional
            }
        }

        private void SaveUiSettings()
        {
            try
            {
                var s = new UiSettings
                {
                    DestFolder = txtDestFolder.Text,
                    ShutdownWhenDone = chkShutdown.Checked,
                    NotifyWhenDone = chkNotify.Checked,
                    UpdateRepository = UpdateRepository
                };
                WriteFileAtomically(Path.Combine(PresetsDir, "settings.json"), JsonSerializer.Serialize(s, JsonWriteOptions));
            }
            catch
            {
                // settings are optional
            }
        }

        #endregion

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            SaveUiSettings();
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

            try { _formCts.Cancel(); } catch { }
            try { _mediaInfoCts?.Cancel(); } catch { }
            try { _encoderProbeCts?.Cancel(); } catch { }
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
