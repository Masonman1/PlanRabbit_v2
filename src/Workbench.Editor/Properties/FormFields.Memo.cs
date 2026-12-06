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

    internal static Control Create(string? key, string? value)
    {
        FormFields.MarkMemo(key ?? "");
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
