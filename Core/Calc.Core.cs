using System.Text.RegularExpressions;

namespace TeaEstate;

// ---------------------------------------------------------------- small data classes
public class Emp
{
    public long Id;
    public string? IndexNo, EpfNo;
    public string Name = "";
    public double? Wage, Allowance;
    public string EpfEtf = "N";
    public bool IsEpf => !string.IsNullOrEmpty(EpfNo);
}

public class Settings
{
    public string EstateName = "Tea Estate";
    public double EpfEmployeeRate, EpfEmployerRate, EtfRate, OverKgLimit, OverKgRate, Installments = 10;
}

public class DayTot { public double PluckingDay, PluckingKgs, FieldWork, OtherWork, Avg; }
public class EmpTotals : DayTot { public double OverKgUnits; }
public record PayIn(double? Wage, double? Allow, string Flag, double? Fixed);

public class AttRow { public Emp Emp = null!; public Dictionary<int, double?[]> Days = new(); public EmpTotals Tot = null!; }
public class AttSheet
{
    public List<AttRow> Rows = new();
    public Dictionary<int, DayTot> DayTotals = new();
    public DayTot Grand = new();
    public int NDays;
}

public class DistCat
{
    public long Id; public string Code = "", Name = ""; public bool Builtin;
    public override string ToString() => Name;
}
public class DistCell { public string Codes = "", Auto = ""; }
public class DistRow { public Emp Emp = null!; public Dictionary<int, DistCell> Cells = new(); public int Days; }
public class DistSummary
{
    public Dictionary<string, Dictionary<int, int>> CatDay = new();
    public Dictionary<int, int> DayTotal = new();
    public Dictionary<string, int> CatEmps = new(), CatDays = new();
    public int TotalEmps, TotalDays;
}
public class DistSheet
{
    public List<DistCat> Cats = new();
    public List<DistRow> Rows = new();
    public DistSummary Summary = new();
    public int NDays;
    public string? Pluck;
}

public class PluckDay { public int Day; public DateTime Date; public string Weekday = ""; public double Pluckers, Kgs, Avg; public double? ToDate; }
public class PluckSheet
{
    public List<PluckDay> Rows = new();
    public double TotalKg, TotalPluckers, Avg, ToDate;
    public int DaysPlucked;
    public PluckDay? Last, Best;
}

public class ExpCol { public string Key = "", Name = ""; public double Total, Share; }
public class ExpDay { public int Day; public DateTime Date; public string Weekday = ""; public Dictionary<string, double> Costs = new(); public double Total, Running; }
public class ExpSheet
{
    public List<ExpDay> Rows = new();
    public List<ExpCol> Cols = new();
    public Dictionary<string, double> Totals = new();
    public double Grand, Plucking, OtherWorks, Fixed, AvgDay;
    public int DaysSpent;
    public string PluckKey = "";
    public ExpDay? Last;
}

public class FacDay { public int Day; public DateTime Date; public string Weekday = ""; public double Estate; public double? Factory, Diff; public string? Remarks; }
public class FacSheet { public List<FacDay> Rows = new(); public double TotalEstate, TotalFactory, TotalDiff, AvgSupply; public int DaysSupplied; }

