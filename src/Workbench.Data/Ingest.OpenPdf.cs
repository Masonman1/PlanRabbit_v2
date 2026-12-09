using UglyToad.PdfPig;

namespace Workbench.Data;

public static partial class Ingest
{
    private static PdfDocument OpenPdfDocument(string fullPath)
    {
        return PdfDocument.Open(fullPath);
    }

    private static FileStream OpenPdfStream(ref FileStream? pdf, ref string openPath, string path)
    {
        if (pdf != null && string.Equals(openPath, path, StringComparison.Ordinal))
            return pdf;

        var previous = pdf;
        pdf = null;
        openPath = "";
        previous?.Dispose();
        var opened = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        pdf = opened;
        openPath = path;
        return opened;
    }
}
