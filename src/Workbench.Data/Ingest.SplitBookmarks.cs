using System.Globalization;
using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Tokens;
using UglyToad.PdfPig.Writer;

namespace Workbench.Data;

public static partial class Ingest
{
    internal static bool SplitBookmarks(
        string jobPath,
        CopiedPlan plan,
        List<string> createdPlans,
        Action<CopiedPlan> feed)
    {
        using var document = PdfDocument.Open(plan.FullPath);
        if (document.NumberOfPages <= 1)
            return false;

        var stem = Path.GetFileNameWithoutExtension(plan.FullPath);
        var kept = ReadKeptBookmarks(document, out var identityLabels);
        List<SheetSpan> spans;
        if (identityLabels is not null)
            spans = IdentitySpans(identityLabels, stem);
        else if (kept.Count == 0)
            return false;
        else
            spans = BookmarkSpans(document, kept);

        var sheetsDirectory = Path.Combine(jobPath, "plans", "sheets");
        Directory.CreateDirectory(sheetsDirectory);
        for (var index = 0; index < spans.Count; index++)
        {
            var title = FileNameSanitizer.Sanitize(spans[index].Title);
            var path = NextSheetPath(sheetsDirectory, title);
            createdPlans.Add(path);
            WriteSheetRange(document, spans[index].Start, spans[index].End, path);
            feed(new CopiedPlan(RelativeToJob(jobPath, path), Path.GetFullPath(path), true, title));
        }

        return true;
    }

    private static List<SheetSpan> BookmarkSpans(PdfDocument document, List<SheetBookmark> kept)
    {
        var spans = new List<SheetSpan>(kept.Count);
        var last = document.NumberOfPages - 1;
        for (var index = 0; index < kept.Count; index++)
        {
            var start = kept[index].Page;
            var end = index + 1 < kept.Count ? kept[index + 1].Page - 1 : last;
            spans.Add(new SheetSpan(start, end, kept[index].Title));
        }

        return spans;
    }

    private static List<SheetSpan> IdentitySpans(string?[] labels, string stem)
    {
        var spans = new List<SheetSpan>(labels.Length);
        for (var page = 0; page < labels.Length; page++)
        {
            var title = labels[page];
            if (string.IsNullOrEmpty(title))
                title = stem + "_p" + (page + 1).ToString("000", CultureInfo.InvariantCulture);

            spans.Add(new SheetSpan(page, page, title));
        }

        return spans;
    }

    private static List<SheetBookmark> ReadKeptBookmarks(PdfDocument document, out string?[]? identityLabels)
    {
        identityLabels = null;
        var catalog = document.Structure.Catalog.CatalogDictionary;
        var pageCount = document.NumberOfPages;
        var pageNumbers = new Dictionary<IndirectReference, int>();
        var seenPages = new HashSet<IndirectReference>();
        var number = 1;
        if (TryDictionary(document, catalog, NameToken.Pages, out var pageTree))
            WalkPageTree(document, pageTree, null, pageNumbers, seenPages, ref number);

        var names = new Dictionary<string, int>(StringComparer.Ordinal);
        ReadNamedPages(document, catalog, pageNumbers, names);

        var kept = new List<SheetBookmark>();
        if (!TryDictionary(document, catalog, NameToken.Outlines, out var outlines))
            return kept;

        if (!TryLinked(document, outlines, NameToken.First, out var root, out var rootReference))
            return kept;

        var sample = new OffsetSample(document);
        WalkOutline(
            document,
            root,
            rootReference,
            pageNumbers,
            names,
            pageCount,
            kept,
            new HashSet<int>(),
            new HashSet<IndirectReference>(),
            sample);
        sample.Finish();
        if (sample.Identity)
        {
            identityLabels = sample.Labels;
            return kept;
        }

        kept.Sort(static (left, right) => left.Page.CompareTo(right.Page));
        return kept;
    }

