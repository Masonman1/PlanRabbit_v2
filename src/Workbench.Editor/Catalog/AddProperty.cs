using System.IO;
using System.Windows;
using System.Windows.Controls;
using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public static class AddProperty
{
    public static bool Show(Window? owner, string toolId)
    {
        if (string.IsNullOrWhiteSpace(toolId))
            return false;

        var dialog = new AskDialog(toolId);
        if (owner is not null && owner.IsVisible)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        return dialog.ShowDialog() == true;
    }

    public static bool TryAdd(
        string toolId,
        string key,
        string label,
        string type,
        string unit,
        string? catalogPath = null)
    {
        if (string.IsNullOrWhiteSpace(toolId) || string.IsNullOrWhiteSpace(key))
            return false;

        var path = Resolve(catalogPath);
        new AppCatalog(path).LoadBag(toolId);
        return Write(path, toolId, key, label ?? "", type ?? "", unit ?? "");
    }

    private static bool Write(string path, string toolId, string key, string label, string type, string unit)
    {
        using var connection = Open(path);
        using var transaction = connection.BeginTransaction();
        var onTool = connection.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM ToolBag
            WHERE ToolId = @ToolId AND PropertyKey = @Key
            """,
            new { ToolId = toolId, Key = key },
            transaction);
        if (onTool != 0)
        {
            transaction.Rollback();
            return false;
        }

        var propertyKey = new PropertyKey
        {
            Key = key,
            Label = label,
            ValueType = type,
            Unit = unit
        };
        var stored = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM PropertyKey WHERE Key = @Key",
            propertyKey,
            transaction);
        if (stored == 0)
        {
            connection.Execute(
                """
                INSERT INTO PropertyKey (Key, Label, ValueType, Unit)
                VALUES (@Key, @Label, @ValueType, @Unit)
                """,
                propertyKey,
                transaction);
        }
        else
        {
            connection.Execute(
                """
                UPDATE PropertyKey
                SET Label = @Label, ValueType = @ValueType, Unit = @Unit
                WHERE Key = @Key
                """,
                propertyKey,
                transaction);
        }

        connection.Execute(
            """
            INSERT INTO ToolBag (ToolId, PropertyKey, Value)
            VALUES (@ToolId, @PropertyKey, @Value)
            """,
            new { ToolId = toolId, PropertyKey = key, Value = "" },
            transaction);
        transaction.Commit();
        return true;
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
        private readonly string _toolId;

        private readonly TextBox _key = new();

        private readonly TextBox _label = new();

        private readonly TextBox _type = new();

        private readonly TextBox _unit = new();

        private readonly TextBlock _refusal = new();

        public AskDialog(string toolId)
        {
            _toolId = toolId;
            Title = "Add property";
            Width = 360;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Content = Body();
            Loaded += (_, _) => _key.Focus();
        }

        private UIElement Body()
        {
            var panel = new StackPanel();
            panel.Children.Add(Caption("Key"));
            _key.Margin = new Thickness(12, 0, 12, 4);
            panel.Children.Add(_key);
            panel.Children.Add(Caption("Label"));
            _label.Margin = new Thickness(12, 0, 12, 4);
            panel.Children.Add(_label);
            panel.Children.Add(Caption("Type"));
            _type.Margin = new Thickness(12, 0, 12, 4);
            panel.Children.Add(_type);
            panel.Children.Add(Caption("Unit"));
            _unit.Margin = new Thickness(12, 0, 12, 4);
            panel.Children.Add(_unit);
            _refusal.Margin = new Thickness(12, 0, 12, 0);
            _refusal.TextWrapping = TextWrapping.Wrap;
            panel.Children.Add(_refusal);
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

        private static TextBlock Caption(string text)
        {
            return new TextBlock
            {
                Text = text,
                Margin = new Thickness(12, 8, 12, 4)
            };
        }

        private void AcceptClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_key.Text))
            {
                _refusal.Text = "Enter a key.";
                return;
            }

            if (!TryAdd(_toolId, _key.Text, _label.Text, _type.Text, _unit.Text))
            {
                _refusal.Text = "Duplicate key on that tool is refused.";
                return;
            }

            DialogResult = true;
        }
    }
}
