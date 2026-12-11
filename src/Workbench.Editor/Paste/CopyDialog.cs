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
    public bool GeometryCopy()
    {
        if (CopyIsRecording() || SelectionCount == 0)
            return false;

        if (!JobOpen())
            return false;

        var store = JobGeometryStore(_folder);
        if (store is null)
            return false;

        IReadOnlyList<GeometryInstance> instances;
        while (true)
        {
            try
            {
                instances = store.LoadJob();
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

        if (!CopyStoredSelection(instances, out var source, out var selected) || source is null)
            return false;

        var choice = CopyDialog.Choose(Window.GetWindow(this));
        if (choice is null)
            return false;

        var paste = GeometryPaste.Capture(source, selected, choice == CopyDialog.Same);
        if (paste is null)
            return false;

        _paste = paste;
        GeometryPasteGhost(_pastePointer ?? ToPage(Mouse.GetPosition(this)));
        return true;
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
        if (CopyIsRecording() || SelectionCount == 0)
            return;

        if (!GeometryCopy())
            return;

        e.Handled = true;
    }

    private bool CopyIsRecording()
    {
        return LinearToolOn() || DraftPoints.Count > 0 || _arcPhase != 0 || _circleClosed;
    }

    private bool CopyStoredSelection(
        IReadOnlyList<GeometryInstance> instances,
        out GeometryInstance? source,
        out List<GeometrySection> selected)
    {
        source = null;
        selected = new List<GeometrySection>();
        foreach (var section in SelectedSections())
        {
            if (section.InstanceId.Length == 0)
                return false;

            if (source is null)
            {
                foreach (var instance in instances)
                {
                    if (!string.Equals(instance.Id, section.InstanceId, StringComparison.Ordinal))
                        continue;

                    source = instance;
                    break;
                }

                if (source is null)
                    return false;
            }
            else if (!string.Equals(source.Id, section.InstanceId, StringComparison.Ordinal))
                return false;

            selected.Add(section);
        }

        return source is not null && selected.Count > 0;
    }
}
