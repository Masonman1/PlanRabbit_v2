Last completed: Apply the full 9-scan cleanup to the baseline branch. Fix every finding the scans surface. Keep the multi-process workers, fixed-palette mapping, AntiAliasing = None, PackBits, and sidecar write. No behavior change. No other change.
Next allowed: Wait for the next approved plan.
Files: .ai/baseline-timing.log, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.RasterBaseline/PackBitsExpand.cs, src/Workbench.RasterBaseline/PaletteSidecar.cs, src/Workbench.RasterBaseline/PaletteTiff.cs
Deviation: A short sidecar read throws the framework end-of-stream message.
