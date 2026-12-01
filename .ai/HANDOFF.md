Success: Remove the full-pixel HashSet walk in ChoosePhotometric. It always returns Palette.
Files: src/Workbench.Data/Ingest.WriteTiff.Palette.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- ChoosePhotometric returns Palette and an OctreeQuantizer with MaxColors 256 and Dither null. The image argument stays for callers outside this packet. It does not read pixels.
- SavePaletteTiff still calls BuildPalette and QuantizeFrame on that quantizer. FlattenOnWhite and the raster pool are unchanged.
- A page that used to take the exact PaletteQuantizer can differ in the TIFF and .raw. The dialog still reaches writing palette sidecars, then job complete.
