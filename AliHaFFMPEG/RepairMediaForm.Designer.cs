namespace AliHaFFMPEG
{
    partial class RepairMediaForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
                try { _cts?.Dispose(); } catch { }
                components?.Dispose();
            }

            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            tlpMain = new System.Windows.Forms.TableLayoutPanel();
            pnlSetup = new ModernCardPanel();
            tlpSetup = new System.Windows.Forms.TableLayoutPanel();
            lblRepairMode = new System.Windows.Forms.Label();
            cmbRepairTier = new ModernComboBox();
            lblRepairContainer = new System.Windows.Forms.Label();
            cmbRepairContainer = new ModernComboBox();
            btnAddRepairFiles = new ModernButton();
            btnDiagnoseAll = new ModernButton();
            pnlPaths = new ModernCardPanel();
            tlpPaths = new System.Windows.Forms.TableLayoutPanel();
            lblReferenceFile = new System.Windows.Forms.Label();
            txtReferenceFile = new ModernTextBox();
            btnBrowseReference = new ModernButton();
            lblReferenceHint = new System.Windows.Forms.Label();
            lblRepairDest = new System.Windows.Forms.Label();
            txtRepairDestFolder = new ModernTextBox();
            btnBrowseRepairDest = new ModernButton();
            tlpWork = new System.Windows.Forms.TableLayoutPanel();
            pnlFilesCard = new ModernCardPanel();
            tlpFilesCard = new System.Windows.Forms.TableLayoutPanel();
            lblFilesTitle = new System.Windows.Forms.Label();
            lvRepairFiles = new ModernListView();
            colRepairFile = new System.Windows.Forms.ColumnHeader();
            colRepairDiagnosis = new System.Windows.Forms.ColumnHeader();
            colRepairStatus = new System.Windows.Forms.ColumnHeader();
            pnlLogCard = new ModernCardPanel();
            tlpLogCard = new System.Windows.Forms.TableLayoutPanel();
            lblLogTitle = new System.Windows.Forms.Label();
            txtRepairLog = new ModernRichTextBox();
            tlpProgress = new System.Windows.Forms.TableLayoutPanel();
            prgRepair = new ModernProgressBar();
            lblRepairStatus = new System.Windows.Forms.Label();
            tlpFooter = new System.Windows.Forms.TableLayoutPanel();
            lblFooterNote = new System.Windows.Forms.Label();
            btnStartRepair = new ModernButton();
            btnOpenRepairedFolder = new ModernButton();
            btnCloseRepair = new ModernButton();
            ofdRepair = new System.Windows.Forms.OpenFileDialog();
            ofdReference = new System.Windows.Forms.OpenFileDialog();
            fbdRepairDest = new System.Windows.Forms.FolderBrowserDialog();

            tlpMain.SuspendLayout();
            pnlSetup.SuspendLayout();
            tlpSetup.SuspendLayout();
            pnlPaths.SuspendLayout();
            tlpPaths.SuspendLayout();
            tlpWork.SuspendLayout();
            pnlFilesCard.SuspendLayout();
            tlpFilesCard.SuspendLayout();
            pnlLogCard.SuspendLayout();
            tlpLogCard.SuspendLayout();
            tlpProgress.SuspendLayout();
            tlpFooter.SuspendLayout();
            SuspendLayout();

            // 
            // lblRepairMode
            // 
            lblRepairMode.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblRepairMode.AutoSize = true;
            lblRepairMode.Margin = new System.Windows.Forms.Padding(0, 4, 8, 4);
            lblRepairMode.Name = "lblRepairMode";
            lblRepairMode.TabIndex = 0;
            lblRepairMode.Text = "Repair Mode";

            // 
            // cmbRepairTier
            // 
            cmbRepairTier.AccessibleName = "Repair escalation mode";
            cmbRepairTier.Anchor = System.Windows.Forms.AnchorStyles.Left;
            cmbRepairTier.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbRepairTier.FormattingEnabled = true;
            cmbRepairTier.Items.AddRange(new object[]
            {
                "Auto (Tier 1 -> Tier 2 -> Tier 3)",
                "Tier 1: Lossless Remux Only",
                "Tier 2: Tolerant Re-encode",
                "Tier 3: Stream Salvage",
                "Reference moov Recovery"
            });
            cmbRepairTier.Margin = new System.Windows.Forms.Padding(0, 2, 10, 2);
            cmbRepairTier.Name = "cmbRepairTier";
            cmbRepairTier.Size = new System.Drawing.Size(210, 24);
            cmbRepairTier.TabIndex = 1;

            // 
            // lblRepairContainer
            // 
            lblRepairContainer.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblRepairContainer.AutoSize = true;
            lblRepairContainer.Margin = new System.Windows.Forms.Padding(0, 4, 8, 4);
            lblRepairContainer.Name = "lblRepairContainer";
            lblRepairContainer.TabIndex = 2;
            lblRepairContainer.Text = "Output Format";

            // 
            // cmbRepairContainer
            // 
            cmbRepairContainer.AccessibleName = "Repair output container format";
            cmbRepairContainer.Anchor = System.Windows.Forms.AnchorStyles.Left;
            cmbRepairContainer.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbRepairContainer.FormattingEnabled = true;
            cmbRepairContainer.Items.AddRange(new object[]
            {
                "MKV (Most Tolerant)",
                "MP4",
                "MOV"
            });
            cmbRepairContainer.Margin = new System.Windows.Forms.Padding(0, 2, 8, 2);
            cmbRepairContainer.Name = "cmbRepairContainer";
            cmbRepairContainer.Size = new System.Drawing.Size(160, 24);
            cmbRepairContainer.TabIndex = 3;

            // 
            // btnAddRepairFiles
            // 
            btnAddRepairFiles.AccessibleName = "Add broken media files for repair";
            btnAddRepairFiles.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnAddRepairFiles.Margin = new System.Windows.Forms.Padding(0, 0, 6, 0);
            btnAddRepairFiles.Name = "btnAddRepairFiles";
            btnAddRepairFiles.Size = new System.Drawing.Size(92, 26);
            btnAddRepairFiles.TabIndex = 4;
            btnAddRepairFiles.Text = "&Add Files...";
            btnAddRepairFiles.UseVisualStyleBackColor = true;
            btnAddRepairFiles.Click += btnAddRepairFiles_Click;

            // 
            // btnDiagnoseAll
            // 
            btnDiagnoseAll.AccessibleName = "Diagnose queued repair files";
            btnDiagnoseAll.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnDiagnoseAll.Margin = new System.Windows.Forms.Padding(0);
            btnDiagnoseAll.Name = "btnDiagnoseAll";
            btnDiagnoseAll.Size = new System.Drawing.Size(84, 26);
            btnDiagnoseAll.TabIndex = 5;
            btnDiagnoseAll.Text = "&Diagnose";
            btnDiagnoseAll.UseVisualStyleBackColor = true;
            btnDiagnoseAll.Click += btnDiagnoseAll_Click;

            // 
            // tlpSetup
            // 
            tlpSetup.AutoSize = true;
            tlpSetup.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpSetup.ColumnCount = 7;
            tlpSetup.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSetup.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSetup.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSetup.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSetup.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpSetup.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSetup.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpSetup.Controls.Add(lblRepairMode, 0, 0);
            tlpSetup.Controls.Add(cmbRepairTier, 1, 0);
            tlpSetup.Controls.Add(lblRepairContainer, 2, 0);
            tlpSetup.Controls.Add(cmbRepairContainer, 3, 0);
            tlpSetup.Controls.Add(btnAddRepairFiles, 5, 0);
            tlpSetup.Controls.Add(btnDiagnoseAll, 6, 0);
            tlpSetup.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpSetup.Name = "tlpSetup";
            tlpSetup.RowCount = 1;
            tlpSetup.RowStyles.Add(new System.Windows.Forms.RowStyle());

            // 
            // pnlSetup
            // 
            pnlSetup.AutoSize = true;
            pnlSetup.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            pnlSetup.Controls.Add(tlpSetup);
            pnlSetup.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlSetup.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            pnlSetup.Name = "pnlSetup";
            pnlSetup.Padding = new System.Windows.Forms.Padding(10, 8, 10, 8);
            pnlSetup.TabIndex = 0;

            // 
            // lblReferenceFile
            // 
            lblReferenceFile.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblReferenceFile.AutoSize = true;
            lblReferenceFile.Margin = new System.Windows.Forms.Padding(0, 4, 8, 4);
            lblReferenceFile.Name = "lblReferenceFile";
            lblReferenceFile.TabIndex = 0;
            lblReferenceFile.Text = "Reference Clip";

            // 
            // txtReferenceFile
            // 
            txtReferenceFile.AccessibleName = "Healthy reference MP4 or MOV clip path";
            txtReferenceFile.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            txtReferenceFile.Margin = new System.Windows.Forms.Padding(0, 2, 6, 2);
            txtReferenceFile.Name = "txtReferenceFile";
            txtReferenceFile.TabIndex = 1;

            // 
            // btnBrowseReference
            // 
            btnBrowseReference.AccessibleName = "Browse healthy reference clip";
            btnBrowseReference.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnBrowseReference.Margin = new System.Windows.Forms.Padding(0, 2, 10, 2);
            btnBrowseReference.Name = "btnBrowseReference";
            btnBrowseReference.Size = new System.Drawing.Size(76, 24);
            btnBrowseReference.TabIndex = 2;
            btnBrowseReference.Text = "Browse...";
            btnBrowseReference.UseVisualStyleBackColor = true;
            btnBrowseReference.Click += btnBrowseReference_Click;

            // 
            // lblReferenceHint
            // 
            lblReferenceHint.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblReferenceHint.AutoSize = true;
            lblReferenceHint.Font = new System.Drawing.Font("Segoe UI", 8.25F);
            lblReferenceHint.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
            lblReferenceHint.Name = "lblReferenceHint";
            lblReferenceHint.TabIndex = 3;
            lblReferenceHint.Text = "Needed only when moov index is missing";

            // 
            // lblRepairDest
            // 
            lblRepairDest.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblRepairDest.AutoSize = true;
            lblRepairDest.Margin = new System.Windows.Forms.Padding(0, 4, 8, 4);
            lblRepairDest.Name = "lblRepairDest";
            lblRepairDest.TabIndex = 4;
            lblRepairDest.Text = "Output Folder";

            // 
            // txtRepairDestFolder
            // 
            txtRepairDestFolder.AccessibleName = "Repair destination folder path";
            txtRepairDestFolder.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            txtRepairDestFolder.Margin = new System.Windows.Forms.Padding(0, 2, 6, 2);
            txtRepairDestFolder.Name = "txtRepairDestFolder";
            txtRepairDestFolder.PlaceholderText = "Same folder as source file (default)";
            txtRepairDestFolder.TabIndex = 5;

            // 
            // btnBrowseRepairDest
            // 
            btnBrowseRepairDest.AccessibleName = "Browse repair destination folder";
            btnBrowseRepairDest.Anchor = System.Windows.Forms.AnchorStyles.Left;
            btnBrowseRepairDest.Margin = new System.Windows.Forms.Padding(0, 2, 0, 2);
            btnBrowseRepairDest.Name = "btnBrowseRepairDest";
            btnBrowseRepairDest.Size = new System.Drawing.Size(76, 24);
            btnBrowseRepairDest.TabIndex = 6;
            btnBrowseRepairDest.Text = "Browse...";
            btnBrowseRepairDest.UseVisualStyleBackColor = true;
            btnBrowseRepairDest.Click += btnBrowseRepairDest_Click;

            // 
            // tlpPaths
            // 
            tlpPaths.AutoSize = true;
            tlpPaths.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpPaths.ColumnCount = 4;
            tlpPaths.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpPaths.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpPaths.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpPaths.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpPaths.Controls.Add(lblReferenceFile, 0, 0);
            tlpPaths.Controls.Add(txtReferenceFile, 1, 0);
            tlpPaths.Controls.Add(btnBrowseReference, 2, 0);
            tlpPaths.Controls.Add(lblReferenceHint, 3, 0);
            tlpPaths.Controls.Add(lblRepairDest, 0, 1);
            tlpPaths.Controls.Add(txtRepairDestFolder, 1, 1);
            tlpPaths.Controls.Add(btnBrowseRepairDest, 2, 1);
            tlpPaths.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpPaths.Name = "tlpPaths";
            tlpPaths.RowCount = 2;
            tlpPaths.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpPaths.RowStyles.Add(new System.Windows.Forms.RowStyle());

            // 
            // pnlPaths
            // 
            pnlPaths.AutoSize = true;
            pnlPaths.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            pnlPaths.Controls.Add(tlpPaths);
            pnlPaths.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlPaths.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            pnlPaths.Name = "pnlPaths";
            pnlPaths.Padding = new System.Windows.Forms.Padding(10, 8, 10, 8);
            pnlPaths.TabIndex = 1;

            // 
            // lblFilesTitle
            // 
            lblFilesTitle.AutoSize = true;
            lblFilesTitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            lblFilesTitle.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            lblFilesTitle.Name = "lblFilesTitle";
            lblFilesTitle.TabIndex = 0;
            lblFilesTitle.Text = "Repair Targets";

            // 
            // lvRepairFiles
            // 
            lvRepairFiles.AccessibleName = "Corrupted media repair targets";
            lvRepairFiles.BorderStyle = System.Windows.Forms.BorderStyle.None;
            lvRepairFiles.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] { colRepairFile, colRepairDiagnosis, colRepairStatus });
            lvRepairFiles.Dock = System.Windows.Forms.DockStyle.Fill;
            lvRepairFiles.FullRowSelect = true;
            lvRepairFiles.MultiSelect = false;
            lvRepairFiles.Name = "lvRepairFiles";
            lvRepairFiles.ShowItemToolTips = true;
            lvRepairFiles.TabIndex = 1;
            lvRepairFiles.View = System.Windows.Forms.View.Details;

            colRepairFile.Text = "File";
            colRepairFile.Width = 240;
            colRepairDiagnosis.Text = "Diagnosis";
            colRepairDiagnosis.Width = 260;
            colRepairStatus.Text = "Status";
            colRepairStatus.Width = 170;

            // 
            // tlpFilesCard
            // 
            tlpFilesCard.ColumnCount = 1;
            tlpFilesCard.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpFilesCard.Controls.Add(lblFilesTitle, 0, 0);
            tlpFilesCard.Controls.Add(lvRepairFiles, 0, 1);
            tlpFilesCard.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpFilesCard.Name = "tlpFilesCard";
            tlpFilesCard.RowCount = 2;
            tlpFilesCard.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpFilesCard.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));

            // 
            // pnlFilesCard
            // 
            pnlFilesCard.Controls.Add(tlpFilesCard);
            pnlFilesCard.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlFilesCard.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            pnlFilesCard.Name = "pnlFilesCard";
            pnlFilesCard.Padding = new System.Windows.Forms.Padding(10, 8, 10, 8);
            pnlFilesCard.TabIndex = 0;

            // 
            // lblLogTitle
            // 
            lblLogTitle.AutoSize = true;
            lblLogTitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            lblLogTitle.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            lblLogTitle.Name = "lblLogTitle";
            lblLogTitle.TabIndex = 0;
            lblLogTitle.Text = "Repair Diagnostics & Log";

            // 
            // txtRepairLog
            // 
            txtRepairLog.AccessibleName = "Repair log output";
            txtRepairLog.BorderStyle = System.Windows.Forms.BorderStyle.None;
            txtRepairLog.Dock = System.Windows.Forms.DockStyle.Fill;
            txtRepairLog.Font = new System.Drawing.Font("Consolas", 8.5F);
            txtRepairLog.Name = "txtRepairLog";
            txtRepairLog.ReadOnly = true;
            txtRepairLog.TabIndex = 1;
            txtRepairLog.Text = "";
            txtRepairLog.WordWrap = true;

            // 
            // tlpLogCard
            // 
            tlpLogCard.ColumnCount = 1;
            tlpLogCard.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpLogCard.Controls.Add(lblLogTitle, 0, 0);
            tlpLogCard.Controls.Add(txtRepairLog, 0, 1);
            tlpLogCard.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpLogCard.Name = "tlpLogCard";
            tlpLogCard.RowCount = 2;
            tlpLogCard.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpLogCard.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));

            // 
            // pnlLogCard
            // 
            pnlLogCard.Controls.Add(tlpLogCard);
            pnlLogCard.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlLogCard.Margin = new System.Windows.Forms.Padding(0);
            pnlLogCard.Name = "pnlLogCard";
            pnlLogCard.Padding = new System.Windows.Forms.Padding(10, 8, 10, 8);
            pnlLogCard.TabIndex = 1;

            // 
            // tlpWork
            // 
            tlpWork.ColumnCount = 1;
            tlpWork.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpWork.Controls.Add(pnlFilesCard, 0, 0);
            tlpWork.Controls.Add(pnlLogCard, 0, 1);
            tlpWork.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpWork.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            tlpWork.Name = "tlpWork";
            tlpWork.RowCount = 2;
            tlpWork.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 55F));
            tlpWork.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 45F));
            tlpWork.TabIndex = 2;

            // 
            // prgRepair
            // 
            prgRepair.AccessibleName = "Repair progress";
            prgRepair.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            prgRepair.Margin = new System.Windows.Forms.Padding(0, 2, 12, 2);
            prgRepair.Name = "prgRepair";
            prgRepair.Size = new System.Drawing.Size(220, 16);
            prgRepair.TabIndex = 0;

            // 
            // lblRepairStatus
            // 
            lblRepairStatus.AccessibleDescription = "Repair progress status";
            lblRepairStatus.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            lblRepairStatus.AutoSize = true;
            lblRepairStatus.Name = "lblRepairStatus";
            lblRepairStatus.TabIndex = 1;
            lblRepairStatus.Text = "Ready.";

            // 
            // tlpProgress
            // 
            tlpProgress.AutoSize = true;
            tlpProgress.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpProgress.ColumnCount = 2;
            tlpProgress.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpProgress.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpProgress.Controls.Add(prgRepair, 0, 0);
            tlpProgress.Controls.Add(lblRepairStatus, 1, 0);
            tlpProgress.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpProgress.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            tlpProgress.Name = "tlpProgress";
            tlpProgress.RowCount = 1;
            tlpProgress.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpProgress.TabIndex = 3;

            // 
            // lblFooterNote
            // 
            lblFooterNote.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblFooterNote.AutoSize = true;
            lblFooterNote.Name = "lblFooterNote";
            lblFooterNote.TabIndex = 0;
            lblFooterNote.Text = "Source files are never modified; repaired outputs use _repaired naming.";

            // 
            // btnStartRepair
            // 
            btnStartRepair.AccessibleName = "Start or cancel media repair";
            btnStartRepair.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnStartRepair.Margin = new System.Windows.Forms.Padding(0, 0, 8, 0);
            btnStartRepair.Name = "btnStartRepair";
            btnStartRepair.Size = new System.Drawing.Size(116, 28);
            btnStartRepair.TabIndex = 1;
            btnStartRepair.Text = "&Start Repair";
            btnStartRepair.UseVisualStyleBackColor = true;
            btnStartRepair.Click += btnStartRepair_Click;

            // 
            // btnOpenRepairedFolder
            // 
            btnOpenRepairedFolder.AccessibleName = "Open repaired output folder";
            btnOpenRepairedFolder.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnOpenRepairedFolder.Enabled = false;
            btnOpenRepairedFolder.Margin = new System.Windows.Forms.Padding(0, 0, 8, 0);
            btnOpenRepairedFolder.Name = "btnOpenRepairedFolder";
            btnOpenRepairedFolder.Size = new System.Drawing.Size(106, 28);
            btnOpenRepairedFolder.TabIndex = 2;
            btnOpenRepairedFolder.Text = "Open &Output";
            btnOpenRepairedFolder.UseVisualStyleBackColor = true;
            btnOpenRepairedFolder.Click += btnOpenRepairedFolder_Click;

            // 
            // btnCloseRepair
            // 
            btnCloseRepair.AccessibleName = "Close repair dialog";
            btnCloseRepair.Anchor = System.Windows.Forms.AnchorStyles.Right;
            btnCloseRepair.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            btnCloseRepair.Name = "btnCloseRepair";
            btnCloseRepair.Size = new System.Drawing.Size(84, 28);
            btnCloseRepair.TabIndex = 3;
            btnCloseRepair.Text = "Close";
            btnCloseRepair.UseVisualStyleBackColor = true;
            btnCloseRepair.Click += btnCloseRepair_Click;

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
            tlpFooter.Controls.Add(lblFooterNote, 0, 0);
            tlpFooter.Controls.Add(btnStartRepair, 1, 0);
            tlpFooter.Controls.Add(btnOpenRepairedFolder, 2, 0);
            tlpFooter.Controls.Add(btnCloseRepair, 3, 0);
            tlpFooter.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpFooter.Name = "tlpFooter";
            tlpFooter.RowCount = 1;
            tlpFooter.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpFooter.TabIndex = 4;

            // 
            // tlpMain
            // 
            tlpMain.ColumnCount = 1;
            tlpMain.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpMain.Controls.Add(pnlSetup, 0, 0);
            tlpMain.Controls.Add(pnlPaths, 0, 1);
            tlpMain.Controls.Add(tlpWork, 0, 2);
            tlpMain.Controls.Add(tlpProgress, 0, 3);
            tlpMain.Controls.Add(tlpFooter, 0, 4);
            tlpMain.Dock = System.Windows.Forms.DockStyle.Fill;
            tlpMain.Name = "tlpMain";
            tlpMain.Padding = new System.Windows.Forms.Padding(12);
            tlpMain.RowCount = 5;
            tlpMain.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpMain.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpMain.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpMain.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpMain.RowStyles.Add(new System.Windows.Forms.RowStyle());

            // 
            // Dialogs
            // 
            ofdRepair.Multiselect = true;
            ofdRepair.Title = "Select Corrupted Media Files";
            ofdRepair.Filter = "Media Files|*.mp4;*.mov;*.m4v;*.mkv;*.ts;*.m2ts;*.avi;*.webm;*.flv;*.3gp;*.mp3;*.aac;*.flac;*.wav|All Files|*.*";

            ofdReference.Multiselect = false;
            ofdReference.Title = "Select Healthy Reference MP4/MOV Clip";
            ofdReference.Filter = "MP4/MOV Video|*.mp4;*.mov;*.m4v;*.3gp|All Files|*.*";

            fbdRepairDest.Description = "Select folder for repaired media outputs";

            // 
            // RepairMediaForm
            // 
            AcceptButton = btnStartRepair;
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            CancelButton = btnCloseRepair;
            ClientSize = new System.Drawing.Size(900, 580);
            Controls.Add(tlpMain);
            MinimumSize = new System.Drawing.Size(840, 520);
            Name = "RepairMediaForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "Repair Corrupted Media";

            tlpMain.ResumeLayout(false);
            tlpMain.PerformLayout();
            pnlSetup.ResumeLayout(false);
            pnlSetup.PerformLayout();
            tlpSetup.ResumeLayout(false);
            tlpSetup.PerformLayout();
            pnlPaths.ResumeLayout(false);
            pnlPaths.PerformLayout();
            tlpPaths.ResumeLayout(false);
            tlpPaths.PerformLayout();
            tlpWork.ResumeLayout(false);
            pnlFilesCard.ResumeLayout(false);
            tlpFilesCard.ResumeLayout(false);
            tlpFilesCard.PerformLayout();
            pnlLogCard.ResumeLayout(false);
            tlpLogCard.ResumeLayout(false);
            tlpLogCard.PerformLayout();
            tlpProgress.ResumeLayout(false);
            tlpProgress.PerformLayout();
            tlpFooter.ResumeLayout(false);
            tlpFooter.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel tlpMain;
        private ModernCardPanel pnlSetup;
        private System.Windows.Forms.TableLayoutPanel tlpSetup;
        private System.Windows.Forms.Label lblRepairMode;
        private ModernComboBox cmbRepairTier;
        private System.Windows.Forms.Label lblRepairContainer;
        private ModernComboBox cmbRepairContainer;
        private ModernButton btnAddRepairFiles;
        private ModernButton btnDiagnoseAll;
        private ModernCardPanel pnlPaths;
        private System.Windows.Forms.TableLayoutPanel tlpPaths;
        private System.Windows.Forms.Label lblReferenceFile;
        private ModernTextBox txtReferenceFile;
        private ModernButton btnBrowseReference;
        private System.Windows.Forms.Label lblReferenceHint;
        private System.Windows.Forms.Label lblRepairDest;
        private ModernTextBox txtRepairDestFolder;
        private ModernButton btnBrowseRepairDest;
        private System.Windows.Forms.TableLayoutPanel tlpWork;
        private ModernCardPanel pnlFilesCard;
        private System.Windows.Forms.TableLayoutPanel tlpFilesCard;
        private System.Windows.Forms.Label lblFilesTitle;
        private ModernListView lvRepairFiles;
        private System.Windows.Forms.ColumnHeader colRepairFile;
        private System.Windows.Forms.ColumnHeader colRepairDiagnosis;
        private System.Windows.Forms.ColumnHeader colRepairStatus;
        private ModernCardPanel pnlLogCard;
        private System.Windows.Forms.TableLayoutPanel tlpLogCard;
        private System.Windows.Forms.Label lblLogTitle;
        private ModernRichTextBox txtRepairLog;
        private System.Windows.Forms.TableLayoutPanel tlpProgress;
        private ModernProgressBar prgRepair;
        private System.Windows.Forms.Label lblRepairStatus;
        private System.Windows.Forms.TableLayoutPanel tlpFooter;
        private System.Windows.Forms.Label lblFooterNote;
        private ModernButton btnStartRepair;
        private ModernButton btnOpenRepairedFolder;
        private ModernButton btnCloseRepair;
        private System.Windows.Forms.OpenFileDialog ofdRepair;
        private System.Windows.Forms.OpenFileDialog ofdReference;
        private System.Windows.Forms.FolderBrowserDialog fbdRepairDest;
    }
}
