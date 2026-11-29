namespace TeaEstate;

public class CocoPicking { public int No; public string? Date, Picker; public double? Price, Charge; }
public class CocoRow
{
    public long TreeNo;
    public Dictionary<int, double?> Nuts = new();
    public double? Manual;
    public string? Remarks;
    public double TotalNuts, Amount, Times, Auto, Final, Net;
}
public class CocoPer { public double Nuts, Climbed, Charge; }
public class CocoTotals
{
    public int Trees;
    public double Nuts, Amount, Times, Auto, Manual, Charge, AvgNuts, Net;
    public Dictionary<int, CocoPer> PerPicking = new();
}
public class CocoSheet { public List<CocoPicking> Pickings = new(); public List<CocoRow> Rows = new(); public CocoTotals Totals = new(); }

public class HarvestLine { public long Id; public string? Date, Remarks; public double? Quantity, Price; public double Amount; }
public class CropInfo
{
    public long Id; public string Name = ""; public double? Trees; public string? Unit;
    public List<HarvestLine> Lines = new();
    public double Qty, Amount, AvgPerTree, AvgPrice;
}
public class CropsSheet { public List<CropInfo> Crops = new(); public double Total; }

public class TreeLine { public long Id; public string? Species, Variety, Location, Condition, Remarks; public double? Trees, Height; }
public class TreeSummary { public string Species = ""; public double Trees, AvgHeight, Tallest; public Dictionary<string, double> ByCondition = new(); }
public class TreesSheet { public List<TreeLine> Lines = new(); public List<TreeSummary> Summary = new(); public double TotalTrees; public Dictionary<string, double> TotalByCondition = new(); }

public class DashData
{
    public int Employees, Epf, Casual, Pluckers, FieldEmps, OtherEmps, DaysSupplied;
    public double Kgs, AvgKg, FactoryKg, WorkDays, Difference;
    public AttSheet Att = null!;
    public FacSheet Fac = null!;
    public PluckSheet Pluck = null!;
    public ExpSheet Exp = null!;
}

public static partial class Calc
{
    // ---------------------------------------------------------------- coconut
    public static List<CocoPicking> CocoPickings() =>
        Db.Query("SELECT * FROM coconut_pickings ORDER BY picking_no").Select(r => new CocoPicking
        { No = (int)r.Int("picking_no"), Date = r.Str("picking_date"), Price = r.Dbl("price_per_nut"), Charge = r.Dbl("charge_per_tree"), Picker = r.Str("picker") }).ToList();

    public static CocoSheet CoconutSheet()
    {
        var pickings = CocoPickings();
        var harvest = new Dictionary<long, Dictionary<int, double?>>();
        foreach (var r in Db.Query("SELECT * FROM coconut_harvest"))
        {
            long t = r.Int("tree_no");
            if (!harvest.TryGetValue(t, out var d)) harvest[t] = d = new Dictionary<int, double?>();
            d[(int)r.Int("picking_no")] = r.Dbl("nuts");
        }
        var sheet = new CocoSheet { Pickings = pickings };
        foreach (var t in Db.Query("SELECT * FROM coconut_trees ORDER BY tree_no"))
        {
            long no = t.Int("tree_no");
            sheet.Rows.Add(CocoRowFor(no, t.Dbl("manual_charge"), t.Str("remarks"),
                harvest.TryGetValue(no, out var h) ? h : new Dictionary<int, double?>(), pickings));
        }
        sheet.Totals = CocoTotalsFor(sheet.Rows, pickings);
        return sheet;
    }

    public static CocoRow CocoRowFor(long treeNo, double? manual, string? remarks, Dictionary<int, double?> nuts, List<CocoPicking> pickings)
    {
        double NutsAt(CocoPicking p) => nuts.TryGetValue(p.No, out var v) ? N(v) : 0;
        double auto = pickings.Where(p => NutsAt(p) > 0).Sum(p => N(p.Charge));
        double final = manual ?? auto;
        double amount = pickings.Sum(p => NutsAt(p) * N(p.Price));
        return new CocoRow
        {
            TreeNo = treeNo, Nuts = nuts, Manual = manual, Remarks = remarks,
            TotalNuts = pickings.Sum(p => NutsAt(p)), Amount = amount, Times = pickings.Count(p => NutsAt(p) > 0),
            Auto = auto, Final = final, Net = amount - final,
        };
    }

