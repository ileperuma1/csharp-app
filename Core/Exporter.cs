using ClosedXML.Excel;

namespace TeaEstate;

/// <summary>Writes one month of the application to an Excel workbook (values, one sheet per page) - port of exports.py.</summary>
public static class Exporter
{
    private static readonly XLColor HeadFill = XLColor.FromHtml("#2F7D4F");

    private static void Put(IXLWorksheet ws, int row, int col, object? v)
    {
        if (v == null) return;
        var c = ws.Cell(row, col);
        switch (v)
        {
            case string s: if (s.Length > 0) c.Value = s; break;
            case double d: c.Value = d; break;
            case int i: c.Value = i; break;
            case long l: c.Value = l; break;
            case bool b: c.Value = b; break;
            case DateTime dt: c.Value = dt; break;
            default: c.Value = v.ToString() ?? ""; break;
        }
    }

    private static void PutRow(IXLWorksheet ws, int row, IList<object?> vals, bool bold = false, bool head = false)
    {
        for (int c = 0; c < vals.Count; c++)
        {
            Put(ws, row, c + 1, vals[c]);
            var cell = ws.Cell(row, c + 1);
            cell.Style.Font.FontName = "Arial";
            if (head)
            {
                cell.Style.Font.Bold = true;
                cell.Style.Font.FontColor = XLColor.White;
                cell.Style.Fill.BackgroundColor = HeadFill;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                cell.Style.Alignment.WrapText = true;
            }
            else if (bold) cell.Style.Font.Bold = true;
        }
    }

    private static void Title(IXLWorksheet ws, int row, string text)
    {
        if (text.Length == 0) return;
        var c = ws.Cell(row, 1);
        c.Value = text;
        c.Style.Font.Bold = true;
        c.Style.Font.FontSize = 13;
        c.Style.Font.FontName = "Arial";
    }

    private static object?[] Row(params object?[] v) => v;
    private static object?[] Cat(IEnumerable<object?> a, params object?[] more) => a.Concat(more).ToArray();

    /// <summary>Title, header row, data rows, optional total row. Returns the next free row.</summary>
    private static int Table(IXLWorksheet ws, string title, string[] headers, IEnumerable<object?[]> rows,
        object?[]? total = null, int start = 1, Dictionary<int, double>? widths = null)
    {
        Title(ws, start, title);
        PutRow(ws, start + 2, headers.Cast<object?>().ToList(), head: true);
        int r = start + 3;
        foreach (var row in rows) { PutRow(ws, r, row); r++; }
        if (total != null) { PutRow(ws, r, total, bold: true); r++; }
        for (int i = 1; i <= headers.Length; i++)
            ws.Column(i).Width = widths != null && widths.TryGetValue(i, out var w) ? w : 16;
        return r;
    }

