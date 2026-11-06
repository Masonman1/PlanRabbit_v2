using System.Buffers.Binary;
using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using PDFtoImage;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing.Processors.Quantization;
using SkiaSharp;
using UglyToad.PdfPig;

namespace Workbench.Data;

public static partial class Ingest
{
    private const int Dpi = 200;
    private const int TileEdge = 4000;
    private const int PaletteBucketLimit = 400;
    private const int PaletteColors = 256;
    private const double PointsPerInch = 72;
    private static readonly object TiffNames = new();

    internal static void WriteTiff(
        string jobPath,
        IReadOnlyList<CopiedPlan> plans,
        List<string> createdTiffs,
        Action<string>? onPage)
    {
        var pagesDirectory = Path.Combine(jobPath, "pages");
        var pages = new List<ParallelPage>();
        foreach (var plan in plans)
        {
            var sourcePages = ReadPages(plan.FullPath);
            var stem = FileNameSanitizer.Sanitize(Path.GetFileNameWithoutExtension(plan.FullPath));
            foreach (var sourcePage in sourcePages)
            {
                pages.Add(new ParallelPage(
                    plan.RelativePath,
                    plan.Title,
                    stem,
                    sourcePages.Count,
                    sourcePage));
            }
        }

        if (pages.Count == 0)
            return;

        try
        {
            var rows = WriteParallel(
                jobPath,
                pagesDirectory,
                pages,
                createdTiffs,
                RasterProgress);
            if (rows.Count == 0)
                return;

            InsertPages(jobPath, rows);
        }
        catch
        {
            RemoveRawPalettes(createdTiffs);
            throw;
        }
    }

    private static List<SourcePage> ReadPages(string pdfPath)
    {
        using var document = PdfDocument.Open(pdfPath);
        if (document.NumberOfPages < 1)
            throw new InvalidDataException("PDF has no pages.");

        var pages = new List<SourcePage>(document.NumberOfPages);
        for (var number = 1; number <= document.NumberOfPages; number++)
        {
            var page = document.GetPage(number);
            pages.Add(new SourcePage(number, page.Width, page.Height));
        }

        return pages;
    }

    private static string WritePage(
        string jobPath,
        string sourcePath,
        SourcePage sourcePage,
        string tiffPath)
    {
        var pixelWidth = DevicePixels(sourcePage.WidthPoints);
        var pixelHeight = DevicePixels(sourcePage.HeightPoints);
        var options = new RenderOptions(
            Dpi: Dpi,
            Width: pixelWidth,
            Height: pixelHeight,
            WithAnnotations: true,
            Rotation: PdfRotation.Rotate0,
            BackgroundColor: SKColors.White,
            UseTiling: pixelWidth > TileEdge || pixelHeight > TileEdge);

        using (var stream = new FileStream(Path.Combine(jobPath, sourcePath), FileMode.Open, FileAccess.Read, FileShare.Read))
#pragma warning disable CA1416
        using (var bitmap = Conversion.ToImage(stream, sourcePage.Number - 1, leaveOpen: true, password: null, options: options))
#pragma warning restore CA1416
        {
            if (bitmap.Width != pixelWidth || bitmap.Height != pixelHeight)
                throw new InvalidOperationException("Raster size does not match the page size at 200 DPI.");

            using var image = FlattenOnWhite(bitmap);
            var photometric = ChoosePhotometric(image, out var quantizer);
            SaveTiff(image, tiffPath, photometric, quantizer);
            return photometric;
        }
    }

    private static PageRow PageRowFor(
        string jobPath,
        string sourcePath,
        SourcePage sourcePage,
        string title,
        string tiffPath,
        string photometric)
    {
        if (!string.Equals(photometric, "Palette", StringComparison.Ordinal))
            throw new InvalidOperationException("Raster process returned no photometric.");

        var pixelWidth = DevicePixels(sourcePage.WidthPoints);
        var pixelHeight = DevicePixels(sourcePage.HeightPoints);
        return new PageRow(
            Guid.NewGuid().ToString("D"),
            title,
            RelativeToJob(jobPath, tiffPath),
            sourcePath,
            sourcePage.Number,
            pixelWidth,
            pixelHeight,
            photometric,
            0,
            pixelWidth / (double)Dpi,
            pixelHeight / (double)Dpi);
    }

