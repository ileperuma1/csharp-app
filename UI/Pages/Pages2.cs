using System.Text.RegularExpressions;

namespace TeaEstate;

// =====================================================================================================
// Plucking Kgs (automatic from Attendance)
// =====================================================================================================
public class PluckingPage : GridPageBase
{
    protected override string Title => "Plucking Kgs";

    public PluckingPage() : base("Automatic from the Attendance sheet: kg plucked each day, the running (to-date) total and the month total.")
    {
        Status.ForeColor = Ui.GreenDark;
        Ui.Col(Grid, "date", "Date", 110, right: false);
        Ui.Col(Grid, "day", "Day", 70, right: false);
        Ui.Col(Grid, "pl", "Plucking Days (Pluckers)", 140);
        Ui.Col(Grid, "kg", "Day Total (Kg)", 120, bold: true);
        Ui.Col(Grid, "to", "To-date Total (Kg)", 140);
        Ui.Col(Grid, "avg", "Avg Kg per Plucker", 140);
        Ui.ThickDividers(Grid);
    }

    protected override void Populate()
    {
        var s = Calc.PluckingSheet(Y, M);
        Ui.EnsureRows(Grid, s.Rows.Count + 1);
        for (int i = 0; i < s.Rows.Count; i++)
        {
            var r = s.Rows[i];
            var row = Grid.Rows[i];
            row.Cells["date"].Value = Calc.Iso(r.Date); row.Cells["day"].Value = r.Weekday;
            row.Cells["pl"].Value = r.Pluckers == 0 ? "" : Ui.Num(r.Pluckers);
            row.Cells["kg"].Value = r.Kgs == 0 ? "" : Ui.Fmt(r.Kgs);
            row.Cells["to"].Value = Ui.Fmt(r.ToDate);
            row.Cells["avg"].Value = r.Avg == 0 ? "" : Ui.Fmt(r.Avg);
        }
        var t = Grid.Rows[s.Rows.Count];
        t.Cells["date"].Value = "MONTH TOTAL"; t.Cells["day"].Value = "";
        t.Cells["pl"].Value = Ui.Num(s.TotalPluckers); t.Cells["kg"].Value = Ui.Fmt(s.TotalKg);
        t.Cells["to"].Value = Ui.Fmt(s.ToDate); t.Cells["avg"].Value = Ui.Fmt(s.Avg);
        Ui.StyleTotal(t);
        Status.Text = $"Days plucked: {s.DaysPlucked}     Best day: " +
            (s.Best == null ? "-" : $"{Ui.Fmt(s.Best.Kgs)} kg on {s.Best.Date:dd MMM}") +
            "     Latest: " + (s.Last == null ? "-" : $"{Ui.Fmt(s.Last.Kgs)} kg on {s.Last.Date:dd MMM}");
    }
}

// =====================================================================================================
// Running Expenditure (wages by work, per day)
// =====================================================================================================
public class ExpenditurePage : GridPageBase
{
    private string _colKey = "";
    protected override string Title => "Running Expenditure (Wages by Work)";

    public ExpenditurePage() : base("Automatic wage cost per day: plucking (days x wage + allowance, plus over-kg pay) and each work typed in the " +
        "Distribution sheet (shared equally when two works are typed on one day), with the day total and the running total.")
    {
        Status.ForeColor = Ui.GreenDark;
    }

