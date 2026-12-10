Success: Apply a light .NET 10 / C# 14 pass to the baseline harness and remove the stage timers. Keep the multi-process workers, fixed-palette mapping, AntiAliasing = None, PackBits, and sidecar write. No behavior change. No other change.
Files: .ai/baseline-timing.log, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.RasterBaseline/Program.cs
Deviation: none
Notes for next session:
- Stage timers (dispatch, raster, pack, write, page-work, join) and the worker-total line are gone. The log still records wall-ms, page bytes, width, height, and memory. A worker succeeds when it exits 0 and writes only page lines.
- Worker count is ProcessorCount - 1. The fixed 6x6x6 map, AntiAliasing None, PackBits 32773, and PaletteSidecar after PaletteTiff.Write are unchanged. The app ingest path is unchanged.
- Invariant number text is the file-local extension on int and long. Gates are System.Threading.Lock. The 25-page Novel run matched the previous TIFF and sidecar hashes. Wall was 10481 ms at 15 workers.
