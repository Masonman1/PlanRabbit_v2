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
        if (_rotateApplying || RotateLeftItem is null || RotateRightItem is null || Rotate180Item is null || LevelItem is null)
            return;

        var enabled = RotateReady();
        if (RotateLeftItem.IsEnabled == enabled
            && RotateRightItem.IsEnabled == enabled
            && Rotate180Item.IsEnabled == enabled
            && LevelItem.IsEnabled == enabled)
            return;

        _rotateApplying = true;
        RotateLeftItem.IsEnabled = enabled;
        RotateRightItem.IsEnabled = enabled;
        Rotate180Item.IsEnabled = enabled;
        LevelItem.IsEnabled = enabled;
        _rotateApplying = false;
    }

    private bool RotateReady()
    {
        if (!OpenJob.IsOpen)
            return false;

        var tab = SelectedSheetTab();
        return tab is not null && !string.IsNullOrEmpty(tab.PageId);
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

    private void TurnActivePage(int deltaDegrees)
    {
        if (!RotateReady())
            return;

        var tab = SelectedSheetTab();
        if (tab is null || string.IsNullOrEmpty(tab.PageId))
            return;

        int rotation;
        try
        {
            rotation = new PageStore().Rotate(tab.PageId, deltaDegrees);
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "Rotate", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        foreach (var open in _sheetTabsOpen)
        {
            if (open.PageId == tab.PageId)
                open.View.ShowPageRotation(rotation);
        }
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
