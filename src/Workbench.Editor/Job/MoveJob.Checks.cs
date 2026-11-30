using System.Windows.Controls;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MoveJob
{
    private List<Choice> CheckedJobs()
    {
        var chosen = new List<Choice>();
        foreach (var item in JobList.Items)
        {
            if (item is not CheckBox box || box.Tag is not Choice choice || box.IsChecked != true)
                continue;

            choice.Checked = true;
            chosen.Add(choice);
        }

        return chosen;
    }

    private void CaptureChecks()
    {
        foreach (var item in JobList.Items)
        {
            if (item is not CheckBox box || box.Tag is not Choice choice)
                continue;

            choice.Checked = box.IsChecked == true;
            Remember(choice);
        }
    }

    private Choice ToChoice(JobRecord job)
    {
        var folder = job.FolderPath ?? "";
        var choice = new Choice
        {
            Number = job.Number,
            Name = job.Name ?? "",
            FolderPath = folder,
            Checked = StartsChecked(folder)
        };
        Remember(choice);
        return choice;
    }

    private bool StartsChecked(string folder)
    {
        if (JobStore.TryCanonical(folder, out var key) && _checked.TryGetValue(key, out var stored))
            return stored;

        var open = JobStore.FolderOf(OpenJob.HeldFolder());
        return JobStore.IsJobOpen(open) && JobStore.PathsEqual(folder, open);
    }

    private void Remember(Choice choice)
    {
        if (!JobStore.TryCanonical(choice.FolderPath, out var key))
            return;

        _checked[key] = choice.Checked;
    }

    private sealed class Choice
    {
        public bool Checked { get; set; }

        public long Number { get; set; }

        public string Name { get; set; } = "";

        public string FolderPath { get; set; } = "";
    }
}
