using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class JobStore
{
    public string SaveProperties(long number, string name, string description)
    {
        return SaveProperties(_holder.Folder, _holder.Connection, number, name, description);
    }

    public string SaveProperties(string folder, SqliteConnection? held, long number, string name, string description)
    {
        if (held is null || string.IsNullOrEmpty(folder))
            throw new InvalidOperationException("A job is not open.");

        name = name?.Trim() ?? "";
        description ??= "";
        if (name.Length == 0)
            throw new ArgumentException("A name is required.");

        if (number <= 0)
            throw new ArgumentException("Number must be greater than zero.");

        if (number > int.MaxValue)
            throw new ArgumentException("Number is too large.");

        if (NumberTaken(number, folder))
            throw new ArgumentException("Number is already used.");

        var header = ReadHeader(folder, held);
        var source = folder;
        var leaf = FileNameSanitizer.FolderLeaf((int)number, name);
        var numberChanged = number != header.Number;
        var nameChanged = !string.Equals(name, header.Name, StringComparison.Ordinal);
        var rename = (numberChanged || nameChanged) && !string.Equals(Leaf(source), leaf, StringComparison.Ordinal);
        if (!rename)
        {
            WriteHeader(held, number, name, description, source);
            return source;
        }

        var parent = Path.GetDirectoryName(source);
        if (string.IsNullOrEmpty(parent))
            throw new ArgumentException("Job folder leaf is missing.");

        var target = Path.GetFullPath(Path.Combine(parent, leaf));
        if (!PathsEqual(target, source) && (Directory.Exists(target) || File.Exists(target)))
            throw new ArgumentException("Destination already has that folder.");

        Release();
        try
        {
            Relocate(source, target);
        }
        catch
        {
            Restore(source);
            throw;
        }

        try
        {
            WriteHeaderFile(target, number, name, description, target);
        }
        catch
        {
            TryRelocateBack(target, source);
            Restore(source);
            throw;
        }

        return target;
    }
}
