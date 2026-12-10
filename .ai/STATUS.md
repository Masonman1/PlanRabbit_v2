Last completed: Change the baseline harness so each worker runs in its own process (one process per worker, matching the app’s child-process model). This avoids the PDFtoImage process-wide PDFium lock. Keep the fixed-palette mapping, AntiAliasing = None, uncompressed path, and ProcessorCount - 1 workers. Re-run the Novel PDF and push the new timing log. No other change.
Next allowed: Wait for the next approved plan.
Files: .ai/baseline-timing.log, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.RasterBaseline/Program.cs
Deviation: none
