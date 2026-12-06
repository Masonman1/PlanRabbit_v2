using System.Windows.Controls;

namespace Workbench.Editor;

internal static partial class FormFields
{
    internal static Control Create(string? type, string? id, string? value)
    {
        var kind = type ?? "";
        Control control;
        if (BoolField.Matches(kind))
            control = BoolField.Create(value);
        else if (ColorField.Matches(kind))
            control = ColorField.Create(value);
        else if (MemoField.Matches(kind))
            control = MemoField.Create(id, value);
        else if (NumberField.Matches(kind))
            control = NumberField.Create(id, value);
        else
            control = LineField.Create(value);

        control.Tag = kind;
        ApplySize(control, id ?? "");
        return control;
    }

    internal static bool Same(Control control, string? type)
    {
        return string.Equals(control.Tag as string, type ?? "", StringComparison.Ordinal);
    }

    internal static string Read(Control control)
    {
        if (BoolField.Owns(control))
            return BoolField.Read(control);

        return control is TextBox text ? text.Text ?? "" : "";
    }
}
