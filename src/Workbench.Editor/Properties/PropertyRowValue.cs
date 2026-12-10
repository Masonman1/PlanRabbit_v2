using System.Globalization;
using Workbench.Data;

namespace Workbench.Editor;

internal static class PropertyRowValue
{
    internal static PropertyValue From(PropertyValue value, AdvancedTree.AdvancedRow row)
    {
        var locked = string.Equals(row.Lock, "True", StringComparison.OrdinalIgnoreCase);
        int.TryParse(row.Lightbulb, NumberStyles.Integer, CultureInfo.InvariantCulture, out var input);
        return new PropertyValue
        {
            Name = value.Name,
            Formula = row.Formula ?? "",
            InputUnits = row.StoredInputUnits,
            Units = row.StoredOutputUnits,
            ValueType = value.ValueType,
            Input = input,
            Locked = locked,
            AdvancedGroup = row.AdvancedGroup ?? "",
            OrderIndex = row.OrderIndex,
            Type = row.Type ?? "",
            DecimalPlaces = row.DecimalPlaces,
            Hidden = row.Hidden,
            OnForm = row.OnForm ? 1 : 0,
            FormOrder = row.FormOrder,
            FormWidth = row.FormWidth ?? "",
            FormHeight = row.FormHeight ?? "",
            FormX = row.FormX ?? "",
            FormY = row.FormY ?? "",
            FormLabelGap = row.FormLabelGap ?? "",
            FormLeadingGap = row.FormLeadingGap ?? "",
            InputCondition = value.InputCondition,
            FormPlacement = value.FormPlacement,
            Label = value.Label,
            Unit = value.Unit
        };
    }
}
