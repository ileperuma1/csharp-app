namespace TeaEstate;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.ThreadException += (_, e) => ErrorLog.Show("An action", e.Exception);
        if (!Connect()) return;
        OfferFirstImport();
        Application.Run(new MainForm());
    }

    /// <summary>Open the saved connection; if there is none (or it fails) show the connection screen until it works.</summary>
    private static bool Connect()
    {
        var cfg = ConnectionSettings.Load();
        while (true)
        {
            if (cfg != null)
            {
                try
                {
                    Db.Initialize(cfg);
                    return true;
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Could not connect to the database:\n\n" + ex.Message +
                        "\n\nCheck that the server PC is switched on and MySQL is running.", "Tea Estate",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            using var dlg = new ConnectForm(cfg);
            if (dlg.ShowDialog() != DialogResult.OK) return false;
            cfg = dlg.Result;
            cfg.Save();
        }
    }

    /// <summary>A brand-new empty database: offer to load the bundled October 2026 data (only ever asked on the first PC).</summary>
    private static void OfferFirstImport()
    {
        try
        {
            if (Convert.ToInt64(Db.Scalar("SELECT COUNT(*) FROM employees") ?? 0L) > 0) return;
            var seed = Path.Combine(AppContext.BaseDirectory, "tea_estate.db");
            if (!File.Exists(seed)) return;
            if (!Ui.Confirm("The database is empty.\n\nLoad your existing data (October 2026) from the bundled tea_estate.db now?")) return;
            SqliteTransfer.ImportFrom(seed);
            Ui.Info("Your data has been loaded.");
        }
        catch (Exception ex)
        {
            Ui.Warn("The data could not be loaded:\n\n" + ex.Message);
        }
    }
}
