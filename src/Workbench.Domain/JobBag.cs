namespace Workbench.Domain;

public class JobBag
{
    public Dictionary<string, string> Values { get; } = new();

    public Dictionary<string, string> Prices { get; } = new();
}
