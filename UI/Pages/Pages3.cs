using System.Text.RegularExpressions;

namespace TeaEstate;

// =====================================================================================================
// Ledger Entries (income / expense lines + category list)
// =====================================================================================================
public class EntriesPage : GridPageBase
{
    private readonly TextBox _date = Ui.Box(105), _desc = Ui.Box(240), _amount = Ui.Box(110), _newCat = Ui.Box(180);
    private readonly ComboBox _cat = new() { DropDownStyle = ComboBoxStyle.DropDown, Width = Ui.S(210), Font = Ui.BaseFont, Margin = new Padding(0, 3, 8, 4) };
    private readonly ComboBox _kind = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(100), Font = Ui.BaseFont, Margin = new Padding(0, 3, 8, 4) };
    private readonly ComboBox _removeCat = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(220), Font = Ui.BaseFont, Margin = new Padding(0, 3, 8, 4) };
    private readonly CheckBox _all = new() { Text = "Show all months", AutoSize = true, Margin = new Padding(12, 6, 0, 0), BackColor = Color.Transparent };
    private List<LedgerEntry> _rows = new();

    protected override string Title => "Ledger Entries";

    private sealed record CatItem(long Id, string Name, string Kind) { public override string ToString() => $"{Name}  ({Kind})"; }

    public EntriesPage() : base("Type every income and cost here. Each line goes to the right place by its category: Income categories and Expense categories go to the " +
        "estate Ledger, Owner categories (bungalow staff, garden, kitchen, bills ...) go to Owner Expenditure. Add new categories below, choosing which " +
        "place they belong to. Edit a yellow cell and it saves when you leave it.")
    {
        _kind.Items.AddRange(new object[] { "Income", "Expense", "Owner" });
        _kind.SelectedIndex = 0;
        _date.Text = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        Toolbar.Controls.Add(Ui.Lbl("Date")); Toolbar.Controls.Add(_date);
        Toolbar.Controls.Add(Ui.Lbl("Category")); Toolbar.Controls.Add(_cat);
        Toolbar.Controls.Add(Ui.Lbl("Description")); Toolbar.Controls.Add(_desc);
        Toolbar.Controls.Add(Ui.Lbl("Amount")); Toolbar.Controls.Add(_amount);
        Toolbar.Controls.Add(Ui.Btn("Add entry", AddEntry));
        Toolbar.Controls.Add(_all);
        _all.CheckedChanged += (_, _) => Reload();
        Toolbar.SetFlowBreak(_all, true);
        Toolbar.Controls.Add(Ui.Lbl("New category")); Toolbar.Controls.Add(_newCat); Toolbar.Controls.Add(_kind);
        Toolbar.Controls.Add(Ui.Btn("Add category", AddCategory, alt: true));
        Toolbar.Controls.Add(Ui.Lbl("   Remove category")); Toolbar.Controls.Add(_removeCat);
        Toolbar.Controls.Add(Ui.Btn("Remove", RemoveCategory, alt: true));

        Ui.Col(Grid, "date", "Date (yyyy-mm-dd)", 130, input: true, right: false);
        Ui.Col(Grid, "cat", "Category", 220, input: true, right: false);
        Ui.Col(Grid, "desc", "Description", 320, input: true, right: false);
        Ui.Col(Grid, "amt", "Amount (Rs)", 130, input: true);
        Ui.Col(Grid, "kind", "Goes To", 150, right: false);
        Ui.Col(Grid, "inm", "In this month?", 110, right: false);
        Ui.CheckCol(Grid, "del", "Delete", 70);
        Ui.ThickDividers(Grid);

        Grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (Grid.CurrentCell is DataGridViewCheckBoxCell) Grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        Grid.CellValueChanged += (_, e) =>
        {
            if (Busy || e.RowIndex < 0 || e.RowIndex >= _rows.Count || Grid.Columns[e.ColumnIndex].Name != "del") return;
            if (Grid.Rows[e.RowIndex].Cells["del"].Value is not true) return;
            if (Ui.Confirm("Delete this entry?")) Db.Exec("DELETE FROM ledger_entries WHERE id=?", _rows[e.RowIndex].Id);
            BeginInvoke(new Action(Reload));
        };
    }

    private void AddEntry()
    {
        var date = Ui.Date(_date.Text, out bool bad);
        if (bad) { Ui.Warn("Type the date as yyyy-mm-dd (for example 2026-10-31)."); return; }
        if (!Ui.TryNum(_amount.Text, out var amt, allowNegative: true)) { Ui.Warn("The amount must be a number."); return; }
        var cat = Ui.Text(_cat.Text); var desc = Ui.Text(_desc.Text);
        if (cat == null && desc == null && amt == null) { Ui.Warn("Nothing added - enter a category, description or amount."); return; }
        Db.Exec("INSERT INTO ledger_entries(entry_date, category, description, amount) VALUES (?,?,?,?)", date, cat, desc, amt ?? 0);
        _desc.Clear(); _amount.Clear();
        bool inMonth = date != null && date.StartsWith($"{Y}-{M:00}");
        Reload();
        if (!inMonth && !_all.Checked) Ui.Info("Entry added. It is dated outside the month shown - tick \"Show all months\" or change the month to see it.");
    }

    private void AddCategory()
    {
        var name = Ui.Text(_newCat.Text);
        if (name == null) return;
        long next = Convert.ToInt64(Db.Scalar("SELECT COALESCE(MAX(sort_order),0) FROM ledger_categories")) + 1;
        Db.Exec("INSERT INTO ledger_categories(name, kind, sort_order) VALUES (?,?,?)", name, (string)_kind.SelectedItem!, next);
        _newCat.Clear();
        Reload();
    }

    private void RemoveCategory()
    {
        if (_removeCat.SelectedItem is not CatItem c) return;
        if (!Ui.Confirm($"Remove the category '{c.Name}'?\n\nExisting entries keep their text.")) return;
        Db.Exec("DELETE FROM ledger_categories WHERE id=?", c.Id);
        Reload();
    }

    protected override void Populate()
    {
        var cats = Db.Query("SELECT * FROM ledger_categories ORDER BY kind DESC, sort_order, id")
            .Select(r => new CatItem(r.Int("id"), r.Str("name") ?? "", r.Str("kind") ?? "")).ToList();
        string typed = _cat.Text;
        _cat.Items.Clear();
        foreach (var c in cats) _cat.Items.Add(c.Name);
        _cat.Text = typed;
        _removeCat.Items.Clear();
        foreach (var c in cats) _removeCat.Items.Add(c);
        if (_removeCat.Items.Count > 0) _removeCat.SelectedIndex = 0;

        _rows = Calc.LedgerEntries(Y, M);
        if (!_all.Checked) _rows = _rows.Where(r => r.InMonth).ToList();
        Ui.EnsureRows(Grid, _rows.Count);
        for (int i = 0; i < _rows.Count; i++)
        {
            var e = _rows[i];
            var row = Grid.Rows[i];
            row.Cells["date"].Value = e.Date; row.Cells["cat"].Value = e.Category; row.Cells["desc"].Value = e.Description;
            row.Cells["amt"].Value = Ui.Raw(e.Amount);
            row.Cells["kind"].Value = e.Kind switch { "Income" => "Ledger - Income", "Owner" => "Owner Expenditure", "Expense" => "Ledger - Expense", _ => "" };
            row.Cells["inm"].Value = e.InMonth ? "Yes" : "No";
            row.Cells["del"].Value = false;
            row.Cells["kind"].Style.ForeColor = e.Kind == "Income" ? Ui.GreenDark : e.Kind == "Owner" ? Color.FromArgb(0x7a, 0x5a, 0xa6) : Ui.Red;
        }
    }

    protected override void OnCommit(int row, int col)
    {
        string name = Grid.Columns[col].Name;
        if (row >= _rows.Count || name is not ("date" or "cat" or "desc" or "amt")) return;
        var cells = Grid.Rows[row].Cells;
        var date = Ui.Date(Convert.ToString(cells["date"].Value), out bool bad);
        if (bad || !Ui.TryNum(Convert.ToString(cells["amt"].Value), out var amt, allowNegative: true))
        {
            Ui.Warn(bad ? "Type the date as yyyy-mm-dd (for example 2026-10-31)." : "The amount must be a number.");
            Refill();
            return;
        }
        Db.Exec("UPDATE ledger_entries SET entry_date=?, category=?, description=?, amount=? WHERE id=?",
            date, Ui.Text(Convert.ToString(cells["cat"].Value)), Ui.Text(Convert.ToString(cells["desc"].Value)), amt ?? 0, _rows[row].Id);
        Refill();
    }
}

