Success: Single int clamp
Files: src/Workbench.Data/GeometryStore.WriteInstance.Bag.cs, src/Workbench.Data/AppCatalog.Property.Crud.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- PropertyRecord.Clamp is the one long-to-int clamp. MapBag and MapProperty call it. ToBagInt and ToPropertyInt are gone.
- WriteInstanceOrder, WriteBagColumn, WriteInstanceBag, and UpsertBagRow were not edited.
- A fresh editor opened job 1000 test 1 and the Developer tab. ReadDefaultProperties matched all 114 catalog rows. ReadInstanceProperties matched all 61 bag rows.
