Success: Switch palette sampling from ExtensivePixelSamplingStrategy to DefaultPixelSamplingStrategy so quantize no longer walks every pixel.
Files: src/Workbench.Data/Ingest.TiffEncode.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- SavePaletteTiff calls BuildPalette with the parameterless DefaultPixelSamplingStrategy. MaxColors stays PaletteColors (256). OctreeQuantizer, the near-white force, the TIFF write, and the quantize and TIFF stopwatches are unchanged.
- The child still appends one tab-separated line to pages/timings.txt after the result file. The complete line is still "job complete - no errors" or "job complete - with errors" plus invariant one-decimal seconds.
- The call does not pass a custom maximum or scan ratio.