// =====================================================================================================
// Coconut (10 pickings x trees)
// =====================================================================================================
public class CoconutPage : GridPageBase
{
    private static readonly Regex PickCol = new(@"^p(\d+)$", RegexOptions.Compiled);
    private readonly DataGridView _pick = Ui.NewGrid();
    private readonly TextBox _count = Ui.Box(70, "10");
    private CocoSheet _sheet = new();

    protected override string Title => "Coconut Harvest";
    protected override bool MonthlyHeading => false;

    public CoconutPage() : base("Enter the nuts picked from each tree in each picking (yellow). Set the date, price per nut, picker charge per tree and picker above. " +
        "Charge = the picker's rate for every picking the tree was climbed, unless you type a Manual Charge.")
    {
        Toolbar.Controls.Add(Ui.Lbl("Add trees:"));
        Toolbar.Controls.Add(_count);
        Toolbar.Controls.Add(Ui.Btn("Add", AddTrees));

        // picking settings grid (date / price / charge / picker per picking)
        Ui.Col(_pick, "lab", "", 200, right: false, bold: true);
        for (int k = 1; k <= Calc.Pickings; k++) Ui.Col(_pick, $"p{k}", $"Picking {k}", 84, input: true);
        Ui.ThickDividers(_pick);
        _pick.Columns["lab"]!.Frozen = true;
        _pick.Rows.Add(4);
        string[] labels = { "Picking date (yyyy-mm-dd)", "Price per nut (Rs)", "Picker charge / tree (Rs)", "Picker name / ID" };
        for (int i = 0; i < 4; i++) _pick.Rows[i].Cells["lab"].Value = labels[i];
        _pick.CellEndEdit += (_, e) => { if (!Busy && e.RowIndex >= 0) SavePicking(e.RowIndex, e.ColumnIndex); };
        _pick.DataError += (_, e) => e.ThrowException = false;

        Ui.Col(Grid, "tree", "Tree No", 70, bold: true);
        Grid.Columns["tree"]!.Frozen = true;
        for (int k = 1; k <= Calc.Pickings; k++) Ui.Col(Grid, $"p{k}", $"Picking {k}", 84, input: true);
        Ui.Col(Grid, "nuts", "Total Nuts", 90, bold: true);
        Ui.Col(Grid, "amount", "Total Amount (Rs)", 120, bold: true);
        Ui.Col(Grid, "times", "Times Picked", 80);
        Ui.Col(Grid, "auto", "Auto Picker Charge", 100);
        Ui.Col(Grid, "manual", "Manual Picker Charge", 105, input: true);
        Ui.Col(Grid, "final", "Final Picker Charge", 100);
        Ui.Col(Grid, "net", "Net Amount (Rs)", 120, bold: true);
        Ui.Col(Grid, "rem", "Remarks", 200, input: true, right: false);
        Ui.ThickDividers(Grid);
        SplitGrid(_pick, Orientation.Horizontal, 4 * 26 + 36 + 6);
    }