    protected override void Populate()
    {
        var s = Calc.RunningExpenditure(Y, M);
        string key = string.Join("|", s.Cols.Select(c => c.Key + c.Name));
        if (key != _colKey)
        {
            Grid.Rows.Clear(); Grid.Columns.Clear();
            Ui.Col(Grid, "date", "Date", 100, right: false);
            Ui.Col(Grid, "day", "Day", 60, right: false);
            foreach (var c in s.Cols) Ui.Col(Grid, "c_" + c.Key, c.Name, 118);
            Ui.Col(Grid, "total", "Day Total", 110, bold: true);
            Ui.Col(Grid, "run", "Running Total (To Date)", 150, bold: true);
            Ui.ThickDividers(Grid);
            _colKey = key;
        }
        int n = s.Rows.Count;
        Ui.EnsureRows(Grid, n + 2);
        string Z(double v) => v == 0 ? "" : Ui.Fmt(v);
        for (int i = 0; i < n; i++)
        {
            var r = s.Rows[i];
            var row = Grid.Rows[i];
            row.Cells["date"].Value = Calc.Iso(r.Date); row.Cells["day"].Value = r.Weekday;
            foreach (var c in s.Cols) row.Cells["c_" + c.Key].Value = Z(r.Costs[c.Key]);
            row.Cells["total"].Value = Z(r.Total); row.Cells["run"].Value = Ui.Fmt(r.Running);
        }
        var t = Grid.Rows[n];
        t.Cells["date"].Value = "MONTH TOTAL"; t.Cells["day"].Value = "";
        foreach (var c in s.Cols) t.Cells["c_" + c.Key].Value = Ui.Fmt(c.Total);
        t.Cells["total"].Value = Ui.Fmt(s.Grand); t.Cells["run"].Value = Ui.Fmt(s.Grand);
        Ui.StyleTotal(t);
        var p = Grid.Rows[n + 1];
        p.Cells["date"].Value = "% of month"; p.Cells["day"].Value = "";
        foreach (var c in s.Cols) p.Cells["c_" + c.Key].Value = c.Share.ToString("0.0", CultureInfo.InvariantCulture) + " %";
        p.Cells["total"].Value = s.Grand != 0 ? "100.0 %" : ""; p.Cells["run"].Value = "";
        Ui.StyleTotal(p);
        Status.Text = $"Spent this month: Rs {Ui.Fmt(s.Grand)}     Plucking: Rs {Ui.Fmt(s.Plucking)}     Other works: Rs {Ui.Fmt(s.OtherWorks)}" +
            (s.Fixed != 0 ? $"     Fixed salary staff: Rs {Ui.Fmt(s.Fixed)}" : "") +
            $"     Average per working day: Rs {Ui.Fmt(s.AvgDay)}";
    }
}

// =====================================================================================================
// Factory Weigh
// =====================================================================================================
public class FactoryPage : GridPageBase
{
    private int _n;
    protected override string Title => "Green Leaf Supplied to Factory";

    public FactoryPage() : base("Type the weight the factory recorded for each day (yellow) - it saves as you leave the cell. " +
        "The estate figure comes from Attendance; the difference is Factory minus Estate.")
    {
        Status.ForeColor = Ui.GreenDark;
        Ui.Col(Grid, "day", "Day", 56);
        Ui.Col(Grid, "date", "Date", 110, right: false);
        Ui.Col(Grid, "wd", "Weekday", 80, right: false);
        Ui.Col(Grid, "est", "Estate Plucked (Kg)", 150);
        Ui.Col(Grid, "fac", "Factory Weight (Kg)", 150, input: true);
        Ui.Col(Grid, "diff", "Difference (Factory - Estate)", 190);
        Ui.Col(Grid, "rem", "Remarks", 300, input: true, right: false);
        Ui.ThickDividers(Grid);
    }

    protected override void Populate()
    {
        var s = Calc.FactorySheet(Y, M);
        _n = s.Rows.Count;
        Ui.EnsureRows(Grid, _n + 1);
        for (int i = 0; i < _n; i++)
        {
            var r = s.Rows[i];
            var row = Grid.Rows[i];
            row.Cells["day"].Value = r.Day; row.Cells["date"].Value = Calc.Iso(r.Date); row.Cells["wd"].Value = r.Weekday;
            row.Cells["est"].Value = r.Estate == 0 ? "" : Ui.Fmt(r.Estate);
            row.Cells["fac"].Value = Ui.Raw(r.Factory);
            row.Cells["diff"].Value = Ui.Fmt(r.Diff);
            row.Cells["diff"].Style.ForeColor = r.Diff < 0 ? Ui.Red : Color.Empty;
            row.Cells["rem"].Value = r.Remarks;
        }
        var t = Grid.Rows[_n];
        t.Cells["day"].Value = ""; t.Cells["date"].Value = "TOTAL"; t.Cells["wd"].Value = "";
        t.Cells["est"].Value = Ui.Fmt(s.TotalEstate); t.Cells["fac"].Value = Ui.Fmt(s.TotalFactory); t.Cells["diff"].Value = Ui.Fmt(s.TotalDiff);
        t.Cells["rem"].Value = "";
        Ui.StyleTotal(t);
        Status.Text = $"Days supplied: {s.DaysSupplied}     Average per supplied day: {Ui.Fmt(s.AvgSupply)} kg";
    }

