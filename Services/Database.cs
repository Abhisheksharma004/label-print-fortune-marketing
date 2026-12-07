using Microsoft.Data.Sqlite;
using System;
using System.Data;
using System.IO;
using System.Collections.Generic;
using LabelPrinterApp.Models;

namespace LabelPrinterApp.Services
{
    public static class Database
    {
        private static readonly string DbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.db");
        private static readonly string ConnectionString = $"Data Source={DbPath.Replace("\\\\", "/")}";

        public static void Initialize()
        {
            var firstTime = !File.Exists(DbPath);
            if (firstTime) using (File.Create(DbPath)) { }

            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();

            var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS users (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    username TEXT UNIQUE NOT NULL,
                    password TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS designs (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    name TEXT NOT NULL,
                    prn_content TEXT NOT NULL,
                    width_inches REAL DEFAULT 4,
                    height_inches REAL DEFAULT 6,
                    dpmm INTEGER DEFAULT 8,
                    preview_path TEXT,
                    created_at TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS print_logs (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    design_id INTEGER NOT NULL,
                    serial_number INTEGER NOT NULL,
                    printed_at TEXT NOT NULL,
                    is_reprint INTEGER DEFAULT 0,
                    custom_text TEXT,
                    custom_text2 TEXT,
                    master_item_id INTEGER,
                    FOREIGN KEY (design_id) REFERENCES designs(id)
                );
                CREATE TABLE IF NOT EXISTS master_items (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    model_name TEXT NOT NULL,
                    type TEXT,
                    make_country TEXT,
                    website TEXT,
                    company TEXT,
                    pn TEXT,
                    fw TEXT,
                    rated TEXT,
                    warranty TEXT,
                    created_at TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS master_serials (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    master_item_id INTEGER NOT NULL,
                    serial_no TEXT NOT NULL,
                    psid TEXT,
                    is_printed INTEGER DEFAULT 0,
                    created_at TEXT NOT NULL,
                    FOREIGN KEY (master_item_id) REFERENCES master_items(id) ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS idx_master_serials_unique ON master_serials(master_item_id, serial_no);
            ";
            cmd.ExecuteNonQuery();

            EnsureMasterItemsSchema(conn);

            // Update existing databases to add is_reprint column if it doesn't exist
            try
            {
                var updateCmd = conn.CreateCommand();
                updateCmd.CommandText = "ALTER TABLE print_logs ADD COLUMN is_reprint INTEGER DEFAULT 0;";
                updateCmd.ExecuteNonQuery();
            }
            catch (SqliteException)
            {
                // Column already exists, ignore the error
            }

            // Add custom text columns if they don't exist (for database upgrades)
            try
            {
                var alterCmd = conn.CreateCommand();
                alterCmd.CommandText = "ALTER TABLE print_logs ADD COLUMN custom_text TEXT;";
                alterCmd.ExecuteNonQuery();
            }
            catch (SqliteException)
            {
                // Column already exists, ignore the error
            }

            try
            {
                var alterCmd2 = conn.CreateCommand();
                alterCmd2.CommandText = "ALTER TABLE print_logs ADD COLUMN custom_text2 TEXT;";
                alterCmd2.ExecuteNonQuery();
            }
            catch (SqliteException)
            {
                // Column already exists, ignore the error
            }

            try
            {
                var alterCmd3 = conn.CreateCommand();
                alterCmd3.CommandText = "ALTER TABLE print_logs ADD COLUMN master_item_id INTEGER;";
                alterCmd3.ExecuteNonQuery();
            }
            catch (SqliteException)
            {
                // Column already exists, ignore the error
            }

            // Ensure a recoverable admin login and print-only user login always exist.
            EnsureDefaultAdminUser(conn);
            EnsureDefaultPrintUser(conn);

            if (firstTime)
            {
                var sample = conn.CreateCommand();
                sample.CommandText = "INSERT INTO designs (name, prn_content, width_inches, height_inches, dpmm, created_at) VALUES (@n,@p,@w,@h,@d,@c);";
                sample.Parameters.AddWithValue("@n", "Sample ZPL with All Shortcut Codes");
                sample.Parameters.AddWithValue("@p", "^XA\n^FO50,50^A0N,35,35^FDSerial: {SERIAL}^FS\n^FO50,100^A0N,30,30^FD2-digit: {SERIAL1}^FS\n^FO50,150^A0N,30,30^FD3-digit: {SERIAL2}^FS\n^FO50,200^A0N,30,30^FD4-digit: {SERIAL3}^FS\n^FO50,250^A0N,25,25^FDDate: {DATE}^FS\n^FO50,300^A0N,25,25^FDTime: {TIME} Month: {CHAR_MM}^FS\n^FO50,350^A0N,25,25^FDCustom: {CUSTOM_TEXT}^FS\n^FO50,400^A0N,25,25^FDCustom2: {CUSTOM_TEXT2}^FS\n^XZ");
                sample.Parameters.AddWithValue("@w", 4.0);
                sample.Parameters.AddWithValue("@h", 6.0);
                sample.Parameters.AddWithValue("@d", 8);
                sample.Parameters.AddWithValue("@c", DateTime.UtcNow.ToString("o"));
                sample.ExecuteNonQuery();
            }
        }

        public static bool ValidateUser(string username, string password)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(1) FROM users WHERE username=@u COLLATE NOCASE AND password=@p;";
            cmd.Parameters.AddWithValue("@u", username);
            cmd.Parameters.AddWithValue("@p", password);
            var count = Convert.ToInt32(cmd.ExecuteScalar());
            return count > 0;
        }

        private static void EnsureDefaultAdminUser(SqliteConnection conn)
        {
            using var updateCmd = conn.CreateCommand();
            updateCmd.CommandText = "UPDATE users SET password='admin' WHERE LOWER(username)='admin';";
            updateCmd.ExecuteNonQuery();

            using var insertCmd = conn.CreateCommand();
            insertCmd.CommandText = @"
                INSERT INTO users (username, password)
                SELECT 'admin', 'admin'
                WHERE NOT EXISTS (
                    SELECT 1 FROM users WHERE LOWER(username)='admin'
                );";
            insertCmd.ExecuteNonQuery();
        }

        private static void EnsureDefaultPrintUser(SqliteConnection conn)
        {
            using var insertCmd = conn.CreateCommand();
            insertCmd.CommandText = @"
                INSERT INTO users (username, password)
                SELECT 'user', 'user'
                WHERE NOT EXISTS (
                    SELECT 1 FROM users WHERE LOWER(username)='user'
                );";
            insertCmd.ExecuteNonQuery();
        }

        public static List<Design> GetDesigns()
        {
            var list = new List<Design>();
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT id,name,prn_content,width_inches,height_inches,dpmm,preview_path,created_at FROM designs ORDER BY datetime(created_at) DESC;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new Design
                {
                    Id = r.GetInt32(0),
                    Name = r.GetString(1),
                    PrnContent = r.GetString(2),
                    WidthInches = r.GetDouble(3),
                    HeightInches = r.GetDouble(4),
                    Dpmm = r.GetInt32(5),
                    PreviewPath = r.IsDBNull(6) ? "" : r.GetString(6),
                    CreatedAt = DateTime.Parse(r.GetString(7))
                });
            }
            return list;
        }

        public static int SaveDesign(string name, string prn, double widthInches, double heightInches, int dpmm, int id = 0, string? previewPath = null)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            if (id == 0)
            {
                cmd.CommandText = "INSERT INTO designs (name, prn_content, width_inches, height_inches, dpmm, preview_path, created_at) VALUES (@n,@p,@w,@h,@d,@pp,@c);";
                cmd.Parameters.AddWithValue("@n", name);
                cmd.Parameters.AddWithValue("@p", prn);
                cmd.Parameters.AddWithValue("@w", widthInches);
                cmd.Parameters.AddWithValue("@h", heightInches);
                cmd.Parameters.AddWithValue("@d", dpmm);
                cmd.Parameters.AddWithValue("@pp", (object?)previewPath ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@c", DateTime.UtcNow.ToString("o"));
                cmd.ExecuteNonQuery();
                cmd.CommandText = "SELECT last_insert_rowid();";
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
            else
            {
                cmd.CommandText = "UPDATE designs SET name=@n, prn_content=@p, width_inches=@w, height_inches=@h, dpmm=@d, preview_path=@pp WHERE id=@id;";
                cmd.Parameters.AddWithValue("@n", name);
                cmd.Parameters.AddWithValue("@p", prn);
                cmd.Parameters.AddWithValue("@w", widthInches);
                cmd.Parameters.AddWithValue("@h", heightInches);
                cmd.Parameters.AddWithValue("@d", dpmm);
                cmd.Parameters.AddWithValue("@pp", (object?)previewPath ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@id", id);
                cmd.ExecuteNonQuery();
                return id;
            }
        }

        public static void SaveDesignPreviewPath(int designId, string path)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE designs SET preview_path=@p WHERE id=@id;";
            cmd.Parameters.AddWithValue("@p", path);
            cmd.Parameters.AddWithValue("@id", designId);
            cmd.ExecuteNonQuery();
        }

        public static string GetDesignPreviewPath(int designId)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT preview_path FROM designs WHERE id=@id;";
            cmd.Parameters.AddWithValue("@id", designId);
            var res = cmd.ExecuteScalar();
            return res?.ToString() ?? "";
        }

        public static string GetPrnByDesignId(int designId)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT prn_content FROM designs WHERE id=@id;";
            cmd.Parameters.AddWithValue("@id", designId);
            var res = cmd.ExecuteScalar();
            return res?.ToString() ?? "";
        }

