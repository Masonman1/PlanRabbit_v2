using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public static class SaveDefaultTool
{
    public static void SaveFormula(Definition definition, string? catalogPath = null)
    {
        if (definition is null)
            throw new ArgumentNullException(nameof(definition));

        var path = string.IsNullOrWhiteSpace(catalogPath) ? AppCatalog.DefaultPath() : catalogPath;
        new AppCatalog(path).SaveDefinition(definition);
    }
}
