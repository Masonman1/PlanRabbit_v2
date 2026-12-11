using System.Data.Common;
using System.IO;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool PageHasScale()
    {
        var pageId = Sheet.ScalePageId();
        if (string.IsNullOrEmpty(pageId))
            return false;

        if (Session.Phase != JobSession.State.Open || !JobStore.IsComplete(_openFolder))
            return false;

        return new PageStore().TryScaleFor(_openFolder, pageId, out _, out _);
    }
}
