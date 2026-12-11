using System.ComponentModel;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void CloseFault(object? sender, CancelEventArgs e)
    {
        if (ExternalFault.Leaving)
            return;

        while (true)
        {
            try
            {
                SaveOpenTabs();
                return;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Exit) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
        }
    }
}
