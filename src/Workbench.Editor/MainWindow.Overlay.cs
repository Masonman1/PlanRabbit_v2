using System.IO;
using System.Windows;
using System.Windows.Input;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _overlayHooked;

    private bool _overlayApplying;

    private void OverlayLoaded(object sender, RoutedEventArgs e)
    {
        if (_overlayHooked)
            return;

        _overlayHooked = true;
        Activated += (_, _) => ApplyOverlayEnabled();
        LayoutUpdated += (_, _) => ApplyOverlayEnabled();
        AddHandler(Mouse.MouseUpEvent, new MouseButtonEventHandler((_, _) => ApplyOverlayEnabled()), true);
        PreviewKeyDown += OnOverlayKey;
        ApplyOverlayEnabled();
    }

    private void ApplyOverlayEnabled()
    {
        if (_overlayApplying || OverlayItem is null)
            return;

        var enabled = LiveOverlaySheet() is not null;
        if (OverlayItem.IsEnabled == enabled)
            return;

        _overlayApplying = true;
        OverlayItem.IsEnabled = enabled;
        _overlayApplying = false;
    }

    private void OverlayClick(object sender, RoutedEventArgs e)
    {
        var sheet = LiveOverlaySheet();
        if (sheet is null)
            return;

        var host = sheet.OverlayHostPageId();
        var folder = _openFolder;
        if (!OverlayPick.TryShow(this, folder, host, out var sourcePageId, out var color))
            return;

        string? missing;
        while (true)
        {
            try
            {
                missing = new PageOverlay().PlaceFor(folder, host, sourcePageId, color);
                break;
            }
            catch (Exception error) when ((error is IOException
                or UnauthorizedAccessException
                or System.Data.Common.DbException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error) when (error is IOException
                or UnauthorizedAccessException
                or System.Data.Common.DbException)
            {
                MessageBox.Show(this, error.Message, "Overlay", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        if (missing is not null)
        {
            MessageBox.Show(this, missing, "Overlay", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ShowStoredOverlays(host);
        ShowOverlayChild(host);
    }

    private void OnOverlayKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Escape)
            return;

        var sheet = LiveOverlaySheet();
        if (sheet is null || !sheet.OverlayScaling)
            return;

        sheet.CancelOverlayScale();
        e.Handled = true;
    }

    internal void ShowStoredOverlays(string hostPageId)
    {
        if (hostPageId.Length == 0)
            return;

        foreach (var tab in _sheetTabsOpen)
        {
            if (string.Equals(tab.PageId, hostPageId, StringComparison.Ordinal))
                tab.View.ReloadOverlays();
        }

        if (_pageBannerWindow is not null
            && string.Equals(_pageBannerWindow.View.OverlayHostPageId(), hostPageId, StringComparison.Ordinal))
            _pageBannerWindow.View.ReloadOverlays();
    }

    private SheetView? LiveOverlaySheet()
    {
        if (Session.Phase != JobSession.State.Open)
            return null;

        var sheet = Sheet;
        if (sheet.OverlayHostPageId().Length == 0)
            return null;

        return sheet;
    }
}
