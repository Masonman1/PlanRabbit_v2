using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public sealed class CopyDialog : Window
{
    public const string Same = "same-instance";

    public const string New = "new-instance";

    private CopyDialog()
    {
        Title = "Copy";
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Content = Body();
    }

    public string? Choice { get; private set; }

    public static string? Choose(Window? owner)
    {
        var dialog = new CopyDialog();
        if (owner is not null)
            dialog.Owner = owner;

        if (dialog.ShowDialog() != true)
            return null;

        return dialog.Choice;
    }

    private UIElement Body()
    {
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12)
        };
        buttons.Children.Add(ChoiceButton(Same, Same));
        buttons.Children.Add(ChoiceButton(New, New));
        var cancel = new Button
        {
            Content = "Cancel",
            Margin = new Thickness(0, 0, 0, 0),
            Padding = new Thickness(12, 4, 12, 4),
            IsCancel = true
        };
        buttons.Children.Add(cancel);
        return buttons;
    }

    private Button ChoiceButton(string choice, string caption)
    {
        var button = new Button
        {
            Content = caption,
            Margin = new Thickness(0, 0, 8, 0),
            Padding = new Thickness(12, 4, 12, 4)
        };
        button.Click += (_, _) =>
        {
            Choice = choice;
            DialogResult = true;
        };
        return button;
    }
}

public partial class SheetView
{
    public void GeometryCopy()
    {
        if (CopyIsRecording() || Selection.Count == 0)
            return;

        var source = CopySourceInstance();
        if (source is null)
            return;

        var choice = CopyDialog.Choose(Window.GetWindow(this));
        if (choice is null)
            return;

        var selected = new List<GeometrySection>();
        var store = CopyPasteStore();
        if (store is null)
            return;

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
            return;
        }

        foreach (var section in Selection)
        {
            var owner = CopyOwner(instances, section);
            if (owner is null || !string.Equals(owner.Id, source.Id, StringComparison.Ordinal))
                continue;

            selected.Add(section);
        }

        var paste = GeometryPaste.Capture(source, selected, choice == CopyDialog.Same);
        if (paste is null)
            return;

        _paste = paste;
        ShowPasteGhost();
    }

    private void OnPasteCopyKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.IsRepeat || e.Key != Key.C)
            return;

        if (Keyboard.Modifiers != ModifierKeys.Control)
            return;

        if (Keyboard.FocusedElement is TextBoxBase)
            return;

        _pasteCtrlChord = true;
        if (CopyIsRecording() || Selection.Count == 0)
            return;

        GeometryCopy();
        e.Handled = true;
    }

    private bool CopyIsRecording()
    {
        if (!string.IsNullOrEmpty(ArmedToolId) || Draft.Points.Count > 0 || _arcPhase != 0 || _circleClosed)
            return true;

        return Window.GetWindow(this) is MainWindow window && !string.IsNullOrEmpty(window.ArmedToolId);
    }

    private GeometryInstance? CopySourceInstance()
    {
        var store = CopyPasteStore();
        if (store is null)
            return null;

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
            return null;
        }

        GeometryInstance? source = null;
        foreach (var section in Selection)
        {
            var owner = CopyOwner(instances, section);
            if (owner is null)
                return null;

            if (source is null)
                source = owner;
            else if (!string.Equals(source.Id, owner.Id, StringComparison.Ordinal))
                return null;
        }

        return source;
    }

    private static GeometryInstance? CopyOwner(
        IReadOnlyList<GeometryInstance> instances,
        GeometrySection section)
    {
        foreach (var instance in instances)
        {
            foreach (var stored in instance.Sections)
            {
                if (SameStoredSection(stored, section))
                    return instance;
            }
        }

        return null;
    }

    private GeometryStore? CopyPasteStore()
    {
        if (_geometryStore is not null)
            return _geometryStore;

        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return null;

        try
        {
            return new GeometryStore(Path.Combine(JobStore.OpenFolder, "project.sqlite"));
        }
        catch (Exception error) when (error is IOException or ArgumentException)
        {
            return null;
        }
    }
}
