namespace Workbench.Domain;

public class ToolTemplate
{
    public const string LinearDefaultId = "linear";

    public const string LinearKind = "linear";

    public const string LinearName = "Linear";

    public string Id { get; set; } = "";

    public string Kind { get; set; } = "";

    public string Name { get; set; } = "";

    public string SourceId { get; set; } = "";

    public long IsDefault { get; set; }
}
