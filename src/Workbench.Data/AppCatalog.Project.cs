using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppCatalog
{
    public JobBag LoadTemplate()
    {
        using var connection = Open();
        var template = new JobBag();
        foreach (var row in connection.Query<ProjectRow>(
            "SELECT Key, Value FROM ProjectTemplate ORDER BY Key"))
            template.Values[row.Key] = row.Value;

        foreach (var row in connection.Query<ProjectRow>(
            "SELECT Key, Value FROM ProjectTemplatePrice ORDER BY Key"))
            template.Prices[row.Key] = row.Value;

        return template;
    }

    private sealed class ProjectRow
    {
        public string Key { get; set; } = "";

        public string Value { get; set; } = "";
    }
}
