namespace TeaEstate;

/// <summary>Asks where the MySQL server is (this PC or another PC on the network) and which database name to use.</summary>
public class ConnectForm : Form
{
    private readonly TextBox _server = new(), _port = new(), _db = new(), _user = new(), _pass = new() { UseSystemPasswordChar = true };
    private readonly Label _msg = new();
    public ConnectionSettings Result { get; private set; } = new();

    public ConnectForm(ConnectionSettings? current)
    {
        var c = current ?? new ConnectionSettings();
        Text = "Tea Estate - database connection";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = Ui.BaseFont;
        ClientSize = new Size(Ui.S(600), Ui.S(470));

        int left = Ui.S(16), fieldLeft = Ui.S(190), fieldW = Ui.S(260), rowH = Ui.S(38);
        var intro = new Label
        {
            Left = left, Top = Ui.S(12), Width = Ui.S(568), Height = Ui.S(96),
            Text = "The data is kept in MySQL on ONE PC. On that PC type  localhost.  On the other PC type that PC's network address " +
                   "(for example 192.168.1.10) - find it with the command  ipconfig  on the server PC.",
        };
        Controls.Add(intro);

        int y = Ui.S(116);
        void Field(string label, TextBox box, string text, string? note = null)
        {
            Controls.Add(new Label { Text = label, Left = left, Top = y + Ui.S(4), Width = Ui.S(170), Height = Ui.S(26) });
            box.Left = fieldLeft; box.Top = y; box.Width = fieldW; box.Text = text;
            Controls.Add(box);
            if (note != null) Controls.Add(new Label { Text = note, Left = fieldLeft + fieldW + Ui.S(8), Top = y + Ui.S(4), Width = Ui.S(130), Height = Ui.S(40), ForeColor = Ui.Muted, Font = Ui.SmallFont });
            y += rowH;
        }
        Field("Server (PC address)", _server, c.Server);
        Field("Port", _port, c.Port.ToString());
        Field("Database name", _db, c.Database, "any name; created if it does not exist");
        Field("User name", _user, c.User);
        Field("Password", _pass, c.Password);

        _msg.Left = left; _msg.Top = y + Ui.S(6); _msg.Width = Ui.S(568); _msg.Height = Ui.S(64);
        Controls.Add(_msg);

        int by = Ui.S(414), bh = Ui.S(36);
        var test = new Button { Text = "Test connection", Left = left, Top = by, Width = Ui.S(160), Height = bh };
        var ok = new Button { Text = "Connect", Left = Ui.S(372), Top = by, Width = Ui.S(104), Height = bh };
        var cancel = new Button { Text = "Cancel", Left = Ui.S(482), Top = by, Width = Ui.S(102), Height = bh, DialogResult = DialogResult.Cancel };
        test.Click += (_, _) => Check(false);
        ok.Click += (_, _) => Check(true);
        Controls.AddRange(new Control[] { test, ok, cancel });
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private void Check(bool accept)
    {
        if (!int.TryParse(_port.Text, out int port) || port <= 0 || port > 65535) { Fail("The port must be a number (MySQL normally uses 3306)."); return; }
        if (_server.Text.Trim().Length == 0 || _db.Text.Trim().Length == 0 || _user.Text.Trim().Length == 0) { Fail("Server, database name and user name are required."); return; }
        var cfg = new ConnectionSettings { Server = _server.Text.Trim(), Port = port, Database = _db.Text.Trim(), User = _user.Text.Trim(), Password = _pass.Text };
        Cursor = Cursors.WaitCursor;
        string? problem;
        try { problem = Db.Test(cfg); }
        finally { Cursor = Cursors.Default; }
        if (problem != null) { Fail("Could not connect:\n" + problem); return; }
        _msg.ForeColor = Ui.GreenDark;
        _msg.Text = "Connection works.";
        if (accept)
        {
            Result = cfg;
            DialogResult = DialogResult.OK;
        }
    }

    private void Fail(string text)
    {
        _msg.ForeColor = Ui.Red;
        _msg.Text = text;
    }
}
