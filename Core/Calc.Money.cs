namespace TeaEstate;

public class WeekRange { public DateTime Date; public int From, To; }
public class WeekCell { public double Auto; public double? Manual; public double Paid; }
public class WeeklyRow { public Emp Emp = null!; public string Type = ""; public List<WeekCell> Cells = new(); public double Total; }
public class WeeklySheet
{
    public List<WeeklyRow> Rows = new();
    public List<WeekRange?> Weeks = new();
    public double[] TotAuto = new double[Calc.Weeks], TotManual = new double[Calc.Weeks], TotPaid = new double[Calc.Weeks];
    public double Total;
}

public class InstRow
{
    public Emp Emp = null!;
    public double? PrevBalance, PrevInstallment, Granted, SavedPb, SavedPi, CarriedPb, CarriedPi, Manual;
    public double Auto, Total, Deduction, Balance, NextInstallment;
    public bool Capped;
}
public class InstSheet
{
    public List<InstRow> Rows = new();
    public double TPrevBalance, TPrevInstallment, TGranted, TTotal, TManual, TAuto, TDeduction, TBalance, TNext;
    public double Installments;
    public bool HasData;
}

public class PayRow
{
    public Emp? Emp;
    public double? Wage, Fixed, Allow;
    public string Flag = "N";
    public double WorkDays, Gross, Epf8, Basic, Allowance, OverKg, Earnings, Weekly, Festival, Loans, Deductions, Net, Epf12, Epf20, Etf;
}
public class PaySheet { public List<PayRow> Rows = new(); public PayRow Totals = new(); public Settings Settings = new(); }

public class LedgerLine { public string Name = "", Source = ""; public double Amount; }
public class LedgerSheet { public List<LedgerLine> Income = new(), Expense = new(); public double TotalIncome, TotalExpense, Net, Owner; }
public class LedgerEntry { public long Id; public string? Date, Category, Description; public double? Amount; public string Kind = ""; public bool InMonth; }

public static partial class Calc
{
    // ---------------------------------------------------------------- weekly advance
    /// <summary>Up to 5 Saturdays of the month: (date, from-day, to-day), or null when the month has no such Saturday.</summary>
    public static List<WeekRange?> WeekRanges(int y, int m)
    {
        var first = new DateTime(y, m, 1);
        var last = new DateTime(y, m, DaysIn(y, m));
        int pyWeekday = ((int)first.DayOfWeek + 6) % 7;     // Monday = 0 ... Sunday = 6
        int offset = (5 - pyWeekday + 7) % 7;                // days until the first Saturday
        var o = new List<WeekRange?>();
        for (int i = 0; i < Weeks; i++)
        {
            var d = first.AddDays(offset + 7 * i);
            o.Add(d <= last ? new WeekRange { Date = d, From = Math.Max(1, d.Day - 6), To = d.Day } : null);
        }
        return o;
    }

    public static WeeklySheet WeeklySheetFor(int y, int m)
    {
        var s = GetSettings();
        var emps = GetEmployees();
        var inputs = PayrollInputs(y, m, emps);
        var att = LoadAttendance(y, m);
        var weeks = WeekRanges(y, m);
        var manual = new Dictionary<(long, int), double?>();
        foreach (var r in Db.Query("SELECT * FROM weekly_advance WHERE year=? AND month=?", y, m))
            manual[(r.Int("employee_id"), (int)r.Int("week_no"))] = r.Dbl("manual_amount");

        var sheet = new WeeklySheet { Weeks = weeks };
        foreach (var e in emps)
        {
            var pi = inputs[e.Id];
            att.TryGetValue(e.Id, out var days);
            var row = new WeeklyRow { Emp = e, Type = e.IsEpf ? "EPF" : "Non-EPF" };
            for (int i = 1; i <= Weeks; i++)
            {
                double auto = 0;
                var wk = weeks[i - 1];
                if (wk != null && !e.IsEpf && pi.Fixed == null && days != null)
                {
                    double workDays = days.Where(kv => kv.Key >= wk.From && kv.Key <= wk.To)
                        .Sum(kv => N(kv.Value[0]) + N(kv.Value[2]) + N(kv.Value[3]));
                    auto = workDays * (N(pi.Wage) + N(pi.Allow)) + s.OverKgRate * OverKgUnits(days, s.OverKgLimit, wk.From, wk.To);
                }
                manual.TryGetValue((e.Id, i), out var man);
                double paid = man ?? auto;
                row.Cells.Add(new WeekCell { Auto = auto, Manual = man, Paid = paid });
                sheet.TotAuto[i - 1] += auto;
                sheet.TotManual[i - 1] += N(man);
                sheet.TotPaid[i - 1] += paid;
            }
            row.Total = row.Cells.Sum(c => c.Paid);
            sheet.Total += row.Total;
            sheet.Rows.Add(row);
        }
        return sheet;
    }

