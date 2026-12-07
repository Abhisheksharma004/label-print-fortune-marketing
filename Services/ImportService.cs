using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualBasic.FileIO;
using OfficeOpenXml;

namespace LabelPrinterApp.Services
{
    public record SerialPsidItem(string SlNo, string SerialNo, string Psid);

    public static class ImportService
    {
        static ImportService()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        }

        /// <summary>
        /// Imports Serial No. and PSID rows from an Excel (.xlsx) or CSV (.csv) file.
        /// </summary>
        public static List<SerialPsidItem> ImportFromFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("Selected file does not exist.", filePath);

            var ext = Path.GetExtension(filePath).ToLowerInvariant();
            IEnumerable<string[]> rawRows = ext switch
            {
                ".xlsx" => ReadExcelRows(filePath),
                ".csv" => ReadCsvRows(filePath),
                _ => throw new NotSupportedException($"Unsupported file format '{ext}'. Please select an .xlsx or .csv file.")
            };

            var items = ParseRows(rawRows);
            if (items.Count == 0)
                throw new InvalidDataException("No valid data rows were found in the selected file.");

            return items;
        }

        private static List<string[]> ReadExcelRows(string filePath)
        {
            var rows = new List<string[]>();
            using var package = new ExcelPackage(new FileInfo(filePath));
            var worksheet = package.Workbook.Worksheets.FirstOrDefault()
                ?? throw new InvalidDataException("The Excel workbook does not contain any worksheets.");

            if (worksheet.Dimension == null)
                return rows;

            int rowCount = worksheet.Dimension.End.Row;
            int colCount = worksheet.Dimension.End.Column;

            for (int r = worksheet.Dimension.Start.Row; r <= rowCount; r++)
            {
                var row = new string[colCount];
                for (int c = 1; c <= colCount; c++)
                {
                    row[c - 1] = worksheet.Cells[r, c].Text?.Trim() ?? string.Empty;
                }
                rows.Add(row);
            }

            return rows;
        }

        private static List<string[]> ReadCsvRows(string filePath)
        {
            var rows = new List<string[]>();
            using var parser = new TextFieldParser(filePath);
            parser.TextFieldType = FieldType.Delimited;
            parser.SetDelimiters(",");
            parser.HasFieldsEnclosedInQuotes = true;
            parser.TrimWhiteSpace = true;

            while (!parser.EndOfData)
            {
                var fields = parser.ReadFields();
                if (fields != null)
                    rows.Add(fields.Select(f => f?.Trim() ?? string.Empty).ToArray());
            }

            return rows;
        }

        private static List<SerialPsidItem> ParseRows(IEnumerable<string[]> rawRows)
        {
            var nonEmptyRows = rawRows
                .Where(r => r.Any(cell => !string.IsNullOrWhiteSpace(cell)))
                .ToList();

            if (nonEmptyRows.Count == 0)
                return new List<SerialPsidItem>();

            int slCol = -1;
            int serialCol = -1;
            int psidCol = -1;
            int startIndex = 0;

            // Detect header row by matching common column titles
            var firstRow = nonEmptyRows[0];
            for (int i = 0; i < firstRow.Length; i++)
            {
                var header = firstRow[i].ToLowerInvariant().Replace(".", "").Replace(" ", "");
                if (slCol < 0 && (header == "slno" || header == "srno" || header == "sno" || header == "sl" || header == "no"))
                    slCol = i;
                else if (serialCol < 0 && (header.Contains("serial") || header == "sn" || header == "s/n"))
                    serialCol = i;
                else if (psidCol < 0 && (header.Contains("psid") || header.Contains("pdi")))
                    psidCol = i;
            }

            bool hasHeader = serialCol >= 0 || psidCol >= 0 || slCol >= 0;
            if (hasHeader)
            {
                startIndex = 1;
                if (serialCol < 0)
                    serialCol = slCol >= 0 ? (slCol + 1 < firstRow.Length ? slCol + 1 : 0) : 0;
                if (psidCol < 0)
                    psidCol = serialCol + 1 < firstRow.Length ? serialCol + 1 : -1;
            }
            else
            {
                if (firstRow.Length >= 3)
                {
                    slCol = 0;
                    serialCol = 1;
                    psidCol = 2;
                }
                else if (firstRow.Length == 2)
                {
                    serialCol = 0;
                    psidCol = 1;
                }
                else
                {
                    serialCol = 0;
                }
            }

            var items = new List<SerialPsidItem>();
            for (int i = startIndex; i < nonEmptyRows.Count; i++)
            {
                var row = nonEmptyRows[i];
                string slNo = (slCol >= 0 && slCol < row.Length) ? row[slCol] : string.Empty;
                string serialNo = (serialCol >= 0 && serialCol < row.Length) ? row[serialCol] : string.Empty;
                string psid = (psidCol >= 0 && psidCol < row.Length) ? row[psidCol] : string.Empty;

                if (string.IsNullOrWhiteSpace(serialNo) && string.IsNullOrWhiteSpace(psid))
                    continue;

                if (string.IsNullOrWhiteSpace(slNo))
                    slNo = (items.Count + 1).ToString();

                items.Add(new SerialPsidItem(slNo, serialNo, psid));
            }

            return items;
        }
    }
}
