Success: Delete the five dead methods that have no callers. Keep every method that still has a caller.
Files: src/Workbench.Editor/Job/OpenJob.xaml.cs, src/Workbench.Data/JobStore.Open.Core.cs, src/Workbench.Data/JobStore.Open.PageIds.cs, src/Workbench.Data/JobStore.Restore.cs, src/Workbench.Data/GeometryStore.WriteInstance.Bag.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- OpenJob.HeldFolder is gone.
- Parameterless ReadHeader and PageIds are gone. ReadHeader(folder, held) and PageIds(held) stay.
- Headers(string) and ReadInstanceBag(string) are gone. Headers(held, openFolder, folder) stays. ReadInstanceProperties still has callers.
