Success: Home ribbon Linear starts a new instance, not an item edit.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/MainWindow.Properties.Ribbon.cs
Deviation: none
Notes for next session:
- Home Linear reads the stored default with LinearToolList.StoredDefault and calls StartCustomTool. Save inserts the instance and bag, then Sheet.Arm runs. Cancel writes nothing and does not arm.
- An unscaled page, a missing job folder, or a missing default row returns before the dialog.
- Templates still opens the default item through ShowToolForm. The tool-choice popup stays gone.
