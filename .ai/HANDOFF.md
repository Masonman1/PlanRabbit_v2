Success: Split GeometryStore.WriteInstance.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Data/GeometryStore.WriteInstance.cs, src/Workbench.Data/GeometryStore.WriteInstance.Create.cs, src/Workbench.Data/GeometryStore.WriteInstance.Bag.cs, src/Workbench.Data/GeometryStore.WriteInstance.Results.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- GeometryStore.WriteInstance.cs is gone. The three files are one GeometryStore partial. Private members stay visible across them.
- WriteInstance stays on the create partial and calls UpsertBagRow and SystemPrimitive.
- UpsertBagRow, MapBag, ToBagInt, and BagStored stay on the bag partial. SystemPrimitive stays on the results partial.
