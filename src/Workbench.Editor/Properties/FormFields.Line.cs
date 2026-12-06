using System.Windows.Controls;
using Workbench.Data;

namespace Workbench.Editor;

internal static class LineField
{
    internal static bool Matches(string? type)
    {
        return string.Equals(type, AppCatalog.TypeText, StringComparison.Ordinal);
    }

    internal static TextBox Create(string? value)
    {
        return new TextBox
        {
            Text = value ?? ""
        };
    }
}
