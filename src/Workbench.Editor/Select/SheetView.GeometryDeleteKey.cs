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

        var store = JobGeometryStore(_folder);
        if (store is null)
            return false;

        var selected = Selection.ToList();
        foreach (var section in selected)
        {
            if (section.Id <= 0 || section.InstanceId.Length == 0)
                return false;
        }

        foreach (var section in selected)
        {
            try
            {
                store.DeleteSection(section);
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
        InvalidateOverlay();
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
}