    private void AddTrees()
    {
        int n = (int)Math.Min(1000, Math.Max(0, Ui.Parse(_count.Text) ?? 0));
        if (n == 0) return;
        long last = Convert.ToInt64(Db.Scalar("SELECT COALESCE(MAX(tree_no),0) FROM coconut_trees"));
        Db.InTx(() => { for (int i = 1; i <= n; i++) Db.Exec("INSERT INTO coconut_trees(tree_no) VALUES (?)", last + i); });
        Reload();
    }

    private void SavePicking(int row, int col)
    {
        var m = PickCol.Match(_pick.Columns[col].Name);
        if (!m.Success) return;
        int k = int.Parse(m.Groups[1].Value);
        var date = Ui.Date(Convert.ToString(_pick.Rows[0].Cells[col].Value), out bool bad);
        bool okPrice = Ui.TryNum(Convert.ToString(_pick.Rows[1].Cells[col].Value), out var price);
        bool okCharge = Ui.TryNum(Convert.ToString(_pick.Rows[2].Cells[col].Value), out var charge);
        if (bad || !okPrice || !okCharge)
        {
            Ui.Warn(bad ? "Type the date as yyyy-mm-dd." : "Enter a number (0 or more).");
            Refill();
            return;
        }
        Db.Exec("UPDATE coconut_pickings SET picking_date=?, price_per_nut=?, charge_per_tree=?, picker=? WHERE picking_no=?",
            date, price, charge, Ui.Text(Convert.ToString(_pick.Rows[3].Cells[col].Value)), k);
        Refill();
    }

    protected override void Populate()
    {
        _sheet = Calc.CoconutSheet();
        foreach (var p in _sheet.Pickings)
        {
            string c = $"p{p.No}";
            _pick.Rows[0].Cells[c].Value = p.Date; _pick.Rows[1].Cells[c].Value = Ui.Raw(p.Price);
            _pick.Rows[2].Cells[c].Value = Ui.Raw(p.Charge); _pick.Rows[3].Cells[c].Value = p.Picker;
        }

        int n = _sheet.Rows.Count;
        Ui.EnsureRows(Grid, n + 3);
        string Z(double v) => v == 0 ? "" : Ui.Fmt(v);
        for (int i = 0; i < n; i++)
        {
            var r = _sheet.Rows[i];
            var row = Grid.Rows[i];
            row.Tag = r.TreeNo;
            row.Cells["tree"].Value = r.TreeNo;
            for (int k = 1; k <= Calc.Pickings; k++) row.Cells[$"p{k}"].Value = r.Nuts.TryGetValue(k, out var v) ? Ui.Raw(v) : "";
            row.Cells["nuts"].Value = r.TotalNuts == 0 ? "" : Ui.Num(r.TotalNuts); row.Cells["amount"].Value = Z(r.Amount);
            row.Cells["times"].Value = r.Times == 0 ? "" : Ui.Num(r.Times); row.Cells["auto"].Value = Z(r.Auto);
            row.Cells["manual"].Value = Ui.Raw(r.Manual); row.Cells["final"].Value = Z(r.Final);
            row.Cells["net"].Value = Z(r.Net); row.Cells["rem"].Value = r.Remarks;
        }

        var t = _sheet.Totals;
        var tot = Grid.Rows[n]; var climbed = Grid.Rows[n + 1]; var charge = Grid.Rows[n + 2];
        foreach (var rr in new[] { tot, climbed, charge })
        {
            rr.Tag = null;
            foreach (DataGridViewCell c in rr.Cells) c.Value = null;
        }
        tot.Cells["tree"].Value = "TOTAL"; climbed.Cells["tree"].Value = "Trees climbed"; charge.Cells["tree"].Value = "Picker charge";
        for (int k = 1; k <= Calc.Pickings; k++)
        {
            var per = t.PerPicking[k];
            tot.Cells[$"p{k}"].Value = per.Nuts == 0 ? "" : Ui.Num(per.Nuts);
            climbed.Cells[$"p{k}"].Value = per.Climbed == 0 ? "" : Ui.Num(per.Climbed);
            charge.Cells[$"p{k}"].Value = Z(per.Charge);
        }
        tot.Cells["nuts"].Value = Ui.Num(t.Nuts); tot.Cells["amount"].Value = Ui.Fmt(t.Amount); tot.Cells["times"].Value = Ui.Num(t.Times);
        tot.Cells["auto"].Value = Ui.Fmt(t.Auto); tot.Cells["manual"].Value = Ui.Fmt(t.Manual); tot.Cells["final"].Value = Ui.Fmt(t.Charge);
        tot.Cells["net"].Value = Ui.Fmt(t.Net);
        foreach (var rr in new[] { tot, climbed, charge }) Ui.StyleTotal(rr);
        Status.ForeColor = Ui.GreenDark;
        Status.Text = $"{t.Trees} trees     Total nuts: {Ui.Num(t.Nuts)}     Average per tree: {Ui.Fmt(t.AvgNuts)}     Net amount: Rs {Ui.Fmt(t.Net)}";
    }

