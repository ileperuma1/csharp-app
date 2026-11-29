namespace TeaEstate;

/// <summary>The owner's personal costs (bungalow staff, garden, kitchen, bills, painting, roads ...). Entries are ordinary Ledger Entries whose
/// category is an "Owner" category - typed here or on the Ledger Entries page, they land in the same place and never in the estate ledger.</summary>
public class OwnerPage : GridPageBase
{
    private readonly DataGridView _summary = Ui.NewGrid();
    private readonly TextBox _date = Ui.Box(105), _desc = Ui.Box(240), _amount = Ui.Box(110), _newCat = Ui.Box(220);
    private readonly ComboBox _cat = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(250), Font = Ui.BaseFont, Margin = new Padding(0, 3, 8, 4) };
    private OwnerSheet _sheet = new();

    protected override string Title => "Owner Expenditure";

    public OwnerPage() : base("The owner's personal costs. Add an entry here, or type it on the Ledger Entries page with one of the owner categories - " +
        "either way it appears here and is kept out of the estate ledger. Top: totals by category (this month and year to date). Bottom: this month's entries.")
    {
        _date.Text = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Toolbar.Controls.Add(Ui.Lbl("Date")); Toolbar.Controls.Add(_date);
        Toolbar.Controls.Add(Ui.Lbl("Category")); Toolbar.Controls.Add(_cat);
        Toolbar.Controls.Add(Ui.Lbl("Description")); Toolbar.Controls.Add(_desc);
        Toolbar.Controls.Add(Ui.Lbl("Amount")); Toolbar.Controls.Add(_amount);
        var add = Ui.Btn("Add entry", AddEntry);
        Toolbar.Controls.Add(add);
        Toolbar.SetFlowBreak(add, true);
        Toolbar.Controls.Add(Ui.Lbl("New category")); Toolbar.Controls.Add(_newCat);
        Toolbar.Controls.Add(Ui.Btn("Add category", AddCategory, alt: true));
        Toolbar.Controls.Add(Ui.Btn("Remove selected category", RemoveCategory, alt: true));
        Toolbar.Controls.Add(Ui.Btn("Delete selected entry", DeleteEntry, alt: true));

        Ui.Col(_summary, "cat", "Category", 330, right: false, bold: true);
        Ui.Col(_summary, "month", "This Month (Rs)", 160, bold: true);
        Ui.Col(_summary, "ytd", "Year to Date (Rs)", 170);
        Ui.Col(_summary, "share", "% of Month", 100);
        Ui.Col(_summary, "n", "Entries", 80);
        Ui.ThickDividers(_summary);
        _summary.ReadOnly = true;

        Ui.Col(Grid, "date", "Date", 120, right: false);
        Ui.Col(Grid, "cat", "Category", 280, right: false);
        Ui.Col(Grid, "desc", "Description", 400, right: false);
        Ui.Col(Grid, "amt", "Amount (Rs)", 140, bold: true);
        Ui.ThickDividers(Grid);
        SplitGrid(_summary, Orientation.Horizontal, 300);
    }

    private void AddEntry()
    {
        if (_cat.SelectedItem is not string cat) { Ui.Warn("Choose a category first (or add one with 'New category')."); return; }
        var date = Ui.Date(_date.Text, out bool bad);
        if (bad || date == null) { Ui.Warn("Type the date as yyyy-mm-dd (for example 2026-11-14)."); return; }
        if (!Ui.TryNum(_amount.Text, out var amt, allowNegative: true) || amt == null) { Ui.Warn("Type the amount as a number."); return; }
        Db.Exec("INSERT INTO ledger_entries(entry_date, category, description, amount) VALUES (?,?,?,?)", date, cat, Ui.Text(_desc.Text), amt);
        _desc.Clear(); _amount.Clear();
        bool inMonth = date.StartsWith($"{Y}-{M:00}");
        Reload();
        if (!inMonth) Ui.Info("Saved. It is dated outside the month shown, so it will not be in this month's list - change the month to see it.");
    }

    private void AddCategory()
    {
        var name = Ui.Text(_newCat.Text);
        if (name == null) return;
        long next = Convert.ToInt64(Db.Scalar("SELECT COALESCE(MAX(sort_order),0) FROM ledger_categories")) + 1;
        Db.Exec("INSERT INTO ledger_categories(name, kind, sort_order) VALUES (?,?,?)", name, "Owner", next);
        _newCat.Clear();
        Reload();
    }

    private void RemoveCategory()
    {
        if (_cat.SelectedItem is not string cat) return;
        if (!Ui.Confirm($"Remove the owner category '{cat}'?\n\nExisting entries with this category will then count as ordinary estate-ledger expenses.")) return;
        Db.Exec("DELETE FROM ledger_categories WHERE kind='Owner' AND name=?", cat);
        Reload();
    }

    private void DeleteEntry()
    {
        if (Grid.CurrentCell == null || Grid.CurrentCell.RowIndex >= _sheet.Entries.Count) return;
        var e = _sheet.Entries[Grid.CurrentCell.RowIndex];
        if (!Ui.Confirm($"Delete the entry '{e.Description ?? e.Category}' (Rs {Ui.Fmt(e.Amount)})?")) return;
        Db.Exec("DELETE FROM ledger_entries WHERE id=?", e.Id);
        Reload();
    }

    protected override void Populate()
    {
        _sheet = Calc.OwnerSheetFor(Y, M);

        string? keep = _cat.SelectedItem as string;
        _cat.Items.Clear();
        foreach (var l in _sheet.Lines) _cat.Items.Add(l.Name);
        if (keep != null && _cat.Items.Contains(keep)) _cat.SelectedItem = keep;
        else if (_cat.Items.Count > 0) _cat.SelectedIndex = 0;

        int n = _sheet.Lines.Count;
        Ui.EnsureRows(_summary, n + 1);
        string Z(double v) => v == 0 ? "" : Ui.Fmt(v);
        for (int i = 0; i < n; i++)
        {
            var l = _sheet.Lines[i];
            var row = _summary.Rows[i];
            row.Cells["cat"].Value = l.Name; row.Cells["month"].Value = Z(l.Month); row.Cells["ytd"].Value = Z(l.Ytd);
            row.Cells["share"].Value = _sheet.TotalMonth != 0 && l.Month != 0 ? $"{l.Month / _sheet.TotalMonth * 100:0.0} %" : "";
            row.Cells["n"].Value = l.Count == 0 ? "" : l.Count.ToString();
        }
        var t = _summary.Rows[n];
        t.Cells["cat"].Value = "TOTAL OWNER EXPENDITURE"; t.Cells["month"].Value = Ui.Fmt(_sheet.TotalMonth);
        t.Cells["ytd"].Value = Ui.Fmt(_sheet.TotalYtd); t.Cells["share"].Value = _sheet.TotalMonth != 0 ? "100 %" : "";
        t.Cells["n"].Value = _sheet.Lines.Sum(x => x.Count).ToString();
        Ui.StyleTotal(t);

        Ui.EnsureRows(Grid, _sheet.Entries.Count);
        for (int i = 0; i < _sheet.Entries.Count; i++)
        {
            var e = _sheet.Entries[i];
            var row = Grid.Rows[i];
            row.Cells["date"].Value = e.Date; row.Cells["cat"].Value = e.Category; row.Cells["desc"].Value = e.Description;
            row.Cells["amt"].Value = Ui.Fmt(e.Amount);
        }
        Status.ForeColor = Ui.GreenDark;
        Status.Text = $"{MonthLabel}:  Rs {Ui.Fmt(_sheet.TotalMonth)}        Year to date: Rs {Ui.Fmt(_sheet.TotalYtd)}";
    }
}
