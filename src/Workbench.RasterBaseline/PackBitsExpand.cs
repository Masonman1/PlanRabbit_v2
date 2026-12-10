namespace Workbench.RasterBaseline;

static class PackBitsExpand
{
    internal static ExpandResult Unpack(ReadOnlySpan<byte> packed, Action<ReadOnlySpan<byte>> write)
    {
        long written = 0;
        var index = 0;
        Span<byte> run = stackalloc byte[128];
        while (index < packed.Length)
        {
            var control = (sbyte)packed[index];
            index++;
            if (control >= 0)
            {
                var count = control + 1;
                if (index > packed.Length - count)
                    return new ExpandResult(written, ExpandStop.LiteralPast);

                write(packed.Slice(index, count));
                index += count;
                written += count;
                continue;
            }

            if (control == -128)
                continue;

            var repeat = 1 - control;
            if (index >= packed.Length)
                return new ExpandResult(written, ExpandStop.ReplicatePast);

            var value = packed[index];
            index++;
            run[..repeat].Fill(value);
            write(run[..repeat]);
            written += repeat;
        }

        return new ExpandResult(written, ExpandStop.Done);
    }

    internal readonly record struct ExpandResult(long Count, ExpandStop Stop);

    internal enum ExpandStop
    {
        Done,
        LiteralPast,
        ReplicatePast
    }
}