    private static bool WalkOutline(
        PdfDocument document,
        DictionaryToken node,
        IndirectReference reference,
        Dictionary<IndirectReference, int> pageNumbers,
        Dictionary<string, int> names,
        int pageCount,
        List<SheetBookmark> kept,
        HashSet<int> taken,
        HashSet<IndirectReference> seen,
        OffsetSample sample)
    {
        while (true)
        {
            if (!seen.Add(reference))
                return true;

            if (TryDestinationPage(document, node, pageNumbers, names, out var page)
                && page > 0
                && page <= pageCount)
            {
                var zeroBased = page - 1;
                if (taken.Add(zeroBased))
                {
                    kept.Add(new SheetBookmark(zeroBased, ReadTitle(document, node)));
                    if (sample.Observe(kept[kept.Count - 1]))
                        return false;
                }
            }

            if (TryLinked(document, node, NameToken.First, out var child, out var childReference))
            {
                if (!WalkOutline(
                    document,
                    child,
                    childReference,
                    pageNumbers,
                    names,
                    pageCount,
                    kept,
                    taken,
                    seen,
                    sample))
                    return false;
            }

            if (!TryLinked(document, node, NameToken.Next, out node, out reference))
                return true;
        }
    }

    private static bool TryDestinationPage(
        PdfDocument document,
        DictionaryToken node,
        Dictionary<IndirectReference, int> pageNumbers,
        Dictionary<string, int> names,
        out int page)
    {
        page = 0;
        if (node.TryGet(NameToken.Dest, out IToken? destination)
            && destination is not null
            && TryBookmarkDestination(document, destination, pageNumbers, names, out page))
            return true;

        if (!TryDictionary(document, node, NameToken.A, out var action))
            return false;

        if (!TryName(document, action, NameToken.S, out var kind) || !kind.Equals(NameToken.GoTo))
            return false;

        return action.TryGet(NameToken.D, out destination)
            && destination is not null
            && TryBookmarkDestination(document, destination, pageNumbers, names, out page);
    }

    private static bool TryBookmarkDestination(
        PdfDocument document,
        IToken token,
        Dictionary<IndirectReference, int> pageNumbers,
        Dictionary<string, int> names,
        out int page)
    {
        if (TryDestinationValue(document, token, pageNumbers, out page, 0))
            return true;

        if (!TryDirect(document, token, out var resolved))
            return false;

        var key = TokenText(resolved);
        return key is not null && names.TryGetValue(key, out page);
    }

    private static void ReadNamedPages(
        PdfDocument document,
        DictionaryToken catalog,
        Dictionary<IndirectReference, int> pageNumbers,
        Dictionary<string, int> names)
    {
        if (TryDictionary(document, catalog, NameToken.Dests, out var dests))
        {
            foreach (var pair in dests.Data)
            {
                if (TryDestinationValue(document, pair.Value, pageNumbers, out var page, 0))
                    names[pair.Key] = page;
            }
        }

        if (TryDictionary(document, catalog, NameToken.Names, out var nameDictionary)
            && TryDictionary(document, nameDictionary, NameToken.Dests, out var tree))
            FlattenNameTree(document, tree, null, pageNumbers, names, new HashSet<IndirectReference>());
    }

    private static void FlattenNameTree(
        PdfDocument document,
        DictionaryToken node,
        IndirectReference? self,
        Dictionary<IndirectReference, int> pageNumbers,
        Dictionary<string, int> names,
        HashSet<IndirectReference> seen)
    {
        if (self is IndirectReference reference && !seen.Add(reference))
            return;

        if (TryArray(document, node, NameToken.Names, out var entries))
        {
            for (var index = 0; index + 1 < entries.Data.Count; index += 2)
            {
                if (!TryDirect(document, entries.Data[index], out var keyToken))
                    continue;

                var key = TokenText(keyToken);
                if (key is null)
                    continue;

                if (TryDestinationValue(document, entries.Data[index + 1], pageNumbers, out var page, 0))
                    names[key] = page;
            }
        }

        if (!TryArray(document, node, NameToken.Kids, out var kids))
            return;

        foreach (var kid in kids.Data)
        {
            if (kid is not IndirectReferenceToken link)
                continue;

            if (!TryDirect(document, link, out var resolved) || resolved is not DictionaryToken child)
                continue;

            FlattenNameTree(document, child, link.Data, pageNumbers, names, seen);
        }
    }

