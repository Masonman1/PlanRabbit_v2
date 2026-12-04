using Workbench.Domain;

namespace Workbench.Editor;

internal readonly struct ComputeTarget
{
    internal static ComputeTarget Empty { get; } = new(null, "");

    internal ComputeTarget(GeometryInstance? instance, string? toolId)
    {
        Instance = instance;
        InstanceId = instance?.Id ?? "";
        ToolId = toolId ?? "";
    }

    internal string InstanceId { get; }

    internal GeometryInstance? Instance { get; }

    internal string ToolId { get; }

    internal static ComputeTarget ForInstance(GeometryInstance instance)
    {
        return new ComputeTarget(instance, "");
    }

    internal static ComputeTarget ForTool(string toolId)
    {
        return new ComputeTarget(null, toolId);
    }
}
