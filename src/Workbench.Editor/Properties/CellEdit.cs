namespace Workbench.Editor;

internal sealed class CellEdit
{
    internal AdvancedTree.AdvancedRow? Row { get; private set; }

    internal string Column { get; private set; } = "";

    internal string? Typed { get; private set; }

    internal string Origin { get; private set; } = "";

    internal string InstanceId { get; private set; } = "";

    internal string ToolId { get; private set; } = "";

    internal string Group { get; private set; } = "";

    internal string KeyName { get; private set; } = "";

    internal Bag Target { get; private set; }

    internal bool Open { get; private set; }

    internal void Begin(
        AdvancedTree.AdvancedRow row,
        string column,
        string origin,
        string keyName,
        string instanceId,
        string toolId,
        string group,
        Bag target)
    {
        Row = row;
        Column = column ?? "";
        Typed = null;
        Origin = origin ?? "";
        KeyName = keyName ?? "";
        InstanceId = instanceId ?? "";
        ToolId = toolId ?? "";
        Group = group ?? "";
        Target = target;
        Open = true;
    }

    internal void Note(string text, string column)
    {
        if (!Open)
            return;

        Typed = text ?? "";
        if (Column.Length == 0)
            Column = column ?? "";
    }

    internal void Clear()
    {
        Row = null;
        Column = "";
        Typed = null;
        Origin = "";
        KeyName = "";
        InstanceId = "";
        ToolId = "";
        Group = "";
        Target = Bag.None;
        Open = false;
    }

    internal enum Bag
    {
        None,
        Instance,
        DefaultProperty,
        ToolBag
    }
}
