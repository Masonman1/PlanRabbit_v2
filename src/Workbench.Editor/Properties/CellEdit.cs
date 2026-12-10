namespace Workbench.Editor;

internal sealed class CellEdit
{
    internal IComputedRow? Row { get; private set; }

    internal string Column { get; private set; } = "";

    internal string? Typed { get; private set; }

    internal string Origin { get; private set; } = "";

    internal string Group { get; private set; } = "";

    internal string KeyName { get; private set; } = "";

    internal bool Open { get; private set; }

    internal void Begin(
        IComputedRow row,
        string column,
        string origin,
        string keyName,
        string group)
    {
        Row = row;
        Column = column ?? "";
        Typed = null;
        Origin = origin ?? "";
        KeyName = keyName ?? "";
        Group = group ?? "";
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
        Group = "";
        Open = false;
    }
}
