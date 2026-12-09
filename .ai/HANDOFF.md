Success: Swap the page quantizer from Wu to Octree.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.WriteTiff.Palette.cs
Deviation: none
Notes for next session:
- ChoosePhotometric is the only quantizer construction. It is an OctreeQuantizer with MaxColors 256 and Dither null.
- SavePaletteTiff still passes a new QuantizerOptions that sets MaxColors only. That call does not copy Dither from ChoosePhotometric.
- E1.01 at 8400x6000 logged ingest-timing quantize 3234 ms page=0. Linework, stipple, and red title text still read as a sheet.
