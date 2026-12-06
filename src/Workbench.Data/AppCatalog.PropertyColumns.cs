using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class AppCatalog
{
    public const string TypeNumber = "Number";

    public const string TypeText = "Text";

    public const string TypeCheckBox = "CheckBox";

    public const string TypeColor = "Color";

    public const string TypeMemo = "Memo";

    public static IReadOnlyList<string> PropertyTypes { get; } = new[]
    {
        TypeNumber,
        TypeText,
        TypeCheckBox,
        TypeColor,
        TypeMemo
    };

    public static bool AcceptsType(string? type)
    {
        foreach (var allowed in PropertyTypes)
        {
            if (string.Equals(allowed, type, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    internal static string SeedType(string? label)
    {
        return string.Equals(label, "Name", StringComparison.Ordinal) ? TypeText : TypeNumber;
    }

    private static void EnsurePropertyColumns(SqliteConnection connection, string table)
    {
        if (!JobSqlite.TableExists(connection, table))
            return;

        var addType = !HasColumn(connection, table, "Type");
        EnsureColumn(connection, table, "Type", "TEXT NOT NULL DEFAULT 'Number'");
        EnsureColumn(connection, table, "DecimalPlaces", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, table, "Hidden", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, table, "Units", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, table, "Locked", "INTEGER NOT NULL DEFAULT 0");
        if (!addType)
            return;

        connection.Execute(
            "UPDATE " + table + " SET Type = '" + TypeText + "' WHERE Name = 'Name'");
    }

    private static bool HasColumn(SqliteConnection connection, string table, string column)
    {
        var present = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pragma_table_info('" + table + "') WHERE name = '" + column + "'");
        return present != 0;
    }
}
