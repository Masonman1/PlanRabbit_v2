using System.Globalization;
using System.Text;

namespace Workbench.Data;

public static partial class Ingest
{
    private const int RasterFieldCount = 7;

    public static int ExecuteRaster(string[] args)
    {
        _ = args;
        using var input = new StreamReader(
            Console.OpenStandardInput(),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        using var output = new StreamWriter(
            Console.OpenStandardOutput(),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
        {
            AutoFlush = true
        };

        FileStream? pdf = null;
        var openPath = "";
        try
        {
            while (true)
            {
                var line = input.ReadLine();
                if (string.IsNullOrEmpty(line))
                    return 0;

                string? resultPath = null;
                try
                {
                    var request = RequestFromLine(line);
                    resultPath = request.ResultPath;
                    var path = Path.Combine(request.JobPath, request.SourcePath);
                    if (pdf == null || !string.Equals(openPath, path, StringComparison.Ordinal))
                    {
                        var previous = pdf;
                        pdf = null;
                        openPath = "";
                        previous?.Dispose();
                        pdf = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                        openPath = path;
                    }

                    var photometric = WritePage(pdf, request.Page, request.TiffPath);
                    File.WriteAllText(resultPath, photometric);
                }
                catch (Exception error)
                {
                    if (!string.IsNullOrEmpty(resultPath))
                    {
                        try
                        {
                            File.WriteAllText(resultPath, error.Message);
                        }
                        catch (Exception writeError) when (writeError is IOException or UnauthorizedAccessException)
                        {
                        }
                    }
                }

                output.WriteLine("done");
            }
        }
        finally
        {
            pdf?.Dispose();
        }
    }

    private static string RasterExecutable()
    {
        var location = typeof(Ingest).Assembly.Location;
        var directory = Path.GetDirectoryName(location);
        if (string.IsNullOrEmpty(directory))
            throw new FileNotFoundException("Raster executable was not found.");

        var executable = Path.Combine(directory, "Workbench.Raster.exe");
        if (!File.Exists(executable))
            throw new FileNotFoundException("Raster executable was not found.", executable);

        return executable;
    }

    private readonly record struct RasterRequest(
        string JobPath,
        string SourcePath,
        SourcePage Page,
        string TiffPath,
        string ResultPath);

    private static string RequestLine(RasterRequest request)
    {
        return string.Join(
            "\t",
            request.JobPath,
            request.SourcePath,
            request.Page.Number.ToString(CultureInfo.InvariantCulture),
            request.Page.WidthPoints.ToString("R", CultureInfo.InvariantCulture),
            request.Page.HeightPoints.ToString("R", CultureInfo.InvariantCulture),
            request.TiffPath,
            request.ResultPath);
    }

    private static RasterRequest RequestFromLine(string line)
    {
        var fields = line.Split('\t');
        if (fields.Length != RasterFieldCount)
            throw new InvalidOperationException("Raster request is incomplete.");

        return new RasterRequest(
            fields[0],
            fields[1],
            new SourcePage(
                int.Parse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture),
                double.Parse(fields[3], NumberStyles.Float, CultureInfo.InvariantCulture),
                double.Parse(fields[4], NumberStyles.Float, CultureInfo.InvariantCulture)),
            fields[5],
            fields[6]);
    }
}
