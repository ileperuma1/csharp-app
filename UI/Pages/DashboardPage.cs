namespace TeaEstate;

/// <summary>The opening screen: banner for the month, number tiles and charts (all for the month chosen in the top bar - the current month by default).</summary>
public class DashboardPage : PageBase
{
    private static readonly Color Green = Ui.Green, Amber = Color.FromArgb(0xd9, 0x8e, 0x04), Blue = Color.FromArgb(0x3b, 0x6e, 0xa5),
        Red = Color.FromArgb(0xb5, 0x48, 0x3a), Purple = Color.FromArgb(0x7a, 0x5a, 0xa6), Teal = Color.FromArgb(0x2a, 0x9d, 0x8f);

    private readonly ScrollPhotoPanel _scroll = new() { Dock = DockStyle.Fill };
    private readonly HeroPanel _hero = new();
    private readonly List<(SectionLabel Header, List<KpiCard> Cards)> _sections = new();
    private readonly Dictionary<string, KpiCard> _cards = new();
    private readonly List<(CardPanel Panel, ChartControl Chart)> _charts = new();
    private readonly SectionLabel _chartsHeader = new("Charts");
    private readonly ChartControl _leaf = new(), _cum = new(), _att = new(), _expRun = new(), _expWork = new(), _dist = new(), _owner = new(), _ledger = new(), _top = new();

    public DashboardPage()
    {
        BackColor = Color.Transparent;
        _scroll.Controls.Add(_hero);

        AddSection("Workforce");
        Kpi("emp", "Employees in Estate", "\u263A", Green, "Employees"); Kpi("epf", "EPF Employees", "\u2713", Green, "Employees"); Kpi("cas", "Casual Employees", "\u2606", Teal, "Employees");
        Kpi("plk", "Plucking Employees", "\u273F", Green, "Attendance"); Kpi("fld", "Field Work Employees", "\u2692", Amber, "Distribution"); Kpi("oth", "General Work Employees", "\u2699", Blue, "Attendance");

        AddSection("Plucking & Factory");
        Kpi("mon", "Plucked This Month (Kg)", "\u273F", Green, "Plucking Kgs"); Kpi("lat", "Latest Plucking Day (Kg)", "\u25B6", Teal, "Plucking Kgs"); Kpi("bst", "Best Plucking Day (Kg)", "\u2605", Amber, "Plucking Kgs");
        Kpi("avg", "Avg Kg per Plucker per Day", "\u2248", Blue, "Attendance"); Kpi("fac", "Factory Weight (Kg)", "\u2696", Purple, "Factory Weigh"); Kpi("dif", "Factory vs Estate (Kg)", "\u00B1", Red, "Factory Weigh");

        AddSection("Money This Month");
        Kpi("run", "Running Expenditure (Rs)", "\u2191", Red, "Running Expenditure"); Kpi("plw", "Plucking Wages (Rs)", "\u273F", Green, "Running Expenditure"); Kpi("otw", "Other Works Wages (Rs)", "\u2692", Amber, "Distribution");
        Kpi("own", "Owner Expenditure (Rs)", "\u2302", Purple, "Owner Expenditure"); Kpi("inc", "Estate Income (Rs)", "\u2193", Teal, "Ledger"); Kpi("net", "Net Profit / (Loss) (Rs)", "\u03A3", Blue, "Ledger");

        _scroll.Controls.Add(_chartsHeader);
        Chart("Daily green leaf: estate plucked vs factory (Kg)", _leaf, "Factory Weigh");
        Chart("Plucking to date (Kg, running total)", _cum, "Plucking Kgs");
        Chart("Daily attendance by kind of work (days)", _att, "Attendance");
        Chart("Running expenditure to date (Rs)", _expRun, "Running Expenditure");
        Chart("Running expenditure by work (Rs)", _expWork, "Running Expenditure");
        Chart("Distribution of field work (work days)", _dist, "Distribution");
        Chart("Owner expenditure by category (Rs)", _owner, "Owner Expenditure");
        Chart("Top pluckers this month (Kg)", _top, "Attendance");
        Chart("Estate ledger: income vs expenditure, last 6 months (Rs)", _ledger, "Ledger");

        Controls.Add(_scroll);
        _scroll.SizeChanged += (_, _) => LayoutAll();
    }

    private void AddSection(string title)
    {
        var l = new SectionLabel(title);
        _scroll.Controls.Add(l);
        _sections.Add((l, new List<KpiCard>()));
    }

    private void Kpi(string key, string title, string icon, Color accent, string target)
    {
        var c = new KpiCard { Title = title, Icon = icon, Accent = accent, Target = target };
        _cards[key] = c;
        _sections[^1].Cards.Add(c);
        _scroll.Controls.Add(c);
    }

