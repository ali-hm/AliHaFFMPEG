using System;
using System.Windows.Forms;

namespace AliHaFFMPEG
{
    public partial class PresetNameForm : Form
    {
        [System.ComponentModel.DesignerSerializationVisibility(
            System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string PresetName { get; set; }
        public PresetNameForm()
        {
            InitializeComponent();
            AppIcon.Apply(this);
        }

        private void btnOK_Click(object sender, EventArgs e)
        {
            var trimmed = (txtPresetName.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                MessageBox.Show(this, "Enter a preset name.", "Save Preset",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPresetName.Focus();
                return;
            }
            PresetName = trimmed;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void PresetNameForm_Load(object sender, EventArgs e)
        {
            txtPresetName.Text = PresetName;
        }
    }
}