    protected override void OnCommit(int row, int col)
    {
        string name = Grid.Columns[col].Name;
        if (row >= _n || (name != "fac" && name != "rem")) return;
        if (!Ui.TryNum(Convert.ToString(Grid.Rows[row].Cells["fac"].Value), out var w, allowNegative: true))
        {
            Ui.Warn("Enter a number for the factory weight.");
            Refill();
            return;
        }
        var rem = Ui.Text(Convert.ToString(Grid.Rows[row].Cells["rem"].Value));
        int day = row + 1;
        if (w == null && rem == null)
            Db.Exec("DELETE FROM factory_weights WHERE year=? AND month=? AND day=?", Y, M, day);
        else
            Db.Exec("INSERT OR REPLACE INTO factory_weights(year, month, day, weight_kg, remarks) VALUES (?,?,?,?,?)", Y, M, day, w, rem);
        Refill();
    }
}

// =====================================================================================================
// Weekly Advance
// =====================================================================================================
public class WeeklyPage : GridPageBase
{
    private static readonly Regex ManualCol = new(@"^m(\d)$", RegexOptions.Compiled);
    private WeeklySheet _sheet = new();
    protected override string Title => "Weekly Advance";

    public WeeklyPage() : base("Paid every Saturday. Non-EPF employees get what they worked that week (Auto); EPF employees get nothing automatically. " +
        "Type a Manual amount (yellow) to override a week - Paid = Manual if typed, otherwise Auto. Everything is deducted from the same month's salary.")
    {
        Ui.Col(Grid, "idx", "Index", 56, right: false);
        Ui.Col(Grid, "epf", "EPF No", 70, right: false);
        Ui.Col(Grid, "name", "Name", 170, right: false);
        Ui.Col(Grid, "type", "Type", 80, right: false);
        Grid.Columns["type"]!.Frozen = true;
        for (int i = 1; i <= Calc.Weeks; i++)
        {
            Ui.Col(Grid, $"a{i}", "", 90);
            Ui.Col(Grid, $"m{i}", "", 90, input: true);
            Ui.Col(Grid, $"p{i}", "", 90, bold: true);
        }
        Ui.Col(Grid, "total", "Total Weekly Advance", 130, bold: true);
        Ui.ThickDividers(Grid);
    }

    protected override void Populate()
    {
        _sheet = Calc.WeeklySheetFor(Y, M);
        for (int i = 1; i <= Calc.Weeks; i++)
        {
            var wk = _sheet.Weeks[i - 1];
            string tag = $"Wk{i} " + (wk != null ? $"({wk.Date:dd MMM})" : "(-)");
            Grid.Columns[$"a{i}"]!.HeaderText = tag + "\nAuto";
            Grid.Columns[$"m{i}"]!.HeaderText = tag + "\nManual";
            Grid.Columns[$"p{i}"]!.HeaderText = tag + "\nPaid";
        }
        int n = _sheet.Rows.Count;
        Ui.EnsureRows(Grid, n + 1);
        string Z(double v) => v == 0 ? "" : Ui.Fmt(v);
        for (int r = 0; r < n; r++)
        {
            var line = _sheet.Rows[r];
            var row = Grid.Rows[r];
            row.Tag = line.Emp.Id;
            row.Cells["idx"].Value = line.Emp.IndexNo; row.Cells["epf"].Value = line.Emp.EpfNo;
            row.Cells["name"].Value = line.Emp.Name; row.Cells["type"].Value = line.Type;
            for (int i = 1; i <= Calc.Weeks; i++)
            {
                var c = line.Cells[i - 1];
                row.Cells[$"a{i}"].Value = Z(c.Auto);
                row.Cells[$"m{i}"].Value = Ui.Raw(c.Manual);
                row.Cells[$"m{i}"].ReadOnly = _sheet.Weeks[i - 1] == null;
                row.Cells[$"p{i}"].Value = Z(c.Paid);
            }
            row.Cells["total"].Value = Z(line.Total);
        }
        var t = Grid.Rows[n];
        t.Tag = null;
        foreach (DataGridViewCell c in t.Cells) c.Value = null;
        t.Cells["name"].Value = "TOTAL";
        for (int i = 1; i <= Calc.Weeks; i++)
        {
            t.Cells[$"a{i}"].Value = Z(_sheet.TotAuto[i - 1]);
            t.Cells[$"m{i}"].Value = Z(_sheet.TotManual[i - 1]);
            t.Cells[$"p{i}"].Value = Z(_sheet.TotPaid[i - 1]);
        }
        t.Cells["total"].Value = Ui.Fmt(_sheet.Total);
        Ui.StyleTotal(t);
    }