    private static bool TryDestinationValue(
        PdfDocument document,
        IToken token,
        Dictionary<IndirectReference, int> pageNumbers,
        out int page,
        int depth)
    {
        page = 0;
        if (depth > 8 || !TryDirect(document, token, out var resolved))
            return false;

        if (resolved is ArrayToken array)
            return TryArrayPage(document, array, pageNumbers, out page);

        if (resolved is DictionaryToken dictionary
            && dictionary.TryGet(NameToken.D, out IToken? destination)
            && destination is not null)
            return TryDestinationValue(document, destination, pageNumbers, out page, depth + 1);

        return false;
    }

    private static bool TryArrayPage(
        PdfDocument document,
        ArrayToken array,
        Dictionary<IndirectReference, int> pageNumbers,
        out int page)
    {
        page = 0;
        if (array.Data.Count == 0)
            return false;

        var first = array.Data[0];
        if (first is IndirectReferenceToken reference)
            return pageNumbers.TryGetValue(reference.Data, out page);

        if (TryDirect(document, first, out var resolved) && resolved is NumericToken numeric)
        {
            // A numeric destination entry is zero-based. The stored page subtracts one from the 1-based number.
            page = numeric.Int + 1;
            return true;
        }

        return false;
    }

    private static void WalkPageTree(
        PdfDocument document,
        DictionaryToken node,
        IndirectReference? self,
        Dictionary<IndirectReference, int> pageNumbers,
        HashSet<IndirectReference> seen,
        ref int number)
    {
        if (self is IndirectReference reference && !seen.Add(reference))
            return;

        var isTree = TryName(document, node, NameToken.Type, out var type)
            ? type.Equals(NameToken.Pages)
            : node.TryGet(NameToken.Kids, out _);
        if (isTree && TryArray(document, node, NameToken.Kids, out var kids))
        {
            foreach (var kid in kids.Data)
            {
                if (kid is not IndirectReferenceToken link)
                    continue;

                if (!TryDirect(document, link, out var resolved) || resolved is not DictionaryToken child)
                    continue;

                WalkPageTree(document, child, link.Data, pageNumbers, seen, ref number);
            }

            return;
        }

        if (self is IndirectReference pageReference)
            pageNumbers[pageReference] = number;

        number++;
    }

    private static string ReadTitle(PdfDocument document, DictionaryToken node)
    {
        if (!node.TryGet(NameToken.Title, out IToken? token) || token is null)
            return "";

        if (!TryDirect(document, token, out var resolved))
            return "";

        return TokenText(resolved) ?? "";
    }

    private static void WriteSheetRange(PdfDocument document, int start, int end, string path)
    {
        using var builder = new PdfDocumentBuilder();
        for (var page = start; page <= end; page++)
            builder.AddPage(document, page + 1);

        File.WriteAllBytes(path, builder.Build());
    }

    private static string NextSheetPath(string sheetsDirectory, string title)
    {
        var plain = Path.Combine(sheetsDirectory, title + ".pdf");
        if (!File.Exists(plain))
            return plain;

        for (var suffix = 2; ; suffix++)
        {
            var path = Path.Combine(
                sheetsDirectory,
                title + "_" + suffix.ToString(CultureInfo.InvariantCulture) + ".pdf");
            if (!File.Exists(path))
                return path;
        }
    }

    private static bool TryLabelRanges(PdfDocument document, out List<LabelRange> ranges)
    {
        ranges = null!;
        var catalog = document.Structure.Catalog.CatalogDictionary;
        if (!TryDictionary(document, catalog, NameToken.PageLabels, out var tree))
            return false;

        var found = new List<LabelRange>();
        WalkLabelTree(document, tree, null, found, new HashSet<IndirectReference>());
        if (found.Count == 0)
            return false;

        found.Sort(static (left, right) => left.Start.CompareTo(right.Start));
        ranges = found;
        return true;
    }

    private static void WalkLabelTree(
        PdfDocument document,
        DictionaryToken node,
        IndirectReference? self,
        List<LabelRange> ranges,
        HashSet<IndirectReference> seen)
    {
        if (self is IndirectReference reference && !seen.Add(reference))
            return;

        if (TryArray(document, node, NameToken.Nums, out var entries))
        {
            for (var index = 0; index + 1 < entries.Data.Count; index += 2)
            {
                if (!TryLabelStart(document, entries.Data[index], out var start))
                    continue;

                if (!TryLabelValue(document, entries.Data[index + 1], out var value))
                    continue;

                AddLabelRange(ranges, new LabelRange(start, value.Prefix, value.Style, value.First));
            }
        }

        if (!TryArray(document, node, NameToken.Kids, out var kids))
            return;

        foreach (var kid in kids.Data)
        {
            if (kid is not IndirectReferenceToken link)
                continue;

            if (!TryDirect(document, link, out var resolved) || resolved is not DictionaryToken child)
                continue;

            WalkLabelTree(document, child, link.Data, ranges, seen);
        }
    }

