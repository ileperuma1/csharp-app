using System.Data;
using System.Text;
using System.Text.RegularExpressions;
using MySqlConnector;

namespace TeaEstate;

/// <summary>One database row: column name (case-insensitive) -> value, with typed getters.</summary>
public sealed class Row : Dictionary<string, object?>
{
    public Row() : base(StringComparer.OrdinalIgnoreCase) { }

    public string? Str(string key) =>
        TryGetValue(key, out var v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null;

    public double? Dbl(string key) =>
        TryGetValue(key, out var v) && v != null ? Convert.ToDouble(v, CultureInfo.InvariantCulture) : null;

    public long Int(string key) =>
        TryGetValue(key, out var v) && v != null ? Convert.ToInt64(v, CultureInfo.InvariantCulture) : 0;
}

/// <summary>MySQL layer shared by every PC. The rest of the program still writes SQLite-style SQL with ? parameters;
/// <see cref="Translate"/> converts the few differences (INSERT OR REPLACE, reserved words).</summary>
public static class Db
{
    private static MySqlConnection? _con;
    private static MySqlTransaction? _tx;
    private static ConnectionSettings _cfg = new();
    private static long _lastVer = -1, _localWrites;
    private static readonly Regex Reserved = new(@"(?<![\w`'])(key|condition)(?![\w`'])", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>All data tables, parents before children (used by backup / restore).</summary>
    public static readonly string[] Tables =
    {
        "settings", "employees", "payroll_inputs", "attendance", "work_categories", "work_distribution", "factory_weights",
        "weekly_advance", "festival_advance", "loans", "ledger_categories", "ledger_entries", "coconut_pickings",
        "coconut_trees", "coconut_harvest", "crops", "crop_harvests", "valuable_trees", "import_log",
    };

    /// <summary>Raised after this PC saved something (the window shows "Saved hh:mm:ss").</summary>
    public static event Action? Wrote;

    public static string ClientName => Environment.MachineName;
    public static string Description => $"{_cfg.Server}:{_cfg.Port}  /  database '{_cfg.Database}'";
    public static MySqlConnection Con => _con ?? throw new InvalidOperationException("Database is not open.");

    // ------------------------------------------------------------------ connect
    private static string SafeName(string name) => Regex.Replace(name ?? "", "[^A-Za-z0-9_]", "");

    private static string ConnectionString(ConnectionSettings c, bool withDatabase)
    {
        var b = new MySqlConnectionStringBuilder
        {
            Server = c.Server, Port = (uint)c.Port, UserID = c.User, Password = c.Password, CharacterSet = "utf8mb4",
            AllowPublicKeyRetrieval = true, ConnectionTimeout = 8, DefaultCommandTimeout = 60,
        };
        if (withDatabase) b.Database = SafeName(c.Database);
        return b.ConnectionString;
    }

    /// <summary>Try the connection (creating the database if the user may). Returns null when fine, otherwise the problem in words.</summary>
    public static string? Test(ConnectionSettings c)
    {
        try
        {
            using (var con = new MySqlConnection(ConnectionString(c, false)))
            {
                con.Open();
                try
                {
                    using var cmd = con.CreateCommand();
                    cmd.CommandText = $"CREATE DATABASE IF NOT EXISTS `{SafeName(c.Database)}` CHARACTER SET utf8mb4";
                    cmd.ExecuteNonQuery();
                }
                catch (MySqlException) { /* no right to create it - fine if it already exists */ }
            }
            using var con2 = new MySqlConnection(ConnectionString(c, true));
            con2.Open();
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }

    public static void Initialize(ConnectionSettings cfg)
    {
        var problem = Test(cfg);
        if (problem != null) throw new InvalidOperationException(problem);
        try { _con?.Dispose(); } catch { /* switching database */ }
        _tx = null;
        _lastVer = -1;
        _localWrites = 0;
        _cfg = cfg;
        _con = new MySqlConnection(ConnectionString(cfg, true));
        _con.Open();
        foreach (var ddl in Ddl) ExecRaw(ddl);
        EnsureDefaults();
    }

    private static void Reconnect()
    {
        try { _con?.Dispose(); } catch { /* already gone */ }
        _con = new MySqlConnection(ConnectionString(_cfg, true));
        _con.Open();
    }

    private static bool Alive()
    {
        try { return _con != null && _con.State == ConnectionState.Open && _con.Ping(); } catch { return false; }
    }

    /// <summary>Run a statement; if the server connection was dropped (idle timeout, server restarted) reconnect once and retry.</summary>
    private static T Run<T>(Func<T> action)
    {
        try { return action(); }
        catch (Exception ex) when (_tx == null && (ex is MySqlException || ex is IOException || ex is InvalidOperationException) && !Alive())
        {
            Reconnect();
            return action();
        }
    }

    public static void EnsureDefaults()
    {
        foreach (var kv in DefaultSettings)
            ExecQuiet("INSERT OR IGNORE INTO settings(key, value) VALUES (?, ?)", kv.Key, kv.Value);
        int i = 1;
        foreach (var (code, name, builtin) in DefaultWorkCategories)
            ExecQuiet("INSERT OR IGNORE INTO work_categories(code, name, sort_order, builtin) VALUES (?,?,?,?)", code, name, i++, builtin);
        for (int n = 1; n <= 10; n++)
            ExecQuiet("INSERT OR IGNORE INTO coconut_pickings(picking_no) VALUES (?)", n);
        ExecQuiet("INSERT OR IGNORE INTO app_version(id, ver) VALUES (1, 0)");

        // the owner's personal-cost categories are added once (never re-added after the user deletes some)
        if (Convert.ToInt64(Scalar("SELECT COUNT(*) FROM settings WHERE key='owner_defaults'") ?? 0L) == 0)
        {
            if (Convert.ToInt64(Scalar("SELECT COUNT(*) FROM ledger_categories WHERE kind='Owner'") ?? 0L) == 0)
            {
                int k = 100;
                foreach (var name in Calc.DefaultOwnerCategories)
                    ExecQuiet("INSERT INTO ledger_categories(name, kind, sort_order) VALUES (?,?,?)", name, "Owner", k++);
            }
            ExecQuiet("INSERT OR IGNORE INTO settings(key, value) VALUES ('owner_defaults', '1')");
        }
    }

    // ------------------------------------------------------------------ SQL helpers
    /// <summary>SQLite-style SQL -> MySQL.</summary>
    public static string Translate(string sql) =>
        Reserved.Replace(sql.Replace("INSERT OR REPLACE INTO", "REPLACE INTO").Replace("INSERT OR IGNORE INTO", "INSERT IGNORE INTO"), "`$1`");

    private static MySqlCommand Make(string sql, object?[] args, bool translate = true)
    {
        var cmd = Con.CreateCommand();
        cmd.Transaction = _tx;
        if (translate) sql = Translate(sql);
        var sb = new StringBuilder();
        int i = 0;
        foreach (char ch in sql)
        {
            if (ch == '?')
            {
                var name = "@p" + i;
                sb.Append(name);
                cmd.Parameters.AddWithValue(name, args[i] ?? DBNull.Value);
                i++;
            }
            else sb.Append(ch);
        }
        cmd.CommandText = sb.ToString();
        return cmd;
    }

    private static void ExecRaw(string sql) => Run(() =>
    {
        using var cmd = Make(sql, Array.Empty<object?>(), translate: false);
        return cmd.ExecuteNonQuery();
    });

    /// <summary>Run a SELECT. Use ? for parameters.</summary>
    public static List<Row> Query(string sql, params object?[] args) => Run(() =>
    {
        using var cmd = Make(sql, args);
        using var rd = cmd.ExecuteReader();
        var list = new List<Row>();
        while (rd.Read())
        {
            var r = new Row();
            for (int i = 0; i < rd.FieldCount; i++) r[rd.GetName(i)] = rd.IsDBNull(i) ? null : rd.GetValue(i);
            list.Add(r);
        }
        return list;
    });

    public static Row? One(string sql, params object?[] args) => Query(sql, args).FirstOrDefault();

    public static object? Scalar(string sql, params object?[] args) => Run(() =>
    {
        using var cmd = Make(sql, args);
        var v = cmd.ExecuteScalar();
        return v is DBNull ? null : v;
    });

    /// <summary>A write that other PCs are told about (they refresh their screens).</summary>
    public static int Exec(string sql, params object?[] args)
    {
        int n = ExecQuiet(sql, args);
        if (_tx == null) Bump();
        return n;
    }

    /// <summary>A write that does not signal the other PCs.</summary>
    public static int ExecQuiet(string sql, params object?[] args) => Run(() =>
    {
        using var cmd = Make(sql, args);
        return cmd.ExecuteNonQuery();
    });

    /// <summary>Several writes as one transaction (all or nothing).</summary>
    public static void InTx(Action work)
    {
        if (_tx != null) { work(); return; }
        _tx = Con.BeginTransaction();
        try { work(); _tx.Commit(); }
        catch { _tx.Rollback(); throw; }
        finally { _tx.Dispose(); _tx = null; }
        Bump();
    }

    public static List<string> Columns(string table) =>
        Query("SELECT COLUMN_NAME AS c FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = ? ORDER BY ORDINAL_POSITION", table)
            .Select(r => r.Str("c") ?? "").ToList();

    // ------------------------------------------------------------------ multi-PC change tracking
    private static void Bump()
    {
        ExecQuiet("UPDATE app_version SET ver = ver + 1 WHERE id=1");
        _localWrites++;
        Wrote?.Invoke();
    }

    /// <summary>True when another PC has saved something since the last call.</summary>
    public static bool PollChanged()
    {
        long v = Convert.ToInt64(Scalar("SELECT ver FROM app_version WHERE id=1") ?? 0L);
        if (_lastVer < 0) { _lastVer = v; _localWrites = 0; return false; }
        long delta = v - _lastVer, mine = _localWrites;
        _lastVer = v;
        _localWrites = 0;
        return delta > mine;
    }

    /// <summary>Latest month that holds any data (the page the app opens on).</summary>
    public static (int Year, int Month) DefaultPeriod()
    {
        var v = Scalar(@"SELECT MAX(ym) FROM (
            SELECT MAX(year*100+month) ym FROM attendance UNION ALL
            SELECT MAX(year*100+month) FROM factory_weights UNION ALL
            SELECT MAX(year*100+month) FROM payroll_inputs UNION ALL
            SELECT MAX(year*100+month) FROM festival_advance UNION ALL
            SELECT MAX(year*100+month) FROM loans) t");
        if (v != null)
        {
            long best = Convert.ToInt64(v);
            return ((int)(best / 100), (int)(best % 100));
        }
        var d = DateTime.Today;
        return (d.Year, d.Month);
    }

    private static readonly (string, string, int)[] DefaultWorkCategories =
    {
        ("PL", "Plucking", 1), ("WD", "Weeding", 0), ("PR", "Pruning", 0), ("MN", "Manuring", 0),
        ("CS", "Chemical Spraying", 0), ("MS", "Manure Spraying", 0), ("LP", "Lopping", 0),
        ("LV", "Tea Field Leveling", 0),
    };

    private static readonly Dictionary<string, string> DefaultSettings = new()
    {
        ["estate_name"] = "Tea Estate",
        ["epf_employee_rate"] = "0.08",
        ["epf_employer_rate"] = "0.12",
        ["etf_rate"] = "0.03",
        ["over_kg_limit"] = "30",
        ["over_kg_rate"] = "40",
        ["installments"] = "10",
    };

    private const string Eng = " ENGINE=InnoDB DEFAULT CHARSET=utf8mb4";

    private static readonly string[] Ddl =
    {
        "CREATE TABLE IF NOT EXISTS settings (`key` VARCHAR(64) NOT NULL PRIMARY KEY, `value` TEXT)" + Eng,

        "CREATE TABLE IF NOT EXISTS employees (id INT AUTO_INCREMENT PRIMARY KEY, index_no VARCHAR(32), epf_no VARCHAR(32), " +
        "name VARCHAR(190) NOT NULL, wage_per_day DOUBLE, attendance_allowance DOUBLE, epf_etf VARCHAR(2) DEFAULT 'N', sort_order INT DEFAULT 0)" + Eng,

        "CREATE TABLE IF NOT EXISTS payroll_inputs (year INT NOT NULL, month INT NOT NULL, employee_id INT NOT NULL, wage_per_day DOUBLE, " +
        "attendance_allowance DOUBLE, epf_etf VARCHAR(2), fixed_salary DOUBLE, PRIMARY KEY (year, month, employee_id), " +
        "FOREIGN KEY (employee_id) REFERENCES employees(id) ON DELETE CASCADE)" + Eng,

        "CREATE TABLE IF NOT EXISTS attendance (year INT NOT NULL, month INT NOT NULL, employee_id INT NOT NULL, day INT NOT NULL, " +
        "plucking_day DOUBLE, plucking_kgs DOUBLE, field_work DOUBLE, other_work DOUBLE, PRIMARY KEY (year, month, employee_id, day), " +
        "FOREIGN KEY (employee_id) REFERENCES employees(id) ON DELETE CASCADE)" + Eng,

        "CREATE TABLE IF NOT EXISTS work_categories (id INT AUTO_INCREMENT PRIMARY KEY, code VARCHAR(16) NOT NULL UNIQUE, " +
        "name VARCHAR(190) NOT NULL, sort_order INT NOT NULL DEFAULT 0, builtin INT NOT NULL DEFAULT 0)" + Eng,

        "CREATE TABLE IF NOT EXISTS work_distribution (year INT NOT NULL, month INT NOT NULL, employee_id INT NOT NULL, day INT NOT NULL, " +
        "codes VARCHAR(190) NOT NULL, PRIMARY KEY (year, month, employee_id, day), " +
        "FOREIGN KEY (employee_id) REFERENCES employees(id) ON DELETE CASCADE)" + Eng,

        "CREATE TABLE IF NOT EXISTS factory_weights (year INT NOT NULL, month INT NOT NULL, day INT NOT NULL, weight_kg DOUBLE, remarks TEXT, " +
        "PRIMARY KEY (year, month, day))" + Eng,

        "CREATE TABLE IF NOT EXISTS weekly_advance (year INT NOT NULL, month INT NOT NULL, employee_id INT NOT NULL, week_no INT NOT NULL, " +
        "manual_amount DOUBLE, PRIMARY KEY (year, month, employee_id, week_no), " +
        "FOREIGN KEY (employee_id) REFERENCES employees(id) ON DELETE CASCADE)" + Eng,

        "CREATE TABLE IF NOT EXISTS festival_advance (year INT NOT NULL, month INT NOT NULL, employee_id INT NOT NULL, prev_balance DOUBLE, " +
        "prev_installment DOUBLE, granted DOUBLE, manual_deduction DOUBLE, PRIMARY KEY (year, month, employee_id), " +
        "FOREIGN KEY (employee_id) REFERENCES employees(id) ON DELETE CASCADE)" + Eng,

        "CREATE TABLE IF NOT EXISTS loans (year INT NOT NULL, month INT NOT NULL, employee_id INT NOT NULL, prev_balance DOUBLE, " +
        "prev_installment DOUBLE, granted DOUBLE, manual_deduction DOUBLE, PRIMARY KEY (year, month, employee_id), " +
        "FOREIGN KEY (employee_id) REFERENCES employees(id) ON DELETE CASCADE)" + Eng,

        "CREATE TABLE IF NOT EXISTS ledger_categories (id INT AUTO_INCREMENT PRIMARY KEY, name VARCHAR(190) NOT NULL, " +
        "kind VARCHAR(8) NOT NULL, sort_order INT DEFAULT 0)" + Eng,

        "CREATE TABLE IF NOT EXISTS ledger_entries (id INT AUTO_INCREMENT PRIMARY KEY, entry_date VARCHAR(10), category VARCHAR(190), " +
        "description TEXT, amount DOUBLE, INDEX ix_entry_date (entry_date))" + Eng,

        "CREATE TABLE IF NOT EXISTS coconut_pickings (picking_no INT NOT NULL PRIMARY KEY, picking_date VARCHAR(10), price_per_nut DOUBLE, " +
        "charge_per_tree DOUBLE, picker VARCHAR(190))" + Eng,

        "CREATE TABLE IF NOT EXISTS coconut_trees (tree_no INT NOT NULL PRIMARY KEY, manual_charge DOUBLE, remarks TEXT)" + Eng,

        "CREATE TABLE IF NOT EXISTS coconut_harvest (tree_no INT NOT NULL, picking_no INT NOT NULL, nuts DOUBLE, " +
        "PRIMARY KEY (tree_no, picking_no), FOREIGN KEY (tree_no) REFERENCES coconut_trees(tree_no) ON DELETE CASCADE)" + Eng,

        "CREATE TABLE IF NOT EXISTS crops (id INT AUTO_INCREMENT PRIMARY KEY, name VARCHAR(190) NOT NULL, trees DOUBLE, unit VARCHAR(40), " +
        "sort_order INT DEFAULT 0)" + Eng,

        "CREATE TABLE IF NOT EXISTS crop_harvests (id INT AUTO_INCREMENT PRIMARY KEY, crop_id INT NOT NULL, harvest_date VARCHAR(10), " +
        "quantity DOUBLE, price DOUBLE, remarks TEXT, FOREIGN KEY (crop_id) REFERENCES crops(id) ON DELETE CASCADE)" + Eng,

        "CREATE TABLE IF NOT EXISTS valuable_trees (id INT AUTO_INCREMENT PRIMARY KEY, species VARCHAR(64), variety VARCHAR(190), " +
        "location VARCHAR(190), trees DOUBLE, height_ft DOUBLE, `condition` VARCHAR(32), remarks TEXT)" + Eng,

        "CREATE TABLE IF NOT EXISTS import_log (id INT AUTO_INCREMENT PRIMARY KEY, sheet VARCHAR(100), note TEXT)" + Eng,

        "CREATE TABLE IF NOT EXISTS app_version (id INT NOT NULL PRIMARY KEY, ver BIGINT NOT NULL DEFAULT 0)" + Eng,
    };
}