    protected override void OnCommit(int row, int col)
    {
        var m = ManualCol.Match(Grid.Columns[col].Name);
        if (!m.Success || row >= _sheet.Rows.Count) return;
        int wk = int.Parse(m.Groups[1].Value);
        if (!Ui.TryNum(Convert.ToString(Grid.Rows[row].Cells[col].Value), out var v))
        {
            Ui.Warn("Enter a number (0 or more).");
            Refill();
            return;
        }
        long emp = (long)Grid.Rows[row].Tag!;
        if (v == null) Db.Exec("DELETE FROM weekly_advance WHERE year=? AND month=? AND employee_id=? AND week_no=?", Y, M, emp, wk);
        else Db.Exec("INSERT OR REPLACE INTO weekly_advance(year, month, employee_id, week_no, manual_amount) VALUES (?,?,?,?,?)", Y, M, emp, wk, v);
        Refill();
    }
}

// =====================================================================================================
// Festival Advance / Loans (same sheet, different table)
// =====================================================================================================
public class InstallmentsPage : GridPageBase
{
    private static readonly Font CarriedFont = new(Ui.BaseFont, FontStyle.Bold | FontStyle.Italic);
    private static readonly Color CarriedBack = Color.FromArgb(0xdc, 0xf1, 0xe2), CarriedFore = Color.FromArgb(0x0f, 0x5a, 0x32);
    private readonly string _table, _title;
    private List<InstRow> _rows = new();
    protected override string Title => _title;

    public InstallmentsPage(string table, string title) : base(
        "The Balance of each month carries to the next month automatically (same employees). Something granted this month is NOT deducted this month - " +
        "deductions start next month. This month's deduction is the automatic installment unless you type a Manual Deduction; it can never be more than " +
        "the Previous Balance. GREEN figures are carried over automatically from last month - type over them only to correct them.")
    {
        _table = table; _title = title;
        Toolbar.Controls.Add(Ui.Btn("Make carried (green) figures permanent", FreezeCarried, alt: true));
        Ui.Col(Grid, "idx", "Index", 56, right: false);
        Ui.Col(Grid, "epf", "EPF No", 70, right: false);
        Ui.Col(Grid, "name", "Name", 170, right: false);
        Grid.Columns["name"]!.Frozen = true;
        Ui.Col(Grid, "pb", "Previous Balance", 110, input: true);
        Ui.Col(Grid, "pi", "Previous Monthly Installment", 130, input: true);
        Ui.Col(Grid, "gr", "Granted This Month", 120, input: true);
        Ui.Col(Grid, "md", "Deduction (Manual)", 120, input: true);
        Ui.Col(Grid, "tot", "Total", 110);
        Ui.Col(Grid, "ded", "Deduction Total (This Month)", 140, bold: true);
        Ui.Col(Grid, "bal", "Balance", 110, bold: true);
        Ui.Col(Grid, "next", "Installment From Next Month", 140);
        Ui.ThickDividers(Grid);
    }

