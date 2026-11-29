namespace TeaEstate;

/// <summary>A screen of the application. Reload() re-reads the database for the month selected in the toolbar.</summary>
public abstract class PageBase : UserControl
{
    /// <summary>Where the page sits in the left menu (set by the main window): used for the header's icon and breadcrumb.</summary>
    public string NavGroup = "", NavIcon = "\u25CF", NavTitle = "";

    protected PageBase()
    {
        Dock = DockStyle.Fill;
        Font = Ui.BaseFont;
        DoubleBuffered = true;
        BackColor = Color.Transparent;   // the estate photo (drawn by the main window) shows through
    }

    protected static int Y => AppState.Year;
    protected static int M => AppState.Month;
    protected static string MonthLabel => $"{Calc.Months[M - 1]} {Y}";

    public abstract void Reload();

    /// <summary>False while the user is typing in a grid cell (an automatic refresh would throw their text away).</summary>
    public virtual bool CanRefreshNow() => !EditingIn(this);

    private static bool EditingIn(Control parent)
    {
        foreach (Control c in parent.Controls)
        {
            if (c is DataGridView g && g.IsCurrentCellInEditMode) return true;
            if (EditingIn(c)) return true;
        }
        return false;
    }
}

/// <summary>A page built around one editable DataGridView: header card, optional toolbar, the table in a soft card and a status line.</summary>
public abstract class GridPageBase : PageBase
{
    protected readonly PageHeader Header = new();
    protected readonly Label Status = new();
    protected readonly SoftFlow Toolbar = new();
    protected readonly CardPanel GridCard = new();
    protected readonly DataGridView Grid = Ui.NewGrid();
    protected readonly TableLayoutPanel Root = new();
    /// <summary>Row of <see cref="Root"/> that holds the table(s).</summary>
    protected const int GridRow = 2;
    protected bool Busy;

    protected abstract string Title { get; }
    protected abstract void Populate();
    protected virtual void OnCommit(int row, int col) { }
    protected virtual bool MonthlyHeading => true;

    protected GridPageBase(string hint)
    {
        Root.Dock = DockStyle.Fill;
        Root.ColumnCount = 1;
        Root.RowCount = 4;
        Root.Padding = new Padding(10, 6, 10, 6);
        Root.BackColor = Color.Transparent;
        Root.RowStyles.Add(new RowStyle(SizeType.Absolute, Ui.S(72)));  // header (height follows the tips text)
        Root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // toolbar
        Root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));      // table(s)
        Root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // status line

        Header.Hint = hint;
        Header.Dock = DockStyle.Fill;
        Header.Margin = new Padding(0, 0, 0, 6);
        Header.DesiredHeightChanged += () => Root.RowStyles[0].Height = Header.DesiredHeight + Ui.S(6);

        Toolbar.AutoSize = true;
        Toolbar.Dock = DockStyle.Fill;
        Toolbar.WrapContents = true;
        Toolbar.Margin = new Padding(0, 0, 0, 6);
        Toolbar.Visible = false;

        Grid.BorderStyle = BorderStyle.None;
        Grid.Dock = DockStyle.Fill;
        GridCard.Dock = DockStyle.Fill;
        GridCard.Padding = new Padding(Ui.S(8));
        GridCard.Margin = new Padding(0, 0, 0, 6);
        GridCard.Controls.Add(Grid);

        Status.AutoSize = true;
        Status.ForeColor = Ui.Red;
        Status.Margin = new Padding(0, 2, 0, 0);
        Status.Padding = new Padding(12, 5, 12, 5);
        Status.BackColor = Ui.Backing;
        Status.Visible = false;

        Root.Controls.Add(Header, 0, 0);
        Root.Controls.Add(Toolbar, 0, 1);
        Root.Controls.Add(GridCard, 0, GridRow);
        Root.Controls.Add(Status, 0, 3);
        Controls.Add(Root);

        Grid.CellEndEdit += (_, e) =>
        {
            if (Busy || e.RowIndex < 0 || e.ColumnIndex < 0) return;
            try { OnCommit(e.RowIndex, e.ColumnIndex); }
            catch (Exception ex) { Ui.Warn(ex.Message); Reload(); }
        };
        // a cell the user typed rubbish into is reverted instead of showing the grid's default error box
        Grid.DataError += (_, e) => e.ThrowException = false;
    }

    /// <summary>Show a second table above (Horizontal) or beside (Vertical) the main table: it gets a fixed size, the main table the rest.</summary>
    protected Control SplitGrid(Control other, Orientation orientation, int otherSize)
    {
        Root.Controls.Remove(GridCard);
        var otherCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(8)) };
        if (other is DataGridView dg) dg.BorderStyle = BorderStyle.None;
        other.Dock = DockStyle.Fill;
        otherCard.Controls.Add(other);

        var t = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0), Padding = new Padding(0) };
        if (orientation == Orientation.Horizontal)
        {
            t.ColumnCount = 1; t.RowCount = 2;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, Ui.S(otherSize + 22)));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            otherCard.Margin = new Padding(0, 0, 0, 6);
            t.Controls.Add(otherCard, 0, 0);
            t.Controls.Add(GridCard, 0, 1);
        }
        else
        {
            t.ColumnCount = 2; t.RowCount = 1;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Ui.S(otherSize + 22)));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            otherCard.Margin = new Padding(0, 0, 8, 6);
            t.Controls.Add(otherCard, 0, 0);
            t.Controls.Add(GridCard, 1, 0);
        }
        Root.Controls.Add(t, 0, GridRow);
        return t;
    }

    public override void Reload()
    {
        Header.Apply(NavIcon, Title, NavGroup, NavTitle, MonthlyHeading ? MonthLabel : null);
        Toolbar.Visible = Toolbar.Controls.Count > 0;
        Status.Text = "";
        Refill();
    }

    /// <summary>Re-read the data into the existing grid (keeps the cursor and scroll position).</summary>
    protected void Refill()
    {
        bool was = Busy;
        Busy = true;
        try { Populate(); }
        finally { Busy = was; }
        Status.Visible = Status.Text.Length > 0;
    }
}
