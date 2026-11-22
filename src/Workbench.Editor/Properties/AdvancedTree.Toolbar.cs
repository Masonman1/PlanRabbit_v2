using System.Windows;
using System.Windows.Controls;
using Workbench.Data;

namespace Workbench.Editor;

public partial class AdvancedTree
{
    private void FormBuilderClick(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow window)
            window.ShowFormBuilder();
    }

    private void AddPropertyClick(object sender, RoutedEventArgs e)
    {
        var typed = AskLabel();
        if (typed is null)
            return;

        var label = typed.Trim();
        if (label.Length == 0)
        {
            MessageBox.Show(Window.GetWindow(this), "A label is required.", "Advanced");
            return;
        }

        if (LabelTaken(label, ""))
        {
            MessageBox.Show(Window.GetWindow(this), "That label is already used.", "Advanced");
            return;
        }

        if (!Catalog(() => new AppCatalog().AddPropertyRow(ChosenCategory(), label) is not null))
        {
            MessageBox.Show(Window.GetWindow(this), "The property was not created.", "Advanced");
            return;
        }

        Load(SelectedToken());
    }

    private string ChosenCategory()
    {
        if (PropertyTree.SelectedItem is PropertyNode node)
        {
            if (node.IsCategory && !string.IsNullOrEmpty(node.Name))
                return node.Name;

            if (!string.IsNullOrEmpty(node.Category))
                return node.Category;
        }

        return AppCatalog.TakeoffCategoryName;
    }

    private string? AskLabel()
    {
        var caption = new TextBlock
        {
            Text = "Label",
            Margin = new Thickness(12, 12, 12, 0)
        };
        var box = new TextBox
        {
            MinWidth = 280,
            Margin = new Thickness(12, 8, 12, 12)
        };
        var accept = new Button
        {
            Content = "OK",
            Width = 72,
            Margin = new Thickness(0, 0, 8, 0),
            IsDefault = true
        };
        var cancel = new Button
        {
            Content = "Cancel",
            Width = 72,
            IsCancel = true
        };
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 0, 12, 12)
        };
        row.Children.Add(accept);
        row.Children.Add(cancel);
        var panel = new StackPanel();
        panel.Children.Add(caption);
        panel.Children.Add(box);
        panel.Children.Add(row);
        var dialog = new Window
        {
            Title = "Add Property",
            Content = panel,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false
        };
        var owner = Window.GetWindow(this);
        if (owner is not null)
            dialog.Owner = owner;

        string? label = null;
        accept.Click += (_, _) =>
        {
            label = box.Text;
            dialog.DialogResult = true;
        };
        dialog.Loaded += (_, _) => box.Focus();
        return dialog.ShowDialog() == true ? label : null;
    }
}