    // ---------------------------------------------------------------- festival advance / loans
    private static List<InstRow> InstallmentMonth(List<Emp> emps, Dictionary<long, Row> saved,
        Dictionary<long, (double, double?)> carry, double nInst)
    {
        var rows = new List<InstRow>();
        foreach (var e in emps)
        {
            saved.TryGetValue(e.Id, out var r);
            double? spb = r?.Dbl("prev_balance"), spi = r?.Dbl("prev_installment"), gr = r?.Dbl("granted"), md = r?.Dbl("manual_deduction");
            double? cb = null, ci = null;
            if (carry.TryGetValue(e.Id, out var c)) { cb = c.Item1; ci = c.Item2; }
            double? pb = spb ?? cb, pi = spi ?? ci;
            double total = N(pb) + N(gr);
            double auto = Math.Min(N(pb), N(pi));                 // only what was owed before this month
            double wanted = md ?? auto;
            double ded = Math.Max(0.0, Math.Min(wanted, N(pb)));  // never more than the previous balance
            double bal = total - ded;
            double next = N(pi) + Round2(N(gr) / nInst);          // installment that applies from next month
            rows.Add(new InstRow
            {
                Emp = e, PrevBalance = pb, PrevInstallment = pi, Granted = gr, SavedPb = spb, SavedPi = spi,
                CarriedPb = cb, CarriedPi = ci, Manual = md, Auto = auto,
                Capped = md != null && md > N(pb) + 1e-9, Total = total, Deduction = ded, Balance = bal, NextInstallment = next,
            });
        }
        return rows;
    }

    /// <summary>Festival advance / loan sheet. The Balance of each month goes to the NEXT month automatically; something granted
    /// THIS month is never deducted this month; the deduction is the Manual Deduction if typed, else the automatic installment,
    /// and never more than the Previous Balance. table = "festival_advance" or "loans".</summary>
    public static InstSheet InstallmentSheet(int y, int m, string table)
    {
        if (table != "festival_advance" && table != "loans") throw new ArgumentException("table");
        double nInst = GetSettings().Installments;
        var emps = GetEmployees();
        var byMonth = new SortedDictionary<int, Dictionary<long, Row>>();
        foreach (var r in Db.Query($"SELECT * FROM {table} WHERE year*100+month <= ? ORDER BY year, month", y * 100 + m))
        {
            int key = (int)(r.Int("year") * 100 + r.Int("month"));
            if (!byMonth.TryGetValue(key, out var d)) byMonth[key] = d = new Dictionary<long, Row>();
            d[r.Int("employee_id")] = r;
        }
        int cy = y, cm = m;
        if (byMonth.Count > 0) { int first = byMonth.Keys.First(); cy = first / 100; cm = first % 100; }

        var carry = new Dictionary<long, (double, double?)>();
        var rows = new List<InstRow>();
        while (cy * 100 + cm <= y * 100 + m)
        {
            byMonth.TryGetValue(cy * 100 + cm, out var saved);
            rows = InstallmentMonth(emps, saved ?? new Dictionary<long, Row>(), carry, nInst);
            carry = rows.Where(r => r.Balance > 0.005).ToDictionary(r => r.Emp.Id, r => (r.Balance, (double?)r.NextInstallment));
            (cy, cm) = NextMonth(cy, cm);
        }
        return new InstSheet
        {
            Rows = rows, Installments = nInst, HasData = byMonth.Count > 0,
            TPrevBalance = rows.Sum(r => N(r.PrevBalance)), TPrevInstallment = rows.Sum(r => N(r.PrevInstallment)),
            TGranted = rows.Sum(r => N(r.Granted)), TTotal = rows.Sum(r => r.Total), TManual = rows.Sum(r => N(r.Manual)),
            TAuto = rows.Sum(r => r.Auto), TDeduction = rows.Sum(r => r.Deduction), TBalance = rows.Sum(r => r.Balance),
            TNext = rows.Sum(r => r.NextInstallment),
        };
    }

