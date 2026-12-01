namespace AliHaFFMPEG
{
    partial class AboutForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
                _cts.Dispose();
                components?.Dispose();
            }

            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            lblTitle = new System.Windows.Forms.Label();
            lblVersion = new System.Windows.Forms.Label();
            lblAuthor = new System.Windows.Forms.Label();
            lblDescription = new System.Windows.Forms.Label();
            lblFfmpeg = new System.Windows.Forms.Label();
            lblStatus = new System.Windows.Forms.Label();
            lnkReleases = new System.Windows.Forms.LinkLabel();
            lnkGithub = new System.Windows.Forms.LinkLabel();
            btnCheckUpdate = new ModernButton();
            btnInstallUpdate = new ModernButton();
            btnDownloadFfmpeg = new ModernButton();
            btnOpenDataFolder = new ModernButton();
            btnExplorerMenu = new ModernButton();
            lblRigayaHeader = new System.Windows.Forms.Label();
            tlpRigaya = new System.Windows.Forms.TableLayoutPanel();
            lblRigayaNvEncStatus = new System.Windows.Forms.Label();
            btnBrowseNvEnc = new ModernButton();
            btnClearNvEnc = new ModernButton();
            btnDownloadNvEnc = new ModernButton();
            lblRigayaQsvEncStatus = new System.Windows.Forms.Label();
            btnBrowseQsvEnc = new ModernButton();
            btnClearQsvEnc = new ModernButton();
            btnDownloadQsvEnc = new ModernButton();
            lblRigayaVceEncStatus = new System.Windows.Forms.Label();
            btnBrowseVceEnc = new ModernButton();
            btnClearVceEnc = new ModernButton();
            btnDownloadVceEnc = new ModernButton();
            progressBar1 = new ModernProgressBar();
            btnClose = new ModernButton();
            tlpRigaya.SuspendLayout();
            SuspendLayout();
            // 
            // lblTitle
            // 
            lblTitle.AutoSize = true;
            lblTitle.Font = new System.Drawing.Font("Segoe UI", 16F, System.Drawing.FontStyle.Bold);
            lblTitle.Location = new System.Drawing.Point(20, 18);
            lblTitle.Name = "lblTitle";
            lblTitle.TabIndex = 0;
            lblTitle.Text = "AliHa FFMPEG";
            // 
            // lblVersion
            // 
            lblVersion.AutoSize = true;
            lblVersion.Location = new System.Drawing.Point(22, 54);
            lblVersion.Name = "lblVersion";
            lblVersion.TabIndex = 1;
            lblVersion.Text = "Version";
            // 
            // lblAuthor
            // 
            lblAuthor.AutoSize = true;
            lblAuthor.Location = new System.Drawing.Point(22, 76);
            lblAuthor.Name = "lblAuthor";
            lblAuthor.TabIndex = 2;
            lblAuthor.Text = "Author: Ali Hamidi";
            // 
            // lblDescription
            // 
            lblDescription.AutoSize = true;
            lblDescription.Location = new System.Drawing.Point(22, 98);
            lblDescription.MaximumSize = new System.Drawing.Size(520, 0);
            lblDescription.Name = "lblDescription";
            lblDescription.TabIndex = 3;
            lblDescription.Text = "A friendly Windows GUI for ffmpeg: batch-convert audio and video with presets, real progress and ETA. No command line required.";
            // 
            // lblFfmpeg
            // 
            lblFfmpeg.AutoSize = true;
            lblFfmpeg.ForeColor = System.Drawing.Color.FromArgb(85, 85, 85);
            lblFfmpeg.Location = new System.Drawing.Point(22, 138);
            lblFfmpeg.MaximumSize = new System.Drawing.Size(520, 0);
            lblFfmpeg.Name = "lblFfmpeg";
            lblFfmpeg.TabIndex = 4;
            lblFfmpeg.Text = "ffmpeg";
            // 
            // lblStatus
            // 
            lblStatus.AutoSize = true;
            lblStatus.Location = new System.Drawing.Point(22, 172);
            lblStatus.MaximumSize = new System.Drawing.Size(520, 0);
            lblStatus.Name = "lblStatus";
            lblStatus.TabIndex = 5;
            lblStatus.Text = "";
            // 
            // lnkReleases
            // 
            lnkReleases.AccessibleName = "Releases on GitHub";
            lnkReleases.ActiveLinkColor = System.Drawing.Color.FromArgb(0, 63, 115);
            lnkReleases.AutoSize = true;
            lnkReleases.LinkColor = System.Drawing.Color.FromArgb(0, 90, 158);
            lnkReleases.Location = new System.Drawing.Point(22, 206);
            lnkReleases.MaximumSize = new System.Drawing.Size(520, 0);
            lnkReleases.Name = "lnkReleases";
            lnkReleases.TabIndex = 6;
            lnkReleases.TabStop = true;
            lnkReleases.Text = "Releases on GitHub";
            lnkReleases.VisitedLinkColor = System.Drawing.Color.FromArgb(91, 44, 142);
            lnkReleases.LinkClicked += lnkReleases_LinkClicked;
            // 
            // lnkGithub
            // 
            lnkGithub.AccessibleName = "Source code on GitHub";
            lnkGithub.ActiveLinkColor = System.Drawing.Color.FromArgb(0, 63, 115);
            lnkGithub.AutoSize = true;
            lnkGithub.LinkColor = System.Drawing.Color.FromArgb(0, 90, 158);
            lnkGithub.Location = new System.Drawing.Point(22, 228);
            lnkGithub.MaximumSize = new System.Drawing.Size(520, 0);
            lnkGithub.Name = "lnkGithub";
            lnkGithub.TabIndex = 7;
            lnkGithub.TabStop = true;
            lnkGithub.Text = "Source code on GitHub";
            lnkGithub.VisitedLinkColor = System.Drawing.Color.FromArgb(91, 44, 142);
            lnkGithub.LinkClicked += lnkGithub_LinkClicked;
            // 
            // btnCheckUpdate
            // 
            btnCheckUpdate.Location = new System.Drawing.Point(22, 256);
            btnCheckUpdate.Name = "btnCheckUpdate";
            btnCheckUpdate.Size = new System.Drawing.Size(170, 30);
            btnCheckUpdate.TabIndex = 8;
            btnCheckUpdate.Text = "Check for updates";
            btnCheckUpdate.UseVisualStyleBackColor = true;
            btnCheckUpdate.Click += btnCheckUpdate_Click;
            // 
            // btnInstallUpdate
            // 
            btnInstallUpdate.Enabled = false;
            btnInstallUpdate.Location = new System.Drawing.Point(202, 256);
            btnInstallUpdate.Name = "btnInstallUpdate";
            btnInstallUpdate.Size = new System.Drawing.Size(190, 30);
            btnInstallUpdate.TabIndex = 9;
            btnInstallUpdate.Text = "Download and install";
            btnInstallUpdate.UseVisualStyleBackColor = true;
            btnInstallUpdate.Click += btnInstallUpdate_Click;
            // 
            // btnDownloadFfmpeg
            // 
            btnDownloadFfmpeg.Location = new System.Drawing.Point(22, 294);
            btnDownloadFfmpeg.Name = "btnDownloadFfmpeg";
            btnDownloadFfmpeg.Size = new System.Drawing.Size(170, 30);
            btnDownloadFfmpeg.TabIndex = 10;
            btnDownloadFfmpeg.Text = "Download ffmpeg";
            btnDownloadFfmpeg.UseVisualStyleBackColor = true;
            btnDownloadFfmpeg.Click += btnDownloadFfmpeg_Click;
            // 
            // btnOpenDataFolder
            // 
            btnOpenDataFolder.Location = new System.Drawing.Point(202, 294);
            btnOpenDataFolder.Name = "btnOpenDataFolder";
            btnOpenDataFolder.Size = new System.Drawing.Size(190, 30);
            btnOpenDataFolder.TabIndex = 11;
            btnOpenDataFolder.Text = "Open data folder";
            btnOpenDataFolder.UseVisualStyleBackColor = true;
            btnOpenDataFolder.Click += btnOpenDataFolder_Click;
            // 
            // btnExplorerMenu
            // 
            btnExplorerMenu.AccessibleDescription = "Add, update, or remove the Windows Explorer right-click context menu for folders and supported media files.";
            btnExplorerMenu.Location = new System.Drawing.Point(22, 332);
            btnExplorerMenu.Name = "btnExplorerMenu";
            btnExplorerMenu.Size = new System.Drawing.Size(240, 30);
            btnExplorerMenu.TabIndex = 12;
            btnExplorerMenu.Text = "Add Explorer menu";
            btnExplorerMenu.UseVisualStyleBackColor = true;
            btnExplorerMenu.Click += btnExplorerMenu_Click;
            // 
            // lblRigayaHeader
            // 
            lblRigayaHeader.AutoSize = true;
            lblRigayaHeader.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            lblRigayaHeader.Location = new System.Drawing.Point(22, 370);
            lblRigayaHeader.MaximumSize = new System.Drawing.Size(520, 0);
            lblRigayaHeader.Name = "lblRigayaHeader";
            lblRigayaHeader.TabIndex = 13;
            lblRigayaHeader.Text = "Optional Turbo GPU Backends (Download activates only for confirmed GPU hardware)";
            // 
            // lblRigayaNvEncStatus
            // 
            lblRigayaNvEncStatus.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblRigayaNvEncStatus.AutoSize = true;
            lblRigayaNvEncStatus.Margin = new System.Windows.Forms.Padding(0, 4, 6, 4);
            lblRigayaNvEncStatus.Name = "lblRigayaNvEncStatus";
            lblRigayaNvEncStatus.TabIndex = 0;
            lblRigayaNvEncStatus.Text = "NVEncC: checking...";
            // 
            // btnBrowseNvEnc
            // 
            btnBrowseNvEnc.AccessibleName = "Browse for NVEncC64.exe";
            btnBrowseNvEnc.Margin = new System.Windows.Forms.Padding(0, 2, 4, 2);
            btnBrowseNvEnc.Name = "btnBrowseNvEnc";
            btnBrowseNvEnc.Size = new System.Drawing.Size(68, 25);
            btnBrowseNvEnc.TabIndex = 1;
            btnBrowseNvEnc.Text = "Browse...";
            btnBrowseNvEnc.UseVisualStyleBackColor = true;
            btnBrowseNvEnc.Click += (_, _) => BrowseRigayaTool(Core.RigayaVendor.NvEncC);
            // 
            // btnClearNvEnc
            // 
            btnClearNvEnc.AccessibleName = "Clear custom NVEncC path";
            btnClearNvEnc.Enabled = false;
            btnClearNvEnc.Margin = new System.Windows.Forms.Padding(0, 2, 4, 2);
            btnClearNvEnc.Name = "btnClearNvEnc";
            btnClearNvEnc.Size = new System.Drawing.Size(54, 25);
            btnClearNvEnc.TabIndex = 2;
            btnClearNvEnc.Text = "Clear";
            btnClearNvEnc.UseVisualStyleBackColor = true;
            btnClearNvEnc.Click += (_, _) => ClearRigayaTool(Core.RigayaVendor.NvEncC);
            // 
            // btnDownloadNvEnc
            // 
            btnDownloadNvEnc.AccessibleName = "Download latest NVEncC release";
            btnDownloadNvEnc.Enabled = false;
            btnDownloadNvEnc.Margin = new System.Windows.Forms.Padding(0, 2, 0, 2);
            btnDownloadNvEnc.Name = "btnDownloadNvEnc";
            btnDownloadNvEnc.Size = new System.Drawing.Size(82, 25);
            btnDownloadNvEnc.TabIndex = 3;
            btnDownloadNvEnc.Text = "Download";
            btnDownloadNvEnc.UseVisualStyleBackColor = true;
            btnDownloadNvEnc.Click += (_, _) => _ = DownloadRigayaToolAsync(Core.RigayaVendor.NvEncC);
            // 
            // lblRigayaQsvEncStatus
            // 
            lblRigayaQsvEncStatus.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblRigayaQsvEncStatus.AutoSize = true;
            lblRigayaQsvEncStatus.Margin = new System.Windows.Forms.Padding(0, 4, 6, 4);
            lblRigayaQsvEncStatus.Name = "lblRigayaQsvEncStatus";
            lblRigayaQsvEncStatus.TabIndex = 4;
            lblRigayaQsvEncStatus.Text = "QSVEncC: checking...";
            // 
            // btnBrowseQsvEnc
            // 
            btnBrowseQsvEnc.AccessibleName = "Browse for QSVEncC64.exe";
            btnBrowseQsvEnc.Margin = new System.Windows.Forms.Padding(0, 2, 4, 2);
            btnBrowseQsvEnc.Name = "btnBrowseQsvEnc";
            btnBrowseQsvEnc.Size = new System.Drawing.Size(68, 25);
            btnBrowseQsvEnc.TabIndex = 5;
            btnBrowseQsvEnc.Text = "Browse...";
            btnBrowseQsvEnc.UseVisualStyleBackColor = true;
            btnBrowseQsvEnc.Click += (_, _) => BrowseRigayaTool(Core.RigayaVendor.QsvEncC);
            // 
            // btnClearQsvEnc
            // 
            btnClearQsvEnc.AccessibleName = "Clear custom QSVEncC path";
            btnClearQsvEnc.Enabled = false;
            btnClearQsvEnc.Margin = new System.Windows.Forms.Padding(0, 2, 4, 2);
            btnClearQsvEnc.Name = "btnClearQsvEnc";
            btnClearQsvEnc.Size = new System.Drawing.Size(54, 25);
            btnClearQsvEnc.TabIndex = 6;
            btnClearQsvEnc.Text = "Clear";
            btnClearQsvEnc.UseVisualStyleBackColor = true;
            btnClearQsvEnc.Click += (_, _) => ClearRigayaTool(Core.RigayaVendor.QsvEncC);
            // 
            // btnDownloadQsvEnc
            // 
            btnDownloadQsvEnc.AccessibleName = "Download latest QSVEncC release";
            btnDownloadQsvEnc.Enabled = false;
            btnDownloadQsvEnc.Margin = new System.Windows.Forms.Padding(0, 2, 0, 2);
            btnDownloadQsvEnc.Name = "btnDownloadQsvEnc";
            btnDownloadQsvEnc.Size = new System.Drawing.Size(82, 25);
            btnDownloadQsvEnc.TabIndex = 7;
            btnDownloadQsvEnc.Text = "Download";
            btnDownloadQsvEnc.UseVisualStyleBackColor = true;
            btnDownloadQsvEnc.Click += (_, _) => _ = DownloadRigayaToolAsync(Core.RigayaVendor.QsvEncC);
            // 
            // lblRigayaVceEncStatus
            // 
            lblRigayaVceEncStatus.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblRigayaVceEncStatus.AutoSize = true;
            lblRigayaVceEncStatus.Margin = new System.Windows.Forms.Padding(0, 4, 6, 4);
            lblRigayaVceEncStatus.Name = "lblRigayaVceEncStatus";
            lblRigayaVceEncStatus.TabIndex = 8;
            lblRigayaVceEncStatus.Text = "VCEEncC: checking...";
            // 
            // btnBrowseVceEnc
            // 
            btnBrowseVceEnc.AccessibleName = "Browse for VCEEncC64.exe";
            btnBrowseVceEnc.Margin = new System.Windows.Forms.Padding(0, 2, 4, 2);
            btnBrowseVceEnc.Name = "btnBrowseVceEnc";
            btnBrowseVceEnc.Size = new System.Drawing.Size(68, 25);
            btnBrowseVceEnc.TabIndex = 9;
            btnBrowseVceEnc.Text = "Browse...";
            btnBrowseVceEnc.UseVisualStyleBackColor = true;
            btnBrowseVceEnc.Click += (_, _) => BrowseRigayaTool(Core.RigayaVendor.VCEEncC);
            // 
            // btnClearVceEnc
            // 
            btnClearVceEnc.AccessibleName = "Clear custom VCEEncC path";
            btnClearVceEnc.Enabled = false;
            btnClearVceEnc.Margin = new System.Windows.Forms.Padding(0, 2, 4, 2);
            btnClearVceEnc.Name = "btnClearVceEnc";
            btnClearVceEnc.Size = new System.Drawing.Size(54, 25);
            btnClearVceEnc.TabIndex = 10;
            btnClearVceEnc.Text = "Clear";
            btnClearVceEnc.UseVisualStyleBackColor = true;
            btnClearVceEnc.Click += (_, _) => ClearRigayaTool(Core.RigayaVendor.VCEEncC);
            // 
            // btnDownloadVceEnc
            // 
            btnDownloadVceEnc.AccessibleName = "Download latest VCEEncC release";
            btnDownloadVceEnc.Enabled = false;
            btnDownloadVceEnc.Margin = new System.Windows.Forms.Padding(0, 2, 0, 2);
            btnDownloadVceEnc.Name = "btnDownloadVceEnc";
            btnDownloadVceEnc.Size = new System.Drawing.Size(82, 25);
            btnDownloadVceEnc.TabIndex = 11;
            btnDownloadVceEnc.Text = "Download";
            btnDownloadVceEnc.UseVisualStyleBackColor = true;
            btnDownloadVceEnc.Click += (_, _) => _ = DownloadRigayaToolAsync(Core.RigayaVendor.VCEEncC);
            // 
            // tlpRigaya
            // 
            tlpRigaya.AutoSize = true;
            tlpRigaya.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            tlpRigaya.ColumnCount = 4;
            tlpRigaya.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tlpRigaya.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpRigaya.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpRigaya.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            tlpRigaya.Controls.Add(lblRigayaNvEncStatus, 0, 0);
            tlpRigaya.Controls.Add(btnBrowseNvEnc, 1, 0);
            tlpRigaya.Controls.Add(btnClearNvEnc, 2, 0);
            tlpRigaya.Controls.Add(btnDownloadNvEnc, 3, 0);
            tlpRigaya.Controls.Add(lblRigayaQsvEncStatus, 0, 1);
            tlpRigaya.Controls.Add(btnBrowseQsvEnc, 1, 1);
            tlpRigaya.Controls.Add(btnClearQsvEnc, 2, 1);
            tlpRigaya.Controls.Add(btnDownloadQsvEnc, 3, 1);
            tlpRigaya.Controls.Add(lblRigayaVceEncStatus, 0, 2);
            tlpRigaya.Controls.Add(btnBrowseVceEnc, 1, 2);
            tlpRigaya.Controls.Add(btnClearVceEnc, 2, 2);
            tlpRigaya.Controls.Add(btnDownloadVceEnc, 3, 2);
            tlpRigaya.Location = new System.Drawing.Point(22, 394);
            tlpRigaya.MinimumSize = new System.Drawing.Size(520, 0);
            tlpRigaya.MaximumSize = new System.Drawing.Size(520, 0);
            tlpRigaya.Name = "tlpRigaya";
            tlpRigaya.RowCount = 3;
            tlpRigaya.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpRigaya.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpRigaya.RowStyles.Add(new System.Windows.Forms.RowStyle());
            tlpRigaya.TabIndex = 14;
            // 
            // progressBar1
            // 
            progressBar1.AccessibleName = "Download progress";
            progressBar1.Location = new System.Drawing.Point(22, 492);
            progressBar1.Name = "progressBar1";
            progressBar1.Size = new System.Drawing.Size(520, 12);
            progressBar1.TabIndex = 15;
            // 
            // btnClose
            // 
            btnClose.Location = new System.Drawing.Point(432, 514);
            btnClose.Name = "btnClose";
            btnClose.Size = new System.Drawing.Size(110, 30);
            btnClose.TabIndex = 16;
            btnClose.Text = "Close";
            btnClose.UseVisualStyleBackColor = true;
            btnClose.Click += btnClose_Click;
            // 
            // AboutForm
            // 
            AcceptButton = btnClose;
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            CancelButton = btnClose;
            ClientSize = new System.Drawing.Size(564, 560);
            Controls.Add(lblTitle);
            Controls.Add(lblVersion);
            Controls.Add(lblAuthor);
            Controls.Add(lblDescription);
            Controls.Add(lblFfmpeg);
            Controls.Add(lblStatus);
            Controls.Add(lnkReleases);
            Controls.Add(lnkGithub);
            Controls.Add(btnCheckUpdate);
            Controls.Add(btnInstallUpdate);
            Controls.Add(btnDownloadFfmpeg);
            Controls.Add(btnOpenDataFolder);
            Controls.Add(btnExplorerMenu);
            Controls.Add(lblRigayaHeader);
            Controls.Add(tlpRigaya);
            Controls.Add(progressBar1);
            Controls.Add(btnClose);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "AboutForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "About AliHa FFMPEG";
            tlpRigaya.ResumeLayout(false);
            tlpRigaya.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.Label lblVersion;
        private System.Windows.Forms.Label lblAuthor;
        private System.Windows.Forms.Label lblDescription;
        private System.Windows.Forms.Label lblFfmpeg;
        private System.Windows.Forms.Label lblStatus;
        private System.Windows.Forms.LinkLabel lnkReleases;
        private System.Windows.Forms.LinkLabel lnkGithub;
        private ModernButton btnCheckUpdate;
        private ModernButton btnInstallUpdate;
        private ModernButton btnDownloadFfmpeg;
        private ModernButton btnOpenDataFolder;
        private ModernButton btnExplorerMenu;
        private System.Windows.Forms.Label lblRigayaHeader;
        private System.Windows.Forms.TableLayoutPanel tlpRigaya;
        private System.Windows.Forms.Label lblRigayaNvEncStatus;
        private ModernButton btnBrowseNvEnc;
        private ModernButton btnClearNvEnc;
        private ModernButton btnDownloadNvEnc;
        private System.Windows.Forms.Label lblRigayaQsvEncStatus;
        private ModernButton btnBrowseQsvEnc;
        private ModernButton btnClearQsvEnc;
        private ModernButton btnDownloadQsvEnc;
        private System.Windows.Forms.Label lblRigayaVceEncStatus;
        private ModernButton btnBrowseVceEnc;
        private ModernButton btnClearVceEnc;
        private ModernButton btnDownloadVceEnc;
        private ModernProgressBar progressBar1;
        private ModernButton btnClose;
    }
}