    protected override void Populate()
    {
        var s = Calc.InstallmentSheet(Y, M, _table);
        _rows = s.Rows;
        int n = _rows.Count;
        Ui.EnsureRows(Grid, n + 1);
        string Z(double v) => v == 0 ? "" : Ui.Fmt(v);
        for (int i = 0; i < n; i++)
        {
            var r = _rows[i];
            var row = Grid.Rows[i];
            row.Cells["idx"].Value = r.Emp.IndexNo; row.Cells["epf"].Value = r.Emp.EpfNo; row.Cells["name"].Value = r.Emp.Name;
            ShowInput(row.Cells["pb"], r.SavedPb, r.CarriedPb);
            ShowInput(row.Cells["pi"], r.SavedPi, r.CarriedPi);
            ShowInput(row.Cells["gr"], r.Granted, null);
            ShowInput(row.Cells["md"], r.Manual, null);
            row.Cells["tot"].Value = Z(r.Total); row.Cells["ded"].Value = Z(r.Deduction);
            row.Cells["bal"].Value = Z(r.Balance); row.Cells["next"].Value = Z(r.NextInstallment);
        }
        var t = Grid.Rows[n];
        foreach (DataGridViewCell c in t.Cells) c.Value = null;
        t.Cells["name"].Value = "TOTAL";
        t.Cells["pb"].Value = Z(s.TPrevBalance); t.Cells["pi"].Value = Z(s.TPrevInstallment);
        t.Cells["gr"].Value = Z(s.TGranted); t.Cells["md"].Value = Z(s.TManual);
        t.Cells["tot"].Value = Z(s.TTotal); t.Cells["ded"].Value = Z(s.TDeduction);
        t.Cells["bal"].Value = Z(s.TBalance); t.Cells["next"].Value = Z(s.TNext);
        Ui.StyleTotal(t);

        // what last month closed with, and what arrived here as Previous Balance
        var (py, pm) = Calc.PrevMonth(Y, M);
        double closing = Calc.InstallmentSheet(py, pm, _table).TBalance;
        double carried = _rows.Sum(r => Calc.N(r.CarriedPb));
        bool mismatch = closing > 0.5 && carried < 0.5;
        string line1 = $"Last month ({Calc.Months[pm - 1]} {py}) closing balance: Rs {Ui.Fmt(closing)}   \u2192   carried into this month's Previous Balance: Rs {Ui.Fmt(carried)}" +
                       $"      |      This month's closing balance (goes to next month): Rs {Ui.Fmt(s.TBalance)}";
        var capped = _rows.Where(r => r.Capped).Select(r => r.Emp.Name).ToList();
        string line2 = capped.Count == 0 ? "" :
            "\nDeduction is more than the Previous Balance for: " + string.Join(", ", capped) +
            ". Only the Previous Balance can be deducted this month (an amount granted this month starts next month).";
        Status.ForeColor = mismatch || capped.Count > 0 ? Ui.Red : Ui.GreenDark;
        Status.Text = line1 + (mismatch ? "\nThe balance was not carried - please send me this line." : "") + line2;
    }

    /// <summary>Copy the green (carried) Previous Balance / Installment into this month as typed values, so they stay as they are.</summary>
    private void FreezeCarried()
    {
        var todo = _rows.Where(r => (r.SavedPb == null && r.CarriedPb != null) || (r.SavedPi == null && r.CarriedPi != null)).ToList();
        if (todo.Count == 0) { Ui.Info("Nothing to do - there are no carried (green) figures this month."); return; }
        if (!Ui.Confirm($"Save the carried (green) figures of {todo.Count} employee(s) into {MonthLabel} as typed values?\n\n" +
                        "They will then stay as they are even if last month is changed later.")) return;
        Db.InTx(() =>
        {
            foreach (var r in todo)
                Db.Exec($"INSERT OR REPLACE INTO {_table}(year, month, employee_id, prev_balance, prev_installment, granted, manual_deduction) " +
                        "VALUES (?,?,?,?,?,?,?)", Y, M, r.Emp.Id, r.SavedPb ?? r.CarriedPb, r.SavedPi ?? r.CarriedPi, r.Granted, r.Manual);
        });
        Reload();
    }

    /// <summary>Typed value in blue on yellow; an automatic carried-over value in bold green italics on a green background.</summary>
    private static void ShowInput(DataGridViewCell cell, double? saved, double? carried)
    {
        if (saved != null || carried == null)
        {
            cell.Value = Ui.Raw(saved);
            cell.Style.ForeColor = Color.Empty;
            cell.Style.BackColor = Color.Empty;
            cell.Style.Font = null;
        }
        else
        {
            cell.Value = Ui.Raw(carried);
            cell.Style.ForeColor = CarriedFore;
            cell.Style.BackColor = CarriedBack;
            cell.Style.Font = CarriedFont;
        }
    }

