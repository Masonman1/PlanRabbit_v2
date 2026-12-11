using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;

namespace Workbench.Editor;

internal static class ExternalFault
{
    private const string ShownMark = "\u0001";

    private const int SqlitePerm = 3;

    private const int SqliteBusy = 5;

    private const int SqliteLocked = 6;

    private const int SqliteReadOnly = 8;

    private const int SqliteIoErr = 10;

    private const int SqliteFull = 13;

    private const int SqliteCantOpen = 14;

    private const int SqliteAuth = 23;

    private static bool _leaving;

    internal enum Escape
    {
        Cancel,
        Exit
    }

    internal enum Choice
    {
        Retry,
        Escape
    }

    internal static string Shown => ShownMark;

    internal static bool Leaving => _leaving;

    internal static bool WasShown(string? message)
    {
        return string.Equals(message, ShownMark, StringComparison.Ordinal);
    }

    internal static bool Is(Exception error)
    {
        if (error is UnauthorizedAccessException)
            return true;

        if (error is Win32Exception win32)
            return win32.NativeErrorCode is 112 or 39 or 33 or 32 or 5;

        if (error is IOException)
            return true;

        if (error is SqliteException sqlite)
        {
            return sqlite.SqliteErrorCode is SqliteFull
                or SqliteBusy
                or SqliteLocked
                or SqlitePerm
                or SqliteReadOnly
                or SqliteIoErr
                or SqliteCantOpen
                or SqliteAuth;
        }

        return false;
    }

    internal static Choice Show(Window? owner, string? cause, Escape escape, bool retry = true)
    {
        if (owner is not null && !owner.IsLoaded)
            owner = null;

        var dialog = new FaultDialog(cause ?? "", escape, retry);
        if (owner is not null)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }

        dialog.ShowDialog();
        if (dialog.ChoseRetry)
            return Choice.Retry;

        if (escape == Escape.Exit)
            Leave();

        return Choice.Escape;
    }

    internal static void Exit()
    {
        Leave();
    }

    private static void Leave()
    {
        if (_leaving)
            return;

        _leaving = true;
        Application.Current?.Shutdown();
    }

    private sealed class FaultDialog : Window
    {
        internal FaultDialog(string cause, Escape escape, bool retry)
        {
            Title = "";
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Content = Body(cause, escape, retry);
        }

        internal bool ChoseRetry { get; private set; }

        private UIElement Body(string cause, Escape escape, bool retry)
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
            if (retry)
            {
                var again = new Button
                {
                    Content = "Retry",
                    Margin = new Thickness(0, 0, 8, 0),
                    Padding = new Thickness(12, 4, 12, 4),
                    IsDefault = true
                };
                again.Click += (_, _) =>
                {
                    ChoseRetry = true;
                    DialogResult = true;
                };
                buttons.Children.Add(again);
            }

            var leave = new Button
            {
                Content = escape == Escape.Exit ? "Exit" : "Cancel",
                Padding = new Thickness(12, 4, 12, 4),
                IsCancel = true,
                IsDefault = !retry
            };
            buttons.Children.Add(leave);
            panel.Children.Add(buttons);
            return panel;
        }
    }
}
