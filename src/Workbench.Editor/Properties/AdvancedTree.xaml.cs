using System.Collections.ObjectModel;
using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;
using Workbench.Data;

namespace Workbench.Editor;

public partial class AdvancedTree : UserControl
{
    private AdvancedRow? _row;

    private string _column = "";

    private string? _typed;

    private string _origin = "";

    private string _instanceId = "";

    private string _toolId = "";

    private string _group = "";

    private BagWrite _write;

    public AdvancedTree()
    {
        InitializeComponent();
        AdvancedGrid.CurrentCellValidating += CellValidating;
    }

    internal void Load()
    {
        var rows = new ObservableCollection<AdvancedRow>();
        try
        {
            var instanceId = OpenInstanceId();
            if (instanceId.Length > 0)
            {
                var store = OpenStore();
                if (store is not null)
                {
                    foreach (var pair in store.ReadInstanceBag(instanceId))
                        rows.Add(new AdvancedRow { PropertyKey = pair.Key, Value = pair.Value ?? "" });
                }
            }
            else if (TemplateTool(out var kind, out var toolId))
            {
                var catalog = new AppCatalog();
                var records = kind == FormBagKind.CustomTool
                    ? catalog.ReadToolBag(toolId)
                    : catalog.ReadToolProperties(toolId);
                foreach (var record in records)
                {
                    if (record is null || string.IsNullOrEmpty(record.Label))
                        continue;

                    rows.Add(new AdvancedRow
                    {
                        PropertyKey = record.Label,
                        Value = record.Formula ?? "",
                        Group = record.Group ?? ""
                    });
                }
            }
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }

        AdvancedGrid.ItemsSource = rows;
    }

    private void CellBegin(object sender, CurrentCellBeginEditEventArgs e)
    {
        _row = AdvancedGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedRow;
        _column = e.Column?.MappingName ?? "";
        _typed = null;
        _origin = _row is null ? "" : _row.Value ?? "";
        _instanceId = OpenInstanceId();
        _toolId = "";
        _group = "";
        _write = BagWrite.None;
        if (_instanceId.Length > 0)
            _write = BagWrite.Instance;
        else if (TemplateTool(out var kind, out var toolId))
        {
            _toolId = toolId;
            _group = _row?.Group ?? "";
            _write = kind == FormBagKind.CustomTool ? BagWrite.ToolBag : BagWrite.DefaultProperty;
        }
    }

    private void CellValidating(object? sender, CurrentCellValidatingEventArgs e)
    {
        _typed = e.NewValue?.ToString() ?? "";
        if (_column.Length == 0)
            _column = e.Column?.MappingName ?? "";
    }

    private void CellEnd(object sender, CurrentCellEndEditEventArgs e)
    {
        var row = _row ?? AdvancedGrid.GetRecordAtRowIndex(e.RowColumnIndex.RowIndex) as AdvancedRow;
        var column = _column;
        var text = _typed;
        var origin = _origin;
        var instanceId = _instanceId;
        var toolId = _toolId;
        var group = _group;
        var write = _write;
        var rowIndex = e.RowColumnIndex.RowIndex;
        _row = null;
        _column = "";
        _typed = null;
        _origin = "";
        _instanceId = "";
        _toolId = "";
        _group = "";
        _write = BagWrite.None;
        if (row is null || column != "Value" || text is null)
            return;

        if (string.Equals(text, origin, StringComparison.Ordinal))
            return;

        if (write == BagWrite.DefaultProperty)
        {
            WriteDefault(row, group, text, origin, rowIndex);
            return;
        }

        if (write == BagWrite.ToolBag)
        {
            WriteTool(row, toolId, text, origin, rowIndex);
            return;
        }

        if (instanceId.Length == 0 || string.IsNullOrEmpty(row.PropertyKey))
        {
            Restore(row, origin, rowIndex, "The value was not saved.");
            return;
        }

        var store = OpenStore();
        if (store is null)
        {
            Restore(row, origin, rowIndex, "The value was not saved.");
            return;
        }

        int written;
        try
        {
            written = store.UpdateBagValue(instanceId, row.PropertyKey, text);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            var message = string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
            Restore(row, origin, rowIndex, message);
            return;
        }

        if (written == 0)
        {
            Restore(row, origin, rowIndex, "The value was not saved.");
            return;
        }

        FormOpener.NoteGridWrite(row.PropertyKey);
        row.Value = store.ReadBagValue(instanceId, row.PropertyKey);
        AdvancedGrid.UpdateDataRow(rowIndex);
    }

