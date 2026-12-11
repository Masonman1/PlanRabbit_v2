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
        if (SelectionCount == 0)
            return false;

        if (!JobOpen())
            return false;

        var store = JobGeometryStore(_folder);
        if (store is null)
            return false;

        var selected = SelectedSections();
        foreach (var section in selected)
        {
            if (section.Id <= 0 || section.InstanceId.Length == 0 || !PageStillStored(section.PageId))
                return false;
        }

        while (true)
        {
            try
            {
                foreach (var section in selected)
                    store.DeleteSection(section);

                break;
            }
            catch (Exception error) when ((error is IOException or DbException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return false;
            }
            catch (Exception error) when (error is IOException or DbException)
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
        SetSelection(GeometrySelectionFact.Empty);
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

        if (!IsActiveSheet())
            return;

        var facts = ReadFacts();
        if (facts.Tool.Armed || facts.Draft.Open || SelectionCount == 0)
            return;

        _gestureSource = GestureSource.Delete;
        Dispatch(GeometryGestureKind.Select, facts);
        e.Handled = true;
    }
}
