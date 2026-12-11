using System.Data.Common;
using System.IO;

namespace Workbench.Editor;

internal static class PropertyFault
{
    internal static bool Is(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }
}
