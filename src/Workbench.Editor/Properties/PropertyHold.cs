using Workbench.Data;

namespace Workbench.Editor;

internal sealed class PropertyHold
{
    internal PropertyHold(PropertyTarget target, PropertyValue value)
    {
        Target = target;
        Value = value;
    }

    internal PropertyTarget Target { get; }

    internal PropertyValue Value { get; set; }
}
