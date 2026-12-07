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
        private Button btnTestPrint;
        private Label lblPrinterStatus;
        private PictureBox pbPreview;
        private Button btnRotateLeft;
        private Button btnRotateRight;
        private Button btnResetRotation;
        private Label lblRotationAngle;
        private Label lblLabelSize = new Label();
        private DataGridView dgvLabelTable = null!;
        private Button btnImport = null!;
        private Button btnClearTable = null!;
        private Label lblTableStatus = null!;
        private readonly List<SerialPsidItem> _importedItems = new List<SerialPsidItem>();
        private bool _hasImportedData = false;
        private bool _suppressSelectionPreview = false;
        private int previewRotationAngle = 0; // Default to 0 degrees (0, 90, 180, 270)
        private bool hasAutoReset = false; // Track if auto-reset has been performed

        public PrintForm()
        {
            Dock = DockStyle.Fill;
            BackColor = Color.FromArgb(244, 246, 249);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            Padding = new Padding(8);

            // TableLayoutPanel for left panel
            var leftTable = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 265,
                Padding = new Padding(12, 10, 12, 6),
                ColumnCount = 4,
                RowCount = 7,
                BackColor = Color.White
            };
            leftTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100)); // label col
            leftTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));  // main input col
            leftTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));  // button col
            leftTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));  // button col
            for (int i = 0; i < 6; i++) leftTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            leftTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var toolTip = new ToolTip();

            var lblDesign = new Label { Text = "Select Design:", Anchor = AnchorStyles.Left, AutoSize = true, ForeColor = AppInfo.BrandColors.DarkText, Margin = new Padding(0, 6, 4, 6) };
            cboDesign = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(2, 4, 2, 4) };
            cboDesign.SelectedIndexChanged += async (s,e)=> {
                await UpdatePreviewAsync();
                // Trigger auto-reset when design is selected
                AutoResetRotation();
                FocusScanSerial();
            };
            leftTable.Controls.Add(lblDesign, 0, 0);
            leftTable.SetColumnSpan(cboDesign, 3);
            leftTable.Controls.Add(cboDesign, 1, 0);

            var lblMaster = new Label { Text = "Select Master:", Anchor = AnchorStyles.Left, AutoSize = true, ForeColor = AppInfo.BrandColors.DarkText, Margin = new Padding(0, 6, 4, 6) };
            cboMaster = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(2, 4, 2, 4) };
            cboMaster.SelectedIndexChanged += async (s, e) => {
                await UpdatePreviewAsync();
                AutoResetRotation();
                FocusScanSerial();
            };
            toolTip.SetToolTip(cboMaster, "Select a saved Master record to populate {MODEL_NAME}, {TYPE}, {MAKE_COUNTRY}, {WEBSITE}, {COMPANY}, {PN}, {FW}, {RATED}, and {WARRANTY}.");
            leftTable.Controls.Add(lblMaster, 0, 1);
            leftTable.SetColumnSpan(cboMaster, 3);
            leftTable.Controls.Add(cboMaster, 1, 1);

            var lblPrinter = new Label { Text = "Select Printer:", Anchor = AnchorStyles.Left, AutoSize = true, ForeColor = AppInfo.BrandColors.DarkText, Margin = new Padding(0, 6, 4, 6) };
            cboPrinter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(2, 4, 4, 4) };
            btnRefreshPrinters = new Button { Text = "Refresh", Dock = DockStyle.Fill, Height = 28, Margin = new Padding(2, 3, 2, 3) };
            StyleSecondaryButton(btnRefreshPrinters);
            btnRefreshPrinters.Click += (s,e) => { LoadPrinters(); FocusScanSerial(); };
            leftTable.Controls.Add(lblPrinter, 0, 2);
            leftTable.SetColumnSpan(cboPrinter, 2);
            leftTable.Controls.Add(cboPrinter, 1, 2);
            leftTable.Controls.Add(btnRefreshPrinters, 3, 2);

            lblPrinterStatus = new Label { Text = "Loading printers...", ForeColor = AppInfo.BrandColors.SecondaryBlue, AutoSize = true, Anchor = AnchorStyles.Left, Font = new Font("Segoe UI", 8.25f), Margin = new Padding(0, 0, 0, 6) };
            leftTable.SetColumnSpan(lblPrinterStatus, 4);
            leftTable.Controls.Add(lblPrinterStatus, 0, 3);

            var lblScanSerial = new Label { Text = "Scan Serial:", Anchor = AnchorStyles.Left, AutoSize = true, ForeColor = AppInfo.BrandColors.DarkText, Margin = new Padding(0, 6, 4, 6) };
            txtScanSerial = new TextBox
            {
                PlaceholderText = "Scan or enter serial number...",
                Dock = DockStyle.Fill,
                Margin = new Padding(2, 4, 2, 4)
            };
            toolTip.SetToolTip(txtScanSerial, "Scan or enter a serial number.");
            leftTable.Controls.Add(lblScanSerial, 0, 4);
            leftTable.SetColumnSpan(txtScanSerial, 3);
            leftTable.Controls.Add(txtScanSerial, 1, 4);

            var buttonRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Height = 40,
                Margin = new Padding(0, 8, 0, 4)
            };
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            buttonRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            btnPreview = new Button { Text = "Preview", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 4, 0) };
            StyleAccentButton(btnPreview, AppInfo.BrandColors.SecondaryBlue);
            btnPreview.Click += async (s,e)=> {
                await UpdatePreviewAsync();
                AutoResetRotation(); // Auto-reset when preview button is clicked
                FocusScanSerial();
            };
            btnPrint = new Button { Text = "Print", Dock = DockStyle.Fill, Margin = new Padding(2, 0, 2, 0) };
            StyleAccentButton(btnPrint, AppInfo.BrandColors.PrimaryTeal);
            btnPrint.Click += BtnPrint_Click;
            btnTestPrint = new Button { Text = "Test Printer", Dock = DockStyle.Fill, Margin = new Padding(4, 0, 0, 0) };
            StyleSecondaryButton(btnTestPrint);
            btnTestPrint.Click += BtnTestPrint_Click;
            buttonRow.Controls.Add(btnPreview, 0, 0);
            buttonRow.Controls.Add(btnPrint, 1, 0);
            buttonRow.Controls.Add(btnTestPrint, 2, 0);

            leftTable.SetColumnSpan(buttonRow, 4);
            leftTable.Controls.Add(buttonRow, 0, 5);

            lblLabelSize.Text = "Label Size: —";
            lblLabelSize.ForeColor = AppInfo.BrandColors.LightGray;
            lblLabelSize.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            lblLabelSize.AutoSize = true;
            lblLabelSize.Anchor = AnchorStyles.Left;
            lblLabelSize.Margin = new Padding(0, 6, 0, 2);
            leftTable.SetColumnSpan(lblLabelSize, 4);
            leftTable.Controls.Add(lblLabelSize, 0, 6);

            // Create a card container for the left side that contains header, form table, and logo
            var leftContainer = new Panel
            {
                Dock = DockStyle.Left,
                Width = 445,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            var leftHeader = CreateCardHeader("Print Settings");
            
            // Add Viros logo to bottom left corner with preserved aspect ratio
            var logoPictureBox = LogoService.CreateLogoPictureBox(135, 70, 12, 8);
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
                Width = 100,
                Height = 30,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = AppInfo.BrandColors.DarkText
            };
            
            // Create rotation buttons
            btnRotateLeft = new Button 
            { 
                Text = "↶ 90°", 
                Width = 64, 
                Height = 28, 
                Left = 114,
                Top = 6
            };
            StyleSecondaryButton(btnRotateLeft);
            btnRotateLeft.Click += (s, e) => RotatePreview(-90);
            
            btnRotateRight = new Button 
            { 
                Text = "↷ 90°", 
                Width = 64, 
                Height = 28, 
                Left = 184,
                Top = 6
            };
            StyleSecondaryButton(btnRotateRight);
            btnRotateRight.Click += (s, e) => RotatePreview(90);
            
            btnResetRotation = new Button 
            { 
                Text = "Reset", 
                Width = 58, 
                Height = 28, 
                Left = 254,
                Top = 6
            };
            StyleSecondaryButton(btnResetRotation);
            btnResetRotation.Click += (s, e) => ResetPreviewRotation();
            
            // Add rotation angle display label
            lblRotationAngle = new Label
            {
                Text = "0°", // Default display shows 0 degrees
                Width = 42,
                Height = 28,
                Left = 318,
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
                BackColor = Color.FromArgb(248, 250, 252), 
                Padding = new Padding(12),
                AutoScroll = false
            };
            pbPreview = new PictureBox 
            { 
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,  // Maintains aspect ratio and fills preview card
                BorderStyle = BorderStyle.FixedSingle, 
                BackColor = Color.White
            };
            
            // Add resize handler for better preview fitting
            previewPanel.Resize += (s, e) => {
                if (pbPreview.Image != null)
                {
                    pbPreview.Refresh();
                    pbPreview.Invalidate();
                }
            };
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

            btnClearTable = new Button
            {
                Text = "Reset",
                Dock = DockStyle.Right,
                Width = 56,
                Margin = new Padding(4, 0, 0, 0),
                Enabled = false
            };
            StyleSecondaryButton(btnClearTable);
            btnClearTable.Click += BtnClearTable_Click;

            btnImport = new Button
            {
                Text = "Import",
                Dock = DockStyle.Right,
                Width = 72
            };
            StyleAccentButton(btnImport, AppInfo.BrandColors.PrimaryTeal);
            btnImport.Click += BtnImport_Click;

            var btnSpacer = new Panel { Dock = DockStyle.Right, Width = 6, BackColor = Color.Transparent };

            var tableToolTip = new ToolTip();
            tableToolTip.SetToolTip(btnImport, "Import Serial No. & PSID from Excel (.xlsx) or CSV (.csv)");
            tableToolTip.SetToolTip(btnClearTable, "Clear imported data and restore sample rows");

            tableHeader.Controls.Add(lblTableTitle);
            tableHeader.Controls.Add(btnImport);
            tableHeader.Controls.Add(btnSpacer);
            tableHeader.Controls.Add(btnClearTable);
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
                Text = "Sample data (5 rows) — Click Import for Excel/CSV",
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
                if (!_suppressSelectionPreview && _hasImportedData && dgvLabelTable.SelectedRows.Count > 0)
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
            rightSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54f));
            rightSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46f));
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
                dgvLabelTable.ClearSelection();
                var timer = new System.Windows.Forms.Timer { Interval = 200 };
                timer.Tick += (ts, te) => {
                    timer.Stop();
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

        private void LoadMasterItems()
        {
            int? selectedId = (cboMaster.SelectedItem as MasterOption)?.Item?.Id;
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
                pbPreview.Image?.Dispose();
                pbPreview.Tag = null; // Clear stored original image
                pbPreview.Image = CreateNoPreviewImage();
                lblLabelSize.Text = "Label Size: —";
                lblLabelSize.ForeColor = Color.DarkSlateGray;
                return;
            }
            
            int fallbackStart = Database.GetLastPrintedSerial(SelectedDesignId) + 1;
            var prnTemplate = Database.GetPrnByDesignId(SelectedDesignId);
            
            var customDate = DateTime.Now;
            var activeRow = GetSelectedImportedItem();
            var masterItem = SelectedMasterItem;
            var scannedSerial = txtScanSerial.Text.Trim();
            string prn;
            if (activeRow != null)
            {
                int rowSerial = ParseSerialNumber(activeRow.SerialNo, fallbackStart);
                prn = ShortcutCodeService.ReplaceShortcutCodes(prnTemplate, rowSerial, customDate, null, activeRow.Psid, activeRow.SerialNo, activeRow.Psid, activeRow.SlNo, masterItem);
            }
            else if (!string.IsNullOrWhiteSpace(scannedSerial))
            {
                int rowSerial = ParseSerialNumber(scannedSerial, fallbackStart);
                prn = ShortcutCodeService.ReplaceShortcutCodes(prnTemplate, rowSerial, customDate, null, null, scannedSerial, null, null, masterItem);
            }
            else
            {
                prn = ShortcutCodeService.ReplaceShortcutCodes(prnTemplate, fallbackStart, customDate, null, null, null, null, null, masterItem);
            }
            
            var size = Database.GetDesignSize(SelectedDesignId);
            double wMm = Math.Round(size.w * 25.4, 1);
            double hMm = Math.Round(size.h * 25.4, 1);
            lblLabelSize.Text = $"Label Size: {wMm} mm × {hMm} mm  ({size.w:F1}\" × {size.h:F1}\")";
            lblLabelSize.ForeColor = Color.DarkGreen;
            System.Drawing.Image? img = null;

            // First, try to use uploaded preview image
            var previewPath = Database.GetDesignPreviewPath(SelectedDesignId);
            if (!string.IsNullOrWhiteSpace(previewPath) && System.IO.File.Exists(previewPath))
            {
                pbPreview.Image?.Dispose();
                pbPreview.Tag = null; // Clear stored original image
                pbPreview.Image = FileHelper.LoadImageSafely(previewPath);
                return;
            }

            // Second, try ZPL rendering if it's ZPL format
            var type = PrnDetector.Detect(prn);
            if (type == PrnType.ZPL)
            {
                try
                {
                    img = await PreviewService.RenderZplToImageAsync(prn, size.w, size.h, size.d);
                    if (img != null)
                    {
                        pbPreview.Image?.Dispose();
                        pbPreview.Tag = null; // Clear stored original image
                        pbPreview.Image = img;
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
            pbPreview.Image?.Dispose();
            pbPreview.Tag = null; // Clear stored original image
            pbPreview.Image = CreateFormattedPreview(prn, type);
            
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

        private void BtnPrint_Click(object? sender, EventArgs e)
        {
            if (SelectedDesignId == 0) { MessageBox.Show("Select a design"); return; }
            int start = Database.GetLastPrintedSerial(SelectedDesignId) + 1;
            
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
                if (_hasImportedData && _importedItems.Count > 0)
                {
                    int printedCount = 0;
                    for (int i = 0; i < _importedItems.Count; i++)
                    {
                        var item = _importedItems[i];
                        int serial = ParseSerialNumber(item.SerialNo, start + i);
                        var prn = ShortcutCodeService.ReplaceShortcutCodes(
                            prnTemplate, serial, customDate, null, item.Psid,
                            item.SerialNo, item.Psid, item.SlNo, masterItem);

                        var ok = PrintingService.PrintRaw(selectedPrinter, prn);
                        if (!ok)
                        {
                            MessageBox.Show($"Failed to print row {item.SlNo} (Serial: {item.SerialNo}). Stopping print job.");
                            return;
                        }
                        Database.LogPrintedSerial(SelectedDesignId, serial, false, null, item.Psid);
                        printedCount++;
                    }
                    MessageBox.Show($"Successfully printed {printedCount} imported labels to printer '{selectedPrinter}'\nDate: {customDate:dd/MM/yyyy}");
                }
                else
                {
                    int serial = string.IsNullOrWhiteSpace(scannedSerial) ? start : ParseSerialNumber(scannedSerial, start);
                    string? serialOverride = string.IsNullOrWhiteSpace(scannedSerial) ? null : scannedSerial;
                    var prn = ShortcutCodeService.ReplaceShortcutCodes(prnTemplate, serial, customDate, null, null, serialOverride, null, null, masterItem);
                    var ok = PrintingService.PrintRaw(selectedPrinter, prn);
                    if (!ok)
                    {
                        MessageBox.Show($"Failed to print label {serialOverride ?? serial.ToString()}. Stopping print job.");
                        return;
                    }
                    Database.LogPrintedSerial(SelectedDesignId, serial, false, null, null);
                    MessageBox.Show($"Successfully printed label {(serialOverride ?? serial.ToString())} to printer '{selectedPrinter}'\nDate: {customDate:dd/MM/yyyy}");
                }
                
                // Notify that printing is completed to refresh reports
                PrintCompleted?.Invoke();
                FocusScanSerial();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Printing failed: {ex.Message}\n\nTip: Make sure the printer is online and properly configured for raw/direct printing.");
            }
        }

        private void BtnTestPrint_Click(object? sender, EventArgs e)
        {
            string selectedPrinter = cboPrinter.SelectedItem?.ToString() ?? "";
            if (string.IsNullOrEmpty(selectedPrinter) || selectedPrinter.Contains("No printers found") || selectedPrinter.Contains("Error loading printers"))
            {
                MessageBox.Show("Please select a valid printer first.");
                return;
            }

            try
            {
                lblPrinterStatus.Text = "Testing printer...";
                lblPrinterStatus.ForeColor = Color.Blue;
                Application.DoEvents(); // Update UI

                bool success = PrintingService.TestPrinter(selectedPrinter);
                
                if (success)
                {
                    lblPrinterStatus.Text = $"Test successful - {selectedPrinter} is ready";
                    lblPrinterStatus.ForeColor = Color.Green;
                    MessageBox.Show($"Test print sent successfully to '{selectedPrinter}'!\n\nIf you have a ZPL-compatible label printer, you should see a test label with 'Test Print' text.", "Test Print Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    lblPrinterStatus.Text = $"Test failed - {selectedPrinter} may not support raw printing";
                    lblPrinterStatus.ForeColor = Color.Orange;
                    MessageBox.Show($"Test print failed on '{selectedPrinter}'.\n\nThis printer may not support raw/direct printing or may be offline.", "Test Print Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                lblPrinterStatus.Text = $"Test error - {ex.Message}";
                lblPrinterStatus.ForeColor = Color.Red;
                MessageBox.Show($"Test print error: {ex.Message}", "Test Print Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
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

                // Create rotated image
                var rotatedImage = RotateImage(originalImage, previewRotationAngle);
                
                // Update preview with rotated image
                var oldImage = pbPreview.Image;
                pbPreview.Image = rotatedImage;
                
                // Dispose old image if it's not the original
                if (oldImage != originalImage)
                {
                    oldImage?.Dispose();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error rotating preview: {ex.Message}", "Rotation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                EnableHeadersVisualStyles = false,
                Font = new Font("Segoe UI", 9f, FontStyle.Regular)
            };

            grid.ColumnHeadersDefaultCellStyle.BackColor = AppInfo.BrandColors.PrimaryTeal;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = AppInfo.BrandColors.PrimaryTeal;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.ColumnHeadersHeight = 34;

            grid.DefaultCellStyle.ForeColor = AppInfo.BrandColors.DarkText;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(224, 242, 241);
            grid.DefaultCellStyle.SelectionForeColor = AppInfo.BrandColors.DarkText;
            grid.RowTemplate.Height = 30;
            grid.AlternatingRowsDefaultCellStyle.BackColor = AppInfo.BrandColors.BackgroundLight;

            var colSlNo = new DataGridViewTextBoxColumn
            {
                Name = "SlNo",
                HeaderText = "Sl No.",
                FillWeight = 22,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colSlNo.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            var colSerialNo = new DataGridViewTextBoxColumn
            {
                Name = "SerialNo",
                HeaderText = "Serial No.",
                FillWeight = 39,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colSerialNo.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            var colPsid = new DataGridViewTextBoxColumn
            {
                Name = "Psid",
                HeaderText = "PSID",
                FillWeight = 39,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colPsid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            grid.Columns.AddRange(new DataGridViewColumn[] { colSlNo, colSerialNo, colPsid });

            // Populate dummy rows
            PopulateSampleRows(grid);

            return grid;
        }

        private async void BtnImport_Click(object? sender, EventArgs e)
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Import Serial / PSID List",
                Filter = "Excel & CSV Files (*.xlsx;*.csv)|*.xlsx;*.csv|Excel Files (*.xlsx)|*.xlsx|CSV Files (*.csv)|*.csv|All Files (*.*)|*.*"
            };

            if (ofd.ShowDialog() != DialogResult.OK)
                return;

            try
            {
                var items = ImportService.ImportFromFile(ofd.FileName);
                _importedItems.Clear();
                _importedItems.AddRange(items);
                _hasImportedData = true;

                _suppressSelectionPreview = true;
                dgvLabelTable.Rows.Clear();
                foreach (var item in _importedItems)
                {
                    dgvLabelTable.Rows.Add(item.SlNo, item.SerialNo, item.Psid);
                }
                if (dgvLabelTable.Rows.Count > 0)
                {
                    dgvLabelTable.Rows[0].Selected = true;
                }
                _suppressSelectionPreview = false;

                btnClearTable.Enabled = true;
                lblTableStatus.Text = $"{_importedItems.Count} rows imported from {Path.GetFileName(ofd.FileName)}";
                lblTableStatus.ForeColor = AppInfo.BrandColors.PrimaryTeal;

                await UpdatePreviewAsync();
                AutoResetRotation();

                MessageBox.Show($"Imported {_importedItems.Count} rows from '{Path.GetFileName(ofd.FileName)}'.", "Import Successful",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                FocusScanSerial();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Import failed: {ex.Message}", "Import Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async void BtnClearTable_Click(object? sender, EventArgs e)
        {
            _importedItems.Clear();
            _hasImportedData = false;

            _suppressSelectionPreview = true;
            dgvLabelTable.Rows.Clear();
            PopulateSampleRows(dgvLabelTable);
            dgvLabelTable.ClearSelection();
            _suppressSelectionPreview = false;

            btnClearTable.Enabled = false;
            lblTableStatus.Text = "Sample data (5 rows) — Click Import for Excel/CSV";
            lblTableStatus.ForeColor = AppInfo.BrandColors.LightGray;

            await UpdatePreviewAsync();
            AutoResetRotation();
            FocusScanSerial();
        }

        private SerialPsidItem? GetSelectedImportedItem()
        {
            if (!_hasImportedData || _importedItems.Count == 0)
                return null;

            int index = dgvLabelTable.SelectedRows.Count > 0 ? dgvLabelTable.SelectedRows[0].Index : 0;
            if (index < 0 || index >= _importedItems.Count)
                index = 0;

            return _importedItems[index];
        }

        private static int ParseSerialNumber(string serialText, int fallbackSerial)
        {
            if (int.TryParse(serialText, out int direct))
                return direct;

            var digits = new string(serialText.Where(char.IsDigit).ToArray());
            if (!string.IsNullOrEmpty(digits) && int.TryParse(digits, out int extracted))
                return extracted;

            return fallbackSerial;
        }

        private static void PopulateSampleRows(DataGridView grid)
        {
            grid.Rows.Add("1", "0001", "PSID-1001");
            grid.Rows.Add("2", "0002", "PSID-1002");
            grid.Rows.Add("3", "0003", "PSID-1003");
            grid.Rows.Add("4", "0004", "PSID-1004");
            grid.Rows.Add("5", "0005", "PSID-1005");
        }
    }
}