    public static CocoTotals CocoTotalsFor(List<CocoRow> rows, List<CocoPicking> pickings)
    {
        var t = new CocoTotals
        {
            Trees = rows.Count, Nuts = rows.Sum(r => r.TotalNuts), Amount = rows.Sum(r => r.Amount), Times = rows.Sum(r => r.Times),
            Auto = rows.Sum(r => r.Auto), Manual = rows.Sum(r => N(r.Manual)), Charge = rows.Sum(r => r.Final),
        };
        t.AvgNuts = t.Trees != 0 ? t.Nuts / t.Trees : 0;
        t.Net = t.Amount - t.Charge;
        foreach (var p in pickings)
        {
            double nuts = rows.Sum(r => r.Nuts.TryGetValue(p.No, out var v) ? N(v) : 0);
            double climbed = rows.Count(r => r.Nuts.TryGetValue(p.No, out var v) && N(v) > 0);
            t.PerPicking[p.No] = new CocoPer { Nuts = nuts, Climbed = climbed, Charge = climbed * N(p.Charge) };
        }
        return t;
    }

    // ---------------------------------------------------------------- other crops
    public static CropsSheet CropsSheetFor()
    {
        var sheet = new CropsSheet();
        foreach (var c in Db.Query("SELECT * FROM crops ORDER BY sort_order, id"))
        {
            var info = new CropInfo { Id = c.Int("id"), Name = c.Str("name") ?? "", Trees = c.Dbl("trees"), Unit = c.Str("unit") };
            foreach (var r in Db.Query("SELECT * FROM crop_harvests WHERE crop_id=? ORDER BY harvest_date, id", info.Id))
                info.Lines.Add(new HarvestLine
                {
                    Id = r.Int("id"), Date = r.Str("harvest_date"), Quantity = r.Dbl("quantity"), Price = r.Dbl("price"),
                    Remarks = r.Str("remarks"), Amount = N(r.Dbl("quantity")) * N(r.Dbl("price")),
                });
            info.Qty = info.Lines.Sum(l => N(l.Quantity));
            info.Amount = info.Lines.Sum(l => l.Amount);
            info.AvgPerTree = N(info.Trees) != 0 ? info.Qty / N(info.Trees) : 0;
            info.AvgPrice = info.Qty != 0 ? info.Amount / info.Qty : 0;
            sheet.Crops.Add(info);
            sheet.Total += info.Amount;
        }
        return sheet;
    }

    // ---------------------------------------------------------------- valuable trees
    public static TreesSheet TreesSheetFor()
    {
        var sheet = new TreesSheet();
        sheet.Lines = Db.Query("SELECT * FROM valuable_trees ORDER BY id").Select(r => new TreeLine
        {
            Id = r.Int("id"), Species = r.Str("species"), Variety = r.Str("variety"), Location = r.Str("location"),
            Trees = r.Dbl("trees"), Height = r.Dbl("height_ft"), Condition = r.Str("condition"), Remarks = r.Str("remarks"),
        }).ToList();
        foreach (var sp in Species)
        {
            var mine = sheet.Lines.Where(l => (l.Species ?? "") == sp).ToList();
            double count = mine.Sum(l => N(l.Trees));
            var row = new TreeSummary
            {
                Species = sp, Trees = count,
                AvgHeight = count != 0 ? mine.Sum(l => N(l.Trees) * N(l.Height)) / count : 0,
                Tallest = mine.Select(l => N(l.Height)).DefaultIfEmpty(0).Max(),
            };
            foreach (var c in Conditions) row.ByCondition[c] = mine.Where(l => (l.Condition ?? "") == c).Sum(l => N(l.Trees));
            sheet.Summary.Add(row);
        }
        sheet.TotalTrees = sheet.Summary.Sum(r => r.Trees);
        foreach (var c in Conditions) sheet.TotalByCondition[c] = sheet.Summary.Sum(r => r.ByCondition[c]);
        return sheet;
    }

    // ---------------------------------------------------------------- dashboard
    public static DashData Dashboard(int y, int m)
    {
        var emps = GetEmployees();
        var att = AttendanceSheet(y, m);
        var fac = FactorySheet(y, m);
        var tots = att.Rows.Select(r => r.Tot).ToList();
        return new DashData
        {
            Employees = emps.Count, Epf = emps.Count(e => e.IsEpf), Casual = emps.Count(e => !e.IsEpf),
            Pluckers = tots.Count(t => t.PluckingDay > 0), Kgs = att.Grand.PluckingKgs, AvgKg = att.Grand.Avg,
            FieldEmps = tots.Count(t => t.FieldWork > 0), OtherEmps = tots.Count(t => t.OtherWork > 0),
            FactoryKg = fac.TotalFactory, WorkDays = att.Grand.PluckingDay + att.Grand.FieldWork + att.Grand.OtherWork,
            DaysSupplied = fac.DaysSupplied, Difference = fac.TotalDiff,
            Att = att, Fac = fac, Pluck = PluckingSheet(y, m), Exp = RunningExpenditure(y, m),
        };
    }
}
