using Microsoft.Data.Sqlite;

namespace Workbench.Tests.Support;

public sealed class TempWorkspace : IDisposable
{
    public TempWorkspace(string prefix)
    {
        Root = Path.Combine(Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(Root))
            Directory.Delete(Root, true);
    }
}
