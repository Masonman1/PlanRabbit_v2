Success: A new job processes pages again.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/Workbench.Editor.csproj, src/Workbench.Raster/Workbench.Raster.csproj
Deviation: none
Notes for next session:
- Workbench.Raster.exe is started from the Workbench.Data.dll directory. The editor build copies the exe, dll, deps.json, and runtimeconfig.json there. The raster project does not.
- A missing exe throws before any page is written. The ingest log is only StopRemaining 0 ms and Page stays empty.
- Job 1000 test 1 was left with sheet PDFs and no Page rows. This change does not repair that folder.
