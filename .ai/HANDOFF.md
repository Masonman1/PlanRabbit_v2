Success: Apply the full 9-scan cleanup to the baseline branch. Fix every finding the scans surface. Keep the multi-process workers, fixed-palette mapping, AntiAliasing = None, PackBits, and sidecar write. No behavior change. No other change.
Files: .ai/baseline-timing.log, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.RasterBaseline/PackBitsExpand.cs, src/Workbench.RasterBaseline/PaletteSidecar.cs, src/Workbench.RasterBaseline/PaletteTiff.cs
Deviation: A short sidecar read throws the framework end-of-stream message.
Notes for next session:
- PackBits expand has one owner, PackBitsExpand.Unpack. PaletteSidecar.Write and PaletteTiff.Check both call it. SequentialPack still owns the fixed 6x6x6 map and the PackBits encode.
- Stream.ReadExactly is the TIFF byte read. Worker count is ProcessorCount - 1. AntiAliasing None, PackBits 32773, and the sidecar write are unchanged. The app ingest path was not edited.
- The 25-page Novel run matched the previous TIFF and sidecar hashes. Wall was 11489 ms at 15 workers.
