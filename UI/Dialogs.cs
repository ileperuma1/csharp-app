namespace TeaEstate;

/// <summary>Quick "go to page" box (Ctrl+K): type a few letters, press Enter.</summary>
public class GoToForm : Form
{
    private readonly TextBox _box = new();
    private readonly ListBox _list = new();
    private readonly List<(string Group, string Title, string Icon)> _all;
    private List<(string Group, string Title, string Icon)> _shown = new();

    /// <summary>Menu name of the page the user picked (null = cancelled).</summary>
    public string? Chosen { get; private set; }

    public GoToForm(List<(string Group, string Title, string Icon)> pages)
    {
        _all = pages;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        KeyPreview = true;
        Size = new Size(Ui.S(500), Ui.S(460));
        BackColor = Ui.Green;
        Padding = new Padding(Ui.S(2));

        var inner = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(Ui.S(14), Ui.S(12), Ui.S(14), Ui.S(12)) };
        var caption = new Label { Text = "Go to page  \u2013  type to search, Enter to open, Esc to close", Dock = DockStyle.Top, Height = Ui.S(28), Font = Ui.SmallFont, ForeColor = Ui.Muted };
        _box.Dock = DockStyle.Top;
        _box.Font = new Font("Segoe UI", 13f);
        _box.BackColor = Ui.InputBack;
        _box.ForeColor = Ui.InputFore;
        _list.Dock = DockStyle.Fill;
        _list.Font = new Font("Segoe UI", 11.5f);
        _list.BorderStyle = BorderStyle.None;
        _list.IntegralHeight = false;
        _list.ItemHeight = Math.Max(Ui.S(28), _list.Font.Height + Ui.S(8));
        _list.DrawMode = DrawMode.OwnerDrawFixed;
        _list.DrawItem += DrawRow;
        // docked controls are laid out last-added-first
        inner.Controls.Add(_list);
        inner.Controls.Add(_box);
        inner.Controls.Add(caption);
        Controls.Add(inner);

        _box.TextChanged += (_, _) => Fill();
        _box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Down && _list.SelectedIndex < _list.Items.Count - 1) { _list.SelectedIndex++; e.Handled = true; }
            else if (e.KeyCode == Keys.Up && _list.SelectedIndex > 0) { _list.SelectedIndex--; e.Handled = true; }
            else if (e.KeyCode == Keys.Enter) { Accept(); e.Handled = e.SuppressKeyPress = true; }
        };
        _list.DoubleClick += (_, _) => Accept();
        Deactivate += (_, _) => { if (DialogResult == DialogResult.None) DialogResult = DialogResult.Cancel; };
        Shown += (_, _) => _box.Focus();
        Fill();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void Fill()
    {
        string q = _box.Text.Trim();
        _shown = _all.Where(p => q.Length == 0 || (p.Title + " " + p.Group).Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var p in _shown) _list.Items.Add(p.Title);
        _list.EndUpdate();
        if (_list.Items.Count > 0) _list.SelectedIndex = 0;
    }

    private void DrawRow(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _shown.Count) return;
        var p = _shown[e.Index];
        bool sel = (e.State & DrawItemState.Selected) != 0;
        using var bg = new SolidBrush(sel ? Color.FromArgb(0xdc, 0xf1, 0xe2) : Color.White);
        e.Graphics.FillRectangle(bg, e.Bounds);
        using var iconFont = new Font("Segoe UI Symbol", 11f);
        using var green = new SolidBrush(Ui.Green);
        using var dark = new SolidBrush(Color.FromArgb(0x1e, 0x2a, 0x22));
        using var muted = new SolidBrush(Ui.Muted);
        e.Graphics.DrawString(p.Icon, iconFont, green, e.Bounds.X + Ui.S(8), e.Bounds.Y + Ui.S(4));
        e.Graphics.DrawString(p.Title, _list.Font, dark, e.Bounds.X + Ui.S(42), e.Bounds.Y + Ui.S(3));
        var size = e.Graphics.MeasureString(p.Group, Ui.SmallFont);
        e.Graphics.DrawString(p.Group, Ui.SmallFont, muted, e.Bounds.Right - size.Width - Ui.S(10), e.Bounds.Y + Ui.S(7));
    }

    private void Accept()
    {
        if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _shown.Count) return;
        Chosen = _shown[_list.SelectedIndex].Title;
        DialogResult = DialogResult.OK;
    }
}

/// <summary>Keyboard shortcuts and a few tips (F1).</summary>
public class HelpForm : Form
{
    public HelpForm()
    {
        Text = "Tea Estate - quick help";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(Ui.S(600), Ui.S(500));
        Font = Ui.BaseFont;
        BackColor = Color.White;

        var text = new Label
        {
            Left = Ui.S(22), Top = Ui.S(16), Width = Ui.S(556), Height = Ui.S(420), Font = new Font("Consolas", 10f), ForeColor = Color.FromArgb(0x1e, 0x2a, 0x22),
            Text =
                "KEYBOARD\n" +
                "  Ctrl+K              Go to any page (type to search)\n" +
                "  Ctrl+Left / Right   Previous / next month\n" +
                "  Ctrl+T              Jump to the current month\n" +
                "  Ctrl+PgUp / PgDn    Previous / next page in the menu\n" +
                "  Alt+Left            Back to the page you were on\n" +
                "  Ctrl+E              Export this month to Excel\n" +
                "  F5                  Refresh this page\n" +
                "  F1                  This help\n" +
                "  Enter               Save a cell and move down\n\n" +
                "TIPS\n" +
                "  - Yellow cells are for typing; each one saves when you\n" +
                "    leave it (see \"Saved\" at the bottom right).\n" +
                "  - Green figures are carried over from last month.\n" +
                "  - On the Dashboard, click a tile or a chart's link to open\n" +
                "    that page.\n" +
                "  - The month arrows in every page title change the month.\n" +
                "  - The \u2630 button collapses the left menu to icons.\n" +
                "  - \"\u2139 Tips\" in a page title hides / shows the explanation.",
        };
        var ok = new PillButton("Close") { Left = Ui.S(476), Top = Ui.S(448), Fill = Ui.Green, FillHover = Color.FromArgb(0x3a, 0x92, 0x60), TextColor = Color.White };
        ok.Click += (_, _) => Close();
        Controls.Add(text);
        Controls.Add(ok);
        AcceptButton = null;
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode is Keys.Escape or Keys.F1) Close(); };
    }
}
