namespace Workbench.Data;

public partial class JobStore
{
    public static string JobFile(string? filePath, bool required = false)
    {
        return JobFileFor(_openFolder, filePath, required);
    }

    public static string JobFileFor(string? folder, string? filePath, bool required = false)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            if (required)
                throw new InvalidOperationException("Page file is missing.");

            return "";
        }

        if (string.IsNullOrWhiteSpace(folder))
        {
            if (required)
                throw new InvalidOperationException("A job is not open.");

            return "";
        }

        try
        {
            return Path.IsPathRooted(filePath)
                ? Path.GetFullPath(filePath)
                : Path.GetFullPath(Path.Combine(folder, filePath));
        }
        catch (Exception error) when (!required
            && error is ArgumentException
                or NotSupportedException
                or PathTooLongException
                or IOException)
        {
            return "";
        }
    }
}
