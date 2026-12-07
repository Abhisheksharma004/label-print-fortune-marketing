using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace LabelPrinterApp.Services
{
    public static class LogoService
    {
        private static Image? _cachedLogo;
        
        // Method to clear cache for testing
        public static void ClearCache()
        {
            _cachedLogo?.Dispose();
            _cachedLogo = null;
        }
        
        public static Image GetLogo()
        {
            if (_cachedLogo != null) return _cachedLogo;
            
            try
            {
                // First try to load from embedded resources
                var assembly = Assembly.GetExecutingAssembly();
                var resourceNames = assembly.GetManifestResourceNames();
                System.Diagnostics.Debug.WriteLine($"Available embedded resources: {string.Join(", ", resourceNames)}");
                
                var resourceName = "LabelPrinterApp.Resources.viros_logo_main.jpg";
                System.Diagnostics.Debug.WriteLine($"Looking for resource: {resourceName}");
                
                using (var stream = assembly.GetManifestResourceStream(resourceName))
                {
                    if (stream != null)
                    {
                        _cachedLogo = Image.FromStream(stream);
                        System.Diagnostics.Debug.WriteLine("Logo loaded from embedded resources");
                        return _cachedLogo;
                    }
                }
                System.Diagnostics.Debug.WriteLine("Embedded resource not found");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Embedded resource failed: {ex.Message}");
                // Embedded resource failed, try file system
            }
            
            try
            {
                // Try to load from file system
                var exePath = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (!string.IsNullOrEmpty(exePath))
                {
                    var logoPath = Path.Combine(exePath, "Resources", "viros_logo_main.jpg");
                    System.Diagnostics.Debug.WriteLine($"Trying to load from: {logoPath}");
                    
                    if (File.Exists(logoPath))
                    {
                        _cachedLogo = Image.FromFile(logoPath);
                        System.Diagnostics.Debug.WriteLine("Logo loaded from file system");
                        return _cachedLogo;
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine("File does not exist");
                    }
                }
                
                // Try alternative path (during development)
                var altLogoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Resources", "viros_logo_main.jpg");
                System.Diagnostics.Debug.WriteLine($"Trying alternative path: {altLogoPath}");
                if (File.Exists(altLogoPath))
                {
                    _cachedLogo = Image.FromFile(altLogoPath);
                    System.Diagnostics.Debug.WriteLine("Logo loaded from alternative path");
                    return _cachedLogo;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"File system loading failed: {ex.Message}");
                // File system loading failed
            }
            
            // Fallback: Create enhanced Viros logo
            System.Diagnostics.Debug.WriteLine("Using enhanced fallback logo");
            return CreateFallbackLogo();
        }
        
        public static Image GetResizedLogo(int width, int height)
        {
            var originalLogo = GetLogo();
            var resized = new Bitmap(width, height);
            
            using (var graphics = Graphics.FromImage(resized))
            {
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(originalLogo, 0, 0, width, height);
            }
            
            return resized;
        }
        
        private static Image CreateFallbackLogo()
        {
            var bitmap = new Bitmap(400, 120);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.White);
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                
                // Create gradient background similar to the Viros design
                using (var bgBrush = new System.Drawing.Drawing2D.LinearGradientBrush(
                    new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                    Color.FromArgb(240, 248, 255), // Light blue
                    Color.FromArgb(70, 130, 180),  // Steel blue
                    45))
                {
                    graphics.FillRectangle(bgBrush, 0, 0, bitmap.Width, bitmap.Height);
                }
                
                // Draw main company name
                using (var titleFont = new Font("Arial", 24, FontStyle.Bold))
                using (var titleBrush = new SolidBrush(Color.FromArgb(25, 25, 112))) // Navy blue
                {
                    graphics.DrawString("VIROS ENTREPRENEURS", titleFont, titleBrush, 15, 15);
                }
                
                // Draw subtitle
                using (var subtitleFont = new Font("Arial", 12, FontStyle.Regular))
                using (var subtitleBrush = new SolidBrush(Color.FromArgb(25, 25, 112)))
                {
                    graphics.DrawString("IT Solutions Pvt. Ltd.", subtitleFont, subtitleBrush, 15, 50);
                }
                
                // Draw tagline
                using (var taglineFont = new Font("Arial", 10, FontStyle.Italic))
                using (var taglineBrush = new SolidBrush(Color.FromArgb(70, 70, 70)))
                {
                    graphics.DrawString("Deals in AIDC, IT Hardware Software & Solutions", taglineFont, taglineBrush, 15, 75);
                }
                
                // Draw VE logo on the right side
                using (var logoFont = new Font("Arial", 36, FontStyle.Bold))
                using (var logoBrush = new SolidBrush(Color.FromArgb(0, 150, 136))) // Teal
                {
                    var logoText = "VE";
                    var logoSize = graphics.MeasureString(logoText, logoFont);
                    
                    // Create circular background for VE
                    var circleRect = new Rectangle(
                        bitmap.Width - 90, 
                        (bitmap.Height - 70) / 2, 
                        70, 70);
                    
                    using (var circleBrush = new SolidBrush(Color.White))
                    {
                        graphics.FillEllipse(circleBrush, circleRect);
                        graphics.DrawEllipse(new Pen(Color.FromArgb(0, 150, 136), 3), circleRect);
                    }
                    
                    // Center the VE text in the circle
                    var textX = circleRect.X + (circleRect.Width - logoSize.Width) / 2;
                    var textY = circleRect.Y + (circleRect.Height - logoSize.Height) / 2;
                    graphics.DrawString(logoText, logoFont, logoBrush, textX, textY);
                }
                
                // Add some decorative elements
                using (var accentBrush = new SolidBrush(Color.FromArgb(0, 123, 191)))
                {
                    // Small decorative dots
                    for (int i = 0; i < 3; i++)
                    {
                        graphics.FillEllipse(accentBrush, 15 + (i * 15), 95, 8, 8);
                    }
                }
            }
            
            return bitmap;
        }
        
        public static PictureBox CreateLogoPictureBox(int width, int height, int left, int top)
        {
            var pictureBox = new PictureBox
            {
                Image = GetResizedLogo(width, height),
                SizeMode = PictureBoxSizeMode.StretchImage,
                Width = width,
                Height = height,
                Left = left,
                Top = top,
                BackColor = Color.Transparent
            };
            
            return pictureBox;
        }
    }
}
