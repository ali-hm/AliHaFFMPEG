using AliHaFFMPEG.Core;

namespace AliHaFFMPEG
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
                _mediaInfoTimer?.Dispose();
                _convertCts?.Dispose();
                _formCts.Dispose();
                _mediaInfoCts?.Dispose();
                _encoderProbeCts?.Dispose();
                components?.Dispose();
            }

            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            label1 = new System.Windows.Forms.Label();
            label2 = new System.Windows.Forms.Label();
            label3 = new System.Windows.Forms.Label();
            label4 = new System.Windows.Forms.Label();
            label5 = new System.Windows.Forms.Label();
            label6 = new System.Windows.Forms.Label();
            label7 = new System.Windows.Forms.Label();
            label8 = new System.Windows.Forms.Label();
            label9 = new System.Windows.Forms.Label();
            label10 = new System.Windows.Forms.Label();
            label11 = new System.Windows.Forms.Label();
            label12 = new System.Windows.Forms.Label();
            label13 = new System.Windows.Forms.Label();
            label14 = new System.Windows.Forms.Label();
            label15 = new System.Windows.Forms.Label();
            label16 = new System.Windows.Forms.Label();
            label17 = new System.Windows.Forms.Label();
            label18 = new System.Windows.Forms.Label();
            label19 = new System.Windows.Forms.Label();
            label20 = new System.Windows.Forms.Label();
            label21 = new System.Windows.Forms.Label();
            label22 = new System.Windows.Forms.Label();
            label23 = new System.Windows.Forms.Label();
            label24 = new System.Windows.Forms.Label();
            label25 = new System.Windows.Forms.Label();
            label26 = new System.Windows.Forms.Label();
            labelTargetQuality = new System.Windows.Forms.Label();
            lblGpuQuality = new System.Windows.Forms.Label();
            lblWorkerConcurrency = new System.Windows.Forms.Label();
            lblHwPipeline = new System.Windows.Forms.Label();
            lblChunkingMode = new System.Windows.Forms.Label();
            lblMp4FastStart = new System.Windows.Forms.Label();
            lblPerceptualMetric = new System.Windows.Forms.Label();
            lblTurboGpuBackend = new System.Windows.Forms.Label();
            lblSidebarTitle = new System.Windows.Forms.Label();
            lblPresetModified = new System.Windows.Forms.Label();
            lblInspectorTitle = new System.Windows.Forms.Label();
            lblActiveSummary = new System.Windows.Forms.Label();
            labelQuickFlags = new System.Windows.Forms.Label();
            labelAdvPreview = new System.Windows.Forms.Label();
            labelQueue = new System.Windows.Forms.Label();
            lblQueueCount = new System.Windows.Forms.Label();
            btnSmartAnalyze = new ModernButton();
            btnClearOverrides = new ModernButton();
            lblQueueEmpty = new System.Windows.Forms.Label();
            lblProgress = new System.Windows.Forms.Label();
            lblMediaInfo = new System.Windows.Forms.Label();
            lblHwHint = new System.Windows.Forms.Label();
            lblPresetInfo = new System.Windows.Forms.Label();
            lblCodecInfo = new System.Windows.Forms.Label();
            lblWarnings = new System.Windows.Forms.Label();
            cmbCrf = new ModernComboBox();
            cmbVideoCodec = new ModernComboBox();
            cmbAudioCodec = new ModernComboBox();
            cmbProfile = new ModernComboBox();
            cmbPreset = new ModernComboBox();
            cmbTune = new ModernComboBox();
            cmbPixFormat = new ModernComboBox();
            cmbOutputFormat = new ModernComboBox();
            cmbLevel = new ModernComboBox();
            cmbSavedPresets = new ModernComboBox();
            cmbScale = new ModernComboBox();
            cmbFps = new ModernComboBox();
            cmbAudioBitrate = new ModernComboBox();
            cmbSubs = new ModernComboBox();
            cmbOutputName = new ModernComboBox();
            cmbQualityMode = new ModernComboBox();
            cmbTargetQuality = new ModernComboBox();
            cmbGpuQuality = new ModernComboBox();
            cmbWorkerConcurrency = new ModernComboBox();
            btnBenchmarkWorkers = new ModernButton();
            cmbHwPipeline = new ModernComboBox();
            cmbChunkingMode = new ModernComboBox();
            cmbMp4FastStart = new ModernComboBox();
            cmbPerceptualMetric = new ModernComboBox();
            cmbTurboGpuBackend = new ModernComboBox();
            btnTurboGpuSetup = new ModernButton();
            txtPresetFilter = new ModernTextBox();
            lstBuiltInPresets = new ModernListBox();
            txtFilePath = new ModernTextBox();
            txtDestFolder = new ModernTextBox();
            txtVideoBitrate = new ModernTextBox();
            txtTargetSizeMB = new ModernTextBox();
            txtTrimStart = new ModernTextBox();
            txtTrimEnd = new ModernTextBox();
            txtExtraArgs = new ModernTextBox();
            txtAdvancedCommandPreview = new ModernRichTextBox();
            txtCommandLine = new ModernRichTextBox();
            txtLog = new ModernRichTextBox();
            btnSelectFile = new ModernButton();
            btnQueueFile = new ModernButton();
            btnAddFiles = new ModernButton();
            btnSelectDestFolder = new ModernButton();
            btnConvert = new ModernButton();
            btnSavePreset = new ModernButton();
            btnDeletePreset = new ModernButton();
            btnBrowsePresets = new ModernButton();
            btnClearQueue = new ModernButton();
            btnRemoveSelected = new ModernButton();
            btnRetryFailed = new ModernButton();
            btnOpenOutput = new ModernButton();
            btnRepairMedia = new ModernButton();
            btnAbout = new ModernButton();
            pnlRepairAlert = new System.Windows.Forms.Panel();
            tlpRepairAlert = new System.Windows.Forms.TableLayoutPanel();
            lblRepairAlert = new System.Windows.Forms.Label();
            btnRepairBroken = new ModernButton();
            btnCopyCommand = new ModernButton();
            btnOpenLastLog = new ModernButton();
            btnFlagFaststart = new ModernButton();
            btnFlagNoAudio = new ModernButton();
            btnFlagNoVideo = new ModernButton();
            btnFlagMapAll = new ModernButton();
            btnFlagDeinterlace = new ModernButton();
            btnFlagDenoise = new ModernButton();
            btnFlagFilmGrain = new ModernButton();
            btnFlagStereo = new ModernButton();
            lstQueue = new ModernListView();
            colFile = new System.Windows.Forms.ColumnHeader();
            colEstimatedSize = new System.Windows.Forms.ColumnHeader();
            colStatus = new System.Windows.Forms.ColumnHeader();
            chkPreventUpscale = new ModernCheckBox();
            chkTwoPass = new ModernCheckBox();
            chkHdrToneMap = new ModernCheckBox();
            chkKeepOriginalIfLarger = new ModernCheckBox();
            chkBackgroundMode = new ModernCheckBox();
            chkGpuSplitEncode = new ModernCheckBox();
            chkGpuDeinterlace = new ModernCheckBox();
            chkPerceptualHevc = new ModernCheckBox();
            chkAv1FastDecode = new ModernCheckBox();
            chkTwoPassLoudnorm = new ModernCheckBox();
            chkMultiGpuVendor = new ModernCheckBox();
            chkShutdown = new ModernCheckBox();
            chkNotify = new ModernCheckBox();
            progressBar1 = new ModernProgressBar();
            tabs = new ModernTabControl();
            tabGeneral = new System.Windows.Forms.TabPage();
            tabVideo = new System.Windows.Forms.TabPage();
            tabAudio = new System.Windows.Forms.TabPage();
            tabSubtitle = new System.Windows.Forms.TabPage();
            tabAdvanced = new System.Windows.Forms.TabPage();
            tabCommand = new System.Windows.Forms.TabPage();
            ofd = new System.Windows.Forms.OpenFileDialog();
            oFolderDialog = new System.Windows.Forms.FolderBrowserDialog();
            tlpWorkbench = new System.Windows.Forms.TableLayoutPanel();
            pnlSidebar = new ModernCardPanel();
            tlpSidebar = new System.Windows.Forms.TableLayoutPanel();
            tlpSavedRow = new System.Windows.Forms.TableLayoutPanel();
            tlpBuiltInHeader = new System.Windows.Forms.TableLayoutPanel();
            tlpRightMain = new System.Windows.Forms.TableLayoutPanel();
            pnlTopBar = new System.Windows.Forms.Panel();
            tlpToolbar = new System.Windows.Forms.TableLayoutPanel();
            pnlIoBar = new ModernCardPanel();
            tlpIoBar = new System.Windows.Forms.TableLayoutPanel();
            pnlQueueCard = new ModernCardPanel();
            tlpQueueCard = new System.Windows.Forms.TableLayoutPanel();
            tlpQueueHeader = new System.Windows.Forms.TableLayoutPanel();
            pnlQueueHost = new System.Windows.Forms.Panel();
            pnlMediaFooter = new System.Windows.Forms.Panel();
            pnlInspectorCard = new ModernCardPanel();
            tlpInspectorCard = new System.Windows.Forms.TableLayoutPanel();
            tlpInspectorHeader = new System.Windows.Forms.TableLayoutPanel();
            pnlInspectorFooter = new System.Windows.Forms.Panel();
            tlpInspectorFooter = new System.Windows.Forms.TableLayoutPanel();
            tlpGeneralGrid = new System.Windows.Forms.TableLayoutPanel();
            tlpWorkerRow = new System.Windows.Forms.TableLayoutPanel();
            tlpTurboGpuRow = new System.Windows.Forms.TableLayoutPanel();
            tlpVideoGrid = new System.Windows.Forms.TableLayoutPanel();
            tlpVideoBitrate = new System.Windows.Forms.TableLayoutPanel();
            tlpScaleOptions = new System.Windows.Forms.TableLayoutPanel();
            tlpGpuFlags = new System.Windows.Forms.TableLayoutPanel();
            tlpProfileLevel = new System.Windows.Forms.TableLayoutPanel();
            tlpAudioGrid = new System.Windows.Forms.TableLayoutPanel();
            tlpSubtitleGrid = new System.Windows.Forms.TableLayoutPanel();
            lblSubtitleHint = new System.Windows.Forms.Label();
            tlpAdvanced = new System.Windows.Forms.TableLayoutPanel();
            flpQuickFlags = new System.Windows.Forms.FlowLayoutPanel();
            tlpCommand = new System.Windows.Forms.TableLayoutPanel();
            flpCommandActions = new System.Windows.Forms.FlowLayoutPanel();
            pnlStatusBar = new ModernCardPanel();
            tlpStatusBar = new System.Windows.Forms.TableLayoutPanel();
            tlpWorkbench.SuspendLayout();
            pnlSidebar.SuspendLayout();
            tlpSidebar.SuspendLayout();
            tlpSavedRow.SuspendLayout();
            tlpBuiltInHeader.SuspendLayout();
            tlpRightMain.SuspendLayout();
            pnlTopBar.SuspendLayout();
            tlpToolbar.SuspendLayout();
            pnlIoBar.SuspendLayout();
            tlpIoBar.SuspendLayout();
            pnlQueueCard.SuspendLayout();
            tlpQueueCard.SuspendLayout();
            pnlRepairAlert.SuspendLayout();
            tlpRepairAlert.SuspendLayout();
            tlpQueueHeader.SuspendLayout();
            pnlQueueHost.SuspendLayout();
            pnlMediaFooter.SuspendLayout();
            pnlInspectorCard.SuspendLayout();
            tlpInspectorCard.SuspendLayout();
            tlpInspectorHeader.SuspendLayout();
            pnlInspectorFooter.SuspendLayout();
            tlpInspectorFooter.SuspendLayout();
            tlpGeneralGrid.SuspendLayout();
            tlpWorkerRow.SuspendLayout();
            tlpTurboGpuRow.SuspendLayout();
            tlpVideoGrid.SuspendLayout();
            tlpVideoBitrate.SuspendLayout();
            tlpScaleOptions.SuspendLayout();
            tlpGpuFlags.SuspendLayout();
            tlpProfileLevel.SuspendLayout();
            tlpAudioGrid.SuspendLayout();
            tlpSubtitleGrid.SuspendLayout();
            tlpAdvanced.SuspendLayout();
            flpQuickFlags.SuspendLayout();
            tlpCommand.SuspendLayout();
            flpCommandActions.SuspendLayout();
            pnlStatusBar.SuspendLayout();
            tlpStatusBar.SuspendLayout();
            tabs.SuspendLayout();
            tabGeneral.SuspendLayout();
            tabVideo.SuspendLayout();
            tabAudio.SuspendLayout();
            tabSubtitle.SuspendLayout();
            tabAdvanced.SuspendLayout();
            tabCommand.SuspendLayout();
            SuspendLayout();
            // 
            // lblSidebarTitle
            // 
            lblSidebarTitle.AutoSize = true;
            lblSidebarTitle.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold);
            lblSidebarTitle.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            lblSidebarTitle.Name = "lblSidebarTitle";
            lblSidebarTitle.TabIndex = 0;
            lblSidebarTitle.Text = "Presets";
            // 
            // txtPresetFilter
            // 
            txtPresetFilter.AccessibleName = "Filter presets";
            txtPresetFilter.Dock = System.Windows.Forms.DockStyle.Fill;
            txtPresetFilter.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            txtPresetFilter.Name = "txtPresetFilter";
            txtPresetFilter.PlaceholderText = "Filter presets...";
            txtPresetFilter.TabIndex = 1;
            // 
            // label11
            // 
            label11.AutoSize = true;
            label11.Margin = new System.Windows.Forms.Padding(0, 0, 0, 4);
            label11.Name = "label11";
            label11.TabIndex = 2;
            label11.Text = "Saved Presets";
            // 
            // cmbSavedPresets
            // 
            cmbSavedPresets.AccessibleName = "Saved presets";
            cmbSavedPresets.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbSavedPresets.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbSavedPresets.FormattingEnabled = true;
            cmbSavedPresets.Margin = new System.Windows.Forms.Padding(0, 1, 4, 0);
            cmbSavedPresets.Name = "cmbSavedPresets";
            cmbSavedPresets.TabIndex = 0;
            // 
            // btnSavePreset
            // 
            btnSavePreset.AccessibleName = "Save current preset";
            btnSavePreset.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnSavePreset.Margin = new System.Windows.Forms.Padding(0, 0, 4, 0);
            btnSavePreset.Name = "btnSavePreset";
            btnSavePreset.Size = new System.Drawing.Size(54, 24);
            btnSavePreset.TabIndex = 1;
            btnSavePreset.Text = "&Save";
            btnSavePreset.UseVisualStyleBackColor = true;
            // 
            // btnDeletePreset
            // 
            btnDeletePreset.AccessibleName = "Delete saved preset";
            btnDeletePreset.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnDeletePreset.Margin = new System.Windows.Forms.Padding(0);
            btnDeletePreset.Name = "btnDeletePreset";
            btnDeletePreset.Size = new System.Drawing.Size(42, 24);
            btnDeletePreset.TabIndex = 2;
            btnDeletePreset.Text = "&Del";
            btnDeletePreset.UseVisualStyleBackColor = true;
            // 
            // label13
            // 
            label13.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label13.AutoSize = true;
            label13.Margin = new System.Windows.Forms.Padding(0);
            label13.Name = "label13";
            label13.TabIndex = 0;
            label13.Text = "Built-in Presets";
            // 
            // lblPresetModified
            // 
            lblPresetModified.Anchor = System.Windows.Forms.AnchorStyles.Right;
            lblPresetModified.AutoSize = true;
            lblPresetModified.Font = new System.Drawing.Font("Segoe UI", 8F, System.Drawing.FontStyle.Bold);
            lblPresetModified.Margin = new System.Windows.Forms.Padding(4, 0, 0, 0);
            lblPresetModified.Name = "lblPresetModified";
            lblPresetModified.Padding = new System.Windows.Forms.Padding(6, 2, 6, 2);
            lblPresetModified.TabIndex = 1;
            lblPresetModified.Text = "Modified";
            lblPresetModified.Visible = false;
            // 
            // lstBuiltInPresets
            // 
            lstBuiltInPresets.AccessibleName = "Built-in presets";
            lstBuiltInPresets.BorderStyle = System.Windows.Forms.BorderStyle.None;
            lstBuiltInPresets.Dock = System.Windows.Forms.DockStyle.Fill;
            lstBuiltInPresets.DrawMode = System.Windows.Forms.DrawMode.OwnerDrawFixed;
            lstBuiltInPresets.IntegralHeight = false;
            lstBuiltInPresets.ItemHeight = 44;
            lstBuiltInPresets.Margin = new System.Windows.Forms.Padding(0, 4, 0, 6);
            lstBuiltInPresets.Name = "lstBuiltInPresets";
            lstBuiltInPresets.TabIndex = 5;
            // 
            // btnBrowsePresets
            // 
            btnBrowsePresets.AccessibleName = "Browse built-in presets";
            btnBrowsePresets.Dock = System.Windows.Forms.DockStyle.Fill;
            btnBrowsePresets.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            btnBrowsePresets.Name = "btnBrowsePresets";
            btnBrowsePresets.Size = new System.Drawing.Size(240, 27);
            btnBrowsePresets.TabIndex = 6;
            btnBrowsePresets.Text = "Browse All &Presets...";
            btnBrowsePresets.UseVisualStyleBackColor = true;
            // 
            // lblHwHint
            // 
            lblHwHint.AutoSize = true;
            lblHwHint.Dock = System.Windows.Forms.DockStyle.Fill;
            lblHwHint.Font = new System.Drawing.Font("Segoe UI", 8.25F);
            lblHwHint.Margin = new System.Windows.Forms.Padding(0);
            lblHwHint.Name = "lblHwHint";
            lblHwHint.TabIndex = 7;
            lblHwHint.Text = "";
            // 
            // btnAddFiles
            // 
            btnAddFiles.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnAddFiles.Margin = new System.Windows.Forms.Padding(0, 0, 4, 0);
            btnAddFiles.Name = "btnAddFiles";
            btnAddFiles.Size = new System.Drawing.Size(94, 28);
            btnAddFiles.TabIndex = 0;
            btnAddFiles.Text = "&Add Files";
            btnAddFiles.UseVisualStyleBackColor = true;
            // 
            // btnRemoveSelected
            // 
            btnRemoveSelected.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnRemoveSelected.Margin = new System.Windows.Forms.Padding(0, 0, 4, 0);
            btnRemoveSelected.Name = "btnRemoveSelected";
            btnRemoveSelected.Size = new System.Drawing.Size(124, 28);
            btnRemoveSelected.TabIndex = 1;
            btnRemoveSelected.Text = "&Remove Selected";
            btnRemoveSelected.UseVisualStyleBackColor = true;
            // 
            // btnRetryFailed
            // 
            btnRetryFailed.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnRetryFailed.Margin = new System.Windows.Forms.Padding(0, 0, 4, 0);
            btnRetryFailed.Name = "btnRetryFailed";
            btnRetryFailed.Size = new System.Drawing.Size(98, 28);
            btnRetryFailed.TabIndex = 2;
            btnRetryFailed.Text = "Re&try Failed";
            btnRetryFailed.UseVisualStyleBackColor = true;
            // 
            // btnClearQueue
            // 
            btnClearQueue.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnClearQueue.Margin = new System.Windows.Forms.Padding(0);
            btnClearQueue.Name = "btnClearQueue";
            btnClearQueue.Size = new System.Drawing.Size(94, 28);
            btnClearQueue.TabIndex = 3;
            btnClearQueue.Text = "Clear &Queue";
            btnClearQueue.UseVisualStyleBackColor = true;
            // 
            // btnRepairMedia
            // 
            btnRepairMedia.AccessibleName = "Repair corrupted media";
            btnRepairMedia.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnRepairMedia.Margin = new System.Windows.Forms.Padding(0, 0, 6, 0);
            btnRepairMedia.Name = "btnRepairMedia";
            btnRepairMedia.Size = new System.Drawing.Size(76, 28);
            btnRepairMedia.TabIndex = 4;
            btnRepairMedia.Text = "&Repair...";
            btnRepairMedia.UseVisualStyleBackColor = true;
            // 
            // btnAbout
            // 
            btnAbout.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnAbout.Margin = new System.Windows.Forms.Padding(0, 0, 6, 0);
            btnAbout.Name = "btnAbout";
            btnAbout.Size = new System.Drawing.Size(76, 28);
            btnAbout.TabIndex = 5;
            btnAbout.Text = "&About";
            btnAbout.UseVisualStyleBackColor = true;
            // 
            // btnConvert
            // 
            btnConvert.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnConvert.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold);
            btnConvert.Margin = new System.Windows.Forms.Padding(0);
            btnConvert.Name = "btnConvert";
            btnConvert.Size = new System.Drawing.Size(118, 30);
            btnConvert.TabIndex = 6;
            btnConvert.Text = "&Convert";
            btnConvert.UseVisualStyleBackColor = true;
            // 
            // label9
            // 
            label9.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label9.AutoSize = true;
            label9.Margin = new System.Windows.Forms.Padding(0, 4, 8, 4);
            label9.Name = "label9";
            label9.TabIndex = 0;
            label9.Text = "File";
            // 
            // txtFilePath
            // 
            txtFilePath.AccessibleName = "Input file path";
            txtFilePath.Dock = System.Windows.Forms.DockStyle.Fill;
            txtFilePath.Margin = new System.Windows.Forms.Padding(0, 2, 4, 2);
            txtFilePath.Name = "txtFilePath";
            txtFilePath.PlaceholderText = "Select or drop a media file...";
            txtFilePath.TabIndex = 1;
            // 
            // btnSelectFile
            // 
            btnSelectFile.AccessibleName = "Browse for input file";
            btnSelectFile.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnSelectFile.Margin = new System.Windows.Forms.Padding(0, 1, 4, 1);
            btnSelectFile.Name = "btnSelectFile";
            btnSelectFile.Size = new System.Drawing.Size(34, 24);
            btnSelectFile.TabIndex = 2;
            btnSelectFile.Text = "...";
            btnSelectFile.UseVisualStyleBackColor = true;
            // 
            // btnQueueFile
            // 
            btnQueueFile.AccessibleName = "Queue selected file";
            btnQueueFile.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnQueueFile.Margin = new System.Windows.Forms.Padding(0, 1, 0, 1);
            btnQueueFile.Name = "btnQueueFile";
            btnQueueFile.Size = new System.Drawing.Size(74, 24);
            btnQueueFile.TabIndex = 3;
            btnQueueFile.Text = "+ &Queue";
            btnQueueFile.UseVisualStyleBackColor = true;
            // 
            // label12
            // 
            label12.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label12.AutoSize = true;
            label12.Margin = new System.Windows.Forms.Padding(12, 4, 8, 4);
            label12.Name = "label12";
            label12.TabIndex = 4;
            label12.Text = "Output";
            // 
            // txtDestFolder
            // 
            txtDestFolder.AccessibleName = "Destination folder";
            txtDestFolder.Dock = System.Windows.Forms.DockStyle.Fill;
            txtDestFolder.Margin = new System.Windows.Forms.Padding(0, 2, 4, 2);
            txtDestFolder.Name = "txtDestFolder";
            txtDestFolder.PlaceholderText = "Same folder as source file";
            txtDestFolder.TabIndex = 5;
            // 
            // btnSelectDestFolder
            // 
            btnSelectDestFolder.AccessibleName = "Browse for destination folder";
            btnSelectDestFolder.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnSelectDestFolder.Margin = new System.Windows.Forms.Padding(0, 1, 4, 1);
            btnSelectDestFolder.Name = "btnSelectDestFolder";
            btnSelectDestFolder.Size = new System.Drawing.Size(34, 24);
            btnSelectDestFolder.TabIndex = 6;
            btnSelectDestFolder.Text = "...";
            btnSelectDestFolder.UseVisualStyleBackColor = true;
            // 
            // btnOpenOutput
            // 
            btnOpenOutput.AccessibleName = "Open output folder";
            btnOpenOutput.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnOpenOutput.Margin = new System.Windows.Forms.Padding(0, 1, 0, 1);
            btnOpenOutput.Name = "btnOpenOutput";
            btnOpenOutput.Size = new System.Drawing.Size(104, 24);
            btnOpenOutput.TabIndex = 7;
            btnOpenOutput.Text = "&Open Output";
            btnOpenOutput.UseVisualStyleBackColor = true;
            // 
            // labelQueue
            // 
            labelQueue.Anchor = System.Windows.Forms.AnchorStyles.Left;
            labelQueue.AutoSize = true;
            labelQueue.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            labelQueue.Margin = new System.Windows.Forms.Padding(0);
            labelQueue.Name = "labelQueue";
            labelQueue.TabIndex = 0;
            labelQueue.Text = "Conversion Queue (drop files or folders here)";
            // 
            // lblQueueCount
            // 
            lblQueueCount.Anchor = System.Windows.Forms.AnchorStyles.Right;
            lblQueueCount.AutoSize = true;
            lblQueueCount.Font = new System.Drawing.Font("Segoe UI", 8.5F);
            lblQueueCount.Margin = new System.Windows.Forms.Padding(8, 0, 10, 0);
            lblQueueCount.Name = "lblQueueCount";
            lblQueueCount.TabIndex = 1;
            lblQueueCount.Text = "0 items";
            // 
            // btnSmartAnalyze
            // 
            btnSmartAnalyze.AccessibleName = "Smart analyze queue settings";
            btnSmartAnalyze.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnSmartAnalyze.Margin = new System.Windows.Forms.Padding(0, 0, 6, 0);
            btnSmartAnalyze.Name = "btnSmartAnalyze";
            btnSmartAnalyze.Size = new System.Drawing.Size(112, 24);
            btnSmartAnalyze.TabIndex = 2;
            btnSmartAnalyze.Text = "Smart &Analyze";
            btnSmartAnalyze.UseVisualStyleBackColor = true;
            // 
            // btnClearOverrides
            // 
            btnClearOverrides.AccessibleName = "Clear per-file custom settings";
            btnClearOverrides.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnClearOverrides.Enabled = false;
            btnClearOverrides.Margin = new System.Windows.Forms.Padding(0);
            btnClearOverrides.Name = "btnClearOverrides";
            btnClearOverrides.Size = new System.Drawing.Size(102, 24);
            btnClearOverrides.TabIndex = 3;
            btnClearOverrides.Text = "Clear C&ustom";
            btnClearOverrides.UseVisualStyleBackColor = true;
            // 
            // lstQueue
            // 
            lstQueue.AccessibleName = "Conversion queue";
            lstQueue.AllowDrop = true;
            lstQueue.BorderStyle = System.Windows.Forms.BorderStyle.None;
            lstQueue.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] { colFile, colEstimatedSize, colStatus });
            lstQueue.Dock = System.Windows.Forms.DockStyle.Fill;
            lstQueue.FullRowSelect = true;
            lstQueue.MultiSelect = true;
            lstQueue.Name = "lstQueue";
            lstQueue.ShowItemToolTips = true;
            lstQueue.TabIndex = 0;
            lstQueue.View = System.Windows.Forms.View.Details;
            // 
            // colFile
            // 
            colFile.Text = "File";
            colFile.Width = 480;
            // 
            // colEstimatedSize
            // 
            colEstimatedSize.Text = "Est. / Output";
            colEstimatedSize.Width = 170;
            // 
            // colStatus
            // 
            colStatus.Text = "Status";
            colStatus.Width = 130;
            // 
            // lblQueueEmpty
            // 
            lblQueueEmpty.AllowDrop = true;
            lblQueueEmpty.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            lblQueueEmpty.Location = new System.Drawing.Point(8, 48);
            lblQueueEmpty.Name = "lblQueueEmpty";
            lblQueueEmpty.Size = new System.Drawing.Size(800, 36);
            lblQueueEmpty.TabIndex = 1;
            lblQueueEmpty.TabStop = false;
            lblQueueEmpty.Text = "Queue is empty. Drop media files or folders here, or click Add Files.";
            lblQueueEmpty.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            // 
            // lblMediaInfo
            // 
            lblMediaInfo.AccessibleDescription = "Selected media info";
            lblMediaInfo.AutoSize = true;
            lblMediaInfo.Dock = System.Windows.Forms.DockStyle.Fill;
            lblMediaInfo.Name = "lblMediaInfo";
            lblMediaInfo.Padding = new System.Windows.Forms.Padding(2, 2, 2, 2);
            lblMediaInfo.TabIndex = 0;
            lblMediaInfo.Text = "Media info appears here when a file is selected.";
            lblMediaInfo.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // lblInspectorTitle
            // 
            lblInspectorTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblInspectorTitle.AutoSize = true;
            lblInspectorTitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            lblInspectorTitle.Margin = new System.Windows.Forms.Padding(0);
            lblInspectorTitle.Name = "lblInspectorTitle";
            lblInspectorTitle.TabIndex = 0;
            lblInspectorTitle.Text = "Conversion Settings";
            // 
            // lblActiveSummary
            // 
            lblActiveSummary.Anchor = System.Windows.Forms.AnchorStyles.Right;
            lblActiveSummary.AutoSize = true;
            lblActiveSummary.Font = new System.Drawing.Font("Segoe UI", 8.5F, System.Drawing.FontStyle.Bold);
            lblActiveSummary.Margin = new System.Windows.Forms.Padding(8, 0, 0, 0);
            lblActiveSummary.Name = "lblActiveSummary";
            lblActiveSummary.TabIndex = 1;
            lblActiveSummary.Text = "";
            // 
            // label2
            // 
            label2.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label2.AutoSize = true;
            label2.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label2.Name = "label2";
            label2.TabIndex = 0;
            label2.Text = "Video Codec";
            // 
            // cmbVideoCodec
            // 
            cmbVideoCodec.AccessibleName = "Video codec";
            cmbVideoCodec.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbVideoCodec.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbVideoCodec.FormattingEnabled = true;
            cmbVideoCodec.Items.AddRange(new object[] { "", "libx264", "libx265", "copy" });
            cmbVideoCodec.Margin = new System.Windows.Forms.Padding(0, 1, 16, 1);
            cmbVideoCodec.Name = "cmbVideoCodec";
            cmbVideoCodec.TabIndex = 1;
            // 
            // label24
            // 
            label24.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label24.AutoSize = true;
            label24.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label24.Name = "label24";
            label24.TabIndex = 2;
            label24.Text = "Quality Mode";
            // 
            // cmbQualityMode
            // 
            cmbQualityMode.AccessibleName = "Quality mode";
            cmbQualityMode.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbQualityMode.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbQualityMode.FormattingEnabled = true;
            cmbQualityMode.Items.AddRange(new object[] { "CRF (quality)", "Video Bitrate", "Target Size (MB)", "Auto Optimal (VMAF/SSIM)" });
            cmbQualityMode.Margin = new System.Windows.Forms.Padding(0, 1, 0, 1);
            cmbQualityMode.Name = "cmbQualityMode";
            cmbQualityMode.TabIndex = 3;
            // 
            // label1
            // 
            label1.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label1.AutoSize = true;
            label1.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label1.Name = "label1";
            label1.TabIndex = 4;
            label1.Text = "CRF / Quality";
            // 
            // cmbCrf
            // 
            cmbCrf.AccessibleName = "CRF quality";
            cmbCrf.DisplayMember = "Title";
            cmbCrf.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbCrf.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbCrf.FormattingEnabled = true;
            cmbCrf.Margin = new System.Windows.Forms.Padding(0, 1, 16, 1);
            cmbCrf.Name = "cmbCrf";
            cmbCrf.TabIndex = 5;
            // 
            // label25
            // 
            label25.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label25.AutoSize = true;
            label25.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label25.Name = "label25";
            label25.TabIndex = 6;
            label25.Text = "Video Bitrate";
            // 
            // txtVideoBitrate
            // 
            txtVideoBitrate.AccessibleName = "Video bitrate";
            txtVideoBitrate.Dock = System.Windows.Forms.DockStyle.Fill;
            txtVideoBitrate.Margin = new System.Windows.Forms.Padding(0, 0, 8, 0);
            txtVideoBitrate.Name = "txtVideoBitrate";
            txtVideoBitrate.PlaceholderText = "e.g. 3000k";
            txtVideoBitrate.TabIndex = 0;
            // 
            // tlpVideoBitrate
            // 
            tlpVideoBitrate.AutoSize = true;
            tlpVideoBitrate.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpVideoBitrate.ColumnCount = 2;
            tlpVideoBitrate.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpVideoBitrate.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpVideoBitrate.Controls.Add(txtVideoBitrate, 0, 0);
            tlpVideoBitrate.Controls.Add(chkTwoPass, 1, 0);
            tlpVideoBitrate.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpVideoBitrate.Margin = new System.Windows.Forms.Padding(0, 1, 0, 1);
            tlpVideoBitrate.Name = "tlpVideoBitrate";
            tlpVideoBitrate.RowCount = 1;
            tlpVideoBitrate.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpVideoBitrate.TabIndex = 7;
            // 
            // label26
            // 
            label26.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label26.AutoSize = true;
            label26.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label26.Name = "label26";
            label26.TabIndex = 8;
            label26.Text = "Target Size (MB)";
            // 
            // txtTargetSizeMB
            // 
            txtTargetSizeMB.AccessibleName = "Target file size in megabytes";
            txtTargetSizeMB.Dock = System.Windows.Forms.DockStyle.Fill;
            txtTargetSizeMB.Margin = new System.Windows.Forms.Padding(0, 1, 16, 1);
            txtTargetSizeMB.Name = "txtTargetSizeMB";
            txtTargetSizeMB.PlaceholderText = "e.g. 25";
            txtTargetSizeMB.TabIndex = 9;
            // 
            // label5
            // 
            label5.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label5.AutoSize = true;
            label5.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label5.Name = "label5";
            label5.TabIndex = 10;
            label5.Text = "Encoder Preset";
            // 
            // cmbPreset
            // 
            cmbPreset.AccessibleName = "Encoder preset";
            cmbPreset.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbPreset.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbPreset.FormattingEnabled = true;
            cmbPreset.Items.AddRange(new object[] { "", "ultrafast", "superfast", "veryfast", "faster", "fast", "medium", "slow", "slower", "veryslow", "placebo" });
            cmbPreset.Margin = new System.Windows.Forms.Padding(0, 1, 0, 1);
            cmbPreset.Name = "cmbPreset";
            cmbPreset.TabIndex = 11;
            // 
            // label14
            // 
            label14.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label14.AutoSize = true;
            label14.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label14.Name = "label14";
            label14.TabIndex = 12;
            label14.Text = "Scale";
            // 
            // cmbScale
            // 
            cmbScale.AccessibleName = "Scale height";
            cmbScale.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbScale.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbScale.FormattingEnabled = true;
            cmbScale.Items.AddRange(new object[] { "", "480", "720", "1080", "1440", "2160" });
            cmbScale.Margin = new System.Windows.Forms.Padding(0, 0, 8, 0);
            cmbScale.Name = "cmbScale";
            cmbScale.TabIndex = 0;
            // 
            // tlpScaleOptions
            // 
            tlpScaleOptions.AutoSize = true;
            tlpScaleOptions.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpScaleOptions.ColumnCount = 2;
            tlpScaleOptions.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpScaleOptions.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpScaleOptions.Controls.Add(cmbScale, 0, 0);
            tlpScaleOptions.Controls.Add(chkPreventUpscale, 1, 0);
            tlpScaleOptions.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpScaleOptions.Margin = new System.Windows.Forms.Padding(0, 1, 16, 1);
            tlpScaleOptions.Name = "tlpScaleOptions";
            tlpScaleOptions.RowCount = 1;
            tlpScaleOptions.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpScaleOptions.TabIndex = 13;
            // 
            // label15
            // 
            label15.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label15.AutoSize = true;
            label15.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label15.Name = "label15";
            label15.TabIndex = 14;
            label15.Text = "Frame Rate";
            // 
            // cmbFps
            // 
            cmbFps.AccessibleName = "Frame rate";
            cmbFps.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbFps.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbFps.FormattingEnabled = true;
            cmbFps.Items.AddRange(new object[] { "", "23.976", "24", "25", "30", "50", "60" });
            cmbFps.Margin = new System.Windows.Forms.Padding(0, 1, 0, 1);
            cmbFps.Name = "cmbFps";
            cmbFps.TabIndex = 15;
            // 
            // label7
            // 
            label7.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label7.AutoSize = true;
            label7.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label7.Name = "label7";
            label7.TabIndex = 16;
            label7.Text = "Pixel Format";
            // 
            // cmbPixFormat
            // 
            cmbPixFormat.AccessibleName = "Pixel format";
            cmbPixFormat.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbPixFormat.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbPixFormat.FormattingEnabled = true;
            cmbPixFormat.Items.AddRange(new object[] { "", "yuv420p", "yuv420p10le" });
            cmbPixFormat.Margin = new System.Windows.Forms.Padding(0, 1, 16, 1);
            cmbPixFormat.Name = "cmbPixFormat";
            cmbPixFormat.TabIndex = 17;
            // 
            // label4
            // 
            label4.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label4.AutoSize = true;
            label4.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label4.Name = "label4";
            label4.TabIndex = 18;
            label4.Text = "Profile";
            // 
            // cmbProfile
            // 
            cmbProfile.AccessibleName = "H.264 profile";
            cmbProfile.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbProfile.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbProfile.FormattingEnabled = true;
            cmbProfile.Items.AddRange(new object[] { "", "baseline", "main", "high" });
            cmbProfile.Margin = new System.Windows.Forms.Padding(0, 0, 6, 0);
            cmbProfile.Name = "cmbProfile";
            cmbProfile.TabIndex = 0;
            // 
            // label10
            // 
            label10.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label10.AutoSize = true;
            label10.Margin = new System.Windows.Forms.Padding(0, 3, 6, 0);
            label10.Name = "label10";
            label10.TabIndex = 1;
            label10.Text = "Level";
            // 
            // cmbLevel
            // 
            cmbLevel.AccessibleName = "H.264 level";
            cmbLevel.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbLevel.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbLevel.FormattingEnabled = true;
            cmbLevel.Items.AddRange(new object[] { "", "3", "4.1", "5" });
            cmbLevel.Margin = new System.Windows.Forms.Padding(0);
            cmbLevel.Name = "cmbLevel";
            cmbLevel.TabIndex = 2;
            // 
            // label6
            // 
            label6.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label6.AutoSize = true;
            label6.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label6.Name = "label6";
            label6.TabIndex = 20;
            label6.Text = "Tune";
            // 
            // cmbTune
            // 
            cmbTune.AccessibleName = "Encoder tune";
            cmbTune.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbTune.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbTune.FormattingEnabled = true;
            cmbTune.Items.AddRange(new object[] { "", "film", "animation", "grain", "stillimage", "fastdecode", "zerolatency" });
            cmbTune.Margin = new System.Windows.Forms.Padding(0, 1, 16, 1);
            cmbTune.Name = "cmbTune";
            cmbTune.TabIndex = 21;
            // 
            // labelTargetQuality
            // 
            labelTargetQuality.Anchor = System.Windows.Forms.AnchorStyles.Left;
            labelTargetQuality.AutoSize = true;
            labelTargetQuality.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            labelTargetQuality.Name = "labelTargetQuality";
            labelTargetQuality.TabIndex = 22;
            labelTargetQuality.Text = "Target Quality";
            // 
            // cmbTargetQuality
            // 
            cmbTargetQuality.AccessibleName = "Auto optimal target quality";
            cmbTargetQuality.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbTargetQuality.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbTargetQuality.FormattingEnabled = true;
            cmbTargetQuality.Items.AddRange(new object[] { "Balanced (~93 VMAF)", "High (~95 VMAF)", "Compact (~90 VMAF)" });
            cmbTargetQuality.Margin = new System.Windows.Forms.Padding(0, 1, 0, 1);
            cmbTargetQuality.Name = "cmbTargetQuality";
            cmbTargetQuality.TabIndex = 23;
            // 
            // lblGpuQuality
            // 
            lblGpuQuality.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblGpuQuality.AutoSize = true;
            lblGpuQuality.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            lblGpuQuality.Name = "lblGpuQuality";
            lblGpuQuality.TabIndex = 24;
            lblGpuQuality.Text = "GPU Tuning";
            // 
            // cmbGpuQuality
            // 
            cmbGpuQuality.AccessibleName = "GPU quality tuning profile";
            cmbGpuQuality.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbGpuQuality.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbGpuQuality.FormattingEnabled = true;
            cmbGpuQuality.Items.AddRange(new object[] { "Standard", "Ultra High Quality (NVENC)", "UHQ + Temporal Filter (NVENC)" });
            cmbGpuQuality.Margin = new System.Windows.Forms.Padding(0, 1, 16, 1);
            cmbGpuQuality.Name = "cmbGpuQuality";
            cmbGpuQuality.TabIndex = 25;
            // 
            // chkGpuSplitEncode
            // 
            chkGpuSplitEncode.AccessibleName = "Enable multi-engine split encoding on NVENC";
            chkGpuSplitEncode.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkGpuSplitEncode.AutoSize = true;
            chkGpuSplitEncode.Margin = new System.Windows.Forms.Padding(0, 3, 12, 1);
            chkGpuSplitEncode.Name = "chkGpuSplitEncode";
            chkGpuSplitEncode.TabIndex = 0;
            chkGpuSplitEncode.Text = "Split encode (NVENC)";
            chkGpuSplitEncode.UseVisualStyleBackColor = true;
            // 
            // chkGpuDeinterlace
            // 
            chkGpuDeinterlace.AccessibleName = "Enable hardware-accelerated deinterlacing";
            chkGpuDeinterlace.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkGpuDeinterlace.AutoSize = true;
            chkGpuDeinterlace.Margin = new System.Windows.Forms.Padding(0, 3, 0, 1);
            chkGpuDeinterlace.Name = "chkGpuDeinterlace";
            chkGpuDeinterlace.TabIndex = 1;
            chkGpuDeinterlace.Text = "GPU deinterlace";
            chkGpuDeinterlace.UseVisualStyleBackColor = true;
            // 
            // tlpGpuFlags
            // 
            tlpGpuFlags.AutoSize = true;
            tlpGpuFlags.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpGpuFlags.ColumnCount = 2;
            tlpGpuFlags.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpGpuFlags.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpGpuFlags.Controls.Add(chkGpuSplitEncode, 0, 0);
            tlpGpuFlags.Controls.Add(chkGpuDeinterlace, 1, 0);
            tlpGpuFlags.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpGpuFlags.Margin = new System.Windows.Forms.Padding(0, 1, 0, 1);
            tlpGpuFlags.Name = "tlpGpuFlags";
            tlpGpuFlags.RowCount = 1;
            tlpGpuFlags.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpGpuFlags.TabIndex = 26;
            // 
            // chkPerceptualHevc
            // 
            chkPerceptualHevc.AccessibleName = "Enable 10-bit perceptual HEVC tuning for libx265";
            chkPerceptualHevc.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkPerceptualHevc.AutoSize = true;
            chkPerceptualHevc.Margin = new System.Windows.Forms.Padding(0, 3, 16, 1);
            chkPerceptualHevc.Name = "chkPerceptualHevc";
            chkPerceptualHevc.TabIndex = 27;
            chkPerceptualHevc.Text = "Perceptual HEVC (10-bit + AQ3)";
            chkPerceptualHevc.UseVisualStyleBackColor = true;
            // 
            // chkAv1FastDecode
            // 
            chkAv1FastDecode.AccessibleName = "Enable AV1 fast decode mode for lower playback CPU usage";
            chkAv1FastDecode.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkAv1FastDecode.AutoSize = true;
            chkAv1FastDecode.Margin = new System.Windows.Forms.Padding(0, 3, 0, 1);
            chkAv1FastDecode.Name = "chkAv1FastDecode";
            chkAv1FastDecode.TabIndex = 28;
            chkAv1FastDecode.Text = "AV1 fast decode (low-power devices)";
            chkAv1FastDecode.UseVisualStyleBackColor = true;
            // 
            // chkPreventUpscale
            // 
            chkPreventUpscale.AccessibleName = "Never upscale smaller videos";
            chkPreventUpscale.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkPreventUpscale.AutoSize = true;
            chkPreventUpscale.Checked = true;
            chkPreventUpscale.CheckState = System.Windows.Forms.CheckState.Checked;
            chkPreventUpscale.Margin = new System.Windows.Forms.Padding(0, 1, 0, 0);
            chkPreventUpscale.Name = "chkPreventUpscale";
            chkPreventUpscale.TabIndex = 1;
            chkPreventUpscale.Text = "Never upscale";
            chkPreventUpscale.UseVisualStyleBackColor = true;
            // 
            // chkTwoPass
            // 
            chkTwoPass.AccessibleName = "Two-pass bitrate encoding";
            chkTwoPass.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkTwoPass.AutoSize = true;
            chkTwoPass.Margin = new System.Windows.Forms.Padding(0, 1, 0, 0);
            chkTwoPass.Name = "chkTwoPass";
            chkTwoPass.TabIndex = 1;
            chkTwoPass.Text = "2-Pass";
            chkTwoPass.UseVisualStyleBackColor = true;
            // 
            // chkHdrToneMap
            // 
            chkHdrToneMap.AccessibleName = "Auto tone-map HDR when converting to 8-bit SDR";
            chkHdrToneMap.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkHdrToneMap.AutoSize = true;
            chkHdrToneMap.Checked = true;
            chkHdrToneMap.CheckState = System.Windows.Forms.CheckState.Checked;
            chkHdrToneMap.Margin = new System.Windows.Forms.Padding(0, 4, 16, 2);
            chkHdrToneMap.Name = "chkHdrToneMap";
            chkHdrToneMap.TabIndex = 12;
            chkHdrToneMap.Text = "Auto tone-map HDR to SDR";
            chkHdrToneMap.UseVisualStyleBackColor = true;
            // 
            // chkKeepOriginalIfLarger
            // 
            chkKeepOriginalIfLarger.AccessibleName = "Keep original if output is larger";
            chkKeepOriginalIfLarger.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkKeepOriginalIfLarger.AutoSize = true;
            chkKeepOriginalIfLarger.Margin = new System.Windows.Forms.Padding(0, 4, 0, 2);
            chkKeepOriginalIfLarger.Name = "chkKeepOriginalIfLarger";
            chkKeepOriginalIfLarger.TabIndex = 13;
            chkKeepOriginalIfLarger.Text = "Keep original if output is larger";
            chkKeepOriginalIfLarger.UseVisualStyleBackColor = true;
            // 
            // lblChunkingMode
            // 
            lblChunkingMode.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblChunkingMode.AutoSize = true;
            lblChunkingMode.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            lblChunkingMode.Name = "lblChunkingMode";
            lblChunkingMode.TabIndex = 14;
            lblChunkingMode.Text = "Chunk Mode";
            // 
            // cmbChunkingMode
            // 
            cmbChunkingMode.AccessibleName = "Chunked parallel encoding strategy";
            cmbChunkingMode.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbChunkingMode.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbChunkingMode.FormattingEnabled = true;
            cmbChunkingMode.Items.AddRange(new object[]
            {
                "Off",
                "Fast Keyframe (60s+)",
                "Scene-Cut (60s+)",
                "Scene-Cut + Target Quality"
            });
            cmbChunkingMode.Margin = new System.Windows.Forms.Padding(0, 2, 16, 2);
            cmbChunkingMode.Name = "cmbChunkingMode";
            cmbChunkingMode.TabIndex = 15;
            // 
            // chkBackgroundMode
            // 
            chkBackgroundMode.AccessibleName = "Background low-heat CPU scheduling mode";
            chkBackgroundMode.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkBackgroundMode.AutoSize = true;
            chkBackgroundMode.Margin = new System.Windows.Forms.Padding(0, 4, 0, 2);
            chkBackgroundMode.Name = "chkBackgroundMode";
            chkBackgroundMode.TabIndex = 16;
            chkBackgroundMode.Text = "Background mode (low heat / reduced priority)";
            chkBackgroundMode.UseVisualStyleBackColor = true;
            // 
            // lblMp4FastStart
            // 
            lblMp4FastStart.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblMp4FastStart.AutoSize = true;
            lblMp4FastStart.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            lblMp4FastStart.Name = "lblMp4FastStart";
            lblMp4FastStart.TabIndex = 17;
            lblMp4FastStart.Text = "MP4 Layout";
            // 
            // cmbMp4FastStart
            // 
            cmbMp4FastStart.AccessibleName = "MP4 and MOV finalization layout";
            cmbMp4FastStart.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbMp4FastStart.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbMp4FastStart.FormattingEnabled = true;
            cmbMp4FastStart.Items.AddRange(new object[]
            {
                "Web FastStart (+faststart)",
                "Pre-reserved FastStart (no rewrite)",
                "Fragmented MP4 (zero rewrite)",
                "Local Standard (no rewrite)"
            });
            cmbMp4FastStart.Margin = new System.Windows.Forms.Padding(0, 1, 16, 1);
            cmbMp4FastStart.Name = "cmbMp4FastStart";
            cmbMp4FastStart.TabIndex = 17;
            // 
            // lblPerceptualMetric
            // 
            lblPerceptualMetric.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblPerceptualMetric.AutoSize = true;
            lblPerceptualMetric.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            lblPerceptualMetric.Name = "lblPerceptualMetric";
            lblPerceptualMetric.TabIndex = 18;
            lblPerceptualMetric.Text = "Quality Metric";
            // 
            // cmbPerceptualMetric
            // 
            cmbPerceptualMetric.AccessibleName = "Default perceptual quality metric";
            cmbPerceptualMetric.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbPerceptualMetric.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbPerceptualMetric.FormattingEnabled = true;
            cmbPerceptualMetric.Items.AddRange(new object[]
            {
                "Auto (XPSNR Quick / VMAF)",
                "XPSNR (Fast SIMD)",
                "VMAF (Perceptual)",
                "SSIM (Fast Fallback)"
            });
            cmbPerceptualMetric.Margin = new System.Windows.Forms.Padding(0, 1, 0, 1);
            cmbPerceptualMetric.Name = "cmbPerceptualMetric";
            cmbPerceptualMetric.TabIndex = 19;
            // 
            // lblTurboGpuBackend
            // 
            lblTurboGpuBackend.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblTurboGpuBackend.AutoSize = true;
            lblTurboGpuBackend.Margin = new System.Windows.Forms.Padding(0, 3, 8, 1);
            lblTurboGpuBackend.Name = "lblTurboGpuBackend";
            lblTurboGpuBackend.TabIndex = 20;
            lblTurboGpuBackend.Text = "Turbo GPU";
            // 
            // cmbTurboGpuBackend
            // 
            cmbTurboGpuBackend.AccessibleName = "Optional Rigaya Turbo GPU backend";
            cmbTurboGpuBackend.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbTurboGpuBackend.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbTurboGpuBackend.FormattingEnabled = true;
            cmbTurboGpuBackend.Items.AddRange(new object[]
            {
                "Off (FFmpeg default)",
                "Auto when installed (Rigaya)"
            });
            cmbTurboGpuBackend.Margin = new System.Windows.Forms.Padding(0, 0, 6, 0);
            cmbTurboGpuBackend.Name = "cmbTurboGpuBackend";
            cmbTurboGpuBackend.TabIndex = 0;
            // 
            // btnTurboGpuSetup
            // 
            btnTurboGpuSetup.AccessibleName = "Configure optional Rigaya Turbo GPU tools";
            btnTurboGpuSetup.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnTurboGpuSetup.Margin = new System.Windows.Forms.Padding(0);
            btnTurboGpuSetup.Name = "btnTurboGpuSetup";
            btnTurboGpuSetup.Size = new System.Drawing.Size(76, 23);
            btnTurboGpuSetup.TabIndex = 1;
            btnTurboGpuSetup.Text = "Setup...";
            btnTurboGpuSetup.UseVisualStyleBackColor = true;
            // 
            // tlpTurboGpuRow
            // 
            tlpTurboGpuRow.AutoSize = true;
            tlpTurboGpuRow.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpTurboGpuRow.ColumnCount = 2;
            tlpTurboGpuRow.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpTurboGpuRow.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpTurboGpuRow.Controls.Add(cmbTurboGpuBackend, 0, 0);
            tlpTurboGpuRow.Controls.Add(btnTurboGpuSetup, 1, 0);
            tlpTurboGpuRow.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpTurboGpuRow.Margin = new System.Windows.Forms.Padding(0, 1, 16, 1);
            tlpTurboGpuRow.Name = "tlpTurboGpuRow";
            tlpTurboGpuRow.RowCount = 1;
            tlpTurboGpuRow.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpTurboGpuRow.TabIndex = 21;
            // 
            // chkMultiGpuVendor
            // 
            chkMultiGpuVendor.AccessibleName = "Enable vendor multi-GPU feature for Rigaya backends";
            chkMultiGpuVendor.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkMultiGpuVendor.AutoSize = true;
            chkMultiGpuVendor.Margin = new System.Windows.Forms.Padding(0, 2, 0, 1);
            chkMultiGpuVendor.Name = "chkMultiGpuVendor";
            chkMultiGpuVendor.TabIndex = 22;
            chkMultiGpuVendor.Text = "Multi-GPU vendor mode (Parallel/Hyper/SAV)";
            chkMultiGpuVendor.UseVisualStyleBackColor = true;
            // 
            // chkTwoPassLoudnorm
            // 
            chkTwoPassLoudnorm.AccessibleName = "Two-pass EBU R128 loudness normalization";
            chkTwoPassLoudnorm.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkTwoPassLoudnorm.AutoSize = true;
            chkTwoPassLoudnorm.Margin = new System.Windows.Forms.Padding(0, 6, 0, 2);
            chkTwoPassLoudnorm.Name = "chkTwoPassLoudnorm";
            chkTwoPassLoudnorm.TabIndex = 4;
            chkTwoPassLoudnorm.Text = "2-pass loudness normalization (EBU R128, -16 LUFS)";
            chkTwoPassLoudnorm.UseVisualStyleBackColor = true;
            // 
            // label8
            // 
            label8.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label8.AutoSize = true;
            label8.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label8.Name = "label8";
            label8.TabIndex = 0;
            label8.Text = "Output Format";
            // 
            // cmbOutputFormat
            // 
            cmbOutputFormat.AccessibleName = "Output format";
            cmbOutputFormat.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbOutputFormat.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbOutputFormat.FormattingEnabled = true;
            cmbOutputFormat.Items.AddRange(new object[] { "mkv", "mp4", "mp3", "m4a", "wav", "gif" });
            cmbOutputFormat.Margin = new System.Windows.Forms.Padding(0, 2, 16, 2);
            cmbOutputFormat.Name = "cmbOutputFormat";
            cmbOutputFormat.TabIndex = 1;
            // 
            // label20
            // 
            label20.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label20.AutoSize = true;
            label20.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label20.Name = "label20";
            label20.TabIndex = 2;
            label20.Text = "Output Name";
            // 
            // cmbOutputName
            // 
            cmbOutputName.AccessibleName = "Output naming mode";
            cmbOutputName.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbOutputName.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbOutputName.FormattingEnabled = true;
            cmbOutputName.Items.AddRange(new object[] { "Append _conv suffix", "Keep name only (overwrite)" });
            cmbOutputName.Margin = new System.Windows.Forms.Padding(0, 2, 0, 2);
            cmbOutputName.Name = "cmbOutputName";
            cmbOutputName.TabIndex = 3;
            // 
            // label3
            // 
            label3.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label3.AutoSize = true;
            label3.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label3.Name = "label3";
            label3.TabIndex = 0;
            label3.Text = "Audio Codec";
            // 
            // cmbAudioCodec
            // 
            cmbAudioCodec.AccessibleName = "Audio codec";
            cmbAudioCodec.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbAudioCodec.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbAudioCodec.FormattingEnabled = true;
            cmbAudioCodec.Items.AddRange(new object[] { "", "aac", "ac3", "mp3", "copy" });
            cmbAudioCodec.Margin = new System.Windows.Forms.Padding(0, 2, 16, 2);
            cmbAudioCodec.Name = "cmbAudioCodec";
            cmbAudioCodec.TabIndex = 1;
            // 
            // label16
            // 
            label16.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label16.AutoSize = true;
            label16.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label16.Name = "label16";
            label16.TabIndex = 2;
            label16.Text = "Audio Bitrate";
            // 
            // cmbAudioBitrate
            // 
            cmbAudioBitrate.AccessibleName = "Audio bitrate";
            cmbAudioBitrate.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbAudioBitrate.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbAudioBitrate.FormattingEnabled = true;
            cmbAudioBitrate.Items.AddRange(new object[] { "", "64k", "96k", "128k", "160k", "192k", "256k", "320k" });
            cmbAudioBitrate.Margin = new System.Windows.Forms.Padding(0, 2, 0, 2);
            cmbAudioBitrate.Name = "cmbAudioBitrate";
            cmbAudioBitrate.TabIndex = 3;
            // 
            // label17
            // 
            label17.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label17.AutoSize = true;
            label17.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label17.Name = "label17";
            label17.TabIndex = 0;
            label17.Text = "Subtitles";
            // 
            // cmbSubs
            // 
            cmbSubs.AccessibleName = "Subtitles";
            cmbSubs.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbSubs.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbSubs.FormattingEnabled = true;
            cmbSubs.Items.AddRange(new object[] { "", "copy", "mov_text", "drop" });
            cmbSubs.Margin = new System.Windows.Forms.Padding(0, 2, 0, 2);
            cmbSubs.Name = "cmbSubs";
            cmbSubs.TabIndex = 1;
            // 
            // lblSubtitleHint
            // 
            lblSubtitleHint.AutoSize = true;
            lblSubtitleHint.Font = new System.Drawing.Font("Segoe UI", 8.5F);
            lblSubtitleHint.Margin = new System.Windows.Forms.Padding(0, 8, 0, 0);
            lblSubtitleHint.Name = "lblSubtitleHint";
            lblSubtitleHint.TabIndex = 2;
            lblSubtitleHint.Text = "MKV keeps text and bitmap subtitles with copy. MP4 supports mov_text for text subtitles, or drop to omit subtitle streams.";
            // 
            // label18
            // 
            label18.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label18.AutoSize = true;
            label18.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label18.Name = "label18";
            label18.TabIndex = 4;
            label18.Text = "Trim Start";
            // 
            // txtTrimStart
            // 
            txtTrimStart.AccessibleName = "Trim start time";
            txtTrimStart.Dock = System.Windows.Forms.DockStyle.Fill;
            txtTrimStart.Margin = new System.Windows.Forms.Padding(0, 2, 16, 2);
            txtTrimStart.Name = "txtTrimStart";
            txtTrimStart.PlaceholderText = "e.g. 0:15 or 15";
            txtTrimStart.TabIndex = 5;
            // 
            // label19
            // 
            label19.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label19.AutoSize = true;
            label19.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            label19.Name = "label19";
            label19.TabIndex = 6;
            label19.Text = "Trim End";
            // 
            // txtTrimEnd
            // 
            txtTrimEnd.AccessibleName = "Trim end time";
            txtTrimEnd.Dock = System.Windows.Forms.DockStyle.Fill;
            txtTrimEnd.Margin = new System.Windows.Forms.Padding(0, 2, 0, 2);
            txtTrimEnd.Name = "txtTrimEnd";
            txtTrimEnd.PlaceholderText = "e.g. 1:30 or 90";
            txtTrimEnd.TabIndex = 7;
            // 
            // lblWorkerConcurrency
            // 
            lblWorkerConcurrency.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblWorkerConcurrency.AutoSize = true;
            lblWorkerConcurrency.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            lblWorkerConcurrency.Name = "lblWorkerConcurrency";
            lblWorkerConcurrency.TabIndex = 8;
            lblWorkerConcurrency.Text = "Workers";
            // 
            // cmbWorkerConcurrency
            // 
            cmbWorkerConcurrency.AccessibleName = "Concurrent conversion workers";
            cmbWorkerConcurrency.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbWorkerConcurrency.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbWorkerConcurrency.FormattingEnabled = true;
            cmbWorkerConcurrency.Items.AddRange(new object[] { "Auto", "1", "2", "3", "4" });
            cmbWorkerConcurrency.Margin = new System.Windows.Forms.Padding(0, 0, 6, 0);
            cmbWorkerConcurrency.Name = "cmbWorkerConcurrency";
            cmbWorkerConcurrency.TabIndex = 0;
            // 
            // btnBenchmarkWorkers
            // 
            btnBenchmarkWorkers.AccessibleName = "Benchmark optimal parallel worker count";
            btnBenchmarkWorkers.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnBenchmarkWorkers.Margin = new System.Windows.Forms.Padding(0);
            btnBenchmarkWorkers.Name = "btnBenchmarkWorkers";
            btnBenchmarkWorkers.Size = new System.Drawing.Size(92, 23);
            btnBenchmarkWorkers.TabIndex = 1;
            btnBenchmarkWorkers.Text = "Benchmark...";
            btnBenchmarkWorkers.UseVisualStyleBackColor = true;
            // 
            // tlpWorkerRow
            // 
            tlpWorkerRow.AutoSize = true;
            tlpWorkerRow.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpWorkerRow.ColumnCount = 2;
            tlpWorkerRow.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpWorkerRow.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpWorkerRow.Controls.Add(cmbWorkerConcurrency, 0, 0);
            tlpWorkerRow.Controls.Add(btnBenchmarkWorkers, 1, 0);
            tlpWorkerRow.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpWorkerRow.Margin = new System.Windows.Forms.Padding(0, 1, 16, 1);
            tlpWorkerRow.Name = "tlpWorkerRow";
            tlpWorkerRow.RowCount = 1;
            tlpWorkerRow.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpWorkerRow.TabIndex = 9;
            // 
            // lblHwPipeline
            // 
            lblHwPipeline.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblHwPipeline.AutoSize = true;
            lblHwPipeline.Margin = new System.Windows.Forms.Padding(0, 4, 8, 2);
            lblHwPipeline.Name = "lblHwPipeline";
            lblHwPipeline.TabIndex = 10;
            lblHwPipeline.Text = "HW Decode";
            // 
            // cmbHwPipeline
            // 
            cmbHwPipeline.AccessibleName = "Hardware acceleration pipeline";
            cmbHwPipeline.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbHwPipeline.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbHwPipeline.FormattingEnabled = true;
            cmbHwPipeline.Items.AddRange(new object[] { "Auto (GPU decode when possible)", "CPU decode only" });
            cmbHwPipeline.Margin = new System.Windows.Forms.Padding(0, 2, 0, 2);
            cmbHwPipeline.Name = "cmbHwPipeline";
            cmbHwPipeline.TabIndex = 11;
            // 
            // label21
            // 
            label21.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label21.AutoSize = true;
            label21.Margin = new System.Windows.Forms.Padding(0, 4, 8, 4);
            label21.Name = "label21";
            label21.TabIndex = 0;
            label21.Text = "Extra Args";
            // 
            // txtExtraArgs
            // 
            txtExtraArgs.AccessibleName = "Extra FFmpeg arguments";
            txtExtraArgs.Dock = System.Windows.Forms.DockStyle.Fill;
            txtExtraArgs.Margin = new System.Windows.Forms.Padding(0, 2, 0, 4);
            txtExtraArgs.Name = "txtExtraArgs";
            txtExtraArgs.PlaceholderText = "e.g. -movflags +faststart -map 0";
            txtExtraArgs.TabIndex = 1;
            // 
            // labelQuickFlags
            // 
            labelQuickFlags.Anchor = System.Windows.Forms.AnchorStyles.Left;
            labelQuickFlags.AutoSize = true;
            labelQuickFlags.Margin = new System.Windows.Forms.Padding(0, 4, 8, 4);
            labelQuickFlags.Name = "labelQuickFlags";
            labelQuickFlags.TabIndex = 2;
            labelQuickFlags.Text = "Quick Flags";
            // 
            // btnFlagFaststart
            // 
            btnFlagFaststart.AccessibleName = "Toggle faststart MOOV atom flag";
            btnFlagFaststart.AutoSize = true;
            btnFlagFaststart.Margin = new System.Windows.Forms.Padding(0, 0, 6, 4);
            btnFlagFaststart.Name = "btnFlagFaststart";
            btnFlagFaststart.Padding = new System.Windows.Forms.Padding(6, 2, 6, 2);
            btnFlagFaststart.Size = new System.Drawing.Size(84, 25);
            btnFlagFaststart.TabIndex = 0;
            btnFlagFaststart.Text = "+faststart";
            btnFlagFaststart.UseVisualStyleBackColor = true;
            // 
            // btnFlagNoAudio
            // 
            btnFlagNoAudio.AccessibleName = "Toggle remove audio flag -an";
            btnFlagNoAudio.AutoSize = true;
            btnFlagNoAudio.Margin = new System.Windows.Forms.Padding(0, 0, 6, 4);
            btnFlagNoAudio.Name = "btnFlagNoAudio";
            btnFlagNoAudio.Padding = new System.Windows.Forms.Padding(6, 2, 6, 2);
            btnFlagNoAudio.Size = new System.Drawing.Size(110, 25);
            btnFlagNoAudio.TabIndex = 1;
            btnFlagNoAudio.Text = "No Audio (-an)";
            btnFlagNoAudio.UseVisualStyleBackColor = true;
            // 
            // btnFlagNoVideo
            // 
            btnFlagNoVideo.AccessibleName = "Toggle remove video flag -vn";
            btnFlagNoVideo.AutoSize = true;
            btnFlagNoVideo.Margin = new System.Windows.Forms.Padding(0, 0, 6, 4);
            btnFlagNoVideo.Name = "btnFlagNoVideo";
            btnFlagNoVideo.Padding = new System.Windows.Forms.Padding(6, 2, 6, 2);
            btnFlagNoVideo.Size = new System.Drawing.Size(110, 25);
            btnFlagNoVideo.TabIndex = 2;
            btnFlagNoVideo.Text = "No Video (-vn)";
            btnFlagNoVideo.UseVisualStyleBackColor = true;
            // 
            // btnFlagMapAll
            // 
            btnFlagMapAll.AccessibleName = "Toggle map all streams flag -map 0";
            btnFlagMapAll.AutoSize = true;
            btnFlagMapAll.Margin = new System.Windows.Forms.Padding(0, 0, 6, 4);
            btnFlagMapAll.Name = "btnFlagMapAll";
            btnFlagMapAll.Padding = new System.Windows.Forms.Padding(6, 2, 6, 2);
            btnFlagMapAll.Size = new System.Drawing.Size(116, 25);
            btnFlagMapAll.TabIndex = 3;
            btnFlagMapAll.Text = "Map All (-map 0)";
            btnFlagMapAll.UseVisualStyleBackColor = true;
            // 
            // btnFlagDeinterlace
            // 
            btnFlagDeinterlace.AccessibleName = "Toggle deinterlace filter -vf yadif";
            btnFlagDeinterlace.AutoSize = true;
            btnFlagDeinterlace.Margin = new System.Windows.Forms.Padding(0, 0, 6, 4);
            btnFlagDeinterlace.Name = "btnFlagDeinterlace";
            btnFlagDeinterlace.Padding = new System.Windows.Forms.Padding(6, 2, 6, 2);
            btnFlagDeinterlace.Size = new System.Drawing.Size(146, 25);
            btnFlagDeinterlace.TabIndex = 4;
            btnFlagDeinterlace.Text = "Deinterlace (-vf yadif)";
            btnFlagDeinterlace.UseVisualStyleBackColor = true;
            // 
            // btnFlagDenoise
            // 
            btnFlagDenoise.AccessibleName = "Toggle light video denoise filter";
            btnFlagDenoise.AutoSize = true;
            btnFlagDenoise.Margin = new System.Windows.Forms.Padding(0, 0, 6, 4);
            btnFlagDenoise.Name = "btnFlagDenoise";
            btnFlagDenoise.Padding = new System.Windows.Forms.Padding(6, 2, 6, 2);
            btnFlagDenoise.Size = new System.Drawing.Size(112, 25);
            btnFlagDenoise.TabIndex = 5;
            btnFlagDenoise.Text = "Light Denoise";
            btnFlagDenoise.UseVisualStyleBackColor = true;
            // 
            // btnFlagFilmGrain
            // 
            btnFlagFilmGrain.AccessibleName = "Toggle SVT-AV1 film grain synthesis";
            btnFlagFilmGrain.AutoSize = true;
            btnFlagFilmGrain.Margin = new System.Windows.Forms.Padding(0, 0, 6, 4);
            btnFlagFilmGrain.Name = "btnFlagFilmGrain";
            btnFlagFilmGrain.Padding = new System.Windows.Forms.Padding(6, 2, 6, 2);
            btnFlagFilmGrain.Size = new System.Drawing.Size(116, 25);
            btnFlagFilmGrain.TabIndex = 6;
            btnFlagFilmGrain.Text = "AV1 Film Grain";
            btnFlagFilmGrain.UseVisualStyleBackColor = true;
            // 
            // btnFlagStereo
            // 
            btnFlagStereo.AccessibleName = "Toggle stereo two-channel audio downmix";
            btnFlagStereo.AutoSize = true;
            btnFlagStereo.Margin = new System.Windows.Forms.Padding(0, 0, 0, 4);
            btnFlagStereo.Name = "btnFlagStereo";
            btnFlagStereo.Padding = new System.Windows.Forms.Padding(6, 2, 6, 2);
            btnFlagStereo.Size = new System.Drawing.Size(108, 25);
            btnFlagStereo.TabIndex = 7;
            btnFlagStereo.Text = "Stereo (2ch)";
            btnFlagStereo.UseVisualStyleBackColor = true;
            // 
            // labelAdvPreview
            // 
            labelAdvPreview.Anchor = System.Windows.Forms.AnchorStyles.Left;
            labelAdvPreview.AutoSize = true;
            labelAdvPreview.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
            labelAdvPreview.Name = "labelAdvPreview";
            labelAdvPreview.TabIndex = 4;
            labelAdvPreview.Text = "Live Command Preview";
            // 
            // txtAdvancedCommandPreview
            // 
            txtAdvancedCommandPreview.AccessibleName = "Live FFmpeg command preview";
            txtAdvancedCommandPreview.DetectUrls = false;
            txtAdvancedCommandPreview.Dock = System.Windows.Forms.DockStyle.Fill;
            txtAdvancedCommandPreview.Font = new System.Drawing.Font("Consolas", 8.5F);
            txtAdvancedCommandPreview.Margin = new System.Windows.Forms.Padding(0);
            txtAdvancedCommandPreview.Name = "txtAdvancedCommandPreview";
            txtAdvancedCommandPreview.ReadOnly = true;
            txtAdvancedCommandPreview.TabIndex = 5;
            txtAdvancedCommandPreview.Text = "";
            // 
            // btnCopyCommand
            // 
            btnCopyCommand.Margin = new System.Windows.Forms.Padding(0, 0, 8, 0);
            btnCopyCommand.Name = "btnCopyCommand";
            btnCopyCommand.Size = new System.Drawing.Size(130, 26);
            btnCopyCommand.TabIndex = 0;
            btnCopyCommand.Text = "&Copy Command";
            btnCopyCommand.UseVisualStyleBackColor = true;
            // 
            // btnOpenLastLog
            // 
            btnOpenLastLog.Margin = new System.Windows.Forms.Padding(0);
            btnOpenLastLog.Name = "btnOpenLastLog";
            btnOpenLastLog.Size = new System.Drawing.Size(130, 26);
            btnOpenLastLog.TabIndex = 1;
            btnOpenLastLog.Text = "Open Last &Log";
            btnOpenLastLog.UseVisualStyleBackColor = true;
            // 
            // label23
            // 
            label23.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label23.AutoSize = true;
            label23.Margin = new System.Windows.Forms.Padding(0, 2, 0, 2);
            label23.Name = "label23";
            label23.TabIndex = 1;
            label23.Text = "Command (what will actually run)";
            // 
            // txtCommandLine
            // 
            txtCommandLine.AccessibleName = "FFmpeg command preview";
            txtCommandLine.DetectUrls = false;
            txtCommandLine.Dock = System.Windows.Forms.DockStyle.Fill;
            txtCommandLine.Font = new System.Drawing.Font("Consolas", 8.5F);
            txtCommandLine.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            txtCommandLine.Name = "txtCommandLine";
            txtCommandLine.ReadOnly = true;
            txtCommandLine.TabIndex = 2;
            txtCommandLine.Text = "";
            // 
            // label22
            // 
            label22.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label22.AutoSize = true;
            label22.Margin = new System.Windows.Forms.Padding(0, 0, 0, 2);
            label22.Name = "label22";
            label22.TabIndex = 3;
            label22.Text = "Live Log (each job is also saved to %APPDATA%\\AliHaFFMPEG\\logs)";
            // 
            // txtLog
            // 
            txtLog.AccessibleName = "FFmpeg live log";
            txtLog.DetectUrls = false;
            txtLog.Dock = System.Windows.Forms.DockStyle.Fill;
            txtLog.Font = new System.Drawing.Font("Consolas", 8.5F);
            txtLog.Margin = new System.Windows.Forms.Padding(0);
            txtLog.Name = "txtLog";
            txtLog.ReadOnly = true;
            txtLog.TabIndex = 4;
            txtLog.Text = "No conversion log yet. Select a file and click Convert to see live ffmpeg output here.";
            // 
            // lblPresetInfo
            // 
            lblPresetInfo.AutoSize = true;
            lblPresetInfo.Dock = System.Windows.Forms.DockStyle.Fill;
            lblPresetInfo.Font = new System.Drawing.Font("Segoe UI", 8.75F, System.Drawing.FontStyle.Bold);
            lblPresetInfo.Margin = new System.Windows.Forms.Padding(0, 0, 0, 2);
            lblPresetInfo.Name = "lblPresetInfo";
            lblPresetInfo.TabIndex = 0;
            lblPresetInfo.Text = "";
            // 
            // lblCodecInfo
            // 
            lblCodecInfo.AutoSize = true;
            lblCodecInfo.Dock = System.Windows.Forms.DockStyle.Fill;
            lblCodecInfo.Font = new System.Drawing.Font("Segoe UI", 8.5F);
            lblCodecInfo.Margin = new System.Windows.Forms.Padding(0, 0, 0, 2);
            lblCodecInfo.Name = "lblCodecInfo";
            lblCodecInfo.TabIndex = 1;
            lblCodecInfo.Text = "";
            // 
            // lblWarnings
            // 
            lblWarnings.AutoSize = true;
            lblWarnings.Dock = System.Windows.Forms.DockStyle.Fill;
            lblWarnings.Font = new System.Drawing.Font("Segoe UI", 8.75F, System.Drawing.FontStyle.Bold);
            lblWarnings.Margin = new System.Windows.Forms.Padding(0);
            lblWarnings.Name = "lblWarnings";
            lblWarnings.TabIndex = 2;
            lblWarnings.Text = "";
            lblWarnings.Visible = false;
            // 
            // progressBar1
            // 
            progressBar1.AccessibleName = "Conversion progress";
            progressBar1.Dock = System.Windows.Forms.DockStyle.Fill;
            progressBar1.Margin = new System.Windows.Forms.Padding(0, 0, 0, 4);
            progressBar1.Name = "progressBar1";
            progressBar1.Size = new System.Drawing.Size(800, 8);
            progressBar1.TabIndex = 0;
            // 
            // lblProgress
            // 
            lblProgress.AutoSize = true;
            lblProgress.Dock = System.Windows.Forms.DockStyle.Fill;
            lblProgress.Margin = new System.Windows.Forms.Padding(0, 2, 12, 0);
            lblProgress.Name = "lblProgress";
            lblProgress.TabIndex = 1;
            lblProgress.Text = "";
            lblProgress.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // chkNotify
            // 
            chkNotify.Anchor = System.Windows.Forms.AnchorStyles.Right;
            chkNotify.AutoSize = true;
            chkNotify.Margin = new System.Windows.Forms.Padding(0, 2, 12, 0);
            chkNotify.Name = "chkNotify";
            chkNotify.TabIndex = 2;
            chkNotify.Text = "Show message when done";
            chkNotify.UseVisualStyleBackColor = true;
            // 
            // chkShutdown
            // 
            chkShutdown.Anchor = System.Windows.Forms.AnchorStyles.Right;
            chkShutdown.AutoSize = true;
            chkShutdown.Margin = new System.Windows.Forms.Padding(0, 2, 0, 0);
            chkShutdown.Name = "chkShutdown";
            chkShutdown.TabIndex = 3;
            chkShutdown.Text = "Shut down PC when done";
            chkShutdown.UseVisualStyleBackColor = true;
            // 
            // event wiring
            // 
            txtPresetFilter.TextChanged += txtPresetFilter_TextChanged;
            lstBuiltInPresets.SelectedIndexChanged += lstBuiltInPresets_SelectedIndexChanged;
            lstBuiltInPresets.DrawItem += lstBuiltInPresets_DrawItem;
            cmbSavedPresets.SelectedIndexChanged += cmbSavedPresets_SelectedIndexChanged;
            btnSavePreset.Click += btnSavePreset_Click;
            btnDeletePreset.Click += btnDeletePreset_Click;
            btnBrowsePresets.Click += btnBrowsePresets_Click;
            btnAddFiles.Click += btnAddFiles_Click;
            btnRemoveSelected.Click += btnRemoveSelected_Click;
            btnRetryFailed.Click += btnRetryFailed_Click;
            btnClearQueue.Click += btnClearQueue_Click;
            btnRepairMedia.Click += btnRepairMedia_Click;
            btnRepairBroken.Click += btnRepairBroken_Click;
            btnAbout.Click += btnAbout_Click;
            btnConvert.Click += btnConvert_Click;
            txtFilePath.TextChanged += txtFilePath_TextChanged;
            btnSelectFile.Click += btnSelectFile_Click;
            btnQueueFile.Click += btnQueueFile_Click;
            txtDestFolder.TextChanged += txtDestFolder_TextChanged;
            btnSelectDestFolder.Click += btnSelectDestFolder_Click;
            btnOpenOutput.Click += btnOpenOutput_Click;
            lstQueue.DragEnter += MainForm_DragEnter;
            lstQueue.DragDrop += MainForm_DragDrop;
            lstQueue.SizeChanged += lstQueue_SizeChanged;
            lstQueue.ClientSizeChanged += lstQueue_SizeChanged;
            lstQueue.KeyDown += lstQueue_KeyDown;
            lblQueueEmpty.DragEnter += MainForm_DragEnter;
            lblQueueEmpty.DragDrop += MainForm_DragDrop;
            lblQueueEmpty.Click += lblQueueEmpty_Click;
            pnlQueueHost.DragEnter += MainForm_DragEnter;
            pnlQueueHost.DragDrop += MainForm_DragDrop;
            pnlQueueCard.DragEnter += MainForm_DragEnter;
            pnlQueueCard.DragDrop += MainForm_DragDrop;
            cmbVideoCodec.SelectedIndexChanged += SettingChanged;
            cmbQualityMode.SelectedIndexChanged += SettingChanged;
            cmbTargetQuality.SelectedIndexChanged += SettingChanged;
            chkPreventUpscale.CheckedChanged += SettingChanged;
            chkTwoPass.CheckedChanged += SettingChanged;
            cmbCrf.SelectedIndexChanged += SettingChanged;
            txtVideoBitrate.TextChanged += SettingChanged;
            txtTargetSizeMB.TextChanged += SettingChanged;
            cmbPreset.SelectedIndexChanged += SettingChanged;
            cmbScale.SelectedIndexChanged += SettingChanged;
            cmbFps.SelectedIndexChanged += SettingChanged;
            cmbPixFormat.SelectedIndexChanged += SettingChanged;
            cmbProfile.SelectedIndexChanged += SettingChanged;
            cmbLevel.SelectedIndexChanged += SettingChanged;
            cmbTune.SelectedIndexChanged += SettingChanged;
            cmbOutputFormat.SelectedIndexChanged += SettingChanged;
            cmbOutputName.SelectedIndexChanged += SettingChanged;
            cmbAudioCodec.SelectedIndexChanged += SettingChanged;
            cmbAudioBitrate.SelectedIndexChanged += SettingChanged;
            cmbSubs.SelectedIndexChanged += SettingChanged;
            txtTrimStart.TextChanged += SettingChanged;
            txtTrimEnd.TextChanged += SettingChanged;
            txtExtraArgs.TextChanged += SettingChanged;
            cmbWorkerConcurrency.SelectedIndexChanged += cmbWorkerConcurrency_SelectedIndexChanged;
            btnBenchmarkWorkers.Click += btnBenchmarkWorkers_Click;
            cmbHwPipeline.SelectedIndexChanged += cmbHwPipeline_SelectedIndexChanged;
            chkHdrToneMap.CheckedChanged += chkHdrToneMap_CheckedChanged;
            chkKeepOriginalIfLarger.CheckedChanged += chkKeepOriginalIfLarger_CheckedChanged;
            cmbChunkingMode.SelectedIndexChanged += cmbChunkingMode_SelectedIndexChanged;
            chkBackgroundMode.CheckedChanged += chkBackgroundMode_CheckedChanged;
            cmbGpuQuality.SelectedIndexChanged += cmbGpuQuality_SelectedIndexChanged;
            chkGpuSplitEncode.CheckedChanged += chkGpuSplitEncode_CheckedChanged;
            chkGpuDeinterlace.CheckedChanged += chkGpuDeinterlace_CheckedChanged;
            chkPerceptualHevc.CheckedChanged += chkPerceptualHevc_CheckedChanged;
            chkAv1FastDecode.CheckedChanged += chkAv1FastDecode_CheckedChanged;
            cmbMp4FastStart.SelectedIndexChanged += cmbMp4FastStart_SelectedIndexChanged;
            cmbPerceptualMetric.SelectedIndexChanged += cmbPerceptualMetric_SelectedIndexChanged;
            cmbTurboGpuBackend.SelectedIndexChanged += cmbTurboGpuBackend_SelectedIndexChanged;
            btnTurboGpuSetup.Click += btnTurboGpuSetup_Click;
            chkMultiGpuVendor.CheckedChanged += chkMultiGpuVendor_CheckedChanged;
            chkTwoPassLoudnorm.CheckedChanged += SettingChanged;
            btnFlagFaststart.Click += (_, _) => ToggleQuickFlag("-movflags +faststart");
            btnFlagNoAudio.Click += (_, _) => ToggleQuickFlag("-an");
            btnFlagNoVideo.Click += (_, _) => ToggleQuickFlag("-vn");
            btnFlagMapAll.Click += (_, _) => ToggleQuickFlag("-map 0");
            btnFlagDeinterlace.Click += (_, _) => ToggleQuickFlag("-vf yadif");
            btnFlagDenoise.Click += (_, _) => ToggleQuickFlag("-vf hqdn3d=1.5:1.5:6:6");
            btnFlagFilmGrain.Click += (_, _) => ToggleQuickFlag("-svtav1-params film-grain=8");
            btnFlagStereo.Click += (_, _) => ToggleQuickFlag("-ac 2");
            btnCopyCommand.Click += btnCopyCommand_Click;
            btnOpenLastLog.Click += btnOpenLastLog_Click;
            btnSmartAnalyze.Click += btnSmartAnalyze_Click;
            btnClearOverrides.Click += btnClearOverrides_Click;
            // 
            // tlpSavedRow
            // 
            tlpSavedRow.AutoSize = true;
            tlpSavedRow.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpSavedRow.ColumnCount = 3;
            tlpSavedRow.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpSavedRow.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSavedRow.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSavedRow.Controls.Add(cmbSavedPresets, 0, 0);
            tlpSavedRow.Controls.Add(btnSavePreset, 1, 0);
            tlpSavedRow.Controls.Add(btnDeletePreset, 2, 0);
            tlpSavedRow.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpSavedRow.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            tlpSavedRow.Name = "tlpSavedRow";
            tlpSavedRow.RowCount = 1;
            tlpSavedRow.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSavedRow.TabIndex = 3;
            // 
            // tlpBuiltInHeader
            // 
            tlpBuiltInHeader.AutoSize = true;
            tlpBuiltInHeader.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpBuiltInHeader.ColumnCount = 2;
            tlpBuiltInHeader.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpBuiltInHeader.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpBuiltInHeader.Controls.Add(label13, 0, 0);
            tlpBuiltInHeader.Controls.Add(lblPresetModified, 1, 0);
            tlpBuiltInHeader.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpBuiltInHeader.Margin = new System.Windows.Forms.Padding(0);
            tlpBuiltInHeader.Name = "tlpBuiltInHeader";
            tlpBuiltInHeader.RowCount = 1;
            tlpBuiltInHeader.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpBuiltInHeader.TabIndex = 4;
            // 
            // tlpSidebar
            // 
            tlpSidebar.ColumnCount = 1;
            tlpSidebar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpSidebar.Controls.Add(lblSidebarTitle, 0, 0);
            tlpSidebar.Controls.Add(txtPresetFilter, 0, 1);
            tlpSidebar.Controls.Add(label11, 0, 2);
            tlpSidebar.Controls.Add(tlpSavedRow, 0, 3);
            tlpSidebar.Controls.Add(tlpBuiltInHeader, 0, 4);
            tlpSidebar.Controls.Add(lstBuiltInPresets, 0, 5);
            tlpSidebar.Controls.Add(btnBrowsePresets, 0, 6);
            tlpSidebar.Controls.Add(lblHwHint, 0, 7);
            tlpSidebar.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpSidebar.Name = "tlpSidebar";
            tlpSidebar.RowCount = 8;
            tlpSidebar.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSidebar.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSidebar.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSidebar.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSidebar.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSidebar.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpSidebar.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSidebar.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSidebar.TabIndex = 0;
            // 
            // pnlSidebar
            // 
            pnlSidebar.Controls.Add(tlpSidebar);
            pnlSidebar.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlSidebar.Margin = new System.Windows.Forms.Padding(0, 0, 8, 0);
            pnlSidebar.Name = "pnlSidebar";
            pnlSidebar.Padding = new System.Windows.Forms.Padding(10);
            pnlSidebar.TabIndex = 0;
            // 
            // tlpToolbar
            // 
            tlpToolbar.AutoSize = true;
            tlpToolbar.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpToolbar.ColumnCount = 8;
            tlpToolbar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpToolbar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpToolbar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpToolbar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpToolbar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpToolbar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpToolbar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpToolbar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpToolbar.Controls.Add(btnAddFiles, 0, 0);
            tlpToolbar.Controls.Add(btnRemoveSelected, 1, 0);
            tlpToolbar.Controls.Add(btnRetryFailed, 2, 0);
            tlpToolbar.Controls.Add(btnClearQueue, 3, 0);
            tlpToolbar.Controls.Add(btnRepairMedia, 5, 0);
            tlpToolbar.Controls.Add(btnAbout, 6, 0);
            tlpToolbar.Controls.Add(btnConvert, 7, 0);
            tlpToolbar.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpToolbar.Name = "tlpToolbar";
            tlpToolbar.RowCount = 1;
            tlpToolbar.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpToolbar.TabIndex = 0;
            // 
            // pnlTopBar
            // 
            pnlTopBar.AutoSize = true;
            pnlTopBar.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            pnlTopBar.Controls.Add(tlpToolbar);
            pnlTopBar.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlTopBar.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            pnlTopBar.Name = "pnlTopBar";
            pnlTopBar.TabIndex = 0;
            // 
            // tlpIoBar
            // 
            tlpIoBar.AutoSize = true;
            tlpIoBar.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpIoBar.ColumnCount = 8;
            tlpIoBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpIoBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tlpIoBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpIoBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpIoBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpIoBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tlpIoBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpIoBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpIoBar.Controls.Add(label9, 0, 0);
            tlpIoBar.Controls.Add(txtFilePath, 1, 0);
            tlpIoBar.Controls.Add(btnSelectFile, 2, 0);
            tlpIoBar.Controls.Add(btnQueueFile, 3, 0);
            tlpIoBar.Controls.Add(label12, 4, 0);
            tlpIoBar.Controls.Add(txtDestFolder, 5, 0);
            tlpIoBar.Controls.Add(btnSelectDestFolder, 6, 0);
            tlpIoBar.Controls.Add(btnOpenOutput, 7, 0);
            tlpIoBar.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpIoBar.Name = "tlpIoBar";
            tlpIoBar.RowCount = 1;
            tlpIoBar.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpIoBar.TabIndex = 0;
            // 
            // pnlIoBar
            // 
            pnlIoBar.AutoSize = true;
            pnlIoBar.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            pnlIoBar.Controls.Add(tlpIoBar);
            pnlIoBar.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlIoBar.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            pnlIoBar.Name = "pnlIoBar";
            pnlIoBar.Padding = new System.Windows.Forms.Padding(8, 6, 8, 6);
            pnlIoBar.TabIndex = 1;
            // 
            // tlpQueueHeader
            // 
            tlpQueueHeader.AutoSize = true;
            tlpQueueHeader.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpQueueHeader.ColumnCount = 4;
            tlpQueueHeader.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpQueueHeader.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpQueueHeader.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpQueueHeader.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpQueueHeader.Controls.Add(labelQueue, 0, 0);
            tlpQueueHeader.Controls.Add(lblQueueCount, 1, 0);
            tlpQueueHeader.Controls.Add(btnSmartAnalyze, 2, 0);
            tlpQueueHeader.Controls.Add(btnClearOverrides, 3, 0);
            tlpQueueHeader.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpQueueHeader.Margin = new System.Windows.Forms.Padding(8, 6, 8, 4);
            tlpQueueHeader.Name = "tlpQueueHeader";
            tlpQueueHeader.RowCount = 1;
            tlpQueueHeader.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpQueueHeader.TabIndex = 0;
            // 
            // pnlQueueHost
            // 
            pnlQueueHost.AllowDrop = true;
            pnlQueueHost.Controls.Add(lblQueueEmpty);
            pnlQueueHost.Controls.Add(lstQueue);
            pnlQueueHost.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlQueueHost.Margin = new System.Windows.Forms.Padding(0);
            pnlQueueHost.Name = "pnlQueueHost";
            pnlQueueHost.TabIndex = 1;
            // 
            // pnlMediaFooter
            // 
            pnlMediaFooter.AutoSize = true;
            pnlMediaFooter.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            pnlMediaFooter.Controls.Add(lblMediaInfo);
            pnlMediaFooter.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlMediaFooter.Margin = new System.Windows.Forms.Padding(0);
            pnlMediaFooter.Name = "pnlMediaFooter";
            pnlMediaFooter.Padding = new System.Windows.Forms.Padding(8, 4, 8, 4);
            pnlMediaFooter.TabIndex = 2;
            // 
            // lblRepairAlert
            // 
            lblRepairAlert.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblRepairAlert.AutoSize = true;
            lblRepairAlert.Font = new System.Drawing.Font("Segoe UI", 8.5F, System.Drawing.FontStyle.Bold);
            lblRepairAlert.Margin = new System.Windows.Forms.Padding(0, 2, 8, 2);
            lblRepairAlert.Name = "lblRepairAlert";
            lblRepairAlert.TabIndex = 0;
            lblRepairAlert.Text = "";
            // 
            // btnRepairBroken
            // 
            btnRepairBroken.AccessibleName = "Repair corrupted queued files";
            btnRepairBroken.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnRepairBroken.Margin = new System.Windows.Forms.Padding(0);
            btnRepairBroken.Name = "btnRepairBroken";
            btnRepairBroken.Size = new System.Drawing.Size(124, 24);
            btnRepairBroken.TabIndex = 1;
            btnRepairBroken.Text = "Repair &Broken...";
            btnRepairBroken.UseVisualStyleBackColor = true;
            // 
            // tlpRepairAlert
            // 
            tlpRepairAlert.AutoSize = true;
            tlpRepairAlert.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpRepairAlert.ColumnCount = 2;
            tlpRepairAlert.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpRepairAlert.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpRepairAlert.Controls.Add(lblRepairAlert, 0, 0);
            tlpRepairAlert.Controls.Add(btnRepairBroken, 1, 0);
            tlpRepairAlert.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpRepairAlert.Name = "tlpRepairAlert";
            tlpRepairAlert.RowCount = 1;
            tlpRepairAlert.RowStyles.Add(new System.Windows.Forms.RowStyle());
            // 
            // pnlRepairAlert
            // 
            pnlRepairAlert.AutoSize = true;
            pnlRepairAlert.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            pnlRepairAlert.Controls.Add(tlpRepairAlert);
            pnlRepairAlert.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlRepairAlert.Margin = new System.Windows.Forms.Padding(0);
            pnlRepairAlert.Name = "pnlRepairAlert";
            pnlRepairAlert.Padding = new System.Windows.Forms.Padding(8, 4, 8, 4);
            pnlRepairAlert.TabIndex = 3;
            pnlRepairAlert.Visible = false;
            // 
            // tlpQueueCard
            // 
            tlpQueueCard.ColumnCount = 1;
            tlpQueueCard.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpQueueCard.Controls.Add(tlpQueueHeader, 0, 0);
            tlpQueueCard.Controls.Add(pnlQueueHost, 0, 1);
            tlpQueueCard.Controls.Add(pnlMediaFooter, 0, 2);
            tlpQueueCard.Controls.Add(pnlRepairAlert, 0, 3);
            tlpQueueCard.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpQueueCard.Name = "tlpQueueCard";
            tlpQueueCard.RowCount = 4;
            tlpQueueCard.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpQueueCard.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpQueueCard.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpQueueCard.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpQueueCard.TabIndex = 0;
            // 
            // pnlQueueCard
            // 
            pnlQueueCard.AllowDrop = true;
            pnlQueueCard.Controls.Add(tlpQueueCard);
            pnlQueueCard.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlQueueCard.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            pnlQueueCard.Name = "pnlQueueCard";
            pnlQueueCard.Padding = new System.Windows.Forms.Padding(1);
            pnlQueueCard.TabIndex = 2;
            // 
            // tlpInspectorHeader
            // 
            tlpInspectorHeader.AutoSize = true;
            tlpInspectorHeader.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpInspectorHeader.ColumnCount = 2;
            tlpInspectorHeader.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpInspectorHeader.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpInspectorHeader.Controls.Add(lblInspectorTitle, 0, 0);
            tlpInspectorHeader.Controls.Add(lblActiveSummary, 1, 0);
            tlpInspectorHeader.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpInspectorHeader.Margin = new System.Windows.Forms.Padding(0);
            tlpInspectorHeader.Name = "tlpInspectorHeader";
            tlpInspectorHeader.Padding = new System.Windows.Forms.Padding(8, 5, 8, 5);
            tlpInspectorHeader.RowCount = 1;
            tlpInspectorHeader.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpInspectorHeader.TabIndex = 0;
            // 
            // tlpProfileLevel
            // 
            tlpProfileLevel.AutoSize = true;
            tlpProfileLevel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpProfileLevel.ColumnCount = 3;
            tlpProfileLevel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 60F));
            tlpProfileLevel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpProfileLevel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 40F));
            tlpProfileLevel.Controls.Add(cmbProfile, 0, 0);
            tlpProfileLevel.Controls.Add(label10, 1, 0);
            tlpProfileLevel.Controls.Add(cmbLevel, 2, 0);
            tlpProfileLevel.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpProfileLevel.Margin = new System.Windows.Forms.Padding(0, 1, 0, 1);
            tlpProfileLevel.Name = "tlpProfileLevel";
            tlpProfileLevel.RowCount = 1;
            tlpProfileLevel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpProfileLevel.TabIndex = 19;
            // 
            // tlpVideoGrid
            // 
            tlpVideoGrid.AutoSize = true;
            tlpVideoGrid.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpVideoGrid.ColumnCount = 4;
            tlpVideoGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpVideoGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tlpVideoGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpVideoGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tlpVideoGrid.Controls.Add(label2, 0, 0);
            tlpVideoGrid.Controls.Add(cmbVideoCodec, 1, 0);
            tlpVideoGrid.Controls.Add(label24, 2, 0);
            tlpVideoGrid.Controls.Add(cmbQualityMode, 3, 0);
            tlpVideoGrid.Controls.Add(label1, 0, 1);
            tlpVideoGrid.Controls.Add(cmbCrf, 1, 1);
            tlpVideoGrid.Controls.Add(label25, 2, 1);
            tlpVideoGrid.Controls.Add(tlpVideoBitrate, 3, 1);
            tlpVideoGrid.Controls.Add(label26, 0, 2);
            tlpVideoGrid.Controls.Add(txtTargetSizeMB, 1, 2);
            tlpVideoGrid.Controls.Add(label5, 2, 2);
            tlpVideoGrid.Controls.Add(cmbPreset, 3, 2);
            tlpVideoGrid.Controls.Add(label14, 0, 3);
            tlpVideoGrid.Controls.Add(tlpScaleOptions, 1, 3);
            tlpVideoGrid.Controls.Add(label15, 2, 3);
            tlpVideoGrid.Controls.Add(cmbFps, 3, 3);
            tlpVideoGrid.Controls.Add(label7, 0, 4);
            tlpVideoGrid.Controls.Add(cmbPixFormat, 1, 4);
            tlpVideoGrid.Controls.Add(label4, 2, 4);
            tlpVideoGrid.Controls.Add(tlpProfileLevel, 3, 4);
            tlpVideoGrid.Controls.Add(label6, 0, 5);
            tlpVideoGrid.Controls.Add(cmbTune, 1, 5);
            tlpVideoGrid.Controls.Add(labelTargetQuality, 2, 5);
            tlpVideoGrid.Controls.Add(cmbTargetQuality, 3, 5);
            tlpVideoGrid.Controls.Add(lblGpuQuality, 0, 6);
            tlpVideoGrid.Controls.Add(cmbGpuQuality, 1, 6);
            tlpVideoGrid.Controls.Add(tlpGpuFlags, 2, 6);
            tlpVideoGrid.SetColumnSpan(tlpGpuFlags, 2);
            tlpVideoGrid.Controls.Add(chkPerceptualHevc, 0, 7);
            tlpVideoGrid.SetColumnSpan(chkPerceptualHevc, 2);
            tlpVideoGrid.Controls.Add(chkAv1FastDecode, 2, 7);
            tlpVideoGrid.SetColumnSpan(chkAv1FastDecode, 2);
            tlpVideoGrid.Dock = System.Windows.Forms.DockStyle.Top;
            tlpVideoGrid.Name = "tlpVideoGrid";
            tlpVideoGrid.RowCount = 8;
            tlpVideoGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpVideoGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpVideoGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpVideoGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpVideoGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpVideoGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpVideoGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpVideoGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpVideoGrid.TabIndex = 0;
            // 
            // tlpGeneralGrid
            // 
            tlpGeneralGrid.AutoSize = true;
            tlpGeneralGrid.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpGeneralGrid.ColumnCount = 4;
            tlpGeneralGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpGeneralGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tlpGeneralGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpGeneralGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tlpGeneralGrid.Controls.Add(label8, 0, 0);
            tlpGeneralGrid.Controls.Add(cmbOutputFormat, 1, 0);
            tlpGeneralGrid.Controls.Add(label20, 2, 0);
            tlpGeneralGrid.Controls.Add(cmbOutputName, 3, 0);
            tlpGeneralGrid.Controls.Add(label18, 0, 1);
            tlpGeneralGrid.Controls.Add(txtTrimStart, 1, 1);
            tlpGeneralGrid.Controls.Add(label19, 2, 1);
            tlpGeneralGrid.Controls.Add(txtTrimEnd, 3, 1);
            tlpGeneralGrid.Controls.Add(lblWorkerConcurrency, 0, 2);
            tlpGeneralGrid.Controls.Add(tlpWorkerRow, 1, 2);
            tlpGeneralGrid.Controls.Add(lblHwPipeline, 2, 2);
            tlpGeneralGrid.Controls.Add(cmbHwPipeline, 3, 2);
            tlpGeneralGrid.Controls.Add(chkHdrToneMap, 0, 3);
            tlpGeneralGrid.SetColumnSpan(chkHdrToneMap, 2);
            tlpGeneralGrid.Controls.Add(chkKeepOriginalIfLarger, 2, 3);
            tlpGeneralGrid.SetColumnSpan(chkKeepOriginalIfLarger, 2);
            tlpGeneralGrid.Controls.Add(lblChunkingMode, 0, 4);
            tlpGeneralGrid.Controls.Add(cmbChunkingMode, 1, 4);
            tlpGeneralGrid.Controls.Add(chkBackgroundMode, 2, 4);
            tlpGeneralGrid.SetColumnSpan(chkBackgroundMode, 2);
            tlpGeneralGrid.Controls.Add(lblMp4FastStart, 0, 5);
            tlpGeneralGrid.Controls.Add(cmbMp4FastStart, 1, 5);
            tlpGeneralGrid.Controls.Add(lblPerceptualMetric, 2, 5);
            tlpGeneralGrid.Controls.Add(cmbPerceptualMetric, 3, 5);
            tlpGeneralGrid.Controls.Add(lblTurboGpuBackend, 0, 6);
            tlpGeneralGrid.Controls.Add(tlpTurboGpuRow, 1, 6);
            tlpGeneralGrid.Controls.Add(chkMultiGpuVendor, 2, 6);
            tlpGeneralGrid.SetColumnSpan(chkMultiGpuVendor, 2);
            tlpGeneralGrid.Dock = System.Windows.Forms.DockStyle.Top;
            tlpGeneralGrid.Name = "tlpGeneralGrid";
            tlpGeneralGrid.RowCount = 7;
            tlpGeneralGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpGeneralGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpGeneralGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpGeneralGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpGeneralGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpGeneralGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpGeneralGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpGeneralGrid.TabIndex = 0;
            // 
            // tlpAudioGrid
            // 
            tlpAudioGrid.AutoSize = true;
            tlpAudioGrid.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpAudioGrid.ColumnCount = 4;
            tlpAudioGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpAudioGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tlpAudioGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpAudioGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tlpAudioGrid.Controls.Add(label3, 0, 0);
            tlpAudioGrid.Controls.Add(cmbAudioCodec, 1, 0);
            tlpAudioGrid.Controls.Add(label16, 2, 0);
            tlpAudioGrid.Controls.Add(cmbAudioBitrate, 3, 0);
            tlpAudioGrid.Controls.Add(chkTwoPassLoudnorm, 0, 1);
            tlpAudioGrid.SetColumnSpan(chkTwoPassLoudnorm, 4);
            tlpAudioGrid.Dock = System.Windows.Forms.DockStyle.Top;
            tlpAudioGrid.Name = "tlpAudioGrid";
            tlpAudioGrid.RowCount = 2;
            tlpAudioGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpAudioGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpAudioGrid.TabIndex = 0;
            // 
            // tlpSubtitleGrid
            // 
            tlpSubtitleGrid.AutoSize = true;
            tlpSubtitleGrid.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpSubtitleGrid.ColumnCount = 2;
            tlpSubtitleGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSubtitleGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpSubtitleGrid.Controls.Add(label17, 0, 0);
            tlpSubtitleGrid.Controls.Add(cmbSubs, 1, 0);
            tlpSubtitleGrid.Controls.Add(lblSubtitleHint, 0, 1);
            tlpSubtitleGrid.SetColumnSpan(lblSubtitleHint, 2);
            tlpSubtitleGrid.Dock = System.Windows.Forms.DockStyle.Top;
            tlpSubtitleGrid.Name = "tlpSubtitleGrid";
            tlpSubtitleGrid.RowCount = 2;
            tlpSubtitleGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSubtitleGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSubtitleGrid.TabIndex = 0;
            // 
            // flpQuickFlags
            // 
            flpQuickFlags.AutoSize = true;
            flpQuickFlags.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            flpQuickFlags.Controls.Add(btnFlagFaststart);
            flpQuickFlags.Controls.Add(btnFlagNoAudio);
            flpQuickFlags.Controls.Add(btnFlagNoVideo);
            flpQuickFlags.Controls.Add(btnFlagMapAll);
            flpQuickFlags.Controls.Add(btnFlagDeinterlace);
            flpQuickFlags.Controls.Add(btnFlagDenoise);
            flpQuickFlags.Controls.Add(btnFlagFilmGrain);
            flpQuickFlags.Controls.Add(btnFlagStereo);
            flpQuickFlags.Dock = System.Windows.Forms.DockStyle.Fill;
            flpQuickFlags.Margin = new System.Windows.Forms.Padding(0, 2, 0, 4);
            flpQuickFlags.Name = "flpQuickFlags";
            flpQuickFlags.TabIndex = 3;
            // 
            // tlpAdvanced
            // 
            tlpAdvanced.ColumnCount = 2;
            tlpAdvanced.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpAdvanced.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpAdvanced.Controls.Add(label21, 0, 0);
            tlpAdvanced.Controls.Add(txtExtraArgs, 1, 0);
            tlpAdvanced.Controls.Add(labelQuickFlags, 0, 1);
            tlpAdvanced.Controls.Add(flpQuickFlags, 1, 1);
            tlpAdvanced.Controls.Add(labelAdvPreview, 0, 2);
            tlpAdvanced.SetColumnSpan(labelAdvPreview, 2);
            tlpAdvanced.Controls.Add(txtAdvancedCommandPreview, 0, 3);
            tlpAdvanced.SetColumnSpan(txtAdvancedCommandPreview, 2);
            tlpAdvanced.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpAdvanced.Name = "tlpAdvanced";
            tlpAdvanced.RowCount = 4;
            tlpAdvanced.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpAdvanced.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpAdvanced.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpAdvanced.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpAdvanced.TabIndex = 0;
            // 
            // flpCommandActions
            // 
            flpCommandActions.AutoSize = true;
            flpCommandActions.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            flpCommandActions.Controls.Add(btnCopyCommand);
            flpCommandActions.Controls.Add(btnOpenLastLog);
            flpCommandActions.Dock = System.Windows.Forms.DockStyle.Fill;
            flpCommandActions.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            flpCommandActions.Name = "flpCommandActions";
            flpCommandActions.TabIndex = 0;
            flpCommandActions.WrapContents = false;
            // 
            // tlpCommand
            // 
            tlpCommand.ColumnCount = 1;
            tlpCommand.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpCommand.Controls.Add(flpCommandActions, 0, 0);
            tlpCommand.Controls.Add(label23, 0, 1);
            tlpCommand.Controls.Add(txtCommandLine, 0, 2);
            tlpCommand.Controls.Add(label22, 0, 3);
            tlpCommand.Controls.Add(txtLog, 0, 4);
            tlpCommand.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpCommand.Name = "tlpCommand";
            tlpCommand.RowCount = 5;
            tlpCommand.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpCommand.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpCommand.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 68F));
            tlpCommand.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpCommand.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpCommand.TabIndex = 0;
            // 
            // tabs
            // 
            tabs.Controls.Add(tabGeneral);
            tabs.Controls.Add(tabVideo);
            tabs.Controls.Add(tabAudio);
            tabs.Controls.Add(tabSubtitle);
            tabs.Controls.Add(tabAdvanced);
            tabs.Controls.Add(tabCommand);
            tabs.Dock = System.Windows.Forms.DockStyle.Fill;
            tabs.Margin = new System.Windows.Forms.Padding(0);
            tabs.Name = "tabs";
            tabs.Padding = new System.Drawing.Point(16, 5);
            tabs.SelectedIndex = 0;
            tabs.TabIndex = 1;
            // 
            // tabGeneral
            // 
            tabGeneral.AutoScroll = true;
            tabGeneral.Controls.Add(tlpGeneralGrid);
            tabGeneral.Name = "tabGeneral";
            tabGeneral.Padding = new System.Windows.Forms.Padding(10, 4, 10, 4);
            tabGeneral.TabIndex = 0;
            tabGeneral.Text = "General";
            // 
            // tabVideo
            // 
            tabVideo.AutoScroll = true;
            tabVideo.Controls.Add(tlpVideoGrid);
            tabVideo.Name = "tabVideo";
            tabVideo.Padding = new System.Windows.Forms.Padding(10, 4, 10, 4);
            tabVideo.TabIndex = 1;
            tabVideo.Text = "Video";
            // 
            // tabAudio
            // 
            tabAudio.AutoScroll = true;
            tabAudio.Controls.Add(tlpAudioGrid);
            tabAudio.Name = "tabAudio";
            tabAudio.Padding = new System.Windows.Forms.Padding(10, 8, 10, 8);
            tabAudio.TabIndex = 2;
            tabAudio.Text = "Audio";
            // 
            // tabSubtitle
            // 
            tabSubtitle.AutoScroll = true;
            tabSubtitle.Controls.Add(tlpSubtitleGrid);
            tabSubtitle.Name = "tabSubtitle";
            tabSubtitle.Padding = new System.Windows.Forms.Padding(10, 8, 10, 8);
            tabSubtitle.TabIndex = 3;
            tabSubtitle.Text = "Subtitle";
            // 
            // tabAdvanced
            // 
            tabAdvanced.AutoScroll = true;
            tabAdvanced.Controls.Add(tlpAdvanced);
            tabAdvanced.Name = "tabAdvanced";
            tabAdvanced.Padding = new System.Windows.Forms.Padding(10, 8, 10, 8);
            tabAdvanced.TabIndex = 4;
            tabAdvanced.Text = "Advanced";
            // 
            // tabCommand
            // 
            tabCommand.Controls.Add(tlpCommand);
            tabCommand.Name = "tabCommand";
            tabCommand.Padding = new System.Windows.Forms.Padding(10, 8, 10, 8);
            tabCommand.TabIndex = 5;
            tabCommand.Text = "Command & Log";
            // 
            // tlpInspectorFooter
            // 
            tlpInspectorFooter.AutoSize = true;
            tlpInspectorFooter.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpInspectorFooter.ColumnCount = 1;
            tlpInspectorFooter.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpInspectorFooter.Controls.Add(lblPresetInfo, 0, 0);
            tlpInspectorFooter.Controls.Add(lblCodecInfo, 0, 1);
            tlpInspectorFooter.Controls.Add(lblWarnings, 0, 2);
            tlpInspectorFooter.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpInspectorFooter.Name = "tlpInspectorFooter";
            tlpInspectorFooter.RowCount = 3;
            tlpInspectorFooter.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpInspectorFooter.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpInspectorFooter.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpInspectorFooter.TabIndex = 0;
            // 
            // pnlInspectorFooter
            // 
            pnlInspectorFooter.AutoSize = true;
            pnlInspectorFooter.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            pnlInspectorFooter.Controls.Add(tlpInspectorFooter);
            pnlInspectorFooter.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlInspectorFooter.Margin = new System.Windows.Forms.Padding(0);
            pnlInspectorFooter.Name = "pnlInspectorFooter";
            pnlInspectorFooter.Padding = new System.Windows.Forms.Padding(8, 4, 8, 4);
            pnlInspectorFooter.TabIndex = 2;
            // 
            // tlpInspectorCard
            // 
            tlpInspectorCard.ColumnCount = 1;
            tlpInspectorCard.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpInspectorCard.Controls.Add(tlpInspectorHeader, 0, 0);
            tlpInspectorCard.Controls.Add(tabs, 0, 1);
            tlpInspectorCard.Controls.Add(pnlInspectorFooter, 0, 2);
            tlpInspectorCard.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpInspectorCard.Name = "tlpInspectorCard";
            tlpInspectorCard.RowCount = 3;
            tlpInspectorCard.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpInspectorCard.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpInspectorCard.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpInspectorCard.TabIndex = 0;
            // 
            // pnlInspectorCard
            // 
            pnlInspectorCard.Controls.Add(tlpInspectorCard);
            pnlInspectorCard.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlInspectorCard.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            pnlInspectorCard.Name = "pnlInspectorCard";
            pnlInspectorCard.Padding = new System.Windows.Forms.Padding(1);
            pnlInspectorCard.TabIndex = 3;
            // 
            // tlpStatusBar
            // 
            tlpStatusBar.AutoSize = true;
            tlpStatusBar.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpStatusBar.ColumnCount = 3;
            tlpStatusBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpStatusBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpStatusBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpStatusBar.Controls.Add(progressBar1, 0, 0);
            tlpStatusBar.SetColumnSpan(progressBar1, 3);
            tlpStatusBar.Controls.Add(lblProgress, 0, 1);
            tlpStatusBar.Controls.Add(chkNotify, 1, 1);
            tlpStatusBar.Controls.Add(chkShutdown, 2, 1);
            tlpStatusBar.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpStatusBar.Name = "tlpStatusBar";
            tlpStatusBar.RowCount = 2;
            tlpStatusBar.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpStatusBar.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpStatusBar.TabIndex = 0;
            // 
            // pnlStatusBar
            // 
            pnlStatusBar.AutoSize = true;
            pnlStatusBar.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            pnlStatusBar.Controls.Add(tlpStatusBar);
            pnlStatusBar.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlStatusBar.Margin = new System.Windows.Forms.Padding(0);
            pnlStatusBar.Name = "pnlStatusBar";
            pnlStatusBar.Padding = new System.Windows.Forms.Padding(8, 6, 8, 6);
            pnlStatusBar.TabIndex = 4;
            // 
            // tlpRightMain
            // 
            tlpRightMain.ColumnCount = 1;
            tlpRightMain.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpRightMain.Controls.Add(pnlTopBar, 0, 0);
            tlpRightMain.Controls.Add(pnlIoBar, 0, 1);
            tlpRightMain.Controls.Add(pnlQueueCard, 0, 2);
            tlpRightMain.Controls.Add(pnlInspectorCard, 0, 3);
            tlpRightMain.Controls.Add(pnlStatusBar, 0, 4);
            tlpRightMain.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpRightMain.Margin = new System.Windows.Forms.Padding(0);
            tlpRightMain.Name = "tlpRightMain";
            tlpRightMain.RowCount = 5;
            tlpRightMain.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpRightMain.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpRightMain.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 26F));
            tlpRightMain.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 74F));
            tlpRightMain.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpRightMain.TabIndex = 1;
            // 
            // tlpWorkbench
            // 
            tlpWorkbench.ColumnCount = 2;
            tlpWorkbench.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 266F));
            tlpWorkbench.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpWorkbench.Controls.Add(pnlSidebar, 0, 0);
            tlpWorkbench.Controls.Add(tlpRightMain, 1, 0);
            tlpWorkbench.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpWorkbench.Name = "tlpWorkbench";
            tlpWorkbench.RowCount = 1;
            tlpWorkbench.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpWorkbench.TabIndex = 0;
            // 
            // ofd
            // 
            ofd.Filter = "All Files|*.*";
            ofd.Multiselect = true;
            ofd.RestoreDirectory = true;
            ofd.Title = "Select Media File(s)";
            // 
            // MainForm
            // 
            AllowDrop = true;
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(1160, 680);
            MinimumSize = new System.Drawing.Size(1040, 680);
            Controls.Add(tlpWorkbench);
            Name = "MainForm";
            Padding = new System.Windows.Forms.Padding(8);
            Text = Core.AppVersion.GetTitle();
            DragDrop += MainForm_DragDrop;
            DragEnter += MainForm_DragEnter;
            FormClosing += MainForm_FormClosing;
            Load += MainForm_Load;
            tlpStatusBar.ResumeLayout(false);
            tlpStatusBar.PerformLayout();
            pnlStatusBar.ResumeLayout(false);
            pnlStatusBar.PerformLayout();
            flpCommandActions.ResumeLayout(false);
            flpCommandActions.PerformLayout();
            tlpCommand.ResumeLayout(false);
            tlpCommand.PerformLayout();
            flpQuickFlags.ResumeLayout(false);
            flpQuickFlags.PerformLayout();
            tlpAdvanced.ResumeLayout(false);
            tlpAdvanced.PerformLayout();
            tlpSubtitleGrid.ResumeLayout(false);
            tlpSubtitleGrid.PerformLayout();
            tlpAudioGrid.ResumeLayout(false);
            tlpAudioGrid.PerformLayout();
            tlpProfileLevel.ResumeLayout(false);
            tlpProfileLevel.PerformLayout();
            tlpScaleOptions.ResumeLayout(false);
            tlpScaleOptions.PerformLayout();
            tlpGpuFlags.ResumeLayout(false);
            tlpGpuFlags.PerformLayout();
            tlpVideoBitrate.ResumeLayout(false);
            tlpVideoBitrate.PerformLayout();
            tlpVideoGrid.ResumeLayout(false);
            tlpVideoGrid.PerformLayout();
            tlpWorkerRow.ResumeLayout(false);
            tlpWorkerRow.PerformLayout();
            tlpTurboGpuRow.ResumeLayout(false);
            tlpTurboGpuRow.PerformLayout();
            tlpGeneralGrid.ResumeLayout(false);
            tlpGeneralGrid.PerformLayout();
            tlpInspectorFooter.ResumeLayout(false);
            tlpInspectorFooter.PerformLayout();
            pnlInspectorFooter.ResumeLayout(false);
            pnlInspectorFooter.PerformLayout();
            tlpInspectorHeader.ResumeLayout(false);
            tlpInspectorHeader.PerformLayout();
            tlpInspectorCard.ResumeLayout(false);
            tlpInspectorCard.PerformLayout();
            pnlInspectorCard.ResumeLayout(false);
            pnlInspectorCard.PerformLayout();
            pnlMediaFooter.ResumeLayout(false);
            pnlMediaFooter.PerformLayout();
            tlpRepairAlert.ResumeLayout(false);
            tlpRepairAlert.PerformLayout();
            pnlRepairAlert.ResumeLayout(false);
            pnlRepairAlert.PerformLayout();
            pnlQueueHost.ResumeLayout(false);
            tlpQueueHeader.ResumeLayout(false);
            tlpQueueHeader.PerformLayout();
            tlpQueueCard.ResumeLayout(false);
            tlpQueueCard.PerformLayout();
            pnlQueueCard.ResumeLayout(false);
            pnlQueueCard.PerformLayout();
            tlpIoBar.ResumeLayout(false);
            tlpIoBar.PerformLayout();
            pnlIoBar.ResumeLayout(false);
            pnlIoBar.PerformLayout();
            tlpToolbar.ResumeLayout(false);
            tlpToolbar.PerformLayout();
            pnlTopBar.ResumeLayout(false);
            pnlTopBar.PerformLayout();
            tlpRightMain.ResumeLayout(false);
            tlpRightMain.PerformLayout();
            tlpBuiltInHeader.ResumeLayout(false);
            tlpBuiltInHeader.PerformLayout();
            tlpSavedRow.ResumeLayout(false);
            tlpSavedRow.PerformLayout();
            tlpSidebar.ResumeLayout(false);
            tlpSidebar.PerformLayout();
            pnlSidebar.ResumeLayout(false);
            pnlSidebar.PerformLayout();
            tlpWorkbench.ResumeLayout(false);
            tabGeneral.ResumeLayout(false);
            tabGeneral.PerformLayout();
            tabVideo.ResumeLayout(false);
            tabVideo.PerformLayout();
            tabAudio.ResumeLayout(false);
            tabAudio.PerformLayout();
            tabSubtitle.ResumeLayout(false);
            tabSubtitle.PerformLayout();
            tabAdvanced.ResumeLayout(false);
            tabAdvanced.PerformLayout();
            tabCommand.ResumeLayout(false);
            tabCommand.PerformLayout();
            tabs.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.Label label4;
        private System.Windows.Forms.Label label5;
        private System.Windows.Forms.Label label6;
        private System.Windows.Forms.Label label7;
        private System.Windows.Forms.Label label8;
        private System.Windows.Forms.Label label9;
        private System.Windows.Forms.Label label10;
        private System.Windows.Forms.Label label11;
        private System.Windows.Forms.Label label12;
        private System.Windows.Forms.Label label13;
        private System.Windows.Forms.Label label14;
        private System.Windows.Forms.Label label15;
        private System.Windows.Forms.Label label16;
        private System.Windows.Forms.Label label17;
        private System.Windows.Forms.Label label18;
        private System.Windows.Forms.Label label19;
        private System.Windows.Forms.Label label20;
        private System.Windows.Forms.Label label21;
        private System.Windows.Forms.Label label22;
        private System.Windows.Forms.Label label23;
        private System.Windows.Forms.Label label24;
        private System.Windows.Forms.Label label25;
        private System.Windows.Forms.Label label26;
        private System.Windows.Forms.Label labelTargetQuality;
        private System.Windows.Forms.Label lblGpuQuality;
        private System.Windows.Forms.Label lblWorkerConcurrency;
        private System.Windows.Forms.Label lblHwPipeline;
        private System.Windows.Forms.Label lblChunkingMode;
        private System.Windows.Forms.Label lblMp4FastStart;
        private System.Windows.Forms.Label lblPerceptualMetric;
        private System.Windows.Forms.Label lblTurboGpuBackend;
        private System.Windows.Forms.Label lblSidebarTitle;
        private System.Windows.Forms.Label lblPresetModified;
        private System.Windows.Forms.Label lblInspectorTitle;
        private System.Windows.Forms.Label lblActiveSummary;
        private System.Windows.Forms.Label labelQuickFlags;
        private System.Windows.Forms.Label labelAdvPreview;
        private System.Windows.Forms.Label labelQueue;
        private System.Windows.Forms.Label lblQueueCount;
        private ModernButton btnSmartAnalyze;
        private ModernButton btnClearOverrides;
        private System.Windows.Forms.Label lblQueueEmpty;
        private System.Windows.Forms.Label lblProgress;
        private System.Windows.Forms.Label lblMediaInfo;
        private System.Windows.Forms.Label lblHwHint;
        private System.Windows.Forms.Label lblPresetInfo;
        private System.Windows.Forms.Label lblCodecInfo;
        private System.Windows.Forms.Label lblWarnings;
        private System.Windows.Forms.Label lblSubtitleHint;
        private ModernComboBox cmbCrf;
        private ModernComboBox cmbVideoCodec;
        private ModernComboBox cmbAudioCodec;
        private ModernComboBox cmbProfile;
        private ModernComboBox cmbPreset;
        private ModernComboBox cmbTune;
        private ModernComboBox cmbPixFormat;
        private ModernComboBox cmbOutputFormat;
        private ModernComboBox cmbLevel;
        private ModernComboBox cmbSavedPresets;
        private ModernComboBox cmbScale;
        private ModernComboBox cmbFps;
        private ModernComboBox cmbAudioBitrate;
        private ModernComboBox cmbSubs;
        private ModernComboBox cmbOutputName;
        private ModernComboBox cmbQualityMode;
        private ModernComboBox cmbTargetQuality;
        private ModernComboBox cmbGpuQuality;
        private ModernComboBox cmbWorkerConcurrency;
        private ModernButton btnBenchmarkWorkers;
        private System.Windows.Forms.TableLayoutPanel tlpWorkerRow;
        private ModernComboBox cmbHwPipeline;
        private ModernComboBox cmbChunkingMode;
        private ModernComboBox cmbMp4FastStart;
        private ModernComboBox cmbPerceptualMetric;
        private ModernComboBox cmbTurboGpuBackend;
        private ModernButton btnTurboGpuSetup;
        private System.Windows.Forms.TableLayoutPanel tlpTurboGpuRow;
        private ModernTextBox txtPresetFilter;
        private ModernListBox lstBuiltInPresets;
        private ModernTextBox txtFilePath;
        private ModernTextBox txtDestFolder;
        private ModernTextBox txtVideoBitrate;
        private ModernTextBox txtTargetSizeMB;
        private ModernTextBox txtTrimStart;
        private ModernTextBox txtTrimEnd;
        private ModernTextBox txtExtraArgs;
        private ModernRichTextBox txtAdvancedCommandPreview;
        private ModernRichTextBox txtCommandLine;
        private ModernRichTextBox txtLog;
        private ModernButton btnSelectFile;
        private ModernButton btnQueueFile;
        private ModernButton btnAddFiles;
        private ModernButton btnSelectDestFolder;
        private ModernButton btnConvert;
        private ModernButton btnSavePreset;
        private ModernButton btnDeletePreset;
        private ModernButton btnBrowsePresets;
        private ModernButton btnClearQueue;
        private ModernButton btnRemoveSelected;
        private ModernButton btnRetryFailed;
        private ModernButton btnOpenOutput;
        private ModernButton btnRepairMedia;
        private ModernButton btnAbout;
        private System.Windows.Forms.Panel pnlRepairAlert;
        private System.Windows.Forms.TableLayoutPanel tlpRepairAlert;
        private System.Windows.Forms.Label lblRepairAlert;
        private ModernButton btnRepairBroken;
        private ModernButton btnCopyCommand;
        private ModernButton btnOpenLastLog;
        private ModernButton btnFlagFaststart;
        private ModernButton btnFlagNoAudio;
        private ModernButton btnFlagNoVideo;
        private ModernButton btnFlagMapAll;
        private ModernButton btnFlagDeinterlace;
        private ModernButton btnFlagDenoise;
        private ModernButton btnFlagFilmGrain;
        private ModernButton btnFlagStereo;
        private ModernListView lstQueue;
        private System.Windows.Forms.ColumnHeader colFile;
        private System.Windows.Forms.ColumnHeader colEstimatedSize;
        private System.Windows.Forms.ColumnHeader colStatus;
        private ModernCheckBox chkPreventUpscale;
        private ModernCheckBox chkTwoPass;
        private ModernCheckBox chkHdrToneMap;
        private ModernCheckBox chkKeepOriginalIfLarger;
        private ModernCheckBox chkBackgroundMode;
        private ModernCheckBox chkGpuSplitEncode;
        private ModernCheckBox chkGpuDeinterlace;
        private ModernCheckBox chkPerceptualHevc;
        private ModernCheckBox chkAv1FastDecode;
        private ModernCheckBox chkTwoPassLoudnorm;
        private ModernCheckBox chkMultiGpuVendor;
        private ModernCheckBox chkShutdown;
        private ModernCheckBox chkNotify;
        private ModernProgressBar progressBar1;
        private ModernTabControl tabs;
        private System.Windows.Forms.TabPage tabGeneral;
        private System.Windows.Forms.TabPage tabVideo;
        private System.Windows.Forms.TabPage tabAudio;
        private System.Windows.Forms.TabPage tabSubtitle;
        private System.Windows.Forms.TabPage tabAdvanced;
        private System.Windows.Forms.TabPage tabCommand;
        private System.Windows.Forms.OpenFileDialog ofd;
        private System.Windows.Forms.FolderBrowserDialog oFolderDialog;
        private System.Windows.Forms.TableLayoutPanel tlpWorkbench;
        private ModernCardPanel pnlSidebar;
        private System.Windows.Forms.TableLayoutPanel tlpSidebar;
        private System.Windows.Forms.TableLayoutPanel tlpSavedRow;
        private System.Windows.Forms.TableLayoutPanel tlpBuiltInHeader;
        private System.Windows.Forms.TableLayoutPanel tlpRightMain;
        private System.Windows.Forms.Panel pnlTopBar;
        private System.Windows.Forms.TableLayoutPanel tlpToolbar;
        private ModernCardPanel pnlIoBar;
        private System.Windows.Forms.TableLayoutPanel tlpIoBar;
        private ModernCardPanel pnlQueueCard;
        private System.Windows.Forms.TableLayoutPanel tlpQueueCard;
        private System.Windows.Forms.TableLayoutPanel tlpQueueHeader;
        private System.Windows.Forms.Panel pnlQueueHost;
        private System.Windows.Forms.Panel pnlMediaFooter;
        private ModernCardPanel pnlInspectorCard;
        private System.Windows.Forms.TableLayoutPanel tlpInspectorCard;
        private System.Windows.Forms.TableLayoutPanel tlpInspectorHeader;
        private System.Windows.Forms.Panel pnlInspectorFooter;
        private System.Windows.Forms.TableLayoutPanel tlpInspectorFooter;
        private System.Windows.Forms.TableLayoutPanel tlpGeneralGrid;
        private System.Windows.Forms.TableLayoutPanel tlpVideoGrid;
        private System.Windows.Forms.TableLayoutPanel tlpVideoBitrate;
        private System.Windows.Forms.TableLayoutPanel tlpScaleOptions;
        private System.Windows.Forms.TableLayoutPanel tlpGpuFlags;
        private System.Windows.Forms.TableLayoutPanel tlpProfileLevel;
        private System.Windows.Forms.TableLayoutPanel tlpAudioGrid;
        private System.Windows.Forms.TableLayoutPanel tlpSubtitleGrid;
        private System.Windows.Forms.TableLayoutPanel tlpAdvanced;
        private System.Windows.Forms.FlowLayoutPanel flpQuickFlags;
        private System.Windows.Forms.TableLayoutPanel tlpCommand;
        private System.Windows.Forms.FlowLayoutPanel flpCommandActions;
        private ModernCardPanel pnlStatusBar;
        private System.Windows.Forms.TableLayoutPanel tlpStatusBar;
    }
}
