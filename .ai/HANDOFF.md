Success: Parallelize the per-row index remap and PackBits compression in SavePaletteTiff, then write the packed rows to the stream in order. Last ingest optimization packet.
Files: src/Workbench.Data/Ingest.TiffEncode.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- SavePaletteTiff uses Parallel.For with MaxDegreeOfParallelism at ProcessorCount - 1, floored at 1. RemapAndPackRow gives each row its own index buffer and its own packed buffer. Packed rows are written to the stream in y-order after that work, then FinishPageTiff.
- RowsPerStrip, strip offset 8, StripByteCounts, the 256-slot color map, the near-white force, WuQuantizer, and the quantize and TIFF stopwatches are unchanged. WritePackedRow is removed.
- A two-page ingest wrote one timings.txt line per page. Each sidecar was 768 palette bytes plus 600 by 600 indices. The dialog complete line was "job complete - no errors (1.5 s)".
