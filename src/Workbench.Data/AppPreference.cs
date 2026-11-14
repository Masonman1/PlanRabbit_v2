using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppPreference
{
    public const string LastStoreKey = "last-store";

    public const string LastJobKey = "last-job";

    public const string ShowDefaultsTabKey = "show-defaults-tab";

    private readonly AppCatalog _catalog;

    public AppPreference(AppCatalog catalog)
    {
        _catalog = catalog;
    }

    public AppPreference()
        : this(new AppCatalog())
    {
    }

    public Preference Read(string key)
    {
        using var connection = _catalog.Open();
        var row = connection.QuerySingleOrDefault<Preference>(
            "SELECT Key, Value FROM Preference WHERE Key = @Key",
            new { Key = key });
        if (row is null)
            throw new InvalidOperationException("Preference is missing.");

        return row;
    }

    public void Write(Preference preference)
    {
        using var connection = _catalog.Open();
        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM Preference WHERE Key = @Key",
            preference);
        if (count == 0)
        {
            connection.Execute(
                """
                INSERT INTO Preference (Key, Value)
                VALUES (@Key, @Value)
                """,
                preference);
            return;
        }

        connection.Execute(
            """
            UPDATE Preference
            SET Value = @Value
            WHERE Key = @Key
            """,
            preference);
    }

    public bool ReadShowDefaultsTab()
    {
        try
        {
            return Read(ShowDefaultsTabKey).Value == "1";
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            return false;
        }
    }

    public void WriteShowDefaultsTab(bool on)
    {
        Write(new Preference
        {
            Key = ShowDefaultsTabKey,
            Value = on ? "1" : "0"
        });
    }
}
