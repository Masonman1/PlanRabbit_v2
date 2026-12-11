Success: Job and store state checks. A closed job, incomplete folder, illegal path, unregistered store, already-deleted, already-restored, cloud-sync path, or missing store folder becomes a check. The throw that existed only for that state is deleted. The catch stays only for disk full, locked file, permission change, and corrupt sqlite.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/AppStore.Missing.cs, src/Workbench.Data/AppStore.Registry.cs, src/Workbench.Data/Ingest.Import.cs, src/Workbench.Data/JobStore.Move.cs, src/Workbench.Data/JobStore.Open.Core.cs, src/Workbench.Data/JobStore.Restore.cs, src/Workbench.Data/JobStore.SaveProperties.cs, src/Workbench.Data/JobStore.SoftDelete.cs, src/Workbench.Editor/Job/IngestProgress.xaml.cs, src/Workbench.Editor/Job/JobFolder.Ops.cs, src/Workbench.Editor/Job/JobProperties.xaml.cs, src/Workbench.Editor/Job/JobSession.cs, src/Workbench.Editor/Job/MissingStore.xaml.cs, src/Workbench.Editor/Job/MoveJob.AddStore.cs, src/Workbench.Editor/Job/MoveJob.xaml.cs, src/Workbench.Editor/Job/NewJob.AddStore.cs, src/Workbench.Editor/Job/NewJob.xaml.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs
Deviation: none

Notes for next session:
- The check assigns the message. Those sentences are not thrown into a catch.
- OpenClick and MoveClick catch only the later last-job or last-store write. A later failure is a separate message, then DialogResult = true. Show stays inside JobSession.Open.
- Disk full, a locked file, a permission change, and a corrupt sqlite stay catches. AppCatalog.Open is not this packet.
