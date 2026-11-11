namespace Workbench.Domain;

public class GeometryInstance
{
    public string Id { get; set; } = "";

    public string ToolId { get; set; } = "";

    public string Name { get; set; } = "";

    public string Color { get; set; } = "";

    public bool Visible { get; set; } = true;

    public string Type { get; set; } = "";

    public List<GeometrySection> Sections { get; } = new();

    public GeometryBag Bag { get; set; } = new();
}