    protected override void OnCommit(int row, int col)
    {
        int i = Array.IndexOf(new[] { "pb", "pi", "gr", "md" }, Grid.Columns[col].Name);
        if (i < 0 || row >= _rows.Count) return;
        var r = _rows[row];
        if (!Ui.TryNum(Convert.ToString(Grid.Rows[row].Cells[col].Value), out var val))
        {
            Ui.Warn("Enter a number (0 or more).");
            Refill();
            return;
        }
        if (i == 0 && r.SavedPb == null && val == r.CarriedPb) return;   // the grey automatic figure was left alone
        if (i == 1 && r.SavedPi == null && val == r.CarriedPi) return;
        double?[] vals = { r.SavedPb, r.SavedPi, r.Granted, r.Manual };
        vals[i] = val;
        if (vals.All(v => v == null))
            Db.Exec($"DELETE FROM {_table} WHERE year=? AND month=? AND employee_id=?", Y, M, r.Emp.Id);
        else
            Db.Exec($"INSERT OR REPLACE INTO {_table}(year, month, employee_id, prev_balance, prev_installment, granted, manual_deduction) " +
                    "VALUES (?,?,?,?,?,?,?)", Y, M, r.Emp.Id, vals[0], vals[1], vals[2], vals[3]);
        Refill();
    }
}

// =====================================================================================================
// Payroll
// =====================================================================================================
public class PayrollPage : GridPageBase
{
    private PaySheet _sheet = new();
    protected override string Title => "Monthly Payroll";

    public PayrollPage() : base("Type the wage per day, attendance allowance and (for fixed-salary staff only) the fixed monthly salary in the yellow cells; tick EPF/ETF where " +
        "it applies. Wages are saved per month and new months reuse the last ones. Everything else is calculated from Attendance, the advances and the loans.")
    {
        Ui.Col(Grid, "idx", "Index", 56, right: false);
        Ui.Col(Grid, "epf", "EPF No", 70, right: false);
        Ui.Col(Grid, "name", "Name", 170, right: false);
        Grid.Columns["name"]!.Frozen = true;
        Ui.Col(Grid, "wage", "Wages per Day", 90, input: true);
        Ui.Col(Grid, "fixed", "Fixed Monthly Salary", 105, input: true);
        Ui.Col(Grid, "allow", "Attendance Allowance per Day (fixed salary: amount)", 150, input: true);
        Ui.Col(Grid, "wd", "Total Work Days", 85);
        Ui.Col(Grid, "gross", "Gross Salary", 105);
        Ui.Col(Grid, "epf8", "EPF 8% (Deduction)", 105);
        Ui.Col(Grid, "basic", "Basic Salary", 105);
        Ui.Col(Grid, "allowance", "Attendance Allowance", 105);
        Ui.Col(Grid, "overkg", "Over Kgs Amount", 100);
        Ui.Col(Grid, "earn", "Total Earnings", 110, bold: true);
        Ui.Col(Grid, "weekly", "Weekly Advance", 100);
        Ui.Col(Grid, "fest", "Festival Advance", 100);
        Ui.Col(Grid, "loans", "Loans", 90);
        Ui.Col(Grid, "ded", "Total Deductions", 105);
        Ui.Col(Grid, "net", "Net Salary", 115, bold: true);
        Ui.CheckCol(Grid, "flag", "EPF/ETF Applicable", 90);
        Ui.Col(Grid, "epf12", "EPF 12%", 95);
        Ui.Col(Grid, "epf20", "EPF 20%", 95);
        Ui.Col(Grid, "etf", "ETF 3%", 95);
        Ui.ThickDividers(Grid);

        // tick boxes save as soon as they are clicked
        Grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (Grid.CurrentCell is DataGridViewCheckBoxCell) Grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        Grid.CellValueChanged += (_, e) =>
        {
            if (Busy || e.RowIndex < 0 || e.ColumnIndex < 0 || Grid.Columns[e.ColumnIndex].Name != "flag") return;
            try { OnCommit(e.RowIndex, e.ColumnIndex); } catch (Exception ex) { Ui.Warn(ex.Message); }
        };
    }

