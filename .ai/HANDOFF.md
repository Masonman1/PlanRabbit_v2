Success: Lower the palette MaxColors from 256 to 64 so the octree and frame map are smaller.
Files: src/Workbench.Data/Ingest.WriteTiff.Palette.cs, src/Workbench.Data/Ingest.TiffEncode.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- PaletteColors stays 256. OctreeQuantizer and CreatePixelSpecificQuantizer receive MaxColors 64. The TIFF colormap and the .raw header stay 256 by 3, and the editor reader still uses Ingest.PaletteColors.
- DefaultPixelSamplingStrategy, the near-white force, the TIFF write, and the quantize and TIFF stopwatches are unchanged.
- A two-page ingest wrote one timings.txt line per page. Both colormaps had 768 entries. IngestProgress.CompleteText still appends invariant one-decimal seconds. That file is outside this packet.
