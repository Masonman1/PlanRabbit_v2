using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Text;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private const string FormLayoutKey = "form-layout";

    private readonly List<string> _formOrder = new();

    private readonly HashSet<string> _formShown = new(StringComparer.Ordinal);

    private readonly Dictionary<string, double> _formWidths = new(StringComparer.Ordinal);

    private readonly Dictionary<string, double> _formHeights = new(StringComparer.Ordinal);

    private string _formLayoutSaved = "";

    private bool _formLayoutReady;

    private bool _formLaidOut;

    private FormDialog? _openForm;

    internal void EnsureFormLayout()
    {
        if (_formLayoutReady)
            return;

        string stored;
        try
        {
            stored = new AppPreference().Read(FormLayoutKey).Value ?? "";
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            _formLayoutReady = true;
            return;
        }
        catch (Exception error) when (LayoutFault(error))
        {
            return;
        }

        _formLayoutReady = true;
        if (!TryReadFormLayout(stored))
            return;

        _formLaidOut = true;
        _formLayoutSaved = FormatFormLayout();
    }

    internal void RememberFormLayout(IReadOnlyList<string> order, IReadOnlyList<string> shown)
    {
        _formOrder.Clear();
        _formOrder.AddRange(order);
        _formShown.Clear();
        foreach (var key in shown)
        {
            if (!string.IsNullOrEmpty(key))
                _formShown.Add(key);
        }

        _formLaidOut = true;
        SaveFormLayout();
        _openForm?.ApplySurface();
    }

    internal void HoldFormWidth(string key, double width)
    {
        if (string.IsNullOrEmpty(key))
            return;

        _formWidths[key] = FormFields.Snap(width);
    }

    internal void HoldFormHeight(string key, double height)
    {
        if (string.IsNullOrEmpty(key))
            return;

        _formHeights[key] = FormFields.Snap(height);
    }

    internal IReadOnlyList<string> FormLayoutOrder()
    {
        return _formOrder;
    }

    internal void AttachForm(FormDialog dialog)
    {
        _openForm = dialog;
    }

    internal void DetachForm(FormDialog dialog)
    {
        if (ReferenceEquals(_openForm, dialog))
            _openForm = null;
    }

    internal bool ShowsOnForm(string key)
    {
        if (string.IsNullOrEmpty(key))
            return false;

        if (!_formLaidOut)
            return IsScaffoldKey(key);

        return _formShown.Contains(key);
    }

    internal static bool IsScaffoldKey(string key)
    {
        return string.Equals(key, AppCatalog.ScaffoldName, StringComparison.Ordinal)
            || string.Equals(key, AppCatalog.ScaffoldColor, StringComparison.Ordinal)
            || string.Equals(key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal)
            || string.Equals(key, AppCatalog.ScaffoldIncludeOnProposal, StringComparison.Ordinal)
            || string.Equals(key, AppCatalog.ScaffoldIsAlternate, StringComparison.Ordinal);
    }

    private IReadOnlyList<PropertyKey> FormOrder(IReadOnlyList<PropertyKey> keys)
    {
        if (_formOrder.Count == 0)
            return keys;

        var byKey = new Dictionary<string, PropertyKey>(StringComparer.Ordinal);
        foreach (var key in keys)
            byKey[key.Key] = key;

        var ordered = new List<PropertyKey>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in _formOrder)
        {
            if (!byKey.TryGetValue(key, out var row) || !seen.Add(row.Key))
                continue;

            ordered.Add(row);
        }

        foreach (var key in keys)
        {
            if (seen.Add(key.Key))
                ordered.Add(key);
        }

        return ordered;
    }

    private void SaveFormLayout()
    {
        var text = FormatFormLayout();
        if (string.Equals(text, _formLayoutSaved, StringComparison.Ordinal))
            return;

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = FormLayoutKey,
                Value = text
            });
            _formLayoutSaved = text;
        }
        catch (Exception error) when (LayoutFault(error))
        {
        }
    }

    private string FormatFormLayout()
    {
        var lines = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in _formOrder)
        {
            if (string.IsNullOrEmpty(key) || !seen.Add(key))
                continue;

            var width = _formWidths.TryGetValue(key, out var storedWidth)
                ? storedWidth.ToString(CultureInfo.InvariantCulture)
                : "";
            var height = _formHeights.TryGetValue(key, out var storedHeight)
                ? storedHeight.ToString(CultureInfo.InvariantCulture)
                : "";
            lines.Add(string.Join("|", EscapeLayout(key), _formShown.Contains(key) ? "1" : "0", width, height));
        }

        return string.Join("\n", lines);
    }

    private bool TryReadFormLayout(string stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
            return false;

        var order = new List<string>();
        var shown = new HashSet<string>(StringComparer.Ordinal);
        var widths = new Dictionary<string, double>(StringComparer.Ordinal);
        var heights = new Dictionary<string, double>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in stored.Split('\n'))
        {
            var text = line.EndsWith('\r') ? line[..^1] : line;
            if (text.Length == 0)
                continue;

            if (!TryReadLayoutLine(text, out var key, out var onForm, out var width, out var height))
                return false;

            if (!seen.Add(key))
                return false;

            order.Add(key);
            if (onForm)
                shown.Add(key);

            if (width is not null)
                widths[key] = FormFields.Snap(width.Value);

            if (height is not null)
                heights[key] = FormFields.Snap(height.Value);
        }

        if (order.Count == 0)
            return false;

        _formOrder.Clear();
        _formOrder.AddRange(order);
        _formShown.Clear();
        foreach (var key in shown)
            _formShown.Add(key);

        _formWidths.Clear();
        _formHeights.Clear();
        foreach (var pair in widths)
        {
            _formWidths[pair.Key] = pair.Value;
            FormFields.SetWidth(pair.Key, pair.Value);
        }

        foreach (var pair in heights)
        {
            _formHeights[pair.Key] = pair.Value;
            FormFields.SetHeight(pair.Key, pair.Value);
        }

        return true;
    }

    private static bool TryReadLayoutLine(
        string text,
        out string key,
        out bool onForm,
        out double? width,
        out double? height)
    {
        key = "";
        onForm = false;
        width = null;
        height = null;
        var fields = SplitLayout(text);
        if (fields.Count != 4 || fields[0].Length == 0)
            return false;

        if (fields[1] != "0" && fields[1] != "1")
            return false;

        if (!TryLayoutSize(fields[2], out width) || !TryLayoutSize(fields[3], out height))
            return false;

        key = fields[0];
        onForm = fields[1] == "1";
        return true;
    }

    private static bool TryLayoutSize(string text, out double? size)
    {
        size = null;
        if (text.Length == 0)
            return true;

        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            || !double.IsFinite(value))
            return false;

        size = value;
        return true;
    }

    private static List<string> SplitLayout(string text)
    {
        var fields = new List<string>();
        var built = new StringBuilder();
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character == '\\' && index + 1 < text.Length)
            {
                index++;
                var escaped = text[index];
                if (escaped == 'n')
                    built.Append('\n');
                else if (escaped == 'r')
                    built.Append('\r');
                else
                    built.Append(escaped);

                continue;
            }

            if (character == '|')
            {
                fields.Add(built.ToString());
                built.Clear();
                continue;
            }

            built.Append(character);
        }

        fields.Add(built.ToString());
        return fields;
    }

    private static string EscapeLayout(string text)
    {
        return text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("|", "\\|", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }

    private static bool LayoutFault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }
}
