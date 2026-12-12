using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Tests.Support;
using Xunit;

namespace Workbench.Tests.Data.Job;

public static class JobLastGoodTests
{
    private static readonly TimeSpan PulseWindow = TimeSpan.FromSeconds(5);

    [Fact]
    public static void WatchOnAHealthyJobWritesProjectSqliteLastgood()
    {
        using var workspace = new TempWorkspace("planrabbit-lastgood-");
        var folder = TempJob.CreateFolder(workspace.Root);
        WriteMarker(folder, "healthy");
        var last = LastGoodPath(folder);
        Assert.False(File.Exists(last));
        try
        {
            JobLastGood.Watch(folder);
            Assert.True(WaitUntil(() => File.Exists(last), PulseWindow));
            Assert.Equal("healthy", ReadMarker(last));
        }
        finally
        {
            JobLastGood.Stop();
        }
    }

    [Fact]
    public static void ExistsReturnsTrueOnlyWhenThatFileIsPresent()
    {
        using var workspace = new TempWorkspace("planrabbit-lastgood-");
        var folder = TempJob.CreateFolder(workspace.Root);
        WriteMarker(folder, "present");
        Assert.False(JobLastGood.Exists(folder));
        File.WriteAllBytes(LastGoodPath(folder), new byte[] { 1 });
        Assert.True(JobLastGood.Exists(folder));
        File.Delete(LastGoodPath(folder));
        Assert.False(JobLastGood.Exists(folder));
    }

    [Fact]
    public static void ReplaceCopiesTheLastGoodFileOverTheLiveDatabaseAndRemovesTheWalAndShmFiles()
    {
        using var workspace = new TempWorkspace("planrabbit-lastgood-");
        var folder = TempJob.CreateFolder(workspace.Root);
        var database = TempJob.DatabasePath(folder);
        WriteMarker(folder, "saved");
        File.Copy(database, LastGoodPath(folder));
        WriteMarker(folder, "live");
        SqliteConnection.ClearAllPools();
        var wal = database + "-wal";
        var shm = database + "-shm";
        File.WriteAllBytes(wal, new byte[] { 1 });
        File.WriteAllBytes(shm, new byte[] { 1 });
        Assert.True(File.Exists(wal));
        Assert.True(File.Exists(shm));
        JobLastGood.Replace(folder);
        Assert.Equal("saved", ReadMarker(database));
        Assert.False(File.Exists(wal));
        Assert.False(File.Exists(shm));
    }

    [Fact]
    public static void AJobThatFailsQuickCheckDoesNotWriteALastGoodFile()
    {
        using var workspace = new TempWorkspace("planrabbit-lastgood-");
        var folder = TempJob.CreateFolder(workspace.Root);
        WriteMarker(folder, "bad");
        SqliteConnection.ClearAllPools();
        CorruptPageTwoCellCount(TempJob.DatabasePath(folder));
        Assert.False(QuickCheckIsOk(folder));
        var last = LastGoodPath(folder);
        try
        {
            JobLastGood.Watch(folder);
            WaitFull(PulseWindow);
            Assert.False(File.Exists(last));
        }
        finally
        {
            JobLastGood.Stop();
        }
    }

    [Fact]
    public static void StopClearsTheWatchSoALaterPulseDoesNotCopy()
    {
        using var workspace = new TempWorkspace("planrabbit-lastgood-");
        var folder = TempJob.CreateFolder(workspace.Root);
        WriteMarker(folder, "healthy");
        var last = LastGoodPath(folder);
        try
        {
            JobLastGood.Watch(folder);
            JobLastGood.Stop();
            WaitFull(PulseWindow);
            Assert.False(File.Exists(last));
        }
        finally
        {
            JobLastGood.Stop();
        }
    }

    private static void WriteMarker(string folder, string value)
    {
        using var connection = TempCatalog.OpenFile(TempJob.DatabasePath(folder));
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            CREATE TABLE IF NOT EXISTS Marker (
                Value TEXT NOT NULL
            );
            DELETE FROM Marker;
            INSERT INTO Marker (Value) VALUES ($value);
            """;
        command.Parameters.AddWithValue("$value", value);
        command.ExecuteNonQuery();
    }

    private static string ReadMarker(string path)
    {
        using var connection = TempCatalog.OpenRead(path);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM Marker";
        return (string)command.ExecuteScalar()!;
    }

    private static void CorruptPageTwoCellCount(string database)
    {
        var bytes = File.ReadAllBytes(database);
        var pageSize = (bytes[16] << 8) | bytes[17];
        if (pageSize == 1)
            pageSize = 65536;

        Assert.True(bytes.Length >= pageSize * 2);
        Assert.Equal(0x0D, bytes[pageSize]);
        bytes[pageSize + 3] = 0x7F;
        bytes[pageSize + 4] = 0xFF;
        File.WriteAllBytes(database, bytes);
    }

    private static bool QuickCheckIsOk(string folder)
    {
        try
        {
            using var connection = JobSqlite.Open(folder, SqliteOpenMode.ReadOnly);
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA quick_check;";
            using var reader = command.ExecuteReader();
            var count = 0;
            string? value = null;
            while (reader.Read())
            {
                count++;
                if (count > 1)
                    return false;

                value = reader.IsDBNull(0) ? null : reader.GetString(0);
            }

            return count == 1 && string.Equals(value, "ok", StringComparison.Ordinal);
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    private static string LastGoodPath(string folder)
    {
        return TempJob.DatabasePath(folder) + ".lastgood";
    }

    private static bool WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        var start = Environment.TickCount64;
        var limit = (long)timeout.TotalMilliseconds;
        while (Environment.TickCount64 - start < limit)
        {
            if (condition())
                return true;

            Thread.Sleep(15);
        }

        return condition();
    }

    private static void WaitFull(TimeSpan timeout)
    {
        Thread.Sleep(timeout);
    }
}
