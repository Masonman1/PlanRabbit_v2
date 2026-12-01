Success: Move sidecar (.raw) generation to a multi-threaded final phase after all TIFFs are written and Page rows are inserted. The progress dialog shows the phase and enables OK only when every .raw is on disk. No dual path.
Files: src/Workbench.Data/Ingest.TiffEncode.cs, src/Workbench.Data/Ingest.WriteTiff.Walk.cs, src/Workbench.Data/Ingest.BlankPage.cs, src/Workbench.Editor/Job/IngestProgress.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- SavePaletteTiff writes only the TIFF. WriteRawPalette reads that TIFF and writes the .raw: 768 RGB bytes, then one unpacked PackBits index per pixel.
- After InsertPages, WriteTiff runs Parallel.ForEach with cap ProcessorCount - 1, and 1 when that is below 1. BlankPage calls the same WriteRawPalette after SaveTiff.
- Sidecar failure still calls RemoveRawPalettes, then removes the Page rows inserted for that attempt. The dialog line is "writing palette sidecars" until Finish, and OK stays disabled until then.
