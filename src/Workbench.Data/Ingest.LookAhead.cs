using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Geometry;
using UglyToad.PdfPig.Outline.Destinations;
using UglyToad.PdfPig.Tokens;

namespace Workbench.Data;

public static partial class Ingest
{
    private const int LookAheadBound = 8;

    private readonly record struct LookAheadSheet(Func<CopiedPlan> Prepare, int PageCount);

    private readonly record struct PageExtent(double Width, double Height);

    // Extract the next page while LookAheadBound pages are already waiting for a worker.
    private static void ExtractAhead(
        IReadOnlyList<LookAheadSheet> sheets,
        Func<CopiedPlan, int, int, ParallelPage> read,
        RasterInbox inbox)
    {
        var index = 0;
        for (var sheet = 0; sheet < sheets.Count; sheet++)
        {
            var planned = sheets[sheet];
            var plan = planned.Prepare();
            for (var number = 1; number <= planned.PageCount; number++)
            {
                inbox.Add(read(plan, number, index));
                index++;
            }
        }
    }

    private static PageExtent PageExtentFor(PdfDocument document, int pageNumber)
    {
        try
        {
            document.AddPageFactory(new PageExtentFactory(document));
        }
        catch (InvalidOperationException error) when (error.Message.Contains("already added", StringComparison.Ordinal))
        {
        }

        return document.GetPage<PageExtent>(pageNumber);
    }

    private sealed class PageExtentFactory : IPageFactory<PageExtent>
    {
        private readonly PdfDocument _document;

        public PageExtentFactory(PdfDocument document)
        {
            _document = document;
        }

        public PageExtent Create(
            int number,
            DictionaryToken dictionary,
            PageTreeMembers pageTreeMembers,
            NamedDestinations namedDestinations)
        {
            var media = MediaBounds(dictionary, pageTreeMembers);
            var crop = CropBounds(dictionary, media);
            var viewed = ViewedBounds(media, crop, Rotation(dictionary, pageTreeMembers));
            return new PageExtent(viewed.Width, viewed.Height);
        }

        private PdfRectangle MediaBounds(DictionaryToken dictionary, PageTreeMembers pageTreeMembers)
        {
            var read = ReadBox(dictionary, NameToken.MediaBox);
            if (read == BoxRead.Invalid)
                return MediaBox.Letter.Bounds;

            if (read == BoxRead.Found)
                return _bounds;

            if (pageTreeMembers.MediaBox is not null)
                return pageTreeMembers.MediaBox.Bounds;

            return MediaBox.Letter.Bounds;
        }

        private PdfRectangle CropBounds(DictionaryToken dictionary, PdfRectangle media)
        {
            var read = ReadBox(dictionary, NameToken.CropBox);
            if (read == BoxRead.Found)
                return _bounds;

            return media;
        }

        private BoxRead ReadBox(DictionaryToken dictionary, NameToken key)
        {
            _bounds = default;
            if (!TryArray(_document, dictionary, key, out var array))
                return BoxRead.Missing;

            if (!TryRectangle(array, out _bounds))
                return BoxRead.Invalid;

            return BoxRead.Found;
        }

        private PdfRectangle _bounds;

        private bool TryRectangle(ArrayToken array, out PdfRectangle bounds)
        {
            bounds = default;
            if (array.Length != 4)
                return false;

            var values = new double[4];
            for (var index = 0; index < 4; index++)
            {
                if (!TryDirect(_document, array.Data[index], out var token) || token is not NumericToken number)
                    return false;

                values[index] = number.Double;
            }

            bounds = new PdfRectangle(values[0], values[1], values[2], values[3]);
            return true;
        }

        private int Rotation(DictionaryToken dictionary, PageTreeMembers pageTreeMembers)
        {
            if (!dictionary.TryGet(NameToken.Rotate, out IToken? token)
                || token is null
                || !TryDirect(_document, token, out var resolved)
                || resolved is not NumericToken number)
                return pageTreeMembers.Rotation;

            return number.Int;
        }
    }

    private enum BoxRead
    {
        Missing,
        Invalid,
        Found
    }

    private static PdfRectangle ViewedBounds(PdfRectangle media, PdfRectangle crop, int rotation)
    {
        var viewed = media.Intersect(crop) ?? crop;
        var matrix = InitialMatrix(viewed, new PageRotationDegrees(rotation).Value);
        if (matrix == TransformationMatrix.Identity)
            return viewed;

        media = matrix.Transform(media).Normalise();
        crop = matrix.Transform(crop).Normalise();
        return media.Intersect(crop) ?? crop;
    }

    private static TransformationMatrix InitialMatrix(PdfRectangle viewed, int rotation)
    {
        if (rotation == 0 && viewed.Left == 0 && viewed.Bottom == 0)
            return TransformationMatrix.Identity;

        var origin = TransformationMatrix.GetTranslationMatrix(-viewed.Left, -viewed.Bottom);
        if (rotation == 0)
            return origin;

        double dx;
        double dy;
        if (rotation == 90)
        {
            dx = 0;
            dy = viewed.Width;
        }
        else if (rotation == 180)
        {
            dx = viewed.Width;
            dy = viewed.Height;
        }
        else if (rotation == 270)
        {
            dx = viewed.Height;
            dy = 0;
        }
        else
            throw new InvalidDataException("PDF page rotation is not a quarter turn.");

        var turn = TransformationMatrix.GetRotationMatrix(-rotation);
        var shift = TransformationMatrix.GetTranslationMatrix(dx, dy);
        return origin.Multiply(turn.Multiply(shift));
    }
}
