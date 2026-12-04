Success: Missing store folders warn once and do not block New Job or Open Job.
Files: .ai/HANDOFF.md, .ai/STATUS.md, SCHEMA.md, files.json, src/Workbench.Data/AppCatalog.Open.cs, src/Workbench.Data/AppStore.Missing.cs, src/Workbench.Data/JobNumber.Next.cs, src/Workbench.Data/JobStore.Open.Core.cs, src/Workbench.Data/JobStore.Restore.cs, src/Workbench.Editor/App.xaml.cs, src/Workbench.Editor/Job/MissingStore.xaml, src/Workbench.Editor/Job/MissingStore.xaml.cs, src/Workbench.Editor/Job/NewJob.xaml, src/Workbench.Editor/Job/NewJob.xaml.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs
Deviation: none
Notes for next session:
- FolderMissing is the only store-folder check. Catalog open does not create a store folder.
- The default Jobs row cannot be relocated or removed. Other missing rows can. Neither action copies jobs.
- files.json still says the default store is created on catalog open. SCHEMA.md is the contract.
