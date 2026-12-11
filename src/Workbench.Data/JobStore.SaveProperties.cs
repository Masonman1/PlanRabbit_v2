using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class JobStore
{
    public string? SaveProperties(
        string folder,
        SqliteConnection held,
        long number,
        string name,
        string description,
        out string storedFolder)
    {
        storedFolder = folder;
        name = name?.Trim() ?? "";
        description ??= "";
        if (name.Length == 0)
            return "A name is required.";

        if (number <= 0)
            return "Number must be greater than zero.";

        if (number > int.MaxValue)
            return "Number is too large.";

        if (NumberTaken(number, folder))
            return "Number is already used.";

        var header = ReadHeader(folder, held);
        var source = folder;
        var leaf = FileNameSanitizer.FolderLeaf((int)number, name);
        var numberChanged = number != header.Number;
        var nameChanged = !string.Equals(name, header.Name, StringComparison.Ordinal);
        var rename = (numberChanged || nameChanged) && !string.Equals(Leaf(source), leaf, StringComparison.Ordinal);
        if (!rename)
        {
            WriteHeader(held, number, name, description, source);
            storedFolder = source;
            return null;
        }

        var parent = Path.GetDirectoryName(source) ?? "";
        var target = Path.GetFullPath(Path.Combine(parent, leaf));
        if (!PathsEqual(target, source) && (Directory.Exists(target) || File.Exists(target)))
            return "Destination already has that folder.";

        held.Dispose();
        var refused = Relocate(source, target);
        if (refused is not null)
            return refused;

        try
        {
            WriteHeaderFile(target, number, name, description, target);
        }
        catch
        {
            TryRelocateBack(target, source);
            throw;
        }

        storedFolder = target;
        return null;
    }
}