    protected override void OnCommit(int row, int col)
    {
        if (row >= _sheet.Rows.Count) return;
        string name = Grid.Columns[col].Name;
        long tree = (long)Grid.Rows[row].Tag!;
        string text = Convert.ToString(Grid.Rows[row].Cells[col].Value) ?? "";
        if (name == "rem")
        {
            Db.Exec("UPDATE coconut_trees SET remarks=? WHERE tree_no=?", Ui.Text(text), tree);
        }
        else
        {
            if (!Ui.TryNum(text, out var v)) { Ui.Warn("Enter a number (0 or more)."); Refill(); return; }
            if (name == "manual") Db.Exec("UPDATE coconut_trees SET manual_charge=? WHERE tree_no=?", v, tree);
            else
            {
                var m = PickCol.Match(name);
                if (!m.Success) return;
                int k = int.Parse(m.Groups[1].Value);
                if (v == null) Db.Exec("DELETE FROM coconut_harvest WHERE tree_no=? AND picking_no=?", tree, k);
                else Db.Exec("INSERT OR REPLACE INTO coconut_harvest(tree_no, picking_no, nuts) VALUES (?,?,?)", tree, k, v);
            }
        }
        Refill();
    }
}

// =====================================================================================================
// Other Crops (betelnut, mangosteen, durian, pepper ... : crop list + harvest / sales lines)
// =====================================================================================================
public class CropsPage : GridPageBase
{
    private readonly DataGridView _crops = Ui.NewGrid();
    private readonly Label _harvestTitle = new();
    private readonly TextBox _name = Ui.Box(180), _trees = Ui.Box(70), _unit = Ui.Box(80);
    private CropsSheet _sheet = new();
    private int _selected;

    protected override string Title => "Other Crops";
    protected override bool MonthlyHeading => false;

    public CropsPage() : base("Left: the crops with their tree count and unit (yellow) and the automatic totals. Right: the harvest / sales lines of the crop you " +
        "select - type in the empty bottom line to add one (date, quantity, price per unit).")
    {
        Toolbar.Controls.Add(Ui.Lbl("New crop:")); Toolbar.Controls.Add(_name);
        Toolbar.Controls.Add(Ui.Lbl("trees")); Toolbar.Controls.Add(_trees);
        Toolbar.Controls.Add(Ui.Lbl("unit")); Toolbar.Controls.Add(_unit);
        Toolbar.Controls.Add(Ui.Btn("Add crop", AddCrop));
        Toolbar.Controls.Add(Ui.Btn("Delete selected harvest line", DeleteLine, alt: true));

        Ui.Col(_crops, "name", "Crop", 130, right: false, bold: true);
        Ui.Col(_crops, "trees", "Trees", 60, input: true);
        Ui.Col(_crops, "unit", "Unit", 60, input: true, right: false);
        Ui.Col(_crops, "qty", "Total Quantity", 90);
        Ui.Col(_crops, "apt", "Avg Qty per Tree", 90);
        Ui.Col(_crops, "avp", "Avg Price per Unit", 90);
        Ui.Col(_crops, "amt", "Total Amount (Rs)", 120, bold: true);
        Ui.ThickDividers(_crops);
        _crops.CellEndEdit += (_, e) => { if (!Busy && e.RowIndex >= 0) SaveCrop(e.RowIndex, e.ColumnIndex); };
        _crops.SelectionChanged += (_, _) =>
        {
            if (Busy || _crops.CurrentCell == null) return;
            if (_crops.CurrentCell.RowIndex < _sheet.Crops.Count && _crops.CurrentCell.RowIndex != _selected)
            {
                _selected = _crops.CurrentCell.RowIndex;
                Refill();
            }
        };
        _crops.DataError += (_, e) => e.ThrowException = false;

        Ui.Col(Grid, "date", "Date (yyyy-mm-dd)", 130, input: true, right: false);
        Ui.Col(Grid, "qty", "Quantity", 100, input: true);
        Ui.Col(Grid, "price", "Price per Unit (Rs)", 130, input: true);
        Ui.Col(Grid, "amt", "Amount (Rs)", 130, bold: true);
        Ui.Col(Grid, "rem", "Remarks", 240, input: true, right: false);
        Ui.ThickDividers(Grid);
        SplitGrid(_crops, Orientation.Vertical, 660);

        _harvestTitle.Dock = DockStyle.Top; _harvestTitle.Height = 28; _harvestTitle.Font = Ui.BoldFont; _harvestTitle.ForeColor = Ui.GreenDark;
        _harvestTitle.TextAlign = ContentAlignment.MiddleLeft;
        Grid.Parent!.Controls.Add(_harvestTitle);
    }

    private void AddCrop()
    {
        var name = Ui.Text(_name.Text);
        if (name == null) return;
        if (!Ui.TryNum(_trees.Text, out var trees)) { Ui.Warn("Trees must be a number."); return; }
        long next = Convert.ToInt64(Db.Scalar("SELECT COALESCE(MAX(sort_order),0) FROM crops")) + 1;
        Db.Exec("INSERT INTO crops(name, trees, unit, sort_order) VALUES (?,?,?,?)", name, trees, Ui.Text(_unit.Text), next);
        _name.Clear(); _trees.Clear(); _unit.Clear();
        Reload();
    }

    private void SaveCrop(int row, int col)
    {
        if (row >= _sheet.Crops.Count) return;
        string name = _crops.Columns[col].Name;
        if (name != "trees" && name != "unit") return;
        if (!Ui.TryNum(Convert.ToString(_crops.Rows[row].Cells["trees"].Value), out var trees)) { Ui.Warn("Trees must be a number."); Refill(); return; }
        Db.Exec("UPDATE crops SET trees=?, unit=? WHERE id=?", trees, Ui.Text(Convert.ToString(_crops.Rows[row].Cells["unit"].Value)), _sheet.Crops[row].Id);
        Refill();
    }

