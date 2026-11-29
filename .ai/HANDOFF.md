Success: Split Ingest.WriteTiff.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Data/Ingest.WriteTiff.cs, src/Workbench.Data/Ingest.WriteTiff.Walk.cs, src/Workbench.Data/Ingest.WriteTiff.Raster.cs, src/Workbench.Data/Ingest.WriteTiff.Palette.cs, src/Workbench.Data/Ingest.WriteTiff.Insert.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Walk owns WriteTiff, ReadPages, and SourcePage. Raster owns WritePage, PageRowFor, TiffPath, DevicePixels, Dpi, TileEdge, PointsPerInch, and TiffNames. Palette owns FlattenOnWhite, FlattenChannel, ChoosePhotometric, and public PaletteColors. Insert owns InsertPages and PageRow.
- Those four files are one Ingest partial. Private members stay visible across them. Callers outside this split were not edited.
- New files.json rows have an empty job. The old WriteTiff job sentence was not copied.
