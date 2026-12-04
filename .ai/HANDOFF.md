Success: Add an automated invariant checker that fails when a SCHEMA.md property-layer rule is broken.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, PlanWorkbench.sln, src/Workbench.Data.Tests/PropertyInvariantChecker.cs, src/Workbench.Data.Tests/Workbench.Data.Tests.csproj, src/Workbench.Data/GeometryStore.WriteInstance.Create.cs, src/Workbench.Editor/MainWindow.CustomTools.cs, src/Workbench.Editor/Paste/SheetView.GeometryPasteNew.cs, src/Workbench.Editor/Workbench.Editor.csproj
Deviation: none
Notes for next session:
- WriteInstance copies from the AppCatalog it is given. The app passes a new default catalog. The checker passes the temporary catalog.
- The linear default has no ToolBag and its instance copies DefaultProperty groups. A CopyLinear tool has a ToolBag and its instance copies that bag. Neither copy writes back.
- A later migration packet is required before every tool has a ToolBag.
