Success: Remove the ingest timings instrumentation and the discarded parameters left by the optimization packets. File boundaries stay as they are.
Files: src/Workbench.Data/Ingest.WriteTiff.Raster.cs, src/Workbench.Data/Ingest.TiffEncode.cs, src/Workbench.Data/Ingest.RasterChild.cs, src/Workbench.Data/Ingest.WriteTiff.Palette.cs, src/Workbench.Data/Ingest.BlankPage.cs, src/Workbench.Raster/Program.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- WritePage returns the photometric string. SaveTiff and SavePaletteTiff return void. ChoosePhotometric takes only the quantizer out parameter. ExecuteRaster takes no arguments, and Program.Main calls that signature.
- The request line stays seven fields. The result file is the photometric string, then done. pages/timings.txt is not written.
- The parallel row pack, WuQuantizer, DefaultPixelSamplingStrategy, the sidecar phase, and the dialog elapsed seconds are unchanged. A two-page ingest finished as "job complete - no errors (1.7 s)". Each sidecar was 768 palette bytes plus 600 by 600 indices.