        public static (double w, double h, int d) GetDesignSize(int designId)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT width_inches, height_inches, dpmm FROM designs WHERE id=@id;";
            cmd.Parameters.AddWithValue("@id", designId);
            using var r = cmd.ExecuteReader();
            if (r.Read()) return (r.GetDouble(0), r.GetDouble(1), r.GetInt32(2));
            return (4.0, 6.0, 8);
        }

        public static long GetLastPrintedSerial(int designId)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT MAX(serial_number) FROM print_logs WHERE design_id=@id;";
            cmd.Parameters.AddWithValue("@id", designId);
            var res = cmd.ExecuteScalar();
            if (res == DBNull.Value || res == null) return 0;
            return Convert.ToInt64(res);
        }

        public static void LogPrintedSerial(int designId, long serial, bool isReprint = false, string? customText = null, string? customText2 = null, int? masterItemId = null)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO print_logs (design_id, serial_number, printed_at, is_reprint, custom_text, custom_text2, master_item_id) VALUES (@d,@s,@t,@r,@ct1,@ct2,@mid);";
            cmd.Parameters.AddWithValue("@d", designId);
            cmd.Parameters.AddWithValue("@s", serial);
            cmd.Parameters.AddWithValue("@t", DateTime.UtcNow.ToString("o"));
            cmd.Parameters.AddWithValue("@r", isReprint ? 1 : 0);
            cmd.Parameters.AddWithValue("@ct1", (object?)customText ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@ct2", (object?)customText2 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@mid", (object?)masterItemId ?? DBNull.Value);
            cmd.ExecuteNonQuery();
        }

        public static (string? customText, string? customText2) GetCustomTextForPrintLog(int designId, long serialNumber)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT custom_text, custom_text2 FROM print_logs WHERE design_id = @d AND serial_number = @s ORDER BY printed_at DESC LIMIT 1;";
            cmd.Parameters.AddWithValue("@d", designId);
            cmd.Parameters.AddWithValue("@s", serialNumber);
            
            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                var customText = reader.IsDBNull(0) ? null : reader.GetString(0);
                var customText2 = reader.IsDBNull(1) ? null : reader.GetString(1);
                return (customText, customText2);
            }
            
            return (null, null);
        }

        private static void EnsureMasterItemsSchema(SqliteConnection conn)
        {
            var existingCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var infoCmd = conn.CreateCommand())
            {
                infoCmd.CommandText = "PRAGMA table_info(master_items);";
                using var reader = infoCmd.ExecuteReader();
                while (reader.Read())
                {
                    existingCols.Add(reader.GetString(1));
                }
            }

            if (!existingCols.Contains("model_name"))
            {
                // Recreate empty legacy table or migrate existing rows
                using var countCmd = conn.CreateCommand();
                countCmd.CommandText = "SELECT COUNT(1) FROM master_items;";
                int count = Convert.ToInt32(countCmd.ExecuteScalar());
                if (count == 0)
                {
                    using var dropCmd = conn.CreateCommand();
                    dropCmd.CommandText = @"
                        DROP TABLE IF EXISTS master_items;
                        CREATE TABLE master_items (
                            id INTEGER PRIMARY KEY AUTOINCREMENT,
                            model_name TEXT NOT NULL,
                            type TEXT,
                            make_country TEXT,
                            website TEXT,
                            company TEXT,
                            pn TEXT,
                            fw TEXT,
                            rated TEXT,
                            warranty TEXT,
                            created_at TEXT NOT NULL
                        );";
                    dropCmd.ExecuteNonQuery();
                    return;
                }
            }

            var columnsToAdd = new[]
            {
                ("model_name", "TEXT DEFAULT ''"),
                ("type", "TEXT"),
                ("make_country", "TEXT"),
                ("website", "TEXT"),
                ("company", "TEXT"),
                ("pn", "TEXT"),
                ("fw", "TEXT"),
                ("rated", "TEXT"),
                ("warranty", "TEXT")
            };
            foreach (var (colName, colDef) in columnsToAdd)
            {
                if (!existingCols.Contains(colName))
                {
                    using var alter = conn.CreateCommand();
                    alter.CommandText = $"ALTER TABLE master_items ADD COLUMN {colName} {colDef};";
                    alter.ExecuteNonQuery();
                }
            }
        }

        public static void DeleteDesign(int id)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            // Delete associated print logs first to maintain referential integrity
            cmd.CommandText = "DELETE FROM print_logs WHERE design_id = @id;";
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
            cmd.Parameters.Clear();
            cmd.CommandText = "DELETE FROM designs WHERE id = @id;";
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
        }

        public static List<MasterItem> GetMasterItems(string? search = null)
        {
            var list = new List<MasterItem>();
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            var sql = @"SELECT id,
                               COALESCE(model_name, ''),
                               COALESCE(type, ''),
                               COALESCE(make_country, ''),
                               COALESCE(website, ''),
                               COALESCE(company, ''),
                               COALESCE(pn, ''),
                               COALESCE(fw, ''),
                               COALESCE(rated, ''),
                               COALESCE(warranty, ''),
                               created_at
                        FROM master_items
                        WHERE 1=1 ";
            if (!string.IsNullOrWhiteSpace(search))
            {
                sql += @" AND (COALESCE(model_name, '') LIKE @q
                            OR COALESCE(type, '') LIKE @q
                            OR COALESCE(make_country, '') LIKE @q
                            OR COALESCE(website, '') LIKE @q
                            OR COALESCE(company, '') LIKE @q
                            OR COALESCE(pn, '') LIKE @q
                            OR COALESCE(fw, '') LIKE @q
                            OR COALESCE(rated, '') LIKE @q
                            OR COALESCE(warranty, '') LIKE @q) ";
                cmd.Parameters.AddWithValue("@q", $"%{search.Trim()}%");
            }
            sql += " ORDER BY id DESC;";
            cmd.CommandText = sql;

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new MasterItem
                {
                    Id = r.GetInt32(0),
                    ModelName = r.GetString(1),
                    Type = r.GetString(2),
                    MakeCountry = r.GetString(3),
                    Website = r.GetString(4),
                    Company = r.GetString(5),
                    Pn = r.GetString(6),
                    Firmware = r.GetString(7),
                    Rated = r.GetString(8),
                    Warranty = r.GetString(9),
                    CreatedAt = DateTime.Parse(r.GetString(10))
                });
            }
            return list;
        }

        public static int SaveMasterItem(
            string modelName,
            string type,
            string makeCountry,
            string website,
            string company,
            string pn,
            string firmware,
            string rated,
            string warranty,
            int id = 0)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            if (id == 0)
            {
                cmd.CommandText = @"INSERT INTO master_items
                    (model_name, type, make_country, website, company, pn, fw, rated, warranty, created_at)
                    VALUES (@mn,@tp,@mc,@ws,@co,@pn,@fw,@rt,@wr,@c);";
                cmd.Parameters.AddWithValue("@mn", modelName.Trim());
                cmd.Parameters.AddWithValue("@tp", type.Trim());
                cmd.Parameters.AddWithValue("@mc", makeCountry.Trim());
                cmd.Parameters.AddWithValue("@ws", website.Trim());
                cmd.Parameters.AddWithValue("@co", company.Trim());
                cmd.Parameters.AddWithValue("@pn", pn.Trim());
                cmd.Parameters.AddWithValue("@fw", firmware.Trim());
                cmd.Parameters.AddWithValue("@rt", rated.Trim());
                cmd.Parameters.AddWithValue("@wr", warranty.Trim());
                cmd.Parameters.AddWithValue("@c", DateTime.UtcNow.ToString("o"));
                cmd.ExecuteNonQuery();
                cmd.CommandText = "SELECT last_insert_rowid();";
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
            else
            {
                cmd.CommandText = @"UPDATE master_items
                    SET model_name=@mn, type=@tp, make_country=@mc, website=@ws,
                        company=@co, pn=@pn, fw=@fw, rated=@rt, warranty=@wr
                    WHERE id=@id;";
                cmd.Parameters.AddWithValue("@mn", modelName.Trim());
                cmd.Parameters.AddWithValue("@tp", type.Trim());
                cmd.Parameters.AddWithValue("@mc", makeCountry.Trim());
                cmd.Parameters.AddWithValue("@ws", website.Trim());
                cmd.Parameters.AddWithValue("@co", company.Trim());
                cmd.Parameters.AddWithValue("@pn", pn.Trim());
                cmd.Parameters.AddWithValue("@fw", firmware.Trim());
                cmd.Parameters.AddWithValue("@rt", rated.Trim());
                cmd.Parameters.AddWithValue("@wr", warranty.Trim());
                cmd.Parameters.AddWithValue("@id", id);
                cmd.ExecuteNonQuery();
                return id;
            }
        }

        public static void DeleteMasterItem(int id)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM master_serials WHERE master_item_id = @id;";
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
            cmd.Parameters.Clear();
            cmd.CommandText = "DELETE FROM master_items WHERE id = @id;";
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
        }

        public static List<MasterSerialItem> GetMasterSerials(int masterItemId, bool onlyPending = false)
        {
            var list = new List<MasterSerialItem>();
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            var sql = @"SELECT id, master_item_id, serial_no, COALESCE(psid, ''), COALESCE(is_printed, 0), created_at
                        FROM master_serials
                        WHERE master_item_id = @mid ";
            if (onlyPending)
            {
                sql += " AND COALESCE(is_printed, 0) = 0 ";
            }
            sql += " ORDER BY id ASC;";
            cmd.CommandText = sql;
            cmd.Parameters.AddWithValue("@mid", masterItemId);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new MasterSerialItem
                {
                    Id = r.GetInt32(0),
                    MasterItemId = r.GetInt32(1),
                    SerialNo = r.GetString(2),
                    Psid = r.GetString(3),
                    IsPrinted = r.GetInt32(4) == 1,
                    CreatedAt = DateTime.Parse(r.GetString(5))
                });
            }
            return list;
        }

        public static MasterSerialItem? FindMasterSerial(int masterItemId, string serialNo)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT id, master_item_id, serial_no, COALESCE(psid, ''), COALESCE(is_printed, 0), created_at
                                FROM master_serials
                                WHERE master_item_id = @mid AND LOWER(TRIM(serial_no)) = LOWER(TRIM(@sn))
                                LIMIT 1;";
            cmd.Parameters.AddWithValue("@mid", masterItemId);
            cmd.Parameters.AddWithValue("@sn", serialNo ?? string.Empty);

            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                return new MasterSerialItem
                {
                    Id = r.GetInt32(0),
                    MasterItemId = r.GetInt32(1),
                    SerialNo = r.GetString(2),
                    Psid = r.GetString(3),
                    IsPrinted = r.GetInt32(4) == 1,
                    CreatedAt = DateTime.Parse(r.GetString(5))
                };
            }
            return null;
        }

        public static bool HasAnyMasterSerials(int masterItemId)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(1) FROM master_serials WHERE master_item_id = @mid;";
            cmd.Parameters.AddWithValue("@mid", masterItemId);
            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }

        public static bool IsSerialPrintedInLogs(int designId, long serialNumber)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(1) FROM print_logs WHERE design_id = @d AND serial_number = @s;";
            cmd.Parameters.AddWithValue("@d", designId);
            cmd.Parameters.AddWithValue("@s", serialNumber);
            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }

        public static (int inserted, int skipped) SaveMasterSerials(int masterItemId, IEnumerable<SerialPsidItem> items, bool replaceExisting = false)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var tx = conn.BeginTransaction();

            if (replaceExisting)
            {
                using var delCmd = conn.CreateCommand();
                delCmd.Transaction = tx;
                delCmd.CommandText = "DELETE FROM master_serials WHERE master_item_id = @mid;";
                delCmd.Parameters.AddWithValue("@mid", masterItemId);
                delCmd.ExecuteNonQuery();
            }

            int inserted = 0;
            int skipped = 0;
            string now = DateTime.UtcNow.ToString("o");

            using var insertCmd = conn.CreateCommand();
            insertCmd.Transaction = tx;
            insertCmd.CommandText = @"INSERT OR IGNORE INTO master_serials (master_item_id, serial_no, psid, is_printed, created_at)
                                      VALUES (@mid, @sn, @psid, 0, @c);";
            var pMid = insertCmd.Parameters.Add("@mid", SqliteType.Integer);
            var pSn = insertCmd.Parameters.Add("@sn", SqliteType.Text);
            var pPsid = insertCmd.Parameters.Add("@psid", SqliteType.Text);
            var pCreated = insertCmd.Parameters.Add("@c", SqliteType.Text);

            foreach (var item in items)
            {
                var serialNo = (item.SerialNo ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(serialNo))
                    continue;

                pMid.Value = masterItemId;
                pSn.Value = serialNo;
                pPsid.Value = (item.Psid ?? string.Empty).Trim();
                pCreated.Value = now;

                int affected = insertCmd.ExecuteNonQuery();
                if (affected > 0) inserted++;
                else skipped++;
            }

            tx.Commit();
            return (inserted, skipped);
        }

        public static void ClearMasterSerials(int masterItemId)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM master_serials WHERE master_item_id = @mid;";
            cmd.Parameters.AddWithValue("@mid", masterItemId);
            cmd.ExecuteNonQuery();
        }

        public static void MarkMasterSerialPrinted(int masterSerialId)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE master_serials SET is_printed = 1 WHERE id = @id;";
            cmd.Parameters.AddWithValue("@id", masterSerialId);
            cmd.ExecuteNonQuery();
        }

        public static DataTable GetPrintLogs(string? designFilter = null, string? serialFilter = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            var sql = @"SELECT l.id as LogId, d.name as DesignName, COALESCE(m.model_name, '') as ModelName,
                        l.serial_number as Serial,
                        COALESCE(l.custom_text, '') as CustomText, COALESCE(l.custom_text2, '') as CustomText2,
                        l.printed_at as PrintedAt, CASE WHEN l.is_reprint = 1 THEN 'Reprint' ELSE 'Original' END as PrintType,
                        d.id as DesignId, l.master_item_id as MasterItemId
                        FROM print_logs l
                        JOIN designs d ON l.design_id = d.id
                        LEFT JOIN master_items m ON l.master_item_id = m.id
                        WHERE 1=1 ";
            using var cmd = conn.CreateCommand();
            if (!string.IsNullOrWhiteSpace(designFilter))
            {
                sql += " AND (d.name LIKE @df OR COALESCE(m.model_name, '') LIKE @df) ";
                cmd.Parameters.AddWithValue("@df", $"%{designFilter.Trim()}%");
            }
            if (!string.IsNullOrWhiteSpace(serialFilter))
            {
                sql += " AND CAST(l.serial_number AS TEXT) LIKE @sf ";
                cmd.Parameters.AddWithValue("@sf", $"%{serialFilter.Trim()}%");
            }
            if (fromDate.HasValue)
            {
                var utcStart = DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Local).ToUniversalTime();
                sql += " AND datetime(l.printed_at) >= datetime(@from) ";
                cmd.Parameters.AddWithValue("@from", utcStart.ToString("yyyy-MM-dd HH:mm:ss"));
            }
            if (toDate.HasValue)
            {
                var utcEnd = DateTime.SpecifyKind(toDate.Value.Date.AddDays(1).AddSeconds(-1), DateTimeKind.Local).ToUniversalTime();
                sql += " AND datetime(l.printed_at) <= datetime(@to) ";
                cmd.Parameters.AddWithValue("@to", utcEnd.ToString("yyyy-MM-dd HH:mm:ss"));
            }
            sql += " ORDER BY datetime(l.printed_at) DESC, l.id DESC;";
            cmd.CommandText = sql;
            var dt = new DataTable();
            dt.Columns.Add("LogId", typeof(long));
            dt.Columns.Add("DesignName", typeof(string));
            dt.Columns.Add("ModelName", typeof(string));
            dt.Columns.Add("Serial", typeof(long));
            dt.Columns.Add("CustomText", typeof(string));
            dt.Columns.Add("CustomText2", typeof(string));
            dt.Columns.Add("PrintedAt", typeof(string));
            dt.Columns.Add("PrintType", typeof(string));
            dt.Columns.Add("DesignId", typeof(int));
            dt.Columns.Add("MasterItemId", typeof(int));

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                dt.Rows.Add(
                    reader.GetInt64(0),
                    reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                    reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                    reader.GetInt64(3),
                    reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                    reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                    reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                    reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
                    reader.GetInt32(8),
                    reader.IsDBNull(9) ? DBNull.Value : reader.GetInt32(9)
                );
            }
            return dt;
        }

        public static DataTable GetImportedSerialReport(int? masterItemId = null, string? searchText = null, string? statusFilter = null)
        {
            using var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            var sql = @"SELECT ms.id as Id,
                               m.model_name as ModelName,
                               COALESCE(m.pn, '') as PN,
                               COALESCE(m.company, '') as Company,
                               ms.serial_no as SerialNo,
                               COALESCE(ms.psid, '') as PSID,
                               CASE WHEN ms.is_printed = 1 THEN 'Printed' ELSE 'Pending' END as Status,
                               ms.created_at as ImportedAt
                        FROM master_serials ms
                        JOIN master_items m ON ms.master_item_id = m.id
                        WHERE 1=1 ";
            using var cmd = conn.CreateCommand();
            if (masterItemId.HasValue)
            {
                sql += " AND ms.master_item_id = @mid ";
                cmd.Parameters.AddWithValue("@mid", masterItemId.Value);
            }
            if (!string.IsNullOrWhiteSpace(searchText))
            {
                sql += @" AND (ms.serial_no LIKE @q
                            OR COALESCE(ms.psid, '') LIKE @q
                            OR m.model_name LIKE @q
                            OR COALESCE(m.pn, '') LIKE @q
                            OR COALESCE(m.company, '') LIKE @q) ";
                cmd.Parameters.AddWithValue("@q", $"%{searchText.Trim()}%");
            }
            if (string.Equals(statusFilter, "Printed", StringComparison.OrdinalIgnoreCase))
            {
                sql += " AND COALESCE(ms.is_printed, 0) = 1 ";
            }
            else if (string.Equals(statusFilter, "Pending", StringComparison.OrdinalIgnoreCase))
            {
                sql += " AND COALESCE(ms.is_printed, 0) = 0 ";
            }

            sql += " ORDER BY m.model_name ASC, ms.id ASC;";
            cmd.CommandText = sql;
            var dt = new DataTable();
            dt.Columns.Add("Id", typeof(long));
            dt.Columns.Add("ModelName", typeof(string));
            dt.Columns.Add("PN", typeof(string));
            dt.Columns.Add("Company", typeof(string));
            dt.Columns.Add("SerialNo", typeof(string));
            dt.Columns.Add("PSID", typeof(string));
            dt.Columns.Add("Status", typeof(string));
            dt.Columns.Add("ImportedAt", typeof(string));

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                dt.Rows.Add(
                    reader.GetInt64(0),
                    reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                    reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                    reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                    reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                    reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                    reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                    reader.IsDBNull(7) ? string.Empty : reader.GetString(7)
                );
            }
            return dt;
        }
    }
}
