using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Controls.Ribbon;
using System.Windows.Threading;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _ingestRunning;

    private bool _statusToolsReady;

    private DispatcherTimer? _statusToolsTimer;

    private TabControl? _statusTabs;

    private bool IngestRunning => _ingestRunning;

    private void StatusToolsLoaded(object sender, RoutedEventArgs e)
    {
        if (_statusToolsReady)
            return;

        _statusToolsReady = true;
        SheetView.VertexSnap = new AppPreference().ReadSnap();
        FillScaleFamily(ScaleArchitectural, ScalePresets.Architectural);
        FillScaleFamily(ScaleEngineer, ScalePresets.Engineer);
        FillScaleFamily(ScaleRatio, ScalePresets.Ratio);
        PageTree.SelectedItemChanged += (_, _) => RefreshStatusTools();
        Activated += (_, _) => RefreshStatusTools();
        Closed += (_, _) => _statusToolsTimer?.Stop();
        if (SheetHost is not null)
        {
            DependencyPropertyDescriptor
                .FromProperty(ContentControl.ContentProperty, typeof(ContentControl))
                .AddValueChanged(SheetHost, (_, _) => HookStatusTabs());
            HookStatusTabs();
        }

        // Page changes land outside this file. The tick keeps the caption and toggles on the active sheet.
        _statusToolsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _statusToolsTimer.Tick += (_, _) => RefreshStatusTools();
        _statusToolsTimer.Start();
        RefreshStatusTools();
    }

    private void FillScaleFamily(RibbonMenuItem menu, IReadOnlyList<ScalePreset> presets)
    {
        var family = menu.Header as string;
        foreach (var preset in presets)
        {
            if (!string.Equals(preset.Family, family, StringComparison.Ordinal))
                continue;

            var item = new RibbonMenuItem { Header = preset.Label };
            var chosen = preset;
            item.Click += (_, _) => ApplyHomeScale(chosen);
            menu.Items.Add(item);
        }
    }

    private void ApplyHomeScale(ScalePreset preset)
    {
        Sheet.ApplyScalePreset(null, preset);
        RefreshStatusTools();
    }

    private void ScaleCalibrateClick(object sender, RoutedEventArgs e)
    {
        Sheet.BeginCalibrate();
    }

    private void FreehandClick(object sender, RoutedEventArgs e)
    {
        Sheet.SetDraftKind(SheetView.FreehandKind);
        RefreshStatusTools();
    }

    private void BoxClick(object sender, RoutedEventArgs e)
    {
        Sheet.SetDraftKind(SheetView.BoxKind);
        RefreshStatusTools();
    }

    private void SnapClick(object sender, RoutedEventArgs e)
    {
        var on = SnapItem.IsChecked == true;
        new AppPreference().WriteSnap(on);
        SheetView.VertexSnap = on;
    }

    private void OrthoClick(object sender, RoutedEventArgs e)
    {
        Sheet.OrthoOn = OrthoItem.IsChecked == true;
    }

    private void HookStatusTabs()
    {
        if (SheetHost?.Content is not TabControl tabs || ReferenceEquals(tabs, _statusTabs))
            return;

        if (_statusTabs is not null)
            _statusTabs.SelectionChanged -= StatusTabsChanged;

        _statusTabs = tabs;
        _statusTabs.SelectionChanged += StatusTabsChanged;
        RefreshStatusTools();
    }

    private void StatusTabsChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, _statusTabs))
            return;

        RefreshStatusTools();
    }

    private void RefreshStatusTools()
    {
        var sheet = SelectedSheetTab()?.View ?? _sheetStandby;
        var caption = "Not to Scale";
        if (sheet is not null)
        {
            var stored = sheet.ScaleCaption(sheet.ScalePageId());
            if (!string.IsNullOrEmpty(stored))
                caption = stored;
        }

        if (!string.Equals(StatusScale.Text, caption, StringComparison.Ordinal))
            StatusScale.Text = caption;

        SetToggle(FreehandItem, sheet is not null && sheet.DraftKind == SheetView.FreehandKind);
        SetToggle(BoxItem, sheet is not null && sheet.DraftKind == SheetView.BoxKind);
        SetToggle(SnapItem, SheetView.VertexSnap);
        SetToggle(OrthoItem, sheet is not null && sheet.OrthoOn);
    }

    private static void SetToggle(ToggleButton toggle, bool on)
    {
        if (toggle.IsChecked != on)
            toggle.IsChecked = on;
    }

    private void OpenNewJob(string folder, string storePath)
    {
        new AppPreference().Write(new Preference
        {
            Key = AppPreference.LastJobKey,
            Value = folder
        });
        new AppStore().WriteLastStore(storePath);
        OpenJob.OpenFolder(this, folder);
    }

    private void StartJobIngest(string folder, string storePath, IReadOnlyList<string> pdfs)
    {
        if (_ingestRunning)
            return;

        _ingestRunning = true;
        ShowStatus("");
        var sources = pdfs.ToList();
        try
        {
            Task.Run(() => RunIngest(folder, storePath, sources));
        }
        catch (Exception)
        {
            _ingestRunning = false;
            ClearStatus();
        }
    }

    private void RunIngest(string folder, string storePath, List<string> pdfs)
    {
        var imported = false;
        try
        {
            Ingest.Import(folder, pdfs, ReportPage);
            imported = true;
            new AppPreference().Write(new Preference
            {
                Key = AppPreference.LastJobKey,
                Value = folder
            });
            new AppStore().WriteLastStore(storePath);
        }
        catch (Exception)
        {
            if (!imported)
                DeleteNewFolder(folder);
        }
        finally
        {
            EndIngest();
        }
    }

    private void ReportPage(string page)
    {
        try
        {
            var started = Stopwatch.StartNew();
            Dispatcher.Invoke(() => ShowStatus(page));
            var blocked = started.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture);
            Dispatcher.Invoke(() =>
            {
                if (string.IsNullOrEmpty(StatusPage.Text))
                    StatusPage.Text = blocked + " ms";
                else
                    StatusPage.Text += " " + blocked + " ms";
            });
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void ShowStatus(string page)
    {
        if (page.Length == 0)
            StatusPage.Text = "";
        else if (string.IsNullOrEmpty(StatusPage.Text))
            StatusPage.Text = page;
        else
            StatusPage.Text = StatusPage.Text + "\n" + page;

        StatusBusy.IsIndeterminate = true;
        StatusBusy.Visibility = Visibility.Visible;
    }

    private void ClearStatus()
    {
        StatusBusy.IsIndeterminate = false;
        StatusBusy.Visibility = Visibility.Collapsed;
    }

    private void EndIngest()
    {
        try
        {
            Dispatcher.Invoke(() =>
            {
                _ingestRunning = false;
                ClearStatus();
                RefreshCommands();
            });
        }
        catch (InvalidOperationException)
        {
            _ingestRunning = false;
        }
    }

    internal static void DeleteNewFolder(string folder)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
            }

            if (!Directory.Exists(folder))
                return;

            GC.Collect();
            GC.WaitForPendingFinalizers();
            Thread.Sleep(100);
        }
    }
}
