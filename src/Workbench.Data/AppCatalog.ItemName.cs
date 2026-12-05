namespace Workbench.Data;

public partial class AppCatalog
{
    public string ReadItemName(string toolId)
    {
        if (string.IsNullOrEmpty(toolId))
            return "";

        foreach (var row in ReadToolProperties(toolId))
        {
            if (string.Equals(row.Label, ScaffoldName, StringComparison.Ordinal))
                return row.Formula ?? "";
        }

        return "";
    }
}
