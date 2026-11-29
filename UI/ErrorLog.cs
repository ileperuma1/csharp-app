namespace TeaEstate;

/// <summary>Shows a readable message for an unexpected error and keeps the full details in %LOCALAPPDATA%\TeaEstate\error.log.</summary>
public static class ErrorLog
{
    private static string FilePath => Path.Combine(ConnectionSettings.Dir, "error.log");

    public static void Write(string context, Exception ex)
    {
        try
        {
            Directory.CreateDirectory(ConnectionSettings.Dir);
            File.AppendAllText(FilePath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}\n{ex}\n\n");
        }
        catch { /* logging must never fail the program */ }
    }

    public static void Show(string context, Exception ex)
    {
        Write(context, ex);
        var lines = (ex.StackTrace ?? "").Split('\n').Take(3).Select(l => l.Trim());
        MessageBox.Show(
            $"{context} failed.\n\n{ex.GetType().Name}: {ex.Message}\n\n{string.Join("\n", lines)}\n\n(Full details saved in:\n{FilePath})",
            "Tea Estate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
