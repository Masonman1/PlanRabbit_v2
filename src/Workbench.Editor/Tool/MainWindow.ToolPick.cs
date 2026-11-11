using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void ToolPick(object sender, RoutedEventArgs e)
    {
        if (!PageHasScale())
            return;

        var chosen = LinearToolPick.Show(this, LinearToolList.Load());
        if (chosen is null)
            return;

        var instance = WriteArmedInstance(chosen);
        if (instance is null)
            return;

        ArmChosenTool(LinearToolList.IsDefault(chosen), chosen.Id);
        NextFinish = instance;
    }

    private void ArmInstanceTool(GeometryInstance instance)
    {
        if (!PageHasScale())
            return;

        var toolId = instance.ToolId;
        var defaultTool = string.IsNullOrEmpty(toolId)
            || string.Equals(toolId, LinearToolId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(toolId, ToolTemplate.LinearDefaultId, StringComparison.OrdinalIgnoreCase);
        ArmChosenTool(defaultTool, toolId);
    }

    private void ArmChosenTool(bool defaultTool, string toolId)
    {
        if (defaultTool)
            ToolArm();
        else
        {
            ArmedToolId = string.IsNullOrEmpty(toolId) ? LinearToolId : toolId;
            Draft = new GeometryDraft();
        }

        // Record, snap, and guide treat the sheet tool as armed only when its id is Linear.
        Sheet.ArmLinearDraft();
    }

    private GeometryInstance? WriteArmedInstance(ToolTemplate chosen)
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return null;

        var toolId = LinearToolList.IsDefault(chosen) || string.IsNullOrEmpty(chosen.Id)
            ? LinearToolId
            : chosen.Id;
        var instance = new GeometryInstance
        {
            Id = Guid.NewGuid().ToString("D"),
            ToolId = toolId
        };

        try
        {
            var path = Path.Combine(JobStore.OpenFolder, "project.sqlite");
            new GeometryStore(path).WriteInstance(instance);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return null;
        }

        return instance;
    }
}

public static class LinearToolList
{
    public static IReadOnlyList<ToolTemplate> Load()
    {
        return Order(Read());
    }

    public static IReadOnlyList<ToolTemplate> Order(IReadOnlyList<ToolTemplate> rows)
    {
        ToolTemplate? def = null;
        var custom = new List<ToolTemplate>();
        foreach (var tool in rows)
        {
            if (!IsLinear(tool))
                continue;

            if (IsDefault(tool))
                def = PreferDefault(def, tool);
            else
                custom.Add(tool);
        }

        custom.Sort(CompareName);
        def ??= DefaultTool();
        custom.Insert(0, def);
        return custom;
    }

    public static bool IsDefault(ToolTemplate tool)
    {
        return tool.IsDefault != 0
            || string.Equals(tool.Id, ToolTemplate.LinearDefaultId, StringComparison.Ordinal);
    }

    private static List<ToolTemplate> Read()
    {
        try
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = AppCatalog.DefaultPath(),
                Mode = SqliteOpenMode.ReadOnly
            };
            using var connection = new SqliteConnection(builder.ConnectionString);
            connection.Open();
            return connection.Query<ToolTemplate>(
                """
                SELECT Id, Kind, Name, SourceId, IsDefault
                FROM ToolTemplate
                WHERE Kind = @Kind
                """,
                new { Kind = ToolTemplate.LinearKind }).ToList();
        }
        catch (Exception)
        {
            return new List<ToolTemplate>();
        }
    }

    private static bool IsLinear(ToolTemplate tool)
    {
        return string.Equals(tool.Kind, ToolTemplate.LinearKind, StringComparison.OrdinalIgnoreCase);
    }

    private static ToolTemplate PreferDefault(ToolTemplate? current, ToolTemplate candidate)
    {
        if (current is null)
            return candidate;

        if (string.Equals(candidate.Id, ToolTemplate.LinearDefaultId, StringComparison.Ordinal)
            && !string.Equals(current.Id, ToolTemplate.LinearDefaultId, StringComparison.Ordinal))
            return candidate;

        return current;
    }

    private static ToolTemplate DefaultTool()
    {
        return new ToolTemplate
        {
            Id = ToolTemplate.LinearDefaultId,
            Kind = ToolTemplate.LinearKind,
            Name = ToolTemplate.LinearName,
            SourceId = "",
            IsDefault = 1
        };
    }

    private static int CompareName(ToolTemplate left, ToolTemplate right)
    {
        var name = string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
        if (name != 0)
            return name;

        return string.Compare(left.Id, right.Id, StringComparison.Ordinal);
    }
}

public sealed class LinearToolPick : Window
{
    private readonly ListBox _tools = new();

    public LinearToolPick(IReadOnlyList<ToolTemplate> tools)
    {
        Title = "Linear";
        Width = 360;
        Height = 420;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Content = Body(tools);
        PreviewKeyDown += OnPickKey;
    }

    public ToolTemplate? Chosen { get; private set; }

    public static ToolTemplate? Show(Window owner, IReadOnlyList<ToolTemplate> tools)
    {
        var dialog = new LinearToolPick(tools);
        if (owner is not null && owner.IsVisible)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        if (dialog.ShowDialog() != true)
            return null;

        return dialog.Chosen;
    }

    private UIElement Body(IReadOnlyList<ToolTemplate> tools)
    {
        var panel = new DockPanel();
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12)
        };
        DockPanel.SetDock(buttons, Dock.Bottom);
        var ok = new Button
        {
            Content = "OK",
            Width = 80,
            Margin = new Thickness(0, 0, 8, 0),
            IsDefault = true
        };
        ok.Click += (_, _) => Accept();
        var cancel = new Button
        {
            Content = "Cancel",
            Width = 80,
            IsCancel = true
        };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        _tools.Margin = new Thickness(12, 12, 12, 0);
        _tools.DisplayMemberPath = nameof(ToolTemplate.Name);
        foreach (var tool in tools)
            _tools.Items.Add(tool);

        if (_tools.Items.Count > 0)
            _tools.SelectedIndex = 0;

        _tools.MouseDoubleClick += (_, _) => Accept();
        panel.Children.Add(buttons);
        panel.Children.Add(_tools);
        return panel;
    }

    private void OnPickKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        e.Handled = true;
        Accept();
    }

    private void Accept()
    {
        if (_tools.SelectedItem is not ToolTemplate tool)
            return;

        Chosen = tool;
        DialogResult = true;
    }
}
