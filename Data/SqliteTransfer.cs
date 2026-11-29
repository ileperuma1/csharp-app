using Microsoft.Data.Sqlite;

namespace TeaEstate;

/// <summary>Moves all data between MySQL and a portable SQLite file: used to import the old tea_estate.db,
/// to make backups, and to restore them. The file has the same layout as the original Flask version's database.</summary>
public static class SqliteTransfer
{
    private static string Quote(string name) => "\"" + name + "\"";

    // ------------------------------------------------------------------ backup: MySQL -> .db file
    public static void ExportTo(string path)
    {
        if (File.Exists(path)) File.Delete(path);
        using var dest = new SqliteConnection($"Data Source={path}");
        dest.Open();
        using (var c = dest.CreateCommand())
        {
            c.CommandText = SqliteSchema;
            c.ExecuteNonQuery();
        }
        using var tx = dest.BeginTransaction();
        foreach (var table in Db.Tables)
        {
            foreach (var row in Db.Query($"SELECT * FROM {table}"))
            {
                var cols = row.Keys.ToList();
                var names = new List<string>();
                var marks = new List<string>();
                for (int i = 0; i < cols.Count; i++)
                {
                    names.Add(Quote(cols[i]));
                    marks.Add("@p" + i);
                }
                using var cmd = dest.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = "INSERT INTO " + Quote(table) + " (" + string.Join(",", names) + ") VALUES (" + string.Join(",", marks) + ")";
                for (int i = 0; i < cols.Count; i++) cmd.Parameters.AddWithValue("@p" + i, row[cols[i]] ?? DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }
        tx.Commit();
    }

    // ------------------------------------------------------------------ restore / first import: .db file -> MySQL
    /// <summary>Replaces ALL data in MySQL with the contents of the file. Works with the old SQLite databases too (older files
    /// that lack the newest columns are accepted).</summary>
    public static void ImportFrom(string path)
    {
        using var src = new SqliteConnection($"Data Source={path};Mode=ReadOnly");
        src.Open();
        var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var c = src.CreateCommand())
        {
            c.CommandText = "SELECT name FROM sqlite_master WHERE type='table'";
            using var rd = c.ExecuteReader();
            while (rd.Read()) present.Add(rd.GetString(0));
        }
        if (!present.Contains("employees") || !present.Contains("attendance"))
            throw new InvalidOperationException("This file is not a Tea Estate database (no employees / attendance tables).");

        try
        {
            Db.InTx(() =>
            {
                Db.ExecQuiet("SET FOREIGN_KEY_CHECKS=0");
                foreach (var t in Db.Tables.Reverse()) Db.ExecQuiet($"DELETE FROM {t}");
                foreach (var t in Db.Tables)
                {
                    if (!present.Contains(t)) continue;
                    var target = Db.Columns(t).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    using var cmd = src.CreateCommand();
                    cmd.CommandText = "SELECT * FROM " + Quote(t);
                    using var rd = cmd.ExecuteReader();
                    var idx = Enumerable.Range(0, rd.FieldCount).Where(i => target.Contains(rd.GetName(i))).ToList();
                    if (idx.Count == 0) continue;
                    string sql = $"INSERT INTO `{t}` ({string.Join(",", idx.Select(i => "`" + rd.GetName(i) + "`"))}) " +
                                 $"VALUES ({string.Join(",", idx.Select(_ => "?"))})";
                    while (rd.Read())
                        Db.ExecQuiet(sql, idx.Select(i => rd.IsDBNull(i) ? null : rd.GetValue(i)).ToArray());
                }
            });
        }
        finally
        {
            Db.ExecQuiet("SET FOREIGN_KEY_CHECKS=1");
        }
        Db.EnsureDefaults();
    }

    // The original SQLite layout (identical to the Flask version's database).
    private const string SqliteSchema = @"
CREATE TABLE settings (key TEXT PRIMARY KEY, value TEXT);
CREATE TABLE employees (id INTEGER PRIMARY KEY AUTOINCREMENT, index_no TEXT, epf_no TEXT, name TEXT NOT NULL,
    wage_per_day REAL, attendance_allowance REAL, epf_etf TEXT DEFAULT 'N', sort_order INTEGER DEFAULT 0);
CREATE TABLE payroll_inputs (year INTEGER NOT NULL, month INTEGER NOT NULL, employee_id INTEGER NOT NULL REFERENCES employees(id) ON DELETE CASCADE,
    wage_per_day REAL, attendance_allowance REAL, epf_etf TEXT, fixed_salary REAL, PRIMARY KEY (year, month, employee_id));
CREATE TABLE attendance (year INTEGER NOT NULL, month INTEGER NOT NULL, employee_id INTEGER NOT NULL REFERENCES employees(id) ON DELETE CASCADE,
    day INTEGER NOT NULL, plucking_day REAL, plucking_kgs REAL, field_work REAL, other_work REAL, PRIMARY KEY (year, month, employee_id, day));
CREATE TABLE work_categories (id INTEGER PRIMARY KEY AUTOINCREMENT, code TEXT NOT NULL UNIQUE, name TEXT NOT NULL,
    sort_order INTEGER NOT NULL DEFAULT 0, builtin INTEGER NOT NULL DEFAULT 0);
CREATE TABLE work_distribution (year INTEGER NOT NULL, month INTEGER NOT NULL, employee_id INTEGER NOT NULL REFERENCES employees(id) ON DELETE CASCADE,
    day INTEGER NOT NULL, codes TEXT NOT NULL, PRIMARY KEY (year, month, employee_id, day));
CREATE TABLE factory_weights (year INTEGER NOT NULL, month INTEGER NOT NULL, day INTEGER NOT NULL, weight_kg REAL, remarks TEXT,
    PRIMARY KEY (year, month, day));
CREATE TABLE weekly_advance (year INTEGER NOT NULL, month INTEGER NOT NULL, employee_id INTEGER NOT NULL REFERENCES employees(id) ON DELETE CASCADE,
    week_no INTEGER NOT NULL, manual_amount REAL, PRIMARY KEY (year, month, employee_id, week_no));
CREATE TABLE festival_advance (year INTEGER NOT NULL, month INTEGER NOT NULL, employee_id INTEGER NOT NULL REFERENCES employees(id) ON DELETE CASCADE,
    prev_balance REAL, prev_installment REAL, granted REAL, manual_deduction REAL, PRIMARY KEY (year, month, employee_id));
CREATE TABLE loans (year INTEGER NOT NULL, month INTEGER NOT NULL, employee_id INTEGER NOT NULL REFERENCES employees(id) ON DELETE CASCADE,
    prev_balance REAL, prev_installment REAL, granted REAL, manual_deduction REAL, PRIMARY KEY (year, month, employee_id));
CREATE TABLE ledger_categories (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL,
    kind TEXT NOT NULL CHECK (kind IN ('Income','Expense','Owner')), sort_order INTEGER DEFAULT 0);
CREATE TABLE ledger_entries (id INTEGER PRIMARY KEY AUTOINCREMENT, entry_date TEXT, category TEXT, description TEXT, amount REAL);
CREATE TABLE coconut_pickings (picking_no INTEGER PRIMARY KEY, picking_date TEXT, price_per_nut REAL, charge_per_tree REAL, picker TEXT);
CREATE TABLE coconut_trees (tree_no INTEGER PRIMARY KEY, manual_charge REAL, remarks TEXT);
CREATE TABLE coconut_harvest (tree_no INTEGER NOT NULL REFERENCES coconut_trees(tree_no) ON DELETE CASCADE,
    picking_no INTEGER NOT NULL, nuts REAL, PRIMARY KEY (tree_no, picking_no));
CREATE TABLE crops (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL, trees REAL, unit TEXT, sort_order INTEGER DEFAULT 0);
CREATE TABLE crop_harvests (id INTEGER PRIMARY KEY AUTOINCREMENT, crop_id INTEGER NOT NULL REFERENCES crops(id) ON DELETE CASCADE,
    harvest_date TEXT, quantity REAL, price REAL, remarks TEXT);
CREATE TABLE valuable_trees (id INTEGER PRIMARY KEY AUTOINCREMENT, species TEXT, variety TEXT, location TEXT,
    trees REAL, height_ft REAL, condition TEXT, remarks TEXT);
CREATE TABLE import_log (id INTEGER PRIMARY KEY AUTOINCREMENT, sheet TEXT, note TEXT);
";
}