    protected override void Populate()
    {
        _sheet = Calc.PayrollSheet(Y, M);
        var st = _sheet.Settings;
        Grid.Columns["epf8"]!.HeaderText = $"EPF {st.EpfEmployeeRate * 100:0.##}% (Deduction)";
        Grid.Columns["epf12"]!.HeaderText = $"EPF {st.EpfEmployerRate * 100:0.##}%";
        Grid.Columns["epf20"]!.HeaderText = $"EPF {(st.EpfEmployeeRate + st.EpfEmployerRate) * 100:0.##}%";
        Grid.Columns["etf"]!.HeaderText = $"ETF {st.EtfRate * 100:0.##}%";

        int n = _sheet.Rows.Count;
        Ui.EnsureRows(Grid, n + 1);
        string Z(double v) => v == 0 ? "" : Ui.Fmt(v);
        for (int i = 0; i < n; i++)
        {
            var r = _sheet.Rows[i];
            var row = Grid.Rows[i];
            row.Tag = r.Emp!.Id;
            row.Cells["idx"].Value = r.Emp.IndexNo; row.Cells["epf"].Value = r.Emp.EpfNo; row.Cells["name"].Value = r.Emp.Name;
            row.Cells["wage"].Value = Ui.Raw(r.Wage); row.Cells["fixed"].Value = Ui.Raw(r.Fixed); row.Cells["allow"].Value = Ui.Raw(r.Allow);
            row.Cells["wd"].Value = Ui.Num(r.WorkDays);
            Fill(row, r, Z);
            row.Cells["flag"].Value = r.Flag == "Y";
        }
        var t = Grid.Rows[n];
        foreach (DataGridViewCell c in t.Cells) if (c is not DataGridViewCheckBoxCell) c.Value = null;
        t.Cells["name"].Value = "TOTAL";
        t.Cells["wd"].Value = Ui.Num(_sheet.Totals.WorkDays);
        Fill(t, _sheet.Totals, Z);
        t.Cells["flag"].Value = false;
        Ui.StyleTotal(t);
    }

    private static void Fill(DataGridViewRow row, PayRow r, Func<double, string> z)
    {
        row.Cells["gross"].Value = z(r.Gross); row.Cells["epf8"].Value = z(r.Epf8); row.Cells["basic"].Value = z(r.Basic);
        row.Cells["allowance"].Value = z(r.Allowance); row.Cells["overkg"].Value = z(r.OverKg); row.Cells["earn"].Value = z(r.Earnings);
        row.Cells["weekly"].Value = z(r.Weekly); row.Cells["fest"].Value = z(r.Festival); row.Cells["loans"].Value = z(r.Loans);
        row.Cells["ded"].Value = z(r.Deductions); row.Cells["net"].Value = Ui.Fmt(r.Net);
        row.Cells["epf12"].Value = z(r.Epf12); row.Cells["epf20"].Value = z(r.Epf20); row.Cells["etf"].Value = z(r.Etf);
    }

    protected override void OnCommit(int row, int col)
    {
        string name = Grid.Columns[col].Name;
        if (row >= _sheet.Rows.Count || (name != "wage" && name != "fixed" && name != "allow" && name != "flag")) return;
        var cells = Grid.Rows[row].Cells;
        if (!Ui.TryNum(Convert.ToString(cells["wage"].Value), out var wage) ||
            !Ui.TryNum(Convert.ToString(cells["fixed"].Value), out var fixedSal) ||
            !Ui.TryNum(Convert.ToString(cells["allow"].Value), out var allow))
        {
            Ui.Warn("Enter a number (0 or more).");
            Refill();
            return;
        }
        bool flag = cells["flag"].Value is true;
        long emp = (long)Grid.Rows[row].Tag!;
        Db.Exec("INSERT OR REPLACE INTO payroll_inputs(year, month, employee_id, wage_per_day, attendance_allowance, epf_etf, fixed_salary) " +
                "VALUES (?,?,?,?,?,?,?)", Y, M, emp, wage, allow, flag ? "Y" : "N", fixedSal);
        Refill();
    }
}

// =====================================================================================================
// Ledger (monthly income / expenditure / net profit)
// =====================================================================================================
public class LedgerPage : PageBase
{
    private readonly PageHeader _header = new();
    private readonly Label _net = new();
    private readonly TableLayoutPanel _root = new();
    private readonly DataGridView _inc = Ui.NewGrid(), _exp = Ui.NewGrid();

