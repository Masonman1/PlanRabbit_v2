using System.Windows;
using System.Windows.Input;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _rotateHooked;

    private bool _rotateApplying;

    private void RotateButtonsLoaded(object sender, RoutedEventArgs e)
    {
        if (_rotateHooked)
            return;

        _rotateHooked = true;
        Activated += (_, _) => ApplyRotateEnabled();
        LayoutUpdated += (_, _) => ApplyRotateEnabled();
        AddHandler(Mouse.MouseUpEvent, new MouseButtonEventHandler((_, _) => ApplyRotateEnabled()), true);
        ApplyRotateEnabled();
    }

    private void ApplyRotateEnabled()
    {
        if (_rotateApplying || RotateLeftItem is null || RotateRightItem is null || Rotate180Item is null || LevelItem is null || BatchRotateItem is null)
            return;

        var enabled = RotateReady();
        var batch = BatchRotateReady();
        if (RotateLeftItem.IsEnabled == enabled
            && RotateRightItem.IsEnabled == enabled
            && Rotate180Item.IsEnabled == enabled
            && LevelItem.IsEnabled == enabled
            && BatchRotateItem.IsEnabled == batch)
            return;

        _rotateApplying = true;
        RotateLeftItem.IsEnabled = enabled;
        RotateRightItem.IsEnabled = enabled;
        Rotate180Item.IsEnabled = enabled;
        LevelItem.IsEnabled = enabled;
        BatchRotateItem.IsEnabled = batch;
        _rotateApplying = false;
    }

    private bool RotateReady()
    {
        if (Session.Phase != JobSession.State.Open)
            return false;

        var tab = SelectedSheetTab();
        return tab is not null && !string.IsNullOrEmpty(tab.PageId);
    }

    private bool BatchRotateReady()
    {
        return Session.Phase == JobSession.State.Open && MarkedPages().Count > 0;
    }

    private void RotateLeftClick(object sender, RoutedEventArgs e)
    {
        TurnActivePage(-90);
    }

    private void RotateRightClick(object sender, RoutedEventArgs e)
    {
        TurnActivePage(90);
    }

    private void Rotate180Click(object sender, RoutedEventArgs e)
    {
        TurnActivePage(180);
    }

    private void BatchRotateLeftClick(object sender, RoutedEventArgs e)
    {
        TurnMarkedPages(-90);
    }

    private void BatchRotateRightClick(object sender, RoutedEventArgs e)
    {
        TurnMarkedPages(90);
    }

    private void BatchRotate180Click(object sender, RoutedEventArgs e)
    {
        TurnMarkedPages(180);
    }

    private void TurnActivePage(int deltaDegrees)
    {
        if (!RotateReady())
            return;

        var tab = SelectedSheetTab();
        if (tab is null || string.IsNullOrEmpty(tab.PageId))
            return;

        var folder = _openFolder;
        int rotation;
        string? missing;
        while (true)
        {
            try
            {
                missing = new PageStore().RotateFor(folder, tab.PageId, deltaDegrees, out rotation);
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Rotate", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        if (missing is not null)
        {
            MessageBox.Show(this, missing, "Rotate", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        foreach (var open in _sheetTabsOpen)
        {
            if (open.PageId == tab.PageId)
                open.View.ShowPageRotation(rotation);
        }
    }

    private void TurnMarkedPages(int deltaDegrees)
    {
        if (!BatchRotateReady())
            return;

        var pages = MarkedPages();
        var folder = _openFolder;
        try
        {
            foreach (var page in pages)
            {
                if (page.Kind == PageTreeKind.Folder || page.Id.Length == 0)
                    continue;

                int rotation = 0;
                string? missing = null;
                var turned = false;
                while (!turned)
                {
                    try
                    {
                        missing = new PageStore().RotateFor(folder, page.Id, deltaDegrees, out rotation);
                        turned = true;
                    }
                    catch (Exception error) when (ExternalFault.Is(error))
                    {
                        if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                            continue;

                        return;
                    }
                    catch (Exception error)
                    {
                        MessageBox.Show(this, FailedRotate(page, error), "Rotate", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                }

                if (missing is not null)
                {
                    MessageBox.Show(this, missing, "Rotate", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                foreach (var open in _sheetTabsOpen)
                {
                    if (open.PageId == page.Id)
                        open.View.ShowPageRotation(rotation);
                }
            }
        }
        finally
        {
            CollapseToActivePage();
        }
    }

    private static string FailedRotate(PageTreeNode page, Exception error)
    {
        var who = page.Name.Trim();
        if (who.Length == 0)
            who = page.Id;

        return who + " was not rotated. " + error.Message;
    }

    internal string PageIdOfSheet(SheetView view)
    {
        if (view is null)
            return "";

        foreach (var tab in _sheetTabsOpen)
        {
            if (ReferenceEquals(tab.View, view))
                return tab.PageId ?? "";
        }

        return "";
    }
}