    private void DeleteLine()
    {
        if (_selected >= _sheet.Crops.Count || Grid.CurrentCell == null) return;
        var lines = _sheet.Crops[_selected].Lines;
        int r = Grid.CurrentCell.RowIndex;
        if (r >= lines.Count) return;
        if (!Ui.Confirm("Delete this harvest line?")) return;
        Db.Exec("DELETE FROM crop_harvests WHERE id=?", lines[r].Id);
        Refill();
    }

    protected override void Populate()
    {
        _sheet = Calc.CropsSheetFor();
        if (_selected >= _sheet.Crops.Count) _selected = 0;
        int n = _sheet.Crops.Count;
        Ui.EnsureRows(_crops, n + 1);
        string Z(double v) => v == 0 ? "" : Ui.Fmt(v);
        for (int i = 0; i < n; i++)
        {
            var c = _sheet.Crops[i];
            var row = _crops.Rows[i];
            row.Cells["name"].Value = c.Name; row.Cells["trees"].Value = Ui.Raw(c.Trees); row.Cells["unit"].Value = c.Unit;
            row.Cells["qty"].Value = c.Qty == 0 ? "" : Ui.Num(c.Qty); row.Cells["apt"].Value = Z(c.AvgPerTree);
            row.Cells["avp"].Value = Z(c.AvgPrice); row.Cells["amt"].Value = Z(c.Amount);
        }
        var t = _crops.Rows[n];
        foreach (DataGridViewCell c in t.Cells) c.Value = null;
        t.Cells["name"].Value = "TOTAL"; t.Cells["amt"].Value = Ui.Fmt(_sheet.Total);
        Ui.StyleTotal(t);
        if (n > 0 && _crops.CurrentCell?.RowIndex != _selected)
        {
            try { _crops.CurrentCell = _crops.Rows[_selected].Cells["trees"]; } catch { /* grid not visible yet */ }
        }

        var crop = n > 0 ? _sheet.Crops[_selected] : null;
        _harvestTitle.Text = crop == null ? "" : $"Harvest / sales: {crop.Name}";
        var lines = crop?.Lines ?? new List<HarvestLine>();
        Ui.EnsureRows(Grid, lines.Count + 1);
        for (int i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            var row = Grid.Rows[i];
            row.Cells["date"].Value = l.Date; row.Cells["qty"].Value = Ui.Raw(l.Quantity); row.Cells["price"].Value = Ui.Raw(l.Price);
            row.Cells["amt"].Value = Z(l.Amount); row.Cells["rem"].Value = l.Remarks;
        }
        var nl = Grid.Rows[lines.Count];
        foreach (DataGridViewCell c in nl.Cells) { c.Value = null; }
        nl.Cells["amt"].ReadOnly = true;
        Status.ForeColor = Ui.GreenDark;
        Status.Text = crop == null ? "" : $"{crop.Name}: quantity {Ui.Num(crop.Qty)} {crop.Unit}     amount Rs {Ui.Fmt(crop.Amount)}";
    }

    protected override void OnCommit(int row, int col)
    {
        if (_selected >= _sheet.Crops.Count) return;
        var crop = _sheet.Crops[_selected];
        var cells = Grid.Rows[row].Cells;
        var date = Ui.Date(Convert.ToString(cells["date"].Value), out bool bad);
        if (bad || !Ui.TryNum(Convert.ToString(cells["qty"].Value), out var qty) || !Ui.TryNum(Convert.ToString(cells["price"].Value), out var price))
        {
            Ui.Warn(bad ? "Type the date as yyyy-mm-dd." : "Quantity and price must be numbers (0 or more).");
            Refill();
            return;
        }
        var rem = Ui.Text(Convert.ToString(cells["rem"].Value));
        if (row < crop.Lines.Count)
            Db.Exec("UPDATE crop_harvests SET harvest_date=?, quantity=?, price=?, remarks=? WHERE id=?", date, qty, price, rem, crop.Lines[row].Id);
        else if (qty != null || price != null || rem != null)
            Db.Exec("INSERT INTO crop_harvests(crop_id, harvest_date, quantity, price, remarks) VALUES (?,?,?,?,?)", crop.Id, date, qty, price, rem);
        Refill();
    }
}

// =====================================================================================================
// Valuable Trees (mahogany, teak, nadun ...)
// =====================================================================================================
public class TreesPage : GridPageBase
{
    private readonly DataGridView _summary = Ui.NewGrid();
    private TreesSheet _sheet = new();

    protected override string Title => "Valuable Trees";
    protected override bool MonthlyHeading => false;

