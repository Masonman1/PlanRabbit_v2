using System.Windows;
using System.Windows.Controls;
using Workbench.Data;

namespace Workbench.Editor;

internal static class MemoField
{
    internal static bool Matches(string? type)
    {
        return string.Equals(type, AppCatalog.TypeMemo, StringComparison.Ordinal);
    }

    internal static Control Create(string? value)
    {
        return new TextBox
        {
            Text = value ?? "",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = FormFields.MemoHeight,
            VerticalContentAlignment = VerticalAlignment.Top,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
    }
}
