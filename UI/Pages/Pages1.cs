using System.Text.RegularExpressions;

namespace TeaEstate;

// =====================================================================================================
// Attendance  (4 columns per day: Plucking Day, Plucking Kgs, Field Work, Other Work)
// =====================================================================================================
public class AttendancePage : GridPageBase
{
    private static readonly string[] SubNames = { "Pluck", "Kgs", "Field", "Other" };
    private static readonly Regex DayCol = new(@"^d(\d+)_(\d)$", RegexOptions.Compiled);
    private AttSheet _sheet = new();
    private int _nd = -1;

    protected override string Title => "Monthly Attendance";

    public AttendancePage() : base("Type in the yellow cells - each one is saved as soon as you leave it (Enter moves down). " +
        "1 = full day, 0.5 = half day; Kgs = kg plucked. A day turns red when its work adds up to more than 1. Totals are automatic.")
    {
        Grid.CellPainting += (_, e) =>
        {
            // thick black line after the 4th column of every date
            if (e.ColumnIndex >= 3 && e.ColumnIndex < 3 + _nd * 4 && (e.ColumnIndex - 3) % 4 == 3 && e.RowIndex >= -1)
            {
                e.Paint(e.CellBounds, DataGridViewPaintParts.All);
                using var pen = new Pen(Color.Black, Math.Max(3f, 3f * Ui.K));
                e.Graphics!.DrawLine(pen, e.CellBounds.Right - 2, e.CellBounds.Top, e.CellBounds.Right - 2, e.CellBounds.Bottom);
                e.Handled = true;
            }
        };
    }

    private void BuildColumns(int nd)
    {
        Grid.Rows.Clear();
        Grid.Columns.Clear();
        Ui.Col(Grid, "idx", "Index", 56, right: false);
        Ui.Col(Grid, "name", "Name", 170, right: false);
        Ui.Col(Grid, "epf", "EPF No", 80, right: false);
        Grid.Columns["epf"]!.Frozen = true;
        for (int d = 1; d <= nd; d++)
            for (int f = 0; f < 4; f++)
                Ui.Col(Grid, $"d{d}_{f}", "", f == 1 ? 58 : 50, input: true);
        Ui.Col(Grid, "tpd", "Total Plucking Day", 92, bold: true);
        Ui.Col(Grid, "tkg", "Total Plucking Kgs", 92, bold: true);
        Ui.Col(Grid, "tfw", "Total Field Work", 92, bold: true);
        Ui.Col(Grid, "tow", "Total Other Work", 92, bold: true);
        Ui.Col(Grid, "tav", "Avg Kgs / Plucking Day", 100, bold: true);
        Ui.Col(Grid, "twd", "Total Work Days", 92, bold: true);
        _nd = nd;
    }

