namespace TeaEstate;

public class MainForm : Form
{
    private readonly PhotoPanel _host = new() { Dock = DockStyle.Fill };
    private readonly NavList _nav = new() { Dock = DockStyle.Left };
    private readonly Label _brand = new(), _pageTitle = new();
    private readonly DateTimePicker _picker = new();
    private readonly StatusStrip _status = new();
    private readonly ToolStripStatusLabel _statusText = new(), _savedText = new(), _hintText = new();
    private readonly ToolTip _tips = new();
    private readonly Dictionary<string, PageBase> _cache = new();
    private readonly List<(string Group, string Title, string Icon, Func<PageBase> Make)> _pages;
    private readonly List<int> _history = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 4000 };
    private PageBase? _current;
    private int _pageIndex = -1;
    private GradientPanel _topBar = null!;
    private PillButton _backBtn = null!, _menuBtn = null!;
    private bool _pendingRefresh, _offline;

    private static string OnlineText => $"MySQL: {Db.Description}      |      This PC: {Db.ClientName}";

    public MainForm()
    {
        // always open on the current calendar month (use the arrows / month box for earlier months)
        AppState.Year = DateTime.Today.Year;
        AppState.Month = DateTime.Today.Month;

        _pages = new()
        {
            ("Overview", "Dashboard", "\u25A3", () => new DashboardPage()),
            ("Daily work", "Attendance", "\u2713", () => new AttendancePage()),
            ("Daily work", "Distribution", "\u2692", () => new DistributionPage()),
            ("Daily work", "Plucking Kgs", "\u273F", () => new PluckingPage()),
            ("Daily work", "Factory Weigh", "\u2696", () => new FactoryPage()),
            ("Money", "Running Expenditure", "\u2197", () => new ExpenditurePage()),
            ("Money", "Weekly Advance", "\u231B", () => new WeeklyPage()),
            ("Money", "Festival Advance", "\u2605", () => new InstallmentsPage("festival_advance", "Festival Advance")),
            ("Money", "Loans", "\u2193", () => new InstallmentsPage("loans", "Loans")),
            ("Money", "Payroll", "\u2630", () => new PayrollPage()),
            ("Money", "Ledger", "\u2211", () => new LedgerPage()),
            ("Money", "Ledger Entries", "\u270E", () => new EntriesPage()),
            ("Money", "Owner Expenditure", "\u2302", () => new OwnerPage()),
            ("Estate", "Coconut", "\u25CF", () => new CoconutPage()),
            ("Estate", "Other Crops", "\u2618", () => new CropsPage()),
            ("Estate", "Valuable Trees", "\u2663", () => new TreesPage()),
            ("Setup", "Employees", "\u263A", () => new EmployeesPage()),
            ("Setup", "Settings", "\u2699", () => new SettingsPage()),
        };

        Text = "Tea Estate";
        StartPosition = FormStartPosition.CenterScreen;
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        Size = new Size(Math.Min(Ui.S(1400), area.Width), Math.Min(Ui.S(840), area.Height));
        MinimumSize = new Size(Math.Min(Ui.S(1100), area.Width), Math.Min(Ui.S(680), area.Height));
        Font = Ui.BaseFont;
        KeyPreview = true;

        BuildTopBar();
        BuildNav();
        BuildStatus();

        // dock order: the last control added is laid out first
        Controls.Add(_host);
        Controls.Add(_nav);
        Controls.Add(_status);
        Controls.Add(_topBar);
        ApplyNavMode();

        AppState.PeriodChanged += () =>
        {
            var want = new DateTime(AppState.Year, AppState.Month, 1);
            if (_picker.Value.Year != want.Year || _picker.Value.Month != want.Month) _picker.Value = want;   // keep the top-bar box in step
            _current?.Reload();
        };
        AppState.SettingsChanged += RefreshBrand;
        AppState.NavigateRequested += NavigateTo;
        Db.Wrote += () => _savedText.Text = "\u2714 Saved " + DateTime.Now.ToString("HH:mm:ss");
        RefreshBrand();

        _nav.Select(0, raise: false);
        Visit(0, record: false);

        // another PC saved something -> show it here within a few seconds
        _timer.Tick += (_, _) => PollOtherPcs();
        _timer.Start();
    }

    // ------------------------------------------------------------------ top bar
    private PillButton _pillToday = null!, _pillGoto = null!;

    private void BuildTopBar()
    {
        // the bar is as tall as its two lines of text need, whatever the Windows display scaling
        var brandFont = new Font("Segoe UI", 16f, FontStyle.Bold);
        var titleFont = new Font("Segoe UI", 10f);
        int brandH = TextRenderer.MeasureText("Ag", brandFont).Height, titleH = TextRenderer.MeasureText("Ag", titleFont).Height;
        int barH = Math.Max(Ui.S(62), brandH + titleH + Ui.S(16));
        int pillH = Ui.S(32);
        _topBar = new GradientPanel { Dock = DockStyle.Top, Height = barH };

        PillButton Pill(string text, Action a, string tip, Color? fill = null, Color? fore = null)
        {
            var b = new PillButton(text);
            if (fill != null) { b.Fill = fill.Value; b.FillHover = ControlPaint.Light(fill.Value, 0.25f); }
            if (fore != null) b.TextColor = fore.Value;
            b.Click += (_, _) => a();
            _tips.SetToolTip(b, tip);
            return b;
        }

        _menuBtn = Pill("\u2630", ToggleNav, "Show / hide the menu names");
        _menuBtn.Location = new Point(Ui.S(12), (barH - pillH) / 2);
        _menuBtn.Margin = new Padding(0);

        int textLeft = Ui.S(58);
        int textTop = (barH - brandH - titleH) / 2;
        _brand.AutoSize = false;
        _brand.AutoEllipsis = true;
        _brand.Font = brandFont;
        _brand.Size = new Size(Ui.S(420), brandH + 2);
        _brand.ForeColor = Color.White;
        _brand.BackColor = Color.Transparent;
        _brand.Location = new Point(textLeft, textTop);

        _pageTitle.AutoSize = true;
        _pageTitle.ForeColor = Color.White;
        _pageTitle.BackColor = Color.Transparent;
        _pageTitle.Font = titleFont;
        _pageTitle.Location = new Point(textLeft + 3, textTop + brandH);

        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
            Padding = new Padding(0, (barH - pillH) / 2, Ui.S(12), 0), BackColor = Color.Transparent,
        };

        _picker.Format = DateTimePickerFormat.Custom;
        _picker.CustomFormat = "MMMM yyyy";
        _picker.ShowUpDown = true;
        _picker.Width = Ui.S(150);
        _picker.Font = new Font("Segoe UI Semibold", 10f);
        _picker.Margin = new Padding(3, Math.Max(0, (pillH - _picker.PreferredHeight) / 2), 3, 0);
        _picker.Value = new DateTime(AppState.Year, AppState.Month, 1);
        _picker.ValueChanged += (_, _) => AppState.SetPeriod(_picker.Value.Year, _picker.Value.Month);

        _backBtn = Pill("\u2039 Back", GoBack, "Back to the previous page  (Alt+Left)");
        _backBtn.Visible = false;
        _pillToday = Pill("This month", AppState.GoToday, "Jump to the current month  (Ctrl+T)");
        _pillGoto = Pill("Go to page", OpenPalette, "Jump to any page by typing its name  (Ctrl+K)");

        var more = new ContextMenuStrip { Font = new Font("Segoe UI", 10.5f), ShowImageMargin = false };
        more.Items.Add("Go to page...   Ctrl+K", null, (_, _) => OpenPalette());
        more.Items.Add("Jump to this month   Ctrl+T", null, (_, _) => AppState.GoToday());
        more.Items.Add(new ToolStripSeparator());
        more.Items.Add("Backup all data...", null, (_, _) => Backup());
        more.Items.Add("Restore from a backup...", null, (_, _) => Restore());
        more.Items.Add(new ToolStripSeparator());
        more.Items.Add("Keyboard shortcuts and help   F1", null, (_, _) => ShowHelp());
        more.Items.Add("Connection / database settings...", null, (_, _) => ChangeConnection());
        PillButton? moreBtn = null;
        moreBtn = Pill("More  \u25BE", () => more.Show(moreBtn!, new Point(0, moreBtn!.Height + 2)), "Go to page, backup, restore, help, database");

        bar.Controls.Add(_backBtn);
        bar.Controls.Add(Pill("\u25C0", () => AppState.ShiftMonth(-1), "Previous month  (Ctrl+Left)"));
        bar.Controls.Add(_picker);
        bar.Controls.Add(Pill("\u25B6", () => AppState.ShiftMonth(1), "Next month  (Ctrl+Right)"));
        bar.Controls.Add(_pillToday);
        bar.Controls.Add(_pillGoto);
        bar.Controls.Add(Pill("Export Excel", ExportExcel, "Export this month to an Excel workbook  (Ctrl+E)", Color.FromArgb(0xe8, 0xa2, 0x1c), Color.White));
        bar.Controls.Add(moreBtn);

        _topBar.Controls.Add(bar);
        _topBar.Controls.Add(_menuBtn);
        _topBar.Controls.Add(_brand);
        _topBar.Controls.Add(_pageTitle);

        // narrow window: the two shortcut buttons move into the More menu; the estate name shortens (...) instead of running under the buttons
        void Arrange()
        {
            bool compact = _topBar.Width < Ui.S(1300);
            _pillToday.Visible = _pillGoto.Visible = !compact;
            _brand.Width = Math.Max(Ui.S(120), _topBar.Width - bar.Width - Ui.S(90));
        }
        _topBar.Resize += (_, _) => Arrange();
        bar.SizeChanged += (_, _) => Arrange();
    }

    private void BuildStatus()
    {
        _statusText.Spring = true;
        _statusText.TextAlign = ContentAlignment.MiddleLeft;
        _statusText.Text = OnlineText;
        _savedText.ForeColor = Ui.GreenDark;
        _savedText.Font = new Font("Segoe UI Semibold", 9f);
        _savedText.Margin = new Padding(12, 3, 12, 2);
        _hintText.ForeColor = Ui.Muted;
        _hintText.Text = "Ctrl+K  go to page      F1  help";
        _status.Items.Add(_statusText);
        _status.Items.Add(_savedText);
        _status.Items.Add(_hintText);
        _status.Dock = DockStyle.Bottom;
    }

    // ------------------------------------------------------------------ left menu and navigation
    private void BuildNav()
    {
        string? group = null;
        foreach (var (g, title, icon, _) in _pages)
        {
            if (g != group) { _nav.AddHeader(g); group = g; }
            _nav.AddItem(title, icon);
        }
        _nav.PageChosen += i => Visit(i, record: true);
    }

    private void ApplyNavMode()
    {
        bool collapsed = UiPrefs.Current.NavCollapsed;
        _nav.Collapsed = collapsed;
        _nav.Width = collapsed ? Ui.S(68) : Ui.S(236);
    }

    private void ToggleNav()
    {
        UiPrefs.Current.NavCollapsed = !UiPrefs.Current.NavCollapsed;
        UiPrefs.SaveAndApply();
        ApplyNavMode();
    }

    private void RefreshBrand()
    {
        var name = Calc.GetSettings().EstateName;
        _brand.Text = "\U0001F33F  " + name;
        Text = name;
    }

    /// <summary>Open page number i; record = remember where we came from (for the Back button).</summary>
    private void Visit(int i, bool record)
    {
        if (i < 0 || i >= _pages.Count) return;
        if (record && _pageIndex >= 0 && _pageIndex != i)
        {
            _history.Add(_pageIndex);
            if (_history.Count > 30) _history.RemoveAt(0);
        }
        _pageIndex = i;
        ShowPage(_pages[i]);
        _backBtn.Visible = _history.Count > 0;
    }

    private void GoBack()
    {
        if (_history.Count == 0) return;
        int i = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        _nav.Select(i, raise: false);
        Visit(i, record: false);
    }

    private void NavigateTo(string title)
    {
        int i = _pages.FindIndex(p => p.Title == title);
        if (i < 0 || i == _pageIndex) return;
        _nav.Select(i, raise: false);
        Visit(i, record: true);
    }

    private void StepPage(int delta)
    {
        int n = _pages.Count, i = (((_pageIndex + delta) % n) + n) % n;
        _nav.Select(i, raise: false);
        Visit(i, record: true);
    }

    private void OpenPalette()
    {
        using var dlg = new GoToForm(_pages.Select(p => (p.Group, p.Title, p.Icon)).ToList());
        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.Chosen != null) NavigateTo(dlg.Chosen);
    }

    private void ShowHelp()
    {
        using var dlg = new HelpForm();
        dlg.ShowDialog(this);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        bool notTyping = _current?.CanRefreshNow() != false;
        switch (keyData)
        {
            case Keys.Control | Keys.K: OpenPalette(); return true;
            case Keys.F1: ShowHelp(); return true;
            case Keys.F5: try { _current?.Reload(); } catch (Exception ex) { ErrorLog.Show("Refreshing the page", ex); } return true;
            case Keys.Control | Keys.E: ExportExcel(); return true;
            case Keys.Control | Keys.T: AppState.GoToday(); return true;
            case Keys.Alt | Keys.Left: GoBack(); return true;
            case Keys.Control | Keys.PageDown: StepPage(1); return true;
            case Keys.Control | Keys.PageUp: StepPage(-1); return true;
            case Keys.Control | Keys.Left when notTyping: AppState.ShiftMonth(-1); return true;
            case Keys.Control | Keys.Right when notTyping: AppState.ShiftMonth(1); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void ShowPage((string Group, string Title, string Icon, Func<PageBase> Make) def)
    {
        if (!_cache.TryGetValue(def.Title, out var page))
        {
            try
            {
                page = def.Make();
            }
            catch (Exception ex)
            {
                ErrorLog.Show("Opening the " + def.Title + " page", ex);
                return;
            }
            page.NavGroup = def.Group; page.NavIcon = def.Icon; page.NavTitle = def.Title;
            _cache[def.Title] = page;
            _host.Controls.Add(page);
        }
        foreach (var p in _cache.Values) p.Visible = ReferenceEquals(p, page);
        page.BringToFront();
        _current = page;
        _pageTitle.Text = def.Group + "  \u203A  " + def.Title;
        try
        {
            page.Reload();
        }
        catch (Exception ex)
        {
            ErrorLog.Show("Loading the " + def.Title + " page", ex);
        }
    }

    // ------------------------------------------------------------------ other PCs
    private void PollOtherPcs()
    {
        try
        {
            if (Db.PollChanged()) _pendingRefresh = true;
            if (_offline) { _offline = false; _statusText.ForeColor = SystemColors.ControlText; _statusText.Text = OnlineText; _pendingRefresh = true; }
        }
        catch (Exception ex)
        {
            _offline = true;
            _statusText.ForeColor = Ui.Red;
            _statusText.Text = "Cannot reach the database - check the server PC and the network (" + ex.Message + ")";
            return;
        }
        // never refresh while a cell is being typed in or a message box is open
        if (_pendingRefresh && CanFocus && _current != null && _current.CanRefreshNow())
        {
            _pendingRefresh = false;
            try
            {
                RefreshBrand();
                _current.Reload();
            }
            catch (Exception ex) { ErrorLog.Write("Automatic refresh", ex); }
        }
    }

    // ------------------------------------------------------------------ top bar actions
    private void ExportExcel()
    {
        using var dlg = new SaveFileDialog
        {
            Filter = "Excel workbook (*.xlsx)|*.xlsx", FileName = $"Tea_Estate_{AppState.Year}-{AppState.Month:00}.xlsx",
            Title = "Export this month to Excel",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            Cursor = Cursors.WaitCursor;
            Exporter.Build(AppState.Year, AppState.Month, dlg.FileName);
        }
        catch (Exception ex)
        {
            Ui.Warn("Could not export:\n\n" + ex.Message);
            return;
        }
        finally { Cursor = Cursors.Default; }
        if (Ui.Confirm("Exported.\n\nOpen the workbook now?")) Ui.OpenFile(dlg.FileName);
    }

    private void Backup()
    {
        using var dlg = new SaveFileDialog
        {
            Filter = "Tea Estate backup (*.db)|*.db", FileName = $"tea_estate_backup_{DateTime.Now:yyyyMMdd_HHmm}.db",
            Title = "Save a backup copy of all the data",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            Cursor = Cursors.WaitCursor;
            SqliteTransfer.ExportTo(dlg.FileName);
            Ui.Info("Backup saved:\n" + dlg.FileName);
        }
        catch (Exception ex) { Ui.Warn("Backup failed:\n\n" + ex.Message); }
        finally { Cursor = Cursors.Default; }
    }

    private void Restore()
    {
        using var dlg = new OpenFileDialog { Filter = "Tea Estate backup (*.db)|*.db|All files (*.*)|*.*", Title = "Choose a backup to restore" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        if (!Ui.Confirm("Restoring REPLACES all the data on the server (for both PCs) with the contents of this file.\n\nContinue?")) return;
        try
        {
            Cursor = Cursors.WaitCursor;
            SqliteTransfer.ImportFrom(dlg.FileName);
            RefreshBrand();
            _current?.Reload();
            Ui.Info("Restored.");
        }
        catch (Exception ex) { Ui.Warn("Restore failed - nothing was changed:\n\n" + ex.Message); }
        finally { Cursor = Cursors.Default; }
    }

    /// <summary>Change the server / database name. If the database is different the data can be copied into it, and the program switches over at once.</summary>
    private void ChangeConnection()
    {
        var old = ConnectionSettings.Load();
        using var dlg = new ConnectForm(old);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var cfg = dlg.Result;
        bool different = old == null || !string.Equals(old.Server, cfg.Server, StringComparison.OrdinalIgnoreCase) ||
                         old.Port != cfg.Port || !string.Equals(old.Database, cfg.Database, StringComparison.OrdinalIgnoreCase);
        if (!different)
        {
            cfg.Save();
            Ui.Info("Saved.");
            return;
        }

        bool copy = Ui.Confirm($"You chose a different database:  '{cfg.Database}'  on  {cfg.Server}.\n\n" +
                               "Copy all your current data into it now?\n\n" +
                               "Yes  =  copy everything (the old database is left untouched)\n" +
                               "No   =  start with an empty database");
        string? tmp = null;
        try
        {
            Cursor = Cursors.WaitCursor;
            if (copy)
            {
                tmp = Path.Combine(Path.GetTempPath(), "tea_estate_copy_" + Guid.NewGuid().ToString("N") + ".db");
                SqliteTransfer.ExportTo(tmp);               // read everything from the database in use now
            }
            Db.Initialize(cfg);                             // switch to the new database (it is created if MySQL allows)
            if (tmp != null) SqliteTransfer.ImportFrom(tmp);
            cfg.Save();
            RefreshBrand();
            _statusText.ForeColor = SystemColors.ControlText;
            _statusText.Text = OnlineText;
            _current?.Reload();
            Ui.Info($"Done - the program is now using '{cfg.Database}'.\n\nOn the other PC open  More > Connection / database settings  and type the same database name.");
        }
        catch (Exception ex)
        {
            Ui.Warn("Could not switch the database:\n\n" + ex.Message);
            try { if (old != null) Db.Initialize(old); } catch { /* stays as it was */ }
        }
        finally
        {
            Cursor = Cursors.Default;
            if (tmp != null) { try { File.Delete(tmp); } catch { /* temp file */ } }
        }
    }
}
