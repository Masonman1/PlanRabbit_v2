using System.IO;
using System.Windows;
using System.Windows.Controls;
using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public static class CopyTool
{
    public static ToolTemplate? Show(Window? owner, ToolTemplate tool)
    {
        if (tool is null || !IsDefault(tool))
            return null;

        var dialog = new AskDialog(tool);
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

        return dialog.Copied;
    }

    public static ToolTemplate? Copy(ToolTemplate tool, string name, string? catalogPath = null)
    {
        if (tool is null || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(tool.Id))
            return null;

        if (!IsDefault(tool))
            return null;

        var path = Resolve(catalogPath);
        new AppCatalog(path).LoadBag(tool.Id);
        return InsertCopy(path, tool.Id, name);
    }

    private static ToolTemplate? InsertCopy(string path, string toolId, string name)
    {
        using var connection = Open(path);
        using var transaction = connection.BeginTransaction();
        var stored = connection.QuerySingleOrDefault<ToolTemplate>(
            """
            SELECT Id, Kind, Name, SourceId, IsDefault
            FROM ToolTemplate
            WHERE Id = @Id
            """,
            new { Id = toolId },
            transaction);
        if (stored is null || !IsDefault(stored))
        {
            transaction.Rollback();
            return null;
        }

        var id = Guid.NewGuid().ToString("N");
        connection.Execute(
            """
            INSERT INTO ToolTemplate (Id, Kind, Name, SourceId, IsDefault)
            VALUES (@Id, @Kind, @Name, @SourceId, 0)
            """,
            new
            {
                Id = id,
                Kind = stored.Kind,
                Name = name,
                SourceId = stored.Id
            },
            transaction);
        connection.Execute(
            """
            INSERT INTO ToolBag (ToolId, PropertyKey, Value)
            SELECT @Id, PropertyKey, Value
            FROM ToolBag
            WHERE ToolId = @SourceId
            """,
            new { Id = id, SourceId = stored.Id },
            transaction);
        transaction.Commit();
        return new ToolTemplate
        {
            Id = id,
            Kind = stored.Kind,
            Name = name,
            SourceId = stored.Id,
            IsDefault = 0
        };
    }

    private static bool IsDefault(ToolTemplate tool)
    {
        return tool.IsDefault != 0
            || string.Equals(tool.Id, ToolTemplate.LinearDefaultId, StringComparison.Ordinal);
    }

    private static string Resolve(string? catalogPath)
    {
        return string.IsNullOrWhiteSpace(catalogPath) ? AppCatalog.DefaultPath() : catalogPath;
    }

    private static SqliteConnection Open(string path)
    {
        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private sealed class AskDialog : Window
    {
        private readonly ToolTemplate _tool;

        private readonly TextBox _name = new();

        public AskDialog(ToolTemplate tool)
        {
            _tool = tool;
            Title = "Copy";
            Width = 360;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Content = Body();
            Loaded += (_, _) => _name.Focus();
        }

        public ToolTemplate? Copied { get; private set; }

        private UIElement Body()
        {
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = "Name",
                Margin = new Thickness(12, 8, 12, 4)
            });
            _name.Margin = new Thickness(12, 0, 12, 4);
            panel.Children.Add(_name);
            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(12, 8, 12, 12)
            };
            var ok = new Button
            {
                Content = "OK",
                Width = 80,
                Margin = new Thickness(0, 0, 8, 0),
                IsDefault = true
            };
            ok.Click += AcceptClick;
            var cancel = new Button
            {
                Content = "Cancel",
                Width = 80,
                IsCancel = true
            };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            return panel;
        }

        private void AcceptClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_name.Text))
                return;

            var copy = Copy(_tool, _name.Text);
            if (copy is null)
                return;

            Copied = copy;
            DialogResult = true;
        }
    }
}