    protected override void Populate()
    {
        _sheet = Calc.AttendanceSheet(Y, M);
        int nd = _sheet.NDays;
        if (nd != _nd) BuildColumns(nd);
        for (int d = 1; d <= nd; d++)
            for (int f = 0; f < 4; f++)
                Grid.Columns[$"d{d}_{f}"]!.HeaderText = $"{d} {Calc.Wd(Y, M, d)}\n{SubNames[f]}";

        int n = _sheet.Rows.Count;
        Ui.EnsureRows(Grid, n + 2);
        for (int i = 0; i < n; i++)
        {
            var line = _sheet.Rows[i];
            var row = Grid.Rows[i];
            row.Tag = line.Emp.Id;
            row.Cells["idx"].Value = line.Emp.IndexNo;
            row.Cells["name"].Value = line.Emp.Name;
            row.Cells["epf"].Value = line.Emp.EpfNo;
            for (int d = 1; d <= nd; d++)
            {
                line.Days.TryGetValue(d, out var v);
                double sum = v == null ? 0 : Calc.N(v[0]) + Calc.N(v[2]) + Calc.N(v[3]);
                for (int f = 0; f < 4; f++)
                {
                    var cell = row.Cells[$"d{d}_{f}"];
                    cell.Value = v == null ? "" : Ui.Num(v[f]);
                    cell.Style.BackColor = sum > 1 ? Ui.OverRed : Color.Empty;
                }
            }
            var t = line.Tot;
            row.Cells["tpd"].Value = Ui.Num(t.PluckingDay); row.Cells["tkg"].Value = Ui.Num(t.PluckingKgs);
            row.Cells["tfw"].Value = Ui.Num(t.FieldWork); row.Cells["tow"].Value = Ui.Num(t.OtherWork);
            row.Cells["tav"].Value = t.PluckingDay != 0 ? Ui.Fmt(t.Avg) : "";
            row.Cells["twd"].Value = Ui.Num(t.PluckingDay + t.FieldWork + t.OtherWork);
        }

        var tot = Grid.Rows[n];
        var avg = Grid.Rows[n + 1];
        tot.Tag = null; avg.Tag = null;
        foreach (DataGridViewCell c in tot.Cells) c.Value = null;
        foreach (DataGridViewCell c in avg.Cells) c.Value = null;
        tot.Cells["name"].Value = "TOTAL";
        avg.Cells["name"].Value = "Average Kgs per Plucker";
        for (int d = 1; d <= nd; d++)
        {
            var dt = _sheet.DayTotals[d];
            tot.Cells[$"d{d}_0"].Value = Ui.Num(dt.PluckingDay); tot.Cells[$"d{d}_1"].Value = Ui.Num(dt.PluckingKgs);
            tot.Cells[$"d{d}_2"].Value = Ui.Num(dt.FieldWork); tot.Cells[$"d{d}_3"].Value = Ui.Num(dt.OtherWork);
            avg.Cells[$"d{d}_1"].Value = dt.PluckingDay != 0 ? Ui.Fmt(dt.Avg) : "";
        }
        var g = _sheet.Grand;
        tot.Cells["tpd"].Value = Ui.Num(g.PluckingDay); tot.Cells["tkg"].Value = Ui.Num(g.PluckingKgs);
        tot.Cells["tfw"].Value = Ui.Num(g.FieldWork); tot.Cells["tow"].Value = Ui.Num(g.OtherWork);
        tot.Cells["twd"].Value = Ui.Num(g.PluckingDay + g.FieldWork + g.OtherWork);
        avg.Cells["tav"].Value = Ui.Fmt(g.Avg);
        Ui.StyleTotal(tot);
        Ui.StyleTotal(avg);
    }

    protected override void OnCommit(int row, int col)
    {
        if (row >= _sheet.Rows.Count) return;
        var m = DayCol.Match(Grid.Columns[col].Name);
        if (!m.Success) return;
        int day = int.Parse(m.Groups[1].Value), f = int.Parse(m.Groups[2].Value);
        if (!Ui.TryNum(Convert.ToString(Grid.Rows[row].Cells[col].Value), out var val))
        {
            Ui.Warn("Enter a number (0 or more).");
            Refill();
            return;
        }
        long emp = (long)Grid.Rows[row].Tag!;
        Db.InTx(() =>
        {
            Db.Exec("INSERT OR IGNORE INTO attendance(year, month, employee_id, day) VALUES (?,?,?,?)", Y, M, emp, day);
            Db.Exec($"UPDATE attendance SET {Calc.Fields[f]}=? WHERE year=? AND month=? AND employee_id=? AND day=?", val, Y, M, emp, day);
            Db.Exec("DELETE FROM attendance WHERE year=? AND month=? AND employee_id=? AND day=? AND plucking_day IS NULL " +
                    "AND plucking_kgs IS NULL AND field_work IS NULL AND other_work IS NULL", Y, M, emp, day);
        });
        Refill();
    }
}