    private void Chart(string title, ChartControl chart, string target)
    {
        var p = new CardPanel();
        chart.Dock = DockStyle.Fill;
        var bar = new Panel { Dock = DockStyle.Top, Height = Ui.S(30), BackColor = Color.Transparent };
        var t = new Label { Text = title, Dock = DockStyle.Fill, Font = Ui.BoldFont, ForeColor = Ui.GreenDark, TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent };
        var open = new LinkLabel
        {
            Text = target + " \u203A", Dock = DockStyle.Right, AutoSize = true, TextAlign = ContentAlignment.MiddleRight, BackColor = Color.Transparent,
            LinkColor = Ui.Green, ActiveLinkColor = Ui.GreenDark, Font = Ui.SmallFont, LinkBehavior = LinkBehavior.HoverUnderline, Padding = new Padding(0, 0, 4, 0),
        };
        open.LinkClicked += (_, _) => AppState.NavigateTo(target);
        bar.Controls.Add(t);       // Fill first, then Right: the link docks first and takes its own width
        bar.Controls.Add(open);
        p.Controls.Add(chart);
        p.Controls.Add(bar);
        _scroll.Controls.Add(p);
        _charts.Add((p, chart));
    }

    private bool _laying;

    private void LayoutAll()
    {
        if (_laying) return;
        _laying = true;
        try { DoLayout(); } finally { _laying = false; }
    }

    private void DoLayout()
    {
        int pad = Ui.S(14), gap = Ui.S(12);
        int avail = _scroll.ClientSize.Width - pad * 2;
        double logical = avail / (double)Ui.K;            // width as it would be at 100% scaling
        if (logical < 300) return;
        int y = pad - _scroll.VerticalScroll.Value;
        _hero.SetBounds(pad, y, avail, _hero.Height);
        y += _hero.Height + Ui.S(4);

        int cols = logical >= 1260 ? 6 : logical >= 640 ? 3 : 2;
        int cw = (avail - (cols - 1) * gap) / cols, ch = Ui.S(92);
        foreach (var (header, cards) in _sections)
        {
            header.SetBounds(pad, y, header.Width, header.Height);
            y += header.Height + Ui.S(4);
            for (int i = 0; i < cards.Count; i++)
                cards[i].SetBounds(pad + (i % cols) * (cw + gap), y + (i / cols) * (ch + gap), cw, ch);
            y += ((cards.Count + cols - 1) / cols) * (ch + gap);
        }

        _chartsHeader.SetBounds(pad, y, _chartsHeader.Width, _chartsHeader.Height);
        y += _chartsHeader.Height + Ui.S(4);
        // charts run across the whole page; a short last row is stretched to the full width
        int ccols = logical >= 1050 ? 3 : logical >= 700 ? 2 : 1;
        int ph = Ui.S(310);
        for (int i = 0; i < _charts.Count; i += ccols)
        {
            int n = Math.Min(ccols, _charts.Count - i);
            int w = (avail - (n - 1) * gap) / n;
            for (int k = 0; k < n; k++)
                _charts[i + k].Panel.SetBounds(pad + k * (w + gap), y, w, ph);
            y += ph + gap;
        }

        _scroll.AutoScrollMinSize = new Size(0, y + pad + _scroll.VerticalScroll.Value);
    }

    private void Set(string key, string value, string sub = "", bool negative = false) =>
        _cards[key].Set(value, sub, negative ? Ui.Red : null);

