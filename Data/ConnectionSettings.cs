using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TeaEstate;

/// <summary>Where the MySQL server is. Saved per Windows user in %LOCALAPPDATA%\TeaEstate\connection.json (password encrypted with Windows DPAPI).</summary>
public class ConnectionSettings
{
    public string Server { get; set; } = "localhost";
    public int Port { get; set; } = 3306;
    public string Database { get; set; } = "estatedb";
    public string User { get; set; } = "root";
    [JsonIgnore] public string Password { get; set; } = "";
    public string PasswordProtected { get; set; } = "";

    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TeaEstate");
    private static string FilePath => Path.Combine(Dir, "connection.json");

    public static ConnectionSettings? Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            var c = JsonSerializer.Deserialize<ConnectionSettings>(File.ReadAllText(FilePath));
            if (c == null) return null;
            if (c.PasswordProtected.Length > 0)
            {
                var raw = ProtectedData.Unprotect(Convert.FromBase64String(c.PasswordProtected), null, DataProtectionScope.CurrentUser);
                c.Password = Encoding.UTF8.GetString(raw);
            }
            return c;
        }
        catch { return null; }
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        PasswordProtected = Password.Length == 0 ? "" :
            Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(Password), null, DataProtectionScope.CurrentUser));
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
