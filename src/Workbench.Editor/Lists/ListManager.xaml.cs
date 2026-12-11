using System.Collections;
using System.Collections.ObjectModel;
using System.Data.Common;
using System.IO;
using System.Windows;
using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;
using Syncfusion.UI.Xaml.ScrollAxis;
using Workbench.Data;

namespace Workbench.Editor;

public partial class ListManager : Window
{
    public ListManager()
    {
        InitializeComponent();
        GroupGrid.RowDragDropController = new GroupDrag(this);
        GroupGrid.SelectionChanged += (_, _) => RefreshDelete();
        Loaded += (_, _) => ShowGroups();
    }

    private void NewGroupClick(object sender, RoutedEventArgs e)
    {
        string? refused;
        while (true)
        {
            try
            {
                refused = new AppCatalog().AddAdvancedGroup(NameBox.Text);
                break;
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                ShowMessage("The value was not saved.");
                return;
            }
        }

        if (refused is not null)
        {
            ShowMessage(refused);
            return;
        }

        NameBox.Text = "";
        ShowGroups();
    }

    private void DeleteClick(object sender, RoutedEventArgs e)
    {
        if (GroupGrid.SelectedItem is not AdvancedGroupRecord row || row.Locked != 0)
            return;

        string? refused;
        while (true)
        {
            try
            {
                refused = new AppCatalog().DeleteAdvancedGroup(row.Name);
                break;
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                ShowMessage("The value was not saved.");
                return;
            }
        }

        if (refused is not null)
        {
            ShowMessage(refused);
            return;
        }

        ShowGroups();
    }

    private void ShowGroups()
    {
        IReadOnlyList<AdvancedGroupRecord> rows;
        while (true)
        {
            try
            {
                rows = new AppCatalog().ReadAdvancedGroups();
                break;
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                ShowMessage(string.IsNullOrEmpty(error.Message) ? "The list was not read." : error.Message);
                return;
            }
        }

        GroupGrid.ItemsSource = rows;
        RefreshDelete();
    }

    private void RefreshDelete()
    {
        DeleteButton.IsEnabled = GroupGrid.SelectedItem is AdvancedGroupRecord row && row.Locked == 0;
    }

    private bool TryReorder(ObservableCollection<object> records, RowColumnIndex index, DropPosition position)
    {
        if (position == DropPosition.None || GroupGrid.ItemsSource is not IList list)
            return false;

        var target = GroupGrid.GetRecordAtRowIndex(index.RowIndex) as AdvancedGroupRecord;
        if (target is null)
            return false;

        var planned = new List<AdvancedGroupRecord>();
        foreach (var item in list)
        {
            if (item is AdvancedGroupRecord row)
                planned.Add(row);
        }

        foreach (var record in records)
        {
            if (record is not AdvancedGroupRecord row || ReferenceEquals(row, target))
                continue;

            var from = planned.IndexOf(row);
            var to = planned.IndexOf(target);
            if (from < 0 || to < 0)
                continue;

            planned.RemoveAt(from);
            if (from < to)
                to--;

            if (position == DropPosition.DropBelow || position == DropPosition.DropHere)
                to++;

            if (to > planned.Count)
                to = planned.Count;

            planned.Insert(to, row);
        }

        var names = new List<string>(planned.Count);
        foreach (var row in planned)
            names.Add(row.Name ?? "");

        while (true)
        {
            try
            {
                new AppCatalog().WriteAdvancedGroupOrder(names);
                break;
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return false;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                ShowMessage("The value was not saved.");
                return false;
            }
        }

        ShowGroups();
        return true;
    }

    private void ShowMessage(string message)
    {
        MessageBox.Show(this, message, "Lists", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private sealed class GroupDrag : GridRowDragDropController
    {
        private readonly ListManager _window;

        internal GroupDrag(ListManager window)
        {
            _window = window;
        }

        protected override void ProcessOnDrop(DragEventArgs args, RowColumnIndex rowColumnIndex)
        {
            var records = DragRecords(args);
            var position = GetDropPosition(args, rowColumnIndex, records);
            CloseDragIndicators();
            CloseDraggablePopUp();
            if (DataGrid is not null)
                DataGrid.AutoScroller.AutoScrolling = AutoScrollOrientation.None;

            var stored = records is not null && _window.TryReorder(records, rowColumnIndex, position);
            args.Effects = stored ? DragDropEffects.Move : DragDropEffects.None;
            args.Handled = true;
        }

        private ObservableCollection<object>? DragRecords(DragEventArgs args)
        {
            if (args.Data.GetDataPresent("SourceDataGrid")
                && !ReferenceEquals(args.Data.GetData("SourceDataGrid"), DataGrid))
                return null;

            if (!args.Data.GetDataPresent("Records"))
                return null;

            return args.Data.GetData("Records") as ObservableCollection<object>;
        }
    }
}