    public LedgerPage()
    {
        _header.Hint = "The estate's income and costs for the month. Income and other costs come from the Ledger Entries page; wages, advances, loans " +
                       "and EPF / ETF are added automatically. The owner's personal costs are kept separate (Owner Expenditure page).";
        _header.Dock = DockStyle.Fill;
        _header.Margin = new Padding(0, 0, 0, 6);
        _header.DesiredHeightChanged += () => _root.RowStyles[0].Height = _header.DesiredHeight + Ui.S(6);

        _root.Dock = DockStyle.Fill; _root.ColumnCount = 1; _root.RowCount = 4;
        _root.Padding = new Padding(10, 6, 10, 6); _root.BackColor = Color.Transparent;
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, Ui.S(72)));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, Ui.S(46)));

        _net.Dock = DockStyle.Fill; _net.Font = new Font("Segoe UI", 13f, FontStyle.Bold); _net.TextAlign = ContentAlignment.MiddleLeft;
        _net.BackColor = Ui.Backing; _net.Padding = new Padding(14, 0, 0, 0);

        foreach (var g in new[] { _inc, _exp })
        {
            g.ReadOnly = true;
            g.BorderStyle = BorderStyle.None;
            Ui.Col(g, "name", "", 380, right: false);
            Ui.Col(g, "amt", "Amount (Rs)", 160);
            Ui.Col(g, "src", "Source", 100, right: false);
            Ui.ThickDividers(g);
        }
        _inc.Columns["name"]!.HeaderText = "INCOME";
        _exp.Columns["name"]!.HeaderText = "EXPENDITURE";

        CardPanel Card(DataGridView grid, string caption)
        {
            var c = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(8)), Margin = new Padding(0, 0, 0, 6) };
            grid.Dock = DockStyle.Fill;
            c.Controls.Add(grid);
            c.Controls.Add(new Label
            {
                Text = caption, Dock = DockStyle.Top, Height = Ui.S(30), Font = Ui.BoldFont, ForeColor = Ui.Green,
                TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent,
            });
            return c;
        }

        _root.Controls.Add(_header, 0, 0);
        _root.Controls.Add(Card(_inc, "Income  (add the amounts on the Ledger Entries page)"), 0, 1);
        _root.Controls.Add(Card(_exp, "Expenditure  (Auto = from Payroll / advances / loans, Manual = Ledger Entries)"), 0, 2);
        _root.Controls.Add(_net, 0, 3);
        Controls.Add(_root);
    }

    private static void Fill(DataGridView g, List<LedgerLine> lines, string totalLabel, double total)
    {
        Ui.EnsureRows(g, lines.Count + 1);
        for (int i = 0; i < lines.Count; i++)
        {
            g.Rows[i].Cells["name"].Value = lines[i].Name;
            g.Rows[i].Cells["amt"].Value = Ui.Fmt(lines[i].Amount);
            g.Rows[i].Cells["src"].Value = lines[i].Source;
        }
        var t = g.Rows[lines.Count];
        t.Cells["name"].Value = totalLabel; t.Cells["amt"].Value = Ui.Fmt(total); t.Cells["src"].Value = "";
        Ui.StyleTotal(t);
    }

    public override void Reload()
    {
        _header.Apply(NavIcon, "Monthly Ledger", NavGroup, NavTitle, MonthLabel);
        var s = Calc.LedgerSheetFor(Y, M);
        Fill(_inc, s.Income, "TOTAL INCOME", s.TotalIncome);
        Fill(_exp, s.Expense, "TOTAL EXPENDITURE", s.TotalExpense);
        _net.Text = (s.Net >= 0 ? "NET PROFIT:  Rs " : "NET LOSS:  Rs ") + Ui.Fmt(Math.Abs(s.Net)) +
            (s.Owner != 0 ? $"        Owner expenditure (separate): Rs {Ui.Fmt(s.Owner)}        After owner: Rs {Ui.Fmt(s.Net - s.Owner)}" : "");
        _net.ForeColor = s.Net >= 0 ? Ui.GreenDark : Ui.Red;
    }
}