    public override void Reload()
    {
        var s = Calc.GetSettings();
        var d = Calc.Dashboard(Y, M);
        var lg = Calc.LedgerSheetFor(Y, M);
        var own = Calc.OwnerSheetFor(Y, M);
        var dist = Calc.DistributionSheet(Y, M);
        int nd = d.Att.NDays;

        // ---- banner
        var today = DateTime.Today;
        int dayNow = (Y == today.Year && M == today.Month) ? today.Day
            : new DateTime(Y, M, 1) < new DateTime(today.Year, today.Month, 1) ? nd : 0;
        _hero.Title = s.EstateName;
        _hero.Month = $"{Calc.Months[M - 1]} {Y}";
        _hero.Today = "Today: " + today.ToString("dddd, d MMMM yyyy", CultureInfo.InvariantCulture);
        _hero.Progress = nd == 0 ? 0 : (double)dayNow / nd;
        _hero.ProgressText = dayNow == 0 ? "month not started" : dayNow == nd && !(Y == today.Year && M == today.Month) ? $"all {nd} days" : $"day {dayNow} of {nd}";
        _hero.Stats = new List<(string, string)>
        {
            ("Plucked (Kg)", Ui.Num(Math.Round(d.Pluck.TotalKg))),
            ("Wages spent (Rs)", Ui.Num(Math.Round(d.Exp.Grand))),
            (lg.Net >= 0 ? "Net profit (Rs)" : "Net loss (Rs)", Ui.Num(Math.Round(Math.Abs(lg.Net)))),
        };
        _hero.Invalidate();

        // ---- tiles
        Set("emp", Ui.Num(d.Employees)); Set("epf", Ui.Num(d.Epf), "EPF / ETF"); Set("cas", Ui.Num(d.Casual), "non-EPF");
        Set("plk", Ui.Num(d.Pluckers), "this month"); Set("fld", Ui.Num(d.FieldEmps), "this month"); Set("oth", Ui.Num(d.OtherEmps), "this month");
        Set("mon", Ui.Fmt(d.Pluck.TotalKg), "to date " + Ui.Fmt(d.Pluck.ToDate));
        Set("lat", Ui.Fmt(d.Pluck.Last?.Kgs ?? 0), d.Pluck.Last?.Date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) ?? "no plucking yet");
        Set("bst", Ui.Fmt(d.Pluck.Best?.Kgs ?? 0), d.Pluck.Best?.Date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) ?? "");
        Set("avg", Ui.Fmt(d.AvgKg), Ui.Num(d.Pluck.DaysPlucked) + " days plucked");
        Set("fac", Ui.Num(d.FactoryKg), Ui.Num(d.DaysSupplied) + " days supplied");
        Set("dif", Ui.Num(d.Difference), "factory - estate", d.Difference < 0);
        Set("run", Ui.Fmt(d.Exp.Grand), "avg " + Ui.Fmt(d.Exp.AvgDay) + " / working day");
        Set("plw", Ui.Fmt(d.Exp.Plucking), d.Exp.Grand != 0 ? $"{d.Exp.Plucking / d.Exp.Grand * 100:0}% of wages" : "");
        Set("otw", Ui.Fmt(d.Exp.OtherWorks), "from Distribution" + (d.Exp.Fixed != 0 ? " + fixed staff" : ""));
        Set("own", Ui.Fmt(own.TotalMonth), "year to date " + Ui.Fmt(own.TotalYtd));
        Set("inc", Ui.Fmt(lg.TotalIncome), "ledger income");
        Set("net", Ui.Fmt(lg.Net), lg.Owner != 0 ? "after owner: " + Ui.Fmt(lg.Net - lg.Owner) : "ledger net", lg.Net < 0);

        // ---- charts
        var labels = Enumerable.Range(1, nd).Select(x => x.ToString()).ToArray();
        _leaf.SetBar(labels, new[]
        {
            ("Estate plucked (Kg)", d.Fac.Rows.Select(r => r.Estate).ToArray()),
            ("Factory weight (Kg)", d.Fac.Rows.Select(r => r.Factory ?? 0).ToArray()),
        });
        _cum.SetLine(labels, new[] { ("Plucking to date (Kg)", d.Pluck.Rows.Select(r => r.ToDate ?? 0).ToArray()) });
        var dt = d.Att.DayTotals;
        _att.SetBar(labels, new[]
        {
            ("Plucking day", Enumerable.Range(1, nd).Select(x => dt[x].PluckingDay).ToArray()),
            ("Field work", Enumerable.Range(1, nd).Select(x => dt[x].FieldWork).ToArray()),
            ("Other work", Enumerable.Range(1, nd).Select(x => dt[x].OtherWork).ToArray()),
        }, stacked: true);
        _expRun.SetLine(labels, new[] { ("Running expenditure (Rs)", d.Exp.Rows.Select(r => r.Running).ToArray()) }, new[] { Red });
        _expWork.SetDonut(d.Exp.Cols.Select(c => (c.Name, c.Total)), " Rs");
        _dist.SetHBar(dist.Cats.Select(c => (c.Name, (double)dist.Summary.CatDays[c.Code])), " days");
        _owner.SetDonut(own.Lines.Select(l => (l.Name, l.Month)), " Rs");
        _top.SetHBar(d.Att.Rows.Where(r => r.Tot.PluckingKgs > 0).OrderByDescending(r => r.Tot.PluckingKgs).Take(10)
            .Select(r => (r.Emp.Name, r.Tot.PluckingKgs)), " kg");

        var months = new List<(int, int)>();
        int yy = Y, mm = M;
        for (int i = 0; i < 6; i++) { months.Add((yy, mm)); (yy, mm) = Calc.PrevMonth(yy, mm); }
        months.Reverse();
        var lab = new List<string>(); var inc = new List<double>(); var exp = new List<double>();
        foreach (var (y2, m2) in months)
        {
            var l2 = (y2 == Y && m2 == M) ? lg : Calc.LedgerSheetFor(y2, m2);
            lab.Add($"{Calc.Months[m2 - 1][..3]} {y2 % 100:00}");
            inc.Add(l2.TotalIncome);
            exp.Add(Math.Max(l2.TotalExpense, 0));
        }
        _ledger.SetBar(lab.ToArray(), new[] { ("Income (Rs)", inc.ToArray()), ("Expenditure (Rs)", exp.ToArray()) });
        LayoutAll();
    }
}
