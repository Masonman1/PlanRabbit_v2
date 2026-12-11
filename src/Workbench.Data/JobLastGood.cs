using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public static class JobLastGood
{
    private static readonly object Gate = new();

    private static System.Threading.Timer? _timer;

    private static string? _folder;

    private static int _busy;

    public static void Watch(string jobFolder)
    {
        lock (Gate)
        {
            _folder = jobFolder;
            _timer?.Dispose();
            _timer = new System.Threading.Timer(
                _ => Pulse(),
                null,
                TimeSpan.Zero,
                TimeSpan.FromMinutes(5));
        }
    }

    public static void Stop()
    {
        lock (Gate)
        {
            _timer?.Dispose();
            _timer = null;
            _folder = null;
        }
    }

    public static bool Exists(string jobFolder)
    {
        return File.Exists(Database(jobFolder) + ".lastgood");
    }

    public static void Replace(string jobFolder)
    {
        SqliteConnection.ClearAllPools();
        var database = Database(jobFolder);
        File.Delete(database + "-wal");
        File.Delete(database + "-shm");
        File.Copy(database + ".lastgood", database, true);
    }

    private static void Pulse()
    {
        if (System.Threading.Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        try
        {
            string? folder;
            lock (Gate)
                folder = _folder;

            if (string.IsNullOrEmpty(folder))
                return;

            TryCopy(folder);
        }
        catch
        {
        }
        finally
        {
            System.Threading.Interlocked.Exchange(ref _busy, 0);
        }
    }

    private static void TryCopy(string folder)
    {
        var database = Database(folder);
        var last = database + ".lastgood";
        var temp = database + ".lastgood.new";
        try
        {
            using var source = JobSqlite.Open(folder, SqliteOpenMode.ReadOnly);
            if (!Passed(source))
                return;

            Remove(temp);
            Remove(temp + "-wal");
            Remove(temp + "-shm");
            Remove(temp + "-journal");
            using (var destination = new SqliteConnection(TempConnection(temp)))
            {
                destination.Open();
                using var command = destination.CreateCommand();
                command.CommandText = "PRAGMA journal_mode=DELETE;";
                var mode = command.ExecuteScalar() as string;
                if (!string.Equals(mode, "delete", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Journal mode is not DELETE.");

                source.BackupDatabase(destination);
            }

            if (File.Exists(temp + "-wal") || File.Exists(temp + "-shm") || File.Exists(temp + "-journal"))
                throw new IOException("Last-good copy is not one file.");

            if (File.Exists(last))
                File.Replace(temp, last, null);
            else
                File.Move(temp, last);
        }
        catch
        {
            QuietDelete(temp);
            QuietDelete(temp + "-wal");
            QuietDelete(temp + "-shm");
            QuietDelete(temp + "-journal");
        }
    }

    private static bool Passed(SqliteConnection connection)
    {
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

    private static string TempConnection(string path)
    {
        return new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ConnectionString;
    }

    private static string Database(string jobFolder)
    {
        return Path.Combine(jobFolder, "project.sqlite");
    }

    private static void Remove(string path)
    {
        if (File.Exists(path))
            File.Delete(path);
    }

    private static void QuietDelete(string path)
    {
        try
        {
            Remove(path);
        }
        catch
        {
        }
    }
}
