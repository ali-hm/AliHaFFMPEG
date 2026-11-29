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
            btnCheckUpdate = new System.Windows.Forms.Button();
            btnInstallUpdate = new System.Windows.Forms.Button();
            btnDownloadFfmpeg = new System.Windows.Forms.Button();
            btnOpenDataFolder = new System.Windows.Forms.Button();
            btnExplorerMenu = new System.Windows.Forms.Button();
            progressBar1 = new System.Windows.Forms.ProgressBar();
            btnClose = new System.Windows.Forms.Button();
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
            // progressBar1
            // 
            progressBar1.AccessibleName = "Download progress";
            progressBar1.Location = new System.Drawing.Point(22, 370);
            progressBar1.Name = "progressBar1";
            progressBar1.Size = new System.Drawing.Size(520, 12);
            progressBar1.TabIndex = 13;
            // 
            // btnClose
            // 
            btnClose.Location = new System.Drawing.Point(432, 392);
            btnClose.Name = "btnClose";
            btnClose.Size = new System.Drawing.Size(110, 30);
            btnClose.TabIndex = 14;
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
            ClientSize = new System.Drawing.Size(564, 438);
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
            Controls.Add(progressBar1);
            Controls.Add(btnClose);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "AboutForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "About AliHa FFMPEG";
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
        private System.Windows.Forms.Button btnCheckUpdate;
        private System.Windows.Forms.Button btnInstallUpdate;
        private System.Windows.Forms.Button btnDownloadFfmpeg;
        private System.Windows.Forms.Button btnOpenDataFolder;
        private System.Windows.Forms.Button btnExplorerMenu;
        private System.Windows.Forms.ProgressBar progressBar1;
        private System.Windows.Forms.Button btnClose;
    }
}
