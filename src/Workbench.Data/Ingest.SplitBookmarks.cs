using System.Globalization;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Tokens;
using UglyToad.PdfPig.Writer;

namespace Workbench.Data;

public static partial class Ingest
{
    internal static List<CopiedPlan>? SplitBookmarks(string jobPath, CopiedPlan plan, List<string> createdPlans)
    {
        using var document = PdfDocument.Open(plan.FullPath);
        if (document.NumberOfPages <= 1)
            return null;

        var kept = ReadKeptBookmarks(document);
        if (kept.Count == 0)
            return null;

        var sheetsDirectory = Path.Combine(jobPath, "plans", "sheets");
        Directory.CreateDirectory(sheetsDirectory);
        var sheets = new List<CopiedPlan>(kept.Count);
        for (var index = 0; index < kept.Count; index++)
        {
            var start = kept[index].Page;
            var end = index + 1 < kept.Count
                ? kept[index + 1].Page - 1
                : document.NumberOfPages - 1;
            var title = FileNameSanitizer.Sanitize(kept[index].Title);
            var path = NextSheetPath(sheetsDirectory, title);
            createdPlans.Add(path);
            WriteSheetRange(document, start, end, path);
            sheets.Add(new CopiedPlan(RelativeToJob(jobPath, path), Path.GetFullPath(path), true, title));
        }

        return sheets;
    }

    private static List<SheetBookmark> ReadKeptBookmarks(PdfDocument document)
    {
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

        WalkOutline(
            document,
            root,
            rootReference,
            pageNumbers,
            names,
            pageCount,
            kept,
            new HashSet<int>(),
            new HashSet<IndirectReference>());
        kept.Sort(static (left, right) => left.Page.CompareTo(right.Page));
        return kept;
    }

    private static void WalkOutline(
        PdfDocument document,
        DictionaryToken node,
        IndirectReference reference,
        Dictionary<IndirectReference, int> pageNumbers,
        Dictionary<string, int> names,
        int pageCount,
        List<SheetBookmark> kept,
        HashSet<int> taken,
        HashSet<IndirectReference> seen)
    {
        while (true)
        {
            if (!seen.Add(reference))
                return;

            if (TryDestinationPage(document, node, pageNumbers, names, out var page)
                && page > 0
                && page <= pageCount)
            {
                var zeroBased = page - 1;
                if (taken.Add(zeroBased))
                    kept.Add(new SheetBookmark(zeroBased, ReadTitle(document, node)));
            }

            if (TryLinked(document, node, NameToken.First, out var child, out var childReference))
            {
                WalkOutline(
                    document,
                    child,
                    childReference,
                    pageNumbers,
                    names,
                    pageCount,
                    kept,
                    taken,
                    seen);
            }

            if (!TryLinked(document, node, NameToken.Next, out node, out reference))
                return;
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

    private static bool TryLinked(
        PdfDocument document,
        DictionaryToken parent,
        NameToken key,
        out DictionaryToken node,
        out IndirectReference reference)
    {
        node = null!;
        reference = default;
        if (!parent.TryGet(key, out IToken? token) || token is not IndirectReferenceToken link)
            return false;

        if (!TryDirect(document, link, out var resolved) || resolved is not DictionaryToken dictionary)
            return false;

        node = dictionary;
        reference = link.Data;
        return true;
    }

    private static bool TryDictionary(
        PdfDocument document,
        DictionaryToken parent,
        NameToken key,
        out DictionaryToken dictionary)
    {
        dictionary = null!;
        return parent.TryGet(key, out IToken? token)
            && token is not null
            && TryDirect(document, token, out var resolved)
            && resolved is DictionaryToken read
            && Assign(read, out dictionary);
    }

    private static bool TryArray(PdfDocument document, DictionaryToken parent, NameToken key, out ArrayToken array)
    {
        array = null!;
        return parent.TryGet(key, out IToken? token)
            && token is not null
            && TryDirect(document, token, out var resolved)
            && resolved is ArrayToken read
            && Assign(read, out array);
    }

    private static bool TryName(PdfDocument document, DictionaryToken parent, NameToken key, out NameToken name)
    {
        name = null!;
        return parent.TryGet(key, out IToken? token)
            && token is not null
            && TryDirect(document, token, out var resolved)
            && resolved is NameToken read
            && Assign(read, out name);
    }

    private static bool Assign<T>(T value, out T result)
    {
        result = value;
        return true;
    }

    private static bool TryDirect(PdfDocument document, IToken token, out IToken resolved)
    {
        if (token is not IndirectReferenceToken link)
        {
            resolved = token;
            return true;
        }

        if (!document.Structure.CrossReferenceTable.ObjectOffsets.ContainsKey(link.Data))
        {
            resolved = null!;
            return false;
        }

        var data = document.Structure.GetObject(link.Data).Data;
        if (data is null)
        {
            resolved = null!;
            return false;
        }

        resolved = data;
        return true;
    }

    private static string? TokenText(IToken token)
    {
        return token switch
        {
            StringToken text => text.Data,
            HexToken hex => hex.Data,
            NameToken name => name.Data,
            _ => null
        };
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

    private readonly record struct SheetBookmark(int Page, string Title);
}
