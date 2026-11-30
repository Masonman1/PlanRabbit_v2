using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _deleteKeyHooked;

    private Window? _deleteKeyWindow;

    public bool GeometryDeleteKey()
    {
        if (ArmedToolId.Length > 0 || Selection.Count == 0)
            return false;

        var store = JobGeometryStore(JobStore.CurrentFolder);
        if (store is null)
            return false;

        IReadOnlyList<GeometryInstance> instances;
        try
        {
            instances = store.LoadJob();
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return false;
        }

        var selected = Selection.ToList();
        var instanceIds = new List<string>(selected.Count);
        foreach (var section in selected)
        {
            var instanceId = InstanceIdFor(instances, section);
            if (instanceId.Length == 0)
                return false;

            instanceIds.Add(instanceId);
        }

        for (var i = 0; i < selected.Count; i++)
        {
            try
            {
                store.DeleteSection(instanceIds[i], selected[i]);
            }
            catch (Exception error) when (error is InvalidOperationException
                or IOException
                or ArgumentException
                or DbException)
            {
                return false;
            }
        }

        var next = new List<GeometrySection>();
        foreach (var item in Sections)
        {
            if (!selected.Contains(item))
                next.Add(item);
        }

        Sections = next;
        Selection.RemoveAll(section => selected.Contains(section));
        _pageStroke?.InvalidateVisual();
        if (Window.GetWindow(this) is MainWindow host)
            host.RefreshInstanceLists();
        return true;
    }

    private void ArmDeleteKey()
    {
        if (_deleteKeyHooked)
            return;

        _deleteKeyHooked = true;
        Loaded += OnDeleteKeyLoaded;
        if (IsLoaded)
            OnDeleteKeyLoaded(this, new RoutedEventArgs());
    }

    private void OnDeleteKeyLoaded(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (window is null || ReferenceEquals(window, _deleteKeyWindow))
            return;

        if (_deleteKeyWindow is not null)
            _deleteKeyWindow.PreviewKeyDown -= OnDeleteKey;

        _deleteKeyWindow = window;
        _deleteKeyWindow.PreviewKeyDown += OnDeleteKey;
    }

    private void OnDeleteKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.IsRepeat || e.Key != Key.Delete)
            return;

        if (Keyboard.Modifiers != ModifierKeys.None)
            return;

        if (Keyboard.FocusedElement is TextBoxBase)
            return;

        if (Window.GetWindow(this) is MainWindow host && !ReferenceEquals(host.Sheet, this))
            return;

        if (!GeometryDeleteKey())
            return;

        e.Handled = true;
    }

    private static string InstanceIdFor(IReadOnlyList<GeometryInstance> instances, GeometrySection section)
    {
        foreach (var instance in instances)
        {
            foreach (var stored in instance.Sections)
            {
                if (SameStoredSection(stored, section))
                    return instance.Id;
            }
        }

        return "";
    }

    private static bool SameStoredSection(GeometrySection stored, GeometrySection section)
    {
        if (stored.PageId != section.PageId || stored.Length != section.Length)
            return false;
        if (stored.Points.Count != section.Points.Count || stored.EdgeFlags.Count != section.EdgeFlags.Count)
            return false;

        for (var i = 0; i < stored.Points.Count; i++)
        {
            if (stored.Points[i].X != section.Points[i].X || stored.Points[i].Y != section.Points[i].Y)
                return false;
        }

        for (var i = 0; i < stored.EdgeFlags.Count; i++)
        {
            if (stored.EdgeFlags[i] != section.EdgeFlags[i])
                return false;
        }

        return true;
    }
}