    public static void Build(int year, int month, string path)
    {
        var s = Calc.GetSettings();
        string label = $"{year}-{month:00}";
        using var wb = new XLWorkbook();

        // ------------------------------------------------------------ Dashboard
        var d = Calc.Dashboard(year, month);
        var ownSheet = Calc.OwnerSheetFor(year, month);
        var ws = wb.Worksheets.Add("Dashboard");
        Table(ws, $"{s.EstateName} - DASHBOARD {label}", new[] { "Item", "Value" }, new[]
        {
            Row("Employees in Estate", d.Employees), Row("EPF Employees", d.Epf), Row("Casual Employees", d.Casual),
            Row("Plucking Employees (this month)", d.Pluckers), Row("Total Kgs Plucked (Estate)", d.Kgs),
            Row("Avg Kgs per Plucker per Day", Math.Round(d.AvgKg, 3)), Row("Field Work Employees", d.FieldEmps),
            Row("General Work Employees", d.OtherEmps), Row("TOTAL FACTORY WEIGHT (Kg)", d.FactoryKg),
            Row("Total Work Days (all employees)", d.WorkDays), Row("Days Supplied to Factory", d.DaysSupplied),
            Row("Factory vs Estate Difference (Kg)", d.Difference),
            Row("Running Expenditure - wages this month (Rs)", d.Exp.Grand), Row("Owner Expenditure this month (Rs)", ownSheet.TotalMonth),
        }, widths: new() { [1] = 38, [2] = 16 });

        // ------------------------------------------------------------ Attendance
        var att = d.Att;
        ws = wb.Worksheets.Add("Attendance");
        Title(ws, 1, $"MONTHLY ATTENDANCE {label}");
        ws.Cell(3, 1).Value = "Index No"; ws.Cell(3, 2).Value = "EPF No"; ws.Cell(3, 3).Value = "Name";
        string[] names = { "Plucking Day", "Plucking Kgs", "Field Work", "Other Work" };
        for (int day = 1; day <= att.NDays; day++)
        {
            int c0 = 4 + (day - 1) * 4;
            ws.Cell(3, c0).Value = $"{day} {Calc.Wd(year, month, day)}";
            ws.Range(3, c0, 3, c0 + 3).Merge();
            for (int k = 0; k < 4; k++) ws.Cell(4, c0 + k).Value = names[k];
        }
        int tc = 4 + att.NDays * 4;
        string[] totHeads = { "Total Plucking Day", "Total Plucking Kgs", "Total Field Work", "Total Other Work", "Avg Kgs per Plucking Day", "Total Work Days" };
        for (int k = 0; k < totHeads.Length; k++) ws.Cell(4, tc + k).Value = totHeads[k];
        foreach (int hr in new[] { 3, 4 })
            for (int c = 1; c <= tc + totHeads.Length - 1; c++)
            {
                var cell = ws.Cell(hr, c);
                cell.Style.Font.Bold = true; cell.Style.Font.FontColor = XLColor.White; cell.Style.Font.FontName = "Arial";
                cell.Style.Fill.BackgroundColor = HeadFill;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cell.Style.Alignment.WrapText = true;
            }
        int r = 5;
        foreach (var line in att.Rows)
        {
            Put(ws, r, 1, line.Emp.IndexNo); Put(ws, r, 2, line.Emp.EpfNo); Put(ws, r, 3, line.Emp.Name);
            foreach (var (day, vals) in line.Days)
                for (int k = 0; k < 4; k++) Put(ws, r, 4 + (day - 1) * 4 + k, vals[k]);
            var t = line.Tot;
            double[] tv = { t.PluckingDay, t.PluckingKgs, t.FieldWork, t.OtherWork, t.Avg, t.PluckingDay + t.FieldWork + t.OtherWork };
            for (int k = 0; k < tv.Length; k++) Put(ws, r, tc + k, tv[k]);
            r++;
        }
        ws.Cell(r, 3).Value = "TOTAL";
        ws.Cell(r, 3).Style.Font.Bold = true;
        for (int day = 1; day <= att.NDays; day++)
        {
            var dt = att.DayTotals[day];
            double[] dv = { dt.PluckingDay, dt.PluckingKgs, dt.FieldWork, dt.OtherWork };
            for (int k = 0; k < 4; k++) { Put(ws, r, 4 + (day - 1) * 4 + k, dv[k]); ws.Cell(r, 4 + (day - 1) * 4 + k).Style.Font.Bold = true; }
        }
        var g = att.Grand;
        double[] gv = { g.PluckingDay, g.PluckingKgs, g.FieldWork, g.OtherWork, g.Avg, g.PluckingDay + g.FieldWork + g.OtherWork };
        for (int k = 0; k < gv.Length; k++) { Put(ws, r, tc + k, gv[k]); ws.Cell(r, tc + k).Style.Font.Bold = true; }
        ws.Column(1).Width = 10; ws.Column(2).Width = 14; ws.Column(3).Width = 24;
        ws.SheetView.Freeze(4, 3);

        // ------------------------------------------------------------ Plucking Kgs
        var pk = d.Pluck;
        Table(wb.Worksheets.Add("Plucking Kgs"), $"PLUCKING KGS {label}",
            new[] { "Date", "Day", "Plucking Days (Pluckers)", "Day Total (Kg)", "To-date Total (Kg)", "Avg Kg per Plucker" },
            pk.Rows.Select(x => Row(Calc.Iso(x.Date), x.Weekday, x.Pluckers == 0 ? (object?)null : x.Pluckers, x.Kgs == 0 ? (object?)null : x.Kgs, x.ToDate, x.Avg == 0 ? (object?)null : x.Avg)),
            Row("MONTH TOTAL", "", pk.TotalPluckers, pk.TotalKg, pk.ToDate, pk.Avg), widths: new() { [1] = 14, [3] = 22 });

        // ------------------------------------------------------------ Running expenditure
        var ex = d.Exp;
        Table(wb.Worksheets.Add("Running Expenditure"), $"RUNNING EXPENDITURE (WAGES BY WORK) {label}",
            new[] { "Date", "Day" }.Concat(ex.Cols.Select(c => c.Name)).Concat(new[] { "Day Total", "Running Total (To Date)" }).ToArray(),
            ex.Rows.Select(x => Cat(new object?[] { Calc.Iso(x.Date), x.Weekday }.Concat(ex.Cols.Select(c => x.Costs[c.Key] == 0 ? (object?)null : x.Costs[c.Key])),
                x.Total == 0 ? (object?)null : x.Total, x.Running)),
            Cat(new object?[] { "MONTH TOTAL", "" }.Concat(ex.Cols.Select(c => (object?)c.Total)), ex.Grand, ex.Grand),
            widths: new() { [1] = 14 });

        // ------------------------------------------------------------ Distribution of field work
        var dist = Calc.DistributionSheet(year, month);
        var sm = dist.Summary;
        ws = wb.Worksheets.Add("Distribution");
        Title(ws, 1, $"DISTRIBUTION OF FIELD WORK {label}");
        var days = Enumerable.Range(1, dist.NDays).ToList();
        string[] dayHeads = days.Select(x => $"{x} {Calc.Wd(year, month, x)}").ToArray();
        var grid = dist.Rows.Select(line => Cat(
            new object?[] { line.Emp.IndexNo, line.Emp.Name }.Concat(days.Select(x =>
            {
                var cell = line.Cells[x];
                return (object?)(cell.Codes.Length > 0 ? cell.Codes : cell.Auto.Length > 0 ? cell.Auto : null);
            })), line.Days)).ToList();
        int end = Table(ws, "", new[] { "Index No", "Name" }.Concat(dayHeads).Concat(new[] { "Days Worked" }).ToArray(), grid,
            Cat(new object?[] { "", "Employees working that day" }.Concat(days.Select(x => (object?)sm.DayTotal[x])), sm.TotalDays),
            start: 2, widths: new() { [1] = 10, [2] = 28 });
        ws.Cell(2, 1).Value = "Works: " + string.Join("   ", dist.Cats.Select(c => $"{c.Code} = {c.Name}"));
        ws.Cell(2, 1).Style.Font.FontName = "Arial";
        Title(ws, end + 1, "WORK SUMMARY");
        PutRow(ws, end + 2, new object?[] { "Code", "Work", "Employees (month)", "Work days" }.Concat(dayHeads).ToList(), head: true);
        r = end + 3;
        foreach (var c in dist.Cats)
        {
            PutRow(ws, r, Cat(new object?[] { c.Code, c.Name, sm.CatEmps[c.Code], sm.CatDays[c.Code] }
                .Concat(days.Select(x => sm.CatDay[c.Code][x] == 0 ? (object?)null : sm.CatDay[c.Code][x]))));
            r++;
        }
        PutRow(ws, r, Cat(new object?[] { "", "Employees working that day", sm.TotalEmps, sm.TotalDays }.Concat(days.Select(x => (object?)sm.DayTotal[x]))), bold: true);
        for (int i = 3; i <= dist.NDays + 3; i++) ws.Column(i).Width = i > 4 ? 8 : 16;
        ws.Column(2).Width = 28;
        ws.SheetView.Freeze(4, 2);

        // ------------------------------------------------------------ Factory
        var f = d.Fac;
        Table(wb.Worksheets.Add("Factory Weigh"), $"GREEN LEAF SUPPLIED TO FACTORY {label}",
            new[] { "Day", "Date", "Weekday", "Estate Plucked (Kg)", "Factory Weight (Kg)", "Difference (Factory - Estate)", "Remarks" },
            f.Rows.Select(x => Row(x.Day, Calc.Iso(x.Date), x.Weekday, x.Estate, x.Factory, x.Diff, x.Remarks)),
            Row("TOTAL", "", "", f.TotalEstate, f.TotalFactory, f.TotalDiff, ""));

        // ------------------------------------------------------------ Weekly advance
        var w = Calc.WeeklySheetFor(year, month);
        var heads = new List<string> { "Index No", "EPF No", "Name", "Type" };
        for (int i = 1; i <= Calc.Weeks; i++)
        {
            var wk = w.Weeks[i - 1];
            string tag = $"Wk{i} " + (wk != null ? $"({wk.Date:dd MMM})" : "(-)");
            heads.Add(tag + " Auto"); heads.Add(tag + " Manual"); heads.Add(tag + " Paid");
        }
        heads.Add("Total Weekly Advance");
        var wrows = w.Rows.Select(x =>
        {
            var row = new List<object?> { x.Emp.IndexNo, x.Emp.EpfNo, x.Emp.Name, x.Type };
            foreach (var c in x.Cells) { row.Add(c.Auto); row.Add(c.Manual); row.Add(c.Paid); }
            row.Add(x.Total);
            return row.ToArray();
        });
        var wtot = new List<object?> { "", "", "TOTAL", "" };
        for (int i = 0; i < Calc.Weeks; i++) { wtot.Add(w.TotAuto[i]); wtot.Add(w.TotManual[i]); wtot.Add(w.TotPaid[i]); }
        wtot.Add(w.Total);
        Table(wb.Worksheets.Add("Weekly Advance"), $"WEEKLY ADVANCE {label}", heads.ToArray(), wrows, wtot.ToArray(), widths: new() { [3] = 24 });

        // ------------------------------------------------------------ Festival advance + loans
        foreach (var (title, table) in new[] { ("Festival Advance", "festival_advance"), ("Loans", "loans") })
        {
            var res = Calc.InstallmentSheet(year, month, table);
            Table(wb.Worksheets.Add(title), $"{title.ToUpperInvariant()} {label}",
                new[] { "Index No", "EPF No", "Name", "Previous Balance", "Previous Monthly Installment", "Granted This Month", "Total",
                        "Deduction (Manual)", "Deduction Total (This Month)", "Balance", "Installment From Next Month" },
                res.Rows.Select(x => Row(x.Emp.IndexNo, x.Emp.EpfNo, x.Emp.Name, x.PrevBalance, x.PrevInstallment, x.Granted, x.Total,
                    x.Manual, x.Deduction, x.Balance, x.NextInstallment)),
                Row("", "", "TOTAL", res.TPrevBalance, res.TPrevInstallment, res.TGranted, res.TTotal, res.TManual, res.TDeduction, res.TBalance, res.TNext),
                widths: new() { [3] = 24 });
        }

        // ------------------------------------------------------------ Payroll
        var p = Calc.PayrollSheet(year, month);
        var pt = p.Totals;
        Table(wb.Worksheets.Add("Payroll"), $"MONTHLY PAYROLL {label}",
            new[] { "Index No", "EPF No", "Name", "Wages per Day", "Fixed Monthly Salary", "Attendance Allowance per Day (fixed salary: amount)",
                    "Total Work Days", "Gross Salary", $"EPF {s.EpfEmployeeRate * 100:0.##}% (Deduction)", "Basic Salary", "Attendance Allowance",
                    "Over Kgs Amount", "Total Earnings", "Weekly Advance", "Festival Advance", "Loans", "Total Deductions", "Net Salary",
                    "EPF/ETF Applicable", $"EPF {s.EpfEmployerRate * 100:0.##}%", $"EPF {(s.EpfEmployeeRate + s.EpfEmployerRate) * 100:0.##}%", $"ETF {s.EtfRate * 100:0.##}%" },
            p.Rows.Select(x => Row(x.Emp!.IndexNo, x.Emp.EpfNo, x.Emp.Name, x.Wage, x.Fixed, x.Allow, x.WorkDays, x.Gross, x.Epf8, x.Basic,
                x.Allowance, x.OverKg, x.Earnings, x.Weekly, x.Festival, x.Loans, x.Deductions, x.Net, x.Flag, x.Epf12, x.Epf20, x.Etf)),
            Row("", "", "TOTAL", "", "", "", pt.WorkDays, pt.Gross, pt.Epf8, pt.Basic, pt.Allowance, pt.OverKg, pt.Earnings, pt.Weekly,
                pt.Festival, pt.Loans, pt.Deductions, pt.Net, "", pt.Epf12, pt.Epf20, pt.Etf),
            widths: new() { [3] = 24 });

        // ------------------------------------------------------------ Ledger
        var lg = Calc.LedgerSheetFor(year, month);
        ws = wb.Worksheets.Add("Ledger");
        r = Table(ws, $"MONTHLY LEDGER {label}", new[] { "INCOME", "Amount", "Source" },
            lg.Income.Select(x => Row(x.Name, x.Amount, x.Source)), Row("TOTAL INCOME", lg.TotalIncome, ""), widths: new() { [1] = 46 });
        r = Table(ws, "", new[] { "EXPENDITURE", "Amount", "Source" }, lg.Expense.Select(x => Row(x.Name, x.Amount, x.Source)),
            Row("TOTAL EXPENDITURE", lg.TotalExpense, ""), start: r + 1, widths: new() { [1] = 46 });
        ws.Cell(r + 1, 1).Value = "NET PROFIT / (LOSS)"; ws.Cell(r + 1, 1).Style.Font.Bold = true;
        ws.Cell(r + 1, 2).Value = lg.Net; ws.Cell(r + 1, 2).Style.Font.Bold = true;
        ws.Cell(r + 2, 1).Value = "Owner expenditure (separate - not in the estate ledger)"; ws.Cell(r + 2, 2).Value = lg.Owner;
        ws.Cell(r + 3, 1).Value = "Balance after owner expenditure"; ws.Cell(r + 3, 2).Value = lg.Net - lg.Owner;
        ws.Cell(r + 3, 1).Style.Font.Bold = true; ws.Cell(r + 3, 2).Style.Font.Bold = true;

        // ------------------------------------------------------------ Ledger entries (all months)
        Table(wb.Worksheets.Add("Ledger Entries"), "LEDGER ENTRIES (all months)",
            new[] { "Date", "Category", "Description", "Amount", "Type", $"In {label}?" },
            Calc.LedgerEntries(year, month).Select(x => Row(x.Date, x.Category, x.Description, x.Amount, x.Kind, x.InMonth ? "Yes" : "No")),
            widths: new() { [2] = 26, [3] = 30 });

        // ------------------------------------------------------------ Owner expenditure
        ws = wb.Worksheets.Add("Owner Expenditure");
        r = Table(ws, $"OWNER EXPENDITURE {label}", new[] { "Category", "This Month (Rs)", "Year to Date (Rs)", "Entries This Month" },
            ownSheet.Lines.Select(x => Row(x.Name, x.Month, x.Ytd, x.Count)),
            Row("TOTAL", ownSheet.TotalMonth, ownSheet.TotalYtd, ""), widths: new() { [1] = 40, [2] = 18, [3] = 18 });
        Table(ws, "", new[] { "Date", "Category", "Description", "Amount (Rs)" },
            ownSheet.Entries.Select(x => Row(x.Date, x.Category, x.Description, x.Amount)), start: r + 1, widths: new() { [1] = 40, [2] = 30, [3] = 40 });

        // ------------------------------------------------------------ Coconut
        var co = Calc.CoconutSheet();
        ws = wb.Worksheets.Add("Coconut");
        Title(ws, 1, "COCONUT HARVEST");
        var cocoLabels = new (string, Func<CocoPicking, object?>, int)[]
        {
            ("Picking date", x => x.Date, 3), ("Price per nut (Rs)", x => x.Price, 4),
            ("Picker charge / tree (Rs)", x => x.Charge, 5), ("Picker name / ID", x => x.Picker, 6),
        };
        foreach (var (lab, get, row) in cocoLabels)
        {
            ws.Cell(row, 1).Value = lab; ws.Cell(row, 1).Style.Font.Bold = true;
            foreach (var pk2 in co.Pickings) Put(ws, row, 1 + pk2.No, get(pk2));
        }
        var cocoHeads = new List<object?> { "Tree No" };
        for (int k = 1; k <= Calc.Pickings; k++) cocoHeads.Add($"Picking {k}");
        cocoHeads.AddRange(new object?[] { "Total Nuts", "Total Amount (Rs)", "Times Picked", "Auto Picker Charge", "Manual Picker Charge", "Final Picker Charge", "Net Amount (Rs)", "Remarks" });
        PutRow(ws, 8, cocoHeads, head: true);
        r = 9;
        foreach (var t in co.Rows)
        {
            var vals = new List<object?> { t.TreeNo };
            for (int k = 1; k <= Calc.Pickings; k++) vals.Add(t.Nuts.TryGetValue(k, out var nv) ? nv : null);
            vals.AddRange(new object?[] { t.TotalNuts, t.Amount, t.Times, t.Auto, t.Manual, t.Final, t.Net, t.Remarks });
            PutRow(ws, r++, vals);
        }
        var tt = co.Totals;
        var tr = new List<object?> { "TOTAL" };
        for (int k = 1; k <= Calc.Pickings; k++) tr.Add(tt.PerPicking[k].Nuts);
        tr.AddRange(new object?[] { tt.Nuts, tt.Amount, tt.Times, tt.Auto, tt.Manual, tt.Charge, tt.Net, "" });
        PutRow(ws, r, tr, bold: true);
        var cl = new List<object?> { "Trees climbed" }; var ch = new List<object?> { "Picker charge (Rs)" };
        for (int k = 1; k <= Calc.Pickings; k++) { cl.Add(tt.PerPicking[k].Climbed); ch.Add(tt.PerPicking[k].Charge); }
        PutRow(ws, r + 1, cl, bold: true);
        PutRow(ws, r + 2, ch, bold: true);
        ws.Column(1).Width = 26;

        // ------------------------------------------------------------ Other crops
        var oc = Calc.CropsSheetFor();
        ws = wb.Worksheets.Add("Other Crops");
        r = Table(ws, "OTHER CROPS", new[] { "Crop", "Number of Trees", "Unit", "Total Quantity", "Avg Qty per Tree", "Avg Price per Unit (Rs)", "Total Amount (Rs)" },
            oc.Crops.Select(c => Row(c.Name, c.Trees, c.Unit, c.Qty, c.AvgPerTree, c.AvgPrice, c.Amount)),
            Row("TOTAL", "", "", "", "", "", oc.Total));
        foreach (var c in oc.Crops)
            r = Table(ws, c.Name.ToUpperInvariant() + " - HARVEST / SALES",
                new[] { "Date", $"Quantity ({c.Unit})", "Price per Unit (Rs)", "Amount (Rs)", "Remarks" },
                c.Lines.Select(x => Row(x.Date, x.Quantity, x.Price, x.Amount, x.Remarks)),
                Row("TOTAL", c.Qty, "", c.Amount, ""), start: r + 1);

        // ------------------------------------------------------------ Valuable trees
        var vt = Calc.TreesSheetFor();
        ws = wb.Worksheets.Add("Valuable Trees");
        r = Table(ws, "VALUABLE TREES", new[] { "Species", "Total Trees", "Avg Height (ft)", "Tallest (ft)" }.Concat(Calc.Conditions).ToArray(),
            vt.Summary.Select(x => Cat(new object?[] { x.Species, x.Trees, x.AvgHeight, x.Tallest }.Concat(Calc.Conditions.Select(c => (object?)x.ByCondition[c])))),
            Cat(new object?[] { "TOTAL", vt.TotalTrees, "", "" }.Concat(Calc.Conditions.Select(c => (object?)vt.TotalByCondition[c]))));
        Table(ws, "", new[] { "Species", "Variety / Type", "Location / Block", "No. of Trees", "Height (ft)", "Condition", "Remarks" },
            vt.Lines.Select(x => Row(x.Species, x.Variety, x.Location, x.Trees, x.Height, x.Condition, x.Remarks)), start: r + 1);

        wb.SaveAs(path);
    }
}
