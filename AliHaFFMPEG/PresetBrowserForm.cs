using System;
using System.Drawing;
using System.Windows.Forms;
using AliHaFFMPEG.Core;
using Microsoft.Win32;

namespace AliHaFFMPEG
{
    /// <summary>Browsable list of all built-in presets, so none of them are hidden in a dropdown.</summary>
    public partial class PresetBrowserForm : Form
    {
        public MyPreset SelectedPreset { get; private set; }

        public PresetBrowserForm()
        {
            InitializeComponent();
            AppIcon.Apply(this);
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        }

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
            WorkbenchTheme.StylePrimaryButton(btnApply, highContrast);
            lblHint.ForeColor = highContrast ? SystemColors.ControlText : WorkbenchTheme.TextMuted;
            foreach (ListViewItem item in lvPresets.Items)
            {
                item.ForeColor = highContrast ? SystemColors.WindowText : WorkbenchTheme.TextPrimary;
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ApplyThemeColors();

            var row = 0;
            foreach (var pair in BuiltInPresets.All)
            {
                var desc = BuiltInPresets.Describe(pair.Value);
                var item = new ListViewItem(pair.Key) { Tag = pair.Value, ToolTipText = desc };
                item.SubItems.Add(desc);
                lvPresets.Items.Add(item);
                row++;
            }

            Text = $"Presets ({row} built-in)";
            var nameWidth = (int)Math.Round(300 * DeviceDpi / 96.0);
            colName.Width = nameWidth;
            if (lvPresets.ClientSize.Width > nameWidth + 120)
            {
                colDetails.Width = lvPresets.ClientSize.Width - nameWidth - 4;
            }
            if (lvPresets.Items.Count > 0)
            {
                lvPresets.Items[0].Selected = true;
            }
        }

        private void lvPresets_DoubleClick(object sender, EventArgs e)
        {
            Accept();
        }

        private void btnApply_Click(object sender, EventArgs e)
        {
            Accept();
        }

        private void Accept()
        {
            if (lvPresets.SelectedItems.Count == 0)
            {
                MessageBox.Show("Select a preset first.", "Presets",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            SelectedPreset = lvPresets.SelectedItems[0].Tag as MyPreset;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}