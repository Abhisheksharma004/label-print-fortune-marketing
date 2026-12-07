using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using LabelPrinterApp.Models;
using LabelPrinterApp.Services;

namespace LabelPrinterApp.UI
{
    public class PrintForm : UserControl
    {
        public event Action? PrintCompleted;
        
        private ComboBox cboDesign;
        private ComboBox cboMaster;
        private ComboBox cboPrinter;
        private TextBox txtScanSerial;
        private Button btnPreview;
        private Button btnPrint;
        private Button btnRefreshPrinters;
        private Label lblPrinterStatus;
        private HighQualityPreviewBox pbPreview;
        private Button btnRotateLeft;
        private Button btnRotateRight;
        private Button btnResetRotation;
        private Label lblRotationAngle;
        private Label lblLabelSize = new Label();
        private DataGridView dgvLabelTable = null!;
        private Button btnImport = null!;
        private Label lblTableStatus = null!;
        private readonly List<MasterSerialItem> _masterSerials = new List<MasterSerialItem>();
        private readonly bool _isAdmin;
        private bool _hasMasterSerials => _masterSerials.Count > 0;
        private bool _suppressSelectionPreview = false;
        private bool _suppressScanTextChanged = false;
        private readonly System.Windows.Forms.Timer _scanDebounceTimer = new System.Windows.Forms.Timer { Interval = 250 };
        private int previewRotationAngle = 0; // Default to 0 degrees (0, 90, 180, 270)
        private bool hasAutoReset = false; // Track if auto-reset has been performed

