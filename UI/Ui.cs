using System.Diagnostics;
using System.Reflection;

namespace TeaEstate;

/// <summary>Current month shown by every page, plus change notifications.</summary>
public static class AppState
{
    public static int Year, Month;
    public static event Action? PeriodChanged;
    public static event Action? SettingsChanged;
    public static event Action<string>? NavigateRequested;

    public static void SetPeriod(int y, int m)
    {
        if (y == Year && m == Month) return;
        Year = y; Month = m;
        PeriodChanged?.Invoke();
    }
    public static void ShiftMonth(int delta)
    {
        var d = new DateTime(Year, Month, 1).AddMonths(delta);
        SetPeriod(d.Year, d.Month);
    }
    public static void GoToday() => SetPeriod(DateTime.Today.Year, DateTime.Today.Month);
    /// <summary>Ask the main window to open a page by its menu name (e.g. "Payroll").</summary>
    public static void NavigateTo(string page) => NavigateRequested?.Invoke(page);
    public static void RaiseSettingsChanged() => SettingsChanged?.Invoke();
}

public static class Ui
{
    /// <summary>Windows display scaling of this PC (1.0 = 100%, 1.25 = 125%, 1.5 = 150% ...). Text grows with it, so every fixed size is multiplied by it.</summary>
    public static readonly float K = ComputeScale();

    private static float ComputeScale()
    {
        try
        {
            using var g = Graphics.FromHwnd(IntPtr.Zero);
            return Math.Max(1f, g.DpiX / 96f);
        }
        catch { return 1f; }
    }

    /// <summary>A size designed at 100% scaling -> pixels on this screen.</summary>
    public static int S(double px) => (int)Math.Round(px * K);

    public static readonly Color Green = Color.FromArgb(0x2f, 0x7d, 0x4f);
    public static readonly Color GreenDark = Color.FromArgb(0x1f, 0x5a, 0x37);
    public static readonly Color InputBack = Color.FromArgb(0xff, 0xfb, 0xe0);
    public static readonly Color InputFore = Color.FromArgb(0x0b, 0x2b, 0xd6);
    public static readonly Color Red = Color.FromArgb(0xc0, 0x39, 0x2b);
    public static readonly Color OverRed = Color.FromArgb(0xf7, 0xc6, 0xc0);
    public static readonly Color TotalBack = Color.FromArgb(0xe3, 0xf0, 0xe6);
    public static readonly Color Muted = Color.FromArgb(0x7a, 0x84, 0x7c);
    /// <summary>Translucent white laid behind headings / hints so they stay readable on top of the photo.</summary>
    public static readonly Color Backing = Color.FromArgb(226, 255, 255, 255);
    public static readonly Font BaseFont = new("Segoe UI", 10f);
    public static readonly Font BoldFont = new("Segoe UI", 10f, FontStyle.Bold);
    public static readonly Font SmallFont = new("Segoe UI", 8.5f);

    // ------------------------------------------------------------------ parsing / formatting
    /// <summary>Text -> number; blank or invalid -> null.</summary>
    public static double? Parse(string? s)
    {
        s = s?.Trim().Replace(",", "");
        if (string.IsNullOrEmpty(s)) return null;
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
    }

    /// <summary>True when the text is blank or a valid number (>= 0 unless allowNegative). value is null for blank.</summary>
    public static bool TryNum(string? s, out double? value, bool allowNegative = false)
    {
        value = null;
        s = s?.Trim();
        if (string.IsNullOrEmpty(s)) return true;
        value = Parse(s);
        if (value == null || (!allowNegative && value < 0))
        {
            value = null;
            return false;
        }
        return true;
    }

    public static string? Text(string? s)
    {
        s = s?.Trim();
        return string.IsNullOrEmpty(s) ? null : s;
    }

