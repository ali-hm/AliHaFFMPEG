namespace AliHaFFMPEG
{
    partial class SmartAnalysisForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
                try { _cts?.Dispose(); } catch { }
                if (components != null)
                {
                    components.Dispose();
                }
            }

            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            tlpMain = new System.Windows.Forms.TableLayoutPanel();
            pnlSetup = new ModernCardPanel();
            tlpSetup = new System.Windows.Forms.TableLayoutPanel();
            lblDepth = new System.Windows.Forms.Label();
            cmbDepth = new ModernComboBox();
            lblMetric = new System.Windows.Forms.Label();
            cmbPerceptualMetric = new ModernComboBox();
            chkSameContainer = new ModernCheckBox();
            lblBatchStrategy = new System.Windows.Forms.Label();
            cmbBatchStrategy = new ModernComboBox();
            btnStartAnalyze = new ModernButton();
            tlpProgress = new System.Windows.Forms.TableLayoutPanel();
            prgAnalysis = new ModernProgressBar();
            lblAnalysisStatus = new System.Windows.Forms.Label();
            tlpResults = new System.Windows.Forms.TableLayoutPanel();
            pnlFilesCard = new ModernCardPanel();
            tlpFilesCard = new System.Windows.Forms.TableLayoutPanel();
            lblFilesTitle = new System.Windows.Forms.Label();
            lvFiles = new ModernListView();
            colFile = new System.Windows.Forms.ColumnHeader();
            colInputSize = new System.Windows.Forms.ColumnHeader();
            colSelectedOption = new System.Windows.Forms.ColumnHeader();
            colEstOutput = new System.Windows.Forms.ColumnHeader();
            colQuality = new System.Windows.Forms.ColumnHeader();
            colEstTime = new System.Windows.Forms.ColumnHeader();
            colStatus = new System.Windows.Forms.ColumnHeader();
            pnlOptionsCard = new ModernCardPanel();
            tlpOptionsCard = new System.Windows.Forms.TableLayoutPanel();
            lblOptionsTitle = new System.Windows.Forms.Label();
            lvOptions = new ModernListView();
            colOptRole = new System.Windows.Forms.ColumnHeader();
            colOptSettings = new System.Windows.Forms.ColumnHeader();
            colOptOutput = new System.Windows.Forms.ColumnHeader();
            colOptRatio = new System.Windows.Forms.ColumnHeader();
            colOptQuality = new System.Windows.Forms.ColumnHeader();
            colOptTime = new System.Windows.Forms.ColumnHeader();
            tlpFooter = new System.Windows.Forms.TableLayoutPanel();
            lblFooterHint = new System.Windows.Forms.Label();
            btnApplyPerFile = new ModernButton();
            btnApplyShared = new ModernButton();
            btnCancelClose = new ModernButton();
            tlpMain.SuspendLayout();
            pnlSetup.SuspendLayout();
            tlpSetup.SuspendLayout();
            tlpProgress.SuspendLayout();
            tlpResults.SuspendLayout();
            pnlFilesCard.SuspendLayout();
            tlpFilesCard.SuspendLayout();
            pnlOptionsCard.SuspendLayout();
            tlpOptionsCard.SuspendLayout();
            tlpFooter.SuspendLayout();
            SuspendLayout();
            // 
            // lblDepth
            // 
            lblDepth.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblDepth.AutoSize = true;
            lblDepth.Margin = new System.Windows.Forms.Padding(0, 4, 8, 4);
            lblDepth.Name = "lblDepth";
            lblDepth.TabIndex = 0;
            lblDepth.Text = "Depth";
            // 
            // cmbDepth
            // 
            cmbDepth.AccessibleName = "Analysis depth";
            cmbDepth.Anchor = System.Windows.Forms.AnchorStyles.Left;
            cmbDepth.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbDepth.FormattingEnabled = true;
            cmbDepth.Items.AddRange(new object[]
            {
                "Quick (~8-12s/file)",
                "Balanced (Recommended)",
                "Thorough (+1080p/10-bit/denoise)"
            });
            cmbDepth.Margin = new System.Windows.Forms.Padding(0, 2, 16, 2);
            cmbDepth.Name = "cmbDepth";
            cmbDepth.Size = new System.Drawing.Size(218, 23);
            cmbDepth.TabIndex = 1;
            // 
            // lblMetric
            // 
            lblMetric.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblMetric.AutoSize = true;
            lblMetric.Margin = new System.Windows.Forms.Padding(0, 4, 8, 4);
            lblMetric.Name = "lblMetric";
            lblMetric.TabIndex = 2;
            lblMetric.Text = "Metric";
            // 
            // cmbPerceptualMetric
            // 
            cmbPerceptualMetric.AccessibleName = "Perceptual quality metric";
            cmbPerceptualMetric.Anchor = System.Windows.Forms.AnchorStyles.Left;
            cmbPerceptualMetric.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbPerceptualMetric.FormattingEnabled = true;
            cmbPerceptualMetric.Items.AddRange(new object[]
            {
                "Auto (XPSNR Quick / VMAF)",
                "XPSNR (Fast SIMD)",
                "VMAF (Perceptual)",
                "SSIM (Fast Fallback)"
            });
            cmbPerceptualMetric.Margin = new System.Windows.Forms.Padding(0, 2, 12, 2);
            cmbPerceptualMetric.Name = "cmbPerceptualMetric";
            cmbPerceptualMetric.Size = new System.Drawing.Size(210, 23);
            cmbPerceptualMetric.TabIndex = 3;
            // 
            // chkSameContainer
            // 
            chkSameContainer.AccessibleName = "Keep same container format as source file";
            chkSameContainer.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkSameContainer.AutoSize = true;
            chkSameContainer.Margin = new System.Windows.Forms.Padding(0, 4, 16, 2);
            chkSameContainer.Name = "chkSameContainer";
            chkSameContainer.TabIndex = 4;
            chkSameContainer.Text = "Keep same container";
            chkSameContainer.UseVisualStyleBackColor = true;
            // 
            // lblBatchStrategy
            // 
            lblBatchStrategy.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblBatchStrategy.AutoSize = true;
            lblBatchStrategy.Margin = new System.Windows.Forms.Padding(0, 4, 8, 4);
            lblBatchStrategy.Name = "lblBatchStrategy";
            lblBatchStrategy.TabIndex = 5;
            lblBatchStrategy.Text = "Batch Mode";
            // 
            // cmbBatchStrategy
            // 
            cmbBatchStrategy.AccessibleName = "Batch sampling strategy";
            cmbBatchStrategy.Anchor = System.Windows.Forms.AnchorStyles.Left;
            cmbBatchStrategy.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbBatchStrategy.FormattingEnabled = true;
            cmbBatchStrategy.Margin = new System.Windows.Forms.Padding(0, 2, 12, 2);
            cmbBatchStrategy.Name = "cmbBatchStrategy";
            cmbBatchStrategy.Size = new System.Drawing.Size(296, 23);
            cmbBatchStrategy.TabIndex = 6;
            // 
            // btnStartAnalyze
            // 
            btnStartAnalyze.AccessibleName = "Start or stop smart analysis";
            btnStartAnalyze.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnStartAnalyze.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            btnStartAnalyze.Margin = new System.Windows.Forms.Padding(0);
            btnStartAnalyze.Name = "btnStartAnalyze";
            btnStartAnalyze.Size = new System.Drawing.Size(142, 28);
            btnStartAnalyze.TabIndex = 7;
            btnStartAnalyze.Text = "&Start Analysis";
            btnStartAnalyze.UseVisualStyleBackColor = true;
            btnStartAnalyze.Click += btnStartAnalyze_Click;
            // 
            // tlpSetup
            // 
            tlpSetup.AutoSize = true;
            tlpSetup.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpSetup.ColumnCount = 6;
            tlpSetup.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSetup.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSetup.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSetup.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSetup.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpSetup.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSetup.Controls.Add(lblDepth, 0, 0);
            tlpSetup.Controls.Add(cmbDepth, 1, 0);
            tlpSetup.Controls.Add(lblMetric, 2, 0);
            tlpSetup.Controls.Add(cmbPerceptualMetric, 3, 0);
            tlpSetup.Controls.Add(btnStartAnalyze, 5, 0);
            tlpSetup.Controls.Add(chkSameContainer, 0, 1);
            tlpSetup.SetColumnSpan(chkSameContainer, 2);
            tlpSetup.Controls.Add(lblBatchStrategy, 2, 1);
            tlpSetup.Controls.Add(cmbBatchStrategy, 3, 1);
            tlpSetup.SetColumnSpan(cmbBatchStrategy, 2);
            tlpSetup.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpSetup.Name = "tlpSetup";
            tlpSetup.RowCount = 2;
            tlpSetup.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSetup.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpSetup.TabIndex = 0;
            // 
            // pnlSetup
            // 
            pnlSetup.AutoSize = true;
            pnlSetup.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            pnlSetup.Controls.Add(tlpSetup);
            pnlSetup.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlSetup.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            pnlSetup.Name = "pnlSetup";
            pnlSetup.Padding = new System.Windows.Forms.Padding(10, 8, 10, 8);
            pnlSetup.TabIndex = 0;
            // 
            // prgAnalysis
            // 
            prgAnalysis.AccessibleName = "Smart analysis progress";
            prgAnalysis.Dock = System.Windows.Forms.DockStyle.Fill;
            prgAnalysis.Margin = new System.Windows.Forms.Padding(0, 0, 0, 4);
            prgAnalysis.Name = "prgAnalysis";
            prgAnalysis.Size = new System.Drawing.Size(920, 10);
            prgAnalysis.TabIndex = 0;
            // 
            // lblAnalysisStatus
            // 
            lblAnalysisStatus.AutoSize = true;
            lblAnalysisStatus.Dock = System.Windows.Forms.DockStyle.Fill;
            lblAnalysisStatus.Margin = new System.Windows.Forms.Padding(0);
            lblAnalysisStatus.Name = "lblAnalysisStatus";
            lblAnalysisStatus.TabIndex = 1;
            lblAnalysisStatus.Text = "Ready.";
            // 
            // tlpProgress
            // 
            tlpProgress.AutoSize = true;
            tlpProgress.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpProgress.ColumnCount = 1;
            tlpProgress.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpProgress.Controls.Add(prgAnalysis, 0, 0);
            tlpProgress.Controls.Add(lblAnalysisStatus, 0, 1);
            tlpProgress.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpProgress.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            tlpProgress.Name = "tlpProgress";
            tlpProgress.RowCount = 2;
            tlpProgress.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 14F));
            tlpProgress.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpProgress.TabIndex = 1;
            // 
            // lblFilesTitle
            // 
            lblFilesTitle.AutoSize = true;
            lblFilesTitle.Dock = System.Windows.Forms.DockStyle.Fill;
            lblFilesTitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            lblFilesTitle.Margin = new System.Windows.Forms.Padding(8, 6, 8, 4);
            lblFilesTitle.Name = "lblFilesTitle";
            lblFilesTitle.TabIndex = 0;
            lblFilesTitle.Text = "Target Files";
            // 
            // lvFiles
            // 
            lvFiles.AccessibleName = "Analyzed files";
            lvFiles.BorderStyle = System.Windows.Forms.BorderStyle.None;
            lvFiles.Columns.AddRange(new System.Windows.Forms.ColumnHeader[]
            {
                colFile, colInputSize, colSelectedOption, colEstOutput, colQuality, colEstTime, colStatus
            });
            lvFiles.Dock = System.Windows.Forms.DockStyle.Fill;
            lvFiles.FullRowSelect = true;
            lvFiles.Margin = new System.Windows.Forms.Padding(0);
            lvFiles.MultiSelect = false;
            lvFiles.Name = "lvFiles";
            lvFiles.ShowItemToolTips = true;
            lvFiles.TabIndex = 1;
            lvFiles.UseCompatibleStateImageBehavior = false;
            lvFiles.View = System.Windows.Forms.View.Details;
            lvFiles.SelectedIndexChanged += lvFiles_SelectedIndexChanged;
            lvFiles.SizeChanged += lvFiles_SizeChanged;
            // 
            // colFile
            // 
            colFile.Text = "File";
            colFile.Width = 220;
            // 
            // colInputSize
            // 
            colInputSize.Text = "Input Size";
            colInputSize.Width = 80;
            // 
            // colSelectedOption
            // 
            colSelectedOption.Text = "Selected Option";
            colSelectedOption.Width = 198;
            // 
            // colEstOutput
            // 
            colEstOutput.Text = "Est. Output";
            colEstOutput.Width = 136;
            // 
            // colQuality
            // 
            colQuality.Text = "Quality";
            colQuality.Width = 114;
            // 
            // colEstTime
            // 
            colEstTime.Text = "Est. Time";
            colEstTime.Width = 74;
            // 
            // colStatus
            // 
            colStatus.Text = "Status";
            colStatus.Width = 122;
            // 
            // tlpFilesCard
            // 
            tlpFilesCard.ColumnCount = 1;
            tlpFilesCard.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpFilesCard.Controls.Add(lblFilesTitle, 0, 0);
            tlpFilesCard.Controls.Add(lvFiles, 0, 1);
            tlpFilesCard.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpFilesCard.Name = "tlpFilesCard";
            tlpFilesCard.RowCount = 2;
            tlpFilesCard.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpFilesCard.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpFilesCard.TabIndex = 0;
            // 
            // pnlFilesCard
            // 
            pnlFilesCard.Controls.Add(tlpFilesCard);
            pnlFilesCard.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlFilesCard.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            pnlFilesCard.Name = "pnlFilesCard";
            pnlFilesCard.Padding = new System.Windows.Forms.Padding(1);
            pnlFilesCard.TabIndex = 0;
            // 
            // lblOptionsTitle
            // 
            lblOptionsTitle.AutoSize = true;
            lblOptionsTitle.Dock = System.Windows.Forms.DockStyle.Fill;
            lblOptionsTitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            lblOptionsTitle.Margin = new System.Windows.Forms.Padding(8, 6, 8, 4);
            lblOptionsTitle.Name = "lblOptionsTitle";
            lblOptionsTitle.TabIndex = 0;
            lblOptionsTitle.Text = "Comparison Options";
            // 
            // lvOptions
            // 
            lvOptions.AccessibleName = "Candidate options for selected file";
            lvOptions.BorderStyle = System.Windows.Forms.BorderStyle.None;
            lvOptions.Columns.AddRange(new System.Windows.Forms.ColumnHeader[]
            {
                colOptRole, colOptSettings, colOptOutput, colOptRatio, colOptQuality, colOptTime
            });
            lvOptions.Dock = System.Windows.Forms.DockStyle.Fill;
            lvOptions.FullRowSelect = true;
            lvOptions.Margin = new System.Windows.Forms.Padding(0);
            lvOptions.MultiSelect = false;
            lvOptions.Name = "lvOptions";
            lvOptions.ShowItemToolTips = true;
            lvOptions.TabIndex = 1;
            lvOptions.UseCompatibleStateImageBehavior = false;
            lvOptions.View = System.Windows.Forms.View.Details;
            lvOptions.SelectedIndexChanged += lvOptions_SelectedIndexChanged;
            lvOptions.DoubleClick += lvOptions_DoubleClick;
            lvOptions.SizeChanged += lvOptions_SizeChanged;
            // 
            // colOptRole
            // 
            colOptRole.Text = "Recommendation";
            colOptRole.Width = 188;
            // 
            // colOptSettings
            // 
            colOptSettings.Text = "Settings";
            colOptSettings.Width = 360;
            // 
            // colOptOutput
            // 
            colOptOutput.Text = "Est. Output";
            colOptOutput.Width = 136;
            // 
            // colOptRatio
            // 
            colOptRatio.Text = "Ratio";
            colOptRatio.Width = 68;
            // 
            // colOptQuality
            // 
            colOptQuality.Text = "Quality";
            colOptQuality.Width = 118;
            // 
            // colOptTime
            // 
            colOptTime.Text = "Est. Time";
            colOptTime.Width = 78;
            // 
            // tlpOptionsCard
            // 
            tlpOptionsCard.ColumnCount = 1;
            tlpOptionsCard.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpOptionsCard.Controls.Add(lblOptionsTitle, 0, 0);
            tlpOptionsCard.Controls.Add(lvOptions, 0, 1);
            tlpOptionsCard.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpOptionsCard.Name = "tlpOptionsCard";
            tlpOptionsCard.RowCount = 2;
            tlpOptionsCard.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpOptionsCard.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpOptionsCard.TabIndex = 0;
            // 
            // pnlOptionsCard
            // 
            pnlOptionsCard.Controls.Add(tlpOptionsCard);
            pnlOptionsCard.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlOptionsCard.Margin = new System.Windows.Forms.Padding(0);
            pnlOptionsCard.Name = "pnlOptionsCard";
            pnlOptionsCard.Padding = new System.Windows.Forms.Padding(1);
            pnlOptionsCard.TabIndex = 1;
            // 
            // tlpResults
            // 
            tlpResults.ColumnCount = 1;
            tlpResults.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpResults.Controls.Add(pnlFilesCard, 0, 0);
            tlpResults.Controls.Add(pnlOptionsCard, 0, 1);
            tlpResults.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpResults.Margin = new System.Windows.Forms.Padding(0, 0, 0, 10);
            tlpResults.Name = "tlpResults";
            tlpResults.RowCount = 2;
            tlpResults.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 45F));
            tlpResults.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 55F));
            tlpResults.TabIndex = 2;
            // 
            // lblFooterHint
            // 
            lblFooterHint.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblFooterHint.AutoSize = true;
            lblFooterHint.Margin = new System.Windows.Forms.Padding(0, 4, 12, 4);
            lblFooterHint.Name = "lblFooterHint";
            lblFooterHint.TabIndex = 0;
            lblFooterHint.Text = "Per-File keeps main tabs; One Setting updates main tabs.";
            // 
            // btnApplyPerFile
            // 
            btnApplyPerFile.AccessibleName = "Apply selected option per file";
            btnApplyPerFile.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnApplyPerFile.Enabled = false;
            btnApplyPerFile.Margin = new System.Windows.Forms.Padding(0, 0, 8, 0);
            btnApplyPerFile.Name = "btnApplyPerFile";
            btnApplyPerFile.Size = new System.Drawing.Size(134, 30);
            btnApplyPerFile.TabIndex = 1;
            btnApplyPerFile.Text = "Apply &Per-File";
            btnApplyPerFile.UseVisualStyleBackColor = true;
            btnApplyPerFile.Click += btnApplyPerFile_Click;
            // 
            // btnApplyShared
            // 
            btnApplyShared.AccessibleName = "Apply one shared setting to all files";
            btnApplyShared.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnApplyShared.Enabled = false;
            btnApplyShared.Margin = new System.Windows.Forms.Padding(0, 0, 8, 0);
            btnApplyShared.Name = "btnApplyShared";
            btnApplyShared.Size = new System.Drawing.Size(184, 30);
            btnApplyShared.TabIndex = 2;
            btnApplyShared.Text = "Apply &One Setting to All";
            btnApplyShared.UseVisualStyleBackColor = true;
            btnApplyShared.Click += btnApplyShared_Click;
            // 
            // btnCancelClose
            // 
            btnCancelClose.AccessibleName = "Close smart analysis dialog";
            btnCancelClose.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnCancelClose.Margin = new System.Windows.Forms.Padding(0);
            btnCancelClose.Name = "btnCancelClose";
            btnCancelClose.Size = new System.Drawing.Size(92, 30);
            btnCancelClose.TabIndex = 3;
            btnCancelClose.Text = "Close";
            btnCancelClose.UseVisualStyleBackColor = true;
            btnCancelClose.Click += btnCancelClose_Click;
            // 
            // tlpFooter
            // 
            tlpFooter.AutoSize = true;
            tlpFooter.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpFooter.ColumnCount = 4;
            tlpFooter.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpFooter.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpFooter.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpFooter.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpFooter.Controls.Add(lblFooterHint, 0, 0);
            tlpFooter.Controls.Add(btnApplyPerFile, 1, 0);
            tlpFooter.Controls.Add(btnApplyShared, 2, 0);
            tlpFooter.Controls.Add(btnCancelClose, 3, 0);
            tlpFooter.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpFooter.Margin = new System.Windows.Forms.Padding(0);
            tlpFooter.Name = "tlpFooter";
            tlpFooter.RowCount = 1;
            tlpFooter.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpFooter.TabIndex = 3;
            // 
            // tlpMain
            // 
            tlpMain.ColumnCount = 1;
            tlpMain.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpMain.Controls.Add(pnlSetup, 0, 0);
            tlpMain.Controls.Add(tlpProgress, 0, 1);
            tlpMain.Controls.Add(tlpResults, 0, 2);
            tlpMain.Controls.Add(tlpFooter, 0, 3);
            tlpMain.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpMain.Name = "tlpMain";
            tlpMain.RowCount = 4;
            tlpMain.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpMain.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpMain.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpMain.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpMain.TabIndex = 0;
            // 
            // SmartAnalysisForm
            // 
            AcceptButton = btnStartAnalyze;
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            CancelButton = btnCancelClose;
            ClientSize = new System.Drawing.Size(980, 640);
            Controls.Add(tlpMain);
            MinimumSize = new System.Drawing.Size(860, 560);
            Name = "SmartAnalysisForm";
            Padding = new System.Windows.Forms.Padding(12);
            ShowInTaskbar = false;
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "Smart Analyze";
            tlpMain.ResumeLayout(false);
            tlpMain.PerformLayout();
            pnlSetup.ResumeLayout(false);
            pnlSetup.PerformLayout();
            tlpSetup.ResumeLayout(false);
            tlpSetup.PerformLayout();
            tlpProgress.ResumeLayout(false);
            tlpProgress.PerformLayout();
            tlpResults.ResumeLayout(false);
            pnlFilesCard.ResumeLayout(false);
            tlpFilesCard.ResumeLayout(false);
            tlpFilesCard.PerformLayout();
            pnlOptionsCard.ResumeLayout(false);
            tlpOptionsCard.ResumeLayout(false);
            tlpOptionsCard.PerformLayout();
            tlpFooter.ResumeLayout(false);
            tlpFooter.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel tlpMain;
        private ModernCardPanel pnlSetup;
        private System.Windows.Forms.TableLayoutPanel tlpSetup;
        private System.Windows.Forms.Label lblDepth;
        private ModernComboBox cmbDepth;
        private System.Windows.Forms.Label lblMetric;
        private ModernComboBox cmbPerceptualMetric;
        private ModernCheckBox chkSameContainer;
        private System.Windows.Forms.Label lblBatchStrategy;
        private ModernComboBox cmbBatchStrategy;
        private ModernButton btnStartAnalyze;
        private System.Windows.Forms.TableLayoutPanel tlpProgress;
        private ModernProgressBar prgAnalysis;
        private System.Windows.Forms.Label lblAnalysisStatus;
        private System.Windows.Forms.TableLayoutPanel tlpResults;
        private ModernCardPanel pnlFilesCard;
        private System.Windows.Forms.TableLayoutPanel tlpFilesCard;
        private System.Windows.Forms.Label lblFilesTitle;
        private ModernListView lvFiles;
        private System.Windows.Forms.ColumnHeader colFile;
        private System.Windows.Forms.ColumnHeader colInputSize;
        private System.Windows.Forms.ColumnHeader colSelectedOption;
        private System.Windows.Forms.ColumnHeader colEstOutput;
        private System.Windows.Forms.ColumnHeader colQuality;
        private System.Windows.Forms.ColumnHeader colEstTime;
        private System.Windows.Forms.ColumnHeader colStatus;
        private ModernCardPanel pnlOptionsCard;
        private System.Windows.Forms.TableLayoutPanel tlpOptionsCard;
        private System.Windows.Forms.Label lblOptionsTitle;
        private ModernListView lvOptions;
        private System.Windows.Forms.ColumnHeader colOptRole;
        private System.Windows.Forms.ColumnHeader colOptSettings;
        private System.Windows.Forms.ColumnHeader colOptOutput;
        private System.Windows.Forms.ColumnHeader colOptRatio;
        private System.Windows.Forms.ColumnHeader colOptQuality;
        private System.Windows.Forms.ColumnHeader colOptTime;
        private System.Windows.Forms.TableLayoutPanel tlpFooter;
        private System.Windows.Forms.Label lblFooterHint;
        private ModernButton btnApplyPerFile;
        private ModernButton btnApplyShared;
        private ModernButton btnCancelClose;
    }
}
