using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;

namespace Workbench.Editor;

internal static class CorruptOpen
{
    private const int Corrupt = 11;

    private const int NotADb = 26;

    internal enum Choice
    {
        Dismiss,
        Restore,
        Delete,
        Exit
    }

    internal static bool Is(Exception error)
    {
        return error is SqliteException sqlite
            && sqlite.SqliteErrorCode is Corrupt or NotADb;
    }

    internal static Choice Show(Window? owner, string? cause, bool restore)
    {
        if (owner is not null && !owner.IsLoaded)
            owner = null;

        var dialog = new CorruptDialog(cause ?? "", restore);
        if (owner is not null)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }

        dialog.ShowDialog();
        if (dialog.Chose == Choice.Exit)
            ExternalFault.Exit();

        return dialog.Chose;
    }

    private sealed class CorruptDialog : Window
    {
        internal CorruptDialog(string cause, bool restore)
        {
            Title = "";
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Content = Body(cause, restore);
        }

        internal Choice Chose { get; private set; }

        private UIElement Body(string cause, bool restore)
        {
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = cause,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(12, 12, 12, 0),
                MaxWidth = 420
            });
            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(12)
            };
            if (restore)
            {
                var again = new Button
                {
                    Content = "Restore Last Good",
                    Padding = new Thickness(12, 4, 12, 4),
                    IsDefault = true
                };
                again.Click += (_, _) =>
                {
                    Chose = Choice.Restore;
                    DialogResult = true;
                };
                buttons.Children.Add(again);
            }
            else
            {
                var delete = new Button
                {
                    Content = "Delete Job",
                    Margin = new Thickness(0, 0, 8, 0),
                    Padding = new Thickness(12, 4, 12, 4)
                };
                delete.Click += (_, _) =>
                {
                    Chose = Choice.Delete;
                    DialogResult = true;
                };
                var leave = new Button
                {
                    Content = "Exit",
                    Padding = new Thickness(12, 4, 12, 4)
                };
                leave.Click += (_, _) =>
                {
                    Chose = Choice.Exit;
                    DialogResult = true;
                };
                buttons.Children.Add(delete);
                buttons.Children.Add(leave);
            }

            panel.Children.Add(buttons);
            return panel;
        }
    }
}
