Success: Switch the quantizer from OctreeQuantizer to WuQuantizer and restore MaxColors to 256.
Files: src/Workbench.Data/Ingest.WriteTiff.Palette.cs, src/Workbench.Data/Ingest.TiffEncode.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- ChoosePhotometric builds a WuQuantizer with MaxColors = PaletteColors (256) and Dither null. CreatePixelSpecificQuantizer receives MaxColors = PaletteColors. The literal 64 is gone.
- PaletteColors stays 256. DefaultPixelSamplingStrategy, the near-white force, the TIFF write, the 256-slot colormap, and the quantize and TIFF stopwatches are unchanged.
- A two-page ingest wrote one timings.txt line per page. Each sidecar was 768 palette bytes plus the pixels. The dialog complete line was "job complete - no errors (2.3 s)".
