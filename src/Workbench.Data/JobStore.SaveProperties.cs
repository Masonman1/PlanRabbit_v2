namespace Workbench.Data;

public partial class JobStore
{
    public string SaveProperties(long number, string name, string description)
    {
        if (!IsOpen || _held is null || _openFolder.Length == 0)
            throw new InvalidOperationException("A job is not open.");

        name = name?.Trim() ?? "";
        description ??= "";
        if (name.Length == 0)
            throw new ArgumentException("A name is required.");

        if (number <= 0)
            throw new ArgumentException("Number must be greater than zero.");

        if (number > int.MaxValue)
            throw new ArgumentException("Number is too large.");

        if (NumberTaken(number, _openFolder))
            throw new ArgumentException("Number is already used.");

        var header = ReadHeader();
        var source = _openFolder;
        var leaf = FileNameSanitizer.FolderLeaf((int)number, name);
        var numberChanged = number != header.Number;
        var nameChanged = !string.Equals(name, header.Name, StringComparison.Ordinal);
        var rename = (numberChanged || nameChanged) && !string.Equals(Leaf(source), leaf, StringComparison.Ordinal);
        if (!rename)
        {
            WriteHeader(_held, number, name, description, source);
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