    // ---------------------------------------------------------------- payroll
    public static PaySheet PayrollSheet(int y, int m)
    {
        var s = GetSettings();
        var emps = GetEmployees();
        var inputs = PayrollInputs(y, m, emps);
        var att = LoadAttendance(y, m);
        var weekly = WeeklySheetFor(y, m).Rows.ToDictionary(r => r.Emp.Id, r => r.Total);
        var fest = InstallmentSheet(y, m, "festival_advance").Rows.ToDictionary(r => r.Emp.Id, r => r.Deduction);
        var loan = InstallmentSheet(y, m, "loans").Rows.ToDictionary(r => r.Emp.Id, r => r.Deduction);

        var sheet = new PaySheet { Settings = s };
        var t = sheet.Totals;
        foreach (var e in emps)
        {
            var pi = inputs[e.Id];
            var days = att.TryGetValue(e.Id, out var dd) ? dd : new Dictionary<int, double?[]>();
            var tot = EmployeeTotals(days, s.OverKgLimit);
            double workDays = tot.PluckingDay + tot.FieldWork + tot.OtherWork;
            double gross, allowance;
            if (pi.Fixed != null)
            {
                // fixed monthly salary: gross is the fixed amount whatever the days worked; allowance is a manual lump sum
                gross = N(pi.Fixed);
                allowance = N(pi.Allow);
            }
            else
            {
                gross = workDays * N(pi.Wage);
                allowance = workDays * N(pi.Allow);
            }
            double epf8 = e.IsEpf ? gross * s.EpfEmployeeRate : 0.0;
            double basic = gross - epf8;
            double overKg = s.OverKgRate * tot.OverKgUnits;
            double earnings = basic + allowance + overKg;
            double w = weekly[e.Id], f = fest[e.Id], l = loan[e.Id];
            double deductions = w + f + l;
            bool applies = pi.Flag == "Y";
            var r = new PayRow
            {
                Emp = e, Wage = pi.Wage, Fixed = pi.Fixed, Allow = pi.Allow, Flag = pi.Flag, WorkDays = workDays, Gross = gross,
                Epf8 = epf8, Basic = basic, Allowance = allowance, OverKg = overKg, Earnings = earnings, Weekly = w, Festival = f,
                Loans = l, Deductions = deductions, Net = earnings - deductions,
                Epf12 = applies ? gross * s.EpfEmployerRate : 0.0,
                Epf20 = applies ? gross * (s.EpfEmployeeRate + s.EpfEmployerRate) : 0.0,
                Etf = applies ? gross * s.EtfRate : 0.0,
            };
            sheet.Rows.Add(r);
            t.WorkDays += r.WorkDays; t.Gross += r.Gross; t.Epf8 += r.Epf8; t.Basic += r.Basic; t.Allowance += r.Allowance;
            t.OverKg += r.OverKg; t.Earnings += r.Earnings; t.Weekly += r.Weekly; t.Festival += r.Festival; t.Loans += r.Loans;
            t.Deductions += r.Deductions; t.Net += r.Net; t.Epf12 += r.Epf12; t.Epf20 += r.Epf20; t.Etf += r.Etf;
        }
        return sheet;
    }

    // ---------------------------------------------------------------- ledger
    /// <summary>Category names by kind. "Owner" categories are the owner's personal costs: they never appear in the estate ledger.</summary>
    public static (List<string> Income, List<string> Expense, List<string> Owner) LedgerCategories()
    {
        List<string> Names(string kind) =>
            Db.Query("SELECT name FROM ledger_categories WHERE kind=? ORDER BY sort_order, id", kind).Select(r => r.Str("name") ?? "").ToList();
        return (Names("Income"), Names("Expense"), Names("Owner"));
    }

    public static string EntryKind(string? category, IEnumerable<string> incomeNames, IEnumerable<string>? ownerNames = null)
    {
        if (string.IsNullOrWhiteSpace(category)) return "";
        var c = category.Trim().ToLowerInvariant();
        if (incomeNames.Any(x => x.Trim().ToLowerInvariant() == c)) return "Income";
        if (ownerNames != null && ownerNames.Any(x => x.Trim().ToLowerInvariant() == c)) return "Owner";
        return "Expense";
    }