    public TreesPage() : base("Type each group of valuable trees in the bottom (empty) line. Species: Mahogany, Teak, Nadun or Other. " +
        "Condition: Good, Fair, Poor or Damaged. The summary above is automatic.")
    {
        Ui.Col(_summary, "sp", "Species", 130, right: false, bold: true);
        Ui.Col(_summary, "trees", "Total Trees", 100, bold: true);
        Ui.Col(_summary, "avg", "Avg Height (ft)", 120);
        Ui.Col(_summary, "tall", "Tallest (ft)", 110);
        foreach (var c in Calc.Conditions) Ui.Col(_summary, "c_" + c, c, 90);
        Ui.ThickDividers(_summary);
        _summary.ReadOnly = true;

        Ui.Col(Grid, "sp", "Species", 130, input: true, right: false);
        Ui.Col(Grid, "var", "Variety / Type", 170, input: true, right: false);
        Ui.Col(Grid, "loc", "Location / Block", 170, input: true, right: false);
        Ui.Col(Grid, "n", "No. of Trees", 100, input: true);
        Ui.Col(Grid, "h", "Height (ft)", 100, input: true);
        Ui.Col(Grid, "cond", "Condition", 110, input: true, right: false);
        Ui.Col(Grid, "rem", "Remarks", 240, input: true, right: false);
        Ui.CheckCol(Grid, "del", "Delete", 70);
        Ui.ThickDividers(Grid);
        SplitGrid(_summary, Orientation.Horizontal, 6 * 26 + 36 + 8);

        Grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (Grid.CurrentCell is DataGridViewCheckBoxCell) Grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        Grid.CellValueChanged += (_, e) =>
        {
            if (Busy || e.RowIndex < 0 || e.RowIndex >= _sheet.Lines.Count || Grid.Columns[e.ColumnIndex].Name != "del") return;
            if (Grid.Rows[e.RowIndex].Cells["del"].Value is not true) return;
            if (Ui.Confirm("Delete this line?")) Db.Exec("DELETE FROM valuable_trees WHERE id=?", _sheet.Lines[e.RowIndex].Id);
            BeginInvoke(new Action(Reload));
        };
    }

    protected override void Populate()
    {
        _sheet = Calc.TreesSheetFor();
        Ui.EnsureRows(_summary, _sheet.Summary.Count + 1);
        string Z(double v) => v == 0 ? "" : Ui.Num(v);
        for (int i = 0; i < _sheet.Summary.Count; i++)
        {
            var s = _sheet.Summary[i];
            var row = _summary.Rows[i];
            row.Cells["sp"].Value = s.Species; row.Cells["trees"].Value = Z(s.Trees);
            row.Cells["avg"].Value = s.AvgHeight == 0 ? "" : Ui.Fmt(s.AvgHeight); row.Cells["tall"].Value = Z(s.Tallest);
            foreach (var c in Calc.Conditions) row.Cells["c_" + c].Value = Z(s.ByCondition[c]);
        }
        var t = _summary.Rows[_sheet.Summary.Count];
        t.Cells["sp"].Value = "TOTAL"; t.Cells["trees"].Value = Z(_sheet.TotalTrees); t.Cells["avg"].Value = ""; t.Cells["tall"].Value = "";
        foreach (var c in Calc.Conditions) t.Cells["c_" + c].Value = Z(_sheet.TotalByCondition[c]);
        Ui.StyleTotal(t);

        int n = _sheet.Lines.Count;
        Ui.EnsureRows(Grid, n + 1);
        for (int i = 0; i < n; i++)
        {
            var l = _sheet.Lines[i];
            var row = Grid.Rows[i];
            row.Cells["sp"].Value = l.Species; row.Cells["var"].Value = l.Variety; row.Cells["loc"].Value = l.Location;
            row.Cells["n"].Value = Ui.Raw(l.Trees); row.Cells["h"].Value = Ui.Raw(l.Height);
            row.Cells["cond"].Value = l.Condition; row.Cells["rem"].Value = l.Remarks; row.Cells["del"].Value = false;
        }
        var nl = Grid.Rows[n];
        foreach (DataGridViewCell c in nl.Cells) if (c is not DataGridViewCheckBoxCell) c.Value = null;
        nl.Cells["del"].ReadOnly = true;
    }

    private static string? Canon(string? text, string[] allowed)
    {
        text = Ui.Text(text);
        return text == null ? null : allowed.FirstOrDefault(a => a.Equals(text, StringComparison.OrdinalIgnoreCase));
    }

    protected override void OnCommit(int row, int col)
    {
        if (Grid.Columns[col].Name == "del") return;
        var c = Grid.Rows[row].Cells;
        string? rawSp = Ui.Text(Convert.ToString(c["sp"].Value)), rawCond = Ui.Text(Convert.ToString(c["cond"].Value));
        var sp = Canon(rawSp, Calc.Species);
        var cond = Canon(rawCond, Calc.Conditions);
        if ((rawSp != null && sp == null) || (rawCond != null && cond == null))
        {
            Ui.Warn(rawSp != null && sp == null ? "Species must be one of: " + string.Join(", ", Calc.Species)
                                                : "Condition must be one of: " + string.Join(", ", Calc.Conditions));
            Refill();
            return;
        }
        if (!Ui.TryNum(Convert.ToString(c["n"].Value), out var trees) || !Ui.TryNum(Convert.ToString(c["h"].Value), out var height))
        {
            Ui.Warn("No. of trees and height must be numbers (0 or more).");
            Refill();
            return;
        }
        var variety = Ui.Text(Convert.ToString(c["var"].Value)); var loc = Ui.Text(Convert.ToString(c["loc"].Value));
        var rem = Ui.Text(Convert.ToString(c["rem"].Value));
        if (row < _sheet.Lines.Count)
            Db.Exec("UPDATE valuable_trees SET species=?, variety=?, location=?, trees=?, height_ft=?, condition=?, remarks=? WHERE id=?",
                sp, variety, loc, trees, height, cond, rem, _sheet.Lines[row].Id);
        else if (sp != null || variety != null || loc != null || trees != null || height != null || cond != null || rem != null)
            Db.Exec("INSERT INTO valuable_trees(species, variety, location, trees, height_ft, condition, remarks) VALUES (?,?,?,?,?,?,?)",
                sp, variety, loc, trees, height, cond, rem);
        Refill();
    }
}

