using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppPreference
{
    public const string SlopKey = "slop";

    public const string DwellKey = "dwell";

    public const string LastStoreKey = "last-store";

    public const string LastJobKey = "last-job";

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
            return new Preference { Key = key, Value = Default(key) };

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

    private static string Default(string key)
    {
        if (key == SnapPointsKey)
            return "1";

        if (key == SlopKey)
            return "10";

        if (key == DwellKey)
            return "400";

        return "";
    }
}