    private static void AddLabelRange(List<LabelRange> ranges, LabelRange range)
    {
        for (var index = 0; index < ranges.Count; index++)
        {
            if (ranges[index].Start != range.Start)
                continue;

            ranges[index] = range;
            return;
        }

        ranges.Add(range);
    }

    private static bool TryLabelStart(PdfDocument document, IToken token, out int start)
    {
        start = 0;
        if (!TryDirect(document, token, out var resolved) || resolved is not NumericToken numeric || numeric.Int < 0)
            return false;

        start = numeric.Int;
        return true;
    }

    private static bool TryLabelValue(PdfDocument document, IToken token, out LabelValue value)
    {
        value = default;
        if (!TryDirect(document, token, out var resolved) || resolved is not DictionaryToken dictionary)
            return false;

        var prefix = "";
        if (dictionary.TryGet(NameToken.P, out IToken? prefixToken)
            && prefixToken is not null
            && TryDirect(document, prefixToken, out var prefixResolved))
            prefix = TokenText(prefixResolved) ?? "";

        var style = LabelStyle.None;
        if (TryName(document, dictionary, NameToken.S, out var styleName))
            style = ReadStyle(styleName);

        var first = 1;
        if (dictionary.TryGet(NameToken.St, out IToken? startToken)
            && startToken is not null
            && TryDirect(document, startToken, out var startResolved)
            && startResolved is NumericToken numeric
            && numeric.Int >= 1)
            first = numeric.Int;

        value = new LabelValue(prefix, style, first);
        return true;
    }

    private static LabelStyle ReadStyle(NameToken name)
    {
        return name.Data switch
        {
            "D" => LabelStyle.Decimal,
            "R" => LabelStyle.RomanUpper,
            "r" => LabelStyle.RomanLower,
            "A" => LabelStyle.LettersUpper,
            "a" => LabelStyle.LettersLower,
            _ => LabelStyle.None
        };
    }

    private static string?[] ExpandLabels(List<LabelRange> ranges, int pageCount)
    {
        var labels = new string?[pageCount];
        for (var page = 0; page < pageCount; page++)
            labels[page] = LabelFor(ranges, page);

        return labels;
    }