// =====================================================================================================
// Distribution of field work
// =====================================================================================================
public class DistributionPage : GridPageBase
{
    private static readonly Regex DayCol = new(@"^d(\d+)$", RegexOptions.Compiled);
    private static readonly Font ItalicFont = new(Ui.BaseFont, FontStyle.Italic);
    private readonly DataGridView _summary = Ui.NewGrid();
    private readonly Label _worksLabel = new();
    private readonly TextBox _code = Ui.Box(60), _name = Ui.Box(190);
    private readonly ComboBox _delete = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(200), Margin = new Padding(0, 3, 8, 4) };
    private DistSheet _sheet = new();
    private int _nd = -1;

    protected override string Title => "Distribution of Field Work";

    public DistributionPage() : base("Type the work code(s) for each employee and date (WD = Weeding ...; two works: WD,PR). " +
        "A blank cell counts as Plucking (grey) when Attendance shows a plucking day. Counts per work, per day and per month are automatic.")
    {
        _worksLabel.AutoSize = true;
        _worksLabel.MaximumSize = new Size(1500, 0);
        _worksLabel.Margin = new Padding(0, 0, 0, 6);
        _worksLabel.Font = Ui.BoldFont;
        Toolbar.Controls.Add(_worksLabel);
        Toolbar.SetFlowBreak(_worksLabel, true);
        Toolbar.Controls.Add(Ui.Lbl("New work - code:"));
        Toolbar.Controls.Add(_code);
        Toolbar.Controls.Add(Ui.Lbl("name:"));
        Toolbar.Controls.Add(_name);
        Toolbar.Controls.Add(Ui.Btn("Add work", AddWork));
        Toolbar.Controls.Add(Ui.Lbl("   Delete work:"));
        Toolbar.Controls.Add(_delete);
        Toolbar.Controls.Add(Ui.Btn("Delete", DeleteWork, alt: true));

        // table on top, summary underneath (both in soft cards)
        Root.Controls.Remove(GridCard);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent, Margin = new Padding(0) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
        var summaryCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(8), Margin = new Padding(0, 0, 0, 6) };
        _summary.BorderStyle = BorderStyle.None;
        _summary.Dock = DockStyle.Fill;
        summaryCard.Controls.Add(_summary);
        layout.Controls.Add(GridCard, 0, 0);
        layout.Controls.Add(summaryCard, 0, 1);
        Root.Controls.Add(layout, 0, GridRow);
        _summary.AllowUserToAddRows = false;
        _summary.ReadOnly = true;
    }

    private void AddWork()
    {
        string code = Regex.Replace(_code.Text.ToUpperInvariant(), "[^A-Z0-9]", "");
        if (code.Length > 4) code = code[..4];
        var name = Ui.Text(_name.Text);
        if (code.Length == 0 || name == null) { Ui.Warn("Type a short code (letters/numbers, up to 4) and the name of the work."); return; }
        if (Db.One("SELECT 1 AS x FROM work_categories WHERE code=?", code) != null) { Ui.Warn($"The code {code} is already used - choose another one."); return; }
        long next = Convert.ToInt64(Db.Scalar("SELECT COALESCE(MAX(sort_order),0) FROM work_categories")) + 1;
        Db.Exec("INSERT INTO work_categories(code, name, sort_order) VALUES (?,?,?)", code, name, next);
        _code.Clear(); _name.Clear();
        Reload();
    }

    private void DeleteWork()
    {
        if (_delete.SelectedItem is not DistCat cat) return;
        bool used = Db.Query("SELECT codes FROM work_distribution").Any(r => Calc.SplitCodes(r.Str("codes")).Contains(cat.Code));
        if (used) { Ui.Warn($"{cat.Name} is already used in the Distribution sheet - clear those cells first, then delete it."); return; }
        if (!Ui.Confirm($"Delete the work '{cat.Name}' ({cat.Code})?")) return;
        Db.Exec("DELETE FROM work_categories WHERE id=?", cat.Id);
        Reload();
    }

    private void BuildColumns(int nd)
    {
        Grid.Rows.Clear(); Grid.Columns.Clear();
        _summary.Rows.Clear(); _summary.Columns.Clear();
        Ui.Col(Grid, "idx", "Index", 56, right: false);
        Ui.Col(Grid, "name", "Name", 170, right: false);
        Grid.Columns["name"]!.Frozen = true;
        for (int d = 1; d <= nd; d++) { var c = Ui.Col(Grid, $"d{d}", "", 46, input: true); c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter; }
        Ui.Col(Grid, "days", "Days Worked", 86, bold: true);

        Ui.Col(_summary, "code", "Code", 56, right: false);
        Ui.Col(_summary, "work", "Work", 190, right: false);
        Ui.Col(_summary, "emps", "Employees (month)", 90, bold: true);
        Ui.Col(_summary, "wdays", "Work days", 80, bold: true);
        for (int d = 1; d <= nd; d++) Ui.Col(_summary, $"s{d}", "", 40);
        _summary.Columns["work"]!.Frozen = true;
        _nd = nd;
    }

    protected override void Populate()
    {
        _sheet = Calc.DistributionSheet(Y, M);
        int nd = _sheet.NDays;
        if (nd != _nd) BuildColumns(nd);
        for (int d = 1; d <= nd; d++)
        {
            Grid.Columns[$"d{d}"]!.HeaderText = $"{d}\n{Calc.Wd(Y, M, d)}";
            _summary.Columns[$"s{d}"]!.HeaderText = $"{d}\n{Calc.Wd(Y, M, d)}";
        }

        _worksLabel.Text = "Works:   " + string.Join("     ", _sheet.Cats.Select(c => $"{c.Code} = {c.Name}"));
        _delete.Items.Clear();
        foreach (var work in _sheet.Cats.Where(cat => !cat.Builtin)) _delete.Items.Add(work);
        if (_delete.Items.Count > 0) _delete.SelectedIndex = 0;

        int n = _sheet.Rows.Count;
        Ui.EnsureRows(Grid, n);
        for (int i = 0; i < n; i++)
        {
            var line = _sheet.Rows[i];
            var row = Grid.Rows[i];
            row.Tag = line.Emp.Id;
            row.Cells["idx"].Value = line.Emp.IndexNo;
            row.Cells["name"].Value = line.Emp.Name;
            for (int d = 1; d <= nd; d++)
            {
                var cell = row.Cells[$"d{d}"];
                var dc = line.Cells[d];
                bool auto = dc.Codes.Length == 0 && dc.Auto.Length > 0;
                cell.Value = auto ? dc.Auto : dc.Codes;
                cell.Style.ForeColor = auto ? Ui.Muted : Color.Empty;
                cell.Style.Font = auto ? ItalicFont : null;
            }
            row.Cells["days"].Value = Ui.Num(line.Days);
        }

        var sm = _sheet.Summary;
        int k = _sheet.Cats.Count;
        Ui.EnsureRows(_summary, k + 1);
        for (int i = 0; i < k; i++)
        {
            var c = _sheet.Cats[i];
            var row = _summary.Rows[i];
            row.Cells["code"].Value = c.Code; row.Cells["work"].Value = c.Name;
            row.Cells["emps"].Value = Ui.Num(sm.CatEmps[c.Code]); row.Cells["wdays"].Value = Ui.Num(sm.CatDays[c.Code]);
            for (int d = 1; d <= nd; d++) row.Cells[$"s{d}"].Value = sm.CatDay[c.Code][d] == 0 ? "" : sm.CatDay[c.Code][d].ToString();
        }
        var last = _summary.Rows[k];
        last.Cells["code"].Value = "";
        last.Cells["work"].Value = "Employees working that day";
        last.Cells["emps"].Value = Ui.Num(sm.TotalEmps); last.Cells["wdays"].Value = Ui.Num(sm.TotalDays);
        for (int d = 1; d <= nd; d++) last.Cells[$"s{d}"].Value = sm.DayTotal[d] == 0 ? "" : sm.DayTotal[d].ToString();
        Ui.StyleTotal(last);
    }

    protected override void OnCommit(int row, int col)
    {
        var m = DayCol.Match(Grid.Columns[col].Name);
        if (!m.Success || row >= _sheet.Rows.Count) return;
        int day = int.Parse(m.Groups[1].Value);
        long emp = (long)Grid.Rows[row].Tag!;
        var line = _sheet.Rows[row];
        var old = line.Cells[day];
        var tokens = Calc.SplitCodes(Convert.ToString(Grid.Rows[row].Cells[col].Value));
        var known = _sheet.Cats.Select(c => c.Code).ToHashSet();
        var bad = tokens.Where(t => !known.Contains(t)).ToList();
        if (bad.Count > 0)
        {
            Ui.Warn("Unknown work code: " + string.Join(", ", bad) + "  (see the list of works above)");
            Refill();
            return;
        }
        string joined = string.Join(",", tokens.Distinct());
        if (joined == old.Codes) return;                                    // nothing changed
        if (old.Codes.Length == 0 && joined == old.Auto) return;           // the grey automatic value was left as it is
        if (joined.Length > 0)
            Db.Exec("INSERT OR REPLACE INTO work_distribution(year, month, employee_id, day, codes) VALUES (?,?,?,?,?)", Y, M, emp, day, joined);
        else
            Db.Exec("DELETE FROM work_distribution WHERE year=? AND month=? AND employee_id=? AND day=?", Y, M, emp, day);
        Refill();
    }
}
