using System.Windows.Controls;
using Workbench.Domain;

namespace Workbench.Editor;

internal static partial class FormFields
{
    internal static Control Create(PropertyKey key, string value)
    {
        var type = key is null ? "" : key.ValueType ?? "";
        var id = key is null ? "" : key.Key ?? "";
        Control control;
        if (BoolField.Matches(type))
            control = BoolField.Create(value);
        else if (ColorField.Matches(type))
            control = ColorField.Create(value);
        else if (MemoField.Matches(type))
            control = MemoField.Create(id, value);
        else if (NumberField.Matches(type))
            control = NumberField.Create(id, value);
        else
            control = LineField.Create(value);

        ApplySize(control, id);
        return control;
    }
}
