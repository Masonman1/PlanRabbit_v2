using System.Windows;
using System.Windows.Controls.Ribbon;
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
        if (_overlayApplying || OverlayItem is null || ScaleItem is null)
            return;

        var enabled = LiveOverlaySheet() is not null;
        if (OverlayItem.IsEnabled == enabled && ScaleItem.IsEnabled == enabled)
            return;

        _overlayApplying = true;
        OverlayItem.IsEnabled = enabled;
        ScaleItem.IsEnabled = enabled;
        _overlayApplying = false;
    }

    private void OverlayClick(object sender, RoutedEventArgs e)
    {
        var sheet = LiveOverlaySheet();
        if (sheet is null)
            return;

        var host = sheet.OverlayHostPageId();
        if (!OverlayPick.TryShow(this, host, out var sourcePageId, out var color))
            return;

        try
        {
            new PageOverlay().Place(host, sourcePageId, color);
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "Overlay", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ShowStoredOverlays(host);
    }

    private void OverlayScaleClick(object sender, RoutedEventArgs e)
    {
        if (sender is not RibbonMenuItem item || item.Header is not string mode)
            return;

        LiveOverlaySheet()?.BeginOverlayScale(mode);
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
        if (!OpenJob.IsOpen)
            return null;

        var sheet = Sheet;
        if (sheet.OverlayHostPageId().Length == 0)
            return null;

        return sheet;
    }
}
