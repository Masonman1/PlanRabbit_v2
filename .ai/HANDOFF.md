Success: Add the palette sidecar write to the baseline harness so each TIFF is accompanied by the matching sidecar in the same format the app uses. Keep the multi-process workers, fixed-palette mapping, AntiAliasing = None, and PackBits. No other change.
Files: .ai/baseline-timing.log, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.RasterBaseline/PaletteSidecar.cs, src/Workbench.RasterBaseline/Program.cs
Deviation: none
Notes for next session:
- PaletteSidecar is the only baseline sidecar writer. The path is the TIFF path plus .raw: 768 interleaved RGB bytes (each TIFF colormap ushort divided by 257) then width × height unpacked PackBits indices. Each worker writes it after PaletteTiff.Write. pure-write-ms includes that write.
- Worker count is ProcessorCount - 1. The parent still passes precomputed pixel width and height. Each page is one PDFtoImage render at 200 DPI (AntiAliasing None, UseTiling false, white background, annotations on). SequentialPack keeps the fixed 6x6x6 map and PackBits. PaletteTiff still writes compression 32773. The app ingest path is unchanged.
- .ai/baseline-timing.log records the 25-page run at 15 workers. Wall is 10335 ms, dispatch 96 ms, join 9196 ms, pack sum 67026 ms, pure-write sum 5009 ms, page-work sum 101371 ms. Page-line peaks are the child process. The total-line peak is the parent.
