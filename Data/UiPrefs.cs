using System.Text.Json;

namespace TeaEstate;

/// <summary>Look-and-feel choices of this PC (not shared through the database): the background photo and how strongly it is washed out.</summary>
public class UiPrefs
{
    /// <summary>Full path of a photo chosen by the user; null = the estate photo that comes with the program (bg.jpg).</summary>
    public string? BackgroundPath { get; set; }
    /// <summary>0 = photo at full strength ... 90 = very faint. Percent of white laid over the photo.</summary>
    public int Overlay { get; set; } = 18;
    /// <summary>Show the explanation text under each page title ("Tips" switch in every page header).</summary>
    public bool ShowTips { get; set; } = true;
    /// <summary>Left menu shown as icons only.</summary>
    public bool NavCollapsed { get; set; }

    public static UiPrefs Current { get; private set; } = Load();
    public static event Action? Changed;

    private static string FilePath => Path.Combine(ConnectionSettings.Dir, "ui.json");

    private static UiPrefs Load()
    {
        try
        {
            if (File.Exists(FilePath)) return JsonSerializer.Deserialize<UiPrefs>(File.ReadAllText(FilePath)) ?? new UiPrefs();
        }
        catch { /* use defaults */ }
        return new UiPrefs();
    }

    public static void SaveAndApply()
    {
        try
        {
            Directory.CreateDirectory(ConnectionSettings.Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* not fatal */ }
        Changed?.Invoke();
    }
}
