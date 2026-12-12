Success: Remove compatibility/migration tests that protect old catalog or bag shapes. Keep the useful SaveTool isolation contracts in a new file that does not use an old-catalog setup.
Files: src/Workbench.Tests/Data/Geometry/AgedBagTests.cs, src/Workbench.Tests/Data/Property/CatalogFormColumnsTests.cs, src/Workbench.Tests/Data/Property/CatalogPropertyColumnsTests.cs, src/Workbench.Tests/Data/Property/SaveToolIsolationTests.cs, src/Workbench.Tests/Support/TempCatalog.cs, src/Workbench.Tests/Support/TempJob.cs, files.json, .ai/STATUS.md, .ai/HANDOFF.md
Deviation: none
Notes for next session:
- Save tool isolation tests seed TempCatalog.CreateCurrent and do not open an old catalog or bag shape.
- CreateOld and CreateAgedBag are removed. AgedBagTests, CatalogFormColumnsTests, and CatalogPropertyColumnsTests are deleted.
- Do not add a path that reads an old catalog or bag shape as the current shape.
