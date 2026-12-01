Success: Replace per-page Process.Start of Workbench.Raster.exe with a small pool of long-lived raster processes that accept multiple page requests. No dual path.
Files: src/Workbench.Data/Ingest.WriteParallel.cs, src/Workbench.Data/Ingest.RasterChild.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Each pool slot starts Workbench.Raster.exe once. The parent writes one tab-separated request and completes the page when it reads the stdout done line.
- Success is result text Palette and a reported exit code 0. Any other result is a failure with exit code 1. The process does not exit per page.
- Shutdown still kills live children and deletes temp result files. A blank line or closed stdin exits the child.