    private void WriteDefault(AdvancedRow row, string group, string text, string origin, int rowIndex)
    {
        if (group.Length == 0 || string.IsNullOrEmpty(row.PropertyKey))
        {
            Restore(row, origin, rowIndex, "The value was not saved.");
            return;
        }

        var catalog = new AppCatalog();
        int written;
        try
        {
            written = catalog.WriteDefaultProperty(
                new PropertyRecord
                {
                    Group = group,
                    Label = row.PropertyKey,
                    Formula = text
                },
                "Formula");
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            var message = string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
            Restore(row, origin, rowIndex, message);
            return;
        }

        if (written == 0)
        {
            Restore(row, origin, rowIndex, "The value was not saved.");
            return;
        }

        var stored = catalog.ReadDefaultProperty(group, row.PropertyKey);
        FormOpener.NoteGridWrite(row.PropertyKey);
        row.Value = stored?.Formula ?? "";
        AdvancedGrid.UpdateDataRow(rowIndex);
    }

    private void WriteTool(AdvancedRow row, string toolId, string text, string origin, int rowIndex)
    {
        if (toolId.Length == 0 || string.IsNullOrEmpty(row.PropertyKey))
        {
            Restore(row, origin, rowIndex, "The value was not saved.");
            return;
        }

        var catalog = new AppCatalog();
        int written;
        try
        {
            written = catalog.UpdateToolBagFormula(toolId, row.PropertyKey, text);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            var message = string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
            Restore(row, origin, rowIndex, message);
            return;
        }

        if (written == 0)
        {
            Restore(row, origin, rowIndex, "The value was not saved.");
            return;
        }

        FormOpener.NoteGridWrite(row.PropertyKey);
        row.Value = catalog.ReadToolBagFormula(toolId, row.PropertyKey);
        AdvancedGrid.UpdateDataRow(rowIndex);
    }

    private bool TemplateTool(out FormBagKind kind, out string toolId)
    {
        kind = FormBagKind.DefaultTool;
        toolId = "";
        if (Window.GetWindow(this) is not MainWindow window || !window.TemplateAdvancedOpen)
            return false;

        if (!FormOpener.IsOpen)
            return false;

        if (FormOpener.Kind is not (FormBagKind.DefaultTool or FormBagKind.CustomTool))
            return false;

        var id = FormOpener.ToolId ?? "";
        if (id.Length == 0)
            return false;

        kind = FormOpener.Kind;
        toolId = id;
        return true;
    }

    private void Restore(AdvancedRow row, string origin, int rowIndex, string message)
    {
        row.Value = origin;
        AdvancedGrid.UpdateDataRow(rowIndex);
        var owner = Window.GetWindow(this);
        if (owner is null)
            MessageBox.Show(message, "Advanced", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show(owner, message, "Advanced", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private static string OpenInstanceId()
    {
        if (!FormOpener.IsOpen || FormOpener.Kind != FormBagKind.ExistingInstance)
            return "";

        return FormOpener.InstanceId ?? "";
    }

    private static GeometryStore? OpenStore()
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return null;

        return new GeometryStore(Path.Combine(JobStore.OpenFolder, "project.sqlite"));
    }

    internal sealed class AdvancedRow
    {
        public string PropertyKey { get; set; } = "";

        public string Value { get; set; } = "";

        public string Group { get; set; } = "";
    }

    private enum BagWrite
    {
        None,
        Instance,
        DefaultProperty,
        ToolBag
    }
}
