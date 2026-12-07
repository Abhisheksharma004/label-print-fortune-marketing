using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using LabelPrinterApp.Models;
using LabelPrinterApp.Services;

namespace LabelPrinterApp.UI
{
    public class ImportSerialModal : Form
    {
        private readonly ComboBox cboMasterModel;
        private readonly TextBox txtFilePath;
        private readonly Button btnBrowse;
        private readonly CheckBox chkReplaceExisting;
        private readonly Label lblFileSummary;
        private readonly Button btnImportSave;
        private readonly Button btnCancel;

        private List<SerialPsidItem> _parsedItems = new List<SerialPsidItem>();

        public int SelectedMasterItemId { get; private set; }
        public string SelectedModelName { get; private set; } = string.Empty;
        public string ImportedFileName { get; private set; } = string.Empty;
        public int InsertedCount { get; private set; }
        public int SkippedCount { get; private set; }

        private class MasterComboOption
        {
            public MasterItem Item { get; }
            public MasterComboOption(MasterItem item) { Item = item; }
            public override string ToString() => string.IsNullOrWhiteSpace(Item.Company)
                ? Item.ModelName
                : $"{Item.ModelName} — {Item.Company}";
        }

        public ImportSerialModal(int? preselectedMasterId = null)
        {
            Text = "Import Serial / PSID Data";
            Width = 500;
            Height = 310;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(16, 0, 16, 0)
            };
            var lblHeader = new Label
            {
                Text = "Import Serial No. & PSID for Master Model",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = AppInfo.BrandColors.DarkText
            };
            var divider = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = Color.FromArgb(226, 232, 240)
            };
            header.Controls.Add(lblHeader);
            header.Controls.Add(divider);

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 14, 16, 10),
                ColumnCount = 3,
                RowCount = 5,
                BackColor = Color.White
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
            for (int i = 0; i < 4; i++) body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var lblModel = new Label
            {
                Text = "Master Model*:",
                Anchor = AnchorStyles.Left,
                AutoSize = true,
                ForeColor = AppInfo.BrandColors.DarkText,
                Margin = new Padding(0, 8, 4, 8)
            };
            cboMasterModel = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Fill,
                Margin = new Padding(2, 5, 2, 5)
            };
            body.Controls.Add(lblModel, 0, 0);
            body.SetColumnSpan(cboMasterModel, 2);
            body.Controls.Add(cboMasterModel, 1, 0);

            var lblFile = new Label
            {
                Text = "Excel / CSV File*:",
                Anchor = AnchorStyles.Left,
                AutoSize = true,
                ForeColor = AppInfo.BrandColors.DarkText,
                Margin = new Padding(0, 8, 4, 8)
            };
            txtFilePath = new TextBox
            {
                ReadOnly = true,
                PlaceholderText = "Select .xlsx or .csv file...",
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(248, 250, 252),
                Margin = new Padding(2, 5, 6, 5)
            };
            btnBrowse = new Button
            {
                Text = "Browse...",
                Dock = DockStyle.Fill,
                Height = 28,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = AppInfo.BrandColors.DarkText,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 4, 0, 4)
            };
            btnBrowse.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnBrowse.Click += BtnBrowse_Click;

            body.Controls.Add(lblFile, 0, 1);
            body.Controls.Add(txtFilePath, 1, 1);
            body.Controls.Add(btnBrowse, 2, 1);

            chkReplaceExisting = new CheckBox
            {
                Text = "Replace existing Serial / PSID list for this model (unchecked = skip duplicates & append)",
                AutoSize = true,
                ForeColor = AppInfo.BrandColors.DarkText,
                Margin = new Padding(2, 8, 2, 4)
            };
            body.SetColumnSpan(chkReplaceExisting, 2);
            body.Controls.Add(chkReplaceExisting, 1, 2);

            lblFileSummary = new Label
            {
                Text = "Select a Master model and Excel/CSV file containing Serial No. and PSID.",
                AutoSize = true,
                ForeColor = AppInfo.BrandColors.LightGray,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                Margin = new Padding(2, 6, 2, 4)
            };
            body.SetColumnSpan(lblFileSummary, 3);
            body.Controls.Add(lblFileSummary, 0, 3);

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 52,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(16, 10, 16, 10)
            };
            var footerTopLine = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = Color.FromArgb(226, 232, 240)
            };

            btnImportSave = new Button
            {
                Text = "Import && Save",
                Dock = DockStyle.Right,
                Width = 120,
                FlatStyle = FlatStyle.Flat,
                BackColor = AppInfo.BrandColors.PrimaryTeal,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnImportSave.FlatAppearance.BorderSize = 0;
            btnImportSave.Click += BtnImportSave_Click;

            btnCancel = new Button
            {
                Text = "Cancel",
                Dock = DockStyle.Right,
                Width = 86,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = AppInfo.BrandColors.DarkText,
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.Cancel
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            var footerSpacer = new Panel { Dock = DockStyle.Right, Width = 8 };

            footer.Controls.Add(btnCancel);
            footer.Controls.Add(footerSpacer);
            footer.Controls.Add(btnImportSave);

            // Reorder right-docked buttons so Import & Save is at far right
            footer.Controls.Clear();
            footer.Controls.Add(btnCancel);
            footer.Controls.Add(footerSpacer);
            footer.Controls.Add(btnImportSave);
            footer.Controls.Add(footerTopLine);

            // Wait: in WinForms Dock.Right stacks right-to-left in reverse add order -> add btnImportSave first?
            // No, last added docks closest to outer edge; let's add btnCancel, spacer, btnImportSave? That puts btnImportSave on far right!
            // Actually let's verify: last-added btnImportSave docks to far right edge, spacer left of it, btnCancel left of spacer.
            AcceptButton = btnImportSave;
            CancelButton = btnCancel;

            Controls.Add(body);
            Controls.Add(header);
            Controls.Add(footer);

            LoadMasterModels(preselectedMasterId);
        }

        private void LoadMasterModels(int? preselectedMasterId)
        {
            cboMasterModel.Items.Clear();
            var items = Database.GetMasterItems();
            foreach (var item in items)
            {
                cboMasterModel.Items.Add(new MasterComboOption(item));
            }

            if (cboMasterModel.Items.Count == 0)
            {
                lblFileSummary.Text = "No Master models found. Please add a model in the Master tab first.";
                lblFileSummary.ForeColor = Color.DarkRed;
                btnImportSave.Enabled = false;
                return;
            }

            int idx = 0;
            if (preselectedMasterId.HasValue)
            {
                for (int i = 0; i < cboMasterModel.Items.Count; i++)
                {
                    if (cboMasterModel.Items[i] is MasterComboOption opt && opt.Item.Id == preselectedMasterId.Value)
                    {
                        idx = i;
                        break;
                    }
                }
            }
            cboMasterModel.SelectedIndex = idx;
        }

        private void BtnBrowse_Click(object? sender, EventArgs e)
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Select Excel or CSV File",
                Filter = "Excel & CSV Files (*.xlsx;*.csv)|*.xlsx;*.csv|Excel Files (*.xlsx)|*.xlsx|CSV Files (*.csv)|*.csv|All Files (*.*)|*.*"
            };

            if (ofd.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                _parsedItems = ImportService.ImportFromFile(ofd.FileName);
                txtFilePath.Text = ofd.FileName;
                ImportedFileName = Path.GetFileName(ofd.FileName);
                lblFileSummary.Text = $"{_parsedItems.Count} valid rows ready to import from '{ImportedFileName}'.";
                lblFileSummary.ForeColor = AppInfo.BrandColors.PrimaryTeal;
            }
            catch (Exception ex)
            {
                _parsedItems = new List<SerialPsidItem>();
                txtFilePath.Clear();
                ImportedFileName = string.Empty;
                lblFileSummary.Text = $"File error: {ex.Message}";
                lblFileSummary.ForeColor = Color.DarkRed;
            }
        }

        private void BtnImportSave_Click(object? sender, EventArgs e)
        {
            if (cboMasterModel.SelectedItem is not MasterComboOption selectedOption)
            {
                MessageBox.Show("Please select a Master Model.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_parsedItems.Count == 0)
            {
                MessageBox.Show("Please select a valid Excel (.xlsx) or CSV (.csv) file first.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                btnBrowse.Focus();
                return;
            }

            try
            {
                var (inserted, skipped) = Database.SaveMasterSerials(
                    selectedOption.Item.Id,
                    _parsedItems,
                    chkReplaceExisting.Checked);

                SelectedMasterItemId = selectedOption.Item.Id;
                SelectedModelName = selectedOption.Item.ModelName;
                InsertedCount = inserted;
                SkippedCount = skipped;

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save imported data: {ex.Message}", "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
