namespace TeaEstate;

public class OwnerLine { public string Name = ""; public double Month, Ytd; public int Count; }
public class OwnerSheet
{
    public List<OwnerLine> Lines = new();
    public double TotalMonth, TotalYtd;
    public List<LedgerEntry> Entries = new();     // the owner entries dated in the month
}

public static partial class Calc
{
    public static readonly string[] DefaultOwnerCategories =
    {
        "Bungalow Employees (wages)", "Garden Maintenance", "Kitchen Staff", "Bungalow Maintenance", "Electricity Bill",
        "Telephone Bill", "Water Bill", "Painting", "Road Maintenance",
    };

    /// <summary>The owner's personal costs: every ledger entry whose category is an "Owner" category, for the month and the year to date.</summary>
    public static OwnerSheet OwnerSheetFor(int y, int m)
    {
        var (_, _, owner) = LedgerCategories();
        string first = Iso(new DateTime(y, m, 1)), last = Iso(new DateTime(y, m, DaysIn(y, m))), jan = Iso(new DateTime(y, 1, 1));
        var all = Db.Query("SELECT * FROM ledger_entries WHERE entry_date >= ? AND entry_date <= ? ORDER BY entry_date, id", jan, last);

        static string Key(string? s) => (s ?? "").Trim().ToLowerInvariant();
        bool InMonth(Row e) => string.CompareOrdinal(e.Str("entry_date") ?? "", first) >= 0;

        var sheet = new OwnerSheet();
        foreach (var name in owner)
        {
            var mine = all.Where(e => Key(e.Str("category")) == Key(name)).ToList();
            var month = mine.Where(InMonth).ToList();
            sheet.Lines.Add(new OwnerLine
            {
                Name = name, Ytd = mine.Sum(e => N(e.Dbl("amount"))), Month = month.Sum(e => N(e.Dbl("amount"))), Count = month.Count,
            });
        }
        sheet.TotalMonth = sheet.Lines.Sum(l => l.Month);
        sheet.TotalYtd = sheet.Lines.Sum(l => l.Ytd);
        var keys = owner.Select(Key).ToHashSet();
        sheet.Entries = all.Where(e => InMonth(e) && keys.Contains(Key(e.Str("category")))).Select(e => new LedgerEntry
        {
            Id = e.Int("id"), Date = e.Str("entry_date"), Category = e.Str("category"), Description = e.Str("description"),
            Amount = e.Dbl("amount"), Kind = "Owner", InMonth = true,
        }).ToList();
        return sheet;
    }
}