public static partial class Calc
{
    public const int Weeks = 5, Pickings = 10;
    public static readonly string[] Species = { "Mahogany", "Teak", "Nadun", "Other" };
    public static readonly string[] Conditions = { "Good", "Fair", "Poor", "Damaged" };
    public static readonly string[] Fields = { "plucking_day", "plucking_kgs", "field_work", "other_work" };
    public static readonly string[] Months =
        { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

    /// <summary>Excel N(): blank -> 0.</summary>
    public static double N(double? x) => x ?? 0;

    /// <summary>Excel ROUND(x, 2): half away from zero.</summary>
    public static double Round2(double x) => (double)Math.Round((decimal)x, 2, MidpointRounding.AwayFromZero);

    public static int DaysIn(int y, int m) => DateTime.DaysInMonth(y, m);
    public static (int, int) PrevMonth(int y, int m) => m == 1 ? (y - 1, 12) : (y, m - 1);
    public static (int, int) NextMonth(int y, int m) => m == 12 ? (y + 1, 1) : (y, m + 1);
    public static string Wd(int y, int m, int d) => new DateTime(y, m, d).ToString("ddd", CultureInfo.InvariantCulture);
    public static string Iso(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // ---------------------------------------------------------------- settings / employees
    public static Settings GetSettings()
    {
        var s = new Dictionary<string, string?>();
        foreach (var r in Db.Query("SELECT key, value FROM settings")) s[r.Str("key")!] = r.Str("value");
        double D(string k) =>
            s.TryGetValue(k, out var v) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0;
        var o = new Settings
        {
            EstateName = s.TryGetValue("estate_name", out var en) && !string.IsNullOrWhiteSpace(en) ? en : "Tea Estate",
            EpfEmployeeRate = D("epf_employee_rate"), EpfEmployerRate = D("epf_employer_rate"), EtfRate = D("etf_rate"),
            OverKgLimit = D("over_kg_limit"), OverKgRate = D("over_kg_rate"), Installments = D("installments"),
        };
        if (o.Installments == 0) o.Installments = 10;
        return o;
    }

    public static List<Emp> GetEmployees() =>
        Db.Query("SELECT * FROM employees ORDER BY sort_order, id").Select(r => new Emp
        {
            Id = r.Int("id"), IndexNo = r.Str("index_no"), EpfNo = r.Str("epf_no"), Name = r.Str("name") ?? "",
            Wage = r.Dbl("wage_per_day"), Allowance = r.Dbl("attendance_allowance"),
            EpfEtf = string.IsNullOrEmpty(r.Str("epf_etf")) ? "N" : r.Str("epf_etf")!,
        }).ToList();

    /// <summary>Wage / allowance / EPF-ETF flag for the month: the month's own values, else the latest earlier month, else the employee defaults.</summary>
    public static Dictionary<long, PayIn> PayrollInputs(int year, int month, List<Emp> emps)
    {
        int ym = year * 100 + month;
        var latest = new Dictionary<long, Row>();
        foreach (var r in Db.Query("SELECT * FROM payroll_inputs WHERE year*100+month <= ? ORDER BY year*100+month DESC", ym))
            latest.TryAdd(r.Int("employee_id"), r);
        var o = new Dictionary<long, PayIn>();
        foreach (var e in emps)
        {
            if (latest.TryGetValue(e.Id, out var r))
            {
                var allow = r.Dbl("attendance_allowance");
                var fixedSal = r.Dbl("fixed_salary");
                // fixed-salary workers: the allowance is a one-month amount, never carried over
                if (fixedSal != null && r.Int("year") * 100 + r.Int("month") != ym) allow = null;
                var flag = r.Str("epf_etf");
                o[e.Id] = new PayIn(r.Dbl("wage_per_day"), allow, string.IsNullOrEmpty(flag) ? "N" : flag, fixedSal);
            }
            else o[e.Id] = new PayIn(e.Wage, e.Allowance, e.EpfEtf, null);
        }
        return o;
    }

    // ---------------------------------------------------------------- attendance
    public static Att LoadAttendance(int y, int m)
    {
        var att = new Att();
        foreach (var r in Db.Query("SELECT * FROM attendance WHERE year=? AND month=?", y, m))
        {
            long id = r.Int("employee_id");
            if (!att.TryGetValue(id, out var days)) att[id] = days = new Dictionary<int, double?[]>();
            days[(int)r.Int("day")] = new[] { r.Dbl("plucking_day"), r.Dbl("plucking_kgs"), r.Dbl("field_work"), r.Dbl("other_work") };
        }
        return att;
    }

    /// <summary>sum over days of max(kg - limit * plucking_day, 0)</summary>
    public static double OverKgUnits(Dictionary<int, double?[]> days, double limit, int first = 1, int last = 31)
    {
        double total = 0;
        foreach (var (d, v) in days)
        {
            if (d < first || d > last) continue;
            double extra = N(v[1]) - limit * N(v[0]);
            if (extra > 0) total += extra;
        }
        return total;
    }

    public static EmpTotals EmployeeTotals(Dictionary<int, double?[]> days, double limit)
    {
        double pd = days.Values.Sum(v => N(v[0])), kg = days.Values.Sum(v => N(v[1]));
        double fw = days.Values.Sum(v => N(v[2])), ow = days.Values.Sum(v => N(v[3]));
        return new EmpTotals
        {
            PluckingDay = pd, PluckingKgs = kg, FieldWork = fw, OtherWork = ow,
            Avg = pd != 0 ? kg / pd : 0, OverKgUnits = OverKgUnits(days, limit),
        };
    }

    public static Dictionary<int, DayTot> DayTotals(Att att, int y, int m)
    {
        var o = new Dictionary<int, DayTot>();
        for (int d = 1; d <= DaysIn(y, m); d++)
        {
            var t = new double[4];
            foreach (var days in att.Values)
                if (days.TryGetValue(d, out var v))
                    for (int i = 0; i < 4; i++) t[i] += N(v[i]);
            o[d] = new DayTot { PluckingDay = t[0], PluckingKgs = t[1], FieldWork = t[2], OtherWork = t[3], Avg = t[0] != 0 ? t[1] / t[0] : 0 };
        }
        return o;
    }

    public static AttSheet AttendanceSheet(int y, int m)
    {
        var s = GetSettings();
        var att = LoadAttendance(y, m);
        var sheet = new AttSheet { NDays = DaysIn(y, m) };
        foreach (var e in GetEmployees())
        {
            var days = att.TryGetValue(e.Id, out var dd) ? dd : new Dictionary<int, double?[]>();
            sheet.Rows.Add(new AttRow { Emp = e, Days = days, Tot = EmployeeTotals(days, s.OverKgLimit) });
        }
        sheet.DayTotals = DayTotals(att, y, m);
        var g = sheet.Grand;
        g.PluckingDay = sheet.Rows.Sum(r => r.Tot.PluckingDay);
        g.PluckingKgs = sheet.Rows.Sum(r => r.Tot.PluckingKgs);
        g.FieldWork = sheet.Rows.Sum(r => r.Tot.FieldWork);
        g.OtherWork = sheet.Rows.Sum(r => r.Tot.OtherWork);
        g.Avg = g.PluckingDay != 0 ? g.PluckingKgs / g.PluckingDay : 0;
        return sheet;
    }

    // ---------------------------------------------------------------- work distribution
    /// <summary>'wd, pr' -> [WD, PR] (comma / space / slash / plus / semicolon separators).</summary>
    public static List<string> SplitCodes(string? text) =>
        Regex.Split((text ?? "").ToUpperInvariant(), @"[,\s/+;]+").Where(t => t.Length > 0).ToList();

    public static List<DistCat> WorkCategories() =>
        Db.Query("SELECT * FROM work_categories ORDER BY sort_order, id").Select(r => new DistCat
        { Id = r.Int("id"), Code = r.Str("code") ?? "", Name = r.Str("name") ?? "", Builtin = r.Int("builtin") != 0 }).ToList();

    private static Dictionary<(long, int), string> SavedDistribution(int y, int m)
    {
        var o = new Dictionary<(long, int), string>();
        foreach (var r in Db.Query("SELECT * FROM work_distribution WHERE year=? AND month=?", y, m))
            o[(r.Int("employee_id"), (int)r.Int("day"))] = r.Str("codes") ?? "";
        return o;
    }

    /// <summary>Which work each employee did each day. A blank cell counts as Plucking when Attendance shows a plucking day.</summary>
    public static DistSheet DistributionSheet(int y, int m)
    {
        int nd = DaysIn(y, m);
        var cats = WorkCategories();
        var known = cats.Select(c => c.Code).ToHashSet();
        string? pluck = cats.FirstOrDefault(c => c.Builtin)?.Code;
        var att = LoadAttendance(y, m);
        var saved = SavedDistribution(y, m);

        var sum = new DistSummary();
        var catPeople = new Dictionary<string, HashSet<long>>();
        foreach (var c in cats)
        {
            sum.CatDay[c.Code] = Enumerable.Range(1, nd).ToDictionary(d => d, _ => 0);
            catPeople[c.Code] = new HashSet<long>();
        }
        for (int d = 1; d <= nd; d++) sum.DayTotal[d] = 0;

        var everybody = new HashSet<long>();
        var sheet = new DistSheet { Cats = cats, NDays = nd, Pluck = pluck };
        foreach (var e in GetEmployees())
        {
            var row = new DistRow { Emp = e };
            for (int d = 1; d <= nd; d++)
            {
                string text = saved.TryGetValue((e.Id, d), out var t) ? t : "";
                var codes = SplitCodes(text).Where(known.Contains).ToList();
                string auto = "";
                double pd = att.TryGetValue(e.Id, out var ed) && ed.TryGetValue(d, out var v) ? N(v[0]) : 0;
                if (codes.Count == 0 && pluck != null && pd > 0) { codes = new List<string> { pluck }; auto = pluck; }
                row.Cells[d] = new DistCell { Codes = text, Auto = auto };
                if (codes.Count > 0)
                {
                    row.Days++;
                    sum.DayTotal[d]++;
                    everybody.Add(e.Id);
                    foreach (var c in codes.Distinct())
                    {
                        sum.CatDay[c][d]++;
                        catPeople[c].Add(e.Id);
                    }
                }
            }
            sheet.Rows.Add(row);
        }
        foreach (var c in cats)
        {
            sum.CatEmps[c.Code] = catPeople[c.Code].Count;
            sum.CatDays[c.Code] = sum.CatDay[c.Code].Values.Sum();
        }
        sum.TotalEmps = everybody.Count;
        sum.TotalDays = sum.DayTotal.Values.Sum();
        sheet.Summary = sum;
        return sheet;
    }

    // ---------------------------------------------------------------- plucking kgs
    public static PluckSheet PluckingSheet(int y, int m)
    {
        var dtot = DayTotals(LoadAttendance(y, m), y, m);
        var sheet = new PluckSheet();
        double running = 0;
        bool started = false;
        for (int d = 1; d <= DaysIn(y, m); d++)
        {
            double kg = dtot[d].PluckingKgs, pd = dtot[d].PluckingDay;
            running += kg;
            started = started || kg > 0 || pd > 0;
            sheet.Rows.Add(new PluckDay
            {
                Day = d, Date = new DateTime(y, m, d), Weekday = Wd(y, m, d), Pluckers = pd, Kgs = kg,
                ToDate = started ? running : null, Avg = pd != 0 ? kg / pd : 0,
            });
        }
        var worked = sheet.Rows.Where(r => r.Kgs > 0).ToList();
        sheet.TotalKg = sheet.Rows.Sum(r => r.Kgs);
        sheet.TotalPluckers = sheet.Rows.Sum(r => r.Pluckers);
        sheet.Avg = sheet.TotalPluckers != 0 ? sheet.TotalKg / sheet.TotalPluckers : 0;
        sheet.DaysPlucked = worked.Count;
        sheet.Last = worked.Count > 0 ? worked[^1] : null;
        sheet.Best = worked.Count > 0 ? worked.MaxBy(r => r.Kgs) : null;
        sheet.ToDate = sheet.Last?.ToDate ?? 0;
        return sheet;
    }

    // ---------------------------------------------------------------- running expenditure
    /// <summary>Wage cost of each day by work, with the running total.
    /// Plucking = days x (wage+allowance) + over-kg pay; other work is charged to the Distribution work(s) (shared equally),
    /// or to "Other Work (not distributed)"; fixed-salary staff are spread evenly over the days.</summary>
    public static ExpSheet RunningExpenditure(int y, int m)
    {
        var s = GetSettings();
        var emps = GetEmployees();
        var inputs = PayrollInputs(y, m, emps);
        var att = LoadAttendance(y, m);
        int nd = DaysIn(y, m);
        var cats = WorkCategories();
        var known = cats.Select(c => c.Code).ToHashSet();
        string pluck = cats.FirstOrDefault(c => c.Builtin)?.Code ?? "PL";
        var saved = SavedDistribution(y, m);

        var cols = new List<ExpCol>();
        cols.AddRange(cats.Where(c => c.Builtin).Select(c => new ExpCol { Key = c.Code, Name = c.Name }));
        cols.AddRange(cats.Where(c => !c.Builtin).Select(c => new ExpCol { Key = c.Code, Name = c.Name }));
        cols.Add(new ExpCol { Key = "_un", Name = "Other Work (not distributed)" });
        if (emps.Any(e => inputs[e.Id].Fixed != null)) cols.Add(new ExpCol { Key = "_fx", Name = "Fixed Salary Staff" });
        var keys = cols.Select(c => c.Key).ToList();

        var cost = new Dictionary<int, Dictionary<string, double>>();
        for (int d = 1; d <= nd; d++) cost[d] = keys.ToDictionary(k => k, _ => 0.0);

        foreach (var e in emps)
        {
            var pi = inputs[e.Id];
            if (pi.Fixed != null)
            {
                for (int d = 1; d <= nd; d++) cost[d]["_fx"] += (N(pi.Fixed) + N(pi.Allow)) / nd;
                continue;
            }
            double rate = N(pi.Wage) + N(pi.Allow);
            if (!att.TryGetValue(e.Id, out var days)) continue;
            foreach (var (d, v) in days)
            {
                if (!cost.ContainsKey(d)) continue;
                double pd = N(v[0]), kg = N(v[1]);
                double extra = Math.Max(0.0, kg - s.OverKgLimit * pd);
                cost[d][pluck] += pd * rate + s.OverKgRate * extra;
                double other = N(v[2]) + N(v[3]);
                if (other != 0)
                {
                    var codes = SplitCodes(saved.TryGetValue((e.Id, d), out var t) ? t : "")
                        .Distinct().Where(c => known.Contains(c) && c != pluck).ToList();
                    if (codes.Count > 0)
                        foreach (var c in codes) cost[d][c] += other * rate / codes.Count;
                    else cost[d]["_un"] += other * rate;
                }
            }
        }

        var sheet = new ExpSheet { Cols = cols, PluckKey = pluck };
        double running = 0;
        var totals = keys.ToDictionary(k => k, _ => 0.0);
        for (int d = 1; d <= nd; d++)
        {
            double dayTotal = cost[d].Values.Sum();
            running += dayTotal;
            foreach (var k in keys) totals[k] += cost[d][k];
            sheet.Rows.Add(new ExpDay { Day = d, Date = new DateTime(y, m, d), Weekday = Wd(y, m, d), Costs = cost[d], Total = dayTotal, Running = running });
        }
        double grand = running;
        foreach (var c in cols)
        {
            c.Total = totals[c.Key];
            c.Share = grand != 0 ? totals[c.Key] / grand * 100 : 0;
        }
        sheet.Totals = totals;
        sheet.Grand = grand;
        sheet.Plucking = totals.GetValueOrDefault(pluck);
        sheet.Fixed = totals.GetValueOrDefault("_fx");
        sheet.OtherWorks = grand - sheet.Plucking - sheet.Fixed;
        sheet.DaysSpent = sheet.Rows.Count(r => r.Total > 0);
        sheet.AvgDay = sheet.DaysSpent != 0 ? grand / sheet.DaysSpent : 0;
        sheet.Last = sheet.Rows.LastOrDefault(r => r.Total > 0);
        return sheet;
    }

    // ---------------------------------------------------------------- factory weigh
    public static FacSheet FactorySheet(int y, int m)
    {
        var dtot = DayTotals(LoadAttendance(y, m), y, m);
        var saved = Db.Query("SELECT * FROM factory_weights WHERE year=? AND month=?", y, m).ToDictionary(r => (int)r.Int("day"));
        var sheet = new FacSheet();
        for (int d = 1; d <= DaysIn(y, m); d++)
        {
            double est = dtot[d].PluckingKgs;
            saved.TryGetValue(d, out var r);
            double? w = r?.Dbl("weight_kg");
            double? diff = w != null ? w - est : null;
            sheet.Rows.Add(new FacDay { Day = d, Date = new DateTime(y, m, d), Weekday = Wd(y, m, d), Estate = est, Factory = w, Diff = diff, Remarks = r?.Str("remarks") });
            sheet.TotalEstate += est;
            sheet.TotalFactory += N(w);
            if (diff != null) sheet.TotalDiff += diff.Value;
            if (N(w) > 0) sheet.DaysSupplied++;
        }
        sheet.AvgSupply = sheet.DaysSupplied != 0 ? sheet.TotalFactory / sheet.DaysSupplied : 0;
        return sheet;
    }
}
