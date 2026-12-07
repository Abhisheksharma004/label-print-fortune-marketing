using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using LabelPrinterApp.Models;
using LabelPrinterApp.Services;

namespace LabelPrinterApp.UI
{
    public class MasterForm : UserControl
    {
        public event Action? MasterSaved;

        private int _currentItemId = 0;
        private List<MasterItem> _items = new List<MasterItem>();
        private bool _suppressGridSelection = false;

        private TextBox txtModelName = null!;
        private TextBox txtType = null!;
        private TextBox txtMakeCountry = null!;
        private TextBox txtWebsite = null!;
        private TextBox txtCompany = null!;
        private TextBox txtPn = null!;
        private TextBox txtFw = null!;
        private TextBox txtRated = null!;
        private TextBox txtWarranty = null!;

        private Button btnSave = new Button();
        private Button btnNew = new Button();
        private Button btnDelete = new Button();

        private TextBox txtSearch = new TextBox();
        private Button btnSearch = new Button();
        private Button btnClearSearch = new Button();
        private Label lblCount = new Label();
        private DataGridView dgvMaster = null!;

        public MasterForm()
        {
            Dock = DockStyle.Fill;
            BackColor = Color.FromArgb(244, 246, 249);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            Padding = new Padding(8);

            // ── Left Card: Master Entry (9 fields) ────────────────────────────
            var leftContainer = new Panel
            {
                Dock = DockStyle.Left,
                Width = 305,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            var leftHeader = CreateCardHeader("Product / Item Master");

            var formTable = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 398,
                Padding = new Padding(10, 10, 10, 6),
                ColumnCount = 2,
                RowCount = 11,
                BackColor = Color.White
            };
            formTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));
            formTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 10; i++) formTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            formTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            txtModelName = AddInputRow(formTable, 0, "Model Name*:", "Enter model name");
            txtType = AddInputRow(formTable, 1, "Type:", "Enter type");
            txtMakeCountry = AddInputRow(formTable, 2, "Make Country:", "e.g., India");
            txtWebsite = AddInputRow(formTable, 3, "Website:", "e.g., www.example.com");
            txtCompany = AddInputRow(formTable, 4, "Company:", "Enter company name");
            txtPn = AddInputRow(formTable, 5, "PN:", "Enter part number");
            txtFw = AddInputRow(formTable, 6, "F/W:", "Enter firmware version");
            txtRated = AddInputRow(formTable, 7, "Rated:", "Enter rated value");
            txtWarranty = AddInputRow(formTable, 8, "Warranty:", "e.g., 1 Year");

            var buttonRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Height = 38,
                Margin = new Padding(0, 10, 0, 4)
            };
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36f));
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
            buttonRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            btnSave = new Button { Text = "Save", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 4, 0) };
            StyleAccentButton(btnSave, AppInfo.BrandColors.PrimaryTeal);
            btnSave.Click += (s, e) => SaveItem();

            btnNew = new Button { Text = "New", Dock = DockStyle.Fill, Margin = new Padding(2, 0, 2, 0) };
            StyleSecondaryButton(btnNew);
            btnNew.Click += (s, e) => ClearForm();

            btnDelete = new Button { Text = "Delete", Dock = DockStyle.Fill, Margin = new Padding(4, 0, 0, 0) };
            StyleDangerButton(btnDelete);
            btnDelete.Click += (s, e) => DeleteItem();

            buttonRow.Controls.Add(btnSave, 0, 0);
            buttonRow.Controls.Add(btnNew, 1, 0);
            buttonRow.Controls.Add(btnDelete, 2, 0);

            formTable.SetColumnSpan(buttonRow, 2);
            formTable.Controls.Add(buttonRow, 0, 9);

            var logoPictureBox = LogoService.CreateLogoPictureBox(245, 68, 12, 8);
            logoPictureBox.SizeMode = PictureBoxSizeMode.Zoom;
            var logoPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 86,
                BackColor = Color.White,
                Padding = new Padding(12, 6, 12, 8)
            };
            logoPanel.Controls.Add(logoPictureBox);

            leftContainer.Controls.Add(formTable);
            leftContainer.Controls.Add(leftHeader);
            leftContainer.Controls.Add(logoPanel);

            // ── Right Card: Master List ───────────────────────────────────────
            var rightOuter = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10, 0, 0, 0),
                BackColor = Color.Transparent
            };

            var rightContainer = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            var rightHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(12, 6, 10, 6)
            };

            var lblListTitle = new Label
            {
                Text = "Master Items",
                Dock = DockStyle.Left,
                Width = 120,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = AppInfo.BrandColors.DarkText
            };

            lblCount = new Label
            {
                Text = "0 items",
                Dock = DockStyle.Right,
                Width = 70,
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                ForeColor = AppInfo.BrandColors.LightGray
            };

            btnClearSearch = new Button
            {
                Text = "Clear",
                Dock = DockStyle.Right,
                Width = 56
            };
            StyleSecondaryButton(btnClearSearch);
            btnClearSearch.Click += (s, e) => {
                txtSearch.Clear();
                RefreshMasterList();
            };

            btnSearch = new Button
            {
                Text = "Search",
                Dock = DockStyle.Right,
                Width = 68
            };
            StyleAccentButton(btnSearch, AppInfo.BrandColors.SecondaryBlue);
            btnSearch.Click += (s, e) => RefreshMasterList();

            txtSearch = new TextBox
            {
                PlaceholderText = "Search Model, Type, Company, PN...",
                Dock = DockStyle.Right,
                Width = 220
            };
            txtSearch.KeyDown += (s, e) => {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    RefreshMasterList();
                }
            };

            var sp1 = new Panel { Dock = DockStyle.Right, Width = 6 };
            var sp2 = new Panel { Dock = DockStyle.Right, Width = 6 };

            rightHeader.Controls.Add(lblListTitle);
            rightHeader.Controls.Add(txtSearch);
            rightHeader.Controls.Add(sp1);
            rightHeader.Controls.Add(btnSearch);
            rightHeader.Controls.Add(sp2);
            rightHeader.Controls.Add(btnClearSearch);
            rightHeader.Controls.Add(lblCount);
            rightHeader.Controls.Add(CreateBottomDivider());

            var gridPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(8)
            };

            dgvMaster = CreateMasterGrid();
            dgvMaster.SelectionChanged += OnGridSelectionChanged;
            gridPanel.Controls.Add(dgvMaster);

            rightContainer.Controls.Add(gridPanel);
            rightContainer.Controls.Add(rightHeader);
            rightOuter.Controls.Add(rightContainer);

            Controls.Add(rightOuter);
            Controls.Add(leftContainer);

            RefreshMasterList();

            this.Load += (s, e) => dgvMaster.ClearSelection();
        }

        private static TextBox AddInputRow(TableLayoutPanel table, int rowIndex, string labelText, string placeholder)
        {
            var label = new Label
            {
                Text = labelText,
                Anchor = AnchorStyles.Left,
                AutoSize = true,
                ForeColor = AppInfo.BrandColors.DarkText,
                Margin = new Padding(0, 6, 4, 6)
            };
            var textBox = new TextBox
            {
                PlaceholderText = placeholder,
                Dock = DockStyle.Fill,
                Margin = new Padding(2, 4, 2, 4)
            };
            table.Controls.Add(label, 0, rowIndex);
            table.Controls.Add(textBox, 1, rowIndex);
            return textBox;
        }

        public void RefreshMasterList()
        {
            _items = Database.GetMasterItems(txtSearch.Text);
            _suppressGridSelection = true;
            dgvMaster.Rows.Clear();
            foreach (var item in _items)
            {
                dgvMaster.Rows.Add(
                    item.Id,
                    item.ModelName,
                    item.Type,
                    item.MakeCountry,
                    item.Website,
                    item.Company,
                    item.Pn,
                    item.Firmware,
                    item.Rated,
                    item.Warranty
                );
            }
            dgvMaster.ClearSelection();
            _suppressGridSelection = false;

            lblCount.Text = $"{_items.Count} {(_items.Count == 1 ? "item" : "items")}";
        }

        private void OnGridSelectionChanged(object? sender, EventArgs e)
        {
            if (_suppressGridSelection || dgvMaster.SelectedRows.Count == 0)
                return;

            int rowIndex = dgvMaster.SelectedRows[0].Index;
            if (rowIndex < 0 || rowIndex >= _items.Count)
                return;

            var item = _items[rowIndex];
            _currentItemId = item.Id;
            txtModelName.Text = item.ModelName;
            txtType.Text = item.Type;
            txtMakeCountry.Text = item.MakeCountry;
            txtWebsite.Text = item.Website;
            txtCompany.Text = item.Company;
            txtPn.Text = item.Pn;
            txtFw.Text = item.Firmware;
            txtRated.Text = item.Rated;
            txtWarranty.Text = item.Warranty;
            btnSave.Text = "Update";
        }

        private void SaveItem()
        {
            if (string.IsNullOrWhiteSpace(txtModelName.Text))
            {
                MessageBox.Show("Please enter a Model Name.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtModelName.Focus();
                return;
            }

            bool isUpdate = _currentItemId > 0;

            try
            {
                Database.SaveMasterItem(
                    txtModelName.Text,
                    txtType.Text,
                    txtMakeCountry.Text,
                    txtWebsite.Text,
                    txtCompany.Text,
                    txtPn.Text,
                    txtFw.Text,
                    txtRated.Text,
                    txtWarranty.Text,
                    _currentItemId);

                RefreshMasterList();
                ClearForm();
                MasterSaved?.Invoke();
                MessageBox.Show(isUpdate ? "Master item updated successfully." : "Master item saved successfully.",
                    "Master", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error saving master item: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DeleteItem()
        {
            if (_currentItemId == 0)
            {
                MessageBox.Show("Please select an item from the list to delete.", "Delete", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var modelName = txtModelName.Text.Trim();
            if (MessageBox.Show($"Delete master item '{modelName}'?", "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            try
            {
                Database.DeleteMasterItem(_currentItemId);
                RefreshMasterList();
                ClearForm();
                MasterSaved?.Invoke();
                MessageBox.Show($"Master item '{modelName}' deleted.", "Deleted", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error deleting master item: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ClearForm()
        {
            _currentItemId = 0;
            txtModelName.Clear();
            txtType.Clear();
            txtMakeCountry.Clear();
            txtWebsite.Clear();
            txtCompany.Clear();
            txtPn.Clear();
            txtFw.Clear();
            txtRated.Clear();
            txtWarranty.Clear();
            btnSave.Text = "Save";
            dgvMaster.ClearSelection();
            txtModelName.Focus();
        }

        private static DataGridView CreateMasterGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                GridColor = Color.FromArgb(230, 235, 240),
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                ScrollBars = ScrollBars.Both,
                EnableHeadersVisualStyles = false,
                Font = new Font("Segoe UI", 8.75f, FontStyle.Regular)
            };

            grid.ColumnHeadersDefaultCellStyle.BackColor = AppInfo.BrandColors.PrimaryTeal;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = AppInfo.BrandColors.PrimaryTeal;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            grid.ColumnHeadersHeight = 34;

            grid.DefaultCellStyle.ForeColor = AppInfo.BrandColors.DarkText;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(224, 242, 241);
            grid.DefaultCellStyle.SelectionForeColor = AppInfo.BrandColors.DarkText;
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.DefaultCellStyle.Padding = new Padding(4, 6, 4, 6);
            grid.RowTemplate.MinimumHeight = 30;
            grid.AlternatingRowsDefaultCellStyle.BackColor = AppInfo.BrandColors.BackgroundLight;

            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", Visible = false });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ModelName", HeaderText = "Model Name", FillWeight = 13, MinimumWidth = 90 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Type", HeaderText = "Type", FillWeight = 9, MinimumWidth = 65 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "MakeCountry", HeaderText = "Make Country", FillWeight = 11, MinimumWidth = 85 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Website", HeaderText = "Website", FillWeight = 13, MinimumWidth = 105 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Company", HeaderText = "Company", FillWeight = 18, MinimumWidth = 130 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Pn", HeaderText = "PN", FillWeight = 13, MinimumWidth = 105 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Firmware", HeaderText = "F/W", FillWeight = 8, MinimumWidth = 60 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Rated", HeaderText = "Rated", FillWeight = 10, MinimumWidth = 85 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Warranty", HeaderText = "Warranty", FillWeight = 17, MinimumWidth = 125 });

            return grid;
        }

        private static Panel CreateBottomDivider()
        {
            return new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = Color.FromArgb(226, 232, 240)
            };
        }

        private static Panel CreateCardHeader(string title)
        {
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(12, 0, 12, 0)
            };
            var lblTitle = new Label
            {
                Text = title,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = AppInfo.BrandColors.DarkText
            };
            header.Controls.Add(lblTitle);
            header.Controls.Add(CreateBottomDivider());
            return header;
        }

        private static void StyleAccentButton(Button btn, Color backgroundColor)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = backgroundColor;
            btn.ForeColor = Color.White;
            btn.Font = new Font("Segoe UI", 8.75f, FontStyle.Bold);
            btn.Cursor = Cursors.Hand;
        }

        private static void StyleSecondaryButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btn.BackColor = Color.FromArgb(248, 250, 252);
            btn.ForeColor = AppInfo.BrandColors.DarkText;
            btn.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            btn.Cursor = Cursors.Hand;
        }

        private static void StyleDangerButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Color.FromArgb(244, 180, 180);
            btn.BackColor = Color.FromArgb(254, 242, 242);
            btn.ForeColor = Color.DarkRed;
            btn.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            btn.Cursor = Cursors.Hand;
        }
    }
}
