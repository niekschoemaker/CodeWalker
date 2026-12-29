using CodeWalker.Properties;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CodeWalker.Utils
{
    public partial class SelectFolderForm : Form
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string SelectedFolder { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsGen9 { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsRpf9 { get; set; }

        /// <summary>RPF9: the game exe or rpf9_keys.dat to take the keys from, empty to look for it.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Rpf9Keys { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public DialogResult Result { get; set; } = DialogResult.Cancel;

        public SelectFolderForm()
        {
            InitializeComponent();
            SelectedFolder = GTAFolder.CurrentGTAFolder;
            IsGen9 = GTAFolder.IsGen9;
            IsRpf9 = GTAFolder.IsRpf9;
            Rpf9Keys = Settings.Default.Rpf9Keys;
        }

        private void SelectFolderForm_Load(object sender, EventArgs e)
        {
            FolderTextBox.Text = SelectedFolder;
            RememberFolderCheckbox.Checked = Settings.Default.RememberGTAFolder;
            KeysTextBox.Text = Rpf9Keys;
            if (!GTAFolder.AllowRpf9)
            {
                //only the RPF Explorer can use RPF9
                foreach (var control in new Control[] { Rpf9RadioButton, KeysLabel, KeysTextBox, KeysBrowseButton, KeysHintLabel }) control.Visible = false;
                var height = KeysHintLabel.Bottom - Rpf9RadioButton.Top;
                foreach (var control in new Control[] { OkButton, CancelButt, RememberFolderCheckbox }) control.Top -= height;
                Height -= height;
            }
            SetGame(IsGen9, IsRpf9);
        }

        private void SetGame(bool gen9, bool rpf9)
        {
            LegacyRadioButton.Checked = !gen9 && !rpf9;
            EnhancedRadioButton.Checked = gen9 && !rpf9;
            Rpf9RadioButton.Checked = rpf9;
            UpdateKeysControls();
        }

        private void UpdateKeysControls()
        {
            KeysLabel.Enabled = KeysTextBox.Enabled = KeysBrowseButton.Enabled = KeysHintLabel.Enabled = Rpf9RadioButton.Checked;
        }

        private void FolderBrowseButton_Click(object sender, EventArgs e)
        {
            FolderBrowserDialog.SelectedPath = FolderTextBox.Text;
            DialogResult res = FolderBrowserDialog.ShowDialogNew();
            if (res == DialogResult.OK)
            {
                var path = FolderBrowserDialog.SelectedPath;
                FolderTextBox.Text = path;
                SetGame(GTAFolder.IsGen9Folder(path), GTAFolder.AllowRpf9 && GTAFolder.ValidateRpf9Folder(path, out _));
            }
        }

        private void FolderTextBox_TextChanged(object sender, EventArgs e)
        {
            SelectedFolder = FolderTextBox.Text;
        }

        private void GameRadioButton_CheckedChanged(object sender, EventArgs e)
        {
            IsGen9 = EnhancedRadioButton.Checked;
            IsRpf9 = Rpf9RadioButton.Checked;
            UpdateKeysControls();
        }

        private void KeysTextBox_TextChanged(object sender, EventArgs e)
        {
            Rpf9Keys = KeysTextBox.Text.Trim().Trim('"');
        }

        private void KeysBrowseButton_Click(object sender, EventArgs e)
        {
            using var ofd = new OpenFileDialog();
            ofd.Title = "RPF9 keys: the game exe (game_scarlett_master.exe, PS5: decrypted eboot.bin) or a key file (rpf9_keys.dat)";
            ofd.Filter = "Game exe or key file (*.exe;*.bin;*.dat)|*.exe;*.bin;*.dat|All files (*.*)|*.*";
            if (ofd.ShowDialog(this) == DialogResult.OK) KeysTextBox.Text = ofd.FileName;
        }

        private void CancelButton_Click(object sender, EventArgs e)
        {
            Close();
        }

        private void OkButton_Click(object sender, EventArgs e)
        {
            string failReason;
            if (!(IsRpf9 ? GTAFolder.ValidateRpf9Folder(SelectedFolder, out failReason) : GTAFolder.ValidateGTAFolder(SelectedFolder, IsGen9, out failReason)))
            {
                MessageBox.Show("The selected folder could not be used:\n\n" + failReason, "Invalid GTA Folder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (IsRpf9 && Rpf9Keys.Length > 0 && !File.Exists(Rpf9Keys))
            {
                MessageBox.Show("The file with the RPF9 keys doesn't exist:\n\n" + Rpf9Keys, "Invalid RPF9 keys", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Result = DialogResult.OK;
            Close();
        }

        private void RememberFolderCheckbox_CheckedChanged(object sender, EventArgs e)
        {
            Settings.Default.RememberGTAFolder = RememberFolderCheckbox.Checked;
        }
    }
}
