using Workbench.Domain;

namespace Workbench.Editor;

internal enum FormOpen
{
    DefaultTool,
    CustomTool,
    NewInstance,
    PageInstance,
    SummaryInstance
}

internal static class FormOpener
{
    private static int _session;

    private static bool _open;

    private static FormBagKind _kind;

    private static string _toolId = "";

    private static string _instanceId = "";

    private static IList<PropertyKey>? _keys;

    private static IDictionary<string, string>? _values;

    private static GeometryInstance? _instance;

    private static readonly HashSet<string> _gridWrote = new(StringComparer.Ordinal);

    internal static int Session => _session;

    internal static bool IsOpen => _open;

    internal static bool HasBag => _values is not null;

    internal static FormBagKind Kind => _kind;

    internal static string ToolId => _toolId;

    internal static string InstanceId => _instanceId;

    internal static GeometryInstance? Instance => _instance;

    internal static bool Show(
        MainWindow window,
        FormOpen open,
        IReadOnlyList<PropertyKey> keys,
        IDictionary<string, string> values,
        string refusal,
        GeometryInstance? instance = null,
        string? pageId = null,
        string? toolId = null)
    {
        _session++;
        _open = true;
        _gridWrote.Clear();
        _toolId = toolId ?? "";
        if (_toolId.Length == 0 && instance is not null)
            _toolId = instance.ToolId ?? "";

        _instance = instance;
        _instanceId = instance?.Id ?? "";
        _kind = KindOf(open, instance);
        _keys = keys as IList<PropertyKey>;
        _values = values;
        window.EnsureFormLayout();
        try
        {
            return FormDialog.Show(
                window,
                keys,
                values,
                refusal,
                Quantity(window, open, instance, pageId),
                _kind,
                _toolId);
        }
        finally
        {
            _open = false;
            _keys = null;
            _values = null;
            _gridWrote.Clear();
            window.LoadAdvanced();
        }
    }

    internal static void NoteGridWrite(string key)
    {
        if (!string.IsNullOrEmpty(key))
            _gridWrote.Add(key);
    }

    internal static bool GridWrote(string key)
    {
        return !string.IsNullOrEmpty(key) && _gridWrote.Contains(key);
    }

    internal static void Add(PropertyKey key)
    {
        if (string.IsNullOrEmpty(key.Key))
            return;

        if (_keys is not null)
        {
            PropertyKey? found = null;
            foreach (var row in _keys)
            {
                if (!string.Equals(row.Key, key.Key, StringComparison.Ordinal))
                    continue;

                found = row;
                break;
            }

            if (found is null)
                _keys.Add(key);
            else
            {
                found.Label = key.Label;
                found.ValueType = key.ValueType;
            }
        }

        if (_values is not null && !_values.ContainsKey(key.Key))
            _values[key.Key] = "";
    }

    internal static void Put(string key, string value)
    {
        if (_values is null || string.IsNullOrEmpty(key))
            return;

        _values[key] = value ?? "";
    }

    internal static void Drop(string key)
    {
        if (_values is null || string.IsNullOrEmpty(key))
            return;

        _values.Remove(key);
    }

    private static FormBagKind KindOf(FormOpen open, GeometryInstance? instance)
    {
        if (instance is not null && !string.IsNullOrEmpty(instance.Id))
            return FormBagKind.ExistingInstance;

        if (open == FormOpen.DefaultTool)
            return FormBagKind.DefaultTool;

        if (open == FormOpen.CustomTool)
            return FormBagKind.CustomTool;

        if (open == FormOpen.NewInstance)
            return FormBagKind.NewInstance;

        return FormBagKind.ExistingInstance;
    }

    private static string Quantity(MainWindow window, FormOpen open, GeometryInstance? instance, string? pageId)
    {
        if (open is FormOpen.DefaultTool or FormOpen.CustomTool or FormOpen.NewInstance)
            return "0";

        if (instance is null)
            return "0";

        if (open == FormOpen.PageInstance)
            return ListRowFormat.FormatLength(window.PageListLength(instance, SectionsOnPage(instance, pageId)));

        return ListRowFormat.FormatLength(MainWindow.JobLength(instance));
    }

    private static List<GeometrySection> SectionsOnPage(GeometryInstance instance, string? pageId)
    {
        var sections = new List<GeometrySection>();
        if (string.IsNullOrEmpty(pageId))
            return sections;

        foreach (var section in instance.Sections)
        {
            if (string.Equals(section.PageId, pageId, StringComparison.Ordinal))
                sections.Add(section);
        }

        return sections;
    }
}