    public static LedgerSheet LedgerSheetFor(int y, int m)
    {
        var first = new DateTime(y, m, 1);
        var last = new DateTime(y, m, DaysIn(y, m));
        var (incNames, expNames, ownNames) = LedgerCategories();
        var entries = Db.Query("SELECT * FROM ledger_entries WHERE entry_date >= ? AND entry_date <= ?", Iso(first), Iso(last));

        double SumFor(string cat)
        {
            var c = cat.Trim().ToLowerInvariant();
            return entries.Where(e => (e.Str("category") ?? "").Trim().ToLowerInvariant() == c).Sum(e => N(e.Dbl("amount")));
        }

        var sheet = new LedgerSheet();
        foreach (var x in incNames) sheet.Income.Add(new LedgerLine { Name = x, Amount = SumFor(x), Source = "Manual" });
        sheet.TotalIncome = sheet.Income.Sum(r => r.Amount);

        var pay = PayrollSheet(y, m);
        var t = pay.Totals;
        double netEpf = pay.Rows.Where(r => r.Emp!.IsEpf).Sum(r => r.Net);
        double netNon = pay.Rows.Where(r => !r.Emp!.IsEpf).Sum(r => r.Net);
        double fest = InstallmentSheet(y, m, "festival_advance").TGranted;
        double loans = InstallmentSheet(y, m, "loans").TGranted;
        sheet.Expense.Add(new LedgerLine { Name = "EPF / ETF Employees Salary (net)", Amount = netEpf, Source = "Auto" });
        sheet.Expense.Add(new LedgerLine { Name = "Non-EPF Employees Salary (net)", Amount = netNon, Source = "Auto" });
        sheet.Expense.Add(new LedgerLine { Name = "Weekly Advance Paid", Amount = t.Weekly, Source = "Auto" });
        sheet.Expense.Add(new LedgerLine { Name = "Festival Advance Granted", Amount = fest, Source = "Auto" });
        sheet.Expense.Add(new LedgerLine { Name = "Loans Granted", Amount = loans, Source = "Auto" });
        sheet.Expense.Add(new LedgerLine { Name = "EPF Contribution (8% + 12%)", Amount = t.Epf8 + t.Epf12, Source = "Auto" });
        sheet.Expense.Add(new LedgerLine { Name = "ETF Contribution (3%)", Amount = t.Etf, Source = "Auto" });
        double listed = 0;
        foreach (var x in expNames)
        {
            double a = SumFor(x);
            listed += a;
            sheet.Expense.Add(new LedgerLine { Name = x, Amount = a, Source = "Manual" });
        }
        var incLow = incNames.Select(x => x.Trim().ToLowerInvariant()).ToHashSet();
        var ownLow = ownNames.Select(x => x.Trim().ToLowerInvariant()).ToHashSet();
        sheet.Owner = entries.Where(e => ownLow.Contains((e.Str("category") ?? "").Trim().ToLowerInvariant())).Sum(e => N(e.Dbl("amount")));
        double allExpenseEntries = entries
            .Where(e => (e.Str("category") ?? "").Trim().Length > 0 && !incLow.Contains((e.Str("category") ?? "").Trim().ToLowerInvariant())
                        && !ownLow.Contains((e.Str("category") ?? "").Trim().ToLowerInvariant()))
            .Sum(e => N(e.Dbl("amount")));
        sheet.Expense.Add(new LedgerLine { Name = "Other / Unlisted Expenses (typed categories)", Amount = allExpenseEntries - listed, Source = "Manual" });
        sheet.TotalExpense = sheet.Expense.Sum(r => r.Amount);
        sheet.Net = sheet.TotalIncome - sheet.TotalExpense;
        return sheet;
    }

    public static List<LedgerEntry> LedgerEntries(int y, int m)
    {
        var (incNames, _, ownNames) = LedgerCategories();
        string first = Iso(new DateTime(y, m, 1)), last = Iso(new DateTime(y, m, DaysIn(y, m)));
        return Db.Query("SELECT * FROM ledger_entries ORDER BY entry_date, id").Select(r =>
        {
            var date = r.Str("entry_date");
            return new LedgerEntry
            {
                Id = r.Int("id"), Date = date, Category = r.Str("category"), Description = r.Str("description"), Amount = r.Dbl("amount"),
                Kind = EntryKind(r.Str("category"), incNames, ownNames),
                InMonth = !string.IsNullOrEmpty(date) && string.CompareOrdinal(first, date) <= 0 && string.CompareOrdinal(date, last) <= 0,
            };
        }).ToList();
    }
}