    /// <summary>Text -> ISO date (yyyy-MM-dd). Blank gives null with bad=false; unreadable gives null with bad=true.</summary>
    public static string? Date(string? s, out bool bad)
    {
        bad = false;
        s = s?.Trim();
        if (string.IsNullOrEmpty(s)) return null;
        string[] formats = { "yyyy-MM-dd", "yyyy-M-d", "yyyy/MM/dd", "d/M/yyyy", "dd/MM/yyyy", "d.M.yyyy" };
        if (DateTime.TryParseExact(s, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return Calc.Iso(d);
        bad = true;
        return null;
    }

    public static string Fmt(double? v, int dec = 2) => v == null ? "" : v.Value.ToString("N" + dec, CultureInfo.InvariantCulture);

    /// <summary>Days / kg / counts without useless trailing zeros.</summary>
    public static string Num(double? v)
    {
        if (v == null) return "";
        double x = v.Value;
        if (Math.Abs(x - Math.Round(x)) < 1e-9) return ((long)Math.Round(x)).ToString("N0", CultureInfo.InvariantCulture);
        return x.ToString("#,##0.###", CultureInfo.InvariantCulture);
    }

    /// <summary>Value for an input cell (no thousands separators).</summary>
    public static string Raw(double? v) => v == null ? "" : v.Value.ToString("R", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------------ message boxes
    public static void Info(string msg) => MessageBox.Show(msg, "Tea Estate", MessageBoxButtons.OK, MessageBoxIcon.Information);
    public static void Warn(string msg) => MessageBox.Show(msg, "Tea Estate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    public static bool Confirm(string msg) =>
        MessageBox.Show(msg, "Tea Estate", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    public static void OpenFile(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { /* no default app */ }
    }

    // ------------------------------------------------------------------ controls
    /// <summary>Rounded action button: filled green, or (alt) white with a green outline.</summary>
    public static PillButton Btn(string text, Action onClick, bool alt = false)
    {
        var b = new PillButton(text) { Height = S(30), Margin = new Padding(0, 0, 8, 4) };
        if (alt)
        {
            b.Fill = Color.White; b.FillHover = Color.FromArgb(0xe9, 0xf4, 0xec); b.TextColor = GreenDark; b.Outline = Green;
        }
        else
        {
            b.Fill = Green; b.FillHover = Color.FromArgb(0x3a, 0x92, 0x60); b.TextColor = Color.White;
        }
        b.Click += (_, _) => onClick();
        return b;
    }

    public static Label Lbl(string text, bool bold = false, Color? color = null) => new()
    {
        Text = text, AutoSize = true, Font = bold ? BoldFont : BaseFont, ForeColor = color ?? Color.Black,
        Margin = new Padding(0, 6, 8, 0), BackColor = Color.Transparent,
    };

    public static TextBox Box(int width, string text = "") => new()
    {
        Width = S(width), Text = text, Font = BaseFont, BackColor = InputBack, ForeColor = InputFore, Margin = new Padding(0, 3, 8, 4),
    };

    // ------------------------------------------------------------------ grids
    public static DataGridView NewGrid()
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            RowHeadersVisible = false, BackgroundColor = Color.White, BorderStyle = BorderStyle.None,
            GridColor = Color.FromArgb(0xb4, 0xc3, 0xb7), EnableHeadersVisualStyles = false,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            SelectionMode = DataGridViewSelectionMode.CellSelect, MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None, Font = BaseFont,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
        };
        g.RowTemplate.Height = S(28);
        g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Green, ForeColor = Color.White, Font = BoldFont, SelectionBackColor = Green, SelectionForeColor = Color.White,
            Alignment = DataGridViewContentAlignment.MiddleCenter, WrapMode = DataGridViewTriState.True,
            Padding = new Padding(S(2), S(7), S(2), S(7)),
        };
        g.DataError += (_, e) => e.ThrowException = false;
        g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0xb7, 0xdd, 0xc4);
        g.DefaultCellStyle.SelectionForeColor = Color.Black;
        // smooth scrolling on big grids
        typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(g, true);
        return g;
    }

    public static DataGridViewTextBoxColumn Col(DataGridView g, string name, string header, int width,
        bool input = false, bool right = true, bool bold = false, int divider = 0)
    {
        var c = new DataGridViewTextBoxColumn
        {
            Name = name, HeaderText = header, Width = S(width), ReadOnly = !input,
            SortMode = DataGridViewColumnSortMode.NotSortable, DividerWidth = divider,
        };
        c.DefaultCellStyle.Alignment = right ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
        if (input) { c.DefaultCellStyle.BackColor = InputBack; c.DefaultCellStyle.ForeColor = InputFore; }
        if (bold) c.DefaultCellStyle.Font = BoldFont;
        g.Columns.Add(c);
        return c;
    }

    public static DataGridViewCheckBoxColumn CheckCol(DataGridView g, string name, string header, int width, bool input = true)
    {
        var c = new DataGridViewCheckBoxColumn
        {
            Name = name, HeaderText = header, Width = S(width), ReadOnly = !input, SortMode = DataGridViewColumnSortMode.NotSortable,
        };
        g.Columns.Add(c);
        return c;
    }

    /// <summary>Thick separator line between every column (as requested for the sheets other than Attendance).</summary>
    public static void ThickDividers(DataGridView g)
    {
        foreach (DataGridViewColumn c in g.Columns) if (c.DividerWidth == 0) c.DividerWidth = 2;
    }

    /// <summary>Make the grid have exactly n rows (keeps existing rows, so the cursor and scroll position stay put).</summary>
    public static void EnsureRows(DataGridView g, int n)
    {
        if (g.Rows.Count == n) return;
        g.Rows.Clear();
        if (n > 0) g.Rows.Add(n);
    }

    public static void StyleTotal(DataGridViewRow r)
    {
        r.ReadOnly = true;
        r.DefaultCellStyle.BackColor = TotalBack;
        r.DefaultCellStyle.ForeColor = Color.Black;
        r.DefaultCellStyle.Font = BoldFont;
    }

    public static void Set(DataGridViewRow r, string col, object? value) => r.Cells[col].Value = value;
    public static string Cell(DataGridView g, int row, string col) => Convert.ToString(g.Rows[row].Cells[col].Value) ?? "";
}
