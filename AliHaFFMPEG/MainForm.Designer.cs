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
            labelQueue = new System.Windows.Forms.Label();
            lblQueueEmpty = new System.Windows.Forms.Label();
            lblProgress = new System.Windows.Forms.Label();
            lblMediaInfo = new System.Windows.Forms.Label();
            lblHwHint = new System.Windows.Forms.Label();
            cmbCrf = new System.Windows.Forms.ComboBox();
            cmbVideoCodec = new System.Windows.Forms.ComboBox();
            cmbAudioCodec = new System.Windows.Forms.ComboBox();
            cmbProfile = new System.Windows.Forms.ComboBox();
            cmbPreset = new System.Windows.Forms.ComboBox();
            cmbTune = new System.Windows.Forms.ComboBox();
            cmbPixFormat = new System.Windows.Forms.ComboBox();
            cmbOutputFormat = new System.Windows.Forms.ComboBox();
            cmbLevel = new System.Windows.Forms.ComboBox();
            cmbSavedPresets = new System.Windows.Forms.ComboBox();
            cmbQuickPreset = new System.Windows.Forms.ComboBox();
            cmbScale = new System.Windows.Forms.ComboBox();
            cmbFps = new System.Windows.Forms.ComboBox();
            cmbAudioBitrate = new System.Windows.Forms.ComboBox();
            cmbSubs = new System.Windows.Forms.ComboBox();
            cmbOutputName = new System.Windows.Forms.ComboBox();
            txtFilePath = new System.Windows.Forms.TextBox();
            txtDestFolder = new System.Windows.Forms.TextBox();
            txtTrimStart = new System.Windows.Forms.TextBox();
            txtTrimEnd = new System.Windows.Forms.TextBox();
            txtExtraArgs = new System.Windows.Forms.TextBox();
            txtCommandLine = new System.Windows.Forms.RichTextBox();
            txtLog = new System.Windows.Forms.RichTextBox();
            btnSelectFile = new System.Windows.Forms.Button();
            btnAddFiles = new System.Windows.Forms.Button();
            btnSelectDestFolder = new System.Windows.Forms.Button();
            btnConvert = new System.Windows.Forms.Button();
            btnSavePreset = new System.Windows.Forms.Button();
            btnDeletePreset = new System.Windows.Forms.Button();
            btnClearQueue = new System.Windows.Forms.Button();
            btnRemoveSelected = new System.Windows.Forms.Button();
            btnCopyCommand = new System.Windows.Forms.Button();
            btnOpenLastLog = new System.Windows.Forms.Button();
            lstQueue = new System.Windows.Forms.ListView();
            colFile = new System.Windows.Forms.ColumnHeader();
            colStatus = new System.Windows.Forms.ColumnHeader();
            chkShutdown = new System.Windows.Forms.CheckBox();
            chkNotify = new System.Windows.Forms.CheckBox();
            progressBar1 = new System.Windows.Forms.ProgressBar();
            tabs = new System.Windows.Forms.TabControl();
            tabFiles = new System.Windows.Forms.TabPage();
            tabSettings = new System.Windows.Forms.TabPage();
            tabCommand = new System.Windows.Forms.TabPage();
            ofd = new System.Windows.Forms.OpenFileDialog();
            oFolderDialog = new System.Windows.Forms.FolderBrowserDialog();
            label24 = new System.Windows.Forms.Label();
            label25 = new System.Windows.Forms.Label();
            label26 = new System.Windows.Forms.Label();
            cmbQualityMode = new System.Windows.Forms.ComboBox();
            txtVideoBitrate = new System.Windows.Forms.TextBox();
            txtTargetSizeMB = new System.Windows.Forms.TextBox();
            btnRetryFailed = new System.Windows.Forms.Button();
            btnOpenOutput = new System.Windows.Forms.Button();
            btnBrowsePresets = new System.Windows.Forms.Button();
            lblPresetInfo = new System.Windows.Forms.Label();
            btnAbout = new System.Windows.Forms.Button();
            lblCodecInfo = new System.Windows.Forms.Label();
            lblWarnings = new System.Windows.Forms.Label();
            tlpFiles = new System.Windows.Forms.TableLayoutPanel();
            tlpFilePaths = new System.Windows.Forms.TableLayoutPanel();
            tlpQueueHeader = new System.Windows.Forms.TableLayoutPanel();
            pnlQueueHost = new System.Windows.Forms.Panel();
            tlpQueueActions = new System.Windows.Forms.TableLayoutPanel();
            tlpProgress = new System.Windows.Forms.TableLayoutPanel();
            tlpSettings = new System.Windows.Forms.TableLayoutPanel();
            tlpPresetsBar = new System.Windows.Forms.TableLayoutPanel();
            tlpSettingsGrid = new System.Windows.Forms.TableLayoutPanel();
            tlpProfileLevel = new System.Windows.Forms.TableLayoutPanel();
            tlpSettingsFooter = new System.Windows.Forms.TableLayoutPanel();
            tlpCommand = new System.Windows.Forms.TableLayoutPanel();
            flpCommandActions = new System.Windows.Forms.FlowLayoutPanel();
            tabs.SuspendLayout();
            tabFiles.SuspendLayout();
            tabSettings.SuspendLayout();
            tabCommand.SuspendLayout();
            tlpFiles.SuspendLayout();
            tlpFilePaths.SuspendLayout();
            tlpQueueHeader.SuspendLayout();
            pnlQueueHost.SuspendLayout();
            tlpQueueActions.SuspendLayout();
            tlpProgress.SuspendLayout();
            tlpSettings.SuspendLayout();
            tlpPresetsBar.SuspendLayout();
            tlpSettingsGrid.SuspendLayout();
            tlpProfileLevel.SuspendLayout();
            tlpSettingsFooter.SuspendLayout();
            tlpCommand.SuspendLayout();
            flpCommandActions.SuspendLayout();
            SuspendLayout();
            // 
            // label1
            // 
            label1.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label1.AutoSize = true;
            label1.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label1.Name = "label1";
            label1.TabIndex = 9;
            label1.Text = "CRF / Quality";
            // 
            // label2
            // 
            label2.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label2.AutoSize = true;
            label2.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label2.Name = "label2";
            label2.TabIndex = 7;
            label2.Text = "Video Codec";
            // 
            // label3
            // 
            label3.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label3.AutoSize = true;
            label3.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label3.Name = "label3";
            label3.TabIndex = 27;
            label3.Text = "Audio Codec";
            // 
            // label4
            // 
            label4.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label4.AutoSize = true;
            label4.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label4.Name = "label4";
            label4.TabIndex = 17;
            label4.Text = "Profile";
            // 
            // label5
            // 
            label5.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label5.AutoSize = true;
            label5.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label5.Name = "label5";
            label5.TabIndex = 11;
            label5.Text = "Encoder Preset";
            // 
            // label6
            // 
            label6.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label6.AutoSize = true;
            label6.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label6.Name = "label6";
            label6.TabIndex = 13;
            label6.Text = "Tune";
            // 
            // label7
            // 
            label7.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label7.AutoSize = true;
            label7.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label7.Name = "label7";
            label7.TabIndex = 15;
            label7.Text = "Pixel Format";
            // 
            // label8
            // 
            label8.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label8.AutoSize = true;
            label8.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label8.Name = "label8";
            label8.TabIndex = 21;
            label8.Text = "Output Format";
            // 
            // label9
            // 
            label9.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label9.AutoSize = true;
            label9.Margin = new System.Windows.Forms.Padding(0, 6, 10, 6);
            label9.Name = "label9";
            label9.TabIndex = 0;
            label9.Text = "Select a File";
            // 
            // label10
            // 
            label10.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label10.AutoSize = true;
            label10.Margin = new System.Windows.Forms.Padding(0, 4, 6, 0);
            label10.Name = "label10";
            label10.TabIndex = 19;
            label10.Text = "Level";
            // 
            // label11
            // 
            label11.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label11.AutoSize = true;
            label11.Margin = new System.Windows.Forms.Padding(0, 5, 8, 0);
            label11.Name = "label11";
            label11.TabIndex = 3;
            label11.Text = "Saved";
            // 
            // label12
            // 
            label12.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label12.AutoSize = true;
            label12.Margin = new System.Windows.Forms.Padding(0, 6, 10, 6);
            label12.Name = "label12";
            label12.TabIndex = 3;
            label12.Text = "Dest Folder";
            // 
            // label13
            // 
            label13.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label13.AutoSize = true;
            label13.Margin = new System.Windows.Forms.Padding(0, 5, 8, 0);
            label13.Name = "label13";
            label13.TabIndex = 0;
            label13.Text = "Quick Preset";
            // 
            // label14
            // 
            label14.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label14.AutoSize = true;
            label14.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label14.Name = "label14";
            label14.TabIndex = 23;
            label14.Text = "Scale";
            // 
            // label15
            // 
            label15.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label15.AutoSize = true;
            label15.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label15.Name = "label15";
            label15.TabIndex = 25;
            label15.Text = "Frame Rate";
            // 
            // label16
            // 
            label16.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label16.AutoSize = true;
            label16.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label16.Name = "label16";
            label16.TabIndex = 29;
            label16.Text = "Audio Bitrate";
            // 
            // label17
            // 
            label17.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label17.AutoSize = true;
            label17.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label17.Name = "label17";
            label17.TabIndex = 31;
            label17.Text = "Subtitles";
            // 
            // label18
            // 
            label18.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label18.AutoSize = true;
            label18.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label18.Name = "label18";
            label18.TabIndex = 33;
            label18.Text = "Trim Start";
            // 
            // label19
            // 
            label19.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label19.AutoSize = true;
            label19.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label19.Name = "label19";
            label19.TabIndex = 35;
            label19.Text = "Trim End";
            // 
            // label20
            // 
            label20.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label20.AutoSize = true;
            label20.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label20.Name = "label20";
            label20.TabIndex = 37;
            label20.Text = "Output Name";
            // 
            // label21
            // 
            label21.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label21.AutoSize = true;
            label21.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label21.Name = "label21";
            label21.TabIndex = 39;
            label21.Text = "Extra Args";
            // 
            // label22
            // 
            label22.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label22.AutoSize = true;
            label22.Margin = new System.Windows.Forms.Padding(0, 0, 0, 4);
            label22.Name = "label22";
            label22.TabIndex = 4;
            label22.Text = "Live Log (each job is also saved to %APPDATA%\\AliHaFFMPEG\\logs)";
            // 
            // label23
            // 
            label23.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label23.AutoSize = true;
            label23.Margin = new System.Windows.Forms.Padding(0, 2, 0, 4);
            label23.Name = "label23";
            label23.TabIndex = 2;
            label23.Text = "Command (what will actually run)";
            // 
            // labelQueue
            // 
            labelQueue.Anchor = System.Windows.Forms.AnchorStyles.Left;
            labelQueue.AutoSize = true;
            labelQueue.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            labelQueue.Name = "labelQueue";
            labelQueue.TabIndex = 6;
            labelQueue.Text = "Queue (drop media files here, or use Add Files)";
            // 
            // lblQueueEmpty
            // 
            lblQueueEmpty.AllowDrop = true;
            lblQueueEmpty.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            lblQueueEmpty.BackColor = System.Drawing.SystemColors.Window;
            lblQueueEmpty.ForeColor = System.Drawing.Color.FromArgb(85, 85, 85);
            lblQueueEmpty.Location = new System.Drawing.Point(8, 92);
            lblQueueEmpty.Name = "lblQueueEmpty";
            lblQueueEmpty.Size = new System.Drawing.Size(908, 40);
            lblQueueEmpty.TabIndex = 9;
            lblQueueEmpty.TabStop = false;
            lblQueueEmpty.Text = "Queue is empty. Drop media files or folders here, or click Add Files.";
            lblQueueEmpty.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            // 
            // lblProgress
            // 
            lblProgress.AutoSize = true;
            lblProgress.Dock = System.Windows.Forms.DockStyle.Fill;
            lblProgress.Margin = new System.Windows.Forms.Padding(0, 2, 12, 0);
            lblProgress.Name = "lblProgress";
            lblProgress.TabIndex = 18;
            lblProgress.Text = "";
            lblProgress.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // lblMediaInfo
            // 
            lblMediaInfo.AccessibleDescription = "Selected media info";
            lblMediaInfo.AutoSize = true;
            lblMediaInfo.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
            lblMediaInfo.Dock = System.Windows.Forms.DockStyle.Fill;
            lblMediaInfo.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            lblMediaInfo.MinimumSize = new System.Drawing.Size(0, 36);
            lblMediaInfo.Name = "lblMediaInfo";
            lblMediaInfo.Padding = new System.Windows.Forms.Padding(6, 4, 6, 4);
            lblMediaInfo.TabIndex = 10;
            lblMediaInfo.Text = "Media info appears here when a file is selected.";
            lblMediaInfo.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // lblHwHint
            // 
            lblHwHint.AutoSize = true;
            lblHwHint.Dock = System.Windows.Forms.DockStyle.Top;
            lblHwHint.ForeColor = System.Drawing.Color.FromArgb(85, 85, 85);
            lblHwHint.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            lblHwHint.Name = "lblHwHint";
            lblHwHint.TabIndex = 48;
            lblHwHint.Text = "";
            // 
            // lblCodecInfo
            // 
            lblCodecInfo.AutoSize = true;
            lblCodecInfo.Dock = System.Windows.Forms.DockStyle.Top;
            lblCodecInfo.ForeColor = System.Drawing.Color.FromArgb(51, 51, 51);
            lblCodecInfo.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            lblCodecInfo.Name = "lblCodecInfo";
            lblCodecInfo.TabIndex = 49;
            lblCodecInfo.Text = "";
            // 
            // lblWarnings
            // 
            lblWarnings.AutoSize = true;
            lblWarnings.Dock = System.Windows.Forms.DockStyle.Top;
            lblWarnings.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            lblWarnings.ForeColor = System.Drawing.Color.Firebrick;
            lblWarnings.Margin = new System.Windows.Forms.Padding(0, 2, 16, 0);
            lblWarnings.Name = "lblWarnings";
            lblWarnings.TabIndex = 50;
            lblWarnings.Text = "";
            lblWarnings.Visible = false;
            // 
            // btnAbout
            // 
            btnAbout.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
            btnAbout.Margin = new System.Windows.Forms.Padding(0);
            btnAbout.Name = "btnAbout";
            btnAbout.Size = new System.Drawing.Size(118, 30);
            btnAbout.TabIndex = 51;
            btnAbout.Text = "&About";
            btnAbout.UseVisualStyleBackColor = true;
            // 
            // label24
            // 
            label24.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label24.AutoSize = true;
            label24.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label24.Name = "label24";
            label24.TabIndex = 41;
            label24.Text = "Quality Mode";
            // 
            // label25
            // 
            label25.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label25.AutoSize = true;
            label25.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label25.Name = "label25";
            label25.TabIndex = 43;
            label25.Text = "Video Bitrate";
            // 
            // label26
            // 
            label26.Anchor = System.Windows.Forms.AnchorStyles.Left;
            label26.AutoSize = true;
            label26.Margin = new System.Windows.Forms.Padding(0, 6, 8, 4);
            label26.Name = "label26";
            label26.TabIndex = 45;
            label26.Text = "Target Size (MB)";
            // 
            // cmbQualityMode
            // 
            cmbQualityMode.AccessibleName = "Quality mode";
            cmbQualityMode.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbQualityMode.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbQualityMode.FormattingEnabled = true;
            cmbQualityMode.Items.AddRange(new object[] { "CRF (quality)", "Video Bitrate", "Target Size (MB)" });
            cmbQualityMode.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            cmbQualityMode.Name = "cmbQualityMode";
            cmbQualityMode.TabIndex = 42;
            // 
            // txtVideoBitrate
            // 
            txtVideoBitrate.AccessibleName = "Video bitrate";
            txtVideoBitrate.Dock = System.Windows.Forms.DockStyle.Fill;
            txtVideoBitrate.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            txtVideoBitrate.Name = "txtVideoBitrate";
            txtVideoBitrate.PlaceholderText = "e.g. 3000k";
            txtVideoBitrate.TabIndex = 44;
            // 
            // txtTargetSizeMB
            // 
            txtTargetSizeMB.AccessibleName = "Target file size in megabytes";
            txtTargetSizeMB.Dock = System.Windows.Forms.DockStyle.Fill;
            txtTargetSizeMB.Margin = new System.Windows.Forms.Padding(0, 3, 0, 3);
            txtTargetSizeMB.Name = "txtTargetSizeMB";
            txtTargetSizeMB.PlaceholderText = "e.g. 25";
            txtTargetSizeMB.TabIndex = 46;
            // 
            // btnRetryFailed
            // 
            btnRetryFailed.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnRetryFailed.Margin = new System.Windows.Forms.Padding(0, 2, 12, 2);
            btnRetryFailed.Name = "btnRetryFailed";
            btnRetryFailed.Size = new System.Drawing.Size(110, 28);
            btnRetryFailed.TabIndex = 13;
            btnRetryFailed.Text = "Re&try Failed";
            btnRetryFailed.UseVisualStyleBackColor = true;
            // 
            // btnOpenOutput
            // 
            btnOpenOutput.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnOpenOutput.Margin = new System.Windows.Forms.Padding(0);
            btnOpenOutput.Name = "btnOpenOutput";
            btnOpenOutput.Size = new System.Drawing.Size(174, 28);
            btnOpenOutput.TabIndex = 19;
            btnOpenOutput.Text = "&Open Output Folder";
            btnOpenOutput.UseVisualStyleBackColor = true;
            // 
            // cmbCrf
            // 
            cmbCrf.AccessibleName = "CRF quality";
            cmbCrf.DisplayMember = "Title";
            cmbCrf.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbCrf.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbCrf.FormattingEnabled = true;
            cmbCrf.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            cmbCrf.Name = "cmbCrf";
            cmbCrf.TabIndex = 10;
            // 
            // cmbVideoCodec
            // 
            cmbVideoCodec.AccessibleName = "Video codec";
            cmbVideoCodec.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbVideoCodec.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbVideoCodec.FormattingEnabled = true;
            cmbVideoCodec.Items.AddRange(new object[] { "", "libx264", "libx265", "copy" });
            cmbVideoCodec.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            cmbVideoCodec.Name = "cmbVideoCodec";
            cmbVideoCodec.TabIndex = 8;
            // 
            // cmbAudioCodec
            // 
            cmbAudioCodec.AccessibleName = "Audio codec";
            cmbAudioCodec.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbAudioCodec.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbAudioCodec.FormattingEnabled = true;
            cmbAudioCodec.Items.AddRange(new object[] { "", "aac", "ac3", "mp3", "copy" });
            cmbAudioCodec.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            cmbAudioCodec.Name = "cmbAudioCodec";
            cmbAudioCodec.TabIndex = 28;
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
            cmbProfile.TabIndex = 18;
            // 
            // cmbPreset
            // 
            cmbPreset.AccessibleName = "Encoder preset";
            cmbPreset.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbPreset.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbPreset.FormattingEnabled = true;
            cmbPreset.Items.AddRange(new object[] { "", "ultrafast", "superfast", "veryfast", "faster", "fast", "medium", "slow", "slower", "veryslow", "placebo" });
            cmbPreset.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            cmbPreset.Name = "cmbPreset";
            cmbPreset.TabIndex = 12;
            // 
            // cmbTune
            // 
            cmbTune.AccessibleName = "Encoder tune";
            cmbTune.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbTune.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbTune.FormattingEnabled = true;
            cmbTune.Items.AddRange(new object[] { "", "film", "animation", "grain", "stillimage", "fastdecode", "zerolatency" });
            cmbTune.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            cmbTune.Name = "cmbTune";
            cmbTune.TabIndex = 14;
            // 
            // cmbPixFormat
            // 
            cmbPixFormat.AccessibleName = "Pixel format";
            cmbPixFormat.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbPixFormat.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbPixFormat.FormattingEnabled = true;
            cmbPixFormat.Items.AddRange(new object[] { "", "yuv420p", "yuv420p10le" });
            cmbPixFormat.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            cmbPixFormat.Name = "cmbPixFormat";
            cmbPixFormat.TabIndex = 16;
            // 
            // cmbOutputFormat
            // 
            cmbOutputFormat.AccessibleName = "Output format";
            cmbOutputFormat.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbOutputFormat.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbOutputFormat.FormattingEnabled = true;
            cmbOutputFormat.Items.AddRange(new object[] { "mkv", "mp4", "mp3", "m4a", "wav", "gif" });
            cmbOutputFormat.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            cmbOutputFormat.Name = "cmbOutputFormat";
            cmbOutputFormat.TabIndex = 22;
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
            cmbLevel.TabIndex = 20;
            // 
            // cmbSavedPresets
            // 
            cmbSavedPresets.AccessibleName = "Saved presets";
            cmbSavedPresets.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbSavedPresets.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbSavedPresets.FormattingEnabled = true;
            cmbSavedPresets.Margin = new System.Windows.Forms.Padding(0, 2, 6, 0);
            cmbSavedPresets.Name = "cmbSavedPresets";
            cmbSavedPresets.TabIndex = 4;
            // 
            // cmbQuickPreset
            // 
            cmbQuickPreset.AccessibleName = "Quick preset";
            cmbQuickPreset.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbQuickPreset.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbQuickPreset.FormattingEnabled = true;
            cmbQuickPreset.Margin = new System.Windows.Forms.Padding(0, 2, 6, 0);
            cmbQuickPreset.Name = "cmbQuickPreset";
            cmbQuickPreset.TabIndex = 1;
            // 
            // cmbScale
            // 
            cmbScale.AccessibleName = "Scale height";
            cmbScale.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbScale.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbScale.FormattingEnabled = true;
            cmbScale.Items.AddRange(new object[] { "", "480", "720", "1080", "1440", "2160" });
            cmbScale.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            cmbScale.Name = "cmbScale";
            cmbScale.TabIndex = 24;
            // 
            // cmbFps
            // 
            cmbFps.AccessibleName = "Frame rate";
            cmbFps.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbFps.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbFps.FormattingEnabled = true;
            cmbFps.Items.AddRange(new object[] { "", "23.976", "24", "25", "30", "50", "60" });
            cmbFps.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            cmbFps.Name = "cmbFps";
            cmbFps.TabIndex = 26;
            // 
            // cmbAudioBitrate
            // 
            cmbAudioBitrate.AccessibleName = "Audio bitrate";
            cmbAudioBitrate.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbAudioBitrate.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbAudioBitrate.FormattingEnabled = true;
            cmbAudioBitrate.Items.AddRange(new object[] { "", "64k", "96k", "128k", "160k", "192k", "256k", "320k" });
            cmbAudioBitrate.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            cmbAudioBitrate.Name = "cmbAudioBitrate";
            cmbAudioBitrate.TabIndex = 30;
            // 
            // cmbSubs
            // 
            cmbSubs.AccessibleName = "Subtitles";
            cmbSubs.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbSubs.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbSubs.FormattingEnabled = true;
            cmbSubs.Items.AddRange(new object[] { "", "copy", "mov_text", "drop" });
            cmbSubs.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            cmbSubs.Name = "cmbSubs";
            cmbSubs.TabIndex = 32;
            // 
            // cmbOutputName
            // 
            cmbOutputName.AccessibleName = "Output naming mode";
            cmbOutputName.Dock = System.Windows.Forms.DockStyle.Fill;
            cmbOutputName.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbOutputName.FormattingEnabled = true;
            cmbOutputName.Items.AddRange(new object[] { "Append _conv suffix", "Keep name only (overwrite)" });
            cmbOutputName.Margin = new System.Windows.Forms.Padding(0, 3, 0, 3);
            cmbOutputName.Name = "cmbOutputName";
            cmbOutputName.TabIndex = 38;
            // 
            // txtFilePath
            // 
            txtFilePath.AccessibleName = "Input file path";
            txtFilePath.Dock = System.Windows.Forms.DockStyle.Fill;
            txtFilePath.Margin = new System.Windows.Forms.Padding(0, 3, 6, 3);
            txtFilePath.Name = "txtFilePath";
            txtFilePath.TabIndex = 1;
            // 
            // txtDestFolder
            // 
            txtDestFolder.AccessibleName = "Destination folder";
            txtDestFolder.Dock = System.Windows.Forms.DockStyle.Fill;
            txtDestFolder.Margin = new System.Windows.Forms.Padding(0, 3, 6, 3);
            txtDestFolder.Name = "txtDestFolder";
            txtDestFolder.TabIndex = 4;
            // 
            // txtTrimStart
            // 
            txtTrimStart.AccessibleName = "Trim start time";
            txtTrimStart.Dock = System.Windows.Forms.DockStyle.Fill;
            txtTrimStart.Margin = new System.Windows.Forms.Padding(0, 3, 0, 3);
            txtTrimStart.Name = "txtTrimStart";
            txtTrimStart.TabIndex = 34;
            // 
            // txtTrimEnd
            // 
            txtTrimEnd.AccessibleName = "Trim end time";
            txtTrimEnd.Dock = System.Windows.Forms.DockStyle.Fill;
            txtTrimEnd.Margin = new System.Windows.Forms.Padding(0, 3, 0, 3);
            txtTrimEnd.Name = "txtTrimEnd";
            txtTrimEnd.TabIndex = 36;
            // 
            // txtExtraArgs
            // 
            txtExtraArgs.AccessibleName = "Extra FFmpeg arguments";
            txtExtraArgs.Dock = System.Windows.Forms.DockStyle.Fill;
            txtExtraArgs.Margin = new System.Windows.Forms.Padding(0, 3, 0, 3);
            txtExtraArgs.Name = "txtExtraArgs";
            txtExtraArgs.TabIndex = 40;
            // 
            // txtCommandLine
            // 
            txtCommandLine.AccessibleName = "FFmpeg command preview";
            txtCommandLine.DetectUrls = false;
            txtCommandLine.Dock = System.Windows.Forms.DockStyle.Fill;
            txtCommandLine.Margin = new System.Windows.Forms.Padding(0, 0, 0, 10);
            txtCommandLine.Name = "txtCommandLine";
            txtCommandLine.ReadOnly = true;
            txtCommandLine.TabIndex = 3;
            txtCommandLine.Text = "";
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
            txtLog.TabIndex = 5;
            txtLog.Text = "No conversion log yet. Select a file on Files & Queue and click Convert to see live ffmpeg output here.";
            // 
            // btnSelectFile
            // 
            btnSelectFile.AccessibleName = "Browse for input file";
            btnSelectFile.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnSelectFile.Margin = new System.Windows.Forms.Padding(0, 3, 0, 3);
            btnSelectFile.Name = "btnSelectFile";
            btnSelectFile.Size = new System.Drawing.Size(44, 23);
            btnSelectFile.TabIndex = 2;
            btnSelectFile.Text = "...";
            btnSelectFile.UseVisualStyleBackColor = true;
            btnSelectFile.Click += btnSelectFile_Click;
            // 
            // btnAddFiles
            // 
            btnAddFiles.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnAddFiles.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
            btnAddFiles.Name = "btnAddFiles";
            btnAddFiles.Size = new System.Drawing.Size(110, 26);
            btnAddFiles.TabIndex = 7;
            btnAddFiles.Text = "&Add Files";
            btnAddFiles.UseVisualStyleBackColor = true;
            btnAddFiles.Click += btnAddFiles_Click;
            // 
            // btnSelectDestFolder
            // 
            btnSelectDestFolder.AccessibleName = "Browse for destination folder";
            btnSelectDestFolder.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnSelectDestFolder.Margin = new System.Windows.Forms.Padding(0, 3, 0, 3);
            btnSelectDestFolder.Name = "btnSelectDestFolder";
            btnSelectDestFolder.Size = new System.Drawing.Size(44, 23);
            btnSelectDestFolder.TabIndex = 5;
            btnSelectDestFolder.Text = "...";
            btnSelectDestFolder.UseVisualStyleBackColor = true;
            btnSelectDestFolder.Click += btnSelectDestFolder_Click;
            // 
            // btnConvert
            // 
            btnConvert.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnConvert.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold);
            btnConvert.Margin = new System.Windows.Forms.Padding(0);
            btnConvert.Name = "btnConvert";
            btnConvert.Size = new System.Drawing.Size(128, 34);
            btnConvert.TabIndex = 16;
            btnConvert.Text = "&Convert";
            btnConvert.UseVisualStyleBackColor = true;
            btnConvert.Click += btnConvert_Click;
            // 
            // btnSavePreset
            // 
            btnSavePreset.AccessibleName = "Save current preset";
            btnSavePreset.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnSavePreset.Margin = new System.Windows.Forms.Padding(0, 1, 0, 0);
            btnSavePreset.Name = "btnSavePreset";
            btnSavePreset.Size = new System.Drawing.Size(80, 25);
            btnSavePreset.TabIndex = 6;
            btnSavePreset.Text = "&Save";
            btnSavePreset.UseVisualStyleBackColor = true;
            btnSavePreset.Click += btnSavePreset_Click;
            // 
            // btnBrowsePresets
            // 
            btnBrowsePresets.AccessibleName = "Browse built-in presets";
            btnBrowsePresets.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnBrowsePresets.Margin = new System.Windows.Forms.Padding(0, 1, 14, 0);
            btnBrowsePresets.Name = "btnBrowsePresets";
            btnBrowsePresets.Size = new System.Drawing.Size(96, 25);
            btnBrowsePresets.TabIndex = 2;
            btnBrowsePresets.Text = "&Presets...";
            btnBrowsePresets.UseVisualStyleBackColor = true;
            // 
            // lblPresetInfo
            // 
            lblPresetInfo.AutoSize = true;
            lblPresetInfo.Dock = System.Windows.Forms.DockStyle.Top;
            lblPresetInfo.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            lblPresetInfo.ForeColor = System.Drawing.Color.FromArgb(0, 90, 158);
            lblPresetInfo.Margin = new System.Windows.Forms.Padding(0, 2, 0, 6);
            lblPresetInfo.Name = "lblPresetInfo";
            lblPresetInfo.TabIndex = 47;
            lblPresetInfo.Text = "";
            // 
            // btnDeletePreset
            // 
            btnDeletePreset.AccessibleName = "Delete saved preset";
            btnDeletePreset.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnDeletePreset.Margin = new System.Windows.Forms.Padding(0, 1, 6, 0);
            btnDeletePreset.Name = "btnDeletePreset";
            btnDeletePreset.Size = new System.Drawing.Size(46, 25);
            btnDeletePreset.TabIndex = 5;
            btnDeletePreset.Text = "&Del";
            btnDeletePreset.UseVisualStyleBackColor = true;
            btnDeletePreset.Click += btnDeletePreset_Click;
            // 
            // btnClearQueue
            // 
            btnClearQueue.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnClearQueue.Margin = new System.Windows.Forms.Padding(0, 2, 6, 2);
            btnClearQueue.Name = "btnClearQueue";
            btnClearQueue.Size = new System.Drawing.Size(104, 28);
            btnClearQueue.TabIndex = 11;
            btnClearQueue.Text = "Clear &Queue";
            btnClearQueue.UseVisualStyleBackColor = true;
            btnClearQueue.Click += btnClearQueue_Click;
            // 
            // btnRemoveSelected
            // 
            btnRemoveSelected.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnRemoveSelected.Margin = new System.Windows.Forms.Padding(0, 2, 6, 2);
            btnRemoveSelected.Name = "btnRemoveSelected";
            btnRemoveSelected.Size = new System.Drawing.Size(134, 28);
            btnRemoveSelected.TabIndex = 12;
            btnRemoveSelected.Text = "&Remove Selected";
            btnRemoveSelected.UseVisualStyleBackColor = true;
            btnRemoveSelected.Click += btnRemoveSelected_Click;
            // 
            // btnCopyCommand
            // 
            btnCopyCommand.Margin = new System.Windows.Forms.Padding(0, 0, 10, 0);
            btnCopyCommand.Name = "btnCopyCommand";
            btnCopyCommand.Size = new System.Drawing.Size(140, 28);
            btnCopyCommand.TabIndex = 0;
            btnCopyCommand.Text = "&Copy Command";
            btnCopyCommand.UseVisualStyleBackColor = true;
            btnCopyCommand.Click += btnCopyCommand_Click;
            // 
            // btnOpenLastLog
            // 
            btnOpenLastLog.Margin = new System.Windows.Forms.Padding(0);
            btnOpenLastLog.Name = "btnOpenLastLog";
            btnOpenLastLog.Size = new System.Drawing.Size(140, 28);
            btnOpenLastLog.TabIndex = 1;
            btnOpenLastLog.Text = "Open Last &Log";
            btnOpenLastLog.UseVisualStyleBackColor = true;
            btnOpenLastLog.Click += btnOpenLastLog_Click;
            // 
            // lstQueue
            // 
            lstQueue.AccessibleName = "Conversion queue";
            lstQueue.AllowDrop = true;
            lstQueue.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] { colFile, colStatus });
            lstQueue.Dock = System.Windows.Forms.DockStyle.Fill;
            lstQueue.FullRowSelect = true;
            lstQueue.MultiSelect = true;
            lstQueue.Name = "lstQueue";
            lstQueue.ShowItemToolTips = true;
            lstQueue.TabIndex = 8;
            lstQueue.View = System.Windows.Forms.View.Details;
            lstQueue.KeyDown += lstQueue_KeyDown;
            // 
            // colFile
            // 
            colFile.Text = "File";
            colFile.Width = 750;
            // 
            // colStatus
            // 
            colStatus.Text = "Status";
            colStatus.Width = 150;
            // 
            // chkShutdown
            // 
            chkShutdown.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkShutdown.AutoSize = true;
            chkShutdown.Margin = new System.Windows.Forms.Padding(0, 5, 14, 2);
            chkShutdown.Name = "chkShutdown";
            chkShutdown.TabIndex = 14;
            chkShutdown.Text = "Shut down PC when done";
            chkShutdown.UseVisualStyleBackColor = true;
            // 
            // chkNotify
            // 
            chkNotify.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkNotify.AutoSize = true;
            chkNotify.Margin = new System.Windows.Forms.Padding(0, 5, 12, 2);
            chkNotify.Name = "chkNotify";
            chkNotify.TabIndex = 15;
            chkNotify.Text = "Show message when done";
            chkNotify.UseVisualStyleBackColor = true;
            // 
            // progressBar1
            // 
            progressBar1.AccessibleName = "Conversion progress";
            progressBar1.Dock = System.Windows.Forms.DockStyle.Fill;
            progressBar1.Margin = new System.Windows.Forms.Padding(0, 8, 0, 8);
            progressBar1.Name = "progressBar1";
            progressBar1.Size = new System.Drawing.Size(924, 14);
            progressBar1.TabIndex = 17;
            // 
            // event wiring
            // 
            cmbCrf.SelectedIndexChanged += SettingChanged;
            cmbVideoCodec.SelectedIndexChanged += SettingChanged;
            cmbAudioCodec.SelectedIndexChanged += SettingChanged;
            cmbProfile.SelectedIndexChanged += SettingChanged;
            cmbPreset.SelectedIndexChanged += SettingChanged;
            cmbTune.SelectedIndexChanged += SettingChanged;
            cmbPixFormat.SelectedIndexChanged += SettingChanged;
            cmbOutputFormat.SelectedIndexChanged += SettingChanged;
            cmbLevel.SelectedIndexChanged += SettingChanged;
            cmbSavedPresets.SelectedIndexChanged += cmbSavedPresets_SelectedIndexChanged;
            cmbQuickPreset.SelectedIndexChanged += cmbQuickPreset_SelectedIndexChanged;
            cmbScale.SelectedIndexChanged += SettingChanged;
            cmbFps.SelectedIndexChanged += SettingChanged;
            cmbAudioBitrate.SelectedIndexChanged += SettingChanged;
            cmbSubs.SelectedIndexChanged += SettingChanged;
            cmbOutputName.SelectedIndexChanged += SettingChanged;
            txtTrimStart.TextChanged += SettingChanged;
            txtTrimEnd.TextChanged += SettingChanged;
            txtExtraArgs.TextChanged += SettingChanged;
            txtDestFolder.TextChanged += SettingChanged;
            txtFilePath.TextChanged += txtFilePath_TextChanged;
            lstQueue.DragEnter += MainForm_DragEnter;
            lstQueue.DragDrop += MainForm_DragDrop;
            lstQueue.SizeChanged += lstQueue_SizeChanged;
            lblQueueEmpty.DragEnter += MainForm_DragEnter;
            lblQueueEmpty.DragDrop += MainForm_DragDrop;
            lblQueueEmpty.Click += lblQueueEmpty_Click;
            cmbQualityMode.SelectedIndexChanged += SettingChanged;
            txtVideoBitrate.TextChanged += SettingChanged;
            txtTargetSizeMB.TextChanged += SettingChanged;
            btnRetryFailed.Click += btnRetryFailed_Click;
            btnOpenOutput.Click += btnOpenOutput_Click;
            btnBrowsePresets.Click += btnBrowsePresets_Click;
            btnAbout.Click += btnAbout_Click;
            // 
            // tlpFilePaths
            // 
            tlpFilePaths.AutoSize = true;
            tlpFilePaths.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpFilePaths.ColumnCount = 3;
            tlpFilePaths.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpFilePaths.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpFilePaths.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpFilePaths.Controls.Add(label9, 0, 0);
            tlpFilePaths.Controls.Add(txtFilePath, 1, 0);
            tlpFilePaths.Controls.Add(btnSelectFile, 2, 0);
            tlpFilePaths.Controls.Add(label12, 0, 1);
            tlpFilePaths.Controls.Add(txtDestFolder, 1, 1);
            tlpFilePaths.Controls.Add(btnSelectDestFolder, 2, 1);
            tlpFilePaths.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpFilePaths.Margin = new System.Windows.Forms.Padding(0);
            tlpFilePaths.Name = "tlpFilePaths";
            tlpFilePaths.RowCount = 2;
            tlpFilePaths.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpFilePaths.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpFilePaths.TabIndex = 0;
            // 
            // tlpQueueHeader
            // 
            tlpQueueHeader.AutoSize = true;
            tlpQueueHeader.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpQueueHeader.ColumnCount = 2;
            tlpQueueHeader.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpQueueHeader.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpQueueHeader.Controls.Add(labelQueue, 0, 0);
            tlpQueueHeader.Controls.Add(btnAddFiles, 1, 0);
            tlpQueueHeader.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpQueueHeader.Margin = new System.Windows.Forms.Padding(0);
            tlpQueueHeader.Name = "tlpQueueHeader";
            tlpQueueHeader.RowCount = 1;
            tlpQueueHeader.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpQueueHeader.TabIndex = 1;
            // 
            // pnlQueueHost
            // 
            pnlQueueHost.Controls.Add(lblQueueEmpty);
            pnlQueueHost.Controls.Add(lstQueue);
            pnlQueueHost.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlQueueHost.Margin = new System.Windows.Forms.Padding(0, 2, 0, 8);
            pnlQueueHost.Name = "pnlQueueHost";
            pnlQueueHost.TabIndex = 2;
            // 
            // tlpQueueActions
            // 
            tlpQueueActions.AutoSize = true;
            tlpQueueActions.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpQueueActions.ColumnCount = 7;
            tlpQueueActions.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpQueueActions.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpQueueActions.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpQueueActions.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpQueueActions.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpQueueActions.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpQueueActions.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpQueueActions.Controls.Add(btnClearQueue, 0, 0);
            tlpQueueActions.Controls.Add(btnRemoveSelected, 1, 0);
            tlpQueueActions.Controls.Add(btnRetryFailed, 2, 0);
            tlpQueueActions.Controls.Add(chkShutdown, 3, 0);
            tlpQueueActions.Controls.Add(chkNotify, 4, 0);
            tlpQueueActions.Controls.Add(btnConvert, 6, 0);
            tlpQueueActions.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpQueueActions.Margin = new System.Windows.Forms.Padding(0);
            tlpQueueActions.Name = "tlpQueueActions";
            tlpQueueActions.RowCount = 1;
            tlpQueueActions.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpQueueActions.TabIndex = 4;
            // 
            // tlpProgress
            // 
            tlpProgress.AutoSize = true;
            tlpProgress.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpProgress.ColumnCount = 2;
            tlpProgress.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpProgress.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpProgress.Controls.Add(progressBar1, 0, 0);
            tlpProgress.SetColumnSpan(progressBar1, 2);
            tlpProgress.Controls.Add(lblProgress, 0, 1);
            tlpProgress.Controls.Add(btnOpenOutput, 1, 1);
            tlpProgress.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpProgress.Margin = new System.Windows.Forms.Padding(0);
            tlpProgress.Name = "tlpProgress";
            tlpProgress.RowCount = 2;
            tlpProgress.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpProgress.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpProgress.TabIndex = 5;
            // 
            // tlpFiles
            // 
            tlpFiles.ColumnCount = 1;
            tlpFiles.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpFiles.Controls.Add(tlpFilePaths, 0, 0);
            tlpFiles.Controls.Add(tlpQueueHeader, 0, 1);
            tlpFiles.Controls.Add(pnlQueueHost, 0, 2);
            tlpFiles.Controls.Add(lblMediaInfo, 0, 3);
            tlpFiles.Controls.Add(tlpQueueActions, 0, 4);
            tlpFiles.Controls.Add(tlpProgress, 0, 5);
            tlpFiles.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpFiles.Name = "tlpFiles";
            tlpFiles.RowCount = 6;
            tlpFiles.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpFiles.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpFiles.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpFiles.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpFiles.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpFiles.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpFiles.TabIndex = 0;
            // 
            // tlpPresetsBar
            // 
            tlpPresetsBar.AutoSize = true;
            tlpPresetsBar.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpPresetsBar.ColumnCount = 7;
            tlpPresetsBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpPresetsBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 55F));
            tlpPresetsBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpPresetsBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpPresetsBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 45F));
            tlpPresetsBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpPresetsBar.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpPresetsBar.Controls.Add(label13, 0, 0);
            tlpPresetsBar.Controls.Add(cmbQuickPreset, 1, 0);
            tlpPresetsBar.Controls.Add(btnBrowsePresets, 2, 0);
            tlpPresetsBar.Controls.Add(label11, 3, 0);
            tlpPresetsBar.Controls.Add(cmbSavedPresets, 4, 0);
            tlpPresetsBar.Controls.Add(btnDeletePreset, 5, 0);
            tlpPresetsBar.Controls.Add(btnSavePreset, 6, 0);
            tlpPresetsBar.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpPresetsBar.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            tlpPresetsBar.Name = "tlpPresetsBar";
            tlpPresetsBar.RowCount = 1;
            tlpPresetsBar.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpPresetsBar.TabIndex = 0;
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
            tlpProfileLevel.Margin = new System.Windows.Forms.Padding(0, 3, 18, 3);
            tlpProfileLevel.Name = "tlpProfileLevel";
            tlpProfileLevel.RowCount = 1;
            tlpProfileLevel.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpProfileLevel.TabIndex = 18;
            // 
            // tlpSettingsGrid
            // 
            tlpSettingsGrid.AutoSize = true;
            tlpSettingsGrid.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpSettingsGrid.ColumnCount = 6;
            tlpSettingsGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSettingsGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 33.33F));
            tlpSettingsGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSettingsGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 33.33F));
            tlpSettingsGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSettingsGrid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 33.34F));
            tlpSettingsGrid.Controls.Add(label2, 0, 0);
            tlpSettingsGrid.Controls.Add(cmbVideoCodec, 1, 0);
            tlpSettingsGrid.Controls.Add(label8, 2, 0);
            tlpSettingsGrid.Controls.Add(cmbOutputFormat, 3, 0);
            tlpSettingsGrid.Controls.Add(label18, 4, 0);
            tlpSettingsGrid.Controls.Add(txtTrimStart, 5, 0);
            tlpSettingsGrid.Controls.Add(label1, 0, 1);
            tlpSettingsGrid.Controls.Add(cmbCrf, 1, 1);
            tlpSettingsGrid.Controls.Add(label14, 2, 1);
            tlpSettingsGrid.Controls.Add(cmbScale, 3, 1);
            tlpSettingsGrid.Controls.Add(label19, 4, 1);
            tlpSettingsGrid.Controls.Add(txtTrimEnd, 5, 1);
            tlpSettingsGrid.Controls.Add(label5, 0, 2);
            tlpSettingsGrid.Controls.Add(cmbPreset, 1, 2);
            tlpSettingsGrid.Controls.Add(label15, 2, 2);
            tlpSettingsGrid.Controls.Add(cmbFps, 3, 2);
            tlpSettingsGrid.Controls.Add(label20, 4, 2);
            tlpSettingsGrid.Controls.Add(cmbOutputName, 5, 2);
            tlpSettingsGrid.Controls.Add(label6, 0, 3);
            tlpSettingsGrid.Controls.Add(cmbTune, 1, 3);
            tlpSettingsGrid.Controls.Add(label3, 2, 3);
            tlpSettingsGrid.Controls.Add(cmbAudioCodec, 3, 3);
            tlpSettingsGrid.Controls.Add(label21, 4, 3);
            tlpSettingsGrid.Controls.Add(txtExtraArgs, 5, 3);
            tlpSettingsGrid.Controls.Add(label7, 0, 4);
            tlpSettingsGrid.Controls.Add(cmbPixFormat, 1, 4);
            tlpSettingsGrid.Controls.Add(label16, 2, 4);
            tlpSettingsGrid.Controls.Add(cmbAudioBitrate, 3, 4);
            tlpSettingsGrid.Controls.Add(label4, 0, 5);
            tlpSettingsGrid.Controls.Add(tlpProfileLevel, 1, 5);
            tlpSettingsGrid.Controls.Add(label17, 2, 5);
            tlpSettingsGrid.Controls.Add(cmbSubs, 3, 5);
            tlpSettingsGrid.Controls.Add(label24, 0, 6);
            tlpSettingsGrid.Controls.Add(cmbQualityMode, 1, 6);
            tlpSettingsGrid.Controls.Add(label25, 2, 6);
            tlpSettingsGrid.Controls.Add(txtVideoBitrate, 3, 6);
            tlpSettingsGrid.Controls.Add(label26, 4, 6);
            tlpSettingsGrid.Controls.Add(txtTargetSizeMB, 5, 6);
            tlpSettingsGrid.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpSettingsGrid.Margin = new System.Windows.Forms.Padding(0, 0, 0, 10);
            tlpSettingsGrid.Name = "tlpSettingsGrid";
            tlpSettingsGrid.RowCount = 7;
            tlpSettingsGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSettingsGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSettingsGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSettingsGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSettingsGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSettingsGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSettingsGrid.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSettingsGrid.TabIndex = 1;
            // 
            // tlpSettingsFooter
            // 
            tlpSettingsFooter.ColumnCount = 2;
            tlpSettingsFooter.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpSettingsFooter.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSettingsFooter.Controls.Add(lblWarnings, 0, 0);
            tlpSettingsFooter.Controls.Add(btnAbout, 1, 0);
            tlpSettingsFooter.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpSettingsFooter.Margin = new System.Windows.Forms.Padding(0);
            tlpSettingsFooter.Name = "tlpSettingsFooter";
            tlpSettingsFooter.RowCount = 1;
            tlpSettingsFooter.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpSettingsFooter.TabIndex = 5;
            // 
            // tlpSettings
            // 
            tlpSettings.ColumnCount = 1;
            tlpSettings.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpSettings.Controls.Add(tlpPresetsBar, 0, 0);
            tlpSettings.Controls.Add(tlpSettingsGrid, 0, 1);
            tlpSettings.Controls.Add(lblPresetInfo, 0, 2);
            tlpSettings.Controls.Add(lblHwHint, 0, 3);
            tlpSettings.Controls.Add(lblCodecInfo, 0, 4);
            tlpSettings.Controls.Add(tlpSettingsFooter, 0, 5);
            tlpSettings.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpSettings.Name = "tlpSettings";
            tlpSettings.RowCount = 6;
            tlpSettings.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSettings.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSettings.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSettings.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSettings.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSettings.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpSettings.TabIndex = 0;
            // 
            // flpCommandActions
            // 
            flpCommandActions.AutoSize = true;
            flpCommandActions.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            flpCommandActions.Controls.Add(btnCopyCommand);
            flpCommandActions.Controls.Add(btnOpenLastLog);
            flpCommandActions.Dock = System.Windows.Forms.DockStyle.Fill;
            flpCommandActions.Margin = new System.Windows.Forms.Padding(0, 0, 0, 10);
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
            tlpCommand.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 114F));
            tlpCommand.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpCommand.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpCommand.TabIndex = 0;
            // 
            // tabs
            // 
            tabs.Controls.Add(tabFiles);
            tabs.Controls.Add(tabSettings);
            tabs.Controls.Add(tabCommand);
            tabs.Dock = System.Windows.Forms.DockStyle.Fill;
            tabs.Name = "tabs";
            tabs.SelectedIndex = 0;
            tabs.TabIndex = 0;
            // 
            // tabFiles
            // 
            tabFiles.Controls.Add(tlpFiles);
            tabFiles.Name = "tabFiles";
            tabFiles.Padding = new System.Windows.Forms.Padding(12);
            tabFiles.TabIndex = 0;
            tabFiles.Text = "Files && Queue";
            // 
            // tabSettings
            // 
            tabSettings.Controls.Add(tlpSettings);
            tabSettings.Name = "tabSettings";
            tabSettings.Padding = new System.Windows.Forms.Padding(12);
            tabSettings.TabIndex = 1;
            tabSettings.Text = "Settings";
            // 
            // tabCommand
            // 
            tabCommand.Controls.Add(tlpCommand);
            tabCommand.Name = "tabCommand";
            tabCommand.Padding = new System.Windows.Forms.Padding(12);
            tabCommand.TabIndex = 2;
            tabCommand.Text = "Command && Log";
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
            ClientSize = new System.Drawing.Size(980, 560);
            MinimumSize = new System.Drawing.Size(996, 600);
            Controls.Add(tabs);
            Name = "MainForm";
            Padding = new System.Windows.Forms.Padding(8);
            Text = Core.AppVersion.GetTitle();
            DragDrop += MainForm_DragDrop;
            DragEnter += MainForm_DragEnter;
            FormClosing += MainForm_FormClosing;
            Load += MainForm_Load;
            flpCommandActions.ResumeLayout(false);
            flpCommandActions.PerformLayout();
            tlpCommand.ResumeLayout(false);
            tlpCommand.PerformLayout();
            tlpSettingsFooter.ResumeLayout(false);
            tlpSettingsFooter.PerformLayout();
            tlpProfileLevel.ResumeLayout(false);
            tlpProfileLevel.PerformLayout();
            tlpSettingsGrid.ResumeLayout(false);
            tlpSettingsGrid.PerformLayout();
            tlpPresetsBar.ResumeLayout(false);
            tlpPresetsBar.PerformLayout();
            tlpSettings.ResumeLayout(false);
            tlpSettings.PerformLayout();
            tlpProgress.ResumeLayout(false);
            tlpProgress.PerformLayout();
            tlpQueueActions.ResumeLayout(false);
            tlpQueueActions.PerformLayout();
            pnlQueueHost.ResumeLayout(false);
            tlpQueueHeader.ResumeLayout(false);
            tlpQueueHeader.PerformLayout();
            tlpFilePaths.ResumeLayout(false);
            tlpFilePaths.PerformLayout();
            tlpFiles.ResumeLayout(false);
            tlpFiles.PerformLayout();
            tabFiles.ResumeLayout(false);
            tabSettings.ResumeLayout(false);
            tabCommand.ResumeLayout(false);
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
        private System.Windows.Forms.Label labelQueue;
        private System.Windows.Forms.Label lblQueueEmpty;
        private System.Windows.Forms.Label lblProgress;
        private System.Windows.Forms.Label lblMediaInfo;
        private System.Windows.Forms.Label lblHwHint;
        private System.Windows.Forms.ComboBox cmbCrf;
        private System.Windows.Forms.ComboBox cmbVideoCodec;
        private System.Windows.Forms.ComboBox cmbAudioCodec;
        private System.Windows.Forms.ComboBox cmbProfile;
        private System.Windows.Forms.ComboBox cmbPreset;
        private System.Windows.Forms.ComboBox cmbTune;
        private System.Windows.Forms.ComboBox cmbPixFormat;
        private System.Windows.Forms.ComboBox cmbOutputFormat;
        private System.Windows.Forms.ComboBox cmbLevel;
        private System.Windows.Forms.ComboBox cmbSavedPresets;
        private System.Windows.Forms.ComboBox cmbQuickPreset;
        private System.Windows.Forms.ComboBox cmbScale;
        private System.Windows.Forms.ComboBox cmbFps;
        private System.Windows.Forms.ComboBox cmbAudioBitrate;
        private System.Windows.Forms.ComboBox cmbSubs;
        private System.Windows.Forms.ComboBox cmbOutputName;
        private System.Windows.Forms.TextBox txtFilePath;
        private System.Windows.Forms.TextBox txtDestFolder;
        private System.Windows.Forms.TextBox txtTrimStart;
        private System.Windows.Forms.TextBox txtTrimEnd;
        private System.Windows.Forms.TextBox txtExtraArgs;
        private System.Windows.Forms.RichTextBox txtCommandLine;
        private System.Windows.Forms.RichTextBox txtLog;
        private System.Windows.Forms.Button btnSelectFile;
        private System.Windows.Forms.Button btnAddFiles;
        private System.Windows.Forms.Button btnSelectDestFolder;
        private System.Windows.Forms.Button btnConvert;
        private System.Windows.Forms.Button btnSavePreset;
        private System.Windows.Forms.Button btnDeletePreset;
        private System.Windows.Forms.Button btnClearQueue;
        private System.Windows.Forms.Button btnRemoveSelected;
        private System.Windows.Forms.Button btnCopyCommand;
        private System.Windows.Forms.Button btnOpenLastLog;
        private System.Windows.Forms.ListView lstQueue;
        private System.Windows.Forms.ColumnHeader colFile;
        private System.Windows.Forms.ColumnHeader colStatus;
        private System.Windows.Forms.CheckBox chkShutdown;
        private System.Windows.Forms.CheckBox chkNotify;
        private System.Windows.Forms.ProgressBar progressBar1;
        private System.Windows.Forms.TabControl tabs;
        private System.Windows.Forms.TabPage tabFiles;
        private System.Windows.Forms.TabPage tabSettings;
        private System.Windows.Forms.TabPage tabCommand;
        private System.Windows.Forms.OpenFileDialog ofd;
        private System.Windows.Forms.FolderBrowserDialog oFolderDialog;
        private System.Windows.Forms.Label label24;
        private System.Windows.Forms.Label label25;
        private System.Windows.Forms.Label label26;
        private System.Windows.Forms.ComboBox cmbQualityMode;
        private System.Windows.Forms.TextBox txtVideoBitrate;
        private System.Windows.Forms.TextBox txtTargetSizeMB;
        private System.Windows.Forms.Button btnRetryFailed;
        private System.Windows.Forms.Button btnOpenOutput;
        private System.Windows.Forms.Button btnBrowsePresets;
        private System.Windows.Forms.Label lblPresetInfo;
        private System.Windows.Forms.Button btnAbout;
        private System.Windows.Forms.Label lblCodecInfo;
        private System.Windows.Forms.Label lblWarnings;
        private System.Windows.Forms.TableLayoutPanel tlpFiles;
        private System.Windows.Forms.TableLayoutPanel tlpFilePaths;
        private System.Windows.Forms.TableLayoutPanel tlpQueueHeader;
        private System.Windows.Forms.Panel pnlQueueHost;
        private System.Windows.Forms.TableLayoutPanel tlpQueueActions;
        private System.Windows.Forms.TableLayoutPanel tlpProgress;
        private System.Windows.Forms.TableLayoutPanel tlpSettings;
        private System.Windows.Forms.TableLayoutPanel tlpPresetsBar;
        private System.Windows.Forms.TableLayoutPanel tlpSettingsGrid;
        private System.Windows.Forms.TableLayoutPanel tlpProfileLevel;
        private System.Windows.Forms.TableLayoutPanel tlpSettingsFooter;
        private System.Windows.Forms.TableLayoutPanel tlpCommand;
        private System.Windows.Forms.FlowLayoutPanel flpCommandActions;
    }
}
