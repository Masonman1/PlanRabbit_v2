using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Tests.Support;
using Xunit;

namespace Workbench.Tests.Data.Preference;

public static class PreferenceDefaultTests
{
    [Fact]
    public static void MissingPreferenceReturnsTheDocumentedDefaultAndInsertsNothing()
    {
        using var workspace = new TempWorkspace("planrabbit-preference-missing-");
        var catalogPath = Path.Combine(workspace.Root, "catalog.sqlite");
        TempCatalog.CreateCurrent(catalogPath);
        var preference = new AppPreference(new AppCatalog(catalogPath));

        Assert.Null(preference.Read(AppPreference.ShowDefaultsTabKey));
        Assert.Null(preference.Read(AppPreference.LineWidthKey));
        Assert.Null(preference.Read(AppPreference.InvertKey));
        Assert.Null(preference.Read(AppPreference.SnapPointsKey));
        Assert.False(preference.ReadShowDefaultsTab());
        Assert.Equal(1, preference.ReadLineWidth());
        Assert.False(preference.ReadInvert());
        Assert.False(preference.ReadSnap());
        Assert.Equal(0, CountPreferences(catalogPath));
    }

    [Fact]
    public static void LineWidthBelowHalfReadsAsHalfAndSnapIsOnForAnyValueOtherThanZero()
    {
        using var workspace = new TempWorkspace("planrabbit-preference-clamp-");
        var catalogPath = Path.Combine(workspace.Root, "catalog.sqlite");
        TempCatalog.CreateCurrent(catalogPath);
        var preference = new AppPreference(new AppCatalog(catalogPath));
        preference.Write(new Workbench.Domain.Preference
        {
            Key = AppPreference.LineWidthKey,
            Value = "0.25"
        });
        SqliteConnection.ClearAllPools();
        Assert.Equal("0.25", ReadPreference(catalogPath, AppPreference.LineWidthKey));
        Assert.Equal(0.5, preference.ReadLineWidth());

        preference.Write(new Workbench.Domain.Preference
        {
            Key = AppPreference.SnapPointsKey,
            Value = "2"
        });
        SqliteConnection.ClearAllPools();
        Assert.Equal("2", ReadPreference(catalogPath, AppPreference.SnapPointsKey));
        Assert.True(preference.ReadSnap());

        preference.Write(new Workbench.Domain.Preference
        {
            Key = AppPreference.SnapPointsKey,
            Value = "0"
        });
        SqliteConnection.ClearAllPools();
        Assert.Equal("0", ReadPreference(catalogPath, AppPreference.SnapPointsKey));
        Assert.False(preference.ReadSnap());
    }

    private static long CountPreferences(string catalogPath)
    {
        using var connection = TempCatalog.OpenRead(catalogPath);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Preference";
        return (long)command.ExecuteScalar()!;
    }

    private static string ReadPreference(string catalogPath, string key)
    {
        using var connection = TempCatalog.OpenRead(catalogPath);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM Preference WHERE Key = $key";
        command.Parameters.AddWithValue("$key", key);
        var value = command.ExecuteScalar();
        Assert.True(value is string, key);
        return (string)value;
    }
}
