namespace Workbench.Domain;

public class ToolTemplate
{
    public const string LinearDefaultId = "linear";

    public const string LinearKind = "linear";

    public string Id { get; set; } = "";

    public string Kind { get; set; } = "";

    public long IsDefault { get; set; }
}
