Success: Lighten FlattenOnWhite so it does not do unnecessary per-pixel work or a second full-image walk when the source is already opaque.
Files: src/Workbench.Data/Ingest.WriteTiff.Palette.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- AlphaType Opaque copies B, G, and R straight into the one Image<Rgba32> and writes alpha 255. It does not read source alpha and does not call FlattenChannel.
- Any other alpha type is one pass into that same image. Alpha 255 is a straight copy. A lower alpha still uses FlattenChannel. There is no second image and no full-size byte buffer.
- ChoosePhotometric, SavePaletteTiff, and the raster pool are unchanged. PDFtoImage still returns Premul Bgra8888, so real pages take the per-pixel alpha check.
