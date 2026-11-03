using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Tokens;

namespace Workbench.Data;

public static partial class Ingest
{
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
}