    private static Image<Rgba32> FlattenOnWhite(SKBitmap bitmap)
    {
        using var pixmap = bitmap.PeekPixels();
        if (pixmap.ColorType != SKColorType.Bgra8888)
            throw new InvalidOperationException("Renderer bitmap is not Bgra8888.");

        var premul = pixmap.AlphaType != SKAlphaType.Unpremul;
        var rowBytes = pixmap.RowBytes;
        var width = bitmap.Width;
        var source = new byte[pixmap.GetPixelSpan().Length];
        pixmap.GetPixelSpan().CopyTo(source);
        var image = new Image<Rgba32>(bitmap.Width, bitmap.Height);
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                var offset = y * rowBytes;
                for (var x = 0; x < width; x++)
                {
                    var pixel = offset + (x * 4);
                    var alpha = source[pixel + 3];
                    row[x] = new Rgba32(
                        FlattenChannel(source[pixel + 2], alpha, premul),
                        FlattenChannel(source[pixel + 1], alpha, premul),
                        FlattenChannel(source[pixel], alpha, premul),
                        255);
                }
            }
        });
        return image;
    }

    private static byte FlattenChannel(byte channel, byte alpha, bool premul)
    {
        if (alpha == 255)
            return channel;

        if (premul)
            return (byte)Math.Min(255, channel + (255 - alpha));

        return (byte)((channel * alpha + 255 * (255 - alpha) + 127) / 255);
    }

    private static string ChoosePhotometric(Image<Rgba32> image, out IQuantizer? quantizer)
    {
        var buckets = new HashSet<int>();
        var exact = new List<int>();
        var overflow = false;
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height && !overflow; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < row.Length; x++)
                {
                    var pixel = row[x];
                    var packed = (pixel.R << 16) | (pixel.G << 8) | pixel.B;
                    if (!buckets.Add(packed))
                        continue;

                    if (buckets.Count > PaletteBucketLimit)
                    {
                        overflow = true;
                        break;
                    }

                    exact.Add(packed);
                }
            }
        });

        var options = new QuantizerOptions
        {
            MaxColors = PaletteColors,
            Dither = null
        };
        if (exact.Count <= PaletteColors)
        {
            var colors = new Color[exact.Count];
            for (var index = 0; index < exact.Count; index++)
            {
                var packed = exact[index];
                colors[index] = Color.FromRgb(
                    (byte)((packed >> 16) & 255),
                    (byte)((packed >> 8) & 255),
                    (byte)(packed & 255));
            }

            quantizer = new PaletteQuantizer(colors, options);
        }
        else
        {
            quantizer = new OctreeQuantizer(options);
        }

        return "Palette";
    }

    private static void SaveTiff(Image<Rgba32> image, string path, string photometric, IQuantizer? quantizer)
    {
        if (!string.Equals(photometric, "Palette", StringComparison.Ordinal))
            throw new InvalidOperationException("Raster process returned no photometric.");

        SavePaletteTiff(image, path, quantizer);
    }

    private static void SavePaletteTiff(Image<Rgba32> image, string path, IQuantizer? quantizer)
    {
        if (quantizer is null)
            throw new InvalidOperationException("Raster process returned no photometric.");

        var frame = image.Frames.RootFrame;
        using var frameQuantizer = quantizer.CreatePixelSpecificQuantizer<Rgba32>(
            image.Configuration,
            new QuantizerOptions
            {
                MaxColors = PaletteColors
            });
        frameQuantizer.BuildPalette(new ExtensivePixelSamplingStrategy(), frame);
        using var quantized = frameQuantizer.QuantizeFrame(frame, frame.Bounds());
        var width = frame.Width;
        var row = new byte[width];
        var packed = PackBuffer(width);
        var sidecar = RawPalettePath(path);
        FileStream? raw = null;
        try
        {
            using var stream = OpenTiff(path);
            raw = OpenRawPalette(sidecar);
            WriteRawPalette(raw, quantized.Palette.Span);
            long stripBytes = 0;
            for (var y = 0; y < frame.Height; y++)
            {
                quantized.DangerousGetRowSpan(y).Slice(0, width).CopyTo(row);
                raw.Write(row, 0, row.Length);
                stripBytes += WritePackedRow(stream, row, packed);
            }

            FinishPageTiff(stream, stripBytes, width, frame.Height, PaletteColorMap(quantized.Palette.Span));
            raw.Dispose();
            raw = null;
        }
        catch
        {
            raw?.Dispose();
            RemoveRawPalette(sidecar);
            throw;
        }
    }

    internal static string RawPalettePath(string tiffPath)
    {
        return tiffPath + ".raw";
    }

    private static FileStream OpenRawPalette(string path)
    {
        return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
    }

    private static void WriteRawPalette(Stream stream, ReadOnlySpan<Rgba32> colors)
    {
        var count = Math.Min(colors.Length, PaletteColors);
        Span<byte> rgb = stackalloc byte[3];
        for (var index = 0; index < PaletteColors; index++)
        {
            if (index < count)
            {
                rgb[0] = colors[index].R;
                rgb[1] = colors[index].G;
                rgb[2] = colors[index].B;
            }
            else
            {
                rgb.Clear();
            }

            stream.Write(rgb);
        }
    }

    private static void RemoveRawPalette(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static void RemoveRawPalettes(IReadOnlyList<string> tiffPaths)
    {
        for (var index = 0; index < tiffPaths.Count; index++)
            RemoveRawPalette(RawPalettePath(tiffPaths[index]));
    }

    private static ushort[] PaletteColorMap(ReadOnlySpan<Rgba32> colors)
    {
        var map = new ushort[PaletteColors * 3];
        var count = Math.Min(colors.Length, PaletteColors);
        for (var index = 0; index < count; index++)
        {
            map[index] = (ushort)(colors[index].R * 257);
            map[PaletteColors + index] = (ushort)(colors[index].G * 257);
            map[(PaletteColors * 2) + index] = (ushort)(colors[index].B * 257);
        }

        return map;
    }

    private static FileStream OpenTiff(string path)
    {
        var stream = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        Span<byte> header = stackalloc byte[8];
        header[0] = 0x49;
        header[1] = 0x49;
        header[2] = 42;
        stream.Write(header);
        return stream;
    }

    private static byte[] PackBuffer(int bytesPerRow)
    {
        return new byte[bytesPerRow + ((bytesPerRow + 126) / 127) + 1];
    }

    private static int WritePackedRow(Stream stream, ReadOnlySpan<byte> row, byte[] packed)
    {
        var count = PackBitsRow(row, packed);
        stream.Write(packed, 0, count);
        return count;
    }

    private static int PackBitsRow(ReadOnlySpan<byte> row, Span<byte> packed)
    {
        const int maxRun = 127;
        var source = 0;
        var written = 0;
        var literal = 0;
        while (source < row.Length)
        {
            if (IsReplicate(row, source))
            {
                if (literal > 0)
                {
                    WriteLiteral(row, source, literal, packed, written);
                    written += literal + 1;
                    literal = 0;
                }

                var run = RunLength(row, source, maxRun);
                WriteRepeat(row, source, run, packed, written);
                written += 2;
                source += run;
                continue;
            }

            literal++;
            source++;
            if (literal >= maxRun)
            {
                WriteLiteral(row, source, literal, packed, written);
                written += literal + 1;
                literal = 0;
            }
        }

        if (literal > 0)
        {
            WriteLiteral(row, source, literal, packed, written);
            written += literal + 1;
        }

        return written;
    }

    private static bool IsReplicate(ReadOnlySpan<byte> row, int start)
    {
        var value = row[start];
        var matches = 0;
        for (var index = start + 1; index < row.Length; index++)
        {
            if (row[index] != value)
                break;

            matches++;
            if (matches >= 2)
                return true;
        }

        return false;
    }

    private static int RunLength(ReadOnlySpan<byte> row, int start, int maxRun)
    {
        var value = row[start];
        var count = 1;
        for (var index = start + 1; index < row.Length && count < maxRun; index++)
        {
            if (row[index] != value)
                break;

            count++;
        }

        return count;
    }

    private static void WriteLiteral(ReadOnlySpan<byte> row, int end, int length, Span<byte> packed, int at)
    {
        packed[at] = (byte)(length - 1);
        row.Slice(end - length, length).CopyTo(packed[(at + 1)..]);
    }

    private static void WriteRepeat(ReadOnlySpan<byte> row, int start, int length, Span<byte> packed, int at)
    {
        packed[at] = (byte)(sbyte)(1 - length);
        packed[at + 1] = row[start];
    }

    private static void FinishPageTiff(
        Stream stream,
        long stripBytes,
        int width,
        int height,
        ushort[] colorMap)
    {
        if ((stream.Position & 1) != 0)
            stream.WriteByte(0);

        var ifdOffset = (uint)stream.Position;
        var entries = new List<IfdEntry>(14);
        entries.Add(LongEntry(256, (uint)width));
        entries.Add(LongEntry(257, (uint)height));
        entries.Add(ShortEntry(258, 8));
        entries.Add(ShortEntry(259, 32773));
        entries.Add(ShortEntry(262, 3));
        entries.Add(LongEntry(273, 8));
        entries.Add(ShortEntry(277, 1));
        entries.Add(LongEntry(278, (uint)height));
        entries.Add(LongEntry(279, (uint)stripBytes));
        entries.Add(RationalEntry(282, Dpi));
        entries.Add(RationalEntry(283, Dpi));
        entries.Add(ShortEntry(284, 1));
        entries.Add(ShortEntry(296, 2));
        entries.Add(ShortsEntry(320, colorMap));

        var dataAt = (uint)(ifdOffset + 2 + (entries.Count * 12) + 4);
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            if (entry.Data is null)
                continue;

            entries[index] = entry with { Inline = dataAt };
            dataAt += (uint)(entry.Data.Length + (entry.Data.Length & 1));
        }

        Span<byte> scratch = stackalloc byte[4];
        WriteUInt16(stream, (ushort)entries.Count, scratch);
        foreach (var entry in entries)
        {
            WriteUInt16(stream, entry.Tag, scratch);
            WriteUInt16(stream, entry.Type, scratch);
            WriteUInt32(stream, entry.Count, scratch);
            WriteUInt32(stream, entry.Inline, scratch);
        }

        WriteUInt32(stream, 0, scratch);
        foreach (var entry in entries)
        {
            if (entry.Data is null)
                continue;

            stream.Write(entry.Data);
            if ((entry.Data.Length & 1) != 0)
                stream.WriteByte(0);
        }

        stream.Position = 4;
        WriteUInt32(stream, ifdOffset, scratch);
    }

    private static IfdEntry ShortEntry(ushort tag, ushort value)
    {
        return new IfdEntry(tag, 3, 1, value, null);
    }

    private static IfdEntry LongEntry(ushort tag, uint value)
    {
        return new IfdEntry(tag, 4, 1, value, null);
    }

    private static IfdEntry RationalEntry(ushort tag, int numerator)
    {
        var data = new byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(data, (uint)numerator);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4), 1);
        return new IfdEntry(tag, 5, 1, 0, data);
    }

    private static IfdEntry ShortsEntry(ushort tag, ushort[] values)
    {
        var data = new byte[values.Length * 2];
        for (var index = 0; index < values.Length; index++)
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(index * 2), values[index]);

        return new IfdEntry(tag, 3, (uint)values.Length, 0, data);
    }

    private static void WriteUInt16(Stream stream, ushort value, Span<byte> scratch)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(scratch, value);
        stream.Write(scratch[..2]);
    }

    private static void WriteUInt32(Stream stream, uint value, Span<byte> scratch)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(scratch, value);
        stream.Write(scratch);
    }

    private readonly record struct IfdEntry(ushort Tag, ushort Type, uint Count, uint Inline, byte[]? Data);

    private static void InsertPages(string jobPath, List<PageRow> rows)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(jobPath, "project.sqlite"),
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        };
        using var connection = new SqliteConnection(builder.ConnectionString);
        try
        {
            connection.Open();
            connection.Execute(
                """
                CREATE TABLE IF NOT EXISTS Page (
                    Id TEXT NOT NULL PRIMARY KEY,
                    SortOrder INTEGER NOT NULL,
                    Title TEXT NOT NULL,
                    FilePath TEXT NOT NULL,
                    Dpi INTEGER NOT NULL,
                    SourcePath TEXT NOT NULL,
                    SourcePageIndex INTEGER NOT NULL,
                    PixelWidth INTEGER NOT NULL,
                    PixelHeight INTEGER NOT NULL,
                    Photometric TEXT NOT NULL,
                    Rotation INTEGER NOT NULL,
                    WidthInches REAL NOT NULL,
                    HeightInches REAL NOT NULL,
                    LevelDegrees REAL NOT NULL DEFAULT 0
                )
                """);

            using var transaction = connection.BeginTransaction();
            var sort = connection.ExecuteScalar<long>(
                "SELECT COALESCE(MAX(SortOrder), 0) FROM Page",
                transaction: transaction);
            foreach (var row in rows)
            {
                sort++;
                connection.Execute(
                    """
                    INSERT INTO Page (
                        Id, SortOrder, Title, FilePath, Dpi,
                        SourcePath, SourcePageIndex, PixelWidth, PixelHeight,
                        Photometric, Rotation, WidthInches, HeightInches)
                    VALUES (
                        @Id, @SortOrder, @Title, @FilePath, @Dpi,
                        @SourcePath, @SourcePageIndex, @PixelWidth, @PixelHeight,
                        @Photometric, @Rotation, @WidthInches, @HeightInches)
                    """,
                    new
                    {
                        row.Id,
                        SortOrder = sort,
                        row.Title,
                        row.FilePath,
                        Dpi,
                        row.SourcePath,
                        row.SourcePageIndex,
                        row.PixelWidth,
                        row.PixelHeight,
                        row.Photometric,
                        Rotation = 0,
                        row.WidthInches,
                        row.HeightInches
                    },
                    transaction);
            }

            transaction.Commit();
        }
        catch
        {
            var sidecars = new string[rows.Count];
            for (var index = 0; index < rows.Count; index++)
                sidecars[index] = Path.Combine(jobPath, rows[index].FilePath);

            RemoveRawPalettes(sidecars);
            throw;
        }
    }

    private static string TiffPath(string pagesDirectory, string stem)
    {
        var plain = Path.Combine(pagesDirectory, stem + ".tif");
        if (!File.Exists(plain))
            return plain;

        for (var suffix = 2; ; suffix++)
        {
            var path = Path.Combine(
                pagesDirectory,
                stem + "_" + suffix.ToString(CultureInfo.InvariantCulture) + ".tif");
            if (!File.Exists(path))
                return path;
        }
    }

    private static int DevicePixels(double points)
    {
        if (points <= 0)
            throw new InvalidDataException("PDF page size is not positive.");

        var pixels = (int)Math.Round(points * Dpi / PointsPerInch, MidpointRounding.AwayFromZero);
        return Math.Max(1, pixels);
    }

    private readonly record struct SourcePage(int Number, double WidthPoints, double HeightPoints);

    private readonly record struct PageRow(
        string Id,
        string Title,
        string FilePath,
        string SourcePath,
        int SourcePageIndex,
        int PixelWidth,
        int PixelHeight,
        string Photometric,
        int Rotation,
        double WidthInches,
        double HeightInches);
}