// =====================================================================================================
// Employees
// =====================================================================================================
public class EmployeesPage : GridPageBase
{
    private readonly TextBox _idx = Ui.Box(70), _epf = Ui.Box(90), _name = Ui.Box(200), _wage = Ui.Box(90), _allow = Ui.Box(90);
    private readonly CheckBox _flag = new() { Text = "EPF/ETF applicable", AutoSize = true, Margin = new Padding(0, 6, 12, 0), BackColor = Color.Transparent };
    private List<Emp> _emps = new();

    protected override string Title => "Employees";
    protected override bool MonthlyHeading => false;

    public EmployeesPage() : base("Index No, EPF No and Name can be edited here (yellow). An employee with an EPF No is an EPF employee (no automatic weekly advance, " +
        "EPF 8% deducted). Wages are entered on the Payroll page.")
    {
        Toolbar.Controls.Add(Ui.Lbl("Index")); Toolbar.Controls.Add(_idx);
        Toolbar.Controls.Add(Ui.Lbl("EPF No")); Toolbar.Controls.Add(_epf);
        Toolbar.Controls.Add(Ui.Lbl("Name")); Toolbar.Controls.Add(_name);
        Toolbar.Controls.Add(Ui.Lbl("Wage/day")); Toolbar.Controls.Add(_wage);
        Toolbar.Controls.Add(Ui.Lbl("Allowance/day")); Toolbar.Controls.Add(_allow);
        Toolbar.Controls.Add(_flag);
        Toolbar.Controls.Add(Ui.Btn("Add employee", AddEmployee));
        Toolbar.Controls.Add(Ui.Btn("Delete selected employee", DeleteEmployee, alt: true));

        Ui.Col(Grid, "idx", "Index No", 100, input: true, right: false);
        Ui.Col(Grid, "epf", "EPF No", 130, input: true, right: false);
        Ui.Col(Grid, "name", "Name", 320, input: true, right: false);
        Ui.Col(Grid, "type", "Type", 100, right: false);
        Ui.ThickDividers(Grid);
    }

    private void AddEmployee()
    {
        var name = Ui.Text(_name.Text);
        if (name == null) { Ui.Warn("Type the employee's name."); return; }
        if (!Ui.TryNum(_wage.Text, out var wage) || !Ui.TryNum(_allow.Text, out var allow)) { Ui.Warn("Wage and allowance must be numbers."); return; }
        long next = Convert.ToInt64(Db.Scalar("SELECT COALESCE(MAX(sort_order),0) FROM employees")) + 1;
        Db.Exec("INSERT INTO employees(index_no, epf_no, name, wage_per_day, attendance_allowance, epf_etf, sort_order) VALUES (?,?,?,?,?,?,?)",
            Ui.Text(_idx.Text), Ui.Text(_epf.Text), name, wage, allow, _flag.Checked ? "Y" : "N", next);
        foreach (var t in new[] { _idx, _epf, _name, _wage, _allow }) t.Clear();
        _flag.Checked = false;
        Reload();
    }

    private void DeleteEmployee()
    {
        if (Grid.CurrentCell == null || Grid.CurrentCell.RowIndex >= _emps.Count) return;
        var e = _emps[Grid.CurrentCell.RowIndex];
        if (!Ui.Confirm($"Delete '{e.Name}' and ALL of their records (attendance, advances, loans, payroll wages)?\n\nThis cannot be undone.")) return;
        Db.Exec("DELETE FROM employees WHERE id=?", e.Id);
        Reload();
    }

    protected override void Populate()
    {
        _emps = Calc.GetEmployees();
        Ui.EnsureRows(Grid, _emps.Count);
        for (int i = 0; i < _emps.Count; i++)
        {
            var row = Grid.Rows[i];
            row.Cells["idx"].Value = _emps[i].IndexNo; row.Cells["epf"].Value = _emps[i].EpfNo; row.Cells["name"].Value = _emps[i].Name;
            row.Cells["type"].Value = _emps[i].IsEpf ? "EPF" : "Non-EPF";
        }
        Status.ForeColor = Ui.GreenDark;
        Status.Text = $"{_emps.Count} employees  ({_emps.Count(e => e.IsEpf)} EPF, {_emps.Count(e => !e.IsEpf)} casual)";
    }

    protected override void OnCommit(int row, int col)
    {
        if (row >= _emps.Count) return;
        var c = Grid.Rows[row].Cells;
        var name = Ui.Text(Convert.ToString(c["name"].Value));
        if (name == null) { Ui.Warn("The name cannot be blank."); Refill(); return; }
        Db.Exec("UPDATE employees SET index_no=?, epf_no=?, name=? WHERE id=?",
            Ui.Text(Convert.ToString(c["idx"].Value)), Ui.Text(Convert.ToString(c["epf"].Value)), name, _emps[row].Id);
        Refill();
    }
}

// =====================================================================================================
// Settings
// =====================================================================================================
public class SettingsPage : PageBase
{
    private readonly TextBox _estate = Ui.Box(300), _epfEmp = Ui.Box(100), _epfEr = Ui.Box(100), _etf = Ui.Box(100),
        _limit = Ui.Box(100), _rate = Ui.Box(100), _inst = Ui.Box(100);
    private readonly PageHeader _header = new();
    private readonly TrackBar _clarity = new() { BackColor = Color.FromArgb(0xf3, 0xf6, 0xf3) };   // TrackBar does not support transparent colours
    private bool _loading;

