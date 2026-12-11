Success: Last-known-good recovery for job and catalog sqlite. WAL mode on every database. A background-thread timer verifies and copies. A corrupt open offers Restore Last Good before any delete.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/AppCatalog.Open.cs, src/Workbench.Data/JobLastGood.cs, src/Workbench.Data/JobSqlite.cs, src/Workbench.Data/JobStore.Open.Core.cs, src/Workbench.Data/SqliteWal.cs, src/Workbench.Editor/CorruptOpen.cs, src/Workbench.Editor/ExternalFault.cs, src/Workbench.Editor/Job/JobSession.cs
Deviation: none
Notes for next session:
- Catalog is WAL only. The timer and project.sqlite.lastgood belong to the held job.
- SqliteException.SqliteErrorCode is an int. Corrupt is 11 and NotADb is 26, and those stay out of ExternalFault.
- One replace per open attempt. Exit uses ExternalFault.Exit, the same latch and Shutdown.