        public PrintForm(bool isAdmin = true)
        {
            _isAdmin = isAdmin;
            Dock = DockStyle.Fill;
            BackColor = Color.FromArgb(244, 246, 249);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            Padding = new Padding(8);

            // TableLayoutPanel for left panel
            var leftTable = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(12, 10, 12, 10),
                ColumnCount = 3,
                RowCount = 7,
                BackColor = Color.White
            };
            leftTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));  // label col
            leftTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));  // main input col
            leftTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76));  // refresh button col
            for (int i = 0; i < 7; i++) leftTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var toolTip = new ToolTip();

            var lblDesign = new Label { Text = "Select Design:", Anchor = AnchorStyles.Left, AutoSize = true, ForeColor = AppInfo.BrandColors.DarkText, Margin = new Padding(0, 6, 4, 6) };
            cboDesign = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4) };
            cboDesign.SelectedIndexChanged += async (s,e)=> {
                await UpdatePreviewAsync();
                // Trigger auto-reset when design is selected
                AutoResetRotation();
                FocusScanSerial();
            };
            leftTable.Controls.Add(lblDesign, 0, 0);
            leftTable.SetColumnSpan(cboDesign, 2);
            leftTable.Controls.Add(cboDesign, 1, 0);

            var lblMaster = new Label { Text = "Select Master:", Anchor = AnchorStyles.Left, AutoSize = true, ForeColor = AppInfo.BrandColors.DarkText, Margin = new Padding(0, 6, 4, 6) };
            cboMaster = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DropDownWidth = 340, Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4) };
            cboMaster.SelectedIndexChanged += OnMasterSelectedAsync;
            toolTip.SetToolTip(cboMaster, "Select a saved Master record to populate {MODEL_NAME}, {TYPE}, {MAKE_COUNTRY}, {WEBSITE}, {COMPANY}, {PN}, {FW}, {RATED}, and {WARRANTY}.");
            leftTable.Controls.Add(lblMaster, 0, 1);
            leftTable.SetColumnSpan(cboMaster, 2);
            leftTable.Controls.Add(cboMaster, 1, 1);

            var lblPrinter = new Label { Text = "Select Printer:", Anchor = AnchorStyles.Left, AutoSize = true, ForeColor = AppInfo.BrandColors.DarkText, Margin = new Padding(0, 6, 4, 6) };
            cboPrinter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DropDownWidth = 340, Dock = DockStyle.Fill, Margin = new Padding(0, 4, 6, 4) };
            btnRefreshPrinters = new Button { Text = "Refresh", Dock = DockStyle.Fill, Height = 25, Margin = new Padding(0, 3, 0, 3) };
            StyleSecondaryButton(btnRefreshPrinters);
            btnRefreshPrinters.Click += (s,e) => { LoadPrinters(); FocusScanSerial(); };
            leftTable.Controls.Add(lblPrinter, 0, 2);
            leftTable.Controls.Add(cboPrinter, 1, 2);
            leftTable.Controls.Add(btnRefreshPrinters, 2, 2);

            lblPrinterStatus = new Label
            {
                Text = "Loading printers...",
                ForeColor = AppInfo.BrandColors.SecondaryBlue,
                AutoSize = true,
                MaximumSize = new Size(255, 0),
                Anchor = AnchorStyles.Left,
                Font = new Font("Segoe UI", 8f),
                Margin = new Padding(0, 0, 0, 6)
            };
            leftTable.SetColumnSpan(lblPrinterStatus, 2);
            leftTable.Controls.Add(lblPrinterStatus, 1, 3);

            var lblScanSerial = new Label { Text = "Scan Serial:", Anchor = AnchorStyles.Left, AutoSize = true, ForeColor = AppInfo.BrandColors.DarkText, Margin = new Padding(0, 7, 4, 6) };
            txtScanSerial = new TextBox
            {
                PlaceholderText = "Scan or enter serial number...",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f),
                Margin = new Padding(0, 4, 0, 6)
            };
            _scanDebounceTimer.Tick += async (s, e) => {
                _scanDebounceTimer.Stop();
                await ApplyScannedSerialAsync(showErrorPopup: false);
            };
            txtScanSerial.TextChanged += (s, e) => {
                if (_suppressScanTextChanged) return;
                _scanDebounceTimer.Stop();
                _scanDebounceTimer.Start();
            };
            txtScanSerial.KeyDown += async (s, e) => {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    _scanDebounceTimer.Stop();
                    if (!string.IsNullOrWhiteSpace(txtScanSerial.Text))
                    {
                        await ExecutePrintAsync();
                    }
                    else
                    {
                        FocusScanSerial();
                    }
                }
            };
            toolTip.SetToolTip(txtScanSerial, "Scan or enter a serial number and press Enter to auto-print.");
            leftTable.Controls.Add(lblScanSerial, 0, 4);
            leftTable.SetColumnSpan(txtScanSerial, 2);
            leftTable.Controls.Add(txtScanSerial, 1, 4);

            var buttonRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Height = 36,
                Margin = new Padding(0, 8, 0, 4)
            };
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));
            buttonRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            btnPreview = new Button { Text = "Preview", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 5, 0) };
            StyleAccentButton(btnPreview, AppInfo.BrandColors.SecondaryBlue);
            btnPreview.Click += async (s,e)=> {
                await UpdatePreviewAsync();
                AutoResetRotation(); // Auto-reset when preview button is clicked
                FocusScanSerial();
            };
            btnPrint = new Button { Text = "Print", Dock = DockStyle.Fill, Margin = new Padding(5, 0, 0, 0) };
            StyleAccentButton(btnPrint, AppInfo.BrandColors.PrimaryTeal);
            btnPrint.Click += BtnPrint_Click;
            buttonRow.Controls.Add(btnPreview, 0, 0);
            buttonRow.Controls.Add(btnPrint, 1, 0);

            leftTable.SetColumnSpan(buttonRow, 3);
            leftTable.Controls.Add(buttonRow, 0, 5);

            lblLabelSize.Text = "Label Size: —";
            lblLabelSize.ForeColor = AppInfo.BrandColors.LightGray;
            lblLabelSize.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            lblLabelSize.AutoSize = true;
            lblLabelSize.Anchor = AnchorStyles.Left;
            lblLabelSize.Margin = new Padding(0, 6, 0, 0);
            leftTable.SetColumnSpan(lblLabelSize, 3);
            leftTable.Controls.Add(lblLabelSize, 0, 6);

            // Create a card container for the left side that contains header, form table, and logo
            var leftContainer = new Panel
            {
                Dock = DockStyle.Left,
                Width = 385,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            var leftHeader = CreateCardHeader("Print Settings");
            
            // Add Viros logo to bottom left corner with preserved aspect ratio
            var logoPictureBox = LogoService.CreateLogoPictureBox(245, 68, 12, 8);
            logoPictureBox.SizeMode = PictureBoxSizeMode.Zoom;
            logoPictureBox.Cursor = Cursors.Hand;
            
            // Add tooltip to logo
            var logoToolTip = new ToolTip();
            logoToolTip.SetToolTip(logoPictureBox, "Viros Entrepreneurs IT Solutions Pvt. Ltd.\nLabel Printing Software");
            
            // Position logo at bottom of the left container
            var logoPanel = new Panel 
            { 
                Dock = DockStyle.Bottom, 
                Height = 86,
                BackColor = Color.White,
                Padding = new Padding(12, 6, 12, 8) 
            };
            logoPanel.Controls.Add(logoPictureBox);
            
            leftContainer.Controls.Add(leftTable);
            leftContainer.Controls.Add(leftHeader);
            leftContainer.Controls.Add(logoPanel);

            // Right area containing reduced-width Preview card and 3-column Table card
            var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 0, 0, 0), BackColor = Color.Transparent };
            
            // Create a toolbar for rotation controls
            var previewToolbar = new Panel 
            { 
                Dock = DockStyle.Top, 
                Height = 40, 
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(10, 5, 10, 5)
            };

            var lblPreviewTitle = new Label
            {
                Text = "Label Preview",
                Left = 10,
                Top = 5,
                Width = 90,
                Height = 30,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = AppInfo.BrandColors.DarkText
            };
            
            // Create rotation buttons
            btnRotateLeft = new Button 
            { 
                Text = "↶ 90°", 
                Width = 58, 
                Height = 28, 
                Left = 102,
                Top = 6
            };
            StyleSecondaryButton(btnRotateLeft);
            btnRotateLeft.Click += (s, e) => RotatePreview(-90);
            
            btnRotateRight = new Button 
            { 
                Text = "↷ 90°", 
                Width = 58, 
                Height = 28, 
                Left = 164,
                Top = 6
            };
            StyleSecondaryButton(btnRotateRight);
            btnRotateRight.Click += (s, e) => RotatePreview(90);
            
            btnResetRotation = new Button 
            { 
                Text = "Reset", 
                Width = 52, 
                Height = 28, 
                Left = 226,
                Top = 6
            };
            StyleSecondaryButton(btnResetRotation);
            btnResetRotation.Click += (s, e) => ResetPreviewRotation();
            
            // Add rotation angle display label
            lblRotationAngle = new Label
            {
                Text = "0°", // Default display shows 0 degrees
                Width = 34,
                Height = 28,
                Left = 282,
                Top = 6,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = AppInfo.BrandColors.PrimaryTeal
            };
            
            // Add tooltip for rotation buttons
            var rotationToolTip = new ToolTip();
            rotationToolTip.SetToolTip(btnRotateLeft, "Rotate preview 90° counter-clockwise");
            rotationToolTip.SetToolTip(btnRotateRight, "Rotate preview 90° clockwise");
            rotationToolTip.SetToolTip(btnResetRotation, "Reset preview rotation to 0° (default)");
            rotationToolTip.SetToolTip(lblRotationAngle, "Current preview rotation angle");
            
            previewToolbar.Controls.Add(lblPreviewTitle);
            previewToolbar.Controls.Add(btnRotateLeft);
            previewToolbar.Controls.Add(btnRotateRight);
            previewToolbar.Controls.Add(btnResetRotation);
            previewToolbar.Controls.Add(lblRotationAngle);
            previewToolbar.Controls.Add(CreateBottomDivider());
            
            var previewPanel = new Panel { 
                Dock = DockStyle.Fill, 
                BackColor = Color.FromArgb(241, 245, 249), 
                Padding = new Padding(8),
                AutoScroll = false
            };
            pbPreview = new HighQualityPreviewBox 
            { 
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(241, 245, 249),
                Cursor = Cursors.Hand
            };
            var previewZoomTip = new ToolTip();
            previewZoomTip.SetToolTip(pbPreview, "Double-click to view full-size label preview");
            pbPreview.DoubleClick += (s, e) => ShowFullSizePreview();
            
            // Add resize handler for better preview fitting
            previewPanel.Resize += (s, e) => pbPreview.Invalidate();
            previewPanel.Controls.Add(pbPreview);
            
            var previewContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 5, 0),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            previewContainer.Controls.Add(previewPanel);
            previewContainer.Controls.Add(previewToolbar);

            // Create 3-column table container alongside the reduced-width preview
            var tableContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(5, 0, 0, 0),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            var tableHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(12, 6, 10, 6)
            };
            var lblTableTitle = new Label
            {
                Text = "Serial / PSID List",
                Dock = DockStyle.Left,
                Width = 140,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = AppInfo.BrandColors.DarkText
            };

            btnImport = new Button
            {
                Text = "Import",
                Dock = DockStyle.Right,
                Width = 76,
                Visible = _isAdmin,
                Enabled = _isAdmin
            };
            StyleAccentButton(btnImport, AppInfo.BrandColors.PrimaryTeal);
            if (_isAdmin)
                btnImport.Click += BtnImport_Click;

            var tableToolTip = new ToolTip();
            tableToolTip.SetToolTip(btnImport, "Open Import Modal to import Serial No. & PSID for a Master model");

            tableHeader.Controls.Add(lblTableTitle);
            tableHeader.Controls.Add(btnImport);
            tableHeader.Controls.Add(CreateBottomDivider());

            var tableFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 28,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(10, 0, 10, 0)
            };
            var topFooterDivider = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = Color.FromArgb(226, 232, 240)
            };
            lblTableStatus = new Label
            {
                Text = "Select a Master model or click Import",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 8.25f, FontStyle.Regular),
                ForeColor = AppInfo.BrandColors.LightGray
            };
            tableFooter.Controls.Add(lblTableStatus);
            tableFooter.Controls.Add(topFooterDivider);

            var tablePanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(8)
            };
            dgvLabelTable = CreateThreeColumnTable();
            dgvLabelTable.SelectionChanged += async (s, e) => {
                if (!_suppressSelectionPreview && _hasMasterSerials && dgvLabelTable.SelectedRows.Count > 0)
                {
                    await UpdatePreviewAsync();
                    AutoResetRotation();
                }
            };
            tablePanel.Controls.Add(dgvLabelTable);

            tableContainer.Controls.Add(tablePanel);
            tableContainer.Controls.Add(tableHeader);
            tableContainer.Controls.Add(tableFooter);

            var rightSplit = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            rightSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44f));
            rightSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56f));
            rightSplit.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            rightSplit.Controls.Add(previewContainer, 0, 0);
            rightSplit.Controls.Add(tableContainer, 1, 0);

            right.Controls.Add(rightSplit);

            Controls.Add(right);
            Controls.Add(leftContainer);

            LoadMasterItems();
            LoadDesigns();
            LoadPrinters();
            
            // Ensure auto-reset is triggered and table starts unselected after initial load
            this.Load += (s, e) => {
                ClearTableSelection();
                var timer = new System.Windows.Forms.Timer { Interval = 200 };
                timer.Tick += (ts, te) => {
                    timer.Stop();
                    ClearTableSelection();
                    AutoResetRotation(); // Trigger initial auto-reset
                    FocusScanSerial();
                };
                timer.Start();
            };
        }

        private void LoadPrinters()
        {
            cboPrinter.Items.Clear();
            lblPrinterStatus.Text = "Loading printers...";
            lblPrinterStatus.ForeColor = Color.Blue;
            
            try
            {
                var printers = PrintingService.GetAvailablePrinters();
                if (printers.Count == 0)
                {
                    cboPrinter.Items.Add("No printers found");
                    cboPrinter.SelectedIndex = 0;
                    lblPrinterStatus.Text = "No printers detected. Install a printer driver.";
                    lblPrinterStatus.ForeColor = Color.Red;
                    return;
                }

                foreach (var printer in printers)
                {
                    cboPrinter.Items.Add(printer);
                }

                // Select default printer if available
                string defaultPrinter = PrintingService.GetDefaultPrinter();
                if (!string.IsNullOrEmpty(defaultPrinter))
                {
                    int index = cboPrinter.Items.IndexOf(defaultPrinter);
                    if (index >= 0)
                    {
                        cboPrinter.SelectedIndex = index;
                        string status = PrintingService.GetPrinterStatus(defaultPrinter);
                        lblPrinterStatus.Text = $"Default: {defaultPrinter} - {status}";
                        lblPrinterStatus.ForeColor = status.Contains("Error") ? Color.Red : Color.Green;
                        return;
                    }
                }

                // Select first printer if no default found
                if (cboPrinter.Items.Count > 0)
                {
                    cboPrinter.SelectedIndex = 0;
                    string firstPrinter = printers[0];
                    string status = PrintingService.GetPrinterStatus(firstPrinter);
                    lblPrinterStatus.Text = $"{printers.Count} printer(s) found - {status}";
                    lblPrinterStatus.ForeColor = status.Contains("Error") ? Color.Red : Color.Green;
                }
            }
            catch (Exception ex)
            {
                cboPrinter.Items.Clear();
                cboPrinter.Items.Add($"Error loading printers");
                cboPrinter.SelectedIndex = 0;
                lblPrinterStatus.Text = $"Error: {ex.Message}";
                lblPrinterStatus.ForeColor = Color.Red;
            }
        }

        private void LoadDesigns()
        {
            cboDesign.Items.Clear();
            foreach (var d in Database.GetDesigns())
            {
                cboDesign.Items.Add(new ComboItem { Id = d.Id, Text = $"{d.Name} (#{d.Id})" });
            }
            if (cboDesign.Items.Count > 0) 
            {
                cboDesign.SelectedIndex = 0;
                // Trigger preview update after selection
                _ = UpdatePreviewAsync();
                // Auto-reset when designs are loaded
                AutoResetRotation();
            }
            else
            {
                // Show no design message if no designs available
                pbPreview.Image?.Dispose();
                pbPreview.Image = CreateNoPreviewImage();
            }
        }

        public void RefreshDesigns()
        {
            LoadDesigns();
        }

        public void RefreshMasterItems()
        {
            LoadMasterItems();
        }

        private async void OnMasterSelectedAsync(object? sender, EventArgs e)
        {
            LoadMasterSerialsForSelectedModel();
            if (!string.IsNullOrWhiteSpace(txtScanSerial.Text))
            {
                await ApplyScannedSerialAsync();
            }
            else
            {
                await UpdatePreviewAsync();
                AutoResetRotation();
            }
            FocusScanSerial();
        }

        private void LoadMasterItems(int? selectMasterId = null)
        {
            int? selectedId = selectMasterId ?? (cboMaster.SelectedItem as MasterOption)?.Item?.Id;

            cboMaster.SelectedIndexChanged -= OnMasterSelectedAsync;
            cboMaster.Items.Clear();
            cboMaster.Items.Add(new MasterOption(null));
            foreach (var m in Database.GetMasterItems())
            {
                cboMaster.Items.Add(new MasterOption(m));
            }

            int idx = 0;
            if (selectedId.HasValue)
            {
                for (int i = 1; i < cboMaster.Items.Count; i++)
                {
                    if (cboMaster.Items[i] is MasterOption opt && opt.Item?.Id == selectedId.Value)
                    {
                        idx = i;
                        break;
                    }
                }
            }
            cboMaster.SelectedIndex = idx;
            cboMaster.SelectedIndexChanged += OnMasterSelectedAsync;

            LoadMasterSerialsForSelectedModel();
        }

        private void LoadMasterSerialsForSelectedModel()
        {
            var master = SelectedMasterItem;
            _masterSerials.Clear();

            _suppressSelectionPreview = true;
            dgvLabelTable.Rows.Clear();

            if (master == null)
            {
                dgvLabelTable.ClearSelection();
                lblTableStatus.Text = "Select a Master model or click Import";
                lblTableStatus.ForeColor = AppInfo.BrandColors.LightGray;
            }
            else
            {
                var rows = Database.GetMasterSerials(master.Id, onlyPending: true);
                _masterSerials.AddRange(rows);
                for (int i = 0; i < _masterSerials.Count; i++)
                {
                    dgvLabelTable.Rows.Add((i + 1).ToString(), _masterSerials[i].SerialNo, _masterSerials[i].Psid);
                }

                if (_masterSerials.Count > 0)
                {
                    dgvLabelTable.ClearSelection();
                    if (dgvLabelTable.CurrentCell != null)
                        dgvLabelTable.CurrentCell = null;
                    lblTableStatus.Text = $"{_masterSerials.Count} pending rows for {master.ModelName}";
                    lblTableStatus.ForeColor = AppInfo.BrandColors.PrimaryTeal;
                }
                else if (Database.HasAnyMasterSerials(master.Id))
                {
                    lblTableStatus.Text = $"All imported serials printed for {master.ModelName}";
                    lblTableStatus.ForeColor = AppInfo.BrandColors.PrimaryTeal;
                }
                else
                {
                    lblTableStatus.Text = $"No Serial/PSID imported for {master.ModelName} yet";
                    lblTableStatus.ForeColor = AppInfo.BrandColors.LightGray;
                }
            }

            _suppressSelectionPreview = false;
            if (IsHandleCreated)
            {
                BeginInvoke(new Action(ClearTableSelection));
            }
        }

        private void ClearTableSelection()
        {
            _suppressSelectionPreview = true;
            dgvLabelTable.ClearSelection();
            if (dgvLabelTable.CurrentCell != null)
                dgvLabelTable.CurrentCell = null;
            _suppressSelectionPreview = false;
        }

        private class MasterOption
        {
            public MasterItem? Item { get; }
            public MasterOption(MasterItem? item) { Item = item; }
            public override string ToString() => Item == null
                ? "(None)"
                : string.IsNullOrWhiteSpace(Item.Company)
                    ? Item.ModelName
                    : $"{Item.ModelName} — {Item.Company}";
        }

        private MasterItem? SelectedMasterItem => (cboMaster?.SelectedItem as MasterOption)?.Item;

        private class ComboItem { public int Id; public string Text=""; public override string ToString()=>Text; }
        private int SelectedDesignId => (cboDesign.SelectedItem as ComboItem)?.Id ?? 0;

        private async Task UpdatePreviewAsync()
        {
            // Reset rotation to default 0 degrees when loading new preview
            previewRotationAngle = 0;
            UpdateRotationLabel();
            
            if (SelectedDesignId == 0) 
            {
                SetPreviewImage(CreateNoPreviewImage());
                lblLabelSize.Text = "Label Size: —";
                lblLabelSize.ForeColor = Color.DarkSlateGray;
                return;
            }
            
            long fallbackStart = Database.GetLastPrintedSerial(SelectedDesignId) + 1;
            var prnTemplate = Database.GetPrnByDesignId(SelectedDesignId);
            
            var customDate = DateTime.Now;
            var activeRow = GetSelectedMasterSerial();
            var masterItem = SelectedMasterItem;
            var scannedSerial = txtScanSerial.Text.Trim();
            string prn;
            if (activeRow != null)
            {
                long rowSerial = ParseSerialNumber(activeRow.SerialNo, fallbackStart);
                string slNo = (dgvLabelTable.SelectedRows.Count > 0 ? dgvLabelTable.SelectedRows[0].Index + 1 : 1).ToString();
                prn = ShortcutCodeService.ReplaceShortcutCodes(prnTemplate, rowSerial, customDate, null, activeRow.Psid, activeRow.SerialNo, activeRow.Psid, slNo, masterItem);
            }
            else if (!string.IsNullOrWhiteSpace(scannedSerial))
            {
                long rowSerial = ParseSerialNumber(scannedSerial, fallbackStart);
                prn = ShortcutCodeService.ReplaceShortcutCodes(prnTemplate, rowSerial, customDate, null, null, scannedSerial, null, null, masterItem);
            }
            else
            {
                prn = ShortcutCodeService.ReplaceShortcutCodes(prnTemplate, fallbackStart, customDate, null, null, null, null, null, masterItem);
            }
            
            await RenderPrnPreviewAsync(prn);
        }

        private async Task RenderPrnPreviewAsync(string prn)
        {
            if (SelectedDesignId == 0) return;

            var size = Database.GetDesignSize(SelectedDesignId);
            var (renderW, renderH) = GetEffectiveZplDimensions(prn, size.w, size.h, size.d);
            double wMm = Math.Round(size.w * 25.4, 1);
            double hMm = Math.Round(size.h * 25.4, 1);
            lblLabelSize.Text = $"Label Size: {wMm} mm × {hMm} mm  ({size.w:F1}\" × {size.h:F1}\")";
            lblLabelSize.ForeColor = Color.DarkGreen;

            // First, try to use uploaded preview image
            var previewPath = Database.GetDesignPreviewPath(SelectedDesignId);
            if (!string.IsNullOrWhiteSpace(previewPath) && System.IO.File.Exists(previewPath))
            {
                SetPreviewImage(FileHelper.LoadImageSafely(previewPath));
                return;
            }

            // Second, try ZPL rendering if it's ZPL format
            var type = PrnDetector.Detect(prn);
            if (type == PrnType.ZPL)
            {
                try
                {
                    var img = await PreviewService.RenderZplToImageAsync(prn, renderW, renderH, size.d);
                    if (img != null)
                    {
                        SetPreviewImage(img);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    // Don't show error message, just fall back to text preview
                    System.Diagnostics.Debug.WriteLine($"ZPL preview failed: {ex.Message}");
                }
            }

            // Fallback: Create a better-formatted text preview
            SetPreviewImage(CreateFormattedPreview(prn, type));
            
            // Apply the default rotation to the newly loaded preview
            ApplyRotationToPreview();
        }

        private Image CreateNoPreviewImage()
        {
            // Create a larger, better proportioned preview
            var bmp = new Bitmap(600, 400);
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.White);
            
            // Draw border
            using var borderPen = new Pen(Color.LightGray, 2);
            g.DrawRectangle(borderPen, 1, 1, bmp.Width - 3, bmp.Height - 3);
            
            using var titleFont = new Font("Arial", 20, FontStyle.Bold);
            using var textFont = new Font("Arial", 14);
            
            string message = "No Design Selected";
            string subMessage = "Please select a design to preview the label";
            
            var titleSize = g.MeasureString(message, titleFont);
            var textSize = g.MeasureString(subMessage, textFont);
            
            g.DrawString(message, titleFont, Brushes.DarkGray, 
                (bmp.Width - titleSize.Width) / 2, (bmp.Height - titleSize.Height) / 2 - 30);
            g.DrawString(subMessage, textFont, Brushes.Gray, 
                (bmp.Width - textSize.Width) / 2, (bmp.Height - textSize.Height) / 2 + 20);
                
            return bmp;
        }

        private Image CreateFormattedPreview(string prn, PrnType type)
        {
            // Create a larger, better quality preview
            var bmp = new Bitmap(600, 400);
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.White);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            
            // Draw border
            using var borderPen = new Pen(Color.Black, 2);
            g.DrawRectangle(borderPen, 1, 1, bmp.Width - 3, bmp.Height - 3);
            
            // Draw header with better styling
            using var headerFont = new Font("Arial", 16, FontStyle.Bold);
            using var contentFont = new Font("Consolas", 10);
            
            string header = type == PrnType.ZPL 
                ? "Label Preview - ZPL Format" 
                : $"Label Preview - {type} Format";
            var headerColor = type == PrnType.ZPL ? Brushes.DarkBlue : Brushes.DarkGreen;
            g.DrawString(header, headerFont, headerColor, 15, 15);
            
            // Add serial number info if available
            var serialMatch = System.Text.RegularExpressions.Regex.Match(prn, @"Serial.*?(\d+)");
            if (serialMatch.Success)
            {
                using var serialFont = new Font("Arial", 12, FontStyle.Italic);
                string serialInfo = $"Serial Number: {serialMatch.Groups[1].Value}";
                g.DrawString(serialInfo, serialFont, Brushes.Blue, 15, 45);
            }
            
            // Draw formatted content with better layout
            string content = FormatPrnForDisplay(prn, type);
            var contentRect = new RectangleF(15, 70, bmp.Width - 30, bmp.Height - 85);
            g.DrawString(content, contentFont, Brushes.Black, contentRect);
            
            return bmp;
        }

        private string FormatPrnForDisplay(string prn, PrnType type)
        {
            if (string.IsNullOrWhiteSpace(prn))
                return "No PRN code available";
                
            switch (type)
            {
                case PrnType.ZPL:
                    return FormatZplForDisplay(prn);
                case PrnType.EPL:
                    return "EPL Format Detected\n\nPreview not available for EPL.\nPlease upload a preview image in Design tab.";
                case PrnType.CPCL:
                    return "CPCL Format Detected\n\nPreview not available for CPCL.\nPlease upload a preview image in Design tab.";
                case PrnType.TSPL:
                    return "TSPL Format Detected\n\nPreview not available for TSPL.\nPlease upload a preview image in Design tab.";
                case PrnType.DPL:
                    return "DPL Format Detected\n\nPreview not available for DPL.\nPlease upload a preview image in Design tab.";
                default:
                    return $"Unknown Format\n\nRaw PRN Code:\n{prn.Substring(0, Math.Min(prn.Length, 200))}...";
            }
        }

        private string FormatZplForDisplay(string zpl)
        {
            var lines = zpl.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var formatted = new System.Text.StringBuilder();
            
            formatted.AppendLine("ZPL Code Preview:");
            formatted.AppendLine("(Live preview via Labelary API failed)");
            formatted.AppendLine();
            
            // Show key ZPL information
            var keyInfo = new System.Text.StringBuilder();
            foreach (var line in lines)
            {
                var trimmedLine = line.Trim();
                if (trimmedLine.StartsWith("^FD") && !trimmedLine.Contains("{"))
                {
                    // Show field data
                    var data = trimmedLine.Substring(3).Replace("^FS", "");
                    keyInfo.AppendLine($"Text: {data}");
                }
                else if (trimmedLine.StartsWith("^FD") && trimmedLine.Contains("Serial"))
                {
                    keyInfo.AppendLine($"Field: {trimmedLine.Substring(3).Replace("^FS", "")}");
                }
                else if (trimmedLine.StartsWith("^PW"))
                {
                    keyInfo.AppendLine($"Print Width: {trimmedLine.Substring(3)} dots");
                }
                else if (trimmedLine.StartsWith("^LL"))
                {
                    keyInfo.AppendLine($"Label Length: {trimmedLine.Substring(3)} dots");
                }
            }
            
            if (keyInfo.Length > 0)
            {
                formatted.AppendLine("Label Information:");
                formatted.Append(keyInfo.ToString());
                formatted.AppendLine();
            }
            
            formatted.AppendLine("ZPL Commands:");
            foreach (var line in lines.Take(8)) // Show first 8 lines
            {
                var trimmedLine = line.Trim();
                if (!string.IsNullOrWhiteSpace(trimmedLine))
                {
                    formatted.AppendLine($"  {trimmedLine}");
                }
            }
            
            if (lines.Length > 8)
            {
                formatted.AppendLine("  ...");
                formatted.AppendLine($"  ({lines.Length - 8} more commands)");
            }
            
            return formatted.ToString();
        }

        private async void BtnPrint_Click(object? sender, EventArgs e)
        {
            await ExecutePrintAsync();
        }

        private void ClearScanSerialSilently()
        {
            _scanDebounceTimer.Stop();
            _suppressScanTextChanged = true;
            txtScanSerial.Clear();
            _suppressScanTextChanged = false;
        }

        private async Task ExecutePrintAsync()
        {
            if (SelectedDesignId == 0) { MessageBox.Show("Select a design"); return; }
            long start = Database.GetLastPrintedSerial(SelectedDesignId) + 1;
            
            string selectedPrinter = cboPrinter.SelectedItem?.ToString() ?? "";
            if (string.IsNullOrEmpty(selectedPrinter) || selectedPrinter.Contains("No printers found") || selectedPrinter.Contains("Error loading printers"))
            {
                MessageBox.Show("Please select a valid printer. Click 'Refresh' to reload printers.");
                return;
            }

            var prnTemplate = Database.GetPrnByDesignId(SelectedDesignId);
            
            var customDate = DateTime.Now;
            var masterItem = SelectedMasterItem;
            var scannedSerial = txtScanSerial.Text.Trim();
            
            try
            {
                if (masterItem != null && Database.HasAnyMasterSerials(masterItem.Id))
                {
                    if (string.IsNullOrWhiteSpace(scannedSerial))
                    {
                        MessageBox.Show("Please scan or enter a Serial Number in 'Scan Serial' before printing.",
                            "Scan Serial Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        FocusScanSerial();
                        return;
                    }

                    var dbRecord = Database.FindMasterSerial(masterItem.Id, scannedSerial);
                    if (dbRecord == null)
                    {
                        lblTableStatus.Text = $"Serial '{scannedSerial}' not found in {masterItem.ModelName} list";
                        lblTableStatus.ForeColor = Color.FromArgb(180, 83, 9);
                        MessageBox.Show($"Serial '{scannedSerial}' is not found in '{masterItem.ModelName}' list.",
                            "Serial Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        FocusScanSerial();
                        return;
                    }

                    if (dbRecord.IsPrinted)
                    {
                        ClearScanSerialSilently();
                        ClearTableSelection();
                        lblTableStatus.Text = $"Duplicate! Serial '{dbRecord.SerialNo}' already printed";
                        lblTableStatus.ForeColor = Color.DarkRed;
                        MessageBox.Show(
                            $"Duplicate Print Blocked!\n\nSerial '{dbRecord.SerialNo}' (PSID: {dbRecord.Psid}) has already been printed for '{masterItem.ModelName}'.",
                            "Duplicate Serial Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        FocusScanSerial();
                        return;
                    }

                    int pendingIdx = _masterSerials.FindIndex(x => x.Id == dbRecord.Id);
                    string slNo = (pendingIdx >= 0 ? pendingIdx + 1 : 1).ToString();
                    long serial = ParseSerialNumber(dbRecord.SerialNo, start);

                    var prn = ShortcutCodeService.ReplaceShortcutCodes(
                        prnTemplate, serial, customDate, null, dbRecord.Psid,
                        dbRecord.SerialNo, dbRecord.Psid, slNo, masterItem);

                    var ok = PrintingService.PrintRaw(selectedPrinter, prn);
                    if (!ok)
                    {
                        MessageBox.Show($"Failed to print Serial '{dbRecord.SerialNo}'.");
                        return;
                    }

                    Database.MarkMasterSerialPrinted(dbRecord.Id);
                    Database.LogPrintedSerial(SelectedDesignId, serial, false, null, dbRecord.Psid, masterItem.Id);

                    ClearScanSerialSilently();
                    LoadMasterSerialsForSelectedModel();
                    lblTableStatus.Text = $"Printed: {dbRecord.SerialNo} ({_masterSerials.Count} pending left)";
                    lblTableStatus.ForeColor = AppInfo.BrandColors.PrimaryTeal;
                    PrintCompleted?.Invoke();
                    FocusScanSerial();

                    await RenderPrnPreviewAsync(prn);
                    AutoResetRotation();
                    FocusScanSerial();
                }
                else
                {
                    long serial = string.IsNullOrWhiteSpace(scannedSerial) ? start : ParseSerialNumber(scannedSerial, start);
                    string? serialOverride = string.IsNullOrWhiteSpace(scannedSerial) ? null : scannedSerial;

                    if (!string.IsNullOrWhiteSpace(scannedSerial) && Database.IsSerialPrintedInLogs(SelectedDesignId, serial))
                    {
                        ClearScanSerialSilently();
                        lblTableStatus.Text = $"Duplicate! Serial '{scannedSerial}' already printed";
                        lblTableStatus.ForeColor = Color.DarkRed;
                        MessageBox.Show(
                            $"Duplicate Print Blocked!\n\nSerial '{scannedSerial}' has already been printed for this design.",
                            "Duplicate Serial Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        FocusScanSerial();
                        return;
                    }

                    var prn = ShortcutCodeService.ReplaceShortcutCodes(prnTemplate, serial, customDate, null, null, serialOverride, null, null, masterItem);
                    var ok = PrintingService.PrintRaw(selectedPrinter, prn);
                    if (!ok)
                    {
                        MessageBox.Show($"Failed to print label {serialOverride ?? serial.ToString()}. Stopping print job.");
                        return;
                    }
                    Database.LogPrintedSerial(SelectedDesignId, serial, false, null, null, masterItem?.Id);

                    if (!string.IsNullOrWhiteSpace(scannedSerial))
                    {
                        ClearScanSerialSilently();
                        lblTableStatus.Text = $"Printed: {serialOverride}";
                        lblTableStatus.ForeColor = AppInfo.BrandColors.PrimaryTeal;
                    }
                    PrintCompleted?.Invoke();
                    FocusScanSerial();

                    await RenderPrnPreviewAsync(prn);
                    AutoResetRotation();
                    FocusScanSerial();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Printing failed: {ex.Message}\n\nTip: Make sure the printer is online and properly configured for raw/direct printing.");
                FocusScanSerial();
            }
        }

        private void RotatePreview(int degrees)
        {
            previewRotationAngle = (previewRotationAngle + degrees) % 360;
            if (previewRotationAngle < 0) previewRotationAngle += 360;
            UpdateRotationLabel();
            ApplyRotationToPreview();
        }

        private void ResetPreviewRotation()
        {
            previewRotationAngle = 0; // Reset to default 0 degrees
            UpdateRotationLabel();
            ApplyRotationToPreview();
        }

        private void UpdateRotationLabel()
        {
            lblRotationAngle.Text = $"{previewRotationAngle}°";
        }

        private void SetPreviewImage(Image? newImage)
        {
            var oldImage = pbPreview.Image;
            var oldTag = pbPreview.Tag as Image;
            pbPreview.Tag = null;
            pbPreview.Image = newImage;

            if (oldImage != null && !ReferenceEquals(oldImage, newImage))
                oldImage.Dispose();
            if (oldTag != null && !ReferenceEquals(oldTag, oldImage) && !ReferenceEquals(oldTag, newImage))
                oldTag.Dispose();
        }

        private static (double widthInches, double heightInches) GetEffectiveZplDimensions(string prn, double defaultW, double defaultH, int dpmm)
        {
            double dotsPerInch = dpmm > 0 ? dpmm * 25.4 : 203.2;
            double w = defaultW;
            double h = defaultH;

            foreach (var rawLine in prn.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.Trim();
                if (line.StartsWith("^PW", StringComparison.OrdinalIgnoreCase) && int.TryParse(line.Substring(3), out int pwDots) && pwDots > 0)
                {
                    w = Math.Max(w, Math.Ceiling((pwDots / dotsPerInch) * 10.0) / 10.0);
                }
                else if (line.StartsWith("^LL", StringComparison.OrdinalIgnoreCase) && int.TryParse(line.Substring(3), out int llDots) && llDots > 0)
                {
                    h = Math.Max(h, Math.Ceiling((llDots / dotsPerInch) * 10.0) / 10.0);
                }
            }

            return (w, h);
        }

        private void ShowFullSizePreview()
        {
            if (pbPreview.Image == null) return;

            using var zoomForm = new Form
            {
                Text = "Label Preview (Full Size)",
                Width = Math.Min(1100, Math.Max(600, pbPreview.Image.Width + 60)),
                Height = Math.Min(750, Math.Max(420, pbPreview.Image.Height + 90)),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(241, 245, 249)
            };

            var fullPreview = new HighQualityPreviewBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(241, 245, 249),
                Image = pbPreview.Image
            };
            zoomForm.Controls.Add(fullPreview);
            zoomForm.ShowDialog(this);
        }

        private void ApplyRotationToPreview()
        {
            if (pbPreview.Image == null) return;

            try
            {
                // Store original image in Tag if not already stored
                if (pbPreview.Tag == null)
                {
                    pbPreview.Tag = new Bitmap(pbPreview.Image);
                }

                // Get the original image (without rotation)
                var originalImage = (Image)pbPreview.Tag;

                if (previewRotationAngle == 0)
                {
                    if (!ReferenceEquals(pbPreview.Image, originalImage))
                    {
                        var oldImg = pbPreview.Image;
                        pbPreview.Image = new Bitmap(originalImage);
                        oldImg?.Dispose();
                    }
                    return;
                }

                // Create rotated image
                var rotatedImage = RotateImage(originalImage, previewRotationAngle);
                
                // Update preview with rotated image
                var oldImage = pbPreview.Image;
                pbPreview.Image = rotatedImage;
                
                // Dispose old image if it's not the original
                if (!ReferenceEquals(oldImage, originalImage))
                {
                    oldImage?.Dispose();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error rotating preview: {ex.Message}", "Rotation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private sealed class HighQualityPreviewBox : Control
        {
            private Image? _image;

            [System.ComponentModel.Browsable(false)]
            [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
            public Image? Image
            {
                get => _image;
                set
                {
                    _image = value;
                    Invalidate();
                }
            }

            public HighQualityPreviewBox()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.Clear(BackColor);

                if (_image == null || ClientSize.Width <= 24 || ClientSize.Height <= 24)
                    return;

                int availW = ClientSize.Width - 24;
                int availH = ClientSize.Height - 24;
                float scale = Math.Min((float)availW / _image.Width, (float)availH / _image.Height);
                int drawW = Math.Max(1, (int)Math.Round(_image.Width * scale));
                int drawH = Math.Max(1, (int)Math.Round(_image.Height * scale));
                int x = (ClientSize.Width - drawW) / 2;
                int y = (ClientSize.Height - drawH) / 2;

                var labelRect = new Rectangle(x, y, drawW, drawH);
                var shadowRect = new Rectangle(x + 2, y + 2, drawW, drawH);

                using (var shadowBrush = new SolidBrush(Color.FromArgb(215, 222, 231)))
                {
                    e.Graphics.FillRectangle(shadowBrush, shadowRect);
                }
                e.Graphics.FillRectangle(Brushes.White, labelRect);

                e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                e.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                e.Graphics.DrawImage(_image, labelRect);

                using (var borderPen = new Pen(Color.FromArgb(203, 213, 225), 1))
                {
                    e.Graphics.DrawRectangle(borderPen, labelRect);
                }
            }
        }

        private static Image? RotateImage(Image? image, float angle)
        {
            if (image == null) return null;
            
            // Calculate new size after rotation
            var rad = angle * Math.PI / 180;
            var cos = Math.Abs(Math.Cos(rad));
            var sin = Math.Abs(Math.Sin(rad));
            var newWidth = (int)(image.Width * cos + image.Height * sin);
            var newHeight = (int)(image.Width * sin + image.Height * cos);

            // Create new bitmap with calculated size
            var rotatedImage = new Bitmap(newWidth, newHeight);
            rotatedImage.SetResolution(image.HorizontalResolution, image.VerticalResolution);

            using (var graphics = Graphics.FromImage(rotatedImage))
            {
                // Set high quality rendering
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;

                // Move origin to center, rotate, then move back
                graphics.TranslateTransform(newWidth / 2f, newHeight / 2f);
                graphics.RotateTransform(angle);
                graphics.TranslateTransform(-image.Width / 2f, -image.Height / 2f);
                
                // Draw the rotated image
                graphics.DrawImage(image, 0, 0);
            }

            return rotatedImage;
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            
            // Auto-click reset button and focus Scan Serial when form becomes visible
            if (Visible)
            {
                this.BeginInvoke(new Action(() => {
                    if (!hasAutoReset)
                    {
                        AutoResetRotation();
                    }
                    FocusScanSerial();
                }));
            }
        }

        public void FocusScanSerial()
        {
            if (txtScanSerial != null && !txtScanSerial.IsDisposed && Visible && txtScanSerial.CanFocus)
            {
                txtScanSerial.Focus();
                txtScanSerial.SelectAll();
            }
        }

        private void AutoResetRotation()
        {
            try
            {
                // Automatically trigger reset button click
                if (btnResetRotation != null)
                {
                    // Simulate reset button click
                    ResetPreviewRotation();
                    hasAutoReset = true; // Mark that auto-reset has been performed
                }
            }
            catch (Exception ex)
            {
                // Silently handle any errors during auto-reset
                System.Diagnostics.Debug.WriteLine($"Auto-reset error: {ex.Message}");
            }
        }

        public void TriggerAutoReset()
        {
            // Public method to trigger auto-reset when switching pages
            hasAutoReset = false; // Reset the flag
            if (Visible)
            {
                AutoResetRotation();
                this.BeginInvoke(new Action(FocusScanSerial));
            }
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

        private static Panel CreateCardHeader(string title, string? rightBadgeText = null)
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
                Dock = DockStyle.Left,
                AutoSize = false,
                Width = 220,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = AppInfo.BrandColors.DarkText
            };
            header.Controls.Add(lblTitle);

            if (!string.IsNullOrEmpty(rightBadgeText))
            {
                var lblBadge = new Label
                {
                    Text = rightBadgeText,
                    Dock = DockStyle.Right,
                    AutoSize = false,
                    Width = 80,
                    TextAlign = ContentAlignment.MiddleRight,
                    Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                    ForeColor = AppInfo.BrandColors.LightGray
                };
                header.Controls.Add(lblBadge);
            }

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

        private static DataGridView CreateThreeColumnTable()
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
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular)
            };

            grid.ColumnHeadersDefaultCellStyle.BackColor = AppInfo.BrandColors.PrimaryTeal;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = AppInfo.BrandColors.PrimaryTeal;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            grid.ColumnHeadersHeight = 34;

            grid.DefaultCellStyle.ForeColor = AppInfo.BrandColors.DarkText;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(224, 242, 241);
            grid.DefaultCellStyle.SelectionForeColor = AppInfo.BrandColors.DarkText;
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.DefaultCellStyle.Padding = new Padding(3, 5, 3, 5);
            grid.RowTemplate.MinimumHeight = 28;
            grid.AlternatingRowsDefaultCellStyle.BackColor = AppInfo.BrandColors.BackgroundLight;

            var colSlNo = new DataGridViewTextBoxColumn
            {
                Name = "SlNo",
                HeaderText = "Sl No.",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 56,
                MinimumWidth = 52,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colSlNo.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            var colSerialNo = new DataGridViewTextBoxColumn
            {
                Name = "SerialNo",
                HeaderText = "Serial No.",
                FillWeight = 32,
                MinimumWidth = 108,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colSerialNo.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            var colPsid = new DataGridViewTextBoxColumn
            {
                Name = "Psid",
                HeaderText = "PSID",
                FillWeight = 68,
                MinimumWidth = 220,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colPsid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            grid.Columns.AddRange(new DataGridViewColumn[] { colSlNo, colSerialNo, colPsid });

            return grid;
        }

        private async void BtnImport_Click(object? sender, EventArgs e)
        {
            using var modal = new ImportSerialModal(SelectedMasterItem?.Id);
            if (modal.ShowDialog(this) != DialogResult.OK)
                return;

            LoadMasterItems(modal.SelectedMasterItemId);
            lblTableStatus.Text = $"{modal.InsertedCount} imported ({modal.SkippedCount} duplicates skipped) for {modal.SelectedModelName}";
            lblTableStatus.ForeColor = AppInfo.BrandColors.PrimaryTeal;

            await UpdatePreviewAsync();
            AutoResetRotation();

            MessageBox.Show(
                $"Imported {modal.InsertedCount} Serial / PSID rows for '{modal.SelectedModelName}' from '{modal.ImportedFileName}'." +
                (modal.SkippedCount > 0 ? $"\nSkipped duplicates: {modal.SkippedCount}" : ""),
                "Import Successful",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            FocusScanSerial();
        }

        private MasterSerialItem? GetSelectedMasterSerial()
        {
            if (!_hasMasterSerials || dgvLabelTable.SelectedRows.Count == 0)
                return null;

            int index = dgvLabelTable.SelectedRows[0].Index;
            if (index < 0 || index >= _masterSerials.Count)
                return null;

            return _masterSerials[index];
        }

        private async Task ApplyScannedSerialAsync(bool showErrorPopup = false)
        {
            string scannedSerial = txtScanSerial.Text.Trim();
            var master = SelectedMasterItem;

            if (string.IsNullOrWhiteSpace(scannedSerial))
            {
                ClearTableSelection();
                if (master == null)
                {
                    lblTableStatus.Text = "Select a Master model or click Import";
                    lblTableStatus.ForeColor = AppInfo.BrandColors.LightGray;
                }
                else if (_hasMasterSerials)
                {
                    lblTableStatus.Text = $"{_masterSerials.Count} pending rows for {master.ModelName}";
                    lblTableStatus.ForeColor = AppInfo.BrandColors.PrimaryTeal;
                }
                else if (Database.HasAnyMasterSerials(master.Id))
                {
                    lblTableStatus.Text = $"All imported serials printed for {master.ModelName}";
                    lblTableStatus.ForeColor = AppInfo.BrandColors.PrimaryTeal;
                }
                else
                {
                    lblTableStatus.Text = $"No Serial/PSID imported for {master.ModelName} yet";
                    lblTableStatus.ForeColor = AppInfo.BrandColors.LightGray;
                }

                await UpdatePreviewAsync();
                AutoResetRotation();
                return;
            }

            if (master != null && Database.HasAnyMasterSerials(master.Id))
            {
                var dbRecord = Database.FindMasterSerial(master.Id, scannedSerial);
                if (dbRecord != null && dbRecord.IsPrinted)
                {
                    ClearTableSelection();
                    lblTableStatus.Text = $"Duplicate! Serial '{dbRecord.SerialNo}' already printed";
                    lblTableStatus.ForeColor = Color.DarkRed;

                    if (showErrorPopup)
                    {
                        MessageBox.Show(
                            $"Duplicate Scan!\n\nSerial '{dbRecord.SerialNo}' (PSID: {dbRecord.Psid}) has already been printed for '{master.ModelName}'.\nDuplicate printing is not allowed.",
                            "Duplicate Serial Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        txtScanSerial.Clear();
                        FocusScanSerial();
                        return;
                    }
                }
                else if (dbRecord != null)
                {
                    int matchIndex = _masterSerials.FindIndex(item => item.Id == dbRecord.Id);
                    if (matchIndex >= 0)
                    {
                        _suppressSelectionPreview = true;
                        dgvLabelTable.ClearSelection();
                        dgvLabelTable.Rows[matchIndex].Selected = true;
                        dgvLabelTable.FirstDisplayedScrollingRowIndex = matchIndex;
                        _suppressSelectionPreview = false;

                        lblTableStatus.Text = $"Matched Row {matchIndex + 1}: {dbRecord.SerialNo}";
                        lblTableStatus.ForeColor = AppInfo.BrandColors.PrimaryTeal;
                    }
                }
                else
                {
                    ClearTableSelection();
                    lblTableStatus.Text = $"Serial '{scannedSerial}' not found in {master.ModelName} list";
                    lblTableStatus.ForeColor = Color.FromArgb(180, 83, 9);

                    if (showErrorPopup)
                    {
                        MessageBox.Show(
                            $"Serial '{scannedSerial}' is not found in '{master.ModelName}' list.",
                            "Serial Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        FocusScanSerial();
                    }
                }
            }
            else if (SelectedDesignId > 0)
            {
                long serial = ParseSerialNumber(scannedSerial, 0);
                if (serial > 0 && Database.IsSerialPrintedInLogs(SelectedDesignId, serial))
                {
                    lblTableStatus.Text = $"Duplicate! Serial '{scannedSerial}' already printed";
                    lblTableStatus.ForeColor = Color.DarkRed;

                    if (showErrorPopup)
                    {
                        MessageBox.Show(
                            $"Duplicate Scan!\n\nSerial '{scannedSerial}' has already been printed for this design.",
                            "Duplicate Serial Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        txtScanSerial.Clear();
                        FocusScanSerial();
                        return;
                    }
                }
            }

            await UpdatePreviewAsync();
            AutoResetRotation();
        }

        private static long ParseSerialNumber(string serialText, long fallbackSerial)
        {
            if (long.TryParse(serialText, out long direct))
                return direct;

            var digits = new string(serialText.Where(char.IsDigit).ToArray());
            if (!string.IsNullOrEmpty(digits) && long.TryParse(digits, out long extracted))
                return extracted;

            return fallbackSerial;
        }
    }
}