    public SettingsPage()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, Padding = new Padding(20, 14, 20, 10), BackColor = Ui.Backing };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Ui.S(300)));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Ui.S(320)));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        void Row(string label, TextBox box, string note)
        {
            int r = panel.RowCount++;
            panel.Controls.Add(Ui.Lbl(label), 0, r);
            panel.Controls.Add(box, 1, r);
            panel.Controls.Add(new Label { Text = note, AutoSize = true, ForeColor = Ui.Muted, Margin = new Padding(8, 7, 0, 0), BackColor = Color.Transparent }, 2, r);
        }

        Padding = new Padding(10, 6, 10, 6);
        _header.Hint = "Estate name, EPF / ETF rates, the over-kg rule and the number of installments, plus how the program looks on this PC.";
        _header.Dock = DockStyle.Top;
        _header.DesiredHeightChanged += () => _header.Height = _header.DesiredHeight;
        Row("Estate name", _estate, "shown at the top of the window and on the Dashboard");
        Row("EPF - employee rate", _epfEmp, "0.08 = 8%, deducted from EPF employees' gross salary");
        Row("EPF - employer rate", _epfEr, "0.12 = 12%");
        Row("ETF rate", _etf, "0.03 = 3%");
        Row("Over-kg limit (kg per plucking day)", _limit, "kilos above this earn the extra rate");
        Row("Over-kg rate (Rs per kg)", _rate, "paid for every kg above the limit");
        Row("Festival advance / loan installments", _inst, "number of monthly installments");

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(20, 8, 20, 4), BackColor = Ui.Backing };
        buttons.Controls.Add(Ui.Btn("Save settings", Save));

        var path = new Label
        {
            Text = "Database: MySQL  " + Db.Description + "\nThis PC: " + Db.ClientName + "\nTo use a different database name: More > Connection / database settings (the data can be copied across).\nBack up regularly: More > Backup all data.",
            Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(20, 12, 20, 12), ForeColor = Color.FromArgb(0x44, 0x4d, 0x46), BackColor = Ui.Backing,
        };

        // appearance: how clearly the estate photo shows, and which photo
        var look = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(20, 8, 20, 8), BackColor = Ui.Backing, WrapContents = true };
        look.Controls.Add(Ui.Lbl("Background photo:  clear", true));
        _clarity.Minimum = 0; _clarity.Maximum = 90; _clarity.TickFrequency = 10; _clarity.Width = Ui.S(260); _clarity.Height = Ui.S(40);
        _clarity.Margin = new Padding(0, 0, 0, 0);
        _clarity.ValueChanged += (_, _) =>
        {
            if (_loading) return;
            UiPrefs.Current.Overlay = _clarity.Value;
            UiPrefs.SaveAndApply();
        };
        look.Controls.Add(_clarity);
        look.Controls.Add(Ui.Lbl("faint     ", true));
        look.Controls.Add(Ui.Btn("Choose my own photo...", ChoosePhoto, alt: true));
        look.Controls.Add(Ui.Btn("Use the estate photo", () =>
        {
            UiPrefs.Current.BackgroundPath = null;
            UiPrefs.SaveAndApply();
        }, alt: true));

        // docked controls are laid out bottom-up: add the last visible one first
        Controls.Add(path);
        Controls.Add(look);
        Controls.Add(buttons);
        Controls.Add(panel);
        Controls.Add(_header);
    }

    private void ChoosePhoto()
    {
        using var dlg = new OpenFileDialog { Filter = "Pictures (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp", Title = "Choose the background photo" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        UiPrefs.Current.BackgroundPath = dlg.FileName;
        UiPrefs.SaveAndApply();
    }

    private static string Store(double v) => v == Math.Round(v) ? ((long)v).ToString(CultureInfo.InvariantCulture) : v.ToString("R", CultureInfo.InvariantCulture);

    public override void Reload()
    {
        _header.Apply(NavIcon, "Settings", NavGroup, NavTitle, null);
        _header.Height = _header.DesiredHeight;
        var s = Calc.GetSettings();
        _estate.Text = s.EstateName;
        _epfEmp.Text = Store(s.EpfEmployeeRate); _epfEr.Text = Store(s.EpfEmployerRate); _etf.Text = Store(s.EtfRate);
        _limit.Text = Store(s.OverKgLimit); _rate.Text = Store(s.OverKgRate); _inst.Text = Store(s.Installments);
        _loading = true;
        _clarity.Value = Math.Clamp(UiPrefs.Current.Overlay, 0, 90);
        _loading = false;
    }

    private void Save()
    {
        var fields = new (string Key, TextBox Box, string Label)[]
        {
            ("epf_employee_rate", _epfEmp, "EPF employee rate"), ("epf_employer_rate", _epfEr, "EPF employer rate"), ("etf_rate", _etf, "ETF rate"),
            ("over_kg_limit", _limit, "Over-kg limit"), ("over_kg_rate", _rate, "Over-kg rate"), ("installments", _inst, "Installments"),
        };
        foreach (var f in fields)
            if (!Ui.TryNum(f.Box.Text, out var v) || v == null) { Ui.Warn($"{f.Label} must be a number."); return; }
        if (Ui.Parse(_inst.Text) is not > 0) { Ui.Warn("Installments must be at least 1."); return; }
        Db.InTx(() =>
        {
            foreach (var f in fields)
                Db.Exec("INSERT OR REPLACE INTO settings(key, value) VALUES (?,?)", f.Key, Store(Ui.Parse(f.Box.Text)!.Value));
            var name = Ui.Text(_estate.Text);
            if (name != null) Db.Exec("INSERT OR REPLACE INTO settings(key, value) VALUES ('estate_name', ?)", name);
        });
        AppState.RaiseSettingsChanged();
        Ui.Info("Settings saved.");
    }
}