    private static string? LabelFor(List<LabelRange> ranges, int page)
    {
        var found = -1;
        var low = 0;
        var high = ranges.Count - 1;
        while (low <= high)
        {
            var mid = low + ((high - low) / 2);
            if (ranges[mid].Start <= page)
            {
                found = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        if (found < 0)
            return null;

        return FormatRange(ranges[found], page);
    }

    private static string? FormatRange(LabelRange range, int page)
    {
        if (range.Style == LabelStyle.None)
            return range.Prefix.Length == 0 ? null : range.Prefix;

        var number = range.First + (page - range.Start);
        if (number < 1)
            return range.Prefix.Length == 0 ? null : range.Prefix;

        return range.Prefix + FormatLabelNumber(range.Style, number);
    }

    private static string FormatLabelNumber(LabelStyle style, int number)
    {
        return style switch
        {
            LabelStyle.RomanUpper => Roman(number, true),
            LabelStyle.RomanLower => Roman(number, false),
            LabelStyle.LettersUpper => Letters(number, 'A'),
            LabelStyle.LettersLower => Letters(number, 'a'),
            _ => number.ToString(CultureInfo.InvariantCulture)
        };
    }

    private static string Roman(int number, bool upper)
    {
        var values = new[] { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
        var upperGlyphs = new[] { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };
        var lowerGlyphs = new[] { "m", "cm", "d", "cd", "c", "xc", "l", "xl", "x", "ix", "v", "iv", "i" };
        var glyphs = upper ? upperGlyphs : lowerGlyphs;
        var buffer = new StringBuilder();
        var rest = number;
        for (var index = 0; index < values.Length; index++)
        {
            while (rest >= values[index])
            {
                buffer.Append(glyphs[index]);
                rest -= values[index];
            }
        }

        return buffer.ToString();
    }

    private static string Letters(int number, char start)
    {
        var index = number - 1;
        return new string((char)(start + (index % 26)), (index / 26) + 1);
    }

    private static bool TitleMatchesLabel(string title, string label)
    {
        if (title.Length == 0 || label.Length == 0)
            return false;

        if (string.Equals(title, label, StringComparison.Ordinal))
            return true;

        return title.Length > label.Length
            && title.StartsWith(label, StringComparison.Ordinal)
            && !char.IsLetterOrDigit(title[label.Length]);
    }

    private static bool TryUniquePage(string?[] labels, string title, int? offset, int destination, out int page)
    {
        page = -1;
        var matches = 0;
        var matched = -1;
        for (var index = 0; index < labels.Length; index++)
        {
            var label = labels[index];
            if (label is null || !TitleMatchesLabel(title, label))
                continue;

            if (offset is int known && destination - index == known)
            {
                page = index;
                return true;
            }

            matches++;
            matched = index;
        }

        if (matches != 1)
            return false;

        page = matched;
        return true;
    }

    private sealed class OffsetSample
    {
        private const int Window = 3;
        private readonly PdfDocument _document;
        private readonly int _pageCount;
        private List<LabelRange>? _ranges;
        private string?[]? _labels;
        private int _seen;
        private int _conclusive;
        private int _offset;
        private bool _hasOffset;
        private bool _closed;

        public OffsetSample(PdfDocument document)
        {
            _document = document;
            _pageCount = document.NumberOfPages;
        }

        public bool Identity { get; private set; }

        public string?[]? Labels => _labels;

        public bool Observe(SheetBookmark bookmark)
        {
            if (Identity)
                return true;

            if (_closed)
                return false;

            if (_ranges is null)
            {
                if (!TryLabelRanges(_document, out var ranges))
                {
                    _closed = true;
                    return false;
                }

                _ranges = ranges;
            }

            _seen++;
            var kind = Classify(bookmark);
            if (kind == SampleKind.Conflict || (kind == SampleKind.Offset && _conclusive >= 2 && _offset != 0))
            {
                Identity = true;
                return true;
            }

            if (_seen >= Window)
                _closed = true;

            return false;
        }

        public void Finish()
        {
            if (!Identity
                && _ranges is not null
                && _hasOffset
                && _offset != 0
                && _conclusive >= 1
                && _seen <= 1)
                Identity = true;

            if (Identity && _ranges is not null)
                _labels ??= ExpandLabels(_ranges, _pageCount);
        }

        private SampleKind Classify(SheetBookmark bookmark)
        {
            if ((uint)bookmark.Page >= (uint)_pageCount)
                return SampleKind.Skip;

            var destination = LabelFor(_ranges!, bookmark.Page);
            if (destination is not null && TitleMatchesLabel(bookmark.Title, destination))
                return NoteOffset(0);

            _labels ??= ExpandLabels(_ranges!, _pageCount);
            if (!TryUniquePage(_labels, bookmark.Title, _hasOffset ? _offset : null, bookmark.Page, out var page))
                return SampleKind.Skip;

            return NoteOffset(bookmark.Page - page);
        }

        private SampleKind NoteOffset(int offset)
        {
            if (_hasOffset && _offset != offset)
                return SampleKind.Conflict;

            _hasOffset = true;
            _offset = offset;
            _conclusive++;
            return SampleKind.Offset;
        }
    }

    private enum SampleKind
    {
        Skip,
        Offset,
        Conflict
    }

    private enum LabelStyle
    {
        None,
        Decimal,
        RomanUpper,
        RomanLower,
        LettersUpper,
        LettersLower
    }

    private readonly record struct LabelValue(string Prefix, LabelStyle Style, int First);

    private readonly record struct LabelRange(int Start, string Prefix, LabelStyle Style, int First);

    private readonly record struct SheetSpan(int Start, int End, string Title);

    private readonly record struct SheetBookmark(int Page, string Title);
}
